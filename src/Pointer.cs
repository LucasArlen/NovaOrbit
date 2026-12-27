using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace NovaLauncher;

// Os mouses do Nova: a Seta Nova, escura e com uma lua que acende sobre o que se pode clicar, e o Mini eclipse, um anel que se abre.
// É um cursor de verdade do Windows, desenhado uma vez: mexer o mouse não custa nenhum quadro.
public static unsafe class Pointer
{
    static readonly Dictionary<(uint, int, bool, int), Cursor> _made = [];
    static readonly Cursor Hand = new(StandardCursorType.Hand);
    public static readonly Cursor None = new(StandardCursorType.None);

    public static Cursor Get(SKColor tone, double scale, bool over)
    {
        if (Store.All.Look.Mouse > 1) return over ? Hand : Cursor.Default;
        int side = Side(scale);
        if (_made.TryGetValue(((uint)tone, side, over, Store.All.Look.Mouse), out var had)) return had;
        if (_made.Count > 24) _made.Clear();
        using var b = Draw(tone, side, over);
        var image = new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Premul, b.GetPixels(), new PixelSize(side, side), new Vector(96, 96), b.RowBytes);
        return _made[((uint)tone, side, over, Store.All.Look.Mouse)] = new Cursor(image, new PixelPoint(Tip(side), Tip(side)));
    }

    static int Side(double scale) => (int)Math.Round((Store.All.Look.Mouse == 1 ? 36 : 32) * Math.Clamp(scale, 1, 4));
    static int Tip(int side) => Store.All.Look.Mouse == 1 ? side / 2 : (int)Math.Round(side * 0.09);

    public static SKBitmap Draw(SKColor tone, int side, bool over)
    {
        var b = new SKBitmap(new SKImageInfo(side, side, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var c = new SKCanvas(b);
        c.Clear();
        if (Store.All.Look.Mouse == 1) { Ring(c, tone, side / 36f, over); return b; }
        c.Scale(side / 32f);
        using var arrow = new SKPath();
        arrow.MoveTo(3.2f, 3.2f); arrow.LineTo(3.2f, 22.6f); arrow.LineTo(8.6f, 17.6f); arrow.LineTo(16.4f, 17.2f); arrow.Close();
        using var p = new SKPaint { IsAntialias = true, StrokeJoin = SKStrokeJoin.Round, Style = SKPaintStyle.StrokeAndFill };
        // Um fio escuro por fora: a seta aparece também sobre artes claras.
        p.Color = new SKColor(0, 0, 0, 120); p.StrokeWidth = 3.4f; c.DrawPath(arrow, p);
        p.Color = tone; p.StrokeWidth = 1.7f; c.DrawPath(arrow, p);
        p.Style = SKPaintStyle.Fill; p.Color = new SKColor(0x12, 0x14, 0x15);
        c.Save(); c.ClipPath(arrow, SKClipOperation.Intersect, true);
        c.DrawPath(arrow, p);
        p.Style = SKPaintStyle.Stroke; p.Color = tone; p.StrokeWidth = 1.5f; c.DrawPath(arrow, p);
        c.Restore();
        if (over)
        {
            p.Style = SKPaintStyle.Fill;
            p.Color = new SKColor(0, 0, 0, 120); c.DrawCircle(21.4f, 22.6f, 4.9f, p);
            p.Color = tone; c.DrawCircle(21.4f, 22.6f, 4f, p);
        }
        return b;
    }

    static void Ring(SKCanvas c, SKColor tone, float k, bool over)
    {
        c.Scale(k);
        float r = over ? 14 : 9.5f;
        using var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, Color = new SKColor(0, 0, 0, 120), StrokeWidth = 4.4f };
        c.DrawCircle(18, 18, r, p);
        p.Color = tone; p.StrokeWidth = 2.4f; c.DrawCircle(18, 18, r, p);
        p.Style = SKPaintStyle.Fill;
        p.Color = new SKColor(0, 0, 0, 120); c.DrawCircle(18, 18, 3.2f, p);
        p.Color = new SKColor(0xF3, 0xF2, 0xEE); c.DrawCircle(18, 18, 2.1f, p);
    }

    // O mesmo desenho para o menu rápido, que tem a sua própria janela.
    public static IntPtr Native(SKColor tone, double scale, bool over)
    {
        if (Store.All.Look.Mouse > 1) return 0;
        int side = Side(scale);
        using var b = Draw(tone, side, over);
        var head = new Head { Size = 40, W = side, H = -side, Planes = 1, Bits = 32 };
        IntPtr color = CreateDIBSection(0, &head, 0, out IntPtr bits, 0, 0), mask = CreateBitmap(side, side, 1, 1, 0);
        if (color == 0 || mask == 0) return 0;
        Buffer.MemoryCopy((void*)b.GetPixels(), (void*)bits, side * side * 4, side * side * 4);
        var i = new IconInfo { X = Tip(side), Y = Tip(side), Mask = mask, Color = color };
        IntPtr made = CreateIconIndirect(&i);
        DeleteObject(color); DeleteObject(mask);
        return made;
    }

    struct Head { public int Size, W, H; public short Planes, Bits; public int Compression, Image, Px, Py, Used, Important, Color; }
    struct IconInfo { public int Icon, X, Y; public IntPtr Mask, Color; }
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, Head* i, uint use, out IntPtr bits, IntPtr s, uint o);
    [DllImport("gdi32.dll")] static extern IntPtr CreateBitmap(int w, int h, uint planes, uint bits, IntPtr p);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("user32.dll")] static extern IntPtr CreateIconIndirect(IconInfo* i);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr i);
    [DllImport("user32.dll")] public static extern IntPtr SetCursor(IntPtr c);
}
