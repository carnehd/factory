using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Pôr a inspeção, parar, soltar, rodar a peça e ver o histórico, com o rato (-parte inspecao).</summary>
    public sealed partial class AutoTest
    {
        string wheelSaid;

        /// <summary>Três passos da roda do rato. Conta os que o jogo leu e os que a interface recebeu.</summary>
        IEnumerator Wheel(Vector2 at, float way = 120)
        {
            int read = 0, got = 0;
            string on = "";
            EventCallback<WheelEvent> count = e => { got++; on = (e.target as VisualElement)?.name; };
            Root.panel.visualTree.RegisterCallback(count, TrickleDown.TrickleDown);
            for (int i = 0; i < 3; i++)
            {
                InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = at, scroll = new Vector2(0, way) });
                yield return null;
                if (Mouse.current.scroll.ReadValue().y != 0) read++;
                yield return null;
                if (Mouse.current.scroll.ReadValue().y != 0) read++;
            }
            yield return Wait(0.1f);
            Root.panel.visualTree.UnregisterCallback(count, TrickleDown.TrickleDown);
            wheelSaid = $"[lidos {read}, recebidos {got} em {on}, janela {(Application.isFocused ? "à frente" : "atrás")}, rato {(Mouse.current.position.ReadValue() - at).magnitude:0}] ";
        }

        IEnumerator InspectorClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 50000);
            g.simSpeed = 0;
            var v = InspectorTrial.Build(g);
            g.warehouse.Endless = true;
            g.RemoveEntity(v);
            g.rig.LookAt(new Vector3(12, 0.4f, 7f), 8, 0, 48);
            yield return Wait(1);
            string Text(string of) => string.Join(" | ", Root.Q(of).Query<Label>().ToList().Where(Seen).Select(l => l.text));

            // Pôr no meio da linha, a partir do menu.
            while (g.build.Rotation != 1) g.build.Turn();
            yield return ClickUi("bar-machines");
            yield return Wait(0.4f);
            g.hud.Reach("machine-inspector");
            yield return Wait(0.2f);
            Check(Seen(Root.Q("machine-inspector")), "a Inspeção está no menu das máquinas");
            Shot("inspecao_menu");
            yield return Wait(0.3f);
            yield return ClickUi("machine-inspector");
            yield return MoveTo(ScreenOf(C(12, 7)));
            yield return Wait(0.3f);
            Check(g.build.Mode == BuildMode.Inspector && g.build.Price == Balance.InspectorPrice, "e fica na mão, com o preço");
            yield return Click(ScreenOf(C(12, 7)));
            yield return Wait(0.6f);
            v = g.grid[C(12, 7)] as Inspector;
            Check(v != null && ((Belt)g.grid[C(11, 7)]).HasOut(1) && g.hud.Shown == v && Seen(Root.Q("inspect")), "um clique põe-na na linha e abre os detalhes");
            Check(Text("inspect").Contains("Ainda não passou nenhuma peça.") && !Seen(Root.Q("inspect-piece")), "sem peças, só diz que ainda não passou nenhuma");
            Check(Root.Q("inspect-pass").ClassListContains("on") && !Root.Q("inspect-stop").ClassListContains("on"), "começa a deixar seguir");
            Shot("inspecao_vazia");
            yield return Wait(0.3f);

            // A deixar seguir, o histórico enche.
            g.simSpeed = 4;
            yield return Until(() => v.log.entries.Count >= 6 && v.log.entries.Skip(v.log.entries.Count - 5).Select(e => v.log.kinds[e.kind].shape.substance).Distinct().Count() == 2, 90);
            g.simSpeed = 0;
            yield return Wait(0.6f);
            int n = v.log.entries.Count;
            var first = Root.Q("inspect-row-0");
            Check(Seen(first) && Text("inspect").Contains(n + " peças") && Text("inspect").Contains("Madeira · ") && Text("inspect").Contains("Alumínio · ") && Text("inspect").Contains(" cm"), $"o histórico tem as {n}, com medidas, material e peso: " + string.Join(" | ", first.Query<Label>().ToList().Select(l => l.text)));
            Check(Seen(Root.Q("inspect-piece")) && !Text("inspect-piece").Contains("Peça parada"), "a deixar seguir, mostra a peça que lá está ou a última");
            var panel = Root.Q("inspect").worldBound;
            var over = Root.Q("inspect").Query<Label>().ToList().Where(l => Seen(l) && l.worldBound.width > 1 && !l.ClassListContains("inspect-order") && !l.ClassListContains("inspect-stuff") && l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x > l.worldBound.width + 1.5f && !l.ClassListContains("about-why")).Select(l => l.text).ToList();
            Check(over.Count == 0, "nada fica cortado: " + string.Join(", ", over));
            Shot("inspecao_seguir");
            yield return Wait(0.3f);
            yield return ClickUi("inspect-row-1");
            yield return Wait(0.6f);
            Check(Seen(Root.Q("inspect-piece")) && Text("inspect-piece").Contains("Passou no dia 1") && Text("inspect-piece").Contains(" cm") && Text("inspect-piece").Contains(" kg"), "clicar numa do histórico mostra-a em grande: " + Text("inspect-piece"));
            yield return ClickUi("inspect-row-1");
            yield return Wait(0.5f);
            Check(!Text("inspect-piece").Contains("Passou no dia"), "e outro clique larga-a");

            // Parar.
            yield return ClickUi("inspect-stop");
            yield return Wait(0.3f);
            Check(v.Stopping && Root.Q("inspect-stop").ClassListContains("on"), "um clique em Parar muda a máquina");
            g.simSpeed = 4;
            yield return Until(() => v.Holding, 60);
            yield return Wait(1.5f);
            g.simSpeed = 0;
            n = v.log.entries.Count;
            yield return Wait(0.6f);
            Check(v.Holding && Seen(Root.Q("inspect-release")) && Text("inspect-piece").StartsWith("Peça parada") && Text("inspect-piece").Contains(" cm"), "a peça para, e vê-se em grande com as medidas: " + Text("inspect-piece"));
            panel = Root.Q("inspect").worldBound;
            Check(panel.yMax <= Root.Q("bottom-bar", (string)null)?.worldBound.yMin || panel.yMax < Root.worldBound.height - 60, $"o painel cabe ({panel.width:0} × {panel.height:0}, até {panel.yMax:0} de {Root.worldBound.height:0})");
            Shot("inspecao_parada");
            yield return Wait(0.3f);

            // Rodar 360° e aproximar.
            var part = GameObject.Find("Peça na inspeção").transform.Find("Peça");
            var cam = part.parent.GetComponentInChildren<Camera>();
            var middle = ScreenOf(Root.Q("inspect-view"));
            float unit = Screen.height / 900f, around = 0;
            Quaternion start = part.localRotation, factoryCam = g.rig.cam.transform.rotation;
            for (int i = 0; i < 5; i++)
            {
                var was = part.localRotation;
                yield return Drag(middle, new Vector2(125 * unit, 0), 8);
                around += Quaternion.Angle(was, part.localRotation);
            }
            Check(around > 330, $"arrastar cinco vezes dá a volta toda ({around:0}°)");
            yield return Drag(middle, new Vector2(20 * unit, 80 * unit), 8);
            Shot("inspecao_rodada");
            yield return Wait(0.3f);
            float far = -cam.transform.localPosition.z;
            Vector3 factoryAt = g.rig.cam.transform.position;
            yield return Wheel(middle);
            yield return MoveTo(middle);
            yield return Wait(0.4f);
            Check(-cam.transform.localPosition.z < far * 0.8f && Quaternion.Angle(factoryCam, g.rig.cam.transform.rotation) < 0.5f && (g.rig.cam.transform.position - factoryAt).magnitude < 0.01f, $"a roda do rato aproxima a peça, e a fábrica atrás não mexe ({wheelSaid}{far:0.00} para {-cam.transform.localPosition.z:0.00}; {Quaternion.Angle(factoryCam, g.rig.cam.transform.rotation):0.0}°, {(g.rig.cam.transform.position - factoryAt).magnitude:0.000})");
            yield return ClickUi("inspect-face");
            yield return Wait(0.2f);
            Check(Quaternion.Angle(start, part.localRotation) < 1, "o botão volta à vista do princípio");

            // Soltar.
            yield return ClickUi("inspect-release");
            g.simSpeed = 4;
            yield return Until(() => v.log.entries.Count == n + 1 && v.Holding, 60);
            g.simSpeed = 0;
            yield return Wait(0.6f);
            Check(v.log.entries.Count == n + 1 && v.log.entries[n].held && v.Holding && Text("inspect").Contains(n + 1 + " peças"), "Soltar peça deixa-a ir, a seguinte para, e a que foi está no histórico");
            Shot("inspecao_seguinte");
            yield return Wait(0.3f);
            yield return ClickUi("inspect-pass");
            g.simSpeed = 4;
            yield return Until(() => v.log.entries.Count >= n + 4, 60);
            g.simSpeed = 0;
            Check(v.log.entries.Count >= n + 4 && !v.Stopping, "Deixar seguir retoma a linha");

            // Muitas peças: a lista continua leve.
            for (int i = 0; i < 5000; i++) v.log.Add(i % 3, i % 5 == 0);
            yield return Wait(0.6f);
            int rows = Root.Q("inspect-list").Query<Button>().ToList().Count;
            Check(rows < 30, $"com cinco mil peças, a lista só monta {rows} linhas");
            string Range() => Root.Q("inspect-newer").parent.Q<Label>().text;
            Check(Text("inspect").Contains("Últimas 100 de 5") && Range() == "1 a 20 de 100" && !Root.Q("inspect-newer").enabledSelf, "o histórico mostra as últimas 100, em páginas de 20: " + Range());
            int total = v.log.entries.Count;
            yield return ClickUi("inspect-older");
            yield return Wait(0.4f);
            string SizeOf(int k) { var s = v.log.kinds[v.log.entries[k].kind].shape.size * 100; return $"{s.x:0} × {s.z:0} × {s.y:0} cm"; }
            Check(Range() == "21 a 40 de 100" && Root.Q("inspect-row-0").Q<Label>().text == SizeOf(total - 21), "a seta mostra as 20 seguintes");
            v.log.Add(1, false);
            yield return Wait(0.5f);
            Check(Range() == "21 a 40 de 100" && Root.Q("inspect-row-0").Q<Label>().text == SizeOf(total - 21), "noutra página, as peças novas não empurram as que se estão a ver");
            yield return ClickUi("inspect-row-1");
            yield return Wait(0.5f);
            Check(Seen(Root.Q("inspect-piece")) && Root.Q("inspect-row-1").ClassListContains("on"), "e clicar numa mostra essa");
            Shot("inspecao_pagina");
            yield return Wait(0.3f);
            yield return ClickUi("inspect-row-1");
            for (int i = 0; i < 3; i++) { yield return ClickUi("inspect-older"); yield return Wait(0.3f); }
            Check(Range() == "81 a 100 de 100" && !Root.Q("inspect-older").enabledSelf, "a última página acaba na centésima: " + Range());
            for (int i = 0; i < 4; i++) { yield return ClickUi("inspect-newer"); yield return Wait(0.3f); }
            Check(Range() == "1 a 20 de 100" && Root.Q("inspect-row-0").Q<Label>().text == SizeOf(total), "e de volta à primeira aparece a mais recente");
            Shot("inspecao_muitas");
            yield return Wait(0.3f);
            yield return ClickUi("inspect-close");
            yield return Wait(0.4f);
            Check(!Seen(Root.Q("inspect")) && !cam.enabled, "o X fecha os detalhes");
            yield return Drawer(1);
            yield return ClickUi("placed-inspector-0");
            yield return Wait(0.6f);
            Check(!Seen(Root.Q("inspect")) && Seen(Root.Q("band-open")), "na lista da Fábrica, fica na faixa");
            Shot("inspecao_fabrica");
            yield return Wait(0.3f);
            g.hud.ToggleFactory();
        }
    }
}
