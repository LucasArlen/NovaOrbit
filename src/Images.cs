using Avalonia;
using Avalonia.Media;
using Avalonia.Threading;

namespace NovaLauncher;

// Personalizar imagens: uma grade com as opções de capa, logo e fundo. A tela atrás mostra a escolhida ao vivo.
public abstract partial class Panels
{
    class Tile { public string Title = "", Glyph = ""; public SteamGrid.Pic? Pic; public Action? Do; public string? Thumb, Full; public bool Asked, Tried, Large; public Task<bool>? Coming; }

    static readonly string[] Kinds = ["Capa", "Logo", "Fundo"];
    static string Small => Path.Combine(Store.Folder, "capas", "miniaturas");
    static readonly SemaphoreSlim Down = new(4);
    protected bool _images;
    Kind _kind;
    int _pic, _find_, _across = 1;
    List<Tile> _tiles = [];
    string _note = "";
    string? _where, _query, _imaged;
    protected double _pane, _at, _atTo, _rested;
    Tile? _shown;
    bool _sharp; // a prévia já é a imagem inteira

    public string Pictured => $"aberta={_images} tipo={_kind} item={_pic}/{_tiles.Count} nota='{_note}'"; // para a prova

    protected double Broad(double w) => Math.Min(640 * Unit, w * 0.68);

    protected void OpenImages(Game g)
    {
        CloseSheet();
        _images = true; _kind = Kind.Cover; _where = null; _query = null; _imaged = g.Key;
        Clear();
        Search();
    }

    public void CloseImages()
    {
        if (!_images) return;
        _images = false; _find_++; _shown = null; _tiles = [];
        if (Current is { } g) Covers.Apply(g);
        Reveal(false);
        Clear();
        Kick();
    }

    // As miniaturas só existem enquanto a grade está aberta.
    static void Clear() { try { if (Directory.Exists(Small)) Directory.Delete(Small, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }

    // Chegou imagem nova da internet: a prévia volta para cima dela.
    public void Reshow() { _shown = null; _sharp = false; }

    async void Search()
    {
        if (Current is not { } g) return;
        int me = ++_find_;
        _pic = 0; _at = _atTo = 0; _shown = null; _note = "";
        Covers.Apply(g);
        // Logo e fundo aparecem no topo da Biblioteca; a capa, no lugar dela.
        if (_kind == Kind.Cover) Reveal(false); else Reveal(true);
        _tiles = [new Tile { Title = "Original", Glyph = "\uE777", Do = () => Use(null) }, new Tile { Title = "Arquivo do PC", Glyph = "\uE8E5", Do = () => Shell.PickImage(g, _kind) }];
        _note = "Buscando";
        Kick();
        // Primeiro as oficiais da loja; depois, para quem conectou, as da comunidade. Uma fonte fora do ar não atrapalha a outra.
        string? wrong = null;
        try
        {
            var shop = await Official.List(g, _kind, _query);
            if (me != _find_) return;
            _tiles.AddRange(shop.Select(p => new Tile { Pic = p }));
            Kick();
        }
        catch (Exception e) when (Net(e)) { Store.Log("artes da loja", e); wrong = "Não foi possível falar com a loja"; }
        if (me != _find_) return;
        if (SteamGrid.Key != null)
            try
            {
                _where ??= await SteamGrid.Find(g, _query, false);
                if (me != _find_) return;
                var more = _where == null ? [] : await SteamGrid.List(_kind, _where);
                if (me != _find_) return;
                _tiles.AddRange(more.Select(p => new Tile { Pic = p }));
            }
            catch (SteamGrid.Refused e) { if (me != _find_) return; wrong = e.Message; if (e.Key) Keyless(); }
            catch (Exception e) when (Net(e)) { if (me != _find_) return; Store.Log("SteamGridDB", e); wrong = "Não foi possível falar com o SteamGridDB"; }
        else _tiles.Add(new Tile { Title = "Mais opções com o SteamGridDB", Glyph = "\uE710", Do = Invite });
        bool none = !_tiles.Exists(t => t.Pic != null);
        _note = wrong ?? (!none ? "" : _kind == Kind.Logo && SteamGrid.Key == null ? "A loja não tem outro logo para este jogo" : "Nada encontrado para " + (_query ?? SteamGrid.Title(g)) + ". Tente com outro nome");
        Kick();
    }
    static bool Net(Exception e) => e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException or FormatException;

    // Só quem quiser mais variedade: os passos aparecem no lugar do convite.
    void Invite()
    {
        _tiles.RemoveAll(t => t.Do == Invite);
        _pic = _tiles.Count;
        Keyless();
        _note = "O SteamGridDB tem capas, logos e fundos feitos pela comunidade. Crie uma conta gratuita, copie a sua chave e volte aqui";
        Kick();
    }

    void Keyless()
    {
        _tiles.Add(new Tile { Title = "Pegar a chave no site", Glyph = "\uE774", Do = () => Shell.Browse("https://www.steamgriddb.com/profile/preferences") });
        _tiles.Add(new Tile { Title = "Usar a chave copiada", Glyph = "\uE77F", Do = Paste });
    }

    async void Paste()
    {
        _note = "Conferindo a chave"; Kick();
        try
        {
            if (await SteamGrid.Try(await Shell.Copied())) { Search(); Shell.Fill(); return; }
            _note = "O que está copiado não parece uma chave. Copie no site e tente de novo";
        }
        catch (SteamGrid.Refused e) { _note = e.Message; }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException) { _note = "Não foi possível falar com o SteamGridDB"; }
        Kick();
    }

    // Busca a miniatura só das que estão à vista.
    async void Need(Tile t)
    {
        if (t.Asked || t.Pic is not { } p) return;
        t.Asked = true;
        int me = _find_;
        string to = Path.Combine(Small, p.Id + SteamGrid.Pic.End(p.Thumb));
        await Down.WaitAsync();
        try { if (me == _find_ && await Task.Run(() => SteamGrid.Save(p.Thumb, to, p.Cut)) && me == _find_) t.Thumb = to; }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException) { }
        finally { Down.Release(); }
        Kick();
    }

