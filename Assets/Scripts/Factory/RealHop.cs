using System;
using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;
using static Factory.RealFit;

namespace Factory
{
    /// <summary>
    /// O modelo do mini elevador: uma mesa que sobe, um tapete curto por cima do que se cruza, e outra mesa que desce. Anda para +Z, com o
    /// tapete de baixo em Z = 0. As telas são lisas e fechadas e quase se tocam, para passarem peças pequenas.
    /// </summary>
    static class RealHop
    {
        const float T = BeltPath.Top;
        const string Dark = "RealFrame", Yellow = "RealYellow", Steel = "RealSteel", Alu = "RealAlu", Galva = "RealGalva", Rubber = "RealRubber";
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>Meia largura das telas, e o raio das pontas.</summary>
        const float Half = 0.34f, Nose = 0.02f;
        /// <summary>Metade do comprimento da tela da mesa e da passagem.</summary>
        public const float TableHalf = 0.422f, SpanHalf = 0.555f;
        public static float Rise(int decks) => decks * FactoryGrid.DeckHeight;

        // ---------- Telas ----------

        static readonly Dictionary<float, Mesh> cloths = new Dictionary<float, Mesh>();
        /// <summary>A tela de um destes tapetes, com o cimo em y = 0. O desenho corre com a posição dela, uma vez por metro.</summary>
        public static Mesh Cloth(float half)
        {
            if (cloths.TryGetValue(half, out var had) && had) return had;
            var o = new List<Vector2>();
            foreach (int e in Sides)
                for (int i = 0; i <= 10; i++)
                {
                    float a = Mathf.PI * (0.5f - i / 10f) * -e;
                    o.Add(e < 0 ? new Vector2(half - Nose + Mathf.Cos(a) * Nose, Mathf.Sin(a) * Nose) : new Vector2(-half + Nose - Mathf.Cos(a) * Nose, Mathf.Sin(a) * Nose));
                }
            o.Add(o[0]);
            var m = new Mold();
            float at = 0;
            for (int i = 0; i < o.Count; i++)
            {
                if (i > 0) at += (o[i] - o[i - 1]).magnitude;
                float end = Mathf.Sign(o[i].x) * (half - Nose);
                Vector3 n = V(0, o[i].y, o[i].x - end).normalized, c = V(0, o[i].y - Nose, o[i].x), l = c - X * Half, r = c + X * Half, d = -n * Nose;
                int x = m.Put(l, n, new Vector2(0, at));
                m.Put(r, n, new Vector2(Half * 2, at));
                m.Put(l, -X, new Vector2(0, at));
                m.Put(l + d, -X, new Vector2(0.02f, at));
                m.Put(r, X, new Vector2(0, at));
                m.Put(r + d, X, new Vector2(0.02f, at));
                if (i > 0) for (int k = 0; k < 6; k += 2) m.Quad(x - 6 + k, x + k, x + k + 1, x - 5 + k);
            }
            var mesh = m.Mesh("Tela do mini elevador");
            Kit.Share(mesh);
            return cloths[half] = mesh;
        }

        /// <summary>A emenda da tela, em diagonal: anda com ela.</summary>
        public static void Seam(Link k) =>
            k.On(Rubber, V(0, 0.0005f, 0), (X + Z * 0.25f).normalized, (Z - X * 0.25f).normalized, Y).Plate(Mold.Rect(Half * 2.02f, 0.004f, 0), -0.0005f, 0.0004f);
        /// <summary>Quanto a emenda se afasta do meio, por ir em diagonal.</summary>
        public const float SeamHalf = 0.09f;

