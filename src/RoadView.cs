namespace Bellfall;

internal sealed partial class Storybook
{
    internal const int StepMs=520;
    readonly Dictionary<Keys,int> roadControls=[];
    long stepStart;
    int walking;
    float RoadPosition => Run.Step+walking*Math.Clamp((Now-stepStart)/(float)StepMs,0,1);
    int Direction => Math.Sign(roadControls.Values.Sum());

    internal void StopTravel()
    {
        roadControls.Clear();
        walking=0;
    }

    void HoldRoad(Keys key,int direction)
    {
        if(walking==0 && !Run.CanMove(direction)) return;
        roadControls[key]=direction;
        if(walking!=0 || !Run.CanMove(Direction)) return;
        walking=Direction;
        stepStart=Now;
    }

    internal bool Release(Keys key) => roadControls.Remove(key);

    bool TravelTick()
    {
        if(walking==0) return false;
        if(Now-stepStart<StepMs) return true;
        Run.Advance(walking);
        // Stop on unused objects and doors for an explicit interaction. A tap
        // commits one tile. Only a still-held control can start the next one.
        if(Run.CellAt(Run.Step).Available || !Run.CanMove(Direction)) StopTravel();
        else { walking=Direction; stepStart=Now; }
        return true;
    }

    void UseRoadCell()
    {
        if(walking!=0 || Run.Scene!=Scene.Corridor) return;
        StopTravel();
        Run.Interact();
        if(Run.Scene==Scene.Fight)
        {
            actingHero=null;
            PickFirst();
        }
    }

    static string RoadToken(Feature feature) => feature switch
    {
        Feature.Door=>"entry", Feature.Satchel=>"satchel", Feature.Lantern=>"lantern", _=>""
    };

