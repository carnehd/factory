using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Factory
{
    /// <summary>Um elemento de uma peça composta, com a caixa que o mede e os pontos a que a régua se cola. Tudo nas medidas da peça.</summary>
    public sealed class PieceBit
    {
        public PartShape shape;
        /// <summary>Onde fica o centro do modelo na peça.</summary>
        public Vector3 center;
        /// <summary>A caixa direita à peça.</summary>
        public Vector3 min, max;
        /// <summary>A caixa mais justa, que pode estar rodada: uma barra colada a 45° continua a medir o que mede.</summary>
        public Vector3 middle, size;
        public Quaternion turn;
        /// <summary>Para onde vai quando a peça se separa.</summary>
        public Vector3 apart;
        /// <summary>Os cantos, e os centros dos furos e das faces redondas.</summary>
        public readonly List<Vector3> corners = new List<Vector3>(), middles = new List<Vector3>();
        internal List<Poly> faces;
        PartShape straight;
        /// <summary>O mesmo elemento direito: um que foi colado a 45° compara-se com o que saiu da máquina.</summary>
        internal PartShape Straight
        {
            get
            {
                if (straight != null || Quaternion.Angle(turn, Quaternion.identity) < 0.01f) return straight ?? shape;
                var back = Quaternion.Inverse(turn);
                V3d x = new V3d(back * Vector3.right), y = new V3d(back * Vector3.up), z = new V3d(back * Vector3.forward);
                return straight = new PartShape(shape.bodies.ConvertAll(b => new SolidPart(Solid.Map(b.polys, v => x * v.x + y * v.y + z * v.z), b.substance, Matrix4x4.identity)), out _);
            }
        }
    }

    /// <summary>Os elementos de uma peça. Faz-se uma vez por forma, quando se abre em grande.</summary>
    public sealed class PieceBits
    {
        static readonly ConditionalWeakTable<PartShape, PieceBits> made = new ConditionalWeakTable<PartShape, PieceBits>();
        static int count;
        public readonly List<PieceBit> all = new List<PieceBit>();
        /// <summary>Para as fotografias dos elementos.</summary>
        public readonly int id = ++count;

        public static PieceBits Of(PartShape s) => made.GetValue(s, k => new PieceBits(k));

        static readonly ConditionalWeakTable<SolidPart, PieceBit> ones = new ConditionalWeakTable<SolidPart, PieceBit>();
        /// <summary>Um elemento à parte, só com a forma e a caixa.</summary>
        internal static PieceBit One(SolidPart body) => ones.GetValue(body, k =>
        {
            var b = new PieceBit { faces = k.polys };
            b.shape = new PartShape(new List<SolidPart> { k }, out b.center);
            Solid.Bounds(k.polys, out var lo, out var hi);
            (b.min, b.max) = (lo.ToVector3(), hi.ToVector3());
            Box(b);
            return b;
        });

        PieceBits(PartShape s)
        {
            foreach (var body in s.bodies)
            {
                var b = new PieceBit { faces = body.polys };
                if (s.bodies.Count == 1) b.shape = s; else b.shape = new PartShape(new List<SolidPart> { body }, out b.center);
                Solid.Bounds(body.polys, out var lo, out var hi);
                (b.min, b.max) = (lo.ToVector3(), hi.ToVector3());
                if (s.bodies.Count == 1) b.center = Vector3.zero;
                Box(b);
                Points(b);
                all.Add(b);
            }
            Spread(s.size.magnitude);
        }

        static (long, long, long) Cell(V3d p) => ((long)Math.Round(p.x * 1e4), (long)Math.Round(p.y * 1e4), (long)Math.Round(p.z * 1e4));

        // ---------- A caixa ----------

        static void Box(PieceBit b)
        {
            (b.middle, b.size, b.turn) = ((b.min + b.max) / 2, b.max - b.min, Quaternion.identity);
            var ways = new List<(Vector3 n, float area)>();
            var points = new Dictionary<(long, long, long), Vector3>();
            foreach (var p in b.faces)
            {
                foreach (var q in p.v) points[Cell(q)] = q.ToVector3();
                if (p.smooth) continue;
                var n = p.plane.n.ToVector3();
                int at = ways.FindIndex(w => Mathf.Abs(Vector3.Dot(w.n, n)) > 0.9999f);
                if (at < 0) ways.Add((n, (float)p.Area())); else ways[at] = (ways[at].n, ways[at].area + (float)p.Area());
            }
            ways.Sort((x, y) => y.area.CompareTo(x.area));
            if (ways.Count > 10) ways.RemoveRange(10, ways.Count - 10);
            float best = b.size.x * b.size.y * b.size.z * 0.985f;
            void Try(Vector3 u, Vector3 v)
            {
                v = Vector3.ProjectOnPlane(v, u);
                if (v.magnitude < 0.05f) return;
                v.Normalize();
                var w = Vector3.Cross(u, v);
                Vector3 lo = Vector3.one * 1e9f, hi = -lo;
                foreach (var p in points.Values)
                {
                    var q = new Vector3(Vector3.Dot(p, u), Vector3.Dot(p, v), Vector3.Dot(p, w));
                    (lo, hi) = (Vector3.Min(lo, q), Vector3.Max(hi, q));
                }
                var s = hi - lo;
                if (s.x * s.y * s.z >= best) return;
                best = s.x * s.y * s.z * 0.999f;
                // O eixo mais de pé fica a ser a altura, e o mais de lado a largura.
                var axes = new[] { (d: u, l: s.x), (d: v, l: s.y), (d: w, l: s.z) };
                int up = 0, right = -1;
                for (int i = 1; i < 3; i++) if (Mathf.Abs(axes[i].d.y) > Mathf.Abs(axes[up].d.y)) up = i;
                for (int i = 0; i < 3; i++) if (i != up && (right < 0 || Mathf.Abs(axes[i].d.x) > Mathf.Abs(axes[right].d.x))) right = i;
                var mid = (lo + hi) / 2;
                b.middle = u * mid.x + v * mid.y + w * mid.z;
                b.size = new Vector3(axes[right].l, axes[up].l, axes[3 - up - right].l);
                Vector3 y = axes[up].d * (axes[up].d.y < 0 ? -1 : 1), x = axes[right].d * (axes[right].d.x < 0 ? -1 : 1);
                b.turn = Quaternion.LookRotation(Vector3.Cross(x, y), y);
            }
            foreach (var (n, _) in ways)
            {
                foreach (var (m, _) in ways) if (Mathf.Abs(Vector3.Dot(n, m)) < 0.01f) Try(n, m);
                Try(n, Vector3.right);
                Try(n, Vector3.up);
                Try(n, Vector3.forward);
            }
        }

        // ---------- Os pontos da régua ----------

        static void Points(PieceBit b)
        {
            var around = new Dictionary<(long, long, long), (Vector3 at, List<Vector3> ways, bool flat)>();
            var group = new Dictionary<(long, long, long), int>();
            var root = new List<int>();
            int Top(int i) { while (root[i] != i) i = root[i] = root[root[i]]; return i; }
            foreach (var p in b.faces)
            {
                var n = p.plane.n.ToVector3();
                int mine = -1;
                foreach (var q in p.v)
                {
                    var c = Cell(q);
                    if (!around.TryGetValue(c, out var had)) had = (q.ToVector3(), new List<Vector3>(), false);
                    if (!had.ways.Exists(w => Vector3.Dot(w, n) > 0.999f)) had.ways.Add(n);
                    around[c] = (had.at, had.ways, had.flat || !p.smooth);
                    // As faces curvas que se tocam são a mesma superfície: um furo, um cilindro ou um cone.
                    if (!p.smooth) continue;
                    if (!group.TryGetValue(c, out int g)) { if (mine < 0) { mine = root.Count; root.Add(mine); } group[c] = mine; }
                    else if (mine < 0) mine = Top(g);
                    else root[Top(g)] = Top(mine);
                }
            }
            foreach (var (at, ways, flat) in around.Values) if (flat && ways.Count > 2) b.corners.Add(at);

            var round = new Dictionary<int, (List<Vector3> points, List<(Vector3 n, float area)> ways)>();
            foreach (var kv in group)
            {
                int g = Top(kv.Value);
                if (!round.TryGetValue(g, out var r)) round[g] = r = (new List<Vector3>(), new List<(Vector3, float)>());
                r.points.Add(around[kv.Key].at);
            }
            foreach (var p in b.faces) if (p.smooth) round[Top(group[Cell(p.v[0])])].ways.Add((p.plane.n.ToVector3(), (float)p.Area()));
            foreach (var (points, ways) in round.Values)
            {
                // Num cilindro as faces anulam-se umas às outras; num cone sobra o eixo.
                Vector3 sum = default, axis = default;
                float area = 0;
                foreach (var (n, a) in ways) { sum += n * a; area += a; }
                if (sum.magnitude > area * 0.05f) axis = sum.normalized;
                else foreach (var (n, _) in ways) { var c = Vector3.Cross(ways[0].n, n); if (c.sqrMagnitude > axis.sqrMagnitude) axis = c; }
                if (axis.sqrMagnitude < 0.01f) continue;
                axis.Normalize();
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (var p in points) { float t = Vector3.Dot(p, axis); (lo, hi) = (Mathf.Min(lo, t), Mathf.Max(hi, t)); }
                foreach (float level in new[] { lo, hi })
                {
                    var ring = points.FindAll(p => Mathf.Abs(Vector3.Dot(p, axis) - level) < 0.001f);
                    // O bico de um cone.
                    if (ring.Count == 1) b.corners.Add(ring[0]);
                    else if (Middle(ring, axis, out var m) && !b.middles.Exists(q => (q - m).sqrMagnitude < 1e-6f)) b.middles.Add(m);
                }
            }
        }

        /// <summary>O centro de uma volta de pontos, se forem mesmo um círculo inteiro.</summary>
        static bool Middle(List<Vector3> ring, Vector3 axis, out Vector3 middle)
        {
            middle = default;
            if (ring.Count < 8) return false;
            Vector3 a = ring[0], b = a, c = a;
            foreach (var p in ring) if ((p - a).sqrMagnitude > (b - a).sqrMagnitude) b = p;
            foreach (var p in ring) if (Vector3.Cross(b - a, p - a).sqrMagnitude > Vector3.Cross(b - a, c - a).sqrMagnitude) c = p;
            Vector3 u = b - a, v = c - a, n = Vector3.Cross(u, v);
            if (n.sqrMagnitude < 1e-12f) return false;
            middle = a + (Vector3.Cross(n, u) * v.sqrMagnitude + Vector3.Cross(v, n) * u.sqrMagnitude) / (2 * n.sqrMagnitude);
            float r = (a - middle).magnitude;
            var angles = new List<float>();
            Vector3 x = (a - middle).normalized, y = Vector3.Cross(axis, x);
            foreach (var p in ring)
            {
                if (Mathf.Abs((p - middle).magnitude - r) > r * 0.015f + 0.0005f) return false;
                angles.Add(Mathf.Atan2(Vector3.Dot(p - middle, y), Vector3.Dot(p - middle, x)));
            }
            angles.Sort();
            for (int i = 0; i < angles.Count; i++)
                if ((i + 1 < angles.Count ? angles[i + 1] : angles[0] + Mathf.PI * 2) - angles[i] > 1.05f) return false;
            return true;
        }

        // ---------- Separar ----------

        /// <summary>
        /// Cada elemento sai pelo lado por onde entrou: um anel desliza pelo varão, um pino sai do furo. O que foi posto em cima de
        /// outro acompanha-o. Avança até ficar livre de todos os que já lá estavam.
        /// </summary>
        void Spread(float whole)
        {
            var face = all.ConvertAll(b => b.faces.ConvertAll(p =>
            {
                Vector3 c = default;
                foreach (var q in p.v) c += q.ToVector3() / p.v.Length;
                float r = 0;
                foreach (var q in p.v) r = Mathf.Max(r, (q.ToVector3() - c).magnitude);
                return (n: p.plane.n.ToVector3(), c, r, area: (float)p.Area());
            }));
            const float Near = 0.015f;
            var near = Vector3.one * Near;
            float gap = whole * 0.07f, step = whole * 0.02f;
            for (int i = 1; i < all.Count; i++)
            {
                var b = all[i];
                var touch = new List<(Vector3 n, float area)>();
                float most = 0, total = 0;
                Vector3 from = default;
                for (int j = 0; j < i; j++)
                {
                    var o = all[j];
                    Bounds his = new Bounds(), mine = new Bounds();
                    his.SetMinMax(o.min - near, o.max + near);
                    mine.SetMinMax(b.min - near, b.max + near);
                    if (!his.Intersects(mine)) continue;
                    float with = 0;
                    foreach (var p in face[i])
                    {
                        if (his.SqrDistance(p.c) > p.r * p.r) continue;
                        foreach (var q in face[j])
                        {
                            if (Vector3.Dot(p.n, q.n) > -0.95f || Mathf.Abs(Vector3.Dot(p.c - q.c, q.n)) > Near || (p.c - q.c).sqrMagnitude > (p.r + q.r) * (p.r + q.r)) continue;
                            float a = Mathf.Min(p.area, q.area);
                            touch.Add((p.n, a));
                            with += a;
                            break;
                        }
                    }
                    total += with;
                    if (with > most) (most, from) = (with, o.apart);
                }
                var ways = new List<Vector3> { Vector3.up, Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.down };
                foreach (var a in new[] { Vector3.up, Vector3.right, Vector3.forward }) { ways.Add(b.turn * a); ways.Add(b.turn * -a); }
                float best = float.MaxValue;
                foreach (var d in ways)
                {
                    float stuck = 0;
                    foreach (var (n, a) in touch) if (Vector3.Dot(n, d) > 0.15f) stuck += a;
                    float t = 0;
                    for (; t < whole * 3; t += step)
                    {
                        Vector3 lo = b.min + from + d * t - Vector3.one * gap, hi = b.max + from + d * t + Vector3.one * gap;
                        bool free = true;
                        for (int j = 0; j < i && free; j++)
                        {
                            Vector3 l = all[j].min + all[j].apart, h = all[j].max + all[j].apart;
                            free = lo.x > h.x || hi.x < l.x || lo.y > h.y || hi.y < l.y || lo.z > h.z || hi.z < l.z;
                        }
                        if (free) break;
                    }
                    float cost = t + (stuck > total * 0.02f ? whole * 4 : 0);
                    if (cost < best - 1e-4f) (best, b.apart) = (cost, from + d * t);
                }
            }
        }
    }
}
