namespace Bellfall;

internal sealed partial class Storybook
{
    void Backpack(Unit u,bool active)
    {
        var area=new RectangleF(719,507,537,289);
        Box(area,C(0x211f2c));
        Text("随身行囊",744,540,24,Cream,true,false,Kai);
        Text($"药剂  {Run.Bottles} / {Expedition.PackSize}",1122,541,16,Quiet,true);
        string info="选中一位队员，再点击药剂为其恢复生命";
        string tip=Run.CanCamp?"非战斗时可在任意房间扎营":Run.CampBlock;
        void Item(int index,string icon,string title,string count,Action? use,string detail)
        {
            int x=798+index*126;
            var r=new RectangleF(x-53,570,106,103);
            bool over=active && r.Contains(Mouse);
            if(active && use!=null) Register(r,use);
            Frame(r,over?Teal:Ink,over?Gold:use!=null?Mint:Sepia,5,false);
            Token(icon,x,617,77);
            if(count!="")
            {
                Oval(x+33,654,35,28,Ink);
                Mid(count,x+33,653,16,Gold,true);
            }
            Mid(title,x,697,17,over?Gold:Chalk,true);
            if(over) info=detail;
        }
        Item(0,"potion","药剂",Run.Bottles.ToString(),CanDrink(u)?()=>Run.Drink(u):null,
            Run.Bottles==0?"药剂已用完":CanDrink(u)?$"为{u.Name}恢复最多 {Expedition.Cure} 点生命":$"{u.Name}的生命已满");
        Item(1,"tent","扎营用品",Run.CampKits.ToString(),HasCampKit?AskCamp:null,
            $"消耗一份，存活队员各恢复最多 {Expedition.CampHeal} 点生命");
        Item(2,"coin","战利品",Run.Loot.ToString(),null,"回到酒馆时结算本趟取得的金币");
        if(Run.HasClapper) Item(3,"bell","钟舌","",null,"已寻回钟舌，可以返回酒馆了");
        else if(Run.HasKey) Item(3,"key","铜钥匙","",null,"开启沉钟祭坛的大门");
        else
        {
            Frame(new(1123,570,106,103),Ink,Muted,5,false);
            Mid("?",1176,619,40,Sepia,true,Book);
            Mid("任务物品",1176,697,17,Sepia,true);
        }
        Line(742,721,1233,721,Muted,1.5f);
        Mid(info,987,745,17,Pale,true,Sans,490);
        Mid(tip,987,775,16,Run.CanCamp?Mint:Quiet);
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
            bool enabled=c.Reward!=Reward.Potion||Run.Bottles<Expedition.PackSize;
            int x=394+index*350;
            Button(new(x,493,302,66),$"{index+1}    {c.Label}",()=>Run.Choose(index),index==0?Teal:Muted,23,enabled);
            Mid(effect,x+151,596,18,enabled?Gold:Quiet,true);
        }
        Option(0,evt.First);
        Option(1,evt.Second);
    }
}
