using UnityEngine;
using Link = Factory.RealSaw.Link;
using static Factory.RealPrep;

namespace Factory
{
    /// <summary>
    /// As duas pontas do braço para vidro, e a mesa de cada uma, só na zona de testes.
    /// <list type="bullet">
    /// <item>Jato de água: válvula com cilindro de ar, cabeça de mistura com a entrada da areia de lado, porca e tubo de
    /// foco fino. Corta sem encostar, a 3 mm do vidro. A mesa é um tanque com grelha de lâminas de aço em cima, com água em
    /// baixo a apanhar o jato; a bomba fica do lado de lá. A areia vem de um funil pequeno preso à torre do robô.</item>
    /// <item>Broca de diamante: motor, junta rotativa da água com a torneira e o bico articulado, e a coroa oca com a borda de
    /// diamante. A mesa é um tabuleiro com tapete de borracha e rebordo, com o depósito da água e a bomba por baixo.</item>
    /// </list>
    /// As pontas estão no espaço da flange do punho: penduram para -Y. As mesas no espaço da máquina: o robô fica em x = -1,
    /// a mesa na célula de x = 0, e tudo cabe em 2 × 1 células (x de -1,5 a 0,5 e z de -0,5 a 0,5).
    /// </summary>
    internal static class RealGlass
    {
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        const string Body = "RealFrame", Yel = "RealYellow", Steel = "RealSteel", Galva = "RealGalva", Black = "RealBlack", Bolt = "RealBolt",
            Cab = "RealCabinet", Red = "RealRed", Green = "RealPaintGreen", White = "RealPaintWhite", Pane = "RealPane", Hose = "RealHose",
            Rubber = "RealRubber", Carbide = "RealBitDark", Ground = "RealBitGround", Diamond = "RealSand", Brass = "RealBrass", Inox = "RealInox",
            Orange = "RealPaintOrange", Blue = "RealAir";

        /// <summary>Jato: da flange à ponta do tubo de foco, e a folga até ao vidro.</summary>
        public const float JetLen = 0.262f, Standoff = 0.003f;
        /// <summary>Broca: da flange à borda de diamante. O comprimento é o mesmo em todos os diâmetros.</summary>
        public const float CoreLen = 0.36f, Arbor = 0.2f, CupTop = 0.236f;
        /// <summary>Cima das lâminas do jato e do tapete da broca; grossura do vidro.</summary>
        public const float Slats = BeltPath.Top, Mat = BeltPath.Top, Sheet = 0.01f;

        // ---------- A flange comum ----------

        /// <summary>Disco de aperto à flange, com parafusos, e o bloco onde entra a linha grossa do braço (em x = 0,077), com a ponta dela.</summary>
        static void Adapter(Link k, string port, string fitting)
        {
            Lathe(k, Steel, Vector3.zero, -Y, 32, (0, 0), (0, 0.05f), (0.002f, 0.052f), (0.016f, 0.052f), (0.018f, 0.05f), (0.018f, 0));
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3 + 0.3f;
                k.On(Bolt, new Vector3(Mathf.Cos(a) * 0.04f, -0.018f, Mathf.Sin(a) * 0.04f), X, Z, -Y).Bolt(0.01f, i);
            }
            Box(k, port, new Vector3(0.072f, -0.016f, 0), 0.04f, 0.03f, 0.034f, 0.003f);
            Lathe(k, fitting, new Vector3(0.077f, -0.001f, 0), Y, fitting == Brass ? 6 : 16, (0, 0), (0, 0.012f), (0.008f, 0.012f), (0.008f, 0));
        }

        // ---------- Jato de água ----------

        /// <summary>Onde acabam, no espaço da flange, o tubo de ar da válvula e a mangueira da areia.</summary>
        public static readonly Vector3 AirIn = new Vector3(-0.043f, -0.036f, 0), SandIn = new Vector3(0, -0.121f, 0.051f);

