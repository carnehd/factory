using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>As páginas escuras com moldura amarela: Contas, Material, Entrada e Melhorias. O aspeto é o do documento "Factory: páginas e funcionalidades".</summary>
    public sealed partial class Hud
    {
        static readonly Color Orange = new Color32(0xD9, 0x5B, 0x26, 255), Gain = new Color32(0x6B, 0xD3, 0x7E, 255), Lit = new Color32(0x4A, 0x42, 0x2A, 255);

        (float wide, float tall) SizeOf(Window w) => w switch { Window.Order => (ordersMany ? 1200 : 940, ordersMany ? 500 : 0), Window.Upgrades => (900, 0), Window.Machine or Window.Improve => (1240, 0), Window.Parts => (1330, 0), Window.Entry => (1120, 500), Window.Material => (1200, 492), _ => (1200, 540) };

        /// <summary>A moldura de uma página: o título, os separadores, o que vier à direita e o X. Devolve o corpo, em linha.</summary>
        VisualElement Page(string title, string[] tabs = null, VisualElement after = null, VisualElement right = null)
        {
            var head = Line();
            (head.style.height, head.style.flexShrink, head.style.marginBottom) = (42, 0, 10);
            if (title != null)
            {
                var t = Say(title, 24);
                (t.style.unityFontStyleAndWeight, t.style.marginRight) = (FontStyle.Bold, 20);
                head.Add(t);
            }
            for (int i = 0; tabs != null && i < tabs.Length; i++)
            {
                int ii = i;
                var b = Choice("tab-" + i, tab == i, () => { (tab, listPage) = (ii, 0); Rebuild(); }, Slab, SlabOver, 40, 15, 5);
                b.style.marginRight = 6;
                b.Add(Say(tabs[i], 18));
                head.Add(b);
            }
            if (after != null) head.Add(after);
            var gap = new VisualElement();
            gap.style.flexGrow = 1;
            head.Add(gap);
            if (right != null) head.Add(right);
            head.Add(Leave());
            window.Add(head);
            var body = Ui.Box("row");
            (body.style.flexGrow, body.style.flexShrink, body.style.alignItems, body.style.minHeight) = (1, 1, Align.Stretch, 0);
            window.Add(body);
            return body;
        }

        VisualElement Leave(Action how = null)
        {
            var x = Tap("window-close", how ?? (opened is Window.Machine or Window.Improve ? LeaveMachine : () => Open(Window.None)), Panel, Inset, 6);
            (x.style.width, x.style.height, x.style.marginLeft, x.style.flexShrink) = (40, 40, 8, 0);
            x.Add(new Icon("x", 24));
            return x;
        }

        /// <summary>Uma coluna de uma página, com ou sem fundo.</summary>
        static VisualElement Column(VisualElement to, float wide, bool back, float after = 0)
        {
            var c = Ui.Box();
            if (wide > 0) (c.style.width, c.style.flexShrink) = (wide, 0);
            else (c.style.flexGrow, c.style.flexShrink, c.style.flexBasis) = (1, 1, 0);
            c.style.marginRight = after;
            if (back)
            {
                (c.style.backgroundColor, c.style.paddingLeft, c.style.paddingRight, c.style.paddingTop, c.style.paddingBottom) = (Inset, 16, 16, 12, 12);
                Round(c, 6);
            }
            to.Add(c);
            return c;
        }

        /// <summary>Uma miniatura sem o fundo azul das janelas antigas.</summary>
        static VisualElement Bare(VisualElement pic)
        {
            pic.AddToClassList("piece-pic");
            pic.style.backgroundColor = Color.clear;
            pic.style.position = Position.Relative;
            pic.style.left = pic.style.right = pic.style.top = pic.style.bottom = StyleKeyword.Auto;
            (pic.style.minWidth, pic.style.maxWidth) = (0, StyleKeyword.None);
            return pic;
        }

        static Label Big(string text, float size, Color? colour = null)
        {
            var l = Say(text, size, colour);
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            return l;
        }

        static VisualElement Rule()
        {
            var r = Ui.Box();
            (r.style.height, r.style.backgroundColor, r.style.marginTop, r.style.marginBottom, r.style.flexShrink) = (1, new Color(1, 1, 1, 0.14f), 9, 9, 0);
            return r;
        }

        /// <summary>Nome à esquerda e número à direita.</summary>
        static Label Fact(VisualElement to, string name, string value, Color? colour = null, float gap = 3)
        {
            var r = Line();
            (r.style.justifyContent, r.style.marginTop, r.style.marginBottom) = (Justify.SpaceBetween, gap, gap);
            r.Add(Say(name, 16, Faint));
            var v = Big(value, 17, colour);
            r.Add(v);
            to.Add(r);
            return v;
        }

        /// <summary>Um valor que muda sozinho.</summary>
        Label Live(Label l, Func<string> text, Func<Color> colour = null)
        {
            void See()
            {
                string now = text();
                if (l.text != now) l.text = now;
                if (colour != null) l.style.color = colour();
            }
            See();
            windowLive.Add(See);
            return l;
        }

        static VisualElement Bar(Color colour, float tall, float share, bool track)
        {
            var bar = Ui.Box();
            (bar.style.height, bar.style.overflow, bar.style.flexShrink) = (tall, Overflow.Hidden, 0);
            if (track) bar.style.backgroundColor = new Color(1, 1, 1, 0.16f);
            var fill = Ui.Box();
            fill.name = "fill";
            (fill.style.height, fill.style.backgroundColor, fill.style.width) = (tall, colour, Length.Percent(Mathf.Clamp01(share) * 100));
            Round(bar, track ? tall / 2 : 2);
            Round(fill, track ? tall / 2 : 2);
            bar.Add(fill);
            return bar;
        }

        static VisualElement PageButton(string id, string icon, string text, Action click, Color back, bool works = true, float tall = 44)
        {
            var b = Tap(id, click, back, back == Gold ? GoldOver : back == Slab ? SlabOver : back, 6, works);
            (b.style.height, b.style.paddingLeft, b.style.paddingRight, b.style.color) = (tall, 14, 16, back == Gold ? Panel : Words);
            if (icon != null) b.Add(Mark(icon, 17, 9));
            b.Add(Big(text, 18));
            return b;
        }

        static string Pay(int v) => (v > 0 ? "+" : v < 0 ? "−" : "") + Ui.Euro(Math.Abs(v));

        // ---------- Contas ----------

        /// <summary>O dia escolhido no gráfico, a contar do primeiro, e a página da lista dos produtos.</summary>
        int dayPick = -1, listPage;

        void BuildAccounts()
        {
            if (tab == 2) { ProductsTab(); return; }
            var body = Page("Contas", new[] { "Hoje", "Dias", "Produtos" });
            if (tab == 1) DaysTab(body); else TodayTab(body);
        }

        void TodayTab(VisualElement body)
        {
            var a = game.accounts;
            var side = Column(body, 292, true, 12);
            side.name = "day-side";
            Color Good(int v) => v < 0 ? Wrong : Gain;
            if (game.InDebt)
            {
                side.Add(Say("Em dívida: faltam", 16, Faint));
                Live(Add2(side, Big("", 40, Wrong)), () => Ui.Euro(Math.Max(0, -game.Money)));
                var say = Say("A fábrica continua a trabalhar. Só voltas a comprar depois de pagar, menos o material do pedido atual. Podes vender máquinas e receber o dinheiro de volta.", 16);
                (say.style.whiteSpace, say.style.marginTop) = (WhiteSpace.Normal, 6);
                side.Add(say);
                if (game.orders.Current != game.orders.simple)
                {
                    var b = PageButton("debt-simple", null, "Fazer a encomenda simples", game.TakeSimpleOrder, Gold);
                    (b.style.marginTop, b.style.paddingLeft, b.style.paddingRight) = (10, 6, 6);
                    side.Add(b);
                }
            }
            else
            {
                side.Add(Say("Lucro de hoje", 16, Faint));
                Live(Add2(side, Big("", 40)), () => Pay(a.Today.Profit), () => Good(a.Today.Profit)).name = "day-profit";
            }
            side.Add(Rule());
            var day = Line();
            day.style.justifyContent = Justify.SpaceBetween;
            Live(Add2(day, Big("", 17)), () => "Dia " + a.Today.day);
            Live(Add2(day, Say("", 16, Faint)), () => $"acaba em {a.SecondsLeft / 60}:{a.SecondsLeft % 60:00}");
            side.Add(day);
            var bar = Bar(Words, 7, a.Share, true);
            bar.style.marginTop = 6;
            side.Add(bar);
            windowLive.Add(() => bar[0].style.width = Length.Percent(a.Share * 100));
            side.Add(Rule());
            Live(Fact(side, "A pagar no fim do dia", ""), () => Ui.Euro(a.Due));
            if (game.InDebt) Live(Fact(side, "Lucro de hoje", ""), () => Pay(a.Today.Profit), () => Good(a.Today.Profit));
            side.Add(Rule());
            int Next() => a.ExpectedIncome - a.ExpectedMaterial - a.Usual().Total - a.ExpectedParts;
            side.Add(Say("Lucro de amanhã", 16, Faint));
            Live(Add2(side, Big("", 26)), () => Pay(Next()), () => Good(Next()));
            side.Add(Say("Se a fábrica continuar como está.", 16));

            var rows = Column(body, 0, false);
            rows.style.justifyContent = Justify.SpaceBetween;
            int Most() => Math.Max(1, Math.Max(a.Today.Income, Math.Max(Math.Abs(a.Today.material), bills.Max(b => b.of(a.Today)))));
            void Row(string icon, string name, Func<string> under, Func<int> value, Color colour, string id = null, bool works = false)
            {
                var r = Line();
                (r.style.height, r.style.paddingLeft, r.style.paddingRight, r.style.flexShrink) = (58, 16, 16, 1);
                Round(r, 6);
                if (works) Dashed(r, new Color(1, 1, 1, 0.22f), 1, 6); else r.style.backgroundColor = Inset;
                r.Add(Mark(icon, 20, 16));
                var names = Ui.Box();
                (names.style.width, names.style.flexShrink) = (210, 0);
                names.Add(Big(name, 18));
                Live(Add2(names, Say("", 16, Faint)), under);
                r.Add(names);
                var space = Line();
                (space.style.flexGrow, space.style.flexBasis) = (1, 0);
                if (works) space.Add(Say("Não conta para o lucro", 16, Faint));
                else
                {
                    var fill = Ui.Box();
                    (fill.style.height, fill.style.backgroundColor, fill.style.flexShrink) = (12, colour, 1);
                    Round(fill, 2);
                    void See() => fill.style.width = Length.Percent(Mathf.Max(0.6f, 100f * Math.Abs(value()) / Most()));
                    See();
                    windowLive.Add(See);
                    space.Add(fill);
                    if (id != null)
                    {
                        var cut = Tap(id, () => game.build.SetMode(BuildMode.Power), Slab, SlabOver, 5);
                        (cut.style.height, cut.style.paddingLeft, cut.style.paddingRight, cut.style.marginLeft) = (30, 12, 12, 12);
                        cut.Add(Say("Desligar uma zona", 16));
                        space.Add(cut);
                    }
                }
                r.Add(space);
                var v = Big("", 19);
                (v.style.width, v.style.unityTextAlign) = (110, TextAnchor.MiddleRight);
                r.Add(v);
                Live(v, () => Pay(value()));
                rows.Add(r);
            }
            Row("coin", "Vendas", () => $"{(a.Today.right == 1 ? "1 peça certa" : a.Today.right + " peças certas")}, {(a.Today.wrong == 1 ? "1 errada" : a.Today.wrong + " erradas")}", () => a.Today.Income, Blue);
            Row("box", "Material", () => a.Today.material < 0 ? "Cargas devolvidas" : "Pago ao encomendar", () => -a.Today.material, Orange);
            foreach (var b in bills)
            {
                var bb = b;
                Row(b.icon, b.name, () => $"{Ui.Euro((int)Math.Round(bb.rate(a.Usual())))} por dia", () => -bb.of(a.Today), Orange, b.icon == "bolt" ? "power-zone" : null);
            }
            Row("factory", "Obras", () => "Máquinas, tapetes e espaço", () => -a.Today.built, Orange, null, true);
        }

        static Label Add2(VisualElement to, Label l) { to.Add(l); return l; }

        const int DaysShown = 12;

        void DaysTab(VisualElement body)
        {
            var past = game.accounts.Past;
            if (past.Count == 0)
            {
                body.Add(Say("O primeiro dia ainda não acabou. Quando acabar, aparece aqui o que entrou e o que saiu.", 17, Faint));
                return;
            }
            if (dayPick < 0 || dayPick >= past.Count) dayPick = past.Count - 1;
            int from = Mathf.Clamp(dayPick - DaysShown + 1, 0, Mathf.Max(0, past.Count - DaysShown));
            if (dayPick >= past.Count - DaysShown) from = Mathf.Max(0, past.Count - DaysShown);
            var some = past.Skip(from).Take(DaysShown).ToList();
            static int Out(DayData d) => d.Bills + d.material + d.parts;

            var left = Column(body, 0, false, 14);
            var top = Line();
            top.style.height = 40;
            foreach (var (name, colour) in new[] { ("Entrou", Blue), ("Saiu", Orange) })
            {
                var dot = Ui.Box();
                (dot.style.width, dot.style.height, dot.style.backgroundColor, dot.style.marginRight) = (13, 13, colour, 6);
                Round(dot, 2);
                top.Add(dot);
                var l = Say(name, 16);
                l.style.marginRight = 14;
                top.Add(l);
            }
            top.Add(Say("Por baixo de cada dia, o lucro em euros", 16, Faint));
            var gap = new VisualElement();
            gap.style.flexGrow = 1;
            top.Add(gap);
            top.Add(Arrow("day-before", true, dayPick > 0, () => PickDay(dayPick - 1), 36, 36, 17, Slab, SlabOver));
            var next = Arrow("day-next", false, dayPick < past.Count - 1, () => PickDay(dayPick + 1), 36, 36, 17, Slab, SlabOver);
            next.style.marginLeft = 6;
            top.Add(next);
            left.Add(top);

            // O eixo vai até ao número redondo a seguir ao maior.
            float most = Mathf.Max(1, some.Max(d => Mathf.Max(d.Income, Out(d))));
            float unit = Mathf.Pow(10, Mathf.Floor(Mathf.Log10(most))), step = most / unit > 5 ? unit * 2 : most / unit > 2 ? unit : unit / 2;
            int lines = Mathf.CeilToInt(most / step);
            var chart = Ui.Box();
            (chart.style.flexGrow, chart.style.marginTop) = (1, 4);
            left.Add(chart);
            for (int i = 0; i <= lines; i++)
            {
                float at = 100f * i / lines;
                var hold = Ui.Box();
                (hold.style.position, hold.style.left, hold.style.right, hold.style.top, hold.style.bottom) = (Position.Absolute, 0, 0, 22, 46);
                var l = Ui.Box();
                (l.style.position, l.style.left, l.style.right, l.style.height, l.style.bottom, l.style.backgroundColor) = (Position.Absolute, 62, 0, 1, Length.Percent(at), new Color(1, 1, 1, i == 0 ? 0.35f : 0.12f));
                hold.Add(l);
                var t = Say((step * i).ToString("N0", Pt), 16, Faint);
                (t.style.position, t.style.left, t.style.width, t.style.bottom, t.style.marginBottom, t.style.unityTextAlign) = (Position.Absolute, 0, 52, Length.Percent(at), -10, TextAnchor.MiddleRight);
                hold.Add(t);
                chart.Add(hold);
            }
            var days = Ui.Box("row");
            (days.style.position, days.style.left, days.style.right, days.style.top, days.style.bottom, days.style.alignItems) = (Position.Absolute, 66, 0, 0, 0, Align.Stretch);
            chart.Add(days);
            for (int i = 0; i < some.Count; i++)
            {
                int n = from + i;
                var d = some[i];
                bool on = n == dayPick;
                var col = Ui.Box();
                (col.name, col.pickingMode) = ("day-" + n, PickingMode.Position);
                (col.style.flexGrow, col.style.flexBasis, col.style.maxWidth, col.style.paddingTop) = (1, 0, 92, 22);
                Round(col, 5);
                if (on) { col.style.backgroundColor = new Color(1, 1, 1, 0.1f); col.AddToClassList("on"); }
                // Escolhe-se ao passar o rato.
                col.RegisterCallback<PointerEnterEvent>(_ => { if (n != dayPick) PickDay(n); });
                var bars = Ui.Box("row");
                (bars.style.flexGrow, bars.style.alignItems, bars.style.justifyContent) = (1, Align.FlexEnd, Justify.Center);
                foreach (var (v, colour) in new[] { (d.Income, Blue), (Out(d), Orange) })
                {
                    var b = Ui.Box();
                    (b.style.width, b.style.height, b.style.backgroundColor, b.style.marginLeft, b.style.marginRight) = (Length.Percent(28), Length.Percent(Mathf.Clamp(100 * v / (step * lines), 0.6f, 100)), colour, 1, 1);
                    (b.style.borderTopLeftRadius, b.style.borderTopRightRadius) = (3, 3);
                    bars.Add(b);
                }
                col.Add(bars);
                foreach (var l in new[] { on ? Big("Dia " + d.day, 16) : Say("Dia " + d.day, 16, Faint), Big((d.Profit > 0 ? "+" : d.Profit < 0 ? "−" : "") + Math.Abs(d.Profit).ToString("N0", Pt), 16, d.Profit < 0 ? Wrong : (Color?)null) })
                {
                    (l.style.unityTextAlign, l.style.height) = (TextAnchor.MiddleCenter, 23);
                    col.Add(l);
                }
                days.Add(col);
            }

            var p = past[dayPick];
            var side = Column(body, 268, true);
            side.name = "day-sheet";
            side.Add(Say("Lucro do dia " + p.day, 16, Faint));
            side.Add(Big(Pay(p.Profit), 32, p.Profit < 0 ? Wrong : Gain));
            Fact(side, "Vendas", Pay(p.Income));
            side.Add(Rule());
            Fact(side, "Material", Pay(-p.material), null, 1);
            foreach (var b in bills) Fact(side, b.name, Pay(-b.of(p)), null, 1);
            side.Add(Rule());
            Fact(side, "Obras, fora do lucro", Pay(-p.built), null, 1);
            Fact(side, "Peças certas", p.right.ToString("N0", Pt), null, 1);
            Fact(side, "Peças erradas", p.wrong.ToString("N0", Pt), null, 1);
        }

        void PickDay(int n)
        {
            dayPick = Mathf.Clamp(n, 0, game.accounts.Past.Count - 1);
            Rebuild();
        }

        const int ProductsShown = 6;

        void ProductsTab()
        {
            var all = game.accounts.Products.OrderByDescending(p => p.sales).ToList();
            int last = Mathf.Max(0, (all.Count - 1) / ProductsShown);
            listPage = Mathf.Clamp(listPage, 0, last);
            VisualElement turn = null;
            if (last > 0)
            {
                turn = Line();
                turn.Add(Arrow("list-before", true, listPage > 0, () => { listPage--; Rebuild(); }, 36, 36, 17, Slab, SlabOver));
                var l = Big($"{listPage + 1} de {last + 1}", 17);
                (l.style.marginLeft, l.style.marginRight) = (12, 12);
                turn.Add(l);
                turn.Add(Arrow("list-next", false, listPage < last, () => { listPage++; Rebuild(); }, 36, 36, 17, Slab, SlabOver));
            }
            var body = Page("Contas", new[] { "Hoje", "Dias", "Produtos" }, null, turn);
            if (all.Count == 0) { body.Add(Say("Ainda não vendeste nada.", 17, Faint)); return; }
            var rows = Column(body, 0, false);
            foreach (var p in all.Skip(listPage * ProductsShown).Take(ProductsShown))
            {
                var r = Line();
                (r.style.height, r.style.backgroundColor, r.style.paddingLeft, r.style.paddingRight, r.style.marginBottom) = (69, Inset, 12, 16, 7);
                Round(r, 6);
                var o = game.orders.Find(p.title);
                r.style.flexShrink = 0;
                VisualElement pic = o != null ? Bare(thumbs.Part(o.title, o.target)) : new Icon("box", 34);
                (pic.style.width, pic.style.height, pic.style.marginRight, pic.style.flexShrink, pic.style.flexGrow) = (o != null ? 60 : 34, o != null ? 60 : 34, o != null ? 14 : 27, 0, 0);
                r.Add(pic);
                var names = Ui.Box();
                (names.style.width, names.style.flexShrink) = (230, 0);
                names.Add(Cut(Big(p.title, 18)));
                names.Add(Say(p.count == 1 ? "1 vendida" : $"{p.count.ToString("N0", Pt)} vendidas", 16, Faint));
                r.Add(names);
                var bar = Bar(Blue, 12, p.sales / (float)Mathf.Max(1, all[0].sales), false);
                (bar.style.flexGrow, bar.style.flexBasis) = (1, 0);
                r.Add(bar);
                var each = Say(Ui.Euro(Mathf.RoundToInt(p.sales / (float)Mathf.Max(1, p.count))) + " cada", 16, Faint);
                (each.style.width, each.style.unityTextAlign) = (120, TextAnchor.MiddleRight);
                r.Add(each);
                var sum = Big(Ui.Euro(p.sales), 19);
                (sum.style.width, sum.style.unityTextAlign) = (130, TextAnchor.MiddleRight);
                r.Add(sum);
                rows.Add(r);
            }
        }

        // ---------- Material ----------

        /// <summary>A cor de cada material, na bola ao lado do nome.</summary>
        static Color ColourOf(Substance m) => m switch
        {
            Substance.Madeira => new Color32(0xD0, 0x9A, 0x60, 255), Substance.Ferro => new Color32(0x8D, 0x94, 0x9C, 255), Substance.Alumínio => new Color32(0xE3, 0xE7, 0xEB, 255),
            Substance.Vidro => new Color32(0xBF, 0xEE, 0xF4, 255), Substance.Cobre => new Color32(0xD0, 0x7B, 0x4C, 255), Substance.Plástico => new Color32(0x3E, 0x74, 0xCC, 255), _ => new Color32(0xE8, 0xD0, 0x8C, 255)
        };

        /// <summary>Os materiais, em linha.</summary>
        VisualElement StuffRow(string id, Substance now, Action<Substance> pick, Substance[] all)
        {
            var row = Line();
            foreach (var m in all)
            {
                var mm = m;
                var b = Choice(id + m, false, () => pick(mm), now == m ? Gold : Slab, now == m ? Gold : SlabOver, 44, 9, 6);
                if (now == m) { b.AddToClassList("on"); b.style.color = Panel; }
                b.style.marginRight = 6;
                var dot = Ui.Box();
                (dot.style.width, dot.style.height, dot.style.backgroundColor, dot.style.marginRight) = (20, 20, ColourOf(m), 7);
                Round(dot, 10);
                b.Add(dot);
                b.Add(Big(m.ToString(), 18, now == m ? Panel : (Color?)null));
                row.Add(b);
            }
            return row;
        }

        /// <summary>As formas de um material, em quatro colunas. O vidro, a areia e o plástico só têm uma.</summary>
        VisualElement FormCards(string id, Substance m, RawForm now, bool prices, string say, Action<RawKind> pick)
        {
            var grid = Ui.Box("row");
            (grid.style.flexWrap, grid.style.flexGrow, grid.style.marginTop, grid.style.marginRight, grid.style.alignContent, grid.style.alignItems) = (Wrap.Wrap, 1, 9, -8, Align.FlexStart, Align.FlexStart);
            void Card(string name, RawKind k, string text, VisualElement pic, bool on)
            {
                var c = Tap(name, () => pick(k), on ? Lit : Slab, on ? Lit : SlabOver, 6);
                (c.style.width, c.style.height, c.style.flexDirection, c.style.marginRight, c.style.marginBottom) = (Length.Percent(23.9f), 142, FlexDirection.Column, 8, 8);
                Border(c, 2, on ? Gold : Color.clear);
                if (on) c.AddToClassList("on");
                Bare(pic);
                (pic.style.flexGrow, pic.style.width, pic.style.alignSelf, pic.style.marginTop) = (1, StyleKeyword.Auto, Align.Stretch, 6);
                c.Add(pic);
                c.Add(Big(text, 18));
                if (prices) c.Add(Big(Ui.Euro(Balance.RawPrice(k)), 16, Gold));
                c.style.paddingBottom = 7;
                grid.Add(c);
            }
            if (Warehouse.Single(m))
            {
                var k = Warehouse.Kind(RawForm.Cubo, m);
                Card(m == Substance.Vidro ? "raw-sheet" : m == Substance.Areia ? "raw-sand" : "raw-grain", k, m == Substance.Areia ? "Caixa de areia" : m == Substance.Vidro ? "Chapa de vidro" : "Saco de grão", thumbs.Load(k), true);
                var t = Say(say, 17, Faint);
                (t.style.whiteSpace, t.style.width, t.style.marginLeft, t.style.marginTop) = (WhiteSpace.Normal, 420, 10, 8);
                grid.Add(t);
                return grid;
            }
            foreach (var f in prices ? Warehouse.FormsOf(m) : Warehouse.PartsOf(m))
            {
                var k = new RawKind(f, m);
                Card(id + f, k, RawLoad.FormName(f, m), k.Bulk ? thumbs.Load(k) : thumbs.Raw(k), now == f);
            }
            return grid;
        }

        void BuildMaterial()
        {
            var w = game.warehouse;
            var body = Ui.Box("row");
            (body.style.flexGrow, body.style.alignItems, body.style.minHeight) = (1, Align.Stretch, 0);
            window.Add(body);
            var left = Column(body, 0, false, 18);
            left.Add(StuffRow("raw-", Picked.substance, PickMaterial, Warehouse.Materials));
            left.Add(FormCards("raw-", Picked.substance, Picked.form, true, Picked.substance == Substance.Areia ? "A areia chega em caixas. Com um forno na linha, sai vidro com a forma que desenhares."
                : Picked.substance == Substance.Plástico ? "O grão chega em sacos. A empilhadora leva-o da estante para o depósito do forno de plástico, e cada peça gasta só o volume dela."
                : "Chapas de vidro já feitas. Cortam-se com jato de água e furam-se com a broca de diamante. No forno, com areia, sai vidro com outras formas.", k => Pick(k)));

            // Para onde vai: cada entrada pode passar a receber isto.
            if (w.docks.Exists(d => !d.open))
            {
                var use = Line();
                (use.style.height, use.style.marginBottom) = (32, 9);
                use.Add(Say("Usar na linha", 16, Faint));
                for (int i = 0; i < w.docks.Count; i++)
                {
                    var d = w.docks[i];
                    if (d.open) continue;
                    var b = Choice(i == 0 ? "raw-use" : "raw-use-" + i, d.Wanted == Picked, () => { game.SetRaw(Picked, d); Rebuild(); }, Slab, SlabOver, 32, 11, 5);
                    b.style.marginLeft = 7;
                    if (d.Wanted == Picked) b.Add(Mark("check", 14, 6));
                    b.Add(Say(w.NameOf(d), 16));
                    use.Add(b);
                }
                left.Add(use);
            }
            left.Add(Buying());

            var side = Column(body, 340, false);
            (side.style.borderLeftWidth, side.style.borderLeftColor, side.style.paddingLeft) = (1, new Color(1, 1, 1, 0.16f), 18);
            var top = Line();
            (top.style.justifyContent, top.style.height, top.style.flexShrink) = (Justify.SpaceBetween, 40, 0);
            top.Add(Big("A caminho", 19));
            top.Add(Leave());
            side.Add(top);
            var lists = Scroll("grow");
            side.Add(lists);
            lists.Add(LiveBox(windowLive, Warning, () =>
            {
                var t = Say(Warning(), 16, Wrong);
                (t.style.whiteSpace, t.style.marginBottom, t.style.display) = (WhiteSpace.Normal, 8, Warning() != "" ? DisplayStyle.Flex : DisplayStyle.None);
                return t;
            }));
            lists.Add(LiveBox(windowLive, () => { string k = ""; foreach (var c in w.yard.OnTheWay()) if (c.stage < 2) k += $"{c.kind}{c.count}{c.stage} "; return k; }, () =>
            {
                var box = Ui.Box();
                var all = w.yard.OnTheWay().FindAll(c => c.stage < 2);
                if (all.Count == 0) box.Add(Say("Nada. Encomenda e vem um camião.", 16, Faint));
                for (int i = 0; i < all.Count && i < 3; i++) box.Add(Way(all[i].kind, all[i].count, all[i].stage));
                if (all.Count > 3) box.Add(Say($"e mais {all.Count - 3}", 16, Faint));
                return box;
            }));
            // Outra encomenda igual à última, mesmo com outro material escolhido.
            lists.Add(LiveBox(windowLive, () => game.LastOrder is var (k, n) ? $"{k}{n}{game.RefuseRaw(k, n)}{game.RefuseRaw(Picked, amount)}" : "", () => game.LastOrder is var (k, n) && (k != Picked || n != amount) ? Again(k, n) : Ui.Box()));
            giving = null;
            lists.Add(LiveBox(windowLive, YardKey, YardList));
            var on = Big("Nas estantes", 19);
            on.style.marginTop = 12;
            lists.Add(on);
            lists.Add(LiveBox(windowLive, () => { string k = ""; foreach (var s in w.shelves) k += $"{s.kind}{s.Count} "; return k; }, () =>
            {
                var box = Ui.Box();
                if (w.shelves.Count == 0) box.Add(Say("Ainda não há estantes.", 16, Faint));
                foreach (var g in w.shelves.Where(s => !s.endless).GroupBy(s => s.kind))
                {
                    int room = g.Count() * Shelf.Capacity, has = g.Sum(s => s.Count);
                    Fact(box, Capital(RawLoad.Name(g.Key)), $"{has} de {room}", has < Warehouse.LoadSize ? Wrong : (Color?)null, 2);
                    var bar = Bar(Gold, 7, has / (float)room, true);
                    bar.style.marginBottom = 6;
                    box.Add(bar);
                }
                foreach (var s in w.shelves.Where(s => s.endless)) Fact(box, s.kind.substance.ToString(), "Sem fim", null, 2);
                return box;
            }));
        }

        /// <summary>Repetir a última encomenda, com o preço de hoje ou o que a impede.</summary>
        VisualElement Again(RawKind k, int n)
        {
            string no = game.RefuseRaw(k, n);
            var box = Ui.Box();
            var b = Tap("raw-again", () => { Pick(k); amount = n; Rebuild(); OrderRaw(); }, Slab, SlabOver, 6);
            (b.style.height, b.style.paddingLeft, b.style.paddingRight, b.style.marginTop, b.style.justifyContent) = (36, 12, 12, 7, Justify.FlexStart);
            b.Add(Mark("rot", 15, 9));
            b.Add(Say($"Repetir {n} {RawLoad.Name(k)}", 16));
            var due = Big(Ui.Euro(Balance.RawTotal(k, n)), 16, Gold);
            due.style.marginLeft = 9;
            b.Add(due);
            b.SetEnabled(no == null);
            b.style.opacity = no == null ? 1 : 0.4f;
            box.Add(b);
            // O mesmo motivo já está ao lado quando é este o material escolhido.
            if (no == null || no == game.RefuseRaw(Picked, amount)) return box;
            var why = Say(no, 16, Wrong);
            (why.name, why.style.whiteSpace) = ("raw-again-no", WhiteSpace.Normal);
            box.Add(why);
            return box;
        }

        /// <summary>As cargas pousadas no pátio, cada uma com o botão de a devolver.</summary>
        VisualElement YardList()
        {
            var box = Ui.Box();
            var yard = game.warehouse.yard;
            var all = yard.Landings();
            var head = Line();
            (head.style.justifyContent, head.style.marginTop, head.style.marginBottom) = (Justify.SpaceBetween, 12, 3);
            head.Add(Big("No pátio", 19));
            head.Add(Big($"{all.Count} de {Yard.Bays}", 17));
            box.Add(head);
            if (all.Count == 0) box.Add(Say("Vazio.", 16, Faint));
            foreach (var (bay, load) in all)
            {
                int at = bay;
                var l = load;
                int back = Game.ReturnOf(l);
                bool sure = l == giving;
                var r = Line();
                (r.style.backgroundColor, r.style.height, r.style.paddingLeft, r.style.paddingRight, r.style.marginBottom) = (Inset, 40, 12, 5, 5);
                Round(r, 6);
                var say = Cut(Say(sure ? back > 0 ? $"Recebes {Ui.Euro(back).Replace(' ', '\u00a0')}" : "Não dá dinheiro" : RawLoad.Title(l.kind, l.count), 16));
                say.style.flexGrow = 1;
                r.Add(say);
                void Press(string name, string text, Action act, Color colour)
                {
                    var b = Tap(name + at, () => { act(); foreach (var a in windowLive.ToArray()) a(); }, colour, colour == Slab ? SlabOver : GoldOver, 5);
                    (b.style.height, b.style.paddingLeft, b.style.paddingRight, b.style.marginLeft, b.style.color) = (30, 11, 11, 5, colour == Gold ? Panel : Words);
                    b.Add(Say(text, 16));
                    b.SetEnabled(!yard.Held(at));
                    b.style.opacity = yard.Held(at) ? 0.4f : 1;
                    r.Add(b);
                }
                if (sure)
                {
                    Press("yard-yes-", "Sim", () => { giving = null; if (yard.LoadAt(at) == l) game.ReturnRaw(at); }, Gold);
                    Press("yard-no-", "Não", () => giving = null, Slab);
                }
                else Press("yard-back-", "Devolver", () => giving = l, Slab);
                box.Add(r);
            }
            return box;
        }

        /// <summary>Quantidade, o que se poupa ou o que falta, e o botão de encomendar ou de pôr a estante.</summary>
        VisualElement Buying()
        {
            var w = game.warehouse;
            var line = Line();
            (line.style.height, line.style.flexShrink) = (56, 0);
            int at = Array.IndexOf(Warehouse.Amounts, amount);
            void Step(string name, string icon, int to)
            {
                bool works = to >= 0 && to < Warehouse.Amounts.Length;
                var b = Tap(name, () => { amount = Warehouse.Amounts[to]; Rebuild(); }, Slab, SlabOver, 6, works);
                (b.style.width, b.style.height) = (50, 50);
                b.Add(new Icon(icon, 19));
                b.SetEnabled(works);
                line.Add(b);
            }
            Step("amount-less", "minus", at - 1);
            var number = Ui.Box();
            (number.style.width, number.style.alignItems) = (96, Align.Center);
            number.Add(Big(amount.ToString(), 25));
            number.Add(Say(amount == Warehouse.LoadSize ? "1 carga" : amount / Warehouse.LoadSize + " cargas", 16, Faint));
            line.Add(number);
            Step("amount-more", "plus", at + 1);

            int price = Balance.RawTotal(Picked, amount), saves = Balance.RawPrice(Picked) * amount - price;
            // Uma linha só, quando há alguma coisa a dizer antes de comprar.
            (string text, Color colour) Note() =>
                game.RefuseRaw(Picked, amount) is string no ? (no, Wrong)
                : game.InDebt ? ("Vai somar-se à dívida.", Wrong)
                : game.Tight(price) is string tight ? (tight, Wrong)
                : Over() is string over ? (over, Faint)
                : game.orders.Current == game.orders.simple && Picked == game.orders.simple.raw ? ("O material da encomenda simples já vem incluído.", Faint) : ("", Faint);
            var mid = Ui.Box();
            (mid.style.flexGrow, mid.style.flexShrink, mid.style.flexBasis, mid.style.marginLeft, mid.style.marginRight, mid.style.justifyContent) = (1, 1, 0, 14, 14, Justify.Center);
            var cost = Say($"{Ui.Euro(Balance.RawPrice(Picked))} cada{(saves > 0 ? ", poupas " + Ui.Euro(saves) : "")}", 17, saves > 0 ? Gain : Faint);
            cost.name = "raw-price";
            mid.Add(cost);
            var note = Say("", 16);
            note.AddToClassList("raw-note");
            note.style.whiteSpace = WhiteSpace.Normal;
            mid.Add(note);
            void See()
            {
                var (text, colour) = Note();
                if (note.text != text) note.text = text;
                (note.style.color, note.style.display) = (colour, text == "" ? DisplayStyle.None : DisplayStyle.Flex);
            }
            See();
            windowLive.Add(See);
            line.Add(mid);

            // Sem estante para este material, o botão passa a resolver isso.
            if (!w.HasShelf(Picked)) line.Add(PageButton("raw-shelf", "shelf", "Pôr estante", () => game.build.SetMode(BuildMode.Shelf), Gold, true, 50));
            else
            {
                bool same = game.LastOrder is var (k, n) && k == Picked && n == amount;
                var order = PageButton("raw-order", "truck", (same ? "Repetir: " : "Encomendar: ") + Ui.Euro(price), () => { OrderRaw(); Rebuild(); }, Gold, true, 50);
                (order.style.paddingLeft, order.style.paddingRight) = (26, 28);
                void Allow() { bool ok = game.RefuseRaw(Picked, amount) == null; order.SetEnabled(ok); order.style.opacity = ok ? 1 : 0.4f; }
                Allow();
                windowLive.Add(Allow);
                line.Add(order);
            }
            return line;
        }

        /// <summary>Uma encomenda a caminho, com as quatro fases.</summary>
        static VisualElement Way(RawKind kind, int count, int stage)
        {
            var b = Ui.Box();
            (b.style.backgroundColor, b.style.paddingLeft, b.style.paddingRight, b.style.paddingTop, b.style.paddingBottom, b.style.marginBottom) = (Inset, 14, 14, 7, 9, 7);
            Round(b, 6);
            var head = Line();
            head.style.justifyContent = Justify.SpaceBetween;
            head.Add(Cut(Big($"{count} {RawLoad.Name(kind)}", 17)));
            head.Add(Say(new[] { "Encomendado", "No camião", "Lá fora", "Na estante" }[stage], 16, Faint));
            b.Add(head);
            var r = Line();
            r.style.marginTop = 6;
            for (int i = 0; i < stages.Length; i++)
            {
                if (i > 0)
                {
                    var l = Ui.Box();
                    (l.style.height, l.style.flexGrow, l.style.backgroundColor) = (4, 1, i <= stage ? Gold : Slab);
                    r.Add(l);
                }
                var d = Ui.Box();
                (d.style.width, d.style.height, d.style.alignItems, d.style.justifyContent, d.style.backgroundColor, d.style.color) = (28, 28, Align.Center, Justify.Center, i <= stage ? Gold : Slab, i <= stage ? Panel : Faint);
                Round(d, 14);
                d.Add(new Icon(stages[i].icon, 15));
                r.Add(d);
            }
            b.Add(r);
            return b;
        }

        // ---------- Entrada ----------

        void BuildEntry()
        {
            var d = entry;
            if (d == null || d.removed) { window.schedule.Execute(() => Open(Window.None)); return; }
            var w = game.warehouse;
            var now = d.Wanted;
            bool order = !d.Stopped && StateOf(d).text.StartsWith("Acabou");

            var chip = Line();
            (chip.style.height, chip.style.paddingLeft, chip.style.paddingRight) = (34, 14, 14);
            Round(chip, 17);
            var mark = LiveBox(windowLive, () => StateOf(d).icon, () => new Icon(StateOf(d).icon, 15));
            mark.style.marginRight = 8;
            chip.Add(mark);
            var state = Say("", 17);
            state.name = "entry-state";
            chip.Add(state);
            void Look()
            {
                var (kind, _, text) = StateOf(d);
                var ink = kind == "ok" ? Fine : kind == "no" ? Wrong : Gold;
                if (state.text != text) state.text = text;
                (chip.style.color, chip.style.backgroundColor) = (ink, new Color(ink.r, ink.g, ink.b, 0.16f));
            }
            Look();
            windowLive.Add(Look);
            var body = Page(w.NameOf(d), null, chip);

            var left = Column(body, 0, false, 14);
            var ask = Line();
            (ask.style.height, ask.style.marginBottom) = (34, 8);
            var asks = Say("O que esta entrada recebe", 17);
            asks.style.marginRight = 14;
            ask.Add(asks);
            foreach (var (id, text, closed) in new[] { ("entry-type-material", "Material", null), ("entry-type-sobras", "Sobras", "Sobras dos cortes, para usar outra vez. Ainda fechado."), ("entry-type-pecas", "Peças guardadas", "Peças já feitas, guardadas nas estantes. Ainda fechado.") })
            {
                var b = Choice(id, closed == null, () => { if (closed != null) Toast(closed, false); }, Slab, SlabOver, 32, 11, 5);
                b.style.marginRight = 6;
                if (closed != null) { b.style.opacity = 0.6f; b.Add(Mark("lock", 13, 6)); }
                b.Add(Say(text, 16));
                ask.Add(b);
            }
            left.Add(ask);
            left.Add(StuffRow("entry-", now.substance, m => { game.SetRaw(Warehouse.Part(Warehouse.Single(now.substance) ? Typical(m).form : now.form, m), d); Rebuild(); }, Warehouse.OnBelts));
            left.Add(FormCards("entry-form-", now.substance, now.form, false, now.substance == Substance.Areia ? "A areia chega em caixas." : "O vidro comprado chega em chapas.", k => { game.SetRaw(k, d); Rebuild(); }));

            var side = Column(body, 330, true);
            var head = Line();
            var pic = Bare(thumbs.Raw(now));
            (pic.style.width, pic.style.height, pic.style.marginRight, pic.style.flexShrink, pic.style.flexGrow) = (62, 62, 14, 0, 0);
            head.Add(pic);
            var title = Big(Capital(RawLoad.Name(now)), 19);
            (title.style.whiteSpace, title.style.flexShrink) = (WhiteSpace.Normal, 1);
            head.Add(title);
            side.Add(head);
            side.Add(Rule());
            Live(Fact(side, "Na mesa", ""), () => d.Count == 1 ? "1 peça" : d.Count + " peças");
            side.Add(Rule());
            Live(Fact(side, "Nas estantes", ""), () => w.Unlimited(d.Wanted) ? "Sem fim" : w.Stored(d.Wanted).ToString(), () => w.Unlimited(d.Wanted) || w.Stored(d.Wanted) > 0 ? Words : Wrong);
            side.Add(Rule());
            Live(Fact(side, "Já mandou para a linha", ""), () => d.Sent.ToString("N0", Pt));
            var gap = new VisualElement();
            gap.style.flexGrow = 1;
            side.Add(gap);
            void Pair(params VisualElement[] all)
            {
                var r = Line();
                (r.style.marginTop, r.style.marginRight) = (8, -8);
                foreach (var b in all) { (b.style.flexGrow, b.style.flexBasis, b.style.marginRight, b.style.paddingLeft, b.style.paddingRight) = (1, 0, 8, 6, 6); r.Add(b); }
                side.Add(r);
            }
            VisualElement Do(string id, string icon, string text, Action click, Color back, bool works = true) { var b = PageButton("entry-" + id, icon, text, click, back, works); b.SetEnabled(works); return b; }
            Action buy = () => { Pick(d.Wanted); Open(Window.Material); };
            var move = Do("move", "move", "Mover", () => game.build.StartMove(d, true), Slab);
            var halt = Do("halt", d.Stopped ? "play" : "pause", d.Stopped ? "Arrancar" : "Parar", () => { game.HaltEntry(d, !d.Stopped); Rebuild(); }, d.Stopped ? Gold : Stop);
            var empty = Do("empty", "back", "Esvaziar mesa", () => { game.EmptyEntry(d); Rebuild(); }, Slab, d.Stopped && d.Count > 0);
            if (d.Stopped) { Pair(halt); Pair(Do("order", "truck", "Encomendar", buy, Slab), move); Pair(empty); }
            else if (order) { Pair(Do("order", "truck", "Encomendar " + RawLoad.Name(now), buy, Gold)); Pair(move, halt); }
            else { Pair(Do("order", "truck", "Encomendar", buy, Slab), move); Pair(empty, halt); }
        }

        /// <summary>O painel de uma entrada escolhida no chão: o que tem, o que falta e o que recebe.</summary>
        void DockPanel(Dock d)
        {
            var w = game.warehouse;
            Head(w.NameOf(d), () => StateOf(d) is var st && st.kind == "ok" ? ("ok", "play", st.text) : StateOf(d), "");
            Amount(thumbs.Raw(d.Wanted), () => d.Count, () => Warehouse.LoadSize);
            PanelSay(() => $"{Capital(RawLoad.Name(d.Wanted))}. {(w.Unlimited(d.Wanted) ? "Sem fim" : w.Stored(d.Wanted).ToString())} nas estantes. Já mandou {d.Sent.ToString("N0", Pt)}.");
            if (FixOf(d) is var (id, icon, text, click, no) && id != null)
            {
                var b = PageButton(id, icon, text, click, Gold, true, 38);
                (b.style.marginTop, b.tooltip) = (8, no);
                b.SetEnabled(no == null);
                b.style.opacity = no == null ? 1 : 0.4f;
                bulk.Add(b);
            }
            var say = Say("O que recebe", 16, Faint);
            (say.style.marginTop, say.style.marginBottom) = (8, 4);
            bulk.Add(say);
            var row = Ui.Box("row");
            (row.style.flexWrap, row.style.marginRight) = (Wrap.Wrap, -6);
            void Add(string name, VisualElement pic, string tip, string count, bool on, bool low, Action act)
            {
                var b = Tap(name, act, on ? Lit : Slab, on ? Lit : SlabOver, 5);
                (b.style.width, b.style.height, b.style.marginRight, b.style.marginBottom, b.style.flexDirection, b.tooltip) = (65, 58, 6, 6, FlexDirection.Column, tip);
                Border(b, 2, on ? Gold : Color.clear);
                if (on) b.AddToClassList("on");
                if (pic is not Icon) Bare(pic);
                (pic.style.height, pic.style.width) = (pic is Icon ? 22 : 34, pic is Icon ? 22 : 54);
                b.Add(pic);
                var l = Say(count, 16, low ? Wrong : (Color?)null);
                l.style.marginTop = -2;
                b.Add(l);
                row.Add(b);
            }
            var all = EntryKinds(d);
            for (int i = 0; i < Mathf.Min(all.Count, 7); i++)
            {
                var k = all[i];
                bool shelf = w.shelves.Exists(s => s.Gives(k));
                Add("entry-kind-" + i, thumbs.Raw(k), Capital(RawLoad.Name(k)), !shelf ? "–" : w.Unlimited(k) ? "Sem fim" : w.Stored(k).ToString(), d.Wanted == k, shelf && !w.Unlimited(k) && w.Stored(k) == 0, () => ChangeEntry(d, k));
            }
            Add("entry-other", new Icon("plus", 22), "Escolher outro material", "Outro", false, false, () => ShowEntry(d));
            bulk.Add(row);
            PanelDoing(("entry-page", "box", "Abrir", null, () => ShowEntry(d)), ("entry-panel-move", "move", "Mover", null, () => game.build.StartMove(d, true)),
                ("entry-panel-halt", d.Stopped ? "play" : "pause", d.Stopped ? "Arrancar" : "Parar", d.Stopped ? Gold : Stop, () => { game.HaltEntry(d, !d.Stopped); RefreshRing(true); RefreshBulk(true); }));
        }

        /// <summary>O botão que resolve o que está mal nisto, ou nada. "no" diz porque não dá agora.</summary>
        (string id, string icon, string text, Action click, string no) FixOf(object it)
        {
            void See() { drawerKey = null; RefreshDrawer(true); }
            if (it is Machine m)
            {
                if (m.HasArm && !m.Extended && (m.Core.Far ?? m.Refusing) is string far && far.StartsWith("o braço")) return ("about-extend", "plus", "Extensão: " + Ui.Euro(Balance.ExtendPrice), () => { if (!game.ExtendArm(m)) return; if (opened != Window.None) Rebuild(); else See(); }, null);
                if (NoBelt(m) != null && StateOf(m).kind == "no") return ("band-belt", "belt", "Pôr tapete", () => { game.build.SetMode(BuildMode.Belt); PickStrip(); }, null);
                var due = m.HasArm ? ArmCare.Due(m.wear) : null;
                if (due is { Count: > 0 } && Balance.WearState(m.Wear) >= 2) return ("band-repair", "wrench", "Reparar: " + Ui.Euro(ArmCare.Price(due, false)), () => { game.CareArm(m); See(); }, null);
            }
            void PickStrip() { CloseDrawer(); OpenStrip(Strip.Belts, false); }
            if (it is Shelf { endless: false } s && StateOf(s).kind == "no") return ("band-order", "truck", "Encomendar", () => { Pick(s.kind); Open(Window.Material); }, null);
            if (it is List<Belt> line && line.Exists(b => b.broken > 0)) return ("band-repair", "wrench", "Reparar", () => { game.RepairBelts(line); See(); }, null);
            if (it is LiftStation { broken: > 0 } lift) return ("band-repair", "wrench", "Reparar", () => { game.RepairLift(lift); See(); }, null);
            if (it is Dock { open: false } d)
            {
                string text = StateOf(d).text;
                if (d.Stopped || d.off) return default;
                if (game.grid[d.OutCell] == null && text.StartsWith("Falta um")) return ("why-belt", "belt", "Pôr tapete", () => { game.build.SetMode(BuildMode.Belt); PickStrip(); }, null);
                if (text.StartsWith("Falta uma")) return ("why-shelf", "shelf", "Pôr estante", () => { Pick(d.Wanted); game.build.SetMode(BuildMode.Shelf); }, null);
                if (text.StartsWith("Acabou")) return ("why-order", "truck", $"Encomendar {EntryOrder}: {Ui.Euro(Balance.RawTotal(d.Wanted, EntryOrder))}", () => { if (game.OrderRaw(d.Wanted, EntryOrder)) RefreshBulk(true); }, game.RefuseRaw(d.Wanted, EntryOrder));
            }
            return default;
        }

        // ---------- Melhorias da fábrica ----------

        void BuildUpgrades()
        {
            var money = Line();
            money.style.color = Gold;
            money.Add(Mark("coin", 20, 8));
            Live(Add2(money, Big("", 20, Gold)), () => Levels.Free ? "Sem limite" : Ui.Euro(game.Money));
            var body = Page("Melhorias da fábrica", null, money);
            body.style.flexDirection = FlexDirection.Column;
            void One(string icon, string name, string about, bool have, int price, string id, Action buy, VisualElement more)
            {
                var r = Line();
                (r.style.backgroundColor, r.style.minHeight, r.style.paddingLeft, r.style.paddingRight, r.style.marginBottom) = (Inset, 86, 20, 18, 9);
                Round(r, 6);
                var mark = Mark(icon, 34, 20);
                mark.style.color = Gold;
                r.Add(mark);
                var names = Ui.Box();
                (names.style.flexGrow, names.style.flexShrink, names.style.flexBasis, names.style.marginRight) = (1, 1, 0, 16);
                names.Add(Big(name, 20));
                var t = Say(about, 16, Faint);
                t.style.whiteSpace = WhiteSpace.Normal;
                names.Add(t);
                r.Add(names);
                if (have)
                {
                    var ok = Line();
                    (ok.style.color, ok.style.marginRight) = (Fine, more != null ? 14 : 0);
                    ok.Add(Mark("check", 17, 7));
                    ok.Add(Big("Comprada", 18, Fine));
                    r.Add(ok);
                    if (more != null) r.Add(more);
                }
                else
                {
                    string Short() => game.Money < price ? game.Short(price) : "";
                    var no = Live(Say("", 16, Wrong), Short);
                    no.style.marginRight = 12;
                    r.Add(no);
                    var b = PageButton(id, null, "Comprar " + Ui.Euro(price), () => { buy(); Rebuild(); }, Gold);
                    void Allow() { b.SetEnabled(game.Money >= price); b.style.opacity = game.Money >= price ? 1 : 0.4f; }
                    Allow();
                    windowLive.Add(Allow);
                    r.Add(b);
                }
                body.Add(r);
            }
            One("truck", "Reposição automática", "Cada estante tem um mínimo. Abaixo dele, o material encomenda-se sozinho.", game.Restock, Balance.RestockPrice, "upgrade-restock", () => game.BuyRestock(),
                PageButton("upgrade-shelves", "shelf", "Escolher mínimos", () => { Open(Window.None); OpenDrawer(3); }, Slab));
            One("gear", "Manutenção automática", "Trata sozinha do desgaste dos tapetes e dos elevadores, para andarem sempre como novos.", game.care.Auto, Balance.CarePrice, "upgrade-care", () => game.BuyCare(), null);
        }
    }
}
