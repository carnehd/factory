using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;
using static Factory.RealLift;

namespace Factory
{
    /// <summary>
    /// Pontas e acessórios do braço que faltavam: rebitadora, rebarbadora, aparafusadora e pinça macia (pontas), e óleo de corte,
    /// grampo de fixação e câmara (acessórios). As pontas têm a origem na face da flange, com -Y para a peça e -Z para o pé do
    /// braço. O que se prende ao punho com outra ponta (bico do óleo, câmara) tem a origem no punho: a flange fica a
    /// RobotArm.Flange para baixo.
    /// </summary>
    public static class RealEnds
    {
        const string Gun = "RealGunmetal", Metal = "RealSteel", Blue = "RealPlasticBlue";
        static On Turned(On k, Vector3 at, Quaternion q) => (m, o, x, y, z) => k(m, at + q * o, q * x, q * y, q * z);
        static On Shift(On k, Vector3 by) => (m, o, x, y, z) => k(m, o + by, x, y, z);

        /// <summary>O encaixe na flange, igual ao das outras pontas: ocupa os primeiros 5 cm.</summary>
        static void Mount(On k)
        {
            At(k, Steel, default, -Y).Turn(Mold.Rough ? 12 : 36, (0, 0), (0, 0.047f), (0.001f, 0.049f), (0.012f, 0.049f), (0.014f, 0.047f), (0.014f, 0.034f), (0.05f, 0.034f), (0.05f, 0));
            if (!Mold.Rough) At(k, Bolt, default, -Y).Bolts(6, 0.0405f, 0.014f, 0.009f);
        }

        /// <summary>Um tubo fino de cor, por pontos.</summary>
        static void Hose(On k, string m, float r, float bend, params Vector3[] p) { if (!Mold.Rough) k(m, default, X, Y, Z).Pipe(r, bend, p); }

        // ---------- Rebitadora ----------

        /// <summary>Da flange ao cimo da chapa quando a bigorna encosta por baixo; grossura das duas chapas; curso do punção.</summary>
        public const float RivetLen = 0.374f, RivetSheets = 0.006f, RivetStroke = 0.044f, RivetThroat = 0.15f;
        /// <summary>Onde fica o punção recolhido (a origem dele é o nariz).</summary>
        public static readonly Vector3 RamAt = V(0, -RivetLen + RivetStroke, 0);

        /// <summary>O corpo: cilindro, cabeça e o C de aço que dá a volta à beira da chapa, com a bigorna por baixo.</summary>
        public static void Riveter(On k)
        {
            Mount(k);
            int n = Mold.Rough ? 10 : 28;
            At(k, Black, V(0, -0.05f, 0), -Y).Turn(n, (0, 0.03f), (0.004f, 0.052f), (0.118f, 0.052f), (0.122f, 0.048f), (0.122f, 0));
            Box(k, Gun, V(0, -0.212f, -0.0825f), 0.1f, 0.08f, 0.275f, 0.008f, 1);
            At(k, Metal, V(0, -0.252f, 0), -Y).Turn(n, (0, 0.027f), (0.026f, 0.027f), (0.032f, 0.02f), (0.04f, 0.02f), (0.04f, 0.013f));
            // O C: a espinha do lado do braço, e a perna de baixo, que entra por baixo da chapa.
            float back = -RivetThroat, low = -RivetLen - RivetSheets;
            Box(k, Gun, V(0, (-0.19f + low - 0.07f) / 2, back - 0.035f), 0.06f, -0.19f - low + 0.07f, 0.07f, 0.012f, 1);
            Box(k, Gun, V(0, low - 0.045f, (back - 0.07f + 0.03f) / 2), 0.06f, 0.05f, 0.03f - back + 0.07f, 0.012f, 1);
            foreach (int s in Sides) Bolts(k, V(s * 0.0505f, -0.212f, -0.07f), V(s * 0.0505f, -0.212f, 0.03f), 2, X * s, 0.014f);
            // A bigorna, com a cova onde o rebite se forma.
            At(k, Metal, V(0, low - 0.02f, 0), Y).Turn(n, (0, 0.02f), (0.012f, 0.02f), (0.014f, 0.014f), (0.02f, 0.014f), (0.02f, 0.006f), (0.018f, 0));
            // Duas mangueiras de óleo, do cilindro para o braço, e o tubo por onde chegam os rebites.
            foreach (int s in Sides)
            {
                At(k, Metal, V(s * 0.03f, -0.08f, -0.05f), -Z).Turn(10, (0, 0.009f), (0.016f, 0.009f), (0.018f, 0.006f), (0.018f, 0));
                Wire(k, 0.007f, 0.03f, V(s * 0.03f, -0.08f, -0.066f), V(s * 0.03f, -0.08f, -0.11f), V(s * 0.03f, 0.02f, -0.11f), V(s * 0.03f, 0.1f, -0.08f));
            }
            Hose(k, "RealClearTube", 0.006f, 0.04f, V(0.03f, -0.262f, 0.02f), V(0.08f, -0.24f, 0.04f), V(0.085f, -0.08f, 0.02f), V(0.07f, 0.08f, -0.03f));
            Label(k, Sign, V(0.0506f, -0.215f, 0.02f), X, 0.04f, 0.02f, Plaque);
        }

