namespace Bellfall;

// 每行定义一项技能。From 是出手位，To 是目标位，两侧均从前往后编号 1–4。
// Area 覆盖 To 内的全部目标，攻击逐个判定。攻击技能的 Shield 给自身，辅助技能的 Shield 给受益者。
// MarkHits 表示标记生效次数，MarkBonus 是每次追加伤害，VsMark 是该技能对标记目标的额外伤害。
internal static class SkillBook
{
    private static readonly int[] All = [1, 2, 3, 4];
    private static readonly Skill Move = new("move", "换位", All, All, Aim.Adjacent);
    private static readonly Skill Wait = new("wait", "防守", All, All, Aim.Self, Shield: 6);

    private static readonly Dictionary<string, Skill[]> Actions = new()
    {
        ["knight"] =
        [
            new("slash", "破风斩", [1, 2], [1, 2], Damage: 8, Flavor: "挥剑斩击"),
            new("bash", "盾击", [1], [1], Damage: 5, Shield: 5),
            new("guard", "守护", All, All, Aim.Ally, Shield: 10),
            new("rally", "扬旗", All, All, Aim.Ally, Area: true, Power: 3),
            Move, Wait
        ],
        ["dragon"] =
        [
            new("frost", "冰锥", [2, 3, 4], All, Damage: 7, VsMark: 3),
            new("breath", "龙息", [1, 2], [1, 2], Area: true, Damage: 5),
            new("scales", "鳞盾", All, All, Aim.Pair, Shield: 6),
            new("comet", "星陨", [2, 3, 4], [3, 4], Damage: 10),
            Move, Wait
        ],
        ["crossbow"] =
        [
            new("bolt", "穿叶箭", [2, 3, 4], All, Damage: 7, Flavor: "瞄准射击"),
            new("rain", "箭雨", [2, 3, 4], All, Area: true, Damage: 4),
            new("mark", "猎印", All, All, Damage: 3, MarkHits: 2, MarkBonus: 4),
            new("snare", "绊索", [1, 2, 3], [1, 2], Damage: 4, Snare: 5),
            Move, Wait
        ],
        ["priest"] =
        [
            new("spark", "萤火", All, All, Damage: 6, Flavor: "掷出一团萤火"),
            new("mend", "缝合", [2, 3, 4], All, Aim.Ally, Heal: 9),
            new("wave", "春潮", [3, 4], All, Aim.Ally, Area: true, Heal: 4),
            new("ward", "祝祷", All, All, Aim.Ally, Shield: 5, Power: 4),
            Move, Wait
        ]
    };

    public static IReadOnlyList<Skill> For(string kind) => Actions[kind];
    public static IReadOnlyList<Skill> Active(string kind) => Actions[kind][..^2];
}

internal enum Aim { Enemy, Ally, Self, Pair, Adjacent }

internal sealed record Skill(string Id, string Name, int[] From, int[] To,
    Aim Target = Aim.Enemy, bool Area = false, int Damage = 0, int Heal = 0,
    int Shield = 0, int Power = 0, int MarkHits = 0, int MarkBonus = 0,
    int VsMark = 0, int Snare = 0, string Flavor = "")
{
    public bool Friendly => Target != Aim.Enemy;
    public string Description
    {
        get
        {
            if (Target == Aim.Adjacent) return "与相邻队友交换站位，消耗本次行动";
            var parts = new List<string>(3);
            if (Flavor.Length > 0) parts.Add(Flavor);
            if (!Friendly)
            {
                string range = To switch
                {
                    [1, 2, 3, 4] => "全体敌人",
                    [1, 2] => "敌方前两位",
                    [3, 4] => "后排敌人",
                    _ => $"敌方第 {string.Join("、", To)} 位"
                };
                string prefix = Area ? $"对{range}各" : To is [3, 4] ? $"对一名{range}" : "";
                parts.Add($"{prefix}造成 {Damage} 点伤害");
                if (Shield > 0) parts.Add($"自身获得 {Shield} 点护盾");
                if (MarkHits > 0) parts.Add($"命中后，目标下 {MarkHits} 次受击各 +{MarkBonus}");
                if (VsMark > 0) parts.Add($"命中标记再额外 +{VsMark}");
                if (Snare > 0) parts.Add($"命中后，目标下次攻击伤害 −{Snare}");
            }
            else
            {
                string subject = Target switch
                {
                    Aim.Self => "自身", Aim.Pair => "自己与另一名队员各",
                    _ when Area => To is [1, 2, 3, 4] ? "全队各" : $"第 {string.Join("、", To)} 位队员各",
                    _ => "一名队员"
                };
                if (Heal > 0) parts.Add($"{subject}恢复 {Heal} 点生命");
                if (Shield > 0) parts.Add($"{subject}获得 {Shield} 点护盾");
                if (Power > 0) parts.Add($"{(parts.Count == 0 ? subject : "")}下次攻击伤害 +{Power}，不叠加");
            }
            return string.Join("，", parts);
        }
    }
}
