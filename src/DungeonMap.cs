namespace Bellfall;

internal sealed partial class Storybook
{
    string MapCaption { get; set; }="";
    float mapZoom=1;
    PointF pan;
    int viewedFloor=-1, viewedTrip=-1;
    PointF? pressOrigin;
    bool MapPressed=>pressOrigin.HasValue;
    PointF lastPointer;
    bool mapDragged;
    PanelTab pressedTab;
    int pressedRoom, pressedHere;

    // One opaque map, independent of the party's continuous position.
    readonly RenderLayer floorLayer=new();
    readonly record struct FloorView(int Trip,int Here,int Destination,Scene Scene,PointF Pan,float Zoom,int Hover);
    FloorView floorView;
    readonly bool[] floorVisits=new bool[Expedition.Rooms.Length];
    readonly (bool Crossed,Feature Icon)[] floorTiles=new (bool,Feature)[
        Expedition.Links.Sum(e=>Expedition.TileCount(e.A,e.B))];
    readonly List<(RectangleF Bounds,string? Hint)> tileHints=[];
    Action? paintFloor;

    static string Symbol(Room room) => room.Kind switch
    {
        RoomKind.Battle=>room.IsBoss ? "boss" : "fight",
        RoomKind.Treasure=>"cache",
        RoomKind.Passage=>"stairs",
        RoomKind.Landing=>"entry",
        _=>"event"
    };

    static PointF Between(PointF a,PointF b,float t) => new(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t);
    static RectangleF Square(PointF p,float d) => new(p.X-d/2,p.Y-d/2,d,d);
    static PointF MapOrigin => new(MapArea.Left+MapArea.Width/2,MapArea.Top+MapArea.Height/2);
    float RoomSize => 27*mapZoom;

    void SyncFloor()
    {
        if(viewedFloor==Run.Floor && viewedTrip==Run.Trips) return;
        viewedFloor=Run.Floor;
        viewedTrip=Run.Trips;
        pan=default;
        mapZoom=1;
        CancelMapDrag();
    }

    internal PointF MapRoomCenter(int i)
    {
        SyncFloor();
        var r=Run.RoomAt(i);
        return new(MapOrigin.X+pan.X+(r.X-2)*138*mapZoom,
            MapOrigin.Y+pan.Y+(r.Y-1.5f)*52*mapZoom);
    }

    internal void ResetMapView()
    {
        CancelMapDrag();
        if(panel==PanelTab.Depth) { DepthAngle=DefaultAngle; tilt=DefaultTilt; }
        else if(panel==PanelTab.Floor)
        {
            pan=default;
            mapZoom=1;
            // Depart also resets this view, including after a new game with the same trip number.
            floorLayer.Invalidate();
        }
    }

    // Always leave a strip of the floor in view, even after dragging off the window.
    void ClampPan()
    {
        float x=MapArea.Width/2+276*mapZoom-100;
        float y=MapArea.Height/2+78*mapZoom-55;
        pan=new(Math.Clamp(pan.X,-x,x),Math.Clamp(pan.Y,-y,y));
    }

    internal void ZoomMap(PointF p,int delta)
    {
        if(panel!=PanelTab.Floor || !MapArea.Contains(p) || delta==0 ||
            Run.Scene is not (Scene.Map or Scene.Corridor)) return;
        SyncFloor();
        CancelMapDrag();
        float zoom=Math.Clamp(mapZoom*MathF.Pow(1.2f,delta/120f),.8f,3.5f);
        float ratio=zoom/mapZoom;
        // Preserve the point under the cursor, including any existing pan.
        float x=p.X-MapOrigin.X,y=p.Y-MapOrigin.Y;
        pan=new(x+(pan.X-x)*ratio,y+(pan.Y-y)*ratio);
        mapZoom=zoom;
        ClampPan();
    }

    void PressMap()
    {
        if(!PauseForPanel()) return;
        pressOrigin=lastPointer=Mouse;
        mapDragged=false;
        pressedTab=panel;
        pressedHere=Run.Here;
        pressedRoom=panel==PanelTab.Floor && Run.Scene==Scene.Map ? RoomUnder(Mouse) : -1;
    }

