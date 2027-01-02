using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>A Oficina com o desenho do Tiago (-parte oficinanova): a barra, os painéis por cima dela, a pesquisa e as duas peças de uma montagem.</summary>
    public sealed partial class AutoTest
    {
        IEnumerator DeskClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            keys ??= InputSystem.AddDevice<Keyboard>("Teclado de teste");
            IEnumerator Hit(Key k)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(k));
                yield return null; yield return null;
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Wait(0.3f);
            }
            IEnumerator Pic(string name, float wait = 0.45f)
            {
                yield return Wait(wait);
                Inside(name);
                Shot("oficina_" + name);
                yield return Wait(0.15f);
            }
            // Nada sai do ecrã, e nenhum nome fica por cima de outro botão.
            void Inside(string name)
            {
                var all = Root.worldBound;
                foreach (string id in new[] { "ws-bar", "ws-sheet", "ws-fly", "ws-numbers", "ws-own", "ws-drawing", "ws-order", "ws-head", "ws-marks", "ws-marks-box", "ws-want", "ws-look" })
                {
                    var e = Root.Q(id);
                    if (!Seen(e)) continue;
                    var r = e.worldBound;
                    if (r.xMin < -0.6f || r.yMin < -0.6f || r.xMax > all.width + 0.6f || r.yMax > all.height + 0.6f) Check(false, $"{name}: {id} sai do ecrã ({r})");
                    foreach (var b in e.Query<Button>().ToList())
                        if (Seen(b) && b.GetFirstAncestorOfType<ScrollView>() == null && (b.worldBound.xMax > r.xMax + 0.6f || b.worldBound.xMin < r.xMin - 0.6f || b.worldBound.yMax > r.yMax + 0.6f)) Check(false, $"{name}: {b.name} sai de {id}");
                }
                if (Seen(Root.Q("ws-sheet")) && Root.Q("ws-sheet").worldBound.Overlaps(Root.Q("ws-bar").worldBound)) Check(false, name + ": o painel tapa a barra");
            }
            Rect Of(string n) => Root.Q(n).worldBound;
            string Says() => Root.Q<Label>(className: "match").text;

            var saw = g.library.items.Find(b => b.Shapes);
            foreach (var (name, stuff) in new[] { ("Tábua de mesa", Substance.Madeira), ("Pino comprido de encaixe", Substance.Ferro), ("Calha", Substance.Alumínio), ("Rampa simples", Substance.Madeira) })
            {
                var c = saw.Clone(true);
                (c.name, c.rawOf) = (name, stuff);
                g.library.Save(c);
            }
            g.OpenWorkshop(null);
            yield return Pic("vazia", 1f);
            Check(w.Draft.steps.Count == 0 && Seen(Root.Q("ws-material")) && Seen(Root.Q("ws-add")) && Seen(Root.Q("ws-form-Cubo")) && !Seen(Root.Q("tool-Lamina")), "uma máquina nova abre na matéria-prima");
            foreach (var way in new[] { NavigationMoveEvent.Direction.Up, NavigationMoveEvent.Direction.Left, NavigationMoveEvent.Direction.Next })
            {
                var tree = Root.panel.visualTree;
                using (var e = NavigationMoveEvent.GetPooled(way)) { e.target = tree; tree.SendEvent(e); }
                yield return null;
                Check(tree.focusController.focusedElement == null, "Oficina: a tecla " + way + " não salta para uma caixa de texto");
            }
            yield return ClickUi("ws-material-Ferro");
            yield return ClickUi("ws-form-Cilindro");
            yield return Pic("ferro");
            Check(Root.Q("ws-material-Ferro").ClassListContains("on") && Root.Q("ws-form-Cilindro").ClassListContains("on"), "escolhe-se o material e a forma");

            foreach (var b in g.library.items) KeepShape(b, 0, b.name);
            yield return ClickUi("ws-other");
            yield return ClickUi("ws-seek-kept");
            yield return Pic("outra");
            var seek = Root.Q<TextField>("ws-seek");
            int Cards() => Root.Q("ws-seek-grid").Query<Button>().ToList().Count(b => b.name.StartsWith("ws-after-"));
            int had = Cards();
            seek.value = "tabua";
            yield return Pic("procurar");
            Check(Cards() > 0 && Cards() < had && Root.Q("ws-seek-grid").Query<Label>().ToList().Any(l => l.text == "Tábua de mesa"), $"procurar não liga aos acentos ({had} para {Cards()})");
            seek.value = "nada disto";
            yield return Pic("semnada");
            Check(Seen(Root.Q("ws-seek-clean")), "sem resultados, há um botão para limpar");
            yield return ClickUi("ws-seek-clean");
            yield return Wait(0.2f);
            yield return ClickUi("ws-seek-Madeira");
            yield return Wait(0.2f);
            Check(Cards() < had && Cards() > 0, $"o filtro de material conta ({Cards()} de {had})");
            yield return Click(ScreenOf(Root.Q("ws-seek-grid").Query<Button>().First()));
            yield return Pic("escolhida");
            Check(Seen(Root.Q("ws-seek")) && Root.Q("ws-seek-grid").Query<Button>().ToList().Any(b => b.ClassListContains("on")), "a peça fica escolhida, com a lista aberta");
            yield return ClickUi("ws-seek-back");
            yield return ClickUi("ws-material-Madeira");

            yield return ClickUi("ws-add");
            yield return Pic("juntar");
            Check(Seen(Root.Q("tool-Lamina")) && Seen(Root.Q("tool-Fresa")) && !Seen(Root.Q("ws-form-Cubo")), "Juntar mostra as ferramentas");
            yield return ClickUi("tool-Lamina");
            yield return Pic("lamina");
            Check(w.Draft.steps.Count == 1 && Seen(Root.Q("ws-number-Altura")) && Seen(Root.Q("ws-number-Inclinar")) && !Seen(Root.Q("tool-Lamina")) && !Seen(Root.Q("ws-fly")), "o passo abre com a lista à esquerda e todos os números à direita");
            float was = w.Draft.steps[0].pos.y;
            yield return ClickUi("ws-plus-Altura");
            yield return Wait(0.3f);
            float one = w.Draft.steps[0].pos.y;
            yield return MoveTo(ScreenOf(Root.Q("ws-less-Altura")));
            yield return Press(true);
            yield return Wait(0.9f);
            yield return Press(false);
            yield return Wait(0.3f);
            Check(Mathf.Abs(one - was - 0.01f) < 0.002f && w.Draft.steps[0].pos.y < one - 0.03f, $"o + anda um centímetro e o −, carregado, continua a andar ({was * 100:0} {one * 100:0} {w.Draft.steps[0].pos.y * 100:0})");
            yield return ClickUi("ws-fam-Máquina");
            yield return Pic("sobra");
            Check(Seen(Root.Q("ws-out-1")) && Of("ws-fly").xMin >= Of("ws-sheet").xMax, "clicar numa área abre as escolhas ao lado");
            yield return ClickUi("ws-out-1");
            yield return Wait(0.3f);
            Check(Seen(Root.Q("ws-out-1")) && Root.Q("ws-fam-Máquina").Q<Label>("ws-now").text == "Saída 1", "depois de escolher continua aberta, e a linha diz o que ficou");
            yield return ClickUi("ws-fam-Modo");
            yield return Wait(0.3f);
            Check(!Seen(Root.Q("ws-out-1")) && Seen(Root.Q("ws-fly")), "abrir outra área fecha a primeira");
            yield return ClickUi("ws-fam-Modo");
            yield return Wait(0.3f);
            Check(!Seen(Root.Q("ws-fly")), "e um segundo clique fecha-a");
            yield return Hit(Key.Digit2);
            yield return Pic("broca");
            Check(w.Draft.steps.Count == 2 && w.Selected == 1 && w.Draft.steps[1].type == ToolType.Broca, "as teclas dos números continuam a juntar ferramentas");
            yield return ClickUi("ws-add");
            yield return ClickUi("tool-Torno");
            yield return Pic("torno");
            yield return ClickUi("ws-add");
            yield return ClickUi("tool-Fresa");
            yield return Pic("fresa");
            yield return ClickText("Círculo");
            yield return ClickText("Recorte");
            yield return ClickUi("ws-fam-Acessório");
            yield return Pic("fresaponta");
            Check(Mathf.Abs(Of("ws-numbers").xMax - (Root.worldBound.width - 12)) < 1 && Of("ws-numbers").yMax < Of("ws-bar").yMin && Of("ws-own").yMax < Of("ws-bar").yMin && Mathf.Abs(Of("ws-own").center.x - Of("ws-frame-3").center.x) < 1.6f, "as medidas no canto de baixo, e Duplicar e Remover por cima do passo");
            yield return ClickUi("ws-add");
            yield return ClickUi("tool-Rotador");
            yield return Pic("rodar");
            for (int i = 0; i < 3; i++) { yield return ClickUi("ws-twin-" + w.Selected); yield return Wait(0.15f); }
            yield return Pic("oito");
            Check(w.Draft.steps.Count == 8 && Mathf.Abs(Of("ws-frame-7").y - Of("ws-frame-0").y) < 1 && Of("ws-add").xMax < Of("ws-test").xMin, "oito passos cabem numa só fila");
            var last = w.Draft.steps[7];
            var goes = w.Draft.steps[1];
            yield return Drag(ScreenOf(Root.Q("ws-frame-1")), ScreenOf(Root.Q("ws-frame-7")) - ScreenOf(Root.Q("ws-frame-1")), 20);
            yield return Wait(0.4f);
            Check(w.Draft.steps[7] == goes && w.Draft.steps[6] == last && w.Selected == 7, "um passo arrasta-se de uma fila para a outra");
            for (int i = 0; i < 8; i++) { yield return ClickUi("ws-twin-" + w.Selected); yield return Wait(0.12f); }
            yield return Pic("catorze");
            Check(w.Draft.steps.Count == 14 && MachineBlueprint.MaxSteps == 14 && Root.Q("ws-add") == null, $"uma máquina leva 14 passos, e no fim Juntar desaparece ({w.Draft.steps.Count})");

            // Uma máquina que serve no pedido, e as listas à direita.
            g.OpenWorkshop(saw);
            yield return Pic("feita", 0.9f);
            yield return ClickUi("ws-line");
            yield return Pic("contas");
            yield return ClickUi("ws-line");
            yield return ClickUi("ws-order");
            yield return Pic("pedido");
            yield return ClickUi("ws-look-close");
            yield return ClickUi("ws-marks");
            yield return Pic("formas", 0.8f);
            yield return ClickUi("ws-marks-close");
            yield return ClickUi("ws-test");
            yield return Pic("testar", 1.5f);
            Check(w.Testing && Seen(Root.Q("ws-rate-50")) && !Seen(Root.Q("ws-name")), "a testar só há Parar e a velocidade");
            yield return ClickUi("ws-test");
            yield return Wait(0.3f);
            Check(!w.Testing && Seen(Root.Q("ws-name")), "Parar volta ao desenho");

            g.OpenWorkshop(null);
            yield return Wait(0.5f);
            yield return ClickUi("kind-join");
            yield return Pic("montagem", 0.8f);
            Check(w.Draft.IsAssembler && Seen(Root.Q("ws-pair-1")) && Seen(Root.Q("ws-accepts")), "juntar mostra as duas peças na barra");
            yield return ClickUi("ws-fam-Garra");
            yield return Pic("montagemgarra");
            // Um pedido com muitas peças: a lista dele para antes das medidas.
            string asked = g.orders.Current.title;
            for (int i = 0; i < 80 && (g.orders.Current.parts == null || g.orders.Current.parts.Length < 3); i++) g.orders.Skip();
            yield return Wait(0.3f);
            yield return ClickUi("ws-order");
            yield return Pic("listapedido");
            Check(Seen(Root.Q("ws-want")) && Of("ws-want").yMax <= Of("ws-numbers").yMin, $"a lista do pedido acaba por cima das medidas ({Of("ws-want").yMax:0} e {Of("ws-numbers").yMin:0})");
            yield return ClickUi("ws-order");
            g.orders.Bring(asked);
            yield return Wait(0.3f);
            yield return ClickUi("ws-pair-2");
            yield return Pic("peca2");
            yield return ClickUi("ws-generic-Alumínio");
            yield return Wait(0.2f);
            yield return ClickUi("ws-generic-Varão");
            yield return Pic("generica");
            Check(w.PartAt(1).form == RawForm.Varão && w.PartAt(1).material == Substance.Alumínio, "escolhe-se a forma e o material da peça 2");
            yield return ClickUi("ws-pick-machines");
            yield return Pic("peca2outra");
            log.Add("estado: " + Says());
        }
    }
}
