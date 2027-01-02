using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;
using static Factory.RealLift;

namespace Factory
{
    /// <summary>
    /// O grampo de fixação de passagem: para a mesa do braço onde a peça atravessa em cima do tapete, ao comprido de Z.
    /// São dois lados iguais, um de cada lado da mesa. Cada um tem uma consola aparafusada ao lado da mesa e um mordente
    /// ao comprido de Z, que uma tesoura de duas voltas empurra para o meio. Aberto, fica tudo fora de |x| menor que Open.
    /// Aqui está o lado +X, com a origem ao meio da mesa, à altura do tapete; o outro lado é o mesmo rodado meia volta.
    /// </summary>
    public static class RealClamp
    {
        const string Gun = "RealGunmetal", Metal = "RealSteel", Blue = "RealPlasticBlue";
        static void Hose(On k, string m, float r, float bend, params Vector3[] p) { if (!Mold.Rough) k(m, default, X, Y, Z).Pipe(r, bend, p); }

        /// <summary>
        /// Rail é o x da calha onde correm os patins; Low a altura do cimo dela. LinkLong é o comprimento de cada barra da tesoura.
        /// O mordente toca na peça JawBack antes dos pernos da tesoura. Open é onde fica a face do mordente aberto.
        /// </summary>
        public const float Rail = 0.455f, Low = 0.034f, LinkLong = 0.2f, JawBack = 0.035f, Open = 0.364f, Shut = 0.058f;
        public const float JawLong = 0.26f, JawHigh = 0.1f, Axis = Low + 0.016f, CylEnd = -0.154f, Under = 0.024f, Over = 0.034f;

        /// <summary>O ângulo da tesoura (em radianos, a contar de fechada ao comprido de Z) para a face do mordente ficar em face.</summary>
        public static float Angle(float face) => Mathf.Asin(Mathf.Clamp01((Rail - JawBack - face) / (2 * LinkLong)));

        /// <summary>O que não mexe: a consola, a calha, o cilindro de ar e as mangueiras.</summary>
        public static void Side(On k)
        {
            Box(k, Gun, V(0.437f, -0.045f, 0), 0.024f, 0.13f, 0.5f, 0.004f, 1);
            Box(k, Gun, V(0.445f, 0.014f, 0), 0.09f, 0.016f, 0.56f, 0.003f, 1);
            Bolts(k, V(0.449f, -0.075f, -0.2f), V(0.449f, -0.075f, 0.2f), 4, X, 0.016f);
            foreach (int e in Sides) k(Gun, V(0.449f, 0.006f, e * 0.23f), Z, Y, X).Plate(new[] { new Vector2(0, 0), new Vector2(0.04f, 0), new Vector2(0, -0.09f) }, -0.004f, 0.004f, 0.001f, 1);
            Box(k, Black, V(Rail, Low - 0.006f, 0), 0.034f, 0.012f, 0.27f, 0.002f, 0.5f);
            // O cilindro que puxa os patins, com as tampas pretas e as ligações do ar.
            Box(k, Alu, V(Rail, Axis, -0.215f), 0.045f, 0.045f, 0.11f, 0.005f, 1);
            foreach (int a in Sides) Box(k, Black, V(Rail, Axis, -0.215f + a * 0.061f), 0.05f, 0.05f, 0.012f, 0.005f, 0.5f);
            foreach (int a in Sides)
            {
                float z = -0.215f + a * 0.03f;
                At(k, "RealBrass", V(Rail, Axis + 0.0225f, z), Y).Turn(8, (0, 0.006f), (0.012f, 0.006f), (0.014f, 0.004f));
                Hose(k, Blue, 0.004f, 0.025f, V(Rail, Axis + 0.034f, z), V(Rail, Axis + 0.07f, z - 0.01f), V(Rail + a * 0.008f, Axis + 0.06f, -0.31f), V(0.463f + a * 0.008f, -0.1f, -0.315f));
            }
        }

        /// <summary>Um patim da calha, com o perno onde a tesoura prende: a origem é o cimo da calha.</summary>
        public static void Slider(On k)
        {
            Box(k, Gun, V(0, 0.008f, 0), 0.04f, 0.016f, 0.04f, 0.003f, 1);
            Rod(k, Shine, V(0, 0.016f, 0), V(0, Over + 0.008f, 0), 0.006f, 10);
        }

