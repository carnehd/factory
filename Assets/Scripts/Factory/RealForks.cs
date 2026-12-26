using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;
using static Factory.RealLift;

namespace Factory
{
    /// <summary>
    /// Elevador contínuo de garfos: os garfos andam sempre à roda, presos a duas correntes iguais e desviadas uma da outra, que os mantêm
    /// na horizontal. Sobem do lado da entrada (-Z) e descem do lado da saída. Em cada nível, dois pentes de rolos entram no poço: os
    /// garfos passam pelo meio dos rolos, levantam a peça ao subir e pousam-na ao descer. Tem os sítios e os movimentos do CarrierLift do
    /// jogo: 2 células de comprido por 2 de largo, com os pentes a recolher para fora, do lado de quem vê, até x = 1,5.
    /// </summary>
    public static class RealForks
    {
        /// <summary>Meia distância entre a subida e a descida, e raio das voltas das correntes.</summary>
        public const float W = 0.5f, Round = 0.18f;
        /// <summary>Quanto o pente anda para sair do poço, raio dos rolos dele e onde estão.</summary>
        public const float Out = 0.72f, R = 0.03f;
        public static readonly float[] Rollers = { -0.325f, -0.195f, -0.065f, 0.065f, 0.195f, 0.325f };
        /// <summary>
        /// Planos das duas correntes e onde o garfo se prende a cada uma, em (z, y). A de trás está 5 cm mais acima do que no modelo de
        /// hoje: com 30 cm, o eixo do garfo atravessava a roda de baixo da outra corrente.
        /// </summary>
        public const float ChainA = -0.5f, ChainB = -0.57f;
        public static readonly Vector2 PinA = new Vector2(0, -0.03f), PinB = new Vector2(0.13f, 0.35f);
        public const float Low = 0.14f;
        public const int Teeth = 22;
        const float Back = -0.74f, PostZ = 0.7f;

        public static float High(int levels) => (levels - 1) * Level + T + 0.95f;
        static float Tall(int levels) => High(levels) - Low - Round * 2;
        const float Flat = W * 2 - Round * 2, Bend = Mathf.PI * Round / 2;
        public static float Length(int levels) => 2 * Tall(levels) + 2 * Flat + 4 * Bend;
        /// <summary>Número certo de elos, aos pares, com o passo mais perto do dos dentes.</summary>
        public static int Links(int levels) => 2 * Mathf.RoundToInt(Length(levels) / (4 * Mathf.PI * Round / Teeth));
        public static float Pitch(int levels) => Length(levels) / Links(levels);

        /// <summary>Sítio no percurso, em (z, y): começa em baixo do lado da entrada, sobe, passa por cima e desce.</summary>
        public static Vector2 Place(float s, int levels)
        {
            float up = Tall(levels), y0 = Low + Round, y1 = High(levels) - Round, z = W - Round;
            s = Mathf.Repeat(s, Length(levels));
            Vector2 Arc(float cz, float cy, float from) { float a = from + s / Round; return new Vector2(cz + Mathf.Sin(a) * Round, cy + Mathf.Cos(a) * Round); }
            if (s < up) return new Vector2(-W, y0 + s);
            if ((s -= up) < Bend) return Arc(-z, y1, -Mathf.PI / 2);
            if ((s -= Bend) < Flat) return new Vector2(-z + s, y1 + Round);
            if ((s -= Flat) < Bend) return Arc(z, y1, 0);
            if ((s -= Bend) < up) return new Vector2(W, y1 - s);
            if ((s -= up) < Bend) return Arc(z, y0, Mathf.PI / 2);
            if ((s -= Bend) < Flat) return new Vector2(z - s, y0 - Round);
            s -= Flat;
            return Arc(-z, y0, Mathf.PI);
        }

        /// <summary>As oito rodas: sítio de cada uma e graus com que começa, para os dentes entrarem na corrente. Rodam todas à volta de X, ao mesmo tempo.</summary>
        public static (Vector3 at, float turn)[] Wheels(int levels)
        {
            float up = Tall(levels), p = Pitch(levels), y0 = Low + Round, y1 = High(levels) - Round, z = W - Round;
            var r = new (Vector3, float)[8];
            int i = 0;
            foreach (var (pin, x) in new[] { (PinA, ChainA), (PinB, ChainB) })
                foreach (var (cz, cy, from, s) in new[] { (-z, y1, -90f, up), (z, y1, 0f, up + Bend + Flat), (z, y0, 90f, 2 * up + 2 * Bend + Flat), (-z, y0, 180f, 2 * up + 3 * Bend + 2 * Flat) })
                    r[i++] = (new Vector3(x, cy + pin.y, cz + pin.x), from + (Mathf.Ceil(s / p) * p - s) / Round * Mathf.Rad2Deg);
            return r;
        }

