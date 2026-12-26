using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Bellfall;

internal sealed partial class Storybook : IDisposable
{
    internal Expedition Run { get; private set; }
    internal PointF Mouse = new(-1,-1);
    internal bool Hot => hits.Any(h => h.Bounds.Contains(Mouse));
    readonly List<(RectangleF Bounds,Action Press)> hits = [];
    readonly Dictionary<(string,int,bool),Font> type = [];
    readonly Art art = new();
    readonly Bitmap page = Art.Surface(1440,810);
    readonly Graphics g;
    readonly Func<long> clock;
    long Now => clock();
    bool confirm;
    int chosen;
    const string Kai = "KaiTi", Sans = "Microsoft YaHei", Book = "Georgia", Numbers = "Arial";
    static Color C(int rgb, int a=255) => Color.FromArgb(a,(rgb>>16)&255,(rgb>>8)&255,rgb&255);
    static readonly Color Ink=C(0x272432), Muted=C(0x574656), Gold=C(0xe1bb88), Cream=C(0xe7dbce),
        Teal=C(0x345a5a), Ruby=C(0x88454e), Pale=C(0xf4ece5), Sepia=C(0x8c808a),
        Chalk=C(0xe5dce1), Quiet=C(0xc1b7c6), Mint=C(0x96d4c7), Rose=C(0xfa9a8e);
    readonly TextureBrush grain = PaperTooth();

    public Storybook(Func<long>? clock=null, int? seed=null)
    {
        this.clock=clock ?? (()=>Environment.TickCount64);
        Run=new(seed);
        g = Graphics.FromImage(page);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    }
    public void Dispose()
    {
        g.Dispose();
        grain.Dispose();
        art.Dispose();
        page.Dispose();
        foreach (var font in type.Values) font.Dispose();
    }

