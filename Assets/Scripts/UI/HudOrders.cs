using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Pedidos: a fila com os cartões, o pedido aberto e o quadro do canto. O aspeto é o do desenho "Pedidos" do documento "Factory: páginas e funcionalidades".
    /// Só mostra o que o jogo já faz: ficam de fora as soltas, os contratos e os requisitos, que ainda não têm regras.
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

        VisualElement bottomBox, heroSizes;
        /// <summary>A fila ou um pedido aberto.</summary>
        public bool OrdersOpen => strip == Strip.Orders || opened == Window.Order;
        int ordersTab, ordersPage;
        /// <summary>O pedido que se está a ver. Null: o atual.</summary>
        string ordersHeld;
        int ordersPiece = -1;
        bool ordersSizes, ordersMany, ordersFromList;
        string ordersDetailKey;
        readonly List<Action> ordersLive = new List<Action>();
        float heroYaw, heroPitch;
        Vector2? heroGrab;

        /// <summary>A tecla P: abre e fecha a fila dos pedidos.</summary>
        public void ToggleOrders() { if (OrdersOpen) CloseOrders(); else ListOrders(0); }

        /// <summary>O cartão de cima: abre e fecha o pedido atual.</summary>
        void ToggleOrder() { if (opened == Window.Order) CloseOrders(); else OpenOrders(0); }

        void ListOrders(int onTab)
        {
            if (opened != Window.None) Open(Window.None);
            if (MenuOpen) ShowMenu(false);
            ShowHelp(false);
            if (game.build.Mode != BuildMode.Select) game.build.SetMode(BuildMode.Select);
            Let();
            (ordersTab, ordersPage) = (onTab, 0);
            OpenStrip(Strip.Orders, true);
        }

        /// <summary>0 abre o pedido atual e 1 a fila dos que já se fizeram.</summary>
        public void OpenOrders(int onTab)
        {
            if (onTab == 1) { ListOrders(1); return; }
            ShowOrder(null, false);
        }

        void ShowOrder(string id, bool fromList)
        {
            (ordersHeld, ordersPiece, ordersSizes, ordersFromList) = (id, -1, false, fromList);
            Open(Window.Order);
        }

        public void CloseOrders()
        {
            if (strip == Strip.Orders) CloseStrip();
            if (opened == Window.Order) Open(Window.None);
        }

        /// <summary>O X de um pedido aberto volta à fila, se foi de lá que se veio.</summary>
        void LeaveOrder()
        {
            bool back = ordersFromList;
            Open(Window.None);
            if (back) ListOrders(0);
        }

        /// <summary>Ao abrir e ao fechar um pedido: a peça que roda no cartão de cima é a mesma que aqui se vê em grande.</summary>
        void DressHero()
        {
            CloseLarge();
            made.Clear();
            ordersLive.Clear();
            heroGrab = null;
            orderCard.EnableInClassList("open", opened == Window.Order);
            if (opened == Window.Order) (heroYaw, heroPitch) = (-32, 0);
            else { heroPitch = 0; ShowHero(game.orders.Current.target); }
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
            var g = goals.Find(o => o.id == ordersHeld) ?? goals[0];
            int piece = ordersPiece;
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

        // ---------- A fila ----------

        string OrdersKey() => ordersTab + "|" + game.orders.done.Count + "|" + string.Join("|", Goals().ConvertAll(g => g.id + g.now + Counted(g)));

        static (int have, int want) Counted(Goal g) => g.pieces != null ? (g.pieces.Sum(p => p.delivered), g.pieces.Sum(p => p.quantity)) : (g.order.delivered, g.order.quantity);

        void OrdersFile()
        {
            var book = game.orders;
            var goals = Goals();
            // Sem a largura certa, a fila refazia-se em todas as imagens e perdia cliques.
            float wide = FileWide;
            if (!(wide > 100)) wide = 1560;
            stripBox.style.width = wide;
            int all = book.done.Count + book.Older, fit = CardsIn(wide), n = ordersTab == 0 ? goals.Count : book.done.Count, last = Mathf.Max(0, (n - 1) / fit);
            ordersPage = Mathf.Clamp(ordersPage, 0, last);
            FileTabs("orders-tab-", new[] { "A fazer", "Feitos" }, new[] { "list", "check" }, ordersTab, t => { (ordersTab, ordersPage, pinned) = (t, 0, true); RefreshStrip(); }, (ordersPage, last, p => { (ordersPage, pinned) = (p, true); RefreshStrip(); }),
                null, i => i == 1 && all > 0 ? all.ToString() : null);
            var row = FileRow("orders");
            void Tag(VisualElement card, string text, bool on)
            {
                var t = Place(Ui.Box(), 5, 5);
                (t.style.backgroundColor, t.style.paddingLeft, t.style.paddingRight) = (new Color(Panel.r, Panel.g, Panel.b, 0.88f), 6, 6);
                Round(t, 4);
                t.Add(Say(text, 16, on ? Gold : (Color?)null));
                card.Q("card-back").Add(t);
            }
            if (ordersTab == 1)
            {
                if (n == 0) { row.Add(ToldBy("Ainda não acabaste nenhum pedido.")); return; }
                var sells = new HashSet<Order>(book.Past());
                for (int i = n - 1 - ordersPage * fit, k = 0; i >= 0 && k < fit; i--, k++)
                {
                    var o = book.done[i];
                    var c = FileCard(row, "order-done-" + i, o.title, $"{o.quantity} por {Ui.Euro(o.quantity * o.price)}", thumbs.Part(o.title, o.target), false, () => OpenLarge(o.title, o.target),
                        sells.Contains(o) ? $"{o.title}: a saída continua a comprar esta peça, a {Ui.Euro(o.PastPrice)} cada." : o.title);
                    if (sells.Contains(o)) Tag(c, Ui.Euro(o.PastPrice), false);
                }
                var say = ToldBy($"Valeram {Ui.Euro(book.done.Sum(o => o.quantity * o.price))}. No canto, o que a saída ainda paga por cada uma.");
                say.style.marginTop = 8;
                stripBox.Add(say);
                return;
            }
            for (int i = ordersPage * fit; i < Mathf.Min(n, (ordersPage + 1) * fit); i++)
            {
                var g = goals[i];
                bool simple = g.order == book.simple;
                var (have, want) = Counted(g);
                string price = g.pieces != null ? $"{g.pieces.Min(p => p.price)} a {Ui.Euro(g.pieces.Max(p => p.price))}" : Ui.Euro(g.order.price);
                var c = FileCard(row, "order-tile-" + i, g.id == "Foguetão: corpo e nariz" ? "Corpo e nariz" : g.id, g.now || have > 0 ? $"{have} de {want}: {price}" : want > 1 ? $"{want} × {price}" : price, thumbs.Part(g.id == g.order.title ? g.id : "projeto" + g.id, g.picture), g.now,
                    () => ShowOrder(g.now ? null : g.id, true), g.id + (g.now ? ": é o que se está a fazer" : simple ? ": material incluído, só com a lâmina" : ": vem a seguir"));
                Tag(c, g.now ? "Agora" : simple ? "Sempre" : i == 1 ? "A seguir" : "Depois", g.now);
                if (have > 0) CardBar(c, have / (float)Mathf.Max(1, want), 0, false);
            }
            // Acabados os pedidos fixos, os seguintes são inventados um a um.
            if (!book.Upcoming.Any() && ordersPage == last) { var say = ToldBy("Depois: peças especiais, sempre diferentes."); say.style.marginTop = 8; stripBox.Add(say); }
        }

        /// <summary>Uma frase por baixo ou no lugar dos cartões, com fundo para se ler por cima da fábrica.</summary>
        static Label ToldBy(string text)
        {
            var l = Say(text, 16);
            (l.style.backgroundColor, l.style.paddingLeft, l.style.paddingRight, l.style.paddingTop, l.style.paddingBottom, l.style.alignSelf) = (Glassy, 12, 12, 6, 6, Align.Center);
            Round(l, 6);
            return l;
        }

        // ---------- Um pedido aberto ----------

        void BuildOrder()
        {
            ordersDetailKey = null;
            RefreshOrders();
            windowLive.Add(() => RefreshOrders());
        }

        /// <param name="click">Vem de um clique: mostra já, mesmo que o botão do rato ainda não conste como largado.</param>
        void RefreshOrders(bool click = false)
        {
            if (opened != Window.Order || !click && Pressing && ordersDetailKey != null) return;
            madeLeft = 2;
            if (made.Count > 600) made.Clear();
            var goals = Goals();
            if (ordersHeld != null && !goals.Exists(g => g.id == ordersHeld)) (ordersHeld, ordersPiece) = (null, -1);
            FillOrder(goals);
            foreach (var a in ordersLive) a();
        }

        void FillOrder(List<Goal> goals)
        {
            var l = LookNow(goals);
            var o = l.order;
            bool project = l.goal.pieces != null;
            int parts = o.parts?.Length ?? 0, stages = o.stages?.Length ?? 0;
            var makers = new List<Machine>();
            if (project) foreach (var p in l.goal.pieces) makers.Add(MakerOf(p, -1));
            else for (int i = 0; i < parts + stages; i++) makers.Add(MakerOf(o, i));
            var maker = project ? makers[l.goal.pieces.IndexOf(o)] : l.part >= 0 ? makers[l.part] : MakerOf(o, -1);
            string key = $"{l.goal.id}|{l.name}|{l.part}|{ordersPiece}|{ordersSizes}|{game.orders.Current.title}|{maker?.GetHashCode()}|{string.Join(",", makers.ConvertAll(m => m != null ? 1 : 0))}";
            if (key == ordersDetailKey) return;
            ordersDetailKey = key;
            ordersLive.Clear();
            var at = window.Q<ScrollView>("order-list")?.scrollOffset ?? default;
            window.Clear();
            ordersMany = project || parts > 0;
            DressPage(Window.Order);
            ShowHero(l.shape);
            var body = Ui.Box("row");
            (body.name, body.style.alignItems, body.style.flexGrow, body.style.minHeight) = ("orders-hero", Align.Stretch, 1, 0);
            window.Add(body);

            if (ordersMany)
            {
                var left = Column(body, 250, false, 14);
                var title = Cut(Big(l.goal.id, 20));
                title.style.marginBottom = 8;
                left.Add(title);
                var list = Scroll("grow");
                list.name = "order-list";
                left.Add(list);
                void Part(int i, string id, PartShape shape, string name, Func<string> under, bool good, bool on, string tip, Func<float> share = null)
                {
                    var b = Tap(i < 0 ? "order-part-last" : "order-part-" + i, () => { ordersPiece = ordersPiece == i ? -1 : i; RefreshOrders(true); }, on ? Lit : Slab, on ? Lit : SlabOver, 6);
                    (b.style.height, b.style.justifyContent, b.style.marginBottom, b.style.paddingLeft, b.style.paddingRight, b.style.flexShrink, b.tooltip) = (58, Justify.FlexStart, 6, 6, 8, 0, tip);
                    Border(b, 2, on ? Gold : Color.clear);
                    if (on) b.AddToClassList("on");
                    var pic = Bare(thumbs.Part(id, shape));
                    (pic.style.width, pic.style.height, pic.style.flexGrow, pic.style.flexShrink, pic.style.marginRight) = (56, 46, 0, 0, 8);
                    b.Add(pic);
                    var names = Ui.Box();
                    (names.style.flexGrow, names.style.flexShrink, names.style.flexBasis) = (1, 1, 0);
                    names.Add(Cut(Big(name, 16)));
                    var u = Say("", 16, good ? Gain : Faint);
                    names.Add(u);
                    void See() { string now = under(); if (u.text != now) u.text = now; }
                    See();
                    ordersLive.Add(See);
                    b.Add(names);
                    if (share != null)
                    {
                        var bar = Place(Bar(Green, 4, share(), true), 6, null, 6, 3, height: 4);
                        ordersLive.Add(() => bar[0].style.width = Length.Percent(100 * share()));
                        b.Add(bar);
                    }
                    list.Add(b);
                }
                void Head(string text) { var h = Say(text, 16, Faint); (h.style.marginBottom, h.style.marginTop) = (4, list.contentContainer.childCount > 0 ? 6 : 0); list.Add(h); }
                if (project)
                    for (int i = 0; i < l.goal.pieces.Count; i++)
                    {
                        var p = l.goal.pieces[i];
                        Part(i, p.title, p.target, p.perObject > 1 ? $"{p.part} × {p.perObject}" : p.part, () => $"{p.delivered} de {p.quantity}, {Ui.Euro(p.price)}", p.delivered >= p.quantity, p == o, p.part + (makers[i] != null ? ": já tens máquina" : ": falta a máquina"), () => p.delivered / (float)Mathf.Max(1, p.quantity));
                    }
                else
                {
                    string Ready(bool yes) => yes ? "Já tens máquina" : "Falta a máquina";
                    if (stages > 0) Head("Peças");
                    for (int i = 0; i < parts; i++) { bool yes = makers[i] != null; Part(i, o.title + (stages > 0 ? "p" : "") + i, o.parts[i], (stages > 0 ? $"{i + 1}. " : "") + o.partNames[i], () => Ready(yes), yes, l.part == i, o.partNames[i]); }
                    if (stages > 0)
                    {
                        Head("Montagem");
                        for (int i = 0; i < stages; i++) { bool yes = makers[parts + i] != null; Part(parts + i, o.title + "m" + i, o.stages[i], $"{i + 1}. {o.stageNames[i]}", () => Ready(yes), yes, l.part == parts + i, o.stageNames[i]); }
                    }
                    bool whole = maker != null && l.part < 0;
                    Part(-1, o.title, o.target, stages > 0 ? $"{stages + 1}. {o.title}" : "Tudo junto", () => l.part >= 0 ? "Ver" : Ready(whole), whole, l.part < 0, o.title);
                }
                if (at != default) list.schedule.Execute(() => list.scrollOffset = at);
            }

            // A peça, com as medidas, e o que se pode fazer com o desenho.
            var middle = Column(body, ordersSizes ? 420 : 340, false, 18);
            middle.style.justifyContent = Justify.Center;
            middle.Add(ordersSizes ? Drawings(l) : Hero(l.shape));
            var tools = Line();
            (tools.style.justifyContent, tools.style.marginTop) = (Justify.Center, 6);
            tools.Add(Say("Em centímetros", 16, Faint));
            void Tool(string id, string icon, string text, string tip, bool on, Action click)
            {
                var b = Choice(id, on, click, Slab, SlabOver, 32, 11, 5);
                (b.style.marginLeft, b.tooltip) = (9, tip);
                b.Add(Mark(icon, 16, text != null ? 7 : 0));
                if (text != null) b.Add(Say(text, 16));
                tools.Add(b);
            }
            Tool("orders-zoom", "zoom", null, "Ver em grande", false, () => OpenLarge(l.name, l.shape));
            Tool("orders-measure", "blade", "De três lados", "As medidas vistas de cima, de frente e de lado", ordersSizes, () => { ordersSizes = !ordersSizes; RefreshOrders(true); });
            middle.Add(tools);

            var right = Column(body, 0, false);
            var head = Line();
            head.style.justifyContent = Justify.SpaceBetween;
            var name = Big(l.name, 25);
            name.AddToClassList("orders-name");
            (name.style.whiteSpace, name.style.flexShrink) = (WhiteSpace.Normal, 1);
            head.Add(name);
            var x = Leave(LeaveOrder);
            x.name = "orders-close";
            head.Add(x);
            right.Add(head);
            var how = Say(l.how, 16, Faint);
            (how.name, how.style.whiteSpace) = ("orders-how", WhiteSpace.Normal);
            right.Add(how);
            right.Add(Rule());
            VisualElement facts = right;
            if (ordersMany) { var roll = Scroll("grow"); right.Add(roll); facts = roll.contentContainer; }
            if (l.part >= 0) Fact(facts, l.Stage ? "Passo da montagem" : "Peça", l.Stage ? $"{l.part - parts + 1} de {stages}" : $"{l.part + 1} de {parts}");
            else
            {
                Fact(facts, "Entregues", "").name = "order-have";
                ordersLive.Add(() => { var n = facts.Q<Label>("order-have"); string now = $"{o.delivered} de {o.quantity}"; if (n.text != now) n.text = now; });
                Fact(facts, o.quantity > 1 ? "Cada uma" : "Ao entregar", Ui.Euro(o.price), Gold);
                int cost = o == game.orders.simple ? 0 : o.partRaws != null ? o.partRaws.Sum(Balance.RawPrice) : Balance.RawPrice(o.raw);
                Fact(facts, "Depois de pago o material", cost == 0 ? "Material incluído" : Pay(o.price - cost) + (o.quantity > 1 ? $", ao todo {Pay((o.price - cost) * o.quantity)}" : ""), cost > o.price ? Wrong : (Color?)null);
            }
            Materials(facts, l);
            if (!ordersMany) { var gap = new VisualElement(); gap.style.flexGrow = 1; right.Add(gap); }
            Foot(right, l, makers, maker);
        }

        /// <summary>As três vistas com as medidas, lado a lado.</summary>
        VisualElement Drawings(Look l)
        {
            var sheet = Ui.Box("orders-sheet");
            sheet.name = "orders-sizes";
            (sheet.style.position, sheet.style.height, sheet.style.flexGrow, sheet.style.backgroundColor) = (Position.Relative, 230, 0, Inset);
            sheet.style.left = sheet.style.right = sheet.style.top = sheet.style.bottom = StyleKeyword.Auto;
            Round(sheet, 6);
            foreach (var v in thumbs.Views("pd", l.goal.id + "/" + l.name, l.shape)) sheet.Add(v);
            return sheet;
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
            if (heroGrab == null && opened != Window.Order) heroYaw += Time.unscaledDeltaTime * 32;
            orderMesh.transform.localRotation = Quaternion.Euler(heroPitch, 0, 0) * Quaternion.Euler(0, heroYaw, 0);
        }

        /// <summary>A peça a três dimensões com as medidas à volta. Agarra-se para a rodar, e as medidas acompanham.</summary>
        VisualElement Hero(PartShape s)
        {
            const float Wide = 340, Tall = 250;
            var view = Ui.Box("orders-view");
            (view.style.width, view.style.height, view.style.flexShrink, view.style.flexGrow, view.style.backgroundImage) = (Wide, Tall, 0, 0, Background.FromRenderTexture(OrderImage));
            view.style.position = Position.Relative;
            view.style.left = view.style.right = view.style.top = view.style.bottom = StyleKeyword.Auto;
            view.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            view.pickingMode = PickingMode.Position;
            var box = s.Mesh.bounds;
            Vector3 size = s.size * 100;
            var marks = new Label[3];
            for (int i = 0; i < 3; i++)
            {
                marks[i] = Big(Mathf.RoundToInt(size[i]).ToString(), 17);
                (marks[i].style.position, marks[i].style.width, marks[i].style.unityTextAlign, marks[i].pickingMode) = (Position.Absolute, 60, TextAnchor.MiddleCenter, PickingMode.Ignore);
                view.Add(marks[i]);
            }
            var lines = new (Vector2 a, Vector2 b)[3];
            void Work()
            {
                // A imagem é 640 por 420 e fica ao meio do quadro.
                float k = Mathf.Min(Wide / 640, Tall / 420), left = (Wide - 640 * k) / 2, top = (Tall - 420 * k) / 2;
                var t = orderMesh.transform;
                t.localRotation = Quaternion.Euler(heroPitch, 0, 0) * Quaternion.Euler(0, heroYaw, 0);
                Vector2 On(Vector3 corner) { var p = orderCam.WorldToViewportPoint(t.TransformPoint(box.center + Vector3.Scale(box.extents, corner))); return new Vector2(left + p.x * 640 * k, top + (1 - p.y) * 420 * k); }
                var centre = On(Vector3.zero);
                for (int axis = 0; axis < 3; axis++)
                {
                    float best = float.MinValue;
                    for (int c = 0; c < 4; c++)
                    {
                        var from = Vector3.zero;
                        from[axis] = -1;
                        from[(axis + 1) % 3] = (c & 1) == 0 ? -1 : 1;
                        from[(axis + 2) % 3] = (c & 2) == 0 ? -1 : 1;
                        var to = from;
                        to[axis] = 1;
                        Vector2 a = On(from), b = On(to), m = (a + b) / 2 - centre;
                        // A altura marca-se à esquerda, e as outras duas por baixo.
                        float worth = axis == 1 ? -m.x : m.y;
                        if (worth > best) (best, lines[axis]) = (worth, (a, b));
                    }
                    var (p, q) = lines[axis];
                    Vector2 mid = (p + q) / 2, along = (q - p).normalized, away = new Vector2(-along.y, along.x);
                    if (Vector2.Dot(away, mid - centre) < 0) away = -away;
                    lines[axis] = (p + away * 13, q + away * 13);
                    var at = mid + away * 32;
                    (marks[axis].style.left, marks[axis].style.top) = (Mathf.Clamp(at.x - 30, -8, Wide - 52), Mathf.Clamp(at.y - 12, 0, Tall - 24));
                }
                view.MarkDirtyRepaint();
            }
            view.generateVisualContent += c =>
            {
                var p = c.painter2D;
                (p.strokeColor, p.lineWidth) = (Words, 2);
                foreach (var (a, b) in lines)
                {
                    Vector2 along = (b - a).normalized, side = new Vector2(-along.y, along.x) * 6;
                    p.BeginPath();
                    p.MoveTo(a); p.LineTo(b);
                    p.MoveTo(a - side); p.LineTo(a + side);
                    p.MoveTo(b - side); p.LineTo(b + side);
                    p.Stroke();
                }
            };
            Work();
            view.RegisterCallback<PointerDownEvent>(e => { heroGrab = e.position; view.CapturePointer(e.pointerId); });
            view.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!(heroGrab is Vector2 was)) return;
                Vector2 at = e.position;
                heroYaw -= (at.x - was.x) * 0.7f;
                heroPitch = Mathf.Clamp(heroPitch - (at.y - was.y) * 0.6f, -65, 65);
                heroGrab = at;
                Work();
            });
            view.RegisterCallback<PointerUpEvent>(e => { heroGrab = null; view.ReleasePointer(e.pointerId); });
            view.RegisterCallback<PointerCaptureOutEvent>(_ => heroGrab = null);
            return heroSizes = view;
        }

        // ---------- Dinheiro e material ----------

        /// <summary>Um camião traz duas cargas. Em dívida, só o que falta.</summary>
        int TruckOf(RawKind k) => game.InDebt ? Mathf.Clamp(game.Lacking(k), Warehouse.LoadSize, Warehouse.LoadSize * 2) : Warehouse.LoadSize * 2;

        /// <summary>O que ainda falta deste material para acabar o pedido, contando com o que já vem a caminho.</summary>
        int MissingOf(Order o, RawKind k) => o == game.orders.simple || game.warehouse.Unlimited(k) ? 0 : Mathf.Max(0, o.Uses(k) * (o.quantity - o.delivered) - game.warehouse.Have(k));

        void Materials(VisualElement to, Look l)
        {
            var o = l.order;
            var w = game.warehouse;
            bool free = o == game.orders.simple;
            to.Add(Rule());
            var title = Say("Vem de", 16, Faint);
            title.style.marginBottom = 3;
            to.Add(title);
            foreach (var kind in l.raws)
            {
                var k = kind;
                to.Add(LiveBox(ordersLive, () => $"{w.HasShelf(k)}{w.Stored(k)} {w.Outside(k)} {MissingOf(o, k)} {game.InDebt}{game.RefuseRaw(k, TruckOf(k))}", () =>
                {
                    int missing = MissingOf(o, k), coming = w.Outside(k), n = TruckOf(k);
                    bool shelf = w.HasShelf(k);
                    var all = Ui.Box();
                    var r = Line();
                    r.style.minHeight = 48;
                    var pic = Bare(thumbs.Raw(k));
                    (pic.style.width, pic.style.height, pic.style.flexGrow, pic.style.flexShrink, pic.style.marginRight) = (54, 44, 0, 0, 10);
                    r.Add(pic);
                    var t = Ui.Box();
                    (t.style.flexGrow, t.style.flexShrink, t.style.flexBasis) = (1, 1, 0);
                    t.Add(Cut(Big(k.ToString(), 17)));
                    t.Add(Say((w.Unlimited(k) ? "Estante sem fim" : shelf ? w.Stored(k) + " na estante" : "Sem estante") + (coming > 0 ? $", {coming} a caminho" : "") + ", " + (free ? "vem incluído" : missing > 0 ? "faltam " + missing : "chega"), 16, missing > 0 ? Wrong : Faint));
                    r.Add(t);
                    all.Add(r);
                    if (!shelf) r.Add(PageButton("order-shelf-" + k, "shelf", "Pôr estante", () => { Pick(k); CloseOrders(); game.build.SetMode(BuildMode.Shelf); }, Slab, true, 38));
                    else if (missing > 0 && coming == 0)
                    {
                        string no = game.RefuseRaw(k, n);
                        var buy = PageButton("order-raw", "truck", $"Encomendar {n}: {Ui.Euro(Balance.RawTotal(k, n))}", () =>
                        {
                            if (game.OrderRaw(k, n)) Toast($"Vem aí um camião com {RawLoad.Title(k, n)}.", false);
                            RefreshOrders();
                        }, Slab, true, 38);
                        buy.SetEnabled(no == null);
                        buy.style.opacity = no == null ? 1 : 0.4f;
                        r.Add(buy);
                        if (no != null) { var why = Say(no, 16, Wrong); why.style.whiteSpace = WhiteSpace.Normal; all.Add(why); }
                    }
                    return all;
                }));
            }
        }

        // ---------- Os botões de baixo ----------

        void Foot(VisualElement to, Look l, List<Machine> makers, Machine maker)
        {
            var o = l.order;
            var foot = Line();
            (foot.style.marginTop, foot.style.marginRight, foot.style.flexShrink) = (10, -8, 0);
            to.Add(foot);
            void Do(string id, string icon, string text, Action click, bool main, string tip = null)
            {
                var b = PageButton(id, icon, text, click, main ? Gold : Slab, true, 48);
                (b.style.flexGrow, b.style.flexShrink, b.style.marginRight, b.style.paddingLeft, b.style.paddingRight, b.tooltip) = (main ? 2 : 1, 1, 8, 10, 10, tip);
                foot.Add(b);
            }
            if (maker != null) Do("order-see", "arm", "Ver a máquina", () => { CloseOrders(); GoTo(maker); }, true);
            if (o != game.orders.Current)
            {
                // A Oficina só compara com o pedido atual: para os outros ainda não há o que desenhar.
                if (o == game.orders.simple) Do("order-simple", "play", "Fazer esta encomenda", () => { game.TakeSimpleOrder(); (ordersHeld, ordersPiece) = (null, -1); RefreshOrders(true); }, true);
                else foot.Add(Say(o.delivered >= o.quantity ? "Esta já está feita." : "Começa quando chegar a vez.", 17, Faint));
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
            Do("order-draw", "plus", say, () => game.OpenWorkshop(null, null, o.parts == null ? (int?)null : piece ? part : -1), maker == null);
            bool simple = o == game.orders.simple;
            Do("order-skip", null, simple ? "Voltar aos outros" : "Passar à frente", () => { game.SkipOrder(); (ordersHeld, ordersPiece) = (null, -1); RefreshOrders(true); }, false,
                simple ? "O pedido que estava à espera continua como estava." : o.project != null ? "Esta peça volta a ser pedida mais tarde."
                : o.delivered == 0 ? "Este pedido sai da lista." : $"Este pedido sai da lista, e {(o.delivered == 1 ? "a que já entregaste não conta" : $"as {o.delivered} que já entregaste não contam")} para outro.");
        }

        // ---------- O quadro do canto ----------

        VisualElement board;
        /// <summary>Por baixo da gaveta e das janelas.</summary>
        int boardPlace;
        bool boardMore;
        string boardKey;
        internal int PicturesLeft => thumbs.Left;
        internal int PicturesMade => thumbs.Count;
        Order warmFor;
        int warmed;
        static string PartKey(Order o, int i) => o.title + (o.stages != null ? "p" : "") + i;
        float boardAt;
        readonly List<Action> boardLive = new List<Action>();
        /// <summary>A peça aberta na lista do quadro, ou -1, e de que pedido é.</summary>
        int boardPart = -1;
        string boardFor;
        bool boardMoved;
        PartShape boardShape;
        PieceView boardLook;
        ScrollView boardList;
        float boardRoom = 620;

        bool BoardOn => board != null && factoryUi.resolvedStyle.display != DisplayStyle.None && board.resolvedStyle.display != DisplayStyle.None && board.resolvedStyle.visibility != Visibility.Hidden && board.layout.height > 1;

        /// <summary>Em cada imagem: a peça aberta, e a lista com a altura que deixa caber o quadro no ecrã.</summary>
        void TurnBoard()
        {
            bool on = BoardOn;
            if (on && boardShape != null) boardLook.Show(boardShape); else boardLook?.Hide();
            if (!on || boardList == null || !(boardList.layout.height > 1)) return;
            float rest = board.layout.height - boardList.layout.height;
            float room = Mathf.Max(226, factoryUi.layout.height - board.layout.y - rest - 16);
            if (Mathf.Abs(room - boardRoom) > 1.5f) boardList.style.maxHeight = boardRoom = room;
        }

        /// <summary>Por baixo do relógio: o que se está a fazer, sempre à vista. A seta abre as peças.</summary>
        void TickBoard()
        {
            if (board == null)
            {
                board = Ui.Box();
                board.name = "board";
                Place(board, right: BoardRight, top: 90, width: BoardWide);
                board.style.color = Words;
                (board.style.backgroundColor, board.style.paddingLeft, board.style.paddingRight, board.style.paddingBottom) = (new Color(Panel.r, Panel.g, Panel.b, 0.94f), 8, 8, 8);
                Round(board, 8);
                factoryUi.Insert(boardPlace, Ui.Narrow(board));
            }
            bool on = opened == Window.None && !MenuOpen;
            board.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on || boardKey != null && (Time.unscaledTime < boardAt || Clicking)) return;
            boardAt = Time.unscaledTime + 0.4f;
            var g = Goals()[0];
            var o = g.order;
            var now = g.pieces != null && g.pieces.Contains(game.orders.Current) ? game.orders.Current : o;
            // Acabado de clicar, abre com o que já se sabe: comparar peças demora, e fica para a passagem a seguir.
            madeLeft = boardKey == null ? 0 : 1;
            // As imagens das peças ficam prontas antes de se abrir o quadro, uma de cada vez.
            if (warmFor != o) (warmFor, warmed) = (o, 0);
            if (o.parts != null && warmed < o.parts.Length && thumbs.Left == 0) { thumbs.Piece(PartKey(o, warmed), o.parts[warmed]); warmed++; }
            bool fresh = boardFor != g.id;
            if (fresh) (boardFor, boardPart) = (g.id, -1);
            var maker = boardMore ? MakerOf(now, -1) : null;
            RawKind? lacks = null;
            if (now != game.orders.simple) foreach (var k in (now.partRaws ?? new[] { now.raw }).Distinct()) if (MissingOf(now, k) > 0 && game.warehouse.Outside(k) == 0) { lacks = k; break; }
            string key = $"{g.id}|{now.title}|{boardMore}|{maker?.GetHashCode()}|{boardPart}|{lacks}|{string.Join(",", (g.pieces ?? new List<Order>()).Select(p => p.delivered))}";
            if (key == boardKey) { foreach (var a in boardLive) a(); return; }
            boardKey = key;
            var seen = fresh || boardList == null ? default : boardList.scrollOffset;
            (boardList, boardShape) = (null, null);
            board.Clear();
            boardLive.Clear();
            VisualElement Turn(string id, bool up, string tip, Action click)
            {
                var b = Tap(id, () => { click(); boardKey = null; TickBoard(); }, Slab, SlabOver, 5);
                (b.style.width, b.style.height, b.tooltip) = (30, 30, tip);
                var i = new Icon("play", 13);
                i.style.rotate = new Rotate(up ? -90 : 90);
                b.Add(i);
                return b;
            }
            board.style.paddingBottom = 8;
            // Só a peça, o nome e quantas já estão. A seta abre o resto.
            var row = Line();
            var pic = Bare(thumbs.Piece(g.id == o.title ? g.id : "projeto" + g.id, g.picture));
            (pic.style.width, pic.style.height, pic.style.flexGrow, pic.style.flexShrink, pic.style.marginRight) = (138, 96, 0, 0, 8);
            row.Add(pic);
            var names = Ui.Box();
            (names.style.flexGrow, names.style.flexShrink, names.style.flexBasis, names.style.marginRight) = (1, 1, 0, 8);
            var title = Big(g.id, 19);
            title.style.whiteSpace = WhiteSpace.Normal;
            names.Add(title);
            var num = Big("", 18, Gold);
            names.Add(num);
            void See() { var (have, want) = Counted(g); num.text = $"{have} de {want}"; }
            See();
            boardLive.Add(See);
            row.Add(names);
            // A lupa por cima da seta: ao lado dela, o nome ficava sem lugar. Um clique na imagem faz o mesmo.
            void Zoom() => OpenLarge(g.id, g.picture);
            var zoom = Tap("board-zoom", Zoom, Slab, SlabOver, 5);
            (zoom.style.width, zoom.style.height, zoom.style.marginBottom, zoom.tooltip) = (30, 30, 6, "Ver em grande");
            zoom.Add(new Icon("zoom", 18));
            pic.name = "board-picture";
            pic.pickingMode = PickingMode.Position;
            pic.tooltip = "Ver em grande";
            pic.RegisterCallback<ClickEvent>(_ => Zoom());
            var side = Ui.Box();
            (side.style.flexShrink, side.style.justifyContent) = (0, Justify.Center);
            side.Add(zoom);
            side.Add(Turn("board-more", boardMore, boardMore ? "Fechar o pedido" : "Ver as peças", () => boardMore = !boardMore));
            row.Add(side);
            board.Add(row);
            if (!boardMore) { boardMoved = false; return; }

            // Uma peça por linha, em grande e com o nome por baixo. Num projeto, também quantas já estão. A que se clica mostra as medidas e roda.
            var some = g.pieces != null ? g.pieces.Select(p => (id: p.title, shape: p.target, name: $"{p.part}, {p.delivered} de {p.quantity}", done: p.delivered >= p.quantity)).ToList()
                : o.parts != null ? o.parts.Select((s, i) => (id: PartKey(o, i), shape: s, name: o.partNames[i], done: false)).ToList()
                : new List<(string id, PartShape shape, string name, bool done)> { (g.id, g.picture, o.title, false) };
            var list = boardList = Scroll();
            (list.name, list.style.marginTop, list.style.maxHeight, list.style.flexShrink) = ("board-list", 8, boardRoom, 0);
            VisualElement picked = null;
            for (int i = 0; i < some.Count; i++)
            {
                int ii = i;
                var (id, shape, name, done) = some[i];
                bool open = i == boardPart;
                var c = Tap("board-part-" + i, () =>
                {
                    // Arrastar para rodar a peça não a fecha.
                    if (open && boardLook.Dragged) return;
                    (boardPart, boardMoved, boardKey) = (open ? -1 : ii, true, null);
                    if (!open) boardLook?.Face();
                    TickBoard();
                }, Slab, open ? Slab : SlabOver, 6);
                if (open) c.RegisterCallback<PointerDownEvent>(_ => boardLook.Dragged = false, TrickleDown.TrickleDown);
                (c.style.flexDirection, c.style.marginBottom, c.style.paddingBottom, c.style.overflow) = (FlexDirection.Column, i < some.Count - 1 ? 6 : 0, 6, Overflow.Hidden);
                Border(c, 2, open ? Gold : Color.clear);
                if (open)
                {
                    (picked, boardShape) = (c, shape);
                    boardLook ??= new PieceView("board-look", "Peça aberta no quadro do pedido", 288, 200, 1.42f, false);
                    (boardLook.view.style.width, boardLook.view.style.backgroundColor) = (288, Color.clear);
                    c.Add(boardLook.view);
                }
                else
                {
                    var p = Bare(thumbs.Piece(id, shape));
                    (p.style.width, p.style.height, p.style.flexGrow, p.style.flexShrink) = (288, 200, 0, 0);
                    c.Add(p);
                }
                c.Add(Big(name, 18, done ? Gain : (Color?)null));
                list.Add(c);
            }
            board.Add(list);
            // Fica onde estava, e a peça que se abriu aparece inteira.
            bool moved = boardMoved;
            void Settle(GeometryChangedEvent e)
            {
                list.contentContainer.UnregisterCallback<GeometryChangedEvent>(Settle);
                float y = seen.y;
                if (moved && picked != null) y = Mathf.Min(Mathf.Max(y, picked.layout.yMax - list.contentViewport.layout.height), picked.layout.y);
                list.scrollOffset = new Vector2(0, y);
            }
            list.contentContainer.RegisterCallback<GeometryChangedEvent>(Settle);
            boardMoved = false;

            // Um só botão: o que falta fazer agora.
            var act = lacks is RawKind lack ? PageButton("board-order", "truck", "Encomendar material", () => { Pick(lack); Open(Window.Material); }, Gold, true, 42)
                : maker != null ? PageButton("board-see", "arm", "Ver máquina", () => GoTo(maker), Gold, true, 42)
                : PageButton("board-draw", "plus", "Desenhar máquina", () => game.OpenWorkshop(null, null, null), Gold, true, 42);
            act.style.marginTop = 8;
            board.Add(act);
        }
    }
}
