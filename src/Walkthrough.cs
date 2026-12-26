using System.Drawing.Imaging;

namespace Bellfall;

// Offscreen smoke test of the actual renderer, input hit regions and game loop.
internal static class Walkthrough
{
    public static int Run(string folder)
    {
        Directory.CreateDirectory(folder);
        string log=Path.Combine(folder,"verification.txt");
        try
        {
            long now=0;
            using var ui=new Storybook(()=>now,seed:0);
            var game=ui.Run;
            void Elapse(int ms) { now+=ms; ui.Tick(); }
            void Shot(string name)
            {
                ui.Mouse=new(-5,-5);
                ui.Draw().Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
            }
            void Check(bool b,string s)
            {
                if(!b) throw new InvalidOperationException(s);
                File.AppendAllText(log,"OK  "+s+Environment.NewLine);
            }
            void Click(int x,int y)=>ui.Click(new(x,y));
            void StartWalk(int next,bool full=false)
            {
                ui.Click(Storybook.RoomCenter(next,full));
                Check(game.Scene==Scene.Corridor && game.Destination==next,
                    (full?"大地图":"小地图")+"选路至"+Expedition.Rooms[next].Title);
            }
            void Room(int next,bool full=false)
            {
                int from=game.Here;
                StartWalk(next,full);
                FinishRoad();
                Check(game.Scene!=Scene.Corridor && game.Here==next && game.Traversed(from,next),
                    "走廊抵达"+game.Place.Title);
            }
            void FinishRoad()
            {
                var road=game.Road!;
                int turns=game.TravelTurns;
                ui.Key(Keys.D);
                Elapse(Storybook.ForwardMs*road.Length+500);
                ui.Release(Keys.D);
                Check(game.Scene==Scene.Corridor && game.Position==road.End && game.TravelTurns==turns+road.Length,
                    "长按可经过路上物件，每个地图小格结算一次，门前等候");
                ui.Key(Keys.W);
            }
            void FirstChoice(int next)
            {
                Room(next);
                Check(game.Scene==Scene.Event && !game.Visited.Contains(next),"等待奇遇选择："+game.Place.Title);
                if(next==3) Shot("event");
                ui.Key(Keys.D1);
                Check(game.Scene==Scene.Map && game.Visited.Contains(next),"完成奇遇："+game.Place.Title);
            }
            var shots=new HashSet<string>();
            void Win()
            {
                var f=game.Fight!;
                for(int turns=0;turns<90 && game.Scene==Scene.Fight;turns++)
                {
                    if(f.LastAction is { } action)
                    {
                        string shot=action.Id is "storm" or "dive" ? action.Id :
                            action.Impacts.Any(i=>i.Contact==Contact.Dodge) ? "dodge" : "";
                        if(shot.Length>0 && shots.Add(shot))
                        {
                            now+=446;
                            Shot(shot);
                        }
                    }
                    if(ui.Tick(true)) continue;
                    var i=Enumerable.Range(0,4).First(k=>f.CanUse(k) && !f.Skills[k].Friendly);
                    ui.Key(Keys.D1+i);
                    int pos=f.Foes.Where(u=>u.Alive).ToList().FindIndex(u=>f.CanTarget(i,u));
                    Click(858+224*pos,405);
                }
                Check(game.Scene==Scene.Spoils,"胜利结算");
            }
            File.WriteAllText(log,"Bellfall 0.4.1"+Environment.NewLine);
            using (var window=new GameWindow())
            {
                window.ClientSize=new Size(1024,660);
                using var preview=new Bitmap(window.Width,window.Height);
                window.DrawToBitmap(preview,window.ClientRectangle);
                var center=preview.GetPixel(512,330);
                Check(center.A==255 && center!=window.BackColor,"窗口缩放绘制");
            }
            Check(game.Team.Single(u=>u.Kind=="knight").Name=="玩家","剑盾士名称为玩家");
            Shot("inn");
            Click(817,538); Shot("formation");
            Click(636,544);
            Check(game.Team[0].Kind=="dragon","交换前排");
            Click(817,538); Click(636,544);
            Click(1289,685);
            Check(game.Purse==33 && game.Bottles==3,"药剂交易");
            Click(1120,743);
            Check(game.Scene==Scene.Map,"据点进入迷宫");
            Check(game.CampKits==1 && !game.Known(15),"入场获得扎营用品，远处房间尚未侦察");
            Shot("map");
            Click(284,751); ui.Key(Keys.Enter);
            Check(game.CampKits==1 && game.Scene==Scene.Map,"入口全队满血，查看扎营不会浪费用品");
            ui.Key(Keys.Escape);
            StartWalk(1);
            const int forward=Storybook.ForwardMs, backward=Storybook.BackwardMs, tile=Corridor.Span;
            Elapse(5000);
            Check(game.Position==0 && game.TravelTurns==0,"走廊静止不消耗回合");
            Shot("entrance");
            Click(191,293);
            Check(game.Scene==Scene.Corridor && game.Position==0,"入口前点队尾角色不会误触返回门");
            Click(686,293);
            ui.Key(Keys.Right);
            now+=forward/10;
            ui.Release(Keys.Right);
            Elapse(5000);
            Check(game.Position==tile/10 && game.TravelTurns==0,"两帧间短按只移动实际按住的距离，松手后不补步");
            ui.Key(Keys.W); ui.Key(Keys.S); ui.Key(Keys.Up);
            Elapse(900);
            Check(game.Position==tile/10 && game.Scene==Scene.Corridor,"W 和上键只用于交互，纵向键不带动队伍");
            ui.Key(Keys.D);
            Elapse(forward*4/10);
            Check(game.Position==tile/2 && game.TravelTurns==0,"半格位置保留，未提前结算");
            Shot("walking");
            ui.Key(Keys.A);
            Elapse(backward/4);
            Check(game.Position==tile/4 && game.TravelTurns==0,"格内立即后退，不会先走完整格");
            ui.Release(Keys.A);
            Elapse(forward/4);
            ui.StopTravel();
            Elapse(3500);
            Check(game.Position==tile/2 && game.TravelTurns==0,"松开反向键恢复原方向，失焦停在原地");
            ui.Key(Keys.I);
            ui.Key(Keys.D); Elapse(forward); ui.Release(Keys.D);
            ui.Key(Keys.Escape);
            Check(game.Position==tile/2 && game.TravelTurns==0,"半途查看装备不会移动或结算");
            Click(1330,346);
            Elapse(forward/2);
            Check(game.Position==tile && game.TravelTurns==1,"按住场景前方，跨完一个地图小格后结算");
            Elapse(forward/2);
            ui.Release(Keys.LButton);
            Check(game.Position==Corridor.Center(1) && game.Nearby==Feature.Lantern && game.TravelTurns==1,"松手停在提灯旁");
            Shot("hallway");
            ui.Key(Keys.M);
            Shot("passage-map");
            ui.Key(Keys.W); Click(720,395); ui.Key(Keys.A); Elapse(backward);
            ui.Key(Keys.Escape);
            Check(game.Position==Corridor.Center(1) && game.LightTurns==0 && game.Destination==1,
                "走廊大地图只读，不会切换路线或调查物件");
            Click(1083,346); ui.Release(Keys.LButton);
            Check(game.LightTurns==4 && game.TravelTurns==1,"点击场景中的提灯，调查本身不消耗回合");
            Shot("lantern");
            ui.Key(Keys.Space); ui.Key(Keys.Enter);
            Check(game.Position==Corridor.Center(1) && game.TravelTurns==1,"已用物件不可重复领取，空格和回车不跳过道路");
            ui.Key(Keys.D);
            Elapse(forward*2);
            ui.Release(Keys.D);
            Check(game.Position==Corridor.Center(3) && game.Finds==0 && game.TravelTurns==3 && game.LightTurns==2,
                "持续前进经过行囊，既不截停也不自动搜取");
            Click(61,333);
            Elapse(backward);
            ui.Release(Keys.LButton);
            Elapse(3000);
            Check(game.Position==Corridor.Center(2) && game.Nearby==Feature.Satchel && game.TravelTurns==4 && game.LightTurns==1,
                "按住队伍后方，从下一格中央退一格回到行囊，灯火扣一回合");
            Shot("satchel");
            ui.Key(Keys.D);
            Elapse(forward*2);
            ui.Release(Keys.D);
            Check(game.Position==game.Road!.End && game.Scene==Scene.Corridor && game.TravelTurns==6 && !game.Traversed(0,1),
                "到达目标门不自动进入或提前触发遭遇");
            Shot("door");
            ui.Key(Keys.A);
            Elapse(backward*4);
            ui.Release(Keys.A);
            Check(game.Position==0 && game.Scene==Scene.Corridor && game.TravelTurns==10 && game.LightTurns==0,
                "完整后退也按四格结算，退到来路等候交互");
            Click(157,125); ui.Release(Keys.LButton);
            Check(game.Scene==Scene.Map && game.Destination<0 && game.Here==0 &&
                !game.Traversed(0,1) && game.Visited.Count==1,"点击起点门折返门厅");
            Room(1); Shot("battle");
            Check(game.Scene==Scene.Fight && game.Fight!=null,"战斗房间触发遭遇");
            var firstBattle=game.Fight!;
            Click(491,681); Shot("bash");
            Click(850,403);
            Elapse(280); Shot("windup");
            Elapse(161); Shot("impact");
            var contact=firstBattle.LastAction!.Impacts[0].Contact;
            int dealt=-firstBattle.LastAction.Impacts[0].HpChange;
            Check(game.Team[0].Shield==5 && firstBattle.Foes[0].Hp==firstBattle.Foes[0].MaxHp-dealt &&
                (contact==Contact.Dodge?dealt==0:dealt is >=4 and <=9),
                "盾击按命中结果结算并增加自身护盾");
            ui.Tick(true); Elapse(435); Shot("bite"); ui.Tick(true);
            Check(firstBattle.Current?.Kind=="dragon","剑盾士使用盾击后敌人行动");
            ui.Key(Keys.C);
            Check(game.Scene==Scene.Fight && game.CampKits==1 && firstBattle.Current?.Kind=="dragon",
                "战斗中按 C 不消耗扎营用品或行动");
            Click(484,683); Shot("dragon");
            Win(); Shot("spoils");
            Click(654,553);
            Check(game.CanCamp,"战斗后可扎营");
            var hp=game.Team.Select(u=>u.Hp).ToArray();
            ui.Key(Keys.B); Shot("bag");
            Click(910,625); Shot("camp");
            ui.Key(Keys.Escape);
            Check(game.CampKits==1 && hp.SequenceEqual(game.Team.Select(u=>u.Hp)),
                "取消扎营保留用品和原生命值");
            Click(910,625); ui.Key(Keys.Enter);
            Check(game.CampKits==0 && game.Team.Select((u,i)=>u.Hp==
                (hp[i]>0?Math.Min(hp[i]+Expedition.CampHeal,u.MaxHp):0)).All(v=>v),
                "确认扎营消耗一份用品，按生命上限治疗所有存活队员");
            ui.Key(Keys.B);
            // Take the workshop supplies along to test camping after the final fight.
            ui.Key(Keys.S);
            Check(game.Scene==Scene.Corridor && game.Destination==0,"方向键位折返门厅");
            FinishRoad();
            Check(game.Scene==Scene.Map && game.Here==0,"手动折返门厅");
            Click(830,687);
            Check(game.Scene==Scene.Corridor && game.Destination==2,"点击相邻走廊前进");
            FinishRoad();
            Room(6); Click(885,523);
            Check(game.Scene==Scene.Map && game.CampKits==1,"工坊奇遇补充一份扎营用品");
            Room(2); Room(0); Room(1);
            Check(game.Scene==Scene.Map && game.Wins==1,"回访已清场房间不会重打");
            FirstChoice(3);
            FirstChoice(5);
            Check(game.HasKey && Enumerable.Range(0,Expedition.Rooms.Length).All(game.Known),
                "守钟人小屋取得铜钥匙和地牢图");
            ui.Key(Keys.M); Shot("floorplan");
            Room(7,full:true); Win();
            ui.Key(Keys.Enter); Room(9);
            Check(game.Scene==Scene.Map && game.Visited.Contains(9),"宝藏房自动结算");
            FirstChoice(12);
            Shot("route");
            Room(11); Shot("boss");
            Win(); Click(586,555);
            Check(shots.IsSupersetOf(["dive","storm","dodge"]),"验证俯冲、风暴与闪避画面");
            Check(game.Scene==Scene.Map && game.Here==11 && game.HasClapper && game.Victories==1,
                "战胜首领后可留在祭坛");
            int beforeCamp=game.Team.Sum(u=>u.Hp);
            ui.Key(Keys.C); Shot("altar-camp"); Click(875,609);
            Check(game.Here==11 && game.CampKits==0 && game.Team.Sum(u=>u.Hp)>beforeCamp,
                "首领房扎营治疗并消耗备用营具");
            int loot=game.Loot,purse=game.Purse;
            ui.Key(Keys.Escape); ui.Key(Keys.Enter);
            Check(game.Scene==Scene.Home && loot>0 && game.Loot==loot && game.Purse==purse+loot,
                "携钟舌和完整战利品返回酒馆");
            Shot("home");
            ui.Key(Keys.Enter);
            Check(game.Scene==Scene.Inn && game.Victories==1,"通关返回据点");
            ui.Key(Keys.Enter);
            Check(game.CampKits==1 && !game.HasKey && !game.HasClapper && !game.Known(15),
                "再次出发重置补给、钥匙和侦察进度");
            Room(2); Room(0); Room(1);
            Click(1311,40); Shot("retreat"); ui.Key(Keys.Enter);
            Check(game.Scene==Scene.Home && game.Loot==10,"战中撤退");
            ui.Key(Keys.Enter); ui.Key(Keys.Enter);
            game.Team[0].Hp=1;
            Room(1);
            for(int turns=0;turns<120 && game.Scene==Scene.Fight;turns++)
            {
                if(ui.Tick(true)) continue;
                ui.Key(Keys.D4);
                if(game.Fight!.Current!.Kind!="knight") ui.Key(Keys.D6);
                int rank=game.Team.Where(u=>u.Alive).ToList().IndexOf(game.Fight.Current);
                Click(645-181*rank,405);
            }
            Check(game.Scene==Scene.Defeat,"主角阵亡");
            Shot("defeat");
            ui.Key(Keys.Enter);
            Check(ui.Run.Scene==Scene.Inn && ui.Run.Trips==0,"开启新局");
            VerifyActions(folder,Check);
            VerifyGear(folder,Check);
            VerifyLongRoad(folder,Check);
            return 0;
        }
        catch(Exception e) { File.AppendAllText(log,e.ToString()); return 1; }
    }

