using Avalonia;
using Avalonia.Input;
using Avalonia.Media;

namespace NovaLauncher;

// Os jogos recentes, em três arrumações: Cinema, Planetas e Palco.
public class Orbit : Panels
{
    List<Game> _games = [];
    int _sel, _style;
    double _pos, _enter = 1;
    readonly List<(Rect Box, int Offset)> _hits = [];
    readonly List<(Rect Box, Action Do)> _again = [];
    Rect _play, _star;

    public Orbit() { Console = true; }
    public override Game? Current => _games.Count == 0 ? null : _games[Mod(_sel)];
    int Mod(int i) => ((i % _games.Count) + _games.Count) % _games.Count;
    protected override bool Blurred => _style != 0;
    protected override bool Ringed => true;
    protected override (Rect Box, double Corner)? Card
    {
        get
        {
            double u = Bounds.Height / 1440; var (m, _) = Ring(Bounds.Width, u);
            return _style switch { 0 => (Card_(m, u), 26 * u), 2 => (new Rect(m.X - 270 * u, m.Y - 405 * u, 540 * u, 810 * u), 20 * u), _ => null };
        }
    }
    static Rect Card_(Point m, double u) => new(m.X - 126 * u, m.Y - 186 * u, 252 * u, 372 * u);
    protected override double Thin => _style == 2 ? 0.45 : 0;

    public override void Refresh()
    {
        Game? keep = Current;
        _games = Shell.Games.Where(g => !g.Hidden && (g.Installed || g.LastPlayed > 0)).Take(12).ToList();
        if (_guest != null && !_games.Exists(g => g.Key == _guest) && Shell.Games.Find(g => g.Key == _guest) is { } guest) _games.Insert(0, guest);
        int i = keep == null ? -1 : _games.FindIndex(g => g.Key == keep.Key);
        if (i >= 0 && i != Mod(_sel)) _pos = _sel = i;
        int style = Math.Clamp(Taste.Style, 0, 2);
        if (style != _style) { _style = style; _enter = 0; }
        Kick();
    }

    // Na volta de um jogo oculto, ou fora dos recentes, ele aparece até a pessoa seguir adiante.
    string? _guest;
    public void Dismiss() { if (_guest == null) return; _guest = null; Refresh(); }

    public void Home(string key) { if (!_games.Exists(g => g.Key == key)) { _guest = key; Refresh(); } int i = _games.FindIndex(g => g.Key == key); if (i < 0) return; _sel = i; _pos = i; Kick(); }

    void Move(int by)
    {
        if (_games.Count == 0 || Launching) return;
        if (_guest is { } gone && Current!.Key == gone)
        {
            // Sai da fila e o vizinho toma o lugar.
            int i = Mod(_sel); _guest = null; Refresh();
            if (!_games.Exists(g => g.Key == gone)) { if (_games.Count > 0) { _sel = by > 0 ? i + by - 1 : i + by; _pos = _sel - by; } Kick(); return; }
        }
        _sel += by;
        Kick();
    }

    public override void Typed(string s) => Named(s);

    public override void Do(Act a)
    {
        if (Keys(a) || Pictures(a) || Sheet(a)) return;
        switch (a)
        {
            case Act.Left: Move(-1); break;
            case Act.Right: Move(1); break;
            case Act.Play: Launch(); break;
            case Act.Menu: OpenSheet(); break;
            case Act.Favorite: if (Current is { } g) { Shell.Star(g); Kick(); } break;
        }
    }

    protected override bool Step(double dt)
    {
        _pos = Toward(_pos, _sel, dt, 11);
        _enter = Math.Min(1, _enter + dt / 0.35);
        return Panes(dt) || _pos != _sel || _enter < 1;
    }

    // Onde o anel está em cada visual, em unidades de 1/1440 da altura.
    (Point M, double R) Ring(double w, double u) => _style switch
    {
        0 => (new Point(254 * u, 1146 * u), 186 * u),
        1 => (new Point(w / 2, 640 * u), 400 * u),
        _ => (new Point(Math.Max(650 * u, w * 0.256), 700 * u), 560 * u)
    };
    protected override (Point M, double R) Origin => Ring(Bounds.Width, Bounds.Height / 1440);

