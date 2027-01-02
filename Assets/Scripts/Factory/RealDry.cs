using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;
using static Factory.RealLift;
using static Factory.RealLine;

namespace Factory
{
    /// <summary>
    /// A tinta: o túnel de secagem (2 x 1 células, com o tapete a passar por dentro) e a válvula dos tubos, que fica no tubo,
    /// à altura dele, e não ocupa chão.
    /// </summary>
    public static class RealDry
    {
        // ---------- Túnel de secagem ----------

        /// <summary>O tapete passa ao comprido de Z, de -1 a 1; a caixa vai de -Mouth a Mouth e a boca tem MouthHigh de altura livre.</summary>
        public const float Mouth = 0.72f, Wall = 0.43f, Sill = T + 0.04f, MouthTop = 1.1f, Top = 1.3f, FanZ = 0.42f, FanY = Top + 0.075f;
        /// <summary>Onde pendem as tiras: as da entrada na boca, a abrir para dentro; as da saída recuadas, para não saírem da máquina quando a peça as levanta.</summary>
        public const float CurtainIn = -Mouth - 0.006f, CurtainOut = 0.22f, CurtainY = MouthTop - 0.008f;
        public static readonly Vector3 DryLamp = V(0.3f, Top + 0.026f, 0.62f);
        const string Heat = "RealInfra", Warm = "RealInfraDim";

