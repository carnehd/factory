using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;
using static Factory.RealLift;

namespace Factory
{
    /// <summary>
    /// Mesa elevatória: uma mesa de rolos em consola corre numa coluna, puxada por duas correntes com contrapeso, com o motor no cimo.
    /// Leva uma peça de cada vez, a subir e a descer. Tem os sítios e os movimentos do PartLift do jogo: 1 célula de comprido por 2 de
    /// largo, z de -0,5 a 0,5 e x de -1 a 0,56. Body, Level e Wheels não mexem do sítio; Table sobe e desce e Weight anda ao contrário.
    /// </summary>
    public static class RealDeck
    {
        /// <summary>Raio dos rolos da mesa e das rodas de corrente, e sítio da coluna e do contrapeso.</summary>
        public const float R = 0.05f, Wheel = 0.1f, ColumnX = -0.62f, WeightX = -0.82f, Mid = (ColumnX + WeightX) / 2;
        public const int Teeth = 16;
        /// <summary>De eixo a eixo da corrente: dá 16 à volta da roda.</summary>
        public const float Pitch = 2 * Mathf.PI * Wheel / Teeth;
        /// <summary>Onde as correntes prendem: acima do cimo da mesa e acima do meio do contrapeso. E em que z estão as duas.</summary>
        public const float Hook = 0.66f, Eye = 0.28f, ChainZ = 0.2f;
        /// <summary>O contrapeso está a esta altura quando a mesa está no cimo.</summary>
        public const float WeightLow = 0.5f;
        /// <summary>Sítio dos rolos ao longo da mesa.</summary>
        public static readonly float[] Rollers = { -0.39f, -0.195f, 0, 0.195f, 0.39f };
        /// <summary>Batentes da mesa: z de cada um, e altura fechado e aberto, a contar do cimo dos rolos.</summary>
        public const float StopZ = 0.458f, StopUp = 0.03f, StopDown = -0.1f;

        const string Charcoal = "RealCharcoal", MotorBlue = "RealMotorBlue", Grille = "RealGrilleBlue";

        public static float Travel(int levels) => (levels - 1) * Level;
        /// <summary>Altura do veio das rodas de corrente.</summary>
        public static float Shaft(int levels) => Travel(levels) + T + 1.25f;

        /// <summary>Graus das rodas com a mesa a esta altura: os dentes entram entre os rolos da corrente.</summary>
        public static float WheelTurn(float height, int levels) => (height + T + Hook - Shaft(levels)) / Wheel * Mathf.Rad2Deg;

        // ---------- Correntes ----------

        /// <summary>Elos de cada corrente, do olhal da mesa ao do contrapeso.</summary>
        public static int Links(int levels) => Mathf.FloorToInt((2 * Shaft(levels) - T - Hook - Travel(levels) - WeightLow - Eye + Mathf.PI * Wheel) / Pitch);

        /// <summary>Sítio da corrente a s do olhal da mesa, com a mesa a esta altura. Sobe, passa por cima da roda e desce até ao contrapeso.</summary>
        public static Vector3 ChainAt(float s, float height, int levels)
        {
            float top = Shaft(levels), up = top - height - T - Hook;
            if (s <= up) return V(ColumnX, top - up + s, 0);
            float a = (s - up) / Wheel;
            if (a >= Mathf.PI) return V(WeightX, top - (s - up - Mathf.PI * Wheel), 0);
            return V(Mid + Wheel * Mathf.Cos(a), top + Wheel * Mathf.Sin(a), 0);
        }

        /// <summary>A calha dos cabos da mesa: raio da volta, distância entre elos, z, e altura do lado que está preso à coluna.</summary>
        public const float CableR = 0.06f, CablePitch = 0.042f, CableZ = -0.44f, CableHook = 0.6f;
        public static float CableFix(int levels) => T + CableHook + Travel(levels) / 2;
        public static int CableLinks(int levels) => Mathf.CeilToInt((Travel(levels) / 2 + 0.16f + Mathf.PI * CableR) / CablePitch);

