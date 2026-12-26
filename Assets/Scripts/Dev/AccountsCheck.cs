using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Dias de jogo e contas (-parte contas).</summary>
    public sealed partial class GameCheck
    {
        static bool Near(double a, double b, double by = 0.001) => Math.Abs(a - b) <= by;

        /// <summary>Anda estes segundos de jogo.</summary>
        static IEnumerator Pass(float seconds)
        {
            long end = G.Steps + Mathf.RoundToInt(seconds / Game.SimStep);
            for (int i = 0; G.Steps < end; i++)
            {
                G.simSpeed = end - G.Steps >= 20 ? 4 : 1;
                G.Simulate(end - G.Steps >= 20 ? 0.05f : Game.SimStep);
                G.simSpeed = 0;
                if (i % 400 == 399) yield return null;
            }
        }

        IEnumerator Bills()
        {
            G.simSpeed = 0;
            foreach (var e in G.grid.entities.Where(e => e.Removable).ToList()) G.RemoveEntity(e);
            var a = G.accounts;
            Check(a.Today.day == 1 && a.Share == 0 && a.Today.Profit == 0 && a.Past.Count == 0, "uma fábrica nova começa no dia 1, sem contas");
            int cells = FactoryGrid.Count(0);
            var r = a.Now();
            Check(Near(r.rent, cells * 0.5) && Near(r.light, cells * 0.2) && Near(r.water, 20) && Near(r.upkeep, 24), $"vazia, paga renda, iluminação, água e as duas empilhadoras: {r.Total} € por dia");

            // Obras: comprar e devolver dá zero, e mudar de sítio não conta.
            int purse = G.Money;
            G.BuildExample();
            Check(G.Money == purse - a.Today.built && a.Today.built > 0, $"as compras entram nas obras do dia ({a.Today.built} €)");
            var m = G.grid.entities.OfType<Machine>().First();
            int built = a.Today.built;
            int belts = G.grid.entities.OfType<Belt>().Count();
            r = a.Now();
            Check(Near(r.upkeep, 24 + belts * 0.4) && Near(r.light, cells * 0.2 + 3 + belts * 0.2), "parada, a linha gasta pouca luz, e a manutenção é só a dos tapetes e das empilhadoras");
            var home = m.center;
            var moved = G.Move(m, new Vector2Int(3, 2), 1);
            Check(moved != null && a.Today.built == built, "mudar de sítio não conta como obra");
            m = (Machine)G.Move(moved, home, 1);
            Check(m != null && a.Today.built == built, "e voltar também não");

            // Em pausa o dia não anda.
            G.simSpeed = 0;
            for (int i = 0; i < 50; i++) G.Simulate(0.05f);
            Check(a.Share == 0, "em pausa o tempo para");
            G.simSpeed = 1;
            G.workshop.Open(m.bp);
            for (int i = 0; i < 30; i++) yield return null;
            Check(G.workshop.IsOpen && a.Share == 0, "na Oficina o tempo para");
            G.workshop.Close();
            float until = Time.realtimeSinceStartup + 5;
            while (a.Share == 0 && Time.realtimeSinceStartup < until) yield return null;
            Check(a.Share > 0, "ao sair da Oficina volta a andar");
            G.simSpeed = 0;

            // Um dia inteiro.
            G.warehouse.Endless = true;
            yield return Pass(a.SecondsLeft - 1);
            Check(a.Today.day == 1 && a.SecondsLeft <= 1, "o dia tem 10 minutos de jogo");
            int expected = a.Today.Bills, before = G.Money;
            purse = 1500 + a.Today.Income - a.Today.built;
            Check(G.Money == purse, "durante o dia o dinheiro só muda com vendas e obras");
            yield return Pass(2);
            var d = a.Past.Last();
            Check(a.Past.Count == 1 && d.day == 1 && a.Today.day == 2, "ao fim de 10 minutos começa o dia 2");
            Check(Mathf.Abs(d.Bills - expected) <= 2 && G.Money == 1500 + d.Income - d.built - d.Bills + a.Today.Income, $"as contas pagam-se no fim do dia: luz {d.Light}, água {d.Water}, manutenção {d.Upkeep}, renda {d.Rent}");
            Check(d.Rent == Mathf.RoundToInt(cells * 0.5f) && d.Water == 20 && Near(d.upkeep, 24 + belts * 0.4, 0.5), "renda, água e manutenção dão o valor certo");
            Check(d.light > cells * 0.2 + 5 && d.light < cells * 0.2 + 30 + belts, "a luz fica entre a linha parada e a linha sempre a trabalhar");
            Check(d.right + d.wrong == G.Delivered + G.Wrong - a.Today.right - a.Today.wrong && d.sales + d.scrap == d.Income && d.Income > 0, $"o dia teve {d.right} peças certas e {d.wrong} erradas, e lucro de {d.Profit} €");
            Check(a.Products.Sum(p => p.count) == G.Delivered && a.Products.Sum(p => p.sales) == d.sales + a.Today.sales, "as vendas por produto batem certo com as da fábrica");

            // A previsão.
            yield return Pass(120);
            int guess = a.Usual().Total, sold = a.ExpectedIncome;
            yield return Pass(a.SecondsLeft);
            d = a.Past.Last();
            Check(d.day == 2 && Mathf.Abs(d.Bills - guess) <= Mathf.Max(4, guess * 0.05f), $"previsão das contas: {guess} €, reais: {d.Bills} €");
            Debug.Log($"[Jogo] vendas previstas aos 2 minutos: {sold} €, reais: {d.Income} €");

            // Os chãos.
            SetMoney(50000);
            var free = new RectInt(0, 0, 6, 3);
            Check(!free.allPositionsWithin.ToArrayOf().Any(c => G.grid[c] != null), "a zona do ensaio está vazia");
            int save = a.Saving(0, new RectInt(0, 0, FactoryGrid.Width, FactoryGrid.Height), 1);
            Check(save == Mathf.RoundToInt((float)(0.1 * (cells * 0.2 + 30 + belts))), $"betão polido na fábrica toda poupa {save} € por dia");
            Check(a.Saving(0, new RectInt(m.cells[0].x, m.cells[0].y, 1, 1), 2) == 4, "resina cinza por baixo de uma máquina poupa 4 € por dia");
            var one = a.Now();
            G.LayFloor(0, free, 1);
            Check(Near(one.light - a.Now().light, 18 * 0.02), "betão polido baixa 10% a iluminação da zona");
            one = a.Now();
            G.LayFloor(0, new RectInt(m.cells[0].x, m.cells[0].y, 1, 1), 2);
            Check(Near(one.upkeep - a.Now().upkeep, 0), "a manutenção do braço não se paga por dia, com ou sem resina");
            one = a.Now();
            G.BuySpace(0, new RectInt(FactoryGrid.Width, 0, 2, FactoryGrid.Height));
            int more = FactoryGrid.Count(0) - cells;
            Check(more > 0 && Near(a.Now().rent - one.rent, more * 0.5), $"mais {more} células sobem a renda {more * 0.5} €");

            // Guardar e abrir.
            yield return Pass(77.7f);
            G.Save(true);
            string was = Sheet();
            yield return Crash();
            Check(was == Sheet() && G.accounts.Past.Count == 2 && G.accounts.Today.day == 3, "abre no mesmo dia e com as mesmas contas. " + Difference(was, Sheet()));
            string text = File.ReadAllText(MainFile);
            int cut = text.IndexOf(",\"accounts\":", StringComparison.Ordinal);
            Check(cut > 0, "as contas vão no ficheiro");
            File.WriteAllText(MainFile, text.Substring(0, cut) + "}");
            yield return Crash();
            Check(G.grid.entities.OfType<Machine>().Count() == 1 && G.accounts.Today.day == 1 && G.accounts.Past.Count == 0, "uma fábrica guardada antes das contas abre inteira, no dia 1");

            // Sem dinheiro para as contas.
            G.warehouse.Endless = true;
            yield return Pass(G.accounts.SecondsLeft - 1);
            SetMoney(0);
            yield return Pass(1);
            int got = G.Delivered + G.Wrong;
            Check(G.Money < 0 && G.accounts.Today.day == 2, $"sem dinheiro a fábrica fica em dívida ({G.Money} €)");
            Check(G.PlaceMachine(G.library.items[0], new Vector2Int(3, 2), 1) == null, "em dívida não se compra");
            yield return Pass(60);
            Check(G.Delivered + G.Wrong > got, "em dívida a linha continua a trabalhar");
        }
    }

    static class RectCells
    {
        public static System.Collections.Generic.List<Vector2Int> ToArrayOf(this RectInt.PositionEnumerator e)
        {
            var all = new System.Collections.Generic.List<Vector2Int>();
            foreach (var c in e) all.Add(c);
            return all;
        }
    }
}
