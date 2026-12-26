using System.Drawing;
using System.Drawing.Drawing2D;

namespace Bellfall;

// Map and inventory miniatures. The pen works in a 100-unit square with a
// clear gutter. Render each illustration once, independent of map zoom.
internal sealed class Landmarks() : Illustrations<string>(100)
{
    protected override void Paint(Graphics canvas, string kind) => new Miniature(canvas).Paint(kind);

    internal Bitmap Get(string kind) => Tile(kind);

    public void Draw(Graphics g, string kind, float cx, float cy, float size) =>
        g.DrawImage(Get(kind), new RectangleF(cx - size / 2, cy - size / 2, size, size));

    private sealed class Miniature(Graphics g)
    {
        private const int Ink = 0x342d32, Paper = 0xeee1ce, Shine = 0xfff8ef,
            Rust = 0x93614c, Brass = 0xc9935b, Gold = 0xeac481,
            Scarlet = 0xcc6c61, Berry = 0x984e54, Coral = 0xe99b81,
            Stone = 0xb3a9ac, Sand = 0xd9cbbb, Slate = 0x756b79,
            Aqua = 0x82b9b5, Mint = 0xc3e4db;

        // Fixed pencil passes keep the grain still as the map moves.
        private readonly Random pencil = new(1537);
        private float Offset(float radius) => (2 * pencil.NextSingle() - 1) * radius;
        private static Color ColorOf(int rgb, int alpha = 255) =>
            Color.FromArgb(alpha, rgb >> 16, rgb >> 8 & 255, rgb & 255);
        private static Pen Quill(int rgb, float width, int alpha = 255) => new(ColorOf(rgb, alpha), width)
        {
            StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
        };

