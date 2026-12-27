using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Threading;

namespace NovaLauncher;

public enum Act { Left, Right, Up, Down, Play, Back, Favorite, Previous, Next, Mode, Search, Menu, Look, PageUp, PageDown, Quick, Find, Home, Renew }

// Conta os quadros de verdade, na hora em que são desenhados.
class FrameProbe(Rect r) : ICustomDrawOperation
{
    public static List<long>? Times;
    public Rect Bounds => r;
    public bool HitTest(Point p) => false;
    public bool Equals(ICustomDrawOperation? o) => false;
    public void Dispose() { }
    public void Render(ImmediateDrawingContext c) => Times?.Add(System.Diagnostics.Stopwatch.GetTimestamp());
}

public abstract partial class View : Control
{
    protected static readonly Color Black = Color.Parse("#0B0C0D");
    protected static readonly IBrush Back = Solid("#0B0C0D"), Slot = Solid("#1C1F21"), Line = Solid("#25292B");
    protected static readonly IBrush Ink = Solid("#F3F2EE"), Soft = Solid("#A3A6A6"), Faint = Solid("#6C7071"), OnGold = Solid("#17130A");
    protected static readonly IBrush Mist = Solid("#D2D3CF"); // texto de apoio por cima da arte
    protected static readonly IBrush Warn = Solid("#F0604D");
    protected static readonly IBrush Pill = new ImmutableSolidColorBrush(Color.FromArgb(38, 255, 255, 255));
    protected static readonly IBrush Lit = new ImmutableSolidColorBrush(Color.FromArgb(26, 255, 255, 255)); // sob o mouse
    static readonly FontFamily Plain = new(Fonts[0].Family + ", Segoe UI Symbol");
    static string _letters = "";
    static FontFamily _face = FontFamily.Default;
    static FontFamily Face { get { if (_letters != Letters) _face = new(_letters = Letters); return _face; } }
    string _wrote = "";
    static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");
    readonly Dictionary<(string, double, int, IBrush, double), FormattedText> _texts = [];
    TimeSpan? _last;
    bool _running;
    double _shut;

    public Shell Shell = null!;
    public bool Console;
    public abstract Game? Current { get; }

    static IBrush Solid(string c) => new ImmutableSolidColorBrush(Color.Parse(c));
    protected static double Ease(double t) => t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
    protected static double Toward(double from, double to, double dt, double speed) => Math.Abs(to - from) < 0.0005 ? to : from + (to - from) * (1 - Math.Exp(-dt * speed));

    protected View()
    {
        ClipToBounds = true;
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.MediumQuality);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Art.Loaded += Kick; Kick(); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { Art.Loaded -= Kick; _running = false; _last = null; base.OnDetachedFromVisualTree(e); }
    protected override void OnSizeChanged(SizeChangedEventArgs e) { base.OnSizeChanged(e); _texts.Clear(); _blocks.Clear(); Kick(); }

    public double? Held; public void Freeze(double at) { Held = at > 0 ? at : null; _shut = at; Kick(); } // para a prova
    // Só há quadros enquanto algo se move: parado, o custo é zero.
    double _fadeUntil;
    // Já começa fechado, para se abrir na volta de um jogo.
    public void Shut() { _shut = 1; _dawn = 0; }
    public void Kick()
    {
        _fadeUntil = Art.Now + 0.25;
        if (_running || TopLevel.GetTopLevel(this) is not { } top) return;
        _running = true;
        top.RequestAnimationFrame(Tick);
    }

    void Tick(TimeSpan now)
    {
        if (!_running || TopLevel.GetTopLevel(this) is not { } top) { _running = false; return; }
        double dt = _last is { } l ? Math.Min(0.05, (now - l).TotalSeconds) : 0;
        _last = now;
        bool more = Step(dt) || Art.Now < _fadeUntil;
        more |= Tone(Current, dt) | Scene(Current, dt);
        more |= Drifting(dt);
        double open = Styling ? 1 : 0;
        _slide = Toward(_slide, open, dt, 16);
        more |= _slide != open;
        // As dicas do rodapé não valem com um disco aberto: saem de cena e voltam quando ele fecha.
        double tips = Covered ? 0 : 1;
        _tips = Toward(_tips, tips, dt, 18);
        more |= _tips != tips;
        if (_whirl != 0) { _whirl = Toward(_whirl, 0, dt, 13); more = true; }
        double shut = Held ?? (Shell.Waiting ? 1 : 0);
        if (_shut != shut)
        {
            _shut = shut > _shut ? Math.Min(1, _shut + dt / 1.1) : Math.Max(0, _shut - dt / 0.9);
            more = true;
        }
        if (_shut > 0 && _dawn < 1) { _dawn = Math.Min(1, _dawn + dt / 0.9); more = true; }
        InvalidateVisual();
        if (more) top.RequestAnimationFrame(Tick); else { _running = false; _last = null; Shell.Rest(); }
    }

