using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    public sealed partial class GameCheck
    {
        /// <summary>Os contornos das peças dos pedidos (-parte guia): fechados, do tamanho certo e depressa.</summary>
        IEnumerator PatternRules()
        {
            var shapes = new List<(string name, PartShape s)>();
            foreach (RawForm f in System.Enum.GetValues(typeof(RawForm))) shapes.Add((f.ToString(), PartShape.Raw(f)));
            var orders = new List<Order> { G.orders.Current, G.orders.simple };
            orders.AddRange(G.orders.Upcoming);
            foreach (var o in orders)
                if (o.parts == null) shapes.Add((o.title, o.target));
                else for (int i = 0; i < o.parts.Length; i++) shapes.Add((o.title + ": " + o.partNames[i], o.parts[i]));
            string open = "", wide = "", empty = "", slow = "";
            foreach (var (name, s) in shapes)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var all = Contour.Of(s);
                var inside = Contour.Stuff(s);
                float ms = (float)clock.Elapsed.TotalMilliseconds;
                if (ms > 250) slow += $"{name} {ms:0} ms; ";
                if (all.Count == 0 || inside.Length < 20) empty += $"{name} ({all.Count} lados, {inside.Length} pontos); ";
                foreach (var o in all)
                {
                    // O contorno tem de tapar o mesmo que as faces espalmadas, ponto por ponto.
                    int off = 0;
                    for (int x = 0; x < 23; x++) for (int y = 0; y < 23; y++)
                    {
                        var p = new Vector2(((x + 0.513f) / 23 * 2 - 1) * o.half.x, ((y + 0.491f) / 23 * 2 - 1) * o.half.y);
                        bool covered = o.fill.Any(f => { for (int i = 0; i < f.Length; i++) { Vector2 a = f[i], b = f[(i + 1) % f.Length]; if ((b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x) < 0) return false; } return true; });
                        if (covered != o.Inside(p)) off++;
                    }
                    if (off > 1) open += $"{name} {o.face} {off} pontos; ";
                    Vector2 most = Vector2.zero;
                    foreach (var (a, _) in o.lines) most = Vector2.Max(most, new Vector2(Mathf.Abs(a.x), Mathf.Abs(a.y)));
                    if ((most - o.half).magnitude > 0.001f) wide += $"{name} {o.face}: {most} e não {o.half}; ";
                }
            }
            Check(open == "", $"os contornos de {shapes.Count} peças tapam o mesmo que elas: {open}");
            Check(wide == "", "e têm o tamanho da peça: " + wide);
            Check(empty == "", "nenhuma fica sem contorno: " + empty);
            Check(slow == "", "e fazem-se depressa: " + slow);
            int Sides(RawForm f) => Contour.Of(PartShape.Raw(f)).Count;
            Check(Sides(RawForm.Cubo) == 1 && Sides(RawForm.Barra) == 2 && Sides(RawForm.Tábua) == 3 && Sides(RawForm.Cilindro) == 2, $"lados iguais contam uma vez: cubo {Sides(RawForm.Cubo)}, barra {Sides(RawForm.Barra)}, tábua {Sides(RawForm.Tábua)}, cilindro {Sides(RawForm.Cilindro)}");
            Check(Contour.Of(PartShape.Raw(RawForm.Cubo))[0].lines.Count == 4, "um cubo tem quatro linhas");
            var round = Contour.Of(PartShape.Raw(RawForm.Cilindro))[0];
            Check(round.lines.Count == 32 && round.Inside(Vector2.zero) && !round.Inside(new Vector2(0.48f, 0.48f)), $"um cilindro mostra primeiro o círculo ({round.lines.Count} linhas)");
            var slope = Contour.Of(G.orders.Find("Rampa").target)[0];
            Check(slope.lines.Count == 3 && Mathf.Abs(slope.Full - 0.5f) < 0.02f, $"e a rampa o triângulo ({slope.lines.Count} linhas, {slope.Full * 100:0}%)");
            yield return null;
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>As formas dos pedidos em cima da peça, na Oficina, com o rato (-parte guia).</summary>
        IEnumerator PatternClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            var cam = g.rig.cam;
            Button Row(string name) => Root.Query<Button>().ToList().FirstOrDefault(b => b.name.StartsWith("ws-mark-add-") && b.userData as string == name);
            string Fits() => string.Join(", ", w.marks.Select(m => $"{m.name}: {m.fit}"));
            IEnumerator Pick(string name) { var b = Row(name); if (b == null) { Check(false, "falta na lista: " + name); yield break; } b.GetFirstAncestorOfType<ScrollView>().ScrollTo(b); yield return Wait(0.15f); yield return ClickUi(b.name); yield return Wait(0.2f); }
            IEnumerator Drag(Vector2 from, Vector2 to) { yield return MoveTo(from); yield return Press(true); yield return MoveTo(to, 14); yield return Press(false); yield return null; }
            g.orders.Bring("Rampa");
            var bp = ReachTrial.Make("Guia", 0, new ToolStep { type = ToolType.Lamina, tilt = 90, yaw = 0, pos = new Vector3(0.5f, 0.5f, 0.5f) });
            bp.rawForm = RawForm.Cubo;
            g.library.Save(bp);
            g.OpenWorkshop(bp);
            yield return Wait(0.8f);
            yield return ClickUi("ws-frame-0");
            yield return Wait(0.4f);
            Check(Seen(Root.Q("ws-marks")) && w.marks.Count == 0, "num passo de corte há o botão das formas dos pedidos");
            yield return ClickUi("ws-marks");
            yield return Wait(0.3f);
            Check(Seen(Root.Q("ws-marks-box")) && Row("Rampa") != null && Row("Disco") != null && Row("Meio bloco") != null, "abre a lista, com o pedido de agora e os outros");
            Shot("guia_lista");
            yield return Wait(0.2f);
            yield return Pick("Rampa");
            Check(w.marks.Count == 1 && w.marked == 0, "um clique pousa a forma: " + Fits());
            Shot("guia_uma");
            yield return Wait(0.2f);

            // Peças pequenas, para caberem duas no mesmo bloco.
            var half = PartShape.Raw(RawForm.Cubo);
            ToolStep Blade(float tilt, float yaw, float x, float y, float z) => new ToolStep { type = ToolType.Lamina, tilt = tilt, yaw = yaw, pos = new Vector3(x, y, z) };
            foreach (var s in new[] { Blade(90, 0, 0.4f, 0.5f, 0.5f), Blade(90, 90, 0.5f, 0.5f, 0.6f), Blade(0, 0, 0.5f, 0.5f, 0.5f) }) half = Processor.Apply(half, s).main;
            var wedge = Processor.Apply(half, Blade(45, 0, 0.5f, 0.5f, 0.5f)).main;
            w.TakeMark(0);
            w.AddMark("Quadrado de teste", half);
            w.AddMark("Triângulo de teste", wedge);
            yield return Wait(0.3f);
            var a = w.marks[0];
            var b2 = w.marks[1];
            Check(w.marks.Count == 2 && w.marks.All(m => m.fit == Workshop.Fit.Cabe), $"duas formas cabem na mesma peça sem se taparem: {Fits()} ({half.size}, {wedge.size})");
            Check(w.marks.All(m => Mathf.Abs((cam.WorldToScreenPoint(default)).z) > 0 && w.MarkAt(m).x > 0), "e estão à vista");
            Shot("guia_duas");
            yield return Wait(0.2f);

            // De muito perto a linha continua fina.
            IEnumerator Wheel(int clicks)
            {
                for (int i = 0; i < Mathf.Abs(clicks); i++)
                {
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = at, scroll = new Vector2(0, clicks > 0 ? 120 : -120) });
                    yield return null;
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = at });
                    yield return null;
                }
                yield return Wait(0.8f);
            }
            float far = a.wide;
            yield return MoveTo(w.MarkAt(a));
            yield return Wheel(14);
            Check(a.wide < far * 0.75f, $"de perto a linha afina ({far * 1000:0.0} para {a.wide * 1000:0.0} mm por píxel)");
            Shot("guia_perto");
            yield return Wait(0.2f);
            yield return Wheel(-5);

            // Arrastar em cima da face, sem rodar a vista.
            var eye = cam.transform.position;
            var was = a.at;
            Vector2 way = w.MarkAt(a, new Vector2(1, 0)) - w.MarkAt(a);
            yield return Drag(w.MarkAt(a), w.MarkAt(a) + way * 0.35f);
            Check((a.at - was).magnitude > 0.03f && Mathf.Abs(Vector3.Dot(a.at - was, a.n)) < 0.001f, $"arrasta-se na face ({was} → {a.at})");
            Check((cam.transform.position - eye).magnitude < 0.02f, "e a vista não roda");
            yield return Drag(w.MarkAt(a), w.MarkAt(b2));
            Check(b2.fit == Workshop.Fit.Sobre, "uma em cima da outra avisa: " + Fits());
            Shot("guia_sobre");
            yield return Wait(0.2f);
            yield return Drag(w.MarkAt(a), w.PieceAt(new Vector3(0.5f, 0.5f, -0.5f)));
            Check(a.fit == Workshop.Fit.Fora, "a sair da peça avisa: " + Fits());
            // A soltar perto da borda, encosta.
            float into = Mathf.Abs(Vector3.Dot(a.Right, Vector3.right)) > 0.5f ? a.Shown.half.x : a.Shown.half.y, along = Mathf.Abs(Vector3.Dot(a.Right, Vector3.right)) > 0.5f ? a.Shown.half.y : a.Shown.half.x;
            yield return Drag(w.MarkAt(a), w.PieceAt(new Vector3(0.5f - into - 0.008f, 0.5f, -0.5f + along + 0.007f)));
            Check(a.fit == Workshop.Fit.Cabe && Mathf.Abs(a.at.x + into - 0.5f) < 0.0015f, $"perto da borda encosta a ela ({(0.5f - a.at.x - into) * 100:0.0} cm): {Fits()} {w.Where(a)}");

            // Rodar: o botão e a pega.
            yield return ClickUi("ws-mark-turn");
            Check(Mathf.Abs(a.turn - 90) < 0.1f, $"o botão roda um quarto de volta ({a.turn:0}°)");
            yield return Wait(0.3f);
            var h = Root.Q("handle-turn");
            Check(Seen(h), "há uma pega para rodar");
            Vector2 mid = w.MarkAt(a), arm = h.worldBound.center, panel = Root.panel.visualTree.layout.size;
            arm = new Vector2(arm.x / panel.x * Screen.width, (1 - arm.y / panel.y) * Screen.height);
            yield return Drag(arm, mid + (Vector2)(Quaternion.Euler(0, 0, 40) * (arm - mid)));
            Check(Mathf.Abs(Mathf.DeltaAngle(a.turn, 90)) > 10 && Mathf.Abs(a.turn / 15 - Mathf.Round(a.turn / 15)) < 0.01f, $"e a pega roda de 15 em 15 graus ({a.turn:0}°)");
            Shot("guia_rodada");
            yield return Wait(0.2f);
            a.turn = 0;
            Check(!Seen(Root.Q("handle-move")), "com o quadro aberto, as pegas do corte saem da frente");

            // Outra face, com um clique.
            var front = new Vector3(0.1f, 0.0f, -0.5f);
            yield return Click(w.PieceAt(front));
            Check(w.marks[w.marked].n == Vector3.back || Vector3.Dot(w.marks[w.marked].n, Vector3.back) > 0.99f, $"um clique noutra face leva-a para lá ({w.marks[w.marked].n}): {Fits()}");
            Shot("guia_face");
            yield return Wait(0.2f);

            // Fazer o corte a partir do contorno: arrastar a lâmina até perto dele encosta-a à borda.
            w.TakeMark(1);
            var top = w.marks[0];
            w.ToFace(top, new Vector3(0.1f, 0.5f, 0.1f), Vector3.up);
            top.turn = 0;
            float left = top.at.x - (Mathf.Abs(Vector3.Dot(top.Right, Vector3.right)) > 0.5f ? top.Shown.half.x : top.Shown.half.y);
            yield return ClickUi("ws-marks-close");
            yield return Wait(0.3f);
            var handle = Root.Q("handle-move");
            Vector2 grip = handle.worldBound.center;
            grip = new Vector2(grip.x / panel.x * Screen.width, (1 - grip.y / panel.y) * Screen.height);
            Vector2 goal = grip + w.PieceAt(new Vector3(left + 0.006f, 0, 0)) - w.PieceAt(Vector3.zero);
            yield return Drag(grip, goal);
            float cut = w.Draft.steps[0].pos.x - 0.5f;
            Check(Mathf.Abs(cut - left) < 0.0015f, $"a lâmina encosta à borda da forma ({cut * 100:0.0} cm e {left * 100:0.0} cm)");
            Shot("guia_corte");
            yield return Wait(0.2f);

            // Mais um corte: a forma fica no mesmo sítio da madeira.
            yield return ClickUi("tool-Lamina");
            yield return Wait(0.4f);
            Check(w.Selected == 1 && w.marks.Count == 1 && w.marks[0].fit is Workshop.Fit.Cabe or Workshop.Fit.Tirada, "no passo seguinte continua lá: " + Fits());
            Shot("guia_passo2");
            yield return Wait(0.2f);
            yield return ClickUi("ws-test");
            yield return Wait(0.6f);
            Check(w.Testing && !Seen(Root.Q("ws-marks")), "a testar não se vê");
            yield return ClickUi("ws-test");
            yield return Wait(0.4f);
            yield return ClickUi("tool-Rotador");
            yield return Wait(0.4f);
            Check(!Seen(Root.Q("ws-marks")), "num passo que não corta também não");
            yield return Tap(Key.LeftCtrl, Key.Z);
            yield return Wait(0.3f);
            yield return ClickUi("ws-marks");
            yield return Wait(0.3f);
            yield return ClickUi("ws-mark-off-0");
            yield return Wait(0.2f);
            Check(w.marks.Count == 0, "o caixote tira a forma");

            // No desenho da fresa vê-se o contorno por baixo da linha.
            w.AddMark("Triângulo de teste", wedge);
            yield return ClickUi("tool-Fresa");
            yield return Wait(0.3f);
            w.Draft.steps[w.Selected].path = MillPath.Desenho;
            w.Changed(true);
            w.OpenSketch();
            yield return Wait(0.8f);
            Check(w.Sketching, "o ecrã de desenho abre com a forma");
            Shot("guia_desenho");
            yield return Wait(0.2f);
            yield return ClickUi("sk-done");
            yield return Wait(0.4f);
            yield return ClickUi("ws-exit");
            yield return Wait(0.3f);
            g.OpenWorkshop(g.library.Find(bp.id));
            yield return Wait(0.5f);
            Check(w.marks.Count == 1, "ao voltar à mesma máquina, a forma ainda lá está");

            // No jato de água, em cima da chapa.
            var jet = new MachineBlueprint { name = "Jato guia", cell = MachineKind.Jato, sheet = Offcut.Saida2, rawForm = RawForm.Chapa, rawOf = Substance.Vidro, glass = MachineBlueprint.Bought };
            jet.steps.Add(new ToolStep { type = ToolType.Fresa, mill = MillMode.Recorte, path = MillPath.Retangulo, diameter = GlassCell.Kerf, depth = 1, keepOut = true, offcut = Offcut.Saida1, size = new Vector3(0.4f, 1, 0.4f) });
            g.library.Save(jet);
            yield return ClickUi("ws-exit");
            yield return Wait(0.3f);
            g.OpenWorkshop(jet);
            yield return Wait(0.8f);
            Check(Seen(Root.Q("ws-marks")), "no jato de água também há");
            yield return ClickUi("ws-marks");
            yield return Wait(0.3f);
            yield return Pick("Rampa");
            Check(w.marks.Count == 1 && w.marks[0].fit is Workshop.Fit.Fundo or Workshop.Fit.Fora, "uma peça grossa não cabe na chapa, e diz porquê: " + Fits());
            Shot("guia_vidro");
            yield return Wait(0.2f);
            yield return ClickUi("ws-exit");
        }
    }
}
