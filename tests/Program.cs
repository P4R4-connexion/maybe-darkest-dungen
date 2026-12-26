using Bellfall;

var catalog = Unit.Party().SelectMany(u => SkillBook.For(u.Kind)).Distinct().ToDictionary(s => s.Id);
var actions = new HashSet<string>();
var suites = new (string Name, Action Run)[] {
    ("Catalog", Catalog), ("Formation", Formation), ("Combos", Combos), ("Support", Support), ("Retreat", Retreat),
    ("Floor plan", FloorPlan), ("Turn back", TurnBack), ("Camping", Camping), ("Upper path", UpperPath), ("Lower path", LowerPath),
    ("Side passage", SidePassage), ("Defeat", Defeat), ("Corridor turns", CorridorTurns),
    ("Continuous corridor movement", ContinuousMovement), ("Frame-independent travel", ChunkedTravel),
    ("Hit chances", HitChances), ("Dodge effects", DodgeEffects), ("Mixed area hits", AreaHits),
    ("Equipment", Equipment), ("Universal gear slots", UniversalSlots), ("Field gear", FieldGear), ("Damage and crit", DamageAndCrit),
    ("Resistances", Resistances), ("Wound turns", WoundTurns),
    ("Every corridor both ways", AllRoads), ("Gear conservation", GearConservation),
    ("Fixed bag cells", PackTests.Cells), ("Supply stacks", PackTests.Supplies),
    ("Equipment slot swaps", PackTests.Slots), ("Full bag and overflow", PackTests.Overflow),
    ("Full bag supply rewards", PackTests.FullSupplies),
    ("Connected floors", DepthTests.Generation), ("Two-way stair rooms", DepthTests.Stairs),
    ("One-way rope and hole", DepthTests.Descents), ("Pitfall interruption", DepthTests.Pitfalls)
};
foreach (var (name, run) in suites)
{
    run();
    Console.WriteLine($"PASS {name}");
}
Check(actions.Count == 18 && actions.SetEquals(catalog.Keys), $"Expected 18 actions, exercised {actions.Count}");
Console.WriteLine($"PASS {suites.Length} scenarios, {actions.Count} distinct actions");

static void Check(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException(label);
}

void Catalog()
{
    foreach (var s in catalog.Values)
    {
        Check(s.From.Length > 0 && s.To.Length > 0 && s.From.Concat(s.To).All(r => r is >= 1 and <= 4), s.Id);
        Check((s.MarkHits > 0) == (s.MarkBonus > 0), $"Incomplete mark effect on {s.Id}");
        int[] values = [s.Damage, s.Shield, s.Power, s.Heal, s.MarkHits, s.MarkBonus, s.Snare, s.VsMark];
        var numbers = System.Text.RegularExpressions.Regex.Matches(s.Description, @"\d+").Select(m => int.Parse(m.Value));
        Check(values.All(v => v >= 0) && !values.Where(v => v > 0).Except(numbers).Any(), $"Tooltip for {s.Id}");
    }
    var edited = catalog["breath"] with { Damage = 37, To = [3, 4] };
    Check(edited.Description.Contains("37") && edited.Description.Contains("后排"), "Edited tooltip");
}

void Cast(Battle b, string id, Unit target)
{
    for (int left = b.Foes.Count; left > 0 && b.Current is { Hero: false }; left--) b.EnemyAct();
    int index = b.Skills.ToList().FindIndex(s => s.Id == id);
    Check(b.CanUse(index) && b.CanTarget(index, target), $"Cannot cast {id} on {target.Name}");
    b.Act(index, target);
    actions.Add(id);
}

static Battle WithHits(List<Unit> party,int level,int seed)
{
    return new Battle(party,level,new MedianRandom(seed));
}

static void HitChances()
{
    var b=new Battle(Unit.Party(),3,1);
    var hero=b.Party[0]; var target=b.Foes[0];
    Check(b.Party.Concat(b.Foes).All(u=>u.Accuracy==100 && u.Dodge==30),"Default stats");
    foreach(var (accuracy,dodge,expected) in new[]{(100,30,75),(30,30,5),(0,100,5),(31,30,6),(100,5,100),(100,0,105)})
    {
        hero.Accuracy=accuracy; target.Dodge=dodge;
        Check(Battle.HitChance(hero,target)==expected,"Accuracy minus dodge plus five");
    }
    int hits=0;
    for(int seed=0;seed<2000;seed++)
    {
        var f=new Battle(Unit.Party(),1,seed);
        f.Act(0,f.Foes[0]);
        var roll=new Random(seed).Next(100);
        bool hit=f.LastAction!.Impacts[0].Contact==Contact.Hit;
        Check(hit==(roll<75),"Strict roll boundary");
        if(hit) hits++;
    }
    Check(hits is >1450 and <1550,"Default frequency");
}

void DodgeEffects()
{
    var p=Unit.Party();
    var b=new Battle(p,3,0);
    var boss=b.Foes[0];
    boss.Marks=2; boss.MarkBonus=3; boss.Shield=4; boss.Dodge=1000;
    p[0].Power=3; p[0].Snare=1;
    Cast(b,"bash",boss);
    Check(b.LastAction!.Impacts[0].Contact==Contact.Dodge && b.Message.Contains("闪避"),"Dodge message");
    Check(boss.Marks==2 && boss.Shield==4 && boss.Hp==boss.MaxHp && p[0].Shield==5 &&
        p[0].Power==0 && p[0].Snare==0,"Miss leaves target intact, uses actor effects once");
    boss.Accuracy=0;
    b.EnemyAct();
    Check(b.LastAction!.Impacts[0].Contact==Contact.Dodge && p[0].Shield==5,"Enemies can miss");
    foreach(string skill in new[]{"mark","snare"})
    {
        var party=Unit.Party();
        (party[0],party[2])=(party[2],party[0]);
        var f=new Battle(party,1,0); f.Foes[0].Dodge=200;
        Cast(f,skill,f.Foes[0]);
        Check(f.Foes[0].Marks==0 && f.Foes[0].Snare==0,"No debuff on miss");
    }
    var shielded=WithHits(Unit.Party(),1,4);
    shielded.Foes[0].Shield=10;
    Cast(shielded,"slash",shielded.Foes[0]);
    Check(shielded.LastAction!.Impacts[0] is {Contact:Contact.Block, Absorbed:8, HpChange:0},"Block is not dodge");
}

