using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Mostruário à parte, só com tapetes. Cada variante anda em circuito fechado, com peças em cima,
    /// para se ver a direito e em curva sem montar nada na fábrica. Os cantos de 90° das fábricas têm
    /// uma fila própria: cada circuito vira nos quatro cantos com o mesmo mecanismo e as peças esperam a vez.
    /// </summary>
    public sealed class Showroom
    {
        public static readonly Vector3 Stage = new Vector3(0, 0, -400);
        const int Wide = 5, Columns = 4;
        const float StepX = 6.8f, StepZ = 4.6f, Near = 9, Far = 38;
        /// <summary>Distância mínima entre os meios de duas peças seguidas, em células.</summary>
        const float Gap = 0.85f;
        static readonly float[] Speeds = { 0, 0.4f, 1.6f };
        static readonly string[] SpeedNames = { "Parado", "Devagar", "Normal" };
        /// <summary>Onde começam as peças nos circuitos com cantos: em tapete a direito, longe dos mecanismos.</summary>
        static readonly float[] CornerStarts = { 1.2f, 2.5f, 6.5f };

        sealed class Loop
        {
            public string name, about;
            public ConveyorKind kind;
            /// <summary>Curva = o próprio tapete faz as curvas.</summary>
            public CornerKind corner;
            public int row, col, inRow;
            /// <summary>Meio da primeira célula, a contar do meio do palco.</summary>
            public Vector3 origin;
            public Material surface;
            /// <summary>O tapete simples é um só modelo, com as pontas encostadas uma à outra.</summary>
            public RealBelt real;
            public readonly List<Spinner> spin = new List<Spinner>();
            public readonly List<PartItem> items = new List<PartItem>();
            /// <summary>Onde vai cada peça: número da célula mais o caminho andado nela (0 a 1).</summary>
            public readonly List<float> at = new List<float>();
            /// <summary>Mecanismo de cada célula, ou null onde o tapete vai a direito ou faz a curva.</summary>
            public CornerDevice[] devices;
            /// <summary>Peça que está em cada mecanismo, ou -1.</summary>
            public int[] inside;
            public Label tag;
            public Vector3 Centre => origin + new Vector3((Wide - 1) * 0.5f, 0, 0.5f);
        }

        /// <summary>Circuito de 5 por 2 células: seis a direito e quatro curvas.</summary>
        static readonly (int x, int z, int a, int b)[] Ring = MakeRing();

        static (int, int, int, int)[] MakeRing()
        {
            var l = new List<(int, int, int, int)> { (0, 0, 2, 1) };
            for (int x = 1; x < Wide - 1; x++) l.Add((x, 0, 1, 1));
            l.Add((Wide - 1, 0, 1, 0));
            l.Add((Wide - 1, 1, 0, 3));
            for (int x = Wide - 2; x >= 1; x--) l.Add((x, 1, 3, 3));
            l.Add((0, 1, 3, 2));
            return l.ToArray();
        }

        readonly Game game;
        readonly List<Loop> loops = new List<Loop>();
        readonly List<Button> picks = new List<Button>(), speedButtons = new List<Button>();
        readonly int rows;
        Transform stage;
        VisualElement root, ui, tags;
        Button all, partsButton;
        Label title, about;
        float scroll;
        int speed = 2;
        bool parts = true;

        public bool IsOpen { get; private set; }
        /// <summary>Variante que se está a ver de perto, ou -1 com todas à vista.</summary>
        public int Selected { get; private set; } = -1;

        public Showroom(Game game)
        {
            this.game = game;
            int belts = Conveyor.Names.Length, corners = Corner.Shown.Length;
            for (int i = 0; i < belts; i++)
                loops.Add(new Loop
                {
                    name = Conveyor.Names[i], about = Conveyor.About[i], kind = (ConveyorKind)i, corner = CornerKind.Curva,
                    row = i / Columns, col = i % Columns, inRow = Mathf.Min(Columns, belts - i / Columns * Columns)
                });
            int first = (belts + Columns - 1) / Columns;
            for (int j = 0; j < corners; j++)
                loops.Add(new Loop
                {
                    name = Corner.Names[j], about = Corner.About[j], kind = Corner.Belt[j], corner = Corner.Shown[j],
                    row = first + j / Columns, col = j % Columns, inRow = Mathf.Min(Columns, corners - j / Columns * Columns)
                });
            rows = loops[loops.Count - 1].row + 1;
        }

        // ---------- Palco ----------

        void BuildStage()
        {
            stage = new GameObject("Mostruário de tapetes").transform;
            stage.position = Stage;
            var shapes = Samples();
            var marks = new Kit();
            foreach (var l in loops)
            {
                l.origin = new Vector3((l.col - (l.inRow - 1) * 0.5f) * StepX - (Wide - 1) * 0.5f, 0, ((rows - 1) * 0.5f - l.row) * StepZ - 0.5f);
                string mat = Conveyor.SurfaceMaterial(l.kind);
                if (mat != null) l.surface = Mats.Copy(mat);
                var root = new GameObject(l.name).transform;
                root.SetParent(stage, false);
                root.localPosition = l.origin;
                if (RealBelt.Has(l.kind) && l.corner == CornerKind.Curva)
                {
                    var cells = new List<(Vector3, int, int)>();
                    for (int n = 0; n < Ring.Length; n++) { var c = Ring[(n + 8) % Ring.Length]; cells.Add((new Vector3(c.x, 0, c.z), c.a, c.b)); }
                    l.real = new RealBelt(cells, root, false, false, false, l.kind);
                }
                l.devices = new CornerDevice[Ring.Length];
                l.inside = new int[Ring.Length];
                for (int n = 0; n < Ring.Length; n++)
                {
                    var c = Ring[n];
                    var cell = new GameObject("Célula").transform;
                    cell.SetParent(root, false);
                    cell.localPosition = new Vector3(c.x, 0, c.z);
                    l.inside[n] = -1;
                    if (c.a != c.b && l.corner != CornerKind.Curva) l.devices[n] = CornerDevice.Make(l.corner, c.a, c.b, cell, l.surface);
                    else if (l.real == null) Conveyor.Build(l.kind, c.a, c.b, cell, l.surface, l.spin);
                }
                for (int n = 0; n < shapes.Length; n++)
                {
                    l.items.Add(new PartItem(shapes[n], root));
                    l.at.Add(l.corner == CornerKind.Curva ? (n + 0.15f) * Ring.Length / shapes.Length : CornerStarts[n % CornerStarts.Length]);
                }
                Bay(marks, l.Centre);
            }
            Floor(stage, Columns * StepX + 1.2f, rows * StepZ + 1.2f, marks);
            marks.Build("Marcas", stage);
        }

        /// <summary>Um bocado de madeira, um de ferro e um de vidro, para se ver cada material em cada tapete.</summary>
        internal static PartShape[] Samples()
        {
            var jar = new ToolStep { type = ToolType.Molde, profile = TurnProfile.Cilindro, size = new Vector3(0.6f, 0.7f, 0.6f), hollow = true };
            return new[]
            {
                PartShape.Raw(RawForm.Cubo),
                PartShape.Raw(new RawKind(RawForm.Cilindro, Substance.Ferro)),
                Processor.Apply(PartShape.Raw(RawKind.Sand), jar).main
            };
        }

        /// <summary>Lugar de cada variante, pintado no chão.</summary>
        static void Bay(Kit k, Vector3 c)
        {
            float w = Wide * 0.5f + 0.75f, d = 1.75f;
            const float y = 0.005f, line = 0.07f;
            foreach (int s in new[] { -1, 1 })
            {
                k.Box(c + new Vector3(0, y, s * d), new Vector3(w * 2 + line, 0.008f, line), Pal.Yellow);
                k.Box(c + new Vector3(s * w, y, 0), new Vector3(line, 0.008f, d * 2 + line), Pal.Yellow);
            }
        }

        /// <summary>O mesmo cimento da fábrica, para as cores se verem como no jogo.</summary>
        internal static void Floor(Transform stage, float width, float depth, Kit k)
        {
            float x = width * 0.5f, z = depth * 0.5f;
            var m = new Mesh { name = "Chão do mostruário" };
            m.SetVertices(new[] { new Vector3(-x, 0, -z), new Vector3(-x, 0, z), new Vector3(x, 0, z), new Vector3(x, 0, -z) });
            m.SetNormals(new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            m.SetUVs(0, new[] { new Vector2(-x, -z) / 8, new Vector2(-x, z) / 8, new Vector2(x, z) / 8, new Vector2(x, -z) / 8 });
            var t = new Vector4(1, 0, 0, -1);
            m.SetTangents(new[] { t, t, t, t });
            m.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            Kit.Show("Chão", stage, m, Mats.Floor);
            k.Box(new Vector3(0, -0.26f, 0), new Vector3(width + 0.5f, 0.5f, depth + 0.5f), Pal.ConcreteDark);
        }

        // ---------- Abrir e fechar ----------

        public void Open()
        {
            bool first = stage == null;
            if (first) BuildStage();
            IsOpen = true;
            stage.gameObject.SetActive(true);
            ui.style.display = DisplayStyle.Flex;
            game.rig.EnterShowroom(Stage, new Vector3(Columns * StepX * 0.5f, 0, rows * StepZ * 0.5f));
            if (first) game.rig.ShowFrom(Overview, Far, -24, 40);
            Focus(Selected);
            ShowSpeed();
        }

        public void Close()
        {
            IsOpen = false;
            ui.style.display = DisplayStyle.None;
            if (stage) stage.gameObject.SetActive(false);
        }

        /// <summary>Um pouco para a esquerda do meio, porque o painel tapa esse lado do ecrã.</summary>
        static Vector3 Overview => Stage + new Vector3(-2.4f, 0, -0.6f);

        /// <summary>Vê uma variante de perto, ou todas com -1.</summary>
        public void Focus(int i)
        {
            Selected = i;
            if (i < 0) game.rig.ShowAt(Overview, Far);
            else game.rig.ShowAt(Stage + loops[i].Centre + new Vector3(-0.8f, 0.35f, 0), Near);
            all.EnableInClassList("on", i < 0);
            for (int n = 0; n < picks.Count; n++) picks[n].EnableInClassList("on", n == i);
            title.text = i < 0 ? "Todos os tapetes" : loops[i].name;
            about.text = i < 0 ? "Escolhe um à esquerda para o ver de perto. O botão direito roda a câmara, a roda do rato aproxima e WASD move."
                : loops[i].about;
            tags.style.display = i < 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Sítio no mundo de uma célula do circuito de uma variante.</summary>
        public Vector3 CellAt(int loop, int cell) => Stage + loops[loop].origin + new Vector3(Ring[cell].x, 0, Ring[cell].z);

        public void SetSpeed(int i)
        {
            speed = Mathf.Clamp(i, 0, Speeds.Length - 1);
            ShowSpeed();
        }

        void ShowSpeed()
        {
            for (int n = 0; n < speedButtons.Count; n++) speedButtons[n].EnableInClassList("on", n == speed);
        }

        void ToggleParts()
        {
            parts = !parts;
            partsButton.text = parts ? "Tirar as peças" : "Pôr as peças";
            foreach (var l in loops) foreach (var p in l.items) p.t.gameObject.SetActive(parts);
        }

        // ---------- Andamento ----------

        public void Tick(float dt)
        {
            float move = Speeds[speed] * dt;
            // Tempo dos mecanismos: à velocidade normal é o tempo real; parado não mexe.
            float time = dt * Speeds[speed] / Speeds[Speeds.Length - 1];
            scroll = Mathf.Repeat(scroll + move, 1);
            foreach (var l in loops)
            {
                if (l.surface) l.surface.SetTextureOffset("_BaseMap", new Vector2(0, -scroll));
                l.real?.Move(move);
                foreach (var s in l.spin)
                {
                    s.angle = Mathf.Repeat(s.angle + move * s.degrees, 360);
                    s.t.localRotation = s.rest * Quaternion.AngleAxis(s.angle, Vector3.right);
                }
                if (l.corner == CornerKind.Curva) GoRound(l, move);
                else ThroughCorners(l, move, time);
                if (Selected < 0 && l.tag.panel != null)
                {
                    Vector2 at = RuntimePanelUtils.CameraTransformWorldToPanel(l.tag.panel, Stage + l.Centre + Vector3.up * 1.5f, game.rig.cam);
                    l.tag.style.left = at.x;
                    l.tag.style.top = at.y;
                }
            }
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (!Game.BeltsOnly && kb != null && kb.escapeKey.wasPressedThisFrame) game.CloseShowroom();
        }

        /// <summary>Tapete que faz as curvas sozinho: as peças nunca param.</summary>
        static void GoRound(Loop l, float move)
        {
            for (int i = 0; i < l.items.Count; i++)
            {
                float at = l.at[i] = Mathf.Repeat(l.at[i] + move, Ring.Length);
                Place(l, i, at);
            }
        }

        /// <summary>
        /// Circuito com mecanismos nos cantos. Só entra uma peça de cada vez em cada mecanismo, e só quando
        /// ele voltou à posição de receber; a peça só sai quando há lugar à frente. As outras esperam no tapete.
        /// </summary>
        static void ThroughCorners(Loop l, float move, float time)
        {
            int n = l.items.Count, len = Ring.Length;
            for (int i = 0; i < n; i++)
            {
                float at = l.at[i];
                int cell = Mathf.Min((int)at, len - 1), next = (cell + 1) % len;
                float t = at - cell;
                var dev = l.devices[cell];
                if (dev == null)
                {
                    float room = n > 1 ? Mathf.Repeat(l.at[(i + 1) % n] - at, len) : len;
                    t += Mathf.Min(move, Mathf.Max(0, room - Gap));
                    if (t < 1) at = cell + t;
                    else if (l.devices[next] == null) at = next + (t - 1);
                    else if (l.inside[next] < 0 && l.devices[next].Ready) { l.inside[next] = i; at = next; }
                    else at = cell + 0.9999f;
                }
                else
                {
                    float p = t + time / dev.Duration;
                    if (t <= dev.Handoff && p > dev.Handoff && !Free(l, next, i)) p = dev.Handoff;
                    if (p < 1) at = cell + p;
                    else
                    {
                        l.inside[cell] = -1;
                        if (l.devices[next] != null) l.inside[next] = i;
                        at = next;
                    }
                }
                l.at[i] = Mathf.Repeat(at, len);
            }

            for (int d = 0; d < len; d++)
            {
                var dev = l.devices[d];
                if (dev == null) continue;
                int who = l.inside[d];
                float p = who >= 0 ? l.at[who] - d : -1;
                if (who < 0)
                    for (int i = 0; i < n; i++)
                        if (Mathf.Repeat(d - l.at[i], len) < 0.6f) who = i;
                Half(l, Mathf.Max(who, 0), out float along, out float across);
                dev.Animate(time, who >= 0, p, along, across);
            }

            for (int i = 0; i < n; i++) Place(l, i, l.at[i]);
        }

        /// <summary>A célula a seguir tem lugar para a peça i entrar?</summary>
        static bool Free(Loop l, int next, int i)
        {
            var d = l.devices[next];
            if (d != null) return l.inside[next] < 0 && d.Ready;
            int n = l.items.Count;
            return n < 2 || Mathf.Repeat(l.at[(i + 1) % n] - next, Ring.Length) >= Gap;
        }

        /// <summary>Meia peça no sentido em que anda e de lado.</summary>
        static void Half(Loop l, int i, out float along, out float across)
        {
            var size = l.items[i].Shape.size * (0.5f * PartItem.Scale);
            along = size.z;
            across = size.x;
        }

        static void Place(Loop l, int i, float at)
        {
            int cell = Mathf.Min((int)at, Ring.Length - 1);
            var c = Ring[cell];
            var item = l.items[i];
            Vector3 p;
            Quaternion q;
            var dev = l.devices == null ? null : l.devices[cell];
            if (dev != null && l.inside[cell] == i)
            {
                Half(l, i, out float along, out float across);
                dev.Pose(at - cell, along, across, out p, out q);
            }
            else BeltPath.Eval(c.a, c.b, at - cell, false, out p, out q);
            item.t.localPosition = new Vector3(c.x, BeltPath.Top + item.HalfHeight, c.z) + p;
            item.t.localRotation = q;
        }

        /// <summary>O rato está por cima de um painel? Só é preciso quando o mostruário abre sem a fábrica.</summary>
        public bool PointerOverUi()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (root.panel == null || mouse == null) return false;
            Vector2 m = mouse.position.ReadValue();
            var hit = root.panel.Pick(RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(m.x, Screen.height - m.y)));
            return hit != null && hit != root && hit != root.panel.visualTree;
        }

        // ---------- Interface ----------

        public void BuildUi(VisualElement root)
        {
            this.root = root;
            ui = Ui.Box("showroom");
            ui.style.display = DisplayStyle.None;
            root.Insert(0, ui);
            tags = Ui.Box("layer");
            ui.Add(tags);

            var left = Ui.Box("panel", "sr-left");
            left.Add(Ui.Text("Tapetes", "title"));
            left.Add(Ui.Text("Cada variante anda em circuito, a direito e em curva, com peças de madeira, ferro e vidro.", "muted", "wrap"));
            all = Ui.Button("Ver todos", () => Focus(-1));
            all.name = "sr-all";
            left.Add(all);
            for (int i = 0; i < loops.Count; i++)
            {
                var l = loops[i];
                if (i > 0 && l.corner != CornerKind.Curva && loops[i - 1].corner == CornerKind.Curva)
                    left.Add(Ui.Text("Cantos de 90°", "section"));
                int n = i;
                var b = Ui.Button(l.name, () => Focus(n));
                b.name = "sr-" + i;
                picks.Add(b);
                left.Add(b);
                l.tag = Ui.Text(l.name, "sr-tag");
                tags.Add(l.tag);
            }
            left.Add(Ui.Text("Velocidade", "section"));
            var row = Ui.Box("row", "segment");
            for (int i = 0; i < Speeds.Length; i++)
            {
                int n = i;
                var b = Ui.Button(SpeedNames[i], () => SetSpeed(n), "small");
                b.name = "sr-speed-" + i;
                speedButtons.Add(b);
                row.Add(b);
            }
            left.Add(row);
            left.Add(Ui.Text("Peças", "section"));
            partsButton = Ui.Button("Tirar as peças", ToggleParts);
            partsButton.name = "sr-parts";
            left.Add(partsButton);
            var back = Ui.Button(Game.BeltsOnly ? "Sair" : "Voltar à fábrica", game.CloseShowroom, "primary");
            back.name = "sr-back";
            left.Add(back);
            ui.Add(left);

            var info = Ui.Box("panel", "sr-info");
            title = Ui.Text("", "title");
            about = Ui.Text("", "muted", "wrap");
            info.Add(title);
            info.Add(about);
            ui.Add(info);
        }
    }
}
