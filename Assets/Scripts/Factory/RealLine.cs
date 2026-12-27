using System.Collections.Generic;
using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;
using static Factory.RealLift;

namespace Factory
{
    /// <summary>
    /// O que as máquinas da linha automática têm em comum (etiquetadora, separador, barreira e pulmão): armação amarela com pés
    /// reguláveis, tapete, guias, pórtico, sensores, caixa de comando e coluna de luzes. A peça anda para +Z com o meio em x = 0,
    /// e quem vê está em +X. Tudo o que fica ao lado das peças cabe entre x = 0,43 e 0,5: não sai da célula.
    /// </summary>
    public static class RealLine
    {
        /// <summary>Meia largura da borracha e raio dos tambores do tapete.</summary>
        public const float Wide = 0.38f, Drum = 0.045f;
        /// <summary>Meio dos postes de um pórtico e lado do tubo.</summary>
        public const float Post1 = 0.465f, Tube = 0.066f;
        internal static Vector2 V2(float x, float y) => new Vector2(x, y);

        // ---------- Armação ----------

        /// <summary>Armação de z0 a z1: longarinas e pernas de tubo amarelo, pés, travessas em baixo e as chapas pretas dos lados.</summary>
        public static void Frame(On k, float z0, float z1, bool plates = true, bool legs = true)
        {
            float mid = (z0 + z1) / 2, len = z1 - z0;
            const float beam = 0.292f, foot = 0.075f;
            foreach (int s in Sides)
            {
                if (plates)
                {
                    // Chapa preta dos lados do tapete, com a régua de alumínio em cima: fica um nada abaixo da borracha.
                    Box(k, Black, V(s * 0.416f, T - 0.073f, mid), 0.012f, 0.118f, len - 0.008f, 0.002f, 1);
                    Box(k, Alu, V(s * 0.408f, T - 0.009f, mid), 0.036f, 0.01f, len - 0.008f, 0.002f, 1);
                    int n = Mathf.Max(2, Mathf.RoundToInt(len / 0.3f) + 1);
                    foreach (float y in new[] { T - 0.045f, T - 0.105f }) Bolts(k, V(s * 0.422f, y, z0 + 0.07f), V(s * 0.422f, y, z1 - 0.07f), n, X * s, 0.015f);
                }
                Box(k, Yellow, V(s * 0.39f, beam, mid), 0.06f, 0.06f, len - 0.01f, 0.005f, 1);
                if (legs) foreach (int e in Sides)
                {
                    float z = mid + e * (len / 2 - 0.075f);
                    Box(k, Yellow, V(s * 0.39f, (foot + beam - 0.03f) / 2, z), 0.06f, beam - 0.03f - foot, 0.06f, 0.005f, 1);
                    Box(k, Black, V(s * 0.39f, foot, z), 0.064f, 0.008f, 0.064f, 0.002f, 0.5f);
                    Foot(k, s * 0.39f, z, foot, 0.036f);
                    // Esquadro preto aparafusado, entre a perna e a longarina.
                    k(Black, V(s * 0.4215f, beam, z), Z * -e, Y, X * s).Plate(new[] { V2(-0.027f, 0.026f), V2(0.13f, 0.026f), V2(0.13f, -0.02f), V2(0.03f, -0.12f), V2(-0.027f, -0.12f) }, -0.0015f, 0.0045f, 0.0012f, 1);
                    foreach (var (a, b) in new[] { (0, 0), (0.055f, 0.004f), (0.107f, 0.004f), (0f, -0.048f), (0, -0.096f) }) Bolts(k, V(s * 0.426f, beam + b, z - e * a), default, 1, X * s, 0.015f);
                }
                if (legs) Box(k, Yellow, V(s * 0.39f, 0.125f, mid), 0.04f, 0.04f, len - 0.21f, 0.004f, 1);
            }
            if (legs) foreach (int e in Sides) Box(k, Yellow, V(0, 0.125f, mid + e * (len / 2 - 0.075f)), 0.72f, 0.04f, 0.04f, 0.004f, 1);
            foreach (int e in Sides) Box(k, Yellow, V(0, beam, mid + e * (len / 2 - 0.075f)), 0.72f, 0.04f, 0.04f, 0.004f, 1);
        }

