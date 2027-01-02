using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;
using static Factory.RealLift;
using static Factory.RealLine;

namespace Factory
{
    /// <summary>
    /// O fim da linha e as sobras: a embalagem em caixas (2 x 2 células), o contentor de sucata (1 célula, leva-o a empilhadora)
    /// e a estante de sobras (1 x 2 células, 12 caixas).
    /// </summary>
    public static class RealPack
    {
        static On Shift(On k, Vector3 by) => (m, o, x, y, z) => k(m, o + by, x, y, z);
        static On Turned(On k, Vector3 at, Quaternion q) => (m, o, x, y, z) => k(m, at + q * o, q * x, q * y, q * z);

        // ---------- Embalagem ----------

        /// <summary>O tapete das peças entra por -Z, em x = BeltX, e acaba em BeltEnd; o braço apanha a peça em PickZ.</summary>
        public const float BeltX = -0.2f, BeltEnd = 0.16f, PickZ = 0.04f;
        /// <summary>
        /// A versão para o jogo: o tapete entra a meio de uma célula (x = BeltMid). A caixa continua a encher em BoxFill, por isso o
        /// mastro anda também de lado, num braço atravessado que o carro leva; a viga passa para BeamMid e a armação alarga até LeftMid.
        /// </summary>
        public const float BeltMid = -0.5f, BeamMid = -0.06f, LeftMid = -0.962f;
        /// <summary>Os rolos das caixas vão ao comprido de X, em z = Track: a caixa sai armada em BoxIn, enche em BoxFill e espera em BoxOut.</summary>
        public const float Track = 0.56f, RollFrom = -0.48f, RollTo = 0.97f, BoxIn = -0.74f, BoxFill = -0.2f, BoxOut = 0.72f;
        public const float BoxWide = 0.42f, BoxDeep = 0.36f, BoxHigh = 0.3f, FlapLong = BoxDeep / 2 - 0.004f, FlapShort = BoxWide / 2 - 0.004f;
        /// <summary>A viga do braço (em x e em altura), a altura a que as ventosas viajam e o comprimento do mastro.</summary>
        public const float BeamX = -0.31f, BeamY = 1.775f, High = 1, Mast = 1.3f;
        public const float BlockLong = 0.3f, BlockHigh = 0.12f, BlockWide = 0.15f;
        const float Left = -0.72f, Right = 0.3f, Rear = -0.42f, Front = 0.94f, Roof = 1.92f, Post = 0.06f;
        public static readonly Vector3 PackLamp = V(Right, Roof + 0.005f, Rear), TapeAt = V(0.46f, 1, Track);
        /// <summary>Onde fica o bloco i (de 0 a 3) dentro da caixa, a contar do meio do fundo dela: dois por camada.</summary>
        public static Vector3 Nest(int i) => V(0, 0.012f + (i / 2) * BlockHigh, (i % 2 == 0 ? -1 : 1) * 0.085f);

        /// <summary>O que não mexe: tapete de entrada, rolos, armário das caixas, a armação amarela com a viga, a fita-cola e o comando.</summary>
        public static void Packer(On k) => Packer(k, false);

