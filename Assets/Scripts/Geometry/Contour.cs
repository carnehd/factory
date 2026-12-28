using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O contorno de uma peça vista de um dos seis lados, em metros e a contar do meio dela. É o que se pousa numa face para guiar um corte:
    /// o lado escolhido fica à superfície e o resto da peça para dentro.
    /// </summary>
    public sealed class Contour
    {
        /// <summary>Do meio da peça para fora, para o lado que fica à superfície, e os eixos do contorno: right × up = face.</summary>
        public readonly Vector3 face, right, up;
        public readonly Vector2 half;
        /// <summary>Quanto a peça entra para dentro da face.</summary>
        public readonly float deep;
        public readonly float area;
        /// <summary>Os troços do contorno, todos no mesmo sentido à volta.</summary>
        public readonly List<(Vector2 a, Vector2 b)> lines = new List<(Vector2, Vector2)>();
        /// <summary>As faces viradas para cá, espalmadas.</summary>
        public readonly List<Vector2[]> fill = new List<Vector2[]>();
        /// <summary>É a mesma peça com a mesma grossura de cima a baixo: um corte só, a seguir o contorno, faz a peça.</summary>
        public readonly float prism;

        public static void Axes(Vector3 n, out Vector3 right, out Vector3 up)
        {
            up = Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.forward;
            up = (up - n * Vector3.Dot(up, n)).normalized;
            right = Vector3.Cross(up, n);
        }

        public Contour(PartShape s, Vector3 face)
        {
            this.face = face;
            Axes(face, out right, out up);
            Vector3 e = s.size * 0.5f;
            float Along(Vector3 d) => Mathf.Abs(d.x) * e.x + Mathf.Abs(d.y) * e.y + Mathf.Abs(d.z) * e.z;
            half = new Vector2(Along(right), Along(up));
            deep = Along(face) * 2;

            // Os vértices que caem no mesmo sítio contam como um só, para as arestas de duas faces vizinhas se anularem.
            const float cell = 0.0004f;
            var points = new List<Vector2>();
            var found = new Dictionary<(int, int), int>();
            int Point(Vector2 p)
            {
                int x = Mathf.FloorToInt(p.x / cell), y = Mathf.FloorToInt(p.y / cell);
                for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++)
                    if (found.TryGetValue((x + i, y + j), out int k) && (points[k] - p).sqrMagnitude < cell * cell) return k;
                found[(x, y)] = points.Count;
                points.Add(p);
                return points.Count - 1;
            }
            var loops = new List<int[]>();
            foreach (var q in s.polys)
            {
                if (Vector3.Dot(q.plane.n.ToVector3().normalized, face) < 0.001f) continue;
                var flat = System.Array.ConvertAll(q.v, v => { var p = v.ToVector3(); return new Vector2(Vector3.Dot(p, right), Vector3.Dot(p, up)); });
                float twice = 0;
                for (int i = 0; i < flat.Length; i++) { Vector2 a = flat[i], b = flat[(i + 1) % flat.Length]; twice += a.x * b.y - b.x * a.y; }
                if (Mathf.Abs(twice) < 1e-7f) continue;
                area += twice * 0.5f;
                fill.Add(flat);
                loops.Add(System.Array.ConvertAll(flat, Point));
            }
            // Cada aresta conta para um lado; onde duas faces se encostam, uma desfaz a outra. O que sobra é o contorno.
            var count = new Dictionary<(int, int), int>();
            var on = new List<(float at, int k)>();
            var xs = points.ConvertAll(p => p.x).ToArray();
            var order = new int[xs.Length];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            System.Array.Sort(xs, order);
            foreach (var loop in loops)
                for (int i = 0; i < loop.Length; i++)
                {
                    int a = loop[i], b = loop[(i + 1) % loop.Length];
                    if (a == b) continue;
                    Vector2 from = points[a], way = points[b] - from;
                    float long2 = way.sqrMagnitude;
                    on.Clear();
                    // Uma aresta comprida parte-se nos vértices das vizinhas que lhe tocam. Só se veem os que estão entre as pontas dela.
                    float from2 = Mathf.Min(from.x, points[b].x) - cell, to2 = Mathf.Max(from.x, points[b].x) + cell;
                    int first = System.Array.BinarySearch(xs, from2);
                    for (int j = first < 0 ? ~first : first; j < xs.Length && xs[j] <= to2; j++)
                    {
                        int k = order[j];
                        if (k == a || k == b) continue;
                        Vector2 d = points[k] - from;
                        float t = Vector2.Dot(d, way) / long2;
                        if (t > 0 && t < 1 && (d - way * t).sqrMagnitude < cell * cell) on.Add((t, k));
                    }
                    on.Sort((x, y) => x.at.CompareTo(y.at));
                    int last = a;
                    foreach (var (_, k) in on) { Add(last, k); last = k; }
                    Add(last, b);
                }
            void Add(int a, int b)
            {
                if (a == b) return;
                if (a < b) { count.TryGetValue((a, b), out int n); count[(a, b)] = n + 1; }
                else { count.TryGetValue((b, a), out int n); count[(b, a)] = n - 1; }
            }
            var raw = new List<(Vector2 a, Vector2 b, int times)>();
            foreach (var c in count)
                if (c.Value != 0) raw.Add(c.Value > 0 ? (points[c.Key.Item1], points[c.Key.Item2], c.Value) : (points[c.Key.Item2], points[c.Key.Item1], -c.Value));
            Skin(raw);
            area = 0;
            foreach (var (a, b) in lines) area += (a.x * b.y - b.x * a.y) * 0.5f;
            prism = Mathf.Clamp01(s.volume / Mathf.Max(1e-6f, area * deep));
        }

        /// <summary>
        /// Uma peça com furos ou degraus tem faces umas atrás das outras, e as linhas das de trás não são contorno. Partem-se as linhas onde
        /// se cruzam e ficam só os troços que têm peça de um lado e nada do outro.
        /// </summary>
        void Skin(List<(Vector2 a, Vector2 b, int times)> raw)
        {
            int Wound(Vector2 p)
            {
                int w = 0;
                foreach (var (a, b, times) in raw)
                {
                    if (a.y <= p.y == b.y <= p.y) continue;
                    if (a.x + (p.y - a.y) / (b.y - a.y) * (b.x - a.x) > p.x) w += b.y > a.y ? times : -times;
                }
                return w;
            }
            var cuts = new List<float>();
            foreach (var (a, b, _) in raw)
            {
                Vector2 way = b - a;
                cuts.Clear();
                cuts.Add(0);
                cuts.Add(1);
                foreach (var (c, d, _) in raw)
                {
                    Vector2 other = d - c;
                    float cross = way.x * other.y - way.y * other.x;
                    if (Mathf.Abs(cross) < 1e-10f) continue;
                    float t = ((c.x - a.x) * other.y - (c.y - a.y) * other.x) / cross, u = ((c.x - a.x) * way.y - (c.y - a.y) * way.x) / cross;
                    if (t > 0.001f && t < 0.999f && u >= -0.001f && u <= 1.001f) cuts.Add(t);
                }
                cuts.Sort();
                Vector2 off = new Vector2(-way.y, way.x).normalized * 0.0003f;
                for (int i = 1; i < cuts.Count; i++)
                {
                    if (cuts[i] - cuts[i - 1] < 0.0005f) continue;
                    // Fora do meio, para não calhar em cima de outra linha.
                    Vector2 m = a + way * Mathf.Lerp(cuts[i - 1], cuts[i], 0.47f);
                    bool left = Wound(m + off) != 0, right = Wound(m - off) != 0;
                    if (left == right) continue;
                    Vector2 p = a + way * cuts[i - 1], q = a + way * cuts[i];
                    lines.Add(left ? (p, q) : (q, p));
                }
            }
        }

        List<(Vector2 a, Vector2 b)> corners;
        /// <summary>
        /// Para que lado engrossa a linha nas pontas de cada troço, de modo a o canto ficar em bico certo com o troço seguinte.
        /// Somado com metade da largura, dá a borda de fora; subtraído, a de dentro.
        /// </summary>
        public List<(Vector2 a, Vector2 b)> Corners
        {
            get
            {
                if (corners != null) return corners;
                corners = new List<(Vector2, Vector2)>();
                Vector2 Out(int i) { Vector2 d = (lines[i].b - lines[i].a).normalized; return new Vector2(d.y, -d.x); }
                Vector2 Join(Vector2 p, Vector2 n, int me, bool start)
                {
                    int other = -1;
                    float near = 0.0006f * 0.0006f;
                    for (int j = 0; j < lines.Count; j++)
                    {
                        if (j == me) continue;
                        float d = ((start ? lines[j].b : lines[j].a) - p).sqrMagnitude;
                        if (d < near) (near, other) = (d, j);
                    }
                    if (other < 0) return n;
                    Vector2 m = Out(other), sum = n + m;
                    float k = 1 + Vector2.Dot(n, m);
                    // Um bico muito fechado não se estica sem fim.
                    return k < 0.03f ? n : Vector2.ClampMagnitude(sum / k, 5);
                }
                for (int i = 0; i < lines.Count; i++) corners.Add((Join(lines[i].a, Out(i), i, true), Join(lines[i].b, Out(i), i, false)));
                return corners;
            }
        }

        /// <summary>Este ponto está dentro do contorno?</summary>
        public bool Inside(Vector2 p)
        {
            int wound = 0;
            foreach (var (a, b) in lines)
            {
                if (a.y <= p.y == b.y <= p.y) continue;
                float x = a.x + (p.y - a.y) / (b.y - a.y) * (b.x - a.x);
                if (x > p.x) wound += b.y > a.y ? 1 : -1;
            }
            return wound != 0;
        }

        /// <summary>Parte do retângulo à volta que o contorno enche.</summary>
        public float Full => area / Mathf.Max(1e-6f, half.x * half.y * 4);

        /// <summary>Com um quarto de volta ou meia, fica igual a outro?</summary>
        bool Same(Contour o)
        {
            if (Mathf.Abs(deep - o.deep) > 0.001f || Mathf.Abs(area - o.area) > 0.0005f) return false;
            for (int q = 0; q < 4; q++)
            {
                Vector2 Turn(Vector2 p) => q == 0 ? p : q == 1 ? new Vector2(-p.y, p.x) : q == 2 ? -p : new Vector2(p.y, -p.x);
                var size = q % 2 == 0 ? half : new Vector2(half.y, half.x);
                if ((size - o.half).sqrMagnitude > 1e-6f) continue;
                bool all = true;
                foreach (var (a, b) in lines)
                {
                    // O meio de cada troço, um nada para dentro e para fora, tem de cair do mesmo lado nos dois.
                    Vector2 m = (a + b) * 0.5f, n = new Vector2(a.y - b.y, b.x - a.x).normalized * 0.002f;
                    if (o.Inside(Turn(m + n)) == Inside(m + n) && o.Inside(Turn(m - n)) == Inside(m - n)) continue;
                    all = false;
                    break;
                }
                if (all) return true;
            }
            return false;
        }

        static readonly Dictionary<PartShape, List<Contour>> made = new Dictionary<PartShape, List<Contour>>();

        /// <summary>Os lados diferentes de uma peça. O primeiro é o que melhor a mostra: aquele de onde um corte a direito a faz.</summary>
        public static List<Contour> Of(PartShape s)
        {
            if (made.TryGetValue(s, out var all)) return all;
            if (made.Count > 60) made.Clear();
            all = new List<Contour>();
            foreach (var f in new[] { Vector3.up, Vector3.back, Vector3.right, Vector3.down, Vector3.forward, Vector3.left })
            {
                var o = new Contour(s, f);
                if (o.lines.Count > 2 && !all.Exists(x => x.Same(o))) all.Add(o);
            }
            // Primeiro as que se fazem com um corte, depois as que menos parecem um retângulo, depois as maiores.
            float Rank(Contour o) => Mathf.Round(o.prism * 20) * 100 - Mathf.Round(o.Full * 20) * 2 + o.area * 0.5f;
            all.Sort((a, b) => Rank(b).CompareTo(Rank(a)));
            return made[s] = all;
        }

        static readonly Dictionary<PartShape, Vector3[]> stuffed = new Dictionary<PartShape, Vector3[]>();

        /// <summary>Pontos espalhados por dentro de uma peça e logo abaixo da superfície: se todos cabem noutra, ela cabe.</summary>
        public static Vector3[] Stuff(PartShape s)
        {
            if (stuffed.TryGetValue(s, out var all)) return all;
            if (stuffed.Count > 60) stuffed.Clear();
            const float skin = 0.0015f;
            var points = new List<Vector3>();
            int every = Mathf.Max(1, s.polys.Count / 400);
            for (int i = 0; i < s.polys.Count; i += every)
            {
                var q = s.polys[i];
                Vector3 mid = Vector3.zero, n = q.plane.n.ToVector3().normalized;
                foreach (var v in q.v) mid += v.ToVector3() / q.v.Length;
                points.Add(mid - n * skin);
                foreach (var v in q.v) { var p = v.ToVector3(); points.Add(p + (mid - p).normalized * skin * 1.5f - n * skin); }
            }
            const int N = 9;
            for (int x = 0; x < N; x++) for (int y = 0; y < N; y++) for (int z = 0; z < N; z++)
            {
                var p = Vector3.Scale(s.size, new Vector3((x + 0.5f) / N - 0.5f, (y + 0.5f) / N - 0.5f, (z + 0.5f) / N - 0.5f));
                points.Add(p);
            }
            points.RemoveAll(p => s.Locate(new V3d(p)) != Solid.Bsp.Inside);
            return stuffed[s] = points.ToArray();
        }
    }
}
