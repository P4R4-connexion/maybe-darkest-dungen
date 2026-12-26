namespace Bellfall;

internal sealed partial class Storybook
{
    // Both views and hit testing project the same topology. There is no second route graph.
    internal static PointF RoomCenter(int i,bool full)
    {
        var r=Expedition.Rooms[i];
        return full ? new(266+227*r.X,158+156*r.Y) : new(777+105*r.X,539+74*r.Y);
    }

    static string Symbol(Room room) => room.Kind switch
    {
        RoomKind.Battle=>room.IsBoss ? "boss" : "fight",
        RoomKind.Treasure=>"cache",
        _=>"event"
    };

    static PointF Between(PointF a,PointF b,float t) => new(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t);

    static RectangleF Square(PointF p,float d) => new(p.X-d/2,p.Y-d/2,d,d);

    // One square per actual corridor tile. Project the walkable distance from
    // the edge of one room to the other, in either direction on either axis.
    static PointF AlongRoad(int a,int b,bool full,float progress)
    {
        var p=RoomCenter(a,full); var q=RoomCenter(b,full);
        float padding=RoomSize(full)/2/(Math.Abs(q.X-p.X)+Math.Abs(q.Y-p.Y));
        return Between(p,q,padding+progress*(1-2*padding));
    }

    static float RoomSize(bool full) => full?76:34;

    static RectangleF RoomLabel(int i)
    {
        var room=Expedition.Rooms[i];
        var p=RoomCenter(i,true);
        float width=room.Title.Length*18+16;
        bool south=Expedition.Links.Any(e=>
            e.A==i && Expedition.Rooms[e.B].Y>room.Y || e.B==i && Expedition.Rooms[e.A].Y>room.Y);
        return new(p.X+(south?17:-width/2),p.Y+44,width,25);
    }

