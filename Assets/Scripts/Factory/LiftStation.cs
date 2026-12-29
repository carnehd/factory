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
            public RealBelt belt;
            /// <summary>À entrada: peça que já vem a caminho desta célula.</summary>
            public PartItem reserved;
            /// <summary>À entrada, nível para onde vai a primeira peça, que já pode avançar, ou -1.</summary>
            public int entering = -1;
            /// <summary>À saída, quem vai receber a primeira peça, ou null se ela ainda espera.</summary>
            public Entity next;
            /// <summary>À saída, só ao abrir o jogo: a primeira já tinha lugar no que vem a seguir.</summary>
            public bool held;
        }

        public readonly LiftKind kind;
        public readonly bool down;
        public readonly Vector2Int origin;
        public readonly int rot;
        /// <summary>Para onde vai o que entra em cada nível, ou -1 com a entrada fechada.</summary>
        readonly int[] routes = new int[Lift.MaxLevels];
        Port[] ins, outs;

        /// <summary>De antes de haver preços: não se pagou, anda pelo menos à velocidade que tinha, e os garfos ocupam 2 células de largo.</summary>
        public readonly bool old;
        /// <summary>O que se pagou por ele, com as melhorias.</summary>
        public int paid;
        /// <summary>Nível, de 0 a 2, e o cursor da velocidade, em percentagem do máximo.</summary>
        public int level, pace;
        public int Pace => pace == 0 ? Balance.NewPace : pace;
        /// <summary>Desgaste de 0 a 1, dias com um erro por corrigir, e segundos que faltam para ficar reparado.</summary>
        public float wear, fault, broken;
        /// <summary>Os erros que o estão a gastar, para BeltCare.</summary>
        internal int cause, jam;
        internal bool told;
        public override int Refund => paid;

        /// <summary>Peças por minuto a que o mecanismo anda por si, a subir um nível.</summary>
        static readonly float[] natural = { 10.9f, 40, 60, 85.4f };
        /// <summary>O máximo de peças por minuto num nível, com o cursor no fim do verde.</summary>
        public float RateAt(int level) => old ? Mathf.Max(natural[(int)kind], Balance.LiftRate(kind, level)) : Balance.LiftRate(kind, level);
        /// <summary>As peças por minuto que leva em novo, com o cursor onde está, e as que leva agora.</summary>
        public float FullRate => RateAt(level) * Pace / Balance.NewPace;
        public float Rate => broken > 0 ? 0 : FullRate * Balance.WearSpeed(Balance.WearState(wear));

        internal Lift lift;
        float edge;
        Transform parent;

        public Lift Core => lift;
        /// <summary>Níveis a que chega: sobe enquanto houver piso para ele todo.</summary>
        public int Levels { get; private set; }
        public string Title => "Elevador: " + Lift.Names[(int)kind].ToLower() + (Lift.OneWay(kind) ? down ? ", a descer" : ", a subir" : "");

        // ---------- Tamanho e células ----------

        /// <summary>Células ao comprido, sem os tapetes das pontas, e quantas ocupa para cada lado da linha.</summary>
        static (int length, int left, int right) Size(LiftKind k, bool old = false) => k switch
        {
            LiftKind.Garfos => (2, 1, old ? 0 : 1),
            LiftKind.Espiral => (4, 3, 0),
            LiftKind.Rampas => (5, 1, 1),
            _ => (1, 1, 0)
        };

        /// <summary>Células que ocupa num nível. A origem é a célula onde as peças entram.</summary>
        public static List<Vector2Int> Footprint(LiftKind k, Vector2Int origin, int rot, bool old = false)
        {
            var (length, left, right) = Size(k, old);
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
        public static int Reach(LiftKind k, Vector2Int origin, int rot, bool old = false)
        {
            var cells = Footprint(k, origin, rot, old);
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
        public LiftStation(LiftKind kind, bool down, Vector2Int origin, int rot, Transform parent, bool old = false)
        {
            this.old = old;
            this.kind = kind;
            this.down = down && Lift.OneWay(kind);
            this.origin = origin;
            this.rot = rot & 3;
            this.parent = parent;
            for (int l = 0; l < routes.Length; l++) routes[l] = -2;
            Build();
        }

        /// <summary>O que se guarda, com a entrada nesta célula.</summary>
        internal FactoryData.LiftData Data(Vector2Int cell)
        {
            var d = new FactoryData.LiftData { cell = cell, rot = rot, kind = (int)kind, down = down, routes = new int[Levels], id = id, era = old ? 0 : 1, level = level, pace = pace, paid = paid, wear = wear, fault = fault, broken = broken };
            for (int l = 0; l < Levels; l++) d.routes[l] = Route(l);
            return d;
        }

        /// <summary>Volta a montar um elevador guardado, neste sítio.</summary>
        internal static LiftStation From(FactoryData.LiftData d, Vector2Int origin, int rot, Transform parent)
        {
            var s = new LiftStation((LiftKind)d.kind, d.down, origin, rot, parent, d.era == 0)
            {
                id = d.id, level = Mathf.Clamp(d.level, 0, Balance.LiftLevels - 1), pace = d.pace == 0 ? 0 : Mathf.Clamp(d.pace, Balance.MinPace, 100), paid = Mathf.Max(0, d.paid),
                wear = Mathf.Clamp01(d.wear), fault = Mathf.Max(0, d.fault), broken = Mathf.Clamp(d.broken, 0, Balance.RepairTime)
            };
            for (int l = 0; l < s.Levels && l < d.routes.Length; l++) s.SetRoute(l, d.routes[l]);
            return s;
        }

        void Build()
        {
            int levels = Levels = Reach(kind, origin, rot, old);
            cells.Clear();
            for (int l = 0; l < levels; l++)
                foreach (var c in Footprint(kind, origin, rot, old)) cells.Add(FactoryGrid.On(l, c));
            for (int l = 0; l < levels; l++)
                if (routes[l] == -2 || (routes[l] >= 0 && !CanGo(l, routes[l]))) routes[l] = FirstRoute(l);

            go = new GameObject(Title);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Centre;
            lift = Lift.Make(kind, levels, down, go.transform, Vector3.zero, rot);
            edge = lift.Edge;
            lift.Lights();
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
            var p = new Port();
            var cell = new GameObject(side < 0 ? "Entrada" : "Saída").transform;
            cell.SetParent(go.transform, false);
            cell.localPosition = Dir.World(rot) * (side * (edge + 0.5f)) + Vector3.up * (l * Lift.LevelHeight);
            p.belt = new RealBelt(new[] { (Vector3.zero, rot, rot) }, cell, false, false, false);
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

        internal override IEnumerable<PartItem> Pieces { get { foreach (var i in lift.Items) yield return i; foreach (var p in ins) if (p != null) foreach (var i in p.items) yield return i; } }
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

        // ---------- Mais lento do que os tapetes que o alimentam ----------

        /// <summary>Contas seguidas com fila à entrada, até se dizer que é ele que atrasa: 20 segundos.</summary>
        const int SlowAfter = 40;
        int queued;
        bool slow;
        /// <summary>Há sempre fila à entrada, e não é por falta de lugar à saída.</summary>
        public bool Slow => slow;

        Belt Feeder(int l) => Game.I.grid[FactoryGrid.On(l, origin - Dir.Cell(rot))] is Belt b && b.HasOut(rot) ? b : null;

        /// <summary>Os tapetes que acabam nas entradas abertas.</summary>
        public IEnumerable<Belt> Feeders { get { for (int l = 0; l < Levels; l++) if (Route(l) >= 0 && Feeder(l) is Belt b) yield return b; } }

        /// <summary>O cursor a que este tapete entrega o que o elevador leva: uma peça por célula, e nunca abaixo do mínimo.</summary>
        public int PaceFor(Belt b) => Mathf.Clamp(Mathf.CeilToInt(FullRate / (Balance.BeltSpeed(b.kind, b.level) * 60) * Balance.NewPace), Balance.MinPace, 100);

        /// <summary>Já não há mais a acertar: para levar mais peças, só com outro nível.</summary>
        public bool Matched
        {
            get
            {
                if (Pace < Balance.GreenPace) return false;
                foreach (var b in Feeders) if (b.Pace > PaceFor(b)) return false;
                return true;
            }
        }

        /// <summary>De meio em meio segundo: conta há quanto tempo há fila à entrada, ou uma peça sem poder sair.</summary>
        internal void Watch()
        {
            bool shut = false, line = false;
            foreach (var p in outs) shut |= p != null && p.items.Count > 0 && p.next == null && p.at[0] >= edge + 0.5f;
            for (int l = 0; l < ins.Length; l++) line |= Route(l) >= 0 && ins[l].items.Count > 0 && Feeder(l) is Belt b && (b.occupant ?? b.inside) != null;
            jam = shut ? jam + 1 : 0;
            queued = Mathf.Clamp(queued + (line && !shut ? 1 : -2), 0, SlowAfter + 10);
            if (queued >= SlowAfter) slow = true;
            else if (queued == 0) slow = told = false;
        }

        // ---------- Andamento ----------

        public override bool Leaving { get { foreach (var p in outs) if (p?.next != null) return true; return false; } }

        /// <summary>Segundos do mecanismo por cada segundo: é assim que o nível, o cursor e o desgaste o fazem andar mais ou menos depressa.</summary>
        float Scale => Rate / natural[(int)kind];

        public override void Tick(float dt)
        {
            dt *= Scale;
            if (dt <= 0) return;
            // Depressa, anda aos bocados pequenos, para nenhuma peça passar do sítio.
            int n = Mathf.CeilToInt(dt / 0.0125f - 1e-3f);
            for (int i = 0; i < n; i++) Run(dt / n);
            // Uma peça a meio do caminho vê-se com o andar por onde vai a passar.
            Storeys();
        }

        void Run(float dt)
        {
            for (int l = 0; l < ins.Length; l++)
            {
                if (ins[l] != null) TickIn(ins[l], l, dt);
                if (outs[l] != null) TickOut(outs[l], l, dt);
            }
            lift.Tick(dt);
        }

        void TickIn(Port p, int l, float dt)
        {
            lift.Waiting[l] = routes[l] >= 0 ? p.items.Count : 0;
            lift.Goal[l] = routes[l];
            lift.First[l] = routes[l] >= 0 && p.items.Count > 0 ? p.items[0] : null;
            float move = Speed * dt, step = move;
            // O tapete pára quando a primeira peça encosta ao batente e só volta a andar quando o elevador a aceita.
            if (p.items.Count > 0 && p.entering < 0)
            {
                step = Mathf.Clamp(lift.StopAt(l, p.items[0]) - p.at[0], 0, move);
                if (step <= 1e-5f && routes[l] >= 0 && lift.Request(l, p.items[0])) { p.entering = routes[l]; step = move; }
            }
            for (int i = 0; i < p.items.Count; i++)
            {
                p.at[i] += step;
                Place(p.items[i], l, p.at[i]);
            }
            if (step > 0) p.belt.Move(step);
            if (p.entering < 0 || p.at[0] < -edge) return;
            var item = p.items[0];
            float past = p.at[0] + edge;
            int to = p.entering;
            p.items.RemoveAt(0);
            p.at.RemoveAt(0);
            p.entering = -1;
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
            // Com a peça parada à espera de lugar, o tapete da saída também pára.
            if (p.next != null || p.at[0] < edge + 0.5f) p.belt.Move(move);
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

        /// <summary>Cada peça que vai no mecanismo vê-se no andar por onde passa.</summary>
        void Storeys()
        {
            foreach (var p in lift.Items) if (p.t.gameObject.layer != FactoryGrid.Layer(Storey.Of(p.t.position.y))) FactoryGrid.Paint(p.t.gameObject, Storey.Of(p.t.position.y));
        }

        internal override void Pack(List<Moving> to)
        {
            lift.Pack(to);
            for (int l = 0; l < ins.Length; l++)
            {
                for (int i = 0; ins[l] != null && i < ins[l].items.Count; i++) to.Add(new Moving { item = ins[l].items[i], spot = 0, a = l, x = ins[l].at[i] });
                for (int i = 0; outs[l] != null && i < outs[l].items.Count; i++) to.Add(new Moving { item = outs[l].items[i], spot = 1, a = l, b = i == 0 && outs[l].next != null ? 1 : 0, x = outs[l].at[i] });
            }
        }

        internal override void Unpack(Moving f)
        {
            if (f.spot >= 10) { lift.Unpack(f); return; }
            var p = (f.spot == 0 ? ins : outs)[f.a];
            p.items.Add(f.item);
            p.at.Add(f.x);
            p.held |= f.b == 1;
            FactoryGrid.Paint(f.item.t.gameObject, f.a);
            Place(f.item, f.a, f.x);
        }

        internal override void Rejoin()
        {
            Storeys();
            for (int l = 0; l < ins.Length; l++)
            {
                // A que já ia a entrar volta a encostar ao batente e pede outra vez.
                if (ins[l] is Port i && i.items.Count > 0) Place(i.items[0], l, i.at[0] = Mathf.Min(i.at[0], lift.StopAt(l, i.items[0])));
                if (outs[l] is Port o && o.held) (o.next, o.held) = (Hold(o.items[0], OutCell(l), rot), false);
            }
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
            foreach (var p in ins) p?.belt.Destroy();
            foreach (var p in outs) p?.belt.Destroy();
            Kit.DestroyTree(go);
        }
    }
}
