using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Plan = Factory.RealVault.Plan;

namespace Factory
{
    /// <summary>O que o pulmão faz às peças. Vai em número para o ficheiro: os novos entram no fim.</summary>
    public enum RackMode { Automatico, Guardar, Devolver }

    /// <summary>As medidas do pulmão, em centímetros do chão da fábrica: uma célula são 100. A caixa tem mais 100 de comprido do que length.</summary>
    public readonly struct RackSize
    {
        public readonly int length, width, height;
        public RackSize(int length, int width, int height) =>
            (this.length, this.width, this.height) = (Mathf.Clamp(length, 100, 300), Mathf.Clamp(width, 100, 300), Mathf.Clamp(height, 210, 500));
        public static readonly int[] Lengths = { 100, 200, 300 }, Widths = { 100, 150, 200, 250, 300 }, Heights = { 210, 230, 300, 350, 400, 450, 500 };
        public static readonly RackSize First = new RackSize(200, 200, 230);
        /// <summary>Células que ocupa, com o tapete à frente da caixa: ao comprido e de lado.</summary>
        public int CellsLong => 1 + Mathf.CeilToInt(length / 100f - 0.001f);
        public int CellsWide => 1 + Mathf.CeilToInt(width / 100f - 0.001f);
        /// <summary>Andares por onde passa: o de cima só conta quando chega à laje dele.</summary>
        public int Floors { get { float up = height / 100f - (Lift.LevelHeight - 0.14f); return up <= 0.001f ? 1 : 1 + Mathf.CeilToInt(up / Lift.LevelHeight); } }
        internal Plan Case => new Plan(CellsLong, width / 100f, height / 100f);

        /// <summary>Quantas peças deste tamanho leva, em metros: x largura, y altura, z comprimento. Dá o mesmo se vierem atravessadas.</summary>
        internal int Count(Vector3 p) => Mathf.Clamp(Mathf.Max(Rows(p.x, p.y, p.z), Rows(p.z, p.y, p.x)), 1, BufferRack.Most);
        /// <summary>As contas de uma estante com estas medidas: filas, prateleiras de 5 em 5 cm, e peças em cada fila.</summary>
        int Rows(float x, float y, float z)
        {
            int lanes = Mathf.FloorToInt((width / 100f - 0.0795f) / (Mathf.Max(x, 0.2f) + 0.05f));
            float pitch = Mathf.Max(0.25f, Mathf.Ceil((y + 0.09f) / 0.05f - 0.001f) * 0.05f), left = height / 100f - BeltPath.Top - y - 0.12f;
            int shelves = left < -0.0005f ? 0 : Mathf.FloorToInt((left + 0.0005f) / pitch) + 1;
            return lanes * shelves * Mathf.Max(0, Mathf.FloorToInt((length / 100f - 0.0845f) / (z + 0.03f)));
        }
    }

    /// <summary>
    /// O pulmão: uma caixa fechada com um tapete à frente. Guarda peças quando a linha está parada e devolve-as quando volta a haver
    /// lugar, a primeira que entrou primeiro. Um empurrador mete-as pela portinhola da entrada e umas tiras tiram-nas pela da saída.
    /// Lá dentro não há peças, só a conta do que cada uma era. Aceita um só tipo: o da primeira que entra, até ficar vazio. As outras,
    /// e todas quando está cheio, seguem em frente. O desenho é o RealVault.
    /// </summary>
    public sealed class BufferRack : Entity, IEmitter
    {
        /// <summary>O máximo de peças, por mais pequenas que sejam.</summary>
        public const int Most = 300;
        /// <summary>Ao longo do tapete, z = 0 é onde acaba a primeira célula. In é o meio da portinhola da entrada.</summary>
        const float Speed = 1, Apart = 0.06f, In = -0.5f, Clear = 0.02f;
        /// <summary>Segundos com o tapete dele parado até começar a guardar.</summary>
        const float Patience = 0.7f;
        /// <summary>O empurrador: chegar-se à peça, metê-la e voltar. E quanto demora uma a sair, e a velocidade das tiras a subir.</summary>
        const float Close = 0.2f, Shove = 0.55f, Return = 0.35f, Coming = 1.1f, Pop = 0.11f;
        /// <summary>A peça maior que passa nas portinholas: meio comprimento e altura.</summary>
        const float DoorHalf = RealVault.DoorHalf - 0.005f, DoorHigh = RealVault.DoorTop - BeltPath.Top - 0.01f;
        public static readonly string[] Modes = { "Automático", "Só guardar", "Devolver tudo" };

        /// <summary>Uma peça à vista: o meio dela em baixo, nas medidas do modelo, com a altura a contar dos rolos.</summary>
        internal sealed class Go
        {
            public PartItem item;
            public Vector3 at;
            public float half, wide, u;
        }
        /// <summary>O que se sabe de uma peça guardada: é só isto que existe dentro da caixa.</summary>
        sealed class Record
        {
            public PartShape shape;
            public float heat, share, twist;
            public long since;
            public CheckerLog.Ticket ticket;
            public int asks;
            public Order asksOf;
            public (Mesh mesh, Material[] mats, Quaternion turn)? marks;
            /// <summary>Lá dentro também arrefece.</summary>
            public float Heat => heat <= 21 ? 20 : 20 + (heat - 20) * Mathf.Exp(-(Game.I.Steps - since) * Game.SimStep / Balance.Cooling);
        }

