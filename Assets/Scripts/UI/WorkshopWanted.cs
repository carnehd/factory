using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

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

            wantBox = Ui.Box("panel", "dk", "ws-want-box");
            wantBox.name = "ws-want";
            var head = Ui.Box("row", "ws-want-head");
            head.Add(Ui.Text("Componentes", "ws-want-title"));
            var off = Ui.IconButton("x", null, () => { wantOpen = false; ShowWanted(); }, 14, "ws-small");
            off.name = "ws-want-close";
            off.tooltip = "Esconder a lista";
            head.Add(off);
            wantBox.Add(head);
            wantBox.Add(wantList = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            wantList.AddToClassList("ws-want-list");
            wantBox.style.display = DisplayStyle.None;
            ui.Add(wantBox);

            lookBox = Ui.Box("panel", "dk", "ws-look");
            lookBox.name = "ws-look";
            var top = Ui.Box("row", "ws-look-head");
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
            top.Add(lookName = Ui.Text("", "ws-tech-name"));
            var tools = Ui.Box("row");
            var back = Ui.IconButton("undo", null, () => look.Face(), 15, "ws-small");
            back.name = "ws-look-reset";
            back.tooltip = "Voltar à vista do princípio";
            tools.Add(back);
            var close = Ui.IconButton("x", null, () => { LookAt(-1); ShowWanted(); }, 15, "ws-small");
            close.name = "ws-look-close";
            close.tooltip = "Fechar";
            tools.Add(close);
            top.Add(tools);
            lookBox.Add(top);
            look = new PieceView("ws-look-view", "Peça em grande", 364, 300);
            lookBox.Add(look.view);
            lookBox.Add(lookOf = Ui.Box("ws-look-of"));
            lookBox.style.display = DisplayStyle.None;
            ui.Add(lookBox);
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
            if (list)
            {
                wantBox.style.maxHeight = Mathf.Max(200, ui.layout.height - 300);
                if (wantKey != o.title)
                {
                    wantKey = o.title;
                    wantList.Clear();
                    for (int i = 0; i < all.Count; i++)
                    {
                        int n = i;
                        var b = Ui.Button("", () => { LookAt(looking == n ? -1 : n); ShowWanted(); }, "ws-want-row");
                        b.name = "ws-want-" + i;
                        b.tooltip = all[i].name;
                        var pic = game.hud.Thumbs.Part(all[i].id, all[i].shape);
                        pic.AddToClassList("ws-want-pic");
                        b.Add(pic);
                        b.Add(Ui.Text(all[i].name));
                        wantList.Add(b);
                    }
                }
                int row = 0;
                foreach (var b in wantList.Children()) b.EnableInClassList("on", row++ == looking);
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
