using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;
using H = Factory.Hud;

namespace Factory
{
    /// <summary>
    /// As opções do passo escolhido, em famílias sempre com o mesmo nome. Fazem-se todas aqui, e WorkshopDesk.cs decide quais ficam à vista e quais ficam em Mais.
    /// </summary>
    public sealed partial class Workshop
    {
        VisualElement optLeft, optMachine, optMiddle, optRight;

        // Cada número sabe ler o valor atual, para acompanhar o que se arrasta em 3D.
        readonly List<Action> sync = new List<Action>();

        // ---------- Famílias ----------

        string FamilyIcon(string name) => name switch
        {
            "Acessório" => Selected >= 0 && Selected < Draft.steps.Count ? Hud.ToolIcon(Draft.steps[Selected]) : "wrench",
            "Modo" => "gear", "Máquina" => "arm", "Peça deste corte" => "jet", "Curva" => "bend", "Garra" => "claw", "Resto da chapa" => "sheet", "Miolo do furo" => "corebit", "Caminho" => "pathLine", "Forma" => "curve", "Traço" => "pen", "Medidas" => "gauge", "Ângulo" => "bend", "Direção" => "rot", "Posição" => "move",
            "Nas estantes" => "shelf", _ => "box"
        };

        /// <summary>Uma linha de botões numa família. A família nasce com a primeira e a segunda junta-se por baixo.</summary>
        /// <param name="cols">Botões por linha no ecrã de desenho. Com 0 depende de quantos são.</param>
        VisualElement Family(VisualElement zone, string name, string detail = null, int cols = 0)
        {
            VisualElement box = null;
            foreach (var c in zone.Children()) if (c.name == "fam-" + name) box = c;
            if (box == null)
            {
                box = new VisualElement { name = "fam-" + name };
                (box.style.flexShrink, box.style.marginRight, box.style.marginBottom) = (0, D(26), D(10));
                var title = H.Say(detail ?? name, D(26), H.Faint);
                title.style.marginBottom = D(6);
                box.Add(title);
                zone.Add(box);
            }
            var row = Ui.Box("ws-group-row");
            (row.style.minHeight, row.style.marginRight, row.style.flexWrap, row.style.flexDirection, row.style.alignItems) = (0, 0, Wrap.NoWrap, FlexDirection.Row, Align.Center);
            row.userData = cols;
            box.Add(row);
            return row;
        }

        /// <summary>No ecrã de desenho: uma coluna de caixas, com os botões repartidos pela largura.</summary>
        static void Arrange(VisualElement zone, float room)
        {
            foreach (var box in zone.Children())
            {
                box.style.backgroundColor = H.Panel;
                H.Round(box, D(10));
                (box.style.marginRight, box.style.marginBottom) = (0, 4);
                (box.style.paddingLeft, box.style.paddingRight, box.style.paddingTop, box.style.paddingBottom) = (5, 5, 3, 1);
            }
            zone.Query(className: "ws-group-row").ForEach(row =>
            {
                int n = row.childCount, cols = (int)row.userData;
                if (cols == 0) cols = n == 1 ? 1 : n % 2 == 1 || n == 6 ? 3 : 2;
                row.style.flexWrap = Wrap.Wrap;
                bool low = row.ClassListContains("sk-strokes");
                int i = 0;
                foreach (var b in row.Children())
                {
                    if (b is Knob k) k.Boxy(low || k.mark == null ? D(52) : D(92)); else if (b is Dial d) d.Boxy(D(108));
                    b.style.width = (room - 3 * (cols - 1)) / cols - 0.6f;
                    b.style.marginRight = ++i % cols == 0 ? 0 : 3;
                    b.style.marginBottom = 3;
                }
            });
        }

        static Knob Option(VisualElement to, string icon, string name, bool on, Action click, string say = null, VisualElement pic = null)
        {
            var b = new Knob(click, D(9)) { tooltip = say, mark = pic ?? (icon != null ? new Icon(icon, D(30)) : null) };
            (b.style.height, b.style.paddingLeft, b.style.paddingRight, b.style.marginRight) = (D(60), D(15), D(15), D(8));
            if (b.mark != null) { b.mark.style.marginRight = name != null ? D(9) : 0; b.Add(b.mark); }
            if (name != null) b.Add(b.label = H.Say(name, D(29)));
            b.On = on;
            to.Add(b);
            return b;
        }

        /// <summary>Uma escolha que ainda não existe no jogo: vê-se, com cadeado, e o clique diz que ainda não abriu.</summary>
        Knob Locked(VisualElement to, string icon, string name, string what)
        {
            var b = Option(to, icon, name, false, () => Closed(what), what + ": ainda não abriu");
            b.AddToClassList("closed");
            b.ink = H.Faint;
            var l = new Icon("lock", D(20));
            l.style.marginLeft = D(9);
            b.Add(l);
            return b.Paint();
        }

        /// <summary>Uma escolha que agora não faz sentido: fica apagada no sítio dela, para as outras não saltarem, e o clique diz porquê.</summary>
        Knob Dim(VisualElement to, string icon, string name, string why)
        {
            var b = Option(to, icon, name, false, () => game.hud.Toast(why + ".", true), why);
            b.AddToClassList("dim");
            b.style.opacity = 0.38f;
            return b;
        }

        /// <summary>Um botão com um número no lugar do ícone.</summary>
        static void Figure(Knob b, string text)
        {
            var l = H.Say(text, D(31));
            if (b.label == null) b.label = l; else l.style.marginRight = D(8);
            b.Insert(0, l);
        }

        static readonly Substance[] Materials = { Substance.Madeira, Substance.Ferro, Substance.Alumínio, Substance.Cobre, Substance.Plástico, Substance.Vidro };

        internal static Color ColourOf(Substance m) => m switch
        {
            Substance.Madeira => new Color(0.78f, 0.56f, 0.33f), Substance.Ferro => new Color(0.48f, 0.5f, 0.53f), Substance.Alumínio => new Color(0.8f, 0.83f, 0.86f), Substance.Cobre => new Color(0.8f, 0.46f, 0.28f), Substance.Plástico => new Color(0.24f, 0.46f, 0.8f), _ => new Color(0.55f, 0.82f, 0.86f)
        };
        internal static VisualElement Ball(Color c, float size = 15) => Dot(c, size);

        // ---------- Cada ferramenta ----------

