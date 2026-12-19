using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>
    /// Ensaio da zona dos chãos sem ninguém a ver: Factory.exe -chao -ensaio-chao [pasta].
    /// Confirma que cada chão tem material e texturas e tapa a área toda, e mede os tempos. Com uma pasta guarda lá
    /// uma imagem de cada chão em cada vista, para rever o aspeto.
    /// </summary>
    public sealed class FloorsCheck : MonoBehaviour
    {
        static string folder;
        int wrong;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-ensaio-chao");
            if (i < 0) return;
            if (i + 1 < args.Length && !args[i + 1].StartsWith("-")) folder = args[i + 1];
            Application.runInBackground = true;
            DontDestroyOnLoad(new GameObject("Ensaio dos chãos").AddComponent<FloorsCheck>().gameObject);
        }

        void Fail(string what)
        {
            wrong++;
            Debug.LogError("[Chão] " + what);
        }

        IEnumerator Start()
        {
            yield return null;
            yield return null;
            var b = Game.I.floorsBench;
            if (b == null) { Fail("a zona não abriu"); Application.Quit(1); yield break; }
            if (folder != null) Directory.CreateDirectory(folder);

            for (int n = FloorsBench.Every; n < FloorFinish.All.Length; n++)
            {
                string name = n < 0 ? "todos" : FloorFinish.All[n].name;
                b.Show(n);
                float area = 0;
                int bases = 0;
                foreach (var r in b.Floor.GetComponentsInChildren<MeshRenderer>())
                {
                    if (r.name == "Borda") continue;
                    var m = r.sharedMaterial;
                    if (!m || m.shader.name != "Factory/Floor" || !m.shader.isSupported) { Fail($"{name}: material errado em {r.name}"); continue; }
                    foreach (var t in new[] { "_BaseMap", "_Detail", "_Use" }) if (!m.GetTexture(t)) Fail($"{name}: falta a textura {t}");
                    if (r.name != "Base") continue;
                    bases++;
                    var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                    var (v, tr) = (mesh.vertices, mesh.triangles);
                    for (int i = 0; i < tr.Length; i += 3)
                    {
                        float up = Vector3.Cross(v[tr[i + 1]] - v[tr[i]], v[tr[i + 2]] - v[tr[i]]).y / 2;
                        if (up <= 0) Fail($"{name}: triângulo virado para baixo");
                        area += up;
                    }
                }
                if (Mathf.Abs(area - 24 * 14) > 0.1f) Fail($"{name}: tapa {area:0.0} em vez de {24 * 14}");
                if (bases != (n < 0 ? FloorFinish.All.Length : 1)) Fail($"{name}: {bases} chãos à vista");
                if (b.Mirror.On != (n < 0 || FloorFinish.All[n].Mirrors)) Fail($"{name}: espelho trocado");

                foreach (FloorsBench.View view in Enum.GetValues(typeof(FloorsBench.View)))
                {
                    if (n < 0 && view != FloorsBench.View.Geral) continue;
                    b.Look(view);
                    if (folder == null) { yield return null; continue; }
                    for (int i = 0; i < 4; i++) yield return null;
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{n + 1}-{view}.png"));
                    yield return new WaitForSeconds(0.25f);
                }

                // Tempo de cada imagem na vista mais pesada.
                b.Look(FloorsBench.View.Rente);
                FrameLimit.Set(false);
                bool mirrors = b.Mirror.On;
                var spent = new float[2];
                // À vez, com e sem espelho, para o que mais estiver a correr pesar igual nos dois.
                for (int turn = 0; turn < 6; turn++)
                {
                    int k = mirrors ? turn % 2 : 0;
                    b.Mirror.Set(k == 1);
                    for (int i = 0; i < 8; i++) yield return null;
                    float from = Time.realtimeSinceStartup;
                    for (int i = 0; i < 50; i++) yield return null;
                    spent[k] += (Time.realtimeSinceStartup - from) / 50 * 1000 / (mirrors ? 3 : 6);
                }
                b.Mirror.Set(mirrors);
                Debug.Log($"[Chão] {name}: {spent[0]:0.0} ms por imagem{(mirrors ? $", {spent[1]:0.0} com espelho" : "")}");
            }
            Debug.Log($"[Chão] Ensaio: {(wrong == 0 ? "passou" : "FALHOU")}, {FloorFinish.All.Length} chãos, {wrong} erros");
            Application.Quit(wrong == 0 ? 0 : 1);
        }
    }
}