    static void VerifyLongRoad(string folder,Action<bool,string> check)
    {
        long now=0;
        using var ui=new Storybook(()=>now,seed:0);
        var game=ui.Run;
        void Elapse(int ms) { now+=ms; ui.Tick(); }
        void Shot(string name) => ui.Draw().Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
        ui.Key(Keys.Enter);
        // Isolate the two-section passage from the intervening room encounters.
        game.Visited.UnionWith([2,6,14]);
        foreach(int next in new[]{2,6,14})
        {
            game.Walk(next);
            game.MoveBy(game.Road!.End);
            game.Interact();
        }
        int turns=game.TravelTurns;
        ui.Key(Keys.D); ui.Release(Keys.D);
        Elapse(2000);
        check(game.Here==14 && game.Destination==15 && game.Road?.Length==8 && game.Position==0,
            "向右选择封存库，选房动作不会沿着八格长廊自动行走");
        game.Team[0].Poison=3;
        game.Team[1].Bleed=2;
        ui.Key(Keys.D); Elapse(Storybook.ForwardMs+130);
        Shot("travel-effects");
        check(game.TravelTurns==turns+1 && game.Team[0].Poison==2 && game.Team[1].Bleed==1,
            "横向长廊小格与中毒、流血计时同步");
        Elapse(Storybook.ForwardMs/2-130);
        ui.Key(Keys.W);
        check(game.LightTurns==4 && game.Position==Corridor.Center(1),"按住前进时也能用 W 点亮经过的提灯");
        Elapse(Storybook.ForwardMs);
        ui.Key(Keys.M);
        Elapse(Storybook.ForwardMs*3);
        ui.Key(Keys.M);
        Elapse(Storybook.ForwardMs);
        ui.Release(Keys.D);
        check(game.Position==Corridor.Center(2) && game.TravelTurns==turns+2 && game.Nearby==Feature.Satchel,
            "移动中展开地图原地暂停，收起后等待新的方向输入");
        ui.Key(Keys.W);
        ui.Key(Keys.D); Elapse(Storybook.ForwardMs*3+400);
        ui.Release(Keys.D);
        Shot("long-hall");
        ui.Key(Keys.M); Shot("long-map"); ui.Key(Keys.M);
        check(game.Position==Corridor.Center(5)+1200 && game.TravelTurns==turns+5 && game.LightTurns==0 &&
            game.Finds==1 && !game.CellAt(5).Used && !game.CellAt(6).Seen,
            "单帧经过多格逐格结算，长廊后半段独立保留物件和侦察记录");
        ui.Key(Keys.D); Elapse(Storybook.ForwardMs*4);
        ui.Release(Keys.D);
        check(game.Position==game.Road!.End && game.TravelTurns==turns+8 && game.Here==14 && game.Finds==1,
            "八个地图小格恰好消耗八回合，不自动领取宝藏");
        ui.Key(Keys.W);
        check(game.Here==15 && game.Traversed(14,15) && game.Finds==2,"W 开门才发放封存库奖励");
        ui.Key(Keys.A); ui.Release(Keys.A);
        ui.Key(Keys.D); Elapse(Storybook.ForwardMs*3/2); ui.Release(Keys.D);
        check(game.Here==15 && game.Destination==14 && game.Nearby==Feature.Satchel && game.CellAt(5).Used,
            "地图向左选原路，场景仍向右前进，路格、物件与调查记录反向对应");
    }

