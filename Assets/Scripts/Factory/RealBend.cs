using System.Collections.Generic;
using UnityEngine;
using On = Factory.RealGrab.On;

namespace Factory
{
    /// <summary>
    /// Dois acessórios do braço para dobrar metal: a prensa, com a lâmina em V que desce contra um bloco, e a roda de curvar tubo.
    /// No espaço da flange do punho, a pendurar para -Y. Só dependem de Mold e das peças comuns de RealGrab e RealPolish.
    /// </summary>
    public static class RealBend
    {
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        const string Gun = "RealGunmetal", Steel = "RealSteel", Inox = "RealSatin", Black = "RealBlack", Brass = "RealBrass", Hose = "RealHose", Sign = "RealLabel";

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>Contorno que não perde cantos ao longe: a simplificação do Mold deita fora o último sítio, por isso repete-se o primeiro.</summary>
        internal static Vector2[] Shut(Vector2[] o)
        {
            if (!Mold.Rough) return o;
            var all = new List<Vector2>(o) { o[0] };
            return all.ToArray();
        }

        /// <summary>Bloco com as arestas quebradas, pelo meio e pelo tamanho.</summary>
        internal static void Block(On k, string mat, Vector3 c, Vector3 size, float round = 0.002f, float bevel = 0.0015f) =>
            k(mat, c, X, Y, Z).Plate(RealFit.Oblong(size.x, size.y, round, 2), -size.z / 2, size.z / 2, bevel, 1);

        /// <summary>Parafuso de cabeça redonda com o furo sextavado, a sair de o para dir.</summary>
        internal static void Cap(On k, Vector3 o, Vector3 dir, float r)
        {
            if (Mold.Rough) return;
            Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? X : Y).normalized;
            float h = r * 0.75f;
            k("RealBolt", o, side, Vector3.Cross(dir, side), dir).Turn(18, (0, r), (h - r * 0.14f, r), (h, r * 0.86f), (h, r * 0.56f), (h * 0.35f, r * 0.52f), (h * 0.35f, 0));
        }

        // ---------- Prensa de dobrar chapa ----------

        /// <summary>Da flange ao gume da lâmina, com o cilindro recolhido, e quanto ele estica.</summary>
        public const float PressLen = 0.268f, PressStroke = 0.066f;
        /// <summary>Comprimento da dobra que faz de uma vez.</summary>
        public const float BladeWide = 0.4f;
        /// <summary>As duas mangueiras do óleo: a do braço e outra ao lado. No espaço da flange, a entrar de cima para baixo.</summary>
        public static readonly Vector3 Oil = RealPolish.Plug, OilBack = RealPolish.Plug + Vector3.right * 0.046f;
        const float PostX = 0.059f, PostZ = 0.168f;