        /// <summary>O mesmo, com o tapete das peças a meio de uma célula quando mid é verdadeiro.</summary>
        public static void Packer(On k, bool mid)
        {
            float beltX = mid ? BeltMid : BeltX, beamX = mid ? BeamMid : BeamX, left = mid ? LeftMid : Left;
            On b = Shift(k, X * beltX);
            Frame(b, -1, BeltEnd);
            RealLine.Belt(b, -1, BeltEnd);
            Box(k, Inox, V(beltX, T + 0.03f, BeltEnd - 0.016f), 0.5f, 0.05f, 0.006f, 0.001f, 0.5f);
            Rollers(k);
            // O armário que arma as caixas, com a boca virada para os rolos e as caixas espalmadas, de pé, por cima.
            Box(k, Cab, V(-0.725f, 0.66f, Track), 0.49f, 1.08f, 0.62f, 0.008f, 1);
            foreach (int a in Sides) foreach (int e in Sides) Foot(k, -0.725f + a * 0.2f, Track + e * 0.26f, 0.12f);
            Box(k, Black, V(-0.4795f, T + 0.18f, Track), 0.002f, 0.4f, 0.5f, 0, 0);
            Label(k, Sign, V(-0.4795f, 1.02f, Track - 0.2f), X, 0.05f, 0.05f, Danger);
            Label(k, Sign, V(-0.4795f, 1.02f, Track + 0.18f), X, 0.07f, 0.035f, Plaque);
            if (Mold.Rough) Box(k, "RealCard", V(-0.725f, 1.41f, Track), 0.34f, 0.42f, 0.5f, 0, 0);
            else for (int i = 0; i < 11; i++) k("RealCard", V(-0.88f + i * 0.031f, 1.2f + (0.4f + Dice(i, 3, 1) * 0.03f) / 2, Track + (Dice(i, 3, 2) - 0.5f) * 0.012f), X, Y, Z).Plate(Mold.Rect(0.027f, 0.4f + Dice(i, 3, 1) * 0.03f, 0.004f, 2), -0.245f, 0.245f, 0.002f);
            foreach (int a in Sides) foreach (int e in Sides) Box(k, Inox, V(-0.725f + a * 0.18f, 1.45f, Track + e * 0.26f), 0.02f, 0.5f, 0.02f, 0.002f, 0.5f);
            // A armação: quatro postes, o quadro de cima e os vidros de proteção, com a zona dos rolos aberta.
            float midX = (left + Right) / 2, midZ = (Rear + Front) / 2;
            foreach (float x in new[] { left, Right }) foreach (float z in new[] { Rear, Front })
            {
                Box(k, Yellow, V(x, (0.075f + Roof) / 2, z), Post, Roof - 0.075f, Post, 0.005f, 1);
                Foot(k, x, z, 0.075f, 0.036f);
            }
            foreach (float z in new[] { Rear, Front })
            {
                Box(k, Yellow, V(midX, Roof - Post / 2, z), Right - left - Post, Post, Post - 0.002f, 0.005f, 1);
                Box(k, Yellow, V(midX, 0.95f, z), Right - left - Post, 0.04f, 0.04f, 0.004f, 1);
                Box(k, "RealWindow", V(midX, 1.41f, z), Right - left - Post, 0.88f, 0.006f, 0, 0);
            }
            foreach (float x in new[] { left, Right }) Box(k, Yellow, V(x, Roof - Post / 2, midZ), Post - 0.002f, Post, Front - Rear - Post, 0.005f, 1);
            Box(k, Yellow, V(Right, 0.95f, (Rear + 0.2f) / 2), 0.04f, 0.04f, 0.2f - Rear - Post, 0.004f, 1);
            Box(k, "RealWindow", V(Right, 1.41f, (Rear + 0.2f) / 2), 0.006f, 0.88f, 0.2f - Rear - Post, 0, 0);
            // A viga do braço, pendurada do quadro, com a guia onde corre o carro.
            Box(k, Alu, V(beamX, BeamY, midZ), 0.09f, 0.11f, Front - Rear - Post, 0.004f, 1);
            foreach (float z in new[] { Rear + 0.05f, Front - 0.05f }) Box(k, Black, V(beamX, BeamY + 0.07f, z), 0.12f, 0.035f, 0.05f, 0.003f, 0.5f);
            Box(k, Steel, V(beamX + 0.049f, BeamY, midZ), 0.008f, 0.03f, Front - Rear - 0.2f, 0.001f, 0.5f);
            // A fita-cola: ponte por cima dos rolos, com as correias que puxam a caixa.
            foreach (int e in Sides)
            {
                Box(k, Alu, V(TapeAt.x, 0.55f, Track + e * 0.29f), 0.07f, 0.9f, 0.04f, 0.004f, 1);
                Foot(k, TapeAt.x, Track + e * 0.29f, 0.1f);
                Box(k, Black, V(TapeAt.x, T + 0.12f, Track + e * 0.225f), 0.2f, 0.08f, 0.05f, 0.006f, 0.5f);
                Box(k, Black, TapeAt + V(0, -0.045f, e * 0.045f), 0.03f, 0.13f, 0.006f, 0.002f, 0.5f);
            }
            Box(k, Dark, V(TapeAt.x, 0.86f, Track), 0.2f, 0.12f, 0.62f, 0.008f, 0.6f);
            Rod(k, Steel, TapeAt - Z * 0.05f, TapeAt + Z * 0.05f, 0.008f, 10);
            // O comando e o ecrã, do lado da saída, e a coluna de luzes.
            Box(k, Dark, V(Right + 0.004f, 1.3f, -0.12f), 0.004f, 0.84f, 0.42f, 0.001f, 1);
            Control(k, V(Right + 0.066f, 1.17f, -0.12f), 0.36f, 0.46f, 0.12f);
            Box(k, Black, V(Right + 0.03f, 1.58f, -0.12f), 0.05f, 0.18f, 0.26f, 0.004f, 0.5f);
            Label(k, Panel, V(Right + 0.0556f, 1.58f, -0.12f), X, 0.23f, 0.15f, Curve);
            Signal(k, PackLamp);
            Spare(k);
        }