void AreaHits()
{
    var p=Unit.Party();
    var b=new Battle(p,1,0);
    Cast(b,"wait",p[0]); Cast(b,"wait",p[1]);
    b.Foes[0].Dodge=b.Foes[2].Dodge=0;
    b.Foes[1].Dodge=200;
    Cast(b,"rain",b.Foes[0]);
    Check(b.LastAction!.Impacts.Select(i=>i.Contact).SequenceEqual([Contact.Hit,Contact.Dodge,Contact.Hit]),
        "Area hits rolled separately");
    var storm=WithHits(Unit.Party(),3,1);
    while(storm.Round==1) {
        if(storm.Current!.Hero) Cast(storm,"wait",storm.Current);
        else storm.EnemyAct();
    }
    Cast(storm,"wait",storm.Current!);
    storm.Party[1].Dodge=500;
    storm.EnemyAct();
    Check(storm.LastAction is {Id:"storm", Impacts.Length:4} && storm.LastAction.Impacts[1].Contact==Contact.Dodge,
        "Storm also uses each target's dodge");
}

void Formation()
{
    var p = Unit.Party();
    var b = WithHits(p, 1, 7);
    var f = b.Foes;
    Check(p.Select(u => u.Kind).SequenceEqual(["knight", "dragon", "crossbow", "priest"]), "Starting formation");
    Check(p.All(u => Battle.Book(u).Count == 4) && b.Skills.Count == 6, "Skill counts");
    Check(b.Queue.Count == 7 && b.Current == p[0] && b.Round == 1, "Opening round");
    Check(!b.CanUse(-1) && !b.CanUse(6) && !b.CanTarget(0, p[1]) && !b.CanTarget(0, f[2]), "Range");
    b.Act(4, p[3]);
    Check(b.Current == p[0] && p[0].Kind == "knight", "Illegal swap consumes no turn");
    Cast(b, "move", p[1]);
    b.EnemyAct();
    Check(b.Current == p[0] && p[0].Kind == "dragon" && !b.CanUse(0), "Immediate rank change");
    f[0].Hp = 1;
    Cast(b, "breath", f[1]);
    Check(!f[0].Alive && f[1].Hp == f[1].MaxHp - catalog["breath"].Damage && f[2].Hp == f[2].MaxHp, "Snapshot area before kills");
    Cast(b, "bolt", f[2]);
    Cast(b, "spark", f[2]);
    Check(!f[2].Alive && b.Round == 2 && b.Current == p[0] && b.Queue.All(u => u.Alive), "Next initiative");
    Check(!b.CanTarget(1, f[0]) && b.CanTarget(1, f[1]), "Dead targets skipped");
}

void Combos()
{
    var p = Unit.Party();
    var b = WithHits(p, 3, 7);
    var boss = b.Foes[0];
    Cast(b, "guard", p[0]);
    b.EnemyAct();
    Check(p[0].Hp == p[0].MaxHp && p[0].Shield == p[0].Defense, "Defense then shield absorb dive");
    Check(!b.CanTarget(2, p[1]) && !b.CanTarget(3, boss), "Scales and comet targeting");
    Cast(b, "scales", p[3]);
    Check(p[1].Shield == catalog["scales"].Shield && p[3].Shield == p[1].Shield, "Two shields");
    Cast(b, "mark", boss);
    Cast(b, "ward", p[1]);
    var mark = catalog["mark"];
    var frost = catalog["frost"];
    Check(boss.Marks == mark.MarkHits && p[1].Power == catalog["ward"].Power, "Buffs persist into next round");
    int before = boss.Hp;
    Cast(b, "slash", boss);
    Cast(b, "frost", boss);
    int expected = catalog["slash"].Damage + frost.Damage + catalog["ward"].Power
        + Math.Min(2, mark.MarkHits) * mark.MarkBonus + (mark.MarkHits >= 2 ? frost.VsMark : 0);
    Check(before - boss.Hp == expected, "Mark and frost bonuses");
    Check(boss.Marks == Math.Max(0, mark.MarkHits - 2) && p[1].Power == 0, "Buffs consumed");
    Cast(b, "snare", boss);
    before = p[0].Hp;
    Cast(b, "mend", p[0]);
    Check(p[0].Hp == Math.Min(before + catalog["mend"].Heal, p[0].MaxHp), "Healing cap");
    Cast(b, "bash", boss);
    before = p[0].Hp;
    b.EnemyAct();
    Check(boss.Snare == 0 && p[0].Shield == p[0].Defense && p[0].Hp == before, "Snare plus shield bash");
}

void Support()
{
    var p = Unit.Party();
    var b = WithHits(p, 3, 7);
    var f = b.Foes;
    Cast(b, "rally", p[3]);
    Check(p.All(u => u.Power == catalog["rally"].Power), "Party buff");
    Cast(b, "comet", f[2]);
    Cast(b, "rain", f[0]);
    int volley = catalog["rain"].Damage + catalog["rally"].Power;
    Check(f[0].Hp == f[0].MaxHp - volley && f[1].Hp == f[1].MaxHp - volley && !f[2].Alive, "Empowered volley");
    Check(b.Current == p[3] && !b.CanTarget(1, p[3]), "Skip dead enemy and reject overheal");
    int[] before = p.Select(u => u.Hp).ToArray();
    Cast(b, "wave", p[0]);
    Check(p.Select((u, i) => u.Hp == Math.Min(u.MaxHp, before[i] + catalog["wave"].Heal)).All(x => x), "Group healing");
    Cast(b, "wait", p[0]);
    Check(p[0].Shield == catalog["wait"].Shield, "Wait grants shield");
    p[1].Hp = p[2].Hp = 0;
    b = WithHits(p, 1, 1);
    Check(p[0].Shield == 0 && b.Queue.Count == 5, "New fight clears buffs but keeps casualties");
    Cast(b, "slash", b.Foes[0]);
    b.EnemyAct();
    Check(b.Current == p[3] && !b.CanTarget(1, p[1]) && !b.CanUse(2), "Compressed ranks and no revival");
}

