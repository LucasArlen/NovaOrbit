using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace NovaLauncher;

// Emuladores: cada jogo aparece sozinho na biblioteca, com nome e imagens tirados do próprio jogo.
public abstract class Emulator : StoreSource
{
    protected abstract string File_ { get; }

    // Onde o emulador está. Eles não têm instalador: vale o que a pessoa adicionou, o que já abriu no Windows ou uma pasta com o nome dele.
    protected string? Exe_() => Where(File_, Name);
    public static string? Where(string file, string folder)
    {
        var spots = new List<string>(Store.All.Manual.Select(m => m.Exe));
        using (RegistryKey? k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\MuiCache"))
            foreach (string n in k?.GetValueNames() ?? []) if (n.EndsWith(".FriendlyAppName")) spots.Add(n[..^16]);
        foreach (var d in DriveInfo.GetDrives().Where(d => d is { DriveType: DriveType.Fixed, IsReady: true })) spots.Add(Path.Combine(d.Name, folder, file));
        return spots.FirstOrDefault(s => Path.GetFileName(s).Equals(file, StringComparison.OrdinalIgnoreCase) && File.Exists(s));
    }

    protected Game One(string id, string title, string exe, string game)
    {
        Game g = Make(id, title.Replace("\n", " "), Path.GetDirectoryName(exe) + "\\");
        g.Launch = game;
        g.Changed = new DateTimeOffset(File.Exists(game) ? File.GetCreationTimeUtc(game) : Directory.GetCreationTimeUtc(game)).ToUnixTimeSeconds();
        return g;
    }

    // PARAM.SFO: o cartão de identidade dos jogos de PS3 e PS4.
    public static Dictionary<string, string> Sfo(byte[] b)
    {
        var all = new Dictionary<string, string>();
        if (b.Length < 20 || BinaryPrimitives.ReadUInt32BigEndian(b) != 0x00505346) return all;
        int I(int p) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(p));
        int keys = I(8), data = I(12), n = I(16);
        for (int i = 0; i < n; i++)
        {
            int e = 20 + i * 16, k = keys + BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(e)), end = Array.IndexOf(b, (byte)0, k);
            if (BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(e + 2)) == 0x0404) continue; // número
            all[Encoding.UTF8.GetString(b, k, end - k)] = Encoding.UTF8.GetString(b, data + I(e + 12), I(e + 4)).TrimEnd('\0').Trim();
        }
        return all;
    }
}

public class Rpcs3 : Emulator
{
    public override string Key => "rpcs3";
    public override string Name => "RPCS3";
    protected override string File_ => "rpcs3.exe";