        static void Rollers(On k)
        {
            float len = RollTo - RollFrom, mid = (RollTo + RollFrom) / 2;
            foreach (int e in Sides)
            {
                Box(k, Alu, V(mid, T - 0.03f, Track + e * 0.25f), len, 0.07f, 0.02f, 0.003f, 1);
                foreach (float x in new[] { RollFrom + 0.1f, mid - 0.1f, RollTo - 0.08f })
                {
                    Box(k, Black, V(x, (T - 0.065f + 0.075f) / 2, Track + e * 0.25f), 0.04f, T - 0.14f, 0.04f, 0.003f, 0.6f);
                    Foot(k, x, Track + e * 0.25f, 0.075f);
                }
            }
            for (float x = RollFrom + 0.04f; x < RollTo - 0.03f; x += 0.075f) Rod(k, Shine, V(x, T - 0.02f, Track - 0.24f), V(x, T - 0.02f, Track + 0.24f), 0.02f, Mold.Rough ? 6 : 12);
            Box(k, Black, V(RollTo - 0.01f, T + 0.03f, Track), 0.012f, 0.06f, 0.3f, 0.002f, 0.5f);
        }

        /// <summary>Uma palete com caixas espalmadas de reserva, no canto livre.</summary>
        static void Spare(On k)
        {
            Vector3 c = V(0.66f, 0, -0.58f);
            for (int i = 0; i < 3; i++)
            {
                Box(k, "RealPallet", c + V((i - 1) * 0.25f, 0.011f, 0), 0.09f, 0.022f, 0.7f, 0.002f, 0.4f);
                Box(k, "RealPallet", c + V(0, 0.066f, (i - 1) * 0.3f), 0.6f, 0.088f, 0.09f, 0.002f, 0.4f);
            }
            for (int i = 0; i < 5; i++) Box(k, "RealPallet", c + V((i - 2) * 0.1275f, 0.121f, 0), 0.09f, 0.022f, 0.7f, 0.002f, 0.4f);
            Box(k, "RealCard", c + V(0, 0.132f + 0.14f, 0), 0.5f, 0.28f, 0.6f, 0.003f, 0);
            foreach (int e in Sides) Box(k, "RealStrap", c + V(0, 0.132f + 0.14f, e * 0.16f), 0.504f, 0.284f, 0.016f, 0.001f, 0);
        }

