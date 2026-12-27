using System.Runtime.InteropServices;
using SkiaSharp;

namespace NovaLauncher;

// Menu rápido: o eclipse nasce na base da tela com o jogo dentro, e as opções orbitam em volta. Janela leve, desenhada só quando algo muda.
// Não entra no jogo: é uma janela comum do Windows, sempre no topo.
public sealed unsafe class Quick
{
    public class Scene
    {
        public required Win.Area Screen;
        public string? Game;                 // nome do jogo aberto, se houver
        public int Pid;
        public string? Art;                  // a arte dentro do eclipse
        public Func<string> Played = () => "";
        public bool InGame;                  // aberto por cima do jogo, e não do Nova
        public bool Console = true;
        public bool Typing;                  // aberto pelo teclado: as dicas mostram as teclas
        public bool Force;                   // já se pediu para o jogo fechar e ele não fechou
        public SKColor Accent = new(0xF2, 0xB8, 0x4B);
        public Action<Tone>? Sound;
        public bool Silent;                  // não pega o foco, para os testes
        public required Action<string> Done; // o que foi escolhido, já com o menu fechado; vazio se só fechou
    }
    record Item(string Id, string Glyph, string Label);

    readonly Scene _s;
    readonly Meter _meter = new();
    readonly Pad.Reader _pad = new();
    static Quick? _now;
    bool _typing;
    IntPtr _self;
    int _at;
    string _mode = "";
    List<Item> _items = [];
    (int Level, bool Mute)? _volume;
    volatile List<(string Name, string Value)> _stats = [];
    volatile bool _leave, _stale = true;
    string _pick = "";
    long _born;
    readonly List<(SKRect Box, int Item)> _boxes = [];
    public bool Open { get; private set; } = true;
    public bool Leaving => _leave || _told; // já se recolhendo
    // O que se move: a abertura, o leque, o giro, o medidor e a lua que cobre o jogo.
    double _in, _fan, _spin, _turn, _gauge = 1, _moon;
    volatile bool _shut;
    long _shutAt, _grab;

    public Quick(Scene s)
    {
        _s = s; _typing = s.Typing;
        Fill("");
        new Thread(Loop) { IsBackground = true, Name = "menu rápido", Priority = ThreadPriority.Highest }.Start();
    }
    public void Leave() => _leave = true;
    // Já na frente e com as medidas do jogo em mãos: daqui em diante ele pode parar.
    public bool Settled => _visible && !_leave && !_shut && (_stats.Count > 0 || Environment.TickCount64 - _born > 350) && Win.FrontPid() == Environment.ProcessId;
    public volatile bool Frozen; // com o jogo parado, os números ficam os da hora em que o menu abriu
    volatile bool _visible, _told;
    public int Frames;
    public string State => $"{(_mode == "" ? "principal" : _mode)}/{(_at < _items.Count ? _items[_at].Id : "?")} vol={_volume?.Level}{(_volume?.Mute == true ? " mudo" : "")} itens={_items.Count} medidas={_stats.Count}"; // para a prova

    // --- o que orbita ---
    void Fill(string mode)
    {
        string was = _mode;
        _mode = mode;
        _items = mode switch
        {
            "energia" => [new("voltar", "\uE72B", "Voltar"), new("suspender", "\uE708", "Suspender"), new("reiniciar", "\uE777", "Reiniciar"), new("desligar", "\uE7E8", "Desligar")],
            "" => [],
            _ => [new("voltar", "\uE72B", "Voltar"), new("sim", mode == "encerrar" ? "\uE711" : mode == "reiniciar" ? "\uE777" : "\uE7E8", mode == "encerrar" ? _s.Force ? "Forçar" : "Fechar" : mode == "reiniciar" ? "Reiniciar" : "Desligar")]
        };
        if (mode == "")
        {
            _items.Add(_s.Game != null ? new("continuar", "\uE768", "Continuar") : new("", "\uE72B", "Voltar"));
            if (_s.InGame) _items.Add(new("nova", _s.Console ? "\uEA3A" : "\uE80F", _s.Console ? "Órbita" : "Abrir o Nova"));
            _items.Add(new("volume", "\uE767", "Volume"));
            _items.Add(new("desempenho", "\uE9D9", "Desempenho"));
            if (_s.Game != null) _items.Add(new("encerrar", "\uE711", "Fechar jogo"));
            // Só a partir do Nova: dentro do jogo não há janela para trocar.
            if (!_s.InGame) _items.Add(_s.Console ? new("modo", "\uE7F4", "Modo desktop") : new("modo", "\uE7FC", "Modo console"));
            _items.Add(new("energia", "\uE7E8", "Energia"));
        }
        // Ao voltar, fica em quem abriu.
        _at = mode == "" && was != "" ? Math.Max(0, _items.FindIndex(i => i.Id == (was is "reiniciar" or "desligar" ? "energia" : was))) : mode == "energia" && was is "reiniciar" or "desligar" && mode == "energia" ? _items.FindIndex(i => i.Id == was) : 0;
        _turn = _spin = _at; _fan = 0;
        _stale = true;
    }

