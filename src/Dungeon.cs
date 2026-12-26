namespace Bellfall;

internal sealed partial class Expedition
{
    public static readonly string[] FloorNames = ["树根迷宫", "地下泵房", "沉钟深窟"];
    // Room IDs, not (x,y), identify exploration state. The same shaft must
    // occupy one distinct room on each floor and be approachable from either end.
    static readonly (int upper,int lower)[][] shafts =
    [
        [(2,22),(9,16),(13,29),(15,28)],
        [(23,32),(24,35),(25,30),(27,38)]
    ];
    readonly Room[] rooms = (Room[])Rooms.Clone();
    readonly Dictionary<int,int> stairs = [];
    public Room RoomAt(int i) => rooms[i];
    public int Floor => Place.Floor;
    public int StairTarget(int roomId) => stairs.GetValueOrDefault(roomId,-1);

    bool KnowsStairs(int id)
    {
        if(!stairs.TryGetValue(id,out var other)) return false;
        // Mark both ways out on explored floors, even after a blind fall.
        return Visited.Contains(other) || Visited.Any(i=>rooms[i].Floor==rooms[id].Floor);
    }

    void BuildDungeon()
    {
        var rng=new Random(unchecked(battleSeed+Trips*1009));
        Rooms.CopyTo(rooms,0);
        stairs.Clear();
        paths.Clear();
        foreach(var (a,b) in Links) paths.Add(Passage(a,b),new Corridor(TileCount(a,b)));
        for(int floor=0;floor<shafts.Length;floor++)
        {
            // Pick a guaranteed pair first, then roll each remaining pair.
            var options=shafts[floor];
            int guaranteed=rng.Next(options.Length);
            for(int i=0;i<options.Length;i++)
            {
                if(i!=guaranteed && rng.Next(4)!=0) continue;
                var (upper,lower)=options[i];
                stairs.Add(upper,lower);
                stairs.Add(lower,upper);
                rooms[upper]=Rooms[upper] with {Kind=RoomKind.Passage,Danger=0};
                rooms[lower]=Rooms[lower] with {Kind=RoomKind.Passage,Danger=0};
            }
            PlaceDrops(floor,rng);
        }
    }

    void PlaceDrops(int floor,Random rng)
    {
        var landings=Enumerable.Range(0,rooms.Length)
            .Where(i=>rooms[i].Floor==floor+1 && rooms[i].Kind==RoomKind.Landing).ToArray();
        var roads=Links.Where(p=>rooms[p.A].Floor==floor).ToList();
        // One pit per floor, off the entrance and never on a bridge. Leave
        // every stair, objective and landing reachable even before it fires.
        var loops=roads.Where(p=>p.A!=0 && p.B!=0 && HasDetour(roads,p)).ToArray();
        Place(Feature.Pit,loops[rng.Next(loops.Length)]);
        Place(Feature.Rope,roads[rng.Next(roads.Count)]);
        Place(Feature.Hole,roads[rng.Next(roads.Count)]);

        void Place(Feature feature,(int A,int B) edge)
        {
            roads.Remove(edge);
            var road=paths[Passage(edge.A,edge.B)];
            // A full tile of warning from both doors for an automatic fall.
            int index=feature==Feature.Pit ? rng.Next(1,road.Length-1) :
                rng.Next(road.Length/Corridor.TilesPerSection)*Corridor.TilesPerSection
                +(rng.Next(2)==0?0:Corridor.TilesPerSection-1);
            road.PlaceDrop(index,feature,landings[rng.Next(landings.Length)]);
        }
    }

    static bool HasDetour(List<(int A,int B)> roads,(int A,int B) excluded)
    {
        var reached=new HashSet<int>{excluded.A};
        var pending=new Queue<int>(reached);
        while(pending.TryDequeue(out int here))
        {
            foreach(var edge in roads)
            {
                if(edge==excluded || (edge.A!=here && edge.B!=here)) continue;
                int next=here==edge.A ? edge.B : edge.A;
                if(next==excluded.B) return true;
                if(reached.Add(next)) pending.Enqueue(next);
            }
        }
        return false;
    }

    public void UseStairs()
    {
        if(Scene!=Scene.Map || !stairs.TryGetValue(Here,out int to)) return;
        int from=Here;
        traversed.Add(Passage(from,to));
        Arrive(to);
        Note=$"从第 {rooms[from].Floor+1} 层{rooms[from].Title}抵达此处，石梯可原路返回。";
    }

    void Descend(Cell cell)
    {
        cell.Used=true;
        Road=null;
        Position=0;
        reachedCenter=false;
        Arrive(cell.LandingId);
        string action=cell.Feature switch
        {
            Feature.Rope=>"顺着绳索滑至", Feature.Hole=>"穿过孔洞落至", _=>"踩中陷落陷阱，跌至"
        };
        Note=$"{action}第 {Floor+1} 层{Place.Title}。可从通道房返回上层。";
    }
}
