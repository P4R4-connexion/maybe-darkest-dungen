using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using static System.FormattableString;

namespace Bellfall;

// Use the same input, simulation and page renderer as the window. The clock
// controls the route only. All reported timings use the real stopwatch.
internal static class RenderBenchmark
{
    [DllImport("user32.dll", SetLastError=true)]
    static extern int GetGuiResources(IntPtr process,int flag);

    static int GdiCount(Process process)
    {
        int count=GetGuiResources(process.Handle,0);
        if(count==0 && Marshal.GetLastPInvokeError()!=0)
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
        return count;
    }

    static void Check(bool ok,string message)
    {
        if(!ok) throw new InvalidOperationException(message);
    }

    static void VerifyImageBudget()
    {
        using var target=Art.Surface(320,320);
        using var canvas=Graphics.FromImage(target);
        using var source=Art.Surface(24,24);
        using var cache=new ScaledImages();
        cache.Draw(canvas,source,new(0,0,24,24));
        cache.Draw(canvas,source,new(138,98,24,24));
        Check(cache.Count==1 && cache.Hits==1,"平移产生了多余的缩放副本");
        for(int i=1;i<=ScaledImages.Limit+5;i++)
            cache.Draw(canvas,source,new(0,0,i,12));
        Check(cache.Count==ScaledImages.Limit,"缩放副本数量上限失效");
        for(int i=224;i<=320;i++)
        {
            cache.Draw(canvas,source,new(0,0,i,320));
            Check(cache.PixelBytes<=ScaledImages.Budget,"缩放副本超出像素预算");
        }
        cache.Clear();
        Check(cache.PixelBytes==0 && cache.Count==0,"缩放副本清理不完整");
        cache.Draw(canvas,source,new(0,0,24,24));
        Check(cache.Count==1,"释放派生图时错误释放了原图");
    }

