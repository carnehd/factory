using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// O modelo da fonte de material, a andar para +Z: a mesa das máquinas de uma célula, com uma cabine de chapa por cima e uma porta de enrolar
    /// à frente. A porta são réguas soltas, que sobem para dentro da caixa do rolo.
    /// </summary>
    public static class RealFeeder
    {
        const string Coat = "RealCabinet", Yellow = RealPlumbing.Yellow, Dark = RealPlumbing.Dark, Steel = RealPlumbing.Metal, Galva = RealPlumbing.Galva, Bolt = RealPlumbing.Bolt, Black = "RealBlack";
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        const float T = BeltPath.Top;
        /// <summary>Onde a peça se faz, a contar do meio da célula, e onde está a porta.</summary>
        internal const float Middle = -0.13f, Front = 0.262f;
        /// <summary>Meia largura, trás e frente da cabine; altura do teto; vão da porta.</summary>
        const float W = 0.462f, Back = -0.485f, Face = 0.25f, Roof = 1.29f, Gate = 0.39f, Lintel = 1.205f;
        const int Slats = 10;
        const float Tall = (Lintel - T - 0.004f) / Slats;

        internal sealed class Moving
        {
            internal Transform[] slats;
            internal RealTread Tread;

            /// <summary>0 é fechada, 1 é toda aberta.</summary>
            internal void Door(float open)
            {
                for (int i = 0; i < Slats; i++)
                {
                    float y = T + 0.004f + (i + open * Slats) * Tall;
                    slats[i].localPosition = new Vector3(0, y, Front);
                    bool on = y < Lintel + 0.03f;
                    if (slats[i].gameObject.activeSelf != on) slats[i].gameObject.SetActive(on);
                }
            }
        }

        internal static Moving Make(Transform root)
        {
            var g = new Part.Group();
            Part.Get("Fonte de material", Body).Show(root, g);
            var m = new Moving { Tread = RealTread.Show(root, g, RealTurner.Side - 0.006f, 0, RealTurner.Seen), slats = new Transform[Slats] };
            for (int i = 0; i < Slats; i++) m.slats[i] = Part.Get(i == 0 ? "Fonte de material, régua de baixo" : "Fonte de material, régua", i == 0 ? (System.Action<Link>)Edge : Slat).Show(root, g);
            g.Close(root.gameObject);
            m.Door(0);
            return m;
        }

        static void Body(Link k)
        {
            RealTurner.Frame(k);
            RealTurner.Pan(k);
            RealTread.Still(k, RealTurner.Side - 0.006f, 0, RealTurner.Seen);
            float mid = (Back + Face) / 2, deep = Face - Back, high = Roof - T, up = (Roof + T) / 2;
            foreach (int a in Sides)
            {
                // Lado: chapa com um painel encaixado, dobradiças e a grelha de ar.
                k.On(Coat, new Vector3(a * W, up, mid), Z, Y, X * a).Plate(Mold.Rect(deep, high, 0.004f), -0.012f, 0, 0.0015f, 1);
                k.On(Coat, new Vector3(a * W, up + 0.02f, mid), Z, Y, X * a).Plate(Mold.Rect(deep - 0.14f, high - 0.2f, 0.018f), 0, 0.008f, 0.003f, 1);
                for (int i = 0; i < 7; i++) k.On(Black, new Vector3(a * (W + 0.008f), T + 0.17f + i * 0.021f, mid), Z, Y, X * a).Plate(Mold.Rect(0.3f, 0.009f, 0.004f), 0, 0.0012f);
                foreach (int b in Sides) foreach (int c in Sides) k.On(Bolt, new Vector3(a * (W + 0.008f), up + 0.02f + b * (high / 2 - 0.125f), mid + c * (deep / 2 - 0.095f)), Z, Y, X * a).Bolt(0.012f, a + b * 20 + c);
                // Cantos da cabine e as calhas da porta.
                k.On(Dark, new Vector3(a * (W - 0.012f), T - 0.004f, Back + 0.012f), X, Z, Y).Plate(Mold.Rect(0.034f, 0.034f, 0.006f), 0, high + 0.004f, 0.002f, 1);
                k.On(Coat, new Vector3(a * (W + Gate) / 2, up, Face), X, Y, Z).Plate(Mold.Rect(W - Gate, high, 0.004f), -0.012f, 0.004f, 0.0015f, 1);
                k.On(Galva, new Vector3(a * (Gate + 0.008f), (T + Lintel) / 2, Front), X, Y, Z).Plate(Mold.Rect(0.026f, Lintel - T, 0.004f), -0.01f, 0.016f, 0.002f, 1);
                k.On(Yellow, new Vector3(a * (Gate + 0.043f), (T + Lintel) / 2 - 0.03f, Face + 0.004f), X, Y, Z).Plate(Mold.Rect(0.03f, Lintel - T - 0.12f, 0.004f), 0, 0.0016f);
                // A caixa do rolo tem uma tampa redonda de cada lado.
                k.On(Dark, new Vector3(a * (W - 0.006f), Lintel + 0.066f, Front + 0.012f), Z, Y, X * a).Turn(36, (0, 0), (0, 0.082f), (0.008f, 0.085f), (0.014f, 0.08f), (0.016f, 0.03f), (0.022f, 0.026f), (0.022f, 0));
                k.On(Bolt, new Vector3(a * (W + 0.008f), Lintel + 0.066f, Front + 0.012f), Z, Y, X * a).Bolts(6, 0.058f, 0.012f, 0.01f);
            }
            // Costas, com a porta de serviço, o puxador e as dobradiças.
            k.On(Coat, new Vector3(0, up, Back), X, Y, -Z).Plate(Mold.Rect(W * 2 - 0.02f, high, 0.004f), -0.012f, 0, 0.0015f, 1);
            k.On(Coat, new Vector3(0, up, Back), X, Y, -Z).Plate(Mold.Rect(0.66f, high - 0.13f, 0.02f), 0, 0.012f, 0.004f, 1);
            k.On(Dark, new Vector3(-0.27f, up, Back - 0.012f), X, Y, -Z).Plate(Mold.Rect(0.03f, 0.13f, 0.012f), 0, 0.02f, 0.006f, 1);
            foreach (int b in Sides) k.On(Steel, new Vector3(0.34f, up + b * 0.24f, Back - 0.008f), X, Z, Y).Turn(20, (-0.035f, 0), (-0.035f, 0.011f), (0.035f, 0.011f), (0.035f, 0));
            // Teto, com a aba toda à volta, a tampa e quatro olhais para a grua.
            k.On(Coat, new Vector3(0, Roof, mid), X, Z, Y).Plate(Mold.Rect(W * 2 + 0.016f, deep + 0.016f, 0.012f), -0.006f, 0.02f, 0.006f, 1);
            k.On(Coat, new Vector3(0, Roof + 0.02f, mid - 0.03f), X, Z, Y).Plate(Mold.Rect(0.56f, 0.4f, 0.03f), 0, 0.014f, 0.005f, 1);
            k.On(Dark, new Vector3(0, Roof + 0.034f, mid - 0.03f), X, Z, Y).Plate(Mold.Rect(0.15f, 0.03f, 0.012f), 0, 0.02f, 0.006f, 1);
            foreach (int a in Sides) foreach (int b in Sides)
            {
                var at = new Vector3(a * (W - 0.07f), Roof + 0.02f, mid + b * (deep / 2 - 0.06f));
                k.On(Galva, at, X, Z, Y).Turn(20, (0, 0.022f), (0.006f, 0.022f), (0.007f, 0.012f), (0.012f, 0.01f), (0.012f, 0));
                k.On(Bolt, at + Y * 0.012f, X, Z, Y).Bolt(0.016f, a + b * 9);
            }
            // A caixa onde a porta se enrola, e o motor dela ao lado.
            var drum = new Vector2[22];
            for (int i = 0; i < drum.Length; i++)
            {
                float t = (i / (drum.Length - 1f) * 270 - 90) * Mathf.Deg2Rad;
                drum[i] = new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * 0.078f;
            }
            k.On(Coat, new Vector3(0, Lintel + 0.066f, Front + 0.012f), Z, Y, -X).Plate(drum, -W + 0.004f, W - 0.004f, 0.002f, 1);
            k.On(Dark, new Vector3(0, Lintel - 0.004f, Front + 0.03f), X, Z, Y).Plate(Mold.Rect(Gate * 2, 0.02f, 0.003f), -0.006f, 0.006f, 0.001f, 1);
            // Soleira da porta, às riscas.
            for (int i = 0; i < 9; i++)
            {
                float x = (i - 4) * 0.09f;
                k.On(Black, new Vector3(0, Lintel + 0.066f, Front + 0.0905f), X, Y, Z).Plate(new[] { new Vector2(x - 0.036f, -0.018f), new Vector2(x + 0.006f, -0.018f), new Vector2(x + 0.036f, 0.018f), new Vector2(x - 0.006f, 0.018f) }, 0, 0.0012f);
            }
        }

        /// <summary>Uma régua da porta: chapa curva, com o encaixe da seguinte em cima. y = 0 é a aresta de baixo.</summary>
        static void Slat(Link k) => k.On(Galva, default, Z, Y, X).Plate(new[]
        {
            new Vector2(-0.004f, 0.001f), new Vector2(0.003f, 0.001f), new Vector2(0.008f, Tall * 0.22f), new Vector2(0.0095f, Tall * 0.5f), new Vector2(0.008f, Tall * 0.78f), new Vector2(0.003f, Tall - 0.003f), new Vector2(-0.004f, Tall - 0.001f)
        }, -Gate - 0.006f, Gate + 0.006f, 0.0008f, 1);

        /// <summary>A de baixo leva o vedante de borracha e uma faixa amarela.</summary>
        static void Edge(Link k)
        {
            Slat(k);
            k.On(Black, new Vector3(0, 0.004f, 0.002f), X, Z, Y).Plate(Mold.Rect(Gate * 2, 0.024f, 0.006f), -0.004f, 0.01f, 0.002f, 1);
            k.On(Yellow, new Vector3(0, Tall * 0.55f, 0.0095f), X, Y, Z).Plate(Mold.Rect(Gate * 2 - 0.02f, 0.026f, 0.003f), 0, 0.0014f);
        }
    }
}
