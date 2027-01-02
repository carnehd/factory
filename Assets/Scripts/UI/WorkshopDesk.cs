using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using H = Factory.Hud;
using Pos = UnityEngine.UIElements.Position;

namespace Factory
{
    /// <summary>Um botão da Oficina: escolhido fica amarelo. As cores vão com ele, e não na folha de estilos.</summary>
    internal sealed class Knob : Button
    {
        public Color back = H.Inset, over = H.Slab, lit = H.Gold, ink = H.Words, litInk = H.Panel;
        public VisualElement mark;
        public Label label;
        bool on, hover;

        public Knob(Action click, float radius) : base(click)
        {
            (text, focusable) = ("", false);
            H.Round(this, radius);
            H.Border(this, 0, Color.clear);
            style.marginLeft = style.marginRight = style.marginTop = style.marginBottom = 0;
            style.paddingLeft = style.paddingRight = style.paddingTop = style.paddingBottom = 0;
            (style.flexDirection, style.alignItems, style.justifyContent, style.flexShrink) = (FlexDirection.Row, Align.Center, Justify.Center, 0);
            style.unityFontStyleAndWeight = FontStyle.Normal;
            RegisterCallback<PointerEnterEvent>(_ => { hover = true; Paint(); });
            RegisterCallback<PointerLeaveEvent>(_ => { hover = false; Paint(); });
            Paint();
        }

        public bool On { get => on; set { on = value; EnableInClassList("on", value); Paint(); } }
        public Knob Paint()
        {
            style.backgroundColor = on ? lit : hover ? over : back;
            style.color = on ? litInk : ink;
            return this;
        }
        /// <summary>Agora não se pode usar: fica apagado no sítio dele.</summary>
        public Knob Works(bool can) { SetEnabled(can); style.opacity = can ? 1 : 0.35f; return this; }
        /// <summary>Na linha principal do painel: grande e só com o nome, a não ser que o desenho seja o próprio valor, como uma cor.</summary>
        public void Big(bool tight)
        {
            (style.height, style.paddingLeft, style.paddingRight) = (Workshop.D(87), Workshop.D(tight ? 14 : 24), Workshop.D(tight ? 14 : 24));
            if (mark is Icon && label != null) mark.style.display = DisplayStyle.None;
            foreach (var l in this.Query<Label>().ToList()) l.style.fontSize = Workshop.F(tight ? 32 : 36);
        }
        /// <summary>No ecrã de desenho: o ícone por cima do nome.</summary>
        public void Boxy(float tall)
        {
            (style.height, style.paddingLeft, style.paddingRight, style.flexDirection) = (tall, 0, 0, tall > Workshop.D(60) ? FlexDirection.Column : FlexDirection.Row);
            if (mark != null) mark.style.marginRight = 0;
            if (mark != null && tall <= Workshop.D(60)) mark.style.display = DisplayStyle.None;
            foreach (var l in this.Query<Label>().ToList()) l.style.fontSize = Workshop.F(22);
        }
    }

    /// <summary>Um número com − e + aos lados. O valor também se arrasta, muda com a roda ou escreve-se.</summary>
    internal sealed class Dial : VisualElement
    {
        public Label label, value;
        public VisualElement box, fill;
        public Knob less, more;
        public float text = Workshop.F(26);
        /// <summary>Os limites, o passo e o próprio número: as pegas em cima da máquina mexem nele por aqui. Num valor que só se lê, put é null.</summary>
        public float min, max, step;
        public Func<float> get;
        public Action<float> put;

        public void Big(bool tight)
        {
            style.marginLeft = Workshop.D(tight ? 8 : 17);
            label.style.fontSize = Workshop.F(tight ? 32 : 36);
            text = Workshop.D(41);
            value.style.fontSize = text;
            (box.style.height, box.style.minWidth) = (Workshop.D(87), Workshop.D(124));
            foreach (var b in new[] { less, more }) if (b != null) { b.style.width = b.style.height = Workshop.D(87); b.mark.style.width = b.mark.style.height = Workshop.D(36); }
        }
        /// <summary>Numa lista: o nome encostado à esquerda e o resto à direita.</summary>
        public void Listed()
        {
            (style.marginLeft, style.marginRight, style.width) = (0, 0, Length.Percent(100));
            label.style.flexGrow = 1;
            // O valor não empurra os botões quando ganha um algarismo.
            box.style.minWidth = Workshop.D(134);
        }
        /// <summary>Nas áreas da Oficina: a altura dos botões e, em coluna, o valor encostado à direita.</summary>
        public void Trim(float tall, bool column)
        {
            style.marginRight = 0;
            (box.style.height, box.style.minWidth) = (tall, Workshop.D(134));
            foreach (var b in new[] { less, more }) if (b != null) b.style.width = b.style.height = tall;
            // Um valor que só se lê fica alinhado com os que têm − e +.
            if (column && less == null) box.style.marginRight = tall;
            if (column) label.style.flexGrow = 1;
        }
        public void Boxy(float tall)
        {
            Clear();
            style.flexDirection = FlexDirection.Column;
            style.marginLeft = 0;
            box.style.flexDirection = FlexDirection.Column;
            (box.style.height, box.style.width, box.style.minWidth) = (tall, Length.Percent(100), 0);
            (label.style.fontSize, label.style.marginRight, label.style.marginBottom) = (Workshop.F(21), 0, 1);
            text = Workshop.F(31);
            value.style.fontSize = text;
            box.Insert(0, label);
            if (fill != null) { fill.style.display = DisplayStyle.Flex; box.style.backgroundColor = H.Inset; }
            Add(box);
        }
    }

    /// <summary>
    /// A mesa da Oficina, pelo desenho do Tiago em Conceitos/ux/doc/oficina.html: a barra de baixo com a matéria-prima, os passos, Testar e Guardar;
    /// por cima dela um só painel, do que estiver escolhido; o nome em cima à esquerda e o resultado em cima à direita.
    /// </summary>
    public sealed partial class Workshop
    {
        // O desenho está feito num ecrã de 1920 por 1080, e o jogo mede-se em 1600 por 900.
        internal static float D(float drawn) => H.D(drawn);
        internal static float F(float drawn) => H.F(drawn);
        static readonly Color Chosen = new Color32(0x3C, 0x37, 0x2A, 255), Good = new Color32(0x6E, 0xCF, 0x85, 255), Bad = new Color32(0xFF, 0x84, 0x74, 255), Under = new Color32(0x24, 0x28, 0x2D, 255), Rule = new Color32(0x3A, 0x3E, 0x44, 255);
        static readonly float BarHigh = D(246), SheetUp = D(277), StepsAt = Side + D(297);
        const float Side = 12;
        /// <summary>Os passos vão até aos botões da direita.</summary>
        float StepsWide => (ui.layout.width > 0 ? ui.layout.width : 1600) - StepsAt - D(720);

        /// <summary>O painel que está aberto por cima da barra.</summary>
        enum Sheet { None, Options, Stuff, Other, Pick, Add, Rates, Ask }
        VisualElement sheet, pointer, shots, line, fly, numbers, deed;
        /// <summary>A lista das áreas começa por baixo do nome da máquina.</summary>
        static readonly float ListTop = Side + D(102) + 6;
        Label timeSays, priceSays;
        Icon matchMark;
        /// <summary>Juntar está aberto; o painel fechou-se com um segundo clique; vê-se a lista das outras máquinas; e as contas do resultado.</summary>
        bool adding, folded, other, showFacts;

        Sheet Open_ => Testing ? Sheet.Rates : asking ? Sheet.Ask : adding ? Sheet.Add
            : Draft.IsAssembler && pick > 0 ? other ? Sheet.Other : Sheet.Pick
            : folded ? Sheet.None
            : Selected < 0 || Selected >= Draft.steps.Count ? other && !Draft.IsFurnace && !Draft.IsPlastic ? Sheet.Other : Sheet.Stuff : Sheet.Options;

