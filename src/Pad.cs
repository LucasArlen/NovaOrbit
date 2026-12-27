using System.Runtime.InteropServices;

namespace NovaLauncher;

// Controle pelo XInput; os de PlayStation chegam por Sony.cs. Uma linha própria só lê enquanto a janela está na frente.
public class Pad(Action<Act> send)
{
    [StructLayout(LayoutKind.Sequential)]
    struct State { public uint Packet; public ushort Buttons; public byte Lt, Rt; public short Lx, Ly, Rx, Ry; }
    // A mesma leitura de sempre, mas que também informa o botão Home (0x400).
    [DllImport("xinput1_4.dll", EntryPoint = "#100")] static extern uint XInputGetState(uint index, out State s);
    const int Home = 0x400, Both = 0x20 | 0x10;
    public static bool Guide => How is 0 or 1;
    static int How => Store.All.Look.Quick; // abre o menu rápido com: 0 os dois, 1 Home, 2 View + Menu, 3 nenhum
    static bool ByHome => How is 0 or 1;
    static bool ByBoth => How is 0 or 2;
    static volatile int _last = -1; // o controle em uso
    static volatile int _kind;
    public static int Kind => _kind; // o último usado: 0 Xbox, 4 ou 5 PlayStation
    public static Action? Changed;
    static long _sonyAt;
    // Só para testes: um arquivo com o número dos botões, no lugar do controle.
    static readonly string? Fake = Environment.GetEnvironmentVariable("NOVA_CONTROLE");
    public static bool Faking => Fake != null; // uma prova fora da tela nunca escuta o controle da pessoa
    static bool Faked(out int b) { b = 0; if (Fake == null) return false; try { using var f = new FileStream(Fake, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); using var r = new StreamReader(f); int.TryParse(r.ReadToEnd(), out b); } catch (IOException) { } return true; }

    // Todos os controles ligados, como se fossem um: a Steam às vezes cria um segundo, virtual, e o Home só chega por um deles.
    class All(int every)
    {
        int _on; long _seek;
        public bool Any => _on != 0 || Sony.Units.Length > 0 || Fake != null;
        public bool Read(out State s)
        {
            s = default;
            if (Faked(out int fake)) { s.Buttons = (ushort)fake; return true; }
            // Procurar em portas vazias é caro: só de vez em quando.
            bool seek = Environment.TickCount64 >= _seek;
            if (seek) _seek = Environment.TickCount64 + every;
            for (int i = 0; i < 4; i++)
            {
                if ((_on & 1 << i) == 0 && !seek) continue;
                if (XInputGetState((uint)i, out var one) != 0) { _on &= ~(1 << i); continue; }
                _on |= 1 << i;
                if (one.Buttons != 0 || _last < 0 || (_on & 1 << _last) == 0) _last = i;
                s.Buttons |= one.Buttons;
                s.Lt = Math.Max(s.Lt, one.Lt); s.Rt = Math.Max(s.Rt, one.Rt);
                if (Math.Abs((int)one.Lx) > Math.Abs((int)s.Lx)) s.Lx = one.Lx;
                if (Math.Abs((int)one.Ly) > Math.Abs((int)s.Ly)) s.Ly = one.Ly;
            }
            return Join(ref s, _on != 0);
        }
    }

    // Os de PlayStation entram na mesma soma. Se outro programa também os mostra como Xbox, os dois apertos viram um só.
    static bool Join(ref State s, bool xbox)
    {
        int was = _kind; long now = Environment.TickCount64; bool mine = s.Buttons != 0;
        var units = Sony.Units;
        foreach (var u in units)
        {
            if (u.Buttons != 0) { _kind = u.Kind; _sonyAt = now; }
            else if (!xbox && _kind == 0) _kind = u.Kind;
            s.Buttons |= (ushort)u.Buttons;
            s.Lt = Math.Max(s.Lt, u.Lt); s.Rt = Math.Max(s.Rt, u.Rt);
            if (Math.Abs((int)u.Lx) > Math.Abs((int)s.Lx)) s.Lx = u.Lx;
            if (Math.Abs((int)u.Ly) > Math.Abs((int)s.Ly)) s.Ly = u.Ly;
        }
        if (_kind != 0 && mine && now - _sonyAt > 500) _kind = 0;
        if (_kind != was) Changed?.Invoke();
        return xbox || units.Length > 0;
    }

