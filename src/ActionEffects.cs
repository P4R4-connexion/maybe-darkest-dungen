using System.Drawing.Drawing2D;

namespace Bellfall;

internal sealed partial class Storybook
{
    static float Ease(float t)
    {
        t=Math.Clamp(t,0,1);
        return t*t*(3-2*t);
    }

    void AnimatedSprite(BattleAction action,Unit unit,PointF spot,float w,float h,int ms)
    {
        float x=spot.X, lift=0, size=1;
        string pose="";
        int toward=unit.Hero?1:-1;
        float attack=ms/(float)StrikeMs;
        float after=(ms-StrikeMs)/(float)(ActionMs-StrikeMs);
        var target=action.Impacts[0].Target;
        if(action.Id=="move" && (unit==action.Actor || unit==target))
        {
            var to=positions[unit==target?action.Actor:target].Spot;
            float t=Ease(ms/700f);
            x=Between(spot,to,t).X;
            lift=(unit==target?7:57)*MathF.Sin(t*MathF.PI);
            if(t>0 && t<1) pose="stride";
        }
        else if(unit==action.Actor)
        {
            bool melee=action.Id is "bite" or "dive" or "slash" or "bash";
            float reach=melee?Math.Max(42,Math.Abs(positions[target].Spot.X-x)-149):32;
            float extend=Ease((attack-.16f)/.77f)*(1-Ease((after-.16f)/.69f));
            x+=toward*(reach*extend-12*MathF.Sin(MathF.PI*Math.Min(1,attack*2)));
            lift=(action.Id is "dive" or "storm"?43:melee?15:9)*extend;
            if(action.Id=="dive") lift+=60*MathF.Sin(MathF.PI*Math.Min(1,attack));
            if(ms>=86 && after<.49f && action.Id!="wait")
            {
                pose="attack";
                size=unit.Kind switch {
                    "knight"=>.87f,"dragon"=>.96f,"crossbow"=>.90f,"priest"=>.92f,
                    "hound"=>.81f,"moth"=>1.15f,"imp"=>.92f,_=>1
                };
            }
        }
        else if(action.Impacts.FirstOrDefault(i=>i.Target==unit) is { } impact)
        {
            switch(impact.Contact)
            {
                case Contact.Dodge:
                    float evade=Ease((after+.19f)/.29f)*(1-Ease((after-.2f)/.57f));
                    x-=toward*44*evade;
                    lift=39*evade;
                    if(evade>.08f) { pose="dodge"; size=unit.Kind=="imp"?.84f:.96f; }
                    break;
                case Contact.Hit when after>=0:
                    float recoil=(1-Ease((after-.1f)/.62f));
                    x-=toward*(26+5*MathF.Sin(after*39))*recoil;
                    lift=13*recoil;
                    if(after<.6f || !unit.Alive) pose="hurt";
                    if(!unit.Alive)
                    {
                        if(after>.88f) return;
                        lift-=12*Ease(after);
                    }
                    break;
                case Contact.Block when after>=0:
                    x-=toward*8*(1-Ease(after*3));
                    break;
            }
        }
        Sprite(unit,x,spot.Y,w,h,lift,pose,size);
    }

    void DrawAction(BattleAction action,int ms)
    {
        if(action.Id=="move") return;
        var from=positions[action.Actor].Spot;
        from=new(from.X+(action.Actor.Hero?85:-85),from.Y-115);
        foreach(var impact in action.Impacts)
        {
            var point=positions[impact.Target].Spot;
            float x=point.X,y=point.Y-(impact.Target.Kind=="boss"?121:94);
            if(ms<StrikeMs)
            {
                if(ms>=100) Projectile(action.Id,from,new(x,y),(ms-100f)/(StrikeMs-100));
                continue;
            }
            float t=(ms-StrikeMs)/(float)(ActionMs-StrikeMs);
            // The same recorded contact controls both the reaction pose and the visual cue.
            float fade=1-Ease((t-.31f)/.49f);
            if(fade>0) ImpactArt(action.Id,impact.Contact,x,y,t,fade);
            string label=impact.Contact switch
            {
                Contact.Dodge=>"闪避",
                Contact.Block=>impact.Absorbed>0?$"格挡 {impact.Absorbed}":"抵消",
                Contact.Support when impact.HpChange>0=>$"+{impact.HpChange}",
                Contact.Support=>action.Id switch {
                    "mend" or "wave"=>"满血","rally"=>"鼓舞","ward"=>"祝祷",_=>"护盾" },
                _=>(impact.Critical?"暴击 ":"")+$"−{-impact.HpChange}"
            };
            Color tone=impact.Contact switch {
                Contact.Dodge=>C(0x385677),Contact.Block=>C(0x555077),
                Contact.Support=>Teal,_=>Ruby };
            float cy=point.Y-(impact.Target.Kind=="boss"?247:222)-36*Ease(t);
            float width=label.Length>3?114:85;
            Oval(x,cy+3,width+4,52,Ink);
            Oval(x,cy,width,50,tone,Cream,2.6f);
            Mid(label,x,cy-1,impact.Contact is Contact.Hit?28:21,impact.Critical?Gold:Pale,true,Sans,width-13);
            if(impact.Condition.Length>0)
            {
                Frame(new(x-47,cy+28,94,29),Ink,Gold,5,false);
                Mid(impact.Condition,x,cy+42,16,impact.Condition.StartsWith("抵抗")?Mint:Rose,true);
            }
        }
    }

