namespace Bellfall;

internal sealed partial class Storybook
{
    internal const int ForwardMs=2000, BackwardMs=3000;
    readonly List<(Keys Key,int Direction)> roadControls=[];
    long travelSample;
    readonly int[] travelHp=new int[4];
    long? turnTime;
    int Walking => roadControls.Count==0 ? 0 : roadControls[^1].Direction;
    float RoadPosition => (float)Run.Position/Corridor.Span;

    internal void StopTravel()
    {
        roadControls.Clear();
        roomControls.Clear();
    }

    void LeaveRoad()
    {
        ChangeScene();
        Array.Clear(travelHp);
    }

    void HoldRoad(Keys key,int direction)
    {
        TravelTick();
        if(Run.Road==null || !Run.CanMove(direction) || roadControls.Any(c=>c.Key==key)) return;
        roadControls.Add((key,direction));
        travelSample=Now;
    }

    internal bool Release(Keys key)
    {
        if(roomControls.Any(c=>c.Key==key))
        {
            RoomTick();
            roomControls.RemoveAll(c=>c.Key==key);
            return true;
        }
        if(!roadControls.Any(c=>c.Key==key)) return false;
        // A key can be pressed and released entirely between two timer ticks.
        TravelTick();
        if(Run.Road==null) return true;
        roadControls.RemoveAll(c=>c.Key==key);
        if(!Run.CanMove(Walking)) StopTravel();
        return true;
    }

    bool TravelTick()
    {
        int direction=Walking;
        if(Run.Road==null) return false;
        long now=Now;
        bool redraw=turnTime.HasValue;
        if(now-turnTime>=850) turnTime=null;
        if(direction==0) return redraw;
        int elapsed=(int)Math.Clamp(now-travelSample,0,Run.Road.Length*BackwardMs);
        travelSample=now;
        int speed=direction>0 ? Corridor.Span/ForwardMs : -Corridor.Span/BackwardMs;
        int before=Run.TravelTurns;
        Span<int> hp=stackalloc int[Run.Team.Count];
        for(int i=0;i<hp.Length;i++) hp[i]=Run.Team[i].Hp;
        Run.MoveBy(elapsed*speed);
        // A single long frame can reach a pit. Its landing consumes the
        // entire input sample, including any held keys or mouse button.
        if(Run.Road==null)
        {
            LeaveRoad();
            return true;
        }
        if(before!=Run.TravelTurns)
        {
            turnTime=now;
            for(int i=0;i<hp.Length;i++) travelHp[i]=Run.Team[i].Hp-hp[i];
        }
        if(!Run.CanMove(direction)) StopTravel();
        return true;
    }

    void UseRoadObject((Feature Feature,int Tile)? clicked=null)
    {
        TravelTick();
        if(Run.Road==null || Run.Nearby==Feature.Empty) return;
        // A delayed mouse event must not activate a different prop or door.
        // Keyboard interaction still uses the party's current position.
        if(clicked is { } target && target!=(Run.Nearby,Run.Position/Corridor.Span)) return;
        Run.Interact();
        if(Run.Road==null) LeaveRoad();
        if(Run.Scene==Scene.Fight)
        {
            actingHero=null;
            PickFirst();
        }
    }

    static string RoadToken(Feature feature) => feature switch
    {
        Feature.Satchel=>"satchel", Feature.Lantern=>"lantern",
        Feature.Rope=>"rope", Feature.Hole=>"hole", Feature.Pit=>"pit", _=>""
    };

