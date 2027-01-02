using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>O depósito de tinta (-parte deposito): enche-se com uma cor, gasta-se a pintar, vê-se até onde chega, e guarda-se.</summary>
    public sealed partial class GameCheck
    {
        static float Surface(Vat v) => v.go.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "Tinta") is var r && r.enabled ? r.bounds.max.y : 0;

        IEnumerator TankRules()
        {
            Clean();
            G.ResizeWarehouse(24, 24);
            SetMoney(5000);
            var tubes = G.tubes;
            const TubeKind soft = TubeKind.Plástico;
            var wood = new RawKind(RawForm.Cubo, Substance.Madeira);

            // Encher, como a bomba: escolhe-se a cor.
            var tank = G.PlaceVat(VatKind.Depósito, C(5, 9), 0);
            Check(tank.Ink < 0 && tank.Gives < 0 && G.hud.WalkState(tank) == "Vazio: escolhe a cor" && Surface(tank) == 0, "vem vazio e pede a cor: " + G.hud.WalkState(tank));
            int money = G.Money, spent = G.accounts.Today.material;
            Check(G.FillCost(tank, 1) == 100 && G.InkTank(tank, 1) && money - G.Money == 100 && G.accounts.Today.material - spent == 100, $"enche-se de azul: {tank.Litres:0} litros por {money - G.Money} €");
            Check(tank.Litres == 100 && tank.Ink == 1 && tank.Gives == 1 && G.hud.WalkState(tank) == "Azul, 100 litros", "fica cheio: " + G.hud.WalkState(tank));
            money = G.Money;
            Check(G.FillCost(tank, 1) == 0 && G.InkTank(tank, 1) && G.Money == money, "cheio, encher outra vez não custa nada");
            yield return Run(3);
            float full = Surface(tank);
            Check(Mathf.Abs(full - RealTanks.Full) < 0.01f, $"e a tinta vê-se até ao cimo do vidro ({full:0.00} m)");

            // Pintar gasta.
            var booth = G.PlaceMachine(MachineBlueprint.Booth(0), C(10, 7), 1);
            Check(G.PlaceTube(Way(C(5, 9), C(8, 9), C(8, 7), C(10, 7)), soft), "um tubo do depósito à cabine: " + tubes.Refuse(Way(C(5, 9), C(8, 9), C(8, 7), C(10, 7)), soft));
            G.PlaceBelts(Way(C(12, 7), C(18, 7)), true);
            G.PlaceBin(C(19, 7), 1);
            yield return Run(3);
            Check(booth.Thirst == null && booth.bp.steps[0].color == 1 && tank.Feeds == 1, "a cabine pinta de azul: " + booth.Thirst);
            IEnumerator Paint(int n)
            {
                for (int i = 0; i < n; i++)
                {
                    int was = booth.Made;
                    yield return Run(12, () => booth.CanEnter(C(10, 7), 1));
                    var piece = new PartItem(Raw(RawForm.Cubo, Substance.Madeira), G.world);
                    booth.Reserve(piece, C(10, 7));
                    booth.Enter(piece, C(10, 7), 1, 0);
                    yield return Run(12, () => booth.Made > was);
                }
            }
            yield return Paint(1);
            float each = 100 - tank.Litres, area = (float)Raw(RawForm.Cubo, Substance.Madeira).bodies.Sum(b => b.polys.Sum(p => p.Area()));
            Check(each > 0.05f && Mathf.Abs(each - area * Balance.InkPerArea) < 0.01f, $"um cubo ({area:0.0} m²) gasta {each:0.00} litros: um depósito dá para {100 / each:0} cubos");
            yield return Paint(4);
            Check(Mathf.Abs(100 - tank.Litres - 5 * each) < 0.01f, $"cinco gastam cinco vezes mais ({100 - tank.Litres:0.00})");
            tank.Put(1, 50);
            yield return Run(3);
            float half = Surface(tank);
            Check(Mathf.Abs(half - (RealTanks.Low + RealTanks.Full) / 2) < 0.02f && half < full - 0.2f, $"a meio, o nível está a meio ({half:0.00} m)");

            // Repor o que falta.
            money = G.Money;
            Check(G.FillCost(tank, 1) == 50 && G.InkTank(tank, 1) && money - G.Money == 50 && tank.Litres == 100, "repor só paga o que falta");

            // Acabar: a peça que já lá está espera, e as outras não entram.
            tank.Put(1, each * 0.5f);
            yield return Paint(1);
            yield return Run(1);
            Check(tank.Litres <= 0 && tank.Gives < 0 && booth.Thirst == "Acabou a tinta do depósito" && G.hud.WalkState(tank) == "Acabou a tinta: azul" && Surface(tank) == 0 && !booth.CanEnter(C(10, 7), 1), $"quando acaba, a cabine para e diz porquê: {booth.Thirst}; {G.hud.WalkState(tank)}");
            tank.Put(1, each * 2);
            tubes.Refresh();
            yield return Run(3);
            yield return Run(12, () => booth.CanEnter(C(10, 7), 1));
            var late = new PartItem(Raw(RawForm.Cubo, Substance.Madeira), G.world);
            booth.Reserve(late, C(10, 7));
            booth.Enter(late, C(10, 7), 1, 0);
            tank.Put(1, 0);
            int made = booth.Made;
            yield return Run(8);
            Check(booth.Made == made && booth.Thirst != null, "uma peça que entrou sem tinta espera lá dentro, por pintar");
            G.InkTank(tank, 1);
            yield return Run(12, () => booth.Made > made);
            Check(booth.Made == made + 1 && booth.LastOut(C(12, 7)) is PartShape blue && Coated(blue, 1) > 0.999f, "e sai pintada quando ele volta a encher");

            // Outra cor: perde a que tinha e a do tubo.
            money = G.Money;
            int due = G.FillCost(tank, 0), cells = tubes.Net(tubes.At(C(6, 9))).Count;
            Check(due == 100 + Tubes.FlushPrice(cells) && G.InkTank(tank, 0) && money - G.Money == due && tank.Ink == 0 && tank.Litres == 100, $"mudar para vermelho custa {due} €: 100 litros e a tinta de {cells} células");
            yield return Run(4);
            Check(booth.bp.steps[0].color == 0, "e a cabine passa a pintar de vermelho");
            // Pouco dinheiro.
            tank.Put(0, 10);
            SetMoney(30);
            Check(G.InkTank(tank, 0) && G.Money == 0 && Mathf.Abs(tank.Litres - 40) < 0.01f, $"com 30 €, leva 30 litros ({tank.Litres:0})");
            Check(!G.InkTank(tank, 0) && Mathf.Abs(tank.Litres - 40) < 0.01f, "sem dinheiro, não enche");
            SetMoney(50000);

            // Mudar de sítio, guardar e abrir.
            var moved = G.Move(tank, C(5, 9), 1) as Vat;
            Check(moved != null && Mathf.Abs(moved.Litres - 40) < 0.01f && moved.Ink == 0, "muda de sítio com a tinta que tinha");
            G.Save();
            string old = JsonUtility.ToJson(FactoryData.From(G).vats[0]);
            yield return Crash();
            tubes = G.tubes;
            tank = G.grid.entities.OfType<Vat>().First();
            Check(Mathf.Abs(tank.Litres - 40) < 0.01f && tank.Ink == 0 && Surface(tank) > 0.9f, $"volta a abrir com os mesmos litros ({tank.Litres:0.0})");
            var before = JsonUtility.FromJson<FactoryData.VatData>("{\"kind\":1,\"ink\":3}");
            Check(before.fill == 0 && old.Contains("fill"), "um ficheiro de antes não diz os litros: fica cheio");

            // Cheio por um tubo: sozinho e de graça. Escolher outra cor fecha essa entrada.
            Clean();
            tubes = G.tubes;
            var pump = G.PlacePump(1, C(4, 9), 0);
            tank = G.PlaceVat(VatKind.Depósito, C(8, 9), 0);
            G.PlaceTube(Way(C(4, 9), C(8, 9)), soft);
            money = G.Money;
            yield return Run(12);
            Check(tank.Ink == 1 && tank.Litres > 15 && tank.Litres < 26 && G.Money == money, $"ligado a uma bomba, enche sozinho ({tank.Litres:0.0} litros em 12 s)");
            Check(G.InkTank(tank, 0) && tank.Closed && tank.Ink == 0, "escolher outra cor fecha a entrada, para não a trocar");
            yield return Run(3);
            Check(tank.Ink == 0 && tank.Litres == 100, "e fica com a que se escolheu");
            G.CloseTank(tank, false);
            yield return Run(3);
            Check(tank.Ink == 1 && tank.Litres < 10, $"aberto outra vez, volta a encher do tubo ({tank.Litres:0.0})");

            // Uma misturadora com dois depósitos gasta metade de cada um.
            Clean();
            tubes = G.tubes;
            Vat red = G.PlaceVat(VatKind.Depósito, C(5, 11), 0), yellow = G.PlaceVat(VatKind.Depósito, C(5, 13), 0);
            G.InkTank(red, 0);
            G.InkTank(yellow, 2);
            var mix = G.PlaceVat(VatKind.Misturadora, C(8, 11), 0);
            G.PlaceTube(Way(C(5, 11), C(8, 11)), soft);
            G.PlaceTube(Way(C(5, 13), C(8, 13), C(8, 11)), soft);
            G.SetRecipe(mix, Paints.Known[0].id);
            booth = G.PlaceMachine(MachineBlueprint.Booth(0), C(10, 7), 1);
            G.PlaceTube(Way(C(9, 11), C(10, 11), C(10, 8)), soft);
            G.PlaceBelts(Way(C(12, 7), C(18, 7)), true);
            G.PlaceBin(C(19, 7), 1);
            yield return Run(4);
            Check(booth.Thirst == null, "misturadora com dois depósitos: " + (booth.Thirst ?? "pinta de laranja"));
            yield return Paint(2);
            Check(Mathf.Abs(100 - red.Litres - each) < 0.02f && Mathf.Abs(100 - yellow.Litres - each) < 0.02f, $"dois cubos laranja gastam {100 - red.Litres:0.00} de vermelho e {100 - yellow.Litres:0.00} de amarelo");
            yellow.Put(2, 0);
            yield return Run(1);
            Check(booth.Thirst != null && mix.Lacks == "amarelo", "sem amarelo, não há laranja: " + booth.Thirst + "; " + G.hud.WalkState(mix));
        }

        /// <summary>Um ficheiro de antes (-parte tubosantes): os tubos andavam por cima da cabine até uma de três entradas.</summary>
        IEnumerator TubesOfBefore()
        {
            // Uma fábrica guardada (-gravacao <ficheiro>): só se lê, e abre-se uma cópia.
            var args = System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(args, "-gravacao") is var at && at >= 0)
            {
                var kept = JsonUtility.FromJson<FactoryData>(System.IO.File.ReadAllText(args[at + 1]));
                G.Save(true);
                System.IO.File.Copy(args[at + 1], System.IO.Path.Combine(Game.saveFolder, "fabrica.json"), true);
                yield return Crash();
                yield return Run(5);
                var booths = G.grid.entities.OfType<Machine>().Where(b => b.bp.IsBooth).ToList();
                int over = kept.tubes.Count(t => booths.Any(b => b.cells.Contains(t.cell))), now = G.grid.tubes.Values.Sum(t => t.Count), still = G.grid.tubes.Where(t => booths.Any(b => b.cells.Contains(t.Key))).Sum(t => t.Value.Count);
                Check(now - still == kept.tubes.Count - over, $"os tubos fora das cabines continuam todos ({now - still} de {kept.tubes.Count - over}; por cima delas {over} → {still})");
                Check(G.grid.entities.OfType<Pump>().Count() == kept.pumps.Count && G.grid.entities.OfType<Vat>().Count() == kept.vats.Count && booths.Count + G.grid.entities.OfType<Machine>().Count(b => !b.bp.IsBooth) == kept.machines.Count, "bombas, depósitos e máquinas também");
                Check(G.tubes.Touching().Count == 0, "sem tubos a tocarem-se");
                for (int i = 0; i < booths.Count; i++) Debug.Log($"[Ensaio] {booths[i].bp.name} em {booths[i].center}: {booths[i].Piped} tubos ({Colours(booths[i])}), pinta de {booths[i].bp.steps[0].color}, {booths[i].Thirst ?? "com tinta"}; era a entrada {kept.machines.Find(k => k.id == booths[i].id)?.test}");
                foreach (var v in G.grid.entities.OfType<Vat>()) Debug.Log($"[Ensaio] depósito em {v.cell}: cor {v.Ink}, {v.Litres} litros");
                yield break;
            }
            // A frente é +X: as entradas eram (11, 7), (11, 8) e (10, 7), pela ordem com que se guardavam.
            for (int chosen = 1; chosen <= 3; chosen++)
            {
                Clean();
                SetMoney(50000);
                G.PlaceMachine(MachineBlueprint.Booth(0), C(10, 7), 1);
                G.PlacePump(1, C(11, 3), 0);
                G.PlacePump(4, C(14, 8), 0);
                G.PlacePump(3, C(6, 8), 0);
                G.Save(true);
                var d = JsonUtility.FromJson<FactoryData>(System.IO.File.ReadAllText(MainFile));
                void Old(params Vector2Int[] way)
                {
                    for (int i = 0; i < way.Length; i++)
                    {
                        int links = 0;
                        if (i > 0) links |= 1 << Dir.From(way[i - 1] - way[i]);
                        if (i < way.Length - 1) links |= 1 << Dir.From(way[i + 1] - way[i]);
                        d.tubes.Add(new FactoryData.TubeData { cell = way[i], links = links });
                    }
                }
                Old(Way(C(11, 3), C(11, 7)).ToArray());
                // Estes dois ainda andavam uma célula por cima da cabine.
                Old(C(14, 8), C(13, 8), C(12, 8), C(11, 8));
                Old(C(6, 8), C(7, 8), C(8, 8), C(9, 8), C(9, 7), C(10, 7));
                (d.machines[0].test, d.machines[0].tap) = (chosen, 0);
                System.IO.File.WriteAllText(MainFile, JsonUtility.ToJson(d));
                yield return Crash();
                yield return Run(2);
                var m = Cabin;
                int want = chosen == 1 ? 1 : chosen == 2 ? 4 : 3;
                Check(m.Piped == 3 && Colours(m) == "1 3 4" && m.Chosen >= 0 && m.Inks[m.Chosen] == want && m.bp.steps[0].color == want && m.Thirst == null, $"abre com os três tubos e a cor escolhida ({Colours(m)}; {(m.Chosen < 0 ? "nenhuma" : m.Inks[m.Chosen].ToString())}, era {want})");
                Check(G.tubes.Touching().Count == 0 && m.cells.TrueForAll(c => G.tubes.All(c) == null || G.tubes.All(c).TrueForAll(t => t.Ways == 1)), "sem se tocarem, e só com pontas por cima da cabine");
            }
            // Um que andava mesmo por cima dela: entrava por trás e ia até à frente.
            Clean();
            G.PlaceMachine(MachineBlueprint.Booth(0), C(10, 7), 1);
            G.PlacePump(2, C(7, 7), 0);
            G.Save(true);
            {
                var d = JsonUtility.FromJson<FactoryData>(System.IO.File.ReadAllText(MainFile));
                foreach (var (x, links) in new[] { (7, 2), (8, 10), (9, 10), (10, 10), (11, 8) }) d.tubes.Add(new FactoryData.TubeData { cell = C(x, 7), links = links });
                d.machines[0].test = 1;
                System.IO.File.WriteAllText(MainFile, JsonUtility.ToJson(d));
            }
            yield return Crash();
            yield return Run(2);
            Check(Cabin.Piped == 1 && Cabin.bp.steps[0].color == 2 && Cabin.Thirst == null && G.tubes.At(C(11, 7)) == null && G.tubes.At(C(10, 7)) is { Ways: 1 }, "o que passava por cima acaba agora na primeira célula, e continua a dar tinta");
            // Guardado outra vez, já é dos novos.
            G.Save();
            yield return Crash();
            yield return Run(1);
            Check(Cabin.Piped == 1 && Cabin.Chosen >= 0 && Cabin.Inks[Cabin.Chosen] == 2, "e volta a abrir na mesma");
        }
    }
}
