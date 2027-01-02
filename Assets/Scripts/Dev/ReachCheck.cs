using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using Kind = Factory.RealReach.Kind;

namespace Factory
{
    /// <summary>
    /// Ensaio do alcance (-so-alcance): nenhum braço estica e as peças continuam ligadas; quem diz que chega põe a ponta no
    /// furo; o tubo do extensível só sai o que falta e nunca mais de 30 cm; o maior chega ao dobro; quantos furos cada um faz em
    /// cada peça; a broca e o punho não entram na peça alta; altura máxima por cima e de lado, e a altura livre que cada um
    /// precisa; nada metido noutra coisa do pavilhão; painel, peso e custo.
    /// </summary>
    static class ReachCheck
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
            var r = b.Reach;
            var ui = Game.I.GetComponent<UIDocument>().rootVisualElement;
            var rig = Game.I.rig;
            b.Show(true);

            IEnumerator Shot(string name, bool menu = false)
            {
                if (folder == null) yield break;
                if (!menu) ui.style.display = DisplayStyle.None;
                yield return null;
                yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"alc-{name}.png"));
                yield return new WaitForSeconds(0.2f);
                ui.style.display = DisplayStyle.Flex;
            }

            // Malhas.
            foreach (var f in r.t.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = f.GetComponent<MeshRenderer>();
                string name = $"{f.transform.parent.name}/{f.name}";
                if (!mr.sharedMaterial || mr.sharedMaterial.shader.name.Contains("Error")) fail($"{name} sem material");
                var (v, n) = (f.sharedMesh.vertices, f.sharedMesh.normals);
                int bad = 0;
                for (int j = 0; j < v.Length; j++) if (float.IsNaN(v[j].x + v[j].y + v[j].z) || (n.Length > 0 && Mathf.Abs(n[j].magnitude - 1) > 0.01f)) bad++;
                if (bad > 0) fail($"{name} tem {bad} pontos estragados");
            }
            if (RealReach.Inner - RealReach.Stroke < 0.1f) fail("com o tubo todo fora, fica menos de 10 cm dentro da camisa");
            if (r.arms[3].Most < 2 * r.arms[0].Most - 0.01f) fail($"o maior não chega ao dobro: {r.arms[3].Most * 100:0} cm contra {r.arms[0].Most * 100:0} cm");
            float bent = 0.97f * (RealSaw.Link1 + RealSaw.Link2);

            // Do perto ao longe, de lado e em altura, a apontar para baixo e para a frente: nunca estica e as peças ficam ligadas.
            foreach (var arm in r.arms)
            {
                float s = arm.s;
                foreach (float lift in arm.kind == Kind.Coluna ? new[] { 0f, 0.8f, 1.5f } : new[] { 0f })
                    for (float z = 0.5f; z <= 3.6f; z += 0.05f)
                        foreach (float x in new[] { 0f, 0.6f, -1.3f })
                            foreach (float y in new[] { BeltPath.Top, 1.2f, 2.4f })
                                foreach (float side in new[] { 0f, 1f })
                                {
                                    arm.Move(lift);
                                    var goal = new Vector3(x, y, z);
                                    bool ok = arm.Aim(goal, side);
                                    string who = $"{arm.kind} a {z:0.00} m, {y:0.0} de alto, {(side > 0 ? "de lado" : "por cima")}";
                                    foreach (var p in new[] { arm.turret, arm.upper, arm.fore, arm.slide, arm.hand })
                                        if (Mathf.Abs(p.lossyScale.x - s) > 1e-4f || Mathf.Abs(p.lossyScale.y - s) > 1e-4f) fail($"{who}: {p.name} esticado");
                                    float miss = Vector3.Distance(arm.Tip, arm.t.TransformPoint(goal));
                                    if (ok && miss > 0.002f) fail($"{who}: diz que chega mas a ponta fica a {miss * 1000:0} mm");
                                    if (!ok && !arm.Blocked && Mathf.Abs(miss - arm.Short) > 0.01f) fail($"{who}: falta {miss * 100:0.0} cm e diz {arm.Short * 100:0.0}");
                                    float l1 = Vector3.Distance(arm.upper.position, arm.fore.position), l2 = Vector3.Distance(arm.fore.position, arm.hand.position);
                                    if (Mathf.Abs(l1 - RealSaw.Link1 * s) > 0.001f) fail($"{who}: o braço mede {l1:0.000}");
                                    if (Mathf.Abs(l2 - (RealSaw.Link2 + arm.Out) * s) > 0.001f) fail($"{who}: o antebraço mede {l2:0.000} com o tubo a {arm.Out:0.000}");
                                    if (Vector3.Distance(arm.slide.position + arm.slide.up * RealSaw.Link2 * s, arm.hand.position) > 0.001f) fail($"{who}: o garfo saiu do punho");
                                    if (arm.Out < 0 || arm.Out > RealReach.Stroke + 1e-4f) fail($"{who}: o tubo saiu {arm.Out * 100:0.0} cm");
                                    if (!arm.Extends && arm.Out != 0) fail($"{who}: saiu tubo");
                                    // O tubo só sai quando o cotovelo já ia ficar quase direito.
                                    float reach = Vector3.Distance(arm.upper.position, arm.hand.position);
                                    if (arm.Extends && arm.Out > 0.005f && reach < bent + arm.Out - 0.005f) fail($"{who}: o tubo saiu {arm.Out * 100:0} cm sem ser preciso");
                                }
                arm.Move(0);
            }

            // Medidas para o relatório.
            for (int i = 0; i < 4; i++)
            {
                var arm = r.arms[i];
                Debug.Log($"[Tapete] Alcance, {arm.kind}: {arm.Triangles} triângulos; {ReachBench.Cells(arm.kind)}; do ombro ao punho {arm.Most * 100:0} cm; à frente, à altura do tapete, {arm.Reach(BeltPath.Top) * 100:0} cm do pé; " +
                    $"peça mais alta a {ReachBench.HighZ * 100:0} cm do pé: por cima {r.overTop[i] * 100:0} cm, de lado {r.onSide[i] * 100:0} cm");
            }
            if (r.overTop[1] - r.overTop[0] < 0.2f) Debug.Log($"[Tapete] Alcance: AVISO, a extensão só dá mais {(r.overTop[1] - r.overTop[0]) * 100:0} cm em altura por cima");
            if (r.overTop[2] <= r.overTop[1] || r.overTop[3] <= r.overTop[1]) fail("a coluna e o maior deviam chegar mais alto do que o extensível");

            // Quantos furos cada um faz.
            int[,] want = { { 2, 2, 3, 2 }, { 1, 2, 1, 3 }, { 1, 3, 1, 3 } };
            foreach (ReachBench.Piece p in Enum.GetValues(typeof(ReachBench.Piece)))
            {
                var line = new List<string>();
                for (int i = 0; i < 4; i++)
                {
                    int c = r.Can(i, p);
                    line.Add($"{r.arms[i].kind} {c}");
                    if (c != want[(int)p, i]) Debug.Log($"[Tapete] Alcance: peça {p}, o {r.arms[i].kind} faz {c} furos (esperava {want[(int)p, i]})");
                }
                Debug.Log($"[Tapete] Alcance, peça {p}: furos de 3 — {string.Join(", ", line)}");
            }

            // Voltas inteiras: a broca e o punho não entram na peça alta; a altura de cada um.
            var tops = new float[4];
            var post = new Bounds(new Vector3(0, ReachBench.High / 2, ReachBench.HighZ + ReachBench.HighDeep / 2), new Vector3(ReachBench.HighWide, ReachBench.High, ReachBench.HighDeep));
            foreach (ReachBench.Piece p in Enum.GetValues(typeof(ReachBench.Piece)))
            {
                r.Use(p);
                int inside = 0;
                for (float time = 0; time < 3 * ReachBench.CycleTime; time += 0.05f)
                {
                    r.Run(0.05f);
                    for (int i = 0; i < 4; i++)
                    {
                        var arm = r.arms[i];
                        if (Mathf.Round(time * 20) % 4 == 0) tops[i] = Mathf.Max(tops[i], Around(arm.t).max.y - RealBeltBench.Stage.y);
                        if (p != ReachBench.Piece.Alta) continue;
                        var shrunk = post;
                        shrunk.Expand(-2 * 0.036f);
                        Vector3 tip = arm.t.InverseTransformPoint(arm.Tip), hand = arm.t.InverseTransformPoint(arm.hand.position);
                        if ((shrunk.Contains(tip) || post.Contains(hand)) && inside++ < 3) fail($"{arm.kind}: a broca entra na peça alta aos {time:0.0} s");
                    }
                }
            }
            for (int i = 0; i < 4; i++) Debug.Log($"[Tapete] Alcance, {r.arms[i].kind}: precisa de {tops[i] * 100:0} cm de altura livre");

            // Nada metido noutra coisa do pavilhão.
            var still = new List<Transform> { b.Entry.t, b.Rack.t, b.Booth.t, b.Mixer.t, b.Tanks.t, b.Saw.t, b.Control.t, b.Exits[0].t, b.Exits[1].t, b.Exits[2].t };
            still.AddRange(b.Store.racks);
            still.AddRange(b.Store.loads);
            still.AddRange(b.Service.arm.solid);
            still.AddRange(b.Decor.solid);
            still.AddRange(b.Drills.solid);
            foreach (ReachBench.Piece p in Enum.GetValues(typeof(ReachBench.Piece)))
            {
                r.Use(p);
                foreach (float time in new[] { 1.9f, 5.3f, 8.7f })
                {
                    r.Hold(time);
                    foreach (var o in r.solid)
                    {
                        if (!o.gameObject.activeInHierarchy) continue;
                        var box = Around(o);
                        if (box.min.y < RealBeltBench.Stage.y - 0.005f) { string low = ""; float y = 9; foreach (var m in o.GetComponentsInChildren<MeshRenderer>()) if (m.bounds.min.y < y) { y = m.bounds.min.y; low = m.transform.parent.name + "/" + m.name; } fail($"{o.name} passa para baixo do chão ({(box.min.y - RealBeltBench.Stage.y) * 100:0.0} cm, {low})"); }
                        foreach (var x in still)
                            if (x && x.gameObject.activeInHierarchy && box.Intersects(Around(x)))
                            {
                                var bx = Around(x);
                                fail($"{o.name} está metido em {x.name} ({bx.min.x - RealBeltBench.Stage.x:0.0}..{bx.max.x - RealBeltBench.Stage.x:0.0}, {bx.min.z - RealBeltBench.Stage.z:0.0}..{bx.max.z - RealBeltBench.Stage.z:0.0})");
                            }
                    }
                }
            }
            // Para escolher o sítio: o que há no pavilhão, em planta.
            var stage = r.t.parent;
            foreach (Transform c in stage)
            {
                if (c == r.t || !c.gameObject.activeInHierarchy) continue;
                var bx = Around(c);
                if (bx.size.x > 40 || bx.size.z > 40 || bx.size == Vector3.zero) continue;
                Debug.Log($"[Tapete] Alcance, planta: {c.name} x {bx.min.x - RealBeltBench.Stage.x:0.0}..{bx.max.x - RealBeltBench.Stage.x:0.0}, z {bx.min.z - RealBeltBench.Stage.z:0.0}..{bx.max.z - RealBeltBench.Stage.z:0.0}, alto {bx.max.y - RealBeltBench.Stage.y:0.0}");
            }

            b.Reaching();
            yield return new WaitForSecondsRealtime(0.4f);
            for (int i = 0; i < 60 && !b.Reflected; i++) yield return null;
            if (!r.On) fail("o alcance não abriu");
            b.Light.Use(true);
            yield return new WaitForSecondsRealtime(0.3f);
            r.Peek(RealBeltBench.Stage + new Vector3(5.25f, 0, -10.5f), 46, 0, 89);
            yield return Shot("pavilhao");
            r.Peek(r.t.position, 26, 0, 85);
            yield return Shot("planta");
            foreach (ReachBench.Piece p in Enum.GetValues(typeof(ReachBench.Piece)))
            {
                r.Use(p);
                foreach (float time in new[] { 2.0f, 5.4f, 8.8f })
                {
                    r.Hold(time);
                    r.Look(ReachBench.View.Geral, true);
                    yield return Shot($"geral-{p}-{time:0}");
                    if (p != ReachBench.Piece.Alta) break;
                }
                r.Hold(p == ReachBench.Piece.Alta ? 2.0f : 8.8f);
                foreach (ReachBench.View v in new[] { ReachBench.View.Normal, ReachBench.View.Extensível, ReachBench.View.Coluna, ReachBench.View.Maior })
                {
                    r.Look(v, true);
                    yield return Shot($"{v}-{p}");
                }
            }
            r.Use(ReachBench.Piece.Alta);
            r.Hold(2.0f);
            r.Peek(r.arms[2].t.TransformPoint(new Vector3(0, 1.4f, -0.5f)), 3.2f, 150, 15);
            yield return Shot("coluna");
            r.Hold(5.4f);
            r.Peek(r.arms[1].hand.position, 1.6f, 240, 10);
            yield return Shot("tubo");
            r.Hold(8.8f);
            r.Peek(r.arms[3].t.TransformPoint(new Vector3(0, 0.9f, 0.6f)), 4f, 250, 15);
            yield return Shot("maior-em-baixo");

            // Painel.
            r.Look(ReachBench.View.Geral, true);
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
            if (seen != 9) fail($"veem-se {seen} botões em vez de 9");
            yield return Shot("menu", true);
            b.Look(RealBeltBench.View.Geral);
            if (r.On) fail("o alcance ficou aberto noutra vista");

            FrameLimit.Set(false);
            var spent = new[] { new List<float>(), new List<float>() };
            b.Reaching();
            r.Look(ReachBench.View.Geral, true);
            for (int turn = 0; turn < 8; turn++)
            {
                r.t.gameObject.SetActive(turn % 2 == 1);
                for (int i = 0; i < 90; i++) { yield return null; if (i > 14) spent[turn % 2].Add(Time.unscaledDeltaTime * 1000); }
            }
            foreach (var l in spent) l.Sort();
            float x0 = spent[0][spent[0].Count / 2], y0 = spent[1][spent[1].Count / 2];
            Debug.Log($"[Tapete] Alcance a {Screen.width}x{Screen.height}: sem {x0:0.0} ms ({1000 / x0:0} FPS), com {y0:0.0} ms ({1000 / y0:0} FPS)");
            r.t.gameObject.SetActive(true);
            b.Look(RealBeltBench.View.Geral);
        }
    }
}