    static readonly IBrush Side = Fade(true, (0, 0.93), (0.27, 0.6), (0.58, 0)), Floor = Fade(false, (0, 0.62), (0.17, 0), (0.42, 0), (0.7, 0.8), (0.86, 1)), Dusk = Fade(false, (0, 0.62), (0.4, 0.52), (1, 0.94));

    protected override void Draw(DrawingContext c, double w, double h)
    {
        _links.Clear(); _again.Clear();
        Sky(c, w, h);
        DrawPanels(c, w, h, Unit);
    }

    void Sky(DrawingContext c, double w, double h)
    {
        double u = h / 1440;
        var all = new Rect(0, 0, w, h);
        _hits.Clear(); _play = _star = default;
        if (_style == 0)
        {
            Backdrop(c, new Rect(0, 0, w, 1280 * u));
            c.FillRectangle(Side, all);
            c.FillRectangle(Floor, all);
        }
        else { Backdrop(c, all); c.FillRectangle(Dusk, all); }
        if (Dim[Math.Clamp(Taste.Art, 0, 2)] is > 0 and var dim) using (c.PushOpacity(dim)) c.FillRectangle(Back, all);
        if (_games.Count == 0) { Center(c, Text(Shell.Ready ? "Nenhum jogo encontrado. No modo desktop dá para adicionar" : "", 34 * u, Soft), w / 2, h / 2); return; }

        Game g = Current!;
        using (c.PushOpacity(Ease(_enter)))
        {
            var (m, r) = Ring(w, u);
            if (_style == 1) Glow(c, m, r, 0.26 * (1 - Math.Min(1, Closing * 5)));
            // No Palco a lua é uma luz atrás da capa: um halo suave e um fio de anel.
            if (_style == 2)
            {
                Glow(c, m, r, 0.15 * (1 - Math.Min(1, Closing * 5)));
                if (Closing <= 0) using (c.PushOpacity(1 - Thin)) Halo(c, new Rect(m.X - r, m.Y - r, r * 2, r * 2), r, -0.9 + (_pos - _sel) * 0.9, 0, r * 0.012, 0.92);
            }
            int n = _games.Count;
            var items = new List<(double Off, int I)>();
            for (int i = 0; i < n; i++)
            {
                // No Cinema e no Palco a fila sai pela esquerda; nos Planetas, dá a volta dos dois lados.
                double o = i - _pos, low = _style == 1 ? n / 2.0 : Math.Min(1, n / 2.0);
                o -= Math.Floor((o + low) / n) * n;
                items.Add((o, i));
            }
            // Ao abrir ou voltar, o jogo do centro e o anel são da passagem: um dá lugar ao outro.
            foreach (var (o, i) in items.OrderByDescending(p => Math.Abs(p.Off)))
                using (c.PushOpacity(Closing > 0 && Math.Abs(o) < 0.5 ? 0 : 1))
                    switch (_style) { case 0: Film(c, w, u, m, o, i, n); break; case 1: World(c, w, u, m, o, i, n); break; default: Stage(c, w, u, m, o, i, n); break; }
            if (Closing <= 0 && _style == 0) { var card = Card_(m, u); Halo(c, card, 26 * u, -0.9 + (_pos - _sel) * 0.9, 0, Outline(card), 0.75); }
            if (Closing <= 0 && _style == 1) Eclipse(c, m, r, -0.9 + (_pos - _sel) * 0.9, 0);

            switch (_style)
            {
                case 0:
                    Title(c, g, new Rect(128 * u, 200 * u, 820 * u, 390 * u), 92 * u, false, low: true);
                    c.DrawText(Info(g, 32 * u), new Point(128 * u, 628 * u));
                    if (Failed(g)) Answers(c, 128 * u, 680 * u, 23 * u, Again, _again, ink: Ink);
                    else if (Fps(g, 25 * u) is { } f0) c.DrawText(f0, new Point(128 * u, 676 * u));
                    Buttons(c, g, 128 * u, 752 * u, u);
                    break;
                case 1:
                    Center(c, Info(g, 32 * u), w / 2, 1104 * u);
                    if (Failed(g)) Answers(c, w / 2, 1160 * u, 23 * u, Again, _again, true, Ink);
                    else if (Fps(g, 25 * u) is { } f1) Center(c, f1, w / 2, 1158 * u);
                    break;
                default:
                    double x = m.X + r + 80 * u, room = Math.Max(300 * u, w - x - 120 * u);
                    double wide = Title(c, g, new Rect(x, 1085 * u, Math.Min(480 * u, room * 0.5), 170 * u), 48 * u, false);
                    var info = Info(g, 30 * u, room - wide - 60 * u);
                    bool failed = Failed(g);
                    var f2 = failed ? null : Fps(g, 25 * u);
                    double iy = 1170 * u - (info.Height + (failed ? 53 * u : f2 == null ? 0 : f2.Height + 8 * u)) / 2;
                    if (failed) Answers(c, x + wide + 60 * u, iy + info.Height + 14 * u, 23 * u, Again, _again, ink: Ink);
                    c.DrawText(info, new Point(x + wide + 60 * u, iy));
                    if (f2 != null) c.DrawText(f2, new Point(x + wide + 60 * u, iy + info.Height + 8 * u));
                    break;
            }
        }

        c.DrawText(Text("Órbita", 32 * u, Ink, 600), new Point(96 * u, 56 * u));
        c.DrawText(Text("Biblioteca", 32 * u, Soft), new Point(236 * u, 56 * u));
        var clock = Text(DateTime.Now.ToString("HH:mm"), 32 * u, Ink);
        c.DrawText(clock, new Point(w - 96 * u - clock.Width, 56 * u));
        Battery(c, w - 96 * u - clock.Width - 34 * u, 56 * u + clock.Height / 2, 32 * u);
        if (!Taste.Hints) return;
        double hx = 96 * u, y = 1362 * u, f = 23 * u;
        if (Verb(g) is { } verb) hx = Hint(c, hx, y, f, "A", verb);
        hx = Hint(c, hx, y, f, "X", "Favoritar");
        hx = Hint(c, hx, y, f, "Y", "Buscar");
        hx = Hint(c, hx, y, f, "LB  RB", "Biblioteca");
        hx = Hint(c, hx, y, f, "Menu", "Opções");
        Hint(c, hx, y, f, "View", "Ajustes");
    }

