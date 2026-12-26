namespace Bellfall;

internal sealed partial class Storybook
{
    const int ActionMs=960, StrikeMs=350;
    long actionStart;
    BattleAction? animation;
    bool pending => animation!=null;
    Unit? actingHero;
    readonly Dictionary<Unit,(PointF Spot,int Rank,int Hp,string Status)> positions = [];
    Unit[] initiative=[];
    int actionRound;
    bool Ready => !pending && Run.Fight?.Current is { Hero:true } && Run.Scene==Scene.Fight;
    int VisibleHp(Unit u,bool windup) => windup ? positions[u].Hp : u.Hp;
    static PointF Spot(Battle fight, Unit target)
    {
        var line=target.Hero ? fight.Party : fight.Foes;
        int i=line.TakeWhile(u=>u!=target).Count(u=>u.Alive);
        return new(target.Hero ? 645-i*181 : 858+i*224, 490);
    }

    void Pick(int i)
    {
        if (Ready && Run.Fight!.CanUse(i)) chosen=i;
    }
    void PickFirst()
    {
        var fight=Run.Fight!;
        chosen=Enumerable.Range(0,fight.Skills.Count).FirstOrDefault(fight.CanUse);
    }

    void Perform(Unit? target)
    {
        var fight=Run.Fight!;
        if (pending || fight.Current is not { } performer) return;
        if (performer.Hero && (target==null || !fight.CanTarget(chosen,target))) return;
        // Resolve once, retain the scene before contact until the attack connects.
        positions.Clear();
        initiative=fight.Queue.ToArray();
        actionRound=fight.Round;
        foreach (var side in new[]{fight.Party,fight.Foes})
        {
            int rank=0;
            foreach (var u in side.Where(u=>u.Alive))
                positions[u]=(Spot(fight,u),++rank,u.Hp,u.Status);
        }
        if (performer.Hero)
        {
            actingHero=performer;
            fight.Act(chosen,target!);
        }
        else fight.EnemyAct();
        animation=fight.LastAction;
        actionStart=Now;
    }

