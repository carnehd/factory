using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;
using static Factory.RealLift;
using static Factory.RealLine;

namespace Factory
{
    /// <summary>
    /// As seis peças da automatização. Três prendem-se a um troço de tapete (que anda ao comprido de Z) e não ocupam célula: o
    /// laser, o contador e a câmara, com o sensor, o poste e os mostradores do lado +X. As outras três ficam no chão, numa célula,
    /// viradas para +X: o leitor de pedidos, o semáforo com sirene e o botão.
    /// </summary>
    public static class RealSense
    {
        static On Turned(On k, Vector3 at, Quaternion q) => (m, o, x, y, z) => k(m, at + q * o, q * x, q * y, q * z);

        // ---------- Laser ----------

        /// <summary>Altura do raio: passa rente à borracha, para apanhar as peças mais baixas.</summary>
        public const float Ray = T + 0.07f;
        /// <summary>O fundo da caixa do sensor do laser e o do contador, e onde o raio bate no refletor, em x.</summary>
        public const float LaserBack = 0.476f, CountBack = Post1 - RealLine.Tube / 2, RayTo = -0.451f;
        /// <summary>De onde sai o raio de um sensor com o fundo em back.</summary>
        public static float RayFrom(float back) => back - 0.0478f;

        /// <summary>O laser: o sensor de um lado do tapete e o refletor do outro, mesmo em frente.</summary>
        public static void Laser(On k)
        {
            // Suporte do sensor: chapa com rasgos, aparafusada ao lado da armação.
            Box(k, Galva, V(0.479f, (T - 0.11f + Ray + 0.02f) / 2, 0), 0.003f, Ray - T + 0.13f, 0.04f, 0.001f, 1);
            Box(k, Galva, V(0.451f, T - 0.05f, 0), 0.058f, 0.028f, 0.04f, 0.001f, 1);
            Bolts(k, V(0.4806f, T - 0.035f, 0), V(0.4806f, T - 0.065f, 0), 2, X, 0.012f);
            Sensor(k, LaserBack, 0);
            Wire(k, 0.0035f, 0.02f, V(0.462f, Ray - 0.033f, 0), V(0.462f, Ray - 0.06f, 0.012f), V(0.462f, T - 0.09f, 0.036f), V(0.44f, T - 0.12f, 0.036f), V(0.42f, T - 0.13f, 0.036f));
            Mirror(k, 0);
        }

        /// <summary>A caixa do sensor, com o fundo em x = back: preta, com a faixa amarela e a janela vermelha virada para o tapete.</summary>
        static void Sensor(On k, float back, float z)
        {
            Box(k, Black, V(back - 0.023f, Ray, z), 0.046f, 0.066f, 0.03f, 0.004f, 0.4f);
            Box(k, Yellow, V(back - 0.017f, Ray - 0.004f, z), 0.014f, 0.05f, 0.0312f, 0.001f, 0.3f);
            Box(k, "RealTowerRedOff", V(back - 0.0465f, Ray, z), 0.002f, 0.042f, 0.022f, 0.0008f, 0);
            At(k, "RealLens", V(back - 0.0474f, Ray, z), -X).Turn(14, (0, 0.006f), (0.0006f, 0.0045f), (0.0008f, 0));
            At(k, "RealTowerAmberOff", V(back - 0.023f, Ray + 0.033f, z), Y).Turn(12, (0, 0.0075f), (0.003f, 0.0065f), (0.0045f, 0));
        }

        /// <summary>A luz de cima do sensor, acesa: há uma peça à frente.</summary>
        public static void SensorLit(On k, float back) => At(k, "RealTowerAmber", V(back - 0.023f, Ray + 0.033f, 0), Y).Turn(12, (0, 0.008f), (0.0032f, 0.007f), (0.0049f, 0));

