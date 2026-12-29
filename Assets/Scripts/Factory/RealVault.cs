using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;
using static Factory.RealLift;

namespace Factory
{
    /// <summary>
    /// Pulmão fechado: uma caixa sem janelas com o tapete a passar à frente. Um empurrador mete a peça pela portinhola da entrada e,
    /// à saída, três tiras entre os rolos puxam-na de volta para o tapete. Lá dentro não há nada: só se conta. O ecrã mostra quantas
    /// tem e a montra a peça que aceita. A peça anda para +Z com o meio em x = 0 e quem vê está em +X; a caixa fica atrás do tapete,
    /// de x = -0,5 para trás. Ocupa 1 + Wide células por Long. Só depende de Mold.
    /// </summary>
    public static class RealVault
    {
        /// <summary>As medidas de fora da caixa, em metros.</summary>
        public readonly struct Plan
        {
            public readonly float Long, Wide, High;
            public Plan(float length, float width, float height) => (Long, Wide, High) = (Mathf.Clamp(length, 2, 6), Mathf.Clamp(width, 1, 4), Mathf.Clamp(height, 2.1f, 5));
            /// <summary>O meio da portinhola da entrada e da saída.</summary>
            public float In => -Long / 2 + 0.5f;
            public float Out => Long / 2 - 0.5f;
            /// <summary>Quantas peças destas cabiam lá dentro, arrumadas: x largura, y altura, z comprimento.</summary>
            public int Count(Vector3 piece) => Mathf.Max(1, (int)((Wide - 0.16f) / (piece.x + 0.03f))) * Mathf.Max(1, (int)((High - 0.45f) / (piece.y + 0.05f))) * Mathf.Max(1, (int)((Long - 0.16f) / (piece.z + 0.03f)));
            public Vector3 Beacon => V(-0.62f, High, Long / 2 - 0.16f);
            public Vector3 Niche => V(Wall - 0.13f, Eyes - NicheHalf, NicheZ);
            /// <summary>Um nome por medida, para as caixas iguais se moldarem uma só vez.</summary>
            public string Key => $"{Long:0.0}x{Wide:0.0}x{High:0.0}";
        }

        /// <summary>A face da caixa, o plano da cortina, o vão das portinholas (meia largura e cimo) e o fundo do vão escuro.</summary>
        public const float Wall = -0.508f, Curtain = -0.55f, DoorHalf = 0.38f, DoorTop = 1.25f, Deep = -1.43f;
        /// <summary>Cortina: quantas tiras, onde penduram e o comprimento delas.</summary>
        public const int Strips = 5;
        public const float Hinge = 1.238f, StripLong = 0.785f;
        /// <summary>A face da pá recolhida e toda lá à frente, e meia largura dela.</summary>
        public const float Home = 0.436f, Full = -0.42f, PadHalf = 0.17f;
        /// <summary>Quanto as tiras da saída sobem, e quanto ficam abaixo dos rolos em baixo.</summary>
        public const float Rise = 0.014f, Sunk = 0.006f;
        /// <summary>O ecrã e a montra: altura do meio, sítio ao comprido e tamanho.</summary>
        public const float Eyes = 1.72f, ScreenZ = -0.215f, ScreenWide = 0.5f, ScreenHigh = 0.375f, NicheZ = 0.32f, NicheHalf = 0.15f;
        const string Dark = "RealPanelGrey", Light = "RealCabinet", Rail = "RealPanelGrey";

        // ---------- Miudezas leves: há muitas máquinas destas ----------

        /// <summary>Uma fila de cabeças de parafuso, com 18 triângulos cada; ao longe não há.</summary>
        static void Dots(On k, Vector3 a, Vector3 b, int n, Vector3 dir, float across)
        {
            if (Mold.Rough) return;
            for (int i = 0; i < n; i++) At(k, "RealBolt", n > 1 ? Vector3.Lerp(a, b, i / (n - 1f)) : a, dir).Turn(6, (0, across * 0.55f), (across * 0.35f, across * 0.48f), (across * 0.35f, 0));
        }