        public readonly Vector2Int cell;
        public readonly int rot;
        public readonly RackSize size;
        readonly int paid;
        public RackMode Mode { get; private set; }

        readonly RackBody body;
        /// <summary>As guardadas, pela ordem em que saem.</summary>
        readonly List<Record> kept = new List<Record>();
        /// <summary>O tipo que aceita, ou null se está vazio; e o tamanho para que está feita a conta.</summary>
        PartShape kind;
        Vector3 fit = Cube;
        readonly Dictionary<PartShape, bool> alike = new Dictionary<PartShape, bool>();
        /// <summary>As que vão no tapete dele, com a da frente primeiro.</summary>
        readonly List<Go> line = new List<Go>();
        /// <summary>A que o empurrador leva, as que já passaram a portinhola, e a que está a sair.</summary>
        Go pushed, leaving;
        readonly List<Go> inside = new List<Go>();
        float push, lift = -RealVault.Sunk;
        PartItem reserved;
        /// <summary>A que acabou de sair: a seguinte não lhe toca enquanto ela estiver perto.</summary>
        PartItem gone;
        Entity next;
        float still;
        long asked = -1000;

        float Last => size.CellsLong - 1;
        /// <summary>O meio da portinhola da saída.</summary>
        float Out => size.CellsLong - 1.5f;

        public Vector2Int OutCell => cell + Dir.Cell(rot) * size.CellsLong;
        public Vector2Int FeedCell => cell - Dir.Cell(rot);
        public override int Refund => paid;
        public override bool Leaving => next != null;
        /// <summary>Quantas tem, quantas cabem, e o que se vê no tapete dele.</summary>
        public int Kept => kept.Count;
        public int Room { get; private set; }
        public int Riding => line.Count + inside.Count + (pushed != null ? 1 : 0) + (leaving != null ? 1 : 0);
        public bool Busy => push > 0 || inside.Count > 0 || leaving != null || line.Count > 0 && still <= 0;
        /// <summary>O tapete dele está parado por não haver lugar à saída.</summary>
        public bool Blocked => still > Patience;
        public bool Full => kept.Count >= Room;
        /// <summary>A última que chegou não é do tipo que ele aceita, e está parada.</summary>
        public bool Stranger => Blocked && line.Count > 0 && !Serves(line[line.Count - 1]);
        /// <summary>Quanto está ocupado, de 0 a 1.</summary>
        public float Filled => kept.Count / (float)Mathf.Max(1, Room);
        public bool Storing => pushed != null || inside.Count > 0;
        public bool Giving => leaving != null;

        // ---------- Sítio ----------

        /// <summary>As células no andar dele. A primeira é por onde as peças entram; o tapete segue a direito e a caixa fica à esquerda.</summary>
        public static List<Vector2Int> Footprint(Vector2Int cell, int rot, RackSize s)
        {
            var l = new List<Vector2Int>();
            for (int j = 0; j < s.CellsWide; j++) for (int i = 0; i < s.CellsLong; i++) l.Add(cell + Dir.Cell(rot) * i + Dir.Cell(rot + 3) * j);
            return l;
        }
        /// <summary>As dos andares de cima por onde passa: só a caixa. Onde não há piso não conta.</summary>
        public static List<Vector2Int> Above(Vector2Int cell, int rot, RackSize s)
        {
            var l = new List<Vector2Int>();
            for (int n = 1; n < s.Floors; n++)
                for (int j = 1; j < s.CellsWide; j++) for (int i = 0; i < s.CellsLong; i++)
                {
                    var c = FactoryGrid.On(n, cell + Dir.Cell(rot) * i + Dir.Cell(rot + 3) * j);
                    if (FactoryGrid.Inside(c)) l.Add(c);
                }
            return l;
        }
        /// <summary>As células mudam quando se compra ou se devolve um piso por cima.</summary>
        internal void Sit()
        {
            cells.Clear();
            cells.AddRange(Footprint(cell, rot, size));
            cells.AddRange(Above(cell, rot, size));
        }
        /// <summary>Passa por este andar, que não é o dele.</summary>
        public bool Pierces(int level) => cells.Exists(c => FactoryGrid.Level(c) == level) && FactoryGrid.Level(cell) != level;
        /// <summary>A caixa toca nos tubos do teto?</summary>
        public static bool HighAt(Vector2Int at, Vector2Int cell, int rot, RackSize s) => s.height > 210 && Footprint(cell, rot, s).IndexOf(at) >= s.CellsLong;

        /// <summary>Buraco que precisa nos pisos de cima, em x e z do mundo.</summary>
        public Rect Hole
        {
            get
            {
                Vector3 a = World(new Vector3(-0.48f, 0, -1.02f)), b = World(new Vector3(-0.52f - size.width / 100f, 0, Last + 0.02f));
                return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
            }
        }