    // The caller freezes the game clock. Compare a reused page with a cold
    // redraw in the same process, independently of installed fonts and DPI.
    internal static void VerifyCache(Storybook ui)
    {
        using var expected=(Bitmap)ui.Draw().Clone();
        ui.InvalidateRenderCaches();
        var actual=ui.Draw();
        var area=new Rectangle(0,0,expected.Width,expected.Height);
        var left=new int[area.Width];
        var right=new int[area.Width];
        var a=expected.LockBits(area,ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try
        {
            var b=actual.LockBits(area,ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
            try
            {
                for(int y=0;y<area.Height;y++)
                {
                    Marshal.Copy(a.Scan0+y*a.Stride,left,0,left.Length);
                    Marshal.Copy(b.Scan0+y*b.Stride,right,0,right.Length);
                    if(!left.AsSpan().SequenceEqual(right))
                        throw new InvalidOperationException($"{ui.Run.Scene} 缓存重建后第 {y} 行像素不一致");
                }
            }
            finally { actual.UnlockBits(b); }
        }
        finally { expected.UnlockBits(a); }
    }

    internal static int Run(string folder,bool stress)
    {
        string log=Path.Combine(folder,"benchmark.txt");
        try
        {
            Directory.CreateDirectory(folder);
            using var report=new StreamWriter(log,false,Encoding.UTF8) { AutoFlush=true };
            using var csv=new StreamWriter(Path.Combine(folder,"frames.csv"),false,Encoding.UTF8);
            csv.WriteLine("scene,frame,key,step_ms,tick_ms,draw_ms,total_ms,allocated_bytes");
            report.WriteLine($"Bellfall {typeof(Storybook).Assembly.GetName().Version} · .NET {Environment.Version} · {RuntimeInformation.ProcessArchitecture}");
            report.WriteLine("固定种子 0，1440×810 离屏。整帧包括 Tick 与 Draw，不含输入、窗口提交或等待。");
            using var process=Process.GetCurrentProcess();
            long now=0;
            using var ui=new Storybook(()=>now,seed:0);
            var game=ui.Run;
            void Step(int ms)
            {
                now+=ms;
                ui.Tick();
                ui.Draw();
            }
            void Press(Keys key) { ui.Key(key); ui.Draw(); }
            void Walk(Keys key,int frames,int ms)
            {
                ui.Key(key);
                for(int i=0;i<frames;i++) Step(ms);
                ui.Release(key);
            }
            void Fade()
            {
                Check(ui.Transitioning,"未触发过场");
                for(int i=1;i<=4;i++) Step(Storybook.TransitionMs*i/4-Storybook.TransitionMs*(i-1)/4);
                Check(!ui.Transitioning,"过场未释放");
            }
            void StartRoad()
            {
                ui.Click(ui.MapRoomCenter(1));
                ui.EndPointer(ui.Mouse);
                ui.Mouse=new(-1,-1);
                Fade();
                Check(game.Scene==Scene.Corridor && game.Destination==1,"未进入蘑菇石阶走廊");
            }
            void Measure(bool corridor)
            {
                int back=corridor?48:32;
                Walk(Keys.D,10,32);
                Walk(Keys.A,10,back);
                const int n=100;
                var tick=new double[n];
                var draw=new double[n];
                var total=new double[n];
                var bytes=new long[n];
                var pause=GC.GetTotalPauseDuration();
                int gen0=GC.CollectionCount(0),gen1=GC.CollectionCount(1),gen2=GC.CollectionCount(2);
                for(int i=0;i<n;i++)
                {
                    bool forward=i<n/2;
                    Keys key=forward?Keys.D:Keys.A;
                    if(i%(n/2)==0) ui.Key(key);
                    now+=forward?32:back;
                    long before=GC.GetAllocatedBytesForCurrentThread();
                    long t0=Stopwatch.GetTimestamp();
                    bool moved=ui.Tick();
                    long t1=Stopwatch.GetTimestamp();
                    ui.Draw();
                    long t2=Stopwatch.GetTimestamp();
                    bytes[i]=GC.GetAllocatedBytesForCurrentThread()-before;
                    tick[i]=Stopwatch.GetElapsedTime(t0,t1).TotalMilliseconds;
                    draw[i]=Stopwatch.GetElapsedTime(t1,t2).TotalMilliseconds;
                    total[i]=Stopwatch.GetElapsedTime(t0,t2).TotalMilliseconds;
                    Check(moved,"移动采样意外停止");
                    if((i+1)%(n/2)==0) ui.Release(key);
                }
                var paused=GC.GetTotalPauseDuration()-pause;
                int g0=GC.CollectionCount(0)-gen0,g1=GC.CollectionCount(1)-gen1,g2=GC.CollectionCount(2)-gen2;
                process.Refresh();
                report.WriteLine($"\n{game.Scene} 预热 20 帧，采样 {n} 帧");
                for(int i=0;i<n;i++)
                    csv.WriteLine(Invariant($"{game.Scene},{i+1},{(i<n/2?"D":"A")},{(i<n/2?32:back)},{tick[i]:F6},{draw[i]:F6},{total[i]:F6},{bytes[i]}"));
                void Stats(string title,double[] times)
                {
                    Array.Sort(times);
                    report.WriteLine(Invariant($"{title} ms  平均 {times.Average():F4}  P50 {times[49]:F4}  P95 {times[94]:F4}  最大 {times[^1]:F4}"));
                }
                Stats("逻辑",tick);
                Stats("绘制",draw);
                Stats("整帧",total);
                report.WriteLine(Invariant($"超过 32 ms 共 {total.Count(t=>t>32)} 帧，线程分配 {bytes.Average():F0} B/帧，GC 0/1/2 代 {g0}/{g1}/{g2}，累计暂停 {paused.TotalMilliseconds:F3} ms"));
                report.WriteLine(Invariant($"专用内存 {process.PrivateMemorySize64/1048576d:F1} MiB，GDI 句柄 {GdiCount(process)}"));
                report.WriteLine(ui.ResourceSummary());
                VerifyCache(ui);
                report.WriteLine("缓存重建前后像素一致");
            }

            Press(Keys.Enter);
            Check(game.Scene==Scene.Map,"未进入门厅");
            var start=ui.RoomLead;
            Measure(false);
            Check(Math.Abs(ui.RoomLead.X-start.X)<.1f && game.TravelTurns==0,"房间往返后位置或回合异常");
            StartRoad();
            Walk(Keys.D,1,1500);
            int initial=game.Position;
            Measure(true);
            Check(game.Scene==Scene.Corridor && initial>0 && game.Position==initial,"走廊往返后位置异常");
            csv.Flush();
            if(stress)
            {
                Walk(Keys.A,1,Storybook.BackwardMs);
                ui.Key(Keys.W); Fade();
                using var cycles=new StreamWriter(Path.Combine(folder,"cycles.csv"),false,Encoding.UTF8) { AutoFlush=true };
                cycles.WriteLine("cycle,private_bytes,managed_bytes,gdi_handles,resources");
                const int rounds=16;
                int warmGdi=0,gdi=0;
                report.WriteLine($"\n压力测试 {rounds} 轮，逐轮在同一酒馆场景采样。");
                for(int round=1;round<=rounds;round++)
                {
                    Check(game.Scene==Scene.Map && game.Here==0,"压力测试未回到门厅");
                    Press(Keys.I); Press(Keys.E); Press(Keys.I);
                    Press(Keys.B); Press(Keys.V); Press(Keys.M);
                    ui.WheelAt(ui.MapRoomCenter(1),120); ui.Draw(); Press(Keys.M);
                    StartRoad();
                    Walk(Keys.D,24,125);
                    Check(game.Nearby==Feature.Lantern,"未到达提灯");
                    Press(Keys.W);
                    Check(game.LightTurns==4,"提灯交互失败");
                    Walk(Keys.A,30,150);
                    Check(game.Position==0,"后退未到达门口");
                    ui.Key(Keys.W); Fade();
                    Check(game.Scene==Scene.Map && game.Here==0,"走廊折返失败");
                    StartRoad();
                    Walk(Keys.D,1,Storybook.ForwardMs*game.Road!.Length);
                    ui.Key(Keys.W); Fade();
                    Check(game.Scene==Scene.Fight,"未进入战斗");
                    Press(Keys.D2); ui.Click(new(850,403));
                    Check(game.Fight?.LastAction!=null,"未触发战斗动作");
                    Step(350); Step(650); Step(350); Step(650);
                    Press(Keys.Escape); Press(Keys.Enter);
                    if(game.Scene==Scene.Home) Press(Keys.Enter);
                    Check(game.Scene==Scene.Inn && !ui.Transitioning,"未返回酒馆");
                    process.Refresh();
                    gdi=GdiCount(process);
                    if(round==2) warmGdi=gdi;
                    string snapshot=ui.ResourceSummary().Replace("\"","\"\"");
                    cycles.WriteLine($"{round},{process.PrivateMemorySize64},{GC.GetTotalMemory(false)},{gdi},\"{snapshot}\"");
                    if(round<rounds) Press(Keys.Enter);
                }
                report.WriteLine($"第 2 轮到第 {rounds} 轮 GDI 句柄 {warmGdi} → {gdi}，内存及资源明细见 cycles.csv");
                Check(gdi-warmGdi<rounds-2,"预热后 GDI 句柄增长达到每轮一个，请检查资源释放");
                VerifyImageBudget();
                report.WriteLine("平移复用、数量和像素预算、逐出、清理及原图所有权检查通过");
            }
            report.WriteLine("PASS");
            return 0;
        }
        catch(Exception ex)
        {
            try { File.AppendAllText(log,$"FAIL {ex}{Environment.NewLine}",Encoding.UTF8); }
            catch(Exception) { Console.Error.WriteLine(ex); }
            return 1;
        }
    }
}
