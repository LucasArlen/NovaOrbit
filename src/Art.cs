using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace NovaLauncher;

// Capas, logos e artes: decodificados fora da tela, já no tamanho certo, com limite para não encher a memória.
public static class Art
{
    public const int Blur = 160; // esta largura devolve a imagem desfocada, para fundos
    // O que se descobre de cada imagem: a cor mais viva, onde está o assunto, se é escura e a parte que não é transparente.
    public record Facts(Color? Tint, double Focus, bool Dark, Rect Solid);
    class Entry { public Bitmap? Image; public long Used, Frame; public double Ready; }
    static readonly Dictionary<(string, int), Entry> All = [];
    static readonly Dictionary<string, Facts> Known = [];
    static readonly SemaphoreSlim Slots = new(3);
    static readonly Dictionary<string, PixelSize> Sizes = []; // tamanho do arquivo
    static int Level => Store.All.Look.Sharp; // 0 Leve, 1 Alta, 2 Máxima
    static readonly int[] Steps = [300, 450, 600, 960, 1440];
    static long _clock;
    public static long Frame; // o que foi desenhado agora nunca é descartado
    public static event Action? Loaded;
    public static double Now => System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;

    public static (Bitmap? Image, double Alpha) Get(string? file, int width)
    {
        if (file == null) return (null, 0);
        if (!All.TryGetValue((file, width), out var e))
        {
            All[(file, width)] = e = new Entry();
            _ = Load(file, width, e);
        }
        return Shown(e);
    }
    static (Bitmap?, double) Shown(Entry e)
    {
        e.Used = ++_clock; e.Frame = Frame;
        return (e.Image, e.Image == null ? 0 : Math.Min(1, (Now - e.Ready) / 0.18));
    }

    // A imagem no tamanho em que vai aparecer, em pontos da tela, sem passar do que o arquivo tem.
    // Enquanto a maior não chega, serve a menor que já estiver carregada.
    public static (Bitmap? Image, double Alpha) Fit(string? file, double dots, int light)
    {
        if (file == null) return (null, 0);
        // No nível leve, um tamanho só para tudo.
        if (Level == 0) return Get(file, light);
        if (Sizes.TryGetValue(file, out var full)) dots = Math.Min(dots, full.Width);
        int want = Array.FindIndex(Steps, s => s >= dots * 0.9);
        if (want < 0) want = Steps.Length - 1;
        for (int i = want; i < Steps.Length; i++) if (All.TryGetValue((file, Steps[i]), out var e) && e.Image != null) return Before(file, want) ? (Shown(e).Item1, 1) : Shown(e);
        var now = Get(file, Steps[want]);
        for (int i = want - 1; i >= 0; i--) if (All.TryGetValue((file, Steps[i]), out var e) && e.Image != null) return Shown(e);
        return now;
    }
    static bool Before(string file, int want) { for (int i = 0; i < want; i++) if (All.TryGetValue((file, Steps[i]), out var e) && e.Image != null) return true; return false; }
    public static Bitmap? Any(string? file) { if (file != null) foreach (int s in Steps) if (All.TryGetValue((file, s), out var e) && e.Image != null) return Shown(e).Item1; return null; }
    // Nenhum tamanho dela abriu.
    public static bool Failed(string? file) => file == null || Steps.Any(s => All.TryGetValue((file, s), out var e) && e.Ready > 0 && e.Image == null);
    // Quanto a imagem é mais larga que alta.
    public static double Shape(string file, double guess) => Sizes.TryGetValue(file, out var s) ? s.Width / (double)s.Height : guess;
    // Já terminou, com ou sem imagem.
    public static bool Done(string? file, int width) => file == null || All.TryGetValue((file, width), out var e) && e.Ready > 0;
    public static Facts? About(string? file) => file != null && Known.TryGetValue(file, out var f) ? f : null;

