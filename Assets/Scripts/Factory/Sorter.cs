using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O separador: uma câmara vê cada peça, e as regras do jogador (SorterRules) dizem por qual das três saídas ela sai. Ocupa duas células, a do
    /// tapete com a câmara e, à frente, a da mesa. Na mesa só está uma peça de cada vez. O desenho é o RealSorter.
    /// </summary>
    public sealed class Sorter : Entity, IEmitter
    {
        /// <summary>As saídas.</summary>
        public const int Front = 0, Left = 1, Right = 2;
        public static readonly string[] Sides = { "em frente", "da esquerda", "da direita" };

        /// <summary>Células por segundo e folga entre peças. O caminho conta-se da entrada: a câmara, onde a peça espera pela mesa, e o meio da mesa.</summary>
        const float Speed = 1.6f, Gap = 0.04f, Cam = 1 + RealSorter.Cam, Door = 0.95f, Middle = 1 + RealSorter.Mid, Clear = 0.02f, Rising = 0.13f;
        /// <summary>O que passa por baixo da câmara e entre as guias, e o que cabe na mesa.</summary>
        internal const float Tallest = 0.86f, Widest = 0.86f, Longest = 0.86f;

        /// <summary>A célula da mesa. A da câmara é a de trás.</summary>
        public readonly Vector2Int cell;
        public readonly int rot;
        readonly int paid;
        readonly SorterBody body;

        public readonly SorterRules rules;
        /// <summary>Quantas peças saíram por cada lado.</summary>
        public readonly int[] By = new int[3];
        /// <summary>A última peça que a câmara viu, e a regra que a apanhou.</summary>
        public PartShape Last { get; private set; }
        public int LastRule { get; private set; } = -1;
        /// <summary>As peças diferentes que já por cá passaram, para se poderem escolher.</summary>
        internal readonly List<(string name, PartShape shape)> seen = new List<(string, PartShape)>();
        const int MostSeen = 60;

        public override int Refund => paid;

        public static Vector2Int[] Footprint(Vector2Int c, int rot) => new[] { c, c - Dir.Cell(rot) };
        /// <summary>As células, com a seta da entrada e a da frente.</summary>
        internal static IEnumerable<(Vector2Int, int)> Ways(Vector2Int c, int rot) { foreach (var p in Footprint(c, rot)) yield return (p, rot & 3); }

        Vector2Int InCell => cell - Dir.Cell(rot);
        public Vector2Int FeedCell => cell - Dir.Cell(rot) * 2;
        public int Way(int k) => k == Front ? rot : k == Left ? rot + 3 & 3 : rot + 1 & 3;
        public Vector2Int OutCell(int k) => cell + Dir.Cell(Way(k));
        /// <summary>Esta saída tem alguma coisa que recebe as peças?</summary>
        public bool Fitted(int k) => Game.I.grid[OutCell(k)] is Entity e && e.IsInput(OutCell(k), Way(k));
        /// <summary>A primeira saída que as regras usam e que não tem tapete, ou -1. Enquanto faltar, a máquina está parada.</summary>
        public int Missing { get { foreach (int k in new[] { Left, Front, Right }) if (rules.Uses(k) && !Fitted(k)) return k; return -1; } }

        public Sorter(Vector2Int cell, int rot, Transform parent, int cost, SorterRules rules = null)
        {
            (this.cell, this.rot, paid) = (cell, rot & 3, cost);
            this.rules = rules ?? new SorterRules();
            cells.AddRange(Footprint(cell, this.rot));
            go = new GameObject("Separador");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(cell);
            go.transform.localRotation = Dir.Yaw(rot);
            body = new SorterBody(go.transform);
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
        }

        internal Sorter(FactoryData.SorterData d, Vector2Int cell, int rot, Transform parent) : this(cell, rot, parent, Mathf.Max(0, d.paid), SorterRules.Clean(d.rules))
        {
            id = d.id;
            if (d.by != null && d.by.Length == 3) for (int k = 0; k < 3; k++) By[k] = Mathf.Max(0, d.by[k]);
            foreach (var p in d.seen ?? new List<FactoryData.PieceData>())
                try { seen.Add((p.name, ShapeText.Read(p.shape))); } catch (Exception e) { Debug.LogWarning("Peça vista pelo separador: " + e.Message); }
            if (!string.IsNullOrEmpty(d.last))
                try { (Last, LastRule) = (ShapeText.Read(d.last), Mathf.Clamp(d.rule, -1, rules.rules.Count - 1)); } catch (Exception e) { Debug.LogWarning("Última peça do separador: " + e.Message); }
        }

        internal FactoryData.SorterData Data(Vector2Int at) => new FactoryData.SorterData
        {
            cell = at, rot = rot, paid = paid, id = id, rules = SorterRules.Clean(rules), by = (int[])By.Clone(), last = Last != null ? ShapeText.Of(Last) : null, rule = LastRule,
            seen = seen.ConvertAll(p => new FactoryData.PieceData { name = p.name, shape = ShapeText.Of(p.shape) })
        };

        /// <summary>Só o aspeto, para as fotografias e para o que se tem na mão.</summary>
        public static void Look(Transform root) => new SorterBody(root);

        // ---------- Decidir ----------

        readonly Dictionary<PartShape, int> known = new Dictionary<PartShape, int>();
        string stamp;

        /// <summary>Muda com as regras.</summary>
        internal int Version { get; private set; }

        /// <summary>As regras mudaram: as peças que ainda estão no tapete voltam a ser vistas.</summary>
        internal void Changed()
        {
            Version++;
            known.Clear();
            foreach (var r in line) if (r.phase == 0) r.way = -1;
        }

        /// <summary>A regra que apanha esta peça, ou -1. Comparar demora, e uma linha manda muitas iguais.</summary>
        internal int Rule(PartShape s)
        {
            string now = rules.Stamp();
            if (now != stamp) { known.Clear(); stamp = now; }
            if (known.TryGetValue(s, out int r)) return r;
            if (known.Count > 300) known.Clear();
            return known[s] = rules.Which(s);
        }

        void See(Ride r)
        {
            var s = r.item.Shape;
            LastRule = Rule(s);
            r.way = rules.WayOf(LastRule);
            shown = r.way;
            if (ReferenceEquals(Last, s)) return;
            Last = s;
            SortPieces.Note(seen, s, MostSeen);
        }

        // ---------- Entradas e saídas ----------

        sealed class Ride
        {
            public PartItem item;
            /// <summary>O que andou desde a entrada, o que já foi para o lado, e quanto as tiras a levantaram.</summary>
            public float s, d, y;
            /// <summary>Meia peça no sentido da máquina e de lado.</summary>
            public float half, wide;
            /// <summary>Quanto vem rodada: quem a dá de lado, sem tapete pelo meio, entrega-a atravessada.</summary>
            public float twist;
            /// <summary>A saída, ou -1 se a câmara ainda não a viu. No tapete é 0, a andar na mesa 1, e a sair de lado 2.</summary>
            public int way = -1, phase;
        }
        readonly List<Ride> line = new List<Ride>();
        PartItem reserved;
        /// <summary>Quem tem o lugar guardado para a peça da mesa.</summary>
        Entity next;
        float held, belt, roll, slide, lift = RealSorter.Down;
        int shown = -1;

        public bool EmitsTo(Vector2Int c, int dir) { for (int k = 0; k < 3; k++) if (c == OutCell(k) && dir == Way(k)) return true; return false; }
        public override bool IsInput(Vector2Int c, int dir) => c == InCell && dir == rot;
        Ride Rear { get { Ride r = null; foreach (var q in line) if (q.phase == 0 && (r == null || q.s < r.s)) r = q; return r; } }
        public override bool CanEnter(Vector2Int c, int dir) => IsInput(c, dir) && reserved == null && !off && (Rear is not Ride r || r.s - r.half > 0.1f);
        public override bool HasRoom(PartItem i, Vector2Int c, int dir)
        {
            if (!CanEnter(c, dir)) return false;
            i.Halves(out float half, out _);
            return Rear is not Ride r || r.s - r.half > half + Gap;
        }

        static string TooBig(PartItem i)
        {
            i.Halves(out float along, out float across);
            string M(float v) => Measures.Cm(v / PartItem.Scale);
            string Most(float v) => M(Mathf.Floor(v / PartItem.Scale * 100) / 100 * PartItem.Scale);
            return i.HalfHeight * 2 > Tallest + 1e-3f ? $"a peça tem {M(i.HalfHeight * 2)} de altura, e por baixo da câmara cabem {Most(Tallest)}"
                : across * 2 > Widest + 1e-3f ? $"a peça tem {M(across * 2)} de largo, e no separador cabem {Most(Widest)}"
                : along * 2 > Longest + 1e-3f ? $"a peça tem {M(along * 2)} de comprido, e na mesa cabem {Most(Longest)}" : null;
        }
        public override bool Takes(PartItem i) => TooBig(i) == null;
        long refusedAt = -1000;
        string refused;
        bool said;
        /// <summary>Porque é que não aceita a peça que tem à porta, ou null.</summary>
        public string Refusing => Game.I.Steps - refusedAt < 100 ? refused : null;
        public override void Refuse(PartItem i)
        {
            (refused, refusedAt) = (TooBig(i), Game.I.Steps);
            if (said || refused == null) return;
            said = true;
            Game.I.hud.Toast($"Uma peça parou antes do separador: {refused}.", true);
        }

        public override void Reserve(PartItem i, Vector2Int c) => reserved = i;
        public override void Unreserve(PartItem i) { if (reserved == i) reserved = null; }
        /// <summary>Os tapetes que a alimentam, do mais perto para o mais longe, e por onde cada um lá chega.</summary>
        internal List<(Belt belt, int from)> Feeds(int most = 7)
        {
            var grid = Game.I.grid;
            var all = new List<(Belt belt, int from)>();
            if (grid[FeedCell] is Belt b && b.Gives(InCell, rot)) all.Add((b, -1));
            for (int i = 0; i < all.Count && all.Count < most * 3; i++)
            {
                int far = 0;
                for (int j = i; j >= 0; j = all[j].from) far++;
                if (far >= most) continue;
                for (int d = 0; d < 4; d++)
                    if (all[i].belt.Feeder(grid, d) is Belt p && !all.Exists(a => a.belt == p)) all.Add((p, i));
            }
            return all;
        }

        internal override IEnumerable<PartItem> Pieces { get { foreach (var r in line) yield return r.item; } }
        public override void Enter(PartItem i, Vector2Int c, int dir, float overshoot)
        {
            reserved = null;
            (i.offset, i.twist) = (Vector3.zero, Mathf.Round(Mathf.DeltaAngle(0, i.twist) / 90) * 90);
            var r = new Ride { item = i, s = overshoot, twist = i.twist };
            i.Halves(out r.half, out r.wide);
            line.Add(r);
            Put(r);
        }

        Ride OnTable => line.Find(r => r.phase > 0);
        public override bool Leaving => OnTable != null && next != null;
        public override void OnRemoved()
        {
            if (OnTable is Ride t) next?.Unreserve(t.item);
            foreach (var r in line) r.item.Destroy();
            line.Clear();
            next = null;
        }

        internal override void Pack(List<Moving> to)
        {
            foreach (var r in line) to.Add(new Moving { item = r.item, a = r.way, b = r.phase | (r.phase > 0 && next != null ? 4 : 0), x = r.s, y = r.d, at = new Vector3(r.y, lift, belt) });
        }

        internal override void Unpack(Moving f)
        {
            var r = new Ride { item = f.item, way = Mathf.Clamp(f.a, -1, 2), phase = Mathf.Clamp(f.b & 3, 0, 2), s = f.x, d = f.y, y = f.at.x };
            // Com o lugar já marcado, a peça leva a volta com que vai sair.
            float twist = r.item.twist;
            r.twist = Mathf.DeltaAngle(0, twist - ((f.b & 4) != 0 ? Aside(r.way) : 0));
            r.item.twist = r.twist;
            r.item.Halves(out r.half, out r.wide);
            r.item.twist = twist;
            (lift, belt, shown) = (Mathf.Clamp(f.at.y, RealSorter.Down, RealSorter.Up), f.at.z, r.way >= 0 ? r.way : shown);
            // O lugar que já tinha à frente marca-se em Rejoin.
            joining |= (f.b & 4) != 0;
            line.Add(r);
            Put(r);
        }
        bool joining;
        internal override void Rejoin()
        {
            if (joining && OnTable is Ride r) next = Hold(r.item, OutCell(r.way), Way(r.way));
            joining = false;
        }

        /// <summary>A saída que está tapada, ou -1.</summary>
        public int Blocked { get; private set; } = -1;
        public bool Busy => line.Count > 0 && !off && Blocked < 0 && Missing < 0;
        /// <summary>O motivo por que o tapete da saída tapada não aceita a peça, ou null.</summary>
        public string Refused => Blocked >= 0 && Game.I.grid[OutCell(Blocked)] is Belt b ? b.Refusing : null;

        static float Aside(int k) => k == Left ? 90 : k == Right ? -90 : 0;

        /// <summary>
        /// A mesa está livre? Quem recebe sem tapete pelo meio (outro separador, uma máquina) fica com a peça quando o meio dela passa a borda, e
        /// se parar aí deixa metade em cima da mesa.
        /// </summary>
        bool TableFree()
        {
            if (OnTable != null) return false;
            var mid = FactoryGrid.World(cell);
            for (int k = 0; k < 3; k++)
            {
                if (!(Game.I.grid[OutCell(k)] is Entity e) || e is Belt) continue;
                Vector3 f = Dir.World(Way(k));
                foreach (var p in e.Pieces)
                {
                    if (p == null || !p.t) continue;
                    Vector3 d = p.t.position - mid;
                    float on = Vector3.Dot(d, f);
                    if (on < 0.2f || on > 1 || Mathf.Abs(Vector3.Dot(d, new Vector3(f.z, 0, -f.x))) > 0.3f) continue;
                    float half = Mathf.Max(p.Shape.size.x, p.Shape.size.z) * 0.5f * PartItem.Scale;
                    if (on < 0.5f + half + 0.01f) return false;
                }
            }
            return true;
        }

        /// <summary>Guarda lugar para a peça no que está à saída. Tem de caber toda, para nunca ficar com metade em cima da mesa.</summary>
        bool Leave(Ride r)
        {
            int k = r.way;
            var c = OutCell(k);
            var e = Game.I.grid[c];
            if (e == null || e.off || !e.IsInput(c, Way(k))) return false;
            float half = k == Front ? r.half : r.wide;
            // De lado sai atravessada: o tapete seguinte é que a endireita.
            r.item.twist = Mathf.DeltaAngle(0, r.twist + Aside(k));
            bool ok = e.HasRoom(r.item, c, Way(k));
            if (ok && e is Belt b) foreach (var o in b.on) { o.item.Halves(out float other, out _); if (o.t * b.Path - other < half * 2 + Clear + Gap) ok = false; }
            if (ok && !e.Takes(r.item, c)) { e.Refuse(r.item, c); ok = false; }
            if (!ok) { r.item.twist = r.twist; return false; }
            e.Reserve(r.item, c);
            next = e;
            return true;
        }

        // ---------- Andar ----------

        public override void Tick(float dt)
        {
            float step = Speed * dt;
            int missing = Missing;
            bool still = off || missing >= 0, side = false;
            Blocked = -1;

            // Primeiro a mesa.
            var on = OnTable;
            if (on != null)
            {
                var c = OutCell(on.way);
                // O tapete da saída pode ter sido apagado ou virado.
                if (next != null && (next.removed || !next.IsInput(c, Way(on.way)))) { if (!next.removed) next.Unreserve(on.item); next = null; on.item.twist = on.twist; }
                if (next == null && !off) Leave(on);
                float past = next is Belt ? Clear : float.NaN;
                if (on.way == Front)
                {
                    float half = on.half, end = next == null ? Mathf.Max(on.s, 2 - half) : float.IsNaN(past) ? 2 : 2 + half + past, to = Mathf.Min(on.s + step, end);
                    roll += to - on.s;
                    on.s = to;
                    if (next != null && on.s >= end - 1e-5f) Pass(on, on.s - 2);
                }
                else if (on.phase == 1)
                {
                    float to = Mathf.Min(on.s + step, Middle);
                    roll += to - on.s;
                    on.s = to;
                    if (on.s >= Middle - 1e-5f) on.phase = 2;
                }
                else
                {
                    bool gone = on.d > 0.47f;
                    side = !gone;
                    if (gone || lift > RealSorter.Up - 1e-4f)
                    {
                        float end = next == null ? Mathf.Max(on.d, 0.5f - on.wide) : float.IsNaN(past) ? 0.5f : 0.5f + on.wide + past, to = Mathf.Min(on.d + step, end);
                        if (!gone) slide += (to - on.d) * (on.way == Left ? -1 : 1);
                        on.d = to;
                    }
                    bool lip = on.d > 0.4f && on.d - on.wide < RealSorter.LipX + 0.02f && on.d + on.wide > RealSorter.LipX - 0.02f;
                    on.y = Mathf.Max(gone ? 0 : lift, lip ? RealSorter.LipUp : 0);
                    if (next != null && on.d >= (float.IsNaN(past) ? 0.5f : 0.5f + on.wide + past) - 1e-5f) Pass(on, on.d - 0.5f);
                }
                if (next == null && line.Contains(on)) Blocked = on.way;
            }

            // Depois o tapete: anda ou para todo de uma vez.
            Ride first = null;
            foreach (var r in line) if (r.phase == 0 && (first == null || r.s > first.s)) first = r;
            float go = still ? 0 : step;
            bool waits = false;
            if (first != null && !still)
            {
                float left = Door - first.half - first.s;
                if (left <= step)
                {
                    if (first.way < 0) See(first);
                    bool free = TableFree();
                    if (free && Leave(first)) first.phase = 1;
                    else { go = Mathf.Max(0, left); waits = free; }
                }
            }
            held = waits ? held + dt : 0;
            if (held > 0.5f) Blocked = first.way;
            if (line.Count > 0 || reserved != null) belt += go;
            bool near = false;
            foreach (var r in line)
            {
                if (r.phase == 0 || r == first)
                {
                    if (go > 0) r.s += go;
                    if (r.way < 0 && r.s >= Cam && !still) See(r);
                    near |= Mathf.Abs(r.s - Cam) < 0.42f;
                }
                Put(r);
            }
            lift = Mathf.MoveTowards(lift, side ? RealSorter.Up : RealSorter.Down, dt * Rising);
            body.Set(belt, roll, slide, lift, near && !off, shown, off ? -1 : missing >= 0 || held > 1.5f ? 2 : held > 0.5f || Blocked >= 0 ? 1 : 0);
        }

        void Pass(Ride r, float over)
        {
            var c = OutCell(r.way);
            By[r.way]++;
            line.Remove(r);
            var e = next;
            next = null;
            e.Enter(r.item, c, Way(r.way), over);
        }

        void Put(Ride r) => r.item.t.SetPositionAndRotation(
            FactoryGrid.World(cell) + Dir.World(rot) * (r.s - Middle) + (r.d > 0 ? Dir.World(Way(r.way)) * r.d : Vector3.zero) + Vector3.up * (BeltPath.Top + r.y + r.item.HalfHeight), Dir.Yaw(rot) * Quaternion.Euler(0, r.twist, 0));

        // ---------- Onde acaba cada saída ----------

        readonly string[] ends = new string[3];
        (int, int) endsFor = (-1, -1);
        /// <summary>Onde vai ter o tapete desta saída, numa frase curta, ou null se não há tapete.</summary>
        public string End(int k)
        {
            var now = (Game.I.grid.Version, Game.I.BeltsVersion);
            if (endsFor != now) { endsFor = now; for (int i = 0; i < 3; i++) ends[i] = Fitted(i) ? Follow.Say(OutCell(i), Way(i)) : null; }
            return ends[k];
        }

        // ---------- Para os ensaios ----------

        internal IEnumerable<(Transform t, float s, float d, float half, float wide, int way, int phase)> Riding => line.Select(r => (r.item.t, r.s, r.d, r.half, r.wide, r.way, r.phase));
        internal (int lamp, int arrow, float lift) Shows => (body.Lamp, body.Shown, lift);
    }

    /// <summary>O modelo do separador, tal como foi aprovado, com o que mexe: a emenda do tapete, os rolos, as tiras, as setas e as luzes.</summary>
    sealed class SorterBody
    {
        readonly Transform t, strips, splice, joint, ring;
        readonly Transform[] rollers = new Transform[RealSorter.Rolls], arrows = new Transform[3], lamps = new Transform[3];
        readonly Part.Group g = new Part.Group();
        float belt, roll, slide, lift = RealSorter.Down;
        bool stale = true;
        internal int Lamp { get; private set; } = -1;
        internal int Shown { get; private set; } = -1;

        internal SorterBody(Transform root)
        {
            t = new GameObject("Modelo").transform;
            t.SetParent(root, false);
            t.gameObject.layer = root.gameObject.layer;
            // A origem do modelo é o meio das duas células; a do separador é o meio da mesa.
            t.localPosition = new Vector3(0, 0, -RealSorter.Mid);
            Show("corpo", k => RealSorter.Body(k.On));
            for (int i = 0; i < rollers.Length; i++) rollers[i] = Show("rolo", k => RealSorter.Roller(k.On));
            (strips, splice, joint) = (Show("tiras", k => RealSorter.Strips(k.On)), Show("emendas", k => RealSorter.Splice(k.On)), Show("grampos", k => RealLine.Joint(k.On)));
            ring = Show("luz da câmara", k => RealSorter.Ring(k.On));
            for (int i = 0; i < 3; i++)
            {
                int w = i;
                arrows[i] = Show("seta " + i, k => RealSorter.Arrow(k.On, w == Sorter.Front ? 0 : w == Sorter.Left ? -1 : 1, true));
                lamps[i] = Show("luz " + i, k => RealLine.Glow(k.On, w));
                lamps[i].localPosition = RealSorter.Lamp;
            }
            Move();
            g.Close(t.gameObject);
            foreach (var x in arrows) x.gameObject.SetActive(false);
            foreach (var x in lamps) x.gameObject.SetActive(false);
            ring.gameObject.SetActive(false);
            t.gameObject.AddComponent<SorterLook>().body = this;
        }

        Transform Show(string n, Action<RealSaw.Link> make) => Part.Get("Separador, " + n, make).Show(t, g);

        /// <summary>O que andaram o tapete, os rolos e as tiras, a altura delas, a luz da câmara, a seta acesa e a luz do poste: 0 verde, 1 amarela, 2 vermelha.</summary>
        internal void Set(float belt, float roll, float slide, float lift, bool sees, int arrow, int lamp)
        {
            if (this.belt != belt || this.roll != roll || this.slide != slide || this.lift != lift) (this.belt, this.roll, this.slide, this.lift, stale) = (belt, roll, slide, lift, true);
            if (ring.gameObject.activeSelf != sees) ring.gameObject.SetActive(sees);
            if (Shown != arrow) { Shown = arrow; for (int i = 0; i < 3; i++) arrows[i].gameObject.SetActive(i == arrow); }
            if (Lamp != lamp) { Lamp = lamp; for (int i = 0; i < 3; i++) lamps[i].gameObject.SetActive(i == lamp); }
        }

        internal void Look()
        {
            if (!stale || Crowd.Sight(t.TransformPoint(new Vector3(0, 0.8f, 0)), 1.6f) == float.PositiveInfinity) return;
            stale = false;
            Move();
        }

        void Move()
        {
            const float T = BeltPath.Top;
            var spin = Quaternion.Euler(roll / RealSorter.RollR * Mathf.Rad2Deg, 0, 0);
            for (int i = 0; i < rollers.Length; i++)
            {
                rollers[i].localPosition = new Vector3(0, T - RealSorter.RollR, RealSorter.Mid + (i - (rollers.Length - 1) / 2) * RealSorter.RollPitch);
                rollers[i].localRotation = spin;
            }
            var at = new Vector3(0, T + lift, RealSorter.Mid);
            strips.localPosition = at;
            splice.localPosition = at + RealSorter.SpliceAt(slide, out var q);
            splice.localRotation = q;
            joint.localPosition = RealLine.JointAt(belt, -1, -0.002f, out q);
            joint.localRotation = q;
        }
    }

    /// <summary>Acerta o desenho do separador uma vez por imagem.</summary>
    public sealed class SorterLook : MonoBehaviour
    {
        internal SorterBody body;
        void LateUpdate() => body?.Look();
    }
}
