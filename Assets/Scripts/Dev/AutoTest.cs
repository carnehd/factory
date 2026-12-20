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
    public sealed class AutoTest : MonoBehaviour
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
            Game.saveFolder = folder;
            Game.start = Game.testStart;
            // O ensaio continua mesmo que se use o computador para outra coisa.
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            DontDestroyOnLoad(new GameObject("AutoTest").AddComponent<AutoTest>().gameObject);
        }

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
            void Refuse(EventBase e, string what) { log.Add("      (ignorado: " + what + " de quem está ao computador)"); e.StopImmediatePropagation(); }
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
        void Shot(string name) { if (Array.IndexOf(Environment.GetCommandLineArgs(), "-imagens") >= 0) ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{++shots:00}_{name}.png")); }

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
            lastClick = name;
            var e = Root.Q(name);
            if (e == null) { Check(false, "não encontrei o botão " + name); yield break; }
            yield return Click(ScreenOf(e));
        }

        IEnumerator ClickText(string text)
        {
            var e = Root.Query<Button>().Where(b => b.text == text && b.resolvedStyle.display != DisplayStyle.None && b.worldBound.width > 1).First();
            if (e == null) { Check(false, "não encontrei o botão \"" + text + "\""); yield break; }
            yield return Click(ScreenOf(e));
        }

        /// <summary>Adicionar máquina, Desenhar máquina nova.</summary>
        IEnumerator NewDesign()
        {
            yield return ClickUi("add-machine");
            yield return Wait(0.2f);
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
        static bool Serves => Root.Query<Label>(className: "match").First().text == "Serve para a encomenda";
        static bool Good => Root.Query<Label>(className: "match").First().ClassListContains("good");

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
            Check(Good && !Serves, "com encaixe continua pronta para outras peças");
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
            Check(g.hud.Opened == Hud.Window.Orders, "abre a janela dos pedidos");
            Shot("janela_pedidos");
            yield return Wait(0.2f);
            yield return ClickUi("tab-1");
            yield return Wait(0.3f);
            Shot("janela_pedidos_feitos");
            yield return Wait(0.2f);
            yield return ClickUi("rail-machines");
            for (int i = 0; i < 5; i++)
            {
                yield return ClickUi("tab-" + i);
                yield return Wait(0.5f);
                Shot("janela_fabrica_" + i);
                yield return Wait(0.2f);
            }
            yield return ClickUi("rail-accounts");
            yield return Wait(0.3f);
            Check(g.hud.Opened == Hud.Window.Accounts, "abre a janela das contas");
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
            yield return ClickUi("rail-machines");
            yield return Wait(0.2f);
            yield return ClickUi("tab-5");
            yield return Wait(0.2f);
            yield return ClickUi("store-zone");
            yield return Wait(0.4f);
            Check(g.build.Mode == BuildMode.Store && g.hud.Opened == Hud.Window.None, "em Guardadas escolhe-se a zona");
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
            yield return ClickUi("rail-machines");
            yield return Wait(0.2f);
            yield return ClickUi("tab-5");
            yield return Wait(0.5f);
            Shot("linhas_guardadas");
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
            yield return ClickUi("rail-machines");
            yield return Wait(0.2f);
            yield return ClickUi("tab-6");
            yield return Wait(0.3f);
            yield return ClickUi("zone-new");
            yield return Wait(0.4f);
            Check(g.build.Mode == BuildMode.Mark && g.build.Marking == MarkTool.Zona, "em Zonas, Nova zona pega na ferramenta");
            Root.Q<TextField>("zone-name").value = "Corte";
            yield return ClickUi("mark-color-3");
            yield return MoveTo(ScreenOf(C(7, 6)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(12, 9)), 12);
            yield return Press(false);
            yield return Wait(0.3f);
            Shot("nova_zona");
            yield return Wait(0.2f);
            yield return ClickUi("zone-create");
            yield return Wait(0.3f);
            Check(g.zones.all.Count == 1 && g.zones.all[0].name == "Corte" && g.zones.all[0].color == 3 && g.zones.all[0].Rect.Equals(new RectInt(7, 6, 6, 4)) && g.Money == cash - Balance.ZonePrice, "a zona nasce com o nome, a cor e o tamanho escolhidos");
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
            yield return ClickUi("rail-machines");
            yield return Wait(0.2f);
            yield return ClickUi("tab-6");
            yield return Wait(0.4f);
            Shot("zonas");
            yield return Wait(0.2f);
            yield return ClickUi("zone-move-0");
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
            yield return ClickUi("floor-marks");
            yield return ClickUi("mark-apagar");
            yield return MoveTo(ScreenOf(C(7, 10)));
            yield return Press(true);
            yield return Press(false);
            yield return Wait(0.2f);
            Check(g.zones.marks.Count == 8, "Apagar tira a marcação em que se clica");
            // O trajeto da empilhadora laranja, do portão para dentro.
            yield return ClickUi("mode-floor");
            yield return Wait(0.2f);
            yield return ClickUi("floor-routes");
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
            yield return ClickUi("rail-machines");
            yield return Wait(0.2f);
            yield return ClickUi("tab-0");
            var m = g.grid[C(9, 7)] as Machine;
            // Em pausa, para as peças que vão saindo não mudarem a contagem nem o dinheiro.
            int speed = g.simSpeed;
            g.simSpeed = 0;
            int count = m.Made, money = g.Money;
            yield return ClickUi("card-see");
            yield return Wait(0.8f);
            Check(g.hud.Shown == m && g.hud.Opened == Hud.Window.None, "Ver no sítio fecha a janela e mostra a máquina");
            Shot("ver_no_sitio");
            yield return Wait(0.2f);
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
            yield return ClickUi("tab-3");
            yield return Wait(0.3f);
            Shot("janela_adicionar_juntar");
            yield return Wait(0.2f);
            yield return ClickUi("window-close");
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
            Check(!g.storeRoom.Open && !w.shelves[0].go.activeSelf && g.storeRoom.Shell.activeSelf, "o botão Armazém fecha a sala");
            Shot("sala_fechada");
            yield return Wait(0.3f);
            var shelf = w.shelves[0];
            yield return Click(ScreenOf(shelf.origin, BeltPath.Top));
            Check(g.hud.Shown == null && !g.storeRoom.Open, "clicar no teto não escolhe a estante que está por baixo");
            Check(Root.Query<Label>().ToList().Exists(l => l.text.StartsWith("Armazém fechado")), "e a ajuda diz como abrir");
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
            Check(g.storeRoom.Open && shelf.go.activeSelf, "outro clique abre-a");
            var screens = FindObjectsByType<UIDocument>().Where(d => d.name == "Imagem do ecrã").ToList();
            Check(SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null || (screens.Count > 0 && screens.TrueForAll(d => d.rootVisualElement.childCount > 5)), $"o ecrã da empilhadora não se apagou por ter estado escondida ({screens.Count})");
            yield return Click(ScreenOf(shelf.origin, BeltPath.Top));
            Check(g.hud.Shown == shelf, "e já se pode clicar na estante");
            yield return ClickUi("store-view");
            yield return Wait(0.3f);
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
            bool On() => Root.Q<Button>("raw-order").enabledSelf;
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
            Check(Root.Q<Label>("raw-price").text.Contains("15%") && !Root.Q<Button>("amount-more").enabledSelf && On(), "com 48 peças o desconto é de 15%");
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
            Check(g.Money == had && g.warehouse.yard.LoadAt(spot) != null && Root.Q<Button>("yard-yes-" + spot) != null && worth == 25, "o valor aparece antes de confirmar");
            Shot("material_devolver");
            yield return Wait(0.2f);
            yield return ClickUi("yard-no-" + spot);
            yield return Wait(0.3f);
            Check(g.Money == had && Root.Q<Button>("yard-yes-" + spot) == null, "e pode dizer-se que não");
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

        /// <summary>O tapete realista visto de perto, com curvas, divisores e fim de linha, e as imagens por segundo com muitos.</summary>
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

            // O cartão de um só tapete.
            yield return Click(ScreenOf(C(6, 7)));
            yield return Wait(0.3f);
            var card = Root.Q(className: "info-card");
            string all = string.Join("|", card.Query<Label>().ToList().ConvertAll(l => l.text));
            foreach (var say in new[] { "Velocidade", "1,6 células/s", "(80%)", "Desgaste", "Peso máximo", "até 40 kg", "Nível e resistência", "Largura", "Bom para", "Novo" }) Check(all.Contains(say), "o cartão do tapete mostra " + say);
            Shot("cartao");
            yield return Wait(0.2f);
            yield return ClickUi("card-setup");
            yield return Wait(0.4f);
            var line = g.build.Selected.OfType<Belt>().ToList();
            Check(line.Count > 3 && Stat("speed") == "1,6 células/s" && Stat("wear") == "0%" && Stat("weight") == "até 40 kg" && Stat("wide") == "1 célula" && Stat("life").EndsWith("dias a trabalhar"), $"as definições escolhem o tapete inteiro e mostram os detalhes ({line.Count}, {Stat("speed")}, {Stat("wear")}, {Stat("life")})");
            Shot("definicoes");
            yield return Wait(0.2f);

            // O cursor.
            var pace = Root.Q<Slider>("belt-pace");
            yield return Click(ScreenOf(pace));
            yield return Wait(0.3f);
            Check(On(6, 7).Pace > 55 && On(6, 7).Pace < 75 && line.TrueForAll(b => b.Pace == On(6, 7).Pace), $"clicar a meio do cursor muda a velocidade ({On(6, 7).Pace}%)");
            pace.value = 100;
            yield return Wait(0.3f);
            Check(Stat("speed") == "2,0 células/s" && Root.Q<Label>(className: "pace-say").text.Contains("4 vezes mais"), "no vermelho diz quanto se gasta a mais: " + Root.Q<Label>(className: "pace-say").text);
            Shot("cursor");
            yield return Wait(0.2f);
            pace.value = 80;

            // Resistência e largura.
            int money = g.Money;
            yield return ClickUi("belt-tough-1");
            yield return Wait(0.3f);
            Check(line.TrueForAll(b => b.resist == 1) && g.Money == money - 3 * line.Count && Stat("weight") == "até 50 kg" && !Root.Q("belt-tough-0").enabledSelf, "a resistência paga-se e sobe o peso máximo: " + Stat("weight"));
            yield return ClickUi("belt-wide-2");
            yield return Wait(0.3f);
            Check(On(6, 7).Wide == 2 && Stat("wide") == "2 células" && g.build.Selected.Count > line.Count, $"a largura também ({g.build.Selected.Count} células)");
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
            yield return ClickUi("select-drop");
            yield return Click(ScreenOf(C(6, 7)));
            yield return Wait(0.3f);
            Shot("avaria");
            yield return Wait(0.2f);
            yield return ClickUi("card-repair");
            yield return Wait(0.3f);
            Check(On(6, 7).broken == 0 && On(6, 7).wear > 0.9f, "e o botão repara-o");

            // Manutenção de tudo, e a melhoria.
            yield return ClickUi("card-close");
            yield return ClickUi("rail-machines");
            yield return Wait(0.3f);
            yield return ClickText("Tapetes  " + g.grid.entities.Count(e => e is Belt));
            yield return Wait(0.3f);
            Shot("lista");
            yield return Wait(0.2f);
            yield return ClickUi("belts-care");
            yield return Wait(0.3f);
            Check(!g.grid.entities.Exists(e => e is Belt { wear: > 0 }) && !Root.Q("belts-care").enabledSelf, "a manutenção de tudo põe os tapetes como novos");
            yield return ClickUi("window-close");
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

        /// <summary>Arrastar para selecionar, dar nome a um grupo de tapetes e mudar as definições dele.</summary>
        IEnumerator GroupClicks()
        {
            var g = Game.I;
            g.simSpeed = 0;
            g.rig.LookAt(FactoryGrid.World(C(9, 7)), 24);
            yield return Wait(1);
            List<Belt> Belts() => g.grid.entities.OfType<Belt>().ToList();
            bool Bar() => Root.Q("group-name") != null;
            int all = Belts().Count;

            // Um clique continua a abrir o cartão.
            yield return Click(ScreenOf(C(6, 7)));
            yield return Wait(0.3f);
            Check(g.hud.Shown is Belt && g.build.Selected.Count == 0 && !Bar(), "um clique num tapete abre o cartão dele");
            Shot("cartao");
            yield return Wait(0.2f);
            yield return ClickUi("card-line");
            yield return Wait(0.3f);
            int before = g.build.Selected.Count;
            Check(before == Belts().Count(b => b.cell.x < 9) && before > 2 && g.hud.Shown == null, $"\"Linha toda\" escolhe os tapetes ligados a ele ({before})");

            // Arrastar por cima de tudo, a começar fora das coisas.
            yield return ClickUi("select-drop");
            yield return DragCells(C(13, 4), C(5, 9));
            yield return Wait(0.3f);
            int most = g.build.Selected.Count;
            Check(g.build.Selected.OfType<Machine>().Count() == 1 && g.build.Selected.OfType<Belt>().Count() == Belts().Count(b => b.cell.x >= 5 && b.cell.x <= 13), $"arrastar escolhe a máquina e os tapetes do retângulo ({most})");
            Shot("selecao");
            yield return Wait(0.2f);
            yield return Click(ScreenOf(C(9, 3)));
            yield return Wait(0.2f);
            Check(g.build.Selected.Count == 0 && !Bar(), "clicar no chão vazio larga tudo");

            // Agrupar.
            yield return DragCells(C(4, 6), C(7, 8));
            yield return Wait(0.3f);
            var chosen = g.build.Selected.OfType<Belt>().ToList();
            Check(chosen.Count == 4 && g.build.Selected.Count == 4, $"arrastar só por cima dos tapetes ({g.build.Selected.Count})");
            var name = Root.Q<TextField>("group-name");
            yield return Click(ScreenOf(name));
            Check(g.hud.Typing, "o nome escreve-se no campo");
            name.value = "Linha azul";
            yield return Wait(0.2f);
            yield return ClickUi("group-make");
            yield return Wait(0.3f);
            Check(g.groups.all.Count == 1 && g.groups.all[0].name == "Linha azul" && chosen.TrueForAll(b => b.group == g.groups.all[0].id) && g.build.SelectedGroup == g.groups.all[0], "ficam num grupo com o nome escrito");
            Shot("grupo");
            yield return Wait(0.2f);

            // Mudar tudo a partir de um só.
            yield return Click(ScreenOf(C(9, 3)));
            yield return Click(ScreenOf(C(5, 7)));
            yield return Wait(0.3f);
            Check(g.build.Selected.Count == 4 && g.hud.Shown == null, "clicar num tapete do grupo escolhe o grupo todo");
            yield return ClickUi("group-kind-" + (int)ConveyorKind.Modular);
            yield return Wait(0.3f);
            Check(chosen.TrueForAll(b => b.kind == ConveyorKind.Modular) && Belts().Count(b => b.kind == ConveyorKind.Modular) == 4 && Root.Q("group-kind-" + (int)ConveyorKind.Modular).ClassListContains("on"), "mudar o tipo muda os quatro e mais nenhum");
            yield return ClickUi("group-level-2");
            yield return Wait(0.3f);
            Check(chosen.TrueForAll(b => b.level == 2 && b.Speed == 3.2f) && Belts().FindAll(b => b.level == 2).Count == 4 && Root.Q<Button>("group-level-2").text == "Nível 3: 3,2 células/s", "o nível 3 põe os quatro a 3,2 células por segundo");
            yield return ClickUi("select-power");
            yield return Wait(0.3f);
            Check(chosen.TrueForAll(b => b.off) && Belts().Count(b => b.off) == 4, "desliga o grupo");
            Shot("grupo_mudado");
            yield return Wait(0.2f);
            yield return ClickUi("select-power");
            yield return Wait(0.2f);
            Check(!Belts().Exists(b => b.off), "e volta a ligá-lo");

            // Pela lista.
            yield return ClickUi("select-drop");
            yield return ClickUi("rail-machines");
            yield return Wait(0.3f);
            yield return ClickText("Tapetes  " + all);
            yield return Wait(0.3f);
            Shot("lista");
            yield return Wait(0.2f);
            yield return ClickUi("group-see-0");
            yield return Wait(1);
            Check(g.build.SelectedGroup != null && Root.Q("group-break") != null, "a lista dos tapetes também abre o grupo");

            // Pôr um tapete novo já no nível 2.
            yield return ClickUi("select-drop");
            yield return ClickUi("mode-belt");
            yield return Wait(0.3f);
            yield return ClickUi("belt-level-1");
            yield return Wait(0.2f);
            Shot("construir");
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
            Button Again() => Root.Q<Button>("raw-again");
            yield return ClickUi("rail-material");
            yield return Wait(0.3f);
            Check(Again() == null, "antes da primeira encomenda não há nada para repetir");
            yield return ClickUi("raw-Ferro");
            yield return ClickUi("raw-Cubo");
            yield return ClickUi("raw-order");
            yield return Wait(0.5f);
            int bill = Balance.RawTotal(iron, 12);
            Check(g.Money == 1500 - bill && Again() != null && Again().enabledSelf && Again().Query<Label>().ToList().Exists(l => l.text.Contains(Ui.Euro(bill))), "depois aparece o botão de repetir, com o preço");
            yield return ClickUi("raw-Areia");
            yield return ClickUi("amount-more");
            yield return Wait(0.3f);
            Shot("repetir");
            yield return Wait(0.2f);
            yield return ClickUi("raw-again");
            yield return Wait(0.5f);
            Check(g.Money == 1500 - 2 * bill && g.warehouse.Outside(iron) == 24 && g.hud.Picked == iron, "repetir encomenda o mesmo outra vez, seja qual for o material que se está a ver");
            yield return ClickUi("raw-again");
            yield return ClickUi("raw-again");
            yield return Wait(0.5f);
            Check(g.warehouse.Outside(iron) == 48 && !Again().enabledSelf && Root.Q<Label>("raw-again-no") == null, "sem lugar no pátio não repete");
            yield return ClickUi("raw-Areia");
            yield return Wait(0.3f);
            Check(Root.Q<Label>("raw-again-no") != null && Root.Q<Label>("raw-again-no").text.StartsWith("Pátio cheio"), "e diz porquê");
            Shot("repetir_cheio");
            yield return Wait(0.2f);

            yield return ClickUi("rail-upgrades");
            yield return Wait(0.4f);
            Check(!Root.Q<Button>("upgrade-restock").enabledSelf && !g.Restock, "com menos de 2 000 € a melhoria não se compra");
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
            g.hud.ShowCard(null);
            Shot("minimo_janela");
            yield return Wait(0.2f);
            yield return ClickUi("window-close");
            g.hud.ShowCard(rack);
            yield return Wait(0.4f);
            yield return ClickUi("least-12");
            yield return Wait(0.4f);
            Check(rack.least == 12 && Root.Q<Button>("least-12").ClassListContains("on"), "o mínimo escolhe-se no cartão da estante");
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
            yield return ClickUi("add-machine");
            yield return Wait(0.3f);
            yield return ClickUi("tab-5");
            yield return Wait(1);
            Shot("frota_adicionar");
            yield return Wait(0.2f);
            for (int type = Forklift.Small; type < Forklift.Types; type++)
            {
                var add = Root.Q("forklift-add-" + type);
                add?.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(add);
                yield return Wait(0.1f);
                yield return ClickUi("forklift-add-" + type);
                yield return Wait(0.1f);
            }
            Check(w.trucks.Count == 8 && g.Money >= cash, $"junta-se uma de cada tipo, de graça ({w.trucks.Count} empilhadoras)");
            yield return ClickUi("window-close");
            yield return Wait(1);
            Shot("frota_fabrica");
            yield return Wait(0.2f);
            yield return ClickUi("rail-machines");
            yield return Wait(0.2f);
            yield return ClickUi("tab-4");
            yield return Wait(0.5f);
            Shot("frota_lista");
            yield return Wait(0.2f);
            for (int who = 2; who < 8; who++)
            {
                var f = w.trucks[who];
                yield return ClickUi("rail-machines");
                if (g.hud.Opened != Hud.Window.Placed) yield return ClickUi("rail-machines");
                yield return Wait(0.1f);
                yield return ClickUi("tab-4");
                yield return Wait(0.2f);
                var b = Root.Q("forklift-drive-" + who);
                b?.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(b);
                yield return Wait(0.1f);
                yield return ClickUi("forklift-drive-" + who);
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
            yield return ClickUi("rail-machines");
            if (g.hud.Opened != Hud.Window.Placed) yield return ClickUi("rail-machines");
            yield return Wait(0.1f);
            yield return ClickUi("tab-4");
            yield return Wait(0.2f);
            yield return ClickUi("forklift-remove-1");
            yield return Wait(0.2f);
            Check(w.trucks.Count == 7 && !w.trucks.Exists(f => f.type == 1), "o caixote tira uma");
            yield return ClickUi("window-close");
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
            g.build.SetMode(BuildMode.Select);
            yield return Click(ScreenOf(d.cells[4], BeltPath.Top));
            yield return Wait(0.4f);
            Shot("cartao_entrada");
            yield return Wait(0.2f);
            yield return ClickUi("entry-other");
            yield return Wait(0.4f);
            Check(g.hud.Opened == Hud.Window.Entry, "\"Outro...\" abre as definições da entrada");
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
            yield return ClickUi("rail-machines");
            yield return Wait(0.2f);
            yield return ClickUi("tab-7");
            yield return Wait(0.5f);
            Shot("entradas");
            yield return Wait(0.2f);
            yield return ClickUi("window-close");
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
                Check(g.hud.Opened == Hud.Window.Entry && !g.dock.Stopped, $"o ecrã abre as definições, {at}");
                yield return ClickUi("window-close");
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

            // 1. Linha de exemplo
            yield return ClickUi("help-example");
            Check(g.grid.entities.Exists(e => e is Machine), "a linha de exemplo coloca uma máquina");
            g.simSpeed = 4;
            yield return Until(() => g.Delivered >= 2, 60);
            Shot("linha_de_exemplo");
            yield return Until(() => g.Delivered >= 6, 60);
            Check(g.Delivered >= 6 && g.Wrong == 0, $"a primeira encomenda fica completa ({g.Delivered} certas, {g.Wrong} erradas)");
            if (part == "armazem")
            {
                yield return StoreClicks();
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
            if (part == "repor")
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
            Check(g.orders.Current.title == "Vidro de janela", "segue-se a encomenda de vidro");
            g.RemoveEntity(g.grid[new Vector2Int(9, 7)]);
            yield return Choose("Areia", null);
            Check(g.warehouse.Wanted == RawKind.Sand, "escolher Areia e Usar na linha muda a matéria-prima");
            // Encomenda e põe a estante à mão, com o rato.
            int owned = g.Money, spentRaw = 0, sandDue = Balance.RawTotal(RawKind.Sand, 12);
            Check(sandDue == 34 && Root.Q<Button>("raw-order").Query<Label>().ToList().Exists(l => l.text.Contains(Ui.Euro(sandDue))) && Root.Q<Label>("raw-price").text.Contains("5%"), "o preço, o desconto e o total veem-se antes de encomendar");
            Check(!Root.Q<Button>("raw-order").enabledSelf && Root.Q<Label>(className: "raw-note").text.StartsWith("Falta uma estante"), "sem estante de areia ainda não se pode encomendar");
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
            yield return Until(() => Root.Q<Button>("raw-order").enabledSelf, 40);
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
            Check(g.orders.Current.title == "Cunha de ferro", "segue-se a encomenda de ferro");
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
            while (g.orders.Current.title != "Rampa") g.orders.Skip();

            // 2. Desenhar a máquina de corte diagonal
            yield return NewDesign();
            yield return Wait(0.8f);
            Check(g.workshop.IsOpen, "a Oficina abre");
            yield return ClickUi("tool-Lamina");
            yield return Wait(0.2f);
            Check(g.workshop.Draft.steps.Count == 1, "juntar a lâmina cria um passo");
            Shot("oficina_lamina");
            yield return Wait(0.2f);

            var aim = Root.Q("handle-aim");
            yield return MoveTo(ScreenOf(aim));
            yield return Press(true);
            yield return MoveTo(at + new Vector2(150, -90), 20);
            yield return Press(false);
            var s = g.workshop.Draft.steps[0];
            Check(s.tilt > 5, $"arrastar a pega azul inclina a lâmina ({s.tilt:0}°, direção {s.yaw:0}°)");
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
            Check(Root.Query<Label>(className: "match").First().ClassListContains("good"), "a Oficina diz que a peça serve para a encomenda");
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
            var card = Root.Query<Button>(className: "machine").Where(b => b.Q<Label>(className: "card-name").text == "Corte diagonal").First();
            yield return Click(ScreenOf(card.Q<Label>(className: "card-name")));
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

            // 4. Divisor e tapetes em curva
            g.orders.Skip();
            g.simSpeed = 1;
            yield return ClickUi("mode-belt");
            yield return DragCells(new Vector2Int(4, 7), new Vector2Int(4, 3), new Vector2Int(14, 3), new Vector2Int(14, 7));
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
                yield return ClickUi("card-close");
                Check(g.hud.Shown == null, "o X fecha o cartão");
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
            Check(Root.Q("menu-new-yes").resolvedStyle.display != DisplayStyle.None && Root.Q("menu-new-yes").worldBound.height < 1, "começar do zero não está logo à vista");
            yield return ClickUi("menu-new");
            yield return Wait(0.1f);
            Check(Root.Q("menu-new-yes").worldBound.height > 10 && Root.Q("menu-save").worldBound.height < 1, "começar uma fábrica nova pede confirmação");
            Shot("menu_nova");
            yield return Wait(0.2f);
            yield return ClickUi("menu-new-no");
            yield return Wait(0.1f);
            Check(Game.I == g && g.grid.entities.Count > 2 && Root.Q("menu-save").worldBound.height > 10, "cancelar deixa tudo como estava");
            yield return ClickUi("menu-reflections");
            yield return Wait(0.1f);
            Check(!g.Reflections && !g.floors.Reflecting, "o Menu desliga os reflexos");
            yield return ClickUi("menu-reflections");
            yield return Wait(0.1f);
            Check(g.Reflections && g.floors.Reflecting, "e volta a ligá-los");
            yield return ClickUi("menu-wall-2");
            yield return Wait(0.1f);
            Check(Hangar.Kind == 2 && FactoryData.From(g).wall == 2 && Root.Q("menu-wall-2").ClassListContains("on"), "o Menu troca as paredes e a escolha guarda-se");
            Shot("menu_paredes");
            yield return Wait(0.2f);
            g.hud.ShowMenu(false);
            g.simSpeed = 1;

            // 5. Editar uma máquina já colocada, com várias ferramentas
            yield return Windows();
            yield return Click(ScreenOf(new Vector2Int(9, 7), BeltPath.Top));
            yield return Wait(0.4f);
            Check(g.hud.Shown == g.grid[C(9, 7)] && g.hud.Shown != null, "clicar numa máquina abre o cartão dela");
            Shot("cartao_maquina");
            yield return Wait(0.2f);
            yield return ClickUi("card-edit");
            yield return Wait(0.8f);
            Check(g.workshop.IsOpen && g.workshop.Draft.name == "Corte diagonal", "Editar abre o desenho da máquina");
            foreach (var t in new[] { "Broca", "Rotador", "Prensa", "Tinta" }) { yield return ClickUi("tool-" + t); yield return Wait(0.15f); Shot("ferramenta_" + t); yield return Wait(0.15f); }
            Check(g.workshop.Draft.steps.Count == 5, "a máquina aceita cinco passos");
            g.workshop.StartTest();
            for (int i = 0; i < 4; i++) { yield return Wait(0.95f); Shot("teste_varios_passos"); }
            yield return Wait(0.3f);
            yield return ClickUi("ws-save");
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
            yield return ClickUi("tool-Tinta");
            yield return Wait(0.2f);
            Check(Root.Query<Label>(className: "match").First().ClassListContains("good"), "o torno e a tinta fazem a bola pedida");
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
            yield return ClickUi("tool-Torno");
            yield return ClickText("Varão");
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
            Check(Root.Query<Label>(className: "match").First().ClassListContains("good"), "o perfil traçado com o rato faz o peão pedido (" + string.Join(" ", g.workshop.Draft.steps[0].Radii) + ")");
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
            yield return ClickText("Oco");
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
            Check(Root.Query<Label>(className: "match").First().ClassListContains("good"), "o molde desenhado com o rato faz a jarra pedida (" + string.Join(" ", mold.Radii) + ")");
            Shot("forno_jarra");
            yield return Wait(0.2f);
            g.workshop.StartTest();
            yield return Wait(1.3f);
            Shot("forno_teste");
            yield return Wait(0.9f);
            Shot("forno_teste");
            yield return Wait(0.3f);
            yield return ClickUi("tool-Broca");
            yield return Wait(0.3f);
            Check(!g.workshop.Draft.IsFurnace && g.workshop.Draft.steps.Count == 1, "escolher a Broca troca o forno pelo braço robô");
            yield return ClickText("Vidro: Forno de placas");
            yield return Wait(0.2f);
            yield return ClickUi("kind-furnace");
            Check(g.workshop.Draft.IsFurnace && g.workshop.Draft.steps[0].hollow, "o Molde volta ao forno como estava");
            yield return ClickUi("tool-Tinta");
            Check(g.workshop.Draft.steps.Count == 2, "e o braço guarda a broca que já tinha");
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
            Check(!Root.Q<Button>("space-pay").enabledSelf && Root.Q<Label>(className: "space-count").text.Contains("encostar"), "uma área solta não se compra, e diz porquê");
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
