namespace Bellfall;

// Only the logic-test assembly sees these shortcuts. Use the same reward and
// room entry code as real play without depending on a particular dungeon seed.
internal sealed partial class Expedition
{
    internal Gear TestFind() => FindGear();
    internal void TestArrival(int room) => Arrive(room);
}

internal static class PackTests
{
    static void Check(bool ok,string label)
    {
        if(!ok) throw new InvalidOperationException(label);
    }

    static PackCell[] Bag(Expedition e) => Enumerable.Range(0,Expedition.BagCapacity).Select(e.BagAt).ToArray();
    static Gear[] Fill(Expedition e) => Enumerable.Range(0,Expedition.BagCapacity-e.BagUsed)
        .Select(_=>e.TestFind()).ToArray();

    public static void Cells()
    {
        var e=new Expedition(0);
        Check(Expedition.BagCapacity==20 && e.BagUsed==0 && !e.Unequip(e.Roster[0],0,12),"No trip bag in town");
        e.Depart();
        var hero=e.Team[0];
        var sword=hero.Slot(0).Item!;
        var armor=hero.Slot(1).Item!;
        Check(e.BagUsed==2 && e.BagAt(0)==new PackCell(PackKind.Potion) &&
            e.BagAt(1)==new PackCell(PackKind.Camp) && Bag(e).Skip(2).All(c=>c==default),
            "Stacks start in distinct fixed cells, all other cells empty");
        Check(e.Unequip(hero,0,19) && e.Unequip(hero,1,7) && e.BagUsed==4 &&
            e.AvailableGear().SequenceEqual([armor,sword]),"Departure gear ordered by destination cell");
        Check(e.MoveInBag(7,19) && e.MoveInBag(19,14) && e.BagAt(19)==default &&
            e.BagAt(14).Item==armor && e.BagAt(7).Item==sword,"Gear can swap or move without compacting");
        Check(e.MoveInBag(1,7) && e.MoveInBag(0,7) && e.BagAt(0).Kind==PackKind.Camp &&
            e.BagAt(1).Item==sword && e.BagAt(7).Kind==PackKind.Potion &&
            e.Bottles==2 && e.CampKits==1,"Supply stacks swap with gear and each other");
        Check(e.Equip(hero,0,armor) && e.BagAt(14)==default && e.Unequip(hero,0,1) &&
            e.BagAt(1).Item==armor && hero.Slot(0).Item==sword,"Occupied target exchanges by identity");
        var before=Bag(e);
        Check(!e.MoveInBag(1,20) && !e.MoveInBag(-1,0) && !e.MoveInBag(19,1) && !e.MoveInBag(1,1) &&
            !e.Unequip(hero,0,0) && !e.Unequip(hero,0,7) && !e.Unequip(hero,0,20) && !e.Unequip(hero,0,-2) &&
            hero.Slot(0).Item==sword && Bag(e).SequenceEqual(before),"Rejected moves leave slots and stacks intact");
        Check(e.Unequip(hero,0) && e.BagAt(2).Item==sword && e.BagAt(7).Kind==PackKind.Potion &&
            e.Finds==0,"Automatic removal uses the first empty cell and does not create loot");
    }

    public static void Supplies()
    {
        var e=new Expedition(0);
        e.Depart();
        var hero=e.Team[0];
        Check(e.MoveInBag(0,19) && e.MoveInBag(1,18),"Reposition both supplies");
        e.TestArrival(6); e.Choose(1);
        Check(e.CampKits==2 && e.BagUsed==2 && e.BagAt(18).Kind==PackKind.Camp,"Stack an extra camp kit in place");
        hero.Hp=1;
        e.Camp(); e.Drink(hero);
        Check(e.Bottles==1 && e.CampKits==1 && e.BagAt(18).Kind==PackKind.Camp &&
            e.BagAt(19).Kind==PackKind.Potion && e.BagUsed==2,"Partially spent stacks retain their cells");
        e.Camp(); e.Drink(hero);
        Check(e.CampKits==0 && e.Bottles==0 && e.BagUsed==0,"Last uses release both cells");
        e.TestArrival(4); e.Choose(0);
        Check(e.Bottles==1 && e.BagUsed==1 && e.BagAt(0).Kind==PackKind.Potion,"Replenishment reuses first free cell");
        e.TestArrival(5); e.Choose(1);
        Check(e.HasKey && e.Loot==20 && e.BagUsed==1,"Quest key and coins require no cells");
    }

