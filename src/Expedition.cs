namespace Bellfall;

internal enum Scene { Inn, Map, Corridor, Event, Fight, Spoils, Home, Defeat }
internal enum RoomKind { Event, Battle, Treasure }

internal record Room(RoomKind Kind, string Title, int X, int Y, int Danger = 0)
{
    public bool IsBoss => Kind == RoomKind.Battle && Danger == 3;
    public string Category => Kind switch
    {
        RoomKind.Event => "奇遇",
        RoomKind.Treasure => "宝藏",
        _ => IsBoss ? "战斗 · 首领" : "战斗"
    };
}

internal enum Reward { Heal, Coin, Potion, Survey, Kit }
internal record Choice(string Label, Reward Reward, int Amount);
internal record Encounter(string Story, Choice First, Choice Second);

internal sealed partial class Expedition
{
    private readonly int battleSeed;
    public Expedition(int? seed=null)
    {
        battleSeed=seed??Random.Shared.Next();
        var cast=Unit.Party();
        Team=[cast[0]];
        Companions=cast[1..].AsReadOnly();
        RegisterGear(Team[0]);
    }

    void RegisterGear(Unit member)
    {
        for(int slot=0;slot<4;slot++)
            if(member.Slot(slot).Item is { } piece) locker.Add(piece);
    }

    public const int HirePrice=10;
    public IReadOnlyList<Unit> Companions { get; }
    public bool Hire(Unit member)
    {
        if(Scene!=Scene.Inn || Purse<HirePrice || !Companions.Contains(member) || Team.Contains(member))
            return false;
        Purse-=HirePrice;
        Team.Add(member);
        RegisterGear(member);
        return true;
    }
    // Grid coordinates are independent of the minimap and expanded view sizes.
    public static readonly Room[] Rooms =
    [
        new(RoomKind.Event,    "树根门厅",   1,2),
        new(RoomKind.Battle,   "蘑菇石阶",   1,1,1),
        new(RoomKind.Treasure, "旧货仓",     0,2),
        new(RoomKind.Event,    "月见泉",     1,0),
        new(RoomKind.Event,    "翻倒的矿车", 2,2),
        new(RoomKind.Event,    "守钟人小屋", 2,0),
        new(RoomKind.Event,    "废弃工坊",   0,3),
        new(RoomKind.Battle,   "风鸣栈桥",   2,1,2),
        new(RoomKind.Battle,   "深苔拱廊",   3,2,2),
        new(RoomKind.Treasure, "藏书室",     3,1),
        new(RoomKind.Battle,   "裂石长厅",   4,2,2),
        new(RoomKind.Battle,   "沉钟祭坛",   4,0,3),
        new(RoomKind.Event,    "回声礼堂",   4,1),
        new(RoomKind.Treasure, "旧水闸",     0,0),
        new(RoomKind.Battle,   "运矿站",     2,3,1),
        new(RoomKind.Treasure, "封存库",     4,3)
    ];
    public static readonly (int A,int B)[] Links =
    [
        (0,1),(0,2),(0,4),(1,3),(3,5),(3,13),(5,7),(7,9),(8,9),
        (9,12),(12,11),(12,10),(10,15),(15,14),(14,6),(14,4),(6,2),(4,8)
    ];
    private const int KeyRoom=5;
    private static readonly Dictionary<int,Encounter> Encounters = new()
    {
        [3]=new("一捧银色泉水，够大家分着喝，也能装进药瓶。",
            new("分饮泉水",Reward.Heal,9), new("装瓶带走",Reward.Potion,1)),
        [4]=new("矿车卡在轨道上。你只能从一侧伸手进去。",
            new("取出药箱",Reward.Potion,1), new("掏出钱袋",Reward.Coin,16)),
        [KeyRoom]=new("你摘下铜钥匙。木架开始坍塌，还能抢救一件东西。",
            new("取走地牢图",Reward.Survey,1), new("拿走旧钱匣",Reward.Coin,20)),
        [6]=new("破帆布裹着几根干柴，旁边压着一套铜模。",
            new("回收铜模",Reward.Coin,15), new("捆好干柴",Reward.Kit,1)),
        [12]=new("祭坛上的银铃仍有余音。敲响它，或是拆下银饰？",
            new("轻敲银铃",Reward.Heal,9), new("拆下银饰",Reward.Coin,18))
    };

    public Scene Scene { get; private set; }
    public List<Unit> Team { get; }
    public Battle? Fight { get; private set; }
    public int Here { get; private set; }
    public Room Place => Rooms[Here];
    public HashSet<int> Visited { get; } = [];
    readonly HashSet<(int,int)> traversed = [];
    static (int,int) Passage(int a, int b) => a < b ? (a,b) : (b,a);
    public bool Traversed(int a,int b) => traversed.Contains(Passage(a,b));
    public bool HasKey => Visited.Contains(KeyRoom);
    public bool HasClapper => Visited.Any(i=>Rooms[i].IsBoss);
    public int Purse { get; private set; } = 45;
    public int Loot { get; private set; }
    public int Bottles { get; private set; } = 2;
    public int Trips { get; private set; }
    public int Victories { get; private set; }
    public int GearBroughtHome { get; private set; }
    public int Wins { get; private set; }
    public int Prize { get; private set; }
    public string Note { get; private set; } = "";
    public string Outcome { get; private set; } = "";
    public const int Price = 12, PackSize = 5, Cure = 12;

