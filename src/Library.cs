using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NovaLauncher;

public record NovaSession(DateTime Start, double Seconds, double Fps, double Low1, int Stutters);

public class Game
{
    public required ISource Source;
    public required string Id;
    public string Name = "";
    public bool Installed, Favorite, Hidden;
    public long LastPlayed, Changed;
    public int Minutes;
    public string? Cover, Hero, Big, Logo, Icon, Launch; // Big = a arte larga em alta resolução
    public (string? Cover, string? Hero, string? Big, string? Logo) Plain; // as originais, sem as escolhidas pela pessoa
    public bool Known, MyLogo;
    public bool Playing; // aberto agora, por baixo do Nova
    public bool Large; // já procurou o fundo em alta
    public string? Seen; // a última capa que apareceu inteira na tela
    public string Args = "";
    public int SteamId; // código na loja da Steam, quando se sabe: a capa vem exata
    public string? Serial, Package, CoverUrl, HeroUrl; // código do disco de PS3, pacote da Microsoft e endereços das imagens, quando se sabe
    public bool Boxed => Serial != null || CoverUrl != null; // a capa é uma caixa de videogame
    public string[] Folders = [];
    public NovaSession? Nova;
    public int Lasted; // segundos da última partida; 0 se não se sabe
    public string Key => Source.Key + ":" + Id;
}

// Cada loja é um módulo. Se uma quebrar, as outras seguem funcionando.
public interface ISource
{
    string Key { get; }
    string Name { get; }
    IEnumerable<Game> Load();
    void Start(string id);
    bool Running(string id);
    void Install(string id);
    // Pastas de onde o jogo roda, para reconhecer as janelas dele.
    string[] FoldersOf(string id);
}

public class ManualGame
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Exe { get; set; } = "";
    public string Args { get; set; } = "";
    public string? Cover { get; set; }
    public long Added { get; set; }
}

public class Collection
{
    public string Name { get; set; } = "";
    public List<string> Games { get; set; } = [];
}

public class Settings
{
    public bool Console { get; set; } = true;
    public List<string> Favorites { get; set; } = [];
    public List<string> Hidden { get; set; } = [];
    public int Tips { get; set; } // quantas vezes a dica de fechar pelo controle já apareceu
    public List<ManualGame> Manual { get; set; } = [];
    public List<Collection> Collections { get; set; } = [];
    public Look Look { get; set; } = new();
    public int Sort { get; set; }       // a ordem da Biblioteca no desktop: Recentes, Nome, Horas
    public bool Rows { get; set; }      // em lista, no desktop
    public string? Frame { get; set; }  // a janela do desktop: x, y, largura, altura, maximizada
    public string? Grid { get; set; } // chave do SteamGridDB, cifrada pelo Windows
}

// Base = minutos que o jogo já tinha antes da partida, para não contar em dobro quando a Steam atualizar os dela.
public class Session
{
    public string Game { get; set; } = "";
    public long Start { get; set; }
    public int Seconds { get; set; }
    public int Base { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(Settings))]
partial class SettingsJson : JsonSerializerContext;
[JsonSerializable(typeof(Session))]
partial class SessionJson : JsonSerializerContext;

public static class Store
{
    // Com uma pasta "dados" ao lado do programa, tudo fica nela (portátil). Senão, vai para o perfil do usuário.
    public static readonly string Folder = Directory.Exists(Path.Combine(AppContext.BaseDirectory, "dados"))
        ? Path.Combine(AppContext.BaseDirectory, "dados")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NovaLauncher");
    static string File_ => Path.Combine(Folder, "biblioteca.json");
    static string Sessions_ => Path.Combine(Folder, "partidas.jsonl");
    static Settings? _all;
    public static Settings All => _all ??= Load();

