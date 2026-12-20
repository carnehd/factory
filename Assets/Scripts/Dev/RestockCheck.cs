using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Repetir a última encomenda e reposição automática: -ensaio-jogo -parte repor.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator Restocking()
        {
            G.simSpeed = 0;
            foreach (var e in G.grid.entities.Where(e => e.Removable).ToList()) G.RemoveEntity(e);
            while (G.orders.Current == G.orders.simple) G.SkipOrder();
            var w = G.warehouse;
            var a = G.accounts;
            RawKind cube = RawForm.Cubo, iron = new RawKind(RawForm.Cubo, Substance.Ferro), bar = new RawKind(RawForm.Barra, Substance.Ferro);
            bool Calm() => !w.yard.Busy && Loads == 0 && w.trucks.TrueForAll(f => f.Load == null);
            void Empty(Shelf s, int keep) { while (s.Count > keep) s.Take(s.Full()).Destroy(); }

            // Comprar.
            SetMoney(1999);
            Check(G.LastOrder == null && !G.Restock && !G.BuyRestock() && G.Money == 1999, "com 1 999 € não se compra");
            SetMoney(-5);
            Check(!G.BuyRestock() && G.Money == -5, "nem em dívida");
            var one = Rack(iron);
            Check(one.least == 0, "uma estante nova não repõe nada");
            G.SetLeast(one, 12);
            SetMoney(100000);
            yield return Run(5);
            Check(w.Outside(iron) == 0 && G.Money == 100000, "sem a melhoria, o mínimo não faz nada");
            int built = a.Today.built, spent = a.Today.material;
            Check(G.BuyRestock() && G.Money == 98000 && a.Today.built == built + 2000 && !G.BuyRestock() && G.Money == 98000, "compra-se uma vez, e fica nas obras do dia");

            // Repor.
            yield return Run(1);
            int cash = 98000 - Balance.RawTotal(iron, 12);
            Check(w.Outside(iron) == 12 && G.Money == cash && a.Today.material == spent + Balance.RawTotal(iron, 12), "vêm 12 com o desconto de 5%, e entram no material do dia");
            Check(G.LastOrder == null, "e não conta como a última encomenda feita à mão");
            int most = 0;
            yield return Run(90, null, () => most = Mathf.Max(most, w.Stocked(iron)));
            Check(w.Stored(iron) == 12 && most == 12 && G.Money == cash && Calm(), $"o que vem a caminho conta: não encomenda duas vezes (no máximo {most})");
            G.SetLeast(one, 0);
            Empty(one, 0);
            yield return Run(5);
            Check(w.Outside(iron) == 0, "com o mínimo a zero, não vem nada");
            G.SetLeast(one, 24);
            yield return Run(250, () => Calm() && w.Stored(iron) >= 24, () => most = Mathf.Max(most, w.Stocked(iron)));
            yield return Run(10, null, () => most = Mathf.Max(most, w.Stocked(iron)));
            Check(w.Stored(iron) == 24 && most == 24 && Loads == 0, $"o mínimo mais alto enche a estante e não passa dela ({w.Stored(iron)} guardados, no máximo {most})");

            // Duas estantes iguais somam-se.
            var two = Rack(iron);
            G.SetLeast(one, 12);
            G.SetLeast(two, 6);
            Empty(one, 18);
            yield return Run(5);
            Check(w.Least(iron) == 18 && w.Outside(iron) == 0, "duas estantes iguais somam o mínimo e o que têm");
            Empty(one, 12);
            yield return Run(1);
            Check(w.Outside(iron) == 12, "e só encomendam quando a soma fica abaixo");
            yield return Run(250, Calm);

            // Mover a estante guarda o mínimo.
            w.FindSpot(out var spot, out int turn);
            int whole = w.Stored(iron), each = two.Count;
            Check(whole == 24 && each > 0 && one.Count < 24, $"há duas com material ({one.Count} e {each})");
            Check(G.Move(two, spot, turn) is Shelf moved && moved.least == 6 && moved.Count == each && w.Stored(iron) == whole, $"mudar a estante de sítio guarda o mínimo e o material ({whole} antes, {w.Stored(iron)} depois)");

            // Sem dinheiro para as contas do dia: não encomenda, e avisa.
            foreach (var s in w.shelves) { G.SetLeast(s, 0); Empty(s, 0); }
            G.SetLeast(one = w.shelves[0], 12);
            two = w.shelves[1];
            SetMoney(a.Due + 40);
            cash = G.Money;
            yield return Run(3);
            Check(w.Outside(iron) == 0 && G.Money == cash && G.RestockNo != null, $"guarda o dinheiro das contas: {G.RestockNo} {w.Outside(iron)} lá fora, {cash} € para {G.Money} €, contas {a.Due} €");
            SetMoney(a.Due + 60);
            yield return Run(1);
            Check(w.Outside(iron) == 6 && !G.InDebt, "com pouco dinheiro vem só uma carga");
            SetMoney(-100);
            yield return Run(90, Calm);
            Empty(one, 0);
            yield return Run(3);
            Check(G.Money <= -100 && w.Outside(iron) == 0 && G.RestockNo != null && G.RestockNo.Contains("dívida"), "em dívida fica parada: " + G.RestockNo);
            SetMoney(100000);
            yield return Run(120, () => Calm() && w.Stored(iron) >= 12);
            Check(w.Stored(iron) >= 12 && G.RestockNo == null, "com dinheiro, volta a repor sozinha");

            // Um material sem dinheiro não prende outro mais barato, e o mais em falta vem primeiro.
            var sand = Rack(RawKind.Sand);
            G.SetLeast(sand, 12);
            Empty(one, 0);
            SetMoney(a.Due + 40);
            yield return Run(2);
            Check(w.Outside(RawKind.Sand) == 12 && w.Outside(iron) == 0, "o dinheiro não chega para o ferro, mas chega para a areia");

            // Pátio cheio.
            SetMoney(100000);
            yield return Run(120, () => Calm() && w.Stored(iron) >= 12 && w.Stored(RawKind.Sand) >= 12);
            for (int i = 0; i < 8; i++) Drop(i, bar);
            Empty(one, 0);
            Empty(two, 0);
            cash = G.Money;
            yield return Run(40);
            Check(G.RestockNo == null && w.Outside(iron) == 0, "com o pátio cheio espera");
            yield return Run(40);
            Check(G.RestockNo != null && G.RestockNo.Contains("pátio cheio") && w.Outside(iron) == 0 && w.yard.Spare == 0, "e avisa se não se esvaziar: " + G.RestockNo);
            G.ReturnRaw(7);
            yield return Run(1);
            Check(w.Outside(iron) == 6 && w.yard.Spare == 0, "só encomenda para os lugares que há");
            foreach (var (bay, l) in w.yard.Landings()) if (l.kind == bar) G.ReturnRaw(bay);
            yield return Run(120, () => Calm() && w.Stored(iron) >= 12);

            // Repetir, guardar e abrir.
            Check(G.OrderRaw(iron, 6) && G.LastOrder == (iron, 6), "a última encomenda fica lembrada");
            Check(!G.OrderRaw(cube, 12) && G.LastOrder == (iron, 6), "uma recusada não conta");
            yield return Run(60, Calm);
            string sheet = Sheet();
            G.Save(true);
            yield return Crash();
            w = G.warehouse;
            a = G.accounts;
            Check(Sheet() == sheet && G.Restock && G.LastOrder == (iron, 6) && w.Least(iron) == 12 && w.Least(RawKind.Sand) == 12, "tudo isto fica guardado. " + Difference(sheet, Sheet()));
            string text = File.ReadAllText(MainFile);
            // A mesma fábrica, guardada antes de haver isto.
            string old = Regex.Replace(Regex.Replace(Regex.Replace(text, "\"repeat\": ?\\[[^\\]]*\\],?", ""), "\"restock\": ?(true|false),?", ""), ",\\s*\"least\": ?\\d+", "");
            File.WriteAllText(MainFile, old);
            while (G.orders.Current == G.orders.simple) G.SkipOrder();
            yield return Crash();
            w = G.warehouse;
            Check(!old.Contains("least") && !old.Contains("restock") && !old.Contains("repeat") && Aside("incompleta") == 0 && w.shelves.Count == 3 && !G.Restock && G.LastOrder == null && w.Least(iron) == 0, "uma fábrica antiga abre sem melhoria, sem mínimos e sem nada para repetir");

            // A linha de exemplo a trabalhar sozinha, sem ninguém encomendar.
            a = G.accounts;
            foreach (var s in w.shelves.ToList()) G.RemoveEntity(s);
            SetMoney(100000);
            G.BuyRestock();
            G.BuildExample();
            while (G.orders.Current == G.orders.simple) G.SkipOrder();
            var rack = w.shelves.First(s => s.kind == cube);
            string[] ways = { "material sem fim", "encomendas à mão, sempre que há menos de 24", "reposição com o mínimo a 24" };
            float[] rate = new float[ways.Length];
            for (int k = 0; k < ways.Length; k++)
            {
                w.Endless = k == 0;
                G.SetLeast(rack, k > 1 ? 24 : 0);
                void Hand() { if (k == 1 && Due50() && w.Stocked(cube) <= 18 && G.RefuseRaw(cube, 6) == null) G.OrderRaw(cube, 6); }
                yield return Run(60, null, Hand);
                int got = Got;
                yield return Run(240, null, Hand);
                rate[k] = (Got - got) / 4f;
                Debug.Log($"[Jogo] linha de exemplo, {ways[k]}: {rate[k]:0.0} peças por minuto");
            }
            // As duas ficam abaixo do material sem fim: é a descarga que não dá mais, com qualquer número de estantes ou empilhadoras.
            Check(rate[2] >= rate[1] * 0.93f && G.RestockNo == null, "a reposição abastece tão bem como encomendar à mão a tempo");

            bool Due50() => G.Steps % 50 == 0;
        }
    }
}