    void RoadScene()
    {
        float position=RoadPosition;
        int offset=(int)(position*125)%1620;
        g.DrawImageUnscaled(art["hall"],-offset,-249);
        if(offset>180)
        {
            int seam=1620-offset;
            g.DrawImageUnscaled(art["hall"],seam,-249);
            Stripe(seam-45,0,45,390,C(0x14111e,0),C(0x14111e,240),true);
            Stripe(seam,0,45,390,C(0x14111e,240),C(0x14111e,0),true);
        }
        Stripe(0,0,1440,160,C(0x12121e,244),C(0x12121e,0));
        Stripe(0,368,1440,124,C(0x14111e,0),C(0x14111e,246));
        var goal=Expedition.Rooms[Run.Destination];
        Token(Symbol(Run.Place),54,53,47);
        Text(Run.Place.Title,92,39,25,Pale,true,false,Kai);
        Text("来路",93,72,16,Quiet,true);
        Token(Symbol(goal),1215,53,49);
        Text(goal.Title,1254,39,25,Pale,true,false,Kai);
        Text(goal.Category,1255,72,16,Quiet,true);
        Frame(new(519,21,402,58),Ink,Gold);
        Mid($"走廊   {Run.Step} / {Run.Steps} 格     ·     探索 {Run.TravelTurns} 回合",720,49,20,Cream,true);

        // Objects, flagstones and the wall scroll at different depths.
        for(int i=0;i<=Run.Steps;i++)
        {
            float x=777+(i-position)*213;
            if(x< -120 || x>1560) continue;
            var cell=Run.CellAt(i);
            bool here=i==Run.Step && walking==0;
            bool door=cell.Feature==Feature.Door;
            if(cell.Seen && cell.Available)
            {
                float size=door?132:91;
                Oval(x,386,115,14,C(0x130f1e,153));
                if(here) Oval(x,342,144,130,C(0xffbf62,34));
                Token(RoadToken(cell.Feature),x,395-size*.5f,size);
                if(here)
                {
                    var button=new RectangleF(x-77,216,154,182);
                    Register(button,UseRoadCell);
                    Frame(new(x-49,door?207:244,98,37),button.Contains(Mouse)?Teal:Ink,Gold,7,false);
                    Mid(door?"进入  E":"调查  E",x,door?225:262,17,Gold,true);
                }
            }
            var tile=new RectangleF(x-98,412,196,55);
            int dir=i-Run.Step;
            bool next=walking==0 && Run.CanMove(dir);
            if(next) Register(tile,()=>HoldRoad(Keys.LButton,dir));
            if(here && cell.Available) Register(tile,UseRoadCell);
            Frame(tile,here?Teal:Ink,here?Gold:next&&tile.Contains(Mouse)?Mint:Sepia,12,false);
            Mid(door?(i==0?"起点":"终点"):cell.Used?$"第 {i} 格  ·  已调查":$"第 {i} 格",
                x,439,17,here?Gold:Quiet,true);
        }
        int rank=0;
        foreach(var u in Run.Team.Where(u=>u.Alive))
        {
            float x=596-rank*158;
            float phase=(position*2+rank*.16f)%1;
            string pose=walking==0?"":phase switch { <.25f=>"stride", <.5f=>"step", <.75f=>"", _=>"step" };
            float lift=walking==0?0:6*MathF.Pow(MathF.Sin(phase*MathF.Tau),2);
            Sprite(u,x,396,162,197,lift,pose);
            Bar(u,x,399,111,9);
            if(u.Bleed>0 || u.Poison>0)
            {
                string condition=(u.Bleed>0?$"流血 {u.Bleed}  ":"")+(u.Poison>0?$"中毒 {u.Poison}":"");
                Frame(new(x-69,153,138,34),Ink,Rose,7,false);
                Mid(condition.Trim(),x,170,16,Rose,true);
            }
            rank++;
        }

        Footer(491);
        Line(700,517,700,784,Sepia,2);
        FloorPlan(false);
        Mid("战利品",1344,528,18,Quiet,true);
        Token("coin",1314,563,37);
        Text(Run.Loot.ToString(),1344,562,21,Gold,true);
        Mid($"装备  {Run.Finds} 件",1344,598,16,Mint,true);
        Line(1285,621,1404,621,Sepia,2);
        Token("lantern",1344,675,68);
        Mid(Run.LightTurns>0?$"灯火  {Run.LightTurns} 回合":"灯火未亮",1344,734,17,Run.LightTurns>0?Gold:Quiet,true);
        if(Run.LightTurns>0) Mid("每格回复 1",1344,771,16,Mint,true);

        Text("走廊地图",34,536,25,Cream,true,false,Kai);
        Text("点按走一格，按住连续走。每格结算一回合。",205,536,17,Quiet);
        float pitch=598f/Run.Steps;
        Line(52,600,650,600,Sepia,3);
        for(int i=0;i<=Run.Steps;i++)
        {
            var cell=Run.CellAt(i);
            float x=52+i*pitch;
            float d=Math.Min(37,pitch-3);
            var box=Square(new(x,600),d);
            Box(box,cell.Seen?Teal:Ink);
            using var border=new Pen(i==Run.Step?Gold:cell.Seen?Mint:Sepia,2);
            g.DrawRectangle(border,box);
            if(cell.Available && (cell.Seen || cell.Feature==Feature.Door))
                Token(RoadToken(cell.Feature),x,600,d-2);
            else if(cell.Used) Diamond(x,600,5,Sepia);
            else if(!cell.Seen) Mid("?",x,600,14,Quiet,true);
        }
        float marker=52+pitch*position;
        Shape(Gold,new(marker-9,565),new(marker+9,565),new(marker,578));
        Cell current=Run.CellAt(Run.Step);
        string label=current.Feature switch {
            Feature.Door=>Run.Step==0?"返回起点":"进入房间",
            Feature.Lantern=>"点亮提灯",Feature.Satchel=>"搜索行囊",_=>"调查" };
        string hint=walking!=0?(Run.Note.Length==0?"行进中":Run.Note):current.Available?current.Feature switch {
            Feature.Door=>Run.Step==0?"按 D 或 → 出发，按 E 返回原房间":$"按 E 进入{goal.Title}",
            Feature.Lantern=>"旧提灯    ·    点亮后，接下来 4 格每人每格恢复 1 点生命",
            _=>"遗落的行囊    ·    可以在此搜索战利品" }:
            Run.Note.Length>0?Run.Note:"按 A / D 或 ← / → 移动，遇到物件会停步";
        Mid(hint,350,660,19,Gold,true,Sans,639);
        Button(new(32,712,190,64),"←  后退  A",()=>HoldRoad(Keys.LButton,-1),
            walking<0?Teal:Ink,20,Run.CanMove(-1));
        Button(new(240,712,219,64),label+"  E",UseRoadCell,Teal,20,current.Available && walking==0);
        Button(new(477,712,190,64),"D  前进  →",()=>HoldRoad(Keys.LButton,1),
            walking>0?Teal:Ink,20,Run.CanMove(1));
    }
}