        public static void Tunnel(On k)
        {
            Frame(k, -1, 1);
            RealLine.Belt(k, -1, 1);
            // A armação amarela: quatro postes e o quadro de cima.
            foreach (int s in Sides)
            {
                foreach (int e in Sides) Leg(k, s, e * Mouth, Top);
                Box(k, Yellow, V(s * Post1, Top, 0), RealLine.Tube, RealLine.Tube, 2 * Mouth - RealLine.Tube, 0.005f, 1);
                Box(k, Yellow, V(0, Top, s * Mouth), 2 * Post1 - RealLine.Tube, RealLine.Tube, RealLine.Tube, 0.005f, 1);
                // As paredes, de chapa dupla, e a aba por baixo, até ao tapete.
                Box(k, Inox, V(s * (Wall - 0.012f), (Sill + Top) / 2, 0), 0.024f, Top - Sill, 2 * Mouth - RealLine.Tube, 0.002f, 1);
                Bolts(k, V(s * (Wall + 0.0005f), Sill + 0.03f, -Mouth + 0.08f), V(s * (Wall + 0.0005f), Sill + 0.03f, Mouth - 0.08f), 6, X * s);
                Bolts(k, V(s * (Wall + 0.0005f), Top - 0.06f, -Mouth + 0.08f), V(s * (Wall + 0.0005f), Top - 0.06f, Mouth - 0.08f), 6, X * s);
                // Por cima de cada boca, a chapa e o varão de onde pendem as tiras.
                Box(k, Inox, V(0, (MouthTop + Top) / 2, s * (Mouth - 0.012f)), 2 * Wall - 0.05f, Top - MouthTop, 0.024f, 0.002f, 1);
                Box(k, Steel, V(0, CurtainY, s < 0 ? CurtainIn : CurtainOut), 2 * Wall - 0.06f, 0.022f, 0.012f, 0.002f, 0.5f);
                Box(k, Warm, V(s * (Wall - 0.025f), (Sill + Top) / 2, 0), 0.002f, Top - Sill - 0.04f, 2 * Mouth - 0.1f, 0, 0);
                // Lâmpadas de calor ao comprido das paredes.
                foreach (float y in new[] { 0.72f, 0.9f })
                {
                    Rod(k, Heat, V(s * (Wall - 0.045f), y, -Mouth + 0.14f), V(s * (Wall - 0.045f), y, Mouth - 0.14f), 0.012f, 8);
                    Box(k, Shine, V(s * (Wall - 0.028f), y, 0), 0.006f, 0.07f, 2 * Mouth - 0.26f, 0, 0);
                }
            }
            Box(k, Inox, V(0, Top - 0.012f, 0), 2 * Wall - 0.05f, 0.024f, 2 * Mouth - RealLine.Tube, 0.002f, 1);
            Label(k, Sign, V(Wall + 0.0006f, 0.98f, -0.36f), X, 0.09f, 0.09f, Danger);
            Label(k, Sign, V(-Wall - 0.0006f, 0.98f, 0.36f), -X, 0.09f, 0.09f, Danger);
            Label(k, Sign, V(-Wall - 0.0006f, 0.98f, -0.3f), -X, 0.1f, 0.05f, Plaque);
            Box(k, Warm, V(0, Top - 0.026f, 0), 2 * Wall - 0.06f, 0.002f, 2 * Mouth - 0.1f, 0, 0);
            // Lâmpadas de calor no teto, atravessadas, cada uma com o seu refletor.
            for (int i = 0; i < 5; i++)
            {
                float z = (i - 2) * 0.26f;
                Rod(k, Heat, V(-Wall + 0.07f, Top - 0.07f, z), V(Wall - 0.07f, Top - 0.07f, z), 0.013f, 8);
                Box(k, Shine, V(0, Top - 0.045f, z), 2 * Wall - 0.12f, 0.006f, 0.1f, 0, 0);
            }
            // Em cima: duas ventoinhas e a chaminé por onde sai o ar quente.
            foreach (int s in Sides)
            {
                Vector3 c = V(0, Top + 0.012f, s * FanZ);
                Box(k, Dark, c + Y * 0.006f, 0.42f, 0.012f, 0.42f, 0.003f, 0.6f);
                At(k, Black, c + Y * 0.012f, Y).Turn(Mold.Rough ? 10 : 28, (0, 0.2f), (0.1f, 0.2f), (0.104f, 0.196f), (0.104f, 0.186f), (0.006f, 0.186f), (0.006f, 0));
                At(k, "RealMotorGrey", c + Y * 0.018f, Y).Turn(16, (0, 0.06f), (0.035f, 0.06f), (0.04f, 0.055f), (0.04f, 0));
                if (Mold.Rough) continue;
                // A grade: aros e quatro varões.
                foreach (float r in new[] { 0.06f, 0.1f, 0.14f, 0.18f }) At(k, Black, c + Y * 0.118f, Y).Turn(28, (0, r - 0.003f), (0.004f, r - 0.003f), (0.004f, r + 0.003f), (0, r + 0.003f));
                for (int i = 0; i < 4; i++) { Vector3 d = Quaternion.Euler(0, i * 45, 0) * X * 0.195f; Bar(k, Black, c + Y * 0.123f - d, c + Y * 0.123f + d, 0.006f, 0.004f); }
            }
            Box(k, Galva, V(0, Top + 0.06f, 0), 0.3f, 0.1f, 0.3f, 0.004f, 1);
            At(k, Galva, V(0, Top + 0.11f, 0), Y).Turn(Mold.Rough ? 10 : 24, (0, 0.15f), (0.1f, 0.11f), (0.4f, 0.11f), (0.402f, 0.116f), (0.418f, 0.116f), (0.42f, 0.11f), (0.76f, 0.11f), (0.762f, 0.116f), (0.778f, 0.116f), (0.78f, 0.11f), (0.98f, 0.11f), (0.98f, 0.1f), (0.9f, 0.1f));
            // O comando, na parede do lado, e a coluna de luzes em cima.
            Control(k, V(Wall + 0.0275f, 0.95f, 0.34f), 0.3f, 0.4f, 0.05f);
            Box(k, Cab, DryLamp - Y * 0.013f, 0.08f, 0.026f, 0.08f, 0.004f, 0.6f);
            Signal(k, DryLamp);
            Wire(k, 0.006f, 0.03f, V(Wall + 0.03f, 1.15f, 0.34f), V(Wall + 0.03f, 1.24f, 0.34f), V(Wall + 0.03f, 1.24f, 0.56f), V(Wall + 0.03f, Top - 0.02f, 0.56f));
        }

        /// <summary>As tiras de plástico de uma boca: a origem é o varão de onde pendem; caem para -Y e rodam em X quando a peça passa.</summary>
        public static void Curtain(On k)
        {
            int n = Mold.Rough ? 3 : 7;
            float wide = (2 * Wall - 0.07f) / n;
            for (int i = 0; i < n; i++) Box(k, "RealClearTube", V((i - (n - 1) / 2f) * wide, -(MouthTop - Sill) / 2 + 0.005f, (i % 2) * 0.004f), wide + 0.012f, MouthTop - Sill - 0.01f, 0.003f, 0, 0);
        }

