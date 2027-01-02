using System.Collections.Generic;
using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;
using static Factory.RealLift;
using static Factory.RealLine;

namespace Factory
{
    /// <summary>
    /// Forno de plástico: o grão desce do funil para o cilindro quente, que o derrete e o injeta no molde. O molde abre em dois,
    /// ao comprido de X, o extrator empurra as peças e elas caem no tapete, que sai para +Z. Três células ao comprido de X e uma
    /// de fundo: o lado de injetar em +X, o tapete na do meio e o lado que fecha em -X. O depósito de grão é uma célula à parte,
    /// atrás do lado de injetar. O molde faz 1, 2 ou 4 peças, sempre numa fila ao longo do tapete.
    /// </summary>
    public static partial class RealInject
    {
        /// <summary>Onde as duas metades se juntam, quanto abre, grossura de cada metade e dos pratos.</summary>
        public const float Face = 0.25f, Stroke = 0.62f, Half = 0.33f, Plate = 0.12f;
        /// <summary>Fundo e cimo do molde e dos pratos, e meias larguras.</summary>
        public const float Low = 0.5f, MouldTop = 1.2f, Top = 1.62f, MouldZ = 0.38f, PlatenZ = 0.46f;
        /// <summary>Altura do cilindro e do êmbolo, e cimo das bases.</summary>
        public const float Axis = 0.86f, Bed = 0.48f;
        /// <summary>Quanto o extrator empurra, grossura da chapa dele e das paredes das peças.</summary>
        public const float Strip = 0.3f, Lip = 0.018f, Wall = 0.02f;
        /// <summary>Fundo das cavidades: a peça cai daqui para o tapete.</summary>
        public const float Floor = 0.54f;
        public static readonly Vector3 Lamp = V(-1.2f, 1.685f, -0.25f);
        /// <summary>O meio do depósito de grão.</summary>
        public static readonly Vector3 Bin = V(1, 0, -1);
        static readonly (float y, float z)[] Bars = { (1.5f, 0.34f), (1.5f, -0.34f), (0.62f, -0.42f) };
        const float Hopper = 1.09f;

        /// <summary>As cavidades de um molde de n peças: meio em Z, largura, altura e fundura.</summary>
        public static (float z, float wide, float high, float deep)[] Cavities(int n) =>
            n == 1 ? new[] { (0f, 0.56f, 0.52f, 0.28f) } :
            n == 2 ? new[] { (-0.17f, 0.3f, 0.42f, 0.28f), (0.17f, 0.3f, 0.42f, 0.28f) } :
            new[] { (-0.255f, 0.14f, 0.3f, 0.2f), (-0.085f, 0.14f, 0.3f, 0.2f), (0.085f, 0.14f, 0.3f, 0.2f), (0.255f, 0.14f, 0.3f, 0.2f) };

        // ---------- O que está parado ----------

        public static void Body(On k)
        {
            Frame(k, -0.5f, 0.5f);
            Belt(k, -0.5f, 0.5f);
            foreach (int s in Sides)
            {
                // As duas bases, com as portas e os pés.
                Box(k, Yellow, V(s * 0.99f, 0.27f, 0), 0.98f, 0.42f, 0.9f, 0.012f);
                foreach (int e in Sides)
                {
                    Box(k, Dark, V(s * 0.99f, 0.27f, e * 0.451f), 0.8f, 0.3f, 0.004f, 0.002f, 0.8f);
                    Handle(k, Black, V(s * 0.99f + 0.3f, 0.3f, e * 0.453f), Y, Z * e, 0.1f, 0.03f);
                    foreach (int a in Sides) Foot(k, s * 0.99f + a * 0.42f, e * 0.38f, 0.06f);
                }
            }
            // Prato fixo, com os esquadros que o seguram à base.
            float fx = Face + Half + Plate / 2;
            Box(k, Dark, V(fx, (Low + Top) / 2, 0), Plate, Top - Low, 2 * PlatenZ, 0.008f, 1);
            foreach (int e in Sides)
                k(Dark, V(fx + Plate / 2, Bed, e * 0.4f), X, Y, Z).Plate(new[] { V2(0, 0), V2(0.2f, 0), V2(0.2f, 0.03f), V2(0.03f, 0.3f), V2(0, 0.3f) }, -0.012f, 0.012f, 0.003f, 1);
            // Três varões: dois em cima e um atrás, em baixo. À frente fica livre, para as peças saírem.
            foreach (var (y, z) in Bars)
            {
                Rod(k, Shine, V(-0.9f, y, z), V(fx + Plate / 2 + 0.07f, y, z), 0.035f, 24);
                At(k, Steel, V(fx + Plate / 2, y, z), X).Nut(0, 0.105f, 0.05f);
                At(k, Steel, V(fx - Plate / 2, y, z), -X).Turn(24, (0, 0.058f), (0.016f, 0.058f), (0.02f, 0.05f), (0.02f, 0.036f));
                At(k, Steel, V(-0.88f, y, z), X).Turn(24, (0, 0.062f), (0.022f, 0.062f), (0.028f, 0.052f), (0.028f, 0.036f));
            }
            Press(k);
            Unit(k);
            Guard(k);
        }

