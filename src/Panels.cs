using Avalonia;
using Avalonia.Media;

namespace NovaLauncher;

// O que abre por cima da Órbita e da Biblioteca: opções do jogo, imagens e teclado.
public abstract partial class Panels : View
{
    protected string _find = "";
    protected readonly List<(Rect Box, Action Do)> _links = [];
    protected Game? _removing;   // pediu para remover e falta confirmar
    protected static List<Collection> Sets => Store.All.Collections;
    // Só a Biblioteca tem abas e lista.
    protected virtual Collection? Set => null;
    protected virtual void Tab(int t) { }
    protected virtual void Reveal(bool top) { }

    protected override bool Covered => base.Covered || Paneled;
    public bool Paneled => _keys || _name != null || _sheet || _images;

    protected bool Panes(double dt)
    {
        bool pictures = Preview(dt);
        double rise = _keys || _name != null ? 1 : 0, open = _sheet ? 1 : 0;
        _rise = Toward(_rise, rise, dt, 16);
        _panel = Toward(_panel, open, dt, 16);
        return pictures || _panel != open || _rise != rise;
    }

    protected void DrawPanels(DrawingContext c, double w, double h, double s)
    {
        SheetPanel(c, w, h, s);
        ImagesPanel(c, w, h, s);
        if (_rise > 0) Keyboard(c, new Rect(0, h - Drawer(s) * _rise, w, Drawer(s)), s);
    }

    protected bool Named(string s)
    {
        if (_name == null) return false;
        _typed = true;
        if (s != "\b") { if (_name.Length < 40) _name += s; } else if (_name != "") _name = _name[..^1];
        Kick();
        return true;
    }

    // --- teclado: serve para buscar e para dar nomes ---
    // As três últimas teclas: espaço, apagar e pronto.
    public static readonly string[] Rows = ["abcdefghijklm", "nopqrstuvwxyz", "0123456789 \b\n"];
    protected bool _keys, _typed;
    protected int _kx, _ky;
    protected double _rise;
    protected string? _name;              // nome sendo digitado
    protected string _label = "";
    protected Action<string>? _save;

    // Algo aberto que o B deve fechar antes de sair da tela.
    public bool Busy => _keys || _name != null || _sheet || _images || _find != "";

    protected void Ask(string label, string text, Action<string> save)
    {
        _label = label; _name = text; _save = save;
        _typed = false;
        _keys = Shell.ByPad || Console;
        _kx = _ky = 0;
        Kick();
    }

    protected void Done(bool ok)
    {
        string? name = _name?.Trim();
        var save = _save;
        _keys = false; _name = null; _save = null;
        if (ok && !string.IsNullOrEmpty(name)) save?.Invoke(name);
        Reveal(false);
        Kick();
    }

    protected void Press(char k)
    {
        if (k == '\n') { Done(true); return; }
        // Maiúscula no começo de cada palavra, só nos nomes.
        Typed(_name != null && (_name == "" || _name[^1] == ' ') ? char.ToUpperInvariant(k).ToString() : k.ToString());
        _typed = false;
    }

    protected bool Keys(Act a)
    {
        if (!_keys && _name == null) return false;
        if (a is Act.Left or Act.Right or Act.Up or Act.Down) _typed = false;
        switch (a)
        {
            case Act.Left when _keys: _kx = (_kx + 12) % 13; break;
            case Act.Right when _keys: _kx = (_kx + 1) % 13; break;
            case Act.Up when _keys: _ky = (_ky + 2) % 3; break;
            case Act.Down when _keys: _ky = (_ky + 1) % 3; break;
            // Quem digitou no teclado de verdade e deu Enter já terminou.
            case Act.Play: if (_keys && (Shell.ByPad || !_typed)) Press(Rows[_ky][_kx]); else Done(true); break;
            case Act.Favorite: Press('\b'); break;
            case Act.Back: Done(false); break;
            case Act.Search when _keys: Press(' '); break;
            case Act.Menu: Done(true); break;
        }
        Kick();
        return true;
    }

    // Ao fechar, a gaveta desce com a altura que tinha.
    protected double _tall = 74;
    protected double Drawer(double s) { if (_keys) _tall = 226; else if (_name != null) _tall = 74; return _tall * s; }