        /// <summary>O carro que corre na viga, com a origem no eixo dela.</summary>
        public static void Carriage(On k)
        {
            Box(k, Black, V(0.02f, 0, 0), 0.17f, 0.17f, 0.18f, 0.006f, 0.5f);
            Box(k, Alu, V(BeltX - BeamX, 0, 0), 0.09f, 0.2f, 0.11f, 0.004f, 1);
            Box(k, "RealMotorGrey", V(-0.01f, 0.13f, 0), 0.08f, 0.1f, 0.08f, 0.01f, 0.5f);
        }

        /// <summary>O carro da versão do jogo: leva um braço atravessado, para o lado do tapete, onde corre a corrediça do mastro.</summary>
        public static void CarriageMid(On k)
        {
            const float from = BeltMid - BeamMid - 0.07f, to = -0.05f, z = -0.085f;
            Box(k, Black, V(0.02f, 0, 0), 0.17f, 0.17f, 0.18f, 0.006f, 0.5f);
            Box(k, "RealMotorGrey", V(-0.01f, 0.13f, 0), 0.08f, 0.1f, 0.08f, 0.01f, 0.5f);
            Box(k, Alu, V((from + to) / 2, 0, z), to - from, 0.09f, 0.06f, 0.004f, 1);
            Box(k, Steel, V((from + to) / 2 - 0.02f, 0, z + 0.032f), to - from - 0.1f, 0.03f, 0.008f, 0.001f, 0.5f);
            Box(k, Black, V(from - 0.007f, 0, z), 0.014f, 0.1f, 0.07f, 0.003f, 0.5f);
            Box(k, "RealMotorGrey", V(from + 0.05f, 0.085f, z), 0.07f, 0.08f, 0.06f, 0.008f, 0.5f);
        }

        /// <summary>A corrediça que leva o mastro de lado, com a origem no eixo do mastro, à altura da viga.</summary>
        public static void Slide(On k) => Box(k, Alu, default, 0.09f, 0.2f, 0.11f, 0.004f, 1);

        /// <summary>O mastro que sobe e desce, com a garra de quatro ventosas: a origem é a face das ventosas.</summary>
        public static void Lifter(On k)
        {
            Box(k, Alu, V(0, 0.1f + Mast / 2, 0), 0.05f, Mast, 0.05f, 0.003f, 1);
            Box(k, Black, V(0, 0.11f + Mast, 0), 0.06f, 0.02f, 0.06f, 0.002f, 0.5f);
            Box(k, Black, V(0, 0.09f, 0), 0.07f, 0.03f, 0.07f, 0.003f, 0.5f);
            Box(k, Black, V(0, 0.068f, 0), 0.22f, 0.016f, 0.12f, 0.003f, 0.5f);
            foreach (int a in Sides) foreach (int e in Sides)
                At(k, Rubber, V(a * 0.08f, 0.06f, e * 0.035f), -Y).Turn(12, (0, 0.012f), (0.012f, 0.012f), (0.02f, 0.022f), (0.03f, 0.014f), (0.04f, 0.024f), (0.052f, 0.02f), (0.06f, 0.024f), (0.06f, 0));
            Wire(k, 0.005f, 0.02f, V(0.03f, 0.08f, 0), V(0.05f, 0.14f, 0), V(0.035f, 0.3f, 0), V(0.035f, 0.5f, 0));
        }

        /// <summary>A caixa de cartão sem as abas, com a origem no meio do fundo.</summary>
        public static void Carton(On k)
        {
            const float w = BoxWide, d = BoxDeep, h = BoxHigh, t = 0.005f;
            Box(k, "RealCard", V(0, t / 2, 0), w, t, d, 0, 0);
            foreach (int e in Sides)
            {
                Box(k, "RealCard", V(0, h / 2, e * (d - t) / 2), w, h, t, 0, 0);
                Box(k, "RealCard", V(e * (w - t) / 2, h / 2, 0), t, h, d - 2 * t, 0, 0);
            }
        }

