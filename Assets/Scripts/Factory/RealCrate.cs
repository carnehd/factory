using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;
using static Factory.RealLift;
using static Factory.RealLine;

namespace Factory
{
    /// <summary>
    /// A embalagem (3 x 2 células), a partir do modelo do Miguel. As 3 células vão ao comprido de X, de -1,5 a 1,5; o tapete das peças entra
    /// por -Z a meio da célula do meio (x = 0). Tem dois pórticos iguais: um arruma as peças na caixa, que fica parada, e o outro pega nas
    /// caixas fechadas e empilha-as na palete, na célula de trás à direita. A palete vazia vem de baixo dos rolos. O tamanho da caixa
    /// escolhe-se: a fita-cola sobe e desce, as correias chegam-se, e as ventosas são grandes ou pequenas.
    /// Não cabe debaixo de um andar: os mastros passam dos 3 m quando sobem.
    /// </summary>
    public static class RealCrate
    {
        // ---------- Medidas ----------

        /// <summary>O tapete das peças entra por -Z, em x = 0, e acaba em BeltEnd; o braço apanha a peça em PickZ.</summary>
        public const float BeltEnd = -0.18f, PickZ = BeltEnd - 0.022f - 0.3f;
        /// <summary>Os rolos vão ao comprido de X, em z = Track: a caixa sai armada em BoxIn, enche em BoxFill (por cima do eixo do tapete) e fechada pára em BoxOut.</summary>
        public const float Track = 0.47f, RollFrom = -0.71f, RollTo = 1.47f, BoxIn = -1.09f, BoxFill = 0, BoxOut = 1.1f;
        /// <summary>A maior caixa, por fora: 110 cm de lado.</summary>
        public const float Biggest = 0.66f, Wall = 0.005f;
        /// <summary>
        /// Abertura das abas, em graus a contar de pé. Saem do armário quase de pé (FlapIn); cá fora a do lado do tapete deita-se
        /// (FlapLow), para a peça passar por cima dela, e as outras três ficam em funil (FlapUp).
        /// </summary>
        public const float FlapIn = 8, FlapLow = 75, FlapUp = 25;
        /// <summary>A altura das calhas dos pórticos, a que as ventosas chegam em cima, e o tubo por onde o mastro corre.</summary>
        public const float BeamY = 2.12f, High = 1.85f, MastFrom = 0.14f, Mast = 1.1f, Tube = 0.9f;
        /// <summary>O meio da palete e o lado dela (120 cm), a altura dela e a das guias no chão.</summary>
        public const float PalletX = 1.1f, PalletZ = -0.48f, PalletSide = 0.72f, PalletHigh = 0.132f, PalletFloor = 0.03f;
        /// <summary>Do meio à última ventosa, e daí à beira, na garra grande e na pequena.</summary>
        public const float Wide = 0.17f, WideEdge = 0.037f, Near = 0.04f, NearEdge = 0.024f;
        const float Left = -0.6f, Right = 0.6f, Far = 1.46f, Rear = -0.93f, Front = 0.96f, Roof = BeamY + 0.165f, Post = 0.06f, Rail = 1.2f, Side = -0.03f;
        const float CabX = -1.09f, CabWide = 0.76f, CabDeep = 0.84f, CabTop = 1.6f;
        /// <summary>Os meios dos dois pórticos, e meia distância entre as calhas de cada um.</summary>
        public const float FillHalf = 0.5f, StackMid = 1.075f, StackHalf = 0.385f;
        public const float TapeX = 0.68f;
        public static readonly Vector3 Lamp = V(Right, Roof + 0.005f, Rear);

        static void Glass(On k, Vector3 c, float x, float z)
        {
            // Travessa a meia altura e vidro por cima: por baixo fica aberto, para a peça e a caixa passarem.
            Box(k, Yellow, V(c.x, Rail, c.z), x > 0 ? x : 0.04f, 0.04f, z > 0 ? z : 0.04f, 0.004f, 1);
            Box(k, "RealWindow", V(c.x, (Rail + 0.02f + Roof - Post) / 2, c.z), x > 0 ? x : 0.006f, Roof - Post - Rail - 0.02f, z > 0 ? z : 0.006f, 0, 0);
        }

        // ---------- O que não mexe ----------