    void Projectile(string id,PointF from,PointF to,float t)
    {
        if(id is "rain" or "comet" or "storm") from=new(to.X+69,to.Y-191);
        var p=Between(from,to,t);
        float arc=4*t*(1-t),x=p.X,y=p.Y-arc*(id is "spore" or "spark"?103:25);
        switch(id)
        {
            case "frost":
                Line(x-81,y+6,x,y,C(0x81d4fa,142),8);
                Shape(C(0x9bdcff),new(x-41,y-16),new(x+25,y),new(x-41,y+13),new(x-58,y));
                Line(x-49,y,x+17,y,Pale,4);
                break;
            case "bolt": case "mark": case "snare":
                Line(x-81,y,x-9,y,Ink,8); Line(x-81,y,x-9,y,Gold,4);
                Shape(id=="mark"?Rose:Mint,new(x-26,y-10),new(x+5,y),new(x-26,y+10));
                Line(x-75,y-8,x-59,y,Mint,4);
                Line(x-75,y+8,x-59,y,Mint,4);
                break;
            case "rain":
                for(int i=-1;i<=1;i++) ArrowDown(x+i*37,y-Math.Abs(i)*23,Mint);
                break;
            case "comet":
                Line(x+44,y-98,x,y,C(0xc6adfb,170),25);
                Line(x+42,y-83,x,y,Pale,6);
                Burst(x,y,28,5,Gold);
                break;
            case "breath":
                for(int i=-1;i<=1;i++)
                    CurveStroke(C(0xa1eefd,175),9,from,new(x-40,y+i*55),new(x-17,y-i*17),new(x,y+i*28));
                break;
            case "spore": case "spark": case "dust":
                Color magic=id=="spore"?C(0xbbda7c):id=="spark"?Gold:C(0xe3adfc);
                for(int i=1;i<=6;i++)
                    Diamond(x+(id=="spark"?-1:1)*i*10,y+11*MathF.Sin(i+t*6),9-i,magic);
                Oval(x,y,36,35,magic,Ink,3);
                Oval(x-4,y-4,17,16,Pale);
                break;
            case "storm":
                Line(x+33,y-34,x,y,C(0xc7cdfc),5);
                break;
        }
    }

    void CurveStroke(Color color,float width,PointF a,PointF b,PointF c,PointF d)
    {
        using var p=new Pen(color,width) { StartCap=LineCap.Round,EndCap=LineCap.Round };
        g.DrawBezier(p,a,b,c,d);
    }

    void ArrowDown(float x,float y,Color c)
    {
        Line(x+28,y-62,x,y,c,4);
        Shape(c,new(x-6,y+12),new(x-4,y-19),new(x+17,y-9));
    }

    void Burst(float x,float y,float radius,int points,Color c)
    {
        var path=new PointF[points*2];
        for(int i=0;i<path.Length;i++)
        {
            float a=MathF.PI*i/points-.4f,r=i%2==0?radius:radius*.39f;
            path[i]=new(x+r*MathF.Cos(a),y+r*MathF.Sin(a));
        }
        Shape(c,path);
    }

