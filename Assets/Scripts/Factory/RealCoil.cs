using System.Collections.Generic;
using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;
using static Factory.RealLift;

namespace Factory
{
    /// <summary>
    /// Transportador em espiral: um tapete de lâminas sobe (ou desce) às voltas de uma coluna, sempre a andar. As peças entram e saem a
    /// direito, por rolos encostados à volta, e um braço amarelo desvia as de cada nível. Tem os sítios e os movimentos do SpiralLift do
    /// jogo: 4 células de comprido por 4 de largo, com a coluna em x = -1,5.
    /// </summary>
    public static class RealCoil
    {
        /// <summary>Raio ao meio do tapete, meia largura dele, distância do encosto à ponta do tapete de fora e sítio da coluna.</summary>
        public const float R = 1.5f, Wide = 0.4f, Line = 2, Centre = -R;
        const float Deg = Mathf.Deg2Rad;
        /// <summary>Onde o tapete se mete nas caixas das pontas e onde elas acabam, em radianos antes do primeiro nível e depois do último.</summary>
        const float Mouth = 58 * Deg, Tail = 71 * Deg, Hidden = 67 * Deg;
        /// <summary>Ângulo e caminho de uma lâmina.</summary>
        const float Turn = 3 * Deg;
        public const float Pitch = Turn * R;
        public const float ArmLength = 0.8f, ArmRest = 20.6f, RollerR = 0.03f, HingeX = Centre + R - Wide - 0.04f;
        const string Rail1 = "RealTeal";

        static float Last(int levels) => 4 * Mathf.PI * (levels - 1);
        /// <summary>Em cada nível o tapete é plano até este ângulo, para os dois lados do encosto; Ease é a curva entre o plano e a subida.</summary>
        const float Landing = 58 * Deg, Ease = 8 * Deg;
        /// <summary>Altura do cimo das lâminas no ângulo a (zero é o primeiro encosto, e há um a cada duas voltas).</summary>
        public static float High(float a, int levels, bool down)
        {
            const float around = 4 * Mathf.PI, long1 = around - 2 * Landing, slope = Level / (long1 - Ease);
            int n = Mathf.Clamp(Mathf.FloorToInt(a / around), 0, levels - 2);
            float x = Mathf.Clamp(a - n * around - Landing, 0, long1);
            float up = n * Level + (x < Ease ? slope * x * x / (2 * Ease) : x < long1 - Ease ? slope * (x - Ease / 2) : Level - slope * (long1 - x) * (long1 - x) / (2 * Ease));
            return T + (down ? (levels - 1) * Level - up : up);
        }

        /// <summary>
        /// Onde assenta uma peça no ângulo a da volta: o meio da base, e a rotação. As lâminas são uma superfície torcida, mais inclinada
        /// por dentro, por isso a peça fica pousada nos pontos mais altos que tem por baixo.
        /// </summary>
        public static Vector3 Seat(float a, Vector3 size, int levels, bool down, out Quaternion turn)
        {
            float h = size.z / 2, y = High(a, levels, down), rise = High(a + h * 0.8f / R, levels, down) - High(a - h * 0.8f / R, levels, down);
            turn = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0) * Quaternion.Euler(-Mathf.Atan2(rise, h * 1.6f) * Mathf.Rad2Deg, 0, 0);
            Vector3 o = V(Centre, y, 0) + Out(a) * R, up = turn * Y;
            float most = 0;
            for (int i = -1; i <= 1; i++)
                for (int j = -4; j <= 4; j++)
                {
                    Vector3 p = o + turn * V(i * Mathf.Min(size.x / 2, Wide), 0, j * h / 4);
                    float at = Mathf.Atan2(p.z, p.x - Centre);
                    at += Mathf.Round((a - at) / (2 * Mathf.PI)) * 2 * Mathf.PI;
                    most = Mathf.Max(most, (High(at, levels, down) - p.y) * up.y);
                }
            return o + up * most;
        }

        static Vector3 Out(float a) => V(Mathf.Cos(a), 0, Mathf.Sin(a));
        static Vector3 Ahead(float a) => V(-Mathf.Sin(a), 0, Mathf.Cos(a));

        // ---------- Tapete ----------