        void StepOptions(ToolStep s)
        {
            switch (s.type)
            {
                case ToolType.Lamina:
                    var cut = Family(optLeft, "Modo", "Corte");
                    Way(cut, s, "cutH", "Deitado", 0, 0);
                    Way(cut, s, "cutV", "De pé", 90, 0);
                    Way(cut, s, "cutD", "Diagonal", 45, 0);
                    Locked(cut, "blade", "Perfil", "Cortar com um perfil desenhado");
                    Leftover(s, () => { s.tilt = 180 - s.tilt; s.yaw = Mathf.Repeat(s.yaw + 180, 360); });
                    Aim(s);
                    Position(s);
                    break;
                case ToolType.Broca when Draft.IsGlass: CoreOptions(s); break;
                case ToolType.Broca:
                    var from = Family(optLeft, "Peça", "Lado");
                    Way(from, s, "holeT", "De cima", 0, 0);
                    Way(from, s, "holeS", "Do lado", 90, 0);
                    Way(from, s, "holeF", "De frente", 90, 90);
                    DrillTools(s);
                    Aim(s);
                    float Deep() => Processor.Thick(DrillInput, s) * 100;
                    Number(Family(optRight, "Medidas"), "Fura até", 1, Deep(), 1, " cm", () => Processor.All(s) ? Deep() : s.amount * Deep(), v => s.amount = v > Deep() - 0.05f ? 1 : v / Deep(), () => Processor.All(s) ? "toda" : Measures.Cm(s.amount * Deep() / 100),
                        "No máximo atravessa a peça, tenha ela a espessura que tiver", () => Share(s.amount, "espessura"));
                    Position(s);
                    break;
                case ToolType.Torno:
                    Axis("Como fica", s, "De pé", "Deitado", "De lado");
                    Profiles(s, TurnProfile.Cilindro, TurnProfile.Cone, TurnProfile.Esfera, TurnProfile.Desenho);
                    if (s.profile == TurnProfile.Desenho) break;
                    var turned = Family(optRight, "Medidas");
                    // O que só existe em algumas formas vem primeiro, para os outros números não andarem.
                    float Wide() => Processor.TurnWide(DrillInput.size, s) * 200;
                    if (s.profile == TurnProfile.Cone) Number(turned, "Bico", 0, Wide(), 1, " cm", () => s.tip * s.amount * Wide(), v => s.tip = Mathf.Min(1, v / (s.amount * Wide())), null, "Diâmetro do topo. Com 0 acaba em bico", () => Share(s.tip, "largura da base"));
                    // O bico fica com os mesmos centímetros quando se muda a base.
                    Number(turned, "Diâmetro", Mathf.Min(1, Wide()), Wide(), 1, " cm", () => s.amount * Wide(), v => { float top = s.tip * s.amount; s.amount = v / Wide(); if (s.profile == TurnProfile.Cone) s.tip = Mathf.Min(1, top / s.amount); }, null, null, () => Share(s.amount, "largura da peça"));
                    break;
                case ToolType.Prensa:
                    float Tall() => DrillInput.size.y * 100;
                    Number(Family(optRight, "Medidas"), "Altura final", Tall() * 0.4f, Tall(), 1, " cm", () => s.amount * Tall(), v => s.amount = v / Tall(), null, "O que a peça perde em altura ganha em largura", () => Share(s.amount, "altura"));
                    break;
                case ToolType.Rotador:
                    Axis("Para onde", s, "Girar", "Para a frente", "Para o lado");
                    var turn = Family(optRight, "Ângulo");
                    foreach (int a in new[] { -90, 90, 180 })
                    {
                        int aa = a;
                        Figure(Option(turn, null, null, Mathf.Abs(s.angle - a) < 0.5f, () => Do(() => s.angle = aa)), a < 0 ? "−" + -a + "°" : a + "°");
                    }
                    Number(turn, "Ângulo", -180, 180, 5, "°", () => s.angle, v => s.angle = v);
                    break;
                case ToolType.Lixa:
                case ToolType.Polir:
                    var smooth = Family(optLeft, "Peça", s.type == ToolType.Lixa ? "Onde lixa" : "Onde pule");
                    foreach (var (icon, name, i) in new[] { ("pAll", "Tudo", 0), ("pTop", "Topo", 1), ("pSide", "Lados", 2) }) Option(smooth, icon, name, s.faces == i, () => Do(() => s.faces = i));
                    break;
                case ToolType.Dobrar: BendOptions(s); break;
                case ToolType.Enrolar: WindOptions(s); break;
                case ToolType.Rebarbar:
                    var edges = Family(optLeft, "Peça", "Passa pela beira de todos os cortes e furos");
                    Option(edges, "pAll", "Tudo", true, () => { });
                    break;
                case ToolType.Tinta:
                    var faces = Family(optLeft, "Peça", "Onde pinta");
                    foreach (var (icon, name, i) in new[] { ("pAll", "Tudo", 0), ("pTop", "Topo", 1), ("pSide", "Lados", 2) }) Option(faces, icon, name, s.faces == i, () => Do(() => s.faces = i));
                    // Na fábrica a cor é a do tubo que se liga à cabine.
                    var inks = Family(optLeft, "Acessório", Draft.IsBooth ? "Cor, só para testar" : "Tinta");
                    for (int i = 0; i < FaceTag.PaintColors.Length; i++)
                    {
                        int c = i;
                        Option(inks, null, FaceTag.PaintNames[i], s.color == i, () => Do(() => s.color = c), Draft.IsBooth ? "Só para veres aqui como fica. Na fábrica, a cabine pinta com a cor do tubo que lhe ligares." : null, Ball(FaceTag.PaintColors[i]));
                    }
                    break;
                case ToolType.Molde: MouldOptions(s); break;
                case ToolType.Junta: JoinOptions(s); break;
                case ToolType.Fresa: MillOptions(s); break;
            }
        }

        internal static string OneOf(RawForm f, Substance m) => f == RawForm.Varão ? "Varão" : RawLoad.FormName(f, m).TrimEnd('s');

        readonly Dictionary<string, int> pages = new Dictionary<string, int>();

        void PickMaterial(Substance m)
        {
            if (m == material && afterFrom == null) return;
            // O forno só faz vidro: mudar de material é começar uma máquina de braço.
            bool melts = Draft.IsPlastic && m != Substance.Plástico;
            if ((melts || (Draft.IsFurnace || Draft.IsGlass) && m != Substance.Vidro) && !Sure("material" + m, $"{(melts ? "O forno de plástico só faz" : Draft.IsFurnace ? "O forno só faz" : "Esta máquina só trabalha")} {(melts ? "plástico" : "vidro")}. Clica outra vez para trocar por um braço robô.")) return;
            Do(() =>
            {
                if (melts || (Draft.IsFurnace || Draft.IsGlass) && m != Substance.Vidro) { SetKind(MachineKind.Braço); Selected = -1; }
                material = m;
                afterFrom = null;
                // Cada um vem do seu forno.
                if (m is Substance.Vidro or Substance.Plástico && glassFrom != bought && !PairPart.Makes(glassFrom, m) || m == Substance.Plástico && glassFrom == bought)
                    glassFrom = game.library.items.Find(b => PairPart.Makes(b, m));
            });
        }

        /// <summary>As duas partes em que uma máquina de vidro separa a chapa: a peça vai para a saída A; o resto escolhe-se.</summary>
        void GlassRest(string detail, Offcut now, Action<Offcut> to, bool aFirst, Action swap, Offcut made = Offcut.Lixo)
        {
            var rest = Family(optMachine, detail, null, 4);
            string id = detail.StartsWith("Resto") ? "ws-sheet-" : "ws-piece-";
            void One(string icon, string name, Offcut o, string say)
            {
                var b = Option(rest, icon, name, now == o, () => Do(() => to(o)), say);
                b.name = id + o;
                Stripe(b, o, o == made);
            }
            if (aFirst) One("out1", "Saída A", Offcut.Saida1, "As ventosas pousam-na na saída A");
            One("out2", "Saída B", Offcut.Saida2, "Segue em frente, para a saída B");
            if (!aFirst) One("out1", "Saída A", Offcut.Saida1, "As ventosas levam-no também para a saída A");
            One("trash", "Deitar fora", Offcut.Lixo, "Vai para o lixo");
            if (swap != null) Option(rest, "swap", "Trocar", false, () => Do(swap), "Tira a outra metade");
        }

