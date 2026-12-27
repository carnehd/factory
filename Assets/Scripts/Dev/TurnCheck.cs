using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>A garra a rodar peças (-parte rodar): nunca entram na mesa, e no fim ficam onde vão ficar.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator TurnRules()
        {
            var shapes = new List<(string name, PartShape s)>();
            foreach (RawForm f in System.Enum.GetValues(typeof(RawForm))) shapes.Add((f.ToString(), PartShape.Raw(f)));
            // Uma peça sem simetria nenhuma, para se ver se o meio dela foge.
            var odd = Processor.Apply(PartShape.Raw(RawForm.Cubo), new ToolStep { type = ToolType.Lamina, tilt = 30, yaw = 25, pos = new Vector3(0.6f, 0.6f, 0.5f) }).main;
            shapes.Add(("torta", odd));
            var place = new GameObject("Rodar peças").transform;
            float deepest = 0, jump = 0, start = 0, rough = 0;
            string deepAt = "", jumpAt = "", far = "";
            int turns = 0;
            foreach (var (name, s) in shapes)
                for (int axis = 0; axis < 3; axis++)
                    foreach (float angle in new[] { -90f, 90, 180, 45, -30, 135 })
                    {
                        var step = new ToolStep { type = ToolType.Rotador, axis = axis, angle = angle };
                        var bp = new MachineBlueprint { steps = { step } };
                        var tool = new ToolVisual(step, place);
                        var whole = Processor.Apply(s, step);
                        var points = s.polys.SelectMany(p => p.v).Select(v => v.ToVector3()).Distinct().ToArray();
                        string what = $"{name}, eixo {axis}, {angle:0}°";
                        Vector3 last = default;
                        for (int i = 0; i <= 100; i++)
                        {
                            tool.DeformPart(null, s, i / 100f, out var at, out var q);
                            float low = points.Min(p => at.y + (q * p).y * PartItem.Scale) - BeltPath.Top;
                            if (low < deepest) (deepest, deepAt) = (low, what);
                            if (i == 0) start = Mathf.Max(start, (at - ToolVisual.Center(s)).magnitude);
                            else rough = Mathf.Max(rough, (at - last).magnitude);
                            last = at;
                        }
                        float gap = (last + whole.mainCenter * PartItem.Scale - ToolVisual.Center(whole.main)).magnitude;
                        if (gap > jump) (jump, jumpAt) = (gap, what);
                        float need = ArmReach.Need(bp, ArmReach.Key(bp), s);
                        if (ArmReach.Lacks(need)) far += $"{what}: {need * 100:0} cm; ";
                        Kit.DestroyTree(tool.root);
                        turns++;
                    }
            Check(deepest > -0.002f, $"em {turns} voltas nenhuma peça entra na mesa (pior {deepest * 100:0.00} cm {deepAt})");
            Check(jump < 0.002f, $"e no fim está logo no sítio, sem saltar (pior {jump * 100:0.00} cm {jumpAt})");
            Check(start < 0.0005f && rough < 0.06f, $"começa onde estava e anda sem saltos ({rough * 100:0.0} cm por centésimo)");
            Check(far == "", "o braço normal chega a todas: " + far);
            Kit.DestroyTree(place.gameObject);

            // Numa máquina a trabalhar: a tábua fica de pé, pousada.
            var hold = new GameObject("Máquina").transform;
            var core = new MachineCore(ReachTrial.Make("Rodar", 0, new ToolStep { type = ToolType.Rotador, axis = 0, angle = 90 }), hold, new TurnedOut());
            var board = new PartItem(PartShape.Raw(RawForm.Tábua), hold);
            core.Receive(board);
            float under = 0, was = -1, hop = 0;
            for (int i = 0; i < 400 && TurnedOut.got == null; i++)
            {
                core.Tick(0.02f);
                float low = board.Shape.polys.SelectMany(p => p.v).Min(v => hold.InverseTransformPoint(board.t.TransformPoint(v.ToVector3())).y) - BeltPath.Top;
                under = Mathf.Min(under, low);
                if (was > -1) hop = Mathf.Max(hop, Mathf.Abs(low - was));
                was = low;
            }
            Check(TurnedOut.got == board && under > -0.003f, $"na máquina a tábua roda e sai sem entrar na mesa ({under * 100:0.00} cm)");
            Check(hop < 0.03f, $"nem saltar ({hop * 100:0.0} cm)");
            yield return null;
        }

        sealed class TurnedOut : IMachineHost
        {
            public static PartItem got;
            public TurnedOut() => got = null;
            public bool TryReserveOut(int slot, PartItem item) => true;
            public void PushOut(int slot, PartItem item) => got = item;
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>As setas de rodar na Oficina, com o rato (-parte rodar).</summary>
        IEnumerator TurnClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            string Steps() => string.Join(" ", w.Draft.steps.ConvertAll(s => s.type == ToolType.Rotador ? $"{"XYZ"[s.axis]}{s.angle:0}" : s.type.ToString())) + $" [{w.Selected}]";
            TurnArrows.Arrow A(int axis, int sign) => w.arrows.arrows.First(a => a.axis == axis && a.sign == sign);
            bool Warns(string says) => Root.Query<Label>().ToList().Any(l => Seen(l) && l.text != null && l.text.Contains(says));
            float low = 0;
            IEnumerator Turn(int axis, int sign, string shot = null)
            {
                yield return Click(w.arrows.At(g.rig.cam, A(axis, sign)));
                if (!w.Spinning) yield break;
                if (w.arrows.Shown) Check(false, "as setas ficaram à vista durante a volta");
                bool taken = false;
                while (w.Spinning)
                {
                    low = Mathf.Min(low, w.Lowest() - w.StageTop);
                    if (shot != null && !taken && w.TurnedSoFar > 0.55f) { taken = true; Shot(shot); }
                    yield return null;
                }
                yield return Wait(0.5f);
            }
            var bp = ReachTrial.Make("Tábua", 0);
            bp.rawForm = RawForm.Tábua;
            g.library.Save(bp);
            g.OpenWorkshop(bp);
            yield return Wait(0.8f);
            yield return ClickText("Tábua");
            yield return ClickUi("tool-Rotador");
            yield return Wait(0.4f);
            if (w.arrows == null) { Check(false, "não há setas"); yield break; }
            Check(Steps() == "Y0 [0]" && w.arrows.Shown && Warns("Clica numa seta"), "o passo Rodar começa parado, à espera de um clique: " + Steps());
            var cam = g.rig.cam;
            Check(w.arrows.arrows.All(a => w.arrows.Pick(cam, w.arrows.At(cam, a)) == a), "as seis setas apanham-se cada uma no seu sítio");
            foreach (var a in w.arrows.arrows) { var p = w.arrows.At(cam, a); yield return MoveTo(p); Check(!g.hud.PointerOverUi() && w.arrows.Over == a && Warns(a.name), $"o rato em cima diz «{a.Says}»"); }
            Shot("rodar_setas");
            yield return Wait(0.2f);
            var raw = w.Shown.size;
            yield return Turn(0, 1, "rodar_volta");
            Check(Steps() == "X90 [0]" && Mathf.Abs(w.Shown.size.y - raw.z) < 0.001f && w.arrows.Shown, $"seta azul: {Steps()}, {w.Shown.size}");
            Shot("rodar_depois");
            yield return Wait(0.2f);
            yield return Turn(0, 1);
            Check(Steps() == "X180 [0]", "outra vez na mesma: " + Steps());
            yield return Turn(0, 1);
            Check(Steps() == "X-90 [0]", "e outra: " + Steps());
            yield return Turn(2, 1);
            Check(Steps() == "X-90 Z90 [1]", "a verde faz um passo novo: " + Steps());
            yield return Turn(1, -1);
            Check(Steps() == "X-90 Z90 Y-90 [2]", "a amarela outro: " + Steps());
            yield return Turn(1, 1);
            Check(Steps() == "X-90 Z90 [1]", "e a contrária tira-o: " + Steps());
            Check(low > -0.004f, $"a peça nunca entrou na mesa ({low * 100:0.0} cm)");
            yield return Tap(Key.LeftCtrl, Key.Z);
            Check(Steps() == "X-90 Z90 Y-90 [2]", "Ctrl+Z desfaz um clique: " + Steps());

            // O que já havia: a caixa onde se escreve o ângulo, os botões e as direções.
            IEnumerator Write(string v)
            {
                yield return ClickUi("ws-number-Ângulo");
                yield return Wait(0.2f);
                var f = Root.Q("ws-number-Ângulo").Q<TextField>();
                Check(f != null, "clicar na caixa do ângulo deixa escrever");
                if (f != null) { f.value = v; f.Blur(); }
                yield return Wait(0.3f);
            }
            Check(Seen(Root.Q("ws-number-Ângulo")), "a caixa do ângulo está à vista ao lado das setas");
            yield return Write("37");
            Check(Steps() == "X-90 Z90 Y37 [2]" && w.arrows.Shown, "o que se escreve fica: " + Steps());
            Shot("rodar_escrito");
            yield return Wait(0.2f);
            yield return Turn(1, 1);
            Check(Steps() == "X-90 Z90 Y127 [2]", "uma seta soma 90° ao que se escreveu: " + Steps());
            yield return ClickText("180°");
            Check(Steps() == "X-90 Z90 Y180 [2]", "os botões também: " + Steps());
            yield return ClickText("Para o lado");
            Check(Steps() == "X-90 Z90 Z180 [2]", "e as direções: " + Steps());

            // Arrastar fora das setas continua a rodar a vista; carregar numa seta não.
            var eye = cam.transform.position;
            yield return ClickUi("ws-test");
            yield return Wait(1);
            Check(w.Testing && !w.arrows.Shown, "a testar não há setas");
            yield return ClickUi("ws-test");
            yield return Wait(0.5f);
            Check(!w.Testing && w.arrows.Shown, "e voltam no fim");
            yield return Click(w.arrows.At(cam, A(0, -1)));
            yield return Tap(Key.LeftCtrl, Key.Z);
            Check(!w.Spinning && w.arrows.Shown && Steps() == "X-90 Z90 Z180 [2]", "desfazer a meio da volta não estraga nada: " + Steps());
            yield return Click(w.arrows.At(cam, A(0, -1)));
            yield return ClickUi("ws-exit");
            yield return Wait(0.4f);
            Check(!w.IsOpen && !w.Spinning, "sair a meio da volta também não");
        }
    }
}