        /// <summary>Corpo: o bloco de cima, o cilindro, as buchas das guias e as duas ligações do óleo.</summary>
        public static void PressBody(On k)
        {
            RealGrab.Neck(k, 0.016f, 0.04f);
            RealPolish.Down(k, Black).Turn(48, (0.0145f, 0.036f), (0.0145f, 0.0455f), (0.0235f, 0.0455f), (0.0235f, 0.03f));
            Block(k, Gun, V(0, -0.052f, 0), V(0.16f, 0.058f, 0.4f), 0.003f, 0.0025f);
            foreach (int s in Sides)
            {
                foreach (int a in Sides) foreach (int b in Sides) Cap(k, V(a * 0.066f, -0.052f + b * 0.018f, s * 0.1995f), Z * s, 0.0055f);
                for (int i = -1; i <= 1; i++) if (s < 0 || i != 0) Cap(k, V(s * 0.0795f, -0.052f, i * 0.12f), X * s, 0.0065f);
                // Rego da tampa do cilindro.
                k(Black, V(0, -0.0225f, s * 0.115f), X, Z, Y).Plate(RealFit.Oblong(0.158f, 0.0012f, 0), 0, 0.0008f);
            }
            RealPolish.Down(k, Black).Turn(56, (0.0795f, 0.0535f), (0.085f, 0.0535f), (0.0855f, 0.0522f), (0.119f, 0.0522f), (0.1195f, 0.0535f), (0.1235f, 0.0535f), (0.125f, 0.052f), (0.125f, 0.0335f));
            foreach (int a in Sides)
                foreach (int b in Sides)
                {
                    k(Brass, V(a * PostX, 0, b * PostZ), X, Z, -Y).Turn(24, (0.08f, 0.0175f), (0.087f, 0.0175f), (0.0882f, 0.0163f), (0.0882f, 0.0112f));
                    k(Steel, V(a * PostX, -0.0235f, b * PostZ), X, Z, Y).Turn(24, (0, 0.0175f), (0.0035f, 0.0175f), (0.0048f, 0.0163f), (0.0048f, 0.0112f));
                }
            // Bloco das ligações, ao lado.
            Block(k, Gun, V(0.119f, -0.047f, 0), V(0.08f, 0.044f, 0.07f), 0.003f, 0.002f);
            foreach (int s in Sides) foreach (int a in Sides) Cap(k, V(0.119f + a * 0.03f, -0.057f, s * 0.0348f), Z * s, 0.0045f);
            foreach (var o in new[] { Oil, OilBack })
                k(Steel, V(o.x, -0.0255f, 0), X, Z, Y).Turn(28, (0, 0.0135f), (0.0135f, 0.0135f)).Nut(0.001f, 0.033f, 0.009f, 0.2f).Nut(0.0125f, 0.036f, 0.011f, 0.5f)
                    .Turn(32, (0.0232f, 0.0195f), (0.0245f, 0.0222f), (0.031f, 0.0222f), (0.0315f, 0.0214f), (0.0325f, 0.0214f), (0.033f, 0.0222f), (0.043f, 0.0222f), (0.0445f, 0.0212f), (0.0445f, 0.012f));
        }

        /// <summary>O que desce: a haste, as quatro guias, o porta-lâmina e a lâmina em V, com 40 cm.</summary>
        public static void PressRam(On k)
        {
            RealPolish.Down(k, Steel).Turn(40, (0.045f, 0.0325f), (0.137f, 0.0325f));
            foreach (int a in Sides) foreach (int b in Sides)
                    k(Steel, V(a * PostX, 0, b * PostZ), X, Z, -Y).Turn(24, (-0.0475f, 0), (-0.0475f, 0.0052f), (-0.044f, 0.0055f), (-0.044f, 0.0098f), (-0.0428f, 0.011f), (0.137f, 0.011f));
            Block(k, Gun, V(0, -0.156f, 0), V(0.15f, 0.042f, BladeWide), 0.003f, 0.0025f);
            foreach (int s in Sides)
            {
                foreach (int a in Sides) Cap(k, V(a * 0.06f, -0.156f, s * (BladeWide / 2 - 0.0005f)), Z * s, 0.0065f);
                for (int i = 0; i < 5; i++) Cap(k, V(s * 0.0745f, -0.156f, (i - 2) * 0.08f), X * s, 0.0065f);
            }
            var v = Mold.Round(5, (-0.074f, 0.1765f, 0), (0.074f, 0.1765f, 0), (0.074f, 0.194f, 0.0015f), (0, PressLen + 0.0012f, 0.003f), (-0.074f, 0.194f, 0.0015f));
            k(Inox, default, X, -Y, Z).Plate(Shut(v), -BladeWide / 2, BladeWide / 2, 0.0008f, 1);
        }

        /// <summary>Altura do bloco de baixo e metade da abertura da ranhura.</summary>
        public const float DieHigh = 0.1f, DieHalf = 0.066f;

