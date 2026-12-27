using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Themes.Simple;
using Avalonia.Threading;

namespace NovaLauncher;

static class Program
{
    public static string[] Args = [];
    public static EventWaitHandle Show = null!;

    [STAThread]
    static void Main(string[] args)
    {
        Args = args;
        if (args is ["--lista", var to])
        {
            var all = Library.Load();
            File.WriteAllLines(to, all.GroupBy(g => g.Source.Name).Select(g => $"{g.Key}: {g.Count()}").Concat(all.Where(g => g.Source is not Steam).Select(g => $"{g.Key} | {g.Name} | {g.Launch} | {string.Join(" ; ", g.Folders)} | icone {Path.GetFileName(g.Icon)} | capa {g.Cover != null}")));
            return;
        }
        if (args is ["--sons", var folder])
        {
            // Para conferir os sons sem abrir a janela.
            foreach (Tone t in Enum.GetValues<Tone>()) File.WriteAllBytes(Path.Combine(folder, t + ".pcm"), System.Runtime.InteropServices.MemoryMarshal.AsBytes(Sound.Make(t, 1).AsSpan()).ToArray());
            File.WriteAllBytes(Path.Combine(folder, "musica.pcm"), System.Runtime.InteropServices.MemoryMarshal.AsBytes(Music.Unpack().AsSpan()).ToArray());
            return;
        }
        if (args is ["--tocar", var report])
        {
            // Prova da música sem abrir a janela.
            var me = Process.GetCurrentProcess(); var o = new List<string>();
            void Step(string what, int level, int ms)
            {
                Music.Set(level); Thread.Sleep(ms / 2); me.Refresh(); var cpu = me.TotalProcessorTime; double at = Music.At; Thread.Sleep(ms / 2); me.Refresh();
                o.Add($"{what,-10} posicao {Music.At:0.0} s, andou {Music.At - at:0.0} s em {ms / 2000.0:0.0} s, CPU {(me.TotalProcessorTime - cpu).TotalMilliseconds / (ms / 2) * 100:0.0}%, memoria privada {me.PrivateMemorySize64 / 1048576} MB");
            }
            Step("tocando", 2, 6000); Step("parada", 0, 4000); Step("de volta", 2, 3000); Step("parada", 0, 2000);
            File.WriteAllLines(report, o);
            return;
        }
        // Controles de PlayStation: relatos montados à mão, em cada ligação, até o comando que chega ao Nova.
        if (args is ["--controles"])
        {
            var w = System.Diagnostics.Stopwatch.StartNew(); int listed = Sony.Listed; Rehearsal.Did($"aparelhos no PC: {(listed > 0 ? "sim" : "nao")}, controles PlayStation: {Sony.Known}, busca abaixo de 20 ms: {w.ElapsedMilliseconds < 20}");
            foreach (var (path, is_) in new[] { (@"\\?\HID#VID_054C&PID_0CE6&MI_03#7&1", 5), (@"\\?\HID#{00001124-0000-1000-8000-00805f9b34fb}_VID&0002054c_PID&0df2#8&1", 5), (@"\\?\HID#{00001124-0000-1000-8000-00805f9b34fb}_VID&0002054c_PID&09cc#8&1", 4), (@"\\?\HID#VID_054C&PID_05C4#6", 4), (@"\\?\HID#VID_054C&PID_0D5E&MI_03&Col01#7", 0), (@"\\?\HID#VID_045E&PID_028E&IG_00#7", 0) }) Rehearsal.Did($"modelo {Sony.Which(path)} certo={Sony.Which(path) == is_}");
            foreach (var (model, kind, id, len, at, wireless) in new[] { ("DualSense cabo", 5, 1, 64, 1, false), ("DualSense Bluetooth", 5, 0x31, 78, 2, true), ("DualSense Bluetooth curto", 5, 1, 10, 1, true), ("DualShock 4 cabo", 4, 1, 64, 1, false), ("DualShock 4 Bluetooth", 4, 0x11, 78, 3, true), ("DualShock 4 Bluetooth curto", 4, 1, 10, 1, true) })
            {
                var u = new Sony.Unit { Path = model, Kind = kind }; Sony.Rehearse(u);
                bool full = kind == 5 && len > 10; int press = at + (full ? 7 : 4), pull = at + (full ? 4 : 7), cell = at + (kind == 5 ? 52 : 29);
                byte[] Rest() { var d = new byte[len]; d[0] = (byte)id; for (int i = 0; i < 4; i++) d[at + i] = 128; d[press] = 8; if (len > cell) d[cell] = 7; return d; }
                void Send(Action<byte[]> set) { var d = Rest(); set(d); Sony.Feed(u, d, wireless); }
                var reader = new Pad.Reader(); Send(_ => { }); reader.Read();
                var o = new List<string>();
                foreach (var (what, set) in new (string, Action<byte[]>)[] { ("X", d => d[press] |= 0x20), ("O", d => d[press] |= 0x40), ("cima", d => d[press] = 0), ("direita", d => d[press] = 2), ("baixo", d => d[press] = 4), ("esquerda", d => d[press] = 6), ("alavanca cima", d => d[at + 1] = 0), ("alavanca baixo", d => d[at + 1] = 255), ("alavanca esq", d => d[at] = 0), ("alavanca dir", d => d[at] = 255), ("L2", d => d[pull] = 255), ("R2", d => d[pull + 1] = 255), ("PS", d => d[press + 2] = 1), ("Create+Options", d => d[press + 1] = 0x30), ("touchpad", d => d[press + 2] = 2) })
                { Send(set); o.Add(what + "=" + string.Join("+", reader.Read())); Send(_ => { }); reader.Read(); }
                Send(d => { d[press] = 0x98; d[press + 1] = 0xF3; });
                Rehearsal.Did($"{model}: {string.Join(" ", o)} | todos=0x{u.Buttons:X} ({(u.Buttons == 0xC3F0 - 0 ? "certo" : "conferir")}) bateria={u.Charge} fio={u.Wired} tipo={Pad.Kind} nomes={Keys.Name("A")}{Keys.Name("B")}{Keys.Name("X")}{Keys.Name("Y")} {Keys.Name("LB  RB")} {Keys.Guide} {Keys.Both} {Pad.Battery()?.Text}");
            }
            var hold = new Pad.Hold(); var z = new Sony.Unit { Path = "z", Kind = 5 }; Sony.Rehearse(z);
            hold.Read(true); hold.Read(true); z.Buttons = 0x400; Rehearsal.Did("no jogo, PS: " + hold.Read(true)); z.Buttons = 0; hold.Read(true);
            z.Buttons = 0x30; hold.Read(true); Thread.Sleep(80); z.Buttons = 0; Rehearsal.Did("no jogo, toque nos dois: " + hold.Read(true));
            z.Buttons = 0x30; hold.Read(true); Thread.Sleep(2100); Rehearsal.Did("no jogo, segurar os dois: " + hold.Read(true));
            Sony.Rehearse(null); Rehearsal.Did("desligado: " + hold.Read(true));
            return;
        }
        // Launchers no meio do caminho, com janelas de mentira e o relógio adiantado.
        if (args is ["--launchers"])
        {
            const string root = @"D:\Jogos\Jogo\";
            void Case(string title, params (int From, int To, string Exe, double Area, int W, int H)[] all)
            {
                Rehearsal.Did("== " + title);
                var watch = new GameWatch([root], _ => { }); string was = "";
                for (int s = 0; s <= 80; s++)
                {
                    var now = all.Select((a, i) => (a, i)).Where(x => s >= x.a.From && s < x.a.To).Select(x => new Win.Info(0x7000000 + x.i, 0, x.a.Exe, x.a.Area, x.a.W, x.a.H, false, true, 0)).ToList();
                    IntPtr got = watch.Look(now, 1_000_000 + s * 1000); if (got != 0) watch.Given = got; else watch.Given = 0;
                    string name(IntPtr h) => h == 0 ? "-" : Path.GetFileName(all[(int)(h - 0x7000000)].Exe);
                    string line = $"tela={name(got)} pergunta={name(watch.Asking)} entre={watch.Between} cedo={watch.Early}";
                    if (line != was) Rehearsal.Did($"{s,3}s {line}"); was = line;
                }
            }
            Case("Cyberpunk: REDlauncher fora da pasta", (3, 30, @"C:\Users\x\AppData\Local\Programs\CD Projekt Red\REDlauncher\REDlauncher.exe", 0.25, 1280, 720), (33, 99, root + @"bin\x64\Cyberpunk2077.exe", 1, 3440, 1440));
            Case("Rockstar", (4, 22, @"C:\Program Files\Rockstar Games\Launcher\Launcher.exe", 0.2, 1100, 700), (30, 99, root + "GTA5.exe", 1, 3440, 1440));
            Case("Ubisoft Connect e a janela dele por cima", (2, 70, @"C:\Program Files (x86)\Ubisoft\Ubisoft Game Launcher\upc.exe", 0.22, 1200, 750), (20, 99, root + "ACShadows.exe", 1, 3440, 1440));
            Case("Launcher na pasta do jogo (2K)", (3, 25, root + "LauncherPatcher.exe", 0.2, 1200, 720), (28, 99, root + "Civ7.exe", 1, 3440, 1440));
            Case("Launcher grande numa tela 1080p", (3, 25, root + "LariLauncher.exe", 0.46, 1200, 800), (28, 99, root + "bg3.exe", 1, 1920, 1080));
            Case("Sem launcher", (4, 99, root + "jogo.exe", 1, 1920, 1080));
            return;
        }
        if (args is ["--relido"]) { Rehearsal.Did("antes " + Store.All.Look.Wear); Thread.Sleep(1500); Store.Fresh(); Rehearsal.Did("depois " + Store.All.Look.Wear); return; }
        if (args is ["--pele", var game]) { var k = Skin.Pick(0, new(1, 2, 3), game == "-" ? null : game); Rehearsal.Did($"hud={Skin.HasHud} jogo={game}: {Skin.Names[k.Kind]} cor={k.Accent} fonte={k.Font} letra={k.Face(400)?.FamilyName}"); return; }
        // Pausa um programa de teste por 2 s; "morre" encerra sem soltar, para provar que o Windows solta sozinho.
        if (args is ["--pausa", var target, var end, .. var secs]) { var held = Pause.Of(int.Parse(target)); Rehearsal.Did(held == null ? "nao pausou" : "pausou"); Thread.Sleep(secs.Length > 0 ? int.Parse(secs[0]) * 1000 : 2000); if (end == "morre") System.Diagnostics.Process.GetCurrentProcess().Kill(); Pad.Idle(600); held?.Dispose(); return; }
        if (args is ["--guarda", var where]) { var w = System.Diagnostics.Stopwatch.StartNew(); Rehearsal.Did($"{Pause.Guarded([where])} em {w.ElapsedMilliseconds} ms: {where}"); return; }
        // Quanto o menu pesa no acompanhante: antes, aberto e depois de fechado.
        if (args is ["--peso", var heavy, var image])
        {
            var o = new List<string>(); using var me = System.Diagnostics.Process.GetCurrentProcess();
            void Say(string s) { me.Refresh(); o.Add($"{s,-10} em uso {me.WorkingSet64 / 1048576} MB, reservada {me.PrivateMemorySize64 / 1048576} MB"); }
            Say("antes");
            for (int i = 0; i < 4; i++)
            {
                var q = new Quick(new Quick.Scene { Screen = new Win.Area(-9000, -9000, 3440, 1440), Silent = true, Game = "Jogo", InGame = true, Art = image, Played = () => "", Done = _ => { } });
                Thread.Sleep(1500); if (i is 0 or 3) Say("aberto"); q.Leave(); Thread.Sleep(1800); Say("fechado " + (i + 1));
            }
            File.WriteAllLines(heavy, o); return;
        }
        if (args is ["--barra", var pics, ..])
        {
            if (Program.After("--peles") is { } art)
            {
                for (int i = 0; i <= 6; i++)
                {
                    Quick.Photo($"{pics}p{i}a.png", new Win.Area(0, 0, 3440, 1440), "Hollow Knight: Silksong", true, "", 0, art, wear: i);
                    Quick.Photo($"{pics}p{i}b.png", new Win.Area(0, 0, 3440, 1440), "Hollow Knight: Silksong", true, "", 2, art, wear: i);
                    Quick.Photo($"{pics}p{i}c.png", new Win.Area(0, 0, 1280, 800), i % 2 == 0 ? "龍が如く 極" : "Ведьмак 3", true, i < 4 ? "" : "encerrar", 1, art, wear: i);
                }
                return;
            }
            // Fotos de cada estado do menu rápido, sem abrir janela.
            var wide = new Win.Area(0, 0, 3440, 1440); var hd = new Win.Area(0, 0, 1280, 800);
            string? hero = Program.After("--arte"), cover = Program.After("--capa"); const string cd = "Crimson Desert Enhanced";
            Quick.Photo(pics + "1.png", wide, cd, true, "", 0, hero); Quick.Photo(pics + "2.png", wide, cd, true, "", 2, hero);
            Quick.Photo(pics + "3.png", wide, cd, true, "", 3, hero); Quick.Photo(pics + "4.png", wide, cd, true, "encerrar", 0, hero);
            Quick.Photo(pics + "5.png", wide, null, false, "energia", 1, cover); Quick.Photo(pics + "6.png", hd, "Um jogo de nome bem comprido para ver", true, "desligar", 1, cover);
            Quick.Photo(pics + "7.png", hd, null, false, "", 2, null); Quick.Photo(pics + "8.png", wide, cd, true, "encerrar", 1, hero, 1, true); Quick.Photo(pics + "9.png", wide, cd, true, "", 0, hero, 0.45);
            return;
        }
        if (args is ["--agente", var key, var minutes, var mode, .. var name]) { Agent.Run(key, int.TryParse(minutes, out int m) ? m : 0, mode == "--console", name.FirstOrDefault() ?? "Jogo", name.ElementAtOrDefault(1)); return; }
        // Uma janela só: abrir de novo traz a que já existe para a frente.
        Show = new EventWaitHandle(false, EventResetMode.AutoReset, Agent.ShowEvent);
        using var one = new Mutex(true, Agent.UiMutex, out bool first);
        if (!first)
        {
            // Na troca de versão, espera a antiga fechar.
            if (!args.Contains("--troca")) { Show.Set(); return; }
            try { if (!one.WaitOne(8000)) return; } catch (AbandonedMutexException) { }
        }
        try { AppBuilder.Configure<App>().UsePlatformDetect().With(new SkiaOptions { MaxGpuResourceSizeBytes = 96_000_000 }).StartWithClassicDesktopLifetime(args); }
        catch (Exception e) { Store.Log("interface", e); throw; }
    }
    public static string? After(string name) { int i = Array.IndexOf(Args, name); return i >= 0 && i + 1 < Args.Length ? Args[i + 1] : null; }
}

