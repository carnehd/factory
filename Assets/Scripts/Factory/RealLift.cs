using System;
using System.Collections.Generic;
using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;

namespace Factory
{
    /// <summary>
    /// O que os quatro elevadores de peças têm em comum: batente com sensor e semáforo, placa do nível, guardas, rodas de corrente e
    /// correntes que andam. O referencial é o do jogo (Lift): a peça entra por -Z, sai por +Z, sempre em x = 0, e quem vê está em +X.
    /// </summary>
    public static class RealLift
    {
        /// <summary>Altura do tapete e distância entre dois níveis (BeltPath.Top e Lift.LevelHeight).</summary>
        public const float T = 0.45f, Level = Lift.LevelHeight;
        internal static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        internal static readonly int[] Sides = { -1, 1 };
        internal static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        /// <summary>Aço polido dos rolos e das hastes.</summary>
        internal const string Shine = "RealRollSteel", Blue = "RealPaintBlue", Alu = "RealAlu";

        // ---------- Entrada de cada nível ----------

        /// <summary>Quanto o batente fica acima do tapete quando está fechado e aberto, e onde fica em relação à chapa dele.</summary>
        public const float BladeUp = 0.035f, BladeDown = -0.075f, BladeZ = 0.019f;

        /// <summary>
        /// O que está parado no batente: chapa, cilindro, sensor, refletor e o semáforo com as luzes apagadas. y é o piso, z a face da
        /// chapa e post o z do poste onde está o semáforo.
        /// </summary>
        public static void Gate(On k, float y, float z, float post)
        {
            float c = y + T - 0.15f;
            Box(k, Galva, V(0, c, z + 0.006f), 0.9f, 0.09f, 0.012f, 0.002f, 1);
            foreach (int s in Sides)
            {
                Box(k, Galva, V(s * 0.447f, c, z - 0.02f), 0.006f, 0.09f, 0.052f, 0.001f, 1);
                Bolts(k, V(s * 0.425f, c - 0.028f, z), V(s * 0.425f, c + 0.028f, z), 2, -Z, 0.013f);
                // Os dois cilindros que puxam o batente para baixo, com as ligações de ar.
                Box(k, Alu, V(s * 0.2f, c + 0.004f, z - 0.018f), 0.052f, 0.086f, 0.034f, 0.003f, 0.8f);
                Box(k, Black, V(s * 0.2f, c + 0.05f, z - 0.018f), 0.054f, 0.007f, 0.035f, 0.002f, 0.3f);
                if (!Mold.Rough) foreach (float h in new[] { -0.022f, 0.03f })
                {
                    At(k, Black, V(s * 0.226f, c + h, z - 0.018f), X * s).Turn(12, (0, 0.0062f), (0.012f, 0.0062f), (0.013f, 0.0048f), (0.02f, 0.0048f), (0.02f, 0));
                    k("RealAir", default, X, Y, Z).Pipe(0.003f, 0.02f, V(s * 0.24f, c + h, z - 0.018f), V(s * 0.28f, c + h, z - 0.018f), V(s * 0.3f, c + 0.012f + h * 0.3f, z - 0.03f), V(s * 0.44f, c + 0.012f + h * 0.3f, z - 0.03f));
                }
            }
            // Sensor que vê a peça encostada, no lado de quem vê, e o refletor do outro lado do tapete.
            Vector3 eye = V(0.458f, y + T + 0.15f, z - 0.07f);
            Box(k, Galva, V(0.4835f, y + T + 0.04f, eye.z), 0.003f, 0.27f, 0.034f, 0.001f, 1);
            Box(k, Black, eye, 0.045f, 0.052f, 0.022f, 0.004f, 0.4f);
            At(k, "RealLens", eye - V(0.0226f, -0.008f, 0), -X).Turn(16, (0, 0.0075f), (0.0012f, 0.006f), (0.0016f, 0));
            At(k, "RealLed", eye + V(0.008f, 0.026f, 0), Y).Turn(10, (0, 0.0032f), (0.0018f, 0.0025f), (0.0022f, 0));
            Bolts(k, eye + V(0.0265f, 0.016f, 0), eye + V(0.0265f, -0.016f, 0), 2, X, 0.008f);
            Wire(k, 0.0032f, 0.02f, eye - V(-0.012f, 0.026f, 0), eye - V(-0.012f, 0.075f, 0), eye - V(-0.012f, 0.1f, 0.028f), eye - V(-0.012f, 0.24f, 0.028f));
            Vector3 mirror = V(-0.46f, y + T + 0.15f, eye.z);
            Box(k, Galva, V(-0.4715f, y + T + 0.03f, eye.z), 0.003f, 0.25f, 0.03f, 0.001f, 1);
            Box(k, Black, mirror - X * 0.0055f, 0.007f, 0.056f, 0.046f, 0.002f, 0.2f);
            Box(k, "RealTowerRedOff", mirror, 0.005f, 0.046f, 0.037f, 0.0015f, 0);

            // Semáforo no poste: caixa, palas e as duas lentes apagadas.
            Vector3 lamp = V(0.585f, y + 1.27f, post);
            k(Black, lamp, Z, Y, -X).Plate(Oblong(0.12f, 0.24f, 0.016f, 4), -0.03f, 0.024f, 0.004f, 0.5f);
            Box(k, Galva, lamp - V(0.034f, 0, 0), 0.018f, 0.1f, 0.052f, 0.002f, 1);
            foreach (int s in Sides)
            {
                Vector3 o = lamp + V(0.03f, s * 0.055f, 0);
                At(k, s > 0 ? "RealTowerRedOff" : "RealTowerGreenOff", o, X).Turn(24, (0, 0.04f), (0.003f, 0.036f), (0.0055f, 0.02f), (0.006f, 0));
                if (Mold.Rough) continue;
                At(k, Black, o, X).Turn(24, (0, 0.0445f), (0.006f, 0.044f), (0.006f, 0.04f), (0.001f, 0.04f));
                var hood = new Vector3[2][];
                for (int i = 0; i < 2; i++)
                {
                    hood[i] = new Vector3[17];
                    for (int j = 0; j < 17; j++) { float a = (j / 16f * 230 - 25) * Mathf.Deg2Rad; hood[i][j] = o + V(i * (0.0075f + 0.0065f * Mathf.Sin(a)), Mathf.Sin(a) * 0.0445f, Mathf.Cos(a) * 0.0445f); }
                }
                k(Black, default, X, Y, Z).Loft(hood, p => p - V(p.x, o.y, o.z), true);
                k(Black, default, X, Y, Z).Loft(hood, p => V(p.x, o.y, o.z) - p, true);
            }
            Wire(k, 0.0045f, 0.025f, lamp - V(0.01f, 0.118f, 0.02f), lamp - V(0.01f, 0.17f, 0.02f), lamp - V(0.04f, 0.2f, 0.024f), lamp - V(0.04f, 1.2f, 0.024f));
        }

