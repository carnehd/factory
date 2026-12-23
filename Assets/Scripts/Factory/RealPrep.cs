using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Máquinas da zona de pré-processamento (ver Conceitos/preprocessamento), para o anexo do mapa de testes: o material
    /// chega grande e sai do tamanho das peças do jogo. Serra de barras, guilhotina, serração, desenrolador de bobina,
    /// moinho de plástico, mesa de corte de vidro, mesa de rolos, ponte rolante e estante de braços, em tamanho real.
    /// Cada máquina no seu espaço: chão em 0, o material anda para +X e a frente, onde se trabalha, fica em -Z.
    /// </summary>
    internal static class RealPrep
    {
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        const string Body = "RealFrame", Yel = "RealYellow", Galva = "RealGalva", Steel = "RealSteel", Inox = "RealInox", Roll = "RealRoll",
            Black = "RealBlack", Rubber = "RealRubber", Hose = "RealHose", Cab = "RealCabinet", Red = "RealRed", Green = "RealPaintGreen",
            Glass = "Glass", Pane = "RealPane", Pine = "RealPine", Wood = "RealLog", Bark = "RealBark", Dust = "RealDust", Cast = "RealCast",
            Alu = "RealAlu", Copper = "RealCopper", Blade = "RealBlade", Iron = "RealIronCut", White = "RealPaintWhite", Blue = "RealRackBlue",
            Orange = "RealRackOrange", Strap = "RealStrap", Belt = "RealBelt", Grain = "RealGrain", Bolt = "RealBolt", Felt = "RealVinyl",
            Dark = "RealBitDark", Concrete = "RealWallConcrete", Rib = "RealWallRib";

        // ---------- Ajudas ----------

        internal static void Box(Link k, string m, Vector3 c, float w, float h, float d, float r = 0.004f)
        {
            r = Mathf.Min(r, Mathf.Min(w, d) * 0.3f);
            k.On(m, c, X, Z, Y).Plate(Mold.Rect(w, d, r), -h / 2, h / 2, Mathf.Min(r, h * 0.3f), 1);
        }

        /// <summary>Caixa rodada por q: w em q·X, h em q·Y, d em q·Z.</summary>
        internal static void Tilted(Link k, string m, Vector3 c, Quaternion q, float w, float h, float d, float r = 0.004f)
        {
            r = Mathf.Min(r, Mathf.Min(w, d) * 0.3f);
            k.On(m, c, q * X, q * Z, q * Y).Plate(Mold.Rect(w, d, r), -h / 2, h / 2, Mathf.Min(r, h * 0.3f), 1);
        }

        internal static (Vector3, Vector3) Across(Vector3 d)
        {
            var x = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Y : X).normalized;
            return (x, Vector3.Cross(d, x));
        }

        /// <summary>Varão de a até b.</summary>
        internal static void Rod(Link k, string m, Vector3 a, Vector3 b, float r, int sides = 12)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            var (x, y) = Across(d / len);
            k.On(m, a, x, y, d / len).Turn(sides, (0, 0), (0, r), (len, r), (len, 0));
        }

        /// <summary>Peça torneada ao longo de dir, a partir de a.</summary>
        internal static void Lathe(Link k, string m, Vector3 a, Vector3 dir, int sides, params (float z, float r)[] p)
        {
            var (x, y) = Across(dir.normalized);
            k.On(m, a, x, y, dir.normalized).Turn(sides, p);
        }

        /// <summary>Barra de secção retangular de a até b: w de lado, h para o lado de "up".</summary>
        internal static void Bar(Link k, string m, Vector3 a, Vector3 b, float w, float h, Vector3 up, float r = 0.003f)
        {
            Vector3 d = (b - a).normalized, side = Vector3.Cross(up, d).normalized;
            float len = (b - a).magnitude;
            k.On(m, (a + b) / 2, side, Vector3.Cross(d, side), d).Plate(Mold.Rect(w, h, Mathf.Min(r, Mathf.Min(w, h) * 0.3f)), -len / 2, len / 2, Mathf.Min(r, 0.003f), 1);
        }

        /// <summary>Tubo quadrado oco, de a até b (deitado), de lado s e parede t.</summary>
        internal static void Tube(Link k, string m, Vector3 a, Vector3 b, float s, float t)
        {
            Vector3 d = (b - a).normalized, side = Vector3.Cross(Y, d).normalized;
            foreach (int i in Sides)
            {
                Bar(k, m, a + Y * i * (s - t) / 2, b + Y * i * (s - t) / 2, s, t, Y, 0.001f);
                Bar(k, m, a + side * i * (s - t) / 2, b + side * i * (s - t) / 2, t, s - 2 * t, Y, 0.001f);
            }
        }

        internal static void Ball(Link k, string m, Vector3 c, float r, int sides = 10)
        {
            var p = new (float, float)[7];
            for (int i = 0; i < 7; i++) { float a = Mathf.PI * i / 6; p[i] = (r * (1 - Mathf.Cos(a)), r * Mathf.Sin(a)); }
            Lathe(k, m, c - Y * r, Y, sides, p);
        }

        internal static float Hash(int x, int y, int s)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + s * 982451653);
            h = (h ^ (h >> 13)) * 1274126177;
            return (h ^ (h >> 16)) / (float)uint.MaxValue;
        }

        /// <summary>Palete de madeira de w por d, assente em c.</summary>
        internal static void Pallet(Link k, Vector3 c, float w = 1.2f, float d = 0.8f)
        {
            for (int i = -1; i <= 1; i++) Box(k, Pine, c + new Vector3(0, 0.011f, i * (d / 2 - 0.05f)), w, 0.022f, 0.1f, 0.002f);
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++) Box(k, Pine, c + new Vector3(i * (w / 2 - 0.07f), 0.061f, j * (d / 2 - 0.05f)), 0.14f, 0.078f, 0.1f, 0.003f);
            for (int i = -1; i <= 1; i++) Box(k, Pine, c + new Vector3(i * (w / 2 - 0.07f), 0.111f, 0), 0.14f, 0.022f, d, 0.002f);
            for (int i = 0; i < 5; i++) Box(k, Pine, c + new Vector3(0, 0.133f, -d / 2 + 0.05f + i * (d - 0.1f) / 4), w, 0.022f, 0.1f, 0.002f);
        }

        /// <summary>Pilha de chapas cortadas, em camadas um pouco desencontradas.</summary>
        internal static void Stack(Link k, string m, Vector3 c, float w, float d, int layers, float each)
        {
            for (int i = 0; i < layers; i++)
                Box(k, m, c + new Vector3((Hash(i, 1, 7) - 0.5f) * 0.012f, each * (i + 0.5f), (Hash(i, 2, 7) - 0.5f) * 0.012f), w, each * 0.96f, d, 0.002f);
        }

        /// <summary>Coluna de luzes: verde, amarela e vermelha num tubo.</summary>
        internal static void Beacon(Link k, Vector3 p, float pole)
        {
            Rod(k, Body, p, p + Y * pole, 0.012f, 10);
            string[] c = { Green, Yel, Red };
            for (int i = 0; i < 3; i++) Lathe(k, c[i], p + Y * (pole + i * 0.07f), Y, 16, (0, 0), (0, 0.03f), (0.066f, 0.03f), (0.066f, 0));
            Lathe(k, Black, p + Y * (pole + 0.21f), Y, 16, (0, 0), (0, 0.032f), (0.02f, 0.032f), (0.03f, 0));
        }

        /// <summary>Caixa de comando virada para -Z: ecrã, botões e paragem de emergência.</summary>
        internal static void Panel(Link k, Vector3 c, float w, float h, float d, bool screen = true)
        {
            Box(k, Cab, c, w, h, d, 0.01f);
            float f = c.z - d / 2;
            if (screen) Box(k, Black, new Vector3(c.x - w * 0.12f, c.y + h * 0.18f, f - 0.004f), w * 0.55f, h * 0.36f, 0.008f, 0.004f);
            var s = new Vector3(c.x + w * 0.3f, c.y - h * 0.24f, f);
            Lathe(k, Yel, s, -Z, 16, (0, 0), (0, 0.032f), (0.008f, 0.032f), (0.008f, 0));
            Lathe(k, Red, s - Z * 0.008f, -Z, 16, (0, 0), (0, 0.013f), (0.018f, 0.015f), (0.03f, 0.02f), (0.038f, 0.017f), (0.041f, 0));
            for (int i = 0; i < 3; i++)
                Lathe(k, i == 0 ? Green : i == 1 ? Black : White, new Vector3(c.x - w * 0.32f + i * w * 0.15f, c.y - h * 0.25f, f), -Z, 12, (0, 0), (0, 0.013f), (0.014f, 0.013f), (0.014f, 0));
        }

        /// <summary>Riscas amarelas e pretas de a até b, com h de altura e d de fundo.</summary>
        internal static void Stripes(Link k, Vector3 a, Vector3 b, float h, float d, float seg = 0.1f)
        {
            float len = (b - a).magnitude;
            Vector3 dir = (b - a) / len;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / seg));
            for (int i = 0; i < n; i++)
                Bar(k, i % 2 == 0 ? Yel : Black, a + dir * (i * len / n), a + dir * ((i + 1) * len / n), d, h, Y, 0.001f);
        }

        /// <summary>Rolos com o eixo em Z, de x0 a x1, com o topo em top.</summary>
        internal static void Rollers(Link k, float x0, float x1, float pitch, float top, float r, float len, float zc = 0)
        {
            for (float x = x0; x <= x1 + 0.001f; x += pitch)
                Lathe(k, Roll, new Vector3(x, top - r, zc - len / 2), Z, 14, (0, 0), (0, r * 0.4f), (0.008f, r), (len - 0.008f, r), (len, r * 0.4f), (len, 0));
        }

        /// <summary>Mesa de perfis: duas vigas ao comprido, pernas com sapatas e travessas.</summary>
        internal static void Frame(Link k, string m, float x0, float x1, float z0, float z1, float top, float beam = 0.12f, float leg = 0.07f, int n = 2)
        {
            foreach (float z in new[] { z0, z1 }) Box(k, m, new Vector3((x0 + x1) / 2, top - beam / 2, z), x1 - x0, beam, 0.06f, 0.004f);
            for (int i = 0; i < n; i++)
            {
                float x = Mathf.Lerp(x0 + leg, x1 - leg, n == 1 ? 0.5f : (float)i / (n - 1));
                foreach (float z in new[] { z0, z1 })
                {
                    Box(k, m, new Vector3(x, (top - beam) / 2 + 0.006f, z), leg, top - beam - 0.012f, leg, 0.004f);
                    Box(k, m, new Vector3(x, 0.006f, z), leg + 0.08f, 0.012f, leg + 0.08f, 0.003f);
                }
                Box(k, m, new Vector3(x, 0.22f, (z0 + z1) / 2), leg * 0.7f, 0.05f, z1 - z0, 0.003f);
            }
        }

        // ---------- 1. Serra de barras ----------

        /// <summary>Altura do eixo da barra e do topo dos rolos na serra e na mesa de rolos.</summary>
        public const float Line = 0.9f, Top = 0.86f;

        /// <summary>Serra de fita de duas colunas: o torno aperta a barra, a fita desce e corta em x = 0; as peças caem no tabuleiro.</summary>
        public static void BarSaw(Link k)
        {
            // Armário da base, com gaveta das aparas, pés e tampo de ferro fundido.
            Box(k, Body, new Vector3(0, 0.42f, 0), 1.4f, 0.78f, 1.0f, 0.01f);
            foreach (int x in Sides) foreach (int z in Sides) Lathe(k, Black, new Vector3(x * 0.6f, 0, z * 0.42f), Y, 12, (0, 0), (0, 0.05f), (0.03f, 0.05f), (0.03f, 0));
            Box(k, Black, new Vector3(-0.2f, 0.45f, -0.501f), 0.006f, 0.68f, 0.004f, 0.001f);
            Box(k, Body, new Vector3(0.3f, 0.22f, -0.515f), 0.55f, 0.28f, 0.03f, 0.004f);
            Rod(k, Inox, new Vector3(0.15f, 0.29f, -0.54f), new Vector3(0.45f, 0.29f, -0.54f), 0.008f, 8);
            Box(k, Cast, new Vector3(0, 0.82f, 0), 1.4f, 0.02f, 1.0f, 0.004f);
            foreach (float x in new[] { -0.55f, 0.55f })
            {
                Lathe(k, Roll, new Vector3(x, Top - 0.03f, -0.25f), Z, 14, (0, 0), (0, 0.03f), (0.5f, 0.03f), (0.5f, 0));
                foreach (int s in Sides) Box(k, Steel, new Vector3(x, 0.84f, s * 0.27f), 0.07f, 0.04f, 0.04f, 0.003f);
            }
            Lathe(k, Iron, new Vector3(0.12f, 0.83f, 0.3f), Y, 14, (0, 0.16f), (0.015f, 0.1f), (0.03f, 0));
            // Torno: maxila fixa atrás, a que anda à frente, com o cilindro; e um torno mais pequeno depois da fita.
            Box(k, Body, new Vector3(-0.22f, 0.92f, 0.075f), 0.3f, 0.16f, 0.07f, 0.006f);
            Box(k, Yel, new Vector3(-0.22f, 0.92f, -0.075f), 0.3f, 0.16f, 0.07f, 0.006f);
            Box(k, Body, new Vector3(-0.22f, 0.92f, -0.21f), 0.2f, 0.16f, 0.2f, 0.008f);
            Lathe(k, Body, new Vector3(-0.22f, 0.92f, -0.31f), -Z, 16, (0, 0), (0, 0.055f), (0.22f, 0.055f), (0.24f, 0.04f), (0.24f, 0));
            Box(k, Body, new Vector3(0.2f, 0.92f, 0.07f), 0.16f, 0.14f, 0.06f, 0.005f);
            Box(k, Yel, new Vector3(0.2f, 0.92f, -0.07f), 0.16f, 0.14f, 0.06f, 0.005f);
            // Colunas, arco com os dois volantes tapados a amarelo, guias e fita.
            foreach (int s in Sides)
            {
                Rod(k, Inox, new Vector3(0.38f, 0.83f, s * 0.62f), new Vector3(0.38f, 2.0f, s * 0.62f), 0.035f, 16);
                Box(k, Body, new Vector3(0.38f, 2.02f, s * 0.62f), 0.12f, 0.04f, 0.12f, 0.004f);
                Box(k, Body, new Vector3(0.38f, 0.86f, s * 0.62f), 0.12f, 0.06f, 0.12f, 0.004f);
                Box(k, Body, new Vector3(0.25f, 1.3f, s * 0.62f), 0.26f, 0.3f, 0.14f, 0.006f);
                Lathe(k, Yel, new Vector3(-0.1f, 1.26f, s * 0.62f), X, 28, (0, 0), (0, 0.32f), (0.02f, 0.34f), (0.18f, 0.34f), (0.2f, 0.32f), (0.2f, 0));
                Box(k, Yel, new Vector3(0, 1.5f, s * 0.62f), 0.2f, 0.32f, 0.68f, 0.02f);
                Box(k, Body, new Vector3(0, 1.24f, s * 0.2f), 0.09f, 0.6f, 0.06f, 0.004f);
                Box(k, Steel, new Vector3(0, 0.975f, s * 0.2f), 0.05f, 0.07f, 0.09f, 0.004f);
            }
            Box(k, Body, new Vector3(0, 1.66f, 0), 0.26f, 0.22f, 1.56f, 0.01f);
            Box(k, Blade, new Vector3(0, 0.935f, 0), 0.0016f, 0.034f, 1.0f, 0.0005f);
            // Motor e redutor atrás, tubo da emulsão, comando e coluna de luzes.
            Box(k, Body, new Vector3(0.17f, 1.26f, 0.62f), 0.14f, 0.26f, 0.26f, 0.008f);
            Lathe(k, Body, new Vector3(0.17f, 1.26f, 0.75f), Z, 20, (0, 0), (0, 0.11f), (0.3f, 0.11f), (0.33f, 0.08f), (0.33f, 0));
            Lathe(k, Black, new Vector3(0.17f, 1.26f, 1.08f), Z, 20, (0, 0), (0, 0.09f), (0.02f, 0.09f), (0.02f, 0));
            k.On(Hose, Vector3.zero, X, Y, Z).Pipe(0.008f, 0.05f, new Vector3(-0.05f, 1.55f, 0.25f), new Vector3(-0.05f, 1.2f, 0.25f), new Vector3(-0.02f, 1.02f, 0.21f));
            Rod(k, Body, new Vector3(-0.55f, 0.83f, -0.45f), new Vector3(-0.55f, 1.27f, -0.45f), 0.025f, 10);
            Panel(k, new Vector3(-0.55f, 1.42f, -0.5f), 0.4f, 0.32f, 0.12f);
            Beacon(k, new Vector3(0.38f, 2.04f, -0.62f), 0.06f);
            // Mesa de saída com a peça acabada de cortar, e o tabuleiro onde caem as peças de 1,2 m.
            Frame(k, Body, 0.72f, 2.2f, -0.3f, 0.3f, 0.82f, 0.1f, 0.06f);
            Rollers(k, 0.85f, 2.05f, 0.4f, Top, 0.035f, 0.54f);
            Tube(k, Steel, new Vector3(0.004f, Line, 0), new Vector3(1.204f, Line, 0), 0.08f, 0.004f);
            Box(k, Body, new Vector3(3.05f, 0.46f, 0), 1.4f, 0.03f, 0.84f, 0.005f);
            foreach (int s in Sides)
            {
                Box(k, Body, new Vector3(3.05f, 0.6f, s * 0.41f), 1.4f, 0.28f, 0.02f, 0.003f);
                Box(k, Body, new Vector3(s > 0 ? 3.74f : 2.36f, 0.6f, 0), 0.02f, 0.28f, 0.84f, 0.003f);
                foreach (int z in Sides)
                {
                    Box(k, Body, new Vector3(3.05f + s * 0.64f, 0.26f, z * 0.36f), 0.05f, 0.4f, 0.05f, 0.003f);
                    Lathe(k, Black, new Vector3(3.05f + s * 0.64f, 0.04f, z * 0.36f - 0.015f), Z, 14, (0, 0), (0, 0.04f), (0.03f, 0.04f), (0.03f, 0));
                }
            }
            for (int i = 0; i < 7; i++)
            {
                float z = -0.33f + i * 0.11f;
                if (i % 2 == 0) Lathe(k, Steel, new Vector3(2.45f, 0.515f, z), X, 12, (0, 0), (0, 0.04f), (1.2f, 0.04f), (1.2f, 0));
                else Tube(k, Steel, new Vector3(2.45f, 0.515f, z), new Vector3(3.65f, 0.515f, z), 0.08f, 0.004f);
            }
            foreach (float z in new[] { -0.22f, 0, 0.22f }) Lathe(k, Steel, new Vector3(2.48f, 0.595f, z), X, 12, (0, 0), (0, 0.04f), (1.2f, 0.04f), (1.2f, 0));
        }

        // ---------- 7. Mesa de rolos ----------

        /// <summary>Mesa de rolos com motor e corrente, 6,5 m, a meter a barra na serra; à entrada, uma mesa de esferas com uma chapa.</summary>
        public static void RollerTable(Link k)
        {
            const float x0 = -3.25f, x1 = 3.25f;
            foreach (int s in Sides) Box(k, Body, new Vector3(0, 0.79f, s * 0.37f), x1 - x0, 0.12f, 0.05f, 0.004f);
            for (float x = x0 + 0.15f; x < x1 - 0.1f; x += 0.31f)
            {
                Lathe(k, Roll, new Vector3(x, 0.822f, -0.33f), Z, 14, (0, 0), (0, 0.015f), (0.01f, 0.038f), (0.65f, 0.038f), (0.66f, 0.015f), (0.66f, 0));
                foreach (int s in Sides) Lathe(k, Steel, new Vector3(x, 0.822f, s * 0.33f), Z * s, 10, (0, 0), (0, 0.012f), (0.016f, 0.012f), (0.016f, 0));
            }
            foreach (float x in new[] { -3.0f, -1.0f, 1.0f, 3.0f })
            {
                foreach (int s in Sides)
                {
                    Box(k, Body, new Vector3(x, 0.371f, s * 0.37f), 0.08f, 0.718f, 0.06f, 0.004f);
                    Box(k, Body, new Vector3(x, 0.006f, s * 0.37f), 0.16f, 0.012f, 0.14f, 0.003f);
                }
                Box(k, Body, new Vector3(x, 0.2f, 0), 0.06f, 0.05f, 0.7f, 0.003f);
            }
            // Tapa-corrente amarelo à frente, motorredutor por baixo.
            Box(k, Yel, new Vector3(0, 0.8f, -0.43f), x1 - x0 - 0.2f, 0.15f, 0.05f, 0.006f);
            for (float x = x0 + 0.3f; x < x1 - 0.2f; x += 0.15f) Box(k, Black, new Vector3(x, 0.8f, -0.456f), 0.05f, 0.05f, 0.003f, 0.001f);
            Lathe(k, Body, new Vector3(2.2f, 0.5f, -0.25f), X, 20, (0, 0), (0, 0.08f), (0.02f, 0.1f), (0.38f, 0.1f), (0.4f, 0.08f), (0.4f, 0));
            Lathe(k, Black, new Vector3(2.15f, 0.5f, -0.25f), X, 16, (0, 0), (0, 0.07f), (0.05f, 0.07f), (0.05f, 0));
            Box(k, Body, new Vector3(2.7f, 0.52f, -0.25f), 0.2f, 0.26f, 0.24f, 0.01f);
            Box(k, Yel, new Vector3(2.75f, 0.67f, -0.42f), 0.14f, 0.2f, 0.05f, 0.006f);
            // Rolos de guia de pé, atrás, entre os rolos de baixo.
            for (int i = 1; i < 21; i += 4)
            {
                float x = x0 + 0.15f + 0.155f + i * 0.31f;
                Box(k, Body, new Vector3(x, 0.875f, 0.235f), 0.05f, 0.03f, 0.25f, 0.003f);
                Lathe(k, Roll, new Vector3(x, 0.89f, 0.1f), Y, 14, (0, 0), (0, 0.028f), (0.13f, 0.028f), (0.13f, 0));
            }
            // A barra que está a entrar na serra: o que sobra dos 6 m depois de cortada a primeira peça.
            Tube(k, Steel, new Vector3(-0.75f, Line, 0), new Vector3(4.05f, Line, 0), 0.08f, 0.004f);
            // Mesa de esferas à entrada, com uma chapa de alumínio à espera.
            Box(k, Body, new Vector3(-3.95f, 0.83f, 0), 1.2f, 0.03f, 0.9f, 0.006f);
            foreach (int x in Sides) foreach (int z in Sides)
                {
                    Box(k, Body, new Vector3(-3.95f + x * 0.54f, 0.41f, z * 0.39f), 0.06f, 0.81f, 0.06f, 0.003f);
                    Box(k, Body, new Vector3(-3.95f + x * 0.54f, 0.006f, z * 0.39f), 0.12f, 0.012f, 0.12f, 0.002f);
                }
            for (int i = 0; i < 4; i++) for (int j = 0; j < 3; j++) Ball(k, Steel, new Vector3(-4.4f + i * 0.3f, 0.857f, -0.3f + j * 0.3f), 0.012f, 8);
            Box(k, Alu, new Vector3(-3.95f, 0.871f, 0), 1.0f, 0.004f, 0.75f, 0.001f);
            // Poste com a botoneira pendurada e a coluna de luzes.
            Box(k, Body, new Vector3(-2.0f, 0.01f, -0.8f), 0.25f, 0.02f, 0.25f, 0.004f);
            Rod(k, Body, new Vector3(-2.0f, 0.02f, -0.8f), new Vector3(-2.0f, 2.0f, -0.8f), 0.03f, 12);
            Rod(k, Body, new Vector3(-2.0f, 1.98f, -0.8f), new Vector3(-2.0f, 1.98f, -0.55f), 0.02f, 10);
            Rod(k, Hose, new Vector3(-2.0f, 1.98f, -0.55f), new Vector3(-2.0f, 1.32f, -0.55f), 0.006f, 8);
            Box(k, Yel, new Vector3(-2.0f, 1.2f, -0.55f), 0.08f, 0.24f, 0.07f, 0.01f);
            for (int i = 0; i < 3; i++) Lathe(k, i == 0 ? Red : Black, new Vector3(-2.0f, 1.26f - i * 0.06f, -0.585f), -Z, 12, (0, 0), (0, 0.014f), (0.012f, 0.014f), (0.012f, 0));
            Beacon(k, new Vector3(-2.0f, 2.0f, -0.8f), 0.04f);
        }

        // ---------- 2. Guilhotina ----------

        /// <summary>Guilhotina hidráulica: a chapa de 3 × 1,5 m vai à frente sobre os braços, os pisadores prendem-na e a lâmina corta em z = 0; as chapas pequenas escorregam para a palete de trás.</summary>
        public static void Guillotine(Link k)
        {
            foreach (int s in Sides)
            {
                Box(k, Body, new Vector3(s * 1.7f, 0.975f, 0.2f), 0.3f, 1.95f, 1.1f, 0.01f);
                Box(k, Yel, new Vector3(s * 1.7f, 1.0f, -0.365f), 0.32f, 1.7f, 0.03f, 0.008f);
                Lathe(k, Black, new Vector3(s * 1.3f, 1.85f, 0.1f), Y, 20, (0, 0), (0, 0.1f), (0.38f, 0.1f), (0.4f, 0.07f), (0.45f, 0.07f), (0.45f, 0));
                k.On(Hose, Vector3.zero, X, Y, Z).Pipe(0.012f, 0.08f, new Vector3(s * 1.3f, 2.2f, 0.2f), new Vector3(s * 1.3f, 2.2f, 0.55f), new Vector3(s * 1.3f, 1.95f, 0.72f), new Vector3(-1.62f, 1.0f, 0.85f));
            }
            Box(k, Body, new Vector3(0, 0.415f, 0.1f), 3.1f, 0.83f, 0.6f, 0.01f);
            Box(k, Cast, new Vector3(0, 0.84f, -0.05f), 3.1f, 0.02f, 0.5f, 0.004f);
            Box(k, Body, new Vector3(0, 1.46f, 0.1f), 3.1f, 0.78f, 0.4f, 0.01f);
            for (int i = 0; i < 5; i++) Box(k, Body, new Vector3(-1.2f + i * 0.6f, 1.46f, -0.115f), 0.07f, 0.6f, 0.03f, 0.004f);
            Box(k, Body, new Vector3(0, 1.06f, 0.05f), 3.05f, 0.03f, 0.12f, 0.004f);
            Box(k, Steel, new Vector3(0, 0.99f, 0), 3.05f, 0.12f, 0.02f, 0.002f);
            // Pisadores: seis cilindros à frente da lâmina, com sapatas de borracha.
            for (int i = 0; i < 6; i++)
            {
                float x = -1.25f + i * 0.5f;
                Box(k, Body, new Vector3(x, 1.25f, -0.15f), 0.1f, 0.1f, 0.12f, 0.005f);
                Lathe(k, Body, new Vector3(x, 1.3f, -0.2f), -Y, 16, (0, 0), (0, 0.045f), (0.25f, 0.045f), (0.25f, 0));
                Lathe(k, Inox, new Vector3(x, 1.05f, -0.2f), -Y, 12, (0, 0), (0, 0.02f), (0.175f, 0.02f), (0.175f, 0));
                Lathe(k, Rubber, new Vector3(x, 0.875f, -0.2f), -Y, 14, (0, 0), (0, 0.035f), (0.019f, 0.035f), (0.019f, 0));
            }
            Stripes(k, new Vector3(-1.55f, 1.06f, -0.335f), new Vector3(1.55f, 1.06f, -0.335f), 0.12f, 0.03f, 0.11f);
            // Rampa de trás e a palete com as chapas cortadas.
            Bar(k, Galva, new Vector3(0, 0.8f, 0.42f), new Vector3(0, 0.48f, 1.0f), 2.6f, 0.01f, Y);
            foreach (int s in Sides)
            {
                Bar(k, Galva, new Vector3(s * 1.3f, 0.84f, 0.42f), new Vector3(s * 1.3f, 0.52f, 1.0f), 0.01f, 0.08f, Y);
                Rod(k, Body, new Vector3(s * 1.2f, 0.47f, 0.97f), new Vector3(s * 1.2f, 0, 0.97f), 0.02f, 8);
            }
            Pallet(k, new Vector3(0, 0, 1.5f));
            Stack(k, Steel, new Vector3(0, 0.144f, 1.5f), 1.0f, 0.75f, 6, 0.03f);
            // Grupo hidráulico atrás, à esquerda.
            Box(k, Body, new Vector3(-1.7f, 0.35f, 1.05f), 0.5f, 0.7f, 0.5f, 0.01f);
            Lathe(k, Body, new Vector3(-1.7f, 0.7f, 1.05f), Y, 18, (0, 0), (0, 0.12f), (0.3f, 0.12f), (0.32f, 0.08f), (0.32f, 0));
            // Braços à frente, a chapa grande por cortar, o pedal e o comando.
            foreach (float x in new[] { -1.1f, 0, 1.1f })
            {
                Box(k, Body, new Vector3(x, 0.82f, -0.985f), 0.08f, 0.06f, 1.33f, 0.004f);
                Box(k, Body, new Vector3(x, 0.401f, -1.6f), 0.06f, 0.778f, 0.06f, 0.003f);
                Box(k, Body, new Vector3(x, 0.006f, -1.6f), 0.14f, 0.012f, 0.14f, 0.002f);
            }
            Box(k, Steel, new Vector3(0, 0.852f, -0.835f), 3.0f, 0.004f, 1.53f, 0.001f);
            Box(k, Yel, new Vector3(-0.5f, 0.07f, -2.05f), 0.24f, 0.14f, 0.3f, 0.02f);
            Box(k, Black, new Vector3(-0.5f, 0.05f, -2.19f), 0.16f, 0.02f, 0.05f, 0.004f);
            k.On(Hose, Vector3.zero, X, Y, Z).Pipe(0.008f, 0.1f, new Vector3(-0.5f, 0.02f, -1.9f), new Vector3(-0.9f, 0.02f, -1.5f), new Vector3(-1.5f, 0.02f, -0.6f), new Vector3(-1.56f, 0.2f, -0.36f));
            Panel(k, new Vector3(-1.7f, 1.4f, -0.47f), 0.3f, 0.42f, 0.18f);
            Beacon(k, new Vector3(-1.7f, 1.95f, 0.65f), 0.08f);
        }

        // ---------- 3. Serração ----------

        /// <summary>Serração de fita horizontal: o tronco fica preso na cama e a cabeça anda nos carris, a tirar uma tábua de cada vez; atrás, o tapete com a viga e as tábuas, e a pilha.</summary>
        public static void Sawmill(Link k)
        {
            for (int i = 0; i < 10; i++) Box(k, Body, new Vector3(-4.5f + i * 1.0f, 0.035f, 0), 0.16f, 0.07f, 2.3f, 0.006f);
            foreach (int s in Sides)
            {
                Box(k, Steel, new Vector3(0, 0.1f, s * 0.95f), 9.2f, 0.06f, 0.06f, 0.004f);
                Box(k, Body, new Vector3(-0.6f, 0.22f, s * 0.42f), 7.6f, 0.3f, 0.14f, 0.008f);
            }
            foreach (float x in new[] { -3.4f, -2.0f, -0.6f, 0.8f, 2.2f }) Box(k, Body, new Vector3(x, 0.42f, 0), 0.14f, 0.1f, 1.1f, 0.006f);
            // O tronco, com casca e os topos de madeira.
            Lathe(k, Bark, new Vector3(-3.8f, 0.78f, 0), X, 22, (0, 0), (0, 0.31f), (0.3f, 0.315f), (3.2f, 0.3f), (6.4f, 0.275f), (6.4f, 0));
            Lathe(k, Wood, new Vector3(-3.806f, 0.78f, 0), X, 22, (0, 0), (0, 0.302f), (0.006f, 0.302f), (0.006f, 0));
            Lathe(k, Wood, new Vector3(2.6f, 0.78f, 0), X, 22, (0, 0), (0, 0.27f), (0.006f, 0.27f), (0.006f, 0));
            // Grampos amarelos à frente, com cilindro, e batentes atrás.
            foreach (float x in new[] { -3.4f, -2.0f, -0.6f })
            {
                Box(k, Yel, new Vector3(x, 0.62f, -0.5f), 0.14f, 0.5f, 0.14f, 0.01f);
                Bar(k, Steel, new Vector3(x, 0.84f, -0.46f), new Vector3(x, 0.95f, -0.22f), 0.06f, 0.04f, Y);
                Rod(k, Black, new Vector3(x + 0.1f, 0.48f, -0.6f), new Vector3(x + 0.1f, 0.84f, -0.54f), 0.03f, 12);
                Box(k, Yel, new Vector3(x, 0.72f, 0.42f), 0.1f, 0.5f, 0.08f, 0.008f);
            }
            // Cabeça: rodados nos carris, pernas, viga de cima, os dois volantes tapados, guias e a fita.
            const float h = 1.6f;
            foreach (int s in Sides)
            {
                Box(k, Body, new Vector3(h, 0.21f, s * 0.95f), 0.7f, 0.14f, 0.2f, 0.008f);
                foreach (float x in new[] { h - 0.25f, h + 0.25f }) Lathe(k, Steel, new Vector3(x, 0.19f, s * 0.95f - 0.05f), Z, 16, (0, 0), (0, 0.06f), (0.1f, 0.06f), (0.1f, 0));
                Box(k, Body, new Vector3(h, 1.11f, s * 1.12f), 0.3f, 1.66f, 0.2f, 0.01f);
                Lathe(k, Yel, new Vector3(h - 0.14f, 1.42f, s * 0.78f), X, 32, (0, 0), (0, 0.43f), (0.03f, 0.45f), (0.25f, 0.45f), (0.28f, 0.43f), (0.28f, 0));
                Box(k, Yel, new Vector3(h, 1.75f, s * 0.78f), 0.28f, 0.36f, 0.9f, 0.02f);
                Box(k, Body, new Vector3(h, 1.46f, s * 0.29f), 0.1f, 0.9f, 0.06f, 0.004f);
                Box(k, Steel, new Vector3(h, 1.0f, s * 0.29f), 0.06f, 0.06f, 0.08f, 0.004f);
            }
            Box(k, Body, new Vector3(h, 2.06f, 0), 0.36f, 0.26f, 2.5f, 0.01f);
            Box(k, Blade, new Vector3(h, 0.97f, 0), 0.0016f, 0.05f, 1.3f, 0.0005f);
            Lathe(k, Body, new Vector3(h + 0.14f, 1.42f, 0.78f), X, 20, (0, 0), (0, 0.17f), (0.4f, 0.17f), (0.42f, 0.12f), (0.42f, 0));
            Lathe(k, Black, new Vector3(h + 0.56f, 1.42f, 0.78f), X, 20, (0, 0), (0, 0.13f), (0.03f, 0.13f), (0.03f, 0));
            // Serradura: tubo para fora e o monte no chão; o comando com manípulo e a coluna de luzes.
            k.On(Galva, Vector3.zero, X, Y, Z).Pipe(0.07f, 0.15f, new Vector3(h + 0.15f, 0.98f, -0.4f), new Vector3(h + 0.5f, 0.8f, -0.75f), new Vector3(h + 0.7f, 0.28f, -1.05f));
            Lathe(k, Dust, new Vector3(h + 0.75f, 0, -1.2f), Y, 20, (0, 0.5f), (0.08f, 0.35f), (0.16f, 0.12f), (0.19f, 0));
            Box(k, Body, new Vector3(2.7f, 0.5f, -1.5f), 0.12f, 1.0f, 0.12f, 0.004f);
            Box(k, Body, new Vector3(2.7f, 0.006f, -1.5f), 0.3f, 0.012f, 0.3f, 0.003f);
            Panel(k, new Vector3(2.7f, 1.15f, -1.5f), 0.5f, 0.3f, 0.18f);
            Rod(k, Black, new Vector3(2.88f, 1.3f, -1.5f), new Vector3(2.88f, 1.42f, -1.52f), 0.01f, 8);
            Ball(k, Red, new Vector3(2.88f, 1.44f, -1.52f), 0.022f);
            Beacon(k, new Vector3(h, 2.19f, -1.0f), 0.05f);
            // Tapete de rolos atrás, com a viga e uma tábua acabadas de sair.
            Frame(k, Galva, 0.0f, 4.0f, 1.35f, 2.15f, 0.72f, 0.1f, 0.06f, 3);
            Rollers(k, 0.15f, 3.85f, 0.25f, 0.75f, 0.03f, 0.74f, 1.75f);
            Box(k, Pine, new Vector3(2.0f, 0.85f, 1.55f), 3.2f, 0.2f, 0.2f, 0.004f);
            Box(k, Pine, new Vector3(2.0f, 0.775f, 1.95f), 3.0f, 0.05f, 0.26f, 0.003f);
            // Pilha de tábuas com separadores, e uma costaneira de casca no chão.
            for (int l = 0; l < 4; l++)
            {
                float y = 0.08f + l * 0.08f;
                for (int b = 0; b < 4; b++) Box(k, Pine, new Vector3(2.6f + (Hash(l, b, 3) - 0.5f) * 0.06f, y + 0.025f, 2.66f + b * 0.23f), 3.0f, 0.05f, 0.2f, 0.003f);
                foreach (float x in new[] { 1.4f, 2.6f, 3.8f }) Box(k, Pine, new Vector3(x, y - 0.015f, 3.0f), 0.03f, 0.03f, 1.0f, 0.002f);
            }
            Tilted(k, Bark, new Vector3(-1.4f, 0.04f, -1.3f), Quaternion.Euler(0, 8, 0), 2.4f, 0.07f, 0.24f, 0.02f);
        }

        // ---------- 4. Desenrolador ----------

        /// <summary>Linha de corte ao comprimento: a bobina desenrola, os rolos endireitam a chapa, a tesoura corta-a e as chapas vão para a palete.</summary>
        public static void CoilLine(Link k)
        {
            // Desenrolador: base, apoio amarelo, veio e a bobina.
            Box(k, Body, new Vector3(-3.7f, 0.12f, 0.15f), 1.5f, 0.24f, 1.6f, 0.01f);
            k.On(Yel, new Vector3(-3.7f, 0, 0.6f), X, Y, Z).Plate(Mold.Round(4, (-0.7f, 0.24f, 0.02f), (0.7f, 0.24f, 0.02f), (0.3f, 1.35f, 0.12f), (-0.3f, 1.35f, 0.12f)), 0, 0.35f, 0.01f, 1);
            Lathe(k, Steel, new Vector3(-3.7f, 1.0f, 0.6f), -Z, 24, (0, 0), (0, 0.235f), (1.2f, 0.235f), (1.25f, 0.18f), (1.25f, 0));
            Lathe(k, Steel, new Vector3(-3.7f, 1.0f, -0.5f), Z, 48, (0, 0.24f), (0, 0.65f), (1.0f, 0.65f), (1.0f, 0.24f));
            foreach (float r in new[] { 0.35f, 0.47f, 0.58f })
                foreach (float z in new[] { -0.501f, 0.501f }) Lathe(k, Iron, new Vector3(-3.7f, 1.0f, z), Z, 48, (0, r), (0, r + 0.004f));
            Lathe(k, Body, new Vector3(-3.7f, 1.0f, 0.95f), Z, 20, (0, 0), (0, 0.16f), (0.38f, 0.16f), (0.4f, 0.11f), (0.4f, 0));
            // A chapa sai da bobina, tangente, até aos rolos de endireitar, e segue direita até à tesoura.
            Bar(k, Steel, new Vector3(-3.5f, 1.618f, 0), new Vector3(-1.6f, 1.0015f, 0), 1.0f, 0.003f, Y, 0.0005f);
            Box(k, Steel, new Vector3(-0.575f, 1.0015f, 0), 2.05f, 0.003f, 1.0f, 0.0005f);
            // Endireitadora: base, chapa de trás, chapa baixa à frente, rolos, tampa amarela e motor.
            Box(k, Body, new Vector3(-1.0f, 0.3f, 0), 1.2f, 0.6f, 1.2f, 0.01f);
            Box(k, Body, new Vector3(-1.0f, 0.95f, 0.64f), 1.2f, 0.7f, 0.08f, 0.006f);
            Box(k, Body, new Vector3(-1.0f, 0.725f, -0.64f), 1.2f, 0.25f, 0.08f, 0.006f);
            for (int i = 0; i < 9; i++)
            {
                float x = -1.45f + i * 0.1125f, y = i % 2 == 0 ? 0.94f : 1.063f;
                Lathe(k, Roll, new Vector3(x, y, -0.6f), Z, 16, (0, 0), (0, 0.055f), (1.2f, 0.055f), (1.2f, 0));
                Box(k, Steel, new Vector3(x, y, -0.63f), 0.08f, 0.08f, 0.06f, 0.004f);
            }
            foreach (float x in new[] { -1.57f, -0.43f }) Box(k, Body, new Vector3(x, 1.1f, -0.64f), 0.06f, 0.5f, 0.08f, 0.004f);
            Box(k, Yel, new Vector3(-1.0f, 1.42f, 0), 1.26f, 0.24f, 1.36f, 0.02f);
            Box(k, Body, new Vector3(-1.0f, 0.95f, 0.83f), 0.9f, 0.6f, 0.3f, 0.01f);
            Lathe(k, Body, new Vector3(-1.0f, 0.95f, 0.98f), Z, 20, (0, 0), (0, 0.15f), (0.4f, 0.15f), (0.42f, 0.1f), (0.42f, 0));
            // Tesoura: dois pilares, banco, viga de cima com a lâmina, riscas na frente e cilindros.
            foreach (int s in Sides)
            {
                Box(k, Body, new Vector3(0.6f, 0.95f, s * 0.68f), 0.42f, 1.9f, 0.22f, 0.01f);
                Lathe(k, Black, new Vector3(0.6f, 1.87f, s * 0.45f), Y, 18, (0, 0), (0, 0.08f), (0.28f, 0.08f), (0.3f, 0.05f), (0.3f, 0));
            }
            Box(k, Body, new Vector3(0.6f, 0.5f, 0), 0.42f, 1.0f, 1.14f, 0.008f);
            Box(k, Body, new Vector3(0.6f, 1.62f, 0), 0.42f, 0.5f, 1.58f, 0.01f);
            Box(k, Body, new Vector3(0.6f, 1.32f, 0), 0.12f, 0.12f, 1.14f, 0.004f);
            Box(k, Steel, new Vector3(0.6f, 1.2f, 0), 0.04f, 0.12f, 1.14f, 0.002f);
            Stripes(k, new Vector3(0.385f, 1.62f, -0.75f), new Vector3(0.385f, 1.62f, 0.75f), 0.16f, 0.02f, 0.1f);
            // Tapete de saída com rolos, duas chapas cortadas, e a palete com a pilha.
            Frame(k, Galva, 0.95f, 4.7f, -0.56f, 0.56f, 0.965f, 0.12f, 0.06f, 3);
            Rollers(k, 1.1f, 4.55f, 0.3f, 1.0f, 0.035f, 1.04f);
            foreach (float x in new[] { 1.7f, 3.5f }) Box(k, Steel, new Vector3(x, 1.0015f, 0), 1.0f, 0.003f, 1.0f, 0.0005f);
            Pallet(k, new Vector3(5.4f, 0, 0), 1.2f, 1.0f);
            Stack(k, Steel, new Vector3(5.4f, 0.144f, 0), 1.0f, 1.0f, 6, 0.025f);
            // Comando num pé e a coluna de luzes em cima da tesoura.
            Box(k, Body, new Vector3(-0.3f, 0.55f, -1.2f), 0.12f, 1.1f, 0.12f, 0.004f);
            Box(k, Body, new Vector3(-0.3f, 0.006f, -1.2f), 0.3f, 0.012f, 0.3f, 0.003f);
            Panel(k, new Vector3(-0.3f, 1.25f, -1.2f), 0.5f, 0.36f, 0.16f);
            Beacon(k, new Vector3(0.6f, 1.87f, -0.62f), 0.06f);
        }

        // ---------- 5. Moinho ----------

        /// <summary>Moinho de plástico: o tapete inclinado deita as sobras na tremonha, as facas trituram-nas e o grão cai na caixa e no saco grande.</summary>
        public static void Granulator(Link k)
        {
            foreach (int x in Sides) foreach (int z in Sides) Box(k, Body, new Vector3(x * 0.42f, 0.3f, z * 0.36f), 0.1f, 0.6f, 0.1f, 0.004f);
            Box(k, Body, new Vector3(0, 0.57f, 0), 1.0f, 0.06f, 0.86f, 0.004f);
            Box(k, Body, new Vector3(0, 0.98f, 0), 0.95f, 0.76f, 0.86f, 0.012f);
            // Porta da câmara das facas, aparafusada, com puxadores.
            Box(k, Body, new Vector3(0, 1.0f, -0.45f), 0.72f, 0.56f, 0.04f, 0.008f);
            for (int i = 0; i < 4; i++)
                foreach (int s in Sides)
                {
                    Lathe(k, Bolt, new Vector3(-0.3f + i * 0.2f, 1.0f + s * 0.24f, -0.47f), -Z, 6, (0, 0), (0, 0.016f), (0.012f, 0.016f), (0.012f, 0));
                    Lathe(k, Bolt, new Vector3(s * 0.32f, 0.82f + i * 0.12f, -0.47f), -Z, 6, (0, 0), (0, 0.016f), (0.012f, 0.016f), (0.012f, 0));
                }
            foreach (int s in Sides) Rod(k, Inox, new Vector3(s * 0.12f, 0.95f, -0.5f), new Vector3(s * 0.12f, 1.07f, -0.5f), 0.01f, 8);
            // Tremonha amarela, escura por dentro, cheia de sobras de várias cores.
            k.On(Yel, new Vector3(0, 1.36f, 0), X, Z, Y).Cast((0, 0, Mold.Rect(0.84f, 0.76f, 0.02f)), (0.6f, 0, Mold.Rect(1.4f, 1.2f, 0.03f)));
            Box(k, Black, new Vector3(0, 1.962f, 0), 1.3f, 0.004f, 1.1f, 0.002f);
            string[] colours = { Blue, White, Red, Green, Black, Blue, White, Red, Green };
            for (int i = 0; i < 16; i++) Scrap(k, colours[i % colours.Length], i, new Vector3((Hash(i, 1, 3) - 0.5f) * 1.0f, 1.99f + Hash(i, 3, 3) * 0.16f, (Hash(i, 2, 3) - 0.5f) * 0.8f));
            // Motor ao lado com a tampa da correia, redonda e amarela.
            Box(k, Body, new Vector3(0.72f, 0.62f, 0.12f), 0.4f, 0.06f, 0.34f, 0.004f);
            Lathe(k, Body, new Vector3(0.5f, 0.82f, 0.12f), X, 20, (0, 0), (0, 0.16f), (0.42f, 0.16f), (0.45f, 0.1f), (0.45f, 0));
            Lathe(k, Yel, new Vector3(0.475f, 1.05f, 0.05f), X, 32, (0, 0), (0, 0.3f), (0.02f, 0.32f), (0.12f, 0.32f), (0.14f, 0.3f), (0.14f, 0));
            // Saída: rampa, o fio de grão, a caixa transparente e o saco grande na palete.
            Bar(k, Inox, new Vector3(0, 0.6f, -0.32f), new Vector3(0, 0.46f, -0.68f), 0.24f, 0.01f, Y);
            Lathe(k, Grain, new Vector3(0, 0.46f, -0.75f), -Y, 12, (0, 0), (0, 0.03f), (0.15f, 0.045f), (0.15f, 0));
            Box(k, Pane, new Vector3(0, 0.2f, -1.1f), 0.6f, 0.4f, 0.006f, 0.002f);
            Box(k, Pane, new Vector3(0, 0.2f, -0.66f), 0.6f, 0.4f, 0.006f, 0.002f);
            foreach (int s in Sides) Box(k, Pane, new Vector3(s * 0.3f, 0.2f, -0.88f), 0.006f, 0.4f, 0.44f, 0.002f);
            Box(k, Pane, new Vector3(0, 0.003f, -0.88f), 0.6f, 0.006f, 0.44f, 0.002f);
            Box(k, Grain, new Vector3(0, 0.15f, -0.88f), 0.585f, 0.29f, 0.425f, 0.004f);
            Lathe(k, Grain, new Vector3(0, 0.295f, -0.88f), Y, 16, (0, 0.2f), (0.05f, 0.09f), (0.07f, 0));
            Pallet(k, new Vector3(1.45f, 0, -0.25f), 1.2f, 1.0f);
            Box(k, White, new Vector3(1.45f, 0.594f, -0.25f), 0.9f, 0.9f, 0.9f, 0.05f);
            Box(k, Grain, new Vector3(1.45f, 1.04f, -0.25f), 0.8f, 0.012f, 0.8f, 0.004f);
            Lathe(k, Grain, new Vector3(1.45f, 1.046f, -0.25f), Y, 16, (0, 0.38f), (0.07f, 0.2f), (0.11f, 0));
            foreach (int s in Sides)
            {
                Box(k, White, new Vector3(1.45f, 1.07f, -0.25f + s * 0.445f), 0.9f, 0.06f, 0.01f, 0.003f);
                Box(k, White, new Vector3(1.45f + s * 0.445f, 1.07f, -0.25f), 0.01f, 0.06f, 0.9f, 0.003f);
                Box(k, Blue, new Vector3(1.45f + s * 0.3f, 0.6f, -0.702f), 0.02f, 0.85f, 0.004f, 0.001f);
                Box(k, White, new Vector3(1.45f + s * 0.38f, 1.17f, -0.25f - 0.38f), 0.04f, 0.16f, 0.012f, 0.003f);
                Box(k, White, new Vector3(1.45f + s * 0.38f, 1.17f, -0.25f + 0.38f), 0.04f, 0.16f, 0.012f, 0.003f);
            }
            // Tapete inclinado com taliscas, pés e a caixa de carga em baixo.
            Vector3 B = new Vector3(-2.85f, 0.55f, 0), T = new Vector3(-0.6f, 2.25f, 0);
            Vector3 d = (T - B).normalized, n = new Vector3(-d.y, d.x, 0);
            foreach (int s in Sides) Bar(k, Galva, B - n * 0.05f + Z * s * 0.31f, T - n * 0.05f + Z * s * 0.31f, 0.012f, 0.16f, Y);
            Bar(k, Belt, B, T, 0.56f, 0.012f, Y, 0.002f);
            for (float s = 0.2f; s < (T - B).magnitude - 0.1f; s += 0.3f)
            {
                var p = B + d * s + n * 0.02f;
                Bar(k, Black, p - Z * 0.27f, p + Z * 0.27f, 0.012f, 0.04f, n, 0.002f);
            }
            foreach (var p in new[] { B, T }) Lathe(k, Galva, p - n * 0.066f - Z * 0.3f, Z, 16, (0, 0), (0, 0.06f), (0.6f, 0.06f), (0.6f, 0));
            foreach (float s in new[] { 0.35f, 2.0f })
            {
                var p = B + d * s - n * 0.12f;
                foreach (int z in Sides) Rod(k, Galva, new Vector3(p.x, p.y, z * 0.3f), new Vector3(p.x, 0, z * 0.3f), 0.022f, 10);
                Rod(k, Galva, new Vector3(p.x, 0.3f, -0.3f), new Vector3(p.x, 0.3f, 0.3f), 0.015f, 8);
            }
            foreach (int s in Sides)
            {
                Box(k, Galva, new Vector3(-2.95f + s * 0.35f, 0.45f, 0), 0.01f, 0.5f, 0.75f, 0.003f);
                Box(k, Galva, new Vector3(-2.95f, 0.45f, s * 0.375f), 0.7f, 0.5f, 0.01f, 0.003f);
                foreach (int z in Sides) Box(k, Galva, new Vector3(-2.95f + s * 0.33f, 0.1f, z * 0.35f), 0.04f, 0.2f, 0.04f, 0.003f);
            }
            Box(k, Galva, new Vector3(-2.95f, 0.205f, 0), 0.7f, 0.01f, 0.75f, 0.003f);
            for (int i = 0; i < 4; i++) Scrap(k, colours[(i + 2) % colours.Length], 20 + i, B + d * (0.8f + i * 0.5f) + n * 0.07f);
            // Comando num poste à frente, à direita, com a coluna de luzes.
            Rod(k, Body, new Vector3(0.62f, 0, -0.6f), new Vector3(0.62f, 1.28f, -0.6f), 0.025f, 10);
            Box(k, Body, new Vector3(0.62f, 0.006f, -0.6f), 0.2f, 0.012f, 0.2f, 0.003f);
            Panel(k, new Vector3(0.62f, 1.45f, -0.6f), 0.3f, 0.36f, 0.12f);
            Beacon(k, new Vector3(0.62f, 1.63f, -0.6f), 0.05f);
        }

        /// <summary>Uma sobra de plástico: caixa partida, bocado de tubo ou garrafa, virada ao acaso.</summary>
        static void Scrap(Link k, string m, int i, Vector3 p)
        {
            var q = Quaternion.Euler(Hash(i, 4, 3) * 70 - 35, Hash(i, 5, 3) * 360, Hash(i, 6, 3) * 50 - 25);
            if (i % 3 == 0) Tilted(k, m, p, q, 0.3f, 0.14f, 0.2f, 0.012f);
            else if (i % 3 == 1)
            {
                var d = q * X;
                Lathe(k, m, p - d * 0.17f, d, 12, (0, 0), (0, 0.035f), (0.34f, 0.035f), (0.34f, 0));
            }
            else
            {
                var d = q * Y;
                Lathe(k, m, p - d * 0.12f, d, 12, (0, 0), (0, 0.04f), (0.15f, 0.04f), (0.19f, 0.015f), (0.24f, 0.015f), (0.24f, 0));
            }
        }

        // ---------- 6. Mesa de corte de vidro ----------

        /// <summary>Mesa de corte de vidro: a ponte risca a chapa grande em grelha; ao lado, a mesa de partir com os vidros pequenos e o cavalete.</summary>
        public static void GlassTable(Link k)
        {
            foreach (float x in new[] { -1.9f, 0, 1.9f })
                foreach (int z in Sides)
                {
                    Box(k, Body, new Vector3(x, 0.33f, z * 1.15f), 0.1f, 0.66f, 0.1f, 0.004f);
                    Lathe(k, Black, new Vector3(x, 0, z * 1.15f), Y, 12, (0, 0), (0, 0.06f), (0.02f, 0.06f), (0.02f, 0));
                }
            Box(k, Body, new Vector3(0, 0.755f, 0), 4.2f, 0.19f, 2.5f, 0.01f);
            Box(k, Felt, new Vector3(0, 0.875f, 0), 4.0f, 0.05f, 2.4f, 0.006f);
            foreach (int s in Sides)
            {
                Box(k, Body, new Vector3(0, 0.88f, s * 1.33f), 4.3f, 0.16f, 0.14f, 0.006f);
                Box(k, Steel, new Vector3(0, 0.975f, s * 1.33f), 4.3f, 0.03f, 0.04f, 0.003f);
                foreach (int e in Sides) Box(k, Yel, new Vector3(e * 2.17f, 0.88f, s * 1.33f), 0.08f, 0.22f, 0.2f, 0.01f);
                // Pernas da ponte, com tampas amarelas.
                Box(k, Body, new Vector3(-0.4f, 1.12f, s * 1.33f), 0.3f, 0.3f, 0.18f, 0.01f);
                Box(k, Yel, new Vector3(-0.4f, 1.12f, s * 1.435f), 0.32f, 0.28f, 0.03f, 0.008f);
                Box(k, Yel, new Vector3(-0.4f, 1.35f, s * 1.45f), 0.3f, 0.34f, 0.04f, 0.01f);
            }
            Box(k, Body, new Vector3(-0.4f, 1.35f, 0), 0.24f, 0.2f, 2.86f, 0.01f);
            Box(k, Black, new Vector3(-0.4f, 1.475f, -0.2f), 0.12f, 0.05f, 2.2f, 0.006f);
            // Cabeça de corte com a roda de metal duro.
            Box(k, Yel, new Vector3(-0.6f, 1.26f, 0.35f), 0.16f, 0.36f, 0.22f, 0.012f);
            Rod(k, Inox, new Vector3(-0.6f, 1.08f, 0.35f), new Vector3(-0.6f, 0.925f, 0.35f), 0.012f, 10);
            Lathe(k, Steel, new Vector3(-0.6f, 0.917f, 0.345f), Z, 14, (0, 0), (0, 0.01f), (0.01f, 0.01f), (0.01f, 0));
            // A chapa grande de vidro, já riscada em grelha; a risca da cabeça vai a meio.
            Box(k, Pane, new Vector3(0, 0.903f, 0), 3.6f, 0.006f, 2.25f, 0.002f);
            foreach (float x in new[] { -1.2f, 0, 0.6f, 1.2f }) Box(k, Inox, new Vector3(x, 0.9063f, 0), 0.003f, 0.0006f, 2.25f, 0);
            Box(k, Inox, new Vector3(-0.6f, 0.9063f, (-1.125f + 0.35f) / 2), 0.003f, 0.0006f, 0.35f + 1.125f, 0);
            foreach (float z in new[] { -0.675f, -0.225f, 0.225f, 0.675f }) Box(k, Inox, new Vector3(0, 0.9063f, z), 3.6f, 0.0006f, 0.003f, 0);
            // Mesa de partir, ao lado, com os vidros de 60 × 40 cm.
            foreach (int x in Sides) foreach (int z in Sides) Box(k, Body, new Vector3(3.15f + x * 0.65f, 0.42f, -0.55f + z * 0.55f), 0.08f, 0.84f, 0.08f, 0.004f);
            Box(k, Dark, new Vector3(3.15f, 0.875f, -0.55f), 1.5f, 0.05f, 1.3f, 0.006f);
            Box(k, Yel, new Vector3(3.15f, 0.875f, -1.205f), 1.5f, 0.05f, 0.012f, 0.004f);
            for (int i = 0; i < 5; i++) for (int j = 0; j < 4; j++) Lathe(k, Black, new Vector3(2.55f + i * 0.3f, 0.9f, -1.05f + j * 0.33f), Y, 8, (0, 0.008f), (0.0005f, 0));
            foreach (var p in new[] { new Vector2(2.8f, -0.9f), new Vector2(3.48f, -0.88f), new Vector2(2.8f, -0.3f), new Vector2(3.5f, -0.27f) })
                Box(k, Pane, new Vector3(p.x, 0.903f, p.y), 0.6f, 0.006f, 0.4f, 0.002f);
            // Cavalete em A com vidros encostados dos dois lados.
            Box(k, Body, new Vector3(3.4f, 0.08f, 1.2f), 1.3f, 0.1f, 0.9f, 0.006f);
            foreach (int x in Sides) foreach (int z in Sides) Lathe(k, Black, new Vector3(3.4f + x * 0.55f, 0.03f, 1.2f + z * 0.38f - 0.012f), Z, 12, (0, 0), (0, 0.03f), (0.024f, 0.03f), (0.024f, 0));
            foreach (int s in Sides)
            {
                Box(k, Rubber, new Vector3(3.4f, 0.15f, 1.2f + s * 0.38f), 1.25f, 0.04f, 0.08f, 0.004f);
                foreach (float x in new[] { 2.82f, 3.98f }) Rod(k, Body, new Vector3(x, 0.13f, 1.2f + s * 0.36f), new Vector3(x, 1.5f, 1.2f + s * 0.06f), 0.025f, 10);
                float a = Mathf.Atan2(0.3f, 1.37f) * Mathf.Rad2Deg;
                var q = Quaternion.Euler(-s * a, 0, 0);
                for (int i = 0; i < 3; i++)
                    foreach (float x in new[] { 3.1f, 3.7f })
                        Tilted(k, Pane, new Vector3(x, 0.17f, 1.2f + s * (0.385f + i * 0.012f)) + q * Y * 0.2f, q, 0.58f, 0.4f, 0.006f, 0.002f);
            }
            Box(k, Body, new Vector3(3.4f, 1.52f, 1.2f), 1.25f, 0.05f, 0.12f, 0.004f);
            // Comando num pé, ao canto, com a coluna de luzes.
            Box(k, Body, new Vector3(-1.7f, 0.55f, -1.8f), 0.12f, 1.1f, 0.12f, 0.004f);
            Box(k, Body, new Vector3(-1.7f, 0.006f, -1.8f), 0.3f, 0.012f, 0.3f, 0.003f);
            Panel(k, new Vector3(-1.7f, 1.25f, -1.82f), 0.45f, 0.34f, 0.14f);
            Beacon(k, new Vector3(-1.7f, 1.42f, -1.8f), 0.04f);
        }

        // ---------- 8. Ponte rolante ----------

        /// <summary>
        /// Ponte rolante de uma viga, no espaço do anexo: colunas e caminhos de rolamento dos dois lados (x = ±span), a viga
        /// amarela em z = at e o diferencial em x = hoist, a levar um molho de barras de 6 m pendurado num balancim.
        /// </summary>
        public static void Crane(Link k, float span, float half, float at, float hoist)
        {
            foreach (int s in Sides)
            {
                for (float z = -half; z <= half + 0.01f; z += 2 * half / 5)
                {
                    Box(k, Body, new Vector3(s * span, 2.55f, z), 0.24f, 5.1f, 0.24f, 0.006f);
                    Box(k, Body, new Vector3(s * span, 0.01f, z), 0.3f, 0.02f, 0.4f, 0.004f);
                    Box(k, Body, new Vector3(s * span, 4.95f, z), 0.3f, 0.2f, 0.36f, 0.006f);
                }
                Box(k, Body, new Vector3(s * span, 5.25f, 0), 0.3f, 0.3f, half * 2 + 0.4f, 0.008f);
                Box(k, Steel, new Vector3(s * span, 5.43f, 0), 0.06f, 0.06f, half * 2 + 0.4f, 0.004f);
                // Cabeceiras com rodas, e riscas nas pontas da viga.
                Box(k, Yel, new Vector3(s * span, 5.62f, at), 0.28f, 0.3f, 2.6f, 0.015f);
                foreach (int z in Sides) Lathe(k, Steel, new Vector3(s * span - 0.13f, 5.56f, at + z * 1.0f), X, 20, (0, 0), (0, 0.1f), (0.26f, 0.1f), (0.26f, 0));
                Stripes(k, new Vector3(s * (span - 0.85f), 5.95f, at - 0.235f), new Vector3(s * (span - 0.2f), 5.95f, at - 0.235f), 0.66f, 0.02f, 0.11f);
            }
            Box(k, Yel, new Vector3(0, 5.95f, at), span * 2 - 0.4f, 0.7f, 0.45f, 0.015f);
            Box(k, Body, new Vector3(0, 5.585f, at), span * 2 - 0.4f, 0.03f, 0.5f, 0.004f);
            // Diferencial por baixo da viga: corpo, motor, redutor e caixa do comando.
            foreach (int x in Sides) foreach (int z in Sides) Box(k, Body, new Vector3(hoist + x * 0.3f, 5.53f, at + z * 0.28f), 0.1f, 0.08f, 0.06f, 0.004f);
            Box(k, Cast, new Vector3(hoist, 5.26f, at), 0.9f, 0.5f, 0.6f, 0.02f);
            Lathe(k, Cast, new Vector3(hoist - 0.45f, 5.25f, at), -X, 20, (0, 0), (0, 0.17f), (0.3f, 0.17f), (0.33f, 0.12f), (0.33f, 0));
            Box(k, Cast, new Vector3(hoist + 0.55f, 5.25f, at), 0.2f, 0.4f, 0.4f, 0.015f);
            Box(k, Cab, new Vector3(hoist, 5.22f, at - 0.36f), 0.4f, 0.3f, 0.12f, 0.01f);
            // Cabos, moitão com o gancho, balancim amarelo e as cintas à volta do molho.
            foreach (int x in Sides) foreach (int z in Sides) Rod(k, Steel, new Vector3(hoist + x * 0.07f, 5.01f, at + z * 0.05f), new Vector3(hoist + x * 0.07f, 3.68f, at + z * 0.05f), 0.008f, 6);
            Box(k, Yel, new Vector3(hoist, 3.55f, at), 0.26f, 0.3f, 0.16f, 0.012f);
            k.On(Steel, Vector3.zero, X, Y, Z).Pipe(0.025f, 0.05f, new Vector3(hoist, 3.4f, at), new Vector3(hoist, 3.2f, at), new Vector3(hoist + 0.13f, 3.2f, at), new Vector3(hoist + 0.13f, 3.3f, at));
            foreach (int s in Sides)
            {
                Bar(k, Strap, new Vector3(hoist, 3.22f, at), new Vector3(hoist, 3.13f, at + s * 0.9f), 0.05f, 0.008f, Y, 0.002f);
                Box(k, Yel, new Vector3(hoist, 2.92f, at + s * 1.6f), 0.04f, 0.08f, 0.08f, 0.004f);
                Bar(k, Strap, new Vector3(hoist, 2.9f, at + s * 1.6f), new Vector3(hoist, 2.56f, at + s * 1.6f), 0.06f, 0.008f, Z, 0.002f);
                Lathe(k, Strap, new Vector3(hoist, 2.42f, at + s * 1.6f - 0.03f), Z, 20, (0, 0.135f), (0, 0.15f), (0.06f, 0.15f), (0.06f, 0.135f));
            }
            Box(k, Yel, new Vector3(hoist, 3.04f, at), 0.14f, 0.18f, 3.6f, 0.01f);
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    Lathe(k, Steel, new Vector3(hoist + i * 0.072f, 2.42f + j * 0.072f, at - 3), Z, 10, (0, 0), (0, 0.035f), (6, 0.035f), (6, 0));
            // Botoneira pendurada.
            Rod(k, Hose, new Vector3(hoist + 0.35f, 5.01f, at - 0.25f), new Vector3(hoist + 0.35f, 1.5f, at - 0.25f), 0.006f, 8);
            Box(k, Yel, new Vector3(hoist + 0.35f, 1.38f, at - 0.25f), 0.09f, 0.26f, 0.08f, 0.01f);
            for (int i = 0; i < 3; i++) Lathe(k, Black, new Vector3(hoist + 0.35f, 1.44f - i * 0.06f, at - 0.29f), -Z, 12, (0, 0), (0, 0.014f), (0.012f, 0.014f), (0.012f, 0));
            Lathe(k, Red, new Vector3(hoist + 0.35f, 1.51f, at - 0.25f), Y, 14, (0, 0), (0, 0.02f), (0.02f, 0.02f), (0.03f, 0));
        }

        // ---------- 9. Estante de braços ----------

        /// <summary>Estante de braços dos dois lados, para material de 6 m: um material por nível.</summary>
        public static void Cantilever(Link k)
        {
            float[] cols = { -3.0f, -1.0f, 1.0f, 3.0f }, levels = { 0.55f, 1.15f, 1.75f, 2.35f, 2.95f };
            foreach (float c in cols)
            {
                Box(k, Blue, new Vector3(c, 1.75f, 0), 0.16f, 3.5f, 0.3f, 0.006f);
                Box(k, Blue, new Vector3(c, 0.1f, 0), 0.16f, 0.2f, 2.1f, 0.006f);
                foreach (int s in Sides)
                {
                    Box(k, Yel, new Vector3(c, 0.15f, s * 0.95f), 0.22f, 0.3f, 0.12f, 0.01f);
                    foreach (float y in levels)
                    {
                        Bar(k, Orange, new Vector3(c, y, s * 0.15f), new Vector3(c, y, s * 0.98f), 0.09f, 0.1f, Y, 0.004f);
                        Box(k, Orange, new Vector3(c, y + 0.09f, s * 0.95f), 0.09f, 0.08f, 0.05f, 0.004f);
                        Box(k, Orange, new Vector3(c, y - 0.02f, s * 0.17f), 0.14f, 0.24f, 0.05f, 0.004f);
                    }
                }
            }
            foreach (float y in new[] { 0.3f, 3.35f }) Box(k, Blue, new Vector3(0, y, 0), 6.0f, 0.06f, 0.06f, 0.004f);
            for (int i = 0; i < 3; i++)
            {
                float a = cols[i] + 0.08f, b = cols[i + 1] - 0.08f;
                Rod(k, Blue, new Vector3(a, 0.35f, 0), new Vector3(b, 3.3f, 0), 0.02f, 8);
                Rod(k, Blue, new Vector3(b, 0.35f, 0), new Vector3(a, 3.3f, 0), 0.02f, 8);
            }
            // À frente: varões, tubos quadrados, perfis de alumínio, vigas de madeira e tubos de cobre. Atrás, menos.
            foreach (int s in Sides)
            {
                bool front = s < 0;
                float top = levels[0] + 0.05f;
                for (int i = 0; i < (front ? 9 : 6); i++) Lathe(k, Steel, new Vector3(-3, top + 0.035f, s * (0.25f + i * 0.075f)), X, 10, (0, 0), (0, 0.035f), (6, 0.035f), (6, 0));
                if (front) for (int i = 0; i < 4; i++) Lathe(k, Steel, new Vector3(-3, top + 0.1f, s * (0.29f + i * 0.075f)), X, 10, (0, 0), (0, 0.035f), (6, 0.035f), (6, 0));
                top = levels[1] + 0.05f;
                if (front) for (int i = 0; i < 8; i++) Tube(k, Steel, new Vector3(-3, top + 0.03f, s * (0.27f + i * 0.075f)), new Vector3(3, top + 0.03f, s * (0.27f + i * 0.075f)), 0.06f, 0.003f);
                top = levels[2] + 0.05f;
                for (int i = 0; i < (front ? 6 : 4); i++) Box(k, Alu, new Vector3(0, top + 0.015f, s * (0.28f + i * 0.11f)), 6.0f, 0.03f, 0.1f, 0.002f);
                if (front) for (int i = 0; i < 4; i++) Box(k, Alu, new Vector3(0, top + 0.045f, s * (0.33f + i * 0.11f)), 6.0f, 0.03f, 0.1f, 0.002f);
                top = levels[3] + 0.05f;
                for (int i = 0; i < (front ? 5 : 3); i++) Box(k, Pine, new Vector3((Hash(i, s, 9) - 0.5f) * 0.1f, top + 0.05f, s * (0.28f + i * 0.12f)), 6.0f, 0.1f, 0.1f, 0.004f);
                top = levels[4] + 0.05f;
                if (front)
                {
                    for (int i = 0; i < 16; i++) Lathe(k, Copper, new Vector3(-3, top + 0.014f, s * (0.25f + i * 0.04f)), X, 10, (0, 0), (0, 0.014f), (6, 0.014f), (6, 0));
                    for (int i = 0; i < 8; i++) Lathe(k, Copper, new Vector3(-3, top + 0.04f, s * (0.27f + i * 0.04f)), X, 10, (0, 0), (0, 0.014f), (6, 0.014f), (6, 0));
                }
            }
        }

        // ---------- Anexo ----------

        /// <summary>Meia largura, meio comprimento e altura do anexo por dentro, grossura das paredes e o vão do portão da frente.</summary>
        public const float HalfW = 6, HalfD = 17.5f, High = 6.6f, Skin = 0.3f, DoorW = 4.5f, DoorH = 4.8f;

        /// <summary>As quatro paredes do anexo, o portão da frente aberto, as riscas amarelas do corredor e o lancil.</summary>
        public static void Annex(Link k)
        {
            Wall(k, new Vector3(-HalfW, 0, -HalfD), Z, HalfD * 2, -1, -1);
            Wall(k, new Vector3(-HalfW, 0, HalfD), X, HalfW * 2, -1, -1);
            Wall(k, new Vector3(HalfW, 0, HalfD), -Z, HalfD * 2, -1, -1);
            Wall(k, new Vector3(HalfW, 0, -HalfD), -X, HalfW * 2, HalfW - DoorW / 2, HalfW + DoorW / 2);
            // Riscas amarelas a marcar o corredor, do portão até ao fundo.
            foreach (float x in new[] { -1.25f, 2.65f }) Box(k, Yel, new Vector3(x, 0.0035f, (-HalfD + 0.2f + 6.8f) / 2), 0.1f, 0.004f, 6.8f + HalfD - 0.2f, 0);
            Box(k, Yel, new Vector3(0.7f, 0.0035f, 6.85f), 3.8f, 0.004f, 0.1f, 0);
        }

        /// <summary>Uma parede vista de dentro: o canto o na face de dentro, A ao comprido, N para dentro (A × Y = -N); vai de -Skin a 0.</summary>
        static void Wall(Link k, Vector3 o, Vector3 A, float length, float door0, float door1)
        {
            Vector3 N = -Vector3.Cross(A, Y);
            Mold On(string m) => k.On(m, o, A, Y, N);
            void Slab(string m, float s0, float s1, float y0, float y1, float n0, float n1, float r = 0.004f) =>
                On(m).Plate(new[] { new Vector2(s0, y0), new Vector2(s1, y0), new Vector2(s1, y1), new Vector2(s0, y1) }, n0, n1, r, 0.4f);
            float s0 = -Skin, s1 = length + Skin;
            bool door = door0 >= 0;
            const float win0 = 4.95f, win1 = 5.6f;
            void Run(float a, float b)
            {
                Slab(Concrete, a, b, 0, 1.0f, -Skin, 0.02f, 0.01f);
                Slab(Body, a, b, 1.0f, 1.04f, -Skin - 0.01f, 0.03f);
                Slab(Rib, a, b, 1.04f, win0, -Skin + 0.02f, 0, 0.004f);
            }
            if (door)
            {
                Run(s0, door0);
                Run(door1, s1);
                Slab(Rib, door0, door1, DoorH, win0, -Skin + 0.02f, 0, 0.004f);
                // Aro do portão, calhas, o rolo do portão enrolado lá em cima e dois pilaretes de cada lado.
                foreach (float e in new[] { door0, door1 })
                {
                    Slab(Body, e - 0.12f, e + 0.12f, 0, DoorH + 0.12f, -Skin - 0.02f, 0.12f, 0.006f);
                    float side = e == door0 ? -1 : 1;
                    var p = o + A * (e + side * 0.5f) + N * 0.5f;
                    for (int i = 0; i < 4; i++)
                        k.On(i % 2 == 0 ? Yel : Black, p + Y * i * 0.25f, X, Z, Y).Turn(16, (0, 0), (0, 0.08f), (0.25f, 0.08f), (0.25f, 0));
                    k.On(Yel, p + Y, X, Z, Y).Turn(16, (0, 0), (0, 0.08f), (0.03f, 0.06f), (0.04f, 0));
                }
                Slab(Body, door0 - 0.12f, door1 + 0.12f, DoorH, DoorH + 0.14f, -Skin - 0.02f, 0.12f, 0.006f);
                k.On(Galva, o + A * door0 + Y * (DoorH + 0.35f) + N * 0.3f, -Vector3.Cross(A, N).normalized, N, A).Turn(24, (0, 0), (0, 0.28f), (door1 - door0, 0.28f), (door1 - door0, 0));
            }
            else Run(s0, s1);
            // Faixa de janelas altas e a chapa até cima, com o remate.
            Slab(Glass, s0, s1, win0, win1, -0.2f, -0.12f, 0);
            Slab(Body, s0, s1, win0 - 0.04f, win0, -Skin, 0.03f);
            Slab(Body, s0, s1, win1, win1 + 0.04f, -Skin, 0.03f);
            for (float m = 1.2f; m < length; m += 1.2f) Slab(Body, m - 0.025f, m + 0.025f, win0, win1, -Skin, 0.0f);
            Slab(Rib, s0, s1, win1 + 0.04f, High, -Skin + 0.02f, 0, 0.004f);
            Slab(Body, s0 - 0.05f, s1 + 0.05f, High, High + 0.12f, -Skin - 0.05f, 0.05f);
            // Pilares claros por fora, de 4,8 em 4,8 m, como no pavilhão.
            int bays = Mathf.Max(1, Mathf.RoundToInt(length / 4.8f));
            for (int i = 0; i <= bays; i++)
            {
                float a = length * i / bays;
                if (door && a > door0 - 0.3f && a < door1 + 0.3f) continue;
                Slab(Galva, a - 0.12f, a + 0.12f, 1.04f, High, -Skin - 0.07f, -Skin);
            }
        }

        /// <summary>Telhado do anexo, só para se ver de longe: chapa com nervuras, platibanda e três claraboias.</summary>
        public static void AnnexRoof(Link k)
        {
            float x = HalfW + Skin, z = HalfD + Skin, y = High - 0.2f;
            Box(k, Galva, new Vector3(0, y, 0), x * 2, 0.1f, z * 2, 0.02f);
            for (float a = -x + 0.5f; a < x; a += 1.0f) Box(k, Galva, new Vector3(a, y + 0.075f, 0), 0.06f, 0.05f, z * 2 - 0.4f, 0.01f);
            foreach (float c in new[] { -10f, 0f, 10f }) Box(k, Pane, new Vector3(0, y + 0.1f, c), 1.4f, 0.12f, 6.0f, 0.02f);
            foreach (int s in Sides)
            {
                Box(k, Rib, new Vector3(0, High + 0.25f, s * (z - 0.05f)), x * 2, 0.5f, 0.1f, 0.01f);
                Box(k, Rib, new Vector3(s * (x - 0.05f), High + 0.25f, 0), 0.1f, 0.5f, z * 2, 0.01f);
            }
        }
    }
}
