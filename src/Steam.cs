using System.Diagnostics;
using System.Text;
using Microsoft.Win32;

namespace NovaLauncher;

// Lê a biblioteca direto dos arquivos da Steam. Só leitura: nada é gravado e a Steam nem precisa estar aberta.
public class Steam : ISource
{
    const string Hive = @"HKEY_CURRENT_USER\Software\Valve\Steam";
    public string Key => "steam";
    public string Name => "Steam";

    public void Start(string id)
    {
        // Com a Steam fechada, abre em silêncio já pedindo o jogo. Login, conquistas e nuvem continuam com ela.
        string? exe = Registry.GetValue(Hive, "SteamExe", null) as string;
        if (Process.GetProcessesByName("steam").Length == 0 && exe != null)
            Process.Start(new ProcessStartInfo(exe, ["-silent", "-applaunch", id]) { UseShellExecute = false })?.Dispose();
        else Open("steam://rungameid/" + id);
    }
    public void Install(string id) => Open("steam://install/" + id);
    public bool Running(string id) => Registry.GetValue(Hive, "RunningAppID", 0) is int n && (uint)n != 0 && ((uint)n).ToString() == id;
    static void Open(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();

    // Sem ler a biblioteca toda: quem pergunta é o acompanhante, que precisa ficar leve.
    public string[] FoldersOf(string id)
    {
        if (Registry.GetValue(Hive, "SteamPath", null) is not string root || !Directory.Exists(root)) return [];
        foreach (Node lib in Vdf.Read(Path.Combine(root, "steamapps", "libraryfolders.vdf"))["libraryfolders"].Items.Values)
        {
            string apps = Path.Combine(lib["path"].Text, "steamapps"), f = Path.Combine(apps, $"appmanifest_{id}.acf");
            if (File.Exists(f) && Vdf.Read(f)["AppState"]["installdir"].Text is { Length: > 0 } dir) return [Path.GetFullPath(Path.Combine(apps, "common", dir)) + "\\"];
        }
        return [];
    }

    public IEnumerable<Game> Load()
    {
        if (!OperatingSystem.IsWindows()) return [];
        string? root = Registry.GetValue(Hive, "SteamPath", null) as string;
        if (root == null || !Directory.Exists(root)) return [];
        var info = AppInfo(Path.Combine(root, "appcache"));
        var games = new Dictionary<uint, Game>();

        Game? Add(uint id)
        {
            if (games.TryGetValue(id, out var g)) return g;
            if (!info.TryGetValue(id, out var i) || !i.Type.Equals("game", StringComparison.OrdinalIgnoreCase)) return null;
            return games[id] = new Game { Source = this, Id = id.ToString(), Name = Library.Clean(i.Name) };
        }

        foreach (Node lib in Vdf.Read(Path.Combine(root, "steamapps", "libraryfolders.vdf"))["libraryfolders"].Items.Values)
        {
            string apps = Path.Combine(lib["path"].Text, "steamapps");
            if (!Directory.Exists(apps)) continue;
            foreach (string f in Directory.GetFiles(apps, "appmanifest_*.acf"))
            {
                Node s = Vdf.Read(f)["AppState"];
                if (!uint.TryParse(s["appid"].Text, out uint id) || Add(id) is not { } g) continue;
                g.Installed = (s["StateFlags"].Number & 4) != 0;
                g.LastPlayed = s["LastPlayed"].Number;
                if (s["installdir"].Text is { Length: > 0 } dir) g.Folders = [Path.GetFullPath(Path.Combine(apps, "common", dir)) + "\\"];
                g.Changed = new DateTimeOffset(File.GetCreationTimeUtc(f)).ToUnixTimeSeconds();
            }
        }
        string users = Path.Combine(root, "userdata");
        if (Directory.Exists(users))
            foreach (string u in Directory.GetDirectories(users))
            {
                string file = Path.Combine(u, "config", "localconfig.vdf");
                if (!File.Exists(file)) continue;
                // Um perfil ilegível não esconde os jogos instalados.
                Node all;
                try { all = Vdf.Read(file); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Store.Log("perfil da Steam", e); continue; }
                foreach (var (key, app) in all["UserLocalConfigStore"]["Software"]["Valve"]["Steam"]["apps"].Items)
                {
                    if (app["LastPlayed"].Number == 0 && app["Playtime"].Number == 0) continue;
                    if (!uint.TryParse(key, out uint id) || Add(id) is not { } g) continue;
                    g.LastPlayed = Math.Max(g.LastPlayed, app["LastPlayed"].Number);
                    g.Minutes = Math.Max(g.Minutes, (int)app["Playtime"].Number);
                }
            }
        string cache = Path.Combine(root, "appcache", "librarycache");
        foreach (Game g in games.Values)
        {
            string dir = Path.Combine(cache, g.Id);
            if (!Directory.Exists(dir)) continue;
            foreach (string f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                switch (Path.GetFileName(f))
                {
                    case "library_600x900.jpg": case "library_capsule.jpg": g.Cover ??= f; break;
                    case "library_hero.jpg": g.Hero ??= f; break;
                    case "logo.png": g.Logo ??= f; break;
                }
        }
        return games.Values.Where(g => g.Cover != null || g.Installed);
    }

    // Nome e tipo de cada app, do cache binário da Steam. A versão 41 guarda os nomes das chaves numa tabela no fim.
    static Dictionary<uint, (string Name, string Type)> AppInfo(string appcache)
    {
        var all = new Dictionary<uint, (string, string)>();
        string parts = Path.Combine(appcache, "appinfo"), file = Path.Combine(appcache, "appinfo.vdf");
        if (Directory.Exists(parts))
        {
            // Um pedaço que a Steam esteja regravando fica de fora em vez de derrubar a lista.
            foreach (string f in Directory.GetFiles(parts, "appinfo_*.vdf"))
                try { Part(File.ReadAllBytes(f), all); }
                catch (Exception e) when (e is IOException or ArgumentException or IndexOutOfRangeException) { }
            if (all.Count > 0) return all;
        }
        if (!File.Exists(file)) return all;
        byte[] d = File.ReadAllBytes(file);
        uint magic = BitConverter.ToUInt32(d, 0);
        if (magic is not (0x07564428 or 0x07564429)) return all;
        string[]? table = null;
        int p = 8;
        if (magic == 0x07564429)
        {
            int at = (int)BitConverter.ToInt64(d, 8);
            table = new string[BitConverter.ToInt32(d, at)];
            at += 4;
            for (int i = 0; i < table.Length; i++) table[i] = Str(d, ref at);
            p = 16;
        }
        while (true)
        {
            uint id = BitConverter.ToUInt32(d, p);
            if (id == 0) break;
            int next = p + 8 + BitConverter.ToInt32(d, p + 4), at = p + 68;
            string name = "", type = "";
            Walk(d, ref at, table, 0, false, ref name, ref type);
            all[id] = (name, type);
            p = next;
        }
        return all;
    }

    // Formato de dezembro de 2026, em 256 pedaços: cabeçalho de 44 bytes, índice (80 bytes por app), nomes das chaves e dados.
    static void Part(byte[] d, Dictionary<uint, (string, string)> all)
    {
        if (BitConverter.ToUInt32(d, 0) != 0x0756442A) return;
        int count = BitConverter.ToInt32(d, 16), at = 44 + BitConverter.ToInt32(d, 20);
        var table = new string[BitConverter.ToInt32(d, 24)];
        int data = at + BitConverter.ToInt32(d, 28);
        for (int i = 0; i < table.Length; i++) table[i] = Str(d, ref at);
        for (int i = 0; i < count; i++)
        {
            int p = data + BitConverter.ToInt32(d, 44 + i * 80 + 4) + 20; // 20 bytes de verificação antes dos dados
            string name = "", type = "";
            Walk(d, ref p, table, 0, false, ref name, ref type);
            all[BitConverter.ToUInt32(d, 44 + i * 80)] = (name, type);
        }
    }

    static void Walk(byte[] d, ref int p, string[]? table, int depth, bool common, ref string name, ref string type)
    {
        while (true)
        {
            byte kind = d[p++];
            if (kind == 8) return;
            string key;
            if (table != null) { key = table[BitConverter.ToInt32(d, p)]; p += 4; } else key = Str(d, ref p);
            switch (kind)
            {
                case 0: Walk(d, ref p, table, depth + 1, depth == 1 && key == "common", ref name, ref type); break;
                case 1:
                    string v = Str(d, ref p);
                    if (common && key == "name") name = v; else if (common && key == "type") type = v;
                    break;
                case 2: case 3: case 4: case 6: p += 4; break;
                case 7: case 10: p += 8; break;
                default: throw new InvalidDataException("appinfo: tipo " + kind);
            }
        }
    }

    static string Str(byte[] d, ref int p)
    {
        int end = Array.IndexOf(d, (byte)0, p);
        string s = Encoding.UTF8.GetString(d, p, end - p);
        p = end + 1;
        return s;
    }
}

public class Node
{
    static readonly Node Empty = new();
    public string Text = "";
    public readonly Dictionary<string, Node> Items = new(StringComparer.OrdinalIgnoreCase);
    public Node this[string key] => Items.GetValueOrDefault(key, Empty);
    public long Number => long.TryParse(Text, out long n) ? n : 0;
}

public static class Vdf
{
    public static Node Read(string file)
    {
        string s = Store.Shared(file); // a Steam pode estar gravando nele
        int p = 0;
        var root = new Node();
        Fill(s, ref p, root);
        return root;
    }

    static void Fill(string s, ref int p, Node into)
    {
        while (Token(s, ref p) is { } key && key != "}")
        {
            var n = new Node();
            string? v = Token(s, ref p);
            if (v == "{") Fill(s, ref p, n); else n.Text = v?[1..] ?? "";
            into.Items[key[1..]] = n;
        }
    }

    // Textos voltam com um " na frente, para não se confundirem com as chaves.
    static string? Token(string s, ref int p)
    {
        while (p < s.Length && s[p] is not ('"' or '{' or '}')) p++;
        if (p >= s.Length) return null;
        if (s[p] != '"') return s[p++].ToString();
        var b = new StringBuilder("\"");
        for (p++; p < s.Length && s[p] != '"'; p++) b.Append(s[p] == '\\' && p + 1 < s.Length ? s[++p] : s[p]);
        p++;
        return b.ToString();
    }
}
