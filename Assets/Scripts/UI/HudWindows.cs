using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Janelas grandes: pedidos, encomendar material, melhorias, definições de uma entrada e adicionar máquinas.</summary>
    public sealed partial class Hud
    {
        public enum Window { None, Material, Add, Accounts, Entry, Upgrades }

        readonly VisualElement window;
        Window opened;
        public Window Opened => opened;
        int tab;
        string structure;
        /// <summary>O desenho que se está a perguntar se é para remover, e o último removido, que ainda se pode trazer de volta.</summary>
        MachineBlueprint leaving, gone;
        int goneAt;

        public void Open(Window w) => Open(w, 0);

        void Open(Window w, int onTab)
        {
            opened = w;
            tab = onTab;
            leaving = gone = null;
            toast.EnableInClassList("in-window", w != Window.None);
            window.style.display = w != Window.None ? DisplayStyle.Flex : DisplayStyle.None;
            if (w == Window.None) { window.Clear(); windowLive.Clear(); RefreshBar(); return; }
            CloseStrip();
            CloseDrawer();
            CloseOrders();
            game.build.Drop();
            if (game.build.Mode != BuildMode.Select)
            {
                game.build.SetMode(BuildMode.Select);
            }
            ShowCard(null);
            if (MenuOpen) ShowMenu(false);
            ShowHelp(false);
            RefreshBar();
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
                case Window.Material: BuildMaterial(); break;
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
            return "";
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
                var b = Ui.Button(tabs[i], () => { tab = ii; Rebuild(); }, "tab");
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

        /// <summary>O que o pedido explica, com o material e a cor quando contam.</summary>
        public static string Tip(Order o) => o.hint + (o.stages == null && o.target.substance != Substance.Madeira ? $" Material: {o.target.substance.ToString().ToLower()}." : "") + (o.paint >= 0 ? $" Cor: {FaceTag.PaintNames[o.paint].ToLower()}." : "");

        // ---------- Material ----------

        /// <summary>Material escolhido: é o que se encomenda, e o da estante que se vai pôr.</summary>
        public RawKind Picked { get; private set; }
        RawForm lastForm;
        int amount = Warehouse.Amounts[1];

        public void Pick(RawKind k)
        {
            Picked = k;
            if (k.substance is not (Substance.Areia or Substance.Vidro)) lastForm = k.form;
            // A estante que se tem na mão passa a ser deste material.
            if (game.build.Mode == BuildMode.Shelf) game.build.SetMode(BuildMode.Shelf);
            RefreshRaw();
        }

        void PickMaterial(Substance m) => Pick(Warehouse.Kind(lastForm, m));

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
            if (YardWarning() is string yard) return yard;
            foreach (var d in w.docks)
            {
                if (d.off) continue;
                if (!w.HasShelf(d.Wanted)) return $"A {w.NameOf(d).ToLower()} precisa de uma estante de {RawLoad.Name(d.Wanted)}.";
                if (w.Stored(d.Wanted) + w.Outside(d.Wanted) == 0) return $"Acabaram: {RawLoad.Name(d.Wanted)}. Encomenda mais.";
            }
            return "";
        }

        /// <summary>O que está mal no pátio, nos trajetos ou na reposição, ou null.</summary>
        string YardWarning()
        {
            var w = game.warehouse;
            var lost = w.Homeless;
            if (Jammed() is var jam && jam != "") return jam;
            // Com a fábrica parada, a empilhadora ainda não deu pela estante nova.
            if (lost != null && w.RoomFor(lost.Value, Vector3.zero) == null) return w.HasShelf(lost.Value) ? $"As estantes de {RawLoad.Name(lost.Value)} estão cheias. O resto espera no pátio." : $"Lá fora há {RawLoad.Name(lost.Value)} sem lugar. Põe uma estante desse material.";
            if (w.Unlinked() is string no) return no;
            if (game.RestockNo is string stop) return stop;
            return null;
        }

        static RawKind Typical(Substance m) => m switch
        {
            Substance.Madeira => new RawKind(RawForm.Rolo, m), Substance.Ferro => new RawKind(RawForm.Barra, m), Substance.Areia => RawKind.Sand, _ => new RawKind(RawForm.Chapa, m)
        };

        /// <summary>O vidro só se vende numa forma: em vez das formas, mostra-a e diz para que serve.</summary>
        VisualElement GlassSheet(string say)
        {
            var box = Ui.Box("inner", "grow", "sand");
            box.name = "raw-sheet";
            box.Add(thumbs.Load(new RawKind(RawForm.Chapa, Substance.Vidro)));
            box.Add(Ui.Text(say, "wrap"));
            return box;
        }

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
            else if (Picked.substance == Substance.Vidro) middle.Add(GlassSheet($"Chapas de vidro já feitas, a {Ui.Euro(Balance.RawPrice(Picked))} cada uma. Cortam-se com jato de água e furam-se com a broca de diamante. No forno, com areia, saem mais baratas."));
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
                var shelves = Ui.IconButton("pen", "Escolher mínimos", () => { Open(Window.None); OpenDrawer(3); }, 18, "blue");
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
            about = Names("Manutenção automática", "Trata sozinha do desgaste dos tapetes e dos elevadores, para andarem sempre como novos.");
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
                var b = Ui.Button("", () => { game.SetRaw(Warehouse.Kind(now.substance is Substance.Areia or Substance.Vidro ? Typical(mm).form : now.form, mm), d); Rebuild(); }, "material");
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
            else if (now.substance == Substance.Vidro) middle.Add(GlassSheet("O vidro comprado chega em chapas."));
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
                foreach (var e in l.lifts) foreach (var p in LiftStation.Footprint((LiftKind)e.kind, e.cell, e.rot, e.era == 0)) Square(p, new Color(0.18f, 0.48f, 0.82f));
                foreach (var b in l.bins) Square(b.cell, new Color(0.12f, 0.64f, 0.54f));
                foreach (var t in l.turners) Square(t.cell, new Color(0.12f, 0.64f, 0.54f));
                foreach (var v in l.inspectors) Square(v.cell, new Color(0.12f, 0.64f, 0.54f));
                foreach (var x in l.crosses) foreach (var p in Crossover.Footprint((CrossKind)x.kind, x.cell, x.rot)) Square(p, new Color(0.45f, 0.5f, 0.56f));
                foreach (var k in l.checkers) foreach (var p in Checker.Footprint(k.cell, k.rot)) Square(p, new Color(0.12f, 0.64f, 0.54f));
                foreach (var k in l.racks) foreach (var p in BufferRack.Footprint(k.cell, k.rot, new RackSize(k.length, k.width, k.height))) Square(p, new Color(0.12f, 0.64f, 0.54f));
                foreach (var q in l.plants) foreach (var p in GlassPlant.Footprint(q.cell, q.rot)) Square(p, new Color(0.12f, 0.64f, 0.54f));
                foreach (var m in l.machines) foreach (var p in Machine.Footprint(m.cell, m.rot, l.designs[m.design])) Square(p, new Color(0.12f, 0.64f, 0.54f));
            };
            return v;
        }

        // ---------- Adicionar máquina ----------

        static bool Fits(MachineBlueprint bp, int group) => group == 0 || bp.steps.Exists(s => group == (s.type switch
        {
            ToolType.Lamina or ToolType.Broca or ToolType.Fresa => 1, ToolType.Junta => 3, ToolType.Tinta => 4, _ => 2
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

        static void AddNamed(VisualElement to, string name, VisualElement b)
        {
            b.name = name;
            to.Add(b);
        }

        void BuildAdd()
        {
            var body = Frame("Adicionar máquina", "Todas  " + (game.library.items.Count + 1), "Cortar", "Dar forma", "Juntar", "Pintar", "Empilhadoras");
            var list = Scroll("grow");
            body.Add(list);
            if (tab == 5) { TruckCards(list); return; }
            var draw = Ui.IconButton("pen", "Desenhar\nmáquina nova", () => game.OpenWorkshop(null), 48, "big", "primary", "draw-new");
            draw.name = "open-workshop";
            var cells = new List<VisualElement> { draw };
            var all = new List<MachineBlueprint> { NewBooth };
            all.AddRange(game.library.items);
            if (gone != null) all.Insert(Mathf.Min(goneAt + 1, all.Count), gone);
            foreach (var bp in all)
            {
                if (!Fits(bp, tab)) continue;
                var b = bp;
                var c = Ui.Box("inner", "design");
                var top = Ui.Box("row");
                top.Add(Pic(thumbs.Machine(bp), IconOf(bp), "design-pic"));
                var facts = Ui.Box("design-facts");
                facts.Add(Ui.Text(Ui.Euro(bp.Cost), "big-title"));
                facts.Add(Ui.Text(bp.IsBooth ? "2 por 2 células" : bp.IsGlass ? "3 por 3 células" : bp.steps.Count == 1 ? "1 passo" : bp.steps.Count + " passos", "muted"));
                int there = game.grid.entities.FindAll(e => e is Machine m && (m.bp.id == b.id || m.bp.IsBooth && b.IsBooth)).Count;
                if (there > 0) facts.Add(Ui.Text(there + " na fábrica", "muted"));
                top.Add(facts);
                c.Add(top);
                var row = Ui.Box("row", "design-buttons");
                if (b == gone)
                {
                    c.Add(Ui.Text(bp.name, "design-name"));
                    c.Add(Ui.Text("Removida da lista.", "muted", "one-line"));
                    AddNamed(row, "design-undo", Ui.Button("Anular", () => { gone = null; game.RestoreDesign(b, goneAt); }, "blue", "grow"));
                }
                else if (b == leaving)
                {
                    c.Add(Ui.Text($"Remover {bp.name}?", "design-name"));
                    c.Add(Ui.Text(there == 0 ? "Não há nenhuma na fábrica." : there == 1 ? "Há 1 na fábrica. Fica lá." : $"Há {there} na fábrica. Ficam lá.", "muted", "one-line"));
                    AddNamed(row, "design-sure", Ui.Button("Remover", () =>
                    {
                        (leaving, gone, goneAt) = (null, b, game.library.items.IndexOf(b));
                        game.RemoveDesign(b);
                    }, "red", "grow"));
                    AddNamed(row, "design-keep", Ui.Button("Cancelar", () => { leaving = null; Rebuild(); }, "white", "grow", "design-keep"));
                }
                else
                {
                    c.Add(Ui.Text(bp.name, "design-name"));
                    c.Add(Ui.Text(StepsOf(bp), "muted", "one-line"));
                    row.Add(Ui.Button("Colocar", () => game.build.SetMode(BuildMode.Machine, b), "yellow", "grow"));
                    if (!b.IsBooth)
                    {
                        row.Add(Ui.IconButton("pen", null, () => game.OpenWorkshop(b), 20, "blue", "design-edit"));
                        AddNamed(row, "design-remove-" + b.id, Ui.IconButton("trash", null, () => { leaving = b; Rebuild(); }, 20, "red", "design-edit"));
                    }
                }
                c.Add(row);
                cells.Add(c);
            }
            Grid(list, 4, cells, "design-row");
        }
    }
}