        /// <summary>
        /// A armação de um tapete curto, com as pontas finas: entre duas telas ficam 2 cm, tapados por uma lâmina, e por isso não cai
        /// nem prende nenhuma peça pequena. De lado, uma aba baixa encostada à tela.
        /// </summary>
        static void Band(Link k, float y, float from, float to, string frame)
        {
            float mid = (from + to) / 2, len = to - from;
            foreach (int x in Sides)
            {
                // Longarina em C, aba de deslizamento e a calha de alumínio por cima.
                Box(k.On, frame, V(x * 0.372f, y - 0.045f, mid), 0.006f, 0.12f, len - 0.012f, 0.002f, 1);
                foreach (float h in new[] { -0.105f, 0.012f }) Box(k.On, frame, V(x * 0.383f, y + h, mid), 0.028f, 0.005f, len - 0.012f, 0.0015f, 1);
                Box(k.On, "RealPaintWhite", V(x * 0.352f, y + 0.018f, mid), 0.022f, 0.032f, len - 0.02f, 0.004f, 0.4f);
                Box(k.On, Galva, V(x * 0.3655f, y + 0.026f, mid), 0.005f, 0.056f, len - 0.012f, 0.002f, 1);
                Bolts(k.On, V(x * 0.368f, y + 0.032f, from + 0.07f), V(x * 0.368f, y + 0.032f, to - 0.07f), 5, X * x, 0.009f);
                Bolts(k.On, V(x * 0.375f, y - 0.045f, from + 0.2f), V(x * 0.375f, y - 0.045f, to - 0.2f), 3, X * x, 0.013f);
                foreach (int e in Sides)
                {
                    // Esticador: o veio num rasgo, com a chapa, o fuso e a porca.
                    float z = e > 0 ? to - 0.035f : from + 0.035f;
                    Box(k.On, Steel, V(x * 0.378f, y - Nose - 0.012f, z - e * 0.012f), 0.006f, 0.044f, 0.06f, 0.002f, 1);
                    Rod(k.On, Steel, V(x * 0.36f, y - Nose, z + e * 0.015f), V(x * 0.389f, y - Nose, z + e * 0.015f), 0.0085f, 20);
                    Rod(k.On, Steel, V(x * 0.386f, y - Nose, z - e * 0.1f), V(x * 0.386f, y - Nose, z), 0.004f, 12);
                    Box(k.On, Galva, V(x * 0.384f, y - Nose, z - e * 0.085f), 0.016f, 0.022f, 0.008f, 0.001f, 1);
                    At(k.On, Steel, V(x * 0.386f, y - Nose, z - e * 0.078f), Z * e).Nut(0, 0.013f, 0.007f);
                }
            }
            foreach (float t in new[] { 0.25f, 0.75f }) Box(k.On, frame, V(0, y - 0.085f, Mathf.Lerp(from, to, t)), 0.745f, 0.03f, 0.05f, 0.002f, 1);
        }

        /// <summary>Lâmina de inox entre duas telas, para a peça mais pequena passar a direito.</summary>
        static void Blade(Link k, float y, float z)
        {
            k.On("RealSatin", V(0, y - 0.0015f, z), Z, Y, -X).Plate(new[] { V2(-0.011f, 0), V2(-0.004f, -0.022f), V2(0.004f, -0.022f), V2(0.011f, 0) }, -Half, Half);
        }
        static Vector2 V2(float x, float y) => new Vector2(x, y);

        /// <summary>Célula fotoelétrica no seu suporte, com o cabo e a luz, a olhar para o outro lado.</summary>
        static void Eye(Link k, Vector3 c, int side)
        {
            Box(k.On, Galva, c + V(side * 0.004f, -0.035f, 0), 0.003f, 0.1f, 0.024f, 0.001f, 1);
            Box(k.On, "RealBlack", c + V(-side * 0.008f, 0, 0), 0.02f, 0.038f, 0.015f, 0.002f, 0.4f);
            Rod(k.On, "RealTowerRed", c + V(-side * 0.0182f, -0.004f, 0), c + V(-side * 0.0186f, -0.004f, 0), 0.0045f, 16);
            Rod(k.On, "RealTowerGreen", c + V(-side * 0.008f, 0.019f, 0), c + V(-side * 0.008f, 0.0205f, 0), 0.003f, 12);
            Wire(k.On, 0.0028f, 0.012f, c + V(-side * 0.008f, -0.019f, 0), c + V(-side * 0.008f, -0.05f, 0), c + V(side * 0.02f, -0.075f, 0), c + V(side * 0.02f, -0.16f, 0));
        }

        // ---------- O que mexe ----------