    // O arquivo inteiro: a prévia fica nítida, e escolher é na hora se ele já veio.
    async Task<bool> Whole(Tile t)
    {
        if (t.Full != null) return true;
        var p = t.Pic!;
        string to = Path.Combine(Small, "inteira" + p.Id + SteamGrid.Pic.End(p.Url));
        t.Coming ??= Task.Run(() => SteamGrid.Save(p.Url, to, p.Cut));
        bool ok = false;
        try { ok = await t.Coming; } finally { if (!ok) t.Coming = null; }
        if (ok) { using (var c = SkiaSharp.SKCodec.Create(to)) t.Large = c?.Info.Width > 2000; t.Full = to; }
        return ok;
    }
    async void Sharpen(Tile t)
    {
        int me = _find_;
        try { await Whole(t); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException) { }
        if (me == _find_) Kick();
    }

    async void Use(Tile? t)
    {
        var p = t?.Pic;
        if (Current is not { } g) return;
        Kind kind = _kind;
        int me = _find_;
        try
        {
            if (p == null) Covers.Choose(g, kind, null);
            else
            {
                _note = "Baixando"; Kick();
                if (!await Whole(t!)) { _note = "Esta imagem não abriu. Escolha outra"; Kick(); return; }
                if (me != _find_) return;
                Covers.Choose(g, kind, t!.Full, p.Id);
            }
            _note = "";
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException) { Store.Log("imagem", e); _note = "Não foi possível guardar a imagem"; }
        Covers.Apply(g);
        _shown = null; _sharp = false;
        Kick();
    }

    void Turn(int by) { _kind = (Kind)(((int)_kind + by + 3) % 3); Search(); }

    protected bool Pictures(Act a)
    {
        if (!_images) return false;
        int last = _tiles.Count - 1, page = _across * 2;
        switch (a)
        {
            case Act.Left: Go(_pic - 1); break;
            case Act.Right: Go(_pic + 1); break;
            case Act.Up: if (_pic >= _across) Go(_pic - _across); break;
            case Act.Down: if (_pic / _across < last / _across) Go(_pic + _across); break;
            case Act.PageUp: Go(_pic - page); break;
            case Act.PageDown: Go(_pic + page); break;
            case Act.Play: Choose(); break;
            case Act.Previous: Turn(-1); break;
            case Act.Next: Turn(1); break;
            case Act.Favorite: Rename_(); break;
            case Act.Back or Act.Menu: CloseImages(); break;
        }
        Kick();
        return true;
        void Go(int i) { _pic = Math.Clamp(i, 0, last); _rested = 0; }
    }
    void Choose() { if (_tiles.ElementAtOrDefault(_pic) is not { } t) return; if (t.Pic != null) Use(t); else t.Do?.Invoke(); }
    void Rename_() { if (Current is { } g) Ask("Procurar por", _query ?? SteamGrid.Title(g), n => { _query = n; _where = null; Search(); }); }

