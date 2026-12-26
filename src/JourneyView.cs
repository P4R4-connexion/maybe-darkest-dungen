using System.Drawing.Drawing2D;

namespace Bellfall;

internal sealed partial class Storybook
{
    void Inn()
    {
        bool outside=InnPage==InnPanel.Outside;
        if (outside) OutsideInn();
        else InsideInn();
        if (InnPage is InnPanel.None or InnPanel.Outside) Door(outside);
        if (doorTime<0) return;
        hits.Clear();
        float fade=doorTime<DoorSwitch ? (doorTime-352)/160f : (DoorEnd-doorTime)/160f;
        Box(new(0,0,1440,810),C(0x201724,(int)(255*Math.Clamp(fade,0,1))));
    }

    void InsideInn()
    {
        g.DrawImageUnscaled(art["taproom"],-InnCrop,0);
        var state=g.Save();
        g.TranslateTransform(-InnCrop,0);
        g.ScaleTransform(InnScale,InnScale);
        var keeper=Innkeeper();
        CounterBook();
        g.Restore(state);

        // Keep the central illustration and the formation at full brightness on every page.
        Stripe(0,0,1440,145,C(0x1b1324,201),C(0x1b1324,0));
        Stripe(0,0,387,810,C(0x1e1225,68),C(0x1e1225,0),true);
        Stripe(1140,0,300,810,C(0x1e1225,0),C(0x1e1225,208),true);
        InnHeader();
        TeamRail();
        switch (InnPage)
        {
            case InnPanel.None: TavernActions(keeper); break;
            case InnPanel.Roster: case InnPanel.Resume: Roster(); break;
            case InnPanel.Party: Formation(); break;
            case InnPanel.Supplies: Supplies(); break;
        }
    }

    void InnHeader()
    {
        Token("bell",62,55,69);
        Text("铜铃酒馆",108,43,37,Pale,true,false,Kai);
        Text(Run.Victories>0?$"铜铃已响过 {Run.Victories} 次":"寻回失落的钟舌",109,81,17,Gold,true);
        Resources();
        Register(new(1274,22,139,56),()=>OpenInnPanel(InnPanel.Supplies));
    }

    // A ribbon pointing to the counter remains usable through the whole animation.
    void TavernActions(RectangleF keeper)
    {
        var counter=new RectangleF(520,423,307,76);
        var sign=new RectangleF(529,177,222,62);
        if (!keeper.IsEmpty) Register(keeper,ShowRoster);
        Register(counter,ShowRoster);
        Register(sign,ShowRoster);
        bool hot=counter.Contains(Mouse) || keeper.Contains(Mouse) || sign.Contains(Mouse);
        Shape(Ink,new(624,235),new(656,235),new(640,257));
        Shape(Gold,new(629,237),new(651,237),new(640,252));
        Frame(sign,hot?Teal:Ink,Gold,16);
        Token("event",567,208,43);
        Mid("花名册",649,207,26,Pale,true,Kai);
        Mid("E",719,209,18,Gold,true,Book);

        Button(new(706,22,186,56),"酒馆补给   B",()=>OpenInnPanel(InnPanel.Supplies),Ink,20);
    }

    // Trace the painted opening, leaving the jamb, hinges and stool in front.
    void Door(bool outside)
    {
        if (doorTime>=DoorSwitch) return;
        using var arch=new GraphicsPath();
        if (outside)
        {
            arch.AddBezier(997,621,969,560,998,490,1053,490);
            arch.AddBezier(1053,490,1118,490,1130,562,1100,621);
        }
        else
        {
            arch.AddLine(39,573,30,539);
            arch.AddLine(30,539,30,427);
            arch.AddBezier(30,427,30,269,183,273,183,425);
            arch.AddLine(183,425,183,541);
            arch.AddLine(183,541,174,548);
            arch.AddLine(174,548,174,573);
        }
        arch.CloseFigure();
        var bounds=arch.GetBounds();
        if (doorTime<0)
        {
            if (!arch.IsVisible(Mouse)) return;
            Register(bounds,OpenDoor);
        }
        var light=outside?C(0xffcc79):C(0xffda96);
        using var glow=new Pen(Color.FromArgb(56,light),15);
        using var edge=new Pen(light,3);
        g.DrawPath(glow,arch);
        g.DrawPath(edge,arch);
        using var wash=new SolidBrush(Color.FromArgb(46,light));
        if (doorTime<0) { g.FillPath(wash,arch); return; }

        var state=g.Save();
        g.SetClip(arch);
        // The opening reveals a sliver of the destination, lit by the inn or the moon.
        var view=outside?new RectangleF(752,183,412,488):new RectangleF(468,54,435,715);
        g.DrawImage(art[outside?"taproom":"inn"],bounds,view,GraphicsUnit.Pixel);
        Stripe(bounds.Left,bounds.Top,bounds.Width,bounds.Height,
            outside?C(0xff9f45,42):C(0x373663,46),outside?C(0xffdc8a,169):C(0xa09de1,115));
        // Pivot the original wood and handle about the left hinge. The far edge
        // recedes and darkens as the light beyond the doorway becomes visible.
        float t=Math.Min(1,doorTime/420f);
        float angle=1.48f*t*t*(3-2*t);
        float depth=MathF.Sin(angle);
        float hinge=outside?984:30;
        float scale=MathF.Cos(angle)/(1+.28f*depth);
        g.TranslateTransform(hinge,0);
        g.ScaleTransform(scale,1);
        g.TranslateTransform(-hinge,0);
        g.SetClip(arch,CombineMode.Intersect);
        var source=bounds;
        if (!outside) source.X+=InnCrop;
        g.DrawImage(art[outside?"inn":"taproom"],bounds,source,GraphicsUnit.Pixel);
        Box(bounds,C(0x211628,(int)(depth*110)));
        Line(outside?1116:182,bounds.Top,outside?1116:182,bounds.Bottom,Ink,6);
        g.Restore(state);
    }