        /// <summary>Uma barra da tesoura, ao comprido de Z, com a origem ao meio e os pernos das pontas e do meio.</summary>
        public static void Link(On k)
        {
            Box(k, Alu, default, 0.022f, 0.008f, LinkLong + 0.022f, 0.002f, 1);
            foreach (float z in new[] { -LinkLong / 2, 0, LinkLong / 2 }) At(k, Bolt, V(0, 0.004f, z), Y).Nut(0, 0.013f, 0.005f);
        }

        /// <summary>A haste do cilindro: um metro ao comprido de Z, para esticar até ao patim.</summary>
        public static void Stem(On k) => Rod(k, Shine, default, Z, 0.006f, 10);

        /// <summary>O mordente, com a origem na face que toca na peça, à altura do tapete: a peça fica para -X.</summary>
        public static void Jaw(On k)
        {
            Box(k, Rubber, V(0.003f, 0.012f + JawHigh / 2, 0), 0.006f, JawHigh, JawLong, 0.001f, 0.5f);
            Box(k, Alu, V(0.012f, 0.012f + JawHigh / 2, 0), 0.012f, JawHigh, JawLong, 0.002f, 1);
            Box(k, Gun, V(JawBack, Low + 0.006f, 0), 0.034f, 0.03f, JawLong, 0.004f, 1);
            // A calha onde correm as pontas da tesoura.
            Box(k, Black, V(JawBack, Low + 0.0225f, 0), 0.02f, 0.003f, JawLong - 0.03f, 0.001f, 0.5f);
            foreach (int e in Sides)
            {
                Box(k, Gun, V(0.03f, 0.075f, e * 0.1f), 0.024f, 0.05f, 0.012f, 0.002f, 1);
            }
        }

        // ---------- A versão corrigida ----------
        //
        // Na de cima, o cilindro puxa uma só das duas pontas da tesoura e nada obriga a outra a acompanhar. Aqui as duas pontas
        // levam uma cremalheira e há uma roda dentada entre elas: andam sempre o mesmo, em sentidos contrários, e a tesoura fica
        // ao meio. Do lado da peça, uma régua com rasgo presa ao mordente corre no perno do cruzamento e não o deixa fugir.
        // Assenta na calha da mesa do braço do jogo (RealSaw.Table), que com o grampo fica sem a régua de encosto.

        /// <summary>A roda dentada: raio a meio dos dentes e quantos são. Bore é a altura do eixo do cilindro; GuideY a da régua com rasgo.</summary>
        public const float PinionR = 0.012f, Bore = 0.046f, GuideY = 0.083f, SlotFrom = JawBack + 0.007f, SlotTo = JawBack + 0.095f, GuidePinR = 0.004f, JawRail = 0.052f;
        public const int Teeth = 16;
        const float RackStep = 2 * Mathf.PI * PinionR / Teeth;
        /// <summary>A que distância do meio estão as pontas da tesoura, ao comprido de Z, com a face do mordente em face.</summary>
        public static float Half(float face) => LinkLong / 2 * Mathf.Cos(Angle(face));
        /// <summary>Quanto rodou a roda dentada, em graus, desde o mordente aberto.</summary>
        public static float PinionTurn(float face) => (Half(Open) - Half(face)) / PinionR * Mathf.Rad2Deg;
        /// <summary>O x do cruzamento das barras do lado da peça, onde anda o perno-guia.</summary>
        public static float Crossing(float face) => Rail - 3 * LinkLong / 2 * Mathf.Sin(Angle(face));