    // Espera a pessoa soltar os botões, para o jogo não ouvir o aperto que fechou o menu.
    public static void Idle(int ms)
    {
        var all = new All(ms * 2);
        for (long end = Environment.TickCount64 + ms; Environment.TickCount64 < end && all.Read(out State s) && s.Buttons != 0;) Thread.Sleep(5);
    }

    // --- bateria: o Windows informa em quatro níveis, e nem todo controle informa ---
    public record Charge(string Text, string Glyph, bool Low, bool Wired);
    struct Cell { public byte Type, Level; }
    [DllImport("xinput1_4.dll")] static extern uint XInputGetBatteryInformation(uint index, byte what, out Cell c);
    static Charge? _charge; static long _charged = long.MinValue / 2; static int _of = -1;
    public static Charge? Battery()
    {
        if (_kind != 0 && Sony.Units.FirstOrDefault(u => u.Kind == _kind) is { } unit)
            return unit.Charge < 0 ? null : Told(unit.Wired ? (byte)1 : (byte)3, (byte)(unit.Charge switch { 0 => 0, <= 2 => 1, <= 6 => 2, _ => 3 }));
        long now = Environment.TickCount64;
        if (now - _charged < 20_000 && _of == _last) return _charge;
        (_charged, _of) = (now, _last);
        var c = new Cell();
        if (Environment.GetEnvironmentVariable("NOVA_BATERIA")?.Split(',') is [var a, var b]) c = new Cell { Type = byte.Parse(a), Level = byte.Parse(b) };
        else if (_last < 0 || XInputGetBatteryInformation((uint)_last, 0, out c) != 0) return _charge = null;
        return _charge = Told(c.Type, c.Level);
    }
    static Charge? Told(byte type, byte level) => type switch
    {
        1 => new Charge("Controle com fio", "\uE7FC", false, true),
        2 or 3 => level switch { 0 => new("Bateria acabando", "\uE850", true, false), 1 => new("Bateria baixa", "\uE852", true, false), 2 => new("Bateria média", "\uE855", false, false), _ => new("Bateria cheia", "\uE83F", false, false) },
        _ => null
    };

    // Para a barra do menu rápido, que tem o seu próprio ritmo. O que já estava apertado ao abrir não conta.
    public class Reader
    {
        int _before = -1;
        long _next;
        Act? _held;
        readonly All _all = new(1500);
        public List<Act> Read()
        {
            var o = new List<Act>();
            if (!_all.Read(out State s)) return o;
            int b = s.Buttons;
            if (_before < 0) { _before = b; _held = Way(s); _next = long.MaxValue; }
            bool New(int bit) => (b & bit) != 0 && (_before & bit) == 0;
            if (New(Home) || (b & Both) == Both && (_before & Both) != Both) o.Add(Act.Quick);
            else { if (New(0x1000)) o.Add(Act.Play); if (New(0x2000)) o.Add(Act.Back); }
            _before = b;
            Act? dir = Way(s);
            if (dir != _held) { _held = dir; _next = Environment.TickCount64 + 340; if (dir is { } d) o.Add(d); }
            else if (dir is { } r && Environment.TickCount64 >= _next) { _next = Environment.TickCount64 + 95; o.Add(r); }
            return o;
        }
    }
    const int Dead = 16000;
    static Act? Way(State s) => (s.Buttons & 4) != 0 || s.Lx < -Dead && Math.Abs((int)s.Lx) > Math.Abs((int)s.Ly) ? Act.Left
        : (s.Buttons & 8) != 0 || s.Lx > Dead && Math.Abs((int)s.Lx) > Math.Abs((int)s.Ly) ? Act.Right
        : (s.Buttons & 1) != 0 || s.Ly > Dead ? Act.Up
        : (s.Buttons & 2) != 0 || s.Ly < -Dead ? Act.Down
        : s.Lt > 100 ? Act.PageUp : s.Rt > 100 ? Act.PageDown : null;

