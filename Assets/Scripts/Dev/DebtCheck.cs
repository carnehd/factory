using System.Collections;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Dívida, encomenda simples e zonas desligadas (-parte divida).</summary>
    public sealed partial class GameCheck
    {
        IEnumerator Debt()
        {
            G.simSpeed = 0;
            foreach (var e in G.grid.entities.Where(e => e.Removable).ToList()) G.RemoveEntity(e);
            SetMoney(1500);
            G.BuildExample();
            G.warehouse.Endless = true;
            var m = G.grid.entities.OfType<Machine>().First();
            var a = G.accounts;

            // O aviso antes de comprar.
            int due = a.Due;
            Check(Mathf.Abs(due - a.Usual().Total) <= 1 && due > 100, $"no princípio do dia, as contas de hoje são as de um dia inteiro: {due} €");
            SetMoney(due + 200);
            Check(G.Tight(200) == null && G.Tight(201) != null && G.Tight(0) == null && G.Tight(due + 201) == null, "avisa só as compras que deixam menos do que as contas de hoje");

            // O que se pode e não se pode fazer em dívida.
            SetMoney(-50);
            int things = G.grid.entities.Count, cells = FactoryGrid.Count(0);
            Check(G.InDebt && G.PlaceMachine(G.library.items[0], new Vector2Int(3, 2), 1) == null && !G.LayFloor(0, new RectInt(3, 2, 2, 2), 1) && !G.BuySpace(0, new RectInt(FactoryGrid.Width, 0, 1, 3)), "em dívida não se compram máquinas, chão nem espaço");
            G.PlaceBelts(new[] { new Vector2Int(4, 3), new Vector2Int(5, 3) });
            Check(G.grid.entities.Count == things && FactoryGrid.Count(0) == cells && G.Money == -50, "nem tapetes, e nada se perde ao tentar");
            var moved = G.Move(m, new Vector2Int(3, 2), 1);
            m = (Machine)G.Move(moved, new Vector2Int(9, 7), 1);
            Check(m != null && G.Money == -50, "mas pode mudar-se uma máquina de sítio");
            int back = G.grid[new Vector2Int(4, 7)].Refund;
            G.RemoveEntity(G.grid[new Vector2Int(4, 7)]);
            Check(back == Belt.Price && G.Money == -50 + back, "e apagar devolve o dinheiro");
            int before = G.warehouse.Outside(RawForm.Cubo);
            G.warehouse.Order(RawForm.Cubo, 12);
            Check(G.warehouse.Outside(RawForm.Cubo) > before, "o material continua a chegar");
            SetMoney(5);
            G.PlaceBelts(new[] { new Vector2Int(3, 7), new Vector2Int(4, 7), new Vector2Int(5, 7) });
            Check(G.Money == 0 && !G.InDebt && G.grid[new Vector2Int(4, 7)] is Belt, "sem dívida volta a comprar-se");

            // A encomenda simples.
            while (G.orders.Current.title != "Rampa") G.orders.Skip();
            var ramp = G.orders.Current;
            G.Deliver(ramp.target);
            G.Deliver(ramp.target);
            G.orders.TakeSimple();
            var simple = G.orders.Current;
            Check(simple == G.orders.simple && simple.raw == (RawKind)RawForm.Cubo && G.orders.Upcoming.First() == ramp && ramp.delivered == 2, "a encomenda simples entra já, e o pedido a meio fica à espera");
            G.orders.TakeSimple();
            Check(G.orders.Upcoming.Count(o => o == ramp) == 1, "escolhê-la duas vezes não estraga a fila");
            int right = G.Delivered, done = G.orders.done.Count;
            SetMoney(-100);
            yield return Pass(60);
            int got = G.Delivered - right;
            Check(got > 25 && G.Money == -100 + got * simple.price, $"a linha com uma só lâmina ganha com ela: {got} peças num minuto");
            Check(!G.InDebt && G.orders.Current == simple && G.orders.done.Count == done && simple.delivered == got % simple.quantity, "repete-se até a dívida estar paga, sem encher a lista dos pedidos feitos");
            Check(a.Products.Any(p => p.title == simple.title && p.count == got), "e aparece nas vendas por produto");

            // Sem juros: ao fim do dia em dívida só saem as contas.
            foreach (var b in G.grid.entities.OfType<Belt>().Where(b => b.cell.x == 4).ToList()) G.RemoveEntity(b);
            yield return Pass(30);
            SetMoney(-1000);
            yield return Pass(a.SecondsLeft);
            var day = a.Past.Last();
            int owed = G.Money;
            Check(owed == -1000 - day.Bills, $"as contas do dia somam-se à dívida ({owed} €)");
            yield return Pass(a.SecondsLeft);
            Check(G.Money == owed - a.Past.Last().Bills, "e não há juros");
            SetMoney(500);
            G.PlaceBelts(new[] { new Vector2Int(3, 7), new Vector2Int(4, 7), new Vector2Int(5, 7) });

            // Desligar uma zona.
            yield return Pass(40);
            var zone = new RectInt(8, 6, 3, 3);
            var lit = a.Now();
            int made = m.Made, most = a.PowerOf(0, zone);
            Check(Near(most, 9 * 0.2 + 30 + 3, 1), $"a zona da máquina gasta até {most} € por dia");
            Check(G.SwitchPower(0, zone, false) && !G.SwitchPower(0, zone, false), "a zona desliga-se uma vez");
            Check(m.off && G.grid[new Vector2Int(8, 7)].off && !G.grid[new Vector2Int(7, 7)].off, "para o que está dentro e mais nada");
            yield return Pass(5);
            made = m.Made;
            int sold = G.Delivered + G.Wrong;
            yield return Pass(20);
            sold = G.Delivered + G.Wrong;
            var spot = G.world.Cast<Transform>().Where(t => t.name == "Peça").Select(t => t.position).ToList();
            yield return Pass(60);
            Check(m.Made == made && G.Delivered + G.Wrong == sold, "a máquina para e deixa de sair seja o que for");
            Check(spot.Count > 5 && spot.SequenceEqual(G.world.Cast<Transform>().Where(t => t.name == "Peça").Select(t => t.position)), $"as {spot.Count} peças ficam onde estavam");
            var dim = a.Now();
            Check(Near(dim.upkeep, lit.upkeep) && Near(dim.rent, lit.rent) && dim.light < lit.light - 9 * 0.2, $"gasta menos luz ({lit.light:0} para {dim.light:0} €) e paga a mesma manutenção e renda");
            G.power.Switch(0, new RectInt(0, 0, FactoryGrid.Width, FactoryGrid.Height), false);
            Check(Near(a.Now().light, 0) && Near(a.Now().water, 20), "com tudo desligado não há luz a pagar");
            G.power.Switch(0, new RectInt(0, 0, FactoryGrid.Width, FactoryGrid.Height), true);
            Check(!G.power.Any && !G.grid.entities.Any(e => e.off), "volta tudo a ligar-se");
            yield return Pass(60);
            Check(m.Made > made + 10 && G.Delivered + G.Wrong > sold + 10, "e a linha continua de onde estava");

            // Um ramo desligado não tapa a linha que continua ligada.
            G.warehouse.Endless = true;
            G.PlaceBelts(Way(new Vector2Int(5, 7), new Vector2Int(5, 10), new Vector2Int(12, 10), new Vector2Int(12, 7)), true);
            yield return Pass(40);
            for (int i = 0; i < 12; i++)
            {
                G.SwitchPower(0, new RectInt(5, 9, 8, 3), false);
                yield return Pass(3);
                sold = G.Delivered + G.Wrong;
                yield return Pass(20);
                if (G.Delivered + G.Wrong <= sold + 4) break;
                G.SwitchPower(0, new RectInt(5, 9, 8, 3), true);
                yield return Pass(3.07f + i * 0.13f);
                sold = -1;
            }
            Check(sold == -1, "desligar um ramo a meio, 12 vezes, nunca para a linha principal");

            // Guardar e abrir.
            G.SwitchPower(0, zone, false);
            simple.delivered = 3;
            SetMoney(-77);
            G.Save(true);
            string was = Sheet();
            yield return Crash();
            Check(was == Sheet() && G.InDebt && G.orders.Current == G.orders.simple && G.grid[new Vector2Int(9, 7)].off, "abre em dívida, com a zona desligada e a encomenda simples a meio. " + Difference(was, Sheet()));
            G.orders.Skip();
            Check(G.orders.Current.title == "Rampa" && G.orders.Current.delivered == 2, "e o pedido que estava à espera volta como estava");
            G.GiveSpace(0, new RectInt(0, 0, 1, 1));
            Check(G.power.Cells.All(FactoryGrid.Inside), "as zonas desligadas ficam sempre dentro da fábrica");
        }
    }
}