        /// <summary>Das medidas dele para o mundo: x a contar do meio do tapete.</summary>
        Vector3 World(Vector3 p) => FactoryGrid.World(cell) + Dir.World(rot) * (p.z + 0.5f) + Dir.World(rot + 1) * p.x + Vector3.up * p.y;

        // ---------- Montar ----------

        static readonly Vector3 Cube = Vector3.one * PartItem.Scale;

        public BufferRack(Vector2Int cell, int rot, RackSize size, Transform parent, int? cost = null)
        {
            (this.cell, this.rot, this.size, paid) = (cell, rot & 3, size, cost ?? Price(size));
            Sit();
            go = new GameObject("Pulmão");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(cell);
            go.transform.localRotation = Dir.Yaw(rot);
            body = new RackBody(go.transform, size);
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
            Room = size.Count(fit);
            Tell();
        }

        public static int Price(RackSize s) => Balance.RackPrice(s.length / 100f * s.width / 100f * s.height / 100f);

        /// <summary>Só o aspeto, para as fotografias e para o que se tem na mão.</summary>
        public static void Look(RackSize s, Transform root)
        {
            var b = new RackBody(root, s, false);
            b.Tell(0, s.Count(Cube), 0);
            b.Look(true);
        }

        /// <summary>Quantas destas peças leva um pulmão com estas medidas.</summary>
        public static int CountOf(RackSize s, PartShape p) => s.Count(p.size * PartItem.Scale);

        public void Set(RackMode m) => Mode = m;

        // ---------- Gravar ----------

        internal BufferRack(FactoryData.RackData d, Vector2Int cell, int rot, Transform parent)
            : this(cell, rot, new RackSize(d.length, d.width, d.height), parent, Mathf.Max(0, d.paid))
        {
            id = d.id;
            Mode = (RackMode)Mathf.Clamp(d.mode, 0, Modes.Length - 1);
            var read = new PartShape[d.shapes?.Count ?? 0];
            foreach (var p in d.parts ?? new List<FactoryData.RackPart>())
            {
                if (p.s < 0 || p.s >= read.Length) continue;
                var shape = read[p.s] ??= ShapeText.Read(d.shapes[p.s]);
                if (p.lane >= 0) { kept.Add(new Record { shape = shape, heat = p.heat, share = p.share, twist = p.twist, since = Game.I.Steps }); continue; }
                var g = Make(new PartItem(shape, parent) { twist = p.twist });
                (g.item.Heat, g.item.share) = (p.heat, p.share);
                g.at.z = Mathf.Min(p.z, Last - Clear - g.half);
                line.Add(g);
                Put(g);
            }
            line.Sort((a, b) => b.at.z.CompareTo(a.at.z));
            Settle();
            Tell();
        }

        /// <summary>
        /// Os pulmões de antes podiam ter peças de vários tipos: passa a aceitar o que tem mais, e as outras são as primeiras a sair.
        /// </summary>
        void Settle()
        {
            if (kept.Count == 0) return;
            PartShape best = null;
            int most = 0;
            var seen = new List<PartShape>();
            foreach (var k in kept)
            {
                if (seen.Exists(s => Same(s, k.shape))) continue;
                seen.Add(k.shape);
                int n = kept.FindAll(o => Same(k.shape, o.shape)).Count;
                if (n > most) (most, best) = (n, k.shape);
            }
            Accept(best);
            if (seen.Count == 1) return;
            var others = kept.FindAll(k => !Alike(k.shape));
            kept.RemoveAll(k => !Alike(k.shape));
            kept.InsertRange(0, others);
        }

        /// <summary>O que se guarda dele. A que está a entrar conta como já lá dentro, e a que está a sair também.</summary>
        internal FactoryData.RackData Data(Vector2Int at)
        {
            var d = new FactoryData.RackData { cell = at, rot = rot, length = size.length, width = size.width, height = size.height, mode = (int)Mode, paid = paid, id = id, fit = fit };
            var seen = new Dictionary<PartShape, int>();
            var texts = new Dictionary<string, int>();
            void Add(PartShape shape, float heat, float share, float twist, int lane, float z)
            {
                if (!seen.TryGetValue(shape, out int s))
                {
                    string t = ShapeText.Of(shape);
                    if (!texts.TryGetValue(t, out s)) { texts[t] = s = d.shapes.Count; d.shapes.Add(t); }
                    seen[shape] = s;
                }
                d.parts.Add(new FactoryData.RackPart { s = s, lane = lane, z = z, heat = heat, share = share, twist = twist });
            }
            void Seen(Go g, int lane, float z) => Add(g.item.Shape, g.item.Heat, g.item.share, g.item.twist, lane, z);
            if (leaving != null) Seen(leaving, 0, 0);
            foreach (var k in kept) Add(k.shape, k.Heat, k.share, k.twist, 0, 0);
            foreach (var g in inside) Seen(g, 0, 0);
            if (pushed != null) Seen(pushed, 0, 0);
            foreach (var g in line) Seen(g, -1, g.at.z);
            return d;
        }

