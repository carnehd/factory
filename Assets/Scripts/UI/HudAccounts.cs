using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Janela das Contas: o dia de hoje, a previsão para amanhã, os dias anteriores e o que rende cada produto.</summary>
    public sealed partial class Hud
    {
        static string Signed(int v) => (v > 0 ? "+" : "") + Ui.Euro(v);

        static readonly (string name, string icon, string colour, Func<DayData, int> of, Func<Accounts.Rates, double> rate)[] bills =
        {
            ("Luz", "bolt", "bill-light", d => d.Light, r => r.light),
            ("Água", "drop", "bill-water", d => d.Water, r => r.water),
            ("Manutenção", "wrench", "bill-upkeep", d => d.Care, r => r.upkeep),
            ("Renda", "home", "bill-rent", d => d.Rent, r => r.rent)
        };

        void BuildAccounts()
        {
            var body = Frame("Contas", "Hoje", "Dias", "Produtos");
            if (tab == 1) DaysTab(body); else if (tab == 2) ProductsTab(body); else TodayTab(body);
        }

        /// <summary>Um valor que fica vermelho quando é negativo.</summary>
        static Label LiveMoney(List<Action> live, Func<int> value, params string[] classes)
        {
            var l = LiveText(live, () => Signed(value()), classes);
            void Colour() => l.EnableInClassList("below", value() < 0);
            Colour();
            live.Add(Colour);
            return l;
        }

        void TodayTab(VisualElement body)
        {
            var a = game.accounts;
            var big = Ui.Box("order-big", "day-big");
            big.Add(LiveText(windowLive, () => "Dia " + a.Today.day, "big-title"));
            big.Add(LiveMoney(windowLive, () => a.Today.Profit, "day-profit"));
            big.Add(Ui.Text("Lucro de hoje", "muted"));
            if (game.InDebt) big.Add(DebtBox());
            big.Add(Ui.Box("grow"));
            var pieces = Ui.Box("row", "between");
            pieces.Add(LiveText(windowLive, () => a.Today.right + " certas", "value"));
            pieces.Add(LiveText(windowLive, () => a.Today.wrong + " erradas", "value"));
            big.Add(pieces);
            big.Add(Ui.Box("day-gap"));
            var left = Ui.Box("row", "between");
            left.Add(Ui.Text("Fim do dia", "muted"));
            left.Add(LiveText(windowLive, () => $"{a.SecondsLeft / 60}:{a.SecondsLeft % 60:00}", "value"));
            big.Add(left);
            big.Add(LiveBox(windowLive, () => ((int)(a.Share * 200)).ToString(), () => Ui.Bar(a.Share)));
            body.Add(big);

            var rows = Ui.Box("column", "grow");
            VisualElement Line(string icon, string colour, string name, Func<int> value, Func<string> under = null)
            {
                var r = Ui.Box("row", "list-row", "bill-row");
                var dot = Ui.Box("bill-dot", colour);
                dot.Add(new Icon(icon, 26));
                r.Add(dot);
                var n = Ui.Box("names");
                n.Add(Ui.Text(name, "row-name"));
                if (under != null) n.Add(LiveText(windowLive, under, "muted"));
                r.Add(n);
                r.Add(Ui.Box("grow"));
                r.Add(LiveMoney(windowLive, value, "bill-value"));
                rows.Add(r);
                return r;
            }
            Line("coin", "bill-in", "Vendas", () => a.Today.Income);
            Line("box", "bill-material", "Material", () => -a.Today.material, () => a.Today.material < 0 ? "Cargas devolvidas" : "Pago ao encomendar");
            foreach (var b in bills)
            {
                var bb = b;
                var line = Line(b.icon, b.colour, b.name, () => -bb.of(a.Today), () => $"{Ui.Euro((int)Math.Round(bb.rate(a.Usual())))} por dia");
                if (b.icon != "bolt") continue;
                var cut = Ui.Button("Desligar uma zona", () => game.build.SetMode(BuildMode.Power), "small");
                cut.name = "power-zone";
                line.Insert(line.childCount - 1, cut);
            }
            body.Add(rows);

            var next = Ui.Box("inner", "next-orders");
            next.Add(Ui.Text("Amanhã", "title"));
            void Fact(string name, Func<int> value)
            {
                var r = Ui.Box("row", "between", "fact");
                r.Add(Ui.Text(name, "muted"));
                r.Add(LiveMoney(windowLive, value, "value"));
                next.Add(r);
            }
            Fact("Vendas", () => a.ExpectedIncome);
            Fact("Material", () => -a.ExpectedMaterial);
            Fact("Contas", () => -a.Usual().Total - a.ExpectedParts);
            Fact("Lucro", () => a.ExpectedIncome - a.ExpectedMaterial - a.Usual().Total - a.ExpectedParts);
            next.Add(Ui.Box("grow"));
            next.Add(Ui.Text("No fim do dia", "title"));
            Fact("A pagar", () => -a.Today.Bills);
            Fact("Obras de hoje", () => -a.Today.built);
            body.Add(next);
        }

        /// <summary>Em dívida: o que muda e como se sai dela.</summary>
        VisualElement DebtBox()
        {
            var box = Ui.Box("debt-box");
            box.Add(LiveText(windowLive, () => $"Em dívida: faltam {Ui.Euro(Math.Max(0, -game.Money))}", "value"));
            box.Add(Ui.Text("A fábrica continua a trabalhar, mas só voltas a comprar depois de pagar, tirando o material que falta para o pedido atual. Podes apagar máquinas e receber o dinheiro de volta.", "wrap", "debt-text"));
            if (game.orders.Current != game.orders.simple)
            {
                var simple = Ui.Button("Fazer a encomenda simples", game.TakeSimpleOrder, "small");
                simple.name = "debt-simple";
                box.Add(simple);
            }
            return box;
        }

        void DaysTab(VisualElement body)
        {
            var past = game.accounts.Past;
            var all = Ui.Box("column", "grow");
            body.Add(all);
            if (past.Count == 0) { all.Add(Ui.Text("O primeiro dia ainda não acabou.", "muted")); return; }
            // Entrou e saiu nos últimos dias, lado a lado.
            var last = past.Skip(Mathf.Max(0, past.Count - 12)).ToList();
            float most = Mathf.Max(1, last.Max(d => Mathf.Max(d.Income, d.Bills + d.material + d.parts)));
            var chart = Ui.Box("row", "inner", "day-chart");
            foreach (var d in last)
            {
                var col = Ui.Box("day-col");
                var profit = Ui.Text(Signed(d.Profit), "value", "day-col-value");
                profit.EnableInClassList("below", d.Profit < 0);
                col.Add(profit);
                var bars = Ui.Box("row", "day-bars");
                foreach (var (v, c) in new[] { (d.Income, "day-in"), (d.Bills + d.material + d.parts, "day-out") })
                {
                    var bar = Ui.Box("day-bar", c);
                    bar.style.height = Length.Percent(Mathf.Max(1.5f, 100 * v / most));
                    bars.Add(bar);
                }
                col.Add(bars);
                col.Add(Ui.Text("Dia " + d.day, "muted", "day-col-name"));
                chart.Add(col);
            }
            all.Add(chart);
            var head = Ui.Box("row", "day-row", "day-head");
            foreach (string t in new[] { "", "Vendas", "Material", "Luz", "Água", "Manutenção", "Renda", "Lucro", "Obras" }) head.Add(Ui.Text(t, "muted", "day-cell"));
            all.Add(head);
            var list = Scroll("grow");
            all.Add(list);
            for (int i = past.Count - 1; i >= 0; i--)
            {
                var d = past[i];
                var r = Ui.Box("row", "day-row");
                r.Add(Ui.Text("Dia " + d.day, "value", "day-cell"));
                foreach (int v in new[] { d.Income, -d.material, -d.Light, -d.Water, -d.Care, -d.Rent, d.Profit, -d.built })
                {
                    var t = Ui.Text(v == 0 ? "0 €" : Ui.Euro(v), "value", "day-cell");
                    t.EnableInClassList("below", v == d.Profit && v < 0);
                    r.Add(t);
                }
                list.Add(r);
            }
        }

        void ProductsTab(VisualElement body)
        {
            var list = Scroll("grow");
            body.Add(list);
            var all = game.accounts.Products.OrderByDescending(p => p.sales).ToList();
            if (all.Count == 0) list.Add(Ui.Text("Ainda não vendeste nada.", "muted"));
            foreach (var p in all)
            {
                var o = game.orders.Find(p.title);
                VisualElement pic;
                if (o != null) pic = Pic(thumbs.Part(o.title, o.target), null, "small-pic");
                else { pic = Ui.Box("bill-dot", "bill-in", "product-dot"); pic.Add(new Icon("box", 34)); }
                var r = Row(pic, false, null);
                r.Add(Names(p.title, p.count == 1 ? "1 peça" : p.count + " peças"));
                var mid = Ui.Box("grow", "order-progress");
                mid.Add(Ui.Bar(p.sales / (float)Mathf.Max(1, all[0].sales)));
                r.Add(mid);
                r.Add(Ui.Text(Ui.Euro(Mathf.RoundToInt(p.sales / (float)p.count)) + " cada", "muted", "product-each"));
                r.Add(Ui.Text(Ui.Euro(p.sales), "bill-value"));
                list.Add(r);
            }
        }
    }
}
