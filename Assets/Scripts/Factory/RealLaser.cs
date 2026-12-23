using UnityEngine;
using On = Factory.RealGrab.On;

namespace Factory
{
    /// <summary>
    /// Acessório do braço para gravar metal com laser: caixa preta com alhetas, lente virada para baixo, cabo amarelo e bocal que
    /// aspira o fumo. Não toca na peça: a cabeça fica parada e é o feixe que anda, a Focus da lente.
    /// </summary>
    public static class RealLaser
    {
        /// <summary>Da flange à lente, e da lente ao sítio que grava.</summary>
        public const float LensAt = 0.2515f, Focus = 0.2f;
        /// <summary>Até onde o feixe chega para cada lado sem mexer o braço.</summary>
        public const float Reach = 0.08f;
        /// <summary>Onde entram o cabo amarelo, vindo de +Y, e a mangueira do fumo, vinda de FumeWay. No espaço da flange.</summary>
        public static readonly Vector3 Fibre = new Vector3(-0.084f, 0.013f, 0);
        static readonly Vector3 Nozzle = new Vector3(-0.185f, -0.175f, 0), Aim = (new Vector3(0, -LensAt - Focus, 0) - Nozzle).normalized;
        public static readonly Vector3 Fume = Nozzle - Aim * 0.012f, FumeWay = -Aim;

        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        const string Steel = "RealSteel", Inox = "RealSatin", Alu = "RealAlu", Black = "RealBlack", Glass = "RealLaserLens", Sign = "RealLabel";

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>A cabeça toda: não tem nada que mexa.</summary>
        public static void Head(On k)
        {
            RealGrab.Neck(k, 0.016f, 0.04f);
            RealPolish.Down(k, Alu).Turn(48, (0.0145f, 0.036f), (0.0145f, 0.046f), (0.0155f, 0.047f), (0.026f, 0.047f));
            // Caixa, com alhetas ao alto à frente, atrás e do lado livre.
            RealBend.Block(k, Black, V(-0.006f, -0.11f, 0), V(0.108f, 0.17f, 0.092f), 0.003f, 0.0025f);
            if (Mold.Rough) RealBend.Block(k, Black, V(-0.003f, -0.115f, 0), V(0.112f, 0.142f, 0.118f), 0, 0);
            else
            {
                for (int i = 0; i < 17; i++)
                    foreach (int s in Sides) k(Black, V(-0.055f + i * 0.0064f, -0.115f, s * 0.045f), X, Y, Z * s).Plate(RealFit.Oblong(0.0027f, 0.142f, 0), 0, 0.0142f, 0.0005f, 1);
                for (int i = 0; i < 13; i++) k(Black, V(0.047f, -0.1275f, (i - 6) * 0.0068f), Z, Y, X).Plate(RealFit.Oblong(0.0027f, 0.117f, 0), 0, 0.0125f, 0.0005f, 1);
            }
            RealPolish.Feed(k, 0.046f);
            RealBend.Block(k, Inox, V(0, -0.2065f, 0), V(0.124f, 0.023f, 0.12f), 0.004f, 0.002f);
            foreach (int s in Sides) foreach (int a in Sides) RealBend.Cap(k, V(a * 0.052f, -0.2065f, s * 0.0597f), Z * s, 0.0036f);
            // Coluna do cabo, com as tampas claras aparafusadas.
            RealBend.Block(k, Black, V(-0.083f, -0.1185f, 0), V(0.042f, 0.197f, 0.09f), 0.003f, 0.0025f);
            foreach (int s in Sides)
            {
                k(Inox, V(-0.083f, -0.1185f, s * 0.0445f), X * s, Y, Z * s).Plate(RealFit.Oblong(0.038f, 0.189f, 0.003f), 0, 0.0042f, 0.0008f, 1);
                foreach (int a in Sides) foreach (int b in Sides) RealBend.Cap(k, V(-0.083f + a * 0.0135f, -0.1185f + b * 0.086f, s * 0.0484f), Z * s, 0.0032f);
            }
            k(Inox, V(-0.1035f, -0.1185f, 0), Z, Y, -X).Plate(RealFit.Oblong(0.082f, 0.189f, 0.003f), 0, 0.0042f, 0.0008f, 1);
            foreach (int a in Sides) foreach (int b in Sides) RealBend.Cap(k, V(-0.1074f, -0.1185f + b * 0.086f, a * 0.035f), -X, 0.0032f);
            k(Sign, V(-0.1079f, -0.075f, 0), -Z, Y, -X).Label(default, 0.03f, 0.03f, 0, new Rect(0, 0, 0.5f, 1));
            // Ficha do cabo amarelo.
            k(Steel, V(Fibre.x, -0.0205f, 0), X, Z, Y).Turn(28, (0, 0.0118f), (0.0065f, 0.0118f), (0.0072f, 0.0098f), (0.0135f, 0.0098f), (0.0142f, 0.0112f), (0.0215f, 0.0112f), (0.0222f, 0.0086f), (0.0275f, 0.0082f), (0.0282f, 0.007f), (0.0355f, 0.0062f), (0.0355f, 0.0045f));
            k(Black, V(Fibre.x, -0.0205f, -0.028f), X, Z, Y).Turn(24, (0, 0.0098f), (0.004f, 0.0098f), (0.0048f, 0.009f), (0.0048f, 0));
            // Lente, funda no aro.
            RealPolish.Down(k, Black).Turn(64, (0.2175f, 0.0485f), (0.2275f, 0.0485f), (0.2282f, 0.0465f), (0.2425f, 0.0465f), (0.2432f, 0.048f), (0.2545f, 0.048f), (0.256f, 0.0465f), (0.256f, 0.0435f), (0.2545f, 0.0418f), (0.2436f, 0.0395f));
            RealPolish.Down(k, Glass).Turn(56, (0.2432f, 0.0402f), (0.2458f, 0.034f), (0.2483f, 0.0262f), (0.2499f, 0.0185f), (0.2509f, 0.01f), (LensAt, 0));
            // Bocal do fumo, numa articulação presa à coluna.
            RealBend.Block(k, Black, V(-0.116f, -0.152f, 0), V(0.024f, 0.022f, 0.026f), 0.003f, 0.0015f);
            k(Steel, V(-0.128f, -0.152f, -0.0165f), X, Y, Z).Turn(24, (0, 0.0085f), (0.0012f, 0.0095f), (0.0318f, 0.0095f), (0.033f, 0.0085f), (0.033f, 0));
            k(Black, default, X, Y, Z).Pipe(0.0068f, 0.01f, V(-0.128f, -0.152f, 0), V(-0.146f, -0.155f, 0), V(-0.16f, -0.174f, 0));
            Vector3 up = Vector3.Cross(Aim, Z);
            k(Black, Nozzle, Z, up, Aim).Turn(44, (-0.012f, 0.0215f), (-0.012f, 0.0245f), (-0.011f, 0.0255f), (0.0015f, 0.0255f), (0.002f, 0.0243f), (0.0034f, 0.0243f), (0.0039f, 0.0255f), (0.022f, 0.0255f), (0.0235f, 0.024f), (0.03f, 0.0235f), (0.036f, 0.025f), (0.082f, 0.0405f), (0.0855f, 0.041f), (0.0865f, 0.0402f), (0.0865f, 0.0388f), (0.082f, 0.0384f), (0.036f, 0.0228f), (0.034f, 0.0215f), (0.034f, 0));
            k(Inox, Nozzle, Z, up, Aim).Turn(36, (0.008f, 0.0253f), (0.008f, 0.0272f), (0.0085f, 0.0276f), (0.0165f, 0.0276f), (0.017f, 0.0272f), (0.017f, 0.0253f));
            RealBend.Cap(k, Nozzle + Aim * 0.0125f + Z * 0.027f, Z, 0.0036f);
        }

        /// <summary>O feixe, da lente para -Y, com um metro: encolhe-se em y até ao comprimento certo.</summary>
        public static void Beam(On k) => k("RealBeam", default, X, Z, -Y).Turn(8, (0, 0.0009f), (1, 0.0005f));

        /// <summary>O clarão no sítio que está a gravar, com o zero na peça.</summary>
        public static void Spark(On k)
        {
            var m = k("RealBeam", default, X, Z, Y);
            m.Turn(14, (0, 0.0026f), (0.0011f, 0.0023f), (0.002f, 0.0013f), (0.0024f, 0));
            if (Mold.Rough) return;
            for (int i = 0; i < 11; i++)
            {
                float a = i * 2.4f, tall = 0.35f + 0.6f * Mathf.Abs(Mathf.Sin(i * 1.7f)), far = 0.006f + 0.007f * Mathf.Abs(Mathf.Sin(i * 2.9f + 1));
                Vector3 way = new Vector3(Mathf.Cos(a), tall, Mathf.Sin(a)).normalized, side = Vector3.Cross(way, Y).normalized;
                k("RealBeam", Y * 0.0008f, side, Vector3.Cross(way, side), way).Turn(4, (0, 0.0005f), (far, 0));
            }
        }
    }
}