        /// <summary>Tapete de entrada, rolos, armário das caixas, armação amarela com as calhas, ponte da fita-cola, comando e paletes de reserva.</summary>
        public static void Packer(On k)
        {
            Frame(k, -1, BeltEnd);
            RealLine.Belt(k, -1, BeltEnd);
            Box(k, Inox, V(0, T + 0.05f, BeltEnd - 0.016f), 0.8f, 0.09f, 0.006f, 0.001f, 0.5f);
            Rollers(k);
            Cabinet(k);
            // A armação: seis postes, o quadro de cima e os vidros; por baixo da travessa fica aberto. O lado da palete não tem vidro: é por lá que entra a empilhadora.
            float midZ = (Rear + Front) / 2;
            foreach (float x in new[] { Left, Right, Far }) foreach (float z in new[] { Rear, Front })
            {
                Box(k, Yellow, V(x, (0.075f + Roof) / 2, z), Post, Roof - 0.075f, Post, 0.005f, 1);
                Foot(k, x, z, 0.075f, 0.036f);
            }
            foreach (float z in new[] { Rear, Front })
            {
                foreach (var (a, b) in new[] { (Left, Right), (Right, Far) })
                {
                    Box(k, Yellow, V((a + b) / 2, Roof - Post / 2, z), b - a - Post, Post, Post - 0.002f, 0.005f, 1);
                    Glass(k, V((a + b) / 2, 0, z), b - a - Post, 0);
                }
            }
            foreach (float x in new[] { Left, Right, Far })
            {
                Box(k, Yellow, V(x, Roof - Post / 2, midZ), Post - 0.002f, Post, Front - Rear - Post, 0.005f, 1);
                if (x != Far) Glass(k, V(x, 0, (Rear + Side) / 2), 0, Side - Rear - Post);
            }
            // As calhas dos dois pórticos, penduradas do quadro.
            foreach (float x in new[] { -FillHalf, FillHalf, StackMid - StackHalf, StackMid + StackHalf })
            {
                Box(k, Alu, V(x, BeamY, midZ), 0.06f, 0.1f, Front - Rear - Post, 0.004f, 1);
                foreach (float z in new[] { Rear + 0.05f, Front - 0.05f }) Box(k, Black, V(x, BeamY + 0.0775f, z), 0.07f, 0.055f, 0.06f, 0.003f, 0.5f);
                Box(k, Steel, V(x, BeamY - 0.052f, midZ), 0.03f, 0.006f, Front - Rear - 0.2f, 0.001f, 0.5f);
            }
            // A ponte da fita-cola: dois postes, por onde a cabeça sobe e desce.
            foreach (int e in Sides)
            {
                Box(k, Alu, V(TapeX, 0.74f, Track + e * 0.44f), 0.07f, 1.28f, 0.04f, 0.004f, 1);
                Box(k, Black, V(TapeX, 1.39f, Track + e * 0.44f), 0.08f, 0.02f, 0.05f, 0.002f, 0.5f);
                Foot(k, TapeX, Track + e * 0.44f, 0.1f);
            }
            // O comando e o ecrã, do lado de trás à esquerda, onde há lugar para uma pessoa, e a coluna de luzes.
            On back = (m, o, x, y, z) => k(m, V(-o.x, o.y, -o.z), V(-x.x, x.y, -x.z), V(-y.x, y.y, -y.z), V(-z.x, z.y, -z.z));
            const float at = 0.48f;
            Box(back, Dark, V(-Left + 0.004f, 1.52f, at), 0.004f, 0.84f, 0.42f, 0.001f, 1);
            Control(back, V(-Left + 0.066f, 1.39f, at), 0.36f, 0.46f, 0.12f);
            Box(back, Black, V(-Left + 0.03f, 1.8f, at), 0.05f, 0.18f, 0.26f, 0.004f, 0.5f);
            Label(back, Panel, V(-Left + 0.0556f, 1.8f, at), X, 0.23f, 0.15f, Curve);
            Signal(k, Lamp);
            Spare(k);
            Magazine(k);
        }

