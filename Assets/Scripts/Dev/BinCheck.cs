using System.Collections;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>O lixo: o que entra desaparece (-parte lixo).</summary>
    public sealed partial class GameCheck
    {
        static PartItem PutOn(Vector2Int cell, int dir, Substance m = Substance.Madeira)
        {
            var item = new PartItem(PartShape.Raw(new RawKind(RawForm.Cubo, m)), G.world);
            var belt = (Belt)G.grid[cell];
            belt.Reserve(item, cell);
            belt.Enter(item, cell, dir, 0);
            return item;
        }

        IEnumerator BinRules()
        {
            Clean();
            SetMoney(5000);
            // Quatro tapetes que já acabavam virados para a mesma célula.
            var at = C(10, 6);
            for (int d = 0; d < 4; d++) G.PlaceBelts(Way(at - Dir.Cell(d) * 3, at - Dir.Cell(d)));
            int money = G.Money;
            var bin = G.PlaceBin(at, 0);
            Check(bin != null && money - G.Money == Balance.BinPrice, $"o lixo custa {Balance.BinPrice} €");
            Check(Enumerable.Range(0, 4).All(d => ((Belt)G.grid[at - Dir.Cell(d)]).HasOut(d)), "os tapetes que acabavam ali ficam ligados, dos quatro lados");
            Check(G.PlaceBin(at, 0) == null && G.PlaceBin(at + Dir.Cell(0), 0) == null, "não fica por cima de outra coisa");
            Check(Accounts.Of(bin, false).light == Balance.BinIdle && !Accounts.Working(bin), "parado gasta 1 € de luz por dia");
            money = G.Money;
            int wrong = G.Wrong, right = G.Delivered;
            var all = Enumerable.Range(0, 4).Select(d => PutOn(at - Dir.Cell(d) * 3, d, d == 0 ? Substance.Ferro : Substance.Madeira)).ToArray();
            yield return Run(12, () => bin.Busy);
            Check(bin.Busy && Accounts.Working(bin), "com uma peça lá dentro está a trabalhar");
            yield return Run(12, () => bin.Gone == 4 && !bin.Busy);
            yield return null;
            Check(bin.Gone == 4 && !bin.Busy && all.All(i => !i.t), $"as quatro peças desaparecem ({bin.Gone})");
            Check(G.Wrong == wrong && G.Delivered == right && G.Money <= money, "não contam para o pedido, nem como erradas, e não dão dinheiro");

            // Uma fila seguida, no tapete mais rápido que houver: nunca fica à espera.
            var line = Way(at - Dir.Cell(1) * 3, at - Dir.Cell(1));
            G.ChangeBelts(line.Select(c => (Belt)G.grid[c]).ToList(), ConveyorKind.Borracha, G.build.Corner, Balance.BeltLevels - 1);
            int sent = 0;
            for (int i = 0; i < 12; i++)
            {
                yield return Run(6, () => G.grid[line[0]].CanEnter(line[0], 1));
                if (!G.grid[line[0]].CanEnter(line[0], 1)) break;
                PutOn(line[0], 1);
                sent++;
            }
            yield return Run(12, () => bin.Gone == 4 + sent && !bin.Busy);
            Check(sent == 12 && bin.Gone == 16 && !bin.Busy, $"doze seguidas passam todas ({bin.Gone - 4})");

            // Desligado não recebe.
            G.SwitchThings(new Entity[] { bin }, false);
            var kept = PutOn(line[0], 1);
            yield return Run(5);
            Check(bin.off && kept.t && bin.Gone == 16, "desligado, a peça fica no tapete");
            G.SwitchThings(new Entity[] { bin }, true);
            yield return Run(8, () => bin.Gone == 17 && !bin.Busy);
            Check(bin.Gone == 17, "ligado outra vez, a peça entra");

            // Uma máquina encostada deita lá as peças sem tapete no meio.
            Clean();
            SetMoney(5000);
            var m = G.PlaceMachine(new MachineBlueprint { id = "ensaio-lixo", name = "Corte", steps = { new ToolStep { type = ToolType.Lamina } } }, C(8, 6), 1);
            bin = G.PlaceBin(m.OutCell(0), 0);
            G.PlaceBelts(Way(C(5, 6), C(7, 6)));
            PutOn(C(5, 6), 1);
            yield return Run(25, () => bin.Gone == 1 && !bin.Busy);
            Check(bin.Gone == 1 && m.Made == 1, "uma máquina encostada deita lá as peças, sem tapete");

            // Mover, gravar e apagar.
            money = G.Money;
            var moved = G.Move(bin, C(14, 9), 1) as Bin;
            Check(moved != null && G.Money == money && moved.Gone == 1 && G.grid[C(14, 9)] == moved && G.grid[m.OutCell(0)] == null, "muda-se de graça e não perde a conta");
            var d2 = JsonUtility.FromJson<FactoryData>(JsonUtility.ToJson(FactoryData.From(G)));
            Check(d2.bins.Count == 1 && d2.bins[0].cell == C(14, 9) && d2.bins[0].gone == 1 && d2.bins[0].paid == Balance.BinPrice && d2.bins[0].id == moved.id, "vai para o ficheiro da fábrica");
            PutOnce(moved);
            G.RemoveEntity(moved);
            yield return null;
            Check(G.Money == money + Balance.BinPrice && G.grid[C(14, 9)] == null, "apagado, devolve o que custou, mesmo com uma peça lá dentro");
            Check(G.world.GetComponentsInChildren<Transform>().Count(t => t.name == "Lixo") == 0, "e não deixa nada no chão");
        }

        static void PutOnce(Bin b) => b.Enter(new PartItem(PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira)), G.world), b.cell, 1, 0);
    }
}