        static string JetWay(ToolStep s) => s.path switch { MillPath.Reta => "a direito", MillPath.Circulo => "círculo", MillPath.Desenho => "desenho", _ => "retângulo" };

        /// <summary>Jato de água: só o caminho e o tamanho. Corta sempre de cima, a chapa toda, e o risco é fino de mais para se escolher.</summary>
        void JetOptions(ToolStep s)
        {
            if (Sketching) { DrawOptions(s); return; }
            var way = Family(optMiddle, "Caminho");
            foreach (var (icon, name, p, say) in new[]
                     {
                         ("pathLine", "Reta", MillPath.Reta, "Corta a chapa em duas"), ("pathRect", "Retângulo", MillPath.Retangulo, "Corta uma peça de quatro lados"), ("pathRound", "Círculo", MillPath.Circulo, "Corta um disco"),
                     })
                Option(way, icon, name, s.path == p, () => { if (s.path != p) Do(() => s.path = p); }, say).name = "ws-jet-" + p;
            Option(way, "pen", "Desenho", s.path == MillPath.Desenho, () =>
            {
                if (s.path != MillPath.Desenho) Do(() => { s.path = MillPath.Desenho; if (s.pts.Count == 0) s.curved = true; });
                OpenSketch();
            }, "Desenha tu a forma da peça, com o pedido ao lado").name = "ws-jet-Desenho";
            Option(way, "plus", "Outro corte", false, MoreGlass, "Tira mais uma peça da mesma chapa").name = "ws-glass-more";
            // A peça que este corte tira, e o que fica da chapa no fim de todos.
            GlassRest("Peça deste corte", s.offcut, o => s.offcut = o, true, s.path == MillPath.Reta ? () => s.keepOut = !s.keepOut : null);
            GlassRest("Resto da chapa", Draft.sheet, o => Draft.sheet = o, false, null, s.offcut);
            if (s.path == MillPath.Desenho) return;
            var size = Family(optRight, "Medidas");
            Vector2 Side() { var f = Mill.FrameOf(DrillInput, s).half * 200; return s.path == MillPath.Circulo ? Vector2.one * Mathf.Min(f.x, f.y) : f; }
            if (s.path == MillPath.Circulo) Number(size, "Diâmetro", 4, Side().x, 1, " cm", () => s.size.x * Side().x, v => s.size.x = v / Side().x);
            if (s.path == MillPath.Retangulo)
            {
                Number(size, "Largo", 4, Side().y, 1, " cm", () => s.size.z * Side().y, v => s.size.z = v / Side().y);
                Number(size, "Comprido", 4, Side().x, 1, " cm", () => s.size.x * Side().x, v => s.size.x = v / Side().x);
            }
            if (s.path != MillPath.Circulo) Number(size, "Rodar", 0, 180, 5, "°", () => s.turn, v => s.turn = v);
            Position(s);
        }

        /// <summary>Broca de diamante: a largura da coroa e o sítio do furo. Fura sempre de cima, de lado a lado.</summary>
        void CoreOptions(ToolStep s)
        {
            var width = Family(optLeft, "Acessório", "Largura do furo", 3);
            foreach (int cm in GlassCell.Bores)
            {
                int c = cm;
                Figure(Option(width, null, "cm", Mathf.Abs(s.diameter * 100 - cm) < 0.5f, () => Do(() => s.diameter = c / 100f), $"Um furo de {cm} cm"), cm.ToString());
            }
            Option(width, "plus", "Outro", false, MoreGlass, "Mais um furo na mesma chapa").name = "ws-glass-more";
            GlassRest("Miolo do furo", s.offcut, o => s.offcut = o, false, null, Outlet.Main(Draft));
            Position(s);
        }

        void MillOptions(ToolStep s)
        {
            if (Draft.IsGlass) { JetOptions(s); return; }
            if (s.Marks) { MarkOptions(s); return; }
            bool cutOut = s.mill == MillMode.Recorte, contour = s.path == MillPath.Contorno, drawn = s.path == MillPath.Desenho;
            const string through = "O recorte passa de lado a lado";
            var side = Family(optLeft, "Peça", "Lado da peça");
            Way(side, s, "holeT", "De cima", 0, 0);
            // "Do lado" é o lado do braço: ao outro ele não chega.
            Way(side, s, "holeS", "Do lado", 90, 180);
            Way(side, s, "holeF", "De frente", 90, 90);
            foreach (var (icon, name, yaw) in new[] { ("holeO", "Outro lado", 0f), ("holeB", "De trás", 270f) })
                if (cutOut) Dim(side, icon, name, through + ": destes lados dava o mesmo"); else Way(side, s, icon, name, 90, yaw);

            // No contorno, mudar a ponta acerta a profundidade para sair a forma inteira.
            bool full = contour || drawn && Mathf.Abs(s.depth - Mill.FullDepth(s)) < 1e-3f;
            void Fit() { if (full || s.path == MillPath.Contorno) s.depth = Mill.FullDepth(s); }
            var form = Family(optLeft, "Acessório", "Ponta", 4);
            foreach (var (icon, name, m, say) in new[]
                     {
                         ("tipFlat", "Direita", MillTip.Direita, contour ? "Faz um degrau na aresta" : "Fundo direito"),
                         ("tipBall", "Bola", MillTip.Bola, contour ? "Escava uma meia-cana na aresta" : "Fundo redondo"),
                         ("tipV", "Bico", MillTip.Bico, contour ? "Corta a aresta a 45°" : "Fundo em V"),
                         ("tipRound", "Curva", MillTip.Curva, contour ? "Arredonda a aresta" : "Deixa a borda do corte redonda"),
                     })
                if (s.Square && m != MillTip.Direita) Dim(form, icon, name, cutOut ? through + ": a forma da ponta não se nota" : "A saliência faz-se com a ponta direita, para entrar no furo");
                else Option(form, icon, name, s.Square || s.form == m, () => { if (!s.Square) Do(() => { s.form = m; Fit(); }); }, say);
            var tip = Family(optLeft, "Acessório");
            foreach (int cm in new[] { 5, 10, 20 })
                Option(tip, null, cm + " cm", Mathf.Abs(s.diameter * 100 - cm) < 0.5f, () => Do(() => { s.diameter = cm / 100f; Fit(); }),
                    contour ? "Quanto mais larga, mais tira da aresta: metade da largura" : "Uma ponta larga é mais rápida, mas deixa os cantos mais redondos").AddToClassList("flat");

            if (!contour)
            {
                var mode = Family(optLeft, "Modo", "Corte");
                foreach (var (icon, name, m, say) in new[]
                         {
                             ("millSlot", "Rasgo", MillMode.Rasgo, "Abre um rasgo ao longo do caminho"),
                             ("millBox", "Caixa", MillMode.Caixa, "Escava tudo o que fica dentro do caminho"),
                             ("millCut", "Recorte", MillMode.Recorte, "Corta à volta, de lado a lado, e solta o pedaço"),
                             ("millBoss", "Saliência", MillMode.Saliencia, "Escava tudo o que fica fora do caminho e deixa a forma de pé. Entra numa Caixa com as mesmas medidas e a mesma ponta"),
                         })
                    if (s.path == MillPath.Reta && m != MillMode.Rasgo && s.mill != m) Dim(mode, icon, name, "Só num caminho fechado: retângulo, círculo ou desenho");
                    else Option(mode, icon, name, s.mill == m, () => Do(() => { if (m == MillMode.Recorte && s.Far) NearSide(s); if (m == MillMode.Saliencia) s.repeat = 1; s.mill = m; }), say);
            }
            // No ecrã de desenho o caminho já está escolhido, e para onde vai a sobra decide-se na Oficina, depois de Pronto.
            if (Sketching) { DrawOptions(s); MillNumbers(s, cutOut, contour, through); return; }
            if (cutOut) Leftover(s, () => s.keepOut = !s.keepOut);

            var way = Family(optMiddle, "Caminho", "Forma do corte");
            foreach (var (icon, name, p, say) in new[]
                     {
                         ("pathLine", "Reta", MillPath.Reta, null), ("pathRect", "Retângulo", MillPath.Retangulo, null), ("pathRound", "Círculo", MillPath.Circulo, null),
                         ("pathEdge", "Contorno", MillPath.Contorno, "Segue as arestas da face, seja qual for a forma da peça, e as dos furos"),
                     })
                Option(way, icon, name, s.path == p, () => { if (s.path != p) Do(() => { s.path = p; if (p is MillPath.Contorno or MillPath.Reta) s.mill = MillMode.Rasgo; Fit(); }); }, say);
            Option(way, "pen", "Desenho", drawn, () =>
            {
                if (s.path != MillPath.Desenho) Do(() => { s.path = MillPath.Desenho; if (s.pts.Count == 0) { s.depth = Mill.FullDepth(s); s.curved = true; } });
                OpenSketch();
            }, "Desenha tu o movimento da ponta, com o pedido ao lado");
            MillNumbers(s, cutOut, contour, through);
        }