void Retreat()
{
    var e = new Expedition(0);
    var roster = e.Roster.ToArray();
    e.Swap(1, 3);
    Check(roster.Length==4 && e.Team.Count==0 && e.Members.SequenceEqual(roster),
        "No active formation or swapping in town");
    for (int i = 0; i < 5; i++) e.Buy();
    Check(e.Bottles == Expedition.PackSize && e.Purse == 45 - 3 * Expedition.Price, "Purchase limit");
    e.Depart();
    Check(e.Team.SequenceEqual(roster) && !ReferenceEquals(e.Team,e.Roster), "Create a formation on departure");
    e.Swap(1, 3);
    Check(e.Team[1]==roster[3] && e.Team[3]==roster[1] && e.Roster.SequenceEqual(roster),
        "Room swaps change only this trip's formation");
    e.Walk(11);
    Check(e.Scene == Scene.Map && e.Here == 0 && e.Team[1].Kind == "priest" && e.Known(1) && !e.Known(5), "Map restrictions");
    Walk(e, 2, 0, 2);
    Check(e.Loot == 20 && e.Bottles == Expedition.PackSize, "No repeat cache");
    int purse = e.Purse;
    e.Retreat();
    Check(e.Scene == Scene.Home && e.Purse == purse + 20, "Map retreat banks loot");
    Check(e.Team.Count==0 && e.Roster.SequenceEqual(roster),"Home discards the formation without reordering the roster");
    e.CheckIn();
    e.Depart();
    Check(e.Team.SequenceEqual(roster),"Fresh formation uses the town roster order");
    Walk(e, 2, 0, 1);
    e.Swap(1,3);
    Check(e.Team.SequenceEqual(roster),"Direct exploration swaps cannot bypass combat turns");
    e.Resolve();
    Check(e.Scene == Scene.Fight && e.Loot == 20, "Unfinished battle");
    e.Team[1].Hp = 0;
    e.Retreat();
    e.Retreat();
    Check(e.Scene == Scene.Home && e.Fight == null && e.Purse == purse + 30, "Battle retreat banks half once");
    e.CheckIn();
    Check(e.Scene == Scene.Inn && e.Team.Count==0 && e.Members.SequenceEqual(roster) &&
        roster.All(u => u.Hp == u.MaxHp), "Inn recovery");
}

static void FloorPlan()
{
    var rooms = Expedition.Rooms;
    Check(rooms.Select(r => r.Kind).ToHashSet().SetEquals([RoomKind.Event, RoomKind.Battle, RoomKind.Treasure, RoomKind.Landing]), "Base room kinds");
    Check(rooms.Select(r => (r.Floor,r.X,r.Y)).Distinct().Count() == rooms.Length, "Room coordinates per floor");
    Check(rooms.Count(r => r.IsBoss) == 1 && rooms[11].IsBoss && rooms[11].Kind == RoomKind.Battle, "Boss room");
    var edges = new HashSet<(int, int)>();
    foreach (var (a, b) in Expedition.Links)
    {
        Check((uint)a < rooms.Length && (uint)b < rooms.Length && a != b, "Corridor endpoints");
        Check(rooms[a].X == rooms[b].X || rooms[a].Y == rooms[b].Y, $"Diagonal corridor {a} -> {b}");
        Check(edges.Add((Math.Min(a, b), Math.Max(a, b))), "Duplicate corridor");
    }
    var reached = rooms.Select((r,i)=>(r.Floor,i)).DistinctBy(p=>p.Floor).Select(p=>p.i).ToHashSet();
    var pending = new Queue<int>(reached);
    while (pending.TryDequeue(out int here))
    {
        foreach (var (a, b) in edges)
        {
            if (a != here && b != here) continue;
            int next = a == here ? b : a;
            if (reached.Add(next)) pending.Enqueue(next);
        }
    }
    Check(reached.Count == rooms.Length, "Disconnected floor plan");
}

// A wounded party with supplies can camp in any cleared room.
static void CheckCampInRoom(Expedition e)
{
    if (e.Scene != Scene.Map || e.CampKits == 0) return;
    var hero = e.Team.First(u => u.Alive);
    int hp = hero.Hp;
    hero.Hp = 1;
    Check(e.Visited.Contains(e.Here) && e.CanCamp, $"Camp in cleared room {e.Here}");
    hero.Hp = hp;
}

static void Walk(Expedition e, params int[] route)
{
    foreach (int next in route)
    {
        int source = e.Here;
        int loot = e.Loot;
        int kits = e.CampKits;
        bool crossed = e.Traversed(source, next);
        e.Walk(next);
        Check(e.Scene == Scene.Corridor && e.Here == source, $"No corridor {source} -> {next}");
        e.Camp();
        Check(e.CampKits == kits, "Cannot camp in a corridor");
        int steps = Expedition.TileCount(source, next);
        Check(steps > 1 && steps == e.Road!.Length && e.Destination == next, "Corridor length and destination");
        for (int step = 0; step < steps; step++)
        {
            Check(e.Position == step*Corridor.Span && e.Here == source && e.Loot == loot && !e.CanCamp, "Premature corridor result");
            Check(e.Traversed(source, next) == crossed && e.Traversed(next, source) == crossed,
                $"Corridor record changed before arrival {source} -> {next}");
            e.MoveBy(Corridor.Span);
        }
        Check(e.Scene==Scene.Corridor && e.Here==source && !e.CanMove(1),"Wait at the door");
        e.Interact();
        Check(e.Here == next && e.Scene != Scene.Corridor && e.Position == 0 && e.Destination == -1, $"Arrival at room {next}");
        Check(e.Traversed(source, next) && e.Traversed(next, source), $"Both directions recorded {source} <-> {next}");
        CheckCampInRoom(e);
    }
}

static void Event(Expedition e, int room, int option = 0)
{
    Walk(e, room);
    Check(e.Scene == Scene.Event && e.Place.Kind == RoomKind.Event && !e.CanCamp, $"Expected event at {room}");
    e.Choose(option);
    Check(e.Scene == Scene.Map && e.Visited.Contains(room), $"Resolve event at {room}");
    CheckCampInRoom(e);
}

static void TurnBack()
{
    var e = new Expedition(0);
    for (int i = e.Bottles; i < Expedition.PackSize; i++) e.Buy();
    e.Depart();
    Check(e.Known(2) && !e.Traversed(0, 2), "Knowing a destination does not complete its corridor");
    e.Walk(2);
    e.MoveBy(Corridor.Span);
    e.Walk(1);
    Check(e.Destination == 2 && e.Position == Corridor.Span, "Cannot switch routes in a corridor");
    e.MoveBy(-Corridor.Span); e.Interact();
    e.MoveBy(Corridor.Span);
    Check(e.Here == 0 && e.Scene == Scene.Map && e.Position == 0 && e.Destination == -1, "Return to source");
    Check(e.Loot == 0 && e.Visited.SetEquals([0]), "Turning back claims no room rewards");
    Check(!e.Traversed(0, 2) && !e.Traversed(2, 0), "Turning back leaves an untraveled corridor unmarked");
    Walk(e, 4);
    e.Choose(0);
    Check(e.Scene == Scene.Event && !e.Visited.Contains(4), "Potion stack limit blocks potion option");
    e.Choose(1);
    e.Choose(1);
    Check(e.Loot == 16 && e.Scene == Scene.Map, "Alternative event reward only once");
    e.Walk(0);
    e.MoveBy(Corridor.Span);
    e.MoveBy(-Corridor.Span); e.Interact();
    Check(e.Here == 4 && e.Traversed(0, 4) && e.Traversed(4, 0), "Turning back preserves earlier crossings");
}

