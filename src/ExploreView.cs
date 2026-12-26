namespace Bellfall;

internal sealed partial class Storybook
{
    Unit? focus;
    bool bag, largeMap, campPrompt;
    int hoverRoom;
    void BeginWalk(int next)
    {
        Run.Walk(next);
        largeMap=bag=false;
        turnTime=null;
        StopTravel();
    }
    bool HasCampKit => Run.Scene==Scene.Map && Run.CampKits>0;

    void AskCamp()
    {
        if (HasCampKit) campPrompt=true;
        else if (Run.Scene==Scene.Map) bag=true;
    }

    void PitchCamp()
    {
        if(!Run.CanCamp) return;
        Run.Camp();
        campPrompt=false;
    }

    bool ExploreKey(Keys key)
    {
        if(Run.Scene==Scene.Corridor)
        {
            if(key==Keys.M) ToggleRoadMap();
            else if(key is Keys.Escape or Keys.RButton) { StopTravel(); largeMap=false; }
            else if(largeMap) return true;
            else if(key is Keys.D or Keys.Right) HoldRoad(key,1);
            else if(key is Keys.A or Keys.Left) HoldRoad(key,-1);
            else if(key is Keys.W or Keys.Up or Keys.E or Keys.Enter or Keys.Space) UseRoadObject();
            return true;
        }
        if(Run.Scene==Scene.Event)
        {
            if(key is Keys.D1 or Keys.NumPad1) Run.Choose(0);
            if(key is Keys.D2 or Keys.NumPad2) Run.Choose(1);
            return true;
        }
        if(campPrompt)
        {
            if(key==Keys.Escape) campPrompt=false;
            if(key==Keys.Enter) PitchCamp();
            return true;
        }
        if(key==Keys.M) { largeMap=!largeMap; bag=false; return true; }
        if(key==Keys.B) { bag=!bag; largeMap=false; return true; }
        if(key==Keys.Escape && (bag||largeMap)) { bag=largeMap=false; return true; }
        if(key==Keys.C && !largeMap) { AskCamp(); return true; }
        var (dx,dy)=key switch
        {
            Keys.W or Keys.Up=>(0,-1), Keys.S or Keys.Down=>(0,1),
            Keys.A or Keys.Left=>(-1,0), Keys.D or Keys.Right=>(1,0),
            _=>(0,0)
        };
        if(dx==0 && dy==0) return false;
        for(int i=0;i<Expedition.Rooms.Length;i++)
        {
            var r=Expedition.Rooms[i];
            if(!Run.Neighbor(i) || Math.Sign(r.X-Run.Place.X)!=dx || Math.Sign(r.Y-Run.Place.Y)!=dy) continue;
            BeginWalk(i);
            break;
        }
        return true;
    }

    void Explore()
    {
        bool active=Run.Scene==Scene.Map && !campPrompt && !largeMap && !confirm;
        if(focus is not {Alive:true}) focus=Run.Team.First(u=>u.Alive);
        hoverRoom=-1;
        g.DrawImageUnscaled(art["hall"],-90,-249);
        Stripe(0,0,1440,163,C(0x13111d,217),C(0x13111d,0));
        Stripe(0,365,1440,128,C(0x14111e,0),C(0x14111e,248));
        Token(Run.HasClapper?"bell":"key",56,52,55);
        Text("树根迷宫",97,37,28,Pale,true,false,Kai);
        Text(Run.HasClapper?"已取回钟舌，可返回酒馆":Run.HasKey?"前往沉钟祭坛，取回钟舌":"在守钟人小屋寻找铜钥匙",98,75,18,Gold,true);
        var current=Run.Place;
        Token(Symbol(current),620,52,53);
        Text(current.Title,660,39,26,Pale,true,false,Kai,250);
        string status=current.Category;
        if(Run.Visited.Contains(Run.Here))
            status+=current.Kind switch {
                RoomKind.Battle=>"  ·  已清场", RoomKind.Treasure=>"  ·  已领取", _=>"  ·  已完成"
            };
        Text(status,661,74,17,Quiet,true);
        if(active) Button(new(1234,23,178,53),"返回酒馆",()=>confirm=true,Ink,19);

        for(int i=0;i<Run.Team.Count;i++)
        {
            var u=Run.Team[i];
            float x=684-i*176;
            var hit=new RectangleF(x-87,185,174,291);
            bool over=active && hit.Contains(Mouse);
            bool selected=focus==u;
            if(active && u.Alive) Register(hit,()=>focus=u);
            if(selected || (over && u.Alive))
                Oval(x,403,147,22,C(0xffd896,30),selected?Gold:Mint,2.5f);
            if(u.Alive) Sprite(u,x,402,179,227,over?6:0);
            else Token("fight",x,375,54);
            if(selected) Diamond(x-66,438,5,Gold);
            Mid(u.Name,x-24,437,18,selected?Gold:u.Alive?Chalk:Sepia,true,Sans,75);
            Mid(u.Alive?$"{u.Hp}/{u.MaxHp}":"阵亡",x+44,437,16,u.Alive?Chalk:Rose,true);
            Bar(u,x,464,141,13);
        }
        if(active)
        {
            var door=new RectangleF(949,145,236,257);
            Register(door,()=>{bag=false; largeMap=true;});
            if(door.Contains(Mouse))
            {
                Frame(new(979,285,176,46),Ink,Gold);
                Mid("查看地图  M",1067,308,18,Chalk,true);
            }
        }

        Footer(491);
        Line(700,517,700,784,Sepia,2);
        if(bag) Backpack(focus,active);
        else FloorPlan(false);
        Button(new(1273,516,143,56),"地图",()=>bag=false,bag?Ink:Teal,20);
        Button(new(1273,584,143,56),"背包  B",()=>bag=true,bag?Teal:Ink,19);
        Button(new(1273,652,143,56),"放大  M",()=>{bag=false;largeMap=true;},Ink,19);
        Mid("已探索",1344,744,16,Quiet,true);
        Mid($"{Run.Visited.Count} / {Expedition.Rooms.Length}",1344,776,21,Gold,true,Numbers);
        ExploreSheet(focus,active);
        string prompt=hoverRoom>=0?RoomHint(hoverRoom):bag?"点击道具使用，按 B 返回地图":"点击相邻房间或走廊前进";
        Mid(prompt,1106,424,20,hoverRoom>=0?Mint:Cream,true,Sans,572);
        Mid(Run.Note,1106,461,18,Gold,false,Sans,572);
        if(Run.Event is { } evt) EncounterChoice(evt);
        else if(campPrompt) CampDialog();
        else if(largeMap) FullMap();
    }
    bool CanDrink(Unit u) => Run.Scene==Scene.Map && Run.Bottles>0 && u.Hp<u.MaxHp && u.Alive;

