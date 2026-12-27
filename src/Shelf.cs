using Avalonia;
using Avalonia.Input;
using Avalonia.Media;

namespace NovaLauncher;

public partial class Shelf : Panels
{
    static readonly string[] Tabs = ["Todos", "Instalados", "Favoritos"];
    List<Game> _games = [];
    int _sel, _tab, _cols = 1;
    double _scroll, _target, _row = 1, _view = 1, _max;
    Rect _play, _star, _grid;
    readonly List<Rect> _tabs = [];
    // Os ocultos ficam numa aba só deles, a última, que só existe se houver algum.
    const int Veiled = -1;
    bool HasVeiled => Shell.Games.Exists(g => g.Hidden);
    protected override Collection? Set => _tab >= 3 && _tab - 3 < Sets.Count ? Sets[_tab - 3] : null;
    readonly Dictionary<int, double> _lift = [];

    public override Game? Current => _sel < _games.Count ? _games[_sel] : null;

    public override void Refresh()
    {
        Game? keep = Current;
        if (_tab >= 3 + Sets.Count || _tab == Veiled && !HasVeiled) _tab = 0;
        string find = Library.Fold(_find);
        // A busca olha a biblioteca toda, e o que começa com o texto vem primeiro.
        if (find != "") _games = Shell.Games.Where(g => !g.Hidden && Library.Fold(g.Name).Contains(find)).OrderBy(g => !Library.Fold(g.Name).StartsWith(find)).ToList();
        else
        {
            var mine = Set?.Games.ToHashSet();
            _games = Shell.Games.Where(g => _tab == Veiled ? g.Hidden : !g.Hidden && (_tab == 0 || _tab == 1 && g.Installed || _tab == 2 && g.Favorite || mine != null && mine.Contains(g.Key))).ToList();
            _games = Arrange(_games);
        }
        _sel = keep == null ? 0 : Math.Max(0, _games.IndexOf(keep));
        _lift.Clear();
        _target = _scroll = 0;
        _reveal = true;
        Kick();
    }
    bool _reveal;

    // No desktop, o topo também se alcança com o controle e as setas: a barra, os botões do jogo e as abas.
    readonly List<(Rect Box, Action Do)>[] _head = [[], [], []];
    (int Row, int At)? _up;
    int _here; // a aba atual, entre as que estão à vista
    public string Spot => _up is { } u ? $"{u.Row}:{u.At}" : "";
    void Climb(int row)
    {
        while (row is >= 0 and < 3 && _head[row].Count == 0) row--;
        if (row < 0) return;
        // Das capas, sobe para a aba atual; entre as fileiras, para o que estiver mais perto.
        if (_up is not { } u || u.At >= _head[u.Row].Count) { _up = (row, row == 2 ? Math.Min(_here, _head[2].Count - 1) : 0); Kick(); return; }
        double x = _head[u.Row][u.At].Box.Center.X;
        _up = (row, _head[row].Select((b, i) => (Math.Abs(b.Box.Center.X - x), i)).Min().i);
        Kick();
    }
    bool Heading(Act a)
    {
        if (Console) { _up = null; return false; }
        if (_up is not { } u)
        {
            if (a != Act.Up || _sel >= _cols || Launching) return false;
            Climb(2);
            return true;
        }
        var row = _head[u.Row];
        switch (a)
        {
            case Act.Left: _up = (u.Row, Math.Max(0, u.At - 1)); break;
            case Act.Right: _up = (u.Row, Math.Min(row.Count - 1, u.At + 1)); break;
            case Act.Up: if (u.Row > 0) Climb(u.Row - 1); break;
            case Act.Down:
                int next = u.Row + 1;
                while (next < 3 && _head[next].Count == 0) next++;
                if (next < 3) Climb(next); else _up = null;
                break;
            case Act.Back: _up = null; break;
            case Act.Play: if (u.At < row.Count) row[u.At].Do(); break;
            case Act.Favorite or Act.Menu or Act.Search: return false;
            default: _up = null; return false;
        }
        Kick();
        return true;
    }
    protected override void Reveal(bool top) { if (top) _target = 0; else _reveal = true; }

