namespace Bellfall;

internal sealed partial class Storybook
{
    const float DefaultAngle=.39f, DefaultTilt=.115f;
    internal float DepthAngle { get; private set; }=DefaultAngle;
    float tilt=DefaultTilt;
    internal float DepthSlope => .55f+.45f*(tilt-.08f)/.10f;

    // The three sheets share one orthographic camera. Reserve a small gap
    // between them for the shafts, even at the steepest viewing angle.
    void DrawDepth()
    {
        SyncFloor();
        var area=MapArea;
        if(Run.Scene is Scene.Map or Scene.Corridor) Register(area,PressMap);
        var state=g.Save();
        g.SetClip(area,System.Drawing.Drawing2D.CombineMode.Intersect);
        Box(area,C(0x191921));
        var (s,c)=MathF.SinCos(DepthAngle);
        int maxX=Expedition.Rooms.Max(r=>r.X), maxY=Expedition.Rooms.Max(r=>r.Y);
        float band=area.Height/Expedition.FloorNames.Length;
        float left=area.Left+145, cx=(left+area.Right)/2;
        float unit=(area.Right-left-16)/MathF.Sqrt(MathF.Pow(maxX+.6f,2)+MathF.Pow(maxY+.6f,2));
        float extent=(maxX+.6f)*Math.Abs(s)+(maxY+.6f)*Math.Abs(c);
        float rise=(band-12)*DepthSlope/extent;
        float Center(int level)=>area.Top+band*(level+.5f);
        PointF Project(float x,float y,int level)
        {
            x-=maxX*.5f;
            y-=maxY*.5f;
            return new(cx+(x*c-y*s)*unit,Center(level)+(x*s+y*c)*rise);
        }

        var points=new PointF[Expedition.Rooms.Length];
        int over=-1;
        float nearest=10;
        for(int i=0;i<points.Length;i++)
        {
            var r=Run.RoomAt(i);
            var p=points[i]=Project(r.X,r.Y,r.Floor);
            float distance=Math.Abs(p.X-Mouse.X)+Math.Abs(p.Y-Mouse.Y);
            if(area.Contains(Mouse) && distance<nearest) { over=i; nearest=distance; }
        }

        for(int floor=0;floor<Expedition.FloorNames.Length;floor++)
        {
            PointF P(float x,float y)=>Project(x,y,floor);
            bool current=floor==Run.Floor;
            Color tint=floor switch {0=>Mint,1=>C(0xdda28b),_=>C(0xb5a5db)};
            var plate=new[]{P(-.3f,-.3f),P(maxX+.3f,-.3f),P(maxX+.3f,maxY+.3f),P(-.3f,maxY+.3f)};
            Shape(C(0x111019),plate.Select(p=>new PointF(p.X,p.Y+3)).ToArray());
            Shape(Color.FromArgb(current?38:24,tint),plate);
            using var rim=new Pen(Color.FromArgb(126,tint),1.25f);
            using var grid=new Pen(Color.FromArgb(32,tint),1);
            g.DrawPolygon(rim,plate);
            for(int x=0;x<=maxX;x++) g.DrawLine(grid,P(x,-.3f),P(x,maxY+.3f));
            for(int y=0;y<=maxY;y++) g.DrawLine(grid,P(-.3f,y),P(maxX+.3f,y));
            float cy=Center(floor);
            int visited=Run.Visited.Count(i=>Run.RoomAt(i).Floor==floor);
            int count=Expedition.Rooms.Count(r=>r.Floor==floor);
            Line(area.Left+10,cy-21,area.Left+10,cy+21,current?Gold:tint,2);
            Text($"B{floor+1}  {Expedition.FloorNames[floor]}",area.Left+21,cy-10,16,current?Gold:tint,true);
            Text($"已探索 {visited} / {count}",area.Left+21,cy+11,14,Quiet,true);
            if(current) Diamond(area.Left+131,cy-10,4,Gold);
        }

        using var routePen=new Pen(C(0x777082),1.6f);
        foreach(var (a,b) in Expedition.Links)
        {
            bool walking=Run.Scene==Scene.Corridor &&
                ((Run.Here==a && Run.Destination==b) || (Run.Here==b && Run.Destination==a));
            routePen.Color=walking?Mint:Run.Traversed(a,b)?C(0xc3a984):C(0x777082);
            routePen.Width=walking?3:1.6f;
            g.DrawLine(routePen,points[a],points[b]);
        }

        // Route overlapping shafts around the rooms that would hide them
        // when the player turns the camera to a cardinal direction.
        var shafts=new List<(int floor,float x)>();
        for(int i=0;i<points.Length;i++)
        {
            int j=Run.StairTarget(i);
            if(j<=i || (!Run.Known(i) && !Run.Known(j))) continue;
            var p=points[i]; var q=points[j];
            int floor=Run.RoomAt(i).Floor;
            float x=p.X;
            foreach(int offset in new[]{0,-16,16,-27,27,-40,40})
            {
                float lane=p.X+offset;
                if(lane<left || lane>area.Right-10 || shafts.Any(v=>v.floor==floor && Math.Abs(v.x-lane)<12)) continue;
                if(points.Any(r=>r.Y>p.Y+1 && r.Y<q.Y-1 && Math.Abs(r.X-lane)<9)) continue;
                x=lane;
                break;
            }
            shafts.Add((floor,x));
            var color=over==i || over==j?Pale:Gold;
            PointF[] path=[p,new(x,p.Y+4),new(x,q.Y-4),q];
            using var shadow=new Pen(C(0x221719),5);
            using var stroke=new Pen(color,2.5f);
            g.DrawLines(shadow,path);
            g.DrawLines(stroke,path);
            float y=Center(floor)+band*.5f;
            Shape(color,new(x-4,y-1),new(x,y-5),new(x+4,y-1));
            Shape(color,new(x-4,y+1),new(x,y+5),new(x+4,y+1));
        }

        for(int i=0;i<points.Length;i++)
        {
            var p=points[i];
            bool known=Run.Known(i), visited=Run.Visited.Contains(i);
            bool stairs=known && Run.StairTarget(i)>=0;
            float d=known?Math.Min(10,rise):6;
            Box(Square(p,d+2),C(0x15131a));
            Box(Square(p,d),over==i?Pale:stairs?Gold:visited?Mint:known?Quiet:Muted);
            if(!visited && !stairs) Box(Square(p,d-3),Ink);
            if(stairs) Token("stairs",p.X,p.Y,d);
        }
        var party=Run.Scene==Scene.Corridor?
            Between(points[Run.Here],points[Run.Destination],RoadPosition/Run.Road!.Length):points[Run.Here];
        Oval(party.X,party.Y,16,16,Ink,Gold,2);
        Diamond(party.X,party.Y,5,Gold);
        g.Restore(state);
        MapCaption=over>=0?RoomHint(over):$"双向通道 {shafts.Count}  ·  拖动旋转和调整俯角";
    }
}
