using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace NovaLauncher;

// O que a pessoa escolheu para a aparência.
public class Look
{
    public int Style { get; set; }          // Cinema, Planetas, Palco
    public int Info { get; set; } = 1;      // informações do jogo na Órbita: Mínimas, Essenciais, Completas
    public int Accent { get; set; }
    public int Art { get; set; }            // Viva, Suave, Escura
    public int Size { get; set; } = 1;      // capas da Biblioteca
    public int Sharp { get; set; } = 1;     // qualidade das imagens: Leve, Alta, Máxima
    public bool Logo { get; set; } = true;
    public bool Hints { get; set; } = true;
    public bool Drift { get; set; }         // a arte se aproxima devagar por alguns segundos
    public bool Sparks { get; set; } = true; // estrelas, órbitas e luas pequenas no céu dos Planetas
    public int Sound { get; set; } = 2;     // Desligados, Baixos, Médios, Altos
    public int Music { get; set; }          // Desligada, Baixa, Média, Alta
    public bool Rumble { get; set; } = true;
    public int Quick { get; set; }          // menu rápido: Os dois, Home, View + Menu, Desligado
    public int Wear { get; set; }           // roupa do menu rápido: 0 igual ao NovaHud, ou Skin.Names
    public bool Shaped { get; set; }        // as peças do disco com o formato do estilo, e não só as cores
    public int Clear { get; set; }          // transparência do disco: Desligada, Leve, Média, Alta
    public int Font { get; set; }           // View.Fonts
    public int Pad { get; set; }            // nomes dos botões: Automático, Xbox, PlayStation
    public int Mouse { get; set; }          // Seta Nova, Mini eclipse, Do Windows
    public int Moon { get; set; }           // enquanto um jogo abre: Fases, Órbitas, Estrelas, Parada
    public List<string> Skipped { get; set; } = []; // recomendações escondidas
    public bool Pause { get; set; } = true; // o jogo para enquanto o menu está aberto
}

// Ajustes: abrem por cima da tela e tudo muda ao vivo atrás deles.
public abstract partial class View
{
    static readonly string[] Clears = ["Desligada", "Leve", "Média", "Alta"];
    static readonly string[] Infos = ["Mínimas", "Essenciais", "Completas"];
    static readonly string[] Moons = ["Fases", "Órbitas", "Estrelas", "Parada"], Mice = ["Seta Nova", "Mini eclipse", "Do Windows"];
    static readonly string[] Visuals = ["Cinema", "Planetas", "Palco"], Arts = ["Viva", "Suave", "Escura"], Sizes = ["Pequenas", "Médias", "Grandes"], Sounds = ["Desligados", "Baixos", "Médios", "Altos"], Sharps = ["Leve", "Alta", "Máxima"], Pads = ["Automático", "Xbox", "PlayStation"], Musics = ["Desligada", "Baixa", "Média", "Alta"];
    static readonly (string Name, Color? Color)[] Accents =
        [("Dourado", Color.Parse("#F2B84B")), ("Cor do jogo", null), ("Branco", Color.Parse("#ECEBE6")), ("Vermelho", Color.Parse("#F0604D")), ("Verde", Color.Parse("#6CCB8B")), ("Azul", Color.Parse("#62AEEA"))];
    // Todas já vêm no Windows. Se uma faltar, entra a seguinte da lista.
    static readonly (string Name, string Family)[] Fonts =
        [("Nova", "Segoe UI Variable Display, Segoe UI"), ("Técnica", "Bahnschrift, Segoe UI"), ("Suave", "Trebuchet MS, Segoe UI"), ("Livro", "Cambria, Segoe UI"), ("Larga", "Verdana, Segoe UI")];
    public static string Letters => Fonts[Math.Clamp(Taste.Font, 0, Fonts.Length - 1)].Family;
    protected static Look Taste => Store.All.Look;