        /// <summary>Sítio da calha dos cabos a s da ponta presa à coluna: desce, dá a volta em baixo e sobe até à mesa.</summary>
        public static Vector3 CableAt(float s, float height, int levels)
        {
            const float mid = -0.62f;
            float fix = CableFix(levels), end = T + CableHook + height, whole = CableLinks(levels) * CablePitch, down = (whole - Mathf.PI * CableR + fix - end) / 2;
            if (s <= down) return V(mid - CableR, fix - s, 0);
            float a = (s - down) / CableR;
            if (a >= Mathf.PI) return V(mid + CableR, fix - down + (s - down - Mathf.PI * CableR), 0);
            return V(mid - CableR * Mathf.Cos(a), fix - down - CableR * Mathf.Sin(a), 0);
        }

        // ---------- O que está parado ----------

        /// <summary>Coluna com as duas calhas, travessas, base, cabeça com o motor, guias do contrapeso e quadro elétrico.</summary>
        public static void Body(On k, int levels)
        {
            float shaft = Shaft(levels), top = shaft - 0.14f;
            foreach (int s in Sides)
            {
                // Calha em U, aberta para dentro: é nela que correm as rodas da mesa. Por dentro das abas, a pista gasta pelas rodas.
                Box(k, Blue, V(ColumnX, top / 2 + 0.012f, s * 0.37f), 0.112f, top - 0.024f, 0.01f, 0.002f, 1);
                foreach (int f in Sides)
                {
                    Box(k, Blue, V(ColumnX + f * 0.0505f, top / 2 + 0.012f, s * 0.344f), 0.011f, top - 0.024f, 0.044f, 0.003f, 1);
                    Box(k, Shine, V(ColumnX + f * 0.0447f, top / 2 + 0.012f, s * 0.344f), 0.001f, top - 0.1f, 0.026f, 0, 0);
                }
                Sole(k, Blue, V(ColumnX, 0, s * 0.37f));
                // Guias do contrapeso: varão polido, com apoio em baixo e em cima.
                Rod(k, Shine, V(WeightX, 0.02f, s * 0.24f), V(WeightX, top, s * 0.24f), 0.012f, 18);
                foreach (float y in new[] { 0.012f, top - 0.012f }) Box(k, Steel, V(WeightX, y, s * 0.24f), 0.1f, 0.024f, 0.09f, 0.003f, 1);
                Bolts(k, V(WeightX - 0.036f, 0.024f, s * 0.265f), V(WeightX + 0.036f, 0.024f, s * 0.265f), 2, Y, 0.014f);
                // Amortecedores onde a mesa encosta se descer de mais.
                Vector3 b = V(0.28f, 0, s * 0.3f);
                Box(k, Steel, b + Y * 0.006f, 0.14f, 0.012f, 0.12f, 0.002f, 1);
                At(k, Steel, b, Y).Turn(24, (0.012f, 0.036f), (0.02f, 0.028f), (0.13f, 0.028f), (0.134f, 0.042f), (0.142f, 0.042f), (0.142f, 0));
                At(k, Rubber, b, Y).Turn(24, (0.142f, 0.036f), (0.147f, 0.041f), (0.16f, 0.041f), (0.168f, 0.034f), (0.174f, 0.034f), (0.182f, 0.041f), (0.195f, 0.041f), (0.2f, 0.036f), (0.2f, 0));
                foreach (int e in Sides) foreach (int g in Sides) Bolts(k, b + V(e * 0.052f, 0.012f, g * 0.042f), b + V(e * 0.052f, 0.012f, g * 0.042f), 1, Y, 0.014f);
            }
            Ladder(k, top);
            Head(k, shaft, top);
            Cabinet(k, top);
            // Lado preso da calha dos cabos.
            float fix = CableFix(levels);
            Box(k, Galva, V(-0.655f, fix + 0.024f, CableZ + 0.028f), 0.09f, 0.05f, 0.004f, 0.001f, 1);
            Box(k, Galva, V(-0.625f, fix + 0.024f, -0.395f), 0.03f, 0.05f, 0.04f, 0.002f, 1);
            Box(k, Black, V(-0.68f, fix + 0.012f, CableZ), 0.026f, 0.03f, 0.052f, 0.004f, 0.3f);
            Wire(k, 0.006f, 0.03f, V(-0.68f, fix + 0.02f, CableZ), V(-0.68f, fix + 0.09f, CableZ), V(-0.7f, fix + 0.12f, -0.36f), V(-0.7f, 1.66f, 0.3f), V(-0.7f, 1.6f, 0.42f));
            if (!Mold.Rough) return;
            // De longe, as correntes e a calha dos cabos são tiras paradas.
            foreach (int s in Sides) foreach (float x in new[] { ColumnX, WeightX }) k(Steel, V(x, 0, s * ChainZ), X, Z, Y).Plate(Mold.Rect(0.026f, 0.02f, 0), x == ColumnX ? T + Hook : 0.8f, shaft);
            k(Black, V(-0.68f, 0, CableZ), X, Z, Y).Plate(Mold.Rect(0.024f, 0.046f, 0), fix - 0.3f, fix);
        }

