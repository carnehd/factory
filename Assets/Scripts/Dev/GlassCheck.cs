using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using View = Factory.GlassBench.View;

namespace Factory
{
    /// <summary>
    /// Ensaio do braço com as pontas para vidro (-so-vidro): malhas boas; cada máquina em 2 × 1 células; nada da zona de
    /// testes em cima; o jato corta os três cortes sem tocar no vidro; a broca fura o vidro todo em todos os diâmetros; os
    /// braços chegam sempre sem esticar; as vistas, o painel e o custo.
    /// </summary>
    static class GlassCheck
    {
        static Bounds Around(Transform t)
        {
            var b = new Bounds();
            bool any = false;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (r is not MeshRenderer) continue;
                if (any) b.Encapsulate(r.bounds); else b = r.bounds;
                any = true;
            }
            return b;
        }

        static string Span(Bounds b) => $"x {b.min.x - RealBeltBench.Stage.x:0.000}..{b.max.x - RealBeltBench.Stage.x:0.000}, z {b.min.z - RealBeltBench.Stage.z:0.000}..{b.max.z - RealBeltBench.Stage.z:0.000}, y {b.min.y - RealBeltBench.Stage.y:0.000}..{b.max.y - RealBeltBench.Stage.y:0.000}";

        public static IEnumerator Run(RealBeltBench b, string folder, Action<string> fail)
        {
            var g = b.Glass;
            var ui = Game.I.GetComponent<UIDocument>().rootVisualElement;
            b.Show(true);

            IEnumerator Shot(string name, bool menu = false)
            {
                if (folder == null) yield break;
                if (!menu) ui.style.display = DisplayStyle.None;
                yield return null;
                yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"vidro-{name}.png"));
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
            Debug.Log($"[Tapete] Vidro: {g.Triangles} triângulos, {meshes} malhas");

            // Cada máquina em 3 × 3 células: o que está parado (mesa, bomba, tapetes, pés dos robôs), de -1,5 a 1,5 em x e em z.
            foreach (var (cell, name) in new[] { (g.jet, "jato"), (g.core, "broca") })
            {
                var parts = new List<Transform>();
                foreach (Transform c in cell) if (c.name.StartsWith("Tanque") || c.name.StartsWith("Bomba") || c.name.StartsWith("Depósito") || c.name == "Tapete realista") parts.Add(c);
                foreach (var arm in new[] { g.jetArm, g.jetSuck, g.coreArm, g.coreSuck }) if (arm.t.parent == cell) parts.Add(arm.body.Find("Pedestal"));
                if (parts.Count < 5) fail($"faltam peças da máquina do {name}: só {parts.Count}");
                foreach (var p in parts)
                {
                    if (!p) { fail($"falta uma peça da máquina do {name}"); continue; }
                    var box = Around(p);
                    Vector3 lo = cell.InverseTransformPoint(box.min), hi = cell.InverseTransformPoint(box.max);
                    Debug.Log($"[Tapete] Vidro, {name}, {p.parent.name}/{p.name}: x {lo.x:0.000}..{hi.x:0.000}, z {lo.z:0.000}..{hi.z:0.000}, y {lo.y:0.000}..{hi.y:0.000}");
                    // Os tapetes passam um pouco da borda: é o tambor da ponta, que encaixa no tapete seguinte.
                    float edge = p.name == "Tapete realista" ? 1.535f : 1.505f;
                    if (lo.x < -edge || hi.x > edge || lo.z < -edge || hi.z > edge) fail($"a máquina do {name} sai das 3 × 3 células ({p.name})");
                    if (lo.y < -0.002f) fail($"{p.name} do {name} passa para baixo do chão");
                }
            }