        /// <summary>Tapete de borracha de z0 a z1, com os tambores, a mesa de deslize por baixo e o motor do lado -X.</summary>
        public static void Belt(On k, float z0, float z1, bool motor = true)
        {
            float a = z0 + Drum + 0.005f, b = z1 - Drum - 0.005f, y = T - 0.0005f - Drum;
            var rows = new List<Vector3[]>();
            int bend = Mold.Rough ? 3 : 12;
            void Row(float z, float t) { Vector3 p = V(0, y + Mathf.Cos(t) * Drum, z + Mathf.Sin(t) * Drum); rows.Add(new[] { p - X * Wide, p + X * Wide }); }
            for (int i = 0; i <= bend; i++) Row(b, i * Mathf.PI / bend);
            for (int i = 0; i <= bend; i++) Row(a, Mathf.PI + i * Mathf.PI / bend);
            rows.Add(rows[0]);
            k(Rubber, default, X, Y, Z).Loft(rows.ToArray(), p => V(0, p.y - y, p.z - Mathf.Clamp(p.z, a, b)), true);
            Box(k, Galva, V(0, T - 0.012f, (a + b) / 2), Wide * 2, 0.018f, b - a - 0.06f, 0.001f, 0);
            foreach (float z in new[] { a, b })
            {
                Rod(k, Steel, V(-0.4f, y, z), V(0.4f, y, z), Drum - 0.003f, 26);
                foreach (int s in Sides)
                {
                    At(k, "RealMotorGrey", V(s * 0.422f, y, z), X * s).Plate(Oblong(0.07f, 0.07f, 0.014f, 3), 0, 0.01f, 0.002f, 0.8f);
                    At(k, Steel, V(s * 0.432f, y, z), X * s).Turn(18, (0, 0.017f), (0.008f, 0.015f), (0.008f, 0));
                    foreach (int u in Sides) foreach (int v in Sides) Bolts(k, V(s * 0.432f, y + u * 0.026f, z + v * 0.026f), default, 1, X * s, 0.01f);
                }
            }
            if (!motor) return;
            // Motor deitado por baixo do tapete, com a correia tapada do lado -X.
            float m = (z0 + z1) / 2;
            Motor(k, "RealMotorBlue", "RealGrilleBlue", V(-0.1f, 0.24f, m), X, 0.058f, 0.24f, 0);
            Box(k, "RealMotorBlue", V(-0.27f, 0.24f, m), 0.1f, 0.13f, 0.12f, 0.012f, 0.7f);
            Box(k, Steel, V(-0.2f, 0.31f, m), 0.3f, 0.012f, 0.17f, 0.002f, 1);
            foreach (int s in Sides) Box(k, Steel, V(-0.2f, 0.305f, m + s * 0.09f), 0.3f, 0.03f, 0.008f, 0.001f, 1);
        }

        /// <summary>A emenda da borracha: uma fila de grampos de aço. É o que se vê andar num tapete liso.</summary>
        public static void Joint(On k)
        {
            Box(k, Steel, default, Wide * 2 - 0.03f, 0.0018f, 0.004f, 0, 0);
            if (!Mold.Rough) for (int i = 0; i < 24; i++) Box(k, Steel, V((i - 11.5f) * 0.03f, 0, 0), 0.012f, 0.0022f, 0.022f, 0.0005f, 1);
        }

        /// <summary>Onde está a emenda depois de o tapete de z0 a z1 andar s.</summary>
        public static Vector3 JointAt(float s, float z0, float z1, out Quaternion turn)
        {
            float a = z0 + Drum + 0.005f, b = z1 - Drum - 0.005f, y = T - 0.0005f - Drum, flat = b - a, arc = Mathf.PI * Drum;
            s = Mathf.Repeat(s, 2 * (flat + arc));
            float t = s < flat ? 0 : s < flat + arc ? (s - flat) / Drum : s < 2 * flat + arc ? Mathf.PI : Mathf.PI + (s - 2 * flat - arc) / Drum;
            float z = s < flat ? a + s : s < flat + arc ? b : s < 2 * flat + arc ? b - (s - flat - arc) : a;
            turn = Quaternion.Euler(t * Mathf.Rad2Deg, 0, 0);
            // Metida na borracha: só o cimo dos grampos fica à vista.
            const float r = Drum - 0.0009f;
            return V(0, y + Mathf.Cos(t) * r, z + Mathf.Sin(t) * r);
        }

        /// <summary>Guia de alumínio ao lado do tapete, presa por dois apertos pretos.</summary>
        public static void Guide(On k, int s, float z0, float z1)
        {
            Box(k, Alu, V(s * 0.442f, T + 0.06f, (z0 + z1) / 2), 0.014f, 0.034f, z1 - z0, 0.003f, 1);
            Box(k, Black, V(s * 0.4345f, T + 0.06f, (z0 + z1) / 2), 0.004f, 0.014f, z1 - z0 - 0.004f, 0.001f, 0.5f);
            foreach (float z in z1 - z0 > 0.25f ? new[] { z0 + 0.06f, z1 - 0.06f } : new[] { (z0 + z1) / 2 })
            {
                Box(k, Black, V(s * 0.46f, T + 0.02f, z), 0.02f, 0.13f, 0.034f, 0.003f, 0.7f);
                Box(k, Black, V(s * 0.446f, T - 0.052f, z), 0.05f, 0.034f, 0.04f, 0.003f, 0.7f);
                Bolts(k, V(s * 0.47f, T + 0.072f, z), V(s * 0.47f, T + 0.045f, z), 2, X * s, 0.012f);
                Bolts(k, V(s * 0.471f, T - 0.052f, z), default, 1, X * s, 0.014f);
            }
        }