    static Color _accent = Color.Parse("#F2B84B");
    protected static IBrush Gold { get; private set; } = new ImmutableSolidColorBrush(Color.Parse("#F2B84B"));
    protected static Color Accent => _accent;
    // A cor escolhida, para a barra do menu rápido. "Cor do jogo" depende da capa: por cima do jogo, fica a dourada.
    public static SkiaSharp.SKColor Chosen(bool now) { var c = now ? _accent : Accents[Math.Clamp(Taste.Accent, 0, Accents.Length - 1)].Color ?? Accents[0].Color!.Value; return new(c.R, c.G, c.B); }

    public static SkiaSharp.SKColor Settled { get; private set; } = new(0xF2, 0xB8, 0x4B); // a cor a que o destaque vai chegar
    public abstract bool Over(Point p); // há algo para clicar aqui?
    protected bool OverStyle(Point p) => _options.Any(o => o.Box.Contains(p));

    static bool Tone(Game? g, double dt)
    {
        Color to = Accents[Math.Clamp(Taste.Accent, 0, Accents.Length - 1)].Color ?? Art.About(g?.Cover)?.Tint ?? Accents[0].Color!.Value;
        Settled = new(to.R, to.G, to.B);
        if (_accent == to) return false;
        double k = 1 - Math.Exp(-dt * 9);
        // Sempre anda ao menos um passo: senão o arredondamento a deixaria tentando para sempre.
        byte Go(byte a, byte b) => a == b ? b : (byte)(a + Math.Sign(b - a) * Math.Clamp((int)Math.Round(Math.Abs(b - a) * k), 1, Math.Abs(b - a)));
        _accent = Color.FromRgb(Go(_accent.R, to.R), Go(_accent.G, to.G), Go(_accent.B, to.B));
        Gold = new ImmutableSolidColorBrush(_accent);
        return _accent != to;
    }

    public bool Styling { get; private set; }
    int _option;
    double _slide;
    readonly List<(Rect Box, Action Do)> _options = [];

    public void Shutter() { Styling = _reading = false; _slide = 0; }
    public void Style() { Styling = true; _reading = false; _option = 0; Startup.Read(); Check(); Kick(); }

