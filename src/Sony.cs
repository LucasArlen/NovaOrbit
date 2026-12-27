using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace NovaLauncher;

// DualSense e DualShock 4 lidos direto do Windows, por cabo ou Bluetooth. Só escuta: não envia nada ao controle
// nem impede outro programa de usá-lo.
public static class Sony
{
    public class Unit
    {
        public required string Path; public int Kind; // 4 ou 5
        public volatile int Buttons, Charge = -1; // nos mesmos números do XInput; a carga vai de 0 a 10
        public volatile bool Wired;
        public volatile byte Lt, Rt; public volatile short Lx, Ly;
    }

    static volatile Unit[] _units = [];
    static int _started;
    public static Unit[] Units { get { if (Interlocked.Exchange(ref _started, 1) == 0) new Thread(Seek) { IsBackground = true, Name = "procura controles" }.Start(); return _units; } }

    // Só os controles: headsets e outros aparelhos da Sony ficam de fora.
    static int Model(string path)
    {
        string p = path.ToLowerInvariant();
        if (!p.Contains("vid_054c&pid_") && !p.Contains("vid&0002054c_pid&")) return 0;
        string id = p[(p.IndexOf("pid", StringComparison.Ordinal) + 4)..];
        return id.Length < 4 ? 0 : id[..4] switch { "0ce6" or "0df2" => 5, "05c4" or "09cc" or "0ba0" => 4, _ => 0 };
    }

    static void Seek()
    {
        while (true)
        {
            try
            {
                foreach (string path in Paths())
                    if (Model(path) is not 0 and var kind && !_units.Any(u => u.Path == path) && Open(path) is { } h)
                    {
                        var u = new Unit { Path = path, Kind = kind };
                        lock (Gate) _units = [.. _units, u];
                        new Thread(() => Listen(h, u)) { IsBackground = true, Name = "controle PlayStation" }.Start();
                    }
            }
            catch (Exception e) { Store.Log("procurar controles", e); return; }
            Thread.Sleep(2500);
        }
    }
    static readonly Lock Gate = new();

    static unsafe void Listen(SafeFileHandle h, Unit u)
    {
        var data = new byte[1024];
        int size = Length(h);
        using (h)
            fixed (byte* p = data)
                while (ReadFile(h, p, (uint)size, out uint got, 0)) if (got > 0) Feed(u, data.AsSpan(0, (int)got), size != 64);
        // Desligado ou sem bateria: nada pode ficar "apertado".
        lock (Gate) _units = [.. _units.Where(x => x != u)];
    }

    // Um relato do controle. O começo muda com o modelo e com a ligação; por Bluetooth há também um relato curto, sem a bateria.
    public static void Feed(Unit u, ReadOnlySpan<byte> d, bool wireless)
    {
        if (d.Length < 10) return;
        bool five = u.Kind == 5, full = five && (d[0] == 0x31 || d[0] == 1 && !wireless);
        int at = d[0] switch { 1 => 1, 0x31 when five => 2, 0x11 when !five => 3, _ => -1 };
        if (at < 0 || d.Length < at + 10) { if (at != 1 || d.Length < 10) return; }
        int press = at + (full ? 7 : 4), pull = at + (full ? 4 : 7);
        byte a = d[press], b = d[press + 1], c = d[press + 2];
        int o = (a & 15) switch { 0 => 1, 1 => 9, 2 => 8, 3 => 10, 4 => 2, 5 => 6, 6 => 4, 7 => 5, _ => 0 }; // cima 1, baixo 2, esquerda 4, direita 8
        void On(int from, int bit, int to) { if ((from & bit) != 0) o |= to; }
        On(a, 0x20, 0x1000); On(a, 0x40, 0x2000); On(a, 0x10, 0x4000); On(a, 0x80, 0x8000);
        On(b, 1, 0x100); On(b, 2, 0x200); On(b, 0x10, 0x20); On(b, 0x20, 0x10); On(b, 0x40, 0x40); On(b, 0x80, 0x80);
        On(c, 1, 0x400);
        u.Lx = (short)((d[at] - 128) * 256); u.Ly = (short)Math.Min(32767, (127 - d[at + 1]) * 256);
        u.Lt = d[pull]; u.Rt = d[pull + 1];
        u.Buttons = o;
        int cell = at + (five ? 52 : 29);
        if ((five ? full : d[0] == 0x11 || !wireless) && d.Length > cell)
        {
            u.Charge = Math.Min(10, d[cell] & 15);
            u.Wired = five ? d[cell] >> 4 is 1 or 2 : (d[cell] & 16) != 0;
        }
    }

    // --- Windows ---
    static readonly Guid Hid = new("4d1e55b2-f16f-11cf-88cb-001111000030");
    static unsafe string[] Paths()
    {
        Guid g = Hid;
        if (CM_Get_Device_Interface_List_SizeW(out uint n, ref g, 0, 0) != 0 || n < 2) return [];
        var b = new char[n];
        fixed (char* p = b) if (CM_Get_Device_Interface_ListW(ref g, 0, p, n, 0) != 0) return [];
        return new string(b).Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }
    public static void Rehearse(Unit? u) { _started = 1; _units = u == null ? [] : [u]; }
    public static int Listed => Paths().Length;
    public static int Known => Paths().Count(p => Model(p) != 0);
    public static int Which(string path) => Model(path);

    static SafeFileHandle? Open(string path)
    {
        var h = CreateFileW(path, 0x80000000, 3, 0, 3, 0, 0);
        if (!h.IsInvalid) return h;
        h.Dispose(); return null;
    }
    static unsafe int Length(SafeFileHandle h)
    {
        if (!HidD_GetPreparsedData(h, out nint data)) return 64;
        var caps = stackalloc ushort[64]; // HIDP_CAPS: uso, página, tamanho do relato...
        HidP_GetCaps(data, caps); HidD_FreePreparsedData(data);
        return Math.Clamp((int)caps[2], 10, 1024);
    }

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_Interface_List_SizeW(out uint n, ref Guid g, nint id, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern unsafe int CM_Get_Device_Interface_ListW(ref Guid g, nint id, char* list, uint n, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFileW(string name, uint access, uint share, nint sec, uint how, uint flags, nint template);
    [DllImport("kernel32.dll", SetLastError = true)] static extern unsafe bool ReadFile(SafeFileHandle h, byte* to, uint size, out uint got, nint overlapped);
    [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out nint data);
    [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(nint data);
    [DllImport("hid.dll")] static extern unsafe int HidP_GetCaps(nint data, ushort* caps);
}

// O nome de cada botão como está escrito no controle da pessoa. No código, valem sempre os do Xbox.
public static class Keys
{
    static int Kind => Store.All.Look.Pad switch { 1 => 0, 2 => Pad.Kind == 4 ? 4 : 5, _ => Pad.Kind };
    public const string Signs = "✕○□△☰⧉◄";
    public static string Name(string key) => key == "Guide" ? Guide : Kind == 0
        ? key switch { "Menu" => "☰", "View" => "⧉", _ => key }
        : key switch { "A" => "✕", "B" => "○", "X" => "□", "Y" => "△", "Menu" => "Options", "View" => Kind == 4 ? "Share" : "Create", _ => key.Replace("LB", "L1").Replace("RB", "R1").Replace("LT", "L2").Replace("RT", "R2") };
    public static string Guide => Kind == 0 ? "Botão Xbox" : "Botão PS";
    public static string Both => Name("View") + " + " + Name("Menu");
}
