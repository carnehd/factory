using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// O forno de vidro na zona de testes, com um tapete que traz tabuleiros de areia e outro que leva as peças. Não faz
    /// parte da linha: trabalha sozinho, para se experimentarem as formas do molde.
    /// </summary>
    public sealed class FurnaceBench
    {
        /// <summary>Meio da célula do tapete do forno. A segunda célula fica em z + 1.</summary>
        public static readonly Vector3 Spot = new Vector3(-6, 0, -3);

        readonly RealBelt entry, exit;
        public readonly RealFurnace furnace;
        FurnacePanel panel;
        public FurnacePanel Panel => panel;
        public IEnumerable<Transform> Solid => new[] { entry.t, exit.t, furnace.t };
        public RealBelt Entry => entry;
        public RealBelt Exit => exit;

        /// <summary>Tabuleiros no tapete da entrada, e peças no da saída, com o sítio ao longo do forno.</summary>
        sealed class Load { public Transform t; public float z; }
        sealed class Glass { public PartItem p; public float z, half, heat, still; }
        readonly List<Load> trays = new List<Load>();
        readonly List<Glass> pieces = new List<Glass>();
        public int Made { get; private set; }
        ToolStep wanted;
        float since, was;

        public FurnaceBench(Transform stage)
        {
            int x = (int)Spot.x, z = (int)Spot.z;
            entry = new RealBelt(new[] { new Vector2Int(x - 2, z), new Vector2Int(x - 1, z) }, stage);
            exit = new RealBelt(new[] { new Vector2Int(x + 1, z), new Vector2Int(x + 2, z) }, stage);
            furnace = new RealFurnace(stage);
            furnace.t.localPosition = Spot;
            furnace.t.localRotation = Quaternion.Euler(0, 90, 0);
        }

        public void BuildUi(VisualElement ui, string saved) => panel = new FurnacePanel(ui, saved, s => (wanted, since) = (s, 0));

        /// <summary>Faz já a forma pedida, sem esperar que o jogador pare de mexer.</summary>
        public void Apply()
        {
            if (wanted == null) return;
            furnace.Set(wanted);
            wanted = null;
            was = furnace.At;
        }

        public void Tick(float dt, bool running)
        {
            // Enquanto se arrasta uma medida, o molde só muda de vez em quando.
            since += Time.unscaledDeltaTime;
            if (wanted != null && since > 0.12f) Apply();
            if (!running) return;

            // Há sempre um tabuleiro à espera antes do forno, e outro que aparece no princípio do tapete.
            const float start = -2.15f;
            if (trays.Count == 0 || trays[trays.Count - 1].z > start + 0.7f) trays.Add(new Load { t = furnace.NewTray(), z = start });
            float moved = 0;
            for (int i = 0; i < trays.Count; i++)
            {
                float stop = RealFurnace.Wait - i * 0.7f, step = Mathf.Min(0.7f * dt, stop - trays[i].z);
                if (step <= 0) continue;
                trays[i].z += step;
                moved = Mathf.Max(moved, step);
            }
            if (furnace.Ready && trays[0].z >= RealFurnace.Wait - 1e-4f)
            {
                furnace.Take(trays[0].t);
                trays.RemoveAt(0);
            }

            float before = furnace.Tray ? furnace.Tray.localPosition.z : 0, at = furnace.At;
            bool sand = furnace.Tray && furnace.Now == RealFurnace.Phase.Entra;
            furnace.Tick(dt);
            if (sand && furnace.Tray)
            {
                float step = furnace.Tray.localPosition.z - before;
                furnace.Move(step);
                if (before < -0.28f) moved = Mathf.Max(moved, step);
            }
            else if (furnace.Now >= RealFurnace.Phase.Abre && furnace.Piece != null) furnace.Move(furnace.At - at);
            entry.Move(moved);
            foreach (var t in trays) t.t.localPosition = new Vector3(0, BeltPath.Top + 0.001f, t.z);

            var p = furnace.Deliver();
            if (p != null)
            {
                Made++;
                pieces.Add(new Glass { p = p, z = furnace.Out, half = p.Shape.size.z * PartItem.Scale / 2, heat = 0.45f });
            }
            const float end = 2.4f;
            float far = 0;
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var g = pieces[i];
                float step = Mathf.Min(RealFurnace.Speed * dt, end - g.half - g.z);
                if (step > 0) { g.z += step; far = Mathf.Max(far, step); }
                else g.still += dt;
                g.heat = Mathf.Max(0, g.heat - dt * 0.075f);
                g.p.t.localPosition = new Vector3(0, BeltPath.Top + g.p.HalfHeight, g.z);
                RealFurnace.Warm(g.p, g.heat);
                // Fica à vista até a seguinte precisar do lugar. A lista vai da mais antiga para a mais nova.
                bool pushed = i < pieces.Count - 1 && g.z - g.half - pieces[i + 1].z - pieces[i + 1].half < 0.04f;
                if (pushed || g.still > 12) { g.p.Destroy(); pieces.RemoveAt(i); }
            }
            if (furnace.Now == RealFurnace.Phase.Sai && furnace.Piece != null && furnace.At + furnace.Out > 1) far = Mathf.Max(far, furnace.At - at);
            exit.Move(far);
            panel?.Tell(furnace.Now, furnace.Left, furnace.Level);
        }

        public void Show(bool on)
        {
            foreach (var t in Solid) t.gameObject.SetActive(on);
        }

        public void Look(CameraRig rig) => rig.ShowFrom(RealBeltBench.Stage + Spot + new Vector3(0.1f, 1.02f, 0.2f), 6.3f, 28, 9);
        /// <summary>O molde de perto, entre as vigas e o tapete.</summary>
        public void Near(CameraRig rig) => rig.ShowFrom(RealBeltBench.Stage + Spot + new Vector3(0.1f, 0.68f, 0), 3, 16, 14);
    }
}