        /// <summary>
        /// Uma aba, com a origem na dobra: a dobra ao comprido de X, a aba a subir e o lado de fora para +Z. Roda-se em X: aberta
        /// cai para fora, a -90 graus fica fechada. As compridas (dos lados de z) fecham por cima das curtas.
        /// </summary>
        public static void Flap(On k, bool wide) => Box(k, "RealCard", V(0, (wide ? FlapLong : FlapShort) / 2, wide ? 0.0045f : 0), (wide ? BoxWide : BoxDeep) - 0.008f, wide ? FlapLong : FlapShort, 0.004f, 0, 0);

        /// <summary>A fita-cola e a etiqueta de uma caixa fechada, com a origem no meio do fundo dela.</summary>
        public static void Seal(On k)
        {
            Box(k, "RealClearTube", V(0, BoxHigh + 0.0072f, 0), BoxWide + 0.002f, 0.0008f, 0.05f, 0, 0);
            foreach (int e in Sides) Box(k, "RealClearTube", V(e * (BoxWide / 2 + 0.0006f), BoxHigh - 0.03f, 0), 0.0008f, 0.075f, 0.05f, 0, 0);
            Label(k, "RealTag", V(0.1f, 0.1f, BoxDeep / 2 + 0.0006f), Z, 0.08f, 0.058f, new Rect(0, 0, 1, 1));
        }

        /// <summary>O rolo de fita-cola, com a origem em TapeAt: roda em Z.</summary>
        public static void Tape(On k)
        {
            At(k, "RealClearTube", -Z * 0.03f, Z).Turn(24, (0, 0.036f), (0, 0.085f), (0.06f, 0.085f), (0.06f, 0.036f));
            At(k, "RealCard", -Z * 0.031f, Z).Turn(16, (0, 0.03f), (0, 0.037f), (0.062f, 0.037f), (0.062f, 0.03f));
            foreach (int e in Sides) Box(k, Black, V(0, 0, e * 0.02f), 0.06f, 0.012f, 0.004f, 0.001f, 0);
        }

        /// <summary>Um bloco de madeira para embalar, com a origem em baixo.</summary>
        public static void Block(On k) => Box(k, "RealPine", V(0, BlockHigh / 2, 0), BlockLong, BlockHigh, BlockWide, 0.004f, 0);

        // ---------- Contentor de sucata ----------

        /// <summary>
        /// O contentor: a frente (virada para -Z, de onde vem o tapete) é baixa e inclinada, para as sobras caírem lá dentro;
        /// o fundo é alto. Assenta em dois patins com bolsas para os garfos da empilhadora, que entra por +Z.
        /// </summary>
        public const float SkipWide = 0.86f, SkipBack = 0.38f, SkipLip = -0.46f, SkipToe = -0.2f, SkipFloor = 0.11f, SkipHigh = 0.72f, SkipLow = 0.4f;
        public static readonly Vector3 SkipLamp = V(0.455f, 1.18f, 0.455f);
        /// <summary>Altura do bordo dos lados em z.</summary>
        static float SkipTop(float z) => Mathf.Lerp(SkipLow, SkipHigh, (z - SkipLip) / (SkipBack - SkipLip));