    static void VerifyGear(string folder,Action<bool,string> check)
    {
        long now=0;
        using var ui=new Storybook(()=>now,seed:0);
        var game=ui.Run;
        var first=game.Team[0];var second=game.Team[1];
        void Click(int x,int y) { ui.Click(new(x,y)); ui.Release(Keys.LButton); }
        void Shot(string name,int x=-1,int y=-1)
        {
            ui.Mouse=new(x,y);
            ui.Draw().Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
        }
        void Forward(int ms)
        {
            ui.Key(Keys.D); now+=ms; ui.Tick(); ui.Release(Keys.D);
        }
        Click(980,48);
        Shot("equipment",1080,263);
        Click(1090,265);
        check(first.Accuracy==88 && first.Slot(0).Item?.Name=="破阵重刃","酒馆更换武器，增伤和精准惩罚同时生效");
        Click(560,552);
        Click(1040,357);
        check(first.MaxHp==41 && first.Hp==41,"饰品二穿戴琥珀吊坠");
        Shot("charms",1090,453);
        ui.Key(Keys.I);
        ui.Key(Keys.Enter);
        var original=first.Slot(0); var peer=second.Slot(0);
        ui.Key(Keys.A);
        Forward(Storybook.ForwardMs*5/2); ui.Key(Keys.W);
        check(game.Finds==1 && game.Position==Corridor.Center(2),"主动调查走廊行囊获得首件装备");
        ui.Key(Keys.I);
        Shot("field-gear",1033,265);
        Click(1033,265);
        check(first.Slot(2).Temporary!=null && first.MaxHp==38,"途中使用拾取饰品");
        Click(604,264);Click(1226,177);
        Shot("exchange",1156,261);
        Click(1156,261);
        check(first.Slot(0)==peer && second.Slot(0)==original,"队员在走廊互换武器");
        ui.Key(Keys.Escape);
        Forward(Storybook.ForwardMs*2); Click(1210,224);
        check(game.Scene==Scene.Map && game.Finds==2,"宝藏房装备进入本趟物品栏");
        ui.Key(Keys.Escape);ui.Key(Keys.Enter);ui.Key(Keys.Enter);
        check(game.Scene==Scene.Inn && first.Slot(0)==original && second.Slot(0)==peer &&
            first.Slot(2).Temporary==null && game.AvailableGear().Any(g=>g.Name=="余烬之戒"),
            "回酒馆恢复出发配置，拾取装备入库");
        ui.Key(Keys.Enter);ui.Key(Keys.W);Forward(Storybook.ForwardMs*4);ui.Key(Keys.W);
        ui.Key(Keys.I);
        var acting=game.Fight!.Current;
        Shot("combat-stats");
        Click(1060,263);ui.Key(Keys.D2);ui.Key(Keys.Escape);
        check(game.Scene==Scene.Fight && game.Fight.Current==acting && first.Slot(0)==original,
            "战斗中查看属性不改变装备或消耗行动");
    }