    public static void Slots()
    {
        var e=new Expedition(0);
        var hero=e.Roster[0];
        var armor=e.AvailableGear().Single(g=>g.Name=="铆钉甲");
        Check(e.Equip(hero,1,armor) && hero.Hp==40,"Extra HP at departure");
        var sword=hero.Slot(0).Item!;
        e.Depart();
        Check(e.SwapSlots(hero,1,0) && hero.Slot(0).Item==armor && hero.Slot(1).Item==sword &&
            hero.Hp==40 && hero.MaxHp==40,"Atomic swap cannot clip HP via an intermediate loadout");
        Check(e.Unequip(hero,1,17) && e.SwapSlots(hero,0,1) && hero.Slot(0)==default &&
            hero.Slot(1).Item==armor && hero.Hp==40 && e.BagAt(17).Item==sword,"Move into an empty slot");
        Check(!e.SwapSlots(hero,1,1) && !e.SwapSlots(hero,-1,0) && !e.SwapSlots(hero,0,2) &&
            !e.SwapSlots(Unit.Party()[0],0,1) && hero.Hp==40,"Invalid swaps have no effects");
        Check(e.Unequip(hero,1) && hero.Hp==36 && e.Equip(hero,0,armor) && hero.Hp==36 && hero.MaxHp==40,
            "Actually removing and replacing armor never heals the party");
    }

    public static void Overflow()
    {
        var e=new Expedition(0);
        var hero=e.Roster[0];
        var sword=hero.Slot(0).Item!;
        var armor=hero.Slot(1).Item!;
        var stock=e.AvailableGear().ToArray();
        e.Depart();
        var items=Fill(e);
        Check(items.Length==18 && e.BagUsed==20 && e.StoredFinds==0 && e.AvailableGear().SequenceEqual(items),
            "Every equipment cell holds exactly one find");
        Check(items[0].Name==items[8].Name && items[0]!=items[8] && e.MoveInBag(2,10) &&
            e.BagAt(2).Item==items[8] && e.BagAt(10).Item==items[0],"Identical names retain distinct identities");
        var before=Bag(e);
        var overflow=e.TestFind();
        Check(e.Finds==19 && e.StoredFinds==1 && !e.Equip(hero,0,overflow) && !e.Unequip(hero,0) &&
            hero.Slot(0).Item==sword && Bag(e).SequenceEqual(before),"Full bag preserves contents and defers new loot");
        Check(e.Unequip(hero,0,10) && e.BagAt(10).Item==sword && hero.Slot(0).Item==items[0] &&
            e.Equip(hero,1,items[8]) && e.BagAt(2).Item==armor && e.BagUsed==20,"Swaps work even with no free cell");
        hero.Hp--; e.Camp();
        Check(e.BagUsed==19 && e.StoredFinds==1 && !e.Equip(hero,0,overflow),"Deferred gear stays unavailable until town");
        var followup=e.TestFind();
        Check(e.BagAt(1).Item==followup && e.BagUsed==20,"Next pickup uses the freed supply cell");
        e.Swap(0,3);
        e.Retreat(); e.Retreat();
        Check(e.Scene==Scene.Home && e.Team.Count==0 && e.BagUsed==0 && e.StoredFinds==0 && e.GearBroughtHome==20 &&
            hero.Slot(0).Item==sword && hero.Slot(1).Item==armor,"Return restores by hero identity and clears the entire pack");
        e.CheckIn();
        var expected=stock.Concat(items).Append(overflow).Append(followup).ToHashSet();
        Check(e.AvailableGear().Count()==expected.Count && expected.SetEquals(e.AvailableGear()),
            "Everything, including worn and deferred finds, reaches the locker once");
        e.Depart();
        Check(e.Finds==0 && e.StoredFinds==0 && e.BagUsed==2 && !e.AvailableGear().Any(),
            "Next expedition cannot access old bag items or the locker");
    }

    public static void FullSupplies()
    {
        var e=new Expedition(0);
        e.Depart();
        Fill(e);
        e.TestArrival(4); e.Choose(0);
        e.TestArrival(6); e.Choose(1);
        Check(e.Scene==Scene.Map && e.BagUsed==20 && e.Bottles==3 && e.CampKits==2,
            "A full bag can still receive supplies for existing stacks");

        e=new Expedition(0);
        e.Depart();
        var hero=e.Team[0];
        hero.Hp=1;
        e.Drink(hero); e.Drink(hero); e.Camp();
        Fill(e);
        Check(e.BagUsed==20 && e.CampKits==0 && e.Bottles==0,"Full bag without stacks");
        e.TestArrival(4); e.Choose(0);
        Check(e.Scene==Scene.Event && !e.Visited.Contains(4) && e.Bottles==0,"Cannot claim a new stack without space");
        e.Choose(1);
        Check(e.Scene==Scene.Map && e.Loot==16,"An alternative reward remains available");
        e.TestArrival(19); e.Choose(1);
        Check(e.Scene==Scene.Map && e.Visited.Contains(19) && e.Bottles==0 && e.CampKits==0 && e.BagUsed==20,
            "When both rewards are blocked the party can leave without receiving either");
        e.TestArrival(2);
        Check(e.Scene==Scene.Map && e.Loot==36 && e.Bottles==0 && e.StoredFinds==1 && e.BagUsed==20,
            "Treasure with no free slot banks gear, skips new potion stack, and still pays coins");
    }
}
