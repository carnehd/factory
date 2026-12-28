using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>A lixa na Oficina, na linha de ensaio e na Inspeção (-parte lixa).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator SandClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            g.simSpeed = 0;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            string Text(string of) => string.Join(" | ", Root.Q(of).Query<Label>().ToList().Where(Seen).Select(l => l.text));
            bool Says(string what) => Root.Query<Label>().ToList().Any(l => Seen(l) && l.text != null && l.text.Contains(what));

            g.orders.Bring("Meio bloco");
            yield return NewDesign();
            yield return Wait(0.6f);
            yield return Unfold("tool-Lixa");
            Check(Seen(Root.Q("tool-Lixa")) && Root.Q("tool-Lixa").Query<Label>().ToList().Any(l => l.text == "+50 €"), "a lixa está na barra, a 50 €");
            yield return ClickUi("tool-Lixa");
            yield return Wait(0.5f);
            Check(w.Draft.steps.Count == 1 && w.Draft.steps[0].type == ToolType.Lixa && Says("Tudo") && Says("Topo") && Says("Lados"), "junta-se um passo, com as faces para escolher");
            Shot("lixa_oficina");
            yield return Wait(0.3f);
            yield return ClickText("Topo");
            yield return Wait(0.4f);
            Check(w.Draft.steps[0].faces == 1, "só o topo");
            Shot("lixa_topo");
            yield return Wait(0.3f);
            yield return ClickText("Lados");
            yield return Wait(0.3f);
            Check(w.Draft.steps[0].faces == 2, "só os lados");
            yield return ClickText("Tudo");
            yield return Wait(0.3f);
            Check(w.Draft.steps[0].faces == 0, "tudo");
            yield return ClickUi("ws-test");
            foreach (var (at, name) in new[] { (0.9f, "a"), (1.1f, "b"), (1.1f, "c"), (0.9f, "d") }) { yield return Wait(at); Shot("lixa_teste_" + name); }
            yield return Wait(0.3f);
            yield return ClickUi("ws-test");
            yield return Wait(0.3f);
            yield return ClickUi("ws-material");
            yield return Wait(0.3f);
            yield return ClickUi("ws-material-Ferro");
            yield return Wait(0.4f);
            w.Select(0);
            yield return Wait(0.4f);
            Check(Says("A lixa só trabalha madeira e a peça é de ferro") && Root.Q("tool-Lixa") == null, "com ferro avisa porquê, e o botão não está na barra");
            Shot("lixa_ferro");
            yield return Wait(0.3f);
            g.CloseWorkshop(null);
            yield return Wait(0.4f);

            g.ResizeWarehouse(24, 14);
            g.warehouse.Endless = true;
            var (plain, sanded, wood, metal) = SandTrial.Build(g);
            g.simSpeed = 1;
            g.rig.LookAt(new Vector3(10, 0.4f, 6.8f), 11, 0, 50);
            yield return Until(() => plain.log.entries.Count > 1 && sanded.log.entries.Count > 1 && metal.Core.Processed > 0, 90);
            Shot("lixa_linha");
            yield return Wait(0.3f);
            g.rig.LookAt(new Vector3(12, 0.4f, 7.5f), 4.5f, 0, 50);
            yield return Wait(1.5f);
            Shot("lixa_perto");
            yield return Wait(0.3f);
            g.rig.LookAt(new Vector3(8, 0.4f, 8), 3.6f, 20, 42);
            for (int i = 0; i < 6; i++) { yield return Wait(0.75f); Shot("lixa_braco_" + i); }
            g.rig.LookAt(new Vector3(12, 0.4f, 7.5f), 8, 0, 50);
            yield return Wait(0.8f);
            yield return Click(ScreenOf(new Vector2Int(14, 8)));
            yield return Wait(1);
            Check(Text("inspect").Contains("Madeira, lixada · "), "a inspeção diz que está lixada: " + Text("inspect"));
            Shot("lixa_inspecao");
            yield return Wait(0.3f);
            yield return ClickText("Parar");
            yield return Until(() => sanded.Holding, 20);
            yield return Wait(0.6f);
            Check(Text("inspect-piece").Contains("Lixada"), "a peça parada mostra a etiqueta Lixada: " + Text("inspect-piece"));
            Shot("lixa_inspecao_parada");
            yield return Wait(0.3f);
            yield return Click(ScreenOf(new Vector2Int(14, 7)));
            yield return Wait(1);
            Check(Text("inspect").Contains("Madeira · ") && !Text("inspect").Contains("ixada"), "a outra não");
            Shot("lixa_inspecao_por_lixar");
            yield return Wait(0.3f);
            g.rig.LookAt(new Vector3(7, 0.4f, 4), 8, 0, 50);
            yield return Wait(0.8f);
            yield return Click(ScreenOf(new Vector2Int(6, 3)));
            yield return Wait(0.8f);
            Check(Says("A lixa só trabalha madeira e a peça é de alumínio. Passou sem ser trabalhada."), "a máquina que recebe alumínio diz porquê");
            Shot("lixa_aviso");
            yield return Wait(0.3f);
        }
    }
}