    // Os Ajustes em grupos curtos: cada um cabe inteiro no disco, sem rolagem.
    record Group(string Name, string Glyph, List<(string Label, string Value, Action<int> Change)> Rows);
    const int Groups_ = 5;
    Group Options(int group)
    {
        Look k = Taste;
        static int Turn(int v, int by, int n) => ((v + by) % n + n) % n;
        var all = new List<(string, string, Action<int>)>();
        switch (group)
        {
            case 0:
                if (this is Orbit) all.Add(("Visual", Visuals[Turn(k.Style, 0, 3)], d => k.Style = Turn(k.Style, d, 3)));
                else all.Add(("Tamanho das capas", Sizes[Turn(k.Size, 0, 3)], d => k.Size = Turn(k.Size, d, 3)));
                all.Add(("Cor de destaque", Accents[Turn(k.Accent, 0, Accents.Length)].Name, d => k.Accent = Turn(k.Accent, d, Accents.Length)));
                all.Add(("Nome do jogo", k.Logo ? "Logo oficial" : "Texto", _ => k.Logo = !k.Logo));
                if (this is Orbit) all.Add(("Informações do jogo", Infos[Turn(k.Info, 0, 3)], d => k.Info = Turn(k.Info, d, 3)));
                all.Add(("Fonte", Fonts[Turn(k.Font, 0, Fonts.Length)].Name, d => k.Font = Turn(k.Font, d, Fonts.Length)));
                if (Console) all.Add(("Dicas dos botões", k.Hints ? "Mostrar" : "Ocultar", _ => k.Hints = !k.Hints));
                return new("Aparência", "\uE790", all);
            case 1:
                all.Add(("Arte de fundo", Arts[Turn(k.Art, 0, 3)], d => k.Art = Turn(k.Art, d, 3)));
                all.Add(("Qualidade das imagens", Sharps[Turn(k.Sharp, 0, 3)], d => { k.Sharp = Turn(k.Sharp, d, 3); Shell.Sharpen(); }));
                all.Add(("Movimento da arte", k.Drift ? "Ligado" : "Desligado", _ => k.Drift = !k.Drift));
                if (this is Orbit && k.Style == 1) all.Add(("Partículas", k.Sparks ? "Ligadas" : "Desligadas", _ => k.Sparks = !k.Sparks));
                all.Add(("Lua ao abrir um jogo", Moons[Turn(k.Moon, 0, 4)], d => k.Moon = Turn(k.Moon, d, 4)));
                if (SteamGrid.Key != null) all.Add(("", "Esquecer a chave do SteamGridDB", _ => SteamGrid.Keep(null)));
                return new("Imagens", "\uE91B", all);
            case 2:
                all.Add(("Abrir com", new[] { "Os dois", Keys.Guide, Keys.Both, "Desligado" }[Turn(k.Quick, 0, 4)], d => k.Quick = Turn(k.Quick, d, 4)));
                if (k.Quick != 3)
                {
                    // Sem o NovaHud no PC, não há com o que combinar: a lista começa no Eclipse.
                    int from = Skin.HasHud ? 0 : 1, n = Skin.Names.Length - from, at = Math.Clamp(k.Wear, from, Skin.Names.Length - 1);
                    all.Add(("Estilo", Skin.Names[at], d => k.Wear = from + Turn(at - from, d, n)));
                    if (at != Skin.Eclipse) all.Add(("Formato", k.Shaped ? "Do estilo" : "Disco", _ => k.Shaped = !k.Shaped));
                    all.Add(("Transparência", Clears[Turn(k.Clear, 0, 4)], d => k.Clear = Turn(k.Clear, d, 4)));
                    all.Add(("Jogo com o menu aberto", k.Pause ? "Pausa" : "Continua", _ => k.Pause = !k.Pause));
                }
                return new("Menu rápido", "\uE7A1", all);
            case 3:
                all.Add(("Sons", Sounds[Turn(k.Sound, 0, 4)], d => k.Sound = Turn(k.Sound, d, 4)));
                all.Add(("Música", Musics[Turn(k.Music, 0, 4)], d => k.Music = Turn(k.Music, d, 4)));
                all.Add(("Vibração do controle", k.Rumble ? "Ligada" : "Desligada", _ => k.Rumble = !k.Rumble));
                all.Add(("Botões", Pads[Turn(k.Pad, 0, 3)], d => k.Pad = Turn(k.Pad, d, 3)));
                all.Add(("Mouse", Mice[Turn(k.Mouse, 0, 3)], d => k.Mouse = Turn(k.Mouse, d, 3)));
                return new("Som e controle", "\uE767", all);
            default:
                all.Add(("Iniciar com o Windows", Startup.Names[Startup.Now], d => Startup.Set(Turn(Startup.Now, d, 3))));
                all.Add(("", Shell.Console ? "Usar o modo desktop" : "Usar o modo console", _ => { Store.Save(); Shell.Mode(!Shell.Console); }));
                all.Add(("", "Atualizar a biblioteca", _ => Shell.Renew(true)));
                all.Add(("", Pending is var wait and > 0 ? $"Recomendações   ·   {wait} para ver" : "Recomendações", _ => { _reading = true; _tip = 0; }));
                all.Add(("", "Voltar ao padrão", _ => Store.All.Look = new Look()));
                if (Console) all.Add(("", "Fechar o Nova", _ => { Store.Save(); Shell.Close(); }));
                return new("Nova", "\uE713", all);
        }
    }

    int _group;      // fica onde a pessoa deixou
    double _whirl;   // quanto falta para o grupo escolhido chegar ao meio do anel
    void Whirl(int to)
    {
        int by = ((to - _group) % Groups_ + Groups_) % Groups_;
        if (by > Groups_ / 2) by -= Groups_;
        _reading = false;
        if (by == 0) return;
        _group = (_group + by + Groups_) % Groups_; _whirl += by; _option = 0;
    }

