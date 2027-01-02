using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Os menus da automatização, à direita: o do sensor, do leitor de pedidos, do semáforo ou do botão que se escolheu, e o Automático de uma
    /// máquina ou de um tapete, onde se diz por que sinais ela espera e se segue o pedido.
    /// </summary>
    public sealed partial class Hud
    {
        /// <summary>A câmara que tem a página das regras aberta.</summary>
        Sense eyeing;
        bool eyeOpen, senseShut;
        /// <summary>A coisa que tem o Automático aberto.</summary>
        Entity autoFor;
        VisualElement senseBox;
        string senseKey;
        readonly List<Action> senseLive = new List<Action>();

        /// <summary>O tapete em que se clicou, se é ele que está escolhido.</summary>
        Belt BeltShown => shown == null && beltAt is { removed: false } b && !game.build.Boxed && Belts is List<Belt> l && l.Contains(b) ? b : null;
        /// <summary>A peça de automatização que está escolhida: no chão, ou presa ao tapete em que se clicou.</summary>
        Sense SenseShown => ringKey == null ? null : shown is SenseBox { removed: false } x ? x.sense : BeltShown?.Sense;
        Entity AutoShown => ringKey != null && autoFor is { removed: false } && (autoFor == shown || autoFor == BeltShown) ? autoFor : null;

        static readonly string[] senseIcons = { "power", "gauge", "eye", "list", "flag", "play" };

        /// <summary>Uma coisa que pode esperar por um sinal.</summary>
        static bool CanWait(Entity e) => e is Machine or Turner or Inspector or Feeder or GlassPlant or Gear or Checker or Sorter or Oval or BufferRack or Crossover or LiftStation or Dock or Belt;

        static (string kind, string icon, string text) StateOf(Sense s) => s.kind switch
        {
            SenseKind.Semáforo => s.Light == 0 ? ("no", "warn", "Vermelho") : s.Light == 1 ? ("hm", "warn", "Amarelo") : ("ok", "check", "Verde"),
            SenseKind.Leitor => s.Busy ? ("hm", "time", "A ler o pedido") : s.Knows ? ("ok", "check", "Pedido lido") : ("hm", "pause", "Sem pedido"),
            _ => s.On ? ("ok", "check", "Ligado") : ("hm", "pause", "Desligado")
        };

        /// <summary>O que se diz de uma coisa que está parada por causa de um sinal.</summary>
        static (string kind, string icon, string text) Waiting(Entity e) => ("hm", "time", Game.I.senses.Waits(e) ?? "À espera de um sinal");

        void ToggleAuto(Entity e)
        {
            autoFor = AutoShown == e ? null : e;
            if (autoFor != null) feedShut = senseShut = true;
            RefreshRing(true);
        }

        void ToggleSense()
        {
            senseShut = !senseShut;
            if (!senseShut) autoFor = null;
            RefreshRing(true);
        }

        /// <summary>Escolheu-se outra coisa: fica aberto só o que é dela.</summary>
        void SenseReset() => (autoFor, senseShut, eyeOpen, valveAt) = (null, false, false, null);

        void RefreshSense()
        {
            var auto = eyeOpen ? null : AutoShown;
            var s = auto != null || senseShut || eyeOpen || DrawerOpen ? null : SenseShown;
            string names = string.Join(",", game.senses.All.Select(x => x.id));
            var gear = auto != null || s != null || senseShut || eyeOpen || DrawerOpen ? null : GearShown;
            var tap = auto == null && s == null && gear == null && !DrawerOpen ? ValveShown : null;
            string key = tap != null ? ValveKey(tap) : gear != null ? $"g{gear.GetHashCode()}{Stamp(gear)}" : auto != null ? $"a{auto.GetHashCode()}|{names}|{(auto.gate == null ? "" : string.Join(",", auto.gate.on) + "/" + string.Join(",", auto.gate.off))}|{Senses.Follows(auto)}"
                : s != null ? $"s{s.GetHashCode()}|{names}|{s.limit}{s.again}{s.rules?.Stamp()}|{string.Join(",", s.red)}/{string.Join(",", s.amber)}" : null;
            if (key == senseKey) return;
            senseKey = key;
            var at = senseBox?.Q<ScrollView>()?.scrollOffset ?? default;
            senseBox?.RemoveFromHierarchy();
            senseBox = null;
            senseLive.Clear();
            if (auto != null) AutoPanel(auto); else if (s != null) SensePanel(s); else if (gear != null) GearPanel(gear); else if (tap != null) ValvePanel(tap);
            if (senseBox?.Q<ScrollView>() is ScrollView list && at.y > 0) list.schedule.Execute(() => list.scrollOffset = at);
        }

        void TickSense()
        {
            if (valveAt != null && Time.frameCount % 20 == 0 && !Pressing) RefreshSense();
            if (senseBox == null) return;
            foreach (var a in senseLive) a();
        }

        // ---------- Peças do painel ----------

        void SideBox(string name, string title, Action shut)
        {
            var box = senseBox = new VisualElement { name = name, pickingMode = PickingMode.Position };
            Place(box, top: 90, right: 22, width: 372);
            (box.style.backgroundColor, box.style.color) = (SortBack, Words);
            (box.style.paddingLeft, box.style.paddingRight, box.style.paddingTop, box.style.paddingBottom) = (17, 17, 14, 16);
            Border(box, 3, Gold);
            Round(box, 12);
            root.Insert(root.IndexOf(factoryUi) + 1, box);
            var top = Line();
            var says = Cut(Say(title, 28));
            (says.name, says.style.unityFontStyleAndWeight, says.style.flexGrow, says.style.flexShrink, says.style.flexBasis) = (name + "-title", FontStyle.Bold, 1, 1, 0);
            top.Add(says);
            var x = Tap(name + "-close", shut, Color.clear, SlabOver, 8);
            (x.style.width, x.style.height) = (40, 40);
            x.Add(Mark("x", 22));
            top.Add(x);
            box.Add(top);
        }

        Label SideSay(string text, float size = 20, Color? colour = null, float above = 8)
        {
            var t = Say(text, size, colour ?? Faint);
            (t.style.marginTop, t.style.marginBottom, t.style.whiteSpace) = (above, 6, WhiteSpace.Normal);
            senseBox.Add(t);
            return t;
        }

        /// <summary>Uma linha de botões do mesmo tamanho. O que está escolhido fica claro.</summary>
        void SideKeys(params (string id, string text, bool on, Action click)[] all)
        {
            var row = Line();
            for (int i = 0; i < all.Length; i++)
            {
                var (id, text, on, click) = all[i];
                var b = Choice(id, on, () => { click(); RefreshRing(true); }, Slab, SlabOver, 42, 0, 7);
                (b.style.flexGrow, b.style.flexBasis, b.style.marginLeft) = (1, 0, i == 0 ? 0 : 7);
                b.Add(Say(text, 20));
                row.Add(b);
            }
            senseBox.Add(row);
        }

        VisualElement SideButton(string id, string icon, string text, Action click, Color back, Color over, float above = 10)
        {
            var b = Tap(id, () => { click(); RefreshRing(true); }, back, over, 8);
            (b.style.height, b.style.marginTop) = (46, above);
            b.Add(Mark(icon, 20, 10));
            var t = Say(text, 20);
            t.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.Add(t);
            if (back == Gold) b.style.color = Panel;
            senseBox.Add(b);
            return b;
        }

        static readonly Color LampOff = new Color32(0x4A, 0x4F, 0x57, 255);
        static readonly Color[] lampInks = { new Color32(0xF2, 0x5C, 0x3F, 255), new Color32(0xFF, 0xC4, 0x20, 255), new Color32(0x6E, 0xCF, 0x85, 255) };

        /// <summary>A luz pequena de um sinal, que acende e apaga com ele.</summary>
        VisualElement SignalLamp(Func<Color> ink, float size = 16)
        {
            var d = Ui.Box();
            (d.style.width, d.style.height, d.style.flexShrink, d.style.marginRight) = (size, size, 0, 11);
            Round(d, size / 2);
            Color was = d.style.backgroundColor.value;
            void Set() { var c = ink(); if (c == was) return; d.style.backgroundColor = was = c; }
            d.style.backgroundColor = was = ink();
            senseLive.Add(Set);
            return d;
        }

        static Color InkOf(Sense s) => s.kind == SenseKind.Semáforo ? lampInks[s.Light] : s.On ? lampInks[2] : LampOff;

        /// <summary>Um sinal por linha, com os botões que cada um leva.</summary>
        void SignalRow(VisualElement to, string id, string name, Func<Color> lamp, params (string id, string text, bool on, Color lit, Action click)[] keys)
        {
            var row = Line();
            (row.name, row.style.height, row.style.alignItems, row.style.marginBottom, row.style.paddingLeft, row.style.paddingRight, row.style.backgroundColor) = (id, 50, Align.Center, 6, 12, 6, Inset);
            Round(row, 9);
            row.Add(SignalLamp(lamp));
            var t = Cut(Say(name, 20));
            (t.style.flexGrow, t.style.flexShrink, t.style.flexBasis) = (1, 1, 0);
            row.Add(t);
            foreach (var (key, text, on, lit, click) in keys)
            {
                var b = Tap(key, () => { click(); RefreshRing(true); }, on ? lit : Slab, on ? lit : SlabOver, 7);
                (b.style.height, b.style.width, b.style.marginLeft) = (38, 88, 5);
                b.style.color = on ? Panel : Words;
                if (on) b.AddToClassList("on");
                b.Add(Say(text, 18));
                row.Add(b);
            }
            to.Add(row);
        }

        ScrollView SignalList(int many)
        {
            var s = Scroll();
            (s.style.height, s.style.flexShrink, s.style.flexGrow) = (Mathf.Min(many, 6) * 56, 0, 0);
            s.verticalScroller.style.width = 10;
            senseBox.Add(s);
            return s;
        }

        // ---------- Onde é que um sinal é usado ----------

        static bool Asks(SorterRules r, int id) => r != null && r.rules.Exists(x => x.groups.Exists(g => g.conds.Exists(c => c.Field == SortField.Sinal && c.Has(id.ToString()))));

        List<Entity> UsersOf(Sense s) => game.grid.entities.FindAll(e =>
            e.gate != null && (e.gate.on.Contains(s.id) || e.gate.off.Contains(s.id)) || e is Sorter k && Asks(k.rules, s.id) || e is SenseBox x && x.sense != s && (x.sense.red.Contains(s.id) || x.sense.amber.Contains(s.id)));

        void UsedIn(Sense s)
        {
            var users = UsersOf(s);
            if (users.Count == 0) { SideSay("Ainda ninguém usa este sinal. Escolhe uma máquina ou um tapete e abre o Automático, ou usa-o numa regra do separador.", 17, Faint, 12); return; }
            SideSay("Quem usa este sinal", 20, null, 12);
            foreach (var e in users.Take(4))
            {
                var b = Tap("sense-user", () => { ShowCard(e, false); }, Inset, SlabOver, 8);
                (b.style.height, b.style.marginBottom, b.style.justifyContent, b.style.paddingLeft) = (38, 5, Justify.FlexStart, 12);
                b.Add(Cut(Say(NameOf(e), 18)));
                senseBox.Add(b);
            }
            if (users.Count > 4) SideSay($"e mais {users.Count - 4}", 17, null, 0);
        }

        // ---------- Cada peça ----------

        void SensePanel(Sense s)
        {
            SideBox("sense", s.Name, () => { senseShut = true; RefreshRing(true); });
            var now = Line(SignalLamp(() => InkOf(s), 20));
            now.style.alignItems = Align.Center;
            now.style.marginTop = 4;
            var says = LiveText(senseLive, () => NowSays(s));
            (says.name, says.style.fontSize, says.style.marginLeft, says.style.marginRight, says.style.paddingLeft) = ("sense-now", 20, 0, 0, 0);
            now.Add(says);
            senseBox.Add(now);

            switch (s.kind)
            {
                case SenseKind.Laser:
                    SideSay("Liga com uma peça à frente", 20, null, 12);
                    SideKeys(Sense.Waits.Select(w => ("sense-wait-" + w, w == 0 ? "Logo" : w + " s", s.limit == w, (Action)(() => s.limit = w))).ToArray());
                    SideSay("Com segundos, só liga se a peça lá ficar parada: é o tapete cheio.", 17);
                    break;
                case SenseKind.Contador: CounterPart(s); break;
                case SenseKind.Câmara: EyePart(s); break;
                case SenseKind.Leitor: ReaderPart(s); break;
                case SenseKind.Semáforo: LightPart(s); break;
                default:
                    var b = LiveBox(senseLive, () => s.On.ToString(), () =>
                    {
                        var press = Tap("sense-press", () => { s.Press(); RefreshRing(true); }, s.On ? Stop : Gold, s.On ? new Color32(0xF2, 0x5C, 0x3F, 255) : GoldOver, 10);
                        press.style.height = 64;
                        press.style.color = s.On ? Words : Panel;
                        press.Add(Mark(s.On ? "pause" : "play", 24, 12));
                        press.Add(Say(s.On ? "Desligar" : "Ligar", 26));
                        return press;
                    });
                    b.style.marginTop = 12;
                    senseBox.Add(b);
                    SideSay("A andar a pé, carrega-se nele com a tecla E.", 17);
                    break;
            }
            if (s.kind != SenseKind.Leitor) UsedIn(s);
            if (s.belt != null) SideButton("sense-remove", "coin", $"Vender, {Ui.Euro(Sense.Price(s.kind))}", () => game.RemoveSense(s.belt), Slab, SlabOver, 12);
        }

        static string NowSays(Sense s) => s.kind switch
        {
            SenseKind.Laser => s.On ? "Ligado: há uma peça à frente" : s.Cut ? "Há uma peça, ainda a contar o tempo" : "Desligado: não há nada à frente",
            SenseKind.Contador => $"{(s.On ? "Ligado" : "Desligado")}: vai em {s.Count} de {s.limit}",
            SenseKind.Câmara => s.Last == null ? "Ainda não passou nenhuma peça" : s.On ? "Ligada: a última é a que procura" : "Desligada: a última não é",
            _ => StateOf(s).text
        };

        void CounterPart(Sense s)
        {
            SideSay("Liga quando chegar a", 20, null, 12);
            var row = Line();
            row.style.alignItems = Align.Center;
            void Key(string id, int by)
            {
                var b = Tap(id, () => { s.limit = Mathf.Clamp(s.limit + by, 1, Sense.MostCount); s.Changed(); RefreshRing(true); }, Slab, SlabOver, 7);
                (b.style.height, b.style.width, b.style.marginRight, b.style.marginLeft) = (46, 58, 3, 3);
                b.Add(Say((by > 0 ? "+" : "−") + Mathf.Abs(by), 20));
                row.Add(b);
            }
            Key("sense-less-10", -10);
            Key("sense-less", -1);
            var n = Say(s.limit.ToString(), 34);
            (n.name, n.style.flexGrow, n.style.unityTextAlign, n.style.unityFontStyleAndWeight) = ("sense-limit", 1, TextAnchor.MiddleCenter, FontStyle.Bold);
            row.Add(n);
            Key("sense-more", 1);
            Key("sense-more-10", 10);
            senseBox.Add(row);
            SideSay("Depois de chegar lá", 20, null, 12);
            SideKeys(("sense-stay", "Fica ligado", !s.again, () => s.again = false), ("sense-again", "Recomeça", s.again, () => s.again = true));
            SideButton("sense-zero", "undo", "Pôr a zero", s.Zero, Slab, SlabOver);
        }

        void EyePart(Sense s)
        {
            SideSay("Liga quando a peça é", 20, null, 12);
            if (s.rules.rules.Count > 0 && s.rules.rules[0].groups.Exists(g => g.conds.Exists(c => c.Full)))
            {
                sortKnown = SortPieces.All(s.seen);
                var say = Ui.Box();
                say.name = "sense-seeks";
                Phrase(say, s.rules.rules[0]);
                senseBox.Add(say);
            }
            else SideSay("Ainda não procura nada", 20, Words, 0);
            SideButton("sense-seek", "pen", "Escolher", () => eyeOpen = true, Gold, GoldOver);
            senseBox.Add(LiveBox(senseLive, () => s.Last == null ? "" : ShapeText.Of(s.Last).GetHashCode().ToString() + s.On, () =>
            {
                var r = Line();
                if (s.Last == null) return r;
                r.name = "sense-last";
                (r.style.marginTop, r.style.height, r.style.alignItems, r.style.backgroundColor, r.style.paddingLeft, r.style.paddingRight) = (10, 72, Align.Center, SortRow, 10, 12);
                Round(r, 9);
                r.Add(Sized(PieceImage(s.Last), 76, 68, 12));
                var t = Ui.Box();
                (t.style.flexGrow, t.style.flexShrink, t.style.flexBasis) = (1, 1, 0);
                t.Add(Say("Última peça", 17, Faint));
                t.Add(Cut(Say(SeenName(s), 20)));
                r.Add(t);
                r.Add(Mark(s.On ? "check" : "x", 22));
                r[r.childCount - 1].style.color = s.On ? Fine : Wrong;
                return r;
            }));
        }

        string SeenName(Sense s)
        {
            string text = ShapeText.Of(s.Last);
            return (SortPieces.All(s.seen).Find(p => p.text == text)?.name ?? NameOf(s.Last)).Replace('<', '‹');
        }

        void ReaderPart(Sense s)
        {
            var o = game.orders.Current;
            SideSay("O pedido", 20, null, 12);
            var t = LiveText(senseLive, () => game.orders.Current?.title ?? "Nenhum");
            (t.name, t.style.fontSize, t.style.marginLeft, t.style.marginRight, t.style.paddingLeft, t.style.whiteSpace) = ("sense-order", 22, 0, 0, 0, WhiteSpace.Normal);
            senseBox.Add(t);
            // As fontes e as entradas: é aqui que a linha passa a saber sozinha o que fazer.
            var sources = game.grid.entities.FindAll(e => e is Feeder or Dock { open: false });
            int follow = sources.Count(e => Senses.Follows(e) > 0);
            SideSay("Entradas e fontes que seguem o pedido", 20, null, 12);
            var many = Say(sources.Count == 0 ? "Ainda não há nenhuma" : $"{follow} de {sources.Count}", 22);
            many.name = "sense-follow";
            senseBox.Add(many);
            if (sources.Count > 0)
            {
                bool all = follow == sources.Count;
                SideButton("sense-follow-all", all ? "x" : "check", all ? "Nenhuma segue o pedido" : "Seguem todas o pedido", () => { foreach (var e in sources) Follow(e, all ? 0 : 2); senseKey = null; }, all ? Slab : Gold, all ? SlabOver : GoldOver);
                SideSay("As que seguem mudam sozinhas de material e largam só o que falta para o pedido.", 17);
            }
            SideSay("Com o pedido lido, o separador e a câmara também sabem que peças e que material são dele.", 17, null, 2);
        }

        static void Follow(Entity e, int how) { if (e is Dock d) (d.Follow, d.run) = (how, 0); else if (e is Feeder f) f.Follow = how; }

        void LightPart(Sense s)
        {
            SideSay("Fica verde, a não ser com", 20, null, 12);
            var all = game.senses.All.Where(x => x != s).ToList();
            var list = SignalList(all.Count + 1);
            void Row(int id, string name, Func<Color> lamp)
            {
                void Set(List<int> to, List<int> other) { if (!to.Remove(id)) { to.Add(id); other.Remove(id); } }
                SignalRow(list, "sense-light-" + id, name, lamp, ($"sense-red-{id}", "Vermelho", s.red.Contains(id), lampInks[0], () => Set(s.red, s.amber)), ($"sense-amber-{id}", "Amarelo", s.amber.Contains(id), lampInks[1], () => Set(s.amber, s.red)));
            }
            Row(Sense.Trouble, "Um problema", () => Troubles > 0 ? lampInks[0] : LampOff);
            foreach (var x in all) Row(x.id, x.Name, () => InkOf(x));
        }

        // ---------- Automático ----------

        void AutoPanel(Entity e)
        {
            SideBox("auto", "Automático", () => { autoFor = null; RefreshRing(true); });
            SideSay(e is Belt ? "Só esta célula do tapete" : NameOf(e), 20, null, 0);
            if (e is Feeder or Dock { open: false })
            {
                int how = Senses.Follows(e);
                SideSay("Material", 20, null, 6);
                foreach (var (to, text) in new[] { (0, "Larga sempre o mesmo"), (1, "Só a quantidade do pedido"), (2, "O material e a quantidade do pedido") })
                {
                    var b = Choice("auto-follow-" + to, how == to, () => { Follow(e, to); RefreshRing(true); }, Slab, SlabOver, 42, 12, 7);
                    (b.style.marginBottom, b.style.justifyContent) = (6, Justify.FlexStart);
                    b.Add(Say(text, 19));
                    senseBox.Add(b);
                }
                if (how > 0 && !game.senses.HasReader) SideSay("Falta um leitor de pedidos na fábrica.", 18, Gold, 2);
            }
            SideSay(e is Belt ? "Só anda quando" : "Só trabalha quando", 20, null, 10);
            var all = game.senses.All;
            if (all.Count == 0)
            {
                SideSay("Ainda não há sinais. O laser, o contador e a câmara estão em Tapetes, Acessórios. O botão, o semáforo e o leitor de pedidos estão em Máquinas, Controlo.", 18, Words, 0);
                return;
            }
            var list = SignalList(all.Count);
            foreach (var s in all)
            {
                bool on = e.gate != null && e.gate.on.Contains(s.id), off = e.gate != null && e.gate.off.Contains(s.id);
                void Set(bool want)
                {
                    var g = e.gate?.Copy() ?? new Gate();
                    bool had = want ? on : off;
                    g.on.Remove(s.id);
                    g.off.Remove(s.id);
                    if (!had) (want ? g.on : g.off).Add(s.id);
                    game.senses.Set(e, g);
                }
                SignalRow(list, "auto-" + s.id, s.Name, () => InkOf(s), ($"auto-on-{s.id}", "Ligado", on, lampInks[2], () => Set(true)), ($"auto-off-{s.id}", "Desligado", off, lampInks[1], () => Set(false)));
            }
            var now = LiveText(senseLive, () => e.gate == null ? "Não espera por nada." : game.senses.Waits(e) ?? "Pode trabalhar.");
            (now.name, now.style.fontSize, now.style.marginTop, now.style.marginLeft, now.style.paddingLeft, now.style.whiteSpace) = ("auto-now", 18, 6, 0, 0, WhiteSpace.Normal);
            senseBox.Add(now);
        }
    }
}
