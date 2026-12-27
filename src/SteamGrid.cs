using System.Net;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NovaLauncher;

public enum Kind { Cover, Logo, Hero }

// SteamGridDB: acervo da comunidade com capas, logos e fundos. Precisa de uma chave gratuita, de cada pessoa.
public static partial class SteamGrid
{
    public record Pic(int Id, string Url, string Thumb, string Style, bool Cut = false) // Cut = recortar em pé, para virar capa
    {
        public static string End(string url) => Path.GetExtension(new Uri(url).AbsolutePath).ToLowerInvariant() is var e and (".png" or ".webp" or ".jpeg") ? e : ".jpg";
    }
    // O serviço respondeu que não. A mensagem é para a tela.
    public class Refused(string message, bool key = false) : Exception(message) { public readonly bool Key = key; }

    // Só para testes: um servidor local no lugar do verdadeiro.
    static readonly string? Test = Environment.GetEnvironmentVariable("NOVA_GRADE");
    static readonly string Root = Test ?? "https://www.steamgriddb.com/api/v2";
    static readonly HttpClient Web = new() { Timeout = TimeSpan.FromSeconds(20) };

    static string? _key; static bool _read;
    public static string? Key { get { if (!_read) { _key = Store.All.Grid is { } k ? Guard(k, false) : null; _read = true; } return _key; } }

    // Fica cifrada pelo Windows, e só este usuário neste PC consegue abrir.
    public static void Keep(string? key)
    {
        Store.All.Grid = key == null ? null : Guard(key, true);
        (_key, _read) = (key, true);
        Store.Save();
    }