        // ---------- O tipo ----------

        static Go Make(PartItem i)
        {
            i.offset = Vector3.zero;
            i.Halves(out float along, out float across);
            return new Go { item = i, half = along, wide = across };
        }
        static Vector3 Box(PartShape s) => s.size * PartItem.Scale;

        /// <summary>A mesma peça, venha virada como vier. Uma com mais um furo, ou de outra cor, já é outra.</summary>
        internal static bool Same(PartShape a, PartShape b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (Mathf.Abs(a.volume - b.volume) > 0.001f * Mathf.Max(a.volume, b.volume)) return false;
            if (ShapeText.Of(a) == ShapeText.Of(b)) return true;
            return Bending.Cracked(a) == Bending.Cracked(b) && Order.SameMaterials(a, b) && Order.SameColours(a, b) && a.Similarity(b) >= 0.985f;
        }
        bool Alike(PartShape s)
        {
            if (kind == null) return true;
            if (alike.TryGetValue(s, out bool yes)) return yes;
            if (alike.Count > 200) alike.Clear();
            return alike[s] = Same(kind, s);
        }
        void Accept(PartShape s)
        {
            if (kind == s) return;
            kind = s;
            alike.Clear();
            if (s != null) fit = Box(s);
            body.Sample(s);
        }
        /// <summary>É do tipo dele e passa na portinhola?</summary>
        bool Serves(Go g) => g.half <= DoorHalf && g.item.HalfHeight * 2 <= DoorHigh && Alike(g.item.Shape);
        /// <summary>Esta é para guardar, se lá chegar?</summary>
        bool Wants(Go g) => Mode != RackMode.Devolver && Serves(g) && (kind == null ? pushed == null && inside.Count == 0 : kept.Count + inside.Count + (pushed != null ? 1 : 0) < Room);

        // ---------- Entrar e sair ----------

        /// <summary>Onde para uma peça com a fila toda parada à frente dela.</summary>
        float Rest(float half, ref float front) { float z = Mathf.Min(Last - Clear - half, front - half); front = z - half - Apart; return z; }
        /// <summary>Até onde pode ir a frente da primeira peça: a que acabou de sair pode ter ficado parada à porta.</summary>
        float Outside()
        {
            if (gone == null) return Last + 9;
            Vector3 far = gone.t ? gone.t.position - World(Vector3.zero) : Vector3.one * 99;
            float on = Vector3.Dot(far, Dir.World(rot)), side = Mathf.Abs(Vector3.Dot(far, Dir.World(rot + 1)));
            gone.Halves(out float along, out float across);
            if (on > Last + 2 || on < Last - 0.5f || side > across + 0.35f || Mathf.Abs(far.y) > 1.2f) { gone = null; return Last + 9; }
            return on - along - Apart;
        }
        float Behind(Go door, float at, float least) => at - Mathf.Max(door.half, least) - Apart;
        /// <summary>As n primeiras deixam lugar para mais uma à frente da portinhola da entrada?</summary>
        bool Fits(float half, int n)
        {
            float front = Outside();
            // A que já tem lugar lá fora pode parar logo à saída: um tapete com a fila cheia não anda.
            if (next != null && n > 0) front = Last - line[0].half - Apart;
            for (int i = next != null ? 1 : 0; i < n; i++) Rest(line[i].half, ref front);
            if (leaving != null) front = Mathf.Min(front, Behind(leaving, Out, 0.22f));
            return Rest(half, ref front) - half >= Clear;
        }
        /// <summary>Fica à frente da portinhola: para ser guardada já, ou porque adiante não tem lugar.</summary>
        bool Holds(Go g, int i) => g.at.z <= In + 1e-4f && Wants(g) && (Mode == RackMode.Guardar || !Fits(g.half, i));

        /// <summary>Pode entrar uma peça deste comprimento, sem ficar com um pé no tapete de trás?</summary>
        bool Enters(float half)
        {
            if (off || reserved != null || push > 0) return false;
            float front = Outside();
            for (int i = 0; i < line.Count; i++)
            {
                var g = line[i];
                if (i == 0 && next != null) { front = Last - g.half - Apart; continue; }
                if (leaving != null && g.at.z < Out) front = Mathf.Min(front, Behind(leaving, Out, 0.22f));
                float z = Mathf.Min(Last - Clear - g.half, front - g.half);
                if (Holds(g, i)) z = Mathf.Min(z, In);
                front = Mathf.Max(z, g.at.z) - g.half - Apart;
            }
            if (leaving != null) front = Mathf.Min(front, Behind(leaving, Out, 0.22f));
            float most = -1 + half;
            return front - half >= most + Clear && (line.Count == 0 || line[line.Count - 1].at.z - line[line.Count - 1].half - Apart > most);
        }