    public void StyleDo(Act a)
    {
        if (_reading && a is not (Act.Look or Act.Menu or Act.Previous or Act.Next or Act.PageUp or Act.PageDown)) { ReadDo(a); Kick(); return; }
        _reading = false;
        var all = Options(_group).Rows;
        _option = Math.Min(_option, all.Count - 1);
        if (a is Act.Back or Act.Look or Act.Menu) { Styling = false; Store.Save(); }
        else if (a is Act.Previous or Act.PageUp) Whirl(_group - 1);
        else if (a is Act.Next or Act.PageDown) Whirl(_group + 1);
        else if (a is Act.Up or Act.Down) _option = (_option + (a == Act.Up ? all.Count - 1 : 1)) % all.Count;
        // Os botões do último grupo só com o A, para não acontecerem sem querer.
        else if (a == Act.Play || a is Act.Left or Act.Right && all[_option].Label != "") { all[_option].Change(a == Act.Left ? -1 : 1); Refresh(); }
        Shell.Tune();
        Kick();
    }

    // O clique foi nos Ajustes, ou fora do disco para fechar.
    protected bool StyleClick(Point p)
    {
        if (!Styling) return false;
        foreach (var (box, act) in _options) if (box.Contains(p)) { act(); Kick(); return true; }
        if (Outside(p)) { _reading = false; StyleDo(Act.Back); }
        return true;
    }

    // O disco: sobe pela direita, com parte dele fora da tela.
    (Point M, double R) Side(double open) => (new Point(Bounds.Width + (-60 + 560 * (1 - open)) * Unit, Bounds.Height / 2), 430 * Unit);
    protected bool Outside(Point p) { var (m, r) = Side(1); return Math.Pow(p.X - m.X, 2) + Math.Pow(p.Y - m.Y, 2) > r * r; }

    // O disco dos Ajustes e das Opções. Cores contidas: o destaque só acompanha, sem disputar com a arte.
    protected (Point M, double R) Lune(DrawingContext c, double open)
    {
        double s = Unit;
        var (m, r) = Side(open);
        Glow(c, m, r, 0.07 * open);
        Edge(c, m, r, new Vector(1.4 * s, 0));
        return (m, r);
    }
    // Um fio da cor de destaque em volta do escuro, mais grosso de um lado, como em todo eclipse do Nova.
    protected void Edge(DrawingContext c, Point m, double r, Vector lean)
    {
        c.DrawEllipse(Back, null, m, r, r);
        using (c.PushOpacity(0.5)) c.DrawEllipse(Gold, null, m, r, r);
        c.DrawEllipse(Back, null, m + lean, r - 2.2 * Unit, r - 2.2 * Unit);
    }
    protected static void Choice(DrawingContext c, Rect box, double s)
    {
        c.DrawRectangle(Slot, null, box, 10 * s, 10 * s);
        using (c.PushOpacity(0.55)) c.DrawRectangle(null, new Pen(Gold, 1.4 * s), box, 10 * s, 10 * s);
    }

    protected double Unit => Console ? Bounds.Height / 900 : 1;

