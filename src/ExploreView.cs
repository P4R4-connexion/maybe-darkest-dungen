namespace Bellfall;

internal sealed partial class Storybook
{
    Unit? focus;
    bool campPrompt;
    internal Unit Selected=>focus is { Alive:true } && Run.Team.Contains(focus)
        ?focus:focus=Run.Team.First(u=>u.Alive);

    void CycleMember(int step)
    {
        int i=Run.Team.IndexOf(Selected), count=Run.Team.Count;
        do i=(i+step+count)%count; while(!Run.Team[i].Alive);
        focus=Run.Team[i];
    }

    // Only a released click on the current floor can choose a corridor.
    void BeginWalk(int next)
    {
        Run.Walk(next);
        if(Run.Scene==Scene.Corridor) ChangeScene();
    }

    void TakeStairs()
    {
        if(Run.Scene!=Scene.Map || Run.StairTarget(Run.Here)<0) return;
        Run.UseStairs();
        ChangeScene();
    }

    bool HasCampKit => Run.Scene==Scene.Map && Run.CampKits>0;
    bool CanDrink(Unit u) => Run.Scene==Scene.Map && Run.Bottles>0 && u.Hp<u.MaxHp && u.Alive;

    void AskCamp()
    {
        if(!PauseForPanel()) return;
        if(HasCampKit) campPrompt=true;
        else if(Run.Scene==Scene.Map) panel=PanelTab.Bag;
    }

    void PitchCamp()
    {
        if(!Run.CanCamp) return;
        Run.Camp();
        campPrompt=false;
    }

    bool ExploreKey(Keys key)
    {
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
        switch(key)
        {
            case Keys.Q: CycleMember(-1); return true;
            case Keys.E: CycleMember(1); return true;
            case Keys.M: SwitchTab(PanelTab.Floor); return true;
            case Keys.V: SwitchTab(PanelTab.Depth); return true;
            case Keys.B: SwitchTab(panel==PanelTab.Bag?PanelTab.Floor:PanelTab.Bag); return true;
            case Keys.Escape: case Keys.RButton:
                if(panel!=PanelTab.Floor)
                {
                    SwitchTab(PanelTab.Floor);
                    return true;
                }
                // Settle movement through this input, including any pit crossed
                // since the last frame. Never pass Escape on to the landing room.
                if(!PauseForPanel()) return true;
                return Run.Scene==Scene.Corridor;
        }
        if(Run.Scene==Scene.Corridor)
        {
            if(key is Keys.D or Keys.Right) HoldRoad(key,1);
            else if(key is Keys.A or Keys.Left) HoldRoad(key,-1);
            else if(key is Keys.W or Keys.Up or Keys.Enter or Keys.Space) UseRoadObject();
            return true;
        }
        switch(key)
        {
            case Keys.D: case Keys.Right: HoldRoom(key,1); break;
            case Keys.A: case Keys.Left: HoldRoom(key,-1); break;
            case Keys.W: case Keys.Up: HoldRoom(key,0,-1); break;
            case Keys.S: case Keys.Down: HoldRoom(key,0,1); break;
            case Keys.C: AskCamp(); break;
        }
        return true;
    }

    void RoomBackdrop()
    {
        g.DrawImageUnscaled(art["hall"],-90,-249);
        Stripe(0,0,1440,163,C(0x13111d,217),C(0x13111d,0));
        Stripe(0,380,1440,166,C(0x14111e,0),C(0x14111e,248));
    }

    RectangleF RoomMemberBox(int i)=>new(RoomLead.X-i*RoomGap-87,RoomLead.Y-232,174,300);

