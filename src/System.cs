using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;

namespace NovaLauncher;

// Só para testes: em vez de mexer no PC, escreve num arquivo o que faria.
static class Rehearsal
{
    static readonly string? To = Environment.GetEnvironmentVariable("NOVA_ENSAIO");
    public static bool Did(string what) { if (To == null) return false; File.AppendAllText(To, what + "\n"); return true; }
}

// Volume geral do Windows, na saída de som em uso.
public static unsafe class Volume
{
    static readonly Guid Enumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E"), IEnumerator = new("A95664D2-9614-4F35-A746-DE8DB63617E6"), IVolume = new("5CDF2C82-841E-4546-9722-0CF74078229A");

    // Pega a saída a cada vez: a pessoa pode ter trocado de fone para TV.
    static T With<T>(Func<IntPtr, T> use, T none)
    {
        CoInitializeEx(0, 0);
        void** all = null, device = null, volume = null;
        try
        {
            if (CoCreateInstance(Enumerator, 0, 23, IEnumerator, out all) < 0) return none;
            if (((delegate* unmanaged<void**, int, int, void***, int>)(*(void***)all)[4])(all, 0, 1, &device) < 0) return none;
            Guid id = IVolume;
            if (((delegate* unmanaged<void**, Guid*, int, void*, void***, int>)(*(void***)device)[3])(device, &id, 23, null, &volume) < 0) return none;
            return use((IntPtr)volume);
        }
        finally { Free(volume); Free(device); Free(all); }
    }
    static void Free(void** p) { if (p != null) ((delegate* unmanaged<void**, uint>)(*(void***)p)[2])(p); }

    // De 0 a 100. Nulo se não há saída de som.
    public static (int Level, bool Mute)? Get() => With<(int, bool)?>(v =>
    {
        float level; int mute;
        void** p = (void**)v;
        if (((delegate* unmanaged<void**, float*, int>)(*(void***)p)[9])(p, &level) < 0) return null;
        ((delegate* unmanaged<void**, int*, int>)(*(void***)p)[15])(p, &mute);
        return ((int)Math.Round(level * 100), mute != 0);
    }, null);
    public static void Set(int level)
    {
        if (Rehearsal.Did("volume " + level)) return;
        With(v => { void** p = (void**)v; return ((delegate* unmanaged<void**, float, Guid*, int>)(*(void***)p)[7])(p, Math.Clamp(level, 0, 100) / 100f, null); }, 0);
    }
    public static void Mute(bool on)
    {
        if (Rehearsal.Did("mudo " + on)) return;
        With(v => { void** p = (void**)v; return ((delegate* unmanaged<void**, int, Guid*, int>)(*(void***)p)[14])(p, on ? 1 : 0, null); }, 0);
    }
    [DllImport("ole32.dll")] static extern int CoInitializeEx(IntPtr r, uint how);
    [DllImport("ole32.dll")] static extern int CoCreateInstance(in Guid cls, IntPtr outer, uint where, in Guid iid, out void** o);
}

// Energia do PC. Desligar e reiniciar deixam os programas fecharem por conta própria, sem forçar.
// Abrir junto com o Windows. Quem manda é o registro, porque o Gerenciador de Tarefas também mexe nele.
public static class Startup
{
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Allowed = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", Name = "NovaLauncher";
    public static readonly string[] Names = ["Desligado", "Aberto", "Minimizado"];
    public static int Now { get; private set; }
    public static void Read()
    {
        Now = 0;
        try
        {
            using var run = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Run);
            using var allowed = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Allowed);
            // Ímpar no primeiro byte: a pessoa desligou no Gerenciador de Tarefas.
            if (run?.GetValue(Name) is not string line || !line.Contains(Environment.ProcessPath!, StringComparison.OrdinalIgnoreCase) || allowed?.GetValue(Name) is byte[] { Length: > 0 } b && b[0] % 2 == 1) return;
            Now = line.Contains("--quieto") ? 2 : 1;
        }
        catch (Exception e) { Store.Log("iniciar com o Windows", e); }
    }
    public static void Set(int mode)
    {
        try
        {
            using var run = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Run);
            using var allowed = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Allowed, true);
            if (mode == 0) run.DeleteValue(Name, false);
            else run.SetValue(Name, $"\"{Environment.ProcessPath}\" --inicio" + (mode == 2 ? " --quieto" : ""));
            allowed?.DeleteValue(Name, false);
        }
        catch (Exception e) { Store.Log("iniciar com o Windows", e); }
        Read();
    }
}