        /// <summary>O lado que fecha: a caixa do cilindro, com o ecrã, os botões e a coluna de luzes.</summary>
        static void Press(On k)
        {
            const float x = -1.18f, top = 1.68f, f = PlatenZ + 0.003f;
            Box(k, Yellow, V(x, (Bed + top) / 2, 0), 0.6f, top - Bed, 2 * PlatenZ, 0.012f);
            Box(k, Dark, V(x, top + 0.004f, 0), 0.62f, 0.01f, 2 * PlatenZ + 0.012f, 0.003f);
            // O vedante por onde entra o êmbolo.
            At(k, Steel, V(-0.88f, Axis, 0), X).Turn(32, (0, 0.13f), (0.018f, 0.13f), (0.03f, 0.1f), (0.03f, 0.068f));
            At(k, Bolt, V(-0.88f, Axis, 0), X).Bolts(8, 0.112f, 0.018f, 0.016f);
            // Ecrã, paragem de emergência e botões, do lado de onde saem as peças.
            Vector3 at = V(x, 1.36f, f);
            Box(k, Black, at + Z * 0.004f, 0.262f, 0.206f, 0.012f, 0.003f, 0.4f);
            Label(k, Panel, at + Z * 0.0104f, Z, 0.24f, 0.18f, Curve);
            Vector3 stop = V(x + 0.07f, 1.14f, f);
            At(k, Yellow, stop, Z).Turn(28, (0, 0.03f), (0.004f, 0.029f), (0.004f, 0));
            At(k, Red, stop, Z).Turn(28, (0.004f, 0.01f), (0.007f, 0.01f), (0.008f, 0.019f), (0.012f, 0.0195f), (0.016f, 0.014f), (0.017f, 0));
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = V(x - 0.1f + i * 0.045f, 1.14f, f);
                At(k, Steel, p, Z).Turn(18, (0, 0.0115f), (0.003f, 0.0105f), (0.003f, 0));
                At(k, i == 0 ? "RealTowerGreen" : i == 1 ? Black : "RealTowerAmber", p, Z).Turn(18, (0.003f, 0.0082f), (0.007f, 0.0075f), (0.0085f, 0));
            }
            Label(k, Sign, V(x - 0.19f, 1.52f, f + 0.0004f), Z, 0.07f, 0.07f, Danger);
            Label(k, Sign, V(x + 0.15f, 0.72f, f + 0.0004f), Z, 0.1f, 0.05f, Plaque);
            // Porta de visita atrás e grelha de ar.
            Box(k, Dark, V(x, 1.05f, -f), 0.46f, 0.9f, 0.004f, 0.002f, 0.8f);
            if (!Mold.Rough) for (int i = 0; i < 9; i++) Box(k, Black, V(x, 0.72f + i * 0.012f, f - 0.002f), 0.2f, 0.005f, 0.002f, 0.0005f, 0);
            Signal(k, Lamp);
        }