            // Nada da zona de testes em cima das duas máquinas; e onde mais cabem.
            var all = new Bounds(g.t.TransformPoint(new Vector3(0, 1, 0)), new Vector3(6.5f, 2, 3.1f));
            var taken = new List<Bounds>();
            foreach (Transform x in g.t.parent)
            {
                if (x == g.t || !x.gameObject.activeInHierarchy) continue;
                foreach (var r in x.GetComponentsInChildren<MeshRenderer>())
                {
                    var rb = r.bounds;
                    if (rb.size.x > 20 || rb.size.z > 20 || rb.max.y < RealBeltBench.Stage.y + 0.02f) continue;
                    taken.Add(rb);
                    if (all.Intersects(rb)) fail($"{x.name}/{r.transform.parent?.name}/{r.name} está em cima do vidro ({Span(rb)})");
                }
            }
            int found = 0;
            for (float z = -28f; z <= 7f && found < 10; z += 0.5f)
                for (float x = -8f; x <= 18.5f && found < 10; x += 0.5f)
                {
                    var box = new Bounds(RealBeltBench.Stage + new Vector3(x, 1, z), new Vector3(6.9f, 2, 3.5f));
                    if (box.min.x < RealBeltBench.Stage.x - 8.9f || box.max.x > RealBeltBench.Stage.x + 19.4f || box.min.z < RealBeltBench.Stage.z - 28.9f || box.max.z > RealBeltBench.Stage.z + 7.9f) continue;
                    bool free = true;
                    foreach (var bx in taken) if (bx.Intersects(box)) { free = false; break; }
                    if (!free) continue;
                    found++;
                    Debug.Log($"[Tapete] Vidro, livre: ({x:0.0}, {z:0.0})");
                    x += 6;
                }

            // O trabalho todo, depressa: quatro furos em cada diâmetro, e depois peças nas saídas A e B.
            foreach (float d in GlassBench.Bores)
            {
                g.Fit(d);
                int holes = g.Holes;
                for (int i = 0; i < 6000 && g.Holes - holes < 4; i++) g.Run(0.02f);
                if (g.Holes - holes < 4) fail($"a broca de {d * 100:0} cm não fez os quatro furos");
            }
            for (int i = 0; i < 20000 && !(g.Cuts >= 2 && g.OutA >= 3 && g.OutB >= 2); i++) g.Run(0.02f);
            Debug.Log($"[Tapete] Vidro: {g.Cuts} cortes, {g.Holes} furos, {g.OutA} peças na saída A, {g.OutB} restos na saída B; folga mínima do jato {g.LeastGap * 1000:0.0} mm; a broca desceu {g.Deepest * 1000:0.0} mm abaixo do cima do vidro; faltou {g.WorstShort * 1000:0.0} mm; preso: {g.EverBlocked}");
            if (g.Cuts < 2) fail("o jato não acabou os dois cortes");
            if (g.OutA < 3) fail($"só chegaram {g.OutA} peças à saída A");
            if (g.OutB < 2) fail($"só chegaram {g.OutB} restos à saída B");
            if (g.LeastGap < 0.0015f) fail($"o bico do jato chegou a {g.LeastGap * 1000:0.0} mm do vidro");
            if (g.Deepest < GlassBench.CoreSheet) fail("a broca não passou o vidro todo");
            if (g.WorstShort > 0.0005f) fail($"um braço não chegou: faltaram {g.WorstShort * 1000:0.0} mm");
            if (g.EverBlocked) fail("um braço ficou preso contra a própria base");

            b.Glazing();
            yield return new WaitForSecondsRealtime(0.4f);
            for (int i = 0; i < 60 && !b.Reflected; i++) yield return null;
            if (!g.On) fail("o vidro não abriu");
            b.Light.Use(true);
            g.Fit(0.06f);
            // Fotografias com o jato a cortar a curva, as ventosas com uma peça e a broca a meio do vidro.
            for (int i = 0; i < 8000 && !(g.Jetting && g.State.Contains("curva")); i++) g.Run(0.02f);
            for (int i = 0; i < 150 && g.Jetting; i++) g.Run(0.02f);
            foreach (var v in new[] { View.Geral, View.Jato, View.Cabeça })
            {
                g.Look(v, true);
                yield return Shot($"{v}");
            }
            g.Peek(g.jetArm.Tip + Vector3.up * 0.02f, 0.3f, 20, 10);
            yield return Shot("agua-jato");
            g.Peek(g.jetArm.tool.position + Vector3.up * -0.12f, 0.42f, 300, 10);
            yield return Shot("cabeca-jato");
            for (int i = 0; i < 8000 && !(g.Carrying && g.State.Contains("peças")); i++) g.Run(0.02f);
            for (int i = 0; i < 40; i++) g.Run(0.02f);
            g.Look(View.Ventosa, true);
            yield return Shot("Ventosa");
            g.Peek(g.jetSuck.tool.position + Vector3.up * -0.1f, 0.5f, 320, 15);
            yield return Shot("ventosas-perto");
            for (int i = 0; i < 8000 && !g.Drilling; i++) g.Run(0.02f);
            for (int i = 0; i < 90; i++) g.Run(0.02f);
            foreach (var v in new[] { View.Broca, View.Coroa })
            {
                g.Look(v, true);
                yield return Shot($"{v}");
            }
            g.Peek(g.coreArm.Tip + Vector3.up * 0.03f, 0.32f, 160, 14);
            yield return Shot("agua-broca");
            g.Peek(g.coreArm.tool.position + Vector3.up * -0.15f, 0.5f, 300, 10);
            yield return Shot("cabeca-broca");
            for (int i = 0; i < 8000 && !(g.State.Contains("miolos")); i++) g.Run(0.02f);
            for (int i = 0; i < 60; i++) g.Run(0.02f);
            g.Look(View.Geral, true);
            yield return Shot("saidas");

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
            if (seen != 12) fail($"veem-se {seen} botões em vez de 12");
            yield return Shot("menu", true);