    internal void CancelMapDrag() => pressOrigin=null;
    internal void DragMap(PointF p)
    {
        if(pressOrigin is not PointF start) return;
        if(panel!=pressedTab || Run.Here!=pressedHere) { CancelMapDrag(); return; }
        if(!mapDragged && Math.Abs(p.X-start.X)<4 && Math.Abs(p.Y-start.Y)<4) return;
        mapDragged=true;
        float dx=p.X-lastPointer.X,dy=p.Y-lastPointer.Y;
        if(panel==PanelTab.Floor)
        {
            pan=new(pan.X+dx,pan.Y+dy);
            ClampPan();
        }
        else if(panel==PanelTab.Depth)
        {
            DepthAngle=(DepthAngle+dx*.011f)%MathF.Tau;
            tilt=Math.Clamp(tilt-dy*.0012f,.08f,.18f);
        }
        lastPointer=p;
    }

    internal bool ReleaseMap(PointF p)
    {
        if(!pressOrigin.HasValue) return false;
        DragMap(p);
        bool click=pressOrigin.HasValue && !mapDragged && pressedRoom>=0 &&
            Run.Scene==Scene.Map && panel==PanelTab.Floor && MapArea.Contains(p) &&
            Run.Neighbor(pressedRoom) && RoomUnder(p)==pressedRoom;
        CancelMapDrag();
        if(click) BeginWalk(pressedRoom);
        return true;
    }

    string MapLabel(int i)
    {
        var room=Run.RoomAt(i);
        int target=Run.StairTarget(i);
        if(target<0) return room.Title;
        int to=Run.RoomAt(target).Floor;
        return $"{room.Title} {(to<room.Floor?"↑":"↓")}{to+1}";
    }

    RectangleF RoomLabel(int i)
    {
        if(!Run.Known(i)) return RectangleF.Empty;
        if(i!=Run.Here && (mapZoom<.95f || mapZoom<1.4f && !Run.Neighbor(i) && Run.StairTarget(i)<0))
            return RectangleF.Empty;
        var p=MapRoomCenter(i);
        if(!MapArea.Contains(p)) return RectangleF.Empty;
        float w=Math.Min(Math.Min(96,mapZoom*100),g.MeasureString(MapLabel(i),FontOf(15,true,Sans)).Width);
        float dy=(Run.RoomAt(i).Y==3?-1:1)*(RoomSize/2+3);
        var label=new RectangleF(p.X+RoomSize/2+4,p.Y+dy-9,w,18);
        return MapArea.Contains(label)?label:RectangleF.Empty;
    }

    RectangleF Hall(int a,int b)
    {
        var p=MapRoomCenter(a); var q=MapRoomCenter(b);
        float gap=Math.Abs(p.X-q.X)+Math.Abs(p.Y-q.Y)-RoomSize;
        float width=Math.Min(14*mapZoom,gap/Expedition.TileCount(a,b)-1);
        return SquareHall(Between(p,q,.5f),p.X==q.X?width:gap,p.X==q.X?gap:width);
        static RectangleF SquareHall(PointF mid,float w,float h)=>new(mid.X-w/2,mid.Y-h/2,w,h);
    }

    // Hit geometry is computed from the same projection as the rendered rooms.
    int RoomUnder(PointF cursor)
    {
        if(!MapArea.Contains(cursor)) return -1;
        for(int i=0;i<Expedition.Rooms.Length;i++)
        {
            if(Run.RoomAt(i).Floor!=Run.Floor) continue;
            if(Square(MapRoomCenter(i),RoomSize+6).Contains(cursor) || RoomLabel(i).Contains(cursor)) return i;
        }
        foreach(var (a,b) in Expedition.Links)
        {
            if(a!=Run.Here && b!=Run.Here) continue;
            var hall=Hall(a,b);
            if(hall.Height>hall.Width) hall.Inflate(8,0); else hall.Inflate(0,8);
            if(hall.Contains(cursor)) return a==Run.Here?b:a;
        }
        return -1;
    }

    string RoomHint(int i)
    {
        if(!Run.Known(i)) return $"第 {Run.RoomAt(i).Floor+1} 层  ·  尚未侦察";
        var r=Run.RoomAt(i);
        bool route=panel==PanelTab.Floor && Run.Scene==Scene.Map && Run.Neighbor(i);
        string info=route ? r.IsBoss && !Run.HasKey?"缺铜钥匙":$"{Expedition.TileCount(Run.Here,i)} 格" :
            i==Run.Here && Run.Scene==Scene.Map?"队伍所在":Run.Visited.Contains(i)?"已探索":"未探索";
        return $"B{r.Floor+1}  {MapLabel(i)}  ·  {r.Category}  ·  {info}";
    }