        /// <summary>As pás de uma ventoinha, com a origem no eixo: rodam em Y.</summary>
        public static void Blades(On k)
        {
            At(k, Black, default, Y).Turn(12, (0, 0.045f), (0.03f, 0.045f), (0.036f, 0.03f), (0.036f, 0));
            for (int i = 0; i < 5; i++)
            {
                var q = Quaternion.Euler(0, i * 72, 0);
                k(Black, q * (X * 0.11f) + Y * 0.016f, q * X, q * (Quaternion.Euler(24, 0, 0) * Z), q * (Quaternion.Euler(24, 0, 0) * Y)).Plate(Mold.Round(3, (-0.07f, -0.02f, 0.01f), (0.07f, -0.05f, 0.03f), (0.07f, 0.05f, 0.03f), (-0.07f, 0.02f, 0.01f)), -0.002f, 0.002f);
            }
        }

        /// <summary>Um cubo pintado, para mostrar a trabalhar: molhado brilha, seco fica baço. A origem é em baixo.</summary>
        public static void Painted(On k, bool wet) => Box(k, wet ? "RealWetRed" : "RealDryRed", V(0, 0.125f, 0), 0.25f, 0.25f, 0.25f, 0.012f, 0);

        // ---------- Válvula dos tubos ----------

        /// <summary>
        /// A altura dos tubos do jogo e os raios deles (plástico e aço). A válvula tem três bocas: -Z e +X são as entradas, +Z a saída.
        /// Cada tubo acaba em Port, medido do meio da válvula.
        /// </summary>
        public const float High = 2.28f, Plastic = 0.03f, SteelPipe = 0.027f, Port = 0.13f, Slab = Level - 0.14f;
        public static readonly Vector3 Hub = Y * High, PointerAt = V(0, High - 0.272f, 0), LeverAt = V(0, High - 0.165f, -0.062f);
        static readonly Vector3[] Ports = { -Z, Z, X };
        const string Metal = "RealSteel";

        /// <summary>Par de flanges aparafusadas, como as dos tubos do jogo.</summary>
        static void Flange(On k, Vector3 p, Vector3 d, float r)
        {
            float o = r + 0.024f;
            At(k, Metal, p, d).Turn(Mold.Rough ? 10 : 32, (-0.014f, r * 0.9f), (-0.013f, o - 0.002f), (-0.011f, o), (-0.002f, o), (-0.0015f, o - 0.003f), (0.0015f, o - 0.003f), (0.002f, o), (0.011f, o), (0.013f, o - 0.002f), (0.014f, r * 0.9f));
            if (Mold.Rough) return;
            At(k, Bolt, p, d).Bolts(6, r + 0.0135f, 0.0125f, 0.01f);
            At(k, Bolt, p, -d).Bolts(6, r + 0.0135f, 0.0125f, 0.01f);
        }

