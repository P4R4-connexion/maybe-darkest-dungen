namespace Bellfall;

internal enum Stat { Hp, Defense, Damage, Crit, Accuracy, Dodge, Bleed, Poison, Blind, Mark, Snare }
internal enum GearType { Weapon, Armor, Charm }
internal readonly record struct Affix(Stat Stat,int Value)
{
    public static string Name(Stat stat) => stat switch
    {
        Stat.Hp=>"生命上限", Stat.Defense=>"防御", Stat.Damage=>"伤害", Stat.Crit=>"暴击",
        Stat.Accuracy=>"精准", Stat.Dodge=>"闪避", Stat.Bleed=>"流血", Stat.Poison=>"中毒",
        Stat.Blind=>"致盲", Stat.Mark=>"猎印", Stat.Snare=>"绊索", _=>throw new ArgumentOutOfRangeException()
    };
    public static string Suffix(Stat stat) => stat is Stat.Hp or Stat.Defense or Stat.Damage ? "" : "%";
    public override string ToString() =>
        $"{Name(Stat)}{(Stat>=Stat.Bleed?"抗性":"")} {Value:+0;-0;0}{Suffix(Stat)}";
}

// Items have identity. Two identical finds are still two independent pieces of gear.
internal sealed class Gear(string name,GearType type,string icon,params Affix[] affixes)
{
    public string Name { get; }=name;
    public GearType Type { get; }=type;
    public string Icon { get; }=icon;
    public IReadOnlyList<Affix> Affixes { get; }=affixes;
    public int Bonus(Stat stat)
    {
        int sum=0;
        foreach(var a in Affixes) if(a.Stat==stat) sum+=a.Value;
        return sum;
    }
}

internal enum PackKind { Empty, Potion, Camp, Equipment }
internal readonly record struct PackCell(PackKind Kind,Gear? Item=null);

internal readonly record struct GearSlot(Gear? Item)
{
    public const int Count=2;
    public static string Title(int slot) => slot switch {0=>"装备一",1=>"装备二",_=>""};
}

internal static class GearBook
{
    public static GearSlot[] Starting(string kind)
    {
        var (weapon,icon,armor)=kind switch
        {
            "knight"=>("守门短剑","slash","守门胸甲"),
            "dragon"=>("霜晶杖","frost","白鳞袍"),
            "crossbow"=>("林间弩","bolt","夜行衣"),
            "priest"=>("朝阳杖","ward","祈愿衣"),
            _=>throw new ArgumentException(kind)
        };
        return [
            new(new Gear(weapon,GearType.Weapon,icon,new Affix(Stat.Crit,2))),
            new(new Gear(armor,GearType.Armor,"guard",new Affix(Stat.Mark,10)))
        ];
    }

    public static List<Gear> Stock() =>
    [
        new("破阵重刃",GearType.Weapon,"slash",new(Stat.Damage,3),new(Stat.Accuracy,-12)),
        new("细羽弩",GearType.Weapon,"bolt",new(Stat.Accuracy,12),new(Stat.Crit,6),new(Stat.Damage,-1)),
        new("铆钉甲",GearType.Armor,"guard",new(Stat.Defense,2),new(Stat.Hp,4),new(Stat.Dodge,-12)),
        new("雾纱斗篷",GearType.Armor,"scales",new(Stat.Dodge,10),new(Stat.Hp,-3)),
        new("猎手指环",GearType.Charm,"ring",new(Stat.Crit,10),new(Stat.Accuracy,-5)),
        new("琥珀吊坠",GearType.Charm,"pendant",new(Stat.Hp,5),new(Stat.Poison,25)),
        new("银线结",GearType.Charm,"knot",new(Stat.Bleed,25),new(Stat.Snare,20),new(Stat.Mark,15)),
        new("引路铃",GearType.Charm,"bell",new(Stat.Blind,35),new(Stat.Accuracy,8),new(Stat.Dodge,-4)),
        new("红铜扣",GearType.Charm,"bell",new Affix(Stat.Bleed,15)),
        new("龙角坠",GearType.Charm,"bell",new Affix(Stat.Snare,15)),
        new("猫眼石",GearType.Charm,"bell",new Affix(Stat.Blind,15)),
        new("橙花结",GearType.Charm,"bell",new Affix(Stat.Poison,15))
    ];

