using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>As pontas de polir e de gravar a trabalhar na Oficina (-parte polir), e o ecrã de gravar com o rato (-parte gravar).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator ShineTips()
        {
            var g = Game.I;
            var w = g.workshop;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            g.simSpeed = 0;
            yield return NewDesign();
            yield return Wait(0.5f);
            foreach (var (stuff, form) in new[] { ("Vidro", "ws-glass-chapa"), ("Ferro", "ws-form-Cubo"), ("Alumínio", "ws-form-Rolo") })
            {
                yield return ClickUi("ws-material");
                yield return Wait(0.2f);
                yield return ClickUi("ws-material-" + stuff);
                yield return Wait(0.2f);
                yield return ClickUi(form);
                yield return Wait(0.3f);
                if (w.Draft.steps.Count == 0)
                {
                    yield return ClickUi("tool-Polir");
                    yield return Wait(0.3f);
                    yield return ClickUi("tool-Gravar");
                    yield return Wait(0.3f);
                    Check(w.Draft.steps.Count == 2 && w.Draft.steps[0].type == ToolType.Polir && w.Draft.steps[1].Marks, "polir e gravar juntam-se com um clique cada");
                    var f = ShineTrial.Flower();
                    (w.Draft.steps[1].path, w.Draft.steps[1].curved, w.Draft.steps[1].shut) = (f.path, true, true);
                    w.Draft.steps[1].pts.AddRange(f.pts);
                    Measures.Take(w.Draft.steps[1], Processor.ApplyCached(PartShape.Raw(new RawKind(RawForm.Chapa, Substance.Vidro)), w.Draft.steps[0]).main);
                }
                w.Select(1);
                yield return Wait(0.6f);
                Shot("polir_passo_" + stuff);
                yield return Wait(0.2f);
                yield return ClickUi("ws-test");
                for (int i = 0; i < 9; i++) { yield return Wait(1); Shot($"polir_{stuff}_{i}"); }
                yield return Wait(0.2f);
                yield return ClickUi("ws-test");
                yield return Wait(0.3f);
                Check(w.Draft.steps.Count == 2, stuff + ": testou");
            }
        }

        IEnumerator EngraveClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            g.simSpeed = 0;
            bool Says(string what) => Root.Query<Label>().ToList().Any(l => Seen(l) && l.text != null && l.text.Contains(what));
            yield return NewDesign();
            yield return Wait(0.5f);
            yield return ClickUi("ws-material-Ferro");
            yield return Wait(0.3f);
            yield return ClickUi("tool-Gravar");
            yield return Wait(0.5f);
            bool marks = Seen(Root.Q("ws-mark-Circulo"));
            yield return Unfold("tool-Gravar");
            Check(marks && Root.Q("tool-Gravar").ClassListContains("on") && !Root.Q("tool-Fresa").ClassListContains("on"), "o passo escolhido acende Gravar, e não a Fresa");
            Shot("gravar_opcoes");
            yield return Wait(0.3f);
            yield return ClickUi("ws-mark-Circulo");
            yield return Wait(0.4f);
            Check(w.Draft.steps[0].path == MillPath.Circulo && w.Draft.steps[0].Marks, "muda o caminho e continua a só gravar");
            yield return ClickUi("ws-mark-Desenho");
            yield return Wait(0.6f);
            Check(w.Sketching && (Says("Gravar") || Says("gravar")), "Desenho abre o ecrã de desenhar");
            var view = Root.Q("sk-piece-view");
            Vector2 At(float x, float y)
            {
                Vector2 c = view.LocalToWorld(new Vector2(view.contentRect.width * x, view.contentRect.height * y)), size = view.panel.visualTree.layout.size;
                return new Vector2(c.x / size.x * Screen.width, (1 - c.y / size.y) * Screen.height);
            }
            yield return MoveTo(At(0.35f, 0.4f));
            yield return Press(true);
            for (int i = 1; i <= 24; i++) yield return MoveTo(At(0.35f + 0.012f * i, 0.4f + 0.12f * Mathf.Sin(i * 0.7f)), 2);
            yield return Press(false);
            yield return Wait(1);
            Check(w.Draft.steps[0].pts.Count > 5 && Mathf.Abs(w.SketchVolume - 1) < 1e-3f, $"um traço à mão fica gravado sem tirar volume ({w.Draft.steps[0].pts.Count} pontos, volume {w.SketchVolume:0.000})");
            yield return MoveTo(At(0.9f, 0.95f));
            yield return Wait(0.3f);
            Shot("gravar_desenho");
            yield return Wait(0.3f);
            yield return ClickUi("sk-done");
            yield return Wait(0.8f);
            Check(!w.Sketching && !Says("não toca"), "Pronto volta à Oficina");
            Shot("gravar_feito");
            yield return Wait(0.3f);
            yield return ClickUi("ws-save");
            yield return Wait(0.6f);
            Check(g.build.Placing != null && g.build.Placing.Cost == 190 && g.build.Placing.steps[0].Marks, "Colocar deixa a máquina na mão, a 190 €");
            g.build.SetMode(BuildMode.Select);
            g.ResizeWarehouse(24, 16);
            g.warehouse.Endless = true;
            var all = ShineTrial.Build(g);
            g.simSpeed = 1;
            g.rig.LookAt(new Vector3(8, 0.4f, 7.5f), 14, 0, 52);
            yield return Until(() => all.All(m => m.Core.Processed > 0), 90);
            Check(all.All(m => m != null && m.Core.Processed > 0 && m.Core.Skipped == null), "a fábrica de ensaio trabalha toda: " + string.Join(" ", all.Select(m => m.Core.Processed)));
            Shot("gravar_fabrica");
            yield return Wait(0.3f);
            foreach (var (x, z, n) in new[] { (5f, 7f, "a"), (9f, 7f, "b"), (9f, 11f, "c"), (5f, 3f, "d"), (9f, 3f, "e") })
            {
                g.rig.LookAt(new Vector3(x + 0.5f, 0.7f, z), 3, 15, 35);
                for (int i = 0; i < 2; i++) { yield return Wait(1.2f); Shot($"gravar_perto_{n}{i}"); }
                yield return Wait(0.2f);
            }
        }
    }
}
