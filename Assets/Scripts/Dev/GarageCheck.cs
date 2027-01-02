using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using View = Factory.GarageBench.View;

namespace Factory
{
    /// <summary>
    /// Ensaio da garagem (-so-garagem): malhas boas; tudo dentro das paredes e nada metido noutra coisa, nem na garagem nem
    /// no pavilhão; entra-se a pé pelo portão e as paredes param quem anda; as vistas, o painel, o peso e o custo.
    /// </summary>
    static class GarageCheck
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
            var g = b.Garage;
            var ui = Game.I.GetComponent<UIDocument>().rootVisualElement;
            b.Show(true);

            IEnumerator Shot(string name, bool menu = false)
            {
                if (folder == null) yield break;
                if (!menu) ui.style.display = DisplayStyle.None;
                yield return null;
                yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"gar-{name}.png"));
                yield return new WaitForSeconds(0.2f);
                ui.style.display = DisplayStyle.Flex;
            }

            foreach (var f in g.t.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = f.GetComponent<MeshRenderer>();
                if (!mr || !f.sharedMesh) continue;
                string name = $"{f.transform.parent.name}/{f.name}";
                if (!mr.sharedMaterial || mr.sharedMaterial.shader.name.Contains("Error")) fail($"{name} sem material");
                var (v, n) = (f.sharedMesh.vertices, f.sharedMesh.normals);
                int bad = 0;
                for (int j = 0; j < v.Length; j++) if (float.IsNaN(v[j].x + v[j].y + v[j].z) || (n.Length > 0 && Mathf.Abs(n[j].magnitude - 1) > 0.01f)) bad++;
                if (bad > 0) fail($"{name} tem {bad} pontos estragados");
                if (!f.sharedMesh.isReadable) fail($"{name} não se lê, e quem anda a pé atravessa-o");
            }
            Debug.Log($"[Tapete] Garagem: {g.Triangles} triângulos ao todo");
            foreach (var kv in g.things) Debug.Log($"[Tapete] Garagem, {kv.Key}: {Span(Around(kv.Value))}");

            // Tudo dentro das paredes, assente no chão ou na bancada, e sem se meter nas outras coisas da garagem.
            var room = Around(g.things["Garagem"]);
            var inside = new Bounds(room.center, room.size - new Vector3(0.28f, 0, 0.28f));
            foreach (var kv in g.things)
            {
                if (kv.Key == "Garagem" || kv.Key.StartsWith("Teto") || kv.Key == "Jardim") continue;
                var box = Around(kv.Value);
                if (box.min.y < RealBeltBench.Stage.y - 0.01f) fail($"{kv.Key} passa para baixo do chão ({Span(box)})");
                if (box.min.x < inside.min.x || box.max.x > inside.max.x || box.min.z < inside.min.z || box.max.z > inside.max.z) fail($"{kv.Key} sai das paredes ({Span(box)})");
            }
            foreach (var o in g.solid)
            {
                if (o.name == "Garagem") continue;
                foreach (var x in g.solid)
                    if (x != o && x.name != "Garagem" && string.CompareOrdinal(o.name, x.name) < 0 && Around(o).Intersects(Around(x))) fail($"{o.name} está metido em {x.name}");
            }

            // Nada metido noutra coisa do pavilhão.
            var still = new List<Transform> { b.Entry.t, b.Rack.t, b.Booth.t, b.Mixer.t, b.Tanks.t, b.Saw.t, b.Control.t, b.Exits[0].t, b.Exits[1].t, b.Exits[2].t };
            still.AddRange(b.Store.racks);
            still.AddRange(b.Store.loads);
            still.AddRange(b.Service.arm.solid);
            still.AddRange(b.Decor.solid);
            still.AddRange(b.Drills.solid);
            still.AddRange(b.Reach.solid);
            still.AddRange(b.Cross.solid);
            var outer = new Bounds(room.center, room.size + new Vector3(0.6f, 0, 0.6f));
            outer.Encapsulate(room.center - g.t.forward * (room.extents.z + 1.6f));
            foreach (var x in still)
                if (x && x.gameObject.activeInHierarchy && outer.Intersects(Around(x))) fail($"a garagem (com o portão livre à frente) está metida em {x.name} ({Span(Around(x))})");
            var stage = g.t.parent;
            foreach (Transform c in stage)
            {
                if (c == g.t || !c.gameObject.activeInHierarchy) continue;
                var bx = Around(c);
                if (bx.size.x > 40 || bx.size.z > 40 || bx.size == Vector3.zero) continue;
                if (outer.Intersects(bx)) Debug.Log($"[Tapete] Garagem, ao lado: {c.name} {Span(bx)}");
                Debug.Log($"[Tapete] Garagem, planta: {c.name} {Span(bx)}");
            }
            // Sítios livres para a garagem com o jardim e o portão: grelha de meio metro, quatro rodas.
            var taken = new List<Bounds>();
            foreach (Transform c in stage)
            {
                if (c == g.t || !c.gameObject.activeInHierarchy) continue;
                var bx = Around(c);
                if (bx.size.x > 40 || bx.size.z > 40 || bx.size == Vector3.zero) continue;
                taken.Add(bx);
            }
            foreach (float yaw in new float[] { 0, 90, 180, 270 })
            {
                int found = 0;
                var q = Quaternion.Euler(0, yaw, 0);
                Vector3 a = q * new Vector3(-3.95f, 0, -RealGarage.HalfD - 2.4f), c2 = q * new Vector3(3.95f, 0, RealGarage.HalfD + 0.3f);
                Vector3 lo = Vector3.Min(a, c2), hi = Vector3.Max(a, c2);
                for (float z = -28.5f; z <= 7.5f && found < 4; z += 0.5f)
                    for (float x = -8.5f; x <= 19f && found < 4; x += 0.5f)
                    {
                        Vector3 p = RealBeltBench.Stage + new Vector3(x, 0, z);
                        var box = new Bounds((p + lo + p + hi) / 2 + Vector3.up, hi - lo + Vector3.up * 2);
                        if (box.min.x < RealBeltBench.Stage.x - 8.9f || box.max.x > RealBeltBench.Stage.x + 19.4f || box.min.z < RealBeltBench.Stage.z - 28.9f || box.max.z > RealBeltBench.Stage.z + 7.9f) continue;
                        bool free = true;
                        foreach (var bx in taken) if (bx.Intersects(box)) { free = false; break; }
                        if (!free) continue;
                        found++;
                        Debug.Log($"[Tapete] Garagem, livre: ({x:0.0}, {z:0.0}) a {yaw:0} graus");
                        x += 4;
                    }
            }

            b.Garaging();
            yield return new WaitForSecondsRealtime(0.4f);
            for (int i = 0; i < 60 && !b.Reflected; i++) yield return null;
            if (!g.On) fail("a garagem não abriu");
            b.Light.Use(true);
            yield return new WaitForSecondsRealtime(0.3f);
            foreach (View v in Enum.GetValues(typeof(View)))
            {
                g.Look(v, true);
                yield return Shot($"{v}");
            }
            g.Peek(g.t.position + Vector3.up, 9, 200, 60);
            yield return Shot("cima");
            g.Peek(g.t.position, 22, 0, 85);
            yield return Shot("planta");

            g.Look(View.Geral, true);
            yield return null;
            yield return null;
            var walk = b.Walk;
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
            if (seen != 8) fail($"veem-se {seen} botões em vez de 8");
            yield return Shot("menu", true);

            // Entrar a pé, pelo botão.
            Button go = null;
            foreach (var x in ui.Query<Button>().ToList()) if (x.text == "Entrar a pé" && x.resolvedStyle.display != DisplayStyle.None) go = x;
            if (go == null) fail("não há botão para entrar a pé");
            else
            {
                using (var e = NavigationSubmitEvent.GetPooled()) { e.target = go; go.SendEvent(e); }
                for (int i = 0; i < 40; i++) yield return null;
                if (!walk.On) fail("o botão não pôs a andar a pé");
                if (g.On) fail("a garagem ficou aberta ao andar a pé");
                var at = Quaternion.Inverse(g.t.localRotation) * (walk.At - g.t.localPosition);
                if (Mathf.Abs(at.x) > RealGarage.HalfW || Mathf.Abs(at.z) > RealGarage.HalfD) fail($"a pé, começa fora da garagem ({at.x:0.0}, {at.z:0.0})");
                for (int i = 0; i < 20; i++) yield return null;
                yield return Shot("a-pe");
                // A pé: entra-se pelo portão e as paredes param.
                Vector3 L(float x, float z) => g.t.localPosition + g.t.localRotation * new Vector3(x, 0, z);
                for (float z = -RealGarage.HalfD - 1.5f; z < -0.5f; z += 0.1f)
                    if (walk.Blocked(L(0, z))) { fail($"a pé, não se passa pelo portão ({z:0.0} m)"); break; }
                if (!walk.Blocked(L(-2.6f, -RealGarage.HalfD - 0.07f))) fail("a pé, atravessa-se a parede da frente");
                if (!walk.Blocked(L(RealGarage.HalfW + 0.07f, 0))) fail("a pé, atravessa-se a parede do lado");
                if (!walk.Blocked(L(-0.6f, RealGarage.HalfD - 0.37f))) fail("a pé, atravessa-se a bancada");
                if (walk.Blocked(g.Inside)) fail("o sítio de entrar a pé está ocupado");
            }
            b.Look(RealBeltBench.View.Geral);
            if (g.On || walk.On) fail("a garagem ou o andar a pé ficaram abertos noutra vista");

            FrameLimit.Set(false);
            var spent = new[] { new List<float>(), new List<float>() };
            b.Garaging();
            for (int turn = 0; turn < 8; turn++)
            {
                g.t.gameObject.SetActive(turn % 2 == 1);
                for (int i = 0; i < 90; i++) { yield return null; if (i > 14) spent[turn % 2].Add(Time.unscaledDeltaTime * 1000); }
            }
            foreach (var l in spent) l.Sort();
            float x0 = spent[0][spent[0].Count / 2], y0 = spent[1][spent[1].Count / 2];
            Debug.Log($"[Tapete] Garagem a {Screen.width}x{Screen.height}: sem {x0:0.0} ms ({1000 / x0:0} FPS), com {y0:0.0} ms ({1000 / y0:0} FPS)");
            g.t.gameObject.SetActive(true);
            b.Look(RealBeltBench.View.Geral);
        }
    }
}