    void Choose()
    {
        string id = _items[_at].Id;
        _s.Sound?.Invoke(id == "voltar" ? Tone.Back : Tone.Choose);
        switch (id)
        {
            case "volume": if (_volume is { } v) { Volume.Mute(!v.Mute); _volume = (v.Level, !v.Mute); } _stale = true; break;
            case "desempenho": break;
            case "encerrar" or "energia" or "reiniciar" or "desligar": Fill(id); break;
            case "voltar": Back(); break;
            case "sim": End(_mode == "encerrar" && _s.Force ? "forcar" : _mode); break;
            default: End(id); break;
        }
    }
    void Aim(int i) { int n = _items.Count; double o = i - _turn; if (n >= 4) o -= Math.Round(o / n) * n; _turn += o; _at = i; _stale = true; }
    void Back() { if (_mode == "") End(""); else Fill(_mode is "reiniciar" or "desligar" ? "energia" : ""); }
    // Encerrar e desligar completam o eclipse antes de sair.
    void End(string id) { _pick = id; if (id is "nova" or "encerrar" or "forcar" or "suspender" or "reiniciar" or "desligar") _shut = true; else _leave = true; }

    void Do(Act a)
    {
        switch (a)
        {
            // Com quatro ou mais, a órbita dá a volta.
            case Act.Left or Act.Right:
                int by = a == Act.Left ? -1 : 1, n = _items.Count;
                if (n < 4 && (_at + by < 0 || _at + by >= n)) return;
                _at = (_at + by + n) % n; _turn += by;
                _s.Sound?.Invoke(Tone.Move);
                break;
            case Act.Up or Act.Down when _items[_at].Id == "volume" && _volume is { } v:
                int to = Math.Clamp((v.Level + (a == Act.Up ? 5 : -5) + 2) / 5 * 5, 0, 100);
                Volume.Set(to);
                if (v.Mute && a == Act.Up) Volume.Mute(false);
                _volume = (to, v.Mute && a != Act.Up);
                break;
            case Act.Play: Choose(); break;
            case Act.Back: _s.Sound?.Invoke(Tone.Back); Back(); break;
            case Act.Quick: _s.Sound?.Invoke(Tone.Back); End(""); break;
            default: return;
        }
        _stale = true;
    }

    // --- desenho ---
    static readonly SKColor Ink = new(0xF3, 0xF2, 0xEE), Soft = new(0xA3, 0xA6, 0xA6), Red = new(0xF0, 0x60, 0x4D);
    static SKTypeface Face(int weight)
    {
        var style = new SKFontStyle(weight, 5, SKFontStyleSlant.Upright);
        foreach (string name in View.Letters.Split(", "))
            if (SKFontManager.Default.MatchFamily(name, style) is { } t) { if (t.FamilyName.StartsWith(name.Split(' ')[0], StringComparison.OrdinalIgnoreCase)) return t; t.Dispose(); }
        return Usual(weight);
    }
    static SKTypeface Usual(int weight) => SKFontManager.Default.MatchFamily("Segoe UI Variable Display", new SKFontStyle(weight, 5, SKFontStyleSlant.Upright)) ?? SKFontManager.Default.MatchFamily("Segoe UI", new SKFontStyle(weight, 5, SKFontStyleSlant.Upright)) ?? SKTypeface.Default;
    Skin _skin = Skin.Pick(Skin.Eclipse, new(0xF2, 0xB8, 0x4B), null);
    // Transparência: Desligada, Leve, Média, Alta. As opções ficam mais firmes que o fundo, para continuarem fáceis de achar.
    static readonly double[] Solid = [1, 0.85, 0.68, 0.48];
    int _clear;
    SKColor Panel => _skin.Panel.WithAlpha((byte)(_skin.Panel.Alpha * Solid[_clear]));
    SKColor Slot => _skin.Slot;
    SKColor Line => _skin.Line;
    SKTypeface _plain = Face(400), _bold = Face(600);
    // O estilo é lido a cada vez que o menu abre: trocar o visual do NovaHud já vale na próxima.
    void Dress(int wear, bool shaped, int clear)
    {
        _clear = Math.Clamp(clear, 0, 3);
        _skin = Skin.Pick(wear, _s.Accent, _s.Pid != 0 ? Path.GetFileNameWithoutExtension(Win.PathOf(_s.Pid)) : null, shaped);
        if (_skin.Face(400) is { } a) { _plain.Dispose(); _plain = a; }
        if (_skin.Face(600) is { } b) { _bold.Dispose(); _bold = b; }
    }
    readonly SKTypeface _icons = SKFontManager.Default.MatchFamily("Segoe Fluent Icons") ?? SKFontManager.Default.MatchFamily("Segoe MDL2 Assets") ?? SKTypeface.Default;

    // Um nome em japonês, por exemplo, pede outra fonte: a escolhida pode não ter aquelas letras.
    readonly Dictionary<string, SKTypeface> _able = [];
    SKTypeface Able(SKTypeface face, string s)
    {
        if (face == _icons || s == "" || face.ContainsGlyphs(s)) return face;
        if (_able.TryGetValue(s, out var known)) return known;
        foreach (var r in s.EnumerateRunes()) if (!face.ContainsGlyphs(r.ToString()) && SKFontManager.Default.MatchCharacter(r.Value) is { } other) return _able[s] = other;
        return _able[s] = face;
    }

