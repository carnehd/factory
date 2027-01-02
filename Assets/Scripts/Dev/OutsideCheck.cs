using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Ensaio do lado de fora (-so-fora): malhas boas; de perto o edifício está aberto e de longe fechado; a roda leva para lá
    /// do costume e volta; nada do pavilhão sai pelas paredes de fora; fotografias de longe e o custo.
    /// </summary>
    static class OutsideCheck
    {
        static Bounds Around(Transform t)
        {
            var b = new Bounds();
            bool any = false;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) { if (any) b.Encapsulate(r.bounds); else b = r.bounds; any = true; }
            return b;
        }

        public static IEnumerator Run(RealBeltBench b, string folder, Action<string> fail)
        {
            var o = b.Outside;
            var rig = Game.I.rig;
            var ui = Game.I.GetComponent<UIDocument>().rootVisualElement;
            b.Show(true);

            IEnumerator Shot(string name)
            {
                if (folder == null) yield break;
                ui.style.display = DisplayStyle.None;
                for (int i = 0; i < 4; i++) yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"fora-{name}.png"));
                yield return new WaitForSeconds(0.2f);
                ui.style.display = DisplayStyle.Flex;
            }

            foreach (var f in o.t.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = f.GetComponent<MeshRenderer>();
                if (!mr || !f.sharedMesh) continue;
                string name = $"{f.transform.parent.name}/{f.name}";
                if (!mr.sharedMaterial || mr.sharedMaterial.shader.name.Contains("Error")) fail($"{name} sem material");
                var (v, n) = (f.sharedMesh.vertices, f.sharedMesh.normals);
                int bad = 0;
                for (int j = 0; j < v.Length; j++) if (float.IsNaN(v[j].x + v[j].y + v[j].z) || (n.Length > 0 && Mathf.Abs(n[j].magnitude - 1) > 0.01f)) bad++;
                if (bad > 0) fail($"{name} tem {bad} pontos estragados");
            }
            Debug.Log($"[Tapete] Fora: {o.Triangles} triângulos ao todo");

            // Nada do pavilhão sai pelas paredes de fora.
            var shell = Around(o.shell);
            var inner = new Bounds(shell.center, shell.size - new Vector3(2 * (HallOutside.Out - HallOutside.In) + 0.2f, 0, 2 * (HallOutside.Out - HallOutside.In) + 0.2f));
            inner.extents = new Vector3(inner.extents.x, 100, inner.extents.z);
            foreach (Transform c in o.t.parent)
            {
                if (c == o.t || !c.gameObject.activeInHierarchy) continue;
                foreach (Transform x in c)
                {
                    if (!x.gameObject.activeInHierarchy) continue;
                    var bx = Around(x);
                    if (bx.size == Vector3.zero) continue;
                    bool outx = bx.min.x < inner.min.x || bx.max.x > inner.max.x || bx.min.z < inner.min.z || bx.max.z > inner.max.z;
                    if (outx) Debug.Log($"[Tapete] Fora, sai do pavilhão: {c.name}/{x.name} x {bx.min.x - RealBeltBench.Stage.x:0.0}..{bx.max.x - RealBeltBench.Stage.x:0.0}, z {bx.min.z - RealBeltBench.Stage.z:0.0}..{bx.max.z - RealBeltBench.Stage.z:0.0}");
                }
            }

            // De perto, aberto; de longe, fechado; e a roda leva para lá dos 34 m.
            b.Look(RealBeltBench.View.Geral);
            for (int i = 0; i < 10; i++) yield return null;
            if (o.shell.gameObject.activeSelf) fail("o edifício está fechado com a câmara perto");
            var pivot = RealBeltBench.Stage + new Vector3(5.25f, 0.45f, -10.5f);
            rig.ShowFrom(pivot, 34, 25, 32);
            HallOutside.Away(rig, 60);
            for (int i = 0; i < 10; i++) yield return null;
            if (Mathf.Abs(rig.Seen.dist - 60) > 0.5f) fail($"a câmara não ficou a 60 m (ficou a {rig.Seen.dist:0.0})");
            if (!o.shell.gameObject.activeSelf) fail("de longe o edifício não fecha");

            b.Light.Use(true);
            foreach (var (name, yaw, pitch, dist) in new[] { ("frente", 20f, 22f, 62f), ("canto", 45f, 30f, 75f), ("lado", 100f, 18f, 60f), ("cima", 30f, 60f, 95f), ("fundo", 215f, 25f, 70f) })
            {
                rig.ShowFrom(pivot, dist, yaw, pitch);
                yield return Shot(name);
            }
            rig.ShowFrom(RealBeltBench.Stage + new Vector3(-4, 1.5f, -29.5f - 4), 14, 15, 12);
            yield return Shot("entrada");
            rig.ShowFrom(RealBeltBench.Stage + new Vector3(-17, 0.5f, -12), 16, 70, 25);
            yield return Shot("estacionamento");
            rig.ShowFrom(pivot, 30, 25, 40);
            for (int i = 0; i < 6; i++) yield return null;
            if (o.shell.gameObject.activeSelf) fail("a 30 m o edifício devia estar aberto");
            yield return Shot("perto-aberto");

            FrameLimit.Set(false);
            var spent = new[] { new List<float>(), new List<float>() };
            rig.ShowFrom(pivot, 70, 30, 30);
            for (int turn = 0; turn < 8; turn++)
            {
                o.t.gameObject.SetActive(turn % 2 == 1);
                for (int i = 0; i < 90; i++) { yield return null; if (i > 14) spent[turn % 2].Add(Time.unscaledDeltaTime * 1000); }
            }
            foreach (var l in spent) l.Sort();
            float x0 = spent[0][spent[0].Count / 2], y0 = spent[1][spent[1].Count / 2];
            Debug.Log($"[Tapete] Fora a {Screen.width}x{Screen.height}, de longe: sem {x0:0.0} ms ({1000 / x0:0} FPS), com {y0:0.0} ms ({1000 / y0:0} FPS)");
            o.t.gameObject.SetActive(true);
            b.Look(RealBeltBench.View.Geral);
        }
    }
}
