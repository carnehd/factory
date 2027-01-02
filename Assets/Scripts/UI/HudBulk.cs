using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// O painel de várias coisas escolhidas ao mesmo tempo, à esquerda: quantas de cada tipo, as peças que lá estão agora, e o que se pode
    /// fazer a todas. Um grupo tem o mesmo painel, com o nome dele. Uma linha ou um elevador escolhidos com um clique têm o painel de HudBeltsPage, e os botões à volta.
    /// </summary>
    public sealed partial class Hud
    {
        const float BulkWide = 304;
        VisualElement bulk, bulkKeys, copyKeys, beltKeys;
        string bulkKey;
        float bulkAt;
        bool naming;
        /// <summary>O nome de cada peça que se viu. Compara-se uma vez cada forma.</summary>
        InspectionLog bulkLog = new InspectionLog();

        bool Bulk => game.build.Mode == BuildMode.Select && opened == Window.None && game.build.Chosen
                     && (game.build.Boxed || game.build.SelectedGroup != null || Belts == null);
        bool BulkOpen => bulkKey != null;

        static readonly (string icon, string one, string many, Func<Entity, bool> of)[] sorts =
        {
            ("arm", "Máquina", "Máquinas", e => e is Machine), ("belt", "Tapete", "Tapetes", e => e is Belt), ("trash", "Lixo", "Lixos", e => e is Bin),
            ("lift", "Elevador", "Elevadores", e => e is LiftStation), ("shelf", "Estante", "Estantes", e => e is Shelf), ("box", "Entrada", "Entradas", e => e is Dock { open: false }), ("box", "Área de carga", "Áreas de carga", e => e is Dock { open: true }), ("rot", "Oval", "Ovais", e => e is Oval),
            ("check", "Controlo", "Controlos", e => e is Checker), ("swap", "Separador", "Separadores", e => e is Sorter), ("full", "Pulmão", "Pulmões", e => e is BufferRack), ("bridge", "Cruzamento", "Cruzamentos", e => e is Crossover),
            ("rot", "De rodar", "De rodar", e => e is Turner), ("eye", "Inspeção", "Inspeções", e => e is Inspector), ("box", "Fonte", "Fontes", e => e is Feeder), ("flag", "Sinal", "Sinais", e => e is SenseBox), ("cold", "De vidro", "De vidro", e => e is GlassPlant { Dries: false }), ("cold", "De secar", "De secar", e => e is GlassPlant { Dries: true }), ("box", "Do fim da linha", "Do fim da linha", e => e is Gear),
            ("tube", "Bomba", "Bombas", e => e is Pump), ("drop", "De tinta", "De tinta", e => e is Vat)
        };

        void BuildBulk()
        {
            bulk = new VisualElement { name = "bulk", pickingMode = PickingMode.Position };
            Place(bulk, 20, 90, width: BulkWide);
            (bulk.style.backgroundColor, bulk.style.color, bulk.style.display) = (Glassy, Words, DisplayStyle.None);
            bulk.style.paddingLeft = bulk.style.paddingRight = bulk.style.paddingTop = bulk.style.paddingBottom = 10;
            Border(bulk, 2, Gold);
            Round(bulk, 8);
            factoryUi.Add(bulk);

            // Com uma linha ou um tapete na mão, as teclas ficam à vista.
            bulkKeys = Keys("bulk-keys", ("Clique", "põe"), ("R", "roda"), ("Esc", "larga"));
            copyKeys = Keys("copy-keys", ("Clique", "põe"), ("Shift e clique", "põe e continua"), ("R", "roda"), ("Esc", "larga"));
            beltKeys = Keys("belt-keys", ("Arrasta", "põe"), ("Clique", "põe um"), ("E e Q", "altura"), ("2", "muda o tipo"), ("Esc", "larga"));
        }

        VisualElement Keys(string name, params (string key, string does)[] all)
        {
            var bulkKeys = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            Place(bulkKeys, 20, bottom: 122);
            (bulkKeys.style.backgroundColor, bulkKeys.style.color, bulkKeys.style.flexDirection, bulkKeys.style.alignItems, bulkKeys.style.display) = (Glassy, Words, FlexDirection.Row, Align.Center, DisplayStyle.None);
            (bulkKeys.style.paddingLeft, bulkKeys.style.paddingTop, bulkKeys.style.paddingBottom) = (12, 9, 9);
            Round(bulkKeys, 8);
            KeysIn(bulkKeys, all);
            factoryUi.Add(bulkKeys);
            return bulkKeys;
        }

        static void KeysIn(VisualElement to, params (string key, string does)[] all)
        {
            var line = Line();
            foreach (var (key, does) in all)
            {
                var k = Say(key, 16);
                k.style.backgroundColor = SlabOver;
                k.style.paddingLeft = k.style.paddingRight = 7;
                k.style.paddingTop = k.style.paddingBottom = 2;
                Round(k, 4);
                line.Add(k);
                var l = Say(does, 16);
                (l.style.marginLeft, l.style.marginRight) = (7, 16);
                line.Add(l);
            }
            to.Add(line);
        }

        float pressedAt;
        /// <summary>O clique só chega ao botão depois de se largar o rato: refazer o painel nesse instante perdia-o.</summary>
        bool Clicking => Pressing || Time.unscaledTime - pressedAt < 0.15f;

        void TickBulk()
        {
            if (Pressing) pressedAt = Time.unscaledTime;
            bool hand = game.build.Mode == BuildMode.Put && opened == Window.None, twin = hand && game.build.Line.copy;
            var put = hand && !twin ? DisplayStyle.Flex : DisplayStyle.None;
            if (bulkKeys.style.display != put) bulkKeys.style.display = put;
            var paste = twin ? DisplayStyle.Flex : DisplayStyle.None;
            if (copyKeys.style.display != paste) copyKeys.style.display = paste;
            var lay = game.build.Mode == BuildMode.Belt && opened == Window.None && strip == Strip.None ? DisplayStyle.Flex : DisplayStyle.None;
            if (beltKeys.style.display != lay) beltKeys.style.display = lay;
            if (Time.unscaledTime < bulkAt || !Bulk && !Alone && bulkKey == null) return;
            RefreshBulk(false);
        }

        void RefreshBulk(bool now)
        {
            if (bulk == null) return;
            // Escolher várias coisas no chão tem um painel só delas: a lista da Fábrica dá-lhe o lugar.
            if (DrawerOpen && Bulk && game.build.Boxed) CloseDrawer();
            if (DrawerOpen || !Bulk && !Alone)
            {
                if (bulkKey == null) return;
                (bulkKey, naming, zoneNaming) = (null, false, false);
                bulkLive.Clear();
                bulk.Clear();
                bulk.style.display = DisplayStyle.None;
                return;
            }
            bulkAt = Time.unscaledTime + 0.5f;
            if (!now) foreach (var a in bulkLive) a();
            if (Alone)
            {
                string one = AloneKey();
                // A meio de um arrasto no cursor, o painel espera.
                if (one == bulkKey && !now || !now && Clicking) return;
                // O nome que se está a escrever não se perde.
                if (one == bulkKey && zoneNaming && bulk.Q("zone-name-field") != null) return;
                (bulkKey, naming) = (one, false);
                bulk.Clear();
                bulkLive.Clear();
                bulk.style.display = DisplayStyle.Flex;
                FillAlone();
                return;
            }
            var build = game.build;
            var things = build.Selected;
            var group = build.SelectedGroup;
            if (group == null) naming = false;
            build.Prune();
            var pieces = build.ByPieces ? Tell(build.Loose, build.Stock.Select(s => (s.load.kind, s.load.count))) : PiecesIn(things);
            string key = $"{things.Count}|{things.FirstOrDefault()?.GetHashCode()}|{things.LastOrDefault()?.GetHashCode()}|{group?.id}{group?.name}|{build.Clip != null}{build.Armed}{details}{naming}{build.Boxed}{build.Choice}{build.InArea(AreaPick.Máquinas)},{build.InArea(AreaPick.Tapetes)},{(build.ByPieces ? build.Loose.Count(game.belts.Holds) : 0)}"
                         + string.Join("", sorts.Select(s => things.Count(s.of) + ",")) + things.Count(e => e.shut) + things.Exists(e => e is Belt { wear: > 0.005f }) + things.Exists(e => e is Belt { broken: > 0 })
                         + string.Join("|", pieces.Select(p => p.name + p.count)) + (details ? TuneKey(things.OfType<Belt>().ToList()) : "");
            // O nome que se está a escrever não se perde.
            if (key == bulkKey && !now || !now && Clicking || naming && bulk.Q("bulk-name-field") != null && !now) return;
            bulkKey = key;
            bulk.Clear();
            bulkLive.Clear();
            bulk.style.display = DisplayStyle.Flex;

            // ---------- O nome ----------
            var top = Line();
            top.style.height = 30;
            if (naming)
            {
                var field = new TextField { name = "bulk-name-field", maxLength = Groups.NameLength, value = group.name };
                field.AddToClassList("mark-field");
                (field.style.flexGrow, field.style.flexShrink) = (1, 1);
                void Done() { if (!naming) return; naming = false; game.RenameGroup(group, field.value); RefreshBulk(true); }
                field.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Escape) { e.StopPropagation(); Done(); } }, TrickleDown.TrickleDown);
                field.RegisterCallback<FocusOutEvent>(_ => Done());
                top.Add(field);
                field.schedule.Execute(() => { field.Focus(); field.SelectAll(); });
            }
            else
            {
                var title = Cut(Say(group?.name ?? "Selecionado", 21));
                (title.name, title.style.unityFontStyleAndWeight, title.style.flexShrink) = ("bulk-title", FontStyle.Bold, 1);
                top.Add(title);
                if (group != null) top.Add(Small("bulk-rename", "pen", "Mudar o nome", () => { naming = true; RefreshBulk(true); }));
            }
            var gap = new VisualElement();
            gap.style.flexGrow = naming ? 0 : 1;
            top.Add(gap);
            top.Add(Small("bulk-drop", "x", "Largar", () => build.Drop()));
            bulk.Add(top);

            // ---------- Tudo, máquinas, tapetes ou objetos ----------
            if (build.Boxed && !naming)
            {
                VisualElement two = null;
                void Choose(string id, string icon, string text, AreaPick pick, string tip)
                {
                    if (two == null || two.childCount == 2)
                    {
                        two = Line();
                        (two.style.marginTop, two.style.marginRight) = (6, -6);
                        bulk.Add(two);
                    }
                    bool lit = build.Choice == pick;
                    // As peças vão e vêm: esse botão trabalha sempre, e o painel diz se não há nenhuma.
                    var b = Tap(id, () => { build.Choose(pick); RefreshBulk(true); }, lit ? Gold : Inset, lit ? GoldOver : SlabOver, 5, pick == AreaPick.Peças || build.InArea(pick) > 0);
                    (b.style.height, b.style.flexGrow, b.style.flexBasis, b.style.marginRight) = (38, 1, 0, 6);
                    b.tooltip = tip;
                    if (lit) b.style.color = Dark;
                    b.Add(Mark(icon, 18, 7));
                    var l = Say(text, 17, lit ? Dark : Words);
                    l.style.unityFontStyleAndWeight = FontStyle.Bold;
                    b.Add(l);
                    two.Add(b);
                }
                Choose("pick-all", "grid", "Tudo", AreaPick.Tudo, "Tudo o que a área apanhou");
                Choose("pick-machines", "arm", "Máquinas", AreaPick.Máquinas, "Só as máquinas, as estantes e o resto do equipamento");
                Choose("pick-belts", "belt", "Tapetes", AreaPick.Tapetes, "Só os tapetes e os cruzamentos");
                Choose("pick-pieces", "box", "Objetos", AreaPick.Peças, "Só as peças: matéria-prima e peças feitas");
            }
            bool byPieces = build.ByPieces, withPieces = byPieces || !build.Boxed || build.Choice == AreaPick.Tudo;
            if (!withPieces) pieces.Clear();

            // ---------- O que está escolhido ----------
            var kinds = Line();
            (kinds.style.flexWrap, kinds.style.marginTop, kinds.style.marginRight) = (Wrap.Wrap, 6, -6);
            float third = (BulkWide - 24 - 12) / 3;
            foreach (var s in sorts)
            {
                var of = things.FindAll(e => s.of(e));
                if (of.Count == 0) continue;
                var c = Tap("bulk-kind-" + s.icon, () =>
                {
                    if (of.Count == things.Count) return;
                    if (of.Count == 1 && of[0] is not Belt) { build.Drop(); ShowCard(of[0]); } else build.Select(of, true, build.Boxed);
                }, Inset, SlabOver, 5);
                (c.style.width, c.style.height, c.style.flexDirection, c.style.marginRight, c.style.marginBottom) = (third, 54, FlexDirection.Column, 6, 6);
                if (of.Count < things.Count) c.tooltip = "Ficar só com isto";
                var up = Line();
                var pic = Mark(s.icon, 21, 7);
                pic.style.color = Faint;
                up.Add(pic);
                var n = Say(of.Count.ToString(), 22);
                n.style.unityFontStyleAndWeight = FontStyle.Bold;
                up.Add(n);
                c.Add(up);
                c.Add(Say(of.Count == 1 ? s.one : s.many, 16, Faint));
                bulk.Add(kinds);
                kinds.Add(c);
            }

            // ---------- As peças ----------
            if (!byPieces && withPieces)
            {
                var head = Say("Peças nesta área", 16, Faint);
                (head.style.marginTop, head.style.marginBottom) = (2, 4);
                bulk.Add(head);
            }
            if (byPieces) bulk.Add(Gap(8));
            int most = byPieces ? 8 : details ? 2 : 5;
            foreach (var p in pieces.Take(pieces.Count > most ? most - 1 : most))
            {
                var r = byPieces && pieces.Count > 1 ? Tap("piece-only", () => { build.Narrow(i => Called(i.Shape) == p.name, l => StockName(l.kind) == p.name); RefreshBulk(true); }, Inset, SlabOver, 4) : Line();
                if (byPieces && pieces.Count > 1) (r.tooltip, r.style.justifyContent) = ("Ficar só com estas", Justify.FlexStart);
                r.AddToClassList("bulk-piece");
                (r.style.height, r.style.backgroundColor, r.style.marginBottom, r.style.paddingLeft, r.style.paddingRight) = (32, Inset, 4, 6, 10);
                Round(r, 4);
                var pic = p.pic();
                (pic.style.width, pic.style.height, pic.style.marginRight, pic.style.flexShrink, pic.style.flexGrow, pic.style.alignSelf) = (38, 28, 8, 0, 0, Align.Center);
                pic.style.backgroundColor = Color.clear;
                Round(pic, 4);
                r.Add(pic);
                var say = Cut(Say(p.name, 16));
                (say.style.flexGrow, say.style.flexShrink) = (1, 1);
                r.Add(say);
                var n = Say(p.count.ToString("N0", Pt), 19, Gold);
                (n.style.unityFontStyleAndWeight, n.style.marginLeft) = (FontStyle.Bold, 8);
                r.Add(n);
                bulk.Add(r);
            }
            if (pieces.Count > most) bulk.Add(Note($"E mais {pieces.Count - most + 1} tipos, {pieces.Skip(most - 1).Sum(p => p.count).ToString("N0", Pt)} peças."));
            if (pieces.Count == 0 && withPieces) bulk.Add(Note("Agora não há nenhuma."));

            // ---------- O que já se fazia ----------
            var more = Line();
            (more.style.marginTop, more.style.marginRight, more.style.flexWrap) = (4, -6, Wrap.Wrap);
            void Slim(string id, string icon, string text, Action click)
            {
                var b = Tap(id, click, Inset, SlabOver, 5);
                (b.style.height, b.style.flexGrow, b.style.flexBasis, b.style.marginRight, b.style.marginBottom) = (32, 1, 84, 6, 4);
                b.Add(Mark(icon, 16, 6));
                b.Add(Say(text, 16));
                more.Add(b);
            }
            var belts = things.OfType<Belt>().ToList();
            var keep = things.FindAll(Lines.Keeps);
            if (keep.Count > 0)
            {
                bool on = keep.TrueForAll(e => e.shut);
                Slim("select-power", on ? "play" : "pause", on ? "Arrancar" : "Parar", () => { game.SwitchThings(keep, on); RefreshBulk(true); });
                Slim("select-store", "box", "Guardar", () => build.StoreSelected(false));
            }
            if (belts.Exists(b => b.broken > 0)) Slim("select-repair", "wrench", "Reparar", () => { game.RepairBelts(belts); RefreshBulk(true); });
            else if (belts.Exists(b => b.wear > 0.005f)) Slim("select-care", "wrench", "Cuidar", () => { game.CareBelts(belts); RefreshBulk(true); });
            if (belts.Count == things.Count && belts.Count > 0)
            {
                Slim("bulk-kinds", "belt", "Tipo", OpenKinds);
                Slim("bulk-details", "gauge", details ? "Menos" : "Detalhes", () => { details = !details; RefreshBulk(true); });
            }
            if (more.childCount > 0) bulk.Add(more);
            if (details && belts.Count == things.Count && belts.Count > 0) BeltTune(belts);
            if (keep.Count < things.Count) bulk.Add(Note("As bombas, os depósitos, as estantes, as entradas e os tapetes ovais movem-se um a um."));

            // ---------- Os seis botões ----------
            int gone = things.Count(e => e.Removable);
            if (build.Armed && !byPieces) bulk.Add(Note($"Apagar {gone}? Carrega outra vez. Recebes {Ui.Euro(things.Where(e => e.Removable).Sum(e => e.Refund))}.", Gold));
            VisualElement acts = null;
            void Act(string id, string icon, string text, Action click, bool works = true, bool red = false, string tip = null)
            {
                if (acts == null || acts.childCount == 3)
                {
                    acts = Line();
                    (acts.style.marginTop, acts.style.marginRight) = (6, -6);
                    bulk.Add(acts);
                }
                var b = Tap("select-" + id, click, red ? Stop : Slab, red ? new Color32(0xF5, 0x62, 0x45, 255) : SlabOver, 5, works);
                (b.style.height, b.style.flexGrow, b.style.flexBasis, b.style.flexDirection, b.style.marginRight) = (56, 1, 0, FlexDirection.Column, 6);
                b.tooltip = tip;
                b.Add(Mark(icon, 20));
                var l = Say(text, 16);
                (l.style.unityFontStyleAndWeight, l.style.marginTop) = (FontStyle.Bold, 3);
                b.Add(l);
                acts.Add(b);
            }
            if (byPieces)
            {
                int held = build.Loose.Count(game.belts.Holds);
                if (build.Armed) bulk.Add(Note(held == 1 ? "Apagar 1 peça? Carrega outra vez. Não recebes nada por ela." : $"Apagar {held} peças? Carrega outra vez. Não recebes nada por elas.", Gold));
                else if (held < build.Loose.Count || build.Stock.Count > 0) bulk.Add(Note("Só se apagam as que estão nos tapetes."));
                Act("delete", "trash", "Apagar", build.RemoveSelected, held > 0, true);
                return;
            }
            bool twins = things.Exists(Lines.Copies);
            Act("clip", "copy", "Copiar", () => { build.CopyToClip(); RefreshBulk(true); }, twins, false, "Ctrl+C");
            Act("paste", "paste", "Colar", build.Paste, build.Clip != null, false, "Ctrl+V");
            Act("copy", "plus", "Duplicar", build.CopySelected, twins, false, "Copiar e colar de uma vez");
            Act("move", "move", "Mover", () => build.StoreSelected(true), keep.Count > 0);
            if (group == null) Act("group", "grid", "Agrupar", () =>
            {
                var made = game.GroupThings(things.ToList());
                build.SelectGroup(made);
                Toast($"{made.name} feito. Clica numa das coisas dele para as escolher todas.", false);
            }, things.Count > 1);
            else Act("ungroup", "grid", "Separar", () =>
            {
                var all = things.ToList();
                game.BreakGroup(group);
                build.Select(all, true);
            });
            Act("delete", "trash", "Apagar", build.RemoveSelected, gone > 0, true);
        }

        static VisualElement Small(string name, string icon, string tip, Action click)
        {
            var b = Tap(name, click, Color.clear, Slab, 5);
            (b.style.width, b.style.height, b.style.marginLeft, b.tooltip) = (30, 28, 6, tip);
            b.Add(Mark(icon, 17));
            return b;
        }

        static Label Note(string text, Color? color = null)
        {
            var l = Say(text, 16, color ?? Faint);
            (l.style.whiteSpace, l.style.marginTop) = (WhiteSpace.Normal, 2);
            return l;
        }

        /// <summary>As peças que estão agora nestas coisas, as mais vistas primeiro. As que têm o mesmo nome contam juntas.</summary>
        List<(string name, int count, Func<VisualElement> pic)> PiecesIn(List<Entity> things) => Tell(things.SelectMany(e => e.Pieces).Where(p => p != null).Distinct(),
            things.OfType<Shelf>().Where(s => !s.endless && s.Count > 0).Select(s => (s.kind, s.Count)), things.OfType<BufferRack>());

        static string StockName(RawKind k) { string name = RawLoad.Name(k); return char.ToUpper(name[0]) + name.Substring(1); }
        string Called(PartShape s) { var kind = bulkLog.kinds[bulkLog.KindOf(s)]; return kind.name ?? NameOf(kind.shape); }
        static VisualElement Gap(float high) { var v = new VisualElement(); v.style.height = high; return v; }

        List<(string name, int count, Func<VisualElement> pic)> Tell(IEnumerable<PartItem> items, IEnumerable<(RawKind kind, int count)> stock, IEnumerable<BufferRack> racks = null)
        {
            var all = new List<(string name, int count, Func<VisualElement> pic)>();
            void Add(string name, int n, Func<VisualElement> pic)
            {
                int i = all.FindIndex(p => p.name == name);
                if (i < 0) all.Add((name, n, pic)); else all[i] = (name, all[i].count + n, all[i].pic);
            }
            if (bulkLog.kinds.Count > 400) bulkLog = new InspectionLog();
            var sum = new Dictionary<int, int>();
            void Shape(PartShape s) { int k = bulkLog.KindOf(s); sum[k] = sum.TryGetValue(k, out int n) ? n + 1 : 1; }
            foreach (var p in items) Shape(p.Shape);
            if (racks != null) foreach (var r in racks) foreach (var (shape, _) in r.Stock()) Shape(shape);
            foreach (var (k, n) in stock) Add(StockName(k), n, () => thumbs.Load(k));
            foreach (var kv in sum)
            {
                var kind = bulkLog.kinds[kv.Key];
                Add(kind.name ?? NameOf(kind.shape), kv.Value, () => thumbs.Made("bulk" + ShapeText.Of(kind.shape).GetHashCode(), "", kind.shape));
            }
            return all.OrderByDescending(p => p.count).ThenBy(p => p.name).ToList();
        }

        /// <summary>O nome de uma peça que não é de nenhum pedido: o que se lhe deu na Oficina, o da matéria-prima, ou as medidas.</summary>
        internal string NameOf(PartShape s)
        {
            string text = ShapeText.Of(s);
            foreach (var (name, shape) in game.shapes.List()) if (ShapeText.Of(shape) == text) return name;
            foreach (var m in Warehouse.Materials)
                foreach (var f in Warehouse.FormsOf(m))
                    if (m != Substance.Areia && !new RawKind(f, m).Bulk && ShapeText.Of(PartShape.Raw(new RawKind(f, m))) == text) return $"{Workshop.OneOf(f, m)} de {m.ToString().ToLower()}";
            return $"Peça {s.size.x * 100:0} × {s.size.z * 100:0} × {s.size.y * 100:0} cm";
        }
    }
}