        /// <summary>O bloco com a ranhura em V, pousado em y = 0, onde a lâmina empurra a chapa. É à parte do braço.</summary>
        public static void PressDie(On k)
        {
            const float w = 0.115f, h = DieHigh;
            var v = Mold.Round(3, (-w, 0, 0.002f), (w, 0, 0.002f), (w, h, 0.002f), (DieHalf, h, 0.003f), (0.005f, 0.033f, 0.002f), (-0.005f, 0.033f, 0.002f), (-DieHalf, h, 0.003f), (-w, h, 0.002f));
            k(Gun, default, X, Y, Z).Fan(Shut(v), new Vector2(0, 0.014f), -0.21f, 0.21f, 0.0015f, 1);
            foreach (int s in Sides) foreach (int a in Sides) Cap(k, V(a * 0.092f, 0.022f, s * 0.2098f), Z * s, 0.0065f);
        }

        /// <summary>
        /// A que altura fica o vinco, na face de cima, quando cada aba de uma chapa desta grossura já subiu este ângulo, em radianos.
        /// A chapa apoia-se nos dois cantos da ranhura.
        /// </summary>
        public static float Crease(float angle, float thick) => DieHigh + (thick - DieHalf * Mathf.Sin(angle)) / Mathf.Cos(angle);
        /// <summary>Até onde a prensa dobra cada aba.</summary>
        public const float BendMost = 43 * Mathf.Deg2Rad;

        // ---------- Roda de curvar tubo ----------

        /// <summary>Raio do tubo, raio da curva ao meio do tubo, e onde está o eixo da roda no espaço da flange. A roda gira à volta de Z.</summary>
        public const float TubeR = 0.016f, CurveR = 0.066f;
        public static readonly Vector3 Hub = new Vector3(0, -0.25f, 0);
        /// <summary>Em que plano, à frente da flange, passa o tubo.</summary>
        public const float TubeZ = 0.075f;
        /// <summary>Quanto se afastam a garra e o calço para largar o tubo.</summary>
        public const float Open = 0.04f;