        public bool EmitsTo(Vector2Int c, int dir) => dir == rot && c == OutCell;
        public override bool IsInput(Vector2Int c, int dir) => c == cell && dir == rot;
        public override bool CanEnter(Vector2Int c, int dir) => IsInput(c, dir) && Enters(Mathf.Min(fit.z / 2, DoorHalf));
        public override bool HasRoom(PartItem i, Vector2Int c, int dir)
        {
            if (!IsInput(c, dir)) return false;
            asked = Game.I.Steps;
            i.Halves(out float along, out _);
            return Enters(along);
        }
        /// <summary>Há uma peça à porta.</summary>
        bool Waiting => Game.I.Steps - asked < 25;

        public override void Reserve(PartItem i, Vector2Int c) => reserved = i;
        public override void Unreserve(PartItem i) { if (reserved == i) reserved = null; }

        public override void Enter(PartItem i, Vector2Int c, int dir, float overshoot)
        {
            reserved = null;
            var g = Make(i);
            g.at.z = -1 + overshoot;
            line.Add(g);
            Put(g);
        }

        public override void OnRemoved()
        {
            if (next != null && !next.removed && line.Count > 0) next.Unreserve(line[0].item);
            next = null;
            foreach (var g in Seen()) g.item.Destroy();
            line.Clear();
            inside.Clear();
            foreach (var k in kept) Game.I.flow.Drop(k.asks, k.asksOf);
            kept.Clear();
            (pushed, leaving) = (null, null);
            body.Dispose();
        }
        IEnumerable<Go> Seen()
        {
            foreach (var g in line) yield return g;
            foreach (var g in inside) yield return g;
            if (pushed != null) yield return pushed;
            if (leaving != null) yield return leaving;
        }

        // ---------- Andamento ----------

        void Put(Go g) => g.item.t.SetPositionAndRotation(World(new Vector3(g.at.x, BeltPath.Top + g.at.y + g.item.HalfHeight, g.at.z)), Dir.Yaw(rot) * Quaternion.Euler(0, g.item.twist, 0));

        public override void Tick(float dt)
        {
            if (!off || next != null) Ride(dt);
            else still = 0;
            if (off) { Tell(); return; }
            Store(dt);
            Give(dt);
            if (push > 0 || inside.Count > 0 || leaving != null || lift > -RealVault.Sunk) body.Stir();
            body.Pose(PadX(), lift);
            body.Swing(dt, pushed, inside, leaving);
            Tell();
        }
        void Tell() => body.Tell(kept.Count, Room = Mathf.Max(kept.Count, size.Count(fit)), off ? 2 : Full ? 1 : 0);

        /// <summary>O tapete à frente da caixa: as peças seguem, encostam e saem.</summary>
        void Ride(float dt)
        {
            float move = Speed * dt, front = Outside();
            if (next != null && next.removed) next = null;
            if (line.Count == 0) still = 0;
            for (int i = 0; i < line.Count; i++)
            {
                var g = line[i];
                if (leaving != null && g.at.z < Out) front = Mathf.Min(front, Behind(leaving, Out, 0.22f));
                if (g.at.z <= In + 1e-4f)
                {
                    if (pushed != null) front = Mathf.Min(front, Behind(pushed, In, RealVault.PadHalf));
                    // Com a pá de fora ninguém passa por baixo da viga.
                    else if (push > 0) front = Mathf.Min(front, In - RealVault.PadHalf - Apart);
                }
                float most = front - g.half, rest = Last - Clear - g.half;
                if (Holds(g, i)) most = Mathf.Min(most, In);
                float z = Mathf.Max(g.at.z, Mathf.Min(g.at.z + move, most));
                if (i == 0)
                {
                    if (next == null && z > rest && !Ahead(g.item)) z = Mathf.Max(g.at.z, rest);
                    still = z - g.at.z < 1e-5f && z > 0 && leaving == null ? still + dt : 0;
                }
                front = z - g.half - Apart;
                if (z == g.at.z) continue;
                g.at.z = z;
                Put(g);
            }
            if (line.Count == 0 || line[0].at.z < Last || next == null) return;
            var first = line[0];
            line.RemoveAt(0);
            var to = next;
            next = null;
            // O tapete pode ter sido virado enquanto a peça saía.
            if (!to.IsInput(OutCell, rot)) { to.Unreserve(first.item); first.item.Destroy(); }
            else { to.Enter(first.item, OutCell, rot, first.at.z - Last); gone = first.item; }
        }

        /// <summary>Guarda lugar para a peça no que está à saída. Falso se não há.</summary>
        bool Ahead(PartItem item)
        {
            var e = Game.I.grid[OutCell];
            if (off || e == null || e.off || !e.HasRoom(item, OutCell, rot)) return false;
            if (!e.Takes(item, OutCell)) { e.Refuse(item, OutCell); return false; }
            e.Reserve(item, OutCell);
            next = e;
            return true;
        }

        /// <summary>Onde está a face da pá: chega-se à peça, mete-a na portinhola e volta.</summary>
        float PadX()
        {
            if (push <= 0) return RealVault.Home;
            if (push < Close) return Mathf.SmoothStep(RealVault.Home, touch, push / Close);
            if (push < Close + Shove) return Mathf.SmoothStep(touch, RealVault.Full, (push - Close) / Shove);
            return Mathf.SmoothStep(RealVault.Full, RealVault.Home, (push - Close - Shove) / Return);
        }
        float touch;

