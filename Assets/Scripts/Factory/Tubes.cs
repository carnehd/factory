using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Vai em número para o ficheiro: os novos entram no fim.</summary>
    public enum TubeKind { Plástico, Aço }

    /// <summary>Um bocado de tubo, numa célula do teto de um nível. Cabem até três, lado a lado.</summary>
    public sealed class Tube
    {
        public readonly Vector2Int cell;
        public readonly TubeKind kind;
        /// <summary>Para que lados continua: um bit por direção.</summary>
        public int links;
        /// <summary>O lugar em cada lado, dois bits por direção: 0 ao meio, 1 para +X ou +Z, 2 para o outro.</summary>
        internal int at;
        /// <summary>Junto a que lado troca de lugar. Só para o desenho.</summary>
        internal int jog;
        /// <summary>Cor da tinta que tem dentro, ou -1.</summary>
        public int ink = -1;
        /// <summary>Células até à bomba mais perto, ou -1 sem bomba.</summary>
        internal int far = -1;
        internal int next = -1;
        /// <summary>As bombas de onde vem a tinta deste tubo (ver Tubes.Refresh).</summary>
        internal List<Tap> taps;
        internal float wait;
        internal GameObject go;
        internal string look;
        internal List<RealTube.Leg> legs;
        internal MeshRenderer[] paint;

        public Tube(Vector2Int cell, TubeKind kind) => (this.cell, this.kind) = (cell, kind);
        public bool Has(int d) => (links >> (d & 3) & 1) != 0;
        /// <summary>O lugar por onde passa deste lado: -1, 0 ou 1. É o mesmo visto das duas células.</summary>
        public int Lane(int d) => Tubes.LaneOf(at, d);
        internal void Move(int d, int lane) => at = Tubes.WithLane(at, d, lane);
        public int Ways { get { int n = 0; for (int d = 0; d < 4; d++) if (Has(d)) n++; return n; } }
    }

    /// <summary>Bombas da mesma cor, e que parte da tinta de um tubo sai delas: tudo, ou a parte dessa cor numa mistura.</summary>
    internal readonly struct Tap
    {
        public readonly float share;
        public readonly List<Pump> pumps;
        public Tap(float share, List<Pump> pumps) => (this.share, this.pumps) = (share, pumps);
        public bool Dry => pumps.TrueForAll(p => p.Litres <= 0);
    }

    /// <summary>
    /// Os tubos de tinta: andam no teto de cada nível, até três por célula, sem se cruzarem. Um tubo por cima de uma bomba liga-se
    /// a ela, e um que acaba na entrada de uma cabine dá-lhe a tinta. O que está ligado leva sempre uma só cor.
    /// </summary>
    public sealed partial class Tubes
    {
        /// <summary>Segundos que a tinta leva a passar uma célula.</summary>
        const float Flow = 0.15f;

        readonly Game game;
        readonly FactoryGrid grid;
        readonly Dictionary<Vector2Int, List<Tube>> map;
        int seen = -1;

        public Tubes(Game game)
        {
            this.game = game;
            grid = game.grid;
            map = grid.tubes;
        }

        /// <summary>O primeiro tubo desta célula, ou null.</summary>
        public Tube At(Vector2Int c) => map.TryGetValue(c, out var t) ? t[0] : null;
        /// <summary>Todos os desta célula, ou null.</summary>
        public List<Tube> All(Vector2Int c) => map.TryGetValue(c, out var t) ? t : null;
        /// <summary>O mesmo tubo na célula ao lado, ou null se não continua para lá.</summary>
        public Tube Next(Tube t, int d)
        {
            if (!t.Has(d) || !map.TryGetValue(t.cell + Dir.Cell(d), out var all)) return null;
            foreach (var n in all) if (n.Has(d + 2) && n.Lane(d + 2) == t.Lane(d)) return n;
            return null;
        }
        public static int Price(TubeKind k) => Balance.TubePrice[(int)k];
        public static string NameOf(TubeKind k) => k == TubeKind.Aço ? "aço" : "plástico";

        // ---------- O que fica por baixo ----------

        /// <summary>Daqui sobe a tinta de uma bomba, ou a cor feita por uma misturadora.</summary>
        internal bool Foot(Vector2Int c) => grid[c] is Pump || grid[c] is Vat { Mixes: true } v && v.Out == c;
        /// <summary>A misturadora ou o depósito onde os tubos desta célula acabam, ou null.</summary>
        internal Vat EndsAt(Vector2Int c) => grid[c] is Vat v && v.cell == c ? v : null;

        /// <summary>A célula de cada uma das três entradas de tinta de uma cabine, pela ordem de RealBooth.InletAt.</summary>
        public static Vector2Int InletCell(Vector2Int center, int rot, int i) => i == 2 ? center : center + Dir.Cell(rot) + (i == 1 ? Dir.Cell(rot + 3) : Vector2Int.zero);
        public static Vector2Int InletCell(Machine m, int i) => InletCell(m.center, m.rot, i);
        static int InletNo(Vector2Int c, Vector2Int center, int rot)
        {
            for (int i = 0; i < RealBooth.Inlets; i++) if (InletCell(center, rot, i) == c) return i;
            return -1;
        }

        Machine BoothAt(Vector2Int c) => grid[c] is Machine m && m.bp.IsBooth ? m : null;
        /// <summary>A cabine que tem a entrada de tinta nesta célula, ou null.</summary>
        public Machine Inlet(Vector2Int c) => BoothAt(c) is Machine m && InletNo(c, m.center, m.rot) >= 0 ? m : null;

        /// <summary>O tubo que acaba na entrada de tinta desta célula, ou null. Os outros só passam por cima.</summary>
        public Tube Drop(Vector2Int c)
        {
            if (map.TryGetValue(c, out var all) && Inlet(c) != null) foreach (var t in all) if (t.Ways <= 1) return t;
            return null;
        }

        /// <summary>Porque é que não pode passar um tubo por aqui, ou null. Os tubos que já lá estão não contam.</summary>
        string Shut(Vector2Int c) =>
            !FactoryGrid.Inside(c) ? "Os tubos só andam por dentro da fábrica."
            : grid.Covered(c, 2) ? "Aqui passa um tapete junto ao teto: o tubo tem de dar a volta."
            : grid[c] is LiftStation ? "Está aqui um elevador: o tubo tem de dar a volta."
            : grid[c] is BufferRack r && (FactoryGrid.Level(c) != FactoryGrid.Level(r.cell) || BufferRack.HighAt(c, r.cell, r.rot, r.size)) ? "Está aqui um pulmão alto: o tubo tem de dar a volta."
            : BoothAt(c) != null && Inlet(c) == null ? "Aqui sai o ar da cabine. As três entradas de tinta ficam nos outros cantos." : null;

        /// <summary>
        /// O forno chega ao teto. Um tubo novo dá a volta; os que já estavam por cima de um forno de antes ficam onde estão.
        /// </summary>
        string Tall(Vector2Int c) => grid[c] is Machine { bp: { IsFurnace: true } } ? "Está aqui um forno, que chega ao teto: o tubo tem de dar a volta." : null;

        /// <summary>Porque é que esta máquina não pode ficar aqui, por causa dos tubos. Null se pode.</summary>
        public string Refuse(MachineBlueprint bp, Vector2Int center, int rot)
        {
            if (bp != null && bp.IsFurnace) return Over(Machine.Footprint(center, rot, bp)) ? "Passa aqui um tubo de tinta, e o forno chega ao teto. Muda primeiro o tubo." : null;
            if (bp == null || !bp.IsBooth) return null;
            var all = Machine.Footprint(center, rot, bp);
            const string no = "Passa aqui um tubo de tinta. Por cima da cabine só ficam os tubos que acabam nas entradas dela.";
            foreach (var c in all)
            {
                if (!(All(c) is List<Tube> here)) continue;
                if (InletNo(c, center, rot) < 0 || here.FindAll(t => t.Ways <= 1).Count > 1) return no;
                foreach (var from in here)
                {
                    // Segue-se o tubo por cima da cabine: só pode sair dela uma vez.
                    int outs = 0;
                    var open = new List<Tube> { from };
                    for (int i = 0; i < open.Count; i++)
                    {
                        if (open[i].Ways > 2) return no;
                        for (int d = 0; d < 4; d++)
                            if (Next(open[i], d) is Tube n) { if (System.Array.IndexOf(all, n.cell) < 0) outs++; else if (!open.Contains(n)) open.Add(n); }
                    }
                    if (outs > 1) return no;
                }
            }
            return null;
        }

        public bool Over(IEnumerable<Vector2Int> cells) { foreach (var c in cells) if (map.ContainsKey(c)) return true; return false; }

        // ---------- Redes ----------

        /// <summary>Tudo o que está ligado a este tubo.</summary>
        public List<Tube> Net(Tube from)
        {
            var all = new List<Tube> { from };
            var done = new HashSet<Tube>(all);
            for (int i = 0; i < all.Count; i++)
                for (int d = 0; d < 4; d++)
                    if (Next(all[i], d) is Tube n && done.Add(n)) all.Add(n);
            return all;
        }

        public List<Pump> PumpsOf(List<Tube> net)
        {
            var all = new List<Pump>();
            foreach (var t in net) if (grid[t.cell] is Pump p) all.Add(p);
            return all;
        }

        /// <summary>As cabines a que este tubo dá tinta.</summary>
        public int Fed(List<Tube> net)
        {
            int n = 0;
            foreach (var t in net) if (Drop(t.cell) == t || EndsAt(t.cell) is Vat v && (v.Mixes || v.from == t)) n++;
            return n;
        }

        static string TooFar(TubeKind k) => k == TubeKind.Plástico
            ? $"O tubo de plástico só tem força até {Balance.TubeReach[0]} células. O de aço chega a {Balance.TubeReach[1]}."
            : $"O tubo de aço só tem força até {Balance.TubeReach[1]} células.";

        const string TwoColours = "Estes tubos levam cores diferentes. Cada tubo só leva uma cor.";

        // ---------- Desenhar ----------

        /// <summary>Porque é que não se pode pôr um tubo por este caminho, ou null se pode. Não olha ao dinheiro.</summary>
        /// <param name="moving">O troço que vai sair daqui para fazer este.</param>
        /// <param name="from">O tubo de onde se puxa, se a primeira célula tiver mais do que um.</param>
        /// <param name="to">Aquele a que se quer juntar a outra ponta.</param>
        public string Refuse(IReadOnlyList<Vector2Int> path, TubeKind kind, ICollection<Tube> moving = null, Tube from = null, Tube to = null) => Solve(path, kind, moving, from, to).no;

        /// <summary>Porque é que a ponta deste caminho fica ao lado do tubo que lá está, sem se juntar a ele. Null se se junta.</summary>
        public string Beside(IReadOnlyList<Vector2Int> path, TubeKind kind, ICollection<Tube> moving = null, Tube from = null, Tube to = null) => Solve(path, kind, moving, from, to).beside;

        /// <summary>Quantas células deste caminho são tubo novo.</summary>
        public int Fresh(IReadOnlyList<Vector2Int> path, ICollection<Tube> moving = null, TubeKind kind = TubeKind.Plástico, Tube from = null, Tube to = null)
        {
            if (path.Count < 2) return Hosts(path[0], moving, null).Count > 0 ? 0 : 1;
            var plan = Solve(path, kind, moving, from, to);
            if (plan.no == null) return path.Count - (plan.from != null ? 1 : 0) - (plan.to != null ? 1 : 0);
            return path.Count - (Hosts(path[0], moving, null).Count > 0 ? 1 : 0) - (Hosts(path[path.Count - 1], moving, null).Count > 0 ? 1 : 0);
        }

        /// <summary>Põe o tubo. Quem chama já viu que pode.</summary>
        internal void Lay(IReadOnlyList<Vector2Int> path, TubeKind kind, Tube from = null, Tube to = null)
        {
            var plan = Solve(path, kind, null, from, to);
            if (plan.no != null) return;
            var lanes = Arrange(path, plan);
            foreach (var (tube, side, lane) in lanes.moved) tube.Move(side, lane);
            Tube before = null;
            for (int i = 0; i < path.Count; i++)
            {
                var t = i == 0 ? plan.from : i == path.Count - 1 ? plan.to : null;
                if (t == null)
                {
                    t = new Tube(path[i], kind);
                    if (!map.TryGetValue(path[i], out var all)) map[path[i]] = all = new List<Tube>();
                    all.Add(t);
                }
                if (before != null)
                {
                    int d = Dir.From(path[i] - path[i - 1]);
                    before.links |= 1 << d;
                    before.Move(d, lanes.mine[i - 1]);
                    t.links |= 1 << Dir.Opposite(d);
                    t.Move(d + 2, lanes.mine[i - 1]);
                }
                before = t;
            }
            Settle(path);
            Refresh();
        }

        /// <summary>Tira estes bocados de tubo. Devolve quanto tinham custado.</summary>
        /// <param name="last">Falso quando a seguir se põe outro no lugar deles.</param>
        internal int Cut(IEnumerable<Tube> tubes, bool last = true)
        {
            int paid = 0;
            foreach (var t in new List<Tube>(tubes))
            {
                if (!(All(t.cell) is List<Tube> all) || !all.Contains(t)) continue;
                paid += Price(t.kind);
                for (int d = 0; d < 4; d++) if (Next(t, d) is Tube n) { n.links &= ~(1 << Dir.Opposite(d)); n.Move(d + 2, 0); }
                all.Remove(t);
                if (all.Count == 0) map.Remove(t.cell);
                if (t.go) Object.Destroy(t.go);
            }
            if (last) Refresh();
            return paid;
        }

        /// <summary>O troço seguido a que este bocado pertence: vai até aos ramais, às pontas ou a mudar de tipo.</summary>
        public List<Tube> Run(Tube from)
        {
            var all = new List<Tube>();
            if (from == null || from.Ways > 2) return all;
            all.Add(from);
            for (int d = 0; d < 4; d++)
            {
                int way = d;
                for (var t = Next(from, d); t != null && t.Ways <= 2 && t.kind == from.kind && !all.Contains(t); t = Next(t, way))
                {
                    all.Add(t);
                    int on = -1;
                    for (int k = 0; k < 4; k++) if (t.Has(k) && k != Dir.Opposite(way)) on = k;
                    if (on < 0) break;
                    way = on;
                }
            }
            return all;
        }

        // ---------- Bombas ----------

        /// <summary>Porque é que uma bomba não pode ficar aqui, ou null.</summary>
        public string RefusePump(Vector2Int c, int ink, Pump moving = null)
        {
            if (grid.Barred(c, moving)) return "Aqui não cabe. A bomba ocupa 1 célula.";
            if (!(At(c) is Tube t)) return null;
            if (All(c).Count > 1) return "Passam aqui vários tubos, e uma bomba só se liga a um. Põe-na onde passe só esse.";
            var net = Net(t);
            var pumps = PumpsOf(net);
            pumps.Remove(moving);
            if (pumps.Exists(p => p.Ink != ink) || net.Exists(n => grid[n.cell] is Vat { Mixes: true } v && v.Out == n.cell)) return TwoColours;
            var graph = new Graph();
            foreach (var n in net) graph.Add(n.kind);
            for (int i = 0; i < net.Count; i++) for (int d = 0; d < 2; d++) if (Next(net[i], d) is Tube n) graph.Link(i, net.IndexOf(n));
            var at = new List<int> { net.IndexOf(t) };
            for (int i = 0; i < net.Count; i++) if (pumps.Exists(p => p.cell == net[i].cell)) at.Add(i);
            return graph.Strain(at) > 1.0001f ? "Daqui a bomba não tem força para o tubo todo." : null;
        }

        /// <summary>Células que ainda têm tinta de outra cor, e que se perde ao mudar esta bomba para esta cor.</summary>
        public int Lost(Pump p, int ink)
        {
            return At(p.cell) is Tube t ? Lost(t, ink) : 0;
        }

        /// <summary>O mesmo, a contar deste tubo e de tudo o que vem depois dos depósitos abertos que ele enche.</summary>
        int Lost(Tube from, int ink)
        {
            int n = 0;
            var done = new HashSet<Tube>();
            var open = new Queue<Tube>();
            open.Enqueue(from);
            while (open.Count > 0)
            {
                if (done.Contains(open.Peek())) { open.Dequeue(); continue; }
                foreach (var o in Net(open.Dequeue()))
                {
                    done.Add(o);
                    if (o.ink >= 0 && o.ink != ink) n++;
                    if (EndsAt(o.cell) is Vat { Mixes: false, Closed: false } v && v.from == o) foreach (var next in All(o.cell)) if (next != o) open.Enqueue(next);
                }
            }
            return n;
        }

        /// <summary>O mesmo, ao mudar a cor que esta misturadora faz.</summary>
        public int Lost(Vat v, int ink) => At(v.Out) is Tube t ? Lost(t, ink) : 0;

        /// <summary>Porque é que uma misturadora ou um depósito não pode ficar aqui, ou null.</summary>
        public string RefuseVat(VatKind kind, Vector2Int c, int rot, Vat moving = null)
        {
            foreach (var p in Vat.Footprint(kind, c, rot))
                if (grid.Barred(p, moving)) return kind == VatKind.Misturadora ? "Aqui não cabe. A misturadora ocupa 2 células, lado a lado." : "Aqui não cabe. O depósito ocupa 1 célula.";
            if (All(c) is List<Tube> here && (here.Exists(t => t.Ways > 1) || here.Count > (kind == VatKind.Misturadora ? 3 : 2))) return "Passa aqui um tubo de tinta. Por cima só ficam os que acabam nas bocas dela.";
            if (kind != VatKind.Misturadora || !(All(c + Dir.Cell(rot + 1)) is List<Tube> above)) return null;
            if (above.Count > 1) return "Passam aqui vários tubos, e a saída da misturadora só se liga a um.";
            var net = Net(above[0]);
            return net.Exists(t => grid[t.cell] is Pump || grid[t.cell] is Vat { Mixes: true } v && v != moving && v.Out == t.cell) ? TwoColours : null;
        }

        /// <summary>O que custa essa tinta, em euros inteiros.</summary>
        public static int FlushPrice(int cells) => Mathf.CeilToInt(cells * Balance.TubeFlush - 0.001f);

        // ---------- Tinta ----------

        /// <summary>Alguma coisa mudou: vê o que está ligado a quê e refaz os modelos que mudaram.</summary>
        /// <param name="now">A tinta chega já, em vez de ir a andar pelo tubo.</param>
        public void Refresh(bool now = false)
        {
            seen = grid.Version;
            var every = Every();
            foreach (var t in every) t.far = -1;

            // Cada rede, quem lhe dá a tinta e de que cor.
            var nets = new List<List<Tube>>();
            var of = new Dictionary<Tube, int>();
            foreach (var first in every)
            {
                if (of.ContainsKey(first)) continue;
                var net = Net(first);
                foreach (var t in net) of[t] = nets.Count;
                nets.Add(net);
            }
            int[] inks = new int[nets.Count], from = new int[nets.Count];
            var feet = nets.ConvertAll(_ => new List<Vector2Int>());
            void Give(int n, int ink, Vector2Int at) { (inks[n], from[n]) = (ink, from[n] + 1); feet[n].Add(at); }
            var vats = new List<Vat>();
            foreach (var e in grid.entities) if (e is Vat v) { vats.Add(v); v.from = null; }
            for (int n = 0; n < nets.Count; n++)
            {
                inks[n] = -1;
                foreach (var p in PumpsOf(nets[n])) Give(n, p.Ink, p.cell);
            }
            foreach (var v in vats) if (v.Mixes && At(v.Out) is Tube t) Give(of[t], -1, v.Out);
            // Um depósito fechado dá o que tem. Um aberto enche do primeiro tubo que traga tinta, e só depois a dá aos outros.
            void Pour(Vat v) { foreach (var t in All(v.cell) ?? new List<Tube>()) if (t != v.from && from[of[t]] == 0) Give(of[t], v.Ink, v.cell); }
            foreach (var v in vats) if (!v.Mixes && v.Closed) Pour(v);
            for (bool again = true; again;)
            {
                again = false;
                foreach (var v in vats)
                {
                    if (v.Mixes)
                    {
                        int has = 0;
                        bool odd = false;
                        foreach (var t in All(v.cell) ?? new List<Tube>())
                            if (inks[of[t]] is int k && k >= 0) { if (Paints.IsBase(k)) has |= 1 << System.Array.FindIndex(Paints.Parts(k), p => p > 0); else odd = true; }
                        int was = v.Ink;
                        v.Take(has, odd);
                        if (At(v.Out) is Tube o && inks[of[o]] != v.Ink) { inks[of[o]] = v.Ink; again = true; }
                    }
                    else if (!v.Closed && v.from == null && (All(v.cell) ?? new List<Tube>()).Find(t => from[of[t]] > 0) is Tube source)
                    {
                        v.from = source;
                        if (inks[of[source]] >= 0) v.Fill(inks[of[source]]);
                        Pour(v);
                        again = true;
                    }
                    else if (!v.Closed && v.from != null && inks[of[v.from]] is int late && late >= 0 && late != v.Ink)
                    {
                        // A cor chegou depois: passa-a adiante.
                        v.Fill(late);
                        foreach (var t in All(v.cell)) if (t != v.from && feet[of[t]].Contains(v.cell)) inks[of[t]] = late;
                        again = true;
                    }
                }
                // Ninguém enche estes: dão o que têm guardado.
                if (!again) foreach (var v in vats) if (!v.Mixes && !v.Closed && v.from == null && (All(v.cell) ?? new List<Tube>()).Exists(t => from[of[t]] == 0)) { Pour(v); again = true; break; }
            }

            // De que bombas sai a tinta de cada rede, através das misturadoras e dos depósitos abertos. O que um depósito tem guardado, fechado
            // ou sem ninguém a enchê-lo, não gasta de nenhuma.
            List<Tap> TapsOf(int n)
            {
                var all = new List<Tap>();
                var own = PumpsOf(nets[n]);
                if (own.Count > 0) { all.Add(new Tap(1, own)); return all; }
                foreach (var v in vats)
                {
                    if (!v.Mixes)
                    {
                        if (v.from != null && feet[n].Contains(v.cell)) return TapsOf(of[v.from]);
                        continue;
                    }
                    if (v.Ink < 0 || !(At(v.Out) is Tube o) || of[o] != n) continue;
                    var parts = Paints.Parts(v.Ink);
                    float sum = 0;
                    foreach (int p in parts) sum += p;
                    for (int b = 0; b < parts.Length; b++)
                    {
                        if (parts[b] == 0) continue;
                        // Vários tubos com a mesma cor de base contam como um só.
                        var same = new List<Pump>();
                        bool stored = false;
                        foreach (var t in All(v.cell) ?? new List<Tube>())
                        {
                            if (inks[of[t]] != Paints.BaseId(b)) continue;
                            var up = TapsOf(of[t]);
                            stored |= up.Count == 0;
                            foreach (var tap in up) same.AddRange(tap.pumps);
                        }
                        if (!stored && same.Count > 0) all.Add(new Tap(parts[b] / sum, same));
                    }
                }
                return all;
            }

            for (int n = 0; n < nets.Count; n++)
            {
                var net = nets[n];
                int ink = inks[n];
                var taps = TapsOf(n);
                var open = new List<Tube>();
                foreach (var t in net) if (feet[n].Contains(t.cell)) { t.far = 0; open.Add(t); }
                for (int i = 0; i < open.Count; i++)
                    for (int d = 0; d < 4; d++)
                        if (Next(open[i], d) is Tube o && o.far < 0) { o.far = open[i].far + 1; open.Add(o); }
                foreach (var t in net)
                {
                    t.taps = taps;
                    if (ink < 0 || now) { t.wait = 0; t.ink = t.next = ink; }
                    else if (t.ink == ink) (t.next, t.wait) = (ink, 0);
                    else if (t.next != ink || t.wait <= 0) (t.next, t.wait) = (ink, (t.far + 1) * Flow);
                }
                foreach (var p in PumpsOf(net)) p.Feeds = Fed(net);
            }
            foreach (var e in grid.entities) if (e is Pump p && At(p.cell) == null) p.Feeds = 0;
            foreach (var v in vats)
            {
                v.Feeds = 0;
                if (v.Mixes) { if (At(v.Out) is Tube t) v.Feeds = Fed(nets[of[t]]); }
                else foreach (var t in All(v.cell) ?? new List<Tube>()) if (t != v.from) v.Feeds += Fed(nets[of[t]]);
            }
            foreach (var t in every) Show(t);
            foreach (var v in vats) if (v.Mixes) v.Mark((All(v.cell) ?? new List<Tube>()).ConvertAll(t => { var p = Lines(t)[0].p; return (p[p.Length - 1], inks[of[t]]); }));
            Feed();
        }

        List<Tube> Every()
        {
            var every = new List<Tube>();
            foreach (var all in map.Values) every.AddRange(all);
            return every;
        }

        /// <summary>A tinta chega às cabines, a cada uma por até três tubos.</summary>
        void Feed()
        {
            foreach (var e in grid.entities)
                if (e is Machine m && m.bp.IsBooth) m.Feed(i => Drop(InletCell(m, i)) is Tube { Ways: 1 } t ? t.ink : Machine.NoTube, i => Drop(InletCell(m, i)) is Tube { Ways: 1 } t ? t.taps : null);
        }

        // ---------- Rato ----------

        /// <summary>O tubo deste nível que está debaixo do rato, onde ele se vê: no teto. Ganha o mais perto da câmara.</summary>
        public Tube Under(Ray ray, int level, float slack)
        {
            Tube best = null;
            float near = float.MaxValue, close = float.MaxValue;
            foreach (var all in map.Values)
            {
                if (FactoryGrid.Level(all[0].cell) != level) continue;
                Vector3 floor = FactoryGrid.World(all[0].cell);
                foreach (var t in all)
                    foreach (var leg in Lines(t))
                        for (int k = 1; k < leg.p.Length; k++)
                        {
                            // Vê a que distância o raio passa deste bocado, por pontos.
                            Vector3 a = leg.p[k - 1], step = leg.p[k] - a;
                            int n = Mathf.Max(1, Mathf.CeilToInt(step.magnitude / 0.08f));
                            for (int i = 0; i <= n; i++)
                            {
                                Vector3 p = floor + a + step * ((float)i / n);
                                float far = Vector3.Dot(p - ray.origin, ray.direction), off = Vector3.Cross(p - ray.origin, ray.direction).magnitude;
                                if (far <= 0 || off >= (all.Count > 1 ? 0.045f : 0.07f) + slack * far) continue;
                                // Entre os que vão a par, ganha aquele em que o rato toca melhor.
                                if (best != null && (best.cell == t.cell ? off >= close : far >= near)) continue;
                                (best, near, close) = (t, far, off);
                            }
                        }
            }
            return best;
        }

        /// <summary>O tubo desta célula mais perto deste ponto, visto de cima. Null se não há nenhum.</summary>
        public Tube Near(Vector2Int c, Vector3 p)
        {
            if (!(All(c) is List<Tube> all)) return null;
            if (all.Count == 1) return all[0];
            p -= FactoryGrid.World(c);
            Tube best = null;
            float least = float.MaxValue;
            foreach (var t in all)
            {
                float away = RealTube.Apart(Lines(t), new List<RealTube.Leg> { new RealTube.Leg(0, p, p) });
                if (away < least) (least, best) = (away, t);
            }
            return best;
        }

        /// <summary>As linhas por onde este tubo passa, a contar do chão da célula.</summary>
        internal List<RealTube.Leg> Lines(Tube t) => t.legs ??= RealTube.Legs(Shapes(t.cell)[All(t.cell).IndexOf(t)], Foot(t.cell), Inlet(t.cell)?.rot ?? -1, All(t.cell).Count > 1);

        public void Tick(float dt)
        {
            if (seen != grid.Version) Refresh();
            bool any = false;
            foreach (var all in map.Values) foreach (var t in all)
            {
                if (t.wait <= 0 || (t.wait -= dt) > 0) continue;
                t.ink = t.next;
                Dye(t);
                any |= Drop(t.cell) == t;
            }
            if (any) Feed();
        }

        // ---------- Modelos ----------

        /// <summary>A fábrica mudou de forma: o teto pode estar a outra altura.</summary>
        public void Redraw()
        {
            foreach (var t in Every()) t.look = null;
            Refresh();
        }

        void Show(Tube t)
        {
            bool pump = Foot(t.cell);
            var booth = Inlet(t.cell);
            bool slab = FactoryGrid.Inside(FactoryGrid.On(1, t.cell));
            var s = Shapes(t.cell)[All(t.cell).IndexOf(t)];
            bool crowd = All(t.cell).Count > 1;
            string look = $"{(int)t.kind} {t.links} {t.at} {crowd} {s.drop} {s.jog} {(pump ? "bomba" : booth != null ? "cabine " + booth.rot : "")} {slab} {(slab ? 0 : Hangar.Roof)}{Way(s)}";
            if (look != t.look)
            {
                (t.look, t.legs) = (look, null);
                t.jog = s.jog;
                if (t.go) Object.Destroy(t.go);
                (t.go, t.paint) = RealTube.Build(t, s, pump, booth?.rot ?? -1, crowd, slab, game.world);
                FactoryGrid.Paint(t.go, FactoryGrid.Level(t.cell));
            }
            Dye(t);
        }

        static void Dye(Tube t)
        {
            foreach (var r in t.paint)
            {
                r.enabled = t.ink >= 0;
                if (t.ink >= 0) r.sharedMaterial = RealInk.Ready(t.ink);
            }
        }

        // ---------- Guardar ----------

        public List<FactoryData.TubeData> Save()
        {
            var all = new List<FactoryData.TubeData>();
            var cells = new List<Vector2Int>(map.Keys);
            cells.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            foreach (var c in cells) foreach (var t in map[c]) all.Add(new FactoryData.TubeData { cell = c, kind = (int)t.kind, links = t.links, at = t.at });
            return all;
        }

        /// <summary>Devolve quantas células ficaram de fora, por não caberem.</summary>
        public int Load(List<FactoryData.TubeData> saved)
        {
            int lost = 0;
            foreach (var s in saved ?? new List<FactoryData.TubeData>())
            {
                map.TryGetValue(s.cell, out var here);
                // Cada lugar de cada lado só leva um tubo.
                bool same = false;
                for (int d = 0; d < 4 && here != null; d++) foreach (var o in here) same |= (s.links >> d & 1) != 0 && o.Has(d) && o.Lane(d) == LaneOf(s.at, d);
                if (same || here?.Count >= PerCell || !System.Enum.IsDefined(typeof(TubeKind), s.kind) || Shut(s.cell) != null) { lost++; continue; }
                if (here == null) map[s.cell] = here = new List<Tube>();
                here.Add(new Tube(s.cell, (TubeKind)s.kind) { links = s.links & 15, at = s.at & 255 });
            }
            // Só ficam as ligações que os dois lados têm.
            foreach (var t in Every())
                for (int d = 0; d < 4; d++)
                    if (t.Has(d) && Next(t, d) == null) t.links &= ~(1 << d);
            Refresh(true);
            return lost;
        }
    }

    /// <summary>
    /// A bomba que empurra uma cor pelo tubo que tem por cima. A tinta está no tambor dela, gasta-se com cada peça pintada
    /// e compra-se outra vez.
    /// </summary>
    public sealed class Pump : Entity
    {
        public readonly Vector2Int cell;
        public readonly int rot;
        readonly int paid;
        readonly MeshRenderer[] paint;
        readonly Transform gauge;
        public int Ink { get; private set; }
        /// <summary>Litros que já faltam no tambor, e os que ainda lá estão.</summary>
        public float Used { get; private set; }
        public float Litres => Balance.DrumLitres - Used;
        /// <summary>Quanto custa acabar de encher o tambor, em euros inteiros.</summary>
        public int FillPrice => Mathf.CeilToInt(Used * Balance.PaintPrice - 0.001f);
        /// <summary>A quantas cabines está a dar tinta.</summary>
        public int Feeds { get; internal set; }
        public int Paid => paid;
        /// <summary>A bomba vem cheia: ao apagá-la, desconta-se a tinta que falta.</summary>
        public override int Refund => Mathf.Max(0, paid - FillPrice);

        public Pump(int ink, Vector2Int cell, int rot, Transform parent, int? cost = null, float used = 0)
        {
            (this.cell, this.rot, paid) = (cell, rot & 3, cost ?? Balance.PumpPrice);
            cells.Add(cell);
            go = new GameObject("Bomba de tinta");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(cell);
            go.transform.localRotation = Dir.Yaw(rot);
            paint = RealTube.Pump(go.transform);
            gauge = go.transform.Find(RealTube.Gauge);
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
            Fill(ink);
            Level(used);
        }

        /// <summary>Quanto falta agora no tambor. O nível desce no visor.</summary>
        void Level(float used)
        {
            Used = Mathf.Clamp(used, 0, Balance.DrumLitres);
            gauge.gameObject.SetActive(Litres > 0);
            gauge.localScale = new Vector3(1, Mathf.Max(0.001f, Litres / Balance.DrumLitres), 1);
        }

        /// <summary>Tira até estes litros. Devolve os que havia.</summary>
        internal float Draw(float litres)
        {
            float had = Mathf.Min(litres, Litres);
            // O que sobrar abaixo de um centilitro já não se aproveita.
            Level(Litres - had < 0.01f ? Balance.DrumLitres : Used + had);
            return had;
        }

        internal void Refill(float litres) => Level(Used - litres);

        internal void Fill(int ink)
        {
            Ink = ink;
            foreach (var r in paint) r.sharedMaterial = RealInk.Ready(ink);
        }

        public override bool CanEnter(Vector2Int c, int dir) => false;
        public override bool IsInput(Vector2Int c, int dir) => false;
        public override void Reserve(PartItem item, Vector2Int c) { }
        public override void Unreserve(PartItem item) { }
        public override void Enter(PartItem item, Vector2Int c, int dir, float overshoot) => item.Destroy();
    }
}
