using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>
        /// A cabine com doze entradas e o depósito que se enche (-parte deposito): com o rato, encher, puxar tubos pelos quatro lados,
        /// pintar até se acabar e voltar a encher. E as fotografias.
        /// </summary>
        IEnumerator PaintClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(500000);
            g.ResizeWarehouse(26, 24);
            var wood = new RawKind(RawForm.Cubo, Substance.Madeira);
            g.PlaceFeeder(wood, 12, C(5, 8), 1);
            g.PlaceBelts(Enumerable.Range(6, 6).Select(x => C(x, 8)).ToList(), true);
            var m = g.PlaceMachine(MachineBlueprint.Booth(0), C(12, 8), 1);
            g.PlaceBelts(Enumerable.Range(14, 4).Select(x => C(x, 8)).ToList(), true);
            g.PlaceBin(C(18, 8), 1);
            g.RefreshBelts();
            g.rig.LookAt(new Vector3(12, 0.8f, 8), 13, 0, 56);
            yield return Wait(1);

            // Pôr o depósito: a faixa abre logo com as cores, e um clique enche-o.
            g.build.StartVat(VatKind.Depósito);
            yield return MoveTo(ScreenOf(C(9, 4)));
            yield return Click(ScreenOf(C(9, 4)));
            yield return Wait(0.5f);
            var tank = g.grid[C(9, 4)] as Vat;
            Check(tank != null && tank.Ink < 0 && Seen(Root.Q("tank-color-1")), "acabado de pôr, o depósito pede a cor");
            Shot("vazio");
            yield return Wait(0.3f);
            int money = g.Money;
            yield return ClickUi("tank-color-1");
            Check(tank.Ink == 1 && tank.Litres == 100 && money - g.Money == 100, $"um clique enche-o de azul ({tank.Litres} litros, {money - g.Money} €)");
            yield return Wait(2.5f);
            Shot("cheio");
            yield return Wait(0.3f);

            // Tubos com o rato, para os quatro lados. O rato escolhe o lado.
            var pumps = new[] { (c: C(16, 4), ink: 0), (c: C(16, 12), ink: 2), (c: C(9, 12), ink: 3) };
            foreach (var (c, ink) in pumps) g.PlacePump(ink, c, 0);
            foreach (var (from, to) in new[] { (C(9, 4), new Vector3(12, 0, 7.75f)), (C(16, 4), new Vector3(13.3f, 0, 8)), (C(16, 12), new Vector3(13, 0, 9.3f)), (C(9, 12), new Vector3(11.7f, 0, 9)) })
            {
                yield return ClickUi("tube-0");
                yield return MoveTo(ScreenOf(from, g.grid[from] is Vat ? 1.2f : 0.6f));
                yield return Press(true);
                yield return MoveTo(At(to + Vector3.up * 1.95f), 14);
                yield return Wait(0.25f);
                Shot("puxar_" + from.x + "_" + FactoryGrid.Z(from));
                yield return Wait(0.2f);
                yield return Press(false);
                yield return null;
            }
            Check(m.Piped == 4, $"quatro tubos puxados com o rato, um por lado ({m.Piped})");
            var sides = Enumerable.Range(0, BoothRoof.Inlets).Where(i => m.Inks[i] != Machine.NoTube).Select(i => i / 3).Distinct().Count();
            Check(sides == 4, $"cada um entrou pelo lado para onde o rato apontava ({sides} lados)");
            g.build.SetMode(BuildMode.Select);
            g.hud.ShowCard(m);
            yield return Wait(3);
            yield return ClickUi("card-colour");
            yield return Wait(0.3f);
            int blue = Enumerable.Range(0, BoothRoof.Inlets).First(i => m.Inks[i] == 1);
            yield return ClickUi("booth-ink-" + blue);
            Check(m.bp.steps[0].color == 1, "a cabine pinta com a do depósito");
            Shot("cores");
            yield return Wait(0.3f);
            g.hud.ShowCard(null);

            // Gasta-se a pintar.
            float before = tank.Litres;
            g.SetSpeed(4);
            yield return Wait(12);
            g.SetSpeed(1);
            Check(tank.Litres < before - 2, $"pintar gasta-o ({before:0.0} → {tank.Litres:0.0} litros)");
            g.rig.LookAt(new Vector3(12.5f, 1.6f, 8.5f), 5.2f, 215, 46);
            yield return Wait(1);
            Shot("teto");
            yield return Wait(0.3f);
            g.rig.LookAt(new Vector3(12.5f, 1.3f, 8.5f), 5.2f, 20, 24);
            yield return Wait(1);
            Shot("lado");
            yield return Wait(0.3f);

            // Os doze tubos.
            g.CutTubes(g.grid.tubes.Values.SelectMany(t => t).ToList());
            foreach (var (c, _) in pumps) g.RemoveEntity(g.grid[c]);
            foreach (var e in g.grid.entities.Where(e => e is Belt || e is Bin || e is Feeder).ToArray()) g.RemoveEntity(e);
            for (int d = 0; d < 4; d++)
            {
                var side = m.cells.Where(c => !m.cells.Contains(c + Dir.Cell(d))).OrderBy(c => c.x + c.y).ToArray();
                for (int n = 0; n < 3; n++)
                {
                    // Um a direito para cada célula do lado, e o terceiro a chegar-se à primeira.
                    Vector2Int cell = side[n == 1 ? 1 : 0], a = side[1] - side[0], o = Dir.Cell(d);
                    var way = n < 2 ? new List<Vector2Int> { cell + o * 3, cell + o * 2, cell + o, cell } : new List<Vector2Int> { cell + o * 2 - a, cell + o * 2, cell + o, cell };
                    var pump = g.PlacePump((d * 3 + n) % 6, way[0], 0);
                    bool laid = g.PlaceTube(way, n == 1 ? TubeKind.Aço : TubeKind.Plástico);
                    if (pump == null || !laid) Debug.Log($"[Ensaio] lado {d}, tubo {n}: bomba {pump != null}, tubo {laid}, {string.Join(" ", way)}, {g.tubes.Refuse(way, TubeKind.Aço)}");
                }
            }
            Check(m.Piped == 12 && g.tubes.Touching().Count == 0, $"doze tubos na mesma cabine ({m.Piped})");
            g.rig.LookAt(new Vector3(12.5f, 1.7f, 8.5f), 6.5f, 205, 58);
            yield return Wait(5);
            Shot("doze");
            yield return Wait(0.3f);
            g.rig.LookAt(new Vector3(12.5f, 1.9f, 8.5f), 3.4f, 150, 40);
            yield return Wait(1);
            Shot("doze_perto");
            yield return Wait(0.3f);

            // Depósitos com níveis diferentes.
            g.CutTubes(g.grid.tubes.Values.SelectMany(t => t).ToList());
            foreach (var e in g.grid.entities.Where(e => e is Pump || e is Vat).ToArray()) g.RemoveEntity(e);
            var some = new List<Vat>();
            foreach (var (x, ink, litres) in new[] { (9, 0, 100), (10, 1, 70), (11, 2, 40), (12, 3, 10), (13, 4, 0) })
            {
                var v = g.PlaceVat(VatKind.Depósito, C(x, 3), x % 4);
                v.Put(ink, litres, true);
                some.Add(v);
            }
            g.PlaceVat(VatKind.Depósito, C(14, 3), 0);
            g.rig.LookAt(new Vector3(11.5f, 1, 3), 5.4f, 8, 18);
            yield return Wait(1);
            Shot("niveis");
            yield return Wait(0.3f);
            g.rig.LookAt(new Vector3(10.5f, 0.5f, 3), 3.4f, 12, 16);
            yield return Wait(1);
            Shot("niveis_perto");
            yield return Wait(0.3f);
            g.rig.LookAt(new Vector3(11.5f, 1, 3), 13, 30, 50);
            yield return Wait(1);
            Shot("niveis_longe");
            yield return Wait(0.3f);

            // Repor com o botão.
            g.rig.LookAt(new Vector3(12, 0.8f, 6), 12, 0, 52);
            g.hud.ShowCard(some[2]);
            yield return Wait(0.6f);
            yield return ClickUi("card-colour");
            yield return Wait(0.4f);
            Shot("repor");
            yield return Wait(0.3f);
            money = g.Money;
            yield return ClickUi("tank-fill");
            Check(some[2].Litres == 100 && money - g.Money == 60, $"o botão Encher põe o que falta ({money - g.Money} €)");
            yield return Wait(2);
            Shot("reposto");
            yield return Wait(0.3f);
        }
    }
}