        /// <summary>O empurrador, e as que já passaram a portinhola: o tapete de dentro leva-as até deixarem de se ver, e aí contam-se.</summary>
        void Store(float dt)
        {
            if (push > 0)
            {
                push += dt;
                if (pushed != null)
                {
                    pushed.at.x = Mathf.Min(pushed.at.x, PadX() - pushed.wide);
                    Put(pushed);
                    if (push >= Close + Shove) { inside.Add(pushed); pushed = null; }
                }
                if (push >= Close + Shove + Return) push = 0;
            }
            else
            {
                int i = line.FindIndex(g => Mathf.Abs(g.at.z - In) < 1e-4f);
                if (i >= 0 && Holds(line[i], i) && (Mode == RackMode.Guardar || Blocked))
                {
                    pushed = line[i];
                    line.RemoveAt(i);
                    (push, touch) = (1e-4f, pushed.wide);
                    if (kind == null) Accept(pushed.item.Shape);
                }
            }
            for (int i = inside.Count - 1; i >= 0; i--)
            {
                var g = inside[i];
                g.u = Mathf.Min(1, g.u + dt * 6);
                g.at.x -= Speed * 1.3f * g.u * dt;
                Put(g);
                if (g.at.x - g.wide > RealVault.Deep + 0.02f) continue;
                inside.RemoveAt(i);
                Keep(g.item);
            }
        }

        void Keep(PartItem i)
        {
            var k = new Record { shape = i.Shape, heat = i.Heat, share = i.share, twist = i.twist, since = Game.I.Steps, ticket = i.ticket, marks = i.Marks, asks = i.asks, asksOf = i.asksOf };
            // Chegou atravessada: sai virada como as outras.
            Vector3 a = Box(kind), b = Box(k.shape);
            bool Near(float x, float y) => Mathf.Abs(x - y) < 0.004f;
            if (Mathf.Abs(k.twist) < 1 && Near(a.x, b.z) && Near(a.z, b.x) && !Near(a.x, a.z))
            {
                k.shape = Processor.QuarterTurn(k.shape, 1);
                if (k.marks is var (mesh, mats, turn)) k.marks = (mesh, mats, Quaternion.Euler(0, 90, 0) * turn);
            }
            kept.Add(k);
            // Continua a contar para o pedido, aqui guardada.
            i.asks = 0;
            i.Destroy();
        }

        /// <summary>É altura de devolver uma?</summary>
        bool Ready()
        {
            if (kept.Count == 0 || Mode == RackMode.Guardar || lift > -RealVault.Sunk + 1e-4f) return false;
            if (Mode == RackMode.Automatico && (Waiting || still > 0 || reserved != null || push > 0 || line.Exists(g => g.at.z < Out))) return false;
            var k = kept[0];
            bool side = Mathf.Abs(Mathf.Abs(k.twist) - 90) < 45;
            float half = (side ? k.shape.size.x : k.shape.size.z) * 0.5f * PartItem.Scale, room = Mathf.Max(half, 0.22f) + Apart;
            return Outside() >= Out + half && !line.Exists(g => g.at.z + g.half > Out - room && g.at.z - g.half < Out + half + Apart);
        }

        /// <summary>À saída as tiras sobem entre os rolos, trazem a peça até ao meio do tapete e descem.</summary>
        void Give(float dt)
        {
            if (leaving == null && Ready())
            {
                var k = kept[0];
                kept.RemoveAt(0);
                var i = new PartItem(k.shape, go.transform.parent) { twist = k.twist, ticket = k.ticket };
                (i.Heat, i.share) = (k.Heat, k.share);
                (i.asks, i.asksOf) = (k.asks, k.asksOf);
                if (k.marks is var (mesh, mats, turn)) { i.Mark(mesh, mats); i.TurnMarks(turn); }
                leaving = Make(i);
                leaving.at = new Vector3(RealVault.Deep + leaving.wide + 0.03f, 0, Out);
                FactoryGrid.Paint(i.t.gameObject, FactoryGrid.Level(cell));
                if (kept.Count == 0 && inside.Count == 0 && pushed == null) Accept(null);
            }
            const float up = RealVault.Rise - RealVault.Sunk, down = -RealVault.Sunk;
            lift = Mathf.MoveTowards(lift, leaving != null && leaving.u < 1 ? up : down, Pop * dt);
            if (leaving == null) return;
            var g = leaving;
            if (lift >= up - 1e-4f || g.u >= 1) g.u = Mathf.Min(1, g.u + dt / Coming);
            g.at.x = Mathf.Lerp(RealVault.Deep + g.wide + 0.03f, 0, Glide(g.u));
            g.at.y = Mathf.Max(0, lift);
            if (g.u >= 1 && lift <= 0)
            {
                g.at.y = 0;
                leaving = null;
                int i = line.FindIndex(o => o.at.z < g.at.z);
                line.Insert(i < 0 ? line.Count : i, g);
            }
            Put(g);
        }
        /// <summary>Arranca e trava devagar, a direito no meio.</summary>
        static float Glide(float u) => u < 0.25f ? u * u / 0.375f : u > 0.75f ? 1 - (1 - u) * (1 - u) / 0.375f : (u - 0.125f) / 0.75f;

