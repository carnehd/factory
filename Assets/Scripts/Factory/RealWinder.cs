using System.Collections.Generic;
using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;
using static Factory.RealLift;

namespace Factory
{
    /// <summary>
    /// Enroladora: a ponta que guia o fio de cobre, para o braço, e o rolo grande de fio com o mastro, que ocupa uma célula ao lado.
    /// A peça roda nos braços pequenos do torno, que já existem no jogo. O fio sai do cimo do rolo, sobe à roldana do mastro, vai à
    /// ponta do braço e desce pelo bico até à peça.
    /// </summary>
    public static class RealWinder
    {
        // ---------- Ponta do braço: a origem é a flange, e -Y aponta para a peça ----------

        /// <summary>Da flange ao bico por onde o fio sai, e raio das roldanas.</summary>
        public const float Tip = 0.3f, Wheel = 0.025f;
        /// <summary>Onde o fio entra na ponta e os meios das duas roldanas.</summary>
        public static readonly Vector3 Entry = V(0, -0.0609f, 0.0258f), First = V(0, -0.1f, Wheel), Second = V(0, -0.165f, -Wheel), Exit = V(0, -Tip, 0);
        /// <summary>Grossura do fio: o médio.</summary>
        public const float Gauge = 0.004f;

        public static void Guide(On k)
        {
            At(k, Steel, default, -Y).Turn(36, (0, 0), (0, 0.047f), (0.001f, 0.049f), (0.012f, 0.049f), (0.014f, 0.047f), (0.014f, 0.034f), (0.05f, 0.034f), (0.05f, 0));
            At(k, Bolt, default, -Y).Bolts(6, 0.0405f, 0.014f, 0.009f);
            RealPolish.Feed(k, 0.034f);
            // As roldanas ficam no plano de Y e Z, com o fio a entrar pelo lado +Z: desenha-se de frente e roda-se um quarto de volta.
            var turn = Quaternion.Euler(0, -90, 0);
            On r = (m, o, x, y, z) => k(m, turn * o, turn * x, turn * y, turn * z);
            // Chapa de alumínio do lado de lá das roldanas, que ficam à vista de quem olha de frente, com o bloco que a prende ao encaixe.
            Box(r, Black, V(0, -0.06f, 0.024f), 0.07f, 0.05f, 0.03f, 0.005f);
            r(Alu, V(0, 0, 0.024f), X, Y, Z).Plate(Mold.Round(3, (-0.055f, -0.045f, 0.01f), (0.075f, -0.045f, 0.01f), (0.075f, -0.13f, 0.02f), (0.03f, -0.27f, 0.012f), (-0.03f, -0.27f, 0.012f), (-0.055f, -0.2f, 0.02f)), -0.006f, 0.006f, 0.002f, 1);
            foreach (var p in new[] { V(Wheel, First.y, 0), V(-Wheel, Second.y, 0) })
            {
                Rod(r, Steel, V(p.x, p.y, -0.016f), V(p.x, p.y, 0.02f), 0.006f, 12);
                At(r, Bolt, V(p.x, p.y, -0.014f), -Z).Bolt(0.012f);
            }
            // Travão de feltro, que mantém o fio esticado, com o parafuso de afinar.
            Box(r, Black, V(0, -0.215f, 0.004f), 0.04f, 0.03f, 0.034f, 0.004f);
            Box(r, "RealFelt", V(0, -0.215f, -0.0135f), 0.026f, 0.024f, 0.003f, 0.001f, 0);
            At(r, "RealBrass", V(0.02f, -0.215f, 0), X).Turn(14, (0, 0.006f), (0.016f, 0.006f), (0.018f, 0.011f), (0.03f, 0.011f), (0.03f, 0));
            // Bico de cerâmica por onde o fio sai.
            Box(r, Alu, V(0, -0.26f, 0.004f), 0.036f, 0.03f, 0.03f, 0.004f, 1);
            At(r, "RealPaper", V(0, -0.245f, 0), -Y).Turn(16, (0, 0.009f), (0.03f, 0.009f), (0.05f, 0.006f), (Tip - 0.245f, 0.0042f), (Tip - 0.245f, Gauge * 0.6f));
            // O fio dentro da ponta: encosta por cima à primeira roldana e desce a direito.
            k("RealCopper", default, X, Y, Z).Pipe(Gauge / 2, Wheel, Entry, V(0, -0.0906f, 0), V(0, -Tip, 0));
            // O sensor que conta as voltas, com o cabo.
            Box(r, Black, V(-0.04f, -0.1f, 0.008f), 0.02f, 0.034f, 0.02f, 0.003f);
            Wire(r, 0.003f, 0.02f, V(-0.04f, -0.083f, 0.008f), V(-0.04f, -0.05f, 0.01f), V(-0.03f, -0.02f, 0.04f), V(-0.02f, 0.03f, 0.05f));
            Label(r, Sign, V(0.04f, -0.07f, 0.0178f), -Z, 0.03f, 0.015f, Plaque);
        }