        /// <summary>Dobrar: que lado sobe, a curva, o comprimento da aba e o ângulo.</summary>
        void BendOptions(ToolStep s)
        {
            var side = Family(optLeft, "Peça", "Que lado sobe");
            foreach (var (icon, name, yaw) in new[] { ("holeS", "Do braço", 180f), ("holeO", "De fora", 0f), ("holeF", "Da frente", 90f), ("holeB", "De trás", 270f) })
                Option(side, icon, name, Mathf.Abs(Mathf.DeltaAngle(s.yaw, yaw)) < 1, () => Do(() => s.yaw = yaw), "O resto da chapa fica deitado").name = "ws-bend-" + yaw;
            var curve = Family(optMiddle, "Curva");
            foreach (var (id, name, radius, say) in new[] { ("ws-bend-tight", "Apertada", Bending.Tight, $"Raio por dentro. Só para chapa até {Measures.Cm(Bending.Tight)} de grossura: mais grossa, racha"), ("ws-bend-wide", "Larga", Bending.Wide, "Raio por dentro. Serve para a chapa que se compra") })
            {
                var b = Option(curve, null, name, s.tip < 0.07f == radius < 0.07f, () => Do(() => s.tip = radius), say);
                Figure(b, Measures.Cm(radius));
                b.name = id;
            }
            var size = Family(optRight, "Medidas");
            float All() { var w = Bending.Way(s); return (Mathf.Abs(w.x) * DrillInput.size.x + Mathf.Abs(w.z) * DrillInput.size.z) * 100; }
            Number(size, "Aba", 12, Mathf.Max(13, All() - 12), 1, " cm", () => s.depth * 100, v => s.depth = v / 100, null, "Quanto de chapa sobe, a contar da borda. A curva gasta uma parte", () => Share(s.depth * 100 / All(), "chapa"));
            Number(size, "Ângulo", Bending.Least, Bending.Most, 5, "°", () => s.angle, v => s.angle = v, null, $"A prensa dobra até {Bending.Most}°");
        }

        /// <summary>Gravar: de que lado e o desenho. A ponta escolhe-se sozinha: diamante no vidro, laser no metal.</summary>
        void MarkOptions(ToolStep s)
        {
            var side = Family(optLeft, "Peça", "Lado");
            Way(side, s, "holeT", "De cima", 0, 0);
            Way(side, s, "holeS", "Do lado", 90, 180);
            Way(side, s, "holeF", "De frente", 90, 90);
            Way(side, s, "holeO", "Outro lado", 90, 0);
            Way(side, s, "holeB", "De trás", 90, 270);
            if (Sketching) { DrawOptions(s); return; }
            var way = Family(optMiddle, "Caminho");
            foreach (var (icon, name, p) in new[] { ("pathLine", "Reta", MillPath.Reta), ("pathRect", "Retângulo", MillPath.Retangulo), ("pathRound", "Círculo", MillPath.Circulo) })
                Option(way, icon, name, s.path == p, () => { if (s.path != p) Do(() => s.path = p); }, "Só risca a superfície").name = "ws-mark-" + p;
            Option(way, "pen", "Desenho", s.path == MillPath.Desenho, () =>
            {
                if (s.path != MillPath.Desenho) Do(() => { s.path = MillPath.Desenho; if (s.pts.Count == 0) s.curved = true; });
                OpenSketch();
            }, "Desenha tu o que queres gravar").name = "ws-mark-Desenho";
            if (s.path == MillPath.Desenho) return;
            var size = Family(optRight, "Medidas");
            Vector2 Side() { var f = Mill.FrameOf(DrillInput, s).half * 200; return s.path == MillPath.Circulo ? Vector2.one * Mathf.Min(f.x, f.y) : f; }
            if (s.path == MillPath.Circulo) Number(size, "Diâmetro", 1, Side().x, 1, " cm", () => s.size.x * Side().x, v => s.size.x = v / Side().x, null, null, () => Share(s.size.x, "face"));
            else
            {
                if (s.path == MillPath.Retangulo) Number(size, "Largo", 1, Side().y, 1, " cm", () => s.size.z * Side().y, v => s.size.z = v / Side().y, null, null, () => Share(s.size.z, "face"));
                Number(size, "Comprido", 1, Side().x, 1, " cm", () => s.size.x * Side().x, v => s.size.x = v / Side().x, null, null, () => Share(s.size.x, "face"));
                Number(size, "Rodar", 0, 180, 5, "°", () => s.turn, v => s.turn = v);
            }
            Position(s);
        }

