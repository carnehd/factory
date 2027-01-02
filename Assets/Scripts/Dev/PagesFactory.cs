using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>A lista da Fábrica e a faixa do que está escolhido (-parte menus4).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator PagesFactory()
        {
            var g = Game.I;
            g.simSpeed = 0;
            Dev.GameCheck.SetMoney(60000);
            g.build.SetMode(BuildMode.Select);
            var cut = new MachineBlueprint { id = "ensaio-lista", name = "Corte ao meio", steps = { new ToolStep { type = ToolType.Lamina } } };
            g.library.Save(cut);
            foreach (int x in new[] { 9, 12, 15 }) g.PlaceMachine(cut, C(x, 11), 1);
            foreach (var worn in g.grid.entities.OfType<Machine>().Where(m => m.bp == cut).Take(2)) worn.wear[0] = 0.95f;
            yield return Wait(1);
            yield return Drawer(0);
            yield return Wait(0.6f);
            Check(Seen(Root.Q("drawer")) && Seen(Root.Q("problem-0")), "os problemas aparecem na lista");
            Shot("fabrica_problemas");
            yield return Wait(0.3f);
            yield return ClickUi("problem-0");
            yield return Wait(1);
            Check(Seen(Root.Q("band-state")), "a faixa mostra o que se escolheu");
            Shot("fabrica_problema");
            yield return Wait(0.3f);
            yield return Drawer(1);
            yield return Wait(0.6f);
            Shot("fabrica_maquinas");
            yield return Wait(0.3f);
            var tile = Root.Q("drawer").Query<VisualElement>().ToList().FirstOrDefault(e => e.name != null && e.name.StartsWith("placed-machine-") && e.Query<Label>().ToList().Any(l => l.text == "×3"));
            Check(tile != null, "as três iguais juntam-se num cartão");
            if (tile != null) yield return ClickUi(tile.name);
            yield return Wait(1);
            Check(Seen(Root.Q("band-next")), "a faixa tem setas para as outras iguais");
            Shot("fabrica_iguais");
            yield return Wait(0.3f);
            var first = g.hud.Shown;
            yield return ClickUi("band-next");
            yield return Wait(1);
            Check(g.hud.Shown is Machine && g.hud.Shown != first, "a seta passa à máquina seguinte");
            yield return Drawer(2);
            yield return Wait(0.4f);
            yield return ClickUi("belt-line-0");
            yield return Wait(1);
            Shot("fabrica_tapetes");
            yield return Wait(0.3f);
            yield return Drawer(3);
            yield return Wait(0.4f);
            yield return ClickUi("placed-shelf-0");
            yield return Wait(1);
            Shot("fabrica_armazem");
            yield return Wait(0.3f);
            yield return Drawer(4);
            yield return Wait(0.5f);
            Shot("fabrica_zonas");
            yield return Wait(0.3f);
            yield return Drawer(3);
            yield return ClickUi("placed-truck-0");
            yield return Wait(0.8f);
            yield return ClickUi("band-open");
            yield return Wait(0.5f);
            Check(!g.hud.DrawerOpen && g.hud.ShownTruck != null, "Abrir fecha a lista e deixa a empilhadora escolhida");
            yield return Drawer(1);
            yield return ClickUi("drawer-close");
            yield return Wait(0.3f);
            Check(!g.hud.DrawerOpen && !Seen(Root.Q("band")), "o X fecha a lista e a faixa");
        }
    }
}