    public bool Tick(bool finishEffect=false)
    {
        if(Transitioning)
        {
            if(Now-fadeStart>=TransitionMs) FinishFade();
            return true;
        }
        if (Run.Scene==Scene.Map) return RoomTick();
        if (Run.Scene==Scene.Corridor) return TravelTick();
        if (!pending || confirm) return false;
        if (!finishEffect && Now-actionStart<ActionMs) return true;
        animation=null;
        Run.Resolve();
        if(Run.Scene==Scene.Fight)
        {
            if(Run.Fight!.Current is { Hero:false }) Perform(null);
            else PickFirst();
        }
        return true;
    }
    void Combat()
    {
        var fight=Run.Fight!;
        int ms=pending?(int)Math.Clamp(Now-actionStart,0,ActionMs):0;
        bool windup=pending && ms<StrikeMs;
        g.DrawImageUnscaled(art["cave"],0,-160);
        Frame(new(22,21,324,65),Ink,Gold);
        Token("fight",61,53,50);
        Text(Run.Place.Title,97,52,25,Cream,true,false,Kai);
        Line(216,36,216,70,Sepia,1.7f);
        Text($"第 {(pending?actionRound:fight.Round)} 回合",234,51,18,Pale,true);
        Button(new(1254,22,160,56),"撤退",()=>confirm=true,Ink,20,Ready);

        // Initiative and compact action report stay in the same place during combat.
        var queue=pending?initiative:fight.Queue;
        float start=720-(queue.Count-1)*36;
        for(int i=0;i<queue.Count;i++)
        {
            var actor=queue[i];
            var x=start+72*i;
            if(i==0) Oval(x,53,77,77,Ink,Gold,3);
            Portrait(actor,x,53,i==0?64:48,i==0?Gold:actor.Hero?C(0x8cd3c0):C(0xe56446));
            if(i>0) Diamond(x-35,53,2.5f,Cream);
        }
        string message = windup?$"{animation!.Actor.Name}  ·  {animation.Name}":fight.Message;
        int banner=(int)Math.Clamp(g.MeasureString(message,FontOf(20,true,Sans)).Width+77,324,716);
        Frame(new(720-banner/2f,109,banner,47),Ink,Gold);
        Mid(message,720,132,19,Cream,true,Sans,banner-33);

        int inspect=chosen;
        if(Ready)
            for (int i=0;i<6;i++)
                if(Tile(i).Contains(Mouse)) inspect=i;
        Unit? hover=null;
        // Keep the old ranks for the impact frame. Otherwise a defeated wolf's
        // damage number lands on the next enemy as soon as ranks collapse.
        IEnumerable<Unit> actors=pending?positions.Keys.OrderBy(u=>u==animation!.Actor)
            :fight.Party.Concat(fight.Foes).Where(u=>u.Alive);
        foreach(var u in actors)
        {
            var spot=pending?positions[u].Spot:Spot(fight,u);
            float x=spot.X, y=spot.Y;
            bool actor=Ready && fight.Current==u;
            bool valid=Ready && fight.CanTarget(chosen,u);
            bool hoveringSkill=Ready && Tile(inspect).Contains(Mouse);
            bool preview=hoveringSkill && fight.CanTarget(inspect,u);
            bool showTarget=hoveringSkill?preview:valid;
            var hit=new RectangleF(x-(u.Hero?90:108),205,u.Hero?180:216,381);
            bool over=hit.Contains(Mouse);
            if(over) hover=u;
            if(valid) Register(hit,()=>Perform(u));
            Color focus=u.Hero?Mint:Rose;
            bool boss=u.Kind=="boss";
            bool hitAll = Ready && fight.Skills[inspect].Area;
            int h=u.Hero?259:boss?274:u.Kind=="imp"?174:212;
            int w=u.Hero?183:boss?255:206;
            if(actor || showTarget)
            {
                Oval(x,y+1,w*.92f,24,Color.FromArgb(45,actor?Gold:focus),actor?Gold:focus,3);
                Oval(x+2,y+2,w*.85f,20,Color.Transparent,actor?Gold:focus,1);
            }
            if(animation!=null) AnimatedSprite(animation,u,spot,w,h,ms);
            else Sprite(u,x,y,w,h,over&&valid?9:0);
            if(actor || showTarget)
            {
                float top=y-Math.Min(h,(float)art[u.Kind].Height*w/art[u.Kind].Width)-24;
                if(actor)
                {
                    Frame(new(x-48,top-32,96,37),Teal,Gold,6,false);
                    Mid("行动中",x,top-15,17,Pale,true);
                    Shape(Teal,new(x-10,top+2),new(x+10,top+2),new(x,top+13));
                }
                else
                {
                    if(!u.Hero)
                    {
                        Frame(new(x-51,top-53,102,34),Ink,over?Gold:Rose,6,false);
                        Mid($"命中 {Battle.HitChance(fight.Current!,u)}%",x,top-36,16,over?Gold:Pale,true);
                    }
                    float d=(over||hitAll)?21:15;
                    Shape(Ink,new(x-d-3,top-11),new(x+d+3,top-11),new(x,top+12));
                    Shape(focus,new(x-d,top-10),new(x+d,top-10),new(x,top+8));
                    Line(x-d,top-10,x+d,top-10,Pale,3);
                }
            }
            Color edge=actor?Gold:showTarget?(u.Hero?C(0x74deb3):C(0xf57860)):Sepia;
            var tag=new RectangleF(x-83,506,166,75);
            Frame(tag,actor?Teal:Ink,edge,8,false);
            var list=u.Hero?fight.Party:fight.Foes;
            int pos=pending?positions[u].Rank:1+list.TakeWhile(v=>v!=u).Count(v=>v.Alive);
            Oval(x-60,530,22,22,edge==Sepia?C(0xe4bd86):edge);
            Mid(pos.ToString(),x-60,530,15,Ink,true,Numbers);
            Mid(u.Name,x-12,529,17,Pale,true,Sans,68);
            int hp=VisibleHp(u,windup);
            Mid($"{hp}/{u.MaxHp}",x+49,530,16,Cream,true,Numbers,54);
            Bar(u,x,557,141,14,hp);
            string status=windup?positions[u].Status:u.Status;
            if(status.Length!=0)
            {
                Frame(new(x-78,581,156,30),u.Hero?Teal:Ruby,Gold,5,false);
                Mid(status,x,595,15,Pale,true,Sans,137);
            }
        }
        if(animation!=null) DrawAction(animation,ms);
        Footer(619);
        var current=Ready ? fight.Current! : actingHero ?? fight.Party[0];
        var skills=SkillBook.For(current.Kind);
        Portrait(current,94,709,129,Gold);
        int currentHp=VisibleHp(current,windup && positions.ContainsKey(current));
        Text(current.Name,179,649,25,Pale,true);
        Text(current.Role,179,682,17,TeamChalk(current),true);
        Text($"精准 {current.Accuracy}%   闪避 {current.Dodge}%",179,714,15,Quiet,true,false,Sans,135);
        Text($"生命   {currentHp} / {current.MaxHp}",179,745,17,Chalk,true);
        Bar(current,237,772,119,11,currentHp);
        Line(321,640,321,782,Sepia,1.6f);

        for(int i=0;i<6;i++)
        {
            int index=i;
            var tile=Tile(i);
            var skill=skills[i];
            bool can=!Ready || fight.CanUse(i);
            if(Ready && can) Register(tile,()=>Pick(index));
            if(i==chosen||i==inspect)
            {
                var outer=tile; outer.Inflate(6,6);
                Frame(outer,i==chosen?Teal:Sepia,Gold,4,false);
            }
            SkillIcon(skill.Id,tile,can);
            Oval(tile.X+6,tile.Y+5,24,24,Ink,Gold,1.5f);
            Mid((i+1).ToString(),tile.X+6,tile.Y+5,15,Cream,true,Numbers);
            Mid(skill.Name,tile.X+tile.Width/2,764,18,!can?C(0xaa9fab):i==chosen?Gold:Chalk,true);
        }
        Line(764,652,764,775,Sepia,1.5f);
        Line(970,640,970,782,Sepia,1.6f);
        var detail=skills[inspect];
        Text(detail.Name,997,661,28,Gold,true,false,Kai);
        Text("出手",1111,663,15,Quiet,true);
        Ranks(1191,664,detail.From,true,Mint);
        Text(detail.Friendly?"友方":"敌方",1244,663,15,Quiet,true);
        Ranks(1330,664,detail.To,detail.Friendly,detail.Friendly?Mint:Rose);
        Line(998,691,1406,691,Sepia);
        Text(detail.Describe(current),998,719,19,Chalk,true,false,Sans,410);
        string tip=!Ready?(pending?$"{animation!.Actor.Name}  ·  {animation.Name}":"战斗结束"):
            !fight.CanUse(inspect)?"当前站位或目标不符合要求":
            hover!=null?$"{hover.Name}  ·  {hover.Role}    防御 {hover.Defense}    精准 {hover.Accuracy}%    闪避 {hover.Dodge}%":
            detail.Area?"点击任一标记目标，施放范围技能":
            detail.Id=="wait"?"点击行动者本人进行防守":detail.Id=="move"?"点击相邻队友交换站位":
            detail.Friendly?"点击我方目标施放技能":"点击红色标记的敌人进行攻击";
        Text(tip,998,765,17,Ready&&!fight.CanUse(inspect)?Rose:Mint,true,false,Sans,411);
    }

    static RectangleF Tile(int i) =>
        i<4?new(348+i*104,651,84,84):new(785+(i-4)*92,657,74,74);

    void Ranks(float x,float y,int[] legal,bool reverse,Color color)
    {
        for(int i=0;i<4;i++)
        {
            int rank=reverse?4-i:i+1;
            float cx=x-32+i*21;
            bool on=legal.Contains(rank);
            Oval(cx,y,18,18,on?color:Ink,on?color:Sepia);
            Mid(rank.ToString(),cx,y,12,on?Ink:Quiet,true,Numbers);
        }
    }
}
