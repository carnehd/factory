using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// As máquinas que se podem pôr na fábrica: a fila com as favoritas, por cima da barra, e a página com todas.
    /// O aspeto e os nomes são os do desenho "Máquinas" do documento "Factory: páginas e funcionalidades".
    /// </summary>
    public sealed partial class Hud
    {
        // ---------- O que há ----------

        static readonly string[] GroupNames = { "As minhas", "Pintura", "Vidro", "Controlo", "Apoio" };
        static readonly string[] GroupIcons = { "arm", "drop", "cup", "check", "wrench" };
        static readonly (Substance of, Color dot)[] Stuffs =
        {
            (Substance.Madeira, new Color32(0xD6, 0xA2, 0x6A, 255)), (Substance.Ferro, new Color32(0xA4, 0xAB, 0xB3, 255)),
            (Substance.Alumínio, new Color32(0xE6, 0xEB, 0xF0, 255)), (Substance.Vidro, new Color32(0xC8, 0xF1, 0xF5, 255)),
            (Substance.Cobre, new Color32(0xE0, 0x8C, 0x5C, 255)), (Substance.Plástico, new Color32(0x5B, 0x92, 0xE6, 255))
        };

        /// <summary>Uma máquina da lista: uma do jogador ou uma das que já vêm com o jogo.</summary>
        sealed class Listed
        {
            /// <summary>id é o que se guarda nas favoritas, e tag o nome do botão.</summary>
            public string id, tag, name, price, say;
            public int group;
            public Func<VisualElement> pic;
            public Action take;
            /// <summary>Quantas há na fábrica, ou null se não se contam, como os tubos.</summary>
            public Func<int> there;
            public MachineBlueprint bp;
            public List<Substance> of = new List<Substance>();
            public bool Tube => there == null;
        }

        int Count(Predicate<Entity> which) => game.grid.entities.FindAll(which).Count;

        /// <param name="begin">Quem ainda não tem favoritas fica com as primeiras.</param>
        List<Listed> AllMachines(bool begin = true)
        {
            var all = new List<Listed>();
            for (int i = 0; i < game.library.items.Count; i++)
            {
                var bp = game.library.items[i];
                var made = PairPart.Final(bp, game.orders, game.library);
                var cells = Factory.Machine.Footprint(Vector2Int.zero, 0, bp);
                var m = new Listed
                {
                    id = bp.id, tag = "machine-" + i, name = bp.name, price = Ui.Euro(bp.Cost), bp = bp, there = () => Count(e => e is Machine x && x.bp.id == bp.id),
                    // A imagem é a da peça que ela faz. Sem peça, é a da própria máquina.
                    pic = () => MadeBy(bp, made),
                    take = () => game.build.SetMode(BuildMode.Machine, bp)
                };
                foreach (var (of, _) in Stuffs) if (made != null ? made.Has(of) : bp.rawOf == of) m.of.Add(of);
                m.say = (m.of.Count == 0 ? "" : "De " + string.Join(" e ", m.of.ConvertAll(s => s.ToString().ToLower())) + ". ") + Takes(cells.Max(c => c.x) - cells.Min(c => c.x) + 1, cells.Max(c => c.y) - cells.Min(c => c.y) + 1);
                all.Add(m);
            }
            void Add(int group, string id, string name, int price, string say, Func<VisualElement> pic, Func<int> there, Action take, string priced = null) =>
                all.Add(new Listed { group = group, id = id, tag = id, name = name, price = priced ?? (price == 0 ? "Grátis" : Ui.Euro(price)), say = say, pic = pic, there = there, take = take });
            var build = game.build;
            var paint = NewBooth;
            int ink = paint.steps[0].color;
            Add(1, "machine-booth", "Cabine de pintura", paint.Cost, "Pinta qualquer peça por inteiro. " + Takes(2, 2), () => thumbs.Machine(paint), () => Count(e => e is Machine { bp: { IsBooth: true } }), () => build.SetMode(BuildMode.Machine, paint));
            Add(1, "machine-pump", "Bomba de tinta", Balance.PumpPrice, "Empurra uma cor pelo tubo até à cabine. " + Takes(1, 1), thumbs.Pump, () => Count(e => e is Pump), () => build.StartPump(ink));
            Add(1, "machine-mixer", "Misturadora", Vat.Price(VatKind.Misturadora), "Junta 2 ou 3 cores nas partes que escolheres. " + Takes(2, 1), () => thumbs.Vat(VatKind.Misturadora), () => Count(e => e is Vat { kind: VatKind.Misturadora }), () => build.StartVat(VatKind.Misturadora));
            Add(1, "machine-tank", "Depósito", Vat.Price(VatKind.Depósito), $"Enche-se com {Balance.TankLitres} litros de uma cor, e dá-a às cabines. " + Takes(1, 1), () => thumbs.Vat(VatKind.Depósito), () => Count(e => e is Vat { kind: VatKind.Depósito }), () => build.StartVat(VatKind.Depósito));
            foreach (var kind in new[] { TubeKind.Plástico, TubeKind.Aço })
                Add(1, "tube-" + (int)kind, "Tubo de " + Tubes.NameOf(kind), 0, $"Leva a tinta pelo teto. Chega a {Balance.TubeReach[(int)kind]} células.", () => thumbs.Tube(kind), null, () => build.StartTube(TubeTool.Pôr, kind), Ui.Euro(Tubes.Price(kind)) + " por célula");
            Add(1, "machine-valve", "Válvula", Balance.ValvePrice, "Fecha um tubo de tinta, ou troca a cor que passa num ramal.", thumbs.Valve, () => game.tubes.Valves, () => build.StartTube(TubeTool.Válvula, build.TubeKind));
            Add(1, "machine-dryer", "Túnel secagem", GlassPlant.Price(PlantKind.Secar), $"Seca a tinta em 2 segundos. Ao ar leva {Balance.DrySeconds:0}. " + Takes(2, 1), () => thumbs.Plant(PlantKind.Secar), () => Count(e => e is GlassPlant { kind: PlantKind.Secar }), () => build.StartPlant(PlantKind.Secar));
            Add(2, "machine-cooler", "Arrefecer vidro", GlassPlant.Price(PlantKind.Arrefecer), "O vidro que sai do forno arrefece em 4 segundos. " + Takes(2, 1), () => thumbs.Plant(PlantKind.Arrefecer), () => Count(e => e is GlassPlant { kind: PlantKind.Arrefecer }), () => build.StartPlant(PlantKind.Arrefecer));
            Add(2, "machine-crusher", "Reciclar vidro", GlassPlant.Price(PlantKind.Reciclar), "Mói peças de vidro e devolve metade da areia. " + Takes(2, 1), () => thumbs.Plant(PlantKind.Reciclar), () => Count(e => e is GlassPlant { kind: PlantKind.Reciclar }), () => build.StartPlant(PlantKind.Reciclar));
            foreach (var m in all) if (m.group == 2) m.of.Add(Substance.Vidro);
            Add(3, "machine-inspector", "Inspeção", Balance.InspectorPrice, "Mostra cada peça que passa e pode pará-la. " + Takes(1, 1), thumbs.Inspector, () => Count(e => e is Inspector), () => build.SetMode(BuildMode.Inspector));
            Add(3, "machine-checker", "Controlo", game.CheckerPrice, "Separa as peças: vender, armazém ou lixo. " + Takes(3, 2), thumbs.Checker, () => Count(e => e is Checker), () => build.SetMode(BuildMode.Checker));
            Add(3, "machine-sorter", "Separador", Balance.SorterPrice, "Manda cada peça para a esquerda, em frente ou para a direita, com as tuas regras. " + Takes(2, 1), thumbs.Sorter, () => Count(e => e is Sorter), () => build.SetMode(BuildMode.Sorter));
            void Signal(string id, SenseKind k, string say) => Add(3, id, k == SenseKind.Leitor ? "Leitor" : Sense.Names[(int)k], Sense.Price(k), say + " " + Takes(1, 1), () => thumbs.Sense(k), () => Count(e => e is SenseBox x && x.sense.kind == k), () => build.StartSense(k));
            Signal("machine-reader", SenseKind.Leitor, "Lê cada pedido e diz à fábrica que peças, que material e quantas faltam.");
            Signal("machine-beacon", SenseKind.Semáforo, "Verde, amarelo ou vermelho, conforme os sinais que escolheres. O farol acende no vermelho.");
            Signal("machine-button", SenseKind.Botão, "Liga ou desliga à mão o que estiver à espera dele.");
            Add(4, "machine-turner", "Mesa giratória", Balance.TurnerPrice, "Roda as peças deitadas, sem braço. " + Takes(1, 1), () => thumbs.Turner(build.TurnBy), () => Count(e => e is Turner), () => build.SetMode(BuildMode.Turner));
            Add(4, "machine-rack", "Pulmão", 0, "Guarda peças quando a linha para. O tamanho escolhe-se ao pôr.", thumbs.Buffer, () => Count(e => e is BufferRack), () => build.StartRack(build.RackInHand), "Desde " + Ui.Euro(BufferRack.Price(new RackSize(100, 100, 150))));
            Add(4, "machine-bin", "Lixo", Balance.BinPrice, "As peças que entram desaparecem. Nunca enche. " + Takes(1, 1), thumbs.Bin, () => Count(e => e is Bin), () => build.SetMode(BuildMode.Bin));
            Add(4, "machine-packing", "Embalagem", Gear.Price(GearKind.EmbalarGrande), "Arruma as peças em caixas do tamanho que escolheres e junta-as numa palete, que a empilhadora leva para vender. Não pode ter um andar por cima. " + Takes(3, 2), () => thumbs.Gear(GearKind.EmbalarGrande), () => Count(e => e is Packing), () => build.StartGear(GearKind.EmbalarGrande));
            Add(4, "machine-skip", "Sucata", Gear.Price(GearKind.Sucata), "Recebe sobras e peças erradas e vende-as. Cheio, a empilhadora leva-o e ele volta vazio. " + Takes(1, 1), () => thumbs.Gear(GearKind.Sucata), () => Count(e => e is Skip), () => build.StartGear(GearKind.Sucata));
            Add(4, "machine-offcuts", "Sobras", Gear.Price(GearKind.Sobras), "Guarda 12 sobras do mesmo material e devolve-as à linha quando mandares. " + Takes(2, 1), () => thumbs.Gear(GearKind.Sobras), () => Count(e => e is OffcutRack), () => build.StartGear(GearKind.Sobras));
            Add(4, "machine-feeder", "Fonte de material", 0, "Para testes: larga peças para um tapete. Escolhes o material, a forma e quantas por minuto. " + Takes(1, 1), thumbs.Feeder, () => Count(e => e is Feeder), () => build.SetMode(BuildMode.Feeder));
            if (begin && game.favourites.Unset)
                // Quem ainda não escolheu começa com as que mais usa na fábrica e, a seguir, as primeiras da lista.
                game.favourites.Begin(all.Where(m => m.bp != null).OrderByDescending(m => m.there()).Take(6).Select(m => m.id));
            return all;
        }

        static string Takes(int a, int b) => a * b == 1 ? "Ocupa 1 célula." : $"Ocupa {a} × {b} células.";

        /// <summary>Sem acentos nem maiúsculas, para procurar.</summary>
        static string Plain(string s)
        {
            var t = new StringBuilder();
            foreach (char c in s.ToLowerInvariant().Normalize(NormalizationForm.FormD)) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) t.Append(c);
            return t.ToString();
        }

        // ---------- Peças do desenho ----------

        /// <summary>O tamanho dos menus novos: 1 é o do desenho.</summary>
        internal const float Size = 0.5f;
        // O desenho está feito num ecrã de 1920 por 1080, e o jogo mede-se em 1600 por 900.
        internal static float D(float drawn) => drawn * Size * 5 / 6;
        /// <summary>Uma letra do desenho: encolhe com o resto, até onde ainda se lê.</summary>
        internal static float F(float drawn) => Mathf.Max(Least, D(drawn));
        /// <summary>Nenhuma letra é mais pequena do que as da barra de baixo.</summary>
        internal const float Least = 16;
        internal static readonly Color Panel = new Color32(0x1B, 0x1E, 0x23, 255), Inset = new Color32(0x2F, 0x34, 0x3B, 255), Slab = new Color32(0x3A, 0x40, 0x48, 255), SlabOver = new Color32(0x4B, 0x52, 0x5B, 255),
            Words = new Color32(0xF6, 0xF2, 0xE9, 255), Faint = new Color32(0xA9, 0xAD, 0xB3, 255), Gold = new Color32(0xFF, 0xC4, 0x20, 255), GoldOver = new Color32(0xFF, 0xD3, 0x54, 255),
            Stop = new Color32(0xE8, 0x49, 0x2B, 255), Dark = new Color32(0x16, 0x18, 0x1C, 255), Edge = new Color32(0x4A, 0x4E, 0x54, 255), EdgeOver = new Color32(0x8B, 0x90, 0x97, 255), Shade = new Color32(0x33, 0x37, 0x3D, 255);
        internal static readonly Color Glassy = new Color(Panel.r, Panel.g, Panel.b, 0.94f);

        internal static void Round(VisualElement e, float r) => e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
        internal static void Border(VisualElement e, float w, Color c)
        {
            e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = w;
            e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = c;
        }

        /// <summary>Um botão do desenho. Desligado, fica apagado e não faz nada.</summary>
        static VisualElement Tap(string name, Action click, Color back, Color over, float radius, bool works = true)
        {
            var b = new VisualElement { name = name, pickingMode = PickingMode.Position };
            b.style.backgroundColor = back;
            b.style.flexDirection = FlexDirection.Row;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            b.style.flexShrink = 0;
            b.style.color = Words;
            Round(b, radius);
            if (!works) { b.style.opacity = 0.35f; return b; }
            b.RegisterCallback<PointerEnterEvent>(_ => b.style.backgroundColor = over);
            b.RegisterCallback<PointerLeaveEvent>(_ => b.style.backgroundColor = back);
            // Um clique num botão de dentro, como a estrela, não conta para o de fora.
            b.RegisterCallback<ClickEvent>(e => { e.StopPropagation(); click(); });
            return b;
        }

        /// <summary>Um botão que se escolhe: claro quando está escolhido.</summary>
        static VisualElement Choice(string name, bool on, Action click, Color back, Color over, float tall, float side, float radius)
        {
            var b = Tap(name, click, on ? Words : back, on ? Words : over, radius);
            b.style.height = tall;
            b.style.paddingLeft = b.style.paddingRight = side;
            b.style.color = on ? Panel : Words;
            if (on) b.AddToClassList("on");
            return b;
        }

        internal static Label Say(string text, float size, Color? color = null)
        {
            var l = Ui.Text(text);
            l.style.fontSize = size > 0 ? Mathf.Max(Least, size) : size;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            if (color != null) l.style.color = color.Value;
            return l;
        }

        internal static Label Cut(Label l)
        {
            l.style.overflow = Overflow.Hidden;
            l.style.textOverflow = TextOverflow.Ellipsis;
            return l;
        }

        internal static Icon Mark(string icon, float size, float after = 0)
        {
            var i = new Icon(icon, size);
            i.style.marginRight = after;
            return i;
        }

        internal static VisualElement Place(VisualElement e, float? left = null, float? top = null, float? right = null, float? bottom = null, float? width = null, float? height = null)
        {
            e.style.position = Position.Absolute;
            if (left != null) e.style.left = left.Value;
            if (top != null) e.style.top = top.Value;
            if (right != null) e.style.right = right.Value;
            if (bottom != null) e.style.bottom = bottom.Value;
            if (width != null) e.style.width = width.Value;
            if (height != null) e.style.height = height.Value;
            return e;
        }

        static VisualElement Line(params VisualElement[] all)
        {
            var r = Ui.Box("row");
            foreach (var e in all) r.Add(e);
            return r;
        }

        /// <summary>Todos, Madeira, Ferro, Alumínio e Vidro.</summary>
        static void StuffChoices(VisualElement to, string name, Substance? now, Action<Substance?> pick, float tall, float side, float text)
        {
            void Add(string label, string id, Substance? s, Color? dot)
            {
                var b = Choice(name + id, now == s, () => pick(s), Slab, SlabOver, tall, side, D(10));
                if (dot != null)
                {
                    var d = Ui.Box();
                    d.style.width = d.style.height = D(21);
                    Round(d, D(11));
                    d.style.backgroundColor = dot.Value;
                    d.style.marginRight = D(11);
                    b.Add(d);
                }
                b.Add(Say(label, text));
                if (to.childCount > 0) b.style.marginLeft = D(8);
                to.Add(b);
            }
            Add("Todos", "all", null, null);
            foreach (var (of, dot) in Stuffs) Add(of.ToString(), of.ToString(), of, dot);
        }

        /// <summary>A imagem de uma máquina, sobre o cinzento do desenho.</summary>
        /// <param name="near">De perto, a encher o cartão.</param>
        VisualElement Photo(Listed m, float tall, bool near = false)
        {
            var back = Ui.Box();
            back.style.height = tall;
            back.style.backgroundColor = Shade;
            back.style.flexShrink = 0;
            var pic = near ? thumbs.Near(m.pic) : m.pic();
            pic.AddToClassList("piece-pic");
            pic.style.bottom = 0;
            if (near) Fill(pic);
            back.Add(pic);
            return back;
        }

        static VisualElement Arrow(string name, bool back, bool works, Action click, float wide, float tall, float icon, Color colour, Color over)
        {
            var b = Tap(name, click, colour, over, D(12), works);
            (b.style.width, b.style.height) = (wide, tall);
            b.Add(new Icon(back ? "left" : "right", icon));
            return b;
        }

        // ---------- A fila ----------

        /// <summary>0 são as favoritas, e o resto as categorias do jogo.</summary>
        int fileGroup, filePage, fileFits = 6;
        Substance? fileStuff;
        VisualElement veil;
        /// <summary>De onde saiu o que se tem na mão: ao largar com Esc volta-se lá.</summary>
        enum Origin { None, File, Page }
        Origin origin;

        List<Listed> InFile(List<Listed> all) => fileGroup > 0 ? all.FindAll(m => m.group == fileGroup)
            : all.Where(m => game.favourites.Has(m.id) && (fileStuff == null || m.of.Contains(fileStuff.Value))).OrderBy(m => m.group).ThenBy(m => game.favourites.At(m.id)).ToList();

        /// <summary>Pega numa máquina da lista e fecha a fila ou a página, para se ver o chão.</summary>
        void Take(Listed m, Origin from) => Take(m.take, from);
        void Take(Action pick, Origin from)
        {
            CloseStrip();
            pick();
            if (GroupInHand == Strip.Machines) origin = from;
        }

        /// <summary>Tecla Esc com alguma coisa na mão: larga-a e volta ao sítio onde se pegou nela.</summary>
        public void LetGo()
        {
            var back = GroupInHand == Strip.Machines ? origin : Origin.None;
            game.build.SetMode(BuildMode.Select);
            if (back == Origin.Page) Open(Window.Add);
            else if (back == Origin.File) OpenStrip(Strip.Machines, true);
        }

        /// <summary>O nome do que se tem na mão para pôr no chão, ou null.</summary>
        string InHand
        {
            get
            {
                var b = game.build;
                return b.Mode switch
                {
                    BuildMode.Machine => b.Placing.name, BuildMode.Pump => "Bomba de tinta", BuildMode.Turner => "Mesa giratória", BuildMode.Inspector => "Inspeção", BuildMode.Feeder => "Fonte de material", BuildMode.Sense when !Sense.OnBelt(b.SenseInHand) => Sense.Names[(int)b.SenseInHand], BuildMode.Checker => "Controlo", BuildMode.Sorter => "Separador", BuildMode.Rack => "Pulmão", BuildMode.Bin => "Lixo", BuildMode.Gear => Gear.Names[(int)b.GearInHand],
                    BuildMode.Vat => b.VatInHand.ToString(), BuildMode.Plant => b.PlantInHand == PlantKind.Secar ? "Túnel de secagem" : b.PlantInHand == PlantKind.Arrefecer ? "Arrefecer vidro" : "Reciclar vidro",
                    BuildMode.Tube when b.Tubing == TubeTool.Válvula => "Válvula", BuildMode.Tube when b.Tubing == TubeTool.Pôr => "Tubo de " + Tubes.NameOf(b.TubeKind), _ => null
                };
            }
        }

        /// <summary>A largura que sobra para a fila, entre o que está aberto aos lados.</summary>
        float FileWide => bottomBox.layout.width - (DrawerOpen ? DrawerWide + 12 : AboutOpen || BulkOpen ? 312 : 0);
        static int FileRoom(float wide) => Mathf.Clamp(Mathf.FloorToInt((wide + D(14)) / D(235)) - 2, 1, 12);

        /// <summary>A fila não tem painel por trás: só os cartões e os filtros por cima deles.</summary>
        void DressFile(bool on)
        {
            var s = stripBox.style;
            if (on)
            {
                s.backgroundColor = Color.clear;
                Border(stripBox, 0, Color.clear);
                s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
                s.flexDirection = FlexDirection.Column;
                s.alignItems = Align.Stretch;
                s.maxWidth = StyleKeyword.None;
                stripBox.pickingMode = PickingMode.Ignore;
                Ui.Narrow(stripBox);
                return;
            }
            var no = StyleKeyword.Null;
            s.backgroundColor = no;
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = no;
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = no;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = no;
            (s.flexDirection, s.alignItems, s.maxWidth, s.width, s.unityFontDefinition) = (no, no, no, no, no);
            stripBox.pickingMode = PickingMode.Position;
        }

        void MachinesFile()
        {
            float wide = FileWide;
            if (!(wide > 100)) wide = 1560;
            stripBox.style.width = wide;
            fileFits = FileRoom(wide);
            bool tight = wide < D(1344);

            // ---------- Material, só nas favoritas ----------
            var stuff = Ui.Box("row");
            stuff.style.justifyContent = Justify.Center;
            stuff.style.height = D(76);
            stuff.style.marginBottom = D(18);
            if (fileGroup == 0)
            {
                var box = Ui.Box("row");
                box.pickingMode = PickingMode.Position;
                box.style.backgroundColor = Glassy;
                box.style.paddingLeft = D(tight ? 9 : 22);
                box.style.paddingRight = D(9);
                Round(box, D(12));
                if (!tight)
                {
                    var word = Say("Material", D(29), Faint);
                    word.style.marginRight = D(16);
                    box.Add(word);
                }
                var chips = Ui.Box("row");
                StuffChoices(chips, "file-stuff-", fileStuff, s => { (fileStuff, filePage) = (s, 0); RefreshStrip(); }, D(58), D(19), D(31));
                box.Add(chips);
                stuff.Add(box);
            }
            stripBox.Add(stuff);

            // ---------- Favoritas e categorias ----------
            var all = AllMachines();
            var shown = InFile(all);
            int last = Mathf.Max(0, Mathf.CeilToInt(shown.Count / (float)fileFits) - 1);
            filePage = Mathf.Clamp(filePage, 0, last);
            var tabs = Ui.Box("row");
            tabs.style.height = D(84);
            tabs.style.marginBottom = D(22);
            // As setas ficam ao pé dos cartões, e não na ponta do ecrã.
            (tabs.style.width, tabs.style.maxWidth, tabs.style.alignSelf) = (Length.Percent(100), D(235) * (Mathf.Clamp(shown.Count, 6, fileFits) + 2) - D(14), Align.Center);
            var before = Ui.Box();
            before.style.flexGrow = before.style.flexShrink = 1;
            before.style.flexBasis = 0;
            tabs.Add(before);
            for (int i = 0; i < GroupNames.Length; i++)
            {
                int g = i;
                var b = Choice("file-group-" + i, fileGroup == i, () => { (fileGroup, filePage) = (g, 0); RefreshStrip(); }, Glassy, Inset, D(84), D(tight ? 18 : 32), D(12));
                bool named = !tight || fileGroup == i;
                b.Add(Mark(i == 0 ? "star" : GroupIcons[i], D(i == 0 ? 38 : 40), named ? D(17) : 0));
                if (named) b.Add(Say(i == 0 ? "Favoritas" : GroupNames[i], D(43)));
                else b.tooltip = i == 0 ? "Favoritas" : GroupNames[i];
                if (i > 0) b.style.marginLeft = D(15);
                tabs.Add(b);
            }
            var turn = Ui.Box("row");
            turn.style.flexGrow = 1;
            turn.style.flexBasis = 0;
            turn.style.justifyContent = Justify.FlexEnd;
            if (last > 0)
            {
                turn.style.minWidth = D(222);
                turn.Add(Arrow("file-before", true, filePage > 0, () => { filePage--; RefreshStrip(); }, D(107), D(84), D(44), Panel, Inset));
                var next = Arrow("file-next", false, filePage < last, () => { filePage++; RefreshStrip(); }, D(107), D(84), D(44), Panel, Inset);
                next.style.marginLeft = D(8);
                turn.Add(next);
            }
            tabs.Add(turn);
            stripBox.Add(tabs);

            // ---------- Os cartões ----------
            var row = Ui.Box("row");
            row.name = "file-cards";
            row.style.justifyContent = Justify.Center;
            VisualElement Card(string name, Action click, Color back, Color over, Color edge)
            {
                var c = Tap(name, click, back, over, D(15));
                (c.style.width, c.style.height, c.style.flexDirection, c.style.alignItems, c.style.justifyContent, c.style.overflow) = (D(221), D(275), FlexDirection.Column, Align.Stretch, Justify.FlexStart, Overflow.Hidden);
                Border(c, D(3), edge);
                if (row.childCount > 0) c.style.marginLeft = D(14);
                row.Add(c);
                return c;
            }
            void Big(VisualElement c, string icon, float size, string text)
            {
                var hold = Ui.Box();
                hold.style.height = D(174);
                hold.style.alignItems = Align.Center;
                hold.style.justifyContent = Justify.Center;
                hold.Add(new Icon(icon, size));
                c.Add(hold);
                var l = Say(text, D(29));
                l.style.unityTextAlign = TextAnchor.UpperCenter;
                l.style.marginTop = D(24);
                c.Add(l);
            }
            var create = Card("open-workshop", () => game.OpenWorkshop(null), new Color(58 / 255f, 48 / 255f, 24 / 255f, 0.92f), new Color32(0x4A, 0x3C, 0x18, 255), Color.clear);
            create.style.color = Gold;
            // Sem rebordo nem corte: o tracejado fica por cima do sítio dele.
            create.style.overflow = Overflow.Visible;
            Border(create, 0, Color.clear);
            Dashed(create, Gold, D(3), D(15));
            Big(create, "plus", D(92), "Criar máquina");
            if (shown.Count == 0)
            {
                var none = Ui.Box("panel");
                none.name = "file-none";
                none.style.position = Position.Relative;
                none.pickingMode = PickingMode.Position;
                (none.style.width, none.style.height, none.style.marginLeft, none.style.alignItems, none.style.justifyContent) = (Mathf.Min(D(1396), wide - D(470)), D(275), D(14), Align.Center, Justify.Center);
                none.style.backgroundColor = Glassy;
                Border(none, 0, Color.clear);
                Round(none, D(15));
                none.Add(Say(fileStuff is Substance s ? "Nenhuma favorita de " + s.ToString().ToLower() : "Ainda não tens favoritas", D(36), Words));
                var how = Say("Abre Ver todas e liga a estrela nas que mais usas.", D(29), Faint);
                how.style.marginTop = D(14);
                none.Add(how);
                row.Add(none);
            }
            // A última página fica cheia, com as que já se viram na anterior.
            int from = last > 0 && filePage == last ? shown.Count - fileFits : filePage * fileFits;
            for (int i = from; i < Mathf.Min(from + fileFits, shown.Count); i++)
            {
                var m = shown[i];
                var c = Card(m.tag, () => Take(m, Origin.File), Dark, Dark, Edge);
                c.RegisterCallback<PointerEnterEvent>(_ => Border(c, D(3), EdgeOver));
                c.RegisterCallback<PointerLeaveEvent>(_ => Border(c, D(3), Edge));
                c.tooltip = Costs(m.name, m.price);
                c.Add(Photo(m, D(207), true));
                var name = Cut(Say(m.name, D(29)));
                name.AddToClassList("file-name");
                name.style.unityTextAlign = TextAnchor.UpperCenter;
                name.style.marginTop = D(11);
                name.style.paddingLeft = name.style.paddingRight = D(8);
                c.Add(name);
            }
            var every = Card("add-machine", () => Open(Window.Add), new Color(Panel.r, Panel.g, Panel.b, 0.96f), Inset, Edge);
            Big(every, "grid", D(88), "Ver todas");
            // A roda do rato passa às seguintes.
            row.RegisterCallback<WheelEvent>(e =>
            {
                int to = Mathf.Clamp(filePage + (e.delta.y + e.delta.x > 0 ? 1 : -1), 0, last);
                e.StopPropagation();
                if (to != filePage) { filePage = to; RefreshStrip(); }
            }, TrickleDown.TrickleDown);
            stripBox.Add(row);
        }

        /// <summary>Um rebordo tracejado, que a interface não sabe fazer.</summary>
        internal static void Dashed(VisualElement e, Color colour, float wide, float radius) => e.generateVisualContent += c =>
        {
            var g = c.painter2D;
            var r = new Rect(wide / 2, wide / 2, e.layout.width - wide, e.layout.height - wide);
            (g.strokeColor, g.lineWidth) = (colour, wide);
            float dash = wide * 3.2f, gap = wide * 2.4f, k = radius - wide / 2;
            void Side(Vector2 a, Vector2 b)
            {
                float all = (b - a).magnitude;
                int n = Mathf.Max(1, Mathf.RoundToInt((all + gap) / (dash + gap)));
                float step = (all + gap) / n;
                var way = (b - a).normalized;
                for (int i = 0; i < n; i++) { g.BeginPath(); g.MoveTo(a + way * (i * step)); g.LineTo(a + way * (i * step + step - gap)); g.Stroke(); }
            }
            Side(new Vector2(r.xMin + k, r.yMin), new Vector2(r.xMax - k, r.yMin));
            Side(new Vector2(r.xMax, r.yMin + k), new Vector2(r.xMax, r.yMax - k));
            Side(new Vector2(r.xMax - k, r.yMax), new Vector2(r.xMin + k, r.yMax));
            Side(new Vector2(r.xMin, r.yMax - k), new Vector2(r.xMin, r.yMin + k));
            foreach (var (at, a) in new[] { (new Vector2(r.xMin + k, r.yMin + k), 180f), (new Vector2(r.xMax - k, r.yMin + k), 270f), (new Vector2(r.xMax - k, r.yMax - k), 0f), (new Vector2(r.xMin + k, r.yMax - k), 90f) })
            {
                g.BeginPath();
                g.Arc(at, k, a + 22, a + 68);
                g.Stroke();
            }
        };

        /// <summary>O escuro por cima da fábrica enquanto se escolhe uma máquina, e a fila à medida do lugar que tem.</summary>
        void TickFile()
        {
            bool dark = (strip is Strip.Machines or Strip.Belts or Strip.Store or Strip.Space or Strip.Orders || opened != Window.None) && !MenuOpen;
            if (veil == null)
            {
                veil = Ui.Box();
                Place(veil, 0, 0, 0, 0);
                veil.style.backgroundColor = new Color(12 / 255f, 14 / 255f, 17 / 255f);
                veil.style.opacity = 0;
                veil.style.transitionProperty = new List<StylePropertyName> { "opacity" };
                veil.style.transitionDuration = new List<TimeValue> { new TimeValue(120, TimeUnit.Millisecond) };
                factoryUi.Insert(0, veil);
            }
            veil.style.opacity = dark ? 0.5f : 0;
            if (Filed && !Clicking && Mathf.Abs(FileWide - stripBox.resolvedStyle.width) > 1 && FileWide > 100) RefreshStrip();
        }

        /// <summary>Para os ensaios: abre a fila ou a página onde este botão está. Uma máquina que não é favorita passa a sê-lo.</summary>
        internal bool Reach(string id)
        {
            var all = AllMachines();
            if (id is "tube-move" or "tube-cut")
            {
                (pageGroup, pageStuff, pageFind, pageOn) = (2, null, "", "tube-0");
                Open(Window.Add);
                return true;
            }
            var m = all.Find(x => x.tag == id);
            if (m == null) return false;
            if (m.bp != null) game.favourites.Set(m.id, true);
            (fileGroup, fileStuff) = (m.group, null);
            filePage = 0;
            int at = InFile(all).IndexOf(m), n = InFile(all).Count;
            while (at >= (filePage + 1) * fileFits && (filePage + 1) * fileFits < n) filePage++;
            if (strip == Strip.Machines) RefreshStrip(); else OpenStrip(Strip.Machines, true);
            return true;
        }

        // ---------- A página de todas ----------

        const int PerRow = 8, Rows = 4, PerPage = PerRow * Rows;
        /// <summary>A página enche o meio do ecrã: as medidas dela são maiores do que as da fila.</summary>
        static float P(float drawn) => D(drawn) * 1.36f;
        int pageGroup, pageAt, foundBlur = -9;
        Substance? pageStuff;
        string pageFind = "", pageOn;
        TextField findBox;
        VisualElement pageTabs, pageStuffs, pageTurn, pageWipe, pageGrid, pageDetail, findClear;

        List<Listed> InPage(List<Listed> all)
        {
            string want = Plain(pageFind.Trim());
            return all.Where(m => (pageGroup == 0 || m.group == pageGroup - 1) && (pageGroup > 1 || pageStuff == null || m.of.Contains(pageStuff.Value)) && Plain(m.name).Contains(want)).OrderBy(m => m.group).ToList();
        }

        /// <summary>A janela das outras páginas veste-se com o amarelo e o escuro desta, e volta ao que era.</summary>
        void DressPage(Window w)
        {
            var s = window.style;
            if (w is not (Window.None or Window.Add))
            {
                // Ao meio, só com o tamanho de que precisa, para se continuar a ver a fábrica.
                var (wide, tall) = SizeOf(w);
                s.backgroundColor = Panel;
                Border(window, 2, Gold);
                Round(window, 8);
                (s.paddingLeft, s.paddingRight, s.paddingTop, s.paddingBottom) = (16, 16, 12, 14);
                // O pedido fica encostado à barra, no lugar da fila de onde se abriu.
                bool low = w == Window.Order;
                (s.left, s.right, s.top, s.bottom) = (Length.Percent(50), StyleKeyword.Auto, low ? StyleKeyword.Auto : 88, low ? 122 : StyleKeyword.Auto);
                (s.width, s.height, s.color) = (wide, tall > 0 ? tall : new StyleLength(StyleKeyword.Auto), Words);
                s.translate = new Translate(Length.Percent(-50), 0);
                Ui.Narrow(window);
                return;
            }
            (s.width, s.height, s.translate, s.color) = (StyleKeyword.Null, StyleKeyword.Null, StyleKeyword.Null, StyleKeyword.Null);
            if (w == Window.Add)
            {
                s.backgroundColor = Panel;
                Border(window, P(4), Gold);
                Round(window, P(14));
                s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
                (s.left, s.right) = (Length.Percent(6.5f), Length.Percent(6.5f));
                (s.top, s.bottom) = (88, 108);
                Ui.Narrow(window);
                return;
            }
            var no = StyleKeyword.Null;
            s.backgroundColor = no;
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = no;
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = no;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = no;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = no;
            (s.top, s.bottom, s.left, s.right, s.unityFontDefinition) = (no, no, no, no, no);
        }

        void BuildAdd()
        {
            window.Add(Place(Say("Máquinas", P(46), Words), P(24), P(20)));
            window.Add(pageTabs = Place(Ui.Box("row"), P(262), P(14)));
            var close = Tap("window-close", LeavePage, Panel, Inset, P(11));
            close.Add(new Icon("x", P(38)));
            window.Add(Place(close, right: P(12), top: P(14), width: P(66), height: P(66)));
            window.Add(pageWipe = Place(Ui.Box("row"), right: P(98), top: P(14)));

            // ---------- Procurar ----------
            var find = Ui.Box("row");
            find.pickingMode = PickingMode.Position;
            find.style.backgroundColor = (Color)new Color32(0x14, 0x17, 0x1B, 255);
            Border(find, P(3), new Color32(0x5A, 0x61, 0x6B, 255));
            Round(find, P(11));
            find.style.paddingLeft = P(14);
            var glass = Mark("find", P(32), P(10));
            glass.style.color = Faint;
            find.Add(glass);
            var hint = Say("Procurar pelo nome", P(32), new Color32(0x8B, 0x90, 0x97, 255));
            findBox = new TextField { name = "page-find", maxLength = 28 };
            findBox.style.flexGrow = findBox.style.flexShrink = 1;
            findBox.style.flexBasis = 0;
            findBox.style.marginLeft = findBox.style.marginRight = findBox.style.marginTop = findBox.style.marginBottom = 0;
            var input = findBox.Q(className: "unity-text-field__input");
            input.style.backgroundColor = Color.clear;
            Border(input, 0, Color.clear);
            input.style.paddingLeft = input.style.paddingRight = input.style.paddingTop = input.style.paddingBottom = 0;
            input.style.color = Words;
            input.style.fontSize = Mathf.Max(Least, P(32));
            findBox.textSelection.cursorColor = Words;
            findBox.SetValueWithoutNotify(pageFind);
            findBox.Add(Place(hint, 0, P(4)));
            void Hint() => hint.style.display = findBox.value == "" ? DisplayStyle.Flex : DisplayStyle.None;
            Hint();
            findBox.RegisterValueChangedCallback(e => { (pageFind, pageAt, leaving) = (e.newValue, 0, null); Hint(); FillPage(); });
            findBox.RegisterCallback<FocusInEvent>(_ => Border(find, P(3), Gold));
            findBox.RegisterCallback<FocusOutEvent>(_ => { Border(find, P(3), new Color32(0x5A, 0x61, 0x6B, 255)); foundBlur = Time.frameCount; });
            find.Add(findBox);
            findClear = Tap("page-find-clear", () => ClearFind(), new Color32(0x14, 0x17, 0x1B, 255), Inset, P(9));
            (findClear.style.width, findClear.style.height, findClear.style.marginRight) = (P(44), P(44), P(8));
            findClear.Add(new Icon("x", P(24)));
            find.Add(findClear);
            window.Add(Place(find, P(24), P(94), width: P(340), height: P(66)));

            window.Add(pageStuffs = Place(Ui.Box("row"), P(380), P(94)));
            window.Add(pageTurn = Place(Ui.Box("row"), right: P(440), top: P(94)));
            window.Add(pageGrid = Place(Ui.Box(), P(24), P(178), P(440), P(16)));
            pageGrid.name = "page-grid";
            pageGrid.pickingMode = PickingMode.Position;
            pageGrid.RegisterCallback<WheelEvent>(e =>
            {
                int last = Mathf.Max(0, Mathf.CeilToInt(InPage(AllMachines()).Count / (float)PerPage) - 1), to = Mathf.Clamp(pageAt + (e.delta.y > 0 ? 1 : -1), 0, last);
                e.StopPropagation();
                if (to != pageAt) TurnPage(to);
            }, TrickleDown.TrickleDown);
            window.Add(pageDetail = Place(Ui.Box(), right: P(20), top: P(94), bottom: P(16), width: P(404)));
            pageDetail.name = "page-detail";
            pageDetail.style.backgroundColor = Inset;
            Round(pageDetail, P(13));
            FillPage();
        }

        void TurnPage(int to) { (pageAt, pageOn, leaving) = (to, null, null); FillPage(); }

        void ClearFind()
        {
            (pageFind, pageAt) = ("", 0);
            findBox.value = "";
            FillPage();
        }

        /// <summary>O X e a tecla Esc voltam à fila.</summary>
        void LeavePage()
        {
            Open(Window.None);
            OpenStrip(Strip.Machines, true);
        }

        /// <summary>Tecla Esc na página: primeiro desiste de apagar, depois limpa a pesquisa, e só então volta à fila.</summary>
        void PageBack()
        {
            if (leaving != null || sure != null) { (leaving, sure) = (null, null); FillPage(); }
            else if (picked != null) { picked = null; FillPage(); }
            // A caixa de texto larga-se sozinha com a mesma tecla, e já pode estar vazia.
            else if (pageFind != "" || Time.frameCount - foundBlur < 3) ClearFind();
            else LeavePage();
        }

        /// <summary>Tudo menos a caixa de procurar, para se poder continuar a escrever.</summary>
        void FillPage()
        {
            var all = AllMachines();
            var found = InPage(all);
            int last = Mathf.Max(0, Mathf.CeilToInt(found.Count / (float)PerPage) - 1);
            pageAt = Mathf.Clamp(pageAt, 0, last);
            var here = found.Skip(pageAt * PerPage).Take(PerPage).ToList();
            if (!here.Exists(m => m.id == pageOn)) pageOn = here.Count > 0 ? here[0].id : null;
            findClear.style.display = pageFind != "" ? DisplayStyle.Flex : DisplayStyle.None;

            // ---------- Separadores ----------
            pageTabs.Clear();
            for (int i = 0; i <= GroupNames.Length; i++)
            {
                int g = i;
                var b = Choice("page-group-" + i, pageGroup == i, () => { (pageGroup, pageAt, leaving) = (g, 0, null); if (g != 1) (picked, sure) = (null, null); FillPage(); }, Slab, SlabOver, P(66), P(22), P(11));
                b.Add(Mark(i == 0 ? "grid" : GroupIcons[i - 1], P(32), P(11)));
                b.Add(Say(i == 0 ? "Todas" : GroupNames[i - 1], P(33)));
                var many = Say(all.Count(m => g == 0 || m.group == g - 1).ToString(), P(27), pageGroup == i ? new Color32(0x55, 0x59, 0x5F, 255) : Faint);
                many.style.marginLeft = P(11);
                b.Add(many);
                if (i > 0) b.style.marginLeft = P(10);
                pageTabs.Add(b);
            }
            if (gone != null)
            {
                // Só enquanto a página está aberta: a última apagada ainda se pode trazer de volta.
                var undo = Tap("design-undo", () => { var back = gone; gone = null; pageOn = back[0].bp.id; game.RestoreDesigns(back); }, Panel, Inset, P(11));
                (undo.style.height, undo.style.marginLeft, undo.style.paddingLeft, undo.style.paddingRight) = (P(66), P(10), P(14), P(14));
                undo.style.color = Gold;
                undo.tooltip = gone.Count == 1 ? $"Traz de volta \"{gone[0].bp.name}\"." : $"Traz de volta as {gone.Count} máquinas que apagaste.";
                undo.Add(Mark("undo", P(30), P(10)));
                undo.Add(Say("Anular", P(31)));
                pageTabs.Add(undo);
            }

            pageWipe.Clear();
            if (picked == null && game.library.items.Count > 0)
            {
                var wipe = Tap("page-wipe", () => { (picked, sure, leaving) = (new HashSet<string>(), null, null); if (pageGroup != 1) (pageGroup, pageAt) = (1, 0); FillPage(); }, Slab, SlabOver, P(11));
                (wipe.style.height, wipe.style.paddingLeft, wipe.style.paddingRight) = (P(66), P(18), P(18));
                wipe.tooltip = "Escolher várias máquinas para apagar, ou apagar todas";
                wipe.Add(Mark("trash", P(30), P(10)));
                wipe.Add(Say("Apagar máquinas", P(33)));
                pageWipe.Add(wipe);
            }

            pageStuffs.Clear();
            if (pageGroup < 2) StuffChoices(pageStuffs, "page-stuff-", pageStuff, s => { (pageStuff, pageAt, leaving) = (s, 0, null); FillPage(); }, P(66), P(20), P(31));

            pageTurn.Clear();
            if (last > 0)
            {
                pageTurn.Add(Arrow("page-before", true, pageAt > 0, () => TurnPage(pageAt - 1), P(66), P(66), P(34), Slab, SlabOver));
                var of = Say($"{pageAt + 1} de {last + 1}", P(29), Words);
                of.style.marginLeft = of.style.marginRight = P(10);
                pageTurn.Add(of);
                pageTurn.Add(Arrow("page-next", false, pageAt < last, () => TurnPage(pageAt + 1), P(66), P(66), P(34), Slab, SlabOver));
            }

            // ---------- Os cartões ----------
            pageGrid.Clear();
            if (here.Count == 0)
            {
                var none = Ui.Box();
                none.style.flexGrow = 1;
                none.style.alignItems = Align.Center;
                none.style.justifyContent = Justify.Center;
                none.Add(Say("Nenhuma máquina assim", P(36), Words));
                var every = Tap("page-every", () => { (pageStuff, pageGroup) = (null, 0); ClearFind(); }, Slab, SlabOver, P(11));
                (every.style.height, every.style.marginTop, every.style.paddingLeft, every.style.paddingRight) = (P(78), P(20), P(20), P(20));
                every.Add(Say("Mostrar todas", P(34)));
                none.Add(every);
                pageGrid.Add(none);
            }
            else
                for (int r = 0; r < Rows; r++)
                {
                    var row = Ui.Box("row");
                    row.style.alignItems = Align.Stretch;
                    row.style.flexGrow = 1;
                    row.style.flexBasis = 0;
                    if (r > 0) row.style.marginTop = P(15);
                    for (int i = r * PerRow; i < (r + 1) * PerRow; i++)
                    {
                        var c = i < here.Count ? PageCard(here[i]) : Ui.Box();
                        c.style.flexGrow = 1;
                        c.style.flexBasis = 0;
                        if (i % PerRow > 0) c.style.marginLeft = P(14);
                        row.Add(c);
                    }
                    pageGrid.Add(row);
                }

            pageDetail.Clear();
            if (picked != null) { pageDetail.style.display = DisplayStyle.Flex; FillWipe(); return; }
            pageDetail.style.display = pageOn == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (pageOn != null) FillDetail(here.Find(m => m.id == pageOn));
        }

        VisualElement PageCard(Listed m)
        {
            bool wiping = picked != null, on = wiping ? picked.Contains(m.id) : m.id == pageOn, liked = game.favourites.Has(m.id);
            var c = Tap("page-" + m.tag, () => { if (picked == null) (pageOn, leaving) = (m.id, null); else { sure = null; if (!picked.Remove(m.id)) picked.Add(m.id); } FillPage(); }, on ? Gold : Dark, on ? Gold : Dark, P(13));
            (c.style.flexDirection, c.style.alignItems, c.style.justifyContent, c.style.overflow, c.style.color) = (FlexDirection.Column, Align.Stretch, Justify.FlexStart, Overflow.Hidden, on ? Panel : Words);
            Border(c, on ? P(5) : P(3), on ? Gold : Edge);
            if (on) c.AddToClassList("on");
            else
            {
                c.RegisterCallback<PointerEnterEvent>(_ => Border(c, P(3), EdgeOver));
                c.RegisterCallback<PointerLeaveEvent>(_ => Border(c, P(3), Edge));
            }
            c.tooltip = Costs(m.name, m.price);
            // A imagem fica com tudo o que o nome não ocupa.
            var photo = Photo(m, 0, true);
            (photo.style.height, photo.style.flexGrow, photo.style.flexShrink, photo.style.flexBasis) = (StyleKeyword.Auto, 1, 1, 0);
            c.Add(photo);
            var name = Cut(Say(m.name, P(28)));
            name.style.unityTextAlign = TextAnchor.UpperCenter;
            name.style.marginTop = P(5);
            name.style.marginBottom = P(8);
            name.style.flexShrink = 0;
            name.style.paddingLeft = name.style.paddingRight = P(6);
            c.Add(name);
            if (wiping)
            {
                // A escolher para apagar, no lugar da estrela está o visto.
                var box = Ui.Box();
                (box.style.alignItems, box.style.justifyContent, box.style.backgroundColor) = (Align.Center, Justify.Center, on ? Gold : new Color(22 / 255f, 24 / 255f, 28 / 255f, 0.82f));
                Round(box, P(10));
                Border(box, 2, on ? Panel : EdgeOver);
                if (on) { var v = new Icon("check", P(30)); v.style.color = Panel; box.Add(v); }
                c.Add(Place(box, right: P(8), top: P(8), width: P(46), height: P(46)));
                return c;
            }
            var star = Tap("page-star-" + m.tag, () => Like(m), new Color(22 / 255f, 24 / 255f, 28 / 255f, 0.82f), SlabOver, P(12));
            star.style.color = liked ? Gold : Faint;
            star.Add(new Icon(liked ? "star" : "starO", P(34)));
            star.tooltip = liked ? "Tirar das favoritas" : "Tornar favorita";
            c.Add(Place(star, right: P(6), top: P(6), width: P(52), height: P(52)));
            return c;
        }

        string likedLast;
        float likedAt;
        void Like(Listed m)
        {
            // Dois cliques colados na mesma estrela são um só.
            if (m.id == likedLast && Time.unscaledTime - likedAt < 0.35f) return;
            (likedLast, likedAt) = (m.id, Time.unscaledTime);
            bool on = !game.favourites.Has(m.id);
            game.favourites.Set(m.id, on);
            Toast(on ? m.name + ": agora está na fila" : m.name + ": saiu da fila", false);
            FillPage();
        }

        /// <summary>As escolhidas para apagar, ou null se não se está a escolher.</summary>
        HashSet<string> picked;
        /// <summary>As que se vão apagar se se disser que sim.</summary>
        List<string> sure;

        void Wipe(ICollection<string> ids)
        {
            // Os números ficam prontos antes: apagar volta a montar a página.
            int n = ids.Count;
            (picked, sure, leaving) = (null, null, null);
            gone = game.library.items.Select((b, i) => (b, i)).Where(x => ids.Contains(x.b.id)).ToList();
            game.RemoveDesigns(ids);
            if (n > 1) Toast(n + " máquinas apagadas da lista. Podes carregar em Anular.", false);
        }

        /// <summary>O lado direito da página enquanto se escolhe o que apagar.</summary>
        void FillWipe()
        {
            var text = Place(Ui.Box(), P(18), P(18), P(18));
            pageDetail.Add(text);
            void Tell(string say, float size, Color c, string id = null)
            {
                var l = Say(say, size, c);
                l.name = id;
                l.style.whiteSpace = WhiteSpace.Normal;
                l.style.marginBottom = P(10);
                text.Add(l);
            }
            int all = game.library.items.Count, n = sure?.Count ?? picked.Count;
            string Many(int k) => k == 1 ? "1 máquina" : k + " máquinas";
            Tell(sure != null ? $"Apagar {Many(n)}?" : "Apagar máquinas", P(36), Words);
            if (sure != null)
            {
                int there = sure.Count(id => game.grid.entities.Exists(e => e is Machine x && x.bp.id == id));
                Tell(n == all ? "A tua lista fica vazia." : "Saem da tua lista.", P(27), Words);
                if (there > 0) Tell("As que estão no chão da fábrica ficam lá.", P(27), Words);
            }
            else
            {
                Tell("Clica nas que queres apagar.", P(27), Words);
                Tell(n == 0 ? "Nenhuma escolhida" : n == 1 ? "1 escolhida" : n + " escolhidas", P(33), Gold, "wipe-count");
            }
            var under = Place(Ui.Box(), P(18), null, P(18), P(16));
            pageDetail.Add(under);
            void Do(string id, string icon, string label, Action click, bool works = true, Color? back = null, Color? over = null)
            {
                var b = Tap(id, click, back ?? new Color32(0x45, 0x4B, 0x54, 255), over ?? new Color32(0x56, 0x5D, 0x67, 255), P(11), works);
                b.style.height = P(68);
                if (under.childCount > 0) b.style.marginTop = P(9);
                b.Add(Mark(icon, P(28), P(10)));
                b.Add(Say(label, P(32)));
                under.Add(b);
            }
            Color red = Stop, bright = new Color32(0xF0, 0x5C, 0x40, 255);
            if (sure != null)
            {
                Do("wipe-sure", "trash", n == 1 ? "Apagar mesmo" : $"Apagar mesmo as {n}", () => Wipe(sure), true, red, bright);
                Do("wipe-keep", "back", "Não apagar", () => { sure = null; FillPage(); });
                return;
            }
            Do("wipe-some", "trash", n == 0 ? "Apagar escolhidas" : $"Apagar escolhidas ({n})", () => { sure = picked.ToList(); FillPage(); }, n > 0, red, bright);
            Do("wipe-all", "trash", $"Apagar todas ({all})", () => { sure = game.library.items.ConvertAll(b => b.id); FillPage(); });
            Do("wipe-stop", "back", "Cancelar", () => { picked = null; FillPage(); });
        }

        void FillDetail(Listed m)
        {
            var photo = Photo(m, P(178));
            photo.style.backgroundColor = Slab;
            photo.style.borderTopLeftRadius = photo.style.borderTopRightRadius = P(13);
            pageDetail.Add(photo);
            var text = Ui.Box();
            text.style.paddingLeft = text.style.paddingRight = P(18);
            pageDetail.Add(text);
            var name = Cut(Say(m.name, P(36), Words));
            name.name = "page-name";
            name.style.marginTop = P(10);
            text.Add(name);
            int there = m.there?.Invoke() ?? 0;
            var worth = Line(Say(m.price, P(27), Gold), Say(m.Tube ? "" : there == 0 ? ", nenhuma no chão" : $", {there} no chão", P(27), Words));
            worth.style.marginTop = P(2);
            text.Add(worth);
            bool asking = leaving != null && leaving == m.bp;
            var say = Say(!asking ? m.say : there == 0 ? "Sai da tua lista." : there == 1 ? "A que está no chão fica lá." : $"As {there} que estão no chão ficam lá.", P(27), new Color32(0xD6, 0xD3, 0xCC, 255));
            say.name = "page-say";
            say.style.whiteSpace = WhiteSpace.Normal;
            say.style.marginTop = P(3);
            text.Add(say);
            if (m.bp != null) { photo.pickingMode = PickingMode.Position; photo.tooltip = StepsOf(m.bp); }

            var under = Place(Ui.Box(), P(18), null, P(18), P(16));
            pageDetail.Add(under);
            VisualElement row = null;
            void Row() { row = Ui.Box("row"); if (under.childCount > 0) row.style.marginTop = P(9); under.Add(row); }
            void Do(string id, string icon, string label, Action click, bool whole, Color? back = null, Color? over = null, Color? ink = null)
            {
                var b = Tap(id, click, back ?? new Color32(0x45, 0x4B, 0x54, 255), over ?? new Color32(0x56, 0x5D, 0x67, 255), P(11));
                (b.style.height, b.style.flexGrow, b.style.flexBasis) = (P(whole ? 68 : 62), 1, 0);
                if (ink != null) b.style.color = ink.Value;
                b.Add(Mark(icon, P(whole ? 28 : 24), P(whole ? 10 : 6)));
                b.Add(Say(label, P(whole ? 32 : 25)));
                if (row.childCount > 0) b.style.marginLeft = P(9);
                row.Add(b);
            }
            var bp = m.bp;
            if (asking)
            {
                Row();
                Do("design-sure", "trash", "Apagar mesmo", () =>
                {
                    leaving = null;
                    Wipe(new List<string> { bp.id });
                }, true, Stop, new Color32(0xF0, 0x5C, 0x40, 255));
                Row();
                Do("design-keep", "back", "Não apagar", () => { leaving = null; FillPage(); }, true);
                return;
            }
            Row();
            Do("page-put", m.Tube ? "tube" : "plus", m.Tube ? "Puxar tubo" : "Pôr no chão", () => Take(m, Origin.Page), true, Gold, GoldOver, Panel);
            Row();
            bool liked = game.favourites.Has(m.id);
            Do("page-like", liked ? "star" : "starO", liked ? "É favorita" : "Tornar favorita", () => Like(m), true, ink: liked ? Gold : null);
            if (bp != null)
            {
                Row();
                Do("page-edit", "pen", "Editar", () => game.OpenWorkshop(bp), false);
                Do("page-copy", "copy", "Copiar", () => CopyDesign(bp), false);
                Do("page-remove", "trash", "Apagar", () => { leaving = bp; FillPage(); }, false);
            }
            else if (m.Tube)
            {
                Row();
                Do("tube-move", "move", "Mudar", () => Take(() => game.build.StartTube(TubeTool.Mudar), Origin.Page), false);
                Do("tube-cut", "trash", "Apagar", () => Take(() => game.build.StartTube(TubeTool.Apagar), Origin.Page), false);
            }
        }

        /// <summary>Uma máquina igual, com o número seguinte que estiver livre.</summary>
        void CopyDesign(MachineBlueprint bp)
        {
            var c = bp.Clone(true);
            var (name, edition) = Edition.Split(bp.name);
            for (int n = 2; game.library.items.Exists(b => b.name == c.name); n++) c.name = edition > 0 ? Edition.Join(name, edition + n - 1) : name + " " + n;
            pageOn = c.id;
            game.RestoreDesign(c, game.library.items.IndexOf(bp) + 1);
            // Pode ter ido parar à página seguinte.
            int at = InPage(AllMachines()).FindIndex(m => m.id == c.id);
            if (at >= 0) (pageAt, pageOn) = (at / PerPage, c.id);
            FillPage();
            Toast("Cópia feita: " + c.name, false);
        }
    }
}
