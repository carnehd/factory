using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Pôr, mudar e apagar a mesa giratória com o rato (-parte mesa).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator TurnerClicks()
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
            while (g.build.Rotation != 1) g.build.Turn();
            yield return ClickUi("bar-machines");
            yield return Wait(0.4f);
            g.hud.Reach("machine-turner");
            yield return Wait(0.2f);
            Check(Seen(Root.Q("machine-turner")), "a Mesa giratória está no menu das máquinas");
            Shot("mesa_menu");
            yield return Wait(0.3f);
            yield return ClickUi("machine-turner");
            yield return Wait(0.3f);
            Check(g.build.Mode == BuildMode.Turner && g.build.Price == Balance.TurnerPrice, "e fica na mão, com o preço");
            yield return MoveTo(ScreenOf(C(12, 7)));
            yield return Wait(0.3f);
            Shot("mesa_na_mao");
            yield return Wait(0.3f);
            yield return Click(ScreenOf(C(12, 7)));
            yield return Wait(0.5f);
            var t = g.grid[C(12, 7)] as Turner;
            Check(t != null && ((Belt)g.grid[C(11, 7)]).HasOut(1) && g.hud.Shown == t && Seen(Root.Q("card-turn")), "um clique põe-na ligada ao tapete, já escolhida");
            yield return ClickUi("card-turn");
            yield return Wait(0.4f);
            Check(Seen(Root.Q("turn-1")) && Seen(Root.Q("turn-2")) && Seen(Root.Q("turn-3")) && Root.Q("turn-1").ClassListContains("on"), "Rodar mostra as três voltas");
            Shot("mesa_voltas");
            yield return Wait(0.3f);
            yield return ClickUi("turn-3");
            yield return Wait(0.3f);
            Check(t.Turns == 3 && Root.Q("turn-3").ClassListContains("on"), "e um clique muda-a");
            yield return ClickUi("turn-1");
            yield return Wait(0.3f);
            Check(t.Turns == 1, "e volta a mudar");
            g.hud.ShowCard(null);
            g.build.SetMode(BuildMode.Belt);
            yield return DragCells(C(13, 7), C(15, 7));
            g.build.SetMode(BuildMode.Select);
            var item = new PartItem(PartShape.Raw(new RawKind(RawForm.Tábua, Substance.Madeira)), g.world);
            var belt = (Belt)g.grid[C(11, 7)];
            belt.Reserve(item, belt.cell);
            belt.Enter(item, belt.cell, 1, 0);
            float wide = item.Shape.size.x, deep = item.Shape.size.z;
            g.simSpeed = 1;
            yield return Until(() => t.Busy, 10);
            for (int i = 0; i < 6; i++) { yield return Wait(0.19f); Shot("mesa_roda"); }
            yield return Until(() => !t.Busy, 10);
            yield return Wait(0.5f);
            g.simSpeed = 0;
            yield return Wait(0.2f);
            Shot("mesa_saiu");
            yield return Wait(0.2f);
            Check(t.Made == 1 && Mathf.Abs(item.Shape.size.x - deep) < 0.001f && Mathf.Abs(item.Shape.size.z - wide) < 0.001f, "a tábua entra de uma maneira e sai atravessada");
            yield return Drawer(1);
            yield return ClickUi("placed-turner-0");
            yield return Wait(0.6f);
            var sheet = Root.Q("drawer").Q(className: "sheet");
            Check(sheet != null && sheet.Query<Label>().ToList().Any(l => l.text == Turner.Names[1]), "na Fábrica vê-se quanto roda");
            Shot("mesa_fabrica");
            yield return Wait(0.3f);
            g.hud.ToggleFactory();
            yield return Wait(0.3f);
            yield return ClickUi("card-move");
            yield return Click(ScreenOf(C(12, 9)));
            yield return Wait(0.3f);
            t = g.grid[C(12, 9)] as Turner;
            Check(t != null && t.Made == 1 && t.Turns == 1, "Mover leva-a para outro sítio");
            g.build.SetMode(BuildMode.Select);
            g.hud.ShowCard(t);
            yield return Wait(0.4f);
            int money = g.Money;
            yield return ClickUi("card-delete");
            yield return Wait(0.3f);
            Check(g.grid[C(12, 9)] == null && g.Money == money + Balance.TurnerPrice, "Apagar tira-a e devolve o dinheiro");
        }
    }
}
