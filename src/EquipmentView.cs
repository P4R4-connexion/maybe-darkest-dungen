namespace Bellfall;

internal sealed partial class Storybook
{
    Unit? gearMember;
    int selectedSlot,gearPage;
    bool trade;
    string gearNotice="";
    const int GearPageSize=4;
    bool CanInspectGear=> !confirm && (Run.Scene switch {
        Scene.Inn=>true,Scene.Map=>!campPrompt && !largeMap,
        Scene.Corridor=>Walking==0 && !largeMap,Scene.Fight=>Ready,_=>false });

    void OpenGear()
    {
        if(!CanInspectGear) return;
        if(Run.Scene==Scene.Corridor) StopTravel();
        Unit u=Run.Scene switch {
            Scene.Inn when swap>=0=>Run.Team[swap], Scene.Fight=>Run.Fight!.Current!,
            Scene.Map or Scene.Corridor when focus!=null && Run.Team.Contains(focus)=>focus,
            _=>Run.Team[0]
        };
        SelectMember(u);
        var newest=Run.AvailableGear().LastOrDefault();
        selectedSlot=Run.Scene==Scene.Inn || newest==null ? 0 :
            newest.Type==GearType.Charm && u.Slot(3).Item==null?3:(int)newest.Type;
        trade=Run.CanChangeGear && Run.Scene!=Scene.Inn && newest==null;
    }

    void SelectMember(Unit u)
    {
        gearMember=u;
        gearPage=0;
        gearNotice="";
    }

