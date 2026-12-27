using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;
using static Factory.RealLift;
using static Factory.RealLine;

namespace Factory
{
    /// <summary>
    /// Separador: um tapete com câmara e, a seguir, uma mesa de rolos com seis tiras que sobem entre os rolos e levam a peça para o
    /// lado. Três saídas: em frente (+Z), direita (+X) e esquerda (-X). Duas células de comprido por uma de largo: z de -1 a 1.
    /// A mesa sozinha (Table, Roller, Strips) serve também ao pulmão.
    /// </summary>
    public static class RealSorter
    {
        /// <summary>Sítio da câmara e meio da mesa, em z.</summary>
        public const float Cam = -0.55f, Mid = 0.5f, Beam = 1.52f;
        public const float RollR = 0.02f, RollPitch = 0.075f;
        public const int Rolls = 13;
        /// <summary>Cimo das tiras em baixo e em cima, a contar do cimo dos rolos; meio comprimento e raio das rodas delas.</summary>
        public const float Down = -0.014f, Up = 0.012f, Reach = 0.385f, Wheel = 0.016f;
        /// <summary>As tiras, contadas do meio da mesa.</summary>
        public static readonly float[] Lanes = { -0.3375f, -0.1875f, -0.0375f, 0.0375f, 0.1875f, 0.3375f };
        /// <summary>O rolo pequeno de cada saída do lado: sítio, raio e quanto passa da altura dos rolos.</summary>
        public const float LipX = 0.487f, LipR = 0.011f, LipUp = 0.002f;
        /// <summary>Pé da coluna de luzes.</summary>
        public static readonly Vector3 Lamp = V(Post1, Beam + RealLine.Tube + 0.005f, Cam);
        /// <summary>O sinal das três setas: meio, para onde se olha de frente e de trás.</summary>
        public static readonly Vector3 Arrows = V(-0.2f, Beam + RealLine.Tube + 0.075f, Cam);

        /// <summary>O que não mexe: tapete com o pórtico da câmara e a armação da mesa.</summary>
        public static void Body(On k)
        {
            Frame(k, -1, -0.002f);
            RealLine.Belt(k, -1, -0.002f);
            Portal(k, Cam, Beam);
            foreach (int s in Sides) { Guide(k, s, -0.98f, Cam - 0.11f); Guide(k, s, Cam + 0.11f, -0.13f); }
            Eye(k, 1, T + 0.05f, -0.075f);
            Eye(k, -1, T + 0.05f, -0.075f, true);
            Camera(k);
            Control(k, V(0.456f, 1.02f, Cam - 0.155f), 0.21f, 0.34f);
            Signal(k, Lamp);
            // Do comando para a câmara e para a coluna, pelo poste.
            Wire(k, 0.006f, 0.03f, V(0.466f, 1.19f, Cam - 0.1f), V(0.466f, 1.3f, Cam - 0.06f), V(0.466f, Beam - 0.03f, Cam - 0.044f), V(0.44f, Beam + 0.03f, Cam - 0.044f), V(0.08f, Beam + 0.03f, Cam - 0.044f), V(0.05f, Beam - 0.05f, Cam - 0.04f), V(0.036f, Beam - 0.06f, Cam - 0.02f));
            Wire(k, 0.006f, 0.03f, V(0.466f, 0.85f, Cam - 0.11f), V(0.466f, 0.6f, Cam - 0.075f), V(0.466f, T - 0.0f, Cam - 0.1f), V(0.44f, 0.28f, Cam - 0.1f), V(0.36f, 0.25f, Cam - 0.02f));
            Table(k, Mid);
        }