        /// <summary>O armário que arma as caixas, com a boca virada para os rolos e as caixas espalmadas, de pé, por cima.</summary>
        static void Cabinet(On k)
        {
            float face = CabX + CabWide / 2, mouth = T + Biggest * 1.5f + 0.03f;
            Box(k, Cab, V(CabX, (0.12f + CabTop) / 2, Track), CabWide, CabTop - 0.12f, CabDeep, 0.008f, 1);
            foreach (int a in Sides) foreach (int e in Sides) Foot(k, CabX + a * 0.3f, Track + e * 0.36f, 0.12f);
            Box(k, Black, V(face + 0.0005f, (T - 0.02f + mouth) / 2, Track), 0.002f, mouth - T + 0.02f, 0.76f, 0, 0);
            Label(k, Sign, V(face + 0.0005f, 1.54f, Track - 0.3f), X, 0.05f, 0.05f, Danger);
            Label(k, Sign, V(face + 0.0005f, 1.54f, Track + 0.28f), X, 0.07f, 0.035f, Plaque);
            if (Mold.Rough) Box(k, "RealCard", V(CabX, CabTop + 0.31f, Track), 0.34f, 0.62f, 0.74f, 0, 0);
            else for (int i = 0; i < 11; i++)
            {
                float h = 0.6f + Dice(i, 5, 1) * 0.04f;
                k("RealCard", V(CabX - 0.155f + i * 0.031f, CabTop + h / 2, Track + (Dice(i, 5, 2) - 0.5f) * 0.014f), X, Y, Z).Plate(Mold.Rect(0.027f, h, 0.004f, 2), -0.37f, 0.37f, 0.002f);
            }
            foreach (int a in Sides) foreach (int e in Sides) Box(k, Inox, V(CabX + a * 0.18f, CabTop + 0.36f, Track + e * 0.39f), 0.02f, 0.72f, 0.02f, 0.002f, 0.5f);
        }

        static void Rollers(On k)
        {
            float len = RollTo - RollFrom, mid = (RollTo + RollFrom) / 2;
            foreach (int e in Sides)
            {
                Box(k, Alu, V(mid, T - 0.03f, Track + e * 0.39f), len, 0.07f, 0.02f, 0.003f, 1);
                // Do lado da palete não há pernas: é por lá que ela sai de baixo dos rolos. A calha aguenta-se nas travessas.
                foreach (float x in e > 0 ? new[] { RollFrom + 0.1f, 0.06f, TapeX - 0.1f, RollTo - 0.03f } : new[] { RollFrom + 0.1f, 0.06f, TapeX - 0.1f })
                {
                    Box(k, Black, V(x, (T - 0.065f + 0.075f) / 2, Track + e * 0.39f), 0.04f, T - 0.14f, 0.04f, 0.003f, 0.6f);
                    Foot(k, x, Track + e * 0.39f, 0.075f);
                }
            }
            foreach (float x in new[] { TapeX - 0.1f, 1.08f, RollTo - 0.03f }) Box(k, Black, V(x, T - 0.082f, Track), 0.04f, 0.035f, 0.8f, 0.003f, 0.6f);
            for (float x = RollFrom + 0.04f; x < RollTo - 0.03f; x += 0.075f) Rod(k, Shine, V(x, T - 0.02f, Track - 0.38f), V(x, T - 0.02f, Track + 0.38f), 0.02f, Mold.Rough ? 6 : 12);
            Box(k, Black, V(RollTo - 0.01f, T + 0.04f, Track), 0.012f, 0.08f, 0.5f, 0.002f, 0.5f);
        }

        /// <summary>As guias no chão, por onde a palete vazia vem de baixo dos rolos, e a de reserva, presa por cima nos suportes.</summary>
        static void Magazine(On k)
        {
            foreach (int e in Sides)
            {
                Box(k, Dark, V(PalletX + e * 0.2f, PalletFloor / 2, (PalletZ + Track) / 2), 0.07f, PalletFloor, 1.66f, 0.003f, 0.6f);
                foreach (float z in new[] { Track - 0.2f, Track + 0.2f })
                {
                    Box(k, Black, V(PalletX + e * 0.378f, 0.165f, z), 0.024f, 0.33f, 0.06f, 0.003f, 0.6f);
                    Box(k, Steel, V(PalletX + e * 0.35f, 0.177f, z), 0.05f, 0.014f, 0.04f, 0.002f, 0.5f);
                }
            }
            Pallet(k, V(PalletX, 0.186f, Track));
        }

        /// <summary>Caixas espalmadas de reserva, numa palete, no canto livre à esquerda do tapete.</summary>
        static void Spare(On k)
        {
            Vector3 c = V(-1.1f, 0, -0.5f);
            Pallet(k, c);
            Box(k, "RealCard", c + V(0, PalletHigh + 0.17f, 0), 0.62f, 0.34f, 0.66f, 0.003f, 0);
            foreach (int e in Sides) Box(k, "RealStrap", c + V(0, PalletHigh + 0.17f, e * 0.18f), 0.624f, 0.344f, 0.016f, 0.001f, 0);
        }

        // ---------- A palete e as caixas ----------

