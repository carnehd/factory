using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Remover um andar com o rato: pelo caixote ao lado dos níveis e pelo botão do Espaço.</summary>
    public sealed partial class AutoTest
    {
        IEnumerator DropClicks()
        {
            var g = Game.I;
            g.simSpeed = 0;
            Dev.GameCheck.SetMoney(1000000);
            foreach (int levels in new[] { 4, 5 })
            {
                g.SetLevels(levels);
                g.ShowLevel(levels - 1);
                yield return Wait(0.4f);
                Rect less = Root.Q("level-less").worldBound, rate = Root.Q("fps").worldBound, box = Root.Q("fps").parent.worldBound, menu = Root.Q("menu-open").worldBound;
                Check(less.xMax <= rate.xMin + 1 && rate.xMax <= box.xMax + 1 && box.xMax <= menu.xMin + 1, $"com {levels} andares os botões cabem ({less.xMax:0}, {rate.xMin:0} a {rate.xMax:0}, caixa até {box.xMax:0}, menu em {menu.xMin:0})");
                Shot("andares_" + levels);
                yield return Wait(0.3f);
            }
            g.SetLevels(3);
            g.ShowLevel(0);
            yield return Wait(0.4f);
            Check(!Seen(Root.Q("level-less")), "no rés do chão não há nada para remover");
            yield return ClickUi("level-2");
            yield return Wait(0.3f);
            Check(Seen(Root.Q("level-less")), "num andar de cima aparece o caixote ao lado dos níveis");
            Shot("caixote");
            yield return Wait(0.3f);

            // O do meio não sai enquanto tiver outro por cima.
            yield return ClickUi("level-less");
            yield return Wait(0.4f);
            string say = Root.Q<Label>(className: "space-count").text;
            Check(g.build.ZoneReady && say.Contains("andar por cima") && !Root.Q<Button>("space-pay").enabledSelf && FactoryGrid.Levels == 3, $"com outro andar por cima diz porquê ({say})");
            Shot("do_meio");
            yield return Wait(0.3f);

            // O de cima, com um tapete lá, também não.
            yield return ClickUi("level-3");
            var at = FactoryGrid.On(2, C(5, 5));
            g.PlaceBelts(new[] { at, FactoryGrid.On(2, C(6, 5)), FactoryGrid.On(2, C(7, 5)) }, true);
            yield return ClickUi("space-drop-level");
            yield return Wait(0.4f);
            say = Root.Q<Label>(className: "space-count").text;
            Check(say.Contains("Há coisas em cima") && !Root.Q<Button>("space-pay").enabledSelf, $"com coisas lá também diz porquê ({say})");
            Shot("com_coisas");
            yield return Wait(0.3f);
            foreach (var e in g.grid.entities.Where(e => FactoryGrid.Level(e.cells[0]) == 2).ToArray()) g.RemoveEntity(e);

            // Vazio: Cancelar deixa tudo, Tirar remove-o.
            yield return ClickUi("space-drop-level");
            yield return Wait(0.3f);
            yield return ClickUi("space-cancel");
            yield return Wait(0.2f);
            Check(FactoryGrid.Levels == 3 && !g.build.ZoneReady, "Cancelar deixa o andar");
            yield return ClickUi("level-less");
            yield return Wait(0.4f);
            int money = g.Money;
            Check(Root.Q<Button>("space-pay").enabledSelf && FactoryGrid.Levels == 3, "vazio, espera pela confirmação");
            Shot("vazio");
            yield return Wait(0.3f);
            yield return ClickUi("space-pay");
            yield return Wait(0.4f);
            Check(FactoryGrid.Levels == 2 && g.ViewLevel == 1 && g.build.Mode == BuildMode.Select && g.Money == money, "Tirar remove o andar e mostra o de baixo, sem mexer no dinheiro");
            Shot("removido");
            yield return Wait(0.3f);
            yield return ClickUi("level-less");
            yield return Wait(0.3f);
            yield return ClickUi("space-pay");
            yield return Wait(0.4f);
            Check(FactoryGrid.Levels == 1 && g.ViewLevel == 0 && !Seen(Root.Q("level-less")) && !Seen(Root.Q("level-2")), "e o outro também, até ficar só o rés do chão");

            // Volta a comprar-se como antes.
            yield return ClickUi("level-more");
            yield return Wait(0.3f);
            Check(g.build.Mode == BuildMode.Space && g.build.SpaceLevel == 1 && !g.build.SpaceBack && !Seen(Root.Q("space-drop-level")), "e o + volta a comprar um andar");
        }
    }
}