    protected double _tips = 1;
    protected virtual bool Covered => Styling || Shell.Disc;
    public double Tips => _tips; // para a prova
    protected abstract bool Step(double dt);
    protected abstract void Draw(DrawingContext c, double w, double h);
    public abstract void Do(Act a);
    public virtual void Typed(string s) { }
    public virtual void Refresh() => Kick();

    protected void Launch() => Shell.Play();
    // O que o A faz com este jogo. Adicionado à mão e sem o executável, nada.
    protected static string? Verb(Game g) => g.Playing ? "Continuar" : g.Installed ? "Jogar" : g.Source is Manual ? null : "Instalar";
    protected bool Launching => Shell.Waiting || _shut > 0;
    // 0 a 1 enquanto o eclipse se fecha; volta a 0 se a espera for cancelada.
    protected double Closing => Ease(_shut);

    // --- reação ao mouse ---
    // Cada desenho anota o que responde ao mouse; só se redesenha quando ele passa de uma coisa para outra.
    readonly List<Rect> _warm = [];
    Point? _mouse;
    int _warmed = -1;
    protected bool Warm(Rect r) { _warm.Add(r); return Shell.Seen && _mouse is { } p && r.Contains(p); }
    public void Hover(Point? p) { _mouse = p; int at = p is { } q ? _warm.FindLastIndex(r => r.Contains(q)) : -1; if (at != _warmed) { _warmed = at; Kick(); } }
    protected override void OnPointerMoved(Avalonia.Input.PointerEventArgs e) { base.OnPointerMoved(e); Hover(e.GetPosition(this)); }
    protected override void OnPointerExited(Avalonia.Input.PointerEventArgs e) { base.OnPointerExited(e); Hover(null); }

    public override void Render(DrawingContext c)
    {
        _warm.Clear();
        double w = Bounds.Width, h = Bounds.Height;
        Art.Frame++;
        if (_wrote != Letters) { _wrote = Letters; _texts.Clear(); _blocks.Clear(); }
        Dots = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        c.FillRectangle(Back, new Rect(0, 0, w, h));
        Draw(c, w, h);
        StylePanel(c, w, h);
        if (_shut > 0) Passage(c, w, h); else _waned = false;
        c.Custom(new FrameProbe(new Rect(0, 0, w, h)));
    }

    protected FormattedText Text(string s, double size, IBrush b, int weight = 400, double max = 0)
    {
        if (_texts.TryGetValue((s, size, weight, b, max), out var t)) return t;
        if (_texts.Count > 400) _texts.Clear();
        // Nem toda fonte tem os símbolos: eles saem sempre na padrão.
        t = new FormattedText(s, Pt, FlowDirection.LeftToRight, new Typeface(s.AsSpan().ContainsAny(Keys.Signs) ? Plain : Face, FontStyle.Normal, (FontWeight)weight), size, b);
        if (max > 0) { t.MaxTextWidth = max; t.MaxLineCount = 1; t.Trimming = TextTrimming.CharacterEllipsis; }
        return _texts[(s, size, weight, b, max)] = t;
    }

    protected static void Center(DrawingContext c, FormattedText t, double x, double y) => c.DrawText(t, new Point(x - t.Width / 2, y));

    protected static double Dots = 1; // pontos da tela por unidade
    protected const int LogoWide = 960;
    protected static void Cover(DrawingContext c, Game g, Rect r, double radius, double opacity, bool fill = false)
    {
        var (img, a) = Art.Fit(g.Cover, r.Width * Dots * (fill ? Math.Max(1, Art.Shape(g.Cover ?? "", 1)) : 1), r.Width * Dots > 420 ? 600 : 300);
        using var _ = c.PushOpacity(opacity);
        if (img != null && a >= 1) g.Seen = g.Cover;
        // A capa mudou: a anterior fica até a nova aparecer por cima.
        if (a < 1) c.DrawRectangle(g.Seen != g.Cover && !fill && Art.Any(g.Seen) is { } last && last.Size.Height > last.Size.Width * 1.39 ? Art.Brush(last) : Slot, null, r, radius, radius);
        // Sem capa, ou com um arquivo que não abre.
        if (g.Cover == null || img == null && Art.Failed(g.Cover))
        {
            // Sem capa: o ícone do jogo, se houver, e o nome embaixo.
            var (icon, ia) = Art.Get(g.Icon, 300);
            // As cores do próprio ícone, desfocadas, no lugar da caixa lisa.
            if (Art.Get(g.Icon, Art.Blur) is { Image: { } haze } soft) using (c.PushOpacity(soft.Alpha * 0.34)) c.DrawRectangle(Art.Brush(haze), null, r, radius, radius);
            double low = 0;
            if (icon != null)
            {
                double side = r.Width * 0.56, k = side / Math.Max(icon.Size.Width, icon.Size.Height);
                using (c.PushOpacity(ia)) c.DrawImage(icon, new Rect(r.Center.X - icon.Size.Width * k / 2, r.Y + r.Height * (fill ? 0.5 : 0.36) - icon.Size.Height * k / 2, icon.Size.Width * k, icon.Size.Height * k));
                low = r.Height * 0.24;
            }
            // Num disco não cabe o nome junto do ícone.
            if (fill && icon != null) return;
            var t = new FormattedText(g.Name, Pt, FlowDirection.LeftToRight, new Typeface(Face, FontStyle.Normal, FontWeight.SemiBold), Math.Max(8, r.Width * 0.105), Ink)
                { MaxTextWidth = r.Width * 0.82, MaxLineCount = 4, Trimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center };
            c.DrawText(t, new Point(r.X + r.Width * 0.09, r.Center.Y - t.Height / 2 + low));
        }
        if (img == null) return;
        using var __ = c.PushOpacity(a);
        double tall = r.Width * img.Size.Height / img.Size.Width;
        if (fill || tall > r.Height * 0.93) { c.DrawRectangle(Art.Brush(img), null, r, radius, radius); return; }
        // Caixas de console são mais largas: aparece inteira, sobre fundo liso, sem cortar o título.
        c.DrawRectangle(Slot, null, r, radius, radius);
        c.DrawImage(img, new Rect(r.X, r.Center.Y - tall / 2, r.Width, tall));
    }

