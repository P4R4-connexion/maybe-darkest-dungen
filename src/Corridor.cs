namespace Bellfall;

internal enum Feature { Empty, Door, Lantern, Satchel, Rope, Hole, Pit }

internal sealed class Cell(Feature feature,int landingId=-1)
{
    public Feature Feature { get; } = feature;
    public int LandingId { get; } = landingId;
    public bool Used { get; set; }
    public bool Seen { get; set; }
    public bool Crossed { get; set; }
    public bool Available => !Used && Feature!=Feature.Empty;
}

// One physical map per undirected link for the entire expedition. The view is
// always oriented from the room we left towards the room we selected.
internal sealed class Corridor
{
    // Fixed-point distance, independent of frame rate, screen scale and gait.
    // Doors are at the two ends of the path, never extra tiles.
    public const int Span=6000, Reach=Span/4, TilesPerSection=4;
    readonly Cell[] cells;
    public int Length => cells.Length;
    public int End => Length*Span;
    public Corridor(int length)
    {
        cells=Enumerable.Range(0,length).Select(i=>new Cell((i%TilesPerSection) switch {
            1=>Feature.Lantern, 2=>Feature.Satchel, _=>Feature.Empty
        })).ToArray();
    }

    public Cell At(int index,bool reverse) => cells[reverse ? Length-1-index : index];
    public void PlaceDrop(int index,Feature feature,int landingId) =>
        cells[index]=new Cell(feature,landingId);
    public static int Center(int index) => index*Span+Span/2;
}

internal sealed partial class Expedition
{
    readonly Dictionary<(int,int),Corridor> paths=[];
    public Corridor? Road { get; private set; }
    public int Destination { get; private set; } = -1;
    public int Position { get; private set; }
    public int TravelTurns { get; private set; }
    public int LightTurns { get; private set; }
    bool reachedCenter;

    public static int TileCount(int a,int b) => Corridor.TilesPerSection *
        (Math.Abs(Rooms[a].X-Rooms[b].X)+Math.Abs(Rooms[a].Y-Rooms[b].Y));
    public Cell? ChartedCell(int a,int b,int i) => paths.GetValueOrDefault(Passage(a,b))?.At(i,a>b);
    public Cell CellAt(int i) => Road!.At(i,Here>Destination);
    public bool CanMove(int direction) => Road!=null &&
        (direction==1 && Position<Road.End || direction==-1 && Position>0);

    public void Walk(int next)
    {
        if (Scene!=Scene.Map || !Neighbor(next)) return;
        if (Rooms[next].IsBoss && !HasKey)
        {
            Note="祭坛上了锁，请先去西北的守钟人小屋。";
            return;
        }
        Destination=next;
        Road=paths[Passage(Here,next)];
        Position=0;
        reachedCenter=false;
        Scene=Scene.Corridor;
        Note="";
        Scout();
    }

    void Scout()
    {
        int current=Math.Min(Position/Corridor.Span,Road!.Length-1);
        CellAt(current).Seen=true;
    }

    // Cross the middle to arm a tile, then settle on leaving either side.
    // This counts a return from one object to its neighbour, but shuffling
    // on one boundary cannot cause repeated turns. Keep partial moves exact.
    public void MoveBy(int distance)
    {
        if(Road==null || distance==0) return;
        int target=(int)Math.Clamp((long)Position+distance,0,Road.End);
        while(Position!=target)
        {
            // At a boundary choose the tile we are walking into.
            int index=(distance>0 ? Position : Position-1)/Corridor.Span;
            int edge=(distance>0 ? index+1 : index)*Corridor.Span;
            int stop=distance>0 ? Math.Min(target,edge) : Math.Max(target,edge);
            int center=Corridor.Center(index);
            if(Math.Min(Position,stop)<=center && center<=Math.Max(Position,stop))
            {
                var cell=CellAt(index);
                if(cell is { Feature:Feature.Pit, Available:true })
                {
                    Position=center;
                    cell.Seen=true;
                    CompleteTile(cell);
                    Descend(cell);
                    return; // discard unused movement, including an overshooting frame
                }
                reachedCenter=true;
            }
            Position=stop;
            Scout();
            if(Position!=edge || !reachedCenter) continue;
            reachedCenter=false;
            CompleteTile(CellAt(index));
        }
    }

    void CompleteTile(Cell cell)
    {
        cell.Crossed=true;
        TravelTurns++;
        int loss=Team.Sum(u=>u.TickWounds());
        Note=loss>0?$"流血与中毒共损失 {loss} 点生命  ":"";
        if(LightTurns>0)
        {
            LightTurns--;
            int healed=Restore(1);
            if(healed>0) Note+=$"灯火回暖，全队共恢复 {healed} 点生命";
        }
    }

    public Feature Nearby
    {
        get
        {
            if(Road==null) return Feature.Empty;
            if(Position==0 || Position==Road.End) return Feature.Door;
            int i=Position/Corridor.Span;
            var cell=CellAt(i);
            return cell.Available && cell.Feature!=Feature.Pit && Math.Abs(Position-Corridor.Center(i))<=Corridor.Reach
                ? cell.Feature : Feature.Empty;
        }
    }

    public void Interact()
    {
        switch(Nearby)
        {
            case Feature.Door:
                EnterDoor();
                return;
            case Feature.Rope:
            case Feature.Hole:
                Descend(CellAt(Position/Corridor.Span));
                return;
            case Feature.Lantern:
                LightTurns=4;
                Note="点亮提灯，接下来 4 格每位存活队员每格恢复 1 点生命";
                break;
            case Feature.Satchel:
                Loot+=3;
                Note=$"行囊中找到 3 金币和「{FindGear().Name}」，{FindNotice}";
                break;
            default: return;
        }
        CellAt(Position/Corridor.Span).Used=true;
    }
}