    void Explore()
    {
        bool active=Run.Scene==Scene.Map && !campPrompt && !confirm && gearMember==null;
        DrawLayer(roomLayer,new Rectangle(0,0,1440,535),RoomBackdrop);
        Token(Run.HasClapper?"bell":"key",56,52,55);
        Text($"第 {Run.Floor+1} 层  ·  {Expedition.FloorNames[Run.Floor]}",97,37,28,Pale,true,false,Kai);
        Text(Run.HasClapper?"已取回钟舌，可返回酒馆":Run.HasKey?"前往第 1 层沉钟祭坛，取回钟舌":"在第 1 层守钟人小屋寻找铜钥匙",98,75,18,Gold,true);
        var current=Run.Place;
        Token(Symbol(current),620,52,53);
        Text(current.Title,660,39,26,Pale,true,false,Kai,250);
        string status=current.Category;
        if(Run.Visited.Contains(Run.Here))
            status+=current.Kind switch {
                RoomKind.Battle=>"  ·  已清场", RoomKind.Treasure=>"  ·  已领取",
                RoomKind.Passage=>"  ·  双向通行", RoomKind.Landing=>"  ·  安全", _=>"  ·  已完成"
            };
        Text(status,661,74,17,Quiet,true);
        if(active) Button(new(1234,23,178,53),"返回酒馆",()=>{ StopTravel(); confirm=true; },Ink,19);

        float foot=RoomLead.Y, rear=RoomLead.X-(Run.Team.Count-1)*RoomGap;
        if(active)
        {
            Register(new(0,107,rear-87,419),()=>HoldRoom(Keys.LButton,-1));
            Register(new(RoomLead.X+87,107,1353-RoomLead.X,419),()=>HoldRoom(Keys.LButton,1));
        }
        int exit=Run.StairTarget(Run.Here);
        if(exit>=0)
        {
            var dest=Run.RoomAt(exit);
            var stair=new RectangleF(927,155,238,257);
            if(active) Register(stair,TakeStairs);
            Token("stairs",1046,301,140);
            string label=dest.Floor>Run.Floor?"下行":"上行";
            Button(new(891,106,310,53),$"{label}  ·  第 {dest.Floor+1} 层  {dest.Title}",TakeStairs,Teal,19,active);
        }
        for(int i=0;i<Run.Team.Count;i++)
        {
            var u=Run.Team[i];
            float x=RoomLead.X-i*RoomGap;
            var hit=RoomMemberBox(i);
            bool over=active && hit.Contains(Mouse);
            bool selected=Selected==u;
            if(active && u.Alive) Register(hit,()=>
            {
                StopTravel();
                focus=movingMember=u;
            });
            if(selected || (over && u.Alive))
                Oval(x,foot+1,147,22,C(0xffd896,30),selected?Gold:Mint,2.5f);
            if(u.Alive) WalkingSprite(u,x,foot,MovingInRoom,stride+i*.16f,over?5:0);
            else Token("fight",x,foot-27,54);
            if(selected) Diamond(x-66,foot+36,5,Gold);
            Mid(u.Name,x-24,foot+35,18,selected?Gold:u.Alive?Chalk:Sepia,true,Sans,75);
            Mid(u.Alive?$"{u.Hp}/{u.MaxHp}":"阵亡",x+44,foot+35,16,u.Alive?Chalk:Rose,true);
            Bar(u,x,foot+60,141,12);
        }
        FieldPanel(active);
        if(movingMember!=null && !RoomMemberBox(Run.Team.IndexOf(movingMember)).Contains(Mouse))
            Portrait(movingMember,Math.Clamp(Mouse.X+32,35,1405),Math.Clamp(Mouse.Y-20,35,775),58,Gold);
        if(Run.Event is { } evt) EncounterChoice(evt);
        else if(campPrompt) CampDialog();
    }

    void WalkingSprite(Unit u,float x,float foot,bool walking,float phase,float lift=0)
    {
        phase%=1;
        string pose=!walking?"":phase switch { <.25f=>"stride", <.5f=>"step", <.75f=>"", _=>"step" };
        if(walking) lift+=5*MathF.Pow(MathF.Sin(phase*MathF.Tau),2);
        Sprite(u,x,foot,178,222,lift,pose);
    }
}