    public static Gear Find(int index) => (index%8) switch
    {
        0=>new("余烬之戒",GearType.Charm,"ring",new(Stat.Damage,2),new(Stat.Hp,-3)),
        1=>new("月蚀之弓",GearType.Weapon,"bolt",new(Stat.Damage,2),new(Stat.Crit,7),new(Stat.Accuracy,-6)),
        2=>new("苔纹披风",GearType.Armor,"scales",new(Stat.Dodge,12),new(Stat.Poison,25),new(Stat.Crit,-3)),
        3=>new("避祸铃",GearType.Charm,"bell",new(Stat.Mark,30),new(Stat.Snare,30),new(Stat.Blind,20)),
        4=>new("银针剑",GearType.Weapon,"slash",new(Stat.Accuracy,16),new(Stat.Damage,1)),
        5=>new("封蜡坠",GearType.Charm,"pendant",new(Stat.Defense,1),new(Stat.Bleed,20),new(Stat.Dodge,-6)),
        6=>new("钟卫重铠",GearType.Armor,"guard",new(Stat.Defense,2),new(Stat.Hp,7),new(Stat.Accuracy,-10)),
        _=>new("夜露绳结",GearType.Charm,"knot",new(Stat.Dodge,6),new(Stat.Poison,30),new(Stat.Hp,-2))
    };
}

internal sealed partial class Unit
{
    readonly GearSlot[] worn=hero?GearBook.Starting(kind):new GearSlot[GearSlot.Count];
    readonly int baseHp=maxHp;
    public GearSlot Slot(int index) => worn[index];
    // A reorder cannot change the total bonuses. Avoid clamping HP against
    // a transient state where one piece appears to be equipped twice.
    internal void SwapSlots(int a,int b) => (worn[a],worn[b])=(worn[b],worn[a]);
    internal void SetSlot(int index,GearSlot slot,bool inInn)
    {
        worn[index]=slot;
        // Field equipment never grants free healing, including when max HP is cycled.
        Hp=inInn ? MaxHp : Math.Min(Hp,MaxHp);
    }

    int BaseStat(Stat stat) => stat switch
    {
        Stat.Hp=>baseHp, Stat.Defense=>Kind=="knight"?1:0,
        Stat.Damage=>0, Stat.Crit=>!Hero?3:Kind switch {"crossbow"=>9,"dragon"=>6,"knight"=>4,_=>3},
        Stat.Accuracy=>baseAccuracy-Blind, Stat.Dodge=>baseDodge,
        _ when !Hero=>Kind=="boss"?15:0,
        _=>10
    };
    public int Value(Stat stat,int replace=-1,Gear? candidate=null)
    {
        int value=BaseStat(stat);
        for(int i=0;i<worn.Length;i++)
            value+=(i==replace?candidate:worn[i].Item)?.Bonus(stat)??0;
        return stat switch {
            Stat.Hp=>Math.Max(1,value),
            Stat.Damage=>value,
            Stat.Defense or Stat.Accuracy or Stat.Dodge=>Math.Max(0,value),
            _=>Math.Clamp(value,0,100)
        };
    }

    public int Defense=>Value(Stat.Defense);
    public int Crit=>Value(Stat.Crit);
    public (int Low,int High) DamageRange(int damage,int replace=-1,Gear? candidate=null)
    {
        int center=damage+Value(Stat.Damage,replace,candidate);
        return (Math.Max(1,center-1),Math.Max(1,center+1));
    }
    public string DamageText(int damage,int replace=-1,Gear? candidate=null)
    {
        var (low,high)=DamageRange(damage,replace,candidate);
        return $"{low}–{high}";
    }
}

internal sealed partial class Expedition
{
    readonly List<Gear> locker=GearBook.Stock();
    // The ledger tracks ownership at check-in. Only the bag and worn slots
    // determine which items the party can access during an expedition.
    readonly List<Gear> finds=[];
    readonly Dictionary<Unit,GearSlot[]> departure=[];
    public const int BagCapacity=20;
    readonly PackCell[] bag=new PackCell[BagCapacity];
    public PackCell BagAt(int i)=>(uint)i<BagCapacity ? bag[i] : default;
    public int BagUsed=>bag.Count(c=>c.Kind!=PackKind.Empty);
    int FreeCell()=>Array.IndexOf(bag,default(PackCell));
    public int Finds=>finds.Count;
    public int StoredFinds { get; private set; }
    public bool LastFindStored { get; private set; }
    public Gear? PrizeGear { get; private set; }
    public bool CanChangeGear=>Scene is Scene.Inn or Scene.Map or Scene.Corridor;

    public bool MoveInBag(int from,int to)
    {
        if(Scene is not (Scene.Map or Scene.Corridor) || (uint)from>=BagCapacity || (uint)to>=BagCapacity ||
           from==to || bag[from].Kind==PackKind.Empty) return false;
        (bag[from],bag[to])=(bag[to],bag[from]);
        return true;
    }