    void DrawGearItem(Gear item,float x,float y,float size)
    {
        if(item.Type==GearType.Charm) Token(item.Icon,x,y,size);
        else SkillArt.Draw(g,item.Icon,Square(new(x,y),size),true);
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

    void EquipmentPanel(Unit u)
    {
        Shade();
        Frame(new(38,25,1364,754),C(0x302c3d),Gold,17);
        bool inn=Run.Scene==Scene.Inn,editable=Run.CanChangeGear;
        Text("角色与装备",77,83,35,Cream,true,false,Kai);
        Text(inn?"铜铃酒馆":editable?"任务途中":"战斗中 · 只读",287,85,17,Gold,true);
        for(int i=0;i<Run.Team.Count;i++)
        {
            Unit member=Run.Team[i];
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

        var slot=u.Slot(selectedSlot);
        Text("当前穿戴",491,179,24,Gold,true,false,Kai);
        Text(editable?"选择部位查看可用物品":"按 1–4 切换队员",661,179,16,Quiet);
        for(int i=0;i<4;i++)
        {
            int index=i;
            var worn=u.Slot(i);
            var row=new RectangleF(487,211+i*102,374,92);
            bool selected=i==selectedSlot;
            Register(row,()=>{selectedSlot=index;gearPage=0;gearNotice="";});
            Frame(row,selected?C(0x304b50):Ink,selected?Gold:row.Contains(Mouse)?Cream:Sepia,8,false);
            if(worn.Item is { } item) DrawGearItem(item,533,row.Y+46,57);
            else Diamond(533,row.Y+46,12,Sepia);
            Text(GearSlot.Title(i),577,row.Y+28,16,Quiet,true);
            Text(worn.Item?.Name??"空置",656,row.Y+27,20,selected?Gold:Pale,true);
            if(worn.Temporary!=null) Text("临时",806,row.Y+28,16,Mint,true);
            if(worn.Item!=null) Affixes(worn.Item,578,row.Y+63,274);
            else Text("可装入一件"+(i<2?GearSlot.Title(i):"饰品"),578,row.Y+62,16,Sepia);
        }
        bool compare=false;
        Gear? candidate=null;
        string preview="";
        if(editable)
        {
            bool canRemove=slot.Item!=null && (inn || slot.Temporary!=null);
            if(canRemove)
            {
                var remove=new RectangleF(488,632,372,56);
                string restore=slot.Original is { } original?$"换回「{original.Name}」":"撤下临时装备";
                if(Button(remove,inn?"卸下并放回仓库":restore,()=>{
                    if(Run.Unequip(u,selectedSlot)) {gearPage=0; gearNotice=inn?"已放回酒馆仓库":"已恢复该部位原有穿戴";}
                },Muted,18))
                {
                    compare=true;
                    candidate=inn?null:slot.Original;
                }
            }
            else Mid(inn?"这个部位尚未穿戴装备":"出发时的装备只能与队友互换",675,659,17,Quiet);
            Button(new(908,157,216,49),inn?"酒馆仓库":"本趟拾取",()=>{trade=false;gearPage=0;gearNotice="";},
                trade?Ink:Teal,19);
            Button(new(1137,157,225,49),"队员互换",()=>{trade=true;gearPage=0;gearNotice="";},trade?Teal:Ink,19);
            var options=GearOptions(u).ToList();
            int pages=Math.Max(1,(options.Count+GearPageSize-1)/GearPageSize);
            gearPage=Math.Clamp(gearPage,0,pages-1);
            if(options.Count==0)
            {
                Token(trade?"bell":"satchel",1135,357,106);
                Mid(trade?"没有可互换的同类装备":inn?"仓库中没有该部位的装备":"本趟尚无闲置的同类装备",1135,458,21,Chalk,true);
                Mid(trade?"双方都需要穿戴同类装备":inn?"试试其他部位或与队员交换":"调查行囊、开启宝箱或赢得战斗可获得装备",1135,504,17,Quiet);
            }
            int line=0;
            foreach(var (item,owner,index) in options.Skip(gearPage*GearPageSize).Take(GearPageSize))
            {
                var row=new RectangleF(909,222+line++*99,453,89);
                bool over=row.Contains(Mouse);
                if(over)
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
                Register(row,()=>{
                    bool ok=owner==null?Run.Equip(u,selectedSlot,item):Run.Exchange(u,selectedSlot,owner,index);
                    if(ok) gearNotice=owner==null?$"{u.Name} 已装备「{item.Name}」":
                        $"{u.Name} 与 {owner.Name} 已交换装备";
                });
                Frame(row,over?C(0x414052):Ink,over?Gold:Sepia,8,false);
                DrawGearItem(item,954,row.Y+44,56);
                Text(item.Name,997,row.Y+26,20,over?Gold:Cream,true);
                Text(owner!=null?$"{owner.Name}  ·  {GearSlot.Title(index)}":inn?"点击穿戴":"临时穿戴",1173,row.Y+27,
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
                SkillArt.Draw(g,skill.Id,Square(new(951,y),60),true);
                Text(skill.Name,1000,y-18,21,Gold,true);
                Text(skill.Describe(u),1000,y+16,16,Chalk,false,false,Sans,352);
            }
            Mid("战斗结束后可调整穿戴",1135,660,17,Quiet);
        }

        var help=AttributePanel(u,compare,candidate);
        Line(70,706,1367,706,Sepia,2);
        string tip=inn?"酒馆可自由更换。出发时会记录全队穿戴。":
            editable?"任务中仅能临时穿戴本趟拾取的装备，或与队员交换。返程时恢复出发配置，收获存入酒馆。":
            "战斗中只能查看属性。防御直接抵扣伤害，暴击造成 1.5 倍伤害。";
        if(compare && !inn)
        {
            int max=u.Value(Stat.Hp,selectedSlot,candidate);
            if(max<u.Hp) preview+=$"    {u.Name} 当前生命将降至 {max}，换回后不会自动恢复";
        }
        string notice=help??(preview!=""?preview:gearNotice==""?tip:gearNotice);
        Mid(notice,720,741,18,help!=null||preview!=""?Gold:gearNotice==""?Quiet:Mint,true,Sans,1252);
    }

    IEnumerable<(Gear Item,Unit? Owner,int Slot)> GearOptions(Unit u)
    {
        var type=GearSlot.TypeOf(selectedSlot);
        if(!trade)
        {
            var stock=Run.AvailableGear().Where(g=>g.Type==type);
            foreach(var item in Run.Scene==Scene.Inn?stock:stock.Reverse()) yield return (item,null,-1);
        }
        else if(u.Slot(selectedSlot).Item!=null)
        {
            foreach(var peer in Run.Team.Where(p=>p!=u))
                for(int i=0;i<4;i++)
                    if(peer.Slot(i).Item is { } item && item.Type==type) yield return (item,peer,i);
        }
    }

    string? AttributePanel(Unit u,bool compare,Gear? candidate)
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
            int old=u.Value(stat), next=compare?u.Value(stat,selectedSlot,candidate):old;
            string Format(int n,bool preview)=>stat==Stat.Damage
                ?u.DamageText(center,preview?selectedSlot:-1,candidate):n+Affix.Suffix(stat);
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