    static Settings Load()
    {
        // Se o arquivo estragar (queda de energia, por exemplo), vale a cópia da última vez que abriu bem.
        foreach (string f in new[] { File_, Copy_ })
        {
            if (!File.Exists(f)) continue;
            try
            {
                Settings s = Read(f);
                if (f == File_) Try("cópia da biblioteca", () => File.Copy(File_, Copy_, true));
                return s;
            }
            // Existe, mas não abre agora: segue sem ele e não grava nada por cima até reabrir.
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log(Path.GetFileName(f), e); _locked |= f == File_; }
            catch (JsonException e) { Log(Path.GetFileName(f), e); Try("guardar o danificado", () => File.Copy(f, f + ".danificado", true)); }
        }
        return new Settings();
    }
    static bool _locked;
    static string Copy_ => Path.Combine(Folder, "biblioteca.copia.json");

    // Os ajustes mudados na Órbita com o jogo aberto, para o acompanhante, que já os tinha lido.
    public static void Fresh() { try { if (File.Exists(File_)) All.Look = Read(File_).Look ?? All.Look; } catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { } }
    static Settings Read(string file)
    {
        string text = "";
        // Um antivírus ou a sincronização pode estar com ele por um instante.
        for (int i = 0; ; i++) try { text = File.ReadAllText(file); break; } catch (IOException) when (i < 10) { Thread.Sleep(100); }
        Settings s = JsonSerializer.Deserialize(text, SettingsJson.Default.Settings) ?? throw new JsonException("vazio");
        s.Favorites ??= []; s.Hidden ??= []; s.Manual ??= []; s.Collections ??= []; s.Look ??= new();
        s.Favorites.RemoveAll(k => k == null); s.Manual.RemoveAll(m => string.IsNullOrEmpty(m?.Exe)); s.Collections.RemoveAll(c => c?.Name == null);
        foreach (Collection c in s.Collections) { c.Games ??= []; c.Games.RemoveAll(k => k == null); }
        return s;
    }

    // Disco cheio ou pasta protegida não podem derrubar o programa.
    static void Try(string what, Action act) { try { act(); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Log(what, x); } }

    public static void Save() => Try("salvar", () =>
    {
        if (_locked) return;
        Directory.CreateDirectory(Folder);
        File.WriteAllText(File_ + ".novo", JsonSerializer.Serialize(All, SettingsJson.Default.Settings));
        File.Move(File_ + ".novo", File_, true);
    });

    public static void Add(Session s)
    {
        Directory.CreateDirectory(Folder);
        File.AppendAllText(Sessions_, JsonSerializer.Serialize(s, SessionJson.Default.Session) + "\n");
    }

    // Lê mesmo que outro programa esteja gravando nele.
    public static string Shared(string file)
    {
        using var s = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        return s.ReadToEnd();
    }

    // Partida em andamento, regravada a cada minuto: se o PC desligar no meio, perde-se no máximo isso.
    static string Partial_(string key) => Path.Combine(Folder, "andamento-" + string.Concat(key.Select(c => char.IsLetterOrDigit(c) ? c : '.')) + ".json");
    public static void Partial(Session s)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string f = Partial_(s.Game);
            File.WriteAllText(f + ".novo", JsonSerializer.Serialize(s, SessionJson.Default.Session));
            File.Move(f + ".novo", f, true);
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Log("andamento", x); }
    }
    public static void Finish(Session s) { Add(s); File.Delete(Partial_(s.Game)); }

    // Partidas interrompidas por queda de energia ou travamento: o acompanhante não existe mais, só o arquivo.
    public static void Recover()
    {
        if (!Directory.Exists(Folder)) return;
        foreach (string f in Directory.GetFiles(Folder, "andamento-*.json"))
            try
            {
                Session? s = null;
                try { s = JsonSerializer.Deserialize(File.ReadAllText(f), SessionJson.Default.Session); } catch (JsonException) { }
                if (s != null && Mutex.TryOpenExisting(Agent.GameMutex(s.Game), out var m)) { m.Dispose(); continue; }
                if (s is { Seconds: > 0 } && !Sessions().Any(o => o.Game == s.Game && o.Start == s.Start)) Add(s);
                File.Delete(f);
            }
            catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Log("recuperar", x); }
    }

    public static List<Session> Sessions()
    {
        var all = new List<Session>();
        if (!File.Exists(Sessions_)) return all;
        string[] lines = [];
        Try("partidas", () => lines = Shared(Sessions_).Split('\n', StringSplitOptions.RemoveEmptyEntries));
        foreach (string line in lines)
            try { if (JsonSerializer.Deserialize(line, SessionJson.Default.Session) is { } s) all.Add(s); }
            catch (JsonException) { }
        return all;
    }

    // O que apareceu na tela em cada abertura, para entender os jogos que fogem do padrão. Guarda só os últimos.
    public static void Opening(string game, IEnumerable<string> notes)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string f = Path.Combine(Folder, "aberturas.txt");
            if (File.Exists(f) && new FileInfo(f).Length > 100_000) File.Delete(f);
            File.AppendAllText(f, $"== {DateTime.Now:yyyy-MM-dd HH:mm:ss} {game}, versão {typeof(Store).Assembly.GetName().Version?.ToString(3)}\n{string.Join("\n", notes)}\n");
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
    }

    public static void Log(string where, Exception e)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string f = Path.Combine(Folder, "erros.txt");
            if (File.Exists(f) && new FileInfo(f).Length > 200_000) File.Delete(f);
            File.AppendAllText(f, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {where}: {e.GetType().Name}: {e.Message}\n");
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
    }
}

