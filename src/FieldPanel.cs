namespace Bellfall;

internal sealed partial class Storybook
{
    enum PanelTab { Floor, Depth, Bag }
    PanelTab panel;
    static readonly RectangleF MapArea=new(672,598,746,200);
    static RectangleF SlotBox(int index)=>new(24+index*141,604,132,113);
    sealed record GearDrag(Gear Item,int From,RectangleF Row,Unit? Owner);
    GearDrag? drag;
    sealed record PackDrag(PackCell Cell,int Index,bool Worn,PointF Start);
    PackDrag? held;
    bool moved;
    Unit? movingMember;
    bool PointerBusy=>drag!=null || held!=null || movingMember!=null || MapPressed;
    string? fieldHint;

    bool PauseForPanel()
    {
        if(Run.Scene==Scene.Corridor) TravelTick();
        else RoomTick();
        StopTravel();
        return !Transitioning;
    }

    void SwitchTab(PanelTab tab)
    {
        if(!PauseForPanel()) return;
        CancelPointer();
        if(panel==tab) ResetMapView();
        panel=tab;
    }

    internal void CancelPointer()
    {
        CancelMapDrag();
        drag=null;
        held=null;
        movingMember=null;
    }

    internal void DragPointer(PointF p)
    {
        Mouse=p;
        if(Transitioning) return;
        if(held is { } src && (Math.Abs(p.X-src.Start.X)>=4 || Math.Abs(p.Y-src.Start.Y)>=4))
            moved=true;
        DragMap(p);
    }

    internal void EndPointer(PointF p)
    {
        Mouse=p;
        Release(Keys.LButton);
        if(Transitioning || ReleaseMap(p)) return;
        if(movingMember!=null)
        {
            int from=Run.Team.IndexOf(movingMember);
            movingMember=null;
            if(CanUsePanel && Run.Scene==Scene.Map)
                for(int i=0;i<Run.Team.Count;i++)
                    if(RoomMemberBox(i).Contains(p) && Run.Team[i].Alive) { Run.Swap(from,i); break; }
        }
        else if(held!=null)
        {
            DragPointer(p);
            var source=held;
            held=null;
            if(CanUsePanel && panel==PanelTab.Bag) DropPack(source,p);
        }
        else if(drag!=null)
        {
            var drop=drag;
            drag=null;
            if(gearMember!=null) DropInDetails(gearMember,drop,p);
        }
    }

    void DropPack(PackDrag src,PointF p)
    {
        var u=Selected;
        int cell=BagTarget(p);
        int slot=SlotTarget(p);
        if(src.Worn)
        {
            if(u.Slot(src.Index).Item!=src.Cell.Item) return;
            if(cell>=0) Run.Unequip(u,src.Index,cell);
            else if(slot>=0) Run.SwapSlots(u,src.Index,slot);
            return;
        }
        if(src.Cell!=Run.BagAt(src.Index)) return;
        if(slot>=0 && src.Cell.Item!=null) Run.Equip(u,slot,src.Cell.Item);
        else if(cell>=0 && cell!=src.Index) Run.MoveInBag(src.Index,cell);
        else if(!moved && cell==src.Index)
        {
            if(src.Cell.Kind==PackKind.Potion && CanDrink(u)) Run.Drink(u);
            if(src.Cell.Kind==PackKind.Camp && HasCampKit) AskCamp();
        }
    }

    static int SlotTarget(PointF p)
    {
        for(int i=0;i<GearSlot.Count;i++) if(SlotBox(i).Contains(p)) return i;
        return -1;
    }

    bool CanUsePanel=>!Transitioning && !confirm && !campPrompt && gearMember==null &&
        Run.Scene is Scene.Map or Scene.Corridor;

    internal void WheelAt(PointF p,int delta)
    {
        Mouse=p;
        if(CanUsePanel && !PointerBusy) ZoomMap(p,delta);
    }

    void HoldPack(PackCell cell,int index,bool worn=false)
    {
        if(!PauseForPanel()) return;
        panel=PanelTab.Bag;
        held=new(cell,index,worn,Mouse);
        moved=false;
    }

    void DrawDraggedGear(Gear item)
    {
        float x=Math.Clamp(Mouse.X+31,32,1408),y=Math.Clamp(Mouse.Y-40,32,778);
        Frame(Square(new(x,y),57),Ink,Mint,5,false);
        DrawGearItem(item,x,y,45);
    }

    static string GearHint(Gear item)=>item.Name+"     "+string.Join("     ",item.Affixes);