        // ---------- O que está parado ----------

        /// <summary>Estrutura atrás das correntes: pilares, travessas, guias, apoios das rodas, motor em cima e quadro elétrico.</summary>
        public static void Body(On k, int levels)
        {
            float high = High(levels), top = high + 0.55f, y0 = Low + Round, y1 = high - Round;
            foreach (int s in Sides)
            {
                Box(k, Blue, V(Back, top / 2 + 0.012f, s * PostZ), 0.1f, top - 0.024f, 0.1f, 0.006f, 1);
                Box(k, Black, V(Back, top + 0.003f, s * PostZ), 0.094f, 0.008f, 0.094f, 0.003f, 0.3f);
                Sole(k, Blue, V(Back, 0, s * PostZ), 0.24f, 0.24f, 0.05f);
            }
            int bays = Mathf.Max(2, Mathf.RoundToInt(top / (Level / 2)));
            float bay = (top - 0.2f) / bays;
            for (int i = 0; i <= bays; i++)
            {
                float y = 0.1f + i * bay;
                Box(k, Blue, V(Back - 0.03f, y, 0), 0.03f, 0.07f, PostZ * 2 - 0.1f, 0.003f, 1);
                foreach (int s in Sides) { Box(k, Blue, V(Back - 0.049f, y, s * 0.63f), 0.008f, 0.13f, 0.13f, 0.001f, 1); Bolts(k, V(Back - 0.053f, y - 0.022f, s * 0.6f), V(Back - 0.053f, y + 0.022f, s * 0.6f), 2, -X, 0.016f); }
                if (i < bays)
                {
                    int d = i % 2 == 0 ? 1 : -1;
                    Vector3 a = V(Back - 0.056f, y + 0.045f, -d * 0.61f), b = V(Back - 0.056f, y + bay - 0.045f, d * 0.61f);
                    At(k, Blue, a, (b - a).normalized, X).Plate(Oblong(0.045f, 0.006f, 0.001f, 1), 0, (b - a).magnitude, 0.001f, 1);
                    foreach (var p in new[] { a, b }) Bolts(k, p - X * 0.003f, p - X * 0.003f, 1, -X, 0.017f);
                }
                if (i == 0 || i == bays) continue;
                // Esquadros que seguram as guias das duas correntes.
                foreach (var (pin, x) in new[] { (PinA, ChainA), (PinB, ChainB) })
                    foreach (int s in Sides)
                    {
                        float z = s * (W - 0.05f) + pin.x;
                        Box(k, Galva, V((x + Back) / 2 + 0.004f, y, z), x - Back + 0.008f, 0.05f, 0.005f, 0.001f, 1);
                        Box(k, Galva, V(Back + 0.0135f, y, z), 0.006f, 0.05f, 0.05f, 0.001f, 1);
                        Bolts(k, V(x - 0.012f, y, z - s * 0.003f), V(x - 0.012f, y, z - s * 0.003f), 1, Z * -s, 0.012f);
                    }
            }
            // Guias por dentro das retas: perfil de aço com uma régua de plástico branco onde a corrente encosta.
            foreach (var (pin, x) in new[] { (PinA, ChainA), (PinB, ChainB) })
                foreach (int s in Sides)
                {
                    float mid = (y0 + y1) / 2 + pin.y, len = y1 - y0 - 0.1f;
                    Box(k, Galva, V(x, mid, s * (W - 0.042f) + pin.x), 0.03f, len, 0.012f, 0.001f, 1);
                    Box(k, "RealPaintWhite", V(x, mid, s * (W - 0.03f) + pin.x), 0.013f, len + 0.01f, 0.015f, 0.003f, 0);
                }
            // Travessas que levam os apoios das rodas.
            foreach (float y in new[] { y0, y1 })
                foreach (var (pin, x) in new[] { (PinA, ChainA), (PinB, ChainB) })
                {
                    Box(k, Blue, V(Back + 0.02f, y + pin.y, 0), 0.05f, 0.09f, PostZ * 2 - 0.1f, 0.004f, 1);
                    foreach (int s in Sides)
                    {
                        Vector3 c = V(Back + 0.045f, y + pin.y, s * (W - Round) + pin.x);
                        k("RealMotorGrey", c, Z, Y, X).Plate(Oblong(0.112f, 0.086f, 0.02f, 4), 0, 0.012f, 0.002f, 0.8f);
                        At(k, "RealMotorGrey", c, X).Turn(28, (0.012f, 0.042f), (0.03f, 0.036f), (0.032f, 0.034f), (0.032f, 0));
                        foreach (int e in Sides) Bolts(k, c + V(0.012f, 0, e * 0.044f), c + V(0.012f, 0, e * 0.044f), 1, X, 0.013f);
                        Rod(k, Shine, V(Back + 0.07f, c.y, c.z), V(x + 0.014f, c.y, c.z), 0.018f, 20);
                    }
                }
            Drive(k, V(Back - 0.045f, y1 + PinB.y, W - Round + PinB.x), top);
            if (!Mold.Rough) return;
            foreach (var (pin, x) in new[] { (PinA, ChainA), (PinB, ChainB) })
            {
                foreach (int s in Sides) k(Steel, V(x, 0, s * W + pin.x), X, Z, Y).Plate(Mold.Rect(0.026f, 0.036f, 0), y0 + pin.y, y1 + pin.y);
                foreach (float y in new[] { Low, high }) Box(k, Steel, V(x, y + pin.y, pin.x), 0.026f, 0.036f, Flat, 0, 0);
            }
        }

