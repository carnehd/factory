using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Factory
{
    /// <summary>Um tapete inteiro, de uma ponta à outra: a tela é uma só, por isso anda ou para toda.</summary>
    public sealed class BeltLine
    {
        public Belt first;
        public bool halted;
        /// <summary>Rolos e roldanas: cada peça para por si e as de trás avançam até encostar.</summary>
        public bool queue;
    }

    /// <summary>
    /// Os tapetes realistas do jogo. As células seguidas fazem um só tapete, com rolos e chumaceiras nas pontas (RealBelt), e
    /// onde as linhas se dividem ou juntam fica uma mesa de rodas viradoras (RealSwivel). Não mexe nas peças: é só o que se vê.
    /// </summary>
    public sealed class BeltRuns
    {
        sealed class Run
        {
            public RealBelt belt;
            public RealCrossing crossing;
            public bool still, used;
            /// <summary>Quanto a tela anda por cada célula: numa subida o caminho é mais comprido.</summary>
            public float longer = 1;
            /// <summary>As células deste tapete. Andam e gastam-se todas por igual.</summary>
            public List<Belt> cells;
            public void Destroy() { belt?.Destroy(); crossing?.Destroy(); }
        }

        /// <summary>O estado de cada tapete inteiro, pela ordem de Pieces.</summary>
        public readonly List<BeltLine> Lines = new List<BeltLine>();
        readonly FactoryGrid grid;
        readonly Dictionary<string, Run> runs = new Dictionary<string, Run>();
        /// <summary>A fábrica mudou: acerta-se na próxima imagem, uma só vez.</summary>
        public bool Dirty;
        public int Count => runs.Count;
        public int Triangles { get { int n = 0; foreach (var r in runs.Values) n += r.belt?.Triangles ?? r.crossing.Triangles; return n; } }
        /// <summary>Quantos se tiveram de refazer da última vez.</summary>
        public int Remade { get; private set; }

        /// <summary>Todos os tapetes inteiros, cada um com as células dele.</summary>
        public readonly List<List<Belt>> Pieces = new List<List<Belt>>();
        /// <summary>Filas largas que se veem como um só tapete, e as que são de rolos porque uma das faixas divide ou junta.</summary>
        readonly HashSet<BeltLanes.Row> flat = new HashSet<BeltLanes.Row>(), rolled = new HashSet<BeltLanes.Row>();
        bool Joint(Belt b) => b.Crossing || b.row != null && rolled.Contains(b.row);
        bool Narrow(Belt b) => b.InRun && !Joint(b) && (b.row == null || !flat.Contains(b.row));

        public BeltRuns(FactoryGrid g) { grid = g; }

        /// <param name="time">O tempo de jogo que passou.</param>
        public void Show(float time)
        {
            if (Dirty) Fit();
            if (time <= 0) return;
            foreach (var r in runs.Values)
            {
                if (r.still || r.cells[0].held || r.cells[0].Halted) continue;
                float move = r.cells[0].Speed * time * r.longer;
                if (move <= 0) continue;
                if (r.belt != null && r.cells[0].Queues) { if (!r.belt.Wait(ref move)) Turn(r, move); continue; }
                r.belt?.Move(move);
                if (r.crossing != null) Steer(r, move);
            }
        }

        readonly List<RealSwivel.Load> tops = new List<RealSwivel.Load>();
        /// <summary>As rodas de um cruzamento seguem as peças que lá estão e as que ainda lá têm uma ponta. Longe da vista não se mexem.</summary>
        void Steer(Run r, float move)
        {
            var b = r.cells[0];
            var home = r.crossing.t.position;
            if (Crowd.Sight(home + Vector3.up * BeltPath.Top, 0.8f) > 18) return;
            tops.Clear();
            BeltSystem.Loads(b, home, tops, true);
            for (int d = 0; d < 4; d++)
            {
                if (b.HasOut(d) && At(b.Ahead(d)) is Belt n) BeltSystem.Loads(n, home, tops);
                if ((b.Ins & 1 << d) != 0 && b.Feeder(grid, d) is Belt f) BeltSystem.Loads(f, home, tops);
            }
            r.crossing.Move(move, b.Ins, tops);
        }

        readonly List<RealBelt.Load> loads = new List<RealBelt.Load>();
        /// <summary>
        /// Nos rolos com motor só param os que têm uma peça parada em cima. As rodinhas não têm motor: só rodam com uma peça a passar.
        /// </summary>
        void Turn(Run r, float move)
        {
            loads.Clear();
            foreach (var b in r.cells)
                foreach (var o in b.on)
                {
                    o.item.Halves(out float along, out _);
                    loads.Add(new RealBelt.Load { s = b.from + o.t * b.run, half = along * b.run / b.Path, lane = b.Side > 0 ? b.Lane : b.Wide - 1 - b.Lane, still = o.still });
                }
            r.belt.Turn(move, r.cells[0].kind == ConveyorKind.Rolos, loads);
        }

        Belt At(Vector2Int c) => grid[c] as Belt;
        /// <summary>Para os ensaios: a mesa de rodas desta célula, ou null.</summary>
        internal RealSwivel TableAt(Vector2Int c) { foreach (var r in runs.Values) if (r.crossing != null && r.cells[0].cell == c) return r.crossing.table; return null; }

        /// <summary>A célula para onde este tapete continua sem interrupção, ou null.</summary>
        Belt After(Belt b) => b.outs != 0 && At(b.Ahead(b.To)) is Belt n && Narrow(n) && n.From == b.To && n.IsInput(b.Ahead(b.To), b.To) && Same(b, n) && grid.Over(n.cell) == null ? n : null;
        static bool Same(Belt a, Belt b) => a.shut == b.shut && a.gate == b.gate && a.level == b.level && a.kind == b.kind && a.Pace == b.Pace && a.resist == b.resist;
        Belt Before(Belt b) => At(b.Behind(b.From)) is Belt p && Narrow(p) && After(p) == b ? p : null;

        /// <summary>Junta outra vez as células em tapetes. Só refaz os que mudaram.</summary>
        public void Fit()
        {
            Dirty = false;
            BeltSystem.Fits++;
            Remade = 0;
            foreach (var r in runs.Values) r.used = false;
            stood.Clear();
            gated.Clear();
            roads = null;
            Pieces.Clear();
            Rows();
            var seen = new HashSet<Belt>();
            var loops = new List<Belt>();
            foreach (var e in grid.entities)
            {
                if (!(e is Belt b)) continue;
                if (Joint(b)) Cross(b);
                else if (b.row != null && flat.Contains(b.row)) { if (b.row.first == b && Before(b.row) == null) Lay(b.row, seen); }
                else if (!b.InRun) Pieces.Add(new List<Belt> { b });
                else { if (Before(b) == null) Lay(b, seen); else loops.Add(b); }
            }
            // O que sobra anda em roda: começa em qualquer sítio.
            foreach (var b in loops) if (!seen.Contains(b)) Lay(b, seen);
            foreach (var w in flat) if (!seen.Contains(w.first)) Lay(w, seen);
            var gone = new List<string>();
            foreach (var r in runs) if (!r.Value.used) gone.Add(r.Key);
            foreach (var k in gone) { runs[k].Destroy(); runs.Remove(k); }
            gone.Clear();
            foreach (var k in stands.Keys) if (!stood.Contains(k)) gone.Add(k);
            foreach (var k in gone) { stands[k].Destroy(); stands.Remove(k); }
            Lines.Clear();
            foreach (var p in Pieces)
            {
                var line = new BeltLine { first = p[0], halted = p[0].Halted, queue = BeltRules.Queues(p[0].kind) && p[0].InRun && !Joint(p[0]) };
                Lines.Add(line);
                foreach (var b in p) b.line = line;
                foreach (var b in p)
                {
                    int d = b.SingleOut;
                    b.after = line.queue && d >= 0 && At(b.Ahead(d)) is Belt n && n.line == line && n != b && n.IsInput(b.Ahead(d), d) ? n : null;
                    // O lugar de uma célula que passou a juntar peças fica livre para quem chega; na que deixou de as juntar é da que lá espera.
                    if (line.queue) { if (b.occupant != null && b.on.Exists(o => o.item == b.occupant)) b.occupant = null; }
                    else if (b.occupant == null) b.occupant = b.on.Find(o => o.outDir < 0)?.item;
                }
            }
            // Ao juntar tapetes, o desgaste reparte-se.
            foreach (var p in Pieces)
            {
                if (p.TrueForAll(b => b.wear == p[0].wear && b.fault == p[0].fault && b.broken == p[0].broken)) continue;
                float wear = 0, fault = 0, broken = 0;
                foreach (var b in p) (wear, fault, broken) = (wear + b.wear, Mathf.Max(fault, b.fault), Mathf.Max(broken, b.broken));
                foreach (var b in p) (b.wear, b.fault, b.broken) = (wear / p.Count, fault, broken);
            }
        }

        // ---------- Tapetes largos ----------

        void Rows()
        {
            flat.Clear();
            rolled.Clear();
            foreach (var e in grid.entities)
            {
                if (!(e is Belt b) || b.row == null || b.row.first != b) continue;
                var r = b.row;
                if (r.cells.Exists(c => c.Crossing)) rolled.Add(r);
                else if (r.cells.TrueForAll(c => c.InRun && c.From == c.A && c.To == c.B && Same(c, b))) flat.Add(r);
            }
        }

        BeltLanes.Row After(BeltLanes.Row r) => r.next != null && flat.Contains(r.next) && Same(r.first, r.next.first) ? r.next : null;
        BeltLanes.Row Before(BeltLanes.Row r) => r.prev != null && flat.Contains(r.prev) && After(r.prev) == r ? r.prev : null;

        void Lay(BeltLanes.Row first, HashSet<Belt> seen)
        {
            var rows = new List<BeltLanes.Row>();
            var cells = new List<Belt>();
            for (var r = first; r != null && seen.Add(r.first); r = After(r)) { rows.Add(r); cells.AddRange(r.cells); }
            var last = rows[rows.Count - 1];
            bool start = first.prev != null && rolled.Contains(first.prev), end = last.next != null && rolled.Contains(last.next);
            bool stop = last.next == null && last.cells.TrueForAll(b => b.outs == 0) && last.first.Ins != 0;
            Finish("l" + first.wide, cells, rows.ConvertAll(r => new Step { at = r.mid, a = r.a, b = r.b, cells = r.cells }), start, end, stop, first.wide);
        }

        void Lay(Belt first, HashSet<Belt> seen)
        {
            var cells = new List<Belt>();
            for (var b = first; b != null && seen.Add(b); b = After(b)) cells.Add(b);
            var last = cells[cells.Count - 1];
            bool start = At(first.Behind(first.From)) is Belt p && Joint(p) && p.HasOut(first.From);
            bool end = last.outs != 0 && At(last.Ahead(last.To)) is Belt n && Joint(n);
            bool stop = last.outs == 0 && last.Ins != 0;
            Finish("t", cells, cells.ConvertAll(b => new Step { at = FactoryGrid.World(b.cell), a = b.From, b = b.To, cells = new List<Belt> { b } }), start, end, stop, 1);
        }

        /// <summary>Uma célula do tapete, ou uma fila ou um canto inteiro de um largo.</summary>
        struct Step { public Vector3 at; public int a, b; public List<Belt> cells; }

        /// <summary>
        /// Um tapete inteiro anda e para de uma vez, mas é feito às partes onde sobe ou desce: cada subida é uma estrutura direita,
        /// inclinada, que encosta às partes planas com um rolo fino de cada lado da dobra.
        /// </summary>
        void Finish(string head, List<Belt> cells, List<Step> steps, bool start, bool end, bool stop, int wide)
        {
            Pieces.Add(cells);
            for (int i = 0; i < steps.Count;)
            {
                int from = i, climb = steps[i].cells[0].climb;
                for (i++; i < steps.Count && steps[i].cells[0].climb is int c && (c == 0 ? climb == 0 : climb != 0 && !new Climb(c).First); i++) { }
                Part(head, steps.GetRange(from, i - from), from == 0 && start, i == steps.Count && end, i == steps.Count && stop, from > 0, i < steps.Count, wide);
            }
        }

        void Part(string head, List<Step> steps, bool start, bool end, bool stop, bool foldStart, bool foldEnd, int wide)
        {
            var first = steps[0].cells[0];
            bool climbs = first.climb != 0, high = climbs || FactoryGrid.Deck(first.cell) > 0;
            float longer = climbs ? Climb.Stretch : 1, at = start ? RealBelt.Reach : 0;
            var cells = new List<Belt>();
            int busy = 0;
            for (int i = 0; i < steps.Count; i++)
            {
                var s = steps[i];
                float length = s.a != s.b ? Mathf.PI / 4 * wide : longer;
                foreach (var b in s.cells)
                {
                    (b.from, b.run) = b.bend == null ? (at, length) : (at + length * b.bend.index / b.bend.count, length / b.bend.count);
                    if (high && FactoryGrid.Deck(b.cell) > 0 && grid[FactoryGrid.Up(b.cell, -1)] != null && i < 31) busy |= 1 << i;
                }
                cells.AddRange(s.cells);
                at += length;
            }
            var key = new StringBuilder(head).Append(start ? 1 : 0).Append(end ? 1 : 0).Append(stop ? 1 : 0).Append(first.shut ? 1 : 0).Append(first.level).Append((int)first.kind);
            if (foldStart || foldEnd || high) key.Append('h').Append(foldStart ? 1 : 0).Append(foldEnd ? 1 : 0).Append(climbs ? first.climb : 0).Append('.').Append(busy);
            foreach (var b in cells) key.Append(' ').Append(b.cell.x).Append(',').Append(b.cell.y).Append(',').Append(wide > 1 ? b.lanes : b.From * 4 + b.To);
            var r = Keep(key.ToString(), out bool made);
            r.cells = cells;
            r.longer = longer;
            if (high) Hold(steps, first, climbs, foldStart, foldEnd, wide);
            if (!made) return;
            r.still = first.shut;
            var parent = first.go.transform.parent;
            var held = new RealBelt.Held { foldStart = foldStart, foldEnd = foldEnd, high = high, busy = busy, longer = longer };
            var way = steps.ConvertAll(s => (s.at, s.a, s.b));
            if (climbs)
            {
                held.lie = new Pose(Edge(steps, 0, wide) + Vector3.up * BeltPath.Top, Dir.Yaw(first.ramp.dir) * Quaternion.Euler(first.ramp.down ? Climb.Angle : -Climb.Angle, 0, 0));
                for (int i = 0; i < way.Count; i++) way[i] = (Vector3.forward * i, 0, 0);
            }
            r.belt = new RealBelt(way, parent, start, end, stop, first.kind, wide, held);
            FactoryGrid.Paint(r.belt.t.gameObject, FactoryGrid.Level(first.cell));
        }

        /// <summary>O meio da linha entre a célula i e a anterior, à altura do chão do tapete.</summary>
        static Vector3 Edge(List<Step> steps, int i, int wide)
        {
            var s = steps[Mathf.Min(i, steps.Count - 1)];
            bool end = i == steps.Count;
            var ramp = s.cells[0].climb != 0 ? s.cells[0].ramp.At(end ? 1 : 0) : 0;
            return s.at + Dir.World(end ? s.b : s.a) * ((s.a != s.b ? wide / 2f : 0.5f) * (end ? 1 : -1)) + Vector3.up * ramp;
        }

        // ---------- Pernas dos tapetes altos ----------

        readonly Dictionary<string, RealStand> stands = new Dictionary<string, RealStand>();
        readonly HashSet<string> stood = new HashSet<string>();
        /// <summary>Onde já há um pórtico: duas partes que se encostam partilham o mesmo.</summary>
        readonly HashSet<Vector3Int> gated = new HashSet<Vector3Int>();
        /// <summary>Por onde andam as empilhadoras: aí não se põem escoras.</summary>
        HashSet<Vector2Int> roads;

        /// <summary>
        /// Os pórticos desta parte: um em cada ponta e, pelo meio, de duas em duas células no máximo. Vê o que há por baixo e ao lado, para
        /// saber que reforços cabem. São à parte do tapete, para que pôr uma máquina ao lado só mude as pernas.
        /// </summary>
        void Hold(List<Step> steps, Belt first, bool climbs, bool foldStart, bool foldEnd, int wide)
        {
            float slope = climbs ? first.ramp.Slope : 0;
            int n = steps.Count, spans = Mathf.CeilToInt(n / 2f), level = FactoryGrid.Level(first.cell);
            int At(int i) => Mathf.RoundToInt(i * n / (float)spans);
            // Os andares sem nenhum tapete, por baixo destas células.
            int Open(int from, int to)
            {
                int open = 0;
                for (int j = 0; j < FactoryGrid.Decks; j++)
                {
                    bool free = true;
                    for (int i = Mathf.Max(from, 0); i < Mathf.Min(to, n) && free; i++)
                        foreach (var b in steps[i].cells)
                            if (j < FactoryGrid.Deck(b.cell) && grid[FactoryGrid.Up(FactoryGrid.Ground(b.cell), j)] != null) { free = false; break; }
                    if (free) open |= 1 << j;
                }
                return open;
            }
            bool Clear(Vector3 at, int dir, int s)
            {
                foreach (float f in new[] { -0.5f, 0.5f })
                {
                    var p = at + Dir.World(dir + 1) * (s * (wide / 2f + 0.5f)) + Dir.World(dir) * f;
                    var c = FactoryGrid.On(level, new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z)));
                    if (!FactoryGrid.Inside(c) || grid[c] != null || grid.Over(c) != null || grid.Covered(c)) return false;
                    roads ??= Game.I != null && Game.I.warehouse != null ? Game.I.warehouse.Roads() : new HashSet<Vector2Int>();
                    if (roads.Contains(c)) return false;
                }
                return true;
            }
            var gates = new List<RealStand.Gate>();
            var folds = new List<RealStand.Fold>();
            var key = new StringBuilder("p").Append((int)first.kind).Append(',').Append(wide);
            for (int i = 0; i <= spans; i++)
            {
                int k = At(i);
                var g = new RealStand.Gate { at = Edge(steps, k, wide), dir = k < n ? steps[k].a : steps[n - 1].b, slope = slope };
                bool shared = !gated.Add(Vector3Int.RoundToInt(g.at * 20));
                if (RealStand.Spread(g.at.y - level * Lift.LevelHeight) > 0) (g.left, g.right) = (Clear(g.at, g.dir, -1), Clear(g.at, g.dir, 1));
                g.across = Open(k - 1, k + 1);
                if (i < spans)
                {
                    bool straight = true;
                    for (int j = k; j < At(i + 1); j++) straight &= steps[j].a == steps[j].b;
                    if (straight) g.along = Open(k, At(i + 1));
                }
                g.shared = shared;
                gates.Add(g);
                key.Append(' ').Append(g.at.x).Append(',').Append(g.at.y).Append(',').Append(g.at.z).Append(',').Append(g.dir).Append(g.left ? 'e' : '-').Append(g.right ? 'd' : '-').Append(shared ? 's' : '-').Append(g.across).Append('.').Append(g.along);
            }
            if (climbs && foldStart) folds.Add(new RealStand.Fold { at = Edge(steps, 0, wide), dir = first.ramp.dir, before = 0, after = slope });
            if (climbs && foldEnd) folds.Add(new RealStand.Fold { at = Edge(steps, n, wide), dir = first.ramp.dir, before = slope, after = 0 });
            key.Append(foldStart ? 1 : 0).Append(foldEnd ? 1 : 0).Append(slope);
            string name = key.ToString();
            stood.Add(name);
            if (stands.ContainsKey(name)) return;
            var stand = stands[name] = new RealStand(first.go.transform.parent, gates, folds, first.kind, wide, level * Lift.LevelHeight);
            FactoryGrid.Paint(stand.t.gameObject, level);
        }

        void Cross(Belt b)
        {
            // A mesa fica virada para a primeira entrada.
            int way = 0;
            while (way < 3 && (b.Ins & 1 << way) == 0) way++;
            if (b.Ins == 0) for (way = 0; way < 3 && !b.HasOut(way);) way++;
            int guards = 0, plates = 0, exits = 0;
            for (int d = 0; d < 4; d++)
            {
                // Entre as faixas de uma fila larga não há guardas nem setas.
                if (b.row != null && At(b.cell + Dir.Cell(d))?.row == b.row) { plates |= 1 << ((d - way) & 3); continue; }
                if (b.HasOut(d) && At(b.cell + Dir.Cell(d)) is Belt next && next.InRun && !Joint(next) && next.IsInput(next.cell, d)) exits |= 1 << ((d - way) & 3);
                bool used = b.HasOut(d) || (b.Ins & 1 << Dir.Opposite(d)) != 0;
                if (!used) guards |= 1 << ((d - way) & 3);
                else if (!(At(b.cell + Dir.Cell(d)) is Belt n && (Joint(n) || n.InRun)) || ((Belt)grid[b.cell + Dir.Cell(d)]).climb != 0) plates |= 1 << ((d - way) & 3);
                else if (Joint((Belt)grid[b.cell + Dir.Cell(d)])) plates |= 1 << ((d - way) & 3);
            }
            var r = Keep($"x{b.cell.x},{b.cell.y},{way},{guards},{plates},{exits},{(b.shut ? 1 : 0)},{b.level},{(int)b.kind}", out bool made);
            r.cells = new List<Belt> { b };
            Pieces.Add(r.cells);
            bool high = FactoryGrid.Deck(b.cell) > 0;
            if (high) Hold(new List<Step> { new Step { at = FactoryGrid.World(b.cell), a = way, b = way, cells = r.cells } }, b, false, false, false, 1);
            if (!made) return;
            r.still = b.shut;
            r.crossing = new RealCrossing(b.go.transform.parent, guards, plates, exits, b.kind, high);
            r.crossing.t.localPosition = FactoryGrid.World(b.cell);
            r.crossing.t.localRotation = Dir.Yaw(way);
            FactoryGrid.Paint(r.crossing.t.gameObject, FactoryGrid.Level(b.cell));
        }

        Run Keep(string key, out bool made)
        {
            made = !runs.TryGetValue(key, out var r);
            if (made) { runs[key] = r = new Run(); Remade++; }
            r.used = true;
            return r;
        }
    }

    /// <summary>
    /// Cruzamento entre tapetes realistas: a estrutura da estação de controlo, com rodas viradoras em vez dos rolos. Os lados sem tapete
    /// levam uma guarda. Os iguais partilham as malhas. A estrutura é da cor das calhas.
    /// </summary>
    public sealed class RealCrossing
    {
        const float T = BeltPath.Top;
        static readonly Dictionary<int, List<(string name, Mesh mesh, Material mat)>> made = new Dictionary<int, List<(string, Mesh, Material)>>();

        public readonly Transform t;
        internal readonly RealSwivel table;
        public int Triangles { get; private set; }

        /// <param name="guards">Lados fechados, um bit por direção.</param>
        /// <param name="plates">Lados que encostam a outra coisa e levam uma chapa a tapar a folga.</param>
        /// <param name="exits">Saídas para outro tapete: levam uma seta em cada calha.</param>
        public RealCrossing(Transform parent, int guards, int plates, int exits, ConveyorKind kind = ConveyorKind.Atual, bool high = false)
        {
            t = new GameObject("Cruzamento de rolos").transform;
            t.SetParent(parent, false);
            int key = guards | plates << 4 | exits << 8 | (int)kind << 12 | (high ? 1 << 16 : 0);
            bool yellow = kind == ConveyorKind.Borracha;
            if (!made.TryGetValue(key, out var parts) || !parts[0].mesh)
            {
                var k = new RealSaw.Link("Cruzamento", t);
                RealControl.Crossing(k, high);
                RealSwivel.Table(k);
                for (int d = 0; d < 4; d++)
                {
                    Vector3 o = Dir.World(d), l = Dir.World(d + 1);
                    if ((guards & 1 << d) != 0)
                        k.On("RealYellow", o * 0.4402f + Vector3.up * (T - 0.005f), l, Vector3.up, o).Plate(Mold.Rect(0.76f, 0.15f, 0.012f), 0, 0.006f, 0.0015f, 1);
                    if ((exits & 1 << d) != 0)
                        for (int e = -1; e <= 1; e += 2)
                            k.On(yellow ? "RealBlack" : "RealYellow", o * 0.56f + l * (e * 0.41f) + Vector3.up * RealBelt.Top, l, o, Vector3.up).Plate(new[] { new Vector2(-0.026f, -0.05f), new Vector2(0.026f, -0.05f), new Vector2(0, 0.05f) }, 0, 0.003f);
                    if ((plates & 1 << d) != 0)
                        k.On("RealGalva", o * 0.44f + Vector3.up * (T - 0.006f), l, o, Vector3.up).Plate(Mold.Rect(0.74f, 0.118f, 0.003f), 0, 0.004f, 0.001f, 1);
                }
                k.Show();
                parts = new List<(string, Mesh, Material)>();
                foreach (var f in k.t.GetComponentsInChildren<MeshFilter>())
                {
                    Kit.Share(f.sharedMesh);
                    var look = f.GetComponent<MeshRenderer>();
                    if (f.name == "Galva") look.sharedMaterial = Mats.Sample(RealBelt.Frames(kind));
                    parts.Add((f.name, f.sharedMesh, look.sharedMaterial));
                }
                made[key] = parts;
            }
            else foreach (var (name, mesh, mat) in parts) Kit.Show(name, t, mesh, mat);
            var body = t.GetComponentsInChildren<MeshRenderer>();
            table = new RealSwivel(t);
            var all = new List<Renderer>();
            var big = new List<Renderer>();
            foreach (var r in body)
            {
                bool small = r.name == "Bolt" || r.name == "Rubber";
                if (small) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                all.Add(r);
                if (!small) big.Add(r);
            }
            all.AddRange(table.near);
            big.Add(table.far);
            RealBelt.Swap(t.gameObject.AddComponent<LODGroup>(), all.ToArray(), big.ToArray());
            foreach (var p in parts) Triangles += (int)p.mesh.GetIndexCount(0) / 3;
            Triangles += table.Triangles;
        }

        internal void Move(float distance, int ins, List<RealSwivel.Load> loads) => table.Move(distance, ins, loads);
        public void Destroy() => Kit.DestroyTree(t.gameObject);
    }
}