        static VisualElement Pane(string name, Color back, float radius)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Position };
            e.style.backgroundColor = back;
            H.Round(e, radius);
            return e;
        }

        static VisualElement Row(string name = null)
        {
            var r = Ui.Box();
            r.name = name;
            (r.style.flexDirection, r.style.alignItems, r.style.flexShrink) = (FlexDirection.Row, Align.Center, 0);
            return r;
        }

        static Knob Btn(string name, string icon, string text, Action click, float tall, float side, float font, float mark = 0)
        {
            var b = new Knob(click, D(9)) { name = name };
            (b.style.height, b.style.paddingLeft, b.style.paddingRight) = (tall, side, side);
            if (icon != null) b.Add(b.mark = H.Mark(icon, mark > 0 ? mark : font, text != null ? D(12) : 0));
            if (text != null) b.Add(b.label = H.Say(text, font));
            return b;
        }

        // ---------- Montar a página ----------

        public void BuildUi(VisualElement root)
        {
            ui = Ui.Narrow(Ui.Box("workshop", "dk"));
            ui.style.display = DisplayStyle.None;
            ui.style.color = H.Words;
            root.Insert(0, ui);
            BuildSketch(root);

            BuildDims();
            handles = Ui.Box("handles");
            BuildPulls();
            handles.Add(moveHandle = Handle("move", "move", "Mover", DragMove));
            handles.Add(aimHandle = Handle("aim", "rot", "Inclinar", DragAim));
            handles.Add(says = Ui.Text("", "ws-says"));
            says.style.display = DisplayStyle.None;
            says.style.backgroundColor = H.Panel;
            ui.Add(handles);
            BuildPairUi();

            // As opções nascem aqui e só depois se repartem pelo painel.
            (optLeft, optMachine, optMiddle, optRight) = (new VisualElement(), new VisualElement(), new VisualElement(), new VisualElement());
            ui.Add(drawing = Pane("ws-drawing", H.Panel, D(10)));
            H.Place(drawing, Side, 120);
            drawing.AddToClassList("ws-drawing");
            drawing.style.right = StyleKeyword.Auto;
            foreach (var set in new Action<float>[] { v => drawing.style.paddingLeft = v, v => drawing.style.paddingRight = v, v => drawing.style.paddingTop = v, v => drawing.style.paddingBottom = v }) set(9);

            BuildResult();
            BuildWanted();
            BuildMarks();

            ui.Add(bar = Pane("ws-bar", H.Panel, 0));
            H.Place(bar, 0, null, 0, 0, null, BarHigh);
            film = new VisualElement { name = "ws-film-row" };
            filmBox = new VisualElement { name = "ws-film", pickingMode = PickingMode.Position };
            H.Place(filmBox, StepsAt, D(21), null, D(21));
            filmBox.style.right = D(720);
            // Na caixa e não na lista: a lista larga o rato assim que se levanta o botão.
            filmBox.RegisterCallback<PointerDownEvent>(GrabFrame);
            filmBox.RegisterCallback<PointerMoveEvent>(DragFrame);
            filmBox.RegisterCallback<PointerUpEvent>(DropFrame);
            // Se o rato se perder a meio, tudo volta ao sítio.
            filmBox.RegisterCallback<PointerCaptureOutEvent>(_ => { if (grabbed < -1) return; grabbed = -2; if (held != null) BuildBar(); });
            H.Place(film, 0, 0, 0, 0);
            filmBox.Add(film);

            ui.Add(pointer = Ui.Box());
            pointer.style.bottom = BarHigh + D(6);
            pointer.style.position = Pos.Absolute;
            (pointer.style.width, pointer.style.height) = (D(48), D(25));
            pointer.generateVisualContent += c =>
            {
                var g = c.painter2D;
                g.fillColor = H.Gold;
                g.BeginPath();
                g.MoveTo(Vector2.zero);
                g.LineTo(new Vector2(D(48), 0));
                g.LineTo(new Vector2(D(24), D(24)));
                g.ClosePath();
                g.Fill();
            };
            ui.Add(sheet = Pane("ws-sheet", H.Panel, D(14)));
            ui.Add(fly = Pane("ws-fly", H.Panel, D(10)));
            fly.style.minWidth = 140;
            Pad(fly, 7);
            ui.Add(numbers = Pane("ws-numbers", H.Panel, D(10)));
            H.Place(numbers, null, null, Side, BarHigh + 8, NumbersWide);
            Pad(numbers, 7);
            ui.Add(deed = Pane("ws-own", H.Panel, D(10)));
            H.Place(deed, Side, null, null, BarHigh + 3);
            deed.style.flexDirection = FlexDirection.Row;
            deed.RegisterCallback<GeometryChangedEvent>(e => { if (Mathf.Abs(e.oldRect.width - e.newRect.width) > 1.5f) PlaceOwn(ownAt); });
            Pad(deed, 4);
            // O quadro onde se desenha a forma fica por baixo da lista.
            sheet.RegisterCallback<GeometryChangedEvent>(_ => { if (Open_ == Sheet.Options) drawing.style.top = sheet.layout.yMax + 8; });
            ui.Add(head = Row("ws-head"));
            H.Place(head, Side, Side);
            ui.Add(popBox = Pane("ws-pop", H.Panel, D(10)));
            H.Place(popBox, null, Side + D(102) + 8);
            (popBox.style.flexDirection, popBox.style.alignItems) = (FlexDirection.Row, Align.Center);
            popBox.style.paddingLeft = popBox.style.paddingRight = popBox.style.paddingTop = popBox.style.paddingBottom = 5;
            ui.RegisterCallback<GeometryChangedEvent>(e =>
            {
                sheet.style.maxWidth = ui.layout.width - 2 * Side;
                if (IsOpen && Mathf.Abs(e.newRect.width - e.oldRect.width) > 1) ui.schedule.Execute(() => { if (IsOpen && !Sketching) BuildPanels(); });
            });
        }

        void BuildPanels()
        {
            stale = false;
            BuildHead();
            BuildStrip();
            BuildBar();
        }

        // ---------- Em cima à esquerda: nome, voltar atrás e o resto da máquina ----------

        void BuildHead()
        {
            head.Clear();
            head.style.display = Testing ? DisplayStyle.None : DisplayStyle.Flex;
            VisualElement Group(float side)
            {
                var g = Pane(null, H.Panel, D(10));
                (g.style.height, g.style.flexDirection, g.style.alignItems, g.style.paddingLeft, g.style.paddingRight, g.style.marginRight) = (D(102), FlexDirection.Row, Align.Center, side, side, D(20));
                head.Add(g);
                return g;
            }
            Knob Small(VisualElement to, string id, string icon, string say, Action click, bool can = true, float size = 0)
            {
                var b = Btn(id, icon, null, click, D(66), 0, 0, size > 0 ? size : D(38));
                (b.style.width, b.back) = (D(62), Color.clear);
                b.tooltip = say;
                to.Add(b.Works(can).Paint());
                return b;
            }
            var box = Group(D(12));
            Small(box, "ws-exit", "x", "Sair. O que ainda não guardaste perde-se", () => game.CloseWorkshop(null));
            var (title, edition) = Edition.Split(Draft.name);
            edition = Mathf.Max(1, edition);
            nameField = new TextField { maxLength = 28, value = title, name = "ws-name" };
            nameField.AddToClassList("name");
            nameField.style.marginLeft = D(8);
            var typed = nameField.Q(className: "unity-text-field__input");
            typed.style.fontSize = F(40);
            typed.style.unityFontStyleAndWeight = FontStyle.Normal;
            typed.style.color = H.Words;
            void Fit()
            {
                if (typed.panel == null) return;
                var letters = nameField.Q<TextElement>(className: "unity-text-element--inner-input-field-component") ?? nameField.Q<TextElement>();
                nameField.style.width = Mathf.Clamp(letters.MeasureTextSize(nameField.value, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x + 22, 70, 260);
            }
            nameField.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            Knob version = null;
            void Number(int n)
            {
                edition = Mathf.Clamp(n, 1, Edition.Last);
                Draft.name = Edition.Join(nameField.value, edition);
                version.text = "v" + edition;
            }
            version = Btn("ws-version", null, null, () => Number(edition + 1), D(54), D(12), 0);
            version.text = "v" + edition;
            version.style.fontSize = F(30);
            (version.style.minWidth, version.style.marginLeft, version.style.marginRight) = (D(54), D(8), D(10));
            version.tooltip = "Versão desta máquina: clica para subir, botão direito para descer";
            version.style.display = Draft.IsBooth ? DisplayStyle.None : DisplayStyle.Flex;
            version.RegisterCallback<PointerDownEvent>(e => { if (e.button == 1) Number(edition - 1); });
            nameField.tooltip = "Nome da máquina: clica e escreve";
            // Quem escrever a versão no fim do nome também a muda.
            nameField.RegisterValueChangedCallback(e =>
            {
                var (words, n) = Edition.Split(e.newValue);
                if (n > 0) { edition = n; Draft.name = Edition.Join(words, n); version.text = "v" + n; }
                else Number(edition);
                Fit();
            });
            nameField.RegisterCallback<FocusOutEvent>(e => { nameField.SetValueWithoutNotify(Edition.Split(nameField.value).name); Fit(); });
            nameField.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter) nameField.Blur(); }, TrickleDown.TrickleDown);
            nameField.SetEnabled(!Draft.IsBooth);
            box.Add(nameField);
            box.Add(version);

            bool any = Draft.steps.Count > 0;
            var back = Group(D(12));
            Small(back, "ws-undo", "undo", "Voltar atrás (Ctrl+Z)", () => Back(undo, redo), undo.Count > 0);
            Small(back, "ws-redo", "redo", "Refazer (Ctrl+Y)", () => Back(redo, undo), redo.Count > 0);
            // Escreve-se por extenso, para não se confundir com o voltar atrás.
            var reset = Btn("ws-reset", "reset", "Repor", Reset, D(66), D(14), D(30), D(34));
            (reset.back, reset.tooltip) = (Color.clear, "Tirar todas as alterações: a máquina fica como estava quando a abriste ou guardaste");
            back.Add(reset.Works(Dirty).Paint());
            nameField.RegisterValueChangedCallback(_ => reset.Works(Dirty).Paint());
            version.RegisterCallback<PointerUpEvent>(_ => version.schedule.Execute(() => reset.Works(Dirty).Paint()), TrickleDown.TrickleDown);

            var rest = Group(D(12));
            Small(rest, "ws-keep", "save", "Guardar e continuar aqui (Ctrl+S)", PressKeep, any && !Draft.IsBooth, D(34));
            var colour = Small(rest, "ws-colour", "x", "Cor da máquina", () => { pop = pop == Pop.Colour ? Pop.None : Pop.Colour; BuildHead(); }, !Draft.IsBooth);
            colour.Clear();
            colour.Add(Dot(Pal.Get(Pal.MachineColors[Draft.color]), D(34)));
            Small(rest, "ws-copy", "copy", "Fazer outra máquina a partir desta, neste ou noutro material", PressCopy, any && !Draft.IsBooth, D(34));
            Small(rest, "ws-delete", "trash", IsNew ? "Tirar todos os passos" : "Apagar este desenho", PressDelete, any || !IsNew, D(34));

            popBox.Clear();
            popBox.style.display = pop == Pop.None || Testing ? DisplayStyle.None : DisplayStyle.Flex;
            if (pop == Pop.None) return;
            void Round(string id, string say, Color c, bool on, Action click)
            {
                var b = new Knob(click, D(22)) { name = id, tooltip = say };
                (b.style.width, b.style.height, b.style.marginRight, b.back, b.over, b.lit) = (D(44), D(44), 5, c, c, c);
                b.On = on;
                H.Border(b, 3, on ? Color.white : Color.clear);
                popBox.Add(b);
            }
            if (pop == Pop.Colour) for (int i = 0; i < Pal.MachineColors.Length; i++) { int c = i; Round("ws-colour-" + i, null, Pal.Get(Pal.MachineColors[i]), Draft.color == i, () => { pop = Pop.None; Do(() => Draft.color = c); }); }
            else
            {
                var say = H.Say("Copiar para", D(27), H.Faint);
                say.style.marginRight = 10;
                popBox.Add(say);
                foreach (var m in Materials) { var mm = m; Round("ws-copy-" + m, m.ToString(), ColourOf(m), material == m, () => Copy(mm)); }
            }
            // Por baixo do botão que a abriu.
            var over = pop == Pop.Colour ? colour : rest.Q("ws-copy");
            popBox.schedule.Execute(() => popBox.style.left = over.worldBound.xMin - ui.worldBound.xMin);
        }

        static VisualElement Dot(Color c, float size)
        {
            var d = Ui.Box("ws-ball");
            (d.style.width, d.style.height, d.style.flexShrink, d.style.backgroundColor) = (size, size, 0, c);
            d.style.marginLeft = d.style.marginRight = d.style.marginTop = d.style.marginBottom = 0;
            H.Round(d, size / 2);
            return d;
        }

        // ---------- Em cima à direita: o resultado ----------

        void BuildResult()
        {
            orderCard = Pane("ws-order", H.Panel, D(10));
            H.Place(orderCard, null, Side, Side, null, D(336));
            (orderCard.style.paddingLeft, orderCard.style.paddingRight, orderCard.style.paddingTop, orderCard.style.paddingBottom) = (D(20), D(20), D(14), D(14));
            orderCard.Add(shots = Row());
            shots.style.justifyContent = Justify.Center;
            var said = Row();
            (said.style.justifyContent, said.style.marginTop) = (Justify.Center, D(10));
            said.Add(matchMark = H.Mark("check", D(32), D(12)));
            said.Add(match = Ui.Text("", "match"));
            (match.style.fontSize, match.style.whiteSpace, match.style.marginLeft, match.style.marginRight, match.style.marginTop, match.style.marginBottom, match.style.flexShrink) = (F(36), WhiteSpace.Normal, 0, 0, 0, 0, 1);
            match.style.width = StyleKeyword.Auto;
            match.style.unityFontStyleAndWeight = FontStyle.Normal;
            match.style.unityTextAlign = TextAnchor.MiddleCenter;
            H.Place(match, 0, 0, 0, 0).style.position = Pos.Relative;
            orderCard.Add(said);
            // O quanto já é igual ao pedido, enquanto não serve.
            likeness = Row("ws-like");
            likeness.style.marginTop = D(10);
            var track = Ui.Box();
            (track.style.flexGrow, track.style.height, track.style.backgroundColor, track.style.overflow) = (1, D(14), H.Edge, Overflow.Hidden);
            H.Round(track, D(4));
            track.Add(orderFill = Ui.Box());
            H.Place(orderFill, 0, 0, null, 0);
            orderFill.style.backgroundColor = H.Gold;
            var limit = Ui.Box();
            H.Place(limit, null, 0, null, 0, 2);
            limit.style.left = Length.Percent(Order.MinSimilarity * 100);
            limit.style.backgroundColor = Color.white;
            track.Add(limit);
            likeness.Add(track);
            likeness.Add(share = Ui.Text("", "ws-share"));
            (share.style.fontSize, share.style.marginLeft, share.style.marginRight, share.style.marginTop, share.style.position, share.style.width) = (D(32), D(14), 0, 0, Pos.Relative, StyleKeyword.Auto);
            share.style.fontSize = F(32);
            share.style.unityFontStyleAndWeight = FontStyle.Normal;
            H.Place(share, 0, 0, 0, 0).style.position = Pos.Relative;
            orderCard.Add(likeness);
            orderCard.Add(notice = new VisualElement { name = "ws-notice" });
            notice.style.position = Pos.Relative;

            // O tempo e o preço da máquina; um clique mostra as outras contas.
            line = Pane("ws-line", Color.clear, D(8));
            (line.style.flexDirection, line.style.alignItems, line.style.height, line.style.marginTop, line.style.borderTopWidth, line.style.borderTopColor, line.style.paddingTop) = (FlexDirection.Row, Align.Center, D(70), D(14), 2, Rule, D(8));
            line.tooltip = "O tempo de cada peça e o preço da máquina. Clica para ver as outras contas";
            line.Add(H.Mark("time", D(34), D(10)));
            line.Q<Icon>().style.color = H.Faint;
            line.Add(timeSays = H.Say("", D(39)));
            timeSays.style.flexGrow = 1;
            line.Add(priceSays = H.Say("", D(39)));
            line.RegisterCallback<ClickEvent>(e => { e.StopPropagation(); showFacts = !showFacts; facts.style.display = showFacts ? DisplayStyle.Flex : DisplayStyle.None; });
            orderCard.Add(line);
            orderCard.Add(facts = new VisualElement { name = "ws-facts" });
            (facts.style.display, facts.style.fontSize) = (DisplayStyle.None, 17);
            ui.Add(orderCard);
        }
        VisualElement likeness;

        /// <summary>A peça que sai. Enquanto não serve, o pedido ao lado para se comparar.</summary>
        void ShowShots()
        {
            shots.Clear();
            var o = game.orders.Current;
            bool any = Draft.steps.Count > 0, both = !Serves && !Draft.IsBooth;
            void One(VisualElement pic, string name, float wide, float tall)
            {
                var c = Ui.Box();
                (c.style.width, c.style.height, c.style.alignItems) = (wide, tall + (name != null ? D(28) : 0), Align.Center);
                Pictured(pic, 0, 0, 0, name != null ? D(28) : 0);
                c.Add(pic);
                if (name != null) { var l = H.Say(name, D(25), H.Faint); H.Place(l, null, null, null, 0); c.Add(l); }
                shots.Add(c);
            }
            VisualElement Mine() => any ? game.hud.Thumbs.Picture("ws-final", "fim" + ShapeKey(Draft.steps.Count - 1) + "|" + Selected, t =>
            {
                if (IsOpen && chainOrJoint is PartShape s) Kit.Show("Peça", t, UnityEngine.Object.Instantiate(s.Mesh), Mats.ForShape(s));
            }, -32, 26, 0.86f) : Ui.Box();
            if (!any && !Draft.IsBooth) { One(game.hud.Thumbs.Part(o.title, o.target), null, D(280), D(180)); return; }
            if (!both) { One(Mine(), null, D(280), D(180)); return; }
            One(game.hud.Thumbs.Part(o.title, o.target), "Pedido", D(144), D(112));
            One(Mine(), "A tua", D(144), D(112));
        }
        PartShape chainOrJoint => Draft.IsAssembler ? joint?.main : Draft.steps.Count == 0 || chain.Count < Draft.steps.Count ? null : Product(chain[chain.Count - 1].result.main);

        /// <summary>Uma imagem que enche o espaço que lhe dão, sem se deformar.</summary>
        static VisualElement Pictured(VisualElement pic, float left, float top, float? right, float bottom)
        {
            pic.AddToClassList("piece-pic");
            H.Place(pic, left, top, right, bottom);
            pic.pickingMode = PickingMode.Ignore;
            return pic;
        }

        /// <summary>O que está mal no passo escolhido, por baixo do resultado.</summary>
        void ShowNotice()
        {
            string bad = Selected >= 0 && Selected < wrong.Count ? wrong[Selected] : null, say = bad ?? Farther() ?? ShortDrill() ?? hint;
            notice.Clear();
            notice.style.display = say == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (say == null) return;
            bool red = bad != null && !drawFirst;
            var l = H.Say(say, D(26), red ? Bad : H.Gold);
            (l.style.whiteSpace, l.style.unityTextAlign, l.style.marginTop, l.style.flexShrink) = (WhiteSpace.Normal, TextAnchor.MiddleCenter, D(10), 1);
            notice.Add(l);
            notice.EnableInClassList("bad", red);
        }

        void ShowMatch(string name, bool good, bool counts, float best)
        {
            match.text = name;
            match.style.color = good ? Good : Draft.steps.Count == 0 ? H.Faint : !counts && (name.StartsWith("Pede") || joint is { Ok: false }) ? Bad : H.Gold;
            matchMark.style.display = good ? DisplayStyle.Flex : DisplayStyle.None;
            matchMark.style.color = Good;
            share.text = counts ? Mathf.FloorToInt(best * 100) + "%" : "";
            likeness.style.display = counts && !Serves ? DisplayStyle.Flex : DisplayStyle.None;
            orderFill.style.width = Length.Percent(best * 100);
        }

        // ---------- A barra de baixo ----------

        /// <summary>O nome curto de um passo, no cartão dele.</summary>
        string StepName(ToolStep s) => Draft.IsGlass ? Draft.Nests ? "Jato" : "Broca" : s.Marks ? "Gravar" : s.type switch
        {
            ToolType.Rotador => "Rodar", ToolType.Lixa => "Lixar", ToolType.Tinta => "Pintar", ToolType.Molde => "Forno", ToolType.Junta => s.fixing.ToString(), _ => Tools.Name(s.type)
        };

        /// <summary>Um cartão da barra: a imagem, o nome por baixo e, se for um passo, o número e a ferramenta.</summary>
        Knob Card(string name, VisualElement pic, string text, bool on, bool wrong, Action click, float font, float foot)
        {
            var b = new Knob(click, D(10)) { name = name, lit = Chosen, litInk = H.Words };
            b.style.overflow = Overflow.Hidden;
            b.On = on;
            H.Border(b, on || wrong ? D(4) : 0, wrong ? H.Stop : H.Gold);
            float by = on || wrong ? D(4) : 0;
            if (pic != null) b.Add(Pictured(pic, D(10) - by, D(10) - by, D(10) - by, foot + font * 1.25f - by));
            var l = b.label = H.Cut(H.Say(text, font));
            H.Place(l, 2 - by, null, 2 - by, foot - by);
            l.style.unityTextAlign = TextAnchor.LowerCenter;
            b.Add(l);
            return b;
        }

        static Knob Tall(string name, string icon, string text, Action click, float left, float wide, float mark, float font)
        {
            var b = Btn(name, icon, text, click, D(204), 0, font, mark);
            b.style.flexDirection = FlexDirection.Column;
            (b.mark.style.marginRight, b.mark.style.marginBottom) = (0, D(22));
            H.Round(b, D(10));
            H.Place(b, left, D(21), null, null, wide);
            return b;
        }

        /// <summary>Onde fica cada passo: todos do mesmo tamanho e numa só fila, mais estreitos quando já não cabem.</summary>
        Rect Slot(int i, int steps)
        {
            int all = Mathf.Min(steps + 1, MachineBlueprint.MaxSteps);
            float gap = D(all > 8 ? 8 : 18), wide = Mathf.Min(D(219), (StepsWide - (all - 1) * gap) / all);
            return new Rect(i * (wide + gap), 0, wide, D(204));
        }

        static void PutSlot(VisualElement e, Rect r) => H.Place(e, r.x, r.y, null, null, r.width, r.height);

        void BuildBar()
        {
            bar.Clear();
            film.Clear();
            held = null;
            float all = ui.layout.width > 0 ? ui.layout.width : 1600;
            var open = Open_;
            bool any = Draft.steps.Count > 0;
            int n = Placed, count = Draft.steps.Count;
            void Chevron(float left)
            {
                var go = new Icon("right", D(34));
                go.style.color = H.Faint;
                H.Place(go, left, D(106));
                bar.Add(go);
            }
            VisualElement Seen(int i, string id) => game.hud.Thumbs.Picture(id, ShapeKey(i), t =>
            {
                // A imagem tira-se à peça que houver nessa altura: as de antes já foram deitadas fora.
                if (!IsOpen || i >= Draft.steps.Count || !(ShapeAt(i) is PartShape s)) return;
                Kit.Show("Peça", t, UnityEngine.Object.Instantiate(s.Mesh), Mats.ForShape(s));
            }, -32, 26, 0.86f);

            float at;
            if (Draft.IsAssembler)
            {
                float left = Side;
                for (int i = 0; i < 2; i++)
                {
                    int k = i + 1;
                    var c = Card("ws-pair-" + k, PairPicture(i), NameOf(PartAt(i)), pick == k, false, () => Pick(pick == k ? 0 : k), D(34), D(14));
                    c.tooltip = (k == 1 ? "Peça 1: fica parada" : "Peça 2: o braço põe-na") + ". Clica para escolher";
                    H.Place(c, left, D(21), null, null, D(219), D(204));
                    Corner(c, k.ToString(), null, D(33), D(14));
                    bar.Add(c);
                    left += D(219) + (i == 0 ? D(74) : 0);
                }
                var swap = Btn("ws-pair-swap", "swap", null, () => Do(() => { var p = Own(); (p[0], p[1]) = (p[1], p[0]); }), D(58), 0, 0, D(32));
                H.Place(swap, Side + D(227), D(94), null, null, D(58));
                swap.tooltip = "Trocar a 1 com a 2";
                bar.Add(swap);
                Chevron(left + D(28));
                at = left + D(84);
                var join = Card("ws-frame-0", Seen(0, "ws-1"), StepName(Draft.steps[0]), open == Sheet.Options, wrong.Count > 0 && wrong[0] != null, () => PressStep(0), D(38), D(14));
                if (wrong.Count > 0 && wrong[0] != null) join.AddToClassList("wrong");
                H.Place(join, at, D(21), null, null, D(219), D(204));
                Corner(join, null, H.ToolIcon(Draft.steps[0]), D(33), D(16));
                bar.Add(join);
                AcceptsLine(bar, at + D(240));
            }
            else
            {
                bool sand = Draft.IsFurnace;
                var mat = Card("ws-material", Draft.IsPlastic ? game.hud.Thumbs.Load(RawKind.Grain) : Seen(-1, "ws-0"), sand ? "Areia" : Draft.IsPlastic ? "Grão" : afterFrom != null ? afterFrom.name : material.ToString(), open is Sheet.Stuff or Sheet.Other, false, PressStuff, D(38), D(14));
                mat.tooltip = Draft.IsPlastic ? "Entra grão de plástico em sacos, e só se gasta o volume de cada peça" : sand ? "Entra areia, sai uma peça de vidro" : afterFrom != null ? RealPiece.Is(afterFrom) ? afterFrom.name == Comes ? "A peça que passa mesmo na fábrica" : RealPiece.Source(afterFrom) != null ? $"A peça que a máquina «{afterFrom.name}» faz" : "A forma que guardaste" : $"{(afterOut > 0 == afterFrom.Nests ? "A peça" : "O resto")} que sai de {afterFrom.name}" : "Material e forma que entra";
                H.Place(mat, Side, D(21), null, null, D(219), D(204));
                bar.Add(mat);
                Chevron(D(268));
                bool big = Slot(0, count).width > D(200);
                float font = D(big ? 38 : 29), foot = D(14);
                for (int i = 0; i < count; i++)
                {
                    int k = i;
                    var s = Draft.steps[i];
                    bool bad = i < wrong.Count && wrong[i] != null, chosen = i == Selected;
                    var f = Card("ws-frame-" + i, Seen(i, "ws-" + (i + 1)), StepName(s), chosen, bad && !(chosen && drawFirst), null, font, foot);
                    // O quadro não trata do clique: é a fila que sabe se foi um clique ou se se arrastou.
                    f.clickable = null;
                    f.userData = i;
                    f.EnableInClassList("wrong", bad);
                    f.EnableInClassList("on", chosen);
                    f.tooltip = $"{i + 1}. {Describe(s)}" + (count > 1 ? ". Arrasta para mudar a ordem" : "");
                    Corner(f, (i + 1).ToString(), H.ToolIcon(s), D(big ? 33 : 26), D(big ? 16 : 9));
                    PutSlot(f, Slot(i, count));
                    film.Add(f);
                }
                if (count < MachineBlueprint.MaxSteps)
                {
                    var slot = Slot(count, count);
                    var add = Btn("ws-add", "plus", "Juntar", () => { adding = !adding; BuildPanels(); }, slot.height, 0, font, D(46));
                    add.style.flexDirection = FlexDirection.Column;
                    (add.mark.style.marginRight, add.mark.style.marginBottom) = (0, D(30));
                    (add.back, add.over, add.ink) = (Color.clear, new Color32(0x2A, 0x27, 0x1E, 255), H.Gold);
                    add.On = adding;
                    add.tooltip = "Juntar uma ferramenta, ou começar outra máquina";
                    if (!adding) H.Dashed(add, H.Gold, big ? D(4) : D(3), D(10));
                    PutSlot(add, slot);
                    film.Add(add);
                }
                bar.Add(filmBox);
                bool full = count >= MachineBlueprint.MaxSteps;
                if (any)
                {
                    var says = H.Say($"{count}\nde {MachineBlueprint.MaxSteps}", D(30), full ? H.Gold : H.Faint);
                    says.name = "ws-count";
                    says.style.unityTextAlign = TextAnchor.MiddleCenter;
                    H.Place(says, StepsAt + Slot(full ? count - 1 : count, count).xMax, D(82), null, null, D(88));
                    bar.Add(says);
                }
                at = open is Sheet.Stuff or Sheet.Other || !any ? Side : StepsAt + Slot(Mathf.Clamp(Selected, 0, count - 1), count).center.x - D(219) / 2;
            }

            var test = Tall("ws-test", Testing ? "pause" : "play", Testing ? "Parar" : "Testar", ToggleTest, all - D(615), D(264), D(44), D(43));
            if (!any) test.style.opacity = 0.45f;
            var save = Tall("ws-save", "check", n > 0 ? "Guardar" : "Colocar", Place, all - D(333), D(309), D(52), D(43));
            (save.back, save.over, save.ink) = (H.Gold, H.GoldOver, H.Panel);
            save.Paint();
            if (!any) save.style.opacity = 0.45f;
            save.tooltip = n == 0 ? "Guarda o desenho e fica na mão, pronta a pôr no chão" : n == 1 ? "Muda a máquina na fábrica" : $"Muda as {n} máquinas na fábrica";
            if (!IsNew && n > 0)
            {
                var where = H.Say(n + " na fábrica", D(25), H.Panel);
                where.AddToClassList("ws-placed");
                H.Place(where, null, null, null, D(12));
                save.Add(where);
                save.mark.style.marginBottom = D(14);
            }
            bar.Add(test);
            bar.Add(save);
            // A testar ou a responder, o resto da barra vê-se mas não mexe.
            if (Testing || asking)
            {
                var cover = Pane("ws-cover", new Color(H.Panel.r, H.Panel.g, H.Panel.b, 0.7f), 0);
                H.Place(cover, 0, 0, asking ? 0 : D(620), 0);
                bar.Add(cover);
            }

            bool tip = open is Sheet.Stuff or Sheet.Other or Sheet.Pick;
            pointer.style.display = tip ? DisplayStyle.Flex : DisplayStyle.None;
            float card = open == Sheet.Pick || Draft.IsAssembler && open == Sheet.Other ? pick == 1 ? Side : Side + D(293) : at;
            pointer.style.left = card + D(219) / 2 - D(24);
            PlaceOwn(at);
            ShowShots();
        }

        /// <summary>O número em cima à esquerda e a ferramenta em cima à direita.</summary>
        static void Corner(VisualElement card, string number, string icon, float size, float room)
        {
            if (number != null)
            {
                var l = H.Say(number, size, H.Faint);
                l.name = "ws-nr";
                H.Place(l, room * 0.9f, room * 0.55f);
                card.Add(l);
            }
            if (icon == null) return;
            var i = new Icon(icon, size);
            H.Place(i, null, room * 0.8f, room * 0.8f);
            card.Add(i);
        }

        /// <summary>Um clique no que já está aberto fecha o painel, e outro volta a abri-lo.</summary>
        void PressStep(int i)
        {
            if (i == Selected && !adding && pick == 0) { folded = !folded; BuildPanels(); return; }
            Select(i);
        }

        void PressStuff()
        {
            if (Selected < 0 && !adding) { folded = !folded; BuildPanels(); return; }
            other = afterFrom != null;
            Select(-1);
        }

        // ---------- Arrastar um passo para outro lugar ----------

        int grabbed = -2, dropAt;
        /// <summary>O quadro que se leva na mão, e por onde se pegou nele.</summary>
        VisualElement held;
        Vector2 grabAt, holdAt;

        VisualElement FrameAt(Vector2 p)
        {
            foreach (var f in film.Children()) if (f.userData is int && f.worldBound.Contains(p)) return f;
            return null;
        }

        void GrabFrame(PointerDownEvent e)
        {
            if (e.button != 0 || !(FrameAt(e.position) is VisualElement f)) return;
            grabbed = (int)f.userData;
            grabAt = e.position;
            filmBox.CapturePointer(e.pointerId);
            e.StopPropagation();
        }

        void DragFrame(PointerMoveEvent e)
        {
            if (!filmBox.HasPointerCapture(e.pointerId) || grabbed < 0) return;
            Vector2 p = e.position;
            if (held == null)
            {
                // Um clique com a mão a tremer não é arrastar.
                if (Draft.steps.Count < 2 || (p - grabAt).magnitude < 6) return;
                held = film.Children().First(f => f.userData is int i && i == grabbed);
                holdAt = grabAt - held.worldBound.position;
                H.Border(held, 3, Color.white);
                held.BringToFront();
                MakeRoom(grabbed, false);
            }
            var at = p - film.worldBound.position - holdAt;
            (held.style.left, held.style.top) = (Mathf.Clamp(at.x, 0, StepsWide - held.layout.width), Mathf.Clamp(at.y, -8, D(204) - held.layout.height + 8));
            var middle = at + held.layout.size / 2;
            int to = Enumerable.Range(0, Draft.steps.Count).OrderBy(i => (Slot(i, Draft.steps.Count).center - middle).sqrMagnitude).First();
            if (to != dropAt) MakeRoom(to, true);
        }

        /// <summary>Os outros chegam-se para o lado, e os números já são os que vão ficar.</summary>
        void MakeRoom(int to, bool slide)
        {
            dropAt = to;
            foreach (var f in film.Children())
            {
                if (!(f.userData is int i)) continue;
                int at = f == held ? to : i < grabbed ? i < to ? i : i + 1 : i <= to ? i - 1 : i;
                f.Q<Label>("ws-nr").text = (at + 1).ToString();
                if (f == held) continue;
                if (slide)
                {
                    f.style.transitionProperty = new List<StylePropertyName> { "left", "top" };
                    f.style.transitionDuration = new List<TimeValue> { new TimeValue(110, TimeUnit.Millisecond) };
                }
                PutSlot(f, Slot(at, Draft.steps.Count));
            }
        }

        void DropFrame(PointerUpEvent e)
        {
            if (!filmBox.HasPointerCapture(e.pointerId)) return;
            int went = grabbed, to = dropAt;
            bool carried = held != null;
            grabbed = -2;
            filmBox.ReleasePointer(e.pointerId);
            if (carried && to != went)
            {
                Mark();
                var s = Draft.steps[went];
                Draft.steps.RemoveAt(went);
                Draft.steps.Insert(to, s);
                Select(to);
            }
            else if (carried) BuildBar();
            else
            {
                // Um passo que já é um desenho abre no ecrã dele.
                if (went != Selected || adding || Drawn == null) PressStep(went);
                OpenSketch();
            }
        }

        // ---------- O painel por cima da barra ----------

        void BuildStrip()
        {
            foreach (var z in new[] { optLeft, optMachine, optMiddle, optRight }) z.Clear();
            sync.Clear();
            drawing.Clear();
            drawing.style.display = DisplayStyle.None;
            if (!Draft.IsAssembler) pick = 0;
            var open = Open_;
            foreach (var e in new[] { sheet, fly, numbers, deed }) e.Clear();
            fly.style.display = numbers.style.display = deed.style.display = DisplayStyle.None;
            sheet.style.display = open == Sheet.None ? DisplayStyle.None : DisplayStyle.Flex;
            bool framed = open is not (Sheet.Add or Sheet.None);
            sheet.style.backgroundColor = framed ? H.Panel : Color.clear;
            sheet.pickingMode = framed ? PickingMode.Position : PickingMode.Ignore;
            H.Border(sheet, framed && open != Sheet.Options ? D(4) : 0, H.Gold);
            H.Place(sheet, Side, null, null, open == Sheet.Add ? D(273) : SheetUp);
            sheet.style.width = sheet.style.right = sheet.style.top = StyleKeyword.Auto;
            sheet.style.flexDirection = FlexDirection.Column;
            sheet.style.maxWidth = (ui.layout.width > 0 ? ui.layout.width : 1600) - 2 * Side;
            float pad = open == Sheet.Options ? 7 : open == Sheet.Rates ? D(22) : framed ? D(21) : 0;
            sheet.style.paddingLeft = sheet.style.paddingRight = sheet.style.paddingTop = sheet.style.paddingBottom = pad;
            if (open == Sheet.Options) sheet.style.paddingBottom = 2;
            switch (open)
            {
                case Sheet.Options: StepOptions(Draft.steps[Selected]); Compose(Draft.steps[Selected]); break;
                case Sheet.Stuff: StuffSheet(); break;
                case Sheet.Other: OtherSheet(); break;
                case Sheet.Pick: PickSheet(); break;
                case Sheet.Add: AddSheet(); break;
                case Sheet.Rates: RatesSheet(); break;
                case Sheet.Ask: AskSheet(); break;
                case Sheet.None when Selected >= 0 && Selected < Draft.steps.Count:
                    // Com as opções fechadas continua a poder mexer-se no acessório: os números estão lá, só não se veem.
                    StepOptions(Draft.steps[Selected]);
                    Compose(Draft.steps[Selected]);
                    drawing.Clear();
                    foreach (var e in new[] { drawing, sheet, fly, numbers, deed }) e.style.display = DisplayStyle.None;
                    break;
            }
            ui.EnableInClassList("drawn", drawing.childCount > 0);
            ShowNotice();
            ShowMoved();
        }

        /// <summary>A ordem das áreas, sempre a mesma: o que se faz, com que forma, em que lado e com quê.</summary>
        static readonly string[] AreaOrder = { "fam-Modo", "fam-Caminho", "fam-Forma", "fam-Traço", "fam-Curva", "fam-Medidas", "fam-Peça", "fam-Acessório", "fam-Garra", "fam-Ângulo", "fam-Direção", "fam-Posição" };

        /// <summary>As áreas de escolhas do passo, com os botões de cada uma, e a que está aberta ao lado da lista.</summary>
        readonly List<(string name, string title, List<VisualElement> all)> areas = new List<(string, string, List<VisualElement>)>();
        string openArea;

        const float ListWide = 186, NumbersWide = 232;

        /// <summary>Até onde podem descer os painéis da direita: as medidas ficam por baixo deles.</summary>
        float RightEnd => numbers.resolvedStyle.display == DisplayStyle.Flex && numbers.layout.height > 0 ? numbers.layout.yMin - 8 : ui.layout.height - BarHigh - Side;

        /// <summary>
        /// À esquerda, uma linha por área com o que está escolhido, e as escolhas abrem ao lado. Os números ficam em baixo à direita,
        /// e o que se faz ao passo inteiro, por cima dele.
        /// </summary>
        void Compose(ToolStep s)
        {
            areas.Clear();
            H.Place(sheet, Side, ListTop);
            (sheet.style.bottom, sheet.style.width) = (StyleKeyword.Auto, ListWide);
            int Rank(VisualElement g)
            {
                int at = Array.IndexOf(AreaOrder, g.name);
                return at < 0 ? AreaOrder.Length : at;
            }
            float tall = D(68);
            foreach (var g in new[] { optLeft, optMiddle, optRight, optMachine }.SelectMany(z => z.Children()).OrderBy(Rank).ToList())
            {
                string title = g.Q<Label>().text;
                List<VisualElement> picks = new List<VisualElement>(), dials = new List<VisualElement>();
                foreach (var row in g.Query(className: "ws-group-row").ToList())
                    foreach (var k in row.Children()) { if (k is not Dial) k.userData = row; (k is Dial || g.name == "fam-Ângulo" ? dials : picks).Add(k); }
                g.Clear();
                if (dials.Count > 0) Numbers(title, dials, tall);
                if (picks.Count > 0) areas.Add((g.name, title, picks));
            }
            foreach (var (name, title, all) in areas) sheet.Add(Line(name, title, all));
            if (Still(s))
            {
                var how = H.Say("Clica numa seta à volta da peça", D(30), H.Gold);
                (how.style.whiteSpace, how.style.marginLeft, how.style.marginRight, how.style.marginBottom) = (WhiteSpace.Normal, 6, 6, 5);
                sheet.Add(how);
            }
            if (areas.Count == 0) sheet.style.display = DisplayStyle.None;
            unmarked = true;
            numbers.style.display = numbers.childCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (numbers.childCount > 0) numbers[numbers.childCount - 1].style.marginBottom = 0;
            // Este ângulo escreve-se muitas vezes: a caixa vê-se sempre.
            if (s.type == ToolType.Rotador && numbers.Q("ws-number-Ângulo") is VisualElement type)
            {
                type.style.backgroundColor = (Color)new Color32(0x14, 0x17, 0x1B, 255);
                H.Border(type, D(3), new Color32(0x5A, 0x61, 0x6B, 255));
            }

            if (keepAt == Selected && Open_ == Sheet.Options) KeepForm(tall);
            else keepAt = -1;
            // Os botões ficam soltos sobre a vista; só a caixa do nome tem fundo.
            deed.style.backgroundColor = keepAt >= 0 ? H.Panel : Color.clear;
            deed.pickingMode = keepAt >= 0 ? PickingMode.Position : PickingMode.Ignore;
            void Own(string id, string icon, string tip, Action click, bool red = false)
            {
                var b = Btn(id, icon, null, click, D(82), 0, D(30), D(46));
                (b.tooltip, b.style.width, b.style.marginLeft) = (tip, D(86), deed.childCount > 0 ? 8 : 0);
                (b.back, b.over, b.ink) = red ? ((Color)new Color32(0xE8, 0x57, 0x3F, 255), (Color)new Color32(0xFF, 0x70, 0x59, 255), Color.white) : ((Color)new Color32(0x3A, 0x3F, 0x47, 255), (Color)new Color32(0x59, 0x61, 0x6B, 255), H.Words);
                deed.Add(b.Paint());
            }
            if (keepAt >= 0) { }
            else if (Draft.Shapes)
            {
                int i = Selected;
                Own("ws-twin-" + i, "copy", "Duplicar este passo (Ctrl+D)", () => CopyStep(i));
                Own("ws-off-" + i, "trash", "Remover este passo (X)", () => RemoveStep(i), true);
            }
            else if (Draft.IsBooth) Own("ws-off-0", "trash", "Remover a pintura (X)", () => RemoveStep(0), true);
            if (keepAt < 0) Own("ws-shape", "save", "Guardar forma: a que sai deste passo, para a usares noutras máquinas", AskShape);
            deed.style.display = deed.childCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            ShowFly();
        }

        // ---------- Guardar a forma de um passo ----------

        /// <summary>O passo de que se está a guardar a forma, ou -1. As outras são o nome que se está a escrever e se é a sobra que se guarda.</summary>
        int keepAt = -1;
        string keepName;
        bool keepRest, keepFocus;

        /// <summary>A outra peça que sai deste passo, se não vai para o lixo.</summary>
        PartShape RestAt(int i) => !Draft.IsAssembler && i >= 0 && i < chain.Count && chain[i].result.offcut is PartShape s && Draft.steps[i].offcut != Offcut.Lixo ? s : null;

        void AskShape()
        {
            if (ShapeAt(Selected) == null) { game.hud.Toast("Este passo ainda não faz nenhuma forma.", true); return; }
            // No jato de água, o que se fez é o que o corte tirou da chapa.
            (keepAt, keepRest, keepFocus) = (Selected, Draft.Nests && RestAt(Selected) != null, true);
            keepName = game.shapes.Free(Draft.name + (Draft.steps.Count > 1 ? " " + (Selected + 1) : ""));
            BuildStrip();
        }

        void KeepShape()
        {
            var s = keepRest ? RestAt(keepAt) : ShapeAt(keepAt);
            if (s == null) return;
            string name = game.shapes.Add(s, keepName);
            keepAt = -1;
            typedAt = Time.unscaledTime;
            game.hud.Toast($"«{name}» está nas formas guardadas.", false);
            BuildStrip();
        }

        /// <summary>No lugar dos botões do passo: o nome da forma e, se o passo faz duas peças, qual delas.</summary>
        void KeepForm(float tall)
        {
            var type = new TextField { name = "ws-shape-name", value = keepName, maxLength = 40 };
            type.AddToClassList("name");
            (type.style.width, type.style.height) = (D(430), tall);
            var typed = type.Q(className: "unity-text-field__input");
            (typed.style.fontSize, typed.style.unityFontStyleAndWeight, typed.style.color, typed.style.backgroundColor) = (F(32), FontStyle.Normal, H.Words, (Color)new Color32(0x12, 0x14, 0x17, 255));
            type.RegisterValueChangedCallback(e => keepName = e.newValue);
            type.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter) { e.StopPropagation(); KeepShape(); }
                else if (e.keyCode == KeyCode.Escape) { e.StopPropagation(); Stop(); }
            }, TrickleDown.TrickleDown);
            deed.Add(type);
            void Stop() { keepAt = -1; typedAt = Time.unscaledTime; BuildStrip(); }
            Knob Next(string id, string icon, string text, Action click) { var b = Btn(id, icon, text, click, tall, D(18), D(30), D(30)); b.style.marginLeft = 4; deed.Add(b); return b; }
            if (RestAt(keepAt) != null)
            {
                bool nests = Draft.Nests;
                Next("ws-shape-main", null, nests ? "Resto" : "Peça", () => { keepRest = false; BuildStrip(); }).On = !keepRest;
                Next("ws-shape-rest", null, nests ? "Peça" : "Sobra", () => { keepRest = true; BuildStrip(); }).On = keepRest;
            }
            else keepRest = false;
            var ok = Next("ws-shape-ok", "save", "Guardar", KeepShape);
            (ok.back, ok.over, ok.ink) = (H.Gold, H.GoldOver, H.Panel);
            ok.Paint();
            Next("ws-shape-no", "x", null, Stop).tooltip = "Não guardar (Esc)";
            if (keepFocus) type.schedule.Execute(() => { type.Focus(); type.SelectAll(); });
            keepFocus = false;
        }

        static VisualElement Boxed(string title)
        {
            var box = Ui.Box();
            box.style.backgroundColor = Under;
            H.Round(box, D(10));
            (box.style.paddingLeft, box.style.paddingRight, box.style.paddingTop, box.style.paddingBottom, box.style.marginBottom, box.style.flexShrink) = (7, 7, 5, 6, 6, 0);
            if (title != null) box.Add(H.Say(title, D(30), H.Faint));
            return box;
        }

        /// <summary>Uma caixa de números: o nome à esquerda e o valor à direita, uns por baixo dos outros. Os botões que lá haja ficam em cima, numa linha.</summary>
        void Numbers(string title, List<VisualElement> all, float tall)
        {
            var box = Boxed(title);
            VisualElement row = null;
            foreach (var k in all)
            {
                k.style.marginTop = 3;
                if (k is Dial n) { n.Trim(tall, true); n.style.marginLeft = 0; box.Add(n); continue; }
                if (row == null) { box.Add(row = Row()); row.style.marginBottom = 2; }
                (k.style.height, k.style.flexGrow, k.style.flexBasis, k.style.marginRight, k.style.marginLeft) = (tall, 1, 0, 0, row.childCount > 0 ? 4 : 0);
                row.Add(k);
            }
            numbers.Add(box);
        }

        /// <summary>O nome curto de uma área; o que vem depois da vírgula lê-se quando ela abre.</summary>
        static (string name, string more) Titles(string title)
        {
            int at = title.IndexOf(", ");
            return at < 0 ? (title, null) : (title.Substring(0, at), char.ToUpper(title[at + 2]) + title.Substring(at + 3));
        }

        Knob Line(string name, string title, List<VisualElement> all)
        {
            var b = new Knob(() => { openArea = openArea == name ? null : name; BuildStrip(); }, D(10)) { name = "ws-" + name, back = Under, lit = Chosen, litInk = H.Words };
            (b.style.height, b.style.justifyContent, b.style.paddingLeft, b.style.paddingRight, b.style.marginBottom) = (50, Justify.FlexStart, 9, 6, 5);
            var pic = Ui.Box();
            (pic.style.width, pic.style.height, pic.style.flexShrink, pic.style.marginRight, pic.style.alignItems, pic.style.justifyContent) = (22, 22, 0, 8, Align.Center, Justify.Center);
            pic.style.color = H.Gold;
            b.Add(pic);
            var words = Ui.Box();
            (words.style.flexGrow, words.style.flexShrink, words.style.alignItems) = (1, 1, Align.FlexStart);
            words.Add(H.Say(Titles(title).name, D(30), H.Faint));
            var now = H.Say("", D(30), H.Words);
            now.name = "ws-now";
            words.Add(now);
            b.Add(words);
            b.Add(H.Mark("right", D(32)));
            string was = null;
            void Read()
            {
                // Uma ponta tem forma e largura: dizem-se as duas.
                var on = all.OfType<Knob>().Where(k => k.On).ToList();
                string say = on.Count == 0 ? Selected >= 0 && Selected < Draft.steps.Count && Draft.steps[Selected].type == ToolType.Enrolar ? "Fora dos batentes" : "Outro" : string.Join(", ", on.Select(k => string.Join(" ", k.Query<Label>().ToList().Select(l => l.text))));
                if (say == was) return;
                was = now.text = say;
                pic.Clear();
                pic.Add(on.Count > 0 && on[0].mark is Icon i ? new Icon(i.kind, 20) : on.Count > 0 && on[0].mark is VisualElement ball ? Ball(ball.style.backgroundColor.value, 18) : new Icon(FamilyIcon(name.Substring(4)), 20));
            }
            Read();
            sync.Add(Read);
            b.On = openArea == name;
            if (b.On) H.Border(b, D(4), H.Gold);
            if (b.On) (b.style.paddingLeft, b.style.paddingRight) = (9 - D(4), 6 - D(4));
            return b;
        }

        /// <summary>As escolhas da área aberta, ao lado da linha dela.</summary>
        void ShowFly()
        {
            fly.Clear();
            int at = areas.FindIndex(x => x.name == openArea);
            fly.style.display = at < 0 ? DisplayStyle.None : DisplayStyle.Flex;
            if (at < 0) return;
            var (_, title, all) = areas[at];
            H.Place(fly, Side + ListWide + 6, ListTop + at * 55);
            if (Titles(title).more is string more)
            {
                var l = H.Say(more, D(30), H.Faint);
                (l.style.marginLeft, l.style.marginBottom) = (4, 4);
                fly.Add(l);
            }
            VisualElement line = null;
            object row = null;
            foreach (var k in all)
            {
                bool first = fly.childCount == 0, fresh = k.userData != row;
                row = k.userData;
                (k.style.height, k.style.marginRight, k.style.marginTop) = (32, 0, first ? 0 : fresh ? 8 : 4);
                // As larguras da ponta são três números curtos: vão numa só linha.
                if (k.ClassListContains("flat"))
                {
                    if (line == null) { fly.Add(line = Row()); line.style.marginTop = 8; }
                    (k.style.marginTop, k.style.marginLeft, k.style.flexGrow, k.style.paddingLeft, k.style.paddingRight) = (0, line.childCount > 0 ? 4 : 0, 1, 6, 6);
                    line.Add(k);
                    continue;
                }
                (k.style.justifyContent, k.style.paddingLeft) = (Justify.FlexStart, 10);
                fly.Add(k);
            }
        }

        /// <summary>Por cima do passo escolhido, a meio do cartão dele.</summary>
        void PlaceOwn(float card)
        {
            ownAt = card;
            float wide = float.IsNaN(deed.layout.width) || deed.layout.width < 1 ? 132 : deed.layout.width;
            // Em pontos inteiros: entre dois, a largura arredonda de maneira diferente e isto nunca mais parava.
            deed.style.left = Mathf.Clamp(Mathf.Round(card + (D(219) - wide) / 2), Side, (ui.layout.width > 0 ? ui.layout.width : 1600) - Side - NumbersWide - 8 - wide);
        }

        float ownAt;

        static VisualElement Gap(float wide)
        {
            var g = Ui.Box();
            (g.style.width, g.style.height, g.style.flexShrink) = (wide, 1, 0);
            return g;
        }

        // ---------- Juntar ----------

        void AddSheet()
        {
            var (arm, apart) = ToolsFor();
            var all = arm.Concat(apart).ToList();
            var ready = all.FindAll(t => !t.closed);
            var now = Selected >= 0 && Selected < Draft.steps.Count ? Draft.steps[Selected] : null;
            var closed = Row();
            (closed.style.marginBottom, closed.style.flexWrap) = (D(14), Wrap.Wrap);
            foreach (var t in all.FindAll(x => x.closed))
            {
                var b = Btn(IdOf(t), t.icon, t.name.Replace('\u00a0', ' '), () => PickTool(t), D(48), D(16), D(26), D(26));
                (b.back, b.over, b.ink, b.style.marginRight, b.tooltip) = (H.Glassy, H.Panel, H.Faint, D(10), t.about + ". Ainda não abriu");
                b.AddToClassList("ws-tool");
                b.AddToClassList("closed");
                var l = new Icon("lock", D(20));
                l.style.marginLeft = D(10);
                b.Add(l);
                closed.Add(b.Paint());
            }
            if (closed.childCount > 0) sheet.Add(closed);
            var row = Row();
            row.style.alignItems = Align.FlexStart;
            float room = (ui.layout.width > 0 ? ui.layout.width : 1600) - 2 * Side, gap = ready.Count > 8 ? D(12) : D(18), part = D(22);
            float wide = Mathf.Min(D(225), (room - part - gap * (ready.Count - 1)) / ready.Count);
            bool tight = wide < D(180);
            foreach (var t in ready)
            {
                var b = new Knob(() => PickTool(t), D(13)) { name = IdOf(t), back = H.Panel, over = new Color32(0x2A, 0x2E, 0x35, 255) };
                b.AddToClassList("ws-tool");
                (b.style.width, b.style.height, b.style.flexDirection, b.style.justifyContent, b.style.paddingTop, b.style.paddingBottom, b.style.marginRight) = (wide, D(198), FlexDirection.Column, Justify.SpaceBetween, D(16), D(13), gap);
                bool mine = now != null && t.plant == null && now.type == t.type && t.mark == now.Marks && t.cell == Draft.cell && t.through == Draft.IsThrough;
                H.Border(b, D(4), H.Words);
                b.EnableInClassList("on", mine);
                b.Add(new Icon(t.icon, D(t.name.Contains('\u00a0') ? 46 : tight ? 50 : 60)));
                var l = H.Say(t.name.Replace('\u00a0', ' '), D(tight ? 30 : wide < D(215) ? 36 : 40));
                (l.style.whiteSpace, l.style.unityTextAlign) = (WhiteSpace.Normal, TextAnchor.MiddleCenter);
                b.Add(l);
                string cost = t.plant is PlantKind p ? Ui.Euro(GlassPlant.Price(p)) : t.type == ToolType.Tinta ? Ui.Euro(Balance.BoothPrice) : t.cell == MachineKind.Jato ? Ui.Euro(Balance.JetPrice) : t.cell == MachineKind.Plastico ? Ui.Euro(Balance.PlasticPrice) : t.cell == MachineKind.Diamante ? Ui.Euro(Balance.CorePrice) : "+" + Ui.Euro(t.mark ? Tools.EngraveCost : Tools.Cost(t.type));
                b.Add(H.Say(cost, D(tight ? 28 : 33), H.Gold));
                bool own = Array.IndexOf(apart, t) >= 0;
                b.tooltip = t.plant != null ? "Compra-se pronta: escolhes logo o sítio na fábrica" : t.about ?? (own ? "É uma máquina à parte" : null);
                int key = all.IndexOf(t) + 1;
                if (key <= 10)
                {
                    var k = H.Say((key % 10).ToString(), D(24), H.Faint);
                    k.name = "ws-key";
                    H.Place(k, D(11), D(7));
                    b.Add(k);
                }
                // As máquinas à parte ficam um pouco afastadas das ferramentas do braço.
                if (own && row.childCount > 0 && !row.Children().Any(x => x.userData is true)) row[row.childCount - 1].style.marginRight = gap + part;
                b.userData = own;
                row.Add(b.Paint());
            }
            row[row.childCount - 1].style.marginRight = 0;
            sheet.Add(row);
        }

        // ---------- A testar e a guardar ----------

        void RatesSheet()
        {
            var row = Row();
            var say = H.Say("Velocidade do teste", D(34), H.Faint);
            say.style.marginRight = D(24);
            row.Add(say);
            foreach (float r in Rates)
            {
                var b = Btn("ws-rate-" + Mathf.RoundToInt(r * 100), null, (r == 1 ? "Normal" : r == 0.5f ? "Metade" : r == 0.25f ? "Lenta" : "Muito lenta") + " " + r.ToString("0.##", pt) + "×", () => { rate = r; BuildStrip(); }, D(72), D(24), D(33));
                b.style.marginRight = D(12);
                b.On = rate == r;
                row.Add(b);
            }
            row[row.childCount - 1].style.marginRight = 0;
            sheet.Add(row);
        }

        void AskSheet()
        {
            int n = Placed;
            (sheet.style.left, sheet.style.right, sheet.style.width) = (StyleKeyword.Auto, Side, D(640));
            var tell = Ui.Box();
            if (PairChanged)
            {
                tell.name = "ws-changes";
                tell.Add(H.Say("Passa a aceitar " + Accepts, D(36), H.Gold));
                tell.Add(H.Say("As peças de outro material deixam de servir.", D(30), H.Faint));
            }
            else tell.Add(H.Say("O que queres mudar?", D(36)));
            foreach (var l in tell.Query<Label>().ToList()) l.style.whiteSpace = WhiteSpace.Normal;
            sheet.Add(tell);
            var row = Row();
            row.style.marginTop = D(20);
            void Big(string id, string text, Action click, bool gold)
            {
                var b = Btn(id, null, text, click, D(80), D(12), D(34));
                (b.style.flexGrow, b.style.flexBasis, b.style.marginRight) = (1, 0, D(12));
                if (gold) (b.back, b.over, b.ink) = (H.Gold, H.GoldOver, H.Panel);
                row.Add(b.Paint());
            }
            if (n > 1 && from != null && game.grid.entities.Contains(from)) Big("ws-one", "Só esta", () => Save(from), true);
            Big("ws-all", n > 1 ? $"As {n} iguais" : "Guardar", () => Save(null), true);
            Big("ws-back", "Voltar", () => { asking = false; BuildPanels(); }, false);
            row[row.childCount - 1].style.marginRight = 0;
            sheet.Add(row);
        }

        // ---------- A matéria-prima ----------

        /// <summary>Um cartão de uma peça: imagem, nome e uma linha por baixo.</summary>
        static Knob StuffCard(string name, VisualElement pic, string text, string under, bool on, string say, Action click, float wide, float tall)
        {
            var b = new Knob(click, D(10)) { name = name, lit = Chosen, litInk = H.Words, tooltip = say };
            (b.style.width, b.style.height, b.style.marginRight, b.style.overflow) = (wide, tall, D(12), Overflow.Hidden);
            b.On = on;
            float by = on ? D(4) : 0, foot = under != null ? 38 : 22;
            H.Border(b, by, H.Gold);
            if (pic != null) b.Add(Pictured(pic, D(8) - by, D(8) - by, D(8) - by, foot - by));
            var l = b.label = H.Cut(H.Say(text, D(33)));
            H.Place(l, 2 - by, null, 2 - by, (under != null ? 18 : 3) - by);
            l.style.unityTextAlign = TextAnchor.LowerCenter;
            b.Add(l);
            if (under == null) return b;
            var u = H.Say(under, D(27), H.Gold);
            H.Place(u, 0, null, 0, 1 - by);
            u.style.unityTextAlign = TextAnchor.LowerCenter;
            b.Add(u);
            return b;
        }

        static Knob Tab(string id, string text, Color? ball, string icon, bool on, Action click)
        {
            var b = Btn(id, icon, text, click, D(87), D(18), D(37), D(36));
            if (ball is Color c) { b.Insert(0, b.mark = Dot(c, D(50))); b.mark.style.marginRight = D(16); }
            b.style.marginRight = D(12);
            b.On = on;
            return b;
        }

        void StuffSheet()
        {
            if (Draft.IsFurnace || Draft.IsPlastic)
            {
                var say = H.Say(Draft.IsPlastic ? "Entra grão em sacos, que a empilhadora traz. Cada peça gasta só o volume dela." : "Entra areia, sai uma peça de vidro.", D(36));
                say.style.marginLeft = say.style.marginRight = D(10);
                sheet.Add(say);
                return;
            }
            var top = Row();
            foreach (var m in Materials)
            {
                var mm = m;
                top.Add(Tab("ws-material-" + m, m.ToString(), ColourOf(m), null, material == m && afterFrom == null, () => PickMaterial(mm)));
            }
            var from = Tab("ws-other", "Formas guardadas", null, "save", afterFrom != null, () => { other = true; seekPage = -1; BuildPanels(); });
            (from.style.marginLeft, from.style.marginRight, from.tooltip) = (D(24), 0, "A peça final de outra máquina, ou uma forma que guardaste: esta continua a partir dela");
            top.Add(from);
            sheet.Add(top);
            var row = Row();
            row.style.marginTop = D(18);
            float wide = D(216), tall = D(226);
            if (material == Substance.Plástico)
            {
                // Plástico não se compra em peças: vem de um forno de plástico já desenhado.
                var melts = game.library.items.FindAll(b => b.IsPlastic);
                Leaf(row, "plasticos", melts, 7, wide, tall, b =>
                {
                    var made = PairPart.Cast(Substance.Plástico, b);
                    row.Add(StuffCard("ws-glass-" + b.name, game.hud.Thumbs.Part("plastico" + b.steps[0].Key(), made), b.name, "do forno", glassFrom == b && afterFrom == null, "Plástico de " + b.name, () => Do(() => (glassFrom, afterFrom) = (b, null)), wide, tall));
                });
                if (melts.Count == 0) { var none = H.Say("Ainda não desenhaste nenhum forno de plástico.\nEsta peça é só um exemplo.", D(30), H.Faint); none.style.marginLeft = D(14); row.Add(none); }
            }
            else if (material != Substance.Vidro)
                foreach (var f in Warehouse.PartsOf(material))
                {
                    var ff = f;
                    var kind = new RawKind(f, material);
                    row.Add(StuffCard("ws-form-" + f, game.hud.Thumbs.Raw(kind), OneOf(f, material), Ui.Euro(Balance.RawPrice(kind)), form == f && afterFrom == null, null, () => Do(() => (form, afterFrom) = (ff, null)), wide, tall));
                }
            else
            {
                // O vidro vem dos fornos que o jogador já desenhou, ou compra-se em chapa.
                var ovens = game.library.items.FindAll(b => b.IsFurnace);
                var flat = new RawKind(RawForm.Chapa, Substance.Vidro);
                row.Add(StuffCard("ws-glass-chapa", game.hud.Thumbs.Raw(flat), "Chapa", Ui.Euro(Balance.RawPrice(flat)), Sheet_ && afterFrom == null, "Chapa de vidro comprada: não precisa de forno", () => Do(() => (glassFrom, afterFrom) = (bought, null)), wide, tall));
                Leaf(row, "fornos", ovens, 6, wide, tall, b =>
                {
                    var pic = game.hud.Thumbs.Part("vidro" + b.steps[0].Key(), Processor.ApplyCached(PartShape.Raw(RawKind.Sand), b.steps[0]).main);
                    row.Add(StuffCard("ws-glass-" + b.name, pic, b.name, "do forno", glassFrom == b && afterFrom == null, "Vidro de " + b.name, () => Do(() => (glassFrom, afterFrom) = (b, null)), wide, tall));
                });
                if (glassFrom == null) { var none = H.Say("Ainda não desenhaste nenhum forno.\nEsta peça é só um exemplo.", D(30), H.Faint); none.style.marginLeft = D(14); row.Add(none); }
            }
            row[row.childCount - 1].style.marginRight = 0;
            sheet.Add(row);
        }

        /// <summary>Mostra os que cabem. Quando são mais, o último cartão passa à folha seguinte, no mesmo sítio.</summary>
        void Leaf<T>(VisualElement row, string id, List<T> all, int fit, float wide, float tall, Action<T> show)
        {
            if (all.Count <= fit) { all.ForEach(show); return; }
            int each = fit - 1, n = (all.Count + each - 1) / each;
            pages.TryGetValue(id, out int now);
            now = Mathf.Min(now, n - 1);
            foreach (var x in all.GetRange(now * each, Mathf.Min(each, all.Count - now * each))) show(x);
            var more = new Knob(() => { pages[id] = (now + 1) % n; BuildStrip(); }, D(10)) { name = "ws-more-" + id, tooltip = "Ver as outras" };
            (more.style.width, more.style.height, more.style.flexDirection) = (wide, tall, FlexDirection.Column);
            more.Add(H.Say(now + 1 + "/" + n, D(44)));
            var l = H.Say("Mais", D(33));
            l.style.marginTop = D(10);
            more.Add(l);
            row.Add(more);
        }

        // ---------- As formas guardadas ----------

        string seek = "";
        Substance? seekOf;
        /// <summary>A folha à vista. Com -1, a da peça escolhida.</summary>
        int seekPage = -1;
        const int SeekFits = 6;
        /// <summary>A parte da lista que se vê: as que se guardaram à mão, ou as das máquinas. Fica na última usada.</summary>
        bool seekOwn;

        static string Plain(string s) => new string(s.Normalize(System.Text.NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();

        void OtherSheet()
        {
            bool pair = Draft.IsAssembler;
            sheet.style.width = D(2060);
            sheet.style.paddingTop = sheet.style.paddingBottom = D(16);
            // As das máquinas fazem-se na hora. As outras são as do ficheiro.
            List<Out> made = MadeForms(), kept = SavedForms();
            var chosen = !pair ? afterFrom : PartAt(pick - 1) is { from: PairFrom.Máquina } its ? game.library.Find(its.machine) : null;
            string source = RealPiece.Source(chosen);
            bool Mine(Out x) => chosen != null && (x.by == null ? chosen == x.bp : x.by.Exists(b => b.id == source) && RealPiece.Same(RealPiece.Shape(chosen), x.made));
            // Abre onde está a peça escolhida. Sem ela lá, na parte que tiver alguma coisa.
            if (seekPage < 0)
            {
                if (made.Exists(Mine)) seekOwn = false;
                else if (kept.Exists(Mine)) seekOwn = true;
                else if ((seekOwn ? kept : made).Count == 0 && made.Count + kept.Count > 0) seekOwn = !seekOwn;
            }
            void Take(Out x)
            {
                if (pair) Choose(PairPart.From(x.bp, x.made)); else Do(() => (afterFrom, afterOut, material) = (x.bp, 0, x.made.substance));
            }

            var top = Row();
            var back = Btn("ws-seek-back", "left", pair ? "Peça " + pick : "Matéria-prima", () => { other = false; if (pair) pickTab = PickTab.Genéricas; BuildPanels(); }, D(58), D(20), D(31), D(26));
            back.style.marginRight = D(20);
            top.Add(back);
            var halves = Row();
            halves.style.flexGrow = 1;
            top.Add(halves);
            var pager = Row();
            top.Add(pager);
            sheet.Add(top);

            var second = Row();
            second.style.marginTop = D(12);
            var field = Pane("ws-seek-box", new Color32(0x12, 0x14, 0x17, 255), D(9));
            (field.style.height, field.style.flexGrow, field.style.flexBasis, field.style.flexDirection, field.style.alignItems, field.style.paddingLeft, field.style.marginRight) = (D(66), 1, 0, FlexDirection.Row, Align.Center, D(16), D(10));
            H.Border(field, D(3), H.Edge);
            field.Add(H.Mark("find", D(32), D(10)));
            var type = new TextField { name = "ws-seek", value = seek, maxLength = 40 };
            type.AddToClassList("name");
            (type.style.flexGrow, type.style.flexShrink, type.style.width) = (1, 1, StyleKeyword.Auto);
            var typed = type.Q(className: "unity-text-field__input");
            (typed.style.fontSize, typed.style.unityFontStyleAndWeight, typed.style.color, typed.style.backgroundColor) = (D(34), FontStyle.Normal, H.Words, Color.clear);
            typed.style.fontSize = F(34);
            var hintText = H.Say("Procurar pelo nome", D(34), H.Faint);
            H.Place(hintText, D(66), D(9));
            field.Add(type);
            field.Add(hintText);
            var wipe = Btn("ws-seek-wipe", "x", null, () => { type.value = ""; type.Focus(); }, D(46), 0, 0, D(24));
            (wipe.style.width, wipe.style.marginRight, wipe.back) = (D(46), D(8), Color.clear);
            field.Add(wipe.Paint());
            second.Add(field);
            var filters = Row();
            second.Add(filters);
            sheet.Add(second);
            var grid = Ui.Box();
            grid.name = "ws-seek-grid";
            (grid.style.height, grid.style.marginTop, grid.style.flexDirection, grid.style.flexWrap, grid.style.alignContent) = (D(350), D(14), FlexDirection.Row, Wrap.Wrap, Align.FlexStart);
            sheet.Add(grid);

            List<Out> found = null, shown = null;
            void Fill()
            {
                var words = Plain(seek).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                List<Out> In(bool own) => (own ? kept : made).FindAll(x => words.All(Plain(x.Names).Contains));
                found = In(seekOwn);
                var elsewhere = In(!seekOwn);
                void Half(string id, string icon, string name, bool own, string tip)
                {
                    var b = Btn(id, icon, name, () => { (seekOwn, seekPage) = (own, 0); Fill(); }, D(58), D(20), D(34), D(30));
                    (b.On, b.tooltip, b.style.marginRight) = (seekOwn == own, tip, D(10));
                    var c = H.Say((own == seekOwn ? found : elsewhere).Count.ToString(), D(31), b.On ? H.Panel : H.Faint);
                    c.style.marginLeft = D(12);
                    b.Add(c);
                    halves.Add(b);
                }
                halves.Clear();
                Half("ws-seek-made", "arm", "Das máquinas", false, "A peça final de cada máquina desta fábrica. Aparece sozinha e muda com a máquina");
                Half("ws-seek-kept", "save", "Guardadas por mim", true, "As que guardaste com Guardar forma");
                shown = seekOf is Substance s ? found.FindAll(x => x.made.substance == s) : found;
                int n = Mathf.Max(1, (shown.Count + SeekFits - 1) / SeekFits);
                if (seekPage < 0) seekPage = Mathf.Max(0, shown.FindIndex(Mine)) / SeekFits;
                seekPage = Mathf.Min(seekPage, n - 1);
                wipe.style.display = hintText.style.display = DisplayStyle.None;
                if (seek != "") wipe.style.display = DisplayStyle.Flex; else hintText.style.display = DisplayStyle.Flex;
                pager.Clear();
                if (n > 1)
                {
                    Knob Turn(string id, string icon, int by) { var b = Btn(id, icon, null, () => { seekPage += by; Fill(); }, D(58), 0, 0, D(28)); b.style.width = D(58); return b.Works(seekPage + by >= 0 && seekPage + by < n); }
                    pager.Add(Turn("ws-seek-less", "left", -1));
                    var where = H.Say($"{seekPage + 1} de {n}", D(31));
                    where.style.marginLeft = where.style.marginRight = D(12);
                    pager.Add(where);
                    pager.Add(Turn("ws-seek-more", "right", 1));
                }
                filters.Clear();
                void Filter(string id, string name, Substance? of, int count)
                {
                    var b = Btn(id, null, name, () => { seekOf = of; seekPage = 0; Fill(); }, D(66), D(15), D(31));
                    if (of is Substance m) { b.Insert(0, b.mark = Dot(ColourOf(m), D(32))); b.mark.style.marginRight = D(10); }
                    b.On = seekOf == of;
                    var c = H.Say(count.ToString(), D(29), b.On ? H.Panel : H.Faint);
                    c.style.marginLeft = D(10);
                    b.Add(c);
                    if (filters.childCount > 0) b.style.marginLeft = D(10);
                    filters.Add(b.Works(count > 0 || b.On));
                }
                Filter("ws-seek-all", "Todos", null, found.Count);
                foreach (var m in Materials) Filter("ws-seek-" + m, m.ToString(), m, found.Count(x => x.made.substance == m));
                grid.Clear();
                if (shown.Count == 0)
                {
                    var none = Ui.Box();
                    (none.style.width, none.style.height, none.style.alignItems, none.style.justifyContent) = (Length.Percent(100), Length.Percent(100), Align.Center, Justify.Center);
                    none.Add(H.Say((seekOwn ? kept : made).Count == 0 ? seekOwn ? "Ainda não guardaste nenhuma forma.\nEscolhe um passo de uma máquina e clica em Guardar forma." : "Nenhuma outra máquina desta fábrica faz ainda uma peça.\nPõe uma a trabalhar, e a peça final dela aparece aqui sozinha." : "Nenhuma forma" + (seekOf is Substance m ? " de " + m.ToString().ToLower() : "") + (seek != "" ? $" com «{(seek.Length > 18 ? seek.Substring(0, 18) + "…" : seek)}»" : ""), D(37)));
                    var ways = Row();
                    ways.style.marginTop = D(24);
                    if (found.Count > 0) ways.Add(Btn("ws-seek-any", null, $"Ver em todos: {found.Count}", () => { seekOf = null; seekPage = 0; Fill(); }, D(66), D(26), D(33)));
                    if (seek != "") { var w = Btn("ws-seek-clean", null, "Limpar pesquisa", () => type.value = "", D(66), D(26), D(33)); w.style.marginLeft = D(14); ways.Add(w); }
                    if (elsewhere.Count > 0)
                    {
                        var w = Btn("ws-seek-else", null, $"{(seekOwn ? "Ver nas das máquinas" : "Ver nas guardadas por mim")}: {elsewhere.Count}", () => { (seekOwn, seekOf, seekPage) = (!seekOwn, null, 0); Fill(); }, D(66), D(26), D(33));
                        w.style.marginLeft = ways.childCount > 0 ? D(14) : 0;
                        ways.Add(w);
                    }
                    none.Add(ways);
                    grid.Add(none);
                    return;
                }
                float wide = (D(2060 - 8 - 42) - (SeekFits - 1) * D(14)) / SeekFits - 0.5f;
                int at = 0;
                foreach (var x in shown.Skip(seekPage * SeekFits).Take(SeekFits))
                {
                    var b = new Knob(() => Take(x), D(10)) { name = (pair ? "ws-from-" : "ws-after-") + x.id, tooltip = $"{x.bp.name}: {x.made.substance.ToString().ToLower()}, {Sizes(x.made)}" + (x.by?.Count > 1 ? ". Também a fazem: " + string.Join(", ", x.by.Skip(1).Select(m => m.name)) : "") };
                    // A peça em cima, grande, e o nome com as medidas em baixo, como na página das Máquinas.
                    float line = D(Mine(x) ? 7 : 4), foot = D(x.Name.Length > 16 ? 158 : 116);
                    (b.style.width, b.style.height, b.style.marginRight, b.style.overflow) = (wide, D(344), ++at % SeekFits == 0 ? 0 : D(14), Overflow.Hidden);
                    (b.back, b.over) = (H.Dark, H.Slab);
                    b.On = Mine(x);
                    H.Border(b, line, b.On ? H.Gold : H.Edge);
                    var above = Ui.Box();
                    (above.style.backgroundColor, above.pickingMode) = (H.Shade, PickingMode.Ignore);
                    H.Place(above, 0, 0, 0, foot);
                    above.Add(Pictured(game.hud.Thumbs.Part(x.pic, x.made), D(8), D(8), D(8), D(4)));
                    b.Add(above);
                    var below = Ui.Box();
                    (below.style.height, below.style.justifyContent, below.style.alignItems, below.pickingMode) = (foot, Justify.Center, Align.Center, PickingMode.Ignore);
                    H.Place(below, D(4), null, D(4), 0);
                    foreach (var l in new[] { H.Say(x.Name, D(36)), H.Say(Sizes(x.made), D(33), b.On ? H.Panel : H.Words) })
                    {
                        (l.style.maxWidth, l.style.unityTextAlign) = (Length.Percent(100), TextAnchor.MiddleCenter);
                        below.Add(H.Cut(l));
                    }
                    // Um nome comprido parte-se em duas linhas.
                    if (x.Name.Length > 16) below[0].style.whiteSpace = WhiteSpace.Normal;
                    b.Add(below);
                    grid.Add(b);
                    // A de uma máquina não se apaga: sai quando a máquina sair.
                    if (x.by != null) continue;
                    var off = Btn("ws-drop-" + x.id, "trash", null, null, D(62), 0, 0, D(34));
                    off.back = H.Dark;
                    off.Paint();
                    (off.style.width, off.tooltip) = (D(62), "Apagar esta forma. As máquinas que a usam ficam como estão");
                    off.RegisterCallback<ClickEvent>(e =>
                    {
                        e.StopPropagation();
                        if (!Sure("forma" + x.id, $"Clica outra vez para apagar «{x.bp.name}»")) return;
                        game.shapes.Remove(x.id);
                        kept = SavedForms();
                        Fill();
                    });
                    H.Place(off, null, D(6), D(6));
                    b.Add(off);
                }
            }
            type.RegisterValueChangedCallback(e => { seek = e.newValue.Trim(); seekPage = 0; Fill(); });
            type.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Escape) { if (seek != "") type.value = ""; else type.Blur(); typedAt = Time.unscaledTime; e.StopPropagation(); }
                else if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter && shown.Count > 0) { typedAt = Time.unscaledTime; Take(shown[Mathf.Min(shown.Count - 1, seekPage * SeekFits)]); }
            }, TrickleDown.TrickleDown);
            sheet.UnregisterCallback<WheelEvent>(TurnSeek);
            sheet.RegisterCallback<WheelEvent>(TurnSeek);
            seekTurn = by =>
            {
                int to = Mathf.Clamp(seekPage + by, 0, Mathf.Max(0, (shown.Count - 1) / SeekFits));
                if (to != seekPage) { seekPage = to; Fill(); }
            };
            Fill();
        }
        Action<int> seekTurn;
        void TurnSeek(WheelEvent e) { if (Open_ == Sheet.Other) { seekTurn?.Invoke(e.delta.y > 0 ? 1 : -1); e.StopPropagation(); } }

        // ---------- As duas peças de uma montagem ----------

        /// <summary>O material das formas genéricas que se estão a ver, quando a peça escolhida não é uma delas.</summary>
        Substance plainOf = Substance.Madeira;

        void PickSheet()
        {
            int at = pick - 1;
            var p = PartAt(at);
            var stock = OnShelves();
            bool empty = stock.Count == 0, mine = p.from == PairFrom.Genérica;
            const string nothing = "O armazém está vazio. Escolhe uma forma genérica.";
            var tab = pickTab == PickTab.Armazém && empty || pickTab == PickTab.Guardadas ? PickTab.Genéricas : pickTab;
            var stuff = mine ? p.material : plainOf;
            sheet.style.width = Mathf.Min(D(2200), (ui.layout.width > 0 ? ui.layout.width : 1600) - 2 * Side);
            sheet.style.flexDirection = FlexDirection.Row;

            var left = Ui.Box();
            left.style.flexGrow = 1;
            var tabsRow = Row();
            var store = Tab("ws-pick-store", "Armazém", null, "box", tab == PickTab.Armazém, () => { if (empty) game.hud.Toast(nothing, true); else { pickTab = PickTab.Armazém; BuildPanels(); } });
            if (empty) { store.AddToClassList("dim"); store.style.opacity = 0.35f; store.tooltip = nothing; }
            tabsRow.Add(store);
            foreach (var m in Materials)
            {
                var mm = m;
                tabsRow.Add(Tab("ws-generic-" + m, m.ToString(), ColourOf(m), null, tab == PickTab.Genéricas && stuff == m, () =>
                {
                    bool was = tab == PickTab.Genéricas && mine;
                    (pickTab, plainOf) = (PickTab.Genéricas, mm);
                    // Uma forma genérica já escolhida só muda de material.
                    if (was && p.material != mm) Do(() => Own()[at].material = mm); else BuildPanels();
                }));
            }
            var others = Tab("ws-pick-machines", "Formas guardadas", null, "save", false, () => { (other, seekPage, pickTab) = (true, -1, PickTab.Guardadas); BuildPanels(); });
            others.style.marginLeft = D(12);
            tabsRow.Add(others);
            left.Add(tabsRow);

            var row = Row();
            row.style.marginTop = D(18);
            float wide = D(200), tall = D(226);
            if (tab == PickTab.Armazém)
                Leaf(row, "estantes", stock, 8, wide, tall, x =>
                {
                    bool sand = x.kind.substance == Substance.Areia;
                    var own = PairPart.Shelf(x.kind);
                    var b = StuffCard("ws-shelf-" + x.kind, game.hud.Thumbs.Raw(x.kind), sand ? "Areia" : OneOf(x.kind.form, x.kind.substance), x.count + " na estante", p.Same(own),
                        sand ? "A areia não se junta. Passa-a primeiro pelo forno" : $"{x.kind}, {Sizes(PartShape.Raw(x.kind))}. Há {x.count}. Escolher não gasta nenhuma",
                        () => { if (sand) game.hud.Toast("A areia não se junta. Passa-a primeiro pelo forno.", true); else Choose(own); }, wide, tall);
                    if (sand) { b.AddToClassList("dim"); b.style.opacity = 0.4f; }
                    row.Add(b);
                });
            else
                foreach (var f in PairPart.Forms)
                {
                    var g = PairPart.Generic(f, stuff);
                    row.Add(StuffCard("ws-generic-" + f, game.hud.Thumbs.Part("generica" + f + g.material, Sample(g)), OneOf(f, stuff), null, mine && p.form == f, null, () => { plainOf = stuff; Choose(g); }, wide, tall));
                }
            left.Add(row);
            sheet.Add(left);

            // À direita, a peça escolhida: as medidas, virá-la e voltar à do pedido.
            var about = Pane("ws-pick-about", Under, D(10));
            (about.style.width, about.style.paddingLeft, about.style.paddingRight, about.style.paddingTop, about.style.paddingBottom) = (D(400), D(16), D(16), D(8), D(10));
            var top = Row();
            top.Add(H.Say("Peça " + pick, D(34)));
            var does = H.Say(pick == 1 ? "fica parada" : "o braço põe-na", D(26), H.Faint);
            (does.style.flexGrow, does.style.marginLeft) = (1, D(12));
            top.Add(does);
            var off = Btn("ws-pick-close", "x", null, () => Pick(0), D(44), 0, 0, D(24));
            (off.style.width, off.back, off.tooltip) = (D(44), Color.clear, "Fechar (Esc)");
            top.Add(off.Paint());
            about.Add(top);
            var o = game.orders.Current;
            if (mine)
            {
                void Side(string name, params int[] axes)
                {
                    var d = Number(about, name, PairPart.Min * 100, PairPart.Max * 100, 1, " cm", () => PartAt(at).size[axes[0]] * 100, v => { var own = Own()[at]; foreach (int a in axes) own.size[a] = v / 100; });
                    d.Listed();
                    d.style.marginBottom = 2;
                }
                if (p.form == RawForm.Cilindro) { Side("Grossura", 0, 2); Side("Alto", 1); }
                else if (p.form == RawForm.Varão) { Side("Comprido", 0); Side("Grossura", 1, 2); }
                else { Side("Comprido", 0); Side("Largo", 2); Side("Alto", 1); }
            }
            else
            {
                var name = H.Say(FullName(p), D(30));
                name.style.whiteSpace = WhiteSpace.Normal;
                name.style.marginTop = D(6);
                about.Add(name);
                about.Add(H.Say(Sizes(PairShape(at)), D(27), H.Faint));
            }
            var fill = Ui.Box();
            fill.style.flexGrow = 1;
            about.Add(fill);
            var foot = Row();
            var turns = PairPart.Turns(Flat(p));
            var flip = Btn("ws-pick-flip", "rot", "Virar", () =>
            {
                if (turns.Length < 2) game.hud.Toast("É igual de todos os lados.", true);
                else Do(() => { var own = Own()[at]; own.turn = turns[(Array.IndexOf(turns, own.turn) + 1) % turns.Length]; });
            }, D(50), D(14), D(30), D(28));
            flip.style.flexGrow = 1;
            flip.tooltip = turns.Length < 2 ? "É igual de todos os lados" : "Põe a peça de pé ou de lado, como pode chegar do tapete";
            if (turns.Length < 2) { flip.AddToClassList("dim"); flip.style.opacity = 0.4f; }
            foot.Add(flip);
            if (o.parts != null && !p.Same(PairPart.Of(o, at)))
            {
                var back = Btn("ws-pick-order", "undo", "A do pedido", () => Choose(PairPart.Of(o, at)), D(50), D(14), D(30), D(28));
                (back.style.flexGrow, back.style.marginLeft, back.tooltip) = (1, D(8), "Voltar à do pedido: " + o.partNames[at]);
                foot.Add(back);
            }
            about.Add(foot);
            sheet.Add(about);
        }

        /// <summary>Ao lado da montagem: os materiais que a máquina aceita, e os que aceita agora na fábrica se mudaram.</summary>
        void AcceptsLine(VisualElement to, float left)
        {
            bool changed = PairChanged;
            var box = Ui.Box();
            box.name = "ws-accepts";
            H.Place(box, left, D(66), D(640));
            void Add(string text, float size, Color c) { var l = H.Say(text, size, c); l.style.whiteSpace = WhiteSpace.Normal; box.Add(l); }
            Add("Aceita " + Accepts, D(34), changed ? H.Gold : H.Words);
            if (changed) Add("Na fábrica: " + (Kept is MachineBlueprint { Accepts: not null } was ? Only(was.pair[0].material, was.pair[1].material) : "todos"), D(27), H.Faint);
            to.Add(box);
        }

        // ---------- A vista por trás ----------

        /// <summary>A máquina fica no meio do que os painéis deixam livre.</summary>
        void FrameView()
        {
            float all = ui.layout.height;
            if (float.IsNaN(all) || all <= 0) return;
            float covered = sheet.resolvedStyle.display == DisplayStyle.None || float.IsNaN(sheet.layout.height) || Open_ is Sheet.Ask or Sheet.Add or Sheet.Options ? BarHigh : sheet.layout.height + SheetUp;
            float free = all - covered;
            game.rig.WorkshopShift(0.5f - free * 0.58f / all, Mathf.Clamp(all * 0.6f / free, 1, 1.45f));
        }

        /// <summary>Para os ensaios: abre o painel onde está um botão. Falso se não há nada a abrir.</summary>
        internal bool Reach(string id)
        {
            if (!IsOpen || Sketching || asking || Testing) return false;
            bool Is(params string[] all) => Array.Exists(all, id.StartsWith);
            int Nr(string s) => int.TryParse(s.Substring(s.LastIndexOf('-') + 1), out int n) ? n : -1;
            if (Is("tool-", "kind-", "buy-", "closed-")) adding = true;
            else if (Is("ws-off-", "ws-twin-") && Nr(id) >= 0 && Nr(id) < Draft.steps.Count) Select(Nr(id));
            else if (Is("ws-after-", "ws-from-", "ws-seek"))
            {
                if (Is("ws-after-") && Selected >= 0) Select(-1);
                (adding, folded, other, seek, seekOf) = (false, false, true, "", null);
                // Uma peça pelo nome está numa das partes; o resto da lista serve às duas.
                if (Is("ws-after-", "ws-from-")) seekOwn = !Is("ws-after-" + FromMachine, "ws-from-" + FromMachine);
                seekPage = Mathf.Max(0, (seekOwn ? SavedForms() : MadeForms()).FindIndex(x => id == "ws-after-" + x.id || id == "ws-from-" + x.id)) / SeekFits;
            }
            else if (Is("ws-material-", "ws-form-", "ws-other") || Is("ws-glass-") && id != "ws-glass-more" || id == "ws-more-fornos")
            {
                if (Selected >= 0) Select(-1);
                (adding, folded, other) = (false, false, false);
            }
            else if (Is("ws-pick-", "ws-shelf-", "ws-generic-")) { if (pick == 0) return false; (adding, other) = (false, false); if (pickTab == PickTab.Guardadas) pickTab = PickTab.Genéricas; }
            else if (adding || folded) (adding, folded) = (false, false);
            else if (Open_ == Sheet.Options && areas.Find(x => x.all.Exists(k => k.name == id)) is { name: not null } its && its.name != openArea) openArea = its.name;
            else return false;
            BuildPanels();
            return true;
        }

        /// <summary>Para os ensaios: abre a área onde está uma escolha com este nome.</summary>
        internal bool ReachText(string text)
        {
            if (!IsOpen || Sketching || Open_ != Sheet.Options) return false;
            var its = areas.Find(x => x.all.Exists(k => k.Query<Label>().ToList().Exists(l => l.text == text)));
            if (its.name == null || its.name == openArea) return false;
            openArea = its.name;
            BuildPanels();
            return true;
        }
    }
}