        /// <summary>Uma roldana branca, com o rasgo do fio. O eixo é X.</summary>
        public static void Pulley(On k) => Pulley(k, Wheel, X);
        static void Pulley(On k, float r, Vector3 Z)
        {
            Vector3 X = Vector3.Cross(Y, Z);
            At(k, "RealPaper", default, Z).Turn(Mold.Rough ? 10 : 28, (-0.007f, 0.006f), (-0.007f, r + 0.006f), (-0.004f, r + 0.006f), (0, r - Gauge / 2), (0.004f, r + 0.006f), (0.007f, r + 0.006f), (0.007f, 0.006f));
            if (!Mold.Rough) for (int i = 0; i < 3; i++) { float a = i * Mathf.PI * 2 / 3; At(k, Black, (X * Mathf.Cos(a) + Y * Mathf.Sin(a)) * (r * 0.55f) - Z * 0.0072f, -Z).Turn(10, (0, r * 0.18f), (0.0004f, r * 0.18f), (0.0004f, 0)); }
        }

        // ---------- Rolo de fio: uma célula, com o eixo do rolo em Z ----------

        /// <summary>Altura do eixo, raio das abas, do fio com o rolo cheio e vazio, e meia largura entre abas.</summary>
        public const float Shaft = 0.56f, Rim = 0.4f, Full = 0.33f, Empty = 0.15f, Web = 0.2f;
        /// <summary>O meio da roldana do mastro, e o raio dela.</summary>
        public static readonly Vector3 Mast = V(-0.345f, 1.78f, 0), Eye = V(-0.3f, 1.08f, 0);
        /// <summary>De onde o fio sai da roldana do mastro para a ponta do braço, e do rolo cheio para o olhal.</summary>
        public static readonly Vector3 Leave = Mast + V(-0.034f, 0.0295f, 0), Unreel = V(0.148f, Shaft + 0.295f, 0);
        public const float MastWheel = 0.045f;
        /// <summary>O pé da coluna de luzes, no cimo do mastro.</summary>
        public static readonly Vector3 Lamp = V(-0.3f, 1.86f, -0.36f);

