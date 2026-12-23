using System.Collections.Generic;
using UnityEngine;
using On = Factory.RealGrab.On;

namespace Factory
{
    /// <summary>
    /// Três acessórios do braço para trabalhar vidro: disco de feltro, para polir chapa; almofada pequena numa junta de bola, para
    /// polir peças curvas; e ponta de diamante, para gravar. Estão no espaço da flange do punho e penduram para -Y, como os de
    /// RealGrab. Cada um tem o corpo, parado, o que cede ao encostar e, dentro disso, o que roda à volta de Y.
    /// Só dependem de Mold.
    /// </summary>
    public static class RealPolish
    {
        /// <summary>Da flange ao que encosta ao vidro, sem carregar.</summary>
        public const float FeltLen = 0.198f, PadLen = 0.2f, BitLen = 0.268f;
        /// <summary>Quanto a cabeça recua contra a mola, a trabalhar. A almofada não recua: inclina-se.</summary>
        public const float FeltGive = 0.006f, BitGive = 0.003f;
        /// <summary>Raio do que encosta.</summary>
        public const float FeltR = 0.075f, PadR = 0.025f;
        /// <summary>Onde acaba a mangueira do braço, no espaço da flange. Entra a direito, de cima para baixo.</summary>
        public static readonly Vector3 Plug = new Vector3(0.087f, 0, 0);

        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        const string Alu = "RealAlu", Inox = "RealSatin", Steel = "RealSteel", Dark = "RealFrame", Black = "RealBlack", Bolt = "RealBolt", Rubber = "RealRubber", Brass = "RealBrass",
            Air = "RealAir", Sign = "RealLabel", Felt = "RealFelt", Foam = "RealFoam", Tube = "RealClearTube", Paste = "RealPaste", Grit = "RealDiamond";

        /// <summary>Peças torneadas no eixo da ponta: aqui z é a distância à flange.</summary>
        internal static Mold Down(On k, string mat, float y = 0) => k(mat, Y * y, X, Z, -Y);

        internal static Vector3 Round(float turns, float r, float y) { float a = turns * Mathf.PI * 2; return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }

        /// <summary>Parafusos à volta, com a cabeça virada para fora.</summary>
        internal static void Around(On k, int count, float r, float y, float across, float from = 0)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 o = Round(from + i / (float)count, r, y), d = new Vector3(o.x, 0, o.z).normalized;
                k(Bolt, o, Vector3.Cross(Y, d), Y, d).Bolt(across, i * 1.7f);
            }
        }

        const float FeedLow = -0.06f, FeedTop = -0.019f;

        /// <summary>Caixa das ligações, ao lado do motor: por cima entra a mangueira do braço, com a corrente e o líquido.</summary>
        internal static void Feed(On k, float from)
        {
            k(Alu, new Vector3((from + 0.066f) / 2, 0, 0), X, Z, Y).Plate(Mold.Rect(0.066f - from, 0.036f, 0.003f), FeedLow + 0.008f, FeedTop - 0.008f, 0.0012f, 1);
            k(Dark, new Vector3(Plug.x, 0, 0), X, Z, Y).Plate(Mold.Rect(0.05f, 0.058f, 0.007f, 4), FeedLow, FeedTop, 0.002f, 1);
            RealGrab.Socket(k, Plug + Y * FeedTop);
            k(Dark, new Vector3(Plug.x + 0.025f, (FeedLow + FeedTop) / 2, 0), -Z, Y, X).Plate(Mold.Rect(0.05f, 0.034f, 0.004f), 0, 0.003f, 0.001f, 1);
            foreach (int a in Sides) foreach (int b in Sides) k(Bolt, new Vector3(Plug.x + 0.028f, (FeedLow + FeedTop) / 2 + b * 0.012f, a * 0.0205f), -Z, Y, X).Bolt(0.0046f, a + b);
            k(Sign, new Vector3(Plug.x + 0.0283f, (FeedLow + FeedTop) / 2, 0), Z, Y, X).Label(default, 0.02f, 0.02f, 0, new Rect(0, 0, 0.5f, 1));
        }

        /// <summary>Encaixe rápido: corpo preto e anel azul, por onde sai um tubo de raio r.</summary>
        static void Push(On k, Vector3 o, Vector3 dir, float r)
        {
            Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.x) > 0.9f ? Y : X).normalized, up = Vector3.Cross(dir, side);
            k(Black, o, side, up, dir).Turn(20, (0, 0), (0, r + 0.0028f), (0.0075f, r + 0.0028f), (0.0085f, r + 0.002f));
            k(Air, o, side, up, dir).Turn(20, (0.0082f, r + 0.0017f), (0.0108f, r + 0.0017f), (0.0114f, r + 0.0011f), (0.0114f, r * 0.9f));
        }

        // ---------- Disco de feltro ----------

        const float MotorR = 0.0525f, MotorEnd = 0.098f, Float = 0.126f, PostR = 0.033f;

        /// <summary>Corpo: motor de alumínio, as três guias por baixo e a saída da pasta de polir.</summary>
        public static void FeltBody(On k)
        {
            RealGrab.Neck(k, 0.016f, 0.04f);
            Down(k, Alu).Turn(72, (0.0145f, 0.036f), (0.0145f, 0.0475f), (0.0185f, 0.0518f), (0.0195f, MotorR), (0.029f, MotorR), (0.0294f, MotorR - 0.0011f), (0.0308f, MotorR - 0.0011f), (0.0312f, MotorR),
                (0.0865f, MotorR), (0.088f, MotorR - 0.0015f), (0.0885f, 0.0492f), (0.0965f, 0.0492f), (MotorEnd, 0.0477f), (MotorEnd, 0.014f));
            Around(k, 6, MotorR - 0.0002f, -0.0245f, 0.0056f, 1 / 12f);
            Around(k, 6, 0.049f, -0.0925f, 0.0048f, 1 / 12f);
            Feed(k, 0.048f);
            // Veio que leva a rotação ao disco, por dentro da mola.
            Down(k, Steel).Turn(28, (MotorEnd - 0.002f, 0.0125f), (Float + 0.03f, 0.0125f));
            for (int i = 0; i < 3; i++) k(Brass, Round(Third(i), PostR + 0.002f, 0), X, Z, -Y).Turn(22, (MotorEnd - 0.001f, 0.0088f), (0.1045f, 0.0088f), (0.106f, 0.0075f), (0.106f, 0.0046f));
            // Saída da pasta: um bloco com o bico virado para cima.
            k(Steel, new Vector3(-0.0505f, -0.058f, 0), Z, Y, -X).Plate(Mold.Rect(0.02f, 0.022f, 0.003f), 0, 0.0065f, 0.001f, 1).Turn(20, (0.006f, 0.0062f), (0.021f, 0.0062f));
            foreach (int s in Sides) k(Bolt, new Vector3(-0.057f, -0.058f + s * 0.0078f, -s * 0.0068f), Z, Y, -X).Bolt(0.0036f, s);
            k(Steel, new Vector3(PasteX, 0, 0), X, Z, Y).Turn(22, (-0.068f, 0), (-0.068f, 0.0072f), (-0.067f, 0.008f), (-0.0495f, 0.008f), (-0.0485f, 0.0072f)).Nut(-0.0488f, 0.0145f, 0.0055f, 0.4f);
            Push(k, new Vector3(PasteX, -0.0436f, 0), Y, 0.005f);
        }

        const float PasteX = -0.0735f;
        static float Third(int i) => i / 3f + 0.25f;

        /// <summary>O que recua: o prato flutuante, o anel de proteção em inox e o tubo da pasta, que desliza no encaixe de cima.</summary>
        public static void FeltHead(On k)
        {
            Down(k, Alu).Turn(56, (Float, 0.0135f), (Float, 0.041f), (Float + 0.0012f, 0.0424f), (Float + 0.0075f, 0.0424f), (Float + 0.0087f, 0.041f), (Float + 0.009f, 0.038f), (Float + 0.021f, 0.038f), (Float + 0.022f, 0.037f), (Float + 0.022f, 0.012f));
            Around(k, 9, 0.0378f, -Float - 0.0152f, 0.004f, 0.02f);
            for (int i = 0; i < 3; i++)
            {
                // Pino que entra na guia, com o bloco que o aperta, e um braço até ao anel.
                Vector3 o = Round(Third(i), PostR + 0.002f, 0), d = o.normalized, s = Vector3.Cross(Y, d);
                k(Steel, o, X, Z, -Y).Turn(16, (0.1f, 0.0045f), (Float, 0.0045f));
                k(Steel, o - Y * (Float - 0.0055f), s, d, Y).Plate(Mold.Rect(0.018f, 0.015f, 0.002f), -0.006f, 0.0055f, 0.001f, 1);
                k(Bolt, o - Y * Float + d * 0.0073f, s, Y, d).Bolt(0.0052f, i);
                float mid = (0.036f + GuardR) / 2;
                k(Steel, d * mid - Y * (Float + 0.0165f), s, d, Y).Plate(Mold.Rect(0.011f, GuardR - 0.0366f, 0), -0.002f, 0.002f, 0.0006f, 1);
                k(Bolt, d * (GuardR + 0.0001f) - Y * (Float + 0.0165f), s, Y, d).Bolt(0.0052f, i + 1);
            }
            // Anel de proteção: chapa de inox com as bordas quebradas, aberto por cima e por baixo.
            Down(k, Inox).Turn(88, (GuardTop, GuardR - 0.0004f), (GuardTop + 0.0004f, GuardR), (GuardEnd - 0.0004f, GuardR), (GuardEnd, GuardR - 0.0004f), (GuardEnd, GuardR - 0.0012f), (GuardEnd - 0.0004f, GuardR - 0.0016f), (GuardTop + 0.0004f, GuardR - 0.0016f), (GuardTop, GuardR - 0.0012f), (GuardTop, GuardR - 0.0004f));
            // Bico da pasta, preso ao anel e virado para o bordo do feltro.
            var way = new Vector3(0.26f, -1, 0).normalized;
            var nose = new Vector3(-0.0768f, -0.133f, 0);
            k(Steel, new Vector3(-GuardR + 0.0005f, -0.1385f, 0), Z, Y, -X).Plate(Mold.Rect(0.015f, 0.015f, 0.002f), 0, 0.006f, 0.0008f, 1);
            k(Steel, nose, Z, Vector3.Cross(way, Z), way).Turn(22, (0, 0), (0, 0.0065f), (0.001f, 0.0074f), (0.0155f, 0.0074f), (0.0165f, 0.0064f), (0.025f, 0.0034f), (0.0256f, 0.003f), (0.0256f, 0.0018f)).Nut(0.0035f, 0.0165f, 0.006f, 0.1f);
            Push(k, nose, -way, 0.005f);
            Vector3 last = nose - way * 0.004f;
            var run = new[] { new Vector3(PasteX, -0.052f, 0), new Vector3(PasteX, -0.014f, 0), new Vector3(-0.108f, -0.014f, 0), new Vector3(-0.108f, -0.082f, 0), nose - way * 0.026f, last };
            k(Tube, default, X, Y, Z).Pipe(0.005f, 0.015f, run);
            k(Paste, default, X, Y, Z).Pipe(0.0031f, 0.015f, run);
            // O fio de pasta que cai no feltro.
            Vector3 tip = nose + way * 0.0245f;
            k(Paste, tip, X, Z, -Y).Turn(12, (0, 0.0017f), (0.006f, 0.0013f), (FeltTop + tip.y - 0.0015f, 0.0016f), (FeltTop + tip.y + 0.0005f, 0.0045f));
        }

        const float GuardR = 0.066f, GuardTop = 0.119f, GuardEnd = 0.156f, FeltTop = 0.1685f;

        /// <summary>O que roda: pratos de aço e o disco de feltro, com 15 cm.</summary>
        public static void FeltDisc(On k)
        {
            Down(k, Steel).Turn(64, (Float + 0.02f, 0.022f), (0.154f, 0.022f), (0.154f, 0.0455f), (0.1548f, 0.0465f), (0.1583f, 0.0465f), (0.159f, 0.0458f), (0.1592f, 0.055f), (0.1602f, 0.0565f), (0.1625f, 0.0575f), (0.168f, 0.0575f), (FeltTop, 0.057f), (FeltTop + 0.001f, 0.056f));
            for (int i = 0; i < 6; i++) k(Bolt, Round(i / 6f, 0.0512f, -0.1594f), X, Z, Y).Bolt(0.0052f, i);
            // O feltro não fica direito: a borda ondula um pouco e o bordo é mole.
            int n = Mold.Rough ? 20 : 96;
            var line = new[] { (FeltTop, 0.05f), (FeltTop, 0.0695f), (FeltTop + 0.0012f, 0.0728f), (FeltTop + 0.004f, 0.0745f), (FeltTop + 0.009f, FeltR), (FeltTop + 0.02f, FeltR), (FeltLen - 0.0045f, 0.0746f), (FeltLen - 0.0014f, 0.073f), (FeltLen, 0.0695f), (FeltLen, 0.03f), (FeltLen, 0.0005f) };
            var rows = new Vector3[line.Length][];
            for (int i = 0; i < line.Length; i++)
            {
                rows[i] = new Vector3[n + 1];
                for (int j = 0; j <= n; j++)
                {
                    float a = j % n * Mathf.PI * 2 / n, r = line[i].Item2;
                    if (r > 0.06f) r += 0.00035f * Mathf.Sin(a * 5 + i) + 0.00025f * Mathf.Sin(a * 13 + i * 2.1f);
                    rows[i][j] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, line[i].Item1);
                }
            }
            Down(k, Felt).Loft(rows, p => new Vector3(p.x, p.y, (p.z - (FeltTop + FeltLen) / 2) * 6));
        }

        const float FeltSpring = Float - MotorEnd;
        /// <summary>A mola. O zero é onde encosta ao motor: ao recuar, estica-se a peça em y por FeltSpringScale.</summary>
        public static void FeltCoil(On k) => RealGrab.Coil(k, default, FeltSpring, 0.0225f, 0.0024f, 4);
        public static readonly Vector3 FeltSpringAt = Y * -MotorEnd;
        public static float FeltSpringScale(float give) => (FeltSpring - give) / FeltSpring;

        // ---------- Almofada para peças curvas ----------

        /// <summary>O centro da bola, no espaço da flange: PadArm roda à volta deste ponto.</summary>
        public static readonly Vector3 PadPivot = Y * -FeedPivot;
        /// <summary>Até onde a almofada se inclina sozinha, em graus, para qualquer lado.</summary>
        public const float PadLean = 6;
        // A bola está à altura a que o tubo sai da caixa: ao inclinar, o tubo só entra e sai do encaixe.
        const float FeedPivot = 0.0625f, Ball = 0.023f, SlimR = 0.0175f;

        /// <summary>Corpo: a caixa da bola, com o anel que a aperta e a borracha à volta.</summary>
        public static void PadBody(On k)
        {
            RealGrab.Neck(k, 0.016f, 0.04f);
            Down(k, Alu).Turn(64, (0.0145f, 0.036f), (0.0145f, 0.0435f), (0.0165f, 0.0455f), (0.0355f, 0.0455f), (0.0375f, 0.0445f), (0.046f, 0.0375f), (0.047f, 0.036f));
            Around(k, 6, 0.0453f, -0.0265f, 0.0058f, 1 / 12f);
            Down(k, Black).Turn(56, (0.0462f, 0.0372f), (0.0475f, 0.038f), (0.0545f, 0.0365f), (0.0562f, 0.0345f), (0.0566f, 0.0315f), (0.0562f, 0.0285f), (0.053f, 0.0225f));
            for (int i = 0; i < 12; i++) if (!Mold.Rough) { Vector3 o = Round(i / 12f, 0.0372f, -0.0508f), d = Round(i / 12f, 1, 0); k(Rubber, o, Vector3.Cross(Y, d), Y, d).Plate(Mold.Rect(0.0045f, 0.0062f, 0.001f), -0.001f, 0.0012f, 0.0004f); }
            Feed(k, 0.042f);
            Push(k, new Vector3(Plug.x, FeedLow + 0.002f, 0), -Y, 0.0032f);
        }

        /// <summary>O que se inclina, com a bola no zero: bola, motor fino, gola, fole e o tubo da pasta.</summary>
        public static void PadArm(On k)
        {
            var ball = new List<(float, float)>();
            for (int i = 0; i <= 14; i++) { float a = Mathf.Lerp(0.35f, Mathf.PI - 0.5f, i / 14f); ball.Add((-Mathf.Cos(a) * Ball, Mathf.Sin(a) * Ball)); }
            Down(k, Black).Turn(44, ball.ToArray());
            Down(k, Black).Turn(32, (0.0185f, 0.0115f), (0.0265f, 0.0115f), (0.0275f, 0.0125f), (0.0275f, 0.0155f));
            Down(k, Inox).Turn(48, (0.0272f, 0.0125f), (0.0272f, 0.0162f), (0.0285f, SlimR), (0.0515f, SlimR), (0.0518f, SlimR - 0.0007f), (0.0528f, SlimR - 0.0007f), (0.0531f, SlimR), (0.078f, SlimR), (0.0793f, 0.0163f), (0.0793f, 0.012f));
            var grip = new List<(float, float)> { (0.0788f, 0.0125f), (0.0788f, 0.0178f), (0.0796f, 0.0186f) };
            for (int i = 0; i < 4; i++) grip.AddRange(new[] { (0.0815f + i * 0.0028f, 0.0186f), (0.082f + i * 0.0028f, 0.0179f), (0.0827f + i * 0.0028f, 0.0179f), (0.0832f + i * 0.0028f, 0.0186f) });
            grip.AddRange(new[] { (0.0945f, 0.0186f), (0.0957f, 0.0174f), (0.0962f, 0.012f) });
            Down(k, Black).Turn(44, grip.ToArray());
            // Fole de borracha: deixa a almofada assentar.
            var soft = new List<(float, float)> { (0.0955f, 0.0105f) };
            for (int i = 0; i < 3; i++) soft.AddRange(new[] { (0.0968f + i * 0.0036f, 0.0118f), (0.0984f + i * 0.0036f, 0.0137f), (0.1f + i * 0.0036f, 0.0118f) });
            soft.Add((0.1085f, 0.0105f));
            Down(k, Rubber).Turn(36, soft.ToArray());
            // Tubo, com a braçadeira no motor e a agulha até ao bordo da almofada.
            float reach = Mathf.Lerp(Plug.x, 0.037f, 0.55f);
            var run = new[] { new Vector3(Plug.x, 0.004f, 0), new Vector3(Plug.x, -0.03f, 0), new Vector3(0.037f, -0.086f, 0), new Vector3(0.0325f, -0.103f, 0) };
            k(Tube, default, X, Y, Z).Pipe(0.0032f, 0.018f, run);
            k(Paste, default, X, Y, Z).Pipe(0.0019f, 0.018f, run);
            float level = Mathf.Lerp(-0.03f, -0.086f, 0.55f);
            Down(k, Black, level).Turn(40, (-0.0045f, SlimR - 0.0005f), (-0.0045f, SlimR + 0.002f), (-0.0037f, SlimR + 0.0028f), (0.0037f, SlimR + 0.0028f), (0.0045f, SlimR + 0.002f), (0.0045f, SlimR - 0.0005f));
            k(Black, new Vector3((SlimR + reach) / 2 + 0.001f, level, 0), X, Z, Y).Plate(Mold.Rect(reach - SlimR + 0.002f, 0.0075f, 0.001f), -0.003f, 0.003f, 0.0006f, 1);
            k(Black, new Vector3(reach, level, 0), X, Z, Y).Turn(20, (-0.0055f, 0.003f), (-0.0055f, 0.0058f), (0.0055f, 0.0058f), (0.0055f, 0.003f));
            k(Bolt, new Vector3(SlimR + 0.0085f, level, 0.0036f), X, Y, Z).Bolt(0.0036f, 0.3f);
            Vector3 way = new Vector3(-0.26f, -1, 0).normalized;
            k(Steel, new Vector3(0.0329f, -0.1005f, 0), Z, Vector3.Cross(way, Z), way).Turn(16, (0, 0), (0, 0.0044f), (0.0055f, 0.0044f), (0.0065f, 0.003f), (0.0072f, 0.0014f), (0.0165f, 0.0014f), (0.0165f, 0.0006f));
        }

        /// <summary>O que roda, com a bola no zero: cubo, espuma e a almofada de feltro, com 5 cm e a face um pouco abaulada.</summary>
        public static void PadDisc(On k)
        {
            const float end = PadLen - FeedPivot, top = end - 0.0155f;
            Down(k, Black).Turn(36, (0.1078f, 0.0105f), (0.1078f, 0.0145f), (0.109f, 0.0156f), (0.1115f, 0.0156f), (0.1125f, 0.0145f));
            Down(k, Foam).Turn(52, (0.1118f, 0.01f), (0.1118f, 0.0178f), (0.113f, 0.0206f), (0.1155f, 0.0226f), (0.119f, 0.0234f), (top - 0.001f, 0.0232f), (top + 0.001f, 0.022f));
            Down(k, Felt).Turn(60, (top - 0.0004f, 0.019f), (top, 0.0222f), (top + 0.0014f, 0.0242f), (top + 0.0038f, PadR), (end - 0.0075f, PadR), (end - 0.0048f, 0.0241f), (end - 0.0026f, 0.0218f), (end - 0.0012f, 0.0175f), (end - 0.0004f, 0.011f), (end, 0.004f), (end, 0));
        }

        // ---------- Ponta de diamante ----------

        const float NoseEnd = 0.151f, RingTop = 0.17f;

        /// <summary>Corpo: motor fino de aço, a pinça e o tubo da água, com a agulha virada para a ponta.</summary>
        public static void BitBody(On k)
        {
            RealGrab.Neck(k, 0.016f, 0.04f);
            Down(k, Steel).Turn(60, (0.0145f, 0.036f), (0.0145f, 0.0445f), (0.0157f, 0.0457f), (0.0245f, 0.0457f), (0.0257f, 0.0445f), (0.0257f, 0.036f));
            Around(k, 8, 0.0455f, -0.0201f, 0.005f, 1 / 16f);
            Down(k, Inox).Turn(64, (0.0255f, 0.0365f), (0.047f, 0.0365f), (0.0474f, 0.0355f), (0.0486f, 0.0355f), (0.049f, 0.0365f), (0.1065f, 0.0365f), (0.109f, 0.034f), (0.109f, 0.0245f), (0.1375f, 0.0245f));
            Down(k, Steel).Turn(56, (0.137f, 0.024f), (0.137f, 0.0258f), (0.138f, 0.0268f), (0.1485f, 0.0268f), (NoseEnd - 0.0005f, 0.0255f), (NoseEnd, 0.0245f), (NoseEnd, 0.008f));
            Around(k, 4, 0.0266f, -0.1434f, 0.0042f, 0.125f);
            Down(k, Steel).Turn(24, (NoseEnd - 0.001f, 0.0098f), (0.19f, 0.0098f));
            Feed(k, 0.034f);
            Push(k, new Vector3(Plug.x, FeedLow + 0.002f, 0), -Y, 0.0036f);
            var needle = new Vector3(0.0385f, -0.214f, 0);
            Vector3 way = (new Vector3(0.0035f, -BitLen + 0.004f, 0) - needle).normalized;
            const float hold = 0.123f;
            k(Tube, default, X, Y, Z).Pipe(0.0036f, 0.026f, new Vector3(Plug.x, -0.058f, 0), new Vector3(Plug.x, -0.142f, 0), new Vector3(0.05f, -0.196f, 0), needle + way * 0.003f);
            // Braçadeira que segura o tubo ao motor.
            Down(k, Black).Turn(44, (hold - 0.005f, 0.024f), (hold - 0.005f, 0.0265f), (hold - 0.004f, 0.0275f), (hold + 0.004f, 0.0275f), (hold + 0.005f, 0.0265f), (hold + 0.005f, 0.024f));
            k(Black, new Vector3((0.026f + Plug.x) / 2, -hold, 0), X, Z, Y).Plate(Mold.Rect(Plug.x - 0.026f, 0.009f, 0.001f), -0.0032f, 0.0032f, 0.0008f, 1);
            k(Black, new Vector3(Plug.x, -hold, 0), X, Z, Y).Turn(22, (-0.006f, 0.0034f), (-0.006f, 0.0064f), (0.006f, 0.0064f), (0.006f, 0.0034f));
            k(Bolt, new Vector3(0.037f, -hold, 0.0043f), X, Y, Z).Bolt(0.0042f, 0.5f);
            k(Steel, needle, Z, Vector3.Cross(way, Z), way).Turn(18, (0, 0), (0, 0.0049f), (0.007f, 0.0049f), (0.0082f, 0.0034f), (0.009f, 0.0014f), (0.047f, 0.0014f), (0.047f, 0.0007f));
        }

        /// <summary>O que recua: o anel serrilhado que regula a fundura e a manga, com os riscos da medida.</summary>
        public static void BitHead(On k)
        {
            const int teeth = 40;
            var knurl = new Vector2[Mold.Rough ? 14 : teeth * 2];
            for (int i = 0; i < knurl.Length; i++) { float a = i * Mathf.PI * 2 / knurl.Length; knurl[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (Mold.Rough || i % 2 == 0 ? 0.0245f : 0.0233f); }
            Down(k, Steel).Plate(knurl, RingTop, RingTop + 0.0062f, 0.0009f, 1);
            Down(k, Dark).Turn(44, (RingTop + 0.006f, 0.0205f), (RingTop + 0.0085f, 0.0205f), (RingTop + 0.0092f, 0.0198f), (RingTop + 0.0092f, 0.015f));
            Down(k, Inox).Turn(48, (RingTop + 0.0088f, 0.0158f), (0.2065f, 0.0158f), (0.2088f, 0.0135f), (0.2088f, 0.0085f));
            if (!Mold.Rough)
                for (int i = 0; i < 7; i++)
                {
                    float a = i % 3 == 0 ? 0.42f : 0.26f, z = 0.184f + i * 0.0028f;
                    foreach (float at in new[] { 1.5f * Mathf.PI, 0.5f * Mathf.PI }) k(Black, Y * -z, X, Z, -Y).Loft(new[] { Tick(at, a, -0.0002f), Tick(at, a, 0.0002f) }, p => new Vector3(p.x, p.y, 0));
                }
        }

        static Vector3[] Tick(float at, float half, float z)
        {
            var r = new Vector3[7];
            for (int i = 0; i < 7; i++) { float a = at + half * (i / 3f - 1); r[i] = new Vector3(Mathf.Cos(a) * 0.01588f, Mathf.Sin(a) * 0.01588f, z); }
            return r;
        }

        /// <summary>O que roda: a porca da pinça, o veio e o bico com grão de diamante.</summary>
        public static void BitPoint(On k)
        {
            Down(k, Steel).Turn(32, (0.206f, 0.0092f), (0.2098f, 0.0092f), (0.2102f, 0.0102f), (0.2205f, 0.0102f), (0.2225f, 0.0088f), (0.2285f, 0.0058f), (0.2293f, 0.005f), (0.2293f, 0.002f));
            Down(k, Steel).Plate(Mold.Hex(0.0188f, 0.2f), 0.2112f, 0.2172f, 0.0008f, 1);
            Down(k, Steel).Turn(20, (0.2285f, 0.003f), (0.2445f, 0.003f), (0.2462f, 0.0026f), (0.256f, 0.0016f), (0.2592f, 0.0015f));
            Down(k, Grit).Turn(20, (0.2588f, 0.0015f), (0.2593f, 0.0019f), (0.2632f, 0.0019f), (0.2662f, 0.0011f), (BitLen - 0.0002f, 0.0003f), (BitLen, 0));
        }

        const float BitSpring = RingTop - NoseEnd;
        /// <summary>A mola, como a do feltro.</summary>
        public static void BitCoil(On k) => RealGrab.Coil(k, default, BitSpring, 0.0135f, 0.0013f, 4);
        public static readonly Vector3 BitSpringAt = Y * -NoseEnd;
        public static float BitSpringScale(float give) => (BitSpring - give) / BitSpring;
    }
}