static void CorridorTurns()
{
    var e=new Expedition(0);
    e.Depart();
    e.Team[1].Hp-=8; e.Team[2].Hp=0;
    e.Walk(2);
    var road=e.Road!;
    Check(road.Length==4 && !e.CellAt(2).Seen && Expedition.TileCount(14,15)==8,"Long and short maps");
    e.MoveBy(0); e.MoveBy(-1);
    Check(e.TravelTurns==0 && e.Nearby==Feature.Door,"Bounds cost no turns");
    e.MoveBy(Corridor.Center(1));
    e.Interact(); e.Interact();
    Check(e.LightTurns==4 && e.TravelTurns==1 && e.CellAt(1).Used,"Interaction is free");
    e.MoveBy(-e.Position);
    e.MoveBy(Corridor.Center(1)); e.Interact();
    Check(e.LightTurns==1 && e.TravelTurns==4 && e.Team[1].Hp==e.Team[1].MaxHp-5,"Backtracking, no repeat lantern");
    e.MoveBy(Corridor.Span);
    e.Interact(); e.Interact();
    Check(e.Loot==3 && e.Finds==1,"One satchel");
    e.MoveBy(road.End);
    Check(e.LightTurns==0 && e.Team[1].Hp==e.Team[1].MaxHp-4 && !e.Team[2].Alive,"Healing expires without revival");
    Check(!e.Traversed(0,2) && e.Here==0 && e.Loot==3 && e.TravelTurns==7,"Door waits for interaction");
    e.Interact();
    e.Walk(0);
    Check(e.Road==road && e.CellAt(1).Used && e.CellAt(2).Used,"Reversed instance");
    e.MoveBy(Corridor.Center(1)); e.Interact();
    Check(e.Loot==23 && e.TravelTurns==8,"Persistent loot");
    e.MoveBy(-e.Position);
    e.Interact(); e.Retreat(); e.CheckIn(); e.Depart(); e.Walk(2);
    Check(e.TravelTurns==0 && !e.CellAt(1).Used && e.Road!=road,"New maps per expedition");
}

static void ContinuousMovement()
{
    const int tile=Corridor.Span;
    var e=new Expedition(0);
    e.Depart(); e.Walk(2);
    var hero=e.Team[0]; hero.Bleed=2;
    e.MoveBy(tile-1);
    e.Interact();
    Check(e.Position==tile-1 && e.TravelTurns==0 && hero.Bleed==2 && e.LightTurns==0,"Partial motion stays partial");
    e.MoveBy(1);
    Check(e.TravelTurns==1 && hero.Bleed==1 && e.CellAt(0).Crossed && !e.CellAt(1).Crossed,"First full tile");
    for(int i=0;i<100;i++) { e.MoveBy(1); e.MoveBy(-2); e.MoveBy(1); }
    Check(e.Position==tile && hero.Bleed==1 && e.TravelTurns==1,"Jitter over the same boundary cannot tick");
    e.MoveBy(tile/2-Corridor.Reach-1);
    e.Interact();
    Check(e.Nearby==Feature.Empty && e.LightTurns==0,"No remote interaction");
    e.MoveBy(1);
    Check(e.Nearby==Feature.Lantern,"Reach does not require standing at tile center");
    e.MoveBy(2*tile);
    Check(e.TravelTurns==3 && e.LightTurns==0 && e.Finds==0 && hero.Bleed==0,"Pass objects freely");
    e.MoveBy(-tile/2);
    Check(e.Nearby==Feature.Satchel && e.TravelTurns==3,"Turn back mid-tile to recover a missed satchel");
    e.Interact();
    Check(e.Finds==1 && e.Nearby==Feature.Empty,"Interaction works when backtracking");
    e.MoveBy(int.MaxValue); e.MoveBy(int.MaxValue);
    Check(e.Position==4*tile && e.TravelTurns==4 && e.Here==0 && !e.Traversed(0,2),"No auto-entry");
    e.MoveBy(int.MinValue); e.MoveBy(int.MinValue);
    Check(e.Position==0 && e.TravelTurns==8 && e.Scene==Scene.Corridor,"Reverse crossing and clamp");
    e.Interact();
    e.Walk(2);
    Check(e.CellAt(2).Used && !e.CellAt(1).Used && e.TravelTurns==8,"Re-entry retains physical path");
    e.MoveBy(Corridor.Center(1));
    for(int i=0;i<8;i++)
    {
        e.MoveBy(i%2==0?tile:-tile);
        Check(e.TravelTurns==10+i,"One turn from one tile center to the next, including reversal");
    }
}

static void ChunkedTravel()
{
    static Expedition Begin()
    {
        var e=new Expedition(0);
        e.Depart(); e.Walk(4);
        e.Team[0].Poison=3;
        e.MoveBy(Corridor.Center(1)); e.Interact();
        return e;
    }
    var a=Begin(); var b=Begin(); var random=new Random(73);
    for(int i=0;i<350;i++)
    {
        int delta=random.Next(-19000,19001);
        a.MoveBy(delta);
        while(delta!=0)
        {
            int part=Math.Sign(delta)*Math.Min(random.Next(1,600),Math.Abs(delta));
            b.MoveBy(part); delta-=part;
        }
        Check(a.Position==b.Position && a.Nearby==b.Nearby && a.TravelTurns==b.TravelTurns &&
            a.LightTurns==b.LightTurns && a.Team[0].Hp==b.Team[0].Hp && a.Team[0].Poison==b.Team[0].Poison,
            "Splitting time into frames cannot change motion or effects");
    }
}

