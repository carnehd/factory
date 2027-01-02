using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;
using static Factory.RealLift;
using static Factory.RealLine;

namespace Factory
{
    /// <summary>O molde do forno de plástico feito à medida da peça do jogador. O resto do modelo está em RealInject.cs, tal como o Miguel o fez.</summary>
    public static partial class RealInject
    {
        /// <summary>Uma cavidade: o tamanho dela em metros, a grossura da parede (0 é uma peça cheia) e, nas redondas, o raio da boca ao fundo.</summary>
        internal struct Hole
        {
            public float wide, high, deep, wall;
            public bool round;
            /// <summary>O raio de fora, da boca (0) ao fundo (1). Só nas redondas.</summary>
            public System.Func<float, float> radius;
        }

        /// <summary>O meio de cada cavidade, ao longo do tapete.</summary>
        internal static float[] Rows(int n) => System.Array.ConvertAll(Cavities(n), c => c.z);

        /// <summary>O bloco à volta dos buracos, de x0 a x1. Nos redondos, os cantos enchem-se até ao círculo.</summary>
        static void Around(On k, string m, int n, in Hole h, float x0, float x1, float inset, float outer = 0)
        {
            var rows = Rows(n);
            float high = h.high - 2 * inset, wide = h.wide - 2 * inset, y0 = Floor + inset, y1 = y0 + high, mid = (x0 + x1) / 2, len = x1 - x0, hz = MouldZ - outer;
            Box(k, m, V(mid, (Low + outer + y0) / 2, 0), len, y0 - Low - outer, 2 * hz, 0.002f, 1);
            Box(k, m, V(mid, (y1 + MouldTop - outer) / 2, 0), len, MouldTop - outer - y1, 2 * hz, 0.002f, 1);
            float from = -hz;
            for (int i = 0; i <= rows.Length; i++)
            {
                float to = i < rows.Length ? rows[i] - wide / 2 : hz;
                Box(k, m, V(mid, (y0 + y1) / 2, (from + to) / 2), len, high, to - from, 0.002f, 1);
                if (i < rows.Length) from = rows[i] + wide / 2;
            }
            if (!h.round) return;
            int parts = Mold.Rough ? 2 : 6;
            float r = wide / 2;
            foreach (float z in rows)
                for (int q = 0; q < 4; q++)
                    for (int i = 0; i < parts * 2; i++)
                    {
                        Vector2 On(float t) { float a = (q + t / (parts * 2)) * Mathf.PI / 2; return new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }
                        Vector2 Edge(Vector2 d) => d * (r / Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)));
                        Vector2 a = On(i), b = On(i + 1);
                        // Mesmo a direito não há canto nenhum: começa num fio.
                        var o = new[] { a * r, b * r, Edge(b) + b * 0.0005f, Edge(a) + a * 0.0005f };
                        // Contorno em Z e Y, a andar para +X: os eixos ficam Z, Y e -X, para a chapa não sair do avesso.
                        k(m, V(x1, y0 + high / 2, z), Z, Y, -X).Plate(o, 0, len, 0, 1);
                    }
        }

        /// <summary>A metade que não mexe, com as cavidades desta peça.</summary>
        internal static void Fixed(On k, int n, Hole h)
        {
            Box(k, "RealMould", V(Face + (h.deep + Half) / 2, (Low + MouldTop) / 2, 0), Half - h.deep, MouldTop - Low, 2 * MouldZ, 0.004f, 1);
            Around(k, "RealMouldFace", n, h, Face, Face + h.deep, 0);
            Fittings(k, Face + Half - 0.06f, 1);
            Clamps(k, Face + Half, -1);
            foreach (float y in new[] { Low + 0.045f, MouldTop - 0.045f }) foreach (int e in Sides) At(k, "RealBrass", V(Face, y, e * 0.33f), -X).Turn(16, (-0.002f, 0.024f), (0.002f, 0.024f), (0.002f, 0.016f), (-0.03f, 0.016f));
        }

        /// <summary>A metade que anda, com os machos que dão o oco. Uma peça cheia não leva macho.</summary>
        internal static void Moving(On k, int n, Hole h)
        {
            Box(k, "RealMould", V(-(Half + Lip) / 2, (Low + MouldTop) / 2, 0), Half - Lip, MouldTop - Low, 2 * MouldZ, 0.004f, 1);
            Fittings(k, -Half + 0.06f, -1);
            Clamps(k, -Half, 1);
            if (h.wall <= 0) return;
            foreach (float z in Rows(n))
            {
                Vector3 at = V(-Lip, Floor + h.high / 2, z);
                float len = h.deep - h.wall + Lip;
                if (!h.round) { Box(k, "RealMouldFace", at + X * len / 2, len, h.high - 2 * h.wall, h.wide - 2 * h.wall, 0.006f, 1); continue; }
                int steps = 12;
                var line = new System.Collections.Generic.List<(float, float)> { (0, h.radius(0) - h.wall) };
                for (int i = 0; i <= steps; i++) line.Add((Lip + 0.0005f + (len - Lip) * i / steps, Mathf.Max(0.004f, h.radius(i / (float)steps * (h.deep - h.wall) / h.deep) - h.wall)));
                line.Add((len + 0.001f, 0));
                At(k, "RealMouldFace", at, X).Turn(32, line.ToArray());
            }
        }

        /// <summary>A chapa que empurra as peças, com um buraco por macho.</summary>
        internal static void Stripper(On k, int n, Hole h)
        {
            if (h.wall > 0) Around(k, Steel, n, h, -Lip, 0, h.wall, 0.006f);
            else Box(k, Steel, V(-Lip / 2, (Low + MouldTop) / 2, 0), Lip, MouldTop - Low - 0.012f, 2 * MouldZ - 0.012f, 0.002f, 1);
            foreach (float y in new[] { Low + 0.045f, MouldTop - 0.045f }) foreach (int e in Sides) Rod(k, Shine, V(-Strip - 0.04f, y, e * 0.33f), V(-Lip, y, e * 0.33f), 0.012f, 14);
        }
    }
}