        static void Camera(On k)
        {
            float y = Beam;
            Box(k, Black, V(0, y - 0.004f, Cam), 0.13f, 0.01f, 0.09f, 0.002f, 0.8f);
            foreach (int a in Sides) foreach (int b in Sides) Bolts(k, V(a * 0.052f, y - 0.009f, Cam + b * 0.033f), default, 1, -Y, 0.012f);
            Box(k, Black, V(0, y - 0.052f, Cam), 0.074f, 0.088f, 0.074f, 0.006f, 0.6f);
            // Aletas da câmara, objetiva e o aro da luz em três varões.
            if (!Mold.Rough) for (int i = 0; i < 6; i++) Box(k, Black, V(0, y - 0.024f - i * 0.0115f, Cam), 0.082f, 0.004f, 0.082f, 0.001f, 0.6f);
            At(k, "RealGunmetal", V(0, y - 0.096f, Cam), -Y).Turn(30, (0, 0.026f), (0.012f, 0.026f), (0.013f, 0.029f), (0.03f, 0.029f), (0.031f, 0.026f), (0.044f, 0.026f), (0.044f, 0.021f));
            At(k, "RealLens", V(0, y - 0.138f, Cam), -Y).Turn(26, (0, 0.021f), (0.001f, 0));
            At(k, Black, V(0, y - 0.128f, Cam), -Y).Turn(48, (0, 0.042f), (0, 0.094f), (0.005f, 0.1f), (0.024f, 0.1f), (0.026f, 0.098f), (0.026f, 0.092f), (0.022f, 0.091f));
            At(k, Black, V(0, y - 0.128f, Cam), -Y).Turn(48, (0.022f, 0.048f), (0.026f, 0.047f), (0.026f, 0.042f), (0, 0.042f));
            At(k, "RealFoam", V(0, y - 0.15f, Cam), -Y).Turn(48, (0, 0.047f), (0, 0.092f));
            for (int i = 0; i < 3; i++) { float a = i * Mathf.PI * 2 / 3 + 0.5f; Vector3 o = V(Mathf.Cos(a) * 0.05f, 0, Cam + Mathf.Sin(a) * 0.05f); Rod(k, Steel, o + Y * (y - 0.13f), o + Y * (y - 0.006f), 0.0045f, 10); }
            // O sinal das três saídas, em cima da travessa.
            Vector3 c = Arrows;
            Box(k, Black, c, 0.42f, 0.13f, 0.05f, 0.006f, 0.6f);
            foreach (int s in Sides) Box(k, Black, V(c.x + s * 0.14f, Beam + RealLine.Tube + 0.006f, Cam), 0.03f, 0.016f, 0.06f, 0.002f, 0.6f);
            for (int i = -1; i <= 1; i++) Arrow(k, i, false);
        }

        /// <summary>Uma seta do sinal (-1 esquerda, 0 em frente, 1 direita), apagada ou acesa, dos dois lados. As coordenadas são as da máquina.</summary>
        public static void Arrow(On k, int way, bool lit)
        {
            var o = new[] { V2(-0.012f, -0.04f), V2(0.012f, -0.04f), V2(0.012f, 0.002f), V2(0.036f, 0.002f), V2(0, 0.042f), V2(-0.036f, 0.002f), V2(-0.012f, 0.002f) };
            foreach (int s in Sides)
            {
                Vector3 c = Arrows + V(way * 0.13f, 0, s * (0.0252f + (lit ? 0.0006f : 0))), up = way == 0 ? Y : X * way;
                k(lit ? "RealTowerGreen" : "RealTowerGreenOff", c, Vector3.Cross(up, Z * s), up, Z * s).Plate(o, 0, 0.0012f);
            }
        }

        /// <summary>A luz do aro, acesa: o vidro de baixo e a borda, que se vê de lado.</summary>
        public static void Ring(On k) => At(k, "RealRing", V(0, Beam - 0.1505f, Cam), -Y).Turn(48, (0, 0.047f), (0.0045f, 0.049f), (0.0045f, 0.099f), (0.003f, 0.1012f), (-0.011f, 0.1012f), (-0.011f, 0.099f));

        // ---------- Mesa ----------

