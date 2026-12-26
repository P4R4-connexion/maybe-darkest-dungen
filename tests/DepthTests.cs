using Bellfall;
using static Bellfall.Expedition;

internal static class DepthTests
{
    static void Check(bool ok,string message)
    {
        if(!ok) throw new InvalidOperationException(message);
    }

    static IEnumerable<int> Ids => Enumerable.Range(0,Rooms.Length);

    static IEnumerable<(int A,int B,int Index,Cell Tile)> Cells(Expedition e)
    {
        foreach(var (a,b) in Links)
            for(int i=0;i<TileCount(a,b);i++)
                yield return (a,b,i,e.ChartedCell(a,b,i) ?? throw new InvalidOperationException($"No tile {a}-{b}/{i}"));
    }

    // Safety must not depend on first stepping into a pit to consume it.
    static Dictionary<int,int> Routes(Expedition e,int start)
    {
        var blocked=Cells(e).Where(x=>x.Tile is {Feature:Feature.Pit,Used:false})
            .Select(x=>(x.A,x.B)).ToHashSet();
        var parent=new Dictionary<int,int>{{start,start}};
        var pending=new Queue<int>([start]);
        while(pending.TryDequeue(out int here))
        {
            void Add(int next)
            {
                if(next>=0 && parent.TryAdd(next,here)) pending.Enqueue(next);
            }
            Add(e.StairTarget(here));
            foreach(var (a,b) in Links)
                if((a==here || b==here) && !blocked.Contains((a,b))) Add(a==here?b:a);
        }
        return parent;
    }

    public static void Generation()
    {
        var stairs=new HashSet<string>();
        var drops=new HashSet<string>();
        Check(FloorNames.Length==3 && Links.All(l=>Rooms[l.A].Floor==Rooms[l.B].Floor),"Horizontal links stay on one floor");
        for(int seed=0;seed<64;seed++)
        {
            var e=new Expedition(seed);
            var twin=new Expedition(seed);
            e.Depart();
            twin.Depart();
            Check(e.RoomAt(0).Kind==RoomKind.Event && e.RoomAt(5).Kind==RoomKind.Event && e.RoomAt(11).IsBoss,
                $"Entrance, key and altar preserved, seed {seed}");
            Check(Routes(e,0).Count==Rooms.Length,$"Every room reachable without a one-way drop, seed {seed}");
            foreach(int i in Ids)
            {
                int to=e.StairTarget(i);
                var room=e.RoomAt(i);
                Check(room==twin.RoomAt(i) && to==twin.StairTarget(i),$"Reproducible passage {i}, seed {seed}");
                Check((room.Kind==RoomKind.Passage)==(to>=0),"Only passage rooms have stairs");
                if(to>=0) Check(e.StairTarget(to)==i && Math.Abs(room.Floor-e.RoomAt(to).Floor)==1 &&
                    room.X==Rooms[to].X && room.Y==Rooms[to].Y,
                    $"Paired stairs between adjacent floors, seed {seed}");
            }
            var sites=Cells(e).Where(x=>x.Tile.Feature is Feature.Rope or Feature.Hole or Feature.Pit).ToArray();
            Check(Cells(e).Select(x=>(x.Tile.Feature,x.Tile.LandingId)).SequenceEqual(
                  Cells(twin).Select(x=>(x.Tile.Feature,x.Tile.LandingId))),$"Reproducible corridors, seed {seed}");
            foreach(var (a,b,index,tile) in sites)
            {
                Check(twin.ChartedCell(a,b,index)!=tile,"Independent seeded trips");
                Check(e.ChartedCell(b,a,TileCount(a,b)-index-1)==tile,"Single physical drop site");
                if(tile.Feature==Feature.Pit)
                    Check(a!=0 && b!=0 && index>0 && index<TileCount(a,b)-1,"No pit at either door or on the entrance roads");
                int id=tile.LandingId;
                Check(id>=0 && id<Rooms.Length && e.RoomAt(id).Floor==Rooms[a].Floor+1 &&
                      e.RoomAt(id).Kind==RoomKind.Landing && e.StairTarget(id)==-1,
                    $"Drop must lead to a safe room one floor down, seed {seed}");
            }
            foreach(int floor in new[]{0,1})
                foreach(Feature kind in new[]{Feature.Rope,Feature.Hole,Feature.Pit})
                    Check(sites.Any(x=>Rooms[x.A].Floor==floor && x.Tile.Feature==kind),$"Missing {kind} on B{floor+1}");
            Check(sites.All(x=>Rooms[x.A].Floor<2),"No drops on bottom floor");
            stairs.Add(string.Join(",",Ids.Select(e.StairTarget)));
            drops.Add(string.Join(",",sites.Select(x=>$"{x.A}/{x.B}/{x.Index}/{x.Tile.Feature}")));
        }
        Check(stairs.Count>1 && drops.Count>1,"Both room and road placements vary between seeds");
    }

