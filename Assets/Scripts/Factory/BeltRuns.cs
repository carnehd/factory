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
    /// onde as linhas se dividem ou juntam fica o cruzamento de rolos da estação de controlo. Não mexe nas peças: é só o que se vê.
    /// </summary>
    public sealed class BeltRuns
    {
        sealed class Run
        {
            public RealBelt belt;
            public RealCrossing crossing;
            public bool still, used;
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

        /// <summary>O primeiro tapete feito com cada forma, e onde começa.</summary>
        readonly Dictionary<string, (RealBelt belt, Vector3 at)> models = new Dictionary<string, (RealBelt, Vector3)>();

        public BeltRuns(FactoryGrid g) { grid = g; }

        /// <param name="time">O tempo de jogo que passou.</param>
        public void Show(float time)
        {
            if (Dirty) Fit();
            if (time <= 0) return;
            foreach (var r in runs.Values)
            {
                if (r.still || r.cells[0].Halted) continue;
                float move = r.cells[0].Speed * time;
                if (move <= 0) continue;
                if (r.belt != null && r.cells[0].Queues) { Turn(r, move); continue; }
                r.belt?.Move(move);
                r.crossing?.Move(move);
            }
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

        /// <summary>A célula para onde este tapete continua sem interrupção, ou null.</summary>
        Belt After(Belt b) => b.outs != 0 && At(b.cell + Dir.Cell(b.To)) is Belt n && Narrow(n) && n.From == b.To && Same(b, n) ? n : null;
        static bool Same(Belt a, Belt b) => a.off == b.off && a.level == b.level && a.kind == b.kind && a.Pace == b.Pace && a.resist == b.resist;
        Belt Before(Belt b) => At(b.cell - Dir.Cell(b.From)) is Belt p && Narrow(p) && After(p) == b ? p : null;

        /// <summary>Junta outra vez as células em tapetes. Só refaz os que mudaram.</summary>
        public void Fit()
        {
            Dirty = false;
            Remade = 0;
            foreach (var r in runs.Values) r.used = false;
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
            Lines.Clear();
            foreach (var p in Pieces)
            {
                var line = new BeltLine { first = p[0], halted = p[0].Halted, queue = BeltRules.Queues(p[0].kind) && p[0].InRun && !Joint(p[0]) };
                Lines.Add(line);
                foreach (var b in p) b.line = line;
                foreach (var b in p)
                {
                    int d = b.SingleOut;
                    b.after = line.queue && d >= 0 && At(b.cell + Dir.Cell(d)) is Belt n && n.line == line && n != b && n.IsInput(n.cell, d) ? n : null;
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
            float at = start ? RealBelt.Reach : 0;
            foreach (var r in rows)
            {
                float length = r.Corner ? Mathf.PI / 4 * r.wide : 1;
                foreach (var b in r.cells) (b.from, b.run) = b.bend == null ? (at, length) : (at + length * b.bend.index / b.bend.count, length / b.bend.count);
                at += length;
            }
            Finish("l" + first.wide, cells, rows.ConvertAll(r => (r.mid, r.a, r.b)), start, end, stop, first.wide);
        }

        void Lay(Belt first, HashSet<Belt> seen)
        {
            var cells = new List<Belt>();
            for (var b = first; b != null && seen.Add(b); b = After(b)) cells.Add(b);
            var last = cells[cells.Count - 1];
            bool start = At(first.cell - Dir.Cell(first.From)) is Belt p && Joint(p) && p.HasOut(first.From);
            bool end = last.outs != 0 && At(last.cell + Dir.Cell(last.To)) is Belt n && Joint(n);
            bool stop = last.outs == 0 && last.Ins != 0;
            float at = start ? RealBelt.Reach : 0;
            foreach (var b in cells) { (b.from, b.run) = (at, b.From != b.To ? Mathf.PI / 4 : 1); at += b.run; }
            Finish("t", cells, cells.ConvertAll(b => (FactoryGrid.World(b.cell), b.From, b.To)), start, end, stop, 1);
        }

        void Finish(string head, List<Belt> cells, List<(Vector3, int, int)> steps, bool start, bool end, bool stop, int wide)
        {
            var first = cells[0];
            Pieces.Add(cells);
            var key = new StringBuilder(head).Append(start ? 1 : 0).Append(end ? 1 : 0).Append(stop ? 1 : 0).Append(first.off ? 1 : 0).Append(first.level).Append((int)first.kind);
            foreach (var b in cells) key.Append(' ').Append(b.cell.x).Append(',').Append(b.cell.y).Append(',').Append(wide > 1 ? b.lanes : b.From * 4 + b.To);
            var r = Keep(key.ToString(), out bool made);
            r.cells = cells;
            if (!made) return;
            r.still = first.off;
            // Um tapete com a forma de outro que já existe usa as malhas dele.
            string like = null;
            if (RealBelt.Copies(first.kind))
            {
                var form = new StringBuilder(head).Append(start ? 1 : 0).Append(end ? 1 : 0).Append(stop ? 1 : 0).Append((int)first.kind);
                foreach (var (at, a, b) in steps) { var by = at - steps[0].Item1; form.Append(' ').Append(by.x).Append(',').Append(by.z).Append(',').Append(a * 4 + b); }
                like = form.ToString();
            }
            if (like != null && models.TryGetValue(like, out var model) && !model.belt.Gone) r.belt = new RealBelt(model.belt, steps[0].Item1 - model.at, first.go.transform.parent);
            else
            {
                r.belt = new RealBelt(steps, first.go.transform.parent, start, end, stop, first.kind, wide);
                if (like != null) models[like] = (r.belt, steps[0].Item1);
            }
            FactoryGrid.Paint(r.belt.t.gameObject, FactoryGrid.Level(first.cell));
        }

        void Cross(Belt b)
        {
            // Os rolos ficam ao comprido da primeira entrada.
            int way = 0;
            while (way < 3 && (b.Ins & 1 << way) == 0) way++;
            if (b.Ins == 0) for (way = 0; way < 3 && !b.HasOut(way);) way++;
            int guards = 0, plates = 0, exits = 0;
            for (int d = 0; d < 4; d++)
            {
                // Entre as faixas de uma fila larga não há guardas nem setas.
                if (b.row != null && At(b.cell + Dir.Cell(d))?.row == b.row) { plates |= 1 << ((d - way) & 3); continue; }
                if (b.HasOut(d) && At(b.cell + Dir.Cell(d)) is Belt next && next.InRun && !Joint(next)) exits |= 1 << ((d - way) & 3);
                bool used = b.HasOut(d) || (b.Ins & 1 << Dir.Opposite(d)) != 0;
                if (!used) guards |= 1 << ((d - way) & 3);
                else if (!(At(b.cell + Dir.Cell(d)) is Belt n && (Joint(n) || n.InRun))) plates |= 1 << ((d - way) & 3);
                else if (Joint((Belt)grid[b.cell + Dir.Cell(d)])) plates |= 1 << ((d - way) & 3);
            }
            var r = Keep($"x{b.cell.x},{b.cell.y},{way},{guards},{plates},{exits},{(b.off ? 1 : 0)},{b.level},{(int)b.kind}", out bool made);
            r.cells = new List<Belt> { b };
            Pieces.Add(r.cells);
            if (!made) return;
            r.still = b.off;
            r.crossing = new RealCrossing(b.go.transform.parent, guards, plates, exits, b.kind);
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
    /// Cruzamento de rolos entre tapetes realistas: o mesmo da estação de controlo, sem o pórtico nem a pá. Os lados sem tapete
    /// levam uma guarda. Os iguais partilham as malhas. A estrutura é da cor das calhas.
    /// </summary>
    public sealed class RealCrossing
    {
        const float T = BeltPath.Top;
        static readonly Dictionary<int, List<(string name, Mesh mesh, Material mat)>> made = new Dictionary<int, List<(string, Mesh, Material)>>();
        static Mesh roller;

        public readonly Transform t;
        readonly List<Transform> rollers;
        public int Triangles { get; private set; }

        /// <param name="guards">Lados fechados, um bit por direção.</param>
        /// <param name="plates">Lados que encostam a outra coisa e levam uma chapa a tapar a folga.</param>
        /// <param name="exits">Saídas para outro tapete: levam uma seta em cada calha.</param>
        public RealCrossing(Transform parent, int guards, int plates, int exits, ConveyorKind kind = ConveyorKind.Atual)
        {
            t = new GameObject("Cruzamento de rolos").transform;
            t.SetParent(parent, false);
            int key = guards | plates << 4 | exits << 8 | (int)kind << 12;
            bool yellow = kind == ConveyorKind.Borracha;
            if (!made.TryGetValue(key, out var parts) || !parts[0].mesh)
            {
                var k = new RealSaw.Link("Cruzamento", t);
                RealControl.Crossing(k);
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
            rollers = RealControl.Rollers(t, roller ? roller : null, out roller);
            Kit.Share(roller);
            var all = new List<Renderer>();
            var big = new List<Renderer>();
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>())
            {
                bool small = r.name == "Bolt" || r.name == "Rubber";
                if (small) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                all.Add(r);
                if (!small) big.Add(r);
            }
            RealBelt.Swap(t.gameObject.AddComponent<LODGroup>(), all.ToArray(), big.ToArray());
            foreach (var p in parts) Triangles += (int)p.mesh.GetIndexCount(0) / 3;
            Triangles += (int)roller.GetIndexCount(0) / 3 * rollers.Count;
        }

        public void Move(float distance) => RealControl.Roll(rollers, distance);
        public void Destroy() => Kit.DestroyTree(t.gameObject);
    }
}
