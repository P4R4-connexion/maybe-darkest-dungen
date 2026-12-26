using System.Drawing.Drawing2D;

namespace Bellfall;

// A window owns its illustrations. The source grids are painted at 2x once
// per icon, independent of cursor position, map zoom or destination size.
internal abstract class Illustrations<TKey>(int grid) : IDisposable where TKey : notnull
{
    readonly Dictionary<TKey, Bitmap> pictures = [];
    readonly int size = grid * 2;
    bool disposed;

    internal int Count => pictures.Count;
    internal long PixelBytes => 4L * size * size * Count;

    protected abstract void Paint(Graphics canvas, TKey key);

    // Callers borrow the cached image until this collection is disposed.
    protected Bitmap Tile(TKey key)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!pictures.TryGetValue(key, out var picture))
        {
            picture = Art.Surface(size, size);
            try
            {
                using (var canvas = Graphics.FromImage(picture))
                {
                    canvas.SmoothingMode = SmoothingMode.AntiAlias;
                    canvas.ScaleTransform(2f, 2f);
                    Paint(canvas, key);
                }
                pictures.Add(key, picture);
            }
            catch
            {
                picture.Dispose();
                throw;
            }
        }
        return picture;
    }

    public void Dispose()
    {
        disposed = true;
        foreach (var picture in pictures.Values) picture.Dispose();
        pictures.Clear();
    }
}