        /// <summary>Tubo ou fio fino como o Pipe, com menos lados: com 4 mm de grossura não se distinguem a mais de um palmo.</summary>
        static void Slim(On k, string m, float r, float bend, params Vector3[] p)
        {
            if (Mold.Rough) return;
            const int sides = 8, steps = 5;
            var line = new System.Collections.Generic.List<(Vector3 at, Vector3 dir)>();
            for (int i = 0; i < p.Length; i++)
            {
                Vector3 u = i > 0 ? (p[i] - p[i - 1]).normalized : (p[1] - p[0]).normalized, w = i + 1 < p.Length ? (p[i + 1] - p[i]).normalized : u;
                float turn = Vector3.Angle(u, w) * Mathf.Deg2Rad;
                if (turn < 0.01f) { line.Add((p[i], u)); continue; }
                Vector3 from = p[i] - u * (bend * Mathf.Tan(turn / 2)), inner = (w - u * Vector3.Dot(u, w)).normalized;
                for (int j = 0; j <= steps; j++)
                {
                    float t = turn * j / steps, cs = Mathf.Cos(t), sn = Mathf.Sin(t);
                    line.Add((from + inner * (bend * (1 - cs)) + u * (bend * sn), u * cs + inner * sn));
                }
            }
            var q = k(m, default, X, Y, Z);
            Vector3 side = Vector3.Cross(line[0].dir, Mathf.Abs(line[0].dir.y) > 0.8f ? Vector3.right : Vector3.up).normalized;
            float along = 0;
            for (int i = 0; i < line.Count; i++)
            {
                var (at, dir) = line[i];
                if (i > 0) along += (at - line[i - 1].at).magnitude;
                side = (side - dir * Vector3.Dot(side, dir)).normalized;
                Vector3 up = Vector3.Cross(dir, side);
                for (int j = 0; j <= sides; j++)
                {
                    float t = j * Mathf.PI * 2 / sides;
                    Vector3 d = side * Mathf.Cos(t) + up * Mathf.Sin(t);
                    int x = q.Put(at + d * r, d, new Vector2(t * r, along));
                    if (i > 0 && j > 0) q.Quad(x - sides - 2, x - sides - 1, x, x - 1);
                }
            }
        }

        /// <summary>O que não mexe: a chapa aparafusada à calha da mesa, a calha dos patins, o cilindro e a válvula.</summary>
        public static void Bracket(On k)
        {
            Box(k, Gun, V(0.439f, 0.014f, -0.03f), 0.074f, 0.016f, 0.62f, 0.003f, 1);
            foreach (float z in new[] { -0.27f, 0, 0.24f })
            {
                // Calços até à aba da calha da mesa, apertados por baixo.
                Box(k, Gun, V(0.446f, 0.0005f, z), 0.03f, 0.012f, 0.05f, 0.002f, 1);
                if (!Mold.Rough) At(k, Bolt, V(0.446f, -0.0105f, z), -Y).Turn(9, (0, 0.0117f), (0.003f, 0.0108f), (0.003f, 0)).Nut(0.003f, 0.015f, 0.0075f);
            }
            Box(k, Black, V(Rail, Low - 0.006f, 0), 0.034f, 0.012f, 0.27f, 0.002f, 0.5f);
            // O cilindro, assente nas tampas.
            Box(k, Alu, V(Rail, Bore, -0.215f), 0.044f, 0.044f, 0.11f, 0.005f, 1);
            foreach (int a in Sides) Box(k, Black, V(Rail, 0.047f, -0.215f + a * 0.061f), 0.05f, 0.05f, 0.012f, 0.004f, 0.5f);
            // A válvula, com a bobina preta: dois tubos para o cilindro, e a entrada do ar do lado de fora.
            Box(k, Alu, V(0.452f, 0.044f, -0.316f), 0.04f, 0.044f, 0.044f, 0.003f, 1);
            Box(k, Black, V(0.452f, 0.042f, -0.35f), 0.032f, 0.034f, 0.026f, 0.004f, 0.5f);
            Box(k, "RealBrass", V(0.479f, 0.044f, -0.316f), 0.015f, 0.012f, 0.012f, 0.002f, 0.5f);
            float top = Bore + 0.022f;
            for (int i = 0; i < 2; i++)
            {
                float z = i == 0 ? -0.245f : -0.185f, to = i == 0 ? -0.307f : -0.326f, high = i == 0 ? 0.1f : 0.118f;
                foreach (float at in new[] { z, to }) At(k, "RealBrass", V(0.452f, at == z ? top : 0.066f, at), Y).Turn(8, (0, 0.006f), (0.01f, 0.006f), (0.012f, 0.004f));
                Slim(k, Blue, 0.004f, 0.018f, V(0.452f, top + 0.01f, z), V(0.452f, high, z), V(0.452f, high, to), V(0.452f, 0.076f, to));
            }
        }

