using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Factory.Dev
{
    /// <summary>
    /// Procura píxeis inválidos (NaN ou infinito), que o brilho transforma em clarões brancos: Factory.exe -ensaio-clarao.
    /// Roda a vista à volta das máquinas e lê a imagem do espelho e a principal. Precisa de janela: em -batchmode não há imagem.
    /// </summary>
    public sealed class GlareCheck : MonoBehaviour
    {
        static Game G => Game.I;
        RenderTexture full;
        readonly Dictionary<string, int> guilty = new Dictionary<string, int>();
        int views, badMirror, badMain, traced;
        /// <summary>Acima disto um píxel sozinho já faz um clarão.</summary>
        const float Glare = 60;
        readonly float[] brightest = new float[2];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ensaio-clarao") < 0) return;
            Game.saveFolder = Path.Combine(Application.temporaryCachePath, "ensaio-clarao");
            Game.start = Game.testStart;
            Directory.CreateDirectory(Game.saveFolder);
            Application.runInBackground = true;
            DontDestroyOnLoad(new GameObject("Ensaio dos clarões").AddComponent<GlareCheck>().gameObject);
        }

        /// <summary>Quantos píxeis têm um valor que não é um número normal, ou tão claro que faz um clarão.</summary>
        int Broken(RenderTexture rt)
        {
            var r = AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBAHalf);
            r.WaitForCompletion();
            var d = r.GetData<ushort>();
            int n = 0, top = 0, limit = Mathf.FloatToHalf(Glare);
            for (int i = 0; i < d.Length; i++)
            {
                int v = d[i] & 0x7FFF;
                if (v >= 0x7C00 || v > limit) n++;
                if (v >= 0x7C00) continue;
                if (v > top) top = v;
            }
            int k = rt == full ? 1 : 0;
            brightest[k] = Mathf.Max(brightest[k], Mathf.HalfToFloat((ushort)top));
            return n;
        }

        static void Draw(Camera cam, RenderTexture to)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            var old = cam.targetTexture;
            bool post = data.renderPostProcessing;
            data.renderPostProcessing = false;
            cam.targetTexture = to;
            cam.Render();
            cam.targetTexture = old;
            data.renderPostProcessing = post;
        }

        /// <summary>Esconde metade de cada vez até sobrar a peça que estraga a imagem.</summary>
        void Trace(Camera cam, RenderTexture rt, string where)
        {
            var left = FindObjectsByType<Renderer>().Where(r => r.enabled && r.isVisible).ToList();
            var all = left.ToList();
            while (left.Count > 1)
            {
                var half = left.Take(left.Count / 2).ToList();
                foreach (var r in all) r.forceRenderingOff = !half.Contains(r);
                Draw(cam, rt);
                left = Broken(rt) > 0 ? half : left.Skip(left.Count / 2).ToList();
            }
            foreach (var r in all) r.forceRenderingOff = !left.Contains(r);
            Draw(cam, rt);
            bool sure = Broken(rt) > 0;
            foreach (var r in all) r.forceRenderingOff = false;
            var one = left.FirstOrDefault();
            string key = !sure ? where + ": só com várias peças juntas" : $"{where}: {one.name} de {one.transform.root.name}/{one.transform.parent?.name}, {one.sharedMaterial.name} ({one.sharedMaterial.shader.name})";
            guilty[key] = guilty.TryGetValue(key, out int n) ? n + 1 : 1;
        }

        void Look()
        {
            var main = G.rig.cam;
            var mirror = GameObject.Find("Câmara espelhada").GetComponent<Camera>();
            if (!full) full = new RenderTexture(Screen.width, Screen.height, 24, RenderTextureFormat.ARGBHalf);
            views++;
            var rt = mirror.targetTexture;
            mirror.Render();
            if (Broken(rt) > 0) { badMirror++; if (traced++ < 40) Trace(mirror, rt, "espelho"); mirror.Render(); }
            Draw(main, full);
            if (Broken(full) > 0) { badMain++; if (traced++ < 40) Trace(main, full, "imagem"); }
        }

        IEnumerator Start()
        {
            yield return null;
            yield return null;
            while (G.Money < 60000) G.Deliver(G.orders.Current.target);
            G.BuildExample();
            G.hud.ShowHelp(false);
            G.LayFloor(0, FloorPlan.Area(0), 3);
            yield return new WaitForSecondsRealtime(4);
            // Uma máquina de cada ferramenta ao longo de um tapete, e depois a que anda atrás do rato.
            var tools = (ToolType[])Enum.GetValues(typeof(ToolType));
            int placed = 0;
            for (int t = 0; t < tools.Length; t++)
            {
                while (G.Money < 60000) G.Deliver(G.orders.Current.target);
                var bp = new MachineBlueprint { color = t % 5, steps = { new ToolStep { type = tools[t] } } };
                for (int z = 0; z < FactoryGrid.Height; z++)
                {
                    bool done = false;
                    for (int x = 1; x < FactoryGrid.Width && !done; x++)
                        if (G.CanPlace(new Vector2Int(x, z), 1) && G.PlaceMachine(bp, new Vector2Int(x, z), 1) != null) done = true;
                    if (done) { placed++; break; }
                }
            }
            Debug.Log($"[Clarão] {placed} máquinas de {tools.Length} ferramentas");
            // Faces sem direção: dão um valor inválido mal uma luz lhes toque.
            int flat = 0;
            foreach (var mesh in FindObjectsByType<MeshFilter>(FindObjectsInactive.Include).Select(f => f.sharedMesh).Where(q => q && q.isReadable).Distinct())
            {
                int none = mesh.normals.Count(q => !(q.sqrMagnitude > 0.5f));
                if (none == 0) continue;
                flat++;
                Debug.Log($"[Clarão] {mesh.name}: {none} pontos sem direção");
            }
            var wait = new WaitForEndOfFrame();
            foreach (float dist in new[] { 9f, 16f, 30f })
                for (int p = 0; p < 4; p++)
                {
                    G.rig.LookAt(new Vector3(2 + p * 4, 0, 2 + p % 2 * 5), dist);
                    for (int a = 0; a < 60; a++)
                    {
                        // Sobe e desce enquanto dá a volta.
                        G.rig.Orbit(new Vector2(24.3f, Mathf.Sin(a * 0.35f) * 45));
                        yield return wait;
                        yield return wait;
                        Look();
                    }
                }
            foreach (var g in guilty.OrderByDescending(g => g.Value)) Debug.Log($"[Clarão] {g.Value}x {g.Key}");
            Debug.Log($"[Clarão] Ensaio: {(badMirror + badMain + flat == 0 ? "passou" : "FALHOU")}, {views} vistas, {flat} malhas com faces sem direção, {badMirror} com o espelho estragado, {badMain} com a imagem estragada; mais claro {brightest[0]:0.0} no espelho e {brightest[1]:0.0} na imagem");
            Application.Quit(badMirror + badMain + flat == 0 ? 0 : 1);
        }
    }
}
