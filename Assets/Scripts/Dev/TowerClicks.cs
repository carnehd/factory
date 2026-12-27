using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O pedido da torre de formas nos menus (-parte torre).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator TowerClicks()
        {
            var g = Game.I;
            var o = g.orders.Current;
            g.simSpeed = 0;
            Check(o.title == ShapesTower.Title, "a torre é o pedido atual: " + o.title);
            g.hud.OpenOrders(0);
            yield return Wait(1.2f);
            Shot("pedidos");
            yield return Wait(0.4f);
            int n = o.parts.Length + o.stages.Length;
            for (int i = 0; i < n; i++)
            {
                yield return ClickUi("order-part-" + i);
                yield return Wait(0.25f);
                string how = Root.Q<Label>("orders-how")?.text ?? "", want = i < o.parts.Length ? o.partHints[i] : o.stageHints[i - o.parts.Length];
                Check(how.Contains(want), $"receita à vista: {Root.Q("orders-hero").Q<Label>(className: "orders-name").text}");
                if (i is 1 or 5 or 8 or 17 or 25) { Shot("coluna_" + i); yield return Wait(0.3f); }
            }
            yield return ClickUi("order-part-1");
            yield return ClickUi("order-draw");
            yield return Wait(0.8f);
            Check(g.workshop.IsOpen, "desenhar abre a Oficina");
            yield return ClickUi("ws-order");
            yield return Wait(1);
            Shot("oficina_lista");
            yield return Wait(0.3f);
            Check(Seen(Root.Q("ws-want-0")), "a lista do pedido abre na Oficina");
            yield return ClickUi("ws-want-0");
            yield return Wait(1);
            Shot("oficina_torre");
            yield return Wait(0.3f);
            var view = Root.Q("ws-look-view");
            for (int k = 0; k < 4; k++)
            {
                yield return Drag(ScreenOf(view), new Vector2(110, k == 0 ? -20 : 0));
                yield return Wait(0.4f);
                Shot("volta_" + k);
                yield return Wait(0.3f);
            }
        }
    }
}