        /// <summary>Uma palete de 120 x 120 cm, com os garfos a entrar por X.</summary>
        public static void Pallet(On k, Vector3 c)
        {
            const float w = PalletSide;
            for (int i = 0; i < 3; i++)
            {
                Box(k, "RealPallet", c + V(0, 0.011f, (i - 1) * 0.31f), w, 0.022f, 0.09f, 0.002f, 0.4f);
                for (int j = 0; j < 3; j++) Box(k, "RealPallet", c + V((j - 1) * 0.31f, 0.055f, (i - 1) * 0.31f), 0.09f, 0.066f, 0.09f, 0.002f, 0.4f);
                Box(k, "RealPallet", c + V((i - 1) * 0.31f, 0.099f, 0), 0.09f, 0.022f, w, 0.002f, 0.4f);
            }
            for (int i = 0; i < 6; i++) Box(k, "RealPallet", c + V(0, 0.121f, (i - 2.5f) * 0.126f), w, 0.022f, 0.09f, 0.002f, 0.4f);
        }

        /// <summary>Quanto medem as abas: as que fecham por cima chegam ao meio, e as de baixo são do mesmo tamanho, se couberem.</summary>
        public static float Flap(float w, float d, bool over) => (over ? d : Mathf.Min(w, d)) / 2 - 0.004f;

        /// <summary>A caixa de cartão sem as abas, com a origem no meio do fundo.</summary>
        public static void Carton(On k, float w, float d, float h)
        {
            const float t = Wall;
            Box(k, "RealCard", V(0, t / 2, 0), w, t, d, 0, 0);
            foreach (int e in Sides)
            {
                Box(k, "RealCard", V(0, h / 2, e * (d - t) / 2), w, h, t, 0, 0);
                Box(k, "RealCard", V(e * (w - t) / 2, h / 2, 0), t, h, d - 2 * t, 0, 0);
            }
        }

        /// <summary>
        /// Uma aba, com a origem na dobra: a dobra ao comprido de X, a aba a subir e o lado de fora para +Z. Roda-se em X: aberta
        /// cai para fora, a -90 graus fica fechada. As dos lados de z (over) fecham por cima das outras.
        /// </summary>
        public static void Lid(On k, float w, float d, bool over) => Box(k, "RealCard", V(0, Flap(w, d, over) / 2, over ? 0.0045f : 0), (over ? w : d) - 0.008f, Flap(w, d, over), 0.004f, 0, 0);

        /// <summary>A fita-cola e a etiqueta de uma caixa fechada, com a origem no meio do fundo dela.</summary>
        public static void Seal(On k, float w, float d, float h)
        {
            Box(k, "RealClearTube", V(0, h + 0.0072f, 0), w + 0.002f, 0.0008f, 0.05f, 0, 0);
            foreach (int e in Sides) Box(k, "RealClearTube", V(e * (w / 2 + 0.0006f), h - 0.04f, 0), 0.0008f, 0.095f, 0.05f, 0, 0);
            float tag = Mathf.Min(0.12f, w * 0.5f, h * 0.55f);
            foreach (int e in Sides) Label(k, "RealTag", V(e * (w / 2 - tag * 0.62f), h * 0.45f, e * (d / 2 + 0.0006f)), Z * e, tag, tag * 0.725f, new Rect(0, 0, 1, 1));
        }

        /// <summary>A caixa já fechada, de uma só vez, para as que estão na palete.</summary>
        public static void Shut(On k, float w, float d, float h)
        {
            Box(k, "RealCard", V(0, h / 2, 0), w, h, d, 0.002f, 0);
            foreach (int e in Sides) Box(k, "RealCard", V(0, h + 0.0035f, e * d / 4), w - 0.008f, 0.006f, d / 2 - 0.005f, 0, 0);
            Seal(k, w, d, h);
        }

        // ---------- O que mexe ----------

        /// <summary>A ponte de um pórtico, com a origem a meio, à altura das calhas: corre nelas ao comprido de Z.</summary>
        public static void Bridge(On k, float half)
        {
            const float z = -0.11f;
            Box(k, Alu, V(0, 0, z), half * 2 - 0.06f, 0.1f, 0.06f, 0.004f, 1);
            Box(k, Steel, V(0, 0, z + 0.032f), half * 2 - 0.16f, 0.03f, 0.008f, 0.001f, 0.5f);
            foreach (int e in Sides)
            {
                Box(k, Black, V(e * (half - 0.005f), -0.01f, z + 0.02f), 0.08f, 0.15f, 0.2f, 0.005f, 0.5f);
                Box(k, "RealMotorGrey", V(e * (half - 0.07f), 0.085f, z), 0.07f, 0.07f, 0.06f, 0.008f, 0.5f);
            }
        }