        /// <summary>Motor com redutor na roda de cima da corrente de trás, e o quadro elétrico com o cabo até lá.</summary>
        static void Drive(On k, Vector3 m, float top)
        {
            const string paint = "RealMotorBlue";
            Rod(k, Shine, m + X * 0.09f, m - X * 0.03f, 0.018f, 20);
            Box(k, Steel, m - X * 0.012f, 0.012f, 0.21f, 0.23f, 0.002f, 1);
            k(paint, m - X * 0.1f, Z, Y, X).Plate(Oblong(0.2f, 0.19f, 0.036f, 5), -0.08f, 0.08f, 0.011f, 0.7f);
            if (!Mold.Rough) for (int i = -2; i <= 2; i++) foreach (int s in Sides) k(paint, m + V(-0.1f + i * 0.03f, 0, s * 0.1f), Z * s, Y, X).Plate(new[] { new Vector2(-0.004f, -0.075f), new Vector2(0.007f, -0.066f), new Vector2(0.007f, 0.066f), new Vector2(-0.004f, 0.075f) }, -0.003f, 0.003f);
            foreach (int s in Sides) foreach (int e in Sides) Bolts(k, m + V(-0.018f, s * 0.088f, e * 0.1f), m + V(-0.018f, s * 0.088f, e * 0.1f), 1, -X, 0.013f);
            Label(k, Sign, m + V(-0.1f, 0.02f, 0.1075f), Z, 0.05f, 0.025f, Plaque);
            Motor(k, paint, "RealGrilleBlue", m - X * 0.31f, -X, 0.08f, 0.27f, 0);
            Vector3 c = V(-0.76f, 1.35f, 0.825f);
            Board(k, c, 0.14f);
            foreach (float h in new[] { -0.17f, 0.17f }) Box(k, Galva, V(Back, c.y + h, 0.753f), 0.1f, 0.03f, 0.008f, 0.001f, 1);
            Box(k, Galva, V(-0.75f, (1.58f + m.y) / 2, 0.767f), 0.044f, m.y - 1.58f, 0.032f, 0.002f, 1);
            if (!Mold.Rough) for (float y = 1.9f; y < m.y - 0.2f; y += 0.6f) Box(k, Galva, V(-0.75f, y, 0.767f), 0.047f, 0.02f, 0.035f, 0.001f, 1);
            Wire(k, 0.008f, 0.04f, V(-0.75f, m.y - 0.02f, 0.767f), V(-0.75f, m.y + 0.16f, 0.767f), V(-1.0f, m.y + 0.19f, 0.6f), V(m.x - 0.29f, m.y + 0.19f, m.z), V(m.x - 0.29f, m.y + 0.1f, m.z));
        }