        /// <summary>Sensor de presença: caixa preta num suporte, a olhar para dentro (s é o lado). Do outro lado fica o refletor.</summary>
        public static void Eye(On k, int s, float y, float z, bool mirror = false)
        {
            if (mirror)
            {
                Box(k, Black, V(s * 0.448f, y, z), 0.008f, 0.056f, 0.046f, 0.002f, 0.2f);
                Box(k, "RealTowerRedOff", V(s * 0.4425f, y, z), 0.004f, 0.046f, 0.037f, 0.0015f, 0);
            }
            else
            {
                Box(k, Black, V(s * 0.456f, y, z), 0.034f, 0.058f, 0.024f, 0.004f, 0.4f);
                At(k, "RealLens", V(s * 0.439f, y + 0.008f, z), X * -s).Turn(16, (0, 0.0075f), (0.0012f, 0.006f), (0.0016f, 0));
                At(k, "RealLed", V(s * 0.462f, y + 0.029f, z), Y).Turn(10, (0, 0.0034f), (0.0018f, 0.0025f), (0.0022f, 0));
                Wire(k, 0.0032f, 0.02f, V(s * 0.462f, y - 0.028f, z), V(s * 0.462f, y - 0.07f, z), V(s * 0.462f, T - 0.09f, z + 0.03f), V(s * 0.44f, T - 0.12f, z + 0.03f), V(s * 0.42f, T - 0.13f, z + 0.03f));
            }
            Box(k, Galva, V(s * (mirror ? 0.4545f : 0.4755f), (y + T - 0.1f) / 2 + 0.015f, z), 0.003f, y - T + 0.13f, 0.03f, 0.001f, 1);
            Box(k, Galva, V(s * (mirror ? 0.438f : 0.449f), T - 0.05f, z), mirror ? 0.034f : 0.054f, 0.028f, 0.03f, 0.001f, 1);
        }

        // ---------- Pórtico ----------

        /// <summary>Poste de tubo de um pórtico, do pé regulável até top, com a chapa preta que o prende à armação.</summary>
        public static void Leg(On k, int s, float z, float top)
        {
            float x = s * Post1;
            Box(k, Yellow, V(x, (0.075f + top) / 2, z), Tube, top - 0.075f, Tube, 0.006f, 1);
            Box(k, Black, V(x, 0.075f, z), Tube + 0.002f, 0.008f, Tube + 0.002f, 0.002f, 0.5f);
            Foot(k, s * 0.462f, z, 0.075f, 0.036f);
            foreach (int e in Sides)
            {
                Box(k, Black, V(s * 0.445f, T - 0.1f, z + e * (Tube / 2 + 0.033f)), 0.05f, 0.15f, 0.06f, 0.003f, 1);
                Bolts(k, V(s * 0.47f, T - 0.045f, z + e * (Tube / 2 + 0.033f)), V(s * 0.47f, T - 0.155f, z + e * (Tube / 2 + 0.033f)), 3, X * s, 0.015f);
            }
        }

        /// <summary>Pórtico em z: dois postes e a travessa, do fundo beam ao cimo beam + Tube, com esquadros pretos nos cantos.</summary>
        public static void Portal(On k, float z, float beam)
        {
            float top = beam + Tube;
            foreach (int s in Sides)
            {
                Leg(k, s, z, top);
                Box(k, Black, V(s * Post1, top + 0.002f, z), Tube + 0.002f, 0.006f, Tube + 0.002f, 0.002f, 0.4f);
                foreach (int e in Sides)
                {
                    Vector3 o = V(s * (Post1 - Tube / 2), beam, z + e * (Tube / 2 + 0.0002f));
                    k(Black, o, X * -s, Y, Z * e).Plate(new[] { V2(-0.05f, 0.05f), V2(0.11f, 0.05f), V2(0.11f, 0.008f), V2(-0.008f, -0.11f), V2(-0.05f, -0.11f) }, 0, 0.005f, 0.0012f, 1);
                    foreach (var (a, b) in new[] { (-0.03f, 0.03f), (0.035f, 0.03f), (0.09f, 0.03f), (-0.03f, -0.03f), (-0.03f, -0.09f) }) Bolts(k, o + V(-s * a, b, e * 0.005f), default, 1, Z * e, 0.015f);
                }
            }
            Box(k, Yellow, V(0, beam + Tube / 2, z), 2 * Post1 - Tube, Tube, Tube - 0.002f, 0.006f, 1);
        }

