using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>As estantes que nunca acabam: -ensaio-jogo -parte semfim [-gravacao cópia de um fabrica.json].</summary>
    public sealed partial class GameCheck
    {
        IEnumerator EndlessShelves()
        {
            List<Shelf> Given() => G.warehouse.shelves.FindAll(s => s.endless);
            G.BuildExample();
            Check(Given().Count == 0, "nos outros ensaios não aparecem");
            G.GiveShelves();
            Check(Given().Count == 5 && Given().Select(s => s.kind.substance).Distinct().Count() == 5, $"há uma por material ({Given().Count})");
            Check(Given().TrueForAll(s => s.cells.TrueForAll(FactoryGrid.InStore)), "ficam na zona das estantes");
            int money = G.Money;

            // Cada material, em formas diferentes, muito para lá do que cabe numa estante.
            foreach (var k in new[] { new RawKind(RawForm.Varão, Substance.Madeira), new RawKind(RawForm.Tábua, Substance.Ferro), new RawKind(RawForm.Rolo, Substance.Alumínio), new RawKind(RawForm.Chapa, Substance.Vidro), RawKind.Sand })
            {
                G.SetRaw(k, G.dock);
                int fed = G.warehouse.Fed;
                yield return Run(240, () => G.warehouse.Fed >= fed + 3 && G.dock.Stock().ContainsKey(k));
                Check(G.warehouse.Fed >= fed + 3 && G.dock.Stock().ContainsKey(k), $"a empilhadora leva {RawLoad.Name(k)} ({G.warehouse.Fed - fed} cargas)");
            }
            G.SetRaw(RawForm.Cubo, G.dock);
            int was = G.warehouse.Fed;
            yield return Run(500, () => G.warehouse.Fed >= was + 8);
            Check(G.warehouse.Fed >= was + 8, $"oito cargas seguidas do mesmo, e não acaba ({G.warehouse.Fed - was})");
            yield return Run(8);
            Check(Given().TrueForAll(s => s.Count >= 2 * Warehouse.LoadSize), "e voltam a encher-se");

            // O que se encomenda também se arruma lá.
            G.warehouse.Order(new RawKind(RawForm.Barra, Substance.Ferro), 12);
            yield return Run(300, () => G.warehouse.yard.Spare == Yard.Bays && G.warehouse.trucks.TrueForAll(f => f.Load == null));
            Check(G.warehouse.Outside(new RawKind(RawForm.Barra, Substance.Ferro)) == 0, "uma encomenda não fica presa no pátio");

            // Mudar de sítio, guardar e apagar.
            G.Save(true);
            yield return Crash();
            Check(Given().Count == 5 && G.gifts != 0, "voltam ao abrir o jogo");
            G.GiveShelves();
            Check(Given().Count == 5, "e não vêm outra vez");
            G.RemoveEntity(Given()[0]);
            G.GiveShelves();
            Check(Given().Count == 4, "a que se apaga não volta");

            // Numa fábrica a sério, com as estantes que ela já tem.
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-gravacao");
            if (at < 0) yield break;
            G.Save(true);
            File.Copy(args[at + 1], Path.Combine(Game.saveFolder, "fabrica.json"), true);
            yield return Crash();
            int had = G.warehouse.shelves.Count;
            G.GiveShelves();
            Check(Given().Count == 5 && G.warehouse.shelves.Count == had + 5, $"cabem as cinco ao lado das {had} que já lá estavam ({Given().Count}): {string.Join(" | ", Given().Select(s => s.kind.substance + " " + s.origin))}");
            was = G.warehouse.Fed;
            yield return Run(200, () => G.warehouse.Fed > was + 2);
            Check(G.warehouse.Fed > was + 2, $"e as entradas dela recebem material ({G.warehouse.Fed - was} cargas)");
        }
    }
}