    FormattedText Info(Game g, double size, double max = 0) => Shell.Toast != "" ? Text(Shell.Toast, size, Ink, 400, max)
        : Text(string.Join("   ·   ", new[] { g.Favorite ? "Favorito" : "", Played(g), Hours(g), g.Installed ? "" : "Não instalado" }.Where(s => s != "")), size, Soft, 400, max);
    FormattedText? Fps(Game g, double size) => g.Nova is not { } s ? null : Text($"Última partida: {s.Fps:0} FPS   ·   1% low {s.Low1:0}   ·   {(s.Stutters == 1 ? "1 travada" : s.Stutters + " travadas")}", size, Soft);

    void Buttons(DrawingContext c, Game g, double x, double y, double u)
    {
        var t = Text(g.Playing ? "Continuar" : g.Installed ? "Jogar" : g.Source is Manual ? "Indisponível" : "Instalar", 33 * u, g.Installed ? OnGold : Ink, 600);
        _play = new Rect(x, y, t.Width + 128 * u, 92 * u);
        c.DrawRectangle(g.Installed ? Gold : Pill, null, _play, 46 * u, 46 * u);
        c.DrawText(t, new Point(_play.Center.X - t.Width / 2, _play.Center.Y - t.Height / 2));
        _star = new Rect(_play.Right + 26 * u, y, 92 * u, 92 * u);
        c.DrawEllipse(Pill, null, _star.Center, 46 * u, 46 * u);
        var s = Icon(g.Favorite ? "\uE735" : "\uE734", 34 * u, g.Favorite ? Gold : Ink);
        c.DrawText(s, new Point(_star.Center.X - s.Width / 2, _star.Center.Y - s.Height / 2));
    }

    // Some aos poucos ao sair pela esquerda e ao dar a volta no fim da fila.
    static double Tail(double o, int n) => o < 0 ? Math.Max(0, 1 + o * 1.6) : Math.Clamp((n - 1 - o) * 1.5 + 1, 0, 1);

    void Film(DrawingContext c, double w, double u, Point m, double o, int i, int n)
    {
        double near = Math.Clamp(1 - Math.Abs(o), 0, 1), cw = (192 + (245 - 192) * near) * u, ch = (288 + (365 - 288) * near) * u;
        double x = o <= 0 ? m.X + o * 260 * u : m.X + (Math.Min(o, 1) * 268 + Math.Max(0, o - 1) * 232) * u;
        if (x - cw / 2 > w) return;
        var box = new Rect(x - cw / 2, m.Y - ch / 2, cw, ch);
        Cover(c, _games[i], box, (20 + 3 * near) * u, Tail(o, n) * (1 - Math.Clamp(o - 1, 0, 10) * 0.05));
        _hits.Add((box, (int)Math.Round(o)));
    }

