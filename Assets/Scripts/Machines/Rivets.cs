using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Onde cabem os rebites numa junta: perto de uma beira, com as duas peças uma em cima da outra e finas, porque o C da rebitadora dá a volta
    /// por fora e encosta a bigorna por baixo. Medidas em unidades da peça, a partir do centro da peça 1.
    /// </summary>
    public sealed class Rivets
    {
        const float S = PartItem.Scale;
        /// <summary>O que o C deixa passar entre a bigorna e o punção recolhido, menos uma folga.</summary>
        public const float Most = 0.081f;
        /// <summary>Até onde o C entra a contar da beira, e o mínimo para o rebite não rasgar a chapa.</summary>
        const float Deep = (RealEnds.RivetThroat - 0.01f) / S, Least = 0.035f, Apart = 0.1f;

        /// <summary>Cimo da pilha em cada rebite, e por baixo.</summary>
        public readonly List<Vector3> at = new List<Vector3>();
        public readonly List<float> thick = new List<float>();
        /// <summary>Para que lado fica a beira, e quanto falta de cada rebite até lá.</summary>
        public Vector3 way;
        public readonly List<float> outside = new List<float>();
        /// <summary>Onde os pinos levantam a peça, na face de baixo.</summary>
        public readonly List<Vector3> pins = new List<Vector3>();
        /// <summary>A altura da face de baixo do conjunto.</summary>
        public float low;
        public string problem;

        static bool Solid1(PartShape s, Vector3 p) => s.Locate(new V3d(p)) == Solid.Bsp.Inside;

        public static Rivets Find(PartShape a, PartShape b, Vector3 bAt)
        {
            var r = new Rivets();
            bool In(Vector3 p) => Solid1(a, p) || Solid1(b, p - bAt);
            Vector3 lo = Vector3.Min(-a.size * 0.5f, bAt - b.size * 0.5f), hi = Vector3.Max(a.size * 0.5f, bAt + b.size * 0.5f);
            r.low = lo.y;
            float face = bAt.y - b.size.y * 0.5f, thinnest = float.MaxValue;

            // As duas encostadas neste sítio: devolve o cimo e a grossura da pilha.
            bool Stack(Vector3 p, out float top, out float high)
            {
                (top, high) = (0, 0);
                p.y = face - 0.003f;
                if (!Solid1(a, p)) return false;
                p.y = face + 0.003f;
                if (!Solid1(b, p - bAt)) return false;
                float up = face, down = face;
                for (; up < hi.y; up += 0.004f) { p.y = up + 0.004f; if (!In(p)) break; }
                for (; down > lo.y; down -= 0.004f) { p.y = down - 0.004f; if (!In(p)) break; }
                up = Mathf.Min(up, hi.y);
                down = Mathf.Max(down, lo.y);
                // Afina cada lado até ao décimo de milímetro.
                float Edge(float inside, float outside)
                {
                    for (int i = 0; i < 7; i++) { float m = (inside + outside) * 0.5f; p.y = m; if (In(p)) inside = m; else outside = m; }
                    return inside;
                }
                up = Edge(up, Mathf.Min(hi.y, up + 0.004f) + 1e-4f);
                down = Edge(down, Mathf.Max(lo.y, down - 0.004f) - 1e-4f);
                (top, high) = (up, up - down);
                return true;
            }

            // Nada no caminho da cabeça, por cima, nem da bigorna, por baixo, daqui até à beira.
            bool Free(Vector3 spot, float high, Vector3 e, Vector3 side, float away)
            {
                for (int i = 0; i <= 8; i++)
                    for (int j = -1; j <= 1; j++)
                    {
                        Vector3 over = spot + e * Mathf.Lerp(-0.055f / S, away, i / 8f) + side * (j * 0.05f / S);
                        for (int k = 0; k <= 7; k++) if (In(over + Vector3.up * Mathf.Lerp(0.004f, 0.5f, k / 7f))) return false;
                        Vector3 under = spot + e * Mathf.Lerp(-0.035f / S, away, i / 8f) + side * (j * 0.032f / S) + Vector3.down * high;
                        for (int k = 0; k <= 3; k++) if (In(under + Vector3.down * Mathf.Lerp(0.004f, 0.08f / S, k / 3f))) return false;
                    }
                return true;
            }

            float best = 0;
            foreach (var e in new[] { Vector3.back, Vector3.right, Vector3.left, Vector3.forward })
            {
                Vector3 side = new Vector3(e.z, 0, -e.x);
                float Far(Vector3 d) => Mathf.Max(Vector3.Dot(lo, d), Vector3.Dot(hi, d));
                float edge = Far(e), from = -Far(-side), to = Far(side);
                var all = new List<(Vector3 top, float high, float away, float t)>();
                const int N = 24;
                for (int i = 0; i <= N; i++)
                {
                    float t = Mathf.Lerp(from + Least, to - Least, i / (float)N), first = -1;
                    for (float d = 0.005f; d <= Deep; d += 0.01f)
                    {
                        var p = side * t + e * (edge - d);
                        if (!Stack(p, out float top, out float high)) { first = -1; continue; }
                        if (first < 0) first = d;
                        if (d - first < Least) continue;
                        thinnest = Mathf.Min(thinnest, high);
                        p.y = top;
                        if (high <= Most && Free(p, high, e, side, d)) all.Add((p, high, d, t));
                        break;
                    }
                }
                if (all.Count < 2) continue;
                float span = all[all.Count - 1].t - all[0].t;
                if (span < Apart || span <= best + 0.02f) continue;
                best = span;
                r.way = e;
                r.at.Clear(); r.thick.Clear(); r.outside.Clear();
                var mid = all[0];
                foreach (var c in all) if (Mathf.Abs(c.t - (all[0].t + span / 2)) < Mathf.Abs(mid.t - (all[0].t + span / 2))) mid = c;
                foreach (var c in span > 2 * Apart && mid.t - all[0].t > Apart * 0.8f && all[all.Count - 1].t - mid.t > Apart * 0.8f ? new[] { all[0], mid, all[all.Count - 1] } : new[] { all[0], all[all.Count - 1] })
                {
                    r.at.Add(c.top); r.thick.Add(c.high); r.outside.Add(c.away);
                }
            }
            if (r.at.Count == 0)
                r.problem = thinnest < float.MaxValue && thinnest > Most ? $"a rebitadora leva até {Most * 100:0} cm de grossura, e as duas juntas têm {thinnest * 100:0}. Corta-as mais finas."
                    : "a rebitadora não chega a uma beira onde as duas peças estejam uma em cima da outra.";
            else r.Prop(In, lo, hi);
            return r;
        }

        /// <summary>Os quatro pinos: debaixo da peça, o mais afastados que se possa e fora do caminho da bigorna.</summary>
        void Prop(System.Func<Vector3, bool> In, Vector3 lo, Vector3 hi)
        {
            Vector3 side = new Vector3(way.z, 0, -way.x), middle = (lo + hi) * 0.5f;
            var able = new List<Vector3>();
            for (int i = 0; i <= 12; i++)
                for (int j = 0; j <= 12; j++)
                {
                    var p = new Vector3(Mathf.Lerp(lo.x + 0.03f, hi.x - 0.03f, i / 12f), low + 0.004f, Mathf.Lerp(lo.z + 0.03f, hi.z - 0.03f, j / 12f));
                    if (!In(p)) continue;
                    bool clear = true;
                    for (int k = 0; k < at.Count && clear; k++) clear = Mathf.Abs(Vector3.Dot(p - at[k], side)) > 0.055f / S || Vector3.Dot(p - at[k], way) < -0.055f / S;
                    if (clear) able.Add(p);
                }
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                {
                    if (able.Count == 0) return;
                    var far = able[0];
                    float Score(Vector3 p) => (p.x - middle.x) * x + (p.z - middle.z) * z;
                    foreach (var p in able) if (Score(p) > Score(far)) far = p;
                    able.Remove(far);
                    far.y = low;
                    pins.Add(far);
                }
        }
    }
}
