using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>
    /// Entradas das linhas: -ensaio-jogo -parte entradas. Comprar, mudar de sítio, escolher o material, o caminho da
    /// empilhadora, as peças na mesa e o ficheiro guardado.
    /// </summary>
    public sealed partial class GameCheck
    {
        int crossed, overlaps, outside;
        string overlap;

        /// <summary>Nenhuma peça atravessa outra nem sai da mesa, e as empilhadoras não passam por cima do que está montado.</summary>
        void Tables()
        {
            foreach (var d in G.warehouse.docks)
            {
                var b = d.Boxes();
                for (int i = 0; i < b.Count; i++)
                {
                    if (Mathf.Abs(b[i].center.x) + b[i].size.x / 2 > 1.34f || b[i].center.z - b[i].size.z / 2 < -2.4f) outside++;
                    for (int j = i + 1; j < b.Count; j++)
                    {
                        Vector3 gap = b[i].center - b[j].center, both = (b[i].size + b[j].size) / 2 - Vector3.one * 0.002f;
                        if (Mathf.Abs(gap.x) < both.x && Mathf.Abs(gap.y) < both.y && Mathf.Abs(gap.z) < both.z && overlaps++ == 0) overlap = $"{RawLoad.Name(d.Wanted)}: {b[i]} e {b[j]}";
                    }
                }
            }
            foreach (var f in new[] { G.warehouse.receiver, G.warehouse.feeder })
                if (G.grid[C(Mathf.RoundToInt(f.Position.x), Mathf.RoundToInt(f.Position.z))] != null) crossed++;
        }

        static int All(RawKind k)
        {
            int Held(Forklift f) => f.Load != null && f.Load.kind == k ? f.Load.count : 0;
            var w = G.warehouse;
            return w.Stored(k) + w.Outside(k) + Held(w.receiver) + Held(w.feeder) + w.docks.Sum(d => d.Stock().TryGetValue(k, out int n) ? n : 0);
        }

        IEnumerator Entries()
        {
            var w = G.warehouse;
            G.simSpeed = 0;
            foreach (var e in G.grid.entities.Where(e => e.Removable).ToList()) G.RemoveEntity(e);
            Check(w.docks.Count == 1 && G.dock.cell == Dock.Home && !G.dock.Removable && w.Reaches(G.dock), "a fábrica nova tem uma entrada grátis, no sítio do costume, que não se apaga");
            RawKind cube = RawForm.Cubo, bar = new RawKind(RawForm.Barra, Substance.Ferro);

            // Cada material arruma-se na mesa e sai a bom ritmo.
            G.PlaceBelts(Way(Dock.Out, Delivery.In), true);
            float slowest = 99;
            string rates = "";
            var kinds = new List<RawKind> { RawKind.Sand };
            foreach (var f in Warehouse.Forms) kinds.Add(new RawKind(f, Substance.Madeira));
            foreach (var k in kinds)
            {
                G.Supply(k);
                yield return Run(25, null, Tables);
                int from = Got;
                yield return Run(60, null, Tables);
                slowest = Mathf.Min(slowest, Got - from);
                rates += $" {RawLoad.Name(k)} {Got - from};";
            }
            Debug.Log("[Jogo] peças por minuto:" + rates);
            Check(slowest >= 24, $"uma entrada dá pelo menos 24 peças por minuto de qualquer material (a mais lenta: {slowest:0})");
            Check(overlaps == 0 && outside == 0, $"nenhuma peça atravessa outra nem sai da mesa ({overlaps}, {outside}) {overlap}");
            w.Endless = false;
            foreach (var e in G.grid.entities.Where(e => e.Removable).ToList()) G.RemoveEntity(e);
            yield return Run(40);
            G.dock.ClearStock();

            // Comprar.
            SetMoney(Dock.Price - 1);
            Check(G.PlaceDock(bar, C(8, 11), 1) == null && G.Money == Dock.Price - 1, "sem dinheiro não há entrada nova");
            SetMoney(5000);
            G.SetLevels(2);
            Check(w.RefuseDock(C(8, 11, 1), 1) != null && w.RefuseDock(C(2, 7), 1) != null && w.RefuseDock(C(0, 11), 3) != null && w.RefuseDock(C(FactoryGrid.Width - 1, 11), 1) != null,
                "só no rés do chão, em células livres, com lugar para o tapete e para a empilhadora");
            G.SetLevels(1);
            var second = G.PlaceDock(bar, C(8, 11), 1);
            Check(second != null && G.Money == 5000 - Dock.Price && w.docks.Count == 2 && w.Reaches(second) && w.NameOf(second) == "Entrada 2", "a segunda entrada custa 300 € e a empilhadora chega lá");
            if (second == null) yield break;
            Check(w.RefuseDock(C(5, 11), 0) != null, "não se tapa a chegada a outra entrada");

            // As duas a trabalhar, cada uma com o seu material.
            foreach (var k in new[] { cube, bar })
            {
                w.FindSpot(out var at, out int rot);
                w.Add(k, at, rot, G.world).Add(24);
            }
            G.SetRaw(cube);
            G.PlaceBelts(Way(Dock.Out, C(6, 7)), true);
            G.PlaceBelts(Way(second.OutCell, C(12, 11)), true);
            crossed = 0;
            yield return Run(90, null, Tables);
            Check(G.dock.Count > 0 && second.Count > 0 && second.Stock().Keys.All(k => k == bar) && G.dock.Stock().Keys.All(k => k == cube), $"cada entrada recebe só o material dela ({G.dock.Count}, {second.Count}; {string.Join(", ", G.dock.Stock().Keys.Concat(second.Stock().Keys).Select(RawLoad.Name))})");
            Check(crossed == 0, $"as empilhadoras não passam por cima de nada ({crossed})");

            // Tapar o caminho.
            foreach (var b in G.grid.entities.Where(e => e is Belt).ToList()) G.RemoveEntity(b);
            G.PlaceBelts(Way(C(6, 9), C(6, 13)), true);
            Check(!w.Reaches(second) && w.Reaches(G.dock), "um tapete à frente da segunda entrada corta-lhe o caminho, e o da primeira fica");
            G.PlaceBelts(Way(second.OutCell, Delivery.In), true);
            Drain();
            yield return Run(60, null, Tables);
            void Refill() { foreach (var s in w.shelves) s.Add(24); }
            Refill();
            int had = second.Sent;
            Check(second.Count == 0 && had > 0, "sem caminho, gasta o que tem na mesa");
            yield return Run(20, null, Tables);
            Check(second.Sent == had && w.feeder.Lost + w.receiver.Lost == 0, "e fica à espera, sem a empilhadora se perder");
            foreach (int z in new[] { 10, 11, 12 }) G.RemoveEntity(G.grid[C(6, z)]);
            yield return Run(60, null, Tables);
            Check(w.Reaches(second) && second.Sent > had + 8, $"tirado o tapete, volta a ser abastecida ({w.Reaches(second)}, {second.Sent - had} peças, {second.Count} na mesa, {G.dock.Count} na outra; amarela: {w.feeder.Doing}, laranja: {w.receiver.Doing})");

            // Obras enquanto a empilhadora lá vai: procura outro caminho ou desiste, sem se perder.
            crossed = 0;
            // Qualquer das duas pode ser a que lá vai.
            Forklift[] both = { w.feeder, w.receiver };
            Forklift Inside(float x0, float x1) => both.FirstOrDefault(f => f.Position.x > x0 && f.Position.x < x1);
            bool NoBars() => both.All(f => f.Load == null || f.Load.kind != bar);
            Refill();
            yield return Run(120, () => Inside(0.6f, 99)?.Load?.kind == bar, Tables);
            bool inside = Inside(0.6f, 99) != null;
            G.PlaceBelts(Way(C(6, 10), C(6, 12)), true);
            // A entrada deixa de ter por onde mandar peças, para se poderem contar.
            G.RemoveEntity(G.grid[second.OutCell]);
            yield return Run(2);
            int bars = All(bar);
            yield return Run(40);
            Check(inside && NoBars() && Inside(0, 99) == null && All(bar) == bars, $"cortado a meio da viagem, a carga volta para a estante ({inside}, {All(bar)} de {bars})");
            foreach (int z in new[] { 10, 11, 12 }) G.RemoveEntity(G.grid[C(6, z)]);
            G.PlaceBelts(new[] { second.OutCell, second.OutCell + Dir.Cell(1) }, true);

            // Fechada dentro da fábrica.
            Refill();
            yield return Run(120, () => Inside(3.6f, 4.4f) != null, Tables);
            G.PlaceBelts(Way(C(2, 9), C(2, 13)), true);
            G.PlaceBelts(Way(C(2, 9), C(9, 9)), true);
            G.PlaceBelts(Way(C(2, 13), C(9, 13)), true);
            yield return Run(60);
            Check(Inside(0.5f, 99) == null, $"se a fecharem lá dentro, sai sozinha ({w.feeder.Position.x:0.0}, {w.receiver.Position.x:0.0})");
            foreach (var b in G.grid.entities.Where(e => e is Belt).ToList()) G.RemoveEntity(b);
            yield return Run(60);

            // O botão de stop.
            Refill();
            G.PlaceBelts(Way(second.OutCell, Delivery.In), true);
            Drain();
            yield return Run(20, null, Tables);
            G.HaltEntry(second, true);
            yield return Run(15);
            int sent = second.Sent, left = second.Count, all = All(bar);
            yield return Run(30, null, Tables);
            Check(sent > 0 && second.Stopped && second.Sent == sent && second.Count == left && All(bar) == all && NoBars(), "no stop nada sai, nada anda na mesa e a empilhadora não traz mais");
            G.HaltEntry(second, false);
            yield return Run(30, null, Tables);
            Check(second.Sent > sent + 4, $"solto o botão, volta a trabalhar ({second.Sent - sent} peças)");
            G.HaltEntry(second, true);
            all = All(bar);
            G.EmptyEntry(second);
            Check(second.Count == 0 && All(bar) == all, "esvaziar a mesa devolve tudo à estante");
            G.HaltEntry(second, false);
            foreach (var b in G.grid.entities.Where(e => e is Belt).ToList()) G.RemoveEntity(b);
            yield return Run(30);

            // Mudar de material e de sítio.
            int cubes = All(cube);
            bars = All(bar);
            Check(second.Count > 0, "a segunda entrada volta a ter peças");
            G.SetRaw(cube, second);
            Check(second.Count == 0 && second.Wanted == cube && All(bar) == bars, "mudar de material devolve as peças antigas à estante");
            yield return Run(40);
            Check(second.Count > 0 && All(cube) == cubes, $"e vem o material novo, sem se perder nada ({All(cube)} de {cubes}; {second.Count} na mesa; {G.warehouse.feeder.Trace} | {G.warehouse.receiver.Trace})");
            int money = G.Money, id = second.id, on = second.Count;
            Check(G.Move(second, C(8, 3), 1) == second && G.Money == money && second.id == id && second.Count == on && G.grid[C(8, 11)] == null && G.grid[C(7, 2)] == second && w.Reaches(second), "mudar uma entrada de sítio é grátis e leva as peças com ela");
            Check(G.Move(second, C(8, 3), 3) == second && G.grid[C(9, 3)] == second && G.grid[C(7, 3)] == null, "e pode rodar no mesmo sítio");
            Check(G.Move(second, C(0, 3), 3) == null && second.cell == C(8, 3), "para onde não cabe, fica onde estava");
            G.PlaceBelts(Way(second.OutCell, C(4, 3)), true);
            yield return Run(30, null, Tables);
            Check(overlaps == 0 && outside == 0, $"as peças continuam arrumadas na mesa ({overlaps}, {outside}) {overlap}");

            // A primeira também se muda.
            var was = G.dock;
            Check(G.Move(G.dock, C(4, 11), 0) == null || G.dock == was, "a primeira continua a mesma");
            G.Move(G.dock, C(3, 11), 1);
            Check(G.dock.cell == C(3, 11) && G.grid[C(1, 7)] == null && w.Reaches(G.dock), "a primeira entrada também muda de sítio");

            // Guardar e abrir.
            G.SetRaw(bar, second);
            yield return Run(25);
            G.HaltEntry(second, true);
            G.Save(true);
            string sheet = Sheet();
            yield return Crash();
            w = G.warehouse;
            Check(sheet == Sheet() && w.docks.Count == 2 && w.docks[1].Wanted == bar && w.docks[1].Stopped && !G.dock.Stopped && w.docks[1].Refund == Dock.Price && Unique(), "as entradas vão no ficheiro, com o sítio, o material e o que têm na mesa. " + Difference(sheet, Sheet()));
            Check(G.dock.cell == C(3, 11) && G.grid[C(1, 7)] == null, "e a primeira abre onde estava");
            int owed = G.Money;
            bars = All(bar);
            G.RemoveEntity(w.docks[1]);
            Check(w.docks.Count == 1 && G.Money == owed + Dock.Price && All(bar) == bars, "apagar devolve o dinheiro e as peças");

            // Uma fábrica guardada antes de haver várias.
            string file = System.IO.File.ReadAllText(MainFile);
            var d0 = JsonUtility.FromJson<FactoryData>(file);
            d0.entries.Clear();
            d0.dock.Clear();
            d0.dock.Add(new FactoryData.LoadData { form = (int)cube.form, substance = (int)cube.substance, count = 12 });
            (d0.wantedForm, d0.wantedSubstance) = ((int)cube.form, (int)cube.substance);
            G.Save(true);
            System.IO.File.WriteAllText(MainFile, JsonUtility.ToJson(d0));
            cubes = d0.shelves.Where(s => s.form == (int)cube.form).Sum(s => s.loads.Sum());
            yield return Crash();
            Check(G.warehouse.docks.Count == 1 && G.dock.cell == Dock.Home && G.warehouse.Wanted == cube && G.dock.Count > 0, "uma fábrica antiga abre com a entrada no sítio do costume");
            Check(G.warehouse.Stored(cube) + G.warehouse.Outside(cube) + G.dock.Count >= cubes + 12, $"e as peças que tinha a mais na mesa não se perdem ({G.warehouse.Stored(cube)} + {G.warehouse.Outside(cube)} + {G.dock.Count} de {cubes + 12})");

            var clock = System.Diagnostics.Stopwatch.StartNew();
            var one = new Dock(G.world, C(8, 3), 1);
            Debug.Log($"[Jogo] uma entrada: {one.Triangles} triângulos, feita em {clock.ElapsedMilliseconds} ms");
            Destroy(one.go);
        }
    }
}