    protected void Keyboard(DrawingContext c, Rect r, double s)
    {
        // A gaveta é um horizonte: a beirada de um disco enorme subindo de baixo.
        double far = r.Width * 5, bulge = (far - Math.Sqrt(far * far - r.Width * r.Width / 4)) * _rise;
        Edge(c, new Point(r.Center.X, r.Y - bulge + far), far, new Vector(0, 1.4 * s));
        if (!_keys && _name == null) return;
        double x = r.X + 28 * s, y = r.Y + 24 * s;
        var label = Text(_name != null ? _label : "Buscar", 16 * s, Faint);
        c.DrawText(label, new Point(x, y));
        string text = _name ?? _find;
        var t = Text(text == "" ? " " : text, 16 * s, Ink, 600);
        c.DrawText(t, new Point(x + label.Width + 14 * s, y));
        c.FillRectangle(Gold, new Rect(x + label.Width + 16 * s + (text == "" ? 0 : t.WidthIncludingTrailingWhitespace), y + 1 * s, 2 * s, 20 * s));
        if (!_keys)
        {
            var tip = Text("Enter para salvar, Esc para cancelar", 14.5 * s, Faint);
            c.DrawText(tip, new Point(r.Right - 28 * s - tip.Width, y + 1 * s));
            return;
        }
        double f = 13.5 * s, hx = r.Right - 520 * s;
        if (hx > x + label.Width + 14 * s + t.Width + 20 * s)
        {
            hx = Hint(c, hx, y - 2 * s, f, "A", "Escolher");
            hx = Hint(c, hx, y - 2 * s, f, "X", "Apagar");
            hx = Hint(c, hx, y - 2 * s, f, "Y", "Espaço");
            Hint(c, hx, y - 2 * s, f, "Menu", "Pronto");
        }
        double cell = Math.Min(64 * s, (r.Width - 56 * s) / 13), tall = 44 * s, top = r.Y + 76 * s;
        double start = r.X + (r.Width - cell * 13) / 2;
        for (int row = 0; row < 3; row++)
            for (int i = 0; i < 13; i++)
            {
                char k = Rows[row][i];
                bool on = row == _ky && i == _kx;
                var box = new Rect(start + i * cell + 3 * s, top + row * tall + 3 * s, cell - 6 * s, tall - 6 * s);
                if (on) c.DrawRectangle(Gold, null, box, 8 * s, 8 * s);
                IBrush ink = on ? OnGold : Ink;
                // Espaço, apagar e pronto são símbolos.
                var g = char.IsLetterOrDigit(k) ? Text(k.ToString(), 18 * s, ink, on ? 600 : 400) : Icon(k == ' ' ? "\uE75D" : k == '\b' ? "\uE750" : "\uE73E", 17 * s, on ? OnGold : Soft);
                c.DrawText(g, new Point(box.Center.X - g.Width / 2, box.Center.Y - g.Height / 2));
                int kx = i, ky = row;
                _links.Add((box, () => { _kx = kx; _ky = ky; Press(k); Kick(); }));
            }
    }

    // --- coleções ---
    protected bool _sheet;
    protected int _line;
    protected Collection? _deleting;

    protected void OpenSheet() { if (Current == null && (Set == null || _find != "")) return; _sheet = true; _line = 0; _deleting = null; Kick(); }

    // A lista só se refaz ao fechar: senão o jogo sumiria da aba no meio da escolha.
    public void CloseSheet() { _sheet = false; _deleting = null; if (Set != null && _find == "") Refresh(); else Kick(); }

    protected bool Sheet(Act a)
    {
        if (!_sheet) return false;
        var lines = Choices();
        if (a is Act.Up or Act.Down) { _line = (_line + (a == Act.Up ? lines.Count - 1 : 1)) % lines.Count; _deleting = null; _removing = null; }
        else if (a == Act.Play) lines[Math.Min(_line, lines.Count - 1)].Do();
        else if (a is Act.Back or Act.Menu) CloseSheet();
        Kick();
        return true;
    }

