using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using H = Factory.Hud;

namespace Factory
{
    /// <summary>
    /// O que o pedido quer: uma lista estreita dos componentes, e a janela de um deles em grande, que se roda, se aproxima e tem medidas.
    /// Ficam à vista até se fecharem no X.
    /// </summary>
    public sealed partial class Workshop
    {
        sealed class Piece { public string id, name; public PartShape shape; public RawKind? raw; }

        VisualElement wantBox, lookBox, lookOf;
        PieceView look;
        ScrollView wantList;
        Label lookName;
        bool wantOpen;
        /// <summary>O componente que está em grande, ou -1.</summary>
        int looking = -1;
        string wantKey, lookKey, wantOrder;
        Vector2? lookMove;

        void BuildWanted()
        {
            orderCard.tooltip = "Ver o que o pedido quer";
            orderCard.RegisterCallback<ClickEvent>(_ =>
            {
                if (Wanted(game.orders.Current).Count > 1) wantOpen = true; else LookAt(0);
                ShowWanted();
            });

            wantBox = Pane("ws-want", H.Panel, D(10));
            H.Place(wantBox, null, Side, ByResult, null, 166);
            Pad(wantBox, 4);
            wantBox.Add(Titled("O pedido", "ws-want-close", "Esconder a lista", () => { wantOpen = false; ShowWanted(); }));
            wantBox.Add(wantList = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            wantList.AddToClassList("ws-want-list");
            wantBox.style.display = DisplayStyle.None;
            ui.Add(wantBox);

            lookBox = Pane("ws-look", H.Panel, D(10));
            H.Place(lookBox, null, Side, ByResult, null, 280);
            Pad(lookBox, 5);
            var top = Row();
            top.AddToClassList("ws-look-head");
            // Pega-se pelo título para a tirar da frente da máquina.
            top.pickingMode = PickingMode.Position;
            top.RegisterCallback<PointerDownEvent>(e => { if (e.target != top) return; lookMove = (Vector2)e.position - lookBox.layout.position; top.CapturePointer(e.pointerId); });
            top.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!(lookMove is Vector2 from)) return;
                Vector2 at = (Vector2)e.position - from, room = ui.layout.size - lookBox.layout.size;
                lookBox.style.right = StyleKeyword.Auto;
                lookBox.style.left = Mathf.Clamp(at.x, 0, Mathf.Max(0, room.x));
                lookBox.style.top = Mathf.Clamp(at.y, 0, Mathf.Max(0, room.y));
            });
            top.RegisterCallback<PointerUpEvent>(e => { lookMove = null; top.ReleasePointer(e.pointerId); });
            top.RegisterCallback<PointerCaptureOutEvent>(_ => lookMove = null);
            top.style.height = 20;
            top.Add(lookName = H.Cut(H.Say("", D(32))));
            (lookName.style.flexGrow, lookName.style.flexShrink, lookName.style.marginLeft) = (1, 1, 5);
            top.Add(Little("ws-look-reset", "undo", "Voltar à vista do princípio", () => look.Face()));
            top.Add(Little("ws-look-close", "x", "Fechar", () => { LookAt(-1); ShowWanted(); }));
            lookBox.Add(top);
            look = new PieceView("ws-look-view", "Peça em grande", 270, 210);
            lookBox.Add(look.view);
            lookBox.Add(lookOf = Ui.Box("ws-look-of"));
            lookBox.style.display = DisplayStyle.None;
            ui.Add(lookBox);
        }

        /// <summary>À esquerda do cartão do resultado.</summary>
        static readonly float ByResult = Side + D(336) + 6;

        static void Pad(VisualElement e, float by) => e.style.paddingLeft = e.style.paddingRight = e.style.paddingTop = e.style.paddingBottom = by;

        static Knob Little(string id, string icon, string say, Action click)
        {
            var b = Btn(id, icon, null, click, 19, 0, 0, 11);
            (b.style.width, b.back, b.tooltip) = (19, Color.clear, say);
            return b.Paint();
        }

        static VisualElement Titled(string title, string id, string say, Action close)
        {
            var head = Row();
            (head.style.height, head.style.marginBottom) = (20, 3);
            var l = H.Cut(H.Say(title, D(28)));
            (l.style.flexGrow, l.style.flexShrink, l.style.marginLeft) = (1, 1, 5);
            head.Add(l);
            head.Add(Little(id, "x", say, close));
            return head;
        }

        /// <summary>Uma linha de uma lista de peças: a imagem e o nome.</summary>
        static Knob Listed(string id, VisualElement pic, string name, Action click)
        {
            var b = new Knob(click, D(8)) { name = id, tooltip = name, lit = Chosen, litInk = H.Gold };
            (b.style.height, b.style.marginBottom, b.style.justifyContent) = (27, 2, Justify.FlexStart);
            var room = Ui.Box();
            (room.style.width, room.style.height, room.style.flexShrink, room.style.marginRight, room.style.marginLeft) = (30, 23, 0, 4, 2);
            room.Add(Pictured(pic, 0, 0, 0, 0));
            b.Add(room);
            b.Add(b.label = H.Cut(H.Say(name, D(25))));
            b.label.style.unityTextAlign = TextAnchor.MiddleLeft;
            (b.label.style.flexGrow, b.label.style.flexShrink) = (1, 1);
            return b;
        }

        /// <summary>O objeto do pedido e, a seguir, as peças e os passos da montagem dele. Num projeto, as peças que o fazem.</summary>
        List<Piece> Wanted(Order o)
        {
            var all = new List<Piece>();
            if (o.project != null)
            {
                foreach (var p in game.orders.projectParts) all.Add(new Piece { id = p.title, name = p.part, shape = p.target, raw = p.raw });
                return all;
            }
            all.Add(new Piece { id = o.title, name = o.title, shape = o.target, raw = o.parts == null ? o.raw : (RawKind?)null });
            if (o.parts != null) for (int i = 0; i < o.parts.Length; i++) all.Add(new Piece { id = o.title + (o.stages != null ? "p" : "") + i, name = o.partNames[i], shape = o.parts[i], raw = o.partRaws[i] });
            if (o.stages != null) for (int i = 0; i < o.stages.Length; i++) all.Add(new Piece { id = o.title + "m" + i, name = o.stageNames[i], shape = o.stages[i] });
            return all;
        }

        void LookAt(int i)
        {
            if (looking < 0 && i >= 0) look.Face();
            looking = i;
        }

        void HideLook() => look?.Hide();

        /// <summary>Chamado sempre, com a Oficina aberta. Só refaz o que mudou.</summary>
        void ShowWanted()
        {
            var o = game.orders.Current;
            if (wantOrder != o.title)
            {
                wantOrder = o.title;
                if (looking >= 0) looking = 0;
            }
            var all = wantOpen || looking >= 0 ? Wanted(o) : null;
            bool list = wantOpen && all.Count > 1;
            wantBox.style.display = list ? DisplayStyle.Flex : DisplayStyle.None;
            // Ao lado da lista, a não ser que já a tenham arrastado.
            if (lookBox.style.left.keyword is StyleKeyword.Null or StyleKeyword.Auto) lookBox.style.right = ByResult + (list ? 171 : 0);
            if (list)
            {
                wantBox.style.maxHeight = Mathf.Max(200, Mathf.Min(ui.layout.height - 300, RightEnd - Side));
                if (wantKey != o.title)
                {
                    wantKey = o.title;
                    wantList.Clear();
                    for (int i = 0; i < all.Count; i++)
                    {
                        int n = i;
                        wantList.Add(Listed("ws-want-" + i, game.hud.Thumbs.Part(all[i].id, all[i].shape), all[i].name, () => { LookAt(looking == n ? -1 : n); ShowWanted(); }));
                    }
                }
                int row = 0;
                foreach (var b in wantList.Children()) ((Knob)b).On = row++ == looking;
            }
            bool big = looking >= 0;
            lookBox.style.display = big ? DisplayStyle.Flex : DisplayStyle.None;
            if (!big) { HideLook(); return; }
            looking = Mathf.Min(looking, all.Count - 1);
            var now = all[looking];
            if (lookKey != o.title + looking)
            {
                lookKey = o.title + looking;
                lookName.text = now.name;
                ShowStuff(now);
            }
            look.Show(now.shape);
        }

        /// <summary>De que é feita e de que cor. Numa montagem, quanto há de cada material.</summary>
        void ShowStuff(Piece p)
        {
            lookOf.Clear();
            PieceView.Stuff(lookOf, p.shape);
            if (!(p.raw is RawKind k)) return;
            var raw = game.hud.Thumbs.Raw(k);
            raw.AddToClassList("ws-look-raw");
            PieceView.Chip(lookOf, raw, $"Vem de: {k.ToString().ToLower()}");
        }
    }
}