        /// <summary>Corpo: a caixa das engrenagens, o motor deitado e o braço que segura o calço.</summary>
        public static void TubeBody(On k)
        {
            RealGrab.Neck(k, 0.016f, 0.04f);
            RealPolish.Down(k, Black).Turn(48, (0.0145f, 0.036f), (0.0145f, 0.0455f), (0.0275f, 0.0455f));
            var box = Mold.Round(3, (-0.058f, -0.026f, 0.003f), (-0.058f, -0.215f, 0.003f), (-0.034f, -0.302f, 0.014f), (0.034f, -0.302f, 0.014f), (0.058f, -0.215f, 0.003f), (0.058f, -0.026f, 0.003f));
            k(Gun, default, X, Y, Z).Plate(Shut(box), -0.056f, 0.026f, 0.003f, 1);
            var lid = Mold.Round(3, (-0.049f, -0.036f, 0.006f), (-0.049f, -0.176f, 0.006f), (0.049f, -0.176f, 0.006f), (0.049f, -0.036f, 0.006f));
            k(Black, default, X, Y, Z).Plate(Shut(lid), 0.025f, 0.0315f, 0.0015f, 1);
            foreach (int a in Sides) foreach (float y in new[] { -0.045f, -0.106f, -0.167f }) Cap(k, V(a * 0.041f, y, 0.0312f), Z, 0.0046f);
            k(Sign, V(0, -0.075f, 0.0318f), -X, Y, Z).Label(default, 0.044f, 0.022f, 0, new Rect(0.5f, 0, 0.5f, 0.5f));
            foreach (int a in Sides) foreach (float y in new[] { -0.05f, -0.12f, -0.19f }) Cap(k, V(a * 0.044f, y, -0.0555f), -Z, 0.0055f);
            // O eixo da roda.
            k(Gun, Hub, X, Y, Z).Turn(48, (0.02f, 0.044f), (0.0375f, 0.044f), (0.0395f, 0.042f), (0.0395f, 0.02f));
            RealPolish.Feed(k, 0.056f);
            // Sem-fim: um bloco de aço claro com a ponta do veio à frente, e o motor.
            Block(k, Inox, V(0.0775f, -0.136f, -0.012f), V(0.043f, 0.078f, 0.072f), 0.003f, 0.002f);
            foreach (int a in Sides) foreach (int b in Sides) Cap(k, V(0.0775f + a * 0.0145f, -0.136f + b * 0.031f, 0.0238f), Z, 0.0036f);
            k(Steel, V(0.0775f, -0.136f, 0.023f), X, Y, Z).Turn(32, (0, 0.0165f), (0.0045f, 0.0165f), (0.0055f, 0.0155f), (0.0055f, 0.0105f), (0.0115f, 0.0105f), (0.012f, 0.0145f), (0.0175f, 0.0145f), (0.0185f, 0.0135f), (0.0185f, 0));
            Vector3 m = V(0.0985f, -0.136f, -0.012f);
            k(Black, m, Z, Y, X).Plate(RealFit.Oblong(0.07f, 0.07f, 0.004f), 0, 0.009f, 0.0015f, 1).Plate(RealFit.Oblong(0.06f, 0.06f, 0.007f), 0.009f, 0.0125f).Plate(RealFit.Oblong(0.064f, 0.064f, 0.006f), 0.0125f, 0.075f, 0.0015f, 1).Plate(RealFit.Oblong(0.058f, 0.058f, 0.006f), 0.075f, 0.0775f).Plate(RealFit.Oblong(0.064f, 0.064f, 0.006f), 0.0775f, 0.099f, 0.002f, 1);
            foreach (int a in Sides) foreach (int b in Sides) Cap(k, m + V(-0.0002f, b * 0.0285f, a * 0.0285f) + X * 0.0092f, X, 0.0038f);
            foreach (float at in new[] { 0.034f, 0.088f }) k(Black, m + V(at, 0.0315f, 0), X, Z, Y).Turn(20, (0, 0.0085f), (0.006f, 0.0085f), (0.007f, 0.007f), (0.013f, 0.007f), (0.0135f, 0.0046f));
            k(Hose, default, X, Y, Z).Pipe(0.0042f, 0.016f, m + V(0.034f, 0.042f, 0), m + V(0.034f, 0.066f, 0), m + V(0.088f, 0.066f, 0), m + V(0.088f, 0.042f, 0));
            // Braço do calço: passa por trás do tubo e tem o pé por baixo.
            Block(k, Gun, V(0.072f, -0.3f, 0.004f), V(0.066f, 0.224f, 0.044f), 0.003f, 0.002f);
            Block(k, Gun, V(0.072f, -0.4f, 0.0555f), V(0.066f, 0.024f, 0.091f), 0.003f, 0.002f);
            foreach (int a in Sides) { Cap(k, V(0.072f + a * 0.022f, -0.4f, 0.1008f), Z, 0.0048f); Cap(k, V(0.072f + a * 0.022f, -0.215f, 0.0258f), Z, 0.005f); Cap(k, V(0.072f + a * 0.022f, -0.24f, 0.0258f), Z, 0.005f); }
            foreach (float x in Rods) k(Brass, V(x, -0.388f, TubeZ), X, Z, Y).Turn(20, (-0.001f, 0.0115f), (0.0022f, 0.0115f), (0.003f, 0.0107f), (0.003f, 0.0072f));
        }

        static readonly float[] Rods = { 0.0545f, 0.0895f };