    void RoadScene()
    {
        var road=Run.Road!;
        float position=RoadPosition;
        // Let the party walk into the camera and out towards the far door.
        float lead=771-Math.Max(0,85-position*TileWidth)+Math.Max(0,130-(road.Length-position)*TileWidth);
        int origin=(int)MathF.Round(lead-position*TileWidth);
        focus=Selected;
        int living=Run.Team.Count(u=>u.Alive);
        float behind=lead-(living-1)*RankGap-65;
        float ahead=lead+72;
        if(Run.CanMove(-1)) Register(new(0,92,behind,441),()=>HoldRoad(Keys.LButton,-1));
        if(Run.CanMove(1)) Register(new(ahead,92,1440-ahead,441),()=>HoldRoad(Keys.LButton,1));

        RoadBackdrop(origin,road.Length);
        if(Run.LightTurns>0) g.DrawImageUnscaled(art["glow"],(int)lead-356,85);
        RoadProps(origin);
        if(Run.Nearby==Feature.Door) RoadPrompt(origin);
        RoadParty(lead,position);
        if(Run.Nearby!=Feature.Door) RoadPrompt(origin);
        if(Mouse.Y is >92 and <535 && gearMember==null)
        {
            if(Mouse.X>=0 && Mouse.X<behind && Run.CanMove(-1)) RoadArrow(34,-1);
            if(Mouse.X>ahead && Mouse.X<1440 && Run.CanMove(1)) RoadArrow(1406,1);
        }

        var goal=Run.RoomAt(Run.Destination);
        Token(Symbol(Run.Place),54,52,45);
        Text(Run.Place.Title,92,38,25,Pale,true,false,Kai);
        Text($"来路  ·  第 {Run.Floor+1} 层  {Expedition.FloorNames[Run.Floor]}",93,72,16,Quiet,true);
        Token(Symbol(goal),1200,52,48);
        Text(goal.Title,1237,38,25,Pale,true,false,Kai);
        Text("前往  ·  "+goal.Category,1238,72,16,Quiet,true);
        if(Run.LightTurns>0)
        {
            Token("lantern",720,47,61);
            Mid($"灯火还剩 {Run.LightTurns} 回合",720,95,17,Gold,true);
        }

        FieldPanel(gearMember==null);
    }

    string RoadInstructions(out bool danger)
    {
        int tile=Run.Position/Corridor.Span;
        danger=tile<Run.Road!.Length && Run.CellAt(tile) is { Feature:Feature.Pit, Available:true };
        string prompt=Run.Nearby switch
        {
            Feature.Door when Run.Position==0=>"向右出发，或按 W 返回"+Run.Place.Title,
            Feature.Door=>"按 W 进入"+Run.RoomAt(Run.Destination).Title,
            Feature.Lantern=>"点亮提灯，接下来 4 回合每位存活队员每回合恢复 1 点生命",
            Feature.Satchel=>"遗落的行囊  ·  可以搜寻金币和装备",
            Feature.Rope or Feature.Hole=>$"按 W 单向下到{Expedition.FloorNames[Run.Floor+1]}，返回本层需另找楼梯",
            _ when danger=>"前方是陷落陷阱，踩中就会坠入下层。按住 A 可折返",
            _=>Run.Note.Length>0?Run.Note:"按住队伍前方或后方的地面行走，松开即停"
        };
        return prompt;
    }

    void RoadArrow(float x,int direction)
    {
        for(int n=0;n<2;n++)
        {
            float center=x-direction*13*n;
            Line(center-direction*9,330,center,341,Gold,3);
            Line(center-direction*9,352,center,341,Gold,3);
        }
    }

    const int TileWidth=712, ArchX=1130, RearDoor=528, RankGap=165;

    // Only the end panels contain arches. Alternate the seamless, doorless
    // wall section in between, so a painted doorway always means a real exit.
    void RoadBackdrop(int origin,int count)
    {
        int join=origin-RearDoor+ArchX;
        var hall=art["hall"];
        var reverse=art["hall-reverse"];
        g.DrawImageUnscaled(reverse,join-hall.Width,-221);
        for(int i=0;i<count-2;i++,join+=TileWidth)
        {
            if(join+TileWidth<=0 || join>=1440) continue;
            var state=g.Save();
            g.SetClip(new Rectangle(join,0,TileWidth,536));
            if(i%2==0) g.DrawImageUnscaled(hall,join,-221);
            else g.DrawImageUnscaled(reverse,join+TileWidth-hall.Width,-221);
            g.Restore(state);
        }
        g.DrawImageUnscaled(hall,join,-221);
        Stripe(0,0,1440,171,C(0x12121e,246),C(0x12121e,0));
        Stripe(0,378,1440,158,C(0x14111e,0),C(0x14111e,246));
        Stripe(0,0,205,536,C(0x100d1b,170),C(0x100d1b,0),true);
        Stripe(1235,0,205,536,C(0x100d1b,0),C(0x100d1b,170),true);
        var foreground=art["rubble"];
        int scroll=(int)((686-origin)*1.3f)%foreground.Width;
        g.DrawImageUnscaled(foreground,-scroll,481);
        g.DrawImageUnscaled(foreground,foreground.Width-scroll,481);
    }

