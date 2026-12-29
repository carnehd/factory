using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O controlo final: vê cada peça num pórtico, compara-a com as que o jogador aceita, e separa-as em três destinos: vender, armazém e lixo.
    /// O jogador diz para que destino vai cada uma das três saídas. Ocupa 3 células de largo por 2 de comprido.
    /// </summary>
    public sealed class Checker : Entity, IEmitter
    {
        /// <summary>Os destinos: vender, armazém e lixo. As saídas têm os mesmos números, pela ordem de RealControl: em frente, à esquerda e à direita.</summary>
        public const int Sell = RealControl.Sell, Stock = RealControl.Stock, Wrong = RealControl.Wrong, Front = Sell, Left = Stock, Right = Wrong;
        public static readonly string[] Names = { "vender", "o armazém", "o lixo" }, Sides = { "em frente", "da esquerda", "da direita" };
        /// <summary>Guardar todas no armazém.</summary>
        public const int All = -1;

        /// <summary>Células por segundo, o meio do cruzamento e a linha do laser, a contar da entrada, e a folga entre peças.</summary>
        const float Speed = 1.6f, Middle = 1.5f, Laser = Middle - RealControl.ScanAt, Gap = 0.04f;
        /// <summary>Segundos de um empurrão, e onde a pá deixa a peça.</summary>
        const float Pushing = 1.2f, Aside = 0.6f, Edge = 0.012f;
        /// <summary>O que cabe no pórtico.</summary>
        internal const float Tallest = 0.76f, Widest = 0.86f;

        /// <summary>A célula do cruzamento. O pórtico fica na de trás.</summary>
        public readonly Vector2Int cell;
        public readonly int rot;
        readonly int paid;
        readonly CheckerBody body;

        /// <summary>Para onde vai cada saída. Duas podem ir para o mesmo sítio, e pode faltar um.</summary>
        readonly int[] dest = { Sell, Stock, Wrong };
        /// <summary>Quando é que cada saída levou a última peça: com duas para o mesmo sítio, vai uma para cada.</summary>
        readonly int[] turn = new int[3];
        int turns;
        /// <summary>Quantas peças mandou por cada saída desde que se abriu a fábrica.</summary>
        internal readonly int[] By = new int[3];
        /// <summary>As contas e as últimas 100 peças.</summary>
        public readonly CheckerLog log = new CheckerLog();
        /// <summary>Aceita sempre o pedido de agora, mude ele para o que mudar.</summary>
        public bool Current { get; private set; } = true;
        /// <summary>As outras peças que aceita.</summary>
        public readonly List<FactoryData.WantData> wants = new List<FactoryData.WantData>();
        /// <summary>O que tinha a última peça errada, e ela.</summary>
        public string Why { get; private set; }
        public PartShape Bad { get; private set; }

        public override int Refund => paid;

        public static Vector2Int[] Footprint(Vector2Int c, int rot)
        {
            Vector2Int f = Dir.Cell(rot), r = Dir.Cell(rot + 1 & 3);
            return new[] { c, c + r, c - r, c - f, c - f + r, c - f - r };
        }
        /// <summary>As células, com a seta das que têm entrada ou saída.</summary>
        internal static IEnumerable<(Vector2Int, int)> Ways(Vector2Int c, int rot)
        {
            var all = Footprint(c, rot);
            var ways = new[] { rot & 3, rot + 1 & 3, rot + 3 & 3, rot & 3, -1, -1 };
            for (int i = 0; i < 6; i++) yield return (all[i], ways[i]);
        }

        Vector2Int InCell => cell - Dir.Cell(rot);
        public Vector2Int FeedCell => cell - Dir.Cell(rot) * 2;
        /// <summary>Para onde cada saída aponta.</summary>
        public int Way(int k) => k == Front ? rot : k == Left ? rot + 3 & 3 : rot + 1 & 3;
        public Vector2Int OutCell(int k) => cell + Dir.Cell(Way(k)) * (k == Front ? 1 : 2);

        // ---------- Para onde vai cada saída ----------

        public int Dest(int exit) => dest[exit];
        /// <summary>As peças já lidas continuam para onde iam.</summary>
        internal void Send(int exit, int to) => dest[exit] = to;
        /// <summary>Esta saída tem alguma coisa que recebe as peças?</summary>
        public bool Fitted(int exit) => Game.I.grid[OutCell(exit)] is Entity e && e.IsInput(OutCell(exit), Way(exit));
        public bool Reaches(int to) { for (int k = 0; k < 3; k++) if (dest[k] == to && Fitted(k)) return true; return false; }
        /// <summary>O destino da peça que está parada porque nenhum tapete vai para lá, ou -1.</summary>
        public int Lacking { get; private set; } = -1;
        /// <summary>O primeiro destino que faz falta e que nenhum tapete tem, ou -1. O armazém só faz falta se houver peças para guardar.</summary>
        public int Missing =>
            (Current || wants.Exists(w => w.stock != All)) && !Reaches(Sell) ? Sell
            : wants.Exists(w => w.stock == All || w.sent < w.stock) && !Reaches(Stock) ? Stock
            : !Reaches(Wrong) ? Wrong : -1;

        readonly LineEnd[] ends = new LineEnd[3];
        (int, int) endsFor = (-1, -1);
        /// <summary>Onde acaba a linha desta saída. Só se segue outra vez quando a fábrica muda.</summary>
        public LineEnd End(int exit)
        {
            var now = (Game.I.grid.Version, Game.I.BeltsVersion);
            if (endsFor != now) { endsFor = now; for (int k = 0; k < 3; k++) ends[k] = Follow.From(OutCell(k), Way(k)); }
            return ends[exit];
        }

        /// <summary>Uma peça chegou ao fim da linha: conta no controlo de onde saiu, com o dinheiro que entrou por ela.</summary>
        internal static void End(PartItem i, int to, int money, string why)
        {
            if (!(i.ticket is CheckerLog.Ticket t)) return;
            i.ticket = null;
            foreach (var e in Game.I.grid.entities)
                if (e is Checker k && k.id == t.checker) { k.log.End(t, to, money, why ?? $"O tapete {Sides[t.exit]} acaba no triturador"); return; }
        }

        public Checker(Vector2Int cell, int rot, Transform parent, int cost)
        {
            (this.cell, this.rot, paid) = (cell, rot & 3, cost);
            cells.AddRange(Footprint(cell, this.rot));
            go = new GameObject("Controlo");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(cell);
            go.transform.localRotation = Dir.Yaw(rot);
            body = new CheckerBody(go.transform);
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
        }

        internal Checker(FactoryData.CheckerData d, Vector2Int cell, int rot, Transform parent) : this(cell, rot, parent, Mathf.Max(0, d.paid))
        {
            id = d.id;
            Current = d.current;
            foreach (var w in d.wants ?? new List<FactoryData.WantData>()) if (!string.IsNullOrEmpty(w.name) && !wants.Exists(o => o.name == w.name)) wants.Add(new FactoryData.WantData { name = w.name, stock = Mathf.Max(All, w.stock), sent = Mathf.Max(0, w.sent) });
            log.Load(d);
            if (d.to != null && d.to.Length == 3) for (int k = 0; k < 3; k++) dest[k] = Mathf.Clamp(d.to[k], 0, 2);
            Why = string.IsNullOrEmpty(d.why) ? null : d.why;
            if (Why != null && !string.IsNullOrEmpty(d.piece)) Bad = ShapeText.Read(d.piece);
        }

        internal FactoryData.CheckerData Data(Vector2Int at)
        {
            var d = new FactoryData.CheckerData
            {
                cell = at, rot = rot, paid = paid, id = id, current = Current, why = Why, piece = Bad != null ? ShapeText.Of(Bad) : null, to = (int[])dest.Clone(),
                wants = wants.ConvertAll(w => new FactoryData.WantData { name = w.name, stock = w.stock, sent = w.sent })
            };
            log.Save(d);
            return d;
        }

        /// <summary>Só o aspeto, para as fotografias e para o que se tem na mão.</summary>
        public static void Look(Transform root) => new CheckerBody(root);

        // ---------- O que aceita ----------

        internal void AcceptCurrent(bool on) { Current = on; known.Clear(); }
        internal FactoryData.WantData Want(string name) => wants.Find(w => w.name == name);
        internal void Accept(string name, bool on)
        {
            if (on == (Want(name) != null)) return;
            if (on) wants.Add(new FactoryData.WantData { name = name }); else wants.RemoveAll(w => w.name == name);
            known.Clear();
        }
        /// <summary>Quantas desta vão para stock antes de se venderem. Zero recomeça a conta.</summary>
        internal void Keep(string name, int n)
        {
            if (Want(name) is not FactoryData.WantData w) return;
            w.stock = Mathf.Max(All, n);
            if (n == 0) w.sent = 0;
        }

        /// <summary>O que já se viu de cada forma: de que peça é, ou o que tem mal. Comparar demora, e uma linha manda muitas iguais.</summary>
        readonly Dictionary<PartShape, (FactoryData.WantData want, string why, string name)> known = new Dictionary<PartShape, (FactoryData.WantData, string, string)>();
        (Order now, int done) knownFor;

        /// <summary>O destino desta peça. Conta-a no que há para guardar, e guarda o motivo se estiver errada.</summary>
        internal int Judge(PartShape s) { var v = Read(s); Count(v, s); return v.to; }

        void Count((int to, FactoryData.WantData want, string why, string name) v, PartShape s)
        {
            if (v.to == Stock) v.want.sent++;
            if (v.to == Wrong) (Why, Bad) = (v.why, s);
        }

        /// <summary>Para onde devia ir esta peça, sem contar nada.</summary>
        (int to, FactoryData.WantData want, string why, string name) Read(PartShape s)
        {
            var book = Game.I.orders;
            if (knownFor != (book.Current, book.done.Count)) { known.Clear(); knownFor = (book.Current, book.done.Count); }
            if (!known.TryGetValue(s, out var r))
            {
                if (known.Count > 200) known.Clear();
                var models = book.Models();
                var mine = wants.Select(w => (w, m: models.Find(m => m.name == w.name))).Where(p => p.m != null).ToList();
                foreach (var (w, m) in mine) if (m.Ok(s)) { (r.want, r.name) = (w, m.name); break; }
                if (r.want == null && Current && book.Current.Accepts(s)) r.name = book.Current.title;
                else if (r.want == null && models.Find(m => m.Ok(s)) is OrderBook.Model other) (r.why, r.name) = (Unlisted, other.name);
                else if (r.want == null)
                {
                    var against = mine.ConvertAll(p => p.m);
                    if (Current) against.Insert(0, new OrderBook.Model { name = book.Current.title, order = book.Current });
                    // Compara-se com a mais parecida, e primeiro com as do mesmo material.
                    OrderBook.Model best = null;
                    float most = -1;
                    foreach (var m in against)
                    {
                        float like = (Order.SameMaterials(s, m.Shape) ? 1 : 0) + s.Similarity(m.Shape);
                        if (like > most) (most, best) = (like, m);
                    }
                    r.why = best == null ? "Não escolheste nenhuma peça para aceitar" : best.Wrong(s);
                    r.name = best?.name;
                }
                known[s] = r;
            }
            int k = r.why != null ? Wrong : r.want != null && (r.want.stock == All || r.want.sent < r.want.stock) ? Stock : Sell;
            return (k, r.want, r.why, r.name);
        }
        internal const string Unlisted = "Não está na lista das que aceita";

        // ---------- Entradas e saídas ----------

        sealed class Ride
        {
            public PartItem item;
            /// <summary>O que andou desde a entrada, e o que já foi para o lado.</summary>
            public float s, d;
            public float half, wide;
            /// <summary>A saída por onde vai, e o destino que lhe calhou.</summary>
            public int way = -1, to = -1;
            public string why, name;
            public bool aside;
            public float Far => Mathf.Max(half, wide);
        }
        readonly List<Ride> line = new List<Ride>();
        PartItem reserved;
        readonly Entity[] next = new Entity[3];
        readonly Ride[] going = new Ride[3];
        readonly float[] stuck = new float[3];
        /// <summary>O empurrão que está a dar, de 0 a 1, ou -1, e quanto a pá está subida.</summary>
        float push = -1, raise = 0.25f;
        Ride pushed;

        public bool EmitsTo(Vector2Int c, int dir) { for (int k = 0; k < 3; k++) if (c == OutCell(k) && dir == Way(k)) return true; return false; }
        public override bool IsInput(Vector2Int c, int dir) => c == InCell && dir == rot;
        Ride Last => line.FindLast(r => !r.aside);
        public override bool CanEnter(Vector2Int c, int dir) => IsInput(c, dir) && reserved == null && !off && (Last == null || Last.s - Last.half > 0.1f);
        public override bool HasRoom(PartItem i, Vector2Int c, int dir)
        {
            if (!CanEnter(c, dir)) return false;
            i.Halves(out float half, out _);
            return Last == null || Last.s - Last.half > half + Gap;
        }

        static string TooBig(PartItem i)
        {
            i.Halves(out _, out float across);
            string M(float v) => Measures.Cm(v / PartItem.Scale);
            return i.HalfHeight * 2 > Tallest + 1e-3f ? $"a peça tem {M(i.HalfHeight * 2)} de altura, e no pórtico cabem {M(Mathf.Floor(Tallest / PartItem.Scale * 100) / 100 * PartItem.Scale)}"
                : across * 2 > Widest + 1e-3f ? $"a peça tem {M(across * 2)} de largo, e no pórtico cabem {M(Mathf.Floor(Widest / PartItem.Scale * 100) / 100 * PartItem.Scale)}" : null;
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
            Game.I.hud.Toast($"Uma peça parou antes do controlo: {refused}.", true);
        }

        public override void Reserve(PartItem i, Vector2Int c) => reserved = i;
        internal override IEnumerable<PartItem> Pieces { get { foreach (var r in line) yield return r.item; } }
        public override void Unreserve(PartItem i) { if (reserved == i) reserved = null; }
        public override void Enter(PartItem i, Vector2Int c, int dir, float overshoot)
        {
            reserved = null;
            (i.offset, i.twist) = (Vector3.zero, 0);
            var r = new Ride { item = i, s = overshoot };
            i.Halves(out r.half, out r.wide);
            line.Add(r);
            Put(r);
        }

        public override bool Leaving => going[0] != null || going[1] != null || going[2] != null;
        public override void OnRemoved()
        {
            for (int k = 0; k < 3; k++) if (going[k] != null) next[k]?.Unreserve(going[k].item);
            foreach (var r in line) r.item.Destroy();
            line.Clear();
            Array.Clear(going, 0, 3);
        }

        /// <summary>O bilhete leva o que já se decidiu dela, para não se contar outra vez.</summary>
        internal override void Pack(List<Moving> to)
        {
            foreach (var r in line)
                to.Add(new Moving { item = r.item, a = r.way, b = (r.aside ? 1 : 0) | (r.way >= 0 && going[r.way] == r ? 2 : 0), x = r.s, y = r.d,
                    ticket = r.way >= 0 ? new CheckerLog.Ticket { to = r.to, name = r.name, why = r.why } : null });
        }

        internal override void Unpack(Moving f)
        {
            var r = new Ride { item = f.item, way = Mathf.Clamp(f.a, -1, 2), s = f.x, d = f.y, aside = (f.b & 1) != 0 };
            if (r.way >= 0) (r.to, r.name, r.why) = (f.ticket.to, f.ticket.name, f.ticket.why);
            f.item.Halves(out r.half, out r.wide);
            line.Add(r);
            if ((f.b & 2) != 0) going[r.way] = r;
            // A pá volta a dar-lhe o empurrão desde o princípio, e apanha-a onde ela ficou.
            if (r.aside && r.d < Aside - 1e-3f) (push, pushed) = (0, r);
            raise = Mathf.Max(raise, f.item.HalfHeight * 2 + 0.02f);
            Put(r);
        }

        internal override void Rejoin()
        {
            for (int k = 0; k < 3; k++) if (going[k] != null && (next[k] = Hold(going[k].item, OutCell(k), Way(k))) == null) going[k] = null;
        }

        /// <summary>A saída que está tapada, ou -1.</summary>
        public int Blocked { get { for (int k = 0; k < 3; k++) if (stuck[k] > 0.5f) return k; return -1; } }
        public bool Busy => line.Count > 0 && Blocked < 0 && Lacking < 0;
        /// <summary>O motivo por que o tapete da saída tapada não aceita a peça, ou null.</summary>
        public string Refused => Blocked is int k && k >= 0 && Game.I.grid[OutCell(k)] is Belt b ? b.Refusing : null;

        /// <summary>Guarda lugar para a peça no que está à saída. Falso se não há.</summary>
        bool Leave(Ride r, int k)
        {
            var c = OutCell(k);
            var e = Game.I.grid[c];
            if (e == null || e.off || !e.HasRoom(r.item, c, Way(k))) return false;
            // Em frente, tem de caber toda no tapete seguinte: se ele parar, não pode ficar com a traseira no caminho da pá.
            if (k == Front && e is Belt b)
                foreach (var o in b.on) { o.item.Halves(out float other, out _); if (o.t * b.Path - other < r.half * 2 + Gap) return false; }
            if (!e.Takes(r.item, c)) { e.Refuse(r.item, c); return false; }
            e.Reserve(r.item, c);
            (next[k], going[k]) = (e, r);
            return true;
        }

        void Pass(Ride r, int k, float over)
        {
            // O tapete pode ter sido apagado ou virado enquanto a peça saía.
            var c = OutCell(k);
            var e = next[k];
            if (e == null || e.removed || !e.IsInput(c, Way(k))) { if (e != null && !e.removed) e.Unreserve(r.item); r.item.Destroy(); }
            else
            {
                By[k]++;
                r.item.ticket = new CheckerLog.Ticket { checker = id, to = r.to, exit = k, shape = r.item.Shape, name = r.name, why = r.why };
                log.Out(r.item.ticket);
                e.Enter(r.item, c, Way(k), over);
            }
            (next[k], going[k]) = (null, null);
            line.Remove(r);
        }

        // ---------- Escolher a saída ----------

        /// <summary>A peça acabou de passar o laser: escolhe por onde vai. Falso se nenhum tapete vai para o destino dela, e aí fica à espera.</summary>
        bool Decide(Ride r)
        {
            var v = Read(r.item.Shape);
            int best = -1;
            for (int k = 0; k < 3; k++)
                if (dest[k] == v.to && Fitted(k) && (best < 0 || (stuck[k] > 0.5f, turn[k]).CompareTo((stuck[best] > 0.5f, turn[best])) < 0)) best = k;
            if (best < 0) { Lacking = v.to; return false; }
            Count(v, r.item.Shape);
            (r.way, r.to, r.why, r.name) = (best, v.to, v.why, v.name);
            turn[best] = ++turns;
            return true;
        }

        /// <summary>Esta peça pode seguir já por esta saída? Em frente, fica logo com o lugar.</summary>
        bool Open(Ride r, int k) => k == Front ? Leave(r, k) : stuck[k] == 0 && Clear(r, k);

        /// <summary>No meio do cruzamento, uma peça que tem outra saída para o mesmo sítio troca se a dela estiver cheia. Falso se nenhuma está livre.</summary>
        bool Choose(Ride r)
        {
            bool twins = false;
            for (int k = 0; k < 3; k++) twins |= k != r.way && dest[k] == r.to && Fitted(k);
            if (!twins) return true;
            if (Open(r, r.way)) return true;
            for (int k = 0; k < 3; k++)
                if (k != r.way && dest[k] == r.to && Fitted(k) && Open(r, k)) { r.way = k; turn[k] = ++turns; return true; }
            return r.way != Front;
        }

        // ---------- Andar ----------

        readonly float[] run = new float[3];
        readonly bool[] held = new bool[3];

        public override void Tick(float dt)
        {
            float step = Speed * dt, moved = 0, tall = reserved != null ? reserved.HalfHeight * 2 : 0;
            Array.Clear(run, 0, 3);
            Array.Clear(held, 0, 3);
            foreach (var r in line) tall = Mathf.Max(tall, r.item.HalfHeight * 2);
            // A pá só sobe o que for preciso para as peças passarem por baixo.
            float want = line.Count == 0 && reserved == null ? 0.25f : Mathf.Max(0.115f, tall + 0.02f);
            if (!off) raise = Mathf.MoveTowards(raise, want, 2.5f * dt);
            bool busy = push >= 0 && push < RealControl.Free;
            Lacking = -1;

            for (int i = 0; i < line.Count; i++)
            {
                var r = line[i];
                int k = r.way;
                if (off && (k < 0 || going[k] != r)) continue;
                if (r.aside)
                {
                    // Enquanto a pá a leva, é ela que manda.
                    if (r == pushed && r.d < Aside - 1e-3f) continue;
                    float to = r.d + step;
                    bool first = true;
                    foreach (var q in line) if (q != r && q.aside && q.way == k && q.d > r.d) { first = false; to = Mathf.Min(to, q.d - q.Far - Gap - r.Far); }
                    if (going[k] != r && to > Middle - r.Far - Edge && !(first && Leave(r, k))) { held[k] = first; to = Mathf.Min(to, Middle - r.Far - Edge); }
                    to = Mathf.Max(to, r.d);
                    run[k] = Mathf.Max(run[k], to - r.d);
                    r.d = to;
                    if (r.d >= Middle) { Pass(r, k, r.d - Middle); i--; }
                    continue;
                }
                float at = r.s + step;
                for (int j = 0; j < i; j++)
                {
                    var q = line[j];
                    // Uma que vai para o lado só deixa de contar quando já não está no caminho.
                    if (!q.aside || busy && q == pushed || q.d - q.Far < r.wide + 0.03f) at = Mathf.Min(at, q.s - q.half - Gap - r.half);
                }
                // Espera à porta do cruzamento que a pá acabe de subir.
                if (r.s + r.half <= 1 + 1e-4f && (busy || raise < want - 1e-3f)) at = Mathf.Min(at, 1 - r.half);
                // Já foi vista e nenhum tapete a leva: não sai do sítio, e tenta outra vez.
                if (k < 0 && r.s - r.half >= Laser)
                {
                    if (!Decide(r)) continue;
                    k = r.way;
                }
                if (k >= 0 && going[k] != r && r.s <= Middle + 1e-4f && at >= Middle - 1e-4f)
                {
                    bool free = Choose(r);
                    k = r.way;
                    if (!free) { held[k] = true; at = Mathf.Min(at, Middle); }
                }
                if (k == Front)
                {
                    float wait = 2 - r.half - Edge;
                    if (going[k] != r && at > wait && !Leave(r, k)) { held[k] = true; at = Mathf.Min(at, wait); }
                }
                else at = Mathf.Min(at, Middle);
                at = Mathf.Max(at, r.s);
                moved = Mathf.Max(moved, at - r.s);
                r.s = at;
                if (k < 0 && r.s - r.half >= Laser) Decide(r);
                if (k == Front && r.s >= (next[k] is Belt ? 2 + r.half + 0.02f : 2) && going[k] == r) { Pass(r, k, r.s - 2); i--; continue; }
                if (k > 0 && push < 0 && r.s >= Middle - 1e-4f && Clear(r, k)) (push, pushed, r.aside) = (0, r, true);
            }
            for (int k = 0; k < 3; k++) stuck[k] = held[k] ? stuck[k] + dt : 0;

            float reach = 0;
            if (pushed != null)
            {
                reach = Aside - pushed.wide - RealControl.Thick;
                if (!off) push = Mathf.Min(1, push + dt / Pushing);
            }
            body.Move(moved, run, push, pushed != null && pushed.way == Right ? -1 : 1, pushed != null ? pushed.wide + RealControl.Thick + 0.02f : 0, reach, raise);
            if (pushed != null)
            {
                // Vai encostada à pá.
                if (push > 0.3f && push < RealControl.Let && body.Low) pushed.d = Mathf.Clamp(body.Reach + RealControl.Thick + pushed.wide, pushed.d, Aside);
                if (push >= RealControl.Let) pushed.d = Mathf.Max(pushed.d, Aside);
                if (push >= 1) (push, pushed) = (-1, null);
            }
            foreach (var r in line) Put(r);
            See();
        }

        /// <summary>Há lugar para esta neste lado?</summary>
        bool Clear(Ride r, int k)
        {
            foreach (var q in line) if (q != r && q.aside && q.way == k && q.d - q.Far < Aside + r.Far + Gap) return false;
            return true;
        }

        /// <summary>O laser risca a peça que está debaixo dele, e o ecrã mostra o resultado da última.</summary>
        void See()
        {
            Ride under = null;
            foreach (var r in line) if (r.way < 0 && r.s + r.half > Laser) under = r;
            Ride seen = line.FindLast(r => r.way >= 0);
            body.See(under != null ? under.wide : 0, under != null ? under.item.HalfHeight * 2 : 0, under != null ? -1 : seen?.to ?? -1, seen?.way ?? -1);
        }

        void Put(Ride r)
        {
            // Já no tapete do lado, endireita-se para andar de frente, como nas curvas dos tapetes.
            float turn = r.aside ? Mathf.SmoothStep(0, 1, (r.d - Aside) / 0.7f) * (r.way == Right ? 90 : -90) : 0;
            var side = r.aside ? Dir.World(Way(r.way)) * r.d : Vector3.zero;
            r.item.t.SetPositionAndRotation(FactoryGrid.World(cell) + Dir.World(rot) * (r.s - Middle) + side + Vector3.up * (BeltPath.Top + r.item.HalfHeight), Dir.Yaw(rot) * Quaternion.Euler(0, turn, 0));
        }

        // ---------- Para os ensaios ----------

        internal IEnumerable<(Transform t, float s, float d, float half, float wide, float tall, bool aside)> Riding => line.Select(r => (r.item.t, r.s, r.d, r.half, r.wide, r.item.HalfHeight * 2, r.aside));
        /// <summary>O fundo da pá, a contar do tapete, e onde ela está para o lado.</summary>
        internal (float under, float at) Blade => (body.Under, body.Reach);
    }

    /// <summary>O modelo aprovado do controlo, com o tapete da entrada e os das duas saídas do lado.</summary>
    sealed class CheckerBody
    {
        /// <summary>Quanto sobem o pórtico e a calha, para um cubo inteiro passar por baixo.</summary>
        const float Rise = 0.213f, Lift = 0.65f;
        readonly RealControl model;
        readonly RealBelt entry;
        readonly RealBelt[] exits = new RealBelt[3];
        (float, float, int, int) seen = (-1, -1, -2, -2);
        float push = -2, up = -1;

        public CheckerBody(Transform parent)
        {
            // O modelo anda para -Z: fica virado ao contrário.
            var turned = new GameObject("Modelo").transform;
            turned.SetParent(parent, false);
            turned.localRotation = Quaternion.Euler(0, 180, 0);
            model = new RealControl(turned, Rise, Lift);
            entry = new RealBelt(new[] { (Vector3.forward, 2, 2) }, turned, false, true, false);
            exits[Checker.Stock] = new RealBelt(new[] { (Vector3.right, 1, 1) }, turned, true, false, false);
            exits[Checker.Wrong] = new RealBelt(new[] { (Vector3.left, 3, 3) }, turned, true, false, false);
            model.Push(0, 1, 0, 0, 0.25f);
        }

        public bool Low => model.Low;
        /// <summary>Quanto a pá já andou para o lado para onde empurra.</summary>
        public float Reach { get; private set; }
        public float Under { get; private set; }

        public void Move(float moved, float[] run, float push, int side, float back, float reach, float up)
        {
            if (moved > 0) { entry.Move(moved); model.Roll(moved); }
            for (int k = 1; k < 3; k++) if (run[k] > 0) exits[k].Move(run[k]);
            if (this.push == push && this.up == up) return;
            (this.push, this.up) = (push, up);
            model.Push(Mathf.Max(0, push), side, back, reach, up);
            Reach = model.Paddle * side;
            Under = model.Under;
        }

        public void See(float wide, float tall, int verdict, int exit)
        {
            if (seen == (wide, tall, verdict, exit)) return;
            bool other = (seen.Item3, seen.Item4) != (verdict, exit);
            seen = (wide, tall, verdict, exit);
            model.Scan(-wide, wide, tall);
            if (other) model.Verdict(verdict, exit);
        }
    }
}