public static class Library
{
    public static readonly ISource[] Sources = [new Steam(), new Epic(), new Gog(), new Ea(), new Ubisoft(), new Xbox(), new Recomp(), new Rpcs3(), new ShadPs4(), new Hydra(), new Manual()];
    public static ISource? Source(string key) => Sources.FirstOrDefault(s => key.StartsWith(s.Key + ":"));

    public static List<Game> Load()
    {
        var all = new List<Game>();
        foreach (ISource s in Sources)
            try { all.AddRange(s.Load()); }
            catch (Exception e) { Store.Log(s.Name, e); }
        // O mesmo jogo instalado pelo Hydra e só registrado na Steam: fica um, a não ser que a pessoa use o da Steam em algo.
        var kept = Store.All.Favorites.Concat(Store.All.Collections.SelectMany(c => c.Games)).ToHashSet();
        foreach (Game g in all.Where(g => g.SteamId != 0 && g.Source is not Steam).ToList())
            if (all.Find(t => t.Source is Steam && !t.Installed && t.Id == g.SteamId.ToString() && !kept.Contains(t.Key)) is { } twin)
            {
                g.Minutes = Math.Max(g.Minutes, twin.Minutes);
                g.LastPlayed = Math.Max(g.LastPlayed, twin.LastPlayed);
                all.Remove(twin);
            }
        Store.Recover();
        var stars = Store.All.Favorites.ToHashSet();
        var veiled = Store.All.Hidden.ToHashSet();
        var played = Store.Sessions().GroupBy(s => s.Game).ToDictionary(g => g.Key, g => g.Last());
        var nova = NovaHud();
        foreach (Game g in all)
        {
            Covers.Local(g);
            g.Favorite = stars.Contains(g.Key);
            g.Hidden = veiled.Contains(g.Key);
            // Se a loja viu o jogo aberto depois disso, por fora do Nova, a última partida é outra e a duração não se sabe.
            bool Latest(long end) => end >= g.LastPlayed - 900;
            if (nova.TryGetValue(Plain(g.Name), out var n))
            {
                g.Nova = n;
                if (Latest(new DateTimeOffset(n.Start).ToUnixTimeSeconds() + (long)n.Seconds)) g.Lasted = (int)n.Seconds;
            }
            if (played.TryGetValue(g.Key, out var s))
            {
                if (Latest(s.Start + s.Seconds)) g.Lasted = s.Seconds;
                g.LastPlayed = Math.Max(g.LastPlayed, s.Start + s.Seconds);
                g.Minutes = Math.Max(g.Minutes, s.Base + s.Seconds / 60);
            }
        }
        return all.OrderByDescending(g => Math.Max(g.LastPlayed, g.Changed)).ToList();
    }

    public static string Clean(string s) => s.Replace("™", "").Replace("®", "").Replace("©", "").Trim();
    // Para a busca: sem acentos, espaços nem pontuação. "pokemon" acha "Pokémon", "belmonts" acha "Belmont's".
    public static string Fold(string s) => string.Concat(s.Normalize(System.Text.NormalizationForm.FormD).Where(char.IsLetterOrDigit)).ToLowerInvariant();
    public static string Plain(string s) => string.Concat(s.Where(char.IsLetterOrDigit)).ToLowerInvariant();

    // Última partida de cada jogo medida pelo NovaHud, se ele estiver instalado.
    static Dictionary<string, NovaSession> NovaHud()
    {
        var last = new Dictionary<string, NovaSession>();
        string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NovaHud", "sessoes.txt");
        CultureInfo c = CultureInfo.InvariantCulture;
        try
        {
            if (!File.Exists(file)) return last;
            foreach (string line in Store.Shared(file).Split('\n'))
            {
                string[] p = line.Split('\t');
                if (p.Length < 8 || !DateTime.TryParse(p[0], c, out var start)) continue;
                last.TryAdd(Plain(p[2]), new NovaSession(start, double.Parse(p[4], c), double.Parse(p[5], c), double.Parse(p[6], c), int.Parse(p[7], c)));
            }
        }
        catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException) { Store.Log("NovaHud", e); }
        return last;
    }
}