static void Camping()
{
    var e = new Expedition(0);
    e.Depart();
    e.Camp();
    Check(!e.CanCamp && e.CampKits == 1, "Full health blocks camping");
    CheckCampInRoom(e);
    var p = e.Team;
    p[0].Hp = 1;
    p[1].Hp--;
    p[2].Hp = 0;
    Walk(e, 2);
    Check(e.CanCamp && p[0].Hp == 1 && e.CampKits == 1, "No automatic rest on arrival");
    e.Camp();
    Check(!e.CanCamp && e.CampKits == 0 && p[0].Hp == 1 + Expedition.CampHeal, "Spend one camp kit");
    Check(p[1].Hp == p[1].MaxHp && !p[2].Alive, "Camp respects max HP and death");
    e.Camp();
    Check(p[0].Hp == 1 + Expedition.CampHeal && e.CampKits == 0, "No free second camp");
    Event(e, 6, 1);
    e.Camp();
    Check(p[0].Hp == 1 + 2 * Expedition.CampHeal && e.CampKits == 0, "Camp after event resolution");
    e.Retreat();
    e.CheckIn();
    e.Depart();
    Check(e.CampKits == 1, "Kit refilled for a new trip");
}

void Play(Battle b, bool exposeLeader = false)
{
    for (int step = 0; step < 100 && b.Current != null; step++)
    {
        if (!b.Current.Hero) b.EnemyAct();
        else if (!exposeLeader) Cast(b, b.Skills[0].Id, b.Foes.First(t => b.CanTarget(0, t)));
        else if (b.Current == b.Party[0]) Cast(b, "guard", b.Party[1]);
        else Cast(b, "wait", b.Current);
    }
    Check(b.Won || b.Lost, "Battle did not terminate");
}

void ClearRoom(Expedition e, int room)
{
    Walk(e, room);
    Check(e.Scene == Scene.Fight && !e.CanCamp && !e.Visited.Contains(room), $"Expected battle at {room}");
    var b = e.Fight!;
    Play(b);
    int loot = e.Loot;
    e.Resolve();
    e.Resolve();
    Check(b.Won && e.Scene == Scene.Spoils && e.Loot == loot + e.Prize && e.Visited.Contains(room),
        $"Resolve {room} expected victory, got {e.Scene} ({b.Message})");
    Check(!e.CanCamp, "No camping during victory settlement");
    e.Continue();
    CheckCampInRoom(e);
}

void UpperPath()
{
    var e = new Expedition(2); // old sluice and library both hold treasure
    e.Depart();
    ClearRoom(e, 1);
    int hp = e.Team[0].MaxHp - 12;
    e.Team[0].Hp = hp;
    Walk(e, 3);
    Check(e.Scene == Scene.Event && e.Team[0].Hp == hp && !e.CanCamp, "Event awaits player choice");
    e.Choose(0);
    e.Choose(0);
    Walk(e, 13, 3, 1, 3);
    Check(e.Wins == 1 && e.Loot == 34 && e.Team[0].Hp == hp + 9, "No repeat fight or event");
    Event(e, 5);
    Check(e.HasKey && Enumerable.Range(0, Expedition.Rooms.Length).All(e.Known), "Key and survey");
    Check(!e.Traversed(5, 7), "Survey reveals rooms without claiming corridors");
    ClearRoom(e, 7);
    Walk(e, 9);
    Event(e, 12);
    ClearRoom(e, 11);
    Check(e.Scene == Scene.Home && e.Victories == 1 && e.Wins == 3 && e.Purse == 45 + 14 + 22 + 40 + 60, "Boss reward");
    e.CheckIn();
    e.Depart();
    Check(e.Trips == 2 && !e.HasKey && !e.Known(5) && e.Visited.SetEquals([0]) && e.Wins == 0 && e.Victories == 1, "Fresh trip");
    Check(Expedition.Links.All(edge => !e.Traversed(edge.A, edge.B)), "New trip clears all corridor records");
}

void LowerPath()
{
    var e = new Expedition(15); // trap away from the key detour
    e.Depart();
    e.Drink(e.Team[0]);
    Walk(e, 2);
    Check(e.Bottles == 3, "Full health does not waste potion");
    Event(e, 6, 1);
    Check(e.CampKits == 2, "Extra kit from workshop");
    ClearRoom(e, 14);
    e.Drink(e.Team[3]);
    Event(e, 4);
    Check(!e.Traversed(0, 4), "Visiting both ends by a detour does not mark the direct corridor");
    Check(e.Bottles == 3, "Potion event refills one bottle");
    ClearRoom(e, 8);
    Walk(e, 9);
    Event(e, 12);
    e.Walk(11);
    Check(e.Here == 12 && !e.HasKey && e.Scene == Scene.Map, "Locked altar");
    Check(!e.Traversed(12, 11), "Locked corridors remain untraveled");
    Walk(e, 9);
    ClearRoom(e, 7);
    Check(e.CanCamp, "Can camp immediately after clearing a battle");
    e.Camp();
    Check(e.CampKits == 1, "Spend one of two kits");
    Event(e, 5, 1);
    int loot = e.Loot;
    Check(loot == 20 + 14 + 22 + 20 + 22 + 20, "Lower path rewards and key room coin option");
    Walk(e, 7);
    int before = --e.Team[0].Hp;
    Check(e.CanCamp, "Can camp on returning to a previously cleared battle");
    e.Camp();
    Check(e.CampKits == 0 && e.Team[0].Hp == Math.Min(before + Expedition.CampHeal, e.Team[0].MaxHp), "Use remaining kit on revisit");
    Walk(e, 9, 12);
    Check(e.HasKey && e.Loot == loot && e.Wins == 3, "Second key option and cleared rooms");
    foreach (var hero in e.Team) e.Drink(hero);
    ClearRoom(e, 11);
    Check(e.Scene == Scene.Home && e.Victories == 1, "Lower path win");
}

void SidePassage()
{
    var e = new Expedition(17); // unbroken long corridor to the cache
    e.Depart();
    Event(e, 4, 1);
    ClearRoom(e, 14);
    Walk(e, 15);
    ClearRoom(e, 10);
    Event(e, 12, 1);
    Check(e.Wins == 2 && !e.HasKey, "Side passage to altar");
}

void Defeat()
{
    var e = new Expedition(0);
    e.Depart();
    Walk(e, 2);
    e.Team[0].Hp = 1;
    e.Drink(e.Team[0]);
    Check(e.Team[0].Hp == 1 + Expedition.Cure && e.Bottles == 2, "Potion");
    e.Team[0].Hp = 1;
    Walk(e, 0, 1);
    var b = e.Fight!;
    Play(b, exposeLeader: true);
    Check(e.Team.Skip(1).All(u => u.Alive), "Player died while allies survived");
    e.Retreat();
    e.Resolve();
    Check(b.Lost && b.Current == null && e.Scene == Scene.Defeat && e.Loot == 0 && e.Purse == 45, "Death ends run");
}