    // Medidas num desenho de 400 de altura, com o centro do eclipse na borda de baixo da tela.
    const float High_ = 400, Dome = 360, Path_ = 225, Disc = 138, Ring = 150, Dot = 29, Step = 33;
    float K => _s.Screen.H / 1440f * 1.5f;
    int High => (int)Math.Ceiling(High_ * K);
    SKImage? _art; double _focus = 0.5;
    // Altura em que a arte cobre o eclipse inteiro, seja qual for o formato dela.
    static float Tall(float w, float h) => Math.Max(Disc * 1.12f, Disc * 2 * h / w);

    void LoadArt()
    {
        if (_s.Art == null || !File.Exists(_s.Art)) return;
        try
        {
            using var b = SKBitmap.Decode(_s.Art);
            if (b == null) return;
            // Só do tamanho em que aparece: no jogo, cada MB conta.
            float tall = Tall(b.Width, b.Height) * K;
            int h = Math.Max(1, (int)Math.Min(b.Height, tall)), w = Math.Max(1, b.Width * h / b.Height);
            using var small = b.Resize(new SKImageInfo(w, h), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
            if (small == null) return;
            if (w > h) _focus = Official.Focus(small, Math.Min(1, Disc * 2 * K / w));
            _art = SKImage.FromBitmap(small);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { }
    }

    double GaugeTo => _mode != "" ? 1 : _items[_at].Id switch { "volume" => _volume is { } v ? v.Mute ? 0 : v.Level / 100.0 : 0, "desempenho" => Percent(_stats.Find(s => s.Name == "GPU").Value ?? _stats.Find(s => s.Name == "CPU").Value), _ => 1 };
    static double Percent(string? s) => s != null && int.TryParse(s.TrimEnd('%'), out int n) ? n / 100.0 : 0;
    double MoonTo => _shut ? 1 : _mode is not ("" or "energia") ? 0.72 : _items[_at].Id is "encerrar" or "suspender" ? 0.3 : 0;

    // Anda um passo. Falso quando tudo já chegou no lugar: aí não há mais nada a desenhar.
    bool Move(double dt)
    {
        double was = _in + _fan * 3 + _spin * 7 + _gauge * 11 + _moon * 13;
        _in = _leave ? Math.Max(0, _in - dt / 0.17) : Math.Min(1, _in + dt / 0.30);
        _fan = Math.Min(1, _fan + dt / 0.28);
        static double Go(double a, double b, double dt, double speed) => Math.Abs(a - b) < 0.0015 ? b : a + (b - a) * (1 - Math.Exp(-dt * speed));
        _spin = Go(_spin, _turn, dt, 15);
        _gauge = Go(_gauge, GaugeTo, dt, 13);
        _moon = Go(_moon, MoonTo, dt, _shut ? 18 : 9);
        return was != _in + _fan * 3 + _spin * 7 + _gauge * 11 + _moon * 13;
    }
    static double Out(double t) => 1 - Math.Pow(1 - t, 3);

    void Paint(SKCanvas c)
    {
        float k = K, w = _s.Screen.W, open = (float)Out(_in);
        c.Clear(SKColors.Transparent);
        using var p = new SKPaint { IsAntialias = true };
        SKColor Clear(SKColor x, double a) => x.WithAlpha((byte)(Math.Clamp(a, 0, 1) * 255));
        float Write(string s, float x, float y, float size, SKColor color, SKTypeface? face = null, SKTextAlign align = SKTextAlign.Left, float max = 0)
        {
            using var f = new SKFont(Able(face ?? _plain, s), size) { Subpixel = true, Edging = SKFontEdging.Antialias };
            if (max > 0 && f.MeasureText(s) > max) { while (s.Length > 1 && f.MeasureText(s + "…") > max) s = s[..^1].TrimEnd(); s += "…"; }
            if (_skin.Bare)
            {
                if (color.WithAlpha(255) == Soft) color = new SKColor(0xE2, 0xE6, 0xEA, color.Alpha);
                p.Style = SKPaintStyle.Stroke; p.StrokeWidth = size * 0.2f; p.StrokeJoin = SKStrokeJoin.Round; p.Color = Clear(Skin.Night, color.Alpha / 255.0 * 0.85);
                c.DrawText(s, x, y, align, f, p);
                p.Style = SKPaintStyle.Fill;
            }
            // Com o fundo aparecendo por trás, uma sombra mantém as letras legíveis, até sobre uma tela branca.
            else if (_clear > 0 && color.Red + color.Green + color.Blue > 300)
            {
                using var dark = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, size * 0.16f);
                p.Style = SKPaintStyle.StrokeAndFill; p.StrokeWidth = size * 0.12f; p.StrokeJoin = SKStrokeJoin.Round; p.MaskFilter = dark; p.Color = Clear(Skin.Night, color.Alpha / 255.0 * (0.4 + 0.18 * _clear));
                c.DrawText(s, x, y, align, f, p);
                p.Style = SKPaintStyle.Fill; p.MaskFilter = null;
                if (color.WithAlpha(255) == Soft) color = new SKColor(0xD2, 0xD5, 0xD5, color.Alpha);
            }
            p.Color = color;
            c.DrawText(s, x, y, align, f, p);
            return f.MeasureText(s);
        }
        Corners();

        // Daqui em diante, tudo em volta do centro do eclipse, que sobe da borda da tela.
        c.Save();
        c.Translate(w / 2, High + (1 - open) * Dome * k);
        c.Scale(k);
        if (!_skin.Bare) using (var body = _skin.Body())
        {
            p.Color = Panel; c.DrawPath(body, p);
            if (_skin.Form is Skin.Capsule or Skin.Nvidia or Skin.Amd)
            {
                p.Style = SKPaintStyle.Stroke; p.StrokeWidth = 1.5f; p.Color = Clear(_skin.Accent, _skin.Form == Skin.Capsule ? 0.45 : 0.3);
                c.DrawPath(body, p);
                if (_skin.Form == Skin.Capsule) { p.StrokeWidth = 1; p.Color = Clear(_skin.Accent, 0.18); c.DrawCircle(0, 0, Dome - 7, p); }
                p.Style = SKPaintStyle.Fill;
            }
            // No disco, um fio da cor do estilo em volta. Transparente, o do Nova também precisa dele para se soltar do fundo.
            else if (_skin.Form == Skin.Eclipse && (_skin.Kind != Skin.Eclipse || _clear > 0)) { p.Style = SKPaintStyle.Stroke; p.StrokeWidth = 1.5f; p.Color = Clear(_skin.Accent, 0.45); c.DrawPath(body, p); p.Style = SKPaintStyle.Fill; }
            // A marca de cada caixa do HUD: a faixa verde do lado, o topo vermelho.
            p.Color = _skin.Accent;
            if (_skin.Form == Skin.Nvidia) using (var mark = Skin.Poly(-292, -262, -284, -270, -284, -150, -292, -142)) c.DrawPath(mark, p);
            if (_skin.Form == Skin.Amd) using (var mark = Skin.Poly(-130, -347, 130, -347, 120, -339, -120, -339)) c.DrawPath(mark, p);
        }
        if (!_skin.Bare)
        {
            p.Style = SKPaintStyle.Stroke; p.StrokeWidth = 1; p.Color = Line;
            c.DrawCircle(0, 0, Path_, p);
            p.Style = SKPaintStyle.Fill;
        }
        Eclipse();
        Orbit();
        Words();
        c.Restore();

        void Eclipse()
        {
            c.Save();
            using (var round = new SKPath()) { round.AddCircle(0, 0, Disc); c.ClipPath(round, antialias: true); }
            p.Color = _skin.Bare ? Skin.Night : Slot; c.DrawCircle(0, 0, Disc, p);
            if (_art != null)
            {
                // Só a metade de cima aparece: é nela que a arte precisa caber.
                float tall = Tall(_art.Width, _art.Height), wide = Math.Max(Disc * 2, tall * _art.Width / _art.Height);
                float x = Math.Clamp((float)(-wide * _focus), Disc - wide, -Disc), y = -Disc - Math.Min(tall * 0.12f, Math.Max(0, tall - Disc * 1.12f));
                p.Color = SKColors.White;
                c.DrawImage(_art, SKRect.Create(x, y, wide, tall), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), p);
            }
            // A lua passa na frente do jogo, vinda da direita, como quando o Nova abre um.
            if (_moon > 0.001) { double far = Disc * 2.06 * (1 - _moon); p.Color = new SKColor(0x0B, 0x0C, 0x0D); c.DrawCircle((float)(far * 0.8), (float)(-far * 0.6), Disc + 1, p); }
            c.Restore();

            if (_skin.Form is Skin.Capsule or Skin.Nvidia or Skin.Amd) { _skin.Marks(c, p, Ring, _gauge, Clear); return; }
            if (_skin.Form is Skin.Classic or Skin.Retro)
            {
                // Um traço só, como o gráfico do HUD.
                p.Style = SKPaintStyle.Stroke;
                if (_skin.Bare) { p.StrokeWidth = 9; p.Color = Clear(Skin.Night, 0.85); c.DrawCircle(0, 0, Ring - 4, p); }
                p.StrokeWidth = _skin.Bare ? 4 : 3; p.Color = Line; c.DrawCircle(0, 0, Ring - 4, p);
                p.Color = _skin.Accent;
                using (var arc = new SKPath()) { arc.AddArc(SKRect.Create(4 - Ring, 4 - Ring, Ring * 2 - 8, Ring * 2 - 8), 180, (float)(180 * _gauge)); c.DrawPath(arc, p); }
                p.Style = SKPaintStyle.Fill;
                return;
            }
            // O anel do Nova, mais grosso de um lado, que também serve de medidor.
            using var ring = new SKPath { FillType = SKPathFillType.EvenOdd };
            const float t = 5.5f;
            float shift = t * 0.8f * (float)(1 - _moon * _moon);
            ring.AddCircle(0, 0, Ring);
            ring.AddCircle(-shift * 0.6f, shift * 0.8f, Ring - t);
            p.Color = Line; c.DrawPath(ring, p);
            if (_gauge <= 0.001) return;
            c.Save();
            using (var part = new SKPath())
            {
                part.MoveTo(0, 0);
                part.ArcTo(SKRect.Create(-Ring * 2, -Ring * 2, Ring * 4, Ring * 4), 180, (float)(180 * _gauge), false);
                part.Close();
                c.ClipPath(part, antialias: true);
            }
            p.Color = _skin.Accent; c.DrawPath(ring, p);
            c.Restore();
        }

        void Orbit()
        {
            _boxes.Clear();
            int n = _items.Count;
            double fan = Out(_fan) * Out(Math.Clamp(_in * 1.4 - 0.4, 0, 1));
            for (int i = 0; i < n; i++)
            {
                double o = i - _spin;
                if (n >= 4) o -= Math.Round(o / n) * n;
                double far = Math.Abs(o), seen = Math.Clamp((2.5 - far) * 2, 0, 1) * Math.Min(1, fan * 1.5);
                if (seen <= 0) continue;
                double a = o * Step * fan * Math.PI / 180, on = Math.Clamp(1 - far, 0, 1);
                float x = (float)(Math.Sin(a) * Path_), y = (float)(-Math.Cos(a) * Path_), r = Dot * (float)(1 + 0.16 * on);
                if (!_skin.Bare) using (var piece = _skin.Button(x, y, r))
                {
                    p.Color = Clear(Slot, seen); c.DrawPath(piece, p);
                    if (_skin.Form == Skin.Capsule) { p.Style = SKPaintStyle.Stroke; p.StrokeWidth = 1; p.Color = Clear(_skin.Accent, 0.35 * seen); c.DrawPath(piece, p); p.Style = SKPaintStyle.Fill; }
                    if (on > 0) { p.Color = Clear(_skin.Accent, on * seen); c.DrawPath(piece, p); }
                }
                string glyph = _items[i].Id == "volume" && _volume is { Mute: true } ? "\uE74F" : _items[i].Glyph;
                float size = (_skin.Bare ? 27 : 24) * (float)(1 + (_skin.Bare ? 0.45 : 0.16) * on);
                Write(glyph, x, y + size / 2, size, Clear(_skin.Bare ? on > 0.5 ? _skin.Accent : Skin.White : on > 0.5 ? new SKColor(0x10, 0x0E, 0x0A) : Soft, seen), _icons, SKTextAlign.Center);
                _boxes.Add((SKRect.Create(w / 2 + (x - r) * k, High + (y - r) * k, r * 2 * k, r * 2 * k), i));
            }
        }

        void Words()
        {
            string id = _items[_at].Id, title = _items[_at].Label, say = "";
            double a = Math.Min(1, _fan * 1.4);
            const float top = -300, low = -275, size = 16;
            if (_mode == "encerrar") (title, say) = (_s.Force ? "Forçar o fechamento?" : "Fechar o jogo?", _s.Force ? "Ele não respondeu. O que não foi salvo se perde" : "O que não foi salvo se perde");
            else if (_mode is "reiniciar" or "desligar") (title, say) = (_mode == "reiniciar" ? "Reiniciar o PC?" : "Desligar o PC?", _s.Game != null ? "O jogo está aberto. O que não foi salvo se perde" : "Os programas abertos serão fechados");
            else say = id switch
            {
                "continuar" => "Voltar para o jogo", "nova" => "O jogo continua aberto", "modo" => _s.Console ? "Numa janela, com mouse e teclado" : "Em tela cheia, com o controle", "encerrar" => "Pede confirmação antes", "energia" => "Suspender, reiniciar ou desligar",
                "suspender" => "O PC dorme e volta de onde parou", "reiniciar" or "desligar" => "Pede confirmação antes",
                "volume" => _volume != null ? "" : "Nenhuma saída de som",
                "voltar" => "Voltar ao menu", "" => "Voltar para o Nova", _ => ""
            };
            if (id == "desempenho" && Frozen) title = "Desempenho ao pausar";
            if (id == "volume" && _volume is { } now) title = now.Mute ? "Mudo" : "Volume " + now.Level;
            Write(title, 0, top, 22, Clear(_skin.Bare ? _skin.Accent : Ink, a), _bold, SKTextAlign.Center, 330);
            if (id == "volume" && _volume is { } vol)
            {
                string ok = _typing ? "Enter" : Keys.Name("A");
                if (vol.Mute) Hints(low, a, (ok, "Ligar o som")); else Hints(low, a, ("▲ ▼", "Ajustar"), (ok, "Deixar mudo"));
                return;
            }
            if (id != "desempenho") { Write(say, 0, low, size, Clear(Soft, a), align: SKTextAlign.Center, max: 440); return; }
            var all = _stats;
            if (all.Count == 0) { Write("Medindo", 0, low, size, Clear(Soft, a), align: SKTextAlign.Center); return; }
            using var f = new SKFont(_plain, size); using var b = new SKFont(_bold, size);
            float gap = 17, near = 5, total = all.Sum(s => (s.Name == "" ? 0 : f.MeasureText(s.Name) + near) + b.MeasureText(s.Value)) + gap * (all.Count - 1), at = -total / 2;
            foreach (var (n, v) in all) { if (n != "") at += Write(n, at, low, size, Clear(Soft, a)) + near; at += Write(v, at, low, size, Clear(Ink, a), _bold) + gap; }
        }

        // Os mesmos botões em pílula do resto do Nova.
        void Hints(float y, double seen, params (string Key, string What)[] all)
        {
            const float size = 16, small = 13, tall = 25, near = 8, gap = 22;
            using var f = new SKFont(_plain, size);
            float Pill(string key) { using var b = new SKFont(Able(_bold, key), small); return Math.Max(tall, b.MeasureText(key) + 15); }
            float at = -(all.Sum(h => Pill(h.Key) + near + f.MeasureText(h.What)) + gap * (all.Length - 1)) / 2;
            foreach (var (key, what) in all)
            {
                float wide = Pill(key);
                p.Color = _skin.Bare ? Clear(Skin.Night, seen * 0.85) : Clear(SKColors.White, seen * 0.15);
                c.DrawRoundRect(SKRect.Create(at, y - 5.6f - tall / 2, wide, tall), tall / 2, tall / 2, p);
                Write(key, at + wide / 2, y - 0.9f, small, Clear(Ink, seen), _bold, SKTextAlign.Center);
                Write(what, at + wide + near, y, size, Clear(Soft, seen));
                at += wide + near + f.MeasureText(what) + gap;
            }
        }

        void Plate(SKRect r, double seen)
        {
            if (_skin.Bare) return;
            using var plate = _skin.Plate(r);
            p.Color = Clear(Panel, seen * 0.94 * Solid[_clear]); c.DrawPath(plate, p);
            if (_skin.Form is Skin.Eclipse or Skin.Classic) return;
            p.Style = SKPaintStyle.Stroke; p.StrokeWidth = 1.5f; p.Color = Clear(_skin.Accent, seen * 0.4); c.DrawPath(plate, p); p.Style = SKPaintStyle.Fill;
            p.Color = Clear(_skin.Accent, seen);
            if (_skin.Form == Skin.Nvidia) c.DrawRect(SKRect.Create(r.Left, r.Top + r.Height * 0.36f, r.Height * 0.07f, r.Height * 0.42f), p);
            if (_skin.Form == Skin.Amd) c.DrawRect(SKRect.Create(r.MidX - r.Width * 0.2f, r.Top, r.Width * 0.4f, r.Height * 0.06f), p);
        }

        // O jogo de um lado, o controle e a hora do outro. O meio da tela é do eclipse.
        void Corners()
        {
            float u = k / 1.5f, edge = 40 * u, tall = 76 * u, y = High - edge - tall, pad = 30 * u, room = w / 2 - Dome * k - edge * 2 - pad * 2, line = y + tall / 2 + 9 * u;
            if (room < 90 * u) return;
            string name = _s.Game ?? "NovaLauncher", time = _s.Played();
            using var f = new SKFont(Able(_bold, name), 26 * u); using var g = new SKFont(_plain, 22 * u);
            float side = time == "" ? 0 : g.MeasureText(time) + 18 * u, whole = f.MeasureText(name);
            if (whole + side > room && side > 0) (time, side) = ("", 0);
            float text = Math.Min(room, whole);
            Plate(SKRect.Create(edge, y, text + side + pad * 2, tall), open);
            Write(name, edge + pad, line, 26 * u, Clear(Ink, open), _bold, max: room);
            if (time != "") Write(time, edge + pad + whole + 18 * u, line, 22 * u, Clear(Soft, open));

            string clock = DateTime.Now.ToString("HH:mm");
            var b = Pad.Battery();
            float hour = f.MeasureText(clock), cell = b == null ? 0 : 58 * u, words = b is { Low: true } ? g.MeasureText(b.Text) + 14 * u : 0;
            float right = w - edge, wide = hour + cell + words + pad * 2;
            Plate(SKRect.Create(right - wide, y, wide, tall), open);
            Write(clock, right - pad, line, 26 * u, Clear(Ink, open), _bold, SKTextAlign.Right);
            if (b == null) return;
            SKColor tone = Clear(b.Low ? Red : Soft, open);
            Write(b.Glyph, right - wide + pad, line + 4 * u, 30 * u, tone, _icons);
            if (b.Low) Write(b.Text, right - wide + pad + 44 * u, line, 22 * u, tone);
        }
    }

