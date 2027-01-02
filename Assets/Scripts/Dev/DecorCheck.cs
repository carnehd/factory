using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Ensaio da decoração da zona de testes (-so-decoracao): malhas boas, nada metido nas máquinas, o painel, o teto que só
    /// se vê de baixo, e o que custa a desenhar.
    /// </summary>
    static class DecorCheck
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
            var d = b.Decor;
            var ui = Game.I.GetComponent<UIDocument>().rootVisualElement;
            b.Show(true);
            int sum = 0;
            for (int i = 0; i < DecorBench.Count; i++)
            {
                string name = DecorBench.Name(i);
                var parts = d.items[i].GetComponentsInChildren<MeshFilter>();
                if (parts.Length == 0) fail($"{name}: não tem nada");
                foreach (var f in parts)
                {
                    var r = f.GetComponent<MeshRenderer>();
                    if (!r.sharedMaterial || r.sharedMaterial.shader.name.Contains("Error")) fail($"{name}: {f.name} sem material");
                    var (v, n) = (f.sharedMesh.vertices, f.sharedMesh.normals);
                    int bad = 0;
                    for (int j = 0; j < v.Length; j++) if (float.IsNaN(v[j].x + v[j].y + v[j].z) || Mathf.Abs(n[j].magnitude - 1) > 0.01f) bad++;
                    if (bad > 0) fail($"{name}: {f.name} tem {bad} pontos estragados");
                }
                var box = Around(d.items[i]);
                if (box.min.y < b.Back.position.y - 0.02f) fail($"{name}: passa para baixo do chão {(b.Back.position.y - box.min.y) * 100:0.0} cm");
                sum += d.triangles[i];
                Debug.Log($"[Tapete] Decoração, {name}: {d.triangles[i]} triângulos, {parts.Length} partes");
            }
            Debug.Log($"[Tapete] Decoração: {sum} triângulos ao todo");

            // Nada pode ficar metido numa máquina nem numa estante, nem um no outro.
            var still = new List<Transform> { b.Entry.t, b.Rack.t, b.Booth.t, b.Mixer.t, b.Tanks.t, b.Saw.t, b.Control.t };
            still.AddRange(b.Store.racks);
            still.AddRange(b.Store.loads);
            foreach (Transform p in b.Back.parent.parent) if (p.name == "Máquinas" || p.name.Contains("Madeira")) still.Add(p);
            for (int i = 0; i < d.solid.Count; i++)
            {
                var a = Around(d.solid[i]);
                a.Expand(-0.02f);
                foreach (var s in still) if (a.Intersects(Around(s))) fail($"{d.solid[i].name} está metido em {s.name}");
                for (int j = 0; j < i; j++) if (a.Intersects(Around(d.solid[j]))) fail($"{d.solid[i].name} está metido em {d.solid[j].name}");
            }

            int roof = 1 << FloorMirror.Ceiling;
            var cam = Game.I.rig.cam;
            foreach (bool fresh in new[] { false, true })
            {
                b.Light.Use(fresh);
                yield return new WaitForSecondsRealtime(0.4f);
                for (int i = 0; i < 60 && !b.Reflected; i++) yield return null;
                for (int i = 0; i < DecorBench.Count; i++)
                {
                    b.Item(i);
                    for (int j = 0; j < 5; j++) yield return null;
                    if ((cam.cullingMask & roof) != 0 != (i == 2)) fail($"{DecorBench.Name(i)}: o teto {(i == 2 ? "não se vê" : "ficou à vista")}");
                    if (folder == null) continue;
                    ui.style.display = DisplayStyle.None;
                    yield return null;
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"deco-{(fresh ? "nova" : "atual")}-{i + 1}.png"));
                    yield return new WaitForSeconds(0.2f);
                    ui.style.display = DisplayStyle.Flex;
                }
            }

            // Painel: tem de caber, e fechar devolve o das tintas.
            d.Show(true);
            b.Item(0);
            for (int i = 0; i < 5; i++) yield return null;
            int seen = 0;
            foreach (var x in ui.Query<Button>().ToList())
            {
                var r = x.worldBound;
                if (x.resolvedStyle.display == DisplayStyle.None || r.width <= 0) continue;
                seen++;
                if (r.yMax > ui.worldBound.yMax + 0.5f || r.yMin < 0) fail($"o botão {x.text} fica fora do ecrã");
            }
            if (seen < DecorBench.Count) fail("não se veem os botões da decoração");
            if (folder != null) { ScreenCapture.CaptureScreenshot(Path.Combine(folder, "deco-menu.png")); yield return new WaitForSeconds(0.25f); }
            b.Item(2);
            b.Look(RealBeltBench.View.Geral);
            yield return null;
            if ((cam.cullingMask & roof) != 0) fail("depois de ver as calhas o teto tapa as outras vistas");
            if (d.Open) fail("o painel da decoração fica aberto noutra vista");
            if (folder != null) { for (int i = 0; i < 4; i++) yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(folder, "deco-geral.png")); yield return new WaitForSeconds(0.25f); }

            FrameLimit.Set(false);
            void Place(int which) { if (which == 0) b.Look(RealBeltBench.View.Entrada); else if (which == 1) b.Look(RealBeltBench.View.Geral); else b.Item(which == 2 ? 1 : 3); }
            for (int which = 0; which < 4; which++)
            {
                Place(which);
                var spent = new[] { new List<float>(), new List<float>() };
                for (int turn = 0; turn < 8; turn++)
                {
                    d.Hide(turn % 2 == 0);
                    for (int i = 0; i < 90; i++) { yield return null; if (i > 14) spent[turn % 2].Add(Time.unscaledDeltaTime * 1000); }
                }
                foreach (var s in spent) s.Sort();
                float x = spent[0][spent[0].Count / 2], y = spent[1][spent[1].Count / 2];
                Debug.Log($"[Tapete] Decoração, {new[] { "Entrada", "Geral", "Quadro", "Proteções" }[which]} a {Screen.width}x{Screen.height}: sem {x:0.0} ms ({1000 / x:0} FPS), com {y:0.0} ms ({1000 / y:0} FPS)");
            }
            d.Show(false);
        }
    }
}