        /// <summary>Travessas e diagonais atrás das calhas, aparafusadas em chapas de canto.</summary>
        static void Ladder(On k, float top)
        {
            const float x = ColumnX - 0.066f;
            int bays = Mathf.Max(2, Mathf.RoundToInt(top / (Level / 2)));
            float bay = (top - 0.2f) / bays;
            for (int i = 0; i <= bays; i++)
            {
                float y = 0.1f + i * bay;
                Box(k, Blue, V(x, y, 0), 0.02f, 0.07f, 0.76f, 0.002f, 1);
                foreach (int s in Sides) Bolts(k, V(x - 0.01f, y - 0.02f, s * 0.352f), V(x - 0.01f, y + 0.02f, s * 0.352f), 2, -X, 0.015f);
                if (i == bays) continue;
                int d = i % 2 == 0 ? 1 : -1;
                Vector3 a = V(x - 0.012f, y + 0.03f, -d * 0.335f), b = V(x - 0.012f, y + bay - 0.03f, d * 0.335f);
                At(k, Blue, a, (b - a).normalized, X).Plate(Oblong(0.04f, 0.006f, 0.001f, 1), 0, (b - a).magnitude, 0.001f, 1);
                foreach (var p in new[] { a, b }) Bolts(k, p - X * 0.003f, p - X * 0.003f, 1, -X, 0.017f);
            }
        }

