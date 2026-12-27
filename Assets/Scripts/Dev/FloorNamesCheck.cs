using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>Os nomes dos chãos leem-se inteiros nos botões e na barra de quem aplica (-parte chao).</summary>
        IEnumerator FloorNames()
        {
            var g = Game.I;
            yield return ClickUi("mode-floor");
            yield return Wait(0.4f);
            for (int i = 0; i < FloorFinish.All.Length; i++)
            {
                string name = FloorFinish.All[i].name;
                var b = Root.Q("floor-" + i);
                var l = b?.Query<Label>().ToList().FirstOrDefault(x => x.text == name);
                float need = l == null ? 0 : l.MeasureTextSize(name, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                bool lines = l != null && l.resolvedStyle.whiteSpace == WhiteSpace.Normal;
                Check(l != null && Seen(l) && (need <= l.contentRect.width + 1 || lines) && b.worldBound.Contains(l.worldBound.min) && l.worldBound.xMax <= b.worldBound.xMax + 1 && l.worldBound.yMax <= b.worldBound.yMax + 1, $"«{name}» cabe no botão ({need:0} em {l?.contentRect.width:0})");
            }
            Shot("chao_lista");
            yield return Wait(0.2f);
            yield return ClickUi("floor-" + FloorPlan.Steel);
            yield return Wait(0.3f);
            Check(g.build.Laying == FloorPlan.Steel && Root.Query<Label>().ToList().Any(l => Seen(l) && l.text == "Chão reforçado"), "e escolhido também se lê");
            Shot("chao_escolhido");
            yield return Wait(0.2f);
        }
    }
}
