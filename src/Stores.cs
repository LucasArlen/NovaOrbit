using System.Diagnostics;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Win32;

namespace NovaLauncher;

// Reconhece se um jogo está aberto pela pasta dele. Muitos abrem por um executável pequeno que chama outro:
// vale qualquer programa da pasta iniciado depois que o jogo foi pedido.
public class FolderRun
{
    readonly DateTime _since = DateTime.Now.AddSeconds(-20);
    int _pid;

    public bool Running(string[] folders)
    {
        bool Mine(string? path) => path != null && path != Environment.ProcessPath && folders.Any(f => path.StartsWith(f, StringComparison.OrdinalIgnoreCase));
        if (folders.Length == 0) return false;
        if (_pid != 0 && Mine(Win.PathOf(_pid))) return true;
        _pid = 0;
        foreach (Process p in Process.GetProcesses())
            using (p)
            {
                if (_pid != 0 || !Mine(Win.PathOf(p.Id))) continue;
                try { if (p.StartTime >= _since) _pid = p.Id; }
                catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { }
            }
        return _pid != 0;
    }
}

// Base das lojas que só precisam listar os jogos e saber como abrir cada um.
public abstract class StoreSource : ISource
{
    // Só para testes: outra raiz no lugar do registro e das pastas do Windows.
    protected static readonly string? Test = Environment.GetEnvironmentVariable("NOVA_TESTE");
    protected static readonly string Machine = Test != null ? @"HKEY_CURRENT_USER\Software\NovaTeste\" : @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\";
    readonly FolderRun _run = new();
    Dictionary<string, Game>? _games;

    public abstract string Key { get; }
    public abstract string Name { get; }
    protected abstract IEnumerable<Game> Find();
    protected abstract void Open(Game g);
    public virtual void Install(string id) { }

    public IEnumerable<Game> Load()
    {
        var all = new Dictionary<string, Game>();
        foreach (Game g in Find()) if (g.Name != "" && g.Folders.Length > 0) all.TryAdd(g.Id, g);
        _games = all;
        return all.Values;
    }
    Game? Get(string id) { if (_games == null) Load(); return _games!.GetValueOrDefault(id); }
    public void Start(string id) => Open(Get(id) ?? throw new FileNotFoundException("O jogo não está mais instalado."));
    public string[] FoldersOf(string id) => Get(id)?.Folders ?? [];
    public bool Running(string id) => Get(id) is { } g && _run.Running(g.Folders);

    // Um jogo com problema não derruba os outros da mesma loja.
    protected IEnumerable<Game> Each<T>(IEnumerable<T> items, Func<T, Game?> read)
    {
        foreach (T item in items)
        {
            Game? g = null;
            try { g = read(item); } catch (Exception e) { Store.Log(Name, e); }
            if (g != null) yield return g;
        }
    }

    // Pasta existente e fora da Steam (que já lista os dela, mesmo os que passam por outro launcher).
    protected static string? Folder(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        path = Path.GetFullPath(path.Trim().Trim('"').Replace('/', '\\')).TrimEnd('\\') + "\\";
        return Directory.Exists(path) && !path.Contains(@"\steamapps\", StringComparison.OrdinalIgnoreCase) ? path : null;
    }

    protected Game Make(string id, string name, string folder) => new()
    {
        Source = this, Id = id, Name = Library.Clean(name), Installed = true, Folders = [folder],
        Changed = new DateTimeOffset(Directory.GetCreationTimeUtc(folder)).ToUnixTimeSeconds()
    };

    protected static IEnumerable<string> SubKeys(string path)
    {
        string[] p = path.Split('\\', 2);
        using RegistryKey? k = (p[0] == "HKEY_CURRENT_USER" ? Registry.CurrentUser : Registry.LocalMachine).OpenSubKey(p[1].TrimEnd('\\'));
        return k?.GetSubKeyNames().Select(n => path.TrimEnd('\\') + "\\" + n).ToArray() ?? [];
    }
    protected static string? Read(string key, string name) => Registry.GetValue(key, name, null)?.ToString();
    protected static string Last(string key) => key[(key.LastIndexOf('\\') + 1)..];
    protected static void Url(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
    protected static void Exe(string exe, string args = "") => Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) })?.Dispose();
}