        /// <summary>O cavalete: patins para a empilhadora, dois lados em A, os mancais do eixo, o travão e o mastro com a roldana.</summary>
        public static void Stand(On k)
        {
            foreach (int s in Sides)
            {
                // Patins ao comprido de X, com os bolsos dos garfos.
                Box(k, Dark, V(0, 0.05f, s * 0.36f), 0.92f, 0.1f, 0.1f, 0.008f);
                foreach (int a in Sides) Box(k, Black, V(a * 0.25f, 0.05f, s * 0.411f), 0.18f, 0.06f, 0.004f, 0.002f, 0);
                // Lado em A e o mancal.
                float z = s * 0.3f;
                foreach (int a in Sides) Bar(k, Yellow, V(a * 0.36f, 0.1f, z), V(a * 0.05f, Shaft + 0.02f, z), 0.05f, 0.05f, 0.005f);
                Box(k, Yellow, V(0, 0.3f, z), 0.44f, 0.04f, 0.04f, 0.004f);
                Box(k, "RealGunmetal", V(0, Shaft, z), 0.14f, 0.1f, 0.07f, 0.012f);
                foreach (int a in Sides) Bolts(k, V(a * 0.05f, Shaft + 0.05f, z), default, 1, Y, 0.016f);
                Box(k, Yellow, V(s * 0.41f, 0.125f, 0), 0.05f, 0.05f, 0.62f, 0.005f);
            }
            Rod(k, Shine, V(0, Shaft, -0.37f), V(0, Shaft, 0.37f), 0.024f, 20);
            // Travão: um disco e a pinça, para o rolo não desandar.
            At(k, Steel, V(0, Shaft, -0.245f), -Z).Turn(32, (0, 0.03f), (0, 0.12f), (0.006f, 0.12f), (0.006f, 0.03f));
            Box(k, Red, V(0.09f, Shaft + 0.07f, -0.248f), 0.06f, 0.05f, 0.04f, 0.006f);
            // Mastro, com o braço que leva a roldana até ao meio do rolo.
            Vector3 foot = V(-0.3f, 0.1f, -0.36f);
            Box(k, Yellow, foot + Y * ((Mast.y + 0.08f - 0.1f) / 2), 0.05f, Mast.y + 0.08f - 0.1f, 0.05f, 0.005f);
            Bar(k, Yellow, foot + V(0.1f, 0.02f, 0), foot + V(0, 0.5f, 0), 0.03f, 0.03f, 0.003f);
            Box(k, Yellow, V(-0.3f, Mast.y + 0.075f, -0.2f), 0.05f, 0.05f, 0.37f, 0.005f);
            foreach (int s in Sides) Box(k, Steel, V(Mast.x + 0.02f, Mast.y + 0.02f, s * 0.014f), 0.07f, 0.1f, 0.004f, 0.001f);
            Rod(k, Steel, Mast - Z * 0.02f, Mast + Z * 0.02f, 0.006f, 10);
            // Olhal por onde o fio passa antes de subir.
            Bar(k, Steel, V(Eye.x - 0.02f, Eye.y, -0.335f), V(Eye.x - 0.02f, Eye.y, 0), 0.012f, 0.012f, 0.002f);
            At(k, "RealPaper", Eye, Y).Turn(16, (-0.01f, 0.018f), (0.01f, 0.018f), (0.01f, 0.008f), (-0.01f, 0.008f));
            // O fio do olhal à roldana, e a volta que dá por cima dela.
            var way = new List<Vector3> { Eye };
            for (int i = 0; i < 4; i++) { float a = (17.4f + i * 34.8f) * Mathf.Deg2Rad; way.Add(Mast + V(Mathf.Cos(a), Mathf.Sin(a), 0) * (MastWheel * 1.048f)); }
            way.Add(Leave);
            k("RealCopper", default, X, Y, Z).Pipe(Gauge / 2, MastWheel, way.ToArray());
            Label(k, Sign, V(0.2f, 0.05f, 0.4105f), Z, 0.08f, 0.04f, Plaque);
            RealLine.Signal(k, Lamp);
        }

        public static void MastPulley(On k) => Pulley(k, MastWheel, Z);

