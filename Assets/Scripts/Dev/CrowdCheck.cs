using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Factory.exe -linha -ensaio-linha pasta: fotografa o mesmo instante com o desenho de antes e com o novo, e mede a diferença e o tempo.</summary>
    public sealed class CrowdCheck : MonoBehaviour
    {
        static string shots;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-ensaio-linha");
            if (at < 0) return;
            shots = args[at + 1];
            Game.saveFolder = Path.Combine(Application.temporaryCachePath, "ensaio-linha-" + System.Diagnostics.Process.GetCurrentProcess().Id);
            Directory.CreateDirectory(Game.saveFolder);
            Game.trialMoneyInTests = true;
            Application.runInBackground = true;
            DontDestroyOnLoad(new GameObject("Ensaio da linha").AddComponent<CrowdCheck>().gameObject);
        }

        static void Say(string s) => Debug.Log("[Linha] " + s);
        Color32[] seen;

        IEnumerator Shot(string name)
        {
            for (int i = 0; i < 12; i++) yield return null;
            if (name[0] == 's') yield return new WaitForSecondsRealtime(1.5f);
            yield return new WaitForEndOfFrame();
            var t = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(shots, name + ".png"), t.EncodeToPNG());
            seen = t.GetPixels32();
            Destroy(t);
        }

        internal static string Apart(Color32[] a, Color32[] b)
        {
            double sum = 0; int far = 0;
            for (int i = 0; i < a.Length; i++)
            {
                int d = Mathf.Max(Mathf.Abs(a[i].r - b[i].r), Mathf.Abs(a[i].g - b[i].g), Mathf.Abs(a[i].b - b[i].b));
                sum += d;
                if (d > 24) far++;
            }
            return $"diferença média {sum / a.Length:0.00} em 255, {far * 100f / a.Length:0.00}% dos pontos mudam bem";
        }

        IEnumerator Pace(string what)
        {
            for (int i = 0; i < 20; i++) yield return null;
            float from = Time.realtimeSinceStartup; int n = 0;
            while (Time.realtimeSinceStartup - from < 1.2f) { yield return null; n++; }
            Say($"{what}: {(Time.realtimeSinceStartup - from) * 1000 / n:0.00} ms");
        }

        IEnumerator Start()
        {
            while (!Game.I || CrowdTrial.panel == null) yield return null;
            FrameLimit.Set(false);
            // O rato de quem está ao computador não mexe na vista.
            foreach (var d in new UnityEngine.InputSystem.InputDevice[] { UnityEngine.InputSystem.Mouse.current, UnityEngine.InputSystem.Keyboard.current }) if (d != null) UnityEngine.InputSystem.InputSystem.DisableDevice(d);
            var g = Game.I;
            var machines = g.grid.entities.OfType<Machine>().ToList();
            Say($"ao abrir, com peça: {machines.Count(m => !m.Core.Empty)}");
            Say($"{machines.Count} robôs, {Screen.width}x{Screen.height}");
            foreach (var (n, near, far) in Part.Made()) Say($"triângulos {n}: {near} perto, {Part.MiddleOf(n)} no meio, {far} longe");
            g.simSpeed = 4;
            yield return new WaitForSecondsRealtime(6);
            g.simSpeed = 1;
            Say($"feitos {string.Join(" ", machines.Select(m => m.Made))}; a queixar-se: {string.Join("; ", machines.Where(m => m.Core.Skipped != null).Select(m => m.bp.name + ": " + m.Core.Skipped).Distinct())}");
            var root = CrowdTrial.panel.parent;
            for (int v = 0; v < CrowdTrial.Views.Length; v++)
            {
                CrowdTrial.Look(g, v);
                // A câmara desliza até lá.
                yield return new WaitForSecondsRealtime(1.8f);
                string at = CrowdTrial.Views[v].name;
                Crowd.Set(false, false, false, false); yield return Pace(at + ", antes");
                Crowd.Set(true, true, true, false); yield return Pace(at + ", depois");
                g.simSpeed = 0;
                root.style.display = UnityEngine.UIElements.DisplayStyle.None;
                Crowd.Set(false, false, false, false); yield return Shot(v + "-antes"); var a = seen;
                yield return Shot(v + "-antes2"); Say($"{at}, a mesma coisa duas vezes: {Apart(a, seen)}");
                Crowd.Set(true, false, false, false); yield return Shot(v + "-1"); Say($"{at}, de uma vez: {Apart(a, seen)}");
                Crowd.Set(false, true, false, false); yield return Shot(v + "-2"); Say($"{at}, versões de longe: {Apart(a, seen)}");
                Crowd.Set(true, true, true, false); yield return Shot(v + "-depois"); Say($"{at}, tudo: {Apart(a, seen)}");
                if (v == 0)
                {
                    var all = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).Where(r => r.isVisible).ToList();
                    Say($"dadas como visíveis: {all.Count}, das quais braços {all.Count(r => r.transform.parent && r.transform.parent.name is "Braço" or "Torre")}");
                }
                root.style.display = UnityEngine.UIElements.DisplayStyle.Flex;
                g.simSpeed = 1;
            }
            // Parado sem ninguém ver: ao voltar, o braço tem de estar onde estaria.
            CrowdTrial.Look(g, 1);
            foreach (bool still in new[] { false, true })
            {
                Crowd.Set(true, true, still, false);
                for (int i = 0; i < 5; i++) yield return null;
                g.rig.LookAt(new Vector3(60, 0, -10), 8, 180, 30);
                g.simSpeed = 0;
                yield return new WaitForSecondsRealtime(1.5f);
                Say($"à vista: {machines.Count(m => m.Core.Arm.Watched)}");
                for (int i = 0; i < 37; i++) { g.simSpeed = 1; g.Simulate(0.05f); g.simSpeed = 0; }
                int before = machines.Sum(m => m.Made);
                string Where() => string.Join(" ", machines.Take(8).Select(m => m.Core.Arm.Hand.localPosition.ToString("0.000")));
                string away = Where();
                CrowdTrial.Look(g, 1);
                yield return new WaitForSecondsRealtime(1.5f);
                Say($"{(still ? "parado" : "sempre a mexer")}: ao voltar {(away == Where() ? "está igual" : "acertou-se")}");
                // A prova: pedir outra vez a mesma posição não muda nada.
                string now = Where();
                Crowd.Set(true, true, false, false);
                foreach (var m in machines) m.Core.Tick(0);
                Say($"{(still ? "parado" : "sempre a mexer")}: {(now == Where() ? "certo: o braço está onde devia" : "ERRO: o braço não está onde devia\n" + now + "\n" + Where())}");
            }
            // As sombras encurtam aos poucos e voltam.
            Crowd.Set(true, true, true, true);
            Crowd.Weak = true; yield return new WaitForSecondsRealtime(6.5f);
            CrowdTrial.Look(g, 2); yield return Shot("sombras-curtas"); Say($"sombras no mínimo: {Crowd.Share:0.00}");
            Crowd.Weak = false; yield return new WaitForSecondsRealtime(6.5f); Say($"sombras de volta: {Crowd.Share:0.00}");
            yield return Shot("sombras-normais");
            Say("fim");
            Application.Quit(0);
        }
    }
}
