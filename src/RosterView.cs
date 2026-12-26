namespace Bellfall;

internal sealed partial class Storybook
{
    // Rank 1 is the front line. The party is a persistent control, including on a résumé.
    void TeamRail()
    {
        const int x=1331;
        var heading=new RectangleF(1240,96,181,57);
        Register(heading,()=>OpenInnPanel(InnPanel.Party));
        Mid("我的小队",1304,121,25,heading.Contains(Mouse)?Mint:Pale,true,Kai);
        Mid($"{Run.Team.Count}/4",1389,121,20,Gold,true,Numbers);
        Rule(x,149,74,Gold);
        Line(x,181,x,680,C(0xdcad76,143),2);
        for (int i=0;i<4;i++)
        {
            int slot=i, y=210+145*i;
            var hit=new RectangleF(x-72,y-55,144,133);
            bool over=hit.Contains(Mouse), selected=swap==slot;
            var rim=selected||over?Mint:Gold;
            if (i<Run.Team.Count)
            {
                var member=Run.Team[i];
                Register(hit,()=>SelectMember(slot));
                Oval(x,y,106,106,Ink,rim,selected||over?4:2);
                Portrait(member,x,y,92,TeamColor(member));
                Frame(new(x-59,y+39,118,36),selected||over?Teal:Ink,rim,13,false);
                Mid(member.Name,x,y+56,18,Pale,true);
                Oval(x-42,y-34,30,30,TeamColor(member),rim,2);
                Mid((i+1).ToString(),x-42,y-34,17,Pale,true,Numbers);
                if (selected) Diamond(x-74,y,8,Mint);
            }
            else
            {
                Register(hit,ShowRoster);
                Oval(x,y,98,98,over?Teal:C(0x281e30,220),rim,2);
                Oval(x,y,84,84,Color.Transparent,C(0xd5b997,102),1.4f);
                Line(x-14,y,x+14,y,rim,4);
                Line(x,y-14,x,y+14,rim,4);
                if (over) Mid("招募同伴",x,y+66,18,Mint,true);
            }
        }
    }

    // The cover opens down the left edge. Turning a page never dims the room.
    void Ledger(int bottom,string title,int top=111)
    {
        int h=bottom-top;
        Frame(new(18,top-10,494,h+25),C(0x63323e),Gold,19);
        Frame(new(28,top+5,474,h),C(0xb99a7d),Muted,8,false);
        Frame(new(28,top,474,h),C(0xeadcca),Muted,10,false);
        int cy=top+34;
        Shape(Ruby,new(53,top-7),new(96,top-7),new(96,top+58),
            new(74,top+46),new(53,top+58));
        Token("event",74,top+19,37);
        Text(title,113,cy,30,Ink,true,false,Kai);
        Line(110,top+60,426,top+60,Sepia,1.5f);
        Diamond(432,top+60,4,Sepia);

        var close=new RectangleF(434,cy-30,60,60);
        Register(close,()=>OpenInnPanel(InnPanel.None));
        bool over=close.Contains(Mouse);
        Oval(464,cy,37,37,over?Ruby:Color.Transparent,Muted,2);
        Line(457,cy-7,471,cy+7,over?Pale:Muted,3);
        Line(471,cy-7,457,cy+7,over?Pale:Muted,3);
    }

    void Roster()
    {
        bool details=InnPage==InnPanel.Resume;
        Ledger(details?766:408,details?"冒险者简历":"冒险者花名册");
        for (int i=0;i<Run.Companions.Count;i++)
        {
            int index=i, x=110+155*i;
            var u=Run.Companions[i];
            var bounds=new RectangleF(x-70,178,140,155);
            Register(bounds,()=>ReadResume(index));
            bool active=details && i==candidate;
            bool over=bounds.Contains(Mouse);
            var ring=active||over?Teal:TeamColor(u);
            Oval(x,240,118,118,active||over?C(0xe7b367):C(0xc8b6a6),ring,active?4:2);
            Portrait(u,x,240,active||over?108:102,ring);
            if (Run.Team.Contains(u))
            {
                Frame(new(x-39,265,78,29),Teal,Gold,8,false);
                Mid("已入队",x,279,15,Pale,true);
            }
            Mid(u.Name,x,317,22,active||over?Teal:Ink,true,Book);
            if (active)
            {
                Line(x-53,337,x+53,337,Teal,4);
                Shape(Teal,new(x-9,337),new(x+9,337),new(x,346));
            }
        }
        if (details) Resume(Run.Companions[candidate]);
        else
        {
            Rule(265,346,200,Sepia);
            Mid(Run.Companions.All(Run.Team.Contains)?"全员已入队    ·    点击头像查看简历":
                $"点击头像查看简历    ·    每人 {Expedition.HirePrice} 金",265,375,19,Muted,true);
        }
    }

