using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NovaLauncher;

// Janelas dos outros programas: só observa tamanho e dono, não mexe nelas nem entra no jogo.
public static class Win
{
    // Plain = janela comum, com título. Area = parte do monitor que ela cobre.
    public record struct Info(IntPtr Handle, int Pid, string? Path, double Area, int Width, int Height, bool Minimized, bool Plain, int Style);

    public static List<Info> Visible()
    {
        var all = new List<Info>();
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h)) return true;
            if (DwmGetWindowAttribute(h, 14, out int cloaked, 4) == 0 && cloaked != 0) return true;
            GetWindowThreadProcessId(h, out int pid);
            if (pid == Environment.ProcessId || !GetWindowRect(h, out var r)) return true;
            int style = GetWindowLongW(h, -20);
            // Sobreposições transparentes ao mouse e janelas de ferramenta não são "comuns".
            bool plain = GetWindowTextLengthW(h) > 0 && (style & (0x20 | 0x80 | 0x08000000)) == 0;
            if (IsIconic(h)) { all.Add(new Info(h, pid, PathOf(pid), 0, 0, 0, true, plain, style)); return true; }
            var m = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            GetMonitorInfoW(MonitorFromWindow(h, 2), ref m);
            double full = Math.Max(1.0, (double)(m.Screen.R - m.Screen.L) * (m.Screen.B - m.Screen.T));
            int w = Math.Min(r.R, m.Screen.R) - Math.Max(r.L, m.Screen.L), t = Math.Min(r.B, m.Screen.B) - Math.Max(r.T, m.Screen.T);
            if (w > 0 && t > 0) all.Add(new Info(h, pid, PathOf(pid), w * (double)t / full, w, t, false, plain, style));
            return true;
        }, IntPtr.Zero);
        return all;
    }

    public record struct Area(int L, int T, int W, int H);
    public static Area ScreenOf(IntPtr h)
    {
        var m = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        GetMonitorInfoW(MonitorFromWindow(h, h == 0 ? 1u : 2u), ref m);
        return new Area(m.Screen.L, m.Screen.T, m.Screen.R - m.Screen.L, m.Screen.B - m.Screen.T);
    }
    // O mesmo que clicar no X: o jogo decide se fecha, pergunta ou ignora.
    public static bool AskClose(IntPtr h) => PostMessageW(h, 0x10, 0, 0);
    [DllImport("user32.dll", SetLastError = true)] static extern bool PostMessageW(IntPtr h, uint m, nint w, nint l);
    // Só quando a pessoa pediu para forçar, depois de o jogo ignorar o pedido.
    public static void Kill(IntPtr h)
    {
        try { using var p = Process.GetProcessById(PidOf(h)); p.Kill(); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or ArgumentException or InvalidOperationException) { Store.Log("forçar o encerramento", e); }
    }
    public static bool Alive(IntPtr h) => IsWindowVisible(h);
    public static bool Exists(IntPtr h) => IsWindow(h);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    // A janela principal de um jogo já em andamento. Minimizada também vale: ele continua aberto.
    public static IntPtr Main(string[] folders) => Visible()
        .Where(w => w.Path != null && (w.Area >= 0.4 || w.Plain && (w.Minimized || w is { Width: >= 640, Height: >= 400 })) && folders.Any(f => w.Path.StartsWith(f, StringComparison.OrdinalIgnoreCase)))
        .OrderByDescending(w => w.Area).FirstOrDefault().Handle;

    public static string? PathOf(int pid)
    {
        IntPtr h = OpenProcess(0x1000, false, pid);
        if (h == IntPtr.Zero) return null;
        try
        {
            var b = new char[1024];
            int n = b.Length;
            return QueryFullProcessImageNameW(h, 0, b, ref n) ? new string(b, 0, n) : null;
        }
        finally { CloseHandle(h); }
    }

    // Acima até das janelas "sempre visíveis", sem pegar o foco.
    public static void Raise(IntPtr h) => SetWindowPos(h, -1, 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
    public static void Lower(IntPtr h) => SetWindowPos(h, -2, 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
    // Impede que outros programas roubem a frente. O Windows desfaz sozinho se o usuário clicar em outra janela.
    public static void Hold(bool on) => LockSetForegroundWindow(on ? 1u : 2u);

    // Logo atrás da janela do jogo: se ela ainda estiver sem imagem, o que se vê é o eclipse, e não a área de trabalho.
    public static void Behind(IntPtr self, IntPtr game)
    {
        // Primeiro o jogo acima das outras janelas, depois o Nova embaixo dele: nenhuma outra fica no meio.
        SetWindowPos(game, 0, 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x4000);
        SetWindowPos(self, game, 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
    }

    public static void Bottom(IntPtr self) => SetWindowPos(self, 1, 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
    public static int FrontPid() { GetWindowThreadProcessId(GetForegroundWindow(), out int pid); return pid; }
    public static int PidOf(IntPtr h) { GetWindowThreadProcessId(h, out int pid); return pid; }
    // Está à vista no meio da tela, mesmo que o Windows diga que a frente é de outra janela.
    public static bool Seen(IntPtr h)
    {
        if (IsIconic(h) || !GetWindowRect(h, out var r)) return false;
        IntPtr at = WindowFromPoint((long)(uint)((r.L + r.R) / 2) | (long)((r.T + r.B) / 2) << 32);
        return at != 0 && PidOf(GetAncestor(at, 2)) == PidOf(h);
    }
    public static bool Front(IntPtr h) => GetForegroundWindow() == h;

    // Sem janela, o Windows trataria o acompanhante como coisa de fundo e o deixaria lento.
    public static unsafe void Alert() { var s = stackalloc uint[3] { 1, 5, 0 }; SetProcessInformation(-1, 4, s, 12); }
    [DllImport("kernel32.dll")] static extern unsafe bool SetProcessInformation(nint process, int kind, uint* data, int size);
    public static void Focus(IntPtr h)
    {
        if (IsIconic(h)) ShowWindowAsync(h, 9);
        Hold(false);
        AllowSetForegroundWindow(-1);
        if (SetForegroundWindow(h) && GetForegroundWindow() == h) return;
        // Quem acabou de "usar o teclado" pode trocar a janela da frente. A tecla é uma que não existe: ninguém a percebe.
        keybd_event(0xE8, 0, 0, 0); keybd_event(0xE8, 0, 2, 0);
        if (SetForegroundWindow(h) && GetForegroundWindow() == h) return;
        // Sem a frente, o Windows só deixa passá-la adiante junto com quem a tem.
        uint front = GetWindowThreadProcessId(GetForegroundWindow(), out _), me = GetCurrentThreadId();
        if (front == 0 || front == me || !AttachThreadInput(me, front, true)) return;
        SetForegroundWindow(h);
        AttachThreadInput(me, front, false);
    }

    // O Windows avisa na hora em que outra janela aparece ou sobe, e o Nova volta para cima antes que ela seja notada.
    static IntPtr _guarded;
    static readonly IntPtr[] Hooks = new IntPtr[2];
    static readonly Event OnEvent = (_, _, h, obj, _, _, _) => { if (_guarded != 0 && (obj == 0 || obj == -4)) Raise(_guarded); };
    public static void Guard(IntPtr h)
    {
        Unguard();
        _guarded = h;
        Raise(h);
        // Sem entrar nos outros programas (0) e ignorando as próprias janelas (2).
        Hooks[0] = SetWinEventHook(3, 3, 0, OnEvent, 0, 0, 2);
        Hooks[1] = SetWinEventHook(0x8002, 0x8004, 0, OnEvent, 0, 0, 2);
    }
    public static void Unguard(bool lower = true)
    {
        for (int i = 0; i < 2; i++) { if (Hooks[i] != 0) UnhookWinEvent(Hooks[i]); Hooks[i] = 0; }
        if (_guarded != 0 && lower) Lower(_guarded);
        _guarded = 0;
    }
    delegate void Event(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, Event f, uint pid, uint thread, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);

    [StructLayout(LayoutKind.Sequential)] struct Rect { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct MonitorInfo { public int Size; public Rect Screen, Work; public uint Flags; }
    delegate bool Each(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, nint extra);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(long point);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint kind);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each f, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowTextLengthW(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int i);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Rect r);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
    [DllImport("user32.dll")] static extern bool GetMonitorInfoW(IntPtr m, ref MonitorInfo i);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, uint f);
    [DllImport("user32.dll")] static extern bool LockSetForegroundWindow(uint code);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool on);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr h, uint flags, [Out] char[] name, ref int size);
}