        /// <summary>O lado de injetar: carro, caixa do motor, cilindro com as resistências, funil transparente e o aspirador do grão.</summary>
        static void Unit(On k)
        {
            Box(k, Dark, V(1.16f, Bed + 0.07f, 0), 0.6f, 0.14f, 0.42f, 0.008f);
            foreach (int e in Sides)
            {
                Rod(k, Shine, V(0.84f, Bed + 0.035f, e * 0.25f), V(1.46f, Bed + 0.035f, e * 0.25f), 0.016f, 14);
                foreach (float x in new[] { 0.84f, 1.46f }) Box(k, Black, V(x, Bed + 0.03f, e * 0.25f), 0.03f, 0.06f, 0.06f, 0.004f);
            }
            Box(k, "RealMotorBlue", V(1.31f, Axis, 0), 0.3f, 0.48f, 0.4f, 0.02f, 0.7f);
            Motor(k, "RealMotorGrey", "RealGrilleGrey", V(1.29f, Axis + 0.34f, 0), -X, 0.085f, 0.32f, 0);
            Box(k, Black, V(1.468f, Axis + 0.16f, 0), 0.018f, 0.56f, 0.22f, 0.006f, 0.6f);
            Label(k, Sign, V(1.31f, Axis + 0.05f, 0.2005f), Z, 0.1f, 0.05f, Plaque);
            // Bico, cilindro e três resistências com o aperto e o fio.
            float nose = Face + Half + Plate;
            At(k, Inox, V(nose, Axis, 0), X).Turn(32, (0, 0.012f), (0.035f, 0.03f), (0.06f, 0.05f), (0.075f, 0.085f), (1.16f - nose, 0.085f), (1.16f - nose, 0));
            for (int i = 0; i < 3; i++)
            {
                float x = nose + 0.1f + i * 0.095f;
                At(k, "RealBrass", V(x, Axis, 0), X).Turn(32, (0, 0.086f), (0.004f, 0.093f), (0.066f, 0.093f), (0.07f, 0.086f));
                Box(k, Steel, V(x + 0.035f, Axis + 0.1f, 0), 0.03f, 0.03f, 0.036f, 0.003f);
                Wire(k, 0.004f, 0.02f, V(x + 0.035f, Axis + 0.11f, 0.02f), V(x + 0.035f, Axis + 0.14f, 0.06f), V(x + 0.035f, Axis + 0.02f, 0.13f), V(x + 0.035f, Axis - 0.2f, 0.14f), V(1.02f, Axis - 0.26f, 0.16f));
            }
            Label(k, Sign, V(nose + 0.24f, Axis, 0.0935f), Z, 0.05f, 0.05f, Danger);
            // A garganta, por onde o grão cai.
            Box(k, Steel, V(Hopper, Axis + 0.03f, 0), 0.15f, 0.2f, 0.2f, 0.006f);
            const float y = Axis + 0.13f;
            At(k, Inox, V(Hopper, y, 0), Y).Turn(28, (0, 0.07f), (0.012f, 0.07f), (0.012f, 0.052f));
            At(k, "RealPellets", V(Hopper, y, 0), Y).Turn(24, (0.01f, 0.044f), (0.1f, 0.044f), (0.34f, 0.19f), (0.4f, 0.19f), (0.43f, 0.09f), (0.44f, 0));
            At(k, "RealClearTube", V(Hopper, y, 0), Y).Turn(32, (0.01f, 0.05f), (0.1f, 0.05f), (0.34f, 0.2f), (0.56f, 0.2f));
            foreach (float h in new[] { 0.34f, 0.552f }) At(k, Inox, V(Hopper, y + h, 0), Y).Turn(32, (0, 0.203f), (0.008f, 0.203f));
            At(k, Inox, V(Hopper, y + 0.56f, 0), Y).Turn(32, (0, 0.207f), (0.012f, 0.207f), (0.035f, 0.11f), (0.035f, 0));
            // O aspirador que traz o grão do depósito: corpo, tampa do motor e a boca da mangueira.
            At(k, Inox, V(Hopper, y + 0.595f, 0), Y).Turn(32, (0, 0.07f), (0.06f, 0.112f), (0.26f, 0.112f), (0.275f, 0.1f), (0.275f, 0));
            At(k, Black, V(Hopper, y + 0.87f, 0), Y).Turn(24, (0, 0.09f), (0.06f, 0.09f), (0.085f, 0.06f), (0.09f, 0));
            foreach (int e in Sides) Box(k, Steel, V(Hopper, y + 0.84f, e * 0.105f), 0.03f, 0.05f, 0.012f, 0.002f);
            At(k, Inox, V(Hopper, y + 0.76f, -0.1f), -Z).Turn(18, (0, 0.034f), (0.07f, 0.034f), (0.07f, 0.028f));
        }