        /// <summary>A mesa, com a tela em y = 0: os patins, a armação e o motor. inner é o lado da passagem, onde se prende a calha dos cabos.</summary>
        public static void Table(Link k, int inner)
        {
            foreach (int x in Sides)
            {
                float face = x * 0.4465f;
                // O patim: dois blocos no carril, a chapa e o esquadro soldado que segura a mesa.
                foreach (int e in Sides)
                {
                    Box(k.On, Steel, V(face - x * 0.014f, -0.075f + e * 0.045f, -0.024f), 0.02f, 0.05f, 0.034f, 0.002f, 0.5f);
                    Box(k.On, "RealMotorGrey", V(face - x * 0.014f, -0.075f + e * 0.0725f, -0.024f), 0.02f, 0.005f, 0.034f, 0.001f, 0.3f);
                }
                Box(k.On, Yellow, V(face - x * 0.029f, -0.075f, 0), 0.01f, 0.17f, 0.13f, 0.003f, 1);
                foreach (int e in Sides) Bolts(k.On, V(face - x * 0.034f, -0.01f, e * 0.05f), V(face - x * 0.034f, -0.14f, e * 0.05f), 3, -X * x, 0.011f);
                foreach (int e in Sides)
                    k.On(Yellow, V(x * 0.39f, -0.107f, e * 0.055f), Z * e, -Y, Vector3.Cross(Z * e, -Y)).Plate(new[] { V2(0, 0), V2(0.26f, 0), V2(0.26f, 0.012f), V2(0.03f, 0.05f), V2(0, 0.05f) }, -0.003f, 0.003f, 0.001f, 1);
            }
            Band(k, 0, -TableHalf, TableHalf, Yellow);
            // Tambor motorizado por baixo: caixa pequena com o cabo.
            Box(k.On, "RealBlack", V(0.31f, -0.13f, 0), 0.09f, 0.055f, 0.12f, 0.005f, 0.4f);
            Box(k.On, Galva, V(ChainX + ChainR * 2, -0.105f, inner * (0.36f + ChainZ - 0.47f)), 0.05f, 0.006f, 0.4f, 0.001f, 1);
        }

        /// <summary>A calha dos cabos: presa ao poste, desce, dá a volta e sobe até à mesa. Fica entre a mesa e o tapete de baixo.</summary>
        public const float ChainX = -0.36f, ChainZ = 0.548f, ChainR = 0.05f, ChainPitch = 0.03f;
        const float ChainEnd = -0.112f, Lowest = 0.17f;
        static float Hook(int decks) => 0.2f + Rise(decks) / 2;
        public static int Links(int decks) => Mathf.CeilToInt((Hook(decks) + T + ChainEnd + Mathf.PI * ChainR - 2 * Lowest) / ChainPitch);
        /// <summary>O sítio a esta distância do princípio da calha, com a mesa a esta altura do chão.</summary>
        public static Vector3 ChainAt(int decks, float table, float along)
        {
            float hook = Hook(decks), low = (hook + table + ChainEnd + Mathf.PI * ChainR - Links(decks) * ChainPitch) / 2, down = hook - low, turn = Mathf.PI * ChainR;
            if (along <= down) return V(ChainX, hook - along, 0);
            if (along >= down + turn) return V(ChainX + ChainR * 2, low + along - down - turn, 0);
            float a = (along - down) / ChainR;
            return V(ChainX + ChainR - Mathf.Cos(a) * ChainR, low - Mathf.Sin(a) * ChainR, 0);
        }

        /// <summary>O sinal luminoso, por cima do poste da entrada.</summary>
        public static void Lamp(Link k, int decks, bool good) =>
            Tower(k.On, V(0.472f, T + Rise(decks) - 0.017f, -1.447f), good ? Dim[0] : "RealTowerRed", Dim[1], good ? "RealTowerGreen" : Dim[2]);

        // ---------- O que está parado ----------

