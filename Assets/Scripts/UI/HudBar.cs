using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>A barra de baixo e a faixa que se abre por cima dela, com o que se pode pôr ou mudar.</summary>
    public sealed partial class Hud
    {
        enum Strip { None, Machines, Belts, Store, Space, Change, Entry, Lift, Least, Paint, Exit, Booth, Pump, Turn, More, Tune, Rack }
        static bool IsGroup(Strip s) => (s >= Strip.Machines && s <= Strip.Space) || s == Strip.More;

        VisualElement barBox, stripBox, entryWhy;
        readonly Dictionary<Strip, Button> groupButtons = new Dictionary<Strip, Button>();
        Label alert;
        Strip strip, overGroup, quiet;
        bool pinned, visited;
        float overSince, leftAt;

        void BuildBar(VisualElement bottom)
        {
            bottom.Add(entryWhy = Ui.Box("panel", "dk", "entry-why"));
            bottom.Add(stripBox = Ui.Box("panel", "dk", "strip"));
            bottom.Add(barBox = Ui.Box("panel", "dk", "cards"));
            entryWhy.style.display = stripBox.style.display = DisplayStyle.None;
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
            groupButtons[Strip.Machines] = Add("bar-machines", thumbs.Machine(arm), null, "Máquinas", () => Press(1));
            groupButtons[Strip.Belts] = Add("bar-belts", thumbs.Belt(ConveyorKind.Borracha), null, "Tapetes", () => Press(2));
            groupButtons[Strip.Store] = Add("bar-store", null, "shelf", "Armazém", () => Press(3));
            groupButtons[Strip.Space] = Add("bar-space", null, "floor", "Espaço", () => Press(4));
            Add("bar-orders", null, "list", "Pedidos", () => Press(5));
            Add("bar-material", null, "truck", "Material", () => Press(6));
            groupButtons[Strip.More] = Add("bar-more", null, "more", "Mais", () => Press(7));
            groupButtons[Strip.More].Add(alert = Ui.Text("", "alert"));
        }

        readonly List<Button> cards = new List<Button>();

        /// <summary>As teclas 1 a 7 fazem o mesmo que os cartões.</summary>
        public void Press(int n)
        {
            if (n == 5) { CloseStrip(); ToggleOrders(); }
            else if (n == 6) Open(opened == Window.Material ? Window.None : Window.Material);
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
            Add("rail-upgrades", "up", "Melhorias", null, opened == Window.Upgrades, () => Open(opened == Window.Upgrades ? Window.None : Window.Upgrades));
        }

        Strip shiftedFor;

        /// <summary>A coluna dos avisos, à direita por baixo do relógio: a largura e a distância à margem. Com os Pedidos abertos, fica ao lado deles.</summary>
        const float AlertsWide = 260;
        float AlertsRight => OrdersOpen ? 388 : 16;

        /// <summary>Os avisos, a faixa e as mensagens chegam-se para o lado do que está aberto.</summary>
        void TickPlaces()
        {
            int by = (DrawerOpen ? 1 : 0) + (AboutOpen ? 1 : 0);
            bottomBox.EnableInClassList("by-one", by == 1);
            bottomBox.EnableInClassList("by-two", by == 2);
            alerts.style.left = StyleKeyword.Auto;
            alerts.style.right = AlertsRight;
            alerts.style.width = AlertsWide;
            alerts.style.flexDirection = FlexDirection.Column;
            alerts.style.flexWrap = Wrap.NoWrap;
            alerts.style.display = opened == Window.None && !MenuOpen ? DisplayStyle.Flex : DisplayStyle.None;
            // A faixa abre por cima do cartão dela, para o rato lá chegar sem passar pelos outros.
            if (strip != shiftedFor) { shiftedFor = strip; stripBox.style.marginLeft = StyleKeyword.Null; }
            if (groupButtons.TryGetValue(strip, out var from) && stripBox.layout.width > 1)
            {
                float room = bottomBox.layout.width - (OrdersOpen ? 372 : 0) - stripBox.layout.width, least = 312 * by;
                stripBox.style.marginLeft = Mathf.Max(least, Mathf.Min(barBox.layout.x + from.layout.x, room));
            }
            if (toast.resolvedStyle.display == DisplayStyle.None) return;
            // Por baixo do pedido, ao meio do que está livre.
            bool here = opened == Window.None && !MenuOpen && !game.workshop.IsOpen && !PageOpen && (walkUi == null || walkUi.resolvedStyle.display == DisplayStyle.None);
            toast.style.top = here ? new StyleLength(75) : new StyleLength(StyleKeyword.Null);
            toast.style.left = here && by > 0 ? new StyleLength(((by == 1 ? 336 : 644) + factoryUi.layout.width - (OrdersOpen ? 392 : 340)) / 2) : new StyleLength(StyleKeyword.Null);
        }

        void PressGroup(Strip g)
        {
            if (opened != Window.None) Open(Window.None);
            if (MenuOpen) ShowMenu(false);
            ShowHelp(false);
            quiet = g;
            var build = game.build;
            if (g == Strip.Belts)
            {
                // Os tapetes pegam-se logo, do último tipo usado.
                if (build.Mode == BuildMode.Belt) { build.SetMode(BuildMode.Select); CloseStrip(); return; }
                build.SetMode(BuildMode.Belt);
                OpenStrip(g, false);
                return;
            }
            bool close = strip == g && pinned;
            if (build.Mode != BuildMode.Select) build.SetMode(BuildMode.Select);
            Let();
            if (close) CloseStrip(); else OpenStrip(g, true);
        }

        /// <summary>Larga o que estiver escolhido na fábrica.</summary>
        void Let()
        {
            game.build.Drop();
            if (shown != null || shownTruck != null || shownZone != null) ShowCard(null);
        }

        void OpenStrip(Strip s, bool pin)
        {
            if (s == Strip.None) { CloseStrip(); return; }
            (strip, pinned, visited, leftAt) = (s, pin, false, Time.unscaledTime);
            RefreshStrip();
            RefreshBar();
        }

        void CloseStrip()
        {
            if (strip == Strip.None) return;
            strip = Strip.None;
            stripKey = null;
            stripBox.Clear();
            stripBox.style.display = entryWhy.style.display = DisplayStyle.None;
            RefreshBar();
        }

        Strip GroupInHand => game.build.Mode switch
        {
            BuildMode.Machine or BuildMode.Tube or BuildMode.Pump or BuildMode.Bin or BuildMode.Turner or BuildMode.Inspector or BuildMode.Plant or BuildMode.Vat or BuildMode.Checker or BuildMode.Rack => Strip.Machines, BuildMode.Belt or BuildMode.Lift or BuildMode.Cross => Strip.Belts, BuildMode.Shelf or BuildMode.Dock or BuildMode.Route => Strip.Store,
            BuildMode.Floor or BuildMode.Space or BuildMode.Mark => Strip.Space, BuildMode.Move or BuildMode.Delete => Strip.More, _ => Strip.None
        };

        void RefreshBar()
        {
            foreach (var g in groupButtons) g.Value.EnableInClassList("on", strip == g.Key || GroupInHand == g.Key);
            cards[4].EnableInClassList("on", OrdersOpen);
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
            if (over != quiet) quiet = Strip.None;
            if (over == Strip.None || over == strip || over == quiet || (pinned && IsGroup(strip)) || opened != Window.None || MenuOpen || Pressing) overGroup = Strip.None;
            else if (over != overGroup) (overGroup, overSince) = (over, now);
            else if (now - overSince > 0.09f)
            {
                Let();
                OpenStrip(over, false);
                visited = true;
            }
            if (IsGroup(strip) && (!pinned || game.build.Mode != BuildMode.Select))
            {
                if (inside) (visited, leftAt) = (true, now);
                else if (visited && now - leftAt > 0.22f) CloseStrip();
                // Começou a usar o que tem na mão: a faixa já não faz falta.
                else if (!visited && Pressing && Under() == null) CloseStrip();
            }
            if (strip == Strip.Entry && shown is Dock d && !Pressing && EntryKey(d) != stripKey) RefreshStrip();
            if (strip == Strip.Booth && shown is Machine { bp: { IsBooth: true } } m && !Pressing && InkKey(m) != stripKey) RefreshStrip();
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

        void RefreshStrip()
        {
            if (strip == Strip.None) return;
            float at = stripBox.Q<ScrollView>()?.scrollOffset.x ?? 0;
            stripBox.Clear();
            stripLive.Clear();
            stripKey = strip == Strip.Entry && shown is Dock k ? EntryKey(k) : strip == Strip.Booth && shown is Machine { bp: { IsBooth: true } } b ? InkKey(b) : null;
            stripBox.style.display = details ? DisplayStyle.None : DisplayStyle.Flex;
            entryWhy.style.display = DisplayStyle.None;
            if (details) return;
            VisualElement row = stripBox;
            if (IsGroup(strip) || strip == Strip.Change || strip == Strip.Exit)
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
                case Strip.Machines: MachinesStrip(row); break;
                case Strip.Belts: BeltsStrip(row); break;
                case Strip.Store: StoreStrip(row); break;
                case Strip.Space: SpaceStrip(row); break;
                case Strip.More: MoreStrip(row); break;
                case Strip.Change: ChangeStrip(row); break;
                case Strip.Entry: if (shown is Dock d) EntryStrip(row, d); break;
                case Strip.Lift: if (shown is LiftStation l) LiftStrip(row, l); break;
                case Strip.Tune: if (shown is LiftStation tuned) TuneStrip(row, tuned); break;
                case Strip.Least: if (shown is Shelf s) LeastStrip(row, s); break;
                case Strip.Exit: ExitStrip(row); break;
                case Strip.Booth: if (shown is Machine { bp: { IsBooth: true } } m) BoothStrip(row, m); break;
                case Strip.Pump: if (shown is Pump p) PumpStrip(row, p); break;
                case Strip.Rack: if (shown is BufferRack k2) RackStrip(row, k2); break;
                case Strip.Turn: if (shown is Turner u) TurnStrip(row, u); break;
                case Strip.Paint: if (shownZone != null) PaintStrip(row, shownZone); break;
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

        void MachinesStrip(VisualElement row)
        {
            row.Add(Piece("open-workshop", null, "plus", "Desenhar nova", null, () => game.OpenWorkshop(null), "create"));
            var paint = NewBooth;
            var cabin = Piece("machine-booth", thumbs.Machine(paint), null, "Pintura", Ui.Euro(paint.Cost), () => Take(() => game.build.SetMode(BuildMode.Machine, paint)));
            cabin.tooltip = "Pinta qualquer peça por inteiro. A cor escolhe-se depois, ao clicar nela. Ocupa 2 por 2 células.";
            cabin.EnableInClassList("on", game.build.Placing?.IsBooth == true);
            row.Add(cabin);
            TubePieces(row);
            Rule(row);
            var turner = Piece("machine-turner", thumbs.Turner(game.build.TurnBy), null, "Mesa giratória", Ui.Euro(Balance.TurnerPrice), () => Take(() => game.build.SetMode(BuildMode.Turner)));
            turner.tooltip = "Roda as peças deitadas, sem braço. Quanto roda escolhe-se depois, ao clicar nela. Ocupa 1 célula.";
            turner.EnableInClassList("on", game.build.Mode == BuildMode.Turner);
            row.Add(turner);
            var inspect = Piece("machine-inspector", thumbs.Inspector(), null, "Inspeção", Ui.Euro(Balance.InspectorPrice), () => Take(() => game.build.SetMode(BuildMode.Inspector)));
            inspect.tooltip = "Mostra cada peça que passa e pode pará-la. Põe-se no meio de uma linha. Ocupa 1 célula.";
            inspect.EnableInClassList("on", game.build.Mode == BuildMode.Inspector);
            row.Add(inspect);
            var check = Piece("machine-checker", thumbs.Checker(), null, "Controlo", game.CheckerPrice == 0 ? "Grátis" : Ui.Euro(game.CheckerPrice), () => Take(() => game.build.SetMode(BuildMode.Checker)));
            check.tooltip = "Compara cada peça com as que escolheres e separa-as por três saídas: em frente, à esquerda e à direita. Para onde vai cada uma escolhe-se na página dele: vender, armazém ou lixo. Diz o que está mal. Ocupa 3 × 2 células. O primeiro é grátis.";
            check.EnableInClassList("on", game.build.Mode == BuildMode.Checker);
            row.Add(check);
            var store = Piece("machine-rack", thumbs.Buffer(), null, "Pulmão", "desde " + Ui.Euro(BufferRack.Price(new RackSize(100, 100, 150))), () => Take(() => game.build.StartRack(game.build.RackInHand)));
            store.tooltip = "Uma estante ao lado do tapete: guarda peças quando a linha à frente está parada e devolve-as quando há lugar. Escolhes o comprimento, a largura e a altura.";
            store.EnableInClassList("on", game.build.Mode == BuildMode.Rack);
            row.Add(store);
            foreach (var (id, kind, name, say) in new[]
                     {
                         ("machine-cooler", PlantKind.Arrefecer, "Arrefecer", $"O vidro que sai do forno arrefece em 4 segundos, em vez de {Balance.AirSeconds:0}. Põe-se no meio de uma linha. Ocupa 2 células."),
                         ("machine-crusher", PlantKind.Reciclar, "Reciclar", "Mói qualquer peça de vidro e devolve metade da areia. Uma empilhadora leva-a para a estante. Ocupa 2 células e precisa de 3 livres à frente.")
                     })
            {
                var plant = Piece(id, thumbs.Plant(kind), null, name, Ui.Euro(GlassPlant.Price(kind)), () => Take(() => game.build.StartPlant(kind)));
                plant.tooltip = say;
                plant.EnableInClassList("on", game.build.Mode == BuildMode.Plant && game.build.PlantInHand == kind);
                row.Add(plant);
            }
            var bin = Piece("machine-bin", thumbs.Bin(), null, "Lixo", Ui.Euro(Balance.BinPrice), () => Take(() => game.build.SetMode(BuildMode.Bin)));
            bin.tooltip = "As peças que entram desaparecem. Recebe dos quatro lados e nunca enche. Ocupa 1 célula.";
            bin.EnableInClassList("on", game.build.Mode == BuildMode.Bin);
            row.Add(bin);
            Rule(row);
            for (int i = 0; i < game.library.items.Count; i++)
            {
                var bp = game.library.items[i];
                var b = Piece("machine-" + i, thumbs.Machine(bp), null, bp.name, Ui.Euro(bp.Cost), () => Take(() => game.build.SetMode(BuildMode.Machine, bp)));
                b.tooltip = bp.name + ": " + StepsOf(bp);
                b.EnableInClassList("on", game.build.Placing == bp);
                row.Add(b);
            }
            Rule(row);
            row.Add(Piece("add-machine", null, "list", "Ver todas", null, () => Open(Window.Add)));
        }

        string KindTip(int i) => $"{Conveyor.Names[i]}. {Conveyor.About[i]}\n{BeltRules.Blocked((ConveyorKind)i)}.\nBom para: {Lower(BeltRules.Good[i])}.\nAtenção: {Lower(BeltRules.Bad[i])}.";

        /// <summary>Os tipos, os níveis e os cantos, para os tapetes novos ou para os escolhidos. Null é uma mistura.</summary>
        void BeltChoices(VisualElement row, string kindId, string levelId, string cornerId, int? kind, int? level, int? corner, Action<int> onKind, Action<int> onLevel, Action<int> onCorner, Action<VisualElement> between = null)
        {
            for (int i = 0; i < Conveyor.Names.Length; i++)
            {
                int ii = i;
                var b = Piece(kindId + i, thumbs.Belt((ConveyorKind)i), null, Conveyor.Names[i], Ui.Euro(Balance.BeltPrice((ConveyorKind)i)), () => onKind(ii), "thin");
                b.tooltip = KindTip(i);
                b.EnableInClassList("on", kind == i);
                row.Add(b);
            }
            Rule(row);
            var levels = Boxed(row, "Nível");
            for (int i = 0; i < Balance.BeltLevels; i++)
            {
                int ii = i;
                var b = Ui.Button("", () => onLevel(ii), "level");
                b.name = levelId + i;
                var arrows = Ui.Box("arrows");
                for (int a = 0; a <= i; a++) arrows.Add(new Icon("chev", 13));
                b.Add(arrows);
                b.Add(Ui.Text(kind is int k ? Balance.BeltSpeed((ConveyorKind)k, i).ToString("0.0", Pt) + "/s" : (i + 1).ToString()));
                b.tooltip = $"Nível {i + 1}" + (kind is int kk ? ": " + Pace(Balance.BeltSpeed((ConveyorKind)kk, i)) : "");
                b.EnableInClassList("on", level == i);
                levels.Add(b);
            }
            between?.Invoke(row);
            var corners = Boxed(row, "Cantos", "corners");
            for (int i = 0; i <= Factory.Corner.Names.Length; i++)
            {
                int ii = i;
                var b = Ui.Button(i == 0 ? "Curva" : Factory.Corner.Names[i - 1], () => onCorner(ii), "text");
                b.name = cornerId + i;
                if (i > 0) b.tooltip = Factory.Corner.About[i - 1];
                b.EnableInClassList("on", corner == i);
                corners.Add(b);
            }
        }

        void BeltsStrip(VisualElement row)
        {
            var build = game.build;
            bool held = build.Mode == BuildMode.Belt;
            BeltChoices(row, "belt-", "belt-level-", "corner-", (int)build.Kind, build.BeltLevel, (int)build.Corner,
                i => Take(() => { build.Kind = (ConveyorKind)i; if (!held) build.SetMode(BuildMode.Belt); }),
                i => { build.BeltLevel = i; RefreshStrip(); },
                i => { build.Corner = (CornerKind)i; RefreshStrip(); },
                to =>
                {
                    var wide = Boxed(to, "Largura");
                    for (int w = 1; w <= 3; w++)
                    {
                        int ww = w;
                        var b = Ui.Button(w.ToString(), () => { build.BeltWide = ww; RefreshStrip(); }, "level", "slim");
                        b.name = "belt-new-wide-" + (w - 1);
                        b.tooltip = w == 1 ? "1 célula" : w + " células";
                        b.EnableInClassList("on", build.BeltWide == w);
                        wide.Add(b);
                    }
                    if (build.BeltWide == 1) return;
                    foreach (int s in new[] { -1, 1 })
                    {
                        var b = Ui.Button(s < 0 ? "Esq." : "Dir.", () => { build.BeltSide = s; RefreshStrip(); }, "level", "slim");
                        b.name = s < 0 ? "belt-side-left" : "belt-side-right";
                        b.tooltip = s < 0 ? "Cresce para a esquerda" : "Cresce para a direita";
                        b.EnableInClassList("on", build.BeltSide == s);
                        wide.Add(b);
                    }
                });
            Rule(row);
            foreach (var (id, kind, name, say) in new[]
                     {
                         ("cross-bridge", CrossKind.Ponte, "Ponte", $"Um tapete passa por cima do outro, e nenhum para. Precisa de 7 células a direito, com o outro tapete no meio. Por baixo passam peças até {Crossover.Clear / PartItem.Scale * 100:0} cm de altura."),
                         ("cross-turns", CrossKind.Vez, "Com vez", "Dois tapetes cruzam-se na mesma célula, e passa uma peça de cada vez. É o mais barato."),
                         ("cross-plate", CrossKind.Prato, "Prato", "O mesmo, com um prato que roda para a linha que tem a vez.")
                     })
            {
                var c = Piece(id, thumbs.Cross(kind), null, name, Ui.Euro(Crossover.Price(kind)), () => Take(() => build.StartCross(kind)), "thin");
                c.tooltip = say;
                c.EnableInClassList("on", build.Mode == BuildMode.Cross && build.CrossInHand == kind);
                row.Add(c);
            }
            row.Add(Piece("mode-lift", thumbs.Elevator(build.Lifting), null, "Elevador", Ui.Euro(Balance.LiftPrice(build.Lifting, 2)), () => Take(() => build.SetMode(BuildMode.Lift)), "thin"));
        }

        void ChangeStrip(VisualElement row)
        {
            if (!(Belts is List<Belt> l)) return;
            int? Same(Func<Belt, int> of) => l.TrueForAll(b => of(b) == of(l[0])) ? of(l[0]) : (int?)null;
            BeltChoices(row, "group-kind-", "group-level-", "group-corner-", Same(b => (int)b.kind), Same(b => b.level), Same(b => (int)b.corner),
                i => { game.ChangeBelts(l, (ConveyorKind)i, null); RefreshStrip(); },
                i => { game.ChangeBelts(l, null, null, i); RefreshStrip(); },
                i => { game.ChangeBelts(l, null, (CornerKind)i); RefreshStrip(); });
            Rule(row);
            row.Add(Piece("belt-details", null, "gauge", "Detalhes", null, () => { details = true; RefreshStrip(); RefreshOptions(); }, "thin"));
        }

        void StoreStrip(VisualElement row)
        {
            row.Add(Piece("rail-material", null, "truck", "Encomendar", null, () => Open(Window.Material), "create"));
            Rule(row);
            row.Add(Piece("mode-shelf", thumbs.Rack(Picked), null, "Estante", "grátis", () => Take(() => game.build.SetMode(BuildMode.Shelf))));
            row.Add(Piece("mode-dock", thumbs.Dock(), null, "Entrada", Ui.Euro(Dock.Price), () => Take(() => game.build.SetMode(BuildMode.Dock))));
            Rule(row);
            for (int i = 0; i < Forklift.Types; i++)
            {
                int type = (i + Forklift.Small) % Forklift.Types;
                string name = Forklift.NameOf(type).Replace("Empilhadora ", "");
                var b = Piece("forklift-add-" + type, thumbs.Truck(type), null, Capital(name), Free(Forklift.Price), () => game.AddForklift(type), "thin");
                b.tooltip = Forklift.NameOf(type) + ". " + Forklift.TextOf(type);
                row.Add(b);
            }
            Rule(row);
            row.Add(Piece("floor-routes", null, "route", "Trajeto", null, () => Take(() => game.build.StartRoute(0, false)), "thin"));
            var see = Piece("store-view", null, "eye", "Ver por dentro", null, ToggleStore, "thin");
            see.tooltip = "Mostra ou esconde as estantes e o pátio";
            see.EnableInClassList("on", game.storeRoom != null && game.storeRoom.Open);
            row.Add(see);
        }

        void SpaceStrip(VisualElement row)
        {
            var build = game.build;
            row.Add(Piece("mark-zona", null, "flag", "Zona", Ui.Euro(Balance.ZonePrice), () => Take(() => build.StartMark(MarkTool.Zona)), "thin"));
            row.Add(Piece("mode-space", null, "plus", "Aumentar", Ui.Euro(Balance.NextCell(game.ViewLevel, FactoryGrid.Paid(game.ViewLevel))), () => Take(() => build.StartSpace(game.ViewLevel, false)), "thin"));
            Rule(row);
            for (int i = 0; i < FloorFinish.All.Length; i++)
            {
                int ii = i;
                var rule = Balance.Floors[i];
                var pic = thumbs.Floor(i);
                pic.AddToClassList("full");
                var b = Piece("floor-" + i, pic, null, FloorFinish.All[i].name, Free(rule.price), () => Take(() =>
                {
                    build.Laying = ii;
                    // Com um retângulo já desenhado, muda-se de chão sem o perder.
                    if (build.Mode == BuildMode.Floor) RefreshOptions(); else build.SetMode(BuildMode.Floor);
                }));
                b.tooltip = FloorFinish.All[i].name + ": " + (rule.Now ?? "sem vantagens") + ".";
                b.EnableInClassList("on", build.Mode == BuildMode.Floor && build.Laying == i);
                row.Add(b);
            }
            Rule(row);
            foreach (var (tool, name, icon, price) in new[] { (MarkTool.Faixa, "Faixa", "minus", Balance.StripePrice), (MarkTool.Seta, "Seta", "up", Balance.StencilPrice), (MarkTool.Simbolo, "Símbolo", "warn", Balance.StencilPrice), (MarkTool.Placa, "Placa", "pen", Balance.PostPrice) })
            {
                var t = tool;
                row.Add(Piece("mark-" + t.ToString().ToLower(), null, icon, name, Ui.Euro(price), () => Take(() => build.StartMark(t)), "thin"));
            }
        }

        // ---------- A faixa do que está escolhido ----------

        void LiftStrip(VisualElement row, LiftStation l)
        {
            for (int f = 0; f < l.Levels; f++)
            {
                int ff = f;
                var choices = l.Choices(f);
                if (choices.Count == 0) continue;
                var box = Boxed(row, $"Do nível {f + 1} vai para");
                void Add(string text, int target)
                {
                    var b = Ui.Button(text, () => { game.SetRoute(l, ff, target); RefreshStrip(); }, "text", "tall");
                    b.name = $"route-{ff}-{target}";
                    b.EnableInClassList("on", l.Route(ff) == target);
                    box.Add(b);
                }
                foreach (int o in choices) Add("Nível " + (o + 1), o);
                Add("Fechada", -1);
            }
        }

        /// <summary>O mínimo de uma estante, para a reposição automática.</summary>
        void LeastStrip(VisualElement row, Shelf s)
        {
            var box = Boxed(row, "Repor quando houver menos de");
            LeastButtons(box, s, RefreshStrip);
            var same = game.warehouse.shelves.FindAll(o => o.kind == s.kind);
            if (same.Count > 1) row.Add(Ui.Text($"As {same.Count} estantes iguais somam {game.warehouse.Least(s.kind)}.", "muted", "strip-say"));
        }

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
        void TubePieces(VisualElement row)
        {
            var build = game.build;
            int ink = NewBooth.steps[0].color;
            var pump = Piece("machine-pump", thumbs.Pump(), null, "Bomba de tinta", Ui.Euro(Balance.PumpPrice), () => Take(() => build.StartPump(ink)));
            pump.tooltip = "Empurra uma cor pelo tubo até à cabine. Por agora tem sempre tinta. Ocupa 1 célula.";
            pump.EnableInClassList("on", build.Mode == BuildMode.Pump);
            row.Add(pump);
            foreach (var (id, kind, name, say) in new[] { ("machine-mixer", VatKind.Misturadora, "Misturadora", "Junta 2 ou 3 cores nas partes que escolheres. Cada cor chega por um tubo, de uma bomba. Ocupa 2 células."), ("machine-tank", VatKind.Depósito, "Depósito", "Enche com a cor que lhe chega e dá-a a outro tubo. Fechado, guarda-a, e a misturadora pode fazer outra. Ocupa 1 célula.") })
            {
                var vat = Piece(id, thumbs.Vat(kind), null, name, Ui.Euro(Vat.Price(kind)), () => Take(() => build.StartVat(kind)));
                vat.tooltip = say;
                vat.EnableInClassList("on", build.Mode == BuildMode.Vat && build.VatInHand == kind);
                row.Add(vat);
            }
            foreach (var kind in new[] { TubeKind.Plástico, TubeKind.Aço })
            {
                var k = kind;
                var b = Piece("tube-" + (int)k, thumbs.Tube(k), null, "Tubo " + Tubes.NameOf(k), Ui.Euro(Tubes.Price(k)), () => Take(() => build.StartTube(TubeTool.Pôr, k)), "thin");
                b.tooltip = $"Leva a tinta pelo teto, da bomba à cabine. Chega a {Balance.TubeReach[(int)k]} células. Preço por célula.";
                b.EnableInClassList("on", build.Mode == BuildMode.Tube && build.Tubing == TubeTool.Pôr && build.TubeKind == k);
                row.Add(b);
            }
            var move = Piece("tube-move", null, "move", "Mudar tubo", "grátis", () => Take(() => build.StartTube(TubeTool.Mudar)), "thin");
            move.tooltip = "Pega num troço de tubo e desenha-o noutro sítio. Só se pagam as células a mais.";
            row.Add(move);
            var cut = Piece("tube-cut", null, "trash", "Apagar tubo", null, () => Take(() => build.StartTube(TubeTool.Apagar)), "thin");
            cut.tooltip = $"Recebes {Balance.TubeBack}% do preço.";
            row.Add(cut);
        }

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

        /// <summary>As cores que chegam à cabine, uma por tubo. Só pinta com o que lá chega.</summary>
        void BoothStrip(VisualElement row, Machine m)
        {
            void Pull() => row.Add(Piece("booth-tube", thumbs.Tube(game.build.TubeKind), null, "Puxar tubo", Ui.Euro(Tubes.Price(game.build.TubeKind)), () => game.build.StartTube(TubeTool.Pôr, game.build.TubeKind), "thin"));
            if (m.Piped == 0)
            {
                Pull();
                row.Add(Ui.Text("Só pinta com um tubo ligado a uma bomba de tinta. Leva até 3 tubos, um por cor.", "muted", "strip-say"));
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

        void PaintStrip(VisualElement row, ZoneData z)
        {
            var box = Boxed(row, "Cor da zona");
            for (int i = 0; i < Zones.Colors.Length; i++)
            {
                int c = i;
                var b = Ui.Button("", () => { game.PaintZone(z, c); RefreshStrip(); }, "swatch");
                b.name = "zone-color-" + i;
                b.tooltip = Zones.Colors[i].name;
                b.style.backgroundColor = Pal.Get(Zones.Colors[i].pal);
                b.EnableInClassList("on", z.color == i);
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

        void EntryStrip(VisualElement row, Dock d)
        {
            var w = game.warehouse;
            EntryReason(d);

            var kinds = Boxed(row, "Tipo");
            void Type(string id, string icon, string name, string closed)
            {
                var b = Ui.Button("", () => { if (closed != null) Toast(closed, false); }, "entry-type");
                b.name = id;
                b.Add(new Icon(icon, 24));
                b.Add(Ui.Text(name));
                b.AddToClassList(closed == null ? "on" : "closed");
                if (closed != null) { var shut = new Icon("lock", 13); shut.AddToClassList("lock"); b.Add(shut); }
                kinds.Add(b);
            }
            Type("entry-type-material", "box", "Material", null);
            Type("entry-type-sobras", "recy", "Sobras", "Sobras dos cortes, para usar outra vez. Ainda fechado.");
            Type("entry-type-pecas", "arm", "Peças", "Peças já feitas, guardadas no stock. Ainda fechado.");

            var what = Boxed(row, "O que recebe");
            var scroll = new ScrollView(ScrollViewMode.Horizontal) { verticalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("entry-kinds-row");
            what.Add(scroll);
            var all = EntryKinds(d);
            for (int i = 0; i < all.Count; i++)
            {
                var k = all[i];
                int room = w.shelves.FindAll(s => s.kind == k).Count * Shelf.Capacity, has = w.Stored(k);
                var b = Piece("entry-kind-" + i, thumbs.Raw(k), null, k.substance == Substance.Areia ? "Areia" : RawLoad.FormName(k.form, k.substance), room == 0 ? "–" : has.ToString(), () => ChangeEntry(d, k), "small-piece");
                b.tooltip = Capital(RawLoad.Name(k));
                b.EnableInClassList("on", d.Wanted == k);
                b.EnableInClassList("low", room > 0 && has == 0);
                b.EnableInClassList("missing", room == 0);
                if (room > 0)
                {
                    var bar = Ui.Box("piece-bar");
                    var fill = Ui.Box("piece-fill");
                    fill.style.width = Length.Percent(100f * has / room);
                    bar.Add(fill);
                    b.Add(bar);
                }
                scroll.Add(b);
            }
            scroll.Add(Piece("entry-other", null, "plus", "Outro", null, () => ShowEntry(d), "small-piece"));

            var now = Boxed(row, "Agora");
            var table = Ui.Box("entry-now");
            table.Add(Ui.Text("Na mesa", "muted"));
            var dots = Ui.Box("row");
            for (int i = 0; i < Warehouse.LoadSize; i++)
            {
                var dot = Ui.Box("slot");
                dot.EnableInClassList("full", i < d.Count);
                dots.Add(dot);
            }
            table.Add(dots);
            now.Add(table);
            var sent = Ui.Box("entry-now");
            sent.Add(Ui.Text("Já mandou", "muted"));
            sent.Add(Ui.Text(d.Sent.ToString(), "entry-sent"));
            now.Add(sent);
        }

        void ChangeEntry(Dock d, RawKind k)
        {
            if (d.Wanted == k) return;
            int old = d.Count;
            game.SetRaw(k, d);
            // Se alguma não coube na estante, o jogo já o disse.
            if (d.Count == 0) Toast($"{game.warehouse.NameOf(d)}: {RawLoad.Name(k)}.{(old == 0 ? "" : old == 1 ? " A peça antiga voltou à estante." : $" As {old} antigas voltaram à estante.")}", false);
            RefreshStrip();
        }

        /// <summary>Porque está parada, e o botão que resolve.</summary>
        void EntryReason(Dock d)
        {
            var (kind, icon, text) = StateOf(d);
            entryWhy.Clear();
            bool show = kind != "ok" && !d.Stopped && !d.off;
            entryWhy.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            entryWhy.EnableInClassList("bad", kind == "no");
            entryWhy.Add(new Icon(icon, 19));
            entryWhy.Add(Ui.Text(text, "why-text"));
            void Fix(string id, string art, string say, Action click, string no = null)
            {
                var b = Ui.IconButton(art, say, click, 18, "primary");
                b.name = id;
                b.SetEnabled(no == null);
                if (no != null) b.tooltip = no;
                entryWhy.Add(b);
            }
            if (game.grid[d.OutCell] == null && text.StartsWith("Falta um")) Fix("why-belt", "belt", "Pôr tapete", () => { game.build.SetMode(BuildMode.Belt); OpenStrip(Strip.Belts, false); });
            else if (text.StartsWith("Falta uma")) Fix("why-shelf", "shelf", "Pôr estante", () => { Pick(d.Wanted); game.build.SetMode(BuildMode.Shelf); });
            else if (text.StartsWith("Acabou")) Fix("why-order", "truck", $"{EntryOrder} · {Ui.Euro(Balance.RawTotal(d.Wanted, EntryOrder))}", () => { if (game.OrderRaw(d.Wanted, EntryOrder)) RefreshStrip(); }, game.RefuseRaw(d.Wanted, EntryOrder));
        }
    }
}