        /// <summary>A armação da mesa com o meio em z = mid: quadro amarelo à altura dos rolos, pernas, cilindros das tiras e o motor.</summary>
        public static void Table(On k, float mid)
        {
            const float beam = T - 0.052f;
            foreach (int s in Sides)
            {
                // Longarina com os rolos: fica abaixo deles, para as peças saírem por cima.
                Box(k, Yellow, V(s * 0.449f, beam, mid), 0.046f, 0.076f, 0.984f, 0.004f, 1);
                Box(k, Black, V(s * 0.4245f, beam + 0.01f, mid), 0.005f, 0.052f, 0.93f, 0.001f, 1);
                Box(k, Yellow, V(0, beam, mid + s * 0.483f), 0.852f, 0.076f, 0.02f, 0.003f, 1);
                Bolts(k, V(s * 0.472f, beam - 0.022f, mid - 0.4f), V(s * 0.472f, beam - 0.022f, mid + 0.4f), 6, X * s, 0.013f);
                // Rolo pequeno que passa a peça para o tapete do lado.
                Rod(k, Shine, V(s * LipX, T + LipUp - LipR, mid - 0.4f), V(s * LipX, T + LipUp - LipR, mid + 0.4f), LipR, 18);
                foreach (int e in Sides) Box(k, Steel, V(s * 0.482f, T - 0.014f, mid + e * 0.406f), 0.026f, 0.022f, 0.008f, 0.001f, 1);
                foreach (int e in Sides)
                {
                    Vector3 f = V(s * 0.44f, 0, mid + e * 0.44f);
                    Box(k, Yellow, f + Y * ((0.075f + beam - 0.038f) / 2), 0.06f, beam - 0.038f - 0.075f, 0.06f, 0.005f, 1);
                    Box(k, Black, f + Y * 0.075f, 0.064f, 0.008f, 0.064f, 0.002f, 0.5f);
                    Foot(k, f.x, f.z, 0.075f, 0.036f);
                    k(Black, V(s * 0.4712f, beam - 0.038f, f.z), Z * -e, Y, X * s).Plate(new[] { V2(-0.028f, 0.05f), V2(0.1f, 0.05f), V2(0.1f, 0.012f), V2(0.03f, -0.1f), V2(-0.028f, -0.1f) }, 0, 0.005f, 0.0012f, 1);
                    foreach (var (a, b) in new[] { (0, 0.032f), (0.075f, 0.032f), (0, -0.03f), (0, -0.08f) }) Bolts(k, V(s * 0.4762f, beam - 0.038f + b, f.z - e * a), default, 1, X * s, 0.014f);
                }
                Box(k, Yellow, V(s * 0.44f, 0.125f, mid), 0.04f, 0.04f, 0.82f, 0.004f, 1);
                Box(k, Yellow, V(0, 0.125f, mid + s * 0.44f), 0.82f, 0.04f, 0.04f, 0.004f, 1);
                // Cilindros que levantam as tiras, numa travessa.
                Box(k, Alu, V(s * 0.2f, 0.215f, mid), 0.07f, 0.13f, 0.07f, 0.004f, 0.8f);
                Box(k, Black, V(s * 0.2f, 0.284f, mid), 0.072f, 0.01f, 0.072f, 0.002f, 0.4f);
                Box(k, Yellow, V(s * 0.2f, 0.125f, mid), 0.06f, 0.04f, 0.84f, 0.004f, 1);
                if (Mold.Rough) continue;
                At(k, Black, V(s * 0.236f, 0.19f, mid), X * s).Turn(12, (0, 0.007f), (0.013f, 0.007f), (0.014f, 0.005f), (0.022f, 0.005f), (0.022f, 0));
                k("RealAir", default, X, Y, Z).Pipe(0.0035f, 0.03f, V(s * 0.25f, 0.19f, mid), V(s * 0.31f, 0.19f, mid), V(s * 0.33f, 0.16f, mid - 0.1f), V(s * 0.33f, 0.16f, mid - 0.4f), V(s * 0.3f, 0.15f, mid - 0.42f));
            }
            // Motor dos rolos, com a caixa da corrente do lado -X.
            Motor(k, "RealMotorBlue", "RealGrilleBlue", V(-0.12f, 0.22f, mid + 0.26f), X, 0.05f, 0.21f, 0);
            Box(k, "RealMotorBlue", V(-0.265f, 0.22f, mid + 0.26f), 0.09f, 0.11f, 0.1f, 0.01f, 0.7f);
            Box(k, Steel, V(-0.16f, 0.159f, mid + 0.26f), 0.34f, 0.012f, 0.14f, 0.002f, 1);
        }