    static (string Position,string History) Background(Unit u) => u.Kind switch
    {
        "dragon"=>("中排 · 群攻与护盾","冰封断桥那晚，她独自守到了天亮。"),
        "crossbow"=>("后排 · 标记与远射","循着树皮上的爪痕，找到了荆棘狼的巢穴。"),
        "priest"=>("后排 · 治疗与祝祷","她提灯走过的山道上，至今还有萤火。"),
        _=>("前排 · 近战与守护","循着微弱的铃声，来到树根迷宫的入口。")
    };

    void Resume(Unit u)
    {
        var (position,history)=Background(u);
        Text(u.Role,55,375,28,TeamColor(u),true,false,Kai);
        Text(position,202,376,18,Muted,true);
        Text($"生命 {u.MaxHp}",397,376,18,Ruby,true);
        Text(history,56,418,21,Ink,true,false,Kai,423);
        SkillList(u,481);
        bool hired=Run.Team.Contains(u);
        int balance=Run.Purse-Expedition.HirePrice;
        Button(new(55,668,126,58),"返回",BackFromPanel,Muted,20);
        string label=hired?"已入队":balance<0?$"还差 {-balance} 金":$"雇佣    ·    {Expedition.HirePrice} 金";
        Button(new(193,668,282,58),label,HireGuest,Teal,23,!hired && balance>=0);
        Mid(hired?"已签下契约，本局一直同行。":balance<0?
            "去旧货仓找些金币，再回来雇佣。":$"本局一直同行，雇佣后剩余 {balance} 金。",265,746,17,Muted,true);
    }

    void SkillList(Unit unit,int top)
    {
        Rule(265,top-34,209,Sepia);
        int y=top;
        foreach (var skill in Battle.Book(unit))
        {
            SkillArt.Draw(g,skill.Id,new(55,y-21,42,42),true);
            Text(skill.Name,109,y,19,Ink,true);
            var detail=skill.Describe(unit);
            int split=detail.IndexOf('，');
            if (split>0 && g.MeasureString(detail,FontOf(18,false,Sans)).Width>294)
            {
                Text(detail[..(split+1)],183,y-11,18,Muted,false,false,Sans,298);
                Text(detail[(split+1)..],183,y+11,18,Muted,false,false,Sans,298);
            }
            else Text(detail,183,y,18,Muted,false,false,Sans,298);
            y+=49;
        }
    }

    void Formation()
    {
        Ledger(673,"小队档案");
        var u=Run.Team[Math.Max(swap,0)];
        Portrait(u,124,259,131,TeamColor(u));
        Text(u.Name,215,217,32,Ink,true);
        Text($"{u.Role}   ·   生命 {u.MaxHp}",216,262,20,TeamColor(u),true);
        Text(Background(u).Position,216,301,19,Muted,true);
        SkillList(u,371);
        Rule(265,549,206,Sepia);
        Mid(Run.Team.Count==1?"点右侧空位，招募新同伴。":swap<0?
            "从前排到后排，依次点两位队员换位。":
            $"已选 {u.Name}，点另一位交换站位。",265,579,20,Muted,true);
        string back=partyReturn switch
        {
            InnPanel.Roster=>"返回花名册",
            InnPanel.Resume=>"返回简历",
            _=>"返回酒馆"
        };
        // A second click on Return must never land on the résumé's paid action.
        Button(new(104,602,322,50),back,BackFromPanel,Teal,20);
    }
}