        /// <summary>O punção, com a origem no nariz: desce RivetStroke.</summary>
        public static void Ram(On k) => At(k, Shine, default, Y).Turn(14, (0, 0), (0, 0.007f), (0.004f, 0.009f), (0.02f, 0.009f), (0.022f, 0.012f), (RivetStroke + 0.03f, 0.012f));

        /// <summary>Um rebite já cravado, com a origem no cimo da chapa.</summary>
        public static void Rivet(On k) => At(k, Shine, default, Y).Turn(10, (0, 0.0075f), (0.002f, 0.0065f), (0.0035f, 0.004f), (0.004f, 0));

        /// <summary>A peça de amostra: uma chapa de alumínio e a tira que se lhe junta, ao comprido de Z, com a beira em x = 0.</summary>
        public static void RivetSheet(On k)
        {
            Box(k, Alu, V(0.21f, -RivetSheets * 0.75f, 0), 0.42f, RivetSheets / 2, 0.52f, 0.0005f, 0);
            Box(k, Alu, V(0.04f, -RivetSheets * 0.25f, 0), 0.08f, RivetSheets / 2, 0.52f, 0.0005f, 0);
        }

        // ---------- Rebarbadora ----------

        /// <summary>Da flange à ponta da lima; onde fica a lima (a origem dela é a ponta), que roda em Y.</summary>
        public const float BurrLen = 0.34f;

        public static void Deburrer(On k)
        {
            Mount(k);
            int n = Mold.Rough ? 10 : 28;
            At(k, Steel, V(0, -0.05f, 0), -Y).Turn(n, (0, 0.042f), (0.014f, 0.042f), (0.016f, 0.036f));
            // O fole: deixa a ponta ceder e seguir a beira da peça.
            if (Mold.Rough) At(k, Rubber, V(0, -0.066f, 0), -Y).Turn(n, (0, 0.036f), (0.04f, 0.036f));
            else At(k, Rubber, V(0, -0.066f, 0), -Y).Turn(n, (0, 0.03f), (0.005f, 0.038f), (0.01f, 0.03f), (0.015f, 0.038f), (0.02f, 0.03f), (0.025f, 0.038f), (0.03f, 0.03f), (0.035f, 0.038f), (0.04f, 0.03f));
            At(k, Black, V(0, -0.106f, 0), -Y).Turn(n, (0, 0.03f), (0.003f, 0.042f), (0.11f, 0.042f), (0.114f, 0.038f));
            At(k, Steel, V(0, -0.22f, 0), -Y).Turn(n, (0, 0.038f), (0.012f, 0.038f), (0.016f, 0.03f), (0.05f, 0.026f), (0.066f, 0.015f), (0.08f, 0.012f), (0.08f, 0.006f));
            // O ar entra de lado.
            At(k, Metal, V(0, -0.14f, -0.04f), -Z).Turn(10, (0, 0.009f), (0.016f, 0.009f), (0.018f, 0.006f), (0.018f, 0));
            Wire(k, 0.007f, 0.03f, V(0, -0.14f, -0.056f), V(0, -0.14f, -0.1f), V(0, 0, -0.11f), V(0, 0.09f, -0.08f));
            Label(k, Sign, V(0.0426f, -0.16f, 0), X, 0.03f, 0.015f, Plaque);
        }

        /// <summary>A lima de metal duro, com a origem na ponta.</summary>
        public static void Burr(On k)
        {
            At(k, Shine, default, Y).Turn(10, (0, 0.0015f), (0.006f, 0.006f), (0.02f, 0.0085f), (0.026f, 0.007f), (0.028f, 0.004f), (0.05f, 0.004f));
            if (!Mold.Rough) for (int i = 0; i < 6; i++) Bar(k, Steel, Quaternion.Euler(0, i * 60, 0) * V(0.004f, 0.005f, 0), Quaternion.Euler(0, i * 60 + 40, 0) * V(0.0088f, 0.024f, 0), 0.0012f, 0.0012f, 0);
        }