        /// <summary>Resguardo atrás, com janela: à frente o molde fica à vista.</summary>
        static void Guard(On k)
        {
            const float z = -0.488f, x0 = -0.86f, x1 = Face + Half - 0.02f;
            foreach (float y in new[] { Low + 0.02f, Top - 0.02f }) Box(k, Yellow, V((x0 + x1) / 2, y, z), x1 - x0, 0.04f, 0.02f, 0.004f);
            foreach (float x in new[] { x0 + 0.02f, x1 - 0.02f }) Box(k, Yellow, V(x, (Low + Top) / 2, z), 0.04f, Top - Low - 0.08f, 0.02f, 0.004f);
            Box(k, "RealWindow", V((x0 + x1) / 2, (Low + Top) / 2, z), x1 - x0 - 0.08f, Top - Low - 0.08f, 0.006f, 0, 0);
        }

        // ---------- O que mexe: a origem é a face onde as metades se juntam ----------

        /// <summary>O prato que anda, com o êmbolo e os casquilhos dos varões.</summary>
        public static void Platen(On k)
        {
            float x = -Half - Plate / 2;
            Box(k, Dark, V(x, (Low + Top) / 2, 0), Plate, Top - Low, 2 * PlatenZ, 0.008f, 1);
            Rod(k, Shine, V(x - Plate / 2 - 0.64f, Axis, 0), V(x - Plate / 2, Axis, 0), 0.065f, 28);
            At(k, Steel, V(x - Plate / 2, Axis, 0), -X).Turn(28, (0, 0.1f), (0.03f, 0.1f), (0.04f, 0.075f), (0.04f, 0.066f));
            foreach (var (y, z) in Bars)
                foreach (int s in Sides) At(k, "RealBrass", V(x + s * Plate / 2, y, z), X * s).Turn(24, (0, 0.058f), (0.03f, 0.058f), (0.036f, 0.05f), (0.036f, 0.036f));
        }

        /// <summary>O bloco com as cavidades ou os machos tirados: as tiras à volta de cada buraco, de x0 a x1.</summary>
        static void Walls(On k, string m, int n, float x0, float x1, float inset, float outer = 0)
        {
            var list = Cavities(n);
            float high = list[0].high - 2 * inset, y0 = Floor + inset, y1 = y0 + high, mid = (x0 + x1) / 2, len = x1 - x0, hz = MouldZ - outer;
            Box(k, m, V(mid, (Low + outer + y0) / 2, 0), len, y0 - Low - outer, 2 * hz, 0.002f, 1);
            Box(k, m, V(mid, (y1 + MouldTop - outer) / 2, 0), len, MouldTop - outer - y1, 2 * hz, 0.002f, 1);
            float from = -hz;
            for (int i = 0; i <= list.Length; i++)
            {
                float to = i < list.Length ? list[i].z - list[i].wide / 2 + inset : hz;
                Box(k, m, V(mid, (y0 + y1) / 2, (from + to) / 2), len, high, to - from, 0.002f, 1);
                if (i < list.Length) from = list[i].z + list[i].wide / 2 - inset;
            }
        }

        /// <summary>A metade que não mexe, com as cavidades. No sítio dela: não tem origem própria.</summary>
        public static void Fixed(On k, int n)
        {
            float deep = Cavities(n)[0].deep;
            Box(k, "RealMould", V(Face + (deep + Half) / 2, (Low + MouldTop) / 2, 0), Half - deep, MouldTop - Low, 2 * MouldZ, 0.004f, 1);
            Walls(k, "RealMouldFace", n, Face, Face + deep, 0);
            Fittings(k, Face + Half - 0.06f, 1);
            Clamps(k, Face + Half, -1);
            // As buchas onde entram as guias da outra metade.
            foreach (float y in new[] { Low + 0.045f, MouldTop - 0.045f }) foreach (int e in Sides) At(k, "RealBrass", V(Face, y, e * 0.33f), -X).Turn(16, (-0.002f, 0.024f), (0.002f, 0.024f), (0.002f, 0.016f), (-0.03f, 0.016f));
        }