    void FieldPanel(bool active)
    {
        var u=Selected;
        Footer(535);
        Line(652,552,652,792,Sepia,2);
        fieldHint=null;
        void Tab(PanelTab tab,float x,float width,string title)
        {
            var r=new RectangleF(x,548,width,42);
            bool current=tab==panel, over=active && r.Contains(Mouse);
            if(active) Register(r,()=>SwitchTab(tab));
            if(current || over) Frame(r,current?Teal:Ink,current?Gold:Sepia,5,false);
            Mid(title,x+width/2,568,17,current?Pale:over?Gold:Quiet,true);
        }
        Tab(PanelTab.Floor,672,127,"本层地图  M");
        Tab(PanelTab.Depth,803,127,"多层总览  V");
        Tab(PanelTab.Bag,934,99,"背包  B");
        if(panel==PanelTab.Bag) Backpack(u,active);
        else
        {
            if(panel==PanelTab.Floor) DrawFloor();
            else DrawDepth();
            Mid(MapCaption,1193,569,16,Chalk,true,Sans,302);
            Button(new(1350,550,68,37),"复位",()=>SwitchTab(panel),Ink,16,active);
        }

        Button(new(24,553,43,39),"Q",()=>CycleMember(-1),Ink,17,active);
        Button(new(254,553,43,39),"E",()=>CycleMember(1),Ink,17,active);
        Mid(u.Name,160,563,23,Pale,true,Sans,175);
        Mid(u.Role,160,587,15,TeamChalk(u),true);
        for(int index=0;index<GearSlot.Count;index++)
        {
            int slot=index;
            var worn=u.Slot(slot);
            var r=SlotBox(slot);
            bool over=active && r.Contains(Mouse), target=held?.Cell.Item!=null;
            if(active) Register(r,()=>
            {
                if(worn.Item is { } piece) HoldPack(new(PackKind.Equipment,piece),slot,true);
                else SwitchTab(PanelTab.Bag);
            });
            Frame(r,over?Teal:Ink,over?Gold:target?Mint:Sepia,6,false);
            float x=r.X+r.Width/2;
            Mid(GearSlot.Title(slot),x,620,14,Quiet,true);
            if(worn.Item is { } gear)
            {
                DrawGearItem(gear,x,659,50);
                Mid(gear.Name,x,699,16,over?Gold:Chalk,true);
                if(over) fieldHint=GearHint(gear);
            }
            else Mid("拖入装备",x,669,17,Quiet,true);
        }

        var skills=Battle.Book(u);
        for(int i=0;i<skills.Count;i++)
        {
            var skill=skills[i];
            var r=new RectangleF(342+i*76,529,48,48);
            bool over=active && r.Contains(Mouse);
            Frame(Square(new(r.X+24,r.Y+24),54),Ink,over?Gold:Muted,4,false);
            SkillIcon(skill.Id,r,true);
            Mid(skill.Name,r.X+24,596,16,over?Gold:Chalk,true);
            if(over) fieldHint=skill.Name+"    "+skill.Describe(u);
        }
        if(Run.Scene!=Scene.Corridor)
        {
            void Use(float x,string icon,string label,bool enabled,Action action,string tip)
            {
                var r=new RectangleF(x,618,144,49);
                if(enabled && active) Register(r,action);
                bool over=active && r.Contains(Mouse);
                Frame(r,over && enabled?Teal:Ink,enabled?Gold:Muted,6,false);
                Token(icon,x+26,642,39);
                Mid(label,x+91,642,16,enabled?Pale:Quiet,true);
                if(over) fieldHint=tip;
            }
            Use(326,"potion",$"用药 × {Run.Bottles}",CanDrink(u),()=>Run.Drink(u),PotionHint(u));
            Use(480,"tent",$"扎营 × {Run.CampKits}  C",HasCampKit,AskCamp,CampHint);
        }
        else
        {
            Mid($"走廊   {Math.Min(Run.Position/Corridor.Span+1,Run.Road!.Length)} / {Run.Road.Length} 格",399,642,17,Chalk,true);
            Mid($"拾获   {Run.Finds} 件",555,642,17,Mint,true);
        }
        Token("coin",348,696,34);
        Text($"{Run.Loot}",374,695,19,Gold,true,false,Numbers,76);
        Text("探索回合",465,695,16,Quiet,true);
        Text(Run.TravelTurns.ToString(),556,695,turnTime==null?20:23,turnTime==null?Gold:Pale,true,false,Numbers);

        Line(25,732,623,732,Sepia,1.5f);
        bool road=Run.Scene==Scene.Corridor, danger=false;
        string note=road?RoadInstructions(out danger):Run.Note;
        string guide=road?"A / D  行走     ·     W  调查或进门     ·     Q / E  切换队员":
            "WASD  房内移动     ·     点击地图选路     ·     Q / E  切换队员";
        if(held!=null)
        {
            fieldHint=PackHint(held.Cell,u);
            guide=held.Worn?"拖到空格卸下，拖到另一件装备上互换":"拖动整理背包，右键取消";
            int cell=BagTarget(Mouse), slot=SlotTarget(Mouse);
            if(held.Cell.Item is { } gear)
            {
                if(!held.Worn) guide="拖到装备槽穿戴，或在背包内移动和互换";
                if(held.Worn && cell>=0 && Run.BagAt(cell).Kind is PackKind.Camp or PackKind.Potion)
                    guide="此格装有补给，请选择空格或另一件装备";
                else if(held.Worn && cell>=0 || !held.Worn && slot>=0)
                {
                    int max=u.Value(Stat.Hp,held.Worn?held.Index:slot,held.Worn?Run.BagAt(cell).Item:gear);
                    if(max<u.Hp) guide=$"松开后 {u.Name} 的生命将降至 {max}，换回不会回血     ·     右键取消";
                }
                if(moved) DrawDraggedGear(gear);
            }
            else if(moved)
            {
                float x=Math.Clamp(Mouse.X+31,32,1408),y=Math.Clamp(Mouse.Y-40,32,778);
                Frame(Square(new(x,y),57),Ink,Mint,5,false);
                Token(held.Cell.Kind==PackKind.Potion?"potion":"tent",x,y,47);
            }
        }
        if(movingMember!=null) guide="拖到其他队员身上交换站位    ·    右键取消";
        Mid(fieldHint??note,324,756,17,fieldHint!=null?Mint:danger?Rose:Gold,true,Sans,605);
        Mid(guide,324,787,16,Quiet,true,Sans,605);
    }

    string PotionHint(Unit u)=>Run.Scene!=Scene.Map?"回到房间后可以使用药剂":Run.Bottles==0?"药剂已用完":
        CanDrink(u)?$"为{u.Name}恢复最多 {Expedition.Cure} 点生命":$"{u.Name}的生命已满";
    string CampHint=>Run.CanCamp?$"消耗一份扎营用品，每位存活队员恢复最多 {Expedition.CampHeal} 点生命":Run.CampBlock;
}
