using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Factory.Dev;

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>A página dos Tapetes com o rato (-parte filatapetes): os quatro separadores, pôr no chão, e os painéis de uma linha e de um elevador.</summary>
        IEnumerator BeltFileClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 900000);
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            bool On(string id) => Root.Q(id)?.ClassListContains("on") == true;
            g.rig.LookAt(FactoryGrid.World(C(9, 7)), 20);
            yield return Wait(1);
            yield return ClickUi("bar-machines");
            yield return Wait(0.3f);
            var size = Root.Q("file-cards")[0].worldBound.size;
            yield return ClickUi("bar-machines");
            yield return ClickUi("bar-belts");
            yield return Wait(1.2f);
            Shot("tapetes");
            yield return Wait(0.2f);
            Check(g.build.Mode == BuildMode.Belt && Enumerable.Range(0, 7).All(i => Seen(Root.Q("belt-" + i))) && (Root.Q("belt-0").worldBound.size - size).magnitude < 1, $"os sete tipos, com cartões do tamanho dos das máquinas ({Root.Q("belt-0").worldBound.size}, {size})");
            bool Whole(string row) => Root.Q(row).Query<Label>().ToList().All(l => l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x <= l.contentRect.width + 1);
            string[] first = { "belt-0", "corner-0", "cross-hop", "lift-0" };
            for (int t = 0; t < 4; t++)
            {
                yield return ClickUi("belt-tab-" + t);
                yield return Wait(1);
                Check(Seen(Root.Q(first[t])) && Whole("belt-cards"), $"separador {t}: os nomes cabem nos cartões");
                Shot("separador_" + t);
                yield return Wait(0.2f);
            }
            yield return ClickUi("lift-2");
            yield return Wait(0.8f);
            yield return ClickUi("liftway-1");
            Check(g.build.Mode == BuildMode.Lift && g.build.Lifting == LiftKind.Espiral && g.build.LiftDown && On("liftway-1"), "a espiral fica na mão, a descer");
            Shot("espiral");
            yield return Wait(0.2f);
            g.build.LiftDown = false;
            yield return ClickUi("belt-4");
            yield return ClickUi("belt-level-2");
            yield return ClickUi("belt-new-wide-1");
            yield return Wait(0.8f);
            Check(g.build.Kind == ConveyorKind.Laminas && g.build.BeltLevel == 2 && g.build.BeltWide == 2 && On("belt-4") && On("belt-level-2"), "tipo, velocidade e largura escolhem-se sem fechar a fila");
            Shot("laminas");
            yield return Wait(0.2f);
            yield return ClickUi("belt-put");
            yield return Wait(0.3f);
            Check(!Seen(Root.Q("strip")) && g.build.Mode == BuildMode.Belt && Seen(Root.Q("belt-keys")), "Pôr no chão fecha a fila, deixa o tapete na mão e mostra as teclas");
            yield return MoveTo(ScreenOf(C(4, 7)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(12, 7)), 12);
            yield return Wait(0.3f);
            Shot("a_por");
            yield return Wait(0.2f);
            yield return Press(false);
            yield return Wait(0.3f);
            Check(g.grid[C(8, 7)] is Belt { kind: ConveyorKind.Laminas, level: 2, Wide: 2 }, "e põe-se a arrastar");
            keys ??= InputSystem.AddDevice<Keyboard>();
            yield return Tap(Key.Digit2);
            yield return Wait(0.4f);
            Check(Seen(Root.Q("belt-0")) && g.build.Mode == BuildMode.Belt, "a tecla 2 volta a abrir a fila, sem largar");
            yield return Tap(Key.Digit2);
            yield return Wait(0.3f);
            Check(!Seen(Root.Q("strip")) && g.build.Mode == BuildMode.Select, "e outra vez larga");
            (g.build.Kind, g.build.BeltLevel, g.build.BeltWide) = (default, 0, 1);

            // Uma linha.
            foreach (var b in g.grid.entities.OfType<Belt>()) b.wear = 0.44f;
            yield return Click(ScreenOf(C(8, 7), BeltPath.Top));
            yield return Wait(1);
            Check(Seen(Root.Q("belt-pace")) && Seen(Root.Q("card-delete")) && !Seen(Root.Q("strip")), "um clique numa linha abre o painel, com os losangos à volta");
            Check(!Root.Q("bulk").Query<Label>().ToList().Any(l => Seen(l) && l.text.Contains("%")), "sem percentagens");
            Shot("linha");
            yield return Wait(0.2f);
            yield return ClickUi("belt-one");
            yield return Wait(0.3f);
            Check(g.build.Selected.Count <= 2 && On("belt-one"), "Só este");
            yield return ClickUi("belt-whole");
            yield return Wait(0.3f);
            yield return ClickUi("belt-tough-1");
            yield return Wait(0.3f);
            Check(g.grid[C(8, 7)] is Belt { resist: 1 } && On("belt-tough-1"), "a resistência sobe");
            yield return ClickUi("belt-care");
            yield return Wait(0.4f);
            Check(g.grid[C(8, 7)] is Belt { wear: < 0.01f } && !Root.Q("belt-care").enabledSelf, "a manutenção põe-no como novo");
            yield return ClickUi("belt-kinds");
            yield return Wait(1);
            Shot("mudar_tipo");
            yield return Wait(0.2f);
            yield return ClickUi("group-kind-6");
            yield return Wait(0.4f);
            Check(g.grid[C(8, 7)] is Belt { kind: ConveyorKind.Modular } && On("group-kind-6"), "o tipo da linha muda");
            yield return ClickUi("group-corner-2");
            yield return Wait(1);
            Check(g.grid[C(8, 7)] is Belt { corner: CornerKind.Prato }, "e o canto também");
            Shot("mudar_canto");
            yield return Wait(0.2f);
            yield return ClickUi("change-done");
            Check(!Seen(Root.Q("strip")) && Seen(Root.Q("belt-pace")), "Pronto fecha a fila e deixa o painel");
            var root = Root.Q("bulk").worldBound;
            Check(root.yMax < Root.Q("bar-machines").worldBound.yMin, "o painel não tapa a barra");
            yield return ClickUi("bulk-drop");
            yield return Wait(0.3f);
            Shot("largado");
            Check(g.build.Selected.Count == 0 && !Seen(Root.Q("bulk")), $"o X larga a linha ({g.build.Selected.Count}, {Root.Q("bulk").resolvedStyle.display}, {g.hud.Shown})");
        }
    }
}