        void MillNumbers(ToolStep s, bool cutOut, bool contour, string through)
        {
            bool drawn = s.path == MillPath.Desenho;

            var size = Family(optRight, "Medidas", null, Sketching ? 3 : 0);
            // A largura da face para onde a ponta olha, já com o caminho rodado.
            Vector2 Side() { var f = Mill.FrameOf(DrillInput, s).half * 200; return s.path == MillPath.Circulo ? Vector2.one * Mathf.Min(f.x, f.y) : f; }
            if (s.path == MillPath.Circulo) Number(size, "Diâmetro", 1, Side().x, 1, " cm", () => s.size.x * Side().x, v => s.size.x = v / Side().x, null, null, () => Share(s.size.x, "face"));
            else if (!contour && !drawn)
            {
                if (s.path == MillPath.Retangulo) Number(size, "Largo", 1, Side().y, 1, " cm", () => s.size.z * Side().y, v => s.size.z = v / Side().y, null, null, () => Share(s.size.z, "face"));
                if (s.path == MillPath.Retangulo || !cutOut) Number(size, "Comprido", 1, Side().x, 1, " cm", () => s.size.x * Side().x, v => s.size.x = v / Side().x, null, null, () => Share(s.size.x, "face"));
                Number(size, "Rodar", 0, 180, 5, "°", () => s.turn, v => s.turn = v);
            }
            if (cutOut) Reading(size, "Fundura", () => "toda", through);
            else Number(size, "Fundura", 1, 100, 0.5f, "", () => s.depth * 100, v => s.depth = v / 100, () => (s.depth * 100).ToString("0.#") + " cm", contour ? "Sai a forma inteira com metade da largura da ponta" : s.Stands ? "É também a altura com que a forma fica de pé" : null);
            Reading(size, "Passagens", () => Mill.Passes(s).ToString(), "A máquina divide a fundura sozinha");
            if (cutOut) Reading(size, "À volta", () => "–", through + ": não se repete", true);
            else if (s.Stands) Reading(size, "À volta", () => "–", "A saliência não se repete: a segunda apagava a primeira. Para deixar várias de pé, usa Desenho e fecha uma linha para cada uma", true);
            else Number(size, "À volta", 1, 24, 1, "x", () => s.repeat, v => Around(s, Mathf.RoundToInt(v)), null, "Repete o mesmo corte à volta da peça, como os dentes de uma engrenagem. Com mais de um, a máquina ganha uma mesa rotativa");
            if (Sketching) return;
            if (!contour && !drawn) { Position(s); return; }
            var place = Family(optRight, "Posição");
            for (int a = 0; a < 3; a++) Lettered(Reading(place, Places[a], () => "–", "O caminho segue a peça toda", true), a);
        }

        /// <summary>Um desenho com muitos pontos repete-se menos vezes: cada cópia corta-se por inteiro.</summary>
        void Around(ToolStep s, int times)
        {
            int was = s.repeat;
            s.repeat = times;
            if (s.path != MillPath.Desenho || times <= was || s.pts.Count <= MillDrawing.Most(s)) return;
            while (s.repeat > was && s.pts.Count > MillDrawing.Most(s)) s.repeat--;
            game.hud.Toast($"Com {s.pts.Count} pontos, este desenho repete-se até {s.repeat} vezes. Com {MillDrawing.Plain} ou menos, repete-se até 24.", true);
        }

        /// <summary>O botão de uma saída, com um traço da cor da seta dela.</summary>
        static void Exit(VisualElement to, int n, bool on, Action click, string say)
        {
            var b = Option(to, "out" + n, "Saída " + n, on, click, say);
            b.name = "ws-out-" + n;
            // Isto escolhe a saída da sobra: na da peça, a sobra fica num tom mais escuro.
            Stripe(b, (Offcut)n, n == (int)Offcut.Saida1);
        }
        static void Stripe(VisualElement b, Offcut way, bool other)
        {
            if (way == Offcut.Lixo) return;
            var line = Ui.Box("ws-exit-line");
            line.pickingMode = PickingMode.Ignore;
            line.style.position = UnityEngine.UIElements.Position.Absolute;
            line.style.left = line.style.right = 8;
            line.style.bottom = 2;
            line.style.height = 4;
            var c = Outlet.Piece(way, other);
            c.a = 1;
            line.style.backgroundColor = c;
            b.Add(line);
        }

        /// <summary>Por onde sai a sobra: a mesma família na lâmina e no recorte da fresa.</summary>
        void Leftover(ToolStep s, Action swap)
        {
            var rest = Family(optMachine, "Máquina", "Sobra", 4);
            Option(rest, "trash", "Deitar fora", s.offcut == Offcut.Lixo, () => Do(() => s.offcut = Offcut.Lixo), "A sobra vai para o lixo");
            Exit(rest, 1, s.offcut == Offcut.Saida1, () => Do(() => s.offcut = Offcut.Saida1), "A sobra sai pelo mesmo lado da peça");
            if (!Draft.Winds) Exit(rest, 2, s.offcut == Offcut.Saida2, () => Do(() => s.offcut = Offcut.Saida2), "A sobra sai pelo outro lado da máquina");
            Option(rest, "swap", "Trocar", false, () => Do(swap), "Troca a peça que fica com a sobra").name = "ws-swap";
        }

        void Way(VisualElement row, ToolStep s, string icon, string name, float tilt, float yaw)
        {
            var b = Option(row, icon, name, false, () => { Do(() => { s.tilt = tilt; s.yaw = yaw; }); if (s.type == ToolType.Fresa) LookAtFace(s); });
            void Look() => b.On = Mathf.Abs(s.tilt - tilt) < 0.5f && (tilt == 0 || Mathf.Abs(Mathf.DeltaAngle(s.yaw, yaw)) < 0.5f);
            Look();
            sync.Add(Look);
        }

        /// <summary>A peça que chega ao passo escolhido.</summary>
        PartShape DrillInput => Selected >= 0 && Selected < chain.Count && chain[Selected].input != null ? chain[Selected].input : TestPiece();

        /// <summary>Se a broca é curta para o furo que se pediu, o que falta. Null se chega.</summary>
        /// <summary>O braço não chega a este passo: quanto falta, e o que se pode fazer.</summary>
        string Farther()
        {
            float need = Draft.IsAssembler ? joint != null && joint.Ok ? ArmReach.Join(Draft, ArmReach.Key(Draft), first, second) : 0 : Selected >= 0 && Selected < Draft.steps.Count ? farBy : 0;
            if (!ArmReach.Lacks(need)) return null;
            var (why, fix) = ArmReach.Say(new ArmReach.Gap(need, Draft.steps[Draft.IsAssembler ? 0 : Selected], 0, !Draft.IsAssembler && farAbove, farTall), from is { Extended: true });
            return why == null ? null : $"{char.ToUpper(why[0])}{why.Substring(1)}. {fix}";
        }

        string ShortDrill()
        {
            if (Selected < 0 || Selected >= Draft.steps.Count || Draft.steps[Selected] is not { type: ToolType.Broca } s) return null;
            float want = Processor.DrillWanted(DrillInput, s), has = Processor.DrillLength(DrillInput, s);
            return has > want - 0.005f ? null : $"{(s.Cup ? "A serra" : "A broca")} é curta: fura {has * 100:0} dos {want * 100:0} cm pedidos";
        }