        public static void Skip(On k)
        {
            const float w = SkipWide / 2, t = 0.006f;
            float long_ = SkipBack - SkipToe, mid = (SkipBack + SkipToe) / 2;
            foreach (int s in Sides)
            {
                // Os patins: tubo retangular feito de quatro chapas, para a bolsa se ver oca.
                float x = s * 0.24f;
                Box(k, Yellow, V(x, 0.104f, mid), 0.2f, 0.012f, long_, 0.002f, 1);
                Box(k, Yellow, V(x, 0.006f, mid), 0.2f, 0.012f, long_, 0.002f, 1);
                foreach (int e in Sides) Box(k, Yellow, V(x + e * 0.094f, 0.055f, mid), 0.012f, 0.086f, long_, 0.002f, 1);
                Box(k, Black, V(x, 0.055f, mid), 0.17f, 0.08f, long_ - 0.08f, 0, 0);
                // Os lados, com o bordo inclinado, e os reforços.
                k(Yellow, V(s * w, 0, 0), -Z, Y, X).Plate(new[] { V2(-SkipToe, SkipFloor), V2(-SkipLip, SkipLow), V2(-SkipBack, SkipHigh), V2(-SkipBack, SkipFloor) }, -t / 2, t / 2, 0.001f, 1);
                Bar(k, Yellow, V(s * w, SkipHigh, SkipBack), V(s * w, SkipLow, SkipLip), 0.03f, 0.03f);
                foreach (float z in new[] { -0.02f, 0.2f }) Box(k, Yellow, V(s * (w + 0.014f), (SkipFloor + SkipTop(z)) / 2, z), 0.022f, SkipTop(z) - SkipFloor - 0.03f, 0.04f, 0.003f, 1);
            }
            Box(k, Yellow, V(0, SkipFloor + t / 2, mid), SkipWide, t, long_, 0.001f, 1);
            Box(k, Yellow, V(0, (SkipFloor + SkipHigh) / 2, SkipBack - t / 2), SkipWide, SkipHigh - SkipFloor, t, 0.001f, 1);
            Bar(k, Yellow, V(0, SkipFloor, SkipToe), V(0, SkipLow, SkipLip), SkipWide, t);
            Box(k, Yellow, V(0, SkipHigh, SkipBack), SkipWide + 0.03f, 0.03f, 0.03f, 0.004f, 1);
            Box(k, Yellow, V(0, SkipLow, SkipLip), SkipWide + 0.03f, 0.03f, 0.03f, 0.004f, 1);
            foreach (float x in new[] { -0.22f, 0, 0.22f }) Box(k, Yellow, V(x, (SkipFloor + SkipHigh) / 2, SkipBack + 0.012f), 0.04f, SkipHigh - SkipFloor - 0.03f, 0.022f, 0.003f, 1);
            Label(k, Sign, V(0.11f, 0.5f, SkipBack + 0.0006f), Z, 0.12f, 0.06f, Plaque);
            Label(k, Sign, V(-0.11f, 0.5f, SkipBack + 0.0006f), Z, 0.09f, 0.09f, Danger);
        }

        /// <summary>O poste que fica no canto da célula quando o contentor sai: a coluna de luzes e o sensor que vê se está cheio.</summary>
        public static void SkipPost(On k)
        {
            Vector3 c = V(SkipLamp.x, 0, SkipLamp.z);
            Box(k, Galva, c + Y * 0.005f, 0.085f, 0.01f, 0.085f, 0.001f, 1);
            foreach (int a in Sides) foreach (int e in Sides) Bolts(k, c + V(a * 0.03f, 0.01f, e * 0.03f), default, 1, Y, 0.012f);
            Box(k, Galva, c + Y * 0.555f, 0.04f, 1.09f, 0.04f, 0.003f, 1);
            Box(k, Cab, c + Y * 1.135f, 0.08f, 0.08f, 0.08f, 0.004f, 0.6f);
            Signal(k, SkipLamp);
            // O sensor, num braço curto, a olhar para dentro do contentor.
            Vector3 eye = c + V(-0.1f, 0.98f, -0.1f);
            Bar(k, Galva, c + Y * 0.98f, eye, 0.02f, 0.02f);
            Box(k, Black, eye, 0.045f, 0.06f, 0.045f, 0.004f, 0.4f);
            At(k, "RealLens", eye + V(-0.016f, -0.03f, -0.016f), V(-1, -1.2f, -1).normalized).Turn(12, (0, 0.012f), (0.002f, 0.009f), (0.003f, 0));
        }