    void ExploreSheet(Unit u,bool active)
    {
        Portrait(u,106,604,134,Gold);
        Text(u.Name,201,550,28,Pale,true);
        Text(u.Role,202,593,19,TeamChalk(u),true);
        Text($"生命   {u.Hp} / {u.MaxHp}",202,637,17,Chalk,true);
        Bar(u,261,665,121,11);
        Line(352,531,352,681,Sepia,1.5f);

        var skills=Battle.Book(u);
        string? hint=null;
        for(int i=0;i<skills.Count;i++)
        {
            var skill=skills[i];
            var r=new RectangleF(380+i*76,544,65,65);
            bool over=active && r.Contains(Mouse);
            if(over)
            {
                var border=r;
                border.Inflate(4,4);
                Frame(border,Teal,Gold,4,false);
                hint=skill.Name+"    "+skill.Describe(u);
            }
            SkillArt.Draw(g,skill.Id,r,true);
            Mid(skill.Name,r.X+r.Width/2,644,17,over?Gold:Chalk,true);
        }
        Line(31,696,670,696,Sepia,1.5f);
        if(Run.Scene==Scene.Corridor)
        {
            RoadInstructions(hint);
            return;
        }
        Token("potion",54,755,52);
        var drink=new RectangleF(84,727,141,55);
        bool can=CanDrink(u);
        var doseHit=RectangleF.FromLTRB(29,721,drink.Right,788);
        if(active && can) Register(doseHit,()=>Run.Drink(u));
        if(active && doseHit.Contains(Mouse))
            hint=Run.Bottles==0?"药剂已用完":can?$"为{u.Name}恢复最多 {Expedition.Cure} 点生命":$"{u.Name}的生命已满";
        Frame(drink,can&&active?Teal:Ink,can?Gold:Sepia,6,false);
        Mid($"用药  × {Run.Bottles}",155,754,18,can?Pale:Quiet,true);

        Token("tent",283,754,59);
        var camp=new RectangleF(322,727,163,55);
        var kitHit=RectangleF.FromLTRB(252,721,camp.Right,788);
        if(active && HasCampKit) Register(kitHit,AskCamp);
        if(active && kitHit.Contains(Mouse))
            hint=Run.CanCamp?$"使用一份扎营用品，每位存活队员恢复最多 {Expedition.CampHeal} 点生命":Run.CampBlock;
        Frame(camp,Run.CanCamp&&active?Teal:Ink,HasCampKit?Gold:Sepia,6,false);
        Mid($"扎营  × {Run.CampKits}   C",404,754,18,HasCampKit?Pale:Quiet,true);
        Token("coin",552,754,45);
        Text($"{Run.Loot}",587,754,22,Gold,true,false,Numbers);
        if(hint!=null)
        {
            Frame(new(37,409,666,69),Ink,Gold,8,false);
            Mid(hint,370,443,19,Cream,true,Sans,630);
        }
    }
}