        /// <summary>O refletor redondo, no seu suporte, do lado -X.</summary>
        static void Mirror(On k, float z)
        {
            Box(k, Galva, V(-0.461f, (T - 0.11f + Ray + 0.04f) / 2, z), 0.003f, Ray - T + 0.15f, 0.044f, 0.001f, 1);
            Box(k, Galva, V(-0.441f, T - 0.05f, z), 0.04f, 0.028f, 0.044f, 0.001f, 1);
            Bolts(k, V(-0.4626f, T - 0.035f, z), V(-0.4626f, T - 0.065f, z), 2, -X, 0.012f);
            At(k, Black, V(-0.4595f, Ray, z), X).Turn(24, (0, 0.034f), (0.009f, 0.034f), (0.0105f, 0.032f), (0.0105f, 0.0295f), (0.008f, 0.0295f));
            At(k, "RealTowerRedOff", V(-0.4595f, Ray, z), X).Turn(24, (0.008f, 0.0295f), (0.0085f, 0));
        }

        /// <summary>Um metro de raio, de 0 para -X: estica-se até ao refletor ou até à peça.</summary>
        public static void Beam(On k) { if (!Mold.Rough) Rod(k, "RealBeamRed", default, -X, 0.0011f, 6); }
        /// <summary>O ponto vermelho onde o raio bate, virado para +X.</summary>
        public static void Spot(On k) { if (!Mold.Rough) At(k, "RealBeamRed", default, X).Turn(10, (0.0004f, 0.005f), (0.0008f, 0)); }

        // ---------- Peças de amostra ----------

        /// <summary>Peças para passar no tapete, com a origem em baixo: um bloco de madeira, um cilindro de aço e um cubo vermelho.</summary>
        public static void Sample(On k, int kind)
        {
            if (kind == 0) Box(k, "RealPine", V(0, 0.1f, 0), 0.2f, 0.2f, 0.3f, 0.004f, 0);
            else if (kind == 1) At(k, Inox, default, Y).Turn(28, (0, 0), (0, 0.097f), (0.003f, 0.1f), (0.217f, 0.1f), (0.22f, 0.097f), (0.22f, 0));
            else Box(k, Red, V(0, 0.08f, 0), 0.16f, 0.16f, 0.16f, 0.004f, 0);
        }

        /// <summary>Onde o raio bate numa amostra que vai em z (o lado dela virado para +X), ou -1 se ela não o corta.</summary>
        public static float Hit(int kind, float z)
        {
            z = Mathf.Abs(z);
            return kind == 0 ? (z < 0.15f ? 0.1f : -1) : kind == 1 ? (z < 0.1f ? Mathf.Sqrt(0.01f - z * z) : -1) : z < 0.08f ? 0.08f : -1;
        }

        // ---------- Contador ----------

        /// <summary>Cimo do poste do contador, meio do mostrador e a inclinação dele, para se ler de cima.</summary>
        public const float CountTop = 1.2f;
        public static readonly Vector3 Display = V(0.44f, 1.285f, 0);
        public static readonly Quaternion Lean = Quaternion.Euler(0, 0, 15);
        public const float DigitStep = 0.046f, DigitHigh = 0.056f, DigitWide = 0.028f;
        static readonly Vector3 Glass = V(0.0362f, 0.02f, 0);
        /// <summary>Onde fica o algarismo i (0 é o das centenas), no espaço da máquina; roda-se com Lean.</summary>
        public static Vector3 DigitAt(int i) => Display + Lean * (Glass + V(0, 0, (i - 1) * DigitStep));