        /// <summary>O que cada nível tem: batente, semáforo, número, rolos de passagem, calhas dos pentes, guardas, rede e fixação ao piso.</summary>
        public static void Floor(On k, int level, int levels)
        {
            float y = level * Level;
            Number(k, level, y, -1.06f);
            Gate(k, y, -1, -1.06f);
            foreach (int s in Sides)
            {
                // Rolo fixo entre a ponta do tapete e o pente, com os apoios.
                Vector3 o = V(0, y + T - R, s * 0.93f);
                At(k, "RealRoll", o, X).Turn(32, (-0.405f, 0.011f), (-0.405f, R - 0.003f), (-0.402f, R), (0.402f, R), (0.405f, R - 0.003f), (0.405f, 0.011f));
                Rod(k, Steel, o - X * 0.424f, o + X * 0.424f, 0.009f, 12);
                foreach (int x in Sides)
                {
                    Box(k, Blue, V(x * 0.424f, y + T - 0.066f, s * 0.945f), 0.008f, 0.12f, 0.09f, 0.002f, 1);
                    Bolts(k, V(x * 0.428f, o.y, o.z), V(x * 0.428f, o.y, o.z), 1, X * x, 0.016f);
                    // No rés do chão os apoios vão ao piso; em cima, à borda da laje.
                    Box(k, Blue, V(x * 0.41f, y + (T - 0.12f) / 2, s * 0.965f), 0.04f, T - 0.12f, 0.04f, 0.003f, 1);
                    if (level == 0) Box(k, Steel, V(x * 0.41f, y + 0.005f, s * 0.965f), 0.09f, 0.01f, 0.07f, 0.002f, 1);
                    else Box(k, Steel, V(x * 0.41f, y - 0.05f, s * 0.985f), 0.07f, 0.1f, 0.012f, 0.002f, 1);
                }
                // Mesa por onde o pente corre: duas calhas com varão polido e o cilindro sem haste ao meio.
                foreach (int e in Sides)
                {
                    float z = s * W + e * 0.3f;
                    Box(k, Blue, V(0.93f, y + T - 0.212f, z), 0.86f, 0.044f, 0.04f, 0.003f, 1);
                    Box(k, Alu, V(0.93f, y + T - 0.185f, z), 0.85f, 0.012f, 0.022f, 0.002f, 1);
                    Rod(k, Shine, V(0.505f, y + T - 0.168f, z), V(1.355f, y + T - 0.168f, z), 0.012f, 18);
                    Bolts(k, V(0.56f, y + T - 0.19f, z - 0.016f), V(1.3f, y + T - 0.19f, z - 0.016f), 3, Y, 0.009f);
                    foreach (float x in new[] { 0.64f, 1.3f })
                    {
                        Box(k, Blue, V(x, y + (T - 0.234f) / 2, z), 0.05f, T - 0.234f, 0.05f, 0.004f, 1);
                        Box(k, Blue, V(x, y + 0.005f, z), 0.11f, 0.01f, 0.11f, 0.002f, 1);
                        Bolts(k, V(x - 0.04f, y + 0.01f, z - 0.04f), V(x + 0.04f, y + 0.01f, z + 0.04f), 2, Y, 0.013f);
                    }
                }
                foreach (float x in new[] { 0.64f, 1.3f }) Box(k, Blue, V(x, y + T - 0.22f, s * W), 0.04f, 0.03f, 0.56f, 0.003f, 1);
                Box(k, Alu, V(0.93f, y + T - 0.186f, s * W), 0.8f, 0.042f, 0.05f, 0.004f, 1);
                Box(k, Black, V(0.93f, y + T - 0.1645f, s * W), 0.79f, 0.002f, 0.014f, 0, 0);
                foreach (int e in Sides)
                {
                    Box(k, Black, V(0.93f + e * 0.412f, y + T - 0.186f, s * W), 0.028f, 0.05f, 0.056f, 0.004f, 0.4f);
                    if (!Mold.Rough) k("RealAir", default, X, Y, Z).Pipe(0.0035f, 0.03f, V(0.93f + e * 0.412f, y + T - 0.19f, s * (W - 0.028f)), V(0.93f + e * 0.412f, y + T - 0.19f, s * (W - 0.08f)), V(0.93f + e * 0.36f, y + T - 0.246f, s * (W - 0.12f)), V(1.27f, y + T - 0.246f, s * (W - 0.12f)), V(1.27f, y + 0.03f, s * (W - 0.12f)));
                }
                if (level > 0)
                {
                    Box(k, Steel, V(-1.14f, y - 0.05f, s * 0.965f), 0.05f, 0.05f, 0.06f, 0.002f, 1);
                    Box(k, Steel, V(-1.14f, y - 0.06f, s * 0.995f), 0.1f, 0.1f, 0.01f, 0.001f, 1);
                    Box(k, Steel, V(Back, y - 0.07f, s * 0.873f), 0.06f, 0.06f, 0.246f, 0.002f, 1);
                    Box(k, Steel, V(Back, y - 0.07f, s * 0.995f), 0.14f, 0.12f, 0.01f, 0.001f, 1);
                    foreach (int e in Sides) Bolts(k, V(Back + e * 0.05f, y - 0.035f, s * 0.99f), V(Back + e * 0.05f, y - 0.105f, s * 0.99f), 2, -Z * s, 0.013f);
                }
                Rail(k, V(0.7f, y, s * 1.06f), V(1.5f, y, s * 1.06f), true, false);
            }
            Rail(k, V(1.5f, y, -1.06f), V(1.5f, y, 1.06f));
            // Atrás, rede a toda a largura; no último nível é baixa, por causa do motor.
            Net(k, -1.14f, y, 0.93f, level == levels - 1 ? 1.1f : 2);
        }