    // Preenche a área. O assunto da arte fica à direita do meio, longe do nome do jogo.
    protected static void Fill(DrawingContext c, Bitmap b, Rect to, double focus = 0.5, double at = 0.5, double zoom = 1)
    {
        double k = Math.Max(to.Width / b.Size.Width, to.Height / b.Size.Height), w = to.Width / k, h = to.Height / k;
        var from = new Rect(Math.Clamp(b.Size.Width * focus - w * at, 0, b.Size.Width - w), (b.Size.Height - h) * 0.25, w, h);
        c.DrawImage(b, zoom == 1 ? from : new Rect(from.X + w * (1 - 1 / zoom) * at, from.Y + h * (1 - 1 / zoom) * 0.4, w / zoom, h / zoom), to);
    }

    // --- cena: a arte do jogo atual, trocando suavemente ---
    // Só troca quando a nova já está pronta, e não carrega nada enquanto se passa depressa pelos jogos.
    Game? _was, _now, _want;
    double _mix = 1, _rest;

    // Arte em movimento, só para quem ligar: aproxima 7% em 14 segundos e para. Depois disso, custo zero de novo.
    double _drift, _drifted;
    bool Drifting(double dt)
    {
        if (!Taste.Drift || Blurred || _now == null) { _drift = _drifted = 0; return false; }
        if (_drift >= 1 || Launching) return false;
        _drift = Math.Min(1, _drift + dt / 14);
        return true;
    }
    static double Zoom(double t) => 1 + 0.07 * Math.Sin(t * Math.PI / 2);

    protected virtual bool Blurred => false;
    protected virtual bool Ringed => false; // a tela já tem um anel, e a passagem só o leva até o centro
    static string? Wide(Game g) => g.Big ?? g.Hero;
    protected int Broadest => Taste.Sharp == 0 ? 1920 : Math.Clamp((int)(Bounds.Width * (TopLevel.GetTopLevel(this)?.RenderScaling ?? 1)), 1920, 3440);
    int Width_(Game g) => g.Big != null ? Broadest : 1920;
    (string? File, int Width) Source(Game g) => Wide(g) == null ? (g.Cover ?? g.Icon, Art.Blur) : Blurred ? (g.Hero ?? g.Big, Art.Blur) : (Wide(g), Width_(g));

    bool Scene(Game? g, double dt)
    {
        // A lista foi relida: é o mesmo jogo, sem trocar de cena.
        if (g != null && g.Key == _now?.Key) { if (_want == _now) _want = g; _now = g; }
        if (g != _want) { _want = g; _rest = 0; }
        _rest += dt;
        if (_mix < 1) { _mix = Math.Min(1, _mix + dt / 0.4); return true; }
        if (_want == _now)
        {
            // Na qualidade máxima, quem fica parado num jogo ganha o fundo dele em alta.
            if (Taste.Sharp != 2 || Blurred || _now == null || _now.Large) return false;
            if (_rest < 0.7) return true;
            _now.Large = true;
            Shell.Larger(_now);
            return false;
        }
        if (_want != null && _now != null && _rest < 0.11) return true;
        if (_want != null) { var (f, w) = Source(_want); Art.Get(f, w); if (!Art.Done(f, w)) return false; }
        _was = _now; _now = _want; _mix = 0;
        _drifted = _drift; _drift = 0;
        return true;
    }

    protected void Backdrop(DrawingContext c, Rect to, double opacity = 1)
    {
        if (_mix < 1) One(_was, opacity, Zoom(_drifted));
        One(_now, opacity * Ease(_mix), Zoom(_drift));
        void One(Game? g, double o, double zoom)
        {
            if (g == null || o <= 0) return;
            var (f, w) = Source(g);
            var (img, _) = Art.Get(f, w);
            // A versão em alta acabou de chegar da internet: segue com a comum até ela carregar.
            if (img == null && w != Art.Blur && f == g.Big && g.Hero != null) img = Art.Get(g.Hero, 1920).Image;
            using var __ = c.PushOpacity(o);
            // Sem arte: escurece junto, para não sobrar a do jogo anterior.
            if (img == null) c.FillRectangle(Back, to); else Fill(c, img, to, w == Art.Blur ? 0.5 : Art.About(f)?.Focus ?? 0.5, 0.66, zoom);
        }
    }

