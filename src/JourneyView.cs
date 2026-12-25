using System.Drawing.Drawing2D;

namespace Bellfall;

internal sealed partial class Storybook
{
    void Inn()
    {
        g.DrawImageUnscaled(art["inn"],0,0);
        Resources();
        // Pale pencil lettering against the night sky.
        const string title="沉钟之下";
        Rule(305,104,168,Gold);
        Token("bell",305,96,65);
        Mid(title,307,178,89,Ink,true,Kai);
        Mid(title,305,174,89,Pale,true,Kai);
        Mid("B   E   L   L   F   A   L   L",305,239,17,Gold,true,Book);
        Line(141,239,186,238,Gold,1.5f);
        Line(424,238,469,239,Gold,1.5f);

        Footer(625);
        for (int i=0;i<Run.Team.Count;i++)
        {
            int rank=i;
            var u = Run.Team[i];
            float x=817-i*225;
            var hit=new RectangleF(x-108,327,216,417);
            bool chosenHero=swap==i, over=hit.Contains(Mouse);
            Register(hit,()=> {
                if (swap>=0) { Run.Swap(swap,rank); swap=-1; }
                else swap=rank;
            });
            if(chosenHero||over)
            {
                Oval(x,607,183,30,C(0xffeba7,186),Teal,3);
                if(chosenHero) Diamond(x,607,9,Teal);
                Stripe(x-104,633,208,111,C(0xb395c6,68),C(0xb395c6,0));
            }
            Sprite(u,x,606,215,287,over||chosenHero?9:0);
            if(i!=0) Line(x+112,651,x+112,728,Sepia,1.5f);
            Oval(x-68,665,30,30,TeamColor(u),Ink,1);
            Mid((i+1).ToString(),x-68,665,17,Cream,true,Numbers);
            Mid(u.Name,x+12,662,26,Pale,true);
            Mid(u.Role,x,703,19,TeamChalk(u),true);
        }
        Rule(480,736,343,Sepia);
        Mid(swap<0?"点击角色查看技能，再点另一位交换站位     ·     右侧为前排":
            "已选中 "+Run.Team[swap].Name+"     ·     点击另一位交换站位，或右键取消",480,767,18,Quiet);
        Line(963,649,963,780,Sepia,1.6f);
        Token("potion",1020,677,53);
        Text("行囊补给",1055,662,22,Pale,true);
        Text($"药剂回复 {Expedition.Cure} 点生命",1055,692,16,Quiet);
        bool can=Run.Purse>=Expedition.Price && Run.Bottles<Expedition.PackSize;
        Button(new(1223,650,176,55), Run.Bottles>=Expedition.PackSize?"药剂已满":
            Run.Purse<Expedition.Price?"金币不足":$"购买  ·  {Expedition.Price} 金", Run.Buy,Ink,19,can);
        Button(new(997,720,402,63),"出发探索  ›",Depart,Teal,27);

        if (swap<0)
        {
            Frame(new(1043,516,356,88),Ink,Gold);
            Token("bell",1088,560,54);
            Text("铜铃酒馆",1127,545,24,Cream,true);
            Text(Run.Victories==0?"深入树根迷宫，寻回钟舌":"钟声响过 "+Run.Victories+" 次，再探迷宫",1127,577,17,Cream);
        }
        else CharacterSheet(Run.Team[swap]);
    }

    void CharacterSheet(Unit unit)
    {
        Paper(new(982,103,438,496));
        Portrait(unit,1048,174,80,TeamColor(unit));
        Text(unit.Name,1108,141,29,Ink,true);
        Text($"{unit.Role}    生命 {unit.MaxHp}",1108,176,19,Muted);
        Text($"精准 {unit.Accuracy}%    闪避 {unit.Dodge}%",1108,207,17,Teal,true);
        Button(new(1288,123,111,42),"属性  I",OpenGear,Teal,16);
        Rule(1200,235,170,Sepia);
        int i=0;
        foreach (var skill in Battle.Book(unit))
        {
            float y=278+79*i++;
            SkillArt.Draw(g,skill.Id,new(1010,y-26,56,56),true);
            Text(skill.Name,1083,y-14,21,Ink,true);
            Text(skill.Describe(unit),1083,y+14,16,Muted,false,false,Sans,310);
        }
    }
}