        /// <summary>
        /// O ar e o fio da válvula dos dois lados, no espaço da mesa inteira e não de um lado: descem por fora da calha, seguem a
        /// travessa da mesa e entram debaixo da tampa dos cabos, entre a mesa e o pé do braço.
        /// </summary>
        public static void Supply(On k)
        {
            Slim(k, Blue, 0.004f, 0.03f, V(0.486f, 0.046f, -0.316f), V(0.486f, -0.232f, -0.34f), V(-0.44f, -0.232f, -0.34f), V(-0.54f, -0.18f, -0.33f));
            Slim(k, "RealHose", 0.003f, 0.02f, V(0.468f, 0.046f, -0.35f), V(0.482f, 0.046f, -0.35f), V(0.482f, -0.233f, -0.35f), V(-0.44f, -0.233f, -0.35f), V(-0.54f, -0.18f, -0.34f));
            Slim(k, Blue, 0.004f, 0.03f, V(-0.486f, 0.046f, 0.316f), V(-0.486f, -0.19f, 0.33f), V(-0.54f, -0.18f, 0.33f));
            Slim(k, "RealHose", 0.003f, 0.02f, V(-0.468f, 0.046f, 0.35f), V(-0.482f, 0.046f, 0.35f), V(-0.482f, -0.19f, 0.342f), V(-0.54f, -0.18f, 0.34f));
            if (!Mold.Rough) foreach (float x in new[] { 0.3f, 0, -0.3f }) Box(k, Black, V(x, -0.231f, -0.358f), 0.014f, 0.014f, 0.05f, 0.002f, 0.5f);
        }

        /// <summary>
        /// Uma ponta da tesoura na calha, com a cremalheira: a origem é o cimo da calha. Esta é a de +Z; a outra é a mesma, rodada
        /// meia volta. A cremalheira passa ao lado da roda dentada e da outra ponta sem lhes bater.
        /// </summary>
        public static void Carrier(On k)
        {
            Box(k, Gun, V(0, 0.008f, 0), 0.019f, 0.016f, 0.04f, 0.002f, 1);
            Box(k, Gun, V(0.0145f, 0.007f, 0.002f), 0.011f, 0.01f, 0.032f, 0.0015f, 1);
            Rod(k, Shine, V(0, 0.016f, 0), V(0, Over + 0.008f, 0), 0.006f, 8);
            Box(k, Metal, V(0.0168f, 0.007f, -0.05f), 0.0058f, 0.01f, 0.136f, 0.001f, 0.5f);
            if (Mold.Rough) return;
            // Com o mordente aberto há um dente da cremalheira mesmo a meio, onde a roda tem um intervalo.
            float open = Half(Open);
            for (int i = -9; i < 20; i++)
            {
                float z = i * RackStep - open;
                if (z > -0.116f && z < -0.022f) Tooth(k, 0.0106f, 0.014f, 0.002f, 0.012f, z, RackStep * 0.225f);
            }
        }

        /// <summary>Um dente da cremalheira: a frente, o cimo e os dois lados. Por trás está a régua e por baixo a calha.</summary>
        static void Tooth(On k, float x0, float x1, float y0, float y1, float z, float half)
        {
            var q = k(Metal, default, X, Y, Z);
            void Face(Vector3 n, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = q.Put(a, n, new Vector2(a.z, a.y));
                q.Put(b, n, new Vector2(b.z, b.y)); q.Put(c, n, new Vector2(c.z, c.y)); q.Put(d, n, new Vector2(d.z, d.y));
                q.Quad(i, i + 1, i + 2, i + 3);
            }
            float e = z - half, f = z + half;
            Face(-X, V(x0, y0, e), V(x0, y1, e), V(x0, y1, f), V(x0, y0, f));
            Face(Y, V(x0, y1, e), V(x1, y1, e), V(x1, y1, f), V(x0, y1, f));
            Face(-Z, V(x0, y0, e), V(x1, y0, e), V(x1, y1, e), V(x0, y1, e));
            Face(Z, V(x0, y0, f), V(x1, y0, f), V(x1, y1, f), V(x0, y1, f));
        }