    protected override IEnumerable<Game> Find()
    {
        if (Exe_() is not { } exe) return [];
        string home = Path.GetDirectoryName(exe)!;
        var games = new List<string>();
        var shelves = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.Combine(home, "games") };
        foreach (string list in new[] { Path.Combine(home, "config", "games.yml"), Path.Combine(home, "games.yml") }.Where(File.Exists))
            foreach (string line in File.ReadAllLines(list))
            {
                int at = line.IndexOf(": ");
                if (at < 0) continue;
                string path = Path.GetFullPath(line[(at + 2)..].Trim().Trim('"', '\''));
                if (File.Exists(path) || Directory.Exists(path)) games.Add(path);
                // A pasta onde ficam os jogos da lista: o que for posto lá depois também aparece.
                for (string? up = Path.GetDirectoryName(path); up != null && Path.GetDirectoryName(up) != null; up = Path.GetDirectoryName(up))
                    if (Directory.Exists(up)) { shelves.Add(up); break; }
            }
        foreach (string s in shelves.Where(Directory.Exists))
            foreach (string dir in Directory.GetDirectories(s).Prepend(s))
                try { games.AddRange(Directory.GetFiles(dir, "*.iso")); if (Directory.Exists(Path.Combine(dir, "PS3_GAME"))) games.Add(dir); }
                catch (UnauthorizedAccessException) { }
        string hdd = Path.Combine(home, "dev_hdd0", "game");
        if (Directory.Exists(hdd)) games.AddRange(Directory.GetDirectories(hdd).Where(d => File.Exists(Path.Combine(d, "USRDIR", "EBOOT.BIN"))));
        return Each(games.Distinct(StringComparer.OrdinalIgnoreCase), p => Read(exe, p));
    }

    Game? Read(string exe, string path)
    {
        // Disco em ISO, disco em pasta ou jogo instalado no HD do PS3: os mesmos arquivos, em lugares diferentes.
        using Iso? iso = path.EndsWith(".iso", StringComparison.OrdinalIgnoreCase) ? new Iso(path) : null;
        string dir = Directory.Exists(Path.Combine(path, "PS3_GAME")) ? Path.Combine(path, "PS3_GAME") : path;
        byte[]? Get(string f) => iso != null ? iso.Read("PS3_GAME", f) : File.Exists(Path.Combine(dir, f)) ? File.ReadAllBytes(Path.Combine(dir, f)) : null;
        if (Get("PARAM.SFO") is not { } info) return null;
        var sfo = Sfo(info);
        // DG = disco, HG = jogo do HD. O resto são atualizações, dados e conteúdo extra.
        if (sfo.GetValueOrDefault("CATEGORY") is not ("DG" or "HG") || sfo.GetValueOrDefault("TITLE_ID") is not { Length: > 0 } id || Recomp.Replaces(id)) return null;
        Game g = One(id, sfo.GetValueOrDefault("TITLE") ?? id, exe, iso == null && dir == path ? Path.Combine(path, "USRDIR", "EBOOT.BIN") : path);
        string Keep(string inside, string name)
        {
            string to = Path.Combine(Store.Folder, "capas", "ps3", id + name);
            if (!File.Exists(to)) { Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.WriteAllBytes(to + ".novo", Get(inside) ?? []); File.Move(to + ".novo", to, true); }
            return to;
        }
        g.Serial = id;
        string icon = Keep("ICON0.PNG", ".icone.png"), back = Keep("PIC1.PNG", ".fundo.png");
        if (new FileInfo(icon).Length > 0) g.Icon = icon;
        if (new FileInfo(back).Length > 0) g.Hero = back;
        return g;
    }

    protected override void Open(Game g) => Exe(Exe_() ?? throw new FileNotFoundException("O RPCS3 não está mais no lugar."), $"--no-gui --fullscreen \"{g.Launch}\"");

    // O bastante de ISO 9660 para achar um arquivo numa pasta.
    sealed class Iso(string path) : IDisposable
    {
        readonly FileStream _f = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        byte[] At(long sector, int n) { var b = new byte[n]; _f.Position = sector * 2048; return _f.ReadAtLeast(b, n, false) == n ? b : []; }
        (uint At, int Size)? Entry(uint sector, int size, string name)
        {
            byte[] d = At(sector, size);
            for (int p = 0; p < d.Length;)
            {
                int n = d[p];
                if (n == 0) { p = (p / 2048 + 1) * 2048; continue; }
                if (p + 33 > d.Length || p + 33 + d[p + 32] > d.Length) break;
                if (Encoding.ASCII.GetString(d, p + 33, d[p + 32]).Split(';')[0].Equals(name, StringComparison.OrdinalIgnoreCase))
                    return (BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(p + 2)), BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(p + 10)));
                p += n;
            }
            return null;
        }
        public byte[]? Read(string folder, string file)
        {
            byte[] v = At(16, 2048);
            if (v.Length == 0 || Encoding.ASCII.GetString(v, 1, 5) != "CD001") return null;
            const int limit = 32 << 20;
            if (Entry(BinaryPrimitives.ReadUInt32LittleEndian(v.AsSpan(158)), Math.Min(BinaryPrimitives.ReadInt32LittleEndian(v.AsSpan(166)), limit), folder) is not { } dir || dir.Size is < 0 or > limit) return null;
            return Entry(dir.At, dir.Size, file) is { Size: > 0 and < limit } e ? At(e.At, e.Size) : null;
        }
        public void Dispose() => _f.Dispose();
    }
}

// Jogos de console recompilados para rodar direto no Windows. O disco original é só a fonte dos dados.
public class Recomp : StoreSource
{
    public override string Key => "recomp";
    public override string Name => "Recompilação";

    static string? OveredV() => Emulator.Where("OveredV.exe", "OveredV-win64");
    // O disco que já tem versão recompilada não aparece de novo pelo emulador.
    public static bool Replaces(string serial) => serial == "BLUS30516" && OveredV() != null;

    protected override IEnumerable<Game> Find() => Each(Hydra.Recomps(), FromHydra).Concat(Each(new[] { OveredV() }.OfType<string>(), Armored));

