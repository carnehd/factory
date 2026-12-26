using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>
    /// À procura de engasgos: Factory.exe [-chao] -ensaio-ritmo. Vê cada imagem em vez da média, com vários limites à
    /// vez, para o que mais estiver a correr no computador pesar igual em todos.
    /// </summary>
    public sealed class FrameCheck : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            FullCheck.Init();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ensaio-ritmo") < 0) return;
            // Uma pasta à parte, para não tocar nas máquinas de quem joga.
            Game.saveFolder = Path.Combine(Application.temporaryCachePath, "ensaio-ritmo");
            Game.start = Game.testStart;
            Directory.CreateDirectory(Game.saveFolder);
            Application.runInBackground = true;
            DontDestroyOnLoad(new GameObject("Ensaio do ritmo").AddComponent<FrameCheck>().gameObject);
        }

        static float At(List<float> sorted, float part) => sorted.Count == 0 ? 0 : sorted[Mathf.Min(sorted.Count - 1, (int)(sorted.Count * part))];

        IEnumerator Start()
        {
            FrameLimit.Set(false);
            for (int i = 0; i < 60; i++) yield return null;
            Debug.Log($"[Ritmo] {(Game.FloorsOnly ? "chãos" : "jogo")}, {Screen.width}x{Screen.height}, {Screen.currentResolution.refreshRateRatio.value:0} Hz");
            var b = Game.I.floorsBench;
            if (b != null)
            {
                for (int n = 1; n < FloorFinish.All.Length; n++)
                {
                    b.Show(n);
                    float worst = 0;
                    for (int i = 0; i < 12; i++) { yield return null; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
                    Debug.Log($"[Ritmo] Trocar para {FloorFinish.All[n].name}: pior imagem {worst * 1000:0} ms");
                }
                b.Show(3);
                b.Look(FloorsBench.View.Rente);
            }

            string[] names = { "sem limite", $"limite de {FrameLimit.Fps}", "limite de 100" };
            var frames = new List<float>[names.Length];
            var gpu = new List<float>[names.Length];
            for (int k = 0; k < names.Length; k++) (frames[k], gpu[k]) = (new List<float>(), new List<float>());
            var timing = new FrameTiming[1];
            for (int turn = 0; turn < names.Length * 6; turn++)
            {
                int k = turn % names.Length;
                FrameLimit.Set(k == 1);
                if (k == 2) Application.targetFrameRate = 100;
                for (int i = 0; i < 15; i++) yield return null;
                float end = Time.realtimeSinceStartup + 1.5f;
                while (Time.realtimeSinceStartup < end)
                {
                    yield return null;
                    frames[k].Add(Time.unscaledDeltaTime * 1000);
                    FrameTimingManager.CaptureFrameTimings();
                    if (FrameTimingManager.GetLatestTimings(1, timing) > 0) gpu[k].Add((float)timing[0].gpuFrameTime);
                }
            }
            for (int k = 0; k < names.Length; k++)
            {
                frames[k].Sort();
                gpu[k].Sort();
                float mid = At(frames[k], 0.5f);
                Debug.Log($"[Ritmo] {names[k]}: normal {mid:0.0} ms, 1% piores {At(frames[k], 0.99f):0.0}, pior {At(frames[k], 1):0.0}, acima de 16,7 ms {frames[k].FindAll(f => f > 16.7f).Count} em {frames[k].Count}; placa {At(gpu[k], 0.5f):0.0}");
            }
            Application.Quit(0);
        }
    }
}
