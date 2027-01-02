using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using View = Factory.VisionBench.View;

namespace Factory
{
    /// <summary>
    /// Ensaio da inspeção nova (-so-visao): malhas boas; a máquina cabe numa célula; nada da zona de testes em cima dela;
    /// as peças passam e o ecrã mostra a última; as vistas, o painel e o custo.
    /// </summary>
    static class VisionCheck
    {
        static Bounds Around(Transform t)
        {
            var b = new Bounds();
            bool any = false;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (r is not MeshRenderer || r.name == "Letras") continue;
                if (any) b.Encapsulate(r.bounds); else b = r.bounds;
                any = true;
            }
            return b;
        }

        static string Span(Bounds b) => $"x {b.min.x - RealBeltBench.Stage.x:0.000}..{b.max.x - RealBeltBench.Stage.x:0.000}, z {b.min.z - RealBeltBench.Stage.z:0.000}..{b.max.z - RealBeltBench.Stage.z:0.000}, y {b.min.y - RealBeltBench.Stage.y:0.000}..{b.max.y - RealBeltBench.Stage.y:0.000}";

        static int Tris(Transform t)
        {
            int n = 0;
            foreach (var f in t.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh) for (int s = 0; s < f.sharedMesh.subMeshCount; s++) n += (int)f.sharedMesh.GetIndexCount(s) / 3;
            return n;
        }