        /// <summary>
        /// As lâminas, em cima (back = false) ou na volta por baixo, com o eixo da coluna na origem. rises recebe, por cada ponto, quanto
        /// ele sobe quando o tapete anda uma lâmina: ver RealSlats.
        /// </summary>
        internal static void Slats(Mold plate, int levels, bool down, bool back, List<float> rises)
        {
            float a0 = -Hidden, a1 = Last(levels) + Hidden;
            var line = back ? new[] { V2(-1, -0.118f), V2(-1, -0.13f), V2(1, -0.13f), V2(1, -0.118f) } : new[] { V2(-1, -0.016f), V2(-1, -0.006f), V2(-0.86f, -0.002f), V2(0.86f, -0.002f), V2(1, -0.006f), V2(1, -0.016f) };
            for (float a = a0; a < a1; a += Turn)
            {
                Vector3 o = Out(a), d = Ahead(a);
                float y = High(a, levels, down), dye = Dice(Mathf.RoundToInt(a / Turn), 5, 2), slope = (High(a + Turn / 2, levels, down) - High(a - Turn / 2, levels, down)) / Turn, step = High(a + Turn, levels, down) - y;
                Vector3 P(float r, float t, float up) { float half = r * Turn / 2 - 0.0022f; return o * r + d * (t * half) + Y * (y + up + t * half / r * slope); }
                int Put(Vector3 p, Vector3 n, Vector2 uv, float rub) { rises.Add(step); return plate.Put(p, n, uv, rub); }
                float r0 = R - Wide + 0.008f, r1 = R + Wide - 0.008f;
                for (int i = 1; i < line.Length; i++)
                {
                    Vector2 p = line[i - 1], q = line[i];
                    Vector3 u = P(R, q.x, q.y) - P(R, p.x, p.y), n = Vector3.Cross(u, o).normalized;
                    if (Vector3.Dot(n, back ? -Y : Y) < -0.02f || Mathf.Abs(n.y) < 0.2f && Vector3.Dot(n, d) * p.x < 0) n = -n;
                    float rub = back ? 0 : i == 2 || i == 4 ? 1 : 0;
                    int f = Put(P(r0, p.x, p.y), n, V2(r0 + dye, i * 0.03f + dye * 3), rub);
                    Put(P(r1, p.x, p.y), n, V2(r1 + dye, i * 0.03f + dye * 3), rub);
                    Put(P(r1, q.x, q.y), n, V2(r1 + dye, i * 0.03f + 0.08f + dye * 3), rub);
                    Put(P(r0, q.x, q.y), n, V2(r0 + dye, i * 0.03f + 0.08f + dye * 3), rub);
                    plate.Quad(f, f + 1, f + 2, f + 3);
                }
                if (back) continue;
                foreach (float r in new[] { r0, r1 })
                {
                    Vector3 n = r < R ? -o : o;
                    int f = Put(P(r, -1, -0.016f), n, V2(0, 0), 1);
                    Put(P(r, -1, -0.006f), n, V2(0, 0.01f), 1);
                    Put(P(r, 1, -0.006f), n, V2(0.08f, 0.01f), 1);
                    Put(P(r, 1, -0.016f), n, V2(0.08f, 0), 1);
                    plate.Quad(f, f + 1, f + 2, f + 3);
                }
            }
        }

        /// <summary>As três tiras de borracha embutidas em cada lâmina de cima, para as peças não escorregarem.</summary>
        internal static void Grips(Mold grip, int levels, bool down, List<float> rises)
        {
            for (float a = -Hidden; a < Last(levels) + Hidden; a += Turn)
            {
                Vector3 o = Out(a), d = Ahead(a);
                float y = High(a, levels, down) - 0.0012f, slope = (High(a + Turn / 2, levels, down) - High(a - Turn / 2, levels, down)) / Turn, step = High(a + Turn, levels, down) - High(a, levels, down);
                foreach (float t in new[] { -0.5f, 0, 0.5f })
                {
                    int f = 0;
                    for (int i = 0; i < 4; i++)
                    {
                        float r = i == 0 || i == 3 ? R - 0.32f : R + 0.32f, half = (t + (i < 2 ? -0.13f : 0.13f)) * (r * Turn / 2);
                        int q = grip.Put(o * r + d * half + Y * (y + half / r * slope), Y, V2(r, t + half));
                        rises.Add(step);
                        if (i == 0) f = q;
                    }
                    grip.Quad(f, f + 1, f + 2, f + 3);
                }
            }
        }