    // Stair placement is fixed for the trip. Discovery changes with visits
    // (including the survey choice), and may reveal stairs on another floor.
    // Compare actual cell visuals, including scouting and non-turn pickups.
    void SyncFloorLayer(int hover)
    {
        var view=new FloorView(Run.Trips,Run.Here,Run.Destination,Run.Scene,pan,mapZoom,hover);
        bool changed=view!=floorView;
        floorView=view;
        for(int i=0;i<floorVisits.Length;i++)
        {
            bool visited=Run.Visited.Contains(i);
            changed|=floorVisits[i]!=visited;
            floorVisits[i]=visited;
        }
        int n=0;
        foreach(var (a,b) in Expedition.Links)
        {
            if(Run.RoomAt(a).Floor!=Run.Floor) continue;
            int count=Expedition.TileCount(a,b);
            for(int i=0;i<count;i++)
            {
                var cell=Run.ChartedCell(a,b,i);
                var tile=(cell?.Crossed==true,cell is {Seen:true,Available:true}?cell.Feature:Feature.Empty);
                changed|=floorTiles[n]!=tile;
                floorTiles[n++]=tile;
            }
        }
        if(changed) floorLayer.Invalidate();
    }

    void DrawFloor()
    {
        SyncFloor();
        bool moving=Run.Scene==Scene.Corridor;
        if(moving || Run.Scene==Scene.Map) Register(MapArea,PressMap);
        var state=g.Save();
        g.SetClip(MapArea,System.Drawing.Drawing2D.CombineMode.Intersect);
        int over=RoomUnder(Mouse);
        SyncFloorLayer(over);
        DrawLayer(floorLayer,Rectangle.Round(MapArea),paintFloor??=PaintFloor);
        if(moving)
        {
            var spot=AlongRoad(Run.Here,Run.Destination,RoadPosition/Run.Road!.Length);
            bool vertical=Run.Place.X==Run.RoomAt(Run.Destination).X;
            float d=Math.Clamp(RoomSize*.2f,6,10);
            float x=spot.X-(vertical?2.4f*d:0),y=spot.Y-(vertical?0:2.4f*d);
            if(vertical) Shape(Gold,new(x,y-d),new(x,y+d),new(x+1.85f*d,y));
            else Shape(Gold,new(x-d,y),new(x+d,y),new(x,y+1.85f*d));
            Oval(x,y,d*2.1f,d*2.1f,Ink,Gold,2);
            Diamond(x,y,d*.65f,Pale);
        }
        g.Restore(state);
        string? tileHint=null;
        if(MapArea.Contains(Mouse))
            foreach(var (box,hint) in tileHints)
                if(box.Contains(Mouse)) tileHint=hint;
        string prompt=moving?$"{Run.Place.Title} → {Run.RoomAt(Run.Destination).Title}":"拖动平移  ·  滚轮缩放";
        MapCaption=tileHint ?? (over>=0?RoomHint(over):$"B{Run.Floor+1}  {mapZoom:P0}  {prompt}");
    }