    Game? FromHydra((string Folder, string? Title, string? Cover, string? Hero) r)
    {
        string card = Path.Combine(r.Folder, ".hydra-recompilation.json");
        if (!File.Exists(card)) return null;
        using var doc = JsonDocument.Parse(File.ReadAllBytes(card));
        string? S(string n) => doc.RootElement.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        if (S("executablePath") is not { } exe || !File.Exists(exe) || Folder(r.Folder) is not { } folder) return null;
        Game g = Make(S("slug") ?? Path.GetFileName(r.Folder), r.Title ?? S("name") ?? Path.GetFileNameWithoutExtension(exe), folder);
        g.Launch = exe;
        g.CoverUrl = r.Cover;
        g.HeroUrl = r.Hero;
        return g;
    }

    Game? Armored(string exe)
    {
        string home = Path.GetDirectoryName(exe)!;
        if (Folder(home) is not { } folder) return null;
        // Com um portable.txt ao lado, ele guarda tudo na própria pasta.
        string data = File.Exists(Path.Combine(home, "portable.txt")) ? home : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OveredV");
        string disc = Path.Combine(data, "gamedata", "PS3_GAME"), icon = Path.Combine(disc, "ICON0.PNG"), back = Path.Combine(disc, "PIC1.PNG");
        Game g = Make("overedv", "Armored Core V", folder);
        g.Launch = exe;
        g.Serial = "BLUS30516";
        if (File.Exists(icon)) g.Icon = icon;
        if (File.Exists(back)) g.Hero = back;
        return g;
    }
    protected override void Open(Game g) => Exe(g.Launch!);
}

public class ShadPs4 : Emulator
{
    public override string Key => "shadps4";
    public override string Name => "shadPS4";
    protected override string File_ => "shadPS4.exe";
    static readonly string Roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

    // O launcher dele guarda cada versão numa pasta: vale a mais nova.
    string? Newest()
    {
        string all = Path.Combine(Roaming, "shadPS4QtLauncher", "versions");
        return (Directory.Exists(all) ? new DirectoryInfo(all).GetFiles(File_, SearchOption.AllDirectories).MaxBy(f => f.LastWriteTimeUtc)?.FullName : null) ?? Exe_();
    }

    protected override IEnumerable<Game> Find()
    {
        string config = Test != null ? Path.Combine(Test, "shadps4.json") : Path.Combine(Roaming, "shadPS4", "config.json");
        if (!File.Exists(config) || Newest() is not { } exe) return [];
        var dirs = new List<string>();
        using (var doc = JsonDocument.Parse(File.ReadAllBytes(config))) Dirs(doc.RootElement);
        return Each(dirs.Where(Directory.Exists).SelectMany(Directory.GetDirectories), d =>
        {
            string sfo = Path.Combine(d, "sce_sys", "param.sfo"), boot = Path.Combine(d, "eboot.bin");
            if (!File.Exists(sfo) || !File.Exists(boot)) return null;
            var info = Sfo(File.ReadAllBytes(sfo));
            if (!(info.GetValueOrDefault("CATEGORY") ?? "").StartsWith("gd")) return null;
            string id = info.GetValueOrDefault("TITLE_ID") ?? Path.GetFileName(d);
            Game g = One(id, info.GetValueOrDefault("TITLE") ?? id, exe, boot);
            if (File.Exists(Path.Combine(d, "sce_sys", "icon0.png"))) g.Icon = Path.Combine(d, "sce_sys", "icon0.png");
            if (File.Exists(Path.Combine(d, "sce_sys", "pic1.png"))) g.Hero = Path.Combine(d, "sce_sys", "pic1.png");
            return g;
        });

        void Dirs(JsonElement e)
        {
            if (e.ValueKind != JsonValueKind.Object) return;
            foreach (var p in e.EnumerateObject())
                if (p.Name == "install_dirs" && p.Value.ValueKind == JsonValueKind.Array)
                    dirs.AddRange(p.Value.EnumerateArray().Where(i => i.ValueKind == JsonValueKind.Object && i.TryGetProperty("path", out _) && !(i.TryGetProperty("enabled", out var on) && on.ValueKind == JsonValueKind.False)).Select(i => i.GetProperty("path").GetString()!));
                else Dirs(p.Value);
        }
    }
    protected override void Open(Game g) => Exe(Newest() ?? throw new FileNotFoundException("O shadPS4 não está mais no lugar."), $"-g \"{g.Launch}\" -f true");
}