        /// <summary>Contorno de um mordente: um bloco com meia cana em cima, para o tubo.</summary>
        static Vector2[] Jaw(float half, float deep)
        {
            const float r = TubeR + 0.0004f, gap = -0.002f;
            var l = new List<Vector2> { new Vector2(-half, -deep), new Vector2(half, -deep), new Vector2(half, gap) };
            float from = Mathf.Asin(-gap / r);
            for (int i = 0; i <= 14; i++) { float a = -from - (Mathf.PI - 2 * from) * i / 14; l.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r); }
            l.Add(new Vector2(-half, gap));
            return l.ToArray();
        }

        static void Grip(On k, string mat, float x0, float x1, float y, bool under, float half, float deep) =>
            k(mat, V(0, y, TubeZ), Z, under ? Y : -Y, X).Fan(Shut(Jaw(half, deep)), new Vector2(0, -(deep + TubeR) / 2 - 0.0002f), x0, x1, 0.0008f, 1);

        /// <summary>O calço de encosto: aguenta o tubo por baixo enquanto a roda puxa. Desce Open para largar.</summary>
        public static void TubePad(On k)
        {
            Grip(k, Inox, 0.006f, 0.112f, Hub.y - CurveR, true, 0.0225f, 0.03f);
            foreach (float x in Rods) k(Steel, V(x, Hub.y - CurveR - 0.0295f, TubeZ), X, Z, -Y).Turn(20, (0, 0.007f), (0.0455f, 0.007f), (0.0465f, 0.006f), (0.0465f, 0));
        }

        /// <summary>O que gira, com o eixo no zero (Hub): a roda com a ranhura, o prato e o mordente de dentro.</summary>
        public static void TubeWheel(On k)
        {
            const float r = CurveR + 0.004f, g = TubeR + 0.0004f, a0 = 0.053f, a1 = TubeZ * 2 - a0;
            var p = new List<(float, float)> { (a0, 0.02f), (a0, r - 0.0015f), (a0 + 0.0015f, r), (TubeZ - g - 0.0008f, r), (TubeZ - g, r - 0.0008f) };
            for (int i = 0; i <= 16; i++) { float a = Mathf.PI * i / 16; p.Add((TubeZ - Mathf.Cos(a) * g, CurveR - Mathf.Sin(a) * g)); }
            p.AddRange(new[] { (TubeZ + g, r - 0.0008f), (TubeZ + g + 0.0008f, r), (a1 - 0.0015f, r), (a1, r - 0.0015f), (a1, 0.052f), (a1 - 0.0007f, 0.0513f), (a1 - 0.0007f, 0.0503f), (a1, 0.0496f), (a1, 0.0235f) });
            k(Inox, default, X, Y, Z).Turn(80, p.ToArray());
            k(Black, default, X, Y, Z).Turn(40, (a1 - 0.002f, 0.024f), (a1 + 0.0022f, 0.024f), (a1 + 0.0032f, 0.023f), (a1 + 0.0032f, 0.0062f), (a1 - 0.004f, 0.0056f), (a1 - 0.004f, 0));
            foreach (int s in Sides) k(Black, V(s * 0.037f, 0, a1 + 0.0002f), X, Y, Z).Turn(14, (0, 0.0034f), (0.0001f, 0.0034f), (0.0001f, 0));
            var arm = Mold.Round(4, (0.034f, 0.034f, 0.026f), (-0.046f, 0.034f, 0.026f), (-0.094f, -0.044f, 0.008f), (-0.094f, -0.104f, 0.006f), (-0.016f, -0.104f, 0.006f), (0.034f, -0.034f, 0.026f));
            k(Gun, default, X, Y, Z).Plate(Shut(arm), 0.0412f, 0.0512f, 0.0012f, 1);
            Grip(k, Inox, -0.092f, -0.0615f, -CurveR, false, 0.0215f, 0.0245f);
            Block(k, Gun, V(-0.0767f, -0.0525f, 0.0525f), V(0.0305f, 0.024f, 0.004f), 0.001f, 0.0005f);
            foreach (float y in new[] { -0.0455f }) foreach (float x in new[] { -0.0835f, -0.07f }) Cap(k, V(x, y, TubeZ + 0.0213f), Z, 0.0034f);
        }

        /// <summary>A garra: prende o tubo contra a roda, por fora. Anda com TubeWheel e afasta-se Open para -Y.</summary>
        public static void TubeClamp(On k)
        {
            Grip(k, Gun, -0.091f, -0.018f, -CurveR, true, 0.0225f, 0.036f);
            foreach (float x in new[] { -0.08f, -0.0545f, -0.029f }) Cap(k, V(x, -CurveR - 0.027f, TubeZ + 0.0222f), Z, 0.0052f);
            foreach (float x in new[] { -0.072f, -0.037f }) Cap(k, V(x, -CurveR - 0.0358f, TubeZ), -Y, 0.0058f);
        }
    }
}
