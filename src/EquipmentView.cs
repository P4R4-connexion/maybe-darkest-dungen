namespace Bellfall;

internal sealed partial class Storybook
{
    Unit? gearMember;
    int selectedSlot,gearPage;
    bool trade;
    string gearNotice="";
    const int GearPageSize=4;
    const string TradeNeedsItems="互换双方的装备槽都需要有物品";
    bool CanInspectGear=> !confirm && (Run.Scene switch {
        Scene.Inn=>true,Scene.Map=>!campPrompt,
        Scene.Corridor=>Walking==0,Scene.Fight=>Ready,_=>false });

    void OpenGear()
    {
        if(!CanInspectGear) return;
        StopTravel();
        Unit u=Run.Scene switch {
            Scene.Fight=>Run.Fight!.Current!,
            Scene.Map or Scene.Corridor when focus!=null && Run.Members.Contains(focus)=>focus,
            _=>Run.Members[0]
        };
        SelectMember(u);
        selectedSlot=Enumerable.Range(0,GearSlot.Count).FirstOrDefault(i=>u.Slot(i).Item==null);
        trade=Run.CanChangeGear && Run.Scene!=Scene.Inn && u.Slot(selectedSlot).Item!=null && !Run.AvailableGear().Any();
    }

    void GearKey(Keys key)
    {
        if(gearMember is not { } member) return;
        if(key is Keys.I or Keys.Escape or Keys.RButton) { gearMember=null; return; }
        int count=Run.Members.Count;
        int index=key switch
        {
            Keys.Q=>(Run.Members.IndexOf(member)+count-1)%count,
            Keys.E=>(Run.Members.IndexOf(member)+1)%count,
            >=Keys.D1 and <=Keys.D4=>key-Keys.D1,
            >=Keys.NumPad1 and <=Keys.NumPad4=>key-Keys.NumPad1,
            _=>-1
        };
        if(index>=0 && index<count) SelectMember(Run.Members[index]);
    }

    void SelectMember(Unit u)
    {
        gearMember=u;
        if(Run.Scene!=Scene.Inn) focus=u;
        gearPage=0;
        gearNotice="";
    }

    void DrawGearItem(Gear item,float x,float y,float size)
    {
        if(item.Type==GearType.Charm) Token(item.Icon,x,y,size);
        else SkillIcon(item.Icon,Square(new(x,y),size),true);
    }

    void Affixes(Gear item,float x,float y,int maxWidth)
    {
        float unit=maxWidth/(float)item.Affixes.Count;
        for(int i=0;i<item.Affixes.Count;i++)
        {
            var affix=item.Affixes[i];
            Text(affix.ToString(),x+i*unit,y,16,affix.Value>0?Mint:Rose,true,false,Sans,unit-2);
        }
    }

    static RectangleF DetailSlot(int slot)=>new(487,211+slot*204,374,190);
    static int DetailTarget(PointF p)
    {
        for(int i=0;i<GearSlot.Count;i++) if(DetailSlot(i).Contains(p)) return i;
        return -1;
    }

    void DropInDetails(Unit u,GearDrag drop,PointF p)
    {
        int slot=drop.Row.Contains(p)?selectedSlot:DetailTarget(p);
        if(slot<0) return;
        var owner=drop.Owner;
        if(owner!=null && u.Slot(slot).Item==null)
        {
            gearNotice=TradeNeedsItems;
            return;
        }
        bool ok=owner==null?Run.Equip(u,slot,drop.Item):
            owner.Slot(drop.From).Item==drop.Item && Run.Exchange(u,slot,owner,drop.From);
        if(!ok) return;
        selectedSlot=slot;
        gearNotice=owner==null?$"{u.Name} 已装备「{drop.Item.Name}」":$"{u.Name} 与 {owner.Name} 已交换装备";
    }

