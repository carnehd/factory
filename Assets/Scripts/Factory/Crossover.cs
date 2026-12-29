using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>Vai em número para o ficheiro: os novos entram no fim.</summary>
    public enum CrossKind { Ponte, Vez, Prato, Elevador }

    /// <summary>
    /// Cruzar dois tapetes sem misturar as peças. A ponte leva um por cima do outro: ocupa uma fila de 7 células, com a do meio livre para o
    /// tapete de baixo. "Com vez" e o prato ocupam só a célula do cruzamento: passa uma peça de cada vez, e as duas linhas alternam. O mini elevador está em Hop.cs.
    /// </summary>
    public sealed partial class Crossover : Entity, IEmitter
    {
        /// <summary>Células por segundo, como os tapetes.</summary>
        const float Speed = 1.6f;
        /// <summary>Segundos para as tiras subirem ou descerem, para a cancela, e para o prato dar um quarto de volta.</summary>
        const float Lifting = 0.15f, Gating = 0.18f, Turning = 0.5f;
        /// <summary>De talisca a talisca, e a folga entre a peça e a que a empurra.</summary>
        const float Pitch = 0.95f, Touch = 0.012f;
        /// <summary>O que cabe: por baixo da ponte, em cima dela e entre as calhas.</summary>
        public static readonly float Clear = RealCross.Clearance - 0.03f;
        const float Tallest = 0.8f, Longest = Pitch - 0.06f, Widest = 0.76f;
        public static readonly string[] Names = { "Ponte", "Cruzamento com vez", "Prato giratório", "Mini elevador" };

        public readonly CrossKind kind;
        /// <summary>O meio: na ponte e no mini elevador, a célula que fica livre por baixo.</summary>
        public readonly Vector2Int cell;
        public readonly int rot;
        readonly int paid;
        readonly CrossBody body;

        public bool Bridge => kind == CrossKind.Ponte;
        public bool Hops => kind == CrossKind.Elevador;
        /// <summary>Passa por cima da célula do meio, em vez de a ocupar.</summary>
        public bool Spans => Over(kind);
        public static bool Over(CrossKind k) => Reach(k) > 0;
        /// <summary>Quantas células ocupa para cada lado do meio.</summary>
        public static int Reach(CrossKind k) => k == CrossKind.Ponte ? 3 : k == CrossKind.Elevador ? 1 : 0;
        public int Made { get; private set; }
        public override int Refund => paid;
        public static int Price(CrossKind k, int decks = 1) => Balance.CrossPrice[(int)k] + (k == CrossKind.Elevador ? (decks - 1) * Balance.HopDeck : 0);
        /// <summary>As células que ocupa. A do meio da ponte e do mini elevador não conta: é do tapete de baixo.</summary>
        public static Vector2Int[] Footprint(CrossKind k, Vector2Int c, int rot) =>
            Over(k) ? Enumerable.Range(-Reach(k), Reach(k) * 2 + 1).Where(i => i != 0).Select(i => c + Dir.Cell(rot) * i).ToArray() : new[] { c };

        /// <summary>Cada linha: a 0 segue para a frente, e a 1 para a direita dela.</summary>
        int Way(int lane) => rot + lane & 3;
        Vector2Int InCell(int lane) => cell - Dir.Cell(rot) * Reach(kind);
        public Vector2Int OutCell(int lane) => cell + Dir.Cell(Way(lane)) * (Reach(kind) + 1);
        public Vector2Int FeedCell(int lane) => cell - Dir.Cell(Way(lane)) * (Reach(kind) + 1);
        public int Lanes => Spans ? 1 : 2;
        /// <summary>A célula para onde segue a peça que entra por aqui.</summary>
        internal Vector2Int Through(Vector2Int c, int dir) => OutCell(LaneOf(c, dir));
        int LaneOf(Vector2Int c, int dir) { for (int l = 0; l < Lanes; l++) if (c == InCell(l) && dir == Way(l)) return l; return -1; }

        public Crossover(CrossKind kind, Vector2Int cell, int rot, Transform parent, int? cost = null, int made = 0, int decks = 1)
        {
            (this.kind, this.cell, this.rot, paid, Made) = (kind, cell, rot & 3, cost ?? Price(kind, decks), made);
            this.decks = Mathf.Clamp(decks, 1, FactoryGrid.Decks);
            cells.AddRange(Footprint(kind, cell, this.rot));
            go = new GameObject(Names[(int)kind]);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(cell);
            go.transform.localRotation = Dir.Yaw(rot);
            if (Hops) hop = new HopBody(this.decks, go.transform); else body = new CrossBody(kind, go.transform);
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
            Show();
        }

        /// <summary>Só o aspeto, para as fotografias e para o que se tem na mão.</summary>
        public static void Look(CrossKind kind, Transform root, int decks = 1)
        {
            if (kind == CrossKind.Elevador) { new HopBody(decks, root).Pose(new[] { 0f, 1 }, new float[3], false); return; }
            var b = new CrossBody(kind, root);
            if (kind == CrossKind.Ponte) b.Cleats(0, Pitch); else b.Pose(0, 0, new[] { 1f, 0 });
        }

        // ---------- Entradas e saídas ----------

        public bool EmitsTo(Vector2Int c, int dir) { for (int l = 0; l < Lanes; l++) if (c == OutCell(l) && dir == Way(l)) return true; return false; }
        public override bool IsInput(Vector2Int c, int dir) => LaneOf(c, dir) >= 0;
        public override bool CanEnter(Vector2Int c, int dir) => LaneOf(c, dir) is int l && l >= 0 && (Hops ? HopFree : Bridge ? reserved == null && !halted && Spaced : item == null && reserved == null && turn == l && Ready);

        public override bool HasRoom(PartItem i, Vector2Int c, int dir)
        {
            int l = LaneOf(c, dir);
            if (l < 0) return false;
            if (Spans) return CanEnter(c, dir) && (Hops || Meets(i));
            // Só pede a vez quem tem por onde sair: assim uma peça parada nunca tapa a outra linha.
            if (item == null && !Exit(i, l)) return false;
            asked[l] = Game.I.Steps;
            return CanEnter(c, dir) && Exit(i, l);
        }

        string TooBig(PartItem i)
        {
            i.Halves(out float along, out float across);
            string M(float v) => Measures.Cm(v / PartItem.Scale);
            if (Hops) return i.HalfHeight * 2 > Tallest ? $"a peça tem {M(i.HalfHeight * 2)} de altura, e o mini elevador leva até {M(Tallest)}"
                : along * 2 > HopLongest ? $"a peça tem {M(along * 2)} de comprido, e nas mesas do mini elevador cabem {M(HopLongest)}"
                : across * 2 > HopWidest ? $"a peça tem {M(across * 2)} de largo, e o mini elevador leva até {M(HopWidest)}" : null;
            return i.HalfHeight * 2 > Tallest ? $"a peça tem {M(i.HalfHeight * 2)} de altura, e a ponte leva até {M(Tallest)}"
                : along * 2 > Longest ? $"a peça tem {M(along * 2)} de comprido, e entre as taliscas da ponte cabem {M(Longest)}"
                : across * 2 > Widest ? $"a peça tem {M(across * 2)} de largo, e a ponte leva até {M(Widest)}" : null;
        }
        public override bool Takes(PartItem i) => !Spans || TooBig(i) == null;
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
            Game.I.hud.Toast($"Uma peça parou antes {(Hops ? "do mini elevador" : "da ponte")}: {refused}.", true);
        }

        public override void Reserve(PartItem i, Vector2Int c)
        {
            reserved = i;
            if (Spans) return;
            next = Game.I.grid[OutCell(turn)];
            next?.Reserve(i, OutCell(turn));
        }
        public override void Unreserve(PartItem i)
        {
            if (reserved != i) return;
            reserved = null;
            if (!Spans) { next?.Unreserve(i); next = null; }
        }

        /// <summary>Há lugar para esta peça no que vem a seguir?</summary>
        bool Exit(PartItem i, int lane)
        {
            var c = OutCell(lane);
            var e = Game.I.grid[c];
            if (e == null || e.off || !e.HasRoom(i, c, Way(lane))) return false;
            // Tem de caber toda no tapete seguinte: se ele parar logo a seguir, não pode ficar com a traseira no cruzamento.
            if (!Bridge && e is Belt b)
            {
                i.Halves(out float half, out _);
                foreach (var o in b.on) { o.item.Halves(out float other, out _); if (o.t * b.Path - other < half * 2 + 0.04f) return false; }
            }
            if (e.Takes(i, c)) return true;
            e.Refuse(i, c);
            return false;
        }

        PartItem reserved;
        Entity next;

        public override void Enter(PartItem i, Vector2Int c, int dir, float overshoot)
        {
            reserved = null;
            i.offset = Vector3.zero;
            if (Hops) { HopEnter(i, overshoot); return; }
            if (Bridge)
            {
                // Fica com a primeira talisca que vem atrás dela.
                i.Halves(out float along, out _);
                int k = Mathf.CeilToInt((moved + along + Touch) / Pitch - 0.02f);
                if (line.Count > 0) k = Mathf.Max(k, line[line.Count - 1].cleat + 1);
                var r = new Ride { item = i, s = overshoot, cleat = k };
                line.Add(r);
                Put(r);
                return;
            }
            i.Halves(out float half, out _);
            (item, at, last, behind) = (i, overshoot, turn, half + 0.1f);
            leave = next is Belt ? 1 + half + 0.02f : 1;
            passed[turn]++;
            Place();
        }

        /// <summary>Primeiro o estado do mecanismo, e depois o que leva.</summary>
        internal override void Pack(List<Moving> to)
        {
            if (Hops) { HopPack(to); return; }
            if (Bridge)
            {
                if (line.Count == 0) return;
                to.Add(new Moving { spot = 9, x = moved });
                foreach (var r in line) to.Add(new Moving { item = r.item, a = r.cleat, b = r == line[0] && next != null ? 1 : 0, x = r.s });
                return;
            }
            to.Add(new Moving { spot = 9, a = turn, b = last, x = set, at = new Vector3(open[0], open[1], 0) });
            if (item != null) to.Add(new Moving { item = item, x = at, y = behind });
        }

        bool held;
        internal override void Unpack(Moving f)
        {
            if (Hops) { HopUnpack(f); return; }
            if (f.spot == 9)
            {
                if (Bridge) moved = f.x; else (turn, last, set, open[0], open[1]) = (f.a & 1, f.b & 1, f.x, f.at.x, f.at.y);
                Show();
                return;
            }
            if (Bridge)
            {
                var r = new Ride { item = f.item, s = f.x, cleat = f.a };
                line.Add(r);
                held |= f.b == 1;
                Put(r);
                return;
            }
            (item, at, behind) = (f.item, f.x, f.y);
            Place();
        }

        internal override void Rejoin()
        {
            if (Hops)
            {
                if (held && riders.Count > 0) next = Hold(riders[0].item, OutCell(0), Way(0));
                held = false;
                return;
            }
            if (Bridge)
            {
                if (held && line.Count > 0) next = Hold(line[0].item, OutCell(0), Way(0));
                held = false;
                return;
            }
            if (item == null) return;
            next = Hold(item, OutCell(turn), Way(turn));
            item.Halves(out float half, out _);
            leave = next is Belt ? 1 + half + 0.02f : 1;
        }

        public override bool Leaving => item != null || next != null;
        public override void OnRemoved()
        {
            foreach (var r in line) { if (r == line[0]) next?.Unreserve(r.item); r.item.Destroy(); }
            line.Clear();
            foreach (var r in riders) { if (r == riders[0]) next?.Unreserve(r.item); r.item.Destroy(); }
            riders.Clear();
            if (item != null) { next?.Unreserve(item); item.Destroy(); }
            else if (reserved != null) next?.Unreserve(reserved);
            (item, next, reserved) = (null, null, null);
        }

        public override void Tick(float dt)
        {
            if (Hops) HopTick(dt); else if (Bridge) Over(dt); else Cross(dt);
        }

        /// <summary>Uma peça chegou ao fim e não tem por onde sair.</summary>
        public bool Blocked => stuck > 0.5f;
        public bool Busy => Hops ? riders.Count > 0 && !Blocked : Bridge ? line.Count > 0 && !Blocked : item != null;
        /// <summary>O motivo por que o tapete da saída não aceita a peça, ou null.</summary>
        public string Refused { get { for (int l = 0; l < Lanes; l++) if ((Blocked || !Spans) && Game.I.grid[OutCell(l)] is Belt b && b.Refusing is string no) return no; return null; } }
        float stuck;

        // ---------- Ponte ----------

        sealed class Ride { public PartItem item; public float s; public int cleat; }
        readonly List<Ride> line = new List<Ride>();
        /// <summary>O que a tela já andou, e se está parada por não haver saída.</summary>
        float moved;
        bool halted;
        static readonly Vector3[] path = RealCross.BridgePath;
        static readonly float[] marks = Marks();
        static float Whole => marks[marks.Length - 1];
        static float[] Marks()
        {
            var m = new float[path.Length];
            for (int i = 1; i < m.Length; i++) m[i] = m[i - 1] + (path[i] - path[i - 1]).magnitude;
            return m;
        }

        internal static Vector3 On(float s)
        {
            if (s <= 0) return path[0] + Vector3.forward * s;
            for (int i = 1; i < path.Length; i++) if (s <= marks[i]) return Vector3.Lerp(path[i - 1], path[i], (s - marks[i - 1]) / (marks[i] - marks[i - 1]));
            return path[path.Length - 1] + Vector3.forward * (s - Whole);
        }

        bool Spaced => line.Count == 0 || line[line.Count - 1].s > 0.45f;

        /// <summary>Quando esta peça lá chegar, vem uma talisca mesmo atrás dela?</summary>
        bool Meets(PartItem i)
        {
            // Quem chega de um tapete reserva o lugar a meia célula daqui.
            i.Halves(out float along, out _);
            float late = Mathf.Repeat(-(moved + 0.5f + along + Touch), Pitch);
            return late < 0.12f || late > Pitch - 0.03f;
        }

        void Over(float dt)
        {
            float step = Speed * dt;
            halted = off && next == null;
            if (line.Count > 0 && !halted)
            {
                var f = line[0];
                f.item.Halves(out float along, out _);
                float wait = Whole - Mathf.Max(along + 0.012f, 0.3f);
                if (next == null && f.s + step > wait && !Leave(f.item)) halted = true;
                stuck = halted ? stuck + dt : 0;
            }
            else if (!halted) stuck = 0;
            if (halted) return;
            moved += step;
            foreach (var r in line)
            {
                r.item.Halves(out float along, out _);
                // Espera à entrada pela talisca dela, e a partir daí é ela que a leva.
                r.s = Mathf.Max(r.s, Mathf.Min(r.s + step, moved - r.cleat * Pitch + along + Touch));
            }
            if (line.Count > 0 && line[0].s >= Whole)
            {
                var f = line[0];
                line.RemoveAt(0);
                Made++;
                f.item.t.localRotation = Quaternion.identity;
                Pass(f.item, 0, f.s - Whole);
            }
            foreach (var r in line) Put(r);
            Show();
        }

        /// <summary>Guarda lugar para a peça no que está à saída. Falso se não há.</summary>
        bool Leave(PartItem i)
        {
            if (!Exit(i, 0)) return false;
            next = Game.I.grid[OutCell(0)];
            next.Reserve(i, OutCell(0));
            return true;
        }

        void Pass(PartItem i, int lane, float over)
        {
            // O tapete pode ter sido apagado ou virado enquanto a peça passava.
            var c = OutCell(lane);
            if (next == null || next.removed || !next.IsInput(c, Way(lane))) { if (next != null && !next.removed) next.Unreserve(i); i.Destroy(); }
            else next.Enter(i, c, Way(lane), over);
            next = null;
        }

        /// <summary>Pousa a peça na tela: assenta nas duas pontas, e nas dobras de cima sobe o que for preciso para não as atravessar.</summary>
        void Put(Ride r)
        {
            r.item.Halves(out float along, out _);
            Vector3 a = On(r.s - along), b = On(r.s + along), d = (b - a).normalized, n = RealCross.Up(d), mid = (a + b) / 2;
            float up = 0;
            for (int i = 1; i + 1 < path.Length; i++) if (marks[i] > r.s - along && marks[i] < r.s + along) up = Mathf.Max(up, Vector3.Dot(path[i] - a, n));
            var turn = Dir.Yaw(rot);
            r.item.t.SetPositionAndRotation(FactoryGrid.World(cell) + turn * (mid + n * (up + r.item.HalfHeight)), turn * Quaternion.LookRotation(d, n) * Quaternion.Euler(0, r.item.twist, 0));
        }

        // ---------- Com vez e prato ----------

        PartItem item;
        float at;
        /// <summary>A linha que tem a vez, e a última que passou.</summary>
        int turn, last = 1;
        readonly long[] asked = { -1000, -1000 };
        readonly float[] open = new float[2];
        /// <summary>Quanto as tiras subiram, de 0 a 1, ou quanto o prato rodou.</summary>
        float set;

        /// <summary>Tudo pronto para a linha que tem a vez.</summary>
        /// <remarks>Quem chega ainda demora um pouco da reserva à cancela: pode reservar mesmo antes de ela acabar de abrir.</remarks>
        bool Ready => Mathf.Abs(set - Want) * Setting + (1 - open[turn]) * Gating < 0.1f;
        float Setting => kind == CrossKind.Vez ? Lifting : Turning;
        /// <summary>As tiras sobem para a linha 0, e o prato roda para a 1.</summary>
        float Want => kind == CrossKind.Vez ? 1 - turn : turn;
        bool Asks(int l) => Game.I.Steps - asked[l] < 5;

        void Cross(float dt)
        {
            if (item != null)
            {
                at += Speed * dt;
                if (at >= leave)
                {
                    var i = item;
                    item = null;
                    Made++;
                    Pass(i, turn, at - 1);
                }
                else Place();
                // Mal a peça passa a cancela, ela fecha, se a outra linha estiver à espera.
                if (item != null && Asks(1 - turn) && at > behind) open[turn] = Mathf.MoveTowards(open[turn], 0, dt / Gating);
            }
            else if (reserved != null) Get(dt, true);
            else if (!off)
            {
                // Com as duas à espera, vai a que não foi da última vez.
                int to = Asks(0) && Asks(1) ? 1 - last : Asks(0) ? 0 : Asks(1) ? 1 : turn;
                if (to != turn && open[turn] <= 0) turn = to;
                bool shut = to != turn || !Asks(turn);
                Get(dt, !shut);
            }
            // A cancela da outra linha está sempre fechada.
            open[1 - turn] = Mathf.MoveTowards(open[1 - turn], 0, dt / Gating);
            Show();
        }

        /// <summary>Põe as tiras ou o prato para a linha que tem a vez, e só depois abre a cancela dela.</summary>
        void Get(float dt, bool go)
        {
            bool there = Mathf.Abs(set - Want) < 1e-3f;
            open[turn] = Mathf.MoveTowards(open[turn], go && there ? 1 : 0, dt / Gating);
            if (!there && open[turn] <= 0) set = Mathf.MoveTowards(set, Want, dt / Setting);
        }
        /// <summary>Quanto a peça anda até ficar toda para lá da cancela, e até a entregar. Num tapete só se entrega já toda de fora.</summary>
        float behind, leave;

        void Place()
        {
            float up = kind == CrossKind.Vez && turn == 0 ? RealCross.StripUp * Mathf.Clamp01(Mathf.Min(at, 1 - at) * 8) : 0;
            item.t.SetPositionAndRotation(FactoryGrid.World(cell) + Dir.World(Way(turn)) * (at - 0.5f) + Vector3.up * (BeltPath.Top + up + item.HalfHeight), Dir.Yaw(Way(turn)) * Quaternion.Euler(0, item.twist, 0));
        }

        void Show()
        {
            if (Hops) HopShow(); else if (Bridge) body.Cleats(moved, Pitch); else body.Pose(set, Speed * (item != null ? Game.SimStep : 0), open);
        }

        // ---------- Para os ensaios ----------

        internal float Slid => Hops ? ran[1] : body.Slid;
        internal override IEnumerable<PartItem> Pieces => Riding;
        internal IEnumerable<PartItem> Riding => Hops ? riders.Select(r => r.item) : Bridge ? line.Select(r => r.item) : item != null ? new[] { item } : new PartItem[0];
        internal (int turn, float set, float[] open) Now => (turn, set, open);
        internal readonly int[] passed = new int[2];
        internal IEnumerable<float> Slack => line.Select(r => { r.item.Halves(out float a, out _); return r.s - a - (moved - r.cleat * Pitch); });
    }

    /// <summary>Os modelos aprovados dos três cruzamentos, com o que mexe à parte.</summary>
    sealed class CrossBody
    {
        readonly CrossKind kind;
        readonly Transform root;
        readonly Transform[] cleats = new Transform[0], rollers = new Transform[0];
        readonly Transform mover;
        readonly Transform[] arms = new Transform[2];
        readonly GameObject[] greens = new GameObject[2], reds = new GameObject[2];
        readonly Part.Group g = new Part.Group();
        readonly Renderer cloth;
        readonly MaterialPropertyBlock slide;
        static readonly int Slide = Shader.PropertyToID("_BaseMap_ST");
        bool posed;
        const float T = BeltPath.Top;

        public CrossBody(CrossKind kind, Transform parent)
        {
            this.kind = kind;
            root = new GameObject("Modelo").transform;
            root.SetParent(parent, false);
            Transform Of(string n, System.Action<Link> make, Transform to = null, bool both = true) => Part.Get("Cruzar, " + n, make).Show(to ? to : root, g, 0, both);
            if (kind == CrossKind.Ponte)
            {
                Of("ponte", k => RealCross.Bridge(k, false));
                cloth = Kit.Show("Tela", root, RealCross.Cloth(), Mats.Sample("RealBeltRubber")).GetComponent<Renderer>();
                slide = new MaterialPropertyBlock();
                g.Near(cloth);
                g.Far(cloth);
                cleats = new Transform[Mathf.CeilToInt(9f / 0.95f)];
                for (int i = 0; i < cleats.Length; i++) cleats[i] = Of("talisca", RealCross.Cleat, null, false);
                g.Close(root.gameObject);
                return;
            }
            if (kind == CrossKind.Vez)
            {
                Of("rolos", RealCross.Transfer);
                rollers = new Transform[RealCross.Rollers.Length];
                for (int i = 0; i < rollers.Length; i++) (rollers[i] = Of("rolo", RealCross.Roller)).localPosition = new Vector3(RealCross.Rollers[i], T - 0.024f, 0);
                mover = Of("tiras", RealCross.Lifter);
            }
            else
            {
                Of("base do prato", RealCross.TurnBase);
                mover = Of("prato", RealCross.TurnTop);
            }
            // Uma cancela por linha, no canto da célula, do lado de onde ela vem. O braço fica do lado de dentro.
            for (int l = 0; l < 2; l++)
            {
                var post = Of("poste", k => RealCross.Gate(k, new Link(), new Link(), new Link()));
                post.localPosition = new Vector3(-0.5f, 0, l == 0 ? -0.5f : 0.5f);
                post.localRotation = Quaternion.Euler(0, l == 0 ? 0 : 90, 0);
                post.localScale = new Vector3(-1, 1, 1);
                arms[l] = Of("braço", k => RealCross.Gate(new Link(), k, new Link(), new Link()), post);
                arms[l].localPosition = new Vector3(0, T + 0.08f, 0.06f);
                arms[l].localScale = new Vector3(0.88f, 1, 1);
                greens[l] = Of("luz verde", k => RealCross.Gate(new Link(), new Link(), k, new Link()), post, false).gameObject;
                reds[l] = Of("luz vermelha", k => RealCross.Gate(new Link(), new Link(), new Link(), k), post, false).gameObject;
            }
            g.Close(root.gameObject);
        }

        /// <summary>As taliscas andam com a tela. Por baixo, voltam sem se verem.</summary>
        public void Cleats(float moved, float pitch)
        {
            if (posed && !cloth.isVisible) return;
            posed = true;
            // A tela anda o mesmo que as taliscas.
            slide.SetVector(Slide, new Vector4(1, 1, 0, -Mathf.Repeat(moved * RealCross.ClothPerMetre, 1)));
            cloth.SetPropertyBlock(slide);
            float whole = cleats.Length * pitch, end = 0;
            for (int i = 1; i < RealCross.BridgePath.Length; i++) end += (RealCross.BridgePath[i] - RealCross.BridgePath[i - 1]).magnitude;
            for (int i = 0; i < cleats.Length; i++)
            {
                float s = Mathf.Repeat(moved + i * pitch, whole);
                bool on = s > 0.03f && s < end - 0.03f;
                if (cleats[i].gameObject.activeSelf != on) cleats[i].gameObject.SetActive(on);
                if (!on) continue;
                Vector3 p = Crossover.On(s), d = (Crossover.On(s + 0.02f) - Crossover.On(s - 0.02f)).normalized;
                cleats[i].localPosition = p;
                cleats[i].localRotation = Quaternion.LookRotation(d, RealCross.Up(d));
            }
        }

        /// <param name="set">Quanto as tiras subiram, ou quanto o prato rodou, de 0 a 1.</param>
        /// <param name="roll">O que os rolos andaram.</param>
        /// <summary>Para os ensaios: quanto o desenho da tela já correu.</summary>
        internal float Slid { get { cloth.GetPropertyBlock(slide); return slide.GetVector(Slide).w; } }

        public void Pose(float set, float roll, float[] open)
        {
            if (posed && !g.Seen) return;
            posed = true;
            if (kind == CrossKind.Vez) mover.localPosition = Vector3.up * (T + Mathf.Lerp(RealCross.StripDown, RealCross.StripUp, set));
            else mover.localRotation = Quaternion.Euler(0, Mathf.SmoothStep(0, 90, set), 0);
            if (roll > 0 && set < 0.5f) foreach (var r in rollers) r.localRotation *= Quaternion.Euler(0, 0, -roll / 0.024f * Mathf.Rad2Deg);
            for (int l = 0; l < 2; l++)
            {
                arms[l].localRotation = Quaternion.Euler(0, 0, -88 * Mathf.SmoothStep(0, 1, open[l]));
                bool go = open[l] > 0.97f;
                if (greens[l].activeSelf != go) greens[l].SetActive(go);
                if (reds[l].activeSelf == go) reds[l].SetActive(!go);
            }
        }
    }
}