    static async Task<JsonElement> Ask(string path, string? key = null)
    {
        using var q = new HttpRequestMessage(HttpMethod.Get, Root + path);
        q.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key ?? Key);
        using var r = await Web.SendAsync(q);
        if (r.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) throw new Refused("O SteamGridDB não aceitou a chave", true);
        if (r.StatusCode == HttpStatusCode.TooManyRequests) throw new Refused("Muitas buscas seguidas. Tente daqui a pouco");
        if (r.StatusCode == HttpStatusCode.NotFound) return default;
        r.EnsureSuccessStatusCode();
        using var d = JsonDocument.Parse(await r.Content.ReadAsByteArrayAsync());
        return d.RootElement.TryGetProperty("data", out var data) ? data.Clone() : default;
    }

    // Texto copiado que pode ser uma chave. Só pergunta ao site se tiver esse formato, para não mandar outra coisa copiada.
    public static async Task<bool> Try(string? text)
    {
        string key = (text ?? "").Trim();
        if (!Shape().IsMatch(key)) return false;
        await Ask("/search/autocomplete/portal", key);
        Keep(key);
        return true;
    }
    [GeneratedRegex("^[0-9a-f]{32}$")] private static partial Regex Shape();
    [GeneratedRegex(@"\s+(for Windows|Launcher)$", RegexOptions.IgnoreCase)] private static partial Regex Extra();
    public static string Title(Game g) => Extra().Replace(g.Name, "");

    // Onde o jogo está no acervo. Sozinho, o Nova só aceita nome igual; na busca da pessoa, vale o mais parecido.
    public static async Task<string?> Find(Game g, string? name = null, bool exact = true)
    {
        int steam = g.Source is Steam ? int.Parse(g.Id) : g.SteamId;
        if (name == null && steam != 0) return "steam/" + steam;
        name ??= Title(g);
        JsonElement all = await Ask("/search/autocomplete/" + Uri.EscapeDataString(name));
        if (all.ValueKind != JsonValueKind.Array) return null;
        var found = all.EnumerateArray().Select(e => (Id: e.GetProperty("id").GetInt32(), Name: e.GetProperty("name").GetString() ?? "")).ToList();
        int at = found.FindIndex(f => Library.Plain(Library.Clean(f.Name)) == Library.Plain(name));
        return at >= 0 ? "game/" + found[at].Id : !exact && found.Count > 0 ? "game/" + found[0].Id : null;
    }

    public static async Task<List<Pic>> List(Kind kind, string where)
    {
        string path = kind switch
        {
            Kind.Cover => $"/grids/{where}?dimensions=600x900,660x930,342x482",
            Kind.Logo => $"/logos/{where}?mimes=image/png",
            _ => $"/heroes/{where}?dimensions=1920x620,3840x1240,1600x650"
        };
        JsonElement all = await Ask(path + "&types=static&nsfw=false&humor=false&epilepsy=false");
        var o = new List<Pic>();
        if (all.ValueKind != JsonValueKind.Array) return o;
        foreach (JsonElement e in all.EnumerateArray())
            if (e.TryGetProperty("url", out var u) && e.TryGetProperty("thumb", out var t) && Ours(u.GetString()) && Ours(t.GetString()))
                o.Add(new Pic(e.GetProperty("id").GetInt32(), u.GetString()!, t.GetString()!, e.TryGetProperty("style", out var s) ? s.GetString() ?? "" : ""));
        return o;
    }

    static bool Ours(string? url) => url != null && (Test != null && url.StartsWith(Test) || Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == "https" && (u.Host == "steamgriddb.com" || u.Host.EndsWith(".steamgriddb.com")));

    // Baixa sem a chave: as imagens são públicas. Só guarda se for imagem de verdade.
    public static async Task<bool> Save(string url, string to, bool cut = false)
    {
        using var r = await Web.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        if (!r.IsSuccessStatusCode || r.Content.Headers.ContentLength > 60_000_000) return false;
        byte[] d = await r.Content.ReadAsByteArrayAsync();
        if (!Picture(d)) return false;
        if (cut) d = Official.Upright(d);
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        File.WriteAllBytes(to + ".novo", d);
        File.Move(to + ".novo", to, true);
        return true;
    }
    public static bool Picture(byte[] d) => d.Length > 200 && (d[0] == 0xFF && d[1] == 0xD8 || d[0] == 0x89 && d[1] == 0x50 || d[0] == 'R' && d[1] == 'I' && d[8] == 'W' && d[9] == 'E');

    // O logo que falta, para a busca automática. Os pretos não aparecem no fundo escuro do Nova.
    public static async Task<bool> Logo(Game g, string to)
    {
        if (await Find(g) is not { } where) return false;
        return (await List(Kind.Logo, where)).FirstOrDefault(p => p.Style != "black") is { } best && await Save(best.Url, to);
    }
    public static async Task<bool> Cover(Game g, string to)
    {
        if (await Find(g) is not { } where) return false;
        return (await List(Kind.Cover, where)).FirstOrDefault(p => p.Style != "no_logo") is { } best && await Save(best.Url, to);
    }

    static unsafe string? Guard(string text, bool on)
    {
        try
        {
            byte[] from = on ? Encoding.UTF8.GetBytes(text) : Convert.FromBase64String(text);
            fixed (byte* p = from)
            {
                var i = new Blob { Size = from.Length, Data = (IntPtr)p };
                if (!(on ? CryptProtectData(ref i, 0, 0, 0, 0, 1, out Blob o) : CryptUnprotectData(ref i, 0, 0, 0, 0, 1, out o))) return null;
                var d = new Span<byte>((void*)o.Data, o.Size).ToArray();
                LocalFree(o.Data);
                return on ? Convert.ToBase64String(d) : Encoding.UTF8.GetString(d);
            }
        }
        catch (FormatException) { return null; }
    }
    struct Blob { public int Size; public IntPtr Data; }
    [DllImport("crypt32.dll")] static extern bool CryptProtectData(ref Blob i, IntPtr name, IntPtr salt, IntPtr r, IntPtr prompt, int flags, out Blob o);
    [DllImport("crypt32.dll")] static extern bool CryptUnprotectData(ref Blob i, IntPtr name, IntPtr salt, IntPtr r, IntPtr prompt, int flags, out Blob o);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
}
