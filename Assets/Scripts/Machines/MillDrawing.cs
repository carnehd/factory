using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O caminho desenhado pelo jogador: uma ou mais linhas, com pontos em parte da face (-1 a 1 é de um lado ao outro).
    /// Cada ponto guarda em z se começa uma linha nova (1) ou continua a anterior (0). Uma linha que volta ao início é fechada.
    /// </summary>
    public static class MillDrawing
    {
        /// <summary>O máximo de um desenho que se corta uma vez. Repetido à volta leva menos, porque cada cópia se corta por inteiro.</summary>
        public const int MaxPoints = 256;
        /// <summary>Até aqui, o de sempre: qualquer desenho os pode ter, repetido as vezes que for.</summary>
        public const int Plain = 64;
        public static int Most(ToolStep s) => Mathf.Max(Plain, MaxPoints / Mill.Copies(s));
        /// <summary>Até onde se pode desenhar fora da peça, para a ponta entrar e sair dela.</summary>
        public const float Beyond = 1.25f;

        public sealed class Stroke { public List<Vector2> pts = new List<Vector2>(); public bool closed; }

        public static bool Starts(List<Vector3> pts, int i) => i == 0 || pts[i].z > 0.5f;

        /// <summary>Índices do primeiro e do último ponto da linha a que este pertence.</summary>
        public static (int first, int last) LineOf(List<Vector3> pts, int i)
        {
            int a = i, b = i;
            while (!Starts(pts, a)) a--;
            while (b + 1 < pts.Count && !Starts(pts, b + 1)) b++;
            return (a, b);
        }

        public static bool Closed(List<Vector3> pts, int first, int last) => last - first >= 3 && (Vector2)pts[first] == (Vector2)pts[last];

        /// <summary>
        /// Os desenhos de antes fechavam as linhas sozinhos numa caixa ou num recorte. Ao mexer num deles no ecrã de desenho, as linhas ficam
        /// fechadas de verdade, e a partir daí só corta o que o jogador fechar.
        /// </summary>
        public static void Shut(ToolStep s)
        {
            if (s.shut) return;
            s.shut = true;
            if (s.mill == MillMode.Rasgo) return;
            for (int i = 0; i < s.pts.Count;)
            {
                var (a, b) = LineOf(s.pts, i);
                if (b - a >= 2 && !Closed(s.pts, a, b)) s.pts.Insert(++b, new Vector3(s.pts[a].x, s.pts[a].y, 0));
                i = b + 1;
            }
        }

        /// <summary>As linhas em unidades da peça, já com as curvas. Uma caixa ou um recorte só cortam linhas fechadas.</summary>
        public static List<Stroke> Strokes(ToolStep s, Vector2 half)
        {
            var list = new List<Stroke>();
            var pts = s.pts;
            for (int i = 0; i < pts.Count;)
            {
                var (first, last) = LineOf(pts, i);
                i = last + 1;
                var l = new Stroke { closed = Closed(pts, first, last) };
                for (int k = first; k <= (l.closed ? last - 1 : last); k++)
                {
                    var q = Vector2.Scale(pts[k], half);
                    if (l.pts.Count == 0 || Vector2.Distance(l.pts[l.pts.Count - 1], q) > 2e-3f) l.pts.Add(q);
                }
                if (s.mill != MillMode.Rasgo && !s.shut) l.closed = true;
                if (l.closed && l.pts.Count > 1 && Vector2.Distance(l.pts[0], l.pts[l.pts.Count - 1]) <= 2e-3f) l.pts.RemoveAt(l.pts.Count - 1);
                if (l.pts.Count < 3) l.closed = false;
                // Uma caixa ou um recorte precisam de uma área.
                if (s.mill != MillMode.Rasgo && !l.closed) continue;
                if (s.curved && l.pts.Count > 2) l.pts = Bend(l.pts, l.closed, pts.Count > Plain ? 0 : Mathf.Clamp(160 / pts.Count, 2, 6));
                list.Add(l);
            }
            return list;
        }

        /// <summary>Curva que passa por todos os pontos.</summary>
        /// <param name="parts">Troços entre dois pontos. Com 0 depende de quanto a linha vira ali: um traço com muitos pontos não fica mais pesado do que precisa.</param>
        static List<Vector2> Bend(List<Vector2> p, bool closed, int parts)
        {
            var r = new List<Vector2>();
            int n = p.Count;
            Vector2 At(int i) => closed ? p[(i + n) % n] : i < 0 ? p[0] * 2 - p[1] : i >= n ? p[n - 1] * 2 - p[n - 2] : p[i];
            for (int i = 0; i < (closed ? n : n - 1); i++)
            {
                int cuts = parts > 0 ? parts : Mathf.Clamp(Mathf.CeilToInt(Vector2.Angle(At(i + 1) - At(i - 1), At(i + 2) - At(i)) / 18), 1, 3);
                for (int k = 0; k < cuts; k++)
                {
                    float t = k / (float)cuts;
                    Vector2 a = At(i - 1), b = At(i), c = At(i + 1), d = At(i + 2);
                    var q = 0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);
                    if (r.Count == 0 || Vector2.Distance(r[r.Count - 1], q) > 2e-3f) r.Add(q);
                }
            }
            if (!closed) r.Add(p[n - 1]);
            return r;
        }

        /// <summary>Quanto mais comprido o desenho, mais demora. Os caminhos feitos contam como 1.</summary>
        public static float Effort(ToolStep s)
        {
            if (s.path != MillPath.Desenho) return 1;
            float sum = 0;
            for (int i = 1; i < s.pts.Count; i++) sum += Vector2.Distance(s.pts[i - 1], s.pts[i]) * 0.5f;
            return Mathf.Clamp(sum / 1.5f, 0.6f, 5) * (s.mill == MillMode.Caixa ? 1.5f : 1);
        }

        /// <summary>
        /// Parte a face em trapézios: os que ficam dentro das linhas fechadas e os que ficam fora, até a <paramref name="far"/>.
        /// Onde duas linhas se sobrepõem conta como fora, por isso uma linha dentro de outra deixa uma ilha.
        /// </summary>
        public static void Areas(List<Stroke> strokes, float far, List<List<Vector2>> inside, List<List<Vector2>> outside)
        {
            var edges = new List<(Vector2 a, Vector2 b)>();
            var xs = new List<float> { -far, far };
            foreach (var l in strokes)
                for (int i = 0; i < l.pts.Count; i++)
                {
                    Vector2 a = l.pts[i], b = l.pts[(i + 1) % l.pts.Count];
                    edges.Add(a.x <= b.x ? (a, b) : (b, a));
                    xs.Add(a.x);
                }
            for (int i = 0; i < edges.Count; i++)
                for (int j = i + 1; j < edges.Count; j++)
                {
                    Vector2 p = edges[i].a, r = edges[i].b - p, q = edges[j].a, s = edges[j].b - q;
                    float d = r.x * s.y - r.y * s.x;
                    if (Mathf.Abs(d) < 1e-9f) continue;
                    float t = ((q.x - p.x) * s.y - (q.y - p.y) * s.x) / d, u = ((q.x - p.x) * r.y - (q.y - p.y) * r.x) / d;
                    if (t > 1e-4f && t < 1 - 1e-4f && u > 1e-4f && u < 1 - 1e-4f) xs.Add(p.x + r.x * t);
                }
            xs.Sort();
            for (int i = xs.Count - 1; i > 0; i--) if (xs[i] - xs[i - 1] < 1e-3f) xs.RemoveAt(i == xs.Count - 1 ? i - 1 : i);
            var cross = new List<(float a, float b)>();
            for (int i = 1; i < xs.Count; i++)
            {
                float x0 = xs[i - 1], x1 = xs[i], mid = (x0 + x1) * 0.5f;
                cross.Clear();
                foreach (var (a, b) in edges)
                {
                    if (a.x >= mid || b.x <= mid) continue;
                    float Y(float x) => Mathf.LerpUnclamped(a.y, b.y, (x - a.x) / (b.x - a.x));
                    cross.Add((Y(x0), Y(x1)));
                }
                cross.Sort((p, q) => (p.a + p.b).CompareTo(q.a + q.b));
                var low = (a: -far, b: -far);
                for (int k = 0; k <= cross.Count; k++)
                {
                    var high = k < cross.Count ? cross[k] : (far, far);
                    (k % 2 == 0 ? outside : inside)?.Add(Trapezium(x0, x1, low, high));
                    low = high;
                }
            }
            inside?.RemoveAll(t => t == null);
            outside?.RemoveAll(t => t == null);
        }

        static List<Vector2> Trapezium(float x0, float x1, (float a, float b) low, (float a, float b) high)
        {
            const float thin = 1e-3f;
            bool left = high.a - low.a > thin, right = high.b - low.b > thin;
            if (!left && !right) return null;
            var pts = new List<Vector2> { new Vector2(x0, low.a), new Vector2(x1, low.b) };
            if (right) pts.Add(new Vector2(x1, high.b));
            if (left) pts.Add(new Vector2(x0, high.a));
            return pts;
        }

        /// <summary>Tira pontos a um traço feito à mão, até ficarem no máximo <paramref name="most"/>.</summary>
        public static List<Vector2> Simplify(List<Vector2> ink, int most, float slack = 0.008f)
        {
            for (; ; slack *= 1.4f)
            {
                var keep = new bool[ink.Count];
                keep[0] = keep[ink.Count - 1] = true;
                Mark(ink, keep, 0, ink.Count - 1, slack);
                var r = new List<Vector2>();
                for (int i = 0; i < ink.Count; i++) if (keep[i]) r.Add(ink[i]);
                if (r.Count <= most || slack > 1) return r;
            }
        }

        static void Mark(List<Vector2> p, bool[] keep, int a, int b, float slack)
        {
            float worst = slack;
            int at = -1;
            for (int i = a + 1; i < b; i++)
            {
                Vector2 d = p[b] - p[a];
                float t = d.sqrMagnitude < 1e-9f ? 0 : Mathf.Clamp01(Vector2.Dot(p[i] - p[a], d) / d.sqrMagnitude), off = Vector2.Distance(p[i], p[a] + d * t);
                if (off > worst) (worst, at) = (off, i);
            }
            if (at < 0) return;
            keep[at] = true;
            Mark(p, keep, a, at, slack);
            Mark(p, keep, at, b, slack);
        }
    }
}
