using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Arrastar um passo da Oficina para mudar a ordem (-parte ordem).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator OrderClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            g.simSpeed = 0;
            string Order() => string.Join(" ", w.Draft.steps.ConvertAll(s => s.type == ToolType.Lamina ? "L" + Mathf.RoundToInt(s.yaw) : "B" + Mathf.RoundToInt(s.diameter * 100)));
            Vector2 At(int i) => ScreenOf(Root.Q("ws-frame-" + i));
            string Seen4() => string.Join("", Enumerable.Range(0, 4).OrderBy(i => Root.Q("ws-frame-" + i).worldBound.x).Select(i => i.ToString()));
            var bp = new MachineBlueprint { name = "Ordem", rawForm = RawForm.Barra, rawOf = Substance.Madeira };
            ToolStep Hole(float d, float z) => new ToolStep { type = ToolType.Broca, diameter = d, pos = new Vector3(0.5f, 0.5f, z) };
            ToolStep Cut(float yaw, Vector3 at) => new ToolStep { type = ToolType.Lamina, tilt = 90, yaw = yaw, pos = at };
            bp.steps.AddRange(new[] { Hole(0.1f, 0.3f), Cut(270, new Vector3(0.5f, 0.5f, 0.8f)), Hole(0.2f, 0.6f), Cut(0, new Vector3(0.8f, 0.5f, 0.5f)) });
            g.OpenWorkshop(bp);
            yield return Wait(1);
            string first = Order();
            Check(w.Draft.steps.Count == 4, "quatro passos: " + first);

            // Levar o 4 para o princípio, a parar a meio para ver.
            yield return MoveTo(At(3));
            yield return Press(true);
            yield return MoveTo(At(1), 20);
            yield return Wait(0.35f);
            Shot("na_mao");
            yield return Wait(0.3f);
            Check(Seen4() == "0312" && Order() == first, $"com o quadro na mão, os outros abrem lugar: {Seen4()}");
            yield return MoveTo(ScreenOf(Root.Q("ws-frame-0")) + new Vector2(-30, 0), 12);
            yield return Wait(0.3f);
            yield return Press(false);
            yield return Wait(0.5f);
            Check(Order() == "L0 B10 L270 B20" && w.Selected == 0, $"o último passou para primeiro e fica escolhido: {Order()}");
            Check(Root.Q("ws-frame-0").ClassListContains("on") && Mathf.Abs(Root.Q("ws-frame-3").worldBound.xMax - Root.Q("ws-frame-0").worldBound.xMin - 3 * (Root.Q("ws-frame-1").worldBound.xMin - Root.Q("ws-frame-0").worldBound.xMin) - Root.Q("ws-frame-0").worldBound.width) < 3, $"a fila volta a ficar direita ({string.Join(" ", Enumerable.Range(0, 4).Select(i => Root.Q("ws-frame-" + i).worldBound.x.ToString("0.0")))})");
            Shot("largado");
            yield return Wait(0.3f);

            yield return Drag(At(0), At(2) - At(0), 20);
            yield return Wait(0.4f);
            Check(Order() == "B10 L270 L0 B20", $"o 1 para o lugar do 3: {Order()}");
            yield return Drag(At(1), new Vector2(600, 0), 20);
            yield return Wait(0.4f);
            Check(Order() == "B10 L0 B20 L270", $"largar para lá do fim põe-no em último: {Order()}");
            yield return ClickUi("ws-undo");
            yield return ClickUi("ws-undo");
            yield return ClickUi("ws-undo");
            yield return Wait(0.3f);
            Check(Order() == first, $"voltar atrás desfaz as três trocas: {Order()}");
            yield return Drag(At(2), new Vector2(20, 0), 6);
            yield return Wait(0.3f);
            Check(Order() == first, "largar no mesmo sítio não muda nada");
            yield return ClickUi("ws-frame-1");
            yield return Wait(0.3f);
            Check(w.Selected == 1 && Order() == first, "um clique continua só a escolher");
            yield return ClickUi("ws-twin-1");
            yield return Wait(0.3f);
            Check(w.Draft.steps.Count == 5, "o ícone de copiar continua a funcionar");
            for (int k = 0; k < 5; k++) { yield return ClickUi("ws-twin-" + w.Selected); yield return Wait(0.15f); }
            var last = w.Draft.steps[9];
            yield return Drag(At(9), At(0) - At(9), 30);
            yield return Wait(0.4f);
            Check(w.Draft.steps.Count == 10 && w.Draft.steps[0] == last, "com 10 passos, o último vai para primeiro");
            Shot("dez");
            yield return Wait(0.3f);
        }
    }
}
