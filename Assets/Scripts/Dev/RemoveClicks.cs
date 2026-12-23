using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O botão de remover da janela Adicionar máquina, com o rato (-parte remover).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator RemoveClicks()
        {
            var g = Game.I;
            bool Says(string text) => Root.Query<Label>().ToList().Any(l => l.text == text && Seen(l));
            var bp = g.library.items[0];
            string id = "design-remove-" + bp.id;
            int count = g.library.items.Count, placed = g.grid.entities.Count(e => e is Machine m && m.bp.id == bp.id);
            g.hud.Open(Hud.Window.Add);
            yield return Wait(0.5f);
            int bins = Root.Query<VisualElement>().ToList().Count(e => e.name != null && e.name.StartsWith("design-remove-") && Seen(e));
            Check(bins == count, $"cada desenho tem o botão, e a cabine não ({bins} de {count})");
            Shot("remover_lista");
            yield return Wait(0.3f);
            yield return ClickUi(id);
            yield return Wait(0.3f);
            string there = placed == 0 ? "Não há nenhuma na fábrica." : placed == 1 ? "Há 1 na fábrica. Fica lá." : $"Há {placed} na fábrica. Ficam lá.";
            Check(g.library.items.Count == count && Says($"Remover {bp.name}?") && Says(there), "o clique só pergunta: " + there);
            Shot("remover_pergunta");
            yield return Wait(0.3f);
            yield return ClickUi("design-keep");
            yield return Wait(0.3f);
            Check(g.library.items.Count == count && Seen(Root.Q(id)), "Cancelar deixa tudo como estava");
            yield return ClickUi(id);
            yield return Wait(0.3f);
            yield return ClickUi("design-sure");
            yield return Wait(0.3f);
            Check(g.library.items.Count == count - 1 && !g.library.items.Contains(bp) && Says("Removida da lista."), "Remover tira-o da lista");
            Check(g.grid.entities.Count(e => e is Machine m && m.bp.id == bp.id) == placed, "e as máquinas ficam na fábrica");
            Shot("remover_feito");
            yield return Wait(0.3f);
            yield return ClickUi("design-undo");
            yield return Wait(0.3f);
            Check(g.library.items.IndexOf(bp) == 0 && Seen(Root.Q(id)), "Anular trá-lo de volta ao mesmo lugar");
            yield return ClickUi(id);
            yield return Wait(0.2f);
            yield return ClickUi("design-sure");
            yield return Wait(0.2f);
            yield return ClickUi("window-close");
            yield return Wait(0.3f);
            g.hud.Open(Hud.Window.Add);
            yield return Wait(0.4f);
            Check(!Seen(Root.Q("design-undo")) && !Seen(Root.Q(id)) && g.library.items.Count == count - 1, "fechar a janela arruma o que se removeu");
        }
    }
}
