using System.Runtime.InteropServices;

namespace NovaLauncher;

// Cobre uma janelinha que insiste em ficar no topo. A cortina pertence a ela, e o Windows mantém toda janela
// logo acima da sua dona: as duas sobem juntas, sem disputa e sem piscar. Some junto com a dona.
public sealed unsafe class Curtain
{
    volatile IntPtr _self;
    volatile bool _closed;
    readonly IntPtr _owner;

    readonly Win.Area _area;

    public Curtain(IntPtr owner) : this(owner, default) { }
    // Sem dona: cobre uma tela inteira, na passagem do jogo de volta para o Nova.
    // Já nasce pronta e escondida: na hora, é só mostrar.
    public Curtain(Win.Area area) : this(0, area) { }
    volatile bool _shown;
    // Logo atrás do jogo, onde ninguém vê: quando ele some, a tela já está coberta.
    public bool Wait(IntPtr game) => _self != 0 && SetWindowPos(_self, game, 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x40);
    public void Hide() { if (_self != 0) ShowWindow(_self, 0); }
    public void Show() { _shown = true; if (_self != 0) SetWindowPos(_self, -1, 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x40); }
    Curtain(IntPtr owner, Win.Area area)
    {
        _owner = owner;
        _area = area;
        // Linha própria: o Windows liga a entrada das duas janelas, e um jogo travado não pode travar o Nova.
        new Thread(Loop) { IsBackground = true, Name = "cortina" }.Start();
    }

    void Loop()
    {
        const uint noActivate = 0x08000000, tool = 0x80, through = 0x20, top = 0x8;
        Rect r;
        if (_owner == 0) r = new Rect { L = _area.L, T = _area.T, R = _area.L + _area.W, B = _area.T + _area.H };
        else if (!GetWindowRect(_owner, out r)) return;
        IntPtr h;
        fixed (char* name = "NovaCortina")
        {
            var c = new WndClass { Proc = &Proc, Instance = GetModuleHandleW(null), Background = CreateSolidBrush(0x000D0C0B), Name = name };
            RegisterClassW(&c);
            h = CreateWindowExW(noActivate | tool | (_owner == 0 ? 0 : through) | top, name, name, 0x80000000, r.L, r.T, r.R - r.L, r.B - r.T, _owner, 0, c.Instance, 0);
        }
        if (h == 0) return;
        _self = h;
        if (_owner != 0) ShowWindow(h, 8); else if (_shown) Show();
        if (_closed) Close();
        while (GetMessageW(out var m, 0, 0, 0) > 0) DispatchMessageW(ref m);
        _self = 0;
    }

    public void Follow()
    {
        if (_owner != 0 && _self != 0 && GetWindowRect(_owner, out var r)) SetWindowPos(_self, 0, r.L, r.T, r.R - r.L, r.B - r.T, 0x4 | 0x10 | 0x4000);
    }

    public void Close() { _closed = true; if (_self != 0) PostMessageW(_self, 0x10, 0, 0); }

    [UnmanagedCallersOnly]
    static nint Proc(IntPtr h, uint m, nint w, nint l)
    {
        if (m == 2) { PostQuitMessage(0); return 0; }
        return DefWindowProcW(h, m, w, l);
    }

    struct Rect { public int L, T, R, B; }
    struct Message { public IntPtr H; public uint M; public nint W, L; public uint Time; public int X, Y, Extra; }
    struct WndClass { public uint Style; public delegate* unmanaged<IntPtr, uint, nint, nint, nint> Proc; public int A, B; public IntPtr Instance, Icon, Cursor, Background; public char* Menu, Name; }
    [DllImport("user32.dll")] static extern ushort RegisterClassW(WndClass* c);
    [DllImport("user32.dll")] static extern IntPtr CreateWindowExW(uint ex, char* cls, char* title, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr p);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Rect r);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, uint f);
    [DllImport("user32.dll")] static extern int GetMessageW(out Message m, IntPtr h, uint a, uint b);
    [DllImport("user32.dll")] static extern nint DispatchMessageW(ref Message m);
    [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, uint m, nint w, nint l);
    [DllImport("user32.dll")] static extern nint DefWindowProcW(IntPtr h, uint m, nint w, nint l);
    [DllImport("user32.dll")] static extern void PostQuitMessage(int c);
    [DllImport("gdi32.dll")] static extern IntPtr CreateSolidBrush(uint c);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandleW(char* n);
}
