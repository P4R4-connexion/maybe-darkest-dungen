using System.Diagnostics;

namespace Bellfall;

// Optional title bar telemetry. Only active while F3 is on, with a single
// aggregate per second. No file IO or overlay inside the rendered scene.
internal sealed class WindowStats
{
    int frames;
    double paint;
    long first,last;

    internal string? Record(long start,Storybook game)
    {
        if(frames==0 || Stopwatch.GetElapsedTime(last,start).TotalSeconds>1)
        {
            frames=0;
            first=start;
            paint=0;
        }
        last=start;
        frames++;
        paint+=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        double elapsed=Stopwatch.GetElapsedTime(first,last).TotalSeconds;
        if(elapsed<1) return null;
        using var process=Process.GetCurrentProcess();
        string title=$"{(frames-1)/elapsed:F1} 次/秒  绘制 {paint/frames:F1} ms  专用 {process.PrivateMemorySize64/1048576d:F0} MiB  {game.ResourceSummary()}";
        frames=0;
        return title;
    }
}
