using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Atalhos para criar interface por código.</summary>
    public static class Ui
    {
        public static VisualElement Box(params string[] classes)
        {
            var e = new VisualElement();
            foreach (var c in classes) e.AddToClassList(c);
            // Só os painéis e as pegas apanham o rato; o resto deixa passar para o jogo.
            if (Array.IndexOf(classes, "panel") < 0 && Array.IndexOf(classes, "handle") < 0 && Array.IndexOf(classes, "step") < 0) e.pickingMode = PickingMode.Ignore;
            return e;
        }

        public static Label Text(string text, params string[] classes)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            foreach (var c in classes) l.AddToClassList(c);
            return l;
        }

        public static Button Button(string text, Action onClick, params string[] classes)
        {
            var b = new Button(onClick) { text = text, focusable = false };
            foreach (var c in classes) b.AddToClassList(c);
            return b;
        }
    }

    /// <summary>Interface da fábrica: dinheiro, encomenda, matéria-prima e barra de construção.</summary>
    public sealed class Hud
    {
        readonly Game game;
        readonly VisualElement root, factoryUi, bar, rawRow, speedRow, help, menu;
        ScrollView barScroll;
        readonly Label money, count, hint, toast;
        readonly Label orderTitle, orderHint, orderCount, orderPrice, project;
        readonly VisualElement orderFill;
        readonly Button beltButton, deleteButton;
        readonly IntegerField width, length;
        float toastLeft;

        // Encomenda em 3D
        readonly Camera orderCam;
        readonly MeshFilter orderMesh;
        readonly MeshRenderer orderRenderer;

        public Hud(Game game, VisualElement root)
        {
            this.game = game;
            this.root = root;
            root.pickingMode = PickingMode.Ignore;
            root.AddToClassList("root");

            factoryUi = Ui.Box("layer");
            root.Add(factoryUi);

            var top = Ui.Box("panel", "money-card");
            money = Ui.Text("", "money");
            count = Ui.Text("", "muted");
            top.Add(money);
            top.Add(count);
            speedRow = Ui.Box("row", "segment");
            foreach (int s in new[] { 1, 2, 4 })
            {
                int v = s;
                speedRow.Add(Ui.Button(s + "x", () => { game.simSpeed = v; RefreshSpeed(); }, "small"));
            }
            top.Add(speedRow);
            var open = Ui.Button("Menu", () => ShowMenu(!MenuOpen), "small");
            open.name = "menu-open";
            top.Add(open);
            factoryUi.Add(top);

            var rawCard = Ui.Box("panel", "raw-card");
            rawCard.Add(Ui.Text("Matéria-prima", "section"));
            rawRow = Ui.Box("column");
            rawCard.Add(rawRow);
            factoryUi.Add(rawCard);

            var order = Ui.Box("panel", "order-card");
            var preview = Ui.Box("order-preview");
            var rt = new RenderTexture(500, 380, 24) { antiAliasing = 4 };
            preview.style.backgroundImage = Background.FromRenderTexture(rt);
            order.Add(preview);
            orderTitle = Ui.Text("", "title");
            orderHint = Ui.Text("", "muted", "wrap");
            order.Add(orderTitle);
            order.Add(orderHint);
            var line = Ui.Box("row", "between");
            orderCount = Ui.Text("", "value");
            orderPrice = Ui.Text("", "price");
            line.Add(orderCount);
            line.Add(orderPrice);
            order.Add(line);
            var track = Ui.Box("track");
            orderFill = Ui.Box("fill");
            track.Add(orderFill);
            order.Add(track);
            project = Ui.Text("", "muted", "wrap", "project");
            order.Add(project);
            order.Add(Ui.Button("Outra encomenda", () => game.orders.Skip(), "small"));
            root.Add(order);

            var bottom = Ui.Box("bottom");
            hint = Ui.Text("", "hint");
            bottom.Add(hint);
            var barPanel = Ui.Box("panel", "bar");
            beltButton = Ui.Button("", () => Toggle(BuildMode.Belt), "card");
            beltButton.name = "mode-belt";
            beltButton.Add(Ui.Text("Tapete", "card-name"));
            beltButton.Add(Ui.Text(Belt.Price + " € por célula", "muted"));
            barPanel.Add(beltButton);
            deleteButton = Ui.Button("", () => Toggle(BuildMode.Delete), "card");
            deleteButton.name = "mode-delete";
            deleteButton.Add(Ui.Text("Apagar", "card-name"));
            deleteButton.Add(Ui.Text("Devolve o dinheiro", "muted"));
            barPanel.Add(deleteButton);
            barPanel.Add(Ui.Box("divider"));
            barScroll = new ScrollView(ScrollViewMode.Horizontal);
            barScroll.AddToClassList("machines");
            bar = barScroll.contentContainer;
            barPanel.Add(barScroll);
            var draw = Ui.Button("", () => game.OpenWorkshop(null), "card", "primary");
            draw.name = "open-workshop";
            draw.Add(Ui.Text("Desenhar máquina", "card-name"));
            draw.Add(Ui.Text("Abre a Oficina", "card-sub"));
            barPanel.Add(draw);
            bottom.Add(barPanel);
            factoryUi.Add(bottom);

            help = Ui.Box("panel", "help");
            help.Add(Ui.Text("Como montar a primeira linha", "title"));
            string[] steps =
            {
                "Vê a peça pedida, à direita.",
                "Abre a Oficina em \"Desenhar máquina\", junta uma Lâmina e acerta o corte.",
                "Guarda e coloca a máquina no chão. A tecla R roda-a.",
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
            menu.Add(Ui.Text("Menu", "title"));
            menu.Add(Ui.Text("Tamanho do armazém", "section"));
            width = SizeField(menu, "Largura", "size-width");
            length = SizeField(menu, "Comprimento", "size-length");
            menu.Add(Ui.Text("Em células. Uma máquina ocupa 2 por 1.", "muted", "wrap"));
            var buttons = Ui.Box("row", "actions");
            buttons.Add(Ui.Button("Fechar", () => ShowMenu(false)));
            buttons.Add(Ui.Box("grow"));
            var apply = Ui.Button("Aplicar", ApplySize, "primary");
            apply.name = "size-apply";
            buttons.Add(apply);
            menu.Add(buttons);
            factoryUi.Add(menu);
            ShowMenu(false);

            toast = Ui.Text("", "toast");
            toast.style.display = DisplayStyle.None;
            root.Add(toast);

            // Estúdio da miniatura da encomenda, longe de tudo.
            var studio = new GameObject("Miniatura da encomenda").transform;
            studio.position = new Vector3(0, -300, 0);
            var part = new GameObject("Encomenda");
            part.transform.SetParent(studio, false);
            orderMesh = part.AddComponent<MeshFilter>();
            orderRenderer = part.AddComponent<MeshRenderer>();
            orderCam = new GameObject("Câmara").AddComponent<Camera>();
            orderCam.transform.SetParent(studio, false);
            orderCam.transform.localPosition = new Vector3(0, 1.9f, -3.2f);
            orderCam.transform.LookAt(studio.position);
            orderCam.fieldOfView = 31;
            orderCam.farClipPlane = 10;
            orderCam.clearFlags = CameraClearFlags.SolidColor;
            orderCam.backgroundColor = Pal.Get(Pal.Navy);
            orderCam.targetTexture = rt;
            orderCam.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;

            game.orders.Changed += RefreshOrder;
            game.library.Changed += RefreshBar;
            game.build.ModeChanged += RefreshBar;
            RefreshOrder();
            RefreshBar();
            RefreshRaw();
            RefreshSpeed();
        }

        void Toggle(BuildMode m) => game.build.SetMode(game.build.Mode == m ? BuildMode.Select : m);
        public void ShowHelp(bool on) => help.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        public bool MenuOpen { get; private set; }
        public void ShowMenu(bool on)
        {
            MenuOpen = on;
            menu.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (Typing) Focused.Blur();
            if (!on) return;
            ShowSize();
            ShowHelp(false);
            game.build.SetMode(BuildMode.Select);
        }
        public void SetWorkshop(bool on) => factoryUi.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;

        VisualElement Focused => root.panel?.focusController?.focusedElement as VisualElement;

        public bool Typing
        {
            get
            {
                for (var e = Focused; e != null; e = e.parent) if (e is TextField || e is IntegerField) return true;
                return false;
            }
        }

        IntegerField SizeField(VisualElement card, string label, string name)
        {
            var row = Ui.Box("row", "between", "size-row");
            row.Add(Ui.Text(label));
            var f = new IntegerField { name = name, maxLength = 3 };
            f.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) ApplySize(); }, TrickleDown.TrickleDown);
            row.Add(f);
            card.Add(row);
            return f;
        }

        void ApplySize()
        {
            // Se o tamanho não servir, o menu fica aberto para o corrigir.
            if (game.ResizeWarehouse(width.value, length.value)) ShowMenu(false); else ShowSize();
        }

        void ShowSize()
        {
            width.SetValueWithoutNotify(FactoryGrid.Width);
            length.SetValueWithoutNotify(FactoryGrid.Height);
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
            orderHint.text = o.hint + (o.target.substance != Substance.Madeira ? $" Material: {o.target.substance.ToString().ToLower()}." : "") + (o.paint >= 0 ? $" Cor: {FaceTag.PaintNames[o.paint].ToLower()}." : "");
            orderCount.text = $"{o.delivered} de {o.quantity}";
            orderPrice.text = $"{o.price} € cada";
            orderFill.style.width = Length.Percent(100f * o.delivered / o.quantity);
            project.style.display = o.project != null ? DisplayStyle.Flex : DisplayStyle.None;
            project.text = "Na estante: " + string.Join(", ", game.orders.projectParts.ConvertAll(x => $"{x.part.ToLower()} {x.delivered}/{x.quantity}")) + ".";
            orderMesh.sharedMesh = o.target.Mesh;
            // As peças pequenas aparecem aumentadas, para se perceber a forma.
            var z = o.target.size;
            orderMesh.transform.localScale = Vector3.one * Mathf.Clamp(0.95f / Mathf.Max(z.x, Mathf.Max(z.y, z.z)), 1, 2.4f);
            orderRenderer.sharedMaterials = Mats.ForShape(o.target);
        }

        RawForm lastForm;

        public void RefreshRaw()
        {
            rawRow.Clear();
            var now = game.forklift.Wanted;
            if (now.substance != Substance.Areia) lastForm = now.form;
            var materials = Ui.Box("row", "segment", "tight");
            foreach (var m in new[] { Substance.Madeira, Substance.Ferro, Substance.Areia })
            {
                var mm = m;
                var b = Ui.Button(m.ToString(), () => game.SetRaw(mm == Substance.Areia ? RawKind.Sand : new RawKind(lastForm, mm)), "small");
                b.name = "raw-" + m;
                b.EnableInClassList("on", now.substance == m);
                materials.Add(b);
            }
            rawRow.Add(materials);
            if (now.substance == Substance.Areia)
            {
                rawRow.Add(Ui.Text("Chega em caixas. Com um forno na linha, sai vidro com a forma que desenhares.", "muted", "wrap"));
                return;
            }
            foreach (RawForm f in Enum.GetValues(typeof(RawForm)))
            {
                var ff = f;
                var b = Ui.Button(f.ToString(), () => game.SetRaw(new RawKind(ff, game.forklift.Wanted.substance)), "small");
                b.name = "raw-" + f;
                b.EnableInClassList("on", now.form == f);
                rawRow.Add(b);
            }
        }

        void RefreshSpeed()
        {
            int[] v = { 1, 2, 4 };
            for (int i = 0; i < 3; i++) speedRow[i].EnableInClassList("on", game.simSpeed == v[i]);
        }

        void RefreshBar()
        {
            beltButton.EnableInClassList("on", game.build.Mode == BuildMode.Belt);
            deleteButton.EnableInClassList("on", game.build.Mode == BuildMode.Delete);
            bar.Clear();
            foreach (var bp in game.library.items)
            {
                var b = bp;
                var card = Ui.Button("", () => game.build.SetMode(BuildMode.Machine, b), "card", "machine");
                card.EnableInClassList("on", game.build.Placing == bp);
                var head = Ui.Box("row");
                var chip = Ui.Box("chip");
                chip.style.backgroundColor = Pal.Get(Pal.MachineColors[Mathf.Clamp(bp.color, 0, Pal.MachineColors.Length - 1)]);
                head.Add(chip);
                head.Add(Ui.Text(bp.name, "card-name"));
                card.Add(head);
                var foot = Ui.Box("row", "between");
                foot.Add(Ui.Text(bp.Cost + " €", "muted"));
                var edit = Ui.Button("Editar", () => game.OpenWorkshop(b), "mini");
                edit.RegisterCallback<ClickEvent>(e => e.StopPropagation());
                foot.Add(edit);
                card.Add(foot);
                bar.Add(card);
                // A máquina escolhida, ou acabada de guardar, fica sempre à vista.
                if (game.build.Placing == bp) barScroll.schedule.Execute(() => { if (card.panel != null) barScroll.ScrollTo(card); }).StartingIn(80);
            }
        }

        public void Tick()
        {
            if (Typing && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ShowMenu(false);
            // Clicar no chão larga o campo de texto, para as teclas voltarem a mexer a câmara.
            if (Typing && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && !PointerOverUi()) Focused.Blur();
            money.text = game.Money.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("pt-PT")) + " €";
            count.text = $"{game.Delivered} certas, {game.Wrong} erradas";
            hint.text = game.build.Mode switch
            {
                BuildMode.Belt => "Arrasta para desenhar o tapete. Se começares em cima de outro, divide-o. Esc para sair.",
                BuildMode.Machine when game.build.Placing.IsAssembler => "Clica para colocar. R roda. A peça 1 entra na célula da frente. A peça 2 entra na do braço, por trás ou pelo lado.",
                BuildMode.Machine => "Clica para colocar. R roda. Verde é a entrada, laranja a saída. Esc para sair.",
                BuildMode.Delete => "Clica numa máquina ou arrasta por cima dos tapetes. Esc para sair.",
                _ => game.build.HoverText != "" ? game.build.HoverText : "WASD move a câmara, o botão direito roda-a, a roda do rato aproxima."
            };
            orderMesh.transform.localRotation = Quaternion.Euler(0, Time.unscaledTime * 32, 0);
            if (toastLeft > 0 && (toastLeft -= Time.unscaledDeltaTime) <= 0) toast.style.display = DisplayStyle.None;
        }
    }
}