    // Um jogo saiu da lista: o seguinte fica no lugar dele, sem a tela pular para o começo.
    public void Close(Game gone)
    {
        int at = _games.IndexOf(gone);
        double here = _scroll;
        Refresh();
        if (at < 0) return;
        _sel = Math.Clamp(at, 0, Math.Max(0, _games.Count - 1));
        _target = _scroll = here;
    }

    public void Select(Game? g) { int i = g == null ? -1 : _games.IndexOf(g); if (i >= 0) Pick(i); }

    // Mostra este jogo, mesmo que a aba atual não o tenha.
    public void Show(Game g)
    {
        if (!_games.Contains(g)) { _tab = 0; _find = ""; Refresh(); }
        Select(g);
    }

    void Pick(int i)
    {
        if (_games.Count == 0 || Launching) return;
        _removing = null;
        if (_sheet) CloseSheet();
        _sel = Math.Clamp(i, 0, _games.Count - 1); _up = null;
        _reveal = true;
        Kick();
    }

    protected override void Tab(int t) { if (_sheet) CloseSheet(); int n = 3 + Sets.Count, low = HasVeiled ? Veiled : 0; _tab = t >= n ? low : t < low ? n - 1 : t; _nudge = 0; _find = ""; _sel = 0; Refresh(); }

    public override void Do(Act a)
    {
        if (Keys(a) || Pictures(a) || Sheet(a) || Choosing(a) || Heading(a)) return;
        switch (a)
        {
            case Act.Left: Pick(_sel - 1); break;
            case Act.Right: Pick(_sel + 1); break;
            case Act.Up: if (_sel >= _cols) Pick(_sel - _cols); break;
            case Act.Down: if (_sel / _cols < (_games.Count - 1) / _cols) Pick(_sel + _cols); break;
            case Act.PageUp: Pick(_sel - Page); break;
            case Act.PageDown: Pick(_sel + Page); break;
            case Act.Play: Launch(); break;
            case Act.Favorite: if (Current is { } g) { Shell.Star(g); if (_tab == 2) Refresh(); else Kick(); } break;
            case Act.Back: if (_drag >= 0) { _drag = -1; _press = null; Kick(); break; } _finding = false; Kick(); if (_find != "") { _find = ""; Refresh(); } break;
            case Act.Find: _finding = true; _up = null; Kick(); break;
            case Act.Previous: Tab(_tab - 1); break;
            case Act.Next: Tab(_tab + 1); break;
            case Act.Search: _keys = true; _kx = _ky = 0; Kick(); break;
            case Act.Menu: OpenSheet(); break;
        }
    }

    // As linhas que cabem na tela, menos uma: a última vista continua à vista.
    int Page => Math.Max(1, (int)(_view / _row) - 1) * _cols;

    public override void Typed(string s)
    {
        if (Launching) return;
        if (Named(s)) return;
        _typed = true; _up = null; _menu = false;
        if (_sheet || _images) return;
        if (s == "\b") { if (_find == "") return; _find = _find[..^1]; } else _find += s;
        _sel = 0;
        Refresh();
    }

    public void ScrollTo(double part) { _target = _max * part; Kick(); }

    protected override bool Step(double dt)
    {
        if (_reveal && _view > 1)
        {
            // A primeira linha mostra o topo inteiro.
            double lead = _full - _min, top = _sel < _cols ? 0 : lead + _sel / _cols * _row;
            if (top < _target) _target = top;
            double end = lead + (_sel / _cols + 1) * _row;
            if (end > _target + _view) _target = end - _view;
            _reveal = false;
        }
        _target = Math.Clamp(_target, 0, _max);
        _scroll = Math.Abs(_target - _scroll) < 0.3 ? _target : Toward(_scroll, _target, dt, 13);
        _lift.TryAdd(_sel, 0);
        if (_over >= 0) _hot.TryAdd(_over, 0);
        foreach (int i in _hot.Keys.ToList()) { double v = Toward(_hot[i], i == _over ? 1 : 0, dt, 18); if (v == 0 && i != _over) _hot.Remove(i); else _hot[i] = v; }
        foreach (int i in _lift.Keys.ToList())
        {
            double v = Toward(_lift[i], i == _sel ? 1 : 0, dt, 16);
            if (v == 0 && i != _sel) _lift.Remove(i); else _lift[i] = v;
        }
        return Panes(dt) || _scroll != _target || _hot.Any(p => p.Value != (p.Key == _over ? 1 : 0)) || _lift.Any(p => p.Value != (p.Key == _sel ? 1 : 0)) || _reveal;
    }

