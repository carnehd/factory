using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O tapete oval: as empilhadoras pousam material nas áreas de carga encostadas a ele, as peças dão a volta, e cada saída tira as do material
    /// que o jogador lhe escolheu. Uma saída faz-se encostando-lhe um tapete que ande para fora. O oval nunca para por uma saída estar cheia: a peça
    /// dá outra volta. O desenho é o RealOval.
    /// </summary>
    public sealed class Oval : Entity, IEmitter
    {
        public const int Shortest = 6, Longest = 30, Usual = 12;
        /// <summary>Células por segundo: do tapete, das peças a entrar e do empurrador. E a folga entre peças.</summary>
        const float Speed = 1.2f, Roll = 2.5f, Push = 2.6f, Back = 3, Gap = 0.35f, Clear = 0.02f;
        /// <summary>O empurrão começa antes da saída, para a peça sair a direito quando chega à borda.</summary>
        const float Lead = 0.9f / Push * Speed;

        /// <summary>A célula do meio da ilha. Num comprimento par é a da esquerda das duas.</summary>
        public readonly Vector2Int cell;
        public readonly int rot, length;
        readonly int paid;
        readonly float half, all;
        readonly OvalBody body;
        readonly Vector3 origin;
        readonly Quaternion turned;

        public override int Refund => paid;
        public static int Price(int length) => Balance.OvalPrice + Balance.OvalCell * length;

        static int Mid(int length) => (length - 1) / 2;
        public static List<Vector2Int> Footprint(Vector2Int c, int rot, int length)
        {
            var l = new List<Vector2Int>();
            for (int i = 0; i < length; i++) for (int j = -1; j <= 1; j++) l.Add(c + Dir.Cell(rot + 1) * (i - Mid(length)) + Dir.Cell(rot) * j);
            return l;
        }
        public static void Place(Transform t, Vector2Int c, int rot, int length)
        {
            t.localPosition = FactoryGrid.World(c) + Dir.World(rot + 1) * ((length - 1) / 2f - Mid(length));
            t.localRotation = Dir.Yaw(rot);
        }
        /// <summary>Só o aspeto, para as fotografias e para o que se tem na mão.</summary>
        public static void Look(Transform root, int length) => new OvalBody(root, length);

        public Oval(Vector2Int cell, int rot, int length, Transform parent, int cost)
        {
            (this.cell, this.rot, this.length, paid) = (cell, rot & 3, Mathf.Clamp(length, Shortest, Longest), cost);
            (half, all) = (RealOval.Half(this.length), RealOval.Round(this.length));
            cells.AddRange(Footprint(cell, this.rot, this.length));
            go = new GameObject("Tapete oval");
            go.transform.SetParent(parent, false);
            Place(go.transform, cell, this.rot, this.length);
            (origin, turned) = (go.transform.localPosition, go.transform.localRotation);
            body = new OvalBody(go.transform, this.length);
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
        }

        internal Oval(FactoryData.OvalData d, Transform parent) : this(d.cell, d.rot, d.length, parent, Mathf.Max(0, d.paid))
        {
            id = d.id;
            foreach (var e in d.exits ?? new List<FactoryData.OvalExit>())
            {
                var x = new Exit { at = e.at, dir = e.dir & 3, rest = e.rest, Sent = Mathf.Max(0, e.sent), live = true };
                foreach (var k in e.kinds ?? new List<int>()) if (Real(k)) x.kinds.Add(Kind(k));
                if (Spot(x.at, x.dir, out x.s, out x.side, out x.col)) known.Add(x);
            }
        }

        internal FactoryData.OvalData Data() => new FactoryData.OvalData
        {
            cell = cell, rot = rot, length = length, paid = paid, id = id,
            exits = Exits.Select(e => new FactoryData.OvalExit { at = e.at, dir = e.dir, rest = e.rest, sent = e.Sent, kinds = e.kinds.Select(Code).ToList() }).ToList()
        };
        static int Code(RawKind k) => (int)k.form * 16 + (int)k.substance;
        static RawKind Kind(int c) => new RawKind((RawForm)(c / 16), (Substance)(c % 16));
        static bool Real(int c) => c >= 0 && Enum.IsDefined(typeof(RawForm), c / 16) && Enum.IsDefined(typeof(Substance), c % 16);

        // ---------- Onde é cada coisa ----------

        /// <summary>A célula do lado de fora por onde uma peça sai nesta direção: a distância no percurso, o lado (0 frente, 1 e 3 pontas, 2 fundo) e a coluna.</summary>
        bool Spot(Vector2Int c, int dir, out float s, out int side, out int col)
        {
            var d = c - Dir.Cell(dir) - cell;
            var x = Dir.Cell(rot + 1);
            var z = Dir.Cell(rot);
            int i = d.x * x.x + d.y * x.y + Mid(length), j = d.x * z.x + d.y * z.y;
            (s, side, col) = (0, 0, 0);
            // Direções vistas do oval: 2 é a frente, 0 o fundo, 1 a ponta de +X e 3 a outra.
            switch (dir - rot & 3)
            {
                case 2: (side, col, s) = (0, i, i - 1); return j == -1 && i >= 1 && i <= length - 2;
                case 0: (side, col, s) = (2, i, 4 * half + RealOval.Arc - (i - 1)); return j == 1 && i >= 1 && i <= length - 2;
                case 1: (side, s) = (1, 2 * half + RealOval.Arc / 2); return j == 0 && i == length - 1;
                default: (side, s) = (3, 4 * half + RealOval.Arc * 1.5f); return j == 0 && i == 0;
            }
        }

        /// <summary>Uma área de carga virada para esta célula do oval, nesta direção, encosta a um lado direito?</summary>
        public bool Fits(Vector2Int inner, int dir) => Spot(inner - Dir.Cell(dir), dir + 2 & 3, out _, out int side, out int col) && side % 2 == 0 && col >= 2 && col <= length - 3;

        public IEnumerable<Dock> Tables => Game.I.warehouse.docks.Where(d => d.open && d.Around == this);

        // ---------- Saídas ----------

        public sealed class Exit
        {
            /// <summary>A célula do tapete que leva as peças, e para onde ele anda.</summary>
            internal Vector2Int at;
            internal int dir, side, col;
            internal float s, push;
            /// <summary>O que sai por aqui, e se sai também o que não tem outra saída.</summary>
            internal readonly HashSet<RawKind> kinds = new HashSet<RawKind>();
            internal bool rest, live;
            public int Sent { get; internal set; }
            public bool Chosen => rest || kinds.Count > 0;
            internal ExitBody body;
            internal bool busy;
            /// <summary>O último passo em que uma peça não coube.</summary>
            internal long full = -1000;
        }
        readonly List<Exit> known = new List<Exit>();
        /// <summary>As saídas que têm tapete, pela ordem em que se fizeram.</summary>
        public List<Exit> Exits => known.FindAll(e => e.live);
        public string NameOf(Exit e) => "Saída " + (Exits.IndexOf(e) + 1);

        static bool Fed(Belt b, int dir) { for (int d = 0; d < 4; d++) if (d != dir && b.Feeder(Game.I.grid, d) != null) return true; return false; }

        public bool EmitsTo(Vector2Int c, int dir)
        {
            if (!Spot(c, dir, out _, out _, out _) || !(Game.I.grid[c] is Belt b) || !b.HasOut(dir) || !cells.Contains(b.Behind(dir))) return false;
            // Um tapete que passa ao lado e vira para fora não é uma saída. Uma saída a que se junta outra linha continua a sê-lo.
            return known.Exists(e => e.live && e.at == c && e.dir == dir) || !Fed(b, dir);
        }

        (int, int) fitted = (-1, -1);
        /// <summary>Acerta as saídas com os tapetes que há agora.</summary>
        internal void Sync(bool now = false)
        {
            var g = Game.I;
            if (!now && fitted == (g.grid.Version, g.BeltsVersion)) return;
            fitted = (g.grid.Version, g.BeltsVersion);
            foreach (var e in known)
            {
                if (e.live && !EmitsTo(e.at, e.dir)) { e.live = false; e.push = 0; body.exits.Remove(e.body); e.body?.Drop(); e.body = null; }
                else if (e.live && e.body == null) Dress(e);
            }
            var edge = new List<(Vector2Int, int)>();
            for (int d = 0; d < 4; d++) foreach (var c in cells) if (!cells.Contains(c + Dir.Cell(d))) edge.Add((c + Dir.Cell(d), d));
            foreach (var (c, d) in edge)
            {
                if (!EmitsTo(c, d) || known.Exists(e => e.live && e.at == c && e.dir == d)) continue;
                var x = known.Find(e => e.at == c && e.dir == d);
                if (x == null) { x = new Exit { at = c, dir = d }; Spot(c, d, out x.s, out x.side, out x.col); }
                else known.Remove(x);
                known.Add(x);
                x.live = true;
                Dress(x);
                if (!x.Chosen) g.hud?.Toast($"{NameOf(x)} pronta. Clica nela para escolheres o material.", false);
            }
            var gaps = new HashSet<(int, int)>();
            foreach (var e in known) if (e.live) gaps.Add((e.side, e.side % 2 == 0 ? e.col : 0));
            foreach (var t in Tables)
                if (Spot(t.cell, t.rot + 2 & 3, out _, out int side, out int col)) for (int i = -1; i <= 1; i++) gaps.Add((side, col + i));
            body.Open(gaps);
        }

        void Dress(Exit e)
        {
            var (p, f) = RealOval.Way(half, e.s, 0);
            if (e.side % 2 == 0) p.z = 0;
            e.body = body.Exit(p, Quaternion.Euler(0, e.side * -90, 0));
            Name(e);
        }

        static readonly string[] paints = { "RealPaintOrange", "RealPaintBlue", "RealPaintGreen", "RealYellow", "RealPaintWhite" };
        void Name(Exit e)
        {
            var of = e.kinds.Select(k => k.substance).Distinct().OrderBy(s => s).ToList();
            string text = of.Count == 0 ? e.rest ? "O resto" : "Escolher" : of.Count > 2 ? of.Count + " materiais" : string.Join(" e ", of.Select((s, i) => i == 0 ? s.ToString() : s.ToString().ToLower()));
            e.body?.Say(text, of.Count > 0 ? paints[(int)of[0]] : e.rest ? "RealYellow" : "RealRed");
        }

        /// <summary>Escolhe, ou deixa de escolher, o que sai por aqui.</summary>
        public void Choose(Exit e, RawKind k, bool on) { if (on) e.kinds.Add(k); else e.kinds.Remove(k); told.Clear(); Name(e); }
        public void ChooseRest(Exit e, bool on) { e.rest = on; told.Clear(); Name(e); }

        bool Accepts(Exit e, RawKind k) => e.live && (e.kinds.Contains(k) || e.rest && !known.Exists(o => o.live && o.kinds.Contains(k)));
        public bool HasExit(RawKind k) => known.Exists(e => Accepts(e, k));

        /// <summary>O que pode sair por aqui: serve para avisar os tapetes seguintes.</summary>
        internal IEnumerable<RawKind> Through(Vector2Int c) { foreach (var e in known) if (e.live && e.at == c) foreach (var k in e.kinds) yield return k; }

        /// <summary>A saída debaixo deste raio: a placa, o empurrador ou o bocado de tapete à frente dela.</summary>
        internal Exit ExitAt(Ray ray, out float far, bool signOnly = false)
        {
            float near = float.MaxValue;
            Exit best = null;
            foreach (var e in known)
            {
                if (!e.live || e.body == null) continue;
                var t = e.body.t;
                var r = new Ray(t.InverseTransformPoint(ray.origin), t.InverseTransformDirection(ray.direction));
                void Try(Vector3 at, Vector3 size) { if (new Bounds(at, size).IntersectRay(r, out float d) && d < near) (near, best) = (d, e); }
                Try(RealOval.Board, new Vector3(RealOval.BoardWide, RealOval.BoardHigh, 0.08f));
                if (!signOnly) Try(new Vector3(0, BeltPath.Top + 0.05f, -0.75f), new Vector3(0.9f, 0.35f, 1.5f));
            }
            far = near;
            return best;
        }
        internal Vector3 SignWorld(Exit e) => e.body.t.TransformPoint(RealOval.Board);

        // ---------- O que as empilhadoras trazem ----------

        /// <summary>Quantas peças cabem à volta.</summary>
        public int Capacity => Mathf.FloorToInt(all / (0.6f + Gap));
        public int Count => line.Count;
        internal int CountOf(RawKind k) { int n = 0; foreach (var r in line) if (r.kind == k) n++; return n; }

        /// <summary>Os materiais que têm saída e de que há uma estante.</summary>
        public List<RawKind> Kinds()
        {
            var l = new List<RawKind>();
            foreach (var s in Game.I.warehouse.shelves) if (!l.Contains(s.kind) && HasExit(s.kind)) l.Add(s.kind);
            return l;
        }
        /// <summary>A parte de cada material: uma linha parada nunca enche o oval e tapa as outras.</summary>
        int Share(int kinds) => Mathf.Max(Warehouse.LoadSize, Capacity / Mathf.Max(1, kinds));

        /// <summary>O material que mais falta faz, para uma área de carga vazia, ou null se não é preciso nada.</summary>
        internal RawKind? Wants(Dock table, Vector3 from, Forklift who)
        {
            var w = Game.I.warehouse;
            var kinds = Kinds();
            if (kinds.Count == 0) return null;
            var tables = Tables.Where(d => !d.off && !d.Stopped).ToList();
            int Coming(RawKind k) { int n = 0; foreach (var d in tables) if (d != table && d.Wanted == k) n += Mathf.Max(d.Count, w.trucks.Exists(f => f != who && f.Serving == d) ? Warehouse.LoadSize : 0); return n; }
            int share = Share(kinds.Count);
            RawKind? best = null;
            int least = int.MaxValue;
            long Last(RawKind k) => came.TryGetValue(k, out long at) ? at : -1;
            foreach (var k in kinds)
            {
                int on = CountOf(k), side = Coming(k);
                // Com menos áreas do que materiais, uma carga só vem se couber toda: se não, ficava a ocupar a área e os outros à espera.
                if (tables.Count < kinds.Count ? on + side > 0 && on + side + Warehouse.LoadSize > share : side > 0 && tables.Count(d => d.Count == 0) <= kinds.Count(o => o != k && Coming(o) == 0) || on > share) continue;
                // Entre dois que faltam por igual, o que não vem há mais tempo: senão o último da lista nunca era servido.
                if (on + side > least || on + side == least && Last(k) >= Last(best.Value) || w.StockOf(k, from, who) == null) continue;
                (best, least) = (k, on + side);
            }
            return best;
        }

        // ---------- Peças ----------

        sealed class Ride
        {
            public PartItem item;
            public RawKind kind;
            /// <summary>O lugar no tapete, que anda com ele. A entrar, o sítio do percurso por onde entra; a sair, o que ainda lhe falta para a saída.</summary>
            public float u, at;
            /// <summary>Quanto está para fora do meio do tapete, e o que vem mais alta.</summary>
            public float d, y, y0, d0;
            public float half, wide;
            /// <summary>0 a entrar, 1 a dar a volta, 2 a sair.</summary>
            public int phase;
            public Exit exit;
            public Entity next;
            /// <summary>O empurrador já a largou: daí em diante é o tapete da saída que a puxa.</summary>
            public bool free;
        }
        readonly List<Ride> line = new List<Ride>();
        float turn, shown;
        /// <summary>Quando entrou a última peça de cada material.</summary>
        readonly Dictionary<RawKind, long> came = new Dictionary<RawKind, long>();
        readonly HashSet<RawKind> told = new HashSet<RawKind>();

        static void Size(Ride r) { var s = r.item.Shape.size; (r.half, r.wide) = (s.x * 0.5f * PartItem.Scale, s.z * 0.5f * PartItem.Scale); }
        float Where(Ride r) => r.phase == 0 ? r.at : r.phase == 2 ? r.exit.s - r.at : Mathf.Repeat(r.u + turn, all);

        /// <summary>Uma área de carga tem uma peça à beira. Se houver lugar no tapete quando ela lá chegar, vai já.</summary>
        /// <param name="table">A célula do meio da frente da área, e para onde ela está virada.</param>
        /// <param name="x">Quanto está para a direita do meio dela.</param>
        /// <param name="d">A que distância está do meio do tapete.</param>
        internal bool Board(PartItem item, RawKind kind, Vector2Int table, int dir, float x, float d, float y)
        {
            if (off || !Spot(table, dir + 2 & 3, out float s, out _, out _)) return false;
            var r = new Ride { item = item, kind = kind, at = s + x, d = d, d0 = d, y = y, y0 = y };
            if (CountOf(kind) >= Share(Kinds().Count)) return false;
            Size(r);
            r.u = Mathf.Repeat(r.at - Speed * d / Roll - turn, all);
            foreach (var o in line)
            {
                float far = Mathf.Repeat(r.u - o.u, all);
                if (Mathf.Min(far, all - far) < r.half + o.half + Gap) return false;
            }
            item.t.SetParent(Game.I.world, true);
            (item.offset, item.twist) = (Vector3.zero, 0);
            line.Add(r);
            came[kind] = Game.I.Steps;
            Put(r);
            return true;
        }

        public override bool IsInput(Vector2Int c, int dir) => false;
        public override bool CanEnter(Vector2Int c, int dir) => false;
        public override void Reserve(PartItem i, Vector2Int c) { }
        public override void Unreserve(PartItem i) { }
        public override void Enter(PartItem i, Vector2Int c, int dir, float o) => i.Destroy();
        internal override IEnumerable<PartItem> Pieces { get { foreach (var r in line) yield return r.item; } }
        public override bool Leaving => line.Exists(r => r.phase == 2);
        public bool Busy => !off && line.Count > 0;

        /// <summary>As peças voltam às estantes. As que não couberem perdem-se.</summary>
        internal int Return(Func<RawKind, int, int> store)
        {
            int lost = 0;
            foreach (var g in line.GroupBy(r => r.kind)) lost += store(g.Key, g.Count());
            Empty();
            return lost;
        }
        void Empty()
        {
            foreach (var r in line) { if (r.next != null && !r.next.removed) r.next.Unreserve(r.item); r.item.Destroy(); }
            line.Clear();
        }
        public override void OnRemoved() => Empty();

        internal override void Pack(List<Moving> to)
        {
            foreach (var r in line) to.Add(new Moving { item = r.item, a = r.phase | (r.free ? 4 : 0), spot = r.phase == 2 ? Exits.IndexOf(r.exit) : 0, b = Code(r.kind), x = Mathf.Repeat(r.u + turn, all), y = r.d, at = new Vector3(r.at, r.phase == 2 ? r.exit.push : r.d0, r.phase == 2 ? 0 : r.y0) });
        }
        internal override void Unpack(Moving f)
        {
            if (!Real(f.b)) throw new InvalidOperationException("material desconhecido");
            Sync(true);
            var r = new Ride { item = f.item, kind = Kind(f.b), phase = Mathf.Clamp(f.a & 3, 0, 2), free = (f.a & 4) != 0, u = Mathf.Repeat(f.x - turn, all), d = f.y, at = f.at.x };
            Size(r);
            if (r.phase == 0) (r.d0, r.y0) = (Mathf.Max(0.01f, f.at.y), f.at.z);
            if (r.phase == 2)
            {
                var exits = Exits;
                if (f.spot < 0 || f.spot >= exits.Count) throw new InvalidOperationException("a saída já não existe");
                r.exit = exits[f.spot];
                if (!r.free) (r.exit.push, r.exit.busy) = (f.at.y, true);
            }
            line.Add(r);
            Put(r);
        }
        internal override void Rejoin() { foreach (var r in line) if (r.phase == 2) r.next = Hold(r.item, r.exit.at, r.exit.dir); }

        // ---------- Andar ----------

        public override void Tick(float dt)
        {
            Sync();
            if (off) { body.Set(shown, -1); return; }
            float step = Speed * dt;
            foreach (var e in known) if (!e.busy && e.push > 0) e.push = Mathf.Max(0, e.push - Back * dt);
            if (line.Count > 0) { turn = Mathf.Repeat(turn + step, all); shown = Mathf.Repeat(shown + step, 2 * half); }
            for (int i = line.Count - 1; i >= 0; i--)
            {
                var r = line[i];
                if (r.phase == 0)
                {
                    r.d -= Roll * dt;
                    if (r.d <= 0)
                    {
                        (r.d, r.y, r.phase, r.u) = (0, 0, 1, Mathf.Repeat(r.at - turn, all));
                        if (!HasExit(r.kind) && told.Add(r.kind)) Game.I.hud?.Toast($"Nenhuma saída do tapete oval leva {RawLoad.Name(r.kind)}. As peças ficam a dar voltas.", true);
                    }
                    else r.y = r.y0 * Mathf.Clamp01(r.d / r.d0);
                }
                else if (r.phase == 1)
                {
                    float s = Where(r);
                    foreach (var e in known)
                    {
                        if (!e.live) continue;
                        float left = Mathf.Repeat(e.s - s, all);
                        if (left > Lead || left <= Lead - step * 1.001f || !Accepts(e, r.kind)) continue;
                        if (e.busy || e.push > 0.06f) continue;
                        if (!Leave(r, e)) { e.full = Game.I.Steps; continue; }
                        (r.phase, r.exit, r.at, e.busy) = (2, e, left, true);
                        break;
                    }
                }
                if (r.phase == 2) Shove(r, dt);
                if (line.Count > i && line[i] == r) Put(r);
            }
            foreach (var e in known) e.body?.Push(e.push);
            body.Set(shown, Trouble ? 2 : line.Count > 0 ? 0 : 1);
        }

        void Shove(Ride r, float dt)
        {
            var e = r.exit;
            // O tapete da saída pode ter sido apagado ou virado: a peça volta ao oval, ou à estante se já não houver lugar.
            if (r.next == null || r.next.removed || !e.live || !r.next.IsInput(e.at, e.dir))
            {
                if (r.next != null && !r.next.removed) r.next.Unreserve(r.item);
                r.next = null;
                float u = Mathf.Repeat(e.s - r.at - turn, all);
                if (!r.free) e.busy = false;
                bool room = !line.Exists(o => o != r && Mathf.Min(Mathf.Repeat(u - o.u, all), Mathf.Repeat(o.u - u, all)) < r.half + o.half);
                if (room) (r.phase, r.d, r.u, r.exit, r.free) = (1, 0, u, null, false);
                else { line.Remove(r); Game.I.warehouse.Store(r.kind, 1); r.item.Destroy(); }
                return;
            }
            r.at = Mathf.Max(0, r.at - Speed * dt);
            float touch = Mathf.Clamp(RealOval.R + r.d - r.wide - RealOval.Face, 0, RealOval.Reach);
            if (e.push < touch - 1e-4f && r.d <= 0) { e.push = Mathf.Min(touch, e.push + Push * dt); return; }
            r.d += Push * dt;
            if (!r.free) e.push = Mathf.Clamp(RealOval.R + r.d - r.wide - RealOval.Face, 0, RealOval.Reach);
            float end = 0.5f + (r.next is Belt ? r.wide + Clear : 0);
            if (!r.free && (e.push >= RealOval.Reach - 1e-4f || r.d >= end)) (r.free, e.busy) = (true, false);
            if (r.d < end) return;
            e.Sent++;
            line.Remove(r);
            var to = r.next;
            r.next = null;
            Face(r, 90);
            to.Enter(r.item, e.at, e.dir, r.d - 0.5f);
        }

        /// <summary>Guarda lugar no tapete da saída. A peça tem de lá caber toda.</summary>
        bool Leave(Ride r, Exit x)
        {
            var e = Game.I.grid[x.at];
            if (e == null || e.off || !e.IsInput(x.at, x.dir)) return false;
            r.item.twist = 0;
            bool ok = e.HasRoom(r.item, x.at, x.dir);
            if (ok && e is Belt b) foreach (var o in b.on) { o.item.Halves(out float other, out _); if (o.t * b.Path - other < r.wide * 2 + Clear + 0.04f) ok = false; }
            if (ok && !e.Takes(r.item, x.at)) { e.Refuse(r.item, x.at); ok = false; }
            if (!ok) return false;
            e.Reserve(r.item, x.at);
            r.next = e;
            return true;
        }

        void Put(Ride r) => Face(r, r.phase == 2 ? 90 : -90);
        /// <summary>Vão atravessadas, tal como a empilhadora as pousou, e saem com a outra ponta para a frente.</summary>
        void Face(Ride r, float twist)
        {
            var (p, f) = RealOval.Way(half, Where(r), RealOval.R + r.d);
            r.item.t.SetPositionAndRotation(origin + turned * (p + Vector3.up * (BeltPath.Top + r.y + r.item.HalfHeight)), turned * Quaternion.LookRotation(f) * Quaternion.Euler(0, twist, 0));
        }

        // ---------- O que está mal ----------

        /// <summary>O primeiro material que anda às voltas sem ter por onde sair, ou null.</summary>
        public RawKind? Lost { get { foreach (var r in line) if (r.phase == 1 && !HasExit(r.kind)) return r.kind; return null; } }
        public Exit Unchosen => known.Find(e => e.live && !e.Chosen);
        bool Trouble => known.Exists(e => e.live && !e.Chosen) || Lost != null;
        /// <summary>Uma saída que não teve lugar para uma peça na última volta, ou null.</summary>
        public Exit Full => known.Find(e => e.live && Game.I.Steps - e.full < all / Speed / Game.SimStep);

        // ---------- Para os ensaios ----------

        internal IEnumerable<(Transform t, RawKind kind, int phase, float s, float half, float d)> Riding => line.Select(r => (r.item.t, r.kind, r.phase, Where(r), r.half, r.d));
        internal float Track => all;
        internal int Lamp => body.Lamp;
    }
}
