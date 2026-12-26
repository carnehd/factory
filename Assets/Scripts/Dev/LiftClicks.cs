using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Pôr, regular, mover e apagar elevadores com o rato, a partir de uma fábrica guardada na pasta do ensaio (-parte elevador); e voltar a
    /// abri-la (-parte elevador2 com os elevadores, -parte elevador3 depois de os apagar todos).
    /// </summary>
    public sealed partial class AutoTest
    {
        IEnumerator LiftClicks()
        {
            var g = Game.I;
            int Lifts() => g.grid.entities.OfType<LiftStation>().Count();
            // O jogo arrancou inteiro: tem dinheiro, FPS e imagens nos botões.
            void Alive(string when)
            {
                var texts = Root.Query<Label>().ToList().Where(l => Seen(l)).Select(l => l.text).ToList();
                Check(texts.Any(t => t.Contains("€") && t.Any(char.IsDigit) && t.Length > 8) && texts.Any(t => t.Contains("FPS") && t.Any(char.IsDigit)), when + ": o dinheiro e os FPS aparecem no ecrã");
            }
            yield return Wait(1.5f);
            Alive("ao abrir");
            Check(g.grid.entities.OfType<Machine>().Count() == 4 && FactoryGrid.Levels == 3, $"a fábrica abriu como ficou: {g.grid.entities.OfType<Machine>().Count()} máquinas, {FactoryGrid.Levels} níveis, {Lifts()} elevadores");
            if (part == "elevador2")
            {
                Check(Lifts() == 5, $"voltaram os {Lifts()} elevadores");
                foreach (var l in g.grid.entities.OfType<LiftStation>().ToList()) g.RemoveEntity(l);
                g.Save(true);
                yield break;
            }
            if (part == "elevador3") { Check(Lifts() == 0, "sem elevadores, abre sem os montar outra vez"); yield break; }
            g.simSpeed = 1;
            g.rig.LookAt(FactoryGrid.World(C(14, 28)), 30, 0, 55);
            yield return Wait(0.3f);
            for (int k = 0; k < 4; k++)
                foreach (int level in k == 0 ? new[] { 0, 1 } : new[] { k % 2 })
                {
                    yield return ClickUi("level-" + (level + 1));
                    if (g.ViewLevel != level) g.ShowLevel(level);
                    g.rig.LookAt(FactoryGrid.World(FactoryGrid.On(level, C(14, 28))), 30, 0, 55);
                    yield return ClickUi("mode-lift");
                    yield return ClickUi("lift-" + k);
                    yield return Wait(0.2f);
                    Check(g.build.Mode == BuildMode.Lift && (int)g.build.Lifting == k, $"escolheu-se: {Lift.Names[k]}");
                    int before = Lifts(), money = g.Money;
                    var cell = FactoryGrid.On(level, k == 0 ? C(5 + level * 7, 26) : k == 1 ? C(19, 26) : k == 2 ? C(5, 29) : C(15, 32));
                    yield return MoveTo(ScreenOf(cell));
                    yield return Wait(0.15f);
                    yield return Click(ScreenOf(cell));
                    yield return Wait(0.2f);
                    int price = Balance.LiftPrice((LiftKind)k, 3);
                    Check(Lifts() == before + 1 && g.grid[cell] is LiftStation, $"{Lift.Names[k]} posto com o rato, no andar {level + 1}");
                    Check(money - g.Money >= price && money - g.Money < price + 30, $"{Lift.Names[k]}: custou {money - g.Money} €, devia ser {price} €");
                    Alive($"depois de pôr {Lift.Names[k]}");
                }
            // Onde já há coisas não se põe, e o jogo continua.
            yield return ClickUi("level-1");
            g.ShowLevel(0);
            g.rig.LookAt(FactoryGrid.World(C(14, 12)), 26, 0, 55);
            int had = Lifts();
            yield return ClickUi("mode-lift");
            yield return Click(ScreenOf(C(7, 10)));
            yield return Wait(0.3f);
            Check(Lifts() == had, "em cima de um tapete não se põe");
            g.build.SetMode(BuildMode.Select);
            // Clicar, regular e apagar.
            g.rig.LookAt(FactoryGrid.World(C(14, 28)), 26, 0, 55);
            yield return Wait(0.2f);
            yield return Click(ScreenOf(C(5, 26), 0.45f));
            yield return Wait(0.3f);
            Shot("elevador_clicado");
            yield return Wait(0.3f);
            log.Add($"      escolhido: {g.hud.Shown?.GetType().Name}, modo {g.build.Mode}, na célula {g.grid[C(5, 26)]?.GetType().Name}");
            yield return ClickUi("card-tune");
            yield return Wait(0.2f);
            yield return ClickUi("lift-level-1");
            Check(g.grid[C(5, 26)] is LiftStation s && s.level == 1, "o nível sobe com o rato");
            yield return ClickUi("card-delete");
            yield return Wait(0.3f);
            if (g.grid[C(5, 26)] != null) { yield return ClickUi("card-delete"); yield return Wait(0.3f); }
            Check(Lifts() == had - 1, "apaga-se com o rato");
            yield return ClickUi("mode-lift");
            yield return ClickUi("lift-0");
            yield return Click(ScreenOf(C(5, 26)));
            yield return Wait(0.2f);
            Check(Lifts() == had, "e volta-se a pôr no mesmo sítio");
            g.build.SetMode(BuildMode.Select);
            Alive("no fim");
            g.Save(true);
            yield return Wait(0.5f);
        }
    }
}