        /// <summary>Cabeça: vigas, chumaceiras, redutor de veio oco ao meio e o motor com travão, de pé.</summary>
        static void Head(On k, float shaft, float top)
        {
            foreach (int s in Sides)
            {
                Box(k, Blue, V(Mid, top + 0.004f, s * 0.34f), 0.46f, 0.008f, 0.1f, 0.001f, 1);
                Box(k, Blue, V(Mid, top + 0.056f, s * 0.34f), 0.46f, 0.008f, 0.1f, 0.001f, 1);
                Box(k, Blue, V(Mid, top + 0.03f, s * 0.34f), 0.456f, 0.046f, 0.008f, 0, 0);
                foreach (int e in Sides) Box(k, Blue, V(Mid + e * 0.2f, top + 0.03f, s * 0.34f), 0.006f, 0.046f, 0.09f, 0, 0);
                foreach (int e in Sides) Bolts(k, V(ColumnX + e * 0.034f, top + 0.008f, s * 0.375f), V(ColumnX + e * 0.034f, top + 0.008f, s * 0.375f), 1, Y, 0.016f);
                // Chumaceira de ferro fundido, com o anel do rolamento, o copo de massa e dois parafusos.
                var o = new System.Collections.Generic.List<Vector2> { new Vector2(-0.075f, -0.08f), new Vector2(0.075f, -0.08f), new Vector2(0.075f, -0.06f), new Vector2(0.05f, -0.048f) };
                for (int i = 0; i <= 14; i++) { float a = (-20 + 220 * i / 14f) * Mathf.Deg2Rad; o.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.05f); }
                o.Add(new Vector2(-0.05f, -0.048f));
                o.Add(new Vector2(-0.075f, -0.06f));
                k("RealMotorGrey", V(Mid, shaft, s * 0.342f), X, Y, Z * s).Plate(o.ToArray(), -0.024f, 0.024f, 0.004f, 0.8f);
                At(k, Steel, V(Mid, shaft, s * 0.342f), Z * s).Turn(28, (0.024f, 0.037f), (0.027f, 0.036f), (0.027f, 0.026f), (0.034f, 0.026f), (0.034f, 0));
                At(k, Rubber, V(Mid, shaft, s * 0.342f), Z * s).Turn(28, (0.0265f, 0.035f), (0.028f, 0.033f), (0.028f, 0.027f), (0.027f, 0.026f));
                foreach (int e in Sides) Bolts(k, V(Mid + e * 0.061f, shaft - 0.058f, s * 0.342f), V(Mid + e * 0.061f, shaft - 0.058f, s * 0.342f), 1, Y, 0.016f);
                At(k, "RealBrass", V(Mid + 0.018f, shaft + 0.045f, s * 0.342f), V(0.35f, 1, 0).normalized).Turn(10, (0, 0.004f), (0.008f, 0.004f), (0.01f, 0.0025f), (0.014f, 0.003f), (0.016f, 0));
            }
            // Travessa por baixo e o apoio do redutor.
            Box(k, Blue, V(Mid, top - 0.03f, 0), 0.09f, 0.06f, 0.6f, 0.003f, 1);
            Box(k, Steel, V(Mid, top + 0.022f, 0), 0.17f, 0.044f, 0.14f, 0.003f, 1);
            // Redutor: caixa fundida com nervuras, tampas redondas dos dois lados e bujões do óleo.
            Vector3 g = V(Mid, shaft, 0);
            k(MotorBlue, g, X, Y, Z).Plate(Oblong(0.2f, 0.19f, 0.034f, 5), -0.1f, 0.1f, 0.012f, 0.7f);
            foreach (int s in Sides)
            {
                At(k, MotorBlue, g, Z * s).Turn(32, (0.1f, 0.078f), (0.11f, 0.076f), (0.114f, 0.07f), (0.114f, 0));
                if (!Mold.Rough) k(Bolt, g, X, Y, Z * s).Bolts(8, 0.063f, 0.114f, 0.011f, 0.3f);
                if (!Mold.Rough) for (int i = -2; i <= 2; i++) k(MotorBlue, g + V(s * 0.1f, 0, i * 0.036f), X * s, Y, Z).Plate(new[] { new Vector2(-0.004f, -0.075f), new Vector2(0.008f, -0.066f), new Vector2(0.008f, 0.066f), new Vector2(-0.004f, 0.075f) }, -0.003f, 0.003f);
            }
            At(k, "RealBrass", g + V(0.102f, -0.06f, 0.018f), X).Turn(12, (0, 0.01f), (0.006f, 0.01f), (0.007f, 0.008f), (0.007f, 0));
            Label(k, Sign, g + V(0.1086f, 0.03f, 0.0f), X, 0.05f, 0.025f, Plaque);
            At(k, MotorBlue, g, Y).Turn(32, (0.094f, 0.098f), (0.112f, 0.098f), (0.115f, 0.094f), (0.115f, 0));
            if (!Mold.Rough) k(Bolt, g, X, Z, Y).Bolts(6, 0.087f, 0.115f, 0.012f, 0.2f);
            Motor(k, MotorBlue, Grille, g + Y * 0.268f, Y, 0.08f, 0.306f, 0, X);
        }

        /// <summary>Quadro elétrico preso à calha do lado da saída, com a porta para quem vê, e a calha dos cabos até ao motor.</summary>
        static void Cabinet(On k, float top)
        {
            Vector3 c = V(-0.68f, 1.35f, 0.4425f);
            Board(k, c, 0.104f);
            foreach (float h in new[] { -0.17f, 0.17f }) Box(k, Galva, V(ColumnX, c.y + h, 0.383f), 0.1f, 0.03f, 0.016f, 0.001f, 1);
            // Calha fechada para os cabos, com as tampas de três em três palmos.
            Box(k, Galva, V(-0.655f, (1.58f + top - 0.05f) / 2, 0.392f), 0.044f, top - 0.05f - 1.58f, 0.032f, 0.002f, 1);
            if (!Mold.Rough) for (float y = 1.9f; y < top - 0.2f; y += 0.6f) Box(k, Galva, V(-0.655f, y, 0.392f), 0.047f, 0.02f, 0.035f, 0.001f, 1);
            Wire(k, 0.008f, 0.04f, V(-0.655f, top - 0.06f, 0.392f), V(-0.655f, top + 0.12f, 0.392f), V(-0.66f, top + 0.3f, 0.2f), V(Mid + 0.05f, top + 0.42f, 0.16f), V(Mid + 0.05f, top + 0.42f, 0.09f));
        }

