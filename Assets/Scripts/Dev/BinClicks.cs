using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Pôr, ver e apagar o lixo com o rato (-parte lixo).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator BinClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 50000);
            g.simSpeed = 0;
            g.rig.LookAt(new Vector3(12, 0.4f, 7f), 8, 0, 48);
            yield return Wait(1);
            g.build.SetMode(BuildMode.Belt);
            yield return DragCells(C(9, 7), C(11, 7));
            g.build.SetMode(BuildMode.Select);
            yield return ClickUi("bar-machines");
            yield return Wait(0.4f);
            g.hud.Reach("machine-bin");
            yield return Wait(0.2f);
            var tile = Root.Q("machine-bin");
            Check(Seen(tile) && tile.Query<Label>().ToList().Any(l => l.text == "Lixo"), "o Lixo está no menu das máquinas");
            Shot("lixo_menu");
            yield return Wait(0.3f);
            yield return ClickUi("machine-bin");
            yield return Wait(0.3f);
            Check(g.build.Mode == BuildMode.Bin && g.build.Price == Balance.BinPrice, "e fica na mão, com o preço");
            yield return MoveTo(ScreenOf(C(12, 7)));
            yield return Wait(0.3f);
            Shot("lixo_na_mao");
            yield return Wait(0.3f);
            yield return Click(ScreenOf(C(12, 7)));
            yield return Wait(0.3f);
            var bin = g.grid[C(12, 7)] as Factory.Bin;
            Check(bin != null && ((Belt)g.grid[C(11, 7)]).HasOut(1), "um clique põe-no à frente do tapete, já ligado");
            g.build.SetMode(BuildMode.Select);
            var item = new PartItem(PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira)), g.world);
            var belt = (Belt)g.grid[C(11, 7)];
            belt.Reserve(item, belt.cell);
            belt.Enter(item, belt.cell, 1, 0);
            yield return Wait(0.3f);
            Shot("lixo_1");
            g.simSpeed = 1;
            yield return Until(() => bin.Busy, 10);
            for (int i = 0; i < 5; i++) { yield return Wait(0.17f); Shot("lixo_come"); }
            yield return Until(() => !bin.Busy, 10);
            yield return Wait(1);
            g.simSpeed = 0;
            Check(bin.Gone == 1 && !item.t, "a peça entra e desaparece");
            yield return Click(ScreenOf(C(12, 7), 0.35f));
            yield return Wait(0.5f);
            Check(g.hud.Shown == bin && Seen(Root.Q("card-move")) && Seen(Root.Q("card-power")) && Seen(Root.Q("card-delete")), "clicar nele mostra Mover, Desligar e Apagar");
            Shot("lixo_botoes");
            yield return Wait(0.3f);
            yield return Drawer(1);
            yield return ClickUi("placed-bin-0");
            yield return Wait(0.6f);
            var sheet = Root.Q("drawer").Q(className: "sheet");
            Check(sheet != null && sheet.Query<Label>().ToList().Any(l => l.text == "1") && sheet.Query<Label>().ToList().Any(l => l.text == "peças fora"), "na Fábrica vê-se quantas peças deitou fora");
            Shot("lixo_fabrica");
            yield return Wait(0.3f);
            g.hud.ToggleFactory();
            yield return Wait(0.3f);
            yield return ClickUi("card-move");
            yield return Click(ScreenOf(C(12, 9)));
            yield return Wait(0.3f);
            bin = g.grid[C(12, 9)] as Factory.Bin;
            Check(bin != null && g.grid[C(12, 7)] == null && bin.Gone == 1, "Mover leva-o para outro sítio");
            g.build.SetMode(BuildMode.Select);
            g.hud.ShowCard(bin);
            yield return Wait(0.4f);
            int money = g.Money;
            yield return ClickUi("card-delete");
            yield return Wait(0.3f);
            Check(g.grid[C(12, 9)] == null && g.Money == money + Balance.BinPrice, "Apagar tira-o e devolve o dinheiro");
        }
    }
}
