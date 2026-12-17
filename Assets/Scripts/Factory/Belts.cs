using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Percurso dentro de uma célula: reta, ou curva à volta do canto.</summary>
    public static class BeltPath
    {
        public const float Top = 0.45f;

        public static void Eval(int inDir, int outDir, float t, bool throughCenter, out Vector3 pos, out Quaternion rot)
        {
            Vector3 a = Dir.World(inDir), b = Dir.World(outDir);
            if (inDir == outDir)
            {
                pos = a * (t - 0.5f);
                rot = Dir.Yaw(inDir);
                return;
            }
            if (throughCenter)
            {
                pos = t < 0.5f ? a * (t - 0.5f) : b * (t - 0.5f);
                rot = Quaternion.Slerp(Dir.Yaw(inDir), Dir.Yaw(outDir), Mathf.InverseLerp(0.4f, 0.85f, t));
                return;
            }
            float ang = t * Mathf.PI * 0.5f;
            Vector3 corner = (b - a) * 0.5f;
            pos = corner - b * (0.5f * Mathf.Cos(ang)) + a * (0.5f * Mathf.Sin(ang));
            rot = Quaternion.Slerp(Dir.Yaw(inDir), Dir.Yaw(outDir), t);
        }
    }

    public sealed class Belt : Entity
    {
        public const int Price = 5;
        public readonly Vector2Int cell;
        /// <summary>Um bit por cada direção de saída. Mais do que uma faz um divisor.</summary>
        public int outs;
        public PartItem occupant;
        public int nextOut;
        int builtKey = -1;

        /// <summary>Tapete oferecido pelo jogo: apagá-lo não dá dinheiro.</summary>
        public bool free;
        public override int Refund => free ? 0 : Price;
        public bool IsSplitter => (outs & (outs - 1)) != 0;

        public Belt(Vector2Int c, Transform parent)
        {
            cell = c;
            cells.Add(c);
            go = new GameObject("Tapete " + c.x + "," + c.y);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(c);
        }

        public bool HasOut(int d) => (outs & (1 << d)) != 0;
        public int SingleOut { get { for (int d = 0; d < 4; d++) if (outs == 1 << d) return d; return -1; } }

        // Não aceita peças que venham de frente contra uma das suas saídas.
        public override bool IsInput(Vector2Int c, int dir) => !HasOut(Dir.Opposite(dir));
        public override bool CanEnter(Vector2Int c, int dir) => occupant == null && IsInput(c, dir);
        public override void Reserve(PartItem item, Vector2Int c) => occupant = item;
        public override void Unreserve(PartItem item) { if (occupant == item) occupant = null; }
        public override void Enter(PartItem item, Vector2Int c, int dir, float overshoot) => Game.I.belts.Ride(item, this, dir, overshoot);
        public override void OnRemoved() => Game.I.belts.DropFrom(this);

        public void Rebuild(FactoryGrid grid)
        {
            int ins = 0;
            for (int d = 0; d < 4; d++)
            {
                var from = cell - Dir.Cell(d);
                var e = grid[from];
                if (e is Belt b && b.HasOut(d)) ins |= 1 << d;
                else if (e is IEmitter m && m.EmitsTo(cell, d)) ins |= 1 << d;
            }
            int key = ins | outs << 4;
            if (key == builtKey) return;
            builtKey = key;
            for (int i = go.transform.childCount - 1; i >= 0; i--) Object.Destroy(go.transform.GetChild(i).gameObject);
            BeltModel.Create(ins, outs, go.transform);
        }
    }

    /// <summary>Entidades que largam peças em tapetes.</summary>
    public interface IEmitter { bool EmitsTo(Vector2Int cell, int dir); }

    /// <summary>Move as peças pelos tapetes, sem física. Cada célula leva uma peça de cada vez.</summary>
    public sealed class BeltSystem
    {
        sealed class Rider
        {
            public PartItem item;
            public Belt belt;
            public int inDir, outDir;
            public float t;
            public Entity next;
        }

        public float speed = 1.6f;
        readonly FactoryGrid grid;
        readonly List<Rider> riders = new List<Rider>();
        float scroll;

        public BeltSystem(FactoryGrid g) { grid = g; }
        public int Count => riders.Count;

        public void Ride(PartItem item, Belt belt, int dir, float t)
        {
            if (belt.removed) { item.Destroy(); return; }
            belt.occupant = item;
            var r = new Rider { item = item, belt = belt, inDir = dir, outDir = -1, t = Mathf.Min(t, 0.4f) };
            item.t.localScale = Vector3.one * PartItem.Scale;
            riders.Add(r);
            Place(r);
        }

        public void DropFrom(Belt b)
        {
            for (int i = riders.Count - 1; i >= 0; i--)
            {
                var r = riders[i];
                if (r.belt != b) continue;
                r.next?.Unreserve(r.item);
                r.item.Destroy();
                riders.RemoveAt(i);
            }
        }

        public void Tick(float dt)
        {
            scroll = Mathf.Repeat(scroll + speed * dt, 1);
            Mats.Belt.SetTextureOffset("_BaseMap", new Vector2(0, -scroll));

            for (int i = 0; i < riders.Count; i++)
            {
                var r = riders[i];
                r.t += speed * dt;

                // O destino foi apagado a meio do caminho: volta a esperar no centro.
                if (r.outDir >= 0 && r.next.removed)
                {
                    if (r.belt.occupant != null) { r.item.Destroy(); riders.RemoveAt(i--); continue; }
                    r.belt.occupant = r.item;
                    r.outDir = -1;
                    r.t = 0.5f;
                }

                if (r.outDir < 0 && r.t >= 0.5f && !ChooseExit(r)) r.t = 0.5f;

                if (r.outDir >= 0 && r.t >= 1)
                {
                    riders.RemoveAt(i--);
                    r.item.offset = Vector3.zero;
                    r.next.Enter(r.item, r.belt.cell + Dir.Cell(r.outDir), r.outDir, r.t - 1);
                    continue;
                }
                Place(r);
            }
        }

        bool ChooseExit(Rider r)
        {
            for (int k = 0; k < 4; k++)
            {
                int d = (r.belt.nextOut + k) & 3;
                if (!r.belt.HasOut(d) || d == Dir.Opposite(r.inDir)) continue;
                var c = r.belt.cell + Dir.Cell(d);
                var e = grid[c];
                if (e == null || !e.CanEnter(c, d)) continue;
                e.Reserve(r.item, c);
                r.belt.occupant = null;
                r.outDir = d;
                r.next = e;
                r.belt.nextOut = (d + 1) & 3;
                return true;
            }
            return false;
        }

        static void Place(Rider r)
        {
            int single = r.belt.SingleOut;
            int o = r.outDir >= 0 ? r.outDir : single >= 0 && single != Dir.Opposite(r.inDir) ? single : r.inDir;
            BeltPath.Eval(r.inDir, o, r.t, single < 0, out var p, out var q);
            p += r.item.offset * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.15f, 0.45f, r.t)));
            r.item.t.SetPositionAndRotation(FactoryGrid.World(r.belt.cell) + p + Vector3.up * (BeltPath.Top + r.item.HalfHeight), q);
        }
    }

    /// <summary>Modelos dos tapetes. Cada combinação de entradas e saídas é feita uma só vez.</summary>
    static class BeltModel
    {
        const float HalfWidth = 0.37f;
        sealed class Entry { public Mesh frame, surface; public Material[] mats; }
        static readonly Dictionary<int, Entry> cache = new Dictionary<int, Entry>();

        public static void Create(int ins, int outs, Transform parent)
        {
            int key = ins | outs << 4;
            if (!cache.TryGetValue(key, out var e) || !e.frame) cache[key] = e = Make(ins, outs);
            Kit.Show("Estrutura", parent, e.frame, e.mats);
            if (e.surface) Kit.Show("Tela", parent, e.surface, Mats.Belt);
        }

        static List<int> Bits(int mask)
        {
            var l = new List<int>();
            for (int d = 0; d < 4; d++) if ((mask & (1 << d)) != 0) l.Add(d);
            return l;
        }

        static Entry Make(int ins, int outs)
        {
            List<int> i = Bits(ins), o = Bits(outs);
            bool open = o.Count == 0;
            if (i.Count == 0) i.Add(o.Count > 0 ? o[0] : 1);
            if (o.Count == 0) o.Add(i[0]);

            var paths = new List<(int a, int b)>();
            foreach (int a in i) foreach (int b in o) if (b != Dir.Opposite(a)) paths.Add((a, b));
            if (paths.Count == 0) paths.Add((i[0], i[0]));

            var kit = new Kit();
            bool simple = paths.Count == 1;
            if (simple) Rails(kit, paths[0].a, paths[0].b);
            else
            {
                kit.Box(new Vector3(0, BeltPath.Top - 0.1f, 0), new Vector3(0.96f, 0.14f, 0.96f), Pal.SteelDark, 0.03f);
                int used = 0;
                foreach (int a in i) used |= 1 << Dir.Opposite(a);
                foreach (int b in o) used |= 1 << b;
                for (int d = 0; d < 4; d++)
                {
                    foreach (int side in new[] { -1, 1 })
                        kit.Box(Dir.World(d) * 0.44f + Dir.World(d + 1) * (0.44f * side) + Vector3.up * (BeltPath.Top + 0.03f),
                            new Vector3(0.1f, 0.16f, 0.1f), Pal.Orange, 0.02f);
                    if ((used & (1 << d)) == 0)
                        kit.At(Dir.World(d) * 0.44f + Vector3.up * (BeltPath.Top + 0.01f), Dir.Yaw(d))
                           .Box(Vector3.zero, new Vector3(0.78f, 0.12f, 0.07f), Pal.Orange, 0.02f).Reset();
                }
            }
            // Nos cruzamentos, uma placa com setas diz para onde saem as peças.
            if (!simple)
            {
                kit.Box(new Vector3(0, BeltPath.Top - 0.02f, 0), new Vector3(0.8f, 0.03f, 0.8f), Pal.Rubber);
                foreach (int b in o) kit.Arrow(Dir.World(b) * 0.2f + Vector3.up * BeltPath.Top, b * 90, o.Count > 1 ? 0.3f : 0.42f, Pal.Yellow);
            }
            // Pé central com sapata.
            kit.Box(new Vector3(0, 0.17f, 0), new Vector3(0.12f, 0.34f, 0.12f), Pal.Charcoal);
            kit.Box(new Vector3(0, 0.02f, 0), new Vector3(0.5f, 0.04f, 0.3f), Pal.Charcoal, 0.01f);
            if (open && ins != 0)
                kit.At(Dir.World(o[0]) * 0.46f + Vector3.up * (BeltPath.Top + 0.06f), Dir.Yaw(o[0]))
                   .Box(Vector3.zero, new Vector3(0.8f, 0.16f, 0.06f), Pal.Red, 0.02f).Reset();

            var e = new Entry { surface = simple ? Surface(paths[0].a, paths[0].b) : null };
            e.frame = kit.ToMesh("Tapete", out e.mats);
            return e;
        }

        static void Rails(Kit kit, int a, int b)
        {
            int seg = a == b ? 1 : 7;
            for (int s = 0; s < seg; s++)
            {
                BeltPath.Eval(a, b, s / (float)seg, false, out var p0, out _);
                BeltPath.Eval(a, b, (s + 1) / (float)seg, false, out var p1, out _);
                Vector3 n0 = Side(a, b, s / (float)seg), n1 = Side(a, b, (s + 1) / (float)seg);
                foreach (int side in new[] { -1, 1 })
                    Beam(kit, p0 + n0 * (side * 0.415f), p1 + n1 * (side * 0.415f), n0, n1, 0.045f, BeltPath.Top - 0.2f, BeltPath.Top + 0.06f, Pal.Yellow);
                Beam(kit, p0, p1, n0, n1, 0.37f, BeltPath.Top - 0.14f, BeltPath.Top - 0.02f, Pal.SteelDark);
            }
            if (a == b)
                for (int k = 0; k < 3; k++)
                {
                    Vector3 c = Dir.World(a) * (-0.33f + 0.33f * k) + Vector3.up * (BeltPath.Top - 0.16f), w = Dir.World(a + 1);
                    kit.Rod(c - w * 0.4f, c + w * 0.4f, 0.045f, 6, Pal.Steel);
                }
        }

        static Vector3 Side(int a, int b, float t)
        {
            if (a == b) return Dir.World(a + 1);
            Vector3 f = Vector3.Slerp(Dir.World(a), Dir.World(b), t).normalized;
            return new Vector3(f.z, 0, -f.x);
        }

        static void Beam(Kit kit, Vector3 p0, Vector3 p1, Vector3 n0, Vector3 n1, float half, float y0, float y1, int color)
        {
            Vector3 up0 = Vector3.up * y0, up1 = Vector3.up * y1;
            Vector3 l0 = p0 - n0 * half, r0 = p0 + n0 * half, l1 = p1 - n1 * half, r1 = p1 + n1 * half;
            kit.Face(color, l0 + up1, l1 + up1, r1 + up1, r0 + up1);
            kit.Face(color, l0 + up0, l1 + up0, l1 + up1, l0 + up1);
            kit.Face(color, r1 + up0, r0 + up0, r0 + up1, r1 + up1);
            kit.Face(color, r0 + up0, l0 + up0, l0 + up1, r0 + up1);
            kit.Face(color, l1 + up0, r1 + up0, r1 + up1, l1 + up1);
        }

        static Mesh Surface(int a, int b)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tr = new List<int>();
            int seg = a == b ? 1 : 7;
            for (int s = 0; s <= seg; s++)
            {
                float t = s / (float)seg;
                BeltPath.Eval(a, b, t, false, out var p, out _);
                Vector3 w = Side(a, b, t) * HalfWidth;
                p.y = BeltPath.Top - 0.012f;
                if (s > 0) { int q = v.Count; tr.AddRange(new[] { q - 2, q, q - 1, q, q + 1, q - 1 }); }
                v.Add(p - w); v.Add(p + w);
                n.Add(Vector3.up); n.Add(Vector3.up);
                uv.Add(new Vector2(0, t)); uv.Add(new Vector2(1, t));
            }
            var m = new Mesh { name = "Tela" };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(tr, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
