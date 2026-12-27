using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NovaLauncher;

// Fica sozinho durante a partida: a interface fecha, ele espera o jogo acabar, anota o tempo e traz a interface de volta.
public static class Agent
{
    // Cópias em pastas diferentes não se atrapalham.
    static readonly string Copy = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Store.Folder.ToLowerInvariant())), 0, 6);
    static string Named(string what) => $@"Local\NovaLauncher.{what}.{Copy}";
    public static readonly string UiMutex = Named("interface"), ShowEvent = Named("mostrar"),
        EndedEvent = Named("acabou"),    // agente → interface: a partida foi anotada
        ResumedEvent = Named("retomou"), // agente → interface: o jogo voltou sozinho
        PausedEvent = Named("pausado"), FreeEvent = Named("soltar"), // o jogo está parado por baixo da Órbita; a interface pede para ele continuar
        OrbitEvent = Named("orbita"),    // interface → agente: a Órbita já cobre a tela, o menu pode sair
        ArrivedEvent = Named("chegou");  // interface → agente: já estou desenhada, pode tirar a cortina
    public static string GameMutex(string key) => Named("agente") + "." + key.Replace(':', '.').Replace('\\', '.');

    public static void Launch(string key, int minutes, bool console, string name, string? art) =>
        Process.Start(new ProcessStartInfo(Environment.ProcessPath!, ["--agente", key, minutes.ToString(), console ? "--console" : "--desktop", name, art ?? ""]) { UseShellExecute = false })?.Dispose();

    // Sem contar o tempo em que o PC ficou suspenso.
    static double Clock() { QueryUnbiasedInterruptTime(out ulong t); return t / 1e7; }
    public static bool Watching(string key) { if (!Mutex.TryOpenExisting(GameMutex(key), out var m)) return false; m.Dispose(); return true; }
    // Da interface: solta o jogo parado, antes de mexer na janela dele.
    public static void Free()
    {
        if (!EventWaitHandle.TryOpenExisting(PausedEvent, out var on)) return;
        using (on)
        {
            if (!on.WaitOne(0) || !EventWaitHandle.TryOpenExisting(FreeEvent, out var go)) return;
            using (go) go.Set();
            for (int i = 0; i < 80 && on.WaitOne(0); i++) Thread.Sleep(10);
        }
    }
    static bool UiOpen() { if (!Mutex.TryOpenExisting(UiMutex, out var m)) return false; m.Dispose(); return true; }

    public static void Run(string key, int minutes, bool console, string name, string? art)
    {
        // Um acompanhamento por jogo. Se o anterior ainda está de saída, espera a vez.
        using var one = new Mutex(false, GameMutex(key));
        try { if (!one.WaitOne(20_000)) return; } catch (AbandonedMutexException) { }
        if (Library.Source(key) is not { } source) return;
        // Com o jogo puxando o processador ao máximo, o controle continua sendo ouvido na hora.
        Win.Alert(); Thread.CurrentThread.Priority = ThreadPriority.Highest;
        try { new Watch(source, key, minutes, console, name, art).Run(); }
        catch (Exception e) { Store.Log("agente", e); }
        finally { one.ReleaseMutex(); }
    }

    unsafe class Watch(ISource source, string key, int minutes, bool console, string name, string? art)
    {
        readonly string _id = key[(source.Key.Length + 1)..];
        readonly EventWaitHandle _ended = new(false, EventResetMode.AutoReset, EndedEvent), _resumed = new(false, EventResetMode.AutoReset, ResumedEvent),
            _arrived = new(false, EventResetMode.AutoReset, ArrivedEvent), _show = new(false, EventResetMode.AutoReset, ShowEvent);
        string[] _folders = [];
        Curtain? _curtain;
        bool _covered, _waiting;
        readonly Pad.Hold _pad = new();
        Quick? _menu;
        volatile string _picked = "";
        double _asked = -1; // quando se pediu para o jogo fechar
        bool _tapped, _held;
        // A pausa do jogo, com o menu aberto ou com a Órbita por cima.
        readonly object _gate = new();
        readonly EventWaitHandle _paused = new(false, EventResetMode.ManualReset, PausedEvent), _free = new(false, EventResetMode.AutoReset, FreeEvent), _orbit = new(false, EventResetMode.AutoReset, OrbitEvent);
        Pause? _pause;
        bool _guarded = true, _checked, _wait, _seenUi, _wasUi = true;
        double _parked = -1, _pausedAt, _still, _giveUntil;
        double _away = -1;
        IntPtr _focusHook;
        double _curtainAt;
        IntPtr _window, _hook; bool _early;
        int _hooked;
        Win.Area _screen;
        // Se a pessoa estava no jogo. Medido antes de ele sumir: depois, o Windows já pôs outra janela na frente.
        bool _there = true, _opened;

        public void Run()
        {
            // Uma atualização antes de abrir pode demorar.
            double limit = Clock() + 1800;
            while (!source.Running(_id)) { if (Clock() > limit) return; Thread.Sleep(1000); }
            _folders = source.FoldersOf(_id);
            try
            {
                while (true)
                {
                    Match();
                    // Alguns jogos se reiniciam. Continua atento um pouco, com a interface já de volta.
                    limit = Clock() + (_opened ? 15 : 60);
                    while (!source.Running(_id))
                    {
                        if (!_opened && !UiOpen()) return;
                        // Parado no launcher do próprio jogo: a pessoa ainda pode estar entrando na conta.
                        if (Clock() > limit) { if (_opened || !GameWatch.Waiting()) return; limit = Clock() + 5; }
                        Pump(250); Lift();
                    }
                    if (_opened && UiOpen()) _resumed.Set();
                    Uncover();
                    _opened = false; _there = true;
                }
            }
            finally { Release(); Uncover(); Unhook(); }
        }

        void Match()
        {
            var s = new Session { Game = key, Start = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), Base = minutes };
            double start = Clock(), saved = start, gone = -1, off = -1, search = 0, check = 0;
            Store.Partial(s);
            _asked = -1; _still = 0; _early = false;
            GC.Collect();
            while (true)
            {
                double t = Clock();
                bool ui = !_opened && UiOpen();
                Hush(t);
                // O Nova acabou de fechar para dar lugar ao jogo: garante que o Windows também o veja na frente.
                if (_wasUi && !ui) { Store.Fresh(); _giveUntil = t + 3; _window = 0; search = 0; }
                _wasUi = ui;
                if (t < _giveUntil && !ui && _window != 0 && _menu is not { Open: true } && _parked < 0)
                {
                    if (Win.FrontPid() == _hooked) _giveUntil = 0;
                    else if (Win.Seen(_window)) Win.Focus(_window);
                }
                // Com a interface ainda aberta, é ela que cuida das janelas.
                if (!ui)
                {
                    // Parado, o Windows pode escondê-lo atrás de uma cópia "não está respondendo": não é o fim do jogo.
                    if (_window != 0 && (_pause != null ? !Win.Exists(_window) : !Win.Alive(_window))) { _window = 0; search = 0; if (gone < 0) { gone = t; check = 0; if (_away >= 0 && t - _away < 0.3) _there = true; if (!_early) Cover(); } }
                    if ((_window == 0 || _early) && t >= search) { Track(); search = t + (gone >= 0 ? 0 : 5); }
                    if (_window != 0)
                    {
                        if (gone >= 0) { gone = -1; Uncover(); if (_opened) { _resumed.Set(); _opened = false; } }
                        _there = Win.FrontPid() == _hooked || _menu is { Open: true };
                        // Um instante de folga: ao fechar, o jogo perde a frente um pouco antes de a janela sumir.
                        if (_there) { _away = -1; if (!_waiting && !_covered && _curtain != null) _waiting = _curtain.Wait(_window); }
                        else if (_away < 0) _away = t;
                        else if (_waiting && t - _away > 0.15) { _curtain?.Hide(); _waiting = false; }
                    }
                    // O jogo some da tela e ainda leva um tempo salvando: o Nova já volta, e o tempo é anotado quando ele terminar.
                    else if (gone >= 0 && t - gone > (_early ? 45 : 1.2) && !_opened) Open();
                }
                if (off >= 0 || t >= check)
                {
                    check = t + (gone >= 0 ? 0.2 : 0.95);
                    if (source.Running(_id)) off = -1;
                    else if (off < 0) { off = t; if (!ui) Cover(); }
                    // Alguns jogos fecham e abrem outro programa: confirma antes de encerrar.
                    else if (t - off > 0.3) break;
                }
                if (t - saved >= 60) { saved = t; s.Seconds = (int)(t - start - Still()); Store.Partial(s); }
                Lift();
                // Basta o jogo estar à vista, ou ter perdido a frente agora mesmo para algo que também acorda com o Home.
                bool on = !ui && _window != 0 && _parked < 0 && _menu is not { Open: true } && (_there || _away >= 0 && t - _away < 1.5 || Win.Seen(_window));
                if (_held && on)
                {
                    _pad.Buzz();
                    Ask();
                }
                else if (_tapped && on) Menu(start);
                _held = _tapped = false;
                if (_picked != "") Picked();
                if (!_menuOpen()) Meter.Tick();
                Nap(_pad.Holding || _menuOpen() ? 30u : _parked >= 0 ? 60u : gone >= 0 || off >= 0 || _waiting && _away >= 0 ? 100u : _pad.Connected ? 250u : 1000u, on);
            }
            _menu?.Leave(); Release();
            s.Seconds = (int)Math.Max(0, off - start - _still);
            Store.Finish(s);
            minutes += s.Seconds / 60;
            Unhook(); _window = 0;
            if (!_opened)
            {
                if (UiOpen()) { if (_there) _show.Set(); }
                else Open();
            }
            _ended.Set();
        }

        // Entre uma conferida e outra, só olha o controle: um toque rápido não pode passar despercebido.
        void Nap(uint ms, bool listening)
        {
            long end = Environment.TickCount64 + ms;
            while (true)
            {
                (_tapped, _held) = _pad.Read(listening);
                long left = end - Environment.TickCount64;
                if (_tapped || _held || left <= 0 || Pump(_pad.Connected && listening ? (uint)Math.Min(left, 20) : (uint)left)) return;
            }
        }

        bool _menuOpen() => _menu is { Open: true };
        double Still() { lock (_gate) return _still + (_pause != null ? Clock() - _pausedAt : 0); }

        // Para o jogo quando o menu está pronto, e nunca o deixa parado sem motivo.
        void Hush(double t)
        {
            if (_window != 0 && !_checked) { _checked = true; var all = _folders; Task.Run(() => _guarded = Pause.Guarded(all)); }
            lock (_gate)
                if (_wait && _pause == null && _menu is { Open: true } m && _menu.Settled)
                {
                    _wait = false;
                    if (Store.All.Look.Pause && !_guarded && (_pause = Pause.Of(_hooked)) != null) { _pausedAt = Clock(); m.Frozen = true; Rehearsal.Did("pausou"); }
                }
            if (_parked < 0) return;
            // Com a Órbita por cima, o jogo espera até ser chamado de volta.
            bool ui = UiOpen();
            _seenUi |= ui;
            if (_orbit.WaitOne(0)) _menu?.Leave();
            bool game = _seenUi && Win.FrontPid() == _hooked;
            if (_free.WaitOne(0) || game || (_seenUi ? !ui : t - _parked > 8) || _window != 0 && !Win.Exists(_window)) { Release(); _parked = -1; _menu?.Leave(); if (!_seenUi) Win.Focus(_window); }
        }
        void Release()
        {
            lock (_gate)
            {
                _wait = false;
                if (_pause != null) { Pad.Idle(600); _still += Clock() - _pausedAt; _pause.Dispose(); _pause = null; Rehearsal.Did("soltou"); }
                _paused.Reset();
            }
        }

        // Um jogo aberto como administrador não aceita pedidos de um programa comum.
        void Ask() { _asked = Clock(); if (!Win.AskClose(_window)) Store.Log("fechar " + key, new System.ComponentModel.Win32Exception()); }

        void Menu(double start)
        {
            IntPtr game = _window;
            _picked = "";
            _wait = true;
            _menu = new Quick(new Quick.Scene
            {
                Screen = _screen, Game = name, Art = art, Pid = _hooked, InGame = true, Console = console, Accent = View.Chosen(false),
                Force = _asked >= 0 && Clock() - _asked > 5, Played = () => "Jogando há " + View.Length((int)(Clock() - start)),
                // O foco volta para o jogo antes de a barra sumir. Se a pessoa foi para outra janela, ou vai para o Nova, não.
                Done = id => { if (id != "nova") Release(); if (id is not ("saiu" or "nova")) Win.Focus(game); _picked = id; }
            });
        }

        void Picked()
        {
            string id = _picked;
            _picked = "";
            if (_window == 0) return;
            if (id == "encerrar") Ask();
            else if (id == "forcar") Win.Kill(_window);
            else if (id == "nova")
            {
                _free.Reset(); _orbit.Reset(); _seenUi = false; _parked = Clock();
                lock (_gate) if (_pause != null) _paused.Set();
                Process.Start(new ProcessStartInfo(Environment.ProcessPath!, [console ? "--console" : "--desktop", "--jogando", key]) { UseShellExecute = false })?.Dispose();
            }
            else if (id is "suspender" or "reiniciar" or "desligar") Power.Do(id);
        }

        void Track()
        {
            IntPtr main = Win.Main(_folders);
            if (main == 0) return;
            _window = main;
            // Ainda é o launcher do jogo: quando ele fechar, vem o jogo, e não o fim da partida.
            _early = GameWatch.Middle(Win.PathOf(Win.PidOf(main)));
            var screen = Win.ScreenOf(_window);
            if (!_covered && (screen != _screen || _curtain == null)) { Uncover(); if (console) _curtain = new Curtain(screen); }
            _screen = screen;
            int pid = Win.PidOf(_window);
            if (pid == _hooked && _hook != 0) return;
            Unhook();
            _hooked = pid;
            if (console) _focusHook = SetWinEventHook(3, 3, 0, &OnEvent, 0, 0, 0);
            // O Windows avisa quando uma janela do jogo é fechada ou escondida, sem entrar no jogo.
            _hook = SetWinEventHook(0x8001, 0x8003, 0, &OnEvent, (uint)pid, 0, 0);
        }
        void Unhook() { if (_hook != 0) UnhookWinEvent(_hook); _hook = 0; _hooked = 0; if (_focusHook != 0) UnhookWinEvent(_focusHook); _focusHook = 0; }

        // Do jogo para o Nova sem passar pela área de trabalho. Só no console, e só se a pessoa estava no jogo.
        void Cover()
        {
            if (!console || !_there || _covered || _opened) return;
            if (_screen.W == 0) _screen = Win.ScreenOf(0);
            _arrived.Reset();
            (_curtain ??= new Curtain(_screen)).Show();
            _covered = true;
            _curtainAt = Clock();
        }
        void Uncover() { _curtain?.Close(); _curtain = null; _covered = _waiting = false; }
        void Lift() { if (_covered && (_arrived.WaitOne(0) || Clock() - _curtainAt > 8)) Uncover(); }

        void Open()
        {
            _ended.Reset(); _resumed.Reset();
            _opened = true;
            var args = new List<string> { console ? "--console" : "--desktop", "--volta", key };
            // No desktop, quem já foi para outro programa não é interrompido.
            if (!console && !_there) args.Add("--quieto");
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!, args) { UseShellExecute = false })?.Dispose();
        }
    }

    // Dorme até o prazo ou até o Windows avisar de uma janela.
    static bool Pump(uint ms)
    {
        bool called = MsgWaitForMultipleObjectsEx(0, 0, ms, 0x4FF, 4) != 0x102;
        while (PeekMessageW(out var m, 0, 0, 0, 1)) DispatchMessageW(ref m);
        return called;
    }
    [UnmanagedCallersOnly] static void OnEvent(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time) { }

    struct Message { public IntPtr H; public uint M; public nint W, L; public uint Time; public int X, Y, Extra; }
    [DllImport("user32.dll")] static extern unsafe IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, delegate* unmanaged<IntPtr, uint, IntPtr, int, int, uint, uint, void> f, uint pid, uint thread, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] static extern uint MsgWaitForMultipleObjectsEx(uint n, IntPtr handles, uint ms, uint wake, uint flags);
    [DllImport("user32.dll")] static extern bool PeekMessageW(out Message m, IntPtr h, uint a, uint b, uint remove);
    [DllImport("user32.dll")] static extern nint DispatchMessageW(ref Message m);
    [DllImport("kernel32.dll")] static extern void QueryUnbiasedInterruptTime(out ulong t);
}
