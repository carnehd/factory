using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Os destinos e as contas do controlo: dois iguais, um cheio, o dinheiro que entra, o histórico, e as fábricas de antes.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator CheckerMoney()
        {
            Clean();
            SetMoney(500000);
            G.ResizeWarehouse(30, 30);
            PartShape Half(float y) => Processor.Apply(Raw(RawForm.Cubo, Substance.Madeira), new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, y, 0.5f) }).main;
            PartShape half = Half(0.5f), low = Half(0.3f);
            string name = G.orders.Models().Find(m => m.Ok(half)).name;
            Checker Put(params int[] to)
            {
                foreach (var e in G.grid.entities.Where(e => e is Belt || e is Checker || e is Bin || e is Turner || e is Crossover || e is Machine).ToArray()) G.RemoveEntity(e);
                var k = G.PlaceChecker(C(10, 12), 1);
                for (int i = 0; i < 3; i++) k.Send(i, to[i]);
                k.AcceptCurrent(false);
                k.Accept(name, true);
                G.PlaceBelts(new List<Vector2Int> { C(5, 12), C(6, 12), C(7, 12), C(8, 12) });
                return k;
            }
            void Lane(Checker k, int exit, int cells, bool bin)
            {
                var o = k.OutCell(exit);
                var d = Dir.Cell(k.Way(exit));
                if (cells > 0) G.PlaceBelts(Enumerable.Range(0, cells).Select(i => o + d * i).ToList());
                if (bin) G.PlaceBin(o + d * cells, 0);
                G.RefreshBelts();
            }
            System.Action Feed(Queue<PartShape> q) => () =>
            {
                var start = (Belt)G.grid[C(5, 12)];
                if (q.Count > 0 && start.on.Count == 0) Give(start, C(5, 12), 1, new PartItem(q.Dequeue(), G.world));
            };
            Queue<PartShape> Many(PartShape s, int n) => new Queue<PartShape>(Enumerable.Repeat(s, n));

            // Dois tapetes para o mesmo sítio.
            foreach (var (a, b) in new[] { (0, 1), (1, 2), (0, 2) })
            {
                int other = 3 - a - b;
                var to = new int[3];
                (to[a], to[b], to[other]) = (Checker.Sell, Checker.Sell, Checker.Wrong);
                var k = Put(to);
                for (int i = 0; i < 3; i++) Lane(k, i, 3, true);
                yield return Run(40, () => k.By.Sum() == 10, Feed(Many(half, 10)));
                Check(k.By[a] == 5 && k.By[b] == 5, $"duas saídas para vender ({ExitName(a)} e {ExitName(b)}): {k.By[a]} e {k.By[b]}");
                // Uma cheia: vão todas pela outra.
                foreach (var (full, free) in new[] { (a, b), (b, a) })
                {
                    k = Put(to);
                    Lane(k, full, 1, false);
                    Lane(k, free, 3, true);
                    Lane(k, other, 3, true);
                    // Uma pode ficar no tapete do lado da própria máquina, à espera de lugar: não tapa as outras.
                    yield return Run(60, () => k.By.Sum() == 11, Feed(Many(half, 12)));
                    Check(k.By.Sum() + k.Riding.Count() == 12 && k.By[free] >= 9 && k.Riding.Count() <= 1, $"com a saída {Checker.Sides[full]} cheia, vão pela outra: {k.By[full]} e {k.By[free]}, e {k.Riding.Count()} de lado à espera");
                }
            }

            // Onde acaba a linha.
            {
                var k = Put(0, 1, 2);
                Check(k.End(0) == LineEnd.Nada && !k.Fitted(0) && k.Missing == Checker.Sell && G.hud.WalkState(k) == "Falta um tapete para vender", "sem tapetes: " + G.hud.WalkState(k));
                Lane(k, 0, 3, false);
                Check(k.End(0) == LineEnd.Nada && k.Fitted(0) && k.Missing == Checker.Wrong, "um tapete solto não acaba em lado nenhum; " + G.hud.WalkState(k));
                k.Keep(name, 3);
                Check(k.Missing == Checker.Stock, "com peças para guardar, falta o do armazém");
                G.PlaceTurner(1, C(14, 12), 1);
                G.PlaceBelts(new List<Vector2Int> { C(15, 12), C(16, 12) });
                G.PlaceBin(C(17, 12), 0);
                Check(k.End(0) == LineEnd.Triturador, "segue por uma máquina de rodar até ao triturador");
                G.PlaceBelts(new List<Vector2Int> { C(12, 12), C(12, 13) });
                Check(k.End(0) == LineEnd.NãoSeSabe || !(G.grid[C(12, 12)] is Belt { SingleOut: -1 }), $"se se divide, não diz nada: {k.End(0)}");
                k = Put(0, 1, 2);
                Lane(k, 0, 3, false);
                G.PlaceMachine(ReachTrial.Make("Outra", 0, new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, 0.5f, 0.5f) }), C(14, 12), 1);
                Check(G.grid[C(14, 12)] is Machine && k.End(0) == LineEnd.NãoSeSabe, "se entra noutra máquina, também não");
            }

            // O dinheiro: só o que a saída dos camiões paga, e uma vez.
            {
                var k = Put(0, 1, 2);
                var end = Delivery.In - Dir.Cell(Delivery.Way);
                InspectorTrial.Line(G, C(11, 12), C(end.x, 12), end, Delivery.In);
                Lane(k, 1, 6, false);
                Lane(k, 2, 3, true);
                Check(k.End(0) == LineEnd.Camiões, $"acaba na saída dos camiões: {k.End(0)}, entra-se em {Delivery.In} com sentido {Delivery.Way}, vindo de {end}; aí está {G.grid[end]?.GetType().Name ?? "nada"} e em {C(end.x, 12)} {G.grid[C(end.x, 12)]?.GetType().Name ?? "nada"}");
                k.Keep(name, 3);
                int before = G.Money, sent = 14;
                var q = new Queue<PartShape>(Enumerable.Range(0, sent).Select(i => i % 4 == 3 ? low : half));
                yield return Run(120, () => k.log.Count(false, 0) + k.log.Count(false, 1) + k.log.Count(false, 2) == sent, Feed(q));
                int came = G.Money - before;
                Check(k.log.Count(false, 0) == 8 && k.log.Count(false, 1) == 3 && k.log.Count(false, 2) == 3 && came > 0 && k.log.Won(false) == came && k.log.Won(true) == came && k.log.last.Sum(e => e.money) == came,
                    $"{k.log.Count(false, 0)} vendidas, {k.log.Count(false, 1)} guardadas, {k.log.Count(false, 2)} no lixo: a página diz {k.log.Won(false)} € e entraram {came} €");
                Check(k.log.last.Where(e => e.to == Checker.Wrong).All(e => e.why.StartsWith("Forma errada") && e.kind.name == name), "as do lixo dizem o motivo e a peça com que se parecem");

                // O tapete do lixo a dar para os camiões: conta como lixo, com o que a sucata pagou.
                (before, came) = (G.Money, k.log.Won(false));
                k.Send(0, Checker.Wrong);
                k.Send(2, Checker.Sell);
                yield return Run(60, () => k.log.last.Count(e => e.money == Game.ScrapPrice && e.to == Checker.Wrong) == 2, Feed(Many(low, 2)));
                Check(G.Money - before == 2 * Game.ScrapPrice && k.log.Won(false) - came == G.Money - before && k.log.Count(false, Checker.Wrong) == 5, $"as erradas que vão para os camiões rendem a sucata, {G.Money - before} €, e a página diz o mesmo");

                // Mudar de sítio com peças a caminho: ainda contam quando chegam.
                (before, came) = (G.Money, k.log.Won(false));
                k.Send(0, Checker.Sell);
                k.Send(2, Checker.Wrong);
                yield return Run(30, () => k.By[0] >= 11, Feed(Many(half, 1)));
                k = G.Move(k, C(10, 20), 1) as Checker ?? k;
                yield return Run(40, () => G.Money > before);
                Check(G.Money > before && k.log.Won(false) - came == G.Money - before, $"mudado de sítio com uma peça a caminho, a venda conta na mesma: {G.Money - before} €");

                // Outro dia.
                int all = k.log.Won(true), sold = k.log.Count(true, 0);
                int day = G.accounts.Today.day;
                G.accounts.Today.day = day + 1;
                k.log.Roll();
                Check(k.log.Won(false) == 0 && k.log.Count(false, 0) == 0 && k.log.Won(true) == all && k.log.Count(true, 0) == sold, "num dia novo, hoje começa do zero e o total fica");
                G.accounts.Today.day = day;
                k.log.Roll();

                // O histórico guarda 100, e o total não se perde.
                for (int i = 0; i < 130; i++) k.log.Out(new CheckerLog.Ticket { to = i % 2 + 1, shape = low, name = name, why = "Forma errada: teste" });
                Check(k.log.last.Count == 100 && k.log.Count(false, 1) + k.log.Count(false, 2) == 130, "guarda as últimas 100, e conta as 130");
                // Uma que já saiu da lista e só agora se vende não estraga as contas.
                var late = new CheckerLog.Ticket { to = Checker.Stock, shape = half, name = name };
                k.log.Out(late);
                for (int i = 0; i < 110; i++) k.log.Out(new CheckerLog.Ticket { to = Checker.Wrong, shape = low, name = name });
                int kept = k.log.Count(false, 1);
                k.log.End(late, Checker.Sell, 24, null);
                Check(k.log.Count(false, 1) == kept - 1 && k.log.Won(false) == 24, "uma guardada que acaba vendida passa de um lado para o outro");
                string text = JsonUtility.ToJson(k.Data(default));
                var back = new Checker(JsonUtility.FromJson<FactoryData.CheckerData>(text), C(22, 20), 1, G.world);
                Check(JsonUtility.ToJson(back.Data(default)) == text && back.log.last.Count == 100, $"guarda-se e abre igual, com as 100: {text.Length / 1024f:0.0} KB");
                back.OnRemoved();
                Object.Destroy(back.go);

                // Uma fábrica de antes: os destinos de sempre, e as contas velhas no total.
                var old = new Checker(JsonUtility.FromJson<FactoryData.CheckerData>("{\"cell\":{\"x\":0,\"y\":0},\"rot\":1,\"paid\":300,\"id\":0,\"sold\":7,\"stocked\":3,\"wrong\":2,\"current\":true,\"wants\":[{\"name\":\"Rampa\",\"stock\":5,\"sent\":3}]}"), C(22, 24), 1, G.world);
                Check(old.Dest(0) == Checker.Sell && old.Dest(1) == Checker.Stock && old.Dest(2) == Checker.Wrong && old.log.Count(true, 0) == 7 && old.log.Count(true, 1) == 3 && old.log.Count(true, 2) == 2
                    && old.log.Count(false, 0) == 0 && old.log.Won(true) == 0 && old.wants[0].stock == 5 && old.wants[0].sent == 3, "um controlo de antes abre com em frente vender, à esquerda armazém e à direita lixo, e as contas dele no total");
                Object.Destroy(old.go);
            }
        }

        static string ExitName(int k) => k == 0 ? "em frente" : k == 1 ? "à esquerda" : "à direita";
    }
}
