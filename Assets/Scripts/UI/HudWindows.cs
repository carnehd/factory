using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Janelas grandes: pedidos, encomendar material, o que está na fábrica e adicionar máquinas.</summary>
    public sealed partial class Hud
    {
        public enum Window { None, Orders, Material, Placed, Add, Accounts, Entry, Upgrades }

        readonly VisualElement window;
        readonly Button addButton;
        readonly Label alert, materialAlert;
        readonly Dictionary<Window, Button> railButtons = new Dictionary<Window, Button>();
        Window opened;
        public Window Opened => opened;
        int tab;
        string structure;

        public void Open(Window w) => Open(w, 0);

        void Open(Window w, int onTab)
        {
            opened = w;
            tab = onTab;
            foreach (var r in railButtons) r.Value.EnableInClassList("on", r.Key == w);
            addButton.EnableInClassList("on", w == Window.Add);
            toast.EnableInClassList("in-window", w != Window.None);
            window.style.display = w != Window.None ? DisplayStyle.Flex : DisplayStyle.None;
            if (w == Window.None) { window.Clear(); windowLive.Clear(); return; }
            game.build.Drop();
            if (game.build.Mode != BuildMode.Select)
            {
                game.build.SetMode(BuildMode.Select);
            }
            ShowCard(null);
            if (MenuOpen) ShowMenu(false);
            ShowHelp(false);
            Rebuild();
        }

        void Rebuild()
        {
            var at = window.Q<ScrollView>()?.scrollOffset ?? default;
            window.Clear();
            windowLive.Clear();
            structure = Structure();
            switch (opened)
            {
                case Window.Orders: BuildOrders(); break;
                case Window.Material: BuildMaterial(); break;
                case Window.Placed: BuildPlaced(); break;
                case Window.Add: BuildAdd(); break;
                case Window.Accounts: BuildAccounts(); break;
                case Window.Entry: BuildEntry(); break;
                case Window.Upgrades: BuildUpgrades(); break;
            }
            // Refazer a lista não a faz saltar para o princípio.
            if (at != default && window.Q<ScrollView>() is ScrollView now) now.schedule.Execute(() => now.scrollOffset = at);
        }

        void TickWindow()
        {
            int bad = 0;
            foreach (var e in game.grid.entities) if ((e is Machine m && StateOf(m).kind == "no") || (e is Dock d && !d.off && !game.warehouse.Reaches(d)) || (e is LiftStation l && !l.off && l.Blocked >= 0)) bad++;
            alert.text = bad.ToString();
            alert.style.display = bad > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            materialAlert.style.display = Warning() != "" ? DisplayStyle.Flex : DisplayStyle.None;
            if (opened == Window.None) return;
            // Não se refaz nada enquanto se está a carregar num botão.
            if (structure != Structure() && (Mouse.current == null || !Mouse.current.leftButton.isPressed)) { Rebuild(); return; }
            foreach (var a in windowLive) a();
        }

        /// <summary>O que obriga a refazer a janela: coisas a mais ou a menos na lista.</summary>
        string Structure()
        {
            if (opened == Window.Accounts && tab > 0) return tab == 1 ? game.accounts.Today.day.ToString() : game.Delivered.ToString();
            if (opened == Window.Upgrades) return game.Restock.ToString() + game.care.Auto;
            if (opened == Window.Accounts) return game.InDebt + " " + (game.orders.Current == game.orders.simple);
            if (opened == Window.Entry) return entry.removed ? "x" : entry.Wanted + " " + entry.Stopped + " " + game.warehouse.HasShelf(entry.Wanted) + " " + (entry.Count > 0);
            if (opened != Window.Placed) return "";
            var s = new System.Text.StringBuilder();
            foreach (var l in game.lines.all) s.Append(l.GetHashCode()).Append(' ');
            foreach (var z in game.zones.all) s.Append(z.id).Append(' ');
            foreach (var f in game.warehouse.trucks) s.Append(f.type).Append(f.color).Append(' ');
            foreach (var e in game.grid.entities) if (e.Removable || e is Dock) s.Append(e.GetHashCode()).Append(e is Belt b ? (int)b.kind * 4 + b.level : 0).Append(' ');
            return s.ToString();
        }

        // ---------- Peças das janelas ----------

        /// <summary>Cabeçalho com título, separadores e X. Devolve o corpo da janela.</summary>
        VisualElement Frame(string title, params string[] tabs)
        {
            var head = Ui.Box("row", "window-head");
            head.Add(Ui.Text(title, "window-title"));
            for (int i = 0; i < tabs.Length; i++)
            {
                int ii = i;
                var b = Ui.Button(tabs[i], () => { tab = ii; chosen = null; Rebuild(); }, "tab");
                b.name = "tab-" + i;
                b.EnableInClassList("on", tab == i);
                head.Add(b);
            }
            head.Add(Ui.Box("grow"));
            var close = Ui.IconButton("x", null, () => Open(Window.None), 19, "square", "window-close");
            close.name = "window-close";
            head.Add(close);
            window.Add(head);
            var body = Ui.Box("row", "window-body");
            window.Add(body);
            return body;
        }

        static ScrollView Scroll(params string[] classes)
        {
            var s = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            foreach (var c in classes) s.AddToClassList(c);
            return s;
        }

        /// <summary>Grelha de colunas iguais.</summary>
        static void Grid(VisualElement to, int columns, List<VisualElement> items, string rowClass)
        {
            VisualElement row = null;
            for (int i = 0; i < Mathf.CeilToInt(items.Count / (float)columns) * columns; i++)
            {
                if (i % columns == 0) to.Add(row = Ui.Box("row", "grid-row", rowClass));
                var cell = i < items.Count ? items[i] : Ui.Box("blank");
                cell.AddToClassList("grid-cell");
                if (i % columns == columns - 1) cell.AddToClassList("last");
                row.Add(cell);
            }
        }

        static VisualElement Row(VisualElement pic, bool on, Action click)
        {
            var r = Ui.Box("row", "list-row");
            r.EnableInClassList("on", on);
            r.Add(pic);
            if (click == null) return r;
            r.pickingMode = PickingMode.Position;
            r.AddToClassList("clickable");
            r.RegisterCallback<ClickEvent>(_ => click());
            return r;
        }

        static VisualElement Names(string name, string under)
        {
            var b = Ui.Box("names");
            b.Add(Ui.Text(name, "row-name", "wrap"));
            if (under != null) b.Add(Ui.Text(under, "muted", "wrap"));
            return b;
        }

        static Button Inner(Button b) { b.RegisterCallback<ClickEvent>(e => e.StopPropagation()); return b; }

        static string Capital(string s) => char.ToUpper(s[0]) + s.Substring(1);

        // ---------- Pedidos ----------

        void BuildOrders()
        {
            var book = game.orders;
            var body = Frame("Pedidos", "Agora", "Feitos  " + (book.done.Count + book.Older));
            if (tab == 1) { BuildDone(body); return; }
            var o = book.Current;
            bool project = o.project != null;

            var big = Ui.Box("order-big");
            var head = Ui.Box("row", "between");
            head.Add(Ui.Text(project ? $"{OrderBook.RocketCount} foguetões" : o.title, "big-title", "wrap", "grow"));
            int have = o.delivered, want = o.quantity;
            if (project) { have = want = 0; foreach (var p in book.projectParts) { have += p.delivered; want += p.quantity; } }
            head.Add(Ui.Text($"{have} de {want}", "value"));
            big.Add(head);
            var view = Ui.Box("order-view");
            view.style.backgroundImage = Background.FromRenderTexture(OrderImage);
            big.Add(view);
            big.Add(Ui.Bar(have / (float)want));
            body.Add(big);

            var rows = Ui.Box("column", "grow", "order-rows");
            if (project) foreach (var p in book.projectParts) rows.Add(OrderRow(p, p.part, p == o));
            else rows.Add(OrderRow(o, o.title, true));
            if (o.parts != null)
                for (int i = 0; i < 2; i++)
                {
                    var r = Row(Pic(thumbs.Part(o.title + i, o.parts[i]), null, "small-pic"), false, null);
                    r.Add(Names($"Peça {i + 1}: {o.partNames[i].ToLower()}", i == 0 ? "Entra pelo tapete" : "Entra pelo lado do braço"));
                    rows.Add(r);
                }
            else if (!project)
            {
                var r = Row(Pic(thumbs.Raw(o.raw), null, "small-pic"), false, null);
                r.Add(Names(o.raw.ToString(), "Começa com este material"));
                r.Add(Ui.Box("grow"));
                var get = Ui.IconButton("truck", "Encomendar", () => { Pick(o.raw); Open(Window.Material); }, 19, "blue");
                get.name = "order-raw";
                r.Add(get);
                rows.Add(r);
            }
            var tip = Ui.Box("tip");
            tip.Add(Ui.Text("Como se faz", "section"));
            tip.Add(Ui.Text(Tip(o), "wrap"));
            rows.Add(tip);
            body.Add(rows);

            var next = Ui.Box("inner", "next-orders");
            next.Add(Ui.Text("A seguir", "title"));
            int n = 0;
            foreach (var u in book.Upcoming)
            {
                if (++n > 4) break;
                var r = Ui.Box("row", "between", "white-row");
                r.Add(Names(u.title, u.quantity + " peças"));
                r.Add(Ui.Text(Ui.Euro(u.price), "value"));
                next.Add(r);
            }
            if (n == 0) next.Add(Ui.Text("Peças especiais, sempre diferentes.", "muted", "wrap"));
            next.Add(Ui.Box("grow"));
            if (o != book.simple)
            {
                var simple = Ui.Button($"Encomenda simples: {Ui.Euro(book.simple.price)} cada", game.TakeSimpleOrder, "white", "simple-order");
                simple.name = "order-simple";
                simple.tooltip = "Só precisa de uma lâmina, e o material está incluído.";
                next.Add(simple);
            }
            var skip = Ui.Button(o == book.simple ? "Voltar aos outros pedidos" : "Passar este pedido à frente", game.SkipOrder, "white");
            skip.name = "order-skip";
            next.Add(skip);
            body.Add(next);
        }

        /// <summary>O que o pedido explica, com o material e a cor quando contam.</summary>
        public static string Tip(Order o) => o.hint + (o.target.substance != Substance.Madeira ? $" Material: {o.target.substance.ToString().ToLower()}." : "") + (o.paint >= 0 ? $" Cor: {FaceTag.PaintNames[o.paint].ToLower()}." : "");

        VisualElement OrderRow(Order o, string name, bool now)
        {
            var r = Row(Pic(thumbs.Part(o.title, o.target), null, "small-pic"), now, null);
            r.Add(Names(name, o.paint >= 0 ? FaceTag.PaintNames[o.paint] : o.target.substance.ToString()));
            var mid = Ui.Box("grow", "order-progress");
            var line = Ui.Box("row", "between");
            line.Add(Ui.Text($"{o.delivered} de {o.quantity}", "value"));
            if (o.delivered >= o.quantity) line.Add(Ui.Chip("ok", "check", "Feito")); else if (now) line.Add(Ui.Chip("hm", "play", "A fazer agora"));
            mid.Add(line);
            mid.Add(Ui.Segments(o.delivered, o.quantity));
            r.Add(mid);
            var price = Ui.Box("price-col");
            price.Add(Ui.Text(Ui.Euro(o.price), "row-name"));
            price.Add(Ui.Text("cada", "muted"));
            r.Add(price);
            return r;
        }

        void BuildDone(VisualElement body)
        {
            var list = Scroll("grow");
            body.Add(list);
            if (game.orders.done.Count == 0) list.Add(Ui.Text("Ainda não acabaste nenhum pedido.", "muted"));
            for (int i = game.orders.done.Count - 1; i >= 0; i--)
            {
                var o = game.orders.done[i];
                var r = Row(Pic(thumbs.Part(o.title, o.target), null, "small-pic"), false, null);
                r.Add(Names(o.title, o.quantity + " peças"));
                r.Add(Ui.Box("grow"));
                r.Add(Ui.Chip("ok", "check", "Feito"));
                r.Add(Ui.Text(Ui.Euro(o.quantity * o.price), "row-name", "done-price"));
                list.Add(r);
            }
        }

        // ---------- Material ----------

        /// <summary>Material escolhido: é o que se encomenda, e o da estante que se vai pôr.</summary>
        public RawKind Picked { get; private set; }
        RawForm lastForm;
        int amount = Warehouse.Amounts[1];

        public void Pick(RawKind k)
        {
            Picked = k;
            if (k.substance != Substance.Areia) lastForm = k.form;
            // A estante que se tem na mão passa a ser deste material.
            if (game.build.Mode == BuildMode.Shelf) game.build.SetMode(BuildMode.Shelf);
            RefreshRaw();
        }

        void PickMaterial(Substance m) => Pick(m == Substance.Areia ? RawKind.Sand : new RawKind(lastForm, m));

        public void RefreshRaw() { if (opened == Window.Material) Rebuild(); }

        void OrderRaw()
        {
            string over = Over();
            if (!game.OrderRaw(Picked, amount)) return;
            Toast($"Vem aí um camião com {RawLoad.Title(Picked, amount)}.{(over != null ? " " + over : "")}", false);
            foreach (var a in windowLive) a();
        }

        /// <summary>O que, desta encomenda, não vai caber nas estantes e fica no pátio, ou null.</summary>
        string Over()
        {
            int n = amount - game.warehouse.Room(Picked);
            return n <= 0 ? null : n >= amount ? "As estantes estão cheias: fica no pátio." : $"Nas estantes não cabe tudo: {n} {(n == 1 ? "peça fica" : "peças ficam")} no pátio.";
        }

        /// <summary>Uma carga presa atrás de outra, com o pátio cheio.</summary>
        public string Jammed() => game.warehouse.Jam() is var (front, back) ? $"Pátio cheio: {RawLoad.Name(front)} à frente de {RawLoad.Name(back)}. Devolve uma carga ou arranja-lhe lugar." : "";

        /// <summary>O que está a impedir a linha de receber material, ou "".</summary>
        string Warning()
        {
            var w = game.warehouse;
            var lost = w.Homeless;
            if (Jammed() is var jam && jam != "") return jam;
            // Com a fábrica parada, a empilhadora ainda não deu pela estante nova.
            if (lost != null && w.RoomFor(lost.Value, Vector3.zero) == null) return w.HasShelf(lost.Value) ? $"As estantes de {RawLoad.Name(lost.Value)} estão cheias. O resto espera no pátio." : $"Lá fora há {RawLoad.Name(lost.Value)} sem lugar. Põe uma estante desse material.";
            if (w.Unlinked() is string no) return no;
            if (game.RestockNo is string stop) return stop;
            foreach (var d in w.docks)
            {
                if (d.off) continue;
                if (!w.HasShelf(d.Wanted)) return $"A {w.NameOf(d).ToLower()} precisa de uma estante de {RawLoad.Name(d.Wanted)}.";
                if (w.Stored(d.Wanted) + w.Outside(d.Wanted) == 0) return $"Acabaram: {RawLoad.Name(d.Wanted)}. Encomenda mais.";
            }
            return "";
        }

        static RawKind Typical(Substance m) => m switch
        {
            Substance.Madeira => new RawKind(RawForm.Rolo, m), Substance.Ferro => new RawKind(RawForm.Barra, m), Substance.Areia => RawKind.Sand, _ => new RawKind(RawForm.Chapa, m)
        };

        void BuildMaterial()
        {
            var body = Frame("Encomendar material");
            var w = game.warehouse;
            var materials = Ui.Box("materials-col");
            foreach (var m in Warehouse.Materials)
            {
                var mm = m;
                var b = Ui.Button("", () => PickMaterial(mm), "material");
                b.name = "raw-" + m;
                b.Add(thumbs.Load(Typical(m)));
                b.Add(Ui.Text(m.ToString(), "icon-name"));
                b.EnableInClassList("on", Picked.substance == m);
                materials.Add(b);
            }
            body.Add(materials);

            var middle = Ui.Box("column", "grow", "forms-col");
            if (Picked.substance == Substance.Areia)
            {
                var sand = Ui.Box("inner", "grow", "sand");
                sand.Add(thumbs.Load(RawKind.Sand));
                sand.Add(Ui.Text("A areia chega em caixas. Com um forno na linha, sai vidro com a forma que desenhares.", "wrap"));
                middle.Add(sand);
            }
            else
            {
                var forms = new List<VisualElement>();
                foreach (var f in Warehouse.Forms)
                {
                    var k = new RawKind(f, Picked.substance);
                    var b = Ui.Button("", () => Pick(k), "form");
                    b.name = "raw-" + f;
                    b.Add(thumbs.Raw(k));
                    b.Add(Ui.Text(RawLoad.FormName(f, k.substance), "icon-name"));
                    b.Add(Ui.Text(Ui.Euro(Balance.RawPrice(k)), "muted", "form-price"));
                    b.EnableInClassList("on", Picked.form == f);
                    forms.Add(b);
                }
                var grid = Ui.Box("grow", "forms");
                Grid(grid, 4, forms, "fill-row");
                middle.Add(grid);
            }
            middle.Add(Buying());
            body.Add(middle);

            var side = Ui.Box("inner", "coming");
            side.Add(LiveBox(windowLive, Warning, () =>
            {
                var t = Ui.Text(Warning(), "warning-box", "wrap");
                t.style.display = Warning() != "" ? DisplayStyle.Flex : DisplayStyle.None;
                return t;
            }));
            side.Add(LiveBox(windowLive, () => game.LastOrder is var (k, n) ? $"{k}{n}{game.RefuseRaw(k, n)}{game.RefuseRaw(Picked, amount)}" : "", () => game.LastOrder is var (k, n) ? Again(k, n) : Ui.Box()));
            var lists = Scroll("grow");
            side.Add(lists);
            lists.Add(Ui.Text("A caminho", "title"));
            lists.Add(LiveBox(windowLive, () => { string k = ""; foreach (var c in w.yard.OnTheWay()) if (c.stage < 2) k += $"{c.kind}{c.count}{c.stage} "; return k; }, () =>
            {
                var box = Ui.Box();
                var all = w.yard.OnTheWay().FindAll(c => c.stage < 2);
                if (all.Count == 0) box.Add(Ui.Text("Nada. Encomenda e vem um camião.", "muted", "wrap"));
                for (int i = 0; i < all.Count && i < 2; i++) box.Add(Way(all[i].kind, all[i].count, all[i].stage));
                if (all.Count > 2) box.Add(Ui.Text($"e mais {all.Count - 2}", "muted"));
                return box;
            }));
            giving = null;
            lists.Add(LiveBox(windowLive, YardKey, YardList));
            lists.Add(Ui.Text("Nas estantes", "title", "shelves-title"));
            lists.Add(LiveBox(windowLive, () => { string k = ""; foreach (var s in w.shelves) k += $"{s.kind}{s.Count} "; return k; }, () =>
            {
                var box = Ui.Box();
                var kinds = new List<RawKind>();
                foreach (var s in w.shelves) if (!kinds.Contains(s.kind)) kinds.Add(s.kind);
                if (kinds.Count == 0) box.Add(Ui.Text("Ainda não há estantes.", "muted"));
                foreach (var k in kinds)
                {
                    int room = w.shelves.FindAll(s => s.kind == k).Count * Shelf.Capacity;
                    var r = Ui.Box("shelf-line");
                    var names = Ui.Box("row", "between");
                    names.Add(Ui.Text(Capital(RawLoad.Name(k)), "muted"));
                    names.Add(Ui.Text($"{w.Stored(k)} de {room}", "value"));
                    r.Add(names);
                    r.Add(Ui.Bar(w.Stored(k) / (float)room));
                    box.Add(r);
                }
                return box;
            }));
            body.Add(side);
        }

        /// <summary>O botão de repetir a última encomenda, com o preço de hoje ou o que a impede.</summary>
        VisualElement Again(RawKind k, int n)
        {
            string no = game.RefuseRaw(k, n);
            var b = Ui.IconButton("rot", null, () => { Pick(k); amount = n; Rebuild(); OrderRaw(); }, 26, "primary", "again");
            b.name = "raw-again";
            var t = Ui.Box("names", "grow");
            t.Add(Ui.Text(RawLoad.Title(k, n), "value", "wrap"));
            t.Add(Ui.Text("Repetir: " + Ui.Euro(Balance.RawTotal(k, n)), "again-price", "wrap"));
            b.Add(t);
            b.SetEnabled(no == null);
            var box = Ui.Box();
            box.Add(b);
            // O mesmo motivo já está ao lado quando é este o material escolhido.
            if (no == null || no == game.RefuseRaw(Picked, amount)) return box;
            var why = Ui.Text(no, "below", "wrap", "raw-note");
            why.name = "raw-again-no";
            box.Add(why);
            return box;
        }

        /// <summary>A carga do pátio que se está quase a devolver: falta dizer que sim.</summary>
        RawLoad giving;

        string YardKey()
        {
            string k = giving != null ? "?" : "";
            foreach (var (bay, l) in game.warehouse.yard.Landings()) k += $"{bay}{l.kind}{l.count}{(game.warehouse.yard.Held(bay) ? "h" : "")}{(l == giving ? "!" : "")} ";
            return k;
        }

        /// <summary>As cargas pousadas no pátio, cada uma com o botão de a devolver.</summary>
        VisualElement YardList()
        {
            var box = Ui.Box();
            var yard = game.warehouse.yard;
            var all = yard.Landings();
            var head = Ui.Box("row", "between", "shelves-title");
            head.Add(Ui.Text("No pátio", "title"));
            head.Add(Ui.Text($"{all.Count} de {Yard.Bays}", "value"));
            box.Add(head);
            if (all.Count == 0) box.Add(Ui.Text("Vazio.", "muted"));
            foreach (var (bay, load) in all)
            {
                int at = bay;
                var l = load;
                int back = Game.ReturnOf(l);
                bool sure = l == giving;
                var r = Ui.Box("way", "yard-load");
                r.Add(Ui.Text(sure ? back > 0 ? $"Recebes {Ui.Euro(back).Replace(' ', '\u00a0')}" : "Não dá dinheiro" : RawLoad.Title(l.kind, l.count), "value", "grow", "wrap"));
                void Press(string name, string text, Action act, params string[] classes)
                {
                    var b = Ui.Button(text, () => { act(); foreach (var a in windowLive) a(); }, classes);
                    b.name = name + at;
                    b.SetEnabled(!yard.Held(at));
                    r.Add(b);
                }
                if (sure)
                {
                    Press("yard-yes-", "Sim", () => { giving = null; if (yard.LoadAt(at) == l) game.ReturnRaw(at); }, "small", "on");
                    Press("yard-no-", "Não", () => giving = null, "small");
                }
                else Press("yard-back-", "Devolver", () => giving = l, "small");
                box.Add(r);
            }
            return box;
        }

        /// <summary>Quantidade, encomendar, pôr estante e usar na linha.</summary>
        VisualElement Buying()
        {
            var w = game.warehouse;
            var buy = Ui.Box("inner", "buy");
            var line = Ui.Box("row");
            int at = Array.IndexOf(Warehouse.Amounts, amount);
            void Step(string name, string icon, int to)
            {
                var b = Ui.IconButton(icon, null, () => { amount = Warehouse.Amounts[to]; Rebuild(); }, 19, "square", "white", "step-amount");
                b.name = name;
                b.SetEnabled(to >= 0 && to < Warehouse.Amounts.Length);
                line.Add(b);
            }
            Step("amount-less", "minus", at - 1);
            var number = Ui.Box("amount");
            number.Add(Ui.Text(amount.ToString(), "amount-number"));
            number.Add(Ui.Text(amount == Warehouse.LoadSize ? "1 carga" : amount / Warehouse.LoadSize + " cargas", "muted"));
            line.Add(number);
            Step("amount-more", "plus", at + 1);
            var stock = Ui.Box("grow", "stock");
            stock.Add(Ui.Text(Capital(RawLoad.Name(Picked)), "value"));
            stock.Add(LiveText(windowLive, () => $"{w.Stored(Picked)} nas estantes, {w.Outside(Picked)} a chegar", "muted"));
            line.Add(stock);
            int price = Balance.RawTotal(Picked, amount);
            var order = Ui.IconButton("truck", "Encomendar: " + Ui.Euro(price), OrderRaw, 28, "primary", "order-button");
            order.name = "raw-order";
            void Allow() => order.SetEnabled(game.RefuseRaw(Picked, amount) == null);
            Allow();
            windowLive.Add(Allow);
            line.Add(order);
            buy.Add(line);

            var second = Ui.Box("row", "buy-more");
            var place = Ui.IconButton("plus", "Pôr estante", () => game.build.SetMode(BuildMode.Shelf), 15, "white");
            place.name = "raw-shelf";
            second.Add(place);
            for (int i = 0; i < w.docks.Count; i++)
            {
                var d = w.docks[i];
                bool used = d.Wanted == Picked;
                string text = w.docks.Count == 1 ? used ? "Em uso na linha" : "Usar na linha" : w.NameOf(d);
                var use = Ui.IconButton(used ? "check" : "play", text, () => game.SetRaw(Picked, d), 15, used ? "on" : "white");
                use.name = i == 0 ? "raw-use" : "raw-use-" + i;
                second.Add(use);
            }
            second.Add(Ui.Box("grow"));
            int each = Balance.RawPrice(Picked), off = Balance.RawDiscount(amount);
            var cost = Ui.Text($"{Ui.Euro(each)} cada{(price < each * amount ? $", menos {off}%" : "")}", "value", "raw-price");
            cost.name = "raw-price";
            second.Add(cost);
            buy.Add(second);
            // Uma linha só, quando há alguma coisa a dizer antes de comprar.
            (string text, string look) Note() =>
                game.RefuseRaw(Picked, amount) is string no ? (no, "below")
                : game.InDebt ? ("Vai somar-se à dívida.", "below")
                : game.Tight(price) is string tight ? (tight, "below")
                : Over() is string over ? (over, "muted")
                : game.orders.Current == game.orders.simple && Picked == game.orders.simple.raw ? ("O material da encomenda simples já vem incluído.", "muted") : ("", "muted");
            buy.Add(LiveBox(windowLive, () => Note().text, () =>
            {
                var n = Ui.Text(Note().text, Note().look, "wrap", "raw-note");
                n.style.display = Note().text == "" ? DisplayStyle.None : DisplayStyle.Flex;
                return n;
            }));
            return buy;
        }

        static readonly (string icon, string text)[] stages = { ("list", "Encomendado"), ("truck", "No camião"), ("box", "Lá fora, à espera da empilhadora"), ("check", "Na estante") };

        static VisualElement Way(RawKind kind, int count, int stage)
        {
            var b = Ui.Box("way");
            b.Add(Ui.Text($"{count} {RawLoad.Name(kind)}", "value"));
            var r = Ui.Box("row", "way-line");
            for (int i = 0; i < stages.Length; i++)
            {
                if (i > 0) { var l = Ui.Box("way-bar"); l.EnableInClassList("done", i <= stage); r.Add(l); }
                var d = Ui.Box("way-dot");
                d.EnableInClassList("done", i <= stage);
                d.Add(new Icon(stages[i].icon, 16));
                r.Add(d);
            }
            b.Add(r);
            b.Add(Ui.Text(stages[stage].text, "muted"));
            return b;
        }

        // ---------- Melhorias ----------

        void BuildUpgrades()
        {
            var body = Frame("Melhorias");
            var list = Scroll("grow");
            body.Add(list);
            var dot = Ui.Box("fork-dot", "upgrade-dot");
            dot.Add(new Icon("truck", 34));
            var r = Row(dot, false, null);
            var about = Names("Reposição automática", "Cada estante tem um mínimo. Abaixo dele, o material encomenda-se sozinho.");
            about.AddToClassList("wide");
            r.Add(about);
            r.Add(Ui.Box("grow"));
            if (game.Restock)
            {
                r.Add(Ui.Chip("ok", "check", "Comprada"));
                var shelves = Ui.IconButton("pen", "Escolher mínimos", () => Open(Window.Placed, 3), 18, "blue");
                shelves.name = "upgrade-shelves";
                r.Add(shelves);
            }
            else
            {
                r.Add(LiveBox(windowLive, () => game.Money < Balance.RestockPrice ? game.Short(Balance.RestockPrice) : "", () => Ui.Text(game.Money < Balance.RestockPrice ? game.Short(Balance.RestockPrice) : "", "below")));
                var buy = Ui.IconButton("coin", Ui.Euro(Balance.RestockPrice), () => { if (game.BuyRestock()) Rebuild(); }, 20, "primary");
                buy.name = "upgrade-restock";
                void Allow() => buy.SetEnabled(game.Money >= Balance.RestockPrice);
                Allow();
                windowLive.Add(Allow);
                r.Add(buy);
            }
            list.Add(r);

            dot = Ui.Box("fork-dot", "upgrade-dot");
            dot.Add(new Icon("gear", 34));
            r = Row(dot, false, null);
            about = Names("Manutenção automática", "Trata sozinha do desgaste dos tapetes, para andarem sempre como novos.");
            about.AddToClassList("wide");
            r.Add(about);
            r.Add(Ui.Box("grow"));
            if (game.care.Auto) r.Add(Ui.Chip("ok", "check", "Comprada"));
            else
            {
                string Short() => game.Money < Balance.CarePrice ? game.Short(Balance.CarePrice) : "";
                r.Add(LiveBox(windowLive, Short, () => Ui.Text(Short(), "below")));
                var buy = Ui.IconButton("coin", Ui.Euro(Balance.CarePrice), () => { if (game.BuyCare()) Rebuild(); }, 20, "primary");
                buy.name = "upgrade-care";
                void Allow() => buy.SetEnabled(game.Money >= Balance.CarePrice);
                Allow();
                windowLive.Add(Allow);
                r.Add(buy);
            }
            list.Add(r);
        }

        // ---------- Definições de uma entrada ----------

        Dock entry;

        /// <summary>O menu que se abre no ecrã de uma entrada.</summary>
        public void ShowEntry(Dock d)
        {
            entry = d;
            Open(Window.Entry);
        }

        void BuildEntry()
        {
            var d = entry;
            if (d == null || d.removed) { window.schedule.Execute(() => Open(Window.None)); return; }
            var w = game.warehouse;
            var now = d.Wanted;
            var body = Frame("Definições: " + w.NameOf(d).ToLower());

            // O que recebe: carregar num material ou numa forma muda logo.
            var materials = Ui.Box("materials-col");
            foreach (var m in Warehouse.Materials)
            {
                var mm = m;
                var b = Ui.Button("", () => { game.SetRaw(mm == Substance.Areia ? RawKind.Sand : new RawKind(now.substance == Substance.Areia ? Typical(mm).form : now.form, mm), d); Rebuild(); }, "material");
                b.name = "entry-" + m;
                b.Add(thumbs.Load(Typical(m)));
                b.Add(Ui.Text(m.ToString(), "icon-name"));
                b.EnableInClassList("on", now.substance == m);
                materials.Add(b);
            }
            body.Add(materials);

            var middle = Ui.Box("column", "grow", "forms-col");
            middle.Add(Ui.Text("O que esta entrada recebe", "title"));
            if (now.substance == Substance.Areia)
            {
                var sand = Ui.Box("inner", "grow", "sand");
                sand.Add(thumbs.Load(RawKind.Sand));
                sand.Add(Ui.Text("A areia chega em caixas.", "wrap"));
                middle.Add(sand);
            }
            else
            {
                var forms = new List<VisualElement>();
                foreach (var f in Warehouse.Forms)
                {
                    var k = new RawKind(f, now.substance);
                    var b = Ui.Button("", () => { game.SetRaw(k, d); Rebuild(); }, "form");
                    b.name = "entry-form-" + f;
                    b.Add(thumbs.Raw(k));
                    b.Add(Ui.Text(RawLoad.FormName(f, k.substance), "icon-name"));
                    b.EnableInClassList("on", now.form == f);
                    forms.Add(b);
                }
                var grid = Ui.Box("grow", "forms");
                Grid(grid, 4, forms, "fill-row");
                middle.Add(grid);
            }
            body.Add(middle);

            var side = Ui.Box("inner", "placed-side");
            var head = Ui.Box("row", "placed-head");
            head.Add(Pic(thumbs.Dock(), null, "mid-pic"));
            head.Add(Ui.Text(w.NameOf(d), "title", "wrap", "grow"));
            side.Add(head);
            side.Add(StateChip(windowLive, () => StateOf(d)));
            side.Add(LiveFact(windowLive, "Recebe", () => RawLoad.Name(d.Wanted)));
            side.Add(LiveFact(windowLive, "Na mesa", () => d.Count == 1 ? "1 peça" : d.Count + " peças"));
            side.Add(LiveFact(windowLive, "Nas estantes", () => w.Stored(d.Wanted).ToString()));
            side.Add(LiveFact(windowLive, "Já mandou para a linha", () => d.Sent.ToString()));
            side.Add(Ui.Box("grow"));
            var box = Ui.Box("action-grid");
            void Add(string name, string icon, string text, Action click, string colour, bool on = true)
            {
                var b = Ui.IconButton(icon, text, click, 17, colour);
                b.name = "entry-" + name;
                b.SetEnabled(on);
                box.Add(b);
            }
            Add("halt", d.Stopped ? "play" : "pause", d.Stopped ? "Arrancar" : "Parar", () => { game.HaltEntry(d, !d.Stopped); Rebuild(); }, d.Stopped ? "primary" : "red");
            Add("empty", "back", "Esvaziar mesa", () => { game.EmptyEntry(d); Rebuild(); }, "blue", d.Stopped && d.Count > 0);
            Add("order", "truck", "Encomendar", () => { Pick(d.Wanted); Open(Window.Material); }, "blue");
            Add("move", "move", "Mover", () => game.build.StartMove(d, true), "blue");
            side.Add(box);
            body.Add(side);
        }

        // ---------- O que está na fábrica ----------

        Entity chosen;

        /// <summary>Abre a lista do que está na fábrica com esta coisa escolhida.</summary>
        void ShowPlaced(Entity e)
        {
            chosen = e;
            Open(Window.Placed, e is LiftStation ? 2 : e is Shelf ? 3 : e is Dock ? 7 : 0);
        }

        void BuildPlaced()
        {
            var machines = new List<Machine>();
            var lifts = new List<LiftStation>();
            var shelves = new List<Shelf>();
            var belts = new SortedDictionary<ConveyorKind, int>();
            int cells = 0;
            foreach (var e in game.grid.entities)
            {
                if (e is Machine m) machines.Add(m);
                else if (e is LiftStation l) lifts.Add(l);
                else if (e is Shelf s) shelves.Add(s);
                else if (e is Belt b) { belts.TryGetValue(b.kind, out int n); belts[b.kind] = n + 1; cells++; }
            }
            var body = Frame("Na fábrica", "Máquinas  " + machines.Count, "Tapetes  " + cells, "Elevadores  " + lifts.Count, "Estantes  " + shelves.Count, "Empilhadoras  " + game.warehouse.trucks.Count, "Guardadas  " + game.lines.all.Count, "Zonas  " + game.zones.all.Count, "Entradas  " + game.warehouse.docks.Count);
            var list = Scroll("grow");
            body.Add(list);
            void Nothing(string text) => list.Add(Ui.Text(text, "muted", "wrap"));
            Action Choose(Entity e) => () => { chosen = e; Rebuild(); };
            if (chosen == null || chosen.removed)
                chosen = tab == 0 && machines.Count > 0 ? machines[0] : tab == 2 && lifts.Count > 0 ? lifts[0] : tab == 3 && shelves.Count > 0 ? shelves[0] : tab == 7 ? game.dock : null;

            switch (tab)
            {
                case 0:
                    if (machines.Count == 0) Nothing("Ainda não puseste nenhuma máquina. Carrega em \"Adicionar máquina\".");
                    foreach (var m in machines)
                    {
                        var mm = m;
                        var r = Row(Pic(thumbs.Machine(m.bp), IconOf(m.bp), "small-pic"), chosen == m, Choose(m));
                        r.Add(Names(NameOf(m), FactoryGrid.Levels > 1 ? "Nível " + (FactoryGrid.Level(m.center) + 1) : StepsOf(m.bp)));
                        var state = StateChip(windowLive, () => StateOf(mm));
                        state.AddToClassList("state-col");
                        r.Add(state);
                        r.Add(Ui.Box("grow"));
                        var made = Ui.Box("price-col");
                        made.Add(LiveText(windowLive, () => mm.Made.ToString(), "row-name"));
                        made.Add(Ui.Text("feitas", "muted"));
                        r.Add(made);
                        var edit = Inner(Ui.IconButton("pen", "Editar", () => game.OpenWorkshop(mm.bp), 18, "blue"));
                        edit.name = "placed-edit";
                        r.Add(edit);
                        list.Add(r);
                    }
                    break;
                case 1:
                    if (cells == 0) Nothing("Ainda não há tapetes. Carrega em \"Tapete\", em baixo, e arrasta no chão.");
                    if (cells > 0) CareRow(list);
                    GroupRows(list);
                    foreach (var b in belts)
                    {
                        var r = Row(Pic(thumbs.Belt(b.Key), null, "small-pic"), false, null);
                        var about = Names(Conveyor.Names[(int)b.Key], Conveyor.About[(int)b.Key]);
                        about.AddToClassList("wide");
                        r.Add(about);
                        r.Add(Ui.Box("grow"));
                        for (int l = 0; l < Balance.BeltLevels; l++)
                        {
                            int ll = l, has = game.grid.entities.FindAll(e => e is Belt t && t.kind == b.Key && t.level == ll).Count;
                            var c = Ui.Box("price-col", "zone-stat");
                            c.Add(Ui.Text(Pace(Balance.BeltSpeed(b.Key, l)), "row-name"));
                            c.Add(Ui.Text($"nível {l + 1}: {has}", "muted"));
                            r.Add(c);
                        }
                        var n = Ui.Box("price-col");
                        n.Add(Ui.Text(b.Value.ToString(), "row-name"));
                        n.Add(Ui.Text("células", "muted"));
                        r.Add(n);
                        list.Add(r);
                    }
                    return;
                case 2:
                    if (lifts.Count == 0) Nothing("Ainda não há elevadores.");
                    foreach (var l in lifts)
                    {
                        var ll = l;
                        var r = Row(Pic(thumbs.Elevator(l.kind), null, "small-pic"), chosen == l, Choose(l));
                        r.Add(Names(Lift.Names[(int)l.kind], Lift.OneWay(l.kind) ? l.down ? "Só desce" : "Só sobe" : "Sobe e desce"));
                        var state = StateChip(windowLive, () => StateOf(ll));
                        state.AddToClassList("state-col");
                        r.Add(state);
                        list.Add(r);
                    }
                    break;
                case 3:
                    if (shelves.Count == 0) Nothing("Ainda não há estantes.");
                    foreach (var s in shelves)
                    {
                        var ss = s;
                        var r = Row(Pic(thumbs.Rack(s.kind), null, "small-pic"), chosen == s, Choose(s));
                        r.Add(Names(Capital(RawLoad.Name(s.kind)), UsedBy(s.kind) is string at ? Capital(at) : null));
                        var b = Ui.Box("grow", "order-progress");
                        b.Add(LiveText(windowLive, () => $"{ss.Count} de {Shelf.Capacity}{(game.Restock && ss.least > 0 ? $", mínimo {ss.least}" : "")}", "value"));
                        b.Add(LiveBox(windowLive, () => ss.Count.ToString(), () => Ui.Bar(ss.Count / (float)Shelf.Capacity)));
                        r.Add(b);
                        list.Add(r);
                    }
                    break;
                case 7:
                    foreach (var d in game.warehouse.docks)
                    {
                        var dd = d;
                        var r = Row(Pic(thumbs.Dock(), null, "small-pic"), chosen == d, Choose(d));
                        r.Add(Names(game.warehouse.NameOf(d), Capital(RawLoad.Name(d.Wanted))));
                        var state = StateChip(windowLive, () => StateOf(dd));
                        state.AddToClassList("state-col");
                        r.Add(state);
                        list.Add(r);
                    }
                    break;
                case 5: StoredTab(list); return;
                case 6: ZonesTab(list); return;
                default:
                    foreach (var f in game.warehouse.trucks)
                    {
                        var ff = f;
                        var dot = Ui.Box("fork-dot");
                        (dot.style.backgroundColor, dot.style.color) = (Color.Lerp(f.Colour, Color.white, 0.72f), Color.Lerp(f.Colour, Color.black, 0.25f));
                        dot.Add(new Icon("truck", 34));
                        var r = Row(dot, false, null);
                        var about = Names(game.warehouse.NameOf(f), Forklift.TextOf(f.type));
                        about.AddToClassList("wide");
                        r.Add(about);
                        r.Add(Ui.Box("grow"));
                        int who = game.warehouse.trucks.IndexOf(f);
                        var pen = Ui.IconButton("pen", "Trajeto", () => game.build.StartRoute(who, false), 18, "white");
                        pen.name = "forklift-route-" + who;
                        pen.tooltip = game.warehouse.About(f);
                        r.Add(LiveBox(windowLive, () => ff.State, () => ff.State is "À espera" or "Parada" ? Ui.Chip("hm", "pause", ff.State) : Ui.Chip("ok", "play", ff.State)));
                        if (f.Drivable)
                        {
                            var drive = Ui.Button("Conduzir", () => { Open(Window.None); game.DriveForklift(ff); }, "small", "primary");
                            drive.name = "forklift-drive-" + who;
                            r.Add(drive);
                        }
                        r.Add(pen);
                        var gone = Ui.IconButton("trash", "Tirar", () => { if (game.RemoveForklift(ff)) Rebuild(); }, 18, "white");
                        gone.name = "forklift-remove-" + who;
                        r.Add(gone);
                        list.Add(r);
                    }
                    list.Add(Ui.Text("Adicionar empilhadora", "section"));
                    TruckCards(list);
                    list.Add(LiveText(windowLive, () => "Cais: " + game.warehouse.yard.Doing, "muted", "wrap"));
                    return;
            }
            if (chosen == null) return;

            var side = Ui.Box("inner", "placed-side");
            var head = Ui.Box("row", "placed-head");
            head.Add(chosen is Machine pm ? Pic(thumbs.Machine(pm.bp), IconOf(pm.bp), "mid-pic") : Pic(chosen is Dock ? thumbs.Dock() : chosen is LiftStation pl ? thumbs.Elevator(pl.kind) : thumbs.Rack(((Shelf)chosen).kind), null, "mid-pic"));
            head.Add(Ui.Text(chosen is Machine hm ? NameOf(hm) : chosen is Shelf hs ? NameOf(hs) : chosen is Dock hd ? game.warehouse.NameOf(hd) : ((LiftStation)chosen).Title, "title", "wrap", "grow"));
            side.Add(head);
            Describe(side, windowLive, chosen, true);
            side.Add(Ui.Box("grow"));
            side.Add(Actions(chosen, false));
            body.Add(side);
        }

        /// <summary>As linhas guardadas: pôr na fábrica, dar-lhes nome ou vender.</summary>
        void StoredTab(ScrollView list)
        {
            var top = Ui.Box("row", "list-row", "store-top");
            top.Add(Names("Guardar uma linha", "Escolhes uma zona e sai tudo de uma vez. Voltar a pôr é grátis."));
            top[0].AddToClassList("wide");
            top.Add(Ui.Box("grow"));
            var pick = Ui.IconButton("box", "Escolher zona", () => game.build.SetMode(BuildMode.Store), 18, "primary");
            pick.name = "store-zone";
            top.Add(pick);
            list.Add(top);
            if (game.lines.all.Count == 0) list.Add(Ui.Text("Ainda não guardaste nenhuma linha.", "muted"));
            for (int i = 0; i < game.lines.all.Count; i++)
            {
                var l = game.lines.all[i];
                var r = Row(Pic(Plan(l), null, "small-pic"), false, null);
                var names = Ui.Box("names", "wide");
                var name = new TextField { maxLength = 28, value = l.name };
                name.AddToClassList("line-name");
                name.RegisterValueChangedCallback(e => game.RenameLine(l, e.newValue));
                names.Add(name);
                names.Add(Ui.Text($"{l.Contents}. {l.size.x} × {l.size.y} células", "muted"));
                r.Add(names);
                r.Add(Ui.Box("grow"));
                var worth = Ui.Box("price-col");
                worth.Add(Ui.Text(Ui.Euro(l.Value), "row-name"));
                worth.Add(Ui.Text("valor", "muted"));
                r.Add(worth);
                var sell = Inner(Ui.IconButton("trash", "Vender", () => { game.SellLine(l); Rebuild(); }, 17, "white"));
                sell.name = "line-sell-" + i;
                r.Add(sell);
                var put = Inner(Ui.IconButton("move", "Pôr na fábrica", () => game.build.StartLine(l), 18, "blue"));
                put.name = "line-put-" + i;
                r.Add(put);
                list.Add(r);
            }
        }

        /// <summary>As zonas com nome: o que fizeram hoje, mudar-lhes o nome e a cor, ou levá-las inteiras para outro sítio.</summary>
        void ZonesTab(ScrollView list)
        {
            var top = Ui.Box("row", "list-row", "store-top");
            top.Add(Names("Zonas com nome", "Separam a fábrica em áreas e mostram o que cada uma faz e gasta."));
            top[0].AddToClassList("wide");
            top.Add(Ui.Box("grow"));
            var marks = Ui.IconButton("pen", "Marcas no chão", () => game.build.StartMark(MarkTool.Faixa), 18, "white");
            marks.name = "zone-marks";
            top.Add(marks);
            var fresh = Ui.IconButton("plus", "Nova zona", () => game.build.StartMark(MarkTool.Zona), 18, "primary");
            fresh.name = "zone-new";
            top.Add(fresh);
            list.Add(top);
            if (game.zones.all.Count == 0) list.Add(Ui.Text("Ainda não há zonas.", "muted"));
            for (int i = 0; i < game.zones.all.Count; i++)
            {
                var z = game.zones.all[i];
                Button colour = null;
                colour = Ui.Button("", () =>
                {
                    game.PaintZone(z, (z.color + 1) % Zones.Colors.Length);
                    colour.style.backgroundColor = Pal.Get(Zones.Colors[z.color].pal);
                }, "zone-colour");
                colour.name = "zone-color-" + i;
                colour.tooltip = "Mudar a cor";
                colour.style.backgroundColor = Pal.Get(Zones.Colors[z.color].pal);
                var r = Row(colour, false, null);

                var names = Ui.Box("names");
                var name = new TextField { maxLength = Zones.NameLength, value = z.name };
                name.name = "zone-rename-" + i;
                name.AddToClassList("line-name");
                string drawn = z.name;
                name.RegisterValueChangedCallback(e => game.RenameZone(z, e.newValue));
                // As placas só se refazem no fim, e não a cada letra.
                void Redraw() { if (drawn != z.name && game.zones.all.Contains(z)) game.zones.Show(z); drawn = z.name; }
                name.RegisterCallback<FocusOutEvent>(_ => Redraw());
                name.RegisterCallback<DetachFromPanelEvent>(_ => Redraw());
                names.Add(name);
                names.Add(LiveText(windowLive, () =>
                {
                    int n = game.grid.entities.FindAll(e => e is Machine && z.Has(e.cells[0])).Count;
                    return $"Nível {z.level + 1}, {z.size.x} × {z.size.y}, {(n == 1 ? "1 máquina" : n + " máquinas")}";
                }, "muted"));
                r.Add(names);
                r.Add(Ui.Box("grow"));
                void Stat(Func<ZoneDay, string> value, string what)
                {
                    var c = Ui.Box("price-col", "zone-stat");
                    c.Add(LiveText(windowLive, () => value(z.today), "row-name"));
                    c.Add(Ui.Text(what, "muted"));
                    c.Add(LiveText(windowLive, () => "ontem " + (game.accounts.Today.day > 1 ? value(z.last) : "–"), "muted"));
                    r.Add(c);
                }
                Stat(d => d.made.ToString(), "peças hoje");
                Stat(d => Ui.Euro(Mathf.RoundToInt((float)d.light)), "luz hoje");
                Stat(d => d.Idle < 0 ? "–" : Mathf.RoundToInt((float)d.Idle * 100) + "%", "tempo parado");
                var see = Ui.IconButton("eye", null, () => { Open(Window.None); game.ShowLevel(z.level); game.rig.LookAt(new Vector3(z.Rect.center.x - 0.5f, z.level * Lift.LevelHeight, z.Rect.center.y - 0.5f), Mathf.Max(9, Mathf.Max(z.size.x, z.size.y) * 1.5f)); }, 20, "white");
                see.name = "zone-see-" + i;
                see.tooltip = "Ver na fábrica";
                r.Add(see);
                var drop = Ui.IconButton("trash", null, () => { game.RemoveZone(z); Rebuild(); }, 18, "white");
                drop.name = "zone-drop-" + i;
                drop.tooltip = "Apagar a zona. O que lá está montado fica.";
                r.Add(drop);
                var move = Ui.IconButton("move", "Mudar de sítio", () => game.build.MoveZone(z), 18, "blue");
                move.name = "zone-move-" + i;
                r.Add(move);
                list.Add(r);
            }
        }

        /// <summary>A linha vista de cima, em pequeno.</summary>
        static VisualElement Plan(StoredLine l)
        {
            var v = Ui.Box("line-plan");
            v.generateVisualContent += c =>
            {
                var r = c.visualElement.contentRect;
                float s = Mathf.Min(r.width / l.size.x, Mathf.Min(r.height / l.size.y, 14));
                var from = r.center - new Vector2(l.size.x, l.size.y) * s / 2;
                var g = c.painter2D;
                void Square(Vector2Int p, Color colour)
                {
                    float gap = s * 0.08f, x = from.x + p.x * s, y = from.y + (l.size.y - 1 - p.y) * s;
                    g.fillColor = colour;
                    g.BeginPath();
                    g.MoveTo(new Vector2(x + gap, y + gap));
                    g.LineTo(new Vector2(x + s - gap, y + gap));
                    g.LineTo(new Vector2(x + s - gap, y + s - gap));
                    g.LineTo(new Vector2(x + gap, y + s - gap));
                    g.ClosePath();
                    g.Fill();
                }
                foreach (var z in l.zones) foreach (var p in z.Rect.allPositionsWithin) Square(p, Color.Lerp(Pal.Get(Zones.Colors[z.color].pal), Color.white, 0.6f));
                foreach (var b in l.belts) Square(b.cell, new Color(0.24f, 0.29f, 0.35f));
                foreach (var e in l.lifts) foreach (var p in LiftStation.Footprint((LiftKind)e.kind, e.cell, e.rot)) Square(p, new Color(0.18f, 0.48f, 0.82f));
                foreach (var m in l.machines) foreach (var p in Machine.Footprint(m.cell, m.rot)) Square(p, new Color(0.12f, 0.64f, 0.54f));
            };
            return v;
        }

        // ---------- Adicionar máquina ----------

        static bool Fits(MachineBlueprint bp, int group) => group == 0 || bp.steps.Exists(s => group == (s.type switch
        {
            ToolType.Lamina or ToolType.Broca => 1, ToolType.Junta => 3, ToolType.Tinta => 4, _ => 2
        }));

        /// <summary>As empilhadoras que se podem juntar à fábrica, todas grátis.</summary>
        void TruckCards(VisualElement list)
        {
            var cells = new List<VisualElement>();
            for (int i = 0; i < Forklift.Types; i++)
            {
                int type = (i + Forklift.Small) % Forklift.Types;
                var c = Ui.Box("inner", "design");
                var top = Ui.Box("row");
                top.Add(Pic(thumbs.Truck(type), null, "design-pic"));
                var facts = Ui.Box("design-facts");
                facts.Add(Ui.Text(Forklift.Price == 0 ? "Grátis" : Ui.Euro(Forklift.Price), "big-title"));
                int there = game.warehouse.trucks.FindAll(f => f.type == type).Count;
                if (there > 0) facts.Add(Ui.Text(there + " na fábrica", "muted"));
                top.Add(facts);
                c.Add(top);
                c.Add(Ui.Text(Forklift.NameOf(type), "design-name"));
                c.Add(Ui.Text(Forklift.TextOf(type), "muted", "wrap"));
                var row = Ui.Box("row", "design-buttons");
                var add = Ui.Button("Adicionar", () => { if (game.AddForklift(type) != null) Rebuild(); }, "yellow", "grow");
                add.name = "forklift-add-" + type;
                row.Add(add);
                c.Add(row);
                cells.Add(c);
            }
            Grid(list, 4, cells, "design-row");
        }

        void BuildAdd()
        {
            var body = Frame("Adicionar máquina", "Todas  " + game.library.items.Count, "Cortar", "Dar forma", "Juntar", "Pintar", "Empilhadoras");
            var list = Scroll("grow");
            body.Add(list);
            if (tab == 5) { TruckCards(list); return; }
            var draw = Ui.IconButton("pen", "Desenhar\nmáquina nova", () => game.OpenWorkshop(null), 48, "big", "primary", "draw-new");
            draw.name = "open-workshop";
            var cells = new List<VisualElement> { draw };
            foreach (var bp in game.library.items)
            {
                if (!Fits(bp, tab)) continue;
                var b = bp;
                var c = Ui.Box("inner", "design");
                var top = Ui.Box("row");
                top.Add(Pic(thumbs.Machine(bp), IconOf(bp), "design-pic"));
                var facts = Ui.Box("design-facts");
                facts.Add(Ui.Text(Ui.Euro(bp.Cost), "big-title"));
                facts.Add(Ui.Text(bp.steps.Count == 1 ? "1 passo" : bp.steps.Count + " passos", "muted"));
                int there = game.grid.entities.FindAll(e => e is Machine m && m.bp.id == b.id).Count;
                if (there > 0) facts.Add(Ui.Text(there + " na fábrica", "muted"));
                top.Add(facts);
                c.Add(top);
                c.Add(Ui.Text(bp.name, "design-name"));
                c.Add(Ui.Text(StepsOf(bp), "muted", "one-line"));
                var row = Ui.Box("row", "design-buttons");
                row.Add(Ui.Button("Colocar", () => game.build.SetMode(BuildMode.Machine, b), "yellow", "grow"));
                row.Add(Ui.IconButton("pen", null, () => game.OpenWorkshop(b), 20, "blue", "design-edit"));
                c.Add(row);
                cells.Add(c);
            }
            Grid(list, 4, cells, "design-row");
        }
    }
}
