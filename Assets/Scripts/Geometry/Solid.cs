using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Vetor em dupla precisão: cortes sucessivos acumulam erro a mais em float.</summary>
    public readonly struct V3d
    {
        public readonly double x, y, z;
        public V3d(double x, double y, double z) { this.x = x; this.y = y; this.z = z; }
        public V3d(Vector3 v) { x = v.x; y = v.y; z = v.z; }
        public static V3d operator +(V3d a, V3d b) => new V3d(a.x + b.x, a.y + b.y, a.z + b.z);
        public static V3d operator -(V3d a, V3d b) => new V3d(a.x - b.x, a.y - b.y, a.z - b.z);
        public static V3d operator -(V3d a) => new V3d(-a.x, -a.y, -a.z);
        public static V3d operator *(V3d a, double s) => new V3d(a.x * s, a.y * s, a.z * s);
        public static double Dot(V3d a, V3d b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static V3d Cross(V3d a, V3d b) =>
            new V3d(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public double Length => Math.Sqrt(x * x + y * y + z * z);
        public V3d Normalized { get { double l = Length; return l > 1e-12 ? this * (1 / l) : new V3d(0, 1, 0); } }
        public Vector3 ToVector3() => new Vector3((float)x, (float)y, (float)z);
    }

    public readonly struct PlaneD
    {
        public readonly V3d n;
        public readonly double d;
        public PlaneD(V3d normal, V3d point) { n = normal.Normalized; d = V3d.Dot(n, point); }
        PlaneD(V3d n, double d) { this.n = n; this.d = d; }
        /// <summary>Tal como foi gravado, sem voltar a fazer contas.</summary>
        public static PlaneD Exact(V3d n, double d) => new PlaneD(n, d);
        public double Distance(V3d p) => V3d.Dot(n, p) - d;
        public PlaneD Flipped => new PlaneD(-n, -d);
    }

    /// <summary>Polígono convexo. A etiqueta diz de que é feita a face (bruta, corte ou tinta).</summary>
    public sealed class Poly
    {
        public readonly V3d[] v;
        public readonly PlaneD plane;
        public readonly int tag;
        /// <summary>Faz parte de uma superfície curva: a luz passa por cima das arestas sem as marcar.</summary>
        public readonly bool smooth;

        public Poly(V3d[] verts, int tag, bool smooth = false)
        {
            v = verts;
            this.smooth = smooth;
            this.tag = tag;
            // Newell: estável mesmo com vértices quase colineares.
            V3d n = default, c = default;
            for (int i = 0; i < v.Length; i++)
            {
                V3d a = v[i], b = v[(i + 1) % v.Length];
                n += new V3d((a.y - b.y) * (a.z + b.z), (a.z - b.z) * (a.x + b.x), (a.x - b.x) * (a.y + b.y));
                c += a;
            }
            plane = new PlaneD(n, c * (1.0 / v.Length));
        }

        public Poly(V3d[] verts, PlaneD plane, int tag, bool smooth = false) { v = verts; this.plane = plane; this.tag = tag; this.smooth = smooth; }

        public Poly Flipped()
        {
            var r = (V3d[])v.Clone();
            Array.Reverse(r);
            return new Poly(r, plane.Flipped, tag, smooth);
        }

        public double Area()
        {
            V3d s = default;
            for (int i = 1; i < v.Length - 1; i++) s += V3d.Cross(v[i] - v[0], v[i + 1] - v[0]);
            return s.Length * 0.5;
        }
    }

    /// <summary>Operações exatas sobre sólidos fechados feitos de polígonos convexos.</summary>
    public static class Solid
    {
        public const double Eps = 1e-6;

        enum Side { Coplanar, Front, Back, Spanning }

        static Side Classify(Poly p, in PlaneD plane)
        {
            bool f = false, b = false;
            foreach (var q in p.v)
            {
                double d = plane.Distance(q);
                if (d > Eps) f = true; else if (d < -Eps) b = true;
            }
            return f ? (b ? Side.Spanning : Side.Front) : (b ? Side.Back : Side.Coplanar);
        }

        /// <summary>Uma face em duas por um plano. Null do lado em que não fica nada.</summary>
        public static void Divide(Poly p, PlaneD plane, out Poly front, out Poly back)
        {
            var s = Classify(p, plane);
            (front, back) = (s == Side.Front ? p : null, s is Side.Back or Side.Coplanar ? p : null);
            if (s == Side.Spanning) SplitSpanning(p, plane, out front, out back);
        }

        static void SplitSpanning(Poly p, in PlaneD plane, out Poly front, out Poly back)
        {
            var f = new List<V3d>(p.v.Length + 1);
            var b = new List<V3d>(p.v.Length + 1);
            for (int i = 0; i < p.v.Length; i++)
            {
                V3d a = p.v[i], c = p.v[(i + 1) % p.v.Length];
                double da = plane.Distance(a), dc = plane.Distance(c);
                int sa = da > Eps ? 1 : da < -Eps ? -1 : 0;
                int sc = dc > Eps ? 1 : dc < -Eps ? -1 : 0;
                if (sa >= 0) f.Add(a);
                if (sa <= 0) b.Add(a);
                if (sa * sc < 0)
                {
                    V3d m = a + (c - a) * (da / (da - dc));
                    f.Add(m);
                    b.Add(m);
                }
            }
            front = f.Count >= 3 ? new Poly(f.ToArray(), p.plane, p.tag, p.smooth) : null;
            back = b.Count >= 3 ? new Poly(b.ToArray(), p.plane, p.tag, p.smooth) : null;
        }

        /// <summary>Árvore BSP de um sólido, usada para saber o que está dentro e fora.</summary>
        public sealed class Bsp
        {
            PlaneD plane;
            Bsp front, back;

            public static Bsp Build(List<Poly> polys)
            {
                if (polys.Count == 0) return null;
                var own = polys[polys.Count / 2];
                var node = new Bsp { plane = own.plane };
                Divide(polys, node.plane, false, out var f, out var b, own);
                // Forma grande com reentrâncias (um perfil torneado): parte-a primeiro em fatias direitas,
                // senão cada face cortava todas as outras.
                if (polys.Count > 24 && f.Count > 0 && Slice(polys, out var slice))
                {
                    node.plane = slice;
                    Divide(polys, slice, true, out f, out b);
                }
                node.front = Build(f);
                node.back = Build(b);
                return node;
            }

            /// <param name="keepCoplanar">O plano não é de nenhuma face: as que lá estiverem ficam do lado do material.</param>
            /// <param name="own">A face de onde sai o plano: está nele, mesmo que seja uma lasca e as contas digam que não. Sem isto, uma lasca partia-se para sempre.</param>
            static void Divide(List<Poly> polys, in PlaneD plane, bool keepCoplanar, out List<Poly> f, out List<Poly> b, Poly own = null)
            {
                f = new List<Poly>();
                b = new List<Poly>();
                foreach (var p in polys)
                {
                    if (p == own) continue;
                    switch (Classify(p, plane))
                    {
                        case Side.Front: f.Add(p); break;
                        case Side.Back: b.Add(p); break;
                        case Side.Coplanar:
                            if (keepCoplanar) (V3d.Dot(p.plane.n, plane.n) > 0 ? b : f).Add(p);
                            break;
                        case Side.Spanning:
                            SplitSpanning(p, plane, out var pf, out var pb);
                            if (pf != null) f.Add(pf);
                            if (pb != null) b.Add(pb);
                            break;
                    }
                }
            }

            /// <summary>Plano perpendicular a um eixo que melhor reparte as faces. Os dois lados têm sempre faces.</summary>
            static bool Slice(List<Poly> polys, out PlaneD slice)
            {
                slice = default;
                int best = (int)(polys.Count * 0.8f);
                bool found = false;
                var at = new double[polys.Count];
                for (int axis = 0; axis < 3; axis++)
                {
                    var n = new V3d(axis == 0 ? 1 : 0, axis == 1 ? 1 : 0, axis == 2 ? 1 : 0);
                    for (int i = 0; i < at.Length; i++) at[i] = V3d.Dot(n, polys[i].v[0]);
                    Array.Sort(at);
                    var plane = new PlaneD(n, n * at[at.Length / 2]);
                    int f = 0, b = 0;
                    foreach (var p in polys)
                    {
                        var s = Classify(p, plane);
                        if (s == Side.Coplanar) s = V3d.Dot(p.plane.n, n) > 0 ? Side.Back : Side.Front;
                        if (s != Side.Back) f++;
                        if (s != Side.Front) b++;
                    }
                    if (f == 0 || b == 0 || Math.Max(f, b) > best) continue;
                    best = Math.Max(f, b);
                    slice = plane;
                    found = true;
                }
                return found;
            }

            public const byte Outside = 0, Inside = 1, Surface = 2;

            /// <summary>Diz se o ponto está dentro, fora ou mesmo em cima da superfície.</summary>
            public byte Locate(V3d p)
            {
                double d = plane.Distance(p);
                byte f = d > -1e-5 ? (front != null ? front.Locate(p) : Outside) : Surface;
                if (d > 1e-5) return f;
                byte b = back != null ? back.Locate(p) : Inside;
                return d < -1e-5 || f == b ? b : Surface;
            }

            /// <summary>Guarda em <paramref name="kept"/> só a parte do polígono dentro do sólido.</summary>
            public void KeepInside(Poly p, List<Poly> kept)
            {
                var s = Classify(p, plane);
                if (s == Side.Coplanar) s = V3d.Dot(p.plane.n, plane.n) > 0 ? Side.Front : Side.Back;
                Poly f = s == Side.Front ? p : null, b = s == Side.Back ? p : null;
                if (s == Side.Spanning) SplitSpanning(p, plane, out f, out b);
                if (f != null && front != null) front.KeepInside(f, kept);
                if (b != null)
                {
                    if (back != null) back.KeepInside(b, kept);
                    else kept.Add(b);
                }
            }
        }

        /// <summary>Divide o sólido por um plano. Cada metade sai fechada, com a face do corte nova.</summary>
        public static void Split(List<Poly> solid, PlaneD plane, int capTag, out List<Poly> front, out List<Poly> back)
        {
            front = new List<Poly>();
            back = new List<Poly>();
            foreach (var p in solid)
            {
                switch (Classify(p, plane))
                {
                    case Side.Front: front.Add(p); break;
                    case Side.Back: back.Add(p); break;
                    case Side.Coplanar:
                        if (V3d.Dot(p.plane.n, plane.n) > 0) back.Add(p); else front.Add(p);
                        break;
                    default:
                        SplitSpanning(p, plane, out var f, out var b);
                        if (f != null) front.Add(f);
                        if (b != null) back.Add(b);
                        break;
                }
            }
            if (front.Count == 0 || back.Count == 0) return;

            // Corte rente a uma face virada ao contrário: a tampa ficaria duplicada. Desvia 0,02 mm.
            foreach (var p in solid)
                if (Classify(p, plane) == Side.Coplanar && V3d.Dot(p.plane.n, plane.n) < 0)
                {
                    Split(solid, new PlaneD(plane.n, plane.n * (plane.d - 2e-5)), capTag, out front, out back);
                    return;
                }

            Basis(plane.n
, out var u, out var w);
            V3d o = plane.n * plane.d;
            const double r = 20;
            var quad = new Poly(new[] { o - u * r - w * r, o + u * r - w * r, o + u * r + w * r, o - u * r + w * r }, capTag);
            if (V3d.Dot(quad.plane.n, plane.n) < 0) quad = quad.Flipped();
            var caps = new List<Poly>();
            Bsp.Build(solid).KeepInside(quad, caps);
            foreach (var c in caps)
            {
                back.Add(c);
                front.Add(c.Flipped());
            }
        }

        /// <summary>Retira de <paramref name="solid"/> um sólido convexo (furo, punção).</summary>
        public static List<Poly> SubtractConvex(List<Poly> solid, List<Poly> tool, int capTag)
        {
            var result = new List<Poly>();
            var outside = new List<Poly>();
            foreach (var p in solid)
            {
                outside.Clear();
                Poly rest = p;
                foreach (var t in tool)
                {
                    var s = Classify(rest, t.plane);
                    if (s == Side.Front || (s == Side.Coplanar && V3d.Dot(rest.plane.n, t.plane.n) > 0))
                    {
                        outside.Add(rest);
                        rest = null;
                        break;
                    }
                    if (s != Side.Spanning) continue;
                    SplitSpanning(rest, t.plane, out var f, out var b);
                    if (f != null) outside.Add(f);
                    rest = b;
                    if (rest == null) break;
                }
                // Sem nada lá dentro, o polígono fica inteiro em vez de partido em fragmentos.
                if (rest == null) result.Add(p); else result.AddRange(outside);
            }

            var bsp = Bsp.Build(solid);
            var walls = new List<Poly>();
            foreach (var t in tool) bsp.KeepInside(t, walls);
            Bounds(solid, out var low, out var high);
            Within(walls, low, high);
            foreach (var w in walls) result.Add(new Poly(w.Flipped().v, w.plane.Flipped, capTag, w.smooth));
            return result;
        }

        /// <summary>
        /// Retira de uma vez muitos sólidos convexos que se podem sobrepor (o caminho da fresa). Tirá-los um a um partia
        /// as faces deixadas pelos anteriores, e um círculo repetido chegava a milhares de fragmentos.
        /// </summary>
        public static List<Poly> SubtractMany(List<Poly> solid, List<List<Poly>> tools, int capTag)
        {
            if (tools.Count == 0) return solid;
            var boxes = tools.ConvertAll(t => { Bounds(t, out var a, out var b); return (a, b); });
            Bounds(solid, out var low, out var high);
            // Cada face é uma conta à parte: num caminho comprido fazem-se várias ao mesmo tempo, e juntam-se pela ordem de sempre.
            var result = new List<Poly>();
            void All(int n, Action<int, List<Poly>> one)
            {
                if (tools.Count < 24) { for (int i = 0; i < n; i++) one(i, result); return; }
                var each = new List<Poly>[n];
                System.Threading.Tasks.Parallel.For(0, n, i => one(i, each[i] = new List<Poly>()));
                foreach (var e in each) result.AddRange(e);
            }
            All(solid.Count, (n, to) =>
            {
                var p = solid[n];
                List<Poly> parts = new List<Poly> { p }, next = new List<Poly>();
                var box = BoxOf(p);
                for (int i = 0; i < tools.Count && parts.Count > 0; i++) if (Touch(box, boxes[i])) Outside(tools[i], true, ref parts, ref next, boxes[i]);
                AddWhole(p, parts, to);
            });
            // A superfície nova: as faces das ferramentas que ficam dentro da peça e fora de todas as outras ferramentas.
            var bsp = Bsp.Build(solid);
            All(tools.Count, (i, to) =>
            {
                if (!Touch(boxes[i], (low, high))) return;
                List<Poly> parts = new List<Poly>(), next = new List<Poly>(), kept = new List<Poly>();
                var near = new List<int>();
                for (int j = 0; j < tools.Count; j++) if (j != i && Touch(boxes[i], boxes[j])) near.Add(j);
                foreach (var t in tools[i])
                {
                    var box = BoxOf(t);
                    if (!Touch(box, (low, high))) continue;
                    parts.Clear();
                    parts.Add(t);
                    // Duas ferramentas com a mesma face: fica só a da primeira.
                    foreach (int j in near)
                    {
                        if (parts.Count == 0) break;
                        if (Touch(box, boxes[j])) Outside(tools[j], j < i, ref parts, ref next, boxes[j]);
                    }
                    foreach (var w in parts)
                    {
                        kept.Clear();
                        bsp.KeepInside(w, kept);
                        Within(kept, low, high);
                        int from = to.Count;
                        AddWhole(w, kept, to);
                        for (int k = from; k < to.Count; k++) to[k] = new Poly(to[k].Flipped().v, to[k].plane.Flipped, capTag, w.smooth);
                    }
                }
            });
            return result;
        }

        /// <summary>
        /// Corta o que sai da caixa da peça: nada de dentro dela lá pode chegar. Onde dois cortes quase se tocam ficam lascas que baralham
        /// a árvore, e uma face da ferramenta passava por estar dentro. A peça parecia mais alta do que era.
        /// </summary>
        static void Within(List<Poly> parts, V3d low, V3d high)
        {
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                var (a, b) = BoxOf(parts[i]);
                const double slack = 1e-5;
                if (a.x > low.x - slack && a.y > low.y - slack && a.z > low.z - slack && b.x < high.x + slack && b.y < high.y + slack && b.z < high.z + slack) continue;
                var p = parts[i];
                foreach (var (n, at) in new[] { (new V3d(1, 0, 0), high), (new V3d(0, 1, 0), high), (new V3d(0, 0, 1), high), (new V3d(-1, 0, 0), low), (new V3d(0, -1, 0), low), (new V3d(0, 0, -1), low) })
                {
                    if (p == null) break;
                    var plane = new PlaneD(n, at);
                    var s = Classify(p, plane);
                    if (s is Side.Front or Side.Coplanar) p = null; else if (s == Side.Spanning) SplitSpanning(p, plane, out _, out p);
                }
                if (p == null) parts.RemoveAt(i); else parts[i] = p;
            }
        }

        static (V3d a, V3d b) BoxOf(Poly p)
        {
            V3d a = p.v[0], b = a;
            foreach (var q in p.v)
            {
                a = new V3d(Math.Min(a.x, q.x), Math.Min(a.y, q.y), Math.Min(a.z, q.z));
                b = new V3d(Math.Max(b.x, q.x), Math.Max(b.y, q.y), Math.Max(b.z, q.z));
            }
            return (a, b);
        }

        static bool Touch((V3d a, V3d b) p, (V3d a, V3d b) q) =>
            p.a.x <= q.b.x + Eps && q.a.x <= p.b.x + Eps && p.a.y <= q.b.y + Eps && q.a.y <= p.b.y + Eps && p.a.z <= q.b.z + Eps && q.a.z <= p.b.z + Eps;

        /// <summary>
        /// Deixa em <paramref name="parts"/> só o que fica fora de um sólido convexo. Uma face encostada a ele, virada para o
        /// mesmo lado, sai se <paramref name="dropSame"/>; virada ao contrário sai sempre.
        /// </summary>
        /// <param name="room">A caixa da ferramenta: um pedaço longe dela fica como está, sem mais contas.</param>
        static void Outside(List<Poly> tool, bool dropSame, ref List<Poly> parts, ref List<Poly> next, (V3d a, V3d b)? room = null)
        {
            next.Clear();
            foreach (var p in parts)
            {
                if (room is (V3d, V3d) r && !Touch(BoxOf(p), r)) { next.Add(p); continue; }
                int from = next.Count;
                Poly rest = p;
                foreach (var t in tool)
                {
                    var s = Classify(rest, t.plane);
                    if (s == Side.Front || (s == Side.Coplanar && !dropSame && V3d.Dot(rest.plane.n, t.plane.n) > 0))
                    {
                        next.Add(rest);
                        rest = null;
                        break;
                    }
                    if (s != Side.Spanning) continue;
                    SplitSpanning(rest, t.plane, out var f, out var b);
                    if (f != null) next.Add(f);
                    rest = b;
                    if (rest == null) break;
                }
                // Não tinha nada lá dentro: fica inteiro.
                if (rest == null) { next.RemoveRange(from, next.Count - from); next.Add(p); }
            }
            (parts, next) = (next, parts);
        }

        /// <summary>
        /// Fica só com o que está dentro de um sólido feito de fatias convexas empilhadas (torno).
        /// <paramref name="walls"/> é a superfície de fora da pilha, sem as tampas entre fatias.
        /// </summary>
        public static List<Poly> IntersectStack(List<Poly> solid, List<List<Poly>> slices, List<Poly> walls)
        {
            var result = new List<Poly>();
            var parts = new List<Poly>();
            foreach (var p in solid)
            {
                parts.Clear();
                foreach (var slice in slices)
                {
                    var inside = ClipToConvex(p, slice);
                    if (inside != null) parts.Add(inside);
                }
                AddWhole(p, parts, result);
            }
            // As faces da ferramenta coincidentes com as da peça já vieram da peça.
            var bsp = Bsp.Build(solid);
            foreach (var w in walls)
            {
                parts.Clear();
                bsp.KeepInside(w, parts);
                AddWhole(w, parts, result);
            }
            return result;
        }

        static Poly ClipToConvex(Poly p, List<Poly> tool)
        {
            foreach (var t in tool)
            {
                var s = Classify(p, t.plane);
                if (s == Side.Front || (s == Side.Coplanar && V3d.Dot(p.plane.n, t.plane.n) < 0)) return null;
                if (s != Side.Spanning) continue;
                SplitSpanning(p, t.plane, out _, out p);
                if (p == null) return null;
            }
            return p;
        }

        /// <summary>Se os pedaços juntos são o polígono inteiro, guarda-o inteiro: menos faces e luz sem costuras.</summary>
        static void AddWhole(Poly whole, List<Poly> parts, List<Poly> result)
        {
            double area = 0;
            if (parts.Count > 1) foreach (var q in parts) area += q.Area();
            if (parts.Count > 1 && Math.Abs(area - whole.Area()) < 1e-7) result.Add(whole); else result.AddRange(parts);
        }

        public static void Basis(V3d n, out V3d u, out V3d w)
        {
            V3d a = Math.Abs(n.y) < 0.9 ? new V3d(0, 1, 0) : new V3d(1, 0, 0);
            u = V3d.Cross(a, n).Normalized;
            w = V3d.Cross(n, u);
        }

        public static double Volume(List<Poly> solid)
        {
            double v = 0;
            foreach (var p in solid)
                for (int i = 1; i < p.v.Length - 1; i++)
                    v += V3d.Dot(p.v[0], V3d.Cross(p.v[i], p.v[i + 1]));
            return v / 6;
        }

        public static void Bounds(List<Poly> solid, out V3d min, out V3d max)
        {
            double ax = 1e9, ay = 1e9, az = 1e9, bx = -1e9, by = -1e9, bz = -1e9;
            foreach (var p in solid)
                foreach (var q in p.v)
                {
                    ax = Math.Min(ax, q.x); ay = Math.Min(ay, q.y); az = Math.Min(az, q.z);
                    bx = Math.Max(bx, q.x); by = Math.Max(by, q.y); bz = Math.Max(bz, q.z);
                }
            min = new V3d(ax, ay, az);
            max = new V3d(bx, by, bz);
        }

        public static List<Poly> Map(List<Poly> solid, Func<V3d, V3d> f)
        {
            var r = new List<Poly>(solid.Count);
            foreach (var p in solid)
            {
                var q = new V3d[p.v.Length];
                for (int i = 0; i < q.Length; i++) q[i] = f(p.v[i]);
                var np = new Poly(q, p.tag, p.smooth);
                if (np.Area() > 1e-11) r.Add(np);
            }
            return r;
        }

        // ---------- Formas base ----------

        public static List<Poly> Box(double sx, double sy, double sz, int tag)
        {
            double x = sx / 2, y = sy / 2, z = sz / 2;
            return new List<Poly>
            {
                Quad(new V3d(-x, y, -z), new V3d(-x, y, z), new V3d(x, y, z), new V3d(x, y, -z), tag),
                Quad(new V3d(-x, -y, z), new V3d(-x, -y, -z), new V3d(x, -y, -z), new V3d(x, -y, z), tag),
                Quad(new V3d(-x, -y, -z), new V3d(-x, y, -z), new V3d(x, y, -z), new V3d(x, -y, -z), tag),
                Quad(new V3d(x, -y, z), new V3d(x, y, z), new V3d(-x, y, z), new V3d(-x, -y, z), tag),
                Quad(new V3d(x, -y, -z), new V3d(x, y, -z), new V3d(x, y, z), new V3d(x, -y, z), tag),
                Quad(new V3d(-x, -y, z), new V3d(-x, y, z), new V3d(-x, y, -z), new V3d(-x, -y, -z), tag),
            };
        }

        static Poly Quad(V3d a, V3d b, V3d c, V3d d, int tag) => Oriented(new[] { a, b, c, d }, default, tag);

        /// <summary>Cilindro de lados planos entre dois pontos.</summary>
        public static List<Poly> Cylinder(V3d a, V3d b, double radius, int sides, int tag)
        {
            V3d axis = b - a, mid = (a + b) * 0.5;
            double h = axis.Length * 0.5;
            var r = Revolve(axis, new[] { (radius, -h), (radius, h) }, sides, tag);
            return mid.Length < 1e-12 ? r : r.ConvertAll(p => new Poly(Array.ConvertAll(p.v, q => q + mid), p.tag, p.smooth));
        }

        /// <summary>Sólido de revolução à volta da origem. Cada anel é (raio, altura no eixo), de baixo para cima.</summary>
        public static List<Poly> Revolve(V3d axis, (double r, double h)[] rings, int sides, int tag)
        {
            V3d n = axis.Normalized;
            Basis(n, out var u, out var w);
            V3d At(int ring, int i)
            {
                double t = (i + 0.5) * 2 * Math.PI / sides, r = rings[ring].r;
                return n * rings[ring].h + u * (Math.Cos(t) * r) + w * (Math.Sin(t) * r);
            }
            V3d mid = n * ((rings[0].h + rings[rings.Length - 1].h) * 0.5);
            var res = new List<Poly>();
            for (int k = 0; k + 1 < rings.Length; k++)
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    V3d inside = n * ((rings[k].h + rings[k + 1].h) * 0.5);
                    // Um anel de raio zero é uma ponta: a face fica um triângulo.
                    var v = rings[k].r < Eps ? new[] { At(k, i), At(k + 1, j), At(k + 1, i) }
                        : rings[k + 1].r < Eps ? new[] { At(k, i), At(k, j), At(k + 1, i) }
                        : new[] { At(k, i), At(k, j), At(k + 1, j), At(k + 1, i) };
                    res.Add(Oriented(v, inside, tag, true));
                }
            foreach (int k in new[] { 0, rings.Length - 1 })
            {
                if (rings[k].r < Eps) continue;
                var cap = new V3d[sides];
                for (int i = 0; i < sides; i++) cap[i] = At(k, i);
                res.Add(Oriented(cap, mid, tag));
            }
            return res;
        }

        /// <summary>Recipiente de revolução à volta de Y, aberto em cima. O anel do topo tem de ser largo nos dois perfis.</summary>
        public static List<Poly> Cup((double r, double h)[] outer, (double r, double h)[] inner, int sides, int tag)
        {
            var axis = new V3d(0, 1, 0);
            // A última face de cada sólido é a tampa de cima: em vez das duas fica um aro.
            var res = Revolve(axis, outer, sides, tag);
            res.RemoveAt(res.Count - 1);
            var hole = Revolve(axis, inner, sides, tag);
            hole.RemoveAt(hole.Count - 1);
            foreach (var p in hole) res.Add(p.Flipped());
            Basis(axis, out var u, out var w);
            double top = outer[outer.Length - 1].h, a = outer[outer.Length - 1].r, b = inner[inner.Length - 1].r;
            V3d At(double r, int i)
            {
                double t = (i + 0.5) * 2 * Math.PI / sides;
                return axis * top + u * (Math.Cos(t) * r) + w * (Math.Sin(t) * r);
            }
            for (int i = 0; i < sides; i++)
                res.Add(Oriented(new[] { At(a, i), At(a, i + 1), At(b, i + 1), At(b, i) }, axis * (top - 1), tag));
            return res;
        }

        /// <summary>Garante que a face aponta para fora do centro de um sólido convexo.</summary>
        static Poly Oriented(V3d[] v, V3d center, int tag, bool smooth = false)
        {
            var p = new Poly(v, tag, smooth);
            return p.plane.Distance(center) > 0 ? p.Flipped() : p;
        }
    }
}
