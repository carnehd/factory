using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// O telhado da cabine de pintura do jogo: painéis de chapa pintada, com uma porta de visita e a conduta do ar, e doze entradas
    /// de tinta, três em cada lado. Por dentro, um anel de tubo junta-as todas e desce até ao robô.
    /// </summary>
    internal static class BoothRoof
    {
        /// <summary>Entradas de cada lado, e ao todo. Os lados vão por ordem de direção, com a cabine virada para +Z: frente, direita, trás e esquerda.</summary>
        public const int PerSide = 3, Inlets = PerSide * 4;
        const float X0 = RealBooth.X0, X1 = RealBooth.X1, Z0 = RealBooth.Z0, Z1 = RealBooth.Z1, Top = RealBooth.Top, Wide = 0.045f;
        /// <summary>Quanto cada entrada fica para dentro da borda das células, por lado.</summary>
        static readonly float[] deep = { 0.36f, 0.275f, 0.44f, 0.275f };
        /// <summary>As três entradas ao longo de um lado, a contar do meio dele: as de fora ficam em frente ao meio de cada célula.</summary>
        internal static readonly float[] Along = { -0.5f, 0, 0.5f };
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        const string Skin = RealPlumbing.Grey, Galva = RealPlumbing.Galva, Bolt = RealPlumbing.Bolt, Metal = RealPlumbing.Metal, Dark = RealPlumbing.Dark, Orange = "RealInkOrange";
        /// <summary>Espessura dos painéis, e altura da flange de uma entrada por cima da caixa.</summary>
        const float Thick = 0.014f, Neck = 0.07f;

        /// <summary>Para onde fica cada lado, e o eixo ao longo dele, no espaço da máquina.</summary>
        static Vector3 Out(int side) => side switch { 0 => Z, 1 => X, 2 => -Z, _ => -X };
        static Vector3 Run(int side) => (side & 1) == 0 ? X : Z;
        /// <summary>Meio das quatro células, no espaço da máquina.</summary>
        static readonly Vector3 Centre = new Vector3(-0.5f, 0, 0.5f);

        /// <summary>Onde este sítio fica ao longo do lado, e quanto está para dentro da borda. p no espaço da máquina.</summary>
        internal static float Place(int side, Vector3 p) => Vector3.Dot(p - Centre, Run(side));

        /// <summary>Uma entrada, no espaço da caixa: o cimo da flange.</summary>
        public static Vector3 At(int i) => Centre + Out(i / PerSide) * (1 - deep[i / PerSide]) + Run(i / PerSide) * Along[i % PerSide] + new Vector3(0, Top + Neck, -Booth.Off);

        /// <summary>
        /// Por onde vai um tubo, da borda da célula até à entrada dele, no espaço da máquina. Os que têm de se chegar para o mesmo
        /// lado viram cada um mais dentro do que o anterior, e por isso não se cruzam.
        /// </summary>
        /// <param name="edge">Onde passa a borda.</param>
        /// <param name="turn">O número dele entre os que se chegam para este lado, e quantos são.</param>
        internal static Vector3[] Way(int side, Vector3 edge, int inlet, int turn, int of)
        {
            Vector3 way = -Out(side), run = Run(side), high = Y * edge.y;
            float shift = Along[inlet] - Place(side, edge), d = deep[side];
            Vector3 end = Centre + Out(side) * (1 - d) + run * Along[inlet], low = end + Y * (Top + Neck);
            if (Mathf.Abs(shift) < 0.02f) return new[] { edge, end + high, low };
            float at = of < 2 ? d / 2 : Mathf.Lerp(of < 3 ? 0.12f : 0.06f, d, turn / (of - 1f));
            Vector3 a = edge + way * at, b = a + run * shift;
            return at > d - 0.01f ? new[] { edge, a, b, low } : new[] { edge, a, b, end + high, low };
        }

        // ---------- Telhado ----------

        /// <param name="until">Até onde sobe a conduta.</param>
        internal static void Roof(Link k, float until)
        {
            RealBooth.Roof(k, until);
            Vector3 c = new Vector3((X0 + X1) / 2, Top, (Z0 + Z1) / 2);
            float w = X1 - X0 + Wide - 0.07f, d = Z1 - Z0 + Wide - 0.07f;
            // Três painéis com uma junta levantada entre eles, por onde não passa nenhuma entrada.
            float[] cut = { c.z - d / 2, 0.25f - Booth.Off, 0.85f - Booth.Off, c.z + d / 2 };
            for (int i = 0; i < 3; i++)
            {
                float a = cut[i] + (i > 0 ? 0.004f : 0), b = cut[i + 1] - (i < 2 ? 0.004f : 0);
                k.On(Skin, new Vector3(c.x, Top, (a + b) / 2), X, Z, Y).Plate(Mold.Rect(w, b - a, 0.006f), 0.003f, Thick, 0.0025f, 1);
                // Parafusos dos painéis, junto às bordas de fora.
                foreach (int s in Sides) foreach (float z in new[] { a + 0.05f, b - 0.05f }) k.On(Bolt, new Vector3(c.x + s * (w / 2 - 0.03f), Top + Thick, z), X, Z, Y).Bolt(0.011f, z * 40);
            }
            foreach (float z in new[] { cut[1], cut[2] })
            {
                k.On(Galva, new Vector3(c.x, Top + Thick, z), Z, Y, X).Plate(Mold.Rect(0.05f, 0.006f, 0.001f), -w / 2, w / 2, 0.001f, 1).Plate(Mold.Rect(0.014f, 0.034f, 0.003f), -w / 2, w / 2, 0.001f, 1);
                for (int i = 0; i < 12; i++) foreach (int s in Sides) k.On(Bolt, new Vector3(c.x + (i / 11f - 0.5f) * (w - 0.08f), Top + Thick + 0.003f, z + s * 0.017f), X, Z, Y).Turn(10, (0, 0.005f), (0.002f, 0.004f), (0.0025f, 0));
            }
            Hatch(k, new Vector3(-0.2f, Top + Thick, 0.55f - Booth.Off));
            // Olhais para levantar a cabine.
            foreach (int a in Sides) foreach (int b in Sides)
            {
                Vector3 p = new Vector3(c.x + a * (w / 2 - 0.075f), Top + Thick, c.z + b * (d / 2 - 0.075f));
                k.On(Metal, p, X, Z, Y).Turn(18, (0, 0.02f), (0.006f, 0.02f), (0.008f, 0.009f), (0.016f, 0.009f), (0.016f, 0));
                k.On(Metal, default, X, Y, Z).Pipe(0.0055f, 0.012f, p + new Vector3(-0.018f, 0.012f, 0), p + new Vector3(-0.018f, 0.048f, 0), p + new Vector3(0.018f, 0.048f, 0), p + new Vector3(0.018f, 0.012f, 0));
            }
            for (int i = 0; i < Inlets; i++) Socket(k, At(i));
        }

        /// <summary>A porta de visita: tampa com rebordo, dobradiças, dois fechos e uma pega.</summary>
        static void Hatch(Link k, Vector3 p)
        {
            const float w = 0.4f, d = 0.38f;
            k.On(Galva, p, X, Z, Y).Plate(Mold.Rect(w + 0.05f, d + 0.05f, 0.012f), 0, 0.006f, 0.0015f, 1);
            k.On(Skin, p, X, Z, Y).Plate(Mold.Rect(w, d, 0.02f), 0.006f, 0.02f, 0.004f, 1).Plate(Mold.Rect(w - 0.09f, d - 0.09f, 0.016f), 0.02f, 0.025f, 0.003f, 1);
            foreach (int s in Sides)
            {
                k.On(Metal, p + new Vector3(s * 0.12f, 0.018f, d / 2 + 0.004f), Z, Y, X).Turn(14, (-0.03f, 0), (-0.03f, 0.0075f), (0.03f, 0.0075f), (0.03f, 0));
                k.On(Metal, p + new Vector3(s * 0.12f, 0.02f, d / 2 - 0.02f), X, Z, Y).Plate(Mold.Rect(0.05f, 0.036f, 0.004f), 0, 0.003f, 0.001f, 1);
                k.On(Dark, p + new Vector3(s * 0.14f, 0.02f, -d / 2 + 0.016f), X, Z, Y).Plate(Mold.Rect(0.032f, 0.05f, 0.006f), 0, 0.012f, 0.003f, 1);
                k.On(Bolt, p + new Vector3(s * 0.14f, 0.032f, -d / 2 + 0.004f), X, Z, Y).Bolt(0.01f, s);
            }
            foreach (int s in Sides) k.On(Metal, p + new Vector3(s * 0.055f, 0.025f, -0.06f), X, Z, Y).Turn(14, (0, 0.012f), (0.004f, 0.012f), (0.006f, 0.007f), (0.02f, 0.007f));
            k.On(Metal, default, X, Y, Z).Pipe(0.0065f, 0.015f, p + new Vector3(-0.055f, 0.035f, -0.06f), p + new Vector3(-0.055f, 0.056f, -0.06f), p + new Vector3(0.055f, 0.056f, -0.06f), p + new Vector3(0.055f, 0.035f, -0.06f));
            k.On(RealPlumbing.Sign, p + new Vector3(0, 0.0255f, 0.06f), X, Z, Y).Label(default, 0.05f, 0.05f, 0, new Rect(0, 0, 0.5f, 1));
        }

        /// <summary>Uma entrada: chapa de reforço aparafusada, gola e flange.</summary>
        static void Socket(Link k, Vector3 at)
        {
            Vector3 p = new Vector3(at.x, Top + Thick - 0.002f, at.z);
            k.On(Galva, p, X, Z, Y).Plate(Mold.Rect(0.13f, 0.13f, 0.012f), 0, 0.006f, 0.0015f, 1);
            foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, p + new Vector3(a * 0.05f, 0.006f, b * 0.05f), X, Z, Y).Bolt(0.0095f, a + b);
            k.On(Galva, p, X, Z, Y).Turn(24, (0.005f, 0.044f), (0.009f, 0.044f), (0.011f, 0.028f), (0.02f, 0.025f), (0.052f, RealPlumbing.R));
            RealPlumbing.Flange(k, at + Y * 0.004f, Y);
        }

        /// <summary>O anel por baixo do telhado, uma descida de cada entrada, e o tubo que vai até ao pedestal do robô.</summary>
        internal static void Feed(Link k)
        {
            const float r = 0.014f, y = Top - 0.085f, drop = -1.12f;
            float left = At(9).x, right = At(3).x, back = At(6).z, front = At(0).z;
            Vector3 P(float x, float z) => new Vector3(x, y, z);
            k.On(RealPlumbing.Steel, default, X, Y, Z).Pipe(r, 0.05f, P(-0.5f, front), P(right, front), P(right, back), P(-0.5f, back)).Pipe(r, 0.05f, P(-0.5f, front), P(left, front), P(left, back), P(-0.5f, back));
            for (int i = 0; i < Inlets; i++)
            {
                Vector3 a = At(i);
                k.On(RealPlumbing.Steel, new Vector3(a.x, 0, a.z), X, Z, Y).Turn(14, (y, r * 0.9f), (Top + 0.01f, r * 0.9f));
                RealPlumbing.Along(k, Metal, new Vector3(a.x, y, a.z), Run(i / PerSide)).Turn(18, (-0.026f, r), (-0.026f, r + 0.006f), (0.026f, r + 0.006f), (0.026f, r));
            }
            k.On(RealPlumbing.Steel, default, X, Y, Z).Pipe(r, 0.05f, P(drop, back), new Vector3(drop, 0.36f, back), new Vector3(drop, 0.36f, -0.2f));
            RealPlumbing.Along(k, Metal, P(drop, back), X).Turn(18, (-0.026f, r), (-0.026f, r + 0.006f), (0.026f, r + 0.006f), (0.026f, r));
            RealPlumbing.Band(k, Orange, new Vector3(drop, 1.2f, back), Y, r, 0.06f);
            RealPlumbing.Band(k, Orange, P(right, 0.25f - Booth.Off), Z, r, 0.06f);
            RealPlumbing.Flange(k, new Vector3(drop, 0.36f, -0.235f), Z, r);
            foreach (float h in new[] { 0.7f, 1.5f })
            {
                RealPlumbing.Clamp(k, new Vector3(drop, h, back), Y, new Vector3(drop, h, Z0 + 0.02f), r);
                k.On(Galva, new Vector3((X0 + RealBooth.Mouth) / 2, h, Z0 + 0.026f), Z, Y, X).Plate(Mold.Rect(0.006f, 0.036f, 0.001f), (X0 - RealBooth.Mouth) / 2 + 0.01f, (RealBooth.Mouth - X0) / 2 - 0.01f, 0.0008f, 1);
            }
            foreach (float x in new[] { left, right }) foreach (float z in new[] { 0.25f, 0.75f }) RealPlumbing.Clamp(k, P(x, z - Booth.Off), Z, new Vector3(x, Top, z - Booth.Off), r);
        }

        /// <summary>A tampa de uma entrada sem tubo, a contar da flange.</summary>
        internal static void Cap(Link k) =>
            k.On(RealPlumbing.Yellow, Y * 0.012f, X, Z, Y).Turn(24, (0, RealPlumbing.R + 0.004f), (0.022f, RealPlumbing.R + 0.004f), (0.027f, RealPlumbing.R - 0.002f), (0.027f, 0));
    }
}
