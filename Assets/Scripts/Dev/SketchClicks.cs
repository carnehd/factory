using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O ecrã de desenho da fresa, com o rato e o teclado (-parte desenhar).</summary>
    public sealed partial class AutoTest
    {
        /// <summary>Botões do meio e da direita, e a roda: vão direitos ao painel.</summary>
        void Panel(EventType type, Vector2 screen, int button = 0, Vector2 delta = default)
        {
            var tree = Root.panel.visualTree;
            var size = tree.layout.size;
            var e = new Event { type = type, button = button, clickCount = 1, delta = delta, mousePosition = new Vector2(screen.x / Screen.width * size.x, (1 - screen.y / Screen.height) * size.y) };
            using EventBase p = type == EventType.ScrollWheel ? WheelEvent.GetPooled(e) : type == EventType.MouseDown ? PointerDownEvent.GetPooled(e) : type == EventType.MouseUp ? PointerUpEvent.GetPooled(e) : PointerMoveEvent.GetPooled(e);
            bool was = down;
            down = true;
            tree.SendEvent(p);
            down = was;
        }

        IEnumerator Tap(params Key[] k)
        {
            if (keys == null) keys = InputSystem.AddDevice<Keyboard>("Teclado de teste");
            keys.MakeCurrent();
            InputSystem.QueueStateEvent(keys, new KeyboardState(k));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return Wait(0.3f);
        }

        /// <summary>Espera que o corte feito fora do ciclo do jogo chegue ao ecrã.</summary>
        IEnumerator Cut() { yield return Wait(0.15f); yield return Until(() => !Game.I.workshop.Cutting, 20); yield return Wait(0.1f); }

        IEnumerator Stroke(int n, System.Func<float, Vector2> at)
        {
            var w = Game.I.workshop;
            yield return MoveTo(w.DrawSpot(at(0)));
            yield return Press(true);
            for (int i = 1; i <= n; i++) yield return MoveTo(w.DrawSpot(at(i / (float)n)), 1);
            yield return Press(false);
            yield return Cut();
        }

        IEnumerator SketchClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            g.simSpeed = 0;
            SketchTrial.Open(g);
            yield return Wait(0.8f);
            ToolStep Now() => w.Draft.steps[w.Selected];
            string Share() => Root.Q(className: "sk-share").Q<Label>().text;
            int Percent() => int.TryParse(Share().TrimEnd('%'), out int n) ? n : -1;
            Label Foot() => Root.Q<Label>(className: "sk-foot");
            Check(w.Sketching && Seen(Root.Q("sketch")) && !Seen(Root.Q("ws-test")) && Now().pts.Count == 0 && Share() == "–", "abre no ecrã de desenho, com a onda por fazer: " + Share());
            Check(Root.Q<Label>(className: "sk-order-name").text == "Base", "o pedido é a base: " + Root.Q<Label>(className: "sk-order-name").text);
            Rect a = Root.Q("sk-order").worldBound, b = Root.Q("sk-piece").worldBound, all = Root.Q("sketch").worldBound, o = Root.Q("sketch").Q(className: "ws-left").worldBound, d = Root.Q("sk-done").worldBound;
            // Numa janela pequena, um ponto do ecrã vale mais do que uma medida da folha.
            float near = 1.5f * Mathf.Max(1, all.width / Screen.width);
            Check(Mathf.Abs(a.width - b.width) < near && Mathf.Abs(a.x - 264) < near && Mathf.Abs(all.xMax - b.xMax - 16) < near && Mathf.Abs(b.x - a.xMax - 12) < near && Mathf.Abs(a.y - 14) < near && Mathf.Abs(all.yMax - a.yMax - 14) < near, $"os dois lados iguais: {a} e {b}");
            Check(o.yMax < d.yMin && Mathf.Abs(o.y - 114) < 1, $"as opções acabam em {o.yMax:0}, o Pronto começa em {d.yMin:0}");
            var spill = Root.Q("sketch").Query<Button>().ToList().Where(Seen).Where(x => x.worldBound.xMax > all.xMax + 1 || x.worldBound.yMax > all.yMax + 1).Select(x => x.name).ToList();
            Check(spill.Count == 0, "nenhum botão sai do ecrã " + string.Join(", ", spill));
            Shot("desenho_vazio");
            yield return Wait(0.3f);

            // A onda à mão, sem ajuda nenhuma.
            Vector2 Wave(float t) { float x = t * Mathf.PI * 2, r = (0.18f + 0.04f * Mathf.Cos(x * 8)) / 0.3f; return new Vector2(Mathf.Cos(x), Mathf.Sin(x)) * r; }
            int before = w.UndoSteps;
            yield return MoveTo(w.DrawSpot(Wave(0)));
            yield return Press(true);
            for (int i = 1; i <= 90; i++) yield return MoveTo(w.DrawSpot(Wave(i / 180f)), 1);
            Shot("desenho_a_meio");
            yield return Wait(0.2f);
            Check(Now().pts.Count == 0, "a meio do traço ainda não se cortou nada");
            for (int i = 91; i <= 180; i++) yield return MoveTo(w.DrawSpot(Wave(i / 180f)), 1);
            float t0 = Time.realtimeSinceStartup;
            yield return Press(false);
            yield return Until(() => !w.Cutting, 20);
            float took = Time.realtimeSinceStartup - t0;
            yield return Wait(0.2f);
            Check(Now().pts.Count > 30 && MillDrawing.Closed(Now().pts, 0, Now().pts.Count - 1) && Percent() >= 98, $"a onda à mão fecha-se e dá {Share()}, com {Now().pts.Count} pontos, em {took * 1000:0} ms");
            Check(w.UndoSteps == before + 1, "um traço é um só passo de voltar atrás");
            float worst = 0;
            foreach (var p in Now().pts) { float ang = Mathf.Atan2(p.y, p.x), r = ((Vector2)p).magnitude * 0.3f; worst = Mathf.Max(worst, Mathf.Abs(r - 0.18f - 0.04f * Mathf.Cos(ang * 8))); }
            Check(worst < 0.004f, $"nada puxou os pontos: o que mais se afasta do traço está a {worst * 1000:0.0} mm");
            Shot("desenho_onda");
            yield return Wait(0.3f);
            yield return MoveTo(new Vector2(60, 300));
            yield return Wait(0.2f);
            Shot("desenho_sem_rato");
            yield return Wait(0.3f);

            // Voltar atrás, só o que se fez aqui.
            yield return Tap(Key.LeftCtrl, Key.Z);
            yield return Cut();
            Check(w.Sketching && Now().pts.Count == 0 && !Root.Q("sk-undo").enabledSelf, "Ctrl+Z tira o traço, e não vai para trás do que se fez aqui");
            yield return Tap(Key.LeftCtrl, Key.Y);
            yield return Cut();
            Check(Now().pts.Count > 30 && Percent() >= 98, "Ctrl+Y volta a pô-lo: " + Share());

            // Roda, arrastar com o botão do meio, régua, rodar o pedido.
            var mid = w.DrawSpot(new Vector2(0.4f, 0.2f));
            Panel(EventType.ScrollWheel, mid, 0, new Vector2(0, -3));
            Panel(EventType.ScrollWheel, mid, 0, new Vector2(0, -3));
            yield return Wait(0.2f);
            Check(Vector2.Distance(mid, w.DrawSpot(new Vector2(0.4f, 0.2f))) < 2 && Seen(Root.Q("sk-all")), $"a roda aproxima no sítio do rato ({Vector2.Distance(mid, w.DrawSpot(new Vector2(0.4f, 0.2f))):0.0} px)");
            yield return MoveTo(mid);
            Panel(EventType.MouseDown, mid, 2);
            Panel(EventType.MouseDrag, mid + new Vector2(-40, 25), 2);
            Panel(EventType.MouseUp, mid + new Vector2(-40, 25), 2);
            yield return Wait(0.2f);
            Check(Vector2.Distance(mid + new Vector2(-40, 25), w.DrawSpot(new Vector2(0.4f, 0.2f))) < 3, $"o botão do meio arrasta a vista ({w.DrawSpot(new Vector2(0.4f, 0.2f)) - mid})");
            yield return Tap(Key.R);
            yield return MoveTo(mid);
            yield return Wait(0.2f);
            Shot("desenho_regua");
            yield return Wait(0.3f);
            Check(Root.Q("sk-piece").Query<Label>(className: "sk-mark").ToList().Any(l => Seen(l) && l.text.EndsWith(" cm")) && Root.Q("sk-rule").ClassListContains("on"), "a régua mostra a medida ao pé do rato");
            yield return ClickUi("sk-all");
            yield return Tap(Key.R);
            Check(!Seen(Root.Q("sk-all")) && !Root.Q("sk-rule").ClassListContains("on"), "Ver toda volta à vista inteira");
            yield return Drag(ScreenOf(Root.Q("sk-order")), new Vector2(90, -150));
            yield return Wait(0.3f);
            Check(Seen(Root.Q("sk-straight")), "arrastar o pedido roda-o");
            Shot("desenho_rodado");
            yield return Wait(0.3f);
            yield return ClickUi("sk-straight");
            yield return Wait(0.2f);
            Check(!Seen(Root.Q("sk-straight")), "De cima endireita-o");

            // Puxar e apagar pontos.
            int n0 = Now().pts.Count;
            Vector3 third = Now().pts[2];
            yield return Drag(w.DrawSpot(third), new Vector2(23, 11));
            yield return Cut();
            Check(Now().pts.Count == n0 && Vector2.Distance(Now().pts[2], third) > 0.01f, "arrastar um ponto muda-o");
            yield return MoveTo(w.DrawSpot(Now().pts[2]));
            Panel(EventType.MouseDown, w.DrawSpot(Now().pts[2]), 1);
            Panel(EventType.MouseUp, w.DrawSpot(third), 1);
            yield return Cut();
            Check(Now().pts.Count == n0 - 1, "o botão direito apaga-o");

            // Pronto, Oficina, e o passo volta a abrir aqui.
            int had = Percent();
            t0 = Time.realtimeSinceStartup;
            yield return ClickUi("sk-done");
            yield return Wait(0.3f);
            took = Time.realtimeSinceStartup - t0;
            string there = Root.Q<Label>(className: "ws-share").text;
            Check(!w.Sketching && Seen(Root.Q("ws-test")) && !Seen(Root.Q("sketch")) && there == had + "%" && w.Serves && UnityEngine.Cursor.visible, $"Pronto volta à Oficina, com a mesma percentagem: {there}");
            Shot("desenho_oficina");
            yield return Wait(0.3f);
            yield return ClickText("Desenho");
            yield return Wait(0.4f);
            Check(w.Sketching && Now().pts.Count == n0 - 1, "o botão Desenho volta a abri-lo com tudo");
            yield return Tap(Key.Escape);
            Check(!w.Sketching && w.IsOpen, "Esc faz o mesmo que Pronto");
            yield return Click(ScreenOf(Root.Q("ws-frame-2")));
            yield return Wait(0.4f);
            Check(!w.Sketching && w.Selected == 2, "um passo que não é desenho abre na Oficina");
            yield return Click(ScreenOf(Root.Q("ws-frame-3")));
            yield return Wait(0.4f);
            Check(w.Sketching && w.Selected == 3, "clicar no passo do desenho abre o ecrã");

            // Caixa e recorte só com a linha fechada.
            yield return ClickText("Limpar");
            yield return ClickText("Caixa");
            yield return ClickText("Reto");
            yield return Cut();
            float whole = w.SketchVolume;
            foreach (var p in new[] { new Vector2(-0.5f, -0.4f), new Vector2(0.5f, -0.4f), new Vector2(0.1f, 0.6f) }) yield return Click(w.DrawSpot(p));
            yield return Cut();
            Check(Now().pts.Count == 3 && Mathf.Abs(w.SketchVolume - whole) < 1e-6f && Foot().text == "Fecha a linha para ela cortar", "com a linha aberta a caixa não corta, e diz porquê: " + Foot().text);
            Shot("desenho_aberta");
            yield return Wait(0.3f);
            yield return Click(w.DrawSpot(new Vector2(-0.5f, -0.4f)));
            yield return Cut();
            Check(Now().pts.Count == 4 && w.SketchVolume < whole - 1e-4f && Foot().text == "", "clicar no primeiro ponto fecha-a e corta");
            yield return ClickText("Recorte");
            yield return Cut();
            yield return MoveTo(w.DrawSpot(new Vector2(0.8f, 0.2f)));
            yield return Wait(0.3f);
            Shot("desenho_recorte");
            yield return Wait(0.3f);
            yield return ClickText("Rasgo");

            // Nova linha, e Shift só para a grelha.
            yield return ClickText("Limpar");
            yield return ClickText("Nova linha");
            if (keys == null) keys = InputSystem.AddDevice<Keyboard>("Teclado de teste");
            var odd = new Vector2(0.37f, -0.58f);
            yield return Click(w.DrawSpot(odd));
            yield return Cut();
            Check(Now().pts.Count == 1 && Vector2.Distance(Now().pts[0], odd) < 0.005f, $"sem Shift o ponto fica onde se clica ({Now().pts[0]})");
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.LeftShift));
            yield return null;
            yield return Click(w.DrawSpot(new Vector2(-0.31f, 0.54f)));
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return Cut();
            Check(Now().pts.Count == 2 && Vector2.Distance((Vector2)Now().pts[1] * 0.3f, new Vector2(-0.1f, 0.15f)) < 1e-4f, $"com Shift vai para a grelha de 5 cm ({(Vector2)Now().pts[1] * 30} cm)");

            // Um traço com mais pontos do que antes cabiam.
            yield return ClickText("Limpar");
            yield return ClickText("Curvo");
            yield return Stroke(420, t => { float x = t * Mathf.PI * 2; return new Vector2(Mathf.Cos(x), Mathf.Sin(x)) * (0.62f + 0.09f * Mathf.Cos(x * 26)); });
            int many = Now().pts.Count;
            Check(many > 64 && many <= MillDrawing.MaxPoints, $"um traço comprido guarda {many} pontos");
            Shot("desenho_muitos");
            yield return Wait(0.3f);
            for (int i = 0; i < 6; i++) { Panel(EventType.ScrollWheel, ScreenOf(Root.Q("sketch").Q("ws-number-À volta")), 0, new Vector2(0, -3)); yield return null; }
            yield return Cut();
            Check(many <= MillDrawing.Most(Now()) && Now().repeat < 7, $"com {many} pontos, À volta para nas {Now().repeat} vezes");
            yield return ClickText("Limpar");
            yield return Stroke(60, t => new Vector2(0.45f + 0.35f * t, 0.15f * Mathf.Sin(t * 6)));
            for (int i = 0; i < 7; i++) { Panel(EventType.ScrollWheel, ScreenOf(Root.Q("sketch").Q("ws-number-À volta")), 0, new Vector2(0, -3)); yield return null; }
            yield return Cut();
            yield return MoveTo(w.DrawSpot(new Vector2(-0.2f, 0.9f)));
            yield return Wait(0.3f);
            Shot("desenho_volta");
            yield return Wait(0.3f);
            Check(Now().repeat >= 7, "um traço curto repete-se à volta: " + Now().repeat);

            // De lado: o pedido mostra o mesmo lado.
            yield return ClickText("De frente");
            yield return Wait(0.4f);
            Shot("desenho_frente");
            yield return Wait(0.3f);
            g.CloseWorkshop(null);
            yield return Wait(0.4f);
            Check(!w.Sketching && !w.IsOpen && !Seen(Root.Q("sketch")), "fechar a Oficina fecha o ecrã");
        }
    }
}
