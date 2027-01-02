using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using View = Factory.CrossBench.View;

namespace Factory
{
    /// <summary>
    /// Ensaio dos cruzamentos de tapetes (-so-cruzar): malhas boas; dez minutos de trabalho sem duas peças de linhas
    /// diferentes no cruzamento ao mesmo tempo; na ponte a B passa por cima da A com folga e nenhuma para; quantas peças por
    /// minuto passa cada linha; nada metido noutra coisa do pavilhão; painel, peso e custo.
    /// </summary>
    static class CrossCheck
    {
        static Bounds Around(Transform t)
        {
            var b = new Bounds();
            bool any = false;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(false)) { if (any) b.Encapsulate(r.bounds); else b = r.bounds; any = true; }
            return b;
        }

        public static IEnumerator Run(RealBeltBench b, string folder, Action<string> fail)
        {
            var c = b.Cross;
            var ui = Game.I.GetComponent<UIDocument>().rootVisualElement;
            b.Show(true);

            IEnumerator Shot(string name, bool menu = false)
            {
                if (folder == null) yield break;
                if (!menu) ui.style.display = DisplayStyle.None;
                yield return null;
                yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"cruz-{name}.png"));
                yield return new WaitForSeconds(0.2f);
                ui.style.display = DisplayStyle.Flex;
            }

            foreach (var f in c.t.GetComponentsInChildren<MeshFilter>(true))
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
            Debug.Log($"[Tapete] Cruzar: {c.Triangles} triângulos ao todo");

            // Dez minutos de trabalho, de 1/30 em 1/30 de segundo.
            c.Reset();
            for (int i = 0; i < 30 * 600; i++) c.Run(1 / 30f);
            if (c.Clashes > 0) fail($"houve {c.Clashes} momentos com peças das duas linhas no cruzamento");
            if (c.LowestOver < 0.5f) fail($"na ponte, uma peça da B passou só {c.LowestOver * 100:0} cm por cima das da A");
            foreach (View v in Enum.GetValues(typeof(View)))
            {
                float a = c.Rate(v, 0), bb = c.Rate(v, 1);
                Debug.Log($"[Tapete] Cruzar, {v}: A {a:0.0} e B {bb:0.0} peças por minuto ({CrossBench.Size(v)})");
                if (a < 5 || bb < 5) fail($"{v}: uma das linhas quase não passa (A {a:0.0}, B {bb:0.0})");
            }
            if (c.Rate(View.Ponte, 0) < 22 || c.Rate(View.Ponte, 1) < 22) fail("na ponte as linhas deviam andar sem parar");

            // Nada metido noutra coisa do pavilhão.
            var still = new List<Transform> { b.Entry.t, b.Rack.t, b.Booth.t, b.Mixer.t, b.Tanks.t, b.Saw.t, b.Control.t, b.Exits[0].t, b.Exits[1].t, b.Exits[2].t };
            still.AddRange(b.Store.racks);
            still.AddRange(b.Store.loads);
            still.AddRange(b.Service.arm.solid);
            still.AddRange(b.Decor.solid);
            still.AddRange(b.Drills.solid);
            still.AddRange(b.Reach.solid);
            foreach (var o in c.solid)
            {
                var box = Around(o);
                if (box.min.y < RealBeltBench.Stage.y - 0.005f) fail($"{o.name} passa para baixo do chão");
                foreach (var x in still)
                    if (x && x.gameObject.activeInHierarchy && box.Intersects(Around(x)))
                    {
                        var bx = Around(x);
                        fail($"{o.name} está metido em {x.name} ({bx.min.x - RealBeltBench.Stage.x:0.0}..{bx.max.x - RealBeltBench.Stage.x:0.0}, {bx.min.z - RealBeltBench.Stage.z:0.0}..{bx.max.z - RealBeltBench.Stage.z:0.0})");
                    }
                foreach (var x in c.solid)
                    if (x != o && box.Intersects(Around(x))) fail($"{o.name} está metido em {x.name}");
            }

            b.Crossing();
            yield return new WaitForSecondsRealtime(0.4f);
            for (int i = 0; i < 60 && !b.Reflected; i++) yield return null;
            if (!c.On) fail("os cruzamentos não abriram");
            b.Light.Use(true);
            c.Reset();
            for (int i = 0; i < 30 * 40; i++) c.Run(1 / 30f);
            foreach (View v in Enum.GetValues(typeof(View)))
            {
                c.Look(v, true);
                yield return Shot($"{v}");
                c.Run(1.3f);
                yield return Shot($"{v}-depois");
                c.Peek(c.Center(v) + Vector3.up * 0.6f, 2.6f, 200, 30);
                yield return Shot($"{v}-perto");
            }
            c.Peek(c.Center(View.Ponte) + new Vector3(0, 1.0f, 0), 5.5f, 270, 8);
            yield return Shot("ponte-lado");

            c.Look(View.Ponte, true);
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
            if (seen != 4) fail($"veem-se {seen} botões em vez de 4");
            yield return Shot("menu", true);
            b.Look(RealBeltBench.View.Geral);
            if (c.On) fail("os cruzamentos ficaram abertos noutra vista");

            FrameLimit.Set(false);
            var spent = new[] { new List<float>(), new List<float>() };
            b.Crossing();
            for (int turn = 0; turn < 8; turn++)
            {
                c.t.gameObject.SetActive(turn % 2 == 1);
                for (int i = 0; i < 90; i++) { yield return null; if (i > 14) spent[turn % 2].Add(Time.unscaledDeltaTime * 1000); }
            }
            foreach (var l in spent) l.Sort();
            float x0 = spent[0][spent[0].Count / 2], y0 = spent[1][spent[1].Count / 2];
            Debug.Log($"[Tapete] Cruzar a {Screen.width}x{Screen.height}: sem {x0:0.0} ms ({1000 / x0:0} FPS), com {y0:0.0} ms ({1000 / y0:0} FPS)");
            c.t.gameObject.SetActive(true);
            b.Look(RealBeltBench.View.Geral);
        }
    }
}