    // Para as provas: cada estado da barra num arquivo, sem abrir janela.
    public static void Photo(string to, Win.Area screen, string? game, bool inGame, string mode, int at, string? art, double part = 1, bool force = false, int wear = Skin.Eclipse, bool typing = false, bool? mute = null, bool shaped = false, int clear = 0)
    {
        var q = new Quick(new Scene { Screen = screen, Game = game, InGame = inGame, Force = force, Typing = typing, Art = art, Played = () => game != null ? "Jogando há 1h 20min" : "", Done = _ => { } }, true);
        q._volume = mute is { } m ? (50, m) : Volume.Get();
        q._meter.Read(0); Thread.Sleep(300); q._stats = q._meter.Read(0); q._meter.Close();
        q.Dress(wear, shaped, clear); q.LoadArt(); q.Fill(mode); q._turn = q._at = at; for (int i = 0; i < 400; i++) q.Move(0.02); q._in = q._fan = part;
        using var s = SKSurface.Create(new SKImageInfo(screen.W, q.High));
        q.Paint(s.Canvas);
        using var d = s.Snapshot().Encode(SKEncodedImageFormat.Png, 90);
        File.WriteAllBytes(to, d.ToArray());
    }
    Quick(Scene s, bool _) { _s = s; _typing = s.Typing; Fill(""); }

