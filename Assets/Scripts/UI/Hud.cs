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
        readonly VisualElement orderCard, root, factoryUi, speedRow, levelRow, options, help, menu, orderBar;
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

            factoryUi = Ui.Box("layer", "lay");
            root.Add(factoryUi);
            OrderImage = new RenderTexture(640, 420, 24) { antiAliasing = 4 };

            BuildCard();

            // ---------- Em cima ----------
            var purse = Ui.Button("", () => Open(opened == Window.Accounts ? Window.None : Window.Accounts), "dk", "top-box", "money-pill");
            purse.name = "rail-accounts";
            var coin = new Icon("coin", 23);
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
                var b = s == 0 ? Ui.IconButton("pause", null, () => SetSpeed(v), 11, "top-button") : Ui.Button(s + "x", () => SetSpeed(v), "top-button");
                b.name = "speed-" + s;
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

            var gear = Ui.IconButton("gear", null, () => ShowMenu(!MenuOpen), 25, "dk", "top-box", "gear");
            gear.name = "menu-open";
            factoryUi.Add(gear);

            // ---------- Pedido atual e avisos ----------
            var order = orderCard = Ui.Button("", ToggleOrders, "dk", "order-card");
            order.name = "order-card";
            var preview = Ui.Box("order-preview");
            preview.style.backgroundImage = Background.FromRenderTexture(OrderImage);
            order.Add(preview);
            // Com a coluna aberta, a imagem é a do que lá se está a ver: aqui fica o ícone.
            order.Add(new Icon("list", 23));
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
            factoryUi.Add(alerts = Ui.Box("dk", "alerts"));

            BuildDrawer();
            BuildOrdersColumn();

            window = Ui.Box("panel", "window");
            factoryUi.Add(window);

            // ---------- Em baixo ----------
            var bottom = bottomBox = Ui.Box("bottom");
            bottom.Add(options = Ui.Box("panel", "dk", "options"));
            BuildBar(bottom);
            factoryUi.Add(bottom);

            // ---------- Ajuda e menu ----------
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

            menu = Ui.Box("panel", "dk", "help", "menu");
            var head = Ui.Box("row", "between");
            head.Add(Ui.Text("Menu", "title"));
            head.Add(Ui.IconButton("x", null, () => ShowMenu(false), 17, "square"));
            menu.Add(head);
            menu.Add(Ui.Text("Fábrica", "section"));
            menu.Add(saveText = Ui.Text("", "muted", "wrap"));
            menu.Add(saveRow = Ui.Box("row", "save-row"));
            var saveNow = Ui.Button("Guardar agora", () => { game.Save(true); saveText.text = game.SaveStatus; }, "small");
            saveNow.name = "menu-save";
            saveRow.Add(saveNow);
            var fresh = Ui.Button("Começar uma nova", () => AskNew(true), "small");
            fresh.name = "menu-new";
            saveRow.Add(fresh);
            menu.Add(newAsk = Ui.Box("new-ask"));
            newAsk.Add(Ui.Text(game.ManyGames ? "Começar uma fábrica nova? A de agora fica guardada: abre-se no menu inicial, em Carregar. As máquinas que desenhaste servem nas duas."
                : "Começar uma fábrica nova? Ficas sem o que está montado, sem o dinheiro e sem os pedidos feitos. As máquinas que desenhaste continuam na lista.", "wrap"));
            var answers = Ui.Box("row", "save-row");
            var keep = Ui.Button("Cancelar", () => AskNew(false), "small");
            keep.name = "menu-new-no";
            answers.Add(keep);
            var sure = Ui.Button("Começar do zero", game.NewFactory, "small", "red");
            sure.name = "menu-new-yes";
            answers.Add(sure);
            newAsk.Add(answers);
            menu.Add(menuRest = Ui.Box("menu-halves"));
            // Em duas colunas, para caber por cima dos cartões.
            VisualElement left = Ui.Box("menu-half"), right = Ui.Box("menu-half");
            menuRest.Add(left);
            menuRest.Add(right);
            left.Add(Ui.Text("Paredes", "section"));
            left.Add(wallRow = Ui.Box("row", "entry-kinds"));
            for (int i = 0; i < Hangar.Kinds.Length; i++)
            {
                int kind = i;
                var wall = Ui.Button(Hangar.Kinds[i], () => { game.SetWalls(kind); ShowWalls(); }, "small");
                wall.name = "menu-wall-" + i;
                wallRow.Add(wall);
            }
            ShowWalls();
            left.Add(Ui.Text("Imagem", "section"));
            var mirrorRow = Ui.Box("row", "between", "size-row");
            mirrorRow.Add(Ui.Text("Reflexos no chão"));
            reflections = Ui.Button("", () => { game.Reflections = !game.Reflections; ShowReflections(); }, "small", "toggle");
            reflections.name = "menu-reflections";
            mirrorRow.Add(reflections);
            left.Add(mirrorRow);
            left.Add(Ui.Text("Desliga-os se o jogo ficar lento.", "muted", "wrap"));
            ShowReflections();
            if (Crowd.Ready)
            {
                var shadeRow = Ui.Box("row", "between", "size-row");
                shadeRow.Add(Ui.Text("Sombras automáticas"));
                Button shade = null;
                void Say() { shade.text = game.AutoShadows ? "Ligadas" : "Desligadas"; shade.EnableInClassList("on", game.AutoShadows); }
                shade = Ui.Button("", () => { game.AutoShadows = !game.AutoShadows; Say(); }, "small", "toggle");
                shade.name = "menu-shadows";
                shadeRow.Add(shade);
                left.Add(shadeRow);
                left.Add(Ui.Text("Quando o jogo não chega às 60 imagens por segundo, as sombras ao longe encurtam. A nitidez da imagem não muda.", "muted", "wrap"));
                Say();
            }
            left.Add(Ui.Text("Câmara e teclas", "section"));
            left.Add(Ui.Text("WASD move a câmara, o botão direito roda-a e a roda do rato aproxima. Page Up e Page Down mudam de nível. R roda o que tens na mão. Ao fazer um tapete, E sobe uma altura e Q desce. Esc ou um clique com o botão direito larga-o. 1 a 7 são os cartões de baixo, M move, X apaga, F abre a Fábrica, P também abre os pedidos, e V anda a pé pela fábrica.", "muted", "wrap"));
            right.Add(Ui.Text("Mais", "section"));
            var walk = Ui.Button("Andar a pé pela fábrica (V)", () => { ShowMenu(false); game.StartWalking(); });
            walk.name = "menu-walk";
            right.Add(walk);
            right.Add(Ui.Button("Como montar a primeira linha", () => { ShowMenu(false); ShowHelp(true); }));
            var belts = Ui.Button("Ver variantes de tapete", game.OpenShowroom);
            belts.name = "menu-belts";
            right.Add(belts);
            if (game.ManyGames)
            {
                var back = Ui.Button("Voltar ao menu inicial", game.ToStart);
                back.name = "menu-start";
                right.Add(back);
            }
            right.Add(Ui.Button("Sair do jogo", () => Application.Quit()));
            factoryUi.Add(menu);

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
            game.library.Changed += () => { if (strip == Strip.Machines) RefreshStrip(); if (opened == Window.Add) Rebuild(); };
            game.build.ModeChanged += () =>
            {
                // Com uma ferramenta na mão é preciso ver o chão.
                if (game.build.Mode != BuildMode.Select) { Open(Window.None); ShowCard(null); ShowMenu(false); ShowHelp(false); }
                if (game.build.Mode == BuildMode.Select && overGroup == Strip.None && strip == Strip.Belts) CloseStrip();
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

        readonly Label saveText;
        readonly VisualElement saveRow, newAsk, menuRest;
        /// <summary>Só se começa do zero depois de confirmar. A pergunta fica sozinha no menu.</summary>
        void AskNew(bool on)
        {
            saveRow.style.display = menuRest.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
            newAsk.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        readonly Button reflections;
        readonly VisualElement wallRow;
        void ShowWalls()
        {
            for (int i = 0; i < wallRow.childCount; i++) wallRow[i].EnableInClassList("on", i == Hangar.Kind);
        }

        void ShowReflections()
        {
            reflections.text = game.Reflections ? "Ligados" : "Desligados";
            reflections.EnableInClassList("on", game.Reflections);
        }

        void Toggle(BuildMode m)
        {
            if (game.build.Mode == m) game.build.SetMode(BuildMode.Select);
            else if (m == BuildMode.Space) game.build.StartSpace(game.ViewLevel, false);
            else game.build.SetMode(m);
        }
        public void ShowHelp(bool on) => help.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        public bool MenuOpen { get; private set; }
        public void ShowMenu(bool on)
        {
            MenuOpen = on;
            toast.EnableInClassList("by-menu", on);
            menu.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (Typing) Focused.Blur();
            if (!on) return;
            AskNew(false);
            saveText.text = game.SaveStatus;
            ShowHelp(false);
            Open(Window.None);
            CloseOrders();
            ShowCard(null);
            CloseStrip();
            game.build.SetMode(BuildMode.Select);
        }

        /// <summary>Tecla Esc sem nada na mão: fecha o que está aberto ou, se não houver nada, abre o menu.</summary>
        public void Back()
        {
            if (LargeOpen) CloseLarge();
            else if (opened != Window.None) Open(Window.None);
            else if (MenuOpen) ShowMenu(false);
            else if (shown != null || shownTruck != null || shownZone != null) ShowCard(null);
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

        public void Toast(string text, bool bad)
        {
            // Na página do controlo, as vendas já se veem no histórico: o aviso só tapava a lista.
            if (PageOpen && !bad || Game.AtMenu) return;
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
            if (OrdersOpen) RefreshOrders(); else ShowHero(o.target);
            if (strip == Strip.Exit) RefreshStrip();
        }

        // ---------- Nível e velocidade ----------

        /// <summary>Mostra ou esconde as estantes e o pátio. Se estavam à vista por causa do que se tem na mão, larga-o.</summary>
        void ToggleStore()
        {
            bool open = game.storeRoom.Open;
            if (open)
            {
                game.build.SetMode(BuildMode.Select);
                if (shown is Shelf) ShowCard(null);
            }
            game.StoreOpen = !open;
        }

        void SetSpeed(int v) { game.SetSpeed(v); RefreshSpeed(); }

        int speedShown;
        void RefreshSpeed()
        {
            speedShown = game.simSpeed;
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
            if (strip == Strip.Lift) RefreshStrip();
        }

        // ---------- Barra de construção ----------

        public static string ToolIcon(ToolType t) => t switch
        {
            ToolType.Lamina => "saw", ToolType.Broca => "drill", ToolType.Prensa => "press", ToolType.Rotador => "rot",
            ToolType.Tinta => "paint", ToolType.Torno => "lathe", ToolType.Fresa => "mill", ToolType.Molde => "mould", ToolType.Lixa => "sand", ToolType.Polir => "polish", ToolType.Dobrar => "bend", _ => "join"
        };

        /// <summary>O ícone de um passo: as pontas do vidro têm o delas.</summary>
        public static string ToolIcon(ToolStep s) => GlassCell.Jets(s) ? "jet" : s.ring ? "corebit" : s.Marks ? "engrave" : ToolIcon(s.type);

        static string IconOf(MachineBlueprint bp) => bp.steps.Count > 0 ? ToolIcon(bp.steps[0]) : "arm";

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

        /// <summary>Os detalhes dos tapetes escolhidos estão abertos, em vez da faixa dos tipos.</summary>
        bool details;

        /// <summary>O que se escolheu na fábrica mudou. Tapetes abrem logo a faixa dos tipos; uma mistura abre o painel das ações.</summary>
        void RefreshSelection()
        {
            if (Belts is List<Belt> l)
            {
                if (beltAt == null || !l.Contains(beltAt)) (beltAt, onlyOne) = (null, false);
                if (strip != Strip.Change) OpenStrip(Strip.Change, true); else RefreshStrip();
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
            optionLive.Clear();
            routeAbout = null;
            floorCount = spaceCount = powerCount = storeCount = null;
            var build = game.build;
            bool show = build.Mode == BuildMode.Route || (build.Mode == BuildMode.Mark && build.Marking != MarkTool.Zona) || build.Mode == BuildMode.Floor || build.Mode == BuildMode.Space || build.Mode == BuildMode.Power || build.Mode == BuildMode.Store || build.Mode == BuildMode.Lift || build.Mode == BuildMode.Rack || build.Mode == BuildMode.Shelf || (build.Mode == BuildMode.Select && build.Selected.Count > 0 && (details || Belts == null));
            options.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            if (build.Mode == BuildMode.Select) { SelectionOptions(); return; }
            if (build.Mode == BuildMode.Floor) { FloorOptions(); return; }
            if (build.Mode == BuildMode.Space) { SpaceOptions(); return; }
            if (build.Mode == BuildMode.Power) { PowerOptions(); return; }
            if (build.Mode == BuildMode.Store) { StoreOptions(); return; }
            if (build.Mode == BuildMode.Mark) { MarkOptions(); return; }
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
            if (build.Mode == BuildMode.Rack) { RackOptions(Choices); return; }
            if (build.Mode == BuildMode.Shelf)
            {
                Choices("Para", "shelf-material-", Array.ConvertAll(Warehouse.Materials, m => m.ToString()), Array.IndexOf(Warehouse.Materials, Picked.substance), i => PickMaterial(Warehouse.Materials[i]));
                if (Picked.substance is not (Substance.Areia or Substance.Vidro))
                    Choices("Forma", "shelf-form-", Array.ConvertAll(Warehouse.Forms, f => RawLoad.FormName(f, Picked.substance)), Array.IndexOf(Warehouse.Forms, Picked.form), i => Pick(new RawKind(Warehouse.Forms[i], Picked.substance)));
                return;
            }
            Choices("Tipo", "lift-", Lift.Names, (int)build.Lifting, i => build.Lifting = (LiftKind)i);
            if (Lift.OneWay(build.Lifting)) Choices("Sentido", "liftway-", new[] { "A subir", "A descer" }, build.LiftDown ? 1 : 0, i => build.LiftDown = i == 1);
            options.Add(Ui.Text(Lift.About[(int)build.Lifting], "muted", "wrap"));
            int cost = Balance.LiftPrice(build.Lifting, 2);
            options.Add(Ui.Text($"Leva {Balance.LiftRate(build.Lifting, 0)} peças por minuto. Custa {Ui.Euro(cost)} com dois níveis, e mais {Ui.Euro(Balance.LiftPrice(build.Lifting, 3) - cost)} por cada nível acima.", "value", "wrap"));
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
            var row = Ui.Box("row", "option-row");
            void Pick(string text, string name, bool on, Action click)
            {
                var b = Ui.Button(text, click, "small");
                b.name = name;
                b.EnableInClassList("on", on);
                row.Add(b);
            }
            row.Add(Ui.Text("Trajeto", "option-name"));
            var all = game.warehouse.trucks;
            for (int i = 0; i < all.Count; i++)
            {
                int n = i;
                Pick(all.Count > 3 ? game.warehouse.NameOf(all[i]).Replace("Empilhadora a", "A").Replace("Empilhadora l", "L") : game.warehouse.NameOf(all[i]), "route-" + i, build.RouteOf == i, () => build.StartRoute(n, false));
            }
            options.Add(row);
            row = Ui.Box("row", "option-row");
            row.Add(Ui.Text("No chão", "option-name"));
            Pick("Desenhar", "route-draw", !build.RouteErase, () => build.StartRoute(build.RouteOf, false));
            Pick("Apagar", "route-erase", build.RouteErase, () => build.StartRoute(build.RouteOf, true));
            Pick("Apagar tudo e andar livre", "route-free", false, () => { game.ClearTrack(build.RouteOf); build.StartRoute(build.RouteOf, false); });
            options.Add(row);
            options.Add(routeAbout = Ui.Text("", "muted", "wrap"));
            TickRoute();
        }

        void TickRoute()
        {
            if (routeAbout == null) return;
            string say = game.warehouse.About(game.warehouse.trucks[game.build.RouteOf]);
            if (routeAbout.text != say) routeAbout.text = say;
        }

        Label floorCount;
        Button floorPay, floorDrop;

        /// <summary>O que dá o chão escolhido e a conta do retângulo.</summary>
        void FloorOptions()
        {
            var build = game.build;
            var rule = Balance.Floors[build.Laying];
            var line = Ui.Box("row", "floor-line");
            line.Add(Ui.Text(FloorFinish.All[build.Laying].name, "value", "floor-name"));
            var about = Ui.Box("grow", "floor-about");
            var gains = Ui.Box("row");
            gains.Add(rule.Now != null ? Ui.Chip("ok", "check", rule.Now) : Ui.Text(rule.later == null ? "Sem vantagens." : "Por agora só muda o aspeto.", "value"));
            if (rule.later != null) gains.Add(Ui.Text("Mais à frente no jogo: " + char.ToLower(rule.later[0]) + rule.later.Substring(1) + ".", "muted", "floor-later"));
            about.Add(gains);
            line.Add(about);
            line.Add(floorCount = Ui.Text("", "value", "floor-count"));
            line.Add(floorDrop = Ui.Button("Cancelar", build.DropZone, "white"));
            floorDrop.name = "floor-cancel";
            line.Add(floorPay = Ui.Button("", build.ConfirmZone, "primary", "floor-pay"));
            floorPay.name = "floor-pay";
            options.Add(line);
            TickFloor();
        }

        Label spaceCount;
        Button spacePay, spaceDrop;

        /// <summary>Aumentar ou diminuir, o preço da próxima célula e a conta do retângulo.</summary>
        void SpaceOptions()
        {
            var build = game.build;
            var line = Ui.Box("row", "floor-line");
            if (build.SpaceLevel == 0)
                foreach (bool store in new[] { false, true })
                {
                    bool s = store;
                    var side = Ui.Button(store ? "Estantes" : "Fábrica", () => build.StartSpace(0, build.SpaceBack, s), "small");
                    side.name = store ? "space-store" : "space-factory";
                    side.EnableInClassList("on", build.SpaceStore == store);
                    if (store) side.style.marginRight = 24;
                    line.Add(side);
                }
            foreach (bool back in new[] { false, true })
            {
                bool b = back;
                // Um nível que ainda não existe só se pode comprar.
                if (back && build.SpaceLevel >= FactoryGrid.Levels) continue;
                var pick = Ui.Button(back ? "Diminuir" : "Aumentar", () => build.StartSpace(build.SpaceLevel, b, build.SpaceStore), "small");
                pick.name = back ? "space-less" : "space-more";
                pick.EnableInClassList("on", build.SpaceBack == back);
                line.Add(pick);
            }
            var about = Ui.Box("grow", "floor-about", "space-about");
            about.Add(Ui.Text(build.SpaceBack ? "Não devolve o dinheiro." : $"{(build.SpaceLevel == 0 ? "Próxima célula" : $"Nível {build.SpaceLevel + 1}, cada célula")}: {Ui.Euro(Balance.NextCell(build.SpaceLevel, FactoryGrid.Paid(build.SpaceLevel)))}", "value"));
            line.Add(about);
            line.Add(spaceCount = Ui.Text("", "value", "floor-count", "space-count"));
            line.Add(spaceDrop = Ui.Button("Cancelar", build.DropZone, "white"));
            spaceDrop.name = "space-cancel";
            line.Add(spacePay = Ui.Button("", build.ConfirmZone, build.SpaceBack ? "red" : "primary", "floor-pay"));
            spacePay.name = "space-pay";
            options.Add(line);
            TickSpace();
        }

        void TickSpace()
        {
            if (spaceCount == null) return;
            var build = game.build;
            spaceDrop.style.visibility = spacePay.style.visibility = build.ZoneReady ? Visibility.Visible : Visibility.Hidden;
            string say = "", pay = build.SpaceBack ? "Tirar" : "Pagar";
            bool can = false;
            if (build.Zone is RectInt r && build.Offer is Land.Offer o)
            {
                int n = o.cells.Count;
                say = $"{r.width} × {r.height}: {(n == 1 ? "1 célula" : n + " células")}";
                if (!build.SpaceBack && n > 0) { say += ", " + Ui.Euro(o.price); pay = "Pagar " + Ui.Euro(o.price); }
                can = o.no == null && (build.SpaceBack || game.Money >= o.price);
                if (o.no != null) say = o.no;
                else if (!can) say += "\n" + game.Short(o.price);
                else if (!build.SpaceBack && game.Tight(o.price) is string tight) say += "\n" + tight;
            }
            if (spaceCount.text != say) spaceCount.text = say;
            if (spacePay.text != pay) spacePay.text = pay;
            spacePay.SetEnabled(can);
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

        /// <summary>O que se marca, a cor, e o que cada marcação deixa escolher.</summary>
        void MarkOptions()
        {
            var build = game.build;
            var tools = Ui.Box("row", "option-row");
            void Tool(MarkTool t, string text)
            {
                var b = Ui.Button(text, () => build.StartMark(t), "small");
                b.name = "mark-" + t.ToString().ToLower();
                b.EnableInClassList("on", build.Marking == t);
                tools.Add(b);
            }
            tools.Add(Ui.Text("Marcar", "option-name"));
            Tool(MarkTool.Faixa, "Faixa");
            Tool(MarkTool.Seta, "Seta");
            Tool(MarkTool.Simbolo, "Número ou símbolo");
            Tool(MarkTool.Placa, "Placa de pé");
            Tool(MarkTool.Apagar, "Apagar");
            tools.Add(Ui.Box("grow"));
            string price = build.Marking switch { MarkTool.Faixa => Ui.Euro(Balance.StripePrice) + " por célula", MarkTool.Placa => Ui.Euro(Balance.PostPrice) + " cada", MarkTool.Apagar => "Não devolve o dinheiro", _ => Ui.Euro(Balance.StencilPrice) + " cada" };
            tools.Add(Ui.Text(price, "value", "mark-price"));
            options.Add(tools);
            if (build.Marking == MarkTool.Apagar) return;

            var colors = Ui.Box("row", "option-row", "mark-colors");
            colors.Add(Ui.Text("Cor", "option-name"));
            for (int i = 0; i < Zones.Colors.Length; i++)
            {
                int c = i;
                var b = Ui.Button("", () => { build.MarkColor = c; RefreshOptions(); }, "swatch");
                b.name = "mark-color-" + i;
                b.tooltip = Zones.Colors[i].name;
                b.style.backgroundColor = Pal.Get(Zones.Colors[i].pal);
                b.EnableInClassList("on", build.MarkColor == i);
                colors.Add(b);
            }
            options.Add(colors);

            if (build.Marking == MarkTool.Faixa)
            {
                colors.Add(Ui.Text("Estilo", "option-name", "mark-second"));
                for (int i = 0; i < Zones.Styles.Length; i++)
                {
                    int s = i;
                    var b = Ui.Button(Zones.Styles[i], () => { build.MarkStyle = s; RefreshOptions(); }, "small");
                    b.name = "mark-style-" + i;
                    b.EnableInClassList("on", build.MarkStyle == i);
                    colors.Add(b);
                }
            }
            else if (build.Marking == MarkTool.Simbolo)
            {
                var row = Ui.Box("row", "option-row", "mark-symbols");
                row.Add(Ui.Text("Qual", "option-name"));
                for (int i = 0; i < Zones.Symbols.Length; i++)
                {
                    int s = i;
                    void Pick() { build.MarkSymbol = s; RefreshOptions(); }
                    var b = i < 10 ? Ui.Button(Zones.Symbols[i], Pick, "small") : Ui.IconButton(Zones.Symbols[i], null, Pick, 20, "small");
                    b.name = "mark-symbol-" + i;
                    b.tooltip = Zones.SymbolName(i);
                    b.EnableInClassList("on", build.MarkSymbol == i);
                    row.Add(b);
                }
                options.Add(row);
            }
            else if (build.Marking == MarkTool.Placa)
            {
                colors.Add(Ui.Text("Texto", "option-name", "mark-second"));
                var text = new TextField { maxLength = Zones.NameLength, value = build.MarkText };
                text.name = "mark-text";
                text.AddToClassList("mark-field");
                text.RegisterValueChangedCallback(e => build.MarkText = e.newValue);
                colors.Add(text);
            }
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
            if (floorCount == null) return;
            var build = game.build;
            bool ready = build.ZoneReady;
            floorDrop.style.visibility = floorPay.style.visibility = ready ? Visibility.Visible : Visibility.Hidden;
            string say = "", pay = "Aplicar";
            bool can = false;
            if (build.Zone is RectInt r)
            {
                int n = game.floors.Changes(game.ViewLevel, r, build.Laying), price = n * Balance.Floors[build.Laying].price;
                can = n > 0 && (price == 0 || game.Money >= price);
                int save = n > 0 ? game.accounts.Saving(game.ViewLevel, r, build.Laying) : 0;
                say = n == 0 ? $"{r.width} × {r.height}: já tem este chão" : $"{r.width} × {r.height}: {(n == 1 ? "1 célula" : n + " células")}, {(price == 0 ? "sem custos" : Ui.Euro(price))}";
                if (n > 0 && !can) say += "\n" + game.Short(price);
                else if (n > 0 && game.Tight(price) is string tight) say += "\n" + tight;
                else if (save != 0) say += $"\n{(save > 0 ? "Poupa" : "Gasta mais")} {Ui.Euro(Math.Abs(save))} por dia";
                if (price > 0) pay = "Pagar " + Ui.Euro(price);
            }
            if (floorCount.text != say) floorCount.text = say;
            if (floorPay.text != pay) floorPay.text = pay;
            floorPay.SetEnabled(can);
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
            thumbs.Tick();
            if (Typing && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ShowMenu(false);
            // Clicar no chão larga o campo de texto, para as teclas voltarem a mexer a câmara.
            if (Typing && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && !PointerOverUi()) Focused.Blur();
            TickPage();
            TickBar();
            TickPlaces();
            TickPaint();
            money.text = Ui.Euro(game.Money);
            TickDay();
            if (speedShown != game.simSpeed) RefreshSpeed();
            TickFloor();
            TickSpace();
            TickPower();
            TickStore();
            TickRoute();
            TickFps();
            TurnHero();
            TickLarge();
            TurnInspect();
            if (toastLeft > 0 && (toastLeft -= Time.unscaledDeltaTime) <= 0) toast.style.display = DisplayStyle.None;
            TickCard();
            TickMarks();
            TickTip();
            if (Time.unscaledTime < liveAt) return;
            liveAt = Time.unscaledTime + 0.25f;
            TickProblems();
            TickWindow();
            TickOrders();
            RefreshRing();
            RefreshAbout();
            RefreshPaint();
            RefreshChecker();
            if (MenuOpen) saveText.text = game.SaveStatus;
            foreach (var a in optionLive) a();
            if (stripBox.style.display != DisplayStyle.None) foreach (var a in stripLive) a();
        }
    }
}
