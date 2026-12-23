using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Remover um desenho com máquinas na fábrica, guardar e reabrir (-parte remover).</summary>
    public sealed partial class GameCheck
    {
        IEnumerator RemovedDesign()
        {
            Clean();
            SetMoney(20000);
            var bp = new MachineBlueprint { name = "Do ensaio", color = 2, steps = { new ToolStep { type = ToolType.Broca, diameter = 0.3f } } };
            G.library.Save(bp);
            G.PlaceBelts(Way(C(8, 6), C(9, 6)));
            var m = G.PlaceMachine(bp, C(10, 6), 1);
            G.PlaceBelts(Way(C(11, 6), C(14, 6)), true);
            Check(m != null, "a máquina do ensaio coube");
            if (m == null) yield break;
            var wood = PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira));
            int count = G.library.items.Count, at = G.library.items.IndexOf(bp);
            G.RemoveDesign(bp);
            Check(G.library.Find(bp.id) == null && G.library.items.Count == count - 1 && G.grid[C(10, 6)] == m, "sai da lista e a máquina fica na fábrica");
            Load(wood, C(9, 6), 1);
            yield return Run(12, () => m.Made > 0);
            Check(m.Made == 1, "e continua a trabalhar");
            G.RestoreDesign(bp, at);
            Check(G.library.items.IndexOf(bp) == at, "anular põe o desenho no mesmo lugar");
            G.RemoveDesign(bp);

            G.Save(true);
            yield return Crash();
            var again = G.grid[C(10, 6)] as Machine;
            Check(G.library.Find(bp.id) == null, "ao reabrir, o desenho continua fora da lista");
            Check(again != null && again.bp.id == bp.id && again.bp.name == bp.name && again.bp.steps.Count == 1 && again.bp.steps[0].Key() == bp.steps[0].Key(), "e a máquina está lá, igual");
            if (again == null) yield break;
            int made = again.Made;
            Load(wood, C(9, 6), 1);
            yield return Run(12, () => again.Made > made);
            Check(again.Made == made + 1, "e trabalha depois de reabrir");

            foreach (var b in G.library.items.ToArray()) G.RemoveDesign(b);
            G.Save(true);
            yield return Crash();
            Check(G.library.items.Count == 0 && G.grid[C(10, 6)] is Machine, "sem nenhum desenho, reabre com a lista vazia e as máquinas ficam");
        }
    }
}