            b.Look(RealBeltBench.View.Geral);
            if (g.On) fail("o vidro ficou aberto noutra vista");
            yield return null;
            bool button = false;
            foreach (var x in ui.Query<Button>().ToList())
                if (x.text == "Vidro")
                {
                    var rect = x.worldBound;
                    button |= rect.width > 0 && rect.yMax <= ui.worldBound.yMax + 0.5f && rect.xMax <= ui.worldBound.xMax;
                }
            if (!button) fail("o botão do vidro não se vê no painel");
            yield return Shot("mapa-menu", true);

            FrameLimit.Set(false);
            // 50 máquinas de água à vista, todas a trabalhar: o jato com os salpicos e a névoa, o tanque e o vidro molhado.
            b.Glazing();
            g.Look(View.Geral, true);
            var field = new GameObject("Ensaio: 50 águas").transform;
            field.SetParent(g.t, false);
            var sets = new List<WaterSet>();
            for (int i = 0; i < 50; i++)
            {
                var m = new GameObject("Máquina").transform;
                m.SetParent(field, false);
                m.localPosition = new Vector3(-2.4f + (i % 10) * 0.5f, 0, -1.5f + (i / 10) * 0.75f);
                var head = new WaterSet("Jato", m);
                head.t.localPosition = Vector3.up * (GlassBench.JetTop + RealGlass.JetLen + RealGlass.Standoff);
                GlassBench.FillJet(head);
                head.Finish();
                var pool = new WaterSet("Tanque", m);
                pool.Add(RealWater.Pool(0.67f, 0.93f, 0, 0.6f), Vector3.up * 0.342f, Quaternion.identity);
                pool.Add(RealWater.Pool(0.62f, 0.84f, 0, 0.4f, 0.8f), Vector3.up * (GlassBench.JetTop + 0.0005f), Quaternion.identity);
                pool.Finish();
                sets.Add(head);
                sets.Add(pool);
            }
            var water = new[] { new List<float>(), new List<float>() };
            for (int turn = 0; turn < 8; turn++)
            {
                bool on = turn % 2 == 1;
                foreach (var s in sets) { s.Set(on, true); s.Settle(); }
                for (int i = 0; i < 90; i++) { yield return null; if (i > 14) water[turn % 2].Add(Time.unscaledDeltaTime * 1000); }
                if (turn == 7) yield return Shot("50-aguas");
            }
            foreach (var l in water) l.Sort();
            float w0 = water[0][water[0].Count / 2], w1 = water[1][water[1].Count / 2];
            Debug.Log($"[Tapete] Vidro, 50 máquinas com água à vista a {Screen.width}x{Screen.height}: desligada {w0:0.00} ms, ligada {w1:0.00} ms (mais {w1 - w0:0.00} ms por imagem)");
            UnityEngine.Object.Destroy(field.gameObject);

            var spent = new[] { new List<float>(), new List<float>() };
            b.Glazing();
            for (int turn = 0; turn < 8; turn++)
            {
                g.t.gameObject.SetActive(turn % 2 == 1);
                for (int i = 0; i < 90; i++) { yield return null; if (i > 14) spent[turn % 2].Add(Time.unscaledDeltaTime * 1000); }
            }
            foreach (var l in spent) l.Sort();
            float x0 = spent[0][spent[0].Count / 2], y0 = spent[1][spent[1].Count / 2];
            Debug.Log($"[Tapete] Vidro a {Screen.width}x{Screen.height}: sem {x0:0.0} ms ({1000 / x0:0} FPS), com {y0:0.0} ms ({1000 / y0:0} FPS)");
            g.t.gameObject.SetActive(true);
            b.Look(RealBeltBench.View.Geral);
        }
    }
}
