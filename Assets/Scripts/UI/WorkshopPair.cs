using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using H = Factory.Hud;

namespace Factory
{
    /// <summary>
    /// Máquina de juntar: as duas peças com que se desenha e testa, e a caixa onde se escolhem.
    /// Vêm das estantes, de formas genéricas ou das máquinas já desenhadas. Escolher não gasta nada, e os materiais das duas são os que a máquina aceita. Folha em Conceitos/ux/folha-oficina.md, "Juntar: as duas peças".
    /// </summary>
    public sealed partial class Workshop
    {
        readonly Label[] seals = new Label[2];
        /// <summary>A peça que se está a escolher: 1, 2 ou 0 com a caixa fechada.</summary>
        int pick;
        enum PickTab { Armazém, Genéricas, Guardadas }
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
            return pic;
        }

        /// <summary>Abre a escolha da peça 1 ou 2; com 0 fecha-a.</summary>
        public void Pick(int n)
        {
            if (n > 0) Selected = 0;
            pick = n;
            (adding, folded, seekPage) = (false, false, -1);
            // Volta ao sítio de onde veio a peça que lá está.
            other = n > 0 && (pickTab == PickTab.Guardadas || PartAt(n - 1).from == PairFrom.Máquina);
            BuildPanels();
        }

        // ---------- A escolha ----------

        /// <summary>O que há nas estantes, por material: as que têm mais primeiro, e a areia no fim.</summary>
        List<(RawKind kind, int count)> OnShelves()
        {
            var all = new List<(RawKind kind, int count)>();
            foreach (var s in game.warehouse.shelves)
            {
                if (s.Count == 0 || s.kind.Bulk) continue;
                int i = all.FindIndex(x => x.kind == s.kind);
                if (i < 0) all.Add((s.kind, s.Count)); else all[i] = (s.kind, all[i].count + s.Count);
            }
            int Rank(RawKind k) => k.substance == Substance.Areia ? 1000 : (int)k.substance * 20 + (int)k.form;
            all.Sort((a, b) => Rank(a.kind) - Rank(b.kind));
            return all;
        }

        /// <summary>Uma peça que se pode pôr a entrar: uma forma guardada, ou a que chega mesmo à máquina na fábrica.</summary>
        sealed class Out
        {
            public MachineBlueprint bp;
            public PartShape made;
            public string id, pic;
            /// <summary>As máquinas da fábrica que a fazem, ou null numa que se guardou à mão.</summary>
            public List<MachineBlueprint> by;
            public string Name => by == null || by.Count == 1 ? bp.name : $"{bp.name} e mais {by.Count - 1}";
            /// <summary>Procura-se pelo nome de qualquer uma delas.</summary>
            public string Names => by == null ? bp.name : string.Join(" ", by.ConvertAll(b => b.name));
        }

        /// <summary>As máquinas da fábrica com o desenho aberto, ou só aquela em que se clicou.</summary>
        List<Machine> Standing => from != null && game.grid.entities.Contains(from) ? new List<Machine> { from }
            : game.grid.entities.FindAll(e => e is Machine m && m.bp.id == Draft.id).ConvertAll(e => (Machine)e);

        const string Comes = "Chega aqui";
        /// <summary>As peças que chegam mesmo a esta máquina, na fábrica. input é a entrada: 0 ou, numa de juntar, 1.</summary>
        List<Out> Arriving(int input)
        {
            var all = new List<Out>();
            foreach (var m in Standing) if (m.Core.came[input] is PartShape s) Real(all, s, "chega-" + input, Comes);
            return all;
        }

        /// <summary>Para os ensaios: a peça que a Oficina mostra a entrar, e as que dá a escolher.</summary>
        internal PartShape Entering(int i) => Draft.IsAssembler ? i == 0 ? first : second : TestPiece();
        internal PartShape Leaving => ShapeAt(Draft.steps.Count - 1);
        internal List<(string name, PartShape made)> Offered => SavedForms().ConvertAll(x => (x.bp.name, x.made));

        /// <summary>Junta uma peça da fábrica à lista, se ainda não estiver lá uma igual.</summary>
        static void Real(List<Out> all, PartShape s, string id, string name)
        {
            if (s.substance == Substance.Areia) return;
            if (all.Exists(x => RealPiece.Alike(x.made, s))) return;
            var b = RealPiece.Of(s, name);
            int more = all.FindAll(x => x.id == id || x.id.StartsWith(id + "-outra")).Count;
            all.Add(new Out { bp = b, made = s, id = id + (more > 0 ? "-outra" + more : ""), pic = "sai" + b.id + "#0" });
        }

        /// <summary>Ao abrir uma máquina que já está na fábrica, desenha-se com a peça que lá chega e não com a que se imaginou.</summary>
        void UseArriving()
        {
            if (Draft.IsAssembler)
            {
                if (Arriving(0).Count + Arriving(1).Count > 0) pickTab = PickTab.Guardadas;
                if (Draft.pair.Count != 2) return;
                for (int i = 0; i < 2; i++)
                {
                    // A que se escolheu de uma máquina e já não é a que ela faz: o jogador é que decide se a troca.
                    if (Moved(Draft.pair[i])) continue;
                    var real = Arriving(i);
                    if (real.Count == 0 || real.Exists(x => RealPiece.Alike(x.made, PairPart.Turned(Flat(Draft.pair[i]) ?? x.made, Draft.pair[i].turn)) && Flat(Draft.pair[i]) != null)) continue;
                    var first = real.Find(x => x.made.substance == Draft.pair[i].material);
                    if (first != null) Draft.pair[i] = PairPart.From(first.bp, first.made);
                }
                return;
            }
            if (Draft.IsFurnace || Draft.IsPlastic || Moved(afterFrom)) return;
            var came = Arriving(0);
            if (came.Count == 0 || came.Exists(x => RealPiece.Alike(x.made, TestPiece()))) return;
            (afterFrom, afterOut, material) = (came[0].bp, 0, came[0].made.substance);
        }

