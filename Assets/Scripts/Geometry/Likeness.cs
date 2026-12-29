using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Quanto duas peças têm em comum: o volume das duas juntas a dividir pelo que ocupam ao todo, na melhor das 24 orientações.
    /// Atravessa-as com linhas a prumo e mede ao certo o que cada linha apanha. Um milímetro a mais conta um milímetro, seja qual for o tamanho.
    /// </summary>
    static class Likeness
    {
        /// <summary>Linhas de cada lado.</summary>
        const int N = 80;

        /// <summary>Uma orientação: de que eixo vem cada um, e com que sinal.</summary>
        readonly struct Turn
        {
            public readonly int x, y, z, sx, sy, sz;
            public Turn(int[] p, int s) { (x, y, z) = (p[0], p[1], p[2]); (sx, sy, sz) = ((s & 1) != 0 ? -1 : 1, (s & 2) != 0 ? -1 : 1, (s & 4) != 0 ? -1 : 1); }
            static double Of(in V3d v, int k) => k == 0 ? v.x : k == 1 ? v.y : v.z;
            public V3d On(in V3d v) => new V3d(Of(v, x) * sx, Of(v, y) * sy, Of(v, z) * sz);
            public Vector3 Size(Vector3 s) => new Vector3(s[x], s[y], s[z]);
        }

        static readonly Turn[] turns = All();
        static Turn[] All()
        {
            var list = new List<Turn>();
            int[][] perms = { new[] { 0, 1, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 0, 2, 1 }, new[] { 2, 1, 0 }, new[] { 1, 0, 2 } };
            for (int p = 0; p < 6; p++)
                for (int s = 0; s < 8; s++)
                {
                    // Só rotações próprias: uma peça espelhada não é a mesma peça.
                    int flips = (s & 1) + (s >> 1 & 1) + (s >> 2 & 1);
                    if ((flips % 2 == 0) == (p < 3)) list.Add(new Turn(perms[p], s));
                }
            return list.ToArray();
        }

        /// <summary>Onde cada linha entra e sai de uma peça.</summary>
        sealed class Cuts
        {
            public readonly int[] head = new int[N * N];
            public int[] next = new int[4 * N * N];
            public double[] z = new double[4 * N * N];
            public sbyte[] step = new sbyte[4 * N * N];
            int count;

            public void Fill(PartShape s, in Turn t, double hx, double hy)
            {
                count = 0;
                Array.Fill(head, -1);
                var v = new V3d[16];
                foreach (var b in s.bodies)
                    foreach (var p in b.polys)
                    {
                        V3d n = t.On(p.plane.n);
                        if (Math.Abs(n.z) < 1e-9) continue;
                        int c = p.v.Length;
                        if (v.Length < c) v = new V3d[c * 2];
                        double x0 = double.MaxValue, x1 = double.MinValue, y0 = x0, y1 = x1, z0 = x0, z1 = x1;
                        for (int i = 0; i < c; i++)
                        {
                            V3d q = v[i] = t.On(p.v[i]);
                            x0 = Math.Min(x0, q.x); x1 = Math.Max(x1, q.x);
                            y0 = Math.Min(y0, q.y); y1 = Math.Max(y1, q.y);
                            z0 = Math.Min(z0, q.z); z1 = Math.Max(z1, q.z);
                        }
                        int i0 = Cell(x0, hx), i1 = Cell(x1, hx), j0 = Cell(y0, hy), j1 = Cell(y1, hy);
                        for (int i = i0; i <= i1; i++)
                            for (int j = j0; j <= j1; j++)
                            {
                                int at = i * N + j;
                                double x = ((i + Shift(at, 0.7548776662466927)) * 2 / N - 1) * hx, y = ((j + Shift(at, 0.5698402909980532)) * 2 / N - 1) * hy;
                                if (!Holds(v, c, x, y)) continue;
                                // Uma face quase a prumo dava alturas fora dela.
                                double h = v[0].z - (n.x * (x - v[0].x) + n.y * (y - v[0].y)) / n.z;
                                Add(at, Math.Min(z1, Math.Max(z0, h)), n.z < 0 ? (sbyte)1 : (sbyte)-1);
                            }
                    }
            }

            static int Cell(double x, double h) => Math.Min(N - 1, Math.Max(0, (int)((x / h + 1) * 0.5 * N)));

            /// <summary>As linhas não ficam em fila: assim uma face direita um pouco ao lado apanha só algumas, na medida certa.</summary>
            static double Shift(int at, double by) { double f = 0.5 + at * by; return f - Math.Floor(f); }

            static bool Holds(V3d[] v, int c, double x, double y)
            {
                bool inside = false;
                for (int i = 0, k = c - 1; i < c; k = i++)
                {
                    V3d a = v[i], b = v[k];
                    if (a.y > y == b.y > y) continue;
                    // A mesma aresta dá sempre a mesma conta, venha de que face vier.
                    if (a.y > b.y) (a, b) = (b, a);
                    if (x < a.x + (b.x - a.x) * ((y - a.y) / (b.y - a.y))) inside = !inside;
                }
                return inside;
            }

            void Add(int at, double h, sbyte s)
            {
                if (count == next.Length) { Array.Resize(ref next, count * 2); Array.Resize(ref z, count * 2); Array.Resize(ref step, count * 2); }
                (z[count], step[count], next[count]) = (h, s, head[at]);
                head[at] = count++;
            }
        }

        [ThreadStatic] static Cuts one, two;
        [ThreadStatic] static double[] high;
        [ThreadStatic] static int[] kind;

        /// <summary>O que a peça a, o que a peça b e o que as duas ocupam, em comprimento somado das linhas.</summary>
        static (double a, double b, double both) Sum(Cuts a, Cuts b)
        {
            high ??= new double[64];
            kind ??= new int[64];
            double va = 0, vb = 0, both = 0;
            for (int at = 0; at < N * N; at++)
            {
                int n = 0;
                void Take(Cuts c, int which)
                {
                    for (int i = c.head[at]; i >= 0; i = c.next[i])
                    {
                        if (n == high.Length) { Array.Resize(ref high, n * 2); Array.Resize(ref kind, n * 2); }
                        int k = n++;
                        for (; k > 0 && high[k - 1] > c.z[i]; k--) (high[k], kind[k]) = (high[k - 1], kind[k - 1]);
                        (high[k], kind[k]) = (c.z[i], which * c.step[i]);
                    }
                }
                Take(a, 1);
                Take(b, 2);
                int inA = 0, inB = 0;
                for (int i = 0; i < n; i++)
                {
                    if (i > 0)
                    {
                        double l = high[i] - high[i - 1];
                        if (inA > 0) va += l;
                        if (inB > 0) vb += l;
                        if (inA > 0 && inB > 0) both += l;
                    }
                    if (Math.Abs(kind[i]) == 1) inA += kind[i]; else inB += kind[i] / 2;
                }
            }
            return (va, vb, both);
        }

        static readonly ConditionalWeakTable<PartShape, ConditionalWeakTable<PartShape, StrongBox<float>>> known = new ConditionalWeakTable<PartShape, ConditionalWeakTable<PartShape, StrongBox<float>>>();

        /// <param name="over">Só interessa se passar disto. Se não passar, devolve isto mesmo, muito mais depressa.</param>
        public static float Of(PartShape a, PartShape b, float over = 0)
        {
            if (ReferenceEquals(a, b)) return 1;
            if (a.polys.Count == 0 || b.polys.Count == 0) return 0;
            var mine = known.GetOrCreateValue(a);
            if (mine.TryGetValue(b, out var had)) return had.Value;
            float q = Measure(a, b, over);
            return q > over || over <= 0 ? mine.GetValue(b, _ => new StrongBox<float>(q)).Value : over;
        }

        /// <summary>O mais que estas duas podiam ter em comum, só pelas medidas e pelo volume.</summary>
        public static float Most(PartShape a, PartShape b)
        {
            double va = Volume(a), vb = Volume(b), most = 0;
            foreach (var t in turns) most = Math.Max(most, Bound(a, t.Size(b.size), va, vb));
            return (float)most;
        }

        static double Bound(PartShape a, Vector3 s, double va, double vb)
        {
            double box = (double)Mathf.Min(a.size.x, s.x) * Mathf.Min(a.size.y, s.y) * Mathf.Min(a.size.z, s.z), both = Math.Min(box, Math.Min(va, vb));
            return both / Math.Max(1e-12, va + vb - both);
        }

        static float Measure(PartShape a, PartShape b, double over)
        {
            one ??= new Cuts();
            two ??= new Cuts();
            double va = Volume(a), vb = Volume(b), best = over;
            // Primeiro as orientações em que as caixas mais coincidem: quase sempre as outras já nem se medem.
            var order = new (double most, Turn turn)[turns.Length];
            for (int i = 0; i < turns.Length; i++)
                order[i] = (Bound(a, turns[i].Size(b.size), va, vb), turns[i]);
            Array.Sort(order, (p, q) => q.most.CompareTo(p.most));
            double hx = -1, hy = -1;
            foreach (var (most, turn) in order)
            {
                if (most + 0.01 <= best || best > 0.9999) break;
                Vector3 s = turn.Size(b.size);
                double x = Math.Max(a.size.x, s.x) * 0.5 + 1e-6, y = Math.Max(a.size.y, s.y) * 0.5 + 1e-6;
                if (x != hx || y != hy) one.Fill(a, turns[0], hx = x, hy = y);
                two.Fill(b, turn, x, y);
                var (la, lb, both) = Sum(one, two);
                if (la + lb - both > 0) best = Math.Max(best, both / (la + lb - both));
            }
            return (float)best;
        }

        /// <summary>Uma peça a meio de um corte ainda não tem o volume feito.</summary>
        static double Volume(PartShape s)
        {
            if (s.volume > 0) return s.volume;
            double v = 0;
            foreach (var b in s.bodies) v += Solid.Volume(b.polys);
            return v;
        }
    }
}