        /// <summary>Os postes, os eixos, os motores, a passagem e o comando.</summary>
        public static void Frame(Link k, int decks)
        {
            float rise = decks * FactoryGrid.DeckHeight, top = T + rise, high = top + 0.12f;
            var post = RealControl.Extrusion(0.045f, 0.045f, 1, 1);
            var axis = RealControl.Extrusion(0.05f, 0.1f, 1, 2);
            var size = V2(0.045f, 0.045f);
            foreach (int s in Sides)
            {
                foreach (int x in Sides)
                {
                    foreach (float z in new[] { 0.553f, 1.447f })
                    {
                        // Poste de perfil preto, com pé regulável e chapa chumbada.
                        float end = z < 1 ? high : top - 0.02f;
                        RealControl.Bar(k, Dark, V(x * 0.472f, 0.045f, s * z), V(x * 0.472f, end, s * z), Z, post, size);
                        Foot(k.On, x * 0.472f, s * z, 0.05f, 0.034f);
                    }
                    // Travessas de lado, com esquadros aparafusados.
                    foreach (float y in new[] { 0.09f, top - 0.045f })
                    {
                        RealControl.Bar(k, Dark, V(x * 0.472f, y, s * 0.576f), V(x * 0.472f, y, s * 1.424f), Y, post, size, false);
                        foreach (float z in new[] { 0.576f, 1.424f })
                        {
                            float g = z < 1 ? 1 : -1, v = y < 0.5f ? 1 : -1;
                            var c = V(x * 0.472f, y + v * 0.0225f, s * z);
                            k.On(Alu, c, Z * (s * g), Y * v, Vector3.Cross(Z * (s * g), Y * v)).Plate(new[] { V2(0, 0), V2(0.042f, 0), V2(0.042f, 0.005f), V2(0.005f, 0.042f), V2(0, 0.042f) }, -0.017f, 0.017f, 0.001f);
                            Bolts(k.On, c + V(0, v * 0.006f, s * g * 0.027f), c + V(0, v * 0.006f, s * g * 0.027f), 1, Y * v, 0.011f);
                        }
                    }
                    // Eixo linear: perfil de alumínio, carril com os parafusos à vista, correia dentada e roldanas.
                    float face = x * 0.4465f, line = s + 0.024f;
                    RealControl.Bar(k, Alu, V(x * 0.472f, 0.112f, s), V(x * 0.472f, high + 0.02f, s), Z, axis, V2(0.05f, 0.1f));
                    Box(k.On, "RealPolished", V(face - x * 0.006f, (high + 0.13f) / 2, s - 0.024f), 0.012f, high - 0.15f, 0.015f, 0.002f, 0.3f);
                    for (float y = 0.17f; y < high - 0.03f; y += 0.06f) Rod(k.On, "RealBlack", V(face - x * 0.0119f, y, s - 0.024f), V(face - x * 0.0123f, y, s - 0.024f), 0.0032f, 12);
                    foreach (int e in Sides)
                    {
                        Box(k.On, Rubber, V(face - x * 0.011f, (high + 0.12f) / 2, line + e * 0.0155f), 0.014f, high - 0.13f, 0.0022f, 0.0004f, 0.2f);
                        for (float y = 0.14f; y < high - 0.02f && !Mold.Rough; y += 0.01f) Box(k.On, Rubber, V(face - x * 0.011f, y, line + e * 0.0135f), 0.0135f, 0.004f, 0.0024f, 0, 0);
                    }
                    foreach (float y in new[] { 0.128f, high - 0.012f })
                    {
                        RealLift.Sprocket(k.On, V(face - x * 0.011f, y, line), X, Y, 0.0135f, 16, 0.013f);
                        Rod(k.On, Steel, V(face - x * 0.03f, y, line), V(face + x * 0.01f, y, line), 0.005f, 16);
                        foreach (int e in Sides) Rod(k.On, Alu, V(face - x * (0.011f + e * 0.0085f), y, line), V(face - x * (0.011f + e * 0.0098f), y, line), 0.019f, 28);
                    }
                    // Batentes de borracha em cima e em baixo.
                    foreach (float y in new[] { T - 0.195f, high - 0.055f }) At(k.On, Rubber, V(face - x * 0.012f, y, s + 0.044f), Y).Turn(20, (0, 0), (0, 0.011f), (0.02f, 0.01f), (0.026f, 0.006f), (0.026f, 0));
                    // Proteção: acrílico fino metido nos rasgos do perfil.
                    float glass0 = 0.115f, glass1 = top - 0.07f;
                    Box(k.On, "RealGuard", V(x * 0.488f, (glass0 + glass1) / 2, s), 0.004f, glass1 - glass0, 0.85f, 0, 0);
                    foreach (int e in Sides) Box(k.On, "RealBlack", V(x * 0.488f, (glass0 + glass1) / 2, s + e * 0.4235f), 0.008f, glass1 - glass0, 0.006f, 0.001f, 0);
                    Label(k.On, Sign, V(x * 0.4905f, top - 0.15f, s + 0.3f), X * x, 0.075f, 0.075f, Danger);
                    // Fita refletora com a altura a que a mesa trabalha.
                    Box(k.On, "RealReflect", V(x * 0.4948f, 0.09f, s), 0.0008f, 0.03f, 0.6f, 0, 0);
                }
                // Onde a calha dos cabos se prende ao poste, do lado da passagem.
                Box(k.On, Galva, V(-0.4f, Hook(decks), s * ChainZ), 0.12f, 0.03f, 0.036f, 0.002f, 1);
                Bolts(k.On, V(-0.43f, Hook(decks), s * ChainZ - 0.019f), V(-0.37f, Hook(decks), s * ChainZ - 0.019f), 2, -Z, 0.009f);
                // Veio de sincronismo com uniões, chumaceiras e o motor com redutor.
                float shaft = 0.128f, zs = s + 0.024f;
                Rod(k.On, "RealPolished", V(-0.42f, shaft, zs), V(0.42f, shaft, zs), 0.009f, 22);
                foreach (int x in Sides)
                {
                    At(k.On, Alu, V(x * 0.33f, shaft, zs), X).Turn(28, (-0.022f, 0.009f), (-0.022f, 0.019f), (-0.002f, 0.019f), (-0.001f, 0.0165f), (0.001f, 0.0165f), (0.002f, 0.019f), (0.022f, 0.019f), (0.022f, 0.009f));
                    Box(k.On, "RealCast", V(x * 0.395f, shaft - 0.006f, zs), 0.018f, 0.05f, 0.07f, 0.006f, 0.6f);
                }
                RealControl.Bar(k, Dark, V(-0.45f, 0.09f, s + 0.13f), V(0.45f, 0.09f, s + 0.13f), Y, post, size, false);
                Box(k.On, Galva, V(0.02f, 0.114f, s + 0.075f), 0.2f, 0.006f, 0.15f, 0.001f, 1);
                Box(k.On, "RealMotorBlue", V(0.03f, shaft + 0.012f, zs), 0.075f, 0.1f, 0.1f, 0.012f, 0.7f);
                Bolts(k.On, V(0.0676f, shaft + 0.045f, zs - 0.035f), V(0.0676f, shaft + 0.045f, zs + 0.035f), 2, X, 0.009f);
                Label(k.On, Sign, V(0.03f, shaft + 0.0625f, zs), Y, 0.045f, 0.0225f, Plaque);
                Motor(k.On, "RealMotorBlue", "RealGrilleBlue", V(0.03f, shaft + 0.015f, zs - 0.16f), -Z, 0.047f, 0.22f, 0);
                // Células: uma à entrada e outra à saída de cada mesa.
                foreach (int x in Sides) Eye(k, V(x * 0.445f, (s < 0 ? T : top) + 0.05f, -1.447f * (s < 0 ? 1 : 0) + (s > 0 ? 0.553f : 0)), x);
                foreach (int x in Sides) Eye(k, V(x * 0.445f, (s < 0 ? top : T) + 0.05f, s < 0 ? -0.553f : 1.447f), x);
            }
            // A passagem: o mesmo tapete, com calhas pretas, preso aos quatro postes de dentro.
            Band(k, top, -0.555f, 0.555f, Dark);
            foreach (int x in Sides)
            {
                Box(k.On, Dark, V(x * 0.41f, top - 0.05f, 0), 0.05f, 0.09f, 1.15f, 0.004f, 1);
                foreach (int e in Sides)
                {
                    Box(k.On, Galva, V(x * 0.438f, top - 0.05f, e * 0.553f), 0.008f, 0.12f, 0.09f, 0.002f, 1);
                    Bolts(k.On, V(x * 0.4425f, top - 0.09f, e * 0.52f), V(x * 0.4425f, top - 0.01f, e * 0.52f), 2, X * x, 0.012f);
                }
                Label(k.On, Sign, V(x * 0.4355f, top - 0.05f, 0.25f), X * x, 0.1f, 0.05f, Plaque);
                // Faixa amarela e preta: por baixo passam peças.
                for (int i = 0; i < 9; i++)
                    k.On(i % 2 == 0 ? Yellow : "RealBlack", V(x * 0.4356f, top - 0.075f, -0.4f + i * 0.05f), Z, Y, X * x).Plate(new[] { V2(-0.025f, -0.014f), V2(0.025f, -0.014f), V2(0.037f, 0.014f), V2(-0.013f, 0.014f) }, -0.0005f, 0.0006f);
            }
            foreach (float z in new[] { -0.566f, 0.566f }) Blade(k, top, z);
            foreach (float z in new[] { -1.4365f, 1.4365f }) Blade(k, T, z);
            // Calha dos cabos ao longo da passagem.
            Box(k.On, Galva, V(-0.462f, top - 0.105f, 0), 0.05f, 0.035f, 1.06f, 0.002f, 1);
            Controls(k, V(0.535f, Mathf.Min(1.02f, top - 0.25f), -1.36f), top);
        }

