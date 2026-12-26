using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Até três tubos lado a lado na mesma célula, sem se cruzarem. Cada tubo tem um lugar em cada lado da célula por onde
    /// passa: -1, 0 ou 1. Um tubo novo anda pelos espaços entre os que já lá estão, e é o jogo que lhe escolhe os lugares.
    /// </summary>
    public sealed partial class Tubes
    {
        public const int PerCell = 3;

        const string Crossing = "Os tubos não se cruzam. Cada um só sai para o lado onde está: dá a volta.";
        const string Along = "Este tubo já segue por aí. Puxa o ramal para o lado.";
        const string Full = "Nesta célula já passam três tubos. Não cabe mais nenhum.";
        const string OverPump = "Por cima de uma bomba só passa o tubo dela.";
        const string OverBooth = "Por cima da cabine só passam os tubos que entram nela.";

        /// <summary>Um tubo numa célula, só com o que é preciso para o desenhar.</summary>
        internal struct Shape
        {
            public int links, at;
            /// <summary>Desce para a entrada da cabine que está por baixo.</summary>
            public bool drop;
            /// <summary>Onde troca de lugar, a direito: 0 ao meio, 1 ou -1 junto a um dos lados, quando ao meio tocava noutro.</summary>
            public int jog;
            /// <summary>O caminho até à boca, quando acaba numa misturadora ou num depósito.</summary>
            public Vector3[] way;
        }
        internal static string Way(Shape s) => s.way == null ? "" : " " + string.Join(" ", System.Array.ConvertAll(s.way, p => p.ToString("F2")));

        internal static int LaneOf(int at, int d) => (at >> (d & 3) * 2 & 3) switch { 1 => 1, 2 => -1, _ => 0 };
        internal static int WithLane(int at, int d, int lane) => at & ~(3 << (d & 3) * 2) | (lane == 0 ? 0 : lane > 0 ? 1 : 2) << (d & 3) * 2;

        /// <summary>
        /// Os lados de uma célula vistos à volta, no sentido do relógio: onde sai cada tubo e os espaços entre eles. Dois
        /// espaços estão ligados se nenhum tubo os separa.
        /// </summary>
        sealed class Ring
        {
            public readonly List<Tube> tubes = new List<Tube>();
            /// <summary>Os tubos de cada lado, do lugar -1 para o 1.</summary>
            public readonly List<Tube>[] side = { new List<Tube>(), new List<Tube>(), new List<Tube>(), new List<Tube>() };
            readonly List<Tube> ends = new List<Tube>();
            readonly int[] start = new int[4];
            readonly int corner;

            /// <param name="booth">Direção da cabine que tem aqui uma entrada, ou -1. A entrada fica junto ao canto da frente à esquerda.</param>
            public Ring(List<Tube> here, ICollection<Tube> moving, int booth, Tube drop)
            {
                if (here != null) foreach (var t in here) if (moving == null || !moving.Contains(t)) tubes.Add(t);
                for (int d = 0; d < 4; d++)
                {
                    foreach (var t in tubes) if (t.Has(d)) side[d].Add(t);
                    int s = d;
                    side[d].Sort((a, b) => a.Lane(s).CompareTo(b.Lane(s)));
                    if (d == booth) { corner = ends.Count; if (drop != null && tubes.Contains(drop)) ends.Add(drop); }
                    start[d] = ends.Count;
                    if (d == 0 || d == 3) ends.AddRange(side[d]); else for (int i = side[d].Count; i-- > 0;) ends.Add(side[d][i]);
                }
            }

            int Place(int d, int gap) => start[d] + (d == 0 || d == 3 ? gap : side[d].Count - gap);

            /// <summary>De que lado deste tubo fica o sítio p da volta.</summary>
            int Arc(Tube t, int p)
            {
                int n = 0, all = 0;
                for (int i = 0; i < ends.Count; i++) if (ends[i] == t) { all++; if (i < p) n++; }
                return all < 2 ? 0 : n % all;
            }

            bool Open(int p, int q, Tube but = null)
            {
                foreach (var t in tubes) if (t != but && Arc(t, p) != Arc(t, q)) return false;
                return true;
            }

            public bool Joined(int d, int gap, int to, int gap2) => Open(Place(d, gap), Place(to, gap2));
            public bool Reaches(int d, int gap, Tube t) { int at = ends.IndexOf(t); return at < 0 || Open(Place(d, gap), at, t); }
            public bool ReachesInlet(int d, int gap) => Open(Place(d, gap), corner);
        }

        Ring RingAt(Vector2Int c, ICollection<Tube> moving) => new Ring(All(c), moving, Inlet(c)?.rot ?? -1, Drop(c));

        /// <summary>Se um caminho pode começar ou acabar nesta célula por este espaço. Com tube, a juntar-se a ele.</summary>
        bool Ends(Ring r, Vector2Int c, int d, int gap, Tube tube) => tube != null ? !tube.Has(d) && r.Reaches(d, gap, tube) : Inlet(c) == null || r.ReachesInlet(d, gap);

        static bool Any(bool[] a) { foreach (bool b in a) if (b) return true; return false; }

        /// <summary>Os espaços por onde o caminho pode passar em cada fronteira, só a contar com o que vem de trás.</summary>
        List<bool[]> Gaps(IReadOnlyList<Vector2Int> path, List<Ring> rings, Tube from)
        {
            var all = new List<bool[]>();
            for (int i = 0; i + 1 < path.Count; i++)
            {
                int d = Dir.From(path[i + 1] - path[i]);
                var can = new bool[rings[i].side[d].Count + 1];
                for (int g = 0; g < can.Length; g++)
                {
                    if (i == 0) { can[g] = Ends(rings[0], path[0], d, g, from); continue; }
                    int back = Dir.From(path[i - 1] - path[i]);
                    for (int b = 0; b < all[i - 1].Length && !can[g]; b++) can[g] = all[i - 1][b] && rings[i].Joined(back, b, d, g);
                }
                all.Add(can);
            }
            return all;
        }

        /// <summary>Os tubos desta célula a que se pode juntar uma ponta. Numa entrada de cabine, nenhum.</summary>
        List<Tube> Hosts(Vector2Int c, ICollection<Tube> moving, Tube first)
        {
            var all = new List<Tube>();
            if (Inlet(c) != null || EndsAt(c) != null || !(All(c) is List<Tube> here)) return all;
            if (first != null && here.Contains(first) && (moving == null || !moving.Contains(first))) all.Add(first);
            foreach (var t in here) if (!all.Contains(t) && (moving == null || !moving.Contains(t))) all.Add(t);
            return all;
        }

        int Count(Vector2Int c, ICollection<Tube> moving)
        {
            int n = 0;
            if (All(c) is List<Tube> here) foreach (var t in here) if (moving == null || !moving.Contains(t)) n++;
            return n;
        }

        /// <summary>Se um tubo pode seguir por cima desta célula, ou só acabar nela.</summary>
        public bool Passes(Vector2Int c, ICollection<Tube> moving = null) => Count(c, moving) is int n && n < PerCell && EndsAt(c) == null && !(n > 0 && Foot(c));

        sealed class Plan
        {
            public string no;
            /// <summary>Porque é que a ponta fica ao lado do tubo que lá está, em vez de se juntar a ele.</summary>
            public string beside;
            public Tube from, to;
            public List<Ring> rings;
        }

        /// <summary>Vê se o caminho dá, e a que tubos se juntam as pontas dele.</summary>
        Plan Solve(IReadOnlyList<Vector2Int> path, TubeKind kind, ICollection<Tube> moving, Tube from, Tube to)
        {
            Plan No(string why) => new Plan { no = why };
            int last = path.Count - 1;
            Machine first = Inlet(path[0]), final = Inlet(path[last]);
            for (int i = 0; i <= last; i++)
            {
                var c = path[i];
                if ((Shut(c) ?? Tall(c)) is string shut) return No(shut);
                bool end = i == 0 || i == last;
                int here = Count(c, moving);
                if (Inlet(c) is Machine m)
                {
                    if (end && Drop(c) is Tube t && (moving == null || !moving.Contains(t))) return No("Esta entrada já tem um tubo.");
                    // Do princípio até aqui, ou daqui até ao fim, tudo por cima da mesma cabine.
                    bool ok = end;
                    if (m == final) { ok = true; for (int k = i; k <= last; k++) ok &= Inlet(path[k]) == m; }
                    if (!ok && m == first) { ok = true; for (int k = 0; k <= i; k++) ok &= Inlet(path[k]) == m; }
                    if (!ok) return No(OverBooth);
                    if (here >= PerCell) return No(Full);
                }
                else if (EndsAt(c) is Vat v)
                {
                    if (!end) return No($"Por cima {(v.Mixes ? "da entrada da misturadora" : "do depósito")} só ficam os tubos que acabam lá.");
                    if (here >= v.Holds) return No(v.Mixes ? "A misturadora já tem três tubos." : "O depósito já tem dois tubos: um para entrar e outro para sair.");
                }
                else if (!end && here > 0 && Foot(c)) return No(OverPump);
                else if (!end && here >= PerCell) return No(Full);
            }
            if (path.Count < 2) return new Plan();
            bool Drinks(Vector2Int c) => Inlet(c) != null || EndsAt(c) is Vat { Mixes: true };
            if (Drinks(path[0]) && Drinks(path[last])) return No("Este tubo não traz tinta. Liga-o a uma bomba, a um depósito ou à saída de uma misturadora.");

            var plan = new Plan { rings = new List<Ring>() };
            foreach (var c in path) plan.rings.Add(RingAt(c, moving));
            var starts = Hosts(path[0], moving, from);
            if (from != null && starts.Contains(from)) starts = new List<Tube> { from };
            var ends = Hosts(path[last], moving, to);
            if (starts.Count == 0) starts.Add(null);
            // Uma ponta que não se pode juntar ao tubo que lá está fica ao lado dele, se couber.
            bool beside = ends.Count > 0 && ends.Count < PerCell && !Foot(path[last]);
            if (ends.Count == 0 || beside) ends.Add(null);
            string why = null;
            int into = Dir.From(path[last - 1] - path[last]);
            foreach (var a in starts)
            {
                var gaps = Gaps(path, plan.rings, a);
                foreach (var b in ends)
                {
                    bool fits = false;
                    for (int g = 0; g < gaps[last - 1].Length; g++) fits |= gaps[last - 1][g] && Ends(plan.rings[last], path[last], into, g, b);
                    if (!fits) continue;
                    string no = Wrong(path, kind, moving, a, b);
                    if (no == null) { (plan.from, plan.to, plan.beside) = (a, b, b == null && beside ? why : null); return plan; }
                    why ??= no;
                }
            }
            int away = Dir.From(path[1] - path[0]);
            plan.no = why ?? (starts.TrueForAll(s => s != null && s.Has(away)) ? Along : Crossing);
            return plan;
        }

        /// <summary>A rede como vai ficar: não pode juntar cores, nem ir mais longe do que a força da bomba.</summary>
        string Wrong(IReadOnlyList<Vector2Int> path, TubeKind kind, ICollection<Tube> moving, Tube from, Tube to)
        {
            var net = new Graph();
            var no = new Dictionary<Tube, int>();
            foreach (var end in new[] { from, to })
            {
                if (end == null || no.ContainsKey(end)) continue;
                var open = new List<Tube> { end };
                no[end] = net.Add(end.kind);
                for (int i = 0; i < open.Count; i++)
                    for (int d = 0; d < 4; d++)
                    {
                        if (!(Next(open[i], d) is Tube n) || moving != null && moving.Contains(n)) continue;
                        if (!no.ContainsKey(n)) { no[n] = net.Add(n.kind); open.Add(n); }
                        net.Link(no[open[i]], no[n]);
                    }
            }
            List<int> pumps = new List<int>(), tanks = new List<int>();
            int ink = -1, mixers = 0;
            bool two = false;
            void See(Vector2Int c, int at)
            {
                if (EndsAt(c) is Vat { Mixes: false }) tanks.Add(at);
                if (grid[c] is Vat { Mixes: true } mix && mix.Out == c) { pumps.Add(at); mixers++; }
                if (!(grid[c] is Pump p)) return;
                pumps.Add(at);
                two |= ink >= 0 && ink != p.Ink;
                ink = p.Ink;
            }
            foreach (var t in no) See(t.Key.cell, t.Value);
            for (int i = 0, before = -1; i < path.Count; i++)
            {
                var host = i == 0 ? from : i == path.Count - 1 ? to : null;
                int at = host != null ? no[host] : net.Add(kind);
                if (host == null) See(path[i], at);
                if (before >= 0) net.Link(before, at);
                before = at;
            }
            if (two || mixers > 0 && ink >= 0) return TwoColours;
            if (mixers > 1) return "Este tubo já traz a cor de outra misturadora.";
            // Sem mais nada a empurrar, quem empurra é o depósito.
            if (pumps.Count == 0) pumps = tanks;
            // Sem bomba ainda não se sabe de onde vem a força, mas um tubo maior do que isto nunca servia.
            return path.Count > Balance.TubeReach[(int)kind] || net.Strain(pumps) > 1.0001f ? TooFar(kind) : null;
        }

        /// <summary>
        /// O caminho mais curto daqui até lá, pelos espaços onde ainda cabe um tubo e sem se cruzar com nenhum. Continua o que
        /// já está desenhado, e devolve só as células novas. Null se não há por onde.
        /// </summary>
        public List<Vector2Int> Route(IReadOnlyList<Vector2Int> path, Vector2Int to, ICollection<Tube> moving = null, Tube from = null)
        {
            var tail = path[path.Count - 1];
            if (FactoryGrid.Level(tail) != FactoryGrid.Level(to) || Shut(to) != null) return null;
            var taken = new HashSet<Vector2Int>(path);
            if (taken.Contains(to) || path.Count > 1 && !Passes(tail, moving)) return null;
            var known = new Dictionary<Vector2Int, Ring>();
            Ring At(Vector2Int c) => known.TryGetValue(c, out var r) ? r : known[c] = RingAt(c, moving);
            Machine goal = Inlet(to), begin = Inlet(path[0]);
            if (goal != null && Drop(to) is Tube full && (moving == null || !moving.Contains(full))) return null;

            // De onde pode sair o que já está desenhado.
            var starts = Hosts(path[0], moving, from);
            if (from != null && starts.Contains(from)) starts = new List<Tube> { from };
            if (starts.Count == 0) starts.Add(null);
            var rings = new List<Ring>();
            foreach (var c in path) rings.Add(At(c));
            var enter = new List<bool[]>();
            if (path.Count > 1) foreach (var s in starts) enter.Add(Gaps(path, rings, s)[path.Count - 2]);
            int back = path.Count > 1 ? Dir.From(path[path.Count - 2] - tail) : -1;
            bool Leaves(int d, int gap)
            {
                if (path.Count < 2) return starts.Exists(s => Ends(rings[0], tail, d, gap, s));
                foreach (var can in enter) for (int g = 0; g < can.Length; g++) if (can[g] && At(tail).Joined(back, g, d, gap)) return true;
                return false;
            }

            // Cada passo é uma célula, o lado por onde se entrou e o espaço entre os tubos desse lado.
            var steps = new List<(Vector2Int cell, int side, int gap, int from)> { (tail, back, -1, -1) };
            var done = new HashSet<(Vector2Int, int, int)>();
            int end = -1;
            for (int i = 0; i < steps.Count && end < 0; i++)
            {
                var (c, side, gap, _) = steps[i];
                // Primeiro a direito, para o lado em que falta mais.
                var left = to - c;
                int first = Mathf.Abs(left.x) >= Mathf.Abs(left.y) ? left.x > 0 ? 1 : 3 : left.y > 0 ? 0 : 2;
                var over = Inlet(c);
                for (int k = 0; k < 4 && end < 0; k++)
                {
                    int d = first + k & 3;
                    var n = c + Dir.Cell(d);
                    if (d == side || taken.Contains(n) || Shut(n) != null || Tall(n) != null || n != to && EndsAt(n) != null) continue;
                    var under = Inlet(n);
                    // Para dentro da cabine só se vai se o tubo acabar nela, e já não se sai. Quem começa nela, sai e não volta.
                    if (over != null && over == goal && under != over || under != null && under != goal && !(under == begin && over == begin)) continue;
                    int here = Count(n, moving);
                    if (n != to && (here >= PerCell || here > 0 && Foot(n)) || under != null && here >= PerCell) continue;
                    bool own = false;
                    for (int s = i; s >= 0 && !own; s = steps[s].from) own = steps[s].cell == n;
                    if (own) continue;
                    var r = At(c);
                    for (int g = 0; g <= r.side[d].Count; g++)
                    {
                        if (!(i == 0 ? Leaves(d, g) : r.Joined(side, gap, d, g)) || !done.Add((n, d, g))) continue;
                        if (n == to && !(under != null ? At(n).ReachesInlet(d + 2 & 3, g) : here < PerCell && !(Foot(n) && here > 0) && !(EndsAt(n) is Vat full2 && here >= full2.Holds) || Hosts(n, moving, null).Exists(t => !t.Has(d + 2) && At(n).Reaches(d + 2 & 3, g, t)))) continue;
                        steps.Add((n, d + 2 & 3, g, i));
                        if (n == to) { end = steps.Count - 1; break; }
                    }
                }
            }
            if (end < 0) return null;
            var way = new List<Vector2Int>();
            for (int i = end; i > 0; i = steps[i].from) way.Add(steps[i].cell);
            way.Reverse();
            return way;
        }

        // ---------- Lugares ----------

        /// <summary>Os lugares que um certo número de tubos pode ter num lado, por ordem.</summary>
        static readonly int[][][] Spots =
        {
            new[] { new int[0] },
            new[] { new[] { 0 }, new[] { 1 }, new[] { -1 } },
            new[] { new[] { 0, 1 }, new[] { -1, 0 }, new[] { -1, 1 } },
            new[] { new[] { -1, 0, 1 } }
        };

        /// <summary>O que custa à vista ter estes tubos assim numa célula: desvios, e muito mais se se tocam.</summary>
        float Look(Vector2Int c, List<Shape> all) => Fit(c, all);

        /// <summary>Os tubos desta célula, com o sítio onde cada um troca de lugar. Pela ordem em que lá estão.</summary>
        List<Shape> Shapes(Vector2Int c)
        {
            var all = All(c).ConvertAll(t => new Shape { links = t.links, at = t.at, drop = Drop(c) == t });
            Fit(c, all);
            return all;
        }

        float Fit(Vector2Int c, List<Shape> all)
        {
            if (EndsAt(c) is Vat vat) vat.Ports(all);
            float sum = 0;
            bool bent = false;
            foreach (var s in all)
            {
                for (int d = 0; d < 2; d++) if ((s.links >> d & 1) != 0 && (s.links >> d + 2 & 1) != 0) sum += Mathf.Abs(LaneOf(s.at, d) - LaneOf(s.at, d + 2));
                bent |= s.links != 5 && s.links != 10;
            }
            if (!bent || all.Count < 2) return sum;
            bool pump = Foot(c);
            int booth = Inlet(c)?.rot ?? -1;
            var lines = all.ConvertAll(s => RealTube.Legs(s, pump, booth, true));
            int Hits(int i, List<RealTube.Leg> mine)
            {
                int n = 0;
                for (int k = 0; k < all.Count; k++) if (k != i && RealTube.Apart(mine, lines[k]) < RealTube.Least) n++;
                return n;
            }
            // Quem vai a direito e troca de lugar pode fazê-lo mais cedo ou mais tarde, para passar ao lado de uma curva.
            for (int i = 0; i < all.Count; i++)
            {
                var s = all[i];
                int one = s.links == 5 ? 0 : 1, hits;
                if (s.links != 5 && s.links != 10 || pump || LaneOf(s.at, one) == LaneOf(s.at, one + 2) || (hits = Hits(i, lines[i])) == 0) continue;
                foreach (int jog in new[] { 1, -1 })
                {
                    s.jog = jog;
                    var other = RealTube.Legs(s, false, booth, true);
                    int now = Hits(i, other);
                    if (now >= hits) continue;
                    (hits, all[i], lines[i]) = (now, s, other);
                }
            }
            for (int i = 0; i < all.Count; i++) sum += 20 * Hits(i, lines[i]);
            return sum;
        }

        sealed class Lanes
        {
            /// <summary>O lugar do tubo novo em cada fronteira do caminho.</summary>
            public int[] mine;
            /// <summary>Os que já lá estavam e têm de se chegar para o lado.</summary>
            public readonly List<(Tube tube, int side, int lane)> moved = new List<(Tube, int, int)>();
        }

        /// <summary>Escolhe os lugares do tubo novo ao longo do caminho todo, com o mínimo de desvios.</summary>
        Lanes Arrange(IReadOnlyList<Vector2Int> path, Plan plan)
        {
            int last = path.Count - 1;
            var can = Gaps(path, plan.rings, plan.from);
            var options = new List<List<(int gap, int[] spots, float cost, int from)>>();
            Shape Of(Tube t) => new Shape { links = t.links, at = t.at, drop = Drop(t.cell) == t };

            // A célula i com esta escolha à entrada e esta à saída.
            float Cell(int i, (int gap, int[] spots)? into, (int gap, int[] spots)? outof)
            {
                var r = plan.rings[i];
                var host = i == 0 ? plan.from : i == last ? plan.to : null;
                var all = new List<Shape>();
                var mine = new Shape { drop = (i == 0 || i == last) && Inlet(path[i]) != null };
                foreach (var t in r.tubes)
                {
                    var s = Of(t);
                    void Put((int gap, int[] spots)? o, int d)
                    {
                        if (o == null) return;
                        int k = r.side[d].IndexOf(t);
                        if (k >= 0) s.at = WithLane(s.at, d, o.Value.spots[k < o.Value.gap ? k : k + 1]);
                    }
                    if (into != null) Put(into, Dir.From(path[i - 1] - path[i]));
                    if (outof != null) Put(outof, Dir.From(path[i + 1] - path[i]));
                    if (t == host) mine = s; else all.Add(s);
                }
                void Own((int gap, int[] spots)? o, int d) { if (o != null) (mine.links, mine.at) = (mine.links | 1 << d, WithLane(mine.at, d, o.Value.spots[o.Value.gap])); }
                if (into != null) Own(into, Dir.From(path[i - 1] - path[i]));
                if (outof != null) Own(outof, Dir.From(path[i + 1] - path[i]));
                all.Add(mine);
                return Look(path[i], all);
            }

            for (int i = 0; i < last; i++)
            {
                int d = Dir.From(path[i + 1] - path[i]);
                var r = plan.rings[i];
                var now = new List<(int, int[], float, int)>();
                for (int g = 0; g < can[i].Length; g++)
                {
                    if (!can[i][g] || i == last - 1 && !Ends(plan.rings[last], path[last], d + 2 & 3, g, plan.to)) continue;
                    foreach (var spots in Spots[can[i].Length])
                    {
                        float own = 0;
                        for (int k = 0; k < spots.Length; k++) own += 0.05f * Mathf.Abs(spots[k]) + (k == g ? 0 : 0.3f * Mathf.Abs(spots[k] - r.side[d][k < g ? k : k - 1].Lane(d)));
                        float best = float.MaxValue;
                        int from = -1;
                        if (i == 0) best = Cell(0, null, (g, spots));
                        else
                            for (int o = 0; o < options[i - 1].Count; o++)
                            {
                                var was = options[i - 1][o];
                                if (was.cost >= best || !r.Joined(Dir.From(path[i - 1] - path[i]), was.gap, d, g)) continue;
                                float sum = was.cost + Cell(i, (was.gap, was.spots), (g, spots));
                                if (sum < best) (best, from) = (sum, o);
                            }
                        if (best == float.MaxValue) continue;
                        if (i == last - 1) best += Cell(last, (g, spots), null);
                        now.Add((g, spots, best + own, from));
                    }
                }
                options.Add(now);
            }
            var lanes = new Lanes { mine = new int[last] };
            int at = 0;
            for (int o = 1; o < options[last - 1].Count; o++) if (options[last - 1][o].cost < options[last - 1][at].cost) at = o;
            for (int i = last - 1; i >= 0; i--)
            {
                var (gap, spots, _, from) = options[i][at];
                int d = Dir.From(path[i + 1] - path[i]);
                lanes.mine[i] = spots[gap];
                var side = plan.rings[i].side[d];
                for (int k = 0; k < side.Count; k++)
                {
                    int lane = spots[k < gap ? k : k + 1];
                    if (lane == side[k].Lane(d)) continue;
                    lanes.moved.Add((side[k], d, lane));
                    lanes.moved.Add((Next(side[k], d), d + 2 & 3, lane));
                }
                at = from;
            }
            return lanes;
        }

        /// <summary>Se ainda ficou algum tubo encostado a outro, chega para o lado os que estão à volta.</summary>
        void Settle(IReadOnlyList<Vector2Int> cells)
        {
            float Now(Vector2Int c) => All(c) is List<Tube> all ? Look(c, Shapes(c)) : 0;
            for (int round = 0; round < 4; round++)
            {
                bool better = false;
                foreach (var c in cells)
                {
                    if (Now(c) < 40) continue;
                    for (int d = 0; d < 4; d++)
                    {
                        var side = RingAt(c, null).side[d];
                        if (side.Count == 0) continue;
                        var far = side.ConvertAll(t => Next(t, d));
                        void Put(int[] spots) { for (int k = 0; k < side.Count; k++) { side[k].Move(d, spots[k]); far[k].Move(d + 2, spots[k]); } }
                        float Cost() { float sum = Now(c) + Now(c + Dir.Cell(d)); foreach (var t in side) sum += 0.05f * Mathf.Abs(t.Lane(d)); return sum; }
                        int[] best = side.ConvertAll(t => t.Lane(d)).ToArray();
                        float least = Cost();
                        foreach (var spots in Spots[side.Count])
                        {
                            Put(spots);
                            float cost = Cost();
                            if (cost < least - 0.001f) (least, best, better) = (cost, spots, true);
                        }
                        Put(best);
                    }
                }
                if (!better) break;
            }
            // Mudar só um lado pode passar o aperto para a célula seguinte: segue-se por aí até haver folga.
            foreach (var c in cells)
            {
                if (Now(c) < 40) continue;
                int tries = 2000;
                for (int depth = 0; depth < 10 && tries > 0; depth++) if (Free(c, -1, depth, ref tries)) break;
            }

            bool Free(Vector2Int c, int fixedSide, int depth, ref int tries)
            {
                float bad = Now(c);
                for (int d = 0; d < 4; d++)
                {
                    if (d == fixedSide) continue;
                    var side = RingAt(c, null).side[d];
                    if (side.Count == 0 || side.Count == PerCell) continue;
                    var far = side.ConvertAll(t => Next(t, d));
                    var was = side.ConvertAll(t => t.Lane(d)).ToArray();
                    void Put(int[] spots) { for (int k = 0; k < side.Count; k++) { side[k].Move(d, spots[k]); far[k].Move(d + 2, spots[k]); } }
                    foreach (var spots in Spots[side.Count])
                    {
                        if (System.Linq.Enumerable.SequenceEqual(spots, was) || tries-- <= 0) continue;
                        Put(spots);
                        float now = Now(c), next = Now(c + Dir.Cell(d));
                        if (now < 40 && (next < 40 || depth > 0 && Free(c + Dir.Cell(d), d + 2 & 3, depth - 1, ref tries))) return true;
                        // Às vezes é preciso chegar dois lados para longe um do outro.
                        if (now >= 40 && now <= bad && next < 40 && depth > 0 && Free(c, d, depth - 1, ref tries)) return true;
                    }
                    Put(was);
                }
                return false;
            }
        }

        /// <summary>Por onde vai passar o tubo que se está a desenhar, para o mostrar antes de o pôr.</summary>
        internal List<Vector3[]> Preview(IReadOnlyList<Vector2Int> path, TubeKind kind, ICollection<Tube> moving, Tube from, Tube to)
        {
            var plan = path.Count > 1 ? Solve(path, kind, moving, from, to) : null;
            var lanes = plan != null && plan.no == null ? Arrange(path, plan).mine : new int[path.Count];
            var all = new List<Vector3[]>();
            for (int i = 0; i < path.Count; i++)
            {
                var s = new Shape();
                if (i > 0) { int d = Dir.From(path[i - 1] - path[i]); s.links |= 1 << d; s.at = WithLane(s.at, d, lanes[i - 1]); }
                if (i + 1 < path.Count) { int d = Dir.From(path[i + 1] - path[i]); s.links |= 1 << d; s.at = WithLane(s.at, d, lanes[i]); }
                foreach (var leg in RealTube.Legs(s, false, -1, false)) all.Add(System.Array.ConvertAll(leg.p, p => p + FactoryGrid.World(path[i])));
            }
            return all;
        }

        /// <summary>Se há tubos a tocar-se, para os ensaios.</summary>
        internal List<Vector2Int> Touching()
        {
            var all = new List<Vector2Int>();
            foreach (var c in map) if (Look(c.Key, Shapes(c.Key)) >= 40) all.Add(c.Key);
            return all;
        }
    }

    /// <summary>Uma rede de tubos só com números: quem está ligado a quem, e quanto gasta cada bocado.</summary>
    sealed class Graph
    {
        readonly List<(TubeKind kind, List<int> next)> all = new List<(TubeKind, List<int>)>();
        public int Add(TubeKind kind) { all.Add((kind, new List<int>())); return all.Count - 1; }
        public void Link(int a, int b) { all[a].next.Add(b); all[b].next.Add(a); }

        /// <summary>
        /// Quanto se gasta da força da bomba até à célula mais longe: 1 é o máximo. Cada célula gasta conforme o tubo dela.
        /// Sem bomba, zero.
        /// </summary>
        public float Strain(List<int> pumps)
        {
            var cost = new float[all.Count];
            for (int i = 0; i < cost.Length; i++) cost[i] = float.MaxValue;
            var open = new List<int>();
            void Reach(int n, float before)
            {
                float now = before + 1f / Balance.TubeReach[(int)all[n].kind];
                if (cost[n] <= now + 1e-6f) return;
                cost[n] = now;
                open.Add(n);
            }
            foreach (int p in pumps) Reach(p, 0);
            for (int i = 0; i < open.Count; i++) foreach (int n in all[open[i]].next) Reach(n, cost[open[i]]);
            float most = 0;
            foreach (float c in cost) if (c < float.MaxValue) most = Mathf.Max(most, c);
            return most;
        }
    }
}