    public int CampKits { get; private set; }
    public const int CampHeal=10;
    public int Destination { get; private set; } = -1;
    readonly Dictionary<(int,int),Corridor> paths=[];
    public Corridor? Road { get; private set; }
    public int Step { get; private set; }
    public int Steps => Road?.Length ?? 0;
    public int TravelTurns { get; private set; }
    public int LightTurns { get; private set; }
    public Cell CellAt(int index) => Road!.At(index,Here>Destination);
    public bool CanMove(int direction) => Scene==Scene.Corridor && direction is -1 or 1
        && Step+direction>=0 && Step+direction<=Steps;
    public Encounter? Event => Scene==Scene.Event ? Encounters[Here] : null;
    bool surveyed;
    public string CampBlock =>
        Scene!=Scene.Map ? "在房间内完成战斗或奇遇后即可扎营" :
        CampKits<=0 ? "扎营用品已用完" :
        !Team.Any(u=>u.Alive && u.Hp<u.MaxHp) ? "存活队员生命已满" : "";
    public bool CanCamp => CampBlock.Length==0;

    public void Camp()
    {
        if (!CanCamp) return;
        CampKits--;
        int gain=Restore(CampHeal);
        Note=$"扎营休整，全队共恢复 {gain} 点生命。";
    }

    public bool Neighbor(int to) => Links.Contains((Here,to)) || Links.Contains((to,Here));
    public bool Known(int i) => surveyed || Rooms[i].IsBoss || Visited.Contains(i) || Links.Any(e =>
        (e.A==i && Visited.Contains(e.B)) || (e.B==i && Visited.Contains(e.A)));
    public static int Distance(int a,int b) =>
        12*(Math.Abs(Rooms[a].X-Rooms[b].X)+Math.Abs(Rooms[a].Y-Rooms[b].Y));

    public void Depart()
    {
        if (Scene!=Scene.Inn) return;
        Trips++;
        PackGear();
        Visited.Clear();
        traversed.Clear();
        Visited.Add(0);
        paths.Clear();
        Road=null;
        Here=Loot=Wins=Prize=Step=TravelTurns=LightTurns=GearBroughtHome=0;
        Destination=-1;
        surveyed=false;
        // The entrance event automatically hands out this trip's supplies.
        CampKits=1;
        Note="门厅里留着一份扎营用品，已放入背包。";
        Scene=Scene.Map;
    }

    public void Buy()
    {
        if (Scene != Scene.Inn || Bottles >= PackSize || Purse < Price) return;
        Purse -= Price;
        Bottles++;
    }

    public void Swap(int i, int j)
    {
        if (Scene != Scene.Inn || (uint)i >= Team.Count || (uint)j >= Team.Count) return;
        (Team[i],Team[j]) = (Team[j],Team[i]);
    }

    public void Drink(Unit unit)
    {
        if (Scene != Scene.Map || Bottles <= 0 || !Team.Contains(unit) || !unit.Alive || unit.Hp == unit.MaxHp) return;
        Bottles--;
        int gain = Math.Min(Cure, unit.MaxHp - unit.Hp);
        unit.Hp += gain;
        Note = $"{unit.Name} 喝下药剂，恢复 {gain} 点生命。";
    }

    private int Restore(int amount)
    {
        int gain=0;
        foreach (var u in Team.Where(u=>u.Alive))
        {
            int heal=Math.Min(u.MaxHp-u.Hp,amount);
            u.Hp+=heal;
            gain+=heal;
        }
        return gain;
    }

    public void Walk(int next)
    {
        if (Scene!=Scene.Map || !Neighbor(next)) return;
        if (Rooms[next].IsBoss && !HasKey)
        {
            Note="祭坛上了锁，请先去西北的守钟人小屋。";
            return;
        }
        Destination=next;
        var key=Passage(Here,next);
        if(!paths.TryGetValue(key,out var road)) paths[key]=road=new Corridor(Distance(Here,next));
        Road=road;
        Step=0;
        Scout();
        Note="每走一格经过一回合";
        Scene=Scene.Corridor;
    }

    void Scout()
    {
        for(int i=Math.Max(0,Step-3);i<=Math.Min(Steps,Step+3);i++) CellAt(i).Seen=true;
    }