    // Isolate travel from battles. Keep all traps active and use the real
    // doors, stairs and movement even when setting up a distant starting point.
    static Expedition Travel(int seed=0)
    {
        var e=new Expedition(seed);
        e.Depart();
        e.Visited.UnionWith(Ids.Where(i=>e.RoomAt(i).Kind is RoomKind.Event or RoomKind.Battle or RoomKind.Treasure));
        return e;
    }

    static void Reach(Expedition e,int goal)
    {
        var route=Routes(e,e.Here);
        var steps=new Stack<int>();
        for(int i=goal;i!=e.Here;i=route[i]) steps.Push(i);
        foreach(int next in steps)
        {
            if(next==e.StairTarget(e.Here)) e.UseStairs();
            else
            {
                e.Walk(next);
                Check(e.Scene==Scene.Corridor,"Enter horizontal road");
                e.MoveBy(e.Road!.End);
                e.Interact();
            }
            Check(e.Scene==Scene.Map && e.Here==next && e.Visited.Contains(next),$"Travel to room {next}");
        }
    }

    public static void Stairs()
    {
        var e=Travel();
        e.UseStairs();
        Check(e.Here==0 && e.Floor==0,"Entrance is not a passage");
        int top=Ids.First(i=>Rooms[i].Floor==0 && e.StairTarget(i)>=0);
        Reach(e,top);
        int middle=e.StairTarget(top);
        e.Walk(middle);
        Check(e.Scene==Scene.Map && !e.Neighbor(middle),"Stairs are not a horizontal corridor");
        e.Team[0].Hp--;
        int t=e.TravelTurns, kits=e.CampKits;
        var visited=e.Visited.ToHashSet();
        e.UseStairs();
        Check(e.Here==middle && e.Floor==1 && e.Visited.Contains(middle) && e.CanCamp,"First arrival clears passage");
        Check(e.Traversed(top,middle) && e.Traversed(middle,top),"Stairs record traversal in both directions");
        e.UseStairs();
        Check(e.Here==top && e.CanCamp && e.CampKits==kits && e.TravelTurns==t &&
              e.Visited.SetEquals(visited.Append(middle)),"Round trip preserves room state without using supplies or turns");
        int lower=Ids.First(i=>Rooms[i].Floor==1 && e.StairTarget(i)>=0 && Rooms[e.StairTarget(i)].Floor==2);
        Reach(e,lower);
        e.UseStairs();
        Check(e.Floor==2 && e.Here==e.StairTarget(lower),"Bottom floor accessible through stairs");
        int bottom=e.Here;
        e.Retreat();
        e.UseStairs();
        Check(e.Scene==Scene.Home && e.Here==bottom,"No stair travel during settlement");
        e.CheckIn();
        e.Depart();
        Check(e.Floor==0 && e.Here==0 && e.Visited.SetEquals([0]) && e.TravelTurns==0 &&
              !e.Traversed(top,middle) && !e.Traversed(lower,bottom) &&
              Cells(e).All(x=>!x.Tile.Used && !x.Tile.Crossed && !x.Tile.Seen),"Fresh trip resets all floors");
    }