    static int Wide(Kind k) => k switch { Kind.Cover => 300, Kind.Logo => LogoWide, _ => 1920 };

    // Mostra a escolhida na tela atrás, só depois de carregada, para não piscar.
    protected bool Preview(double dt)
    {
        double open = _images ? 1 : 0;
        _pane = Toward(_pane, open, dt, 16);
        _at = Math.Abs(_atTo - _at) < 0.3 ? _atTo : Toward(_at, _atTo, dt, 16);
        bool more = _pane != open || _at != _atTo;
        if (!_images || Current is not { } g) return more;
        if (g.Key != _imaged) { CloseImages(); return true; }
        if (_tiles.ElementAtOrDefault(_pic) is not { } t || t == _shown && (t.Pic == null || _sharp)) return more;
        if (t.Pic != null)
        {
            _rested += dt;
            if (_rested < 0.12) return true;
            if (t.Thumb == null) return more;
            // Primeiro a miniatura, que já está aqui; parou nela, vem a inteira.
            if (t == _shown && t.Full == null)
            {
                if (Taste.Sharp == 0) return more;
                if (_rested < 0.4) return true;
                if (!t.Tried) { t.Tried = true; Sharpen(t); }
                return more;
            }
            var (img, _) = Art.Get(t.Full ?? t.Thumb, t.Full != null && _kind == Kind.Hero && t.Large ? Broadest : t.Full != null && _kind == Kind.Cover ? 600 : Wide(_kind));
            if (img == null) return more;
        }
        _sharp = t.Full != null;
        _shown = t;
        Covers.Apply(g);
        if (t.Title == "Original") Covers.Apply(g, _kind);
        if ((t.Full ?? t.Thumb) is { } f) { if (_kind == Kind.Cover) g.Cover = f; else if (_kind == Kind.Logo) { g.Logo = f; g.MyLogo = true; } else { g.Hero = f; g.Big = _sharp && t.Large ? f : null; } }
        return true;
    }

