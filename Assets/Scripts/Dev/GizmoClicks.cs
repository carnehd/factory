using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Mexer nos acessórios em cima da máquina (-parte pegas e pegas2): em cada um, puxar todas as pegas e ver se o número delas muda com o rato.</summary>
    public sealed partial class AutoTest
    {
        /// <summary>Andar com a vista com A S D W, na fábrica e na Oficina (-parte teclas).</summary>
        IEnumerator KeyClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            var cam = g.rig.cam.transform;
            g.simSpeed = 0;
            var board = keys ??= UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("Teclado de teste");
            board.MakeCurrent();
            IEnumerator Hold(float time, params UnityEngine.InputSystem.Key[] down)
            {
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(board, new UnityEngine.InputSystem.LowLevel.KeyboardState(down));
                yield return Wait(time);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(board, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                yield return Wait(0.7f);
            }
            IEnumerator Four(string where)
            {
                foreach (var (key, name) in new[] { (UnityEngine.InputSystem.Key.W, "W"), (UnityEngine.InputSystem.Key.S, "S"), (UnityEngine.InputSystem.Key.A, "A"), (UnityEngine.InputSystem.Key.D, "D") })
                {
                    Vector3 was = cam.position, ahead = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
                    Vector3 way = name switch { "W" => ahead, "S" => -ahead, "A" => -cam.right, _ => cam.right };
                    yield return Hold(0.3f, key);
                    Vector3 by = cam.position - was;
                    Check(by.magnitude > 0.2f && Vector3.Dot(by.normalized, way) > 0.98f, $"{where}, {name} anda com a vista ({by.magnitude:0.0})");
                }
            }
            yield return Wait(0.5f);
            yield return Four("na fábrica");
            g.OpenWorkshop(null);
            yield return Wait(1.2f);
            yield return ClickUi("tool-Lamina");
            yield return Wait(1);
            Vector3 start = cam.position;
            Shot("teclas_antes");
            yield return Wait(0.2f);
            yield return Four("na Oficina");
            yield return Hold(0.5f, UnityEngine.InputSystem.Key.D);
            Shot("teclas_d");
            yield return Wait(0.2f);
            Check(w.PullAt("eixoX") != null && w.Draft.steps.Count == 1, "as setas continuam em cima do acessório");
            yield return Hold(2.5f, UnityEngine.InputSystem.Key.D);
            Vector2 seen = g.rig.cam.WorldToViewportPoint(Workshop.Stage);
            Shot("teclas_longe");
            yield return Wait(0.2f);
            Check(seen.x > 0 && seen.x < 1 && seen.y > 0 && seen.y < 1, $"por mais que se ande, a máquina não sai do ecrã ({seen})");
            Vector3 at0 = cam.position;
            yield return Hold(0.4f, UnityEngine.InputSystem.Key.LeftCtrl, UnityEngine.InputSystem.Key.D);
            Check((cam.position - at0).magnitude < 0.02f && w.Draft.steps.Count == 2, "Ctrl+D duplica o passo e não anda");
            var name1 = Root.Q<TextField>("ws-name");
            if (name1 != null)
            {
                name1.Focus();
                yield return Wait(0.2f);
                yield return Hold(0.4f, UnityEngine.InputSystem.Key.A);
                Check((cam.position - at0).magnitude < 0.02f, "a escrever o nome, as letras não andam com a vista");
                name1.Blur();
                yield return Wait(0.3f);
            }
            else Check(false, "não encontrei o nome");
            g.OpenWorkshop(null);
            yield return Wait(1.2f);
            Check((cam.position - start).magnitude < 0.6f, $"abrir outra vez volta ao meio ({(cam.position - start).magnitude:0.00})");
        }

        /// <summary>Repor todas as alterações de uma máquina (-parte repor).</summary>
        IEnumerator ResetClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            var board = keys ??= UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("Teclado de teste");
            board.MakeCurrent();
            g.simSpeed = 0;
            bool Can() => Root.Q("ws-reset") is VisualElement b && Seen(b) && b.enabledInHierarchy;
            string All() => JsonUtility.ToJson(w.Draft);
            IEnumerator Ctrl(UnityEngine.InputSystem.Key k)
            {
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(board, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.LeftCtrl, k));
                yield return Wait(0.15f);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(board, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                yield return Wait(0.4f);
            }
            var bp = ReachTrial.Make("Mesa", 0, new ToolStep { type = ToolType.Lamina, tilt = 90, yaw = 0, pos = new Vector3(0.5f, 0.5f, 0.5f) });
            bp.rawForm = RawForm.Cubo;
            g.library.Save(bp);
            g.OpenWorkshop(bp);
            yield return Wait(0.8f);
            string was = All();
            Check(Seen(Root.Q("ws-reset")) && !Can(), "sem alterações, Repor está apagado");
            yield return ClickUi("ws-grip-Mover");
            yield return Wait(0.2f);
            if (w.PullAt("eixoX") == null) { yield return ClickUi("ws-grip-Mover"); yield return Wait(0.2f); }
            Vector2 tip = w.PullAt("eixoX") ?? Vector2.zero;
            yield return MoveTo(tip);
            yield return Press(true);
            yield return MoveTo(at + w.PullWay("eixoX") * -40, 10);
            yield return Press(false);
            yield return Wait(0.5f);
            Check(All() != was && Can(), "mexer na lâmina acende-o");
            yield return ClickUi("tool-Broca");
            yield return ClickUi("ws-colour");
            yield return Wait(0.2f);
            yield return ClickUi("ws-colour-3");
            yield return Wait(0.2f);
            Root.Q<TextField>("ws-name").value = "Outra coisa";
            yield return Wait(0.3f);
            string mine = All();
            Shot("repor_antes");
            yield return Wait(0.2f);
            yield return ClickUi("ws-reset");
            yield return Wait(0.5f);
            Check(All() == was && Root.Q<TextField>("ws-name").value == "Mesa" && w.Draft.steps.Count == 1, "um clique tira tudo: passos, medidas, cor e nome");
            Check(!Can(), "e volta a apagar-se");
            Shot("repor_depois");
            yield return Wait(0.2f);
            yield return Ctrl(UnityEngine.InputSystem.Key.Z);
            Check(All() == mine && Can(), "Ctrl+Z traz as alterações de volta");
            yield return ClickUi("ws-keep");
            yield return Wait(0.3f);
            if (Can()) { yield return ClickUi("ws-keep"); yield return Wait(0.3f); }
            string kept = All();
            Check(!Can(), "depois de guardar não há nada para repor");
            yield return ClickUi("tool-Lixa");
            yield return Wait(0.3f);
            yield return ClickUi("ws-reset");
            yield return Wait(0.4f);
            Check(All() == kept && w.Draft.steps.Count == 2, "e volta-se ao que se guardou");
            g.OpenWorkshop(null);
            yield return Wait(0.6f);
            yield return ClickUi("tool-Fresa");
            yield return ClickUi("tool-Broca");
            yield return Wait(0.3f);
            yield return ClickUi("ws-reset");
            yield return Wait(0.4f);
            Check(w.Draft.steps.Count == 0 && !Can(), "numa máquina nova fica vazia");
        }

        /// <summary>Abrir o trajeto da empilhadora pela barra (-parte trajeto).</summary>
        IEnumerator RouteClicks()
        {
            var g = Game.I;
            foreach (bool erasing in new[] { false, true })
            {
                string from = erasing ? "a apagar marcações" : "sem nada na mão";
                if (erasing) { yield return ClickUi("mode-floor"); yield return Wait(0.3f); yield return ClickUi("mark-faixa"); yield return ClickUi("mark-apagar"); yield return Wait(0.2f); }
                yield return ClickUi("floor-routes");
                Shot("trajeto_clique");
                yield return Wait(0.4f);
                Check(g.build.Mode == BuildMode.Route, $"{from}, Trajeto abre o desenho do trajeto ({g.build.Mode})");
                Check(Seen(Root.Q("route-1")) && Seen(Root.Q("route-erase")) && Seen(Root.Q("route-free")), $"{from}, com os botões das empilhadoras");
                Shot("trajeto_aberto");
                yield return Wait(0.2f);
                g.build.SetMode(BuildMode.Select);
                yield return Wait(0.3f);
            }
        }

        /// <summary>Mexer nos acessórios em cima da máquina (-parte pegas e pegas2): puxar todas as pegas e ver se o número delas muda com o rato.</summary>
        IEnumerator GizmoClicks(bool second)
        {
            var g = Game.I;
            var w = g.workshop;
            g.simSpeed = 0;
            string Text(string number) => Root.Q("ws-number-" + number)?.Q<Label>()?.text ?? "?";
            bool Has(string grip) => Seen(Root.Q("ws-grip-" + grip));
            IEnumerator Pic(string name) { yield return Wait(0.35f); Shot("pegas_" + name); yield return Wait(0.12f); }

            // Puxa uma pega, para fora ou à volta, e vê se só mexeu o número dela e se a pega ficou debaixo do rato.
            IEnumerator Pull(string what, string key, string number, float by = 34)
            {
                yield return Wait(0.25f);
                if (!(w.PullAt(key) is Vector2 tip)) { Check(false, $"{what}: não há pega {key}"); yield break; }
                Vector2 mid = w.PullAt(null).Value, way = w.PullWay(key);
                bool ring = number is "Inclinar" or "Virar" or "Rodar" or "Ângulo";
                if (ring) way = Vector2.Perpendicular(tip - mid).normalized;
                string was = Text(number), rest = "";
                foreach (string o in new[] { "Lado", "Altura", "Fundo" }) if (o != number) rest += Text(o) + "|";
                yield return MoveTo(tip);
                yield return Press(true);
                yield return MoveTo(at + way * by, 12);
                yield return null;
                Vector2 now = w.PullAt(key) ?? Vector2.zero;
                yield return Press(false);
                yield return Wait(0.25f);
                string then = "";
                foreach (string o in new[] { "Lado", "Altura", "Fundo" }) if (o != number) then += Text(o) + "|";
                Check(Text(number) != was, $"{what}: puxar {key} muda {number} ({was} → {Text(number)})");
                Check(rest == then, $"{what}: e só esse ({rest} {then})");
                if (!ring) Check((now - at).magnitude < 14, $"{what}: a pega {key} segue o rato ({(now - at).magnitude:0} pontos)");
            }
            bool hide = false;
            IEnumerator Grip(string name) { if (!Root.Q("ws-grip-" + name).ClassListContains("on") || name == "Rodar" && hide) yield return ClickUi("ws-grip-" + name); yield return Wait(0.2f); }

            if (!second)
            {
                g.OpenWorkshop(null);
                yield return Wait(0.6f);
                yield return ClickUi("tool-Lamina");
                yield return Wait(0.4f);
                Check(Has("Mover") && Has("Rodar") && !Has("Medidas"), "a lâmina move-se e roda-se");
                foreach (var (k, n) in new[] { ("eixoX", "Lado"), ("eixoY", "Altura"), ("eixoZ", "Fundo") }) yield return Pull("lâmina", k, n, -30);
                yield return Pic("lamina_mover");
                yield return Grip("Rodar");
                yield return Pull("lâmina", "Virar", "Virar");
                yield return Pic("lamina_rodar");
                hide = true;
                yield return Grip("Rodar");
                hide = false;
                Check(w.PullAt("Virar") == null && Has("Rodar"), "outro clique no ícone esconde as pegas");
                yield return Grip("Mover");

                g.OpenWorkshop(null);
                yield return Wait(0.5f);
                yield return ClickUi("tool-Broca");
                yield return Wait(0.4f);
                Check(Has("Mover") && Has("Rodar") && Has("Medidas"), "a broca tem os três ícones");
                Check(w.PullAt("eixoY") == null, "de cima, o eixo Y da broca só está marcado");
                yield return Pull("broca", "eixoX", "Lado", -30);
                yield return Pic("broca_mover");
                yield return Grip("Medidas");
                yield return Pull("broca", "Largura", "Largura", -10);
                yield return Pull("broca", "Fura até", "Fura até", -20);
                yield return Pic("broca_medidas");
                yield return Grip("Rodar");
                yield return Pull("broca", "Inclinar", "Inclinar", 40);
                yield return Pic("broca_rodar");

                g.OpenWorkshop(null);
                yield return Wait(0.5f);
                yield return ClickUi("tool-Fresa");
                yield return ClickText("Retângulo");
                yield return Wait(0.3f);
                yield return Grip("Mover");
                yield return Pull("fresa", "eixoX", "Lado", 30);
                yield return Pull("fresa", "eixoZ", "Fundo", 30);
                yield return Pic("fresa_mover");
                yield return Grip("Rodar");
                yield return Pull("fresa", "Rodar", "Rodar", 40);
                yield return Pic("fresa_rodar");
                yield return Grip("Medidas");
                yield return Pull("fresa", "Comprido", "Comprido", -18);
                yield return Pull("fresa", "Largo-", "Largo", 16);
                yield return Pull("fresa", "Fundura", "Fundura", 14);
                yield return Pic("fresa_medidas");
                yield return ClickText("De frente");
                yield return Wait(1);
                yield return Grip("Mover");
                Check(w.PullAt("eixoZ") == null && w.PullAt("eixoY") != null, "de frente, o eixo parado é o Z");
                yield return Pull("fresa de frente", "eixoY", "Altura", 20);
                yield return Pic("fresa_frente");
                yield return ClickText("Contorno");
                yield return Wait(0.3f);
                Check(!Has("Mover") && !Has("Rodar") && Has("Medidas"), "o contorno segue a peça: só tem a fundura");

                yield break;
            }

            g.OpenWorkshop(null);
            yield return Wait(0.5f);
            yield return ClickUi("tool-Torno");
            yield return ClickText("Cone");
            yield return Wait(0.3f);
            Check(!Has("Mover") && !Has("Rodar") && Has("Medidas"), "o torno só tem medidas");
            yield return Pull("torno", "Diâmetro", "Diâmetro", -24);
            yield return Pull("torno", "Bico", "Bico", 20);
            yield return Pic("torno");
            yield return Unfold("tool-Lixa"); yield return ClickUi("tool-Lixa");
            yield return Wait(0.3f);
            Check(!Seen(Root.Q("ws-grips")), "a lixa trabalha a peça toda: não tem ícones");
            yield return ClickUi("ws-material"); yield return Wait(0.2f);
            yield return ClickUi("ws-material-Ferro");
            yield return Wait(0.3f);
            yield return ClickUi("tool-Prensa");
            yield return Wait(0.4f);
            yield return Pull("prensa", "Altura final", "Altura final", -14);
            yield return Pic("prensa");

            g.OpenWorkshop(null);
            yield return Wait(0.5f);
            yield return ClickUi("ws-material-Alumínio");
            yield return ClickUi("ws-form-Chapa");
            yield return ClickUi("tool-Dobrar");
            yield return Wait(0.6f);
            yield return Grip("Medidas");
            yield return Pull("dobrar", "Aba", "Aba", 20);
            yield return Pic("dobrar_aba");
            yield return Grip("Rodar");
            yield return Pull("dobrar", "Ângulo", "Ângulo", -40);
            yield return Pic("dobrar_angulo");

            g.OpenWorkshop(null);
            yield return Wait(0.5f);
            yield return ClickUi("kind-join");
            yield return Wait(0.8f);
            yield return Grip("Mover");
            yield return Pull("juntar", "eixoX", "Para o lado", 24);
            yield return Pull("juntar", "eixoZ", "Fundo", 20);
            yield return Pic("juntar");
            yield return Grip("Rodar");
            yield return Pull("juntar", "Rodar", "Rodar", 40);
            yield return Pic("juntar_rodar");

            g.OpenWorkshop(null);
            yield return Wait(0.5f);
            yield return ClickUi("ws-material-Vidro");
            yield return Wait(0.3f);
            yield return ClickUi("kind-furnace");
            yield return Wait(0.8f);
            Check(Has("Medidas") && !Has("Mover"), "o forno só tem medidas");
            yield return Pull("forno", "Altura", "Altura", -16);
            yield return Pic("forno");
            g.OpenWorkshop(null);
            yield return Wait(0.5f);
            yield return ClickUi("ws-material-Vidro");
            yield return Wait(0.3f);
            yield return ClickUi("kind-jet");
            yield return Wait(0.7f);
            yield return Grip("Mover");
            yield return Pull("jato", "eixoX", "Lado", 20);
            yield return Pic("jato");
            yield return Grip("Medidas");
            yield return Pull("jato", "Comprido", "Comprido", -14);
            yield return Pic("jato_medidas");
            g.OpenWorkshop(null);
            yield return Wait(0.5f);
            yield return ClickUi("ws-material-Vidro");
            yield return Wait(0.3f);
            yield return ClickUi("kind-core");
            yield return Wait(0.7f);
            yield return Grip("Medidas");
            float bore = w.Draft.steps[0].diameter;
            Vector2 from = w.PullAt("Largura") ?? Vector2.zero;
            yield return Drag(from, w.PullWay("Largura") * 5);
            yield return Wait(0.3f);
            float wide = w.Draft.steps[0].diameter * 100;
            Check(wide > bore * 100 + 1 && Mathf.Abs(wide / 2 - Mathf.Round(wide / 2)) < 0.01f, $"a coroa de diamante alarga de dois em dois ({bore * 100:0} → {wide:0.#})");
            yield return Pic("diamante");
        }
    }
}
