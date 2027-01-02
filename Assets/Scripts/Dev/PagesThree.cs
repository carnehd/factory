using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Pedidos: a fila, o pedido aberto e o quadro do canto (-parte menus3).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator PagesThree()
        {
            var g = Game.I;
            g.simSpeed = 0;
            Dev.GameCheck.SetMoney(60000);
            g.build.SetMode(BuildMode.Select);
            yield return MoveTo(new Vector2(Screen.width * 0.5f, Screen.height * 0.6f));
            yield return Wait(0.3f);
            Check(Seen(Root.Q("board")) && Seen(Root.Q("board-more")), "o quadro do pedido está no canto");
            Shot("quadro");
            yield return Wait(0.3f);
            yield return ClickUi("board-more");
            yield return Wait(0.6f);
            Check(Seen(Root.Q("board-part-0")), "a seta do pedido abre as peças");
            Shot("quadro_detalhes");
            yield return Wait(0.3f);
            yield return ClickUi("board-more");
            yield return Wait(0.6f);
            Check(!Seen(Root.Q("board-part-0")) && Root.Q("board").worldBound.height < 125, "e fecha-as: fica só o pedido");
            Shot("quadro_fechado");
            yield return Wait(0.3f);
            yield return ClickUi("bar-orders");
            yield return Wait(0.4f);
            foreach (string bar in new[] { "bar-machines", "bar-belts", "bar-store", "bar-space", "bar-orders" })
            {
                yield return ClickUi(bar);
                yield return Wait(0.4f);
                int before = g.hud.stripsMade;
                yield return Wait(0.25f);
                Check(g.hud.stripsMade == before, bar + ": a fila não se refaz sozinha: " + (g.hud.stripsMade - before));
            }
            if (!g.hud.OrdersOpen) { yield return ClickUi("bar-orders"); yield return Wait(0.4f); }
            Check(g.hud.OrdersOpen && Seen(Root.Q("order-tile-0")) && Root.Q("order-tile-0").ClassListContains("on"), "a fila dos pedidos abre com o de agora marcado");
            Shot("pedidos_fila");
            int made = g.hud.stripsMade;
            yield return Wait(0.3f);
            Check(g.hud.stripsMade == made, "a fila aberta não se refaz sozinha: " + (g.hud.stripsMade - made));
            yield return ClickUi("order-tile-1");
            yield return Wait(0.6f);
            Check(Seen(Root.Q("orders-close")) && Root.Q("order-draw") == null, "clicar num cartão abre esse pedido, que ainda não se pode desenhar");
            Shot("pedido_a_seguir");
            yield return Wait(0.3f);
            yield return ClickUi("orders-close");
            yield return Wait(0.3f);
            Check(Seen(Root.Q("order-tile-0")), "o X volta à fila");
            yield return ClickUi("order-tile-0");
            yield return Wait(1);
            Check(Seen(Root.Q("order-skip")), "o de agora deixa passar à frente");
            Shot("pedido_agora");
            yield return Wait(0.3f);
            yield return ClickUi("orders-measure");
            yield return Wait(0.6f);
            Shot("pedido_medidas");
            yield return Wait(0.3f);
            g.hud.CloseOrders();
            g.orders.Bring("Roda com eixo");
            g.hud.OpenOrders(0);
            yield return Wait(1);
            Shot("pedido_duas_pecas");
            yield return Wait(0.3f);
            yield return ClickUi("order-part-1");
            yield return Wait(0.6f);
            Shot("pedido_peca_2");
            yield return Wait(0.3f);
            g.hud.CloseOrders();
            g.hud.OpenOrders(1);
            yield return Wait(0.5f);
            Shot("pedidos_feitos");
            yield return Wait(0.3f);
            g.hud.CloseOrders();
        }
    }
}