        /// <summary>O contador: poste ao lado do tapete, o sensor e o refletor, e a caixa com os três algarismos e o botão de pôr a zero.</summary>
        public static void Counter(On k)
        {
            Leg(k, 1, 0, CountTop);
            Box(k, Black, V(Post1, CountTop + 0.01f, 0), 0.056f, 0.03f, 0.056f, 0.003f, 0.4f);
            Sensor(k, CountBack, 0);
            Mirror(k, 0);
            Wire(k, 0.0035f, 0.015f, V(CountBack - 0.023f, Ray - 0.033f, 0), V(CountBack - 0.023f, Ray - 0.06f, 0), V(CountBack - 0.006f, Ray - 0.075f, 0.02f), V(CountBack - 0.006f, Ray - 0.075f, 0.036f));
            // Cabo do sensor ao mostrador, pelo lado do poste.
            Wire(k, 0.005f, 0.02f, V(Post1 - 0.02f, Ray - 0.075f, 0.038f), V(Post1, Ray, 0.039f), V(Post1, CountTop - 0.08f, 0.039f), V(Post1, CountTop + 0.03f, 0.03f));
            On d = Turned(k, Display, Lean);
            Box(d, Dark, default, 0.07f, 0.15f, 0.24f, 0.008f, 0.5f);
            Box(d, Black, V(0.0352f, 0.02f, 0), 0.002f, 0.08f, 0.172f, 0.0008f, 0);
            // Botão de pôr a zero.
            At(d, Steel, V(0.035f, -0.045f, 0), X).Turn(20, (0, 0.019f), (0.003f, 0.018f), (0.003f, 0));
            At(d, Black, V(0.035f, -0.045f, 0), X).Turn(20, (0.003f, 0.0145f), (0.008f, 0.014f), (0.0095f, 0.011f), (0.0095f, 0));
            foreach (int a in Sides) foreach (int b in Sides) Bolts(d, V(0.0352f, a * 0.062f, b * 0.107f), default, 1, X, 0.01f);
            Label(d, Sign, V(-0.0354f, 0, 0), -X, 0.06f, 0.03f, Plaque);
        }

        static readonly string[] Shapes = { "abcdef", "bc", "abged", "abgcd", "fgbc", "afgcd", "afgedc", "abc", "abcdefg", "abcdfg" };

        /// <summary>Os traços de um algarismo, com o meio em c, virados para +X.</summary>
        static void Segments(On k, Vector3 c, int n, string m, float lift)
        {
            if (Mold.Rough) return;
            const float h = DigitHigh, w = DigitWide, t = 0.0055f;
            foreach (char s in Shapes[n])
            {
                // Onde fica cada traço (altura e lado) e se está deitado.
                var (y, z, flat) = s == 'a' ? (h / 2, 0f, true) : s == 'g' ? (0f, 0f, true) : s == 'd' ? (-h / 2, 0f, true) : s == 'b' ? (h / 4, w / 2, false) : s == 'c' ? (-h / 4, w / 2, false) : s == 'e' ? (-h / 4, -w / 2, false) : (h / 4, -w / 2, false);
                k(m, c + V(lift, y, z), X, Y, Z).Plate(Mold.Rect(0.0006f, flat ? t : h / 2 - t - 0.002f, 0, 1), -(flat ? w - t - 0.002f : t) / 2, (flat ? w - t - 0.002f : t) / 2);
            }
        }

        /// <summary>Um algarismo aceso, com a origem no meio dele: põe-se em DigitAt, rodado com Lean.</summary>
        public static void Digit(On k, int n) => Segments(k, default, n, "RealBeamRed", 0.0005f);

        // ---------- Câmara ----------

        /// <summary>Fundo do braço da câmara (o mesmo do pórtico do separador) e o pé da coluna de luzes.</summary>
        public const float CamBeam = 1.52f;
        public static readonly Vector3 CamLamp = V(Post1, CamBeam + RealLine.Tube + 0.005f, 0);

