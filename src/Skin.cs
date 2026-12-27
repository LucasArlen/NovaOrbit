using SkiaSharp;

namespace NovaLauncher;

// A roupa do menu rápido: a do Nova (eclipse) ou a de um dos visuais do NovaHud, para quem usa os dois.
// A órbita, os comandos e o tamanho são sempre os mesmos.
public sealed record Skin(int Kind, SKColor Accent, SKColor Panel, SKColor Slot, SKColor Line, string? Font)
{
    public const int Eclipse = 1, Capsule = 2, Nvidia = 3, Amd = 4, Classic = 5, Retro = 6;
    public static readonly string[] Names = ["Do NovaHud", "Eclipse", "Cápsula", "NVIDIA", "AMD", "Clássico", "Retrô"];
    static readonly SKColor[] Tones = [new(0xF3, 0xEC, 0xDC), new(0xFF, 0xB3, 0x3D), new(0x5E, 0xB8, 0xFF), new(0x6F, 0xE3, 0x8A), new(0xB0, 0x8C, 0xFF), new(0xFF, 0x7F, 0xC4)];
    static readonly string Home = Path.Combine(Environment.GetEnvironmentVariable("NOVA_HUD") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NovaHud"));
    public static bool HasHud => File.Exists(Path.Combine(Home, "NovaHud.ini"));

    // O formato é sempre o do disco do Nova, e o estilo só dá as cores. Quem quiser as peças do HUD pede "Do estilo".
    public bool Own { get; init; }
    public int Form => Own ? Kind : Eclipse;
    public bool Bare => Form == Retro;
    public static readonly SKColor Night = new(0x07, 0x08, 0x0C), White = new(0xF4, 0xF6, 0xF8);

    // Só lê o arquivo de ajustes do NovaHud. Um jogo com perfil próprio lá também o tem aqui.
    public static Skin Pick(int wear, SKColor own, string? exe, bool shaped = false)
    {
        var hud = Read(exe);
        int kind = wear;
        if (wear is < 1 or > 6) kind = hud == null || !hud.TryGetValue("visual", out string? look) ? Eclipse : look switch { "1" => Classic, "2" => Capsule, "3" => Nvidia, "4" => Amd, "5" => Retro, _ => Eclipse };
        int tone = hud != null && hud.TryGetValue("cor", out string? c) && int.TryParse(c, out int n) ? n : 0;
        SKColor warm = tone >= 1 && tone <= Tones.Length ? Tones[tone - 1] : new(0xF4, 0xD0, 0x78);
        string font = hud != null && hud.TryGetValue("fonte", out string? f) && f != "" ? f : "Bahnschrift";
        Skin worn = kind switch
        {
            Capsule => new(kind, warm, new(0x10, 0x14, 0x17), new(0x1A, 0x20, 0x24), new(0x33, 0x3A, 0x3D), font),
            Nvidia => new(kind, new(0x76, 0xB9, 0x00), new(0x0B, 0x0E, 0x0C), new(0x26, 0x2A, 0x28), new(0x2E, 0x33, 0x30), font),
            Amd => new(kind, new(0xF2, 0x4A, 0x2A), new(0x15, 0x0D, 0x0C), new(0x2B, 0x1C, 0x19), new(0x3E, 0x27, 0x22), font),
            Classic => new(kind, warm, new(0x0F, 0x12, 0x15), new(0x1D, 0x22, 0x26), new(0x2E, 0x34, 0x38), font),
            Retro when !shaped => new(kind, new(0xFF, 0xC5, 0x6B), Night, new(0x18, 0x1B, 0x22), new(0x33, 0x38, 0x42), font),
            Retro => new(kind, new(0xFF, 0xC5, 0x6B), SKColors.Transparent, SKColors.Transparent, new(0xA9, 0xB2, 0xBC), font),
            _ => new(Eclipse, own, new(0x12, 0x14, 0x15), new(0x1C, 0x1F, 0x21), new(0x2C, 0x31, 0x33), null)
        };
        return worn with { Own = shaped };
    }

    static Dictionary<string, string>? Read(string? exe)
    {
        try
        {
            string all = Path.Combine(Home, "NovaHud.ini"), one = exe != null ? Path.Combine(Home, "perfis", exe + ".ini") : all;
            if (!File.Exists(all)) return null;
            var o = new Dictionary<string, string>();
            foreach (string l in File.ReadAllLines(File.Exists(one) ? one : all)) if (l.IndexOf('=') is > 0 and var i) o[l[..i].Trim()] = l[(i + 1)..].Trim();
            return o;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
    }

    public SKTypeface? Face(int weight)
    {
        if (Font == null) return null;
        foreach (string name in new[] { Font, "Bahnschrift" })
            if (SKFontManager.Default.MatchFamily(name, new SKFontStyle(weight, 5, SKFontStyleSlant.Upright)) is { } t) { if (t.FamilyName.StartsWith(name, StringComparison.OrdinalIgnoreCase)) return t; t.Dispose(); }
        return null;
    }

    // --- formas ---
    public static SKPath Poly(params float[] p)
    {
        var path = new SKPath();
        path.MoveTo(p[0], p[1]);
        for (int i = 2; i < p.Length; i += 2) path.LineTo(p[i], p[i + 1]);
        path.Close();
        return path;
    }

    // O corpo do menu, com o centro da órbita em 0,0 na borda de baixo da tela.
    public SKPath Body()
    {
        if (Form == Nvidia) return Poly(-292, -276, -222, -346, 292, -346, 292, 40, -292, 40);
        if (Form == Amd) return Poly(-292, -268, -214, -346, 214, -346, 292, -268, 292, 40, -292, 40);
        var path = new SKPath();
        if (Form == Classic) path.AddRoundRect(SKRect.Create(-292, -346, 584, 420), 26, 26);
        else path.AddCircle(0, 0, 360);
        return path;
    }

    // A peça de cada opção.
    public SKPath Button(float x, float y, float r)
    {
        if (Form == Nvidia) return Poly(x - r * 0.78f, y - r * 0.86f, x + r * 1.18f, y - r * 0.86f, x + r * 0.78f, y + r * 0.86f, x - r * 1.18f, y + r * 0.86f);
        if (Form == Amd) return Poly(x - r * 0.72f, y - r * 0.88f, x + r * 0.72f, y - r * 0.88f, x + r * 1.2f, y, x + r * 0.72f, y + r * 0.88f, x - r * 0.72f, y + r * 0.88f, x - r * 1.2f, y);
        var path = new SKPath();
        if (Form == Classic) path.AddRoundRect(SKRect.Create(x - r * 0.94f, y - r * 0.94f, r * 1.88f, r * 1.88f), r * 0.28f, r * 0.28f);
        else if (Form == Capsule) path.AddRoundRect(SKRect.Create(x - r * 1.16f, y - r * 0.86f, r * 2.32f, r * 1.72f), r * 0.7f, r * 0.7f);
        else path.AddCircle(x, y, r);
        return path;
    }

    // As plaquinhas dos cantos.
    public SKPath Plate(SKRect r)
    {
        float cut = r.Height * 0.3f;
        if (Form == Nvidia) return Poly(r.Left + cut, r.Top, r.Right, r.Top, r.Right, r.Bottom - cut, r.Right - cut, r.Bottom, r.Left, r.Bottom, r.Left, r.Top + cut);
        if (Form == Amd) return Poly(r.Left, r.Top, r.Right, r.Top, r.Right, r.Bottom - cut, r.Right - cut, r.Bottom, r.Left + cut, r.Bottom, r.Left, r.Bottom - cut);
        var path = new SKPath();
        float round = Form == Classic ? r.Height * 0.2f : r.Height / 2;
        path.AddRoundRect(r, round, round);
        return path;
    }

    // Os traços do anel: barras inclinadas na NVIDIA, setas na AMD, riscos finos na Cápsula. Os acesos mostram a medida.
    public void Marks(SKCanvas c, SKPaint p, float ring, double gauge, Func<SKColor, double, SKColor> clear)
    {
        int n = Form == Nvidia ? 40 : Form == Amd ? 26 : 90;
        float rise = Form == Capsule ? 9 : 13;
        for (int i = 0; i < n; i++)
        {
            double at = (i + 0.5) / n;
            bool on = at <= gauge;
            p.Color = on ? clear(Accent, Form == Nvidia ? 0.45 + 0.55 * at : 1) : clear(Line, 1);
            c.Save();
            c.RotateDegrees((float)(at * 180 - 90));
            c.Translate(0, -ring);
            using var one = Form == Nvidia ? Poly(-1.5f, -rise / 2, 5.5f, -rise / 2, 1.5f, rise / 2, -5.5f, rise / 2)
                : Form == Amd ? Poly(-4.5f, -rise / 2, 0, -rise / 2, 6, 0, 0, rise / 2, -4.5f, rise / 2, 1.5f, 0)
                : Poly(-1.1f, -rise / 2, 1.1f, -rise / 2, 1.1f, rise / 2, -1.1f, rise / 2);
            c.DrawPath(one, p);
            c.Restore();
        }
    }
}
