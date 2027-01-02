using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Janelas grandes: pedidos, encomendar material, melhorias, definições de uma entrada e adicionar máquinas.</summary>
    public sealed partial class Hud
    {
        public enum Window { None, Material, Add, Accounts, Entry, Upgrades, Order, Machine, Improve, Parts }

        readonly VisualElement window;
        Window opened;
        public Window Opened => opened;
        int tab;
        string structure;
        /// <summary>O desenho que se está a perguntar se é para remover, e o último removido, que ainda se pode trazer de volta.</summary>
        MachineBlueprint leaving;
        /// <summary>As últimas que se apagaram, com o lugar de cada uma.</summary>
        List<(MachineBlueprint bp, int at)> gone;

        public void Open(Window w) => Open(w, 0);

        void Open(Window w, int onTab)
        {
            bool hero = opened == Window.Order || w == Window.Order;
            opened = w;
            if (hero) DressHero();
            tab = onTab;
            (leaving, gone, picked, sure) = (null, null, null, null);
            origin = Origin.None;
            DressPage(w);
            (dayPick, listPage) = (-1, 0);
            window.style.display = w != Window.None ? DisplayStyle.Flex : DisplayStyle.None;
            if (w == Window.None) { window.Clear(); windowLive.Clear(); RefreshBar(); return; }
            CloseStrip();
            CloseDrawer();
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
                case Window.Machine: BuildMachine(); break;
                case Window.Improve: BuildImprove(); break;
                case Window.Parts: BuildParts(); break;
                case Window.Order: BuildOrder(); break;
            }
            // Refazer a lista não a faz saltar para o princípio.
            if (at != default && window.Q<ScrollView>() is ScrollView now) now.schedule.Execute(() => now.scrollOffset = at);
        }

        void TickWindow()
        {
            if (opened == Window.None) return;
            // Não se refaz nada enquanto se está a carregar num botão.
            if (structure != Structure() && (Mouse.current == null || !Mouse.current.leftButton.isPressed)) { Rebuild(); return; }
            // No gráfico dos dias, as setas do teclado passam de um para o outro.
            if (opened == Window.Accounts && tab == 1 && !Typing && Keyboard.current is Keyboard keys && game.accounts.Past.Count > 0)
            {
                if (keys.leftArrowKey.wasPressedThisFrame && dayPick > 0) { PickDay(dayPick - 1); return; }
                if (keys.rightArrowKey.wasPressedThisFrame && dayPick < game.accounts.Past.Count - 1) { PickDay(dayPick + 1); return; }
            }
            foreach (var a in windowLive.ToArray()) a();
        }

        /// <summary>O que obriga a refazer a janela: coisas a mais ou a menos na lista.</summary>
        string Structure()
        {
            if (opened == Window.Accounts && tab > 0) return tab == 1 ? game.accounts.Today.day.ToString() : game.Delivered.ToString();
            if (opened == Window.Upgrades) return game.Restock.ToString() + game.care.Auto;
            if (opened == Window.Accounts) return game.InDebt + " " + (game.orders.Current == game.orders.simple);
            if (opened == Window.Entry) return entry.removed ? "x" : entry.Wanted + " " + entry.Stopped + " " + game.warehouse.HasShelf(entry.Wanted) + " " + (entry.Count > 0) + StateOf(entry).text.StartsWith("Acabou");
            if (opened is Window.Machine or Window.Improve) return MachineKey();
            if (opened == Window.Parts) return "";
            if (opened == Window.Material) return game.warehouse.HasShelf(Picked) + " " + game.LastOrder;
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
            if (!Warehouse.Single(k.substance)) lastForm = k.form;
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
            Substance.Madeira => new RawKind(RawForm.Rolo, m), Substance.Ferro => new RawKind(RawForm.Barra, m), Substance.Areia => RawKind.Sand, Substance.Plástico => RawKind.Grain, Substance.Cobre => new RawKind(RawForm.Varão, m), _ => new RawKind(RawForm.Chapa, m)
        };

        /// <summary>A carga do pátio que se está quase a devolver: falta dizer que sim.</summary>
        RawLoad giving;

        string YardKey()
        {
            string k = giving != null ? "?" : "";
            foreach (var (bay, l) in game.warehouse.yard.Landings()) k += $"{bay}{l.kind}{l.count}{(game.warehouse.yard.Held(bay) ? "h" : "")}{(l == giving ? "!" : "")} ";
            return k;
        }

        static readonly (string icon, string text)[] stages = { ("list", "Encomendado"), ("truck", "No camião"), ("box", "Lá fora, à espera da empilhadora"), ("check", "Na estante") };

        // ---------- Definições de uma entrada ----------

        Dock entry;

        /// <summary>O menu que se abre no ecrã de uma entrada.</summary>
        public void ShowEntry(Dock d)
        {
            entry = d;
            Open(Window.Entry);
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
                foreach (var f in l.feeders) Square(f.cell, new Color(0.12f, 0.64f, 0.54f));
                foreach (var n in l.senses) if (!Sense.OnBelt((SenseKind)n.kind)) Square(n.cell, new Color(0.12f, 0.64f, 0.54f));
                foreach (var v in l.inspectors) Square(v.cell, new Color(0.12f, 0.64f, 0.54f));
                foreach (var x in l.crosses) foreach (var p in Crossover.Footprint((CrossKind)x.kind, x.cell, x.rot)) Square(p, new Color(0.45f, 0.5f, 0.56f));
                foreach (var k in l.checkers) foreach (var p in Checker.Footprint(k.cell, k.rot)) Square(p, new Color(0.12f, 0.64f, 0.54f));
                foreach (var k in l.sorters) foreach (var p in Sorter.Footprint(k.cell, k.rot)) Square(p, new Color(0.12f, 0.64f, 0.54f));
                foreach (var k in l.racks) foreach (var p in BufferRack.Footprint(k.cell, k.rot, new RackSize(k.length, k.width, k.height))) Square(p, new Color(0.12f, 0.64f, 0.54f));
                foreach (var q in l.gears) foreach (var p in Gear.Footprint((GearKind)q.kind, q.cell, q.rot)) Square(p, new Color(0.12f, 0.64f, 0.54f));
                foreach (var q in l.plants) foreach (var p in GlassPlant.Footprint(q.cell, q.rot)) Square(p, new Color(0.12f, 0.64f, 0.54f));
                foreach (var m in l.machines) foreach (var p in Machine.Footprint(m.cell, m.rot, l.designs[m.design])) Square(p, new Color(0.12f, 0.64f, 0.54f));
            };
            return v;
        }
    }
}