        /// <summary>A câmara: poste ao lado do tapete e um braço até por cima do meio, com a câmara do separador virada para baixo.</summary>
        public static void Camera(On k)
        {
            float top = CamBeam + RealLine.Tube, y = CamBeam;
            Leg(k, 1, 0, top);
            Box(k, Black, V(Post1, top + 0.002f, 0), RealLine.Tube + 0.002f, 0.006f, RealLine.Tube + 0.002f, 0.002f, 0.4f);
            const float end = -0.09f, root = Post1 - RealLine.Tube / 2;
            Box(k, Yellow, V((root + end) / 2, y + RealLine.Tube / 2, 0), root - end, RealLine.Tube, RealLine.Tube - 0.002f, 0.006f, 1);
            Box(k, Black, V(end - 0.001f, y + RealLine.Tube / 2, 0), 0.004f, RealLine.Tube + 0.002f, RealLine.Tube, 0.002f, 0.4f);
            foreach (int e in Sides)
            {
                Vector3 o = V(root, y, e * (RealLine.Tube / 2 + 0.0002f));
                k(Black, o, -X, Y, Z * e).Plate(new[] { V2(-0.05f, 0.05f), V2(0.15f, 0.05f), V2(0.15f, 0.008f), V2(-0.008f, -0.15f), V2(-0.05f, -0.15f) }, 0, 0.005f, 0.0012f, 1);
                foreach (var (a, b) in new[] { (-0.03f, 0.03f), (0.05f, 0.03f), (0.13f, 0.03f), (-0.03f, -0.05f), (-0.03f, -0.13f) }) Bolts(k, o + V(-a, b, e * 0.005f), default, 1, Z * e, 0.015f);
            }
            // A câmara, igual à do separador: placa, corpo com aletas, objetiva e o aro da luz em três varões.
            Box(k, Black, V(0, y - 0.004f, 0), 0.13f, 0.01f, 0.09f, 0.002f, 0.8f);
            foreach (int a in Sides) foreach (int b in Sides) Bolts(k, V(a * 0.052f, y - 0.009f, b * 0.033f), default, 1, -Y, 0.012f);
            Box(k, Black, V(0, y - 0.052f, 0), 0.074f, 0.088f, 0.074f, 0.006f, 0.6f);
            if (!Mold.Rough) for (int i = 0; i < 6; i++) Box(k, Black, V(0, y - 0.024f - i * 0.0115f, 0), 0.082f, 0.004f, 0.082f, 0.001f, 0.6f);
            At(k, "RealGunmetal", V(0, y - 0.096f, 0), -Y).Turn(30, (0, 0.026f), (0.012f, 0.026f), (0.013f, 0.029f), (0.03f, 0.029f), (0.031f, 0.026f), (0.044f, 0.026f), (0.044f, 0.021f));
            At(k, "RealLens", V(0, y - 0.138f, 0), -Y).Turn(26, (0, 0.021f), (0.001f, 0));
            At(k, Black, V(0, y - 0.128f, 0), -Y).Turn(48, (0, 0.042f), (0, 0.094f), (0.005f, 0.1f), (0.024f, 0.1f), (0.026f, 0.098f), (0.026f, 0.092f), (0.022f, 0.091f));
            At(k, Black, V(0, y - 0.128f, 0), -Y).Turn(48, (0.022f, 0.048f), (0.026f, 0.047f), (0.026f, 0.042f), (0, 0.042f));
            At(k, "RealFoam", V(0, y - 0.15f, 0), -Y).Turn(48, (0, 0.047f), (0, 0.092f));
            for (int i = 0; i < 3; i++) { float a = i * Mathf.PI * 2 / 3 + 0.5f; Vector3 o = V(Mathf.Cos(a) * 0.05f, 0, Mathf.Sin(a) * 0.05f); Rod(k, Steel, o + Y * (y - 0.13f), o + Y * (y - 0.006f), 0.0045f, 10); }
            Signal(k, CamLamp);
            // Caixa de ligações no poste, e os cabos: para cima até à câmara, para baixo até debaixo do tapete.
            Box(k, Galva, V(Post1, 1, -RealLine.Tube / 2 - 0.027f), 0.06f, 0.13f, 0.054f, 0.004f, 0.6f);
            foreach (int a in Sides) foreach (int b in Sides) Bolts(k, V(Post1 + a * 0.022f, 1 + b * 0.055f, -RealLine.Tube / 2 - 0.054f), default, 1, -Z, 0.008f);
            Wire(k, 0.006f, 0.03f, V(Post1, 1.065f, -0.05f), V(Post1, 1.2f, -0.044f), V(Post1, y - 0.03f, -0.044f), V(0.44f, y + 0.03f, -0.044f), V(0.08f, y + 0.03f, -0.044f), V(0.05f, y - 0.05f, -0.04f), V(0.036f, y - 0.06f, -0.02f));
            Wire(k, 0.006f, 0.03f, V(Post1, 0.935f, -0.06f), V(Post1, 0.7f, -0.06f), V(Post1, T + 0.02f, -0.106f), V(0.44f, 0.28f, -0.106f), V(0.36f, 0.25f, -0.03f));
        }