        // ---------- Para os ensaios ----------

        /// <summary>As que se veem. As que já estão guardadas só se contam: ver Stock.</summary>
        internal override IEnumerable<PartItem> Pieces => Everything();
        internal IEnumerable<PartItem> Everything() { foreach (var g in Seen()) yield return g.item; }
        /// <summary>As formas guardadas, pela ordem em que saem, e quantos graus têm agora.</summary>
        internal IEnumerable<(PartShape shape, float heat)> Stock() { foreach (var k in kept) yield return (k.shape, k.Heat); }
        internal PartShape Kind => kind;
        internal string State => $"empurra {push:0.00} a sair {leaving != null} parado {still:0.0} seguinte {next != null} reservada {reserved != null} fora {Outside():0.00} fila {string.Join(" ", line.ConvertAll(g => g.at.z.ToString("0.00")))}";
        internal (int percent, int light) Reads => body.Reads;
        internal float Lifted => lift;
    }

    /// <summary>O desenho de um pulmão e o que nele se mexe. Só se acerta quando alguém o vê.</summary>
    sealed class RackBody
    {
        sealed class Flap { public Transform t; public float a, v; }

        readonly Transform t, pad, pull, niche;
        readonly Part.Group g = new Part.Group();
        readonly Plan plan;
        readonly Transform[] still = new Transform[2], glow = new Transform[3];
        readonly Flap[][] flaps = { new Flap[RealVault.Strips], new Flap[RealVault.Strips] };
        readonly bool[] stirred = new bool[2];
        readonly VaultPanel panel;
        readonly Vector3 middle;
        readonly float round;
        int lamp = -1, has, fits;
        float padX = RealVault.Home, lift = -RealVault.Sunk;
        bool stale = true;

        internal RackBody(Transform root, RackSize size, bool? cut = null)
        {
            var p = plan = size.Case;
            t = new GameObject("Modelo").transform;
            t.SetParent(root, false);
            // A origem do modelo é o meio do tapete e da caixa; a do pulmão é o meio da primeira célula.
            t.localPosition = new Vector3(0, 0, (size.CellsLong - 1) / 2f);
            t.gameObject.layer = root.gameObject.layer;
            Show("corpo " + p.Key, k => RealVault.Body(k.On, p));
            pad = Show("empurrador", k => RealVault.Pusher(k.On));
            pull = Show("tiras", k => RealVault.Pull(k.On));
            for (int d = 0; d < 2; d++)
            {
                float mid = d == 0 ? p.In : p.Out;
                still[d] = Show("cortina", k => RealVault.Closed(k.On));
                still[d].localPosition = new Vector3(0, 0, mid);
                for (int i = 0; i < RealVault.Strips; i++)
                {
                    var f = flaps[d][i] = new Flap { t = Show("tira", k => RealVault.Strip(k.On)) };
                    f.t.localPosition = new Vector3(RealVault.Curtain, RealVault.Hinge, mid + RealVault.StripZ(i));
                    f.t.gameObject.SetActive(false);
                }
            }
            for (int i = 0; i < 3; i++) { int w = i; glow[i] = Show("luz " + i, k => RealVault.Glow(k.On, w)); glow[i].localPosition = p.Beacon; glow[i].gameObject.SetActive(false); }
            niche = Kit.Show("Montra", t, null).transform;
            var r = niche.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.SetShaderUserValue(1);
            g.Near(r);
            Crowd.Alone(r);
            var wall = new GameObject("Ecrã").transform;
            wall.SetParent(t, false);
            wall.gameObject.layer = t.gameObject.layer;
            (wall.localPosition, wall.localRotation) = (VaultPanel.At, VaultPanel.Turn);
            panel = new VaultPanel(wall);
            Crowd.Alone(panel.Screen);
            Move();
            // Se passa para o andar de cima, cada andar só mostra a parte dele.
            if (cut ?? size.Floors > 1) g.Dress(Storey.Of, new HashSet<Transform>(glow));
            g.Close(t.gameObject);
            middle = new Vector3(-p.Wide / 2, p.High / 2, 0);
            round = new Vector3(p.Wide + 1, p.High, p.Long).magnitude / 2 + 0.5f;
            Sample(null);
            t.gameObject.AddComponent<RackLook>().body = this;
        }

        Transform Show(string n, System.Action<RealSaw.Link> make) => Part.Get("Pulmão, " + n, make).Show(t, g);

        internal void Dispose()
        {
            panel.Dispose();
            Object.Destroy(t.gameObject);
        }

