using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// O modelo da mesa giratória, a andar para +Z: uma mesa de rolos com um prato ao meio, que sobe um pouco, roda a peça
    /// e volta a descer. Nada passa acima dos rolos, para a peça poder rodar sem bater.
    /// </summary>
    public static class RealTurner
    {
        const string Yellow = RealPlumbing.Yellow, Dark = RealPlumbing.Dark, Steel = RealPlumbing.Metal, Galva = RealPlumbing.Galva, Bolt = RealPlumbing.Bolt, Roll = RealPlumbing.Steel, Rubber = RealPlumbing.Rubber,
            White = "RealPaintWhite", Green = "RealPaintGreen", Orange = "RealPaintOrange";
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };

        internal const float Side = 0.44f, Rad = 0.026f, Axis = BeltPath.Top - Rad - 0.001f;
        const float Disc = 0.2f;
        /// <summary>Quanto o prato sobe para levantar a peça dos rolos.</summary>
        public const float Lift = 0.026f;

        /// <summary>Monta a mesa e devolve o prato, que sobe em Y e roda à volta dele. turns = quartos de volta, a contar para a direita.</summary>
        public static Transform Make(Transform root, int turns)
        {
            var g = new Part.Group();
            Part.Get("Mesa giratória", Table).Show(root, g);
            var disc = Part.Get("Mesa giratória, prato " + turns, k => Plate(k, turns)).Show(root, g);
            g.Close(root.gameObject);
            return disc;
        }

        static void Table(Link k)
        {
            Frame(k);
            Rolls(k);
        }

        /// <summary>Longarinas, pés, travessas e as chapas da entrada e da saída.</summary>
        internal static void Frame(Link k)
        {
            foreach (int a in Sides)
            {
                // Longarina em C, com a aba para fora, os parafusos dos rolos e os pés.
                k.On(Yellow, new Vector3(a * Side, Axis - 0.012f, 0), Z, Y, X * a).Plate(Mold.Rect(0.98f, 0.1f, 0.006f), 0, 0.012f, 0.002f, 1);
                foreach (int b in Sides) k.On(Yellow, new Vector3(a * (Side + 0.02f), Axis - 0.012f + b * 0.046f, 0), Z, X, Y).Plate(Mold.Rect(0.98f, 0.04f, 0.004f), -0.004f, 0.004f, 0.0015f, 1);
                foreach (int b in Sides)
                {
                    Vector3 foot = new Vector3(a * (Side - 0.02f), 0, b * 0.38f);
                    k.On(Dark, foot, X, Z, Y).Plate(Mold.Rect(0.09f, 0.09f, 0.01f), 0, 0.01f, 0.002f, 1);
                    k.On(Dark, foot, X, Z, Y).Plate(Mold.Rect(0.044f, 0.044f, 0.006f), 0.01f, Axis - 0.06f, 0.002f, 1);
                    foreach (int c in Sides) k.On(Bolt, foot + new Vector3(0, 0.01f, c * 0.032f), X, Z, Y).Bolt(0.012f, a + c);
                }
                // Travessa de baixo, de pé a pé.
                k.On(Dark, new Vector3(a * (Side - 0.02f), 0.1f, 0), X, Y, Z).Plate(Mold.Rect(0.03f, 0.03f, 0.004f), -0.36f, 0.36f, 0.001f, 1);
            }
            foreach (int b in Sides)
            {
                k.On(Dark, new Vector3(0, 0.1f, b * 0.2f), Z, Y, X).Plate(Mold.Rect(0.03f, 0.03f, 0.004f), -Side + 0.03f, Side - 0.03f, 0.001f, 1);
                // Chapa de passagem na entrada e na saída, com a seta do sentido em que a peça anda.
                k.On(Steel, new Vector3(0, BeltPath.Top - 0.006f, b * 0.425f), X, Z, Y).Plate(Mold.Rect(Side * 2 - 0.02f, 0.13f, 0.006f), -0.004f, 0.004f, 0.0015f, 1);
                k.On(b < 0 ? Green : Orange, new Vector3(0, BeltPath.Top - 0.002f, b * 0.425f), X, Z, Y).Plate(new[] { new Vector2(-0.07f, -0.045f), new Vector2(0.07f, -0.045f), new Vector2(0, 0.045f) }, -0.001f, 0.0008f);
            }
        }

        static void Rolls(Link k)
        {
            // Rolos. Os do meio são interrompidos para dar lugar ao prato.
            const int rolls = 11;
            for (int i = 0; i < rolls; i++)
            {
                float z = (i - (rolls - 1) / 2f) * 0.0665f, gap = Disc + 0.018f;
                float cut = Mathf.Abs(z) < gap + Rad ? Mathf.Sqrt(Mathf.Max(0, gap * gap - Mathf.Pow(Mathf.Max(0, Mathf.Abs(z) - Rad), 2))) : 0;
                if (cut < 0.02f) Roller(k, new Vector3(0, Axis, z), Side - 0.006f);
                else foreach (int a in Sides)
                {
                    float half = (Side - 0.006f - cut) / 2;
                    Roller(k, new Vector3(a * (cut + half), Axis, z), half);
                    // Um suporte segura a ponta de dentro.
                    k.On(Dark, new Vector3(a * (cut + 0.001f), Axis - 0.03f, z), Z, Y, X * a).Plate(Mold.Rect(0.03f, 0.09f, 0.003f), -0.005f, 0, 0.001f, 1);
                }
                foreach (int a in Sides) k.On(Bolt, new Vector3(a * (Side + 0.012f), Axis, z), Z, Y, X * a).Bolt(0.014f, i);
            }
            // O corpo que levanta e roda o prato: base, cilindro e motor ao lado.
            k.On(Dark, Y * 0.115f, X, Z, Y).Plate(Mold.Rect(0.34f, 0.44f, 0.012f), 0, 0.012f, 0.002f, 1);
            k.On(Galva, Y * 0.127f, X, Z, Y).Turn(44, (0, 0.13f), (0.014f, 0.13f), (0.018f, 0.126f), (0.018f, 0.098f), (0.17f, 0.098f), (0.174f, 0.112f), (0.19f, 0.112f), (0.194f, 0.108f), (0.194f, 0.05f));
            k.On(Bolt, Y * 0.127f, X, Z, Y).Bolts(8, 0.114f, 0.018f, 0.013f);
            k.On(Steel, Y * 0.3f, X, Z, Y).Turn(32, (0, 0.05f), (0.12f, 0.05f), (0.12f, 0));
            Vector3 m = new Vector3(0.215f, 0.2f, 0);
            k.On(Dark, m, X, Y, Z).Turn(32, (-0.17f, 0), (-0.17f, 0.04f), (-0.164f, 0.048f), (-0.12f, 0.05f), (-0.118f, 0.045f), (0.06f, 0.045f), (0.062f, 0.052f), (0.076f, 0.052f), (0.076f, 0));
            for (int i = 0; i < 7; i++) k.On(Dark, m + Z * (-0.105f + i * 0.021f), X, Y, Z).Turn(28, (0, 0.044f), (0.001f, 0.051f), (0.005f, 0.051f), (0.006f, 0.044f));
            k.On(Galva, new Vector3(0.155f, 0.2f, 0.1f), X, Y, Z).Plate(Mold.Rect(0.19f, 0.12f, 0.012f), -0.024f, 0.036f, 0.004f, 1);
        }

        internal static void Roller(Link k, Vector3 c, float half)
        {
            k.On(Roll, c, Y, Z, X).Turn(22, (-half + 0.004f, 0.008f), (-half + 0.004f, Rad - 0.003f), (-half + 0.007f, Rad), (half - 0.007f, Rad), (half - 0.004f, Rad - 0.003f), (half - 0.004f, 0.008f));
            k.On(Steel, c, Y, Z, X).Turn(12, (-half, 0), (-half, 0.007f), (half, 0.007f), (half, 0));
        }

        /// <summary>O prato: aço em baixo, borracha em cima e uma seta curva do tamanho da volta que dá.</summary>
        static void Plate(Link k, int turns)
        {
            const float top = BeltPath.Top - 0.003f;
            k.On(Steel, default, X, Z, Y).Turn(56, (top - 0.03f, 0), (top - 0.03f, Disc - 0.02f), (top - 0.024f, Disc), (top - 0.006f, Disc), (top - 0.004f, Disc - 0.002f), (top - 0.004f, Disc - 0.008f));
            k.On(Rubber, default, X, Z, Y).Turn(56, (top - 0.006f, Disc - 0.008f), (top - 0.001f, Disc - 0.008f), (top, Disc - 0.01f), (top, 0));
            // Começa à frente e acaba para onde a frente da peça fica virada. Em X e Z, a direita é o sentido dos ponteiros.
            float way = turns == 3 ? -1 : 1, sweep = turns == 2 ? 180 : 90;
            const float r = 0.13f, w = 0.017f, head = 22;
            Vector2 P(float deg, float at) => new Vector2(Mathf.Sin(deg * way * Mathf.Deg2Rad), Mathf.Cos(deg * way * Mathf.Deg2Rad)) * at;
            void Bit(params Vector2[] o)
            {
                // O contorno tem de andar ao contrário dos ponteiros.
                float area = 0;
                for (int i = 0; i < o.Length; i++) { var n = o[(i + 1) % o.Length]; area += o[i].x * n.y - n.x * o[i].y; }
                if (area < 0) System.Array.Reverse(o);
                k.On(White, Y * top, X, Z, Y).Plate(o, -0.0005f, 0.0009f);
            }
            int steps = Mathf.RoundToInt((sweep - head) / 8);
            for (int i = 0; i < steps; i++)
            {
                float a = (sweep - head) * i / steps, b = (sweep - head) * (i + 1) / steps + 0.4f;
                Bit(P(a, r - w), P(a, r + w), P(b, r + w), P(b, r - w));
            }
            Bit(P(sweep - head, r - w * 2.4f), P(sweep - head, r + w * 2.4f), P(sweep + 2, r));
        }
    }
}
