using System.Diagnostics;
using Avalonia;
using Avalonia.Input;
using Avalonia.Media.Imaging;

namespace NovaLauncher;

// Ferramentas de desenvolvimento: --foto <prefixo> e --medir <arquivo>.
public partial class Shell
{
    static int Level_ => int.Parse(Program.After("--qualidade") ?? "1");
    async Task Photo(string prefix)
    {
        Store.All.Look.Sharp = Level_;
        async Task Shot(string name)
        {
            await Task.Delay(900);
            double k = RenderScaling;
            using var b = new RenderTargetBitmap(new PixelSize((int)(Now.Bounds.Width * k), (int)(Now.Bounds.Height * k)), new Vector(96 * k, 96 * k));
            b.Render(Now);
            b.Save(prefix + name + ".png");
        }
        if (Program.Args.Contains("--arte")) { await Task.Run(() => Covers.Extras(Games, () => { })); _orbit.Kick(); }
        if (Program.Args.Contains("--nitidas")) { var w = Stopwatch.StartNew(); await Task.Run(() => Covers.Sharp(Games, () => { })); File.WriteAllText(prefix + "nitidas.txt", $"{w.Elapsed.TotalSeconds:0.0} s; ainda pela metade: {Games.Count(g => g.Plain.Cover?.Contains("librarycache") == true)} de {Games.Count}"); }
        if (Program.Args.Contains("--capas")) { await Task.Run(() => Covers.Fetch(Games)); Art.Forget(); await Load(); }
        if (Program.After("--sobre") is { } hand)
        {
            // Com um jogo já aberto antes do Nova: reconhece, encerra pelo menu e percebe que fechou.
            var o = new List<string>();
            void Say(string s) => o.Add($"{s,-22} jogando={string.Join(",", Games.Where(g => g.Playing).Select(g => g.Name))} aberta={_quick is { Open: true }} {_quick?.State} aviso={Toast}");
            async Task Tap(params int[] keys) { foreach (int k in keys) foreach (int x in new[] { k, 0 }) { for (int i = 0; ; i++) try { File.WriteAllText(hand, x.ToString()); break; } catch (IOException) when (i < 50) { Thread.Sleep(2); } await Task.Delay(80); } await Task.Delay(700); }
            Playing(); await Task.Delay(1500); Say("reconhece"); await Shot("sobre");
            Send(Act.Quick); await Task.Delay(700); Say("menu"); await Tap(8, 8, 8, 0x1000); Say("pergunta"); await Tap(8, 0x1000); Say("encerrou");
            await Task.Delay(6000); Playing(); await Task.Delay(800); Say("depois");
            File.WriteAllLines(prefix + "sobre.txt", o); Close(); return;
        }
        if (Program.After("--rapido") is { } pad)
        {
            // Aperta até "Desligar": sem o ensaio e o controle de mentira ligados, não roda.
            if (Environment.GetEnvironmentVariable("NOVA_ENSAIO") is null or "" || Environment.GetEnvironmentVariable("NOVA_CONTROLE") != pad) { File.WriteAllText(prefix + "rapido.txt", "faltam NOVA_ENSAIO e NOVA_CONTROLE"); Close(); return; }
            // O controle de mentira aperta cada botão de verdade no leitor da barra.
            const int A = 0x1000, B = 0x2000, L = 4, R = 8, U = 1, D = 2, H = 0x400, VM = 0x30;
            var o = new List<string>();
            void Press(int k) { for (int i = 0; ; i++) try { File.WriteAllText(pad, k.ToString()); return; } catch (IOException) when (i < 50) { Thread.Sleep(2); } }
            async Task Tap(string what, params int[] keys)
            {
                foreach (int k in keys) { Press(k); await Task.Delay(70); Press(0); await Task.Delay(70); }
                await Task.Delay(700); o.Add($"{what,-30} aberta={_quick is { Open: true }} {_quick?.State}");
            }
            async Task New(string what) { Send(Act.Quick); await Task.Delay(500); o.Add($"{what,-30} aberta={_quick is { Open: true }} {_quick?.State}"); }
            await New("abre"); await Tap("volume, 2 para baixo", R, D, D); await Tap("mudo", A); await Tap("sobe tira o mudo", U); await Tap("desempenho", R); await Tap("da a volta", R, R, L, L, R, R);
            await Tap("energia", A); await Tap("reiniciar pede", R, R, A); await Tap("B volta", B); await Tap("B volta", B); await Tap("B fecha", B);
            await New("reabre"); await Tap("Home fecha", H); await New("reabre"); await Tap("View+Menu fecha", VM);
            await New("reabre"); await Tap("suspender", L, A, R, A); await New("reabre"); await Tap("reiniciar, sim", L, A, R, R, A, R, A);
            await New("reabre"); await Tap("desligar, sim", L, A, R, R, R, A, R, A); await New("reabre"); await Tap("desligar, desiste", L, A, R, R, R, A, A, B, B);
            // As dicas do rodapé somem com cada disco e voltam depois, na Órbita e na Biblioteca.
            for (int i = 0; i < 2; i++)
            {
                string of = i == 0 ? "Orbita" : "Biblioteca"; double full = Now.Tips;
                Send(Act.Quick); await Task.Delay(700); double quick = Now.Tips; if (i == 0) await Shot("dicas"); await Tap("fecha", B); double back = Now.Tips;
                Send(Act.Look); await Task.Delay(600); double look = Now.Tips; Send(Act.Back); await Task.Delay(600); Send(Act.Menu); await Task.Delay(600); double sheet = Now.Tips; Send(Act.Back); await Task.Delay(600);
                o.Add($"dicas na {of}: antes={full} disco={quick} volta={back} ajustes={look} opcoes={sheet} fim={Now.Tips}"); Swap(); await Task.Delay(500);
            }
            // O botão de trocar de modo, ida e volta, no mesmo jogo.
            string held = Now.Current?.Key ?? ""; await New("reabre"); await Tap("modo desktop", R, R, R); await Tap("vai para o desktop", A); o.Add($"console={_console} mesmo jogo={Now.Current?.Key == held}");
            await New("reabre no desktop"); await Tap("vai para o console", R, R, R, A); o.Add($"console={_console} mesmo jogo={Now.Current?.Key == held}");
            Games[0].Playing = true; await New("com jogo"); await Tap("encerrar, desiste", R, R, R, A, A, B); Now.Kick(); await Shot("continuar"); Games[0].Playing = false;
            var me = Process.GetCurrentProcess(); await New("parada na tela"); var c0 = me.TotalProcessorTime; await Task.Delay(3000); me.Refresh(); o.Add($"barra aberta e parada: CPU {(me.TotalProcessorTime - c0).TotalMilliseconds / 30:0.0}%"); { int f0 = _quick!.Frames; me.Refresh(); var c1 = me.TotalProcessorTime; var w = Stopwatch.StartNew(); while (w.ElapsedMilliseconds < 3000) { Press(R); await Task.Delay(60); Press(0); await Task.Delay(60); } me.Refresh(); o.Add($"girando sem parar: {(_quick.Frames - f0) / w.Elapsed.TotalSeconds:0} quadros/s, CPU {(me.TotalProcessorTime - c1).TotalMilliseconds / w.ElapsedMilliseconds * 100:0}% de um nucleo"); } await Tap("fecha", B);
            for (int i = 0; i < 12; i++) { Send(Act.Quick); await Task.Delay(300); Press(1024); await Task.Delay(60); Press(0); await Task.Delay(260); }
            o.Add($"12 vezes seguidas: aberta={_quick is { Open: true }}, linhas {me.Threads.Count}"); Send(Act.Look); await Shot("ajustes");
            File.WriteAllLines(prefix + "rapido.txt", o); Close(); return;
        }
        if (Program.After("--grade") is { } how)
        {
            var o = new List<string>();
            void Say_(string w) { var g = _shelf.Current!; o.Add($"{w,-26} {_shelf.Pictured} | capa {Path.GetFileName(g.Cover)} | logo {Path.GetFileName(g.Logo)} | fundo {Path.GetFileName(g.Hero)} | alta {Path.GetFileName(g.Big)}"); }
            async Task Do_(string w, params Act[] acts) { foreach (Act a in acts) { ByPad = true; Send(a); ByPad = false; await Task.Delay(60); } await Task.Delay(1100); Say_(w); }
            SteamGrid.Keep(how is "sem" or "lojas" ? null : how == "errada" ? new string('a', 32) : "0123456789abcdef0123456789abcdef");
            if (how == "logos") { var w = Stopwatch.StartNew(); await Task.Run(() => Covers.Extras(Games, () => { })); File.WriteAllText(prefix + "logos.txt", $"{w.Elapsed.TotalSeconds:0.0} s; sem logo: {Games.Count(g => g.Plain.Logo == null)} de {Games.Count}"); Close(); return; }
            if (_console) Swap();
            if (how == "nivel")
            {
                var far = Games.First(g => g.Source is Steam && !g.Installed && g.Plain.Big == null && g.Plain.Hero != null);
                _shelf.Show(far); await Task.Delay(3000); Say_("alta: " + far.Name); await Shot("antes");
                Send(Act.Look); for (int i = 0; i < 3; i++) Send(Act.Down); await Shot("painel"); Send(Act.Right); await Task.Delay(5000); o.Add("nivel " + Store.All.Look.Sharp); Send(Act.Back); Say_("maxima"); await Shot("depois");
                Send(Act.Look); for (int i = 0; i < 3; i++) Send(Act.Down); Send(Act.Right); await Task.Delay(1500); o.Add("nivel " + Store.All.Look.Sharp + ", imagens " + Art.Bytes / 1048576 + " MB"); Send(Act.Right); await Task.Delay(1500); o.Add("nivel " + Store.All.Look.Sharp); Send(Act.Back);
                File.WriteAllLines(prefix + "grade.txt", o); Close(); return;
            }
            if (how == "lojas")
            {
                foreach (string key in new[] { "steam:3321460", "xbox:Microsoft.MinecraftUWP", "recomp:overedv", "hydra:steam:4231820" })
                {
                    if (Games.Find(g => g.Key == key) is not { } one) continue;
                    _shelf.Show(one); string n = key[(key.LastIndexOf(':') + 1)..];
                    await Do_(n, Act.Menu, Act.Down, Act.Play); await Task.Delay(2500); Say_(n + " capa"); await Shot(n + "_capa");
                    await Do_("", Act.Next); await Task.Delay(1200); Say_(n + " logo"); await Shot(n + "_logo");
                    await Do_("", Act.Next, Act.Down, Act.Right); await Task.Delay(3000); Say_(n + " fundo"); await Shot(n + "_fundo");
                    if (n == "3321460") { await Do_("usa", Act.Play); await Task.Delay(2500); await Do_("fecha", Act.Back); await Do_("volta a original", Act.Menu, Act.Down, Act.Play); await Do_("fundo original", Act.Next, Act.Next, Act.Play); }
                    await Do_("", Act.PageDown, Act.PageDown, Act.PageDown, Act.PageDown, Act.PageDown, Act.PageDown, Act.PageDown, Act.PageDown, Act.PageDown); await Do_(n + " convite", Act.Play); await Shot(n + "_convite");
                    await Do_(n + " B", Act.Back);
                }
                File.WriteAllLines(prefix + "grade.txt", o); Close(); return;
            }
            _shelf.Show(Games.Find(g => g.Key == "xbox:Microsoft.MinecraftUWP")!);
            await Do_("menu, personalizar", Act.Menu, Act.Down, Act.Play); await Shot("capa");
            if (how == "sem") await Do_("cola o que houver", Act.Right, Act.Right, Act.Right, Act.Play);
            if (how == "boa")
            {
                await Do_("baixo, direita", Act.Down, Act.Right); await Shot("capa2");
                await Do_("A usa", Act.Play);
                await Do_("RB, logo 3", Act.Next, Act.Down, Act.Right); await Shot("logo"); await Do_("A usa", Act.Play);
                await Do_("RB, fundo 1", Act.Next, Act.Down, Act.Right); await Shot("fundo"); await Do_("A usa", Act.Play);
                await Do_("anda sem escolher", Act.Down); await Do_("B volta ao escolhido", Act.Back); await Shot("pronto");
                await Do_("reabre, original", Act.Menu, Act.Down, Act.Play); await Do_("A na original", Act.Play);
                await Do_("fim da lista", Act.PageDown, Act.PageDown, Act.PageDown, Act.PageDown); await Shot("fim"); FrameProbe.Times = []; var me = Process.GetCurrentProcess(); var c0 = me.TotalProcessorTime; await Task.Delay(2000); me.Refresh(); o.Add($"grade parada: {FrameProbe.Times.Count} quadros, CPU {(me.TotalProcessorTime - c0).TotalMilliseconds / 20:0.0}%, imagens {Art.Bytes / 1048576} MB");
                await Do_("X, outro nome", Act.Favorite); await Shot("nome"); await Do_("cancela o nome", Act.Back); await Do_("B", Act.Back);
                await Load("xbox:Microsoft.MinecraftUWP"); await Do_("biblioteca relida");
            }
            File.WriteAllLines(prefix + "grade.txt", o); Close(); return;
        }
        // As opções abertas na própria Órbita, os jogos ocultos e as capas nos Planetas.
        if (Program.Args.Contains("--ocultar"))
        {
            var o = new List<string>();
            async Task Go(string what, params Act[] acts)
            {
                foreach (Act a in acts) { ByPad = true; Send(a); ByPad = false; await Task.Delay(40); }
                string disk = File.ReadAllText(Path.Combine(Store.Folder, "biblioteca.json"));
                o.Add($"{what,-32} {(Now == _orbit ? "ORBITA" : "BIBLIOTECA")} atual={Now.Current?.Name} painel={Open.Paneled} jogos={(Now == _shelf ? _shelf.State.Split(' ')[1] : "-")} ocultos={Games.Count(g => g.Hidden)} no disco={Store.All.Hidden.TrueForAll(disk.Contains)} aviso='{Toast}'");
            }
            Look keep = Store.All.Look; Store.All.Look = new Look { Style = 1 }; _orbit.Refresh(); await Shot("planetas");
            await Go("direita", Act.Right); await Shot("planetas2");
            string first = Now.Current!.Key, second;
            await Go("Menu", Act.Menu); await Shot("opcoes");
            await Go("LB nao sai", Act.Next); await Go("B fecha", Act.Back);
            await Go("Menu, nova colecao", Act.Menu, Act.Play); await Shot("nome"); await Go("B, B", Act.Back, Act.Back);
            await Go("Menu, imagens", Act.Menu, Act.Down, Act.Play); await Task.Delay(4000); await Shot("imagens");
            await Go("anda", Act.Down); await Task.Delay(2500); await Shot("imagens2"); await Go("B", Act.Back);
            await Go("Menu, ocultar", Act.Menu, Act.Down, Act.Down, Act.Play); await Shot("oculto");
            second = Now.Current!.Key; await Go("oculta outro", Act.Menu, Act.Down, Act.Down, Act.Play);
            await Load(); await Go("biblioteca relida");
            _orbit.Home(first); await Go("volta de um jogo oculto"); await Shot("volta");
            await Go("direita", Act.Right); await Go("esquerda", Act.Left);
            await Go("LB", Act.Next); await Go("LB na 1a aba: Ocultos", Act.Previous); await Shot("ocultos");
            foreach (string q in new[] { Games.Find(g => g.Key == first)!.Name[..5] }) { _shelf.Typed(q); await Go("busca '" + q + "'"); await Go("limpa", Act.Back); }
            await Go("RB passa para Todos", Act.Next); await Go("LB volta", Act.Previous);
            await Go("mostra um", Act.Menu, Act.Down, Act.Down, Act.Play); await Go("mostra o outro", Act.Menu, Act.Down, Act.Down, Act.Play); await Shot("fim");
            for (int i = 0; i < 40; i++) Send(Act.Right);
            await Go("oculta no meio da lista", Act.Menu, Act.Down, Act.Down, Act.Play); await Shot("meio"); await Go("ate Ocultos e mostra", Act.Previous, Act.Menu, Act.Down, Act.Down, Act.Play);
            await Go("B", Act.Back); await Shot("orbita");
            Waiting = true; Status = "Abrindo"; Now.Kick(); await Task.Delay(1200); await Shot("abrindo"); Waiting = false;
            Store.All.Look = keep; Store.Save(); File.WriteAllLines(prefix + "ocultar.txt", o); Close(); return;
        }
        // A capa virando lua, quadro a quadro, nos três visuais e na Biblioteca.
        if (Program.Args.Contains("--lua"))
        {
            Look keep = Store.All.Look;
            for (int i = 0; i < 4; i++)
            {
                if (i < 3) { Store.All.Look = new Look { Style = i }; _orbit.Refresh(); } else Swap();
                await Shot("l" + i + "a"); Now.Do(Act.Right); Now.Do(Act.Right); Now.Do(Act.Right); await Shot("l" + i + "b"); Now.Do(Act.Right); await Shot("l" + i + "c");
                int n = 0;
                foreach (double at in new[] { 0.03, 0.3, 0.45, 0.55, 0.65, 0.78 }) { Now.Freeze(at); await Shot($"l{i}t{n++}"); }
                Now.Freeze(0);
            }
            Store.All.Look = keep; Close(); return;
        }
        // As Opções no disco, com muitas coleções, as imagens, o teclado e as Recomendações.
        if (Program.Args.Contains("--opcoes"))
        {
            Look keep = Store.All.Look; var sets = Store.All.Collections; var told = new List<string>(); Store.All.Look = new Look();
            async Task Tap(params Act[] acts) { foreach (Act a in acts) { Send(a); await Task.Delay(60); } await Task.Delay(500); }
            Store.All.Collections = [];
            await Tap(Act.Menu); await Shot("op1"); Asked = ""; await Tap(Act.Down, Act.Down, Act.Play); told.Add($"pasta de {Now.Current?.Name}: '{Asked}'");
            foreach (var g in Games.Where(g => g.Installed)) told.Add($"   {g.Source.Name} | {g.Name} | {g.Folders.FirstOrDefault()} | existe {Directory.Exists(g.Folders.FirstOrDefault())}");
            Store.All.Collections = [.. new[] { "Favoritos do sofá", "Corrida", "Terror", "Com amigos", "Para terminar" }.Select((n, i) => new Collection { Name = n, Games = i % 2 == 0 && Now.Current is { } g ? [g.Key] : [] })];
            await Tap(Act.Menu); await Shot("op2"); await Tap(Act.Down, Act.Down, Act.Down, Act.Down, Act.Down, Act.Down); await Shot("op3");
            await Tap(Act.Play); await Task.Delay(1800); await Shot("op4"); await Tap(Act.Back);
            await Tap(Act.Menu, Act.Down, Act.Down, Act.Down, Act.Down, Act.Down, Act.Play); await Shot("op5"); await Tap(Act.Back, Act.Back);
            await Tap(Act.Look); await Tap(Act.Previous, Act.Down, Act.Down, Act.Down, Act.Play);
            await Task.Delay(500);
            for (int i = 0; i < 5; i++) { told.Add(Now.Told); await Shot("re" + i); Asked = ""; Send(Act.Play); await Task.Delay(300); told.Add($"   A: abriria '{Asked}', pausa={Store.All.Look.Pause}"); if (i == 2) Send(Act.Play); Send(Act.Down); await Task.Delay(100); }
            Send(Act.Favorite); await Task.Delay(100); told.Add("X esconde: " + Now.Told); await Shot("re5");
            Send(Act.Up); Send(Act.Play); await Task.Delay(400); told.Add("mostrar de volta: " + Now.Told);
            Send(Act.Back); await Task.Delay(200); told.Add("B: " + Now.Told); Send(Act.Back); told.Add($"B: aberto {Now.Styling}");
            // O que apareceria num PC sem nada disso feito.
            View.Pretend(); await Tap(Act.Look, Act.Next); View.Pretend(); Now.Kick(); await Tap(Act.Previous, Act.Down); View.Pretend(); Now.Kick(); await Shot("re6"); await Tap(Act.Play); View.Pretend(); Now.Kick(); await Shot("re7");
            File.WriteAllLines(prefix + "opcoes.txt", told); Store.All.Look = keep; Store.All.Collections = sets; Close(); return;
        }
        if (Program.Args.Contains("--fontes"))
        {
            Look keep = Store.All.Look;
            for (int i = 0; i < 5; i++)
            {
                Store.All.Look = new Look { Font = i, Logo = false }; Now.Kick(); await Task.Delay(300);
                Send(Act.Look); await Task.Delay(800); await Shot("aj" + i); Send(Act.Back); await Task.Delay(500);
                Quick.Photo($"{prefix}rap{i}.png", new Win.Area(0, 0, 1920, 1080), "Hollow Knight: Silksong", true, "", 4, null);
                Quick.Photo($"{prefix}fec{i}.png", new Win.Area(0, 0, 1920, 1080), "Hollow Knight: Silksong", true, "encerrar", 1, null);
            }
            Store.All.Look = keep; Close(); return;
        }
        // O topo do desktop com o controle, e o início com o Windows.
        if (Program.Args.Contains("--topo"))
        {
            var o = new List<string>();
            async Task Go(string what, params Act[] acts) { foreach (Act a in acts) { ByPad = _padded = true; Send(a); ByPad = false; await Task.Delay(60); } await Task.Delay(350); o.Add($"{what,-30} foco={_shelf.Spot,-5} painel={Open.Paneled} ajustes={Now.Styling} {_shelf.State}"); }
            await Go("desce uma", Act.Down); await Go("sobe para a 1a linha", Act.Up); await Go("abas", Act.Up); await Shot("tp_abas"); await Go("Instalados", Act.Right, Act.Play); await Go("botoes do jogo", Act.Up); await Shot("tp_botoes");
            await Go("jogo: ate as opcoes", Act.Right, Act.Right, Act.Right, Act.Right); await Go("abre opcoes", Act.Play); await Go("B fecha", Act.Back); await Go("favorita", Act.Left, Act.Play); await Go("desfaz", Act.Play);
            await Go("barra", Act.Up); await Shot("tp_barra"); await Go("mais um para cima", Act.Up); await Go("Ajustes", Act.Right, Act.Right, Act.Right, Act.Play); await Go("ultimo grupo", Act.Previous); await Shot("tp_ajustes");
            foreach (string s in new[] { "direita", "direita", "direita", "esquerda" }) { Send(s == "direita" ? Act.Right : Act.Left); o.Add($"iniciar: {s} = {Startup.Names[Startup.Now]} | {Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run", "NovaLauncher", null) ?? "nada"}"); }
            Send(Act.Right); o.Add("no fim: " + Startup.Names[Startup.Now]); await Go("B", Act.Back); await Go("B solta o foco", Act.Back);
            await Go("sobe de novo e pesquisa", Act.Up); for (int i = 0; i < 20; i++) Send(Act.Right); await Go("pesquisa", Act.Play); await Go("B", Act.Back);
            await Go("sobe tudo", Act.Up, Act.Up, Act.Up); await Go("desce tudo", Act.Down, Act.Down, Act.Down); _shelf.Typed("zzz"); await Go("busca vazia, sobe", Act.Up); await Go("sobe", Act.Up); await Go("desce", Act.Down, Act.Down, Act.Down);
            File.WriteAllLines(prefix + "topo.txt", o); Close(); return;
        }
        // O desktop com um mouse de mentira, pelos mesmos eventos do verdadeiro.
        if (Program.Args.Contains("--mesa"))
        {
            var o = new List<string>();
            _seen = true;
            var mouse = new Avalonia.Input.Pointer(77, PointerType.Mouse, true);
            void Move(Point p, bool held = false) => _shelf.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, _shelf, mouse, _shelf, p, 0, new PointerPointProperties(held ? RawInputModifiers.LeftMouseButton : 0, PointerUpdateKind.Other), 0));
            void Down(Point p, bool right = false, int times = 1) => _shelf.RaiseEvent(new PointerPressedEventArgs(_shelf, mouse, _shelf, p, 0, new PointerPointProperties(right ? RawInputModifiers.RightMouseButton : RawInputModifiers.LeftMouseButton, right ? PointerUpdateKind.RightButtonPressed : PointerUpdateKind.LeftButtonPressed), 0, times));
            void Up(Point p) => _shelf.RaiseEvent(new PointerReleasedEventArgs(_shelf, mouse, _shelf, p, 0, new PointerPointProperties(0, PointerUpdateKind.LeftButtonReleased), 0, MouseButton.Left));
            async Task Note_(string what) { await Task.Delay(450); o.Add($"{what,-28} {_shelf.Desktop} painel={Open.Paneled} atual={Now.Current?.Name} aviso='{Toast}' sets=[{string.Join(", ", Store.All.Collections.Select(c => c.Name + ":" + c.Games.Count))}] favoritos={Store.All.Favorites.Count}"); }
            async Task Click(string what, string where, bool right = false) { await Task.Delay(60); Point p = _shelf.Where(where).Center; Move(p); Down(p, right); Up(p); await Note_(what); }
            async Task Drag(string what, string from, string to, bool shot = false)
            {
                Point a = _shelf.Where(from).Center, b = _shelf.Where(to).Center;
                Move(a); Down(a); await Task.Delay(120); a = _shelf.Where(from).Center;
                Point q = a; for (int i = 1; i <= 30; i++) { b = _shelf.Where(to).Center; Move(q += (b - q) * (i / 30.0), true); await Task.Delay(16); }
                if (shot) { await Task.Delay(400); await Shot("me_arrasta"); }
                Up(b); await Note_(what);
            }
            try {
            await Note_("inicio"); Move(_shelf.Where("2").Center); await Task.Delay(400); await Shot("me_passa");
            await Click("clique na capa 1", "1"); await Click("botao direito na 3", "3", true); await Shot("me_direito"); Send(Act.Back); await Note_("Esc");
            await Click("abre ordem", "ordem"); await Shot("me_menu"); await Click("por nome", "item1"); await Click("por horas", "item2"); await Click("loja 2", "item7"); await Shot("me_loja"); await Click("todas", "item5"); await Click("lista", "item4"); Send(Act.Back); await Note_("Esc fecha");
            Move(_shelf.Where("3").Center); await Task.Delay(400); await Shot("me_lista"); await Click("clique na linha 4", "4"); await Click("direito na linha 5", "5", true); Send(Act.Back);
            Send(Act.Find); await Note_("Ctrl+F"); foreach (char k in "cri") Now.Typed(k.ToString()); await Note_("digita cri"); await Shot("me_busca"); Send(Act.Back); await Note_("Esc limpa");
            await Click("ordem", "ordem"); await Click("recentes", "item0"); await Click("capas", "item3"); Down(new Point(5, 5)); Up(new Point(5, 5)); await Note_("clique fora fecha");
            await Drag("arrasta 1 para colecao", "1", "aba4", true); await Drag("de novo", "1", "aba4"); await Drag("para favoritos", "2", "aba2"); await Drag("solta no nada", "2", "5"); await Drag("para Todos, nao vale", "2", "aba0");
            await Drag("para o mais", "2", "mais"); foreach (char k in "Nova") Now.Typed(k.ToString()); Send(Act.Play); await Note_("nome digitado");
            ByPad = _padded = true; await Go_("controle: abas, ordem", Act.Up, Act.Right, Act.Right, Act.Right, Act.Right, Act.Right, Act.Right, Act.Right, Act.Right, Act.Right, Act.Right, Act.Right, Act.Right, Act.Left, Act.Play); await Go_("desce e escolhe", Act.Down, Act.Play); await Go_("vai as lojas", Act.Right); await Go_("B, B", Act.Back, Act.Back); ByPad = false;
            async Task Go_(string what, params Act[] acts) { foreach (Act a in acts) { Send(a); await Task.Delay(60); } await Note_(what + " " + _shelf.Spot); }
            Send(Act.Menu); await Task.Delay(100);
            // Com o controle de mentira, o Home passa pela mesma leitura do verdadeiro.
            if (Environment.GetEnvironmentVariable("NOVA_CONTROLE") is { Length: > 0 } fake) { _pad.Active.Set(); await Task.Delay(300); File.WriteAllText(fake, "1024"); await Task.Delay(120); File.WriteAllText(fake, "0"); o.Add("Home pelo controle"); } else Send(Act.Home);
            await Task.Delay(500); o.Add($"Home: {(Now == _orbit ? "ORBITA" : "biblioteca")} console={_console} atual={Now.Current?.Name} painel={Open.Paneled}");
            Send(Act.Home); await Task.Delay(500); o.Add($"Home na Orbita: menu rapido={_quick is { Open: true }}"); _quick?.Leave(); await Task.Delay(400);
            } catch (Exception e) { o.Add("FALHOU " + e); }
            File.WriteAllLines(prefix + "mesa.txt", o); Close(); return;
        }
        if (Program.Args.Contains("--botoes"))
        {
            Look keep = Store.All.Look;
            for (int i = 1; i < 3; i++)
            {
                Store.All.Look = new Look { Pad = i, Font = i == 1 ? 0 : 3 }; Now.Kick(); await Task.Delay(400);
                if (_console) Tip = [("", "No jogo"), ("Guide", "ou"), ("View+Menu", "Menu rápido")];
                Say("Há uma janela esperando você", true, ("A", "Ver"), ("B", "Voltar")); await Task.Delay(1500); await Shot("bo_msg" + i); Say("Preparando o jogo", true, ("B", "Voltar")); await Task.Delay(400); await Shot("bo_pre" + i); File.AppendAllText(prefix + "bo.txt", $"{i} teclado={Typing} botao Voltar (clicavel/ainda espera): {Now.Asking}\n"); Tip = []; Waiting = false; Now.Kick(); await Task.Delay(1200);
                Send(Act.Look); await Task.Delay(500); Send(Act.Next); Send(Act.Next); await Task.Delay(700); await Shot("bo_rap" + i); Send(Act.Next); Send(Act.Up); await Task.Delay(700); await Shot("bo_aj" + i); Send(Act.Back); await Task.Delay(500);
                Swap(); await Task.Delay(700); await Shot("bo_bib" + i); Swap(); await Task.Delay(500);
                if (Now.Current is { } at) for (int k = 0; k < (_console ? 3 : 1); k++)
                {
                    if (_console) { Store.All.Look.Style = k; _orbit.Refresh(); }
                    Tell("O jogo fechou logo depois de abrir", 12, at.Key); await Task.Delay(700); await Shot($"bo_fec{i}{k}");
                }
                Toast = Retry = "";
                for (int k = 0; k < 2; k++) Quick.Photo($"{prefix}bo_vol{i}{k}.png", new Win.Area(0, 0, 1920, 1080), "Jogo", true, "", 2, null, typing: !_console, mute: k == 1);
                Quick.Photo($"{prefix}bo_retro{i}.png", new Win.Area(0, 0, 1920, 1080), "Jogo", true, "", 2, null, wear: Skin.Retro, mute: false);
            }
            Store.All.Look = keep; Close(); return;
        }
        // Imagens para a página do projeto: só jogos da Steam, sem os dados de uso de quem tira a foto.
        if (Program.Args.Contains("--vitrine"))
        {
            Look keep = Store.All.Look; var sets = Store.All.Collections; Store.All.Collections = [];
            Games = Games.Where(g => g.Source is Steam && !g.Hidden && (g.Big ?? g.Hero) != null && g.Logo != null && g.Cover != null).Take(30).ToList();
            for (int i = 0; i < Games.Count; i++) { var g = Games[i]; g.Minutes = 60 * (12 + i * 17 % 90); g.Lasted = 60 * (35 + i * 23 % 110); g.Nova = null; /* números de exemplo */ g.Favorite = false; g.LastPlayed = DateTimeOffset.UtcNow.AddDays(-i).ToUnixTimeSeconds(); }
            File.WriteAllLines(prefix + "jogos.txt", Games.Select(g => g.Name));
            for (int i = 0; i < 3; i++) { Store.All.Look = new Look { Style = i, Sharp = 2 }; _orbit.Refresh(); await Task.Delay(400); Now.Do(Act.Right); await Task.Delay(900); await Shot("orbita" + i); }
            Store.All.Look = new Look { Sharp = 2 }; _orbit.Refresh(); await Task.Delay(700);
            Send(Act.Look); await Task.Delay(800); await Shot("ajustes"); Send(Act.Back); await Task.Delay(500);
            Waiting = true; Status = "Abrindo"; Now.Kick(); Shine(); await Task.Delay(6000); await Shot("lua"); Waiting = false; Now.Kick(); await Task.Delay(1200);
            Swap(); _shelf.Refresh(); await Task.Delay(900); await Shot("biblioteca");
            Store.All.Look = keep; Store.All.Collections = sets; Close(); return;
        }
        // Os Ajustes: cada grupo, a volta completa de cada opção e o clique do mouse.
        // A biblioteca que se atualiza com o Nova aberto: um jogo surge, fica pronto e some.
        if (Program.Args.Contains("--renova"))
        {
            var o = new List<string>(); string exe = prefix + "falso.exe"; File.Delete(exe);
            async Task Ask(string what) { var t = Stopwatch.StartNew(); Send(Act.Renew); while (_reading && t.ElapsedMilliseconds < 8000) await Task.Delay(5); o.Add($"{what,-22} {t.ElapsedMilliseconds,5} ms jogos={Games.Count} instalados={Games.Count(g => g.Installed)} atual={Now.Current?.Name} aviso='{Toast}'"); await Task.Delay(300); }
            var keep = Store.All.Manual.ToList(); Now.Do(Act.Right); Now.Do(Act.Right); await Task.Delay(500);
            await Ask("nada mudou"); Store.All.Manual.Add(new ManualGame { Id = "renova", Name = "Jogo Novo", Exe = exe }); await Ask("baixando"); File.WriteAllText(exe, "x"); await Ask("ficou pronto"); await Shot("renova");
            File.Delete(exe); await Ask("foi removido"); Store.All.Manual.Clear(); Store.All.Manual.AddRange(keep); await Ask("saiu da lista");
            Swap(); await Task.Delay(500); Send(Act.Look); for (int i = 0; i < 4; i++) Send(Act.Next); await Task.Delay(600); o.Add(Now.Told); await Shot("renova2"); Send(Act.Back);
            File.WriteAllLines(prefix + "renova.txt", o); Close(); return;
        }
        // O disco do menu rápido: cada estilo no disco, no formato próprio e em cada transparência.
        if (Program.Args.Contains("--disco"))
        {
            var full = new Win.Area(0, 0, 1920, 1080); Game g = Games.Find(g => g.Installed && g.Hero != null)!; string? art = g.Hero;
            for (int i = 1; i <= 6; i++) { Quick.Photo($"{prefix}cor{i}.png", full, null, false, "", 0, art, wear: i, mute: false); Quick.Photo($"{prefix}forma{i}.png", full, null, false, "", 3, art, wear: i, mute: false, shaped: true); }
            for (int i = 0; i < 4; i++) { Quick.Photo($"{prefix}vidro{i}.png", full, "Um jogo", true, "", 2, art, wear: Skin.Capsule, mute: false, clear: i); Quick.Photo($"{prefix}nova{i}.png", full, null, false, "", 3, art, clear: i); }
            Close(); return;
        }
        // Os três visuais com cada quantidade de informações, e os jogos em que falta algum dado.
        if (Program.Args.Contains("--visuais"))
        {
            Look keep = Store.All.Look;
            var some = new[] { Games.Find(g => g.Installed && g.Lasted >= 60), Games.Find(g => g.Installed && g.LastPlayed == 0) ?? Games.Find(g => g.Lasted < 60 && g.Installed), Games.Find(g => !g.Installed && g.LastPlayed > 0) };
            for (int v = 0; v < 3; v++)
                for (int k = 0; k < 3; k++)
                    for (int i = 0; i < (k == 1 ? 3 : 1); i++)
                    {
                        if (some[i] is not { } g) continue;
                        Store.All.Look = new Look { Style = v, Info = k }; Now.Refresh(); _orbit.Home(g.Key); await Task.Delay(1100);
                        await Shot($"v{v}{k}{i}");
                    }
            // As partículas, ligadas e desligadas pelos próprios Ajustes.
            Store.All.Look = new Look { Style = 1 }; Now.Refresh(); _orbit.Home(some[0]!.Key);
            var said = new List<string>();
            Send(Act.Look); await Task.Delay(500); Send(Act.Next); await Task.Delay(500); Send(Act.Down); Send(Act.Down); Send(Act.Down);
            said.Add(Now.Told); await Shot("part_ajustes"); Send(Act.Right); said.Add(Now.Told); Send(Act.Back); await Task.Delay(900); await Shot("part_sem");
            said.Add("gravado: " + !Store.All.Look.Sparks); Store.All.Look.Style = 0; Now.Refresh(); Send(Act.Look); await Task.Delay(400); said.Add("no Cinema: " + Now.Told); Send(Act.Back);
            File.WriteAllLines(prefix + "part.txt", said);
            Store.All.Look = keep; Store.Save(); Close(); return;
        }
        if (Program.Args.Contains("--ajustes"))
        {
            Look keep = Store.All.Look; var told = new List<string>(); Store.All.Look = new Look();
            async Task Tour(string n, bool all)
            {
                Send(Act.Look); await Task.Delay(700);
                for (int g = 0; g < 5; g++)
                {
                    told.Add(n + " " + Now.Told); await Shot($"{n}{g}");
                    if (g < 4) for (int row = Now.Told.Split('|').Length; row > 0; row--)
                    {
                        string was = Now.Told; int turns = 0;
                        do { Send(Act.Right); turns++; } while (Now.Told != was && turns < 12);
                        Send(Act.Left); bool moved = Now.Told != was; Send(Act.Right);
                        told.Add($"   volta em {turns}, para tras {moved}, igual {Now.Told == was}"); Send(Act.Down);
                    }
                    else { string was = Now.Told; Send(Act.Right); Send(Act.Left); told.Add($"   lados nao disparam {Now.Told == was}"); }
                    Send(Act.Next); if (g == 0) { await Task.Delay(45); using var b = new RenderTargetBitmap(new PixelSize((int)Now.Bounds.Width, (int)Now.Bounds.Height)); b.Render(Now); b.Save(prefix + n + "gira.png"); }
                    await Task.Delay(500);
                }
                told.Add(n + " deu a volta: " + Now.Told); Send(Act.Previous); told.Add(n + " LB: " + Now.Told); Send(Act.Next); await Task.Delay(500);
                Send(Act.Back); await Task.Delay(500); told.Add($"{n} fechou {!Now.Styling}");
            }
            if (_console) { await Tour("ao", true); Swap(); await Task.Delay(500); await Tour("ab", true); } else await Tour("ad", true);
            // Cliques: um grupo vizinho, uma linha, dentro do disco sem nada, e fora dele.
            IntPtr self = TryGetPlatformHandle()?.Handle ?? 0; double k = RenderScaling, u = _console ? Bounds.Height / 900 : 1;
            void Tap(double fromRight, double fromMiddle) { int x = (int)((Bounds.Width - fromRight * u) * k), y = (int)((Bounds.Height / 2 + fromMiddle * u) * k); SendMessageW(self, 0x200, 0, y << 16 | x); SendMessageW(self, 0x201, 1, y << 16 | x); SendMessageW(self, 0x202, 0, y << 16 | x); }
            Send(Act.Look); await Task.Delay(700); told.Add("antes " + Now.Told);
            Tap(60 + 412, 122); await Task.Delay(500); told.Add("clique no vizinho " + Now.Told);
            Tap(60, 27); await Task.Delay(200); told.Add("clique na 3a linha " + Now.Told);
            Tap(100, -300); await Task.Delay(200); told.Add($"dentro, sem nada: aberto {Now.Styling}");
            Tap(700, 0); await Task.Delay(300); told.Add($"fora: aberto {Now.Styling}");
            File.WriteAllLines(prefix + "ajustes.txt", told); Store.All.Look = keep; Close(); return;
        }
        // As quatro luas, com o eclipse fechado, e o cursor que o Windows recebeu de verdade.
        if (Program.Args.Contains("--fases"))
        {
            Look keep = Store.All.Look; var told = new List<string>();
            for (int i = Program.Args.Contains("--so-mouse") ? 6 : 0; i < 6; i++)
            {
                Store.All.Look = new Look { Moon = i < 4 ? i : 0, Style = i == 4 ? 1 : i == 5 ? 2 : 0 }; _orbit.Refresh(); await Task.Delay(900);
                Waiting = true; Status = "Abrindo"; Now.Kick(); Shine();
                foreach (int ms in new[] { 2600, 2400, 2400 }) { await Task.Delay(ms); await Shot($"f{i}{ms % 1000 / 100}{told.Count}"); told.Add(""); }
                FrameProbe.Times = []; var me = Process.GetCurrentProcess(); var cpu = me.TotalProcessorTime; await Task.Delay(1500); me.Refresh();
                told.Add($"lua {i}: {FrameProbe.Times.Count / 1.5:0} quadros/s, CPU {(me.TotalProcessorTime - cpu).TotalMilliseconds / 15:0}% de um nucleo");
                Waiting = false; Now.Kick(); await Task.Delay(480); await Shot("g" + i); await Task.Delay(900);
            }
            Mode(false); await Task.Delay(700);
            IntPtr self = TryGetPlatformHandle()?.Handle ?? 0;
            async Task Mouse(string n, int x, int y) { // Sem o mouse real em cima, o Windows logo avisa que ele saiu: a leitura tem de ser no mesmo instante.
                SendMessageW(self, 0x200, 0, y << 16 | x); SendMessageW(self, 0x200, 0, y << 16 | x); nint now = GetClassLongPtrW(self, -12); Take(prefix + n + ".png", now); told.Add($"classe {now:X} atual {GetCursor():X}"); await Task.Delay(60); told.Add($"{n,-12} visto={_seen} cursor={(Cursor == Pointer.None ? "nenhum" : Cursor == Avalonia.Input.Cursor.Default ? "windows" : "nova")}"); }
            foreach (int kind in new[] { 0, 1, 2 })
            {
                Store.All.Look = new Look { Mouse = kind }; _seen = false; _spot = null; Aim();
                await Mouse($"m{kind}parado", 700, 6); await Mouse($"m{kind}tremeu", 701, 7); await Mouse($"m{kind}mexeu", 720, 8);
                await Mouse($"m{kind}capa", 500, 400);
                Unseen(); await Task.Delay(100); told.Add($"m{kind}controle visto={_seen} cursor={(Cursor == Pointer.None ? "nenhum" : "outro")}");
            }
            File.WriteAllLines(prefix + "fases.txt", told.Where(l => l != "")); Store.All.Look = keep; Close(); return;
        }
        if (Program.Args.Contains("--telas"))
        {
            Look keep = Store.All.Look; Store.All.Look = new Look { Sharp = Level_ };
            if (_console)
            {
                for (int i = 0; i < 3; i++) { Store.All.Look.Style = i; _orbit.Refresh(); await Shot("orb" + i); }
                Store.All.Look.Style = 0; _orbit.Refresh(); Send(Act.Look); for (int i = 0; i < 11; i++) Send(Act.Down); await Shot("ajustes"); Send(Act.Back);
                Waiting = true; Status = "Abrindo"; Tip = [("", "No jogo"), ("View+Menu", "Segurar para fechar")]; Now.Kick(); await Task.Delay(1000); await Shot("abrindo"); Waiting = false; Tip = []; Now.Kick(); await Task.Delay(1000);
                Swap();
            }
            await Shot("bib"); Send(Act.PageDown); await Shot("bib2"); Send(Act.PageUp); Send(Act.Menu); await Shot("opcoes"); Send(Act.Back); Send(Act.Search); await Shot("teclado"); Send(Act.Back);
            if (!_console) { Send(Act.Look); await Shot("ajustes"); }
            Store.All.Look = keep; Close(); return;
        }
        if (Program.Args.Contains("--deriva"))
        {
            Look keep = Store.All.Look; Store.All.Look = new Look { Drift = true }; _orbit.Refresh();
            Send(Act.Look); for (int i = 0; i < 7; i++) { Send(Act.Down); await Task.Delay(150); } await Shot("menu2"); if (Program.Args.Contains("--so-menu")) { Store.All.Look = keep; Close(); return; } Send(Act.Back);
            _orbit.Do(Act.Right); await Shot("deriva1"); await Task.Delay(14500); await Shot("deriva2");
            FrameProbe.Times = []; await Task.Delay(1500);
            File.WriteAllText(prefix + "deriva.txt", $"quadros em 1,5 s depois de parar: {FrameProbe.Times.Count}");
            Store.All.Look = keep; Store.Save(); Close(); return;
        }
        if (Program.Args.Contains("--visuais"))
        {
            Look keep = Store.All.Look;
            if (_console)
            {
                if (Games.Find(g => g.Key == "steam:3321460") is { } nice) _orbit.Home(nice.Key);
                for (int i = 0; i < 3; i++)
                {
                    Store.All.Look = new Look { Style = i }; _orbit.Refresh();
                    await Shot("v" + i);
                    _orbit.Do(Act.Right); await Shot("v" + i + "b"); _orbit.Do(Act.Left);
                }
                Store.All.Look = new Look { Accent = 1 }; _orbit.Refresh(); Send(Act.Look); await Shot("menu"); Send(Act.Back);
                Store.All.Look = new Look { Sharp = Level_ }; _orbit.Refresh(); await Task.Delay(700);
                Waiting = true; Status = "Abrindo"; _orbit.Kick(); Shine();
                async Task Quick(string n) { double k = RenderScaling; using var b = new RenderTargetBitmap(new PixelSize((int)(Now.Bounds.Width * k), (int)(Now.Bounds.Height * k)), new Vector(96 * k, 96 * k)); b.Render(Now); await Task.Yield(); b.Save(prefix + n + ".png"); }
                await Task.Delay(520); await Quick("passa"); await Shot("fechado");
                Waiting = false; _orbit.Kick(); await Task.Delay(1000);
                Swap(); await Shot("bib"); for (int i = 0; i < 3; i++) _shelf.Do(Act.Down); await Shot("bib2"); _shelf.Do(Act.Menu); await Shot("bib3"); _shelf.Do(Act.Back);
            }
            else { await Shot("d1"); _shelf.Do(Act.Down); _shelf.Do(Act.Down); await Shot("d2"); Send(Act.Look); await Shot("d3"); }
            Store.All.Look = keep; Store.Save();
            Close();
            return;
        }
        if (!_console)
        {
            await Shot("desktop");
            if (Program.Args.Contains("--mais")) { _shelf.Do(Act.Next); _shelf.Do(Act.Next); _shelf.Do(Act.Next); _shelf.Do(Act.Menu); await Shot("desktop_painel"); _shelf.Do(Act.Down); _shelf.Do(Act.Down); _shelf.Do(Act.Play); await Shot("desktop_nome"); }
            Close();
            return;
        }
        await Shot("orbita");
        _orbit.Do(Act.Right); _orbit.Do(Act.Right); await Task.Delay(60);
        await Shot("orbita2");
        Waiting = true; Status = "Abrindo"; _orbit.Kick();
        await Shot("eclipse");
        Waiting = false; _orbit.Kick(); await Task.Delay(900);
        Swap(); await Shot("biblioteca");
        Swap();
        var log = new List<string>();
        async Task Pad(string what, params Act[] acts) { foreach (Act a in acts) { ByPad = true; Send(a); ByPad = false; await Task.Delay(25); } log.Add($"{what,-34} {(Now == _orbit ? "ORBITA" : "BIBLIOTECA")} {_shelf.State}"); }
        // Escreve andando pelas teclas, como no controle.
        int kx = 0, ky = 0;
        async Task Write(string s)
        {
            foreach (char ch in s)
            {
                int y = Array.FindIndex(Shelf.Rows, r => r.Contains(ch)), x = Shelf.Rows[y].IndexOf(ch);
                while (ky != y) { ky = (ky + 1) % 3; await Pad("", Act.Down); log.RemoveAt(log.Count - 1); }
                while (kx != x) { kx = (kx + 1) % 13; await Pad("", Act.Right); log.RemoveAt(log.Count - 1); }
                await Pad($"tecla '{(ch == '\n' ? "pronto" : ch == '\b' ? "apagar" : ch)}'", Act.Play);
            }
        }
        await Pad("Y na Orbita", Act.Search);
        await Write("crim"); await Shot("busca");
        await Pad("X apaga", Act.Favorite);
        await Pad("B fecha o teclado", Act.Back);
        await Pad("B limpa a busca", Act.Back);
        await Pad("B volta para a Orbita", Act.Back);
        await Pad("LB, Menu na Biblioteca", Act.Next, Act.Menu);
        kx = ky = 0; await Pad("Nova colecao", Act.Play);
        await Write("corrida"); await Shot("nome"); await Write("\n"); await Shot("colecoes");
        await Pad("B fecha o painel", Act.Back);
        await Pad("direita, Menu, A na 1a", Act.Right, Act.Menu, Act.Play);
        await Pad("B", Act.Back);
        await Pad("RB ate a colecao", Act.Next, Act.Next, Act.Next); await Shot("aba");
        await Pad("Menu, A tira o jogo", Act.Menu, Act.Play);
        await Pad("B, some da aba", Act.Back);
        await Pad("Menu, renomear", Act.Menu, Act.Down, Act.Down, Act.Play);
        kx = ky = 0; await Write(" 2\n");
        await Pad("volta a 1a linha e tira o ultimo", Act.Up, Act.Up, Act.Play, Act.Back); await Shot("vazia");
        await Pad("Menu na vazia", Act.Menu);
        await Pad("excluir, 1a vez", Act.Down, Act.Play);
        await Pad("excluir, confirma", Act.Play);
        await Pad("Y, LB nao troca aba", Act.Search, Act.Next);
        await Pad("Menu conclui", Act.Menu);
        foreach (string q in new[] { "belmonts", "POKÉMON", "hollow", "zzzz" }) { _shelf.Typed(q); log.Add($"digitado {q,-25} {_shelf.State}"); ByPad = true; Send(Act.Back); ByPad = false; }
        File.WriteAllLines(prefix + "prova.txt", log);
        Close();
    }

    // Abertura, quadros em movimento, memória e custo parado.
    async Task Measure(string file)
    {
        Store.All.Look.Sharp = Level_;
        var o = new List<string>();
        var me = Process.GetCurrentProcess();
        if (Program.Args.Contains("--memoria"))
        {
            void Mem(string n) { me.Refresh(); var i = GC.GetGCMemoryInfo(); o.Add($"{n,-22} privada {me.PrivateMemorySize64 / 1048576,4}  em uso {me.WorkingSet64 / 1048576,4}  .NET {i.TotalCommittedBytes / 1048576,4}  imagens {Art.Bytes / 1048576,4}"); }
            await Task.Delay(1500); Mem("aberto");
            for (int i = 0; i < 12; i++) { _orbit.Do(Act.Right); await Task.Delay(220); }
            Mem("orbita, 12 jogos");
            Swap(); await Task.Delay(900); Mem("biblioteca");
            for (int i = 0; i <= 25; i++) { _shelf.ScrollTo(i / 25.0); await Task.Delay(110); }
            Mem("biblioteca toda");
            await Task.Delay(4500); Mem("parado");
            File.WriteAllLines(file, o); Close(); return;
        }
        FrameProbe.Times = [];
        Now.Kick();
        while (FrameProbe.Times.Count == 0) await Task.Delay(1);
        o.Add($"abertura ate o primeiro quadro com jogos: {(DateTime.Now - me.StartTime).TotalMilliseconds:0} ms");
        o.Add($"tela {Bounds.Width * RenderScaling:0}x{Bounds.Height * RenderScaling:0}, escala {RenderScaling}");
        await Task.Delay(1500);
        async Task Run(string name, Func<int, Task> move, int steps)
        {
            FrameProbe.Times = [];
            me.Refresh(); var cpu = me.TotalProcessorTime; var w = Stopwatch.StartNew();
            for (int i = 0; i < steps; i++) await move(i);
            double secs = w.Elapsed.TotalSeconds; me.Refresh();
            double load = (me.TotalProcessorTime - cpu).TotalSeconds / secs * 100;
            var t = FrameProbe.Times.ToArray();
            var d = t.Zip(t.Skip(1), (a, b) => (b - a) * 1000.0 / Stopwatch.Frequency).Order().ToArray();
            if (d.Length < 10) { o.Add($"{name}: {d.Length} quadros"); return; }
            o.Add($"{name}: {d.Length / secs:0} quadros/s, tipico {d[d.Length / 2]:0.0} ms, 99% ate {d[(int)(d.Length * 0.99)]:0.0} ms, pior {d[^1]:0.0} ms, acima de 12 ms: {d.Count(x => x > 12)}, CPU {load:0}% de um nucleo");
        }
        if (_console)
        {
            await Run("orbita", async i => { _orbit.Do(i % 16 < 12 ? Act.Right : Act.Left); await Task.Delay(130); }, 70);
            Swap(); await Task.Delay(800);
        }
        await Run("estante, 1a passada", async i => { _shelf.ScrollTo(i / 60.0); await Task.Delay(70); }, 61);
        await Run("estante, 2a passada", async i => { _shelf.ScrollTo(1 - i / 60.0); await Task.Delay(70); }, 61);
        await Task.Delay(1000);
        await Run("parado", async i => await Task.Delay(1000), 4);
        me.Refresh(); var c0 = me.TotalProcessorTime; await Task.Delay(4000); me.Refresh();
        o.Add($"parado: CPU {(me.TotalProcessorTime - c0).TotalMilliseconds / 40:0.0}% de um nucleo; memoria privada {me.PrivateMemorySize64 / 1048576} MB, em uso {me.WorkingSet64 / 1048576} MB");
        File.WriteAllLines(file, o);
        Close();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern nint GetClassLongPtrW(IntPtr h, int i);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern nint SendMessageW(IntPtr h, uint m, nint w, nint l);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern nint GetCursor();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr icon, int w, int h, uint step, IntPtr brush, uint flags);
    // Desenha o cursor como o Windows o desenharia, sobre cinza, ampliado depois.
    static void Take(string file, nint cursor)
    {
        IntPtr dc = CreateCompatibleDC(0), bmp = CreateBitmap(64, 64, 1, 32, 0), old = SelectObject(dc, bmp);
        for (int i = 0; i < 64; i++) for (int j = 0; j < 64; j++) SetPixel(dc, i, j, i < 32 ? 0x505050u : 0xD0D0D0u);
        if (cursor != 0) DrawIconEx(dc, 12, 8, cursor, 0, 0, 0, 0, 3);
        using var s = new SkiaSharp.SKBitmap(64, 64);
        for (int i = 0; i < 64; i++) for (int j = 0; j < 64; j++) { uint v = GetPixel(dc, i, j); s.SetPixel(i, j, new((byte)v, (byte)(v >> 8), (byte)(v >> 16))); }
        SelectObject(dc, old); DeleteObject(bmp); DeleteDC(dc);
        using var o = File.Create(file); s.Encode(o, SkiaSharp.SKEncodedImageFormat.Png, 100);
    }
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr CreateBitmap(int w, int h, uint p, uint b, IntPtr d);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr o);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern uint SetPixel(IntPtr dc, int x, int y, uint c);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc, int x, int y);
}