        /// <summary>A luz do aro da câmara, acesa.</summary>
        public static void CameraRing(On k) => At(k, "RealRing", V(0, CamBeam - 0.1505f, 0), -Y).Turn(48, (-0.012f, 0.1016f), (0.004f, 0.1016f), (0.0052f, 0.1f), (0.0052f, 0.047f));

        // ---------- Leitor de pedidos ----------

        /// <summary>O pé da coluna de luzes, o canto de dentro da bandeja e a inclinação dela.</summary>
        public static readonly Vector3 ReadLamp = V(-0.085f, 1.38f, -0.07f), Tray = V(0.105f, 0.93f, 0);
        public static readonly Quaternion Slope = Quaternion.Euler(0, 0, -22);
        /// <summary>A folha vai de TrayIn a TrayOut ao longo da bandeja, no espaço dela.</summary>
        public const float TrayIn = 0.02f, TrayOut = 0.16f;

        /// <summary>O leitor de pedidos: pedestal no chão, ecrã inclinado e, por baixo, a boca que lê a folha pousada na bandeja.</summary>
        public static void Reader(On k)
        {
            Box(k, Dark, V(0, 0.006f, 0), 0.4f, 0.012f, 0.4f, 0.003f, 1);
            foreach (int a in Sides) foreach (int b in Sides) Bolts(k, V(a * 0.165f, 0.012f, b * 0.165f), default, 1, Y, 0.022f);
            Box(k, Yellow, V(-0.02f, 0.452f, 0), 0.17f, 0.88f, 0.22f, 0.006f, 1);
            Box(k, Dark, V(0.066f, 0.45f, 0), 0.004f, 0.8f, 0.15f, 0.002f, 1);
            Label(k, Sign, V(0.0684f, 0.32f, 0), X, 0.06f, 0.03f, Plaque);
            Label(k, Sign, V(0.0684f, 0.7f, 0), X, 0.05f, 0.05f, Danger);
            // A caixa da boca, com a janela do leitor por cima da bandeja.
            Box(k, Dark, V(0, 0.96f, 0), 0.21f, 0.14f, 0.3f, 0.008f, 0.6f);
            Box(k, Black, V(0.1055f, 0.975f, 0), 0.002f, 0.074f, 0.21f, 0.0005f, 0);
            Box(k, "RealTowerRedOff", V(0.107f, 0.995f, 0), 0.002f, 0.03f, 0.08f, 0.0008f, 0);
            On s = Turned(k, Tray, Slope);
            Box(s, Inox, V(0.09f, 0, 0), 0.19f, 0.004f, 0.2f, 0.001f, 0.5f);
            foreach (int e in Sides) Box(s, Inox, V(0.09f, 0.012f, e * 0.1f), 0.19f, 0.026f, 0.004f, 0.001f, 0.5f);
            Box(s, Inox, V(0.184f, 0.008f, 0), 0.004f, 0.018f, 0.2f, 0.001f, 0.5f);
            // Coluna de trás e o ecrã, inclinado para se ler de pé.
            Box(k, Yellow, V(-0.085f, 1.13f, 0), 0.04f, 0.5f, 0.22f, 0.005f, 1);
            Box(k, Dark, V(-0.03f, 1.06f, 0), 0.11f, 0.08f, 0.2f, 0.004f, 0.6f);
            On t = Turned(k, V(0, 1.22f, 0), Quaternion.Euler(0, 0, 25));
            Box(t, Dark, default, 0.08f, 0.34f, 0.46f, 0.01f, 0.6f);
            foreach (int e in Sides) Box(t, Yellow, V(-0.006f, 0, e * 0.233f), 0.084f, 0.33f, 0.006f, 0.002f, 1);
            Box(t, Black, V(0.0405f, 0, 0), 0.002f, 0.29f, 0.41f, 0.001f, 0);
            Label(t, Panel, V(0.0418f, 0, 0), X, 0.38f, 0.26f, Flow);
            Signal(k, ReadLamp);
            // A mangueira dos cabos, até ao chão.
            Wire(k, 0.016f, 0.07f, V(-0.1f, 0.14f, 0), V(-0.2f, 0.14f, 0), V(-0.3f, 0.03f, 0.04f), V(-0.46f, 0.03f, 0.04f));
            At(k, Black, V(-0.105f, 0.14f, 0), -X).Turn(16, (0, 0.026f), (0.03f, 0.026f), (0.034f, 0.02f), (0.034f, 0));
        }