        /// <summary>A luz acesa do semáforo, por cima da lente apagada. A origem é o piso, com x = 0 e z no poste.</summary>
        public static void Lamp(On k, bool green) => At(k, green ? "RealTowerGreen" : "RealTowerRed", V(0.6152f, 1.27f + (green ? -0.055f : 0.055f), 0), X).Turn(24, (0, 0.0402f), (0.0034f, 0.0365f), (0.0059f, 0.0205f), (0.0064f, 0));

        /// <summary>O batente, que sobe à frente da peça. A origem é o meio da pá; entre fechado e aberto só muda a altura.</summary>
        public static void Blade(On k)
        {
            Box(k, "RealPaintOrange", V(0, 0.005f, 0), 0.66f, 0.09f, 0.008f, 0.002f, 1);
            Box(k, Rubber, V(0, 0.026f, -0.0065f), 0.6f, 0.03f, 0.006f, 0.002f, 0);
            Bolts(k, V(-0.25f, 0.026f, 0.004f), V(0.25f, 0.026f, 0.004f), 5, Z, 0.009f);
            foreach (int s in Sides)
            {
                Box(k, Steel, V(s * 0.2f, -0.15f, 0), 0.034f, 0.23f, 0.006f, 0.001f, 1);
                Box(k, Steel, V(s * 0.2f, -0.262f, -0.017f), 0.034f, 0.008f, 0.04f, 0.001f, 1);
                Rod(k, Shine, V(s * 0.2f, -0.26f, -0.037f), V(s * 0.2f, -0.13f, -0.037f), 0.006f, 12);
            }
        }

