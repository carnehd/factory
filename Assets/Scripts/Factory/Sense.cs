using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>As peças da automatização. Vai em número para o ficheiro: as novas entram no fim.</summary>
    public enum SenseKind { Laser, Contador, Câmara, Leitor, Semáforo, Botão }

    /// <summary>Uma peça de automatização no ficheiro. As três primeiras vão num tapete, e side é o lado, a contar de 1; nas outras é a direção.</summary>
    [Serializable]
    public sealed class SenseData
    {
        public Vector2Int cell;
        public int deck, side, kind, id, no, limit, count;
        public bool on, again;
        public string last;
        public SorterRules rules;
        public List<int> red, amber;
    }

    /// <summary>
    /// Uma peça de automatização e o sinal que ela dá: ligado ou desligado. As regras dos separadores e as esperas das máquinas perguntam por esse
    /// sinal. O laser, o contador e a câmara prendem-se a um tapete e não ocupam célula; as outras ficam no chão (SenseBox).
    /// </summary>
    public sealed class Sense
    {
        public static readonly string[] Names = { "Laser", "Contador", "Câmara", "Leitor de pedidos", "Semáforo", "Botão" };
        /// <summary>Os segundos que uma peça tem de estar à frente do laser.</summary>
        public static readonly int[] Waits = { 0, 2, 5, 10 };
        /// <summary>Quando é que o semáforo responde a qualquer problema, em vez de a um sinal.</summary>
        public const int Trouble = 0;
        public const int MostCount = 999, FirstCount = 10;
        const float Reading = 3;

        public readonly SenseKind kind;
        /// <summary>O número do nome: «Laser 2».</summary>
        public int no;
        int own;
        public int id { get => box != null ? box.id : own; set { if (box != null) box.id = value; else own = value; } }
        public readonly SenseBox box;
        public Belt belt;
        /// <summary>O lado do tapete onde está o sensor.</summary>
        internal int side;
        SenseBody body;
        internal SenseBody Body => body;
        internal Transform Root => body?.Root;

        /// <summary>Os segundos do laser, ou quantas peças o contador espera.</summary>
        public int limit;
        /// <summary>O contador volta a zero sozinho, na peça a seguir.</summary>
        public bool again;
        public int Count { get; private set; }
        /// <summary>O que a câmara procura: só conta a primeira regra.</summary>
        public SorterRules rules;
        public PartShape Last { get; private set; }
        internal readonly List<(string name, PartShape shape)> seen = new List<(string, PartShape)>();
        /// <summary>Os sinais que acendem o vermelho e o amarelo do semáforo.</summary>
        public readonly List<int> red = new List<int>(), amber = new List<int>();

        bool on;
        /// <summary>O sinal. Numa zona desligada não há nenhum.</summary>
        public bool On => on && !Dead;
        bool Dead => box != null ? box.shut : belt == null || belt.shut;
        /// <summary>Há uma peça à frente, e há quantos segundos.</summary>
        public bool Cut { get; private set; }
        float cutFor;
        /// <summary>Onde o raio bate, do meio do tapete para o sensor. Menos do que zero é o refletor.</summary>
        internal float hit = -1;
        /// <summary>0 vermelho, 1 amarelo, 2 verde.</summary>
        public int Light { get; private set; } = 2;
        Order read;
        float reading;
        public bool Busy => reading > 0;
        /// <summary>O leitor já leu o pedido de agora.</summary>
        public bool Knows => kind == SenseKind.Leitor && On && read == Game.I.orders.Current;

        public string Name => (kind == SenseKind.Leitor ? "Leitor" : Names[(int)kind]) + " " + no;
        public static bool OnBelt(SenseKind k) => k <= SenseKind.Câmara;
        public static int Price(SenseKind k) => Balance.SensePrice[(int)k];

        internal Sense(SenseKind kind, SenseBox box = null)
        {
            (this.kind, this.box) = (kind, box);
            limit = kind == SenseKind.Contador ? FirstCount : 0;
            if (kind == SenseKind.Câmara) rules = new SorterRules();
            if (kind == SenseKind.Semáforo) red.Add(Trouble);
        }

        internal static Sense From(SenseData d, SenseBox box = null)
        {
            var s = new Sense((SenseKind)d.kind, box)
            {
                no = Mathf.Max(0, d.no), limit = Mathf.Clamp(d.limit, 0, MostCount), again = d.again, Count = Mathf.Clamp(d.count, 0, MostCount), on = d.on
            };
            if (s.kind == SenseKind.Contador && s.limit < 1) s.limit = FirstCount;
            if (s.kind == SenseKind.Câmara) s.rules = SorterRules.Clean(d.rules);
            if (s.kind == SenseKind.Semáforo) { s.red.Clear(); s.red.AddRange(d.red ?? new List<int>()); s.amber.AddRange(d.amber ?? new List<int>()); }
            s.own = d.id;
            if (box != null) box.id = d.id;
            // O que já estava lido continua lido.
            if (s.kind == SenseKind.Leitor && s.on) s.read = Game.I.orders?.Current;
            if (!string.IsNullOrEmpty(d.last)) try { s.Last = ShapeText.Read(d.last); } catch (Exception e) { Debug.LogWarning("Peça vista pela câmara: " + e.Message); }
            return s;
        }

        internal SenseData Data(Vector2Int cell, int deck) => new SenseData
        {
            cell = cell, deck = deck, side = box != null ? box.rot : side + 1, kind = (int)kind, id = id, no = no, limit = limit, count = Count, on = on, again = again,
            last = Last != null ? ShapeText.Of(Last) : null, rules = rules != null ? SorterRules.Clean(rules) : null, red = new List<int>(red), amber = new List<int>(amber)
        };

        // ---------- Num tapete ----------

        /// <summary>O contador e a câmara têm um poste que assenta no chão.</summary>
        static bool Tall(SenseKind k) => k != SenseKind.Laser;

        /// <summary>Porque é que não pode ficar deste lado deste tapete, ou null.</summary>
        public static string Refuse(FactoryGrid grid, Belt b, int side, SenseKind kind)
        {
            string name = kind == SenseKind.Câmara ? "A câmara" : kind == SenseKind.Contador ? "O contador" : "O laser";
            if (b.gauge != 0) return "Nesta célula já há um ecrã";
            if (b.climb != 0) return $"{name} não se segura numa subida. Escolhe uma célula plana";
            int way = Gauge.Way(b);
            if (way < 0) return "Aqui o tapete vira ou cruza-se. Escolhe uma célula a direito";
            if ((side - way & 1) == 0) return $"{name} fica ao lado do tapete";
            if (b.row != null) return $"{name} só serve num tapete de uma célula de largura";
            if (!Tall(kind)) return null;
            if (FactoryGrid.Deck(b.cell) > 0) return $"{name} tem um poste que assenta no chão. Escolhe um tapete no chão";
            if (grid[FactoryGrid.Up(b.cell, 1)] != null || grid.Over(b.cell) != null) return "Por cima passa outro tapete";
            return null;
        }

        /// <summary>O lado onde fica melhor: o mais longe da câmara do jogo. O contador fica do lado de cá, que é para onde o mostrador está virado.</summary>
        public static int Best(FactoryGrid grid, Belt b, Vector3 looking, SenseKind kind)
        {
            if (kind == SenseKind.Contador) looking = -looking;
            int way = Mathf.Max(0, Gauge.Way(b)), one = way + 1 & 3, two = way + 3 & 3;
            float Score(int d) => Vector3.Dot(Dir.World(d), looking.normalized) - (grid[b.cell + Dir.Cell(d)] is Entity e && !(e is Belt) ? 3 : 0);
            return Score(one) >= Score(two) ? one : two;
        }

        /// <summary>O modelo tem o sensor do lado +X.</summary>
        internal static Quaternion Facing(int side) => Dir.Yaw(side + 3);

        internal void Sit(Belt b)
        {
            belt = b;
            body ??= new SenseBody(kind, b.go.transform);
            body.Root.localRotation = Facing(side);
            FactoryGrid.Paint(body.Root.gameObject, FactoryGrid.Level(b.cell));
        }

        internal void Stand(Transform root) => body = new SenseBody(kind, root);

        // ---------- O sinal ----------

        /// <summary>Uma peça entrou na célula.</summary>
        internal void Pass(PartItem item)
        {
            if (kind == SenseKind.Contador)
            {
                if (again && Count >= limit) Count = 0;
                Count = Mathf.Min(MostCount, Count + 1);
                on = Count >= limit;
            }
            else if (kind == SenseKind.Câmara)
            {
                Last = item.Shape;
                SortPieces.Note(seen, Last);
                on = Sees(Last);
            }
        }

        readonly Dictionary<PartShape, bool> known = new Dictionary<PartShape, bool>();
        string stamp;
        bool Sees(PartShape s)
        {
            if (rules.rules.Count == 0) return false;
            string now = rules.Stamp();
            if (now != stamp || known.Count > 300) { known.Clear(); stamp = now; }
            return known.TryGetValue(s, out bool yes) ? yes : known[s] = SorterRules.Fits(rules.rules[0], s);
        }

        /// <summary>Mudou-se o que se escolhe nela.</summary>
        internal void Changed()
        {
            known.Clear();
            if (kind == SenseKind.Contador) on = Count >= limit;
            else if (kind == SenseKind.Câmara) on = Last != null && Sees(Last);
        }

        /// <summary>O contador volta a zero.</summary>
        public void Zero() { Count = 0; on = false; }
        /// <summary>Carrega-se no botão.</summary>
        public void Press() { on = !on; body?.Pressed(); }

        internal void Tick(float dt, Senses all)
        {
            switch (kind)
            {
                case SenseKind.Laser:
                    Look();
                    cutFor = Cut ? cutFor + dt : 0;
                    on = Cut && cutFor >= limit;
                    break;
                case SenseKind.Contador: Look(); break;
                case SenseKind.Leitor:
                    if (Dead) break;
                    var now = Game.I.orders.Current;
                    if (now != read) (read, reading, on) = (now, Reading, false);
                    if (reading > 0 && (reading -= dt) <= 0) on = true;
                    break;
                case SenseKind.Semáforo:
                    Light = red.Exists(all.Is) ? 0 : amber.Exists(all.Is) ? 1 : 2;
                    on = Light == 0;
                    break;
            }
        }

        /// <summary>Vê se há uma peça no meio da célula, contando com as que ainda vêm da de trás ou já vão na da frente.</summary>
        void Look()
        {
            Cut = false;
            hit = -1;
            if (belt == null || belt.removed) return;
            int way = Gauge.Way(belt);
            if (way < 0) return;
            var grid = Game.I.grid;
            for (int k = -1; k <= 1; k++)
            {
                var b = k == 0 ? belt : grid[k < 0 ? belt.Behind(way) : belt.Ahead(way)] as Belt;
                if (b == null) continue;
                foreach (var r in b.on)
                {
                    float half = BeltSystem.Half(r.item, out float across);
                    if (Mathf.Abs(r.t - 0.5f + k) >= half) continue;
                    (Cut, hit) = (true, Mathf.Clamp(across, 0.03f, 0.4f));
                    return;
                }
            }
        }

        internal void Show(float dt) => body?.Show(this, dt);
    }

    /// <summary>Uma peça de automatização no chão, numa célula: o leitor de pedidos, o semáforo ou o botão.</summary>
    public sealed class SenseBox : Entity
    {
        public readonly Vector2Int cell;
        public readonly int rot;
        public readonly Sense sense;
        public override int Refund => Sense.Price(sense.kind);

        public SenseBox(SenseKind kind, Vector2Int cell, int rot, Transform parent) : this(new SenseData { kind = (int)kind, limit = 0 }, cell, rot, parent, true) { }

        internal SenseBox(SenseData d, Vector2Int cell, int rot, Transform parent, bool fresh = false)
        {
            (this.cell, this.rot) = (cell, rot & 3);
            cells.Add(cell);
            sense = fresh ? new Sense((SenseKind)d.kind, this) : Sense.From(d, this);
            go = new GameObject(Sense.Names[d.kind]);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(cell);
            go.transform.localRotation = Sense.Facing(this.rot);
            sense.Stand(go.transform);
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
        }

        public override bool CanEnter(Vector2Int c, int dir) => false;
        public override bool IsInput(Vector2Int c, int dir) => false;
        public override void Reserve(PartItem i, Vector2Int c) { }
        public override void Unreserve(PartItem i) { }
        public override void Enter(PartItem i, Vector2Int c, int dir, float overshoot) => i.Destroy();
    }

    /// <summary>De que sinais uma coisa precisa para trabalhar: todos os de on ligados, e todos os de off desligados.</summary>
    [Serializable]
    public sealed class Gate
    {
        public List<int> on = new List<int>(), off = new List<int>();
        public bool Empty => on.Count + off.Count == 0;
        public Gate Copy() => new Gate { on = new List<int>(on), off = new List<int>(off) };
    }

    /// <summary>A espera e o «segue o pedido» de uma coisa, no ficheiro. Encontra-se pela célula.</summary>
    [Serializable] public sealed class GateData { public Vector2Int cell; public int deck, follow; public Gate gate; }

    /// <summary>Os sinais todos da fábrica, e as coisas que esperam por eles.</summary>
    public sealed class Senses
    {
        readonly Game g;
        int version = -1;
        readonly List<Sense> all = new List<Sense>();
        readonly List<Entity> gated = new List<Entity>();
        public Senses(Game g) => this.g = g;

        public IReadOnlyList<Sense> All { get { Sync(); return all; } }
        public Sense Find(int id) { Sync(); return all.Find(s => s.id == id); }
        /// <summary>Este sinal está ligado? O zero é haver um problema na fábrica.</summary>
        internal bool Is(int id) => id == Sense.Trouble ? g.hud != null && g.hud.Troubles > 0 : Find(id) is Sense s && s.On;
        /// <summary>Há um leitor que já leu o pedido de agora.</summary>
        public bool Knows { get { Sync(); foreach (var s in all) if (s.Knows) return true; return false; } }
        public bool HasReader { get { Sync(); return all.Exists(s => s.kind == SenseKind.Leitor); } }

        void Sync()
        {
            if (version == g.grid.Version) return;
            version = g.grid.Version;
            all.Clear();
            gated.Clear();
            foreach (var e in g.grid.entities)
            {
                if (e is Belt { Sense: Sense s }) all.Add(s); else if (e is SenseBox x) all.Add(x.sense);
                if (e.gate != null) gated.Add(e);
            }
            foreach (var s in all) if (s.no == 0) s.no = all.Where(o => o.kind == s.kind).Max(o => o.no) + 1;
            all.Sort((a, b) => a.kind != b.kind ? a.kind.CompareTo(b.kind) : a.no.CompareTo(b.no));
        }

        /// <summary>Dá já o número a uma peça acabada de pôr.</summary>
        internal void Name() => Sync();

        internal void Tick(float dt)
        {
            Sync();
            foreach (var s in all) if (s.kind < SenseKind.Semáforo) s.Tick(dt, this);
            // As esperas não precisam de ser vistas a cada passo.
            if (g.Steps % 5 != 0) return;
            foreach (var s in all) if (s.kind == SenseKind.Semáforo) s.Tick(dt, this);
            foreach (var e in gated) Hold(e, !Open(e.gate));
        }

        internal void Show(float dt) { Sync(); foreach (var s in all) s.Show(dt); }

        /// <summary>Um sinal que já não existe não prende ninguém.</summary>
        bool Open(Gate gate)
        {
            foreach (int id in gate.on) if (Find(id) is Sense s && !s.On) return false;
            foreach (int id in gate.off) if (Find(id) is Sense s && s.On) return false;
            return true;
        }

        void Hold(Entity e, bool held)
        {
            if (e.held == held) return;
            e.held = held;
            if (!(e is Belt b)) return;
            b.Still(b.off);
        }

        /// <summary>O que falta a esta coisa para poder trabalhar.</summary>
        public string Waits(Entity e)
        {
            if (e.gate == null) return null;
            var no = e.gate.on.Select(Find).Where(s => s != null && !s.On).Select(s => (s, true)).Concat(e.gate.off.Select(Find).Where(s => s != null && s.On).Select(s => (s, false))).ToList();
            return no.Count == 0 ? null : no.Count == 1 ? $"Espera: {no[0].s.Name} {(no[0].Item2 ? "ligado" : "desligado")}" : $"Espera por {no.Count} sinais";
        }

        public void Set(Entity e, Gate gate)
        {
            e.gate = gate == null || gate.Empty ? null : gate;
            g.grid.Touch();
            // Um tapete que espera é um troço à parte, para poder parar sozinho.
            if (e is Belt) g.belts.Runs.Dirty = true;
            if (e.gate == null) Hold(e, false);
        }

        static IEnumerable<SorterRules.Cond> Conds(SorterRules r) => r.rules.SelectMany(x => x.groups).SelectMany(x => x.conds);

        // ---------- Guardar e repor ----------

        internal static int Follows(Entity e) => e is Dock d ? d.Follow : e is Feeder f ? f.Follow : 0;

        /// <summary>As peças de automatização e as esperas destas coisas, com as células contadas a partir de min.</summary>
        internal static void Pack(IEnumerable<Entity> things, Func<Vector2Int, Vector2Int> flat, List<SenseData> senses, List<GateData> gates)
        {
            foreach (var e in things)
            {
                var c = e.cells[0];
                int deck = FactoryGrid.Deck(c);
                if (e is Belt { Sense: Sense s }) senses.Add(s.Data(flat(c), deck)); else if (e is SenseBox x) senses.Add(x.sense.Data(flat(c), 0));
                if (e.gate != null || Follows(e) > 0) gates.Add(new GateData { cell = flat(c), deck = deck, follow = Follows(e), gate = e.gate?.Copy() ?? new Gate() });
            }
            // Sempre pela mesma ordem, para o ficheiro não mudar só por se abrir.
            static int Order(Vector2Int a, int up, Vector2Int b, int down) => up != down ? up.CompareTo(down) : a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x);
            senses.Sort((a, b) => Order(a.cell, a.deck, b.cell, b.deck));
            gates.Sort((a, b) => Order(a.cell, a.deck, b.cell, b.deck));
        }

        internal static bool Real(SenseData d) => Enum.IsDefined(typeof(SenseKind), d.kind);

        /// <summary>Prende ao tapete uma destas peças guardadas. Falso se ele não está lá.</summary>
        internal static bool Hang(FactoryGrid grid, SenseData d, Vector2Int cell, int turn)
        {
            if (!(grid[cell] is Belt b)) return false;
            var s = Sense.From(d);
            s.side = Mathf.Clamp(d.side - 1, 0, 3) + turn & 3;
            if (s.id <= 0) s.id = grid.NewId(); else grid.Seen(s.id);
            b.Hang(s);
            grid.Touch();
            return true;
        }

        internal static void Apply(FactoryGrid grid, GateData d, Vector2Int cell)
        {
            if (!(grid[cell] is Entity e)) return;
            e.gate = d.gate == null || d.gate.Empty ? null : d.gate.Copy();
            int follow = Mathf.Clamp(d.follow, 0, 2);
            if (e is Dock k) k.Follow = follow; else if (e is Feeder f) f.Follow = follow;
            grid.Touch();
        }

        /// <summary>Numa cópia, o que perguntava por um sinal copiado passa a perguntar pela cópia dele.</summary>
        internal static void Remap(IEnumerable<Entity> put, Dictionary<int, int> to)
        {
            int New(int id) => to.TryGetValue(id, out int n) ? n : id;
            void Each(List<int> l) { for (int i = 0; i < l.Count; i++) l[i] = New(l[i]); }
            foreach (var e in put)
            {
                if (e.gate != null) { Each(e.gate.on); Each(e.gate.off); }
                if (e is SenseBox x) { Each(x.sense.red); Each(x.sense.amber); }
                var r = e is Sorter k ? k.rules : e is Belt { Sense: { rules: not null } eye } ? eye.rules : null;
                if (r != null) foreach (var c in Conds(r)) if (c.Field == SortField.Sinal) foreach (var v in c.values) if (int.TryParse(v.key, out int id)) v.key = New(id).ToString();
            }
        }
    }

    /// <summary>
    /// O que o pedido de agora ainda precisa. As fontes e as entradas que seguem o pedido só largam o que falta: contam-se as peças que já vão a
    /// caminho, e uma que se perca é largada outra vez. Precisa de um leitor de pedidos.
    /// </summary>
    public sealed class OrderFlow
    {
        readonly Game g;
        Order of;
        /// <summary>Quantas peças vão a caminho para cada parte do pedido. As que se perdem saem da conta (ver PartItem.Destroy).</summary>
        readonly int[] coming = new int[31];
        readonly Dictionary<PartShape, bool> mine = new Dictionary<PartShape, bool>();
        /// <summary>Os materiais que já têm uma fonte ou uma entrada só para eles: quem muda de material sozinho não os larga.</summary>
        readonly HashSet<RawKind> served = new HashSet<RawKind>();
        public OrderFlow(Game g) => this.g = g;

        Order Now
        {
            get
            {
                var o = g.orders.Current;
                if (o == of) return o;
                of = o;
                mine.Clear();
                Array.Clear(coming, 0, coming.Length);
                return o;
            }
        }

        static int Parts(Order o) => Mathf.Min(31, o.partRaws?.Length ?? 1);
        static RawKind RawOf(Order o, int part) => o.partRaws == null ? o.raw : o.partRaws[part];
        int Lacks(Order o, int part) => o.quantity - o.delivered - coming[part];
        /// <summary>Peças a caminho para esta parte do pedido.</summary>
        internal int Coming(int part) => Now == null ? 0 : coming[part];

        /// <summary>Esta peça vai para a parte do pedido que mais precisa do material dela.</summary>
        internal void Tag(PartItem i, RawKind k) { int p = Next(k); if (p >= 0) Tag(i, 1 << p); }
        internal void Tag(PartItem i, int mask)
        {
            (i.asks, i.asksOf) = (mask, Now);
            for (int p = 0; p < 31; p++) if ((mask >> p & 1) != 0) coming[p]++;
        }
        internal void Drop(PartItem i) { Drop(i.asks, i.asksOf); i.asks = 0; }
        internal void Drop(int mask, Order o)
        {
            if (mask == 0 || o == null || o != Now) return;
            for (int p = 0; p < 31; p++) if ((mask >> p & 1) != 0) coming[p] = Mathf.Max(0, coming[p] - 1);
        }
        /// <summary>Duas peças que se juntam passam a ser uma, para as partes das duas.</summary>
        internal void Join(PartItem into, PartItem other)
        {
            if (other.asks == 0 || other.asksOf != Now) return;
            int had = into.asksOf == of ? into.asks : 0;
            Drop(other.asks & had, of);
            (into.asks, into.asksOf, other.asks) = (had | other.asks, of, 0);
        }

        /// <summary>A parte do pedido que mais precisa deste material, ou -1.</summary>
        internal int Next(RawKind k)
        {
            var o = Now;
            if (o == null || !g.senses.Knows) return -1;
            int best = -1, most = 0;
            for (int i = 0; i < Parts(o); i++)
                if (RawOf(o, i) == k && Lacks(o, i) is int n && n > most) (best, most) = (i, n);
            return best;
        }

        /// <summary>Vê quem tem material fixo.</summary>
        internal void Survey()
        {
            served.Clear();
            foreach (var e in g.grid.entities)
                if (e is Feeder { Follow: 1, off: false } f) served.Add(f.Kind); else if (e is Dock { Follow: 1, off: false, Stopped: false } d) served.Add(d.Wanted);
        }

        /// <summary>O material que faz falta agora, ou null. Sem free, fica no que lá está enquanto ele for preciso.</summary>
        internal RawKind? Wants(RawKind now, bool free)
        {
            if (!free && !served.Contains(now) && Next(now) >= 0) return now;
            var o = Now;
            if (o == null || !g.senses.Knows) return null;
            int best = -1, most = 0;
            for (int i = 0; i < Parts(o); i++) if (Lacks(o, i) is int n && n > most && !served.Contains(RawOf(o, i))) (best, most) = (i, n);
            return best < 0 ? (RawKind?)null : RawOf(o, best);
        }

        /// <summary>A peça é do pedido de agora, ou uma das partes dele: «1». Ou é do mesmo material: «2».</summary>
        internal bool Fits(PartShape s, string key)
        {
            var o = Now;
            if (o == null || !g.senses.Knows) return false;
            if (key == "2") return o.target.bodies.Exists(b => s.Has(b.substance)) || s.substance == o.raw.substance;
            if (mine.TryGetValue(s, out bool yes)) return yes;
            if (mine.Count > 300) mine.Clear();
            bool Ok(int part, int stage) => new OrderBook.Model { order = o, part = part, stage = stage }.Ok(s);
            yes = Ok(-1, -1);
            for (int i = 0; !yes && i < (o.parts?.Length ?? 0); i++) yes = Ok(i, -1);
            for (int i = 0; !yes && i < (o.stages?.Length ?? 0); i++) yes = Ok(-1, i);
            return mine[s] = yes;
        }
    }
}
