using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// A peça em grande no centro do ecrã. Arrasta-se para a rodar para qualquer lado, e a roda do rato aproxima-a. Uma peça composta
    /// separa-se, e cada elemento vê-se sozinho com as medidas. A régua mede entre dois pontos.
    /// </summary>
    public sealed partial class Hud
    {
        VisualElement large, largeStuff, largeTools, largeBox;
        ScrollView largeList;
        Label largeName, largeSay;
        readonly List<VisualElement> largeRows = new List<VisualElement>();
        (int, int, bool, bool, int, Vector3) largeSeen;
        PieceView largeView;
        PartShape largeShape;
        public bool LargeOpen => largeShape != null;
        public PieceView LargeView => largeView;

        void OpenLarge(string name, PartShape shape, bool split = false, bool measure = false)
        {
            if (large == null) BuildLarge();
            largeShape = shape;
            largeName.text = name;
            largeStuff.Clear();
            PieceView.Stuff(largeStuff, shape);
            largeView.Face();
            large.style.display = DisplayStyle.Flex;
            largeView.Show(shape);
            largeView.Pick(-1);
            (largeView.Apart, largeView.Measuring) = (split && shape.bodies.Count > 1, measure);
            FillLargeList();
            largeSeen = default;
            TickLarge();
        }

        /// <summary>Um elemento por linha, com o número, as medidas e de que é feito. Clicar mostra-o sozinho.</summary>
        void FillLargeList()
        {
            largeRows.Clear();
            largeList.Clear();
            makerPlaces.Clear();
            makersShown = 0;
            makers = new ShapeMakers(game, PieceBits.Of(largeShape));
            bool some = largeView.Bits.Count > 1;
            largeList.style.display = some ? DisplayStyle.Flex : DisplayStyle.None;
            largeBox.style.width = largeView.view.style.width.value.value + 22 + (some ? LargeRow + 10 : 0);
            if (!some) return;
            for (int i = 0; i < largeView.Bits.Count; i++)
            {
                int ii = i;
                var b = largeView.Bits[i];
                var row = Tap("large-bit-" + i, () => largeView.Pick(largeView.Only == ii ? -1 : ii), Slab, SlabOver, 6);
                (row.style.flexDirection, row.style.alignItems, row.style.height, row.style.marginBottom, row.style.paddingLeft, row.style.flexShrink) = (FlexDirection.Row, Align.Center, 60, 4, 6, 0);
                row.RegisterCallback<PointerEnterEvent>(_ => largeView.Point(ii));
                row.RegisterCallback<PointerLeaveEvent>(_ => largeView.Point(-1));
                var number = Big((i + 1).ToString(), 18, Faint);
                (number.style.width, number.style.flexShrink) = (22, 0);
                row.Add(number);
                var pic = Bare(thumbs.Piece("elemento" + PieceBits.Of(largeShape).id + "-" + i, b.shape));
                (pic.style.width, pic.style.height, pic.style.flexGrow, pic.style.flexShrink, pic.style.marginRight) = (62, 52, 0, 0, 6);
                row.Add(pic);
                var words = Ui.Box();
                (words.style.flexGrow, words.style.flexShrink, words.style.flexBasis, words.style.alignItems) = (1, 1, 0, Align.FlexStart);
                var s = b.size * 100;
                string N(float v) => v.ToString(v < 10 ? "0.#" : "0", Pt);
                words.Add(Big($"{N(s.x)} × {N(s.z)} × {N(s.y)} cm", 17));
                words.Add(Say(string.Join(", ", PieceView.Of(b.shape).Select(m => m.ToString()).Concat(PieceView.Paint(b.shape).Select(p => Paints.Name(p).ToLower()))), 16, Faint));
                row.Add(words);
                var place = Ui.Box();
                (place.style.flexShrink, place.style.marginRight) = (0, 6);
                place.Add(MakerButton(i, 40, 44));
                makerPlaces.Add(place);
                row.Add(place);
                words.tooltip = "Largura × comprimento × altura. Clica para o ver sozinho";
                largeRows.Add(row);
                largeList.Add(row);
            }
        }

        const int LargeRow = 320;
        ShapeMakers makers;
        readonly List<VisualElement> makerPlaces = new List<VisualElement>();
        int makersShown;

        /// <summary>O botão para a máquina que fez este elemento. Sem máquina, diz porquê ao passar o rato.</summary>
        VisualElement MakerButton(int i, float wide, float tall)
        {
            var f = makers.of[i];
            bool gone = f?.machine == null || f.machine.removed;
            var b = Tap("large-maker-" + i, () => { var m = f.machine; if (m.removed) return; CloseLarge(); GoTo(m); }, Inset, GoldOver, 5, !gone);
            (b.style.width, b.style.height, b.style.flexShrink) = (wide, tall, 0);
            b.tooltip = f == null ? "À procura da máquina" : f.bought ? "Comprado: não vem de nenhuma máquina" : gone ? "Nenhuma máquina desta fábrica faz esta forma" : "Ir para a máquina que o fez: " + NameOf(f.machine);
            b.Add(new Icon(f != null && f.bought ? "truck" : "arm", 20));
            return b;
        }

        /// <summary>Cada botão aparece assim que se sabe a máquina.</summary>
        void TickMakers()
        {
            if (makers == null) return;
            makers.Step(3);
            for (; makersShown < makerPlaces.Count && makers.of[makersShown] != null; makersShown++)
            {
                makerPlaces[makersShown].Clear();
                makerPlaces[makersShown].Add(MakerButton(makersShown, 40, 44));
            }
            if (makerPlaces.Count == 0 && makersShown == 0 && makers.of[0] != null) { makersShown = 1; FillLargeTools(); }
        }

        void FillLargeTools()
        {
            largeTools.Clear();
            void Tool(string id, string icon, string text, string tip, bool on, System.Action click)
            {
                var b = Choice(id, on, () => { click(); TickLarge(); }, Slab, SlabOver, 34, 12, 5);
                (b.style.marginRight, b.tooltip) = (8, tip);
                b.Add(Mark(icon, 17, 7));
                b.Add(Say(text, 17));
                largeTools.Add(b);
            }
            if (largeView.Only >= 0) Tool("large-all", "back", "Ver todos", "Volta à peça inteira", false, () => largeView.Pick(-1));
            else if (largeView.Bits.Count > 1) Tool("large-split", "join", "Separar", "Afasta os elementos uns dos outros", largeView.Apart, () => largeView.Apart = !largeView.Apart);
            // Uma peça de um só elemento não tem lista: o botão fica aqui.
            if (largeView.Bits.Count == 1 && makers?.of[0]?.machine is Machine made && !made.removed)
                Tool("large-maker-0", "arm", "Ver máquina", "Ir para a máquina que a fez: " + NameOf(made), false, () => { CloseLarge(); GoTo(made); });
            Tool("large-measure", "ruler", "Medir", "Clica em dois pontos da peça para saber a distância", largeView.Measuring, () => largeView.Measuring = !largeView.Measuring);
        }

        string LargeWords()
        {
            if (!largeView.Measuring) return "";
            if (largeView.Picks == 0) return "Clica no primeiro ponto";
            if (largeView.Picks == 1) return "Clica no segundo ponto";
            var d = largeView.Between;
            var parts = new List<string>();
            foreach (var (name, v) in new[] { ("Largura", d.x), ("Comprimento", d.z), ("Altura", d.y) }) if (Mathf.Abs(v) >= 0.0005f) parts.Add($"{name} {PieceView.Cm(Mathf.Abs(v))}");
            string all = parts.Count > 1 ? string.Join(" · ", parts) : "Clica para medir outra";
            return largeView.Apart ? all + "\nMedida com a peça junta" : all;
        }

        void CloseLarge()
        {
            if (!LargeOpen) return;
            (largeShape, makers) = (null, null);
            largeView.Hide();
            large.style.display = DisplayStyle.None;
        }

        void TickLarge()
        {
            if (!LargeOpen) return;
            largeView.Show(largeShape);
            TickMakers();
            var now = (largeView.Only, largeView.Over, largeView.Apart, largeView.Measuring, largeView.Picks + 1, largeView.Between);
            if (now.Equals(largeSeen)) return;
            bool tools = (now.Item1, now.Item3, now.Item4) != (largeSeen.Item1, largeSeen.Item3, largeSeen.Item4) || largeSeen.Item5 == 0;
            largeSeen = now;
            if (tools) FillLargeTools();
            largeSay.text = LargeWords();
            largeSay.style.display = largeSay.text != "" ? DisplayStyle.Flex : DisplayStyle.None;
            for (int i = 0; i < largeRows.Count; i++) Border(largeRows[i], 2, largeView.Only == i ? Gold : largeView.Over == i ? Faint : Color.clear);
            if (tools && largeView.Only >= 0) largeList.ScrollTo(largeRows[largeView.Only]);
        }

        void BuildLarge()
        {
            large = Ui.Box("layer", "dk");
            large.name = "large";
            large.pickingMode = PickingMode.Position;
            large.style.backgroundColor = new Color(0.03f, 0.05f, 0.08f, 0.6f);
            large.style.alignItems = Align.Center;
            large.style.justifyContent = Justify.Center;
            // Clicar fora da janela fecha-a.
            large.RegisterCallback<ClickEvent>(e => { if (e.target == large) CloseLarge(); });
            root.Insert(root.IndexOf(factoryUi) + 1, large);

            // Cabe no ecrã, com lugar para o título e os materiais.
            int w = Mathf.RoundToInt(Mathf.Clamp(root.layout.width - 160 - LargeRow, 400, 960)), h = Mathf.RoundToInt(Mathf.Clamp(root.layout.height - 230, 260, 640));
            var box = largeBox = Ui.Box("panel", "dk");
            box.name = "large-box";
            box.style.position = Position.Relative;
            box.style.width = w + 22;
            // Sem isto, a coluna dos pedidos via-se por baixo dos botões.
            box.style.backgroundColor = new Color(35 / 255f, 38 / 255f, 43 / 255f);
            box.style.paddingLeft = box.style.paddingRight = box.style.paddingTop = box.style.paddingBottom = 10;
            var top = Ui.Box("row");
            top.style.height = 38;
            top.style.marginBottom = 6;
            top.style.flexShrink = 0;
            top.Add(largeName = Ui.Text("", "orders-name"));
            largeName.style.flexGrow = 1;
            void Tool(string name, string icon, string say, System.Action press)
            {
                var b = Ui.IconButton(icon, null, press, 18, "ws-small");
                b.name = name;
                b.tooltip = say;
                top.Add(b);
            }
            top.Add(largeTools = Line());
            Tool("large-out", "minus", "Afastar", () => largeView.Closer(-3));
            Tool("large-in", "plus", "Aproximar", () => largeView.Closer(3));
            Tool("large-face", "undo", "Voltar à vista do princípio", () => largeView.Face());
            Tool("large-close", "x", "Fechar (Esc)", CloseLarge);
            box.Add(top);
            largeView = new PieceView("large-view", "Peça do pedido em grande", w, h, 1.15f).Examining();
            largeView.view.style.width = w;
            var middle = Line();
            middle.style.alignItems = Align.FlexStart;
            middle.Add(largeView.view);
            largeView.view.style.flexShrink = 0;
            largeList = Scroll();
            (largeList.name, largeList.style.width, largeList.style.height, largeList.style.marginLeft, largeList.style.flexShrink) = ("large-list", LargeRow, h, 10, 0);
            middle.Add(largeList);
            box.Add(middle);
            // O que falta fazer para medir, e depois quanto é em cada direção.
            largeSay = Ui.Text("", "ws-dim");
            (largeSay.name, largeSay.style.fontSize, largeSay.style.left, largeSay.style.top, largeSay.style.whiteSpace, largeSay.pickingMode) = ("large-say", 17, Length.Percent(50), 26, WhiteSpace.Normal, PickingMode.Ignore);
            largeView.view.Add(largeSay);
            box.Add(largeStuff = Ui.Box("ws-look-of"));
            large.Add(box);
        }
    }
}
