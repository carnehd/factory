using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>No teste da Oficina há uma peça de cada vez, em cada tipo de máquina (-parte umapeca).</summary>
        IEnumerator OnePiece()
        {
            var g = Game.I;
            var w = g.workshop;
            ToolStep Cut(Offcut to) => new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, 0.5f, 0.5f), offcut = to };
            var all = new List<(string name, MachineBlueprint bp, int most)>
            {
                ("corte", ReachTrial.Make("Corte", 0, Cut(Offcut.Lixo)), 1),
                ("corte com as duas metades", ReachTrial.Make("Corte 2", 0, Cut(Offcut.Saida2)), 2),
                ("torno", ReachTrial.Make("Torno", 0, new ToolStep { type = ToolType.Torno, profile = TurnProfile.Esfera }), 1),
                ("montagem", null, 2), ("forno", null, 1), ("pintura", null, 1),
                ("jato de água", GlassTrial.Make("Jato", MachineKind.Jato, MachineBlueprint.Bought, 1, GlassTrial.Jet(MillPath.Retangulo, 0.8f, 0.8f)), 3)
            };
            foreach (var (name, bp, most) in all)
            {
                var kind = name == "montagem" ? MachineKind.Montagem : name == "forno" ? MachineKind.Forno : MachineKind.Pintura;
                if (bp != null) g.OpenWorkshop(bp);
                else { g.orders.Bring(kind == MachineKind.Forno ? "Copo" : "Roda com eixo"); g.OpenWorkshop(null, null, kind == MachineKind.Montagem ? -1 : 0); }
                yield return Wait(0.4f);
                if (name == "pintura") { yield return ClickUi("tool-Tinta"); yield return Wait(0.4f); }
                yield return ClickUi("ws-test");
                yield return null;
                if (!w.Testing) { Check(false, name + ": o teste não arrancou"); g.CloseWorkshop(null); continue; }
                Time.timeScale = 4;
                int fed = w.Fed, rounds = 0, top = 0, seen = 0;
                string bad = "";
                float start = Time.unscaledTime;
                while (rounds < 3 && Time.unscaledTime - start < 25)
                {
                    yield return null;
                    top = Mathf.Max(top, w.Loose);
                    // As que se veem mesmo: as da linha e as que estão a cair.
                    int real = FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Count(f => f.name == "Peça" && f.GetComponent<MeshRenderer>().enabled && f.transform.position.y > -50);
                    seen = Mathf.Max(seen, real);
                    if (w.Fed == fed) continue;
                    fed = w.Fed;
                    rounds++;
                    if (w.Loose > (name == "montagem" ? 2 : 1)) bad += $"na volta {rounds} já havia {w.Loose}; ";
                }
                Time.timeScale = 1;
                if (name == "corte") Shot("umapeca");
                Check(rounds == 3 && bad == "" && top <= most, $"{name}: {rounds} voltas, no máximo {top} à vista ({seen} contadas no cenário). {bad}");
                yield return Wait(0.2f);
                yield return ClickUi("ws-test");
                g.CloseWorkshop(null);
                yield return Wait(0.2f);
            }
        }
    }
}