    void EquipmentPanel(Unit u)
    {
        Shade();
        Frame(new(38,25,1364,754),C(0x302c3d),Gold,17);
        bool inn=Run.Scene==Scene.Inn,editable=Run.CanChangeGear;
        Text("角色与装备",77,83,35,Cream,true,false,Kai);
        Text(inn?"铜铃酒馆":editable?"任务途中":"战斗中 · 只读",287,85,17,Gold,true);
        for(int i=0;i<Run.Members.Count;i++)
        {
            Unit member=Run.Members[i];
            var rect=new RectangleF(447+184*i,51,170,65);
            bool active=member==u,over=rect.Contains(Mouse);
            Register(rect,()=>SelectMember(member));
            Frame(rect,active?Teal:Ink,over||active?Gold:Sepia,8,false);
            Portrait(member,rect.X+35,83,46,TeamChalk(member));
            Text(member.Name,rect.X+70,82,20,active?Gold:Chalk,true);
        }
        Button(new(1212,55,152,55),"关闭  I",()=>gearMember=null,Ink,19);
        Line(69,138,1366,138,Sepia,2);
        Line(464,163,464,687,Sepia,1.5f);
        Line(883,163,883,687,Sepia,1.5f);

        int target=drag==null?-1:DetailTarget(Mouse);
        int previewSlot=target<0?selectedSlot:target;
        var slot=u.Slot(previewSlot);
        Text("通用装备槽",491,179,24,Gold,true,false,Kai);
        Text("武器、防具、饰品均可装入",653,179,16,Quiet);
        for(int i=0;i<GearSlot.Count;i++)
        {
            int index=i;
            var worn=u.Slot(i);
            var row=DetailSlot(i);
            bool selected=i==previewSlot;
            Register(row,()=>{selectedSlot=index;gearPage=0;gearNotice="";});
            Frame(row,selected?C(0x304b50):Ink,selected?Gold:row.Contains(Mouse)?Cream:Sepia,8,false);
            Mid(GearSlot.Title(i),551,row.Y+34,19,selected?Gold:Chalk,true);
            Line(609,row.Y+21,609,row.Bottom-21,selected?C(0x698785):Muted,1.5f);
            if(worn.Item is { } item)
            {
                DrawGearItem(item,551,row.Y+107,84);
                string typeName=item.Type switch {GearType.Weapon=>"武器",GearType.Armor=>"防具",_=>"饰品"};
                Text(typeName,630,row.Y+33,16,Quiet,true);
                Text(item.Name,629,row.Y+67,24,selected?Gold:Pale,true,false,Kai,208);
                int line=0;
                foreach(var affix in item.Affixes)
                    Text(affix.ToString(),630,row.Y+104+line++*27,17,affix.Value>0?Mint:Rose,true,false,Sans,210);
            }
            else
            {
                Diamond(551,row.Y+107,13,Sepia);
                Text("空置",629,row.Y+74,24,Quiet,true,false,Kai);
                if(editable) Text(inn?"从右侧仓库选择装备":"从背包选择装备",630,row.Y+111,17,Chalk);
            }
        }
        bool compare=false;
        Gear? candidate=null;
        bool emptyTradeTarget=drag?.Owner!=null && target>=0 && slot.Item==null;
        string preview=emptyTradeTarget?TradeNeedsItems:"";
        if(editable)
        {
            bool canRemove=slot.Item!=null && (inn || Run.BagUsed<Expedition.BagCapacity);
            if(canRemove)
            {
                var remove=new RectangleF(488,632,372,56);
                if(Button(remove,inn?"卸下并放回仓库":"卸下并放回背包",()=>{
                    if(Run.Unequip(u,selectedSlot)) {gearPage=0; gearNotice=inn?"已放回酒馆仓库":"已放回背包";}
                },Muted,18))
                {
                    compare=true;
                    candidate=null;
                }
            }
            else Mid(slot.Item==null?"此槽尚未穿戴装备":"背包已满，可直接交换装备",675,659,17,Quiet);
            Button(new(908,157,216,49),inn?"酒馆仓库":"随身背包",()=>{trade=false;gearPage=0;gearNotice="";},
                trade?Ink:Teal,19);
            Button(new(1137,157,225,49),"队员互换",()=>{trade=true;gearPage=0;gearNotice="";},trade?Teal:Ink,19);
            var options=GearOptions(u).ToList();
            int pages=Math.Max(1,(options.Count+GearPageSize-1)/GearPageSize);
            gearPage=Math.Clamp(gearPage,0,pages-1);
            if(options.Count==0)
            {
                Token(trade?"bell":"satchel",1135,357,106);
                Mid(trade?"没有可互换的装备":inn?"仓库中没有闲置装备":"背包中没有装备",1135,458,21,Chalk,true);
                Mid(trade?TradeNeedsItems:inn?"可卸下装备或与队员交换":"调查行囊、开启宝箱或赢得战斗可获得装备",1135,504,17,Quiet);
            }
            int line=0;
            foreach(var (item,owner,index) in options.Skip(gearPage*GearPageSize).Take(GearPageSize))
            {
                var row=new RectangleF(909,222+line++*99,453,89);
                bool over=drag==null?row.Contains(Mouse):drag.Item==item;
                if(over && !emptyTradeTarget)
                {
                    compare=true;
                    candidate=item;
                    if(owner!=null)
                    {
                        var changes=new List<string>();
                        foreach(var stat in Enum.GetValues<Stat>())
                        {
                            int difference=owner.Value(stat,index,slot.Item)-owner.Value(stat);
                            if(difference!=0) changes.Add(new Affix(stat,difference).ToString());
                        }
                        preview=$"互换后 {owner.Name}  "+(changes.Count==0?"数值不变":string.Join("    ",changes));
                        int limit=owner.Value(Stat.Hp,index,slot.Item);
                        if(!inn && owner.Hp>limit) preview+=$"    当前生命降至 {limit}";
                    }
                }
                Register(row,()=>drag=new(item,index,row,owner));
                Frame(row,over?C(0x414052):Ink,over?Gold:Sepia,8,false);
                DrawGearItem(item,954,row.Y+44,56);
                Text(item.Name,997,row.Y+26,20,over?Gold:Cream,true);
                Text(owner!=null?$"{owner.Name}  ·  {GearSlot.Title(index)}":inn?"点击穿戴":"点击穿戴",1173,row.Y+27,
                    16,owner!=null?TeamChalk(owner):Quiet,true,false,Sans,174);
                Affixes(item,997,row.Y+62,351);
            }
            if(pages>1)
            {
                Button(new(910,632,127,52),"上一页",()=>gearPage--,Ink,17,gearPage>0);
                Mid($"{gearPage+1}  /  {pages}",1134,659,19,Gold,true);
                Button(new(1233,632,127,52),"下一页",()=>gearPage++,Ink,17,gearPage<pages-1);
            }
            else Mid("悬停预览变化，点击确认",1135,658,17,Quiet);
        }
        else
        {
            Text("战斗技能",919,179,24,Gold,true,false,Kai);
            int line=0;
            foreach(var skill in Battle.Book(u))
            {
                float y=261+line++*105;
                SkillIcon(skill.Id,Square(new(951,y),60),true);
                Text(skill.Name,1000,y-18,21,Gold,true);
                Text(skill.Describe(u),1000,y+16,16,Chalk,false,false,Sans,352);
            }
            Mid("战斗结束后可调整穿戴",1135,660,17,Quiet);
        }

        var help=AttributePanel(u,compare,candidate,previewSlot);
        Line(70,706,1367,706,Sepia,2);
        string tip="Q / E 或 1–4 切换队员    ·    "+(inn?"拖进任一装备槽，或先选槽再点击物品穿戴或互换。":
            editable?"拖到装备槽或点击穿戴。换下的装备回到来源格，返程恢复出发配置。":
            "战斗中仅可查看属性和技能。");
        if(compare && !inn)
        {
            int max=u.Value(Stat.Hp,previewSlot,candidate);
            if(max<u.Hp) preview+=$"    {u.Name} 当前生命将降至 {max}，换回后不会自动恢复";
        }
        string notice=help??(preview!=""?preview:gearNotice==""?tip:gearNotice);
        Mid(notice,720,741,18,help!=null||preview!=""?Gold:gearNotice==""?Quiet:Mint,true,Sans,1252);
        if(drag!=null) DrawDraggedGear(drag.Item);
    }

