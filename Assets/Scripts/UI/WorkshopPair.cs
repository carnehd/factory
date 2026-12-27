using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Máquina de juntar: as duas peças com que se desenha e testa, e a caixa onde se escolhem.
    /// Vêm das estantes, de formas genéricas ou das máquinas já desenhadas. Escolher não gasta nada, e os materiais das duas são os que a máquina aceita. Folha em Conceitos/ux/folha-oficina.md, "Juntar: as duas peças".
    /// </summary>
    public sealed partial class Workshop
    {
        VisualElement picker;
        readonly Label[] seals = new Label[2];
        /// <summary>A peça que se está a escolher: 1, 2 ou 0 com a caixa fechada.</summary>
        int pick;
        enum PickTab { Armazém, Genéricas, Máquinas }
        /// <summary>Fica no último separador usado.</summary>
        PickTab pickTab;
        /// <summary>As peças com que a máquina abre enquanto não se escolhem outras.</summary>
        PairPart[] plain;

        public int Picking => pick;

        void BuildPairUi()
        {
            for (int i = 0; i < 2; i++)
            {
                ui.Add(seals[i] = Ui.Text((i + 1).ToString(), "ws-seal"));
                seals[i].name = "ws-seal-" + (i + 1);
                seals[i].style.display = DisplayStyle.None;
            }
        }

        // ---------- As duas peças ----------

        /// <summary>As do pedido, se ele junta duas. Senão, uma tábua e um cubo: de ferro, se for para soldar.</summary>
        void PlainPair()
        {
            var o = game.orders.Current;
            plain = o.parts != null ? new[] { PairPart.Of(o, 0), PairPart.Of(o, 1) } : PairPart.Plain(Draft.IsAssembler ? Draft.steps[0].fixing : Fixing.Cola);
        }

        public PairPart PartAt(int i)
        {
            if (plain == null) PlainPair();
            if (Draft.pair.Count != 2) return plain[i];
            var p = Draft.pair[i];
            if (Flat(p) != null) return p;
            // A máquina de onde vinha já não existe: fica uma forma simples do mesmo material, para o par não mudar sozinho.
            if (spare[i] == null || spare[i].material != p.material) spare[i] = PairPart.Generic(i == 0 ? RawForm.Tábua : RawForm.Cubo, p.material);
            return spare[i];
        }
        readonly PairPart[] spare = new PairPart[2];

        PartShape Flat(PairPart p) => p.Flat(game.orders, game.library);
        string KeyOf(PairPart p) => p.Key() + (p.from == PairFrom.Máquina ? PairPart.FinalKey(game.library.Find(p.machine), game.library) : "");

        /// <summary>O desenho como está guardado, com o par que as máquinas da fábrica usam agora. Null se ainda não é uma máquina de juntar.</summary>
        MachineBlueprint Kept => game.library.items.Find(b => b.id == Draft.id && b.IsAssembler);
        /// <summary>Uma máquina de antes de se escolherem as peças: aceita tudo, enquanto não se mexer nelas.</summary>
        bool TakesAll => Draft.pair.Count != 2 && Kept is MachineBlueprint k && k.pair.Count != 2;
        string Accepts => TakesAll ? "todos os materiais" : Only(PartAt(0).material, PartAt(1).material);
        static string Only(Substance a, Substance b) => (a == b ? "só " : "") + MachineBlueprint.Pair(a, b);
        /// <summary>Guardar vai mudar os materiais que as máquinas da fábrica aceitam.</summary>
        bool PairChanged => Draft.IsAssembler && Placed > 0 && !TakesAll && Kept is MachineBlueprint k && !k.SamePair(new MachineBlueprint { steps = Draft.steps, pair = { PartAt(0), PartAt(1) } });

        /// <summary>Por baixo dos dois quadros: os materiais que a máquina aceita, e os que aceita agora na fábrica se mudaram.</summary>
        void AcceptsLine(VisualElement box)
        {
            bool changed = PairChanged;
            var line = Ui.Box("ws-accepts");
            line.name = "ws-accepts";
            line.pickingMode = PickingMode.Position;
            line.tooltip = "A máquina só aceita peças dos materiais das duas que escolheres";
            line.EnableInClassList("changed", changed);
            if (changed) line.Add(new Icon("warn", 15));
            var text = Ui.Box("ws-accepts-text");
            text.Add(Ui.Text("Aceita " + Accepts));
            if (changed) text.Add(Ui.Text("Na fábrica: " + (Kept is MachineBlueprint { Accepts: not null } was ? Only(was.pair[0].material, was.pair[1].material) : "todos"), "ws-accepts-was"));
            line.Add(text);
            box.Add(line);
        }

        /// <summary>As peças escolhidas passam a ser do desenho, para ficarem guardadas com ele e se poder voltar atrás.</summary>
        List<PairPart> Own()
        {
            if (Draft.pair.Count != 2 || !ReferenceEquals(Draft.pair[0], PartAt(0)) || !ReferenceEquals(Draft.pair[1], PartAt(1))) Draft.pair = new List<PairPart> { PartAt(0).Clone(), PartAt(1).Clone() };
            return Draft.pair;
        }

        readonly (string key, PartShape shape)[] made = new (string, PartShape)[2];

        PartShape PairShape(int i)
        {
            var p = PartAt(i);
            string key = KeyOf(p);
            if (made[i].key != key)
            {
                // Só as genéricas são daqui: as outras são as mesmas que andam na fábrica.
                if (made[i].key != null && made[i].key.StartsWith("0")) made[i].shape.ReleaseMesh();
                made[i] = (key, PairPart.Turned(Flat(p), p.turn));
            }
            return made[i].shape;
        }

        string PairKey => KeyOf(PartAt(0)) + "/" + KeyOf(PartAt(1));

        /// <summary>As duas escolhidas são as que o pedido quer juntar, por esta ordem ou ao contrário.</summary>
        bool PairOf(Order o) => o.PartOk(0, first) && o.PartOk(1, second) || o.PartOk(1, first) && o.PartOk(0, second);

        string NameOf(PairPart p) => p.from == PairFrom.Pedido ? game.orders.Find(p.order).partNames[p.index] : p.from == PairFrom.Máquina ? game.library.Find(p.machine).name : OneOf(p.form, p.material);
        string FullName(PairPart p) => p.from == PairFrom.Pedido ? NameOf(p) : p.from == PairFrom.Máquina ? NameOf(p) + ", " + p.material.ToString().ToLower() : NameOf(p) + " de " + p.material.ToString().ToLower();
        static string Sizes(PartShape s) => $"{s.size.x * 100:0} × {s.size.z * 100:0} × {s.size.y * 100:0} cm";

        VisualElement PairPicture(int i)
        {
            var shape = PairShape(i);
            var pic = game.hud.Thumbs.Picture("ws-pair-" + i, KeyOf(PartAt(i)), t => Kit.Show("Peça", t, UnityEngine.Object.Instantiate(shape.Mesh), Mats.ForShape(shape)), -32, 26, 0.86f);
            pic.AddToClassList("ws-tile-pic");
            return pic;
        }

        static Button Tile(VisualElement to, string id, VisualElement pic, string name, bool on, string say, Action click)
        {
            var b = Ui.Button("", click, "ws-tile");
            b.name = id;
            b.tooltip = say;
            pic.AddToClassList("ws-tile-pic");
            b.Add(pic);
            var under = Ui.Box("ws-tile-under");
            under.Add(Ui.Text(name));
            b.Add(under);
            b.EnableInClassList("on", on);
            to.Add(b);
            return b;
        }

        void PairFrames()
        {
            var row = Family(optLeft, "Peça", "Escolhe as duas", -1);
            for (int i = 0; i < 2; i++)
            {
                int n = i + 1;
                var b = Tile(row, "ws-pair-" + n, PairPicture(i), NameOf(PartAt(i)), pick == n, (n == 1 ? "Peça 1: fica parada" : "Peça 2: o braço põe-na") + ". Clica para escolher", () => Pick(pick == n ? 0 : n));
                b.AddToClassList("ws-pair");
                b.Add(Ui.Text(n.ToString(), "ws-nr"));
                if (i > 0) continue;
                var swap = Option(row, "swap", null, false, () => Do(() => { var p = Own(); (p[0], p[1]) = (p[1], p[0]); }), "Trocar a 1 com a 2");
                swap.name = "ws-pair-swap";
                swap.AddToClassList("ws-pair-swap");
            }
            AcceptsLine(row.parent);
        }

        /// <summary>Abre a escolha da peça 1 ou 2; com 0 fecha-a.</summary>
        public void Pick(int n)
        {
            if (n > 0) Selected = 0;
            pick = n;
            BuildStrip();
            BuildBar();
        }

        // ---------- A escolha ----------

        /// <summary>O que há nas estantes, por material: as que têm mais primeiro, e a areia no fim.</summary>
        List<(RawKind kind, int count)> OnShelves()
        {
            var all = new List<(RawKind kind, int count)>();
            foreach (var s in game.warehouse.shelves)
            {
                if (s.Count == 0) continue;
                int i = all.FindIndex(x => x.kind == s.kind);
                if (i < 0) all.Add((s.kind, s.Count)); else all[i] = (s.kind, all[i].count + s.Count);
            }
            int Rank(RawKind k) => k.substance == Substance.Areia ? 1000 : (int)k.substance * 20 + (int)k.form;
            all.Sort((a, b) => Rank(a.kind) - Rank(b.kind));
            return all;
        }

        /// <summary>Uma peça que sai de uma máquina do jogador. nr é o número dela quando a máquina faz mais do que uma, ou 0.</summary>
        sealed class Out { public MachineBlueprint bp; public PartShape made; public int which, nr; public string id, pic, say; public bool real; }

        /// <summary>As máquinas da fábrica com o desenho aberto, ou só aquela em que se clicou.</summary>
        List<Machine> Standing => from != null && game.grid.entities.Contains(from) ? new List<Machine> { from }
            : game.grid.entities.FindAll(e => e is Machine m && m.bp.id == Draft.id).ConvertAll(e => (Machine)e);

        /// <summary>As peças que chegam mesmo a esta máquina, na fábrica. input é a entrada: 0 ou, numa de juntar, 1.</summary>
        List<Out> Arriving(int input)
        {
            var all = new List<Out>();
            foreach (var m in Standing) if (m.Core.came[input] is PartShape s) Real(all, 0, s, "chega-" + input, "Chega aqui", "Chega mesmo a esta máquina, na fábrica");
            return all;
        }

        /// <summary>Para os ensaios: a peça que a Oficina mostra a entrar, e as que dá a escolher.</summary>
        internal PartShape Entering(int i) => Draft.IsAssembler ? i == 0 ? first : second : TestPiece();
        internal PartShape Leaving => ShapeAt(Draft.steps.Count - 1);
        internal List<(string name, PartShape made)> Offered => OutOfMachines().ConvertAll(x => (x.bp.name + (x.nr > 0 ? " " + x.nr : ""), x.made));

        /// <summary>Junta uma peça da fábrica à lista, se ainda não estiver lá uma igual desde este ponto.</summary>
        static void Real(List<Out> all, int since, PartShape s, string id, string name, string say)
        {
            if (s.substance == Substance.Areia) return;
            for (int i = since; i < all.Count; i++) if (RealPiece.Alike(all[i].made, s)) return;
            var b = RealPiece.Of(s, name);
            int more = all.FindAll(x => x.id == id || x.id.StartsWith(id + "-outra")).Count;
            all.Add(new Out { bp = b, made = s, id = id + (more > 0 ? "-outra" + more : ""), pic = "sai" + b.id + "#0", say = say, real = true });
        }

        /// <summary>Ao abrir uma máquina que já está na fábrica, desenha-se com a peça que lá chega e não com a que se imaginou.</summary>
        void UseArriving()
        {
            if (Draft.IsAssembler)
            {
                if (Arriving(0).Count + Arriving(1).Count > 0) pickTab = PickTab.Máquinas;
                if (Draft.pair.Count != 2) return;
                for (int i = 0; i < 2; i++)
                {
                    var real = Arriving(i);
                    if (real.Count == 0 || real.Exists(x => RealPiece.Alike(x.made, PairPart.Turned(Flat(Draft.pair[i]) ?? x.made, Draft.pair[i].turn)) && Flat(Draft.pair[i]) != null)) continue;
                    var first = real.Find(x => x.made.substance == Draft.pair[i].material);
                    if (first != null) Draft.pair[i] = PairPart.From(first.bp, first.made);
                }
                return;
            }
            if (Draft.IsFurnace) return;
            var came = Arriving(0);
            if (came.Count == 0 || came.Exists(x => RealPiece.Alike(x.made, TestPiece()))) return;
            (afterFrom, afterOut, material) = (came[0].bp, 0, came[0].made.substance);
        }

        /// <summary>
        /// As peças que saem das outras máquinas do jogador: a que cada uma faz e, a seguir, as sobras que saem por um tapete. Das que já
        /// trabalharam na fábrica mostra-se a peça que saiu mesmo; das outras, a que devia sair conforme o desenho.
        /// </summary>
        List<Out> OutOfMachines()
        {
            var all = new List<Out>();
            foreach (var b in game.library.items)
            {
                if (b.id == Draft.id) continue;
                int first = all.Count;
                bool uses = Uses(b, 0);
                var here = game.grid.entities.FindAll(e => e is Machine m && m.bp.id == b.id);
                foreach (int n in PairPart.Outs(b))
                    if (here.Exists(e => ((Machine)e).Core.made.ContainsKey(n))) { foreach (Machine m in here) if (m.Core.made.TryGetValue(n, out var out1)) Real(all, first, out1, b.id + (n > 0 ? "-" + n : ""), b.name, b.name + ", como sai na fábrica"); }
                    else if (!uses && PairPart.Final(b, game.orders, game.library, 0, n) is PartShape s && s.substance != Substance.Areia)
                        all.Add(new Out { bp = b, made = s, which = n, id = b.id + (n > 0 ? "-" + n : ""), pic = "sai" + PairPart.FinalKey(b, game.library) + "#" + n, say = b.name + (b.Nests ? n > 0 ? $", peça do corte {n}" : ", resto da chapa" : n > 0 ? ", sobra do corte" : "") });
                if (all.Count - first > 1) for (int i = first; i < all.Count; i++) all[i].nr = i - first + 1;
            }
            // As cabines não são desenhos do jogador, mas as peças pintadas também se juntam.
            int booths = all.Count;
            foreach (var e in game.grid.entities) if (e is Machine { bp: { IsBooth: true } } m && m.bp.id != Draft.id && m.Core.made.TryGetValue(0, out var s)) Real(all, booths, s, "pintada", "Pintada", "Sai da cabine de pintura, como na fábrica");
            return all;
        }

        /// <summary>A máquina junta uma peça que sai desta mesma, diretamente ou por outra: escolhê-la nunca mais acabava.</summary>
        bool Uses(MachineBlueprint b, int deep)
        {
            if (b == null || deep > PairPart.Deepest) return false;
            if (b.IsAssembler) return b.pair.Exists(p => p.from == PairFrom.Máquina && (p.machine == Draft.id || Uses(game.library.Find(p.machine), deep + 1)));
            return game.library.After(b) is MachineBlueprint before && (before.id == Draft.id || Uses(before, deep + 1));
        }

        void Choose(PairPart p) => Do(() => { Own()[pick - 1] = p; Draft.steps[0].depth = Mathf.Min(Draft.steps[0].depth, 1); });

        void BuildPicker()
        {
            if (!Draft.IsAssembler) pick = 0;
            picker.Clear();
            picker.style.display = pick > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            ui.EnableInClassList("picking", pick > 0);
            if (pick == 0) return;
            int at = pick - 1;
            var p = PartAt(at);
            var stock = OnShelves();
            bool empty = stock.Count == 0;
            var machines = OutOfMachines();
            var coming = Arriving(at);
            // Sem nada para mostrar passa às genéricas, mas o separador preferido não muda.
            var tab = pickTab == PickTab.Armazém && empty || pickTab == PickTab.Máquinas && machines.Count + coming.Count == 0 ? PickTab.Genéricas : pickTab;

            var top = Ui.Box("ws-pick-top");
            top.Add(Ui.Text(pick.ToString(), "ws-nr"));
            top.Add(Ui.Text("Peça " + pick, "ws-pick-name"));
            top.Add(Ui.Text(pick == 1 ? "fica parada" : "o braço põe-na", "muted"));
            var off = Ui.IconButton("x", null, () => Pick(0), 15, "ws-small");
            off.name = "ws-pick-close";
            off.tooltip = "Fechar (Esc)";
            top.Add(off);
            picker.Add(top);

            var tabsRow = Ui.Box("ws-pick-tabs");
            const string nothing = "O armazém está vazio. Escolhe uma forma genérica.";
            void Tab(string id, string icon, PickTab t, string why)
            {
                var b = Ui.IconButton(icon, t.ToString(), () => { if (why != null) game.hud.Toast(why, true); else { pickTab = t; BuildStrip(); } }, 17, "ws-pick-tab");
                b.name = id;
                b.tooltip = why;
                b.EnableInClassList("on", tab == t);
                b.EnableInClassList("dim", why != null);
                tabsRow.Add(b);
            }
            Tab("ws-pick-store", "box", PickTab.Armazém, empty ? nothing : null);
            Tab("ws-pick-generic", "curve", PickTab.Genéricas, null);
            Tab("ws-pick-machines", "arm", PickTab.Máquinas, machines.Count + coming.Count == 0 ? "Ainda não desenhaste nenhuma máquina que faça uma peça." : null);
            picker.Add(tabsRow);

            if (tab == PickTab.Máquinas)
            {
                void Show(VisualElement row, Out x)
                {
                    var mine = PairPart.From(x.bp, x.made, x.which);
                    var b = Tile(row, "ws-from-" + x.id, game.hud.Thumbs.Part(x.pic, x.made), x.bp.name, p.Same(mine),
                        $"{x.say}: {x.made.substance.ToString().ToLower()}, {Sizes(x.made)}. Podes escolhê-la mesmo sem haver nenhuma feita", () => Choose(mine));
                    if (x.nr > 0) b.Add(Ui.Text(x.nr.ToString(), "ws-tile-count"));
                }
                if (coming.Count > 0)
                {
                    var row = Family(picker, "Chegam a esta entrada", null, 4);
                    Pages(row, "chegam", coming, 4, x => Show(row, x));
                }
                if (machines.Count > 0)
                {
                    var row = Family(picker, "Saem das tuas máquinas", null, 4);
                    Pages(row, "maquinas", machines, 8, x => Show(row, x));
                }
            }
            else if (tab == PickTab.Genéricas) { if (empty) picker.Add(Ui.Text(nothing, "ws-pick-say")); Generics(at, p); }
            else
            {
                var row = Family(picker, "Nas estantes", "Quantas há", 4);
                Pages(row, "estantes", stock, 8, x =>
                {
                    bool sand = x.kind.substance == Substance.Areia;
                    var mine = PairPart.Shelf(x.kind);
                    var b = Tile(row, "ws-shelf-" + x.kind, game.hud.Thumbs.Raw(x.kind), sand ? "Areia" : OneOf(x.kind.form, x.kind.substance), p.Same(mine),
                        sand ? "A areia não se junta. Passa-a primeiro pelo forno" : $"{x.kind}, {Sizes(PartShape.Raw(x.kind))}. Há {x.count}. Escolher não gasta nenhuma",
                        () => { if (sand) game.hud.Toast("A areia não se junta. Passa-a primeiro pelo forno.", true); else Choose(mine); });
                    b.EnableInClassList("dim", sand);
                    b.Add(Ui.Text(x.count.ToString(), "ws-tile-count"));
                });
            }

            var o = game.orders.Current;
            if (o.parts != null && !p.Same(PairPart.Of(o, at)))
            {
                var back = Ui.IconButton("undo", "Voltar à do pedido: " + o.partNames[at], () => Choose(PairPart.Of(o, at)), 16, "ws-pick-back");
                back.name = "ws-pick-order";
                picker.Add(back);
            }

            var foot = Ui.Box("ws-pick-foot");
            var about = Ui.Box("ws-pick-about");
            about.Add(Ui.Text(FullName(p), "ws-pick-name"));
            var sizes = Ui.Text("", "muted");
            void Measure() => sizes.text = Sizes(PairShape(at));
            Measure();
            sync.Add(Measure);
            about.Add(sizes);
            foot.Add(about);
            var turns = PairPart.Turns(Flat(p));
            var flip = Ui.IconButton("rot", "Virar", () =>
            {
                if (turns.Length < 2) game.hud.Toast("É igual de todos os lados.", true);
                else Do(() => { var mine = Own()[at]; mine.turn = turns[(Array.IndexOf(turns, mine.turn) + 1) % turns.Length]; });
            }, 18, "ws-pick-flip");
            flip.name = "ws-pick-flip";
            flip.tooltip = turns.Length < 2 ? "É igual de todos os lados" : "Põe a peça de pé ou de lado, como pode chegar do tapete";
            flip.EnableInClassList("dim", turns.Length < 2);
            foot.Add(flip);
            picker.Add(foot);
            Arrange(picker, PickRoom);
        }

        void Generics(int at, PairPart p)
        {
            bool mine = p.from == PairFrom.Genérica;
            var forms = Family(picker, "Forma", null, 3);
            foreach (var f in PairPart.Forms)
            {
                // A forma nova mantém o material.
                var g = PairPart.Generic(f, mine ? p.material : Substance.Madeira);
                Tile(forms, "ws-generic-" + f, game.hud.Thumbs.Part("generica" + f + g.material, Sample(g)), OneOf(f, g.material), mine && p.form == f, OneOf(f, g.material), () => Choose(g));
            }
            const string first = "Escolhe primeiro uma forma";
            var stuff = Family(picker, "Material", null, 6);
            foreach (var m in Materials)
            {
                var mm = m;
                if (!mine) Dim(stuff, null, m.ToString(), first, Ball(ColourOf(m)));
                else Option(stuff, null, m.ToString(), p.material == m, () => Do(() => Own()[at].material = mm), null, Ball(ColourOf(m))).name = "ws-generic-" + m;
            }
            Locked(stuff, null, "Cobre", "Cobre", Ball(Copper));
            Locked(stuff, null, "Plástico", "Plástico, e o forno dele", Ball(PlasticWhite));

            var size = Family(picker, "Medidas", null, 3);
            void Side(string name, params int[] axes)
            {
                if (!mine) { Reading(size, name, () => $"{PairShape(at).size[axes[0]] * 100:0} cm", first); return; }
                Number(size, name, PairPart.Min * 100, PairPart.Max * 100, 1, " cm", () => PartAt(at).size[axes[0]] * 100, v => { var own = Own()[at]; foreach (int a in axes) own.size[a] = v / 100; });
            }
            if (mine && p.form == RawForm.Cilindro) { Side("Grossura", 0, 2); Side("Alto", 1); }
            else if (mine && p.form == RawForm.Varão) { Side("Comprido", 0); Side("Grossura", 1, 2); }
            else { Side("Comprido", 0); Side("Largo", 2); Side("Alto", 1); }
        }

        static readonly Dictionary<string, PartShape> samples = new Dictionary<string, PartShape>();
        /// <summary>As formas genéricas com as medidas de partida, para as imagens.</summary>
        static PartShape Sample(PairPart g)
        {
            if (!samples.TryGetValue(g.Key(), out var s)) samples[g.Key()] = s = g.Flat(null, null);
            return s;
        }

        // ---------- Os números sobre a vista 3D ----------

        void PlaceSeals()
        {
            bool on = Draft.IsAssembler && !Testing && joint != null;
            for (int i = 0; i < 2; i++)
            {
                seals[i].style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (!on) continue;
                seals[i].EnableInClassList("on", pick == i + 1);
                Vector3 half = (i == 0 ? first : joint.second).size * (0.5f * S), c = Stage + (i == 0 ? main : offcut).t.localPosition;
                // A 1 fica na ponta de baixo da peça 1 virada para quem vê; a 2 por cima da peça 2.
                var cam = game.rig.cam.transform.position - c;
                PutAt(seals[i], i == 1 ? c + Vector3.up * (half.y + 0.05f) : c + new Vector3(0.7f * half.x * Mathf.Sign(cam.x), -0.5f * half.y, half.z * Mathf.Sign(cam.z)));
            }
        }
    }
}