    protected static readonly double[] Dim = [0, 0.32, 0.58];
    protected static IBrush Fade(bool across, params (double At, double Alpha)[] stops)
    {
        var b = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = across ? new RelativePoint(1, 0, RelativeUnit.Relative) : new RelativePoint(0, 1, RelativeUnit.Relative) };
        foreach (var (at, alpha) in stops) b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(alpha * 255), Black.R, Black.G, Black.B), at));
        return b.ToImmutable();
    }

    // --- nome do jogo: o logo oficial quando existe e dá para ler no escuro; senão, texto grande ---
    protected double Title(DrawingContext c, Game g, Rect box, double size, bool centered, int lines = 2, bool low = false)
    {
        if (Taste.Logo && g.Logo != null)
        {
            var (img, a) = Art.Get(g.Logo, LogoWide);
            var about = Art.About(g.Logo);
            if (!Art.Done(g.Logo, LogoWide)) return box.Width * 0.6;
            if (img != null && (g.MyLogo || about is { Dark: false }) && about != null)
            {
                var from = new Rect(about.Solid.X * img.Size.Width, about.Solid.Y * img.Size.Height, about.Solid.Width * img.Size.Width, about.Solid.Height * img.Size.Height);
                double k = Math.Min(box.Width / from.Width, box.Height / from.Height), w = from.Width * k, h = from.Height * k;
                using (c.PushOpacity(a)) c.DrawImage(img, from, new Rect(centered ? box.Center.X - w / 2 : box.X, low ? box.Bottom - h : box.Center.Y - h / 2, w, h));
                return w;
            }
        }
        var t = Block(g.Name, size, box.Width, lines, centered);
        c.DrawText(t, new Point(box.X, low ? box.Bottom - t.Height : box.Center.Y - t.Height / 2));
        return centered ? box.Width : t.Width;
    }

    readonly Dictionary<(string, double, double, bool), FormattedText> _blocks = [];
    protected FormattedText Block(string s, double size, double width, int lines, bool centered, int weight = 600, IBrush? ink = null)
    {
        if (_blocks.TryGetValue((s, size, width, centered), out var t)) return t;
        if (_blocks.Count > 60) _blocks.Clear();
        return _blocks[(s, size, width, centered)] = new FormattedText(s, Pt, FlowDirection.LeftToRight, new Typeface(Face, FontStyle.Normal, (FontWeight)weight), size, ink ?? Ink)
            { MaxTextWidth = width, MaxLineCount = lines, Trimming = TextTrimming.CharacterEllipsis, TextAlignment = centered ? TextAlignment.Center : TextAlignment.Left };
    }

    // A arte dentro de um círculo. Sem arte larga, usa a capa.
    protected void Disc(DrawingContext c, Game g, Point m, double r, double opacity)
    {
        if (opacity <= 0) return;
        var box = new Rect(m.X - r, m.Y - r, r * 2, r * 2);
        string? f = g.Hero ?? g.Big;
        if (f == null) { Cover(c, g, box, r, opacity, true); return; }
        using var _ = c.PushOpacity(opacity);
        var (img, a) = Art.Fit(f, r * 2 * Dots * Art.Shape(f, 3.1), 960);
        if (a < 1) c.DrawEllipse(Slot, null, m, r, r);
        if (img == null) return;
        // Perto, usa a versão grande se ela já estiver carregada.
        if (r > 200 && g == _now && !Blurred && Wide(g) == f && Art.Get(f, Width_(g)).Image is { } sharp) img = sharp;
        using (c.PushOpacity(a)) c.DrawEllipse(Art.Disc(img, Art.About(f)?.Focus ?? 0.5), null, m, r, r);
    }

    static readonly IBrush Dusk_ = Fade(false, (0.34, 0), (0.62, 0.5), (1, 0.86));

    // Um planeta: o fundo do jogo no círculo e o logo por cima, na parte de baixo. Sem logo, o nome escrito.
    // Os vizinhos são uma imagem já montada, feita uma vez: só o do centro é desenhado peça por peça.
    protected void Planet(DrawingContext c, Game g, Point m, double r, double opacity, double name = 1)
    {
        if (opacity <= 0) return;
        using var _ = c.PushOpacity(opacity);
        int side = (int)Math.Ceiling(Bounds.Height / 1440 * 300 * Dots);
        if (r * 2 * Dots <= side + 1 && Small(g, side) is { } ready) { c.DrawEllipse(ready, null, m, r, r); return; }
        Disc(c, g, m, r, 1);
        c.DrawEllipse(Dusk_, null, m, r, r);
        if (name > 0) using (c.PushOpacity(name)) Name(c, g, m, r, side * 1.8 > 660 ? LogoWide : 600);
    }

    static readonly Dictionary<string, (string Look, IBrush Brush)> Smalls = [];
    static long _built;
    IBrush? Small(Game g, int side)
    {
        if ((g.Hero ?? g.Big) is not { } f) return null;
        string look = $"{f}|{g.Logo}|{g.Name}|{side}";
        if (Smalls.TryGetValue(g.Key, out var had) && had.Look == look) return had.Brush;
        // Só monta quando as duas imagens já chegaram.
        var (img, a) = Art.Get(f, side > 330 ? 1440 : 960);
        if (img == null || a < 1 || g.Logo != null && !Art.Done(g.Logo, 300)) { if (g.Logo != null) Art.Get(g.Logo, 300); return null; }
        // Um por quadro: montar todos de uma vez travaria a tela por um instante.
        if (_built == Art.Frame) { Kick(); return null; }
        _built = Art.Frame;
        var b = new RenderTargetBitmap(new PixelSize(side, side));
        using (var d = b.CreateDrawingContext())
        {
            var all = new Rect(0, 0, side, side);
            using (d.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality }))
            {
                d.FillRectangle(Art.Disc(img, Art.About(f)?.Focus ?? 0.5), all);
                d.FillRectangle(Dusk_, all);
                Name(d, g, all.Center, side / 2.0, 300, true);
            }
        }
        if (Smalls.Count > 16) Smalls.Clear();
        var brush = new ImageBrush(b) { Stretch = Stretch.UniformToFill }.ToImmutable();
        Smalls[g.Key] = (look, brush);
        return brush;
    }

    void Name(DrawingContext c, Game g, Point m, double r, int wide, bool now = false)
    {
        var box = new Rect(m.X - r * 0.69, m.Y + r * 0.08, r * 1.38, r * 0.58);
        if (g.Logo != null)
        {
            var (img, a) = Art.Get(g.Logo, wide);
            var about = Art.About(g.Logo);
            if (!Art.Done(g.Logo, wide)) { if (Art.Any(g.Logo) is not { } less || about == null) return; (img, a) = (less, 1); }
            if (img != null && about != null && (g.MyLogo || !about.Dark))
            {
                var from = new Rect(about.Solid.X * img.Size.Width, about.Solid.Y * img.Size.Height, about.Solid.Width * img.Size.Width, about.Solid.Height * img.Size.Height);
                double k = Math.Min(box.Width / from.Width, box.Height / from.Height), w = from.Width * k, h = from.Height * k;
                using (c.PushOpacity(now ? 1 : a)) c.DrawImage(img, from, new Rect(m.X - w / 2, box.Center.Y - h / 2, w, h));
                return;
            }
        }
        // Escrito sempre no mesmo tamanho e reduzido no desenho: o texto não é refeito a cada quadro.
        var t = Block(g.Name, 62, 500, 2, true);
        double s = box.Width / 500;
        using (c.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation(box.X, box.Center.Y - t.Height * s / 2))) c.DrawText(t, default);
    }

    protected static void Glow(DrawingContext c, Point m, double r, double alpha)
    {
        if (alpha <= 0.01) return;
        Color On(double a) => Color.FromArgb((byte)(a * 255), _accent.R, _accent.G, _accent.B);
        var b = new RadialGradientBrush { RadiusX = RelativeScalar.Parse("50%"), RadiusY = RelativeScalar.Parse("50%"),
            GradientStops = { new GradientStop(On(alpha), 0.55), new GradientStop(On(alpha * 0.35), 0.72), new GradientStop(On(0), 1) } };
        c.DrawEllipse(b, null, m, r * 1.75, r * 1.75);
    }

    // --- passagem: do Nova para o jogo e de volta ---
    double _dawn = 1; // na volta a tela chega toda escura, e a arte amanhece
    protected virtual (Point M, double R) Origin => (new Point(Bounds.Width / 2, Bounds.Height * 0.4), Bounds.Height * 0.24);
    static readonly IBrush Veil = Fade(false, (0, 0.55), (0.45, 0.25), (1, 0.95));

    // A capa de onde a lua nasce: ao jogar ela se arredonda até virar a lua, e na volta a lua vira capa. Nulo onde já é redonda.
    protected virtual (Rect Box, double Corner)? Card => null;
    protected virtual double Thin => 0; // quanto o anel do Palco é mais leve que o da passagem

    // Pequenos planetas dourados em volta de um sol claro, cada um no seu ritmo.
    static void Orbits(DrawingContext c, Point m, double r, double age)
    {
        var line = new Pen(Slot, Math.Max(1, r * 0.007));
        foreach (var (at, speed, size, from) in new[] { (0.28, 1.1, 0.034, 0.0), (0.53, 0.7, 0.05, 2.0), (0.78, 0.45, 0.04, 4.0) })
        {
            c.DrawEllipse(null, line, m, r * at, r * at);
            for (int i = 11; i >= 0; i--)
            {
                double a = age * speed + from - i * 0.045, s = r * size * (1 - i * 0.05);
                using (c.PushOpacity(i == 0 ? 1 : 0.32 * (1 - i / 12.0))) c.DrawEllipse(Gold, null, new Point(m.X + Math.Cos(a) * r * at, m.Y + Math.Sin(a) * r * at), s, s);
            }
        }
        c.DrawEllipse(Ink, null, m, r * 0.085, r * 0.085);
    }

    // Um céu que gira devagar, com cada estrela piscando no seu tempo.
    static void Stars(DrawingContext c, Point m, double r, double age)
    {
        for (int i = 0; i < 80; i++)
        {
            double a = i * 2.39996 + age * 0.1, d = Math.Sqrt((i + 0.5) / 80) * r * 0.92, s = r * (0.0065 + i % 3 * 0.0045);
            using (c.PushOpacity(0.25 + 0.7 * Math.Abs(Math.Sin(age * 0.7 + i * 1.7)))) c.DrawEllipse(i % 3 == 2 ? Gold : Ink, null, new Point(m.X + Math.Cos(a) * d, m.Y + Math.Sin(a) * d), s, s);
        }
    }

    double _wane = -1, _aged; bool _waned;
    void Passage(DrawingContext c, double w, double h)
    {
        if (Current is not { } g) { c.FillRectangle(Back, new Rect(0, 0, w, h)); return; }
        double t = Closing, art = t * Ease(_dawn);
        var all = new Rect(0, 0, w, h);
        using (c.PushOpacity(t)) c.FillRectangle(Back, all);
        if (art > 0) { Backdrop(c, all, art * 0.42); using (c.PushOpacity(t)) c.FillRectangle(Veil, all); }
        // O eclipse sai de onde o jogo estava e vai para o centro enquanto se fecha.
        var (m0, r0) = Origin;
        var m = new Point(m0.X + (w / 2 - m0.X) * t, m0.Y + (h * 0.4 - m0.Y) * t);
        double r = r0 + (h * 0.24 - r0) * t;
        // As fases: fechada, a sombra segue o seu caminho e passeia em volta, deixando ver uma beirada da arte.
        if (t < 1 && !_waned || Taste.Moon > 2) _wane = -1;
        else if (t >= 1) { if (_wane < 0 && _dawn >= 1) _wane = Art.Now; _waned = _wane >= 0; }
        double age = _wane < 0 ? 0 : (t >= 1 ? _aged = Art.Now - _wane : _aged), lit = Ease(Math.Clamp(age / 2.2, 0, 1)) * Math.Clamp((t - 0.35) / 0.65, 0, 1);
        double way = Math.PI - 0.9 + age * 0.42, far = (0.42 + 0.16 * Math.Sin(age * 0.8)) * lit;
        bool phases = Taste.Moon == 0;
        double show = lit; if (!phases) lit = 0;
        var phase = !phases ? default : new Vector(Math.Cos(way), Math.Sin(way)) * far;
        Glow(c, m, r, 0.30 * t * (0.4 + 0.6 * _dawn));
        if (Card is not { } card) { Planet(c, g, m, r * 0.975, 1, 1 - lit); Eclipse(c, m, r, -0.9, t, phase); }
        else
        {
            // Primeiro a forma, depois a sombra: quando o escuro chega, já é uma lua.
            double k = Math.Min(1, t / 0.7); k = k * k * (3 - 2 * k);
            double end = h * 0.24 * 2;
            var from = card.Box.Center;
            var at = new Point(from.X + (w / 2 - from.X) * t, from.Y + (h * 0.4 - from.Y) * t);
            double bw = card.Box.Width + (end - card.Box.Width) * k, bh = card.Box.Height + (end - card.Box.Height) * k, corner = card.Corner + (end / 2 - card.Corner) * k;
            var box = new Rect(at.X - bw / 2, at.Y - bh / 2, bw, bh);
            double line = Outline(card.Box) + (end / 2 * 0.03 - Outline(card.Box)) * k, inside = line * 0.5;
            Cover(c, g, box.Deflate(inside), corner - inside, 1, true);
            // Na lua cheia de sombra, a capa dá lugar ao fundo: sem pedaços de título na parte acesa.
            if (lit > 0 && (g.Hero ?? g.Big) != null) Disc(c, g, at, bw / 2 - inside, lit);
            if (Thin > 0)
            {
                // No Palco o anel já existe atrás da capa: ele se fecha até encontrá-la.
                using (c.PushOpacity(k)) Halo(c, box, corner, -0.9, t, line, 0.92, phase);
                if (k < 1) using (c.PushOpacity((1 - Thin) * (1 - k))) Halo(c, new Rect(m.X - r, m.Y - r, r * 2, r * 2), r, -0.9, 0, r * 0.012, 0.92);
            }
            else using (c.PushOpacity(Ringed ? 1 : Math.Min(1, t * 5))) Halo(c, box, corner, -0.9, t, line, 0.75 + 0.17 * k, phase);
        }
        if (!phases && show > 0) using (c.PushOpacity(show)) if (Taste.Moon == 1) Orbits(c, m, r, age); else Stars(c, m, r, age);
        // Um brilho percorre o anel enquanto se espera.
        if (t > 0.98 && Shell.Waiting)
        {
            double a = Art.Now * 1.5;
            for (int i = 0; i < 14; i++)
            {
                double at = a - i * 0.045, side = r * 0.985;
                using (c.PushOpacity(0.55 * (1 - i / 14.0))) c.DrawEllipse(Ink, null, new Point(m.X + Math.Cos(at) * side, m.Y + Math.Sin(at) * side), h * 0.0034, h * 0.0034);
            }
        }
        double u = h / 1440, late = Math.Clamp((t - 0.55) / 0.45, 0, 1);
        if (late <= 0) return;
        using (c.PushOpacity(late))
        {
            Title(c, g, new Rect(w / 2 - 330 * u, 1000 * u, 660 * u, 190 * u), 56 * u, true);
            Center(c, Text(Shell.Status, 27 * u, Soft), w / 2, 1226 * u);
            _asks.Clear();
            Answers(c, w / 2, 1284 * u, 23 * u, Shell.Asks, _asks, true);
            using (c.PushOpacity(0.75)) Answers(c, w / 2, 1358 * u, 21 * u, Shell.Tip, null, true);
        }
    }

    protected static FormattedText Icon(string g, double size, IBrush b) => new(g, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe Fluent Icons, Segoe MDL2 Assets"), size, b);

    // O eclipse: um anel mais grosso de um lado. Ao jogar, um disco escuro desliza por cima da capa e o anel fica inteiro.
    protected static void Eclipse(DrawingContext c, Point m, double radius, double angle, double close, Vector phase = default) =>
        Halo(c, new Rect(m.X - radius, m.Y - radius, radius * 2, radius * 2), radius, angle, close, Math.Max(3, radius * 0.03), 0.92, phase);

    // A espessura do contorno em volta de uma capa.
    protected static double Outline(Rect card) => Math.Max(3, card.Width * 0.027);

    // O mesmo anel em volta de qualquer forma, do retângulo ao círculo.
    protected static void Halo(DrawingContext c, Rect box, double corner, double angle, double close, double t, double lean, Vector phase = default)
    {
        double shift = t * lean * (1 - close), round = Math.Max(0, corner - t);
        var hole = box.Deflate(t);
        var dir = new Vector(Math.Cos(angle), Math.Sin(angle));
        if (close > 0.001)
            using (c.PushGeometryClip(Shape(hole.Inflate(1), round + 1)))
                c.DrawRectangle(Back, null, hole.Inflate(1).Translate(dir * (Math.Max(hole.Width, hole.Height) * 1.025 * (1 - close)) + phase * hole.Width / 2), round + 1, round + 1);
        var ring = new GeometryGroup { FillRule = FillRule.EvenOdd };
        ring.Children.Add(Shape(box, corner));
        ring.Children.Add(Shape(hole.Translate(dir * -shift), round));
        c.DrawGeometry(Gold, null, ring);
        static Geometry Shape(Rect r, double corner) => corner >= Math.Min(r.Width, r.Height) / 2 - 0.01 && Math.Abs(r.Width - r.Height) < 0.01 ? new EllipseGeometry(r) : new RectangleGeometry(r, corner, corner);
    }

    // Bateria do controle, à esquerda do relógio. Só com o controle sem fio e quando ele informa.
    protected void Battery(DrawingContext c, double right, double middle, double size)
    {
        if (Pad.Battery() is not { Wired: false } b) return;
        IBrush tone = b.Low ? Warn : Soft;
        var i = Icon(b.Glyph, size * 0.95, tone);
        c.DrawText(i, new Point(right - i.Width, middle - i.Height / 2));
        if (!b.Low) return;
        var t = Text(b.Text, size * 0.72, tone);
        c.DrawText(t, new Point(right - i.Width - size * 0.4 - t.Width, middle - t.Height / 2));
    }

    // Os símbolos impressos nos botões, desenhados: assim têm todos o mesmo peso, em qualquer fonte.
    static void Sign(DrawingContext c, char sign, Point m, double r)
    {
        var pen = new Pen(Ink, r * 0.27, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        void Go(double ax, double ay, double bx, double by) => c.DrawLine(pen, new Point(m.X + ax * r, m.Y + ay * r), new Point(m.X + bx * r, m.Y + by * r));
        switch (sign)
        {
            case '✕': Go(-0.8, -0.8, 0.8, 0.8); Go(-0.8, 0.8, 0.8, -0.8); break;
            case '○': c.DrawEllipse(null, pen, m, r * 0.95, r * 0.95); break;
            case '□': c.DrawRectangle(null, pen, new Rect(m.X - r * 0.82, m.Y - r * 0.82, r * 1.64, r * 1.64)); break;
            case '△': Go(0, -1.05, 1, 0.68); Go(1, 0.68, -1, 0.68); Go(-1, 0.68, 0, -1.05); break;
            case '☰': Go(-0.9, -0.65, 0.9, -0.65); Go(-0.9, 0, 0.9, 0); Go(-0.9, 0.65, 0.9, 0.65); break;
            case '⧉':
                c.DrawRectangle(null, pen, new Rect(m.X - r * 0.35, m.Y - r * 0.3, r * 1.25, r * 1.1));
                Go(-0.9, 0.35, -0.9, -0.8); Go(-0.9, -0.8, 0.4, -0.8); Go(-0.9, 0.35, -0.7, 0.35); Go(0.4, -0.8, 0.4, -0.65);
                break;
        }
    }

    protected double Hint(DrawingContext c, double x, double y, double s, string key, string what, IBrush? ink = null)
    {
        double tall = s * 1.7;
        // Botões que se apertam juntos ("View+Menu") ficam lado a lado. Sem botão, é só o texto.
        foreach (string one in key.Split('+', StringSplitOptions.RemoveEmptyEntries))
        {
            string name = Named(one);
            bool sign = Signed(name);
            double pill = PillWide(name, s);
            c.DrawRectangle(Pill, null, new Rect(x, y, pill, tall), tall / 2, tall / 2);
            if (sign) Sign(c, name[0], new Point(x + pill / 2, y + tall / 2), s * 0.4);
            else { var k = Text(name, s * 0.82, Ink, 600); c.DrawText(k, new Point(x + (pill - k.Width) / 2, y + (tall - k.Height) / 2)); }
            x += pill + s * 0.3;
        }
        if (key != "") x += s * 0.25;
        var t = Text(what, s, ink ?? Soft);
        c.DrawText(t, new Point(x, y + (tall - t.Height) / 2));
        return x + t.Width + After(key, what, s);
    }
    static bool Signed(string name) => name.Length == 1 && name[0] > 0x2000;
    double PillWide(string name, double s) => Math.Max(s * 1.7, Signed(name) ? 0 : Text(name, s * 0.82, Ink, 600).Width + s * 0.9);
    static double After(string key, string what, double s) => s * (key == "" || what == "ou" ? 0.9 : 1.9);
    double HintWide(string key, string what, double s) => key.Split('+', StringSplitOptions.RemoveEmptyEntries).Sum(k => PillWide(Named(k), s) + s * 0.3) + (key != "" ? s * 0.25 : 0) + Text(what, s, Soft).Width + After(key, what, s);
    // Quem está no teclado vê as teclas; no controle, os botões dele.
    string Named(string key) => Shell.Typing && key is ("A" or "B") ? key == "A" ? "Enter" : "Esc" : Keys.Name(key);

    // O que dá para responder a uma mensagem, com o mesmo desenho do rodapé. Também se clica.
    protected void Answers(DrawingContext c, double x, double y, double s, (string Key, string What)[] all, List<(Rect Box, Action Do)>? links, bool center = false, IBrush? ink = null)
    {
        if (all.Length == 0) return;
        if (center) x -= (all.Sum(a => HintWide(a.Key, a.What, s)) - After(all[^1].Key, all[^1].What, s)) / 2;
        foreach (var (key, what) in all)
        {
            double to = Hint(c, x, y, s, key, what, ink);
            links?.Add((new Rect(x - s * 0.3, y - s * 0.3, to - x - After(key, what, s) + s * 0.6, s * 2.3), () => Shell.Answer(key)));
            x = to;
        }
    }
    readonly List<(Rect Box, Action Do)> _asks = [];
    public string Asking => string.Join(" ", _asks.Select(a => { bool on = Asked(a.Box.Center) && Over(a.Box.Center); a.Do(); return $"{on}/{Shell.Waiting}"; })); // para a prova
    protected bool Asked(Point p) => Shell.Waiting && Shell.Asks.Length > 0 && _asks.Any(a => a.Box.Contains(p));
    protected bool Reply(Point p) { if (!Asked(p)) return false; _asks.First(a => a.Box.Contains(p)).Do(); return true; }
    // O jogo que fechou logo depois de abrir, enquanto o aviso está na tela.
    protected static readonly (string, string)[] Again = [("A", "Tentar de novo")];
    protected bool Failed(Game g) => Shell.Retry == g.Key && g.Installed && !g.Playing;

    public static string Length(int seconds) => seconds < 60 ? "menos de 1 min" : seconds < 3600 ? $"{seconds / 60} min" : seconds % 3600 < 60 ? $"{seconds / 3600}h" : $"{seconds / 3600}h {seconds % 3600 / 60}min";

    protected static string Played(Game g)
    {
        if (g.LastPlayed <= 0) return "Nunca jogado";
        int days = (DateTime.Today - DateTimeOffset.FromUnixTimeSeconds(g.LastPlayed).LocalDateTime.Date).Days;
        return days <= 0 ? "Jogado hoje" : days == 1 ? "Jogado ontem" : days < 30 ? $"Jogado há {days} dias"
            : days < 60 ? "Jogado há 1 mês" : days < 365 ? $"Jogado há {days / 30} meses" : days < 730 ? "Jogado há 1 ano" : $"Jogado há {days / 365} anos";
    }
    protected static string Hours(Game g) => g.Minutes >= 60 ? $"{g.Minutes / 60} h" : g.Minutes > 0 ? $"{g.Minutes} min" : "";
}
