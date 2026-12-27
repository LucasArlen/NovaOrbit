using System.Runtime.InteropServices;

namespace NovaLauncher;

// O jogo parado enquanto o menu está aberto: muitos leem o controle mesmo sem estar na frente.
// O Windows desfaz a pausa sozinho se o Nova fechar por qualquer motivo, então o jogo nunca fica preso.
public sealed class Pause : IDisposable
{
    IntPtr _process, _state;
    Pause() { }

    public static Pause? Of(int pid)
    {
        if (pid == 0 || pid == Environment.ProcessId) return null;
        var p = new Pause { _process = OpenProcess(0x0200 | 0x0800, false, pid) };
        try
        {
            if (p._process != 0 && NtCreateProcessStateChange(out p._state, 0xF0001, 0, p._process, 0) == 0 && NtChangeProcessState(p._state, p._process, 0, 0, 0, 0) == 0) return p;
        }
        catch (EntryPointNotFoundException) { } // Windows 10: o jogo segue rodando
        p.Close();
        return null;
    }
    public void Dispose() { if (_state != 0) NtChangeProcessState(_state, _process, 1, 0, 0, 0); Close(); }
    void Close() { if (_state != 0) CloseHandle(_state); if (_process != 0) CloseHandle(_process); _state = _process = 0; }

    // Jogos com antitrapaça não são tocados: pausar pode parecer trapaça, e quase sempre são online.
    static readonly string[] Marks = ["anticheat", "anti-cheat", "battleye", "gameguard", "punkbuster", "nprotect", "xigncode", "vanguard", "equ8"];
    public static bool Guarded(string[] folders)
    {
        var o = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true };
        try { return folders.Where(Directory.Exists).Any(f => Directory.EnumerateFileSystemEntries(f, "*", o).Take(20_000).Any(e => Marks.Any(m => Path.GetFileName(e.AsSpan()).Contains(m, StringComparison.OrdinalIgnoreCase)))); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return true; }
    }

    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("ntdll.dll")] static extern int NtCreateProcessStateChange(out IntPtr state, uint access, IntPtr attributes, IntPtr process, ulong reserved);
    [DllImport("ntdll.dll")] static extern int NtChangeProcessState(IntPtr state, IntPtr process, int action, IntPtr extra, nint size, ulong reserved);
}
