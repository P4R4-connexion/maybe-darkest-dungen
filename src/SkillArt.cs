using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Bellfall;

// All glyphs use the same 96-unit pencil sketch grid. Render each combination
// once so the slightly uneven outlines stay still during an animation.
internal static class SkillArt
{
    private const int Size = 192;
    private static readonly Dictionary<(string, bool), Bitmap> Tiles = [];

    public static void Draw(Graphics g, string id, RectangleF bounds, bool enabled)
    {
        if (!Tiles.TryGetValue((id, enabled), out var tile))
        {
            tile = new Bitmap(Size, Size, PixelFormat.Format32bppPArgb);
            using var canvas = Graphics.FromImage(tile);
            canvas.SmoothingMode = SmoothingMode.AntiAlias;
            canvas.ScaleTransform(Size / 96f, Size / 96f);
            new Pencil(canvas, enabled).Paint(id);
            Tiles.Add((id, enabled), tile);
        }
        g.DrawImage(tile, bounds);
    }

    private sealed class Pencil(Graphics g, bool enabled)
    {
        private const int Ink = 0x2D2933, Paper = 0xFFF7F1, Blue = 0xACBEDF,
            Lilac = 0xD5C9E8, Peach = 0xF8D2A4, Rose = 0xE69397,
            Ice = 0xCEEAF6, Aqua = 0x8BC1D6, Mint = 0xADDDC7;

        private readonly Random random = new(2026);
        private float Wobble(float amount) => (random.NextSingle() * 2 - 1) * amount;

        private Color Tint(int rgb, int alpha = 255)
        {
            int r = rgb >> 16, green = rgb >> 8 & 255, b = rgb & 255;
            if (enabled) return Color.FromArgb(alpha, r, green, b);
            int shade = (r * 3 + green * 5 + b * 2) / 20;
            return Color.FromArgb(alpha, shade + 13, shade + 13, shade + 18);
        }