        /// <summary>O que cada nível tem: batente, semáforo, número, guarda do poço, fim de curso, rede do contrapeso e fixação ao piso.</summary>
        public static void Floor(On k, int level)
        {
            float y = level * Level;
            Number(k, level, y, -0.5f);
            Gate(k, y, -0.5f, -0.5f);
            // Guarda do lado de quem vê. O poste da entrada é o da placa.
            Post(k, V(0.56f, y, 0.5f), 1.07f, 0.018f);
            foreach (float h in new[] { 0.2f, 1.05f }) Rod(k, Yellow, V(0.56f, y + h, -0.5f), V(0.56f, y + h, 0.5f), 0.016f, 16);
            Box(k, Yellow, V(0.56f, y + 0.06f, 0), 0.006f, 0.1f, 0.96f, 0.001f, 1);
            // Fim de curso: diz à mesa que chegou.
            Box(k, Galva, V(-0.548f, y + T + 0.36f, 0.4f), 0.003f, 0.05f, 0.05f, 0.0005f, 1);
            Box(k, Black, V(-0.535f, y + T + 0.36f, 0.398f), 0.022f, 0.036f, 0.024f, 0.003f, 0.4f);
            At(k, "RealLed", V(-0.5236f, y + T + 0.37f, 0.398f), X).Turn(8, (0, 0.0025f), (0.0014f, 0));
            Wire(k, 0.0032f, 0.02f, V(-0.535f, y + T + 0.342f, 0.398f), V(-0.535f, y + T + 0.3f, 0.398f), V(-0.62f, y + T + 0.28f, 0.398f));
            // Rede à volta do contrapeso, até acima da cabeça.
            Net(k, -0.94f, y, 0.44f, 2);
            if (level == 0) return;
            // Esquadros que prendem a coluna à borda do piso. Do lado da entrada passam por trás da calha dos cabos.
            foreach (int s in Sides)
            {
                float at = s < 0 ? -0.74f : ColumnX, from = s < 0 ? 0.33f : 0.375f;
                Box(k, Steel, V(at, y - 0.07f, s * (from + 0.496f) / 2), 0.05f, 0.05f, 0.496f - from, 0.002f, 1);
                Box(k, Steel, V(at, y - 0.07f, s * 0.496f), 0.12f, 0.12f, 0.008f, 0.001f, 1);
                foreach (int e in Sides) Bolts(k, V(at + e * 0.043f, y - 0.035f, s * 0.492f), V(at + e * 0.043f, y - 0.105f, s * 0.492f), 2, -Z * s, 0.013f);
                if (s < 0) Box(k, Steel, V(-0.715f, y - 0.07f, -0.35f), 0.05f, 0.05f, 0.04f, 0.002f, 1);
            }
        }

        // ---------- O que mexe ----------

        /// <summary>Veio com as duas rodas de corrente. A origem é o eixo; roda à volta de Z.</summary>
        public static void Wheels(On k)
        {
            Rod(k, Shine, V(0, 0, -0.386f), V(0, 0, 0.386f), 0.022f, 24);
            foreach (int s in Sides)
            {
                Sprocket(k, V(0, 0, s * ChainZ), Z * s, Y, Wheel, Teeth, 0.015f);
                // A chaveta: por ela vê-se o veio rodar.
                Box(k, Steel, V(0.021f, 0, s * 0.379f), 0.008f, 0.007f, 0.018f, 0.001f, 1);
            }
        }

