namespace Bellfall;

internal sealed partial class Unit(string kind, string name, string role, int maxHp, bool hero = false)
{
    public string Kind { get; } = kind;
    public string Name { get; } = name;
    public string Role { get; } = role;
    public int MaxHp => Value(Stat.Hp);
    public int Hp { get; set; } = maxHp;
    int baseAccuracy=100,baseDodge=30;
    public int Accuracy { get=>Value(Stat.Accuracy); set=>baseAccuracy=value; }
    public int Dodge { get=>Value(Stat.Dodge); set=>baseDodge=value; }
    public bool Hero { get; } = hero;
    public bool Alive => Hp > 0;

    // Combat-only effects. Shields absorb points, marks count hits, other effects last one attack.
    internal int Shield, Power, Marks, MarkBonus, Snare, Blind;
    internal void ClearEffects() => Shield = Power = Marks = MarkBonus = Snare = Blind = 0;
    // Wounds persist into exploration. Only movement advances their timers.
    internal int Bleed, Poison;
    public int TickWounds()
    {
        if(!Alive) return 0;
        int loss=0;
        if(Bleed>0) { Bleed--; loss++; }
        if(Poison>0) { Poison--; loss++; }
        loss=Math.Min(loss,Hp-1);
        Hp-=loss;
        return loss;
    }
    public string Status
    {
        get
        {
            if (!Alive) return "阵亡";
            var labels = new List<string>(2);
            if (Shield > 0) labels.Add($"盾{Shield}");
            if (Power > 0) labels.Add($"力+{Power}");
            if (Marks > 0) labels.Add($"印×{Marks}");
            if (Snare > 0) labels.Add($"缚−{Snare}");
            if (Blind > 0) labels.Add($"盲−{Blind}");
            if (Bleed > 0) labels.Add($"血{Bleed}");
            if (Poison > 0) labels.Add($"毒{Poison}");
            return string.Join(" ", labels);
        }
    }

    public static List<Unit> Party() =>
    [
        new("knight", "玩家", "剑盾士", 36, true),
        new("dragon", "GPT", "白龙术士", 30, true),
        new("crossbow", "Gemini", "弩手", 26, true),
        new("priest", "Claude", "祈愿师", 22, true)
    ];
}

internal enum Contact { Hit, Block, Dodge, Support, Swap }
internal sealed record Impact(Unit Target, Contact Contact, int HpChange = 0, int Absorbed = 0,
    bool Critical=false, string Condition="");
internal sealed record BattleAction(Unit Actor, string Id, string Name, Impact[] Impacts);

internal sealed class Battle
{
    public static IReadOnlyList<Skill> Book(Unit hero) => SkillBook.Active(hero.Kind);
    public List<Unit> Party { get; }
    public List<Unit> Foes { get; }
    public int Round { get; private set; }
    public string Message { get; private set; } = "选择技能，再点击高亮的目标";
    public BattleAction? LastAction { get; private set; }
    // Percentage points. A roll is always in [0, 100), so values >= 100 guarantee a hit.
    public static int HitChance(Unit actor, Unit target) => Math.Max(0, actor.Accuracy - target.Dodge) + 5;
    public bool Won => !Lost && !Foes.Any(u => u.Alive);
    public bool Lost => !Party.Any(u => u.Kind == "knight" && u.Alive);
    public Unit? Current => _queue.FirstOrDefault();
    public IReadOnlyList<Unit> Queue => _queue;
    public IReadOnlyList<Skill> Skills => Current is { Hero: true } actor ? SkillBook.For(actor.Kind) : [];
    private readonly Random _random;
    private readonly List<Unit> _queue = [];

    public Battle(List<Unit> party, int difficulty, int seed) : this(party,difficulty,new Random(seed)) { }

    internal Battle(List<Unit> party, int difficulty, Random random)
    {
        _random = random;
        Party = party;
        Foes = difficulty switch
        {
            1 => [Wolf(15), Imp(13), Moth(12)],
            2 => [Wolf(21), Moth(17), Imp(15)],
            3 => [new("boss", "鹿角枭", "林地领主", 60), Wolf(16), Moth(16)],
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
        };
        foreach (Unit member in Party) member.ClearEffects();
        Advance();

        static Unit Wolf(int hp) => new("hound", "荆棘狼", "前排撕咬", hp);
        static Unit Imp(int hp) => new("imp", "伞菇", "孢子投掷", hp);
        static Unit Moth(int hp) => new("moth", "巫蛾", "后排袭扰", hp);
    }

    // Positions use live units only. Swaps affect targeting now, initiative from next round.
    private static int Rank(List<Unit> side, Unit member)
    {
        int rank = 0;
        foreach (var unit in side)
        {
            if (!unit.Alive) continue;
            rank++;
            if (unit == member) return rank;
        }
        return 0;
    }

