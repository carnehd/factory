using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Dobrar na Oficina e na fábrica de ensaio (-parte dobrar).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator BendTips()
        {
            var g = Game.I;
            var w = g.workshop;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            g.simSpeed = 0;
            bool Says(string what) => Root.Query<Label>().ToList().Any(l => Seen(l) && l.text != null && l.text.Contains(what));
            yield return NewDesign();
            yield return Wait(0.5f);
            yield return ClickUi("ws-material-Alumínio");
            yield return Wait(0.2f);
            yield return ClickUi("ws-form-Chapa");
            yield return Wait(0.2f);
            yield return ClickUi("tool-Dobrar");
            yield return Wait(0.6f);
            Check(w.Draft.steps.Count == 1 && w.Draft.steps[0].type == ToolType.Dobrar && Seen(Root.Q("ws-bend-0")) && Root.Q("tool-Dobrar").ClassListContains("on"), "Dobrar abre, com o lado, a curva e as medidas");
            Shot("dobrar_opcoes");
            yield return Wait(0.3f);
            yield return ClickUi("ws-bend-tight");
            yield return Wait(0.5f);
            Check(Says("racha"), "com a curva apertada, avisa que a chapa racha");
            Shot("dobrar_racha");
            yield return Wait(0.3f);
            yield return ClickUi("ws-bend-wide");
            yield return Wait(0.3f);
            Check(!Says("racha"), "com a larga, o aviso sai");
            yield return ClickUi("tool-Dobrar");
            yield return Wait(0.3f);
            yield return ClickUi("ws-bend-180");
            yield return Wait(0.6f);
            Check(w.Draft.steps.Count == 2 && w.Draft.steps[1].yaw == 180, "uma segunda dobra, do lado do braço");
            Shot("dobrar_duas");
            yield return Wait(0.2f);
            yield return ClickUi("ws-test");
            for (int i = 0; i < 22; i++) { yield return Wait(0.42f); Shot($"dobrar_teste_{i:00}"); }
            yield return Wait(0.2f);
            yield return ClickUi("ws-test");
            yield return Wait(0.3f);
            g.CloseWorkshop(null);
            yield return Wait(0.4f);
            g.ResizeWarehouse(20, 16);
            g.warehouse.Endless = true;
            var all = BendTrial.Build(g);
            g.simSpeed = 1;
            g.rig.LookAt(new Vector3(6.5f, 0.4f, 7.5f), 13, 0, 52);
            yield return Until(() => all.All(m => m.Core.Processed > 1), 90);
            Check(all.All(m => m != null && m.Core.Processed > 1 && m.Core.Skipped == null), "a fábrica de ensaio dobra tudo: " + string.Join(" ", all.Select(m => m.Core.Processed + m.Core.Skipped)));
            Shot("dobrar_fabrica");
            yield return Wait(0.3f);
            g.rig.LookAt(new Vector3(5.2f, 0.7f, 7), 2.6f, 12, 25);
            for (int i = 0; i < 10; i++) { yield return Wait(0.75f); Shot($"dobrar_perto_{i}"); }
            yield return Wait(0.3f);
        }
    }
}
