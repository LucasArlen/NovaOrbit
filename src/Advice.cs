using System.Diagnostics;
using Avalonia;
using Avalonia.Media;
using Microsoft.Win32;

namespace NovaLauncher;

// Recomendações: só o que afeta o Nova. Ele confere, explica e abre o lugar certo; quem muda é a pessoa.
public sealed record Advice(string Id, string Name, string Why, string State, bool Ok, string Verb, Action<Shell> Do)
{
    public static List<Advice> All()
    {
        Look k = Store.All.Look;
        bool home = k.Quick is 0 or 1;
        var all = new List<Advice>();
        if (SteamHome() is { } on)
            all.Add(new("steam", $"{Keys.Guide} na Steam", $"O {Keys.Guide.ToLower().Replace("xbox", "Xbox").Replace("ps", "PS")} abre o menu rápido do Nova. Na Steam, em Configurações, Controle, desligue o foco pelo botão guia; senão, ela abre junto.",
                !on ? "Tudo certo" : home ? "Desligar" : "Não precisa", !on || !home, "Abrir na Steam", s => s.Browse("steam://open/settings/controller")));
        bool bar = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\GameBar", "UseNexusForGameBarEnabled", 1) is not 0;
        all.Add(new("barra", $"{Keys.Guide} na Game Bar", "O mesmo vale para a barra do Windows. Desligue a opção de abrir a Game Bar com o botão do controle.",
            !bar ? "Tudo certo" : home ? "Desligar" : "Não precisa", !bar || !home, "Abrir no Windows", s => s.Browse("ms-settings:gaming-gamebar")));
        if (k.Quick != 3)
            all.Add(new("online", "Jogos online", "Com o menu aberto, o Nova pausa o jogo. Numa partida online, isso pode derrubar você: antes de jogar, mude para Continua.",
                k.Pause ? "Pausa" : "Continua", true, k.Pause ? "Mudar para Continua" : "Mudar para Pausa", _ => { Store.All.Look.Pause = !Store.All.Look.Pause; Store.Save(); }));
        all.Add(new("hud", "FPS durante o jogo", "O NovaHud, da mesma família, mostra o FPS por cima do jogo sem injetar nada nele. Com ele, a Órbita também conta como foi a última partida.",
            Skin.HasHud ? "Tudo certo" : "Opcional", true, "Ver o NovaHud", s => s.Browse("https://github.com/LucasArlen/NovaHud/releases/latest")));
        bool key = SteamGrid.Key != null;
        all.Add(new("chave", "Mais capas e logos", "Com uma chave gratuita do SteamGridDB, entram as artes da comunidade. Depois de copiar a chave, abra as Opções de um jogo, Personalizar imagens.",
            key ? "Tudo certo" : "Opcional", true, "Ver o site", s => s.Browse("https://www.steamgriddb.com/profile/preferences")));
        return all;
    }

    // A opção "o botão guia traz a Steam para a frente", da conta em uso. Sem a linha, vale o padrão dela: ligada. Sem Steam, nada a dizer.
    static bool? SteamHome()
    {
        const string hive = @"HKEY_CURRENT_USER\Software\Valve\Steam";
        if (Registry.GetValue(hive, "SteamPath", null) is not string root || !Directory.Exists(Path.Combine(root, "userdata"))) return null;
        try
        {
            string users = Path.Combine(root, "userdata");
            string? file = Registry.GetValue(hive + @"\ActiveProcess", "ActiveUser", 0) is int id && id != 0 ? Path.Combine(users, ((uint)id).ToString(), "config", "localconfig.vdf") : null;
            if (!File.Exists(file)) file = Directory.GetDirectories(users).Select(u => Path.Combine(u, "config", "localconfig.vdf")).Where(File.Exists).MaxBy(File.GetLastWriteTimeUtc);
            if (file == null) return true;
            string s = Store.Shared(file);
            int at = s.IndexOf("\"Controller_CheckGuideButton\"", StringComparison.OrdinalIgnoreCase);
            return at < 0 || !s.AsSpan(at + 29, Math.Min(12, s.Length - at - 29)).Contains("\"0\"", StringComparison.Ordinal);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }
}

public abstract partial class View
{
    bool _reading; int _tip;
    static List<Advice> _advice = [];
    static List<string> Skipped => Store.All.Look.Skipped;
    static List<Advice> Advices => _advice.Where(a => !Skipped.Contains(a.Id)).ToList();
    static int Pending => Advices.Count(a => !a.Ok);