class App : Application
{
    public override void Initialize() { Styles.Add(new SimpleTheme()); RequestedThemeVariant = ThemeVariant.Dark; }
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d) d.MainWindow = new Shell();
        base.OnFrameworkInitializationCompleted();
    }
}

public partial class Shell : Window
{
    public List<Game> Games = [];
    public bool Ready;
    public bool ByPad; // o comando atual veio do controle
    readonly Orbit _orbit;
    Panels Open => (Panels)Now;
    readonly Shelf _shelf;
    readonly Pad _pad;
    readonly bool _dev = Program.Args.Any(a => a is "--foto" or "--medir");
    bool _console, _away;
    View Now => (View)Content!;

    public Shell()
    {
        Title = "NovaLauncher " + typeof(Shell).Assembly.GetName().Version?.ToString(3);
        Width = 1500; Height = 900; MinWidth = 900; MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.Parse("#0B0C0D"));
        using (var icon = typeof(Shell).Assembly.GetManifestResourceStream("icone")!) Icon = new WindowIcon(icon);
        _orbit = new Orbit { Shell = this };
        _shelf = new Shelf { Shell = this };
        // Para fotografar em qualquer tamanho sem ocupar a tela de quem está usando o PC.
        if (Program.After("--fora")?.Split('x') is [var fw, var fh])
        {
            _away = true;
            (Width, Height) = (int.Parse(fw), int.Parse(fh)); MinWidth = MinHeight = 0;
            WindowDecorations = WindowDecorations.None; ShowActivated = ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.Manual; Position = new PixelPoint(-9000, -9000);
            // Ao mostrar a janela, o Windows traz para a tela o que está fora dela. Aqui, todo lugar pedido vai 9000 para a esquerda.
            Win32Properties.AddWndProcHookCallback(this, Outside);
        }
        _loading = Load();
        Mode(Program.Args.Contains("--console") || !Program.Args.Contains("--desktop") && Store.All.Console, false);
        if (Program.After("--volta") is { } key)
        {
            _returning = key;
            if (_console) { Waiting = true; _orbit.Shut(); Shine(); }
            if (Program.Args.Contains("--quieto")) { ShowActivated = false; WindowState = WindowState.Minimized; }
            Opened += (_, _) => Arrive();
        }
        // Junto com o Windows, minimizado: só aparece quando chamado.
        if (Program.Args.Contains("--inicio") && Program.Args.Contains("--quieto")) { ShowActivated = false; WindowState = WindowState.Minimized; }
        // Quem volta da barra de tarefas no console volta em tela cheia.
        PropertyChanged += (_, e) => { if (e.Property == WindowStateProperty && _console && !_away && WindowState == WindowState.Normal) WindowState = WindowState.FullScreen; };
        // Chamado de dentro de um jogo: ele continua aberto por baixo.
        if (Program.Args.Contains("--jogando")) Opened += async (_, _) => await Above();
        _pad = new Pad(a => Dispatcher.UIThread.Post(() => { Unseen(); ByPad = _padded = true; Send(a); ByPad = false; }, DispatcherPriority.Input));
        _pad.Mine = () => _away ? Pad.Faking : _quick is not { Open: true } && (Waiting || Win.FrontPid() == Environment.ProcessId);
        Pad.Changed = () => Dispatcher.UIThread.Post(() => Now?.Kick());
        _pad.Start();
        // O mouse some com o controle e volta quando é mexido de verdade. O console já começa sem ele.
        _seen = !_console;
        AddHandler(PointerMovedEvent, (_, e) =>
        {
            Point p = e.GetPosition(this);
            if (!_seen && (_spot is not { } from || Math.Abs(p.X - from.X) + Math.Abs(p.Y - from.Y) < 4)) { _spot ??= p; return; }
            _spot = p; _seen = true; Aim();
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
        Activated += (_, _) => { Tune(); Now.Check(); };
        Deactivated += (_, _) => Tune();
        Activated += (_, _) => { if (!Updated()) { _pad.Active.Set(); Playing(); if (Environment.TickCount64 - _read > 5000) Renew(false); } };
        Deactivated += (_, _) => { if (!Waiting || _hidden) _pad.Active.Reset(); };
        // O relógio da Órbita: um desenho por minuto, só com ela na tela.
        int minute = DateTime.Now.Minute;
        DispatcherTimer.Run(() =>
        {
            if (minute != DateTime.Now.Minute) { minute = DateTime.Now.Minute; if (Now == _orbit && WindowState != WindowState.Minimized) Now.Kick(); }
            if (IsActive && Environment.TickCount64 - _read > 60_000) Renew(false);
            return true;
        }, TimeSpan.FromSeconds(2));
        KeyDown += Key;
        TextInput += (_, e) => { if (!Now.Styling && e.Text is { Length: > 0 } s && !char.IsControl(s[0])) Now.Typed(s); };
        new Thread(() =>
        {
            WaitHandle[] calls = [Program.Show, new EventWaitHandle(false, EventResetMode.AutoReset, Agent.EndedEvent), new EventWaitHandle(false, EventResetMode.AutoReset, Agent.ResumedEvent)];
            Action[] answers = [Front, Ended, Resumed];
            while (true) { int i = WaitHandle.WaitAny(calls); Dispatcher.UIThread.Post(answers[i]); }
        }) { IsBackground = true }.Start();
    }

    // Chamada pelo menu, com o jogo por baixo: primeiro se desenha, depois toma a frente, e só então o menu sai.
    async Task Above()
    {
        IntPtr self = TryGetPlatformHandle()?.Handle ?? 0;
        var drawn = new TaskCompletionSource();
        RequestAnimationFrame(_ => RequestAnimationFrame(_ => drawn.TrySetResult()));
        await Task.WhenAny(drawn.Task, Task.Delay(1500));
        await Task.WhenAny(_loading, Task.Delay(1500));
        Win.Focus(self); Activate();
        using (var here = new EventWaitHandle(false, EventResetMode.AutoReset, Agent.OrbitEvent)) here.Set();
        for (int i = 0; i < 25 && !Closed_; i++) { await Task.Delay(80); if (Win.FrontPid() != Environment.ProcessId) { Win.Focus(self); Activate(); } else if (i > 8) break; }
    }

    // --- voltar do jogo ---
    string? _returning;
    readonly Task _loading;
    // Com a tela parada por alguns segundos, devolve ao Windows o que só servia para carregar e animar.
    int _still;
    public async void Rest()
    {
        Aim();
        int me = ++_still;
        await Task.Delay(2500);
        if (me != _still || Waiting) return;
        await Task.Run(() => GC.Collect(2, GCCollectionMode.Aggressive, true, true));
    }
    public string Toast { get; private set; } = "";
    int _toast;

    // A tela veio coberta pelo acompanhante. Só depois do primeiro desenho ele descobre, já com o Nova na frente.
    async void Arrive()
    {
        IntPtr self = TryGetPlatformHandle()?.Handle ?? 0;
        var drawn = new TaskCompletionSource();
        RequestAnimationFrame(_ => RequestAnimationFrame(_ => drawn.TrySetResult()));
        await Task.WhenAny(drawn.Task, Task.Delay(1500));
        bool quiet = Program.Args.Contains("--quieto");
        if (!quiet) { Win.Focus(self); Activate(); }
        await Task.Delay(60);
        using (var here = new EventWaitHandle(false, EventResetMode.AutoReset, Agent.ArrivedEvent)) here.Set();
        // O jogo pode ainda estar segurando a frente enquanto termina de fechar.
        for (int i = 0; i < 25 && !quiet && _returning != null | !IsActive; i++) { await Task.Delay(120); if (!IsActive && !Closed_) Win.Focus(self); else if (IsActive && i > 4) break; }
        await _loading;
        await Task.Delay(1200);
        if (_returning is not { } key) return;
        if (Waiting && Games.Exists(g => g.Key == key)) Say("Fechando o jogo", true);
        // O jogo saiu da tela, mas não termina de fechar: não prende a pessoa no eclipse.
        await Task.Delay(9000);
        if (_returning != null && Waiting) { _orbit.Home(key); Waiting = false; Now.Kick(); }
    }
    bool Closed_;
    protected override void OnClosed(EventArgs e) { Closed_ = true; base.OnClosed(e); }

    // A partida foi anotada: atualiza a lista e abre o anel com o jogo no centro.
    async void Ended()
    {
        bool back = _returning != null, asked = _asked >= 0;
        _asked = -1;
        if (Waiting && !back) return;
        _returning = null;
        await _loading;
        var last = await Task.Run(() => Store.Sessions().LastOrDefault());
        if (last == null) { if (back) Cancel(); return; }
        await Load(last.Game);
        if (Waiting && !back) return;
        _orbit.Home(last.Game);
        if (back) { Status = last.Seconds < 20 ? "" : "Você jogou " + View.Length(last.Seconds); Asks = []; Waiting = false; }
        if (last.Seconds < 20 && asked) Tell("Jogo fechado", 5);
        else if (last.Seconds < 20) Tell("O jogo fechou logo depois de abrir", 12, last.Game);
        else Tell("Você jogou " + View.Length(last.Seconds), 7);
    }

    // O jogo se reiniciou sozinho: devolve a tela a ele, a não ser que a pessoa já esteja abrindo outra coisa.
    void Resumed() { if (!Waiting || _returning != null) Close(); }

    public void Notice(string s) => Tell(s, 5);
    async void Tell(string s, int seconds, string retry = "")
    {
        int me = ++_toast;
        Toast = s; Retry = retry; Now.Kick();
        await Task.Delay(seconds * 1000);
        if (me == _toast) { Toast = Retry = ""; Now.Kick(); }
    }

    void Front() { if (Waiting || Updated()) return; if (WindowState == WindowState.Minimized) WindowState = _console ? WindowState.FullScreen : WindowState.Normal; Activate(); }

    // Lê a biblioteca numa linha à parte: a janela não espera.
    // Jogos instalados ou removidos com o Nova aberto. Sozinho, confere ao voltar para a janela e a cada minuto com ela na frente.
    long _read = Environment.TickCount64;
    bool _reading;
    public async void Renew(bool asked)
    {
        if (_reading || !Ready || Waiting || _dev && !asked || !asked && (Open.Paneled || Now.Styling)) return;
        _reading = true;
        try
        {
            var was = Games;
            var all = await Task.Run(Library.Load);
            _read = Environment.TickCount64;
            // Enquanto lia, um jogo pode ter sido aberto ou a lista já ter mudado: fica para a próxima.
            if (Waiting || was != Games) return;
            static string Mark(List<Game> l) => string.Join("\n", l.Select(g => $"{g.Key}|{g.Name}|{g.Installed}|{g.Minutes}|{g.LastPlayed}|{g.Hidden}"));
            var had = was.Where(g => g.Installed).Select(g => g.Key).ToHashSet();
            var fresh = all.Where(g => g.Installed && !had.Contains(g.Key)).ToList();
            if (Mark(was) != Mark(all))
            {
                foreach (Game g in all) g.Playing = was.Exists(o => o.Playing && o.Key == g.Key);
                Games = all;
                _orbit.Refresh(); _shelf.Refresh();
                Playing();
                if (!_dev) _ = Fetch(all, fresh);
            }
            if (fresh.Count == 1) Tell(fresh[0].Name + " está pronto para jogar", 8);
            else if (fresh.Count > 1) Tell(fresh.Count + " jogos novos na biblioteca", 8);
            else if (asked) Tell("A biblioteca está em dia", 5);
        }
        catch (Exception e) { Store.Log("atualizar", e); }
        finally { _reading = false; }
    }
    async Task Fetch(List<Game> all, List<Game> fresh)
    {
        void Arrived() => Dispatcher.UIThread.Post(() => { Open.Reshow(); Now.Kick(); });
        if (await Task.Run(() => Covers.Fetch(all))) { Art.Forget(); Arrived(); }
        if (fresh.Count == 0) return;
        await Task.Run(async () => { if (Store.All.Look.Sharp > 0) await Covers.Sharp(fresh, Arrived); await Covers.Extras(fresh, Arrived); });
    }

    async Task Load(string? select = null)
    {
        Games = await Task.Run(Library.Load);
        _read = Environment.TickCount64;
        bool first = !Ready;
        Ready = true;
        _orbit.Refresh(); _shelf.Refresh();
        // Voltando de um jogo: a tela já amanhece com a arte dele.
        if (first && Program.After("--volta") is { } home) _orbit.Home(home);
        if (select != null) _shelf.Select(Games.Find(g => g.Key == select));
        if (first && Program.After("--jogando") is { } on) { _orbit.Home(on); if (!_console) _shelf.Select(Games.Find(g => g.Key == on)); }
        Playing();
        if (first) Arguments();
        if (!_dev && await Task.Run(() => Covers.Fetch(Games))) { Art.Forget(); _orbit.Kick(); _shelf.Kick(); }
        if (!_dev && first) _ = Task.Run(async () =>
        {
            void Arrived() => Dispatcher.UIThread.Post(() => { Open.Reshow(); Now.Kick(); });
            if (Store.All.Look.Sharp > 0) { _sharped = true; await Covers.Sharp(Games, Arrived); }
            await Covers.Extras(Games, Arrived);
        });
    }

    void Arguments()
    {
        if (Program.After("--medir") is { } f) _ = Measure(f);
        if (Program.After("--foto") is { } p) _ = Photo(p);
        if (Program.After("--jogar") is { } key && Games.Find(g => g.Key == key) is { } game) Play(game);
    }

    // --- mouse ---
    bool _seen; Point? _spot;
    public bool Seen => _seen;
    void Unseen() { if (!_seen) return; _seen = false; Aim(); }
    void Aim()
    {
        if (Content is not View v) return;
        double k = _console ? Math.Clamp(Bounds.Height / 1080, 1, 2) : 1;
        var c = !_seen || _waiting && Asks.Length == 0 ? Pointer.None : Pointer.Get(View.Settled, RenderScaling * k, _spot is { } p && v.Over(p));
        if (Cursor != c) Cursor = c;
    }
    public bool Console => _console;
    public void Mode(bool console, bool save = true)
    {
        if (Content is View) { Now.Shutter(); Open.CloseImages(); }
        if (console && !_console) Note();
        _console = console;
        _shelf.Console = console;
        Content = console ? _orbit : _shelf;
        WindowState = console && !_away ? WindowState.FullScreen : WindowState.Normal;
        if (!console) Place();
        if (save && !_dev) { Store.All.Console = console; Store.Save(); }
    }

    static nint Outside(nint h, uint m, nint w, nint l, ref bool handled)
    {
        const int X = 16, Flags = 32; // WINDOWPOS em 64 bits
        if (m == 0x46 && (System.Runtime.InteropServices.Marshal.ReadInt32(l, Flags) & 2) == 0 && System.Runtime.InteropServices.Marshal.ReadInt32(l, X) is var x and > -5000)
            System.Runtime.InteropServices.Marshal.WriteInt32(l, X, x - 9000);
        return 0;
    }

    // --- a janela do desktop, no tamanho e no lugar em que ficou ---
    (PixelPoint At, double W, double H)? _frame;
    bool _placed, _wide;
    bool Fixed => _away && !Program.Args.Contains("--janela") || _dev;
    // Só vale o tamanho dela solta: cheia ou minimizada, fica o de antes.
    void Track() { if (Content is View && !_console && WindowState != WindowState.Minimized) { _wide = WindowState == WindowState.Maximized; if (WindowState == WindowState.Normal && Width > 0) _frame = (Position, Width, Height); } }
    void Note()
    {
        if (Fixed || !_placed) return;
        Track();
        if (_frame is { } f) { Store.All.Frame = FormattableString.Invariant($"{f.At.X},{f.At.Y},{f.W:0},{f.H:0},{(_wide ? 1 : 0)}"); Store.Save(); }
    }
    void Place()
    {
        if (_placed || Fixed) return;
        _placed = true;
        PositionChanged += (_, _) => Dispatcher.UIThread.Post(Track);
        SizeChanged += (_, _) => Dispatcher.UIThread.Post(Track);
        var v = Store.All.Frame?.Split(',').Select(p => int.TryParse(p, out int n) ? n : -1).ToArray();
        if (v is not { Length: 5 } || v[2] < MinWidth || v[3] < MinHeight) return;
        var at = new PixelPoint(v[0], v[1]);
        // O monitor pode ter mudado: a barra de título precisa estar ao alcance.
        bool near = Screens.All.Any(m => m.WorkingArea.Contains(new PixelPoint(at.X + (int)(v[2] * m.Scaling / 2), at.Y + (int)(16 * m.Scaling))));
        (Width, Height) = (v[2], v[3]);
        if (near) { WindowStartupLocation = WindowStartupLocation.Manual; Position = at; _frame = (at, v[2], v[3]); }
        if (v[4] == 1) { _wide = true; WindowState = WindowState.Maximized; }
    }
    protected override void OnClosing(WindowClosingEventArgs e) { if (!_console) Note(); base.OnClosing(e); }

    public void Swap() { if (_console) { Now.Shutter(); Game? g = Now.Current; Content = Now == _orbit ? _shelf : _orbit; if (Now == _shelf) _shelf.Select(g); Now.Kick(); } }

    // Se o programa foi atualizado com a janela aberta, reabre já na versão nova.
    static DateTime Stamp() { try { return File.GetLastWriteTimeUtc(Environment.ProcessPath!); } catch (IOException) { return default; } }
    readonly DateTime _born = Stamp();
    bool Updated(params string[] more)
    {
        if (_dev || Waiting || !File.Exists(Environment.ProcessPath) || Stamp() == _born) return false;
        Process.Start(new ProcessStartInfo(Environment.ProcessPath!, [_console ? "--console" : "--desktop", "--troca", .. more]) { UseShellExecute = false })?.Dispose();
        Close();
        return true;
    }

    // --- abrir o jogo ---
    public bool Waiting { get => _waiting; private set { _waiting = value; Tune(); Aim(); } }
    bool _waiting;
    // A música só existe com o Nova na frente e fora da espera de um jogo.
    public void Tune() => Music.Set((IsActive || _quick is { Open: true }) && !_waiting && (!_dev || Program.Args.Contains("--musica")) ? Store.All.Look.Music : 0);
    public string Status { get; private set; } = "";
    public (string Key, string What)[] Tip { get; private set; } = [];
    public (string Key, string What)[] Asks { get; private set; } = []; // o que se pode responder à mensagem
    public string Retry { get; private set; } = ""; // o jogo que fechou logo, enquanto o aviso está na tela
    public void Answer(string key) => Send(key == "A" ? Act.Play : Act.Back);
    bool _padded; // o último comando veio do controle
    public bool Typing => !_console && !_padded;
    int _try;
    // O brilho que percorre o anel durante a espera: 30 desenhos por segundo, e só com o Nova na frente.
    async void Shine()
    {
        if (_shining) return;
        _shining = true;
        while (Waiting && !_hidden && !Closed_) { Now.InvalidateVisual(); await Task.Delay(33); }
        _shining = false;
    }
    bool _shining;

    public void Play() { if (Now.Current is { } g) Play(g); }

    async void Play(Game g)
    {
        if (_dev && g.Key != "manual:abc") return; // uma prova nunca abre nem instala um jogo de verdade
        if (Waiting || Updated("--jogar", g.Key)) return;
        if (g.Playing) { Resume(g); return; }
        if (!g.Installed)
        {
            if (g.Source is Manual) return;
            try { g.Source.Install(g.Id); Tell($"A instalação continua na {g.Source.Name}. O jogo aparece aqui quando ficar pronto", 9); } catch (Exception e) { Store.Log("instalar", e); }
            return;
        }
        int me = ++_try;
        _returning = null; _toast++; Toast = Retry = "";
        Sound.Play(Tone.Play);
        if (ByPad) Buzz(0x3800, 0x1800, 130);
        // A dica aparece só nas primeiras vezes.
        Tip = [];
        if (_console && Store.All.Tips < 5)
        {
            Tip = Store.All.Look.Quick switch
            {
                1 => [("", "No jogo"), ("Guide", "Menu rápido")], 2 => [("", "No jogo"), ("View+Menu", "Menu rápido")],
                3 => [("", "No jogo"), ("View+Menu", "Segurar para fechar")], _ => [("", "No jogo"), ("Guide", "ou"), ("View+Menu", "Menu rápido")]
            };
            Store.All.Tips++; Store.Save();
        }
        Say("Abrindo", true);
        IntPtr self = TryGetPlatformHandle()?.Handle ?? 0;
        _hidden = false;
        _pad.Active.Set();
        Win.Guard(self);
        Win.Hold(true);
        await Task.Delay(700);
        if (me != _try) return;
        var clock = Stopwatch.StartNew();
        var notes = new System.Collections.Concurrent.ConcurrentQueue<string>();
        void Note(string s) => notes.Enqueue($"{clock.Elapsed.TotalSeconds,6:0.0}s {s}");
        var watch = new GameWatch(g.Folders, Note);
        bool console = _console;
        try { await Task.Run(() => { Agent.Free(); g.Source.Start(g.Id); Agent.Launch(g.Key, g.Minutes, console, g.Name, g.Hero ?? g.Big ?? g.Cover); }); }
        catch (Exception e)
        {
            Store.Log("abrir " + g.Name, e);
            Say(e is FileNotFoundException ? e.Message : "Não foi possível abrir o jogo", true);
            await Task.Delay(2500);
            if (me == _try) Cancel();
            return;
        }
        // O Nova fica na frente até a janela real do jogo aparecer. As pequenas abrem por baixo.
        // Depois passa para trás dela, e só fecha quando o jogo se firma: até lá, nunca aparece a área de trabalho.
        double asked = -1, focused = -1, given = -1, lost = -1, running = -1, large = -1, ended = -1;
        int tries = 0;
        while (me == _try)
        {
            await Task.Delay(100);
            if (me != _try) break;
            IntPtr game = await Task.Run(watch.Look);
            if (running < 0 && await Task.Run(() => g.Source.Running(g.Id))) { running = clock.Elapsed.TotalSeconds; Note("processo do jogo no ar"); }
            if (me != _try) break;
            double t = clock.Elapsed.TotalSeconds;
            // O jogo fechou antes de se firmar. Fora da Steam a espera é maior: muitos abrem um programa que chama a loja e só depois o jogo.
            if (running < 0 || game != 0 || watch.Between || await Task.Run(() => g.Source.Running(g.Id))) ended = -1;
            else if (ended < 0) ended = t;
            else if (t - ended > (g.Source is Steam ? 4 : 12))
            {
                Note("o jogo fechou");
                watch.Uncover();
                Store.Opening(g.Name, notes);
                Cancel();
                Win.Focus(self);
                await Load(g.Key);
                _orbit.Home(g.Key);
                Tell("O jogo fechou logo depois de abrir", 12, g.Key);
                return;
            }
            if (me != _try) break;
            if (game != 0 && t > 0.6)
            {
                lost = -1;
                if (given < 0)
                {
                    // Primeiro o foco, com o Nova ainda cobrindo tudo: a barra de tarefas só se esconde quando o jogo está com ele.
                    if (asked < 0) { asked = t; Note($"dando o foco para {game:X}"); }
                    if (Win.FrontPid() != Win.PidOf(game))
                    {
                        focused = -1;
                        if (tries++ % 3 == 0) Win.Focus(game);
                        if (t - asked < 2.5) continue;
                    }
                    else if (focused < 0) { focused = t; continue; }
                    else if (t - focused < 0.3) continue;
                    given = t;
                    Note($"passando a tela para {game:X}, com o foco: {Win.Front(game)}");
                    _hidden = true;
                    _pad.Active.Reset();
                    Win.Unguard(false);
                    Win.Behind(self, game);
                    watch.Uncover();
                    watch.Given = game;
                }
                else if (game != watch.Given)
                {
                    Note($"o jogo trocou para a janela {game:X}");
                    watch.Given = game;
                    Win.Behind(self, game);
                    if (IsActive) Win.Focus(game);
                }
                else if (IsActive) Win.Focus(game);
                // Em janela menor, espera mais: muitos jogos só vão para a tela cheia depois de carregar.
                if (watch.Early) large = -1; else if (watch.Large && large < 0) large = t;
                // Um launcher na tela ainda não é o jogo: o Nova fica por perto para cobrir a passagem de um para o outro.
                if (watch.Early ? t - given >= 180 : large >= 0 && t - large >= 6 || t - given >= 20) { Note($"jogo firme, com o foco: {Win.Front(game)}"); break; }
                continue;
            }
            if (given >= 0)
            {
                // A janela sumiu: muitos jogos fecham a primeira e abrem outra. Volta para a frente e espera.
                if (lost < 0) lost = t;
                if (t - lost < 1) continue;
                Note("a janela sumiu, voltando para a frente");
                asked = focused = given = lost = large = -1;
                tries = 0;
                watch.Given = 0;
                _hidden = false;
                _pad.Active.Set();
                Win.Guard(self);
            }
            _asking = watch.Asking;
            // Redes de segurança: o jogo está no ar sem janela reconhecida, ou nada abriu. O Nova para de cobrir a tela.
            if (!_hidden && (running >= 0 && t - running > 20 && _asking == 0 && !watch.Loading || t > 120))
            {
                Note("nenhuma janela reconhecida, saindo da frente");
                _hidden = true;
                _pad.Active.Reset();
                Win.Unguard();
                Win.Hold(false);
                Win.Bottom(self);
            }
            else if (!_hidden) Win.Raise(self);
            if (_asking != 0 && watch.Between) Say("O launcher do jogo está esperando você", true, ("A", "Ver"), ("B", "Voltar"));
            else if (_asking != 0) Say("Há uma janela esperando você", true, ("A", "Ver"), ("B", "Voltar"));
            else if (t > 12) Say("Preparando o jogo", true, ("B", "Voltar"));
        }
        watch.Uncover();
        Store.Opening(g.Name, notes);
        if (me == _try) Close();
    }

    IntPtr _asking;
    bool _hidden;

    // Sai da frente para a pessoa responder à janela; a espera pelo jogo continua.
    void Reveal()
    {
        if (_asking == 0) return;
        _hidden = true;
        Win.Unguard();
        Win.Focus(_asking);
        WindowState = WindowState.Minimized;
        _pad.Active.Reset();
    }

    void Cancel()
    {
        _try++;
        Waiting = false;
        Win.Hold(false);
        Win.Unguard();
        if (!IsActive) _pad.Active.Reset();
        Now.Kick();
    }
    void Say(string s, bool waiting, params (string, string)[] asks) { if (Status == s && Waiting == waiting) return; Status = s; Asks = asks; Waiting = waiting; Now.Kick(); if (waiting) Shine(); }

    // --- jogo aberto por baixo e menu rápido ---
    // O acompanhante de cada partida segura uma marca com o nome do jogo.
    async void Playing()
    {
        var all = Games;
        var on = await Task.Run(() => all.Where(g => g.Installed && Agent.Watching(g.Key) && Win.Main(g.Source.FoldersOf(g.Id)) != 0).ToHashSet());
        if (all != Games || !all.Any(g => g.Playing != on.Contains(g))) return;
        foreach (Game g in all) g.Playing = on.Contains(g);
        Now.Kick();
    }

    void Resume(Game g)
    {
        Agent.Free();
        IntPtr game = 0;
        for (int i = 0; i < 12 && (game = Win.Main(g.Source.FoldersOf(g.Id))) == 0; i++) Thread.Sleep(50);
        if (game == 0) { Tell("Janela do jogo não encontrada", 5); return; }
        Win.Focus(game);
        Close();
    }

    Quick? _quick;
    double _asked = -1;
    void OpenQuick()
    {
        if (_quick is { Open: true } || Waiting) return;
        Now.Shutter(); Open.CloseSheet();
        IntPtr self = TryGetPlatformHandle()?.Handle ?? 0;
        var game = Games.Find(g => g.Playing);
        _quick = new Quick(new Quick.Scene
        {
            Typing = Typing, Console = _console, Screen = _away ? new Win.Area(-9000, -9000, (int)Width, (int)Height) : Win.ScreenOf(self), Silent = _away, Game = game?.Name, Art = (game ?? Now.Current) is { } on ? on.Hero ?? on.Big ?? on.Cover : null, Played = () => game != null ? "Aberto agora" : "", Accent = View.Chosen(true),
            Force = _asked >= 0 && Art.Now - _asked > 5, Sound = t => Dispatcher.UIThread.Post(() => Sound.Play(t)),
            Done = id => { if (id != "saiu" && !_away) Win.Focus(self); Dispatcher.UIThread.Post(() => Picked(id, game)); }
        });
        Tune(); Now.Kick();
    }
    public bool Disc => _quick is { Open: true, Leaving: false };
    void Picked(string id, Game? game)
    {
        Tune(); Now.Kick();
        if (id is "suspender" or "reiniciar" or "desligar") { Task.Run(() => { Agent.Free(); Power.Do(id); }); return; }
        if (id == "modo")
        {
            Game? on = Now.Current;
            Mode(!_console);
            if (on != null) { if (_console) _orbit.Home(on.Key); else _shelf.Show(on); }
            return;
        }
        if (game == null) return;
        if (id == "continuar") Resume(game);
        else if (id is "encerrar" or "forcar" && Win.Main(game.Source.FoldersOf(game.Id)) is var w and not 0)
        {
            Agent.Free();
            if (id == "forcar") Win.Kill(w); else { _asked = Art.Now; Win.AskClose(w); Tell("Fechando o jogo", 5); }
        }
    }

    // --- biblioteca ---
    public void Star(Game g)
    {
        g.Favorite = !g.Favorite;
        Store.All.Favorites.Remove(g.Key);
        if (g.Favorite) Store.All.Favorites.Add(g.Key);
        Store.Save();
    }

    // Some da Órbita, da Biblioteca e da busca. Nada é apagado, e a aba Ocultos traz de volta.
    public void Hide(Game g)
    {
        g.Hidden = !g.Hidden;
        Store.All.Hidden.Remove(g.Key);
        if (g.Hidden) Store.All.Hidden.Add(g.Key);
        Store.Save();
        _orbit.Dismiss(); _orbit.Refresh(); _shelf.Close(g);
        Tell(g.Hidden ? "Jogo oculto. Ele está na aba Ocultos da Biblioteca" : "O jogo voltou para a biblioteca", 6);
    }

    Manual ManualSource => Library.Sources.OfType<Manual>().First();

    public async void AddGame()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Escolha o executável do jogo ou emulador", FileTypeFilter = [new FilePickerFileType("Programas") { Patterns = ["*.exe"] }] });
        if (files.FirstOrDefault()?.TryGetLocalPath() is not { } exe) return;
        string key = Store.All.Manual.Find(m => m.Exe.Equals(exe, StringComparison.OrdinalIgnoreCase)) is { } had ? "manual:" + had.Id : Manual.Add(ManualSource, exe).Key;
        await Load(key);
    }

