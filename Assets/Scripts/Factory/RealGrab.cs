using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Dois acessórios para o braço pegar em peças por cima: ventosas, para vidro, e íman, para ferro.
    /// Estão no espaço da flange do punho e penduram para -Y; prendem-se onde se prende qualquer outra ponta. Cada um tem o
    /// corpo, parado, e a cabeça, que encosta à peça e recua Give metros contra as molas (as molas encolhem à parte).
    /// Só dependem de Mold, como o RealArm.
    /// </summary>
    public static class RealGrab
    {
        public delegate Mold On(string mat, Vector3 o, Vector3 x, Vector3 y, Vector3 z);

        /// <summary>Da flange às bocas das ventosas e à face do íman, com as molas soltas.</summary>
        public const float CupLen = 0.256f, MagLen = 0.182f;
        /// <summary>Quanto a cabeça recua quando encosta à peça.</summary>
        public const float Give = 0.008f;
        /// <summary>Onde acaba a mangueira do braço, no espaço da flange. Entra a direito, de cima para baixo.</summary>
        public static readonly Vector3 Plug = new Vector3(0.135f, 0, 0);

        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        static readonly Rect Danger = new Rect(0, 0, 0.5f, 1), Plaque = new Rect(0.5f, 0, 0.5f, 0.5f);
        const string Alu = "RealAlu", Steel = "RealSteel", Dark = "RealFrame", Black = "RealBlack", Bolt = "RealBolt", Rubber = "RealRubber", Brass = "RealBrass",
            Air = "RealAir", Hose = "RealHose", Red = "RealMagnet", Sign = "RealLabel", Cup = "RealCup", Resin = "RealResin", Led = "RealLed";

        /// <summary>Prato de aço que aparafusa à flange, igual ao das outras pontas.</summary>
        internal static void Neck(On k, float low, float r)
        {
            k(Steel, default, X, Z, -Y).Turn(40, (0, 0), (0, 0.047f), (0.001f, 0.049f), (0.012f, 0.049f), (0.014f, 0.047f), (0.014f, r), (low, r));
            k(Bolt, default, X, Z, -Y).Bolts(6, 0.0405f, 0.014f, 0.009f);
        }

        /// <summary>União preta por onde entra a mangueira do braço, pousada em at.</summary>
        internal static void Socket(On k, Vector3 at)
        {
            float low = at.y;
            k(Black, at, X, Z, Y).Plate(Mold.Hex(0.054f, 0.3f), 0, 0.01f, 0.0015f, 1).Turn(28, (0.01f, 0.0255f), (-low + 0.012f, 0.0255f), (-low + 0.015f, 0.0235f), (-low + 0.015f, 0.012f));
        }

        // ---------- Ventosas ----------

        /// <summary>Onde estão as quatro ventosas, a contar do meio.</summary>
        public const float CupX = 0.24f, CupZ = 0.155f;
        const float BeamTop = -0.062f, W = 0.04f, Low = BeamTop - W * 2, Guide = Low - 0.017f, Spring = 0.03f, HubTop = Guide - Spring, HubLow = HubTop - 0.02f;

        /// <summary>Perfil de alumínio de 40 mm, com um rasgo em T em cada face.</summary>
        static Vector2[] Profile()
        {
            const float h = W / 2;
            var one = new[] { new Vector2(-h + 0.0012f, -h), new Vector2(-0.0042f, -h), new Vector2(-0.0042f, -h + 0.0045f), new Vector2(-0.0095f, -h + 0.0045f), new Vector2(-0.0095f, -h + 0.0075f), new Vector2(-0.005f, -h + 0.012f),
                new Vector2(0.005f, -h + 0.012f), new Vector2(0.0095f, -h + 0.0075f), new Vector2(0.0095f, -h + 0.0045f), new Vector2(0.0042f, -h + 0.0045f), new Vector2(0.0042f, -h), new Vector2(h - 0.0012f, -h), new Vector2(h, -h + 0.0012f) };
            var all = new List<Vector2>();
            for (int i = 0; i < 4; i++)
                foreach (var p in one) all.Add(i == 0 ? p : i == 1 ? new Vector2(-p.y, p.x) : i == 2 ? -p : new Vector2(p.y, -p.x));
            return all.ToArray();
        }

        /// <summary>Barra de perfil centrada em c, ao longo de dir, com tampas de plástico nas pontas.</summary>
        static void Beam(On k, Vector3 c, Vector3 dir, float half)
        {
            Vector3 side = Vector3.Cross(Y, dir);
            k(Alu, c, side, Y, dir).Plate(Mold.Rough ? Mold.Rect(W, W, 0) : Profile(), -half, half);
            foreach (int s in Sides) k(Black, c, side, Y, dir * s).Plate(Mold.Rect(W, W, 0.003f), half, half + 0.004f, 0.0012f, 1);
        }

        /// <summary>
        /// Corpo das ventosas: uma barra a todo o comprido e duas atravessadas, o bloco do vácuo em cima com a válvula, o
        /// silenciador e o mostrador, as guias das molas e um tubo azul para cada ventosa.
        /// </summary>
        public static void CupBody(On k)
        {
            Neck(k, 0.03f, 0.038f);
            // Do prato à barra: um bloco com quatro parafusos e a chapa que o prende.
            k(Alu, default, X, Z, Y).Plate(Mold.Rect(0.092f, 0.092f, 0.012f, 4), -0.052f, -0.022f, 0.003f, 1).Plate(Mold.Rect(0.15f, 0.12f, 0.012f, 4), BeamTop, -0.0515f, 0.002f, 1);
            foreach (int a in Sides) foreach (int b in Sides) k(Bolt, new Vector3(a * 0.062f, -0.0515f, b * 0.044f), X, Z, Y).Bolt(0.012f, a + b);
            Beam(k, Y * (BeamTop - W / 2), X, 0.285f);
            foreach (int s in Sides)
            {
                Beam(k, new Vector3(s * CupX, BeamTop - W * 1.5f, 0), Z, 0.195f);
                // Cantoneiras que prendem uma barra à outra.
                foreach (int z in Sides)
                {
                    var c = new Vector3(s * CupX - s * W / 2, BeamTop - W, z * W / 2);
                    k(Alu, c + X * (s * 0.02f), Z * z, Y, X).Plate(new[] { new Vector2(0, 0), new Vector2(0.034f, 0), new Vector2(0.034f, 0.005f), new Vector2(0.007f, 0.032f), new Vector2(0, 0.032f) }, -0.014f, 0.014f, 0.0012f, 1);
                    k(Bolt, c + new Vector3(s * 0.02f, 0.0045f, z * 0.024f), X, Z, Y).Bolt(0.0095f, s + z);
                    k(Bolt, c + new Vector3(s * 0.02f, 0.02f, z * 0.0065f), X, Y, Z * z).Bolt(0.0095f, s - z);
                }
            }
            foreach (int x in Sides)
                foreach (int z in Sides)
                {
                    var c = new Vector3(x * CupX, Low, z * CupZ);
                    // Guia de bronze num bloco preso por baixo da barra.
                    k(Dark, c, X, Z, -Y).Plate(Mold.Rect(0.05f, 0.056f, 0.006f, 4), -0.001f, 0.0125f, 0.002f, 1);
                    k(Brass, c, X, Z, -Y).Turn(24, (0.012f, 0.0165f), (0.0155f, 0.0165f), (0.017f, 0.015f), (0.017f, 0.0075f));
                    foreach (int s in Sides) k(Bolt, c + new Vector3(0, -0.0125f, s * 0.0215f), X, Z, -Y).Bolt(0.0065f, s + x);
                }
            // Bloco do vácuo.
            const float x0 = 0.082f, x1 = 0.232f, mid = (x0 + x1) / 2, top = -0.018f;
            k(Alu, new Vector3(mid, 0, 0), X, Z, Y).Plate(Mold.Rect(x1 - x0, 0.062f, 0.004f), BeamTop, top, 0.0015f, 1);
            Socket(k, Plug + Y * top);
            // Válvula com a bobina, e o silenciador de bronze na ponta.
            k(Black, new Vector3(0.196f, 0, 0), X, Z, Y).Plate(Mold.Rect(0.05f, 0.036f, 0.004f), top, top + 0.028f, 0.002f, 1).Plate(Mold.Rect(0.034f, 0.03f, 0.005f), top + 0.028f, top + 0.052f, 0.003f, 1);
            k(Steel, new Vector3(0.196f, 0, 0), X, Z, Y).Turn(18, (top + 0.051f, 0.008f), (top + 0.056f, 0.008f), (top + 0.0575f, 0.0065f), (top + 0.0575f, 0));
            k(Black, new Vector3(x1, -0.04f, 0), Z, Y, X).Turn(24, (0, 0.0145f), (0.008f, 0.0145f), (0.0095f, 0.013f));
            var fins = new List<(float, float)>();
            for (int i = 0; i < 7; i++) fins.AddRange(new[] { (0.009f + i * 0.006f, 0.012f), (0.0125f + i * 0.006f, 0.012f), (0.013f + i * 0.006f, 0.0105f), (0.0148f + i * 0.006f, 0.0105f) });
            fins.AddRange(new[] { (0.052f, 0.012f), (0.056f, 0.009f), (0.056f, 0) });
            k(Brass, new Vector3(x1, -0.04f, 0), Z, Y, X).Turn(24, fins.ToArray());
            // Mostrador do vácuo de um lado, chapa do outro.
            k(Black, new Vector3(0.196f, -0.04f, -0.031f), X, Y, -Z).Plate(Mold.Rect(0.05f, 0.03f, 0.004f), 0, 0.008f, 0.0015f, 1);
            Digits(k, new Vector3(0.196f, -0.0375f, -0.0392f), X);
            k(Sign, new Vector3(0.196f, -0.04f, 0.0314f), -X, Y, Z).Label(default, 0.044f, 0.022f, 0, Plaque);
            // Quatro tubos: saem do bloco, dois de cada lado, e descem ao lado de cada ventosa.
            foreach (int z in Sides)
                foreach (int x in Sides)
                {
                    var from = new Vector3(x > 0 ? 0.15f : 0.108f, -0.04f, z * 0.031f);
                    k(Black, from, X, Y, Z * z).Turn(18, (0, 0.0095f), (0.01f, 0.0095f), (0.011f, 0.0085f));
                    k(Air, from, X, Y, Z * z).Turn(18, (0.0105f, 0.0082f), (0.014f, 0.0082f), (0.015f, 0.007f), (0.015f, 0));
                    float down = x * (CupX - 0.048f), high = x > 0 ? -0.047f : -0.034f;
                    k(Air, default, X, Y, Z).Pipe(0.0045f, 0.032f, from + Z * (z * 0.01f), new Vector3(from.x, -0.04f, z * 0.082f), new Vector3(x > 0 ? 0.172f : 0.04f, high, z * 0.1f), new Vector3(down, high - 0.012f, z * CupZ), new Vector3(down, HubTop - 0.004f, z * CupZ));
                }
        }

        /// <summary>Três algarismos de sete traços, acesos.</summary>
        static void Digits(On k, Vector3 c, Vector3 right)
        {
            if (Mold.Rough) return;
            var on = new[] { "bcfg", "abdeg", "abcdefg" };
            for (int i = 0; i < 3; i++)
            {
                Vector3 o = c + right * ((i - 1) * 0.011f);
                void Bar(char s, float x, float y, bool flat)
                {
                    if (on[i].IndexOf(s) >= 0) k(Led, o + right * x + Y * y, right, Y, Vector3.Cross(Y, right)).Plate(flat ? Mold.Rect(0.0048f, 0.0011f, 0) : Mold.Rect(0.0011f, 0.0048f, 0), 0, 0.0004f);
                }
                Bar('a', 0, 0.0058f, true); Bar('g', 0, 0, true); Bar('d', 0, -0.0058f, true);
                Bar('f', -0.003f, 0.0029f, false); Bar('b', 0.003f, 0.0029f, false); Bar('e', -0.003f, -0.0029f, false); Bar('c', 0.003f, -0.0029f, false);
            }
        }

        /// <summary>O que encosta: veios, cubos de alumínio e as quatro ventosas de fole, ocas e com nervuras por dentro.</summary>
        public static void CupHead(On k)
        {
            foreach (int x in Sides)
                foreach (int z in Sides)
                {
                    var c = new Vector3(x * CupX, 0, z * CupZ);
                    k(Steel, c, X, Z, Y).Turn(20, (HubTop, 0.0072f), (Low + 0.004f, 0.0072f));
                    k(Alu, c, X, Z, Y).Turn(40, (HubLow, 0.03f), (HubLow + 0.001f, 0.032f), (HubLow + 0.007f, 0.032f), (HubLow + 0.008f, 0.03f), (HubLow + 0.0085f, 0.0205f), (HubTop - 0.0015f, 0.0205f), (HubTop, 0.019f), (HubTop, 0.006f));
                    // Joelho de encaixe rápido, com o anel azul onde entra o tubo.
                    var elbow = new Vector3(x * (CupX - 0.048f), HubTop - 0.0055f, z * CupZ);
                    k(Black, new Vector3(x * (CupX - 0.0195f), HubTop - 0.0065f, z * CupZ), Z, Y, -X * x).Turn(16, (0, 0.0065f), (0.028f, 0.0065f), (0.0335f, 0.0045f), (0.035f, 0));
                    k(Black, elbow - Y * 0.007f, X, Z, Y).Turn(18, (0, 0), (0, 0.006f), (0.002f, 0.0075f), (0.021f, 0.0075f), (0.0225f, 0.0065f));
                    k(Air, elbow - Y * 0.007f, X, Z, Y).Turn(18, (0.0222f, 0.0068f), (0.0255f, 0.0068f), (0.0265f, 0.0055f), (0.0265f, 0.004f));
                    Bellows(k, c + Y * HubLow);
                }
        }

        /// <summary>Uma ventosa de fole de 12 cm, com a boca para baixo. A borda fica a 0,047 do cubo.</summary>
        static void Bellows(On k, Vector3 o)
        {
            const float lip = -(HubLow + CupLen);
            const float d = -lip;
            k(Cup, o, X, Z, -Y).Turn(56, (0, 0.024f), (0.0015f, 0.027f), (0.0055f, 0.0285f), (0.009f, 0.034f), (0.0125f, 0.0425f), (0.0155f, 0.0455f), (0.0185f, 0.0455f), (0.021f, 0.042f), (0.0235f, 0.0365f),
                (0.026f, 0.0355f), (0.0285f, 0.039f), (0.0335f, 0.0485f), (0.0395f, 0.0565f), (d - 0.0025f, 0.06f), (d - 0.0008f, 0.0604f), (d, 0.0598f));
            // Por dentro: a boca em cone, o fundo plano e as nervuras que não deixam o vidro colar ao fundo.
            Vector3[] Ring(float z, float r)
            {
                int n = Mold.Rough ? 14 : 56;
                var row = new Vector3[n + 1];
                for (int i = 0; i <= n; i++) { float a = i % n * Mathf.PI * 2 / n; row[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z); }
                return row;
            }
            k(Cup, o, X, Z, -Y).Loft(new[] { Ring(d, 0.0598f), Ring(d - 0.0015f, 0.0578f), Ring(d - 0.0075f, 0.051f), Ring(d - 0.012f, 0.043f), Ring(d - 0.013f, 0.034f), Ring(d - 0.013f, 0.006f) }, p => new Vector3(-p.x, -p.y, 0.06f));
            if (Mold.Rough) return;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                k(Cup, o + dir * 0.03f - Y * (d - 0.0135f), dir, Vector3.Cross(Y, dir), -Y).Plate(Mold.Rect(0.026f, 0.004f, 0.0018f), 0, 0.0065f, 0.001f);
            }
            k(Steel, o - Y * (d - 0.0135f), X, Z, -Y).Turn(20, (0, 0.0115f), (0.0015f, 0.0115f), (0.0022f, 0.0105f), (0.0022f, 0.0045f));
        }

        /// <summary>As quatro molas. O zero é onde encostam ao corpo: ao recuar, estica-se a peça em y por SpringScale.</summary>
        public static void CupSprings(On k) { foreach (int x in Sides) foreach (int z in Sides) Coil(k, new Vector3(x * CupX, 0, z * CupZ), Spring, 0.0125f, 0.0017f, 6); }
        public static readonly Vector3 CupSpringAt = Y * Guide;
        public static float CupSpringScale(float give) => (Spring - give) / Spring;

        internal static void Coil(On k, Vector3 o, float length, float r, float wire, int turns)
        {
            if (Mold.Rough) { k(Steel, o, X, Z, -Y).Turn(12, (0, r), (length, r)); return; }
            int n = turns * 14;
            const int c = 8;
            var rows = new Vector3[n + 1][];
            float rise = (length - wire * 2) / (turns * Mathf.PI * 2);
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2 / 14;
                Vector3 on = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                rows[i] = new Vector3[c + 1];
                for (int j = 0; j <= c; j++) { float b = j % c * Mathf.PI * 2 / c; rows[i][j] = on * (r + Mathf.Cos(b) * wire) + Vector3.forward * (wire + a * rise + Mathf.Sin(b) * wire); }
            }
            int at = 0;
            // Para fora do arame é a partir do meio dele, na mesma volta.
            k(Steel, o, X, Z, -Y).Loft(rows, p =>
            {
                float a = at++ / (c + 1) * Mathf.PI * 2 / 14;
                return p - new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, wire + a * rise);
            }, true);
        }

        // ---------- Íman ----------

        /// <summary>Raio da face do íman.</summary>
        public const float MagR = 0.125f;
        const float MagPlate = -0.044f, MagTop = -0.086f, PinR = 0.066f;

        /// <summary>Corpo do íman: chapa de alumínio com três guias e a caixa das ligações, por onde entra a mangueira do braço.</summary>
        public static void MagBody(On k)
        {
            Neck(k, 0.031f, 0.034f);
            k(Alu, default, X, Z, Y).Turn(56, (MagPlate, 0.09f), (MagPlate + 0.0015f, 0.0915f), (-0.0315f, 0.0915f), (-0.03f, 0.09f), (-0.03f, 0));
            for (int i = 0; i < 3; i++)
            {
                var c = Pin(i);
                k(Brass, c, X, Z, Y).Turn(24, (MagPlate - 0.003f, 0.0135f), (-0.0265f, 0.0135f), (-0.025f, 0.012f), (-0.025f, 0.007f));
            }
            for (int i = 0; i < 6; i++) { float a = (i * 60 + 30) * Mathf.Deg2Rad; k(Bolt, new Vector3(Mathf.Cos(a) * 0.045f, -0.03f, Mathf.Sin(a) * 0.045f), X, Z, Y).Bolt(0.009f, i); }
            // Caixa das ligações, com a tampa aparafusada, a luz e o cabo grosso que desce ao íman.
            const float x = 0.137f, low = -0.07f, top = -0.018f;
            k(Dark, new Vector3(x, 0, 0), X, Z, Y).Plate(Mold.Rect(0.08f, 0.1f, 0.01f, 4), low, top, 0.003f, 1);
            k(Alu, new Vector3(0.09f, 0, 0), X, Z, Y).Plate(Mold.Rect(0.03f, 0.07f, 0.004f), MagPlate + 0.001f, MagPlate + 0.0125f, 0.001f, 1);
            Socket(k, Plug + Y * top);
            k(Dark, new Vector3(x + 0.04f, (low + top) / 2, 0), -Z, Y, X).Plate(Mold.Rect(0.092f, 0.044f, 0.006f), 0, 0.005f, 0.0015f, 1);
            foreach (int a in Sides) foreach (int b in Sides) k(Bolt, new Vector3(x + 0.045f, (low + top) / 2 + b * 0.0155f, a * 0.0395f), -Z, Y, X).Bolt(0.0075f, a + b);
            k(Sign, new Vector3(x + 0.0454f, (low + top) / 2, 0), Z, Y, X).Label(default, 0.03f, 0.03f, 0, Danger);
            foreach (int s in Sides) k(s < 0 ? Led : Black, new Vector3(x, (low + top) / 2 + 0.008f, s * 0.05f), X, Y, Z * s).Turn(18, (0, 0.0065f), (0.0025f, 0.006f), (0.0045f, 0.0035f), (0.005f, 0));
            k(Black, new Vector3(x, low, 0), X, Z, -Y).Plate(Mold.Hex(0.025f, 0.1f), 0, 0.007f, 0.001f, 1).Turn(18, (0.007f, 0.0105f), (0.013f, 0.0095f), (0.014f, 0.007f));
            k(Hose, default, X, Y, Z).Pipe(0.0065f, 0.018f, new Vector3(x, low - 0.01f, 0), new Vector3(x, low - 0.0465f, 0), new Vector3(0.108f, low - 0.0465f, 0));
        }

        static Vector3 Pin(int i) { float a = (i * 120 + 180) * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a) * PinR, 0, Mathf.Sin(a) * PinR); }

        /// <summary>O íman: panela de ferro pintada de vermelho, com alhetas, e em baixo o polo de fora, a resina que tapa o fio e o polo do meio.</summary>
        public static void MagHead(On k)
        {
            const float h = MagLen + MagTop;
            var pot = new List<(float, float)> { (0, 0), (0, 0.098f), (0.002f, 0.103f), (0.007f, 0.109f), (0.012f, 0.111f) };
            for (int i = 0; i < 4; i++) pot.AddRange(new[] { (0.0135f + i * 0.0125f, 0.1115f), (0.0145f + i * 0.0125f, 0.119f), (0.0155f + i * 0.0125f, 0.12f), (0.0195f + i * 0.0125f, 0.12f), (0.0205f + i * 0.0125f, 0.119f), (0.022f + i * 0.0125f, 0.1115f) });
            pot.AddRange(new[] { (0.0655f, 0.112f), (0.068f, 0.1225f), (0.0695f, 0.124f), (h - 0.0135f, 0.124f), (h - 0.0125f, 0.1235f), (h - 0.0125f, 0.115f) });
            k(Red, Y * MagTop, X, Z, -Y).Turn(72, pot.ToArray());
            // Face: aço retificado por fora e ao meio, resina preta entre os dois.
            k(Steel, Y * MagTop, X, Z, -Y).Turn(72, (h - 0.013f, MagR - 0.002f), (h - 0.012f, MagR), (h - 0.0015f, MagR), (h, MagR - 0.0015f), (h, 0.093f));
            k(Resin, Y * MagTop, X, Z, -Y).Turn(72, (h - 0.0006f, 0.0935f), (h - 0.0006f, 0));
            k(Steel, Y * MagTop, X, Z, -Y).Turn(56, (h - 0.002f, 0.048f), (h, 0.048f), (h, 0.0105f));
            k(Black, Y * MagTop, X, Z, -Y).Turn(20, (h - 0.0002f, 0.0106f), (h - 0.0002f, 0));
            for (int i = 0; i < 6; i++) { float a = (i * 60 + 15) * Mathf.Deg2Rad; k(Dark, new Vector3(Mathf.Cos(a) * 0.109f, -MagLen, Mathf.Sin(a) * 0.109f), X, Z, -Y).Turn(16, (-0.0005f, 0.0058f), (0.0001f, 0.0058f), (0.0001f, 0)); }
            for (int i = 0; i < 3; i++)
            {
                var c = Pin(i);
                k(Steel, c, X, Z, Y).Turn(20, (MagTop - 0.001f, 0.0145f), (MagTop + 0.005f, 0.0145f), (MagTop + 0.006f, 0.0135f), (MagTop + 0.006f, 0.0068f), (-0.019f, 0.0068f), (-0.0185f, 0.0063f)).Nut(-0.0245f, 0.017f, 0.0055f, i);
                k(Steel, c, X, Z, Y).Turn(20, (-0.019f, 0.0065f), (-0.0145f, 0.0065f), (-0.0135f, 0.0055f), (-0.0135f, 0));
            }
            // Tampa por onde entra o cabo, com o bucim virado para a caixa.
            k(Black, new Vector3(0.112f, MagTop - 0.0305f, 0), Z, Y, X).Plate(Mold.Rect(0.034f, 0.026f, 0.004f), -0.004f, 0.0085f, 0.0015f, 1).Turn(18, (0.0085f, 0.0105f), (0.0145f, 0.0105f), (0.016f, 0.009f), (0.016f, 0.0062f));
            k(Sign, new Vector3(0, MagTop - 0.0385f, -0.1206f), X, Y, -Z).Label(default, 0.05f, 0.025f, 0, Plaque);
        }

        const float MagSpring = -0.047f - (MagTop + 0.006f);
        /// <summary>As três molas, como as das ventosas.</summary>
        public static void MagSprings(On k) { for (int i = 0; i < 3; i++) Coil(k, Pin(i), MagSpring, 0.0118f, 0.0018f, 5); }
        public static readonly Vector3 MagSpringAt = Y * -0.047f;
        public static float MagSpringScale(float give) => (MagSpring - give) / MagSpring;

        // ---------- Peças para pegar ----------

        /// <summary>Chapa de vidro de 1 cm, com a face de cima em y = 0.</summary>
        public const float PaneThick = 0.01f, IronThick = 0.022f;
        public static void Pane(On k) => k("RealPane", default, X, Z, Y).Plate(Mold.Rect(0.7f, 0.5f, 0.02f, 6), -PaneThick, 0, 0.0012f, 1);

        /// <summary>Chapa de ferro cortada, com quatro furos, e a face de cima em y = 0.</summary>
        public static void Iron(On k)
        {
            k("RealIron", default, X, Z, Y).Plate(Mold.Rect(0.5f, 0.4f, 0.012f, 4), -IronThick, 0, 0.0016f, 1);
            foreach (int a in Sides) foreach (int b in Sides) foreach (int s in Sides)
                    k(Black, new Vector3(a * 0.205f, s > 0 ? 0 : -IronThick, b * 0.155f), X, Z, Y * s).Turn(24, (0.0002f, 0.014f), (0.0002f, 0));
        }
    }
}