    // Pincel guardado por imagem: arredondar com ele é bem mais leve que recortar a cada quadro.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Bitmap, IBrush> Brushes = [], Discs = [];
    public static IBrush Brush(Bitmap b) => Brushes.GetValue(b, i => new ImageBrush(i) { Stretch = Stretch.UniformToFill }.ToImmutable());
    // Quadrado em volta do assunto da arte, para os discos.
    public static IBrush Disc(Bitmap b, double focus) => Discs.GetValue(b, i =>
    {
        double part = Math.Min(1, i.Size.Height / i.Size.Width);
        return new ImageBrush(i) { Stretch = Stretch.UniformToFill, SourceRect = new RelativeRect(Math.Clamp(focus - part / 2, 0, 1 - part), 0, part, 1, RelativeUnit.Relative) }.ToImmutable();
    });

    public static long Bytes => All.Values.Sum(e => e.Image is { } b ? (long)b.PixelSize.Width * b.PixelSize.Height * 4 : 0);
    public static void Forget() { foreach (var k in All.Where(p => p.Value.Image == null && p.Value.Ready > 0).Select(p => p.Key).ToList()) All.Remove(k); }

    static async Task Load(string file, int width, Entry e)
    {
        await Slots.WaitAsync();
        Bitmap? b = null;
        Facts? facts = null;
        PixelSize full = default;
        bool ask = width != Blur && !Known.ContainsKey(file);
        try
        {
            b = await Task.Run(() =>
            {
                using var s = File.OpenRead(file);
                // Ampliar ao carregar só gastaria memória.
                using (var c = SkiaSharp.SKCodec.Create(file)) if (c != null) full = new PixelSize(c.Info.Width, c.Info.Height);
                var i = Bitmap.DecodeToWidth(s, width == Blur || full.Width == 0 ? width : Math.Min(width, full.Width), BitmapInterpolationMode.HighQuality);
                if (ask) facts = Study(i, file.EndsWith(".png"));
                return width == Blur ? Soften(i) : i;
            });
        }
        catch (Exception x) when (x is IOException or ArgumentException or InvalidOperationException or NotSupportedException) { }
        finally { Slots.Release(); }
        Dispatcher.UIThread.Post(() =>
        {
            e.Image = b;
            e.Ready = Now;
            if (facts != null) Known[file] = facts;
            if (full.Width > 0) Sizes[file] = full;
            Trim();
            Loaded?.Invoke();
        });
    }

    // Três fundos de tela inteira e um limite em MB para as demais, sem tirar o que está à vista.
    static void Trim()
    {
        var big = All.Where(p => p.Key.Item2 > 1800 && p.Value.Image != null).OrderBy(p => p.Value.Used).ToList();
        foreach (var p in big.Take(big.Count - 3)) Drop(p);
        long over = -(Level switch { 0 => 32L, 2 => 128, _ => 64 } << 20);
        var rest = All.Where(p => p.Key.Item2 <= 1800 && p.Value.Image != null).OrderBy(p => p.Value.Used).ToList();
        foreach (var p in rest) over += Size(p.Value.Image!);
        foreach (var p in rest)
        {
            if (over <= 0 || p.Value.Frame >= Frame) break;
            over -= Size(p.Value.Image!);
            Drop(p);
        }
        static void Drop(KeyValuePair<(string, int), Entry> p) { p.Value.Image!.Dispose(); All.Remove(p.Key); }
        static long Size(Bitmap b) => (long)b.PixelSize.Width * b.PixelSize.Height * 4;
    }

    static unsafe (byte[] Data, int W, int H, bool Rgba) Pixels(Bitmap b)
    {
        int w = b.PixelSize.Width, h = b.PixelSize.Height;
        var d = new byte[w * h * 4];
        fixed (byte* p = d) b.CopyPixels(new PixelRect(0, 0, w, h), (IntPtr)p, d.Length, w * 4);
        return (d, w, h, b.Format == PixelFormats.Rgba8888);
    }