        /// <summary>Um rolo, ao longo de X, com a origem no eixo.</summary>
        public static void Roller(On k, float half = 0.408f)
        {
            const float r = RollR;
            At(k, "RealRoll", default, X).Turn(24, (-half, 0.008f), (-half, r - 0.003f), (-half + 0.003f, r), (half - 0.003f, r), (half, r - 0.003f), (half, 0.008f));
            Rod(k, Steel, V(-half - 0.016f, 0, 0), V(half + 0.016f, 0, 0), 0.0065f, 10);
        }

        /// <summary>O que sobe: as seis tiras com as rodas, as réguas, o veio e o quadro que as junta por baixo dos rolos. O zero é o cimo das tiras, no meio da mesa.</summary>
        public static void Strips(On k, float reach = Reach)
        {
            const float thick = 0.0035f, r = Wheel;
            float f = reach / Reach;
            foreach (float z in Lanes)
            {
                var rows = new System.Collections.Generic.List<Vector3[]>();
                int bend = Mold.Rough ? 2 : 8;
                void Row(float x, float t) { Vector3 p = V(x + Mathf.Sin(t) * r, -r + Mathf.Cos(t) * r, z); rows.Add(new[] { p - Z * 0.011f, p + Z * 0.011f }); }
                for (int i = 0; i <= bend; i++) Row(reach, i * Mathf.PI / bend);
                for (int i = 0; i <= bend; i++) Row(-reach, Mathf.PI + i * Mathf.PI / bend);
                rows.Add(rows[0]);
                k("RealTeal", default, X, Y, Z).Loft(rows.ToArray(), p => V(p.x - Mathf.Clamp(p.x, -reach, reach), p.y + r, 0), true);
                foreach (int s in Sides) At(k, "RealMotorGrey", V(s * reach, -r, z), Z).Turn(18, (-0.0095f, 0), (-0.0095f, r - thick), (0.0095f, r - thick), (0.0095f, 0));
                Box(k, Alu, V(0, -r, z), reach * 2 - 0.05f, r * 2 - thick * 2 - 0.002f, 0.014f, 0.001f, 0.6f);
                foreach (int s in Sides) Box(k, Galva, V(s * 0.3f * f, -0.047f, z), 0.03f, 0.05f, 0.012f, 0.001f, 1);
                foreach (int s in Sides) Box(k, Galva, V(s * 0.36f * f, -0.026f, z + 0.0115f), 0.075f, 0.016f, 0.002f, 0.0005f, 1);
            }
            foreach (int s in Sides) Box(k, Galva, V(s * 0.3f * f, -0.082f, 0), 0.05f, 0.022f, 0.74f, 0.002f, 1);
            foreach (int e in Sides) Box(k, Galva, V(0, -0.082f, e * 0.09f), 0.6f * f - 0.04f, 0.02f, 0.04f, 0.002f, 1);
            foreach (int s in Sides) Rod(k, Shine, V(s * 0.2f * f, -0.17f, 0), V(s * 0.2f * f, -0.082f, 0), 0.01f, 14);
            foreach (int s in Sides) Box(k, Steel, V(s * 0.2f * f, -0.076f, 0), 0.06f, 0.008f, 0.22f, 0.001f, 1);
        }

        /// <summary>As emendas das tiras, um traço claro em cada uma, para se ver que andam.</summary>
        public static void Splice(On k) { foreach (float z in Lanes) Box(k, "RealPaintWhite", V(0, 0.0001f, z), 0.006f, 0.0008f, 0.018f, 0, 0); }

        /// <summary>Onde estão as emendas depois de as tiras andarem s (para +X).</summary>
        public static Vector3 SpliceAt(float s, out Quaternion turn, float reach = Reach)
        {
            float flat = 2 * reach, arc = Mathf.PI * Wheel;
            s = Mathf.Repeat(s, 2 * (flat + arc));
            float t = s < flat ? 0 : s < flat + arc ? (s - flat) / Wheel : s < 2 * flat + arc ? Mathf.PI : Mathf.PI + (s - 2 * flat - arc) / Wheel;
            const float r = Wheel - 0.0004f;
            float x = s < flat ? s - reach : s < flat + arc ? reach : s < 2 * flat + arc ? reach - (s - flat - arc) : -reach;
            turn = Quaternion.Euler(0, 0, -t * Mathf.Rad2Deg);
            return V(x + Mathf.Sin(t) * r, -Wheel + Mathf.Cos(t) * r, 0);
        }
    }
}