        // ---------- O que mexe ----------

        /// <summary>Roda dentada das correntes, com o eixo em X e um vale virado para cima.</summary>
        public static void Wheel(On k) => Sprocket(k, default, X, -Z, Round, Teeth, 0.013f);

        /// <summary>Cinco garfos em consola com encosto, e a chapa que os prende às duas correntes. A origem é o cimo dos garfos, ao meio.</summary>
        public static void Fork(On k)
        {
            for (int i = -2; i <= 2; i++)
            {
                // Garfo que afina para a ponta, com uma tira de borracha em cima para a peça não escorregar.
                k(Yellow, V(0, 0, i * 0.13f), X, Y, Z).Plate(new[] { new Vector2(-0.455f, -0.06f), new Vector2(-0.3f, -0.058f), new Vector2(0.34f, -0.026f), new Vector2(0.36f, -0.018f), new Vector2(0.36f, -0.0075f), new Vector2(-0.455f, -0.0075f) }, -0.014f, 0.014f, 0.002f, 1);
                if (!Mold.Rough) Box(k, Rubber, V(0.0f, -0.0038f, i * 0.13f), 0.66f, 0.0075f, 0.021f, 0.0015f, 0);
            }
            Box(k, Yellow, V(-0.452f, -0.031f, 0), 0.026f, 0.062f, 0.6f, 0.004f, 1);
            foreach (int s in Sides)
            {
                Box(k, Yellow, V(-0.443f, 0.14f, s * 0.22f), 0.012f, 0.3f, 0.034f, 0.002f, 1);
                if (Mold.Rough) continue;
                Box(k, Rubber, V(-0.4355f, 0.15f, s * 0.22f), 0.003f, 0.24f, 0.022f, 0.001f, 0);
            }
            Box(k, Yellow, V(-0.444f, 0.28f, 0), 0.012f, 0.034f, 0.474f, 0.002f, 1);
            // Chapa de suspensão, recortada, com um eixo para cada corrente.
            k(Yellow, V(-0.4575f, 0, 0), Z, Y, X).Plate(new[] { new Vector2(-0.05f, -0.062f), new Vector2(0.06f, -0.062f), new Vector2(0.175f, 0.3f), new Vector2(0.172f, 0.38f), new Vector2(0.15f, 0.4f), new Vector2(0.105f, 0.4f), new Vector2(0.08f, 0.38f), new Vector2(-0.055f, 0.02f) }, -0.006f, 0.006f, 0.0015f, 1);
            foreach (var (pin, x) in new[] { (PinA, ChainA), (PinB, ChainB) })
            {
                Vector3 c = V(-0.4635f, pin.y, pin.x);
                At(k, Steel, c, -X).Turn(20, (0, 0.027f), (0.008f, 0.026f), (0.01f, 0.018f), (0.01f, 0));
                Rod(k, Shine, c, V(x - 0.018f, pin.y, pin.x), 0.011f, 16);
                At(k, Steel, V(x - 0.018f, pin.y, pin.x), -X).Turn(16, (0, 0.017f), (0.004f, 0.017f), (0.005f, 0.015f), (0.005f, 0));
                At(k, Bolt, V(-0.4515f, pin.y, pin.x), X).Bolt(0.02f, x);
            }
        }

