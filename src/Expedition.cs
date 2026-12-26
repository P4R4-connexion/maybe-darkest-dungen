namespace Bellfall;

internal enum Scene { Inn, Map, Corridor, Event, Fight, Spoils, Home, Defeat }
internal enum RoomKind { Event, Battle, Treasure, Passage, Landing }

internal record Room(RoomKind Kind, string Title, int X, int Y, int Danger = 0, int Floor = 0)
{
    public bool IsBoss => Kind == RoomKind.Battle && Danger == 3;
    public string Category => Kind switch
    {
        RoomKind.Event => "奇遇",
        RoomKind.Treasure => "宝藏",
        RoomKind.Passage => "通道房",
        RoomKind.Landing => "落脚点",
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
        foreach(var u in Roster)
            for(int slot=0;slot<GearSlot.Count;slot++)
                if(u.Slot(slot).Item is { } piece) locker.Add(piece);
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
        new(RoomKind.Treasure, "封存库",     4,3),

        // B2. Global IDs remain stable across each trip, including stair conversions.
        new(RoomKind.Treasure, "石梯厅",     3,1,Floor:1), // 16
        new(RoomKind.Battle,   "旧闸室",     3,0,2,1),
        new(RoomKind.Landing,  "蓄水池",     2,0,Floor:1),
        new(RoomKind.Event,    "工匠间",     1,0,Floor:1),
        new(RoomKind.Battle,   "锈管长廊",   1,1,1,1),
        new(RoomKind.Treasure, "弃置仓",     0,1,Floor:1),
        new(RoomKind.Treasure, "绞盘间",     0,2,Floor:1), // 22
        new(RoomKind.Treasure, "地下泵房",   1,2,Floor:1),
        new(RoomKind.Battle,   "泄洪口",     2,2,2,1),
        new(RoomKind.Treasure, "风井口",     2,3,Floor:1),
        new(RoomKind.Landing,  "沉沙池",     3,2,Floor:1),
        new(RoomKind.Battle,   "巡检室",     4,1,2,1),
        new(RoomKind.Treasure, "水轮间",     4,3,Floor:1),
        new(RoomKind.Battle,   "溢流口",     0,0,1,1),   // 29

        // B3
        new(RoomKind.Treasure, "井底",       2,3,Floor:2), // 30
        new(RoomKind.Battle,   "石桥",       1,3,2,2),
        new(RoomKind.Treasure, "冷泉",       1,2,Floor:2),
        new(RoomKind.Landing,  "石窟",       0,2,Floor:2),
        new(RoomKind.Treasure, "封存室",     0,0,Floor:2),
        new(RoomKind.Battle,   "残钟",       2,2,2,2),
        new(RoomKind.Battle,   "守门厅",     2,1,2,2),
        new(RoomKind.Event,    "钟室",       3,1,Floor:2),
        new(RoomKind.Treasure, "悬台",       4,1,Floor:2),
        new(RoomKind.Landing,  "灰阶",       3,3,Floor:2),
        new(RoomKind.Battle,   "废墟",       4,3,2,2)
    ];
    public static readonly (int A,int B)[] Links =
    [
        (0,1),(0,2),(0,4),(1,3),(3,5),(3,13),(5,7),(7,9),(8,9),
        (9,12),(12,11),(12,10),(10,15),(15,14),(14,6),(14,4),(6,2),(4,8),
        (16,17),(17,18),(18,19),(19,20),(20,21),(21,22),(22,23),(20,23),
        (23,24),(24,25),(24,26),(26,16),(16,27),(27,28),(28,25),(19,29),(29,21),
        (30,31),(31,32),(32,33),(33,34),(32,35),(35,36),(36,37),(37,38),(30,39),(39,40),(40,38)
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
            new("轻敲银铃",Reward.Heal,9), new("拆下银饰",Reward.Coin,18)),
        [19]=new("熄火的铜炉旁，木箱里放着一卷干毡和封好的药瓶。",
            new("打包干毡",Reward.Kit,1), new("取走药瓶",Reward.Potion,1)),
        [37]=new("沉钟下的泉眼泛着银光，泉底散落着旧钱币。",
            new("掬水疗伤",Reward.Heal,12), new("捞取钱币",Reward.Coin,30))
    };

    public Scene Scene { get; private set; }
    // The town owns the characters. Only the expedition owns their formation.
    public List<Unit> Roster { get; } = Unit.Party();
    public List<Unit> Team { get; private set; } = [];
    public List<Unit> Members => Scene is Scene.Inn or Scene.Home ? Roster : Team;
    public Battle? Fight { get; private set; }
    public int Here { get; private set; }
    public Room Place => RoomAt(Here);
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
        SyncSupplies();
        int gain=Restore(CampHeal);
        Note=$"扎营休整，全队共恢复 {gain} 点生命。";
    }

    public bool Neighbor(int to) => Links.Contains((Here,to)) || Links.Contains((to,Here));
    public bool Known(int i) => surveyed || Rooms[i].IsBoss || Visited.Contains(i) || KnowsStairs(i) || Links.Any(e =>
        (e.A==i && Visited.Contains(e.B)) || (e.B==i && Visited.Contains(e.A)));

    public void Depart()
    {
        if (Scene!=Scene.Inn) return;
        Trips++;
        Team=[..Roster];
        CampKits=1;
        PackGear();
        Visited.Clear();
        traversed.Clear();
        Visited.Add(0);
        BuildDungeon();
        Road=null;
        Here=Loot=Wins=Prize=Position=TravelTurns=LightTurns=GearBroughtHome=0;
        Destination=-1;
        surveyed=false;
        Note="获得一份扎营用品。点击本层地图上的相邻房间或走廊出发。";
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
        if (Scene != Scene.Map || (uint)i >= Team.Count || (uint)j >= Team.Count) return;
        (Team[i],Team[j]) = (Team[j],Team[i]);
    }

    public void Drink(Unit unit)
    {
        if (Scene != Scene.Map || Bottles <= 0 || !Team.Contains(unit) || !unit.Alive || unit.Hp == unit.MaxHp) return;
        Bottles--;
        SyncSupplies();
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

    void EnterDoor()
    {
        bool returning=Position==0;
        Road=null;
        Position=0;
        Scene=Scene.Map;
        if(returning)
        {
            Destination=-1;
            Note=$"折返到{Place.Title}。";
            return;
        }
        traversed.Add(Passage(Here,Destination));
        Arrive(Destination);
    }

    void Arrive(int room)
    {
        Here=room;
        Destination=-1;
        Scene=Scene.Map;
        if (Visited.Contains(Here))
        {
            Note=$"回到{Place.Title}，这里已经探索过了。";
            return;
        }
        switch (Place.Kind)
        {
            case RoomKind.Passage:
                Visited.Add(Here);
                Note="点击石梯可以前往另一层，沿原梯可返回。";
                break;
            case RoomKind.Landing:
                Visited.Add(Here);
                Note="脚下的地面很稳固。这里没有向上的绳梯。";
                break;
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
                string potion="";
                if(CanAddSupply(PackKind.Potion))
                {
                    Bottles++;
                    SyncSupplies();
                    potion="、1 瓶药剂";
                }
                Note=$"找到 20 金币{potion}和「{FindGear().Name}」，{FindNotice}";
                break;
        }
    }

    string FindNotice=>LastFindStored?"背包已满，装备返镇入库":"按 B 查看";

    public bool CanTake(Choice choice)=>choice.Reward switch
    {
        Reward.Potion=>CanAddSupply(PackKind.Potion),
        Reward.Kit=>CanAddSupply(PackKind.Camp),
        _=>true
    };

    public void Choose(int option)
    {
        if (Event is not { } encounter || option is not (0 or 1)) return;
        var choice=option==0 ? encounter.First : encounter.Second;
        if(!CanTake(choice))
        {
            // A full pack can block both rewards in the workshop.
            if(CanTake(encounter.First) || CanTake(encounter.Second)) return;
            Note="背包已满，留下补给。";
            Visited.Add(Here);
            Scene=Scene.Map;
            return;
        }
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
                Bottles=Math.Min(PackSize,Bottles+amount);
                SyncSupplies();
                Note=$"获得 {amount} 瓶药剂。";
                break;
            case Reward.Survey:
                surveyed=true;
                Note="地牢图揭示了所有房间。";
                break;
            case Reward.Kit:
                CampKits+=amount;
                SyncSupplies();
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
        Fight = null;
        Scene = Scene.Map;
        Note = $"战斗胜利，收获 {Prize} 金币和「{PrizeGear!.Name}」，{FindNotice}";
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
        Team=[];
        CampKits=0;
        Purse += Loot;
        Scene = Scene.Home;
        Fight = null;
    }

    public void CheckIn()
    {
        if (Scene != Scene.Home) return;
        // Death of a companion only lasts until the inn.
        foreach (var u in Roster) { u.Hp = u.MaxHp; u.ClearEffects(); u.Bleed=u.Poison=0; }
        Loot = 0;
        Scene = Scene.Inn;
    }
}
