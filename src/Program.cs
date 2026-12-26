using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Bellfall;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args is ["--verify", var folder]) return Walkthrough.Run(folder);
        if (args is ["--benchmark" or "--stress", var output])
            return RenderBenchmark.Run(output,args[0]=="--stress");
        if (args is ["--icon", var path])
        {
            using var landmarks = new Landmarks();
            using var icon = Art.Surface(128,128);
            using (var g = Graphics.FromImage(icon)) landmarks.Draw(g,"bell",64,64,127);
            using var png = new MemoryStream();
            icon.Save(png,ImageFormat.Png);
            using var writer = new BinaryWriter(File.Create(path));
            writer.Write(new byte[]{0,0,1,0,1,0,128,128,0,0,1,0,32,0});
            writer.Write((int)png.Length);
            writer.Write(22);
            writer.Write(png.ToArray());
            return 0;
        }
        Application.Run(new GameWindow());
        return 0;
    }
}

internal sealed partial class GameWindow : Form
{
    readonly Storybook game = new();
    readonly System.Windows.Forms.Timer pulse = new() { Interval = 15 };
    readonly HashSet<Keys> pressed = [];
    readonly Icon? appIcon;
    const string Title = "沉钟之下    ·    Bellfall 0.6.1";
    WindowStats? stats;
    bool pointerDirty, hitMapReady;
    PointF paintedPointer;
    Rectangle viewport;
    Rectangle previousBounds;
    FormWindowState previousState;

    public GameWindow()
    {
        Text = Title;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        var area = Screen.PrimaryScreen!.WorkingArea;
        int w = Math.Min(1440, Math.Min(area.Width - 60, (area.Height - 100) * 16 / 9));
        ClientSize = new Size(w,w*9/16);
        MinimumSize = new Size(860,520);
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Color.FromArgb(37,27,27);
        KeyPreview = true;
        Icon = appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        pulse.Tick += OnPulse;
        Resize += (_,_)=>SyncPulse();
    }

    void SyncPulse()
    {
        if(Disposing || IsDisposed) return;
        pulse.Enabled=WindowState!=FormWindowState.Minimized && (pointerDirty || game.Animating);
    }

    void RequestFrame()
    {
        hitMapReady=false;
        Invalidate();
        SyncPulse();
    }

    void OnPulse(object? sender,EventArgs e)
    {
        if(WindowState!=FormWindowState.Minimized && (game.Tick() || pointerDirty)) RequestFrame();
        else SyncPulse();
    }

    void Fullscreen()
    {
        if (FormBorderStyle != FormBorderStyle.None)
        {
            previousState = WindowState;
            previousBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            var bounds = Screen.FromControl(this).Bounds;
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.None;
            Bounds = bounds;
        }
        else
        {
            FormBorderStyle = FormBorderStyle.Sizable;
            Bounds = previousBounds;
            WindowState = previousState;
        }
    }

    protected override bool IsInputKey(Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        // One physical press must never select a new route after reaching a room.
        if (e.Alt || e.Control || !pressed.Add(e.KeyCode)) return;
        if (e.KeyCode == Keys.F3)
        {
            stats=stats==null?new WindowStats():null;
            Text=stats==null?Title:Title+"  ·  等待采样";
            return;
        }
        if (e.KeyCode == Keys.F11) Fullscreen();
        else game.Key(e.KeyCode);
        RequestFrame();
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        pressed.Remove(e.KeyCode);
        if (game.Release(e.KeyCode)) RequestFrame();
    }

    protected override void OnDeactivate(EventArgs e)
    {
        pressed.Clear();
        game.StopTravel();
        game.CancelPointer();
        RequestFrame();
        base.OnDeactivate(e);
    }

    PointF ToCanvas(Point p) => new((p.X - viewport.X) * 1440f / Math.Max(1,viewport.Width),
        (p.Y - viewport.Y) * 810f / Math.Max(1,viewport.Height));
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var p=ToCanvas(e.Location);
        if(p==game.Mouse) return;
        game.Mouse=p;
        if ((e.Button & MouseButtons.Left) != 0) game.DragPointer(game.Mouse);
        // Keep every drag sample, present only the latest pointer per pulse.
        pointerDirty=true;
        SyncPulse();
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        game.Mouse = new(-1,-1);
        RequestFrame();
        base.OnMouseLeave(e);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            var p=ToCanvas(e.Location);
            if(hitMapReady && !pointerDirty && paintedPointer==p) game.ClickOnFrame(p);
            else game.Click(p);
        }
        if (e.Button == MouseButtons.Right)
            game.Key(game.Run.Scene==Scene.Corridor ? Keys.RButton : Keys.Escape);
        RequestFrame();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        game.WheelAt(ToCanvas(e.Location),e.Delta);
        RequestFrame();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left) game.EndPointer(ToCanvas(e.Location));
        RequestFrame();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture)
        {
            game.CancelPointer();
            game.Release(Keys.LButton);
            RequestFrame();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        float scale = Math.Min(ClientSize.Width/1440f,ClientSize.Height/810f);
        int w = (int)Math.Round(1440*scale), h = (int)Math.Round(810*scale);
        viewport = new((ClientSize.Width-w)/2,(ClientSize.Height-h)/2,w,h);
        long started=stats==null?0:System.Diagnostics.Stopwatch.GetTimestamp();
        var frame = game.Draw();
        paintedPointer=game.Mouse;
        pointerDirty=false;
        SyncPulse();
        hitMapReady=true;
        if(w==frame.Width && h==frame.Height) e.Graphics.DrawImageUnscaled(frame,viewport.Location);
        else
        {
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
            e.Graphics.DrawImage(frame,viewport);
        }
        Cursor = game.Hot ? Cursors.Hand : Cursors.Default;
        if(stats?.Record(started,game) is { } summary) Text=Title+"  ·  "+summary;
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { pulse.Dispose(); game.Dispose(); appIcon?.Dispose(); }
        base.Dispose(disposing);
    }
}
