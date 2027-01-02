using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O que a página da Oficina faz: voltar atrás, comparar com o pedido, as ferramentas, guardar e as teclas. O desenho dela está em WorkshopDesk.cs.</summary>
    public sealed partial class Workshop
    {
        enum Pop { None, Colour, Copy }

        VisualElement ui, head, popBox, film, filmBox, orderCard, orderFill, facts, drawing, notice, bar, handles, moveHandle, aimHandle;
        Label match, share, says;
        TextField nameField;
        Pop pop;
        /// <summary>À espera de saber se muda só uma máquina ou todas as iguais.</summary>
        bool asking;
        /// <summary>Um clique que só vale à segunda: trocar de tipo de máquina, apagar o desenho ou guardar com erros.</summary>
        string once;
        /// <summary>O que está mal em cada passo, ou null.</summary>
        readonly List<string> wrong = new List<string>();
        string hint;
        /// <summary>O que falta ao passo é só começar o desenho: diz-se sem ser a vermelho.</summary>
        bool drawFirst;
        /// <summary>A peça serve para o pedido atual.</summary>
        public bool Serves { get; private set; }
        /// <summary>Numa montagem, as peças de exemplo juntam-se.</summary>
        public bool Joins => joint != null && joint.Ok;
        bool stale;
        float changedAt, typedAt;

        // ---------- Voltar atrás ----------

        sealed class Before { public MachineBlueprint draft; public Substance material; public RawForm form; public MachineBlueprint glass, after; public int which, selected; public bool named; }
        readonly List<Before> undo = new List<Before>(), redo = new List<Before>();

        Before Now() => new Before { draft = Draft.Clone(false), material = material, form = form, glass = glassFrom, after = afterFrom, which = afterOut, selected = Selected };

        /// <summary>Chamado antes de mudar seja o que for, para se poder voltar atrás.</summary>
        void Mark()
        {
            undo.Add(Now());
            if (undo.Count > 60) undo.RemoveAt(0);
            redo.Clear();
            once = null;
            // Um aviso do clique anterior já não serve depois de se mudar a máquina.
            game.hud.ClearToast();
        }

        void Do(Action change) { Mark(); change(); Changed(true); }

        void Back(List<Before> takeFrom, List<Before> keepIn)
        {
            if (takeFrom.Count == 0) return;
            keepIn.Add(Now());
            var p = takeFrom[takeFrom.Count - 1];
            takeFrom.RemoveAt(takeFrom.Count - 1);
            var d = p.draft.Clone(false);
            // O nome que se escreveu não se perde.
            if (d.id == Draft.id && !p.named) d.name = Draft.name;
            (Draft, material, form, glassFrom, afterFrom, afterOut, Selected) = (d, p.material, p.form, p.glass, p.after, p.which, p.selected);
            Calm();
            Changed(true);
        }

        /// <summary>A máquina como estava ao abrir, ou da última vez que se guardou.</summary>
        Before origin;

        /// <summary>Daqui em diante, Repor volta a isto. Só depois de Changed, que acerta alguns valores do desenho.</summary>
        void StartHere() { origin = Now(); BuildHead(); }

        static string Same(Before b) => JsonUtility.ToJson(b.draft) + b.material + b.form + b.glass?.id + b.after?.id + b.which;
        /// <summary>Há alguma coisa para repor.</summary>
        bool Dirty => origin != null && Same(Now()) != Same(origin);

        /// <summary>Tudo como estava ao abrir, com o nome e a cor. Voltar atrás traz as alterações outra vez.</summary>
        void Reset()
        {
            if (!Dirty) return;
            Mark();
            // Aqui o nome também se repõe: o que se escreveu volta com o voltar atrás.
            undo[undo.Count - 1].named = true;
            (Draft, material, form, glassFrom, afterFrom, afterOut, Selected) = (origin.draft.Clone(false), origin.material, origin.form, origin.glass, origin.after, origin.which, origin.selected);
            Selected = Mathf.Min(Selected, Draft.steps.Count - 1);
            (pick, adding, folded, other, openArea) = (0, false, false, false, null);
            otherKinds.Clear();
            Calm();
            Changed(true);
            StartHere();
            game.hud.Toast("Tudo como estava. Ctrl+Z traz as alterações de volta.", false);
        }

        void Calm() { pop = Pop.None; asking = false; once = null; }

        /// <summary>Avisa ao primeiro clique e só deixa passar ao segundo.</summary>
        bool Sure(string what, string say)
        {
            if (once == what) { once = null; game.hud.ClearToast(); return true; }
            once = what;
            game.hud.Toast(say, true);
            return false;
        }

        int Placed => Draft.IsBooth ? 0 : game.grid.entities.FindAll(e => e is Machine m && m.bp.id == Draft.id).Count;

        void PressCopy()
        {
            // O forno e a montagem não mudam de material.
            if (Draft.Kind != MachineKind.Braço) { Copy(material); return; }
            pop = pop == Pop.Copy ? Pop.None : Pop.Copy;
            BuildHead();
        }

        /// <summary>Outra máquina igual a esta. A que já estava guardada fica como estava.</summary>
        void Copy(Substance m)
        {
            pop = Pop.None;
            Mark();
            var d = Draft.Clone(true);
            var (name, edition) = Edition.Split(Draft.name);
            int tail = name.LastIndexOf(" (", StringComparison.Ordinal);
            if (tail > 0 && name.EndsWith(")")) name = name.Substring(0, tail);
            d.name = Edition.Join(name + (m == material ? " (cópia)" : $" ({m.ToString().ToLower()})"), edition);
            Draft = d;
            material = m;
            Changed(true);
            int bad = wrong.FindIndex(w => w != null);
            if (bad >= 0) Select(bad);
            game.hud.Toast(bad >= 0 ? "Cópia feita. Muda os passos a vermelho." : "Cópia feita. Estás a desenhar a máquina nova.", false);
        }

        void PressDelete()
        {
            if (IsNew)
            {
                Do(() => { Draft.steps = new List<ToolStep>(); Selected = -1; });
                game.hud.Toast("Vazia. Ctrl+Z traz tudo de volta.", false);
                return;
            }
            if (!Sure("delete", "Isto apaga o desenho da tua lista e não se pode desfazer. Clica outra vez para apagar.")) return;
            game.RemoveDesign(Draft);
            game.CloseWorkshop(null);
        }

        void Closed(string what) => game.hud.Toast(what + ": ainda não abriu.", true);

        // ---------- Em cima: passos ----------

        PartShape ShapeAt(int i)
        {
            if (Draft.IsAssembler) return i < 0 ? first : joint.main;
            return i < 0 ? TestPiece() : i < chain.Count ? chain[i].result.main : null;
        }

        string ShapeKey(int i)
        {
            if (Draft.IsAssembler) return "junta" + i + PairKey + (i < 0 ? "" : Draft.steps[0].Key());
            string k = Draft.IsFurnace ? "areia" : afterFrom != null ? "de" + PairPart.FinalKey(afterFrom, game.library) + "#" + afterOut : FromOven ? material + PairPart.MouldOf(material, glassFrom).Key() : Raw.ToString();
            for (int n = 0; n <= i; n++) k += "/" + Draft.steps[n].Key();
            return k;
        }

        /// <summary>Outro passo igual, logo a seguir a este, e fica escolhido para se mudar o que for diferente.</summary>
        void CopyStep(int i)
        {
            if (i < 0 || i >= Draft.steps.Count || !Draft.Shapes) return;
            if (Draft.steps.Count >= MachineBlueprint.MaxSteps) { game.hud.Toast($"Uma máquina leva até {MachineBlueprint.MaxSteps} passos.", true); return; }
            ToolStep again = null;
            Do(() =>
            {
                Selected = i;
                // No vidro, o mesmo corte no mesmo sítio já não apanhava chapa: a cópia vai para o lado.
                if (Draft.IsGlass) { InsertGlass(); return; }
                again = Again(Draft.steps[i], i < chain.Count ? chain[i].input : null, i < chain.Count ? chain[i].result.main : null);
                Draft.steps.Insert(i + 1, again);
                Selected = i + 1;
            });
            game.hud.Toast(again?.type == ToolType.Lamina ? "Passo copiado: corta mais uma fatia." : "Passo copiado. Muda agora a posição desta cópia.", false);
        }

        /// <summary>
        /// O mesmo passo na peça que ele deixou. Uma lâmina no mesmo sítio já não apanhava nada: tira outra fatia igual ou, se não
        /// chegar para isso, corta na mesma proporção. Um furo vai para o lado do outro.
        /// </summary>
        static ToolStep Again(ToolStep s, PartShape was, PartShape left)
        {
            var c = s.Clone();
            if (was == null || left == null || s.type is not (ToolType.Lamina or ToolType.Broca)) return c;
            Measures.Move(c, left);
            var dir = s.Direction;
            int a = Mathf.Abs(dir.x) > 0.7f ? 0 : Mathf.Abs(dir.y) > 0.7f ? 1 : 2;
            if (s.type == ToolType.Broca)
            {
                a = a == 0 ? 2 : 0;
                float by = s.diameter * 1.5f / left.size[a];
                c.pos[a] += c.pos[a] + by > 0.95f ? -by : by;
                return c;
            }
            float slice = was.size[a] - left.size[a], rest = left.size[a];
            // Se o corte anterior não tirou nada, não há fatia para repetir.
            if (slice < 0.005f) return c;
            c.pos = s.pos;
            Measures.Take(c, left);
            if (Mathf.Abs(dir[a]) > 0.999f && slice < rest - 0.01f)
                c.pos[a] = dir[a] < 0 ? slice / rest : 1 - slice / rest;
            return c;
        }

        void RemoveStep(int i) => Do(() =>
        {
            Draft.steps.RemoveAt(i);
            if (Selected >= i) Selected = Mathf.Max(Draft.steps.Count > 0 ? 0 : -1, Selected - 1);
        });

        // ---------- À direita: pedido e resultado ----------

        /// <summary>Compara a peça com o pedido e diz o que está mal em cada passo.</summary>
        void Judge(PartShape final)
        {
            var o = game.orders.Current;
            wrong.Clear();
            hint = null;
            drawFirst = false;
            for (int i = 0; i < Draft.steps.Count; i++) wrong.Add(Draft.IsAssembler || !chain[i].result.missed ? null : Missed(Draft.steps[i], chain[i].input));
            for (int i = 0; i < Draft.steps.Count && !Draft.IsAssembler; i++)
                if (wrong[i] == null && Draft.steps[i].type == ToolType.Dobrar && Bending.Measure(chain[i].input, Draft.steps[i]) is var fold && Bending.Cracks(fold)) wrong[i] = "A chapa racha: " + Bending.CrackText(fold);
            if (Turning is ToolStep turn && Still(turn))
            {
                drawFirst = true;
                wrong[Selected] = "Clica numa seta à volta da peça para a rodar";
            }
            if (Drawn is ToolStep d)
            {
                bool none = d.pts.Count == 0, area = !d.Loose && MillDrawing.Strokes(d, Vector2.one).Count == 0;
                if (none || area)
                {
                    // Ainda a meio do desenho: diz o que fazer em vez de dar erro.
                    drawFirst = true;
                    wrong[Selected] = none ? "Falta desenhar o caminho: clica em Desenho"
                        : "Falta fechar a linha para ela cortar: clica em Desenho";
                }
            }
            if (Draft.IsGlass && wrong.Count > 0 && GlassCell.Refuses(TestPiece()) is string bad) wrong[0] = "A máquina não aceita esta peça: " + bad;
            if (Draft.IsFurnace && Draft.steps[0].hollow && !Processor.CanBeHollow(Draft.steps[0])) wrong[0] = "Para ficar oco, precisa de uma boca larga em cima";
            if (Draft.IsPlastic && Plastic.Why(Draft.steps[0]) is string stuck) wrong[0] = char.ToUpper(stuck[0]) + stuck.Substring(1);
            if (joint != null && !joint.Ok) wrong[0] = char.ToUpper(joint.problem[0]) + joint.problem.Substring(1).TrimEnd('.');

            ShowFacts(final);
            unweighed = null;
            // A meio de um arrasto, comparar com o pedido fica para outra linha de trabalho, e o ecrã não espera.
            if (DraggingHandle && !Draft.IsBooth) { unweighed = final; ShowNotice(); Weigh(); }
            else Compare(final);
        }

        /// <summary>A peça que ainda falta comparar com o pedido, e a que está a ser comparada.</summary>
        PartShape unweighed, onScale;
        Task scale;

        /// <summary>Compara à parte a última forma do arrasto. Quando acaba, as contas já estão feitas e só falta mostrar.</summary>
        void Weigh()
        {
            if (unweighed == null || scale is { IsCompleted: false }) return;
            if (onScale == unweighed) { unweighed = onScale = null; Compare(Product(joint != null ? joint.main : chain.Count > 0 ? chain[chain.Count - 1].result.main : TestPiece())); return; }
            var final = onScale = unweighed;
            var o = game.orders.Current;
            var both = joint?.main;
            var rest = new List<PartShape>();
            for (int i = 0; i < chain.Count; i++) if (chain[i].result.offcut != null && Draft.steps[i].offcut != Offcut.Lixo) rest.Add(chain[i].result.offcut);
            scale = Task.Run(() =>
            {
                if (o.stages != null) { Lantern.Closest(o, both ?? final, both != null); both?.Similarity(o.target); }
                else if (both != null) both.Similarity(o.target);
                else if (o.parts != null) foreach (var p in o.parts) final.Similarity(p);
                else { final.Similarity(o.target); foreach (var r in rest) r.Similarity(o.target); }
            });
        }

        /// <summary>O último sítio do rato, enquanto puxa uma pega. O rato manda vários por imagem, e só o último conta.</summary>
        Action follow;

        void Follow()
        {
            var a = follow;
            follow = null;
            if (!DraggingHandle || a == null) return;
            a();
            // Com o rato a mexer, mesmo devagar, comparar com o pedido fica para depois.
            if (judgeAt > 0) judgeAt = Time.unscaledTime + 0.12f;
        }

        void Compare(PartShape final)
        {
            var o = game.orders.Current;
            float best = 0;
            string name = o.title;
            bool counts = Draft.steps.Count > 0;
            Serves = false;
            bool shaped = false;
            if (Draft.IsBooth)
            {
                // A cabine não dá forma: só conta a cor. A forma vem da máquina de antes.
                counts = false;
                Serves = o.join == null && o.paint == Draft.steps[0].color;
                name = Serves ? "Cor certa" : o.join != null ? "Pinta de " + Paints.Name(Draft.steps[0].color).ToLower() : o.paint < 0 ? "Não pede cor" : "Pede " + Paints.Name(o.paint).ToLower();
            }
            else if (o.stages != null)
            {
                // Num pedido de muitas peças, diz qual delas é esta, ou que conjunto se está a montar.
                counts &= joint == null || joint.Ok;
                if (counts)
                {
                    var near = Lantern.Closest(o, joint != null ? joint.main : final, joint != null);
                    (name, best, Serves) = near;
                    if (Serves && name == o.title && !o.Accepts(joint.main)) (name, Serves, shaped) = ("Falta pintar", false, true);
                }
            }
            else if (joint != null)
            {
                counts = o.parts != null && PairOf(o);
                if (o.parts == null) { if (joint.Ok) name = "Junta os pares"; }
                else if (!counts) name = "Pede outras peças";
                else
                {
                    best = joint.main.Similarity(o.target);
                    Serves = joint.Ok && o.Accepts(joint.main);
                    if (Serves) name = "Serve"; else if (joint.Ok) hint = "O pedido quer as peças noutra posição";
                }
            }
            else if (o.parts != null)
            {
                // Num pedido para montar, o braço faz uma das peças: compara com a mais parecida.
                int near = final.Similarity(o.parts[0]) >= final.Similarity(o.parts[1]) ? 0 : 1;
                best = counts ? final.Similarity(o.parts[near]) : 0;
                Serves = counts && o.PartOk(near, final);
                name = o.partNames[near];
            }
            else if (!o.MaterialOk(final))
            {
                // Outro material nunca serve, por mais parecida que a forma seja.
                counts = false;
                name = "Pede " + o.target.substance.ToString().ToLower();
            }
            else if (counts)
            {
                best = final.Similarity(o.target);
                Serves = o.Accepts(final);
                bool colour = o.PaintOk(final);
                for (int i = 0; i < chain.Count; i++)
                {
                    if (chain[i].result.offcut == null || Draft.steps[i].offcut == Offcut.Lixo) continue;
                    float q = chain[i].result.offcut.Similarity(o.target);
                    if (q <= best) continue;
                    best = q;
                    colour = o.PaintOk(chain[i].result.offcut);
                    Serves = o.Accepts(chain[i].result.offcut);
                }
                if (Serves) name = "Serve";
                else if (best >= Order.MinSimilarity && !colour) (name, shaped) = ("Falta pintar", true);
            }
            // O nome do pedido já se vê na imagem: aqui diz-se se serve.
            if (counts && !Serves && !shaped && name == o.title) name = "Ainda não serve";
            if (joint != null && !joint.Ok && name == o.title) name = "Assim não junta";
            ShowMatch(name, Serves || shaped, counts, best);
            ShowNotice();
        }

        static string Missed(ToolStep s, PartShape input) =>
            Measures.Why(input, s) is var why ? char.ToUpper(why[0]) + why.Substring(1) : null;

        static readonly CultureInfo pt = CultureInfo.GetCultureInfo("pt-PT");

        /// <summary>O material que já foi gasto numa peça que vem de outra máquina.</summary>
        int RawCost(MachineBlueprint b, int deep)
        {
            if (b == null || deep > PairPart.Deepest) return 0;
            if (b.IsFurnace) return Balance.RawPrice(RawKind.Sand);
            if (b.IsPlastic) return Mathf.CeilToInt(Plastic.Price(PairPart.Cast(Substance.Plástico, b)));
            if (b.IsAssembler) return b.pair.Sum(p => p.from == PairFrom.Máquina ? RawCost(game.library.Find(p.machine), deep + 1)
                : p.from == PairFrom.Pedido ? game.orders.Find(p.order)?.partRaws is RawKind[] raws && p.index < raws.Length ? Balance.RawPrice(raws[p.index]) : 0 : Balance.RawPrice(new RawKind(p.form, p.material)));
            return game.library.After(b) is MachineBlueprint before ? RawCost(before, deep + 1) : b.rawOf == Substance.Plástico ? Mathf.CeilToInt(Plastic.Price(PairPart.Cast(b.rawOf, game.library.Find(b.glass)))) : Balance.RawPrice(b.rawOf == Substance.Vidro && b.glass != MachineBlueprint.Bought ? RawKind.Sand : new RawKind(b.rawForm, b.rawOf));
        }

        void ShowFacts(PartShape final)
        {
            facts.Clear();
            bool any = Draft.steps.Count > 0;
            void Row(string icon, string name, string value, string say)
            {
                var r = Ui.Box("ws-fact");
                r.pickingMode = PickingMode.Position;
                r.tooltip = say;
                r.Add(new Icon(icon, 16));
                r.Add(Ui.Text(name, "ws-fact-name"));
                r.Add(Ui.Text(any || icon == "coin" && name != "Custo" ? value : "–", "ws-fact-value"));
                facts.Add(r);
            }
            Row("coin", "O pedido paga", Ui.Euro(game.orders.Current.price), "O que se recebe por cada peça que serve");
            float time = Draft.CycleTime(Draft.IsAssembler ? Substance.Madeira : TestPiece().substance, Draft.IsGlass ? TestPiece() : null);
            timeSays.text = any ? time.ToString("0.0", pt) + " s" : "–";
            priceSays.text = any ? Ui.Euro(Draft.Cost) : "–";
            Row("time", "Tempo", time.ToString("0.0", pt) + " s", $"{(Draft.Nests ? "Corta" : "Faz")} {Mathf.Max(1, Mathf.FloorToInt(60 / time))} {(Draft.Nests ? "chapas" : "peças")} por minuto");
            if (!Draft.IsAssembler)
            {
                // O material ao preço do armazém, sem desconto, e a luz e a água do tempo que a máquina leva.
                double day = Accounts.DaySteps * (double)Game.SimStep, running = Draft.IsFurnace ? Balance.OvenLight + Balance.OvenWater : Draft.IsPlastic ? Balance.PlasticLight + Balance.PlasticWater : Draft.IsGlass ? Balance.GlassLight + Balance.GlassWater : Balance.MachineLight;
                double cost = (Draft.IsFurnace ? Balance.RawPrice(RawKind.Sand) : Draft.IsPlastic ? wrong.Count > 0 && wrong[0] != null ? 0 : Plastic.Price(final) : afterFrom == null && material == Substance.Plástico ? Plastic.Price(TestPiece()) : afterFrom != null ? RawCost(afterFrom, 0) : Balance.RawPrice(Raw)) + running * time / day;
                for (int i = 0; i < chain.Count && i < Draft.steps.Count; i++) if (Draft.steps[i].type == ToolType.Enrolar && !chain[i].result.missed) cost += Winding.Measure(chain[i].input, Draft.steps[i]).reels * Balance.Reel;
                Row("coin", "Custo", cost.ToString("0.00", pt) + " €", Draft.IsFurnace ? "Areia, luz e água de cada peça" : Draft.IsPlastic ? "Grão, luz e água de cada peça" : Draft.IsGlass ? "Vidro, luz e água de cada chapa" : Draft.Winds ? "Material, fio e luz de cada peça" : "Material e luz de cada peça");
            }
            if (Draft.Shapes)
            {
                float kept = !Draft.Nests ? final.volume : Draft.sheet == Offcut.Lixo || chain.Count == 0 ? 0 : chain[chain.Count - 1].result.main.volume;
                for (int i = 0; i < chain.Count; i++) if (chain[i].result.offcut != null && Draft.steps[i].offcut != Offcut.Lixo) kept += chain[i].result.offcut.volume;
                Row("trash", "Perde", Mathf.RoundToInt(Mathf.Clamp01(1 - kept / TestPiece().volume) * 100) + "%", "Material de cada peça que vai para o lixo");
                Row("list", "Passos", $"{Draft.steps.Count} de {MachineBlueprint.MaxSteps}", $"Uma máquina leva até {MachineBlueprint.MaxSteps} passos");
                Row("grid", "Ocupa", Draft.IsGlass ? "9 células" : Draft.Winds ? "3 células" : "2 células", Draft.IsGlass ? "Espaço na fábrica: 3 por 3 células" : Draft.Winds ? "Espaço na fábrica: o braço, a mesa e o rolo de fio, em linha" : "Espaço na fábrica");
            }
            else if (Draft.IsPlastic) Row("grid", "Ocupa", "4 células", "Espaço na fábrica: 3 células em linha e o depósito atrás");
            else if (Draft.IsBooth) Row("grid", "Ocupa", "4 células", "Espaço na fábrica: 2 por 2 células");
            Row("arm", "Preço", Ui.Euro(Draft.Cost), "O que custa cada máquina destas");
        }

        // ---------- Em baixo: a barra ----------

        sealed class Tool { public string icon, name, about; public ToolType type; public bool closed; public MachineKind cell; public PlantKind? plant; public bool mark, through; }
        static Tool Has(ToolType t, string name = null) => new Tool { type = t, icon = Hud.ToolIcon(t), name = name ?? Tools.Name(t) };
        static Tool Later(string icon, string name, string about) => new Tool { icon = icon, name = name, about = about, closed = true };

        static readonly Tool
            jetTool = new Tool { type = ToolType.Fresa, icon = "jet", name = "Jato de\u00a0água", cell = MachineKind.Jato }, coreTool = new Tool { type = ToolType.Broca, icon = "corebit", name = "Broca diamante", cell = MachineKind.Diamante },
            blade = Has(ToolType.Lamina), drill = Has(ToolType.Broca), lathe = Has(ToolType.Torno), press = Has(ToolType.Prensa), turner = Has(ToolType.Rotador, "Rodar"), paint = Has(ToolType.Tinta),
            oven = new Tool { type = ToolType.Molde, icon = Hud.ToolIcon(ToolType.Molde), name = Tools.Name(ToolType.Molde), about = "A areia entra de um lado e a peça sai do outro, pelo mesmo tapete" },
            ovenThrough = new Tool { type = ToolType.Molde, icon = Hud.ToolIcon(ToolType.Molde), name = "Forno de\u00a0passar", about = "A areia entra por trás e a peça sai pela frente: encostam-se uns aos outros", through = true }, joinTool = Has(ToolType.Junta, "Juntar"),
            mill = Has(ToolType.Fresa), bend = Has(ToolType.Dobrar), bendLater = Later("bend", "Dobrar", "Dobrar levanta uma aba da chapa"),
            coil = Has(ToolType.Enrolar), sand = Has(ToolType.Lixa, "Lixar"),
            deburr = Has(ToolType.Rebarbar), polish = Has(ToolType.Polir), polishLater = Later("polish", "Polir", "Polir deixa a peça a brilhar"),
            deburrLater = Later("deburr", "Rebarbar", "Rebarbar tira as arestas vivas que o corte deixa no metal"),
            engrave = new Tool { type = ToolType.Fresa, icon = "engrave", name = "Gravar", mark = true }, engraveLater = Later("engrave", "Gravar", "Gravar marca letras e desenhos na peça"),
            roll = Later("roll", "Calandra", "A calandra enrola chapas em tubos, cones e arcos"), cold = Later("cold", "Arrefecer", "Arrefece a peça que vem do forno"),
            plastic = new Tool { type = ToolType.Molde, icon = "plastic", name = "Forno de\u00a0plástico", about = "Derrete o grão que a empilhadora traz e faz 1, 2 ou 4 peças de cada vez", cell = MachineKind.Plastico }, bigMould = Later("bigmould", "Molde grande", "O molde grande faz peças grandes de plástico, numa passagem de 3 células"),
            recycle = Later("recycle", "Reciclar", "Reciclar derrete as sobras e devolve metade do material"),
            coolGlass = new Tool { icon = "cold", name = "Arrefecer", plant = PlantKind.Arrefecer }, crush = new Tool { icon = "recycle", name = "Reciclar", plant = PlantKind.Reciclar }, rail = Later("rail", "Carris", "O robô em carris anda ao longo da linha e chega a peças compridas");

        /// <summary>
        /// As ferramentas que fazem sentido para um material: as do braço e as que são uma máquina à parte, incluindo as que ainda não abriram.
        /// Só decide o que se pode juntar de novo: um desenho com outra ferramenta abre, edita-se e trabalha na mesma.
        /// O cobre e o plástico ainda não se escolhem; as listas deles já estão prontas.
        /// </summary>
        static (Tool[] arm, Tool[] apart) ToolsFor(string stuff) => stuff switch
        {
            "Madeira" => (new[] { blade, drill, mill, lathe, sand, turner, coil, engraveLater }, new[] { paint, joinTool, rail }),
            "Vidro" => (new[] { turner, polish, engrave }, new[] { oven, ovenThrough, jetTool, coreTool, paint, joinTool, coolGlass, crush }),
            "Cobre" => (new[] { blade, drill, press, turner, bend, coil, deburr, polish, engrave }, new[] { paint, joinTool, roll, recycle }),
            "Plástico" => (new[] { blade, drill, turner, coil, engraveLater }, new[] { plastic, bigMould, paint, joinTool, coolGlass, recycle }),
            // Ferro e alumínio.
            _ => (new[] { blade, drill, mill, lathe, press, turner, bend, coil, deburr, polish, engrave }, new[] { paint, joinTool, roll, rail, recycle })
        };
        (Tool[] arm, Tool[] apart) ToolsFor() => ToolsFor(material.ToString());

        static string IdOf(Tool t) => t.plant != null ? "buy-" + t.name : t.closed ? "closed-" + t.name : t.mark ? "tool-Gravar" : t.cell == MachineKind.Jato ? "kind-jet" : t.cell == MachineKind.Plastico ? "kind-plastic" : t.cell == MachineKind.Diamante ? "kind-core" : t.type switch { ToolType.Molde => t.through ? "kind-through" : "kind-furnace", ToolType.Junta => "kind-join", _ => "tool-" + t.type };

        /// <summary>O forno, a montagem e a pintura são máquinas à parte; as outras ferramentas vão para o braço.</summary>
        /// <summary>Mais um corte na mesma chapa, ou mais um furo.</summary>
        void MoreGlass()
        {
            if (Draft.steps.Count >= MachineBlueprint.MaxSteps) { game.hud.Toast($"Uma máquina leva até {MachineBlueprint.MaxSteps} passos.", true); return; }
            Do(InsertGlass);
        }

        void PickTool(Tool t)
        {
            if (t.closed) { game.hud.Toast(t.about + ". Ainda não abriu.", true); return; }
            if (t.plant is PlantKind ready)
            {
                // Sai-se da Oficina para a pôr no chão. O desenho que estiver a meio não se guarda.
                if (undo.Count > 0 && Draft.steps.Count > 0 && !Sure("plant" + ready, "Esta máquina compra-se pronta. O desenho que tens aqui não fica guardado. Clica outra vez para sair.")) return;
                game.CloseWorkshop(null);
                game.build.StartPlant(ready);
                return;
            }
            var kind = t.cell != MachineKind.Braço ? t.cell : t.type == ToolType.Molde ? MachineKind.Forno : t.type == ToolType.Junta ? MachineKind.Montagem : t.type == ToolType.Tinta ? MachineKind.Pintura : MachineKind.Braço;
            bool other = kind != Draft.Kind;
            if (other && Draft.steps.Count > 0 && !Sure("kind" + t.type, $"{(kind == MachineKind.Braço ? Draft.IsBooth ? "A cabine só pinta: não leva outras ferramentas." : "Essa ferramenta é de outra máquina." : kind == MachineKind.Pintura ? "Pintar é uma máquina à parte." : t.name + " é outra máquina.")} Clica outra vez para trocar.")) return;
            if (!other) (adding, folded) = (false, false);
            // Os dois fornos fazem o mesmo: trocar de um para o outro não perde o molde.
            if (!other && kind == MachineKind.Forno && t.through != Draft.IsThrough) { Do(() => Draft.steps[0].through = t.through); return; }
            if (!other && kind != MachineKind.Braço && t.cell is MachineKind.Braço or MachineKind.Plastico) { Select(0); return; }
            if (!other && Draft.steps.Count >= MachineBlueprint.MaxSteps) { game.hud.Toast($"Uma máquina leva até {MachineBlueprint.MaxSteps} passos.", true); return; }
            (adding, folded) = (false, false);
            Do(() => { SetKind(kind); if (kind == MachineKind.Forno) Draft.steps[0].through = t.through; if (kind == MachineKind.Braço) Insert(t.type, t.mark); else if (!other) InsertGlass(); });
        }

        /// <summary>Com erros, o primeiro clique mostra o passo errado e o segundo guarda na mesma.</summary>
        void Place() { stay = false; Finish(); }

        /// <summary>Guarda sem sair da Oficina.</summary>
        internal void PressKeep() { stay = true; Finish(); }
        bool stay;

        void Finish()
        {
            if (Draft.steps.Count == 0) { game.hud.Toast("Escolhe primeiro uma ferramenta.", true); return; }
            int bad = wrong.FindIndex(w => w != null);
            if (bad >= 0 && once != "place")
            {
                Select(bad);
                Sure("place", $"Passo {bad + 1}: {wrong[bad].Substring(0, 1).ToLower()}{wrong[bad].Substring(1)}. Clica outra vez para guardar assim.");
                return;
            }
            if (PairChanged || Placed > 1 && from != null && game.grid.entities.Contains(from)) { asking = true; once = null; game.hud.ClearToast(); adding = false; BuildPanels(); return; }
            Save(null);
        }

        /// <param name="only">Muda só esta máquina, que fica com um desenho à parte. Null muda todas as iguais.</param>
        internal void Save(Machine only)
        {
            var b = Draft.IsBooth ? MachineBlueprint.Booth(Draft.steps[0].color, Draft.steps[0].faces) : Draft.Clone(false);
            if (string.IsNullOrWhiteSpace(b.name)) b.name = "Máquina sem nome";
            // As duas peças que estão à vista passam a ser as dela, mesmo sem se ter escolhido outras.
            if (b.IsAssembler && !TakesAll) b.pair = Own().ConvertAll(p => p.Clone());
            if (b.Shapes && (IsNew || b.IsGlass || opened != (form, material, glassFrom, afterFrom, afterOut)))
                (b.rawForm, b.rawOf, b.glass, b.after, b.afterOut) = (material == Substance.Vidro && Sheet_ ? RawForm.Chapa : form, material, material == Substance.Vidro || PairPart.Makes(glassFrom, material) ? glassFrom?.id : null, afterFrom?.id, afterFrom != null ? afterOut : 0);
            if (!stay) { game.CloseWorkshop(b, only); return; }
            game.hud.Toast("Guardado.", false);
            var kept = game.Keep(b, only, false);
            // Pode ter ficado como máquina à parte: daqui em diante é essa que se desenha, também ao voltar atrás.
            foreach (var x in undo.Concat(redo)) if (x.draft.id == Draft.id) x.draft.id = kept.id;
            (Draft.id, Draft.name, Draft.rawForm, Draft.rawOf, Draft.glass, Draft.after, Draft.afterOut) = (kept.id, kept.name, kept.rawForm, kept.rawOf, kept.glass, kept.after, kept.afterOut);
            Draft.pair = kept.pair.ConvertAll(p => p.Clone());
            if (from != null && from.bp.id != kept.id) from = null;
            opened = (form, material, glassFrom, afterFrom, afterOut);
            origin = Now();
            pop = Pop.None;
            asking = false;
            once = null;
            BuildPanels();
        }

        // ---------- Teclas e pegas ----------

        void TickUi(Mouse mouse)
        {
            foreach (var a in sync) a();
            // As imagens dos passos só se refazem quando se larga o rato.
            if (stale && (mouse == null || !mouse.leftButton.isPressed) && Time.unscaledTime - changedAt > 0.2f) { stale = false; BuildHead(); BuildBar(); }
            if (game.hud.Typing) typedAt = Time.unscaledTime;
            var kb = Keyboard.current;
            // O Enter que acaba de escrever um número ou o nome não coloca a máquina.
            if (kb == null || Time.unscaledTime - typedAt < 0.15f) return;
            bool Hit(Key k) => kb[k].wasPressedThisFrame;
            if (Hit(Key.Space)) { ToggleTest(); return; }
            if (Hit(Key.Escape))
            {
                if (Testing) ToggleTest(); else if (asking || pop != Pop.None) { Calm(); BuildPanels(); }
                else if (adding || markPanel && Marking) { adding = markPanel = false; BuildPanels(); }
                else if (openArea != null && Open_ == Sheet.Options) { openArea = null; BuildStrip(); }
                else if (Open_ == Sheet.Other) { other = false; if (Draft.IsAssembler) pickTab = PickTab.Genéricas; BuildPanels(); }
                else if (pick > 0) Pick(0);
                return;
            }
            if (Testing || asking) return;
            if (kb.ctrlKey.isPressed)
            {
                if (Hit(Key.S)) { if (Draft.steps.Count > 0 && !Draft.IsBooth) PressKeep(); }
                else if (Hit(Key.D)) CopyStep(Selected);
                else if (Hit(Key.Z)) Back(undo, redo); else if (Hit(Key.Y)) Back(redo, undo);
                return;
            }
            if ((Hit(Key.X) || Hit(Key.Delete)) && Selected >= 0) { RemoveStep(Selected); return; }
            if (Hit(Key.Enter) || Hit(Key.NumpadEnter)) { Place(); return; }
            var (arm, apart) = ToolsFor();
            for (int i = 0; i < 10 && i < arm.Length + apart.Length; i++) if (Hit(Key.Digit1 + i)) { PickTool(i < arm.Length ? arm[i] : apart[i - arm.Length]); return; }
        }

        VisualElement Handle(string cls, string icon, string say, Action<Vector2, bool> drag)
        {
            var h = Ui.Box("handle", cls);
            h.name = "handle-" + cls;
            h.tooltip = say + ". Com Shift, passos mais finos";
            h.Add(new Icon(icon, 21));
            bool moved = false;
            h.RegisterCallback<PointerDownEvent>(e => { moved = false; Grab(e.position); h.CapturePointer(e.pointerId); e.StopPropagation(); });
            h.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!h.HasPointerCapture(e.pointerId)) return;
                if (!moved) Mark();
                moved = true;
                Vector2 at = e.position;
                bool fine = e.shiftKey;
                follow = () => drag(at, fine);
            });
            h.RegisterCallback<PointerUpEvent>(e =>
            {
                if (!h.HasPointerCapture(e.pointerId)) return;
                Follow();
                h.ReleasePointer(e.pointerId);
                says.style.display = DisplayStyle.None;
                if (moved) Changed(true);
            });
            return h;
        }

        /// <summary>O valor ao lado do rato, enquanto se arrasta uma pega.</summary>
        void Say(Vector2 at, string text)
        {
            says.text = text;
            says.style.display = DisplayStyle.Flex;
            says.style.left = at.x + 26;
            says.style.top = at.y - 44;
        }

        /// <summary>Uma pega está a ser arrastada.</summary>
        public bool DraggingHandle => Pulling || moveHandle.HasPointerCapture(PointerId.mousePointerId) || aimHandle.HasPointerCapture(PointerId.mousePointerId) || markTurn.HasPointerCapture(PointerId.mousePointerId) || dragDot >= 0;
    }
}
