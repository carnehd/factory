using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// A página do controlo: a máquina de verdade com um cartão por saída, a dizer para onde vai cada tapete, os objetos que aceita, e as
    /// vendas com as últimas 100 peças. Folha em Conceitos/ux/folha-controlo.md. O jogo continua a andar por trás.
    /// </summary>
    public sealed partial class Hud
    {
        /// <summary>A largura da página, em cima da fábrica, com a barra de baixo à vista.</summary>
        const float CheckerWide = 1560;
        VisualElement page;
        Checker checking;
        /// <summary>Fechou-se a página e a máquina continua escolhida, com os botões de mover e apagar à volta.</summary>
        bool pageShut;
        public bool PageOpen => checking != null || sorting != null || eyeing != null;

        static readonly string[] DestNames = { "Vender", "Armazém", "Lixo" }, DestIcons = { "coin", "shelf", "trash" }, DestSaid = { "Vendida", "Guardada", "Lixo" };
        static readonly int[] keeps = { 0, 1, 2, 3, 4, 5, 10, 20, 30, 40, 50, 75, 100, 150, 200, 300, 500, 1000 };
        const int MostKept = 9999;

        readonly List<Action> pageLive = new List<Action>();
        VisualElement acceptBox, histTop, histList, histBox, costs;
        /// <summary>Em cada lista: tudo o que se vê, ou só as aceites; a folha em que está.</summary>
        bool acceptAll, histAll, histKinds;
        int acceptPage, histPage, histOnly = -1;
        CheckerLog.Entry histOpen;
        string acceptKey, histTopKey, histKey, histAsk;
        bool overHist;
        /// <summary>O que cada uma tinha antes de se escolher «Todas».</summary>
        readonly Dictionary<string, int> before = new Dictionary<string, int>();

        void RefreshChecker()
        {
            var k = ringKey != null && !pageShut && !DrawerOpen ? shown as Checker : null;
            if (k != checking)
            {
                if (checking != null) LeaveView();
                page?.RemoveFromHierarchy();
                (page, checking) = (null, k);
                pageLive.Clear();
                if (k != null) OpenPage(k);
            }
            if (k != null) RefreshPage();
        }

        void ClosePage()
        {
            if (game.Walking) { ShowCard(null); return; }
            pageShut = true;
            RefreshRing(true);
        }

        void OpenPage(Checker k)
        {
            (acceptPage, histPage, histOnly, histOpen, acceptKey, histTopKey, histKey, costs, overHist) = (0, 0, -1, null, null, null, null, null, false);
            acceptAll = k.wants.Count == 0;
            before.Clear();
            ClearToast();
            page = Ui.Box("dk", "ck");
            page.name = "checker";
            page.pickingMode = PickingMode.Position;
            Place(page, top: 20, width: CheckerWide, height: 672);
            (page.style.left, page.style.marginLeft, page.style.backgroundColor) = (Length.Percent(50), -CheckerWide / 2, Panel);
            Border(page, 3, Gold);
            Round(page, 12);
            // As setas e W, A, S e D não saltam para a caixa dos números.
            page.RegisterCallback<NavigationMoveEvent>(e => { e.StopPropagation(); page.focusController?.IgnoreEvent(e); }, TrickleDown.TrickleDown);
            root.Insert(root.IndexOf(factoryUi) + 1, page);

            var top = Ui.Box("ck-top");
            top.Add(LiveText(pageLive, () => NameOf(k), "ck-title"));
            top.Add(LiveBox(pageLive, () => StateOf(k).text + WhyOf(k), () =>
            {
                var (kind, icon, text) = StateOf(k);
                var chip = Ui.Box("ck-state", kind);
                chip.name = "checker-state";
                chip.Add(new Icon(icon, 17));
                chip.Add(Ui.Text(text));
                chip.pickingMode = PickingMode.Position;
                chip.tooltip = WhyOf(k);
                return chip;
            }));
            top.Add(Ui.Box("grow"));
            var wear = PageButton("checker-costs", "info", "Detalhes", () => ShowCosts(k), Slab, true, 40);
            wear.tooltip = "Desgaste e consumos";
            top.Add(wear);
            top.Add(LiveBox(pageLive, () => k.shut.ToString(), () =>
            {
                var power = PageButton("checker-power", k.shut ? "play" : "pause", k.shut ? "Arrancar" : "Parar", () => { game.SwitchThings(new[] { k }, k.shut); RefreshPage(); }, k.shut ? Gold : Stop, true, 40);
                power.style.marginLeft = 10;
                return power;
            }));
            var x = Tap("checker-close", ClosePage, Panel, Inset, 6);
            (x.style.width, x.style.height, x.style.marginLeft, x.style.flexShrink, x.tooltip) = (40, 40, 10, 0, "Voltar à fábrica (Esc)");
            x.Add(new Icon("x", 24));
            top.Add(x);
            page.Add(top);

            page.Add(BuildView(k));
            page.Add(acceptBox = Ui.Box("ck-col", "ck-accept"));
            page.Add(histBox = Ui.Box("ck-col", "ck-hist"));
            acceptBox.name = "checker-accept";
            histBox.name = "checker-history";
            histBox.Add(histTop = new VisualElement());
            histBox.Add(histList = Ui.Box("grow"));
            histList.pickingMode = PickingMode.Position;
            // Com o rato em cima, a lista não foge debaixo dele.
            histList.RegisterCallback<PointerEnterEvent>(_ => overHist = true);
            histList.RegisterCallback<PointerLeaveEvent>(_ => overHist = false);
            foreach (var c in new[] { acceptBox, histBox }) c.RegisterCallback<GeometryChangedEvent>(e => { if (Mathf.Abs(e.oldRect.height - e.newRect.height) < 1) return; acceptKey = histKey = null; RefreshPage(); });
        }

        /// <summary>A cada imagem: a vista da máquina e o Esc, que fecha primeiro a peça aberta.</summary>
        void TickPage()
        {
            var k = checking;
            if (k == null) return;
            TickView(k);
            var kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;
            if (Typing) { Focused.Blur(); return; }
            if (costs != null) { ShowCosts(k); return; }
            if (histOpen != null) { OpenPast(null); return; }
            ClosePage();
        }

        void RefreshPage()
        {
            var k = checking;
            if (k == null || page == null) return;
            k.log.Roll();
            foreach (var a in pageLive) a();
            RefreshAccepted(k);
            RefreshHistory(k);
        }

        void ShowCosts(Checker k)
        {
            if (costs != null) { costs.RemoveFromHierarchy(); costs = null; return; }
            page.Add(costs = Ui.Box("ck-costs"));
            costs.name = "checker-costs-box";
            costs.Add(Ui.Text("Desgaste e consumos", "ck-what"));
            void Row(string name, string value, string soft = null)
            {
                var r = Ui.Box("ck-cost");
                var t = Ui.Text(name);
                if (soft != null) t.AddToClassList(soft);
                r.Add(t);
                r.Add(Ui.Text(value, "value"));
                costs.Add(r);
            }
            Row("Preço", Ui.Euro(k.Refund));
            Row("Luz a trabalhar", Ui.Euro((int)Balance.CheckerLight) + " por dia");
            Row("Luz à espera de peças", Ui.Euro((int)Balance.CheckerIdle) + " por dia");
            Row("Desgaste", "Nenhum", null);
            Row("Devolve, se a apagares", Ui.Euro(k.Refund));
        }

        // ---------- Os objetos que aceita ----------

        (Order, int) priceFor;
        readonly Dictionary<string, int> prices = new Dictionary<string, int>();
        List<OrderBook.Model> models = new List<OrderBook.Model>();

        void RefreshAccepted(Checker k)
        {
            var now = (game.orders.Current, game.orders.done.Count);
            if (priceFor != now || models.Count == 0)
            {
                (priceFor, models) = (now, game.orders.Models());
                prices.Clear();
                foreach (var m in models) prices[m.name] = game.PriceOf(m.Shape);
            }
            string key = $"{acceptAll}|{acceptPage}|{k.Current}|{now.Item1.title}|{now.Item2}|{models.Count}|" + string.Concat(k.wants.Select(w => $"{w.name}{w.stock},{w.sent};"));
            if (key == acceptKey || acceptKey != null && (Pressing || Typing) || acceptBox.layout.height < 10 || float.IsNaN(acceptBox.layout.height)) return;
            acceptKey = key;
            acceptBox.Clear();

            var mine = models.Where(m => k.Want(m.name) != null).ToList();
            var head = Ui.Box("ck-head");
            head.Add(Ui.Text("Objetos que aceita", "ck-name"));
            head.Add(Tabs("", ("checker-mine", $"Aceites {mine.Count}", !acceptAll, () => (acceptAll, acceptPage) = (false, 0)), ("checker-all", "Todos", acceptAll, () => (acceptAll, acceptPage) = (true, 0))));
            acceptBox.Add(head);

            // O pedido de agora, mude ele para o que mudar.
            var order = game.orders.Current;
            var current = Ui.Box("ck-item", "ck-now");
            current.name = "checker-current";
            current.Add(Top(order.target, order.title, k.Current ? "Pedido de agora, vende sempre" : "Pedido de agora, vai para o lixo", order.price, k.Current, "checker-current-on", () => k.AcceptCurrent(!k.Current)));
            acceptBox.Add(current);

            // Cabem as que couberem, sem deslizar.
            float free = acceptBox.layout.height - 50 - 65 - 48;
            var pages = new List<List<OrderBook.Model>> { new List<OrderBook.Model>() };
            float left = free;
            foreach (var m in acceptAll ? models : mine)
            {
                float tall = k.Want(m.name) == null ? 61 : 105;
                if (left < tall && pages[pages.Count - 1].Count > 0) { pages.Add(new List<OrderBook.Model>()); left = free; }
                pages[pages.Count - 1].Add(m);
                left -= tall;
            }
            acceptPage = Mathf.Clamp(acceptPage, 0, pages.Count - 1);
            var list = Ui.Box("ck-list");
            for (int i = 0; i < pages[acceptPage].Count; i++) list.Add(Accepted(k, pages[acceptPage][i], i));
            if (pages[0].Count == 0) list.Add(Ui.Text("Ainda não aceita mais nenhum objeto. Abre «Todos» e liga os que queres.", "ck-none"));
            acceptBox.Add(list);
            if (pages.Count > 1) acceptBox.Add(Pages("checker-accept", acceptPage, pages.Count, by => acceptPage += by));
        }

        /// <summary>Muda alguma coisa com um clique, e mostra-o logo.</summary>
        Action Do(Action what) => () => { what(); acceptKey = histKey = null; RefreshPage(); };

        VisualElement Tabs(string look, params (string id, string text, bool on, Action click)[] all)
        {
            var box = Ui.Box("ck-tabs");
            if (look != "") box.AddToClassList(look);
            foreach (var (id, text, on, click) in all)
            {
                var b = Ui.Button(text, Do(click), "ck-tab");
                b.name = id;
                b.EnableInClassList("on", on);
                box.Add(b);
            }
            return box;
        }

        VisualElement Pages(string id, int at, int of, Action<int> go)
        {
            var box = Ui.Box("ck-pages");
            Button Arrow(int by)
            {
                var b = Ui.Button("", Do(() => go(by)), "ck-page");
                b.Add(new Icon(by < 0 ? "left" : "right", 15));
                b.name = id + (by < 0 ? "-back" : "-next");
                b.SetEnabled(at + by >= 0 && at + by < of);
                return b;
            }
            box.Add(Arrow(-1));
            box.Add(Ui.Text($"{at + 1} de {of}"));
            box.Add(Arrow(1));
            return box;
        }

        VisualElement Pic(PartShape s, string text = null)
        {
            var pic = thumbs.Part("inspecao" + (text ?? ShapeText.Of(s)), s);
            pic.AddToClassList("ck-pic");
            pic.pickingMode = PickingMode.Ignore;
            return pic;
        }

        VisualElement Top(PartShape s, string name, string how, int price, bool on, string id, Action flip)
        {
            var a = Ui.Box("ck-a");
            a.Add(Pic(s));
            var words = Ui.Box("ck-words");
            var what = Ui.Text(name, "ck-what");
            (what.pickingMode, what.tooltip) = (PickingMode.Position, name);
            words.Add(what);
            words.Add(Ui.Text(how, "ck-how"));
            a.Add(words);
            a.Add(Ui.Text(Ui.Euro(price), "ck-price"));
            var b = Ui.Button("", Do(flip), "ck-switch");
            b.name = id;
            b.tooltip = on ? "Deixar de aceitar" : "Aceitar";
            b.EnableInClassList("on", on);
            b.Add(Ui.Box("ck-knob"));
            a.Add(b);
            return a;
        }

        VisualElement Accepted(Checker k, OrderBook.Model m, int i)
        {
            var w = k.Want(m.name);
            var box = Ui.Box("ck-item");
            box.name = "checker-row-" + i;
            string how = w == null ? "Vai para o lixo" : w.stock == Checker.All ? $"{w.sent} no armazém" : w.stock == 0 ? "Não guarda nenhuma" : $"{Mathf.Min(w.sent, w.stock)} de {w.stock} no armazém";
            box.Add(Top(m.Shape, m.name, how, prices.TryGetValue(m.name, out int price) ? price : 0, w != null, "checker-on-" + i, () => k.Accept(m.name, w == null)));
            if (w == null) return box;

            var b = Ui.Box("ck-b");
            b.Add(new Icon("shelf", 17));
            bool all = w.stock == Checker.All;
            int Back() => before.TryGetValue(m.name, out int had) ? had : 0;
            void Set(int n) => k.Keep(m.name, n < 0 ? Checker.All : Mathf.Min(MostKept, n));
            Button Step(string text, string id, bool can, Action click, string tip)
            {
                var s = Ui.Button(text, Do(click), "ck-step");
                (s.name, s.tooltip) = ($"checker-{id}-{i}", tip);
                s.SetEnabled(can);
                return s;
            }
            int less = all ? Mathf.Max(Back(), 20) : Array.FindLast(keeps, n => n < w.stock);
            int more = Array.FindIndex(keeps, n => n > w.stock) is int at && at >= 0 ? keeps[at] : w.stock + 500;
            b.Add(Step("−", "less", all || w.stock > 0, () => Set(less), "Guardar menos. Com zero, a conta recomeça"));
            if (all)
            {
                var t = Ui.Button("Todas", Do(() => Set(Back())), "ck-number-all");
                t.name = "checker-number-" + i;
                b.Add(t);
            }
            else
            {
                var field = new TextField { value = w.stock.ToString(), maxLength = 4, isDelayed = true, name = "checker-number-" + i };
                field.AddToClassList("ck-number");
                field.tooltip = "Quantas ficam no armazém antes de se venderem";
                field.RegisterValueChangedCallback(e =>
                {
                    if (int.TryParse(new string(e.newValue.Where(char.IsDigit).ToArray()), out int n)) Set(n);
                    field.schedule.Execute(() => { acceptKey = null; RefreshPage(); });
                });
                field.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter) field.schedule.Execute(() => { if (Typing) Focused.Blur(); }); }, TrickleDown.TrickleDown);
                b.Add(field);
            }
            b.Add(Step("+", "more", !all && w.stock < MostKept, () => Set(more), "Guardar mais antes de vender"));
            var every = Step("Todas", "every", true, () => { if (all) Set(Back()); else { before[m.name] = w.stock; Set(Checker.All); } }, all ? "Voltar ao número que tinha" : "Guardar todas e não vender nenhuma");
            every.AddToClassList("all");
            every.EnableInClassList("on", all);
            b.Add(every);
            var rest = Ui.Box("ck-rest");
            rest.EnableInClassList("zero", all);
            rest.Add(new Icon("coin", 16));
            rest.Add(Ui.Text(all ? "Não vende" : w.stock == 0 ? "Vende todas" : "Vende o resto"));
            b.Add(rest);
            box.Add(b);
            var bar = Ui.Box("ck-bar");
            var fill = Ui.Box("ck-fill");
            fill.style.width = Length.Percent(all ? w.sent > 0 ? 100 : 0 : w.stock == 0 ? 0 : Mathf.Min(100, w.sent * 100f / w.stock));
            bar.Add(fill);
            box.Add(bar);
            return box;
        }

        // ---------- Vendas e histórico ----------

        void RefreshHistory(Checker k)
        {
            if (histBox.layout.height < 10 || float.IsNaN(histBox.layout.height)) return;
            string ask = $"{histAll}|{histOnly}|{histKinds}|{histPage}|{histOpen?.n}", top = $"{k.log.Version}|{histAll}|{histOnly}";
            if (top != histTopKey && (histTopKey == null || !Pressing))
            {
                histTopKey = top;
                histTop.Clear();
                var head = Ui.Box("ck-head");
                head.Add(Ui.Text("Vendas e histórico", "ck-name"));
                head.Add(Tabs("", ("checker-today", "Hoje", !histAll, () => (histAll, histPage) = (false, 0)), ("checker-total", "Total", histAll, () => (histAll, histPage) = (true, 0))));
                histTop.Add(head);
                var total = Ui.Box("ck-total");
                total.Add(Ui.Text(histAll ? "Vendido desde o início" : "Vendido hoje"));
                var sum = Ui.Text(Ui.Euro(k.log.Won(histAll)), "ck-sum");
                sum.name = "checker-sum";
                total.Add(sum);
                histTop.Add(total);
                var three = Ui.Box("ck-counts");
                for (int i = 0; i < 3; i++)
                {
                    int to = i;
                    var c = Ui.Button("", Do(() => (histOnly, histPage) = (histOnly == to ? -1 : to, 0)), "ck-count", "is-" + to);
                    c.name = "checker-count-" + to;
                    c.tooltip = histOnly == to ? "Ver todas" : "Ver só estas";
                    c.EnableInClassList("on", histOnly == to);
                    c.EnableInClassList("last", to == 2);
                    var n = Ui.Box("row");
                    n.Add(Mark(to, 17));
                    n.Add(Ui.Text(k.log.Count(histAll, to).ToString("N0", Pt), "ck-many"));
                    c.Add(n);
                    c.Add(Ui.Text(new[] { "vendidas", "no armazém", "no lixo" }[to], "ck-kind"));
                    three.Add(c);
                }
                histTop.Add(three);
            }
            string key = k.log.Version + "|" + ask;
            if (key == histKey || histKey != null && (Pressing || overHist && ask == histAsk)) return;
            (histKey, histAsk) = (key, ask);
            histList.Clear();
            histList.Add(Tabs("wide", ("checker-one", "Uma a uma", !histKinds, () => (histKinds, histPage) = (false, 0)), ("checker-kinds", "Por objeto", histKinds, () => (histKinds, histPage) = (true, 0))));
            int per = Mathf.Max(3, Mathf.FloorToInt((histBox.layout.height - 50 - 66 - 63 - 44 - 46) / 51));
            var rows = Ui.Box("ck-past");
            rows.name = "checker-past";
            int today = game.accounts.Today.day, many;
            if (histKinds)
            {
                // As que saíram mal feitas contam no objeto com que mais se parecem, e a imagem é a de uma bem feita, se houver.
                var all = k.log.kinds.GroupBy(o => o.name ?? o.text)
                    .Select(g => (o: g.OrderByDescending(o => o.Won(histAll)).ThenByDescending(o => o.Count(histAll, 1)).First(), won: g.Sum(o => o.Won(histAll)), n: Enumerable.Range(0, 3).Select(to => g.Sum(o => o.Count(histAll, to))).ToArray()))
                    .Where(o => histOnly >= 0 ? o.n[histOnly] > 0 : o.n.Sum() > 0)
                    .OrderByDescending(o => o.won).ThenByDescending(o => o.n[1]).ThenByDescending(o => o.n[2]).ToList();
                many = all.Count;
                Clamp();
                foreach (var (o, won, n) in all.Skip(histPage * per).Take(per))
                {
                    var row = Ui.Box("ck-line");
                    (row.style.flexDirection, row.style.alignItems, row.style.height, row.style.marginBottom, row.style.paddingLeft, row.style.paddingRight) = (FlexDirection.Row, Align.Center, 48, 3, 6, 9);
                    row.AddToClassList("ck-row");
                    row.Add(Pic(o.shape, o.text));
                    var words = Ui.Box("ck-words");
                    words.Add(Ui.Text(o.name ?? "Peça desconhecida", "ck-what"));
                    var small = Ui.Box("ck-small");
                    for (int to = 0; to < 3; to++) if (n[to] > 0) { small.Add(Mark(to, 14)); small.Add(Ui.Text(n[to].ToString("N0", Pt))); }
                    words.Add(small);
                    row.Add(words);
                    var got = Ui.Box("ck-got");
                    got.Add(Won(won));
                    row.Add(got);
                    rows.Add(row);
                }
            }
            else
            {
                var all = k.log.last.Where(e => (histAll || InspectionLog.When(e.at).day == today) && (histOnly < 0 || e.to == histOnly)).Reverse().ToList();
                many = all.Count;
                Clamp();
                int i = 0;
                foreach (var e in all.Skip(histPage * per).Take(per))
                {
                    var (day, time) = InspectionLog.When(e.at);
                    var row = Ui.Button("", Do(() => histOpen = histOpen == e ? null : e), "ck-row");
                    row.name = "checker-past-" + i++;
                    row.EnableInClassList("on", histOpen == e);
                    row.Add(Pic(e.kind.shape, e.kind.text));
                    var words = Ui.Box("ck-words");
                    words.Add(Ui.Text(e.kind.name ?? "Peça desconhecida", "ck-what"));
                    var small = Ui.Box("ck-small");
                    small.Add(Mark(e.to, 14));
                    small.Add(Ui.Text(Short(e), "ck-how"));
                    words.Add(small);
                    row.Add(words);
                    var got = Ui.Box("ck-got");
                    got.Add(Won(e.money));
                    got.Add(Ui.Text(day == today ? time : $"Dia {day}, {time}"));
                    row.Add(got);
                    rows.Add(row);
                }
            }
            if (many == 0) rows.Add(Ui.Text(histOnly >= 0 ? "Nenhuma peça foi para aqui." : "Ainda não passou nenhuma peça.", "ck-none"));
            histList.Add(rows);
            int pages = (many + per - 1) / per;
            if (pages > 1) histList.Add(Pages("checker-history", histPage, pages, by => histPage += by));
            ShowBig();
            void Clamp() => histPage = Mathf.Clamp(histPage, 0, Mathf.Max(0, (many - 1) / per));
        }

        static Icon Mark(int to, float size)
        {
            var i = new Icon(DestIcons[to], size);
            i.AddToClassList("ck-mark");
            i.AddToClassList("to-" + to);
            return i;
        }

        static Label Won(int money)
        {
            var t = Ui.Text(money > 0 ? "+" + Ui.Euro(money) : Ui.Euro(0), "ck-euro");
            t.EnableInClassList("won", money > 0);
            return t;
        }

        /// <summary>O motivo em duas ou três palavras. O completo vê-se ao abrir a peça.</summary>
        static string Short(CheckerLog.Entry e)
        {
            if (e.to != Checker.Wrong || e.why == null) return DestSaid[e.to];
            if (e.why == Checker.Unlisted) return "Não está na lista";
            if (e.why.EndsWith("triturador")) return "Acabou no triturador";
            if (e.why.EndsWith("sucata")) return "Foi para a sucata";
            int cut = e.why.IndexOf(':');
            return cut > 0 ? e.why.Substring(0, cut) : e.why;
        }

        void OpenPast(CheckerLog.Entry e) { histOpen = e; histKey = null; RefreshPage(); }

        // ---------- O estado, também para o mapa e a gaveta ----------

        string NameOf(Checker k)
        {
            var all = game.grid.entities.FindAll(e => e is Checker);
            return all.Count > 1 ? "Controlo " + (all.IndexOf(k) + 1) : "Controlo";
        }

        static string To(int dest) => dest == Checker.Sell ? "para vender" : dest == Checker.Stock ? "para o armazém" : "para o lixo";

        static (string kind, string icon, string text) StateOf(Checker k) =>
            k.held && !k.shut ? Waiting(k)
            : k.off ? ("hm", "pause", "Desligada")
            : k.Refusing != null ? ("no", "warn", "A peça não cabe")
            : k.Lacking >= 0 ? ("no", "warn", "Parada: nenhum tapete " + To(k.Lacking))
            : k.Blocked >= 0 ? ("no", "warn", k.Refused != null ? "O tapete não serve" : $"Saída {Checker.Sides[k.Blocked]} tapada")
            : !k.Current && k.wants.Count == 0 ? ("no", "warn", "Escolhe o que aceita")
            : k.Missing >= 0 ? ("hm", "warn", "Falta um tapete " + To(k.Missing))
            : k.Busy ? ("ok", "play", "A trabalhar")
            : ("hm", "pause", "À espera de peças");

        string WhyOf(Checker k) =>
            k.off ? ""
            : k.Refusing is string big ? Capital(big) + "."
            : k.Lacking >= 0 ? "A peça fica à espera. Liga um tapete a uma saída e escolhe esse destino nela."
            : k.Blocked < 0 ? ""
            : k.Refused is string no ? $"Na saída {Checker.Sides[k.Blocked]}: {no}."
            : "O tapete dessa saída está cheio ou virado para outro lado.";
    }
}
