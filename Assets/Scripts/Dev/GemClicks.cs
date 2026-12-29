using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Factory.Dev;

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>Os losangos em tudo o que se escolhe na fábrica (-parte losangos): os nomes cabem, e nenhum tapa outro.</summary>
        IEnumerator GemClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            g.PlaceBelts(Enumerable.Range(2, 11).Select(i => C(i, 7)).ToList());
            g.PlaceBelts(Enumerable.Range(3, 9).Select(i => C(7, i)).ToList());
            g.RefreshBelts();
            g.rig.LookAt(new Vector3(7, 0.5f, 7), 12, 20, 45);
            yield return Wait(0.6f);
            IEnumerator Look(string name, string want)
            {
                yield return Wait(0.5f);
                var ring = Root.Q("ring");
                var all = ring.Query<Gem>().ToList();
                string has = string.Join(" ", all.ConvertAll(b => b.Q<Label>().text));
                var bad = new List<string>();
                foreach (var a in all)
                {
                    var t = a.Q<Label>();
                    // À altura do meio das letras, o losango ainda tem de ser mais largo do que elas.
                    float wide = t.MeasureTextSize(t.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x, room = Gem.Wide - 2 * (Gem.Wide * 0.51f + 11 - Gem.Wide / 2);
                    if (wide > room) bad.Add($"{t.text} não cabe ({wide:0} em {room:0})");
                    foreach (var b in all) if (a != b && Mathf.Abs(a.worldBound.center.x - b.worldBound.center.x) + Mathf.Abs(a.worldBound.center.y - b.worldBound.center.y) < Gem.Wide - 1) bad.Add($"{t.text} toca em {b.Q<Label>().text}");
                    if (a.worldBound.xMin < 0 || a.worldBound.yMin < 0 || a.worldBound.xMax > Root.worldBound.xMax || a.worldBound.yMax > Root.worldBound.yMax) bad.Add(t.text + " fora do ecrã");
                }
                Check(has == want && bad.Count == 0 && ring.Q(className: "round") == null, $"{name}: {has}. {string.Join("; ", bad)}");
                Shot(name);
                yield return Wait(0.2f);
            }
            yield return Click(ScreenOf(C(3, 7)));
            yield return Look("tapete", "Tipo Vender Só este Parar Guardar");
            int belts = g.grid.entities.Count(e => e is Belt), money = g.Money;
            yield return ClickUi("card-power");
            yield return Wait(0.3f);
            Check(g.grid[C(3, 7)].off && Root.Q("card-power").Q<Label>().text == "Arrancar", "Parar para os tapetes, e passa a Arrancar");
            yield return ClickUi("card-power");
            yield return Wait(0.3f);
            Check(!g.grid[C(3, 7)].off, "e arrancam outra vez");
            yield return ClickUi("card-delete");
            yield return Wait(0.3f);
            Check(g.grid.entities.Count(e => e is Belt) == belts && Root.Q("card-delete").Q<Label>().text.EndsWith("?"), "Vender pergunta primeiro: " + Root.Q("card-delete").Q<Label>().text);
            Shot("tapete_vender");
            yield return Wait(0.2f);
            g.build.Drop();
            g.hud.ShowCard(null);
            yield return Wait(0.2f);
            yield return Click(ScreenOf(C(7, 7)));
            yield return Look("cruzamento", "Tipo Ponte Elevador Vender Só este Parar Guardar");
            yield return ClickUi("card-one");
            yield return Wait(0.3f);
            yield return ClickUi("card-delete");
            yield return Wait(0.3f);
            if (Root.Q("card-delete") != null) yield return ClickUi("card-delete");
            yield return Wait(0.3f);
            Check(g.grid.entities.Count(e => e is Belt) == belts - 1 && g.Money > money, $"Só este e Vender tira um, e dá o dinheiro ({g.grid.entities.Count(e => e is Belt)}, {g.Money - money})");
            var hop = g.PlaceCross(CrossKind.Elevador, C(7, 7), 0);
            g.hud.ShowCard(hop);
            yield return Look("mini_elevador", "Altura 1 Vender Parar Mover");
            g.RemoveEntity(hop);
            g.hud.ShowCard(g.warehouse.docks[0]);
            yield return Look("entrada", "Encomendar Parar Mover");
            g.hud.ShowCard(g.grid.entities.Find(e => e is Delivery));
            yield return Look("saida", "Mover");
            var shelf = g.warehouse.shelves.Find(s => !s.endless);
            if (shelf != null) { g.hud.ShowCard(shelf); yield return Look("estante", "Encomendar Mínimo Vender Mover"); }
            foreach (var e in g.grid.entities.Where(e => e is Belt).ToArray()) if (!e.removed) g.RemoveEntity(e);
            var truck = g.warehouse.trucks.FirstOrDefault();
            if (truck != null) { g.hud.ShowTruck(truck); yield return Look("empilhadora", truck.Drivable ? "Conduzir Trajeto Vender" : "Trajeto Vender"); }
            g.hud.ShowTruck(null);
        }
    }
}