    // --- a janela ---
    void Loop()
    {
        IntPtr screen = 0, dc = 0, bmp = 0, old = 0;
        try
        {
            _now = this;
            int w = _s.Screen.W, h = High;
            fixed (char* name = "NovaMenu")
            {
                var k = new WndClass { Proc = &Proc, Instance = GetModuleHandleW(null), Name = name };
                RegisterClassW(&k);
                // Em camadas, no topo e fora da barra de tarefas.
                _self = CreateWindowExW(0x80000 | 0x80 | 0x8 | (_s.Silent ? 0x08000000u : 0), name, name, 0x80000000, _s.Screen.L, _s.Screen.T + _s.Screen.H - h, w, h, 0, 0, k.Instance, 0);
            }
            if (_self == 0) return;
            var info = new BitmapInfo { Size = 40, W = w, H = -h, Planes = 1, Bits = 32 };
            screen = GetDC(0); dc = CreateCompatibleDC(screen);
            bmp = CreateDIBSection(screen, &info, 0, out IntPtr bits, 0, 0);
            if (bmp == 0) return;
            old = SelectObject(dc, bmp);
            using var s = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul), bits, w * 4);

            Dress(Store.All.Look.Wear, Store.All.Look.Shaped, Store.All.Look.Clear);
            _arrow = Pointer.Native(_s.Accent, _s.Screen.H / 1080.0, false); _lit = Pointer.Native(_s.Accent, _s.Screen.H / 1080.0, true);
            _born = Environment.TickCount64;
            // Primeiro o menu na tela. A arte chega um instante depois.
            var art = new Thread(() => { LoadArt(); _stale = true; }) { IsBackground = true };
            art.Start();
            _volume = Volume.Get();
            // Os números vêm de outra linha: o driver pode demorar para responder.
            var stop = new ManualResetEventSlim();
            var read = new Thread(() => { try { do { var l = _meter.Read(_s.Pid); if (l.Count > 1 && !Frozen) { _stats = l; _stale = true; } } while (!stop.Wait(_stats.Count == 0 ? 250 : 1000)); _meter.Close(); } catch (Exception e) { Store.Log("desempenho", e); } }) { IsBackground = true };
            read.Start();