        private static PointF[] Points(float[] xy)
        {
            var points = new PointF[xy.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new(xy[2 * i], xy[2 * i + 1]);
            return points;
        }

        private void Line(int color, float width, params float[] xy)
        {
            using var path = new GraphicsPath();
            path.AddLines(Points(xy));
            Trace(path, color, width);
        }

        // Unequal pressure and a broken second pass leave stray graphite
        // at the turns, especially along the long sword and arch contours.
        private void Trace(GraphicsPath path, int color, float width)
        {
            path.Flatten(null, .45f);
            var vertices = path.PathPoints;
            var loop = (path.GetLastPoint() == vertices[0]) ||
                (path.PathTypes[^1] & (byte)PathPointType.CloseSubpath) != 0;
            using var point = Quill(color, width * .65f, 235);
            using var dust = Quill(color, width * .35f, 135);
            var from = vertices[0];
            var last = from;
            for (int i = 1; i < vertices.Length + (loop ? 1 : 0); i++)
            {
                var to = vertices[i % vertices.Length];
                var dx = to.X - from.X;
                var dy = to.Y - from.Y;
                int steps = 1 + (int)(MathF.Sqrt(dx * dx + dy * dy) / 3);
                float slip = Offset(1.05f);
                for (int step = 1; step <= steps; step++)
                {
                    var next = new PointF(from.X + dx * step / steps + Offset(.68f) + slip,
                        from.Y + dy * step / steps + Offset(.65f));
                    point.Width = width * (.6f + Offset(.17f));
                    g.DrawLine(point, last, next);
                    if (pencil.Next(6) > 0)
                        g.DrawLine(dust, last.X + Offset(1.8f), last.Y + Offset(2f),
                            next.X + Offset(2f), next.Y + Offset(2.2f));
                    last = next;
                }
                from = to;
            }
        }

        private void Fill(GraphicsPath path, int color, float edge)
        {
            using var b = new SolidBrush(ColorOf(color, 240));
            var state = g.Save();
            g.TranslateTransform(Offset(1.4f), Offset(1.4f));
            g.FillPath(b, path);
            var box = path.GetBounds();
            if (color != Ink && box.Width > 10 && box.Height > 10)
            {
                // Colour outside the contour here and there. Long strokes
                // of bare paper show through the coloured pencil below it.
                using var bleed = Quill(color, 4.8f, 92);
                g.DrawPath(bleed, path);
                g.SetClip(path, CombineMode.Intersect);
                float lean = .44f + Offset(.25f);
                using var chalk = Quill(Shine, 1.9f, 85);
                using var shade = Quill(Ink, 1, 46);
                for (float x = box.Left - box.Height * lean; x < box.Right; x += 3 + Offset(1))
                {
                    float y = box.Bottom - pencil.NextSingle() * box.Height;
                    float start = x + (box.Bottom - y) * lean;
                    float len = 9 + pencil.NextSingle() * box.Height * .6f;
                    var stroke = pencil.Next(3) == 0 ? shade : chalk;
                    g.DrawLine(stroke, start, y, start + lean * len + Offset(2), y - len);
                }
            }
            g.Restore(state);
            if (edge > 0) Trace(path, Ink, edge);
        }

        private void Shape(int color, float edge, params float[] xy)
        {
            using var shape = new GraphicsPath();
            shape.AddPolygon(Points(xy));
            Fill(shape, color, edge);
        }

        private void Curve(int color, float edge, params float[] xy)
        {
            using var shape = new GraphicsPath();
            shape.AddBeziers(Points(xy));
            shape.CloseFigure();
            Fill(shape, color, edge);
        }

        private void Oval(int color, float edge, float x, float y, float rx, float ry)
        {
            using var shape = new GraphicsPath();
            shape.AddEllipse(x - rx, y - ry, rx * 2, ry * 2);
            Fill(shape, color, edge);
        }

        private void Gleam(float x, float y, float r, int color = Shine) =>
            Shape(color, 0, x,y-r, x+r*.22f,y-r*.22f, x+r*.72f,y, x+r*.22f,y+r*.22f,
                x,y+r, x-r*.22f,y+r*.22f, x-r*.72f,y, x-r*.22f,y-r*.22f);

        private void Mirror(Action draw)
        {
            var state = g.Save();
            g.TranslateTransform(100, 0);
            g.ScaleTransform(-1, 1);
            draw();
            g.Restore(state);
        }

        public void Paint(string kind)
        {
            switch (kind)
            {
                case "entry": Arch(); break;
                case "stairs": Stairs(); break;
                case "rope": Rope(); break;
                case "hole": Hole(); break;
                case "pit": Pit(); break;
                case "fight": Mirror(Sword); Sword(); break;
                case "cache": Chest(); break;
                case "spring": Fountain(); break;
                case "camp": Fire(); break;
                case "tent": Bedroll(); break;
                case "event": StarScroll(); break;
                case "boss": Owl(); break;
                case "key": Key(); break;
                case "coin": Coin(); break;
                case "potion": Vial(); break;
                case "bell": Bell(); break;
                case "ring":
                    Oval(Brass,5,50,58,31,30);
                    Oval(Ink,3,50,58,20,20);
                    Shape(Scarlet,5,26,23,37,11,61,8,74,22,50,48);
                    Line(Coral,4,30,23,71,21);
                    Line(Shine,3,41,14,34,24,47,33);
                    Gleam(79,50,12);
                    break;
                case "pendant":
                    Line(Brass,6,19,10,49,39,80,9);
                    Oval(Gold,4,50,36,10,11);
                    Shape(Brass,5,50,32,78,61,51,93,22,62);
                    Shape(Aqua,4,50,43,69,61,51,81,32,62);
                    Gleam(46,57,10);
                    break;
                case "knot":
                    Line(Berry,10,38,48,32,73,19,88);
                    Line(Scarlet,10,61,48,67,73,81,88);
                    Curve(Berry,5,50,46,8,82,0,3,33,20,39,24,45,36,50,46);
                    Curve(Scarlet,5,50,46,98,85,93,1,67,20,59,27,54,35,50,46);
                    Oval(Gold,5,50,44,14,13);
                    Gleam(47,41,8);
                    break;
                case "lantern":
                    Oval(Brass,5,50,20,13,13);
                    Oval(Ink,0,50,20,7,7);
                    Shape(Gold,5,21,39,79,39,71,81,30,81);
                    Shape(Brass,5,17,40,36,24,62,23,83,40);
                    Shape(Rust,5,28,77,71,77,78,89,22,89);
                    Gleam(49,59,17);
                    Line(Paper,3,34,48,37,63);
                    break;
                case "satchel":
                    Line(Ink,12,27,55,22,27,39,15,76,35,79,57);
                    Line(Brass,5,27,55,22,27,39,15,76,35,79,57);
                    Shape(Rust,5,15,40,82,34,89,79,75,86,19,89);
                    Shape(Brass,5,13,39,84,31,81,54,52,66,16,56);
                    Shape(Gold,5,42,49,58,48,59,67,43,69);
                    Line(Ink,3,48,58,54,57);
                    break;
                default: Scroll(); break;
            }
        }

        private void Stairs()
        {
            // Opposing arrows distinguish a return route from a one-way drop.
            Shape(Slate,4, 9,89, 10,72, 32,72, 32,57, 53,57, 53,42, 73,42, 73,26, 91,26, 91,89);
            for(int i=0;i<4;i++)
            {
                int x=10+i*21, y=72-i*15;
                Shape(Sand,3, x,y, x+18,y, x+23,y-5, x+6,y-5);
                Line(Paper,3, x+3,y, x+17,y);
                Line(Stone,3, x+4,y+5, x+4,y+12);
            }
            Shape(Mint,4, 8,47, 34,21, 23,11, 58,8, 55,42, 45,32, 19,58);
            Line(Shine,3, 15,46, 37,23);
            Shape(Gold,4, 47,87, 49,57, 58,67, 80,45, 91,56, 69,78, 78,87);
            Line(Paper,3, 61,70, 80,51);
        }

        private void Rope()
        {
            Shape(Rust,5, 10,14, 85,10, 91,23, 13,28);
            Line(Brass,4, 16,18, 78,14);
            Oval(Stone,3, 20,21, 3,3);
            Oval(Stone,3, 77,18, 3,3);
            // Short diagonal strands run across the hemp and its hitch.
            Line(Ink,20, 39,18, 38,47, 30,66, 34,84);
            Line(Brass,15, 39,18, 38,47, 30,66, 34,84);
            for(int y=32;y<=76;y+=8)
            {
                int x=Math.Clamp(38-(y-47)/2,30,38);
                Line(Gold,5, x-4,y+1, x+5,y-3);
                Line(Rust,2, x-4,y+5, x+6,y);
            }
            Shape(Gold,4, 28,10, 45,7, 53,25, 36,31);
            Line(Paper,4, 35,12, 41,25);
            Shape(Brass,4, 20,79, 42,74, 45,85, 25,92);
            Line(Gold,4, 24,82, 39,78);
            Shape(Mint,4, 62,37, 78,36, 78,59, 93,58, 71,86, 49,61, 63,60);
            Line(Shine,3, 67,42, 67,63);
        }

        private void Hole()
        {
            Oval(Slate,5, 50,71, 43,20);
            Oval(Stone,4, 50,64, 43,19);
            Oval(Ink,4, 50,65, 33,12);
            Line(Paper,3, 12,63, 19,56, 30,53);
            Line(Paper,3, 69,77, 81,73, 87,67);
            Line(Slate,3, 25,73, 19,78);
            Line(Slate,3, 50,79, 48,86);
            Shape(Aqua,4, 15,57, 9,43, 22,47, 32,38, 30,52);
            Shape(Mint,5, 43,10, 61,10, 61,37, 78,36, 51,68, 25,37, 43,37);
            Line(Shine,4, 48,15, 48,41, 38,42);
            Gleam(82,25,10,Gold);
        }

        private void Pit()
        {
            Shape(Scarlet,4, 5,74, 25,66, 39,70, 56,65, 70,67, 95,61, 83,79, 61,83, 50,92, 29,84, 9,87);
            Shape(Ink,2, 13,77, 28,71, 42,77, 54,69, 72,73, 88,67, 78,77, 57,79, 50,87, 30,80, 15,82);
            Line(Coral,3, 8,70, 23,63, 15,56);
            Line(Coral,3, 75,62, 87,57, 84,49);
            Shape(Scarlet,5, 49,6, 84,62, 15,62);
            Line(Gold,3, 24,55, 49,14, 74,55, 24,55);
            Line(Paper,9, 49,27, 49,40);
            Oval(Shine,0, 49,49, 3.8f,3.8f);
        }

        private void Bedroll()
        {
            // Two lengths of firewood tucked into the straps below the roll.
            Shape(Rust, 5, 26,66, 82,45, 93,59, 34,81);
            Shape(Rust, 5, 40,76, 85,60, 91,72, 45,90);
            Line(Brass, 3, 48,80, 79,67);
            Oval(Gold, 4, 31,74, 8,9);
            Oval(Gold, 4, 43,83, 8,8);
            Curve(0x518b86, 5, 20,30, 33,24, 55,19, 68,13,
                90,7, 101,48, 81,57, 65,62, 39,72, 29,73);
            Curve(Aqua, 0, 18,33, 40,24, 60,18, 70,15, 78,14, 84,23, 86,34,
                64,46, 41,46, 33,58);
            Shape(Brass, 4, 32,24, 43,21, 53,34, 56,51, 53,66, 41,70, 44,50, 41,37);
            Shape(Brass, 4, 61,15, 70,12, 79,23, 84,41, 81,58, 71,60, 73,42, 70,27);
            Line(Paper, 3, 44,36, 50,34);
            Line(Paper, 3, 72,26, 78,24);
            Oval(Aqua, 5, 24,52, 17,22);
            Line(Mint, 4, 12,49, 15,41, 22,37);
            Line(Ink, 4, 24,73, 17,64, 15,53, 19,45, 26,43, 32,49, 31,58, 25,61, 22,55);
        }

        private void StarScroll()
        {
            const int lilac = 0xd1bfdf, violet = 0x91799e;
            Curve(violet, 4, 20,37, 7,40, 3,24, 15,21, 39,15, 62,13, 75,8,
                84,8, 90,17, 88,24);
            Curve(lilac, 5, 14,22, 32,17, 49,16, 76,8, 56,26, 98,61, 81,77,
                69,85, 38,80, 25,91, 40,76, 33,23, 14,22);
            Curve(violet, 4, 17,74, 32,71, 54,68, 68,64, 65,74, 78,81, 83,74,
                78,78, 42,85, 24,91, 16,92, 11,80, 17,74);
            Line(lilac, 3, 21,79, 41,75, 56,72);
            Shape(Gold, 4, 46,21, 55,35, 72,38, 58,48, 54,65, 44,51, 28,48, 42,38);
            Gleam(50,43,14);
            Gleam(84,33,11,Gold);
            Gleam(16,55,10,Gold);
        }

        private void Arch()
        {
            Curve(Stone, 4.5f, 13,74, 12,41, 13,13, 49,11, 86,10, 87,43, 87,74);
            Curve(Sand, 0, 15,63, 14,28, 28,14, 52,13, 33,27, 33,49, 32,62);
            Curve(Ink, 3, 30,67, 29,42, 30,32, 50,26, 68,30, 72,43, 70,67);
            Shape(Slate, 0, 43,57, 54,34, 61,38, 65,47, 65,58);
            Line(Ink, 3, 16,38, 30,44);
            Line(Ink, 3, 83,38, 70,43);
            Line(Ink, 3, 13,55, 29,55);
            Line(Ink, 3, 86,56, 71,55);
            Shape(Gold, 3.5f, 37,12, 49,6, 62,11, 56,29, 45,29);
            Line(Paper, 3, 43,14, 49,11, 56,14);
            Shape(Stone, 3, 31,55, 70,55, 73,68, 26,68);
            Shape(Sand, 3, 22,65, 77,65, 81,79, 20,79);
            Shape(Stone, 3.5f, 17,76, 82,76, 91,89, 8,89);
            Line(Paper, 3, 33,58, 66,58);
            Line(Paper, 3, 25,69, 70,69);
            Line(Paper, 3, 19,80, 55,80);
            Line(Slate, 2, 66,79, 64,84, 70,87);
        }

        private void Sword()
        {
            Shape(Berry, 4, 11,80, 30,60, 40,70, 19,89);
            Line(Coral, 3, 18,78, 28,67);
            Oval(Gold, 4, 15,85, 8,8);
            Shape(0xd8dce2, 4.5f, 28,58, 72,13, 93,7, 87,28, 41,71);
            Shape(0x9095a6, 0, 34,65, 89,11, 85,26, 41,68);
            Line(Shine, 4, 37,56, 73,18, 81,15);
            Shape(Brass, 4, 15,53, 20,43, 33,60, 56,80, 47,86, 31,69);
            Line(Gold, 4, 21,51, 32,64, 49,80);
            Oval(Gold, 3, 33,66, 8,8);
        }

        private void Chest()
        {
            Shape(Berry, 4.5f, 9,46, 91,46, 87,82, 14,84);
            Shape(Scarlet, 0, 14,55, 74,55, 71,78, 18,79);
            Line(Berry, 2.5f, 15,66, 88,65);
            Curve(Scarlet, 4.5f, 8,49, 7,26, 13,16, 29,16, 43,16, 60,15, 72,16,
                88,16, 93,32, 92,48);
            Curve(Coral, 0, 15,32, 18,19, 26,19, 43,19, 65,18, 77,16, 83,28);
            Shape(Gold, 3.5f, 20,18, 31,16, 28,39, 29,83, 19,83, 17,39);
            Shape(Brass, 3.5f, 68,16, 79,17, 83,41, 81,82, 70,82, 71,40);
            Shape(Gold, 3.5f, 7,41, 93,40, 92,52, 8,53);
            Line(Paper, 3, 11,45, 83,44);
            Shape(Brass, 3.5f, 38,43, 62,43, 61,63, 50,68, 39,63);
            Oval(Ink, 0, 50,52, 4.2f,4.2f);
            Line(Ink, 4, 50,53, 50,60);
        }

        private void Fountain()
        {
            Oval(Stone, 4, 50,78, 31,12);
            Oval(Aqua, 3, 50,74, 28,8);
            Shape(Sand, 3.5f, 41,55, 60,55, 58,69, 65,75, 35,75, 42,69);
            Curve(Stone, 4, 10,49, 17,80, 83,80, 90,49);
            Oval(Aqua, 4, 50,48, 40,11);
            Oval(Mint, 0, 48,47, 29,6);
            Curve(Aqua, 3.5f, 40,46, 16,15, 80,17, 50,6, 81,16, 50,26, 59,46);
            Line(Shine, 4, 50,43, 46,34, 52,27);
            Curve(Aqua, 3, 23,53, 4,74, 33,72, 28,89, 44,71, 27,70, 35,54);
            Curve(Aqua, 3, 69,53, 57,65, 85,67, 70,87, 99,76, 74,65, 82,51);
            Line(Mint, 3, 26,57, 23,64, 31,75);
            Line(Mint, 3, 74,57, 73,62, 80,74);
            Oval(Aqua, 2.5f, 24,29, 4,6);
            Oval(Mint, 2.5f, 77,24, 4,6);
        }

        private void Log()
        {
            Shape(Rust, 4, 10,73, 78,55, 88,67, 22,90);
            Line(Brass, 3, 24,76, 74,61);
            Oval(Sand, 3.5f, 16,81, 10,10);
            Oval(Rust, 0, 16,81, 4.5f,4.5f);
        }

        private void Fire()
        {
            Mirror(Log);
            Log();
            Curve(Scarlet, 4.5f, 51,76, 19,77, 14,55, 27,33, 28,42, 29,43, 35,46,
                31,29, 55,25, 48,6, 62,14, 72,30, 65,42, 71,40, 74,34, 76,29,
                96,64, 72,77, 51,76);
            Curve(Gold, 0, 52,73, 29,72, 28,60, 31,51, 49,61, 41,43, 55,28,
                54,42, 67,45, 61,57, 67,57, 69,53, 72,50, 73,61, 69,72, 52,73);
            Curve(Shine, 0, 47,72, 35,60, 50,61, 52,46, 55,59, 73,66, 47,72);
            Line(Brass, 4, 27,23, 25,17);
            Line(Scarlet, 4, 79,19, 83,13);
        }

        private void Antler()
        {
            Shape(Gold, 3.5f, 40,44, 27,35, 13,30, 6,10, 19,24, 24,21, 21,5,
                33,18, 33,28, 43,34);
            Line(Paper, 2, 29,19, 29,27, 38,35);
        }

        private void Owl()
        {
            Antler();
            Mirror(Antler);
            Shape(0x524e66, 4.5f, 8,27, 35,36, 50,29, 65,36, 92,27, 86,52, 91,69,
                79,68, 80,79, 66,76, 62,86, 50,94, 37,86, 34,76, 20,79, 21,68,
                9,69, 14,52);
            Shape(0x78688d, 0, 20,35, 42,42, 50,35, 57,42, 80,35, 50,61);
            Shape(0xb7a2b8, 0, 21,59, 50,67, 79,59, 68,73, 58,72, 50,85, 41,72, 31,73);
            Curve(Gold, 3.5f, 19,43, 31,48, 39,47, 48,57, 38,76, 14,64, 19,43);
            Curve(Gold, 3.5f, 81,43, 69,48, 61,47, 52,57, 62,76, 86,64, 81,43);
            foreach (int x in new[] { 35,65 })
            {
                Oval(Ink, 0, x,56, 5,6);
                Oval(Shine, 0, x-2,54, 2,2);
            }
            Shape(Brass, 3, 43,63, 50,56, 57,63, 50,74);
            Gleam(50,42,9,Gold);
        }

        private void Key()
        {
            Shape(Brass, 4.5f, 7,79, 56,29, 71,43, 47,67, 58,78, 49,87,
                39,77, 34,82, 40,89, 32,95, 20,84, 15,89);
            Line(Gold, 7, 15,79, 55,39);
            Line(Paper, 2.5f, 17,75, 51,41);
            Oval(Gold, 4.5f, 67,32, 25,25);
            Oval(Brass, 0, 69,33, 20,20);
            Shape(Berry, 3.5f, 52,32, 66,17, 82,31, 68,47);
            Shape(Coral, 0, 56,32, 66,21, 69,30);
            Line(Rust, 8, 39,43, 56,60);
            Line(Gold, 4, 40,42, 56,58);
            Gleam(60,23,10);
        }

        private void Scroll()
        {
            Curve(Sand, 4, 14,30, 9,22, 11,12, 23,12, 41,12, 59,12, 79,12,
                94,12, 94,26, 89,30);
            Curve(Paper, 4, 20,12, 42,13, 60,10, 78,12, 59,32, 88,67, 72,86,
                60,92, 37,85, 20,88, 31,69, 43,26, 20,12);
            Curve(Sand, 4, 11,72, 29,72, 43,70, 61,72, 59,84, 66,88, 72,86,
                57,91, 33,90, 18,89, 9,88, 8,79, 11,72);
            Line(Brass, 3, 16,77, 49,76);
            using var hook = new GraphicsPath();
            hook.AddBezier(40,34, 42,18, 68,25, 59,39);
            hook.AddBezier(59,39, 55,44, 50,43, 50,51);
            Trace(hook, Ink, 11);
            Oval(Ink, 0, 50,63, 4.8f,4.8f);
        }

        private void Coin()
        {
            Oval(Rust, 5, 50,53, 42,41);
            Oval(Gold, 5, 50,47, 42,40);
            Oval(Brass, 3, 50,47, 32,30);
            Shape(Rust, 0, 50,23, 58,39, 76,50, 58,58, 50,74, 43,58, 25,50, 43,39);
            Shape(Gold, 3, 50,22, 58,36, 74,46, 58,54, 50,69, 42,54, 26,46, 42,36);
            Shape(Paper, 0, 50,27, 50,46, 32,46, 45,39);
            Line(Shine, 4, 18,36, 24,26, 31,20);
        }

        private void Vial()
        {
            Shape(Brass, 4, 35,7, 64,7, 61,24, 39,24);
            Line(Paper, 3, 40,11, 56,11);
            Curve(0xffecd9, 4.5f, 37,20, 37,43, 15,35, 15,63, 15,103, 85,103, 85,63,
                85,35, 63,43, 63,20);
            Curve(Scarlet, 0, 22,53, 39,43, 62,62, 78,51, 94,98, 8,99, 22,53);
            Curve(Berry, 0, 23,68, 38,80, 67,76, 79,61, 77,92, 33,99, 23,68);
            Shape(Brass, 4, 31,18, 68,18, 69,30, 32,30);
            Line(Paper, 3, 36,22, 56,22);
            Line(Shine, 5, 35,45, 29,51, 27,58);
            Line(Paper, 6, 50,55, 50,77);
            Line(Paper, 6, 39,66, 61,66);
            Oval(Shine, 0, 29,67, 3,3);
        }

        private void Bell()
        {
            Oval(Brass, 4, 50,84, 11,10);
            Oval(Gold, 0, 47,83, 5,5);
            Curve(Brass, 4.5f, 10,74, 29,58, 12,23, 50,22, 88,23, 71,58, 90,74);
            Curve(Gold, 0, 18,72, 33,56, 19,28, 49,28, 65,31, 58,54, 70,69);
            Line(Paper, 5, 32,55, 35,44, 41,38);
            Curve(Rust, 0, 20,65, 33,56, 67,56, 80,65, 59,63, 44,63, 20,65);
            Curve(Gold, 4, 10,79, 3,64, 96,64, 90,79, 86,86, 15,86, 10,79);
            Curve(Rust, 0, 16,79, 19,73, 80,73, 84,79, 71,83, 27,83, 16,79);
            Line(Shine, 3, 18,74, 36,71);
            Shape(Berry, 3, 46,20, 32,46, 25,38, 14,39, 35,18);
            Shape(Berry, 3, 55,19, 68,43, 76,35, 86,36, 67,17);
            Curve(Scarlet, 4, 51,19, 22,-10, 15,23, 23,28, 27,33, 45,25, 51,19);
            Curve(Scarlet, 4, 49,19, 79,-10, 88,23, 78,28, 73,33, 55,25, 49,19);
            Line(Coral, 3, 26,18, 29,13, 36,15);
            Line(Coral, 3, 64,16, 71,12, 75,16);
            Oval(Scarlet, 3.5f, 50,21, 9,10);
            Oval(Coral, 0, 48,18, 4,3);
            Gleam(65,50,8,Paper);
        }
    }
}