public class Epic : StoreSource
{
    public override string Key => "epic";
    public override string Name => "Epic Games";

    protected override IEnumerable<Game> Find()
    {
        string dir = Test != null ? Path.Combine(Test, "epic") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic", "EpicGamesLauncher", "Data", "Manifests");
        return Directory.Exists(dir) ? Each(Directory.GetFiles(dir, "*.item"), One) : [];
    }

    Game? One(string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
        JsonElement j = doc.RootElement;
        string S(string n) => j.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        bool game = j.TryGetProperty("AppCategories", out var cats) && cats.ValueKind == JsonValueKind.Array && cats.EnumerateArray().Any(c => c.GetString() == "games");
        // Fora: Unreal Engine e complementos, conteúdo extra e instalação pela metade.
        if (!game || S("LaunchExecutable") == "" || S("MainGameAppName") is { Length: > 0 } main && main != S("AppName")) return null;
        if (j.TryGetProperty("bIsIncompleteInstall", out var half) && half.ValueKind == JsonValueKind.True) return null;
        if (Folder(S("InstallLocation")) is not { } folder) return null;
        Game g = Make(S("AppName"), S("DisplayName"), folder);
        g.Launch = $"com.epicgames.launcher://apps/{Uri.EscapeDataString(S("CatalogNamespace") + ":" + S("CatalogItemId") + ":" + S("AppName"))}?action=launch&silent=true";
        return g;
    }
    protected override void Open(Game g) => Url(g.Launch!);
}

public class Gog : StoreSource
{
    public override string Key => "gog";
    public override string Name => "GOG";
    protected override IEnumerable<Game> Find() => Each(SubKeys(Machine + @"GOG.com\Games"), k =>
    {
        if (!string.IsNullOrEmpty(Read(k, "dependsOn")) || Folder(Read(k, "path")) is not { } folder) return null;
        Game g = Make(Last(k), Read(k, "gameName") ?? "", folder);
        g.Launch = Read(k, "exe");
        return g;
    });
    protected override void Open(Game g)
    {
        // Pelo Galaxy, quando existe: conquistas e nuvem continuam. Sem ele, os jogos da GOG abrem sozinhos.
        string? dir = Read(Machine + @"GOG.com\GalaxyClient\paths", "client"), client = dir == null ? null : Path.Combine(dir, "GalaxyClient.exe");
        if (client != null && File.Exists(client)) Exe(client, $"/command=runGame /gameId={g.Id} /path=\"{g.Folders[0].TrimEnd('\\')}\"");
        else if (File.Exists(g.Launch)) Exe(g.Launch);
        else throw new FileNotFoundException("O executável não está mais no lugar.");
    }
}

public class Ubisoft : StoreSource
{
    public override string Key => "ubisoft";
    public override string Name => "Ubisoft Connect";
    protected override IEnumerable<Game> Find() => Each(SubKeys(Machine + @"Ubisoft\Launcher\Installs"), k =>
    {
        if (Folder(Read(k, "InstallDir")) is not { } folder) return null;
        string id = Last(k);
        return Make(id, Read(Machine + @"Microsoft\Windows\CurrentVersion\Uninstall\Uplay Install " + id, "DisplayName") ?? Path.GetFileName(folder.TrimEnd('\\')), folder);
    });
    protected override void Open(Game g) => Url($"uplay://launch/{g.Id}/0");
}

