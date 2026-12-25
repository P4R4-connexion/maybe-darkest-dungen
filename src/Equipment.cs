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

internal readonly record struct GearSlot(Gear? Original,Gear? Temporary=null)
{
    public Gear? Item => Temporary??Original;
    public static GearType TypeOf(int slot) => slot switch {
        0=>GearType.Weapon,1=>GearType.Armor,2 or 3=>GearType.Charm,_=>throw new ArgumentOutOfRangeException(nameof(slot)) };
    public static string Title(int slot) => slot switch {0=>"武器",1=>"防具",2=>"饰品 一",3=>"饰品 二",_=>""};
}

internal static class GearBook
{
    public static GearSlot[] Starting(string kind)
    {
        var (weapon,icon,armor,charm,resist)=kind switch
        {
            "knight"=>("守门短剑","slash","守门胸甲","红铜扣",Stat.Bleed),
            "dragon"=>("霜晶杖","frost","白鳞袍","龙角坠",Stat.Snare),
            "crossbow"=>("林间弩","bolt","夜行衣","猫眼石",Stat.Blind),
            "priest"=>("朝阳杖","ward","祈愿衣","橙花结",Stat.Poison),
            _=>throw new ArgumentException(kind)
        };
        return [
            new(new Gear(weapon,GearType.Weapon,icon,new Affix(Stat.Crit,2))),
            new(new Gear(armor,GearType.Armor,"guard",new Affix(Stat.Mark,10))),
            new(new Gear(charm,GearType.Charm,"bell",new Affix(resist,15))),
            default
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
        new("引路铃",GearType.Charm,"bell",new(Stat.Blind,35),new(Stat.Accuracy,8),new(Stat.Dodge,-4))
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
    readonly GearSlot[] worn=hero?GearBook.Starting(kind):new GearSlot[4];
    readonly int baseHp=maxHp;
    public GearSlot Slot(int index) => worn[index];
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
    readonly List<Gear> finds=[];
    readonly Dictionary<Unit,GearSlot[]> departure=[];
    public int Finds=>finds.Count;
    public Gear? PrizeGear { get; private set; }
    public bool CanChangeGear=>Scene is Scene.Inn or Scene.Map or Scene.Corridor;
    public IEnumerable<Gear> AvailableGear()
    {
        if(!CanChangeGear) yield break;
        foreach(var item in Scene==Scene.Inn?locker:finds)
            if(!Team.Any(u=>Enumerable.Range(0,4).Any(i=>u.Slot(i).Item==item))) yield return item;
    }

    void PackGear()
    {
        departure.Clear();
        foreach(var u in Team) departure.Add(u,Enumerable.Range(0,4).Select(u.Slot).ToArray());
        finds.Clear();
        PrizeGear=null;
    }

    Gear FindGear()
    {
        var item=GearBook.Find(finds.Count+Trips-1);
        finds.Add(item);
        return item;
    }

    void UnpackGear()
    {
        foreach(var (u,slots) in departure)
            for(int i=0;i<slots.Length;i++) u.SetSlot(i,slots[i],false);
        locker.AddRange(finds);
        finds.Clear();
        departure.Clear();
    }

    bool Editable(Unit u,int index)=>CanChangeGear && Team.Contains(u) && (uint)index<4;
    public bool Equip(Unit u,int index,Gear item)
    {
        if(!Editable(u,index) || GearSlot.TypeOf(index)!=item.Type || !AvailableGear().Contains(item)) return false;
        u.SetSlot(index,Scene==Scene.Inn?new GearSlot(item):u.Slot(index) with {Temporary=item},Scene==Scene.Inn);
        return true;
    }

    public bool Unequip(Unit u,int index)
    {
        if(!Editable(u,index)) return false;
        var slot=u.Slot(index);
        if(slot.Item==null || Scene!=Scene.Inn && slot.Temporary==null) return false;
        u.SetSlot(index,Scene==Scene.Inn?default:slot with {Temporary=null},Scene==Scene.Inn);
        return true;
    }

    public bool Exchange(Unit first,int a,Unit second,int b)
    {
        if(first==second || !Editable(first,a) || !Editable(second,b) ||
           GearSlot.TypeOf(a)!=GearSlot.TypeOf(b)) return false;
        var left=first.Slot(a); var right=second.Slot(b);
        if(left.Item==null || right.Item==null) return false;
        first.SetSlot(a,right,Scene==Scene.Inn);
        second.SetSlot(b,left,Scene==Scene.Inn);
        return true;
    }
}
