using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// O modelo do ecrã de um tapete, visto de quem está no tapete a olhar para o lado dele (+Z): dois postes aparafusados à calha e uma caixa
    /// de alumínio com um ecrã de cada lado. O primeiro filho é a caixa, que pode deslizar nos postes.
    /// </summary>
    public static class RealGauge
    {
        const string Dark = RealPlumbing.Dark, Steel = RealPlumbing.Metal, Galva = RealPlumbing.Galva, Bolt = RealPlumbing.Bolt, Black = "RealBlack";
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        /// <summary>O vidro, a meia espessura da caixa, a altura do meio do ecrã e a distância dela ao meio do tapete.</summary>
        internal const float Wide = 1.62f, High = Wide * GaugePanel.H / GaugePanel.W, Thick = 0.036f, Mid = 1.4f, Away = 0.5f;
        const float Rim = 0.032f, Leg = 0.35f, T = BeltPath.Top;

        internal static GaugePanel Make(Transform root)
        {
            var box = new GameObject("Caixa").transform;
            box.SetParent(root, false);
            box.gameObject.layer = root.gameObject.layer;
            var g = new Part.Group();
            Part.Get("Ecrã do tapete, caixa", Case).Show(box, g);
            Part.Get("Ecrã do tapete, postes", Posts).Show(root, g);
            g.Close(root.gameObject);
            GaugePanel panel = null;
            foreach (int s in Sides)
            {
                // Um ecrã está virado para -Z: o de trás é o mesmo, com meia volta.
                var face = new GameObject(s < 0 ? "Lado do tapete" : "Lado de fora").transform;
                face.SetParent(box, false);
                face.gameObject.layer = root.gameObject.layer;
                (face.localPosition, face.localRotation) = (new Vector3(0, Mid, Away + s * (Thick + 0.0022f)), Quaternion.Euler(0, s < 0 ? 0 : 180, 0));
                if (panel == null) panel = new GaugePanel(face);
                else
                {
                    var r = Kit.Show("Ecrãs", face, panel.Mesh, panel.Screen.sharedMaterial).GetComponent<MeshRenderer>();
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                const float px = Wide / GaugePanel.W;
                void Words(string text, float x, float y, float tall, Color color) => Stencil.Show(Stencil.Text(text), face, new Vector3((x - GaugePanel.W / 2) * px, (y - GaugePanel.H / 2) * px, -0.0016f), Quaternion.Euler(-90, 0, 0), tall * px, color, false);
                foreach (var (x, top, low) in new[] { (0.25f, "Velocidade", "células/s"), (0.75f, "Peças", "por minuto") })
                {
                    Words(top, GaugePanel.W * x, 288, 78, Color.white * 1.7f);
                    Words(low, GaugePanel.W * x, 50, 66, new Color(1.15f, 1.25f, 1.35f));
                }
            }
            panel.Fix(0, 0);
            return panel;
        }

        static void Case(Link k)
        {
            float w = Wide + Rim * 2, h = High + Rim * 2;
            var at = new Vector3(0, Mid, Away);
            k.On(Dark, at, X, Y, Z).Plate(Mold.Rect(w, h, 0.018f), -Thick, Thick, 0.006f, 1);
            foreach (int s in Sides)
            {
                k.On(Black, at + Z * (s * Thick), X * -s, Y, Z * s).Plate(Mold.Rect(Wide + 0.012f, High + 0.012f, 0.006f), 0, 0.0016f);
                foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, at + new Vector3(a * (w / 2 - 0.016f), b * (h / 2 - 0.016f), s * Thick), X * -s, Y, Z * s).Bolt(0.01f, a + b);
            }
            // Grelhas de ar em cima, e a calha de trás, por onde a caixa se prende aos postes.
            for (int i = -9; i <= 9; i++) k.On(Black, at + new Vector3(i * 0.05f, h / 2, 0), X, Z, Y).Plate(Mold.Rect(0.034f, 0.012f, 0.005f), 0, 0.0014f);
            k.On(Galva, at - Y * (h / 2 + 0.012f), X, Z, Y).Plate(Mold.Rect(w - 0.12f, 0.044f, 0.004f), -0.014f, 0.014f, 0.003f, 1);
        }

        static void Posts(Link k)
        {
            float top = Mid - High / 2 - Rim - 0.024f, low = T - 0.17f;
            foreach (int a in Sides)
            {
                var foot = new Vector3(a * Leg, 0, Away);
                k.On(Galva, foot, X, Z, Y).Plate(Mold.Rect(0.042f, 0.042f, 0.007f), low, top, 0.002f, 1);
                // Em cima, a garra que aperta a calha da caixa.
                k.On(Dark, foot + Y * (top - 0.004f), X, Z, Y).Plate(Mold.Rect(0.1f, 0.064f, 0.008f), -0.012f, 0.012f, 0.003f, 1);
                foreach (int b in Sides) k.On(Bolt, foot + new Vector3(b * 0.036f, top - 0.016f, 0), X, -Z, -Y).Bolt(0.014f, b);
                // Em baixo, a chapa aparafusada à calha do tapete e o calço que chega a ela.
                k.On(Dark, new Vector3(a * Leg, T - 0.1f, 0.442f), X, Y, Z).Plate(Mold.Rect(0.13f, 0.12f, 0.01f), 0, 0.01f, 0.003f, 1);
                k.On(Dark, new Vector3(a * Leg, T - 0.1f, 0.45f), X, Y, Z).Plate(Mold.Rect(0.05f, 0.1f, 0.004f), 0, 0.032f, 0.002f, 1);
                foreach (int b in Sides) foreach (int c in Sides) k.On(Bolt, new Vector3(a * Leg + b * 0.047f, T - 0.1f + c * 0.04f, 0.452f), X, Y, Z).Bolt(0.015f, b + c * 3);
            }
            // O cabo desce por dentro de um poste e entra na calha.
            k.On(Black, default, X, Y, Z).Pipe(0.007f, 0.03f, new Vector3(Leg + 0.027f, top - 0.03f, Away), new Vector3(Leg + 0.027f, T - 0.21f, Away), new Vector3(Leg + 0.027f, T - 0.21f, 0.4f));
        }
    }
}
