using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Dobrar chapa na prensa do braço. Uma aba sobe à volta de uma linha e o resto fica deitado na mesa. A dobra gasta comprimento,
    /// porque é o meio da grossura que não estica. Uma curva mais apertada do que a grossura racha a chapa.
    /// No passo: yaw diz que lado sobe, depth o comprimento da aba, angle quanto ela sobe e tip o raio da curva por dentro, em unidades.
    /// </summary>
    public static class Bending
    {
        /// <summary>Raios das duas curvas, a grossura que a prensa ainda dobra, e o mínimo de chapa para cada lado da linha, para assentar no bloco.</summary>
        public const float Tight = 0.04f, Wide = 0.1f, Thickest = 0.13f, Rest = 0.12f;
        public const int Least = 5, Most = 85;
        const double Flat = 0.002;

        public static ToolStep Step() => new ToolStep { type = ToolType.Dobrar, yaw = 0, depth = 0.35f, angle = Most, tip = Wide };
        public static Vector3 Way(ToolStep s) => Quaternion.Euler(0, s.yaw, 0) * Vector3.right;
        static bool Metal(Substance m) => m is Substance.Ferro or Substance.Alumínio or Substance.Cobre;

        /// <summary>A dobra medida numa peça.</summary>
        public struct Fold
        {
            /// <summary>Para onde fica a aba, e ao comprido da linha.</summary>
            public Vector3 way, along;
            /// <summary>Onde começa a curva, a partir do meio da peça, a face de baixo, a grossura, o raio por dentro e o ângulo, em radianos.</summary>
            public double from, low, thick, inner, angle;
            /// <summary>Comprimento da linha de dobra.</summary>
            public float wide;
            public double Arc => (inner + thick / 2) * angle;
            public string no;
        }

        public static Fold Measure(PartShape p, ToolStep s)
        {
            var f = new Fold { way = Way(s), inner = s.tip, angle = Mathf.Clamp(s.angle, Least, Most) * Math.PI / 180 };
            f.along = Vector3.Cross(Vector3.up, f.way);
            if (p.bodies.Exists(b => !Metal(b.substance))) { f.no = $"só se dobra metal, e a peça é de {(p.bodies.Find(b => !Metal(b.substance)).substance).ToString().ToLower()}"; return f; }
            V3d way = new V3d(f.way), along = new V3d(f.along);
            double end = p.size.x * Math.Abs(way.x) / 2 + p.size.z * Math.Abs(way.z) / 2;
            f.from = end - s.depth;
            f.low = -p.size.y / 2;
            // A chapa por baixo da lâmina: o que há entre os dois lados do bloco.
            double high = double.MinValue, a = 1e9, b0 = -1e9, press = f.from + 0.01;
            void See(double x0, double x1, ref double top)
            {
                foreach (var q in p.polys)
                {
                    Solid.Divide(q, new PlaneD(way, way * x0), out var here, out _);
                    if (here == null) continue;
                    Solid.Divide(here, new PlaneD(way, way * x1), out _, out here);
                    if (here == null) continue;
                    foreach (var v in here.v) { top = Math.Max(top, v.y); double k = V3d.Dot(v, along); a = Math.Min(a, k); b0 = Math.Max(b0, k); }
                }
            }
            See(press - 0.02, press + 0.02, ref high);
            if (high < f.low) { f.no = "a linha de dobra não passa por cima da peça"; return f; }
            (f.thick, f.wide) = (high - f.low, (float)(b0 - a));
            if (f.thick > Thickest) { f.no = $"aqui a peça tem {Measures.Cm((float)f.thick)} de altura e a prensa só dobra chapa até {Measures.Cm(Thickest)}"; return f; }
            if (f.thick < 1e-3) { f.no = "aqui não há chapa para dobrar"; return f; }
            if (s.depth - f.Arc < 0.03 || s.depth < Rest) { f.no = $"a aba é curta de mais: com esta curva precisa de {Measures.Cm(Mathf.Ceil((float)Math.Max(Rest, f.Arc + 0.03) * 100) / 100)}"; return f; }
            if (end * 2 - s.depth < Rest) { f.no = $"do outro lado da linha têm de ficar pelo menos {Measures.Cm(Rest)} de chapa"; return f; }
            double arc = high;
            See(f.from, f.from + f.Arc, ref arc);
            if (arc > high + Flat) { f.no = "a curva apanha uma aba que já está dobrada"; return f; }
            // A prensa tem 16 cm de largo: uma aba já de pé tem de ficar fora dela.
            double body = high, half = 0.082 / PartItem.Scale, mid = f.from + f.Arc / 2;
            See(mid - half, mid + half, ref body);
            if (body > high + 0.02) f.no = "a prensa bate numa aba que já está de pé: afasta a linha dela";
            return f;
        }

        public static bool Cracks(Fold f) => f.no == null && f.inner < f.thick - Flat;
        /// <summary>A peça tem uma dobra rachada: não serve para nenhuma encomenda.</summary>
        public static bool Cracked(PartShape s) => s.polys.Exists(p => p.tag == FaceTag.Cracked);

        public static StepResult Apply(PartShape shape, ToolStep s)
        {
            var f = Measure(shape, s);
            if (f.no != null) return new StepResult { main = shape, missed = true };
            return new StepResult { main = new PartShape(Bend(shape, f, f.angle), out var c), mainCenter = c };
        }

        /// <summary>A chapa com a aba já nesta parte do ângulo. A base não sai do sítio.</summary>
        static List<SolidPart> Bend(PartShape shape, Fold f, double angle)
        {
            double middle = f.inner + f.thick / 2, arc = middle * angle, centre = f.low + f.thick + f.inner;
            int cuts = Math.Max(2, (int)Math.Ceiling(angle * 180 / Math.PI / 9));
            bool cracks = Cracks(f);
            V3d way = new V3d(f.way), up = new V3d(0, 1, 0);
            V3d Map(V3d v)
            {
                double s = V3d.Dot(v, way) - f.from;
                if (s <= 0) return v;
                double turn = Math.Min(s, arc) / middle, more = Math.Max(0, s - arc), r = centre - v.y;
                double to = r * Math.Sin(turn) + more * Math.Cos(turn), high = centre - r * Math.Cos(turn) + more * Math.Sin(turn);
                return v + way * (to - s) + up * (high - v.y);
            }
            return shape.bodies.ConvertAll(b =>
            {
                var made = new List<Poly>();
                void Put(Poly p, bool curve)
                {
                    var v = Array.ConvertAll(p.v, Map);
                    int tag = curve && cracks && p.plane.n.y < -0.7 ? FaceTag.Cracked : p.tag;
                    bool smooth = curve ? Math.Abs(p.plane.n.y) > 0.7 : p.smooth;
                    var whole = new Poly(v, tag, smooth);
                    if (!curve || Array.TrueForAll(v, q => Math.Abs(whole.plane.Distance(q)) < 1e-6)) { if (whole.Area() > 1e-11) made.Add(whole); return; }
                    // A parede de um furo, ao dobrar, torce-se: fica em triângulos.
                    for (int i = 1; i + 1 < v.Length; i++) { var t = new Poly(new[] { v[0], v[i], v[i + 1] }, tag, smooth); if (t.Area() > 1e-11) made.Add(t); }
                }
                foreach (var p in b.polys)
                {
                    var left = p;
                    for (int k = 0; k <= cuts && left != null; k++)
                    {
                        Solid.Divide(left, new PlaneD(way, way * (f.from + arc * k / cuts)), out var on, out var here);
                        if (here != null) Put(here, k > 0);
                        left = on;
                    }
                    if (left != null) Put(left, false);
                }
                return new SolidPart(made, b.substance, b.trunk);
            });
        }

        /// <summary>Porque é que não dobrou.</summary>
        public static string Why(PartShape p, ToolStep s) => Measure(p, s).no ?? "a peça já está como se pediu";
        public static string CrackText(Fold f) => $"a curva por dentro tem {Measures.Cm((float)f.inner)}, menos do que os {Measures.Cm((float)f.thick)} de grossura";

        // ---------- A dobrar, para se ver ----------

        /// <summary>Uma dobra a fazer-se: as formas por onde passa, feitas à medida que são precisas.</summary>
        public sealed class Show
        {
            public const int Cuts = 14;
            public readonly Fold fold;
            readonly PartShape shape;
            readonly PartShape[] made = new PartShape[Cuts + 1];
            long used;
            static long clock;
            static readonly Dictionary<(PartShape, string), Show> all = new Dictionary<(PartShape, string), Show>();

            Show(PartShape shape, ToolStep s) => (this.shape, fold) = (shape, Measure(shape, s));

            public static Show For(PartShape shape, ToolStep s)
            {
                var key = (shape, s.Key());
                if (!all.TryGetValue(key, out var w))
                {
                    if (all.Count >= 16)
                    {
                        (PartShape, string) oldest = default;
                        long at = long.MaxValue;
                        foreach (var kv in all) if (kv.Value.used < at) (oldest, at) = (kv.Key, kv.Value.used);
                        // Uma peça ainda pode estar a mostrar uma destas malhas: só se apagam as que ninguém pede há muito.
                        if (clock - at > 2000) { foreach (var p in all[oldest].made) p?.ReleaseMesh(); all.Remove(oldest); }
                    }
                    all[key] = w = new Show(shape, s);
                }
                w.used = ++clock;
                return w;
            }

            /// <summary>A peça com esta parte do ângulo, de 0 a 1, e a parte que ficou mesmo.</summary>
            public PartShape At(float k, out float real)
            {
                int i = Mathf.Clamp(Mathf.RoundToInt(k * Cuts), 0, Cuts);
                real = i / (float)Cuts;
                return i == 0 ? shape : made[i] ??= new PartShape(Bend(shape, fold, fold.angle * real));
            }
        }
    }
}