        /// <summary>A roda dentada, com a origem no cimo da calha, ao meio: roda em Y.</summary>
        public static void Pinion(On k)
        {
            var o = new System.Collections.Generic.List<Vector2>();
            void P(float turn, float r) => o.Add(new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * r);
            if (Mold.Rough) for (int i = 0; i < 8; i++) P(i * Mathf.PI / 4, PinionR);
            else for (int i = 0; i < Teeth; i++)
            {
                float mid = (i + 0.5f) * 2 * Mathf.PI / Teeth, step = 2 * Mathf.PI / Teeth;
                P(mid - step * 0.29f, PinionR - 0.0019f); P(mid - step * 0.14f, PinionR + 0.0014f); P(mid + step * 0.14f, PinionR + 0.0014f); P(mid + step * 0.29f, PinionR - 0.0019f);
            }
            At(k, Metal, default, Y).Plate(o.ToArray(), 0.001f, 0.0125f, 0, 1);
            At(k, Bolt, V(0, 0.0125f, 0), Y).Nut(0, 0.01f, 0.004f);
        }

        /// <summary>A sapata que leva uma ponta da tesoura na calha do mordente: a origem é o cimo dessa calha (JawRail).</summary>
        public static void Shoe(On k)
        {
            Box(k, Gun, V(0, 0.001f, 0), 0.016f, 0.006f, 0.026f, 0.001f, 1);
            Rod(k, Shine, V(0, 0.002f, 0), V(0, Low + Over + 0.008f - JawRail, 0), 0.006f, 8);
        }

        /// <summary>O perno-guia, no cruzamento das barras do lado da peça: passa no rasgo da régua e a cabeça segura-a por cima.</summary>
        public static void GuidePin(On k)
        {
            Rod(k, Shine, V(0, Low + Under, 0), V(0, GuideY + 0.005f, 0), GuidePinR, 8);
            At(k, Bolt, V(0, GuideY + 0.0035f, 0), Y).Turn(10, (0, 0.0095f), (0.002f, 0.0095f), (0.002f, 0.006f), (0.006f, 0.006f), (0.006f, 0));
        }

        /// <summary>O mordente corrigido, com a régua com rasgo e duas esferas por baixo, que lhe levam o peso em cima da tela.</summary>
        public static void JawGuided(On k)
        {
            Box(k, Rubber, V(0.003f, 0.012f + JawHigh / 2, 0), 0.006f, JawHigh, JawLong, 0.001f, 0.5f);
            Box(k, Alu, V(0.012f, 0.012f + JawHigh / 2, 0), 0.012f, JawHigh, JawLong, 0.002f, 1);
            Box(k, Gun, V(JawBack, 0.037f, 0), 0.034f, 0.024f, JawLong, 0.004f, 1);
            Box(k, Black, V(JawBack, 0.0505f, 0), 0.022f, 0.003f, JawLong - 0.02f, 0.001f, 0.5f);
            foreach (int e in Sides)
            {
                Box(k, Gun, V(0.028f, 0.078f, e * 0.122f), 0.022f, 0.058f, 0.01f, 0.002f, 1);
                Box(k, Alu, V((0.016f + SlotTo + 0.006f) / 2, GuideY, e * 0.0095f), SlotTo + 0.006f - 0.016f, 0.006f, 0.01f, 0.001f, 1);
                Rod(k, Black, V(0.011f, 0.003f, e * 0.11f), V(0.011f, 0.0125f, e * 0.11f), 0.0085f, 9);
                if (!Mold.Rough) At(k, Shine, V(0.011f, 0.003f, e * 0.11f), Y).Turn(8, (-0.006f, 0), (-0.0042f, 0.0043f), (0, 0.006f));
            }
            Box(k, Alu, V(SlotTo + 0.003f, GuideY, 0), 0.006f, 0.006f, 0.029f, 0.001f, 1);
            Box(k, Gun, V(0.024f, 0.092f, 0), 0.013f, 0.014f, 0.04f, 0.002f, 1);
        }
    }
}