    protected void Create(string name, Game? first)
    {
        // Mesmo nome é a mesma coleção.
        var set = Sets.Find(k => k.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase));
        if (set == null) Sets.Add(set = new Collection { Name = name });
        if (first != null && !set.Games.Contains(first.Key)) set.Games.Add(first.Key);
        Store.Save();
        if (first == null) Tab(3 + Sets.IndexOf(set)); else _line = Sets.IndexOf(set);
        Kick();
    }

    protected List<(string Text, bool? On, Action Do)> Choices()
    {
        var all = new List<(string, bool?, Action)>();
        Game? g = Current;
        if (g != null) foreach (Collection k in Sets)
            all.Add((k.Name, k.Games.Contains(g.Key), () => { if (!k.Games.Remove(g.Key)) k.Games.Add(g.Key); Store.Save(); Kick(); }));
        if (g != null) all.Add(("Nova coleção", null, () => Ask("Nome da nova coleção", "", n => Create(n, g))));
        if (Set is { } here && _find == "")
        {
            all.Add(($"Renomear {here.Name}", null, () => Ask("Nome da coleção", here.Name, n => { here.Name = n; Store.Save(); Kick(); })));
            all.Add((_deleting == here ? "Confirmar exclusão" : $"Excluir {here.Name}", null, () =>
            {
                if (_deleting != here) { _deleting = here; Kick(); return; }
                // Some só a coleção. Os jogos continuam na biblioteca.
                Sets.Remove(here); Store.Save();
                _sheet = false; _deleting = null;
                Tab(0);
            }));
        }
        if (g != null) all.Add(("Personalizar imagens", null, () => OpenImages(g)));
        if (g is { Installed: true, Folders.Length: > 0 }) all.Add(("Abrir pasta do jogo", null, () => { CloseSheet(); Shell.Folder(g); }));
        if (g != null) all.Add((g.Hidden ? "Remover dos ocultos" : "Ocultar jogo", null, () => { CloseSheet(); Shell.Hide(g); }));
        if (g is { Source: Manual })
        {
            all.Add(("Renomear jogo", null, () => Ask("Nome do jogo", g.Name, n => Shell.Rename(g, n))));
            all.Add((_removing == g ? "Confirmar remoção" : "Remover da biblioteca", null, () => { if (_removing == g) { _removing = null; CloseSheet(); Shell.Remove(g); } else { _removing = g; Kick(); } }));
        }
        return all;
    }

    protected double _panel;

    // Um clique fora do que está aberto fecha.
    protected bool Beside(Point p) => _images ? p.X < Bounds.Width - Broad(Bounds.Width) - 30 * Unit : Outside(p);

    // As opções do jogo, no mesmo disco dos Ajustes. No anel, o próprio jogo.
    protected void SheetPanel(DrawingContext c, double w, double h, double s)
    {
        if (_panel <= 0) return;
        var (m, r) = Lune(c, _panel);
        double wide = 404 * s, x = m.X - 372 * s, ball = 36 * s;
        if (Current is { } g)
        {
            var at = new Point(m.X - r, m.Y);
            c.DrawEllipse(Back, null, at, ball + 5 * s, ball + 5 * s);
            Disc(c, g, at, ball, 1);
            c.DrawEllipse(null, new Pen(Gold, 1.6 * s), at, ball, ball);
        }
        if (!_sheet) return;
        var lines = Choices();
        if (lines.Count == 0) return;
        _line = Math.Min(_line, lines.Count - 1);
        x += 14 * s; wide -= 14 * s; // o jogo no anel é maior que um ícone
        const int fit = 6;
        double step = 46 * s;
        int shown = Math.Min(fit, lines.Count), from = Math.Clamp(_line - fit / 2, 0, Math.Max(0, lines.Count - fit));
        double y = m.Y - shown * step / 2 + 10 * s;
        c.DrawText(Text("Opções", 22 * s, Ink, 600), new Point(x + 14 * s, y - 66 * s));
        c.DrawText(Text(Current?.Name ?? Set?.Name ?? "", 14 * s, Soft, 400, wide - 28 * s), new Point(x + 14 * s, y - 33 * s));
        // Há mais opções acima ou abaixo.
        if (from > 0) More("\uE70E", y - 9 * s);
        if (from + shown < lines.Count) More("\uE70D", y + shown * step + 1 * s);
        void More(string glyph, double my) { var v = Icon(glyph, 9 * s, Faint); c.DrawText(v, new Point(x + wide / 2 - v.Width / 2, my - v.Height / 2)); }
        for (int i = from; i < from + shown; i++, y += step)
        {
            var (text, on, act) = lines[i];
            var box = new Rect(x, y, wide, 40 * s);
            if (i == _line) Choice(c, box, s); else if (Warm(box)) c.DrawRectangle(Lit, null, box, 10 * s, 10 * s);
            var t = Text(text, 15 * s, i == _line ? Ink : Soft, i == _line ? 600 : 400, wide - 60 * s);
            c.DrawText(t, new Point(x + 14 * s, box.Center.Y - t.Height / 2));
            // Coleção: um pequeno eclipse, cheio quando o jogo está nela.
            if (on is { } full) c.DrawEllipse(full ? Gold : null, full ? null : new Pen(Faint, 1.5 * s), new Point(box.Right - 22 * s, box.Center.Y), 6 * s, 6 * s);
            int at = i;
            _links.Add((box, () => { _line = at; act(); }));
        }
        double low = m.Y + 172 * s;
        if (Console && !_keys) Hint(c, Hint(c, x + 14 * s, low, 13.5 * s, "A", "Escolher"), low, 13.5 * s, "B", "Voltar");
        if (!Console) { var t = Text("Pronto", 15 * s, Soft); c.DrawText(t, new Point(x + 14 * s, low)); _links.Add((new Rect(x, low - 8 * s, 120 * s, 36 * s), CloseSheet)); }
    }
}
