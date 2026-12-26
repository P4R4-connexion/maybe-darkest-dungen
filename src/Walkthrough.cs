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
            void Settle()
            {
                if(!ui.Transitioning) throw new InvalidOperationException("场景切换缺少过场");
                Elapse(Storybook.TransitionMs);
            }
            void StartWalk(int next)
            {
                SelectRoute(ui,next); Settle();
                Check(game.Scene==Scene.Corridor && game.Destination==next,"本层地图选路至"+Expedition.Rooms[next].Title);
            }
            void Room(int next)
            {
                int from=game.Here;
                StartWalk(next);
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
                ui.Key(Keys.W); Settle();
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
            File.WriteAllText(log,"Bellfall 0.6.1"+Environment.NewLine);
            using (var window=new GameWindow())
            {
                window.ClientSize=new Size(1024,660);
                using var preview=new Bitmap(window.Width,window.Height);
                window.DrawToBitmap(preview,window.ClientRectangle);
                var center=preview.GetPixel(512,330);
                Check(center.A==255 && center!=window.BackColor,"窗口缩放绘制");
                window.CheckScaledInput(Check);
            }
            Check(game.Team.Count==0 && game.Roster.Single(u=>u.Kind=="knight").Name=="玩家","城镇中保留名册，没有冒险队形");
            Shot("inn");
            using var townFrame=(Bitmap)ui.Draw().Clone();
            Click(1050,530); Shot("tavern");
            Click(254,354);
            Check(game.Purse==33 && game.Bottles==3,"药剂交易");
            Click(372,599);
            Check(game.Scene==Scene.Map && game.Team.Count==4,"出发后从名册建立本趟队伍");
            void SwapFront()
            {
                ui.Click(new(735,339)); ui.DragPointer(new(559,340)); ui.EndPointer(ui.Mouse);
            }
            SwapFront(); Shot("formation");
            Check(game.Team[0].Kind=="dragon" && game.Roster[0].Kind=="knight" && game.TravelTurns==0,
                "房内拖动队员交换站位，不更改名册或推进回合");
            SwapFront();
            ui.Click(new(735,339)); ui.EndPointer(ui.Mouse);
            Check(game.CampKits==1 && !game.Known(10),"入场获得扎营用品，远处普通房间尚未侦察");
            Shot("map");
            Click(532,641); ui.Key(Keys.Enter);
            Check(game.CampKits==1 && game.Scene==Scene.Map,"入口全队满血，查看扎营不会浪费用品");
            ui.Key(Keys.Escape);
            VerifyRoomControls(ui,Elapse,Check,Shot);
            StartWalk(1);
            const int forward=Storybook.ForwardMs, backward=Storybook.BackwardMs, tile=Corridor.Span;
            Elapse(5000);
            Check(game.Position==0 && game.TravelTurns==0,"走廊静止不消耗回合");
            Shot("entrance");
            Click(191,293);
            Check(game.Scene==Scene.Corridor && game.Position==0,"入口前点队尾角色不会误触返回门");
            Check(ui.Selected==game.Team[3],"走廊点选队员");
            ui.Key(Keys.E);
            Check(ui.Selected==game.Team[0] && game.Position==0 && game.Scene==Scene.Corridor,"E 切人不触发来路门");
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
            SelectRoute(ui,4);
            ui.Key(Keys.E); ui.Key(Keys.Q);
            Click(870,569); Click(992,569); Click(740,569);
            Check(game.Position==Corridor.Center(1) && game.LightTurns==0 && game.Destination==1,
                "沿途点图、切标签和切人不改路线，不调查物件");
            Click(1083,346); ui.Release(Keys.LButton);
            Check(game.LightTurns==4 && game.TravelTurns==1,"点击场景中的提灯，调查本身不消耗回合");
            Shot("lantern");
            RenderBenchmark.VerifyCache(ui);
            Check(true,"提灯拾取后小地图与完整重绘像素一致");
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
            Click(157,125); ui.Release(Keys.LButton); Settle();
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
            void ClickCamp() { ui.Click(Storybook.BagCenter(1)); ui.EndPointer(ui.Mouse); }
            ClickCamp(); Shot("camp");
            ui.Key(Keys.Escape);
            Check(game.CampKits==1 && hp.SequenceEqual(game.Team.Select(u=>u.Hp)),
                "取消扎营保留用品和原生命值");
            ClickCamp(); ui.Key(Keys.Enter);
            Check(game.CampKits==0 && game.Team.Select((u,i)=>u.Hp==
                (hp[i]>0?Math.Min(hp[i]+Expedition.CampHeal,u.MaxHp):0)).All(v=>v),
                "确认扎营消耗一份用品，按生命上限治疗所有存活队员");
            ui.Key(Keys.B);
            // Take the workshop supplies along to test camping after the final fight.
            Room(0);
            Check(game.Scene==Scene.Map && game.Here==0,"手动折返门厅");
            var a=ui.MapRoomCenter(0);var b=ui.MapRoomCenter(2);
            ui.Click(new((a.X+b.X)/2,(a.Y+b.Y)/2)); ui.EndPointer(ui.Mouse); Settle();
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
            Room(7); Win();
            ui.Key(Keys.Enter); Room(9);
            Check(game.Scene==Scene.Map && game.Visited.Contains(9) && game.Place.Kind==RoomKind.Passage,
                "藏书室本趟是通道房，进房不自动换层");
            Shot("stairs");
            int beforeDepth=game.TravelTurns;
            int beforeLoot=game.Loot, beforeGear=game.Finds;
            var selected=ui.Selected;
            ui.Key(Keys.E); ui.Key(Keys.W); Elapse(1200); ui.Release(Keys.W);
            Check(game.Here==9 && ui.Selected!=selected && game.Scene==Scene.Map && game.TravelTurns==beforeDepth,
                "在石梯房按 E 只切人，按 W 不换层");
            Click(870,569); Shot("depth");
            float angle=ui.DepthAngle;
            float slope=ui.DepthSlope;
            Click(1021,694); ui.DragPointer(new(1021,656)); ui.EndPointer(ui.Mouse);
            Check(ui.DepthSlope>slope && ui.DepthAngle==angle,"总览竖拖调整俯角，不改变方位");
            Click(1380,568);
            Click(1021,694); ui.DragPointer(new(1169,656)); ui.EndPointer(ui.Mouse);
            Shot("depth-rotated");
            Check(ui.DepthAngle!=angle && game.Here==9 && game.Scene==Scene.Map,"拖动总览只改变视角");
            Click(1380,568);
            Check(ui.DepthAngle==angle,"复位立体总览");
            void Stairs()
            {
                Click(1046,132); Settle();
            }
            ui.Key(Keys.M); Stairs();
            Check(game.Here==16 && game.Scene==Scene.Map && game.Floor==1 && game.Traversed(9,16),
                "点击藏书室石梯，过场后进入第二层");
            Shot("floor-b2");
            Room(26); Room(24);
            Stairs();
            Check(game.Floor==2 && game.Here==35 && game.Scene==Scene.Map,"点击石梯进入第三层");
            Shot("floor-b3");
            Stairs(); Room(26); Room(16); Stairs();
            Check(game.Here==9 && game.HasKey && game.TravelTurns==beforeDepth+16 &&
                game.Loot==beforeLoot && game.Finds==beforeGear && game.Traversed(24,35) &&
                game.Visited.Contains(35),"三层往返只计水平移动，保留钥匙、奖励和下层进度");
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
            Check(game.Scene==Scene.Inn && loot>0 && game.Loot==0 && game.Purse==purse+loot,
                "携钟舌和完整战利品返回酒馆");
            Shot("home");
            bool PlainTown()
            {
                var current=ui.Draw();
                for(int y=0;y<810;y+=11)
                    for(int x=0;x<1440;x+=13)
                        if(current.GetPixel(x,y)!=townFrame.GetPixel(x,y)) return false;
                return game.Team.Count==0 && game.BagUsed==0;
            }
            Check(PlainTown() && game.Victories==1,"通关返镇后直接回到纯小镇场景，无结算、队形或背包");
            Click(1050,534); Shot("town-services"); ui.Key(Keys.Escape);
            Check(PlainTown(),"点击小镇主动打开酒馆，关闭后只保留场景");
            ui.Key(Keys.Enter);
            Check(game.CampKits==1 && !game.HasKey && !game.HasClapper && !game.Known(10),
                "再次出发重置补给、钥匙和侦察进度");
            Room(2); Room(0); Room(1);
            int balance=game.Purse;
            Click(1311,40); Shot("retreat"); ui.Key(Keys.Enter);
            Check(game.Scene==Scene.Inn && game.Purse==balance+10 && PlainTown(),"战中撤退结算一半金币，自动回到纯小镇场景");
            ui.Key(Keys.Enter);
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
            VerifyDrops(folder,Check);
            return 0;
        }
        catch(Exception e) { File.AppendAllText(log,e.ToString()); return 1; }
    }

    static void VerifyRoomControls(Storybook ui,Action<int> elapse,Action<bool,string> check,Action<string> shot)
    {
        var game=ui.Run;
        var actor=game.Team[0];
        var start=ui.RoomLead;
        actor.Poison=3; actor.Bleed=2;
        int hp=actor.Hp;
        ui.Click(new(start.X-176,320)); ui.EndPointer(ui.Mouse);
        check(ui.Selected==game.Team[1],"房内点击角色选中队员");
        ui.Key(Keys.Q);
        check(ui.Selected==actor,"Q 向前切换队员");
        ui.Key(Keys.D); ui.Key(Keys.S); elapse(800);
        check(ui.RoomLead.X>start.X && ui.RoomLead.Y>start.Y,"房间内可以同时横向移动和靠近前景");
        shot("room-walk");
        ui.Release(Keys.S); ui.Release(Keys.D);
        var stopped=ui.RoomLead;
        elapse(5000);
        check(ui.RoomLead==stopped,"松开方向键后队伍停在房内原处");
        foreach(var key in new[]{Keys.Up,Keys.Left,Keys.Down,Keys.Right,Keys.A,Keys.W})
        {
            ui.Key(key); elapse(6000); ui.Release(key);
        }
        float left=ui.RoomLead.X;
        ui.Click(new(1350,350)); elapse(500); ui.EndPointer(ui.Mouse);
        check(ui.RoomLead.X>left && game.Scene==Scene.Map && game.Here==0 && game.Destination<0 &&
            game.TravelTurns==0 && actor.Hp==hp && actor.Poison==3 && actor.Bleed==2,
            "房内走到各个边界与按住地面移动均不选路、不推进回合或结算伤势");
        actor.Poison=actor.Bleed=0;
        var from=ui.MapRoomCenter(1);
        var to=new PointF(from.X+61,from.Y+24);
        ui.Click(from);
        check(game.Scene==Scene.Map,"按下地图房间时暂不选路");
        ui.DragPointer(to); ui.EndPointer(to);
        check(game.Scene==Scene.Map && ui.MapRoomCenter(1)==to,"从相邻房间起拖会平移地图，松手不进走廊");
        ui.Click(to); ui.CancelPointer(); ui.EndPointer(to);
        check(game.Scene==Scene.Map,"失焦取消地图点击");
        ui.WheelAt(to,120);
        check(ui.MapRoomCenter(1)==to && ui.MapRoomCenter(0).Y>to.Y+52,"滚轮以指针为中心缩放本层地图");
        shot("map-zoom");
        RenderBenchmark.VerifyCache(ui);
        check(true,"地图平移和缩放后缓存与完整重绘像素一致");
        ui.Key(Keys.M);
        check(ui.MapRoomCenter(1)==from,"复位本层地图");
        SelectRoute(ui,1);
        check(ui.Transitioning && game.Scene==Scene.Corridor,"进走廊启动过场");
        ui.Key(Keys.W); ui.Key(Keys.D); ui.Click(new(157,125));
        elapse(105); shot("fade-out");
        elapse(119);
        var frame=ui.Draw();
        check(frame.GetPixel(500,400)==frame.GetPixel(980,300) && frame.GetPixel(500,400).R<20,
            "过场中点完全变暗");
        elapse(120); shot("fade-in");
        elapse(Storybook.TransitionMs-344); elapse(1200);
        check(!ui.Transitioning && game.Scene==Scene.Corridor && game.Position==0,
            "淡入结束，过场期间的鼠标和方向键不会穿透或续走");
        ui.Key(Keys.W);
        check(ui.Transitioning && game.Scene==Scene.Map,"走廊折返房间启动过场");
        elapse(Storybook.TransitionMs);
    }

    static void SelectRoute(Storybook ui,int id)
    {
        ui.Click(ui.MapRoomCenter(id));
        ui.EndPointer(ui.Mouse);
    }

    static void VerifyDrops(string folder,Action<bool,string> check)
    {
        const int forward=Storybook.ForwardMs;
        foreach(var (direction,feature) in new[]{(Keys.D,Feature.Rope),(Keys.A,Feature.Hole)})
        {
            string name=feature==Feature.Rope?"绳索":"孔洞";
            long now=0;
            using var ui=new Storybook(()=>now,seed:5);
            var game=ui.Run;
            ui.Key(Keys.Enter); SelectRoute(ui,direction==Keys.D?4:2); now+=Storybook.TransitionMs; ui.Tick();
            ui.Key(Keys.D); now+=forward/2; ui.Tick();
            check(game.Nearby==feature && game.Floor==0,$"经过{name}不自动下行");
            ui.Draw().Save(Path.Combine(folder,feature==Feature.Rope?"rope.png":"hole.png"),ImageFormat.Png);
            int to=game.CellAt(0).LandingId;
            if(feature==Feature.Rope) ui.Key(Keys.W);
            else ui.Click(new(1083,341));
            check(ui.Transitioning,$"{name}触发换层过场");
            now+=9999; ui.Tick(); ui.Release(Keys.D);
            check(game.Here==to && game.Floor==1 && game.Place.Kind==RoomKind.Landing &&
                game.Road==null && game.Scene==Scene.Map && game.TravelTurns==0,
                $"从{name}主动下行后停在安全落点，长按不会续走");
        }
        // The last painted frame shows a lantern. Before the next timer tick
        // the party backs into the rope's range while the player clicks it.
        {
            long now=0;
            using var ui=new Storybook(()=>now,seed:5);
            var game=ui.Run;
            ui.Key(Keys.Enter); SelectRoute(ui,4); now+=Storybook.TransitionMs; ui.Tick();
            ui.Key(Keys.D); now+=forward*3/2; ui.Release(Keys.D);
            check(game.Nearby==Feature.Lantern,"迟到的鼠标点击测试从提灯旁开始");
            ui.Key(Keys.A); now+=Storybook.BackwardMs;
            ui.Click(new(1083,341)); ui.EndPointer(ui.Mouse); ui.Release(Keys.A);
            check(game.Scene==Scene.Corridor && game.Nearby==Feature.Rope && game.TravelTurns==2 &&
                game.LightTurns==0 && !game.CellAt(0).Used && !game.CellAt(1).Used,
                "掉帧时点击原来的提灯，不会误用另一格的绳索");
            ui.Key(Keys.W);
            check(ui.Transitioning && game.Floor==1,"再次按 W 可使用当前位置的绳索");
        }
        foreach(var stop in new[]{Keys.Escape,Keys.RButton,Keys.M})
        {
            long now=0;
            using var ui=new Storybook(()=>now,seed:7);
            var game=ui.Run;
            void Settle() { now+=Storybook.TransitionMs; ui.Tick(); }
            ui.Key(Keys.Enter); SelectRoute(ui,2); Settle();
            ui.Key(Keys.D); now+=4*forward; ui.Release(Keys.D); ui.Key(Keys.W); Settle();
            check(game.Here==2 && game.Finds==1 && game.Loot==20,"未成为通道的旧货仓保留宝藏");
            SelectRoute(ui,6); Settle(); ui.Key(Keys.D); now+=forward*5/4; ui.Tick();
            ui.Key(Keys.W);
            check(game.Scene==Scene.Corridor && game.CellAt(1).Feature==Feature.Pit &&
                game.Nearby==Feature.Empty,"陷阱有预警且不可主动调查");
            if(stop==Keys.M) ui.Draw().Save(Path.Combine(folder,"pit.png"),ImageFormat.Png);
            now+=stop==Keys.M?8*forward:forward/4+1;
            ui.Key(stop); ui.Release(Keys.D);
            check(ui.Transitioning && game.Here==18 && game.Position==0 && game.Road==null &&
                game.Scene==Scene.Map && game.TravelTurns==6 && !game.Traversed(2,6) &&
                game.Known(29) && game.Loot==20 && game.ChartedCell(2,6,1)!.Used,
                $"掉帧越过陷阱后按 {stop} 仍立即落地，未贯通原路，可见回程楼梯");
            if(stop!=Keys.M) continue;
            Settle(); ui.Draw().Save(Path.Combine(folder,"landing.png"),ImageFormat.Png);
            ui.Key(Keys.V);
            ui.Draw().Save(Path.Combine(folder,"depth-fog.png"),ImageFormat.Png);
            // No pre-cleared rooms. Walk home through the pump floor after
            // the fall without collecting the key or entering the altar.
            ui.Key(Keys.Escape);
            void West()
            {
                SelectRoute(ui,game.Here==18?19:29); Settle();
                ui.Key(Keys.D); now+=4*forward; ui.Release(Keys.D);
                ui.Key(Keys.W); Settle();
            }
            West();
            check(game.Here==19 && game.Scene==Scene.Event,"从蓄水池走到工匠间，正常触发下层奇遇");
            ui.Key(Keys.D1); West(); ui.Click(new(1046,132)); Settle();
            check(game.Floor==0 && game.Here==13 && game.CampKits==2 && !game.HasKey &&
                game.Traversed(29,13) && !game.Traversed(2,6) && game.ChartedCell(2,6,1)!.Used,
                "陷落后经新路线返回第一层，保留营具和已耗尽的陷阱，不误发任务物品");
        }
    }

    static void VerifyLongRoad(string folder,Action<bool,string> check)
    {
        long now=0;
        using var ui=new Storybook(()=>now,seed:17);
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
        SelectRoute(ui,15);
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
            "移动中操作地图停步，等待新的方向输入");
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
        Elapse(Storybook.TransitionMs); SelectRoute(ui,14); Elapse(Storybook.TransitionMs);
        ui.Key(Keys.D); Elapse(Storybook.ForwardMs*3/2); ui.Release(Keys.D);
        check(game.Here==15 && game.Destination==14 && game.Nearby==Feature.Satchel && game.CellAt(5).Used,
            "地图向左选原路，场景仍向右前进，路格、物件与调查记录反向对应");
    }

    static void VerifyGear(string folder,Action<bool,string> check)
    {
        long now=0;
        using var ui=new Storybook(()=>now,seed:0);
        var game=ui.Run;
        var first=game.Roster[0];var second=game.Roster[1];
        void Click(int x,int y) { ui.Click(new(x,y)); ui.EndPointer(ui.Mouse); }
        void Drag(PointF from,PointF to)
        {
            ui.Click(from); ui.DragPointer(to); ui.EndPointer(to);
        }
        void Settle() { now+=Storybook.TransitionMs; ui.Tick(); }
        void StartRoad(int next)
        {
            ui.Click(ui.MapRoomCenter(next)); ui.EndPointer(ui.Mouse); Settle();
            check(game.Scene==Scene.Corridor && game.Destination==next,"装备流程选路至"+game.RoomAt(next).Title);
        }
        void Shot(string name,int x=-1,int y=-1)
        {
            ui.Mouse=new(x,y);
            ui.Draw().Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
        }
        void Forward(int ms)
        {
            ui.Key(Keys.D); now+=ms; ui.Tick(); ui.Release(Keys.D);
        }
        check(game.Scene==Scene.Inn && game.Team.Count==0,"小镇整备时尚未创建出发队伍");
        ui.Key(Keys.I);
        Shot("equipment",1080,263);
        Click(1090,265);
        check(first.Accuracy==88 && first.Slot(0).Item?.Name=="破阵重刃","小镇仓库更换武器，增伤和精准惩罚同时生效");
        Click(1295,658); Click(975,658); Click(1295,658);
        Drag(new(1090,265),new(843,715));
        check(first.Slot(1).Item?.Type==GearType.Armor && first.Slot(0).Item?.Name=="破阵重刃","仓库拖到槽外取消，两个装备槽均不变");
        Drag(new(1090,265),new(640,504));
        check(first.Slot(1).Item?.Name=="琥珀吊坠" && first.MaxHp==41 && first.Hp==41,"选中装备一时也能把仓库吊坠直接拖到装备二");
        Shot("charms",1090,463);
        ui.Key(Keys.I);
        ui.Key(Keys.Enter); Settle();
        check(game.Team[0]==first && game.Team[1]==second && game.BagUsed==2 &&
            game.BagAt(0).Kind==PackKind.Potion && game.BagAt(1).Kind==PackKind.Camp,
            "出发队伍沿用小镇配装，药剂和营具分别占用前两格");
        var original=first.Slot(0); var pendant=first.Slot(1); var peer=second.Slot(0);
        StartRoad(2);
        Forward(Storybook.ForwardMs*3/2); ui.Key(Keys.W);
        Forward(Storybook.ForwardMs); ui.Key(Keys.W);
        check(game.Finds==1 && game.Position==Corridor.Center(2) && game.BagAt(2).Kind==PackKind.Equipment,
            "主动调查走廊行囊，首件装备进入第一个空格");
        var ring=game.AvailableGear().Single();
        ui.Key(Keys.I);
        Click(640,300);
        Shot("field-gear",1033,265);
        Click(1033,265);
        check(first.Slot(0).Item==ring && first.MaxHp==38 && first.Hp==38 &&
            game.BagAt(2).Item==original.Item && game.BagUsed==3,"余烬之戒替换武器，原武器回到戒指所在格");
        Click(640,658);
        check(first.Slot(0).Item==null && first.MaxHp==41 && first.Hp==38 && game.BagUsed==4 &&
            game.BagAt(2).Item==original.Item && game.BagAt(3).Item==ring,
            "详情页卸下戒指后装备槽清空，戒指进入下一空格，生命不补满");
        Click(640,504); Click(1226,177);
        ui.Click(new(1156,261)); ui.DragPointer(new(640,300));
        Shot("exchange-empty",640,300);
        ui.EndPointer(ui.Mouse);
        check(first.Slot(0).Item==null && first.Slot(1)==pendant && second.Slot(0)==peer &&
            first.Hp==38 && game.BagUsed==4,"队友装备拖到空槽时拒绝互换，不改变装备、生命或背包");
        Click(1010,177); Click(640,300);
        Click(1033,265);
        check(first.Slot(0)==original && first.Hp==38 && game.BagAt(2).Kind==PackKind.Empty && game.BagAt(3).Item==ring,
            "按格位顺序重穿出发武器，戒指不自动前移");
        Click(1226,177);
        Shot("exchange",1156,261);
        Click(1156,261);
        check(first.Slot(0)==peer && second.Slot(0)==original,"队员在走廊互换武器");
        ui.Key(Keys.Escape);
        Forward(Storybook.ForwardMs*2); ui.Key(Keys.W); Settle();
        check(game.Scene==Scene.Map && game.Here==2 && game.Finds==2 && game.BagAt(2).Item?.Name=="月蚀之弓" &&
            game.BagAt(3).Item==ring && game.BagUsed==4,"宝藏房新装备填补空格，既有物品位置不变");
        int hp=first.Hp;
        Forward(5000); ui.Key(Keys.A); now+=5000; ui.Release(Keys.A);
        check(game.LightTurns==1 && game.TravelTurns==4 && hp==first.Hp,
            "携带灯火进房，往返移动不会消耗灯火、额外回血或结算回合");
        var bow=game.AvailableGear().Single(g=>g.Name=="月蚀之弓");
        ui.Key(Keys.B);
        ui.Key(Keys.Q);
        check(ui.Selected==game.Team[^1],"背包打开时 Q 从首位循环至末位");
        ui.Key(Keys.E);
        check(ui.Selected==first,"背包打开时 E 从末位循环至首位");

        var slots=Enumerable.Range(0,Expedition.BagCapacity).Select(Storybook.BagCenter).ToArray();
        PointF bowSpot=slots[2], ringSpot=slots[3], left=new(90,660), right=new(231,660);
        int bottles=game.Bottles,kits=game.CampKits;
        bool Unchanged()=>first.Slot(0)==peer && first.Slot(1)==pendant && game.BagUsed==4 &&
            game.BagAt(0).Kind==PackKind.Potion && game.BagAt(1).Kind==PackKind.Camp &&
            game.BagAt(2).Item==bow && game.BagAt(3).Item==ring;
        check(slots.Distinct().Count()==20 && slots.GroupBy(p=>p.Y).Select(row=>row.Count()).SequenceEqual([10,10]) &&
            Enumerable.Range(4,16).All(i=>game.BagAt(i).Kind==PackKind.Empty) && Unchanged(),
            "背包两排各十格，装备和补给共用固定格位");
        Drag(slots[0],slots[1]);
        check(game.BagAt(0).Kind==PackKind.Camp && game.BagAt(1).Kind==PackKind.Potion &&
            game.Bottles==bottles && game.CampKits==kits && first.Hp==hp,"拖动补给互换位置，不触发用药或扎营");
        Drag(slots[1],slots[19]);
        check(game.BagAt(1).Kind==PackKind.Empty && game.BagAt(19).Kind==PackKind.Potion && game.BagUsed==4,
            "整组药剂拖到第二排末格，原格留空");
        Drag(slots[19],slots[0]); Drag(slots[19],slots[1]);
        check(Unchanged() && game.Bottles==bottles && game.CampKits==kits && first.Hp==hp,"补给整理后数量与生命保持不变");
        Drag(ringSpot,slots[19]); Drag(slots[19],bowSpot);
        check(game.BagAt(19).Item==bow && game.BagAt(2).Item==ring && game.BagAt(3).Kind==PackKind.Empty,
            "背包内装备可移入空格或与另一装备换位");
        Shot("bag-sort");
        Drag(bowSpot,ringSpot); Drag(slots[19],bowSpot);
        check(Unchanged(),"手动还原装备格位");
        Drag(ringSpot,new(511,730));
        check(Unchanged(),"拖到无效区域不会穿戴或丢失物品");
        ui.Click(ringSpot); ui.DragPointer(left); ui.Key(Keys.RButton); ui.EndPointer(left);
        check(Unchanged(),"右键取消拖放，随后松开左键无效");
        ui.Click(ringSpot); ui.DragPointer(right); ui.CancelPointer(); ui.EndPointer(right);
        check(Unchanged(),"失焦取消拖放，随后松开左键无效");
        Drag(left,slots[0]); Drag(slots[1],right);
        check(Unchanged() && game.Bottles==bottles && game.CampKits==kits,"补给不能与穿戴中的装备直接交换");
        ui.Click(slots[0]); ui.EndPointer(slots[0]);
        check(first.Hp==first.MaxHp && game.Bottles==bottles-1 && Unchanged(),"单击背包药剂治疗选中队员，剩余药剂位置不变");
        Drag(right,slots[19]);
        check(first.Slot(1).Item==null && game.BagAt(19).Item==pendant.Item && game.BagUsed==5 &&
            first.Hp==first.MaxHp && first.MaxHp==36,"出发装备可彻底卸下到任一空格，生命随新上限截断");
        Shot("gear-removed");
        Drag(slots[19],right);
        check(Unchanged() && first.Hp==36 && first.MaxHp==41,"重新穿戴吊坠不额外回血");
        Drag(left,right);
        check(first.Slot(0)==pendant && first.Slot(1)==peer && game.BagUsed==4,"同一角色的两件穿戴装备可直接互换");
        Drag(right,left);
        check(Unchanged() && first.Hp==36,"两槽换回后背包与生命不变");
        ui.Click(ringSpot); ui.DragPointer(left);
        Shot("gear-drag",90,660);
        check(Unchanged(),"拖动中只显示预览，松手前不改变装备");
        ui.EndPointer(left);
        check(first.Slot(0).Item==ring && first.Slot(1)==pendant && game.BagAt(2).Item==bow && game.BagAt(3).Item==peer.Item,
            "戒指放入装备一，原武器换回戒指所在格");
        Shot("gear-equipped");
        Drag(left,ringSpot);
        check(Unchanged(),"从穿戴槽拖到背包已有装备上也能直接互换");
        Drag(ringSpot,right);
        check(first.Slot(0)==peer && first.Slot(1).Item==ring && first.MaxHp==33 && first.Hp==33,
            "同一件余烬之戒也可拖至装备二，生命降至新上限");
        Drag(bowSpot,left);
        check(first.Slot(0).Item==bow && first.Slot(1).Item==ring && game.BagAt(2).Item==peer.Item &&
            game.BagAt(3).Item==pendant.Item && game.BagUsed==4 && !game.AvailableGear().Any(g=>g==ring || g==bow),
            "两件拾取物可同时穿戴，换下的武器与吊坠保留在来源格");
        ui.Key(Keys.M);
        ui.Key(Keys.Escape); ui.Key(Keys.Enter);
        check(game.Scene==Scene.Inn && game.Team.Count==0 && game.BagUsed==0 && first.Slot(0)==original && second.Slot(0)==peer &&
            first.Slot(1)==pendant && game.AvailableGear().Count(g=>g==ring)==1 && game.AvailableGear().Count(g=>g==bow)==1,
            "直接返回小镇，恢复两槽出发配置和队友武器，两件拾取装备各入库一次");
        ui.Key(Keys.Enter); Settle(); StartRoad(1);
        Forward(Storybook.ForwardMs*4); ui.Key(Keys.W); Settle();
        ui.Key(Keys.I);
        var acting=game.Fight!.Current;
        Shot("combat-stats");
        Click(1060,263); ui.Key(Keys.E); ui.Key(Keys.Q); ui.Key(Keys.Escape);
        check(game.Scene==Scene.Fight && game.Fight.Current==acting && first.Slot(0)==original && first.Slot(1)==pendant,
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

// Exercise the Form's scaled, letterboxed input path as well as Storybook's
// logical coordinates. No native cursor movement or visible window is needed.
internal sealed partial class GameWindow
{
    internal void CheckScaledInput(Action<bool,string> check)
    {
        MouseEventArgs Pointer(PointF point)=>new(MouseButtons.Left,1,
            viewport.X+(int)Math.Round(point.X*viewport.Width/1440),
            viewport.Y+(int)Math.Round(point.Y*viewport.Height/810),0);
        void Press(Keys key)
        {
            OnKeyDown(new(key)); OnKeyUp(new(key));
        }
        Press(Keys.Enter);
        var start=game.MapRoomCenter(1);
        var end=new PointF(start.X+65,start.Y+15);
        OnMouseDown(Pointer(start));
        OnMouseMove(Pointer(end));
        OnMouseUp(Pointer(end));
        check(game.Run.Scene==Scene.Map && Math.Abs(game.MapRoomCenter(1).X-end.X)<2,
            "带黑边窗口拖动地图，指针偏移换算正确");
        OnMouseDown(Pointer(end));
        OnMouseCaptureChanged(EventArgs.Empty);
        OnMouseUp(Pointer(end));
        check(game.Run.Scene==Scene.Map,"窗口丢失鼠标捕获后松手不会选房");
        Press(Keys.F3);
        check(stats!=null,"开启窗口绘制统计");
        Press(Keys.F3);
        check(stats==null && Text==Title,"关闭统计恢复窗口标题");
        OnKeyDown(new(Keys.D));
        check(pulse.Enabled,"房间按下方向键启动更新");
        OnKeyUp(new(Keys.D));
        check(!game.Animating,"松开方向键立即结束行走");
        OnMouseMove(Pointer(start));
        OnMouseMove(Pointer(end));
        check(pointerDirty && pulse.Enabled,"同一帧内合并鼠标移动");
        OnPulse(null,EventArgs.Empty);
        using var screen=new Bitmap(Width,Height);
        DrawToBitmap(screen,ClientRectangle);
        check(hitMapReady && !pointerDirty && paintedPointer==ToCanvas(Pointer(end).Location) && !pulse.Enabled,
            "指针停止后复用命中区域，静止时停止计时器");
        OnMouseDown(Pointer(end));
        OnMouseUp(Pointer(end));
        check(game.Run.Scene==Scene.Corridor && game.Run.Destination==1 && pulse.Enabled,
            "窗口实际按下与松开事件选中拖动后的房间");
    }
}