        /// <summary>
        /// Travessa de um pente, sem os rolos: laranja à entrada e verde à saída. A origem é o cimo dos rolos, no meio do poço; o pente
        /// recolhe para +X.
        /// </summary>
        public static void Comb(On k, bool output)
        {
            string paint = output ? "RealPaintGreen" : "RealPaintOrange";
            Box(k, paint, V(0.465f, -0.04f, 0), 0.036f, 0.08f, 0.76f, 0.004f, 1);
            // Chumaceiras dos rolos, que só estão presos deste lado.
            foreach (float z in Rollers)
            {
                k("RealMotorGrey", V(0.447f, -R, z), Z, Y, -X).Plate(Oblong(0.052f, 0.05f, 0.016f, 4), 0, 0.012f, 0.002f, 0.8f);
                At(k, Steel, V(0.435f, -R, z), -X).Turn(18, (0, 0.019f), (0.008f, 0.017f), (0.008f, 0));
            }
            // Resguardo da correia que faz rodar os seis rolos e o motor dela.
            k(Black, V(0.499f, -0.042f, 0), Z, Y, X).Plate(Oblong(0.73f, 0.068f, 0.03f, 5), -0.016f, 0.016f, 0.004f, 0.6f);
            foreach (int s in Sides) Bolts(k, V(0.515f, -0.042f, s * 0.33f), V(0.515f, -0.042f, s * 0.2f), 2, X, 0.01f);
            Motor(k, "RealMotorGrey", "RealGrilleGrey", V(0.6f, -0.036f, 0.1f), X, 0.034f, 0.16f, 0);
            foreach (int e in Sides)
            {
                Box(k, Steel, V(0.488f, -0.1f, e * 0.3f), 0.01f, 0.07f, 0.075f, 0.002f, 1);
                Box(k, Steel, V(0.53f, -0.133f, e * 0.3f), 0.13f, 0.01f, 0.085f, 0.002f, 1);
                Bolts(k, V(0.55f, -0.128f, e * 0.3f - 0.03f), V(0.55f, -0.128f, e * 0.3f + 0.03f), 2, Y, 0.01f);
                // Patins nos varões polidos.
                foreach (float x in new[] { 0.503f, 0.562f })
                {
                    Box(k, Alu, V(x, -0.156f, e * 0.3f), 0.046f, 0.035f, 0.056f, 0.003f, 1);
                    Box(k, Black, V(x, -0.162f, e * 0.3f), 0.049f, 0.022f, 0.032f, 0.003f, 0.2f);
                }
            }
            // Braço que o liga ao cilindro.
            Box(k, Steel, V(0.488f, -0.11f, 0), 0.01f, 0.07f, 0.06f, 0.002f, 1);
            Box(k, Steel, V(0.53f, -0.147f, 0), 0.1f, 0.014f, 0.06f, 0.002f, 1);
        }

        /// <summary>Um rolo do pente, em consola, com o eixo no zero e a ponta livre em -X. Roda à volta de X.</summary>
        public static void Roller(On k)
        {
            // Começa 7 cm mais dentro do que hoje: recolhido, deixa passar uma peça de 86 cm de largo em vez de 73.
            const float a = -0.285f, b = 0.415f;
            At(k, "RealRoll", default, X).Turn(30, (a, 0), (a, R - 0.012f), (a + 0.004f, R - 0.004f), (a + 0.01f, R), (b - 0.003f, R), (b, R - 0.003f), (b, 0.012f));
            At(k, Steel, default, X).Turn(14, (b, 0.012f), (b + 0.014f, 0.012f));
            if (Mold.Rough) return;
            for (int i = 0; i < 3; i++) { float t = i * Mathf.PI * 2 / 3; At(k, Black, V(a - 0.0002f, Mathf.Cos(t) * 0.011f, Mathf.Sin(t) * 0.011f), -X).Turn(8, (0, 0.003f), (0.0001f, 0)); }
            Box(k, Steel, V((a + b) / 2, R - 0.0002f, 0), b - a - 0.03f, 0.001f, 0.004f, 0.0003f, 0);
        }
    }
}