    public bool CanUse(int index)
    {
        if (index < 0 || index >= Skills.Count) return false;
        return (Skills[index].Friendly ? Party : Foes).Any(unit => CanTarget(index, unit));
    }

    public bool CanTarget(int index, Unit target)
    {
        if (Current is not { Hero: true } actor || index < 0 || index >= Skills.Count) return false;
        Skill skill = Skills[index];
        int from = Rank(Party, actor);
        int to = Rank(skill.Friendly ? Party : Foes, target);
        if (!skill.From.Contains(from) || !skill.To.Contains(to)) return false;
        if (skill.Heal > 0)
        {
            bool Wounded(Unit u) => u.Alive && u.Hp < u.MaxHp;
            if (skill.Area ? !Party.Any(u => Wounded(u) && skill.To.Contains(Rank(Party, u))) : !Wounded(target))
                return false;
        }
        return skill.Target switch
        {
            Aim.Adjacent => Math.Abs(from - to) == 1,
            Aim.Self => target == actor,
            Aim.Pair => target != actor,
            _ => true
        };
    }

    public void Act(int index, Unit target)
    {
        if (!CanTarget(index, target)) return;
        var actor = Current!;
        var skill = Skills[index];
        Impact[] impacts;
        string result;
        if (skill.Target == Aim.Adjacent)
        {
            int a = Party.IndexOf(actor), b = Party.IndexOf(target);
            (Party[a], Party[b]) = (Party[b], Party[a]);
            impacts = [new(target, Contact.Swap)];
            result = $"与{target.Name}交换站位";
        }
        else
        {
            // Lock ranks before applying damage so a kill cannot pull a new foe into the attack.
            var side = skill.Friendly ? Party : Foes;
            Unit[] targets = skill.Area ? side.Where(u => CanTarget(index, u)).ToArray()
                : skill.Target == Aim.Pair ? [actor, target] : [target];
            if (skill.Friendly)
            {
                impacts = Support(skill, targets);
                result = SupportMessage(skill, impacts);
            }
            else
            {
                impacts = Hit(actor, targets, skill.Damage, skill.VsMark);
                result = ApplyAttackEffects(skill, actor, impacts);
            }
        }
        LastAction = new(actor, skill.Id, skill.Name, impacts);
        Message = $"{actor.Name} · {skill.Name}　{result}";
        Advance();
    }

    private static Impact[] Support(Skill skill, Unit[] targets)
    {
        return targets.Select(u =>
        {
            int gain = Math.Min(u.MaxHp - u.Hp, skill.Heal);
            u.Hp += gain;
            u.Shield += skill.Shield;
            u.Power = Math.Max(u.Power, skill.Power);
            return new Impact(u, Contact.Support, gain);
        }).ToArray();
    }

    private static string SupportMessage(Skill skill, Impact[] targets)
    {
        int restored = targets.Sum(i => i.HpChange);
        string who = skill.Target == Aim.Pair ? $"自身与{targets[1].Target.Name}" :
            skill.Area ? (skill.To is [1, 2, 3, 4] ? "全队" : "队友") : targets[0].Target.Name;
        var effects = new List<string>(2);
        if (skill.Heal > 0) effects.Add($"{(skill.Area ? "共" : "")}恢复 {restored} 点生命");
        if (skill.Shield > 0) effects.Add($"护盾{(targets.Length > 1 ? "各" : "")} +{skill.Shield}");
        if (skill.Power > 0) effects.Add($"下次攻击 +{skill.Power}");
        return who + string.Join("，", effects);
    }

    private static string AttackMessage(Impact[] impacts)
    {
        if (impacts.Length == 1)
        {
            var hit = impacts[0];
            string detail = hit.Contact switch
            {
                Contact.Dodge => "闪避",
                Contact.Block => "挡下了攻击",
                _ => (hit.Critical?"暴击 ":"")+$"−{-hit.HpChange}" + (hit.Target.Alive ? "" : hit.Target.Hero ? "，阵亡" : "，击倒")
            };
            return $"{hit.Target.Name} {detail}" + (hit.Condition==""?"":$"，{hit.Condition}");
        }
        int missed = impacts.Count(i => i.Contact == Contact.Dodge);
        int blocked = impacts.Count(i => i.Contact == Contact.Block);
        if (missed == impacts.Length) return "全部闪避";
        return $"共造成 {-impacts.Sum(i => i.HpChange)} 点伤害"
            + (missed > 0 ? $"，{missed} 个闪避" : "") + (blocked > 0 ? $"，{blocked} 个格挡" : "");
    }