    // Even at the last moment of interaction keep the item clear of the leader.
    static int PropX(int origin,int i) => origin+134+TileWidth*Corridor.Reach/Corridor.Span+i*TileWidth+TileWidth/2;

    void RoadProps(int origin)
    {
        for(int i=0;i<Run.Road!.Length;i++)
        {
            var cell=Run.CellAt(i);
            if(!cell.Available) continue;
            // Unlike optional objects the trap sits exactly under the
            // leader's feet when the middle of its tile is reached.
            if(cell.Feature==Feature.Pit)
            {
                int pit=origin+i*TileWidth+TileWidth/2;
                if(pit is >= -100 and <=1540)
                {
                    Oval(pit,430,184,23,C(0x190e1b,190));
                    Token("pit",pit,368,166);
                    float label=Math.Clamp(pit,955,1290);
                    Box(new(label-134,121,268,43),C(0x241725,220));
                    Mid("陷落陷阱  ·  踩中即坠落",label,142,20,Rose,true);
                    Line(label-96,164,label+96,164,Ruby,2);
                }
                continue;
            }
            int x=PropX(origin,i);
            if(x< -100 || x>1540) continue;
            bool lamp=cell.Feature==Feature.Lantern;
            bool nearby=Run.Nearby==cell.Feature && i==Run.Position/Corridor.Span;
            if(lamp || nearby) scaled.Draw(g,art["glow"],new RectangleF(x-150,215,300,244));
            Oval(x,424,145,16,C(0x120e1b,136));
            Token(RoadToken(cell.Feature),x,369,lamp?134:129);
        }
    }

    void RoadParty(float lead,float position)
    {
        int rank=0;
        for(int i=0;i<Run.Team.Count;i++)
        {
            var u=Run.Team[i];
            if(!u.Alive) continue;
            float x=lead-rank*RankGap;
            var bounds=new RectangleF(x-73,211,146,274);
            Register(bounds,()=>focus=u);
            bool selected=focus==u;
            if(selected || bounds.Contains(Mouse))
                Oval(x,435,149,22,C(0xffd896,30),selected?Gold:Mint,2);
            WalkingSprite(u,x,433,Walking!=0,position*3.5f+rank*.16f);
            Bar(u,x,465,132,11);
            if(u.Bleed>0 || u.Poison>0)
            {
                string condition=(u.Bleed>0?$"流血 {u.Bleed}  ":"")+(u.Poison>0?$"中毒 {u.Poison}":"");
                Frame(new(x-69,136,138,34),Ink,Rose,7,false);
                Mid(condition.Trim(),x,153,16,Rose,true);
            }
            if(turnTime is long started && travelHp[i]!=0)
            {
                float y=193-(Now-started)*.012f;
                string change=travelHp[i].ToString("+0;-0");
                Mid(change,x+1,y+2,26,Ink,true,Numbers);
                Mid(change,x,y,26,travelHp[i]>0?Mint:Rose,true,Numbers);
            }
            rank++;
        }
    }

    void RoadPrompt(int origin)
    {
        var feature=Run.Nearby;
        if(feature==Feature.Empty) return;
        bool door=feature==Feature.Door;
        bool back=Run.Position==0;
        int x=door ? origin-RearDoor+(back?0:2*ArchX+(Run.Road!.Length-2)*TileWidth)
            : PropX(origin,Run.Position/Corridor.Span);
        string label=feature switch
        {
            Feature.Door=>back?"返回":"进入",
            Feature.Lantern=>"点亮提灯",
            Feature.Rope=>"沿绳下行",
            Feature.Hole=>"跃入孔洞",
            _=>"搜索行囊"
        };
        var target=door ? new RectangleF(x-142,108,284,283) : new RectangleF(x-76,290,152,148);
        var tip=new RectangleF(x-87,door?104:219,174,46);
        int tile=Run.Position/Corridor.Span;
        void ClickTarget()=>UseRoadObject((feature,tile));
        Register(target,ClickTarget);
        Register(tip,ClickTarget);
        Frame(tip,target.Contains(Mouse)||tip.Contains(Mouse)?Teal:Ink,Gold,8);
        Mid(label+"   W",x,tip.Top+22,19,Gold,true);
        Shape(Gold,new(x-7,tip.Bottom+2),new(x+7,tip.Bottom+2),new(x,tip.Bottom+11));
    }
}
