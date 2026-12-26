namespace Bellfall;

internal sealed partial class Storybook
{
    bool tavernOpen;

    // The town is a quiet landing screen. Its services only appear on request.
    void Inn()
    {
        g.DrawImageUnscaled(art["inn"],0,0);
        Register(new(0,0,1440,810),()=>tavernOpen=!tavernOpen);
        if(!tavernOpen || gearMember!=null) return;

        var board=new RectangleF(114,113,528,587);
        Register(board,()=>{});
        Frame(board,C(0x272432,244),Gold,15);
        Token("bell",182,177,65);
        Text("铜铃酒馆",235,174,40,Cream,true,false,Kai);
        Button(new(540,146,73,46),"关闭",()=>tavernOpen=false,Ink,17);
        Rule(378,227,213,Sepia);
        Token("coin",185,276,43);
        Text($"{Run.Purse} 金币",222,276,21,Gold,true);
        Token("potion",407,276,46);
        Text($"药剂  {Run.Bottles} / {Expedition.PackSize}",445,276,19,Chalk,true);
        bool can=Run.Purse>=Expedition.Price && Run.Bottles<Expedition.PackSize;
        Button(new(154,327,216,57),Run.Bottles>=Expedition.PackSize?"药剂已满":
            Run.Purse<Expedition.Price?"金币不足":$"买药  ·  {Expedition.Price} 金",Run.Buy,Ink,19,can);
        Button(new(386,327,216,57),"仓库与配装    I",OpenGear,Ink,19);
        Rule(378,427,213,Sepia);
        if(Run.Trips>0)
        {
            Mid(Run.Outcome,378,471,25,Gold,true,Kai,440);
            Mid($"上次探索 {Run.Visited.Count} 间房   ·   胜利 {Run.Wins} 场   ·   入库 {Run.GearBroughtHome} 件",378,515,17,Quiet);
        }
        else
        {
            Mid("沉钟之下",378,471,30,Gold,true,Kai);
            Mid("进入树根迷宫，寻回失落的钟舌",378,514,18,Quiet);
        }
        Button(new(154,569,448,66),"出发探索    ›",Depart,Teal,24);
        Mid("回车直接出发    ·    进入房间后可拖动角色换位",378,663,16,Quiet);
    }
}
