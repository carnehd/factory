using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>A etiqueta da versão ao lado do nome, na Oficina (-parte versao).</summary>
        IEnumerator EditionClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            Check(Edition.Split("cubo v2") == ("cubo", 2) && Edition.Split("cubo") == ("cubo", 0) && Edition.Split("nav2") == ("nav2", 0) && Edition.Split("v2") == ("v2", 0) && Edition.Split("cubo v0") == ("cubo v0", 0), "separa o nome da versão");
            string Tag() => Root.Q<Button>("ws-version").text;
            string Field() => Root.Q<TextField>("ws-name").value;
            var bp = ReachTrial.Make("cubo v2", 0, new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, 0.5f, 0.5f) });
            g.library.Save(bp);
            g.OpenWorkshop(bp);
            yield return Wait(0.6f);
            Check(Field() == "cubo" && Tag() == "v2", $"«cubo v2» abre como {Field()} e {Tag()}");
            Shot("versao");
            yield return Wait(0.2f);
            yield return ClickUi("ws-version");
            yield return ClickUi("ws-version");
            Check(Tag() == "v4" && w.Draft.name == "cubo v4", "dois cliques: " + w.Draft.name);
            Root.Q<TextField>("ws-name").value = "caixa";
            yield return null;
            Check(w.Draft.name == "caixa v4", "mudar o nome não perde a versão: " + w.Draft.name);
            Root.Q<TextField>("ws-name").value = "caixa v7";
            yield return null;
            Check(w.Draft.name == "caixa v7" && Tag() == "v7", "escrever a versão no nome também serve: " + w.Draft.name + " " + Tag());
            yield return ClickUi("ws-keep");
            yield return Wait(0.4f);
            Check(g.library.items.Count(b => b.name == "caixa v7") == 1 && Field() == "caixa" && Tag() == "v7", "guardada com a versão");
            yield return ClickUi("ws-copy");
            yield return Wait(0.2f);
            yield return ClickUi("ws-copy-" + Substance.Madeira);
            yield return Wait(0.4f);
            Check(Edition.Split(w.Draft.name) == ("caixa (cópia)", 7), "a cópia fica com a versão: " + w.Draft.name);
            var box = Root.Q("ws-version").parent.worldBound;
            Check(Root.Q("ws-delete").worldBound.xMax <= box.xMax + 1 && Root.Q("ws-version").worldBound.xMax <= Root.Q("ws-keep").worldBound.xMin + 1, "a barra do nome cabe toda");
            g.CloseWorkshop(null);
            yield return Wait(0.2f);

            // Na fábrica: mudar só uma dá-lhe a versão seguinte que estiver livre.
            var first = g.library.items.First(b => b.name == "caixa v7");
            var m = g.PlaceMachine(first, new Vector2Int(12, 12), 0);
            var other = first.Clone(false);
            other.steps[0].pos = new Vector3(0.5f, 0.3f, 0.5f);
            Check(m != null && g.Keep(other, m, false).name == "caixa v8" && first.name == "caixa v7", "«Só esta» faz a versão seguinte");
        }
    }
}
