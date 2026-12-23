using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Um elevador montado na fábrica. Atravessa todos os níveis e tem, em cada um, uma célula de tapete à entrada e
    /// outra à saída, em linha com ele. O jogador escolhe para que nível vai o que entra em cada um.
    /// </summary>
    public sealed class LiftStation : Entity, IEmitter
    {
        const float Speed = 1.6f;

        /// <summary>O tapete de entrada ou de saída de um nível. at = distância do meio de cada peça ao meio do elevador.</summary>
        sealed class Port
        {
            public readonly List<PartItem> items = new List<PartItem>();
            public readonly List<float> at = new List<float>();
            public readonly List<Spinner> spin = new List<Spinner>();
            /// <summary>À entrada: peça que já vem a caminho desta célula.</summary>
            public PartItem reserved;
            /// <summary>À entrada, nível para onde vai a primeira peça, que já pode avançar, ou -1.</summary>
            public int entering = -1;
            /// <summary>À saída, quem vai receber a primeira peça, ou null se ela ainda espera.</summary>
            public Entity next;
            public Material surface;
            public float scroll;
        }

        public readonly LiftKind kind;
        public readonly bool down;
        public readonly Vector2Int origin;
        public readonly int rot;
        /// <summary>Para onde vai o que entra em cada nível, ou -1 com a entrada fechada.</summary>
        readonly int[] routes = new int[Lift.MaxLevels];
        Port[] ins, outs;
        Lift lift;
        float edge;
        Transform parent;

        public Lift Core => lift;
        /// <summary>Níveis a que chega: sobe enquanto houver piso para ele todo.</summary>
        public int Levels { get; private set; }
        public string Title => "Elevador: " + Lift.Names[(int)kind].ToLower() + (Lift.OneWay(kind) ? down ? ", a descer" : ", a subir" : "");

        // ---------- Tamanho e células ----------

        /// <summary>Células ao comprido, sem os tapetes das pontas, e quantas ocupa para cada lado da linha.</summary>
        static (int length, int left, int right) Size(LiftKind k) => k switch
        {
            LiftKind.Garfos => (2, 1, 0),
            LiftKind.Espiral => (4, 3, 0),
            LiftKind.Rampas => (5, 1, 1),
            _ => (1, 1, 0)
        };

        /// <summary>Células que ocupa num nível. A origem é a célula onde as peças entram.</summary>
        public static List<Vector2Int> Footprint(LiftKind k, Vector2Int origin, int rot)
        {
            var (length, left, right) = Size(k);
            var l = new List<Vector2Int>();
            for (int i = 0; i < length + 2; i++)
            {
                // À entrada e à saída só ocupa a célula do tapete.
                bool end = i == 0 || i == length + 1;
                for (int j = end ? 0 : -left; j <= (end ? 0 : right); j++) l.Add(origin + Dir.Cell(rot) * i + Dir.Cell(rot + 1) * j);
            }
            return l;
        }

        /// <summary>Níveis seguidos, a contar do rés do chão, onde o elevador cabe inteiro.</summary>
        public static int Reach(LiftKind k, Vector2Int origin, int rot)
        {
            var cells = Footprint(k, origin, rot);
            int l = 0;
            while (l < FactoryGrid.Levels && cells.TrueForAll(c => FactoryGrid.Inside(FactoryGrid.On(l, c)))) l++;
            return l;
        }

        static int Length(LiftKind k) => Size(k).length + 2;
        Vector2Int InCell(int l) => FactoryGrid.On(l, origin);
        public Vector2Int OutCell(int l) => FactoryGrid.On(l, origin + Dir.Cell(rot) * Length(kind));
        Vector3 Centre => new Vector3(origin.x, 0, origin.y) + Dir.World(rot) * ((Length(kind) - 1) * 0.5f);

        /// <summary>Buraco que precisa em cada piso de cima, em x e z do mundo.</summary>
        public Rect Hole
        {
            get
            {
                Vector3 f = Dir.World(rot), r = Dir.World(rot + 1);
                Vector3 a = Centre - f * lift.HoleHalf + r * lift.HoleBack, b = Centre + f * lift.HoleHalf + r * lift.HoleFront;
                return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
            }
        }

        // ---------- Montar ----------

        /// <param name="origin">Célula de entrada, no rés do chão.</param>
        public LiftStation(LiftKind kind, bool down, Vector2Int origin, int rot, Transform parent)
        {
            this.kind = kind;
            this.down = down && Lift.OneWay(kind);
            this.origin = origin;
            this.rot = rot & 3;
            this.parent = parent;
            for (int l = 0; l < routes.Length; l++) routes[l] = -2;
            Build();
        }

        void Build()
        {
            int levels = Levels = Reach(kind, origin, rot);
            cells.Clear();
            for (int l = 0; l < levels; l++)
                foreach (var c in Footprint(kind, origin, rot)) cells.Add(FactoryGrid.On(l, c));
            for (int l = 0; l < levels; l++)
                if (routes[l] == -2 || (routes[l] >= 0 && !CanGo(l, routes[l]))) routes[l] = FirstRoute(l);

            go = new GameObject(Title);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Centre;
            lift = Lift.Make(kind, levels, down, go.transform, Vector3.zero, rot);
            edge = lift.Edge;
            lift.ExitFree = HasRoom;
            lift.Leave = Out;
            ins = new Port[levels];
            outs = new Port[levels];
            for (int l = 0; l < levels; l++)
            {
                if (Used(l, true)) ins[l] = MakePort(l, -1);
                if (Used(l, false)) outs[l] = MakePort(l, 1);
            }
        }

        Port MakePort(int l, int side)
        {
            var p = new Port { surface = side < 0 ? Mats.Copy("Belt") : null };
            var cell = new GameObject(side < 0 ? "Entrada" : "Saída").transform;
            cell.SetParent(go.transform, false);
            cell.localPosition = Dir.World(rot) * (side * (edge + 0.5f)) + Vector3.up * (l * Lift.LevelHeight);
            Conveyor.Build(side < 0 ? ConveyorKind.Borracha : ConveyorKind.Rolos, rot, rot, cell, p.surface, p.spin);
            FactoryGrid.Paint(cell.gameObject, l);
            return p;
        }

        bool CanGo(int from, int to) => from < Levels && to >= 0 && to < Levels && Lift.CanGo(kind, down, from, to);

        bool Used(int l, bool entry)
        {
            for (int o = 0; o < Levels; o++) if (entry ? CanGo(l, o) : CanGo(o, l)) return true;
            return false;
        }

        /// <summary>Destino de origem: o nível a seguir, e do último para o rés do chão.</summary>
        int FirstRoute(int l)
        {
            int next = down ? l - 1 : l + 1;
            return CanGo(l, next) ? next : CanGo(l, 0) ? 0 : -1;
        }

        /// <summary>A fábrica mudou de número de níveis: o elevador é refeito à medida. As peças que levava perdem-se.</summary>
        public void Resize()
        {
            OnRemoved();
            for (int l = Levels; l < routes.Length; l++) routes[l] = -2;
            Build();
        }

        public int Route(int l) => l >= ins.Length || ins[l] == null ? -1 : routes[l];
        /// <summary>Destinos possíveis do que entra neste nível.</summary>
        public List<int> Choices(int l)
        {
            var c = new List<int>();
            for (int o = 0; o < Levels; o++) if (CanGo(l, o)) c.Add(o);
            return c;
        }
        /// <summary>Um nível a que ainda não chega fica com o destino de origem.</summary>
        public void SetRoute(int l, int to) { if (l < Levels) routes[l] = CanGo(l, to) ? to : -1; }

        /// <summary>Nível com uma peça parada à saída por não haver lá tapete que a receba, ou -1.</summary>
        public int Blocked
        {
            get
            {
                for (int l = 0; l < outs.Length; l++) if (outs[l] != null && outs[l].items.Count > 0 && outs[l].next == null && outs[l].at[0] >= edge + 0.5f && Game.I.grid[OutCell(l)]?.IsInput(OutCell(l), rot) != true) return l;
                return -1;
            }
        }

        public int Carrying { get { int n = 0; foreach (var _ in lift.Items) n++; foreach (var p in ins) n += p?.items.Count ?? 0; foreach (var p in outs) n += p?.items.Count ?? 0; return n; } }

        // ---------- Ligação aos tapetes ----------

        public bool EmitsTo(Vector2Int cell, int dir)
        {
            int l = FactoryGrid.Level(cell);
            return dir == rot && l < outs.Length && outs[l] != null && cell == OutCell(l);
        }

        public override bool IsInput(Vector2Int cell, int dir)
        {
            int l = FactoryGrid.Level(cell);
            return dir == rot && cell == InCell(l) && l < ins.Length && Route(l) >= 0;
        }

        public override bool CanEnter(Vector2Int cell, int dir)
        {
            if (!IsInput(cell, dir)) return false;
            var p = ins[FactoryGrid.Level(cell)];
            return p.reserved == null && (p.items.Count == 0 || (p.items.Count == 1 && p.entering >= 0));
        }

        public override void Reserve(PartItem item, Vector2Int cell) => ins[FactoryGrid.Level(cell)].reserved = item;
        public override void Unreserve(PartItem item) { foreach (var p in ins) if (p != null && p.reserved == item) p.reserved = null; }

        public override void Enter(PartItem item, Vector2Int cell, int dir, float overshoot)
        {
            int l = FactoryGrid.Level(cell);
            var p = l < ins.Length ? ins[l] : null;
            if (p == null) { item.Destroy(); return; }
            if (p.reserved == item) p.reserved = null;
            p.items.Add(item);
            p.at.Add(-edge - 1 + overshoot);
            Place(item, l, p.at[p.at.Count - 1]);
        }

        // ---------- Andamento ----------

        public override bool Leaving { get { foreach (var p in outs) if (p?.next != null) return true; return false; } }

        public override void Tick(float dt)
        {
            for (int l = 0; l < ins.Length; l++)
            {
                if (ins[l] != null) TickIn(ins[l], l, dt);
                if (outs[l] != null) TickOut(outs[l], l, dt);
            }
            lift.Tick(dt);
        }

        static float Half(PartItem p) => p.Shape.size.z * 0.5f * PartItem.Scale;

        void TickIn(Port p, int l, float dt)
        {
            lift.Waiting[l] = routes[l] >= 0 ? p.items.Count : 0;
            float move = Speed * dt, step = move;
            // O tapete pára quando a primeira peça encosta ao batente e só volta a andar quando o elevador a aceita.
            if (p.items.Count > 0 && p.entering < 0)
            {
                step = Mathf.Clamp(-edge - Half(p.items[0]) - Lift.StopGap - p.at[0], 0, move);
                if (step <= 1e-5f && routes[l] >= 0 && lift.Request(l, p.items[0])) { p.entering = routes[l]; step = move; }
            }
            for (int i = 0; i < p.items.Count; i++)
            {
                p.at[i] += step;
                Place(p.items[i], l, p.at[i]);
            }
            p.scroll = Mathf.Repeat(p.scroll + step, 1);
            p.surface.SetTextureOffset("_BaseMap", new Vector2(0, -p.scroll));
            if (p.entering < 0 || p.at[0] < -edge) return;
            var item = p.items[0];
            float past = p.at[0] + edge;
            int to = p.entering;
            p.items.RemoveAt(0);
            p.at.RemoveAt(0);
            p.entering = -1;
            // Dentro do elevador a peça vê-se de qualquer nível.
            FactoryGrid.Paint(item.t.gameObject, 0);
            lift.Enter(item, l, to, past);
        }

        bool HasRoom(int l)
        {
            var p = outs[l];
            return p.items.Count == 0 || (p.next != null && p.items.Count == 1 && p.at[0] >= edge + 0.8f);
        }

        void Out(int l, PartItem item, float past)
        {
            FactoryGrid.Paint(item.t.gameObject, l);
            outs[l].items.Add(item);
            outs[l].at.Add(edge + past);
            Place(item, l, edge + past);
        }

        void TickOut(Port p, int l, float dt)
        {
            float move = Speed * dt;
            foreach (var s in p.spin)
            {
                s.angle = Mathf.Repeat(s.angle + move * s.degrees, 360);
                s.t.localRotation = s.rest * Quaternion.AngleAxis(s.angle, Vector3.right);
            }
            if (p.items.Count == 0) return;
            for (int i = 0; i < p.at.Count; i++) p.at[i] += move;
            var cell = OutCell(l);
            // Quem ia receber a peça foi apagado: volta a esperar ao meio.
            if (p.next != null && p.next.removed) { p.next = null; p.at[0] = edge + 0.5f; }
            if (p.next == null && p.at[0] >= edge + 0.5f)
            {
                var e = Game.I.grid[cell];
                bool open = !off && e != null && !e.off && e.HasRoom(p.items[0], cell, rot);
                if (open && !e.Takes(p.items[0], cell)) { e.Refuse(p.items[0], cell); open = false; }
                if (open) { e.Reserve(p.items[0], cell); p.next = e; }
                else p.at[0] = edge + 0.5f;
            }
            for (int i = 0; i < p.items.Count; i++) Place(p.items[i], l, p.at[i]);
            if (p.next == null || p.at[0] < edge + 1) return;
            var item = p.items[0];
            var to = p.next;
            float past = p.at[0] - edge - 1;
            p.items.RemoveAt(0);
            p.at.RemoveAt(0);
            p.next = null;
            if (!to.IsInput(cell, rot)) { to.Unreserve(item); item.Destroy(); return; }
            to.Enter(item, cell, rot, past);
        }

        void Place(PartItem p, int l, float s) =>
            p.t.SetPositionAndRotation(Centre + Dir.World(rot) * s + Vector3.up * (l * Lift.LevelHeight + BeltPath.Top + p.HalfHeight), Dir.Yaw(rot));

        public override void OnRemoved()
        {
            foreach (var i in new List<PartItem>(lift.Items)) i.Destroy();
            foreach (var p in ins) if (p != null) foreach (var i in p.items) i.Destroy();
            foreach (var p in outs)
            {
                if (p == null) continue;
                if (p.next != null && !p.next.removed) p.next.Unreserve(p.items[0]);
                foreach (var i in p.items) i.Destroy();
            }
            foreach (var p in ins) if (p != null) Object.Destroy(p.surface);
            Kit.DestroyTree(go);
        }
    }
}