        /// <summary>A peça da montra: a que ele aceita, em pequeno. Vazio, não tem nenhuma.</summary>
        internal void Sample(PartShape s)
        {
            niche.gameObject.SetActive(s != null);
            if (s == null) return;
            niche.GetComponent<MeshFilter>().sharedMesh = s.Mesh;
            niche.GetComponent<MeshRenderer>().sharedMaterials = Mats.ForShape(s);
            float k = 0.19f / Mathf.Max(s.size.x, s.size.y, s.size.z);
            niche.localScale = Vector3.one * k;
            niche.localPosition = plan.Niche + Vector3.up * (s.size.y * k / 2);
            niche.localRotation = Quaternion.Euler(0, -24, 0);
        }

        /// <summary>O ecrã e a luz de cima: 0 verde, 1 vermelha, 2 apagada.</summary>
        internal void Tell(int has, int fits, int which)
        {
            if (has != this.has || fits != this.fits) panel.Set(this.has = has, this.fits = fits);
            if (which == lamp) return;
            lamp = which;
            for (int i = 0; i < 3; i++) glow[i].gameObject.SetActive(i == which);
        }
        /// <summary>Para os ensaios: o que se lê no ecrã e a cor da luz de cima.</summary>
        internal (int percent, int light) Reads => (VaultPanel.Percent((int)panel.Reading(0), (int)panel.Reading(1)), lamp);

        internal void Stir() => stale = true;
        internal void Pose(float pad, float up) => (padX, lift) = (pad, up);

        /// <summary>
        /// As cortinas: cada tira é um pêndulo que não pode entrar na peça. Pousa na aresta de cima e arrasta por cima dela, para o
        /// lado para onde a peça vai. Positivo é para dentro da caixa.
        /// </summary>
        internal void Swing(float dt, BufferRack.Go pushed, List<BufferRack.Go> inside, BufferRack.Go leaving)
        {
            for (int d = 0; d < 2; d++)
            {
                bool any = d == 0 ? pushed != null || inside.Count > 0 : leaving != null;
                if (!any && !stirred[d]) continue;
                bool move = false;
                int side = d == 0 ? 1 : -1;
                for (int i = 0; i < RealVault.Strips; i++)
                {
                    var f = flaps[d][i];
                    float z = RealVault.StripZ(i), need = 0;
                    if (d == 1) { if (leaving != null) need = Lean(leaving, z, side); }
                    else
                    {
                        if (pushed != null) need = Lean(pushed, z, side);
                        foreach (var o in inside) need = Mathf.Max(need, Lean(o, z, side));
                    }
                    f.v += (-22 * Mathf.Sin(f.a) - 5.5f * f.v) * dt;
                    f.a += f.v * dt;
                    if (need > 0 && f.a * side < need) (f.a, f.v) = (need * side, 0);
                    // Do lado de onde vem, a peça que ainda lá está não a deixa voltar para trás.
                    if (need <= 0 && f.a * side < 0) { f.a = 0; f.v *= -0.2f; }
                    if (need <= 0 && Mathf.Abs(f.a) < 0.004f && Mathf.Abs(f.v) < 0.03f) (f.a, f.v) = (0, 0);
                    move |= f.a != 0;
                }
                stale = true;
                stirred[d] = move;
            }
        }
        /// <summary>Quanto uma tira tem de abrir para não entrar nesta peça.</summary>
        static float Lean(BufferRack.Go g, float z, int side)
        {
            if (Mathf.Abs(z) > g.half + RealVault.StripWide / 2) return 0;
            // Quanto a frente da peça já passou o plano da cortina, e quanto falta à traseira para lá chegar.
            float p = side > 0 ? RealVault.Curtain - (g.at.x - g.wide) : g.at.x + g.wide - RealVault.Curtain, down = RealVault.Hinge - (BeltPath.Top + g.at.y + g.item.HalfHeight * 2) - 0.004f;
            if (p <= 0) return 0;
            float drag = Mathf.Acos(Mathf.Clamp(down / RealVault.StripLong, -1, 1));
            return p - 2 * g.wide >= Mathf.Sin(drag) * RealVault.StripLong ? 0 : Mathf.Min(Mathf.Atan2(p + 0.003f, Mathf.Max(0.01f, down)), drag);
        }

        internal void Look(bool now = false)
        {
            panel.Tick(Time.deltaTime, now);
            if (!stale && !now) return;
            if (!now && Crowd.Sight(t.TransformPoint(middle), round) == float.PositiveInfinity) return;
            stale = false;
            Move();
        }

        void Move()
        {
            pad.localPosition = new Vector3(padX, 0, plan.In);
            pull.localPosition = new Vector3(0, BeltPath.Top + lift, plan.Out);
            for (int d = 0; d < 2; d++)
            {
                bool stir = stirred[d];
                if (still[d].gameObject.activeSelf == stir) still[d].gameObject.SetActive(!stir);
                foreach (var f in flaps[d])
                {
                    if (f.t.gameObject.activeSelf != stir) f.t.gameObject.SetActive(stir);
                    if (stir) f.t.localRotation = Quaternion.Euler(0, 0, -f.a * Mathf.Rad2Deg);
                }
            }
        }
    }

    /// <summary>Acerta o desenho do pulmão uma vez por imagem.</summary>
    public sealed class RackLook : MonoBehaviour
    {
        internal RackBody body;
        void LateUpdate() => body?.Look();
    }
}
