using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>As máquinas de vidro na Oficina, na mão e na fábrica (-parte vidrojogo).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator GlassClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            g.simSpeed = 0;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            string Text(string of) => string.Join(" | ", Root.Q(of).Query<Label>().ToList().Where(Seen).Select(l => l.text));
            bool Says(string what) => Root.Query<Label>().ToList().Any(l => Seen(l) && l.text != null && l.text.Contains(what));
            IEnumerator Pic(string name, float wait = 0.5f) { yield return Wait(wait); Shot("vidro_" + name); yield return Wait(0.2f); }

            // Comprar a chapa.
            yield return ClickUi("rail-material");
            yield return Wait(0.3f);
            yield return ClickUi("raw-Vidro");
            yield return Wait(0.3f);
            Check(Seen(Root.Q("raw-sheet")), "a página Material tem a chapa de vidro");
            yield return Pic("material");
            yield return ClickUi("rail-material");
            yield return Wait(0.3f);

            // Do zero, com madeira, o jato troca logo para a chapa.
            yield return NewDesign();
            yield return Wait(0.6f);
            yield return ClickUi("ws-material");
            yield return Wait(0.2f);
            yield return ClickUi("ws-material-Vidro");
            yield return Wait(0.4f);
            yield return Pic("barra");
            yield return Unfold("kind-jet");
            Check(Seen(Root.Q("kind-jet")) && Seen(Root.Q("kind-core")), "com vidro, a barra tem o jato e a broca de diamante");
            yield return ClickUi("kind-jet");
            yield return Wait(0.6f);
            Check(w.Draft.Kind == MachineKind.Jato && w.Draft.steps.Count == 1 && w.Draft.steps[0].path == MillPath.Retangulo, "o jato começa com um retângulo");
            yield return Pic("jato");
            yield return ClickUi("ws-jet-Circulo");
            yield return Wait(0.4f);
            Check(w.Draft.steps[0].path == MillPath.Circulo && Says("Diâmetro"), "círculo, com o diâmetro");
            yield return Pic("jato_circulo");
            yield return ClickUi("ws-jet-Reta");
            yield return Wait(0.4f);
            yield return Pic("jato_reta");
            yield return ClickUi("ws-jet-Desenho");
            yield return Wait(0.8f);
            Check(w.Sketching, "abre o ecrã de desenho");
            yield return Pic("jato_desenho");
            yield return ClickUi("sk-done");
            yield return Wait(0.4f);
            yield return ClickUi("ws-jet-Circulo");
            yield return Wait(0.4f);
            yield return ClickUi("ws-sheet-Lixo");
            yield return Wait(0.3f);
            Check(w.Draft.sheet == Offcut.Lixo, "o resto da chapa pode ir para o lixo");
            yield return ClickUi("ws-sheet-Saida2");
            yield return Wait(0.3f);
            Check(w.Draft.sheet == Offcut.Saida2 && w.Draft.steps[0].offcut == Offcut.Saida1, "ou sair por B, com a peça em A");
            for (int i = 0; i < 3; i++) { yield return ClickUi("ws-glass-more"); yield return Wait(0.5f); }
            Check(w.Draft.steps.Count == 4 && w.Draft.steps.All(s => s.path == MillPath.Circulo) && w.Draft.steps.Select(s => s.pos).Distinct().Count() == 4 && !Says("O jato não tirou"), "outro corte tira mais uma peça da mesma chapa, noutro sítio: " + string.Join(" ", w.Draft.steps.Select(s => s.pos)));
            yield return Pic("jato_quatro");
            yield return ClickUi("ws-test");
            for (int i = 0; i < 16; i++) yield return Pic("jato_teste_" + i, 0.9f);
            yield return ClickUi("ws-test");
            yield return Wait(0.4f);

            yield return ClickUi("ws-material");
            yield return Wait(0.3f);
            yield return ClickUi("ws-glass-chapa");
            yield return Wait(0.4f);
            yield return ClickUi("kind-core");
            yield return Wait(0.3f);
            Check(w.Draft.Kind == MachineKind.Jato, "o primeiro clique só avisa que é outra máquina");
            yield return ClickUi("kind-core");
            yield return Wait(0.8f);
            Check(w.Draft.Kind == MachineKind.Diamante && w.Draft.steps.Count == 1 && w.Draft.steps[0].ring, "a broca de diamante começa com um furo");
            yield return ClickUi("ws-glass-more");
            yield return Wait(0.5f);
            Check(w.Draft.steps.Count == 2, "outro clique junta outro furo");
            yield return Pic("broca");
            yield return ClickUi("ws-test");
            for (int i = 0; i < 7; i++) yield return Pic("broca_teste_" + i, 1);
            yield return ClickUi("ws-test");
            yield return Wait(0.4f);
            yield return ClickUi("ws-save");
            yield return Wait(0.6f);
            Check(g.build.Mode == BuildMode.Machine && g.build.Placing.IsGlass && g.build.Placing.rawForm == RawForm.Chapa && g.build.Placing.glass == MachineBlueprint.Bought, "Colocar deixa a máquina na mão, com a chapa comprada");
            g.rig.LookAt(new Vector3(8, 0.4f, 6), 9, 0, 52);
            yield return Wait(0.5f);
            yield return MoveTo(ScreenOf(new Vector2Int(8, 6)));
            yield return Pic("mao");
            yield return Click(ScreenOf(new Vector2Int(8, 6)));
            yield return Wait(0.5f);
            Check(g.grid[new Vector2Int(9, 7)] is Machine m0 && m0.bp.IsGlass, "um clique põe-na, com 3 × 3 células");
            g.build.Drop();
            g.RemoveEntity(g.grid[new Vector2Int(8, 6)]);
            yield return ClickUi("add-machine");
            yield return ClickUi("page-machine-" + (g.library.items.Count - 1));
            yield return Pic("lista", 1);
            Check(Says("Ocupa 3 × 3 células"), "a página diz que ocupa 3 × 3");
            g.hud.Open(Hud.Window.None);
        }

        /// <summary>As máquinas de vidro a trabalhar na fábrica, e o cartão (-parte vidrofabrica).</summary>
        IEnumerator GlassLine()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            bool Says(string what) => Root.Query<Label>().ToList().Any(l => Seen(l) && l.text != null && l.text.Contains(what));
            IEnumerator Pic(string name, float wait = 0.5f) { yield return Wait(wait); Shot("vidro_" + name); yield return Wait(0.2f); }

            g.ResizeWarehouse(24, 14);
            g.warehouse.Endless = true;
            var (jet, drill, oven, disc) = GlassTrial.Build(g);
            g.simSpeed = 1;
            g.rig.LookAt(new Vector3(9, 0.4f, 5.6f), 13, 0, 52);
            yield return Until(() => drill.Core.Processed > 1 && disc.Core.Processed > 1, 120);
            yield return Pic("linha");
            g.rig.LookAt(new Vector3(7, 0.5f, 8), 4.4f, 20, 38);
            for (int i = 0; i < 3; i++) yield return Pic("fabrica_jato_" + i, 1);
            g.rig.LookAt(new Vector3(12, 0.5f, 7), 4.4f, -30, 38);
            for (int i = 0; i < 3; i++) yield return Pic("fabrica_broca_" + i, 1);
            g.rig.LookAt(new Vector3(13, 0.5f, 6.5f), 2.6f, 30, 38);
            for (int i = 0; i < 3; i++) yield return Pic("saida_broca_" + i, 0.9f);
            g.rig.LookAt(new Vector3(8, 0.5f, 7.5f), 2.6f, 30, 38);
            g.rig.LookAt(new Vector3(8, 0.5f, 3), 4.6f, 20, 42);
            for (int i = 0; i < 12; i++) yield return Pic("discos_" + i, 1.6f);
            g.rig.LookAt(new Vector3(12, 0.4f, 7), 9, 0, 52);
            yield return Wait(0.6f);
            yield return Click(ScreenOf(new Vector2Int(12, 7)));
            yield return Pic("cartao", 1);
            Check(Says("Vidro"), "o cartão diz Vidro");
        }
    }
}
