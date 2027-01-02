using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>A página das Peças: cada área, cada peça e cada componente (-parte menus5).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator PagesParts()
        {
            var g = Game.I;
            g.simSpeed = 0;
            g.hud.ShowCard(null);
            yield return Wait(0.5f);
            string Fits()
            {
                var bad = new List<string>();
                var x = Root.Q("window-close");
                if (x == null) return "não há página";
                var r = x.parent.parent.worldBound;
                foreach (var l in x.parent.parent.Query<Label>().ToList())
                {
                    if (!Seen(l) || l.text == "") continue;
                    if (l.resolvedStyle.fontSize < 15.9f) bad.Add($"«{l.text}» pequeno");
                    bool wraps = l.resolvedStyle.whiteSpace == WhiteSpace.Normal;
                    var need = l.MeasureTextSize(l.text, wraps ? l.contentRect.width + 1 : 0, wraps ? VisualElement.MeasureMode.Exactly : VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                    var box = l.parent.parent.worldBound;
                    if (!wraps && need.x > l.contentRect.width + 1.5f || l.worldBound.xMax > r.xMax || l.worldBound.yMax > r.yMax || l.worldBound.yMax > box.yMax + 1 || l.worldBound.yMin < box.yMin - 1) bad.Add($"«{l.text}» não cabe");
                }
                if (Root.Q(className: "bar") is VisualElement bar && bar.worldBound.Overlaps(r)) bad.Add("a barra por baixo");
                return string.Join("; ", bad.Distinct());
            }
            yield return ClickUi("bar-more");
            yield return Wait(0.3f);
            yield return ClickUi("bar-parts");
            yield return Wait(1);
            Check(Root.Q("parts-area-0") != null && Seen(Root.Q("parts-price")), "Mais, Peças abre o catálogo");
            int areas = 0, pieces = 0, bits = 0;
            float tall = 0;
            string wrong = "";
            for (int a = 0; Root.Q("parts-area-" + a) != null; a++)
            {
                yield return ClickUi("parts-area-" + a);
                yield return Wait(0.25f);
                areas++;
                for (int i = 0; Root.Q("parts-item-" + i) != null; i++)
                {
                    yield return ClickUi("parts-item-" + i);
                    yield return Wait(0.12f);
                    pieces++;
                    string bad = Fits();
                    if (bad != "") wrong += $"[{a}.{i}] {bad} ";
                    float now = Root.Q("window-close").parent.parent.worldBound.height;
                    if (tall > 0 && Mathf.Abs(now - tall) > 1) wrong += $"[{a}.{i}] a página muda de altura, {tall:0} para {now:0} ";
                    tall = now;
                    bool single = Root.Q("parts-bit-0") == null;
                    if (single != (Root.Q("parts-how") != null)) wrong += $"[{a}.{i}] sem o modo de fazer ";
                    if (single) continue;
                    if (i == 0) Shot("pecas_componentes_" + a);
                    if (i == 0) yield return Wait(0.3f);
                    for (int b = 0; Root.Q("parts-bit-" + b) != null; b++)
                    {
                        yield return ClickUi("parts-bit-" + b);
                        yield return Wait(0.08f);
                        bits++;
                        bad = Fits();
                        if (bad != "" || Root.Q("parts-how") == null) wrong += $"[{a}.{i}.{b}] {bad} ";
                    }
                    Shot($"pecas_componente_{a}_{i}");
                    yield return Wait(0.3f);
                }
                Shot("pecas_area_" + a);
                yield return Wait(0.3f);
            }
            Check(wrong == "", $"tudo no sítio em {areas} áreas, {pieces} peças e {bits} componentes: {wrong}");
            Check(pieces + 1 - 0 >= g.orders.Known.Count() - 3, $"estão as peças todas dos pedidos: {pieces} de {g.orders.Known.Count()}, com as 4 do foguetão numa só");
            yield return ClickUi("parts-area-0");
            yield return Wait(0.2f);
            yield return ClickUi("parts-big");
            yield return Wait(0.6f);
            Shot("pecas_em_grande");
            yield return Wait(0.3f);
            g.hud.Back();
            yield return Wait(0.2f);
            g.hud.Back();
            yield return Wait(0.2f);
            Check(Root.Q("parts-area-0") == null && !g.hud.MenuOpen, "o Esc fecha a peça em grande, e depois a página");
        }
    }
}