    // O topo mostra o jogo escolhido, com a arte dele. Ao descer pela lista, ele encolhe e dá lugar às capas.
    double _full, _min, _left;
    int _over = -1; // a capa sob o mouse
    readonly Dictionary<int, double> _hot = [];

    protected override void Draw(DrawingContext c, double w, double h)
    {
        double s = Unit, pad = Math.Min(48, w * 0.03 / s) * s, gap = 18 * s, room = w - pad * 2;
        double cell = Taste.Size switch { 0 => 138, 2 => 232, _ => 180 } * s;
        _cols = Listed ? 1 : Math.Max(1, (int)((room + gap) / (cell + gap)));
        double cw = (room - gap * (_cols - 1)) / _cols, ch = cw * 1.5;
        _row = Listed ? 64 * s : ch + gap; _left = pad;
        double foot = Console && Taste.Hints ? 48 * s : 0, drawer = Drawer(s) * _rise, low = Math.Max(foot, drawer);
        _full = (Console ? 352 : 316) * s; _min = (Console ? 190 : 156) * s;
        double lead = _full - _min;
        _view = h - _min - 14 * s - low;
        int rows = (_games.Count + _cols - 1) / _cols;
        _max = Math.Max(0, lead + rows * _row - _view);
        if (_target > _max || _rise is > 0 and < 1) { _reveal = true; Kick(); }
        double head = Math.Max(_min, _full - _scroll), p = lead <= 0 ? 0 : Math.Clamp((_full - head) / lead, 0, 1);
        double Mid(double a, double b) => (a + (b - a) * p) * s;
        double shift = Console ? 0 : -36 * s;

        // A arte segue um pouco por baixo das capas e se apaga.
        var stage = new Rect(0, 0, w, Math.Round(head + 190 * s));
        if (Current != null)
        {
            Backdrop(c, stage);
            c.FillRectangle(Shade, stage); c.FillRectangle(Low, stage);
            double dim = Math.Max(Dim[Math.Clamp(Taste.Art, 0, 2)], p * 0.45);
            if (dim > 0) using (c.PushOpacity(dim)) c.FillRectangle(Back, stage);
        }

        _grid = new Rect(0, head, w, h - head - drawer);
        double first = _full + 14 * s - _scroll;
        using (c.PushClip(_grid))
        {
            int a = Math.Max(0, (int)((head - first) / _row)) * _cols, b = Math.Min(_games.Count, ((int)((h - first) / _row) + 1) * _cols);
            _over = -1;
            for (int i = a; i < b; i++)
            {
                Rect cellAt = Cell(i);
                if (Free && Warm((Listed ? new Rect(pad, cellAt.Y - 5 * s, room, _row - 2 * s) : cellAt).Intersect(_grid))) _over = i;
                double warm = i == _sel ? 0 : _hot.GetValueOrDefault(i);
                if (Listed) { Row(c, i, s, _lift.GetValueOrDefault(i), warm); continue; }
                if (i == _sel && Closing > 0) continue; // virou a lua da passagem
                double up = _lift.GetValueOrDefault(i), grow = up * cw * 0.02;
                var r = cellAt.Inflate(grow + warm * cw * 0.012);
                if (warm > 0) using (c.PushOpacity(warm * 0.5)) c.DrawRectangle(null, new Pen(Ink, 1.6 * s), r.Inflate(3 * s), 12 * s, 12 * s);
                if (up > 0) using (c.PushOpacity(_up == null ? 1 : 0.35)) c.DrawRectangle(null, new Pen(Gold, 3 * s * up), r.Inflate(4 * s), 13 * s, 13 * s);
                Cover(c, _games[i], r, 10 * s, _games[i].Installed ? 1 : 0.5 + Math.Max(up, warm) * 0.35);
            }
            if (_games.Count == 0) c.DrawText(Text(!Shell.Ready ? "" : _find != "" ? "Nada encontrado" : _store != "" ? "Nenhum jogo desta loja aqui" : _tab == 2 ? "Nenhum favorito ainda" : _tab > 2 ? "Coleção vazia. Em Todos, escolha um jogo e abra Opções" : "Nada encontrado", 17 * s, Soft), new Point(pad, head + 20 * s));
        }

        _links.Clear();
        foreach (var row in _head) row.Clear();
        double nav = 28 * s, right = w - pad;
        if (Console)
        {
            c.DrawText(Text("Órbita", 20 * s, Soft), new Point(pad, nav));
            c.DrawText(Text("Biblioteca", 20 * s, Ink, 600), new Point(pad + 87 * s, nav));
            _links.Add((new Rect(pad - 8 * s, nav - 8 * s, 80 * s, 44 * s), Shell.Swap));
            var clock = Text(DateTime.Now.ToString("HH:mm"), 20 * s, Ink);
            c.DrawText(clock, new Point(right - clock.Width, nav));
            Battery(c, right - clock.Width - 20 * s, nav + clock.Height / 2, 20 * s);
        }
        else
        {
            foreach (var (text, act) in new (string, Action)[] { ("Ajustes", Style), ("Modo console", () => Shell.Mode(true)), ("Adicionar jogo", Shell.AddGame) })
            {
                double tw = Text(text, 15 * s, Soft).Width;
                Link(text, right - tw, 20 * s, 15 * s, act); _head[0].Insert(0, _links[^1]);
                right -= tw + 28 * s;
            }
        }

        // O jogo escolhido: nome ou logo, e ao lado os botões e os dados.
        _play = _star = default;
        double my = Mid(142, 102) + shift, bx = Mid(190, 62), box = Math.Min(340 * s, w * 0.3);
        if (Current is { } g)
        {
            double wide = Title(c, g, new Rect(pad, my - bx / 2 + 28 * s * (1 - p), box * (1 - 0.35 * p), bx), Mid(38, 24), false, p > 0.5 ? 1 : 2);
            Details(c, g, pad + Math.Max(wide, 120 * s) + 44 * s, my + 28 * s * (1 - p), w - pad, s, p);
        }
        else if (Set is { } empty && _find == "")
        {
            c.DrawText(Text(empty.Name, 34 * s, Ink, 600, room * 0.5), new Point(pad, my - 22 * s));
            double ex = pad + Text(empty.Name, 34 * s, Ink, 600, room * 0.5).Width + 34 * s;
            Round(c, "\uE712", new Point(ex + 23 * s, my), s, Ink, OpenSheet); _head[1].Add(_links[^1]);
        }

        // Abas: as três fixas e as coleções. Se não couberem, a fila anda para manter a atual à vista.
        double ty = head - 42 * s;
        double tools = Desk ? Tools(w, s) : 0;
        if (Console)
        {
            var find = Text(_find == "" || _keys ? $"{_games.Count} {(_games.Count == 1 ? "jogo" : "jogos")}" : _find, 17 * s, _find == "" || _keys ? Soft : Ink);
            c.DrawText(find, new Point(w - pad - find.Width, ty));
            tools = Math.Max(find.Width, 150 * s);
        }
        else Toolbar(c, w, w - pad, ty + 12 * s, s);
        int here = _tab == Veiled ? 3 + Sets.Count : _tab;
        var names = Tabs.Concat(Sets.Select(k => k.Name)).Concat(HasVeiled ? ["Ocultos"] : Array.Empty<string>()).Select((n, i) => Text(n, 17 * s, i == here && _find == "" ? Ink : Desk ? Mist : Soft, i == here && _find == "" ? 600 : 400)).ToList();
        double space = room - tools - (Desk ? 70 : 30) * s, x = 0;
        double until = names.Take(here + 1).Sum(t => t.Width + 30 * s), all = names.Sum(t => t.Width + 30 * s);
        // A roda do mouse anda com a fila; arrastando um jogo, ela acompanha a mão.
        double over = Math.Max(0, all - space);
        _nudge = Math.Clamp(_nudge, -over, over);
        double slide = Math.Clamp(Math.Clamp(until + 60 * s - space, 0, over) + _nudge, 0, over);
        if (_drag >= 0 && Held_ is { } hand) slide = over * Math.Clamp((hand.X - pad - 60 * s) / Math.Max(1, space - 120 * s), 0, 1);
        _tabsAt = new Rect(pad, ty - 10 * s, space + 40 * s, 44 * s);
        _tabs.Clear();
        using (c.PushClip(new Rect(pad - 8 * s, ty - 10 * s, space + 8 * s, 44 * s)))
        {
            for (int i = 0; i < names.Count; i++)
            {
                var t = names[i];
                var spot_ = new Rect(pad + x - slide - 8 * s, ty - 6 * s, t.Width + 16 * s, 36 * s);
                bool takes = _drag >= 0 && i >= 2 && i < 3 + Sets.Count;
                if (takes) { c.DrawRectangle(Held_ is { } hold && spot_.Contains(hold) ? Pill : Lit, new Pen(Gold, (Held_ is { } on && spot_.Contains(on) ? 2 : 0.8) * s), spot_, 18 * s, 18 * s); }
                else if (Desk && Free && Warm(spot_) && i != here) c.DrawRectangle(Lit, null, spot_, 18 * s, 18 * s);
                c.DrawText(t, new Point(pad + x - slide, ty));
                if (i == here && _find == "") c.DrawRectangle(Gold, null, new Rect(pad + x - slide, ty + 27 * s, t.Width, 3 * s), 1.5 * s, 1.5 * s);
                _tabs.Add(new Rect(pad + x - slide - 8 * s, ty - 8 * s, t.Width + 16 * s, 42 * s).Intersect(new Rect(pad - 8 * s, 0, space, h)));
                int to = i;
                if (i == here) _here = _head[2].Count;
                if (_tabs[i].Width > 0) _head[2].Add((_tabs[i], () => { Tab(to == 3 + Sets.Count ? Veiled : to); }));
                x += t.Width + 30 * s;
            }
        }
        if (Desk)
        {
            Link("+", pad + Math.Min(x - slide, space + 16 * s), ty - 2 * s, 19 * s, () => Ask("Nome da nova coleção", "", n => { Create(n, null); }));
            _head[2].Add(_links[^1]);
            _plus = _links[^1].Box;
        }
        if (Desk) _head[2].AddRange([(_sorter, OpenMenu), (_field, () => { if (Shell.Typing) _finding = true; else { _up = null; Do(Act.Search); } })]);
        if (_up is { } spot)
        {
            if (Console || _head[spot.Row].Count == 0) _up = null;
            else
            {
                if (spot.At >= _head[spot.Row].Count) _up = spot = (spot.Row, _head[spot.Row].Count - 1);
                var ring = _head[spot.Row][spot.At].Box;
                if (spot.Row == 1) ring = ring.Inflate(5 * s);
                if (!Paneled && !Styling) c.DrawRectangle(null, new Pen(Gold, 2 * s), ring, ring.Height / 2, ring.Height / 2);
            }
        }

        void Link(string text, double lx, double ly, double size, Action act)
        {
            var t = Text(text, size, Mist);
            var box = new Rect(lx - 10 * s, ly - 7 * s, t.Width + 20 * s, t.Height + 14 * s);
            if (Free && Warm(box) || _drag >= 0 && text == "+") c.DrawRectangle(Lit, _drag >= 0 ? new Pen(Gold, (Held_ is { } on && box.Contains(on) ? 2 : 0.8) * s) : null, box, box.Height / 2, box.Height / 2);
            c.DrawText(t, new Point(lx, ly));
            _links.Add((new Rect(lx - 8 * s, ly - 8 * s, t.Width + 16 * s, t.Height + 16 * s), act));
        }

        if (foot > 0 && _rise < 1 && !_images && _tips > 0)
        using (c.PushOpacity(_tips))
        {
            c.FillRectangle(Bottom, new Rect(0, h - 90 * s, w, 90 * s));
            double hx = pad, hy = h - 36 * s, f = 14.4 * s;
            if (Current is { } at && Verb(at) is { } verb) hx = Hint(c, hx, hy, f, "A", verb);
            hx = Hint(c, hx, hy, f, "X", "Favoritar");
            hx = Hint(c, hx, hy, f, "Y", "Buscar");
            hx = Hint(c, hx, hy, f, "LB  RB", "Abas");
            hx = Hint(c, hx, hy, f, "LT  RT", "Página");
            hx = Hint(c, hx, hy, f, "Menu", "Opções");
            hx = Hint(c, hx, hy, f, "View", "Ajustes");
            Hint(c, hx, hy, f, "B", _find != "" ? "Limpar" : "Órbita");
        }
        if (Styling) _menu = false;
        MenuPanel(c, w, h, s);
        DrawPanels(c, w, h, s);
        Ghost(c, s);
    }