    protected void ImagesPanel(DrawingContext c, double w, double h, double s)
    {
        if (_pane <= 0) return;
        // A grade não cabe num disco: a beirada é o arco de um bem maior.
        double far = h * 2, bulge = h * 0.0635 - 17 * s;
        double wide = Broad(w), left = w - wide * _pane, pad = 30 * s, x = left + pad, width = wide - pad * 2, y = 36 * s;
        Edge(c, new Point(left - bulge * _pane + far, h / 2), far, new Vector(1.4 * s, 0));
        if (!_images) return;
        c.DrawText(Text("Personalizar imagens", 24 * s, Ink, 600), new Point(x, y));
        c.DrawText(Text(Current?.Name ?? "", 14.5 * s, Soft, 400, width), new Point(x, y + 38 * s));
        y += 78 * s;
        double tx = x;
        for (int i = 0; i < 3; i++)
        {
            bool on = i == (int)_kind;
            var t = Text(Kinds[i], 17 * s, on ? Ink : Soft, on ? 600 : 400);
            c.DrawText(t, new Point(tx, y));
            if (on) c.DrawRectangle(Gold, null, new Rect(tx, y + 27 * s, t.Width, 3 * s), 1.5 * s, 1.5 * s);
            int k = i;
            _links.Add((new Rect(tx - 8 * s, y - 8 * s, t.Width + 16 * s, 42 * s), () => { _kind = (Kind)k; Search(); }));
            tx += t.Width + 30 * s;
        }
        y += 48 * s;
        if (_note != "")
        {
            var n = Block(_note, 14.5 * s, width, 3, false);
            c.DrawText(n, new Point(x, y));
            y += n.Height + 14 * s;
        }
        double gap = 12 * s;
        _across = _kind == Kind.Cover ? 4 : 2;
        double cw = (width - gap * (_across - 1)) / _across, ch = cw * _kind switch { Kind.Cover => 1.5, Kind.Logo => 0.46, _ => 0.36 }, row = ch + gap;
        var list = new Rect(left, y, wide, h - y - 64 * s);
        int rows = (_tiles.Count + _across - 1) / _across;
        double max = Math.Max(0, rows * row + 8 * s - list.Height), want = Math.Clamp((_pic / _across + 0.5) * row - list.Height / 2, 0, max);
        if (want != _atTo) { _atTo = want; Kick(); }
        int? mine = Current is { } g ? Covers.Chosen(g, _kind) : null;
        using (c.PushClip(list))
            for (int i = 0; i < _tiles.Count; i++)
            {
                var r = new Rect(x + i % _across * (cw + gap), y + 4 * s + i / _across * row - _at, cw, ch);
                if (r.Bottom < list.Y || r.Y > list.Bottom) continue;
                Tile t = _tiles[i];
                Need(t);
                c.DrawRectangle(_kind == Kind.Logo ? Line : Slot, null, r, 8 * s, 8 * s);
                if (t.Pic == null)
                {
                    var icon = Icon(t.Glyph, 20 * s, i == _pic ? Ink : Soft); var name = Block(t.Title, 13.5 * s, cw - 12 * s, 2, true);
                    double all = icon.Height + 8 * s + name.Height, top = r.Center.Y - all / 2;
                    c.DrawText(icon, new Point(r.Center.X - icon.Width / 2, top));
                    c.DrawText(name, new Point(r.X + 6 * s, top + icon.Height + 8 * s));
                }
                else if (t.Thumb != null)
                {
                    var (img, a) = Art.Get(t.Thumb, _kind == Kind.Cover ? 300 : 480);
                    if (img != null) using (c.PushOpacity(a))
                        if (_kind != Kind.Logo) c.DrawRectangle(Art.Brush(img), null, r, 8 * s, 8 * s);
                        else
                        {
                            double k = Math.Min((cw - 24 * s) / img.Size.Width, (ch - 20 * s) / img.Size.Height), iw = img.Size.Width * k, ih = img.Size.Height * k;
                            c.DrawImage(img, new Rect(r.Center.X - iw / 2, r.Center.Y - ih / 2, iw, ih));
                        }
                }
                if (mine == null ? i == 0 : t.Pic?.Id == mine)
                {
                    c.DrawEllipse(Gold, null, new Point(r.Right - 14 * s, r.Y + 14 * s), 10 * s, 10 * s);
                    var v = Icon("\uE73E", 11 * s, OnGold); c.DrawText(v, new Point(r.Right - 14 * s - v.Width / 2, r.Y + 14 * s - v.Height / 2));
                }
                if (i == _pic) c.DrawRectangle(null, new Pen(Gold, 2.5 * s), r.Inflate(2 * s), 9 * s, 9 * s);
                int at = i;
                _links.Add((r.Intersect(list), () => { if (_pic == at) Choose(); else { _pic = at; _rested = 0; } Kick(); }));
            }
        double fy = h - 50 * s, f = 13.5 * s;
        if (Console && !_keys)
        {
            double hx = Hint(c, x, fy, f, "A", "Usar");
            hx = Hint(c, hx, fy, f, "X", "Outro nome");
            Hint(c, Hint(c, hx, fy, f, "LB  RB", "Trocar"), fy, f, "B", "Pronto");
        }
        else if (!Console)
        {
            var t = Text("Pronto", 15 * s, Soft); c.DrawText(t, new Point(x, fy)); _links.Add((new Rect(x - 8 * s, fy - 8 * s, t.Width + 16 * s, 36 * s), CloseImages));
            { double ox = x + t.Width + 28 * s; var o = Text("Procurar outro nome", 15 * s, Soft); c.DrawText(o, new Point(ox, fy)); _links.Add((new Rect(ox - 8 * s, fy - 8 * s, o.Width + 16 * s, 36 * s), Rename_)); }
        }
        { var by = Text(SteamGrid.Key != null ? "Lojas e SteamGridDB" : "Artes oficiais das lojas", 12.5 * s, Faint); c.DrawText(by, new Point(left + wide - pad - by.Width, 46 * s)); }
    }
}
