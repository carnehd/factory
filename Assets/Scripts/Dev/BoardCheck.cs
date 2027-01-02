using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O quadro do pedido abre e fecha logo com o clique, também com um pedido de muitas peças (-parte quadro). Com um fabrica.json na pasta, abre essa fábrica.</summary>
    public sealed partial class AutoTest
    {
        IEnumerator BoardParts()
        {
            var g = Game.I;
            g.hud.ShowCard(null);
            yield return Wait(1.5f);
            Check(g.orders.Current.parts?.Length > 10, $"o pedido é o de muitas peças: {g.orders.Current.title}, numa fábrica com {g.grid.entities.Count} coisas");
            float usual = 0;
            for (int i = 0; i < 30; i++) { yield return null; usual += Time.unscaledDeltaTime / 30; }
            float worst = 0;
            for (int turn = 0; turn < 3; turn++)
            {
                yield return Wait(0.15f);
                yield return MoveTo(ScreenOf(Root.Q("board-more")));
                yield return Wait(0.13f * (turn + 1));
                yield return Press(true);
                yield return Press(false);
                float from = Time.unscaledTime, longest = 0, open = -1, all = -1;
                while (Time.unscaledTime - from < 4 && all < 0)
                {
                    longest = Mathf.Max(longest, Time.unscaledDeltaTime);
                    if (open < 0 && Seen(Root.Q("board-part-0"))) open = Time.unscaledTime - from;
                    if (open >= 0 && g.hud.PicturesLeft == 0) all = Time.unscaledTime - from;
                    yield return null;
                }
                worst = Mathf.Max(worst, open < 0 ? 9 : open);
                Check(open >= 0 && open < 0.1f, $"abre logo: {open * 1000:0} ms");
                Check(all >= 0 && all < 0.4f, $"com as imagens todas: {all * 1000:0} ms");
                Check(longest < Mathf.Max(0.05f, usual * 3), $"sem prender o jogo: a imagem mais demorada levou {longest * 1000:0} ms, e o normal são {usual * 1000:0}");
                if (turn == 0) { Shot("quadro_aberto"); yield return Wait(0.4f); }
                yield return Press(true);
                yield return Press(false);
                from = Time.unscaledTime;
                while (Seen(Root.Q("board-part-0")) && Time.unscaledTime - from < 2) yield return null;
                Check(Time.unscaledTime - from < 0.1f, $"e fecha logo: {(Time.unscaledTime - from) * 1000:0} ms");
            }
            log.Add($"      (o pior a abrir: {worst * 1000:0} ms)");

            // As peças, uma por linha.
            yield return ClickUi("board-more");
            yield return Wait(0.6f);
            Rect At(string id) => Root.Q(id).worldBound;
            ScrollView List() => Root.Q<ScrollView>("board-list");
            bool Fits() => Root.Q("board").worldBound.yMax <= Root.worldBound.yMax + 1;
            bool Whole(string id) => At(id).yMin >= List().contentViewport.worldBound.yMin - 1 && At(id).yMax <= List().contentViewport.worldBound.yMax + 1;
            int count = g.orders.Current.parts.Length;
            Check(Root.Q("board-part-" + (count - 1)) != null && Mathf.Abs(At("board-part-0").x - At("board-part-1").x) < 1 && At("board-part-1").yMin >= At("board-part-0").yMax, $"as {count} peças estão uma por linha");
            Check(Fits(), "o quadro cabe no ecrã");
            Check(!Root.Query(className: "warn-card").ToList().Exists(Seen), "não há avisos à direita");
            Check(Root.Q("board-part-0").Query<Label>().ToList().Count == 1 && At("board-part-0").width > 280, "cada peça é a imagem grande e o nome");
            Shot("lista");
            yield return Wait(0.3f);
            yield return ClickUi("board-part-1");
            yield return Wait(0.5f);
            Check(Seen(Root.Q("board-look")) && Whole("board-part-1"), "clicar numa peça abre-a, inteira à vista");
            int sizes = Root.Q("board-look").Query<Label>().ToList().FindAll(l => l.text.EndsWith(" cm") && l.resolvedStyle.display != DisplayStyle.None).Count;
            Check(sizes == 3, "com as três medidas: " + sizes);
            Check(Fits(), "aberta, o quadro continua a caber");
            Shot("peca_aberta");
            yield return Wait(0.3f);
            // Arrastar roda a peça e não mexe na fábrica.
            string Marks() => string.Join("|", Root.Q("board-look").Query<Label>().ToList().ConvertAll(l => $"{l.resolvedStyle.left:0},{l.resolvedStyle.top:0}"));
            string had = Marks();
            var eye = g.rig.cam.transform.position;
            yield return MoveTo(ScreenOf(Root.Q("board-look")));
            yield return Press(true);
            yield return MoveTo(at + new Vector2(60, 15), 8);
            yield return Press(false);
            yield return Wait(0.2f);
            Check(Seen(Root.Q("board-look")) && Marks() != had, "arrastar roda a peça, e não a fecha");
            // A roda do rato faz andar a lista, também por cima da peça.
            float from2 = List().scrollOffset.y;
            yield return Wheel(at, -120);
            // Com a janela atrás de outra, a interface não recebe a roda: manda-se à peça, e segue daí o caminho de sempre.
            if (wheelSaid.Contains("recebidos 0"))
                for (int i = 0; i < 3; i++)
                {
                    using (var e = WheelEvent.GetPooled(new Event { type = EventType.ScrollWheel, delta = new Vector2(0, 3), mousePosition = At("board-look").center }))
                    {
                        e.target = Root.Q("board-look");
                        Root.Q("board-look").SendEvent(e);
                    }
                    yield return null;
                }
            yield return Wait(0.3f);
            Check(List().scrollOffset.y > from2 + 5, $"a roda do rato faz andar a lista: {from2:0} para {List().scrollOffset.y:0} {wheelSaid}");
            Check((g.rig.cam.transform.position - eye).magnitude < 0.01f, "e a câmara não mexeu");
            // A última, que só se vê com a lista no fim.
            List().scrollOffset = new Vector2(0, 99999);
            yield return Wait(0.3f);
            yield return ClickUi("board-part-" + (count - 1));
            yield return Wait(0.5f);
            Check(Whole("board-part-" + (count - 1)), "a última também abre inteira à vista");
            Check(Root.Query("board-look").ToList().Count == 1, "só uma aberta de cada vez");
            Shot("ultima_aberta");
            yield return Wait(0.3f);
            yield return ClickUi("board-part-" + (count - 1));
            yield return Wait(0.4f);
            Check(Root.Q("board-look") == null, "clicar outra vez fecha-a");
            yield return ClickUi("board-more");
            yield return Wait(0.4f);
            Check(Root.Q("board-list") == null, "e a seta fecha a lista");
            Shot("fechado");
            yield return Wait(0.3f);

            // A lupa: o pedido inteiro em grande, que roda e se aproxima.
            Check(At("board-zoom").yMax <= At("board-more").yMin && At("board").yMax >= At("board-more").yMax && At("board-zoom").xMax <= At("board").xMax, "a lupa fica por cima da seta, dentro do quadro");
            yield return ClickUi("board-zoom");
            yield return Wait(0.6f);
            var look = g.hud.LargeView;
            Check(g.hud.LargeOpen && Seen(Root.Q("large-box")) && Root.Q("board-list") == null, "a lupa abre a peça em grande, sem abrir a lista");
            Shot("lupa");
            yield return Wait(0.3f);
            float near = look.Zoom;
            yield return ClickUi("large-in");
            yield return Wait(0.3f);
            Check(look.Zoom > near, $"o mais aproxima-a ({near:0.00} para {look.Zoom:0.00})");
            Shot("lupa_perto");
            yield return Wait(0.3f);
            yield return Tap(UnityEngine.InputSystem.Key.Escape);
            yield return Wait(0.3f);
            Check(!g.hud.LargeOpen && !g.hud.MenuOpen, "Esc fecha-a, e não abre o menu");
            yield return ClickUi("board-picture");
            yield return Wait(0.4f);
            Check(g.hud.LargeOpen, "um clique na imagem também a abre");
            yield return Click(new Vector2(20, Screen.height / 2f));
            yield return Wait(0.3f);
            Check(!g.hud.LargeOpen, "um clique fora fecha-a");
        }
    }
}
