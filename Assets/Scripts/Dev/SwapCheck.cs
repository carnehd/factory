using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Factory.Dev;

namespace Factory.Dev
{
    /// <summary>Uma máquina no lugar de um tapete (-parte substituir).</summary>
    public sealed partial class GameCheck
    {
        IEnumerator SwapRules()
        {
            var bp = G.library.items[0];
            var size = new RackSize(200, 100, 200);
            var all = new (string name, int price, Func<Vector2Int, int, Entity> put)[]
            {
                ("máquina", bp.Cost, (c, r) => G.PlaceMachine(bp, c, r)),
                ("mesa", Balance.TurnerPrice, (c, r) => G.PlaceTurner(2, c, r)),
                ("inspeção", Balance.InspectorPrice, (c, r) => G.PlaceInspector(c, r)),
                ("arrefecer", GlassPlant.Price(PlantKind.Arrefecer), (c, r) => G.PlacePlant(PlantKind.Arrefecer, c, r)),
                ("controlo", -1, (c, r) => G.PlaceChecker(c, r)),
                ("separador", Balance.SorterPrice, (c, r) => G.PlaceSorter(c, r)),
                ("pulmão", BufferRack.Price(size), (c, r) => G.PlaceRack(size, c, r)),
                ("lixo", Balance.BinPrice, (c, r) => G.PlaceBin(c, r)),
                ("bomba", Balance.PumpPrice, (c, r) => G.PlacePump(0, c, r)),
                ("depósito", Vat.Price(VatKind.Depósito), (c, r) => G.PlaceVat(VatKind.Depósito, c, r)),
            };
            var at = C(13, 13);
            Clean();
            G.ResizeWarehouse(27, 27);
            foreach (var (name, price, put) in all)
            {
                string bad = "";
                for (int rot = 0; rot < 4; rot++)
                {
                    Clean();
                    SetMoney(100000);
                    var f = Dir.Cell(rot);
                    G.PlaceBelts(Way(at - f * 5, at + f * 5));
                    Load(slope, at, rot);
                    int items = G.world.GetComponentsInChildren<Transform>().Length, cash = G.Money, belts = G.grid.entities.Count(e => e is Belt), cost = price < 0 ? G.CheckerPrice : price;
                    var e = put(at, rot);
                    if (e == null) { bad += $"{rot}: não coube; "; continue; }
                    int gone = belts - G.grid.entities.Count(x => x is Belt), back = gone * Balance.BeltPrice(ConveyorKind.Atual);
                    if (gone != e.cells.Count(c => Vector2Int.Distance(c, at) < 5.5f && (c.x == at.x && rot % 2 == 0 || c.y == at.y && rot % 2 == 1))) bad += $"{rot}: saíram {gone} tapetes; ";
                    if (G.Money != cash - cost + back) bad += $"{rot}: {G.Money - cash} € em vez de {back - cost}; ";
                    if (e.cells.Any(c => G.grid[c] != e)) bad += $"{rot}: a grelha não bate certo; ";
                    bool takes = !(e is Pump or Vat);
                    var feed = Enumerable.Range(1, 5).Select(i => G.grid[at - f * i]).OfType<Belt>().First();
                    if (feed.HasOut(rot) != takes) bad += $"{rot}: o tapete de trás {(takes ? "não liga" : "ficou ligado")}; ";
                }
                Check(bad == "", $"{name} em cima de um tapete fica no lugar dele, nos quatro sentidos. {bad}");
                yield return null;
            }

            // A linha continua a trabalhar, com a mesa e com a máquina a meio.
            Clean();
            SetMoney(100000);
            G.PlaceBelts(Way(C(5, 5), C(12, 5)));
            G.PlaceBin(C(13, 5), 0);
            var bin = (Bin)G.grid[C(13, 5)];
            G.PlaceTurner(2, C(9, 5), 1);
            Load(slope, C(5, 5), 1);
            for (int k = 0; k < 30 && bin.Gone == 0; k++) yield return Run(1);
            Check(bin.Gone == 1, "a peça atravessa a mesa posta a meio da linha");
            var m = G.PlaceMachine(bp, C(9, 5), 1);
            Check(m == null && G.grid[C(9, 5)] is Turner, "por cima de outra máquina continua a não caber");

            // De lado: o tapete que vinha deixa de virar para ela.
            Clean();
            G.PlaceBelts(Way(C(5, 5), C(12, 5)));
            G.PlaceTurner(1, C(9, 5), 0);
            Check(!((Belt)G.grid[C(8, 5)]).HasOut(1) && G.grid[C(10, 5)] is Belt, "virada para outro lado, o tapete de trás acaba ali");

            // Mudar de sítio para cima de um tapete: é de graça, e o do tapete volta.
            Clean();
            G.PlaceBelts(Way(C(5, 5), C(12, 5)));
            var t = G.PlaceTurner(1, C(5, 9), 1);
            int had = G.Money, built = G.accounts.Today.built;
            Check(G.CanMove(t, C(9, 5), 1) && G.Move(t, C(9, 5), 1) is Turner && G.Money == had + Balance.BeltPrice(ConveyorKind.Atual) && G.accounts.Today.built == built - Balance.BeltPrice(ConveyorKind.Atual), $"muda-se para cima de um tapete ({G.Money - had} €)");
            var mm = G.PlaceMachine(bp, C(5, 9), 1);
            Check(mm != null && G.Move(mm, C(7, 5), 1) is Machine && G.grid[C(7, 5)] is Machine, "e uma máquina também");

            // Tapete largo: sai a fila toda.
            Clean();
            var wide = Way(C(5, 5), C(12, 5));
            G.PlaceBelts(wide);
            G.WidenBelts(wide.Select(c => (Belt)G.grid[c]).ToList(), 2, 1);
            int cells = G.grid.entities.Count(e => e is Belt);
            var over = G.PlaceTurner(1, C(9, 5), 1);
            Check(over != null && cells == 16 && (G.grid.entities.Count(e => e is Belt) == cells - 2), $"num tapete largo sai a fila toda ({cells}, {G.grid.entities.Count(e => e is Belt)})");

            // Onde continua a não caber: tapete alto, por baixo dele, uma subida, e debaixo da ponte.
            Clean();
            G.PlaceBelts(Way(C(5, 5), C(12, 5)));
            G.PlaceBelts(Enumerable.Range(3, 5).Select(z => FactoryGrid.Up(C(9, z), 1)).ToList());
            int before = G.grid.entities.Count;
            Check(G.grid[FactoryGrid.Up(C(9, 5), 1)] is Belt && G.PlaceTurner(1, C(9, 5), 1) == null && G.PlaceMachine(bp, C(9, 5), 1) == null && G.grid.entities.Count == before, "por baixo de um tapete alto não cabe, e nada sai");
            var x = HopLine(C(16, 16), 0, 1);
            before = G.grid.entities.Count;
            Check(x != null && G.PlaceTurner(1, C(16, 16), 1) == null && G.PlaceBin(C(16, 15), 0) == null && G.grid.entities.Count == before, "no mini elevador e por baixo dele também não");

            // Sem dinheiro que chegue, nada muda.
            Clean();
            G.PlaceBelts(Way(C(5, 5), C(12, 5)));
            before = G.grid.entities.Count;
            SetMoney(1);
            Check(G.PlaceTurner(1, C(9, 5), 1) == null && G.grid.entities.Count == before && G.Money == 1, "sem dinheiro, o tapete fica");
            SetMoney(Balance.TurnerPrice - Balance.BeltPrice(ConveyorKind.Atual));
            Check(G.PlaceTurner(1, C(9, 5), 1) != null && G.Money == 0, "e o dinheiro do tapete conta para pagar a máquina");
            Clean();
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>O mesmo com o rato (-parte substituir).</summary>
        IEnumerator SwapClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            g.PlaceBelts(Enumerable.Range(2, 11).Select(i => C(i, 7)).ToList());
            g.RefreshBelts();
            g.rig.LookAt(new Vector3(7, 0.5f, 7), 10, 20, 45);
            yield return Wait(0.6f);
            g.build.SetMode(BuildMode.Machine, g.library.items[0]);
            while (g.build.Rotation != 1) g.build.Turn();
            yield return MoveTo(ScreenOf(C(7, 7)));
            yield return Wait(0.3f);
            string tip = string.Join(" ", Root.Q(className: "cursor-tip").Query<Label>().ToList().ConvertAll(l => l.text));
            Check(g.build.Replaces == 1 && tip.Contains("Substitui o tapete"), "a máquina na mão, por cima do tapete, diz que o substitui: " + tip);
            Shot("na_mao");
            yield return Wait(0.2f);
            yield return Click(ScreenOf(C(7, 7)));
            yield return Wait(0.4f);
            g.build.SetMode(BuildMode.Select);
            yield return Wait(0.4f);
            Check(g.grid[C(7, 7)] is Machine m && g.grid[C(6, 7)] is Belt b && b.HasOut(1) && g.grid[C(8, 7)] is Belt, "e com um clique fica no lugar dele, ligada à linha");
            Shot("posta");
            yield return Wait(0.2f);
        }
    }
}