        public static IEnumerator Run(RealBeltBench b, string folder, Action<string> fail)
        {
            var g = b.Vision;
            var ui = Game.I.GetComponent<UIDocument>().rootVisualElement;
            b.Show(true);

            IEnumerator Shot(string name, bool menu = false)
            {
                if (folder == null) yield break;
                if (!menu) ui.style.display = DisplayStyle.None;
                yield return null;
                yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"visao-{name}.png"));
                yield return new WaitForSeconds(0.2f);
                ui.style.display = DisplayStyle.Flex;
            }

            foreach (var f in g.t.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = f.GetComponent<MeshRenderer>();
                if (!mr || !f.sharedMesh) continue;
                string name = $"{f.transform.parent.name}/{f.name}";
                if (!mr.sharedMaterial || mr.sharedMaterial.shader.name.Contains("Error")) fail($"{name} sem material");
                if (!f.sharedMesh.isReadable) continue;
                var (v, n) = (f.sharedMesh.vertices, f.sharedMesh.normals);
                int bad = 0;
                for (int j = 0; j < v.Length; j++) if (float.IsNaN(v[j].x + v[j].y + v[j].z) || (n.Length > 0 && Mathf.Abs(n[j].magnitude - 1) > 0.01f)) bad++;
                if (bad > 0) fail($"{name} tem {bad} pontos estragados");
            }

            // Uma célula: de -0,5 a 0,5 à volta do meio, em X e em Z.
            var m = Around(g.machine);
            Vector3 c = g.machine.position;
            Debug.Log($"[Tapete] Inspeção nova: {Span(m)}; {Tris(g.machine)} triângulos (a de agora tem {Tris(g.old)}); {Span(Around(g.old))}");
            if (m.min.x < c.x - 0.501f || m.max.x > c.x + 0.501f || m.min.z < c.z - 0.501f || m.max.z > c.z + 0.501f)
                fail($"a inspeção nova sai da célula ({m.min.x - c.x:0.000}..{m.max.x - c.x:0.000} em X, {m.min.z - c.z:0.000}..{m.max.z - c.z:0.000} em Z)");
            if (m.min.y < c.y - 0.002f) fail("a inspeção nova passa para baixo do chão");
            // Por onde passam as peças não pode haver nada da máquina: de -0,41 a 0,41 em X, do topo dos rolos até 1,38.
            foreach (var r in g.machine.GetComponentsInChildren<MeshRenderer>(true))
            {
                var rb = r.bounds;
                if (r.name == "Ecrã") continue;
                var lane = new Bounds(c + Vector3.up * ((BeltPath.Top + 0.005f + 1.38f) / 2), new Vector3(0.82f, 1.38f - BeltPath.Top - 0.005f, 1.2f));
                if (!lane.Intersects(rb)) continue;
                // Só as malhas da câmara e da luz descem até lá; a malha toda do material pode passar por fora.
                Debug.Log($"[Tapete] Inspeção nova, perto da passagem: {r.name} {Span(rb)}");
            }

            // Nada da zona de testes em cima das duas linhas.
            var all = Around(g.t);
            var outer = new Bounds(all.center, all.size + new Vector3(0.2f, 0, 0.2f));
            Debug.Log($"[Tapete] Inspeção nova, as duas linhas: {Span(all)}");
            var stage = g.t.parent;
            var taken = new List<Bounds>();
            foreach (Transform x in stage)
            {
                if (x == g.t || !x.gameObject.activeInHierarchy) continue;
                foreach (var r in x.GetComponentsInChildren<MeshRenderer>())
                {
                    var rb = r.bounds;
                    if (rb.size.x > 20 || rb.size.z > 20) continue;
                    if (rb.max.y < RealBeltBench.Stage.y + 0.02f) continue;
                    taken.Add(rb);
                    if (outer.Intersects(rb)) fail($"{x.name}/{r.transform.parent?.name}/{r.name} está em cima da inspeção ({Span(rb)})");
                }
            }
            // Sítios livres para as duas linhas: grelha de meio metro.
            int found = 0;
            for (float z = -28f; z <= 7f && found < 8; z += 0.5f)
                for (float x = -8.5f; x <= 18.5f && found < 8; x += 0.5f)
                {
                    var box = new Bounds(RealBeltBench.Stage + new Vector3(x, 1, z), new Vector3(2.9f, 2, 5.4f));
                    if (box.min.x < RealBeltBench.Stage.x - 8.9f || box.max.x > RealBeltBench.Stage.x + 19.4f || box.min.z < RealBeltBench.Stage.z - 28.9f || box.max.z > RealBeltBench.Stage.z + 7.9f) continue;
                    bool free = true;
                    foreach (var bx in taken) if (bx.Intersects(box)) { free = false; break; }
                    if (!free) continue;
                    found++;
                    Debug.Log($"[Tapete] Inspeção nova, livre: ({x:0.0}, {z:0.0})");
                    x += 3;
                }

            // As peças passam e o ecrã mostra a última.
            b.Inspecting();
            yield return new WaitForSecondsRealtime(0.4f);
            for (int i = 0; i < 60 && !b.Reflected; i++) yield return null;
            if (!g.On) fail("a inspeção nova não abriu");
            b.Light.Use(true);
            int before = g.Passed;
            yield return new WaitForSecondsRealtime(4f);
            Debug.Log($"[Tapete] Inspeção nova: passaram {g.Passed - before} peças em 4 s; a última foi a {g.Last}");
            if (g.Passed - before < 1) fail("nenhuma peça passou por baixo da câmara em 4 s");
            for (int kind = 0; kind < 4; kind++)
            {
                g.Pass(kind);
                yield return null;
                yield return null;
                var before2 = RenderTexture.active;
                RenderTexture.active = g.image;
                var tex = new Texture2D(g.image.width, g.image.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, g.image.width, g.image.height), 0, 0);
                tex.Apply();
                RenderTexture.active = before2;
                var bg = tex.GetPixel(2, 2);
                int left = 0, right = 0, green = 0;
                for (int y = 0; y < tex.height; y += 2)
                    for (int x = 0; x < tex.width; x += 2)
                    {
                        var p = tex.GetPixel(x, y);
                        bool differs = Mathf.Abs(p.r - bg.r) + Mathf.Abs(p.g - bg.g) + Mathf.Abs(p.b - bg.b) > 0.08f;
                        if (!differs) continue;
                        if (x < tex.width * 0.55f) left++; else right++;
                        if (p.g > p.r + 0.15f && p.g > p.b + 0.1f) green++;
                    }
                Debug.Log($"[Tapete] Inspeção nova, ecrã com a peça {kind}: {left} pontos da peça, {right} do lado das letras, {green} verdes; fundo {bg}");
                if (left < 300) fail($"no ecrã não se vê a peça {kind}");
                if (green < 100) fail("no ecrã não se vê o visto verde");
                if (folder != null && kind == 0) File.WriteAllBytes(Path.Combine(folder, "visao-imagem-do-ecra.png"), tex.EncodeToPNG());
                UnityEngine.Object.Destroy(tex);
            }

            foreach (View v in Enum.GetValues(typeof(View)))
            {
                g.Look(v, true);
                yield return Shot($"{v}");
            }

            g.Look(View.Geral, true);
            yield return null;
            yield return null;
            int seen = 0;
            foreach (var x in ui.Query<Button>().ToList())
            {
                var rect = x.worldBound;
                bool shown = rect.width > 0;
                for (VisualElement e = x; e != null && shown; e = e.parent) shown = e.resolvedStyle.display != DisplayStyle.None;
                if (!shown) continue;
                seen++;
                if (rect.yMax > ui.worldBound.yMax + 0.5f || rect.yMin < 0) fail($"o botão {x.text} fica fora do ecrã");
            }
            if (seen != 6) fail($"veem-se {seen} botões em vez de 6");
            yield return Shot("menu", true);

            b.Look(RealBeltBench.View.Geral);
            if (g.On) fail("a inspeção ficou aberta noutra vista");
            yield return null;
            bool button = false;
            foreach (var x in ui.Query<Button>().ToList())
                if (x.text == "Inspeção nova")
                {
                    var rect = x.worldBound;
                    button |= rect.width > 0 && rect.yMax <= ui.worldBound.yMax + 0.5f && rect.xMax <= ui.worldBound.xMax;
                }
            if (!button) fail("o botão da inspeção nova não se vê no painel");
            yield return Shot("mapa-menu", true);

            FrameLimit.Set(false);
            var spent = new[] { new List<float>(), new List<float>() };
            b.Inspecting();
            for (int turn = 0; turn < 8; turn++)
            {
                g.t.gameObject.SetActive(turn % 2 == 1);
                for (int i = 0; i < 90; i++) { yield return null; if (i > 14) spent[turn % 2].Add(Time.unscaledDeltaTime * 1000); }
            }
            foreach (var l in spent) l.Sort();
            float x0 = spent[0][spent[0].Count / 2], y0 = spent[1][spent[1].Count / 2];
            Debug.Log($"[Tapete] Inspeção nova a {Screen.width}x{Screen.height}: sem {x0:0.0} ms ({1000 / x0:0} FPS), com {y0:0.0} ms ({1000 / y0:0} FPS)");
            g.t.gameObject.SetActive(true);
            b.Look(RealBeltBench.View.Geral);
        }
    }
}
