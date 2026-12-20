using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Interface da fábrica. Sempre à vista: dinheiro, nível e velocidade em cima, menus à esquerda, construção em baixo
    /// e o pedido atual à direita. As janelas estão em HudWindows e o cartão de cada objeto em HudCard.
    /// </summary>
    public sealed partial class Hud
    {
        readonly Game game;
        readonly VisualElement root, factoryUi, bar, speedRow, levelRow, options, help, menu, orderBar;
        readonly Thumbs thumbs = new Thumbs();
        readonly ScrollView barScroll;
        readonly Label money, profit, day, hint, toast, orderTitle, orderCount, orderPrice;
        readonly Dictionary<BuildMode, Button> modeButtons = new Dictionary<BuildMode, Button>();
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

            factoryUi = Ui.Box("layer");
            root.Add(factoryUi);
            OrderImage = new RenderTexture(640, 420, 24) { antiAliasing = 4 };

            BuildCard();

            // ---------- Em cima ----------
            var purse = Ui.Box("panel", "pill", "money-pill");
            var coin = new Icon("coin", 45);
            coin.AddToClassList("gold");
            purse.Add(coin);
            purse.Add(money = Ui.Text("", "money"));
            purse.Add(Ui.Box("line"));
            Label Count(string name)
            {
                var box = Ui.Box("count");
                box.Add(Ui.Text(name, "muted"));
                var v = Ui.Text("", "count-value");
                box.Add(v);
                purse.Add(box);
                return v;
            }
            profit = Count("Lucro de hoje");
            factoryUi.Add(purse);

            var centre = Ui.Box("top-centre");
            var clock = Ui.Box("panel", "pill", "clock-pill");
            var date = Ui.Box("date");
            date.Add(day = Ui.Text("", "count-value"));
            var gone = Ui.Box("track");
            gone.Add(dayFill = Ui.Box("fill"));
            date.Add(gone);
            clock.Add(date);
            clock.Add(Ui.Box("line"));
            clock.Add(Ui.Text("Nível", "muted"));
            clock.Add(levelRow = Ui.Box("row"));
            clock.Add(Ui.Box("line"));
            clock.Add(speedRow = Ui.Box("row"));
            foreach (int s in new[] { 0, 1, 2, 4 })
            {
                int v = s;
                var b = s < 2 ? Ui.IconButton(s == 0 ? "pause" : "play", null, () => SetSpeed(v), 20, "square") : Ui.Button(s + "x", () => SetSpeed(v), "square");
                b.name = "speed-" + s;
                speedRow.Add(b);
            }
            clock.Add(Ui.Box("line"));
            store = Ui.IconButton("eye", "Armazém", ToggleStore, 20);
            store.name = "store-view";
            store.style.height = 44;
            (store.style.paddingLeft, store.style.paddingRight) = (12, 14);
            clock.Add(store);
            centre.Add(clock);
            factoryUi.Add(centre);

            var gear = Ui.IconButton("gear", null, () => ShowMenu(!MenuOpen), 32, "blue", "gear");
            gear.name = "menu-open";
            factoryUi.Add(gear);
            // Ao lado da roda dentada, encostado à direita para os números não mexerem o resto.
            var rate = Ui.Box("panel", "pill");
            rate.name = "fps";
            rate.pickingMode = PickingMode.Ignore;
            (rate.style.right, rate.style.top, rate.style.height) = (108, 36, 44);
            (rate.style.paddingLeft, rate.style.paddingRight) = (14, 14);
            rate.style.borderBottomWidth = 4;
            rate.Add(fps = Ui.Text("– FPS", "value"));
            factoryUi.Add(rate);

            // ---------- À esquerda ----------
            var rail = Ui.Box("panel", "rail");
            foreach (var (w, name, icon, id) in new[] { (Window.Orders, "Pedidos", "list", "orders"), (Window.Material, "Material", "truck", "material"), (Window.Placed, "Máquinas", "arm", "machines"), (Window.Accounts, "Contas", "bars", "accounts"), (Window.Upgrades, "Melhorias", "up", "upgrades") })
            {
                var ww = w;
                var b = Ui.IconButton(icon, name, () => Open(opened == ww ? Window.None : ww), 35, "big");
                b.name = "rail-" + id;
                railButtons[w] = b;
                rail.Add(b);
            }
            alert = Ui.Text("", "alert");
            railButtons[Window.Placed].Add(alert);
            materialAlert = Ui.Text("!", "alert");
            railButtons[Window.Material].Add(materialAlert);
            debtAlert = Ui.Text("!", "alert");
            railButtons[Window.Accounts].Add(debtAlert);
            factoryUi.Add(rail);

            // ---------- Pedido atual ----------
            var order = Ui.Button("", () => Open(Window.Orders), "order-card");
            order.name = "order-card";
            var preview = Ui.Box("order-preview");
            preview.style.backgroundImage = Background.FromRenderTexture(OrderImage);
            order.Add(preview);
            order.Add(Ui.Text("Pedido atual", "muted"));
            order.Add(orderTitle = Ui.Text("", "order-title"));
            order.Add(orderBar = Ui.Box());
            var line = Ui.Box("row", "between");
            line.Add(orderCount = Ui.Text("", "value"));
            line.Add(orderPrice = Ui.Text("", "value"));
            order.Add(line);
            factoryUi.Add(order);

            window = Ui.Box("panel", "window");
            factoryUi.Add(window);

            // ---------- Em baixo ----------
            var bottom = Ui.Box("bottom");
            bottom.Add(options = Ui.Box("panel", "options"));
            bottom.Add(hint = Ui.Text("", "hint"));
            var dock = Ui.Box("panel", "dock");
            addButton = Ui.IconButton("plus", "Adicionar\nmáquina", () => Open(opened == Window.Add ? Window.None : Window.Add), 35, "big", "primary", "add");
            addButton.name = "add-machine";
            dock.Add(addButton);
            dock.Add(Ui.Box("line"));
            barScroll = new ScrollView(ScrollViewMode.Horizontal) { verticalScrollerVisibility = ScrollerVisibility.Hidden };
            barScroll.AddToClassList("machines");
            bar = barScroll.contentContainer;
            dock.Add(barScroll);
            dock.Add(Ui.Box("line"));
            dock.Add(Tile(BuildMode.Belt, "mode-belt", thumbs.Belt(ConveyorKind.Atual), "Tapete", Ui.Euro(Belt.Price)));
            dock.Add(Tile(BuildMode.Lift, "mode-lift", thumbs.Elevator(LiftKind.Garfos), "Elevador", "grátis"));
            dock.Add(Tile(BuildMode.Shelf, "mode-shelf", thumbs.Rack(RawForm.Cubo), "Estante", "grátis"));
            dock.Add(Tile(BuildMode.Dock, "mode-dock", thumbs.Dock(), "Entrada", Ui.Euro(Dock.Price)));
            dock.Add(Tile(BuildMode.Floor, "mode-floor", thumbs.Floor(1), "Chão", "por célula"));
            dock.Add(Tile(BuildMode.Space, "mode-space", thumbs.Space(), "Espaço", "por célula"));
            dock.Add(Ui.Box("line"));
            foreach (var (mode, name, icon, colour, id) in new[] { (BuildMode.Move, "Mover", "move", "blue", "mode-move"), (BuildMode.Delete, "Apagar", "trash", "red", "mode-delete") })
            {
                var m = mode;
                var b = Ui.IconButton(icon, name, () => Toggle(m), 32, "big", "hand", colour);
                b.name = id;
                modeButtons[m] = b;
                dock.Add(b);
            }
            bottom.Add(dock);
            factoryUi.Add(bottom);

            // ---------- Ajuda e menu ----------
            help = Ui.Box("panel", "help");
            help.Add(Ui.Text("Como montar a primeira linha", "title"));
            string[] steps =
            {
                "Vê a peça pedida, à direita.",
                "Em \"Adicionar máquina\" escolhe uma, ou desenha uma nova: junta uma Lâmina e acerta o corte.",
                "Clica no chão para a colocar. A tecla R roda-a.",
                "Em \"Material\" escolhe o que precisas, põe uma estante na zona azul, encomenda e carrega em \"Usar na linha\".",
                "Com \"Tapete\", arrasta da entrada verde-azulada até à máquina, e da máquina até à entrega laranja."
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

            menu = Ui.Box("panel", "help", "menu");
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
            newAsk.Add(Ui.Text("Começar uma fábrica nova? Ficas sem o que está montado, sem o dinheiro e sem os pedidos feitos. As máquinas que desenhaste continuam na lista.", "wrap"));
            var answers = Ui.Box("row", "save-row");
            var keep = Ui.Button("Cancelar", () => AskNew(false), "small");
            keep.name = "menu-new-no";
            answers.Add(keep);
            var sure = Ui.Button("Começar do zero", game.NewFactory, "small", "red");
            sure.name = "menu-new-yes";
            answers.Add(sure);
            newAsk.Add(answers);
            menu.Add(menuRest = Ui.Box("menu"));
            menuRest.Add(Ui.Text("Paredes", "section"));
            menuRest.Add(wallRow = Ui.Box("row", "entry-kinds"));
            for (int i = 0; i < Hangar.Kinds.Length; i++)
            {
                int kind = i;
                var wall = Ui.Button(Hangar.Kinds[i], () => { game.SetWalls(kind); ShowWalls(); }, "small");
                wall.name = "menu-wall-" + i;
                wallRow.Add(wall);
            }
            ShowWalls();
            menuRest.Add(Ui.Text("Imagem", "section"));
            var mirrorRow = Ui.Box("row", "between", "size-row");
            mirrorRow.Add(Ui.Text("Reflexos no chão"));
            reflections = Ui.Button("", () => { game.Reflections = !game.Reflections; ShowReflections(); }, "small", "toggle");
            reflections.name = "menu-reflections";
            mirrorRow.Add(reflections);
            menuRest.Add(mirrorRow);
            menuRest.Add(Ui.Text("Desliga-os se o jogo ficar lento.", "muted", "wrap"));
            ShowReflections();
            menuRest.Add(Ui.Text("Câmara e teclas", "section"));
            menuRest.Add(Ui.Text("WASD move a câmara, o botão direito roda-a e a roda do rato aproxima. Page Up e Page Down mudam de nível. R roda o que tens na mão e Esc larga-o.", "muted", "wrap"));
            menuRest.Add(Ui.Text("Mais", "section"));
            menuRest.Add(Ui.Button("Como montar a primeira linha", () => { ShowMenu(false); ShowHelp(true); }));
            var belts = Ui.Button("Ver variantes de tapete", game.OpenShowroom);
            belts.name = "menu-belts";
            menuRest.Add(belts);
            menuRest.Add(Ui.Button("Sair do jogo", () => Application.Quit()));
            factoryUi.Add(menu);

            toast = Ui.Text("", "toast");
            toast.style.display = DisplayStyle.None;
            root.Add(toast);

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
            orderCam.backgroundColor = Thumbs.Sky;
            orderCam.targetTexture = OrderImage;
            orderCam.gameObject.AddComponent<UniversalAdditionalCameraData>();

            game.orders.Changed += RefreshOrder;
            game.library.Changed += () => { RefreshBar(); if (opened == Window.Add) Rebuild(); };
            game.build.ModeChanged += () =>
            {
                // Com uma ferramenta na mão é preciso ver o chão.
                if (game.build.Mode != BuildMode.Select) { Open(Window.None); ShowCard(null); ShowMenu(false); ShowHelp(false); }
                RefreshBar();
                RefreshOptions();
                RefreshLevels();
            };
            game.build.SelectionChanged += RefreshOptions;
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
            ShowCard(null);
            game.build.SetMode(BuildMode.Select);
        }

        /// <summary>Tecla Esc sem nada na mão: fecha o que está aberto ou, se não houver nada, abre o menu.</summary>
        public void Back()
        {
            if (opened != Window.None) Open(Window.None);
            else if (shown != null) ShowCard(null);
            else ShowMenu(!MenuOpen);
        }

        public void SetWorkshop(bool on)
        {
            factoryUi.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
            if (on) { Open(Window.None); ShowCard(null); }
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

        public bool PointerOverUi()
        {
            if (root.panel == null || Mouse.current == null) return false;
            if (game.workshop.DraggingHandle) return true;
            Vector2 m = Mouse.current.position.ReadValue();
            var p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(m.x, Screen.height - m.y));
            var hit = root.panel.Pick(p);
            return hit != null && hit != root && hit != root.panel.visualTree;
        }

        public void Toast(string text, bool bad)
        {
            toast.text = text;
            toast.EnableInClassList("bad", bad);
            toast.style.display = DisplayStyle.Flex;
            toastLeft = Mathf.Max(2.6f, text.Length * 0.06f);
        }

        void RefreshOrder()
        {
            var o = game.orders.Current;
            orderTitle.text = o.title;
            orderCount.text = $"{o.delivered} de {o.quantity}";
            orderPrice.text = $"{Ui.Euro(o.price)} cada";
            orderBar.Clear();
            orderBar.Add(Ui.Segments(o.delivered, o.quantity));
            orderMesh.sharedMesh = o.target.Mesh;
            // As peças pequenas aparecem aumentadas, para se perceber a forma.
            var z = o.target.size;
            orderMesh.transform.localScale = Vector3.one * Mathf.Clamp(1.05f / Mathf.Max(z.x, Mathf.Max(z.y, z.z)), 1, 2.6f);
            orderRenderer.sharedMaterials = Mats.ForShape(o.target);
            if (opened == Window.Orders) Rebuild();
        }

        // ---------- Nível e velocidade ----------

        Button store;
        bool? storeShown;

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

        void TickStoreView()
        {
            bool open = game.storeRoom.Open;
            if (storeShown == open) return;
            storeShown = open;
            store.EnableInClassList("blue", open);
            store.tooltip = open ? "Fechar o armazém: as estantes e o pátio deixam de se ver" : "Ver o armazém por dentro e o pátio";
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
            if (shown is LiftStation) ShowCard(shown);
        }

        // ---------- Barra de construção ----------

        public static string ToolIcon(ToolType t) => t switch
        {
            ToolType.Lamina => "saw", ToolType.Broca => "drill", ToolType.Prensa => "press", ToolType.Rotador => "rot",
            ToolType.Tinta => "paint", ToolType.Torno => "lathe", ToolType.Molde => "mould", _ => "join"
        };

        static string IconOf(MachineBlueprint bp) => bp.steps.Count > 0 ? ToolIcon(bp.steps[0].type) : "arm";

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

        static void FillTile(Button b, VisualElement pic, string name, string price)
        {
            b.Add(pic);
            b.Add(Ui.Text(name, "card-name"));
            b.Add(Ui.Text(price, "muted"));
        }

        Button Tile(BuildMode mode, string id, VisualElement thumb, string name, string price)
        {
            var b = Ui.Button("", () => Toggle(mode), "tile");
            b.name = id;
            FillTile(b, Pic(thumb, null), name, price);
            modeButtons[mode] = b;
            return b;
        }

        void RefreshBar()
        {
            foreach (var m in modeButtons) m.Value.EnableInClassList("on", game.build.Mode == m.Key);
            bar.Clear();
            foreach (var bp in game.library.items)
            {
                var b = bp;
                var tile = Ui.Button("", () => { if (game.build.Placing == b) game.build.SetMode(BuildMode.Select); else game.build.SetMode(BuildMode.Machine, b); }, "tile", "machine");
                tile.EnableInClassList("on", game.build.Placing == bp);
                FillTile(tile, Pic(thumbs.Machine(bp), IconOf(bp)), bp.name, Ui.Euro(bp.Cost));
                bar.Add(tile);
                // A máquina escolhida, ou acabada de guardar, fica sempre à vista.
                if (game.build.Placing == bp) barScroll.schedule.Execute(() => { if (tile.panel != null) barScroll.ScrollTo(tile); }).StartingIn(80);
            }
        }

        /// <summary>Opções da ferramenta que se tem na mão, por cima da barra.</summary>
        void RefreshOptions()
        {
            options.Clear();
            optionLive.Clear();
            routeAbout = null;
            floorCount = spaceCount = powerCount = storeCount = markCount = null;
            var build = game.build;
            bool show = build.Mode == BuildMode.Route || build.Mode == BuildMode.Mark || build.Mode == BuildMode.Floor || build.Mode == BuildMode.Space || build.Mode == BuildMode.Power || build.Mode == BuildMode.Store || build.Mode == BuildMode.Belt || build.Mode == BuildMode.Lift || build.Mode == BuildMode.Shelf || build.Mode == BuildMode.Dock || (build.Mode == BuildMode.Select && build.Selected.Count > 0);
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
            if (build.Mode == BuildMode.Belt)
            {
                Choices("Tipo", "belt-", KindNames(), (int)build.Kind, i => build.Kind = (ConveyorKind)i);
                Choices("Nível", "belt-level-", LevelNames(build.Kind), build.BeltLevel, i => build.BeltLevel = i);
                Choices("Largura", "belt-new-wide-", new[] { "1 célula", "2 células", "3 células" }, build.BeltWide - 1, i => build.BeltWide = i + 1);
                if (build.BeltWide > 1) SideButtons(options[options.childCount - 1], build.BeltSide, s => { build.BeltSide = s; RefreshOptions(); });
                var corners = new List<string> { "Curva" };
                corners.AddRange(Factory.Corner.Names);
                Choices("Cantos", "corner-", corners, (int)build.Corner, i => build.Corner = (CornerKind)i);
                options.Add(Ui.Text(build.Corner == CornerKind.Curva ? Conveyor.About[(int)build.Kind] : Factory.Corner.About[(int)build.Corner - 1], "muted", "wrap"));
                options.Add(Ui.Text($"Bom para: {Lower(BeltRules.Good[(int)build.Kind])}. {(build.Kind == ConveyorKind.Atual ? "Atenção" : "Não serve para")}: {Lower(BeltRules.Bad[(int)build.Kind])}.", "muted", "wrap", "belt-use"));
                return;
            }
            if (build.Mode == BuildMode.Shelf || build.Mode == BuildMode.Dock)
            {
                Choices(build.Mode == BuildMode.Dock ? "Recebe" : "Para", "shelf-material-", Array.ConvertAll(Warehouse.Materials, m => m.ToString()), Array.IndexOf(Warehouse.Materials, Picked.substance), i => PickMaterial(Warehouse.Materials[i]));
                if (Picked.substance != Substance.Areia)
                    Choices("Forma", "shelf-form-", Array.ConvertAll(Warehouse.Forms, f => RawLoad.FormName(f, Picked.substance)), Array.IndexOf(Warehouse.Forms, Picked.form), i => Pick(new RawKind(Warehouse.Forms[i], Picked.substance)));
                return;
            }
            Choices("Tipo", "lift-", Lift.Names, (int)build.Lifting, i => build.Lifting = (LiftKind)i);
            if (Lift.OneWay(build.Lifting)) Choices("Sentido", "liftway-", new[] { "A subir", "A descer" }, build.LiftDown ? 1 : 0, i => build.LiftDown = i == 1);
            options.Add(Ui.Text(Lift.About[(int)build.Lifting], "muted", "wrap"));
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

        /// <summary>Os chãos com o preço por célula, o que dá o escolhido e a conta do retângulo.</summary>
        void FloorOptions()
        {
            var build = game.build;
            var row = Ui.Box("row", "floor-row");
            for (int i = 0; i < FloorFinish.All.Length; i++)
            {
                int ii = i, price = Balance.Floors[i].price;
                var b = Ui.Button("", () => { build.Laying = ii; RefreshOptions(); }, "tile", "floor-tile");
                b.name = "floor-" + i;
                b.EnableInClassList("on", build.Laying == i);
                FillTile(b, Pic(thumbs.Floor(i), null), FloorFinish.All[i].name, price == 0 ? "incluído" : Ui.Euro(price) + " por célula");
                row.Add(b);
            }
            options.Add(row);
            var rule = Balance.Floors[build.Laying];
            var line = Ui.Box("row", "floor-line");
            var marks = Ui.Button("Zonas e marcações", () => build.StartMark(MarkTool.Zona), "blue", "floor-marks");
            marks.name = "floor-marks";
            line.Add(marks);
            var routes = Ui.Button("Trajetos das empilhadoras", () => build.StartRoute(0, false), "blue", "floor-marks");
            routes.name = "floor-routes";
            line.Add(routes);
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

        Label markCount;
        Button markPay, markDrop;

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
            Tool(MarkTool.Zona, "Zona com nome");
            Tool(MarkTool.Faixa, "Faixa");
            Tool(MarkTool.Seta, "Seta");
            Tool(MarkTool.Simbolo, "Número ou símbolo");
            Tool(MarkTool.Placa, "Placa de pé");
            Tool(MarkTool.Apagar, "Apagar");
            tools.Add(Ui.Box("grow"));
            string price = build.Marking switch { MarkTool.Zona => Ui.Euro(Balance.ZonePrice) + " cada", MarkTool.Faixa => Ui.Euro(Balance.StripePrice) + " por célula", MarkTool.Placa => Ui.Euro(Balance.PostPrice) + " cada", MarkTool.Apagar => "Não devolve o dinheiro", _ => Ui.Euro(Balance.StencilPrice) + " cada" };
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
            else if (build.Marking == MarkTool.Zona)
            {
                build.ZoneName ??= game.zones.NewName();
                var line = Ui.Box("row", "floor-line");
                line.Add(Ui.Text("Nome", "option-name"));
                var text = new TextField { maxLength = Zones.NameLength, value = build.ZoneName };
                text.name = "zone-name";
                text.AddToClassList("mark-field");
                text.RegisterValueChangedCallback(e => build.ZoneName = e.newValue);
                line.Add(text);
                line.Add(Ui.Box("grow"));
                line.Add(markCount = Ui.Text("", "value", "floor-count"));
                line.Add(markDrop = Ui.Button("Cancelar", build.DropZone, "white"));
                markDrop.name = "zone-cancel";
                line.Add(markPay = Ui.Button("Criar", build.ConfirmZone, "primary", "floor-pay"));
                markPay.name = "zone-create";
                options.Add(line);
                TickMark();
            }
        }

        void TickMark()
        {
            if (markCount == null) return;
            var build = game.build;
            markDrop.style.visibility = markPay.style.visibility = build.ZoneReady ? Visibility.Visible : Visibility.Hidden;
            string say = "";
            if (build.Zone is RectInt r)
            {
                bool rich = game.Money >= Balance.ZonePrice;
                say = $"{r.width} × {r.height} células, {Ui.Euro(Balance.ZonePrice)}{(rich ? "" : "\n" + game.Short(Balance.ZonePrice))}";
                markPay.SetEnabled(rich && game.zones.Refuse(game.ViewLevel, r) == null);
            }
            if (markCount.text != say) markCount.text = say;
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

        /// <summary>Textos e etiquetas da janela e do cartão que acompanham a fábrica sem refazer os botões.</summary>
        readonly List<Action> windowLive = new List<Action>(), cardLive = new List<Action>();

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

        VisualElement dayFill, debtAlert;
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
            debtAlert.style.display = owing ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void Tick()
        {
            thumbs.Tick();
            if (Typing && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ShowMenu(false);
            // Clicar no chão larga o campo de texto, para as teclas voltarem a mexer a câmara.
            if (Typing && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && !PointerOverUi()) Focused.Blur();
            money.text = Ui.Euro(game.Money);
            TickDay();
            string say = game.build.Mode switch
            {
                BuildMode.Belt => "Arrasta para desenhar o tapete. Clica num que já exista para lhe mudar o tipo. Esc para sair.",
                BuildMode.Lift => "Clica para colocar. R roda. As setas mostram por onde as peças entram e saem em cada nível. Esc para sair.",
                BuildMode.Shelf => game.build.HoverText != "" ? game.build.HoverText : "Clica dentro da zona azul, à esquerda. R roda. A frente precisa de espaço para a empilhadora. Esc para sair.",
                BuildMode.Dock => game.build.HoverText != "" ? game.build.HoverText : "Clica para colocar. R roda. A seta é por onde saem as peças. A amarelo, o espaço da empilhadora. Esc para sair.",
                BuildMode.Move when game.build.Moving != null => game.build.HoverText != "" ? game.build.HoverText : "Clica no sítio novo. R roda. Esc deixa tudo como estava.",
                BuildMode.Move => game.build.HoverText != "" ? game.build.HoverText : "Clica na máquina, elevador, estante, entrada ou entrega que queres mudar de sítio. Esc para sair.",
                BuildMode.Machine when game.build.HoverText != "" => game.build.HoverText,
                BuildMode.Machine when game.build.Placing.IsAssembler => "Clica para colocar. R roda. A peça 1 entra na célula da frente. A peça 2 entra na do braço, por trás ou pelo lado.",
                BuildMode.Machine => "Clica para colocar. R roda. Verde é a entrada, laranja a saída. Esc para sair.",
                BuildMode.Floor => game.build.ZoneReady ? "Confirma em \"Pagar\" ou com Enter. Arrasta outra vez para mudar a zona. Esc larga-a." : "Escolhe um chão e arrasta um retângulo. Podes pôr chão por baixo do que já está montado. Esc para sair.",
                BuildMode.Store => game.build.ZoneReady ? "O que está a verde vai junto. Arrasta outra vez para mudar a zona. Esc larga-a." : "Arrasta por cima da linha que queres guardar ou mudar de sítio. Esc para sair.",
                BuildMode.Mark => game.build.HoverText != "" ? game.build.HoverText : game.build.Marking switch
                {
                    MarkTool.Zona => game.build.ZoneReady ? "Confirma em \"Criar\" ou com Enter. Arrasta outra vez para mudar o retângulo. Esc larga-o." : "Arrasta um retângulo. Pode ter coisas montadas. Esc para sair.",
                    MarkTool.Faixa => "Arrasta a direito, de um canto a outro das células. Esc para sair.",
                    MarkTool.Apagar => "Clica numa faixa, seta, símbolo ou placa de pé. As zonas apagam-se em Máquinas, em \"Zonas\". Esc para sair.",
                    _ => "Clica para colocar. R roda. Esc para sair."
                },
                BuildMode.Route => game.build.RouteErase ? "Arrasta por cima do que queres apagar do trajeto. Esc para sair." : "Arrasta no chão por onde ela deve andar: passa à frente das estantes, das entradas ou do portão. Esc para sair.",
                BuildMode.Put when game.build.HoverText != "" => game.build.HoverText,
                BuildMode.Put => "Clica no sítio novo. R roda. As células têm de estar todas livres. Esc larga-a.",
                BuildMode.Power => game.build.ZoneReady ? "Escolhe se a zona fica ligada ou desligada. Arrasta outra vez para a mudar. Esc larga-a." : "Arrasta por cima do que queres desligar ou voltar a ligar. Esc para sair.",
                BuildMode.Space when game.build.ZoneReady => "Enter confirma. Arrasta outra vez para mudar a área. Esc larga-a.",
                BuildMode.Space => game.build.SpaceBack ? "Arrasta por cima do que queres tirar. Tem de estar vazio. Esc para sair." : game.build.SpaceStore ? "Arrasta a área nova, encostada às estantes, para a esquerda ou para o fundo. WASD move a câmara. Esc para sair." : "Arrasta a área nova, encostada à fábrica. WASD move a câmara. Esc para sair.",
                BuildMode.Delete => "Clica numa máquina ou arrasta por cima dos tapetes. Devolve o dinheiro. Esc para sair.",
                _ when opened == Window.None && game.build.Selected.Count > 0 => "Shift e arrastar ou clicar junta mais coisas. Delete apaga. Esc larga.",
                _ => opened == Window.None ? game.build.HoverText : ""
            };
            string short_ = game.build.Price > 0 ? game.Tight(game.build.Price) : null;
            if (short_ != null) say = "Atenção: se comprares, pode faltar dinheiro. " + short_;
            hint.EnableInClassList("careful", short_ != null);
            hint.text = say;
            hint.style.display = say != "" ? DisplayStyle.Flex : DisplayStyle.None;
            if (speedShown != game.simSpeed) RefreshSpeed();
            TickFloor();
            TickSpace();
            TickPower();
            TickStore();
            TickStoreView();
            TickMark();
            TickRoute();
            TickFps();
            orderMesh.transform.localRotation = Quaternion.Euler(0, Time.unscaledTime * 32, 0);
            if (toastLeft > 0 && (toastLeft -= Time.unscaledDeltaTime) <= 0) toast.style.display = DisplayStyle.None;
            TickCard();
            if (Time.unscaledTime < liveAt) return;
            liveAt = Time.unscaledTime + 0.25f;
            TickWindow();
            if (MenuOpen) saveText.text = game.SaveStatus;
            foreach (var a in cardLive) a();
            foreach (var a in optionLive) a();
        }
    }
}