    static void VerifyActions(string folder,Action<bool,string> check)
    {
        long clock=0;
        using var ui=new Storybook(()=>clock,seed:0);
        var game=ui.Run;
        ui.Key(Keys.Enter);
        game.Walk(1);
        game.MoveBy(game.Road!.End);
        game.Interact();
        var battle=game.Fight!;
        var drawn=new HashSet<string>();
        void Render()
        {
            var action=battle.LastAction!;
            clock+=240;
            ui.Draw();
            clock+=197;
            var frame=ui.Draw();
            if(drawn.Add(action.Id))
                frame.Save(Path.Combine(folder,"action-"+action.Id+".png"),ImageFormat.Png);
        }
        // Use all four skill slots from the original ranks, then guard and swap.
        for(int turn=0;turn<20;turn++)
        {
            var actor=battle.Current!;
            foreach(var u in battle.Party.Concat(battle.Foes))
            {
                u.Hp=u.MaxHp-(u.Hero?3:0);
                u.Accuracy=130;
                u.ClearEffects();
            }
            int slot=turn<16?turn/4:turn<19?5:4;
            var skill=battle.Skills[slot];
            var line=skill.Friendly?battle.Party:battle.Foes;
            int rank=line.FindIndex(u=>battle.CanTarget(slot,u));
            if(rank<0) throw new InvalidOperationException($"无测试目标 {actor.Name}/{skill.Id}");
            ui.Key(Keys.D1+slot);
            ui.Click(new(skill.Friendly?645-181*rank:858+224*rank,400));
            if(battle.LastAction?.Id!=skill.Id) throw new InvalidOperationException("指令未生效 "+skill.Id);
            Render();
            ui.Tick(true);
            if(battle.LastAction.Actor.Hero) continue;
            Render();
            ui.Tick(true);
        }
        check(drawn.Count==21,"绘制全部 18 项我方指令及三种普通敌人攻击的出手与接触帧");
    }
}
