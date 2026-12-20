using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Material pago: -ensaio-jogo -parte material.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator PaidMaterial()
        {
            G.simSpeed = 0;
            foreach (var e in G.grid.entities.Where(e => e.Removable).ToList()) G.RemoveEntity(e);
            var w = G.warehouse;
            var a = G.accounts;
            RawKind cube = RawForm.Cubo, iron = new RawKind(RawForm.Cubo, Substance.Ferro), bar = new RawKind(RawForm.Barra, Substance.Ferro);

            // A tabela.
            foreach (var m in Warehouse.Materials.Where(m => m != Substance.Areia))
                Debug.Log($"[Jogo] preços, {m}: " + string.Join(", ", Warehouse.Forms.Select(f => $"{RawLoad.FormName(f, m)} {Balance.RawPrice(new RawKind(f, m))} €")));
            Check(Balance.RawPrice(RawKind.Sand) == 3 && Balance.RawPrice(cube) == 4 && Balance.RawPrice(iron) == 8 && Balance.RawPrice(new RawKind(RawForm.Cubo, Substance.Alumínio)) == 10, "um cubo custa 3 € de areia, 4 € de madeira, 8 € de ferro e 10 € de alumínio");
            float whole = PartShape.Raw(cube).volume;
            Check(Warehouse.Forms.All(f => Mathf.Abs(PartShape.Raw(new RawKind(f, Substance.Ferro)).volume / whole - Balance.Size(f)) < 0.02f), "as outras formas pagam-se pelo tamanho que têm. " + string.Join(" ", Warehouse.Forms.Select(f => $"{f} {PartShape.Raw(new RawKind(f, Substance.Ferro)).volume / whole:0.000}")));
            var all = Warehouse.Materials.SelectMany(m => Warehouse.Forms.Select(f => new RawKind(f, m))).ToList();
            Check(all.All(k => Warehouse.Amounts.All(n => Balance.RawTotal(k, n) >= n)), "nenhuma peça custa menos de 1 €, mesmo com desconto");
            Check(Balance.RawTotal(iron, 6) == 48 && Balance.RawTotal(iron, 12) == 91 && Balance.RawTotal(iron, 18) == 137 && Balance.RawTotal(iron, 24) == 173 && Balance.RawTotal(iron, 48) == 326, "o desconto é de 5% em 12, 10% em 24 e 15% em 48");

            // Pagar. Só se encomenda o que já tem estante.
            foreach (var k in new[] { iron, bar, cube }) Check(w.FindSpot(out var free, out int way) && G.PlaceShelf(k, free, way) != null, "há lugar para as estantes");
            SetMoney(1000);
            int built = a.Today.built;
            Check(G.OrderRaw(iron, 12) && G.Money == 909 && w.Outside(iron) == 12, "paga-se ao encomendar");
            Check(a.Today.material == 91 && a.Today.built == built && a.Today.Profit == a.Today.Income - a.Today.Bills - 91, "e aparece nas contas do dia como material, fora das obras");
            SetMoney(50);
            Check(!G.OrderRaw(iron, 12) && G.Money == 50 && w.Outside(iron) == 12 && G.RefuseRaw(iron, 12).Contains("41"), "sem dinheiro não vem nada");
            Check(G.OrderRaw(iron, 6) && G.Money == 2, "mas vem o que o dinheiro paga");

            // Em dívida.
            while (G.orders.Current.title != "Cunha de ferro") G.orders.Skip();
            var o = G.orders.Current;
            SetMoney(-10);
            Check(G.RefuseRaw(iron, 6) != null, "em dívida, o que já vem a caminho conta: não se encomenda mais do que falta");
            Check(!G.OrderRaw(cube, 6) && G.Money == -10 && w.Outside(cube) == 0, "nem outro material");
            yield return Run(60);
            int there = w.Have(iron);
            Check(there == 18, "o que já vinha a caminho chega na mesma");
            while (G.orders.Current.title != "Cruz de ferro") G.orders.Skip();
            o = G.orders.Current;
            Check(o.Uses(bar) == 2 && G.Lacking(bar) == 12, "num pedido de duas peças contam as duas: 4 cruzes, 8 barras, duas cargas");
            Check(!G.OrderRaw(bar, 18) && G.OrderRaw(bar, 12) && G.Money == -10 - Balance.RawTotal(bar, 12) && G.Lacking(bar) == 0 && !G.OrderRaw(bar, 6), "encomenda-se só o que falta, e o custo soma-se à dívida");

            // A encomenda simples.
            int paid = a.Today.material, owed = G.Money;
            G.TakeSimpleOrder();
            yield return Run(1);
            Check(w.Outside(cube) == 24 && G.Money == owed && a.Today.material == paid, "a encomenda simples traz o material, sem pagar");
            G.SkipOrder();
            G.TakeSimpleOrder();
            yield return Run(2);
            Check(w.Outside(cube) == 24 && G.included == 24, "largá-la e voltar não traz mais");
            SetMoney(1500);
            G.BuildExample();
            SetMoney(-200);
            // A linha de exemplo não manda vir mais, porque já há estante.
            int sent = G.included, got = Got, debt = G.Money;
            yield return Run(220, () => Got >= got + 45);
            Check(Got >= got + 45 && G.Wrong == 0 && G.Money == debt + (Got - got) * Balance.SimplePrice && a.Today.material == paid, $"e continua a chegar sozinho enquanto ela se faz: {Got - got} peças, {G.Money} €");
            Check(G.included <= 24 && w.Have(cube) <= 48, "sem encher o armazém");

            // Guardar e abrir.
            string before = Sheet();
            int cash = G.Money, left = G.included, spent = a.Today.material;
            G.Save(true);
            yield return Crash();
            w = G.warehouse;
            a = G.accounts;
            Check(Sheet() == before && G.Money == cash && G.included == left && a.Today.material == spent && spent > 0, "o gasto em material e o que já veio incluído ficam guardados. " + Difference(before, Sheet()));
            // Uma fábrica de antes do material pago.
            string text = File.ReadAllText(MainFile);
            string old = System.Text.RegularExpressions.Regex.Replace(text, "\"(material|included)\": ?\\d+,?", "").Replace(",}", "}");
            old = System.Text.RegularExpressions.Regex.Replace(old, ",\\s*}", "}");
            File.WriteAllText(MainFile, old);
            while (G.orders.Current == G.orders.simple) G.SkipOrder();
            yield return Crash();
            w = G.warehouse;
            a = G.accounts;
            Check(old != text && G.Money == cash && a.Today.material == 0 && w.shelves.Count > 0 && Aside("incompleta") == 0, "uma fábrica antiga abre sem pagar o que já lá está");

            // Tirar uma estante com material.
            foreach (var s in w.shelves.ToList()) G.RemoveEntity(s);
            while (G.orders.Current == G.orders.simple) G.SkipOrder();
            SetMoney(2000);
            w.FindSpot(out var at, out int rot);
            var one = G.PlaceShelf(bar, at, rot);
            w.FindSpot(out at, out rot);
            var two = G.PlaceShelf(bar, at, rot);
            Check(one != null && two != null, "duas estantes de barras");
            one.Add(12);
            two.Add(6);
            G.RemoveEntity(one);
            Check(two.Count == 18 && w.Stored(bar) == 18, "ao tirar uma estante, o material passa para a outra");

            // A previsão.
            w.FindSpot(out at, out rot);
            G.PlaceShelf(iron, at, rot);
            foreach (var (bay, _) in w.yard.Landings()) G.ReturnRaw(bay);
            Check(G.OrderRaw(iron, 24), "encomenda-se mais. " + G.RefuseRaw(iron, 24));
            int today = a.Today.material;
            yield return Pass(a.SecondsLeft);
            var d = a.Past.Last();
            Check(d.material == today && d.Profit == d.Income - d.Bills - d.material && a.Today.material == 0 && a.ExpectedMaterial == Mathf.RoundToInt((float)a.Past.Average(x => x.material)), "o dia fecha com o material no lucro, e a previsão usa os dias anteriores");
        }
    }
}
