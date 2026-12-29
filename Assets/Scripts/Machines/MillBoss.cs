using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Saliência: o contrário da caixa. Escava tudo o que fica fora do caminho e deixa a forma de pé.
    /// O que fica de pé é, ponto por ponto, o que a caixa com as mesmas medidas e a mesma ponta tirava: por isso uma entra na outra.
    /// </summary>
    public static partial class Mill
    {
        /// <summary>As linhas à volta das quais a ponta anda. A forma que fica de pé é isto, alargado à largura da ponta, como na caixa.</summary>
        static List<List<Vector2>> Cores(Frame f, ToolStep s)
        {
            if (s.path == MillPath.Desenho) return MillDrawing.Strokes(s, f.half).ConvertAll(l => l.pts);
            var l = new List<List<Vector2>>();
            if (s.path is not (MillPath.Retangulo or MillPath.Circulo)) return l;
            var h = Half(f, s);
            if (h.x < 0.005f || h.y < 0.005f) return l;
            float wide = Wide(s), x = Mathf.Max(0.002f, h.x - wide), y = Mathf.Max(0.002f, h.y - wide);
            l.Add(s.path == MillPath.Retangulo ? Corners(x, y) : Circle(x, 24));
            return l;
        }

        /// <summary>O que fica de pé, em polígonos convexos: os mesmos contornos da caixa.</summary>
        static List<List<Vector2>> Standing(PartShape shape, Frame f, ToolStep s)
        {
            var l = new List<List<Vector2>>();
            var core = Cores(f, s);
            if (core.Count == 0) return l;
            float wide = Wide(s);
            if (s.path == MillPath.Desenho)
            {
                foreach (var leg in Line(shape, f, s)) l.Add(leg.Outline(wide));
                MillDrawing.Areas(MillDrawing.Strokes(s, f.half), Far, l, null);
            }
            else l.Add(s.path == MillPath.Retangulo ? RoundRect(core[0][1].x, core[0][1].y, wide) : Circle(core[0][0].x + wide, 24));
            return l;
        }

        static void AddBoss(List<List<Poly>> list, PartShape shape, Frame f, ToolStep s, float bottom)
        {
            var keep = Standing(shape, f, s);
            if (keep.Count > 0) Prisms(list, Outside(keep), f, bottom);
        }

        /// <summary>A face fora destes polígonos convexos, que se podem sobrepor, partida em trapézios.</summary>
        static List<List<Vector2>> Outside(List<List<Vector2>> keep)
        {
            const float eps = 1e-4f;
            var edges = new List<(Vector2 a, Vector2 b, int of)>();
            var boxes = keep.ConvertAll(p =>
            {
                Vector2 lo = p[0], hi = p[0];
                foreach (var q in p) (lo, hi) = (Vector2.Min(lo, q), Vector2.Max(hi, q));
                return (lo, hi);
            });
            var turns = keep.ConvertAll(p => { float sum = 0; for (int i = 0; i < p.Count; i++) { Vector2 a = p[i], b = p[(i + 1) % p.Count]; sum += a.x * b.y - a.y * b.x; } return Mathf.Sign(sum); });
            for (int k = 0; k < keep.Count; k++)
                for (int i = 0; i < keep[k].Count; i++)
                {
                    Vector2 a = keep[k][i], b = keep[k][(i + 1) % keep[k].Count];
                    if (Mathf.Abs(a.x - b.x) > 1e-7f) edges.Add(a.x <= b.x ? (a, b, k) : (b, a, k));
                }
            // Só conta o que está na borda de tudo junto: o que se passa lá dentro não muda o que fica de fora.
            bool Buried(Vector2 q)
            {
                for (int k = 0; k < keep.Count; k++)
                {
                    var (lo, hi) = boxes[k];
                    if (q.x < lo.x + eps || q.x > hi.x - eps || q.y < lo.y + eps || q.y > hi.y - eps) continue;
                    var p = keep[k];
                    bool inside = true;
                    for (int i = 0; i < p.Count && inside; i++)
                    {
                        Vector2 a = p[i], d = p[(i + 1) % p.Count] - a;
                        float len = d.magnitude;
                        if (len > 1e-7f) inside = (d.x * (q.y - a.y) - d.y * (q.x - a.x)) * turns[k] > eps * len;
                    }
                    if (inside) return true;
                }
                return false;
            }
            var xs = new List<float> { -Far, Far };
            foreach (var p in keep) foreach (var q in p) if (!Buried(q)) xs.Add(q.x);
            for (int i = 0; i < edges.Count; i++)
                for (int j = i + 1; j < edges.Count; j++)
                {
                    var (a, b, k) = edges[i];
                    var (c, e, o) = edges[j];
                    if (k == o || c.x > b.x || e.x < a.x || Mathf.Min(c.y, e.y) > Mathf.Max(a.y, b.y) || Mathf.Max(c.y, e.y) < Mathf.Min(a.y, b.y)) continue;
                    Vector2 r = b - a, t = e - c;
                    float d = r.x * t.y - r.y * t.x;
                    if (Mathf.Abs(d) < 1e-9f) continue;
                    float u = ((c.x - a.x) * t.y - (c.y - a.y) * t.x) / d, v = ((c.x - a.x) * r.y - (c.y - a.y) * r.x) / d;
                    if (u > 1e-4f && u < 1 - 1e-4f && v > 1e-4f && v < 1 - 1e-4f && !Buried(a + r * u)) xs.Add(a.x + r.x * u);
                }
            xs.Sort();
            for (int i = xs.Count - 1; i > 0; i--) if (xs[i] - xs[i - 1] < 1e-3f) xs.RemoveAt(i == xs.Count - 1 ? i - 1 : i);

            var gone = new List<List<Vector2>>();
            var spans = new List<(float lo, float hi, (float a, float b) low, (float a, float b) high)>();
            var found = new (float mid, float a, float b)?[keep.Count, 2];
            for (int i = 1; i < xs.Count; i++)
            {
                float x0 = xs[i - 1], x1 = xs[i], mid = (x0 + x1) * 0.5f;
                Array.Clear(found, 0, found.Length);
                foreach (var (a, b, k) in edges)
                {
                    if (a.x >= mid || b.x <= mid) continue;
                    float Y(float x) => Mathf.LerpUnclamped(a.y, b.y, (x - a.x) / (b.x - a.x));
                    var y = (Y(mid), Y(x0), Y(x1));
                    if (found[k, 0] == null || y.Item1 < found[k, 0].Value.mid) found[k, 0] = y;
                    if (found[k, 1] == null || y.Item1 > found[k, 1].Value.mid) found[k, 1] = y;
                }
                spans.Clear();
                for (int k = 0; k < keep.Count; k++) if (found[k, 0] is var (lm, la, lb) && found[k, 1] is var (hm, ha, hb)) spans.Add((lm, hm, (la, lb), (ha, hb)));
                spans.Sort((p, q) => p.lo.CompareTo(q.lo));
                float top = -Far;
                (float a, float b) from = (-Far, -Far);
                void Gap((float a, float b) to)
                {
                    const float thin = 1e-3f;
                    bool left = to.a - from.a > thin, right = to.b - from.b > thin;
                    if (!left && !right) return;
                    var t = new List<Vector2> { new Vector2(x0, from.a), new Vector2(x1, from.b) };
                    if (right) t.Add(new Vector2(x1, to.b));
                    if (left) t.Add(new Vector2(x0, to.a));
                    gone.Add(t);
                }
                foreach (var p in spans)
                {
                    if (p.lo > top + eps) Gap(p.low);
                    if (p.hi > top) (top, from) = (p.hi, p.high);
                }
                Gap((Far, Far));
            }
            return gone;
        }

        /// <summary>A ponta varre a face toda à volta da forma, em linhas, e acaba a contorná-la.</summary>
        static void Clear(Route r, PartShape shape, Frame f, ToolStep s)
        {
            var core = Cores(f, s);
            if (core.Count == 0) return;
            // O centro da ponta nunca chega mais perto das linhas do que isto.
            float wide = Wide(s), d = wide * 2, step = Mathf.Max(0.01f, wide * 1.6f);
            Vector2 mid = new Vector2(-Vector3.Dot(f.c, f.u), -Vector3.Dot(f.c, f.w)), lo = mid - new Vector2(f.eu, f.ew), hi = mid + new Vector2(f.eu, f.ew);
            int rows = Mathf.Clamp(Mathf.CeilToInt((hi.y - lo.y) / step), 1, 60);
            var last = Vector2.positiveInfinity;
            void Go(Vector2 a, Vector2 b)
            {
                r.To(a, !r.Empty && Vector2.Distance(last, a) > step * 1.5f);
                r.To(last = b);
            }
            for (int i = 0; i < rows; i++)
            {
                float y = Mathf.Lerp(lo.y, hi.y, (i + 0.5f) / rows), x = lo.x;
                var free = new List<(float a, float b)>();
                foreach (var (a, b) in Blocked(core, d, y))
                {
                    if (a > x) free.Add((x, Mathf.Min(a, hi.x)));
                    x = Mathf.Max(x, b);
                    if (x >= hi.x) break;
                }
                if (x < hi.x) free.Add((x, hi.x));
                free.RemoveAll(q => q.b - q.a < 1e-3f);
                if (i % 2 == 1) { free.Reverse(); free = free.ConvertAll(q => (q.b, q.a)); }
                foreach (var (a, b) in free) Go(new Vector2(a, y), new Vector2(b, y));
            }

            bool Clean(Vector2 q)
            {
                if (q.x < lo.x - wide || q.x > hi.x + wide || q.y < lo.y - wide || q.y > hi.y + wide) return false;
                bool inside = false;
                foreach (var p in core)
                    for (int i = 0; i < p.Count; i++)
                    {
                        Vector2 a = p[i], b = p[(i + 1) % p.Count], v = b - a;
                        if (a.y > q.y != b.y > q.y && q.x < Mathf.Lerp(a.x, b.x, (q.y - a.y) / (b.y - a.y))) inside = !inside;
                        if (Vector2.Distance(q, a + v * Mathf.Clamp01(Vector2.Dot(q - a, v) / Mathf.Max(1e-9f, v.sqrMagnitude))) < d - 1e-3f) return false;
                    }
                return !inside;
            }
            // A volta de acabamento: cada lado afastado para fora, com um arco nos cantos, sem o que já entrava noutra parte da forma.
            foreach (var p in core)
                foreach (int side in new[] { 1, -1 })
                {
                    Vector2 from = default, to = default;
                    bool on = false;
                    void Flush() { if (on && Vector2.Distance(from, to) > 1e-4f) Go(from, to); on = false; }
                    void Along(Vector2 a, Vector2 b)
                    {
                        int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 0.02f));
                        for (int i = 0; i <= n; i++)
                        {
                            var q = Vector2.Lerp(a, b, i / (float)n);
                            if (!Clean(q)) Flush(); else if (on) to = q; else (from, to, on) = (q, q, true);
                        }
                        Flush();
                    }
                    int count = p.Count;
                    Vector2 Out(int i) { var v = (p[(i + 1) % count] - p[i % count]).normalized; return new Vector2(v.y, -v.x) * side; }
                    for (int k = 0; k < count; k++)
                    {
                        int i = side > 0 ? k : count - 1 - k, next = side > 0 ? (i + 1) % count : (i + count - 1) % count;
                        Vector2 a = p[i], b = p[(i + 1) % count], n = Out(i) * d, m = Out(next) * d;
                        if (side < 0) (a, b) = (b, a);
                        Along(a + n, b + n);
                        // Só do lado de fora do canto há um arco por fazer.
                        float turn = Vector2.SignedAngle(n, m);
                        if (Mathf.Abs(turn) < 0.5f || Vector2.Dot(m, b - a) < 0) continue;
                        int bits = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(turn) / 20));
                        for (int j = 0; j < bits; j++) Along(b + Spin(n, turn * j / bits), b + Spin(n, turn * (j + 1) / bits));
                    }
                }
        }

        static Vector2 Spin(Vector2 v, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        /// <summary>Nesta altura da face, onde é que o centro da ponta não pode estar, da esquerda para a direita.</summary>
        static List<(float a, float b)> Blocked(List<List<Vector2>> core, float d, float y)
        {
            var l = new List<(float a, float b)>();
            var xs = new List<float>();
            foreach (var p in core)
                for (int i = 0; i < p.Count; i++)
                {
                    Vector2 a = p[i], b = p[(i + 1) % p.Count], v = (b - a).normalized, n = new Vector2(v.y, -v.x) * d;
                    if (a.y > y != b.y > y) xs.Add(Mathf.Lerp(a.x, b.x, (y - a.y) / (b.y - a.y)));
                    float lo = float.MaxValue, hi = float.MinValue;
                    void Hit(float x) => (lo, hi) = (Mathf.Min(lo, x), Mathf.Max(hi, x));
                    void Ball(Vector2 c) { float h = d * d - (y - c.y) * (y - c.y); if (h > 0) { h = Mathf.Sqrt(h); Hit(c.x - h); Hit(c.x + h); } }
                    void Cross(Vector2 c, Vector2 e) { if (c.y > y != e.y > y) Hit(Mathf.Lerp(c.x, e.x, (y - c.y) / (e.y - c.y))); }
                    Ball(a);
                    Ball(b);
                    Cross(a + n, b + n);
                    Cross(a - n, b - n);
                    if (hi > lo) l.Add((lo, hi));
                }
            xs.Sort();
            for (int i = 0; i + 1 < xs.Count; i += 2) l.Add((xs[i], xs[i + 1]));
            l.Sort((p, q) => p.a.CompareTo(q.a));
            return l;
        }
    }
}