        /// <summary>Contrapeso: blocos de ferro numa armação, com patins nas guias. A origem é o meio.</summary>
        public static void Weight(On k)
        {
            foreach (int s in Sides)
            {
                Box(k, Yellow, V(0, 0, s * 0.205f), 0.1f, 0.56f, 0.014f, 0.002f, 1);
                foreach (int u in Sides)
                {
                    // Patim de plástico à volta do varão, com a chapa que o aperta.
                    Box(k, Black, V(0, u * 0.24f, s * 0.232f), 0.052f, 0.052f, 0.036f, 0.006f, 0.3f);
                    Box(k, Steel, V(0.028f, u * 0.24f, s * 0.232f), 0.004f, 0.06f, 0.036f, 0.001f, 1);
                    foreach (int e in Sides) Bolts(k, V(0.03f, u * 0.24f + e * 0.022f, s * 0.236f), V(0.03f, u * 0.24f + e * 0.022f, s * 0.236f), 1, X, 0.009f);
                }
                // Tirante com o olhal da corrente.
                Box(k, Steel, V(0, 0.262f, s * ChainZ), 0.034f, 0.05f, 0.03f, 0.003f, 1);
                Rod(k, Steel, V(0, 0.24f, s * ChainZ), V(0, Eye + 0.03f, s * ChainZ), 0.006f, 12);
            }
            for (int i = 0; i < 6; i++) Box(k, "RealIron", V((i % 2 - 0.5f) * 0.002f, -0.225f + i * 0.0815f, 0), 0.112f, 0.078f, 0.392f, 0.005f, 1);
            Box(k, Yellow, V(0, -0.272f, 0), 0.104f, 0.014f, 0.42f, 0.002f, 1);
            Box(k, Yellow, V(0, 0.272f, 0), 0.104f, 0.014f, 0.36f, 0.002f, 1);
            foreach (int s in Sides) Bolts(k, V(0, 0.279f, s * 0.1f), V(0, 0.279f, s * 0.1f), 1, Y, 0.02f);
        }