        /// <summary>A corrediça que leva o mastro de lado na ponte, com a origem no eixo do mastro, à altura das calhas.</summary>
        public static void Slide(On k)
        {
            Box(k, Alu, V(0, 0, -0.064f), 0.12f, 0.2f, 0.022f, 0.003f, 1);
            foreach (int e in Sides) Box(k, Black, V(0, e * 0.07f, 0), 0.13f, 0.04f, 0.13f, 0.004f, 0.5f);
            Box(k, "RealMotorGrey", V(0.02f, 0.13f, -0.02f), 0.07f, 0.08f, 0.07f, 0.008f, 0.5f);
        }

        /// <summary>O tubo de fora do mastro, com a origem na ponta de baixo.</summary>
        public static void Sleeve(On k)
        {
            Box(k, Alu, V(0, Tube / 2, 0), 0.092f, Tube, 0.092f, 0.004f, 1);
            foreach (float y in new[] { 0.01f, Tube - 0.01f }) Box(k, Black, V(0, y, 0), 0.1f, 0.03f, 0.1f, 0.003f, 0.5f);
        }

        /// <summary>O mastro de dentro com a garra: nove ventosas grandes, ou quatro pequenas que entram numa caixa de 30 cm. A origem é a face delas.</summary>
        public static void Head(On k, bool big)
        {
            Box(k, Alu, V(0, MastFrom + Mast / 2, 0), 0.066f, Mast, 0.066f, 0.003f, 1);
            Box(k, Black, V(0, 0.12f, 0), 0.1f, 0.05f, 0.1f, 0.003f, 0.5f);
            if (big)
            {
                for (int i = -1; i <= 1; i++)
                {
                    Box(k, Black, V(0, 0.092f, i * Wide), 2 * Wide + 0.06f, 0.02f, 0.05f, 0.003f, 0.5f);
                    if (i != 0) Box(k, Black, V(i * Wide, 0.092f, 0), 0.05f, 0.019f, 2 * Wide - 0.05f, 0.003f, 0.5f);
                    for (int j = -1; j <= 1; j++)
                        At(k, Rubber, V(i * Wide, 0.085f, j * Wide), -Y).Turn(14, (0, 0.018f), (0.016f, 0.018f), (0.028f, 0.034f), (0.042f, 0.022f), (0.056f, WideEdge), (0.072f, 0.03f), (0.085f, WideEdge), (0.085f, 0));
                }
            }
            else
            {
                Box(k, Black, V(0, 0.078f, 0), 0.12f, 0.036f, 0.12f, 0.003f, 0.5f);
                foreach (int a in Sides) foreach (int e in Sides)
                    At(k, Rubber, V(a * Near, 0.06f, e * Near), -Y).Turn(12, (0, 0.012f), (0.012f, 0.012f), (0.02f, 0.022f), (0.03f, 0.014f), (0.04f, NearEdge), (0.052f, 0.02f), (0.06f, NearEdge), (0.06f, 0));
            }
            Wire(k, 0.006f, 0.02f, V(0.045f, 0.13f, 0), V(0.06f, 0.2f, 0), V(0.041f, 0.34f, 0), V(0.041f, 0.6f, 0));
        }

        /// <summary>A cabeça da fita-cola, com a origem no eixo do rolo: sobe e desce nos postes conforme a caixa.</summary>
        public static void Taper(On k)
        {
            foreach (int e in Sides)
            {
                Box(k, Black, V(0, -0.045f, e * 0.045f), 0.03f, 0.13f, 0.006f, 0.002f, 0.5f);
                Box(k, Black, V(0, -0.14f, e * 0.44f), 0.1f, 0.14f, 0.06f, 0.004f, 0.5f);
            }
            Box(k, Dark, V(0, -0.14f, 0), 0.16f, 0.1f, 0.84f, 0.008f, 0.6f);
            Rod(k, Steel, -Z * 0.05f, Z * 0.05f, 0.008f, 10);
        }

        /// <summary>A correia que puxa a caixa de um dos lados, com a origem no meio dela.</summary>
        public static void Puller(On k) => Box(k, Black, default, 0.16f, 0.11f, 0.04f, 0.006f, 0.5f);
        /// <summary>O veio que a segura ao poste, com um metro ao comprido de Z: estica-se à medida.</summary>
        public static void Strut(On k) => Box(k, Steel, V(0, 0, 0.5f), 0.03f, 0.03f, 1, 0, 0);
    }
}
