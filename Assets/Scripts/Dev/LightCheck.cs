using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Ensaio da luz da zona de testes (-so-luz): trocar entre a de agora e a nova, as barras, o que custa a desenhar, e
    /// imagens das duas. Com -luz-provas ficheiro fotografa antes as afinações desse ficheiro, uma por linha.
    /// </summary>
    static class LightCheck
    {
        static readonly RealBeltBench.View[] views =
        {
            RealBeltBench.View.Foto, RealBeltBench.View.Perto, RealBeltBench.View.Máquina, RealBeltBench.View.Entrada, RealBeltBench.View.Geral, RealBeltBench.View.Controlo, RealBeltBench.View.Forno, RealBeltBench.View.Estantes
        };

        public static IEnumerator Run(RealBeltBench b, string folder, Action<string> fail)
        {
            var l = b.Light;
            var ui = Game.I.GetComponent<UIDocument>().rootVisualElement;
            b.Show(true);
            IEnumerator Shoot(string name)
            {
                if (folder == null) yield break;
                ui.style.display = DisplayStyle.None;
                foreach (var v in views)
                {
                    b.Look(v);
                    for (int i = 0; i < 5; i++) yield return null;
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"luz-{name}-{v}.png"));
                    yield return new WaitForSeconds(0.2f);
                }
                ui.style.display = DisplayStyle.Flex;
            }
            IEnumerator Settle()
            {
                yield return new WaitForSecondsRealtime(0.35f);
                for (int i = 0; i < 60 && !b.Reflected; i++) yield return null;
                if (!b.Reflected) fail("o metal não voltou a refletir a sala com a luz mudada");
            }

            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-luz-provas");
            if (at >= 0)
            {
                int n = 0;
                foreach (string line in File.ReadAllLines(args[at + 1]))
                {
                    if (line.Trim() == "") continue;
                    var look = LightBench.Fresh.Copy();
                    JsonUtility.FromJsonOverwrite(line, look);
                    l.Set(look);
                    yield return Settle();
                    yield return Shoot("prova" + n++);
                }
                yield break;
            }

            // A luz de agora tem de ficar com os números de sempre.
            void Old(string when)
            {
                var (sky, sun) = (RenderSettings.ambientSkyColor, RenderSettings.sun);
                if (Mathf.Abs(sky.r - 1) > 0.001f || Mathf.Abs(sky.b - 1.05f) > 0.001f || Mathf.Abs(sun.intensity - 1.3f) > 0.001f || Mathf.Abs(sun.shadowStrength - 0.75f) > 0.001f) fail($"a luz de agora mudou, {when}");
            }
            Old("ao abrir");
            if (l.New) fail("abre já com a luz nova");
            yield return Settle();
            yield return Shoot("atual");
            l.Use(true);
            yield return Settle();
            if (RenderSettings.ambientSkyColor.r > 0.9f) fail("a luz nova não baixa a luz geral");
            yield return Shoot("nova");

            // As barras: com o painel aberto mexem na luz nova, e Repor volta ao princípio.
            l.Show(true);
            for (int i = 0; i < 5; i++) yield return null;
            var bars = ui.Query<Slider>().Where(s => s.resolvedStyle.width > 0 && s.worldBound.x > ui.worldBound.width / 2).ToList();
            if (bars.Count != 11) fail($"o painel da luz mostra {bars.Count} barras em vez de 11");
            foreach (var s in bars)
            {
                var r = s.worldBound;
                if (r.yMax > ui.worldBound.yMax || r.yMin < 0) fail("há barras da luz fora do ecrã");
            }
            if (bars.Count > 0)
            {
                bars[0].value = 77;
                if (l.Mine.ambient != 77 || Mathf.Abs(RenderSettings.ambientSkyColor.r - 0.77f) > 0.001f) fail("a barra da luz geral não mexe na luz");
            }
            if (folder != null) { b.Look(RealBeltBench.View.Foto); yield return Settle(); ScreenCapture.CaptureScreenshot(Path.Combine(folder, "luz-menu.png")); yield return new WaitForSeconds(0.25f); }
            l.Reset();
            if (l.Mine.ambient != LightBench.Fresh.ambient) fail("Repor não volta aos números do princípio");
            l.Show(false);

            FrameLimit.Set(false);
            foreach (var v in new[] { RealBeltBench.View.Entrada, RealBeltBench.View.Geral, RealBeltBench.View.Estantes })
            {
                b.Look(v);
                var spent = new[] { new List<float>(), new List<float>() };
                for (int turn = 0; turn < 8; turn++)
                {
                    l.Use(turn % 2 == 1);
                    yield return Settle();
                    for (int i = 0; i < 90; i++) { yield return null; if (i > 9) spent[turn % 2].Add(Time.unscaledDeltaTime * 1000); }
                }
                foreach (var s in spent) s.Sort();
                float a = spent[0][spent[0].Count / 2], c = spent[1][spent[1].Count / 2];
                Debug.Log($"[Tapete] Luz, {v} a {Screen.width}x{Screen.height}: atual {a:0.0} ms ({1000 / a:0} FPS), nova {c:0.0} ms ({1000 / c:0} FPS)");
            }
            l.Use(false);
            Old("depois de trocar");
        }
    }
}