    // One committed tile, in either direction, is exactly one turn. Neither
    // interpolation frames nor inspecting/using an object advance status timers.
    public void Advance(int direction=1)
    {
        if(!CanMove(direction)) return;
        Step+=direction;
        TravelTurns++;
        Scout();
        int loss=Team.Sum(u=>u.TickWounds());
        Note=loss>0?$"流血与中毒共损失 {loss} 点生命  ":"";
        if(LightTurns>0)
        {
            LightTurns--;
            int healed=Restore(1);
            Note+=$"灯火回暖，全队共恢复 {healed} 点生命";
        }
    }

    public void Interact()
    {
        if(Scene!=Scene.Corridor) return;
        var cell=CellAt(Step);
        if(!cell.Available) return;
        switch(cell.Feature)
        {
            case Feature.Lantern:
                LightTurns=4;
                Note="点亮提灯，接下来 4 格每位存活队员每格恢复 1 点生命";
                break;
            case Feature.Satchel:
                Loot+=3;
                Note=$"行囊中找到 3 金币和「{FindGear().Name}」，按 I 查看";
                break;
            case Feature.Door:
                EnterDoor();
                return;
            default: return;
        }
        cell.Used=true;
    }

    void EnterDoor()
    {
        Road=null;
        Scene=Scene.Map;
        if(Step==0)
        {
            Destination=-1;
            Note=$"折返到{Place.Title}。";
            return;
        }
        traversed.Add(Passage(Here,Destination));
        Here=Destination;
        Step=0;
        Destination=-1;
        if (Visited.Contains(Here))
        {
            Note=$"回到{Place.Title}，这里已经探索过了。";
            return;
        }
        switch (Place.Kind)
        {
            case RoomKind.Battle:
                Fight=new(Team,Place.Danger,unchecked(battleSeed+Trips*101+Here));
                Scene=Scene.Fight;
                break;
            case RoomKind.Event:
                Scene=Scene.Event;
                break;
            case RoomKind.Treasure:
                Visited.Add(Here);
                Loot+=20;
                string potion=Bottles<PackSize?"、1 瓶药剂":"";
                if (Bottles<PackSize) Bottles++;
                Note=$"找到 20 金币{potion}和「{FindGear().Name}」，按 I 查看";
                break;
        }
    }

    public void Choose(int option)
    {
        if (Event is not { } encounter || option is not (0 or 1)) return;
        var choice=option==0 ? encounter.First : encounter.Second;
        int amount=choice.Amount;
        switch(choice.Reward)
        {
            case Reward.Heal:
                Note=$"队伍共恢复 {Restore(amount)} 点生命。";
                break;
            case Reward.Coin:
                Loot+=amount;
                Note=$"得到 {amount} 枚金币。";
                break;
            case Reward.Potion:
                if (Bottles>=PackSize) return;
                Bottles=Math.Min(PackSize,Bottles+amount);
                Note=$"获得 {amount} 瓶药剂。";
                break;
            case Reward.Survey:
                surveyed=true;
                Note="地牢图揭示了所有房间。";
                break;
            case Reward.Kit:
                CampKits+=amount;
                Note=$"获得 {amount} 份扎营用品。";
                break;
        }
        if (Here==KeyRoom) Note="取得铜钥匙。"+Note;
        Visited.Add(Here);
        Scene=Scene.Map;
    }

    public void Resolve()
    {
        if (Scene != Scene.Fight || Fight == null) return;
        if (Fight.Lost)
        {
            Scene = Scene.Defeat;
            Loot = 0;
            return;
        }
        if (!Fight.Won) return;
        Wins++;
        Prize = Place.Danger switch { 1 => 14, 2 => 22, _ => 60 };
        PrizeGear=FindGear();
        Loot += Prize;
        Visited.Add(Here);
        Scene = Scene.Spoils;
    }

    public void Continue(bool stay=false)
    {
        if (Scene != Scene.Spoils) return;
        if (Place.IsBoss)
        {
            Victories++;
            if(!stay) { Finish("找回了失落的钟舌"); return; }
        }
        Note = $"战斗胜利，收获 {Prize} 金币和「{PrizeGear!.Name}」，按 I 查看";
        Fight = null;
        Scene = Scene.Map;
    }

    public void Retreat()
    {
        if (Scene == Scene.Map) Finish(HasClapper ? "找回了失落的钟舌" : "带着战利品返回酒馆");
        else if (Scene == Scene.Fight && Fight is { Won:false, Lost:false })
        {
            Loot /= 2;
            Finish("撤离战斗，保住一半战利品");
        }
    }

    private void Finish(string text)
    {
        Outcome = text;
        GearBroughtHome=Finds;
        UnpackGear();
        Purse += Loot;
        Scene = Scene.Home;
        Fight = null;
    }

    public void CheckIn()
    {
        if (Scene != Scene.Home) return;
        // Death of a companion only lasts until the inn.
        foreach (var u in Team) { u.Hp = u.MaxHp; u.ClearEffects(); u.Bleed=u.Poison=0; }
        Loot = 0;
        Scene = Scene.Inn;
    }
}