        /// <summary>A metade que anda, com os machos que dão o oco às peças.</summary>
        public static void Moving(On k, int n)
        {
            Box(k, "RealMould", V(-(Half + Lip) / 2, (Low + MouldTop) / 2, 0), Half - Lip, MouldTop - Low, 2 * MouldZ, 0.004f, 1);
            foreach (var c in Cavities(n))
                Box(k, "RealMouldFace", V((c.deep - Wall) / 2 - Lip / 2, Floor + c.high / 2, c.z), c.deep - Wall + Lip, c.high - 2 * Wall, c.wide - 2 * Wall, 0.006f, 1);
            Fittings(k, -Half + 0.06f, -1);
            Clamps(k, -Half, 1);
        }

        /// <summary>Os grampos que prendem o molde ao prato: quatro de cada lado, aparafusados.</summary>
        static void Clamps(On k, float x, int s)
        {
            if (Mold.Rough) return;
            foreach (int e in Sides) foreach (float y in new[] { Low + 0.14f, MouldTop - 0.14f })
            {
                Box(k, Steel, V(x + s * 0.03f, y, e * (MouldZ + 0.02f)), 0.06f, 0.05f, 0.06f, 0.004f);
                At(k, Bolt, V(x + s * 0.06f, y, e * (MouldZ + 0.03f)), X * s).Bolt(0.024f, e);
            }
        }

        /// <summary>As ligações da água que arrefece o molde, em cima.</summary>
        static void Fittings(On k, float x, int s)
        {
            if (Mold.Rough) return;
            foreach (int e in Sides)
            {
                At(k, "RealBrass", V(x, MouldTop, e * 0.2f), Y).Turn(12, (0, 0.012f), (0.02f, 0.012f), (0.022f, 0.008f), (0.035f, 0.008f));
                k(e < 0 ? "RealAir" : Cable, default, X, Y, Z).Pipe(0.007f, 0.04f, V(x, MouldTop + 0.03f, e * 0.2f), V(x, MouldTop + 0.12f, e * 0.2f), V(x + s * 0.1f, MouldTop + 0.2f, e * 0.22f), V(x + s * 0.16f, MouldTop + 0.3f, e * 0.25f));
            }
        }

        /// <summary>O extrator: a chapa que empurra as peças para fora dos machos, com as quatro hastes.</summary>
        public static void Stripper(On k, int n)
        {
            Walls(k, Steel, n, -Lip, 0, Wall, 0.006f);
foreach (float y in new[] { Low + 0.045f, MouldTop - 0.045f }) foreach (int e in Sides) Rod(k, Shine, V(-Strip - 0.04f, y, e * 0.33f), V(-Lip, y, e * 0.33f), 0.012f, 14);
        }

        /// <summary>Uma peça do molde de n: uma caixa aberta do lado do macho. A origem é o meio do fundo, na borda aberta.</summary>
        public static void Piece(On k, int n)
        {
            var c = Cavities(n)[0];
            const string m = "RealPlasticBlue";
            float t = Wall, e = 0.004f;
            Box(k, m, V(c.deep - t / 2, c.high / 2, 0), t, c.high, c.wide, e, 0);
            foreach (int s in Sides)
            {
                Box(k, m, V(c.deep / 2, c.high / 2, s * (c.wide - t) / 2), c.deep, c.high, t, e, 0);
                Box(k, m, V(c.deep / 2, c.high / 2 + s * (c.high - t) / 2, 0), c.deep, t, c.wide, e, 0);
            }
            // O rebordo e dois reforços, como nas caixas a sério.
            if (Mold.Rough) return;
            foreach (int s in Sides)
            {
                Box(k, m, V(0.012f, c.high / 2, s * (c.wide + 0.004f) / 2), 0.024f, c.high + 0.012f, 0.008f, 0.002f, 0);
                Box(k, m, V(0.012f, c.high / 2 + s * (c.high + 0.004f) / 2, 0), 0.024f, 0.008f, c.wide + 0.012f, 0.002f, 0);
            }
        }