    static readonly IBrush Shade = Fade(true, (0, 0.92), (0.32, 0.55), (0.65, 0.08), (1, 0.08)), Low = Fade(false, (0, 0.55), (0.2, 0.1), (0.45, 0.25), (0.8, 0.88), (1, 1)), Bottom = Fade(false, (0, 0), (0.65, 0.92), (1, 1));

    // Na abertura, o eclipse nasce em volta da capa escolhida.
    protected override (Point M, double R) Origin
    {
        get
        {
            double s = Unit, gap = 18 * s, cw = (Bounds.Width - _left * 2 - gap * (_cols - 1)) / _cols;
            return (new Point(_left + _sel % _cols * (cw + gap) + cw / 2, _full + 14 * s - _scroll + _sel / _cols * _row + cw * 0.75), cw * 0.62);
        }
    }

    protected override (Rect Box, double Corner)? Card
    {
        get
        {
            var (m, r) = Origin; double cw = r / 0.62 * 1.04;
            return (new Rect(m.X - cw / 2, m.Y - cw * 0.75, cw, cw * 1.5), 11 * Unit);
        }
    }

    void Round(DrawingContext c, string glyph, Point m, double s, IBrush ink, Action act)
    {
        c.DrawEllipse(Pill, null, m, 23 * s, 23 * s);
        if (Free && Warm(new Rect(m.X - 23 * s, m.Y - 23 * s, 46 * s, 46 * s))) c.DrawEllipse(Lit, null, m, 23 * s, 23 * s);
        var t = Icon(glyph, 17 * s, ink);
        c.DrawText(t, new Point(m.X - t.Width / 2, m.Y - t.Height / 2));
        _links.Add((new Rect(m.X - 23 * s, m.Y - 23 * s, 46 * s, 46 * s), act));
    }