        /// <summary>A peça final de cada máquina que está na fábrica, menos a que se tem aberta. Ver MadeShapes.</summary>
        List<Out> MadeForms() => MadeShapes.List(game, Draft.id).ConvertAll(x =>
        {
            var b = RealPiece.Of(x.shape, x.by[0].name, x.by[0].id);
            return new Out { bp = b, made = x.shape, id = FromMachine + x.by[0].id, pic = "sai" + b.id + "#0", by = x.by };
        });
        const string FromMachine = "maq-";

        /// <summary>As formas que o jogador guardou à mão, da mais nova para a mais velha.</summary>
        List<Out> SavedForms() => game.shapes.List().ConvertAll(x =>
        {
            var b = RealPiece.Of(x.shape, x.name);
            return new Out { bp = b, made = x.shape, id = x.name, pic = "sai" + b.id + "#0" };
        });

        // ---------- A máquina de origem mudou ----------

        bool Moved(MachineBlueprint chosen) => MadeShapes.Moved(game, chosen, out _, out _);
        bool Moved(PairPart p) => p.from == PairFrom.Máquina && Moved(game.library.Find(p.machine));

        /// <summary>Os avisos que se fecharam com Manter. Voltam se a máquina de origem mudar outra vez.</summary>
        readonly HashSet<string> settled = new HashSet<string>();
        VisualElement moved;

        /// <summary>As peças que entram e que a máquina de onde vieram já não faz iguais.</summary>
        List<(MachineBlueprint by, string key)> MovedNow()
        {
            var all = new List<(MachineBlueprint, string)>();
            void Look(MachineBlueprint chosen)
            {
                if (!MadeShapes.Moved(game, chosen, out var by, out var now) || by.id == Draft.id) return;
                string key = Draft.id + "|" + by.id + "|" + ShapeText.Of(now);
                if (!settled.Contains(key) && !all.Exists(x => x.Item2 == key)) all.Add((by, key));
            }
            if (Draft.IsAssembler) { if (Draft.pair.Count == 2) foreach (var p in Draft.pair) { if (p.from == PairFrom.Máquina) Look(game.library.Find(p.machine)); } }
            else if (Draft.Shapes) Look(afterFrom);
            return all;
        }

        /// <summary>Em cima, ao meio: a máquina de onde veio a peça mudou, com Atualizar e Manter. Nada muda sozinho.</summary>
        void ShowMoved()
        {
            if (moved == null)
            {
                ui.Add(moved = Pane("ws-moved", H.Panel, D(10)));
                (moved.style.height, moved.style.flexDirection, moved.style.alignItems, moved.style.paddingLeft, moved.style.paddingRight) = (D(102), FlexDirection.Row, Align.Center, D(24), D(14));
                H.Place(moved, null, Side);
                moved.style.left = Length.Percent(50);
                moved.style.translate = new Translate(Length.Percent(-50), 0);
                H.Border(moved, D(3), H.Gold);
            }
            moved.Clear();
            var all = Testing || asking ? new List<(MachineBlueprint by, string key)>() : MovedNow();
            moved.style.display = all.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (all.Count == 0) return;
            var says = H.Say(all.Count == 1 ? $"A peça de «{all[0].by.name}» mudou." : $"As peças de «{all[0].by.name}» e «{all[1].by.name}» mudaram.", D(34));
            says.style.marginRight = D(24);
            moved.Add(says);
            var yes = Btn("ws-moved-yes", "redo", "Atualizar", UseMoved, D(70), D(22), D(34), D(30));
            (yes.back, yes.over, yes.ink) = (H.Gold, H.GoldOver, H.Panel);
            yes.tooltip = "Passa a entrar a peça que a máquina faz agora";
            moved.Add(yes.Paint());
            var no = Btn("ws-moved-no", null, "Manter", () => { foreach (var x in all) settled.Add(x.key); ShowMoved(); }, D(70), D(22), D(34));
            (no.style.marginLeft, no.tooltip) = (D(12), "Continua com a peça que escolheste");
            moved.Add(no);
        }

        void UseMoved() => Do(() =>
        {
            if (!Draft.IsAssembler)
            {
                if (MadeShapes.Moved(game, afterFrom, out var by, out var now)) (afterFrom, afterOut, material) = (RealPiece.Of(now, by.name, by.id), 0, now.substance);
                return;
            }
            for (int i = 0; i < Draft.pair.Count; i++)
            {
                var p = Draft.pair[i];
                if (p.from != PairFrom.Máquina || !MadeShapes.Moved(game, game.library.Find(p.machine), out var by, out var now)) continue;
                Draft.pair[i] = PairPart.From(RealPiece.Of(now, by.name, by.id), now);
                Draft.pair[i].turn = p.turn;
            }
            Draft.steps[0].depth = Mathf.Min(Draft.steps[0].depth, 1);
        });

        void Choose(PairPart p) => Do(() => { Own()[pick - 1] = p; Draft.steps[0].depth = Mathf.Min(Draft.steps[0].depth, 1); });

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