        /// <summary>Pé regulável simples.</summary>
        static void Stub(On k, float x, float z, float top, float r)
        {
            if (Mold.Rough) { At(k, Black, V(x, 0, z), Y).Turn(4, (0, r), (top, r * 0.4f)); return; }
            At(k, Black, V(x, 0, z), Y).Turn(12, (0, r), (0.01f, r), (0.02f, r * 0.4f));
            At(k, "RealSteel", V(x, 0, z), Y).Turn(6, (0.02f, 0.008f), (top, 0.008f));
        }

        // ---------- A caixa ----------

        /// <summary>Tudo o que não mexe: caixa, portinholas, tapete de rolos, viga do empurrador, ecrã apagado e montra.</summary>
        public static void Body(On k, Plan p)
        {
            Case(k, p);
            foreach (float z in new[] { p.In, p.Out }) Door(k, z);
            Table(k, p);
            Beam(k, p.In);
            // Ecrã, com a moldura de fora.
            Box(k, Dark, V(Wall + 0.018f, Eyes, ScreenZ), 0.036f, ScreenHigh + 0.07f, ScreenWide + 0.07f, 0.006f, 1);
            Box(k, Black, V(Wall + 0.0365f, Eyes, ScreenZ), 0.003f, ScreenHigh + 0.012f, ScreenWide + 0.012f, 0.001f, 0);
            foreach (int a in Sides) foreach (int b in Sides) Dots(k, V(Wall + 0.036f, Eyes + a * (ScreenHigh / 2 + 0.021f), ScreenZ + b * (ScreenWide / 2 + 0.021f)), default, 1, X, 0.009f);
            // Montra: uma caixinha branca iluminada, com moldura de alumínio.
            const float h = NicheHalf, back = Wall - 0.26f;
            Box(k, "RealNiche", V(back, Eyes, NicheZ), 0.01f, h * 2, h * 2, 0, 0);
            foreach (int s in Sides)
            {
                Box(k, "RealNiche", V((Wall + back) / 2, Eyes + s * (h + 0.004f), NicheZ), Wall - back, 0.008f, h * 2 + 0.016f, 0, 0);
                Box(k, "RealNiche", V((Wall + back) / 2, Eyes, NicheZ + s * (h + 0.004f)), Wall - back, h * 2, 0.008f, 0, 0);
                Box(k, Alu, V(Wall + 0.004f, Eyes + s * (h + 0.009f), NicheZ), 0.012f, 0.022f, h * 2 + 0.04f, 0.002f, 1);
                Box(k, Alu, V(Wall + 0.004f, Eyes, NicheZ + s * (h + 0.009f)), 0.012f, h * 2 - 0.004f, 0.022f, 0.002f, 1);
            }
            // Pé da luz de cima.
            At(k, Black, p.Beacon, Y).Turn(24, (0, 0.045f), (0.01f, 0.045f), (0.014f, 0.036f), (0.05f, 0.036f), (0.05f, 0));
            At(k, Black, p.Beacon + Y * 0.16f, Y).Turn(24, (0, 0.036f), (0.012f, 0.036f), (0.018f, 0.028f), (0.018f, 0));
        }

        /// <summary>Um rectângulo da frente, de y0 a y1 e de z0 a z1, com um vão no meio se o pedirem.</summary>
        static void Front(On k, string m, float x, float thick, float y0, float y1, float z0, float z1, bool hole, float edge)
        {
            if (!hole) { Box(k, m, V(x, (y0 + y1) / 2, (z0 + z1) / 2), thick, y1 - y0, z1 - z0, edge, 1); return; }
            const float h = NicheHalf;
            Front(k, m, x, thick, y0, Eyes - h, z0, z1, false, 0);
            Front(k, m, x, thick, Eyes + h, y1, z0, z1, false, 0);
            Front(k, m, x, thick, Eyes - h, Eyes + h, z0, NicheZ - h, false, 0);
            Front(k, m, x, thick, Eyes - h, Eyes + h, NicheZ + h, z1, false, 0);
        }