        /// <summary>Poste amarelo com a placa do número do nível, virada para quem vê. level conta a partir de 0.</summary>
        public static void Number(On k, int level, float y, float z)
        {
            var o = V(0.56f, y, z);
            Post(k, o, 1.9f, 0.019f);
            Vector3 c = o + V(0.0235f, 1.68f, 0);
            k(Yellow, c, -Z, Y, X).Plate(Oblong(0.42f, 0.42f, 0.024f, 4), 0, 0.003f, 0.0006f, 1);
            // Filete preto à volta e o número, pintados.
            foreach (int s in Sides)
            {
                Flat(k, Black, c + X * 0.0034f, Z, Y, V2(-0.176f, s * 0.193f), V2(0.176f, s * 0.193f), 0.007f);
                Flat(k, Black, c + X * 0.0034f, Z, Y, V2(s * 0.193f, -0.176f), V2(s * 0.193f, 0.176f), 0.007f);
            }
            Digit(k, Black, c + X * 0.0036f, Z, Y, level + 1, 0.29f);
            if (Mold.Rough) return;
            foreach (float h in new[] { -0.172f, 0.172f })
            {
                Box(k, Galva, c + V(-0.003f, h, 0), 0.004f, 0.026f, 0.075f, 0.001f, 1);
                foreach (int s in Sides) At(k, Bolt, c + V(0.003f, h, s * 0.03f), X).Bolt(0.011f, h * 9 + s);
            }
        }

        static Vector2 V2(float x, float y) => new Vector2(x, y);

        /// <summary>Risca pintada numa face: de a até b, com esta largura. x e y são os eixos da face, com x para a direita de quem a vê.</summary>
        internal static void Flat(On k, string m, Vector3 o, Vector3 x, Vector3 y, Vector2 a, Vector2 b, float w)
        {
            Vector3 n = Vector3.Cross(y, x);
            Vector2 d = (b - a).normalized * (w / 2), e = new Vector2(-d.y, d.x);
            var mold = k(m, o, x, y, n);
            int i = mold.Put(a - e, Z, a - e);
            mold.Put(b - e, Z, b - e);
            mold.Put(b + e, Z, b + e);
            mold.Put(a + e, Z, a + e);
            mold.Quad(i, i + 1, i + 2, i + 3);
        }

        /// <summary>Algarismo de 1 a 5 com h de altura, feito de traços de pontas redondas.</summary>
        internal static void Digit(On k, string m, Vector3 o, Vector3 x, Vector3 y, int n, float h)
        {
            var lines = new List<Vector2[]>();
            Vector2[] Arc(float cx, float cy, float r, float from, float to, params Vector2[] after)
            {
                int c = Mold.Rough ? 4 : 14;
                var p = new List<Vector2>();
                for (int i = 0; i <= c; i++) { float a = Mathf.Lerp(from, to, i / (float)c) * Mathf.Deg2Rad; p.Add(V2(cx + r * Mathf.Cos(a), cy + r * Mathf.Sin(a))); }
                p.AddRange(after);
                return p.ToArray();
            }
            switch (n)
            {
                case 1: lines.Add(new[] { V2(-0.17f, 0.25f), V2(0.05f, 0.42f), V2(0.05f, -0.42f) }); break;
                case 2: lines.Add(Arc(0, 0.19f, 0.23f, 165, -35, V2(-0.24f, -0.42f), V2(0.25f, -0.42f))); break;
                case 3: lines.Add(Arc(0, 0.215f, 0.205f, 150, -80, V2(0, 0.01f))); lines.Add(Arc(0, -0.2f, 0.22f, 85, -150)); break;
                case 4: lines.Add(new[] { V2(0.11f, -0.42f), V2(0.11f, 0.42f), V2(-0.26f, -0.17f), V2(0.27f, -0.17f) }); break;
                default: lines.Add(new[] { V2(0.21f, 0.42f), V2(-0.17f, 0.42f), V2(-0.2f, 0.03f) }); lines.Add(Arc(-0.01f, -0.165f, 0.255f, 128, -145)); break;
            }
            float w = h * 0.155f;
            Vector3 normal = Vector3.Cross(y, x);
            foreach (var p in lines)
                for (int i = 0; i < p.Length; i++)
                {
                    if (i > 0) Flat(k, m, o, x, y, p[i - 1] * h, p[i] * h, w);
                    if (Mold.Rough) continue;
                    var mold = k(m, o, x, y, normal);
                    Vector2 c = p[i] * h;
                    int first = mold.Put(c, Z, c);
                    for (int j = 0; j <= 12; j++) { float a = j * Mathf.PI / 6; Vector2 q = c + V2(Mathf.Cos(a), Mathf.Sin(a)) * (w / 2); mold.Put(q, Z, q); if (j > 0) mold.Tri(first, first + j, first + j + 1); }
                }
        }

