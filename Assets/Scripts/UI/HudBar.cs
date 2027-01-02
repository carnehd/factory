using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>A barra de baixo e a faixa que se abre por cima dela, com o que se pode pôr ou mudar.</summary>
    public sealed partial class Hud
    {
        enum Strip { None, Machines, Belts, Store, Space, Orders, Change, Exit, Booth, Pump, Turn, More, Sign }
        static bool IsGroup(Strip s) => (s >= Strip.Machines && s <= Strip.Orders) || s == Strip.More;

        VisualElement barBox, stripBox;
        readonly Dictionary<Strip, Button> groupButtons = new Dictionary<Strip, Button>();
        Label alert;
        Strip strip, overGroup, quiet;
        bool pinned, visited;
        float overSince, leftAt;

        void BuildBar(VisualElement bottom)
        {
            bottom.Add(stripBox = Ui.Box("panel", "dk", "strip"));
            bottom.Add(barBox = Ui.Box("panel", "dk", "cards"));
            stripBox.style.display = DisplayStyle.None;
            stripBox.name = "strip";
            Button Add(string id, VisualElement pic, string icon, string name, Action click)
            {
                var b = Ui.Button("", click, "card");
                b.name = id;
                if (pic != null) { pic.AddToClassList("card-pic"); b.Add(pic); }
                else b.Add(new Icon(icon, 30));
                b.Add(Ui.Text(name, "card-name"));
                b.Add(Ui.Text((cards.Count + 1).ToString(), "card-key"));
                if (cards.Count < 6) b.style.marginRight = 9;
                barBox.Add(Ui.Narrow(b));
                cards.Add(b);
                return b;
            }
            var arm = new MachineBlueprint { name = "Cartão", id = "cartao" };
            arm.steps.Add(new ToolStep { type = ToolType.Lamina });
            groupButtons[Strip.Machines] = Add("bar-machines", thumbs.Machine(arm, true), null, "Máquinas", () => Press(1));
            groupButtons[Strip.Belts] = Add("bar-belts", thumbs.Belt(ConveyorKind.Borracha), null, "Tapetes", () => Press(2));
            groupButtons[Strip.Store] = Add("bar-store", null, "shelf", "Armazém", () => Press(3));
            groupButtons[Strip.Space] = Add("bar-space", null, "floor", "Espaço", () => Press(4));
            groupButtons[Strip.Orders] = Add("bar-orders", null, "list", "Pedidos", () => Press(5));
            Add("bar-material", null, "truck", "Material", () => Press(6));
            groupButtons[Strip.More] = Add("bar-more", null, "more", "Mais", () => Press(7));
            groupButtons[Strip.More].Add(alert = Ui.Text("", "alert"));
        }

        readonly List<Button> cards = new List<Button>();

        /// <summary>As teclas 1 a 7 fazem o mesmo que os cartões.</summary>
        public void Press(int n)
        {
            if (n == 6) Open(opened == Window.Material ? Window.None : Window.Material);
            else PressGroup(n == 7 ? Strip.More : (Strip)n);
        }

        /// <summary>As teclas M e X: pegar em Mover ou em Apagar, ou largá-los.</summary>
        public void Hold(BuildMode m) => Toggle(m);

        /// <summary>O que não tem cartão próprio.</summary>
        void MoreStrip(VisualElement row)
        {
            Button Add(string id, string icon, string name, string key, bool on, Action click)
            {
                var b = Piece(id, null, icon, name, null, () => Take(click));
                if (key != null) b.Add(Ui.Text(key, "piece-key"));
                b.EnableInClassList("on", on);
                row.Add(b);
                return b;
            }
            Add("mode-move", "move", "Mover", "M", game.build.Mode == BuildMode.Move, () => Toggle(BuildMode.Move));
            Add("mode-delete", "trash", "Apagar", "X", game.build.Mode == BuildMode.Delete, () => Toggle(BuildMode.Delete)).AddToClassList("danger");
            Rule(row);
            var all = Add("bar-factory", "factory", "Fábrica", "F", DrawerOpen, ToggleFactory);
            if (problems.Count > 0) { all.AddToClassList("missing"); all.Add(Ui.Text(problems.Count.ToString(), "piece-tag")); }
            Add("bar-parts", "box", "Peças", null, opened == Window.Parts, () => Open(opened == Window.Parts ? Window.None : Window.Parts));
            Add("rail-upgrades", "up", "Melhorias", null, opened == Window.Upgrades, () => Open(opened == Window.Upgrades ? Window.None : Window.Upgrades));
        }

        Strip shiftedFor;

        /// <summary>O quadro do pedido, à direita por baixo do relógio: a largura e a distância à margem.</summary>
        const float BoardWide = 330, BoardRight = 16;

        /// <summary>A faixa e as mensagens chegam-se para o lado do que está aberto.</summary>
        void TickPlaces()
        {
            // O que está aberto à esquerda: a lista da Fábrica ou o painel do que se escolheu.
            float by = DrawerOpen ? DrawerWide + 12 : AboutOpen || BulkOpen ? 312 : 0;
            options.style.marginLeft = by;
            band.style.display = DrawerOpen && band.childCount > 0 && strip == Strip.None && opened == Window.None ? DisplayStyle.Flex : DisplayStyle.None;
            // A faixa abre por cima do cartão dela, para o rato lá chegar sem passar pelos outros.
            if (strip != shiftedFor) { shiftedFor = strip; stripBox.style.marginLeft = StyleKeyword.Null; }
            if (groupButtons.TryGetValue(strip, out var from) && stripBox.layout.width > 1)
            {
                float room = bottomBox.layout.width - stripBox.layout.width, least = by;
                stripBox.style.marginLeft = Filed ? least : Mathf.Max(least, Mathf.Min(barBox.layout.x + from.layout.x, room));
            }
            if (toast.resolvedStyle.display == DisplayStyle.None) return;
            // Com uma página aberta, a mensagem fica por baixo dela, sem tapar os botões.
            if (opened is not (Window.None or Window.Add) && window.layout.height > 1)
            {
                // O pedido está encostado à barra: aí, fica por cima.
                (toast.style.top, toast.style.left) = (opened == Window.Order ? Mathf.Max(90, window.layout.yMin - toast.layout.height - 10) : window.layout.yMax + 10, factoryUi.layout.width / 2);
                return;
            }
            // Por baixo do pedido, ao meio do que está livre.
            bool here = opened is Window.None or Window.Add && !MenuOpen && !game.workshop.IsOpen && !PageOpen && (walkUi == null || walkUi.resolvedStyle.display == DisplayStyle.None);
            toast.style.top = here ? new StyleLength(90) : new StyleLength(StyleKeyword.Null);
            float middle = by > 0 ? (by + 24 + factoryUi.layout.width - 340) / 2 : factoryUi.layout.width / 2;
            // Nunca por cima do quadro do pedido.
            if (BoardOn && toast.layout.width > 1) middle = Mathf.Min(middle, factoryUi.layout.width - BoardRight - BoardWide - 12 - toast.layout.width / 2);
            toast.style.left = here ? new StyleLength(middle) : new StyleLength(StyleKeyword.Null);
        }

        void PressGroup(Strip g)
        {
            if (PageOpen) ShowCard(null);
            if (DrawerOpen && g != Strip.More) CloseDrawer();
            if (opened != Window.None) Open(Window.None);
            if (MenuOpen) ShowMenu(false);
            ShowHelp(false);
            quiet = g;
            var build = game.build;
            if (g == Strip.Belts)
            {
                // Os tapetes pegam-se logo, do último tipo usado. Com a fila já fechada, a tecla volta a abri-la, para mudar de tipo.
                bool held = GroupInHand == g;
                if (held && strip == g) { build.SetMode(BuildMode.Select); CloseStrip(); return; }
                if (!held) build.SetMode(BuildMode.Belt);
                beltTab = TabInHand;
                OpenStrip(g, false);
                return;
            }
            if (g == Strip.Orders && strip != g) (ordersTab, ordersPage) = (0, 0);
            bool close = strip == g && pinned;
            if (build.Mode != BuildMode.Select) build.SetMode(BuildMode.Select);
            Let();
            if (close) CloseStrip(); else OpenStrip(g, true);
        }

        /// <summary>Larga o que estiver escolhido na fábrica.</summary>
        void Let()
        {
            game.build.Drop();
            if (shown != null || shownTruck != null || shownZone != null || shownSign != null) ShowCard(null);
        }

        void OpenStrip(Strip s, bool pin)
        {
            if (s == Strip.None) { CloseStrip(); return; }
            (strip, pinned, visited, leftAt) = (s, pin, false, Time.unscaledTime);
            // O Espaço abre no nível que se está a ver.
            if (s == Strip.Space) spacePick = game.build.Mode == BuildMode.Space ? game.build.SpaceStore ? 1 : game.build.SpaceLevel > 0 ? game.build.SpaceLevel + 1 : 0 : game.ViewLevel > 0 ? game.ViewLevel + 1 : spacePick > 1 ? 0 : spacePick;
            if (s == Strip.Store && storeTab == 2 && game.build.Mode == BuildMode.Select && dockPick == null) dockPick = game.warehouse.docks.Find(d => !d.open);
            RefreshStrip();
            RefreshBar();
        }

        void CloseStrip()
        {
            if (strip == Strip.None) return;
            strip = Strip.None;
            stripKey = null;
            stripBox.Clear();
            stripBox.style.display = DisplayStyle.None;
            RefreshBar();
        }

        Strip GroupInHand => game.build.Mode switch
        {
            BuildMode.Machine or BuildMode.Tube or BuildMode.Pump or BuildMode.Bin or BuildMode.Turner or BuildMode.Inspector or BuildMode.Plant or BuildMode.Vat or BuildMode.Checker or BuildMode.Sorter or BuildMode.Rack or BuildMode.Feeder or BuildMode.Gear => Strip.Machines, BuildMode.Sense => Sense.OnBelt(game.build.SenseInHand) ? Strip.Belts : Strip.Machines, BuildMode.Belt or BuildMode.Lift or BuildMode.Cross or BuildMode.Oval or BuildMode.Load or BuildMode.Gauge => Strip.Belts, BuildMode.Shelf or BuildMode.Dock or BuildMode.Route => Strip.Store,
            BuildMode.Floor or BuildMode.Space or BuildMode.Mark => Strip.Space, BuildMode.Move or BuildMode.Delete => Strip.More, _ => Strip.None
        };

        void RefreshBar()
        {
            foreach (var g in groupButtons) g.Value.EnableInClassList("on", strip == g.Key || GroupInHand == g.Key && !(strip == Strip.Store && game.build.Mode == BuildMode.Rack));
            if (opened == Window.Order) cards[4].EnableInClassList("on", true);
            cards[5].EnableInClassList("on", opened == Window.Material);
            // Fechada a faixa, o último cartão diz o que dali está a ser usado.
            var more = cards[6];
            bool cut = game.build.Mode == BuildMode.Delete;
            if (DrawerOpen || opened == Window.Upgrades) more.EnableInClassList("on", true);
            more.EnableInClassList("danger", cut);
            more.Q<Label>(className: "card-name").text = cut ? "Apagar" : game.build.Mode == BuildMode.Move ? "Mover" : "Mais";
        }

        static bool Pressing => Mouse.current != null && Mouse.current.leftButton.isPressed;

        /// <summary>Passar o rato por um botão da barra abre a faixa dele. Sair da barra e da faixa fecha-a.</summary>
        void TickBar()
        {
            float now = Time.unscaledTime;
            var over = Strip.None;
            bool inside = false;
            for (var e = Under(); e != null; e = e.parent)
            {
                if (e == barBox || e == stripBox) { inside = true; break; }
                foreach (var g in groupButtons) if (g.Value == e) over = g.Key;
            }
            // Entre os cartões não há nada por trás, mas ainda é a fila.
            if (!inside && strip is Strip.Belts or Strip.Store or Strip.Space or Strip.Orders && Mouse.current != null && root.panel != null)
            {
                var at = Mouse.current.position.ReadValue();
                var p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(at.x, Screen.height - at.y));
                inside = InFile(p);
            }
            if (over != quiet) quiet = Strip.None;
            if (over == Strip.None || over == strip || over == quiet || (pinned && IsGroup(strip)) || opened != Window.None || MenuOpen || Pressing) overGroup = Strip.None;
            else if (over != overGroup) (overGroup, overSince) = (over, now);
            else if (now - overSince > 0.09f)
            {
                Let();
                if (over == Strip.Belts) beltTab = TabInHand;
                if (over == Strip.Orders) (ordersTab, ordersPage) = (0, 0);
                if (over == Strip.Store) storeTab = StoreTabInHand;
                if (over == Strip.Space) spaceTab = SpaceTabInHand;
                OpenStrip(over, false);
                visited = true;
            }
            if (IsGroup(strip) && (!pinned || game.build.Mode != BuildMode.Select))
            {
                // Enquanto se escreve o texto de uma placa, a fila não foge.
                if (inside || Typing) (visited, leftAt) = (true, now);
                else if (visited && now - leftAt > 0.22f) CloseStrip();
                // Começou a usar o que tem na mão: a faixa já não faz falta.
                else if (!visited && Pressing && Under() == null) CloseStrip();
            }
            if (strip == Strip.Booth && shown is Machine { bp: { IsBooth: true } } m && !Pressing && InkKey(m) != stripKey) RefreshStrip();
            if (strip == Strip.Pump && shown is Vat t && !Pressing && TankKey(t) != stripKey) RefreshStrip();
            if (strip == Strip.Store && !Clicking && StoreKey() != stripKey) RefreshStrip();
            if (strip == Strip.Orders && !Clicking && OrdersKey() != stripKey) RefreshStrip();
        }

        /// <summary>O rato está na fila, contando os cantos entre as linhas dela: ir de um cartão a uma escolha por cima não a fecha.</summary>
        bool InFile(Vector2 p)
        {
            Vector2 low = Vector2.one * float.MaxValue, high = -low;
            foreach (var row in stripBox.Children())
                foreach (var part in row.pickingMode == PickingMode.Ignore ? row.Children() : new[] { row }) (low, high) = (Vector2.Min(low, part.worldBound.min), Vector2.Max(high, part.worldBound.max));
            return p.x > low.x - 20 && p.x < high.x + 20 && p.y > low.y - 20 && p.y < high.y + 20;
        }

        // ---------- O que a faixa mostra ----------

        string stripKey;

        /// <summary>Uma peça da faixa: a imagem ou o ícone, com o nome por baixo e o preço no canto.</summary>
        internal static Button Piece(string id, VisualElement pic, string icon, string name, string tag, Action click, params string[] classes)
        {
            var b = Ui.Button("", click, "piece");
            foreach (var c in classes) b.AddToClassList(c);
            b.name = id;
            if (pic != null) { pic.AddToClassList("piece-pic"); b.Add(pic); }
            else { b.AddToClassList("drawn"); b.Add(new Icon(icon, 34)); }
            b.Add(Ui.Text(name, "piece-name"));
            if (!string.IsNullOrEmpty(tag)) b.Add(Ui.Text(tag, "piece-tag"));
            return b;
        }

        /// <summary>Uma caixa com título, para juntar escolhas do mesmo género.</summary>
        static VisualElement Boxed(VisualElement to, string title, params string[] classes)
        {
            var b = Ui.Box("boxed");
            foreach (var c in classes) b.AddToClassList(c);
            b.Add(Ui.Text(title, "boxed-title"));
            var row = Ui.Box("boxed-row");
            b.Add(row);
            to.Add(b);
            return row;
        }

        static string Free(int price) => price == 0 ? "grátis" : Ui.Euro(price);

        /// <summary>Quantas vezes a fila foi feita, para os ensaios.</summary>
        internal int stripsMade;

        void RefreshStrip()
        {
            stripsMade++;
            if (strip == Strip.None) return;
            float at = stripBox.Q<ScrollView>()?.scrollOffset.x ?? 0;
            stripBox.Clear();
            stripLive.Clear();
            DressFile(Filed);
            stripKey = strip == Strip.Booth && shown is Machine { bp: { IsBooth: true } } b ? InkKey(b) : strip == Strip.Pump && shown is Vat v ? TankKey(v) : strip == Strip.Store ? StoreKey() : strip == Strip.Orders ? OrdersKey() : null;
            stripBox.style.display = DisplayStyle.Flex;
            if (strip == Strip.Machines) { MachinesFile(); return; }
            if (strip == Strip.Belts) { BeltsFile(null); return; }
            if (strip == Strip.Store) { StoreFile(); return; }
            if (strip == Strip.Space) { SpaceFile(); return; }
            if (strip == Strip.Orders) { OrdersFile(); return; }
            if (strip == Strip.Change) { if (game.build.Selected.OfType<Belt>().ToList() is { Count: > 0 } l) BeltsFile(l); return; }
            VisualElement row = stripBox;
            if (IsGroup(strip) || strip == Strip.Exit)
            {
                var scroll = new ScrollView(ScrollViewMode.Horizontal) { verticalScrollerVisibility = ScrollerVisibility.Hidden };
                scroll.AddToClassList("strip-scroll");
                stripBox.Add(scroll);
                row = scroll.contentContainer;
                if (at > 0) scroll.schedule.Execute(() => scroll.scrollOffset = new Vector2(at, 0));
                // A roda do rato desliza a faixa para o lado.
                scroll.RegisterCallback<WheelEvent>(e => { scroll.scrollOffset += new Vector2((e.delta.y + e.delta.x) * 30, 0); e.StopPropagation(); }, TrickleDown.TrickleDown);
            }
            switch (strip)
            {
                case Strip.More: MoreStrip(row); break;
                case Strip.Exit: ExitStrip(row); break;
                case Strip.Booth: if (shown is Machine { bp: { IsBooth: true } } m) BoothStrip(row, m); break;
                case Strip.Pump: if (shown is Pump p) PumpStrip(row, p); else if (shown is Vat { Mixes: false } t) TankStrip(row, t); break;
                case Strip.Turn: if (shown is Turner u) TurnStrip(row, u); break;
                case Strip.Sign: if (shownSign != null) SignStrip(row, shownSign); break;
            }
        }

        /// <summary>O que a saída aceita: o pedido atual e os já cumpridos, cada um com o que paga.</summary>
        void ExitStrip(VisualElement row)
        {
            var now = Boxed(row, "Pedido atual");
            var o = game.orders.Current;
            Button Accepted(string id, Order a, int price, int onTab)
            {
                var b = Piece(id, thumbs.Part(a.title, a.target), null, a.title, Ui.Euro(price), () => OpenOrders(onTab));
                return b;
            }
            var first = Accepted("exit-now", o, o.price, 0);
            first.AddToClassList("on");
            first.tooltip = $"{o.title}: {o.delivered} de {o.quantity}, {Ui.Euro(o.price)} cada.";
            now.Add(first);
            var past = game.orders.Past();
            var old = Boxed(row, $"Pedidos anteriores, a {Balance.PastPrice}% do preço");
            if (past.Count == 0) old.Add(Ui.Text("Ainda nenhum. As peças dos pedidos que acabares continuam a vender-se aqui.", "muted", "exit-none"));
            for (int i = 0; i < past.Count; i++)
            {
                var b = Accepted("exit-" + i, past[i], past[i].PastPrice, 1);
                b.tooltip = $"{past[i].title}: vende-se a {Ui.Euro(past[i].PastPrice)} e não conta para o pedido atual.";
                old.Add(b);
            }
        }

        static void Rule(VisualElement row) => row.Add(Ui.Box("rule"));

        /// <summary>Pega numa ferramenta da faixa. A faixa fecha, para se ver o chão.</summary>
        void Take(Action pick) { CloseStrip(); pick(); }

        // ---------- A faixa do que está escolhido ----------

        void LeastButtons(VisualElement box, Shelf s, Action after)
        {
            for (int n = 0; n <= Shelf.Capacity; n += Warehouse.LoadSize)
            {
                int nn = n;
                var b = Ui.Button(n == 0 ? "Não" : n.ToString(), () => { game.SetLeast(s, nn); after(); }, "text", "tall");
                b.name = "least-" + n;
                b.EnableInClassList("on", s.least == n);
                box.Add(b);
            }
        }

        /// <summary>A cor da última cabine a que se mudou a cor.</summary>
        int lastPaint;
        /// <summary>Uma cabine nova vem com a cor que o pedido atual quer. Se ele não quer nenhuma, com a última escolhida.</summary>
        MachineBlueprint NewBooth => MachineBlueprint.Booth(game.orders.Current is { paint: >= 0 } o ? o.paint : lastPaint);

        /// <summary>A bomba e os tubos de tinta, com o que se lhes pode fazer.</summary>
        /// <summary>As cores da bomba. Mudar com o tubo cheio perde a tinta que lá está: o preço aparece antes de clicar.</summary>
        /// <summary>Quanto roda a mesa giratória.</summary>
        void TurnStrip(VisualElement row, Turner t)
        {
            foreach (int turns in new[] { 1, 3, 2 })
            {
                int n = turns;
                var b = Piece("turn-" + n, thumbs.Turner(n), null, Turner.Names[n], null, () =>
                {
                    game.build.TurnBy = n;
                    t.Set(n);
                    RefreshDrawer(true);
                    RefreshStrip();
                    RefreshRing(true);
                });
                b.EnableInClassList("on", t.Turns == n);
                row.Add(b);
            }
            row.Add(Ui.Text("Vista de cima. A peça roda deitada e segue em frente.", "muted", "strip-say"));
        }

        void PumpStrip(VisualElement row, Pump p)
        {
            var box = Boxed(row, "Tinta da bomba, sempre cheia nos testes");
            int cost = 0;
            for (int i = 0; i < FaceTag.PaintNames.Length; i++)
            {
                int c = i, lost = game.FlushCost(p, c);
                if (c != p.Ink) cost = Mathf.Max(cost, lost);
                var b = Ui.Button("", () => { if (game.InkPump(p, c)) lastPaint = c; RefreshStrip(); RefreshRing(true); }, "swatch");
                b.name = "pump-color-" + i;
                b.tooltip = FaceTag.PaintNames[i] + (c != p.Ink && lost > 0 ? $": limpar o tubo custa {Ui.Euro(lost)}" : "") + (game.orders.Current.paint == i ? ". É a cor do pedido atual" : "");
                b.style.backgroundColor = FaceTag.PaintColors[i];
                b.EnableInClassList("on", p.Ink == i);
                box.Add(b);
            }
            row.Add(Ui.Text(Paints.Name(p.Ink) + (cost > 0 ? $". Mudar de cor limpa o tubo e perde {Ui.Euro(cost)} de tinta." : "."), "muted", "strip-say"));
        }

        /// <summary>Abre a faixa que enche o depósito escolhido.</summary>
        public void ShowFill() { OpenStrip(Strip.Pump, true); RefreshRing(true); }

        static string TankKey(Vat v) => $"{v.Ink} {Mathf.CeilToInt(v.Litres)} {v.Closed} {v.from != null}";

        /// <summary>O que há num depósito, e as cores com que se pode encher: as mesmas da bomba.</summary>
        void TankStrip(VisualElement row, Vat v)
        {
            var box = Boxed(row, v.Ink < 0 ? "Escolhe a cor para o encher" : "Tinta do depósito");
            void Pour(int ink) { if (game.InkTank(v, ink)) lastPaint = ink; RefreshStrip(); RefreshRing(true); }
            for (int i = 0; i < FaceTag.PaintNames.Length; i++)
            {
                int c = i, cost = game.FillCost(v, c);
                var b = Ui.Button("", () => Pour(c), "swatch");
                b.name = "tank-color-" + i;
                b.tooltip = FaceTag.PaintNames[i] + (cost == 0 ? ": está cheio" : $": encher custa {Ui.Euro(cost)}") + (c != v.Ink && v.Litres >= 1 ? ", e a que lá está perde-se" : "") + (game.orders.Current.paint == i ? ". É a cor do pedido atual" : "");
                b.style.backgroundColor = FaceTag.PaintColors[i];
                b.EnableInClassList("on", v.Ink == i);
                box.Add(b);
            }
            bool fed = v.from != null && !v.Closed;
            // Uma cor misturada só vem da misturadora.
            if (v.Ink >= 0 && v.Ink < FaceTag.PaintNames.Length && !fed && v.Room(v.Ink) >= 1) row.Add(Piece("tank-fill", null, "drop", "Encher", Ui.Euro(game.FillCost(v, v.Ink)), () => Pour(v.Ink), "thin"));
            row.Add(Ui.Text(v.Ink < 0 ? $"Leva {Balance.TankLitres} litros, a {Ui.Euro(Balance.InkPrice)} cada um."
                : $"{InkName(v.Ink)}, {LitresOf(v)} de {Balance.TankLitres} litros." + (fed ? " Enche-se sozinho pelo tubo." : ""), "muted", "strip-say"));
        }

        static int LitresOf(Vat v) => v.Litres <= 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt(v.Litres));

        /// <summary>As cores que chegam à cabine, uma por tubo. Só pinta com o que lá chega.</summary>
        void BoothStrip(VisualElement row, Machine m)
        {
            void Pull() => row.Add(Piece("booth-tube", thumbs.Tube(game.build.TubeKind), null, "Puxar tubo", Ui.Euro(Tubes.Price(game.build.TubeKind)), () => game.build.StartTube(TubeTool.Pôr, game.build.TubeKind), "thin"));
            if (m.Piped == 0)
            {
                Pull();
                row.Add(Ui.Text("Só pinta com um tubo ligado a uma bomba de tinta. Leva até 12 tubos, 3 de cada lado.", "muted", "strip-say"));
                return;
            }
            var box = Boxed(row, m.Piped == 1 ? "Cor do tubo" : "Escolhe a cor");
            for (int i = 0; i < m.Inks.Count; i++)
            {
                int inlet = i, ink = m.Inks[i];
                if (ink == Machine.NoTube) continue;
                var b = Ui.Button("", () => { m.Choose(inlet); RefreshStrip(); RefreshRing(true); }, "swatch");
                b.name = "booth-ink-" + i;
                b.tooltip = ink < 0 ? "Este tubo vem vazio" : InkName(ink) + (game.orders.Current.paint == ink ? ": a cor do pedido atual" : "");
                b.style.backgroundColor = ink < 0 ? new Color(0.5f, 0.55f, 0.6f, 0.35f) : Paints.Of(ink);
                b.EnableInClassList("on", m.Chosen == i);
                box.Add(b);
            }
            if (m.Piped < m.Inks.Count) Pull();
            string where = m.bp.steps[0].faces switch { 1 => ", só o topo", 2 => ", só os lados", _ => "" };
            int now = m.Chosen < 0 ? -1 : m.Inks[m.Chosen];
            row.Add(Ui.Text(m.Thirst ?? "Pinta de " + InkName(now).ToLower() + where + (game.orders.Current.paint is int p && p >= 0 && p != now ? $". O pedido atual quer {Paints.Name(p).ToLower()}." : "."), "muted", "strip-say"));
        }

        /// <summary>O texto e a cor de uma placa de pé. A placa muda enquanto se escreve.</summary>
        void SignStrip(VisualElement row, MarkData m)
        {
            var words = Boxed(row, "Texto da placa");
            var text = new TextField { name = "sign-text", maxLength = Zones.NameLength };
            text.AddToClassList("mark-field");
            text.SetValueWithoutNotify(m.text);
            IVisualElementScheduledItem soon = null;
            void Write() { soon?.Pause(); soon = null; if (game.zones.marks.Contains(m)) { game.WriteSign(m, text.value, m.color); contourKey = null; } }
            // Espera um instante, para não refazer a placa a cada letra.
            text.RegisterValueChangedCallback(e => { soon?.Pause(); soon = text.schedule.Execute(Write); soon.ExecuteLater(150); });
            text.RegisterCallback<FocusOutEvent>(_ => { if (soon != null) Write(); });
            text.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter) { Write(); CloseStrip(); RefreshRing(true); } }, TrickleDown.TrickleDown);
            words.Add(text);
            var box = Boxed(row, "Cor");
            for (int i = 0; i < Zones.Colors.Length; i++)
            {
                int c = i;
                var b = Ui.Button("", () => { game.WriteSign(m, text.value, c); RefreshStrip(); }, "swatch");
                b.name = "sign-color-" + i;
                b.tooltip = Zones.Colors[i].name;
                b.style.backgroundColor = Pal.Get(Zones.Colors[i].pal);
                b.EnableInClassList("on", m.color == i);
                box.Add(b);
            }
        }

        // ---------- Entrada ----------

        /// <summary>As matérias-primas com estante. A que a entrada recebe aparece sempre, mesmo sem estante.</summary>
        List<RawKind> EntryKinds(Dock d)
        {
            var kinds = new List<RawKind>();
            foreach (var s in game.warehouse.shelves) if (!kinds.Contains(s.kind)) kinds.Add(s.kind);
            if (!kinds.Contains(d.Wanted)) kinds.Insert(0, d.Wanted);
            return kinds;
        }

        static string InkKey(Machine m) => string.Join(" ", m.Inks) + m.Chosen;

        string EntryKey(Dock d)
        {
            var w = game.warehouse;
            var s = new System.Text.StringBuilder();
            s.Append(StateOf(d).text).Append(d.Wanted).Append(d.Count).Append(' ').Append(d.Sent).Append(game.RefuseRaw(d.Wanted, EntryOrder));
            foreach (var k in EntryKinds(d)) s.Append(k).Append(w.Stored(k)).Append('/').Append(w.shelves.FindAll(o => o.kind == k).Count);
            return s.ToString();
        }

        /// <summary>O que se encomenda com um clique, nos avisos e na faixa da entrada.</summary>
        const int EntryOrder = 12;

        void ChangeEntry(Dock d, RawKind k)
        {
            if (d.Wanted == k) return;
            int old = d.Count;
            game.SetRaw(k, d);
            // Se alguma não coube na estante, o jogo já o disse.
            if (d.Count == 0) Toast($"{game.warehouse.NameOf(d)}: {RawLoad.Name(k)}.{(old == 0 ? "" : old == 1 ? " A peça antiga voltou à estante." : $" As {old} antigas voltaram à estante.")}", false);
            RefreshBulk(true);
        }

    }
}
