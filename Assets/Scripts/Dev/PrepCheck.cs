using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using View = Factory.PrepBench.View;

namespace Factory
{
    /// <summary>
    /// Ensaio do anexo de pré-processamento (-so-prep): malhas boas; cada máquina dentro das paredes, no chão e sem se
    /// meter noutra (a mesa de rolos entra na serra de propósito); nada do pavilhão ou de fora dentro do anexo; as vistas,
    /// o telhado de longe, o painel, o peso e o custo.
    /// </summary>
    static class PrepCheck
    {
        static Bounds Around(Transform t)
        {
            var b = new Bounds();
            bool any = false;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) { if (any) b.Encapsulate(r.bounds); else b = r.bounds; any = true; }
            return b;
        }

        static string Span(Bounds b) => $"x {b.min.x - RealBeltBench.Stage.x:0.00}..{b.max.x - RealBeltBench.Stage.x:0.00}, z {b.min.z - RealBeltBench.Stage.z:0.00}..{b.max.z - RealBeltBench.Stage.z:0.00}, y {b.min.y - RealBeltBench.Stage.y:0.00}..{b.max.y - RealBeltBench.Stage.y:0.00}";

        public static IEnumerator Run(RealBeltBench b, string folder, Action<string> fail)
        {
            var g = b.Prep;
            var ui = Game.I.GetComponent<UIDocument>().rootVisualElement;
            b.Show(true);

            IEnumerator Shot(string name, bool menu = false)
            {
                if (folder == null) yield break;
                if (!menu) ui.style.display = DisplayStyle.None;
                yield return null;
                yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"prep-{name}.png"));
                yield return new WaitForSeconds(0.2f);
                ui.style.display = DisplayStyle.Flex;
            }

            int meshes = 0;
            foreach (var f in g.t.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = f.GetComponent<MeshRenderer>();
                if (!mr || !f.sharedMesh) continue;
                meshes++;
                string name = $"{f.transform.parent.name}/{f.name}";
                if (!mr.sharedMaterial || mr.sharedMaterial.shader.name.Contains("Error")) fail($"{name} sem material");
                if (!f.sharedMesh.isReadable) continue;
                var (v, n) = (f.sharedMesh.vertices, f.sharedMesh.normals);
                int bad = 0;
                for (int j = 0; j < v.Length; j++) if (float.IsNaN(v[j].x + v[j].y + v[j].z) || (n.Length > 0 && Mathf.Abs(n[j].magnitude - 1) > 0.01f)) bad++;
                if (bad > 0) fail($"{name} tem {bad} pontos estragados");
            }
            foreach (var r in g.roof.GetComponentsInChildren<MeshRenderer>(true)) if (!r.sharedMaterial) fail($"telhado/{r.name} sem material");
            Debug.Log($"[Tapete] Pré-processamento: {g.Triangles} triângulos ao todo, {meshes} malhas");
            foreach (var kv in g.things) Debug.Log($"[Tapete] Pré-processamento, {kv.Key}: {Span(Around(kv.Value))}");

            // Cada máquina dentro das paredes, no chão, e sem se meter nas outras.
            Vector3 c = g.t.position;
            var inside = new Bounds(c + Vector3.up * 3, new Vector3(RealPrep.HalfW * 2, 6, RealPrep.HalfD * 2));
            foreach (var kv in g.things)
            {
                if (kv.Key == "Anexo") continue;
                var box = Around(kv.Value);
                if (box.min.y < c.y - 0.01f) fail($"{kv.Key} passa para baixo do chão ({Span(box)})");
                if (box.min.x < inside.min.x - 0.01f || box.max.x > inside.max.x + 0.01f || box.min.z < inside.min.z - 0.01f || box.max.z > inside.max.z + 0.01f)
                    fail($"{kv.Key} sai das paredes ({Span(box)})");
                if (box.max.y > c.y + RealPrep.High - 0.25f) fail($"{kv.Key} bate no telhado ({Span(box)})");
            }
            var joined = new HashSet<string> { "Mesa de rolos|Serra de barras", "Serra de barras|Mesa de rolos" };
            foreach (var o in g.solid)
                foreach (var x in g.solid)
                {
                    if (x == o || string.CompareOrdinal(o.name, x.name) >= 0 || joined.Contains(o.name + "|" + x.name)) continue;
                    var (p, q) = (Around(o), Around(x));
                    if (p.Intersects(q)) fail($"{o.name} está metido em {x.name}");
                    else
                    {
                        float gap = Mathf.Max(Mathf.Max(p.min.x - q.max.x, q.min.x - p.max.x), Mathf.Max(p.min.z - q.max.z, q.min.z - p.max.z));
                        if (gap < 0.5f) Debug.Log($"[Tapete] Pré-processamento: {o.name} a {gap:0.00} m de {x.name}");
                    }
                }
            // Os pilares da ponte rolante não podem tocar nas máquinas.
            for (float z = -17f; z <= 17.01f; z += 34f / 5)
                foreach (int s in new[] { -1, 1 })
                {
                    var col = new Bounds(g.t.TransformPoint(new Vector3(s * 5.85f, 2.55f, z)), new Vector3(0.24f, 5.1f, 0.24f));
                    foreach (var o in g.solid) if (col.Intersects(Around(o))) fail($"o pilar da ponte em ({s * 5.85f:0.0}, {z:0.0}) está metido em {o.name}");
                }

            // Nada do pavilhão nem de fora dentro do anexo.
            var outer = new Bounds(c + Vector3.up * 3, new Vector3((RealPrep.HalfW + RealPrep.Skin) * 2, 6, (RealPrep.HalfD + RealPrep.Skin) * 2));
            foreach (Transform t in g.t.parent)
            {
                if (t == g.t || !t.gameObject.activeInHierarchy) continue;
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>())
                {
                    var rb = r.bounds;
                    if (rb.size.x > 40 || rb.size.z > 40) continue;
                    if (outer.Intersects(rb)) fail($"{t.name}/{r.transform.parent?.name}/{r.name} está dentro do anexo ({Span(rb)})");
                }
            }

            b.Preparing();
            yield return new WaitForSecondsRealtime(0.4f);
            for (int i = 0; i < 60 && !b.Reflected; i++) yield return null;
            if (!g.On) fail("o anexo não abriu");
            b.Light.Use(true);
            yield return new WaitForSecondsRealtime(0.3f);
            foreach (View v in Enum.GetValues(typeof(View)))
            {
                g.Look(v, true);
                var eye = g.t.InverseTransformPoint(Game.I.rig.cam.transform.position);
                if (v != View.Geral && (Mathf.Abs(eye.x) > RealPrep.HalfW - 0.2f || Mathf.Abs(eye.z) > RealPrep.HalfD - 0.2f || eye.y > RealPrep.High - 0.1f))
                    fail($"a vista {v} fica fora do anexo ({eye.x:0.0}, {eye.y:0.0}, {eye.z:0.0})");
                yield return Shot($"{v}");
            }
            g.Peek(g.t.position, 48, 0, 85);
            yield return Shot("planta");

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
            if (seen != 11) fail($"veem-se {seen} botões em vez de 11");
            yield return Shot("menu", true);

            // De longe, no mapa: o telhado aparece com o resto do edifício.
            b.Look(RealBeltBench.View.Geral);
            if (g.On) fail("o anexo ficou aberto noutra vista");
            yield return null;
            foreach (var x in ui.Query<Button>().ToList())
                if (x.text == "Pré-processamento")
                {
                    var rect = x.worldBound;
                    if (rect.width <= 0 || rect.yMax > ui.worldBound.yMax + 0.5f || rect.xMax > ui.worldBound.xMax) fail("o botão do pré-processamento não se vê no painel");
                }
            yield return Shot("mapa-menu", true);
            HallOutside.Away(Game.I.rig, 75);
            for (int i = 0; i < 6; i++) yield return null;
            if (!g.roof.gameObject.activeInHierarchy) fail("de longe, o anexo não tem telhado");
            yield return Shot("longe");
            b.Look(RealBeltBench.View.Geral);
            for (int i = 0; i < 6; i++) yield return null;
            if (g.roof.gameObject.activeInHierarchy) fail("de perto, o telhado do anexo continua lá");

            FrameLimit.Set(false);
            var spent = new[] { new List<float>(), new List<float>() };
            b.Preparing();
            for (int turn = 0; turn < 8; turn++)
            {
                g.t.gameObject.SetActive(turn % 2 == 1);
                for (int i = 0; i < 90; i++) { yield return null; if (i > 14) spent[turn % 2].Add(Time.unscaledDeltaTime * 1000); }
            }
            foreach (var l in spent) l.Sort();
            float x0 = spent[0][spent[0].Count / 2], y0 = spent[1][spent[1].Count / 2];
            Debug.Log($"[Tapete] Pré-processamento a {Screen.width}x{Screen.height}: sem {x0:0.0} ms ({1000 / x0:0} FPS), com {y0:0.0} ms ({1000 / y0:0} FPS)");
            g.t.gameObject.SetActive(true);
            b.Look(RealBeltBench.View.Geral);
        }
    }
}
