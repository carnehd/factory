using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>A lupa do pedido, com o rato (-parte lupa).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator LargeClicks()
        {
            var g = Game.I;
            g.simSpeed = 0;
            g.hud.OpenOrders(0);
            yield return Wait(1);
            var thumbs = (Thumbs)typeof(Hud).GetField("thumbs", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(g.hud);
            // A mesma fotografia, antes e depois de haver uma peça em grande.
            Color32[] Photo(string id)
            {
                var rt = thumbs.Part(id, g.orders.Current.parts[2]).style.backgroundImage.value.renderTexture;
                var was = RenderTexture.active;
                RenderTexture.active = rt;
                var t = new Texture2D(rt.width, rt.height);
                t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                RenderTexture.active = was;
                var all = t.GetPixels32();
                Object.Destroy(t);
                return all;
            }
            Photo("ensaio-antes");
            yield return Wait(4);
            var before = Photo("ensaio-antes");
            yield return ClickUi("orders-zoom");
            yield return Wait(0.5f);
            var box = Root.Q("large-box");
            var all = Root.Q("large").worldBound;
            Check(g.hud.LargeOpen && Seen(box), "a lupa abre a peça em grande");
            Check((box.worldBound.center - all.center).magnitude < 3 && box.worldBound.yMin >= 0 && box.worldBound.yMax <= all.yMax, $"fica ao centro e cabe no ecrã ({box.worldBound.width:0} × {box.worldBound.height:0} em {all.width:0} × {all.height:0})");
            Shot("lupa");
            Photo("ensaio-depois");
            yield return Wait(4);
            var after = Photo("ensaio-depois");
            int off = 0, drawn = 0;
            for (int i = 0; i < before.Length; i++) { if (before[i].a > 0) drawn++; if (Mathf.Abs(before[i].a - after[i].a) + Mathf.Abs(before[i].r - after[i].r) > 24) off++; }
            Check(drawn > 1000 && off < drawn / 200, $"com a peça em grande aberta, a fotografia de outra peça sai igual ({off} pontos diferentes em {drawn})");
            yield return Wait(0.3f);
            var view = g.hud.LargeView;
            var was = view.Turn;
            float eye = Camera.main.transform.position.sqrMagnitude;
            yield return Drag(ScreenOf(view.view), new Vector2(220, 0));
            yield return Wait(0.2f);
            Check(Quaternion.Angle(was, view.Turn) > 60, $"arrastar para o lado roda-a ({Quaternion.Angle(was, view.Turn):0}°)");
            was = view.Turn;
            yield return Drag(ScreenOf(view.view), new Vector2(0, 170));
            yield return Wait(0.2f);
            Check(Quaternion.Angle(was, view.Turn) > 45, $"arrastar para cima e para baixo também ({Quaternion.Angle(was, view.Turn):0}°)");
            Shot("lupa_rodada");
            yield return Wait(0.3f);
            float zoom = view.Zoom;
            yield return ClickUi("large-in");
            Check(view.Zoom > zoom * 1.3f, $"aproximar ({view.Zoom:0.0} ×)");
            Shot("lupa_perto");
            yield return Wait(0.3f);
            using (var e = WheelEvent.GetPooled(new Event { type = EventType.ScrollWheel, delta = new Vector2(0, -3), mousePosition = view.view.worldBound.center }))
            {
                zoom = view.Zoom;
                e.target = view.view;
                view.view.SendEvent(e);
            }
            yield return Wait(0.2f);
            Check(view.Zoom > zoom, $"a roda do rato aproxima ({view.Zoom:0.0} ×)");
            Check(Mathf.Approximately(eye, Camera.main.transform.position.sqrMagnitude), "a fábrica por trás não se mexe");
            yield return ClickUi("large-face");
            Check(view.Zoom == view.first, "volta à vista do princípio");
            yield return ClickUi("large-close");
            Check(!g.hud.LargeOpen && !Seen(box) && g.hud.OrdersOpen, "o X fecha e a coluna Pedidos fica");
            yield return ClickUi("order-part-3");
            yield return Wait(0.3f);
            yield return ClickUi("orders-zoom");
            yield return Wait(0.4f);
            Check(g.hud.LargeOpen && box.Q<Label>(className: "orders-name").text == g.orders.Current.partNames[3], "com uma peça escolhida, abre essa peça");
            Shot("lupa_anel");
            yield return Wait(0.3f);
            g.hud.Back();
            yield return Wait(0.2f);
            Check(!g.hud.LargeOpen && g.hud.OrdersOpen, "o Esc fecha só a lupa");
        }
    }
}