    private string ApplyAttackEffects(Skill skill, Unit actor, Impact[] impacts)
    {
        // Bash guards its user even when the opponent dodges.
        actor.Shield+=skill.Shield;
        for(int i=0;i<impacts.Length;i++)
        {
            var impact=impacts[i];
            var target = impact.Target;
            if (impact.Contact == Contact.Dodge || !target.Alive) continue;
            if(skill.MarkHits>0) impacts[i]=Inflict(impact,Stat.Mark,skill.MarkHits,skill.MarkBonus);
            if(skill.Snare>0) impacts[i]=Inflict(impacts[i],Stat.Snare,skill.Snare);
        }
        return AttackMessage(impacts)+(skill.Shield>0?$"，{actor.Name}护盾 +{skill.Shield}":"");
    }

    Impact Inflict(Impact impact,Stat effect,int value,int markBonus=0)
    {
        var u=impact.Target;
        string name=Affix.Name(effect);
        if(_random.Next(100)<u.Value(effect)) return impact with {Condition="抵抗"+name};
        switch(effect)
        {
            case Stat.Bleed: u.Bleed=value; break;
            case Stat.Poison: u.Poison=value; break;
            case Stat.Blind: u.Blind=value; break;
            case Stat.Mark: u.Marks=value; u.MarkBonus=markBonus; break;
            case Stat.Snare: u.Snare=value; break;
        }
        return impact with {Condition=name};
    }

    private Impact[] Hit(Unit actor, Unit[] targets, int baseDamage, int vsMark = 0)
    {
        var impacts = new Impact[targets.Length];
        for (int i = 0; i < targets.Length; i++)
        {
            var target = targets[i];
            if (_random.Next(100) >= HitChance(actor, target))
            {
                impacts[i] = new(target, Contact.Dodge);
                continue;
            }
            var (low,high)=actor.DamageRange(baseDamage);
            int damage = _random.Next(low,high+1) + actor.Power - actor.Snare;
            if (target.Marks > 0)
            {
                damage += target.MarkBonus + vsMark;
                if (--target.Marks == 0) target.MarkBonus = 0;
            }
            bool critical=_random.Next(100)<actor.Crit;
            if(critical) damage=(damage*3+1)/2;
            damage=Math.Max(0,damage-target.Defense);
            int absorbed = Math.Min(target.Shield, damage);
            target.Shield -= absorbed;
            int dealt = Math.Clamp(damage - absorbed, 0, target.Hp);
            target.Hp -= dealt;
            impacts[i] = new(target, dealt == 0 ? Contact.Block : Contact.Hit, -dealt, absorbed, critical);
        }
        // Power and snare last one attempt, marks last a number of actual contacts.
        actor.Power = actor.Snare = actor.Blind = 0;
        return impacts;
    }

    public void EnemyAct()
    {
        if (Current is not { Hero: false } actor) return;
        var live = Party.Where(u => u.Alive).ToArray();
        (string id, string name, Unit[] targets, int damage) = actor.Kind switch
        {
            "hound" => ("bite", "撕咬", [live[_random.Next(Math.Min(live.Length, 2))]], 5),
            "imp" => ("spore", "孢子", [live[_random.Next(live.Length)]], 3),
            "moth" => ("dust", "鳞粉", [live[^1]], 4),
            "boss" when Round % 2 == 0 => ("storm", "风暴", live, 5),
            "boss" => ("dive", "俯冲", [live[0]], 10),
            _ => throw new InvalidOperationException(actor.Kind)
        };
        var impacts = Hit(actor, targets, damage);
        for(int i=0;i<impacts.Length;i++)
        {
            var impact=impacts[i];
            if(impact.Contact!=Contact.Hit || !impact.Target.Alive || _random.Next(100)>=35) continue;
            impacts[i]=id switch {
                "bite"=>Inflict(impact,Stat.Bleed,2), "spore"=>Inflict(impact,Stat.Poison,3),
                "dust"=>Inflict(impact,Stat.Blind,15), "dive"=>Inflict(impact,Stat.Mark,1,2),
                "storm"=>Inflict(impact,Stat.Snare,2), _=>impact
            };
        }
        LastAction = new(actor, id, name, impacts);
        Message = $"{actor.Name} · {name}　{AttackMessage(impacts)}";
        Advance();
    }

    private void Advance()
    {
        if (_queue.Count > 0) _queue.RemoveAt(0);
        _queue.RemoveAll(u => !u.Alive);
        if (Won || Lost)
        {
            _queue.Clear();
            foreach (Unit member in Party) member.ClearEffects();
            return;
        }
        if (_queue.Count > 0) return;
        Round++;
        var allies = Party.Where(u => u.Alive).ToArray();
        var enemies = Foes.Where(u => u.Alive).ToArray();
        for (int i = 0; i < Math.Max(allies.Length, enemies.Length); i++)
        {
            if (i < allies.Length) _queue.Add(allies[i]);
            if (i < enemies.Length) _queue.Add(enemies[i]);
        }
    }
}
