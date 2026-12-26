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
        if (args is ["--icon", var path])
        {
            using var icon = Art.Surface(128,128);
            using (var g = Graphics.FromImage(icon)) Landmarks.Draw(g,"bell",64,64,127);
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

internal sealed class GameWindow : Form
{
    readonly Storybook game = new();
    readonly System.Windows.Forms.Timer pulse = new() { Interval = 32 };
    readonly HashSet<Keys> pressed = [];
    Rectangle viewport;
    Rectangle previousBounds;
    FormWindowState previousState;

    public GameWindow()
    {
        Text = "沉钟之下    ·    Bellfall 0.4.1";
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
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        pulse.Tick += (_,_) => { if (WindowState != FormWindowState.Minimized && game.Tick()) Invalidate(); };
        pulse.Start();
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
        if (e.KeyCode == Keys.F11) Fullscreen();
        else game.Key(e.KeyCode);
        Invalidate();
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        pressed.Remove(e.KeyCode);
        if (game.Release(e.KeyCode)) Invalidate();
    }

    protected override void OnDeactivate(EventArgs e)
    {
        pressed.Clear();
        game.StopTravel();
        Invalidate();
        base.OnDeactivate(e);
    }

    PointF ToCanvas(Point p) => new((p.X - viewport.X) * 1440f / Math.Max(1,viewport.Width),
        (p.Y - viewport.Y) * 810f / Math.Max(1,viewport.Height));
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        game.Mouse = ToCanvas(e.Location);
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        game.Mouse = new(-1,-1);
        Invalidate();
        base.OnMouseLeave(e);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) game.Click(ToCanvas(e.Location));
        if (e.Button == MouseButtons.Right)
            game.Key(game.Run.Scene==Scene.Corridor ? Keys.RButton : Keys.Escape);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left && game.Release(Keys.LButton) ||
            e.Button == MouseButtons.Right && game.Release(Keys.RButton)) Invalidate();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture)
        {
            bool left=game.Release(Keys.LButton);
            bool right=game.Release(Keys.RButton);
            if(left || right) Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        float scale = Math.Min(ClientSize.Width/1440f,ClientSize.Height/810f);
        int w = (int)Math.Round(1440*scale), h = (int)Math.Round(810*scale);
        viewport = new((ClientSize.Width-w)/2,(ClientSize.Height-h)/2,w,h);
        var frame = game.Draw();
        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
        e.Graphics.DrawImage(frame,viewport);
        Cursor = game.Hot ? Cursors.Hand : Cursors.Default;
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { pulse.Dispose(); game.Dispose(); }
        base.Dispose(disposing);
    }
}