static void AllRoads()
{
    var e=new Expedition(0);
    e.Depart();
    // Isolate movement from encounters. Traverse the actual graph, visiting
    // each physical link twice, once from each end, even around loops.
    e.Visited.UnionWith(Enumerable.Range(0,Expedition.Rooms.Length));
    // Drop sites are covered with live triggers in DepthTests. Here walk
    // every physical link uninterrupted, including roads on the lower floors.
    foreach(var (a,b) in Expedition.Links)
        for(int i=0;i<Expedition.TileCount(a,b);i++)
            if(e.ChartedCell(a,b,i) is {LandingId:>=0} drop) drop.Used=true;
    var seen=new HashSet<(int,int)>();
    var stairs=new HashSet<int>();
    int turns=0;
    void Follow(int here)
    {
        int other=e.StairTarget(here);
        if(other>=0 && stairs.Add(Math.Min(other,here)))
        {
            e.UseStairs();
            Check(e.Here==other,"Stairs to connected floor");
            Follow(other);
            e.UseStairs();
            Check(e.Here==here,"Stairs back to original floor");
        }
        foreach(var edge in Expedition.Links)
        {
            var (a,b)=edge;
            if((a!=here && b!=here) || !seen.Add(edge)) continue;
            int next=a==here?b:a;
            e.Walk(next);
            int count=Expedition.TileCount(a,b);
            var cells=Enumerable.Range(0,count).Select(e.CellAt).ToArray();
            Check(cells.Length is 4 or 8 && cells.Distinct().Count()==cells.Length &&
                cells.All(c=>c.Feature!=Feature.Door),"Doors are outside the map tiles");
            for(int i=0;i<count;i++)
            {
                e.MoveBy(Corridor.Span/2);
                Check(e.ChartedCell(here,next,i)==cells[i] && e.ChartedCell(next,here,count-i-1)==cells[i],
                    "Map and scene refer to the same tile");
                if(cells[i].Available) e.Interact();
                e.MoveBy(Corridor.Span/2);
                Check(e.TravelTurns==++turns && cells[i].Seen && cells[i].Crossed,"One turn per traversed map tile");
            }
            e.Interact();
            Check(e.Here==next && e.Traversed(a,b),"Enter through far door");
            Follow(next);
            e.Walk(here);
            Check(cells.Reverse().SequenceEqual(Enumerable.Range(0,count).Select(e.CellAt)),"Reverse physical tile identity");
            for(int i=0;i<count;i++)
            {
                e.MoveBy(Corridor.Span/2);
                Check(e.Nearby==Feature.Empty && !e.CellAt(i).Available,"No repeated rewards");
                e.MoveBy(Corridor.Span/2);
                Check(e.TravelTurns==++turns,"One turn per tile on return trip");
            }
            e.Interact();
        }
    }
    Follow(0);
    Check(e.Here==0 && seen.Count==Expedition.Links.Length && turns==2*seen.Sum(edge=>Expedition.TileCount(edge.Item1,edge.Item2)),
        "Full graph back at entrance");
}

static GearSlot[] Loadout(Expedition e) =>
    e.Members.SelectMany(u=>Enumerable.Range(0,GearSlot.Count).Select(u.Slot)).ToArray();

static void GearConservation()
{
    var e=new Expedition(0);
    var random=new Random(914);
    Gear[] All()=>e.AvailableGear().Concat(Loadout(e).Select(s=>s.Item).OfType<Gear>()).ToArray();
    for(int trip=0;trip<12;trip++)
    {
        var owned=All();
        for(int k=0;k<50;k++)
        {
            int slot=random.Next(GearSlot.Count); var member=e.Members[random.Next(e.Members.Count)];
            var item=e.AvailableGear().LastOrDefault();
            if(k%3==0) e.Unequip(member,slot);
            else if(item!=null) e.Equip(member,slot,item);
        }
        Check(owned.ToHashSet().SetEquals(All()) && owned.Length==All().Length,"Unique inn items");
        var saved=Loadout(e);
        // Use a satchel, since the warehouse can become a passage this trip.
        e.Depart(); e.Walk(2); e.MoveBy(Corridor.Center(2)); e.Interact();
        e.MoveBy(-e.Position); e.Interact();
        var drop=e.AvailableGear().Single();
        var carried=saved.Select(s=>s.Item).OfType<Gear>().Append(drop).ToHashSet();
        for(int k=0;k<100;k++)
        {
            var hp=e.Team.Select(u=>u.Hp).ToArray();
            int index=random.Next(GearSlot.Count); Unit a=e.Team[random.Next(e.Team.Count)], b=e.Team[random.Next(e.Team.Count)];
            switch(random.Next(5))
            {
                case 0:if(e.AvailableGear().FirstOrDefault() is Gear item) e.Equip(a,index,item);break;
                case 1:e.Unequip(a,index);break;
                case 2:e.SwapSlots(a,0,1);break;
                case 3:e.MoveInBag(random.Next(Expedition.BagCapacity),random.Next(Expedition.BagCapacity));break;
                default:e.Exchange(a,index,b,random.Next(GearSlot.Count));break;
            }
            Check(e.Team.Select((u,i)=>u.Hp<=hp[i] && u.Hp<=u.MaxHp).All(v=>v),"No healing or overheal");
            var active=All();
            Check(active.Length==carried.Count && carried.SetEquals(active),
                "Exactly one copy of each departure item and find, across worn slots and pack");
        }
        e.Retreat(); e.CheckIn();
        Check(Loadout(e).SequenceEqual(saved) &&
            All().Length==owned.Length+1 && All().ToHashSet().SetEquals(owned.Append(drop)),"Restore across trips");
    }
    foreach(var u in e.Members)
        for(int i=0;i<GearSlot.Count;i++) e.Unequip(u,i);
    var pair=e.AvailableGear().Where(g=>g.Name=="余烬之戒").ToArray();
    var hero=e.Members[0];
    Check(pair.Length==2 && e.Equip(hero,0,pair[0]) && e.Equip(hero,1,pair[1]) &&
        hero.Value(Stat.Damage)==4 && hero.MaxHp==30,"Two separate copies of the same item can stack");
}