    IEnumerable<(Gear Item,Unit? Owner,int Slot)> GearOptions(Unit u)
    {
        if(!trade)
        {
            foreach(var item in Run.AvailableGear()) yield return (item,null,-1);
        }
        else if(u.Slot(selectedSlot).Item!=null)
        {
            foreach(var peer in Run.Members.Where(p=>p!=u))
                for(int i=0;i<GearSlot.Count;i++)
                    if(peer.Slot(i).Item is { } item) yield return (item,peer,i);
        }
    }

    string? AttributePanel(Unit u,bool compare,Gear? candidate,int previewSlot)
    {
        string? hint=null;
        Portrait(u,132,216,102,TeamChalk(u));
        Text(u.Name,211,182,28,Pale,true);
        Text(u.Role,211,220,19,TeamChalk(u),true);
        Text($"生命 HP   {u.Hp} / {u.MaxHp}",211,251,17,Pale,true);
        Bar(u,254,289,341,13);
        int center=Battle.Book(u)[0].Damage;
        void Value(Stat stat,float x,float y)
        {
            int old=u.Value(stat), next=compare?u.Value(stat,previewSlot,candidate):old;
            string Format(int n,bool preview)=>stat==Stat.Damage
                ?u.DamageText(center,preview?previewSlot:-1,candidate):n+Affix.Suffix(stat);
            string delta=old==next?"":" → "+Format(next,true);
            bool hover=new RectangleF(x-6,y-20,176,40).Contains(Mouse);
            string name=stat switch { Stat.Damage=>"基础伤害",Stat.Crit=>"暴击率",_=>Affix.Name(stat) };
            Text(name,x,y,16,hover?Gold:Quiet,true);
            Text(Format(old,false)+delta,x+(stat is Stat.Hp or Stat.Damage?72:54),y,17,
                old==next?Pale:next>old?Mint:Rose,true,false,Sans,stat==Stat.Damage?110:105);
            if(hover) hint=stat switch {
                Stat.Hp=>"生命上限影响治疗上限。任务途中提高上限不会恢复当前生命。",
                Stat.Defense=>"每次受击先扣除防御，再由护盾吸收剩余伤害。",
                Stat.Damage=>"第一项攻击的基础范围。每次攻击会在对应技能的范围内取整数，装备伤害加成对所有攻击生效。",
                Stat.Crit=>"命中后独立判定暴击。暴击造成 1.5 倍伤害，向上取整。",
                Stat.Accuracy or Stat.Dodge=>"命中率等于精准减去目标闪避，再加 5 个百分点，最低 5%。",
                Stat.Bleed=>"抵抗荆棘狼的流血。生效后，每走一格损失 1 点生命，持续 2 个探索回合。",
                Stat.Poison=>"抵抗伞菇的中毒。生效后，每走一格损失 1 点生命，持续 3 个探索回合。",
                Stat.Blind=>"抵抗巫蛾的致盲。生效后，下次攻击精准降低 15 个百分点。",
                Stat.Mark=>"抵抗鹿角枭的猎印。生效后，下次被命中额外受到 2 点伤害。",
                Stat.Snare=>"抵抗鹿角枭的绊索。生效后，下次攻击伤害降低 2 点。",
                _=>null
            };
        }
        Value(Stat.Hp,80,331); Value(Stat.Defense,275,331);
        Value(Stat.Damage,80,379); Value(Stat.Crit,275,379);
        Value(Stat.Accuracy,80,427); Value(Stat.Dodge,275,427);
        Line(80,463,437,463,Muted,2);
        Text("负面效果抗性",80,497,23,Gold,true,false,Kai);
        Value(Stat.Bleed,80,544); Value(Stat.Poison,275,544);
        Value(Stat.Blind,80,590); Value(Stat.Mark,275,590);
        Value(Stat.Snare,80,636);
        if(u.Status!="") Text(u.Status,80,679,16,Rose,true,false,Sans,350);
        else Text(compare?"绿色为提升，红色为降低":"悬停属性可查看具体规则",80,679,16,Quiet);
        return hint;
    }
}
