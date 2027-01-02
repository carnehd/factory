using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Ao abrir um menu ou mudar de separador, as imagens já lá estão (-parte imagens). Com -parte imagensantes mede como era sem as preparar.</summary>
    public sealed partial class AutoTest
    {
        /// <summary>Em nenhum cartão de adicionar há preço: está na etiqueta do rato.</summary>
        IEnumerator CardPrices()
        {
            string[] kinds = { "machine-", "tube-", "page-machine-", "page-tube-", "belt-0", "belt-1", "belt-2", "belt-3", "belt-4", "belt-5", "belt-6", "belt-gauge", "corner-", "cross-", "lift-", "oval-", "shelf-material-", "store-rack", "mode-dock", "truck-type-", "space-factory", "space-store", "floor-0", "floor-1", "floor-2", "floor-3", "floor-4", "floor-5", "mark-" };
            var seen = new HashSet<string>();
            var bad = new List<string>();
            void Look()
            {
                foreach (var c in Root.Query<VisualElement>().Where(e => e.name != null && kinds.Any(k => e.name.StartsWith(k)) && e.name != "mark-put" && e.resolvedStyle.height > 60).ToList().Where(Seen))
                {
                    seen.Add(c.name);
                    string inside = string.Join(" ", c.Query<Label>().ToList().Select(l => l.text));
                    if (inside.Contains("€") || inside.Contains("Grátis")) bad.Add(c.name + " mostra " + inside);
                    else if (!(c.tooltip ?? "").Contains("€") && !(c.tooltip ?? "").Contains("grátis") && c.name != "mark-apagar") bad.Add(c.name + " sem preço na etiqueta");
                    foreach (var l in c.Query<Label>().ToList()) if (l.worldBound.yMax > c.worldBound.yMax + 0.5f) bad.Add(c.name + " com o nome cortado");
                }
            }
            Look();
            yield return ClickUi("window-close");
            yield return Wait(0.3f);
            int shot = 0;
            foreach (string id in new[] { "file-group-1", "file-group-2", "file-group-3", "file-group-4", "bar-belts", "belt-tab-1", "belt-tab-2", "belt-tab-3", "belt-tab-4", "belt-tab-5", "bar-store", "store-tab-1", "store-tab-2", "store-tab-3", "bar-space", "space-tab-1", "space-tab-2", "space-tab-3" })
            {
                if (id == "file-group-1" && !Seen(Root.Q(id))) { yield return ClickUi("bar-machines"); yield return Wait(0.2f); }
                yield return ClickUi(id);
                yield return Wait(0.25f);
                Look();
                if (id is "file-group-1" or "belt-tab-1" or "belt-tab-2" or "belt-tab-3" or "store-tab-1" or "store-tab-3" or "space-tab-1" or "space-tab-3") { Shot("c" + shot++); yield return Wait(0.15f); }
            }
            Check(bad.Count == 0 && seen.Count > 45, $"nos {seen.Count} cartões de adicionar o preço só está na etiqueta do rato {string.Join("; ", bad)}");
            yield return ClickUi("bar-machines");
            yield return Wait(0.2f);
            yield return ClickUi("add-machine");
        }

        IEnumerator PictureParts()
        {
            var g = Game.I;
            bool ready = !Hud.noWarm;
            g.hud.ShowCard(null);
            if (ready)
            {
                float from = Time.unscaledTime;
                var frames = new List<float>();
                while (!g.hud.Warmed && Time.unscaledTime - from < 45) { yield return null; frames.Add(Time.unscaledDeltaTime * 1000); }
                frames.Sort();
                log.Add($"      (prontas {Time.unscaledTime - from:0.0} s depois; {g.hud.PicturesMade} imagens; por imagem do jogo: meio {frames[frames.Count / 2]:0} ms, uma em cem acima de {frames[frames.Count * 99 / 100]:0} ms, pior {frames.Last():0} ms)");
                Check(g.hud.Warmed, "as imagens dos menus ficam todas prontas sozinhas");
            }
            else yield return Wait(1);
            var late = new List<string>();
            float all = 0, longest = 0;
            if (!Seen(Root.Q("file-group-1"))) { yield return ClickUi("bar-machines"); yield return Wait(0.3f); }
            foreach (string id in new[] { "file-group-1", "file-group-2", "file-group-3", "file-group-4", "bar-belts", "belt-tab-1", "belt-tab-2", "belt-tab-3", "belt-tab-4", "belt-tab-5", "bar-store", "store-tab-0", "store-tab-1", "store-tab-2", "store-tab-3",
                "bar-space", "space-tab-1", "bar-orders", "orders-tab-1", "bar-material", "bar-more", "bar-parts", "parts-area-1", "parts-area-2", "parts-area-3", "bar-machines", "add-machine" })
            {
                if (!Seen(Root.Q(id)) && Root.Q("window-close") is VisualElement x && Seen(x)) { yield return Click(ScreenOf(x)); yield return Wait(0.3f); }
                if (!Seen(Root.Q(id))) { yield return Wait(0.3f); }
                if (!Seen(Root.Q(id))) { Check(false, "não encontrei " + id); continue; }
                int before = g.hud.PicturesMade;
                yield return Click(ScreenOf(Root.Q(id)));
                float from = Time.unscaledTime;
                int frames = 0;
                while (g.hud.PicturesLeft > 0 && Time.unscaledTime - from < 5) { yield return null; frames++; longest = Mathf.Max(longest, Time.unscaledDeltaTime); }
                float took = (Time.unscaledTime - from) * 1000;
                all += took;
                if (g.hud.PicturesMade > before && (!ready || took > 60)) late.Add($"{id}: {g.hud.PicturesMade - before} imagens em {took:0} ms");
                yield return Wait(0.25f);
            }
            log.Add($"      (à espera de imagens, ao todo: {all:0} ms; a imagem do jogo mais demorada: {longest * 1000:0} ms)");
            if (ready) Check(late.Count == 0, "nenhum separador nem menu espera por imagens" + (late.Count > 0 ? ": " + string.Join("; ", late) : ""));
            else foreach (string l in late) log.Add("      (" + l + ")");
            yield return CardPrices();
            yield return Wait(0.3f);
            Shot("todas_as_maquinas");
            yield return Wait(0.3f);
            yield return ClickUi("window-close");
            yield return Wait(0.3f);
            if (!Seen(Root.Q("file-group-1"))) { yield return ClickUi("bar-machines"); yield return Wait(0.3f); }
            foreach (string id in new[] { "file-group-1", "bar-belts", "belt-tab-3", "store-tab-3" })
            {
                yield return ClickUi(id);
                yield return Wait(0.3f);
                if (id == "bar-belts")
                {
                    var card = Root.Q("belt-3");
                    Check(card.Query<Label>().ToList().TrueForAll(l => !l.text.Contains("€")), "o cartão de um tapete não tem preço");
                    yield return MoveTo(ScreenOf(card));
                    yield return Wait(0.8f);
                    Check(Root.Query<Label>().ToList().Exists(l => Seen(l) && l.text == "Roldanas: " + Ui.Euro(Balance.BeltPrice(ConveyorKind.Roldanas)) + " por célula"), "com o rato por cima, aparece o preço");
                }
                Shot(id.Replace('-', '_'));
                yield return Wait(0.3f);
            }
        }
    }
}
