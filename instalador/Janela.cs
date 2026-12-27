using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Win32;
using IOPath = System.IO.Path;

[assembly: AssemblyTitle("NovaLauncher")]
[assembly: AssemblyProduct("NovaLauncher")]
[assembly: AssemblyCompany("Lucas Arlen")]

// A janela do instalador e a do removedor. Quem copia e apaga os arquivos é o Inno Setup, escondido por trás dela.
// Com o instalador dentro, instala; sem ele, remove.
public class Janela : Window
{
#if PROVA || ENSAIO
    const string Id = "{11111111-2222-4333-8444-555555555555}";
#endif
#if PROVA
    static readonly string Lab = Environment.GetEnvironmentVariable("NOVA_PROVA");
    static readonly string Data = IOPath.Combine(Lab, "dados_prova");
#else
#if !ENSAIO
    const string Id = "{7B0C6E52-3A0E-4C57-9C41-5E0D1E0A7F10}";
#endif
    static readonly string Data = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NovaLauncher");
#endif
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Id + "_is1", Remover = "NovaLauncher-Remover.exe";
    static readonly string Desktop = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "NovaLauncher.lnk");
    static readonly Assembly Me = typeof(Janela).Assembly;
    static readonly bool Installs = Me.GetManifestResourceNames().Contains("interno.exe");

    readonly FrameworkElement root;
    readonly System.Windows.Shapes.Path ring;
    readonly UIElement glow;
    double shown = 1, goal = 1, light = 0.5;
    bool busy, done, update;
    TimeSpan last;

    static string Version { get { Version v = Me.GetName().Version; return v.Major + "." + v.Minor + "." + v.Build; } }
    static string Folder
    {
        get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key)) { string f = k == null ? null : k.GetValue("InstallLocation") as string; return string.IsNullOrEmpty(f) ? null : f.TrimEnd('\\'); } }
    }
    static string Exe { get { string f = Folder; return f == null ? null : IOPath.Combine(f, "NovaLauncher.exe"); } }

    public Janela()
    {
        using (Stream s = Me.GetManifestResourceStream("Janela.xaml")) root = (FrameworkElement)XamlReader.Load(s);
        using (Stream s = Me.GetManifestResourceStream("nova.ico")) Icon = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        Content = root;
        Title = Installs ? "Instalar o NovaLauncher" : "Remover o NovaLauncher";
        SizeToContent = SizeToContent.WidthAndHeight; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.CanMinimize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = new SolidColorBrush(Color.FromRgb(11, 12, 13));
        ring = Get<System.Windows.Shapes.Path>("Ring"); glow = Get<UIElement>("Glow");
        update = Installs && Exe != null && File.Exists(Exe);
        Get<TextBlock>("Head").Text = "NovaLauncher";
        Hide("KeepRow", Installs); Hide("LinkRow", !Installs); Hide("ModeRow", !Installs || File.Exists(IOPath.Combine(Data, "biblioteca.json")));
        Get<CheckBox>("Link").IsChecked = !update || File.Exists(Desktop);
        Get<CheckBox>("Keep").Click += delegate { Say(); };
        Get<Button>("Go").Click += delegate { if (busy) return; if (done) Finish(); else Begin(); };
        Get<Button>("Shut").Click += delegate { Close(); };
        MouseLeftButtonDown += delegate { DragMove(); };
        Closing += delegate(object o, System.ComponentModel.CancelEventArgs e) { e.Cancel = busy; };
#if ENSAIO
        WindowStartupLocation = WindowStartupLocation.Manual; Left = Top = -9000; ShowActivated = ShowInTaskbar = false;
#endif
        Say();
        Draw();
        CompositionTarget.Rendering += Step;
    }

    T Get<T>(string name) where T : class { return (T)root.FindName(name); }
    void Hide(string name, bool off) { if (off) Get<UIElement>(name).Visibility = Visibility.Collapsed; }
    void Tell(string text, bool warn) { TextBlock t = Get<TextBlock>("About"); t.Text = text; t.Foreground = new SolidColorBrush(warn ? Color.FromRgb(0xF0, 0x60, 0x4D) : Color.FromRgb(0xA3, 0xA6, 0xA6)); }

    void Say()
    {
        bool keep = Get<CheckBox>("Keep").IsChecked == true;
        if (Installs) Tell(update ? "Versão " + Version + ". Seus dados e ajustes ficam como estão." : "Todos os seus jogos num lugar só", false);
        else Tell(keep ? "Os jogos não são afetados, e seus dados ficam guardados." : "Os jogos não são afetados, mas seus dados serão apagados.", !keep);
        Get<Button>("Go").Content = Installs ? update ? "Atualizar" : "Instalar" : "Remover";
    }

    // --- o eclipse ---
    void Step(object o, EventArgs e)
    {
        TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
        double dt = Math.Min(0.05, (now - last).TotalSeconds); last = now;
        double before = shown, was = light;
        shown += (goal - shown) * (1 - Math.Exp(-dt * 5));
        if (Math.Abs(goal - shown) < 0.002) shown = goal;
        light += ((done && Installs ? 1 : 0.2 + 0.3 * shown) - light) * (1 - Math.Exp(-dt * 4));
        if (shown != before || Math.Abs(light - was) > 0.0005) Draw();
    }
    void Draw()
    {
        const double r = 80, c = 84;
        glow.Opacity = light;
        ring.Visibility = shown > 0.004 ? Visibility.Visible : Visibility.Hidden;
        if (shown >= 0.999) { ring.Data = new EllipseGeometry(new Point(c, c), r, r); return; }
        double a = shown * 2 * Math.PI;
        PathFigure f = new PathFigure { StartPoint = new Point(c, c - r) };
        f.Segments.Add(new ArcSegment(new Point(c + r * Math.Sin(a), c - r * Math.Cos(a)), new Size(r, r), 0, a > Math.PI, SweepDirection.Clockwise, true));
        ring.Data = new PathGeometry(new[] { f });
    }

    // --- instalar e remover ---
    void Begin()
    {
        busy = true;
        Get<UIElement>("Options").Visibility = Visibility.Hidden;
        Get<Button>("Go").IsEnabled = Get<Button>("Shut").IsEnabled = false;
        Tell(Installs ? update ? "Atualizando" : "Instalando" : "Removendo", false);
        if (Installs) goal = 0;
        bool link = Get<CheckBox>("Link").IsChecked == true, desk = Get<RadioButton>("Desk").IsChecked == true, keep = Get<CheckBox>("Keep").IsChecked == true;
        ThreadPool.QueueUserWorkItem(delegate
        {
            string error;
            try
            {
                Thread.Sleep(Installs ? 700 : 250); // o anel esvazia antes de começar a encher
                error = CloseNova() ? Installs ? Install(link, desk) : Uninstall(keep) : "Há um jogo aberto pelo Nova. Feche o jogo e tente de novo.";
            }
            catch (Exception e) { error = e.Message; }
            Dispatcher.BeginInvoke(new Action(delegate { End(error); }));
        });
    }

    void End(string error)
    {
        busy = false; done = error == null;
        Button go = Get<Button>("Go");
        go.IsEnabled = Get<Button>("Shut").IsEnabled = true;
        if (!done) { goal = 1; Get<UIElement>("Options").Visibility = Visibility.Visible; Tell(error, true); go.Content = "Tentar de novo"; return; }
        goal = Installs ? 1 : 0;
        Tell(Installs ? "Tudo pronto" : "Removido. Até a próxima!", false);
        go.Content = Installs ? "Abrir o Nova" : "Fechar";
    }

    void Finish()
    {
#if !PROVA
        if (Installs) Process.Start(new ProcessStartInfo(Exe) { UseShellExecute = false, WorkingDirectory = Folder }).Dispose();
#endif
        Close();
    }

    // Fecha a janela do Nova com educação. Se sobrar algum, é o acompanhante de uma partida: não se mexe nele.
    static bool CloseNova()
    {
        string exe = Exe;
        if (exe == null) return true;
        List<Process> open = Process.GetProcessesByName("NovaLauncher").Where(p => { try { return string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase); } catch (Exception) { return false; } }).ToList();
        foreach (Process p in open) if (p.MainWindowHandle != IntPtr.Zero) p.CloseMainWindow();
        DateTime end = DateTime.Now.AddSeconds(8);
        while (open.Any(p => !p.HasExited) && DateTime.Now < end) Thread.Sleep(100);
        return open.All(p => p.HasExited);
    }

    string Install(bool link, bool desk)
    {
        bool fresh = !File.Exists(IOPath.Combine(Data, "biblioteca.json"));
        int code = Inner("/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /TASKS=\"" + (link ? "mesa" : "") + "\"", delegate(double v) { Dispatcher.BeginInvoke(new Action(delegate { if (busy) goal = Math.Max(goal, v); })); });
        if (code != 0) return "A instalação não terminou (código " + code + ").";
#if !PROVA
        if (!link && File.Exists(Desktop)) File.Delete(Desktop);
#endif
        // Só na primeira vez: depois, vale o que estiver nos Ajustes.
        if (fresh && desk) { Directory.CreateDirectory(Data); File.WriteAllText(IOPath.Combine(Data, "biblioteca.json"), "{\"Console\":false}"); }
        return null;
    }

    static int Inner(string args, Action<double> progress)
    {
        string dir = IOPath.Combine(IOPath.GetTempPath(), "NovaLauncher-" + Guid.NewGuid().ToString("N")), exe = IOPath.Combine(dir, "interno.exe"), note = IOPath.Combine(dir, "andamento.txt");
        Directory.CreateDirectory(dir);
        try
        {
            using (Stream s = Me.GetManifestResourceStream("interno.exe")) using (FileStream f = File.Create(exe)) s.CopyTo(f);
#if PROVA
            args += " /NOICONS /DIR=\"" + IOPath.Combine(Lab, "instalado") + "\" /destino=\"" + Data + "\"";
#endif
            using (Process p = Process.Start(new ProcessStartInfo(exe, args + " /andamento=\"" + note + "\"") { UseShellExecute = false }))
            {
                while (!p.WaitForExit(60))
                {
                    double v;
                    try { if (File.Exists(note) && double.TryParse(File.ReadAllText(note), out v)) progress(Math.Min(0.96, v / 100)); } catch (IOException) { }
                }
                if (p.ExitCode == 0) Register();
                return p.ExitCode;
            }
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    // Em "Aplicativos instalados", o Windows passa a abrir a nossa janela para remover.
    static void Register()
    {
        string f = Folder;
        if (f == null || !File.Exists(IOPath.Combine(f, Remover))) return;
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key, true)) k.SetValue("UninstallString", "\"" + IOPath.Combine(f, Remover) + "\"");
    }

    string Uninstall(bool keep)
    {
        string f = Folder, un = f == null ? null : IOPath.Combine(f, "unins000.exe");
        if (un == null || !File.Exists(un)) return "O NovaLauncher não está instalado.";
        Dispatcher.BeginInvoke(new Action(delegate { goal = 0; }));
        using (Process p = Process.Start(new ProcessStartInfo(un, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART") { UseShellExecute = false })) p.WaitForExit();
        DateTime end = DateTime.Now.AddSeconds(30);
        while ((Folder != null || File.Exists(un)) && DateTime.Now < end) Thread.Sleep(100);
        if (Folder != null) return "Não foi possível remover tudo. Tente de novo.";
        if (!keep && Directory.Exists(Data)) Directory.Delete(Data, true);
        Thread.Sleep(600);
        return null;
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int what, ref int value, int size);
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        int round = 2, dark = 1; IntPtr h = new WindowInteropHelper(this).Handle;
        DwmSetWindowAttribute(h, 33, ref round, 4); DwmSetWindowAttribute(h, 20, ref dark, 4);
    }

#if PROVA
    // Fora da tela: aperta os botões sozinha e guarda uma foto de cada momento.
    void Rehearse(string prefix)
    {
        WindowStartupLocation = WindowStartupLocation.Manual; Left = Top = -9000; ShowActivated = ShowInTaskbar = false;
        if (Environment.GetEnvironmentVariable("NOVA_APAGA") == "1") { Get<CheckBox>("Keep").IsChecked = false; Say(); }
        if (Environment.GetEnvironmentVariable("NOVA_MESA") == "1") Get<RadioButton>("Desk").IsChecked = true;
        int n = 0; List<string> seen = new List<string>();
        System.Windows.Threading.DispatcherTimer t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        t.Tick += delegate
        {
            n++; seen.Add(shown.ToString("0.00") + (busy ? "" : done ? "=" : "-"));
            if (n == 8) { Photo(prefix + "1.png"); Begin(); }
            else if (n > 8 && busy && n % 4 == 0) Photo(prefix + "2.png");
            else if (n > 8 && !busy && Math.Abs(goal - shown) < 0.01 && n % 15 == 0) { Photo(prefix + "3.png"); File.WriteAllText(prefix + "anel.txt", string.Join(" ", seen) + Environment.NewLine + Get<TextBlock>("About").Text + " | " + Get<Button>("Go").Content); Close(); }
        };
        t.Start();
    }
    void Photo(string file)
    {
        RenderTargetBitmap b = new RenderTargetBitmap(920, 1240, 192, 192, PixelFormats.Pbgra32); b.Render(root);
        PngBitmapEncoder p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using (FileStream f = File.Create(file)) p.Save(f);
    }
#endif

    [STAThread]
    public static int Main(string[] args)
    {
#if PROVA
        Application lab = new Application(); Janela w = new Janela(); w.Rehearse(args[0]); lab.Run(w); return 0;
#else
        if (Installs)
        {
            // Com opções do Inno Setup (/VERYSILENT, /dados=...), instala direto, sem a janela.
            if (args.Length > 0) return Inner(string.Join(" ", args.Select(a => "\"" + a + "\"")), delegate { });
        }
        else
        {
            // O removedor mora na pasta que vai apagar: trabalha a partir de uma cópia.
            string here = Me.Location, copy = IOPath.Combine(IOPath.GetTempPath(), Remover);
            if (Folder != null && here.StartsWith(Folder + "\\", StringComparison.OrdinalIgnoreCase))
            {
                try { File.Copy(here, copy, true); Process.Start(new ProcessStartInfo(copy) { UseShellExecute = false, WorkingDirectory = IOPath.GetTempPath() }).Dispose(); return 0; }
                catch (IOException) { return 1; } // já está aberto
            }
        }
        new Application().Run(new Janela());
        return 0;
#endif
    }
}