        /// <summary>A janela do leitor, acesa.</summary>
        public static void ReaderLight(On k) => Box(k, "RealBeamRed", V(0.1078f, 0.995f, 0), 0.002f, 0.028f, 0.078f, 0, 0);
        /// <summary>A risca vermelha que passa pela folha, com a origem na bandeja: põe-se em Tray, rodada com Slope, e anda em x.</summary>
        public static void ReaderLine(On k) { if (!Mold.Rough) Box(k, "RealBeamRed", V(0, 0.0036f, 0), 0.003f, 0.0005f, 0.15f, 0, 0); }
        /// <summary>A folha do pedido, com o código, pousada na bandeja: a origem é o meio da face de baixo.</summary>
        public static void Order(On k) => Tag(k, 0.13f, 0.16f);

        // ---------- Semáforo com sirene ----------

        /// <summary>Cimo do poste do semáforo, o meio das três luzes (vermelha, amarela e verde) e o pé do farol.</summary>
        public const float StackHigh = 1.35f;
        public static readonly Vector3[] Lights = { V(0.076f, 1.805f, 0), V(0.076f, 1.63f, 0), V(0.076f, 1.455f, 0) };
        public static readonly Vector3 BeaconAt = V(0, 2.052f, 0);

        /// <summary>O semáforo: poste no chão, três luzes grandes viradas para +X, a sirene e o farol por cima.</summary>
        public static void Stack(On k)
        {
            Box(k, Yellow, V(0, 0.006f, 0), 0.24f, 0.012f, 0.24f, 0.003f, 1);
            foreach (int a in Sides) foreach (int b in Sides) Bolts(k, V(a * 0.09f, 0.012f, b * 0.09f), default, 1, Y, 0.022f);
            Box(k, Yellow, V(0, (0.012f + StackHigh) / 2, 0), 0.09f, StackHigh - 0.012f, 0.09f, 0.006f, 1);
            Box(k, Black, V(0, 1.63f, 0), 0.15f, 0.56f, 0.21f, 0.012f, 0.5f);
            for (int i = 0; i < 3; i++)
            {
                At(k, Black, Lights[i] - X * 0.001f, X).Turn(28, (0, 0.087f), (0.012f, 0.087f), (0.014f, 0.082f), (0.004f, 0.079f));
                At(k, Dim[i], Lights[i], X).Turn(28, (0.002f, 0.079f), (0.012f, 0.07f), (0.022f, 0.045f), (0.026f, 0));
                // A pala por cima de cada luz.
                Box(k, Black, Lights[i] + V(0.04f, 0.088f, 0), 0.08f, 0.004f, 0.17f, 0.001f, 0.5f);
            }
            // Caixa de ligações no poste e os cabos.
            Box(k, Galva, V(0.07f, 1.05f, 0), 0.05f, 0.16f, 0.12f, 0.004f, 0.6f);
            foreach (int a in Sides) foreach (int b in Sides) Bolts(k, V(0.095f, 1.05f + a * 0.068f, b * 0.048f), default, 1, X, 0.008f);
            Wire(k, 0.008f, 0.02f, V(0.07f, 1.13f, 0), V(0.07f, 1.2f, 0), V(0.056f, 1.28f, 0), V(0.056f, 1.36f, 0));
            Wire(k, 0.011f, 0.03f, V(0.07f, 0.97f, 0), V(0.07f, 0.9f, 0), V(0.058f, 0.8f, 0), V(0.058f, 0.05f, 0));
            Box(k, Black, V(0.058f, 0.03f, 0), 0.03f, 0.036f, 0.03f, 0.003f, 0.4f);
            // A sirene: o corpo, e a corneta virada para a frente.
            At(k, Black, V(0, 1.91f, 0), Y).Turn(20, (0, 0.05f), (0.12f, 0.05f), (0.13f, 0.04f), (0.13f, 0));
            At(k, Black, V(0.04f, 1.99f, 0), X).Turn(24, (0, 0.03f), (0.03f, 0.03f), (0.05f, 0.034f), (0.1f, 0.056f), (0.125f, 0.075f), (0.13f, 0.075f), (0.13f, 0.071f), (0.1f, 0.05f), (0.06f, 0.028f), (0.045f, 0.012f), (0.045f, 0));
            // O farol, apagado.
            At(k, Black, V(0, 2.04f, 0), Y).Turn(20, (0, 0.05f), (0.012f, 0.05f), (0.012f, 0));
            At(k, "RealTowerAmberOff", BeaconAt, Y).Turn(24, (0, 0.042f), (0.06f, 0.042f), (0.078f, 0.034f), (0.088f, 0.018f), (0.091f, 0));
        }