        /// <summary>Mesa em consola, com a armação que corre na coluna, sem os rolos nem os batentes. A origem é o meio da mesa, ao nível do cimo dos rolos.</summary>
        public static void Table(On k)
        {
            foreach (int s in Sides)
            {
                // Montante de trás, chapas das rodas e as rodas dentro das calhas.
                Box(k, Yellow, V(-0.53f, 0.13f, s * 0.25f), 0.05f, 1.08f, 0.06f, 0.004f, 1);
                foreach (float y in new[] { -0.3f, 0.6f })
                {
                    k(Yellow, V(-0.57f, y, s * 0.286f), X, Y, Z * s).Plate(Oblong(0.14f, 0.13f, 0.02f, 4), -0.006f, 0.006f, 0.001f, 1);
                    foreach (int e in Sides) Bolts(k, V(-0.525f, y + e * 0.045f, s * 0.292f), V(-0.525f, y + e * 0.045f, s * 0.292f), 1, Z * s, 0.014f);
                    At(k, Shine, V(ColumnX, y, 0), Z * s).Turn(32, (0.302f, 0), (0.302f, 0.018f), (0.306f, 0.02f), (0.306f, 0.04f), (0.308f, 0.042f), (0.352f, 0.042f), (0.354f, 0.04f), (0.354f, 0));
                    At(k, Steel, V(ColumnX, y, 0), Z * s).Turn(18, (0.29f, 0.016f), (0.302f, 0.016f));
                    At(k, Bolt, V(ColumnX, y, s * 0.28f), -Z * s).Bolt(0.024f, y);
                }
                // Olhal onde prende a corrente: esticador com porca.
                Box(k, Steel, V(-0.583f, 0.628f, s * ChainZ), 0.11f, 0.034f, 0.045f, 0.003f, 1);
                Rod(k, Steel, V(ColumnX, 0.585f, s * ChainZ), V(ColumnX, Hook + 0.006f, s * ChainZ), 0.0065f, 12);
                if (!Mold.Rough) foreach (float n in new[] { 0.647f, 0.597f }) At(k, Bolt, V(ColumnX, 0, s * ChainZ), Y).Nut(n, 0.02f, 0.011f, n * 30);
                // Braço por baixo dos rolos, mais alto junto à coluna, e a chapa que o solda ao montante.
                k(Yellow, V(0, 0, s * 0.3f), X, Y, Z).Plate(new[] { new Vector2(-0.505f, -0.25f), new Vector2(-0.4f, -0.236f), new Vector2(0.38f, -0.17f), new Vector2(0.405f, -0.16f), new Vector2(0.405f, -0.111f), new Vector2(-0.505f, -0.111f) }, -0.02f, 0.02f, 0.003f, 1);
                Box(k, Yellow, V(-0.503f, -0.18f, s * 0.285f), 0.008f, 0.17f, 0.09f, 0.001f, 1);
                Bolts(k, V(-0.499f, -0.115f, s * 0.258f), V(-0.499f, -0.245f, s * 0.258f), 3, X, 0.013f);
                // Calha dos rolos com abas para fora, parafusos dos veios e guia da peça.
                Box(k, Yellow, V(s * 0.424f, -0.06f, 0), 0.005f, 0.1f, 0.9f, 0.001f, 1);
                foreach (int u in Sides) Box(k, Yellow, V(s * 0.434f, -0.06f + u * 0.0475f, 0), 0.022f, 0.005f, 0.9f, 0.001f, 1);
                if (!Mold.Rough) foreach (float z in Rollers) At(k, Bolt, V(s * 0.4265f, -R, z), X * s).Bolt(0.016f, z * 9);
                Rod(k, Inox, V(s * 0.445f, 0.1f, -0.44f), V(s * 0.445f, 0.1f, 0.44f), 0.011f, 18);
                foreach (int e in Sides)
                {
                    At(k, Black, V(s * 0.445f, 0.1f, e * 0.437f), Z * e).Turn(18, (0, 0.0125f), (0.006f, 0.0125f), (0.009f, 0.009f), (0.009f, 0));
                    Box(k, Inox, V(s * 0.452f, 0.04f, e * 0.34f), 0.004f, 0.13f, 0.026f, 0.001f, 1);
                    Box(k, Inox, V(s * 0.452f, 0.1f, e * 0.34f), 0.012f, 0.034f, 0.03f, 0.002f, 1);
                    At(k, Black, V(s * 0.458f, 0.1f, e * 0.34f), X * s).Turn(14, (0, 0.007f), (0.004f, 0.007f), (0.006f, 0.0115f), (0.014f, 0.0115f), (0.016f, 0.008f), (0.016f, 0));
                    // Corrediças dos batentes nas pontas.
                    Box(k, Steel, V(s * 0.372f, -0.062f, e * 0.446f), 0.1f, 0.1f, 0.006f, 0.001f, 1);
                    Box(k, Steel, V(s * 0.356f, -0.062f, e * 0.4555f), 0.016f, 0.1f, 0.014f, 0.001f, 1);
                    Bolts(k, V(s * 0.395f, -0.03f, e * 0.449f), V(s * 0.395f, -0.095f, e * 0.449f), 2, Z * e, 0.01f);
                }
            }
            foreach (float y in new[] { -0.37f, 0.12f, 0.64f }) Box(k, Yellow, V(-0.53f, y, 0), 0.044f, 0.055f, 0.44f, 0.004f, 1);
            // Cruz de tirantes atrás.
            foreach (int s in Sides)
            {
                Vector3 a = V(-0.53f - s * 0.006f, 0.15f, -s * 0.21f), b = V(-0.53f - s * 0.006f, 0.61f, s * 0.21f);
                At(k, Steel, a, (b - a).normalized, X).Plate(Oblong(0.024f, 0.005f, 0.001f, 1), 0, (b - a).magnitude, 0.0005f, 1);
            }
            // Travessas por baixo, onde prende o motor.
            foreach (float x in new[] { -0.2f, 0.17f, 0.37f }) Box(k, Yellow, V(x, -0.134f, 0), 0.05f, 0.036f, 0.56f, 0.003f, 1);
            Drive(k);
            // Braço que leva a calha dos cabos, à frente da coluna.
            Box(k, Galva, V(-0.536f, CableHook + 0.02f, -0.37f), 0.006f, 0.05f, 0.18f, 0.001f, 1);
            Box(k, Black, V(-0.553f, CableHook + 0.012f, CableZ), 0.026f, 0.03f, 0.052f, 0.004f, 0.3f);
            Wire(k, 0.006f, 0.025f, V(-0.546f, CableHook + 0.02f, CableZ), V(-0.52f, CableHook + 0.05f, CableZ + 0.02f), V(-0.496f, CableHook, -0.29f), V(-0.496f, -0.06f, -0.25f), V(-0.45f, -0.09f, -0.2f), V(-0.24f, -0.09f, -0.1f), V(-0.16f, -0.1f, -0.03f));
            Label(k, Sign, V(0.4465f, -0.06f, -0.36f), X, 0.07f, 0.07f, Danger);
        }