    static readonly double[] Px = [0, 580, 882, 1140, 1358, 1544, 1700], Pd = [780, 300, 248, 204, 168, 136, 110], Po = [1, 1, 0.86, 0.68, 0.48, 0.3, 0];
    void World(DrawingContext c, double w, double u, Point m, double o, int i, int n)
    {
        double a = Math.Abs(o); int k = Math.Min(5, (int)a); double f = Math.Min(1, a - k);
        double At(double[] v) => v[k] + (v[k + 1] - v[k]) * f;
        double x = At(Px), d = At(Pd) * u, y = x > 560 ? Math.Pow(x - 560, 2) / 8400 : 0;
        double shown = At(Po) * (n > 3 ? Math.Clamp((n / 2.0 - a) * 1.5, 0, 1) : 1);
        var p = new Point(m.X + Math.Sign(o) * x * u, m.Y + y * u);
        if (p.X + d / 2 < 0 || p.X - d / 2 > w) return;
        Planet(c, _games[i], p, d / 2, shown);
        _hits.Add((new Rect(p.X - d / 2, p.Y - d / 2, d, d), (int)Math.Round(o)));
    }

    void Stage(DrawingContext c, double w, double u, Point m, double o, int i, int n)
    {
        double a = Math.Max(0, o), near = Math.Clamp(1 - Math.Abs(o), 0, 1), k = Math.Pow(0.885, Math.Max(0, a - 1));
        double cw = (o <= 0 ? 540 : a < 1 ? 540 - 116 * a : 424 * k) * u, x;
        if (o <= 0) x = m.X + o * 700 * u;
        else if (a < 1) x = m.X + a * 860 * u;
        else { double left = 648, whole = Math.Floor(a - 1); for (int j = 0; j < whole; j++) left += 424 * Math.Pow(0.885, j) + 34; left += (a - 1 - whole) * (424 * Math.Pow(0.885, whole) + 34); x = m.X + left * u + cw / 2; }
        if (x - cw / 2 > w) return;
        var box = new Rect(x - cw / 2, m.Y - cw * 0.75, cw, cw * 1.5);
        Cover(c, _games[i], box, 20 * u, Tail(o, n) * (1 - Math.Clamp(a * 0.13, 0, 0.8) * (1 - near)));
        _hits.Add((box, (int)Math.Round(o)));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        Point p = e.GetPosition(this);
        double u = Bounds.Height / 1440;
        if (Reply(p) || Launching || StyleClick(p)) return;
        if (Paneled)
        {
            for (int i = _links.Count - 1; i >= 0; i--) if (_links[i].Box.Contains(p)) { _links[i].Do(); return; }
            if (_keys || _name != null) return;
            if (Beside(p)) { if (_images) CloseImages(); else CloseSheet(); }
            return;
        }
        if (p.Y < 115 * u && p.X < 420 * u) { if (p.X > 215 * u) Shell.Swap(); return; }
        if (_again.Any(a => a.Box.Contains(p)) || _play.Contains(p)) { Launch(); return; }
        if (_star.Contains(p)) { Do(Act.Favorite); return; }
        foreach (var (box, o) in _hits.AsEnumerable().Reverse())
            if (box.Contains(p)) { if (o == 0) Launch(); else Move(o); return; }
    }
    public override bool Over(Point p)
    {
        if (Launching) return Asked(p);
        if (Styling) return OverStyle(p);
        if (Paneled) return _links.Any(l => l.Box.Contains(p));
        double u = Bounds.Height / 1440;
        return p.Y < 115 * u && p.X > 215 * u && p.X < 420 * u || _again.Any(a => a.Box.Contains(p)) || _play.Contains(p) || _star.Contains(p) || _hits.Any(h => h.Box.Contains(p));
    }
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e) { if (Styling) { StyleDo(e.Delta.Y > 0 ? Act.Previous : Act.Next); return; } if (_keys || _name != null) return; if (Paneled) Do(e.Delta.Y > 0 ? Act.Up : Act.Down); else Move(e.Delta.Y > 0 ? -1 : 1); }
}