        /// <summary>O rolo: duas abas de madeira com as cavilhas, o miolo e os tirantes. Roda à volta de Z.</summary>
        public static void Reel(On k)
        {
            foreach (int s in Sides)
            {
                At(k, "RealPine", V(0, 0, s * Web), Z * s).Turn(Mold.Rough ? 16 : 48, (0, 0.026f), (0, Rim - 0.004f), (0.004f, Rim), (0.03f, Rim), (0.034f, Rim - 0.004f), (0.034f, 0.026f));
                At(k, Steel, V(0, 0, s * (Web + 0.034f)), Z * s).Turn(24, (0, 0.026f), (0, 0.07f), (0.006f, 0.07f), (0.006f, 0.026f));
                if (!Mold.Rough) for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; At(k, Bolt, V(Mathf.Cos(a) * 0.2f, Mathf.Sin(a) * 0.2f, s * (Web + 0.034f)), Z * s).Bolt(0.022f, i); }
            }
            At(k, "RealPine", default, Z).Turn(24, (-Web, Empty - 0.004f), (Web, Empty - 0.004f));
        }

        /// <summary>O fio enrolado no rolo, cheio. Encolhe em X e em Y à medida que se gasta.</summary>
        public static void Coil(On k) => Wound(k, "RealCopper", -Web, Web, Full, 0.012f, 40);

        /// <summary>Fio enrolado à volta de Z, de z0 a z1: uma casca com as espiras em relevo.</summary>
        static void Wound(On k, string m, float z0, float z1, float r, float pitch, int sides)
        {
            int turns = Mold.Rough ? 1 : Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / pitch));
            var p = new List<(float, float)> { (z0, r - pitch * 0.6f) };
            float step = (z1 - z0) / turns;
            for (int i = 0; i < turns; i++) { p.Add((z0 + (i + 0.15f) * step, r - pitch * 0.25f)); p.Add((z0 + (i + 0.5f) * step, r)); p.Add((z0 + (i + 0.85f) * step, r - pitch * 0.25f)); }
            p.Add((z1, r - pitch * 0.6f));
            At(k, m, default, Z).Turn(Mold.Rough ? 10 : sides, p.ToArray());
        }

        // ---------- A peça e o fio ----------

        /// <summary>Meio comprimento da peça, raio do miolo, onde ficam os batentes e o raio deles.</summary>
        public const float Long = 0.26f, Core = 0.045f, Stop = 0.2f, StopR = 0.115f;
        /// <summary>Camadas de fio, troços em que cada uma se desenha e comprimento de um troço.</summary>
        public const int Layers = 3, Bits = 8;
        public const float Bit = (2 * Stop - 0.02f) / Bits;
        /// <summary>Raio de fora de uma camada.</summary>
        public static float Layer(int i) => Core + Gauge * (i + 1) * 0.92f;

        /// <summary>
        /// A peça onde se enrola: um miolo de plástico com dois batentes de seis lados, que não deixam o fio escorregar, e as pontas
        /// por onde os braços pequenos a seguram. O eixo é Z.
        /// </summary>
        public static void Bobbin(On k)
        {
            At(k, "RealPlastic", default, Z).Turn(Mold.Rough ? 10 : 28, (-Long, 0), (-Long, 0.028f), (-Stop - 0.02f, 0.028f), (-Stop - 0.02f, Core), (Stop + 0.02f, Core), (Stop + 0.02f, 0.028f), (Long, 0.028f), (Long, 0));
            foreach (int s in Sides) At(k, "RealPlastic", V(0, 0, s * Stop), Z * s).Plate(Mold.Hex(StopR * 2, 0.26f), -0.01f, 0.01f, 0.003f, 0);
        }

        /// <summary>Um troço de uma camada de fio, com as espiras: de z = 0 a Bit, com o raio da primeira camada.</summary>
        public static void Turns(On k) => Wound(k, "RealCopper", 0, Bit, Layer(0), Gauge, 20);

        /// <summary>Um metro de fio, ao comprido de Z: estica-se entre dois pontos.</summary>
        public static void Thread(On k) => At(k, "RealCopper", default, Z).Turn(6, (0, Gauge / 2), (1, Gauge / 2));
    }
}