            int minute = DateTime.Now.Minute;
            // Relógio fino: o do Windows só anda de 15 em 15 ms e faria o giro tropeçar.
            long last = System.Diagnostics.Stopwatch.GetTimestamp();
            bool was = false; double sum = 0, worst = 0; int run = 0;
            while (true)
            {
                while (PeekMessageW(out var m, 0, 0, 0, 1)) { TranslateMessage(ref m); DispatchMessageW(ref m); }
                foreach (Act a in _pad.Read()) { if (_seen) { _seen = false; Pointer.SetCursor(0); } if (!_leave && !_shut) { _typing = false; Do(a); } }
                long now = System.Diagnostics.Stopwatch.GetTimestamp();
                double dt = (now - last) / (double)System.Diagnostics.Stopwatch.Frequency;
                if (was) { sum += dt; run++; worst = Math.Max(worst, dt); }
                // Um quadro perdido não vira um salto.
                bool moving = Move(Math.Min(0.034, dt));
                last = now; was = moving;
                if (_shut && _pick == "nova")
                {
                    // O eclipse fica na tela até a Órbita aparecer: sem ele, o jogo tomaria a frente de volta.
                    if (!_told) { _told = true; _s.Done(_pick); _shutAt = Environment.TickCount64; }
                    else if (Environment.TickCount64 - _shutAt > 7000) _leave = true;
                }
                else if (_shut && !_leave && _moon > 0.985) _leave = true;
                // A Steam e outros programas também acordam com o Home. Nos primeiros instantes, o menu retoma a frente.
                if (_visible && !_s.Silent && !_leave && !_shut && Environment.TickCount64 is var tick && tick - _born < 2500 && tick >= _grab && Win.FrontPid() != Environment.ProcessId) { _grab = tick + 60; Win.Focus(_self); }
                if (DateTime.Now.Minute != minute) { minute = DateTime.Now.Minute; _stale = true; }
                if (_stale || moving)
                {
                    _stale = false;
                    Paint(s.Canvas); s.Canvas.Flush();
                    var size = new Pair { X = w, Y = h }; var zero = new Pair();
                    uint blend = 0x01FF0000u;
                    UpdateLayeredWindow(_self, 0, null, &size, dc, &zero, 0, &blend, 2);
                    Frames++;
                }
                if (!_visible)
                {
                    _visible = true;
                    ShowWindow(_self, 8);
                    // Com o foco aqui, a maioria dos jogos deixa de ouvir o controle.
                    if (!_s.Silent) Win.Focus(_self);
                }
                if (_leave && _in <= 0) break;
                // Em movimento, no ritmo do monitor; parado, só espera o controle.
                if (moving) DwmFlush(); else MsgWaitForMultipleObjectsEx(0, 0, 10, 0x4FF, 4);
            }
            stop.Set(); art.Join(3000);
            if (run > 0) Rehearsal.Did($"quadros {run}, media {run / sum:0}/s, pior {worst * 1000:0} ms");
        }
        catch (Exception e) { Store.Log("menu rápido", e); }
        finally
        {
            // Primeiro devolve o foco, com o menu ainda existindo: o Windows só deixa quem está na frente passar a vez.
            try { if (!_told) _s.Done(_pick); } catch (Exception e) { Store.Log("menu rápido", e); }
            if (_self != 0) DestroyWindow(_self);
            if (_arrow != 0) Pointer.DestroyIcon(_arrow);
            if (_lit != 0) Pointer.DestroyIcon(_lit);
            if (dc != 0) { SelectObject(dc, old); DeleteDC(dc); }
            if (bmp != 0) DeleteObject(bmp);
            if (screen != 0) ReleaseDC(0, screen);
            _plain.Dispose(); _bold.Dispose(); _icons.Dispose(); _art?.Dispose();
            _now = null;
            _art = null;
            Open = false;
            // O jogo continua: devolve ao Windows o que só servia para o menu.
            SKGraphics.PurgeAllCaches();
            GC.Collect(2, GCCollectionMode.Aggressive, true, true);
            if (_s.InGame) EmptyWorkingSet(-1);
        }
    }

    IntPtr _arrow, _lit; bool _seen; nint _spot = -1;
    void Point()
    {
        float x = (short)(_spot & 0xFFFF), y = (short)(_spot >> 16 & 0xFFFF);
        bool over = _boxes.Any(b => b.Item1.Contains(x, y));
        Pointer.SetCursor(!_seen ? 0 : (over ? _lit : _arrow) is var c && c != 0 ? c : LoadCursorW(0, over ? 32649 : 32512));
    }

    [UnmanagedCallersOnly]
    static nint Proc(IntPtr h, uint m, nint w, nint l)
    {
        // O mouse só aparece quando é mexido de verdade, e some com o controle.
        if (_now is { } k)
        {
            if (m == 0x200) { if (k._spot == -1) k._spot = l; else if (l != k._spot) { k._spot = l; k._seen = true; k.Point(); } }
            else if (m == 0x20 && (l & 0xFFFF) == 1) { k.Point(); return 1; }
        }
        if (_now is { } q && !q._leave && !q._shut)
            switch (m)
            {
                case 0x100: // tecla
                    Act? a = (int)w switch { 0x25 => Act.Left, 0x26 => Act.Up, 0x27 => Act.Right, 0x28 => Act.Down, 0x0D or 0x20 => Act.Play, 0x1B or 0x08 => Act.Back, _ => null };
                    if (a is { } act) { q._typing = true; q.Do(act); }
                    return 0;
                case 0x201: // clique
                    float x = (short)(l & 0xFFFF), y = (short)(l >> 16 & 0xFFFF);
                    foreach (var (box, i) in q._boxes) if (box.Contains(x, y)) { q.Aim(i); q.Choose(); break; }
                    return 0;
                case 0x20A: q.Do((short)(w >> 16 & 0xFFFF) > 0 ? Act.Up : Act.Down); return 0;
                // Foi para outra janela. No começo não conta: o jogo ainda pode estar largando a frente.
                case 0x06 when (w & 0xFFFF) == 0 && Environment.TickCount64 - q._born > 2500: q._leave = true; q._pick = "saiu"; break;
            }
        return DefWindowProcW(h, m, w, l);
    }

    struct Pair { public int X, Y; }
    struct BitmapInfo { public int Size, W, H; public short Planes, Bits; public int Compression, Image, Px, Py, Used, Important, Color; }
    struct Message { public IntPtr H; public uint M; public nint W, L; public uint Time; public int X, Y, Extra; }
    struct WndClass { public uint Style; public delegate* unmanaged<IntPtr, uint, nint, nint, nint> Proc; public int A, B; public IntPtr Instance, Icon, Cursor, Background; public char* Menu, Name; }
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    [DllImport("kernel32.dll", EntryPoint = "K32EmptyWorkingSet")] static extern bool EmptyWorkingSet(nint process);
    [DllImport("user32.dll")] static extern ushort RegisterClassW(WndClass* c);
    [DllImport("user32.dll")] static extern IntPtr CreateWindowExW(uint ex, char* cls, char* title, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr p);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32.dll")] static extern IntPtr LoadCursorW(IntPtr i, nint n);
    [DllImport("user32.dll")] static extern bool PeekMessageW(out Message m, IntPtr h, uint a, uint b, uint remove);
    [DllImport("user32.dll")] static extern bool TranslateMessage(ref Message m);
    [DllImport("user32.dll")] static extern nint DispatchMessageW(ref Message m);
    [DllImport("user32.dll")] static extern nint DefWindowProcW(IntPtr h, uint m, nint w, nint l);
    [DllImport("user32.dll")] static extern uint MsgWaitForMultipleObjectsEx(uint n, IntPtr handles, uint ms, uint wake, uint flags);
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr to, Pair* at, Pair* size, IntPtr from, Pair* src, uint key, uint* blend, uint flags);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, BitmapInfo* i, uint use, out IntPtr bits, IntPtr section, uint at);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandleW(char* n);
}