        /// <summary>Faíscas, com a origem onde a lima toca: saem para +X.</summary>
        public static void Sparks(On k)
        {
            for (int i = 0; i < 9; i++)
            {
                Vector3 d = (X + Y * (Dice(i, 4, 1) * 0.7f - 0.1f) + Z * (Dice(i, 4, 2) - 0.5f) * 0.9f).normalized;
                float from = 0.01f + Dice(i, 4, 3) * 0.05f;
                Rod(k, "RealInfra", d * from, d * (from + 0.012f + Dice(i, 4, 4) * 0.02f), 0.0007f, 4);
            }
        }

        /// <summary>A peça de amostra: uma argola de aço cortada a laser, com a origem em baixo.</summary>
        public const float RingHole = 0.1f, RingHigh = 0.03f;
        public static void Ring(On k) => At(k, "RealSheetIron", default, Y).Turn(Mold.Rough ? 16 : 48, (0, RingHole), (0, 0.2f), (RingHigh, 0.2f), (RingHigh, RingHole), (0, RingHole));

        /// <summary>Um bocado da rebarba da beira do furo (um dezasseis avos da volta), com a origem no meio do furo, em cima.</summary>
        public static void BurrEdge(On k)
        {
            for (int i = 0; i < 6; i++)
            {
                var q = Quaternion.Euler(0, (i + 0.5f) * 22.5f / 6, 0);
                Box(Turned(k, q * (X * (RingHole - 0.001f)), q * Quaternion.Euler(0, 0, Dice(i, 5, 1) * 30 - 15)), "RealSheetIron", V(0, 0.002f + Dice(i, 5, 2) * 0.002f, 0), 0.003f, 0.004f + Dice(i, 5, 2) * 0.004f, 0.006f, 0, 0);
            }
        }

        // ---------- Aparafusadora ----------

        /// <summary>Da flange à ponta da chave; onde entra o tubo dos parafusos.</summary>
        public const float ScrewLen = 0.42f, ScrewHigh = 0.05f;
        public static readonly Vector3 ScrewFeed = V(0.075f, -0.2f, 0);

        public static void Screwdriver(On k)
        {
            Mount(k);
            int n = Mold.Rough ? 10 : 24;
            At(k, Black, V(0, -0.05f, 0), -Y).Turn(n, (0, 0.03f), (0.004f, 0.036f), (0.16f, 0.036f), (0.164f, 0.032f));
            At(k, Steel, V(0, -0.214f, 0), -Y).Turn(n, (0, 0.032f), (0.03f, 0.032f), (0.034f, 0.026f), (0.07f, 0.026f), (0.074f, 0.02f));
            At(k, Black, V(0, -0.288f, 0), -Y).Turn(n, (0, 0.02f), (0.05f, 0.02f), (0.056f, 0.014f), (0.085f, 0.012f), (0.085f, 0.007f));
            // A boca por onde o parafuso chega, a meio do nariz, e o tubo transparente até à porta de entrada.
            Bar(k, Steel, V(0.015f, -0.3f, 0), V(0.05f, -0.265f, 0), 0.022f, 0.022f);
            Hose(k, "RealClearTube", 0.008f, 0.04f, V(0.05f, -0.265f, 0), V(0.075f, -0.24f, 0), ScrewFeed);
            Box(k, Alu, V(0.055f, -0.2f, 0), 0.06f, 0.016f, 0.03f, 0.003f, 1);
            // O cabo do motor.
            At(k, Dark, V(0, -0.09f, -0.036f), -Z).Turn(10, (0, 0.011f), (0.014f, 0.011f), (0.02f, 0.008f), (0.02f, 0));
            Wire(k, 0.006f, 0.03f, V(0, -0.09f, -0.056f), V(0, -0.09f, -0.1f), V(0, 0.02f, -0.11f), V(0, 0.09f, -0.08f));
            Label(k, Sign, V(0.0366f, -0.13f, 0), X, 0.03f, 0.05f, Plaque);
        }

        /// <summary>A chave, com a origem na ponta: roda em Y.</summary>
        public static void Driver(On k) => At(k, Shine, default, Y).Plate(Mold.Hex(0.007f, 0), 0, 0.05f, 0.0008f);