    void OutsideInn()
    {
        g.DrawImageUnscaled(art["inn"],0,0);
        Resources();
        // Pale pencil lettering against the night sky.
        const string title="沉钟之下";
        Rule(305,104,168,Gold);
        Token("bell",305,96,65);
        Mid(title,307,178,89,Ink,true,Kai);
        Mid(title,305,174,89,Pale,true,Kai);
        Mid("B   E   L   L   F   A   L   L",305,239,17,Gold,true,Book);
        Line(141,239,186,238,Gold,1.5f);
        Line(424,238,469,239,Gold,1.5f);

        Footer(625);
        for (int i=0;i<Run.Team.Count;i++)
        {
            int rank=i;
            var u = Run.Team[i];
            float x=817-i*225;
            var hit=new RectangleF(x-108,327,216,417);
            bool chosenHero=swap==i, over=hit.Contains(Mouse);
            Register(hit,()=> {
                if (swap>=0) { Run.Swap(swap,rank); swap=-1; }
                else swap=rank;
            });
            if(chosenHero||over)
            {
                Oval(x,607,183,30,C(0xffeba7,186),Teal,3);
                if(chosenHero) Diamond(x,607,9,Teal);
                Stripe(x-104,633,208,111,C(0xb395c6,68),C(0xb395c6,0));
            }
            Sprite(u,x,606,215,287,over||chosenHero?9:0);
            if(i!=0) Line(x+112,651,x+112,728,Sepia,1.5f);
            Oval(x-68,665,30,30,TeamColor(u),Ink,1);
            Mid((i+1).ToString(),x-68,665,17,Cream,true,Numbers);
            Mid(u.Name,x+12,662,26,Pale,true);
            Mid(u.Role,x,703,19,TeamChalk(u),true);
        }
        Rule(480,736,343,Sepia);
        Mid(Run.Team.Count==1?"可以独自出发，也可以点木门回酒馆招募同伴":swap<0?"点击角色查看技能，再点另一位交换站位     ·     右侧为前排":
            "已选中 "+Run.Team[swap].Name+"     ·     点击另一位交换站位，或右键取消",480,767,18,Quiet);
        Line(963,649,963,780,Sepia,1.6f);
        Mid("树根迷宫",1197,661,29,Pale,true,Kai);
        Mid(Run.Victories==0?"深入迷宫，寻回失落的钟舌":"钟声响过 "+Run.Victories+" 次，再探迷宫",1197,698,18,Gold);
        Button(new(997,728,402,60),"出发探索  ›",Depart,Teal,26);
        if (swap>=0) CharacterSheet(Run.Team[swap]);
    }

    void CharacterSheet(Unit unit)
    {
        Paper(new(982,90,438,308));
        Portrait(unit,1033,137,62,TeamColor(unit));
        Text(unit.Name,1082,136,24,Ink,true);
        Text($"{unit.Role}    生命 {unit.MaxHp}",1195,120,18,Muted);
        Text($"精准 {unit.Accuracy}%  闪避 {unit.Dodge}%",1082,163,15,Teal,true);
        Button(new(1283,155,114,37),"属性  I",OpenGear,Teal,16);
        Rule(1150,180,115,Sepia);

        int i=0;
        foreach (var skill in Battle.Book(unit))
        {
            float y=210+49*i++;
            SkillArt.Draw(g,skill.Id,new(1001,y-19,38,38),true);
            Text(skill.Name,1050,y-10,17,Ink,true);
            Text(skill.Describe(unit),1050,y+11,16,Muted,false,false,Sans,351);
        }
    }

    // A little bound volume stays on the counter while the innkeeper is away.
    void CounterBook()
    {
        const int x=596;
        Oval(x,375,79,10,C(0x160d20,130));
        Frame(new(x-34,361,68,15),Ruby,Ink,4,false);
        for (int side=-1;side<=1;side+=2)
        {
            float edge=x+side*29;
            PointF[] leaf=[new(x,352),new(x+side*9,348),new(edge,346),
                new(edge+side*4,366),new(x+side*10,367),new(x,371)];
            Shape(C(0xffe3af),leaf);
            for(int i=0;i<leaf.Length;i++)
            {
                var a=leaf[i]; var b=leaf[(i+1)%leaf.Length];
                Line(a.X,a.Y,b.X,b.Y,Ink,2);
            }
            for (int j=0;j<3;j++)
                Line(x+side*6,355+4*j,edge-side*4,352+4*j,Muted,1);
        }
        Shape(Ruby,new(x+4,364),new(x+9,362),new(x+11,382),new(x+6,378),new(x+3,383));
    }

    void Supplies()
    {
        Ledger(572,"酒馆补给",209);
        Token("potion",111,364,116);
        Text("治疗药剂",192,320,29,Ink,true,false,Kai);
        Text($"背包   {Run.Bottles} / {Expedition.PackSize}     ·     每瓶 {Expedition.Price} 金",193,367,20,Muted,true);
        Text($"恢复一名队员 {Expedition.Cure} 点生命。",193,404,19,Muted);
        Rule(265,438,206,Sepia);
        bool full=Run.Bottles>=Expedition.PackSize, poor=Run.Purse<Expedition.Price;
        Button(new(84,464,362,63),full?"药剂已满":poor?"金币不足":$"购买药剂   ·   {Expedition.Price} 金",Run.Buy,Teal,22,!full && !poor);
    }
}