        /// <summary>Espiral ou serra de copo, e a largura por baixo. Uma largura que a ferramenta não faz troca-a pela outra.</summary>
        void DrillTools(ToolStep s)
        {
            const int least = ToolStep.DrillLeast, split = ToolStep.DrillSplit, most = ToolStep.DrillMost;
            var kinds = Family(optLeft, "Acessório", "Broca");
            foreach (bool cup in new[] { false, true })
            {
                bool c = cup;
                var b = Option(kinds, c ? "holesaw" : "drill", c ? "Serra de copo" : "Espiral", false, () =>
                {
                    if (s.Cup == c) return;
                    float was = s.diameter;
                    Do(() => s.UseCup(c));
                    if (s.diameter != was) game.hud.Toast(c ? $"A serra de copo começa nos {split} cm: a largura passou para {split}." : $"A espiral vai até {split} cm: a largura passou para {split}.", false);
                }, c ? $"Furos de {split} a {most} cm" : $"Furos de {least} a {split} cm");
                b.name = c ? "ws-drill-cup" : "ws-drill-spiral";
                void Look() => b.On = s.Cup == c;
                Look();
                sync.Add(Look);
            }
            Number(Family(optLeft, "Acessório"), "Largura", least, most, 1, " cm", () => s.diameter * 100, v =>
            {
                bool was = s.Cup;
                s.diameter = v / 100;
                s.cup = v > split || v == split && was;
                if (s.Cup != was) game.hud.Toast(s.Cup ? $"Acima de {split} cm fura-se com a serra de copo. Já troquei." : $"Abaixo de {split} cm fura-se com a espiral. Já troquei.", false);
            });
            Number(Family(optLeft, "Acessório"), "Comprimento", ToolStep.DrillShort, ToolStep.DrillLong, 1, " cm", () => Mathf.Round(Processor.DrillLength(DrillInput, s) * 100), v => s.length = v / 100, null, "Da ponta à bucha, ou o fundo do copo. A broca não fura mais do que isto. Enquanto não o mudares, é o que o furo precisar");
        }

        void Aim(ToolStep s)
        {
            var row = Family(optRight, "Direção");
            Number(row, "Inclinar", 0, 180, 1, "°", () => s.tilt, v => s.tilt = v);
            Number(row, "Virar", 0, 360, 1, "°", () => s.yaw, v => s.yaw = v);
        }

        static readonly string[] Places = { "Lado", "Altura", "Fundo" };

        void Position(ToolStep s)
        {
            var row = Family(optRight, "Posição");
            for (int a = 0; a < 3; a++)
            {
                int k = a;
                // As máquinas de vidro trabalham sempre a chapa de lado a lado.
                if (Draft.IsGlass && k == 1) continue;
                float all = DrillInput.size[k] * 100, from = s.type == ToolType.Lamina ? 0 : -all / 2;
                Lettered(Number(row, Places[a], from, from + all, 1, " cm", () => Place(s, k), v => s.pos[k] = (v - from) / all, null,
                    s.type == ToolType.Lamina ? k == 1 ? "A contar de baixo" : k == 0 ? "A contar do lado do braço" : "A contar da frente" : "A contar do meio da peça", () => Share(s.pos[k], Sides[k])), k, Idle(s, k));
            }
        }

        static readonly string[] Sides = { "largura", "altura", "fundura" };

        /// <summary>Sítio da ponta em centímetros: na lâmina a contar de baixo, da frente e do lado do braço, nas outras a contar do meio.</summary>
        float Place(ToolStep s, int a) => (s.pos[a] - (s.type == ToolType.Lamina ? 0 : 0.5f)) * DrillInput.size[a] * 100;

        /// <summary>A percentagem, só para se saber: nenhuma máquina trabalha com ela.</summary>
        static string Share(float part, string of) => $"{Mathf.RoundToInt(part * 100)}% da {of}";

        /// <summary>O fio de cobre: à volta de que eixo, que grossura, quantas voltas e em que zona da peça.</summary>
        void WindOptions(ToolStep s)
        {
            Axis("À volta de", s, "De pé", "Deitado", "De lado");
            var wires = Family(optLeft, "Acessório", "Fio de cobre, igual em toda a máquina");
            for (int i = 0; i < 3; i++)
            {
                int g = i;
                Option(wires, "coil", Winding.Names[i], s.faces == i, () => Do(() => { foreach (var x in Draft.steps) if (x.type == ToolType.Enrolar) x.faces = g; }), $"Fio de {Measures.Cm(Winding.Gauges[i])}");
            }
            var zone = Family(optRight, "Zona");
            int a = s.axis;
            float all = DrillInput.size[a] * 100;
            var fits = Option(zone, "swap", "Entre os batentes", Winding.Why(DrillInput, s) == null, () => Do(() => { var at = s.pos; if (Winding.Between(DrillInput, s) <= 0) { s.pos = at; game.hud.Toast("Esta peça não tem batentes: faz primeiro um rasgo à volta, com o torno.", true); } }), "Põe o fio na parte mais estreita da peça");
            fits.name = "ws-wind-fit";
            sync.Add(() => fits.On = Winding.Why(DrillInput, s) == null);
            Number(zone, "Voltas", Winding.Least, Winding.Most, 5, "", () => Winding.Turns(s), v => s.count = Mathf.RoundToInt(v), null, "Quantas vezes o fio dá a volta à peça", () => Winding.Measure(DrillInput, s) is { why: null } f ? $"{f.layers} {(f.layers == 1 ? "camada" : "camadas")}, {f.metres:0} m de fio" : "");
            Number(zone, "Largura", Winding.Shortest * 100, all, 1, " cm", () => s.length * 100, v => s.length = v / 100, null, "Largura da zona com fio");
            Lettered(Number(zone, Places[a], -all / 2, all / 2, 1, " cm", () => Place(s, a), v => s.pos[a] = v / all + 0.5f, null, "Meio da zona, a contar do meio da peça"), a);
        }

        void Axis(string detail, ToolStep s, string y, string x, string z)
        {
            var row = Family(optLeft, "Peça", detail);
            foreach (var (icon, name, axis) in new[] { ("axY", y, 1), ("axX", x, 0), ("axZ", z, 2) }) Option(row, icon, name, s.axis == axis, () => Do(() => { s.axis = axis; if (Still(s)) s.angle = TurnArrows.Quarter; }));
        }

        void Profiles(ToolStep s, params TurnProfile[] all)
        {
            var row = Family(optMiddle, "Forma");
            foreach (var p in all)
            {
                string icon = p switch { TurnProfile.Cone => "lathe", TurnProfile.Esfera => "ball", TurnProfile.Cilindro => "tube", TurnProfile.Bloco => "box", _ => "curve" };
                Option(row, icon, p.ToString(), s.profile == p, () => Do(() => s.profile = p));
            }
            if (s.profile != TurnProfile.Desenho) return;
            var line = Family(optMiddle, "Traço");
            Option(line, "pathLine", "Reto", s.straight, () => Do(() => s.straight = true));
            Option(line, "curve", "Curvo", !s.straight, () => Do(() => s.straight = false));
            var asked = game.orders.Current;
            var guide = asked.stages != null ? Lantern.Guide(asked, ProfileCanvas.Outline) : asked.parts == null ? ProfileCanvas.Outline(asked.target) : null;
            drawing.style.display = DisplayStyle.Flex;
            drawing.Add(new ProfileCanvas(s, guide, () => Changed(false), () => { Mark(); Measures.Move(s, DrillInput, true); }, () => Changed(true))
            {
                tooltip = (guide != null ? "O tracejado é o pedido. " : "") + "Traça de uma ponta à outra, ou puxa um ponto para o lado. Com Shift, passos mais finos"
            });
        }