public static class Power
{
    public static void Do(string what)
    {
        if (Rehearsal.Did(what)) return;
        if (what == "suspender") { Allow(); if (!SetSuspendState(false, false, false)) Store.Log(what, new System.ComponentModel.Win32Exception()); return; }
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), what == "reiniciar" ? "/r /t 0" : "/s /t 0") { UseShellExecute = false, CreateNoWindow = true })?.Dispose();
    }
    static void Allow()
    {
        if (!OpenProcessToken(-1, 0x28, out IntPtr t)) return;
        var p = new Privilege { Count = 1, Attributes = 2 };
        if (LookupPrivilegeValueW(null, "SeShutdownPrivilege", out p.Id)) AdjustTokenPrivileges(t, false, ref p, 0, 0, 0);
        CloseHandle(t);
    }
    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct Privilege { public int Count; public long Id; public int Attributes; }
    [DllImport("powrprof.dll", SetLastError = true)] static extern bool SetSuspendState(bool hibernate, bool force, bool noWake);
    [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern bool LookupPrivilegeValueW(string? system, string name, out long id);
    [DllImport("advapi32.dll")] static extern bool AdjustTokenPrivileges(IntPtr t, bool off, ref Privilege p, int size, IntPtr old, IntPtr need);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
}

// O que o PC está fazendo, só enquanto o menu rápido está aberto. A placa de vídeo é lida pelo driver da NVIDIA; nas outras, não aparece.
public unsafe class Meter
{
    static ulong _idle, _total;
    // Marca o ponto de partida do uso do processador: assim, ao abrir o menu, o número já sai pronto.
    public static void Tick() { GetSystemTimes(out _idle, out ulong k, out ulong u); _total = k + u; }
    IntPtr _lib, _gpu;
    delegate* unmanaged<IntPtr, uint*, int> _use;
    delegate* unmanaged<IntPtr, int, uint*, int> _heat;

    public List<(string Name, string Value)> Read(int game)
    {
        var o = new List<(string, string)>();
        if (Fps(game) is { } fps) o.Add(("FPS", fps.ToString()));
        GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
        ulong total = kernel + user;
        if (_total != 0 && total > _total) o.Add(("CPU", $"{Math.Clamp(100 - (idle - _idle) * 100 / (total - _total), 0, 100)}%"));
        (_idle, _total) = (idle, total);
        if (Gpu() is { } gpu) { o.Add(("GPU", gpu.Use + "%")); if (gpu.Heat > 0) o.Add(("", gpu.Heat + " °C")); }
        var m = new Memory { Size = 64 };
        if (GlobalMemoryStatusEx(ref m)) o.Add(("Memória", $"{(m.Total - m.Free) / 1073741824.0:0.0} GB"));
        return o;
    }

    (uint Use, uint Heat)? Gpu()
    {
        if (_lib == 0)
        {
            _lib = -1;
            if (!NativeLibrary.TryLoad(Path.Combine(Environment.SystemDirectory, "nvml.dll"), out IntPtr lib)) return null;
            IntPtr F(string n) => NativeLibrary.TryGetExport(lib, n, out IntPtr f) ? f : 0;
            IntPtr init = F("nvmlInit_v2"), get = F("nvmlDeviceGetHandleByIndex_v2"), use = F("nvmlDeviceGetUtilizationRates"), heat = F("nvmlDeviceGetTemperature");
            IntPtr gpu;
            if (init == 0 || get == 0 || use == 0 || heat == 0 || ((delegate* unmanaged<int>)init)() != 0 || ((delegate* unmanaged<uint, IntPtr*, int>)get)(0, &gpu) != 0) return null;
            _lib = lib; _gpu = gpu; _use = (delegate* unmanaged<IntPtr, uint*, int>)use; _heat = (delegate* unmanaged<IntPtr, int, uint*, int>)heat;
        }
        if (_gpu == 0) return null;
        uint* u = stackalloc uint[2]; uint h = 0;
        if (_use(_gpu, u) != 0) return null;
        if (_heat(_gpu, 0, &h) != 0) h = 0;
        return (u[0], h);
    }
    public void Close()
    {
        if (_lib is 0 or -1) return;
        if (NativeLibrary.TryGetExport(_lib, "nvmlShutdown", out IntPtr f)) ((delegate* unmanaged<int>)f)();
        NativeLibrary.Free(_lib);
        (_lib, _gpu) = (0, 0);
    }

    // O FPS só de quem já o mede: o RTSS, se estiver aberto, publica o de cada jogo.
    int? Fps(int game)
    {
        if (game == 0) return null;
        try
        {
            using var f = MemoryMappedFile.OpenExisting("RTSSSharedMemoryV2", MemoryMappedFileRights.Read);
            using var v = f.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
            if (v.ReadUInt32(0) != 0x52545353) return null;
            uint size = v.ReadUInt32(8), at = v.ReadUInt32(12), n = Math.Min(v.ReadUInt32(16), 1024);
            for (uint i = 0; i < n; i++)
            {
                long e = at + (long)i * size;
                if (e + 280 > v.Capacity) break;
                if (v.ReadUInt32(e) != game) continue;
                uint t0 = v.ReadUInt32(e + 268), t1 = v.ReadUInt32(e + 272), frames = v.ReadUInt32(e + 276);
                return t1 > t0 && unchecked((uint)Environment.TickCount - t1) < 3000 ? (int)Math.Round(frames * 1000.0 / (t1 - t0)) : null;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { }
        return null;
    }

    struct Memory { public uint Size, Load; public ulong Total, Free, PageTotal, PageFree, VirtualTotal, VirtualFree, Extended; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory m);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
}