    void FloorPlan(bool full)
    {
        bool moving=Run.Scene==Scene.Corridor;
        bool active=Run.Scene==Scene.Map;
        var rect=full ? new RectangleF(129,92,1182,611) : new RectangleF(719,507,537,289);
        Box(rect,C(0x191921));
        int pitch=full?26:18;
        using var grid=new Pen(C(0xb29daa,18));
        for(float x=rect.Left+10;x<rect.Right;x+=pitch) g.DrawLine(grid,x,rect.Top,x,rect.Bottom);
        for(float y=rect.Top+7;y<rect.Bottom;y+=pitch) g.DrawLine(grid,rect.Left,y,rect.Right,y);
        float size=RoomSize(full);
        int over=-1;
        string? tileHint=null;
        for(int i=0;i<Expedition.Rooms.Length;i++)
        {
            var bounds=Square(RoomCenter(i,full),size+11);
            if(bounds.Contains(Mouse)) over=i;
            if(active && Run.Neighbor(i)) { int n=i; Register(bounds,()=>BeginWalk(n)); }
            if(full && Run.Known(i))
            {
                var name=RoomLabel(i);
                if(name.Contains(Mouse)) over=i;
                if(active && Run.Neighbor(i)) { int n=i; Register(name,()=>BeginWalk(n)); }
            }
        }

        foreach(var (a,b) in Expedition.Links)
        {
            var p=RoomCenter(a,full); var q=RoomCenter(b,full);
            bool next=a==Run.Here || b==Run.Here;
            int to=a==Run.Here?b:a;
            bool path=next && (active || (moving && Run.Destination==to));
            bool vertical=p.X==q.X;
            float along=Math.Abs(p.X-q.X)+Math.Abs(p.Y-q.Y);
            int tiles=Expedition.TileCount(a,b);
            float length=along-size;
            float width=Math.Min(full?26:13,length/tiles-1);
            PointF mid=Between(p,q,.5f);
            var hall=vertical?new RectangleF(mid.X-width/2,mid.Y-length/2,width,length)
                :new RectangleF(mid.X-length/2,mid.Y-width/2,length,width);
            var outside=hall; outside.Inflate(2,2);
            Box(outside,C(0x100f18));
            Box(hall,path?C(0x30444a):C(0x302b38));
            if(active && next)
            {
                var bounds=hall;
                if(vertical) bounds.Inflate(9,-6); else bounds.Inflate(-6,9);
                if(bounds.Contains(Mouse)) over=to;
                Register(bounds,()=>BeginWalk(to));
            }
            for(int i=0;i<tiles;i++)
            {
                var tile=Run.ChartedCell(a,b,i);
                var center=AlongRoad(a,b,full,(i+.5f)/tiles);
                var box=Square(center,width);
                bool walked=tile?.Crossed==true;
                Color rim=path ? over==to?Pale:Mint : walked?Gold:C(0x5e5866);
                Box(box,rim);
                box.Inflate(full?-2:-1,full?-2:-1);
                Box(box,walked ? C(0xb09981) : path?C(0x334a52):C(0x302d3a));
                if(tile is {Seen:true, Available:true})
                {
                    if(full) Token(RoadToken(tile.Feature),center.X,center.Y,width);
                    else Diamond(center.X,center.Y,width*.31f,tile.Feature==Feature.Lantern?Gold:Pale);
                    if(full && box.Contains(Mouse))
                        tileHint=tile.Feature==Feature.Lantern?"旧提灯  ·  靠近后按 W 点亮":"遗落的行囊  ·  靠近后按 W 搜索";
                }
            }
        }

        for(int i=0;i<Expedition.Rooms.Length;i++)
        {
            PointF center=RoomCenter(i,full);
            bool here=Run.Here==i && !moving;
            bool goal=moving && i==Run.Destination;
            bool near=active && Run.Neighbor(i);
            bool seen=Run.Visited.Contains(i);
            bool known=Run.Known(i);
            var room=Expedition.Rooms[i];
            Color wall=here?Gold:goal?Mint:near?(over==i?Pale:Mint):seen?C(0xb1987d):known?C(0x9f9096):C(0x5a5663);
            Color floor=here?C(0x785437):near||goal?C(0x3e5555):seen?C(0x483b3e):C(0x302e3a);
            var r=Square(center,size);
            var shadow=r;
            shadow.Inflate(2,2);
            Box(shadow,C(0x110f19));
            float depth=full?6:3;
            Box(r,wall);
            Box(new(r.X+1,r.Bottom-depth,r.Width-2,depth),C(0x1d1728,127));
            r.Inflate(-depth,-depth);
            Box(r,floor);
            g.FillRectangle(grain,r);
            if (full)
            {
                for(int j=1;j<4;j++)
                {
                    float h=size/4*j-size/2;
                    Line(center.X+h,r.Y-depth,center.X+h,r.Y,Ink,2);
                    Line(center.X+h,r.Bottom,center.X+h,r.Bottom+depth,Ink,2);
                    Line(r.X-depth,center.Y+h,r.X,center.Y+h,Ink,2);
                    Line(r.Right,center.Y+h,r.Right+depth,center.Y+h,Ink,2);
                }
            }
            if(known)
            {
                Token(Symbol(room),center.X,center.Y,size*.83f);
                if(seen && !here)
                {
                    float x=center.X+size*.38f,y=center.Y-size*.38f;
                    float d=full?10:6;
                    Oval(x,y,d*2.6f,d*2.6f,Teal,Ink,1);
                    Line(x-d*.7f,y,x-d*.2f,y+d*.5f,Pale,2);
                    Line(x-d*.2f,y+d*.5f,x+d*.7f,y-d*.62f,Pale,2);
                }
            }
            else Mid("?",center.X,center.Y,full?33:19,Sepia,true,Book);
            if(here)
            {
                float x=center.X,y=center.Y-size/2, d=full?11:7;
                Shape(Gold,new(x-d,y-d-1),new(x+d,y-d-1),new(x,y+2));
                using var border=new Pen(Gold,2);
                g.DrawRectangle(border,shadow.X-1,shadow.Y-1,shadow.Width+2,shadow.Height+2);
            }
            if(full && known)
            {
                var name=RoomLabel(i);
                Box(name,C(0x171620,240));
                Mid(room.Title,name.X+name.Width/2,name.Y+12,17,here?Gold:near?Mint:Chalk,true);
            }
        }
        if(moving)
        {
            var spot=AlongRoad(Run.Here,Run.Destination,full,RoadPosition/Run.Road!.Length);
            // Point at the road from the side, leaving the active tile readable.
            bool vertical=Run.Place.X==Expedition.Rooms[Run.Destination].X;
            float d=full?12:7;
            float x=spot.X-(vertical?2.45f*d:0), y=spot.Y-(vertical?0:2.45f*d);
            if(vertical) Shape(Gold,new(x,y-d),new(x,y+d),new(x+1.85f*d,y));
            else Shape(Gold,new(x-d,y),new(x+d,y),new(x,y+1.85f*d));
            Oval(x,y,d*2.1f,d*2.1f,Ink,Gold,2);
            Diamond(x,y,d*.65f,Pale);
        }
        if(full)
        {
            string status=tileHint ?? (moving?
                $"{Run.Place.Title}   →   {Expedition.Rooms[Run.Destination].Title}     ·     沿途 {Run.Road!.Length} 格，每格 1 回合":
                over>=0?RoomHint(over):"点击相邻房间或走廊前进，按 M 收起地图");
            Mid(status,720,748,20,Chalk,true);
        }
        else if(over>=0 && active) hoverRoom=over;
    }

    string RoomHint(int i)
    {
        if(!Run.Known(i)) return "尚未侦察，靠近后可辨认房间";
        var r=Expedition.Rooms[i];
        string hint=i==Run.Here ? "当前位置" : !Run.Neighbor(i) ? "不相邻" :
            r.IsBoss&&!Run.HasKey ? "缺少铜钥匙" : Run.Visited.Contains(i) ? "可折返" : "点击前往";
        string distance=Run.Neighbor(i)?$"  ·  {Expedition.TileCount(Run.Here,i)} 格":"";
        return $"{r.Title}  ·  {r.Category}{distance}  ·  {hint}";
    }

    void FullMap()
    {
        Shade();
        Frame(new(103,24,1234,760),Ink,Sepia,14);
        Text("树根迷宫",138,58,30,Cream,true,false,Kai);
        Text($"{Run.Visited.Count} / {Expedition.Rooms.Length}",304,59,21,Gold,true);
        foreach(var (id,label,x) in new[]{("event","奇遇",534),("fight","战斗",680),("cache","宝藏",826)})
        {
            Token(id,x,60,37);
            Text(label,x+25,59,18,Chalk,true);
        }
        Button(new(1131,37,176,44),"收起地图  M",()=>largeMap=false,Teal,17);
        FloorPlan(true);
    }
}