        /// <summary>Painel claro da frente, com um parafuso em cada canto.</summary>
        static void Panel(On k, float y0, float y1, float z0, float z1, bool hole = false)
        {
            Front(k, Light, Wall - 0.008f, 0.016f, y0 + 0.003f, y1 - 0.003f, z0 + 0.003f, z1 - 0.003f, hole, 0.003f);
            foreach (float y in new[] { y0 + 0.028f, y1 - 0.028f }) foreach (float z in new[] { z0 + 0.028f, z1 - 0.028f }) Dots(k, V(Wall, y, z), default, 1, X, 0.013f);
        }

        static void Case(On k, Plan p)
        {
            float e = p.Long / 2 - 0.01f, back = -0.5f - p.Wide + 0.012f, front = -0.516f, high = p.High, mid = (front + back) / 2, deep = front - back, side = p.Long / 2 - 0.97f;
            const float low = 0.13f, sill = T - 0.03f, over = 1.3f, inner = -0.53f;
            // Base com pés, cobertura, costas e lados.
            Box(k, Dark, V(mid, 0.1f, 0), deep, 0.06f, e * 2, 0.004f, 1);
            int feet = Mathf.CeilToInt(p.Long);
            for (int i = 0; i <= feet; i++) foreach (float x in new[] { front - 0.07f, back + 0.07f }) Stub(k, x, Mathf.Lerp(-e + 0.09f, e - 0.09f, i / (float)feet), 0.07f, 0.04f);
            Box(k, Dark, V(mid, high - 0.04f, 0), deep + 0.012f, 0.08f, e * 2, 0.005f, 1);
            void Skin(Vector3 dir, float at, float a, float b)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt((b - a) / 1.0f));
                for (int i = 0; i < n; i++)
                {
                    float u = Mathf.Lerp(a, b, i / (float)n) + 0.003f, w = Mathf.Lerp(a, b, (i + 1) / (float)n) - 0.003f, c = (u + w) / 2, y = (low + high - 0.08f) / 2, h = high - 0.08f - low - 0.006f;
                    bool wide = Mathf.Abs(dir.z) > 0.5f;
                    Box(k, Dark, wide ? V(c, y, at) : V(at, y, c), wide ? w - u : 0.02f, h, wide ? 0.02f : w - u, 0.003f, 1);
                    foreach (float yy in new[] { low + 0.04f, high - 0.12f }) foreach (float g in new[] { u + 0.03f, w - 0.03f }) Dots(k, wide ? V(g, yy, at + dir.z * 0.01f) : V(at + dir.x * 0.01f, yy, g), default, 1, dir, 0.013f);
                }
            }
            foreach (int s in Sides) Skin(Z * s, s * (e - 0.01f), back, front - 0.045f);
            Skin(-X, back + 0.01f, -e + 0.02f, e - 0.02f);
            // Cantos da frente, com a faixa amarela.
            foreach (int s in Sides)
            {
                Box(k, Dark, V(front - 0.018f, (low + high - 0.08f) / 2, s * (e - 0.028f)), 0.05f, high - 0.08f - low, 0.056f, 0.004f, 1);
                Box(k, Yellow, V(Wall - 0.001f, (low + high - 0.08f) / 2, s * (e - 0.03f)), 0.008f, high - 0.1f - low, 0.042f, 0.002f, 1);
                foreach (float y in new[] { low + 0.05f, 1.36f, high - 0.13f }) Dots(k, V(Wall + 0.003f, y, s * (e - 0.03f)), default, 1, X, 0.013f);
            }
            // Fundo escuro por trás das juntas, e os painéis claros.
            float z1 = p.Long / 2 - 0.06f;
            Front(k, Dark, inner, 0.01f, DoorTop, high - 0.08f, -z1, z1, true, 0);
            Front(k, Dark, inner, 0.01f, low, sill, -z1, z1, false, 0);
            Front(k, Dark, inner, 0.01f, sill, DoorTop, -(p.Out - DoorHalf), p.Out - DoorHalf, false, 0);
            foreach (int s in Sides) Front(k, Dark, inner, 0.01f, sill, DoorTop, s > 0 ? p.Out + DoorHalf : -z1, s > 0 ? z1 : p.In - DoorHalf, false, 0);
            int parts = Mathf.Max(1, Mathf.RoundToInt(side * 2 / 1.1f));
            foreach (int s in Sides) Panel(k, low, sill, s > 0 ? side : -z1, s > 0 ? z1 : -side);
            if (side > 0.1f) for (int i = 0; i < parts; i++) Panel(k, low, sill, Mathf.Lerp(-side, side, i / (float)parts), Mathf.Lerp(-side, side, (i + 1f) / parts));
            if (side > 0.4f)
            {
                foreach (int s in Sides) Panel(k, over, high - 0.08f, s > 0 ? side : -z1, s > 0 ? z1 : -side);
                // O do meio é inteiro onde estão o ecrã e a montra; nas caixas compridas, o resto divide-se.
                float half = Mathf.Min(side, 0.62f);
                Panel(k, sill, high - 0.08f, -half, half, true);
                if (side - half > 0.05f) foreach (int s in Sides) Panel(k, sill, high - 0.08f, s > 0 ? half : -side, s > 0 ? side : -half);
            }
            else
            {
                Panel(k, over, high - 0.08f, -z1, z1, true);
                if (side > 0.02f) Front(k, Light, Wall - 0.008f, 0.016f, sill, over, -side, side, false, 0.002f);
            }
        }

        /// <summary>Uma portinhola: moldura escura, soleira de aço e o vão preto por trás da cortina.</summary>
        static void Door(On k, float z)
        {
            const float w = DoorHalf, low = T - 0.03f, y = (low + DoorTop) / 2, h = DoorTop - low, x = Wall + 0.002f;
            foreach (int s in Sides)
            {
                Box(k, Rail, V(x, y + 0.025f, z + s * (w + 0.025f)), 0.03f, h + 0.05f, 0.05f, 0.003f, 1);
                Dots(k, V(x + 0.015f, low + 0.08f, z + s * (w + 0.027f)), V(x + 0.015f, DoorTop - 0.05f, z + s * (w + 0.027f)), 3, X, 0.011f);
                Box(k, Black, V((Wall + Deep) / 2, y, z + s * (w + 0.004f)), Wall - Deep, h, 0.008f, 0, 0);
            }
            Box(k, Rail, V(x, DoorTop + 0.025f, z), 0.03f, 0.05f, w * 2, 0.003f, 1);
            Box(k, Black, V((Wall + Deep) / 2, DoorTop + 0.004f, z), Wall - Deep, 0.008f, w * 2, 0, 0);
            Box(k, Black, V(Deep, y, z), 0.008f, h, w * 2, 0, 0);
            Box(k, Black, V((Wall + Deep) / 2 - 0.04f, T - 0.008f, z), Wall - Deep - 0.08f, 0.012f, w * 2, 0, 0);
            Box(k, "RealSteel", V(-0.515f, T - 0.005f, z), 0.15f, 0.006f, w * 2, 0.001f, 1);
            Rod(k, "RealSteel", V(Curtain, Hinge, z - w), V(Curtain, Hinge, z + w), 0.005f, 10);
        }

        /// <summary>O tapete de rolos, da largura do outro, com pernas de alumínio e motor.</summary>
        static void Table(On k, Plan p)
        {
            float e = p.Long / 2 - 0.004f;
            const float r = 0.025f, x = 0.412f;
            foreach (int s in Sides)
            {
                Box(k, Rail, V(s * x, T - 0.065f, 0), 0.026f, 0.11f, e * 2, 0.003f, 1);
                Dots(k, V(s * (x + 0.013f), T - r, -e + 0.046f), V(s * (x + 0.013f), T - r, e - 0.046f), Mathf.RoundToInt(p.Long * 5), X * s, 0.012f);
            }
            for (int i = 0; i < Mathf.RoundToInt(p.Long * 10); i++)
            {
                float z = -p.Long / 2 + 0.05f + i * 0.1f;
                At(k, Alu, V(-x + 0.013f, T - r, z), X).Turn(Mold.Rough ? 4 : 12, (0, r), (2 * x - 0.026f, r));
            }
            // Entre os rolos vai chapa, para as peças pequenas não caírem. Só falta onde sobem as três tiras.
            for (int i = 1; i < Mathf.RoundToInt(p.Long * 10); i++)
            {
                float z = -p.Long / 2 + i * 0.1f;
                if (Mathf.Abs(z - p.Out) > 0.25f || Mathf.Abs(Mathf.Repeat(z - p.Out + 0.1f, 0.2f) - 0.1f) > 0.04f) Box(k, "RealSteel", V(0, T - 0.007f, z), 2 * x - 0.03f, 0.004f, 0.054f, 0.001f, 1);
            }
            int legs = Mathf.CeilToInt(p.Long / 1.6f);
            for (int i = 0; i <= legs; i++)
            {
                float z = Mathf.Lerp(-e + 0.12f, e - 0.12f, i / (float)legs);
                foreach (int s in Sides)
                {
                    Box(k, Alu, V(s * (x - 0.012f), (T - 0.12f + 0.07f) / 2, z), 0.05f, T - 0.19f, 0.05f, 0.004f, 1);
                    Box(k, Alu, V(s * (x + 0.0145f), T - 0.13f, z), 0.005f, 0.12f, 0.09f, 0.001f, 1);
                    Dots(k, V(s * (x + 0.017f), T - 0.17f, z), V(s * (x + 0.017f), T - 0.095f, z), 2, X * s, 0.013f);
                    Stub(k, s * (x - 0.012f), z, 0.07f, 0.04f);
                }
                Box(k, Alu, V(0, 0.14f, z), 2 * x - 0.07f, 0.04f, 0.04f, 0.003f, 1);
            }
            At(k, "RealMotorGrey", V(0, T - 0.18f, p.In + 0.62f), X).Turn(Mold.Rough ? 6 : 18, (0, 0), (0, 0.05f), (0.2f, 0.05f), (0.206f, 0.046f), (0.206f, 0)).Turn(Mold.Rough ? 6 : 18, (0.02f, 0.05f), (0.02f, 0.056f), (0.05f, 0.056f), (0.05f, 0.05f));
            Box(k, "RealSteel", V(0.12f, T - 0.115f, p.In + 0.62f), 0.26f, 0.01f, 0.14f, 0.001f, 1);
        }

        /// <summary>A viga do empurrador, presa à caixa por cima da entrada: um cilindro sem haste com as duas mangueiras de ar.</summary>
        static void Beam(On k, float z)
        {
            const float y = 1.41f, x0 = Wall, x1 = 0.497f, mid = (x0 + x1) / 2;
            Box(k, Alu, V(mid, y, z), x1 - x0 - 0.02f, 0.07f, 0.08f, 0.003f, 1);
            foreach (int s in Sides)
            {
                Box(k, Black, V(mid, y, z + s * 0.0402f), x1 - x0 - 0.05f, 0.012f, 0.002f, 0, 0);
                Box(k, "RealRollSteel", V(mid + 0.01f, y - 0.041f, z + s * 0.024f), x1 - x0 - 0.05f, 0.012f, 0.012f, 0.001f, 1);
                // Escora em chapa, dos dois lados.
                k(Rail, V(x0, y, z + s * 0.046f), X, Y, Z).Plate(new[] { new Vector2(0, -0.034f), new Vector2(0.05f, -0.034f), new Vector2(0.24f, 0.012f), new Vector2(0.24f, 0.034f), new Vector2(0.05f, 0.17f), new Vector2(0, 0.17f) }, -0.004f, 0.004f, 0.001f, 1);
                Dots(k, V(x0 + 0.05f, y, z + s * 0.05f), V(x0 + 0.21f, y + 0.022f, z + s * 0.05f), 3, Z * s, 0.013f);
            }
            Box(k, Rail, V(x0 + 0.006f, y + 0.068f, z), 0.012f, 0.22f, 0.16f, 0.002f, 1);
            foreach (int a in Sides) foreach (int b in Sides) Dots(k, V(x0 + 0.012f, y + 0.068f + a * 0.09f, z + b * 0.065f), default, 1, X, 0.013f);
            Box(k, Black, V(x1 - 0.008f, y - 0.004f, z), 0.014f, 0.09f, 0.09f, 0.003f, 1);
            // As mangueiras saem por cima, uma de cada ponta, e entram juntas na caixa.
            foreach (var (x, dz) in new[] { (0.46f, 0.02f), (-0.2f, -0.02f) })
            {
                At(k, "RealBrass", V(x, y + 0.034f, z + dz), Y).Turn(12, (0, 0.008f), (0.016f, 0.008f), (0.016f, 0.005f));
                if (!Mold.Rough) k("RealAir", default, X, Y, Z).Pipe(0.005f, 0.03f, V(x, y + 0.045f, z + dz), V(x, y + 0.085f, z + dz), V(-0.36f, y + 0.085f, z + dz), V(-0.4f, y + 0.24f, z + dz), V(Wall, y + 0.24f, z + dz));
            }
        }

        // ---------- O que mexe ----------

        /// <summary>O carro do empurrador e a pá pendurada dele. A origem é a face da pá, em x, com o chão em y = 0.</summary>
        public static void Pusher(On k)
        {
            Box(k, Black, V(0.032f, 1.345f, 0), 0.056f, 0.036f, 0.1f, 0.004f, 1);
            foreach (int s in Sides)
            {
                Box(k, Alu, V(0.034f, 0.915f, s * 0.09f), 0.036f, 0.83f, 0.036f, 0.003f, 1);
                Box(k, Black, V(0.034f, 1.33f, s * 0.07f), 0.04f, 0.03f, 0.08f, 0.003f, 1);
                foreach (float y in new[] { 0.54f, 0.68f }) Dots(k, V(0.052f, y, s * 0.09f), default, 1, X, 0.013f);
            }
            Box(k, Alu, V(0.034f, 0.95f, 0), 0.03f, 0.036f, 0.144f, 0.003f, 1);
            Box(k, "RealSteel", V(0.013f, 0.61f, 0), 0.006f, 0.22f, PadHalf * 2, 0.002f, 1);
            Box(k, "RealRubber", V(0.005f, 0.61f, 0), 0.01f, 0.21f, PadHalf * 2 - 0.01f, 0.003f, 0);
        }

        /// <summary>A cortina parada, inteira. A origem é o meio da portinhola, no chão, em z.</summary>
        public static void Closed(On k)
        {
            for (int i = 0; i < Strips; i++) Strip(k, V(Curtain, Hinge, StripZ(i)), i);
        }
        /// <summary>Uma tira solta, pendurada da origem.</summary>
        public static void Strip(On k) => Strip(k, default, 0);
        static void Strip(On k, Vector3 o, int i) => Box(k, "RealRubber", o - Y * (StripLong / 2), 0.004f, StripLong, StripWide - 0.004f, 0.0008f, 0);
        public const float StripWide = DoorHalf * 2 / Strips;
        public static float StripZ(int i) => (i - (Strips - 1) * 0.5f) * StripWide;

        /// <summary>As três tiras que puxam a peça para o tapete, à saída. A origem é o meio da portinhola, com o cimo delas em y = 0.</summary>
        public static void Pull(On k)
        {
            foreach (float z in new[] { -0.2f, 0, 0.2f })
            {
                Box(k, "RealRubber", V(-0.005f, -0.004f, z), 0.76f, 0.008f, 0.03f, 0.003f, 0);
                Box(k, "RealSteel", V(-0.005f, -0.024f, z), 0.72f, 0.03f, 0.022f, 0.001f, 1);
            }
        }

        /// <summary>A luz de cima: 0 verde, 1 vermelha, 2 apagada, com a origem em Plan.Beacon.</summary>
        public static void Glow(On k, int which) => At(k, which == 0 ? "RealTowerGreen" : which == 1 ? "RealTowerRed" : "RealTowerRedOff", Y * 0.05f, Y).Turn(24, (0, 0.033f), (0.11f, 0.033f));
    }

    /// <summary>O ecrã do pulmão: quanto está ocupado, em percentagem, quantas peças são e quantas cabem, e uma barra.</summary>
    public sealed class VaultPanel : RealPanel
    {
        const float W = 512, H = 384;

        /// <summary>on é um objeto virado com Turn e pousado em At, filho do modelo.</summary>
        public VaultPanel(Transform on) : base(on, 2) { }
        public static readonly Vector3 At = new Vector3(RealVault.Wall + 0.0385f, RealVault.Eyes, RealVault.ScreenZ);
        public static readonly Quaternion Turn = Quaternion.Euler(0, -90, 0);

        /// <summary>Acerta logo: conta peças, que entram e saem uma a uma.</summary>
        public void Set(int has, int fits) => (goal[0], goal[1], shown[0], shown[1]) = (has, fits, has, fits);

        /// <summary>100 só mesmo cheio, e 0 só mesmo vazio.</summary>
        public static int Percent(int has, int fits) => has <= 0 ? 0 : has >= fits ? 100 : Mathf.Clamp(Mathf.RoundToInt(has * 100f / fits), 1, 99);

        protected override float Fine(int i) => 1;

        protected override void Draw()
        {
            int has = Mathf.RoundToInt(shown[0]), fits = Mathf.RoundToInt(shown[1]), now = Percent(has, fits);
            var ink = now >= 100 ? Ink.Red : now >= 80 ? Ink.Orange : Ink.Green;
            Page(Vector3.zero, RealVault.ScreenWide, W, H);
            Box(Ink.Black, 0, 0, W, H);
            const float high = 150, sign = 78, gap = 16;
            string text = Number(now);
            float wide = text.Length * high * Step, x = (W - wide - gap - sign) / 2 + wide, y = 200;
            Text(text, x, y, high, true, 1, 1);
            // O sinal de percentagem.
            x += gap;
            Box(Ink.White, x, y + 74, 32, 32, 1);
            Box(Ink.Black, x + 10, y + 84, 12, 12, 2);
            Box(Ink.White, x + 46, y + 2, 32, 32, 1);
            Box(Ink.Black, x + 56, y + 12, 12, 12, 2);
            Stroke(Ink.White, new Vector2(x + 14, y + 2), new Vector2(x + 64, y + 106), 11, 1);
            // Quantas tem e quantas cabem, com o risco no meio.
            const float low = 62;
            string a = Number(has), b = Number(fits);
            float la = a.Length * low * Step, lb = b.Length * low * Step, at = (W - la - lb - 44) / 2 + la;
            Text(a, at, 108, low, true, 1, 1);
            Stroke(Ink.White, new Vector2(at + 10, 104), new Vector2(at + 30, 160), 6, 2);
            Text(b, at + 44 + lb, 108, low, true, 1, 1);
            Box(Ink.Grey, 44, 36, W - 88, 42, 1);
            Box(Ink.Black, 48, 40, W - 96, 34, 2);
            Box(ink, 52, 44, (W - 104) * Mathf.Clamp01(fits > 0 ? has / (float)fits : 0), 26, 3);
        }
    }
}
