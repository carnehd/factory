using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// O modelo da inspeção, a andar para +Z: a mesa de rolos da mesa giratória, sem o prato, com um pórtico por cima, uma câmara
    /// virada para baixo e uma luz que diz se deixa seguir ou se para. É simples de propósito: o modelo realista vem depois.
    /// </summary>
    public static class RealInspector
    {
        const string Yellow = RealPlumbing.Yellow, Dark = RealPlumbing.Dark, Steel = RealPlumbing.Metal, Bolt = RealPlumbing.Bolt, Black = "RealBlack", White = "RealPaintWhite", Lens = "RealLens";
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        /// <summary>O pórtico: o meio dos postes e a altura da travessa. A peça mais alta passa por baixo da câmara.</summary>
        const float Post = 0.466f, High = 1.56f;

        /// <summary>Monta a máquina e devolve a luz de deixar seguir e a de parar.</summary>
        public static (GameObject go, GameObject stop) Make(Transform root)
        {
            var g = new Part.Group();
            Part.Get("Inspeção", Body).Show(root, g);
            RealTread.Show(root, g, RealTurner.Side - 0.006f, 0, RealTurner.Seen);
            g.Close(root.gameObject);
            Vector3 at = new Vector3(Post, High + 0.075f, 0);
            return (RealSaw.Lamp(root, Pal.GlowGreen, at), RealSaw.Lamp(root, Pal.GlowRed, at + Y * 0.04f));
        }

        static void Body(Link k)
        {
            RealTurner.Frame(k);
            RealTurner.Pan(k);
            RealTread.Still(k, RealTurner.Side - 0.006f, 0, RealTurner.Seen);
            const int rolls = 11;
            for (int i = 0; i < rolls; i++)
            {
                float z = (i - (rolls - 1) / 2f) * 0.0665f;
                foreach (int a in Sides) k.On(Bolt, new Vector3(a * (RealTurner.Side + 0.012f), RealTurner.Axis, z), Z, Y, X * a).Bolt(0.014f, i);
            }
            foreach (int a in Sides)
            {
                // Poste, com a sapata no chão.
                k.On(Dark, X * (a * Post), X, Z, Y).Plate(Mold.Rect(0.05f, 0.12f, 0.008f), 0, 0.012f, 0.002f, 1);
                k.On(Yellow, X * (a * Post), X, Z, Y).Plate(Mold.Rect(0.044f, 0.06f, 0.008f), 0.012f, High - 0.03f, 0.002f, 1);
                foreach (int b in Sides) k.On(Bolt, new Vector3(a * Post, 0.012f, b * 0.046f), X, Z, Y).Bolt(0.012f, a + b);
            }
            k.On(Yellow, Y * High, Z, Y, X).Plate(Mold.Rect(0.06f, 0.06f, 0.008f), -Post - 0.022f, Post + 0.022f, 0.002f, 1);
            // A câmara, virada para baixo, entre duas réguas de luz.
            k.On(Dark, Y * High, X, Z, Y).Plate(Mold.Rect(0.12f, 0.14f, 0.012f), -0.13f, -0.03f, 0.004f, 1);
            k.On(Steel, Y * High, X, Z, Y).Turn(30, (-0.165f, 0), (-0.165f, 0.036f), (-0.162f, 0.04f), (-0.13f, 0.04f), (-0.13f, 0));
            k.On(Lens, Y * High, X, Z, Y).Turn(30, (-0.168f, 0), (-0.166f, 0.028f), (-0.164f, 0.028f), (-0.164f, 0));
            foreach (int a in Sides)
            {
                k.On(Black, new Vector3(a * 0.24f, High, 0), X, Z, Y).Plate(Mold.Rect(0.24f, 0.07f, 0.006f), -0.06f, -0.03f, 0.002f, 1);
                k.On(White, new Vector3(a * 0.24f, High, 0), X, Z, Y).Plate(Mold.Rect(0.22f, 0.05f, 0.004f), -0.064f, -0.06f, 0.001f, 1);
            }
            // O pé da coluna de luzes.
            k.On(Dark, new Vector3(Post, High, 0), X, Z, Y).Turn(24, (0.03f, 0), (0.03f, 0.018f), (0.06f, 0.018f), (0.06f, 0));
        }
    }
}