        static Vector2 V2(float x, float y) => new Vector2(x, y);
        static Vector2[] Flat(float x0, float x1, float y0, float y1) => new[] { V2(x0, y0), V2(x1, y0), V2(x1, y1), V2(x0, y1) };
        static Vector2[] Tube(float x, float y, float r)
        {
            int n = Mold.Rough ? 3 : 8;
            var p = new Vector2[n];
            for (int i = 0; i < n; i++) { float t = i * Mathf.PI * 2 / n; p[i] = V2(x + Mathf.Cos(t) * r, y + Mathf.Sin(t) * r); }
            return p;
        }

        // ---------- Torre ----------

        /// <summary>Coluna, braços, calhas, guardas, caixas das pontas, motor em cima e quadro elétrico.</summary>
        public static void Body(On k, int levels, bool down)
        {
            float a0 = -Mouth, a1 = Last(levels) + Mouth, top = (levels - 1) * Level + T + 0.55f;
            Vector3 c = V(Centre, 0, 0);
            float H(float a) => High(a, levels, down);
            void Bar(string m, float from, float to, Vector2[] o, float worn = 0.6f)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt((to - from) / ((Mold.Rough ? 20 : 7.5f) * Deg)));
                var path = new List<(Vector3, Vector3, Vector3)>();
                for (int i = 0; i <= n; i++) { float a = Mathf.Lerp(from, to, i / (float)n); path.Add((c + Out(a) * R + Y * H(a), Out(a), Y)); }
                Along(k(m, default, X, Y, Z), o, path, true, worn);
            }
            if (Mold.Rough) { Bar(Dark, -Hidden, Last(levels) + Hidden, Flat(-Wide + 0.008f, Wide - 0.008f, -0.016f, -0.002f)); Bar(Dark, -Hidden, Last(levels) + Hidden, Flat(-Wide + 0.008f, Wide - 0.008f, -0.13f, -0.118f)); }
            Mold Across(string m, float a, float r, float up) => k(m, c + Out(a) * r + Y * (H(a) + up), Out(a), Y, Ahead(a));

            // Coluna com base nervurada e uma flange por nível, por onde se desmonta.
            At(k, Blue, c, Y).Turn(40, (0.024f, 0.2f), (top - 0.012f, 0.2f), (top, 0.19f), (top, 0));
            At(k, Black, c + Y * top, Y).Turn(32, (0, 0.17f), (0.012f, 0.165f), (0.012f, 0));
            At(k, Blue, c, Y).Turn(40, (0, 0.62f), (0.022f, 0.62f), (0.024f, 0.618f), (0.024f, 0.19f));
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4;
                k(Blue, c, Out(a), Y, Ahead(a)).Plate(new[] { V2(0.19f, 0.022f), V2(0.56f, 0.022f), V2(0.56f, 0.05f), V2(0.24f, 0.34f), V2(0.19f, 0.34f) }, -0.007f, 0.007f, 0.001f, 1);
                if (Mold.Rough) continue;
                Vector3 b = c + Out(a + 0.39f) * 0.54f + Y * 0.024f;
                At(k, Steel, b, Y).Turn(18, (0, 0.021f), (0.004f, 0.021f), (0.004f, 0));
                At(k, Bolt, b, Y).Nut(0.004f, 0.03f, 0.016f, a);
                At(k, Steel, b, Y).Thread(0.016f, 0.045f, 0.009f);
            }
            for (int l = 0; l < levels - 1; l++)
            {
                float y = l * Level + 1.95f;
                foreach (int s in Sides) At(k, Blue, c + Y * (y + s * 0.0095f), Y).Turn(40, (-0.009f, 0.19f), (-0.009f, 0.255f), (0.009f, 0.255f), (0.009f, 0.19f));
                if (!Mold.Rough) for (int i = 0; i < 12; i++) At(k, Bolt, c + Out(i * Mathf.PI / 6) * 0.23f + Y * (y + 0.0185f), Y).Bolt(0.02f, i);
            }

            // Calhas: a alma de cada lado com a aba de baixo e a fita de deslize por baixo das lâminas.
            Bar(Rail1, a0, a1, Flat(-Wide - 0.021f, -Wide - 0.009f, -0.15f, 0.03f));
            if (!Mold.Rough) Bar(Rail1, a0, a1, Flat(-Wide - 0.042f, -Wide - 0.021f, -0.15f, -0.142f));
            if (!Mold.Rough) foreach (float r in new[] { -0.27f, 0.27f }) Bar(Black, a0, a1, Flat(r - 0.02f, r + 0.02f, -0.045f, -0.018f), 0);
            // Mais aberto do que os 52 graus de hoje, em que a guarda apanhava as peças largas à saída.
            const float gap = 58 * Deg;
            for (int n = 0; n < levels; n++)
            {
                float m = n * 4 * Mathf.PI;
                bool enters = n < levels - 1, exits = n > 0;
                float from = enters ? m - gap : m, to = exits ? m + gap : m;
                // Do lado das entradas e saídas a calha é mais baixa, para a peça passar.
                Bar(Rail1, Mathf.Max(a0, from), Mathf.Min(a1, to), Flat(Wide + 0.009f, Wide + 0.021f, -0.15f, -0.014f));
                if (n == 0 && from > a0) Outer(a0, from);
                float next = n == levels - 1 ? a1 : (n + 1) * 4 * Mathf.PI - (n + 1 < levels - 1 ? gap : 0);
                if (next > to + 0.01f) Outer(to, next);
                float i0 = n == 0 ? a0 : m + 45 * Deg, i1 = n == levels - 1 ? a1 : (n + 1) * 4 * Mathf.PI - 0.05f;
                if (i1 > i0) Guard(i0, i1, -1);
            }
            void Outer(float from, float to)
            {
                Bar(Rail1, from, to, Flat(Wide + 0.009f, Wide + 0.021f, -0.15f, -0.002f));
                Guard(from, to, 1);
            }
            // Varão de aço em postes aparafusados à calha.
            void Guard(float from, float to, int s)
            {
                if (to - from < 0.05f) return;
                Bar(Shine, from, to, Tube(s * (Wide + 0.042f), 0.1125f, 0.0095f), 0);
                int n = Mathf.Max(1, Mathf.RoundToInt((to - from) / 0.42f));
                for (int i = 0; i <= n; i++)
                {
                    float a = Mathf.Lerp(from + 0.012f, to - 0.012f, i / (float)n), r = R + s * (Wide + 0.0315f);
                    Across(Galva, a, r, 0.02f).Plate(Oblong(0.008f, 0.2f, 0.001f, 1), -0.014f, 0.014f, 0.001f, 1);
                    if (Mold.Rough) continue;
                    foreach (float h in new[] { -0.045f, -0.005f }) At(k, Bolt, c + Out(a) * (r + s * 0.004f) + Y * (H(a) + h), Out(a) * s).Bolt(0.012f, a);
                }
            }
            if (!Mold.Rough) Bar(Rail1, a0, a1, Flat(Wide + 0.021f, Wide + 0.042f, -0.15f, -0.142f));

            // Travessas entre as calhas e, a cada oitavo de volta, um braço que sai da coluna.
            if (!Mold.Rough) for (float a = a0 + 3 * Deg; a < a1; a += 22.5f * Deg) Across(Galva, a, R, -0.056f).Plate(Mold.Rect(Wide * 2 + 0.018f, 0.022f, 0), -0.012f, 0.012f);
            int arm = 0;
            for (float a = a0 + 8 * Deg; a < a1; a += 45 * Deg, arm++)
            {
                k(Blue, c + Y * H(a), Out(a), Y, Ahead(a)).Plate(new[] { V2(0.19f, -0.29f), V2(0.86f, -0.225f), V2(1.0f, -0.166f), V2(1.0f, -0.152f), V2(0.19f, -0.152f) }, -0.02f, 0.02f, 0.003f, 1);
                // Por baixo do tapete é uma barra larga e baixa: a volta de baixo leva peças de 76 cm e na descida quase lhe chegam.
                k(Blue, c + Y * H(a), Out(a), Y, Ahead(a)).Plate(new[] { V2(0.98f, -0.166f), V2(1.945f, -0.166f), V2(1.945f, -0.152f), V2(0.98f, -0.152f) }, -0.045f, 0.045f, 0.003f, 1);
                Across(Blue, a, 0.203f, -0.22f).Plate(Oblong(0.02f, 0.24f, 0.003f, 1), -0.065f, 0.065f, 0.003f, 1);
                if (Mold.Rough) continue;
                foreach (int s in Sides) foreach (float h in new[] { -0.31f, -0.13f }) At(k, Bolt, c + Out(a) * 0.213f + Ahead(a) * (s * 0.045f) + Y * (H(a) + h), Out(a)).Bolt(0.02f, a + h);
                foreach (int s in Sides) At(k, Bolt, c + Out(a) * (R + s * (Wide + 0.03f)) + Y * (H(a) - 0.142f), Y).Bolt(0.014f, a);
            }

            // As caixas das pontas, onde o tapete dá a volta, com cortina de borracha à boca.
            foreach (int e in Sides)
            {
                float from = e < 0 ? -Tail : a1, to = e < 0 ? a0 : Last(levels) + Tail, mouth = e < 0 ? a0 : a1, end = e < 0 ? from : to;
                foreach (int s in Sides) Bar(Rail1, from, to, s < 0 ? Flat(-Wide - 0.03f, -Wide - 0.022f, -0.134f, 0.11f) : Flat(Wide + 0.022f, Wide + 0.03f, -0.134f, 0.11f));
                Bar(Rail1, from, to, Flat(-Wide - 0.03f, Wide + 0.03f, 0.108f, 0.114f));
                Bar(Rail1, from, to, Flat(-Wide - 0.03f, Wide + 0.03f, -0.138f, -0.133f));
                Across(Rail1, end, R, -0.0125f).Plate(Mold.Rect(Wide * 2 + 0.06f, 0.25f, 0), -0.003f, 0.003f);
                for (int i = 0; i < (Mold.Rough ? 1 : 9); i++)
                {
                    float w = (Wide * 2 + 0.04f) / (Mold.Rough ? 1 : 9);
                    Across(Rubber, mouth, R - Wide - 0.02f + (i + 0.5f) * w, 0.056f).Plate(Mold.Rect(w - 0.002f, 0.1f, 0), -0.0015f - i % 2 * 0.002f, 0.0015f - i % 2 * 0.002f);
                }
                Across(Black, mouth, R, -0.066f).Plate(Mold.Rect(Wide * 2 + 0.04f, 0.09f, 0), -0.002f, 0.002f);
                // Etiqueta de perigo no lado de fora e a chumaceira do tambor.
                Vector3 side = c + Out((from + to) / 2) * (R + Wide + 0.0312f) + Y * H((from + to) / 2);
                Label(k, Sign, side + Y * 0.045f, Out((from + to) / 2), 0.07f, 0.07f, Danger);
                float axle = Mathf.Lerp(mouth, end, 0.62f);
                foreach (int s in Sides)
                {
                    Vector3 p = c + Out(axle) * (R + s * (Wide + 0.03f)) + Y * (H(axle) - 0.066f);
                    At(k, "RealMotorGrey", p, Out(axle) * s).Plate(Oblong(0.1f, 0.1f, 0.02f, 4), 0, 0.012f, 0.002f, 0.8f);
                    At(k, "RealMotorGrey", p, Out(axle) * s).Turn(26, (0.012f, 0.038f), (0.026f, 0.034f), (0.026f, 0));
                    Rod(k, Shine, p, p + Out(axle) * (s * 0.034f), 0.015f, 18);
                    foreach (int u in Sides) foreach (int v in Sides) Bolts(k, p + Out(axle) * (s * 0.012f) + Ahead(axle) * (u * 0.038f) + Y * (v * 0.038f), default, 1, Out(axle) * s, 0.011f);
                }
                // O motor puxa sempre pela ponta de cima.
                if (e < 0 != down) continue;
                Vector3 inw = -Out(axle), g = c - inw * (R - Wide - 0.14f) + Y * (H(axle) - 0.066f);
                const string paint = "RealMotorBlue";
                At(k, paint, g, inw).Plate(Oblong(0.18f, 0.19f, 0.034f, 5), -0.08f, 0.08f, 0.011f, 0.7f);
                Label(k, Sign, g + Ahead(axle) * -0.0905f, -Ahead(axle), 0.05f, 0.025f, Plaque);
                Motor(k, paint, "RealGrilleBlue", g + inw * 0.215f, inw, 0.076f, 0.26f, 0);
                Vector3 box = g + inw * 0.2f + Y * 0.1f, post = c + Out(axle) * 0.206f;
                Wire(k, 0.008f, 0.05f, box, box + Y * 0.12f, new Vector3(post.x, box.y + 0.12f, post.z), new Vector3(post.x, box.y - 0.2f, post.z));
            }

            // Quadro elétrico na coluna e a calha dos cabos por ela acima.
            Vector3 q = c + V(0.352f, 0.86f, 0);
            Board(k, q, 0.14f);
            Box(k, Galva, c + V(0.206f, 0.86f, 0), 0.02f, 0.36f, 0.1f, 0.001f, 1);
            Vector3 duct = c + Out(63 * Deg) * 0.207f;
            Box(k, Galva, new Vector3(duct.x, (0.6f + top - 0.1f) / 2, duct.z), 0.03f, top - 0.7f, 0.03f, 0.002f, 1);
            Wire(k, 0.009f, 0.05f, q - Y * 0.23f, q - Y * 0.31f, new Vector3(duct.x, 0.55f, duct.z), new Vector3(duct.x, 0.66f, duct.z));
        }

        // ---------- Níveis ----------

        /// <summary>
        /// Os rolos entre a ponta do tapete e a volta, cada vez mais curtos porque a espiral vem ao encontro deles: ponta esquerda, ponta
        /// direita e distância ao meio, igual à entrada e à saída.
        /// </summary>
        public static List<(float left, float right, float d)> Bridge()
        {
            const float right = 0.42f, clear = R + Wide + 0.06f;
            var r = new List<(float, float, float)>();
            for (int i = 0; i < 14; i++)
            {
                float d = 1.93f - i * 0.1f, left = Mathf.Max(-right, Centre + Mathf.Sqrt(Mathf.Max(0, clear * clear - d * d)));
                if (right - left < 0.07f) break;
                r.Add((left, right, d));
            }
            return r;
        }

        /// <summary>Um desses rolos, com o eixo no zero, ao meio. Roda à volta de X.</summary>
        public static void Roller(On k, float long1)
        {
            float half = long1 / 2 - 0.012f, r = RollerR;
            At(k, "RealRoll", default, X).Turn(26, (-half, 0.011f), (-half, r - 0.003f), (-half + 0.003f, r), (half - 0.003f, r), (half, r - 0.003f), (half, 0.011f));
            Rod(k, Steel, V(-long1 / 2 - 0.002f, 0, 0), V(long1 / 2 + 0.022f, 0, 0), 0.0075f, 10);
        }

        /// <summary>O que cada nível tem: batente, número, guarda da frente e as estruturas dos rolos de entrada e de saída.</summary>
        public static void Floor(On k, int level, int levels, bool down)
        {
            int order = down ? levels - 1 - level : level;
            float y = level * Level;
            Number(k, level, y, -Line - 0.06f);
            if (order < levels - 1) { Gate(k, y, -Line, -Line - 0.06f); Side(k, level, -1); }
            if (order > 0) Side(k, level, 1);
            Rail(k, V(0.56f, y, -Line + 0.1f), V(0.56f, y, Line + 0.06f));
        }

        static void Side(On k, int level, int side)
        {
            float floor = level * Level, y = floor + T;
            void Beam(string m, float x, float from, float to, Vector2[] o, float worn = 0.6f)
            {
                var path = new List<(Vector3, Vector3, Vector3)>();
                int n = Mold.Rough ? 3 : 10;
                for (int i = 0; i <= n; i++) { float z = side * Mathf.Lerp(from, to, i / (float)n); path.Add((V(x, y, z), X, Y)); }
                Along(k(m, default, X, Y, Z), o, path, true, worn);
            }
            Beam(Rail1, 0.45f, 1.985f, 0.3f, Flat(-0.006f, 0.006f, -0.15f, 0.03f));
            Beam(Rail1, 0.45f, 1.985f, 0.3f, Flat(0.006f, 0.026f, -0.15f, -0.142f));
            Beam(Rail1, -0.45f, 1.985f, 1.68f, Flat(-0.006f, 0.006f, -0.15f, 0.03f));
            Beam(Shine, 0.45f, 1.95f, 0.35f, Tube(0, 0.1125f, 0.0115f), 0);
            foreach (float d in new[] { 1.9f, 1.4f, 0.9f, 0.4f })
            {
                Vector3 p = V(0.46f, y + 0.02f, side * d);
                Box(k, Galva, p, 0.008f, 0.2f, 0.028f, 0.001f, 1);
                Bolts(k, p + V(0.004f, -0.045f, 0), p + V(0.004f, -0.005f, 0), 2, X, 0.012f);
            }
            // Barra curva onde se apoiam as pontas de dentro dos rolos, encostada à volta.
            const float r = R + Wide + 0.048f;
            var arc = new List<(Vector3, Vector3, Vector3)>();
            float a0 = Mathf.Asin(0.35f / r), a1 = Mathf.Asin(1.7f / r);
            for (int i = 0; i <= (Mold.Rough ? 4 : 12); i++)
            {
                float a = side * Mathf.Lerp(a0, a1, i / (Mold.Rough ? 4f : 12f));
                Vector3 p = V(Centre, y, 0) + Out(a) * r;
                arc.Add((p, Out(a), Y));
            }
            Along(k(Rail1, default, X, Y, Z), Flat(-0.004f, 0.004f, -0.1f, -0.012f), arc, true, 0.6f);
            if (!Mold.Rough) foreach (var (_, _, d) in Bridge()) At(k, Bolt, V(0.456f, y - RollerR, side * d), X).Bolt(0.015f, d);
            // Travessa entre as duas calhas e cavalete no piso; por cima do poço, prende-se à borda da laje.
            Box(k, Rail1, V(0, y - 0.13f, side * 1.8f), 0.888f, 0.04f, 0.03f, 0.003f, 1);
            foreach (int x in Sides)
            {
                Box(k, Rail1, V(x * 0.43f, floor + (T - 0.14f) / 2, side * 1.955f), 0.04f, T - 0.14f, 0.04f, 0.003f, 1);
                if (level == 0) { Box(k, Rail1, V(x * 0.43f, 0.005f, side * 1.955f), 0.1f, 0.01f, 0.08f, 0.002f, 1); foreach (int e in Sides) Bolts(k, V(x * 0.43f + e * 0.036f, 0.01f, side * 1.955f), default, 1, Y, 0.013f); }
                else { Box(k, Steel, V(x * 0.43f, floor - 0.05f, side * 1.99f), 0.1f, 0.12f, 0.012f, 0.001f, 1); foreach (int e in Sides) Bolts(k, V(x * 0.43f + e * 0.036f, floor - 0.05f, side * 1.984f), default, 1, Z * -side, 0.013f); }
            }
            if (level > 0) Box(k, Rail1, V(0, floor - 0.03f, side * 1.955f), 0.9f, 0.05f, 0.04f, 0.003f, 1);
        }

        // ---------- Braço que desvia ----------

        /// <summary>O eixo do braço com o atuador por baixo, preso à calha de dentro. A origem é a altura do tapete.</summary>
        public static void Hinge(On k)
        {
            Rod(k, Shine, Y * -0.16f, Y * 0.19f, 0.016f, 20);
            At(k, "RealMotorGrey", Y * 0.145f, Y).Turn(24, (0, 0.034f), (0.03f, 0.034f), (0.034f, 0.03f), (0.034f, 0));
            Box(k, Galva, V(-0.012f, -0.1f, 0), 0.07f, 0.012f, 0.09f, 0.002f, 1);
            At(k, Alu, Y * -0.17f, Y).Turn(28, (-0.08f, 0), (-0.08f, 0.036f), (-0.076f, 0.04f), (-0.004f, 0.04f), (0, 0.036f), (0, 0));
            At(k, Black, Y * -0.21f, Y).Turn(28, (-0.012f, 0.0405f), (0.012f, 0.0405f));
            if (Mold.Rough) return;
            foreach (int s in Sides)
            {
                At(k, Black, V(-0.04f, -0.21f + s * 0.024f, 0), -X).Turn(12, (0, 0.0065f), (0.012f, 0.0065f), (0.013f, 0.005f), (0.02f, 0.005f));
                k("RealAir", default, X, Y, Z).Pipe(0.0032f, 0.03f, V(-0.056f, -0.21f + s * 0.024f, 0), V(-0.1f, -0.21f + s * 0.024f, 0), V(-0.12f, -0.21f + s * 0.012f, -0.1f), V(-0.14f, -0.24f + s * 0.006f, -0.3f));
            }
        }

        /// <summary>A pá amarela, que roda à volta do eixo: a direito desvia, encolhida (ArmRest graus) encosta à guarda de dentro.</summary>
        public static void Paddle(On k)
        {
            At(k, Yellow, Y * 0.03f, Y).Turn(28, (0, 0.017f), (0, 0.032f), (0.11f, 0.032f), (0.11f, 0.017f));
            k(Yellow, V(0.004f, 0.085f, 0), Z, Y, -X).Plate(Mold.Round(4, (0, -0.05f, 0), (ArmLength, -0.032f, 0.02f), (ArmLength, 0.05f, 0.03f), (0, 0.05f, 0)), -0.006f, 0.006f, 0.002f, 1);
            k("RealPaintWhite", V(0.0145f, 0.085f, ArmLength / 2 + 0.02f), Z, Y, -X).Plate(Oblong(ArmLength - 0.07f, 0.062f, 0.012f, 3), -0.0045f, 0.0045f, 0.0015f, 0.5f);
            Bolts(k, V(0.019f, 0.085f, 0.1f), V(0.019f, 0.085f, ArmLength - 0.08f), 6, X, 0.01f);
            foreach (int s in Sides) Box(k, Yellow, V(-0.007f, 0.085f + s * 0.036f, ArmLength * 0.42f), 0.014f, 0.006f, ArmLength * 0.76f, 0.001f, 1);
        }
    }

    /// <summary>
    /// O tapete de lâminas a andar. Todo ele roda em volta da coluna até uma lâmina e volta ao princípio; como a subida não é igual em toda
    /// a volta, só a altura dos pontos é que se acerta. É para ao perto: ao longe o corpo da máquina já traz o tapete parado.
    /// </summary>
    public sealed class RealSlats
    {
        readonly List<(Mesh mesh, Vector3[] v, float[] y, float[] rise, Transform t, bool back)> parts = new List<(Mesh, Vector3[], float[], float[], Transform, bool)>();
        public readonly GameObject go;
        public int Triangles { get; }
        float last = float.NaN;
        public IEnumerable<Mesh> Meshes { get { foreach (var p in parts) yield return p.mesh; } }

        public RealSlats(Transform parent, int levels, bool down)
        {
            go = new GameObject("Lâminas");
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            for (int i = 0; i < 3; i++)
            {
                var m = new Mold();
                var rise = new List<float>();
                if (i == 1) RealCoil.Grips(m, levels, down, rise);
                else RealCoil.Slats(m, levels, down, i == 2, rise);
                var mesh = m.Mesh("Lâminas");
                mesh.MarkDynamic();
                var v = mesh.vertices;
                var t = Kit.Show("Lâminas", go.transform, mesh, Mats.Sample(i == 1 ? RealFit.Rubber : RealFit.Dark)).transform;
                t.localPosition = new Vector3(RealCoil.Centre, 0, 0);
                parts.Add((mesh, v, System.Array.ConvertAll(v, p => p.y), rise.ToArray(), t, i == 2));
                Triangles += (int)mesh.GetIndexCount(0) / 3;
            }
        }

        /// <summary>moved é o caminho que o tapete já andou, em metros.</summary>
        public void Set(float moved)
        {
            float part = Mathf.Repeat(moved / RealCoil.Pitch, 1);
            if (part == last) return;
            last = part;
            foreach (var (mesh, v, y, rise, t, back) in parts)
            {
                float f = back ? 1 - part : part;
                for (int i = 0; i < v.Length; i++) v[i].y = y[i] + rise[i] * f;
                mesh.SetVertices(v, 0, v.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds | UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices);
                t.localRotation = Quaternion.Euler(0, -f * RealCoil.Pitch / RealCoil.R * Mathf.Rad2Deg, 0);
            }
        }
    }
}