    void Details(DrawingContext c, Game g, double x, double my, double right, double s, double p)
    {
        bool gone = !g.Installed && g.Source is Manual;
        var play = Text(g.Playing ? "Continuar" : g.Installed ? "Jogar" : gone ? "Indisponível" : "Instalar", 17 * s, g.Installed ? OnGold : Ink, 600);
        _play = new Rect(x, my - 23 * s, play.Width + 64 * s, 46 * s);
        c.DrawRectangle(g.Installed ? Gold : Pill, null, _play, 23 * s, 23 * s);
        if (Free && Warm(_play)) c.DrawRectangle(Lit, null, _play, 23 * s, 23 * s);
        c.DrawText(play, new Point(_play.Center.X - play.Width / 2, _play.Center.Y - play.Height / 2));
        var m = new Point(_play.Right + 37 * s, my);
        _star = new Rect(m.X - 23 * s, m.Y - 23 * s, 46 * s, 46 * s);
        Round(c, g.Favorite ? "\uE735" : "\uE734", m, s, g.Favorite ? Gold : Ink, () => Do(Act.Favorite));
        _head[1].AddRange([(_play, Launch), (_star, () => Do(Act.Favorite))]);
        if (!Console) { m += new Vector(58 * s, 0); Round(c, "\uE712", m, s, Ink, OpenSheet); _head[1].Add(_links[^1]); }
        double tx = m.X + 45 * s, room = right - tx;
        if (room < 80 * s) return;
        var inside = Sets.Where(k => k.Games.Contains(g.Key)).Select(k => k.Name).ToList();
        string sets = inside.Count > 2 ? $"{inside[0]} e mais {inside.Count - 1}" : string.Join(", ", inside);
        var one = Shell.Toast != "" ? Text(Shell.Toast, 16 * s, Ink, 400, room)
            : Text(string.Join("   ·   ", new[] { Played(g), Hours(g) }.Where(v => v != "")), 16 * s, Ink, 400, room);
        string where = g.Installed ? g.Source.Name : gone ? "Executável não encontrado" : g.Source.Name + ", não instalado";
        if (g.Nova is { } n) where += $"   ·   {n.Fps:0} FPS na última partida, 1% low {n.Low1:0}";
        if (sets != "") where += "   ·   " + sets;
        c.DrawText(one, new Point(tx, my - 23 * s));
        if (Failed(g)) Answers(c, tx, my + 3 * s, 13 * s, Again, _links, ink: Ink);
        else c.DrawText(Text(where, 14.5 * s, Mist, 400, room), new Point(tx, my + 3 * s));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        Point p = e.GetPosition(this);
        var hand = e.GetCurrentPoint(this).Properties;
        _press = null;
        if (!hand.IsLeftButtonPressed)
        {
            // Botão direito: as opções do jogo ou da coleção.
            if (!hand.IsRightButtonPressed || !Free) { if (hand.IsRightButtonPressed && _menu) { _menu = false; Kick(); } return; }
            int tab = _tabs.FindIndex(t => t.Contains(p));
            if (tab >= 3 && tab < 3 + Sets.Count) { Tab(tab); OpenSheet(); }
            else if (At(p) is { } one) { Pick(one); OpenSheet(); }
            return;
        }
        _up = null; _finding = false; Kick();
        if (Reply(p) || Launching || StyleClick(p)) return;
        if (_menu)
        {
            int row = _rows.FindIndex(r => r.Box.Contains(p));
            if (row >= 0) { _pick = _rows[row].At; Menu()[_pick].Do?.Invoke(); }
            else if (!_board.Contains(p)) _menu = false;
            Kick();
            return;
        }
        // O que está por cima foi desenhado por último.
        for (int i = _links.Count - 1; i >= 0; i--) if (_links[i].Box.Contains(p) && (!(_images || _sheet) || !Beside(p) || _rise > 0 && p.Y > _grid.Bottom)) { _links[i].Do(); return; }
        if (_rise > 0 && p.Y > _grid.Bottom) return;
        if (_images) { if (Beside(p)) CloseImages(); return; }
        if (_sheet) { if (Beside(p)) CloseSheet(); return; }
        for (int i = 0; i < _tabs.Count; i++) if (_tabs[i].Contains(p)) { Tab(i == 3 + Sets.Count ? Veiled : i); return; }
        if (_play.Contains(p)) { Launch(); return; }
        if (At(p) is { } hit) { if (hit == _sel && e.ClickCount == 2) Launch(); else { Pick(hit); if (Desk) _press = (p, hit); } }
    }