        /// <summary>Uma camada de sobras dentro do contentor (0 a de baixo, 2 a de cima): pedaços de madeira e tiras de metal ao acaso.</summary>
        public static void Scrap(On k, int layer)
        {
            float y0 = SkipFloor + 0.03f + layer * 0.15f;
            int n = Mold.Rough ? 6 : 18;
            for (int i = 0; i < n; i++)
            {
                float y = y0 + Dice(i, layer, 1) * 0.07f;
                // Mais atrás quanto mais alto: a frente é inclinada e o bordo desce.
                float front = Mathf.Max(SkipToe + (SkipLip - SkipToe) * (y - SkipFloor) / (SkipLow - SkipFloor) + 0.1f, SkipLip + (y + 0.1f - SkipLow) / (SkipHigh - SkipLow) * (SkipBack - SkipLip));
                front = Mathf.Min(front, SkipBack - 0.2f);
                Vector3 p = V((Dice(i, layer, 2) - 0.5f) * 0.6f, y, Mathf.Lerp(front, SkipBack - 0.1f, Dice(i, layer, 3)));
                var q = Quaternion.Euler(Dice(i, layer, 4) * 50 - 25, Dice(i, layer, 5) * 360, Dice(i, layer, 6) * 50 - 25);
                On t = Turned(k, p, q);
                int kind = i % 3;
                if (kind == 0) Box(t, "RealPine", default, 0.12f + Dice(i, layer, 7) * 0.12f, 0.07f + Dice(i, layer, 8) * 0.05f, 0.09f, 0.003f, 0);
                else if (kind == 1) Box(t, Steel, default, 0.22f + Dice(i, layer, 7) * 0.12f, 0.006f, 0.05f, 0.001f, 1);
                else Box(t, "RealAluRaw", default, 0.1f + Dice(i, layer, 7) * 0.08f, 0.03f + Dice(i, layer, 8) * 0.03f, 0.06f, 0.002f, 0.5f);
            }
        }

        // ---------- Sobras ----------

        /// <summary>Seis sobras de formas diferentes, com a origem em baixo e o comprido ao longo de X.</summary>
        public static void Offcut(On k, int kind)
        {
            const string wood = "RealPine";
            // Para as que são um perfil ao comprido de X: contorno em (-z, y).
            On side = (m, o, x, y, z) => k(m, o, -Z, Y, X);
            switch (kind % 6)
            {
                case 0: Box(k, wood, V(0, 0.09f, 0), 0.3f, 0.18f, 0.2f, 0.004f, 0); break;
                case 1:
                    var half = new Vector2[13];
                    for (int i = 0; i < 13; i++) half[i] = V2(Mathf.Cos(i * Mathf.PI / 12) * 0.13f, Mathf.Sin(i * Mathf.PI / 12) * 0.13f);
                    side(wood, default, X, Y, Z).Plate(half, -0.19f, 0.19f, 0.003f);
                    break;
                case 2: side(wood, default, X, Y, Z).Plate(new[] { V2(-0.15f, 0), V2(0.15f, 0), V2(0.15f, 0.04f), V2(-0.11f, 0.2f), V2(-0.15f, 0.2f) }, -0.17f, 0.17f, 0.003f); break;
                case 3:
                    Box(k, wood, V(0, 0.1f, 0), 0.3f, 0.2f, 0.22f, 0.004f, 0);
                    foreach (int e in Sides) At(k, Black, V(e * 0.1503f, 0.1f, 0), X * e).Turn(16, (0, 0.04f), (0.0005f, 0));
                    break;
                case 4:
                    Box(k, wood, V(0, 0.05f, 0), 0.4f, 0.1f, 0.2f, 0.004f, 0);
                    Box(k, wood, V(-0.1f, 0.15f, 0), 0.2f, 0.1f, 0.2f, 0.004f, 0);
                    break;
                default: At(k, wood, default, Y).Turn(24, (0, 0), (0, 0.117f), (0.003f, 0.12f), (0.157f, 0.12f), (0.16f, 0.117f), (0.16f, 0)); break;
            }
        }

        // ---------- Estante de sobras ----------