        /// <summary>Um parafuso de madeira, com a origem no cimo da cabeça.</summary>
        public static void Screw(On k) => At(k, Bolt, default, -Y).Turn(8, (0, 0.002f), (0, 0.0055f), (0.004f, 0.0025f), (ScrewHigh - 0.008f, 0.0022f), (ScrewHigh, 0));

        /// <summary>
        /// O alimentador de parafusos: uma taça que vibra, num poste, com a calha de saída. A origem é o pé do poste; a saída,
        /// de onde parte o tubo, fica em FeederOut.
        /// </summary>
        public static readonly Vector3 FeederOut = V(-0.2f, 0.31f, 0);
        public static void Feeder(On k)
        {
            int n = Mold.Rough ? 12 : 32;
            Box(k, Dark, V(0, 0.006f, 0), 0.2f, 0.012f, 0.2f, 0.003f, 1);
            foreach (int a in Sides) foreach (int e in Sides) Bolts(k, V(a * 0.08f, 0.012f, e * 0.08f), default, 1, Y, 0.012f);
            Box(k, Alu, V(0, 0.09f, 0), 0.06f, 0.16f, 0.06f, 0.004f, 1);
            At(k, Black, V(0, 0.17f, 0), Y).Turn(n, (0, 0.09f), (0.004f, 0.11f), (0.07f, 0.11f), (0.074f, 0.1f));
            // A taça, com a rampa em espiral por dentro e os parafusos ao monte.
            At(k, Inox, V(0, 0.244f, 0), Y).Turn(n, (0, 0.1f), (0.004f, 0.14f), (0.075f, 0.15f), (0.078f, 0.153f), (0.08f, 0.15f), (0.078f, 0.146f), (0.012f, 0.136f), (0.012f, 0));
            if (!Mold.Rough)
            {
                for (int i = 0; i < 3; i++) At(k, Inox, V(0, 0.262f + i * 0.018f, 0), Y).Turn(n, (0, 0.146f), (0, 0.126f), (0.002f, 0.126f), (0.002f, 0.146f));
                for (int i = 0; i < 40; i++)
                {
                    float a = Dice(i, 6, 1) * 6.283f, r = Mathf.Sqrt(Dice(i, 6, 2)) * 0.105f;
                    Vector3 p = V(Mathf.Cos(a) * r, 0.26f + Dice(i, 6, 3) * 0.006f, Mathf.Sin(a) * r), d = Quaternion.Euler(0, Dice(i, 6, 4) * 360, 0) * X;
                    Rod(k, Bolt, p - d * 0.012f, p + d * 0.012f, 0.0025f, 5);
                }
            }
            else At(k, Bolt, V(0, 0.258f, 0), Y).Turn(n, (0, 0.11f), (0.004f, 0.1f), (0.004f, 0));
            // A calha de saída, com o bloco que solta um parafuso de cada vez.
            Box(k, Inox, V(-0.16f, 0.312f, 0), 0.06f, 0.006f, 0.02f, 0.001f, 1);
            Box(k, Alu, V(-0.19f, 0.31f, 0), 0.03f, 0.036f, 0.034f, 0.004f, 1);
            At(k, Metal, FeederOut + X * 0.006f, -X).Turn(10, (0, 0.011f), (0.012f, 0.011f), (0.014f, 0.008f));
        }

        /// <summary>A peça de amostra: dois blocos de pinho, um em cima do outro, com a origem em baixo.</summary>
        public const float WoodHigh = 0.09f;
        public static void WoodPair(On k)
        {
            Box(k, "RealPine", V(0, WoodHigh / 2, 0), 0.14f, WoodHigh, 0.34f, 0.003f, 0);
            Box(k, "RealPine", V(0, WoodHigh * 1.5f, 0), 0.14f, WoodHigh, 0.34f, 0.003f, 0);
        }

        // ---------- Pinça macia ----------

        /// <summary>Da flange à ponta dos dedos fechados; onde nasce cada dedo (a distância do eixo e a altura) e quanto abre, em graus.</summary>
        public const float SoftLen = 0.272f, FingerOut = 0.056f, FingerTop = -0.09f, FingerOpen = 30, FingerHold = 15;
        const float FingerR = 0.2f, FingerFrom = -15, FingerTo = 40;