    static void CheckLanding(Expedition e,Cell cell,int turns)
    {
        Check(e.Scene==Scene.Map && e.Road==null && e.Destination==-1 && e.Position==0 &&
              e.Here==cell.LandingId && e.Place.Kind==RoomKind.Landing && e.Visited.Contains(e.Here),"Clear road and land safely");
        Check(e.TravelTurns==turns && cell.Used && !cell.Available,"One-time drop and exact turn count");
        Check(Ids.Any(i=>Rooms[i].Floor==e.Floor && e.StairTarget(i)>=0 &&
             Rooms[e.StairTarget(i)].Floor<e.Floor && e.Known(i)),"An exit back up is marked after the fall");
        int landing=e.Here;
        e.UseStairs();
        e.MoveBy(int.MaxValue);
        e.Interact();
        Check(e.Here==landing && e.Scene==Scene.Map && e.TravelTurns==turns,"No return through a drop or stale input");
    }

    public static void Descents()
    {
        foreach(int floor in new[]{0,1})
        foreach(Feature kind in new[]{Feature.Rope,Feature.Hole})
        {
            var e=Travel(floor+17);
            var (a,b,index,cell)=Cells(e).First(x=>Rooms[x.A].Floor==floor && x.Tile.Feature==kind);
            Reach(e,a);
            e.Walk(b);
            e.UseStairs();
            e.MoveBy(e.Road!.End);
            Check(e.Scene==Scene.Corridor && !cell.Used && cell.Crossed,"Walking past an optional descent is safe");
            e.Interact();
            e.Walk(a);
            int reverse=TileCount(a,b)-1-index;
            e.MoveBy(Corridor.Center(reverse));
            Check(e.Nearby==kind && e.CellAt(reverse)==cell,"Optional descent available from reverse direction");
            int turns=e.TravelTurns;
            e.Interact();
            CheckLanding(e,cell,turns);
            Reach(e,a);
            e.Walk(b);
            e.MoveBy(Corridor.Center(index));
            Check(e.CellAt(index)==cell && e.Nearby==Feature.Empty && e.Traversed(a,b),"Used drop remains exhausted on return");
        }
    }

    public static void Pitfalls()
    {
        foreach(int floor in new[]{0,1})
        foreach(bool reverse in new[]{false,true})
        foreach(bool skipFrames in new[]{false,true})
        {
            var e=Travel(42+floor);
            var (a,b,index,cell)=Cells(e).First(x=>Rooms[x.A].Floor==floor && x.Tile.Feature==Feature.Pit);
            if(reverse) { (a,b)=(b,a); index=TileCount(a,b)-1-index; }
            Reach(e,a);
            Check(!e.Traversed(a,b) && !cell.Used,"Pit road has not been cleared during setup");
            e.Walk(b);
            int turns=e.TravelTurns;
            if(!skipFrames)
            {
                e.MoveBy(Corridor.Center(index)-1);
                e.Interact();
                Check(e.Scene==Scene.Corridor && !cell.Used && e.TravelTurns==turns+index,"Pit cannot be triggered manually");
            }
            var hero=e.Team[0];
            int hp=hero.Hp;
            hero.Bleed=2;
            e.MoveBy(skipFrames?int.MaxValue:1);
            CheckLanding(e,cell,turns+index+1);
            Check(hero.Hp==hp-(skipFrames?2:1),"Wounds advance only through the pit tile");
            Check(cell.Crossed && cell.Seen && !e.Traversed(a,b),"Pit interrupts travel before opening far door");
            Reach(e,a);
            e.Walk(b);
            e.MoveBy(int.MaxValue);
            Check(e.Scene==Scene.Corridor && e.Nearby==Feature.Door && e.CellAt(index)==cell,"A spent pit never triggers twice");
        }
    }
}