static void UniversalSlots()
{
    Check(GearSlot.Count==2 && GearSlot.Title(0)=="装备一" && GearSlot.Title(1)=="装备二","Two shared slots");
    foreach(var first in Enum.GetValues<GearType>())
    foreach(var second in Enum.GetValues<GearType>())
    {
        var e=new Expedition(0);
        var hero=e.Members[0];
        var left=e.AvailableGear().First(g=>g.Type==first);
        var right=e.AvailableGear().First(g=>g.Type==second && g!=left);
        Check(e.Equip(hero,0,left) && e.Equip(hero,1,right) && hero.Slot(0).Item==left && hero.Slot(1).Item==right,
            $"Allow {first} and {second}");
        Check(!e.Equip(hero,1,left) && !e.Equip(e.Members[1],0,right) && hero.Slot(1).Item==right,
            "One physical item cannot occupy two slots");
        Check(!e.Equip(hero,2,e.AvailableGear().First()) && !e.Unequip(hero,2) && !e.Unequip(hero,-1) &&
            !e.Exchange(hero,0,e.Members[1],2) && !e.Exchange(hero,-1,e.Members[1],0),"No third or negative slot");
    }
}

static void Equipment()
{
    var e=new Expedition(0);
    var hero=e.Members[0]; var mate=e.Members[1];
    var stock=e.AvailableGear().ToArray();
    Check(e.Members.Count==4 && e.Members.All(u=>u.Slot(0).Item?.Type==GearType.Weapon && u.Slot(1).Item?.Type==GearType.Armor),
        "Each hero starts with a weapon and armor");
    Check(stock.Select(i=>i.Name).SequenceEqual(["破阵重刃","细羽弩","铆钉甲","雾纱斗篷","猎手指环","琥珀吊坠",
        "银线结","引路铃","红铜扣","龙角坠","猫眼石","橙花结"]),"Original stock followed by four spare charms");
    var sword=stock.Single(i=>i.Name=="破阵重刃");
    var armor=stock.Single(i=>i.Name=="铆钉甲");
    var charm=stock.Single(i=>i.Name=="猎手指环");
    var original=hero.Slot(0).Item!;
    Check(!e.Equip(hero,2,sword) && !e.Equip(hero,-1,sword) && !e.Equip(Unit.Party()[0],0,sword),
        "Invalid equipment index and owner");
    Check(!e.Equip(hero,0,GearBook.Stock()[0]),"Cannot equip an unowned copy");
    Check(e.Equip(hero,0,sword) && !e.Equip(mate,0,sword) && e.AvailableGear().Contains(original),"Weapon ownership");
    Check(hero.Accuracy==88 && hero.DamageRange(8)==(10,12) && Battle.Book(hero)[0].Describe(hero).Contains("10–12"),
        "Weapon damage and tooltip");
    Check(e.Equip(hero,1,armor) && hero.Defense==3 && hero.Hp==40 && hero.MaxHp==40 && hero.Dodge==18,"Armor");
    Check(e.Unequip(hero,1) && hero.MaxHp==36 && hero.Hp==36,"Remove armor in inn");
    Check(!e.Exchange(hero,1,mate,0) && !e.Exchange(hero,0,hero,1),"No exchanges with empty slots or self");
    int crit=hero.Crit;
    Check(e.Equip(hero,1,charm) && hero.Crit==crit+10 && hero.Accuracy==83,"Weapon and charm bonuses");
    var wand=mate.Slot(0).Item;
    Check(e.Exchange(hero,1,mate,0) && mate.Slot(0).Item==charm && hero.Slot(1).Item==wand &&
        hero.Crit==crit+2 && hero.Accuracy==88,"Trade charm for weapon across slot indices");
    Check(e.Unequip(mate,0) && e.AvailableGear().Contains(charm) && !e.Unequip(mate,0),"Remove once");
    var all=e.AvailableGear().Concat(Loadout(e).Select(s=>s.Item).OfType<Gear>()).ToArray();
    Check(e.AvailableGear().Count()==stock.Length+1 && all.Length==20 &&
        all.Distinct().Count()==all.Length,"No missing or duplicated gear");
}

void FieldGear()
{
    var e=new Expedition(0);
    Unit a=e.Roster[0],b=e.Roster[1];
    var home=e.AvailableGear().First();
    Check(e.Unequip(a,1),"Leave one empty slot");
    var saved=Loadout(e);
    var sword=a.Slot(0).Item!; var armor=b.Slot(1).Item!;
    int count=e.AvailableGear().Count();
    e.Depart();
    Check(!e.AvailableGear().Any() && !e.Equip(a,0,home),"No access to locker on mission");
    Check(e.Unequip(a,0) && a.Slot(0)==default && e.AvailableGear().Single()==sword &&
        e.Equip(a,0,sword) && !e.AvailableGear().Any(),"Departure equipment can be removed and worn again");
    e.Walk(2);
    e.MoveBy(Corridor.Center(2));
    e.Interact(); e.Interact();
    var drop=e.AvailableGear().Single();
    Check(e.Equip(a,0,drop) && !e.Equip(b,1,drop) && e.AvailableGear().Single()==sword,
        "The previous weapon goes into the dropped item's cell");
    Check(a.MaxHp==33 && a.Hp==33 && a.Slot(0).Item==drop,"Field charm replaces a weapon");
    Check(e.Exchange(a,0,b,1) && a.Hp==33 && b.Hp==27 && b.Slot(1).Item==drop,"Exchange across types in field");
    Check(e.Unequip(b,1) && b.Slot(1)==default && b.Hp==27 && b.MaxHp==30 && !e.Unequip(b,1),
        "Unequip clears the slot without healing");
    Check(e.Equip(b,1,sword) && e.Equip(a,1,drop) && e.Unequip(a,1) && a.Slot(1)==default,
        "A teammate can use a removed starter weapon while another slot is emptied");
    Check(e.Equip(a,0,drop) && e.AvailableGear().Single()==armor,"Replace the traded armor");
    e.MoveBy(e.Road!.End);
    e.Interact();
    Check(e.Finds==2 && e.AvailableGear().Count()==2,"Treasure awards another item");
    var bow=e.AvailableGear().Single(g=>g!=armor);
    Check(e.Equip(a,0,bow) && a.Slot(0).Item==bow && e.AvailableGear().ToHashSet().SetEquals([armor,drop]),
        "Replacing a find returns it to the bag");
    Check(e.Unequip(a,0) && a.Slot(0)==default && !e.Unequip(a,0),"No hidden item under the replaced gear");
    Check(e.Equip(a,0,bow) && e.Equip(a,1,drop) && e.AvailableGear().Single()==armor,"Use both finds at once");
    Walk(e,0,2,0);
    Check(e.Finds==2,"No repeat items for treasure");
    Check(e.Exchange(a,0,b,0),"Exchange in a room");
    e.Swap(1,3);
    Walk(e,1);
    Check(!e.CanChangeGear && !e.AvailableGear().Any() && !e.Exchange(a,0,b,0) && !e.Unequip(a,1) &&
        !e.MoveInBag(0,1) && !e.SwapSlots(a,0,1) && !e.Equip(b,0,armor),"Locked in combat");
    e.Retreat(); e.CheckIn();
    Check(Loadout(e).SequenceEqual(saved),"Original configuration restored");
    Check(e.AvailableGear().Count()==count+2 && e.AvailableGear().Count(g=>g==drop)==1 &&
        e.AvailableGear().Count(g=>g==bow)==1,"All loot transferred once");
    e.Depart(); Walk(e,4);
    Check(!e.CanChangeGear && !e.Exchange(a,0,b,0) && !e.MoveInBag(1,0) && !e.Unequip(a,0,19),"Locked during event");
    e.Choose(1); Walk(e,0,1);
    Play(e.Fight!); e.Resolve(); e.Resolve();
    Check(e.Finds==1 && e.PrizeGear!=null && !e.CanChangeGear && !e.MoveInBag(0,1) &&
        !e.Equip(a,0,e.PrizeGear),"Victory gear granted exactly once and locked during settlement");
    e.Continue();
    Check(e.AvailableGear().Single()==e.PrizeGear,"Accessible after accepting result");
}