    // Conferir lê arquivos: fica numa linha à parte. De volta ao Nova depois de mudar algo, confere outra vez.
    public async void Check() { if (!Styling) return; _advice = await Task.Run(Advice.All); Kick(); }

    public static void Pretend() => _advice = _advice.Select(a => a.Id is "steam" or "barra" ? a with { Ok = false, State = "Desligar" } : a.Id is "hud" or "chave" ? a with { State = "Opcional" } : a).ToList(); // para a prova

    void ReadDo(Act a)
    {
        var all = Advices;
        int n = all.Count + (Skipped.Count > 0 ? 1 : 0);
        if (n > 0) _tip = Math.Clamp(_tip, 0, n - 1);
        if (a == Act.Back) _reading = false;
        else if (n == 0) return;
        else if (a is Act.Up or Act.Down) _tip = (_tip + (a == Act.Up ? n - 1 : 1)) % n;
        else if (a == Act.Play) { if (_tip < all.Count) all[_tip].Do(Shell); else Skipped.Clear(); Store.Save(); Check(); }
        else if (a == Act.Favorite && _tip < all.Count) { Skipped.Add(all[_tip].Id); Store.Save(); }
    }

    void ReadPanel(DrawingContext c, Point m, double s)
    {
        var all = Advices;
        double wide = 404 * s, x = m.X - 372 * s, step = 41 * s, top = m.Y - 150 * s;
        c.DrawText(Text("Recomendações", 22 * s, Ink, 600), new Point(x + 14 * s, top - 42 * s));
        int n = all.Count + (Skipped.Count > 0 ? 1 : 0);
        _tip = Math.Clamp(_tip, 0, Math.Max(0, n - 1));
        for (int i = 0; i < n; i++)
        {
            int at = i;
            bool on = i == _tip;
            var box = new Rect(x, top + i * step, wide, 36 * s);
            if (on) Choice(c, box, s);
            var a = i < all.Count ? all[i] : null;
            var name = Text(a?.Name ?? $"Mostrar as ocultas ({Skipped.Count})", 14.5 * s, on ? Ink : Soft, on ? 600 : 400);
            c.DrawText(name, new Point(x + 14 * s, box.Center.Y - name.Height / 2));
            if (a != null)
            {
                var state = Text(a.State, 14 * s, a.Ok ? Soft : Gold, a.Ok ? 400 : 600);
                c.DrawText(state, new Point(box.Right - 14 * s - state.Width, box.Center.Y - state.Height / 2));
            }
            _options.Add((box, () => { if (_tip == at) StyleDo(Act.Play); else _tip = at; }));
        }
        var pick = _tip < all.Count ? all[_tip] : null;
        if (pick != null) c.DrawText(Block(pick.Why, 13.5 * s, wide - 24 * s, 4, false, 400, Soft), new Point(x + 14 * s, top + 5 * step + 6 * s));
        double low = m.Y + 152 * s, f = 13.5 * s;
        if (Console)
        {
            double hx = Hint(c, x + 14 * s, low, f, "A", pick?.Verb ?? "Mostrar");
            if (pick != null) hx = Hint(c, hx, low, f, "X", "Ocultar");
            Hint(c, hx, low, f, "B", "Voltar");
            return;
        }
        double tx = x + 14 * s;
        foreach (var (word, act) in new[] { (pick?.Verb ?? "Mostrar", Act.Play), (pick != null ? "Ocultar" : "", Act.Favorite), ("Voltar", Act.Back) })
        {
            if (word == "") continue;
            var t = Text(word, 15 * s, act == Act.Play ? Ink : Soft, act == Act.Play ? 600 : 400);
            c.DrawText(t, new Point(tx, low));
            _options.Add((new Rect(tx - 8 * s, low - 8 * s, t.Width + 16 * s, 36 * s), () => StyleDo(act)));
            tx += t.Width + 28 * s;
        }
    }
}