    public readonly ManualResetEventSlim Active = new(false);
    public Func<bool> Mine = () => true;
    static readonly (int Bit, Act Act)[] Buttons = [(0x1000, Act.Play), (0x2000, Act.Back), (0x4000, Act.Favorite), (0x8000, Act.Search), (0x10, Act.Menu), (0x20, Act.Look), (0x80, Act.Look), (0x100, Act.Previous), (0x200, Act.Next)];

    [DllImport("xinput1_4.dll")] static extern uint XInputSetState(uint index, ref uint motors);

    // Durante a partida, para o acompanhante: Home ou um toque em View + Menu abre o menu rápido; segurar os dois por 2 s pede para fechar o jogo.
    public class Hold
    {
        int _before = 0xFFFF;
        long _since = -1;
        bool _fired = true;
        readonly All _all = new(2500);
        public bool Connected => _all.Any;
        public bool Holding => _since >= 0 && !_fired;

        int Buttons() => _all.Read(out State s) ? s.Buttons : 0;

        // Uma vez por aperto. Para repetir, é preciso soltar.
        public (bool Menu, bool Close) Read(bool listening)
        {
            if (!listening) { _since = -1; _fired = true; _before = 0xFFFF; return default; }
            int b = Buttons();
            bool home = (b & Home) != 0 && (_before & Home) == 0;
            _before = b;
            if (home && ByHome) return (true, false);
            long now = Environment.TickCount64;
            if ((b & Both) == Both)
            {
                if (_since < 0) { _since = now; }
                if (_fired || now - _since < 2000) return default;
                _fired = true;
                return (false, true);
            }
            bool tap = _since >= 0 && !_fired && now - _since < 700;
            _since = -1; _fired = false;
            return (tap && ByBoth, false);
        }

        // Um toque de vibração: "entendi".
        public void Buzz()
        {
            if (_last < 0 || Fake != null) return;
            uint slot = (uint)_last, on = 0x6000_6000, off = 0;
            XInputSetState(slot, ref on);
            Thread.Sleep(180);
            XInputSetState(slot, ref off);
        }
    }

    // Vibração curta, na linha que já cuida do controle. Só para quem está com ele na mão.
    volatile uint _buzz; volatile int _buzzMs;
    public void Buzz(ushort low, ushort high, int ms) { _buzzMs = ms; _buzz = low | (uint)high << 16; }

    public void Start() => new Thread(Loop) { IsBackground = true, Name = "controle" }.Start();

    void Loop()
    {
        int before = 0;
        Act? held = null;
        long next = 0, quiet = 0;
        uint shaking = 0;
        var all = new All(1500);
        while (true)
        {
            if (!Active.IsSet && quiet == 0) { Active.Wait(); before = -1; held = null; }
            long now = Environment.TickCount64;
            if (!all.Read(out State s)) { quiet = 0; before = -1; Thread.Sleep(100); continue; }
            if (Fake != null) _buzz = 0;
            if (_buzz != 0) { uint on = _buzz; _buzz = 0; shaking = (uint)Math.Max(0, _last); XInputSetState(shaking, ref on); quiet = now + _buzzMs; }
            else if (quiet != 0 && now >= quiet) { uint off = 0; XInputSetState(shaking, ref off); quiet = 0; }
            if (!Active.IsSet) { Thread.Sleep(8); continue; }
            // Com o menu aberto, ou outra janela na frente, o controle não é da Órbita. O que estiver apertado na volta não conta.
            if (!Mine()) { before = -1; held = null; Thread.Sleep(15); continue; }
            // Ao voltar para a janela, ignora o que já estava apertado.
            if (before < 0) { before = s.Buttons; held = Way(s); next = long.MaxValue; }
            if ((s.Buttons & Home) != 0 && (before & Home) == 0) send(Act.Home);
            else if (ByBoth && (s.Buttons & Both) == Both && (before & Both) != Both) send(Act.Quick);
            else foreach (var (bit, act) in Buttons) if ((s.Buttons & bit) != 0 && (before & bit) == 0) send(act);
            before = s.Buttons;
            Act? dir = Way(s);
            if (dir != held) { held = dir; next = now + 340; if (dir is { } d) send(d); }
            else if (dir is { } r && now >= next) { next = now + 95; send(r); }
            Thread.Sleep(8);
        }
    }
}
