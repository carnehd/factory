using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Pedidos: uma coluna à direita, com o jogo a andar. Folha em Conceitos/ux/folha-pedidos.md.
    /// Só mostra o que o jogo já faz: ficam de fora a meta com prémio, as soltas, os contratos e o que guardar, que são das fases 4 e 5.
    /// </summary>
    public sealed partial class Hud
    {
        /// <summary>Um quadro da fila: um pedido, ou as peças de um projeto todas juntas.</summary>
        sealed class Goal
        {
            public string id;
            public Order order;
            /// <summary>As peças do projeto, cada uma paga à parte. Null nos outros pedidos.</summary>
            public List<Order> pieces;
            public PartShape picture;
            public bool now;
        }

        /// <summary>O que está à vista por baixo da fila: o pedido, ou uma peça ou um passo dele.</summary>
        sealed class Look
        {
            public Goal goal;
            public Order order;
            public PartShape shape;
            public string name, how;
            public RawKind[] raws;
            /// <summary>Qual das peças a juntar é esta, ou -1. Os passos da montagem vêm a seguir às peças.</summary>
            public int part = -1;
            public bool Stage => order.parts != null && part >= order.parts.Length;
            public bool Piece => part >= 0 && !Stage;
        }

        VisualElement ordersBox, ordersDetail, ordersFoot, bottomBox;
        ScrollView ordersRow;
        public bool OrdersOpen { get; private set; }
        int ordersTab;
        /// <summary>O quadro por baixo do rato, e o que se deixou escolhido com um clique. Null: o pedido atual.</summary>
        string ordersOver, ordersHeld;
        int ordersPiece = -1;
        bool ordersSizes, ordersTip;
        string ordersKey, ordersRowKey, ordersDetailKey;
        IVisualElementScheduledItem ordersWait;
        readonly List<Action> ordersLive = new List<Action>(), ordersRowLive = new List<Action>();
        float heroYaw, heroPitch;
        Vector2? heroGrab;

        void BuildOrdersColumn()
        {
            ordersBox = Ui.Box("panel", "dk", "orders");
            ordersBox.name = "orders";
            ordersBox.style.display = DisplayStyle.None;
            ordersBox.RegisterCallback<PointerLeaveEvent>(_ => Over(null, 0));
            factoryUi.Add(ordersBox);
        }

        /// <summary>A tecla P e o cartão do pedido.</summary>
        public void ToggleOrders() { if (OrdersOpen) CloseOrders(); else OpenOrders(0); }

        public void OpenOrders(int tab)
        {
            if (opened != Window.None) Open(Window.None);
            if (MenuOpen) ShowMenu(false);
            ShowHelp(false);
            if (game.build.Mode != BuildMode.Select) game.build.SetMode(BuildMode.Select);
            game.build.Drop();
            ShowCard(null);
            OrdersOpen = true;
            ordersTab = tab;
            LookAtNow();
            ordersBox.style.display = DisplayStyle.Flex;
            Aside(true);
            RefreshBar();
            RefreshOrders(true);
        }

        public void CloseOrders()
        {
            if (!OrdersOpen) return;
            OrdersOpen = false;
            CloseLarge();
            ordersBox.style.display = DisplayStyle.None;
            ordersBox.Clear();
            ordersLive.Clear();
            ordersRowLive.Clear();
            made.Clear();
            heroGrab = null;
            heroPitch = 0;
            Aside(false);
            RefreshBar();
            ShowHero(game.orders.Current.target);
        }

        /// <summary>Os avisos chegam-se para o lado da coluna.</summary>
        void Aside(bool on)
        {
            orderCard.EnableInClassList("open", on);
            alerts.EnableInClassList("by-orders", on);
            toast.EnableInClassList("by-orders", on);
        }

        void LookAtNow()
        {
            ordersWait?.Pause();
            ordersOver = ordersHeld = null;
            ordersPiece = -1;
            ordersSizes = false;
            // Num pedido de muitas peças a receita está logo à vista: sem ela não se sabe por onde começar.
            ordersTip = game.orders.Current.stages != null;
        }

        // ---------- O que há para mostrar ----------

        /// <summary>O pedido atual, os que vêm a seguir e a encomenda simples. As peças de um projeto fazem um quadro só.</summary>
        List<Goal> Goals()
        {
            var book = game.orders;
            var all = new List<Goal>();
            void Add(Order o)
            {
                bool now = o == book.Current;
                if (o.project == null) { all.Add(new Goal { id = o.title, order = o, picture = o.target, now = now }); return; }
                if (all.Find(g => g.id == o.project) is Goal same) { same.now |= now; return; }
                var whole = book.Find("Foguetão: corpo e nariz");
                all.Add(new Goal { id = o.project, order = o, pieces = book.projectParts, picture = whole != null ? whole.target : o.target, now = now });
            }
            Add(book.Current);
            foreach (var o in book.Upcoming) Add(o);
            if (book.Current != book.simple) Add(book.simple);
            return all;
        }

        Look LookNow(List<Goal> goals)
        {
            string id = ordersOver ?? ordersHeld;
            var g = goals.Find(o => o.id == id) ?? goals[0];
            // Só o quadro escolhido guarda a peça que se estava a ver.
            int piece = g.id == (ordersHeld ?? goals[0].id) ? ordersPiece : -1;
            var o = g.order;
            if (g.pieces != null)
            {
                o = piece >= 0 && piece < g.pieces.Count ? g.pieces[piece] : g.pieces.Contains(game.orders.Current) ? game.orders.Current : g.order;
                return new Look { goal = g, order = o, shape = o.target, name = $"{o.project}: {o.part.ToLower()}", how = How(o), raws = new[] { o.raw } };
            }
            int parts = o.parts?.Length ?? 0, stages = o.stages?.Length ?? 0;
            if (piece < 0 || piece >= parts + stages) return new Look { goal = g, order = o, shape = o.target, name = o.title, how = How(o), raws = (o.partRaws ?? new[] { o.raw }).Distinct().ToArray() };
            if (piece < parts) return new Look { goal = g, order = o, part = piece, shape = o.parts[piece], name = o.partNames[piece], how = How(o, piece), raws = new[] { o.partRaws[piece] } };
            return new Look { goal = g, order = o, part = piece, shape = o.stages[piece - parts], name = o.stageNames[piece - parts], how = o.stageHints[piece - parts], raws = o.partRaws.Distinct().ToArray() };
        }

        internal static string How(Order o) => Tip(o) + (o.parts == null && o.special == 0 ? $" Parte de: {o.raw.ToString().ToLower()}." : o.lastHint != null ? $" No fim: {char.ToLower(o.lastHint[0])}{o.lastHint.Substring(1)}" : "");

        /// <summary>De que é feita uma das peças a juntar, de que cor, e de que lado entra na máquina.</summary>
        internal static string How(Order o, int i)
        {
            string s = $"Parte de: {o.partRaws[i].ToString().ToLower()}.";
            if (!string.IsNullOrEmpty(o.partHints?[i])) s += " " + o.partHints[i];
            for (int c = 0; c < FaceTag.PaintNames.Length; c++) if (o.parts[i].TagShare(FaceTag.FirstPaint + c) >= Order.MinPaint) s += $" Cor: {FaceTag.PaintNames[c].ToLower()}.";
            return o.stages != null ? s : s + (i == 0 ? " Ao juntar, é a peça 1: entra pelo tapete." : " Ao juntar, é a peça 2: entra pelo lado do braço.");
        }

        // ---------- Que máquina já faz isto ----------

        readonly Dictionary<(PartShape, PartShape), bool> made = new Dictionary<(PartShape, PartShape), bool>();
        int madeLeft;

        /// <summary>A máquina da fábrica de onde sai esta peça, ou null. Comparar peças demora: faz-se uma por cada passagem.</summary>
        Machine MakerOf(PartShape target, Func<PartShape, bool> fits)
        {
            foreach (var e in game.grid.entities)
            {
                if (!(e is Machine m)) continue;
                for (int i = 0; i < 3; i++)
                {
                    // O que já saiu dela conta primeiro: numa linha, a última máquina acaba o que as outras começaram.
                    var s = i < 2 ? m.LastOut(m.OutCell(i)) : PairPart.Final(m.bp, game.orders, game.library, 0, PairPart.Main(m.bp));
                    if (s == null || Mathf.Min(s.volume, target.volume) < 0.85f * Mathf.Max(s.volume, target.volume)) continue;
                    if (!made.TryGetValue((s, target), out bool yes))
                    {
                        if (madeLeft-- <= 0) continue;
                        made[(s, target)] = yes = fits(s);
                    }
                    if (yes) return m;
                }
            }
            return null;
        }

        Machine MakerOf(Order o, int part)
        {
            if (part < 0) return MakerOf(o.target, o.Accepts);
            // As cores do lampião põem-se na cabine, a meio da montagem: aqui só conta a forma.
            var t = part < o.parts.Length ? o.parts[part] : o.stages[part - o.parts.Length];
            return MakerOf(t, s => o.stages == null ? o.PartOk(part, s) : Order.SameMaterials(s, t) && s.Similarity(t) >= Order.MinSimilarity);
        }

        // ---------- Desenhar a coluna ----------

        void TickOrders()
        {
            if (!OrdersOpen) return;
            // A faixa e as opções abrem por cima da barra: a coluna encolhe para os botões de baixo não ficarem tapados.
            float low = root.worldBound.height - 102, left = ordersBox.worldBound.xMin;
            foreach (var b in bottomBox.Children())
                if (b.resolvedStyle.display != DisplayStyle.None && b.worldBound.height > 1 && b.worldBound.xMax > left) low = Mathf.Min(low, b.worldBound.yMin - 8);
            ordersBox.style.maxHeight = Mathf.Max(320, low - 90);
            if (made.Count > 600) made.Clear();
            RefreshOrders();
        }

        /// <param name="now">Refaz a página toda.</param>
        /// <param name="click">Vem de um clique: mostra já, mesmo que o botão do rato ainda não conste como largado.</param>
        void RefreshOrders(bool now = false, bool click = false)
        {
            if (!OrdersOpen || (!now && !click && Pressing)) return;
            madeLeft = 2;
            string key = ordersTab + (ordersTab == 1 ? $"{game.orders.done.Count} {game.orders.Older}" : "");
            if (now || key != ordersKey)
            {
                ordersKey = key;
                BuildOrdersPage();
            }
            if (ordersTab == 1) return;
            var goals = Goals();
            if (ordersHeld != null && !goals.Exists(g => g.id == ordersHeld)) (ordersHeld, ordersPiece) = (null, -1);
            string row = string.Join("|", goals.ConvertAll(g => g.id + g.now));
            if (row != ordersRowKey) { ordersRowKey = row; FillRow(goals); }
            MarkRow();
            foreach (var a in ordersRowLive) a();
            FillDetail(goals);
            foreach (var a in ordersLive) a();
        }

        void BuildOrdersPage()
        {
            ordersBox.Clear();
            ordersLive.Clear();
            ordersRowLive.Clear();
            ordersRowKey = ordersDetailKey = null;
            var nav = Ui.Box("row", "orders-nav");
            var tabs = new[] { ("flag", "Pedido", 0), ("check", "Feitos", game.orders.done.Count + game.orders.Older) };
            for (int i = 0; i < tabs.Length; i++)
            {
                int ii = i;
                var b = Ui.Button("", () => { ordersTab = ii; LookAtNow(); RefreshOrders(true); }, "orders-tab");
                b.name = "orders-tab-" + i;
                b.EnableInClassList("on", ordersTab == i);
                b.Add(new Icon(tabs[i].Item1, 23));
                b.Add(Ui.Text(tabs[i].Item2));
                if (tabs[i].Item3 > 0) b.Add(Ui.Text(tabs[i].Item3.ToString(), "orders-count"));
                nav.Add(b);
            }
            var close = Ui.IconButton("x", null, CloseOrders, 16, "orders-close");
            close.name = "orders-close";
            close.tooltip = "Fechar (P)";
            nav.Add(close);
            ordersBox.Add(nav);
            var body = Scroll("orders-list");
            body.name = "orders-list";
            ordersBox.Add(body);
            ordersFoot = Ui.Box("row", "orders-foot");
            ordersBox.Add(ordersFoot);
            if (ordersTab == 1) { ordersFoot.style.display = DisplayStyle.None; FillDone(body); return; }

            var choose = Group(body, "Agora e a seguir");
            var skip = Ui.Button("", game.SkipOrder, "orders-skip");
            skip.name = "order-skip";
            choose.parent.Add(skip);
            ordersRowLive.Add(() =>
            {
                var o = game.orders.Current;
                bool simple = o == game.orders.simple;
                string text = simple ? "Voltar aos outros" : "Passar à frente";
                if (skip.text != text) skip.text = text;
                skip.tooltip = simple ? "O pedido que estava à espera continua como estava." : o.project != null ? "Esta peça volta a ser pedida mais tarde."
                    : o.delivered == 0 ? "Este pedido sai da lista." : $"Este pedido sai da lista, e {(o.delivered == 1 ? "a que já entregaste não conta" : $"as {o.delivered} que já entregaste não contam")} para outro.";
            });
            ordersRow = new ScrollView(ScrollViewMode.Horizontal) { verticalScrollerVisibility = ScrollerVisibility.Hidden, horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            ordersRow.AddToClassList("orders-row");
            var list = ordersRow;
            choose.Add(list);
            list.RegisterCallback<WheelEvent>(e => { list.scrollOffset += new Vector2((e.delta.y + e.delta.x) * 30, 0); e.StopPropagation(); }, TrickleDown.TrickleDown);
            Button arrow = null;
            bool AtEnd() => list.scrollOffset.x >= list.horizontalScroller.highValue - 4;
            arrow = Ui.IconButton("play", null, () => list.scrollOffset = new Vector2(AtEnd() ? 0 : list.scrollOffset.x + 279, 0), 14, "orders-arrow");
            arrow.name = "orders-more";
            arrow.tooltip = "Ver os outros";
            choose.parent.Add(arrow);
            void Turn() => arrow.EnableInClassList("back", AtEnd());
            list.horizontalScroller.valueChanged += _ => Turn();
            list.contentContainer.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                arrow.style.display = list.contentContainer.layout.width > list.contentViewport.layout.width + 2 ? DisplayStyle.Flex : DisplayStyle.None;
                Turn();
            });
            body.Add(ordersDetail = Ui.Box());
        }

        /// <summary>Uma caixa com o título ao meio. Devolve o sítio onde se põem as coisas.</summary>
        static VisualElement Group(VisualElement to, string title)
        {
            var g = Ui.Box("orders-group");
            g.Add(Ui.Text(title, "orders-title"));
            var inside = Ui.Box();
            g.Add(inside);
            to.Add(g);
            return inside;
        }

        void FillRow(List<Goal> goals)
        {
            ordersRow.Clear();
            // O primeiro é o botão de passar à frente, que se fez com a página.
            ordersRowLive.RemoveRange(1, ordersRowLive.Count - 1);
            for (int i = 0; i < goals.Count; i++)
            {
                var g = goals[i];
                bool simple = g.order == game.orders.simple;
                string price = g.pieces != null ? $"{g.pieces.Min(p => p.price)} a {Ui.Euro(g.pieces.Max(p => p.price))}" : Ui.Euro(g.order.price);
                var b = Piece("order-tile-" + i, thumbs.Part(g.id == g.order.title ? g.id : "projeto" + g.id, g.picture), null, g.id, price, () =>
                {
                    ordersWait?.Pause();
                    ordersOver = null;
                    string held = g.now ? null : g.id;
                    if (held != ordersHeld) (ordersHeld, ordersPiece) = (held, -1);
                    RefreshOrders(click: true);
                }, "small-piece", "order-tile");
                b.userData = g.id;
                b.EnableInClassList("on", g.now);
                b.tooltip = g.id + (g.now ? ": é o que se está a fazer" : simple ? ": material incluído, só com a lâmina" : ": vem a seguir");
                b.RegisterCallback<PointerEnterEvent>(_ => Over(g.id, 70));
                b.RegisterCallback<PointerLeaveEvent>(_ => Over(null, 160));
                ordersRowLive.Add(BarOn(b, () => g.pieces != null ? (g.pieces.Sum(p => p.delivered), g.pieces.Sum(p => p.quantity)) : (g.order.delivered, g.order.quantity)));
                ordersRow.Add(b);
            }
            // Acabados os pedidos fixos, os seguintes são inventados um a um.
            if (!game.orders.Upcoming.Any()) ordersRow.Add(Ui.Text("Depois: peças especiais, sempre diferentes.", "orders-after"));
        }

        /// <summary>Uma barra no fundo de um quadro, que só aparece depois de começado.</summary>
        static Action BarOn(VisualElement tile, Func<(int have, int want)> count)
        {
            var bar = Ui.Box("orders-bar");
            var fill = Ui.Box("orders-fill");
            bar.Add(fill);
            tile.Add(bar);
            return () =>
            {
                var (have, want) = count();
                bar.style.display = have > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                fill.style.width = Length.Percent(100f * have / Mathf.Max(1, want));
            };
        }

        void MarkRow()
        {
            string id = ordersOver ?? ordersHeld;
            foreach (var b in ordersRow.Children()) b.EnableInClassList("seen", id != null && b.userData as string == id);
        }

        /// <summary>Passar o rato num quadro mostra-o por baixo, sem mudar nada. Ao sair, volta o que estava.</summary>
        void Over(string id, int wait)
        {
            ordersWait?.Pause();
            if (!OrdersOpen || id == ordersOver) return;
            ordersWait = ordersBox.schedule.Execute(() => { if (OrdersOpen && ordersTab == 0) { ordersOver = id; RefreshOrders(); } }).StartingIn(wait);
        }

        void FillDetail(List<Goal> goals)
        {
            var l = LookNow(goals);
            var o = l.order;
            bool project = l.goal.pieces != null;
            int parts = o.parts?.Length ?? 0, stages = o.stages?.Length ?? 0;
            var makers = new List<Machine>();
            if (project) foreach (var p in l.goal.pieces) makers.Add(MakerOf(p, -1));
            else for (int i = 0; i < parts + stages; i++) makers.Add(MakerOf(o, i));
            var maker = project ? makers[l.goal.pieces.IndexOf(o)] : l.part >= 0 ? makers[l.part] : MakerOf(o, -1);
            string key = $"{l.goal.id}|{l.name}|{l.part}|{ordersPiece}|{ordersSizes}{ordersTip}|{game.orders.Current.title}|{maker?.GetHashCode()}|{string.Join(",", makers.ConvertAll(m => m != null ? 1 : 0))}";
            if (key == ordersDetailKey) return;
            ordersDetailKey = key;
            ordersLive.Clear();
            ordersDetail.Clear();
            ShowHero(l.shape);
            ordersDetail.Add(Hero(l, project || parts > 0));
            if (ordersTip)
            {
                var tip = Ui.Text(l.how, "orders-tip");
                tip.name = "orders-how";
                ordersDetail.Add(tip);
            }
            if (project)
            {
                var row = Group(ordersDetail, "Peças");
                row.AddToClassList("orders-pieces");
                row.EnableInClassList("four", l.goal.pieces.Count % 3 == 1);
                for (int i = 0; i < l.goal.pieces.Count; i++)
                {
                    var p = l.goal.pieces[i];
                    var b = PieceTile(row, i, p.title, p.target, p.perObject > 1 ? $"{p.part} × {p.perObject}" : p.part, makers[i] != null, p == o);
                    b.Add(Ui.Text(Ui.Euro(p.price), "orders-price"));
                    ordersLive.Add(BarOn(b, () => (p.delivered, p.quantity)));
                }
            }
            if (parts > 0)
            {
                var row = Group(ordersDetail, "Peças");
                row.AddToClassList("orders-pieces");
                row.EnableInClassList("four", parts % 3 == 1);
                for (int i = 0; i < parts; i++) PieceTile(row, i, o.title + (stages > 0 ? "p" : "") + i, o.parts[i], (stages > 0 ? $"{i + 1}. " : "") + o.partNames[i], makers[i] != null, l.part == i);
            }
            if (stages > 0)
            {
                var row = Group(ordersDetail, "Montagem");
                row.AddToClassList("orders-pieces");
                for (int i = 0; i < stages; i++) PieceTile(row, parts + i, o.title + "m" + i, o.stages[i], $"{i + 1}. {o.stageNames[i]}", makers[parts + i] != null, l.part == parts + i);
                var last = PieceTile(row, -1, o.title, o.target, $"{stages + 1}. {o.title}", maker != null && l.part < 0, l.part < 0);
                last.name = "order-part-last";
            }
            if (l.part < 0) Gains(l);
            Materials(l);
            FillFoot(l, makers, maker);
        }

        /// <summary>Três por linha, ou quatro quando com três sobrava uma sozinha.</summary>
        Button PieceTile(VisualElement row, int at, string id, PartShape shape, string name, bool ready, bool on)
        {
            var b = Piece("order-part-" + at, thumbs.Part(id, shape), null, name, null, () => { ordersPiece = ordersPiece == at ? -1 : at; ordersOver = null; RefreshOrders(click: true); }, "order-piece");
            b.EnableInClassList("on", on);
            var mark = Ui.Box("orders-mark", ready ? "ready" : "missing");
            mark.Add(new Icon(ready ? "check" : "arm", 14));
            b.Add(mark);
            b.tooltip = name + (ready ? ": já tens máquina" : ": falta a máquina");
            row.Add(b);
            return b;
        }

        // ---------- A peça grande ----------

        void ShowHero(PartShape s)
        {
            orderMesh.sharedMesh = s.Mesh;
            // As peças pequenas aparecem aumentadas, para se perceber a forma.
            var z = s.size;
            orderMesh.transform.localScale = Vector3.one * Mathf.Clamp(1.05f / Mathf.Max(z.x, Mathf.Max(z.y, z.z)), 1, 2.6f);
            orderRenderer.sharedMaterials = Mats.ForShape(s);
        }

        /// <summary>A peça roda devagar, até se pegar nela.</summary>
        void TurnHero()
        {
            if (heroGrab == null) heroYaw += Time.unscaledDeltaTime * 32;
            orderMesh.transform.localRotation = Quaternion.Euler(heroPitch, 0, 0) * Quaternion.Euler(0, heroYaw, 0);
        }

        VisualElement Hero(Look l, bool small)
        {
            var o = l.order;
            var hero = Ui.Box("orders-hero");
            hero.name = "orders-hero";
            if (small && !ordersSizes) hero.AddToClassList("small");
            if (ordersSizes)
            {
                var sheet = Ui.Box("orders-sheet");
                sheet.name = "orders-sizes";
                foreach (var v in thumbs.Views("pd", l.goal.id + "/" + l.name, l.shape)) sheet.Add(v);
                hero.Add(sheet);
            }
            else
            {
                var view = Ui.Box("orders-view");
                view.style.backgroundImage = Background.FromRenderTexture(OrderImage);
                view.pickingMode = PickingMode.Position;
                view.RegisterCallback<PointerDownEvent>(e => { heroGrab = e.position; view.CapturePointer(e.pointerId); });
                view.RegisterCallback<PointerMoveEvent>(e =>
                {
                    if (!(heroGrab is Vector2 was)) return;
                    Vector2 at = e.position;
                    heroYaw -= (at.x - was.x) * 0.7f;
                    heroPitch = Mathf.Clamp(heroPitch - (at.y - was.y) * 0.6f, -65, 65);
                    heroGrab = at;
                });
                view.RegisterCallback<PointerUpEvent>(e => { heroGrab = null; view.ReleasePointer(e.pointerId); });
                view.RegisterCallback<PointerCaptureOutEvent>(_ => heroGrab = null);
                hero.Add(view);
            }
            var names = Ui.Box("orders-names");
            names.pickingMode = PickingMode.Ignore;
            names.Add(Ui.Text(l.name, "orders-name"));
            if (!ordersSizes)
            {
                var line = Ui.Box("row");
                if (l.part < 0) line.Add(Ui.Text(Ui.Euro(o.price), "orders-worth"));
                string about = l.part >= 0 ? l.Stage ? $"Passo {l.part - o.parts.Length + 1} da montagem" : $"Peça {l.part + 1} de {o.parts.Length}" : o.quantity > 1 ? "cada" : "";
                line.Add(Ui.Text(about, "orders-each"));
                names.Add(line);
            }
            hero.Add(names);
            var buttons = Ui.Box("row", "orders-tools");
            var large = Ui.IconButton("zoom", null, () => OpenLarge(l.name, l.shape), 17, "orders-tool");
            large.name = "orders-zoom";
            large.tooltip = "Ver em grande";
            buttons.Add(large);
            // Com três botões, o nome tem de acabar antes deles.
            names.style.right = 184;
            var sizes = Ui.IconButton("blade", "Medidas", () => { ordersSizes = !ordersSizes; RefreshOrders(click: true); }, 18, "orders-tool");
            sizes.name = "orders-measure";
            sizes.EnableInClassList("on", ordersSizes);
            buttons.Add(sizes);
            var how = Ui.Button("?", () => { ordersTip = !ordersTip; RefreshOrders(click: true); }, "orders-tool", "orders-ask");
            how.name = "orders-ask";
            how.tooltip = "Como se faz";
            how.EnableInClassList("on", ordersTip);
            buttons.Add(how);
            hero.Add(buttons);
            if (l.part >= 0) return hero;
            if (!ordersSizes)
            {
                var count = Ui.Box("row", "orders-have");
                count.pickingMode = PickingMode.Ignore;
                count.Add(LiveText(ordersLive, () => o.delivered.ToString(), "orders-number"));
                count.Add(Ui.Text(" de " + o.quantity, "orders-want"));
                hero.Add(count);
            }
            var bar = Ui.Box("orders-herobar");
            var fill = Ui.Box("orders-fill");
            bar.Add(fill);
            hero.Add(bar);
            ordersLive.Add(() => fill.style.width = Length.Percent(100f * o.delivered / Mathf.Max(1, o.quantity)));
            return hero;
        }

        // ---------- Dinheiro e material ----------

        void Gains(Look l)
        {
            var o = l.order;
            var row = Group(ordersDetail, "Quanto ganhas");
            row.AddToClassList("row");
            int cost = o == game.orders.simple ? 0 : o.partRaws != null ? o.partRaws.Sum(Balance.RawPrice) : Balance.RawPrice(o.raw);
            void Cell(string name, int gain, int less)
            {
                var c = Ui.Box("orders-cell");
                c.Add(Ui.Text(name, "orders-say"));
                c.Add(Ui.Text(Signed(gain), "orders-gain", gain < 0 ? "below" : "above"));
                c.Add(Ui.Text(less == 0 ? "material incluído" : "material − " + Ui.Euro(less), "orders-say"));
                row.Add(c);
            }
            Cell(o.quantity > 1 ? "Cada um" : "Ao entregar", o.price - cost, cost);
            if (o.quantity > 1) Cell($"Os {o.quantity}", (o.price - cost) * o.quantity, cost * o.quantity);
        }

        /// <summary>Um camião traz duas cargas. Em dívida, só o que falta.</summary>
        int TruckOf(RawKind k) => game.InDebt ? Mathf.Clamp(game.Lacking(k), Warehouse.LoadSize, Warehouse.LoadSize * 2) : Warehouse.LoadSize * 2;

        void Materials(Look l)
        {
            var o = l.order;
            var w = game.warehouse;
            bool free = o == game.orders.simple;
            var box = Group(ordersDetail, "Material");
            foreach (var kind in l.raws)
            {
                var k = kind;
                int Missing() => free ? 0 : w.Unlimited(k) ? 0 : Mathf.Max(0, o.Uses(k) * (o.quantity - o.delivered) - w.Have(k));
                box.Add(LiveBox(ordersLive, () => $"{w.HasShelf(k)}{w.Stored(k)} {w.Outside(k)} {Missing()} {game.InDebt}{game.RefuseRaw(k, TruckOf(k))}", () =>
                {
                    int missing = Missing(), coming = w.Outside(k), n = TruckOf(k);
                    bool shelf = w.HasShelf(k);
                    var all = Ui.Box();
                    var r = Ui.Box("row", "orders-raw");
                    var pic = thumbs.Raw(k);
                    pic.AddToClassList("orders-raw-pic");
                    r.Add(pic);
                    var t = Ui.Box("grow");
                    t.Add(Ui.Text(k.ToString(), "orders-raw-name"));
                    var line = Ui.Box("row", "orders-raw-line");
                    line.Add(Ui.Text((w.Unlimited(k) ? "Estante sem fim" : shelf ? w.Stored(k) + " na estante" : "Sem estante") + (coming > 0 ? $", {coming} a caminho" : "") + ",", "orders-say"));
                    line.Add(Ui.Text(free ? "vem incluído" : missing > 0 ? "faltam " + missing : "chega", "orders-say", "orders-enough", missing > 0 ? "few" : "above"));
                    t.Add(line);
                    r.Add(t);
                    all.Add(r);
                    if (!shelf)
                    {
                        var put = Ui.IconButton("shelf", "Pôr estante", () => { Pick(k); CloseOrders(); game.build.SetMode(BuildMode.Shelf); }, 18, "primary", "orders-buy");
                        put.name = "order-shelf-" + k;
                        r.Add(put);
                    }
                    else if (missing > 0 && coming == 0)
                    {
                        string no = game.RefuseRaw(k, n);
                        var buy = Ui.IconButton("truck", $"{n} · {Ui.Euro(Balance.RawTotal(k, n))}", () =>
                        {
                            if (game.OrderRaw(k, n)) Toast($"Vem aí um camião com {RawLoad.Title(k, n)}.", false);
                            RefreshOrders();
                        }, 18, "primary", "orders-buy");
                        buy.name = "order-raw";
                        buy.tooltip = game.InDebt ? "Encomendar só o que falta" : "Encomendar um camião";
                        buy.SetEnabled(no == null);
                        r.Add(buy);
                        if (no != null) all.Add(Ui.Text(no, "sheet-bad", "wrap"));
                    }
                    return all;
                }, "orders-raw-box"));
            }
        }

        // ---------- Os botões de baixo ----------

        void FillFoot(Look l, List<Machine> makers, Machine maker)
        {
            ordersFoot.Clear();
            var o = l.order;
            if (maker != null)
            {
                var see = Ui.IconButton("arm", "Ver a máquina", () => { CloseOrders(); GoTo(maker); }, 22, "orders-do");
                see.name = "order-see";
                ordersFoot.Add(see);
            }
            void Green(string name, string icon, string text, Action click)
            {
                var b = Ui.IconButton(icon, text, click, 20, "primary", "orders-do");
                b.name = name;
                ordersFoot.Add(b);
            }
            if (o != game.orders.Current)
            {
                // A Oficina só compara com o pedido atual: para os outros ainda não há o que desenhar.
                if (o == game.orders.simple) Green("order-simple", "play", "Fazer esta encomenda", () => { game.TakeSimpleOrder(); LookAtNow(); RefreshOrders(true); });
                else ordersFoot.Add(Ui.Text(o.delivered >= o.quantity ? "Esta já está feita." : "Começa quando chegar a vez.", "orders-later"));
                return;
            }
            int part = l.part;
            // Num pedido de várias peças, começa pela primeira que ainda não tem máquina, e só depois a montagem.
            if (o.parts != null && part < 0 && maker == null)
            {
                part = makers.FindIndex(m => m == null);
                if (part < 0) part = o.parts.Length;
            }
            bool piece = o.parts != null && part >= 0 && part < o.parts.Length;
            string say = maker != null ? "Outra máquina" : piece ? "Desenhar " + o.partNames[part].ToLower() : o.parts != null ? "Desenhar montagem" : "Desenhar máquina";
            Green("order-draw", "plus", say, () => game.OpenWorkshop(null, null, o.parts == null ? (int?)null : piece ? part : -1));
        }

        // ---------- Feitos ----------

        void FillDone(VisualElement body)
        {
            var book = game.orders;
            if (book.done.Count == 0)
            {
                var none = Ui.Box("drawer-none");
                none.Add(new Icon("flag", 40));
                none.Add(Ui.Text("Ainda não acabaste nenhum pedido"));
                body.Add(none);
                return;
            }
            int n = book.done.Count + book.Older;
            var total = Ui.Box("row", "orders-total");
            total.Add(Ui.Text((n == 1 ? "1 pedido feito, " : n + " pedidos feitos, ") + (book.Older > 0 ? "os últimos valeram " : "")));
            total.Add(Ui.Text(Ui.Euro(book.done.Sum(o => o.quantity * o.price)), "above"));
            body.Add(total);
            body.Add(Ui.Text($"A saída continua a comprar estas peças, ao preço do canto: {Balance.PastPrice}% do que pagavam.", "orders-past"));
            var sells = new HashSet<Order>(book.Past());
            var grid = Ui.Box("orders-done");
            for (int i = book.done.Count - 1; i >= 0; i--)
            {
                var o = book.done[i];
                var t = Ui.Box("orders-past-tile");
                t.name = "order-done-" + i;
                var pic = thumbs.Part(o.title, o.target);
                pic.AddToClassList("orders-past-pic");
                t.Add(pic);
                if (sells.Contains(o)) t.Add(Ui.Text(Ui.Euro(o.PastPrice), "orders-price"));
                t.Add(Ui.Text(o.title, "orders-past-name"));
                t.Add(Ui.Text($"{o.quantity} · {Ui.Euro(o.quantity * o.price)}", "orders-past-sum"));
                grid.Add(t);
            }
            body.Add(grid);
        }
    }
}