// Decide qual janela é o jogo de verdade, no meio das janelinhas que aparecem antes dele.
public class GameWatch(string[] folders, Action<string> note)
{
    readonly HashSet<IntPtr> _before = Win.Visible().Select(w => w.Handle).ToHashSet();
    readonly Dictionary<IntPtr, (long Since, string Shape)> _seen = [];
    readonly Dictionary<IntPtr, Curtain> _curtains = [];
    public void Uncover() { foreach (var c in _curtains.Values) c.Close(); _curtains.Clear(); }
    // Janela que não é o jogo, mas está parada na tela: pode estar esperando uma resposta.
    public IntPtr Asking { get; private set; }
    // Janela que já recebeu a tela. Daí em diante, mudar de tamanho ou trocar por outra do mesmo jogo não conta como sumir.
    public IntPtr Given;
    // A janela do jogo já ocupa boa parte da tela.
    public bool Large { get; private set; }
    // O jogo já abriu alguma janela, mesmo que ainda não seja a definitiva.
    public bool Loading { get; private set; }

    // Um launcher do próprio jogo (Rockstar, REDlauncher, Ubisoft Connect...) está na tela: o jogo ainda não fechou, só não começou.
    public bool Between { get; private set; }
    // O que recebeu a tela ainda é um launcher, e não o jogo.
    public bool Early { get; private set; }

