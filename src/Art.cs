using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Bellfall;

// Atlas coordinates are in source pixels. Polygon gutters separate tightly spaced silhouettes.
internal sealed class Art : IDisposable
{
    private readonly Dictionary<string,Bitmap> images = [];
    long sourceBytes;
    bool disposed;

    internal Landmarks Landmarks { get; } = new();
    internal SkillArt Skills { get; } = new();
    internal int Count => images.Count + Landmarks.Count + Skills.Count;
    internal long PixelBytes => sourceBytes + Landmarks.PixelBytes + Skills.PixelBytes;

    public Bitmap this[string key]
    {
        get
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            return images[key];
        }
    }

    public static Bitmap Surface(int w, int h) => new(w,h,PixelFormat.Format32bppPArgb);

    static Bitmap Load(string name)
    {
        using var data = typeof(Art).Assembly.GetManifestResourceStream("sketch-" + name + ".png")
            ?? throw new InvalidDataException($"缺少插画 {name}");
        using var png = new Bitmap(data);
        var result = Surface(png.Width,png.Height);
        try
        {
            using var canvas = Graphics.FromImage(result);
            canvas.DrawImageUnscaled(png,0,0);
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    public Art()
    {
        try { LoadImages(); }
        catch
        {
            Dispose();
            throw;
        }
    }

    // Transfer ownership before drawing. If any later step fails the
    // constructor releases the partially populated collection.
    Bitmap Own(string key, Bitmap image)
    {
        try
        {
            long bytes = 4L * image.Width * image.Height;
            images.Add(key,image);
            sourceBytes += bytes;
            return image;
        }
        catch
        {
            image.Dispose();
            throw;
        }
    }

    void LoadImages()
    {
        // Extend the edge pixels through the bicubic filter. A transparent
        // border at a tiled wall seam would blend a sliver of the last frame.
        using var edges=new ImageAttributes();
        edges.SetWrapMode(WrapMode.TileFlipXY);
        foreach (var scene in new[]{"inn","cave","hall"})
        {
            using var source = Load(scene);
            int height = 810;
            int width = scene=="hall" ? 1620 : 1440;
            var bg = Own(scene,Surface(width,height));
            using var g = Graphics.FromImage(bg);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(source,new Rectangle(0,0,width,height),0,0,source.Width,source.Height,GraphicsUnit.Pixel,edges);
            if(scene=="hall")
            {
                var reverse=Own("hall-reverse",(Bitmap)bg.Clone());
                reverse.RotateFlip(RotateFlipType.RotateNoneFlipX);
            }
        }
        Roadside();
        LanternGlow();
        using var team = Load("party");
        using var foes = Load("foes");
        Sprite(team,"knight",   new(29,26,542,599),  new(145,59,323,323));
        Sprite(team,"dragon",   new(650,0,565,628),  new(737,1,382,382));
        Sprite(team,"crossbow", new(67,644,548,608), new(146,657,335,335));
        Sprite(team,"priest",   new(699,657,501,595),new(726,665,342,342));
        Sprite(foes,"hound",    new(38,65,596,540),  new(47,196,357,357));
        Sprite(foes,"imp",      new(647,61,590,540), new(769,134,381,381));
        Sprite(foes,"moth",     new(0,693,584,511),  new(59,780,333,333),
           [new(0,693),new(584,693),new(584,902),new(528,1025),new(528,1204),new(0,1204)]);
        Sprite(foes,"boss",     new(549,614,705,611),new(648,674,391,391),
           [new(599,614),new(1254,614),new(1254,1225),new(549,1225),new(549,988),new(594,902)]);

        // Keep the sword point on the knight's side of the dragon's hair.
        using(var attack=Load("party-attack"))
        {
            Body(attack,"knight-attack",new(16,82,641,516),
                [new(16,82),new(625,82),new(625,337),new(657,362),new(657,375),new(625,406),new(625,598),new(16,598)]);
            Body(attack,"dragon-attack",new(641,15,567,584),
                [new(641,15),new(1208,15),new(1208,599),new(641,599),new(641,406),new(663,375),new(655,353),new(641,333)]);
            Body(attack,"crossbow-attack",new(26,676,594,539));
            Body(attack,"priest-attack",new(634,668,614,540));
        }
        TeamSheet("hurt",new(24,46,513,568),new(655,3,487,614),new(29,637,514,605),new(631,651,486,588));
        TeamSheet("dodge",new(37,33,544,584),new(625,9,590,608),new(29,668,552,555),new(642,653,545,570));
        TeamSheet("step",new(32,28,540,592),new(649,0,563,620),new(69,645,548,599),new(702,662,501,581));
        TeamSheet("stride",new(29,25,542,595),new(630,0,574,620),new(48,642,564,602),new(682,663,517,578));
        FoeSheet("attack",new(11,102,610,416),new(629,69,597,487),new(24,649,492,545),new(607,649,627,547));
        FoeSheet("hurt",new(69,81,556,491),new(710,76,511,494),new(84,702,446,483),new(633,641,585,581));
        FoeSheet("dodge",new(23,47,626,556),new(680,155,514,407),new(34,680,568,508),new(583,627,651,526));
    }

    void LanternGlow()
    {
        var image=Own("glow",Surface(640,384));
        using var canvas=Graphics.FromImage(image);
        using var circle=new GraphicsPath();
        circle.AddEllipse(0,0,image.Width,image.Height);
        using var light=new PathGradientBrush(circle) {
            CenterColor=Color.FromArgb(91,255,184,91),
            SurroundColors=[Color.FromArgb(0,255,170,85)]
        };
        canvas.FillPath(light,circle);
    }

    // A fixed ink silhouette moves past the camera faster than the far wall.
    void Roadside()
    {
        var image=Own("rubble",Surface(1680,50));
        using var canvas=Graphics.FromImage(image);
        canvas.SmoothingMode=SmoothingMode.AntiAlias;
        using var stone=new SolidBrush(Color.FromArgb(255,23,21,34));
        using var lit=new SolidBrush(Color.FromArgb(255,54,47,65));
        using var rim=new Pen(Color.FromArgb(255,21,18,31),3);
        var random=new Random(91);
        for(int x=48;x<image.Width-50;x+=random.Next(84,266))
        {
            for(int i=0;i<6;i++)
            {
                int center=x+random.Next(-45,46), radius=random.Next(11,41);
                int top=48-random.Next(4,radius);
                Point[] edge=[new(center-radius,52),new(center-radius*2/3,top+4),
                    new(center+radius/4,top),new(center+radius,52)];
                canvas.FillPolygon(stone,edge);
                canvas.FillPolygon(lit,[edge[1],edge[2],new Point(center-radius/3,top+8)]);
                canvas.DrawLines(rim,edge);
            }
        }
    }

    void TeamSheet(string pose,Rectangle knight,Rectangle dragon,Rectangle crossbow,Rectangle priest)
    {
        using var atlas=Load("party-"+pose);
        Body(atlas,"knight-"+pose,knight);
        Body(atlas,"dragon-"+pose,dragon);
        Body(atlas,"crossbow-"+pose,crossbow);
        Body(atlas,"priest-"+pose,priest);
    }

    void FoeSheet(string pose,Rectangle hound,Rectangle imp,Rectangle moth,Rectangle boss)
    {
        using var atlas=Load("foes-"+pose);
        Body(atlas,"hound-"+pose,hound);
        Body(atlas,"imp-"+pose,imp);
        bool dodge=pose=="dodge";
        Body(atlas,"moth-"+pose,moth,dodge?
            [new(34,680),new(602,680),new(602,830),new(550,960),new(550,1188),new(34,1188)]:null);
        Body(atlas,"boss-"+pose,boss,dodge?
            [new(630,627),new(1234,627),new(1234,1153),new(583,1153),new(583,920),new(630,830)]:null);
    }

    void Body(Bitmap atlas, string kind, Rectangle r, Point[]? clip = null)
    {
        var body = Own(kind,Surface(r.Width,r.Height));
        using var g = Graphics.FromImage(body);
        g.TranslateTransform(-r.X,-r.Y);
        if (clip != null)
        {
            using var path = new GraphicsPath();
            path.AddPolygon(clip);
            g.SetClip(path);
        }
        g.DrawImageUnscaled(atlas,0,0);
    }

    void Sprite(Bitmap atlas, string kind, Rectangle r, Rectangle portrait, Point[]? clip = null)
    {
        Body(atlas,kind,r,clip);
        var head = Own(kind+"-face",Surface(192,192));
        using var p = Graphics.FromImage(head);
        p.InterpolationMode = InterpolationMode.HighQualityBicubic;
        p.DrawImage(atlas,new Rectangle(0,0,192,192),portrait,GraphicsUnit.Pixel);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Landmarks.Dispose();
        Skills.Dispose();
        foreach (var b in images.Values) b.Dispose();
        images.Clear();
        sourceBytes = 0;
    }
}