public class Ea : StoreSource
{
    public override string Key => "ea";
    public override string Name => "EA app";
    protected override IEnumerable<Game> Find() => Each(new[] { "EA Games", "EA Sports", "Electronic Arts" }.SelectMany(r => SubKeys(Machine + r)), k =>
    {
        if (Folder(Read(k, "Install Dir")) is not { } folder) return null;
        // O instalador da EA diz qual é o executável. Ele mesmo chama o EA app para o login.
        string info = Path.Combine(folder, "__Installer", "installerdata.xml");
        if (!File.Exists(info)) return null;
        XDocument x = XDocument.Load(info);
        string? file = x.Descendants("launcher").Where(l => l.Element("trial")?.Value.Trim() is not "1").Select(l => l.Element("filePath")?.Value).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
        if (file == null) return null;
        // Vem como [HKEY_LOCAL_MACHINE\...\Install Dir]pasta\jogo.exe
        string exe = Path.Combine(folder, file[(file.IndexOf(']') + 1)..].Trim().TrimStart('\\'));
        if (!File.Exists(exe)) return null;
        Game g = Make(Last(k), Read(k, "DisplayName") ?? Last(k), folder);
        g.Launch = exe;
        return g;
    });
    protected override void Open(Game g) => Exe(g.Launch!);
}

public class Xbox : StoreSource
{
    public override string Key => "xbox";
    public override string Name => "Xbox";

    protected override IEnumerable<Game> Find()
    {
        // Nome completo de cada pacote instalado: nome_versão_arquitetura__editor.
        var packs = new Dictionary<string, (string Family, string Root)>(StringComparer.OrdinalIgnoreCase);
        foreach (string k in SubKeys(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\GamingServices\PackageRepository\Root").SelectMany(SubKeys))
            if (Read(k, "Package") is { } full && full.Split('_') is { Length: >= 5 } p) packs[p[0]] = (p[0] + "_" + p[^1], (Read(k, "Root") ?? "").Replace(@"\\?\", ""));
        var dirs = DriveInfo.GetDrives().Where(d => d is { DriveType: DriveType.Fixed, IsReady: true }).Select(d => Path.Combine(d.Name, "XboxGames")).Where(Directory.Exists).SelectMany(Directory.GetDirectories);
        return Each(dirs, dir =>
        {
            string content = Path.Combine(dir, "Content"), config = Path.Combine(content, "MicrosoftGame.Config");
            if (!File.Exists(config) || Folder(content) is not { } folder) return null;
            XDocument x = XDocument.Load(config);
            string? id = x.Descendants("Identity").FirstOrDefault()?.Attribute("Name")?.Value, app = AppId(content) ?? x.Descendants("Executable").FirstOrDefault()?.Attribute("Id")?.Value;
            XElement? look = x.Descendants("ShellVisuals").FirstOrDefault();
            if (id == null || app == null || !packs.TryGetValue(id, out var pack)) return null;
            string name = look?.Attribute("DefaultDisplayName")?.Value ?? "";
            Game g = Make(id, name == "" || name.StartsWith("ms-resource") ? Path.GetFileName(dir) : name, folder);
            // A pasta de dados entra porque o Minecraft Java roda de dentro dela.
            string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages", pack.Family) + "\\";
            g.Folders = pack.Root != "" ? [folder, pack.Root.TrimEnd('\\') + "\\", data] : [folder, data];
            g.Package = pack.Family;
            g.Launch = $@"shell:AppsFolder\{pack.Family}!{app}";
            g.Icon = new[] { "Square480x480Logo", "Square150x150Logo", "StoreLogo" }.Select(n => Logo(content, look?.Attribute(n)?.Value)).FirstOrDefault(f => f != null);
            return g;
        });
    }

    // O manifesto do pacote é o que o Windows usa. O arquivo do jogo nem sempre repete o identificador.
    static string? AppId(string content)
    {
        string file = Path.Combine(content, "appxmanifest.xml");
        return File.Exists(file) ? XDocument.Load(file).Descendants().FirstOrDefault(e => e.Name.LocalName == "Application")?.Attribute("Id")?.Value : null;
    }

    // O nome pode ter variações por escala (Logo.scale-200.png): vale a maior.
    static string? Logo(string content, string? name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        string file = Path.Combine(content, name), dir = Path.GetDirectoryName(file)!;
        if (File.Exists(file)) return file;
        return Directory.Exists(dir) ? new DirectoryInfo(dir).GetFiles(Path.GetFileNameWithoutExtension(file) + ".scale-*.png").MaxBy(f => f.Length)?.FullName : null;
    }
    protected override void Open(Game g) => Url(g.Launch!);
}