    void ImpactArt(string id,Contact contact,float x,float y,float t,float fade)
    {
        int alpha=(int)(fade*246);
        Color light=C(0xfff7e8,alpha),gold=C(0xffce77,alpha),ice=C(0x99e6ff,alpha),
            mint=C(0x96edc2,alpha),red=C(0xff8b81,alpha),lilac=C(0xd6affb,alpha);
        float r=29+62*Ease(t*1.9f);
        void Ring(Color c,float radius,float ratio=1) =>
            Oval(x,y,radius*2,radius*2*ratio,Color.Transparent,c,4);
        if(contact==Contact.Dodge)
        {
            for(int i=-1;i<=1;i++)
            {
                float a=y+26*i;
                CurveStroke(ice,4,new(x-73,a+18),new(x-17,a+22),new(x+15,a-18),new(x+53,a-16));
            }
            return;
        }
        if(contact==Contact.Block || id is "wait" or "guard" or "scales")
        {
            Color rim=id=="scales"?mint:ice;
            Shape(C(0x455f84,alpha*2/3),new(x,y-59),new(x+54,y-35),new(x+41,y+21),
                new(x,y+58),new(x-41,y+21),new(x-54,y-35));
            for(int i=-1;i<=1;i+=2)
            {
                Line(x,y-59,x+i*54,y-35,rim,5);
                Line(x+i*54,y-35,x+i*41,y+21,rim,5);
                Line(x+i*41,y+21,x,y+58,rim,5);
            }
            Burst(x,y,34,4,light);
            return;
        }
        switch(id)
        {
            case "slash":
                CurveStroke(gold,16,new(x-97,y+69),new(x-64,y+68),new(x+59,y-31),new(x+83,y-91));
                CurveStroke(light,7,new(x-108,y+82),new(x-47,y+61),new(x+51,y-32),new(x+87,y-102));
                Burst(x,y,32,5,light);
                break;
            case "bash":
                Burst(x,y,76,9,gold); Burst(x,y,49,8,light); Ring(red,r); break;
            case "bite":
                for(int i=-1;i<=1;i+=2)
                    for(int j=-1;j<=1;j++)
                        Shape(light,new(x+33*j-12,y+i*r),new(x+33*j+12,y+i*r),new(x+29*j,y+i*(r-35)));
                Burst(x,y,31,7,red); break;
            case "dive":
                for(int i=-1;i<=1;i++)
                {
                    Line(x+34*i+42,y-76,x+34*i-42,y+62,red,11);
                    Line(x+34*i+46,y-78,x+34*i-44,y+57,light,4);
                }
                break;
            case "storm":
                for(int i=-1;i<=1;i++)
                    CurveStroke(i==0?light:lilac,6,new(x+89,y-70+i*29),
                        new(x+12,y-33+i*29),new(x+64-r,y+5+i*29),new(x-87,y+28+i*29));
                break;
            case "comet":
                Burst(x,y,69,5,gold); Burst(x,y,40,5,light); Ring(lilac,r); break;
            case "frost": case "breath": case "spore": case "dust": case "spark":
                for(int i=0;i<10;i++)
                {
                    float a=i*MathF.Tau/10+t,dx=MathF.Cos(a),dy=MathF.Sin(a);
                    float px=x+r*dx,py=y+r*dy;
                    if(id=="frost") Shape(i%2==0?light:ice,new(px-9*dy,py+9*dx),new(px+9*dy,py-9*dx),new(px+34*dx,py+34*dy));
                    if(id=="breath") CurveStroke(ice,5,new(x-62,y),new(x,y+45*dy),new(px-71,py),new(px,py));
                    if(id=="spore") Oval(px,py,24-i,24-i,C(0xbfd96c,alpha),light,2);
                    if(id=="dust") Burst(px,py,13+i%3*4,4,i%2==0?lilac:gold);
                    if(id=="spark") Diamond(px,py-r*.33f,13-i,gold);
                }
                if(id=="spark") { Burst(x,y,52,7,red); Burst(x,y,36,6,gold); }
                if(id=="frost") Burst(x,y,36,6,light);
                break;
            case "mark":
                Ring(red,46); Ring(light,29);
                for(int i=-1;i<=1;i+=2) { Line(x+i*22,y,x+i*67,y,gold,6); Line(x,y+i*22,x,y+i*67,gold,6); }
                break;
            case "snare":
                Ring(gold,77-r*.3f,.49f);
                CurveStroke(gold,6,new(x-56,y+51),new(x+44,y-11),new(x-51,y-23),new(x+62,y+42));
                break;
            case "bolt":
                Line(x-76,y,x+73,y,mint,7); Burst(x,y,53,6,light);
                for(int i=-1;i<=1;i+=2) Diamond(x+r*.6f,y+i*r*.64f,13,mint);
                break;
            case "rain":
                for(int i=-1;i<=1;i++) ArrowDown(x+i*41,y+29-Math.Abs(i)*29,mint);
                Burst(x,y+35,29,5,light); break;
            case "mend": case "wave":
                Line(x,y-28,x,y+28,mint,16); Line(x-28,y,x+28,y,mint,16);
                if(id=="wave") Ring(ice,r,.5f);
                else for(int i=-1;i<=1;i+=2) Burst(x+i*r,y-r*.52f,14,4,light);
                break;
            case "ward": case "rally":
                Ring(id=="ward"?lilac:red,r,.6f); Burst(x,y,36,4,gold);
                for(int i=-1;i<=1;i+=2) Line(x+i*56,y+24,x+i*56,y-r,light,4);
                break;
        }
    }
}