    void StylePanel(DrawingContext c, double w, double h)
    {
        _options.Clear();
        if (_slide <= 0) return;
        double s = Unit;
        var (m, r) = Lune(c, _slide);

        // Os grupos giram pelo anel; o escolhido fica no meio.
        for (int i = 0; i < Groups_; i++)
        {
            int to = i;
            double d = i - _group + _whirl;
            while (d > 2.5) d -= Groups_;
            while (d < -2.5) d += Groups_;
            double near = Math.Clamp(1 - Math.Abs(d), 0, 1), a = d * 16.5 * Math.PI / 180, size = (22 + 9 * near) * s;
            var at = new Point(m.X - Math.Cos(a) * r, m.Y + Math.Sin(a) * r);
            using (c.PushOpacity(Math.Clamp((2.5 - Math.Abs(d)) / 0.5, 0, 1)))
            {
                c.DrawEllipse(Back, null, at, size + 5 * s, size + 5 * s);
                c.DrawEllipse(Slot, null, at, size, size);
                if (near > 0) using (c.PushOpacity(near)) c.DrawEllipse(null, new Pen(Gold, 1.6 * s), at, size, size);
                var g = Icon(Options(i).Glyph, (17 + 6 * near) * s, near > 0.5 ? Gold : Soft);
                c.DrawText(g, new Point(at.X - g.Width / 2, at.Y - g.Height / 2));
            }
            _options.Add((new Rect(at.X - size, at.Y - size, size * 2, size * 2), () => Whirl(to)));
        }

        if (_reading) { ReadPanel(c, m, s); return; }
        var (title, _, all) = Options(_group);
        _option = Math.Min(_option, all.Count - 1);
        double step = 48 * s, tall = 42 * s, wide = 404 * s, x = m.X - 372 * s, top = m.Y - all.Count * step / 2 + 6 * s;
        using var _o = c.PushOpacity(Math.Clamp(1 - Math.Abs(_whirl) * 1.6, 0, 1));
        c.DrawText(Text(title, 22 * s, Ink, 600), new Point(x + 14 * s, top - 46 * s));
        for (int i = 0; i < all.Count; i++)
        {
            var (label, value, change) = all[i];
            int row = i;
            bool on = i == _option;
            var box = new Rect(x, top + i * step, wide, tall);
            if (on) Choice(c, box, s); else if (Warm(box)) c.DrawRectangle(Lit, null, box, 10 * s, 10 * s);
            void Do(int by) { _option = row; change(by); Refresh(); Shell.Tune(); }
            var t = Text(value, 15 * s, on || label != "" ? Ink : Soft, on ? 600 : 400);
            if (label == "") { c.DrawText(t, new Point(x + 14 * s, box.Center.Y - t.Height / 2)); _options.Add((box, () => Do(1))); continue; }
            var name = Text(label, 14.5 * s, on ? Ink : Soft);
            c.DrawText(name, new Point(x + 14 * s, box.Center.Y - name.Height / 2));
            // O valor fica entre as setas, à direita. As setas só aparecem na linha escolhida.
            var hold = new Rect(box.Right - 178 * s, box.Y, 178 * s, box.Height);
            c.DrawText(t, new Point(hold.Center.X - t.Width / 2, box.Center.Y - t.Height / 2));
            if (on)
            {
                var l = Icon("\uE76B", 11 * s, Ink); var g = Icon("\uE76C", 11 * s, Ink);
                c.DrawText(l, new Point(hold.X + 12 * s, box.Center.Y - l.Height / 2));
                c.DrawText(g, new Point(hold.Right - 12 * s - g.Width, box.Center.Y - g.Height / 2));
            }
            _options.Add((hold.WithWidth(hold.Width * 0.4), () => Do(-1)));
            _options.Add((box, () => Do(1)));
        }
        double low = m.Y + 158 * s;
        if (Console) Hint(c, Hint(c, Hint(c, x + 14 * s, low, 13.5 * s, "LB RB", "Grupo"), low, 13.5 * s, "◄ ►", "Mudar"), low, 13.5 * s, "B", "Pronto");
        else { var t = Text("Pronto", 15 * s, Soft); c.DrawText(t, new Point(x + 14 * s, low)); _options.Add((new Rect(x, low - 8 * s, 120 * s, 36 * s), () => StyleDo(Act.Back))); }
    }

    // Para a prova: o que há em cada grupo.
    public string Told { get { if (_reading) return "Recomendações: " + string.Join(" | ", Advices.Select((a, i) => (i == _tip ? "*" : "") + a.Name + "=" + a.State)) + $" escondidas={Skipped.Count}"; var g = Options(_group); return g.Name + ": " + string.Join(" | ", g.Rows.Select((r, i) => (i == _option ? "*" : "") + r.Label + "=" + r.Value)); } }
}
