using System.Collections;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>A mesa giratória (-parte mesa).</summary>
    public sealed partial class GameCheck
    {
        static readonly PartShape slope = Processor.Apply(PartShape.Raw(new RawKind(RawForm.Tábua, Substance.Madeira)), new ToolStep { type = ToolType.Lamina, angle = 30 }).main;

        static PartItem Load(PartShape shape, Vector2Int cell, int dir)
        {
            var item = new PartItem(shape, G.world);
            var belt = (Belt)G.grid[cell];
            belt.Reserve(item, cell);
            belt.Enter(item, cell, dir, 0);
            return item;
        }

        /// <summary>O meio dos pontos da peça, no mundo, em relação ao meio dela. Só fica igual se ela estiver virada para o mesmo lado.</summary>
        static Vector3 Lean(PartItem i)
        {
            var sum = Vector3.zero;
            var all = i.Shape.Mesh.vertices;
            foreach (var v in all) sum += i.t.TransformPoint(v);
            return sum / all.Length - i.t.position;
        }

        IEnumerator TurnerRules()
        {
            // Para os quatro lados e com as três voltas.
            int fine = 0, smooth = 0, way = 0;
            for (int d = 0; d < 4; d++)
            for (int n = 1; n <= 3; n++)
            {
                Clean();
                SetMoney(5000);
                var at = C(10, 6);
                Vector2Int f = Dir.Cell(d);
                G.PlaceBelts(Way(at - f * 3, at - f));
                int money = G.Money;
                var one = G.PlaceTurner(n, at, d);
                if (one == null || money - G.Money != Balance.TurnerPrice || !((Belt)G.grid[at - f]).HasOut(d)) break;
                G.PlaceBelts(Way(at + f, at + f * 3));
                var item = Load(slope, at - f * 2, d);
                Vector3 before = Quaternion.identity * Lean(item), last = before;
                float jump = 0;
                bool done = false;
                for (int k = 0; k < 600 && !(done && item.t.position is var p && Vector3.Distance(p, FactoryGrid.World(at + f)) < 0.7f); k++)
                {
                    var was = item.Shape;
                    yield return Run(0.02f);
                    var now = Lean(item);
                    if (item.Shape != was) { jump = (now - last).magnitude; done = true; }
                    last = now;
                }
                var want = Quaternion.Euler(0, n == 3 ? -90 : n * 90, 0) * before;
                if (done && (Lean(item) - want).magnitude < 0.004f) way++;
                if (done && jump < 0.004f) smooth++;
                yield return Run(4, () => !one.Busy);
                if (one.Made == 1 && item.t && G.grid.entities.OfType<Belt>().Any(b => b.inside == item)) fine++;
            }
            Check(fine == 12, $"para os quatro lados e com as três voltas, a peça entra e segue em frente ({fine} de 12)");
            Check(way == 12, $"e fica mesmo virada: 90° à direita, 180° ou 90° à esquerda ({way} de 12)");
            Check(smooth == 12, $"sem saltar quando acaba de rodar ({smooth} de 12)");

            Clean();
            SetMoney(5000);
            G.PlaceBelts(Way(C(4, 6), C(7, 6)));
            var t = G.PlaceTurner(1, C(8, 6), 1);
            Check(!t.IsInput(C(8, 6), 0) && !t.IsInput(C(8, 6), 3) && t.IsInput(C(8, 6), 1), "só recebe por trás");
            Check(G.PlaceTurner(1, C(8, 6), 1) == null, "não fica por cima de outra coisa");
            var stay = Load(slope, C(5, 6), 1);
            stay.Mark(stay.Shape.Mesh, stay.t.GetComponent<MeshRenderer>().sharedMaterials);
            yield return Run(12, () => t.Blocked);
            Check(t.Blocked && !t.Busy && stay.t.childCount == 1, "sem tapete à frente, a peça espera, e os pregos rodam com ela");
            G.PlaceBelts(Way(C(9, 6), C(16, 6)));
            yield return Run(8, () => t.Made == 1 && !t.Blocked && !t.Busy);
            Check(!t.Blocked && stay.t, "posto o tapete, segue");

            // Várias seguidas, sem se perder nenhuma. Num tapete sem saída paravam todas atrás da primeira.
            Drain();
            int sent = 0;
            for (int i = 0; i < 6; i++)
            {
                yield return Run(8, () => G.grid[C(4, 6)].CanEnter(C(4, 6), 1));
                if (!G.grid[C(4, 6)].CanEnter(C(4, 6), 1)) break;
                Load(slope, C(4, 6), 1);
                sent++;
            }
            yield return Run(15, () => t.Made == 7);
            Check(sent == 6 && t.Made == 7, $"seis seguidas passam todas ({t.Made - 1})");
            yield return Run(3);

            // A meio da volta, mudar a mesa só vale para a peça seguinte; e desligar para-a.
            Clean();
            SetMoney(5000);
            G.PlaceBelts(Way(C(4, 6), C(7, 6)));
            t = G.PlaceTurner(1, C(8, 6), 1);
            G.PlaceBelts(Way(C(9, 6), C(16, 6)));
            var a = Load(slope, C(6, 6), 1);
            var lean = Lean(a);
            yield return Run(8, () => t.Busy);
            yield return Run(0.5f);
            t.Set(2);
            G.SwitchThings(new Entity[] { t }, false);
            yield return Run(3);
            Check(t.off && t.Made == 0 && a.t, "desligada, para com a peça em cima");
            G.SwitchThings(new Entity[] { t }, true);
            yield return Run(8, () => t.Made == 1);
            Check(t.Made == 1 && (Lean(a) - Quaternion.Euler(0, 90, 0) * lean).magnitude < 0.004f && t.Turns == 2, "mudar a meio da volta só conta para a peça seguinte");
            yield return Run(3);

            // Encostada a uma máquina e ao lixo, sem tapetes no meio.
            Clean();
            SetMoney(5000);
            var m = G.PlaceMachine(new MachineBlueprint { id = "ensaio-mesa", name = "Corte", steps = { new ToolStep { type = ToolType.Lamina } } }, C(8, 6), 1);
            G.PlaceBelts(Way(C(5, 6), C(7, 6)));
            t = G.PlaceTurner(3, C(9, 6), 1);
            var bin = G.PlaceBin(C(10, 6), 0);
            Load(PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira)), C(5, 6), 1);
            yield return Run(25, () => bin.Gone == 1 && !bin.Busy);
            Check(m.Made == 1 && t.Made == 1 && bin.Gone == 1, "encostada a uma máquina, recebe e entrega sem tapetes");

            // Mover, gravar, guardar com a linha e apagar.
            int cash = G.Money;
            var things = G.grid.entities.Where(e => Lines.Keeps(e) && !(e is Delivery)).ToList();
            var line = G.StoreThings(0, things, null);
            Check(line.bins.Count == 1 && line.turners.Count == 1 && line.machines.Count == 1 && line.Contents.StartsWith("3 máquinas"), "guardar a linha leva também a mesa e o lixo: " + line.Contents);
            var again = JsonUtility.FromJson<StoredLine>(JsonUtility.ToJson(line));
            Check(again.Sound && again.turners[0].turns == 3 && again.bins[0].gone == 1, "e o ficheiro também");
            bool put = G.PutLine(line, 0, line.HomeSpot + new Vector2Int(2, 2), 1);
            t = G.grid.entities.OfType<Turner>().Single();
            bin = G.grid.entities.OfType<Bin>().Single();
            m = G.grid.entities.OfType<Machine>().Single();
            Check(put && G.Money == cash && t.rot == 2 && t.Turns == 3 && t.Made == 1 && bin.Gone == 1 && m.OutCell(0) == t.cell && t.OutCell == bin.cell, "volta a pôr-se rodada, com tudo encostado como estava");
            G.RemoveEntity(bin);
            var moved = G.Move(t, C(15, 3), 0) as Turner;
            Check(moved != null && moved.Turns == 3 && moved.Made == 1 && moved.rot == 0 && G.Money == cash + Balance.BinPrice, "muda-se de graça");
            var d2 = JsonUtility.FromJson<FactoryData>(JsonUtility.ToJson(FactoryData.From(G)));
            Check(d2.turners.Count == 1 && d2.turners[0].turns == 3 && d2.turners[0].made == 1 && d2.turners[0].paid == Balance.TurnerPrice, "vai para o ficheiro da fábrica");
            G.RemoveEntity(moved);
            Check(G.Money == cash + Balance.BinPrice + Balance.TurnerPrice, "apagada, devolve o que custou");
        }
    }
}
