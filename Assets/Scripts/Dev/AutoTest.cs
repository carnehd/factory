using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Joga sozinho com um rato simulado e guarda imagens: Factory.exe -autotest pasta
    /// Sem esse argumento não faz nada.
    /// </summary>
    public sealed partial class AutoTest : MonoBehaviour
    {
        /// <summary>Com -parte juntar ou -parte resto, dois ensaios fazem o trabalho ao mesmo tempo.</summary>
        static string folder, part;
        readonly List<string> log = new List<string>();
        Mouse mouse;
        Vector2 at;
        bool down, wasDown;
        int failures, shots;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-autotest");
            if (i < 0 || i + 1 >= args.Length) return;
            folder = args[i + 1];
            int p = Array.IndexOf(args, "-parte");
            part = p >= 0 && p + 1 < args.Length ? args[p + 1] : null;
            Directory.CreateDirectory(folder);
            foreach (var f in Directory.GetFiles(folder, "maquinas.json*")) File.Delete(f);
            foreach (var f in Directory.GetFiles(folder, "formas.json*")) File.Delete(f);
            Game.saveFolder = folder;
            Game.start = Game.testStart;
            Game.saveInTests = Game.menuInTests = part is "inicio" or "menujogo";
            if (part != null && (part.StartsWith("elevador") || part == "formas")) { Game.saveInTests = Game.trialMoneyInTests = true; }
            ThumbStore.aside = Path.Combine(folder, "imagens");
            Hud.noWarm = part == "imagensantes";
            if (part is "areacheia" or "arrastarpeca" or "fabricantes" or "medidasguardadas" or "quadro" or "imagens" or "imagensantes" or "reflexos" && File.Exists(Path.Combine(folder, "fabrica.json"))) Game.saveInTests = true;
            Lantern.forced = part is "lampiao" or "desenhar";
            ShapesTower.forced = part is "quadro" or "torre" or "lupa" or "arrastar" or "elementos";
            // O ensaio continua mesmo que se use o computador para outra coisa.
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            DontDestroyOnLoad(new GameObject("AutoTest").AddComponent<AutoTest>().gameObject);
        }

        /// <summary>A tecla que aí vem é do ensaio.</summary>
        bool typing;

        /// <summary>O rato e o teclado de quem está ao computador não podem mexer no ensaio.</summary>
        void Update()
        {
            var w = Game.I ? Game.I.warehouse : null;
            if (w != null && w.Wanted != wanted) { wanted = w.Wanted; log.Add($"      (a linha passa a usar {wanted}; último clique: {lastClick})"); }
            if (Game.I && Root?.panel != null && guarded != Root) Guard(guarded = Root);
            foreach (var d in InputSystem.devices) if ((d is Mouse || d is Keyboard) && d != mouse && d != keys && d.enabled) InputSystem.DisableDevice(d);
        }

        VisualElement guarded;

        /// <summary>Um clique ou uma tecla que não veio do ensaio fica registado e não chega aos botões.</summary>
        void Guard(VisualElement root)
        {
            void Refuse(EventBase e, string what) { if (typing) return; log.Add("      (ignorado: " + what + " de quem está ao computador)"); e.StopImmediatePropagation(); }
            root.RegisterCallback<PointerDownEvent>(e =>
            {
                var size = root.panel.visualTree.layout.size;
                var mine = new Vector2(at.x / Screen.width * size.x, (1 - at.y / Screen.height) * size.y);
                if (!down || ((Vector2)e.position - mine).magnitude > 12) Refuse(e, $"clique em {e.position.x:0}, {e.position.y:0}");
            }, TrickleDown.TrickleDown);
            root.RegisterCallback<NavigationSubmitEvent>(e => Refuse(e, "Enter"), TrickleDown.TrickleDown);
            root.RegisterCallback<KeyDownEvent>(e => Refuse(e, "tecla"), TrickleDown.TrickleDown);
        }

        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;
        void OnLog(string m, string stack, LogType t)
        {
            if (t == LogType.Log || t == LogType.Warning) return;
            failures++;
            log.Add("ERRO " + m + "\n" + stack);
            // Um erro no guião pára-o: acaba já em vez de ficar a janela aberta.
            if (t != LogType.Exception || !stack.Contains(nameof(AutoTest))) return;
            File.WriteAllLines(Path.Combine(folder, "resultado.txt"), log);
            Application.Quit(1);
        }

        void Check(bool ok, string what)
        {
            if (!ok) failures++;
            log.Add((ok ? "OK    " : "FALHA ") + what);
        }

        /// <summary>Só guarda imagens com -imagens.</summary>
        void Shot(string name) { var small = Letters(); if (small.Count > 0) log.Add($"      (letra em {name}: {string.Join("; ", small)})"); if (Array.IndexOf(Environment.GetCommandLineArgs(), "-imagens") >= 0) ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{++shots:00}_{name}.png")); }

        // ---------- Rato simulado ----------

        void Send(Vector2 p)
        {
            // O Windows volta a ligar o rato verdadeiro quando a janela ganha o foco.
            foreach (var d in InputSystem.devices) if (d is Mouse && d != mouse && d != keys && d.enabled) InputSystem.DisableDevice(d);
            mouse.MakeCurrent();
            var s = new MouseState { position = p, delta = p - at };
            at = p;
            if (down) s = s.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left);
            InputSystem.QueueStateEvent(mouse, s);
            if (!Application.isFocused) SendToPanel(s.delta);
            wasDown = down;
        }

        /// <summary>Sem o foco da janela, a interface ignora o rato: recebe os eventos diretamente.</summary>
        void SendToPanel(Vector2 delta)
        {
            var tree = Root.panel.visualTree;
            var size = tree.layout.size;
            Vector2 k = new Vector2(size.x / Screen.width, size.y / Screen.height);
            var e = new Event
            {
                type = down == wasDown ? (down ? EventType.MouseDrag : EventType.MouseMove) : down ? EventType.MouseDown : EventType.MouseUp,
                mousePosition = new Vector2(at.x * k.x, size.y - at.y * k.y), delta = new Vector2(delta.x * k.x, -delta.y * k.y), clickCount = 1
            };
            using EventBase p = down == wasDown ? PointerMoveEvent.GetPooled(e) : down ? PointerDownEvent.GetPooled(e) : PointerUpEvent.GetPooled(e);
            tree.SendEvent(p);
        }

        static ToolStep Drawn(float tilt, float yaw, MillTip form, float wide, int repeat, params (float x, float y)[] line)
        {
            var s = new ToolStep { type = ToolType.Fresa, path = MillPath.Desenho, tilt = tilt, yaw = yaw, form = form, diameter = wide, depth = wide / 2, repeat = repeat };
            foreach (var (x, y) in line) s.pts.Add(new Vector3(x, y, s.pts.Count == 0 ? 1 : 0));
            return s;
        }

        IEnumerator MoveTo(Vector2 p, int frames = 4)
        {
            Vector2 from = at;
            for (int i = 1; i <= frames; i++) { Send(Vector2.Lerp(from, p, i / (float)frames)); yield return null; }
            yield return null;
        }

        IEnumerator Press(bool on) { down = on; Send(at); yield return null; yield return null; }

        IEnumerator Click(Vector2 p)
        {
            yield return MoveTo(p);
            yield return Press(true);
            yield return Press(false);
            yield return null;
        }

        static VisualElement Root => Game.I.GetComponent<UIDocument>().rootVisualElement;

        static Vector2 ScreenOf(VisualElement e)
        {
            var c = e.worldBound.center;
            var size = e.panel.visualTree.layout.size;
            return new Vector2(c.x / size.x * Screen.width, (1 - c.y / size.y) * Screen.height);
        }

        static Vector2 At(Vector3 p) => Game.I.rig.cam.WorldToScreenPoint(p);
        static Vector2 ScreenOf(Vector2Int cell, float y = 0) => Game.I.rig.cam.WorldToScreenPoint(FactoryGrid.World(cell) + Vector3.up * y);

        RawKind wanted;
        string lastClick = "";
        Keyboard keys;

        IEnumerator ClickUi(string name)
        {
            // A meio de um teste da Oficina só há o botão Parar.
            if (name != "ws-test" && !name.StartsWith("ws-rate") && Game.I.workshop.Testing) { yield return ClickUi("ws-test"); yield return Wait(0.1f); }
            lastClick = name;
            name = name switch { "mode-belt" => "bar-belts", "mode-lift" => "belt-tab-3", "belt-details" => "bulk-details", "mode-floor" => "floor-0", "mode-shelf" => "store-tab-1", "rail-material" => "bar-material", "mode-space" => "space-more", "rail-orders" => "order-card", _ => name };
            // A máquina pode estar noutra categoria da fila, ou não ser favorita.
            if (!Seen(Root.Q(name)) && name is not ("open-workshop" or "add-machine") && BarOf(name) == "bar-machines" && Game.I.hud.Reach(name)) yield return Wait(0.2f);
            // Na Oficina, o botão pode estar num painel que ainda não se abriu.
            for (int i = 0; i < 3 && Game.I.workshop.IsOpen && !Seen(Root.Q(name)) && Game.I.workshop.Reach(name); i++) yield return Wait(0.15f);
            // Nos Tapetes, pode estar noutro separador.
            string tab = name.StartsWith("corner-") ? "belt-tab-1" : name.StartsWith("group-corner-") ? "belt-tab-1" : name.StartsWith("group-kind-") || name.StartsWith("group-level-") ? "belt-tab-0" : name.StartsWith("cross-") ? "belt-tab-2" : name.StartsWith("liftway-") || name.StartsWith("lift-") && name.Length == 6 ? "belt-tab-3" : BarOf(name) == "bar-belts" ? "belt-tab-0" : TabOf(name);
            // Um número ou um símbolo, e o tipo da empilhadora, escolhem-se antes.
            if (name.StartsWith("mark-symbol-") && !Seen(Root.Q(name))) yield return ClickUi(int.Parse(name.Substring(12)) < 10 ? "mark-numero" : "mark-simbolo");
            if (name.StartsWith("forklift-add-") && !Seen(Root.Q(name))) yield return ClickUi("truck-type-" + name.Substring(13));
            // Os botões da área só aparecem com a fila fechada: o rato sai de cima dela.
            if (name is "floor-pay" or "floor-cancel" or "space-pay" or "space-cancel" && !Seen(Root.Q(name))) { yield return MoveTo(new Vector2(Screen.width * 0.7f, Screen.height * 0.7f)); yield return Wait(0.6f); }
            if (!Seen(Root.Q(name)) && name.StartsWith("group-") && tab != null && !Seen(Root.Q(tab))) { yield return Click(ScreenOf(Root.Q(Seen(Root.Q("belt-kinds")) ? "belt-kinds" : "bulk-kinds"))); yield return Wait(0.15f); }
            if (!Seen(Root.Q(name)) && tab != null && Seen(Root.Q(tab))) { yield return Click(ScreenOf(Root.Q(tab))); yield return Wait(0.15f); }
            if (!Seen(Root.Q(name)) && BarOf(name) is string bar)
            {
                // Está numa faixa fechada: abre-se como quem joga, a passar o rato pela barra.
                yield return MoveTo(ScreenOf(Root.Q(bar)));
                yield return Wait(0.3f);
                if (!Seen(Root.Q(name)) && (tab == null || !Seen(Root.Q(tab)))) { yield return Click(ScreenOf(Root.Q(bar))); yield return Wait(0.1f); }
                if (!Seen(Root.Q(name)) && tab != null && Seen(Root.Q(tab))) { yield return Click(ScreenOf(Root.Q(tab))); yield return Wait(0.15f); }
            }
            var e = Root.Q(name);
            // Acabado de fazer, um botão ainda não tem tamanho.
            if (!Seen(e)) { yield return Wait(0.1f); e = Root.Q(name); }
            if (!Seen(e)) { Check(false, "não encontrei o botão " + name); yield break; }
            if (e.GetFirstAncestorOfType<ScrollView>() is ScrollView list)
            {
                list.ScrollTo(e);
                yield return Wait(0.05f);
                // A página pode ter-se refeito entretanto: conta o botão que lá está agora.
                e = Root.Q(name) ?? e;
                if (!Seen(e)) { Check(false, "o botão desapareceu: " + name); yield break; }
            }
            yield return Click(ScreenOf(e));
        }

        /// <summary>Abre o painel da Oficina onde está o botão, sem o carregar.</summary>
        IEnumerator Unfold(string id)
        {
            for (int i = 0; i < 3 && !Seen(Root.Q(id)) && Game.I.workshop.Reach(id); i++) yield return Wait(0.15f);
        }

        static bool Seen(VisualElement e)
        {
            if (e == null || !(e.worldBound.width > 1)) return false;
            for (; e != null; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        /// <summary>O separador do Armazém ou do Espaço onde isto está, ou null.</summary>
        static string TabOf(string name)
        {
            bool In(params string[] all) => Array.Exists(all, name.StartsWith);
            return name.StartsWith("store-tab-") || name.StartsWith("space-tab-") ? null
                : In("kept-", "store-go", "store-sees-") ? "store-tab-0" : In("shelf-material-", "shelf-form-", "store-rack") ? "store-tab-1" : In("mode-dock", "entry-card-") ? "store-tab-2" : In("forklift-add-", "truck-type-", "floor-routes") ? "store-tab-3"
                : In("space-factory", "space-store", "space-more", "space-less", "space-drop-level", "space-level-") ? "space-tab-0" : name.StartsWith("floor-") && name.Length == 7 || name == "floor-put" ? "space-tab-1" : In("mark-zona", "zone-card-") ? "space-tab-2" : name.StartsWith("mark-") ? "space-tab-3" : null;
        }

        /// <summary>O botão da barra que abre a faixa onde isto está, ou null.</summary>
        static string BarOf(string name)
        {
            bool In(params string[] all) => Array.Exists(all, name.StartsWith);
            return In("open-workshop", "machine-", "add-machine", "tube-") ? "bar-machines"
                : In("belt-level-", "belt-new-", "corner-", "liftway-", "cross-", "belt-tab-", "belt-put") || (name.StartsWith("belt-") || name.StartsWith("lift-")) && name.Length == 6 ? "bar-belts"
                : In("store-tab-", "store-view") || TabOf(name)?.StartsWith("store-") == true ? "bar-store"
                : name is "mode-move" or "mode-delete" or "bar-factory" or "rail-upgrades" ? "bar-more"
                : In("space-tab-") || TabOf(name)?.StartsWith("space-") == true ? "bar-space" : null;
        }

        /// <summary>Abre a página Fábrica neste separador: 0 Problemas, 1 Máquinas, 2 Tapetes, 3 Armazém, 4 Espaço.</summary>
        IEnumerator Drawer(int tab)
        {
            if (!Game.I.hud.DrawerOpen) yield return ClickUi("bar-factory");
            yield return Wait(0.2f);
            if (Game.I.hud.DrawerTab != tab) yield return ClickUi("drawer-tab-" + tab);
            yield return Wait(0.2f);
        }

        IEnumerator ClickText(string text)
        {
            if (Game.I.workshop.Testing) { yield return ClickUi("ws-test"); yield return Wait(0.1f); }
            Button One() => Root.Query<Button>().Where(b => Seen(b) && (b.text == text || b.Children().Any(c => c is Label l && l.text == text))).First();
            var e = One();
            // Na Oficina, a escolha pode estar numa área que ainda não se abriu.
            if (e == null && Game.I.workshop.ReachText(text)) { yield return Wait(0.15f); e = One(); }
            if (e == null) { Check(false, "não encontrei o botão \"" + text + "\""); yield break; }
            if (e.GetFirstAncestorOfType<ScrollView>() is ScrollView list) { list.ScrollTo(e); yield return Wait(0.05f); }
            yield return Click(ScreenOf(e));
        }

        /// <summary>Adicionar máquina, Desenhar máquina nova.</summary>
        IEnumerator NewDesign()
        {
            yield return ClickUi("open-workshop");
        }

        /// <summary>Com um controlo em cima, o clique não chega ao chão.</summary>
        IEnumerator Choose(string material, string form)
        {
            yield return ClickUi("rail-material");
            yield return Wait(0.2f);
            yield return ClickUi("raw-" + material);
            if (form != null) yield return ClickUi("raw-" + form);
            yield return ClickUi("raw-use");
        }

        IEnumerator DragCells(params Vector2Int[] cells)
        {
            yield return MoveTo(ScreenOf(cells[0]));
            yield return Press(true);
            for (int i = 1; i < cells.Length; i++) yield return MoveTo(ScreenOf(cells[i]), 12);
            yield return Press(false);
            yield return null;
        }

        static IEnumerator Until(Func<bool> done, float seconds)
        {
            for (float t = 0; t < seconds && !done(); t += Time.unscaledDeltaTime) yield return null;
        }

        static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);

        static Vector2Int C(int x, int y) => new Vector2Int(x, y);
        /// <summary>Numa montagem: o movimento dá para as peças da encomenda.</summary>
        static bool Serves => Game.I.workshop.Serves;
        static bool Good => Game.I.workshop.Joins;

        /// <summary>Imagens seguidas do braço a trabalhar na Oficina.</summary>
        IEnumerator FilmTest(string name, int count, float every)
        {
            Game.I.workshop.StartTest();
            for (int i = 0; i < count; i++) { yield return Wait(every); Shot(name); }
            yield return Wait(0.3f);
        }

        /// <summary>Juntar peças: corpo e nariz do foguetão, ferro soldado e um eixo num furo.</summary>
        IEnumerator JoinParts()
        {
            var g = Game.I;
            while (g.orders.Current.title != "Foguetão: corpo e nariz") g.orders.Skip();
            yield return Wait(0.3f);
            Shot("encomenda_montada");
            yield return NewDesign();
            yield return Wait(0.8f);
            Check(g.workshop.Draft.IsAssembler && Serves, "a Oficina abre na montagem e o movimento serve para o corpo e o nariz");
            Shot("juntar_oficina");
            yield return Wait(0.2f);
            var s = g.workshop.Draft.steps[0];
            yield return MoveTo(ScreenOf(Root.Q("handle-move")));
            yield return Press(true);
            yield return MoveTo(at + new Vector2(160, 0), 15);
            yield return Press(false);
            yield return Wait(0.2f);
            Check(Mathf.Abs(s.shiftA) + Mathf.Abs(s.shiftB) > 0.1f && !Serves, $"arrastar a peça 2 para fora deixa de servir (lado {s.shiftA:0.00}, fundo {s.shiftB:0.00})");
            Shot("juntar_mal");
            yield return Wait(0.2f);
            s.shiftA = s.shiftB = 0;
            yield return ClickText("Solda");
            yield return Wait(0.2f);
            Check(!Serves, "a madeira não se solda");
            yield return ClickText("Pregos");
            yield return Wait(0.2f);
            Check(Serves, "com pregos já serve");
            yield return FilmTest("juntar_pregos", 12, 0.42f);
            yield return ClickText("Cola");
            yield return FilmTest("juntar_cola", 12, 0.5f);
            yield return ClickText("Encaixe");
            yield return Wait(0.2f);
            Check(!Good && !Serves && Seen(Root.Q(className: "bad")), "com encaixe, estas duas não ficam presas, e a Oficina avisa");
            yield return FilmTest("juntar_encaixe", 10, 0.42f);
            yield return ClickText("À frente");
            yield return Wait(0.2f);
            Shot("juntar_frente");
            yield return FilmTest("juntar_frente", 10, 0.42f);
            yield return ClickText("Por cima");
            yield return ClickText("Cola");
            yield return Wait(0.2f);
            Check(Serves, "volta à cola por cima e serve outra vez");
            g.workshop.Draft.name = "Juntar foguetão";
            yield return ClickUi("ws-save");
            yield return Wait(0.6f);

            // Dois ramos: o corpo segue a direito, o nariz dá a volta e entra pela célula do braço.
            g.RemoveEntity(g.grid[C(9, 7)]);
            for (int x = 5; x < 22; x++) if (g.grid[C(x, 7)] != null) g.RemoveEntity(g.grid[C(x, 7)]);
            g.Supply(RawForm.Varão);
            ToolStep Blade(float y) => new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, y, 0.5f) };
            g.PlaceMachine(new MachineBlueprint { name = "Corpo", steps = { Blade(0.8f), new ToolStep { type = ToolType.Tinta, color = 4 } } }, C(8, 7), 1);
            g.PlaceMachine(new MachineBlueprint { name = "Nariz", steps = { Blade(0.35f), new ToolStep { type = ToolType.Torno }, new ToolStep { type = ToolType.Tinta } } }, C(8, 10), 1);
            Vector2Int[] Line(Vector2Int a, Vector2Int b)
            {
                var l = new List<Vector2Int> { a };
                while (a != b) { a += C(Math.Sign(b.x - a.x), a.x == b.x ? Math.Sign(b.y - a.y) : 0); l.Add(a); }
                return l.ToArray();
            }
            g.PlaceBelts(Line(C(4, 7), C(7, 7)));
            g.PlaceBelts(Line(C(4, 7), C(4, 10)));
            g.PlaceBelts(Line(C(4, 10), C(7, 10)));
            yield return MoveTo(ScreenOf(C(12, 7)));
            if (g.build.Rotation != 1) Check(false, "a máquina devia estar virada para a entrega");
            Shot("juntar_colocar");
            yield return Wait(0.2f);
            yield return Click(ScreenOf(C(12, 7)));
            var m = g.grid[C(12, 7)] as Machine;
            Check(m != null && m.bp.IsAssembler && g.grid[C(12, 8)] == m, "a máquina de juntar fica em 2 células");
            g.build.SetMode(BuildMode.Select);
            g.PlaceBelts(Line(C(9, 7), C(11, 7)));
            g.PlaceBelts(Line(C(9, 10), C(12, 10)));
            g.PlaceBelts(Line(C(12, 10), C(12, 9)));
            g.PlaceBelts(Line(C(13, 7), Delivery.In));
            int d0 = g.Delivered, w0 = g.Wrong;
            g.simSpeed = 4;
            yield return Until(() => m.Core.Processed >= 1, 60);
            g.simSpeed = 1;
            for (int i = 0; i < 8; i++) { yield return Wait(0.6f); Shot("juntar_linha"); }
            yield return Wait(0.3f);
            g.simSpeed = 4;
            yield return Until(() => g.Delivered >= d0 + 2, 60);
            Check(g.Delivered >= d0 + 2, $"os foguetões montados são aceites ({g.Delivered - d0} certos, {g.Wrong - w0} errados; {m.Core.Processed} montados; mesa {g.dock.Count} de {g.dock.Wanted}; {g.warehouse.feeder.Trace} | {g.warehouse.receiver.Trace}; {g.Delivered})");

            // A mesma linha com outras formas: um cilindro furado e um pino fino, numa máquina acabada de criar.
            foreach (var e in g.grid.entities.ToArray()) g.RemoveEntity(e);
            g.Supply(RawForm.Cubo);
            ToolStep Round(float thick) => new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cilindro, amount = thick };
            g.PlaceMachine(new MachineBlueprint { name = "Tubo", steps = { Round(1), new ToolStep { type = ToolType.Broca } } }, C(8, 7), 1);
            var peg = g.PlaceMachine(new MachineBlueprint { name = "Pino", color = 4, steps = { Round(0.22f) } }, C(8, 10), 1);
            m = g.PlaceMachine(new MachineBlueprint { name = "Encaixar", color = 1, steps = { new ToolStep { type = ToolType.Junta, fixing = Fixing.Encaixe } } }, C(12, 7), 1);
            g.PlaceBelts(Line(Dock.Out, C(7, 7)));
            g.PlaceBelts(Line(C(4, 7), C(4, 10)));
            g.PlaceBelts(Line(C(4, 10), C(7, 10)));
            g.PlaceBelts(Line(C(9, 7), C(11, 7)));
            g.PlaceBelts(Line(C(9, 10), C(12, 10)));
            g.PlaceBelts(Line(C(12, 10), C(12, 9)));
            g.PlaceBelts(Line(C(13, 7), Delivery.In));
            g.rig.LookAt(FactoryGrid.World(C(12, 8)), 11);
            yield return Until(() => m.Core.Processed >= 1, 60);
            Check(m.Core.Processed >= 1 && m.Core.Problem == null, "um pino fino entra num furo largo sem indicar as formas");
            g.simSpeed = 1;
            for (int i = 0; i < 12; i++) { yield return Wait(0.45f); Shot("pino_no_furo"); }
            yield return Wait(0.3f);
            peg.Refit(new MachineBlueprint { name = "Pino grosso", color = 4, steps = { Round(0.6f) } });
            g.simSpeed = 4;
            yield return Until(() => m.Core.Problem != null, 60);
            g.simSpeed = 1;
            yield return Wait(0.5f);
            Check(m.Core.Problem != null && m.Core.Problem.Contains("não entrou"), "um pino mais largo do que o furo não junta e diz porquê");
            Shot("pino_grosso");
            yield return Wait(0.3f);
            g.rig.FitFactory();

            // Repõe a linha de exemplo.
            foreach (var e in g.grid.entities.ToArray()) g.RemoveEntity(e);
            g.BuildExample();
            g.simSpeed = 1;
        }

        IEnumerator Drag(Vector2 from, Vector2 by, int frames = 12)
        {
            yield return MoveTo(from);
            yield return Press(true);
            yield return MoveTo(at + by, frames);
            yield return Press(false);
            yield return Wait(0.1f);
        }

        /// <summary>A página da Oficina: passos, números, voltar atrás, copiar, cadeados e guardar só uma ou todas.</summary>
        IEnumerator WorkshopClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            string Order() => string.Join(" ", w.Draft.steps.ConvertAll(s => s.type.ToString()));
            g.simSpeed = 0;
            g.orders.Bring("Rampa");
            yield return NewDesign();
            yield return Wait(0.8f);
            Check(w.IsOpen && w.Selected == -1 && Seen(Root.Q("ws-material-Madeira")) && Root.Q("ws-material-Madeira").ClassListContains("on") && Root.Q("ws-form-Cubo").ClassListContains("on"), "uma máquina nova abre no material e na forma do pedido");
            Shot("of_entrada");
            yield return Wait(0.3f);
            yield return ClickUi("ws-save");
            Check(w.IsOpen, "sem passos não se coloca");
            yield return ClickUi("ws-material-Ferro");
            yield return Wait(0.1f);
            Check(Root.Query<Label>(className: "match").First().text == "Pede madeira", "com ferro o pedido diz que pede madeira, e a barra muda com o material");
            yield return ClickUi("closed-Rebarbar");
            Check(w.Draft.steps.Count == 0 && Root.Q("closed-Rebarbar").ClassListContains("closed") && Root.Q("tool-Lixa") == null, "com ferro, a lixa não aparece, e a de rebarbar está fechada e não junta nada");
            yield return ClickUi("ws-material-Madeira");

            yield return ClickUi("tool-Lamina");
            yield return Wait(0.3f);
            var s = w.Draft.steps[0];
            Shot("of_lamina");
            yield return Wait(0.3f);
            yield return Drag(ScreenOf(Root.Q("ws-number-Inclinar")), new Vector2(65, 0));
            s = w.Draft.steps[0];
            Check(Mathf.Abs(s.tilt - 45) < 3, $"arrastar um número muda-o ({s.tilt:0}°)");
            Check(Serves, "o pedido fica a dizer que serve");
            Shot("of_serve");
            yield return Wait(0.3f);
            yield return ClickUi("ws-undo");
            Check(w.Draft.steps.Count == 1 && w.Draft.steps[0].tilt == 0, "voltar atrás desfaz o arrasto de uma vez");
            yield return ClickUi("ws-redo");
            Check(Mathf.Abs(w.Draft.steps[0].tilt - 45) < 3, "refazer volta a pô-lo");
            yield return ClickUi("ws-number-Virar");
            yield return Wait(0.2f);
            var f = Root.Q("ws-number-Virar").Q<TextField>();
            Check(f != null, "um clique num número deixa escrever");
            if (f != null) { f.value = "90"; f.Blur(); }
            yield return Wait(0.2f);
            Check(Mathf.Approximately(w.Draft.steps[0].yaw, 90) && Root.Q("ws-number-Virar").Q<TextField>() == null, $"e o que se escreve fica ({w.Draft.steps[0].yaw:0}°)");

            yield return ClickUi("tool-Broca");
            yield return ClickUi("tool-Rotador");
            yield return Wait(0.3f);
            Check(Order() == "Lamina Broca Rotador" && w.Selected == 2, "cada ferramenta entra a seguir ao passo escolhido: " + Order());
            Shot("of_passos");
            yield return Wait(0.3f);
            yield return Drag(ScreenOf(Root.Q("ws-frame-2")), ScreenOf(Root.Q("ws-frame-0")) - ScreenOf(Root.Q("ws-frame-2")), 20);
            Check(Order() == "Rotador Lamina Broca" && w.Selected == 0, "arrastar um quadro troca a ordem: " + Order());
            yield return ClickUi("ws-undo");
            Check(Order() == "Lamina Broca Rotador", "e voltar atrás repõe-na: " + Order());
            yield return ClickUi("ws-frame-0");
            Check(w.Selected == 0 && Seen(Root.Q("ws-number-Virar")), $"clicar num quadro escolhe o passo ({w.Selected})");
            Check(!Seen(Root.Q("ws-off-1")), "o lixo é só o do passo escolhido");
            yield return ClickUi("ws-frame-1");
            yield return ClickUi("ws-off-1");
            Check(Order() == "Lamina Rotador", "o lixo tira o passo: " + Order());
            yield return ClickUi("ws-order");
            yield return Wait(0.5f);
            Check(Seen(Root.Q("ws-look")) && !Seen(Root.Q("ws-want")), "um pedido de uma peça só abre logo em grande");
            Shot("of_tecnico");
            yield return Wait(0.3f);
            yield return ClickUi("ws-look-close");

            // Um passo que não toca na peça fica a vermelho, e guardar pede um segundo clique.
            yield return ClickUi("ws-frame-0");
            w.Draft.steps[0].tilt = 0;
            w.Draft.steps[0].pos = Vector3.one;
            yield return Unfold("ws-number-Altura");
            yield return Drag(ScreenOf(Root.Q("ws-number-Altura")), new Vector2(30, 0));
            yield return Wait(0.2f);
            Check(Root.Q("ws-frame-0").ClassListContains("wrong"), "um passo que não toca na peça fica a vermelho");
            Shot("of_erro");
            yield return Wait(0.3f);
            yield return ClickUi("ws-save");
            Check(w.IsOpen, "com um erro, o primeiro clique em Colocar só avisa");
            yield return Drag(ScreenOf(Root.Q("ws-number-Altura")), new Vector2(-130, 0));

            // Cópia para outro material: a primeira máquina não muda.
            string id = w.Draft.id;
            Root.Q<TextField>("ws-name").value = "Ensaio da página";
            // O nome comprido chega os outros botões para o lado.
            yield return Wait(0.2f);
            yield return ClickUi("ws-colour");
            yield return ClickUi("ws-colour-3");
            Check(w.Draft.color == 3, "a cor da máquina escolhe-se em cima");
            yield return ClickUi("ws-copy");
            yield return Wait(0.1f);
            yield return ClickUi("ws-copy-Ferro");
            Check(w.Draft.id != id && w.Draft.name == "Ensaio da página (ferro)" && w.Draft.steps.Count == 2, "copiar faz outra máquina noutro material: " + w.Draft.name);
            yield return ClickUi("ws-undo");
            Check(w.Draft.id == id && w.Draft.name == "Ensaio da página", "voltar atrás volta à máquina de antes");

            // Guardar, pôr duas e mudar só uma. O Rodar roda alguma coisa, senão guardar avisa primeiro.
            w.Select(1);
            yield return Wait(0.1f);
            yield return ClickUi("ws-plus-Ângulo");
            yield return ClickUi("ws-save");
            yield return Wait(0.4f);
            var saved = g.library.items.Find(b => b.id == id);
            Check(!w.IsOpen && saved != null && saved.steps.Count == 2 && g.build.Mode == BuildMode.Machine, $"Colocar guarda o desenho e volta à fábrica com a máquina na mão ({w.IsOpen}, {saved?.steps.Count}, {g.build.Mode}, {JsonUtility.ToJson(w.Draft?.steps.LastOrDefault())})");
            Shot("of_guardou");
            yield return Wait(0.2f);
            foreach (var e in g.grid.entities.ToArray()) if (e is Machine) g.RemoveEntity(e);
            g.build.SetMode(BuildMode.Select);
            var one = g.PlaceMachine(saved, C(9, 7), 1);
            Machine two = null;
            for (int i = 0; i < 400 && two == null; i++) two = g.PlaceMachine(saved, C(5 + i % 20, 1 + i / 20), 1);
            Check(one != null && two != null, "duas máquinas iguais na linha");
            IEnumerator Edit(Machine m)
            {
                g.OpenWorkshop(m.bp, m);
                yield return Wait(0.5f);
            }
            yield return Edit(one);
            yield return ClickUi("tool-Broca");
            yield return ClickUi("ws-save");
            yield return Wait(0.1f);
            Check(w.IsOpen && Seen(Root.Q("ws-one")) && Seen(Root.Q("ws-all")), "com duas iguais, Guardar pergunta se é só esta");
            Shot("of_pergunta");
            yield return Wait(0.3f);
            yield return ClickUi("ws-back");
            Check(w.IsOpen && Seen(Root.Q("ws-save")), "Voltar continua no desenho");
            yield return ClickUi("ws-save");
            yield return ClickUi("ws-one");
            yield return Wait(0.3f);
            Check(one.bp.steps.Count == 3 && two.bp.steps.Count == 2 && one.bp.id != two.bp.id && one.bp.name == "Ensaio da página 2", "Só esta muda uma e deixa a outra: " + one.bp.name);
            g.RemoveEntity(one);
            one = g.PlaceMachine(saved, C(9, 7), 1);
            yield return Edit(two);
            yield return ClickUi("tool-Broca");
            yield return ClickUi("ws-save");
            yield return ClickUi("ws-all");
            yield return Wait(0.3f);
            Check(one.bp.steps.Count == 3 && two.bp.steps.Count == 3 && one.bp.id == id && two.bp.id == id, "As 2 iguais muda as duas");
            g.RemoveEntity(one);
            g.RemoveEntity(two);

            // Apagar um desenho guardado só com dois cliques.
            g.OpenWorkshop(g.library.items.Find(b => b.id == id));
            yield return Wait(0.4f);
            yield return ClickUi("ws-delete");
            Check(w.IsOpen && g.library.items.Exists(b => b.id == id), "o primeiro clique no lixo só avisa");
            yield return ClickUi("ws-delete");
            yield return Wait(0.2f);
            Check(!w.IsOpen && !g.library.items.Exists(b => b.id == id), "o segundo apaga o desenho");

            // Todos os desenhos guardados abrem, passo a passo, e guardam-se como estavam.
            var args = Environment.GetCommandLineArgs();
            int own = Array.IndexOf(args, "-desenhos");
            var all = new List<MachineBlueprint>(g.library.items);
            if (own >= 0) all.AddRange(JsonUtility.FromJson<Drawings>(File.ReadAllText(args[own + 1])).items);
            var bad = new List<string>();
            foreach (var bp in all)
            {
                string before = JsonUtility.ToJson(bp);
                g.OpenWorkshop(bp);
                yield return null;
                for (int i = -1; i < bp.steps.Count; i++) { w.Select(i); yield return null; yield return null; }
                yield return Wait(0.15f);
                if (own >= 0) Shot("of_guardada");
                if (JsonUtility.ToJson(w.Draft) != before || w.Draft.steps.Count != bp.steps.Count) bad.Add(bp.name);
                g.CloseWorkshop(null);
                yield return null;
            }
            Check(bad.Count == 0, $"os {all.Count} desenhos guardados abrem como estavam. " + string.Join(", ", bad));

            // As faixas dos outros passos.
            g.OpenWorkshop(null);
            yield return Wait(0.6f);
            foreach (var t in new[] { "Broca", "Torno", "Lixa", "Rotador", "Fresa" }) { yield return ClickUi("tool-" + t); yield return Wait(0.5f); Shot("of_" + t); yield return Wait(0.3f); }
            {
                var m = w.Draft.steps[w.Selected];
                float full = PartShape.Raw(RawForm.Cubo).volume;
                Check(m.type == ToolType.Fresa && m.diameter == 0.1f && m.depth == 0.1f, "a Fresa entra com ponta de 10 cm e 10 cm de fundo");
                foreach (var side in new[] { 0, 90 })
                    foreach (MillPath path in new[] { MillPath.Reta, MillPath.Retangulo, MillPath.Circulo })
                        foreach (MillMode mode in ((MillMode[])System.Enum.GetValues(typeof(MillMode))).Where(v => v != MillMode.Marca && (v != MillMode.Saliencia || path != MillPath.Reta)))
                            foreach (int n in new[] { 1, 5 })
                            {
                                (m.tilt, m.yaw, m.path, m.mill, m.repeat, m.depth) = (side, 180, path, mode, n, 0.12f);
                                var r = Processor.Apply(PartShape.Raw(RawForm.Cubo), m);
                                float sum = r.main.volume + (r.offcut?.volume ?? 0);
                                if (r.missed || sum >= full || sum < full * 0.3f || (r.offcut != null) != (mode == MillMode.Recorte)) Check(false, $"fresa {side}° {path} {mode} ×{n}: {sum:0.000} de {full:0.000}");
                            }
                (m.tilt, m.yaw, m.path, m.mill, m.repeat, m.depth) = (90, 180, MillPath.Reta, MillMode.Rasgo, 8, 0.1f);
                w.Select(w.Selected - 1);
                yield return Wait(0.4f);
                Check(GameObject.Find("Mesa rotativa") && GameObject.Find("Braços do torno"), "com outro passo escolhido, a mesa rotativa e os braços do torno continuam à vista");
                w.Select(w.Selected + 1);
                yield return Wait(0.5f);
                Shot("of_fresa_lado");
                yield return Wait(0.3f);
                // Arredondar as arestas só com cliques: Contorno, Curva e 20 cm.
                g.OpenWorkshop(null);
                yield return Wait(0.6f);
                yield return ClickUi("tool-Fresa");
                yield return ClickText("Caixa");
                Check(w.Draft.steps[w.Selected].mill == MillMode.Rasgo, "numa reta, Caixa está apagada");
                yield return ClickText("Retângulo");
                yield return ClickText("Caixa");
                Check(w.Draft.steps[w.Selected].mill == MillMode.Caixa, "num retângulo já se escolhe");
                yield return ClickText("Contorno");
                yield return ClickText("Curva");
                yield return ClickText("20 cm");
                yield return Wait(0.4f);
                m = w.Draft.steps[w.Selected];
                Check(m.path == MillPath.Contorno && m.mill == MillMode.Rasgo && m.form == MillTip.Curva && Mathf.Abs(m.depth - 0.1f) < 1e-4f, $"Contorno, Curva e 20 cm: a profundidade acerta-se a 10 cm ({m.path}, {m.mill}, {m.form}, {m.depth})");
                Shot("of_fresa_contorno");
                yield return Wait(0.3f);
                // Quanto demora o mais pesado.
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Processor.Apply(PartShape.Raw(RawForm.Cilindro), new ToolStep { type = ToolType.Fresa, path = MillPath.Contorno, form = MillTip.Curva, diameter = 0.1f, depth = 0.05f });
                long rim = watch.ElapsedMilliseconds;
                watch.Restart();
                Processor.Apply(PartShape.Raw(RawForm.Cubo), new ToolStep { type = ToolType.Fresa, path = MillPath.Circulo, form = MillTip.Curva, tilt = 90, yaw = 180, diameter = 0.05f, depth = 0.05f, size = Vector3.one * 0.6f, repeat = 24 });
                Check(rim < 200, $"o contorno de um cilindro calcula-se em {rim} ms; o pior caso, em {watch.ElapsedMilliseconds} ms");
            }
            yield return DrawingClicks();
            yield return MillingInView();
            yield return ClickUi("kind-join");
            yield return ClickUi("kind-join");
            yield return Wait(0.5f);
            Check(w.Draft.IsAssembler, "Juntar troca de máquina ao segundo clique");
            Shot("of_juntar");
            yield return Wait(0.3f);
            yield return ClickUi("ws-pair-1");
            yield return Wait(0.1f);
            Check(w.Picking == 1 && Seen(Root.Q("ws-pick-close")), "na de juntar, o botão da Peça abre a escolha das duas");
            yield return ClickUi("tool-Broca");
            yield return ClickUi("tool-Broca");
            yield return ClickUi("ws-material");
            yield return ClickUi("ws-material-Vidro");
            yield return Wait(0.2f);
            yield return ClickUi("kind-furnace");
            yield return ClickUi("kind-furnace");
            yield return ClickText("Desenho");
            yield return Wait(0.5f);
            Check(w.Draft.IsFurnace && Seen(Root.Q<ProfileCanvas>()), "o forno desenha-se com o perfil à direita");
            Shot("of_forno");
            yield return Wait(0.3f);
            yield return ClickUi("ws-test");
            yield return Wait(1);
            Check(w.Testing && !Seen(Root.Q("ws-name")) && Seen(Root.Q("ws-test")), "Testar esconde os menus e deixa só Parar");
            Shot("of_testar");
            yield return Wait(0.3f);
            yield return ClickUi("ws-rate-10");
            Check(w.Testing && Root.Q("ws-rate-10").ClassListContains("on") && !Root.Q("ws-rate-100").ClassListContains("on"), "Muito lenta fica escolhida, com o teste a andar");
            yield return ClickUi("ws-rate-100");
            yield return ClickUi("ws-test");
            Check(!w.Testing && Seen(Root.Q("ws-name")), "Parar volta ao desenho");
            yield return ClickUi("ws-exit");
            yield return Wait(0.2f);
            Check(!w.IsOpen, "o X sai sem guardar");
        }

        /// <summary>Ver a fresa a abrir uma caixa: a peça vai mudando durante o corte, e devagar leva mais tempo.</summary>
        IEnumerator MillingInView()
        {
            var w = Game.I.workshop;
            w.Draft.steps.Clear();
            w.Draft.steps.Add(new ToolStep { type = ToolType.Fresa, mill = MillMode.Caixa, path = MillPath.Retangulo, diameter = 0.1f, depth = 0.3f, size = new Vector3(0.8f, 1, 0.6f) });
            var took = new List<float>();
            foreach (string rate in new[] { "100", "10" })
            {
                w.StartTest();
                yield return Wait(0.1f);
                yield return ClickUi("ws-rate-" + rate);
                var seen = new List<Mesh>();
                float first = 0, end = 0, longest = 0;
                for (float from = Time.unscaledTime; Time.unscaledTime - from < (rate == "10" ? 24 : 4);)
                {
                    yield return null;
                    longest = Mathf.Max(longest, Time.unscaledDeltaTime);
                    var piece = UnityEngine.Object.FindObjectsByType<MeshFilter>().FirstOrDefault(f => f.name == "Peça" && f.GetComponentInParent<Transform>().parent && f.transform.parent.name.StartsWith("Máquina"));
                    if (!piece || seen.Contains(piece.sharedMesh)) continue;
                    if (seen.Count > 0 && first == 0) first = Time.unscaledTime;
                    seen.Add(piece.sharedMesh);
                    end = Time.unscaledTime;
                    if (seen.Count == (rate == "10" ? 120 : 8)) Shot("of_fresa_" + rate);
                }
                took.Add(end - first);
                Check(seen.Count > (rate == "10" ? 100 : 6), $"a {rate}% da velocidade, a peça mostrou {seen.Count} momentos do corte em {end - first:0.0} s; imagem mais demorada, {longest * 1000:0} ms");
                yield return ClickUi("ws-test");
                yield return Wait(0.2f);
            }
            Check(took[1] > took[0] * 3, "Muito lenta demora mais do que Normal");
        }

        /// <summary>O ecrã de desenho da fresa: as doze arestas do cubo, uma a uma, e as outras formas de desenhar.</summary>
        IEnumerator DrawingClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            g.OpenWorkshop(null);
            yield return Wait(0.6f);
            yield return ClickUi("tool-Fresa");
            yield return ClickText("Desenho");
            yield return Wait(0.5f);
            Check(w.Sketching, "escolher Desenho abre o ecrã de desenho");
            yield return ClickText("Curva");
            yield return ClickText("Reto");
            yield return Cut();
            ToolStep Now() => w.Draft.steps[w.Selected];
            Check(Now().path == MillPath.Desenho && Now().pts.Count == 0 && Mathf.Abs(Now().depth - 0.05f) < 1e-4f, "o Desenho começa vazio, com a profundidade da ponta");
            Shot("of_desenho_vazio");
            yield return Wait(0.3f);
            var cube = PartShape.Raw(RawForm.Cubo);
            float edge = 0.05f * 0.05f * (1 - Mathf.PI / 4);
            var done = new HashSet<string>();
            foreach (var side in new[] { "De cima", "Do lado", "De frente", "Outro lado", "De trás" })
            {
                yield return ClickText(side);
                yield return Cut();
                yield return ClickText("Limpar");
                InputSystem.QueueStateEvent(keys ??= InputSystem.AddDevice<Keyboard>("Teclado de teste"), new KeyboardState(Key.LeftShift));
                yield return null;
                foreach (var (a, b) in new[] { (new Vector2(-1, -1), new Vector2(1, -1)), (new Vector2(1, -1), new Vector2(1, 1)), (new Vector2(1, 1), new Vector2(-1, 1)), (new Vector2(-1, 1), new Vector2(-1, -1)) })
                {
                    yield return ClickText("Limpar");
                    // Ao lado do canto: com Shift vai para a grelha, que passa pelas arestas deste cubo.
                    yield return Click(w.DrawSpot(a * 0.985f));
                    yield return Click(w.DrawSpot(b * 0.985f));
                    yield return Cut();
                    var s = Now();
                    var f = Mill.FrameOf(cube, s);
                    var r = Processor.Apply(cube, s);
                    float lost = cube.volume - r.main.volume;
                    bool ok = s.pts.Count == 2 && !r.missed && Mathf.Abs(lost - edge) < 1e-4f;
                    if (!ok) { Check(false, $"{side}, aresta de {a} a {b}: {s.pts.Count} pontos {string.Join(" ", s.pts)}, tirou {lost:0.00000} de {edge:0.00000}"); Shot("of_desenho_falha_" + done.Count); yield return Wait(0.3f); continue; }
                    Vector3 mid = f.At(Vector2.Scale(s.pts[0] + s.pts[1], new Vector2(f.eu, f.ew)) * 0.5f, f.top);
                    done.Add($"{Mathf.Round(mid.x * 2)} {Mathf.Round(mid.y * 2)} {Mathf.Round(mid.z * 2)}");
                }
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return null;
                Shot("of_desenho_" + side.Replace(" ", "_"));
                yield return Wait(0.3f);
            }
            Check(done.Count == 12, $"arredondar as doze arestas do cubo, cada uma com dois cliques ({done.Count} de 12)");

            yield return ClickText("De cima");
            yield return ClickText("Direita");
            yield return ClickText("Limpar");
            yield return Wait(0.8f);
            foreach (var p in new[] { new Vector2(-0.6f, -0.6f), new Vector2(0.6f, -0.6f), new Vector2(0.6f, 0.2f) }) yield return Click(w.DrawSpot(p));
            yield return Click(w.DrawSpot(new Vector2(-0.6f, -0.6f)));
            Check(Now().pts.Count == 4 && MillDrawing.Closed(Now().pts, 0, 3), $"clicar no primeiro ponto fecha a linha ({string.Join(" ", Now().pts)})");
            yield return Drag(w.DrawSpot(new Vector2(0.6f, 0.2f)), w.DrawSpot(new Vector2(0.4f, 0.6f)) - w.DrawSpot(new Vector2(0.6f, 0.2f)));
            Check(Now().pts.Count == 4 && Vector2.Distance(Now().pts[2], new Vector2(0.4f, 0.6f)) < 0.03f, $"puxar um ponto muda-o de sítio ({Now().pts[2]})");
            yield return Cut();
            float groove = Processor.Apply(cube, Now()).main.volume;
            yield return ClickText("Caixa");
            float pocket = Processor.Apply(cube, Now()).main.volume;
            yield return ClickText("Recorte");
            var piece = Processor.Apply(cube, Now());
            Check(groove < 1 && pocket < groove && !piece.missed && piece.offcut != null, $"a mesma linha serve para rasgo, caixa e recorte ({groove:0.000}, {pocket:0.000}, {piece.main.volume:0.000})");
            Shot("of_desenho_recorte");
            yield return Wait(0.3f);
            yield return ClickText("Rasgo");
            yield return ClickText("Limpar");
            // À mão: uma onda de um lado ao outro.
            Vector2 Wave(float t) => new Vector2(Mathf.Lerp(-0.8f, 0.8f, t), 0.4f * Mathf.Sin(t * Mathf.PI * 2));
            yield return MoveTo(w.DrawSpot(Wave(0)));
            yield return Press(true);
            for (int i = 1; i <= 40; i++) yield return MoveTo(w.DrawSpot(Wave(i / 40f)), 1);
            yield return Press(false);
            yield return Wait(0.2f);
            int hand = Now().pts.Count;
            Check(hand >= 6 && hand <= 64 && !Processor.Apply(cube, Now()).missed, $"arrastar em cima da peça desenha à mão, sem rodar a vista ({hand} pontos)");
            yield return ClickText("Nova linha");
            yield return Click(w.DrawSpot(new Vector2(0, 0.8f)));
            Check(Now().pts.Count == hand + 1 && Now().pts[hand].z > 0.5f, "Nova linha começa outra");
            Shot("of_desenho_mao");
            yield return Wait(0.3f);
            yield return ClickUi("sk-done");
            yield return Wait(0.3f);
            Check(!w.Sketching && Now().pts.Count == hand + 1, "Pronto volta à Oficina com o desenho feito");
        }

        [Serializable] sealed class Drawings { public List<MachineBlueprint> items = new List<MachineBlueprint>(); }

        /// <summary>Escolher as duas peças da máquina de juntar, das estantes e das formas genéricas.</summary>
        IEnumerator PairClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            g.simSpeed = 0;
            g.orders.Bring("Rampa");
            yield return NewDesign();
            yield return Wait(0.6f);
            yield return ClickUi("kind-join");
            yield return Wait(0.6f);
            PairPart P(int i) => w.PartAt(i);
            Check(w.Draft.IsAssembler && P(0).from == PairFrom.Genérica && P(0).form == RawForm.Tábua && P(1).form == RawForm.Cubo && Good && Seen(Root.Q("ws-seal-1")) && Seen(Root.Q("ws-seal-2")), "sem pedido de duas peças, abre com uma tábua e um cubo de madeira que se juntam, com os números 1 e 2 por cima");
            Check(w.Draft.pair.Count == 0, "enquanto não se escolhe, o desenho não guarda peças");
            Shot("par_novo");
            yield return Wait(0.3f);

            // Das estantes: põe a peça e não gasta nada.
            foreach (var s in g.warehouse.shelves) if (s.Count == 0) s.Add(6);
            yield return ClickUi("ws-pair-1");
            yield return Wait(0.3f);
            var kind = g.warehouse.shelves.Find(s => s.Count > 0 && s.kind.substance != Substance.Areia).kind;
            int Has() => g.warehouse.shelves.Where(s => s.kind == kind).Sum(s => s.Count);
            int had = Has(), money = g.Money;
            var tile = Root.Q("ws-shelf-" + kind);
            Check(w.Picking == 1 && Seen(tile) && tile.Query<Label>().ToList().Any(l => l.text == had + " na estante"), $"clicar no quadro 1 abre o Armazém, com o que há nas estantes ({kind}: {had})");
            Shot("par_armazem");
            yield return Wait(0.3f);
            yield return ClickUi("ws-shelf-" + kind);
            yield return Wait(0.3f);
            Check(P(0).from == PairFrom.Estante && P(0).form == kind.form && Has() == had && g.Money == money && w.Picking == 1, "escolher uma peça das estantes põe-na, não a gasta e deixa a caixa aberta");

            // Genéricas, com material e medidas, para a peça 2.
            yield return ClickUi("ws-pair-2");
            Check(w.Picking == 2, "o outro quadro passa para a peça 2");
            yield return ClickUi("ws-generic-Madeira");
            yield return ClickUi("ws-generic-Varão");
            yield return Wait(0.2f);
            yield return ClickUi("ws-generic-Alumínio");
            yield return Wait(0.2f);
            Check(P(1).form == RawForm.Varão && P(1).material == Substance.Alumínio, "forma e material genéricos escolhem-se em separado");
            Shot("par_genericas");
            yield return Wait(0.3f);
            float was = P(1).size.x;
            yield return Drag(ScreenOf(Root.Q("ws-picker-numbers") ?? Root.Q("ws-number-Comprido")), new Vector2(-60, 0));
            Check(P(1).size.x < was - 0.1f && Seen(Root.Q("ws-pick-close")), $"arrastar uma medida muda-a, com a caixa aberta ({was * 100:0} para {P(1).size.x * 100:0} cm)");
            yield return ClickUi("ws-pick-flip");
            yield return Wait(0.2f);
            Check(P(1).turn == 1, "Virar põe o varão de pé");
            yield return ClickUi("ws-undo");
            Check(P(1).turn == 0 && P(1).form == RawForm.Varão, "voltar atrás desfaz só o último clique");
            yield return ClickUi("ws-pair-swap");
            yield return Wait(0.2f);
            Check(P(0).form == RawForm.Varão && P(1).from == PairFrom.Estante, "o botão do meio troca a 1 com a 2");
            yield return ClickUi("ws-pair-swap");

            // Fechar: Esc, o X, o mesmo quadro ou um clique na vista.
            yield return Click(new Vector2(Screen.width * 0.62f, Screen.height * 0.62f));
            yield return Wait(0.1f);
            Check(w.Picking == 0 && !Seen(Root.Q("ws-pick-close")), "um clique na vista fecha a escolha");
            yield return ClickUi("ws-pair-1");
            yield return Wait(0.1f);
            Check(w.Picking == 1, "o primeiro quadro da fila de passos abre a peça 1");
            yield return ClickUi("ws-pick-close");
            yield return Wait(0.1f);
            Check(w.Picking == 0, $"e o X fecha ({w.Picking})");

            // Fica no desenho e volta com ele.
            string id = w.Draft.id;
            var chosen = P(1).Key();
            yield return ClickUi("ws-save");
            if (w.IsOpen) yield return ClickUi("ws-save");
            yield return Wait(0.4f);
            var kept = g.library.items.Find(b => b.id == id);
            Check(kept != null && kept.pair.Count == 2, "as peças escolhidas ficam guardadas no desenho");
            g.build.SetMode(BuildMode.Select);
            if (kept != null) g.OpenWorkshop(kept);
            yield return Wait(0.4f);
            Check(P(1).Key() == chosen && P(0).from == PairFrom.Estante, "e voltam quando se abre outra vez");
            yield return ClickUi("ws-test");
            yield return Wait(1.5f);
            Check(w.Testing && !Seen(Root.Q("ws-seal-1")), "Testar usa as peças escolhidas e esconde os números");
            yield return ClickUi("ws-test");
            yield return ClickUi("ws-exit");
            yield return Wait(0.3f);

            // Peças que saem das máquinas já desenhadas.
            string Line() => string.Join(" | ", Root.Q("ws-accepts").Query<Label>().ToList().Select(l => l.text));
            var cutter = new MachineBlueprint { id = "ensaio-corte", name = "Corte de ferro", rawForm = RawForm.Barra, rawOf = Substance.Ferro, steps = { new ToolStep { type = ToolType.Lamina } } };
            g.library.Save(cutter);
            KeepShape(cutter);
            KeepShape(g.library.Find("modelo-forno"));
            yield return NewDesign();
            yield return Wait(0.5f);
            yield return ClickUi("kind-join");
            yield return Wait(0.4f);
            Check(Line() == "Aceita só madeira", "uma máquina nova diz o que aceita: " + Line());
            string mine = w.Draft.id;
            yield return ClickUi("ws-pair-2");
            yield return ClickUi("ws-pick-machines");
            yield return ClickUi("ws-seek-kept");
            yield return Wait(0.3f);
            Check(Seen(Root.Q("ws-from-ensaio-corte")) && Seen(Root.Q("ws-from-modelo-forno")), "o separador das formas mostra as guardadas");
            Shot("par_maquinas");
            yield return Wait(0.3f);
            yield return ClickUi("ws-from-ensaio-corte");
            yield return Wait(0.3f);
            Check(P(1).from == PairFrom.Máquina && P(1).material == Substance.Ferro && Line() == "Aceita madeira com ferro", "escolher a peça de uma máquina põe-na e muda o par: " + Line());
            Shot("par_maquina_escolhida");
            yield return Wait(0.3f);
            yield return ClickUi("ws-undo");
            Check(Line() == "Aceita só madeira", "voltar atrás repõe o par");
            yield return ClickUi("ws-save");
            if (w.IsOpen) yield return ClickUi("ws-save");
            yield return Wait(0.3f);
            var joiner = g.library.items.Find(b => b.id == mine);
            Check(joiner != null && joiner.Accepts == "madeira", "guardada sem escolher, fica com o par que estava à vista: " + joiner?.Accepts);
            g.build.SetMode(BuildMode.Select);

            // Mudar o par de máquinas que já estão na fábrica.
            var spots = new List<Machine>();
            for (int y = 2; y < 14 && spots.Count < 2; y++) for (int x = 6; x < 24 && spots.Count < 2; x += 3) if (g.grid[C(x, y)] == null && g.grid[C(x, y + 1)] == null && g.PlaceMachine(joiner, C(x, y), 1) is Machine put) spots.Add(put);
            Check(spots.Count == 2, "duas máquinas iguais na fábrica");
            IEnumerator Edit(Machine only)
            {
                g.OpenWorkshop(only.bp, only);
                yield return Wait(0.4f);
                yield return ClickUi("ws-pair-2");
                yield return ClickUi("ws-pick-machines");
                yield return ClickUi("ws-from-ensaio-corte");
                yield return Wait(0.2f);
            }
            yield return Edit(spots[0]);
            Check(Line() == "Aceita madeira com ferro | Na fábrica: só madeira" && spots[0].bp.Accepts == "madeira", "mudar o material avisa, e na fábrica ainda nada mudou: " + Line());
            Shot("par_aviso");
            yield return Wait(0.3f);
            yield return ClickUi("ws-undo");
            Check(Line() == "Aceita só madeira", "voltar ao material de antes tira o aviso");
            yield return ClickUi("ws-redo");
            yield return ClickUi("ws-save");
            if (w.IsOpen && Root.Q("ws-changes") == null) yield return ClickUi("ws-save");
            yield return Wait(0.2f);
            Check(Seen(Root.Q("ws-changes")) && Seen(Root.Q("ws-one")) && Seen(Root.Q("ws-all")), "guardar pergunta, com Só esta e As 2 iguais");
            Shot("par_pergunta");
            yield return Wait(0.3f);
            yield return ClickUi("ws-back");
            Check(w.IsOpen && spots[0].bp.Accepts == "madeira" && Root.Q("ws-changes") == null, "Voltar fica na Oficina, sem guardar");
            yield return ClickUi("ws-save");
            if (Root.Q("ws-one") == null) yield return ClickUi("ws-save");
            yield return ClickUi("ws-one");
            yield return Wait(0.3f);
            Check(!w.IsOpen && spots[0].bp.Accepts == "madeira com ferro" && spots[1].bp.Accepts == "madeira", $"Só esta muda só aquela ({spots[0].bp.Accepts}; {spots[1].bp.Accepts})");
            yield return Edit(spots[1]);
            yield return ClickUi("ws-save");
            if (Root.Q("ws-changes") == null) yield return ClickUi("ws-save");
            yield return Wait(0.2f);
            Check(Root.Q("ws-one") == null && Seen(Root.Q("ws-all")) && Root.Q("ws-all").Q<Label>().text == "Guardar", "com uma só máquina, pergunta na mesma, com Guardar e Voltar");
            yield return ClickUi("ws-all");
            yield return Wait(0.3f);
            Check(spots[1].bp.Accepts == "madeira com ferro", "e Guardar muda-a");

            // Uma máquina de antes, sem par: aceita tudo até se escolher.
            var old = g.library.Find("modelo-cola");
            old.pair.Clear();
            g.OpenWorkshop(old);
            yield return Wait(0.4f);
            Check(Line() == "Aceita todos os materiais", "uma máquina de antes continua a aceitar tudo: " + Line());
            yield return ClickUi("ws-exit");
            foreach (var s in spots) g.RemoveEntity(s);
            yield return Wait(0.3f);

            // Com um pedido de duas peças, abre já com as dele.
            string Says() => Root.Query<Label>(className: "match").First().text;
            for (int i = 0; i < 80 && g.orders.Current.parts == null; i++) g.orders.Skip();
            Check(g.orders.Current.parts != null, "há um pedido de duas peças: " + g.orders.Current.title);
            yield return NewDesign();
            yield return Wait(0.6f);
            Check(P(0).from == PairFrom.Pedido && P(1).from == PairFrom.Pedido && Says() != "Pede outras peças" && Root.Query<Label>(className: "ws-share").First().text.EndsWith("%"), "abre com as peças do pedido, com a percentagem: " + Says());
            yield return ClickUi("ws-pair-1");
            yield return ClickUi("ws-pick-store");
            yield return ClickUi("ws-shelf-" + kind);
            yield return Wait(0.2f);
            Check(Says() == "Pede outras peças" && Root.Query<Label>(className: "ws-share").First().text == "", "com outra peça diz que pede outras, sem percentagem");
            Shot("par_pedido");
            yield return Wait(0.3f);
            yield return ClickUi("ws-pick-order");
            yield return Wait(0.2f);
            Check(P(0).from == PairFrom.Pedido && Says() != "Pede outras peças", "um botão volta à peça do pedido");
            yield return ClickUi("ws-pick-close");
            yield return Wait(0.2f);
            yield return ClickText("Atrás");
            yield return Wait(1);
            Check(w.Draft.steps[0].face == JointFace.Trás && Mathf.Abs(Mathf.DeltaAngle(g.rig.cam.transform.eulerAngles.y, 206)) < 25, "Atrás vira a vista para esse lado");
            Shot("par_atras");
            yield return Wait(0.3f);

            // Sem nada nas estantes, só há genéricas.
            foreach (var s in g.warehouse.shelves.ToArray()) g.RemoveEntity(s);
            w.Pick(0);
            yield return Wait(0.1f);
            yield return ClickUi("ws-pair-1");
            yield return ClickUi("ws-pick-store");
            yield return Wait(0.2f);
            Check(Seen(Root.Q("ws-generic-Cubo")) && Root.Q("ws-pick-store").tooltip.Contains("vazio") && Root.Q("ws-pick-store").ClassListContains("dim"), "com o armazém vazio, mostra as genéricas e diz porquê");
            Shot("par_vazio");
            yield return Wait(0.3f);
            yield return ClickUi("ws-exit");
        }

        /// <summary>Em todas as ferramentas e escolhas, nada desliza, sai do ecrã, se tapa ou fica com o texto cortado.</summary>
        IEnumerator WorkshopFits()
        {
            var g = Game.I;
            var w = g.workshop;
            g.simSpeed = 0;
            g.orders.Bring("Rampa");
            yield return NewDesign();
            yield return Wait(0.5f);
            var size = Root.panel.visualTree.layout.size;
            log.Add($"      ecrã de {Screen.width} × {Screen.height}, {size.x:0} × {size.y:0} na medida do jogo");
            int seen = 0;
            string Look()
            {
                var panels = new List<(string name, Rect r)>();
                foreach (var c in new[] { "ws-head", "ws-order", "ws-marks", "ws-sheet", "ws-fly", "ws-numbers", "ws-own", "ws-drawing", "ws-bar" })
                    if (Root.Q(c) is VisualElement e && Seen(e) && e.resolvedStyle.visibility == Visibility.Visible) panels.Add((c, e.worldBound));
                var bad = new List<string>();
                for (int i = 0; i < panels.Count; i++)
                {
                    var r = panels[i].r;
                    if (r.xMin < 0 || r.yMin < 0 || r.xMax > size.x + 0.5f || r.yMax > size.y + 0.5f) bad.Add($"{panels[i].name} sai do ecrã ({r.xMin:0}, {r.yMin:0} a {r.xMax:0}, {r.yMax:0})");
                    for (int k = 0; k < i; k++)
                    {
                        var o = panels[k].r;
                        if (Mathf.Min(r.xMax, o.xMax) - Mathf.Max(r.xMin, o.xMin) > 0.5f && Mathf.Min(r.yMax, o.yMax) - Mathf.Max(r.yMin, o.yMin) > 0.5f) bad.Add($"{panels[i].name} tapa {panels[k].name}");
                    }
                }
                foreach (var c in new[] { "ws-head", "ws-order", "ws-sheet", "ws-fly", "ws-numbers", "ws-own", "ws-bar" })
                {
                    if (!(Root.Q(c) is VisualElement z) || !Seen(z)) continue;
                    if (z.Q<ScrollView>() != null) bad.Add(c + " desliza");
                    // Os botões ficam dentro da sua família e não tapam o título dela.
                    z.Query(className: "ws-group").ForEach(f =>
                    {
                        if (f.resolvedStyle.flexDirection == FlexDirection.Row || !(f.Q(className: "ws-group-title") is VisualElement title)) return;
                        var top = title.worldBound;
                        f.Query<Button>().ForEach(b => { if (Seen(b) && (b.worldBound.yMin < top.yMax - 0.5f || b.worldBound.yMax > f.worldBound.yMax || b.worldBound.xMax > f.worldBound.xMax)) bad.Add($"um botão sai de {f.name}"); });
                    });
                    z.Query<Label>().ForEach(l =>
                    {
                        if (!Seen(l) || l.text == "" || l.ClassListContains("ws-more") || l.parent.ClassListContains("ws-tile-under") || l.parent.ClassListContains("long")) return;
                        var room = l.contentRect;
                        bool wraps = l.resolvedStyle.whiteSpace == WhiteSpace.Normal && l.text.IndexOf(' ') > 0;
                        var need = l.MeasureTextSize(l.text, wraps ? room.width + 1.5f : 0, wraps ? VisualElement.MeasureMode.Exactly : VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                        // Uma palavra maior do que o botão parte-se a meio.
                        float word = 0;
                        foreach (var x in l.text.Split(' ', '\n')) word = Mathf.Max(word, l.MeasureTextSize(x, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x);
                        var box = l.parent.worldBound;
                        if (!wraps && need.x > room.width + 1.5f || word > room.width + 1.5f || need.y > room.height + 2 || l.worldBound.xMin < box.xMin - 1 || l.worldBound.xMax > box.xMax + 1 || l.worldBound.yMax > box.yMax + 1 || l.worldBound.yMin < box.yMin - 1)
                            bad.Add($"«{l.text.Replace('\n', ' ')}» não cabe em {c} (precisa de {Mathf.Max(need.x, word):0} × {need.y:0}, tem {room.width:0} × {room.height:0})");
                    });
                }
                return string.Join("; ", bad.Distinct());
            }
            var all = new List<string>();
            IEnumerator See(string what)
            {
                yield return null;
                yield return null;
                yield return null;
                seen++;
                string bad = Look();
                if (bad != "") all.Add(what + ": " + bad);
                Shot("med_" + what.Replace(" ", "_").Replace(",", ""));
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-imagens") >= 0) yield return Wait(0.35f);
            }
            // Carregar num botão não lhe muda o sítio nem o tamanho: senão o clique falha.
            int pressed = 0;
            IEnumerator Steady(string what)
            {
                // As escolhas só se veem com uma área aberta.
                if (Root.Q("ws-sheet") is VisualElement list && Seen(list) && !Seen(Root.Q("ws-fly")) && list.Query<Button>().ToList().Find(b => b.name.StartsWith("ws-fam-")) is Button area) { yield return ClickUi(area.name); yield return Wait(0.2f); }
                foreach (var c in new[] { "ws-sheet", "ws-fly", "ws-numbers", "ws-own", "ws-bar" })
                    if (Root.Q(c) is VisualElement z && Seen(z))
                        foreach (var b in z.Query<Button>().ToList())
                        {
                            // Um + ou um − já mexeu na peça, e o painel fez-se de novo.
                            if (b.panel == null || !Seen(b)) continue;
                            var r = b.layout;
                            yield return MoveTo(ScreenOf(b));
                            yield return Press(true);
                            yield return null;
                            if (b.panel != null && Mathf.Abs(b.layout.x - r.x) + Mathf.Abs(b.layout.y - r.y) + Mathf.Abs(b.layout.width - r.width) + Mathf.Abs(b.layout.height - r.height) > 1) all.Add($"{what}: ao carregar, {b.name} «{b.Q<Label>()?.text}» muda de {r} para {b.layout}");
                            pressed++;
                            // Larga-se fora do botão, para não o escolher.
                            yield return MoveTo(new Vector2(Screen.width * 0.6f, Screen.height * 0.5f));
                            yield return Press(false);
                        }
            }
            foreach (var m in new[] { "Madeira", "Ferro", "Alumínio", "Vidro" })
            {
                yield return ClickUi("ws-material-" + m);
                yield return See("entra " + m.ToLower());
            }
            // Muitos fornos já desenhados: página e botão Mais.
            var own = g.library.items.ToArray();
            for (int i = 0; i < 24; i++) g.library.items.Add(new MachineBlueprint { name = "Forno grande " + i, steps = { new ToolStep { type = ToolType.Molde, profile = TurnProfile.Cilindro, size = new Vector3(0.3f + i * 0.02f, 0.5f, 0.5f) } } });
            w.Select(-1);
            yield return See("entra vidro, muitos fornos");
            Check(Seen(Root.Q("ws-more-fornos")), "com muitos fornos aparece o botão Mais");
            yield return ClickUi("ws-more-fornos");
            Check(Seen(Root.Q("ws-glass-Forno grande 22")) || Seen(Root.Q("ws-glass-Forno grande 14")) || Root.Q("ws-more-fornos").Q<Label>().text.StartsWith("2/"), "e passa à página seguinte");
            foreach (var b in g.library.items.ToArray()) if (Array.IndexOf(own, b) < 0) g.library.items.Remove(b);

            IEnumerator One(string what, ToolStep s)
            {
                w.Draft.steps.Clear();
                w.Draft.steps.Add(s);
                w.Select(0);
                yield return See(what);
            }
            yield return ClickUi("ws-material-Ferro");
            yield return One("lâmina", new ToolStep { type = ToolType.Lamina, tilt = 45 });
            yield return One("lâmina ao lado", new ToolStep { type = ToolType.Lamina, pos = Vector3.one });
            yield return One("broca", new ToolStep { type = ToolType.Broca });
            yield return One("prensa", new ToolStep { type = ToolType.Prensa, amount = 0.6f });
            yield return One("rodar", new ToolStep { type = ToolType.Rotador });
            foreach (var p in new[] { TurnProfile.Cilindro, TurnProfile.Cone, TurnProfile.Esfera, TurnProfile.Desenho }) yield return One("torno " + p, new ToolStep { type = ToolType.Torno, profile = p, amount = 0.8f });
            foreach (MillPath p in Enum.GetValues(typeof(MillPath)))
                foreach (MillMode m in p is MillPath.Reta or MillPath.Contorno ? new[] { MillMode.Rasgo } : new[] { MillMode.Rasgo, MillMode.Caixa, MillMode.Recorte })
                    yield return One($"fresa {p} {m}", new ToolStep { type = ToolType.Fresa, path = p, mill = m, diameter = 0.1f, depth = 0.1f, size = new Vector3(0.6f, 0.8f, 0.6f), repeat = m == MillMode.Recorte ? 1 : 12, pts = p == MillPath.Desenho ? new List<Vector3> { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0, 0.5f) } : new List<Vector3>() });
            yield return Steady("fresa a desenhar");
            // Muitos passos na fila de cima.
            w.Draft.steps.Clear();
            void Many(int n) { w.Draft.steps.Clear(); for (int i = 0; i < n; i++) w.Draft.steps.Add(new ToolStep { type = ToolType.Fresa, path = MillPath.Retangulo, mill = MillMode.Recorte, diameter = 0.05f, size = Vector3.one * (0.98f - i * 0.02f), keepOut = false }); }
            bool AllSeen(int n)
            {
                var room = Root.Q("ws-film").worldBound;
                var frames = Root.Q("ws-film-row").Children().Where(f => f.userData is int).ToList();
                return frames.Count == n && frames.All(f => Seen(f) && f.worldBound.xMin >= room.xMin && f.worldBound.xMax <= room.xMax) && Root.Q("ws-film").Q<ScrollView>() == null;
            }
            // Uma máquina guardada antes, com mais passos do que o limite de agora.
            Many(14);
            w.Select(13);
            yield return See("catorze passos de antes");
            Check(AllSeen(14), "uma máquina antiga com 14 passos abre e veem-se todos");
            yield return ClickUi("tool-Lamina");
            Check(w.Draft.steps.Count == 14, "mas não se lhe juntam mais");
            Many(10);
            w.Select(9);
            yield return See("dez passos");
            Check(AllSeen(10), $"dez passos veem-se todos sem deslizar, com {Root.Q("ws-frame-0").worldBound.width:0} de largura");
            yield return ClickUi("ws-frame-6");
            Check(w.Selected == 6, "e um clique num quadro estreito escolhe-o");
            var grip = w.Draft.steps[6];
            yield return Drag(ScreenOf(Root.Q("ws-frame-6")), ScreenOf(Root.Q("ws-frame-9")) - ScreenOf(Root.Q("ws-frame-6")), 20);
            Check(w.Draft.steps[9] == grip, "e arrastá-lo troca a ordem");
            yield return MoveTo(ScreenOf(Root.Q("ws-frame-9")));
            yield return See("dez passos, rato em cima");
            yield return ClickUi("ws-off-9");
            Check(w.Draft.steps.Count == 9 && !w.Draft.steps.Contains(grip), "e o X tira-o");
            foreach (TurnProfile p in Enum.GetValues(typeof(TurnProfile)))
                foreach (bool hollow in new[] { false, true }) yield return One($"forno {p} {(hollow ? "oco" : "cheio")}", new ToolStep { type = ToolType.Molde, profile = p, hollow = hollow });
            foreach (JointFace f in Enum.GetValues(typeof(JointFace)))
                foreach (Fixing x in Enum.GetValues(typeof(Fixing))) yield return One($"juntar {f} {x}", new ToolStep { type = ToolType.Junta, face = f, fixing = x });
            // A escolha das peças, com mais materiais do que cabem numa página.
            foreach (var m in new[] { Substance.Ferro, Substance.Alumínio })
                foreach (var f in Warehouse.Forms)
                    for (int i = 0, k = g.warehouse.shelves.Count; i < 6400 && g.warehouse.shelves.Count == k; i++) if (g.warehouse.Refuse(C(-20 + i % 60, -10 + i / 60 % 27), i / 1620) == null) g.PlaceShelf(new RawKind(f, m), C(-20 + i % 60, -10 + i / 60 % 27), i / 1620);
            foreach (var s in g.warehouse.shelves) s.Add(6);
            w.Pick(1);
            yield return Wait(0.1f);
            yield return ClickUi("ws-pick-store");
            yield return See("escolha, armazém");
            log.Add($"      {g.warehouse.shelves.Select(s => s.kind).Distinct().Count()} materiais nas estantes");
            if (Root.Q("ws-more-estantes") != null) { yield return ClickUi("ws-more-estantes"); yield return See("escolha, armazém, página 2"); }
            yield return ClickUi("ws-pick-machines");
            yield return See("escolha, máquinas");
            for (int i = 0; i < 12; i++) g.library.items.Add(new MachineBlueprint { name = "Corte comprido número " + i, steps = { new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, 0.2f + i * 0.05f, 0.5f) } } });
            foreach (var b in g.library.items) KeepShape(b, 0, b.name);
            w.Changed(true);
            yield return ClickUi("ws-seek-kept");
            yield return See("escolha, muitas máquinas");
            Check(Seen(Root.Q("ws-seek-more")), "com muitas máquinas passa-se à página seguinte");
            yield return ClickUi("ws-generic-Madeira");
            yield return See("escolha, genéricas com medidas só para ler");
            yield return Steady("escolha das peças");
            w.Pick(1);
            yield return Wait(0.1f);
            foreach (var f in PairPart.Forms) { yield return ClickUi("ws-generic-" + f); yield return See("escolha, " + f); }
            for (int i = 0; i < 80 && g.orders.Current.parts == null; i++) g.orders.Skip();
            w.Changed(true);
            yield return See("escolha, com o botão do pedido");
            yield return ClickUi("tool-Tinta");
            yield return ClickUi("tool-Tinta");
            yield return See("pintar");
            foreach (var x in all) log.Add("FALHA " + x);
            failures += all.Count;
            Check(pressed > 35, $"{pressed} botões carregados sem se mexerem");
            Check(all.Count == 0 && seen > 45, $"{seen} páginas da Oficina vistas em {Screen.width} × {Screen.height}: nada desliza, sai do ecrã, se tapa ou fica cortado");
            yield return ClickUi("ws-exit");
        }

        /// <summary>Uma encomenda para montar, acertada nos controlos e testada na Oficina.</summary>
        IEnumerator JoinOrder(string title, string name)
        {
            var g = Game.I;
            while (g.orders.Current.title != title) g.orders.Skip();
            yield return NewDesign();
            yield return Wait(0.8f);
            var j = g.workshop.Draft.steps[0];
            j.turn = g.orders.Current.join.turn;
            yield return ClickText(g.orders.Current.join.fixing.ToString());
            yield return Wait(0.2f);
            Check(Serves, "a montagem faz a encomenda sem escolher peças: " + title);
            Shot("juntar_" + name);
            yield return Wait(0.2f);
            yield return FilmTest("juntar_" + name, 12, 0.42f);
            yield return ClickUi("ws-exit");
            yield return Wait(0.4f);
        }

        /// <summary>Janelas, pausa, mover e o cartão, com a linha de exemplo a andar.</summary>
        IEnumerator Windows()
        {
            var g = Game.I;
            yield return ClickUi("speed-0");
            Check(g.simSpeed == 0, "o botão de pausa para a fábrica");
            int made = g.Delivered + g.Wrong;
            yield return Wait(1);
            Check(g.Delivered + g.Wrong == made, "em pausa nada chega à entrega");
            yield return ClickUi("speed-1");
            Check(g.simSpeed == 1, "o botão de andar volta a 1x");

            yield return ClickUi("rail-orders");
            yield return Wait(0.5f);
            Check(g.hud.OrdersOpen, "abre a coluna dos pedidos");
            Shot("janela_pedidos");
            yield return Wait(0.2f);
            yield return ClickUi("orders-close");
            g.hud.OpenOrders(1);
            yield return Wait(0.3f);
            Shot("janela_pedidos_feitos");
            yield return Wait(0.2f);
            g.hud.CloseOrders();
            for (int i = 0; i < 5; i++)
            {
                yield return Drawer(i);
                Shot("fabrica_" + i);
                yield return Wait(0.2f);
            }
            Check(g.hud.DrawerOpen && g.hud.Opened == Hud.Window.None, "a página Fábrica abre-se ao lado, sem janela");
            yield return ClickUi("rail-accounts");
            yield return Wait(0.3f);
            Check(g.hud.Opened == Hud.Window.Accounts && !g.hud.DrawerOpen, "abre a janela das contas, e a Fábrica fecha");
            for (int i = 0; i < 3; i++)
            {
                yield return ClickUi("tab-" + i);
                yield return Wait(0.4f);
                Shot("janela_contas_" + i);
                yield return Wait(0.2f);
            }
            // Guardar uma linha, voltar a pô-la e mudá-la de sítio.
            int wasPace = g.simSpeed, cash = g.Money;
            g.simSpeed = 0;
            yield return Drawer(2);
            yield return Wait(0.2f);
            yield return ClickUi("store-zone");
            yield return Wait(0.4f);
            Check(g.build.Mode == BuildMode.Store && g.hud.Opened == Hud.Window.None, "em Tapetes pega-se na ferramenta de guardar");
            int whole = g.grid.entities.Count;
            yield return MoveTo(ScreenOf(C(8, 6)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(11, 7)), 12);
            yield return Press(false);
            yield return Wait(0.3f);
            Shot("guardar_linha");
            yield return Wait(0.2f);
            yield return ClickUi("store-keep");
            yield return Wait(0.3f);
            Check(g.lines.all.Count == 1 && g.grid[C(9, 7)] == null && g.grid.entities.Count < whole && g.Money == cash, "a linha sai da fábrica e o dinheiro fica igual");
            yield return Drawer(2);
            yield return Wait(0.5f);
            Shot("linhas_guardadas");
            yield return Wait(0.2f);
            yield return ClickUi("line-0");
            yield return Wait(0.2f);
            Shot("linha_guardada");
            yield return Wait(0.2f);
            yield return ClickUi("line-put-0");
            yield return Wait(0.4f);
            var home = g.lines.all[0].HomeSpot;
            yield return MoveTo(ScreenOf(C(home.x, home.y + 3)));
            yield return Wait(0.3f);
            Shot("por_linha");
            yield return Wait(0.2f);
            yield return MoveTo(ScreenOf(home));
            yield return Press(true);
            yield return Press(false);
            yield return Wait(0.3f);
            Check(g.lines.all.Count == 0 && g.grid.entities.Count == whole && g.grid[C(9, 7)] is Machine && g.build.Mode == BuildMode.Select, "e volta ao mesmo sítio com um clique");
            g.build.SetMode(BuildMode.Store);
            yield return Wait(0.3f);
            yield return MoveTo(ScreenOf(C(8, 6)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(11, 7)), 12);
            yield return Press(false);
            yield return Wait(0.3f);
            yield return ClickUi("store-move");
            yield return Wait(0.3f);
            Check(g.build.Mode == BuildMode.Put && g.grid[C(9, 7)] == null, "Mudar de sítio deixa a linha na mão");
            g.build.SetMode(BuildMode.Select);
            yield return Wait(0.3f);
            Check(g.lines.all.Count == 0 && g.grid.entities.Count == whole && g.grid[C(9, 7)] is Machine, "largá-la deixa tudo como estava");

            // Zonas com nome e marcações.
            yield return ClickUi("mark-zona");
            yield return Wait(0.4f);
            Check(g.build.Mode == BuildMode.Mark && g.build.Marking == MarkTool.Zona, "em Espaço, Zona pega na ferramenta");
            yield return MoveTo(ScreenOf(C(7, 6)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(12, 9)), 12);
            yield return Press(false);
            yield return Wait(0.3f);
            Check(g.zones.all.Count == 1 && g.hud.ShownZone == g.zones.all[0] && g.build.Mode == BuildMode.Select, "a zona cria-se ao largar o rato e fica escolhida");
            Check(Seen(Root.Q("zone-color-3")) && !Seen(Root.Q("card-colour")), "as cores da zona estão no painel da esquerda");
            Shot("nova_zona");
            yield return Wait(0.2f);
            yield return ClickUi("zone-color-3");
            yield return Drawer(4);
            Root.Q<TextField>("zone-rename-0").Focus();
            yield return null;
            Root.Q<TextField>("zone-rename-0").value = "Corte";
            Shot("zona_ficha");
            yield return Wait(0.2f);
            yield return ClickUi("bar-factory");
            yield return Wait(0.2f);
            Check(g.zones.all.Count == 1 && g.zones.all[0].name == "Corte" && g.zones.all[0].color == 3 && g.zones.all[0].Rect.Equals(new RectInt(7, 6, 6, 4)) && g.Money == cash - Balance.ZonePrice, "o nome escreve-se na ficha e a cor escolhe-se ao lado");
            yield return ClickUi("mark-faixa");
            yield return ClickUi("mark-color-0");
            yield return ClickUi("mark-style-2");
            yield return MoveTo(ScreenOf(C(4, 9)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(4, 3)), 12);
            yield return Wait(0.1f);
            Shot("faixa");
            yield return Press(false);
            yield return Wait(0.2f);
            Check(g.zones.marks.Count == 1 && g.zones.marks[0].style == 2 && g.zones.marks[0].Length == 6, "a faixa pinta-se ao arrastar");
            yield return ClickUi("mark-seta");
            yield return Wait(0.2f);
            foreach (int x in new[] { 8, 10 }) { yield return MoveTo(ScreenOf(C(x, 5))); yield return Press(true); yield return Press(false); }
            yield return ClickUi("mark-simbolo");
            yield return Wait(0.2f);
            foreach (int s in new[] { 1, 10, 15, 16, 19 })
            {
                yield return ClickUi("mark-symbol-" + s);
                yield return MoveTo(ScreenOf(C(6 + s % 10, 10)));
                yield return Press(true);
                yield return Press(false);
            }
            yield return ClickUi("mark-placa");
            yield return Wait(0.2f);
            Root.Q<TextField>("mark-text").value = "Usar óculos de proteção";
            yield return ClickUi("mark-color-0");
            yield return MoveTo(ScreenOf(C(5, 10)));
            yield return Press(true);
            yield return Press(false);
            yield return Wait(0.2f);
            Check(g.zones.marks.Count == 9 && g.zones.marks[8].text == "Usar óculos de proteção", $"setas, símbolos e placa põem-se com um clique: {g.zones.marks.Count}");
            Shot("marcas");
            yield return Wait(0.2f);
            g.build.SetMode(BuildMode.Select);
            yield return Wait(0.5f);
            Shot("zona_pronta");
            yield return Wait(0.2f);
            g.rig.LookAt(FactoryGrid.World(C(9, 7)), 9);
            yield return Wait(0.8f);
            Shot("zona_perto");
            yield return Wait(0.2f);
            g.rig.FitFactory();
            yield return Wait(0.8f);
            yield return Drawer(4);
            yield return ClickUi("zone-see-0");
            yield return Wait(0.4f);
            Shot("zonas");
            yield return Wait(0.2f);
            yield return ClickUi("card-move");
            yield return Wait(0.4f);
            Check(g.build.Mode == BuildMode.Put && g.zones.all.Count == 0 && g.grid[C(9, 7)] == null, "a zona inteira fica na mão");
            yield return MoveTo(ScreenOf(C(10, 11)));
            yield return Wait(0.3f);
            Shot("mudar_zona");
            yield return Wait(0.2f);
            g.build.SetMode(BuildMode.Select);
            yield return Wait(0.3f);
            Check(g.zones.all.Count == 1 && g.grid.entities.Count == whole && g.grid[C(9, 7)] is Machine, "e largá-la deixa-a no sítio");
            yield return ClickUi("mode-floor");
            yield return Wait(0.3f);
            Shot("chao_opcoes");
            yield return Wait(0.2f);
            yield return ClickUi("mark-faixa");
            yield return ClickUi("mark-apagar");
            yield return MoveTo(ScreenOf(C(7, 10)));
            yield return Press(true);
            yield return Press(false);
            yield return Wait(0.2f);
            Check(g.zones.marks.Count == 8, "Apagar tira a marcação em que se clica");
            // O trajeto da empilhadora laranja, do portão para dentro.
            yield return Wait(0.4f);
            yield return ClickUi("floor-routes");
            yield return Wait(0.3f);
            if (g.build.Mode != BuildMode.Route) { yield return ClickUi("floor-routes"); yield return Wait(0.3f); }
            yield return ClickUi("route-1");
            yield return DragCells(C(-8, 0), C(-8, 5), C(-5, 5));
            yield return Wait(0.3f);
            Shot("trajeto");
            yield return Wait(0.2f);
            var way = g.warehouse.receiver.track;
            // O que estiver ocupado fica de fora.
            var drawn = new List<Vector2Int>();
            for (int z = 0; z <= 5; z++) drawn.Add(C(-8, z));
            for (int x = -7; x <= -5; x++) drawn.Add(C(x, 5));
            drawn.RemoveAll(c => !g.warehouse.Free(c));
            Check(drawn.Count >= 6 && new List<Vector2Int>(way.Cells).Count == drawn.Count && drawn.TrueForAll(way.Has) && !g.warehouse.feeder.track.Any, $"arrastar desenha o trajeto da empilhadora escolhida ({new List<Vector2Int>(way.Cells).Count} de {drawn.Count} células)");
            yield return ClickUi("route-erase");
            yield return DragCells(C(-8, 1), C(-8, 0));
            yield return Wait(0.2f);
            Check(new System.Collections.Generic.List<Vector2Int>(way.Cells).Count == drawn.Count - 2 && !way.Has(C(-8, 0)), "Apagar tira só as células por onde se passa");
            yield return ClickUi("route-free");
            yield return Wait(0.2f);
            Check(!way.Any, "e andar livre apaga o trajeto todo");
            g.build.SetMode(BuildMode.Select);
            foreach (var zn in g.zones.all.ToArray()) g.zones.Remove(zn);
            foreach (var mk in g.zones.marks.ToArray()) g.zones.Remove(mk);
            Dev.GameCheck.SetMoney(cash);
            g.simSpeed = wasPace;
            yield return ClickUi("rail-accounts");
            yield return Wait(0.3f);
            // Em dívida: aviso, encomenda simples e desligar uma zona.
            int rich = g.Money, pace = g.simSpeed;
            g.simSpeed = 0;
            Dev.GameCheck.SetMoney(-240);
            yield return ClickUi("tab-0");
            yield return Wait(0.5f);
            Shot("divida");
            yield return Wait(0.2f);
            var waiting = g.orders.Current;
            yield return ClickUi("debt-simple");
            yield return Wait(0.5f);
            Check(g.orders.Current == g.orders.simple && Root.Q("debt-simple") == null, "em dívida, o botão das Contas passa para a encomenda simples");
            yield return ClickUi("rail-orders");
            yield return Wait(0.4f);
            Shot("encomenda_simples");
            yield return Wait(0.2f);
            yield return ClickUi("order-skip");
            yield return Wait(0.3f);
            Check(g.orders.Current == waiting, "e volta-se ao pedido que estava a meio");
            yield return ClickUi("rail-accounts");
            yield return Wait(0.3f);
            yield return ClickUi("power-zone");
            yield return Wait(0.4f);
            Check(g.build.Mode == BuildMode.Power && g.hud.Opened == Hud.Window.None, "nas Contas pega-se na ferramenta de desligar zonas");
            yield return MoveTo(ScreenOf(C(8, 6)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(10, 8)), 12);
            yield return Press(false);
            yield return Wait(0.3f);
            Shot("desligar_confirmar");
            yield return Wait(0.2f);
            yield return ClickUi("power-off");
            yield return Wait(0.3f);
            Check(g.power.IsOff(C(9, 7)) && g.grid[C(9, 7)].off, "a zona fica desligada");
            Shot("zona_desligada");
            yield return Wait(0.2f);
            yield return MoveTo(ScreenOf(C(8, 6)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(10, 8)), 12);
            yield return Press(false);
            yield return Wait(0.3f);
            yield return ClickUi("power-on");
            yield return Wait(0.3f);
            Check(!g.power.Any && !g.grid[C(9, 7)].off, "e volta a ligar-se");
            Dev.GameCheck.SetMoney(rich);
            g.simSpeed = pace;
            g.build.SetMode(BuildMode.Select);
            yield return Wait(0.2f);
            yield return Drawer(1);
            var m = g.grid[C(9, 7)] as Machine;
            // Em pausa, para as peças que vão saindo não mudarem a contagem nem o dinheiro.
            int speed = g.simSpeed;
            g.simSpeed = 0;
            int count = m.Made, money = g.Money;
            yield return ClickUi("placed-machine-0");
            yield return Wait(0.8f);
            Check(g.hud.Shown == m && g.hud.DrawerOpen && Seen(Root.Q("card-edit")), "um mosaico leva até à máquina e escolhe-a");
            Shot("ver_no_sitio");
            yield return Wait(0.2f);
            g.hud.ToggleFactory();
            g.hud.ShowCard(null);
            g.rig.FitFactory();
            yield return Wait(1.2f);

            // Muda a máquina para o lado e volta a pô-la no sítio.
            while (g.build.Rotation != 1) g.build.Turn();
            yield return Click(ScreenOf(C(9, 7), BeltPath.Top));
            yield return Wait(0.3f);
            yield return ClickUi("card-move");
            Check(g.build.Mode == BuildMode.Move && g.build.Moving == m, "Mover pega na máquina");
            yield return MoveTo(ScreenOf(C(17, 11)));
            yield return Wait(0.2f);
            Shot("mover");
            yield return Wait(0.2f);
            yield return Click(ScreenOf(C(17, 11)));
            var there = g.grid[C(17, 11)] as Machine;
            Check(there != null && g.grid[C(9, 7)] == null && there.Made == count && g.Money == money, "a máquina muda de sítio, sem custos e com a contagem");
            yield return ClickUi("mode-move");
            yield return Click(ScreenOf(C(17, 11), BeltPath.Top));
            Check(g.build.Moving == there, "o botão Mover também pega na máquina");
            yield return Click(ScreenOf(C(9, 7)));
            Check(g.grid[C(9, 7)] is Machine, "a máquina volta à linha");
            g.simSpeed = speed;
            g.build.SetMode(BuildMode.Select);

            yield return ClickUi("add-machine");
            yield return Wait(0.6f);
            Check(g.hud.Opened == Hud.Window.Add, "abre a janela de adicionar máquina");
            Shot("janela_adicionar");
            yield return Wait(0.2f);
            yield return ClickUi("window-close");
            g.hud.Open(Hud.Window.None);
            yield return Wait(0.2f);
            foreach (var mode in new[] { "mode-belt", "mode-lift", "mode-shelf" })
            {
                yield return ClickUi(mode);
                yield return Wait(0.2f);
                Shot(mode);
                yield return Wait(0.2f);
            }
            g.build.SetMode(BuildMode.Select);
            yield return SecondEntry();
        }

        /// <summary>Encomendar material com o rato: preços, quantidades, avisos e dívida.</summary>
        /// <summary>O botão Armazém: fecha e abre a sala das estantes e o pátio.</summary>
        IEnumerator StoreRoomClicks()
        {
            var g = Game.I;
            g.simSpeed = 0;
            Dev.GameCheck.SetMoney(60000);
            var w = g.warehouse;
            for (int i = 0; i < 7 && w.FindSpot(out var at, out int rot); i++) g.PlaceShelf(i % 2 == 0 ? RawKind.Sand : (RawKind)RawForm.Cubo, at, rot);
            w.Store(RawKind.Sand, 96);
            w.Store(RawForm.Cubo, 60);
            g.rig.FitFactory();
            yield return Wait(0.6f);
            Check(g.storeRoom.Open, "nos ensaios começa aberto");
            Shot("sala_aberta");
            yield return Wait(0.3f);
            g.AddForklift(Forklift.Small);
            yield return ClickUi("store-view");
            yield return Wait(0.6f);
            Check(g.storeRoom.Open && !g.StoreOpen, "com o Armazém aberto na barra, as estantes ficam à vista");
            yield return MoveTo(new Vector2(Screen.width * 0.7f, Screen.height * 0.7f));
            yield return Wait(0.6f);
            Check(!g.storeRoom.Open && !w.shelves[0].go.activeSelf && g.storeRoom.Shell.activeSelf, "e fechado o Armazém fecha-se a sala");
            Shot("sala_fechada");
            yield return Wait(0.3f);
            var shelf = w.shelves[0];
            yield return Click(ScreenOf(shelf.origin, BeltPath.Top));
            Check(g.hud.Shown == null && !g.storeRoom.Open, "clicar no teto não escolhe a estante que está por baixo");
            Check(Root.Query<Label>().ToList().Exists(l => l.text.StartsWith("Armazém fechado")), "e a etiqueta diz como abrir");
            g.rig.LookAt(new Vector3(-2, 0, 8), 13, 30, 38);
            yield return Wait(0.5f);
            Shot("sala_perto");
            yield return Wait(0.3f);
            g.rig.LookAt(new Vector3(-1, 0, 7), 7, -20, 25);
            yield return Wait(0.5f);
            Shot("sala_porta");
            yield return Wait(0.3f);
            g.rig.LookAt(new Vector3(-6, 0, -3), 14, 10, 35);
            yield return Wait(0.5f);
            Shot("sala_portao");
            yield return Wait(0.3f);
            // Uma empilhadora a passar a porta.
            var deep = g.PlaceDock(RawKind.Sand, C(9, 11), 1);
            g.rig.LookAt(new Vector3(0, 0, 10), 14, -35, 35);
            g.SetSpeed(1);
            yield return Until(() => w.trucks.Exists(f => !f.Hidden && Mathf.Abs(f.Position.x + 1.5f) < 0.6f && f.Load != null && Mathf.Abs(f.Position.z - 7) > 2), 40);
            g.SetSpeed(0);
            yield return Wait(0.2f);
            Shot("sala_empilhadora");
            Check(w.trucks.Exists(f => !f.Hidden), "vê-se a empilhadora a sair da sala");
            yield return Wait(0.3f);
            g.rig.FitFactory();
            yield return Wait(0.4f);
            yield return ClickUi("store-view");
            yield return Wait(0.3f);
            yield return MoveTo(new Vector2(Screen.width * 0.7f, Screen.height * 0.7f));
            yield return Wait(0.6f);
            Check(g.storeRoom.Open && shelf.go.activeSelf, "outro clique no olho deixa-a sempre aberta");
            var screens = FindObjectsByType<UIDocument>().Where(d => d.name == "Imagem do ecrã").ToList();
            Check(SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null || (screens.Count > 0 && screens.TrueForAll(d => d.rootVisualElement.childCount > 5)), $"o ecrã da empilhadora não se apagou por ter estado escondida ({screens.Count})");
            yield return Click(ScreenOf(shelf.origin, BeltPath.Top));
            Check(g.hud.Shown == shelf, "e já se pode clicar na estante");
            yield return ClickUi("store-view");
            yield return MoveTo(new Vector2(Screen.width * 0.7f, Screen.height * 0.7f));
            yield return Wait(0.6f);
            Check(!g.storeRoom.Open && g.hud.Shown == null, "fechar larga a estante que estava escolhida");
            Shot("sala_fim");
            yield return Wait(0.3f);
        }

        IEnumerator MaterialClicks()
        {
            var g = Game.I;
            g.simSpeed = 0;
            Dev.GameCheck.SetMoney(60000);
            RawKind alu = new RawKind(RawForm.Cubo, Substance.Alumínio);
            void Rack(RawKind k) { g.warehouse.FindSpot(out var at, out int rot); Check(g.PlaceShelf(k, at, rot) != null, "há lugar para a estante"); }
            string Note() => Root.Q<Label>(className: "raw-note").text;
            bool On() => Root.Q("raw-order")?.enabledSelf == true;
            yield return ClickUi("rail-material");
            yield return ClickUi("raw-Alumínio");
            yield return ClickUi("raw-Cubo");
            yield return Wait(0.3f);
            Check(!On() && Note() == "Falta uma estante de " + RawLoad.Name(alu) + ".", "sem estante não se encomenda: " + Note());
            Shot("material_12");
            yield return Wait(0.2f);
            Rack(alu);
            Rack(alu);
            Rack(RawKind.Sand);
            // O que ainda vinha para a linha chega e arruma-se primeiro.
            yield return Pass(() => g.warehouse.yard.Spare == 8);
            yield return Wait(0.5f);
            for (int i = 0; i < 4; i++) yield return ClickUi("amount-more");
            Check(Root.Q<Label>("raw-price").text.Contains("poupas 72 €") && !Root.Q("amount-more").enabledSelf && On(), "com 48 peças poupam-se 72 €: " + Root.Q<Label>("raw-price").text);
            yield return Wait(0.3f);
            Shot("material_48");
            yield return Wait(0.2f);
            int had = g.Money;
            yield return ClickUi("raw-order");
            Check(g.Money == had - 408 && g.warehouse.Outside(alu) == 48, "48 cubos de alumínio custam 408 €");
            yield return Wait(0.5f);
            Check(!On() && Note().StartsWith("Pátio cheio"), "com o pátio todo prometido não se encomenda mais: " + Note());

            // Uma carga pousada devolve-se em dois cliques.
            foreach (var s in g.warehouse.shelves.FindAll(s => s.kind == alu)) g.RemoveEntity(s);
            yield return Pass(() => g.warehouse.yard.Landings().Count == 8);
            Rack(alu);
            Rack(alu);
            yield return Wait(0.5f);
            Shot("material_patio");
            yield return Wait(0.2f);
            int spot = g.warehouse.yard.Landings()[0].bay, worth = Game.ReturnOf(g.warehouse.yard.LoadAt(spot));
            had = g.Money;
            yield return ClickUi("yard-back-" + spot);
            yield return Wait(0.5f);
            Check(g.Money == had && g.warehouse.yard.LoadAt(spot) != null && Root.Q("yard-yes-" + spot) != null && worth == 25, "o valor aparece antes de confirmar");
            Shot("material_devolver");
            yield return Wait(0.2f);
            yield return ClickUi("yard-no-" + spot);
            yield return Wait(0.3f);
            Check(g.Money == had && Root.Q("yard-yes-" + spot) == null, "e pode dizer-se que não");
            yield return ClickUi("yard-back-" + spot);
            yield return Wait(0.3f);
            yield return ClickUi("yard-yes-" + spot);
            yield return Wait(0.5f);
            Check(g.Money == had + worth && g.warehouse.yard.LoadAt(spot) == null, "a carga devolve-se por metade");
            Check(!On() && Note().Contains("mais 1 carga"), "e fica um lugar: " + Note());
            while (g.warehouse.yard.Landings().Count > 0) g.ReturnRaw(g.warehouse.yard.Landings()[0].bay);
            Dev.GameCheck.SetMoney(500);
            yield return Wait(0.5f);
            Check(On() && Note().StartsWith("Ficas com 92"), "avisa quando não chega para as contas do dia: " + Note());
            Shot("material_aviso");
            yield return Wait(0.2f);
            Dev.GameCheck.SetMoney(100);
            yield return Wait(0.5f);
            Check(!On() && Note().Contains("Faltam 308"), "sem dinheiro não se encomenda: " + Note());
            Dev.GameCheck.SetMoney(-100);
            yield return Wait(0.5f);
            Check(!On() && Note().Contains("Em dívida"), "em dívida, material que não é do pedido não se encomenda: " + Note());
            Shot("material_divida");
            yield return Wait(0.2f);
            g.orders.Bring("Vidro de janela");
            yield return ClickUi("raw-Areia");
            for (int i = 0; i < 5; i++) yield return ClickUi("amount-less");
            yield return Wait(0.5f);
            Check(g.orders.Current.raw == RawKind.Sand && On() && Note() == "Vai somar-se à dívida.", "mas o que falta para o pedido atual sim: " + Note());
            had = g.Money;
            yield return ClickUi("raw-order");
            yield return Wait(0.5f);
            Check(g.Money == had - 18 && !On(), "e o custo soma-se à dívida, uma vez só");
            Shot("material_divida_pedido");
            yield return Wait(0.2f);
            yield return ClickUi("rail-accounts");
            yield return Wait(0.4f);
            Shot("material_contas");
            yield return Wait(0.2f);
            Dev.GameCheck.SetMoney(60000);
            yield return Until(() => g.accounts.Past.Count > 0 || Faster(g), 1);
            yield return ClickUi("tab-1");
            yield return Wait(0.4f);
            Shot("material_dias");
            yield return Wait(0.3f);
        }

        /// <summary>Carrega no Shift, ou larga-o.</summary>
        void Shifted(bool on) => InputSystem.QueueStateEvent(keys ??= InputSystem.AddDevice<Keyboard>("Teclado de teste"), on ? new KeyboardState(Key.LeftShift) : new KeyboardState());

        /// <summary>O tapete realista visto de perto, com curvas, divisores e fim de linha, e as imagens por segundo com muitos.</summary>
        /// <summary>Cada ponta do braço realista em quatro momentos do trabalho, de perto.</summary>
        sealed class Bin : IMachineHost
        {
            public readonly int[] items = new int[2];
            public bool TryReserveOut(int slot, PartItem item) => true;
            public void PushOut(int slot, PartItem item) { items[slot]++; item.Destroy(); }
        }

        /// <summary>Na Oficina, pintar é uma máquina à parte: não se junta a outras ferramentas.</summary>
        IEnumerator BoothDesign()
        {
            var g = Game.I;
            var w = g.workshop;
            int kept = g.library.items.Count;
            string Order() => string.Join(" ", w.Draft.steps.Select(s => s.type.ToString()));
            g.OpenWorkshop(null);
            yield return Wait(0.8f);
            yield return ClickUi("tool-Lamina");
            yield return ClickUi("tool-Tinta");
            Check(Order() == "Lamina" && !w.Draft.IsBooth, "com outros passos, o primeiro clique em Pintar só avisa");
            yield return ClickUi("tool-Tinta");
            yield return Wait(0.6f);
            Check(Order() == "Tinta" && w.Draft.IsBooth, "o segundo passa à cabine de pintura, só com a pintura: " + Order());
            Shot("pintar_oficina");
            yield return Wait(0.3f);
            yield return ClickUi("tool-Broca");
            Check(Order() == "Tinta" && w.Draft.IsBooth, "com Pintar escolhido, outra ferramenta não entra: " + Order());
            yield return ClickUi("tool-Broca");
            Check(!w.Draft.IsBooth && !Order().Contains("Tinta") && Order().Contains("Lamina"), "só se troca de máquina, e a outra volta como estava: " + Order());
            yield return ClickUi("ws-undo");
            Check(Order() == "Tinta" && w.Draft.IsBooth, "voltar atrás traz a cabine");
            yield return ClickText("Azul");
            yield return Wait(0.3f);
            Check(w.Draft.steps[0].color == 1, "a cor escolhe-se na faixa");
            yield return ClickText("Topo");
            yield return Wait(0.3f);
            Shot("pintar_oficina_topo");
            yield return Wait(0.3f);
            yield return ClickUi("ws-test");
            for (int i = 0; i < 9; i++) { yield return Wait(0.6f); Shot("pintar_teste_" + i); }
            yield return Wait(0.3f);
            yield return ClickUi("ws-test");
            yield return ClickText("Tudo");
            yield return ClickUi("ws-off-0");
            Check(w.Draft.steps.Count == 0 && !w.Draft.IsBooth, "tirar a pintura deixa uma máquina vazia");
            yield return ClickUi("ws-undo");
            yield return Wait(0.3f);
            yield return ClickUi("ws-save");
            yield return Wait(0.8f);
            Check(!w.IsOpen && g.build.Placing == MachineBlueprint.Booth(1) && g.library.items.Count == kept, "Colocar põe a cabine azul na mão, sem encher a lista de máquinas");
            g.build.SetMode(BuildMode.Select);
        }

        /// <summary>Pôr uma bomba, puxar o tubo até à cabine, mudar a cor, e mudar e apagar tubos, tudo com o rato.</summary>
        IEnumerator TubeClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 20000);
            g.BuildExample();
            g.warehouse.Endless = true;
            g.RemoveEntity(g.grid[new Vector2Int(9, 7)]);
            g.RemoveEntity(g.grid[new Vector2Int(10, 7)]);
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            var m = g.PlaceMachine(MachineBlueprint.Booth(0), C(9, 7), 1);
            g.rig.LookAt(new Vector3(8, 0.8f, 3f), 16, 0, 58);
            yield return Wait(1);
            yield return ClickUi("machine-pump");
            Check(g.build.Mode == BuildMode.Pump, "a bomba está na faixa das máquinas e fica na mão");
            yield return MoveTo(ScreenOf(C(5, 3)));
            yield return Wait(0.4f);
            Shot("tubos_bomba_na_mao");
            yield return Wait(0.2f);
            yield return Click(ScreenOf(C(5, 3)));
            var p = g.grid[C(5, 3)] as Pump;
            Check(p != null && g.build.Mode == BuildMode.Select && g.hud.Shown == p, "um clique põe a bomba, e ela fica escolhida");
            if (p == null) yield break;
            yield return Wait(0.5f);
            Shot("tubos_bomba_escolhida");
            yield return Wait(0.2f);
            yield return ClickUi("card-tube");
            Check(g.build.Mode == BuildMode.Tube, "o botão dela puxa o tubo");
            yield return MoveTo(ScreenOf(C(5, 3)));
            yield return Wait(0.3f);
            Shot("tubos_comecar");
            yield return Wait(0.2f);
            // Até à cabine, largando em cima dela e não na entrada.
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(9, 3)), 12);
            yield return MoveTo(ScreenOf(C(9, 5)), 8);
            yield return Wait(0.3f);
            Shot("tubos_a_desenhar");
            yield return Wait(0.2f);
            yield return MoveTo(ScreenOf(C(9, 7)), 8);
            yield return Wait(0.3f);
            Shot("tubos_na_cabine");
            yield return Wait(0.2f);
            int cells = g.build.TubeLength, money = g.Money;
            yield return Press(false);
            yield return null;
            Check(cells > 6 && money - g.Money == cells * Balance.TubePrice[0] && m.Piped == 1, $"largado em cima da cabine, liga-se à entrada: {cells} células, {money - g.Money} €");
            yield return Wait(3);
            Check(m.Thirst == null && m.bp.steps[0].color == p.Ink, "e a tinta chega lá");
            g.build.SetMode(BuildMode.Select);
            yield return Wait(0.5f);
            Shot("tubos_ligado");
            yield return Wait(0.2f);
            foreach (var (name, at, dist, yaw, pitch) in new[] { ("perto_bomba", new Vector3(5, 1, 3), 3.4f, 25f, 22f), ("perto_bomba_tras", new Vector3(5, 1, 3), 3.4f, 200f, 25f), ("perto_entrada", new Vector3(10, 2, 7.2f), 2.6f, 250f, 30f), ("perto_curva", new Vector3(9, 2.1f, 4), 2.6f, 60f, 25f), ("de_cima", new Vector3(8, 0.8f, 5.5f), 11, 0f, 70f) })
            {
                g.rig.LookAt(at, dist, yaw, pitch);
                yield return Wait(1);
                Shot("tubos_" + name);
                yield return Wait(0.2f);
            }
            g.rig.LookAt(new Vector3(8, 0.8f, 3f), 16, 0, 58);
            yield return Wait(1);

            // Mudar a cor da bomba.
            yield return Click(ScreenOf(C(5, 3), 0.5f));
            yield return Wait(0.3f);
            Check(g.hud.Shown == p, "um clique na bomba escolhe-a");
            yield return ClickUi("card-colour");
            yield return Wait(0.3f);
            Shot("tubos_cores");
            yield return Wait(0.2f);
            money = g.Money;
            int to = p.Ink == 1 ? 3 : 1;
            yield return ClickUi("pump-color-" + to);
            Check(p.Ink == to && g.Money < money, "a cor muda-se na faixa, e paga-se a tinta perdida");
            yield return Wait(0.5f);
            Shot("tubos_a_mudar_de_cor");
            yield return Wait(3);
            Check(m.bp.steps[0].color == to, "e a cabine passa a pintar com ela");
            g.hud.ShowCard(m);
            yield return Wait(0.3f);
            yield return ClickUi("card-colour");
            yield return Wait(0.3f);
            Shot("tubos_cor_da_cabine");
            yield return Wait(0.2f);
            g.hud.ShowCard(null);

            // Um tubo de aço que quer cruzar o outro, e um ramal.
            yield return ClickUi("tube-1");
            Check(g.build.Mode == BuildMode.Tube && g.build.TubeKind == TubeKind.Aço, "o tubo de aço está na faixa");
            money = g.Money;
            yield return MoveTo(ScreenOf(C(7, 1)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(7, 5)), 14);
            yield return Wait(0.3f);
            Shot("tubos_cruzar");
            yield return Wait(0.2f);
            Check(g.tubes.At(C(7, 3)) != null && g.build.TubeLength > 6, $"há ali um tubo, e o novo dá a volta ({g.build.TubeLength} células)");
            yield return MoveTo(ScreenOf(C(7, 3)), 6);
            yield return Wait(0.2f);
            money = g.Money;
            yield return Press(false);
            Check(money - g.Money == 2 * Balance.TubePrice[1] && g.tubes.At(C(7, 3)).Ways == 3, $"largado em cima do outro, junta-se a ele ({money - g.Money} €)");
            yield return Wait(2);
            g.rig.LookAt(new Vector3(7, 2.1f, 2.6f), 2.6f, 60, 30);
            yield return Wait(1);
            Shot("tubos_te");
            yield return Wait(0.2f);
            g.rig.LookAt(new Vector3(8, 0.8f, 3f), 16, 0, 58);
            yield return Wait(1);

            // Mudar um troço de sítio. Com a fábrica parada, para o dinheiro só mexer por causa dos tubos.
            int speed = g.simSpeed;
            g.simSpeed = 0;
            yield return ClickUi("tube-move");
            yield return MoveTo(ScreenOf(C(7, 2)));
            yield return Wait(0.3f);
            Shot("tubos_mudar");
            yield return Wait(0.2f);
            money = g.Money;
            yield return Click(ScreenOf(C(7, 2)));
            Check(g.build.TubeMoving?.Count == 2, "um clique pega no troço todo");
            yield return DragCells(C(6, 1), C(6, 3));
            Check(g.Money == money && g.tubes.At(C(7, 2)) == null && g.tubes.At(C(6, 2)) != null, $"desenhado noutro sítio, muda de graça ({money - g.Money} €)");
            // Largar a meio não perde nada.
            yield return Click(ScreenOf(C(6, 2)));
            Check(g.build.TubeMoving != null, "pega-se outra vez");
            g.build.SetMode(BuildMode.Select);
            Check(g.tubes.At(C(6, 2)) != null && g.Money == money, "desistir deixa o tubo onde estava");

            yield return ClickUi("tube-cut");
            yield return MoveTo(ScreenOf(C(6, 2), RealTube.High));
            yield return Wait(0.3f);
            Shot("tubos_apagar");
            yield return Wait(0.2f);
            Check(g.build.HoverText.StartsWith("Apagar 1 célula") && g.build.HoverText.Contains("Shift"), "sem Shift é uma célula, e diz que há mais: " + g.build.HoverText);
            Shifted(true);
            yield return Wait(0.2f);
            Check(g.build.HoverText.StartsWith("Apagar 5 células") || g.build.HoverText.Contains("células de tubo"), "com Shift é o percurso: " + g.build.HoverText);
            Shot("tubos_apagar_shift");
            yield return Wait(0.2f);
            yield return Click(ScreenOf(C(6, 2), RealTube.High));
            Shifted(false);
            Check(g.tubes.At(C(6, 1)) == null && g.tubes.At(C(6, 2)) == null && g.Money == money + 8, "um clique com Shift no próprio tubo apaga o percurso e devolve metade");

            g.simSpeed = speed;

            // Mais dois tubos na mesma cabine, e escolher a cor.
            g.rig.LookAt(new Vector3(9, 0.8f, 6.2f), 15, 0, 58);
            g.PlacePump(3, C(13, 9), 0);
            g.PlacePump(0, C(12, 4), 0);
            yield return Wait(1);
            foreach (var from in new[] { C(13, 9), C(12, 4) })
            {
                yield return ClickUi("tube-0");
                yield return MoveTo(ScreenOf(from));
                yield return Press(true);
                yield return MoveTo(ScreenOf(C(10, 7), 1), 12);
                yield return Wait(0.2f);
                if (from.y == 4) Shot("tubos_terceiro");
                yield return Wait(0.2f);
                yield return Press(false);
                yield return null;
            }
            Check(m.Piped == 3, $"a cabine fica com três tubos ({m.Piped})");
            g.build.SetMode(BuildMode.Select);
            yield return Wait(3);
            g.hud.ShowCard(m);
            yield return Wait(0.3f);
            yield return ClickUi("card-colour");
            yield return Wait(0.3f);
            Shot("tubos_tres_cores");
            yield return Wait(0.2f);
            foreach (int i in Enumerable.Range(0, m.Inks.Count).Where(i => m.Inks[i] != Machine.NoTube).Reverse().ToArray())
            {
                yield return ClickUi("booth-ink-" + i);
                Check(m.Chosen == i && m.bp.steps[0].color == m.Inks[i], $"a cor escolhe-se num clique ({m.Inks[i]})");
            }
            g.hud.ShowCard(null);
            g.rig.LookAt(new Vector3(10, 1.8f, 7.4f), 4.6f, 235, 42);
            yield return Wait(1);
            Shot("tubos_tres_de_perto");
            yield return Wait(0.2f);
            g.rig.LookAt(new Vector3(9, 0.8f, 6.2f), 15, 0, 58);
            yield return Wait(1);

            // Com o botão Apagar de sempre.
            g.build.SetMode(BuildMode.Delete);
            var inlet = m.cells.SelectMany(c => g.tubes.All(c) ?? new List<Tube>()).First(t => t.ink == 3);
            var mine = g.tubes.Run(inlet);
            // Uma célula de cada vez.
            var middle = mine[mine.Count / 2];
            yield return Click(ScreenOf(middle.cell, RealTube.High));
            Check(g.tubes.All(middle.cell)?.Contains(middle) != true && mine.Count(t => g.tubes.All(t.cell)?.Contains(t) == true) == mine.Count - 1, $"no Apagar de sempre, um clique num tubo leva só essa célula ({mine.Count} → {mine.Count(t => g.tubes.All(t.cell)?.Contains(t) == true)})");
            Check(inlet.ink < 0 || inlet == middle, "a parte que ficou solta deixa de ter tinta");
            // E com Shift o resto, de um lado e do outro.
            foreach (var half in new[] { mine[mine.Count / 2 - 1], mine[mine.Count / 2 + 1] })
            {
                if (g.tubes.All(half.cell)?.Contains(half) != true) continue;
                Shifted(true);
                yield return Click(ScreenOf(half.cell, RealTube.High));
                Shifted(false);
                yield return null;
            }
            Check(mine.TrueForAll(t => g.tubes.All(t.cell)?.Contains(t) != true) && m.Piped == 2, $"o Apagar de sempre também apaga tubos ({mine.Count} células)");
            g.build.SetMode(BuildMode.Select);
            yield return ClickUi("bar-machines");
            yield return Wait(1);
            Shot("tubos_faixa");
            yield return Wait(0.3f);
            yield return ThreeTubes();
        }

        /// <summary>Três tubos lado a lado, desenhados, apagados e mudados com o rato.</summary>
        IEnumerator ThreeTubes()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable).ToArray()) g.RemoveEntity(e);
            g.CutTubes(g.grid.tubes.Values.SelectMany(t => t).ToList());
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 20000);
            g.simSpeed = 1;
            var m = g.PlaceMachine(MachineBlueprint.Booth(0), C(13, 7), 2);
            for (int i = 0; i < 3; i++) g.PlacePump(i, C(3, 3 + i), 0);
            g.rig.LookAt(new Vector3(8.5f, 0.8f, 5f), 15, 0, 58);
            yield return Wait(1);
            // Todos pelo mesmo corredor, até à cabine: é o jogo que escolhe o lugar de cada um.
            foreach (var (from, tool) in new[] { (C(3, 4), 0), (C(3, 3), 1), (C(3, 5), 1) })
            {
                yield return ClickUi("tube-" + tool);
                yield return MoveTo(ScreenOf(from, 0.6f));
                yield return Press(true);
                yield return MoveTo(ScreenOf(C(4, FactoryGrid.Z(from))), 4);
                yield return MoveTo(ScreenOf(C(5, 4)), 6);
                yield return MoveTo(ScreenOf(C(12, 4)), 16);
                yield return MoveTo(ScreenOf(m.center, 1), 12);
                yield return Wait(0.2f);
                Shot("tres_" + FactoryGrid.Z(from));
                yield return Wait(0.2f);
                yield return Press(false);
                yield return null;
            }
            int three = g.grid.tubes.Values.Count(t => t.Count == 3);
            Check(m.Piped == 3 && three > 5, $"três tubos arrastados pelo mesmo corredor chegam os três à cabine ({m.Piped}, {three} células com três)");
            Check(g.tubes.Touching().Count == 0, "sem se tocarem");
            g.build.SetMode(BuildMode.Select);
            yield return Wait(5);
            Shot("tres_todos");
            yield return Wait(0.2f);
            // Todas as vistas de perto que dizem se está bem: a direito, na curva e na cabine.
            var bend = g.grid.tubes.Where(t => t.Value.Count == 3 && t.Value.Exists(x => x.links != 5 && x.links != 10)).Select(t => t.Key).FirstOrDefault();
            foreach (var (name, at, turn) in new[] { ("direito", C(8, 4), 20f), ("curva", bend, 200f), ("cabine", m.center + Dir.Cell(m.rot), 200f), ("bombas", C(4, 4), 60f) })
            {
                g.rig.LookAt(FactoryGrid.World(at) + Vector3.up * 2.1f, 2.9f, turn, 40);
                yield return Wait(1);
                Shot("tres_" + name);
                yield return Wait(0.2f);
            }
            g.rig.LookAt(new Vector3(8.5f, 0.8f, 5f), 11, 0, 58);
            yield return Wait(1);

            // Apagar e mudar só o que está debaixo do rato.
            g.simSpeed = 0;
            Shifted(true);
            foreach (int ink in new[] { 1, 0, 2 })
            {
                var t = g.tubes.All(C(8, 4)).Find(x => x.ink == ink);
                var on = FactoryGrid.World(t.cell) + Vector3.forward * (t.Lane(1) * RealTube.Gap) + Vector3.up * RealTube.High;
                yield return ClickUi("tube-cut");
                yield return MoveTo(g.rig.cam.WorldToScreenPoint(on));
                yield return Wait(0.2f);
                if (ink == 1) Shot("tres_apagar");
                yield return Wait(0.2f);
                int others = g.tubes.All(C(8, 4)).Count;
                yield return Click(g.rig.cam.WorldToScreenPoint(on));
                Check(g.tubes.All(C(8, 4)) is var left && (left?.Count ?? 0) == others - 1 && (left == null || !left.Contains(t)), $"apaga-se só o tubo em que se carrega (cor {ink})");
                if (others == 1) break;
                if (ink == 1)
                {
                    // Outro de volta ao meio, com o rato.
                    yield return ClickUi("tube-0");
                    yield return DragCells(C(3, 4), C(12, 4));
                    Check(g.tubes.All(C(8, 4)).Count == 3, "e volta a caber um no meio");
                    g.CutTubes(g.tubes.Run(g.tubes.At(C(3, 4))));
                }
            }
            Shifted(false);
            g.build.SetMode(BuildMode.Select);
            yield return Wait(0.3f);
        }

        /// <summary>Pôr a cabine de pintura com o rato, vê-la pintar e mudar-lhe a cor.</summary>
        IEnumerator BoothClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 20000);
            g.BuildExample();
            g.warehouse.Endless = true;
            g.RemoveEntity(g.grid[new Vector2Int(9, 7)]);
            g.RemoveEntity(g.grid[new Vector2Int(10, 7)]);
            yield return Wait(0.3f);
            yield return ClickUi("machine-booth");
            Check(g.build.Mode == BuildMode.Machine && g.build.Placing.IsBooth, "a cabine está na faixa das máquinas e fica na mão");
            for (int i = 0; i < 4 && g.build.Rotation != 1; i++) g.build.Turn();
            yield return MoveTo(ScreenOf(new Vector2Int(9, 7)));
            yield return Wait(0.4f);
            Shot("pintar_na_mao");
            yield return Wait(0.2f);
            yield return Click(ScreenOf(new Vector2Int(9, 7)));
            var m = g.grid[new Vector2Int(9, 7)] as Machine;
            Check(m != null && m.bp.IsBooth && m.cells.Count == 4, "um clique põe-na no chão");
            if (m == null) yield break;
            g.build.SetMode(BuildMode.Select);
            foreach (var (ink, from, to) in new[] { (0, new Vector2Int(10, 5), new Vector2Int(10, 7)), (1, new Vector2Int(10, 10), new Vector2Int(10, 8)) })
            {
                g.PlacePump(ink, from, 0);
                var way = new List<Vector2Int>();
                for (var c = from; c != to; c += new Vector2Int(0, System.Math.Sign(to.y - from.y))) way.Add(c);
                way.Add(to);
                g.PlaceTube(way, TubeKind.Plástico);
            }
            g.rig.LookAt(new Vector3(9.4f, 0.8f, 7.4f), 4.6f, 115, 26);
            var shape = new[] { RawForm.Cubo, RawForm.Tábua, RawForm.Varão, RawForm.Chapa };
            foreach (var f in shape)
            {
                g.Supply(f);
                yield return Wait(9);
                int n = m.Made;
                for (int i = 0; i < 1200 && m.Made == n; i++) yield return null;
                for (int i = 0; i < 9; i++) { yield return Wait(0.42f); Shot("pintar_" + f + "_" + i); }
            }
            g.rig.LookAt(new Vector3(9.4f, 0.8f, 7.4f), 5.5f, 40, 48);
            yield return Wait(1);
            Shot("pintar_de_cima");
            yield return Wait(0.2f);
            g.rig.LookAt(new Vector3(10.5f, 1.9f, 7.4f), 2.2f, 260, 40);
            yield return Wait(1);
            Shot("pintar_entradas");
            yield return Wait(0.2f);
            g.rig.LookAt(new Vector3(9.4f, 0.8f, 7.4f), 5.5f, 40, 48);
            yield return Wait(1);
            yield return Wait(0.3f);
            yield return Click(ScreenOf(new Vector2Int(9, 7)));
            yield return Wait(0.3f);
            Check(g.hud.Shown == m, "um clique escolhe-a");
            yield return ClickUi("card-colour");
            yield return Wait(0.3f);
            Shot("pintar_cores");
            yield return ClickUi("booth-ink-1");
            Check(m.bp.steps[0].color == 1, "a cor muda num clique");
            yield return Wait(8);
            Shot("pintar_azul");
            yield return Wait(0.3f);
            Check(m.LastOut(m.OutCell(0)) is PartShape s && s.TagShare(FaceTag.FirstPaint + 1) > 0.99f, "e as peças saem dessa cor");
            foreach (var (n, near, far) in Part.Made()) if (n.Contains("abine")) log.Add($"{n}: {near} triângulos, {far} ao longe");
        }

        IEnumerator ArmLooks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.ToArray()) g.RemoveEntity(e);
            var place = new GameObject("Ensaio do braço").transform;
            place.position = new Vector3(9, 0, 7);
            var cases = new (string name, RawForm raw, ToolStep step)[]
            {
                ("corrente", RawForm.Cubo, new ToolStep { type = ToolType.Lamina }),
                ("disco", RawForm.Tábua, new ToolStep { type = ToolType.Lamina, tilt = 90 }),
                ("disco_deitado", RawForm.Chapa, new ToolStep { type = ToolType.Lamina, tilt = 90, yaw = 90 }),
                ("broca", RawForm.Cubo, new ToolStep { type = ToolType.Broca, diameter = 0.2f }),
                ("broca_lado", RawForm.Cubo, new ToolStep { type = ToolType.Broca, tilt = 90, diameter = 0.3f }),
                ("torno", RawForm.Cilindro, new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cone }),
                ("torno_deitado", RawForm.Varão, new ToolStep { type = ToolType.Torno, axis = 0, profile = TurnProfile.Cone }),
                ("fresa_caixa", RawForm.Cubo, new ToolStep { type = ToolType.Fresa, mill = MillMode.Caixa, path = MillPath.Retangulo, diameter = 0.1f, depth = 0.2f, size = new Vector3(0.7f, 1, 0.6f) }),
                ("fresa_rasgo", RawForm.Cubo, new ToolStep { type = ToolType.Fresa, path = MillPath.Circulo, diameter = 0.05f, depth = 0.1f, size = new Vector3(0.7f, 1, 0.7f) }),
                ("fresa_dentes", RawForm.Cilindro, new ToolStep { type = ToolType.Fresa, tilt = 90, yaw = 180, turn = 90, diameter = 0.05f, depth = 0.08f, size = new Vector3(1, 1, 1), repeat = 12 }),
                ("fresa_recorte", RawForm.Chapa, new ToolStep { type = ToolType.Fresa, mill = MillMode.Recorte, path = MillPath.Circulo, diameter = 0.05f, size = new Vector3(0.7f, 1, 0.7f), offcut = Offcut.Saida1 }),
                ("fresa_redonda", RawForm.Cubo, new ToolStep { type = ToolType.Fresa, path = MillPath.Contorno, form = MillTip.Curva, diameter = 0.2f, depth = 0.1f }),
                ("fresa_doze", RawForm.Barra, new ToolStep { type = ToolType.Fresa, tilt = 90, yaw = 180, path = MillPath.Contorno, form = MillTip.Curva, diameter = 0.1f, depth = 0.05f, repeat = 4 }),
                ("fresa_bico", RawForm.Cilindro, new ToolStep { type = ToolType.Fresa, path = MillPath.Contorno, form = MillTip.Bico, diameter = 0.2f, depth = 0.1f }),
                ("fresa_bola", RawForm.Tábua, new ToolStep { type = ToolType.Fresa, mill = MillMode.Caixa, path = MillPath.Retangulo, form = MillTip.Bola, diameter = 0.1f, depth = 0.05f, size = new Vector3(0.8f, 1, 0.8f) }),
                ("fresa_pe", RawForm.Cubo, Drawn(90, 90, MillTip.Curva, 0.1f, 4, (1, -1), (1, 1))),
                ("fresa_longe", RawForm.Cubo, Drawn(90, 0, MillTip.Curva, 0.2f, 1, (-1, -1), (-1, 1), (1, 1), (1, -1))),
                ("fresa_tras", RawForm.Barra, Drawn(90, 270, MillTip.Bico, 0.1f, 1, (-1, 1), (1, 1))),
                ("fresa_mao", RawForm.Cubo, Drawn(0, 0, MillTip.Bola, 0.1f, 1, (-0.8f, -0.4f), (-0.4f, 0.5f), (0, -0.5f), (0.4f, 0.5f), (0.8f, -0.4f))),
                ("prensa", RawForm.Cubo, new ToolStep { type = ToolType.Prensa, amount = 0.5f }),
                ("garra", RawForm.Cubo, new ToolStep { type = ToolType.Rotador }),
                ("garra_lado", RawForm.Cubo, new ToolStep { type = ToolType.Rotador, axis = 0 }),
                ("tinta", RawForm.Cubo, new ToolStep { type = ToolType.Tinta, color = 1 }),
            };
            foreach (var (name, raw, step) in cases)
            {
                foreach (Transform t in place) Kit.DestroyTree(t.gameObject);
                var bp = new MachineBlueprint { color = name.Length % 3, steps = { step } };
                MachineModel.Body(bp, place);
                var arm = RobotArm.For(bp, place);
                var tool = new ToolVisual(step, place);
                var shape = PartShape.Raw(raw);
                var piece = new PartItem(shape, place);
                if (name.StartsWith("torno"))
                {
                    var bits = new GameObject("Aparas");
                    bits.transform.SetParent(place, false);
                    var cg = new Part.Group();
                    Part.Get("Aparas", RealTips.Curls).Show(bits.transform, cg);
                    cg.Close(bits);
                }
                foreach (float u in new[] { 0.1f, 0.3f, 0.5f, 0.7f })
                {
                    tool.Pose(shape, u, arm);
                    tool.DeformPart(piece, shape, u, out var p, out var r);
                    piece.t.localPosition = p;
                    piece.t.localRotation = r;
                    g.rig.LookAt(place.position + new Vector3(-0.4f, 0.8f, 0), name.StartsWith("torno") ? 2.4f : 3.2f, u < 0.4f ? 35 : 125, 22);
                    yield return Wait(0.35f);
                    Shot(name + "_" + u);
                    yield return null;
                    yield return null;
                }
                if (name.StartsWith("fresa")) Check(RobotArm.Longest < 1.05f, $"{name}: o braço chega sem esticar ({RobotArm.Longest:0.000})");
                if (step.type == ToolType.Fresa)
                {
                    var res = Processor.Apply(shape, step);
                    Check(!res.missed && res.main.volume < shape.volume * 0.998f && (step.mill == MillMode.Recorte) == (res.offcut != null), $"{name}: a fresa tira material (era {shape.volume:0.000}, ficou {res.main.volume:0.000}" + (res.offcut != null ? $", sobra {res.offcut.volume:0.000})" : ")"));
                    piece.SetShape(res.main);
                    piece.t.localRotation = Quaternion.identity;
                    piece.t.localPosition = ToolVisual.Center(res.main);
                    tool.Pose(shape, 1, arm);
                    yield return Wait(0.35f);
                    Shot(name + "_feita");
                    yield return Wait(0.2f);
                }
            }
            foreach (Transform t in place) Kit.DestroyTree(t.gameObject);
            // Uma máquina a trabalhar: dentes à volta e depois um recorte, com o disco pela frente e a sobra pela saída 2.
            {
                var got = new Bin();
                var core = new MachineCore(new MachineBlueprint { steps = {
                    new ToolStep { type = ToolType.Fresa, tilt = 90, yaw = 180, turn = 90, diameter = 0.05f, depth = 0.08f, size = Vector3.one, repeat = 6 },
                    new ToolStep { type = ToolType.Fresa, mill = MillMode.Recorte, path = MillPath.Circulo, diameter = 0.05f, size = Vector3.one * 0.5f, offcut = Offcut.Saida2 } } }, place, got);
                core.Receive(new PartItem(PartShape.Raw(RawForm.Cilindro), place));
                float high = 0, time = 0;
                var plate = place.GetComponentsInChildren<Transform>(true);
                var disc = Array.Find(plate, x => x.name == "Prato da mesa rotativa");
                bool shown = true;
                while (time < 20 && core.Processed == 0)
                {
                    core.Tick(0.05f);
                    time += 0.05f;
                    high = Mathf.Max(high, disc.localPosition.y);
                    shown &= disc.gameObject.activeInHierarchy;
                    if (Mathf.Abs(time - 2.5f) < 0.03f) { g.rig.LookAt(place.position + new Vector3(0, 0.6f, 0), 2.4f, 125, 12); yield return Wait(0.3f); Shot("fresa_mesa"); yield return Wait(0.2f); }
                    yield return null;
                }
                for (int i = 0; i < 60; i++) core.Tick(0.05f);
                Check(got.items[0] == 1 && got.items[1] == 1, $"a fresa faz os dentes, recorta e manda a peça e a sobra para as duas saídas ({got.items[0]}, {got.items[1]}) em {time:0.0} s");
                Check(high > 0.045f && disc.localPosition.y < 0.001f && shown, $"a mesa rotativa levanta a peça, volta a baixar e fica sempre à vista ({high:0.000})");
                Check(RobotArm.Longest < 1.05f, "e o braço chega a tudo sem esticar");
                foreach (Transform t in place) Kit.DestroyTree(t.gameObject);
            }
            // Com outra ponta no braço, os braços pequenos do torno continuam lá.
            var two = g.PlaceMachine(new MachineBlueprint { name = "Pintar e tornear", steps = { new ToolStep { type = ToolType.Tinta, color = 2 }, new ToolStep { type = ToolType.Torno, axis = 0 } } }, new Vector2Int(9, 7), 1);
            yield return Wait(0.5f);
            int rigs = 0;
            foreach (var t in two.go.GetComponentsInChildren<Transform>()) if (t.name == "Braços do torno" && t.gameObject.activeInHierarchy) rigs++;
            Check(rigs == 1, $"com a pistola no braço, os braços do torno continuam à vista ({rigs})");
            g.rig.LookAt(FactoryGrid.World(two.cells[0]) + Vector3.up * 0.8f, 3.4f, 125, 25);
            yield return Wait(0.5f);
            Shot("pintar_e_tornear");
            yield return Wait(0.2f);
            Check(RobotArm.Longest < 1.05f, "o braço chega a todo o lado sem esticar (" + RobotArm.Longest.ToString("0.000") + ")");
            foreach (var (n, near, far) in Part.Made()) log.Add($"{n}: {near} triângulos, {far} ao longe");
        }

        IEnumerator RealBeltLooks()
        {
            var g = Game.I;
            g.build.Kind = default;
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            void Line(params Vector2Int[] c)
            {
                var l = new List<Vector2Int> { c[0] };
                for (int i = 1; i < c.Length; i++)
                    while (l[l.Count - 1] != c[i]) { var d = c[i] - l[l.Count - 1]; l.Add(l[l.Count - 1] + (d.x != 0 ? C(Math.Sign(d.x), 0) : C(0, Math.Sign(d.y)))); }
                g.PlaceBelts(l.ToArray(), true);
            }
            IEnumerator See(string name, Vector3 at, float dist, float yaw, float pitch)
            {
                g.rig.LookAt(at, dist, yaw, pitch);
                yield return Wait(0.5f);
                Shot(name);
                yield return Wait(0.2f);
            }
            var machine = g.grid.entities.Find(e => e is Machine);
            yield return See("exemplo", FactoryGrid.World(machine.cells[0]), 14, 30, 35);
            yield return See("maquina", FactoryGrid.World(machine.cells[0]), 5, 20, 30);
            foreach (var e in g.grid.entities.ToArray()) g.RemoveEntity(e);
            // Cada tipo com as mesmas linhas: -tipos 2,3 faz só esses.
            var args = Environment.GetCommandLineArgs();
            int given = Array.IndexOf(args, "-tipos");
            var kinds = given < 0 ? Enumerable.Range(0, Conveyor.Names.Length).ToList() : args[given + 1].Split(',').Select(int.Parse).ToList();
            foreach (int i in kinds)
            {
                foreach (var e in g.grid.entities.ToArray()) g.RemoveEntity(e);
                g.build.Kind = (ConveyorKind)i;
                Line(C(2, 8), C(12, 8));
                Line(C(6, 8), C(6, 4), C(9, 4), C(9, 8));
                Line(C(3, 3), C(4, 3), C(4, 2), C(5, 2));
                g.PlaceBelts(new[] { C(11, 5) }, true);
                Line(C(3, 11), C(7, 11));
                g.build.Kind = i == 0 ? ConveyorKind.Borracha : default;
                Line(C(8, 11), C(12, 11));
                yield return See(i + "imagem", new Vector3(2.4f, 0.35f, 8), 2.6f, 60, 28);
                yield return See(i + "ponta", new Vector3(7.2f, 0.35f, 8), 2.6f, 40, 25);
                yield return See(i + "curva", new Vector3(9, 0.35f, 4.3f), 3, 0, 50);
                yield return See(i + "lado", new Vector3(4, 0.2f, 8), 2.4f, 10, 12);
                yield return See(i + "divisor", new Vector3(6, 0.4f, 8), 3.5f, 30, 40);
                yield return See(i + "cantos", new Vector3(4, 0.4f, 2.5f), 4, 20, 45);
                yield return See(i + "batente", new Vector3(12, 0.4f, 8), 2.8f, -120, 25);
                yield return See(i + "tudo", new Vector3(7, 0, 6), 15, 25, 40);
            }
            if (Array.IndexOf(args, "-medir") < 0) yield break;
            foreach (var e in g.grid.entities.ToArray()) g.RemoveEntity(e);
            g.ResizeWarehouse(40, 40);
            // Sem tapetes e com cada tipo, à vez: outras coisas a correr contam para todos.
            var sums = new Dictionary<string, float>();
            for (int round = 0; round < 2; round++)
                foreach (int i in kinds.Prepend(-1))
                {
                    foreach (var e in g.grid.entities.ToArray()) g.RemoveEntity(e);
                    g.build.Kind = (ConveyorKind)Math.Max(0, i);
                    if (i >= 0)
                    {
                        for (int z = 2; z < 38; z += 2) Line(C(2, z), C(37, z));
                        for (int x = 10; x < 36; x += 8) Line(C(x, 2), C(x, 8));
                    }
                    foreach (float dist in new[] { 8f, 20, 45 })
                    {
                        g.rig.LookAt(new Vector3(20, 0, 20), dist, 30, 40);
                        Application.targetFrameRate = -1;
                        yield return Wait(0.4f);
                        int frames = Time.frameCount;
                        float from = Time.realtimeSinceStartup;
                        yield return new WaitForSecondsRealtime(1.2f);
                        string name = $"{(i < 0 ? "sem tapetes" : Conveyor.Names[i])}, câmara a {dist}";
                        sums[name] = (sums.TryGetValue(name, out float sum) ? sum : 0) + (Time.realtimeSinceStartup - from) * 1000 / (Time.frameCount - frames) / 2;
                        if (round == 1) Shot("muitos_" + i + "_" + dist);
                    }
                }
            g.build.Kind = default;
            foreach (var p in sums) log.Add($"{p.Key}: {p.Value:0.0} ms por imagem");
        }

        /// <summary>Repetir a última encomenda, comprar a reposição automática e escolher o mínimo, com o rato.</summary>
        /// <summary>Imagens de cada tipo com 2 e 3 células, com curvas e peças a andar.</summary>
        IEnumerator WidePictures()
        {
            var g = Game.I;
            yield return Wait(8);
            Dev.GameCheck.SetMoney(400000);
            var ui = FindAnyObjectByType<UIDocument>().rootVisualElement;
            foreach (ConveyorKind kind in System.Enum.GetValues(typeof(ConveyorKind)))
                for (int wide = 2; wide <= 3; wide++)
                {
                    foreach (var e in g.grid.entities.ToList()) if (e is Belt || e is Machine) g.RemoveEntity(e);
                    (g.build.Kind, g.build.BeltWide, g.build.BeltSide) = (kind, 1, -1);
                    var path = new List<Vector2Int>();
                    for (int x = 4; x <= 9; x++) path.Add(C(x, 7));
                    for (int y = 6; y >= 2; y--) path.Add(C(9, y));
                    for (int x = 10; x <= 14; x++) path.Add(C(x, 2));
                    g.PlaceBelts(path, true);
                    g.WidenBelts(g.grid.entities.OfType<Belt>().Where(b => b.cell.x > 4).ToList(), wide, -1);
                    g.simSpeed = 4;
                    yield return Wait(6);
                    g.simSpeed = 1;
                    ui.style.display = DisplayStyle.None;
                    g.rig.LookAt(FactoryGrid.World(C(9, 5)), 11, 30, 48);
                    yield return Wait(1);
                    Shot($"{(int)kind}_{wide}");
                    yield return Wait(0.2f);
                    ui.style.display = DisplayStyle.Flex;
                }
            (g.build.Kind, g.build.BeltWide, g.build.BeltSide) = (default, 1, 1);
        }

        /// <summary>Os detalhes de um tapete e de um grupo, o cursor, a resistência, a largura e a manutenção, com o rato.</summary>
        IEnumerator BeltPanelClicks()
        {
            var g = Game.I;
            Dev.GameCheck.SetMoney(100000);
            g.rig.LookAt(FactoryGrid.World(C(9, 7)), 24);
            yield return Wait(8);
            g.simSpeed = 0;
            string Stat(string id) => Root.Q("belt-stat-" + id)?.Query<Label>().Last()?.text;
            Belt On(int x, int y) => g.grid[C(x, y)] as Belt;

            // Um clique escolhe a linha toda.
            yield return Click(ScreenOf(C(6, 7)));
            yield return Wait(0.4f);
            var line = g.build.Selected.OfType<Belt>().ToList();
            Check(line.Count > 3 && Seen(Root.Q("belt-kinds")) && !Seen(Root.Q("strip")) && Seen(Root.Q("card-one")), "um clique escolhe a linha e abre o painel dela");
            Shot("escolhido");
            yield return Wait(0.2f);
            yield return ClickUi("card-one");
            yield return Wait(0.3f);
            Check(g.build.Selected.Count == 1, "Só este limita a um tapete");
            yield return ClickUi("card-one");
            yield return Wait(0.3f);
            Check(g.build.Selected.Count == line.Count, "e outra vez volta à linha");
            Check(Stat("speed") == "1,6 cél./s" && Stat("wear") == "Novo" && Stat("weight") == "até 40 kg" && Root.Q("belt-wide-1").ClassListContains("on") && Stat("life").EndsWith("dias"), $"os detalhes mostram tudo ({line.Count}, {Stat("speed")}, {Stat("wear")}, {Stat("life")})");
            Shot("definicoes");
            yield return Wait(0.2f);

            // O cursor.
            var pace = Root.Q<Slider>("belt-pace");
            yield return Click(ScreenOf(pace));
            yield return Wait(0.3f);
            Check(On(6, 7).Pace > 55 && On(6, 7).Pace < 75 && line.TrueForAll(b => b.Pace == On(6, 7).Pace), $"clicar a meio do cursor muda a velocidade ({On(6, 7).Pace}%)");
            pace.value = 100;
            yield return Wait(0.3f);
            Check(Stat("speed") == "2,0 cél./s" && Root.Q<Label>(className: "pace-say").text.Contains("4 vezes mais"), "no vermelho diz quanto se gasta a mais: " + Root.Q<Label>(className: "pace-say").text);
            Shot("cursor");
            yield return Wait(0.2f);
            pace.value = 80;

            // Resistência e largura.
            int money = g.Money;
            yield return ClickUi("belt-tough-1");
            yield return Wait(0.3f);
            Check(line.TrueForAll(b => b.resist == 1) && g.Money == money - 3 * line.Count && Stat("weight") == "até 50 kg" && !Root.Q("belt-tough-0").enabledSelf, "a resistência paga-se e sobe o peso sem gasto a mais: " + Stat("weight"));
            yield return ClickUi("belt-wide-2");
            yield return Wait(0.3f);
            Check(On(6, 7).Wide == 2 && Root.Q("belt-wide-2").ClassListContains("on") && g.build.Selected.Count > line.Count, $"a largura também ({g.build.Selected.Count} células)");
            Shot("largo");
            yield return Wait(0.2f);
            yield return ClickUi("belt-side-left");
            yield return Wait(0.3f);
            Check(On(6, 8)?.Wide == 2 && On(6, 6) == null, "e passa para o outro lado");
            g.simSpeed = 2;
            yield return Wait(6);
            g.simSpeed = 0;
            g.rig.LookAt(FactoryGrid.World(C(6, 7)), 9, 25, 40);
            yield return Wait(1);
            Shot("largo_perto");
            yield return Wait(0.2f);
            g.rig.LookAt(FactoryGrid.World(C(9, 7)), 24);
            yield return Wait(1);

            // Uma avaria repara-se com um clique.
            foreach (var b in g.care.PiecesOf(new[] { On(6, 7) })[0]) (b.wear, b.broken) = (0.95f, 200);
            yield return Wait(0.3f);
            Check(Root.Q("belt-stat-state").Query<Label>().Last().text == "Avariado" && Root.Q<Label>(className: "belt-trouble").text.Contains("avariado"), "diz que está avariado");
            Check(Seen(Root.Q("belt-repair")), "a manutenção passa a Reparar");
            yield return ClickUi("belt-kinds");
            yield return Wait(0.3f);
            Check(Seen(Root.Q("group-kind-0")), "Tipo abre a fila dos tipos");
            Shot("avaria");
            yield return Wait(0.2f);
            yield return ClickUi("card-repair");
            yield return Wait(0.3f);
            Check(On(6, 7).broken == 0 && On(6, 7).wear > 0.9f, "e o botão repara-o");

            // Manutenção de tudo, e a melhoria.
            yield return Drawer(2);
            Shot("lista");
            yield return Wait(0.2f);
            yield return ClickUi("belts-care");
            yield return Wait(0.3f);
            Check(!g.grid.entities.Exists(e => e is Belt { wear: > 0 }) && !Root.Q("belts-care").enabledSelf, "a manutenção de tudo põe os tapetes como novos");
            yield return ClickUi("rail-upgrades");
            yield return Wait(0.3f);
            Shot("melhorias");
            yield return Wait(0.2f);
            money = g.Money;
            yield return ClickUi("upgrade-care");
            yield return Wait(0.3f);
            Check(g.care.Auto && g.Money == money - 4000 && Root.Q("upgrade-care") == null, "a manutenção automática compra-se nas melhorias");
            yield return ClickUi("window-close");

            // Desenhar já com 3 células, e o aviso de que não serve.
            yield return ClickUi("mode-belt");
            yield return Wait(0.3f);
            yield return ClickUi("belt-new-wide-2");
            yield return Wait(0.2f);
            yield return ClickUi("belt-3");
            yield return Wait(0.2f);
            Shot("construir");
            yield return Wait(0.2f);
            yield return ClickUi("belt-put");
            yield return Wait(0.2f);
            yield return DragCells(C(12, 10), C(17, 10));
            yield return Wait(0.3f);
            Check(On(14, 12)?.Wide == 3 && On(14, 12)?.kind == ConveyorKind.Roldanas && On(14, 11) != null, "desenhar com 3 células faz logo o tapete largo");
            g.build.SetMode(BuildMode.Select);
            g.rig.LookAt(FactoryGrid.World(C(14, 11)), 11, 25, 45);
            yield return Wait(1);
            Shot("largo_novo");
            (g.build.Kind, g.build.BeltWide) = (default, 1);
            yield return Wait(0.3f);
        }

        /// <summary>As estantes sem fim: como se veem, o que dizem, e escolher uma delas na entrada.</summary>
        IEnumerator EndlessClicks()
        {
            var g = Game.I;
            g.GiveShelves();
            var all = g.warehouse.shelves.FindAll(s => s.endless);
            g.StoreOpen = true;
            g.rig.LookAt(FactoryGrid.World(C(-6, 6)), 34);
            yield return Wait(1.2f);
            Shot("estantes");
            yield return Wait(0.2f);
            g.hud.ShowCard(all[1]);
            yield return Wait(0.4f);
            Check(all.Count == 5 && !Seen(Root.Q("card-order")) && Seen(Root.Q("card-move")), "a estante sem fim só se muda de sítio ou se apaga");
            Shot("estante");
            yield return Wait(0.2f);
            g.hud.ShowCard(g.dock);
            yield return Wait(0.5f);
            Shot("entrada");
            yield return Wait(0.2f);
            var iron = Root.Query<VisualElement>().ToList().Find(b => b.name != null && b.name.StartsWith("entry-kind-") && b.tooltip == "Cubos de ferro");
            Check(iron != null, "a entrada mostra o ferro");
            if (iron == null) yield break;
            yield return ClickUi(iron.name);
            g.simSpeed = 4;
            yield return Until(() => g.dock.Stock().ContainsKey(new RawKind(RawForm.Cubo, Substance.Ferro)), 40);
            Check(g.dock.Stock().ContainsKey(new RawKind(RawForm.Cubo, Substance.Ferro)), "e a empilhadora vai buscá-lo sem se encomendar nada");
            g.simSpeed = 1;
        }

        /// <summary>O mesmo numa fábrica guardada, a andar: -autotest pasta com fabrica.json -parte areacheia.</summary>
        IEnumerator FullShare()
        {
            var g = Game.I;
            g.SetSpeed(1);
            g.ShowLevel(0);
            int turn = 0;
            foreach (var m in g.grid.entities.Where(e => (e is Machine or BufferRack or Feeder) && e.go && FactoryGrid.Level(e.cells[0]) == 0).Take(5).ToList())
            {
                g.build.Drop();
                g.rig.LookAt(FactoryGrid.World(m.cells[0]), 22);
                yield return Wait(1);
                yield return DragCells(m.cells[0] - C(4, 3), m.cells[0] + C(4, 3));
                yield return Wait(0.4f);
                if (g.build.Selected.Count < 2) continue;
                Debug.Log($"[Área] {m.GetType().Name} em {m.cells[0]}");
                yield return ShareClicks(g.build.Selected.Count, "_" + turn++);
            }
        }

        /// <summary>Os quatro botões do painel, com uma área já escolhida.</summary>
        IEnumerator ShareClicks(int most, string at = "")
        {
            var g = Game.I;
            var b = g.build;
            int there = g.grid.entities.Count, machines = b.InArea(AreaPick.Máquinas), belts = b.InArea(AreaPick.Tapetes);
            bool Text(string s) => Root.Q("bulk").Query<Label>().ToList().Any(l => Seen(l) && l.text == s);
            Check(new[] { "pick-all", "pick-machines", "pick-belts", "pick-pieces" }.All(n => Seen(Root.Q(n))) && b.Choice == AreaPick.Tudo && machines + belts == most && Text("Peças nesta área"), $"com uma área escolhida há os quatro botões, e está tudo escolhido ({machines} máquinas, {belts} tapetes)");
            Shot("tudo" + at);
            yield return Wait(0.3f);
            if (machines > 0)
            {
                yield return ClickUi("pick-machines");
                yield return Wait(0.3f);
                Check(b.Selected.Count == machines && !b.Selected.Exists(e => e is Belt) && !Seen(Root.Q("bulk-kind-belt")) && !Text("Peças nesta área") && g.hud.Traced > 0, $"Máquinas deixa só máquinas, no chão e no painel ({b.Selected.Count})");
                Shot("so_maquinas" + at);
                yield return Wait(0.3f);
            }
            if (belts > 0)
            {
                yield return ClickUi("pick-belts");
                yield return Wait(0.3f);
                Check(b.Selected.Count == belts && !b.Selected.Exists(e => e is Machine) && !Seen(Root.Q("bulk-kind-arm")) && !Text("Peças nesta área"), $"Tapetes deixa só tapetes ({b.Selected.Count})");
                Shot("so_tapetes" + at);
                yield return Wait(0.3f);
            }
            yield return ClickUi("pick-pieces");
            yield return Wait(0.3f);
            int loose = b.Loose.Count;
            Check(b.ByPieces && b.Selected.Count == 0 && !Seen(Root.Q("bulk-kind-arm")) && !Seen(Root.Q("bulk-kind-belt")) && !Seen(Root.Q("select-copy")), $"Objetos mostra só as peças ({loose}, e {b.Stock.Count} cargas)");
            int rows = Root.Query(className: "bulk-piece").ToList().Sum(r => int.Parse(r.Query<Label>().Last().text, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.GetCultureInfo("pt-PT")));
            Check(loose == 0 && b.Stock.Count == 0 ? Text("Agora não há nenhuma.") : rows > 0 && g.hud.Traced > 0, $"cada tipo tem a conta, e as peças têm contorno ({rows} na lista, {g.hud.Traced} contornos)");
            Shot("so_objetos" + at);
            yield return Wait(0.3f);
            int held = b.Loose.Count(g.belts.Holds);
            if (held > 0)
            {
                yield return ClickUi("select-delete");
                yield return Wait(0.2f);
                Check(b.Armed && b.Loose.Count(i => i.t) > 0, "apagar peças pergunta antes");
                Shot("apagar_pecas" + at);
                yield return Wait(0.2f);
                var mine = b.Loose.Where(g.belts.Holds).ToList();
                yield return ClickUi("select-delete");
                yield return Wait(0.3f);
                Check(!mine.Exists(g.belts.Holds) && g.grid.entities.Count == there, $"à segunda apaga as peças ({mine.Count}), e nem uma máquina nem um tapete");
            }
            yield return ClickUi("pick-all");
            yield return Wait(0.3f);
            Check(b.Selected.Count == most && b.Choice == AreaPick.Tudo, $"Tudo volta a escolher a área toda ({b.Selected.Count} de {most})");
        }

        /// <summary>O painel de várias coisas: um grupo com uma máquina, só uma coisa dele, e a cópia que se paga ao pousar.</summary>
        IEnumerator BulkClicks()
        {
            var g = Game.I;
            g.rig.LookAt(FactoryGrid.World(C(9, 6)), 26);
            Dev.GameCheck.SetMoney(100000);
            g.simSpeed = 4;
            yield return Until(() => g.grid.entities.OfType<Belt>().Count(b => b.inside != null) > 3 && g.grid.entities.OfType<Belt>().Any(b => b.inside != null && b.cell.x is > 9 and < 13), 20);
            g.simSpeed = 0;
            yield return DragCells(C(13, 4), C(8, 9));
            yield return Wait(0.4f);
            var chosen = g.build.Selected.ToList();
            int things = g.grid.entities.Count, inside = chosen.SelectMany(e => e.Pieces).Distinct().Count();
            int Told() => Root.Query(className: "bulk-piece").ToList().Sum(r => int.Parse(r.Query<Label>().Last().text));
            Check(chosen.OfType<Machine>().Count() == 1 && inside > 0 && Told() == inside, $"as peças que lá estão aparecem contadas ({Told()} de {inside})");
            Shot("painel");
            yield return Wait(0.2f);

            yield return ClickUi("select-group");
            yield return Wait(0.3f);
            var group = g.build.SelectedGroup;
            Check(group != null && g.groups.Things(group).Count == chosen.Count && Root.Q<Label>("bulk-title").text == group.name && Seen(Root.Q("select-ungroup")), "uma máquina e tapetes ficam num grupo");
            yield return ClickUi("bulk-rename");
            yield return Wait(0.3f);
            var field = Root.Q<TextField>("bulk-name-field");
            Check(field != null && g.hud.Typing, "o lápis abre o nome");
            field.value = "Linha de corte";
            yield return Click(ScreenOf(Root.Q("bulk-kind-arm")));
            yield return Wait(0.3f);
            Check(group.name == "Linha de corte", "o nome muda ao largar o campo");
            g.build.Drop();
            var arm = chosen.OfType<Machine>().First();
            yield return Click(ScreenOf(arm.cells[0]));
            yield return Wait(0.3f);
            Check(g.build.SelectedGroup == group && Root.Q<Label>("bulk-title")?.text == "Linha de corte", "clicar na máquina escolhe o grupo todo");
            Shot("painel_grupo");
            yield return Wait(0.2f);
            yield return Click(ScreenOf(arm.cells[0]));
            yield return Wait(0.3f);
            Check(g.build.Selected.Count == 0 && g.hud.Shown == arm && !Seen(Root.Q("bulk")), "outro clique escolhe só a máquina");
            g.hud.ShowCard(null);
            g.build.SelectGroup(group);
            yield return Wait(0.2f);

            // A cópia.
            int had = g.Money;
            yield return ClickUi("select-copy");
            yield return Wait(0.2f);
            int cost = g.build.Price;
            Check(g.build.Mode == BuildMode.Put && cost > 0 && g.Money == had && g.grid.entities.Count == things && Seen(Root.Q("copy-keys")), $"a cópia fica na mão, por pagar ({cost} €)");
            yield return MoveTo(ScreenOf(C(11, 7)));
            yield return Wait(0.3f);
            Shot("copia_nao_cabe");
            yield return Wait(0.2f);
            yield return Click(ScreenOf(C(11, 7)));
            yield return Wait(0.2f);
            Check(g.Money == had && g.grid.entities.Count == things && g.build.Mode == BuildMode.Put, "onde não cabe não se põe nem se paga");
            yield return MoveTo(ScreenOf(C(11, 12)));
            yield return Wait(0.3f);
            Shot("copia");
            yield return Wait(0.2f);
            yield return Click(ScreenOf(C(11, 12)));
            yield return Wait(0.4f);
            Check(g.Money == had - cost && g.grid.entities.Count == things + chosen.Count, $"pousar põe tudo e paga o preço ({had - g.Money} €)");
            var twin = g.groups.all.Find(o => o != group);
            Check(twin != null && twin.name == "Linha de corte 2" && g.groups.Things(twin).Count == chosen.Count && !g.groups.Things(twin).SelectMany(e => e.Pieces).Any(), "a cópia é outro grupo, sem peças");
            Check(g.groups.Things(group).Count == chosen.Count && !g.groups.Things(twin).Select(e => e.id).Intersect(chosen.Select(e => e.id)).Any(), "e o primeiro fica como estava");
            g.build.SetMode(BuildMode.Select);
            g.build.SelectGroup(group);
            yield return Wait(0.3f);
            yield return ClickUi("select-ungroup");
            yield return Wait(0.3f);
            Check(!g.groups.all.Contains(group) && g.build.Selected.Count == chosen.Count && Seen(Root.Q("select-group")), "separar desfaz o grupo e deixa tudo escolhido");
            g.build.Drop();
            if (twin != null) g.RemoveThings(g.groups.Things(twin));
            yield return Wait(0.2f);
        }

        /// <summary>Arrastar para selecionar, dar nome a um grupo de tapetes e mudar as definições dele.</summary>
        IEnumerator GroupClicks()
        {
            var g = Game.I;
            g.simSpeed = 0;
            g.rig.LookAt(FactoryGrid.World(C(9, 4)), 26);
            yield return Wait(1);
            List<Belt> Belts() => g.grid.entities.OfType<Belt>().ToList();
            bool Bar() => Seen(Root.Q("bulk"));
            int all = Belts().Count;

            // Um clique escolhe a linha.
            yield return Click(ScreenOf(C(6, 7)));
            yield return Wait(0.3f);
            int before = g.build.Selected.Count;
            Check(before == Belts().Count(b => b.cell.x < 9) && before > 2 && g.hud.Shown == null && Seen(Root.Q("belt-pace")), $"um clique num tapete escolhe os que estão ligados a ele ({before})");
            Shot("linha");
            yield return Wait(0.2f);

            // Arrastar por cima de tudo, a começar fora das coisas.
            yield return Click(ScreenOf(C(9, 3)));
            yield return Wait(0.2f);
            yield return DragCells(C(13, 4), C(5, 9));
            yield return Wait(0.3f);
            int most = g.build.Selected.Count;
            Check(g.build.Selected.OfType<Machine>().Count() == 1 && g.build.Selected.OfType<Belt>().Count() == Belts().Count(b => b.cell.x >= 5 && b.cell.x <= 13), $"arrastar escolhe a máquina e os tapetes do retângulo ({most})");
            string Kind(string icon) => Root.Q("bulk-kind-" + icon)?.Query<Label>().First()?.text;
            Check(Seen(Root.Q("bulk")) && Kind("arm") == "1" && Kind("belt") == g.build.Selected.OfType<Belt>().Count().ToString() && Root.Q<Label>("bulk-title").text == "Selecionado", "o painel diz quantas coisas há de cada tipo");
            Check(!Seen(Root.Q("card-delete")) && Seen(Root.Q("select-copy")) && Seen(Root.Q("select-move")) && Seen(Root.Q("select-group")) && Seen(Root.Q("select-delete")), "os botões estão no painel, e não à volta");
            Shot("selecao");
            yield return Wait(0.2f);
            // Máquinas, objetos ou tudo.
            yield return ShareClicks(most);
            yield return Click(ScreenOf(C(9, 11)));
            yield return Wait(0.2f);
            Check(g.build.Selected.Count == 0 && !Bar(), "clicar no chão vazio larga tudo");

            yield return BulkClicks();
            g.rig.LookAt(FactoryGrid.World(C(9, 4)), 26);
            yield return Wait(0.5f);

            // Agrupar.
            yield return DragCells(C(4, 6), C(7, 8));
            yield return Wait(0.3f);
            var chosen = g.build.Selected.OfType<Belt>().ToList();
            Check(chosen.Count == 4 && g.build.Selected.Count == 4, $"arrastar só por cima dos tapetes ({g.build.Selected.Count})");
            Shot("so_tapetes");
            yield return Wait(0.2f);
            yield return ClickUi("bulk-details");
            yield return Wait(0.2f);
            Shot("detalhes");
            yield return Wait(0.2f);
            Check(Seen(Root.Q("belt-pace")) && Seen(Root.Q("belt-tough-1")), "os detalhes mostram o ritmo e a resistência do conjunto");
            yield return ClickUi("select-group");
            yield return Wait(0.3f);
            yield return ClickUi("bulk-rename");
            yield return Wait(0.3f);
            Check(g.hud.Typing, "o nome escreve-se no campo");
            Root.Q<TextField>("bulk-name-field").value = "Linha azul";
            yield return Wait(0.2f);
            Root.Q<TextField>("bulk-name-field").Blur();
            yield return Wait(0.3f);
            Check(g.groups.all.Count == 1 && g.groups.all[0].name == "Linha azul" && chosen.TrueForAll(b => b.group == g.groups.all[0].id) && g.build.SelectedGroup == g.groups.all[0], "ficam num grupo com o nome escrito");
            Shot("grupo");
            yield return Wait(0.2f);

            // Mudar tudo a partir de um só.
            yield return Click(ScreenOf(C(9, 11)));
            yield return Click(ScreenOf(C(5, 7)));
            yield return Wait(0.3f);
            Check(g.build.Selected.Count == 4 && g.hud.Shown == null, "clicar num tapete do grupo escolhe o grupo todo");
            yield return ClickUi("group-kind-" + (int)ConveyorKind.Modular);
            yield return Wait(0.3f);
            Check(chosen.TrueForAll(b => b.kind == ConveyorKind.Modular) && Belts().Count(b => b.kind == ConveyorKind.Modular) == 4 && Root.Q("group-kind-" + (int)ConveyorKind.Modular).ClassListContains("on"), "mudar o tipo muda os quatro e mais nenhum");
            yield return ClickUi("group-level-2");
            yield return Wait(0.3f);
            Check(chosen.TrueForAll(b => b.level == 2 && b.Speed == 3.2f) && Belts().FindAll(b => b.level == 2).Count == 4 && Root.Q("group-level-2").tooltip == "Nível 3: 3,2 células/s", "o nível 3 põe os quatro a 3,2 células por segundo");
            yield return ClickUi("select-power");
            yield return Wait(0.3f);
            Check(chosen.TrueForAll(b => b.off) && Belts().Count(b => b.off) == 4, "desliga o grupo");
            Shot("grupo_mudado");
            yield return Wait(0.2f);
            yield return ClickUi("select-power");
            yield return Wait(0.2f);
            Check(!Belts().Exists(b => b.off), "e volta a ligá-lo");

            // Pela página Fábrica.
            yield return Drawer(2);
            Shot("lista");
            yield return Wait(0.2f);
            yield return Click(ScreenOf(C(9, 3)));
            yield return ClickUi("belt-line-0");
            yield return Wait(1);
            Check(g.build.SelectedGroup != null && Root.Q<TextField>("belt-line-name")?.value == "Linha azul", "a lista dos tapetes também escolhe o grupo");
            yield return ClickUi("bar-factory");

            // Pôr um tapete novo já no nível 2.
            yield return ClickUi("mode-belt");
            yield return Wait(0.3f);
            yield return ClickUi("belt-level-1");
            yield return Wait(0.2f);
            Shot("construir");
            yield return Wait(0.2f);
            yield return ClickUi("belt-put");
            yield return Wait(0.2f);
            var fresh = C(6, 9);
            yield return Click(ScreenOf(fresh));
            yield return Wait(0.2f);
            Check(g.grid[fresh] is Belt { level: 1 } one && one.Speed == 2.4f, "o nível escolhido ao construir fica no tapete");
            g.build.BeltLevel = 0;
            g.build.SetMode(BuildMode.Select);
            if (g.grid[fresh] is Belt extra) g.RemoveEntity(extra);
            g.build.SeeGroup(g.groups.all[0]);
            yield return Wait(0.5f);

            // Mudar de sítio e apagar.
            yield return ClickUi("select-move");
            yield return Wait(0.3f);
            Check(g.build.Mode == BuildMode.Put && Belts().Count == all - 4, "mudar de sítio põe o grupo na mão");
            yield return Click(ScreenOf(C(6, 9)));
            yield return Wait(0.3f);
            Check(Belts().Count == all && g.groups.all.Count == 1 && g.groups.Members(g.groups.all[0]).Count == 4 && g.groups.Members(g.groups.all[0]).TrueForAll(b => b.cell.y == 9), "e pousa-o noutro lado, ainda agrupado");
            g.build.SetMode(BuildMode.Select);
            yield return Wait(0.2f);
            yield return Click(ScreenOf(g.groups.Members(g.groups.all[0])[0].cell));
            yield return Wait(0.2f);
            yield return ClickUi("select-delete");
            yield return Wait(0.2f);
            Check(Belts().Count == all, "apagar pede para carregar outra vez");
            yield return ClickUi("select-delete");
            yield return Wait(0.3f);
            Check(Belts().Count == all - 4 && g.groups.all.Count == 0 && !Bar(), "à segunda apaga o grupo, que deixa de existir");
        }

        IEnumerator RestockClicks()
        {
            var g = Game.I;
            g.simSpeed = 0;
            var iron = new RawKind(RawForm.Cubo, Substance.Ferro);
            g.warehouse.FindSpot(out var at, out int rot);
            var rack = g.PlaceShelf(iron, at, rot);
            yield return Pass(() => g.warehouse.yard.Spare == 8);
            Dev.GameCheck.SetMoney(1500);
            VisualElement Again() => Root.Q("raw-again");
            yield return ClickUi("rail-material");
            yield return Wait(0.3f);
            Check(Again() == null, "antes da primeira encomenda não há nada para repetir");
            yield return ClickUi("raw-Ferro");
            yield return ClickUi("raw-Cubo");
            yield return ClickUi("raw-order");
            yield return Wait(0.5f);
            int bill = Balance.RawTotal(iron, 12);
            yield return ClickUi("raw-Areia");
            yield return Wait(0.3f);
            Check(g.Money == 1500 - bill && Again() != null && Again().enabledSelf && Again().Query<Label>().ToList().Exists(l => l.text.Contains(Ui.Euro(bill))), "depois aparece o botão de repetir, com o preço");
            yield return ClickUi("raw-Areia");
            yield return ClickUi("amount-more");
            yield return Wait(0.3f);
            Shot("repetir");
            yield return Wait(0.2f);
            yield return ClickUi("raw-again");
            yield return Wait(0.5f);
            Check(g.Money == 1500 - 2 * bill && g.warehouse.Outside(iron) == 24 && g.hud.Picked == iron, "repetir encomenda o mesmo outra vez, seja qual for o material que se está a ver");
            yield return ClickUi("raw-order");
            yield return ClickUi("raw-order");
            yield return Wait(0.5f);
            Check(g.warehouse.Outside(iron) == 48 && Again() == null && !Root.Q("raw-order").enabledSelf && Root.Q<Label>("raw-again-no") == null, "sem lugar no pátio não repete");
            yield return ClickUi("raw-Areia");
            yield return Wait(0.3f);
            Check(Root.Q<Label>("raw-again-no") != null && Root.Q<Label>("raw-again-no").text.StartsWith("Pátio cheio"), "e diz porquê");
            Shot("repetir_cheio");
            yield return Wait(0.2f);

            yield return ClickUi("rail-upgrades");
            yield return Wait(0.4f);
            Check(!Root.Q("upgrade-restock").enabledSelf && !g.Restock, "com menos de 2 000 € a melhoria não se compra");
            Shot("melhorias_sem_dinheiro");
            Dev.GameCheck.SetMoney(60000);
            yield return Wait(0.4f);
            Shot("melhorias");
            yield return Wait(0.2f);
            yield return ClickUi("upgrade-restock");
            yield return Wait(0.4f);
            Check(g.Restock && g.Money == 58000, "compra-se por 2 000 €");
            Shot("melhorias_comprada");
            yield return Wait(0.2f);
            yield return ClickUi("upgrade-shelves");
            yield return Wait(0.4f);
            Check(g.hud.DrawerOpen && g.hud.DrawerTab == 3 && g.hud.Opened == Hud.Window.None, "Escolher mínimos abre o Armazém na Fábrica");
            Shot("minimo_janela");
            yield return Wait(0.2f);
            yield return ClickUi("bar-factory");
            g.hud.ShowCard(rack);
            yield return Wait(0.4f);
            yield return ClickUi("least-12");
            yield return Wait(0.4f);
            Check(rack.least == 12 && Root.Q("least-12").ClassListContains("on"), "o mínimo escolhe-se ao pé da estante");
            Shot("minimo_cartao");
            yield return Wait(0.3f);
        }

        /// <summary>Anda com a fábrica depressa até isto acontecer, e pára-a.</summary>
        static IEnumerator Pass(Func<bool> done)
        {
            var g = Game.I;
            for (int i = 0; i < 600 && !done(); i++)
            {
                g.simSpeed = 1;
                for (int j = 0; j < 50; j++) g.Simulate(0.01f);
                g.simSpeed = 0;
                yield return null;
            }
        }

        /// <summary>Anda até ao fim do dia de uma vez. Devolve sempre falso, para se continuar à espera.</summary>
        static bool Faster(Game g)
        {
            g.simSpeed = 4;
            for (int i = 0; i < 400 && g.accounts.Past.Count == 0; i++) g.Simulate(0.05f);
            g.simSpeed = 0;
            return false;
        }

        /// <summary>Aumentar a zona das estantes com o rato e pôr lá uma estante.</summary>
        IEnumerator StoreClicks()
        {
            var g = Game.I;
            g.simSpeed = 0;
            Dev.GameCheck.SetMoney(60000);
            yield return ClickUi("mode-space");
            yield return ClickUi("space-store");
            yield return ClickUi("space-more");
            Check(g.build.SpaceStore && !g.build.SpaceBack, "escolhe-se aumentar a zona das estantes");
            g.rig.LookAt(new Vector3(-12, 0, 0), 40);
            yield return Wait(0.8f);
            int purse = g.Money, due = Balance.Space(0, FactoryGrid.Count(0), 48);
            yield return MoveTo(ScreenOf(C(-15, 1)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(-20, 8)), 12);
            string live = Root.Q<Label>(className: "space-count").text;
            yield return Press(false);
            yield return Wait(0.2f);
            Check(live.Contains("48 células") && live.Contains(Ui.Euro(due)), $"o preço aparece enquanto se arrasta ({live})");
            Check(g.Money == purse && FactoryGrid.Annex.Count == 0, "não se paga antes de confirmar");
            Shot("armazem_confirmar");
            yield return Wait(0.2f);
            yield return ClickUi("space-pay");
            yield return Wait(0.3f);
            Check(g.Money == purse - due && FactoryGrid.Annex.Count == 48 && g.build.SpaceStore, "pagar aumenta a zona das estantes");
            Shot("armazem_maior");
            yield return Wait(0.2f);
            yield return ClickUi("space-less");
            yield return DragCells(C(-20, 1), C(-20, 8));
            yield return Wait(0.2f);
            yield return ClickUi("space-pay");
            yield return Wait(0.2f);
            Check(FactoryGrid.Annex.Count == 40 && g.Money == purse - due, "Diminuir tira uma fila, sem devolver dinheiro");
            yield return ClickUi("space-factory");
            yield return ClickUi("space-more");
            Check(!g.build.SpaceStore, "e volta-se à fábrica");
            yield return ClickUi("mode-shelf");
            yield return Wait(0.2f);
            int had = g.warehouse.shelves.Count;
            // Roda-se até caber.
            for (int i = 0; i < 4 && g.warehouse.shelves.Count == had; i++)
            {
                foreach (var c in new[] { C(-18, 4), C(-17, 5), C(-18, 3) })
                {
                    yield return Click(ScreenOf(c));
                    yield return Wait(0.1f);
                    if (g.warehouse.shelves.Count > had) break;
                }
                if (g.warehouse.shelves.Count == had) g.build.Turn();
            }
            Check(g.warehouse.shelves.Count == had + 1 && g.warehouse.shelves[had].cells.Exists(FactoryGrid.InAnnex), "uma estante põe-se com o rato na parte nova");
            g.build.SetMode(BuildMode.Select);
            yield return Wait(0.3f);
            Shot("armazem_estante");
            g.rig.FitFactory();
            yield return Wait(1);
            Shot("armazem_fabrica");
            yield return Wait(0.3f);
        }

        /// <summary>Juntar empilhadoras com o rato, ver a lista, conduzir uma com o teclado e tirar outra.</summary>
        IEnumerator FleetClicks()
        {
            var g = Game.I;
            var w = g.warehouse;
            g.simSpeed = 1;
            int cash = g.Money;
            yield return Pace();
            yield return ClickUi("bar-store");
            yield return Wait(1);
            Shot("frota_adicionar");
            yield return Wait(0.2f);
            for (int type = Forklift.Small; type < Forklift.Types; type++)
            {
                yield return ClickUi("forklift-add-" + type);
                yield return Wait(0.1f);
            }
            Check(w.trucks.Count == 8 && g.Money >= cash, $"junta-se uma de cada tipo, de graça ({w.trucks.Count} empilhadoras)");
            yield return ClickUi("bar-store");
            yield return Wait(1);
            Shot("frota_fabrica");
            yield return Wait(0.2f);
            yield return Drawer(3);
            Shot("frota_lista");
            yield return Wait(0.2f);
            for (int who = 2; who < 8; who++)
            {
                var f = w.trucks[who];
                yield return Drawer(3);
                yield return ClickUi("placed-truck-" + who);
                yield return Wait(0.4f);
                Check(g.hud.ShownTruck == f, "o mosaico escolhe a " + w.NameOf(f));
                if (who == 2) Shot("frota_escolhida");
                yield return Wait(0.2f);
                yield return ClickUi("card-drive");
                yield return Wait(0.6f);
                Check(g.Driving && f.Manual, "Conduzir senta-nos na " + w.NameOf(f));
                Shot("frota_conduzir_" + who);
                yield return Wait(0.2f);
                if (who == 2)
                {
                    var from = f.Position;
                    keys = InputSystem.AddDevice<Keyboard>("Teclado de teste");
                    keys.MakeCurrent();
                    foreach (var go in new[] { Key.W, Key.S })
                    {
                        InputSystem.QueueStateEvent(keys, new KeyboardState(go));
                        yield return Wait(1.2f);
                        InputSystem.QueueStateEvent(keys, new KeyboardState());
                        yield return Wait(0.6f);
                        if ((f.Position - from).magnitude > 0.3f) break;
                    }
                    Check((f.Position - from).magnitude > 0.3f, $"anda com o teclado ({(f.Position - from).magnitude:0.0} m)");
                    InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Escape));
                    yield return null;
                    yield return null;
                    InputSystem.QueueStateEvent(keys, new KeyboardState());
                    yield return Wait(0.3f);
                    Check(!g.Driving && !f.Manual, "Esc volta à fábrica");
                    InputSystem.RemoveDevice(keys);
                }
                g.LeaveForklift();
                yield return Wait(0.2f);
                Check(!f.Manual, "e ela volta ao trabalho");
            }
            yield return Drawer(3);
            yield return ClickUi("placed-truck-1");
            yield return Wait(0.3f);
            yield return ClickUi("card-delete");
            yield return Wait(0.2f);
            Check(w.trucks.Count == 7 && !w.trucks.Exists(f => f.type == 1), "Vender tira uma");
            yield return ClickUi("bar-factory");
            g.simSpeed = 4;
            int had = g.Delivered + g.Wrong;
            yield return Wait(10);
            Check(g.Delivered + g.Wrong > had, "e a fábrica continua a produzir");
            // Quanto custa no ecrã, com as oito.
            g.AddForklift(1);
            g.simSpeed = 1;
            yield return Wait(1);
            yield return Pace();
        }

        static IEnumerator Pace()
        {
            float t0 = Time.realtimeSinceStartup;
            int f0 = Time.frameCount;
            yield return Wait(5);
            Debug.Log($"[Frota] {(Time.frameCount - f0) / (Time.realtimeSinceStartup - t0):0} imagens por segundo com {Game.I.warehouse.trucks.Count}");
        }

        /// <summary>Comprar outra entrada com o rato, escolher o material dela, mudá-la de sítio e apagá-la.</summary>
        IEnumerator SecondEntry()
        {
            var g = Game.I;
            var w = g.warehouse;
            g.ShowLevel(0);
            g.rig.FitFactory();
            yield return Wait(0.8f);
            yield return ClickUi("mode-dock");
            while (g.build.Rotation != 1) g.build.Turn();
            // Com o tempo parado, para nenhuma empilhadora passar por lá antes do clique.
            int pace = g.simSpeed;
            g.simSpeed = 0;
            var spots = new List<Vector2Int>();
            for (int x = 6; x < 18; x++) for (int z = 2; z < 13; z++) if (w.RefuseDock(C(x, z), 1) == null) spots.Add(C(x, z));
            Check(spots.Count > 0, "há sítio para outra entrada");
            if (spots.Count == 0) yield break;
            var spot = spots[spots.Count / 2];
            yield return MoveTo(ScreenOf(spot));
            yield return Wait(0.3f);
            Shot("mode-dock");
            yield return Wait(0.2f);
            int money = g.Money;
            yield return Click(ScreenOf(spot));
            Check(w.docks.Count == 2 && g.Money == money - Dock.Price, "clicar no chão compra a entrada. " + w.RefuseDock(spot, 1));
            g.simSpeed = pace;
            if (w.docks.Count < 2) { g.build.SetMode(BuildMode.Select); yield break; }
            var d = w.docks[1];
            yield return Wait(0.4f);
            Check(g.build.Mode == BuildMode.Select && g.hud.Shown == d && Seen(Root.Q("entry-kind-0")), "fica logo escolhida, com a faixa aberta");
            Shot("cartao_entrada");
            yield return Wait(0.2f);
            yield return ClickUi("entry-other");
            yield return Wait(0.4f);
            Check(g.hud.Opened == Hud.Window.Entry, "\"Outro...\" abre as definições da entrada");
            yield return ClickUi("entry-type-sobras");
            yield return ClickUi("entry-Ferro");
            yield return Wait(0.2f);
            yield return ClickUi("entry-form-Barra");
            yield return Wait(0.3f);
            Check(d.Wanted == new RawKind(RawForm.Barra, Substance.Ferro), "lá escolhe-se o material e a forma");
            Shot("definicoes_entrada");
            yield return Wait(0.2f);
            yield return ClickUi("entry-order");
            yield return Wait(0.2f);
            yield return ClickUi("raw-Alumínio");
            yield return ClickUi("raw-use-1");
            yield return Wait(0.3f);
            Check(d.Wanted.substance == Substance.Alumínio, "e também na janela do material, entrada a entrada");
            Shot("janela_material_entradas");
            yield return Wait(0.2f);
            yield return ClickUi("window-close");
            yield return Drawer(3);
            yield return ClickUi("placed-dock-1");
            yield return Wait(0.5f);
            Check(g.hud.Shown == d, "o mosaico leva até à entrada");
            Shot("entradas");
            yield return Wait(0.2f);
            yield return ClickUi("bar-factory");
            g.hud.ShowCard(null);
            g.rig.LookAt(FactoryGrid.World(g.dock.cell), 8);
            yield return Wait(1);
            Shot("entrada_perto");
            yield return Wait(0.2f);
            foreach (string at in new[] { "perto", "de longe" })
            {
                yield return Click(At(g.dock.StopWorld));
                yield return Wait(0.2f);
                Check(g.dock.Stopped, $"carregar no botão de stop pára a entrada, {at}");
                if (at == "perto") Shot("entrada_parada");
                yield return Wait(0.2f);
                yield return Click(At(g.dock.StopWorld));
                Check(!g.dock.Stopped, "e outra vez põe-na a andar");
                yield return Click(At(g.dock.ScreenWorld));
                yield return Wait(0.3f);
                Check(g.hud.Shown == g.dock && Seen(Root.Q("entry-other")) && !g.dock.Stopped, $"o ecrã abre a faixa da entrada, {at}");
                g.hud.ShowCard(null);
                g.rig.FitFactory();
                yield return Wait(1);
            }
            g.rig.LookAt(g.dock.ScreenWorld, 3);
            yield return Wait(1);
            Shot("entrada_quadro");
            yield return Wait(0.2f);
            g.rig.FitFactory();
            yield return Wait(0.8f);
            yield return Click(ScreenOf(d.cells[4], BeltPath.Top));
            yield return Wait(0.2f);
            money = g.Money;
            yield return ClickUi("card-delete");
            Check(w.docks.Count == 1 && g.Money >= money + Dock.Price, "apagar a entrada devolve o dinheiro");
        }

        // ---------- Guião ----------

        IEnumerator Start()
        {
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (var d in InputSystem.devices) if (d is Mouse || d is Keyboard) InputSystem.DisableDevice(d);
            mouse = InputSystem.AddDevice<Mouse>("Rato de teste");
            mouse.MakeCurrent();
            yield return Wait(1.5f);
            var g = Game.I;
            Shot("inicio");
            yield return Wait(0.3f);

            if (part is "imagens" or "imagensantes") { yield return PictureParts(); End(); yield break; }
            if (part == "quadro") { yield return BoardParts(); End(); yield break; }
            if (part == "reflexos") { yield return GlossLook(); End(); yield break; }
            if (part == "inicio")
            {
                yield return StartClicks();
                End();
                yield break;
            }
            if (part == "menujogo")
            {
                yield return GameMenuClicks();
                End();
                yield break;
            }
            if (part == "torre")
            {
                yield return TowerClicks();
                End();
                yield break;
            }
            if (part == "arrastar")
            {
                yield return SmoothDrag();
                End();
                yield break;
            }
            if (part == "arrastarpeca") { yield return PairDrags(); End(); yield break; }
            if (part == "cola") { yield return GlueLook(); End(); yield break; }
            if (part == "elementos")
            {
                yield return ElementClicks();
                End();
                yield break;
            }
            // O teto não precisa da linha de exemplo.
            if (part == "teto") { Game.I.hud.ShowHelp(false); yield return RoofLook(); End(); yield break; }
            if (part == "teto2") { Game.I.hud.ShowHelp(false); yield return RoofShapes(); End(); yield break; }
            if (part == "andares") { Game.I.hud.ShowHelp(false); yield return HighFloors(); End(); yield break; }
            if (part == "lupa")
            {
                yield return LargeClicks();
                End();
                yield break;
            }
            if (part == "ordem")
            {
                yield return OrderClicks();
                End();
                yield break;
            }
            if (part == "saidas")
            {
                yield return OutletClicks();
                End();
                yield break;
            }
            if (part == "pulmao")
            {
                yield return RackClicks();
                End();
                yield break;
            }
            if (part == "saliencia")
            {
                yield return BossClicks();
                End();
                yield break;
            }
            if (part == "formasdasmaquinas")
            {
                yield return MadeShapeClicks();
                End();
                yield break;
            }
            if (part == "guardarforma")
            {
                yield return KeepShapeClicks();
                End();
                yield break;
            }
            if (part == "formas")
            {
                yield return ShapeClicks();
                End();
                yield break;
            }
            if (part != null && part.StartsWith("elevador"))
            {
                yield return LiftClicks();
                End();
                yield break;
            }
            // Com o lampião à frente, a linha de exemplo não cumpria pedido nenhum.
            if (part == "lampiao")
            {
                yield return ClickUi("help-example");
                yield return LanternClicks();
                End();
                yield break;
            }
            if (part == "desenhar")
            {
                g.hud.ShowHelp(false);
                yield return SketchClicks();
                End();
                yield break;
            }
            if (part == "medidasguardadas") { g.hud.ShowHelp(false); yield return Measured(); End(); yield break; }
            if (part == "fabricantes") { g.hud.ShowHelp(false); yield return FullMakers(); End(); yield break; }
            if (part == "areacheia") { g.hud.ShowHelp(false); yield return FullShare(); End(); yield break; }
            // 1. Linha de exemplo
            yield return ClickUi("help-example");
            Check(g.grid.entities.Exists(e => e is Machine), "a linha de exemplo coloca uma máquina");
            g.simSpeed = 4;
            yield return Until(() => g.Delivered >= 2, 60);
            Shot("linha_de_exemplo");
            yield return Until(() => g.Delivered >= 6, 60);
            Check(g.Delivered >= 6 && g.Wrong == 0, $"a primeira encomenda fica completa ({g.Delivered} certas, {g.Wrong} erradas)");
            if (part == "oficina")
            {
                yield return WorkshopClicks();
                End();
                yield break;
            }
            if (part == "par")
            {
                yield return PairClicks();
                End();
                yield break;
            }
            if (part == "medidas")
            {
                yield return WorkshopFits();
                End();
                yield break;
            }
            if (part == "armazem")
            {
                yield return StoreClicks();
                End();
                yield break;
            }
            if (part == "pintar")
            {
                yield return BoothDesign();
                yield return BoothClicks();
                End();
                yield break;
            }
            if (part == "furarver")
            {
                yield return DrillLooks();
                End();
                yield break;
            }
            if (part == "fresa")
            {
                yield return DrawingClicks();
                End();
                yield break;
            }
            if (part == "fila")
            {
                yield return QueueClicks();
                End();
                yield break;
            }
            if (part == "ecra")
            {
                yield return LayoutClicks();
                End();
                yield break;
            }
            if (part == "menumaterial")
            {
                yield return MenuByMaterial();
                End();
                yield break;
            }
            if (part == "alturas") { yield return DeckClicks(); End(); yield break; }
            if (part == "chao") { yield return FloorNames(); End(); yield break; }
            if (part == "oficinanova") { yield return DeskClicks(); End(); yield break; }
            if (part == "repor") { yield return ResetClicks(); End(); yield break; }
            if (part == "semfim") { yield return EndlessClicks(); End(); yield break; }
            if (part == "teclas") { yield return KeyClicks(); End(); yield break; }
            if (part == "trajeto") { yield return RouteClicks(); End(); yield break; }
            if (part is "pegas" or "pegas2") { yield return GizmoClicks(part == "pegas2"); End(); yield break; }
            if (part == "maquinas") { yield return MachinesClicks(); End(); yield break; }
            if (part == "guia") { yield return PatternClicks(); End(); yield break; }
            if (part == "losangos") { yield return GemClicks(); End(); yield break; }
            if (part == "piscar") { yield return FlickerClicks(); End(); yield break; }
            if (part == "filatapetes") { yield return BeltFileClicks(); End(); yield break; }
            if (part == "tirarandar") { yield return DropClicks(); End(); yield break; }
            if (part == "aolado") { yield return AsideLook(); End(); yield break; }
            if (part == "fonte") { yield return FeederLook(); End(); yield break; }
            if (part == "puxarpeca") { yield return SortDragClicks(); End(); yield break; }
            if (part == "visor") { yield return GaugeClicks(); End(); yield break; }
            if (part == "automatizacao") { yield return SenseClicks(); End(); yield break; }
            if (part == "fim") { yield return GearClicks(); End(); yield break; }
            if (part == "caixote") { yield return CrateClicks(); End(); yield break; }
            if (part == "secar") { yield return DryClicks(); End(); yield break; }
            if (part == "fixar") { yield return FixClicks(); End(); yield break; }
            if (part == "acessorios") { yield return ExtraClicks(); End(); yield break; }
            if (part == "grampo") { yield return ClampClicks(); End(); yield break; }
            if (part == "plastico") { yield return PlasticClicks(); End(); yield break; }
            if (part == "enrolar") { yield return WindClicks(); End(); yield break; }
            if (part == "valvula") { yield return ValveClicks(); End(); yield break; }
            if (part == "cantos") { yield return CornerLook(); End(); yield break; }
            if (part == "rodas") { yield return SwivelLook(); End(); yield break; }
            if (part == "colar") { yield return ClipClicks(); End(); yield break; }
            if (part == "menus") { yield return PagesLook(); End(); yield break; }
            if (part == "menus5") { yield return PagesParts(); End(); yield break; }
            if (part == "menus4") { yield return PagesFactory(); End(); yield break; }
            if (part == "menus3") { yield return PagesThree(); End(); yield break; }
            if (part == "menus2") { yield return PagesTwo(); End(); yield break; }
            if (part == "deposito") { yield return PaintClicks(); End(); yield break; }
            if (part == "sombras") { yield return ShadeLook(); End(); yield break; }
            if (part == "luz") { yield return HallClicks(); End(); yield break; }
            if (part == "laminas") { yield return TreadClicks(); End(); yield break; }
            if (part == "substituir") { yield return SwapClicks(); End(); yield break; }
            if (part == "separador") { yield return SorterClicks(); End(); yield break; }
            if (part == "oval") { yield return OvalClicks(); End(); yield break; }
            if (part == "placas") { yield return SignClicks(); End(); yield break; }
            if (part == "minielevador") { yield return HopClicks(); End(); yield break; }
            if (part == "zoom") { yield return ZoomClicks(); End(); yield break; }
            if (part == "rodar") { yield return TurnClicks(); End(); yield break; }
            if (part == "dobrar" || part == "garras" || part == "versao" || part == "passar" || part == "forno" || part == "andar" || part == "tinta" || part == "cruzar" || part == "alcance" || part == "controlo" || part == "desgaste")
            {
                yield return part == "desgaste" ? CareClicks() : part == "controlo" ? CheckerClicks() : part == "alcance" ? ReachClicks() : part == "cruzar" ? CrossClicks() : part == "tinta" ? VatClicks() : part == "andar" ? StrollLook() : part == "versao" ? EditionClicks() : part == "passar" ? KilnClicks() : part == "forno" ? OvenLook() : part == "garras" ? ClawTips() : BendTips();
                End();
                yield break;
            }
            if (part == "polir" || part == "gravar")
            {
                yield return part == "polir" ? ShineTips() : EngraveClicks();
                End();
                yield break;
            }
            if (part == "vidrofrio" || part == "vidrocompra")
            {
                yield return part == "vidrofrio" ? ColdLine() : ColdShop();
                End();
                yield break;
            }
            if (part == "vidrofabrica")
            {
                yield return GlassLine();
                End();
                yield break;
            }
            if (part == "vidrojogo")
            {
                yield return GlassClicks();
                End();
                yield break;
            }
            if (part == "lixa")
            {
                yield return SandClicks();
                End();
                yield break;
            }
            if (part == "cm")
            {
                yield return MeasureClicks();
                End();
                yield break;
            }
            if (part == "furar")
            {
                yield return DrillClicks();
                End();
                yield break;
            }
            if (part == "remover")
            {
                yield return RemoveClicks();
                End();
                yield break;
            }
            if (part == "umapeca")
            {
                yield return OnePiece();
                End();
                yield break;
            }
            if (part == "vista")
            {
                yield return ViewClicks();
                End();
                yield break;
            }
            if (part == "coluna")
            {
                yield return OrderClicks();
                End();
                yield break;
            }
            if (part == "mesa")
            {
                yield return TurnerClicks();
                End();
                yield break;
            }
            if (part == "inspecao")
            {
                yield return InspectorClicks();
                End();
                yield break;
            }
            if (part == "lixo")
            {
                yield return BinClicks();
                End();
                yield break;
            }
            if (part == "detalhes")
            {
                yield return DetailClicks();
                End();
                yield break;
            }
            if (part == "ceu")
            {
                yield return SkyLooks();
                End();
                yield break;
            }
            if (part == "soltar")
            {
                yield return ShakyMouse();
                End();
                yield break;
            }
            if (part == "reta")
            {
                yield return StraightClicks();
                End();
                yield break;
            }
            if (part == "selecionar")
            {
                yield return SelectClicks();
                End();
                yield break;
            }
            if (part == "tubos")
            {
                yield return TubeClicks();
                End();
                yield break;
            }
            if (part == "braco")
            {
                yield return ArmLooks();
                End();
                yield break;
            }
            if (part == "tapetereal")
            {
                yield return RealBeltLooks();
                End();
                yield break;
            }
            if (part == "grupos")
            {
                yield return GroupClicks();
                End();
                yield break;
            }
            if (part == "largos")
            {
                yield return WidePictures();
                End();
                yield break;
            }
            if (part == "regras")
            {
                yield return BeltPanelClicks();
                End();
                yield break;
            }
            if (part == "sala")
            {
                yield return StoreRoomClicks();
                End();
                yield break;
            }
            if (part == "reposicao")
            {
                yield return RestockClicks();
                End();
                yield break;
            }
            if (part == "material")
            {
                yield return MaterialClicks();
                End();
                yield break;
            }
            if (part == "frota")
            {
                yield return FleetClicks();
                End();
                yield break;
            }
            if (part == "juntar")
            {
                while (g.orders.Current.project == null) g.orders.Skip();
                yield return JoinParts();
                yield return JoinOrder("Cruz de ferro", "cruz");
                yield return JoinOrder("Roda com eixo", "eixo");
                End();
                yield break;
            }
            // 1b. Vidro: areia no tapete e um forno no lugar da máquina
            Check(g.orders.Current.title == "Rampa", "segue-se a rampa, também de madeira");
            g.orders.Bring("Vidro de janela");
            g.RemoveEntity(g.grid[new Vector2Int(9, 7)]);
            yield return Choose("Areia", null);
            Check(g.warehouse.Wanted == RawKind.Sand, "escolher Areia e Usar na linha muda a matéria-prima");
            // Encomenda e põe a estante à mão, com o rato.
            int owned = g.Money, spentRaw = 0, sandDue = Balance.RawTotal(RawKind.Sand, 12);
            Check(sandDue == 34 && Root.Q<Label>("raw-price").text.Contains("poupas"), "o preço e o que se poupa veem-se antes de encomendar");
            Check(Root.Q("raw-order") == null && Root.Q<Label>(className: "raw-note").text.StartsWith("Falta uma estante"), "sem estante de areia ainda não se pode encomendar");
            yield return ClickUi("raw-shelf");
            Check(g.build.Mode == BuildMode.Shelf && g.warehouse.FindSpot(out var spot, out int turn), "há sítio para outra estante");
            // Com o tempo parado: senão, até ao clique, uma empilhadora pode decidir passar por ali e o jogo recusa o sítio.
            int pace = g.simSpeed;
            g.simSpeed = 0;
            g.warehouse.FindSpot(out spot, out turn);
            while (g.build.Rotation != turn) g.build.Turn();
            yield return Click(ScreenOf(spot));
            Check(g.warehouse.HasShelf(RawKind.Sand), "clicar na zona azul põe a estante. " + g.warehouse.Refuse(spot, turn));
            g.simSpeed = pace;
            g.build.SetMode(BuildMode.Select);
            while (g.build.Rotation != 1) g.build.Turn();
            yield return ClickUi("rail-material");
            yield return ClickUi("raw-Areia");
            yield return Until(() => Root.Q("raw-order")?.enabledSelf == true, 40);
            (owned, spentRaw) = (g.Money, g.accounts.Today.material);
            yield return ClickUi("raw-order");
            Check(g.warehouse.Outside(RawKind.Sand) == 12 && g.accounts.Today.material == spentRaw + sandDue && g.Money >= owned - sandDue, "Encomendar manda vir 12 caixas de areia e paga-as");
            Shot("janela_material");
            yield return Wait(0.2f);
            yield return ClickUi("window-close");
            yield return Until(() => g.warehouse.Stored(RawKind.Sand) > 0, 40);
            Check(g.warehouse.Stored(RawKind.Sand) > 0, "a areia do camião chega à estante");
            g.Supply(RawKind.Sand);
            var oven = g.PlaceMachine(g.library.items.Find(b => b.IsFurnace), new Vector2Int(9, 7), 1);
            Check(oven != null, "o forno cabe em 2 células");
            int glass0 = g.Delivered;
            yield return Until(() => g.Delivered >= glass0 + 1, 60);
            g.simSpeed = 1;
            yield return Wait(1.2f);
            Shot("forno_na_linha");
            yield return Wait(1.1f);
            Shot("forno_na_linha");
            yield return Wait(0.3f);
            g.simSpeed = 4;
            yield return Until(() => g.Delivered >= glass0 + 6, 70);
            Check(g.Delivered >= glass0 + 6, $"a areia sai do forno em vidro e cumpre a encomenda ({g.Delivered - glass0} certas)");

            // 1c. Ferro
            g.orders.Bring("Cunha de ferro");
            g.RemoveEntity(g.grid[new Vector2Int(9, 7)]);
            yield return Choose("Ferro", "Cubo");
            yield return Wait(0.2f);
            Shot("janela_ferro");
            yield return Wait(0.2f);
            yield return ClickUi("window-close");
            Check(g.hud.Opened == Hud.Window.None, "o X fecha a janela");
            Check(g.warehouse.Wanted == new RawKind(RawForm.Cubo, Substance.Ferro), "os botões escolhem um cubo de ferro");
            g.Supply(new RawKind(RawForm.Cubo, Substance.Ferro));
            g.PlaceMachine(new MachineBlueprint { name = "Cunha", steps = { new ToolStep { type = ToolType.Lamina, tilt = 45 } } }, new Vector2Int(9, 7), 1);
            int iron0 = g.Delivered;
            yield return Until(() => g.Delivered >= iron0 + 2, 60);
            g.simSpeed = 1;
            yield return Wait(0.5f);
            Shot("ferro_na_linha");
            yield return Wait(0.3f);
            g.simSpeed = 4;
            Check(g.Delivered >= iron0 + 2, $"as cunhas de ferro são aceites ({g.Delivered - iron0} certas)");
            g.RemoveEntity(g.grid[new Vector2Int(9, 7)]);
            g.PlaceMachine(g.library.items.Find(b => b.name == "Corte ao meio"), new Vector2Int(9, 7), 1);
            g.Supply(RawForm.Cubo);
            while (g.orders.Current.project == null) g.orders.Skip();
            Check(g.orders.Current.project == "Foguetão", "seguem-se as peças do foguetão");
            if (part != "resto") yield return JoinParts();
            g.orders.Bring("Rampa");

            // 2. Desenhar a máquina de corte diagonal
            yield return NewDesign();
            yield return Wait(0.8f);
            Check(g.workshop.IsOpen, "a Oficina abre");
            yield return ClickUi("tool-Lamina");
            yield return Wait(0.2f);
            Check(g.workshop.Draft.steps.Count == 1, "juntar a lâmina cria um passo");
            Shot("oficina_lamina");
            yield return Wait(0.2f);

            yield return ClickUi("ws-grip-Rodar");
            yield return Wait(0.1f);
            var aim = Root.Q("handle-aim");
            yield return MoveTo(ScreenOf(aim));
            yield return Press(true);
            yield return MoveTo(at + new Vector2(150, -90), 20);
            yield return Press(false);
            var s = g.workshop.Draft.steps[0];
            Check(s.tilt > 5, $"arrastar a pega azul inclina a lâmina ({s.tilt:0}°, direção {s.yaw:0}°)");
            yield return ClickUi("ws-grip-Mover");
            yield return Wait(0.1f);
            var move = Root.Q("handle-move");
            var before = s.pos;
            yield return MoveTo(ScreenOf(move));
            yield return Press(true);
            yield return MoveTo(at + new Vector2(0, 60), 20);
            yield return Press(false);
            Check((s.pos - before).magnitude > 0.04f, $"arrastar a pega laranja move a lâmina ({before} para {s.pos})");
            Shot("oficina_livre");
            yield return Wait(0.2f);

            s.pos = Vector3.one * 0.5f;
            yield return ClickText("Diagonal");
            yield return ClickText("Saída 1");
            yield return Wait(0.2f);
            Check(Mathf.Approximately(s.tilt, 45) && s.offcut == Offcut.Saida1, "os botões Diagonal e Saída 1 funcionam");
            Check(Serves, "a Oficina diz que a peça serve para a encomenda");
            Shot("oficina_diagonal");
            yield return Wait(0.2f);
            yield return ClickUi("ws-test");
            yield return Wait(1.15f);
            Check(g.workshop.Testing, "o teste da máquina arranca");
            Shot("oficina_teste");
            yield return Wait(1.5f);

            // 3. Trocar a máquina na linha
            g.workshop.Draft.name = "Corte diagonal";
            yield return ClickUi("ws-save");
            yield return Wait(0.8f);
            Check(g.library.items.Exists(b => b.name == "Corte diagonal"), "a máquina nova fica guardada");
            yield return ClickUi("mode-delete");
            yield return Click(ScreenOf(new Vector2Int(9, 7), BeltPath.Top));
            Check(!g.grid.entities.Exists(e => e is Machine), "apagar retira a máquina antiga");
            yield return ClickUi("machine-" + g.library.items.FindIndex(b => b.name == "Corte diagonal"));
            Check(g.build.Mode == BuildMode.Machine, "clicar no cartão escolhe a máquina");
            yield return MoveTo(ScreenOf(new Vector2Int(9, 7)));
            Shot("colocar_maquina");
            yield return Wait(0.2f);
            yield return Click(ScreenOf(new Vector2Int(9, 7)));
            var placed = g.grid[new Vector2Int(9, 7)] as Machine;
            Check(placed != null, "clicar no chão coloca a máquina");
            g.build.SetMode(BuildMode.Select);
            int d0 = g.Delivered, w0 = g.Wrong;
            yield return Until(() => g.Delivered >= d0 + 6, 70);
            Check(g.Delivered >= d0 + 6, $"a máquina desenhada cumpre a segunda encomenda ({g.Delivered - d0} certas, {g.Wrong - w0} erradas, das que já iam no tapete)");

            // Clicar na saída mostra o que ela aceita.
            yield return Click(ScreenOf(Delivery.In + Vector2Int.right, 1.2f));
            yield return Wait(0.4f);
            Shot("saida");
            yield return Wait(0.2f);
            var past = g.orders.Past();
            Check(Root.Q("exit-now") != null && past.Count >= 3 && Root.Q("exit-" + (past.Count - 1)) != null && Root.Q("exit-" + past.Count) == null, $"clicar na saída mostra o pedido atual e os {past.Count} anteriores");
            Check(past.Exists(o => o.title == "Rampa") && Root.Q("exit-" + past.FindIndex(o => o.title == "Rampa")).Query<Label>().ToList().Exists(l => l.text == Ui.Euro(31)), "com o preço de cada um, a 70%");
            yield return ClickUi("exit-now");
            yield return Wait(0.3f);
            Check(g.hud.OrdersOpen, "e um clique no pedido abre os Pedidos");
            yield return ClickUi("orders-close");
            yield return Wait(0.2f);

            // 4. Divisor e tapetes em curva
            g.orders.Skip();
            g.simSpeed = 1;
            yield return ClickUi("mode-belt");
            yield return DragCells(new Vector2Int(4, 7), new Vector2Int(4, 3), new Vector2Int(14, 3));
            yield return DragCells(new Vector2Int(14, 3), new Vector2Int(14, 7));
            g.build.SetMode(BuildMode.Select);
            var split = g.grid[new Vector2Int(4, 7)] as Belt;
            var corner = g.grid[new Vector2Int(4, 3)] as Belt;
            Check(split != null && split.IsSplitter, "começar em cima de um tapete faz um divisor");
            Check(corner != null && corner.SingleOut == 1, "o tapete faz a curva");
            g.simSpeed = 4;
            // Espera que passe uma peça: num instante qualquer o ramo pode estar vazio.
            bool onBranch = false;
            yield return Until(() =>
            {
                for (int x = 4; x <= 14; x++) onBranch |= g.grid[new Vector2Int(x, 3)] is Belt b && b.occupant != null;
                return onBranch;
            }, 15);
            g.simSpeed = 1;
            Check(onBranch, "o divisor manda peças para o ramo novo");
            Shot("divisor");
            yield return Wait(0.3f);

            // 4b. Tapetes de outro tipo, outro nível e um elevador, tudo com o rato
            yield return ClickUi("mode-belt");
            yield return ClickUi("belt-2");
            yield return ClickUi("corner-2");
            yield return DragCells(C(16, 10), C(20, 10), C(20, 12));
            g.build.SetMode(BuildMode.Select);
            Check(g.grid[C(18, 10)] is Belt rolls && rolls.kind == ConveyorKind.Rolos && g.grid[C(20, 10)] is Belt plate && plate.Device != null, "as opções do tapete mudam o tipo e o canto");
            // Um nível compra-se arrastando a área dele, por cima da fábrica.
            g.simSpeed = 0;
            Dev.GameCheck.SetMoney(9000);
            yield return Wait(0.2f);
            yield return ClickUi("level-more");
            yield return Wait(0.4f);
            Check(g.build.Mode == BuildMode.Space && g.build.SpaceLevel == 1 && FactoryGrid.Levels == 1, "o + da barra dos níveis abre a compra de um andar");
            int had = g.Money;
            yield return MoveTo(ScreenOf(FactoryGrid.On(1, C(0, 8))));
            yield return Press(true);
            yield return MoveTo(ScreenOf(FactoryGrid.On(1, C(6, 13))), 12);
            string cost = Root.Q<Label>(className: "space-count").text;
            yield return Press(false);
            yield return Wait(0.2f);
            Check(cost.Contains("7 × 6") && cost.Contains("42 células") && cost.Contains(Ui.Euro(42 * 110)) && g.Money == had, $"o preço do andar aparece enquanto se arrasta ({cost})");
            Shot("andar_confirmar");
            yield return Wait(0.2f);
            yield return ClickUi("space-pay");
            Check(FactoryGrid.Levels == 2 && g.ViewLevel == 1 && FactoryGrid.Count(1) == 42 && g.Money == had - 42 * 110, "pagar acrescenta o andar e mostra-o");
            g.simSpeed = 1;
            yield return Wait(0.8f);
            yield return ClickUi("mode-lift");
            yield return ClickUi("lift-1");
            // Está-se a ver o nível 2, por isso é lá que o rato aponta.
            yield return Click(ScreenOf(FactoryGrid.On(1, C(2, 11))));
            var lift = g.grid[C(2, 11)] as LiftStation;
            Check(lift != null && lift.kind == LiftKind.Garfos && g.grid[FactoryGrid.On(1, C(2, 11))] == lift, "o elevador fica nos dois níveis");
            g.build.SetMode(BuildMode.Select);
            if (lift != null)
            {
                yield return Click(ScreenOf(FactoryGrid.On(1, C(2, 11)), BeltPath.Top));
                yield return Wait(0.3f);
                Shot("cartao_elevador");
                yield return Wait(0.2f);
                yield return ClickUi("route-1--1");
                Check(lift.Route(1) == -1, "o painel do elevador fecha a entrada do nível 2");
                yield return Click(ScreenOf(FactoryGrid.On(1, C(6, 9))));
                Check(g.hud.Shown == null, "um clique no chão larga-o");
                g.RemoveEntity(lift);
            }
            yield return ClickUi("mode-space");
            yield return Wait(0.2f);
            yield return ClickUi("space-less");
            yield return Wait(0.2f);
            g.simSpeed = 0;
            had = g.Money;
            yield return DragCells(FactoryGrid.On(1, C(0, 8)), FactoryGrid.On(1, C(6, 13)));
            yield return ClickUi("space-pay");
            Check(FactoryGrid.Levels == 1 && g.ViewLevel == 0 && g.Money == had, "tirar o andar vazio volta ao rés do chão e não devolve dinheiro");
            g.simSpeed = 1;
            g.build.SetMode(BuildMode.Select);
            yield return Wait(0.8f);

            // 4c. Chão: escolher, arrastar, ver o preço e pagar
            yield return ClickUi("mode-floor");
            yield return Wait(0.3f);
            yield return ClickUi("floor-1");
            // Parada, para a linha não ganhar dinheiro a meio das contas.
            g.simSpeed = 0;
            yield return Wait(0.1f);
            int purse = g.Money;
            yield return MoveTo(ScreenOf(C(11, 9)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(14, 11)), 12);
            string live = Root.Query<Label>(className: "floor-count").First().text;
            yield return Press(false);
            yield return Wait(0.2f);
            int due = 12 * Balance.Floors[1].price;
            Check(live.Contains("12 células") && live.Contains(Ui.Euro(due)), $"o preço aparece enquanto se arrasta ({live})");
            Check(g.Money == purse && g.floors[C(12, 10)] == 0 && g.build.ZoneReady, "nada se paga antes de confirmar");
            Shot("chao_confirmar");
            yield return Wait(0.2f);
            yield return ClickUi("floor-cancel");
            Check(g.build.Zone == null && g.Money == purse, "cancelar larga a zona");
            yield return DragCells(C(14, 11), C(11, 9));
            yield return ClickUi("floor-3");
            due = 12 * Balance.Floors[3].price;
            purse = g.Money;
            yield return ClickUi("floor-pay");
            Check(g.Money == purse - due && g.floors[C(11, 9)] == 3 && g.floors[C(14, 11)] == 3 && g.floors[C(15, 11)] == 0, "mudar de chão mantém a zona, e pagar aplica-o");
            yield return Wait(0.3f);
            Check(g.floors.Reflecting, "o chão brilhante reflete");
            Shot("chao_resina");
            g.build.SetMode(BuildMode.Select);
            yield return ClickUi("menu-open");
            yield return Wait(0.2f);
            Shot("menu_reflexos");
            yield return Wait(0.2f);
            Check(Root.Q("menu-yes") == null, "começar do zero não está logo à vista");
            yield return ClickUi("menu-new");
            yield return Wait(0.1f);
            Check(Seen(Root.Q("menu-yes")), "começar uma fábrica nova pede confirmação");
            Shot("menu_nova");
            yield return Wait(0.2f);
            yield return ClickUi("menu-no");
            yield return Wait(0.1f);
            Check(Game.I == g && g.grid.entities.Count > 2 && Root.Q("menu-yes") == null && g.hud.MenuOpen, "cancelar deixa tudo como estava");
            yield return ClickUi("menu-settings");
            yield return Wait(0.1f);
            yield return ClickUi("menu-reflections");
            yield return Wait(0.1f);
            Check(!g.Reflections && !g.floors.Reflecting, "o Menu desliga os reflexos");
            yield return ClickUi("menu-reflections");
            yield return Wait(0.1f);
            Check(g.Reflections && g.floors.Reflecting, "e volta a ligá-los");
            yield return ClickUi("options-tab-3");
            yield return Wait(0.1f);
            yield return ClickUi("menu-wall-2");
            yield return Wait(0.1f);
            Check(Hangar.Kind == 2 && FactoryData.From(g).wall == 2 && Root.Q("menu-wall-2").ClassListContains("first"), "o Menu troca as paredes e a escolha guarda-se");
            Shot("menu_paredes");
            yield return Wait(0.2f);
            g.hud.ShowMenu(false);
            g.simSpeed = 1;

            // 5. Editar uma máquina já colocada, com várias ferramentas
            yield return Windows();
            yield return Click(ScreenOf(new Vector2Int(9, 7), BeltPath.Top));
            yield return Wait(0.4f);
            Check(g.hud.Shown == g.grid[C(9, 7)] && g.hud.Shown != null, "clicar numa máquina escolhe-a");
            Shot("cartao_maquina");
            yield return Wait(0.2f);
            yield return ClickUi("card-edit");
            yield return Wait(0.8f);
            Check(g.workshop.IsOpen && g.workshop.Draft.name == "Corte diagonal", "Editar abre o desenho da máquina");
            foreach (var t in new[] { "Broca", "Rotador", "Lixa", "Torno" }) { yield return ClickUi("tool-" + t); yield return Wait(0.15f); Shot("ferramenta_" + t); yield return Wait(0.15f); }
            Check(g.workshop.Draft.steps.Count == 5, "a máquina aceita cinco passos");
            g.workshop.StartTest();
            for (int i = 0; i < 4; i++) { yield return Wait(0.95f); Shot("teste_varios_passos"); }
            yield return Wait(0.3f);
            yield return Wait(0.2f);
            yield return ClickUi("ws-save");
            // Rodar 0° não faz nada: o jogo avisa e pede outro clique.
            if (g.workshop.IsOpen) yield return ClickUi("ws-save");
            yield return Wait(0.5f);
            Check((g.grid[new Vector2Int(9, 7)] as Machine)?.bp.steps.Count == 5, "guardar atualiza a máquina que já estava na linha");

            // 6. Torno
            if (part != "resto") yield return JoinOrder("Cruz de ferro", "cruz");
            while (g.orders.Current.title != "Bola vermelha") g.orders.Skip();
            yield return NewDesign();
            yield return Wait(0.8f);
            yield return ClickUi("tool-Torno");
            yield return Wait(0.2f);
            Shot("torno_cone");
            yield return Wait(0.2f);
            yield return ClickText("Esfera");
            yield return Wait(0.2f);
            Shot("torno_esfera");
            yield return Wait(0.2f);
            Check(Root.Q<Label>(className: "match").text == "Falta pintar", "o torno faz a forma da bola, e diz que falta pintar");
            g.workshop.StartTest();
            yield return Wait(1.1f);
            Shot("torno_teste");
            yield return Wait(0.8f);
            Shot("torno_teste");
            yield return Wait(0.3f);
            yield return ClickUi("ws-exit");
            yield return Wait(0.4f);

            while (g.orders.Current.title != "Peão de xadrez") g.orders.Skip();
            yield return NewDesign();
            yield return Wait(0.8f);
            yield return ClickText("Varão");
            yield return ClickUi("tool-Torno");
            yield return ClickText("Desenho");
            yield return Wait(0.2f);
            Shot("desenho_antes");
            yield return Wait(0.2f);
            var canvas = Root.Q<ProfileCanvas>();
            Vector2 OnCanvas(float h, float r)
            {
                Vector2 c = canvas.LocalToWorld(canvas.At(h, r)), size = canvas.panel.visualTree.layout.size;
                return new Vector2(c.x / size.x * Screen.width, (1 - c.y / size.y) * Screen.height);
            }
            float[] pawn = { 1, 0.9f, 0.5f, 0.4f, 0.35f, 0.35f, 0.75f, 0.7f, 0 };
            yield return MoveTo(OnCanvas(0, pawn[0]));
            yield return Press(true);
            for (int i = 1; i < pawn.Length; i++) yield return MoveTo(OnCanvas(i / 8f, pawn[i]), 5);
            yield return Press(false);
            yield return Wait(0.2f);
            Check(Serves, "o perfil traçado com o rato faz o peão pedido (" + string.Join(" ", g.workshop.Draft.steps[0].Radii) + ")");
            Shot("desenho_peao");
            yield return Wait(0.2f);
            yield return ClickUi("ws-exit");
            yield return Wait(0.4f);

            if (part != "resto") yield return JoinOrder("Roda com eixo", "eixo");

            // 7. Desenhar um forno à mão
            while (g.orders.Current.title != "Jarra") g.orders.Skip();
            yield return NewDesign();
            yield return Wait(0.8f);
            Check(g.workshop.Draft.IsFurnace, "uma encomenda de vidro abre a Oficina no forno");
            Shot("forno_cilindro");
            yield return Wait(0.2f);
            yield return ClickText("Oca");
            yield return Wait(0.2f);
            Shot("forno_oco");
            yield return Wait(0.2f);
            yield return ClickText("Desenho");
            yield return Wait(0.3f);
            var mold = g.workshop.Draft.steps[0];
            mold.size = new Vector3(0.7f, 1, 0.7f);
            canvas = Root.Q<ProfileCanvas>();
            float[] jar = { 0.6f, 0.85f, 1, 0.95f, 0.75f, 0.5f, 0.4f, 0.45f, 0.6f };
            yield return MoveTo(OnCanvas(0, jar[0]));
            yield return Press(true);
            for (int i = 1; i < jar.Length; i++) yield return MoveTo(OnCanvas(i / 8f, jar[i]), 5);
            yield return Press(false);
            yield return Wait(0.2f);
            Check(Serves, "o molde desenhado com o rato faz a jarra pedida (" + string.Join(" ", mold.Radii) + ")");
            Shot("forno_jarra");
            yield return Wait(0.2f);
            g.workshop.StartTest();
            yield return Wait(1.3f);
            Shot("forno_teste");
            yield return Wait(0.9f);
            Shot("forno_teste");
            yield return Wait(0.3f);
            yield return Wait(0.2f);
            yield return ClickUi("tool-Rotador");
            Check(g.workshop.Draft.IsFurnace, "o primeiro clique noutra máquina só avisa");
            yield return ClickUi("tool-Rotador");
            yield return Wait(0.3f);
            Check(!g.workshop.Draft.IsFurnace && g.workshop.Draft.steps.Count == 1, "escolher Rodar troca o forno pelo braço robô");
            yield return ClickUi("kind-furnace");
            yield return ClickUi("kind-furnace");
            Check(g.workshop.Draft.IsFurnace && g.workshop.Draft.steps[0].hollow, "o Molde volta ao forno como estava");
            yield return ClickUi("tool-Rotador");
            yield return ClickUi("tool-Rotador");
            Check(g.workshop.Draft.steps.Count == 2, "e o braço guarda o passo que já tinha");
            yield return Wait(0.2f);
            Shot("furar_vidro");
            yield return Wait(0.2f);
            yield return ClickUi("ws-exit");
            yield return Wait(0.4f);

            foreach (var p in g.orders.projectParts)
            {
                while (g.orders.Current != p) g.orders.Skip();
                yield return Wait(0.3f);
                Shot("foguetao_" + p.part);
                yield return Wait(0.3f);
                while (p.delivered < p.quantity) g.Deliver(p.target);
            }
            Check(g.orders.ProjectReady && g.shelf.Count("Aleta") == 8, "a estante fica com as peças todas do foguetão");
            yield return Wait(0.3f);
            Shot("estante");
            yield return Wait(0.3f);

            // 7. Aumentar o espaço: um L, pago com o rato
            g.build.SetMode(BuildMode.Select);
            g.simSpeed = 0;
            Dev.GameCheck.SetMoney(60000);
            yield return ClickUi("mode-space");
            g.rig.LookAt(new Vector3(24, 0, 2), 34);
            yield return Wait(0.6f);
            Shot("espaco_vazio");
            yield return Wait(0.2f);
            purse = g.Money;
            int size = FactoryGrid.Count(0);
            var exit = Delivery.In;
            yield return MoveTo(ScreenOf(C(24, 2)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(29, 9)), 12);
            live = Root.Q<Label>(className: "space-count").text;
            yield return Press(false);
            yield return Wait(0.2f);
            due = Balance.Space(0, size, 48);
            Check(live.Contains("6 × 8") && live.Contains("48 células") && live.Contains(Ui.Euro(due)), $"o preço do espaço aparece enquanto se arrasta ({live})");
            Check(g.Money == purse && FactoryGrid.Count(0) == size && g.build.ZoneReady, "não se paga antes de confirmar");
            Shot("espaco_confirmar");
            yield return Wait(0.2f);
            yield return ClickUi("space-cancel");
            Check(g.build.Zone == null && g.Money == purse, "cancelar larga a área");
            yield return DragCells(C(27, 6), C(30, 9));
            yield return Wait(0.1f);
            Check(!Root.Q("space-pay").enabledSelf && Root.Q<Label>(className: "space-count").text.Contains("encostar"), "uma área solta não se compra, e diz porquê");
            Shot("espaco_solto");
            yield return Wait(0.2f);
            yield return DragCells(C(29, 9), C(24, 2));
            yield return ClickUi("space-pay");
            Check(g.Money == purse - due && FactoryGrid.Count(0) == size + 48 && FactoryGrid.Inside(C(29, 9)) && !FactoryGrid.Inside(C(29, 10)) && Delivery.In == exit, "pagar aumenta a fábrica sem mexer no resto");
            g.build.SetMode(BuildMode.Select);
            g.rig.FitFactory();
            yield return Wait(0.8f);
            Shot("fabrica_em_L");
            yield return Wait(0.2f);
            g.simSpeed = 4;
            int got = g.Delivered + g.Wrong;
            var w2 = g.warehouse;
            yield return Until(() => g.Delivered + g.Wrong >= got + 4, 30);
            Check(g.Delivered + g.Wrong >= got + 4, $"a linha continua a chegar à entrega ({g.Delivered + g.Wrong - got}; {g.dock.Count} na mesa, {w2.docks.Count} entradas, recebe {g.dock.Wanted}, {w2.Stored(g.dock.Wanted)} guardadas, parada {g.dock.Stopped}, caminho {w2.Reaches(g.dock)}, leva {w2.feeder.Load?.count} em {w2.feeder.Position})");
            Shot("espaco_a_andar");
            yield return Wait(0.3f);
            // Mais formas, só para se verem: para a frente e com andares.
            g.simSpeed = 1;
            Dev.GameCheck.SetMoney(150000);
            g.BuySpace(0, new RectInt(4, -9, 12, 9));
            g.BuySpace(1, new RectInt(0, 9, 14, 5));
            g.BuySpace(1, new RectInt(0, 5, 5, 4));
            g.ShowLevel(1);
            g.rig.FitFactory();
            yield return Wait(1);
            Shot("fabrica_com_andares");
            yield return Wait(0.3f);
            g.ResizeWarehouse(100, 100);
            yield return Wait(1.5f);
            Shot("armazem_100x100");
            yield return Wait(0.3f);

            // 8. Mostruário de tapetes
            yield return ClickUi("menu-open");
            yield return Wait(0.3f);
            yield return ClickUi("menu-settings");
            yield return Wait(0.1f);
            yield return ClickUi("options-tab-3");
            yield return Wait(0.1f);
            yield return ClickUi("menu-belts");
            yield return Wait(1.2f);
            Check(g.showroom.IsOpen && !g.hud.MenuOpen, "o menu abre o mostruário de tapetes");
            Shot("tapetes_todos");
            yield return Wait(0.3f);
            for (int i = 0; i < Conveyor.Names.Length; i++)
            {
                yield return ClickUi("sr-" + i);
                yield return Wait(1.2f);
                Shot("tapete_" + i);
                yield return Wait(0.3f);
            }
            Check(g.showroom.Selected == Conveyor.Names.Length - 1, "cada variante de tapete vê-se de perto");
            yield return ClickUi("sr-back");
            yield return Wait(0.5f);
            Check(!g.showroom.IsOpen, "o mostruário volta à fábrica");
            End();
        }

        void End()
        {
            log.Add($"Imagens por segundo: {1 / Time.smoothDeltaTime:0}");
            log.Add(failures == 0 ? "TUDO CERTO" : failures + " PROBLEMAS");
            File.WriteAllLines(Path.Combine(folder, "resultado.txt"), log);
            Application.Quit(failures == 0 ? 0 : 1);
        }
    }
}