        // ---------- Depósito de grão ----------

        /// <summary>
        /// O depósito: uma caixa de chapa em funil, onde a empilhadora despeja os sacos, com a lança e a mangueira que levam o grão
        /// ao funil do forno. Uma célula.
        /// </summary>
        public static void Deposit(On k)
        {
            const float w = 0.86f, rim = 1.0f, waist = 0.55f, neck = 0.26f;
            Vector3 c = Bin;
            foreach (int a in Sides) foreach (int b in Sides)
            {
                Box(k, Yellow, c + V(a * 0.4f, rim / 2 + 0.01f, b * 0.4f), 0.05f, rim - 0.02f, 0.05f, 0.005f);
                Foot(k, c.x + a * 0.4f, c.z + b * 0.4f, 0.03f, 0.036f);
            }
            foreach (int s in Sides)
            {
                Box(k, Galva, c + V(s * (w / 2 - 0.002f), (rim + waist) / 2, 0), 0.004f, rim - waist, w - 0.05f, 0.001f, 1);
                Box(k, Galva, c + V(0, (rim + waist) / 2, s * (w / 2 - 0.002f)), w - 0.05f, rim - waist, 0.004f, 0.001f, 1);
                Box(k, Yellow, c + V(s * 0.4f, rim - 0.025f, 0), 0.05f, 0.05f, 0.75f, 0.005f);
                Box(k, Yellow, c + V(0, rim - 0.025f, s * 0.4f), 0.75f, 0.05f, 0.05f, 0.005f);
                Box(k, Yellow, c + V(s * 0.4f, 0.2f, 0), 0.04f, 0.04f, 0.75f, 0.004f);
                Box(k, Yellow, c + V(0, 0.2f, s * 0.4f), 0.75f, 0.04f, 0.04f, 0.004f);
            }
            // O funil de baixo e a saída, com a gaveta que a fecha.
            At(k, Galva, c + Y * neck, Y).Cast((0, 0, Mold.Rect(0.2f, 0.2f, 0.01f)), (waist - neck, 0, Mold.Rect(w - 0.008f, w - 0.008f, 0.01f)));
            Box(k, Steel, c + Y * (neck - 0.03f), 0.22f, 0.06f, 0.22f, 0.004f);
            Box(k, Black, c + V(0.16f, neck - 0.03f, 0), 0.12f, 0.012f, 0.16f, 0.002f);
            Handle(k, Black, c + V(0.22f, neck - 0.03f, 0), Z, X, 0.1f, 0.03f);
            // O grão, com um monte ao meio, e a janela do nível.
            Box(k, "RealPellets", c + Y * 0.86f, w - 0.012f, 0.04f, w - 0.012f, 0, 0);
            At(k, "RealPellets", c + Y * 0.878f, Y).Turn(Mold.Rough ? 8 : 22, (0, 0.4f), (0.02f, 0.3f), (0.055f, 0.13f), (0.065f, 0));
            Box(k, Black, c + V(0, 0.78f, w / 2 + 0.001f), 0.07f, 0.34f, 0.004f, 0.002f, 0.5f);
            Box(k, "RealClearTube", c + V(0, 0.78f, w / 2 + 0.0035f), 0.04f, 0.31f, 0.002f, 0, 0);
            Label(k, Sign, c + V(-0.25f, 0.8f, w / 2 + 0.0005f), Z, 0.1f, 0.05f, Plaque);
            // A lança, espetada no grão, e a mangueira transparente até ao aspirador.
            Vector3 lance = c + V(-0.2f, 0, 0.2f);
            Rod(k, Inox, lance + Y * 0.7f, lance + Y * 1.16f, 0.024f, 16);
            At(k, Black, lance + Y * 1.16f, Y).Turn(16, (0, 0.03f), (0.05f, 0.03f), (0.06f, 0.026f));
            Vector3 mouth = V(Hopper, Axis + 0.13f + 0.76f, -0.17f);
            k("RealClearTube", default, X, Y, Z).Pipe(0.026f, 0.16f, lance + Y * 1.2f, lance + Y * 1.5f, V(Hopper, mouth.y + 0.12f, -0.62f), mouth + V(0, 0.02f, -0.1f), mouth);
        }
    }
}
