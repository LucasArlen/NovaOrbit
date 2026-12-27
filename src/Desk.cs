using Avalonia;
using Avalonia.Input;
using Avalonia.Media;

namespace NovaLauncher;

// O que a Biblioteca tem só no modo desktop: pesquisar, ordenar, filtrar, ver em lista e arrastar.
public partial class Shelf
{
    static readonly string[] Sorts = ["Recentes", "Nome", "Horas jogadas"];
    bool Desk => !Console;
    bool Listed => Desk && Store.All.Rows;
    int Sort => Desk ? Math.Clamp(Store.All.Sort, 0, 2) : 0;
    string _store = "";      // a loja escolhida; vale até fechar, para ninguém achar que os jogos sumiram
    bool _finding;           // o campo de pesquisa está com o cursor
    bool _menu; int _pick;
    Rect _field, _sorter, _board;
    readonly List<(Rect Box, int At)> _rows = [];
    // Nada aberto por cima: só assim o que está atrás responde ao mouse.
    bool Free => !Paneled && !Styling && !_menu && !Launching && _drag < 0;

    static string From(Game g) => g.Source.Name;
    List<Game> Arrange(List<Game> all)
    {
        if (!Desk) return all;
        if (_store != "" && !Shell.Games.Exists(g => From(g) == _store)) _store = "";
        IEnumerable<Game> some = _store == "" ? all : all.Where(g => From(g) == _store);
        return (Sort switch { 1 => some.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase), 2 => some.OrderByDescending(g => g.Minutes), _ => some }).ToList();
    }

    // --- pesquisa e o botão de ordenar ---
    double Tools(double w, double s) => Broad_(w, s) + 12 * s + Sorting(s).Width + 58 * s;
    static double Broad_(double w, double s) => (w < 1150 * s ? 168 : 236) * s;
    FormattedText Sorting(double s) => Text(Sorts[Sort] + (_store == "" ? "" : "   ·   " + _store), 15 * s, Ink);

    void Toolbar(DrawingContext c, double w, double right, double middle, double s)
    {
        double tall = 36 * s, round = tall / 2, wide = Broad_(w, s);
        _field = new Rect(right - wide, middle - round, wide, tall);
        bool live = _finding || _find != "";
        c.DrawRectangle(Pill, live ? new Pen(Gold, 1.4 * s) : null, _field, round, round);
        if (Free && Warm(_field)) c.DrawRectangle(Lit, null, _field, round, round);
        var lens = Icon("\uE721", 14 * s, live ? Ink : Mist);
        c.DrawText(lens, new Point(_field.X + 14 * s, middle - lens.Height / 2));
        double tx = _field.X + 38 * s, room = wide - 38 * s - (_find != "" ? 40 : 14) * s;
        int n = Shell.Games.Count(g => !g.Hidden);
        var t = _find != "" ? Text(_find, 15 * s, Ink, 400, room) : Text(_finding ? "" : wide > 200 * s ? $"Pesquisar em {n} {(n == 1 ? "jogo" : "jogos")}" : "Pesquisar", 15 * s, Mist, 400, room);
        double up = middle - Text("A", 15 * s, Ink).Height / 2;
        c.DrawText(t, new Point(tx, up));
        if (_finding) c.FillRectangle(Gold, new Rect(tx + (_find == "" ? 0 : Math.Min(room, t.WidthIncludingTrailingWhitespace) + 1 * s), middle - 9 * s, 1.6 * s, 18 * s));
        _links.Add((_field, () => { _finding = true; Kick(); }));
        if (_find != "")
        {
            var box = new Rect(_field.Right - tall, _field.Y, tall, tall);
            var x = Icon("\uE711", 11 * s, Free && Warm(box) ? Ink : Mist);
            c.DrawText(x, new Point(box.Center.X - x.Width / 2, middle - x.Height / 2));
            _links.Add((box, () => { _find = ""; Refresh(); }));
        }

        var what = Sorting(s);
        double all = what.Width + 58 * s;
        _sorter = new Rect(_field.X - 12 * s - all, middle - round, all, tall);
        c.DrawRectangle(Pill, _menu ? new Pen(Gold, 1.4 * s) : null, _sorter, round, round);
        if (Free && Warm(_sorter)) c.DrawRectangle(Lit, null, _sorter, round, round);
        var i = Icon("\uE8CB", 14 * s, _store == "" ? Mist : Gold);
        c.DrawText(i, new Point(_sorter.X + 14 * s, middle - i.Height / 2));
        c.DrawText(what, new Point(_sorter.X + 38 * s, middle - what.Height / 2));
        _links.Add((_sorter, OpenMenu));
    }

    // Fecha o que estiver aberto, para trocar de tela.
    public void Calm() { _menu = _finding = false; _up = null; if (_keys || _name != null) Done(false); if (_sheet) CloseSheet(); }

    void OpenMenu() { _menu = true; _pick = Sort; Kick(); }

    // Duas colunas: ordem e visual de um lado, lojas do outro.
    List<(int Column, string Text, bool On, Action? Do)> Menu()
    {
        var all = new List<(int, string, bool, Action?)>();
        for (int k = 0; k < Sorts.Length; k++) { int to = k; all.Add((0, Sorts[k], Sort == k, () => { Store.All.Sort = to; Fresh(); })); }
        all.Add((0, "Capas", !Listed, () => { Store.All.Rows = false; Fresh(); }));
        all.Add((0, "Lista", Listed, () => { Store.All.Rows = true; Fresh(); }));
        all.Add((1, "Todas", _store == "", () => { _store = ""; Fresh(); }));
        foreach (string name in Shell.Games.Where(g => !g.Hidden).GroupBy(From).OrderByDescending(g => g.Count()).Select(g => g.Key))
            all.Add((1, name, _store == name, () => { _store = name; Fresh(); }));
        return all;
        void Fresh() { Store.Save(); _sel = 0; _games = []; Refresh(); }
    }

    bool Choosing(Act a)
    {
        if (!_menu) return false;
        var all = Menu();
        _pick = Math.Clamp(_pick, 0, all.Count - 1);
        int side = all[_pick].Column, first = all.FindIndex(m => m.Column == side), n = all.Count(m => m.Column == side);
        switch (a)
        {
            case Act.Up: _pick = first + (_pick - first + n - 1) % n; break;
            case Act.Down: _pick = first + (_pick - first + 1) % n; break;
            case Act.Left or Act.Right:
                int other = all.FindIndex(m => m.Column != side);
                if (other >= 0) _pick = other + Math.Min(_pick - first, all.Count(m => m.Column != side) - 1);
                break;
            case Act.Play: all[_pick].Do?.Invoke(); break;
            case Act.Back or Act.Menu: _menu = false; break;
            default: _menu = false; return a is not (Act.Previous or Act.Next);
        }
        Kick();
        return true;
    }

    void MenuPanel(DrawingContext c, double w, double h, double s)
    {
        _rows.Clear();
        if (!_menu) return;
        var all = Menu();
        const double line = 36, head = 40, gap = 14;
        int left = all.Count(m => m.Column == 0), right = all.Count - left;
        double wide = 440 * s, tall = Math.Max(head * 2 + gap + left * line, head + right * line) * s + 24 * s;
        double x = Math.Max(12 * s, Math.Min(_sorter.X, w - _left - wide)), y = Math.Max(12 * s, Math.Min(_sorter.Bottom + 10 * s, h - tall - 12 * s));
        _board = new Rect(x, y, wide, tall);
        c.DrawRectangle(Back, null, _board, 20 * s, 20 * s);
        using (c.PushOpacity(0.4)) c.DrawRectangle(null, new Pen(Gold, 1.4 * s), _board, 20 * s, 20 * s);
        double[] at = [y + 12 * s, y + 12 * s];
        for (int i = 0; i < all.Count; i++)
        {
            var (col, text, on, _) = all[i];
            double cx = x + 12 * s + col * 196 * s, cw = (col == 0 ? 184 : 220) * s;
            string? over = i == 0 ? "Ordenar por" : i == Sorts.Length ? "Ver como" : i == left ? "Loja" : null;
            if (over != null)
            {
                if (i == Sorts.Length) at[col] += gap * s;
                c.DrawText(Text(over, 13.5 * s, Faint), new Point(cx + 14 * s, at[col] + 12 * s));
                at[col] += head * s;
            }
            var box = new Rect(cx, at[col], cw, line * s);
            at[col] += line * s;
            if (i == _pick) Choice(c, box.Deflate(new Thickness(0, 1.5 * s)), s);
            else if (Warm(box)) c.DrawRectangle(Lit, null, box.Deflate(new Thickness(0, 1.5 * s)), 10 * s, 10 * s);
            var t = Text(text, 15 * s, on || i == _pick ? Ink : Soft, on ? 600 : 400, cw - 50 * s);
            c.DrawText(t, new Point(cx + 14 * s, box.Center.Y - t.Height / 2));
            if (on) c.DrawEllipse(Gold, null, new Point(box.Right - 18 * s, box.Center.Y), 5 * s, 5 * s);
            _rows.Add((box, i));
        }
    }

    // --- lista ---
    // Onde fica a capa de cada jogo, nas duas formas de ver.
    Rect Cell(int i)
    {
        double s = Unit, gap = 18 * s, y = _full + 14 * s - _scroll + i / _cols * _row;
        if (Listed) return new Rect(_left + 12 * s, y + 6 * s, 34 * s, 51 * s);
        double cw = (Bounds.Width - _left * 2 - gap * (_cols - 1)) / _cols;
        return new Rect(_left + i % _cols * (cw + gap), y, cw, cw * 1.5);
    }

    void Row(DrawingContext c, int i, double s, double up, double warm)
    {
        Game g = _games[i];
        Rect art = Cell(i), line = new(_left, art.Y - 5 * s, Bounds.Width - _left * 2, _row - 2 * s);
        if (warm > 0) using (c.PushOpacity(warm)) c.DrawRectangle(Lit, null, line, 12 * s, 12 * s);
        if (up > 0) using (c.PushOpacity(up * (_up == null ? 1 : 0.35))) { c.DrawRectangle(Slot, null, line, 12 * s, 12 * s); c.DrawRectangle(null, new Pen(Gold, 2 * s), line, 12 * s, 12 * s); }
        if (i != _sel || Closing <= 0) Cover(c, g, art, 5 * s, g.Installed ? 1 : 0.5);
        double x = art.Right + 18 * s, end = line.Right - 18 * s, played = end - 170 * s, hours = played - 110 * s, shop = hours - 180 * s;
        void Put(string text, double at, double wide, IBrush ink, int weight = 400, double size = 15)
        {
            if (text == "" || wide < 30 * s) return;
            var t = Text(text, size * s, ink, weight, wide);
            c.DrawText(t, new Point(at, line.Center.Y - t.Height / 2));
        }
        IBrush soft = g.Installed ? Soft : Faint;
        double name = shop - x - 40 * s;
        Put(g.Name, x, name, g.Installed ? Ink : Soft, i == _sel ? 600 : 400, 16.5);
        if (g.Favorite) { var star = Icon("\uE735", 13 * s, Gold); c.DrawText(star, new Point(shop - 28 * s, line.Center.Y - star.Height / 2)); }
        Put(From(g), shop, 170 * s, soft);
        Put(Hours(g), hours, 100 * s, soft);
        Put(Played(g), played, 170 * s, soft);
    }

    // --- arrastar para uma coleção ---
    int _drag = -1; (Point At, int I)? _press;
    Rect _plus, _tabsAt;
    double _nudge;
    // Favoritos, as coleções e o "+" recebem o jogo.
    int Target(Point p)
    {
        if (_plus.Contains(p)) return 1000;
        int i = _tabs.FindIndex(t => t.Contains(p));
        return i >= 2 && i < 3 + Sets.Count ? i : -1;
    }
    void Drop(Point p)
    {
        Game? g = _drag < _games.Count ? _games[_drag] : null;
        int to = Target(p);
        _drag = -1; Kick();
        if (g == null || to < 0) return;
        if (to == 1000) { Ask("Nome da nova coleção", "", n => { Create(n, g); Shell.Notice($"{g.Name} está em {n}"); }); return; }
        if (to == 2) { if (!g.Favorite) Shell.Star(g); Shell.Notice("Adicionado aos favoritos"); return; }
        Collection set = Sets[to - 3];
        if (set.Games.Contains(g.Key)) { Shell.Notice("Já está em " + set.Name); return; }
        set.Games.Add(g.Key); Store.Save();
        Shell.Notice("Adicionado a " + set.Name);
    }
    void Ghost(DrawingContext c, double s)
    {
        if (_drag < 0 || _drag >= _games.Count || Held_ is not { } p) return;
        double cw = 96 * s;
        var r = new Rect(p.X + 10 * s, p.Y + 6 * s, cw, cw * 1.5);
        c.DrawRectangle(Back, null, r.Inflate(3 * s), 11 * s, 11 * s);
        Cover(c, _games[_drag], r, 9 * s, 1);
        if (Target(p) >= 0) c.DrawRectangle(null, new Pen(Gold, 2.4 * s), r.Inflate(3 * s), 11 * s, 11 * s);
    }
    Point? Held_;

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Point p = e.GetPosition(this);
        if (_press is { } from && _drag < 0 && Math.Abs(p.X - from.At.X) + Math.Abs(p.Y - from.At.Y) > 10 && Free) { _drag = from.I; e.Pointer.Capture(this); }
        if (_drag >= 0) { Held_ = p; Kick(); }
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _press = null;
        // Soltar o mouse já avisa que ele se foi: o jogo é entregue antes.
        if (_drag >= 0) { Drop(e.GetPosition(this)); e.Pointer.Capture(null); }
    }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) { base.OnPointerCaptureLost(e); _press = null; if (_drag >= 0) { _drag = -1; Kick(); } }

    // Para a prova.
    public string Desktop => $"ordem={Sorts[Sort]} loja='{_store}' lista={Listed} menu={_menu}:{_pick} cursor={_finding} jogos={_games.Count} primeiro={_games.FirstOrDefault()?.Name}";
    public Rect Where(string what) => what switch { "campo" => _field, "ordem" => _sorter, "mais" => _plus, _ when what.StartsWith("aba") => _tabs[int.Parse(what[3..])], _ when what.StartsWith("item") => _rows[int.Parse(what[4..])].Box, _ => Cell(int.Parse(what)) };
}