        public static void Valve(On k, float r = Plastic)
        {
            int n = Mold.Rough ? 10 : 28;
            // O corpo: uma bola de aço com três pescoços, cada um com a sua flange.
            At(k, Metal, Hub - Z * 0.062f, Z).Turn(n, (0, r + 0.02f), (0.012f, r + 0.034f), (0.04f, r + 0.044f), (0.084f, r + 0.044f), (0.112f, r + 0.034f), (0.124f, r + 0.02f));
            foreach (var d in Ports)
            {
                At(k, Metal, Hub + d * 0.05f, d).Turn(n, (0, r + 0.022f), (0.035f, r + 0.022f), (0.04f, r + 0.012f), (Port - 0.064f, r + 0.012f));
                Flange(k, Hub + d * (Port - 0.014f), d, r);
            }
            At(k, Metal, Hub - X * 0.03f, -X).Turn(n, (0, r + 0.03f), (0.036f, r + 0.03f), (0.042f, r + 0.022f), (0.042f, 0));
            // Para baixo: o pescoço, o motor preto com a tampa amarela e o vidro que mostra para onde está virada.
            At(k, Metal, Hub - Y * (r + 0.03f), -Y).Turn(16, (0, 0.03f), (0.03f, 0.03f), (0.034f, 0.045f), (0.044f, 0.045f), (0.044f, 0));
            Box(k, Black, Hub - Y * (r + 0.074f + 0.045f), 0.14f, 0.09f, 0.12f, 0.008f, 0.5f);
            Box(k, Yellow, Hub - Y * (r + 0.164f + 0.027f), 0.146f, 0.054f, 0.126f, 0.012f, 0.6f);
            foreach (int a in Sides) foreach (int e in Sides) At(k, Bolt, Hub + V(a * 0.058f, -(r + 0.218f), e * 0.048f), -Y).Bolt(0.011f, a + e);
            At(k, Black, Hub - Y * (r + 0.218f), -Y).Turn(20, (0, 0.04f), (0.008f, 0.04f), (0.008f, 0));
            // O veio da alavanca de recurso, do lado da frente.
            At(k, Metal, LeverAt + Z * 0.002f, -Z).Turn(14, (0, 0.022f), (0.006f, 0.022f), (0.008f, 0.012f), (0.014f, 0.012f), (0.014f, 0));
            // O bucim e o cabo, que sobe para a laje.
            At(k, Dark, Hub + V(0.07f, -(r + 0.12f), 0.02f), X).Turn(12, (0, 0.011f), (0.012f, 0.011f), (0.02f, 0.008f), (0.02f, 0));
            Wire(k, 0.005f, 0.03f, Hub + V(0.088f, -(r + 0.12f), 0.02f), Hub + V(0.16f, -(r + 0.12f), 0.02f), Hub + V(0.16f, 0, -0.2f), V(0.16f, Slab, -0.2f));
            // Pendurada da laje: uma travessa por cima, com dois varões roscados.
            Box(k, Galva, Hub + Y * (r + 0.052f), 0.05f, 0.008f, 0.3f, 0.002f, 1);
            At(k, Metal, Hub + Y * (r + 0.03f), Y).Turn(14, (0, 0.03f), (0.018f, 0.03f), (0.018f, 0));
            foreach (int e in Sides)
            {
                Rod(k, Bolt, Hub + V(0, r + 0.04f, e * 0.13f), V(0, Slab, e * 0.13f), 0.0055f, 8);
                At(k, Bolt, Hub + V(0, r + 0.056f, e * 0.13f), Y).Nut(0, 0.018f, 0.01f);
                At(k, Bolt, Hub + V(0, r + 0.038f, e * 0.13f), Y).Nut(0, 0.018f, 0.01f);
                Box(k, Galva, V(0, Slab - 0.003f, e * 0.13f), 0.05f, 0.006f, 0.05f, 0.001f, 1);
            }
            Label(k, Sign, Hub + V(0, -(r + 0.119f), -0.0606f) + X * 0.04f, -Z, 0.04f, 0.02f, Plaque);
        }

        /// <summary>O vidro redondo por baixo, com a seta amarela: a origem é PointerAt e roda em Y. A seta aponta para +Z.</summary>
        public static void Pointer(On k)
        {
            At(k, "RealWindow", default, -Y).Turn(20, (0, 0.036f), (0.016f, 0.033f), (0.028f, 0.02f), (0.032f, 0));
            Box(k, Yellow, V(0, -0.006f, 0.008f), 0.014f, 0.01f, 0.05f, 0.002f, 0);
            Box(k, Black, V(0, -0.004f, 0), 0.05f, 0.006f, 0.05f, 0.004f, 0);
        }

        /// <summary>A alavanca vermelha: a origem é LeverAt, roda em Z e está caída para -Y.</summary>
        public static void Lever(On k)
        {
            k(Red, default, -Y, X, -Z).Plate(Mold.Round(5, (-0.016f, -0.012f, 0.009f), (0.12f, -0.0085f, 0.008f), (0.12f, 0.0085f, 0.008f), (-0.016f, 0.012f, 0.009f)), 0.014f, 0.023f, 0.003f, 0.6f);
            At(k, Bolt, -Z * 0.023f, -Z).Bolt(0.011f, 0.4f);
        }

        /// <summary>Um troço de tubo de plástico, da boca i até à borda da célula, para a mostrar ligada; e a tinta dentro dele.</summary>
        public static void Stub(On k, int i, float r = Plastic)
        {
            Rod(k, "RealClearTube", Hub + Ports[i] * Port, Hub + Ports[i] * 0.5f, r, Mold.Rough ? 8 : 18);
            At(k, "RealCabinet", Hub + Ports[i] * 0.47f, Ports[i]).Turn(Mold.Rough ? 8 : 20, (-0.02f, r), (-0.02f, r + 0.008f), (-0.017f, r + 0.011f), (0.017f, r + 0.011f), (0.02f, r + 0.008f), (0.02f, r));
        }

        /// <summary>A tinta de um troço, com a origem na boca e um metro para a frente (+Z): estica-se até à borda.</summary>
        public static void Ink(On k, string ink, float r = Plastic) => Rod(k, ink, default, Z, r * 0.86f, Mold.Rough ? 6 : 14);
        public static Vector3 PortOf(int i) => Ports[i];
    }
}