        /// <summary>Uma das três luzes acesa: 0 vermelha, 1 amarela, 2 verde.</summary>
        public static void StackGlow(On k, int i) => At(k, i == 0 ? "RealTowerRed" : i == 1 ? "RealTowerAmber" : "RealTowerGreen", Lights[i], X).Turn(28, (0.002f, 0.0797f), (0.0124f, 0.0706f), (0.0226f, 0.0455f), (0.0266f, 0));

        /// <summary>Meio farol aceso, com a origem em BeaconAt: roda em Y, como a luz de um farol rotativo.</summary>
        public static void Beacon(On k)
        {
            var o = new Vector2[14];
            for (int i = 0; i < 13; i++) { float a = i * Mathf.PI / 12; o[i] = V2(Mathf.Cos(a) * 0.0428f, Mathf.Sin(a) * 0.0428f); }
            o[13] = V2(0, -0.006f);
            At(k, "RealTowerAmber", default, Y).Plate(o, 0.002f, 0.064f, 0.002f);
        }

        // ---------- Botão ----------

        /// <summary>O meio da caixa do botão e a inclinação dela; no espaço da caixa, o botão, a luz e o seletor.</summary>
        public static readonly Vector3 Desk = V(0.02f, 0.98f, 0);
        public static readonly Quaternion DeskLean = Quaternion.Euler(0, 0, 50);
        const float Lid = 0.0485f;
        public static readonly Vector3 Push = V(Lid, -0.025f, -0.04f), Pilot = V(Lid, 0.06f, -0.04f), Knob = V(Lid, -0.005f, 0.05f);
        /// <summary>Um ponto da caixa no espaço da máquina.</summary>
        public static Vector3 DeskPoint(Vector3 p) => Desk + DeskLean * p;