    static Facts Study(Bitmap whole, bool logo)
    {
        Bitmap b = logo ? whole : whole.CreateScaledBitmap(new PixelSize(96, Math.Max(1, (int)(96 * whole.Size.Height / whole.Size.Width))));
        var (d, w, h, rgba) = Pixels(b);
        if (b != whole) b.Dispose();
        int l = w, t = h, r = -1, m = -1, count = 0;
        double light = 0;
        var hue = new double[24]; var sum = new (double R, double G, double B)[24];
        var column = new double[w];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4;
                double B = d[rgba ? i + 2 : i], G = d[i + 1], R = d[rgba ? i : i + 2];
                if (d[i + 3] < 24) continue;
                l = Math.Min(l, x); r = Math.Max(r, x); t = Math.Min(t, y); m = Math.Max(m, y);
                if (d[i + 3] > 200) { count++; light += 0.3 * R + 0.59 * G + 0.11 * B; }
                if (x > 0) column[x] += Math.Abs(G - d[i - 3]);
                double hi = Math.Max(R, Math.Max(G, B)), lo = Math.Min(R, Math.Min(G, B)), span = hi - lo;
                if (span < 40 || hi < 70) continue;
                double a = hi == R ? (G - B) / span : hi == G ? 2 + (B - R) / span : 4 + (R - G) / span;
                int bin = (int)((a + 6) % 6 * 4) % 24;
                double k = span / hi * span;
                hue[bin] += k; sum[bin] = (sum[bin].R + R * k, sum[bin].G + G * k, sum[bin].B + B * k);
            }
        Color? tint = null;
        int best = Array.IndexOf(hue, hue.Max());
        if (hue[best] > w * h * 1.2)
        {
            // Clareia até ficar legível sobre o fundo escuro, mantendo o tom.
            var (R, G, B) = (sum[best].R / hue[best], sum[best].G / hue[best], sum[best].B / hue[best]);
            double up = 235 / Math.Max(R, Math.Max(G, B)); (R, G, B) = (R * up, G * up, B * up);
            double lum = 0.3 * R + 0.59 * G + 0.11 * B, mix = Math.Clamp((125 - lum) / (255 - lum), 0, 0.6);
            tint = Color.FromRgb((byte)(R + (255 - R) * mix), (byte)(G + (255 - G) * mix), (byte)(B + (255 - B) * mix));
        }
        // Onde há mais detalhe costuma estar o personagem. O meio leva uma leve vantagem.
        double focus = 0.5, top = -1;
        for (int x = 0; x + h <= w; x++)
        {
            double e = 0; for (int i = x; i < x + h; i++) e += column[i];
            double mid = (x + h / 2.0) / w; e *= 1 - 0.35 * Math.Abs(mid - 0.5);
            if (e > top) { top = e; focus = mid; }
        }
        var solid = r < l ? new Rect(0, 0, 1, 1) : new Rect(l / (double)w, t / (double)h, (r - l + 1) / (double)w, (m - t + 1) / (double)h);
        return new Facts(tint, focus, count > 0 && light / count < 70, solid);
    }

    static unsafe Bitmap Soften(Bitmap b)
    {
        var (d, w, h, _) = Pixels(b);
        var o = new byte[d.Length];
        const int r = 5;
        for (int pass = 0; pass < 3; pass++)
        {
            Line(d, o, h, w, w * 4, 4);
            Line(o, d, w, h, 4, w * 4);
        }
        fixed (byte* p = d)
        {
            var soft = new Bitmap(b.Format ?? PixelFormats.Bgra8888, AlphaFormat.Premul, (IntPtr)p, b.PixelSize, new Vector(96, 96), w * 4);
            b.Dispose();
            return soft;
        }
        static void Line(byte[] from, byte[] to, int lines, int n, int next, int step)
        {
            for (int y = 0; y < lines; y++)
                for (int k = 0; k < 4; k++)
                {
                    int at = y * next + k, sum = 0;
                    for (int i = -r; i <= r; i++) sum += from[at + Math.Clamp(i, 0, n - 1) * step];
                    for (int x = 0; x < n; x++)
                    {
                        to[at + x * step] = (byte)((sum + r) / (2 * r + 1));
                        sum += from[at + Math.Min(x + r + 1, n - 1) * step] - from[at + Math.Max(x - r, 0) * step];
                    }
                }
        }
    }
}
