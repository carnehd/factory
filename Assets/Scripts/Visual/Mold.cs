using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Modelos com pormenor de perto: chapa dobrada com curva, furos a sério, peças torneadas e fundidas. Uma malha por
    /// material. Ao contrário do Kit, as curvas ficam lisas, e as coordenadas da textura são em unidades do mundo.
    /// </summary>
    public sealed class Mold
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>(), place = new List<Vector2>();
        readonly List<Color> look = new List<Color>();
        readonly List<int> tr = new List<int>();
        Matrix4x4 m = Matrix4x4.identity;

        /// <summary>Larga as listas depois de a malha estar feita: num tapete são uns megabytes que já não servem.</summary>
        internal void Free()
        {
            (v.Capacity, n.Capacity, uv.Capacity, place.Capacity, look.Capacity, tr.Capacity) = (Drop(v), Drop(n), Drop(uv), Drop(place), Drop(look), Drop(tr));
            static int Drop<T>(List<T> l) { l.Clear(); return 0; }
        }

        /// <summary>
        /// Ao longe: o mesmo modelo sem parafusos, roscas nem arestas quebradas, e com menos lados nas curvas. Serve também
        /// para a sombra.
        /// </summary>
        internal static bool Rough;
        /// <summary>Com Rough: a versão do meio, também sem parafusos, mas com as curvas ainda redondas.</summary>
        internal static bool Halfway;

        /// <summary>Tira os pontos que quase não mudam a linha.</summary>
        static Vector2[] Thin(Vector2[] p, float off, bool closed)
        {
            if (p.Length < 5) return p;
            var keep = new bool[p.Length];
            void Cut(int a, int b)
            {
                int far = -1;
                float most = off;
                for (int i = a + 1; i < b; i++)
                {
                    Vector2 d = p[b] - p[a], q = p[i] - p[a];
                    float away = (q - d * Mathf.Clamp01(Vector2.Dot(q, d) / Mathf.Max(1e-9f, d.sqrMagnitude))).magnitude;
                    if (away > most) { most = away; far = i; }
                }
                if (far < 0) return;
                keep[far] = true;
                Cut(a, far);
                Cut(far, b);
            }
            int last = p.Length - 1;
            keep[0] = keep[last] = true;
            if (closed) { int mid = p.Length / 2; keep[mid] = true; keep[last] = false; Cut(0, mid); Cut(mid, last); }
            else Cut(0, last);
            var r = new List<Vector2>();
            for (int i = 0; i < p.Length; i++) if (keep[i]) r.Add(p[i]);
            return r.Count < 3 && closed ? p : r.ToArray();
        }

        /// <summary>Até este ângulo duas faces seguidas parecem uma só curva.</summary>
        const float Smooth = 0.72f;

        public int Triangles => tr.Count / 3;

        /// <summary>Sítio e eixos das peças seguintes. Pode ser um espelho: as faces viram-se sozinhas para fora.</summary>
        public Mold Axes(Vector3 o, Vector3 x, Vector3 y, Vector3 z)
        {
            m = new Matrix4x4(x, y, z, new Vector4(o.x, o.y, o.z, 1));
            return this;
        }

        public Mold Reset() { m = Matrix4x4.identity; return this; }

        Vector2 from;
        /// <summary>As faces seguintes mostram outro bocado da textura, para duas peças iguais não terem as mesmas manchas.</summary>
        public Mold Other(float x, float y) { from = new Vector2(x, y); return this; }

        internal int Put(Vector3 p, Vector3 normal, Vector2 at, float worn = 0) => Put(p, normal, at + from, at + from, worn);

        internal int Put(Vector3 p, Vector3 normal, Vector2 at, Vector2 map, float worn)
        {
            v.Add(m.MultiplyPoint3x4(p));
            n.Add(m.MultiplyVector(normal).normalized);
            place.Add(at);
            uv.Add(map);
            look.Add(new Color(worn, 0, 0));
            return v.Count - 1;
        }

        internal void Tri(int a, int b, int c)
        {
            Vector3 g = Vector3.Cross((v[b] - v[a]) * 100, (v[c] - v[a]) * 100);
            if (g.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(g, n[a] + n[b] + n[c]) < 0) (b, c) = (c, b);
            tr.Add(a); tr.Add(b); tr.Add(c);
        }

        internal void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

        /// <summary>
        /// Junta uma cópia de outro molde, neste sítio e com estes eixos. É muito mais rápido do que moldar tudo outra vez.
        /// shift anda com a textura, para ela continuar de uma cópia para a outra.
        /// </summary>
        public Mold Stamp(Mold o, Vector3 at, Vector3 x, Vector3 y, Vector3 z, Vector2 shift = default)
        {
            int start = v.Count, count = o.v.Count;
            void Room<T>(List<T> l, int more) { if (l.Capacity < l.Count + more) l.Capacity = Mathf.Max(l.Count + more, l.Capacity * 2); }
            Room(v, count);
            Room(n, count);
            Room(uv, count);
            Room(place, count);
            Room(look, count);
            Room(tr, o.tr.Count);
            bool still = shift == default;
            if (still)
            {
                uv.AddRange(o.uv);
                place.AddRange(o.place);
            }
            look.AddRange(o.look);
            for (int i = 0; i < count; i++)
            {
                Vector3 p = o.v[i], d = o.n[i];
                v.Add(new Vector3(at.x + x.x * p.x + y.x * p.y + z.x * p.z, at.y + x.y * p.x + y.y * p.y + z.y * p.z, at.z + x.z * p.x + y.z * p.y + z.z * p.z));
                n.Add(new Vector3(x.x * d.x + y.x * d.y + z.x * d.z, x.y * d.x + y.y * d.y + z.y * d.z, x.z * d.x + y.z * d.y + z.z * d.z));
                if (still) continue;
                uv.Add(o.uv[i] + shift);
                place.Add(o.place[i] + shift);
            }
            // Num espelho as faces trocam de lado.
            bool mirror = Vector3.Dot(Vector3.Cross(x, y), z) < 0;
            for (int i = 0; i < o.tr.Count; i += 3)
            {
                tr.Add(start + o.tr[i]);
                tr.Add(start + o.tr[i + (mirror ? 2 : 1)]);
                tr.Add(start + o.tr[i + (mirror ? 1 : 2)]);
            }
            return this;
        }

        /// <summary>Alarga o que já está moldado, para os dois lados de Z: o que fica nas bordas muda de sítio sem se deformar, e só o meio estica.</summary>
        internal Mold Widen(float more)
        {
            const float edge = 0.25f;
            for (int i = 0; i < v.Count; i++)
            {
                var p = v[i];
                p.z = Mathf.Abs(p.z) > edge ? p.z + Mathf.Sign(p.z) * more : p.z * (edge + more) / edge;
                v[i] = p;
            }
            return this;
        }

        // ---------- Contornos ----------

        /// <summary>Arredonda os cantos de uma linha aberta, como a chapa ao ser dobrada.</summary>
        public static List<Vector2> Bend(float radius, int steps, params Vector2[] p)
        {
            var l = new List<Vector2> { p[0] };
            for (int i = 1; i + 1 < p.Length; i++) Corner(l, p[i - 1], p[i], p[i + 1], radius, steps);
            l.Add(p[p.Length - 1]);
            return l;
        }

        /// <summary>O mesmo num contorno fechado, com um raio por canto.</summary>
        public static Vector2[] Round(int steps, params (float x, float y, float r)[] p)
        {
            var l = new List<Vector2>();
            for (int i = 0; i < p.Length; i++)
            {
                var (a, b, c) = (p[(i + p.Length - 1) % p.Length], p[i], p[(i + 1) % p.Length]);
                Corner(l, new Vector2(a.x, a.y), new Vector2(b.x, b.y), new Vector2(c.x, c.y), b.r, steps);
            }
            return l.ToArray();
        }

        public static Vector2[] Rect(float w, float h, float r, int steps = 3) =>
            Round(steps, (-w / 2, -h / 2, r), (w / 2, -h / 2, r), (w / 2, h / 2, r), (-w / 2, h / 2, r));

        public static Vector2[] Hex(float across, float turn)
        {
            var o = new Vector2[6];
            for (int i = 0; i < 6; i++)
            {
                float a = turn + i * Mathf.PI / 3;
                o[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (across / Mathf.Sqrt(3));
            }
            return o;
        }

        static void Corner(List<Vector2> l, Vector2 a, Vector2 b, Vector2 c, float r, int steps)
        {
            if (r <= 0) { l.Add(b); return; }
            Vector2 u = (a - b).normalized, w = (c - b).normalized;
            float half = Mathf.Acos(Mathf.Clamp(Vector2.Dot(u, w), -1, 1)) / 2, back = r / Mathf.Tan(half);
            Vector2 o = b + (u + w).normalized * (r / Mathf.Sin(half)), from = b + u * back - o, to = b + w * back - o;
            float turn = Vector2.SignedAngle(from, to) * Mathf.Deg2Rad;
            for (int i = 0; i <= steps; i++)
            {
                float k = turn * i / steps, cs = Mathf.Cos(k), sn = Mathf.Sin(k);
                l.Add(o + new Vector2(from.x * cs - from.y * sn, from.x * sn + from.y * cs));
            }
        }

        /// <summary>Dá espessura a uma linha aberta. O ponto i fica em frente ao último menos i.</summary>
        public static Vector2[] Thick(List<Vector2> line, float t)
        {
            int c = line.Count;
            var o = new Vector2[c * 2];
            for (int i = 0; i < c; i++)
            {
                Vector2 a = i > 0 ? (line[i] - line[i - 1]).normalized : (line[1] - line[0]).normalized;
                Vector2 b = i + 1 < c ? (line[i + 1] - line[i]).normalized : a;
                Vector2 mid = (a + b).normalized, side = new Vector2(-mid.y, mid.x) / Mathf.Max(0.5f, Vector2.Dot(mid, a));
                o[i] = line[i] + side * (t / 2);
                o[c * 2 - 1 - i] = line[i] - side * (t / 2);
            }
            return o;
        }

        /// <summary>Normais no princípio e no fim de cada lado de um contorno, juntas onde ele é uma curva.</summary>
        static (Vector2 from, Vector2 to)[] Normals(Vector2[] p, bool closed)
        {
            int c = p.Length, edges = closed ? c : c - 1;
            float area = 0;
            if (closed) for (int i = 0; i < c; i++) { var (a, b) = (p[i], p[(i + 1) % c]); area += a.x * b.y - b.x * a.y; }
            var flat = new Vector2[edges];
            for (int i = 0; i < edges; i++)
            {
                Vector2 e = (p[(i + 1) % c] - p[i]) * 100;
                flat[i] = (closed && area > 0 ? new Vector2(e.y, -e.x) : new Vector2(-e.y, e.x)).normalized;
            }
            var r = new (Vector2, Vector2)[edges];
            for (int i = 0; i < edges; i++)
            {
                Vector2 Join(int j)
                {
                    if (!closed && (j < 0 || j >= edges)) return flat[i];
                    var o = flat[(j + edges) % edges];
                    return Vector2.Dot(o, flat[i]) > Smooth ? (o + flat[i]).normalized : flat[i];
                }
                r[i] = (Join(i - 1), Join(i + 1));
            }
            return r;
        }

        // ---------- Formas ----------

        /// <summary>
        /// Perfil fechado (x para o lado, y para cima) levado ao longo de um percurso. Com cover, só as faces mais
        /// estreitas do que isso: as largas fazem-se à parte, com furos. worn é o gasto da tinta nas dobras e nos cortes.
        /// </summary>
        public Mold Sweep(Vector2[] profile, IReadOnlyList<(Vector3 p, Vector3 side, float s)> path, float cover = 99, float worn = 0)
        {
            var normals = Normals(profile, true);
            int c = profile.Length;
            float around = 0;
            for (int i = 0; i < c; i++)
            {
                Vector2 a = profile[i], b = profile[(i + 1) % c];
                float wide = (b - a).magnitude, rub = wide < 0.015f ? worn : 0;
                if (wide < cover)
                    for (int k = 0; k < path.Count; k++)
                    {
                        var (at, side, s) = path[k];
                        Vector3 P(Vector2 q) => at + side * q.x + Vector3.up * q.y;
                        Vector3 N(Vector2 q) => side * q.x + Vector3.up * q.y;
                        int x = Put(P(a), N(normals[i].from), new Vector2(s, around), rub);
                        Put(P(b), N(normals[i].to), new Vector2(s, around + wide), rub);
                        if (k > 0) Quad(x - 2, x, x + 1, x - 1);
                    }
                around += wide;
            }
            // Topos: a chapa vê-se de corte.
            foreach (int k in new[] { 0, path.Count - 1 })
            {
                var (at, side, _) = path[k];
                Vector3 outward = (path[k == 0 ? 0 : k].p - path[k == 0 ? 1 : k - 1].p).normalized;
                for (int i = 0; i + 1 < c / 2; i++)
                {
                    int x = -1;
                    foreach (int j in new[] { i, i + 1, c - 2 - i, c - 1 - i })
                    {
                        int q = Put(at + side * profile[j].x + Vector3.up * profile[j].y, outward, profile[j], worn);
                        if (x < 0) x = q;
                    }
                    Quad(x, x + 1, x + 2, x + 3);
                }
            }
            return this;
        }

        /// <summary>Chapa ou bloco: contorno em XY, de z0 a z1, com as arestas quebradas. O centro tem de ver o contorno todo.</summary>
        public Mold Plate(Vector2[] o, float z0, float z1, float bevel = 0, float worn = 0)
        {
            Vector2 mid = default;
            foreach (var p in o) mid += p / o.Length;
            return Fan(o, mid, z0, z1, bevel, worn);
        }

        /// <summary>O mesmo para um contorno com reentrâncias: mid é o ponto que o vê todo.</summary>
        public Mold Fan(Vector2[] o, Vector2 mid, float z0, float z1, float bevel = 0, float worn = 0)
        {
            if (Rough) { o = Thin(o, Halfway ? 0.0015f : 0.005f, true); bevel = 0; }
            var normals = Normals(o, true);
            int c = o.Length;
            var small = new Vector2[c];
            for (int i = 0; i < c; i++)
            {
                Vector2 a = normals[(i + c - 1) % c].to, b = normals[i].from, t = (a + b).normalized;
                small[i] = o[i] - t * (bevel / Mathf.Max(0.5f, Vector2.Dot(t, b)));
            }
            float around = 0;
            for (int i = 0; i < c; i++)
            {
                int j = (i + 1) % c;
                float wide = (o[j] - o[i]).magnitude;
                Vector3 a = normals[i].from, b = normals[i].to;
                int x = Put(new Vector3(o[i].x, o[i].y, z0 + bevel), a, new Vector2(around, z0));
                Put(new Vector3(o[j].x, o[j].y, z0 + bevel), b, new Vector2(around + wide, z0));
                Put(new Vector3(o[j].x, o[j].y, z1 - bevel), b, new Vector2(around + wide, z1));
                Put(new Vector3(o[i].x, o[i].y, z1 - bevel), a, new Vector2(around, z1));
                Quad(x, x + 1, x + 2, x + 3);
                foreach (int e in new[] { -1, 1 })
                {
                    float edge = e < 0 ? z0 : z1;
                    if (bevel > 0)
                    {
                        Vector3 slant = Vector3.forward * e;
                        x = Put(new Vector3(o[i].x, o[i].y, edge - e * bevel), (a + slant).normalized, new Vector2(around, edge), worn);
                        Put(new Vector3(o[j].x, o[j].y, edge - e * bevel), (b + slant).normalized, new Vector2(around + wide, edge), worn);
                        Put(new Vector3(small[j].x, small[j].y, edge), (b + slant).normalized, new Vector2(around + wide, edge + bevel), worn);
                        Put(new Vector3(small[i].x, small[i].y, edge), (a + slant).normalized, new Vector2(around, edge + bevel), worn);
                        Quad(x, x + 1, x + 2, x + 3);
                    }
                    x = Put(new Vector3(mid.x, mid.y, edge), Vector3.forward * e, mid);
                    Put(new Vector3(small[i].x, small[i].y, edge), Vector3.forward * e, small[i]);
                    Put(new Vector3(small[j].x, small[j].y, edge), Vector3.forward * e, small[j]);
                    Tri(x, x + 1, x + 2);
                }
                around += wide;
            }
            return this;
        }

        /// <summary>Peça torneada à volta de Z. Cada ponto dá o sítio no eixo e o raio, com z sempre a crescer.</summary>
        public Mold Turn(int sides, params (float z, float r)[] p)
        {
            var line = new Vector2[p.Length];
            for (int i = 0; i < p.Length; i++) line[i] = new Vector2(p[i].z, p[i].r);
            if (Rough) { line = Thin(line, Halfway ? 0.002f : 0.006f, false); sides = Halfway ? Mathf.Max(10, sides / 2) : Mathf.Max(6, sides / 4); }
            var normals = Normals(line, false);
            float along = 0;
            for (int i = 0; i + 1 < line.Length; i++)
            {
                float wide = (line[i + 1] - line[i]).magnitude, around = Mathf.Max(line[i].y, line[i + 1].y);
                for (int k = 0; k <= sides; k++)
                {
                    float a = k * Mathf.PI * 2 / sides, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                    Vector3 P(Vector2 q) => new Vector3(q.y * cs, q.y * sn, q.x);
                    int x = Put(P(line[i]), P(normals[i].from), new Vector2(a * around, along));
                    Put(P(line[i + 1]), P(normals[i].to), new Vector2(a * around, along + wide));
                    if (k > 0) Quad(x - 2, x, x + 1, x - 1);
                }
                along += wide;
            }
            return this;
        }

        /// <summary>
        /// Peça torneada em que a textura dá uma volta certa: u de cada ponto ao comprido, v à volta. Com a textura a correr em v,
        /// parece que a peça roda.
        /// </summary>
        public Mold Spun(int sides, params (float z, float r, float u)[] p)
        {
            var line = new Vector2[p.Length];
            for (int i = 0; i < p.Length; i++) line[i] = new Vector2(p[i].z, p[i].r);
            var normals = Normals(line, false);
            for (int i = 0; i + 1 < line.Length; i++)
                for (int k = 0; k <= sides; k++)
                {
                    float turn = k / (float)sides, a = turn * Mathf.PI * 2, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                    Vector3 P(Vector2 q) => new Vector3(q.y * cs, q.y * sn, q.x);
                    Vector2 u0 = new Vector2(p[i].u, turn), u1 = new Vector2(p[i + 1].u, turn);
                    int x = Put(P(line[i]), P(normals[i].from), u0, u0, 0);
                    Put(P(line[i + 1]), P(normals[i].to), u1, u1, 0);
                    if (k > 0) Quad(x - 2, x, x + 1, x - 1);
                }
            return this;
        }

        /// <summary>
        /// Peça fundida: uma casca lisa que passa por vários contornos, todos com o mesmo número de pontos. Cada um dá o
        /// sítio no eixo Z e o desvio em Y.
        /// </summary>
        public Mold Cast(params (float z, float shift, Vector2[] o)[] rings)
        {
            if (Rough && !Halfway && rings[0].o.Length > 14) rings = System.Array.ConvertAll(rings, r => (r.z, r.shift, System.Array.FindAll(r.o, q => System.Array.IndexOf(r.o, q) % 3 == 1)));
            int c = rings[0].o.Length;
            Vector3 P(int i, int j)
            {
                var (z, shift, o) = rings[Mathf.Clamp(i, 0, rings.Length - 1)];
                var q = o[(j + c) % c];
                return new Vector3(q.x, q.y + shift, z);
            }
            float along = 0;
            for (int i = 0; i < rings.Length; i++)
            {
                if (i > 0) along += (P(i, 0) - P(i - 1, 0)).magnitude;
                float around = 0;
                for (int j = 0; j <= c; j++)
                {
                    Vector3 p = P(i, j), g = Vector3.Cross((P(i, j + 1) - P(i, j - 1)) * 100, (P(i + 1, j) - P(i - 1, j)) * 100).normalized;
                    if (Vector3.Dot(g, p - new Vector3(0, rings[i].shift, p.z)) < 0) g = -g;
                    if (j > 0) around += (p - P(i, j - 1)).magnitude;
                    Put(p, g, new Vector2(around, along));
                    int x = v.Count - 1;
                    if (i > 0 && j > 0) Quad(x - c - 2, x - c - 1, x, x - 1);
                }
            }
            foreach (int i in new[] { 0, rings.Length - 1 })
            {
                Vector3 g = i == 0 ? Vector3.back : Vector3.forward;
                int x = Put(new Vector3(0, rings[i].shift, rings[i].z), g, Vector2.zero);
                for (int j = 0; j <= c; j++)
                {
                    Put(P(i, j), g, P(i, j));
                    if (j > 0) Tri(x, x + j, x + j + 1);
                }
            }
            return this;
        }

        /// <summary>
        /// Casca lisa por várias linhas com o mesmo número de pontos. outward diz para que lado é fora; com exact é mesmo a
        /// normal. Uma linha que acaba onde começou fica fechada. map dá o sítio na textura da cor.
        /// </summary>
        public Mold Loft(Vector3[][] rows, System.Func<Vector3, Vector3> outward, bool exact = false, System.Func<int, int, Vector2> map = null)
        {
            int c = rows[0].Length;
            bool closed = (rows[0][0] - rows[0][c - 1]).sqrMagnitude < 1e-10f && (rows[rows.Length - 1][0] - rows[rows.Length - 1][c - 1]).sqrMagnitude < 1e-10f;
            float along = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                var (low, high) = (rows[Mathf.Max(i - 1, 0)], rows[Mathf.Min(i + 1, rows.Length - 1)]);
                if (i > 0) along += (rows[i][0] - rows[i - 1][0]).magnitude;
                float around = 0;
                for (int j = 0; j < c; j++)
                {
                    Vector3 p = rows[i][j], g = outward(p);
                    if (j > 0) around += (p - rows[i][j - 1]).magnitude;
                    if (!exact)
                    {
                        Vector3 a = rows[i][j > 0 ? j - 1 : closed ? c - 2 : 0], b = rows[i][j < c - 1 ? j + 1 : closed ? 1 : c - 1];
                        Vector3 n = Vector3.Cross((b - a) * 100, (high[j] - low[j]) * 100);
                        if (n.sqrMagnitude > 1e-8f) g = Vector3.Dot(n, g) < 0 ? -n.normalized : n.normalized;
                    }
                    var at = new Vector2(around, along);
                    int x = Put(p, g.normalized, at, map != null ? map(i, j) : at, 0);
                    if (i > 0 && j > 0) Quad(x - c - 1, x - c, x, x - 1);
                }
            }
            return this;
        }

        /// <summary>Tubo rígido que passa por vários pontos, com os cotovelos em curva.</summary>
        public Mold Pipe(float r, float bend, params Vector3[] p)
        {
            var line = new List<(Vector3 at, Vector3 dir)>();
            for (int i = 0; i < p.Length; i++)
            {
                Vector3 u = i > 0 ? (p[i] - p[i - 1]).normalized : (p[1] - p[0]).normalized, w = i + 1 < p.Length ? (p[i + 1] - p[i]).normalized : u;
                float turn = Vector3.Angle(u, w) * Mathf.Deg2Rad;
                if (turn < 0.01f) { line.Add((p[i], u)); continue; }
                Vector3 from = p[i] - u * (bend * Mathf.Tan(turn / 2)), inner = (w - u * Vector3.Dot(u, w)).normalized;
                for (int k = 0; k <= 8; k++)
                {
                    float a = turn * k / 8, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                    line.Add((from + inner * (bend * (1 - cs)) + u * (bend * sn), u * cs + inner * sn));
                }
            }
            int sides = Rough ? Halfway ? 12 : 7 : 22;
            Vector3 side = Vector3.Cross(line[0].dir, Mathf.Abs(line[0].dir.y) > 0.8f ? Vector3.right : Vector3.up).normalized;
            float along = 0;
            for (int i = 0; i < line.Count; i++)
            {
                var (at, dir) = line[i];
                if (i > 0) along += (at - line[i - 1].at).magnitude;
                side = (side - dir * Vector3.Dot(side, dir)).normalized;
                Vector3 up = Vector3.Cross(dir, side);
                for (int j = 0; j <= sides; j++)
                {
                    float a = j * Mathf.PI * 2 / sides;
                    Vector3 d = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    int x = Put(at + d * r, d, new Vector2(a * r, along));
                    if (i > 0 && j > 0) Quad(x - sides - 2, x - sides - 1, x, x - 1);
                }
            }
            return this;
        }

        /// <summary>Roda de parafusos virados para +Z, à altura z.</summary>
        public Mold Bolts(int count, float radius, float z, float across, float from = 0)
        {
            if (Rough) return this;
            var keep = m;
            for (int i = 0; i < count; i++)
            {
                float a = from + i * Mathf.PI * 2 / count;
                m = keep * Matrix4x4.Translate(new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, z));
                Bolt(across, a * 2.3f + i);
            }
            m = keep;
            return this;
        }

        /// <summary>Autocolante no plano XY, com um bocado da textura.</summary>
        public Mold Label(Vector2 c, float w, float h, float z, Rect part)
        {
            int x = v.Count;
            foreach (var (a, b) in new[] { (0, 0), (1, 0), (1, 1), (0, 1) })
            {
                var q = new Vector2(c.x + (a - 0.5f) * w, c.y + (b - 0.5f) * h);
                Put(new Vector3(q.x, q.y, z), Vector3.forward, q, new Vector2(part.x + a * part.width, part.y + b * part.height), 0);
            }
            Quad(x, x + 1, x + 2, x + 3);
            return this;
        }

        /// <summary>Varão roscado ao longo de Z.</summary>
        public Mold Thread(float z0, float z1, float r, float pitch = 0.0034f)
        {
            if (Rough) return Turn(24, (z0, r), (z1, r));
            int turns = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / pitch));
            var p = new List<(float, float)> { (z0, 0) };
            for (int i = 0; i < turns; i++)
            {
                p.Add((Mathf.Lerp(z0, z1, i / (float)turns), r * 0.84f));
                p.Add((Mathf.Lerp(z0, z1, (i + 0.5f) / turns), r));
            }
            p.Add((z1, r * 0.8f));
            p.Add((z1, 0));
            return Turn(10, p.ToArray());
        }

        /// <summary>Parafuso sextavado com anilha, a sair do plano XY para +Z.</summary>
        public Mold Bolt(float across = 0.021f, float turn = 0.3f)
        {
            if (Rough) return this;
            Turn(16, (0, across * 0.78f), (0.0022f, across * 0.78f), (0.003f, across * 0.72f), (0.003f, 0));
            return Plate(Hex(across, turn), 0.003f, 0.003f + across * 0.5f, across * 0.07f, 1);
        }

        /// <summary>Porca à volta de Z.</summary>
        public Mold Nut(float z, float across, float height, float turn = 0.2f) => Plate(Hex(across, turn), z, z + height, across * 0.07f, 1);

        /// <summary>
        /// Face plana com furos compridos, de x0 a x1 e de y0 a y1. A face fica em z = 0 e os furos têm a fundura da chapa.
        /// </summary>
        public Mold Punched(float x0, float x1, float y0, float y1, float thick, List<Vector2> holes, float half, float r, int sides = 28)
        {
            float wide = half + r * 1.8f, tall = r * 1.8f;
            foreach (int face in new[] { 1, -1 })
            {
                float z = face > 0 ? 0 : -thick, at = x0;
                void Fill(float a, float b, float c, float d)
                {
                    if (b - a < 1e-5f || d - c < 1e-5f) return;
                    int x = -1;
                    foreach (var q in new[] { new Vector2(a, c), new Vector2(b, c), new Vector2(b, d), new Vector2(a, d) })
                    {
                        int i = Put(new Vector3(q.x, q.y, z), Vector3.forward * face, q);
                        if (x < 0) x = i;
                    }
                    Quad(x, x + 1, x + 2, x + 3);
                }
                foreach (var h in holes)
                {
                    Fill(at, h.x - wide, y0, y1);
                    Fill(h.x - wide, h.x + wide, y0, h.y - tall);
                    Fill(h.x - wide, h.x + wide, h.y + tall, y1);
                    Ring(h, wide, tall, half, r, z, face, thick, sides);
                    at = h.x + wide;
                }
                Fill(at, x1, y0, y1);
            }
            return this;
        }

        void Ring(Vector2 c, float wide, float tall, float half, float r, float z, int face, float thick, int sides)
        {
            var angles = new List<float>();
            for (int i = 0; i < sides; i++) angles.Add(i * Mathf.PI * 2 / sides + 0.01f);
            float corner = Mathf.Atan2(tall, wide);
            angles.AddRange(new[] { corner, Mathf.PI - corner, Mathf.PI + corner, Mathf.PI * 2 - corner });
            angles.Sort();
            angles.Add(angles[0] + Mathf.PI * 2);
            for (int i = 0; i < angles.Count; i++)
            {
                var d = new Vector2(Mathf.Cos(angles[i]), Mathf.Sin(angles[i]));
                float ax = Mathf.Abs(d.x), ay = Mathf.Abs(d.y);
                float flat = ay > 1e-5f ? r / ay : 99;
                float near = ax * flat <= half ? flat : ax * half + Mathf.Sqrt(Mathf.Max(0, ax * half * ax * half - half * half + r * r));
                Vector2 a = c + d * near, b = c + d * Mathf.Min(ax > 1e-5f ? wide / ax : 99, ay > 1e-5f ? tall / ay : 99);
                int x = Put(new Vector3(a.x, a.y, z), Vector3.forward * face, a);
                Put(new Vector3(b.x, b.y, z), Vector3.forward * face, b);
                if (face > 0)
                {
                    Put(new Vector3(a.x, a.y, 0), -d, a, 1);
                    Put(new Vector3(a.x, a.y, -thick), -d, a + Vector2.up * thick, 1);
                }
                int step = face > 0 ? 4 : 2;
                if (i == 0) continue;
                Quad(x - step, x, x + 1, x - step + 1);
                if (face > 0) Quad(x - step + 2, x + 2, x + 3, x - step + 3);
            }
        }

        public GameObject Show(string name, Transform parent, Material mat) => Kit.Show(name, parent, Mesh(name), mat);

        public Mesh Mesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, place);
            mesh.SetColors(look);
            mesh.SetTriangles(tr, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