        /// <summary>Caixa de comando no poste da entrada: porta, botões, paragem de emergência, cabos e o sinal luminoso.</summary>
        static void Controls(Link k, Vector3 c, float top)
        {
            Box(k.On, Galva, c - X * 0.042f, 0.006f, 0.34f, 0.05f, 0.001f, 1);
            Box(k.On, Cab, c, 0.075f, 0.28f, 0.2f, 0.005f, 0.8f);
            Box(k.On, "RealBlack", c + X * 0.0378f, 0.0015f, 0.264f, 0.184f, 0.0005f, 0);
            Box(k.On, Cab, c + X * 0.041f, 0.006f, 0.258f, 0.178f, 0.002f, 0.8f);
            Vector3 f = c + X * 0.0442f;
            Label(k.On, Panel, f + V(0.0006f, 0.075f, 0), X, 0.112f, 0.075f, Curve);
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = f + V(0, 0.002f, (i - 1) * 0.045f);
                At(k.On, Steel, p, X).Turn(20, (0, 0.0115f), (0.003f, 0.0105f), (0.003f, 0));
                At(k.On, i == 0 ? "RealTowerGreen" : i == 1 ? "RealTowerAmberOff" : "RealBlack", p, X).Turn(20, (0.003f, 0.0082f), (0.007f, 0.0075f), (0.0085f, 0));
            }
            At(k.On, Yellow, f - Y * 0.06f, X).Turn(28, (0, 0.027f), (0.004f, 0.026f), (0.004f, 0));
            At(k.On, "RealRed", f - Y * 0.06f, X).Turn(28, (0.004f, 0.01f), (0.013f, 0.01f), (0.014f, 0.0185f), (0.022f, 0.019f), (0.027f, 0.014f), (0.028f, 0));
            Label(k.On, Sign, f + V(0.0004f, -0.107f, 0.055f), X, 0.04f, 0.02f, Plaque);
            for (int i = 0; i < 3; i++)
            {
                float z = c.z + (i - 1) * 0.045f;
                At(k.On, "RealBlack", V(c.x, c.y - 0.14f, z), -Y).Turn(16, (0, 0.0105f), (0.008f, 0.0105f), (0.009f, 0.008f), (0.018f, 0.007f));
                Wire(k.On, 0.0045f, 0.03f, V(c.x, c.y - 0.15f, z), V(c.x, 0.2f + i * 0.02f, z), V(0.4f - i * 0.05f, 0.16f + i * 0.02f, z), V(0.3f - i * 0.05f, 0.16f + i * 0.02f, -1.1f));
            }
        }
    }
}
