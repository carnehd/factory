using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Comprar as máquinas de arrefecer e de reciclar pela Oficina e pela fábrica (-parte vidrocompra), e vê-las a trabalhar (-parte vidrofrio).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator ColdShop()
        {
            var g = Game.I;
            var w = g.workshop;
            g.simSpeed = 0;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            bool Says(string what) => Root.Query<Label>().ToList().Any(l => Seen(l) && l.text != null && l.text.Contains(what));
            yield return NewDesign();
            yield return Wait(0.6f);
            yield return ClickUi("ws-material-Vidro");
            yield return Wait(0.4f);
            yield return Unfold("buy-Arrefecer");
            Check(Seen(Root.Q("buy-Arrefecer")) && Seen(Root.Q("buy-Reciclar")) && Root.Q("closed-Arrefecer") == null, "no vidro, as duas estão sem cadeado");
            Shot("frio_barra");
            yield return Wait(0.3f);
            yield return ClickUi("ws-material-Ferro");
            yield return Wait(0.3f);
            yield return Unfold("closed-Reciclar");
            Check(Seen(Root.Q("closed-Reciclar")) && Root.Q("buy-Reciclar") == null, "no ferro, Reciclar continua com cadeado");
            yield return ClickUi("ws-material-Vidro");
            yield return Wait(0.3f);
            yield return ClickUi("tool-Rotador");
            yield return Wait(0.3f);
            yield return ClickUi("buy-Arrefecer");
            yield return Wait(0.3f);
            Check(w.IsOpen, "com um desenho a meio, o primeiro clique só avisa");
            yield return ClickUi("buy-Arrefecer");
            yield return Wait(0.8f);
            Check(!w.IsOpen && g.build.Mode == BuildMode.Plant && g.build.PlantInHand == PlantKind.Arrefecer, "o segundo leva à fábrica com ela na mão");
            g.rig.LookAt(new Vector3(8, 0.4f, 6), 9, 0, 52);
            yield return Wait(0.4f);
            yield return MoveTo(ScreenOf(new Vector2Int(7, 6)));
            yield return Wait(0.5f);
            Shot("frio_mao");
            yield return Wait(0.2f);
            int had = g.Money;
            yield return Click(ScreenOf(new Vector2Int(7, 6)));
            yield return Wait(0.4f);
            Check(g.grid.entities.OfType<GlassPlant>().Count() == 1 && had - g.Money == 250, $"um clique põe-na, por {had - g.Money} €");
            g.build.Drop();
            yield return ClickUi("bar-machines");
            yield return Wait(1.2f);
            g.hud.Reach("machine-cooler");
            yield return Wait(0.2f);
            Check(Seen(Root.Q("machine-cooler")) && Seen(Root.Q("machine-crusher")), "estão também no menu das máquinas");
            Shot("frio_lista");
            yield return Wait(0.3f);
            yield return ClickUi("machine-crusher");
            yield return Wait(0.3f);
            yield return MoveTo(ScreenOf(new Vector2Int(7, 4)));
            yield return Click(ScreenOf(new Vector2Int(7, 4)));
            yield return Wait(0.4f);
            g.build.SetMode(BuildMode.Select);
            var crusher = g.grid.entities.OfType<GlassPlant>().FirstOrDefault(p => !p.Cools);
            Check(crusher != null, "a de reciclar também se põe");
            g.hud.ShowCard(crusher);
            yield return Wait(0.6f);
            Check(Says("Reciclar vidro") && Says("À espera de vidro"), "e o cartão dela diz o estado");
            Shot("frio_cartao");
            yield return Wait(0.3f);
        }

        IEnumerator ColdLine()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            bool Says(string what) => Root.Query<Label>().ToList().Any(l => Seen(l) && l.text != null && l.text.Contains(what));
            IEnumerator Pic(string name, float wait) { yield return Wait(wait); Shot("frio_" + name); yield return Wait(0.15f); }
            g.ResizeWarehouse(26, 14);
            var (cooler, crusher, cold, air) = ColdTrial.Build(g);
            g.warehouse.Store(RawKind.Sand, 24);
            g.simSpeed = 1;
            g.rig.LookAt(new Vector3(10.5f, 0.4f, 6), 13, 0, 52);
            yield return Until(() => cooler.Busy && air.Cooling > 0, 60);
            yield return Pic("linha", 1);
            g.hud.ShowCard(air);
            yield return Until(() => air.Cooling > 3, 60);
            yield return Wait(0.5f);
            Check(Says("O vidro ainda está quente"), "o cartão do jato diz que o vidro está quente e quanto falta");
            yield return Pic("espera", 0.1f);
            g.hud.ShowCard(null);
            g.rig.LookAt(new Vector3(7.5f, 0.8f, 7), 3.2f, 0, 30);
            yield return Until(() => cooler.Busy, 60);
            for (int i = 0; i < 5; i++) yield return Pic("tunel_" + i, 0.8f);
            g.rig.LookAt(new Vector3(8.4f, 1.15f, 7), 1.6f, 0, 12);
            yield return Until(() => cooler.Busy, 60);
            yield return Pic("tunel_ecra_a", 1.5f);
            yield return Pic("tunel_ecra_b", 3);
            g.rig.LookAt(new Vector3(16.5f, 0.8f, 9), 3.2f, 0, 30);
            yield return Until(() => crusher.Busy, 90);
            for (int i = 0; i < 6; i++) yield return Pic("moer_" + i, 0.35f);
            // Enche-a para se ver a caixa e a empilhadora.
            var oven = g.library.items.Find(b => b.IsFurnace);
            for (int i = 0; i < 12; i++)
            {
                yield return Until(() => crusher.CanEnter(crusher.cell, 1), 20);
                var p = new PartItem(Processor.Apply(PartShape.Raw(RawKind.Sand), oven.steps[0]).main, g.world);
                crusher.Reserve(p, crusher.cell);
                crusher.Enter(p, crusher.cell, 1, 0);
                if (i == 4) g.simSpeed = 4;
            }
            g.rig.LookAt(new Vector3(18, 0.6f, 9), 5, 0, 40);
            yield return Until(() => crusher.Ready, 40);
            g.simSpeed = 1;
            yield return Pic("caixa", 0.3f);
            yield return Until(() => !crusher.Ready, 60);
            yield return Pic("empilhadora", 0.3f);
            Check(!crusher.Ready, "a empilhadora leva a caixa de areia");
        }
    }
}
