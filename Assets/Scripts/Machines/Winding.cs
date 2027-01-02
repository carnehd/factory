using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Enrolar fio de cobre à volta de uma peça, que roda como no torno. O jogador escolhe a zona, a grossura do fio e as voltas. A peça
    /// tem de ser mais larga dos dois lados da zona, senão o fio escorrega, e as camadas não podem passar dessa altura.
    /// </summary>
    public static class Winding
    {
        public const int Least = 10, Most = 200;
        /// <summary>Grossura do fio, em unidades: fino, médio e grosso. O médio é o do modelo.</summary>
        public static readonly float[] Gauges = { 0.004f, 0.007f, 0.01f };
        public static readonly string[] Names = { "Fino", "Médio", "Grosso" };
        /// <summary>Metros de fio médio num rolo: dá para umas 20 bobinas. Do fino dá mais, do grosso menos.</summary>
        public const float Reel = 1000;
        /// <summary>As espiras encaixam umas nas outras: cada camada sobe um pouco menos do que a grossura do fio.</summary>
        const float Nest = 0.92f;
        const int Sides = 20, Slabs = 8;
        internal const float Shortest = 0.02f;

        public static float Gauge(ToolStep s) => Gauges[Mathf.Clamp(s.faces, 0, 2)];
        public static int Turns(ToolStep s) => Mathf.Clamp(s.count, Least, Most);

        /// <summary>Um passo novo para esta peça, já na zona entre os batentes.</summary>
        public static ToolStep Step(PartShape shape)
        {
            var s = new ToolStep { type = ToolType.Enrolar, axis = 1, faces = 1, count = 60, length = 0.2f };
            float best = -1;
            foreach (int a in new[] { 1, 0, 2 })
            {
                var t = s.Clone();
                t.axis = a;
                float deep = Between(shape, t);
                if (deep > best + 0.005f) (best, s) = (deep, t);
            }
            return s;
        }

        /// <summary>Põe a zona entre os batentes da peça, no eixo escolhido. Devolve a altura deles, ou zero se não os há.</summary>
        public static float Between(PartShape shape, ToolStep s)
        {
            const int n = 60;
            float half = shape.size[s.axis] * 0.5f, one = half * 2 / n, thin = float.MaxValue;
            var r = new float[n];
            for (int i = 0; i < n; i++)
            {
                r[i] = Widest(Section(shape, s.axis, -half + one * i + 1e-4f, -half + one * (i + 1) - 1e-4f));
                // As pontas não contam: o fio precisa de batentes dos dois lados.
                if (i > 0 && i < n - 1) thin = Mathf.Min(thin, r[i]);
            }
            (s.made, s.pos[s.axis], s.length) = (shape.size, 0.5f, half * 1.2f);
            float best = 0;
            for (int i = 1; i < n - 1; i++)
            {
                if (r[i] > thin + 0.004f) continue;
                int j = i;
                while (j + 1 < n && r[j + 1] <= thin + 0.012f) j++;
                float low = 0, high = 0;
                for (int k = 0; k < i; k++) low = Mathf.Max(low, r[k] - thin);
                for (int k = j + 1; k < n; k++) high = Mathf.Max(high, r[k] - thin);
                float deep = Mathf.Min(low, high), wide = (j - i + 1) * one;
                if (deep * wide > best)
                {
                    best = deep * wide;
                    (s.pos[s.axis], s.length) = ((i + j + 1) * 0.5f / n, wide);
                }
                i = j;
            }
            return best > 0 ? best / s.length : 0;
        }

        /// <summary>O fio de um passo numa peça: onde fica, quantas camadas faz, quanto gasta, e porque é que não se pode, se for o caso.</summary>
        public sealed class Fit
        {
            /// <summary>A zona ao longo do eixo, a contar do meio da peça.</summary>
            public float from, to;
            public int turns, perLayer, layers;
            public float gauge;
            /// <summary>Raio médio do miolo, altura do fio todo e altura dos batentes.</summary>
            public float radius, height, room;
            /// <summary>O raio do batente maior, para a ponta do braço não lhe bater.</summary>
            public float stop;
            public float metres, reels;
            public string why;
            /// <summary>Raio do miolo em cada troço e direção, e quanto cada camada afasta a superfície nessa direção.</summary>
            internal float[][] core, grow;
        }

        static readonly Dictionary<(PartShape, string), Fit> known = new Dictionary<(PartShape, string), Fit>();
        static readonly Dictionary<(PartShape, string), PartShape[]> halfway = new Dictionary<(PartShape, string), PartShape[]>();

        public static Fit Measure(PartShape shape, ToolStep s)
        {
            var key = (shape, s.Key());
            lock (known)
            {
                if (known.TryGetValue(key, out var f)) return f;
                if (known.Count > 400) known.Clear();
                return known[key] = Work(shape, s);
            }
        }

        public static string Why(PartShape shape, ToolStep s) => Measure(shape, s).why;

        static Fit Work(PartShape shape, ToolStep s)
        {
            int a = s.axis;
            float half = shape.size[a] * 0.5f, mid = Processor.ToolPoint(shape, s)[a];
            var f = new Fit { turns = Turns(s), gauge = Gauge(s), from = Mathf.Max(-half, mid - s.length / 2), to = Mathf.Min(half, mid + s.length / 2), perLayer = 1, layers = 1 };
            if (shape.Has(Substance.Areia)) { f.why = "a areia solta não se trabalha"; return f; }
            if (shape.Has(Substance.Vidro)) { f.why = "o fio apertado partia o vidro"; return f; }
            if (f.to - f.from < Shortest - 1e-4f) { f.why = "a zona do fio fica fora da peça"; return f; }
            f.perLayer = Mathf.Max(1, Mathf.FloorToInt((f.to - f.from) / f.gauge + 1e-3f));
            f.layers = (f.turns + f.perLayer - 1) / f.perLayer;
            f.height = f.layers * f.gauge * Nest;
            (f.core, f.grow) = (new float[Slabs][], new float[Slabs][]);
            float round = 0, slab = (f.to - f.from) / Slabs;
            for (int i = 0; i < Slabs; i++)
            {
                var hull = Section(shape, a, f.from + slab * i + 1e-4f, f.from + slab * (i + 1) - 1e-4f);
                if (!Rays(hull, out f.core[i], out f.grow[i])) { f.why = "o meio da peça não passa pelo eixo em que ela roda"; return f; }
                for (int k = 0; k < hull.Count; k++) round += (hull[(k + 1) % hull.Count] - hull[k]).magnitude / Slabs;
            }
            f.radius = round / (2 * Mathf.PI);
            f.metres = f.turns * (round + Mathf.PI * f.height);
            f.reels = f.metres * (f.gauge / Gauges[1]) * (f.gauge / Gauges[1]) / Reel;
            float Side(float p, float q, float[] core)
            {
                if (q - p < 0.002f) return 0;
                var hull = Section(shape, a, p, q);
                f.stop = Mathf.Max(f.stop, Widest(hull));
                float deep = 0;
                for (int i = 0; i < Sides; i++) deep = Mathf.Max(deep, Ray(hull, i, out _) - core[i]);
                return deep;
            }
            f.room = Mathf.Min(Side(-half, f.from - 1e-4f, f.core[0]), Side(f.to + 1e-4f, half, f.core[Slabs - 1]));
            string Cm(float v) => Measures.Cm(Mathf.Round(v * 1000) / 1000);
            if (f.room < f.gauge * 0.9f) f.why = "a peça não é mais larga dos dois lados da zona: sem batentes, o fio escorrega";
            else if (f.height > f.room + 1e-3f)
            {
                int fits = Mathf.FloorToInt((f.room + 1e-3f) / (f.gauge * Nest)) * f.perLayer;
                f.why = $"o fio transborda: {f.turns} voltas fazem {Cm(f.height)} de altura e os batentes têm {Cm(f.room)}." + (fits >= Least ? $" Nesta zona cabem {fits}" : " Usa fio mais fino ou uma zona maior");
            }
            else if (f.reels > 1) f.why = $"são precisos {f.metres:0} m de fio, mais do que um rolo tem";
            return f;
        }

        public static StepResult Apply(PartShape shape, ToolStep s)
        {
            var f = Measure(shape, s);
            if (f.why != null) return new StepResult { main = shape, missed = true };
            var main = new PartShape(new List<SolidPart>(shape.bodies) { new SolidPart(Coil(f, s.axis, f.turns), Substance.Cobre) }, out var c);
            return new StepResult { main = main, mainCenter = c };
        }

        const int Moments = 12;
        /// <summary>A peça com o fio já enrolado até aqui, de 0 a 1.</summary>
        internal static PartShape Now(PartShape shape, ToolStep s, float done)
        {
            var f = Measure(shape, s);
            int n = Mathf.Min(Moments - 1, Mathf.FloorToInt(done * Moments));
            if (f.why != null || n < 1) return shape;
            var key = (shape, s.Key());
            if (!halfway.TryGetValue(key, out var all))
            {
                if (halfway.Count > 40) halfway.Clear();
                halfway[key] = all = new PartShape[Moments];
            }
            return all[n] ??= new PartShape(new List<SolidPart>(shape.bodies) { new SolidPart(Coil(f, s.axis, Mathf.Max(1, f.turns * n / (float)Moments)), Substance.Cobre) });
        }

        /// <summary>Onde vai o fio depois destas voltas: a camada, a contar de 0, e o sítio ao longo da peça. As camadas vão e voltam.</summary>
        internal static (int layer, float at) Place(Fit f, float turns)
        {
            int layer = Mathf.Clamp(Mathf.FloorToInt(turns / f.perLayer), 0, f.layers - 1);
            float along = Mathf.Clamp01(turns / f.perLayer - layer);
            return (layer, Mathf.Lerp(f.from, f.to, (layer & 1) == 1 ? 1 - along : along));
        }

        // ---------- Forma ----------

        /// <summary>O fio enrolado: um tubo fechado à volta do miolo, com as espiras em relevo.</summary>
        static List<Poly> Coil(Fit f, int axis, float turns)
        {
            var (layer, at) = Place(f, turns);
            float step = f.gauge * Nest;
            bool back = (layer & 1) == 1;
            var bits = new List<(float a, float b, float high)>();
            void Bit(float a, float b, int layers) { if (layers > 0 && b - a > 0.0015f) bits.Add((a, b, layers * step)); }
            Bit(f.from, at, back ? layer : layer + 1);
            Bit(at, f.to, back ? layer + 1 : layer);
            if (bits.Count == 0) bits.Add((f.from, Mathf.Min(f.to, f.from + 0.002f), step));
            int ridges = Mathf.Clamp(f.perLayer, 1, 24);
            // Dá a volta ao perfil: por fora de uma ponta à outra, e por dentro de volta.
            var ring = new List<(float z, float high, bool flat)>();
            foreach (var (a, b, high) in bits)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(ridges * (b - a) / (f.to - f.from)));
                ring.Add((a, high - f.gauge * 0.35f, true));
                for (int i = 0; i < n; i++)
                {
                    ring.Add((Mathf.Lerp(a, b, (i + 0.5f) / n), high, false));
                    ring.Add((Mathf.Lerp(a, b, (i + 1f) / n), high - f.gauge * 0.35f, false));
                }
            }
            float first = bits[0].a, last = bits[bits.Count - 1].b;
            for (int i = Slabs; i >= 0; i--) ring.Add((Mathf.Lerp(first, last, i / (float)Slabs), 0, i == Slabs));
            V3d At(int k, int i)
            {
                float z = ring[k].z, x = Mathf.Clamp((z - f.from) / (f.to - f.from) * Slabs - 0.5f, 0, Slabs - 1);
                int p = Mathf.Min((int)x, Slabs - 1), q = Mathf.Min(p + 1, Slabs - 1);
                float r = Mathf.Lerp(f.core[p][i], f.core[q][i], x - p) + ring[k].high * Mathf.Lerp(f.grow[p][i], f.grow[q][i], x - p), t = i * 2 * Mathf.PI / Sides;
                var v = Vector3.zero;
                v[axis] = z;
                v[(axis + 1) % 3] = Mathf.Cos(t) * r;
                v[(axis + 2) % 3] = Mathf.Sin(t) * r;
                return new V3d(v);
            }
            var polys = new List<Poly>();
            for (int k = 0; k < ring.Count; k++)
            {
                int next = (k + 1) % ring.Count;
                bool flat = ring[next].flat;
                for (int i = 0; i < Sides; i++)
                {
                    int j = (i + 1) % Sides;
                    V3d a = At(k, i), b = At(k, j), c = At(next, j), d = At(next, i);
                    polys.Add(new Poly(new[] { a, b, c }, FaceTag.Raw, !flat));
                    polys.Add(new Poly(new[] { a, c, d }, FaceTag.Raw, !flat));
                }
            }
            return Solid.Volume(polys) < 0 ? polys.ConvertAll(p => p.Flipped()) : polys;
        }

        /// <summary>O contorno por onde o fio passa: o que a peça tem entre dois sítios do eixo, visto de ponta, sem reentrâncias.</summary>
        static List<Vector2> Section(PartShape shape, int axis, float from, float to)
        {
            int u = (axis + 1) % 3, w = (axis + 2) % 3;
            var pts = new List<Vector2>();
            foreach (var poly in shape.polys)
                for (int i = 0; i < poly.v.Length; i++)
                {
                    Vector3 a = poly.v[i].ToVector3(), b = poly.v[(i + 1) % poly.v.Length].ToVector3();
                    float p = a[axis], q = b[axis];
                    if (Mathf.Max(p, q) < from || Mathf.Min(p, q) > to) continue;
                    float d = q - p, s = 0, e = 1;
                    if (Mathf.Abs(d) > 1e-6f)
                    {
                        float x = (from - p) / d, y = (to - p) / d;
                        (s, e) = (Mathf.Clamp01(Mathf.Min(x, y)), Mathf.Clamp01(Mathf.Max(x, y)));
                    }
                    foreach (float t in new[] { s, e }) { var v = Vector3.Lerp(a, b, t); pts.Add(new Vector2(v[u], v[w])); }
                }
            pts.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var hull = new List<Vector2>();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = hull.Count;
                foreach (var p in pts)
                {
                    while (hull.Count >= start + 2 && Cross(hull[hull.Count - 1] - hull[hull.Count - 2], p - hull[hull.Count - 1]) <= 1e-9f) hull.RemoveAt(hull.Count - 1);
                    hull.Add(p);
                }
                if (hull.Count > 0) hull.RemoveAt(hull.Count - 1);
                pts.Reverse();
            }
            return hull;
        }
        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        static float Widest(List<Vector2> hull) { float r = 0; foreach (var p in hull) r = Mathf.Max(r, p.magnitude); return r; }

        /// <summary>A que distância do eixo está o contorno na direção i, e a inclinação dele aí. Zero se o eixo fica de fora.</summary>
        static float Ray(List<Vector2> hull, int i, out float lean)
        {
            float t = i * 2 * Mathf.PI / Sides, best = float.MaxValue;
            var d = new Vector2(Mathf.Cos(t), Mathf.Sin(t));
            lean = 1;
            for (int k = 0; k < hull.Count; k++)
            {
                Vector2 a = hull[k], e = hull[(k + 1) % hull.Count] - a;
                if (e.sqrMagnitude < 1e-10f) continue;
                var n = new Vector2(e.y, -e.x).normalized;
                float far = Vector2.Dot(n, a), c = Vector2.Dot(n, d);
                if (far < 0.004f) return 0;
                if (c < 1e-4f || far / c >= best) continue;
                (best, lean) = (far / c, Mathf.Min(1.25f, 1 / c));
            }
            return hull.Count < 3 ? 0 : best;
        }

        static bool Rays(List<Vector2> hull, out float[] r, out float[] lean)
        {
            (r, lean) = (new float[Sides], new float[Sides]);
            for (int i = 0; i < Sides; i++) if ((r[i] = Ray(hull, i, out lean[i])) <= 0) return false;
            return true;
        }
    }
}