        public static void Soft(On k)
        {
            Mount(k);
            int n = Mold.Rough ? 12 : 32;
            At(k, Black, V(0, -0.05f, 0), -Y).Turn(n, (0, 0.034f), (0.004f, 0.06f), (0.012f, 0.06f));
            At(k, Steel, V(0, -0.062f, 0), -Y).Turn(n, (0, 0.06f), (0, 0.082f), (0.003f, 0.085f), (0.022f, 0.085f), (0.025f, 0.082f), (0.025f, 0));
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0, i * 90 + 45, 0);
                // O casquilho de onde nasce cada dedo, e a ligação do ar.
                At(k, Steel, q * V(FingerOut, -0.087f, 0), -Y).Turn(12, (0, 0.02f), (0.006f, 0.02f), (0.006f, 0));
                At(k, "RealBrass", q * V(0.086f, -0.074f, 0), q * X).Turn(8, (0, 0.006f), (0.01f, 0.006f), (0.012f, 0.004f), (0.012f, 0));
                Hose(k, Blue, 0.0035f, 0.02f, q * V(0.098f, -0.074f, 0), q * V(0.115f, -0.074f, 0), q * V(0.105f, -0.03f, 0), q * V(0.07f, -0.01f, 0), q * V(0.05f, 0.05f, 0));
            }
        }

        /// <summary>
        /// Um dedo de fole azul: a origem é onde nasce, cai para -Y e +X é o lado de fora. É curvo, com a ponta virada para dentro.
        /// Roda em Z: mais graus, mais aberto.
        /// </summary>
        public static void Finger(On k)
        {
            int ribs = Mold.Rough ? 4 : 10, n = Mold.Rough ? 6 : 12;
            float from = FingerFrom * Mathf.Deg2Rad, to = FingerTo * Mathf.Deg2Rad, step = (to - from) / ribs;
            for (int i = 0; i <= ribs; i++)
            {
                float a = from + i * step, h = FingerR * step / 2, r = Mathf.Lerp(0.021f, 0.016f, i / (float)ribs);
                Vector3 p = V(FingerR * (Mathf.Cos(a) - Mathf.Cos(from)), -FingerR * (Mathf.Sin(a) - Mathf.Sin(from)), 0), d = V(-Mathf.Sin(a), -Mathf.Cos(a), 0);
                if (i == ribs) At(k, Blue, p - d * h, d, Z).Turn(n, (0, r * 0.62f), (h, r), (2 * h, r * 0.85f), (2.6f * h, r * 0.4f), (2.75f * h, 0));
                else At(k, Blue, p - d * h, d, Z).Turn(n, (0, r * 0.62f), (h * 0.8f, r), (h * 1.2f, r), (2 * h, r * 0.62f));
            }
        }

        /// <summary>A peça de amostra: uma jarra de vidro, com a origem em baixo.</summary>
        public const float VaseHigh = 0.21f, VaseGrip = 0.05f;
        public static void Vase(On k)
        {
            int n = Mold.Rough ? 12 : 32;
            At(k, "RealWindow", default, Y).Turn(n, (0, 0), (0, 0.045f), (0.004f, 0.05f), (0.03f, 0.066f), (0.07f, 0.075f), (0.11f, 0.062f), (0.15f, 0.037f), (0.18f, 0.035f), (VaseHigh, 0.05f), (VaseHigh, 0.046f), (0.18f, 0.031f), (0.15f, 0.033f), (0.11f, 0.058f), (0.07f, 0.071f), (0.03f, 0.062f), (0.008f, 0.046f), (0.008f, 0));
        }

        // ---------- Óleo de corte ----------

        /// <summary>O depósito, com a origem no chão, ao meio; o vidro de nível fica na face +X. OilFull é a altura da coluna de óleo cheia.</summary>
        public const float OilFull = 0.2f;
        public static readonly Vector3 OilGauge = V(0.146f, 0.2f, 0.05f);

        public static void OilTank(On k)
        {
            foreach (int a in Sides) foreach (int e in Sides) Foot(k, a * 0.11f, e * 0.15f, 0.07f, 0.02f);
            Box(k, Inox, V(0, 0.27f, 0), 0.28f, 0.4f, 0.38f, 0.008f, 1);
            Box(k, Inox, V(0, 0.474f, 0), 0.3f, 0.012f, 0.4f, 0.003f, 1);
            // A bomba, de pé em cima da tampa, e a tampa de encher.
            At(k, Black, V(0, 0.48f, -0.07f), Y).Turn(Mold.Rough ? 10 : 24, (0, 0.05f), (0.012f, 0.05f), (0.016f, 0.062f), (0.13f, 0.062f), (0.134f, 0.058f), (0.15f, 0.058f), (0.16f, 0.05f), (0.16f, 0));
            Box(k, Black, V(0.066f, 0.56f, -0.07f), 0.04f, 0.06f, 0.06f, 0.006f, 0.5f);
            At(k, Yellow, V(0, 0.48f, 0.11f), Y).Turn(16, (0, 0.03f), (0.018f, 0.03f), (0.022f, 0.026f), (0.022f, 0));
            // O vidro de nível, entre dois encaixes.
            foreach (int e in Sides) Box(k, Steel, OilGauge + V(-0.003f, OilFull / 2 + e * (OilFull / 2 + 0.014f), 0), 0.02f, 0.022f, 0.026f, 0.003f, 0.6f);
            Rod(k, "RealClearTube", OilGauge, OilGauge + Y * OilFull, 0.009f, 10);
            // O óleo sai da bomba e segue para o braço, rente ao chão.
            At(k, Metal, V(-0.03f, 0.5f, -0.132f), -Z).Turn(10, (0, 0.01f), (0.018f, 0.01f), (0.02f, 0.007f), (0.02f, 0));
            Wire(k, 0.008f, 0.04f, V(-0.03f, 0.5f, -0.15f), V(-0.03f, 0.5f, -0.22f), V(-0.03f, 0.03f, -0.22f), V(-0.03f, 0.03f, -0.4f));
            Label(k, Sign, V(0.1406f, 0.36f, -0.08f), X, 0.07f, 0.035f, Plaque);
            Label(k, Sign, V(0.1406f, 0.2f, -0.08f), X, 0.06f, 0.06f, Danger);
        }

        /// <summary>O óleo dentro do vidro, com a origem em baixo: estica-se em Y conforme o que resta.</summary>
        public static void OilLevel(On k) => Rod(k, "RealOil", default, Y * OilFull, 0.0072f, 8);

        /// <summary>
        /// O bico, preso ao punho (origem no punho): uma abraçadeira, a mangueira de gomos azuis e a ponta laranja, apontada
        /// para a ponta da broca, que fica a tool da flange. O jato sai de OilMouth(tool).
        /// </summary>
        public static Vector3 OilMouth(float tool) => V(0.045f, -RobotArm.Flange - tool + 0.075f, 0.03f);
        public static void OilNozzle(On k, float tool)
        {
            float top = -RobotArm.Flange - 0.03f;
            Box(k, Black, V(0.07f, top, 0.03f), 0.05f, 0.03f, 0.04f, 0.004f, 0.5f);
            Vector3 a = V(0.1f, top, 0.03f), b = V(0.12f, top - (tool - 0.1f) * 0.55f, 0.03f), c = OilMouth(tool), tip = V(0, -RobotArm.Flange - tool, 0);
            int gomos = Mold.Rough ? 4 : 11;
            for (int i = 0; i <= gomos; i++)
            {
                float u = i / (float)gomos;
                Vector3 p = Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(b, c, u), u), d = (Vector3.Lerp(b, c, u) - Vector3.Lerp(a, b, u)).normalized;
                At(k, Blue, p - d * 0.012f, d).Turn(10, (0, 0.0085f), (0.006f, 0.0115f), (0.018f, 0.0115f), (0.024f, 0.0085f));
            }
            Vector3 aim = (tip - c).normalized;
            At(k, "RealTowerAmber", c, aim).Turn(10, (-0.006f, 0.007f), (0.014f, 0.003f), (0.014f, 0.0015f));
            Wire(k, 0.007f, 0.03f, V(0.07f, top + 0.015f, 0.03f), V(0.07f, top + 0.08f, 0.03f), V(0.06f, 0.06f, -0.02f));
        }

        /// <summary>O jato de óleo: um metro ao comprido de +Z, para esticar do bico à broca.</summary>
        public static void OilJet(On k) => Rod(k, "RealOil", default, Z, 0.0016f, 5);

        // ---------- Grampo de fixação ----------

        /// <summary>
        /// O grampo: assenta na mesa, debaixo do braço, com a origem ao meio, em baixo. Dois cilindros de ar, um de cada lado
        /// (ao comprido de Z), empurram os mordentes; dois calcadores rodam para cima da peça. JawOut é onde o mordente fica aberto.
        /// </summary>
        public const float ClampBase = 0.02f, JawOut = 0.25f, HoldAt = 0.1f, HoldHigh = 0.19f;
        public static readonly Vector3 HoldPost = V(-0.105f, 0, HoldAt);

        public static void Clamp(On k)
        {
            Box(k, Gun, V(0, ClampBase / 2, 0), 0.3f, ClampBase, 0.86f, 0.004f, 1);
            foreach (int e in Sides)
            {
                // O cilindro, com as tampas pretas, e as duas guias por onde corre o mordente.
                Box(k, Alu, V(0, ClampBase + 0.055f, e * 0.355f), 0.09f, 0.09f, 0.11f, 0.006f, 1);
                foreach (int a in Sides) Box(k, Black, V(0, ClampBase + 0.055f, e * (0.355f + a * 0.062f)), 0.096f, 0.096f, 0.014f, 0.006f, 0.5f);
                foreach (int a in Sides) Rod(k, Shine, V(a * 0.055f, ClampBase + 0.03f, e * 0.29f), V(a * 0.055f, ClampBase + 0.03f, e * 0.12f), 0.008f, 10);
                Box(k, Gun, V(0, ClampBase + 0.02f, e * 0.125f), 0.16f, 0.04f, 0.02f, 0.004f, 1);
                foreach (int a in Sides) Bolts(k, V(a * 0.13f, ClampBase, e * 0.4f), default, 1, Y, 0.016f);
                // As ligações do ar, com as mangueiras azuis.
                foreach (int a in Sides)
                {
                    At(k, "RealBrass", V(0, ClampBase + 0.1f, e * (0.355f + a * 0.03f)), Y).Turn(8, (0, 0.006f), (0.012f, 0.006f), (0.014f, 0.004f));
                    Hose(k, Blue, 0.004f, 0.025f, V(0, ClampBase + 0.112f, e * (0.355f + a * 0.03f)), V(0, ClampBase + 0.15f, e * (0.355f + a * 0.03f)), V(0.11f, ClampBase + 0.15f, e * (0.4f + a * 0.01f)), V(0.13f, ClampBase + 0.02f, e * (0.41f + a * 0.01f)));
                }
                // O poste do calcador.
                Vector3 post = V(HoldPost.x, 0, e * HoldPost.z);
                Box(k, Gun, post + Y * (ClampBase + 0.02f), 0.05f, 0.04f, 0.05f, 0.004f, 1);
                Rod(k, Shine, post + Y * ClampBase, post + Y * (ClampBase + HoldHigh + 0.03f), 0.011f, 12);
            }
        }

        /// <summary>Um mordente, com a origem na face que toca na peça, em baixo: a peça fica para +Z e o cilindro para -Z.</summary>
        public static void Jaw(On k)
        {
            Box(k, Alu, V(0, 0.05f, -0.006f), 0.12f, 0.08f, 0.012f, 0.002f, 1);
            Box(k, Black, V(0, 0.045f, -0.027f), 0.15f, 0.09f, 0.03f, 0.005f, 0.5f);
            Rod(k, Shine, V(0, 0.055f, -0.04f), V(0, 0.055f, -0.17f), 0.01f, 10);
        }

        /// <summary>Um calcador, com a origem no poste, à altura da peça: o braço sai para +X, com o batente de borracha por baixo. Roda em Y e desce.</summary>
        public static void HoldDown(On k)
        {
            Box(k, Alu, V(0.04f, 0.03f, 0), 0.13f, 0.03f, 0.036f, 0.004f, 1);
            At(k, Black, V(0.085f, 0.015f, 0), -Y).Turn(12, (0, 0.008f), (0.004f, 0.008f), (0.004f, 0.018f), (0.015f, 0.018f), (0.015f, 0));
            At(k, Bolt, V(0.085f, 0.045f, 0), Y).Nut(0, 0.016f, 0.008f);
            At(k, Bolt, V(0, 0.045f, 0), Y).Nut(0, 0.02f, 0.01f);
        }

        /// <summary>A peça de amostra: um bloco de madeira, com a origem em baixo.</summary>
        public const float BlockHigh = 0.12f, BlockLong = 0.3f;
        public static void Block(On k) => Box(k, "RealPine", V(0, BlockHigh / 2, 0), 0.14f, BlockHigh, BlockLong, 0.003f, 0);

        // ---------- Câmara no braço ----------

        /// <summary>A câmara, presa ao punho (origem no punho), à frente da ponta, a olhar para a peça. A luz fica em CamLight e o aviso em CamLed.</summary>
        public static readonly Vector3 CamAt = V(0, -RobotArm.Flange - 0.04f, 0.12f), CamLight = CamAt + V(0, -0.062f, 0.012f), CamLed = CamAt + V(0, 0.01f, 0.0335f);

        public static void ArmCamera(On k)
        {
            // A chapa que a prende à flange.
            Box(k, Alu, V(0, -RobotArm.Flange - 0.012f, 0.07f), 0.05f, 0.016f, 0.07f, 0.003f, 1);
            Box(k, Alu, CamAt + V(0, 0.02f, -0.038f), 0.06f, 0.06f, 0.012f, 0.003f, 1);
            foreach (int s in Sides) At(k, Bolt, V(s * 0.015f, -RobotArm.Flange - 0.004f, 0.06f), Y).Bolt(0.008f, s);
            Box(k, Black, CamAt, 0.062f, 0.07f, 0.064f, 0.006f, 0.5f);
            At(k, Black, CamAt - Y * 0.035f, -Y).Turn(16, (0, 0.022f), (0.02f, 0.022f), (0.022f, 0.02f), (0.022f, 0.016f));
            At(k, "RealLens", CamAt - Y * 0.056f, -Y).Turn(16, (0, 0.016f), (0.002f, 0.011f), (0.003f, 0));
            // A barra de luz, por baixo, à frente da lente.
            Box(k, Black, CamLight + V(0, 0.008f, 0.036f), 0.09f, 0.016f, 0.03f, 0.003f, 0.5f);
            Box(k, Alu, CamAt + V(0, -0.045f, 0.04f), 0.02f, 0.03f, 0.006f, 0.001f, 1);
            // Os dois cabos, que sobem para o braço.
            foreach (int s in Sides)
            {
                At(k, Metal, CamAt + V(s * 0.014f, 0.035f, -0.01f), Y).Turn(8, (0, 0.006f), (0.012f, 0.006f), (0.012f, 0));
                Wire(k, 0.004f, 0.025f, CamAt + V(s * 0.014f, 0.047f, -0.01f), CamAt + V(s * 0.014f, 0.09f, -0.01f), V(s * 0.02f, 0.02f, 0.07f), V(s * 0.02f, 0.09f, 0.05f));
            }
        }

        /// <summary>A luz acesa, com a origem em CamLight.</summary>
        public static void CamGlow(On k) => Box(k, "RealRing", V(0, -0.0005f, 0.036f), 0.08f, 0.002f, 0.022f, 0, 0);
        /// <summary>O aviso: verde se a peça está certa, vermelho se está errada. A origem é CamLed.</summary>
        public static void CamVerdict(On k, bool good) => At(k, good ? "RealLed" : "RealBeamRed", default, Z).Turn(10, (0, 0.006f), (0.002f, 0.005f), (0.003f, 0));

        /// <summary>A peça de amostra: uma placa de alumínio, com a origem em baixo.</summary>
        public const float PlateHigh = 0.02f;
        public static void PlateSample(On k) => Box(k, Alu, V(0, PlateHigh / 2, 0), 0.3f, PlateHigh, 0.36f, 0.003f, 0);
        /// <summary>Um furo, visto de cima: a origem é o cimo da peça.</summary>
        public static void Hole(On k, float r) => At(k, Black, Y * 0.0004f, Y).Turn(14, (0, r), (0.0002f, r * 0.9f), (0.0002f, 0));

        // ---------- Bancada ----------

        /// <summary>A bancada onde se mostram a trabalhar: tampo de aço a BenchHigh, de x = -0.42 a 0.3. Não é de nenhuma ponta.</summary>
        public const float BenchHigh = 0.7f, BenchNear = -0.42f, BenchFar = 0.3f;
        public static void Bench(On k)
        {
            float mid = (BenchNear + BenchFar) / 2, wide = BenchFar - BenchNear;
            Box(k, "RealSheetIron", V(mid, BenchHigh - 0.015f, 0), wide, 0.03f, 0.96f, 0.004f, 1);
            foreach (int a in Sides) foreach (int e in Sides)
            {
                Box(k, Yellow, V(mid + a * (wide / 2 - 0.05f), (BenchHigh - 0.03f + 0.06f) / 2, e * 0.42f), 0.06f, BenchHigh - 0.09f, 0.06f, 0.005f, 1);
                Foot(k, mid + a * (wide / 2 - 0.05f), e * 0.42f, 0.06f);
            }
            foreach (int e in Sides) Box(k, Yellow, V(mid, 0.2f, e * 0.42f), wide - 0.16f, 0.05f, 0.05f, 0.005f, 1);
            foreach (int a in Sides) Box(k, Yellow, V(mid + a * (wide / 2 - 0.05f), BenchHigh - 0.06f, 0), 0.05f, 0.05f, 0.78f, 0.005f, 1);
        }
    }
}