        void MouldOptions(ToolStep s)
        {
            bool block = s.profile == TurnProfile.Bloco, ball = s.profile == TurnProfile.Esfera;
            if (Draft.IsPlastic)
            {
                var many = Family(optLeft, "Modo", "Peças de cada vez");
                foreach (int n in Plastic.Counts)
                {
                    int nn = n;
                    var room = Plastic.Room(n);
                    Option(many, null, n.ToString(), Plastic.Count(s) == n, () => Do(() => s.count = nn), $"Cada uma até {room.x} cm de largura, {room.y} de altura e {room.z} de fundo").name = "ws-mould-" + n;
                }
            }
            var inside = Family(optLeft, "Peça", "Por dentro");
            Option(inside, "full", "Cheia", ball || !s.hollow, () => { if (!ball) Do(() => s.hollow = false); });
            if (ball) Dim(inside, "cup", "Oca", "A esfera sai sempre cheia"); else Option(inside, "cup", "Oca", s.hollow, () => Do(() => s.hollow = true));
            Profiles(s, TurnProfile.Cilindro, TurnProfile.Cone, TurnProfile.Esfera, TurnProfile.Desenho, TurnProfile.Bloco);
            if (Draft.IsPlastic && block)
            {
                var edge = Family(optMiddle, "Cantos");
                Option(edge, null, "Vivos", !s.soft, () => Do(() => s.soft = false)).name = "ws-edge-sharp";
                Option(edge, null, "Redondos", s.soft, () => Do(() => s.soft = true)).name = "ws-edge-soft";
            }
            var size = Family(optRight, "Medidas");
            if (Draft.IsPlastic && s.hollow && !ball) Number(size, "Parede", Plastic.WallLeast, Plastic.WallMost, 1, " cm", () => Plastic.Wall(s) * 100, v => s.wall = v / 100, null, $"Do dobro da grossura demora o dobro a arrefecer. Para este tamanho, pelo menos {Plastic.Thinnest(s)} cm");
            if (block) Number(size, "Fundo", 5, 100, 1, " cm", () => s.size.z * 100, v => s.size.z = v / 100);
            if (s.profile == TurnProfile.Cone) Number(size, "Topo", 0, 100, 1, " cm", () => s.tip * s.size.x * 100, v => s.tip = Mathf.Min(1, v / (s.size.x * 100)), null, "Diâmetro do topo. Com 0 acaba em bico");
            if (ball) Reading(size, "Altura", () => (s.size.x * 100).ToString("0") + " cm", "A esfera é igual de todos os lados");
            else Number(size, "Altura", 5, 100, 1, " cm", () => s.size.y * 100, v => s.size.y = v / 100);
            Number(size, block ? "Largura" : "Diâmetro", 5, 100, 1, " cm", () => s.size.x * 100, v => { float top = s.tip * s.size.x; s.size.x = v / 100; if (s.profile == TurnProfile.Cone) s.tip = Mathf.Min(1, top / s.size.x); });
        }

        void JoinOptions(ToolStep s)
        {
            var fix = Family(optLeft, "Acessório", "Ligar com");
            foreach (var (icon, f, say) in new[]
            {
                ("glue", Fixing.Cola, "Serve para madeira, vidro e plástico. É a que demora mais"),
                ("nail", Fixing.Pregos, "Só madeira com madeira. É rápida"),
                ("plug", Fixing.Encaixe, "Para qualquer material: uma peça entra num furo da outra"),
                ("bolt", Fixing.Solda, "Duas peças do mesmo metal, com as faces encostadas"),
                ("screw", Fixing.Parafusos, $"Madeira, metal e plástico, mesmo misturados. Mais {Ui.Euro(Tools.Cost(Fixing.Parafusos))}"),
                ("rivet", Fixing.Rebites, $"Chapas de alumínio ou de cobre, até {Rivets.Most * 100:0} cm as duas juntas. Mais {Ui.Euro(Tools.Cost(Fixing.Rebites))}")
            }) Option(fix, icon, f.ToString(), s.fixing == f, () => { if (s.fixing != f) Do(() => { s.fixing = f; if (Draft.pair.Count != 2) plain = null; }); }, say).name = "ws-fix-" + f;
            // Cada braço fica com a garra com que foi criado.
            bool made = game.library.Find(Draft.id) != null || Placed > 0;
            var claw = Family(optLeft, "Garra", made ? "Garra, fica a que tem" : "Garra, não se troca depois");
            foreach (var (icon, c, say) in new[]
            {
                ("claw", Claw.Dedos, "Pega em tudo o que caiba entre os dedos. É a mais lenta"),
                ("cups", Claw.Ventosas, $"Para faces planas e lisas com pelo menos {Claws.CupFace}: chapa, vidro, madeira lixada. Mais {Ui.Euro(Claws.Cost(Claw.Ventosas))}"),
                ("magnet", Claw.Íman, $"Só ferro, e é a mais rápida. Mais {Ui.Euro(Claws.Cost(Claw.Íman))}"),
                ("soft", Claw.Macia, $"Só vidro, de qualquer forma, até {Claws.SoftWide * 100:0} cm de largura. Mais {Ui.Euro(Claws.Cost(Claw.Macia))}")
            })
                (made && s.claw != c ? Dim(claw, icon, Claws.Name(c), "Cada braço fica com a garra com que foi criado. Para outra, desenha uma máquina nova")
                    : Option(claw, icon, Claws.Name(c), s.claw == c, () => { if (s.claw != c) Do(() => s.claw = c); }, say)).name = "ws-claw-" + c;
            var side = Family(optLeft, "Modo", "Onde encosta");
            foreach (var (icon, name, f) in new[] { ("onTop", "Por cima", JointFace.Topo), ("onF", "À frente", JointFace.Frente), ("onB", "Atrás", JointFace.Trás) })
                Option(side, icon, name, s.face == f, () =>
                {
                    if (s.face == f) return;
                    bool behind = s.face == JointFace.Trás || f == JointFace.Trás;
                    Do(() => { s.face = f; s.shiftA = s.shiftB = s.depth = 0; });
                    if (behind) game.rig.FaceWorkshop(f == JointFace.Trás ? 206 : -34, 22);
                });
            var at = Family(optRight, "Posição");
            Number(at, "Rodar", -180, 180, 5, "°", () => s.turn, v => s.turn = v);
            Number(at, "Avançar", 0, 100, 1, " cm", () => s.depth * 100, v => s.depth = v / 100, () => s.depth > 0 ? $"{s.depth * 100:0} cm" : "a parar", "Até onde a peça 2 entra. Com 0 avança até parar");
            Lettered(Number(at, "Para o lado", -60, 60, 1, " cm", () => s.shiftA * 100, v => s.shiftA = v / 100), 0);
            if (s.face == JointFace.Topo) Lettered(Number(at, "Fundo", -60, 60, 1, " cm", () => s.shiftB * 100, v => s.shiftB = v / 100), 2);
            else Lettered(Number(at, "Altura", 0, 100, 1, " cm", () => s.shiftB * 100, v => s.shiftB = v / 100), 1);
        }