        /// <summary>O botão: pedestal no chão e a caixa inclinada, com o botão verde grande, a luz branca e o seletor.</summary>
        public static void Button(On k)
        {
            Box(k, Yellow, V(0, 0.006f, 0), 0.22f, 0.012f, 0.18f, 0.003f, 1);
            foreach (int a in Sides) foreach (int b in Sides) Bolts(k, V(a * 0.085f, 0.012f, b * 0.065f), default, 1, Y, 0.02f);
            Box(k, Yellow, V(-0.01f, 0.5f, 0), 0.08f, 0.98f, 0.1f, 0.005f, 1);
            On d = Turned(k, Desk, DeskLean);
            Box(d, Cab, default, 0.09f, 0.21f, 0.21f, 0.008f, 0.6f);
            Box(d, Cab, V(0.0465f, 0, 0), 0.004f, 0.2f, 0.2f, 0.002f, 0.6f);
            foreach (int a in Sides) foreach (int b in Sides) Bolts(d, V(Lid, a * 0.087f, b * 0.087f), default, 1, X, 0.011f);
            At(d, Steel, Push, X).Turn(28, (0, 0.037f), (0.004f, 0.035f), (0.004f, 0));
            At(d, Steel, Pilot, X).Turn(20, (0, 0.017f), (0.004f, 0.016f), (0.004f, 0));
            At(d, "RealPaintWhite", Pilot, X).Turn(18, (0.004f, 0.012f), (0.008f, 0.011f), (0.011f, 0.006f), (0.012f, 0));
            At(d, Black, Knob, X).Turn(24, (0, 0.025f), (0.003f, 0.024f), (0.003f, 0));
            Label(d, Sign, V(Lid + 0.0003f, -0.08f, 0.045f), X, 0.05f, 0.025f, Plaque);
            // A mangueira dos cabos, da caixa ao pé.
            At(d, Black, V(0, -0.105f, 0), -Y).Turn(16, (0, 0.018f), (0.02f, 0.018f), (0.024f, 0.013f), (0.024f, 0));
            Wire(k, 0.011f, 0.03f, DeskPoint(V(0, -0.12f, 0)), DeskPoint(V(0, -0.17f, 0)), V(0.045f, 0.76f, 0), V(0.045f, 0.06f, 0));
            Box(k, Black, V(0.045f, 0.035f, 0), 0.032f, 0.046f, 0.032f, 0.003f, 0.4f);
        }

        /// <summary>A cabeça do botão verde, apagada ou acesa, com a origem em Push: carrega-se para -X dela.</summary>
        public static void ButtonCap(On k, bool lit) => At(k, lit ? "RealTowerGreen" : "RealTowerGreenOff", default, X).Turn(28, (0.002f, 0.03f), (0.013f, 0.03f), (0.019f, 0.025f), (0.022f, 0.012f), (0.023f, 0));
        /// <summary>A luz branca acesa, com a origem em Pilot.</summary>
        public static void ButtonPilot(On k) => At(k, "RealRing", default, X).Turn(18, (0.004f, 0.0124f), (0.0082f, 0.0114f), (0.0113f, 0.0064f), (0.0123f, 0));
        /// <summary>O seletor, com a origem em Knob: roda em X.</summary>
        public static void ButtonKnob(On k)
        {
            At(k, Black, default, X).Turn(20, (0.003f, 0.018f), (0.015f, 0.016f), (0.017f, 0.013f), (0.017f, 0));
            Box(k, Black, V(0.02f, 0.004f, 0), 0.01f, 0.036f, 0.009f, 0.002f, 0.3f);
            Box(k, "RealPaintWhite", V(0.0253f, 0.011f, 0), 0.0006f, 0.016f, 0.003f, 0, 0);
        }
    }
}