        /// <summary>Motor dos rolos por baixo da mesa, com o redutor, e o resguardo preto da corrente que os liga.</summary>
        static void Drive(On k)
        {
            Motor(k, "RealMotorGrey", "RealGrilleGrey", V(-0.03f, -0.204f, 0), -X, 0.05f, 0.24f, 0.052f);
            k("RealMotorGrey", V(0.155f, -0.204f, 0), Z, Y, X).Plate(Oblong(0.11f, 0.105f, 0.018f, 4), -0.065f, 0.065f, 0.006f, 0.7f);
            At(k, "RealMotorGrey", V(0.22f, -0.204f, 0), X).Turn(24, (0, 0.043f), (0.008f, 0.042f), (0.01f, 0.036f), (0.01f, 0));
            if (!Mold.Rough) At(k, Bolt, V(0.23f, -0.204f, 0), X).Bolts(4, 0.031f, 0, 0.009f, 0.78f);
            Rod(k, Shine, V(0.23f, -0.204f, 0), V(0.452f, -0.204f, 0), 0.011f, 18);
            // Resguardo: corpo comprido e o bico que desce até ao redutor, com cantos redondos.
            k(Black, V(0.4615f, -0.056f, 0), Z, Y, X).Plate(Oblong(0.84f, 0.076f, 0.03f, 5), -0.013f, 0.013f, 0.004f, 0.6f);
            k(Black, V(0.4615f, -0.135f, 0), Z, Y, X).Plate(new[] { new Vector2(-0.1f, 0.044f), new Vector2(0.1f, 0.044f), new Vector2(0.052f, -0.08f), new Vector2(0.04f, -0.1f), new Vector2(0.018f, -0.112f), new Vector2(-0.018f, -0.112f), new Vector2(-0.04f, -0.1f), new Vector2(-0.052f, -0.08f) }, -0.013f, 0.0125f, 0.004f, 0.6f);
            foreach (int s in Sides) Bolts(k, V(0.4745f, -0.056f, s * 0.385f), V(0.4745f, -0.056f, s * 0.13f), 2, X, 0.011f);
            Bolts(k, V(0.474f, -0.204f, 0), V(0.474f, -0.204f, 0), 1, X, 0.011f);
        }

        /// <summary>Um rolo da mesa, deitado em X, com o eixo no zero. Roda à volta de X.</summary>
        public static void Roller(On k)
        {
            const float half = 0.405f;
            At(k, "RealRoll", default, X).Turn(40, (-half, R - 0.003f), (-half + 0.003f, R), (half - 0.003f, R), (half, R - 0.003f));
            foreach (int s in Sides)
            {
                At(k, Black, default, X * s).Turn(30, (half, R - 0.003f), (half - 0.003f, R - 0.007f), (half - 0.003f, 0.021f), (half + 0.001f, 0.019f), (half + 0.001f, 0.0115f));
                At(k, Steel, default, X * s).Turn(12, (half - 0.004f, 0.011f), (half + 0.017f, 0.011f), (half + 0.017f, 0));
                // Rebites na tampa: vê-se por eles que o rolo roda.
                if (!Mold.Rough) for (int i = 0; i < 4; i++) { float a = i * Mathf.PI / 2; At(k, Steel, V(s * (half - 0.003f), Mathf.Cos(a) * 0.032f, Mathf.Sin(a) * 0.032f), X * s).Turn(8, (0, 0.0042f), (0.002f, 0.003f), (0.0024f, 0)); }
            }
            // Costura da soldadura do tubo, a todo o comprimento.
            if (!Mold.Rough) Box(k, Steel, V(0, R - 0.0002f, 0), half * 2 - 0.02f, 0.0012f, 0.005f, 0.0004f, 0);
        }

        /// <summary>Batente da mesa: em cima não deixa a peça rolar para fora enquanto a mesa anda. side é a ponta, -1 a de entrada.</summary>
        public static void Stop(On k, int side)
        {
            Box(k, Red, V(0, 0.004f, 0), 0.68f, 0.092f, 0.009f, 0.002f, 1);
            Box(k, Rubber, V(0, 0.026f, -side * 0.0065f), 0.6f, 0.03f, 0.005f, 0.0015f, 0);
            foreach (int s in Sides) Box(k, Steel, V(s * 0.27f, -0.08f, 0), 0.03f, 0.09f, 0.008f, 0.001f, 1);
        }
    }
}