        // ---------- Números ----------

        static Dial NewDial(VisualElement to, string name, string tip)
        {
            var d = new Dial { name = "num-" + name };
            (d.style.flexDirection, d.style.alignItems, d.style.flexShrink, d.style.marginRight) = (FlexDirection.Row, Align.Center, 0, D(16));
            d.label = H.Say(name, D(27), H.Faint);
            d.label.style.marginRight = D(10);
            d.box = new VisualElement { name = "ws-number-" + name, pickingMode = PickingMode.Position, tooltip = tip };
            (d.box.style.height, d.box.style.minWidth, d.box.style.paddingLeft, d.box.style.paddingRight, d.box.style.alignItems, d.box.style.justifyContent, d.box.style.flexDirection, d.box.style.overflow, d.box.style.flexShrink)
                = (D(60), D(92), D(9), D(9), Align.Center, Justify.Center, FlexDirection.Row, Overflow.Hidden, 0);
            H.Round(d.box, D(9));
            d.box.Add(d.value = H.Say("", d.text));
            d.Add(d.label);
            d.Add(d.box);
            to.Add(d);
            return d;
        }

        /// <summary>Um valor que só se lê. Apagado, quando agora não conta.</summary>
        Dial Reading(VisualElement to, string name, Func<string> read, string say = null, bool dim = false)
        {
            var d = NewDial(to, name, say);
            d.value.style.color = H.Faint;
            if (dim) d.style.opacity = 0.38f;
            void Read() => d.value.text = read();
            Read();
            sync.Add(Read);
            return d;
        }

        /// <summary>Um número com − e + aos lados, que também se arrasta, se muda com a roda ou se escreve com um clique.</summary>
        /// <param name="say">Texto do valor, quando não é só o número com a unidade.</param>
        /// <param name="info">Mais um dado sobre o valor, só para se saber.</param>
        Dial Number(VisualElement to, string name, float min, float max, float step, string unit, Func<float> get, Action<float> set, Func<string> say = null, string tip = null, Func<string> info = null)
        {
            var dial = NewDial(to, name, null);
            var b = dial.box;
            b.RegisterCallback<PointerEnterEvent>(_ => b.style.color = H.Gold);
            b.RegisterCallback<PointerLeaveEvent>(_ => b.style.color = H.Words);
            var fill = dial.fill = Ui.Box();
            H.Place(fill, 0, null, null, 0, null, 4);
            (fill.style.backgroundColor, fill.style.display) = (H.Gold, DisplayStyle.None);
            b.Add(fill);
            float shown = float.NaN;
            void Read()
            {
                if (shown == get()) return;
                shown = get();
                dial.value.text = say != null ? say() : (Mathf.Abs(shown) < 0.05f ? 0 : shown).ToString("0.#", CultureInfo.GetCultureInfo("pt-PT")) + unit;
                b.tooltip = (info != null ? info() + ". " : "") + (tip != null ? tip + ". " : "") + "Clica e escreve, arrasta para os lados ou usa a roda";
                fill.style.width = Length.Percent(100 * Mathf.InverseLerp(min, max, shown));
            }
            Read();
            sync.Add(Read);
            float grabX = 0, grabV = 0, wheelAt = -9;
            bool moved = false;
            void Put(float v) { set(Mathf.Clamp(v, min, max)); Changed(false); }
            (dial.min, dial.max, dial.step, dial.get, dial.put) = (min, max, step, get, Put);
            b.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0 || Writing(b)) return;
                (grabX, grabV, moved) = (e.position.x, get(), false);
                b.CapturePointer(e.pointerId);
                e.StopPropagation();
            });
            b.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!b.HasPointerCapture(e.pointerId)) return;
                float by = e.position.x - grabX;
                if (!moved && Mathf.Abs(by) < 3) return;
                if (!moved) Mark();
                moved = true;
                Put(Snap(grabV + by / 260 * (max - min) * (e.shiftKey ? 0.2f : 1), step));
            });
            b.RegisterCallback<PointerUpEvent>(e =>
            {
                if (!b.HasPointerCapture(e.pointerId)) return;
                b.ReleasePointer(e.pointerId);
                if (moved) Changed(true); else Write(b, dial.text, get, v => { Mark(); Put(v); });
            });
            b.RegisterCallback<WheelEvent>(e =>
            {
                // Uma volta seguida da roda desfaz-se de uma só vez.
                if (Time.unscaledTime - wheelAt > 1) Mark();
                wheelAt = Time.unscaledTime;
                Put(Snap(get(), step) - Mathf.Sign(e.delta.y) * step);
                e.StopPropagation();
            }, TrickleDown.TrickleDown);
            // Um toque anda um passo; carregado, continua a andar.
            Knob Nudge(string icon, int way)
            {
                var k = Btn((way < 0 ? "ws-less-" : "ws-plus-") + name, icon, null, null, D(60), 0, 0, D(26));
                k.style.width = D(60);
                IVisualElementScheduledItem run = null;
                void Step() => Put(Snap(get(), step) + way * step);
                void Stop() { run?.Pause(); run = null; }
                k.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button != 0) return;
                    Mark();
                    Step();
                    Stop();
                    run = k.schedule.Execute(Step).StartingIn(380).Every(45);
                }, TrickleDown.TrickleDown);
                k.RegisterCallback<PointerUpEvent>(_ => Stop(), TrickleDown.TrickleDown);
                k.RegisterCallback<PointerCaptureOutEvent>(_ => Stop());
                k.RegisterCallback<DetachFromPanelEvent>(_ => Stop());
                return k;
            }
            dial.Insert(1, dial.less = Nudge("minus", -1));
            dial.Add(dial.more = Nudge("plus", 1));
            return dial;
        }

        static bool Writing(VisualElement b) => b.Q<TextField>() != null;

        void Write(VisualElement b, float size, Func<float> get, Action<float> put)
        {
            string was = (Mathf.Round(get() * 10) / 10).ToString("0.#", CultureInfo.GetCultureInfo("pt-PT"));
            var f = new TextField { value = was };
            f.AddToClassList("ws-write");
            var typed = f.Q(className: "unity-text-field__input");
            (typed.style.fontSize, typed.style.backgroundColor, typed.style.unityFontStyleAndWeight) = (size, new Color(0.08f, 0.09f, 0.106f), FontStyle.Normal);
            bool done = false;
            void End(bool keep)
            {
                if (done) return;
                done = true;
                string text = f.value.Trim().Replace(',', '.');
                f.RemoveFromHierarchy();
                typedAt = Time.unscaledTime;
                if (!keep || text == was.Replace(',', '.') || !float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) || float.IsNaN(v)) return;
                put(v);
                Changed(true);
            }
            f.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter) End(true); else if (e.keyCode == KeyCode.Escape) End(false); }, TrickleDown.TrickleDown);
            f.RegisterCallback<FocusOutEvent>(_ => ui.schedule.Execute(() => End(true)));
            b.Add(f);
            f.schedule.Execute(() => { f.Focus(); f.SelectAll(); });
        }

    }
}