        // ---------- Comando e luzes ----------

        /// <summary>Caixa de comando estreita, com a porta em +X: não sai da célula. c é o meio; w a medida em Z e h a altura.</summary>
        public static void Control(On k, Vector3 c, float w, float h, float deep = 0.045f)
        {
            Box(k, Cab, c, deep, h, w, 0.005f, 1);
            Box(k, Black, c + X * (deep / 2 - 0.0005f), 0.002f, h - 0.022f, w - 0.022f, 0.0005f, 0);
            float face = c.x + deep / 2 + 0.003f;
            Box(k, Cab, V(face - 0.0025f, c.y, c.z), 0.005f, h - 0.03f, w - 0.03f, 0.0015f, 1);
            Vector3 stop = V(face, c.y + h * 0.16f, c.z);
            At(k, Yellow, stop, X).Turn(28, (0, 0.03f), (0.004f, 0.029f), (0.004f, 0));
            At(k, Red, stop, X).Turn(28, (0.004f, 0.01f), (0.007f, 0.01f), (0.008f, 0.019f), (0.012f, 0.0195f), (0.016f, 0.014f), (0.017f, 0));
            for (int i = 0; i < 2; i++)
            {
                Vector3 p = V(face, c.y - h * 0.1f, c.z + (i - 0.5f) * 0.05f);
                At(k, Steel, p, X).Turn(18, (0, 0.0115f), (0.003f, 0.0105f), (0.003f, 0));
                At(k, i == 0 ? "RealTowerGreen" : Black, p, X).Turn(18, (0.003f, 0.0082f), (0.007f, 0.0075f), (0.0085f, 0));
            }
            Label(k, Sign, V(face + 0.0004f, c.y - h * 0.28f, c.z - w * 0.18f), X, 0.04f, 0.04f, Danger);
            Label(k, Sign, V(face + 0.0004f, c.y - h * 0.3f, c.z + w * 0.18f), X, 0.05f, 0.025f, Plaque);
            Box(k, Black, V(face + 0.002f, c.y + h * 0.34f, c.z - w * 0.3f), 0.006f, 0.034f, 0.01f, 0.002f, 0.4f);
            foreach (int s in Sides) At(k, Black, V(c.x, c.y - h / 2, c.z + s * w * 0.2f), -Y).Turn(14, (0, 0.0115f), (0.01f, 0.0115f), (0.018f, 0.0075f), (0.018f, 0));
        }

        /// <summary>Raio das lentes da coluna, distância entre elas e altura do pé.</summary>
        public const float LensR = 0.026f, LensStep = 0.056f, Stem = 0.07f;

        /// <summary>Coluna de luzes apagada, com o pé em o: verde em baixo, amarelo e vermelho.</summary>
        public static void Signal(On k, Vector3 o)
        {
            At(k, Black, o, Y).Turn(24, (0, 0.034f), (0.007f, 0.034f), (0.011f, 0.014f), (Stem - 0.016f, 0.013f), (Stem - 0.012f, LensR + 0.002f), (Stem, LensR + 0.002f), (Stem, 0));
            for (int i = 0; i < 3; i++)
            {
                At(k, i == 0 ? "RealTowerGreenOff" : i == 1 ? "RealTowerAmberOff" : "RealTowerRedOff", o + Y * (Stem + i * LensStep), Y).Turn(28, (0, LensR), (LensStep - 0.006f, LensR));
                At(k, Black, o + Y * (Stem + i * LensStep + LensStep - 0.006f), Y).Turn(28, (0, 0), (0, LensR + 0.0018f), (0.006f, LensR + 0.0018f), (0.006f, 0));
            }
            At(k, Black, o + Y * (Stem + 3 * LensStep), Y).Turn(28, (0, LensR), (0.008f, LensR * 0.92f), (0.013f, LensR * 0.5f), (0.014f, 0));
        }

        /// <summary>A lente acesa (0 verde, 1 amarelo, 2 vermelho), com a origem no pé da coluna: tapa a apagada.</summary>
        public static void Glow(On k, int which) => At(k, which == 0 ? "RealTowerGreen" : which == 1 ? "RealTowerAmber" : "RealTowerRed", Y * (Stem + which * LensStep), Y).Turn(28, (0, LensR + 0.0006f), (LensStep - 0.006f, LensR + 0.0006f));

        /// <summary>A etiqueta: papel branco com o código, a olhar para +Y. A origem é a face de baixo.</summary>
        public static void Tag(On k, float w = TagW, float d = TagD)
        {
            Box(k, "RealPaper", Y * 0.0004f, w, 0.0008f, d, 0, 0);
            Label(k, "RealTag", Y * 0.0009f, Y, w, d, new Rect(0, 0, 1, 1));
        }
        public const float TagW = 0.15f, TagD = 0.11f;
    }
}