    public override bool Over(Point p)
    {
        if (Launching) return Asked(p);
        if (Styling) return OverStyle(p);
        if (_menu) return _rows.Any(r => r.Box.Contains(p));
        if (_links.Any(l => l.Box.Contains(p) && (!(_images || _sheet) || !Beside(p) || _rise > 0 && p.Y > _grid.Bottom))) return true;
        return !Paneled && !(_rise > 0 && p.Y > _grid.Bottom) && (_play.Contains(p) || _star.Contains(p) || _tabs.Any(t => t.Contains(p)) || At(p) != null);
    }

    int? At(Point p)
    {
        if (!_grid.Contains(p)) return null;
        double s = Unit, gap = 18 * s, cw = (Bounds.Width - _left * 2 - gap * (_cols - 1)) / _cols;
        int col = (int)Math.Floor((p.X - _left) / (cw + gap)), row = (int)Math.Floor((p.Y - _full - 14 * s + _scroll) / _row), i = row * _cols + col;
        return row >= 0 && col >= 0 && col < _cols && i >= 0 && i < _games.Count ? i : null;
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        if (_menu) return;
        if (Desk && Free && _tabsAt.Contains(e.GetPosition(this))) { _nudge -= Math.Sign(e.Delta.Y + e.Delta.X) * 90 * Unit; Kick(); return; }
        if (Styling) { StyleDo(e.Delta.Y > 0 ? Act.Previous : Act.Next); return; }
        if (_images) { Pictures(e.Delta.Y > 0 ? Act.Up : Act.Down); return; }
        if (_sheet) { _line = Math.Clamp(_line - Math.Sign(e.Delta.Y), 0, Choices().Count - 1); _deleting = null; Kick(); return; }
        _target = Math.Clamp(_target - e.Delta.Y * _row * 0.6, 0, _max);
        Kick();
    }

    // Para a prova automática.
    public string State => $"aba={_tab} jogos={_games.Count} atual={Current?.Name} busca='{_find}' nome={_name ?? "-"} teclado={_keys} painel={_sheet} linha={_line} colecoes=[{string.Join(", ", Sets.Select(k => $"{k.Name}:{k.Games.Count}"))}]";
}
