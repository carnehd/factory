using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Três maneiras de cruzar dois tapetes, só na zona de testes. Em todas a linha A anda em +X e a B em +Z, e o cruzamento
    /// fica na origem.
    /// <list type="bullet">
    /// <item>Ponte: a B sobe uma rampa de 35° com taliscas de borracha, passa por cima da A e desce do outro lado. Não para nada.</item>
    /// <item>Com vez: uma célula de rolos para a A, com três tiras de tela entre os rolos que sobem 1,2 cm para levar as peças
    /// da B. Uma cancela em cada tapete que chega, com luz verde ou vermelha. Passa uma peça de cada vez.</item>
    /// <item>Prato: uma mesa redonda numa coroa dentada, com um tapete curto em cima, que roda 90° para a linha que tem a vez.</item>
    /// </list>
    /// </summary>
    internal static class RealCross
    {
        const float T = BeltPath.Top;
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        const string Galva = "RealGalva", Dark = "RealFrame", Bolt = "RealBolt", Steel = "RealSteel", Rubber = "RealRubber", Belt = "RealBeltRubber",
            Roll = "RealRoll", Red = "RealRed", White = "RealPaintWhite", Cast = "RealCast", Yellow = "RealYellow", Lens = "RealLens";

        // ---------- Ponte ----------

        /// <summary>Quanto a ponte sobe, o ângulo das rampas e o caminho da B (y, z), de ponta a ponta.</summary>
        public const float Rise = 0.95f, Slope = 35;
        public static readonly float Run = Rise / Mathf.Tan(Slope * Mathf.Deg2Rad);
        public const float Flat = 0.74f, BridgeEnd = 3.5f;
        public static Vector3[] BridgePath => new[]
        {
            new Vector3(0, T, -BridgeEnd), new Vector3(0, T, -Flat - Run), new Vector3(0, T + Rise, -Flat), new Vector3(0, T + Rise, Flat),
            new Vector3(0, T, Flat + Run), new Vector3(0, T, BridgeEnd),
        };
        /// <summary>Quanto fica livre entre a tela da A e o fundo da ponte.</summary>
        public static float Clearance => Rise - 0.17f;

        /// <summary>Normal da tela num troço com esta direção.</summary>
        public static Vector3 Up(Vector3 d) => Vector3.Cross(d, Vector3.Cross(Y, d)).normalized;

        /// <summary>
        /// A estrutura da ponte: calhas de chapa galvanizada, tela, rolos nas pontas e nas dobras, rodas que seguram a tela
        /// nas dobras de baixo, pés com travessas em diagonal ao lado das rampas, e o motor na ponta de saída.
        /// </summary>
        public static void Bridge(Link k)
        {
            var p = BridgePath;
            for (int i = 0; i + 1 < p.Length; i++)
            {
                Vector3 a = p[i], b = p[i + 1], d = (b - a).normalized, n = Up(d), mid = (a + b) / 2;
                float len = (b - a).magnitude + 0.02f;
                k.On(Belt, mid - n * 0.0035f, X, d, n).Plate(Mold.Rect(0.72f, len, 0), -0.0035f, 0.0035f);
                k.On(Belt, mid - n * 0.13f, X, d, n).Plate(Mold.Rect(0.72f, len, 0), -0.0035f, 0.0035f);
                foreach (int s in Sides)
                {
                    var side = mid + X * s * 0.4f;
                    k.On(Galva, side - n * 0.06f, d, n, X * s).Plate(Mold.Rect(len, 0.17f, 0.004f), -0.002f, 0.002f, 0.001f);
                    k.On(Galva, side + n * 0.022f + X * s * 0.012f, d, X * s, n).Plate(Mold.Rect(len, 0.026f, 0.003f), -0.002f, 0.002f, 0.001f);
                    k.On(Galva, side - n * 0.142f - X * s * 0.015f, d, X * s, n).Plate(Mold.Rect(len, 0.03f, 0.003f), -0.002f, 0.002f, 0.001f);
                    for (float u = 0.1f; u < len - 0.05f; u += 0.3f)
                        k.On(Bolt, a + d * u + X * s * 0.402f - n * 0.03f, d, n, X * s).Bolt(0.011f, u * 9 + s);
                }
            }
            // Rolos nas pontas e por baixo das dobras de cima; rodas por cima da tela nas dobras de baixo.
            for (int i = 0; i < p.Length; i++)
            {
                bool end = i == 0 || i == p.Length - 1;
                Vector3 n = Up(((i + 1 < p.Length ? p[i + 1] : p[i]) - (i > 0 ? p[i - 1] : p[i])).normalized);
                if (end || i == 2 || i == 3)
                {
                    float r = end ? 0.062f : 0.05f;
                    k.On(Roll, p[i] - n * r, Y, Z, X).Turn(24, (-0.37f, 0), (-0.37f, r), (0.37f, r), (0.37f, 0));
                    k.On(Steel, p[i] - n * r, Y, Z, X).Turn(12, (-0.43f, 0), (-0.43f, 0.014f), (0.43f, 0.014f), (0.43f, 0));
                    foreach (int s in Sides) k.On(Cast, p[i] - n * r + X * s * 0.43f, Y, Z, X * s).Turn(16, (0, 0.034f), (0.03f, 0.034f), (0.034f, 0.026f), (0.034f, 0));
                }
                else
                    foreach (int s in Sides)
                    {
                        var w = p[i] + n * 0.03f + X * s * 0.35f;
                        k.On(Rubber, w, Y, Z, X).Turn(16, (-0.02f, 0), (-0.02f, 0.026f), (0.02f, 0.026f), (0.02f, 0));
                        k.On(Galva, w + X * s * 0.035f, Y, Z, X * s).Plate(Mold.Rect(0.05f, 0.09f, 0.01f), -0.003f, 0.003f, 0.001f);
                    }
            }
            // Pés, de dois em dois, com chapa no chão; travessas em diagonal ao lado das rampas, para não tocarem na A.
            var legs = new[] { -BridgeEnd + 0.35f, -Flat - Run, -Flat, Flat, Flat + Run, BridgeEnd - 0.35f };
            foreach (float z in legs)
            {
                float top = Height(z) - 0.2f;
                foreach (int s in Sides)
                {
                    var f = new Vector3(s * 0.44f, 0, z);
                    k.On(Galva, f, X, Z, Y).Plate(Mold.Rect(0.05f, 0.05f, 0.006f, 4), 0.012f, top, 0.002f, 1);
                    k.On(Galva, f, X, Z, Y).Plate(Mold.Rect(0.13f, 0.13f, 0.01f), 0, 0.012f, 0.002f, 1);
                    foreach (int q in Sides) k.On(Bolt, f + new Vector3(q * 0.045f, 0.012f, q * s * 0.045f), X, Z, Y).Bolt(0.012f, z + q);
                }
                k.On(Galva, new Vector3(0, top * 0.45f, z), X, Y, Z).Plate(Mold.Rect(0.88f, 0.045f, 0.004f), -0.015f, 0.015f, 0.002f, 1);
            }
            foreach (int s in Sides)
                foreach (int q in Sides)
                {
                    float y0 = 0.15f, y1 = T + Rise - 0.32f;
                    Vector3 a = new Vector3(s * 0.44f, y0, q * (Flat + Run)), b = new Vector3(s * 0.44f, y1, q * Flat), d = (b - a).normalized;
                    k.On(Galva, (a + b) / 2, d, Vector3.Cross(X, d), X).Plate(Mold.Rect((b - a).magnitude, 0.04f, 0.004f), -0.01f + s * 0.02f, 0.01f + s * 0.02f, 0.002f, 1);
                }
            // Motor da ponta de saída: redutor e motor com alhetas, do lado de fora.
            var m = new Vector3(0.47f, T - 0.062f, BridgeEnd);
            k.On(Cast, m, X, Y, Z).Plate(Mold.Rect(0.06f, 0.16f, 0.02f), 0, 0.16f, 0.004f, 1);
            k.On(Cast, m + new Vector3(0.03f, -0.04f, 0.08f), Y, Z, X).Turn(24, (0, 0.06f), (0.03f, 0.065f), (0.2f, 0.065f), (0.22f, 0.05f), (0.22f, 0));
            for (int i = 0; i < 8; i++) k.On(Cast, m + new Vector3(0.06f + i * 0.02f, -0.04f, 0.08f), Y, Z, X).Turn(24, (0, 0.072f), (0.006f, 0.072f), (0.006f, 0));
        }

        /// <summary>Altura da tela da ponte num sítio da B.</summary>
        public static float Height(float z)
        {
            var p = BridgePath;
            for (int i = 0; i + 1 < p.Length; i++)
                if (z <= p[i + 1].z) return Mathf.Lerp(p[i].y, p[i + 1].y, Mathf.InverseLerp(p[i].z, p[i + 1].z, z));
            return T;
        }

        /// <summary>Uma talisca de borracha, de pé na tela: a base em 0, virada para +Z.</summary>
        public static void Cleat(Link k)
        {
            k.On(Rubber, default, X, Y, Z).Plate(Mold.Round(3, (-0.35f, 0, 0.002f), (0.35f, 0, 0.002f), (0.35f, 0.045f, 0.006f), (-0.35f, 0.045f, 0.006f)), -0.005f, 0.005f, 0.001f);
            k.On(Rubber, default, X, Z, Y).Plate(Mold.Rect(0.7f, 0.03f, 0.003f), 0, 0.004f);
        }

        // ---------- Com vez ----------

        /// <summary>Onde ficam os rolos da A e as tiras da B, em x.</summary>
        public static readonly float[] Rollers = { -0.42f, -0.33f, -0.24f, -0.06f, 0.06f, 0.24f, 0.33f, 0.42f }, Strips = { -0.15f, 0, 0.15f };
        public const float StripUp = 0.012f, StripDown = -0.016f;

        /// <summary>A célula de rolos, sem o que mexe: caixilho baixo, chumaceiras dos rolos, motores e a caixa dos cilindros das tiras.</summary>
        public static void Transfer(Link k)
        {
            foreach (int s in Sides)
            {
                // Chapas dos lados ao longo da A, mais baixas que a tela, para as peças da B passarem por cima.
                k.On(Galva, new Vector3(0, T - 0.11f, s * 0.46f), X, Y, Z).Plate(Mold.Rect(0.98f, 0.17f, 0.004f), -0.003f, 0.003f, 0.001f);
                k.On(Galva, new Vector3(s * 0.46f, T - 0.11f, 0), Z, Y, X).Plate(Mold.Rect(0.9f, 0.17f, 0.004f), -0.003f, 0.003f, 0.001f);
                foreach (float x in Rollers) k.On(Cast, new Vector3(x, T - 0.024f, s * 0.452f), X, Y, Z * s).Turn(12, (0, 0.012f), (0.012f, 0.012f), (0.012f, 0));
                foreach (int q in Sides)
                {
                    var f = new Vector3(q * 0.44f, 0, s * 0.44f);
                    k.On(Galva, f, X, Z, Y).Plate(Mold.Rect(0.05f, 0.05f, 0.006f, 4), 0.012f, T - 0.19f, 0.002f, 1);
                    k.On(Galva, f, X, Z, Y).Plate(Mold.Rect(0.12f, 0.12f, 0.01f), 0, 0.012f, 0.002f, 1);
                }
            }
            // Caixa dos cilindros que levantam as tiras, e o motor das tiras.
            k.On(Dark, new Vector3(0, T - 0.2f, 0), X, Z, Y).Plate(Mold.Rect(0.5f, 0.6f, 0.02f), -0.06f, 0, 0.004f, 1);
            foreach (int s in Sides) k.On(Steel, new Vector3(s * 0.15f, T - 0.2f, 0), X, Z, Y).Turn(16, (0, 0.016f), (0.12f, 0.016f), (0.12f, 0));
            k.On(Cast, new Vector3(0.3f, T - 0.25f, -0.3f), Y, Z, X).Turn(20, (0, 0.05f), (0.16f, 0.05f), (0.17f, 0.04f), (0.17f, 0));
        }

        /// <summary>Um rolo da A, deitado ao longo de Z, com o veio.</summary>
        public static void Roller(Link k)
        {
            k.On(Roll, default, X, Y, Z).Turn(18, (-0.43f, 0), (-0.43f, 0.024f), (0.43f, 0.024f), (0.43f, 0));
            k.On(Steel, default, X, Y, Z).Turn(8, (-0.455f, 0), (-0.455f, 0.007f), (0.455f, 0.007f), (0.455f, 0));
        }

        /// <summary>As três tiras de tela da B, com as polias e a travessa que as levanta. O topo das tiras está em 0.</summary>
        public static void Lifter(Link k)
        {
            foreach (float x in Strips)
            {
                k.On(Belt, new Vector3(x, -0.003f, 0), X, Z, Y).Plate(Mold.Rect(0.04f, 0.82f, 0.004f), -0.003f, 0.003f);
                k.On(Galva, new Vector3(x, -0.03f, 0), Z, Y, X).Plate(Mold.Rect(0.8f, 0.04f, 0.004f), -0.012f, 0.012f, 0.001f);
                foreach (int s in Sides) k.On(Cast, new Vector3(x, -0.022f, s * 0.41f), Y, Z, X).Turn(14, (-0.022f, 0), (-0.022f, 0.02f), (0.022f, 0.02f), (0.022f, 0));
            }
            k.On(Dark, new Vector3(0, -0.06f, 0), X, Y, Z).Plate(Mold.Rect(0.4f, 0.03f, 0.004f), -0.3f, 0.3f, 0.002f, 1);
        }

        /// <summary>Cancela: um poste ao lado do tapete com a luz, e o braço vermelho e branco que roda à volta de Z do poste.</summary>
        public static void Gate(Link post, Link arm, Link green, Link red)
        {
            post.On(Dark, default, X, Z, Y).Plate(Mold.Rect(0.06f, 0.06f, 0.008f, 4), 0, T + 0.18f, 0.002f, 1);
            post.On(Dark, default, X, Z, Y).Plate(Mold.Rect(0.14f, 0.14f, 0.01f), 0, 0.012f, 0.002f, 1);
            post.On(Dark, new Vector3(0, T + 0.18f, 0), X, Z, Y).Plate(Mold.Rect(0.09f, 0.09f, 0.01f), 0, 0.2f, 0.003f, 1);
            post.On(Cast, new Vector3(0, T + 0.06f, 0.04f), X, Y, Z).Turn(16, (0, 0.03f), (0.04f, 0.03f), (0.04f, 0));
            foreach (var (l, y, mat) in new[] { (green, 0.18f, "RealPaintGreen"), (red, 0.27f, Red) })
                l.On(mat, new Vector3(0, T + y + 0.05f, 0.046f), X, Y, Z).Turn(16, (0, 0.03f), (0.012f, 0.03f), (0.018f, 0.02f), (0.02f, 0));
            for (int i = 0; i < 9; i++)
                arm.On(i % 2 == 0 ? Red : White, new Vector3(-0.08f - i * 0.1f, 0, 0), X, Y, Z).Plate(Mold.Rect(0.1f, 0.04f, 0.004f), -0.008f, 0.008f, 0.002f);
            arm.On(Steel, default, X, Y, Z).Turn(12, (-0.01f, 0.02f), (0.05f, 0.02f), (0.05f, 0));
        }

        // ---------- Prato ----------

        public const float PlateR = 0.47f, TurnLong = 0.76f, TurnWide = 0.5f;

        /// <summary>A base do prato: pé redondo aparafusado, coroa dentada fixa e o motor do pinhão.</summary>
        public static void TurnBase(Link k)
        {
            k.On(Dark, default, X, Z, Y).Plate(Mold.Rect(0.9f, 0.9f, 0.02f), 0, 0.02f, 0.004f, 1);
            foreach (int x in Sides) foreach (int z in Sides) k.On(Bolt, new Vector3(x * 0.4f, 0.02f, z * 0.4f), X, Z, Y).Bolt(0.02f, x + z);
            k.On(Dark, default, X, Z, Y).Turn(32, (0.02f, 0.3f), (T - 0.16f, 0.3f), (T - 0.15f, 0.36f), (T - 0.13f, 0.36f), (T - 0.13f, 0));
            k.On(Steel, default, X, Z, Y).Turn(48, (T - 0.13f, 0.4f), (T - 0.1f, 0.4f), (T - 0.1f, 0.3f));
            for (int i = 0; i < 72; i++)
            {
                float a = i * 5 * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                k.On(Steel, dir * 0.405f + Y * (T - 0.13f), dir, Y, Vector3.Cross(dir, Y)).Plate(Mold.Rect(0.014f, 0.03f, 0.002f), -0.007f, 0.007f);
            }
            k.On(Cast, new Vector3(0.36f, 0.06f, -0.28f), X, Z, Y).Turn(20, (0, 0.05f), (0.2f, 0.05f), (0.21f, 0.04f), (0.27f, 0.04f), (0.27f, 0));
        }

        /// <summary>O que roda: o prato e o tapete curto em cima dele, ao longo de Z, com o motor ao lado.</summary>
        public static void TurnTop(Link k)
        {
            k.On(Galva, default, X, Z, Y).Turn(48, (T - 0.1f, 0.3f), (T - 0.1f, PlateR), (T - 0.08f, PlateR), (T - 0.08f, 0));
            k.On(Bolt, default, X, Z, Y).Bolts(12, 0.44f, T - 0.08f, 0.012f);
            foreach (int s in Sides)
            {
                k.On(Yellow, new Vector3(s * (TurnWide / 2 + 0.01f), T - 0.05f, 0), Z, Y, X).Plate(Mold.Rect(TurnLong, 0.09f, 0.004f), -0.004f, 0.004f, 0.001f);
                k.On(Yellow, new Vector3(s * (TurnWide / 2 + 0.01f), T + 0.008f, 0), Z, X * s, Y).Plate(Mold.Rect(TurnLong, 0.02f, 0.002f), -0.002f, 0.002f, 0.001f);
                k.On(Roll, new Vector3(0, T - 0.04f, s * (TurnLong / 2 - 0.04f)), Y, Z, X).Turn(18, (-TurnWide / 2, 0), (-TurnWide / 2, 0.04f), (TurnWide / 2, 0.04f), (TurnWide / 2, 0));
                k.On(Yellow, new Vector3(s * 0.18f, T - 0.065f, 0), X, Z, Y).Plate(Mold.Rect(0.04f, 0.5f, 0.004f), -0.015f, 0.015f, 0.002f, 1);
            }
            k.On(Belt, new Vector3(0, T - 0.0035f, 0), X, Z, Y).Plate(Mold.Rect(TurnWide - 0.02f, TurnLong - 0.08f, 0), -0.0035f, 0.0035f);
            k.On(Cast, new Vector3(TurnWide / 2 + 0.03f, T - 0.04f, TurnLong / 2 - 0.04f), Y, Z, X).Turn(18, (0, 0.04f), (0.14f, 0.04f), (0.15f, 0.03f), (0.15f, 0));
        }

        // ---------- Peça ----------

        /// <summary>Peça de exemplo: um bloco de pinho com a base em 0, comprido em Z.</summary>
        public const float PartLong = 0.3f, PartWide = 0.24f, PartHigh = 0.2f;
        public static void Part(Link k) => k.On("RealPine", default, X, Z, Y).Plate(Mold.Rect(PartWide, PartLong, 0.01f), 0, PartHigh, 0.004f, 1);
    }
}
