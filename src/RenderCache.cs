using System.Drawing.Drawing2D;

namespace Bellfall;

// Only opaque, self-contained rectangles can be copied from the page. Keep
// the same backing store when invalidating (e.g. during a map drag).
internal sealed class RenderLayer : IDisposable
{
    Bitmap? image;
    Rectangle area;
    bool valid;
    internal long PixelBytes => image==null?0:4L*image.Width*image.Height;
    internal void Invalidate() => valid=false;

    internal bool TryDraw(Graphics g,Rectangle bounds)
    {
        if(!valid || area!=bounds) return false;
        g.DrawImageUnscaled(image!,bounds.Location);
        return true;
    }

    internal void Capture(Bitmap page,Rectangle bounds)
    {
        valid=false;
        if(image==null || area.Size!=bounds.Size)
        {
            var next=page.Clone(bounds,page.PixelFormat);
            image?.Dispose();
            image=next;
        }
        else
        {
            using var canvas=Graphics.FromImage(image);
            canvas.CompositingMode=CompositingMode.SourceCopy;
            canvas.DrawImageUnscaled(page,-bounds.X,-bounds.Y);
        }
        area=bounds;
        valid=true;
    }

    internal void Release()
    {
        valid=false;
        image?.Dispose();
        image=null;
    }
    public void Dispose()=>Release();
}

// Sources are borrowed from Art. The cache owns only the reduced copies.
// An integer translation never creates a new entry. Use the original
// high-quality renderer for freely zooming maps and unusual dimensions.
internal sealed class ScaledImages : IDisposable
{
    internal const int Limit=160;
    internal const long Budget=16*1024*1024;
    readonly record struct Key(Bitmap Source,RectangleF Local);
    readonly Dictionary<Key,Bitmap> images=[];
    readonly Queue<Key> order=[];
    internal long PixelBytes { get; private set; }
    internal int Count=>images.Count;
    internal long Hits { get; private set; }
    internal long Misses { get; private set; }

    internal void Draw(Graphics g,Bitmap source,RectangleF target)
    {
        int x=(int)MathF.Floor(target.X)-1,y=(int)MathF.Floor(target.Y)-1;
        var local=new RectangleF(target.X-x,target.Y-y,target.Width,target.Height);
        var key=new Key(source,local);
        if(images.TryGetValue(key,out var image)) Hits++;
        else
        {
            int w=(int)MathF.Ceiling(local.Right)+1,h=(int)MathF.Ceiling(local.Bottom)+1;
            long bytes=4L*w*h;
            if(bytes>Budget) { g.DrawImage(source,target); return; }
            while(images.Count>=Limit || PixelBytes+bytes>Budget)
            {
                var oldest=order.Dequeue();
                var drop=images[oldest];
                images.Remove(oldest);
                PixelBytes-=4L*drop.Width*drop.Height;
                drop.Dispose();
            }
            image=Art.Surface(w,h);
            try
            {
                using var canvas=Graphics.FromImage(image);
                canvas.InterpolationMode=InterpolationMode.HighQualityBicubic;
                canvas.PixelOffsetMode=PixelOffsetMode.HighQuality;
                canvas.SmoothingMode=SmoothingMode.AntiAlias;
                canvas.DrawImage(source,local);
                images.Add(key,image);
                order.Enqueue(key);
                PixelBytes+=bytes;
                Misses++;
            }
            catch { image.Dispose(); throw; }
        }
        g.DrawImageUnscaled(image,x,y);
    }

    internal void Clear()
    {
        foreach(var image in images.Values) image.Dispose();
        images.Clear();
        order.Clear();
        PixelBytes=0;
    }
    public void Dispose()=>Clear();
}

internal sealed partial class Storybook
{
    readonly ScaledImages scaled=new();
    readonly RenderLayer footerLayer=new(),roomLayer=new();
    Scene? lastScene;
    long layerHits,layerBuilds;

    void DrawLayer(RenderLayer layer,Rectangle bounds,Action paint)
    {
        if(layer.TryDraw(g,bounds)) { layerHits++; return; }
        paint();
        layer.Capture(page,bounds);
        layerBuilds++;
    }

    void BeginScene()
    {
        if(lastScene==Run.Scene) return;
        lastScene=Run.Scene;
        // Keep only the current scene's opaque layers. The small pose set
        // and paper texture are common to rooms and corridors.
        if(Run.Scene is not (Scene.Map or Scene.Event)) roomLayer.Release();
        if(Run.Scene is not (Scene.Map or Scene.Event or Scene.Corridor)) floorLayer.Release();
        else floorLayer.Invalidate();
        if(Run.Scene is Scene.Inn or Scene.Home) footerLayer.Release();
    }

    internal void InvalidateRenderCaches()
    {
        footerLayer.Release();
        floorLayer.Release();
        roomLayer.Release();
        scaled.Clear();
        edges.Clear();
        lines.Clear();
    }

    internal string ResourceSummary()
    {
        long layers=footerLayer.PixelBytes+roomLayer.PixelBytes+floorLayer.PixelBytes;
        long bytes=art.PixelBytes+scaled.PixelBytes+layers+4L*page.Width*page.Height*(Transitioning?2:1);
        return $"图 {art.Count} / 缩放 {scaled.Count} / 字体 {type.Count} / 位图 {bytes/1048576d:F1} MiB"+
            $" / 图层命中与重建 {layerHits}/{layerBuilds} / 缩放命中与重建 {scaled.Hits}/{scaled.Misses}";
    }
}
