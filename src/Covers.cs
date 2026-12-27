using System.Text.Json;
using SkiaSharp;

namespace NovaLauncher;

// Capas de quem não é da Steam: na loja de onde o jogo veio ou, pelo mesmo nome, na loja pública da Steam. Sem chave nem login.
// Só o nome ou o código do jogo sai do PC, e uma vez: o resultado fica guardado em dados\capas\auto.
public static class Covers
{
    static readonly HttpClient Web = new() { Timeout = TimeSpan.FromSeconds(12) };
    static string Dir => Path.Combine(Store.Folder, "capas", "auto");
    static string Base(Game g) => Path.Combine(Dir, string.Concat(g.Key.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '.')));

    // A pasta é lida uma vez só: são centenas de jogos.
    static HashSet<string> _have = [];
    static bool File_(string f) => _have.Contains(f);

    // Imagens escolhidas pela pessoa, para qualquer jogo. Valem mais que todas as outras.
    // O nome diz o jogo, o tipo e, quando veio da internet, o número dela no acervo.
    static string Mine => Path.Combine(Store.Folder, "capas", "minhas");
    static List<string>? _mine;
    static string? Own(Game g, Kind k)
    {
        var all = _mine ??= Directory.Exists(Mine) ? Directory.EnumerateFiles(Mine).ToList() : [];
        string b = Path.GetFileName(Base(g)) + k switch { Kind.Cover => "", Kind.Logo => "#logo", _ => "#fundo" };
        return all.Find(f => Path.GetFileName(f) is var n && (n.StartsWith(b + "@") || k == Kind.Hero && n.StartsWith(b + "G@")));
    }
    // Nulo se é a original; o número da imagem, ou -1 se veio de um arquivo.
    public static int? Chosen(Game g, Kind k) => Own(g, k) is not { } f ? null : f[(f.LastIndexOf('@') + 1)..].Split('.')[0] is ['s', .. var id] && int.TryParse(id, out int n) ? n : -1;

    public static void Choose(Game g, Kind k, string? image, int id = 0)
    {
        string? old = Own(g, k);
        if (image != null)
        {
            Directory.CreateDirectory(Mine);
            string kind = k switch { Kind.Cover => "", Kind.Logo => "#logo", _ => "#fundo" };
            // Os fundos em alta resolução são lidos no tamanho da tela.
            if (k == Kind.Hero) using (var c = SKCodec.Create(image)) if (c?.Info.Width > 2000) kind += "G";
            string to = Path.Combine(Mine, $"{Path.GetFileName(Base(g))}{kind}@{(id != 0 ? "s" + id : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())}{Path.GetExtension(image)}");
            File.Copy(image, to, true);
            if (old == to) old = null;
        }
        if (old != null) File.Delete(old);
        _mine = null;
    }

    // As originais mais as escolhidas. Com um tipo em "plain", esse fica com a original.
    public static void Apply(Game g, Kind? plain = null)
    {
        (g.Cover, g.Hero, g.Big, g.Logo) = g.Plain;
        g.MyLogo = false;
        if (plain != Kind.Cover && Own(g, Kind.Cover) is { } c) g.Cover = c;
        if (plain != Kind.Logo && Own(g, Kind.Logo) is { } l) { g.Logo = l; g.MyLogo = true; }
        if (plain != Kind.Hero && Own(g, Kind.Hero) is { } h) { g.Hero = h; g.Big = h.Contains("#fundoG@") ? h : null; }
    }

    public static void Local(Game g)
    {
        if (_have.Count == 0 && Directory.Exists(Dir)) _have = Directory.EnumerateFiles(Dir).ToHashSet();
        var (cover, hero, big, logo) = g.Known ? g.Plain : (g.Cover, g.Hero, g.Big, g.Logo);
        string b = Base(g);
        if (File_(b + ".arte.jpg")) big = b + ".arte.jpg";
        if (logo == null && File_(b + ".logo.png")) logo = b + ".logo.png";
        if (g.Source is not Steam)
        {
            if (cover == null && File_(b + ".disco.jpg")) cover = b + ".disco.jpg";
            if (cover == null && File_(b + ".capa.jpg")) cover = b + ".capa.jpg";
            if (hero == null && File_(b + ".fundo.jpg")) hero = b + ".fundo.jpg";
        }
        // A Steam guarda no PC as capas pela metade do tamanho. A inteira vale enquanto a dela não mudar.
        if (Half(cover) && File_(b + ".capa2x.jpg") && File.GetLastWriteTimeUtc(b + ".capa2x.jpg") > File.GetLastWriteTimeUtc(cover!)) cover = b + ".capa2x.jpg";
        g.Plain = (cover, hero, big, logo); g.Known = true;
        Apply(g);
    }

    static bool Wanted(Game g)
    {
        // As caixas de console vinham com a faixa do videogame: as antigas são buscadas de novo, uma vez.
        if (g.Source is Steam || g.Plain.Cover is { } c && !(g.Boxed && !c.EndsWith(".disco.jpg"))) return false;
        var tried = new FileInfo(Base(g) + ".nao");
        // Não achou antes: tenta de novo depois de um mês, ou se o nome mudou.
        return !tried.Exists || DateTime.UtcNow - tried.LastWriteTimeUtc > TimeSpan.FromDays(30) || File.ReadAllText(tried.FullName) != Mark(g);
    }

    // O número muda quando o Nova aprende a procurar em mais lugares.
    static string Mark(Game g) => (SteamGrid.Key == null ? "2 " : "3 ") + g.Name;

    // Devolve se alguma capa nova chegou.
    public static async Task<bool> Fetch(IEnumerable<Game> games)
    {
        bool any = false;
        foreach (Game g in games.Where(Wanted).ToList())
            try
            {
                Directory.CreateDirectory(Dir);
                string? had = g.Plain.Cover;
                bool got = await One(g);
                if (got) { _have = []; g.Plain.Cover = null; Local(g); if (g.Plain.Cover == null) { g.Plain.Cover = had; Apply(g); } any = true; }
                if (!got || Wanted(g)) File.WriteAllText(Base(g) + ".nao", Mark(g));
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or JsonException or KeyNotFoundException or InvalidOperationException or UnauthorizedAccessException or SteamGrid.Refused)
            {
                // Sem internet ou loja fora do ar: fica para a próxima abertura.
                Store.Log("capa de " + g.Name, e);
                if (e is HttpRequestException or TaskCanceledException or SteamGrid.Refused) break;
            }
        return any;
    }

    // O fundo em alta de um jogo só, quando a pessoa para nele.
    public static async Task<bool> Larger(Game g)
    {
        int id = g.Source is Steam ? int.Parse(g.Id) : g.SteamId;
        var tried = new FileInfo(Base(g) + ".arte.nao");
        if (id == 0 || g.Plain.Big != null || tried.Exists && DateTime.UtcNow - tried.LastWriteTimeUtc < TimeSpan.FromDays(30)) return false;
        try
        {
            Directory.CreateDirectory(Dir);
            if (await Assets(id) is { } art && await First(art, ["library_hero_2x"], Base(g) + ".arte.jpg")) { _have = []; return true; }
            File.WriteAllText(tried.FullName, "");
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or JsonException or KeyNotFoundException or InvalidOperationException or UnauthorizedAccessException) { Store.Log("fundo em alta de " + g.Name, e); }
        return false;
    }

    static bool Half(string? cover) => cover != null && cover.Contains(@"\librarycache\");

    // As capas da Steam no tamanho original. Uma vez só, de quarenta em quarenta, na ordem da biblioteca.
    public static async Task Sharp(IEnumerable<Game> games, Action arrived)
    {
        var all = games.Where(g => g.Source is Steam && Half(g.Plain.Cover) && Old(g)).ToList();
        if (all.Count == 0) return;
        Directory.CreateDirectory(Dir);
        try
        {
            foreach (Game[] some in all.Chunk(40))
            {
                var items = await Items(some.Select(g => int.Parse(g.Id)));
                await Parallel.ForEachAsync(some, new ParallelOptions { MaxDegreeOfParallelism = 4 }, async (g, _) =>
                {
                    bool got = items.TryGetValue(int.Parse(g.Id), out var i) && i.TryGetProperty("assets", out var art) && art.TryGetProperty("asset_url_format", out var _) && await First(art, ["library_capsule_2x"], Base(g) + ".capa2x.jpg");
                    if (!got) File.WriteAllText(Base(g) + ".capa2x.nao", "");
                });
                _have = [];
                foreach (Game g in some) Local(g);
                arrived();
            }
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or JsonException or KeyNotFoundException or InvalidOperationException or UnauthorizedAccessException) { Store.Log("capas em alta", e); }
        // Já inteira no PC, ou tentada há menos de um mês e sem mudança na da Steam.
        static bool Old(Game g)
        {
            using (var c = SKCodec.Create(g.Plain.Cover)) if (c == null || c.Info.Width >= 600) return false;
            var tried = new FileInfo(Base(g) + ".capa2x.nao");
            return !tried.Exists || DateTime.UtcNow - tried.LastWriteTimeUtc > TimeSpan.FromDays(30) || tried.LastWriteTimeUtc < File.GetLastWriteTimeUtc(g.Plain.Cover!);
        }
    }

    // A arte larga em alta e o logo, só dos jogos que aparecem na Órbita ou estão instalados.
    public static async Task Extras(IEnumerable<Game> games, Action arrived)
    {
        await Turn.WaitAsync();
        try { await Each(games.Select((g, i) => (g, Near: g.Installed || g.LastPlayed > 0 && i < 24)).Where(p => p.Near || SteamGrid.Key != null && p.g.Plain.Logo == null).ToList(), arrived); }
        finally { Turn.Release(); }
    }
    static readonly SemaphoreSlim Turn = new(1);

    static async Task Each(List<(Game, bool)> games, Action arrived)
    {
        foreach (var (g, near) in games)
            try
            {
                string b = Base(g);
                var tried = new FileInfo(b + ".extra");
                // Com a chave do SteamGridDB, quem ficou sem logo ganha outra chance.
                bool more = SteamGrid.Key != null && g.Plain.Logo == null;
                if (tried.Exists && DateTime.UtcNow - tried.LastWriteTimeUtc < TimeSpan.FromDays(30) && !(more && tried.Length == 0)) continue;
                Directory.CreateDirectory(Dir);
                int id = g.Source is Steam ? int.Parse(g.Id) : g.SteamId != 0 ? g.SteamId : await Search(g.Name);
                bool any = false, logo = false;
                if (id != 0 && near)
                {
                    if (g.Plain.Big == null && await Assets(id) is { } art) any |= await First(art, ["library_hero_2x"], b + ".arte.jpg");
                    // Logo próprio do código da loja. Nem todo jogo tem.
                    if (g.Plain.Logo == null) any |= logo = await Save($"https://shared.steamstatic.com/store_item_assets/steam/apps/{id}/logo.png", b + ".logo.png");
                }
                if (more && !logo) any |= await SteamGrid.Logo(g, b + ".logo.png");
                File.WriteAllText(b + ".extra", SteamGrid.Key == null ? "" : "s");
                if (any) { _have = []; Local(g); arrived(); }
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or JsonException or KeyNotFoundException or FormatException or InvalidOperationException or UnauthorizedAccessException or SteamGrid.Refused)
            {
                Store.Log("arte de " + g.Name, e);
                if (e is HttpRequestException or TaskCanceledException or SteamGrid.Refused) break;
            }
    }

    // Caixa do jogo pelo código impresso no disco. A terceira letra é a região.
    static async Task<bool> Ps3(Game g)
    {
        string lang = g.Serial!.Length > 2 ? g.Serial[2] switch { 'U' => "US", 'J' => "JA", _ => "EN" } : "EN";
        foreach (string size in new[] { "coverHQ", "coverM", "cover" })
            if (await Save($"https://art.gametdb.com/ps3/{size}/{lang}/{Uri.EscapeDataString(g.Serial)}.jpg", Base(g) + ".disco.jpg", Bare)) return true;
        return false;
    }

    // Tira da caixa a faixa do videogame e, no PS3, os selos do rodapé: sobra só a arte, em pé.
    static byte[] Bare(byte[] data)
    {
        using var b = SKBitmap.Decode(data);
        if (b == null) return data;
        double w = b.Width, h = b.Height;
        // PS4: faixa azul lisa no alto, que acaba de uma vez de um lado ao outro.
        bool Blue(int x, int y) { var p = b.GetPixel(x, y); return p.Red < 70 && p.Green is > 60 and < 160 && p.Blue > 130; }
        for (int y = (int)(h * 0.05) + 3; y < h * 0.15; y++)
        {
            int left = 0, n = 0;
            for (int x = 0; x < b.Width; x += 4, n++) if (Blue(x, y - 3) && !Blue(x, y + 3)) left++;
            if (left > n * 0.9) return Taller(b, (int)(y + 3 + h * 0.012)); // passa também do fio que separa a faixa
        }
        if (w / h < 0.8) return data;
        const double top = 0.09, low = 0.92; // PS3
        double tall = (low - top) * h, wide = Math.Min(w, tall / 1.5);
        using var cut = new SKBitmap();
        if (!b.ExtractSubset(cut, SKRectI.Create((int)((w - wide) / 2), (int)(top * h), (int)wide, (int)tall))) return data;
        using var o = cut.Encode(SKEncodedImageFormat.Jpeg, 92);
        return o.ToArray();
    }

    // Sem a faixa, a caixa fica baixa demais. A altura que falta vem da própria arte desfocada, e a emenda se dissolve.
    static byte[] Taller(SKBitmap b, int top)
    {
        int w = b.Width, left = b.Height - top, tall = Math.Max(left, (int)(w * 1.5)), at = (int)((tall - left) * 0.6);
        using var s = SKSurface.Create(new SKImageInfo(w, tall));
        using var image = SKImage.FromBitmap(b);
        var art = SKRect.Create(0, top, w, left);
        using (var haze = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(w * 0.07f, w * 0.07f) })
        {
            float k = tall / (float)left * 1.15f;
            s.Canvas.DrawImage(image, art, SKRect.Create(w * (1 - k) / 2, tall * -0.075f, w * k, tall * 1.15f), haze);
        }
        s.Canvas.SaveLayer();
        s.Canvas.DrawImage(image, art, SKRect.Create(0, at, w, left));
        const float edge = 0.05f;
        using (var soft = new SKPaint { BlendMode = SKBlendMode.DstIn, Shader = SKShader.CreateLinearGradient(new SKPoint(0, at), new SKPoint(0, at + left), [SKColors.Transparent, SKColors.White, SKColors.White, SKColors.Transparent], [0, edge, 1 - edge, 1], SKShaderTileMode.Clamp) })
            s.Canvas.DrawRect(0, 0, w, tall, soft);
        s.Canvas.Restore();
        using var o = s.Snapshot().Encode(SKEncodedImageFormat.Jpeg, 92);
        return o.ToArray();
    }

    // Imagens do jogo na loja da Microsoft, pelo nome do pacote instalado.
    public static async Task<List<JsonElement>> Shop(string package)
    {
        using var found = JsonDocument.Parse(await Web.GetByteArrayAsync("https://displaycatalog.mp.microsoft.com/v7.0/products/lookup?market=US&languages=en-US&alternateId=PackageFamilyName&value=" + Uri.EscapeDataString(package)));
        return found.RootElement.GetProperty("Products").EnumerateArray().Take(1).SelectMany(p => p.GetProperty("LocalizedProperties").EnumerateArray().Take(1)).SelectMany(p => p.GetProperty("Images").EnumerateArray()).Select(i => i.Clone()).ToList();
    }
    public static string? Address(JsonElement image)
    {
        string u = image.GetProperty("Uri").GetString() ?? "";
        if (u.StartsWith("//")) u = "https:" + u;
        return u.StartsWith("https://store-images.s-microsoft.com/") ? u : null;
    }

    static async Task<bool> Microsoft(Game g)
    {
        var images = await Shop(g.Package!);
        async Task<bool> Get(string kind, int width, string to) =>
            images.Where(i => i.GetProperty("ImagePurpose").GetString() == kind).Select(Address).FirstOrDefault() is { } u && await Save($"{u}?w={width}&q=90&format=jpg", Base(g) + to);
        if (!await Get("Poster", 720, ".capa.jpg")) return false;
        if (g.Plain.Hero == null) await Get("SuperHeroArt", 1920, ".fundo.jpg");
        return true;
    }

    public static async Task<bool> Exists(string url)
    {
        using var q = new HttpRequestMessage(HttpMethod.Head, url);
        using var r = await Web.SendAsync(q);
        return r.IsSuccessStatusCode;
    }

    // Grava só se for JPEG ou PNG de verdade, e inteiro. Endereço que não existe não é erro.
    static async Task<bool> Save(string url, string to, Func<byte[], byte[]>? change = null)
    {
        if (!url.StartsWith("https://")) return false;
        using var r = await Web.GetAsync(url);
        if (!r.IsSuccessStatusCode) return false;
        byte[] data = await r.Content.ReadAsByteArrayAsync();
        if (data.Length < 1000 || !(data[0] == 0xFF && data[1] == 0xD8 || data[0] == 0x89 && data[1] == 0x50)) return false;
        if (change != null) data = change(data);
        File.WriteAllBytes(to + ".novo", data);
        File.Move(to + ".novo", to, true);
        return true;
    }

    static async Task<bool> One(Game g)
    {
        if (g.CoverUrl != null && await Save(g.CoverUrl, Base(g) + ".disco.jpg", Bare))
        {
            if (g.Plain.Hero == null && g.HeroUrl != null) await Save(g.HeroUrl, Base(g) + ".fundo.jpg");
            return true;
        }
        if (g.Serial != null && await Ps3(g)) return true;
        if (g.Package != null && await Microsoft(g)) return true;
        int id = g.SteamId;
        if (id == 0) id = await Search(g.Name);
        return id != 0 && await FromSteam(g, id) || SteamGrid.Key != null && await SteamGrid.Cover(g, Base(g) + ".capa.jpg");
    }

    // Sozinho, o Nova só aceita nome igual: capa errada é pior que nenhuma. Na busca da pessoa, vale também o primeiro da lista.
    public static async Task<int> Search(string name, bool exact = true)
    {
        using var found = JsonDocument.Parse(await Web.GetByteArrayAsync("https://store.steampowered.com/api/storesearch/?l=english&cc=US&term=" + Uri.EscapeDataString(name)));
        var all = found.RootElement.GetProperty("items").EnumerateArray().Select(i => (Id: i.GetProperty("id").GetInt32(), Name: i.GetProperty("name").GetString() ?? "")).ToList();
        int at = all.FindIndex(i => Library.Plain(Library.Clean(i.Name)) == Library.Plain(name));
        return at >= 0 ? all[at].Id : !exact && all.Count > 0 ? all[0].Id : 0;
    }

    // A ficha do jogo na loja da Steam: endereços das artes e das capturas de tela.
    public static async Task<JsonElement?> Item(int id) => (await Items([id])).TryGetValue(id, out var i) ? i : null;
    static async Task<Dictionary<int, JsonElement>> Items(IEnumerable<int> ids)
    {
        string ask = $"{{\"ids\":[{string.Join(",", ids.Select(i => $"{{\"appid\":{i}}}"))}],\"context\":{{\"language\":\"english\",\"country_code\":\"US\"}},\"data_request\":{{\"include_assets\":true,\"include_screenshots\":true}}}}";
        using var item = JsonDocument.Parse(await Web.GetByteArrayAsync("https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json=" + Uri.EscapeDataString(ask)));
        var o = new Dictionary<int, JsonElement>();
        if (item.RootElement.GetProperty("response").TryGetProperty("store_items", out var all))
            foreach (JsonElement e in all.EnumerateArray()) if (e.TryGetProperty("appid", out var id)) o[id.GetInt32()] = e.Clone();
        return o;
    }
    static async Task<JsonElement?> Assets(int id) => await Item(id) is { } i && i.TryGetProperty("assets", out var art) && art.TryGetProperty("asset_url_format", out _) ? art : null;

    static async Task<bool> First(JsonElement art, string[] names, string to)
    {
        foreach (string n in names)
            if (art.TryGetProperty(n, out var file) && await Save("https://shared.steamstatic.com/store_item_assets/" + art.GetProperty("asset_url_format").GetString()!.Replace("${FILENAME}", file.GetString()), to)) return true;
        return false;
    }

    static async Task<bool> FromSteam(Game g, int id)
    {
        if (await Assets(id) is not { } art || !await First(art, ["library_capsule_2x", "library_capsule"], Base(g) + ".capa.jpg")) return false;
        await First(art, ["library_hero"], Base(g) + ".fundo.jpg");
        return true;
    }
}
