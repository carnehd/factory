using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>A página da Oficina: passos em cima, pedido e resultado à direita, ferramentas e opções em baixo. Folha em Conceitos/ux/folha-oficina.md.</summary>
    public sealed partial class Workshop
    {
        enum Pop { None, Colour, Copy }

        VisualElement ui, head, tabs, popBox, film, filmBox, filmPlace, orderCard, orderFill, facts, drawing, bottom, notice, bar, handles, moveHandle, aimHandle;
        Label match, share, orderPrice, says;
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

        sealed class Before { public MachineBlueprint draft; public Substance material; public RawForm form; public MachineBlueprint glass, after; public int which, selected; }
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
            if (d.id == Draft.id) d.name = Draft.name;
            (Draft, material, form, glassFrom, afterFrom, afterOut, Selected) = (d, p.material, p.form, p.glass, p.after, p.which, p.selected);
            Calm();
            Changed(true);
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

        // ---------- Montar a página ----------

        public void BuildUi(VisualElement root)
        {
            ui = Ui.Box("workshop", "dk");
            ui.style.display = DisplayStyle.None;
            root.Insert(0, ui);
            BuildSketch(root);

            BuildDims();
            handles = Ui.Box("handles");
            handles.Add(moveHandle = Handle("move", "move", "Mover", DragMove));
            handles.Add(aimHandle = Handle("aim", "rot", "Inclinar", DragAim));
            handles.Add(says = Ui.Text("", "ws-says"));
            says.style.display = DisplayStyle.None;
            ui.Add(handles);

            BuildPairUi();
            BuildOptions();
            ui.Add(head = Ui.Box("ws-head"));
            ui.Add(tabs = Ui.Box("panel", "dk", "ws-tabs"));
            ui.Add(popBox = Ui.Box("panel", "dk", "ws-pop"));

            var place = filmPlace = Ui.Box("ws-film-place");
            // O nome ficou mais largo com o botão de guardar.
            place.style.left = 508;
            filmBox = Ui.Box("panel", "dk", "ws-film");
            film = Ui.Box("ws-film-row");
            place.RegisterCallback<GeometryChangedEvent>(_ => FitFilm());
            // Na caixa e não na lista: a lista larga o rato assim que se levanta o botão.
            filmBox.RegisterCallback<PointerDownEvent>(GrabFrame);
            filmBox.RegisterCallback<PointerMoveEvent>(DragFrame);
            filmBox.RegisterCallback<PointerUpEvent>(DropFrame);
            // Se o rato se perder a meio, tudo volta ao sítio.
            filmBox.RegisterCallback<PointerCaptureOutEvent>(_ => { if (grabbed < -1) return; grabbed = -2; if (held != null) BuildFilm(); });
            filmBox.Add(film);
            place.Add(filmBox);
            ui.Add(place);

            orderCard = Ui.Box("panel", "dk", "ws-order-card");
            orderCard.name = "ws-order";
            var picture = Ui.Box("ws-order-pic");
            picture.style.backgroundImage = Background.FromRenderTexture(game.hud.OrderImage);
            orderCard.Add(picture);
            orderCard.Add(orderPrice = Ui.Text("", "ws-order-price"));
            orderCard.Add(match = Ui.Text("", "match"));
            orderCard.Add(share = Ui.Text("", "ws-share"));
            var track = Ui.Box("ws-track");
            track.Add(orderFill = Ui.Box("ws-fill"));
            track.Add(Ui.Box("ws-limit"));
            orderCard.Add(track);
            ui.Add(orderCard);
            ui.Add(facts = Ui.Box("panel", "dk", "ws-facts"));
            BuildWanted();
            ui.Add(drawing = Ui.Box("panel", "dk", "ws-drawing"));

            bottom = Ui.Box("ws-bottom");
            bottom.Add(bar = Ui.Box("panel", "dk", "bar", "ws-bar"));
            ui.Add(bottom);
            picker = Ui.Box("panel", "dk", "ws-picker");
            picker.style.display = DisplayStyle.None;
            ui.Add(picker);
            // Num ecrã muito largo e baixo, o quadro de desenho não cabe por baixo do resultado: passa para o lado.
            ui.RegisterCallback<GeometryChangedEvent>(_ => ui.EnableInClassList("flat", ui.layout.height < 880));
        }

        void BuildPanels()
        {
            stale = false;
            BuildHead();
            BuildFilm();
            BuildStrip();
            BuildBar();
        }

        // ---------- Em cima: nome e desenhos ----------

        void BuildHead()
        {
            head.Clear();
            void Small(VisualElement to, string id, string icon, string say, Action click, bool can = true)
            {
                var b = Ui.IconButton(icon, null, click, 19, "ws-small");
                b.name = id;
                b.tooltip = say;
                b.SetEnabled(can);
                to.Add(b);
            }
            var leave = Ui.Box("panel", "dk", "ws-box");
            Small(leave, "ws-exit", "x", "Sair. O que ainda não guardaste perde-se", () => game.CloseWorkshop(null));
            head.Add(leave);

            var box = Ui.Box("panel", "dk", "ws-box");
            var colour = Ui.Button("", () => { pop = pop == Pop.Colour ? Pop.None : Pop.Colour; BuildHead(); }, "ws-small");
            colour.name = "ws-colour";
            colour.tooltip = "Cor da máquina";
            colour.SetEnabled(!Draft.IsBooth);
            var dot = Ui.Box("ws-dot");
            dot.style.backgroundColor = Pal.Get(Pal.MachineColors[Draft.color]);
            colour.Add(dot);
            box.Add(colour);
            var (title, edition) = Edition.Split(Draft.name);
            edition = Mathf.Max(1, edition);
            nameField = new TextField { maxLength = 28, value = title, name = "ws-name" };
            nameField.style.width = 152;
            Button version = null;
            void Number(int n)
            {
                edition = Mathf.Clamp(n, 1, Edition.Last);
                Draft.name = Edition.Join(nameField.value, edition);
                version.text = "v" + edition;
            }
            version = Ui.Button("v" + edition, () => Number(edition + 1), "ws-tab");
            version.name = "ws-version";
            version.tooltip = "Versão desta máquina: clica para subir, botão direito para descer";
            version.style.width = StyleKeyword.Auto;
            version.style.minWidth = 34;
            version.style.marginRight = 6;
            version.style.display = Draft.IsBooth ? DisplayStyle.None : DisplayStyle.Flex;
            version.RegisterCallback<PointerDownEvent>(e => { if (e.button == 1) Number(edition - 1); });
            nameField.tooltip = "Nome da máquina: clica e escreve";
            nameField.AddToClassList("name");
            // Quem escrever a versão no fim do nome também a muda.
            nameField.RegisterValueChangedCallback(e =>
            {
                var (typed, n) = Edition.Split(e.newValue);
                if (n > 0) { edition = n; Draft.name = Edition.Join(typed, n); version.text = "v" + n; }
                else Number(edition);
            });
            nameField.RegisterCallback<FocusOutEvent>(e => nameField.SetValueWithoutNotify(Edition.Split(nameField.value).name));
            nameField.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter) nameField.Blur(); }, TrickleDown.TrickleDown);
            nameField.SetEnabled(!Draft.IsBooth);
            box.Add(nameField);
            box.Add(version);
            bool any = Draft.steps.Count > 0;
            Small(box, "ws-keep", "save", "Guardar e continuar aqui (Ctrl+S)", PressKeep, any && !Draft.IsBooth);
            Small(box, "ws-undo", "undo", "Voltar atrás (Ctrl+Z)", () => Back(undo, redo), undo.Count > 0);
            Small(box, "ws-redo", "redo", "Refazer (Ctrl+Y)", () => Back(redo, undo), redo.Count > 0);
            Small(box, "ws-copy", "copy", "Fazer outra máquina a partir desta, neste ou noutro material", PressCopy, any && !Draft.IsBooth);
            Small(box, "ws-delete", "trash", IsNew ? "Tirar todos os passos" : "Apagar este desenho", PressDelete, any || !IsNew);
            head.Add(box);

            int placed = Placed;
            tabs.Clear();
            tabs.style.display = any ? DisplayStyle.Flex : DisplayStyle.None;
            tabs.Add(Ui.Text("Desenhos", "muted"));
            tabs.Add(Ui.Button("1", () => { }, "ws-tab", "on"));
            var more = Ui.IconButton("plus", null, () => Closed("Vários desenhos na mesma máquina"), 13, "ws-tab", "closed");
            more.tooltip = "Vários desenhos na mesma máquina: ainda não abriu";
            tabs.Add(more);
            tabs.Add(Ui.Text(IsNew ? "Nova" : placed == 0 ? "Por colocar" : placed + " na fábrica", "muted", "ws-placed"));

            popBox.Clear();
            popBox.style.display = pop == Pop.None ? DisplayStyle.None : DisplayStyle.Flex;
            if (pop == Pop.Colour)
                for (int i = 0; i < Pal.MachineColors.Length; i++)
                {
                    int c = i;
                    var b = Ui.Button("", () => { pop = Pop.None; Do(() => Draft.color = c); }, "ws-round");
                    b.name = "ws-colour-" + i;
                    b.style.backgroundColor = Pal.Get(Pal.MachineColors[i]);
                    b.EnableInClassList("on", Draft.color == i);
                    popBox.Add(b);
                }
            else if (pop == Pop.Copy)
            {
                popBox.Add(Ui.Text("Copiar para", "muted"));
                foreach (var m in Materials)
                {
                    var mm = m;
                    var b = Ui.Button("", () => Copy(mm), "ws-round");
                    b.name = "ws-copy-" + m;
                    b.tooltip = m.ToString();
                    b.style.backgroundColor = ColourOf(m);
                    b.EnableInClassList("on", material == m);
                    popBox.Add(b);
                }
            }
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
            string k = Draft.IsFurnace ? "areia" : afterFrom != null ? "de" + PairPart.FinalKey(afterFrom, game.library) + "#" + afterOut : material == Substance.Vidro && !Sheet ? "vidro" + (glassFrom != null ? glassFrom.steps[0] : plainMold).Key() : Raw.ToString();
            for (int n = 0; n <= i; n++) k += "/" + Draft.steps[n].Key();
            return k;
        }

        void BuildFilm()
        {
            film.Clear();
            held = null;
            film.style.width = StyleKeyword.Auto;
            for (int i = -1; i < Draft.steps.Count; i++)
            {
                int n = i;
                // O quadro não trata do clique: é a fila que sabe se foi um clique ou se se arrastou.
                var f = Ui.Button("", null, "ws-frame");
                f.clickable = null;
                f.name = "ws-frame-" + i;
                f.userData = i;
                f.tooltip = i < 0 ? Draft.IsAssembler ? "As duas peças: clica para escolher a 1" : "A peça que entra" : $"{i + 1}. {Describe(Draft.steps[i])}" + (Draft.steps.Count > 1 ? ". Arrasta para mudar a ordem" : "");
                // A imagem tira-se à peça que houver nessa altura: as de antes já foram deitadas fora.
                var pic = game.hud.Thumbs.Picture("ws-" + (i + 1), ShapeKey(i), t =>
                {
                    if (!IsOpen || n >= Draft.steps.Count || !(ShapeAt(n) is PartShape s)) return;
                    Kit.Show("Peça", t, UnityEngine.Object.Instantiate(s.Mesh), Mats.ForShape(s));
                }, -32, 26, 0.86f);
                pic.AddToClassList("ws-frame-pic");
                f.Add(pic);
                var tag = Ui.Box("ws-frame-tag");
                tag.Add(new Icon(i < 0 ? "box" : Hud.ToolIcon(Draft.steps[i]), 14));
                if (i >= 0) tag.Add(Ui.Text((i + 1).ToString()));
                f.Add(tag);
                if (i >= 0)
                {
                    var off = Ui.IconButton("x", null, () => RemoveStep(n), 11, "ws-off");
                    off.name = "ws-off-" + i;
                    off.tooltip = "Tirar este passo (X)";
                    f.Add(off);
                    // O forno, a montagem e a pintura têm um só passo.
                    if (Draft.Shapes)
                    {
                        var twin = Ui.IconButton("copy", null, () => CopyStep(n), 12, "ws-off");
                        twin.name = "ws-twin-" + i;
                        twin.tooltip = "Copiar este passo (Ctrl+D)";
                        // Está sempre à vista no passo escolhido, e a cruz só com o rato em cima.
                        twin.style.opacity = 1;
                        twin.style.backgroundColor = (Color)new Color32(47, 125, 209, 255);
                        twin.AddToClassList("ws-twin");
                        f.Add(twin);
                    }
                    f.EnableInClassList("wrong", wrong[i] != null);
                }
                f.EnableInClassList("on", i == Selected);
                film.Add(f);
            }
            FitFilm();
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

        /// <summary>A fila nunca desliza: com muitos passos, os quadros estreitam todos por igual até caberem entre o nome e o pedido.</summary>
        void FitFilm()
        {
            float room = filmPlace.layout.width;
            int n = film.childCount;
            if (n == 0 || float.IsNaN(room) || room <= 0) return;
            const float around = 14, gap = 3;
            float w = Mathf.Min(94, Mathf.Floor((room - around - gap * (n - 1)) / n));
            foreach (var f in film.Children())
            {
                f.style.width = w;
                // Por baixo da cruz; num quadro estreito, ao lado dela.
                if (f.Q(null, "ws-twin") is not VisualElement twin) continue;
                twin.style.top = w < 46 ? 21 : w < 76 ? 44 : 46;
                twin.style.right = w < 46 ? 0 : w < 76 ? StyleKeyword.Auto : 2;
                twin.style.left = w >= 46 && w < 76 ? 0 : StyleKeyword.Auto;
            }
            filmBox.EnableInClassList("narrow", w < 76);
            filmBox.EnableInClassList("thin", w < 46);
        }

        int grabbed = -2, dropAt;
        /// <summary>O quadro que se leva na mão, e por onde se pegou nele.</summary>
        VisualElement held;
        float grabX, holdX;

        int FrameAt(float x)
        {
            foreach (var f in film.Children()) if (x >= f.worldBound.xMin - 3 && x <= f.worldBound.xMax + 3) return (int)f.userData;
            return -2;
        }

        void GrabFrame(PointerDownEvent e)
        {
            for (var t = e.target as VisualElement; t != null && t != filmBox; t = t.parent) if (t.ClassListContains("ws-off")) return;
            if (e.button != 0 || (grabbed = FrameAt(e.position.x)) < -1) return;
            grabX = e.position.x;
            filmBox.CapturePointer(e.pointerId);
            e.StopPropagation();
        }

        void DragFrame(PointerMoveEvent e)
        {
            if (!filmBox.HasPointerCapture(e.pointerId) || grabbed < 0) return;
            if (held == null)
            {
                // Um clique com a mão a tremer não é arrastar.
                if (Draft.steps.Count < 2 || Mathf.Abs(e.position.x - grabX) < 6) return;
                Lift(film[grabbed + 1]);
            }
            float slot = held.layout.width + 3;
            float x = Mathf.Clamp(e.position.x - film.worldBound.xMin - holdX, 0, slot * Draft.steps.Count);
            held.style.left = x;
            int to = Mathf.Clamp(Mathf.RoundToInt(x / slot) - 1, 0, Draft.steps.Count - 1);
            if (to != dropAt) MakeRoom(to, slot, true);
        }

        /// <summary>O quadro sai da fila e fica na mão. O lugar dele continua vago.</summary>
        void Lift(VisualElement f)
        {
            float slot = f.layout.width + 3;
            holdX = grabX - f.worldBound.xMin;
            film.style.width = film.layout.width;
            held = f;
            f.style.position = UnityEngine.UIElements.Position.Absolute;
            f.style.top = -5;
            f.style.scale = new Vector2(1.08f, 1.08f);
            f.style.borderTopColor = f.style.borderBottomColor = f.style.borderLeftColor = f.style.borderRightColor = Color.white;
            foreach (var b in f.Query(null, "ws-off").ToList()) b.style.visibility = Visibility.Hidden;
            f.BringToFront();
            MakeRoom(grabbed, slot, false);
        }

        /// <summary>Os outros chegam-se para o lado, e os números já são os que vão ficar.</summary>
        void MakeRoom(int to, float slot, bool slide)
        {
            dropAt = to;
            int at = -1;
            foreach (var f in film.Children())
            {
                if (f == held) continue;
                if (slide)
                {
                    f.style.transitionProperty = new List<StylePropertyName> { "translate" };
                    f.style.transitionDuration = new List<TimeValue> { new TimeValue(110, TimeUnit.Millisecond) };
                }
                bool after = at >= to;
                f.style.translate = new Translate(after ? slot : 0, 0);
                if (at >= 0) f.Q(null, "ws-frame-tag").Q<Label>().text = (at + (after ? 2 : 1)).ToString();
                at++;
            }
            held.Q(null, "ws-frame-tag").Q<Label>().text = (to + 1).ToString();
        }

        void DropFrame(PointerUpEvent e)
        {
            if (!filmBox.HasPointerCapture(e.pointerId)) return;
            int went = grabbed, to = dropAt;
            bool carried = held != null;
            grabbed = -2;
            filmBox.ReleasePointer(e.pointerId);
            if (carried && to != went)
            {
                Mark();
                var s = Draft.steps[went];
                Draft.steps.RemoveAt(went);
                Draft.steps.Insert(to, s);
                Selected = to;
            }
            else if (!carried) Go(went);
            Changed(true);
            // Um passo que já é um desenho abre no ecrã dele.
            if (!carried && went >= 0) OpenSketch();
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
            if (joint != null && !joint.Ok) wrong[0] = char.ToUpper(joint.problem[0]) + joint.problem.Substring(1).TrimEnd('.');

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
            match.text = name;
            match.EnableInClassList("good", Serves || shaped);
            share.text = counts ? Mathf.FloorToInt(best * 100) + "%" : "";
            match.EnableInClassList("alone", !counts);
            orderFill.style.width = Length.Percent(Serves && !counts ? 100 : best * 100);
            orderPrice.text = Ui.Euro(o.price);
            orderCard.EnableInClassList("serves", Serves);
            ShowFacts(final);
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
            if (b.IsAssembler) return b.pair.Sum(p => p.from == PairFrom.Máquina ? RawCost(game.library.Find(p.machine), deep + 1)
                : p.from == PairFrom.Pedido ? game.orders.Find(p.order)?.partRaws is RawKind[] raws && p.index < raws.Length ? Balance.RawPrice(raws[p.index]) : 0 : Balance.RawPrice(new RawKind(p.form, p.material)));
            return game.library.After(b) is MachineBlueprint before ? RawCost(before, deep + 1) : Balance.RawPrice(b.rawOf == Substance.Vidro && b.glass != MachineBlueprint.Bought ? RawKind.Sand : new RawKind(b.rawForm, b.rawOf));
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
                r.Add(Ui.Text(any ? value : "–", "ws-fact-value"));
                facts.Add(r);
            }
            float time = Draft.CycleTime(Draft.IsAssembler ? Substance.Madeira : TestPiece().substance, Draft.IsGlass ? TestPiece() : null);
            Row("time", "Tempo", time.ToString("0.0", pt) + " s", $"{(Draft.Nests ? "Corta" : "Faz")} {Mathf.Max(1, Mathf.FloorToInt(60 / time))} {(Draft.Nests ? "chapas" : "peças")} por minuto");
            if (!Draft.IsAssembler)
            {
                // O material ao preço do armazém, sem desconto, e a luz e a água do tempo que a máquina leva.
                double day = Accounts.DaySteps * (double)Game.SimStep, running = Draft.IsFurnace ? Balance.OvenLight + Balance.OvenWater : Draft.IsGlass ? Balance.GlassLight + Balance.GlassWater : Balance.MachineLight;
                double cost = (Draft.IsFurnace ? Balance.RawPrice(RawKind.Sand) : afterFrom != null ? RawCost(afterFrom, 0) : Balance.RawPrice(Raw)) + running * time / day;
                Row("coin", "Custo", cost.ToString("0.00", pt) + " €", Draft.IsFurnace ? "Areia, luz e água de cada peça" : Draft.IsGlass ? "Vidro, luz e água de cada chapa" : "Material e luz de cada peça");
            }
            if (Draft.Shapes)
            {
                float kept = !Draft.Nests ? final.volume : Draft.sheet == Offcut.Lixo || chain.Count == 0 ? 0 : chain[chain.Count - 1].result.main.volume;
                for (int i = 0; i < chain.Count; i++) if (chain[i].result.offcut != null && Draft.steps[i].offcut != Offcut.Lixo) kept += chain[i].result.offcut.volume;
                Row("trash", "Perde", Mathf.RoundToInt(Mathf.Clamp01(1 - kept / TestPiece().volume) * 100) + "%", "Material de cada peça que vai para o lixo");
                Row("list", "Passos", $"{Draft.steps.Count} de {MachineBlueprint.MaxSteps}", $"Uma máquina leva até {MachineBlueprint.MaxSteps} passos");
                Row("grid", "Ocupa", Draft.IsGlass ? "9 células" : "2 células", Draft.IsGlass ? "Espaço na fábrica: 3 por 3 células" : "Espaço na fábrica");
            }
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
            coil = Later("coil", "Enrolar", "Enrolar põe fio de cobre à volta da peça"), sand = Has(ToolType.Lixa, "Lixar"),
            deburr = Later("deburr", "Rebarbar", "Rebarbar tira as arestas vivas que o corte deixa no metal"), polish = Has(ToolType.Polir), polishLater = Later("polish", "Polir", "Polir deixa a peça a brilhar"),
            engrave = new Tool { type = ToolType.Fresa, icon = "engrave", name = "Gravar", mark = true }, engraveLater = Later("engrave", "Gravar", "Gravar marca letras e desenhos na peça"),
            roll = Later("roll", "Calandra", "A calandra enrola chapas em tubos, cones e arcos"), cold = Later("cold", "Arrefecer", "Arrefece a peça que vem do forno"),
            plastic = Later("plastic", "Forno de\u00a0plástico", "O forno de plástico derrete o plástico e molda-o"), bigMould = Later("bigmould", "Molde grande", "O molde grande faz peças grandes de plástico, numa passagem de 3 células"),
            recycle = Later("recycle", "Reciclar", "Reciclar derrete as sobras e devolve metade do material"),
            coolGlass = new Tool { icon = "cold", name = "Arrefecer", plant = PlantKind.Arrefecer }, crush = new Tool { icon = "recycle", name = "Reciclar", plant = PlantKind.Reciclar }, rail = Later("rail", "Carris", "O robô em carris anda ao longo da linha e chega a peças compridas");

        /// <summary>
        /// As ferramentas que fazem sentido para um material: as do braço e as que são uma máquina à parte, incluindo as que ainda não abriram.
        /// Só decide o que se pode juntar de novo: um desenho com outra ferramenta abre, edita-se e trabalha na mesma.
        /// O cobre e o plástico ainda não se escolhem; as listas deles já estão prontas.
        /// </summary>
        static (Tool[] arm, Tool[] apart) ToolsFor(string stuff) => stuff switch
        {
            "Madeira" => (new[] { blade, drill, mill, lathe, sand, turner, engraveLater }, new[] { paint, joinTool, rail }),
            "Vidro" => (new[] { turner, polish, engrave }, new[] { oven, ovenThrough, jetTool, coreTool, paint, joinTool, coolGlass, crush }),
            "Cobre" => (new[] { blade, drill, press, turner, bendLater, coil, deburr, polishLater, engraveLater }, new[] { paint, joinTool, roll, recycle }),
            "Plástico" => (new[] { blade, drill, turner, engraveLater }, new[] { plastic, bigMould, jetTool, paint, joinTool, cold, recycle }),
            // Ferro e alumínio.
            _ => (new[] { blade, drill, mill, lathe, press, turner, bend, deburr, polish, engrave }, new[] { paint, joinTool, roll, rail, recycle })
        };
        (Tool[] arm, Tool[] apart) ToolsFor() => ToolsFor(material.ToString());

        static string IdOf(Tool t) => t.plant != null ? "buy-" + t.name : t.closed ? "closed-" + t.name : t.mark ? "tool-Gravar" : t.cell == MachineKind.Jato ? "kind-jet" : t.cell == MachineKind.Diamante ? "kind-core" : t.type switch { ToolType.Molde => t.through ? "kind-through" : "kind-furnace", ToolType.Junta => "kind-join", _ => "tool-" + t.type };

        void BuildBar()
        {
            bar.Clear();
            VisualElement into = bar;
            Button Big(string id, string icon, string name, Action click, params string[] classes)
            {
                var b = Ui.Button("", click, "bar-button");
                foreach (var c in classes) b.AddToClassList(c);
                b.name = id;
                // Um nome com duas palavras parte em duas linhas, com o ícone mais pequeno: o botão não alarga.
                bool two = name.IndexOf(' ') > 0 && Array.IndexOf(classes, "ws-tool") >= 0;
                if (icon != null) b.Add(new Icon(icon, two ? 21 : 27));
                b.Add(Ui.Text(two ? name.Replace(' ', '\n') : name, "bar-name"));
                into.Add(b);
                return b;
            }
            void Group(string icon, string name)
            {
                var box = Ui.Box("ws-bar-group");
                var title = Ui.Box("ws-bar-title");
                title.Add(new Icon(icon, 13));
                title.Add(Ui.Text(name));
                box.Add(title);
                box.Add(into = Ui.Box("ws-bar-row"));
                bar.Add(box);
            }
            if (Testing)
            {
                Big("ws-test", "pause", "Parar", ToggleTest, "blue");
                bar.Add(Ui.Box("rule"));
                foreach (float r in Rates)
                {
                    var b = Big("ws-rate-" + Mathf.RoundToInt(r * 100), null, r == 1 ? "Normal" : r == 0.5f ? "Metade" : r == 0.25f ? "Lenta" : "Muito lenta", () => { rate = r; BuildBar(); }, "ws-rate");
                    b.Insert(0, Ui.Text(r.ToString("0.##", pt) + "×", "ws-rate-value"));
                    b.tooltip = "Velocidade da animação, só neste teste";
                    b.EnableInClassList("on", rate == r);
                }
                return;
            }
            int n = Placed;
            if (asking)
            {
                if (PairChanged)
                {
                    var tell = Ui.Box("ws-changes");
                    tell.name = "ws-changes";
                    tell.Add(new Icon("warn", 22));
                    var text = Ui.Box("ws-changes-text");
                    text.Add(Ui.Text("Passa a aceitar " + Accepts, "ws-changes-name"));
                    text.Add(Ui.Text("As peças de outro material deixam de servir", "muted"));
                    tell.Add(text);
                    bar.Add(tell);
                }
                else bar.Add(Ui.Text("Mudar", "muted", "ws-ask"));
                bool one = n > 1 && from != null && game.grid.entities.Contains(from);
                if (one) Big("ws-one", "arm", "Só esta", () => Save(from), "primary", "ws-save");
                Big("ws-all", n > 1 ? "copy" : "check", n > 1 ? $"As {n} iguais" : "Guardar", () => Save(null), "primary", "ws-save");
                Big("ws-back", "x", "Voltar", () => { asking = false; BuildBar(); });
                return;
            }
            Group("box", "Peça");
            bool pair = Draft.IsAssembler;
            var mat = Big("ws-material", null, pair ? "Duas peças" : afterFrom != null && !Draft.IsFurnace ? afterFrom.name : material.ToString(), () => { if (!pair) Select(-1); else Pick(pick > 0 ? 0 : 1); });
            if (pair)
            {
                var both = Ui.Box("ws-both");
                for (int i = 0; i < 2; i++) both.Add(Ball(ColourOf(PairShape(i).substance)));
                both[1].style.marginLeft = -14;
                mat.Insert(0, both);
            }
            else mat.Insert(0, Ball(ColourOf(material)));
            mat.EnableInClassList("ws-from", !pair && afterFrom != null);
            mat.tooltip = pair ? "As duas peças que se juntam" : afterFrom != null && !Draft.IsFurnace ? RealPiece.Is(afterFrom) ? "A peça que passa mesmo na fábrica" : $"{(afterOut > 0 == afterFrom.Nests ? "A peça" : "O resto")} que sai de {afterFrom.name}" : "Material e forma que entra";
            mat.EnableInClassList("on", pair ? pick > 0 : Selected < 0);
            var now = Selected >= 0 && Selected < Draft.steps.Count ? Draft.steps[Selected].type : (ToolType?)null;
            bool marks = now != null && Draft.steps[Selected].Marks;
            var (arm, apart) = ToolsFor();
            int key = 0;
            foreach (var list in new[] { arm, apart })
            {
                Group(list == arm ? "arm" : "factory", list == arm ? "Acessórios do braço" : "Máquinas");
                foreach (var t in list)
                {
                    var b = Big(IdOf(t), t.icon, t.name, () => PickTool(t), "ws-tool");
                    if (++key <= 10) b.Add(Ui.Text((key % 10).ToString(), "bar-key"));
                    b.EnableInClassList("on", !t.closed && t.plant == null && now == t.type && t.mark == marks && t.cell == Draft.cell && t.through == Draft.IsThrough);
                    if (t.type == ToolType.Molde && !t.closed && t.plant == null) b.tooltip = t.about;
                    if (t.closed) { b.AddToClassList("closed"); b.tooltip = t.about + ". Ainda não abriu"; b.Add(Padlock()); }
                    else if (t.plant is PlantKind ready) { b.tooltip = "Compra-se pronta: escolhes logo o sítio na fábrica"; b.Add(Ui.Text(Ui.Euro(GlassPlant.Price(ready)), "ws-more")); }
                    else b.Add(Ui.Text(t.type == ToolType.Tinta ? Ui.Euro(Balance.BoothPrice) : t.cell == MachineKind.Jato ? Ui.Euro(Balance.JetPrice) : t.cell == MachineKind.Diamante ? Ui.Euro(Balance.CorePrice) : "+" + Ui.Euro(t.mark ? Tools.EngraveCost : Tools.Cost(t.type)), "ws-more"));
                }
            }
            into = bar;
            bool any = Draft.steps.Count > 0;
            Big("ws-test", "play", "Testar", ToggleTest, "blue").EnableInClassList("waiting", !any);
            var save = Big("ws-save", "check", n > 0 ? "Guardar" : any ? "Colocar · " + Ui.Euro(Draft.Cost) : "Colocar", Place, "primary", "ws-save");
            save.tooltip = n == 0 ? "Guarda o desenho e fica na mão, pronta a pôr no chão" : n == 1 ? "Muda a máquina na fábrica" : $"Muda as {n} máquinas na fábrica";
            save.EnableInClassList("waiting", !any);
        }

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
            // Os dois fornos fazem o mesmo: trocar de um para o outro não perde o molde.
            if (!other && kind == MachineKind.Forno && t.through != Draft.IsThrough) { Do(() => Draft.steps[0].through = t.through); return; }
            if (!other && kind != MachineKind.Braço && t.cell == MachineKind.Braço) { Select(0); return; }
            if (!other && Draft.steps.Count >= MachineBlueprint.MaxSteps) { game.hud.Toast($"Uma máquina leva até {MachineBlueprint.MaxSteps} passos.", true); return; }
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
            if (PairChanged || Placed > 1 && from != null && game.grid.entities.Contains(from)) { asking = true; once = null; game.hud.ClearToast(); BuildBar(); return; }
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
                (b.rawForm, b.rawOf, b.glass, b.after, b.afterOut) = (material == Substance.Vidro && Sheet ? RawForm.Chapa : form, material, material == Substance.Vidro ? glassFrom?.id : null, afterFrom?.id, afterFrom != null ? afterOut : 0);
            if (!stay) { game.CloseWorkshop(b, only); return; }
            game.hud.Toast("Guardado.", false);
            var kept = game.Keep(b, only, false);
            // Pode ter ficado como máquina à parte: daqui em diante é essa que se desenha, também ao voltar atrás.
            foreach (var x in undo.Concat(redo)) if (x.draft.id == Draft.id) x.draft.id = kept.id;
            (Draft.id, Draft.name, Draft.rawForm, Draft.rawOf, Draft.glass, Draft.after, Draft.afterOut) = (kept.id, kept.name, kept.rawForm, kept.rawOf, kept.glass, kept.after, kept.afterOut);
            Draft.pair = kept.pair.ConvertAll(p => p.Clone());
            if (from != null && from.bp.id != kept.id) from = null;
            opened = (form, material, glassFrom, afterFrom, afterOut);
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
            if (stale && (mouse == null || !mouse.leftButton.isPressed) && Time.unscaledTime - changedAt > 0.2f) { stale = false; BuildHead(); BuildFilm(); }
            if (game.hud.Typing) typedAt = Time.unscaledTime;
            var kb = Keyboard.current;
            // O Enter que acaba de escrever um número ou o nome não coloca a máquina.
            if (kb == null || Time.unscaledTime - typedAt < 0.15f) return;
            bool Hit(Key k) => kb[k].wasPressedThisFrame;
            if (Hit(Key.Space)) { ToggleTest(); return; }
            if (Hit(Key.Escape))
            {
                if (Testing) ToggleTest(); else if (asking || pop != Pop.None) { Calm(); BuildHead(); BuildBar(); } else if (pick > 0) Pick(0);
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
            h.RegisterCallback<PointerDownEvent>(e => { moved = false; h.CapturePointer(e.pointerId); e.StopPropagation(); });
            h.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!h.HasPointerCapture(e.pointerId)) return;
                if (!moved) Mark();
                moved = true;
                drag(e.position, e.shiftKey);
            });
            h.RegisterCallback<PointerUpEvent>(e =>
            {
                if (!h.HasPointerCapture(e.pointerId)) return;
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
        public bool DraggingHandle => moveHandle.HasPointerCapture(PointerId.mousePointerId) || aimHandle.HasPointerCapture(PointerId.mousePointerId) || dragDot >= 0;
    }
}