    Font FontOf(int size, bool bold, string family)
    {
        var key = (family,size,bold);
        if (!type.TryGetValue(key,out var f))
            type[key] = f = new Font(family,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        return f;
    }

    // Text positions use the vertical centre. Center alignment also centres horizontally.
    void Text(string s, float x, float y, int px, Color color, bool bold=false, bool center=false, string family=Sans, float max=0)
    {
        using var format = new StringFormat(StringFormat.GenericTypographic) {
            Alignment = center ? StringAlignment.Center : StringAlignment.Near,
            LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        Font f = FontOf(px,bold,family);
        if (max>0)
            while(px>12 && g.MeasureString(s,f,PointF.Empty,format).Width > max) f=FontOf(--px,bold,family);
        using var b = new SolidBrush(color);
        g.DrawString(s,f,b,new PointF(x,y),format);
    }

    void Mid(string s,float x,float y,int px,Color color,bool bold=false,string family=Sans,float max=0) =>
        Text(s,x,y,px,color,bold,true,family,max);

    void Box(RectangleF r, Color c)
    {
        using var b = new SolidBrush(c);
        g.FillRectangle(b,r);
    }
    void Stripe(float x,float y,float w,float h,Color top,Color bottom, bool horizontal=false)
    {
        RectangleF r = new(x,y,w,h);
        using var b = new LinearGradientBrush(r,top,bottom,horizontal ? 0f : 90f);
        g.FillRectangle(b,r);
    }
    static TextureBrush PaperTooth()
    {
        // A fixed, tiled layer keeps the broken crayon strokes still between frames.
        using var tile=Art.Surface(241,241);
        using var pen=Graphics.FromImage(tile);
        var rng=new Random(29);
        pen.SmoothingMode=SmoothingMode.AntiAlias;
        using var p=new Pen(Color.White);
        for(int i=0;i<4300;i++)
        {
            int x=rng.Next(241),y=rng.Next(241);
            int l=i%14==0?rng.Next(5,24):rng.Next(1,4);
            p.Color=i%2==0?C(0xfff4de,rng.Next(3,17)):C(0x170f22,rng.Next(5,19));
            p.Width=rng.Next(1,3);
            pen.DrawLine(p,x,y,x+l,y-l+rng.Next(-2,3));
        }
        return new TextureBrush(tile);
    }

    static PointF[] Sketch(PointF[] vertices, bool loop, float wobble)
    {
        var path=new List<PointF>();
        var rng=new Random((int)(vertices[0].X*17+vertices[0].Y*23));
        for(int n=0;n<vertices.Length-(loop?0:1);n++)
        {
            var a=vertices[n]; var b=vertices[(n+1)%vertices.Length];
            float dx=b.X-a.X, dy=b.Y-a.Y;
            int count=Math.Max(1,(int)(MathF.Sqrt(dx*dx+dy*dy)/5));
            for(int j=0;j<count;j++)
            {
                float t=(float)j/count;
                float jitter=wobble*(j==0?.38f:1);
                path.Add(new(a.X+t*dx+(rng.NextSingle()-.5f)*jitter,
                             a.Y+t*dy+(rng.NextSingle()-.5f)*jitter));
            }
        }
        path.Add(loop?path[0]:vertices[^1]);
        return path.ToArray();
    }
    void Line(float x,float y,float u,float v,Color c,float width=1)
    {
        using var p = new Pen(c,width) {StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        g.DrawLines(p,Sketch([new(x,y),new(u,v)],false,1.6f));
    }
    void Oval(float x,float y,float w,float h,Color color,Color? stroke=null,float width=1)
    {
        using var b = new SolidBrush(color);
        g.FillEllipse(b,x-w/2,y-h/2,w,h);
        if (stroke is Color c)
        {
            using var p = new Pen(c,width) {LineJoin=LineJoin.Round};
            if(w<36) { g.DrawEllipse(p,x-w/2,y-h/2,w,h); return; }
            var path=new PointF[42];
            for(int i=0;i<path.Length;i++)
            {
                float a=i*MathF.Tau/path.Length;
                float s=MathF.Sin(a*7+x)*.7f;
                path[i]=new(x+(w*.5f+s)*MathF.Cos(a),y+(h*.5f+s)*MathF.Sin(a));
            }
            g.DrawPolygon(p,path);
        }
    }
    void Shape(Color color, params PointF[] points)
    {
        using var b = new SolidBrush(color);
        g.FillPolygon(b,points);
    }
    void Diamond(float x,float y,float r,Color c) =>
        Shape(c,new(x-r,y),new(x,y-r*1.25f),new(x+r,y),new(x,y+r*1.25f));
    static PointF[] CardEdge(RectangleF r,float d)
    {
        float x=r.X,y=r.Y,a=r.Right,b=r.Bottom;
        return Sketch([new(x+d,y),new(a-d,y+1),new(a,y+d),new(a-1,b-d),new(a-d,b),new(x+d,b-1),
                       new(x,b-d),new(x+1,y+d)],true,2.6f);
    }

    void Frame(RectangleF r, Color fill, Color rim, float cut=9, bool shadow=true)
    {
        if (shadow) { var s=r; s.Offset(1,4); Shape(C(0x160f21,120),CardEdge(s,cut)); }
        var path=CardEdge(r,cut*.75f);
        Shape(fill,path);
        g.FillPolygon(grain,path);
        using var outer = new Pen(C(0x1c1927),3.5f) { LineJoin=LineJoin.Round };
        g.DrawLines(outer,path);
        using var inner = new Pen(rim,1.85f) { LineJoin=LineJoin.Round };
        r.Inflate(-2.5f,-2.5f);
        g.DrawLines(inner,CardEdge(r,Math.Max(2,cut*.65f)));
    }
    void Paper(RectangleF r)
    {
        Frame(r,C(0xd6c7b8),Muted,11);
    }

    void Footer(int y)
    {
        var strip=new RectangleF(0,y,1440,810-y);
        Box(strip,C(0x332f40));
        g.FillRectangle(grain,strip);
        Line(0,y,1440,y,Ink,6);
        Line(0,y+2,1440,y+3,C(0xb5a2a2),2);
    }

    void Rule(float x,float y,float half, Color c)
    {
        Line(x-half,y,x-11,y,c,1.6f); Line(x+11,y,x+half,y,c,1.6f);
        Diamond(x,y,5,c);
    }

    void Register(RectangleF r, Action action) => hits.Add((r,action));

    bool Button(RectangleF r, string label, Action action, Color color, int size=22, bool enabled=true)
    {
        bool over = enabled && r.Contains(Mouse);
        if (enabled) Register(r,action);
        if (over) r.Offset(0,-2);
        Frame(r,!enabled?C(0x8a7766):over?ControlPaint.Light(color,.18f):color,enabled?Gold:C(0xc0ad89),9);
        Mid(label,r.X+r.Width/2,r.Y+r.Height/2-1,size,enabled?Pale:C(0xddcfb8),true,Sans,r.Width-(r.Width>185?46:21));
        return over;
    }

    void Token(string key,float x,float y,float size) => Landmarks.Draw(g,key,x,y,size);

    void Portrait(Unit unit,float x,float y,float size,Color ring)
    {
        Oval(x,y+2,size+6,size+6,Ink);
        Oval(x,y,size+2,size+2,unit.Hero ? C(0xa5a1ad):C(0xaa8987),ring,3);
        using var clip = new GraphicsPath();
        clip.AddEllipse(x-size/2,y-size/2,size,size);
        var state = g.Save();
        g.SetClip(clip);
        g.DrawImage(art[unit.Kind+"-face"],new RectangleF(x-size/2,y-size/2,size,size));
        g.Restore(state);
    }

    static Color TeamColor(Unit u) => u.Kind switch {
        "dragon"=>C(0x615e80),"crossbow"=>C(0x714974),"priest"=>C(0x924f35),"knight"=>Ruby, _=>Ink };
    static Color TeamChalk(Unit u) => u.Kind switch {
        "dragon"=>C(0xd2cef8),"crossbow"=>C(0xd8acd9),"priest"=>C(0xffbc8e),"knight"=>Rose, _=>Chalk };
    float BodyHeight(Unit u,float w,float maxH) => Math.Min(maxH,art[u.Kind].Height*w/art[u.Kind].Width);

    void Sprite(Unit u, float x, float foot, float w, float maxH, float lift=0, string pose="", float size=1)
    {
        var sprite = art[pose.Length==0?u.Kind:u.Kind+"-"+pose];
        float h=BodyHeight(u,w,maxH)*size;
        float width=h*sprite.Width/sprite.Height;
        x=Math.Clamp(x,width/2+2,1438-width/2);
        float shadow=Math.Min(w,width)*(1-Math.Clamp(lift/210,0,.55f));
        Oval(x,foot-1,shadow*.85f,18,C(0x321d21,65));
        Oval(x,foot-2,shadow*.7f,10,C(0x32202a,78));
        g.DrawImage(sprite,new RectangleF(x-width/2,foot-h-lift,width,h));
    }

    void Bar(Unit unit, float cx, float cy, float w, float h=12, int? hp=null)
    {
        var r=new RectangleF(cx-w/2,cy-h/2,w,h);
        Box(r,C(0x181623));
        float width=(w-4)*Math.Clamp((float)(hp??unit.Hp)/unit.MaxHp,0f,1f);
        if(width>0)
        {
            var fill=new RectangleF(r.Left+2,r.Top+2,width,h-4);
            Box(fill,unit.Hero?C(0x76b5a6):C(0xd56e72));
            g.FillRectangle(grain,fill);
            Line(fill.Left,fill.Top,fill.Right,fill.Top,unit.Hero?Mint:Rose,1.6f);
        }
    }

    void Resources()
    {
        Frame(new(1140,22,273,56),Ink,Gold);
        Token("coin",1177,50,34);
        Text((Run.Purse+(Run.Scene==Scene.Map ? Run.Loot : 0)).ToString(),1202,49,23,Cream,true,false,Numbers,62);
        Line(1272,33,1272,66,Sepia,2);
        Token("potion",1306,49,39);
        Text($"{Run.Bottles} / {Expedition.PackSize}",1330,49,20,Cream,true,false,Numbers);
    }

    public Bitmap Draw()
    {
        hits.Clear();
        switch (Run.Scene)
        {
            case Scene.Inn: Inn(); break;
            case Scene.Map: case Scene.Event: Explore(); break;
            case Scene.Corridor: RoadScene(); break;
            case Scene.Home: g.DrawImageUnscaled(art["inn"],0,0); Result(); break;
            case Scene.Fight: Combat(); break;
            default: Combat(); Result(); break;
        }
        if (confirm) ConfirmRetreat();
        else if(gearMember!=null) EquipmentPanel(gearMember);
        else if(CanInspectGear)
        {
            float x=Run.Scene switch {Scene.Inn=>913,Scene.Corridor=>963,Scene.Fight=>1047,_=>1026};
            Button(new(x,22,180,55),Run.Scene==Scene.Fight?"查看属性  I":"角色装备  I",OpenGear,Ink,19);
        }
        return page;
    }

    public void Click(PointF p)
    {
        Mouse=p;
        // Rebuild hit regions on the current state, even between successive mouse events.
        Draw();
        var hit = hits.LastOrDefault(h=>h.Bounds.Contains(p));
        hit.Press?.Invoke();
        hits.Clear();
    }

    public void Key(Keys key)
    {
        if(gearMember!=null)
        {
            if(key is Keys.I or Keys.Escape or Keys.RButton) gearMember=null;
            if(key is >=Keys.D1 and <=Keys.D4 && key-Keys.D1<Run.Team.Count) SelectMember(Run.Team[key-Keys.D1]);
            return;
        }
        if (confirm)
        {
            if (key == Keys.Escape) confirm=false;
            else if (key == Keys.Enter) Retreat();
            return;
        }
        if(key==Keys.I && CanInspectGear) { OpenGear(); return; }
        if (Run.Scene==Scene.Inn) { InnKey(key); return; }
        if ((Run.Scene is Scene.Corridor or Scene.Event or Scene.Map) && ExploreKey(key)) return;
        if (key == Keys.Escape)
        {
            if (Run.Scene == Scene.Map || (Run.Scene == Scene.Fight && Ready)) confirm = true;
            return;
        }
        if (key == Keys.Enter)
        {
            switch(Run.Scene)
            {
                case Scene.Defeat: case Scene.Home: case Scene.Spoils: CloseResult(); break;
            }
        }
        if (Run.Scene!=Scene.Fight || !Ready) return;
        if (key >= Keys.D1 && key <= Keys.D6) Pick(key-Keys.D1);
        if (key >= Keys.NumPad1 && key <= Keys.NumPad6) Pick(key-Keys.NumPad1);
    }

    void Depart()
    {
        swap=-1;
        Run.Depart();
        focus=Run.Team.First();
        largeMap=bag=campPrompt=false;
    }
    void Retreat() { confirm=false; Run.Retreat(); }
    void CloseResult()
    {
        if (Run.Scene==Scene.Home) Run.CheckIn();
        else if (Run.Scene==Scene.Defeat) Run=new();
        else Run.Continue();
        if(Run.Scene==Scene.Inn) EnterInn();
    }

    void Shade()
    {
        hits.Clear();
        Box(new(0,0,1440,810),C(0x21151d,155));
    }

    void ConfirmRetreat()
    {
        Shade();
        Paper(new(423,252,594,307));
        Mid("返回铜铃酒馆？",720,321,39,Ink,true,Kai);
        Rule(720,362,211,Sepia);
        Mid(Run.Scene == Scene.Map ? "带回全部战利品，本次迷宫进度将重置。" :
            "紧急撤退带回一半金币和已收集的装备。",720,406,21,Muted);
        Button(new(476,461,227,60),"继续探险",()=>confirm=false,Teal);
        Button(new(737,461,227,60),"确认返回",Retreat,Ruby);
    }

    void Result()
    {
        Shade();
        bool home=Run.Scene==Scene.Home, lost=Run.Scene==Scene.Defeat, boss=Run.Place.IsBoss;
        Paper(new(404,170,632,465));
        Token(lost?"fight":home?"entry":boss?"bell":"cache",720,250,100);
        Mid(lost?"冒险止于此处":home?"归途小记":boss?"沉钟再鸣":"战斗胜利",720,330,48,lost?Ruby:Ink,true,Kai);
        Rule(720,377,233,Sepia);
        Mid(lost?"玩家倒下了，本局结束。":home?Run.Outcome:boss?"鹿角枭落败，钟舌回到了你的手中。":$"已清理「{Run.Place.Title}」，前路暂时安全。",720,420,23,Ink,true);
        Mid(lost?$"本趟探索 {Run.Visited.Count} 间房，赢得 {Run.Wins} 场战斗":
            home?$"探索 {Run.Visited.Count} 间房   ·   胜利 {Run.Wins} 场   ·   {Run.Loot} 金币   ·   装备入库 {Run.GearBroughtHome} 件":
            $"获得 {Run.Prize} 金币和「{Run.PrizeGear?.Name}」    ·    本趟 {Run.Loot} 金币",720,474,20,Muted);
        if (boss && Run.Scene==Scene.Spoils)
        {
            Button(new(462,529,246,66),"留在祭坛",()=>Run.Continue(stay:true),Muted,23);
            Button(new(732,529,246,66),"带回钟舌",CloseResult,Teal,23);
        }
        else Button(new(565,529,310,66),lost?"重新开始":home?"在酒馆休整":"继续探索",CloseResult,Teal,25);
    }
}
