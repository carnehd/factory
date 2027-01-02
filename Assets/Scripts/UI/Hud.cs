using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Interface da fábrica. Sempre à vista: dinheiro, dia, velocidade e nível em cima, a barra em baixo, o pedido atual e os avisos à direita.
    /// A barra está em HudBar, os botões à volta de cada coisa em HudCard, a página Fábrica em HudDrawer e as janelas em HudWindows.
    /// </summary>
    public sealed partial class Hud
    {
        readonly Game game;
        readonly VisualElement orderCard, root, factoryUi, speedRow, levelRow, options, help, orderBar;
        readonly Thumbs thumbs = new Thumbs();
        public Thumbs Thumbs => thumbs;
        readonly Label money, profit, day, toast, orderTitle, orderCount, orderPrice;
        float toastLeft, liveAt;

        // Pedido em 3D
        readonly Camera orderCam;
        readonly MeshFilter orderMesh;
        readonly MeshRenderer orderRenderer;
        /// <summary>O pedido atual a rodar. Também aparece na Oficina.</summary>
        public RenderTexture OrderImage { get; }

        public Hud(Game game, VisualElement root)
        {
            this.game = game;
            this.root = root;
            root.pickingMode = PickingMode.Ignore;
            root.AddToClassList("root");
            Ui.Narrow(root);

            factoryUi = Ui.Box("layer", "lay");
            root.Add(factoryUi);
            OrderImage = new RenderTexture(640, 420, 24) { antiAliasing = 4 };

            BuildCard();

            // ---------- Em cima ----------
            var purse = Ui.Button("", () => Open(opened == Window.Accounts ? Window.None : Window.Accounts), "dk", "top-box", "money-pill");
            purse.name = "rail-accounts";
            var coin = new Icon("coin", 30);
            coin.AddToClassList("gold");
            purse.Add(coin);
            var sums = Ui.Box("sums");
            sums.Add(money = Ui.Text("", "money"));
            sums.Add(profit = Ui.Text("", "day-gain"));
            purse.Add(sums);
            purse.tooltip = "Contas. Em baixo, o lucro de hoje.";
            factoryUi.Add(Ui.Narrow(purse));

            // Ao lado da roda dentada: o dia e a velocidade, e por baixo os níveis e as imagens por segundo.
            var side = Ui.Box("panel", "dk", "side");
            side.name = "side";
            var clock = Ui.Box("row");
            var date = Ui.Box("date");
            date.Add(day = Ui.Text("", "day-name"));
            var gone = Ui.Box("track");
            gone.Add(dayFill = Ui.Box("fill"));
            date.Add(gone);
            clock.Add(date);
            clock.Add(speedRow = Ui.Box("row"));
            foreach (int s in new[] { 0, 1, 2, 4 })
            {
                int v = s;
                var b = s == 0 ? Ui.IconButton("pause", null, () => SetSpeed(v), 15, "top-button") : Ui.Button(s + "x", () => SetSpeed(v), "top-button");
                b.name = "speed-" + s;
                if (s == 0) b.tooltip = "Pausa (Espaço)";
                speedRow.Add(b);
            }
            side.Add(clock);
            var floors = Ui.Box("row", "floors");
            floors.Add(levelRow = Ui.Box("row"));
            var rate = Ui.Box("fps");
            rate.name = "fps";
            rate.Add(fps = Ui.Text("– FPS"));
            floors.Add(rate);
            side.Add(floors);
            factoryUi.Add(Ui.Narrow(side));

            var gear = Ui.IconButton("gear", null, () => ShowMenu(!MenuOpen), 33, "dk", "top-box", "gear");
            gear.name = "menu-open";
            factoryUi.Add(gear);

            // ---------- Pedido atual e avisos ----------
            var order = orderCard = Ui.Button("", ToggleOrder, "dk", "order-card");
            order.name = "order-card";
            var preview = Ui.Box("order-preview");
            preview.style.backgroundImage = Background.FromRenderTexture(OrderImage);
            order.Add(preview);
            // Com a coluna aberta, a imagem é a do que lá se está a ver: aqui fica o ícone.
            order.Add(new Icon("list", 30));
            var said = Ui.Box("order-said");
            var first = Ui.Box("row");
            first.Add(orderTitle = Ui.Text("", "order-title"));
            first.Add(orderCount = Ui.Text("", "order-count"));
            said.Add(first);
            said.Add(orderPrice = Ui.Text("", "order-price"));
            order.Add(said);
            order.Add(orderBar = Ui.Box("order-bar"));
            var middle = Ui.Box("top-middle");
            middle.Add(Ui.Narrow(order));
            factoryUi.Add(middle);
            boardPlace = factoryUi.childCount;

            BuildDrawer();

            window = Ui.Box("panel", "window");
            factoryUi.Add(window);

            // ---------- Em baixo ----------
            var bottom = bottomBox = Ui.Box("bottom");
            bottom.Add(options = Ui.Box("panel", "dk", "options"));
            BuildBar(bottom);
            factoryUi.Add(bottom);

            // ---------- Ajuda ----------
            help = Ui.Box("panel", "dk", "help");
            help.Add(Ui.Text("Como montar a primeira linha", "title"));
            string[] steps =
            {
                "Vê a peça pedida, em cima, ao meio.",
                "Em \"Máquinas\" escolhe uma, ou desenha uma nova: junta uma Lâmina e acerta o corte.",
                "Clica no chão para a colocar. A tecla R roda-a.",
                "Em \"Armazém\" põe uma estante na zona azul e encomenda. Clica na entrada verde-azulada e escolhe o que ela recebe.",
                "Com \"Tapetes\", arrasta da entrada verde-azulada até à máquina, e da máquina até à entrega laranja."
            };
            for (int i = 0; i < steps.Length; i++)
            {
                var r = Ui.Box("row", "help-row");
                r.Add(Ui.Text((i + 1).ToString(), "step-n"));
                r.Add(Ui.Text(steps[i], "wrap", "grow"));
                help.Add(r);
            }
            var row = Ui.Box("row", "actions");
            var example = Ui.Button("Montar linha de exemplo", () => { ShowHelp(false); game.BuildExample(); });
            example.name = "help-example";
            row.Add(example);
            row.Add(Ui.Box("grow"));
            var start = Ui.Button("Começar", () => ShowHelp(false), "primary");
            start.name = "help-start";
            row.Add(start);
            help.Add(row);
            factoryUi.Add(help);

            toast = Ui.Text("", "toast");
            toast.style.display = DisplayStyle.None;
            root.Add(toast);
            root.Add(tip = Ui.Box("dk", "cursor-tip"));
            tip.style.display = DisplayStyle.None;

            // Estúdio da miniatura do pedido, longe de tudo.
            var studio = new GameObject("Miniatura do pedido").transform;
            studio.position = new Vector3(0, -300, 0);
            var part = new GameObject("Pedido");
            part.transform.SetParent(studio, false);
            orderMesh = part.AddComponent<MeshFilter>();
            orderRenderer = part.AddComponent<MeshRenderer>();
            orderCam = new GameObject("Câmara").AddComponent<Camera>();
            orderCam.transform.SetParent(studio, false);
            orderCam.transform.localPosition = new Vector3(0, 1.9f, -3.2f);
            orderCam.transform.LookAt(studio.position);
            orderCam.fieldOfView = 30;
            orderCam.farClipPlane = 10;
            orderCam.clearFlags = CameraClearFlags.SolidColor;
            orderCam.backgroundColor = Color.clear;
            orderCam.targetTexture = OrderImage;
            orderCam.gameObject.AddComponent<UniversalAdditionalCameraData>();

            game.orders.Changed += RefreshOrder;
            game.library.Changed += () => { if (strip == Strip.Machines) RefreshStrip(); if (opened == Window.Add) FillPage(); };
            game.build.ModeChanged += () =>
            {
                // Com uma ferramenta na mão é preciso ver o chão.
                if (game.build.Mode != BuildMode.Select) { Open(Window.None); ShowCard(null); ShowMenu(false); ShowHelp(false); }
                if (game.build.Mode == BuildMode.Select && overGroup == Strip.None && strip == Strip.Belts) CloseStrip();
                if (GroupInHand != Strip.Machines) origin = Origin.None;
                RefreshBar();
                RefreshOptions();
                RefreshLevels();
                RefreshRing(true);
            };
            game.build.SelectionChanged += RefreshSelection;
            ShowMenu(false);
            Open(Window.None);
            RefreshOrder();
            RefreshBar();
            RefreshSpeed();
            RefreshLevels();
            RefreshOptions();
        }

        void Toggle(BuildMode m)
        {
            if (game.build.Mode == m) game.build.SetMode(BuildMode.Select);
            else if (m == BuildMode.Space) game.build.StartSpace(game.ViewLevel, false);
            else game.build.SetMode(m);
        }
        public void ShowHelp(bool on) => help.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>Tecla Esc sem nada na mão: fecha o que está aberto ou, se não houver nada, abre o menu.</summary>
        public void Back()
        {
            if (LargeOpen) CloseLarge();
            else if (opened == Window.Add) PageBack();
            else if (opened is Window.Machine or Window.Improve) LeaveMachine();
            else if (opened != Window.None) Open(Window.None);
            else if (MenuOpen) MenuBack();
            else if (shown != null || shownTruck != null || shownZone != null || shownSign != null) ShowCard(null);
            else if (strip != Strip.None) CloseStrip();
            else if (OrdersOpen) CloseOrders();
            else if (DrawerOpen) CloseDrawer();
            else ShowMenu(true);
        }

        public void SetWorkshop(bool on)
        {
            factoryUi.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
            toast.EnableInClassList("in-workshop", game.workshop.IsOpen);
            if (on) { Open(Window.None); CloseOrders(); ShowCard(null); CloseStrip(); }
        }

        VisualElement Focused => root.panel?.focusController?.focusedElement as VisualElement;

        public bool Typing
        {
            get
            {
                for (var e = Focused; e != null; e = e.parent) if (e is TextField || e is IntegerField) return true;
                return false;
            }
        }

        public bool PointerOverUi() => (root.panel != null && game.workshop.DraggingHandle) || Under() != null;

        /// <summary>O que está debaixo do rato na interface, ou null se é a fábrica.</summary>
        VisualElement Under()
        {
            if (root.panel == null || Mouse.current == null) return null;
            Vector2 m = Mouse.current.position.ReadValue();
            var p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(m.x, Screen.height - m.y));
            var hit = root.panel.Pick(p);
            return hit != root && hit != root.panel.visualTree ? hit : null;
        }

        /// <summary>Enquanto se vende uma caixa inteira, não há um aviso por peça.</summary>
        internal bool Quiet;
        public void Toast(string text, bool bad)
        {
            // Na página do controlo, as vendas já se veem no histórico: o aviso só tapava a lista.
            if (Quiet || PageOpen && !bad || Game.AtMenu) return;
            toast.text = text;
            toast.EnableInClassList("bad", bad);
            toast.style.display = DisplayStyle.Flex;
            toastLeft = Mathf.Max(2.6f, text.Length * 0.06f);
        }

        /// <summary>Tira já um aviso que deixou de fazer sentido.</summary>
        public void ClearToast() => toast.style.display = DisplayStyle.None;

        void RefreshOrder()
        {
            var o = game.orders.Current;
            orderTitle.text = o.title;
            orderCount.text = $"{o.delivered} de {o.quantity}";
            orderPrice.text = Ui.Euro(o.price) + (o.quantity > 1 ? " cada" : "");
            orderCard.tooltip = o.title;
            orderBar.Clear();
            orderBar.Add(Ui.Bar(o.delivered / (float)Mathf.Max(1, o.quantity)));
            boardKey = null;
            if (opened == Window.Order) RefreshOrders(); else ShowHero(o.target);
            if (strip == Strip.Exit) RefreshStrip();
        }

        // ---------- Nível e velocidade ----------

        /// <summary>Mostra ou esconde as estantes e o pátio. Se estavam à vista por causa do que se tem na mão, larga-o.</summary>
        void ToggleStore()
        {
            bool open = game.StoreOpen;
            if (open)
            {
                game.build.SetMode(BuildMode.Select);
                if (shown is Shelf) ShowCard(null);
            }
            game.StoreOpen = !open;
        }

        void SetSpeed(int v) { game.SetSpeed(v); RefreshSpeed(); }

        /// <summary>A barra de espaço: para, e volta a andar à velocidade a que ia.</summary>
        internal void TogglePause() => SetSpeed(game.simSpeed > 0 ? 0 : lastSpeed);

        int speedShown, lastSpeed = 1;
        void RefreshSpeed()
        {
            speedShown = game.simSpeed;
            if (speedShown > 0) lastSpeed = speedShown;
            int[] v = { 0, 1, 2, 4 };
            for (int i = 0; i < v.Length; i++) speedRow[i].EnableInClassList("blue", game.simSpeed == v[i]);
        }

        /// <summary>O nível em que se está a mexer, que pode ser um que ainda se vai comprar.</summary>
        int Level => game.build.Mode == BuildMode.Space ? game.build.SpaceLevel : game.ViewLevel;

        public void RefreshLevels()
        {
            levelRow.Clear();
            for (int l = 0; l < FactoryGrid.Levels; l++)
            {
                int ll = l;
                var b = Ui.Button((l + 1).ToString(), () => { if (game.build.Mode == BuildMode.Space) game.build.StartSpace(ll, game.build.SpaceBack, game.build.SpaceStore); else game.ShowLevel(ll); }, "square");
                b.name = "level-" + (l + 1);
                b.EnableInClassList("on", Level == l);
                b.tooltip = "Nível " + (l + 1);
                levelRow.Add(b);
            }
            if (FactoryGrid.Levels < Lift.MaxLevels)
            {
                // Um nível novo compra-se como o resto do espaço.
                var more = Ui.IconButton("plus", null, () => game.build.StartSpace(FactoryGrid.Levels, false), 14, "square");
                more.name = "level-more";
                more.tooltip = "Comprar outro nível";
                more.EnableInClassList("on", Level == FactoryGrid.Levels);
                levelRow.Add(more);
            }
            if (Level > 0 && Level < FactoryGrid.Levels)
            {
                int at = Level;
                var less = Ui.IconButton("trash", null, () => game.build.StartDrop(at), 16, "square");
                less.name = "level-less";
                less.tooltip = "Remover o andar " + (at + 1);
                levelRow.Add(less);
            }
            if (shown is LiftStation) RefreshBulk(true);
        }

        // ---------- Barra de construção ----------

        public static string ToolIcon(ToolType t) => t switch
        {
            ToolType.Lamina => "saw", ToolType.Broca => "drill", ToolType.Prensa => "press", ToolType.Rotador => "rot",
            ToolType.Tinta => "paint", ToolType.Torno => "lathe", ToolType.Fresa => "mill", ToolType.Molde => "mould", ToolType.Lixa => "sand", ToolType.Polir => "polish", ToolType.Dobrar => "bend", ToolType.Rebarbar => "deburr", ToolType.Enrolar => "coil", _ => "join"
        };

        /// <summary>O ícone de um passo: as pontas do vidro têm o delas.</summary>
        public static string ToolIcon(ToolStep s) => GlassCell.Jets(s) ? "jet" : s.ring ? "corebit" : s.Marks ? "engrave" : ToolIcon(s.type);

        /// <summary>Miniatura com o ícone da ferramenta no canto.</summary>
        static VisualElement Pic(VisualElement thumb, string icon, params string[] classes)
        {
            var p = Ui.Box("pic");
            foreach (var c in classes) p.AddToClassList(c);
            p.Add(thumb);
            if (icon == null) return p;
            var b = Ui.Box("badge");
            b.Add(new Icon(icon, 17));
            p.Add(b);
            return p;
        }

        /// <summary>O painel de vários tapetes mostra também os números e o que se regula neles.</summary>
        bool details;

        /// <summary>O que se escolheu na fábrica mudou: o painel à esquerda diz o que é e o que se pode regular.</summary>
        void RefreshSelection()
        {
            if (Belts is List<Belt> l)
            {
                if (beltAt == null || !l.Contains(beltAt)) (beltAt, onlyOne) = (null, false);
                if (strip == Strip.Change) RefreshStrip(); else if (l.Count > 0) CloseStrip();
                if (l.Count > 0) FollowInDrawer(2);
            }
            else
            {
                details = false;
                if (strip == Strip.Change || (game.build.Selected.Count > 0 && strip != Strip.None)) CloseStrip();
            }
            RefreshOptions();
            RefreshRing(true);
        }

        /// <summary>Opções da ferramenta que se tem na mão, por cima da barra.</summary>
        void RefreshOptions()
        {
            options.Clear();
            routeAbout = null;
            (floorBar, spaceBar, powerCount, storeCount) = (null, null, null, null);
            var build = game.build;
            optionsShow = build.Mode is BuildMode.Route or BuildMode.Floor or BuildMode.Space or BuildMode.Power or BuildMode.Store or BuildMode.Rack || build.Mode == BuildMode.Mark && build.Marking != MarkTool.Zona;
            // Com a fila do Armazém ou do Espaço aberta, as escolhas estão lá.
            optionsBuilt = optionsShow && strip is not (Strip.Store or Strip.Space);
            options.style.display = optionsBuilt ? DisplayStyle.Flex : DisplayStyle.None;
            if (!optionsBuilt) return;
            DressOptions();
            if (build.Mode == BuildMode.Floor) { floorBar = AreaBar("floor", "check", Gold); TickFloor(); return; }
            if (build.Mode == BuildMode.Space) { spaceBar = AreaBar("space", build.SpaceBack ? "minus" : "check", build.SpaceBack ? Stop : Gold); TickSpace(); return; }
            if (build.Mode == BuildMode.Power) { PowerOptions(); return; }
            if (build.Mode == BuildMode.Store) { StoreOptions(); return; }
            if (build.Mode == BuildMode.Mark)
            {
                if (build.Marking == MarkTool.Apagar) KeysIn(options, ("Clique", "apaga"), ("Esc", "larga"));
                else if (build.Marking == MarkTool.Faixa) KeysIn(options, ("Arrasta", "pinta"), ("4", "muda a cor"), ("Esc", "larga"));
                else if (build.Marking == MarkTool.Placa) KeysIn(options, ("Clique", "põe"), ("4", "muda o texto"), ("Esc", "larga"));
                else KeysIn(options, ("Clique", "pinta"), ("R", "roda"), ("4", "muda a cor"), ("Esc", "larga"));
                return;
            }
            if (build.Mode == BuildMode.Route) { RouteOptions(); return; }
            void Choices(string label, string name, IReadOnlyList<string> texts, int now, Action<int> pick)
            {
                var row = Ui.Box("row", "option-row");
                row.Add(Ui.Text(label, "option-name"));
                for (int i = 0; i < texts.Count; i++)
                {
                    int ii = i;
                    var b = Ui.Button(texts[i], () => { pick(ii); RefreshOptions(); }, "small");
                    b.name = name + i;
                    b.EnableInClassList("on", i == now);
                    row.Add(b);
                }
                options.Add(row);
            }
            if (build.Mode == BuildMode.Rack) RackOptions(Choices);
        }

        Label fps;
        int frames;
        float framesFrom;

        /// <summary>Imagens por segundo, contadas em cada meio segundo.</summary>
        void TickFps()
        {
            frames++;
            float time = Time.unscaledTime - framesFrom;
            if (time < 0.5f) return;
            // A primeira conta, com o jogo ainda a abrir, não diz nada.
            if (framesFrom > 0) fps.text = $"{frames / time:0} FPS";
            (frames, framesFrom) = (0, Time.unscaledTime);
        }

        Label routeAbout;

        /// <summary>De que empilhadora é o trajeto, desenhar ou apagar, e a que é que ele chega.</summary>
        void RouteOptions()
        {
            var build = game.build;
            var row = Line();
            void Pick(string text, string icon, string name, bool on, Action click, Color? back = null)
            {
                var b = Choice(name, on, click, back ?? Slab, back == Gold ? GoldOver : SlabOver, 34, 11, 5);
                if (back == Gold) b.style.color = Panel;
                b.style.marginLeft = 6;
                if (icon != null) b.Add(Mark(icon, 15, 7));
                b.Add(Say(text, 16));
                row.Add(b);
            }
            var title = Say("Trajeto", 17);
            (title.style.unityFontStyleAndWeight, title.style.marginRight) = (FontStyle.Bold, 8);
            row.Add(title);
            Pick("Desenhar", "pen", "route-draw", !build.RouteErase, () => build.StartRoute(build.RouteOf, false));
            Pick("Apagar", "minus", "route-erase", build.RouteErase, () => build.StartRoute(build.RouteOf, true));
            Pick("Apagar tudo", null, "route-free", false, () => { game.ClearTrack(build.RouteOf); build.StartRoute(build.RouteOf, false); });
            Pick("Feito", "check", "route-done", false, () => { var f = game.warehouse.trucks[build.RouteOf]; build.SetMode(BuildMode.Select); ShowTruck(f); }, Gold);
            options.Add(row);
            // Com mais do que uma, escolhe-se aqui de qual é.
            var all = game.warehouse.trucks;
            if (all.Count > 1)
            {
                row = Line();
                row.style.marginTop = 7;
                var who = Say("De", 16, Faint);
                who.style.marginRight = 2;
                row.Add(who);
                for (int i = 0; i < all.Count; i++)
                {
                    int n = i;
                    Pick(all.Count > 3 ? Capital(game.warehouse.NameOf(all[i]).Replace("Empilhadora ", "")) : game.warehouse.NameOf(all[i]), null, "route-" + i, build.RouteOf == i, () => build.StartRoute(n, false));
                }
                options.Add(row);
            }
            routeAbout = Say("", 16, Faint);
            (routeAbout.style.whiteSpace, routeAbout.style.marginTop, routeAbout.style.maxWidth) = (WhiteSpace.Normal, 7, 620);
            options.Add(routeAbout);
            TickRoute();
        }

        bool optionsShow, optionsBuilt;

        void TickOptions()
        {
            if (optionsBuilt != (optionsShow && strip is not (Strip.Store or Strip.Space))) RefreshOptions();
        }

        void TickRoute()
        {
            if (routeAbout == null) return;
            string say = game.warehouse.About(game.warehouse.trucks[game.build.RouteOf]);
            if (routeAbout.text != say) routeAbout.text = say;
        }

        (Label say, VisualElement pay, Label payText, VisualElement drop)? floorBar, spaceBar;

        /// <summary>Atualiza a conta da área: os botões só aparecem com ela escolhida, e pagar só funciona se puder ser.</summary>
        void TellArea((Label say, VisualElement pay, Label payText, VisualElement drop) bar, string say, string pay, bool can)
        {
            bool ready = game.build.ZoneReady;
            if (bar.say.text != say) bar.say.text = say;
            bar.say.style.display = say != "" ? DisplayStyle.Flex : DisplayStyle.None;
            if (bar.payText.text != pay) bar.payText.text = pay;
            bar.pay.style.display = bar.drop.style.display = ready ? DisplayStyle.Flex : DisplayStyle.None;
            bar.pay.SetEnabled(can);
            bar.pay.style.opacity = can ? 1 : 0.4f;
        }

        void TickSpace()
        {
            if (spaceBar == null) return;
            var build = game.build;
            string say = build.SpaceBack ? "Arrasta por cima do que queres tirar. O dinheiro não volta." : build.SpaceLevel >= FactoryGrid.Levels ? "Arrasta 3 × 3 células ou mais, por cima da fábrica." : "Arrasta a área nova, encostada ao que já existe.", pay = build.SpaceBack ? "Tirar" : "Comprar";
            bool can = false;
            if (build.Zone is RectInt r && build.Offer is Land.Offer o)
            {
                int n = o.cells.Count;
                say = $"{r.width} × {r.height}: {CellsText(n)}{(build.SpaceBack || build.ZoneReady || n == 0 ? "" : ", " + Ui.Euro(o.price))}";
                if (!build.SpaceBack && n > 0) pay = "Comprar: " + Ui.Euro(o.price);
                can = o.no == null && (build.SpaceBack || game.Money >= o.price);
                if (o.no != null) say = o.no;
                else if (!can) say += "\n" + game.Short(o.price);
                else if (!build.SpaceBack && game.Tight(o.price) is string tight) say += "\n" + tight;
            }
            TellArea(spaceBar.Value, say, pay, can);
        }

        Label storeCount;
        Button storeKeep, storeMove, storeDrop;

        /// <summary>Guardar a zona escolhida, ou pegar nela para a mudar de sítio.</summary>
        void StoreOptions()
        {
            var build = game.build;
            var line = Ui.Box("row", "floor-line");
            var about = Ui.Box("grow", "floor-about");
            about.Add(Ui.Text("Guardar uma linha", "value"));
            about.Add(Ui.Text("Guardada não gasta nada. Voltar a pô-la é grátis.", "muted"));
            line.Add(about);
            line.Add(storeCount = Ui.Text("", "value", "floor-count"));
            line.Add(storeDrop = Ui.Button("Cancelar", build.DropZone, "white"));
            storeDrop.name = "store-cancel";
            line.Add(storeMove = Ui.Button("Mudar de sítio", () => build.StoreZone(true), "blue"));
            storeMove.name = "store-move";
            line.Add(storeKeep = Ui.Button("Guardar", () => build.StoreZone(false), "primary"));
            storeKeep.name = "store-keep";
            options.Add(line);
            TickStore();
        }

        void TickStore()
        {
            if (storeCount == null) return;
            var build = game.build;
            storeDrop.style.visibility = storeMove.style.visibility = storeKeep.style.visibility = build.ZoneReady ? Visibility.Visible : Visibility.Hidden;
            string say = "";
            if (build.Zone is RectInt r)
            {
                int machines = 0, belts = 0, lifts = 0;
                foreach (var e in game.power.Touched(game.ViewLevel, r)) if (e is Belt) belts++; else if (e is Machine) machines++; else lifts++;
                say = machines + belts + lifts == 0 ? "Aqui não há nada para guardar"
                    : $"{(machines == 1 ? "1 máquina" : machines + " máquinas")}, {(belts == 1 ? "1 tapete" : belts + " tapetes")}{(lifts == 0 ? "" : lifts == 1 ? ", 1 elevador" : $", {lifts} elevadores")}\nAs peças que vão a meio perdem-se";
                storeMove.SetEnabled(machines + belts + lifts > 0);
                storeKeep.SetEnabled(machines + belts + lifts > 0);
            }
            if (storeCount.text != say) storeCount.text = say;
        }

        Label powerCount;
        Button powerOn, powerOff, powerDrop;

        /// <summary>Desligar ou ligar a zona escolhida, com o que ela gasta.</summary>
        void PowerOptions()
        {
            var build = game.build;
            var line = Ui.Box("row", "floor-line");
            var about = Ui.Box("grow", "floor-about");
            about.Add(Ui.Text("Desligar uma zona", "value"));
            about.Add(Ui.Text("O que lá está para e não gasta luz nem água.", "muted"));
            line.Add(about);
            line.Add(powerCount = Ui.Text("", "value", "floor-count"));
            line.Add(powerDrop = Ui.Button("Cancelar", build.DropZone, "white"));
            powerDrop.name = "power-cancel";
            line.Add(powerOn = Ui.Button("Ligar", () => build.SwitchZone(true), "primary"));
            powerOn.name = "power-on";
            line.Add(powerOff = Ui.Button("Desligar", () => build.SwitchZone(false), "red"));
            powerOff.name = "power-off";
            options.Add(line);
            TickPower();
        }

        void TickPower()
        {
            if (powerCount == null) return;
            var build = game.build;
            powerDrop.style.visibility = powerOn.style.visibility = powerOff.style.visibility = build.ZoneReady ? Visibility.Visible : Visibility.Hidden;
            string say = "";
            if (build.Zone is RectInt r)
            {
                int level = game.ViewLevel, machines = 0, belts = 0;
                foreach (var e in game.power.Touched(level, r)) if (e is Belt) belts++; else if (e is Machine) machines++;
                say = $"{(machines == 1 ? "1 máquina" : machines + " máquinas")}, {(belts == 1 ? "1 tapete" : belts + " tapetes")}\nGasta até {Ui.Euro(game.accounts.PowerOf(level, r))} por dia";
                powerOn.SetEnabled(game.power.Changes(level, r, true) > 0);
                powerOff.SetEnabled(game.power.Changes(level, r, false) > 0);
            }
            if (powerCount.text != say) powerCount.text = say;
        }

        /// <summary>A conta acompanha o retângulo enquanto se arrasta.</summary>
        void TickFloor()
        {
            if (floorBar == null) return;
            var build = game.build;
            string say = "Arrasta no chão. Pinta-se mesmo por baixo das máquinas.", pay = "Pintar";
            bool can = false;
            if (build.Zone is RectInt r)
            {
                int n = game.floors.Changes(game.ViewLevel, r, build.Laying), price = n * Balance.Floors[build.Laying].price;
                can = n > 0 && (price == 0 || game.Money >= price);
                int save = n > 0 ? game.accounts.Saving(game.ViewLevel, r, build.Laying) : 0;
                say = n == 0 ? $"{r.width} × {r.height}: já tem este chão" : $"{r.width} × {r.height}: {CellsText(n)}{(price == 0 ? ", sem custos" : build.ZoneReady ? "" : ", " + Ui.Euro(price))}";
                if (n > 0 && !can) say += "\n" + game.Short(price);
                else if (n > 0 && game.Tight(price) is string tight) say += "\n" + tight;
                else if (save != 0) say += $"\n{(save > 0 ? "Poupa" : "Gasta mais")} {Ui.Euro(Math.Abs(save))} por dia";
                if (price > 0) pay = "Pintar: " + Ui.Euro(price);
            }
            TellArea(floorBar.Value, say, pay, can);
        }

        // ---------- Valores que mudam sozinhos ----------

        /// <summary>Textos e etiquetas da janela que acompanham a fábrica sem refazer os botões.</summary>
        readonly List<Action> windowLive = new List<Action>();

        static Label LiveText(List<Action> live, Func<string> text, params string[] classes)
        {
            var l = Ui.Text(text(), classes);
            live.Add(() => { string now = text(); if (l.text != now) l.text = now; });
            return l;
        }

        static VisualElement LiveFact(List<Action> live, string name, Func<string> value)
        {
            var r = Ui.Box("row", "between", "fact");
            r.Add(Ui.Text(name, "muted"));
            r.Add(LiveText(live, value, "value"));
            return r;
        }

        /// <summary>Um bocado da interface que só é refeito quando a chave muda.</summary>
        static VisualElement LiveBox(List<Action> live, Func<string> key, Func<VisualElement> make, params string[] classes)
        {
            var box = Ui.Box(classes);
            string was = null;
            void Update()
            {
                string now = key();
                if (now == was) return;
                was = now;
                box.Clear();
                box.Add(make());
            }
            Update();
            live.Add(Update);
            return box;
        }

        VisualElement dayFill;
        bool owing;
        int dayShown = -1;

        /// <summary>O dia, quanto dele já passou e o lucro até agora.</summary>
        void TickDay()
        {
            var a = game.accounts;
            int at = Mathf.FloorToInt(a.Share * 100);
            if (at != dayShown) dayFill.style.width = Length.Percent(dayShown = at);
            day.text = "Dia " + a.Today.day;
            profit.text = Signed(a.Today.Profit);
            profit.EnableInClassList("below", a.Today.Profit < 0);
            money.EnableInClassList("below", game.InDebt);
            if (owing && !game.InDebt) Toast("Dívida paga. Já podes voltar a comprar.", false);
            owing = game.InDebt;
        }

        public void Tick()
        {
            TickWarm();
            if (Typing && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (opened == Window.Add) { Focused.Blur(); PageBack(); } else ShowMenu(false);
            }
            // Clicar no chão larga o campo de texto, para as teclas voltarem a mexer a câmara.
            if (Typing && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && !PointerOverUi()) Focused.Blur();
            TickPage();
            TickServiced();
            TickSorter();
            TickSense();
            TickSortDrag();
            TickMenu();
            TickBar();
            TickPlaces();
            TickFile();
            TickPaint();
            money.text = Levels.Free ? "Sem limite" : Ui.Euro(game.Money);
            TickDay();
            if (speedShown != game.simSpeed) RefreshSpeed();
            TickFloor();
            TickSpace();
            TickPower();
            TickStore();
            TickRoute();
            TickOptions();
            TickFps();
            TurnHero();
            TickLarge();
            TurnInspect();
            TurnBoard();
            if (toastLeft > 0 && (toastLeft -= Time.unscaledDeltaTime) <= 0) toast.style.display = DisplayStyle.None;
            TickCard();
            TickBulk();
            TickMarks();
            TickTip();
            if (Time.unscaledTime < liveAt) return;
            liveAt = Time.unscaledTime + 0.25f;
            TickProblems();
            TickWindow();
            TickBoard();
            RefreshRing();
            RefreshAbout();
            RefreshPaint();
            RefreshChecker();
            RefreshSorter();
            if (stripBox.style.display != DisplayStyle.None) foreach (var a in stripLive) a();
        }
    }
}