    public IntPtr Look() => Look(Win.Visible(), Environment.TickCount64);
    public IntPtr Look(List<Win.Info> all, long now)
    {
        var fresh = all.Where(w => !_before.Contains(w.Handle)).ToList();
        foreach (IntPtr gone in _seen.Keys.Except(fresh.Select(w => w.Handle)).ToList()) { note($"sumiu {gone:X}"); _seen.Remove(gone); if (_curtains.Remove(gone, out var c)) c.Close(); }
        IntPtr game = 0, asking = 0;
        double best = -1;
        Loading = Between = Early = false;
        foreach (var w in fresh)
        {
            bool own = w.Path != null && folders.Any(f => w.Path.StartsWith(f, StringComparison.OrdinalIgnoreCase));
            // Mudou de tamanho ou saiu do minimizado: a contagem de "parada" recomeça.
            string shape = w.Minimized ? "minimizada" : $"{w.Width}x{w.Height}";
            if (!_seen.TryGetValue(w.Handle, out var s) || s.Shape != shape)
            {
                _seen[w.Handle] = s = (now, shape);
                note($"{(own ? "JOGO" : "outra")} {w.Handle:X} {Path.GetFileName(w.Path) ?? "?"} {shape} {w.Area:P0} comum={w.Plain} estilo={w.Style:X}");
            }
            long age = now - s.Since;
            Loading |= own;
            bool middle = Middle(w.Path);
            Between |= middle && Wide(w);
            // Só as pequenas, sem título, de ferramenta e sempre no topo: logos de mods e afins, que se redesenham o tempo todo.
            if (own && Given == 0 && !w.Plain && !w.Minimized && w.Area < 0.1 && (w.Style & 0x88) == 0x88)
            {
                if (_curtains.TryGetValue(w.Handle, out var cover)) cover.Follow();
                else { note($"cobrindo a janelinha {w.Handle:X}"); _curtains[w.Handle] = new Curtain(w.Handle); }
                continue;
            }
            // Do próprio jogo vale qualquer janela grande, mesmo sem título, e a que ele abriu minimizada por estar sem o foco.
            // Média: jogo em janela ou launcher próprio, só com título e depois de um tempo parada. Sem título é tela de abertura.
            bool ready = own ? w.Area >= 0.4 && age >= 400 || w.Minimized && w.Plain && age >= 1200 || w is { Width: >= 640, Height: >= 400, Plain: true } && age >= 16_000
                // Jogos que rodam de outra pasta: precisa ocupar a tela quase toda e não ser de um launcher.
                : w.Plain && w.Area >= 0.95 && age >= 1500 && !Launcher(w.Path);
            if (Given != 0 && own && (w.Handle == Given || w.Area >= 0.4)) ready = true;
            if (ready && w.Area > best) { game = w.Handle; best = w.Area; Early = middle; }
            else if (!ready && w.Plain && !w.Minimized && age >= (middle && Wide(w) ? 5000 : 7000) && (Launcher(w.Path) || own && asking == 0)) asking = w.Handle; // a do launcher tem preferência
        }
        Asking = asking;
        Large = best >= 0.4;
        return game;
    }

    static bool Wide(Win.Info w) => w is { Plain: true, Minimized: false, Width: >= 300, Height: >= 200 };
    public static bool Waiting() => Win.Visible().Any(w => Wide(w) && Middle(w.Path));

    // Os que ficam entre a loja e o jogo. Quase todos têm "launcher" no nome.
    public static bool Middle(string? path)
    {
        string name = Path.GetFileNameWithoutExtension(path ?? "").ToLowerInvariant();
        if (name is "epicgameslauncher" or "novalauncher") return false;
        return name.Contains("launcher") || name is "upc" or "ubisoftconnect" or "eadesktop" or "socialclubhelper" or "battle.net" or "riotclientux" or "riotclientservices" or "riot client";
    }

    static bool Launcher(string? path) => Middle(path) || Path.GetFileNameWithoutExtension(path ?? "").ToLowerInvariant()
        is "" or "steam" or "steamwebhelper" or "epicgameslauncher" or "epicwebhelper" or "eadesktop" or "ealauncher" or "ealink" or "upc" or "ubisoftconnect" or "galaxyclient" or "xboxpcapp" or "xboxpcappft" or "gamingservicesui" or "applicationframehost" or "explorer";
}