        /// <summary>A estante: 2 m ao comprido de Z e 1 m de fundo, virada para +X. Três andares de quatro caixas inclinadas.</summary>
        public static readonly float[] RackDecks = { 0.22f, 0.82f, 1.42f };
        const float RackEnd = 0.93f, RackDeep = 0.42f, RackTop = 2.05f, BinPitch = 0.45f;
        /// <summary>O meio do fundo da caixa i (de 0 a 11): da esquerda para a direita de quem olha de frente, de cima para baixo.</summary>
        public static Vector3 BinAt(int i) => V(0.02f, RackDecks[2 - i / 4] + 0.05f, (i % 4 - 1.5f) * BinPitch);

        public static void Rack(On k)
        {
            foreach (int e in Sides)
            {
                foreach (int s in Sides)
                {
                    Box(k, "RealRackBlue", V(s * RackDeep, RackTop / 2 + 0.004f, e * RackEnd), 0.07f, RackTop - 0.008f, 0.05f, 0.004f, 0.6f);
                    Box(k, Galva, V(s * RackDeep, 0.004f, e * RackEnd), 0.11f, 0.008f, 0.1f, 0.001f, 1);
                    foreach (int a in Sides) Bolts(k, V(s * RackDeep + a * 0.044f, 0.008f, e * RackEnd), default, 1, Y, 0.014f);
                }
                // Travessas e diagonais entre o poste da frente e o de trás.
                for (int i = 0; i < 4; i++)
                {
                    float y = 0.12f + i * 0.6f;
                    Bar(k, "RealRackBlue", V(-RackDeep, y, e * RackEnd), V(RackDeep, y, e * RackEnd), 0.03f, 0.016f);
                    if (i < 3) Bar(k, "RealRackBlue", V((i % 2 == 0 ? -1 : 1) * RackDeep, y, e * RackEnd), V((i % 2 == 0 ? 1 : -1) * RackDeep, y + 0.6f, e * RackEnd), 0.03f, 0.016f);
                }
                // Proteção amarela do poste da frente.
                Box(k, Yellow, V(RackDeep + 0.041f, 0.2f, e * RackEnd), 0.008f, 0.4f, 0.09f, 0.002f, 1);
                foreach (int a in Sides) Box(k, Yellow, V(RackDeep + 0.005f, 0.2f, e * RackEnd + a * 0.041f), 0.08f, 0.4f, 0.008f, 0.002f, 1);
            }
            // Longarinas laranja: duas por andar, e as de cima.
            foreach (int s in Sides)
            {
                foreach (float y in RackDecks) Box(k, "RealRackOrange", V(s * RackDeep, y, 0), 0.05f, 0.09f, 2 * RackEnd - 0.05f, 0.004f, 0.6f);
                Box(k, "RealRackOrange", V(s * RackDeep, RackTop - 0.07f, 0), 0.05f, 0.09f, 2 * RackEnd - 0.05f, 0.004f, 0.6f);
            }
            for (int i = 0; i < 12; i++) Bin(Shift(k, V(0, RackDecks[i / 4] + 0.045f, (1.5f - i % 4) * BinPitch)));
        }

        /// <summary>Uma caixa de chapa cinzenta, com a frente baixa e os lados cortados em bisel: a origem é o meio do fundo, por baixo.</summary>
        static void Bin(On k)
        {
            const float w = 0.43f, back = -0.43f, front = 0.45f, high = 0.46f, lip = 0.13f, t = 0.004f;
            Box(k, Dark, V((back + front) / 2, t / 2, 0), front - back, t, w, 0.001f, 1);
            Box(k, Dark, V(back + t / 2, high / 2, 0), t, high, w, 0.001f, 1);
            Box(k, Dark, V(front - t / 2, lip / 2, 0), t, lip, w, 0.001f, 1);
            foreach (int e in Sides) k(Dark, V(0, 0, e * (w - t) / 2), X, Y, Z).Plate(new[] { V2(back, 0), V2(front, 0), V2(front, lip), V2(0.12f, high), V2(back, high) }, -t / 2, t / 2, 0.001f, 1);
            Box(k, Dark, V(front + 0.004f, lip - 0.012f, 0), 0.012f, 0.024f, w, 0.003f, 1);
        }
    }
}