    public bool CanAddSupply(PackKind kind)
    {
        if(kind is not (PackKind.Potion or PackKind.Camp) || kind==PackKind.Potion && Bottles>=PackSize)
            return false;
        return Array.IndexOf(bag,new PackCell(kind))>=0 || FreeCell()>=0;
    }

    // Quantities belong to the expedition. Moving a stack changes only
    // its cell, which remains stable until the last unit is consumed.
    public void SyncSupplies()
    {
        if(departure.Count==0) return;
        for(int i=0;i<bag.Length;i++)
            if((bag[i].Kind==PackKind.Potion && Bottles==0) || (bag[i].Kind==PackKind.Camp && CampKits==0))
                bag[i]=default;
        if(Bottles>0) PlaceStack(PackKind.Potion);
        if(CampKits>0) PlaceStack(PackKind.Camp);

        void PlaceStack(PackKind kind)
        {
            var stack=new PackCell(kind);
            if(Array.IndexOf(bag,stack)>=0) return;
            int i=FreeCell();
            if(i<0) throw new InvalidOperationException("补给需要一个空背包格");
            bag[i]=stack;
        }
    }

    public IEnumerable<Gear> AvailableGear()
    {
        if(!CanChangeGear) yield break;
        if(Scene!=Scene.Inn)
        {
            foreach(var cell in bag)
                if(cell.Item is { } piece) yield return piece;
            yield break;
        }
        var equipped=new HashSet<Gear>();
        foreach(var u in Members)
            for(int i=0;i<GearSlot.Count;i++)
                if(u.Slot(i).Item is { } item) equipped.Add(item);
        foreach(var item in locker)
            if(!equipped.Contains(item)) yield return item;
    }

    void PackGear()
    {
        departure.Clear();
        foreach(var u in Team) departure.Add(u,Enumerable.Range(0,GearSlot.Count).Select(u.Slot).ToArray());
        finds.Clear();
        PrizeGear=null;
        StoredFinds=0;
        LastFindStored=false;
        Array.Clear(bag);
        SyncSupplies();
    }

    Gear FindGear()
    {
        var item=GearBook.Find(finds.Count+Trips-1);
        finds.Add(item);
        int cell=FreeCell();
        LastFindStored=cell<0;
        if(cell>=0) bag[cell]=new(PackKind.Equipment,item);
        else StoredFinds++;
        return item;
    }

    void UnpackGear()
    {
        foreach(var (u,slots) in departure)
            for(int i=0;i<slots.Length;i++) u.SetSlot(i,slots[i],false);
        locker.AddRange(finds);
        finds.Clear();
        departure.Clear();
        Array.Clear(bag);
        StoredFinds=0;
        LastFindStored=false;
    }

    bool Editable(Unit u,int index)=>CanChangeGear && Members.Contains(u) && (uint)index<GearSlot.Count;
    public bool Equip(Unit u,int index,Gear item)
    {
        if(!Editable(u,index)) return false;
        if(Scene!=Scene.Inn)
            return SwapWithBag(u,index,Array.IndexOf(bag,new PackCell(PackKind.Equipment,item)));
        if(!AvailableGear().Contains(item)) return false;
        u.SetSlot(index,new GearSlot(item),true);
        return true;
    }

    public bool Unequip(Unit u,int slot,int cell=-1)
    {
        if(!Editable(u,slot) || u.Slot(slot).Item==null) return false;
        if(Scene!=Scene.Inn) return SwapWithBag(u,slot,cell==-1 ? FreeCell() : cell);
        if(cell!=-1) return false;
        u.SetSlot(slot,default,true);
        return true;
    }

    bool SwapWithBag(Unit u,int slot,int cell)
    {
        if((uint)cell>=BagCapacity || bag[cell].Kind is not (PackKind.Empty or PackKind.Equipment)) return false;
        var old=u.Slot(slot).Item;
        u.SetSlot(slot,new GearSlot(bag[cell].Item),false);
        bag[cell]=old==null ? default : new PackCell(PackKind.Equipment,old);
        return true;
    }

    public bool SwapSlots(Unit u,int from,int to)
    {
        if(from==to || !Editable(u,from) || !Editable(u,to) ||
           (u.Slot(from).Item==null && u.Slot(to).Item==null)) return false;
        u.SwapSlots(from,to);
        return true;
    }

    public bool Exchange(Unit first,int a,Unit second,int b)
    {
        if(first==second || !Editable(first,a) || !Editable(second,b)) return false;
        var left=first.Slot(a); var right=second.Slot(b);
        if(left.Item==null || right.Item==null) return false;
        first.SetSlot(a,right,Scene==Scene.Inn);
        second.SetSlot(b,left,Scene==Scene.Inn);
        return true;
    }
}