    void PaintFloor()
    {
        bool moving=Run.Scene==Scene.Corridor;
        bool active=Run.Scene==Scene.Map;
        tileHints.Clear();
        Box(MapArea,C(0x191921));
        float pitch=18*mapZoom;
        using var grid=new Pen(C(0xb29daa,18));
        for(float x=MapArea.Left+(pan.X%pitch);x<MapArea.Right;x+=pitch)
            g.DrawLine(grid,x,MapArea.Top,x,MapArea.Bottom);
        for(float y=MapArea.Top+(pan.Y%pitch);y<MapArea.Bottom;y+=pitch)
            g.DrawLine(grid,MapArea.Left,y,MapArea.Right,y);

        float size=RoomSize;
        int over=floorView.Hover;
        int n=0;
        foreach(var (a,b) in Expedition.Links)
        {
            if(Run.RoomAt(a).Floor!=Run.Floor) continue;
            bool next=a==Run.Here || b==Run.Here;
            int to=a==Run.Here?b:a;
            bool path=next && (active || (moving && Run.Destination==to));
            int tiles=Expedition.TileCount(a,b);
            var hall=Hall(a,b);
            float width=Math.Min(hall.Width,hall.Height);
            var outside=hall; outside.Inflate(1,1);
            Box(outside,C(0x100f18));
            Box(hall,path?C(0x30444a):C(0x302b38));
            for(int i=0;i<tiles;i++)
            {
                var (walked,icon)=floorTiles[n++];
                var center=AlongRoad(a,b,(i+.5f)/tiles);
                var box=Square(center,width);
                Color rim=path ? over==to?Pale:Mint : walked?Gold:C(0x656071);
                Box(box,rim);
                Box(Square(center,width-2),icon!=Feature.Empty?Ink:
                    walked?C(0xb09981):path?C(0x334a52):C(0x302d3a));
                if(icon!=Feature.Empty)
                {
                    if(width>=12) Token(RoadToken(icon),center.X,center.Y,width);
                    else Diamond(center.X,center.Y,width*.5f,icon switch {
                        Feature.Lantern=>Gold, Feature.Pit=>Rose,
                        Feature.Rope or Feature.Hole=>Mint, _=>Pale });
                    tileHints.Add((box,icon switch {
                        Feature.Lantern=>"旧提灯  ·  靠近后按 W 点亮",
                        Feature.Satchel=>"遗落的行囊  ·  靠近后按 W 搜索",
                        Feature.Rope=>"绳索  ·  按 W 单向下至下一层",
                        Feature.Hole=>"孔洞  ·  按 W 单向下至下一层",
                        Feature.Pit=>"陷落陷阱  ·  踩中会掉到下一层",
                        _=>null
                    }));
                }
            }
        }
        for(int i=0;i<Expedition.Rooms.Length;i++)
        {
            var room=Run.RoomAt(i);
            if(room.Floor!=Run.Floor) continue;
            var p=MapRoomCenter(i);
            bool here=Run.Here==i && !moving;
            bool near=active && Run.Neighbor(i) || moving && i==Run.Destination;
            bool seen=Run.Visited.Contains(i), known=Run.Known(i);
            Box(Square(p,size+3),C(0x110f19));
            Box(Square(p,size),here?Gold:over==i?Pale:near?Mint:seen?C(0xb1987d):known?Quiet:Muted);
            var floor=Square(p,size-Math.Max(4,size*.14f));
            Box(floor,here?C(0x785437):near?C(0x3e5555):seen?C(0x483b3e):C(0x302e3a));
            g.FillRectangle(grain,floor);
            if(known)
            {
                Token(Symbol(room),p.X,p.Y,size*.85f);
                if(seen && !here)
                {
                    float x=p.X+size*.38f,y=p.Y-size*.38f;
                    float d=Math.Clamp(size*.16f,5,9);
                    Oval(x,y,d*2.6f,d*2.6f,Teal,Ink,1);
                    Line(x-d*.7f,y,x-d*.2f,y+d*.5f,Pale,2);
                    Line(x-d*.2f,y+d*.5f,x+d*.7f,y-d*.62f,Pale,2);
                }
                var name=RoomLabel(i);
                if(!name.IsEmpty) Text(MapLabel(i),name.X,name.Y+9,15,here?Gold:near?Mint:Chalk,true,false,Sans,name.Width);
            }
            else Mid("?",p.X,p.Y,(int)Math.Clamp(size*.55f,15,32),Sepia,true,Book);
            if(here)
            {
                float y=p.Y-size/2;
                Shape(Gold,new(p.X-6,y-5),new(p.X+6,y-5),new(p.X,y+2));
                using var border=new Pen(Gold,2);
                var b=Square(p,size+5);
                g.DrawRectangle(border,b.X,b.Y,b.Width,b.Height);
            }
        }
    }

    PointF AlongRoad(int a,int b,float progress)
    {
        var p=MapRoomCenter(a); var q=MapRoomCenter(b);
        float pad=RoomSize/2/(Math.Abs(q.X-p.X)+Math.Abs(q.Y-p.Y));
        return Between(p,q,pad+progress*(1-2*pad));
    }
}
