using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>A lupa do pedido: a peça em grande no centro do ecrã. Arrasta-se para a rodar para qualquer lado, e a roda do rato aproxima-a.</summary>
    public sealed partial class Hud
    {
        VisualElement large, largeStuff;
        Label largeName;
        PieceView largeView;
        PartShape largeShape;
        public bool LargeOpen => largeShape != null;
        public PieceView LargeView => largeView;

        void OpenLarge(string name, PartShape shape)
        {
            if (large == null) BuildLarge();
            largeShape = shape;
            largeName.text = name;
            largeStuff.Clear();
            PieceView.Stuff(largeStuff, shape);
            largeView.Face();
            large.style.display = DisplayStyle.Flex;
        }

        void CloseLarge()
        {
            if (!LargeOpen) return;
            largeShape = null;
            largeView.Hide();
            large.style.display = DisplayStyle.None;
        }

        void TickLarge() { if (LargeOpen) largeView.Show(largeShape); }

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
            int w = Mathf.RoundToInt(Mathf.Clamp(root.layout.width - 160, 400, 960)), h = Mathf.RoundToInt(Mathf.Clamp(root.layout.height - 230, 260, 640));
            var box = Ui.Box("panel", "dk");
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
            Tool("large-out", "minus", "Afastar", () => largeView.Closer(-3));
            Tool("large-in", "plus", "Aproximar", () => largeView.Closer(3));
            Tool("large-face", "undo", "Voltar à vista do princípio", () => largeView.Face());
            Tool("large-close", "x", "Fechar (Esc)", CloseLarge);
            box.Add(top);
            largeView = new PieceView("large-view", "Peça do pedido em grande", w, h, 1.15f);
            largeView.view.style.width = w;
            box.Add(largeView.view);
            box.Add(largeStuff = Ui.Box("ws-look-of"));
            large.Add(box);
        }
    }
}
