using System.Diagnostics;

namespace NovaLauncher;

// Jogos e emuladores que o usuário adiciona pelo executável.
public class Manual : ISource
{
    public string Key => "manual";
    public string Name => "Adicionado por você";
    readonly FolderRun _run = new();

    static ManualGame? Find(string id) => Store.All.Manual.FirstOrDefault(m => m.Id == id);

    public IEnumerable<Game> Load() => Store.All.Manual.Select(m => new Game
    {
        Source = this, Id = m.Id, Name = m.Name, Installed = File.Exists(m.Exe), Folders = [Path.GetDirectoryName(m.Exe) + "\\"], Changed = m.Added,
        Cover = m.Cover is { } c ? Path.Combine(Store.Folder, "capas", c) : null
    });

    public void Start(string id)
    {
        ManualGame m = Find(id) ?? throw new FileNotFoundException("O jogo não está mais na biblioteca.");
        if (!File.Exists(m.Exe)) throw new FileNotFoundException("O executável não está mais no lugar.");
        using var _ = Process.Start(new ProcessStartInfo(m.Exe, m.Args) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(m.Exe) });
    }

    public void Install(string id) { }

    public string[] FoldersOf(string id) => Find(id) is { } m ? [Path.GetDirectoryName(m.Exe) + "\\"] : [];
    public bool Running(string id) => Find(id) is { } m && _run.Running([Path.GetDirectoryName(m.Exe) + "\\"]);

    public static Game Add(Manual source, string exe)
    {
        string name = "";
        try
        {
            var v = FileVersionInfo.GetVersionInfo(exe);
            name = (string.IsNullOrWhiteSpace(v.ProductName) ? v.FileDescription : v.ProductName)?.Trim() ?? "";
        }
        catch (IOException) { }
        if (name == "") name = Path.GetFileNameWithoutExtension(exe);
        var m = new ManualGame { Id = Guid.NewGuid().ToString("N")[..12], Name = name, Exe = exe, Added = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
        Store.All.Manual.Add(m);
        Store.Save();
        return new Game { Source = source, Id = m.Id, Name = name };
    }

    public static void Rename(Game g, string name) { if (Find(g.Id) is { } m && name.Trim() != "") { m.Name = name.Trim(); Store.Save(); } }

    // Tira só da biblioteca: o jogo e os arquivos dele continuam no PC.
    public static void Remove(Game g)
    {
        Store.All.Manual.RemoveAll(m => m.Id == g.Id);
        Store.All.Favorites.Remove(g.Key);
        Store.Save();
    }
}