        /// <summary>
        /// Cabeça do jato, toda no eixo: em cima o cilindro de ar que abre a válvula; a válvula de inox, onde entra de lado o tubo
        /// de alta pressão que vem do bloco da flange; por baixo a cabeça de mistura, com a entrada da areia virada para trás,
        /// a porca e o tubo de foco.
        /// </summary>
        public static void JetHead(Link k)
        {
            Adapter(k, Inox, Steel);
            // Cilindro de ar, com os tirantes e o encaixe do tubo de ar.
            Lathe(k, Black, new Vector3(0, -0.018f, 0), -Y, 24, (0, 0), (0, 0.026f), (0.004f, 0.028f), (0.046f, 0.028f), (0.05f, 0.026f), (0.05f, 0));
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI / 2 + Mathf.PI / 4;
                Rod(k, Steel, new Vector3(Mathf.Cos(a) * 0.024f, -0.018f, Mathf.Sin(a) * 0.024f), new Vector3(Mathf.Cos(a) * 0.024f, -0.068f, Mathf.Sin(a) * 0.024f), 0.0028f, 8);
            }
            Lathe(k, Brass, new Vector3(-0.026f, AirIn.y, 0), -X, 6, (0, 0), (0, 0.006f), (0.008f, 0.006f), (0.008f, 0));
            Lathe(k, Brass, new Vector3(-0.034f, AirIn.y, 0), -X, 12, (0, 0), (0, 0.0045f), (0.009f, 0.0045f), (0.009f, 0));
            // Válvula: bloco de inox, com a entrada da alta pressão do lado de +X.
            Box(k, Inox, new Vector3(0, -0.09f, 0), 0.046f, 0.044f, 0.046f, 0.004f);
            Lathe(k, Inox, new Vector3(0.023f, -0.09f, 0), X, 16, (0, 0), (0, 0.01f), (0.012f, 0.01f), (0.012f, 0));
            k.On(Steel, new Vector3(0.035f, -0.09f, 0), Y, Z, X).Nut(0, 0.016f, 0.008f);
            // Tubo de alta pressão: do bloco da flange desce e dobra para a válvula.
            Vector3[] hp = { new Vector3(0.077f, -0.031f, 0), new Vector3(0.077f, -0.062f, 0), new Vector3(0.068f, -0.084f, 0), new Vector3(0.056f, -0.09f, 0), new Vector3(0.043f, -0.09f, 0) };
            for (int i = 0; i + 1 < hp.Length; i++) Rod(k, Inox, hp[i], hp[i + 1], 0.0045f, 10);
            for (int i = 1; i + 1 < hp.Length; i++) Ball(k, Inox, hp[i], 0.0045f, 10);
            k.On(Steel, hp[0], X, Z, -Y).Nut(0, 0.016f, 0.008f);
            // Cabeça de mistura, com a entrada da areia para trás (+Z), a porca e o tubo de foco.
            Lathe(k, Inox, new Vector3(0, -0.112f, 0), -Y, 24, (0, 0), (0, 0.016f), (0.046f, 0.016f), (0.051f, 0.013f), (0.057f, 0.013f), (0.057f, 0));
            Vector3 sd = new Vector3(0, 0.6f, 1).normalized, s0 = new Vector3(0, -0.145f, 0.012f);
            Lathe(k, Inox, s0, sd, 16, (0, 0), (0, 0.0065f), (0.03f, 0.0065f), (0.03f, 0));
            Lathe(k, Brass, s0 + sd * 0.03f, sd, 6, (0, 0), (0, 0.0075f), (0.012f, 0.0075f), (0.012f, 0));
            k.On(Steel, new Vector3(0, -0.169f, 0), X, Z, -Y).Nut(0, 0.03f, 0.016f);
            Lathe(k, Carbide, new Vector3(0, -0.185f, 0), -Y, 16, (0, 0), (0, 0.0055f), (0.006f, 0.0035f), (JetLen - 0.185f - 0.001f, 0.0035f), (JetLen - 0.185f, 0.0028f), (JetLen - 0.185f, 0));
        }

        /// <summary>
        /// Funil pequeno da areia, preso à torre do robô, no espaço dela: depósito com tampa, doseador e a saída por baixo.
        /// Daqui a areia desce pela mangueira até à entrada de lado da cabeça.
        /// </summary>
        public static readonly Vector3 SandOut = new Vector3(-0.27f, 0.43f, -0.1f);
        public static void SandHopper(Link k)
        {
            Vector3 c = SandOut + Y * 0.06f;
            // Suporte: chapa até à torre, com parafusos.
            Box(k, Body, new Vector3(-0.21f, c.y + 0.07f, -0.1f), 0.08f, 0.012f, 0.06f, 0.003f);
            Box(k, Body, new Vector3(-0.172f, c.y + 0.04f, -0.1f), 0.008f, 0.07f, 0.06f, 0.002f);
            // Doseador (caixa preta com o motor pequeno) e o depósito em cone por cima.
            Box(k, Black, c, 0.05f, 0.04f, 0.05f, 0.005f);
            Lathe(k, Black, c + new Vector3(0, 0, 0.025f), Z, 14, (0, 0), (0, 0.012f), (0.02f, 0.012f), (0.02f, 0));
            Lathe(k, Galva, c + Y * 0.02f, Y, 24, (0, 0.012f), (0.05f, 0.04f), (0.1f, 0.04f), (0.104f, 0.043f), (0.104f, 0));
            Lathe(k, Black, c + Y * 0.124f, Y, 24, (0, 0), (0, 0.045f), (0.008f, 0.045f), (0.012f, 0.012f), (0.018f, 0.012f), (0.018f, 0));
            Lathe(k, Brass, c - Y * 0.02f, -Y, 12, (0, 0), (0, 0.007f), (0.04f, 0.007f), (0.04f, 0));
        }

        /// <summary>Tanque do jato na célula do meio, com as lâminas ao comprido da linha para a chapa poder passar.</summary>
        public static void Tank(Link k)
        {
            const float x0 = -0.48f, x1 = 0.48f, z0 = -0.48f, z1 = 0.48f, bottom = 0.05f, rim = Slats - 0.04f;
            float w = x1 - x0;
            // Tanque de chapa galvanizada, em pés curtos, com a lama no fundo.
            Box(k, Galva, new Vector3(0, bottom + 0.006f, 0), w, 0.012f, z1 - z0, 0.003f);
            foreach (int s in Sides)
            {
                Box(k, Galva, new Vector3(0, (bottom + rim) / 2, s * (z1 - 0.006f)), w, rim - bottom, 0.012f, 0.002f);
                Box(k, Galva, new Vector3(s * (x1 - 0.006f), (bottom + rim) / 2, 0), 0.012f, rim - bottom, z1 - z0 - 0.024f, 0.002f);
                Box(k, Galva, new Vector3(0, rim + 0.004f, s * (z1 - 0.02f)), w, 0.008f, 0.04f, 0.002f);
                Box(k, Galva, new Vector3(s * (x1 - 0.02f), rim + 0.004f, 0), 0.04f, 0.008f, z1 - z0, 0.002f);
                foreach (int b in Sides) Box(k, Body, new Vector3(b * (x1 - 0.06f), bottom / 2, s * (z1 - 0.06f)), 0.08f, bottom, 0.08f, 0.004f);
            }
            Box(k, "RealBitDark", new Vector3(0, bottom + 0.03f, 0), w - 0.03f, 0.04f, z1 - z0 - 0.03f, 0.004f);
            // Duas travessas e as lâminas de aço de pé, ao comprido da linha, gastas por cima.
            foreach (int s in Sides) Box(k, Body, new Vector3(s * 0.3f, Slats - 0.075f, 0), 0.03f, 0.04f, z1 - z0 - 0.03f, 0.003f);
            for (float x = x0 + 0.05f; x < x1 - 0.03f; x += 0.05f)
            {
                Box(k, Steel, new Vector3(x, Slats - 0.03f, 0), 0.004f, 0.06f, z1 - z0 - 0.05f, 0.001f);
                for (float z = z0 + 0.06f; z < z1 - 0.04f; z += 0.11f) Box(k, Carbide, new Vector3(x, Slats - 0.003f, z + Hash((int)(z * 100), (int)(x * 100), 3) * 0.04f), 0.0045f, 0.007f, 0.016f, 0.001f);
            }
            // Torneira de despejo.
            Lathe(k, Galva, new Vector3(x0, 0.1f, -0.3f), -X, 16, (0, 0), (0, 0.02f), (0.03f, 0.02f), (0.03f, 0));
            Box(k, Red, new Vector3(x0 - 0.03f, 0.13f, -0.3f), 0.012f, 0.04f, 0.012f, 0.002f);
        }

        /// <summary>
        /// Bomba de alta pressão na célula ao lado do robô do jato (x = -1, z = 1), virada para fora: armário com grelhas,
        /// ecrã, manómetro e botões; o tubo de inox sai por baixo e vai ao pé do robô.
        /// </summary>
        public static void Pump(Link k)
        {
            Vector3 c = new Vector3(-1, 0, 1);
            const float w = 0.56f, d = 0.76f, h = 0.7f;
            float f = c.x - w / 2;
            Box(k, Cab, c + Y * (h / 2 + 0.024f), w, h, d, 0.012f);
            Box(k, Body, c + Y * 0.012f, w + 0.01f, 0.024f, d + 0.01f, 0.003f);
            for (int i = 0; i < 9; i++) Box(k, Body, new Vector3(f - 0.001f, 0.12f + i * 0.025f, c.z + 0.18f), 0.004f, 0.01f, 0.3f, 0.002f);
            Box(k, Black, new Vector3(f - 0.002f, 0.56f, c.z - 0.16f), 0.004f, 0.12f, 0.2f, 0.004f);
            Box(k, Green, new Vector3(f - 0.0045f, 0.57f, c.z - 0.16f), 0.001f, 0.06f, 0.15f, 0.002f);
            Lathe(k, Inox, new Vector3(f, 0.56f, c.z + 0.12f), -X, 28, (0, 0), (0, 0.045f), (0.02f, 0.045f), (0.022f, 0.042f), (0.022f, 0));
            Lathe(k, White, new Vector3(f - 0.022f, 0.56f, c.z + 0.12f), -X, 28, (0, 0), (0, 0.039f), (0.001f, 0.039f), (0.001f, 0));
            Tilted(k, Red, new Vector3(f - 0.024f, 0.57f, c.z + 0.115f), Quaternion.Euler(30, 0, 0), 0.002f, 0.032f, 0.003f, 0.0005f);
            Lathe(k, Yel, new Vector3(f, 0.42f, c.z - 0.3f), -X, 24, (0, 0), (0, 0.034f), (0.006f, 0.034f), (0.006f, 0));
            Lathe(k, Red, new Vector3(f - 0.006f, 0.42f, c.z - 0.3f), -X, 24, (0, 0), (0, 0.013f), (0.008f, 0.015f), (0.012f, 0.022f), (0.017f, 0.02f), (0.019f, 0));
            Lathe(k, Green, new Vector3(f, 0.42f, c.z - 0.22f), -X, 14, (0, 0), (0, 0.013f), (0.012f, 0.013f), (0.012f, 0));
            Box(k, White, new Vector3(f - 0.0015f, 0.68f, c.z), 0.001f, 0.03f, 0.3f, 0.001f);
            // Tubo de alta pressão de inox, por baixo, até ao pé do robô, com abraçadeiras ao chão.
            Vector3[] p = { new Vector3(-0.78f, 0.1f, c.z - d / 2 + 0.02f), new Vector3(-0.72f, 0.03f, c.z - d / 2 - 0.02f), new Vector3(-0.68f, 0.03f, 0.42f), new Vector3(-0.68f, 0.03f, 0.3f) };
            Pipe(k, Inox, p, 0.006f);
            Box(k, Body, new Vector3(-0.7f, 0.012f, 0.5f), 0.03f, 0.012f, 0.03f, 0.002f);
        }

        static void Pipe(Link k, string m, Vector3[] p, float r)
        {
            for (int i = 0; i + 1 < p.Length; i++) Rod(k, m, p[i], p[i + 1], r, 10);
            for (int i = 1; i + 1 < p.Length; i++) Ball(k, m, p[i], r, 10);
        }

        /// <summary>Depósito da água da broca, com a bomba pequena e o tubo azul ao pé do robô, na célula x = -1, z = 1.</summary>
        public static void Reservoir(Link k)
        {
            Vector3 c = new Vector3(-1, 0, 1);
            Box(k, Cab, c + Y * 0.2f, 0.6f, 0.38f, 0.7f, 0.02f);
            Box(k, Blue, c + Y * 0.4f, 0.62f, 0.02f, 0.72f, 0.008f);
            Box(k, Black, c + new Vector3(0.12f, 0.43f, -0.15f), 0.08f, 0.04f, 0.08f, 0.006f);
            Lathe(k, Body, c + new Vector3(-0.1f, 0.41f, -0.15f), Y, 24, (0, 0), (0, 0.055f), (0.07f, 0.055f), (0.075f, 0.045f), (0.075f, 0));
            Box(k, White, c + new Vector3(-0.301f, 0.25f, 0), 0.001f, 0.06f, 0.2f, 0.001f);
            Pipe(k, Blue, new[] { c + new Vector3(-0.1f, 0.48f, -0.15f), new Vector3(-0.85f, 0.5f, 0.7f), new Vector3(-0.72f, 0.03f, 0.55f), new Vector3(-0.68f, 0.03f, 0.42f), new Vector3(-0.68f, 0.03f, 0.3f) }, 0.006f);
            // O ralo do tapete volta ao depósito.
            Pipe(k, Blue, new[] { new Vector3(-0.47f, 0.2f, 0.7f), new Vector3(-0.62f, 0.3f, 0.8f), c + new Vector3(0.3f, 0.36f, -0.1f) }, 0.01f);
        }

        // ---------- Ventosas ----------

        /// <summary>Da flange às bocas das ventosas.</summary>
        public const float SuckLen = 0.165f;
        /// <summary>Onde acaba o tubo de ar, no gerador de vácuo.</summary>
        public static readonly Vector3 VacIn = new Vector3(-0.05f, -0.055f, 0.03f);

        /// <summary>
        /// Garra de ventosas: barra de alumínio em cruz, quatro ventosas de fole em molas, e o gerador de vácuo em cima,
        /// com um tubo preto para cada ventosa.
        /// </summary>
        public static void Suction(Link k)
        {
            Adapter(k, Body, Black);
            Box(k, "RealAlu", new Vector3(0, -0.045f, 0), 0.04f, 0.054f, 0.04f, 0.004f);
            Box(k, "RealAlu", new Vector3(0, -0.084f, 0), 0.2f, 0.024f, 0.03f, 0.004f);
            Box(k, "RealAlu", new Vector3(0, -0.084f, 0), 0.03f, 0.024f, 0.16f, 0.004f);
            // Gerador de vácuo, com o silenciador e o encaixe do ar.
            Box(k, "RealAlu", new Vector3(-0.012f, -0.055f, 0.03f), 0.05f, 0.03f, 0.028f, 0.003f);
            Lathe(k, Black, new Vector3(0.013f, -0.055f, 0.03f), X, 12, (0, 0), (0, 0.008f), (0.03f, 0.008f), (0.03f, 0));
            Lathe(k, Brass, new Vector3(-0.037f, -0.055f, 0.03f), -X, 6, (0, 0), (0, 0.005f), (0.013f, 0.005f), (0.013f, 0));
            Vector3[] cups = { new Vector3(-0.085f, 0, 0), new Vector3(0.085f, 0, 0), new Vector3(0, 0, -0.065f), new Vector3(0, 0, 0.065f) };
            foreach (var p in cups)
            {
                Vector3 top = p + Y * -0.072f;
                // Mola com o veio, a porca por cima da barra e a ventosa de fole.
                Rod(k, Steel, top, top + Y * -0.06f, 0.004f, 8);
                k.On(Steel, top + Y * 0.004f, X, Z, Y).Nut(0, 0.014f, 0.006f);
                for (int i = 0; i < 5; i++) Lathe(k, Steel, top + Y * (-0.016f - i * 0.007f), -Y, 12, (0, 0.006f), (0.0015f, 0.008f), (0.003f, 0.006f));
                Lathe(k, Black, top + Y * -0.058f, -Y, 24, (0, 0), (0, 0.009f), (0.006f, 0.012f), (0.01f, 0.009f), (0.016f, 0.014f), (0.02f, 0.011f), (0.026f, 0.02f), (SuckLen - 0.072f - 0.058f + 0.001f, 0.023f), (SuckLen - 0.072f - 0.058f + 0.001f, 0));
                // Tubo do vácuo, do gerador à ventosa.
                Vector3 g = new Vector3(-0.012f, -0.04f, 0.03f), m = (g + top) / 2 + Y * 0.02f;
                Rod(k, Black, g, m, 0.0028f, 8);
                Rod(k, Black, m, top + Y * 0.012f, 0.0028f, 8);
            }
        }

        // ---------- Broca de diamante ----------

        /// <summary>Onde acaba o tubo da água (em cima da torneira), e de onde sai o bico articulado (por baixo do tê).</summary>
        public static readonly Vector3 WaterIn = new Vector3(0.052f, -0.152f, 0), TeeOut = new Vector3(0.052f, -0.191f, 0);

        /// <summary>
        /// Broca: o cabo do braço entra na caixa de ligações da flange e desce ao motor; por baixo do motor a junta rotativa,
        /// parada, recebe a água de lado por uma torneira com tê. Do tê sai o bico articulado (ver Nozzle).
        /// </summary>
        public static void CoreHead(Link k)
        {
            Adapter(k, Black, Black);
            // Motor com alhetas, e o cabo da caixa de ligações ao motor.
            Lathe(k, Body, new Vector3(0, -0.018f, 0), -Y, 32, (0, 0), (0, 0.044f), (0.008f, 0.05f), (0.14f, 0.05f), (0.148f, 0.044f), (0.15f, 0.044f), (0.15f, 0));
            for (int i = 0; i < 10; i++) Lathe(k, Body, new Vector3(0, -0.04f - i * 0.011f, 0), -Y, 32, (0, 0.05f), (0.001f, 0.056f), (0.004f, 0.056f), (0.005f, 0.05f));
            Rod(k, Black, new Vector3(0.072f, -0.031f, 0.006f), new Vector3(0.066f, -0.06f, 0.02f), 0.006f, 10);
            Ball(k, Black, new Vector3(0.066f, -0.06f, 0.02f), 0.006f, 10);
            Rod(k, Black, new Vector3(0.066f, -0.06f, 0.02f), new Vector3(0.05f, -0.07f, 0.02f), 0.006f, 10);
            Lathe(k, Black, new Vector3(0.058f, -0.07f, 0.02f), -X, 10, (0, 0), (0, 0.009f), (0.01f, 0.009f), (0.01f, 0));
            Box(k, White, new Vector3(0, -0.11f, -0.0505f), 0.05f, 0.03f, 0.001f, 0.001f);
            // Junta rotativa da água, parada, com o niple de lado, o tê, a torneira de bola e o encaixe do tubo por cima.
            Lathe(k, Galva, new Vector3(0, -0.168f, 0), -Y, 28, (0, 0), (0, 0.034f), (0.004f, 0.036f), (0.028f, 0.036f), (0.032f, 0.032f), (0.032f, 0));
            Lathe(k, Brass, new Vector3(0.035f, -0.184f, 0), X, 6, (0, 0), (0, 0.006f), (0.012f, 0.006f), (0.012f, 0));
            Box(k, Brass, new Vector3(0.052f, -0.184f, 0), 0.014f, 0.014f, 0.014f, 0.002f);
            Lathe(k, Red, new Vector3(0.052f, -0.177f, 0), Y, 12, (0, 0), (0, 0.0055f), (0.016f, 0.0055f), (0.016f, 0));
            Box(k, Red, new Vector3(0.062f, -0.168f, 0), 0.026f, 0.005f, 0.008f, 0.002f);
            Lathe(k, Brass, new Vector3(0.052f, -0.161f, 0), Y, 6, (0, 0), (0, 0.006f), (WaterIn.y + 0.161f, 0.006f), (WaterIn.y + 0.161f, 0));
            Lathe(k, Brass, new Vector3(0.052f, -0.191f, 0), -Y, 6, (0, 0), (0, 0.006f), (0.004f, 0.006f), (0.004f, 0));
        }

        /// <summary>
        /// O bico articulado laranja, de gomos, do tê até por cima da borda da coroa de diâmetro d, a apontar para ela.
        /// Devolve a ponta e a direção, no espaço da flange: é daí que sai o fio de água.
        /// </summary>
        public static (Vector3 tip, Vector3 dir) Nozzle(Link k, float d)
        {
            float r = d / 2;
            Vector3 a = TeeOut + Y * -0.004f, c = new Vector3(Mathf.Max(0.075f, r + 0.04f), -0.25f, 0), e = new Vector3(r + 0.02f, -0.318f, 0);
            Vector3 B(float u) => (1 - u) * (1 - u) * a + 2 * (1 - u) * u * c + u * u * e;
            Vector3 prev = a;
            for (int i = 1; i <= 10; i++)
            {
                Vector3 p = B(i / 10f);
                Rod(k, Orange, prev, p, 0.0052f, 12);
                Ball(k, Orange, p, 0.0068f, 12);
                prev = p;
            }
            Vector3 aim = new Vector3(r + 0.003f, -CoreLen + 0.004f, 0), dir = (aim - e).normalized;
            Lathe(k, Orange, e, dir, 12, (0, 0), (0, 0.0062f), (0.014f, 0.0032f), (0.014f, 0));
            return (e + dir * 0.014f, dir);
        }

        /// <summary>O que roda: o veio, o encaixe e a coroa oca de diâmetro d, com a borda de diamante e os rasgos da água.</summary>
        public static void Crown(Link k, float d)
        {
            float r = d / 2, wall = Mathf.Lerp(0.0012f, 0.0022f, Mathf.InverseLerp(0.02f, 0.1f, d));
            Lathe(k, Ground, new Vector3(0, -Arbor, 0), -Y, 6, (0, 0), (0, 0.016f), (0.018f, 0.016f), (0.018f, 0));
            Lathe(k, Steel, new Vector3(0, -Arbor - 0.018f, 0), -Y, 24, (0, 0), (0, 0.012f), (CupTop - Arbor - 0.018f, 0.012f), (CupTop - Arbor - 0.018f, 0));
            float top = Mathf.Max(r, 0.014f);
            Lathe(k, Steel, new Vector3(0, -CupTop, 0), -Y, 40, (0, 0), (0, top), (0.004f, top), (0.004f, 0));
            const float band = 0.012f;
            float len = CoreLen - CupTop - band;
            Lathe(k, Steel, new Vector3(0, -CupTop - 0.004f, 0), -Y, 40, (0, r - wall), (0, r), (len - 0.004f, r), (len - 0.004f, r - wall));
            // A borda de diamante, um pouco mais larga que o tubo, aos bocados com rasgos.
            int seg = Mathf.Max(4, Mathf.RoundToInt(d * Mathf.PI / 0.018f));
            for (int i = 0; i < seg; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2 / seg, arc = Mathf.PI * 2 / seg * 0.78f;
                var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var side = new Vector3(o.z, 0, -o.x);
                float chord = 2 * (r + 0.0006f) * Mathf.Sin(arc / 2);
                k.On(Diamond, o * (r - wall / 2) * Mathf.Cos(arc / 2) + Y * (-CoreLen + band / 2), side, Y, o).Plate(Mold.Rect(chord, band, 0.0008f), -wall / 2 - 0.0006f, wall / 2 + 0.0006f, 0.0004f, 1);
            }
            Box(k, White, new Vector3(0, -CupTop - 0.03f, -(r + 0.0002f)), Mathf.Min(d * 0.5f, 0.03f), 0.012f, 0.0006f, 0.0002f);
        }

        // ---------- Comum ----------

        /// <summary>Tubo do pé do robô até à torre, onde começa a mangueira do braço.</summary>
        public static void Riser(Link k, string m)
        {
            Vector3[] p = { new Vector3(-0.68f, 0.03f, 0.3f), new Vector3(-0.74f, 0.03f, 0.3f), new Vector3(-0.74f, 0.3f, 0.25f), new Vector3(-0.86f, 0.62f, 0.15f) };
            for (int i = 0; i + 1 < p.Length; i++) Rod(k, m, p[i], p[i + 1], 0.006f, 10);
            for (int i = 1; i + 1 < p.Length; i++) Ball(k, m, p[i], 0.006f, 10);
            for (int i = 0; i < 3; i++) Box(k, Body, Vector3.Lerp(p[2], p[3], 0.2f + i * 0.3f), 0.02f, 0.02f, 0.03f, 0.002f);
        }
    }
}