        private static PointF[] Points(float[] coords)
        {
            var points = new PointF[coords.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new(coords[i * 2], coords[i * 2 + 1]);
            return points;
        }

        // Bow long lines and occasionally let the pencil run past a corner.
        private void Stroke(PointF[] path, int rgb, float width, bool closed = false)
        {
            var points = new List<PointF>();
            using var pencil = new Pen(Tint(rgb, 203), width * .78f)
            {
                StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
            };
            using var stray = new Pen(Tint(rgb, 145), width * .42f);
            for (int i = 0; i < path.Length - (closed ? 0 : 1); i++)
            {
                var a = path[i];
                var b = path[(i + 1) % path.Length];
                float dx = b.X - a.X, dy = b.Y - a.Y;
                float length = MathF.Sqrt(dx * dx + dy * dy);
                int steps = Math.Max(1, (int)(length * .75f));
                float bow = Wobble(Math.Min(length * .06f, 1.5f));
                for (int j = 0; j < steps; j++)
                {
                    float t = (float)j / steps;
                    float d = 4 * t * (1 - t) * bow / Math.Max(1, length);
                    points.Add(new(a.X + dx * t - dy * d + Wobble(.56f),
                                   a.Y + dy * t + dx * d + Wobble(.56f)));
                }
                if (length > 11 && random.Next(3) != 0)
                    g.DrawLine(stray, a.X - dx * 3 / length, a.Y - dy * 3 / length,
                        b.X + Wobble(2), b.Y + Wobble(2));
            }
            points.Add(closed ? points[0] : path[^1]);
            g.DrawLines(pencil, points.ToArray());
            for (int i = 0; i < points.Count; i++)
                points[i] = new(points[i].X + Wobble(1.2f), points[i].Y + Wobble(1.2f));
            g.DrawLines(stray, points.ToArray());
        }

        private void Line(int rgb, float width, params float[] coords) => Stroke(Points(coords), rgb, width);

        private void Shape(int color, params float[] coords)
        {
            using var path = new GraphicsPath();
            path.AddPolygon(Points(coords));
            Fill(path, color);
        }

        private void Curve(int color, params float[] coords)
        {
            using var path = new GraphicsPath();
            path.AddBeziers(Points(coords));
            path.CloseFigure();
            Fill(path, color);
        }

        private void Disc(float x, float y, float rx, float ry, int color)
        {
            using var path = new GraphicsPath();
            path.AddEllipse(x - rx, y - ry, rx * 2, ry * 2);
            Fill(path, color);
        }

        private void Fill(GraphicsPath path, int rgb)
        {
            using var brush = new SolidBrush(Tint(rgb));
            g.FillPath(brush, path);
            var state = g.Save();
            g.SetClip(path, CombineMode.Intersect);
            // Leave sparse pale marks between the diagonal strokes of colour.
            var box = path.GetBounds();
            for (float x = box.Left; x < box.Right + box.Height; x += 3.8f)
            {
                using var crayon = new Pen(Tint(Paper, random.Next(24, 113)), random.Next(1, 4));
                float y = box.Top + Wobble(box.Height * .45f);
                g.DrawLine(crayon, x, y, x - box.Height * .73f + Wobble(3), y + box.Height);
            }
            g.Restore(state);
            path.Flatten();
            Stroke(path.PathPoints, Ink, 3.1f, true);
        }

        public void Paint(string id)
        {
            var slate = id switch
            {
                "slash" or "bash" or "rally" or "mark" or "spark" => 0x674F59,
                "rain" or "guard" or "frost" or "breath" => 0x495B70,
                "comet" or "ward" => 0x5C526F,
                "wave" or "mend" or "scales" => 0x415F60,
                _ => 0x595665
            };
            g.Clear(Tint(slate));
            for (int i = 0; i < 77; i++)
            {
                float x = random.Next(110), y = random.Next(95);
                using var chalk = new Pen(Tint(Paper, random.Next(4, 17)), random.Next(1, 4));
                g.DrawLine(chalk, x, y, x - 13 + Wobble(5), y + 20 + Wobble(9));
            }
            Line(Ink, 3, 2,1, 94,2, 93,94, 2,93, 2,1);
            switch (id)
            {
                case "slash": Slash(); break;
                case "bash": Bash(); break;
                case "guard": Guard(); break;
                case "rally": Rally(); break;
                case "bolt": Bolt(); break;
                case "rain": Rain(); break;
                case "mark": Mark(); break;
                case "snare": Snare(); break;
                case "mend": Mend(); break;
                case "spark": Spark(); break;
                case "wave": Wave(); break;
                case "ward": Ward(); break;
                case "frost": Frost(); break;
                case "breath": Breath(); break;
                case "scales": Scales(); break;
                case "comet": Comet(); break;
                case "move": Move(); break;
                case "wait": Helm(); break;
                default: Disc(48, 48, 21, 21, Paper); break;
            }
        }

        private void Slash()
        {
            Line(Rose, 3, 11,43, 22,28, 39,18);
            Line(Rose, 2, 12,33, 23,21);
            Line(Ink, 14, 17,78, 36,59);
            Line(Peach, 8, 17,78, 36,59);
            Shape(Paper, 26,55, 64,17, 84,11, 78,32, 40,69);
            Line(Blue, 5, 37,60, 74,24);
            Shape(Peach, 13,45, 24,44, 50,70, 50,82, 41,78, 17,54);
            Disc(17,78,6,6,Rose);
        }

        private void Bash()
        {
            Shape(Peach, 47,39, 68,12, 67,33, 85,24, 75,43, 89,51,
                71,54, 82,77, 56,65);
            Shape(Rose, 18,28, 45,14, 64,29, 58,59, 34,81, 19,61);
            Disc(43,45,10,12,Peach);
            Line(Paper, 3, 11,37, 29,34);
            Line(Paper, 3, 7,51, 25,48);
            Line(Paper, 3, 11,63, 35,59);
        }

        private void Guard()
        {
            Curve(Blue, 13,27, 28,26, 38,21, 48,12, 58,21, 67,24, 81,25,
                79,54, 72,69, 48,85, 26,74, 16,55, 13,27);
            Shape(Paper, 47,26, 54,39, 69,44, 54,51, 47,67, 41,51, 28,44, 41,39);
            Line(Paper, 2, 21,32, 22,41);
        }

        private void Rally()
        {
            Line(Ink, 9, 32,85, 23,16);
            Line(Peach, 4, 32,85, 23,16);
            Curve(Rose, 24,26, 44,4, 63,30, 83,14, 73,25, 77,39, 85,52,
                64,65, 48,44, 29,64);
            Shape(Paper, 52,25, 56,34, 67,38, 55,41, 51,51, 48,42, 38,39, 47,35);
            Disc(23,15,5,5,Peach);
            Line(Peach, 3, 52,68, 62,81);
            Line(Peach, 3, 63,65, 75,72);
        }

        private void Bolt()
        {
            Line(Ink, 12, 18,78, 63,33);
            Line(Peach, 6, 18,78, 63,33);
            Shape(Mint, 15,81, 11,63, 32,44, 34,62, 52,64, 33,84);
            Line(Ink, 2, 15,81, 36,60);
            Shape(Paper, 36,36, 85,10, 60,61, 57,39);
            Line(Aqua, 3, 58,35, 73,23);
            Line(Peach, 2, 10,48, 26,33);
            Line(Peach, 2, 50,82, 71,62);
        }

        private void Rain()
        {
            void Arrow(int x, int y, int light)
            {
                Line(Ink, 7, x+8,y-16, x+30,y-56);
                Line(Peach, 3, x+8,y-16, x+30,y-56);
                Shape(light, x,y, x+4,y-29, x+11,y-21, x+23,y-20);
            }
            Arrow(10,67,Mint);
            Arrow(55,68,Mint);
            Arrow(29,87,Paper);
        }

        private void Mark()
        {
            Disc(48,48,31,30,Paper);
            Disc(47,49,17,17,Rose);
            Line(Ink, 3, 45,46, 51,52);
            Line(Ink, 3, 45,52, 52,45);
            Line(Peach, 5, 48,9, 48,33);
            Line(Peach, 5, 49,65, 49,87);
            Line(Peach, 5, 10,49, 30,48);
            Line(Peach, 5, 65,48, 87,47);
        }

        private void Snare()
        {
            using var rope = new GraphicsPath();
            rope.AddBeziers(Points([11,77, 27,56, 55,72, 73,47,
                84,32, 66,16, 43,17, 14,18, 6,44, 37,51,
                65,56, 63,82, 85,74]));
            rope.Flatten();
            Stroke(rope.PathPoints, Ink, 15);
            Stroke(rope.PathPoints, Peach, 9);
            Shape(Paper, 33,56, 49,46, 65,58, 55,70, 41,67);
            Line(Ink, 2, 40,54, 48,66);
            Line(Ink, 2, 46,50, 56,63);
        }

        private void Cross(int x, int y, float scale, int color)
        {
            var state = g.Save();
            g.TranslateTransform(x,y);
            g.ScaleTransform(scale,scale);
            Shape(color, -11,-33, 11,-33, 10,-10, 31,-11, 31,10, 10,10, 9,33,
                -11,33, -11,10, -31,10, -31,-10, -10,-10);
            g.Restore(state);
        }

        private void Mend()
        {
            Cross(48,48,1,Mint);
            Line(Ink, 2, 27,43, 26,51);
            Line(Ink, 2, 33,42, 32,52);
            Line(Paper, 3, 64,32, 75,20);
            Line(Paper, 3, 71,32, 82,29);
        }

        private void Spark()
        {
            Curve(Rose, 47,85, 19,83, 10,62, 22,36, 25,46, 29,46, 33,47,
                30,28, 51,27, 46,9, 64,16, 66,34, 64,43, 70,41, 75,36, 75,31,
                88,58, 75,81, 47,85);
            Curve(Peach, 47,81, 33,75, 30,65, 35,56, 43,65, 51,51, 50,38,
                66,53, 69,78, 47,81);
        }

        private void Wave()
        {
            Cross(48,31,.65f,Paper);
            Cross(19,45,.38f,Mint);
            Cross(77,45,.38f,Mint);
            Curve(Mint, 8,56, 35,77, 61,41, 88,57, 65,49, 29,94, 8,56);
            Curve(Aqua, 15,73, 44,84, 59,53, 84,66, 56,64, 49,98, 15,73);
        }

        private void Ward()
        {
            Disc(48,25,30,11,Peach);
            Disc(48,25,22,4,0x5C526F);
            Shape(Paper, 10,39, 43,50, 46,74, 31,70, 21,60, 30,61, 14,51);
            Shape(Paper, 86,38, 53,50, 50,74, 65,70, 75,60, 66,61, 82,51);
            Shape(Lilac, 48,39, 64,57, 48,83, 32,57);
            Line(Paper, 3, 42,57, 47,51);
        }

        private void Frost()
        {
            Shape(Ice, 25,54, 76,10, 57,64, 36,81, 18,73);
            Line(Aqua, 6, 69,23, 52,61, 36,74);
            Line(Ink, 2, 36,81, 39,58, 70,19);
            Line(Ink, 2, 25,54, 56,64);
            Line(Ice, 3, 20,22, 26,34);
            Line(Ice, 3, 15,30, 31,26);
            Line(Ice, 3, 70,58, 76,71);
            Line(Ice, 3, 66,66, 80,62);
        }

        private void Breath()
        {
            Shape(Lilac, 18,52, 9,35, 22,39, 13,12, 35,27, 45,26,
                54,37, 66,38, 63,50, 55,56, 52,48, 39,48, 45,62, 30,72, 12,82, 22,59, 9,57);
            Line(Ink, 2, 21,38, 35,27);
            Line(Ink, 3, 32,36, 43,41);
            Disc(39,41,2,2,Ink);
            Disc(58,43,1,1,Ink);
            Curve(Ice, 43,51, 56,60, 78,52, 88,76, 71,66, 55,77, 43,51);
            Curve(Aqua, 42,59, 55,71, 68,68, 78,84, 63,79, 48,83, 42,59);
        }

        private void Scales()
        {
            Shape(Aqua, 11,25, 48,10, 85,25, 77,57, 64,76, 48,87, 32,76, 19,57);
            void Scale(int x, int y, int color) =>
                Curve(color, x-13,y-6, x-11,y+16, x+11,y+16, x+13,y-6,
                    x+6,y-13, x-6,y-13, x-13,y-6);
            Scale(48,65,Ice);
            Scale(35,47,Mint);
            Scale(61,47,Mint);
            Scale(48,29,Ice);
        }

        private void Comet()
        {
            Shape(Lilac, 16,50, 48,13, 45,33, 86,9, 64,46, 82,40,
                52,72, 27,82, 13,65);
            Line(Paper, 3, 44,51, 66,29);
            Shape(Peach, 32,33, 41,49, 59,54, 44,65, 42,84, 26,73, 9,76, 15,59, 8,44, 25,48);
        }

        private void Move()
        {
            Shape(Paper, 14,26, 56,26, 53,12, 85,32, 53,49, 56,39, 15,39);
            Shape(Lilac, 82,70, 40,70, 43,84, 11,64, 43,47, 40,57, 81,57);
        }

        private void Helm()
        {
            Curve(Blue, 19,55, 14,28, 30,16, 48,16, 66,16, 82,28, 77,55);
            Shape(Paper, 15,38, 48,43, 81,38, 74,70, 48,85, 22,70);
            Line(Ink, 5, 25,49, 44,54);
            Line(Ink, 5, 53,54, 72,49);
            Line(Ink, 2, 36,63, 38,70);
            Line(Ink, 2, 48,65, 48,73);
            Line(Ink, 2, 60,63, 58,71);
            Line(Paper, 3, 32,31, 38,26);
        }
    }
}
