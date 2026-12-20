using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Factory
{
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
            public float speed;
            public void Destroy() { belt?.Destroy(); crossing?.Destroy(); }
        }

        readonly FactoryGrid grid;
        readonly Dictionary<string, Run> runs = new Dictionary<string, Run>();
        /// <summary>A fábrica mudou: acerta-se na próxima imagem, uma só vez.</summary>
        public bool Dirty;
        public int Count => runs.Count;
        public int Triangles { get { int n = 0; foreach (var r in runs.Values) n += r.belt?.Triangles ?? r.crossing.Triangles; return n; } }
        /// <summary>Quantos se tiveram de refazer da última vez.</summary>
        public int Remade { get; private set; }

        public BeltRuns(FactoryGrid g) { grid = g; }

        /// <param name="time">O tempo de jogo que passou.</param>
        public void Show(float time)
        {
            if (Dirty) Fit();
            if (time <= 0) return;
            foreach (var r in runs.Values)
            {
                if (r.still) continue;
                r.belt?.Move(r.speed * time);
                r.crossing?.Move(r.speed * time);
            }
        }

        Belt At(Vector2Int c) => grid[c] as Belt;

        /// <summary>A célula para onde este tapete continua sem interrupção, ou null.</summary>
        Belt After(Belt b) => b.outs != 0 && At(b.cell + Dir.Cell(b.To)) is Belt n && n.InRun && n.From == b.To && n.off == b.off && n.level == b.level && n.kind == b.kind ? n : null;
        Belt Before(Belt b) => At(b.cell - Dir.Cell(b.From)) is Belt p && p.InRun && After(p) == b ? p : null;

        /// <summary>Junta outra vez as células em tapetes. Só refaz os que mudaram.</summary>
        public void Fit()
        {
            Dirty = false;
            Remade = 0;
            foreach (var r in runs.Values) r.used = false;
            var seen = new HashSet<Belt>();
            var loops = new List<Belt>();
            foreach (var e in grid.entities)
            {
                if (!(e is Belt b)) continue;
                if (b.Crossing) Cross(b);
                else if (b.InRun) { if (Before(b) == null) Lay(b, seen); else loops.Add(b); }
            }
            // O que sobra anda em roda: começa em qualquer sítio.
            foreach (var b in loops) if (!seen.Contains(b)) Lay(b, seen);
            var gone = new List<string>();
            foreach (var r in runs) if (!r.Value.used) gone.Add(r.Key);
            foreach (var k in gone) { runs[k].Destroy(); runs.Remove(k); }
        }

        void Lay(Belt first, HashSet<Belt> seen)
        {
            var cells = new List<Belt>();
            for (var b = first; b != null && seen.Add(b); b = After(b)) cells.Add(b);
            var last = cells[cells.Count - 1];
            bool start = At(first.cell - Dir.Cell(first.From)) is Belt p && p.Crossing && p.HasOut(first.From);
            bool end = last.outs != 0 && At(last.cell + Dir.Cell(last.To)) is Belt n && n.Crossing;
            bool stop = last.outs == 0 && last.Ins != 0;
            var key = new StringBuilder("t").Append(start ? 1 : 0).Append(end ? 1 : 0).Append(stop ? 1 : 0).Append(first.off ? 1 : 0).Append(first.level).Append((int)first.kind);
            foreach (var b in cells) key.Append(' ').Append(b.cell.x).Append(',').Append(b.cell.y).Append(',').Append(b.From * 4 + b.To);
            var r = Keep(key.ToString(), out bool made);
            if (!made) return;
            r.still = first.off;
            r.speed = first.Speed;
            r.belt = new RealBelt(cells.ConvertAll(b => (FactoryGrid.World(b.cell), b.From, b.To)), first.go.transform.parent, start, end, stop, first.kind);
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
                if (b.HasOut(d) && At(b.cell + Dir.Cell(d)) is Belt next && next.InRun) exits |= 1 << ((d - way) & 3);
                bool used = b.HasOut(d) || (b.Ins & 1 << Dir.Opposite(d)) != 0;
                if (!used) guards |= 1 << ((d - way) & 3);
                else if (!(At(b.cell + Dir.Cell(d)) is Belt n && (n.Crossing || n.InRun))) plates |= 1 << ((d - way) & 3);
                else if (((Belt)grid[b.cell + Dir.Cell(d)]).Crossing) plates |= 1 << ((d - way) & 3);
            }
            var r = Keep($"x{b.cell.x},{b.cell.y},{way},{guards},{plates},{exits},{(b.off ? 1 : 0)},{b.level},{(int)b.kind}", out bool made);
            if (!made) return;
            r.still = b.off;
            r.speed = b.Speed;
            r.crossing = new RealCrossing(b.go.transform.parent, guards, plates, exits, b.kind == ConveyorKind.Borracha);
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
    /// levam uma guarda. Os iguais partilham as malhas. Entre telas de borracha a estrutura é amarela.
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
        public RealCrossing(Transform parent, int guards, int plates, int exits, bool yellow = false)
        {
            t = new GameObject("Cruzamento de rolos").transform;
            t.SetParent(parent, false);
            int key = guards | plates << 4 | exits << 8 | (yellow ? 1 << 12 : 0);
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
                    if (yellow && f.name == "Galva") look.sharedMaterial = Mats.Sample("RealChip");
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
