using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
        static string folder;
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
            Directory.CreateDirectory(folder);
            foreach (var f in Directory.GetFiles(folder, "maquinas.json*")) File.Delete(f);
            Game.saveFolder = folder;
            // O ensaio continua mesmo que se use o computador para outra coisa.
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            DontDestroyOnLoad(new GameObject("AutoTest").AddComponent<AutoTest>().gameObject);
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

        void Shot(string name) => ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{++shots:00}_{name}.png"));

        // ---------- Rato simulado ----------

        void Send(Vector2 p)
        {
            // O Windows volta a ligar o rato verdadeiro quando a janela ganha o foco.
            foreach (var d in InputSystem.devices) if (d is Mouse && d != mouse && d.enabled) InputSystem.DisableDevice(d);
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

        static Vector2 ScreenOf(Vector2Int cell, float y = 0) => Game.I.rig.cam.WorldToScreenPoint(FactoryGrid.World(cell) + Vector3.up * y);

        IEnumerator ClickUi(string name)
        {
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
            yield return ClickUi("open-workshop");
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
            g.SetRaw(RawForm.Varão);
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
            Check(g.Delivered >= d0 + 2, $"os foguetões montados são aceites ({g.Delivered - d0} certos, {g.Wrong - w0} errados)");

            // A mesma linha com outras formas: um cilindro furado e um pino fino, numa máquina acabada de criar.
            foreach (var e in g.grid.entities.ToArray()) g.RemoveEntity(e);
            g.SetRaw(RawForm.Cubo);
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
            yield return ClickUi("open-workshop");
            yield return Wait(0.8f);
            var j = g.workshop.Draft.steps[0];
            j.turn = g.orders.Current.join.turn;
            yield return ClickText(g.orders.Current.join.fixing.ToString());
            yield return Wait(0.2f);
            Check(Serves, "a montagem faz a encomenda sem escolher peças: " + title);
            Shot("juntar_" + name);
            yield return Wait(0.2f);
            yield return FilmTest("juntar_" + name, 12, 0.42f);
            yield return ClickText("Sair sem guardar");
            yield return Wait(0.4f);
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
            // 1b. Vidro: areia no tapete e um forno no lugar da máquina
            Check(g.orders.Current.title == "Vidro de janela", "segue-se a encomenda de vidro");
            g.RemoveEntity(g.grid[new Vector2Int(9, 7)]);
            yield return ClickUi("raw-Areia");
            Check(g.forklift.Wanted == RawKind.Sand, "o botão Areia muda a matéria-prima");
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
            yield return ClickUi("raw-Ferro");
            yield return ClickUi("raw-Cubo");
            Check(g.forklift.Wanted == new RawKind(RawForm.Cubo, Substance.Ferro), "os botões escolhem um cubo de ferro");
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
            yield return ClickUi("raw-Madeira");
            while (g.orders.Current.project == null) g.orders.Skip();
            Check(g.orders.Current.project == "Foguetão", "seguem-se as peças do foguetão");
            yield return JoinParts();
            while (g.orders.Current.title != "Rampa") g.orders.Skip();

            // 2. Desenhar a máquina de corte diagonal
            yield return ClickUi("open-workshop");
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

            // 5. Editar uma máquina já colocada, com várias ferramentas
            yield return Click(ScreenOf(new Vector2Int(9, 7), BeltPath.Top));
            yield return Wait(0.8f);
            Check(g.workshop.IsOpen && g.workshop.Draft.name == "Corte diagonal", "clicar numa máquina abre o seu desenho");
            foreach (var t in new[] { "Broca", "Rotador", "Prensa", "Tinta" }) { yield return ClickUi("tool-" + t); yield return Wait(0.15f); Shot("ferramenta_" + t); yield return Wait(0.15f); }
            Check(g.workshop.Draft.steps.Count == 5, "a máquina aceita cinco passos");
            g.workshop.StartTest();
            for (int i = 0; i < 4; i++) { yield return Wait(0.95f); Shot("teste_varios_passos"); }
            yield return Wait(0.3f);
            yield return ClickUi("ws-save");
            yield return Wait(0.5f);
            Check((g.grid[new Vector2Int(9, 7)] as Machine)?.bp.steps.Count == 5, "guardar atualiza a máquina que já estava na linha");

            // 6. Torno
            yield return JoinOrder("Cruz de ferro", "cruz");
            while (g.orders.Current.title != "Bola vermelha") g.orders.Skip();
            yield return ClickUi("open-workshop");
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
            yield return ClickText("Sair sem guardar");
            yield return Wait(0.4f);

            while (g.orders.Current.title != "Peão de xadrez") g.orders.Skip();
            yield return ClickUi("open-workshop");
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
            yield return ClickText("Sair sem guardar");
            yield return Wait(0.4f);

            yield return JoinOrder("Roda com eixo", "eixo");

            // 7. Desenhar um forno à mão
            while (g.orders.Current.title != "Jarra") g.orders.Skip();
            yield return ClickUi("open-workshop");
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
            yield return ClickUi("kind-robot");
            yield return Wait(0.3f);
            Check(!g.workshop.Draft.IsFurnace && Root.Q("tool-Lamina").worldBound.width > 1, "o botão Braço robô volta às ferramentas");
            yield return ClickText("Vidro: Forno de placas");
            yield return ClickUi("tool-Broca");
            yield return Wait(0.2f);
            Shot("furar_vidro");
            yield return Wait(0.2f);
            yield return ClickText("Sair sem guardar");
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

            // 7. Aumentar o armazém
            g.build.SetMode(BuildMode.Select);
            yield return ClickUi("menu-open");
            yield return Wait(0.3f);
            Root.Q<IntegerField>("size-width").value = 40;
            Root.Q<IntegerField>("size-length").value = 24;
            yield return Wait(0.2f);
            Shot("menu");
            yield return Wait(0.3f);
            yield return ClickUi("size-apply");
            yield return Wait(1.5f);
            Check(FactoryGrid.Width == 40 && FactoryGrid.Height == 24 && Delivery.In.x == 38 && !g.hud.MenuOpen, "o menu muda o tamanho do armazém e fecha-se");
            Shot("armazem_40x24");
            g.simSpeed = 4;
            int got = g.Delivered + g.Wrong;
            yield return Until(() => g.Delivered + g.Wrong >= got + 4, 30);
            Check(g.Delivered + g.Wrong >= got + 4, "a linha continua a chegar à entrega");
            Shot("armazem_a_andar");
            yield return Wait(0.3f);
            yield return ClickUi("menu-open");
            yield return Wait(0.3f);
            Root.Q<IntegerField>("size-width").value = 100;
            Root.Q<IntegerField>("size-length").value = 100;
            yield return ClickUi("size-apply");
            yield return Wait(1.5f);
            Shot("armazem_100x100");
            yield return Wait(0.3f);
            log.Add($"Imagens por segundo: {1 / Time.smoothDeltaTime:0}");
            log.Add(failures == 0 ? "TUDO CERTO" : failures + " PROBLEMAS");
            File.WriteAllLines(Path.Combine(folder, "resultado.txt"), log);
            Application.Quit(failures == 0 ? 0 : 1);
        }
    }
}
