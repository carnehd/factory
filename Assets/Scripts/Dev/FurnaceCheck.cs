using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Ensaio do forno de vidro da zona de testes. Corre com o do tapete, ou só ele com -so-forno.</summary>
    static class FurnaceCheck
    {
        public static IEnumerator Run(RealBeltBench b, string folder, Action<string> fail)
        {
            b.Show(true);
            var bake = b.Bake;
            var f = bake.furnace;
            IEnumerator Shot(string name)
            {
                for (int i = 0; i < 4; i++) yield return null;
                if (folder == null) yield break;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
                yield return new WaitForSeconds(0.2f);
            }

            // Todas as formas prontas, e medidas ao acaso dentro do que a Oficina deixa.
            var shapes = new List<(string name, ToolStep step)>(FurnacePanel.Ready);
            var any = new System.Random(5);
            float R(float a, float z) => Mathf.Lerp(a, z, (float)any.NextDouble());
            foreach (TurnProfile p in new[] { TurnProfile.Bloco, TurnProfile.Cilindro, TurnProfile.Cone, TurnProfile.Esfera, TurnProfile.Desenho })
                for (int i = 0; i < 7; i++)
                {
                    float edge = i == 0 ? 0.05f : i == 1 ? 1 : -1;
                    var s = new ToolStep { type = ToolType.Molde, profile = p, tip = R(0, 1), hollow = i % 2 == 1, straight = i % 3 == 1, size = edge > 0 ? Vector3.one * edge : new Vector3(R(0.05f, 1), R(0.05f, 1), R(0.05f, 1)) };
                    if (p == TurnProfile.Desenho) for (int k = 0; k < 9; k++) s.Radii[k] = i == 1 ? (k % 2 == 0 ? 0.1f : 1) : R(k == 0 || k == 8 ? 0 : 0.1f, 1);
                    shapes.Add(($"{p} {i}", s));
                }

            float worst = 0, slowest = 0, tallest = 0;
            int most = 0, inTurns = 0;
            foreach (var (name, step) in shapes)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                f.Set(step);
                slowest = Mathf.Max(slowest, (float)clock.Elapsed.TotalMilliseconds);
                most = Mathf.Max(most, f.Triangles);
                var form = f.Form;
                if (form.turns) inTurns++;

                // O vidro cabe à justa na cavidade: nenhum ponto passa do molde, e por fora não sobra espaço.
                var v = f.Shape.Mesh.vertices;
                float gap = 9, loose = 0, half = f.Shape.size.y / 2;
                if (Mathf.Abs(f.Shape.size.y * PartItem.Scale - form.h) > 0.0005f) fail($"forno, {name}: a peça tem {f.Shape.size.y * PartItem.Scale:0.000} de altura e o molde {form.h:0.000}");
                var wide = new float[21];
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 q = v[i] * PartItem.Scale;
                    float y = q.y + half * PartItem.Scale, room = form.box ? Mathf.Min(form.bx - Mathf.Abs(q.x), form.bz - Mathf.Abs(q.z)) : form.Cavity(y) - new Vector2(q.x, q.z).magnitude;
                    gap = Mathf.Min(gap, room);
                    int n = Mathf.Clamp(Mathf.RoundToInt(y / form.h * 20), 0, 20);
                    if (Mathf.Abs(y / form.h * 20 - n) < 0.02f) wide[n] = Mathf.Max(wide[n], form.box ? form.bx - room : new Vector2(q.x, q.z).magnitude);
                }
                foreach (int n in step.profile is TurnProfile.Desenho or TurnProfile.Esfera ? new[] { 0, 5, 10, 15, 20 } : new[] { 0, 20 }) if (!form.box && wide[n] > 0) loose = Mathf.Max(loose, form.Radius(form.h * n / 20f) - wide[n]);
                worst = Mathf.Max(worst, loose);
                if (gap < -0.0005f || loose > 0.004f) fail($"forno, {name}: o vidro sai {-gap * 1000:0.0} mm do molde, ou fica com {loose * 1000:0.0} mm a mais");

                // O ciclo todo: nada sai das duas células, e as metades nunca passam por dentro da peça.
                f.Take(bake.furnace.NewTray());
                foreach (RealFurnace.Phase phase in Enum.GetValues(typeof(RealFurnace.Phase)))
                {
                    if (f.Seconds(phase) <= 0) continue;
                    for (int i = 0; i <= 20; i++)
                    {
                        f.Show(phase, i / 20f);
                        for (int s = 0; s < 2; s++)
                        {
                            int way = s * 2 - 1;
                            float far = form.depth + f.Open[s];
                            if (far > 0.5005f) fail($"forno, {name}: a metade {s} sai da célula, até {far:0.000}");
                            if (f.Piece == null) continue;
                            // Cada altura do molde contra a altura da peça que lá está agora.
                            float low = RealFurnaceFloor + f.Rise[s] - f.Under;
                            for (int k = 0; k <= 60; k++)
                            {
                                float y = form.top * k / 60f, there = y + low;
                                if (there < 0 || there > form.h) continue;
                                float away = way * (way * f.Open[s] - f.At);
                                if (form.box)
                                {
                                    if (away < -0.001f) fail($"forno, {name}: a metade {s} toca na peça em {phase} {i}");
                                    continue;
                                }
                                // O corte da peça é um círculo; o do molde é tudo menos meio círculo, afastado.
                                float r = form.Radius(there) - 0.0015f, c = form.Cavity(Mathf.Min(y, form.h));
                                float at = away > 0 ? Mathf.Sqrt(Mathf.Max(0, r * r - away * away)) : r;
                                if (r > away && at > c + 0.0012f || r > away + c + 0.0012f) { fail($"forno, {name}: a metade {s} entra {Mathf.Max(at - c, r - away - c) * 1000:0.0} mm na peça em {phase} {i}"); k = i = 99; }
                            }
                        }
                        if (i == 99) break;
                    }
                }
                if (f.U < 1 || f.Deliver() is not PartItem done) fail($"forno, {name}: a peça não saiu");
                else done.Destroy();
                tallest = Mathf.Max(tallest, form.h);
                if (slowest > 400) yield return null;
            }

            yield return null;
            int parts = f.t.GetComponentsInChildren<MeshRenderer>(true).Length;
            // Cada ponto da máquina dentro das células, em três formas e em vários momentos.
            foreach (int which in new[] { 0, 7, 8 })
            {
                f.Set(FurnacePanel.Ready[which].step);
                f.Take(f.NewTray());
                foreach (var (phase, u) in new[] { (RealFurnace.Phase.Entra, 0.95f), (RealFurnace.Phase.Puxa, 0.5f), (RealFurnace.Phase.Puxa, 1f), (RealFurnace.Phase.Fecha, 0.5f), (RealFurnace.Phase.Deita, 0.5f), (RealFurnace.Phase.Sopra, 0.5f), (RealFurnace.Phase.Abre, 0.45f), (RealFurnace.Phase.Abre, 1f) })
                {
                    f.Show(phase, u);
                    foreach (var r in f.t.GetComponentsInChildren<MeshRenderer>())
                    {
                        // Os tabuleiros à espera e as peças já feitas estão nos outros tapetes.
                        if (r.name == "Luz" || r.transform.parent.name == "Tabuleiro" && r.transform.parent != f.Tray || r.name == "Peça" && (f.Piece == null || r.transform != f.Piece.t)) continue;
                        var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                        var (v, n) = (mesh.vertices, mesh.normals);
                        for (int i = 0; i < v.Length; i++)
                        {
                            var q = f.t.InverseTransformPoint(r.transform.TransformPoint(v[i]));
                            if (!(v[i].sqrMagnitude < 1e4f) || Mathf.Abs(n[i].magnitude - 1) > 0.01f) { fail($"forno, {r.transform.parent.name}/{r.name}: ponto ou normal inválidos"); break; }
                            if (q.x < -1.501f || q.x > 0.501f || Mathf.Abs(q.z) > 0.501f || q.y < -0.001f) { fail($"forno, {r.transform.parent.name}/{r.name} em {phase} {u}: sai das células em {q}"); break; }
                        }
                        var m = r.sharedMaterial;
                        if (!m || !m.shader.isSupported || m.HasTexture("_Detail") && !m.GetTexture("_Detail")) fail($"forno: material errado em {r.transform.parent.name}/{r.name}");
                    }
                }
                f.Show(RealFurnace.Phase.Sai, 1);
                f.Deliver()?.Destroy();
            }
            Debug.Log($"[Tapete] Forno: {shapes.Count} formas, {inTurns} abrem uma metade de cada vez; folga maior {worst * 1000:0.0} mm; até {most} triângulos em {parts} malhas; trocar a forma leva até {slowest:0} ms");

            // Trabalha sozinho, e cada peça leva o tempo que se vê.
            int made = bake.Made;
            bake.Panel.Use(0);
            bake.Apply();
            for (int i = 0; i < 3000 && bake.Made < made + 2; i++) b.Tick(0.02f);
            if (bake.Made < made + 2) fail("forno: parou a meio, em " + f.Now);

            // Uma caixa dá para várias peças, conforme o volume, e uma peça grande gasta várias caixas.
            foreach (int which in new[] { 2, 6, 8 })
            {
                bake.Panel.Use(which);
                bake.Apply();
                float dose = f.Dose, stock = f.Sand;
                int done = bake.Made, boxes = 0;
                bool was = false;
                for (int i = 0; i < 20000 && bake.Made < done + 6; i++)
                {
                    b.Tick(0.02f);
                    bool sand = f.Now == RealFurnace.Phase.Puxa;
                    if (was && !sand) boxes++;
                    was = sand;
                }
                int want = Mathf.Max(0, Mathf.CeilToInt((dose * 6 - stock) / f.PerTray - 0.002f));
                // A peça seguinte pode já ter pedido mais areia.
                if (bake.Made < done + 6 || boxes < want || boxes > want + Mathf.CeilToInt(dose / f.PerTray)) fail($"forno, {FurnacePanel.Ready[which].name}: {bake.Made - done} peças com {boxes} caixas, e deviam ser {want}");
                Debug.Log($"[Tapete] Forno, {FurnacePanel.Ready[which].name}: volume {dose:0.000}, uma caixa dá para {f.PerTray / dose:0.0}; 6 peças gastaram {boxes} caixas");
            }

            // Fotografias, para comparar com a imagem.
            void Until(RealFurnace.Phase p, float u) { for (int i = 0; i < 4000 && !(f.Now == p && f.U >= u); i++) b.Tick(0.01f); }
            bake.Panel.Use(0);
            bake.Apply();
            b.Look(RealBeltBench.View.Forno);
            Until(RealFurnace.Phase.Deita, 0.5f);
            yield return Shot("forno-deita");
            Until(RealFurnace.Phase.Sai, 0.9f);
            yield return Shot("forno-sai");
            b.Look(RealBeltBench.View.Molde);
            while (f.Left > 0) f.Pour();
            Until(RealFurnace.Phase.Entra, 0.75f);
            yield return Shot("forno-entra");
            Until(RealFurnace.Phase.Puxa, 0.5f);
            yield return Shot("forno-puxa");
            Until(RealFurnace.Phase.Sopra, 0.5f);
            yield return Shot("forno-sopra");
            foreach (int which in new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 })
            {
                bake.Panel.Use(which);
                bake.Apply();
                Until(RealFurnace.Phase.Deita, 0.4f);
                if (which < 2 || which == 6) yield return Shot($"forno-{which}-fechado");
                Until(RealFurnace.Phase.Abre, f.Form.turns ? 0.5f : 0.42f);
                yield return Shot($"forno-{which}-aberto");
                if (which != 8 && which != 1) continue;
                Until(RealFurnace.Phase.Abre, 0.98f);
                yield return Shot($"forno-{which}-sobe");
            }
            // O mostrador marca sempre a areia que há, e o número de peças para que dá.
            foreach (int which in new[] { 0, 2, 8 })
            {
                bake.Panel.Use(which);
                bake.Apply();
                float lowest = 1, highest = 0;
                for (int i = 0; i < 12000; i++)
                {
                    b.Tick(0.02f);
                    lowest = Mathf.Min(lowest, f.Level);
                    highest = Mathf.Max(highest, f.Level);
                    if (f.Sand > f.Fills + 0.001f) { fail($"forno: a areia passa do mostrador, {f.Sand:0.000} em {f.Fills:0.000}"); break; }
                    if (i % 500 == 0)
                    {
                        int n = Mathf.Min(f.Left, 99), seen = f.Reads();
                        if (n != seen) fail($"forno: o mostrador diz {seen} e a areia dá para {n}");
                    }
                }
                Debug.Log($"[Tapete] Mostrador, {FurnacePanel.Ready[which].name}: entre {lowest * 100:0}% e {highest * 100:0}%");
            }
            Game.I.rig.ShowFrom(RealBeltBench.Stage + FurnaceBench.Spot + new Vector3(0.3f, 2.02f, 0), 1.5f, 8, 0);
            bake.Panel.Use(0);
            bake.Apply();
            for (int i = 0; i < 6000 && f.Left != 4; i++) b.Tick(0.02f);
            for (int i = 0; i < 100; i++) b.Tick(0.02f);
            if (Mathf.Abs(f.Level - f.Sand / f.Fills) > 0.02f) fail($"forno: a janela marca {f.Level:0.00} e a areia é {f.Sand / f.Fills:0.00}");
            yield return Shot("forno-mostrador-4");
            while (f.Left > 0) f.Pour();
            for (int i = 0; i < 100; i++) b.Tick(0.02f);
            yield return Shot("forno-mostrador-0");
            bake.Panel.Use(2);
            bake.Apply();
            for (int i = 0; i < 6000 && f.Left < 9; i++) b.Tick(0.02f);
            for (int i = 0; i < 250; i++) b.Tick(0.02f);
            yield return Shot("forno-mostrador-9");
            bake.Panel.Use(0);
            bake.Apply();
            b.Look(RealBeltBench.View.Forno);
            Until(RealFurnace.Phase.Deita, 0.5f);
            foreach (var (name, yaw, pitch, dist, target) in new[] { ("tras", 205f, 14f, 4.6f, new Vector3(0, 1.2f, 0.6f)), ("esquerda", 62f, 14f, 4.6f, new Vector3(0, 1.2f, 0.4f)), ("direita", -52f, 12f, 4.6f, new Vector3(0, 1.2f, 0.4f)), ("cuba", 20f, 4f, 2.3f, new Vector3(0, 1.95f, 0)) })
            {
                Game.I.rig.ShowFrom(RealBeltBench.Stage + FurnaceBench.Spot + target, dist, yaw, pitch);
                yield return Shot("forno-" + name);
            }
        }

        const float RealFurnaceFloor = BeltPath.Top + 0.0095f;
    }
}