        /// <summary>Poste redondo com a flange aparafusada ao piso e a tampa em cima.</summary>
        internal static void Post(On k, Vector3 o, float high, float r = 0.019f)
        {
            At(k, Yellow, o, Y).Turn(18, (0, r), (high - 0.004f, r), (high, r - 0.005f), (high, 0));
            k(Yellow, o, X, Z, Y).Plate(Oblong(0.1f, 0.1f, 0.012f, 3), 0, 0.008f, 0.001f, 1);
            if (Mold.Rough) return;
            At(k, Yellow, o, Y).Turn(18, (0.008f, r + 0.006f), (0.014f, r));
            foreach (int a in Sides) foreach (int b in Sides) At(k, Bolt, o + V(a * 0.036f, 0.008f, b * 0.036f), Y).Bolt(0.013f, a + b * 2);
        }

        /// <summary>Guarda de tubo com rodapé, entre dois pontos de um piso (a direito, ao longo de X ou de Z).</summary>
        public static void Rail(On k, Vector3 a, Vector3 b, bool first = true, bool last = true)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt((b - a).magnitude / 1.1f));
            for (int i = first ? 0 : 1; i <= (last ? n : n - 1); i++) Post(k, Vector3.Lerp(a, b, i / (float)n), 1.05f, 0.018f);
            Vector3 d = (b - a).normalized, side = Vector3.Cross(Y, d);
            foreach (float h in new[] { 0.56f, 1.07f }) Rod(k, Yellow, a + Y * h - d * 0.018f, b + Y * h + d * 0.018f, 0.018f, 16);
            k(Yellow, a + Y * 0.06f, side, Y, d).Plate(Oblong(0.006f, 0.1f, 0.001f, 1), 0, (b - a).magnitude, 0.001f, 1);
        }

        /// <summary>Sapata de um pilar: chapa grossa, nervuras e chumbadores com a ponta roscada à vista.</summary>
        internal static void Sole(On k, string paint, Vector3 o, float w = 0.24f, float deep = 0.2f, float half = 0.056f)
        {
            Box(k, paint, o + Y * 0.012f, w, 0.024f, deep, 0.003f, 1);
            foreach (int e in Sides)
            {
                k(paint, o + V(e * half, 0.024f, 0), X * e, Y, Z).Plate(new[] { new Vector2(0, 0), new Vector2(w / 2 - half - 0.008f, 0), new Vector2(w / 2 - half - 0.008f, 0.014f), new Vector2(0.012f, 0.13f), new Vector2(0, 0.13f) }, -0.005f, 0.005f, 0.001f, 1);
                foreach (int g in Sides)
                {
                    Vector3 at = o + V(e * (w / 2 - 0.026f), 0.024f, g * (deep / 2 - 0.028f));
                    if (Mold.Rough) continue;
                    At(k, Steel, at, Y).Turn(18, (0, 0.017f), (0.003f, 0.017f), (0.003f, 0));
                    At(k, Bolt, at, Y).Nut(0.003f, 0.024f, 0.013f, e + g);
                    At(k, Steel, at, Y).Thread(0.012f, 0.034f, 0.0072f);
                }
            }
        }

        /// <summary>Quadro elétrico pequeno com a porta em +X, para quem vê. c é o meio da caixa e deep a medida em Z.</summary>
        internal static void Board(On k, Vector3 c, float deep)
        {
            Box(k, Cab, c, 0.28f, 0.46f, deep, 0.004f, 1);
            Box(k, Black, c + X * 0.14f, 0.002f, 0.44f, deep - 0.016f, 0.0005f, 0);
            Box(k, Cab, c + X * 0.1435f, 0.007f, 0.434f, deep - 0.022f, 0.002f, 1);
            Vector3 face = c + X * 0.1472f;
            Box(k, Black, face + V(0.003f, -0.02f, -0.028f), 0.008f, 0.06f, 0.012f, 0.003f, 0.4f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = face + V(0, 0.18f - i * 0.036f, 0.006f);
                At(k, Steel, p, X).Turn(18, (0, 0.0115f), (0.003f, 0.0105f), (0.003f, 0));
                At(k, i == 0 ? "RealTowerGreen" : i == 1 ? "RealTowerAmberOff" : Black, p, X).Turn(18, (0.003f, 0.0082f), (0.007f, 0.0075f), (0.0085f, 0));
            }
            At(k, Yellow, face + V(0, 0.045f, 0.006f), X).Turn(24, (0, 0.021f), (0.004f, 0.02f), (0.004f, 0));
            At(k, Red, face + V(0, 0.045f, 0.006f), X).Turn(24, (0.004f, 0.008f), (0.012f, 0.008f), (0.013f, 0.0145f), (0.019f, 0.015f), (0.023f, 0.011f), (0.024f, 0));
            Label(k, Sign, face + V(0.0004f, -0.12f, 0.004f), X, 0.05f, 0.05f, Danger);
            Label(k, Sign, face + V(0.0004f, -0.185f, 0.004f), X, 0.05f, 0.025f, Plaque);
        }

        /// <summary>Painel de rede com aro amarelo, no plano X = x, de um lado ao outro do piso y.</summary>
        internal static void Net(On k, float x, float y, float half, float high)
        {
            foreach (int s in Sides)
            {
                Box(k, Yellow, V(x, y + high / 2 + 0.03f, s * half), 0.026f, high, 0.026f, 0.002f, 1);
                Box(k, Yellow, V(x, y + 0.006f, s * half), 0.08f, 0.012f, 0.07f, 0.001f, 1);
                Bolts(k, V(x + 0.026f, y + 0.012f, s * (half - 0.02f)), V(x - 0.026f, y + 0.012f, s * (half + 0.02f)), 2, Y, 0.012f);
            }
            foreach (float h in new[] { 0.05f, high + 0.017f }) Box(k, Yellow, V(x, y + h, 0), 0.026f, 0.026f, half * 2 - 0.02f, 0.002f, 1);
            if (!Mold.Rough)
            {
                int across = Mathf.RoundToInt(half * 2 / 0.05f), tall = Mathf.RoundToInt(high / 0.1f);
                for (int i = 1; i < across; i++) { float z = Mathf.Lerp(-half, half, i / (float)across); Rod(k, Black, V(x + 0.002f, y + 0.06f, z), V(x + 0.002f, y + high + 0.01f, z), 0.0018f, 5); }
                for (int i = 1; i < tall; i++) { float h = y + 0.04f + i * high / tall; Rod(k, Black, V(x - 0.0015f, h, -half + 0.01f), V(x - 0.0015f, h, half - 0.01f), 0.0018f, 5); }
            }
        }

        // ---------- Rodas dentadas e correntes ----------

        /// <summary>Roda dentada no plano XY do molde, com o cubo e o parafuso de aperto. r é o raio por onde passam os eixos da corrente.</summary>
        public static void Sprocket(On k, Vector3 o, Vector3 axis, Vector3 up, float r, int teeth, float wide)
        {
            if (Mold.Rough) { At(k, Steel, o - axis * (wide / 2), axis, up).Turn(40, (0, 0), (0, r), (wide, r), (wide, 0)); return; }
            var p = new List<Vector2>();
            float step = Mathf.PI * 2 / teeth;
            // O vale fica no ângulo zero: é lá que assenta um rolo da corrente.
            for (int i = 0; i < teeth; i++)
                foreach (var (a, d) in new[] { (-0.2f, -0.0075f), (0, -0.0105f), (0.2f, -0.0075f), (0.4f, 0.0065f), (0.5f, 0.0088f), (0.6f, 0.0065f) })
                { float t = (i + a) * step; p.Add(V2(Mathf.Cos(t), Mathf.Sin(t)) * (r + d)); }
            At(k, "RealIronCut", o, axis, up).Plate(p.ToArray(), -wide / 2, wide / 2, 0.0012f, 1);
            At(k, Steel, o, axis, up).Turn(28, (-wide * 1.3f, 0), (-wide * 1.3f, r * 0.42f), (-wide * 1.15f, r * 0.45f), (wide * 1.15f, r * 0.45f), (wide * 1.3f, r * 0.42f), (wide * 1.3f, 0));
            if (r < 0.08f) return;
            // Furos de alívio: discos escuros um nada à frente da face.
            foreach (int s in Sides) for (int i = 0; i < 5; i++) { float t = (i + 0.5f) * Mathf.PI * 0.4f; At(k, Black, o + axis * (s * (wide / 2 + 0.0004f)) + (Vector3.Cross(up, axis) * Mathf.Cos(t) + up * Mathf.Sin(t)) * (r * 0.68f), axis * s, up).Turn(18, (0, r * 0.13f), (0.0002f, 0)); }
        }

        /// <summary>
        /// Um elo de corrente de rolos, centrado, com os eixos em z = ± pitch / 2. Os de fora têm as cabeças dos eixos e os de dentro os
        /// rolos. São poucos pontos porque há centenas deles a mexer: só se desenham as faces que se veem.
        /// </summary>
        public static void ChainLink(Mold m, float pitch, float wide, bool outer)
        {
            float half = pitch / 2, tall = pitch * 0.4f, x = outer ? wide / 2 : wide / 2 - 0.0035f;
            foreach (int s in Sides)
            {
                // Chapa em dez cantos, com a cintura a meio que faz a corrente parecer corrente. A de dentro é mais baixa.
                float h = outer ? tall : tall * 0.86f, w = tall * 0.52f, e1 = half + h * 0.7f;
                var o = new[] { V2(0, w), V2(half * 0.75f, h), V2(half + h * 0.35f, h * 0.9f), V2(e1, 0), V2(half + h * 0.35f, -h * 0.9f), V2(half * 0.75f, -h), V2(0, -w), V2(-half * 0.75f, -h), V2(-half - h * 0.35f, -h * 0.9f), V2(-e1, 0), V2(-half - h * 0.35f, h * 0.9f), V2(-half * 0.75f, h) };
                int sides = o.Length, c = m.Put(V(s * x, 0, 0), X * s, Vector2.zero);
                for (int i = 0; i < sides; i++) m.Put(V(s * x, o[i].y, o[i].x), X * s, o[i]);
                for (int i = 0; i < sides; i++) m.Tri(c, c + 1 + i, c + 1 + (i + 1) % sides);
                for (int i = 0; i < sides; i++)
                {
                    Vector2 a = o[i], b = o[(i + 1) % sides], n = V2((b - a).y, -(b - a).x).normalized;
                    if (Vector2.Dot(n, a + b) < 0) n = -n;
                    var normal = V(0, n.y, n.x);
                    int q = m.Put(V(s * x, a.y, a.x), normal, a, 1);
                    m.Put(V(s * x, b.y, b.x), normal, b, 1);
                    m.Put(V(s * (x - 0.003f), b.y, b.x), normal, b, 1);
                    m.Put(V(s * (x - 0.003f), a.y, a.x), normal, a, 1);
                    m.Quad(q, q + 1, q + 2, q + 3);
                }
                if (outer) foreach (int e in Sides) m.Axes(V(s * x, 0, e * half), Z, Y, X * s).Turn(6, (0, tall * 0.46f), (0.0026f, 0)).Reset();
            }
            if (!outer) foreach (int e in Sides) m.Axes(V(0, 0, e * half), Z, Y, X).Turn(6, (-x + 0.003f, tall * 0.62f), (x - 0.003f, tall * 0.62f)).Reset();
        }

        /// <summary>Um elo de calha de cabos em plástico preto, com o eixo ao comprido em Z e a boca para ± X.</summary>
        public static void CableLink(Mold m, float pitch, float wide, float tall)
        {
            foreach (int s in Sides)
            {
                m.Axes(V(s * (wide / 2 - 0.003f), 0, 0), Z, Y, X).Plate(Oblong(pitch * 1.18f, tall, tall * 0.3f, 1), -0.003f, 0.003f);
                m.Axes(V(s * (wide / 2 + 0.0005f), 0, -pitch * 0.32f), Z, Y, X * s).Turn(8, (0, tall * 0.22f), (0.0012f, tall * 0.18f), (0.0012f, 0));
                m.Axes(V(0, s * (tall / 2 - 0.002f), 0), Z, Y, X).Plate(Mold.Rect(pitch * 0.42f, 0.004f, 0), -wide / 2 + 0.006f, wide / 2 - 0.006f);
            }
            m.Reset();
        }

        // ---------- Barras que seguem um caminho ----------

        /// <summary>
        /// Barra de contorno o ao longo de um caminho. Cada passo dá o sítio e os dois eixos do contorno. As pontas ficam tapadas, por
        /// isso o contorno não pode ter reentrâncias.
        /// </summary>
        public static void Along(Mold m, Vector2[] o, IReadOnlyList<(Vector3 p, Vector3 x, Vector3 y)> path, bool caps = true, float worn = 0)
        {
            int c = o.Length;
            float area = 0;
            for (int i = 0; i < c; i++) area += o[i].x * o[(i + 1) % c].y - o[(i + 1) % c].x * o[i].y;
            var flat = new Vector2[c];
            for (int i = 0; i < c; i++) { Vector2 e = (o[(i + 1) % c] - o[i]).normalized; flat[i] = area > 0 ? V2(e.y, -e.x) : V2(-e.y, e.x); }
            Vector2 Join(int i, int j) { Vector2 a = flat[(i + c) % c], b = flat[(j + c) % c]; return Vector2.Dot(a, b) > 0.72f ? (a + b).normalized : a; }
            float around = 0;
            for (int i = 0; i < c; i++)
            {
                Vector2 a = o[i], b = o[(i + 1) % c], na = Join(i, i - 1), nb = Join(i, i + 1);
                float wide = (b - a).magnitude, along = 0, rub = wide < 0.012f ? worn : 0;
                for (int k = 0; k < path.Count; k++)
                {
                    var (p, x, y) = path[k];
                    if (k > 0) along += (p - path[k - 1].p).magnitude;
                    int q = m.Put(p + x * a.x + y * a.y, x * na.x + y * na.y, V2(around, along), rub);
                    m.Put(p + x * b.x + y * b.y, x * nb.x + y * nb.y, V2(around + wide, along), rub);
                    if (k > 0) m.Quad(q - 2, q - 1, q + 1, q);
                }
                around += wide;
            }
            if (!caps) return;
            foreach (int k in new[] { 0, path.Count - 1 })
            {
                var (p, x, y) = path[k];
                Vector3 n = (p - path[k == 0 ? 1 : k - 1].p).normalized;
                int q = 0;
                for (int i = 0; i < c; i++) { int at = m.Put(p + x * o[i].x + y * o[i].y, n, o[i], worn); if (i == 0) q = at; }
                for (int i = 2; i < c; i++) m.Tri(q, q + i - 1, q + i);
            }
        }
    }

    /// <summary>
    /// Muitas peças iguais que andam num caminho: elos de uma corrente, calha de cabos ou módulos de um tapete. É uma malha só, e só faz
    /// contas quando mexe. É para ao perto: ao longe, o corpo da máquina já traz uma tira no mesmo sítio.
    /// </summary>
    public sealed class RealRun
    {
        readonly Mesh mesh;
        readonly Vector3[] v, n;
        readonly (Vector3[] v, Vector3[] n)[] kinds;
        readonly int count;
        readonly float pitch;
        readonly Vector3 side;
        float last = float.NaN;
        public readonly GameObject go;
        public int Triangles { get; }
        public Mesh Mesh => mesh;

        /// <param name="kinds">Os moldes que se repetem, por esta ordem (na corrente, o elo de fora e o de dentro).</param>
        /// <param name="side">O eixo dos elos: o caminho fica num plano perpendicular a ele.</param>
        /// <param name="at">Os sítios onde a mesma corrente aparece.</param>
        public RealRun(string name, Transform parent, string mat, float pitch, int count, Vector3 side, Action<Mold>[] kinds, params Vector3[] at)
        {
            (this.pitch, this.count, this.side) = (pitch, count, side);
            var from = new Mesh[kinds.Length];
            this.kinds = new (Vector3[], Vector3[])[kinds.Length];
            for (int i = 0; i < kinds.Length; i++)
            {
                var m = new Mold();
                kinds[i](m);
                from[i] = m.Mesh(name);
                this.kinds[i] = (from[i].vertices, from[i].normals);
            }
            var uv = new List<Vector2>();
            var look = new List<Color>();
            var tr = new List<int>();
            for (int i = 0; i < count; i++)
            {
                var f = from[i % kinds.Length];
                int start = uv.Count;
                // Cada elo mostra outro bocado do material: não têm todos os mesmos riscos.
                var shift = new Vector2(i * 0.137f % 1, i * 0.271f % 1);
                foreach (var q in f.uv) uv.Add(q + shift);
                look.AddRange(f.colors);
                foreach (int t in f.triangles) tr.Add(start + t);
            }
            foreach (var f in from) UnityEngine.Object.DestroyImmediate(f);
            v = new Vector3[uv.Count];
            n = new Vector3[uv.Count];
            mesh = new Mesh { name = name };
            if (v.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.MarkDynamic();
            mesh.vertices = v;
            mesh.normals = n;
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, uv);
            mesh.SetColors(look);
            mesh.SetTriangles(tr, 0);
            Triangles = tr.Count / 3 * Mathf.Max(1, at.Length);
            go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            foreach (var p in at.Length > 0 ? at : new[] { Vector3.zero }) Kit.Show(name, go.transform, mesh, Mats.Sample(mat)).transform.localPosition = p;
        }

        const UnityEngine.Rendering.MeshUpdateFlags Quick = UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices | UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds;

        /// <summary>
        /// Põe cada elo no caminho: o elo i vai de path(shift + i * pitch) a path(shift + (i + 1) * pitch). key diz quanto andou: se for
        /// o mesmo da última vez não faz nada.
        /// </summary>
        public void Set(float key, float shift, Func<float, Vector3> path)
        {
            if (key == last) return;
            last = key;
            Vector3 low = Vector3.one * 1e9f, high = -low, a = path(shift);
            for (int i = 0, x = 0; i < count; i++)
            {
                Vector3 b = path(shift + (i + 1) * pitch), c = (a + b) * 0.5f, z = (b - a).normalized, y = Vector3.Cross(z, side);
                low = Vector3.Min(low, c);
                high = Vector3.Max(high, c);
                var (from, face) = kinds[i % kinds.Length];
                for (int j = 0; j < from.Length; j++, x++)
                {
                    Vector3 p = from[j], d = face[j];
                    ref var q = ref v[x];
                    q.x = c.x + side.x * p.x + y.x * p.y + z.x * p.z;
                    q.y = c.y + side.y * p.x + y.y * p.y + z.y * p.z;
                    q.z = c.z + side.z * p.x + y.z * p.y + z.z * p.z;
                    ref var m = ref n[x];
                    m.x = side.x * d.x + y.x * d.y + z.x * d.z;
                    m.y = side.y * d.x + y.y * d.y + z.y * d.z;
                    m.z = side.z * d.x + y.z * d.y + z.z * d.z;
                }
                a = b;
            }
            mesh.SetVertices(v, 0, v.Length, Quick);
            mesh.SetNormals(n, 0, n.Length, Quick);
            mesh.bounds = new Bounds((low + high) / 2, high - low + Vector3.one);
        }
    }
}
