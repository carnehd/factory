using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Zona de testes dos elevadores de peças, sem o resto da fábrica: um edifício cortado ao meio, com um tapete a
    /// chegar e outro a sair em cada nível. Escolhe-se o tipo de elevador, quantos níveis há e para onde vai o que
    /// entra em cada um.
    /// </summary>
    public sealed class LiftBench
    {
        public static readonly Vector3 Stage = new Vector3(0, 0, -800);
        const float T = BeltPath.Top, H = Lift.LevelHeight, Run = 1.6f;
        /// <summary>Células de tapete de cada lado do elevador.</summary>
        const int Cells = 4;
        /// <summary>Entre os meios de duas peças seguidas à entrada, e o que tem de estar livre à saída.</summary>
        const float Spacing = 1.2f;
        const int Everything = -1, Cabin = -2;
        static readonly float[] Speeds = { 0, 0.25f, 1 };
        static readonly string[] SpeedNames = { "Parado", "Devagar", "Normal" };
        static readonly int[] Sides = { -1, 1 };
        /// <summary>Segundos que contam para o ritmo mostrado no painel.</summary>
        const float Window = 30;

        sealed class Level
        {
            /// <summary>Destino do que entra aqui, ou -1 com a entrada fechada.</summary>
            public int to;
            /// <summary>Destino da peça que está a passar para a mesa, ou -1.</summary>
            public int entering = -1;
            public Material entry;
            public float scroll;
            public readonly List<Spinner> spin = new List<Spinner>();
            /// <summary>Peças à espera, a primeira à frente, e as que já saíram, a mais antiga à frente. Ao lado, o sítio de cada uma.</summary>
            public readonly List<PartItem> queue = new List<PartItem>(), done = new List<PartItem>();
            public readonly List<float> queueAt = new List<float>(), doneAt = new List<float>();
            public Transform curtainIn, curtainOut;
            /// <summary>Este tipo de elevador usa a entrada e a saída deste nível?</summary>
            public bool enters, exits;
        }

        readonly Game game;
        readonly List<Level> floors = new List<Level>();
        /// <summary>Para onde vai o que entra em cada nível, por tipo e sentido. O próprio nível quer dizer entrada fechada.</summary>
        readonly Dictionary<(LiftKind, bool), int[]> routes = new Dictionary<(LiftKind, bool), int[]>
        {
            { (LiftKind.Mesa, false), new[] { 4, 2, 0, 1, 3 } },
            { (LiftKind.Garfos, false), new[] { 4, 2, 0, 1, 3 } },
            { (LiftKind.Espiral, false), new[] { 2, 4, 3, 4, 4 } },
            { (LiftKind.Espiral, true), new[] { 0, 0, 1, 0, 2 } },
            { (LiftKind.Rampas, false), new[] { 1, 2, 3, 4, 4 } },
            { (LiftKind.Rampas, true), new[] { 0, 0, 1, 2, 3 } }
        };
        readonly Dictionary<PartItem, int> sent = new Dictionary<PartItem, int>();
        readonly Queue<float> times = new Queue<float>();
        readonly List<Button> counts = new List<Button>(), kinds = new List<Button>(), ways = new List<Button>(), speedButtons = new List<Button>();
        PartShape[] shapes;
        Transform stage;
        Lift lift;
        LiftKind kind = LiftKind.Garfos;
        bool down;
        VisualElement root, rows, wayRow;
        Button all, follow;
        Label status, about;
        int levels = Lift.MaxLevels, speed = 2, view = Everything, made, buildAt;
        float clock;

        /// <summary>Peças que chegaram a cada nível desde que o edifício foi feito, e erros apanhados pelo caminho.</summary>
        public readonly int[] Arrived = new int[Lift.MaxLevels];
        public int Wrong { get; private set; }
        public int Delivered => lift?.Delivered ?? 0;
        public float Stopped => lift?.Stopped ?? 0;

        /// <summary>Distância do meio à ponta dos tapetes, ao sítio onde as peças nascem e acabam e à cortina.</summary>
        float Near => lift.Edge;
        float End => lift.Edge + Cells - 0.4f;
        float Curtain => lift.Edge + Cells - 1;

        public LiftBench(Game game) { this.game = game; }

        // ---------- Edifício ----------

        void Build()
        {
            if (shapes == null)
            {
                var all = new List<PartShape>(Showroom.Samples()) { PartShape.Raw(RawForm.Barra), PartShape.Raw(new RawKind(RawForm.Varão, Substance.Ferro)) };
                shapes = all.ToArray();
            }
            stage = new GameObject("Teste do elevador").transform;
            stage.position = Stage;
            floors.Clear();
            sent.Clear();
            times.Clear();
            clock = 0;
            System.Array.Clear(Arrived, 0, Arrived.Length);
            lift = Lift.Make(kind, levels, down, stage, Vector3.zero, 1);
            lift.ExitFree = HasRoom;
            lift.Leave = Out;
            var k = new Kit();
            for (int l = 0; l < levels; l++)
            {
                if (l > 0) Slab(k, l * H);
                Tunnels(k, l);
                floors.Add(MakeLevel(l));
            }
            Columns(k, (levels - 1) * H);
            k.Build("Edifício", stage);
            var g = new Kit();
            Showroom.Floor(stage, 2 * (Near + 7.5f), 2 * (Mathf.Max(lift.DeckFront, -lift.DeckBack) + 2.8f), g);
            g.Build("Base", stage);
        }

        Level MakeLevel(int l)
        {
            var f = new Level { to = Route(l), entry = Mats.Copy("Belt"), enters = Used(l, -1), exits = Used(l, 1) };
            var t = new GameObject("Nível " + (l + 1)).transform;
            t.SetParent(stage, false);
            t.localPosition = new Vector3(0, l * H, 0);
            for (int i = 1; i <= Cells; i++)
                foreach (int s in Sides)
                {
                    if (!(s < 0 ? f.enters : f.exits)) continue;
                    var cell = new GameObject("Tapete").transform;
                    cell.SetParent(t, false);
                    cell.localPosition = new Vector3(s * (Near + i - 0.5f), 0, 0);
                    Conveyor.Build(s < 0 ? ConveyorKind.Borracha : ConveyorKind.Rolos, 1, 1, cell, s < 0 ? f.entry : null, f.spin);
                }
            if (f.enters) f.curtainIn = Strips(t, -Curtain);
            if (f.exits) f.curtainOut = Strips(t, Curtain);
            return f;
        }

        /// <summary>O nível tem entrada (side = -1) ou saída (1) neste tipo de elevador?</summary>
        bool Used(int l, int side)
        {
            for (int o = 0; o < levels; o++) if (side < 0 ? Lift.CanGo(kind, down, l, o) : Lift.CanGo(kind, down, o, l)) return true;
            return false;
        }

        /// <summary>Laje com o buraco do poço, vigas por baixo e corrimão à frente e atrás.</summary>
        void Slab(Kit k, float y)
        {
            const float thick = 0.14f;
            float x = Near + Cells + 0.3f, z0 = -lift.DeckFront, z1 = -lift.DeckBack, hole = lift.HoleHalf, front = -lift.HoleFront, back = -lift.HoleBack;
            void Plate(float ax, float bx, float az, float bz) =>
                k.Box(new Vector3((ax + bx) / 2, y - thick / 2, (az + bz) / 2), new Vector3(bx - ax, thick, bz - az), Pal.Concrete, 0.006f);
            Plate(-x, -hole, z0, z1);
            Plate(hole, x, z0, z1);
            Plate(-hole, hole, z0, front);
            Plate(-hole, hole, back, z1);
            foreach (float z in new[] { z0 + 0.06f, z1 - 0.06f })
            {
                // Viga em I ao comprido.
                k.Box(new Vector3(0, y - thick - 0.008f, z), new Vector3(x * 2, 0.016f, 0.12f), Pal.Red);
                k.Box(new Vector3(0, y - thick - 0.09f, z), new Vector3(x * 2, 0.15f, 0.014f), Pal.Red);
                k.Box(new Vector3(0, y - thick - 0.172f, z), new Vector3(x * 2, 0.016f, 0.12f), Pal.Red);
                for (int i = 0; i <= 8; i++) k.Cyl(new Vector3(-x + 0.06f + i * (x - 0.06f) / 4, y, z), 0.017f, 0.017f, 1.07f, 8, Pal.Yellow);
                foreach (float h in new[] { 0.56f, 1.07f }) k.Rod(new Vector3(-x + 0.05f, y + h, z), new Vector3(x - 0.05f, y + h, z), 0.017f, 8, Pal.Yellow);
                k.Box(new Vector3(0, y + 0.05f, z), new Vector3(x * 2 - 0.1f, 0.1f, 0.01f), Pal.Yellow);
            }
            foreach (float bx in new[] { -x + 0.1f, -hole - 0.06f, hole + 0.06f, x - 0.1f })
                k.Box(new Vector3(bx, y - thick - 0.07f, (z0 + z1) / 2), new Vector3(0.09f, 0.12f, z1 - z0 - 0.26f), Pal.Red);
        }

        /// <summary>Pilares de aço nos quatro cantos, até à laje de cima.</summary>
        void Columns(Kit k, float top)
        {
            if (top <= 0) return;
            float y = top - 0.32f;
            foreach (int s in Sides)
                foreach (float z in new[] { -lift.DeckFront + 0.06f, -lift.DeckBack - 0.06f })
                {
                    float x = s * (Near + Cells + 0.2f);
                    foreach (int f in Sides) k.Box(new Vector3(x + f * 0.07f, y / 2, z), new Vector3(0.016f, y, 0.14f), Pal.Red);
                    k.Box(new Vector3(x, y / 2, z), new Vector3(0.13f, y, 0.014f), Pal.Red);
                    k.Box(new Vector3(x, 0.015f, z), new Vector3(0.3f, 0.03f, 0.28f), Pal.SteelDark, 0.006f);
                }
        }

        /// <summary>Túneis nas pontas dos tapetes: as peças vêm de um e desaparecem no outro.</summary>
        void Tunnels(Kit k, int l)
        {
            const float top = T + 0.9f;
            float y = l * H, mid = Near + Cells - 0.5f;
            foreach (int s in Sides)
            {
                if (!Used(l, s)) continue;
                foreach (int z in Sides) k.Box(new Vector3(s * mid, y + top / 2, z * 0.5f), new Vector3(1, top, 0.04f), Pal.Teal, 0.006f);
                k.Box(new Vector3(s * mid, y + top, 0), new Vector3(1.04f, 0.04f, 1.08f), Pal.Teal, 0.008f);
                k.Box(new Vector3(s * (mid + 0.5f), y + top / 2, 0), new Vector3(0.03f, top, 1.0f), Pal.Charcoal);
                // Aro da boca.
                k.Box(new Vector3(s * Curtain, y + top - 0.04f, 0), new Vector3(0.05f, 0.1f, 1.08f), Pal.Charcoal, 0.008f);
                foreach (int z in Sides) k.Box(new Vector3(s * Curtain, y + top / 2, z * 0.5f), new Vector3(0.05f, top, 0.07f), Pal.Charcoal, 0.008f);
            }
        }

        /// <summary>Cortina de tiras de borracha na boca do túnel. Roda por cima.</summary>
        static Transform Strips(Transform level, float x)
        {
            var k = new Kit();
            for (int i = 0; i < 7; i++) k.Box(new Vector3((i % 2) * 0.008f, -0.395f, (i - 3) * 0.118f), new Vector3(0.008f, 0.79f, 0.114f), Pal.Rubber);
            var t = k.Build("Cortina", level).transform;
            t.localPosition = new Vector3(x, T + 0.82f, 0);
            return t;
        }

        /// <summary>Destino do que entra num nível, sempre dentro dos que existem, ou -1 com a entrada fechada.</summary>
        int Route(int l)
        {
            int to = routes[(kind, down)][l];
            if (to == l) return -1;
            if (to < levels && Lift.CanGo(kind, down, l, to)) return to;
            for (int i = 1; i < levels; i++) if (Lift.CanGo(kind, down, l, (l + i) % levels)) return (l + i) % levels;
            return -1;
        }

        // ---------- Abrir, vistas e escolhas ----------

        public void Open()
        {
            Build();
            game.rig.EnterShowroom(Stage, new Vector3(8, 0, 5));
            game.rig.ShowFrom(Middle, Far, -20, 9);
            SetSpeed(speed);
            ShowRows();
            Look(Everything);
        }

        float Tall => (levels - 1) * H + 2.3f;
        /// <summary>Um pouco para a esquerda do meio, porque o painel tapa esse lado do ecrã.</summary>
        Vector3 Middle => Stage + new Vector3(-1.1f - Near, Tall / 2, (-lift.DeckFront - lift.DeckBack) / 2 - 0.2f);
        float Far => Mathf.Max(13 * (Near + 4.8f) / 5.3f, (Tall / 2 + 0.7f) / 0.29f);
        Vector3 CabinAt => lift.Focus + new Vector3(-0.5f, 0.2f, 0);

        /// <summary>Vê o edifício todo, acompanha a mesa ou fica num nível.</summary>
        void Look(int what)
        {
            view = what;
            if (what == Everything) game.rig.ShowAt(Middle, Far);
            else if (what == Cabin) game.rig.ShowAt(CabinAt, 6);
            else game.rig.ShowAt(Stage + new Vector3(-0.8f, what * H + 0.8f, 0), 6.5f + Near * 3);
            ShowView();
        }

        void ShowView()
        {
            all.EnableInClassList("on", view == Everything);
            follow.EnableInClassList("on", view == Cabin);
            foreach (var r in rows.Children()) r[0].EnableInClassList("on", (int)r.userData == view);
        }

        public void SetLevels(int n)
        {
            n = Mathf.Clamp(n, 2, Lift.MaxLevels);
            if (n != levels) Change(kind, down, n);
        }

        public void SetKind(LiftKind k, bool down)
        {
            down &= Lift.OneWay(k);
            if (k != kind || down != this.down) Change(k, down, levels);
        }

        /// <summary>Deita o edifício abaixo e faz outro.</summary>
        void Change(LiftKind k, bool down, int n)
        {
            if (stage != null)
            {
                foreach (var f in floors)
                {
                    foreach (var p in f.queue) p.Destroy();
                    foreach (var p in f.done) p.Destroy();
                }
                foreach (var p in new List<PartItem>(lift.Items)) p.Destroy();
                Kit.DestroyTree(stage.gameObject);
                stage = null;
            }
            floors.Clear();
            sent.Clear();
            kind = k;
            this.down = down;
            levels = n;
            // As malhas só são apagadas no fim deste quadro; o edifício novo faz-se no seguinte.
            buildAt = Time.frameCount + 1;
            view = Everything;
            ShowRows();
        }

        public void SetRoute(int l, int to)
        {
            routes[(kind, down)][l] = to;
            if (l < floors.Count) floors[l].to = Route(l);
            ShowRows();
        }

        void SetSpeed(int i)
        {
            speed = i;
            for (int n = 0; n < speedButtons.Count; n++) speedButtons[n].EnableInClassList("on", n == i);
        }

        // ---------- Andamento ----------

        public void Tick(float dt)
        {
            if (stage == null)
            {
                if (Time.frameCount < buildAt) return;
                Build();
                Look(Everything);
            }
            dt *= Speeds[speed];
            clock += dt;
            for (int l = 0; l < levels; l++) Step(l, dt);
            lift.Tick(dt);
            while (times.Count > 0 && times.Peek() < clock - Window) times.Dequeue();
            if (view == Cabin) game.rig.Follow(CabinAt);
            string now = $"{lift.Status}  Entregues: {lift.Delivered}.  Ritmo: {Rate:0} peças por minuto.";
            if (status.text != now) status.text = now;
        }

        /// <summary>Peças entregues por minuto, contadas nos últimos segundos.</summary>
        public float Rate => times.Count * 60 / Mathf.Clamp(clock, 5, Window);

        static float Half(PartItem p) => p.Shape.size.z * 0.5f * PartItem.Scale;

        void Step(int l, float dt)
        {
            var f = floors[l];
            lift.Waiting[l] = f.to >= 0 ? f.queue.Count : 0;
            lift.First[l] = f.to >= 0 && f.queue.Count > 0 ? f.queue[0] : null;
            float move = Run * dt, step = move;

            // O tapete de entrada anda todo junto: pára quando a primeira peça encosta ao batente.
            if (f.queue.Count > 0 && f.entering < 0)
            {
                float stop = lift.StopAt(l, f.queue[0]);
                step = Mathf.Clamp(stop - f.queueAt[0], 0, move);
                if (step <= 1e-5f && f.to >= 0 && dt > 0 && lift.Request(l, f.queue[0])) { f.entering = f.to; step = move; }
            }
            if (f.entering >= 0 && lift is PartLift table && Mathf.Abs(table.Height - l * H) > 1e-3f) Fail($"a mesa saiu do nível {l + 1} com uma peça a entrar");
            for (int i = 0; i < f.queue.Count; i++) f.queueAt[i] += step;
            f.scroll = Mathf.Repeat(f.scroll + step, 1);
            f.entry.SetTextureOffset("_BaseMap", new Vector2(0, -f.scroll));
            if (f.entering >= 0 && f.queueAt[0] >= -Near)
            {
                sent[f.queue[0]] = f.entering;
                lift.Enter(f.queue[0], l, f.entering, f.queueAt[0] + Near);
                f.queue.RemoveAt(0);
                f.queueAt.RemoveAt(0);
                f.entering = -1;
            }
            float last = f.queue.Count > 0 ? f.queueAt[f.queue.Count - 1] - Spacing : -End;
            if (f.to >= 0 && last >= -End && step > 0)
            {
                // Um varão ao alto tombava numa rampa, por isso aí não entra.
                f.queue.Add(new PartItem(shapes[made++ % (kind == LiftKind.Rampas ? shapes.Length - 1 : shapes.Length)], stage));
                f.queueAt.Add(Mathf.Min(last, -End + 0.2f));
            }

            for (int i = 0; i < f.doneAt.Count; i++) f.doneAt[i] += move;
            if (f.doneAt.Count > 0 && f.doneAt[0] >= End)
            {
                f.done[0].Destroy();
                f.done.RemoveAt(0);
                f.doneAt.RemoveAt(0);
            }
            foreach (var s in f.spin)
            {
                s.angle = Mathf.Repeat(s.angle + move * s.degrees, 360);
                s.t.localRotation = s.rest * Quaternion.AngleAxis(s.angle, Vector3.right);
            }

            for (int i = 0; i < f.queue.Count; i++) Place(f.queue[i], l, f.queueAt[i]);
            for (int i = 0; i < f.done.Count; i++) Place(f.done[i], l, f.doneAt[i]);
            if (f.enters) Swing(f.curtainIn, f.queue, f.queueAt, -Curtain);
            if (f.exits) Swing(f.curtainOut, f.done, f.doneAt, Curtain);
        }

        static void Place(PartItem p, int l, float x) =>
            p.t.SetPositionAndRotation(Stage + new Vector3(x, l * H + T + p.HalfHeight, 0), Dir.Yaw(1));

        /// <summary>A cortina é empurrada pela peça que está a passar.</summary>
        static void Swing(Transform curtain, List<PartItem> items, List<float> at, float x)
        {
            float up = 0;
            for (int i = 0; i < items.Count; i++)
                up = Mathf.Max(up, 1 - Mathf.Clamp01((Mathf.Abs(at[i] - x) - Half(items[i])) / 0.22f));
            curtain.localRotation = Quaternion.Euler(0, 0, 78 * Mathf.SmoothStep(0, 1, up));
        }

        /// <summary>Nível com a saída entupida, ou -1. Serve só para o ensaio.</summary>
        public int Jammed = -1;

        bool HasRoom(int l)
        {
            if (l == Jammed) return false;
            var at = floors[l].doneAt;
            return at.Count == 0 || at[at.Count - 1] >= Near + 0.8f;
        }

        void Out(int l, PartItem item, float past)
        {
            if (!sent.TryGetValue(item, out int want) || want != l) Fail($"uma peça para o nível {want + 1} saiu no nível {l + 1}");
            if (lift is PartLift table && Mathf.Abs(table.Height - l * H) > 1e-3f) Fail($"a peça saiu com a mesa fora do nível {l + 1}");
            sent.Remove(item);
            Arrived[l]++;
            times.Enqueue(clock);
            floors[l].done.Add(item);
            floors[l].doneAt.Add(Near + past);
            Place(item, l, Near + past);
        }

        /// <summary>
        /// Conta os pares de peças metidas uma na outra. Serve só para o ensaio. Com squeeze abaixo de 1 faz de conta
        /// que as peças estão mais juntas, para provar que a conta apanha mesmo os choques.
        /// </summary>
        public int Overlaps(float squeeze = 1)
        {
            int n = 0;
            var all = new List<PartItem>(lift.Items);
            foreach (var f in floors) { all.AddRange(f.queue); all.AddRange(f.done); }
            for (int i = 0; i < all.Count; i++)
                for (int j = 0; j < i; j++)
                {
                    Vector3 d = all[i].t.position - all[j].t.position;
                    if (Mathf.Abs(d.y) > all[i].HalfHeight + all[j].HalfHeight - 0.02f) continue;
                    d.y = 0;
                    if (d.magnitude * squeeze >= Slim(all[i]) + Slim(all[j]) - 0.02f) continue;
                    n++;
                    if (squeeze == 1) Fail($"duas peças uma dentro da outra em {all[i].t.position - Stage} e {all[j].t.position - Stage}");
                }
            return n;
        }

        /// <summary>Metade do lado mais estreito da peça, vista de cima.</summary>
        static float Slim(PartItem p) => Mathf.Min(p.Shape.size.x, p.Shape.size.z) * 0.5f * PartItem.Scale;

        /// <summary>Níveis com a entrada aberta cujo destino ainda não recebeu nada.</summary>
        public int Missing()
        {
            int n = 0;
            for (int l = 0; l < floors.Count; l++) if (floors[l].to >= 0 && Arrived[floors[l].to] == 0) n++;
            return n;
        }

        void Fail(string what)
        {
            Wrong++;
            if (Wrong <= 20) Debug.LogError($"[Elevador] {Lift.Names[(int)kind]}: {what}");
        }

        // ---------- Interface ----------

        /// <summary>O rato está por cima do painel?</summary>
        public bool PointerOverUi()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (root.panel == null || mouse == null) return false;
            Vector2 m = mouse.position.ReadValue();
            var hit = root.panel.Pick(RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(m.x, Screen.height - m.y)));
            return hit != null && hit != root && hit != root.panel.visualTree;
        }

        public void BuildUi(VisualElement root)
        {
            this.root = root;
            var ui = Ui.Box("showroom");
            root.Insert(0, ui);
            var left = Ui.Box("panel", "lift-panel");
            left.Add(Ui.Text("Elevadores de peças", "title"));
            var row = Ui.Box("row", "lift-row");
            for (int i = 0; i < Lift.Names.Length; i++)
            {
                var c = (LiftKind)i;
                var b = Ui.Button(Lift.Names[i], () => SetKind(c, down));
                b.name = "lift-kind-" + i;
                b.userData = c;
                kinds.Add(b);
                row.Add(b);
            }
            left.Add(row);
            left.Add(about = Ui.Text("", "muted", "wrap"));
            wayRow = Ui.Box("row", "segment");
            foreach (bool d in new[] { false, true })
            {
                bool c = d;
                var b = Ui.Button(d ? "A descer" : "A subir", () => SetKind(kind, c), "small");
                b.name = d ? "lift-down" : "lift-up";
                b.userData = d;
                ways.Add(b);
                wayRow.Add(b);
            }
            left.Add(wayRow);

            left.Add(Ui.Text("Níveis da fábrica", "section"));
            row = Ui.Box("row", "segment");
            for (int n = 2; n <= Lift.MaxLevels; n++)
            {
                int c = n;
                var b = Ui.Button(n.ToString(), () => SetLevels(c), "small");
                b.name = "lift-levels-" + n;
                b.userData = n;
                counts.Add(b);
                row.Add(b);
            }
            left.Add(row);

            left.Add(Ui.Text("Para que nível vai o que entra em cada um", "section"));
            rows = Ui.Box();
            left.Add(rows);
            left.Add(Ui.Text("O traço fecha essa entrada. Clica no nome de um nível para o ver de perto.", "muted", "wrap"));

            left.Add(Ui.Text("Ver", "section"));
            row = Ui.Box("row", "segment");
            row.Add(all = Ui.Button("Tudo", () => Look(Everything), "small"));
            row.Add(follow = Ui.Button("Seguir uma peça", () => Look(Cabin), "small"));
            left.Add(row);

            left.Add(Ui.Text("Velocidade", "section"));
            row = Ui.Box("row", "segment");
            for (int i = 0; i < Speeds.Length; i++)
            {
                int n = i;
                var b = Ui.Button(SpeedNames[i], () => SetSpeed(n), "small");
                speedButtons.Add(b);
                row.Add(b);
            }
            left.Add(row);
            left.Add(Ui.Button("Sair", () => Application.Quit(), "primary"));
            ui.Add(left);

            var info = Ui.Box("panel", "lift-status");
            info.Add(status = Ui.Text("", "value"));
            ui.Add(info);
        }

        /// <summary>Uma linha por nível, com o mais alto em cima, como no edifício.</summary>
        void ShowRows()
        {
            foreach (var b in counts) b.EnableInClassList("on", (int)b.userData == levels);
            foreach (var b in kinds) b.EnableInClassList("on", (LiftKind)b.userData == kind);
            foreach (var b in ways) b.EnableInClassList("on", (bool)b.userData == down);
            wayRow.style.display = Lift.OneWay(kind) ? DisplayStyle.Flex : DisplayStyle.None;
            about.text = Lift.About[(int)kind];
            rows.Clear();
            for (int l = levels - 1; l >= 0; l--)
            {
                int from = l, to = Route(l);
                var row = Ui.Box("row", "lift-row");
                row.userData = l;
                row.Add(Ui.Button("Nível " + (l + 1), () => Look(from), "lift-name"));
                for (int d = 0; d < levels; d++)
                {
                    int target = d;
                    var b = Ui.Button(d == l ? "–" : (d + 1).ToString(), () => SetRoute(from, target));
                    b.EnableInClassList("on", d == l ? to < 0 : d == to);
                    b.SetEnabled(d == l || Lift.CanGo(kind, down, l, d));
                    row.Add(b);
                }
                rows.Add(row);
            }
            ShowView();
        }
    }
}
