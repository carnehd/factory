using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>
    /// Factory.exe -elevadores -ensaio-elevadores pasta: fotografa cada elevador com o desenho novo e com o de antes, e carrega nos botões
    /// dele. Com -guardar só monta o mapa e guarda-o nessa pasta, para o medir noutra versão.
    /// </summary>
    public sealed class LiftLooks : MonoBehaviour
    {
        static string to;
        int bad;

        /// <summary>Quem chama é FullCheck, que o jogo já conhece quando só se troca o código.</summary>
        internal static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-ensaio-elevadores");
            if (at < 0) return;
            to = args[at + 1];
            Directory.CreateDirectory(to);
            bool keep = Array.IndexOf(args, "-guardar") >= 0;
            Game.saveFolder = keep ? to : Path.Combine(Application.temporaryCachePath, "ensaio-elevadores-" + System.Diagnostics.Process.GetCurrentProcess().Id);
            Directory.CreateDirectory(Game.saveFolder);
            Game.trialMoneyInTests = true;
            Game.saveInTests = keep;
            Application.runInBackground = true;
            DontDestroyOnLoad(new GameObject("Ensaio dos elevadores").AddComponent<LiftLooks>().gameObject);
        }

        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;
        void OnLog(string m, string stack, LogType t) { if (t == LogType.Exception || t == LogType.Error) bad++; }
        static void Say(string s) => Debug.Log("[Elevadores] " + s);
        void Check(bool ok, string what) { if (!ok) bad++; Say((ok ? "certo: " : "ERRO: ") + what); }

        Color32[] seen;
        IEnumerator Shot(string name)
        {
            for (int i = 0; i < 14; i++) yield return null;
            yield return new WaitForEndOfFrame();
            var t = ScreenCapture.CaptureScreenshotAsTexture();
            seen = t.GetPixels32();
            File.WriteAllBytes(Path.Combine(to, name + ".png"), t.EncodeToPNG());
            Destroy(t);
        }

        IEnumerator Start()
        {
            while (!Game.I || !Game.I.grid.entities.Exists(e => e is LiftStation)) yield return null;
            var g = Game.I;
            for (int i = 0; i < 20; i++) yield return null;
            if (Game.saveInTests)
            {
                g.Save(true);
                yield return new WaitForSecondsRealtime(1);
                Say($"guardado com {g.grid.entities.Count(e => e is LiftStation)} elevadores");
                Application.Quit();
                yield break;
            }
            foreach (var d in new UnityEngine.InputSystem.InputDevice[] { UnityEngine.InputSystem.Mouse.current, UnityEngine.InputSystem.Keyboard.current }) if (d != null) UnityEngine.InputSystem.InputSystem.DisableDevice(d);
            var root = g.GetComponent<UIDocument>().rootVisualElement;
            g.simSpeed = 1;
            yield return Shot("tudo");
            root.style.display = DisplayStyle.None;
            foreach (var s in g.grid.entities.OfType<LiftStation>().GroupBy(l => l.kind).Select(x => x.First()).ToList())
                foreach (float far in new[] { 7f, 24f })
                {
                    Crowd.Set(true, true, true, false);
                    var focus = (FactoryGrid.World(s.origin) + FactoryGrid.World(s.OutCell(0))) / 2 + Vector3.up * (far < 10 ? 0.9f : 2.5f);
                    g.rig.LookAt(focus, far, 25, 22);
                    g.simSpeed = 1;
                    yield return new WaitForSecondsRealtime(1.6f);
                    g.simSpeed = 0;
                    yield return Shot($"{s.kind}-{far}-novo");
                    var a = seen;
                    Crowd.Set(false, false, false, false);
                    yield return Shot($"{s.kind}-{far}-antes");
                    Say($"{s.kind} a {far} m, desenho novo e de antes: {CrowdCheck.Apart(a, seen)}");
                }
            Crowd.Set(true, true, true, true);
            g.simSpeed = 1;
            // Em cada andar só se vê o elevador até ao teto dele.
            for (int l = 0; l < FactoryGrid.Levels; l++)
            {
                g.ShowLevel(l);
                float top = Shader.GetGlobalFloat("_StoreyTop");
                Check(l == FactoryGrid.Levels - 1 ? top == 0 : Mathf.Abs(top - (l + 1) * 2.5f + 0.14f) < 1e-3f, $"no andar {l + 1} corta-se a {top:0.00} m");
                for (int i = 0; i < 60; i++) yield return null;
                int wrong = 0, inside = 0;
                foreach (var s in g.grid.entities.OfType<LiftStation>()) foreach (var p in s.Core.Items) { inside++; if (p.t.gameObject.layer != FactoryGrid.Layer(Storey.Of(p.t.position.y))) wrong++; }
                Check(wrong == 0 && inside > 0, $"{inside} peças dentro dos elevadores, {wrong} no andar errado");
                foreach (var s in g.grid.entities.OfType<LiftStation>().GroupBy(e => e.kind).Select(x => x.First()).ToList())
                {
                    g.rig.LookAt((FactoryGrid.World(s.origin) + FactoryGrid.World(s.OutCell(0))) / 2 + Vector3.up * (l * 2.5f + 1), 10, 25, 38);
                    yield return Shot($"andar{l + 1}-{s.kind}");
                }
                g.rig.LookAt(new Vector3(13, l * 2.5f, 13), 30, -25, 40);
                yield return Shot($"andar{l + 1}-tudo");
            }
            g.ShowLevel(0);
            root.style.display = DisplayStyle.Flex;

            void Click(string name)
            {
                if (root.Q(name) is { } v && v is not Button)
                {
                    Check(v.enabledInHierarchy, "há o botão " + name);
                    using var c = ClickEvent.GetPooled();
                    c.target = v;
                    v.SendEvent(c);
                    return;
                }
                var b = root.Q<Button>(name);
                Check(b != null && b.enabledInHierarchy, "há o botão " + name);
                if (b == null) return;
                using var e = NavigationSubmitEvent.GetPooled();
                e.target = b;
                b.SendEvent(e);
            }
            var table = g.grid.entities.OfType<LiftStation>().First(l => l.kind == LiftKind.Mesa);
            g.rig.LookAt(FactoryGrid.World(table.origin) + Vector3.up, 15, 25, 35);
            g.simSpeed = 1;
            for (float t = 0; t < 30 && !table.Slow; t += 0.5f) { g.Simulate(0.5f); yield return null; }
            g.hud.ShowCard(table);
            for (int i = 0; i < 40; i++) yield return null;
            Check(table.Slow && root.Q<Button>("card-match") != null, "a mesa avisa que é mais lenta do que o tapete");
            yield return Shot("cartao");
            for (int i = 0; i < 20; i++) yield return null;
            yield return Shot("regular");
            int money = g.Money;
            Click("lift-level-1");
            yield return null;
            Check(table.level == 1 && money - g.Money == 300, $"subir ao nível 2 custou {money - g.Money} €");
            var slider = root.Q<Slider>("lift-pace");
            slider.value = 97;
            yield return null;
            Check(table.pace == 97, "o cursor muda a velocidade");
            table.wear = 0.7f;
            yield return new WaitForSecondsRealtime(0.6f);
            for (int i = 0; i < 20; i++) yield return null;
            Click("lift-care");
            yield return null;
            Check(table.wear == 0, "a manutenção limpa o desgaste");
            slider = root.Q<Slider>("lift-pace");
            slider.value = 60;
            for (int i = 0; i < 10; i++) yield return null;
            Click("card-match");
            for (int i = 0; i < 10; i++) yield return null;
            Check(table.Matched && table.Pace == 80 && root.Q<Button>("card-match") == null, "o botão Acertar acerta e desaparece");
            table.broken = 200;
            yield return new WaitForSecondsRealtime(0.6f);
            for (int i = 0; i < 40; i++) yield return null;
            yield return Shot("avariado");
            Click("card-repair");
            yield return null;
            Check(table.broken == 0, "reparado");
            g.hud.ShowCard(null);
            g.build.SetMode(BuildMode.Lift);
            for (int i = 0; i < 10; i++) yield return null;
            yield return Shot("comprar");
            Say($"Ensaio: {(bad == 0 ? "passou" : "FALHOU")}, {bad} problemas");
            Application.Quit();
        }
    }
}
