namespace Bellfall;

internal sealed partial class Storybook
{
    const int BagColumns=10;
    internal static PointF BagCenter(int i)=>new(MapArea.X+40+74*(i%BagColumns),MapArea.Y+51+97*(i/BagColumns));
    static RectangleF BagBox(int i)
    {
        var center=BagCenter(i);
        return new(center.X-34,center.Y-46,68,92);
    }

    static int BagTarget(PointF p)
    {
        for(int i=0;i<Expedition.BagCapacity;i++) if(BagBox(i).Contains(p)) return i;
        return -1;
    }

    string PackHint(PackCell cell,Unit u)=>cell.Kind switch
    {
        PackKind.Potion=>PotionHint(u),
        PackKind.Camp=>CampHint,
        PackKind.Equipment=>GearHint(cell.Item!),
        _=>""
    };

    void Backpack(Unit u,bool active)
    {
        int used=Run.BagUsed;
        Text($"已用  {used} / {Expedition.BagCapacity}",1055,569,17,used==Expedition.BagCapacity?Rose:Gold,true);
        if(Run.HasClapper || Run.HasKey)
        {
            Token(Run.HasClapper?"bell":"key",1212,568,31);
            Text(Run.HasClapper?"钟舌":"铜钥匙",1233,569,15,Cream,true);
        }
        Text(Run.StoredFinds>0?$"待入库 {Run.StoredFinds}":"拖动整理",1320,569,15,Run.StoredFinds>0?Gold:Quiet,true,false,Sans,98);
        Box(MapArea,C(0x201e2b));
        for(int i=0;i<Expedition.BagCapacity;i++)
        {
            int index=i;
            var r=BagBox(i);
            var p=BagCenter(i);
            var cell=Run.BagAt(i);
            bool over=active && r.Contains(Mouse);
            bool source=held is {Worn:false} && held.Index==i;
            bool blocked=held is {Worn:true} && cell.Kind is PackKind.Potion or PackKind.Camp;
            bool empty=cell.Kind==PackKind.Empty;
            bool valid=over && held!=null && !blocked && !source;
            Color edge=source?Gold:over && blocked?Rose:valid?Mint:over?Gold:empty?C(0x504859):Sepia;
            Color fill=valid?Teal:source?C(0x55453f):over?C(0x403849):empty?C(0x292634):C(0x393646);
            Frame(r,fill,edge,6,false);
            if(empty)
            {
                Diamond(p.X,p.Y,3.5f,valid?Mint:C(0x514c5e));
                continue;
            }
            if(active) Register(r,()=>HoldPack(cell,index));
            if(over) fieldHint=PackHint(cell,u);
            string name;
            if(cell.Item is { } item)
            {
                DrawGearItem(item,p.X,p.Y-10,46);
                name=item.Name;
            }
            else
            {
                bool potion=cell.Kind==PackKind.Potion;
                Token(potion?"potion":"tent",p.X-2,p.Y-12,53);
                name=potion?"药剂":"营具";
                Oval(p.X+19,p.Y+5,23,21,Ink,Gold);
                Mid((potion?Run.Bottles:Run.CampKits).ToString(),p.X+19,p.Y+5,14,Pale,true,Numbers);
            }
            Mid(name,p.X,p.Y+27,15,over?Gold:Chalk,true,Sans,61);
        }
    }

    void CampDialog()
    {
        Shade();
        Frame(new(370,148,700,512),Ink,Gold,15);
        Token("camp",720,220,110);
        Mid("在"+Run.Place.Title+"扎营？",720,303,34,Cream,true,Kai);
        Mid($"消耗 1 份扎营用品，每位存活队员恢复最多 {Expedition.CampHeal} 点生命",720,355,19,Quiet);
        Rule(720,395,274,Sepia);
        for(int i=0;i<Run.Team.Count;i++)
        {
            var u=Run.Team[i];
            int x=482+i*159;
            Portrait(u,x,452,73,TeamChalk(u));
            Mid(u.Name,x,515,18,Chalk,true);
            int end=Math.Min(u.MaxHp,u.Hp+Expedition.CampHeal);
            Mid(!u.Alive?"阵亡":end==u.Hp?"已满":$"{u.Hp}  →  {end}",x,548,18,
                u.Alive&&end>u.Hp?Mint:Quiet,true);
        }
        Button(new(439,584,262,52),"取消",()=>campPrompt=false,Muted,20);
        Button(new(739,584,262,52),Run.CanCamp?"确认扎营":Run.CampBlock,PitchCamp,Teal,20,Run.CanCamp);
    }

    void EncounterChoice(Encounter evt)
    {
        Shade();
        Frame(new(332,157,776,496),Ink,Gold,16);
        Token(evt.First.Reward==Reward.Survey?"key":Run.Here==3?"spring":"event",720,236,106);
        Mid(Run.Place.Title,720,318,40,Cream,true,Kai);
        Rule(720,367,265,Sepia);
        Mid(evt.Story,720,417,21,Chalk,false,Sans,695);
        if(!Run.CanTake(evt.First) && !Run.CanTake(evt.Second))
        {
            Button(new(523,493,394,66),"背包已满，留下补给",()=>Run.Choose(0),Teal,22);
            return;
        }
        void Option(int index, Choice c)
        {
            string effect=c.Reward switch
            {
                Reward.Survey=>"揭示所有房间",
                Reward.Heal=>$"全队各恢复最多 {c.Amount} 点生命",
                Reward.Potion=>Run.Bottles>=Expedition.PackSize?"药剂已满":$"药剂 +{c.Amount}",
                Reward.Kit=>$"扎营用品 +{c.Amount}",
                _=>$"金币 +{c.Amount}"
            };
            bool enabled=Run.CanTake(c);
            if(!enabled && effect!="药剂已满") effect="背包已满";
            int x=394+index*350;
            Button(new(x,493,302,66),$"{index+1}    {c.Label}",()=>Run.Choose(index),index==0?Teal:Muted,23,enabled);
            Mid(effect,x+151,596,18,enabled?Gold:Quiet,true);
        }
        Option(0,evt.First);
        Option(1,evt.Second);
    }
}