void DamageAndCrit()
{
    var e=new Expedition(0);
    var hero=e.Members[0];
    e.Equip(hero,0,e.AvailableGear().First());
    var f=new Battle(e.Members,3,new FixedRandom(0));
    Cast(f,"slash",f.Foes[0]);
    Check(f.LastAction!.Impacts[0] is {Critical:true,HpChange:-17} && f.Message.Contains("暴击"),
        "11 base damage, critical rounded up");
    f.EnemyAct();
    Check(hero.Hp==22,"15 critical minus one defense");
    var gear=e.AvailableGear().First(i=>i.Name=="铆钉甲");
    e.Equip(hero,1,gear);
    f=new Battle(e.Members,3,new MedianRandom(1));
    Cast(f,"wait",hero);
    f.EnemyAct();
    Check(hero.Hp==39 && hero.Shield==0 && f.LastAction!.Impacts[0].Absorbed==6,"Armor before shield");
}

void Resistances()
{
    var noCharm=new Battle(Unit.Party(),1,new FixedRandom(20));
    Cast(noCharm,"rally",noCharm.Party[0]);
    noCharm.EnemyAct();
    Check(noCharm.Party[0].Bleed==2,"A roll of 20 inflicts bleeding without a charm");
    foreach(var stat in new[]{Stat.Bleed,Stat.Poison,Stat.Blind,Stat.Mark,Stat.Snare})
    {
        var hero=Unit.Party()[0];
        var charm=new Gear("测试",GearType.Charm,"bell",new Affix(stat,120));
        hero.SetSlot(1,new GearSlot(charm),true);
        Check(hero.Value(stat)==100,"Resistance cap");
    }
    foreach(int roll in new[]{0,20})
    {
        var e=new Expedition(0);
        var hero=e.Members[0];
        Check(hero.Value(Stat.Bleed)==10,"Spare charm grants no passive resistance");
        Check(e.Equip(hero,1,e.AvailableGear().Single(g=>g.Name=="红铜扣")) && hero.Value(Stat.Bleed)==25,
            "Equipping the former starter charm adds bleed resistance");
        var f=new Battle(e.Members,1,new FixedRandom(roll));
        Cast(f,"rally",hero); f.EnemyAct();
        Check(f.LastAction!.Impacts[0].Condition=="抵抗流血" && hero.Bleed==0,"Bleeding resisted by equipped charm");
        Cast(f,"scales",f.Party[2]); f.EnemyAct();
        Check(hero.Poison==(roll==0?0:3),"Poison roll");
        Cast(f,"mark",f.Foes[0]); f.EnemyAct();
        var healer=f.Party[3];
        Check(healer.Accuracy==(roll==0?100:85),"Blind affects hit chance");
        Cast(f,"spark",f.Foes[1]);
        Check(healer.Accuracy==100,"Blind expires after attack");
        var bossFight=new Battle(Unit.Party(),3,new FixedRandom(roll));
        Cast(bossFight,"rally",bossFight.Party[0]);bossFight.EnemyAct();
        Check(bossFight.Party[0].Marks==(roll==0?0:1),"Mark resistance");
        Cast(bossFight,"scales",bossFight.Party[3]);
        Cast(bossFight,"snare",bossFight.Foes[0]);
        Check(bossFight.Foes[0].Snare==(roll==0?0:5),"Snare resistance");
    }
}

static void WoundTurns()
{
    var e=new Expedition(0);
    e.Depart(); e.Walk(1);
    Unit u=e.Team[1];
    u.Poison=3; u.Bleed=2;
    e.MoveBy(Corridor.Span); e.MoveBy(-Corridor.Span);
    Check(u.Hp==26 && u.Poison==1 && u.Bleed==0,"Wounds tick in both directions");
    e.MoveBy(-Corridor.Span); Check(u.Poison==1,"No tick at boundary");
    u.Hp=1; e.MoveBy(Corridor.Span);
    Check(u.Poison==0 && u.Hp==1,"Road wounds stop at one HP");
    u.Poison=2; e.MoveBy(-Corridor.Span); e.Interact();
    e.Retreat(); e.CheckIn();
    Check(u.Poison==0 && u.Hp==u.MaxHp,"Inn removes wounds");
}

sealed class FixedRandom(int roll):Random
{
    public override int Next(int maxValue)=>maxValue==100?roll:0;
    public override int Next(int minValue,int maxValue)=>(minValue+maxValue-1)/2;
}

// Use a non-critical, unresisted, middle-of-range roll for exact combo checks.
sealed class MedianRandom(int seed):Random(seed)
{
    public override int Next(int maxValue)=>maxValue/2;
    public override int Next(int minValue,int maxValue)=>(minValue+maxValue-1)/2;
}