    public async void PickImage(Game g, Kind kind)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = kind switch { Kind.Cover => "Escolha a capa, de preferência em pé (2 por 3)", Kind.Logo => "Escolha o logo, de preferência PNG com fundo transparente", _ => "Escolha o fundo, de preferência largo" }, FileTypeFilter = [new FilePickerFileType("Imagens") { Patterns = ["*.jpg", "*.jpeg", "*.png", "*.webp", "*.bmp"] }] });
        if (files.FirstOrDefault()?.TryGetLocalPath() is not { } image) return;
        try { Covers.Choose(g, kind, image); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Store.Log("imagem", e); }
        Covers.Apply(g);
        Now.Kick();
    }
    public async Task<string?> Copied() => Clipboard is { } c ? await Avalonia.Input.Platform.ClipboardExtensions.TryGetTextAsync(c) : null;
    public string Asked = ""; // numa prova, nada se abre de verdade
    public void Folder(Game g) { if (Directory.Exists(g.Folders[0])) Browse(g.Folders[0]); else Tell("Pasta do jogo não encontrada", 5); }
    public void Browse(string url) { Asked = url; if (_dev) return; try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose(); } catch (Exception e) { Store.Log("abrir endereço", e); } }
    // Saiu do nível leve: vêm as capas no tamanho original, uma vez.
    bool _sharped;
    public void Sharpen()
    {
        if (_sharped || _dev || Store.All.Look.Sharp == 0) return;
        _sharped = true;
        _ = Task.Run(() => Covers.Sharp(Games, () => Dispatcher.UIThread.Post(() => { Open.Reshow(); Now.Kick(); })));
    }
    public async void Larger(Game g)
    {
        if (!await Task.Run(() => Covers.Larger(g))) return;
        Covers.Local(g); Open.Reshow(); Now.Kick();
    }
    // Logos e capas que faltam, em segundo plano.
    public async void Fill()
    {
        if (await Task.Run(() => Covers.Fetch(Games))) { Art.Forget(); Now.Kick(); }
        await Task.Run(() => Covers.Extras(Games, () => Dispatcher.UIThread.Post(() => Now.Kick())));
    }

    public async void Rename(Game g, string name) { Manual.Rename(g, name); await Load(g.Key); }
    public async void Remove(Game g) { Store.All.Hidden.Remove(g.Key); Manual.Remove(g); await Load(); }

    // --- comandos ---
    void Buzz(ushort low, ushort high, int ms) { if (Store.All.Look.Rumble) _pad.Buzz(low, high, ms); }

    long _edge;
    void Send(Act a)
    {
        if (Waiting) { if (a == Act.Back) { Sound.Play(Tone.Back); Cancel(); } else if (a == Act.Play) Reveal(); return; }
        View view = Now;
        string? on = view.Current?.Key, spot = _shelf.Spot;
        bool panel = view.Styling || ((Panels)view).Paneled, way = a is Act.Left or Act.Right or Act.Up or Act.Down or Act.PageUp or Act.PageDown;
        Obey(a);
        if (Waiting || Closed_) return;
        if (!way) { if (a == Act.Back) { if (panel || view != Now || on != Now.Current?.Key) Sound.Play(Tone.Back); } else if (a != Act.Play || panel) Sound.Play(Tone.Choose); }
        else if (panel || on != view.Current?.Key || spot != _shelf.Spot) Sound.Play(Tone.Move);
        else if (view == _shelf && on != null)
        {
            // Fim da lista: um toque só, mesmo segurando a direção.
            long now = Environment.TickCount64;
            if (now - _edge > 400) { Sound.Play(Tone.Edge); if (ByPad) Buzz(0, 0x3000, 45); }
            _edge = now;
        }
    }

    void Obey(Act a)
    {
        // O Home: no console, o menu rápido, se a pessoa o quiser ali; no desktop, a Órbita, no mesmo jogo.
        if (a == Act.Home)
        {
            if (!_console) { string? key = Now.Current?.Key; _shelf.Calm(); Mode(true); if (key != null) _orbit.Home(key); }
            else if (Pad.Guide) OpenQuick();
            return;
        }
        if (a == Act.Quick) { OpenQuick(); return; }
        if (a == Act.Renew) { Renew(true); return; }
        if (Now.Styling) Now.StyleDo(a);
        else if (a == Act.Look) { if (!Open.Busy) Now.Style(); }
        else if (a == Act.Mode) Mode(!_console);
        else if (Now == _orbit && _orbit.Paneled) _orbit.Do(a);
        else if (Now == _orbit && a is (Act.Previous or Act.Next)) Swap();
        // A busca precisa da lista: da Órbita, vai para a Biblioteca já com o teclado aberto.
        else if (Now == _orbit && a == Act.Search) { Game? g = Now.Current; Swap(); if (g != null) _shelf.Show(g); _shelf.Do(a); }
        else if (a == Act.Back && Now == _shelf && _console && !_shelf.Busy) Swap();
        else Now.Do(a);
    }

    void Key(object? sender, KeyEventArgs e)
    {
        bool ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        Act? a = e.Key switch
        {
            Avalonia.Input.Key.Left => Act.Left, Avalonia.Input.Key.Right => Act.Right, Avalonia.Input.Key.Up => Act.Up, Avalonia.Input.Key.Down => Act.Down,
            Avalonia.Input.Key.PageUp => Act.PageUp, Avalonia.Input.Key.PageDown => Act.PageDown,
            Avalonia.Input.Key.Enter => Act.Play, Avalonia.Input.Key.F11 => Act.Mode, Avalonia.Input.Key.F2 => Act.Look, Avalonia.Input.Key.F5 => Act.Renew, Avalonia.Input.Key.F1 => Act.Quick, Avalonia.Input.Key.D when ctrl => Act.Favorite, Avalonia.Input.Key.F when ctrl => _console ? Act.Search : Act.Find,
            Avalonia.Input.Key.Escape => Act.Back, Avalonia.Input.Key.Apps => Act.Menu,
            Avalonia.Input.Key.Tab => Now == _orbit ? Act.Next : e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? Act.Previous : Act.Next,
            _ => null
        };
        if (e.Key == Avalonia.Input.Key.Back) { Now.Typed("\b"); e.Handled = true; }
        if (a is { } act) { _padded = false; Send(act); e.Handled = true; }
    }
}
