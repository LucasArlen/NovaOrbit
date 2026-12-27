using System.Text.Json;
using SkiaSharp;

namespace NovaLauncher;

// As artes que a própria loja publica do jogo: Steam e Microsoft. Sem conta nem chave.
public static class Official
{
    const string Art = "https://shared.steamstatic.com/store_item_assets/";

    // O número da imagem no Nova sai do endereço dela. Começa em um bilhão para não se confundir com os do SteamGridDB.
    static SteamGrid.Pic One(string url, string thumb, bool cut)
    {
        uint n = 2166136261;
        foreach (char c in url.Split('?')[0]) n = (n ^ c) * 16777619;
        return new SteamGrid.Pic(1_000_000_000 + (int)(n % 1_000_000_000), url, thumb, "official", cut);
    }

    // Nada repete a original, que já é o primeiro quadradinho da grade.
    public static async Task<List<SteamGrid.Pic>> List(Game g, Kind kind, string? name)
    {
        var all = new List<SteamGrid.Pic>();
        if (g.Package != null && name == null) all.AddRange(Microsoft(await Covers.Shop(g.Package), kind, g));
        int id = name != null ? await Covers.Search(name, false) : g.Source is Steam ? int.Parse(g.Id) : g.SteamId != 0 ? g.SteamId : await Covers.Search(SteamGrid.Title(g));
        if (id != 0) all.AddRange(await FromSteam(id, kind, g, name != null));
        return all.DistinctBy(p => p.Id).ToList();
    }

    static IEnumerable<SteamGrid.Pic> Microsoft(List<JsonElement> images, Kind kind, Game g)
    {
        string[] want = kind switch
        {
            Kind.Cover => [.. g.Plain.Cover == null ? ["Poster"] : Array.Empty<string>(), "BrandedKeyArt", "BoxArt", "FeaturePromotionalSquareArt", "SuperHeroArt", "TitledHeroArt"],
            Kind.Hero => ["SuperHeroArt", "TitledHeroArt", "Screenshot"],
            _ => []
        };
        foreach (string k in want)
            foreach (JsonElement i in images.Where(i => i.GetProperty("ImagePurpose").GetString() == k))
                if (Covers.Address(i) is { } u && !(k == "SuperHeroArt" && kind == Kind.Hero && g.Plain.Hero != null))
                    yield return One($"{u}?w={(kind == Kind.Cover ? 1920 : 3840)}&q=90&format=jpg", $"{u}?w={(kind == Kind.Cover ? 700 : 600)}&q=85&format=jpg", kind == Kind.Cover);
    }

    static async Task<List<SteamGrid.Pic>> FromSteam(int id, Kind kind, Game g, bool other)
    {
        var o = new List<SteamGrid.Pic>();
        if (kind == Kind.Logo)
        {
            // Um só por jogo, e nem todos têm.
            string logo = $"{Art}steam/apps/{id}/logo.png";
            if ((other || g.Plain.Logo == null) && await Covers.Exists(logo)) o.Add(One(logo, logo, false));
            return o;
        }
        if (await Covers.Item(id) is not { } item || !item.TryGetProperty("assets", out var art) || !art.TryGetProperty("asset_url_format", out var format)) return o;
        string? At(string n) => art.TryGetProperty(n, out var f) ? Art + format.GetString()!.Replace("${FILENAME}", f.GetString()) : null;
        void Add(string? full, string? small = null) { if (full != null) o.Add(One(full, small ?? full, kind == Kind.Cover)); }
        // Só as capturas livres para todas as idades.
        var shots = item.TryGetProperty("screenshots", out var s) && s.TryGetProperty("all_ages_screenshots", out var list)
            ? list.EnumerateArray().Select(e => e.TryGetProperty("filename", out var f) ? f.GetString() : null).OfType<string>().Select(f => (Full: Art + f, Small: Art + f.Replace(".jpg", ".600x338.jpg"))).ToList() : [];
        if (kind == Kind.Cover)
        {
            if (other || g.Plain.Cover == null) Add(At("library_capsule_2x") ?? At("library_capsule"), At("library_capsule"));
            Add(At("hero_capsule_2x") ?? At("hero_capsule"), At("hero_capsule"));
            Add(At("library_hero_2x") ?? At("library_hero"), At("library_hero"));
            foreach (var (full, small) in shots.Take(6)) Add(full, small);
        }
        else
        {
            if (other || g.Plain.Hero == null) Add(At("library_hero_2x") ?? At("library_hero"), At("library_hero"));
            Add(At("raw_page_background"));
            foreach (var (full, small) in shots) Add(full, small);
        }
        return o;
    }

    // Recorta em pé, em volta de onde a imagem tem mais detalhe.
    public static byte[] Upright(byte[] data)
    {
        using var b = SKBitmap.Decode(data);
        if (b == null || b.Width / (double)b.Height < 0.72) return data;
        int h = b.Height, wide = (int)(h / 1.5);
        int at = (int)(Focus(b, wide / (double)b.Width) * b.Width - wide / 2.0);
        using var cut = new SKBitmap();
        if (!b.ExtractSubset(cut, SKRectI.Create(Math.Clamp(at, 0, b.Width - wide), 0, wide, h))) return data;
        using var o = cut.Encode(SKEncodedImageFormat.Jpeg, 92);
        return o.ToArray();
    }

    // O meio da faixa com mais detalhe, de 0 a 1. Costuma ser o personagem.
    public static double Focus(SKBitmap b, double part)
    {
        using var small = b.Resize(new SKImageInfo(96, Math.Max(2, 96 * b.Height / b.Width)), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        if (small == null) return 0.5;
        var column = new double[96];
        for (int y = 0; y < small.Height; y++) for (int x = 1; x < 96; x++) column[x] += Math.Abs(small.GetPixel(x, y).Green - small.GetPixel(x - 1, y).Green);
        int n = Math.Clamp((int)(96 * part), 1, 96);
        double top = -1, at = 0.5;
        for (int x = 0; x + n <= 96; x++)
        {
            double mid = (x + n / 2.0) / 96, e = column.Skip(x).Take(n).Sum() * (1 - 0.35 * Math.Abs(mid - 0.5));
            if (e > top) (top, at) = (e, mid);
        }
        return at;
    }
}
