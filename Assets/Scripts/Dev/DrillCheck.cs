using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using Tip = Factory.RealBits.Tip;

namespace Factory
{
    /// <summary>
    /// Ensaio das brocas novas (-so-brocas): malhas boas, medidas verdadeiras, a ponta que corta, os dentes do copo sempre
    /// do mesmo tamanho, o engenho que entra no bloco, nada metido noutra máquina, o painel e o que custa a desenhar.
    /// </summary>
    static class DrillCheck
    {
        static Bounds Around(Transform t)
        {
            var b = new Bounds();
            bool any = false;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) { if (any) b.Encapsulate(r.bounds); else b = r.bounds; any = true; }
            return b;
        }

        /// <summary>Os pontos de uma broca, no espaço dela (pé em y = 0, ponta para -Y).</summary>
        static List<Vector3> Points(Transform t)
        {
            var l = new List<Vector3>();
            foreach (var f in t.GetComponentsInChildren<MeshFilter>(true))
                foreach (var v in f.sharedMesh.vertices) l.Add(t.InverseTransformPoint(f.transform.TransformPoint(v)));
            return l;
        }

        public static IEnumerator Run(RealBeltBench b, string folder, Action<string> fail)
        {
            var d = b.Drills;
            var cam = Game.I.rig.cam;
            var ui = Game.I.GetComponent<UIDocument>().rootVisualElement;
            b.Show(true);

            IEnumerator Shot(string name, bool menu = false)
            {
                if (folder == null) yield break;
                if (!menu) ui.style.display = DisplayStyle.None;
                yield return null;
                yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"bro-{name}.png"));
                yield return new WaitForSeconds(0.2f);
                ui.style.display = DisplayStyle.Flex;
            }

            // Malhas.
            int all = 0;
            foreach (var f in d.t.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = f.GetComponent<MeshRenderer>();
                string name = $"{f.transform.parent.name}/{f.name}";
                if (!r.sharedMaterial || r.sharedMaterial.shader.name.Contains("Error")) fail($"{name} sem material");
                var (v, n) = (f.sharedMesh.vertices, f.sharedMesh.normals);
                int bad = 0;
                for (int j = 0; j < v.Length; j++) if (float.IsNaN(v[j].x + v[j].y + v[j].z) || Mathf.Abs(n[j].magnitude - 1) > 0.01f) bad++;
                if (bad > 0) fail($"{name} tem {bad} pontos estragados");
                all += f.sharedMesh.triangles.Length / 3;
            }
            Debug.Log($"[Tapete] Brocas: {all} triângulos na zona; a antiga de 6 cm tem {d.OldTriangles}");
            foreach (var (name, t, tris) in d.shown)
            {
                Debug.Log($"[Tapete] {name}: {tris} triângulos");
                if (tris > 16000) fail($"{name} tem {tris} triângulos: é muito para uma ponta que aparece em muitas máquinas");
            }

            // Medidas: largura, comprimento e a ponta.
            int k = 0;
            for (int i = 0; i < DrillBench.Sizes.Length; i++)
                foreach (Tip tip in new[] { Tip.Madeira, Tip.Metal })
                {
                    float wide = DrillBench.Sizes[i], R = wide / 2, len = RealBits.Length(wide);
                    var (name, t, _) = d.shown[k++];
                    var p = Points(t);
                    float far = 0, low = 0, axisLow = 0;
                    int spurs = 0;
                    foreach (var q in p)
                    {
                        float rr = new Vector2(q.x, q.z).magnitude;
                        far = Mathf.Max(far, rr);
                        low = Mathf.Min(low, q.y);
                        if (rr < 0.05f * R) axisLow = Mathf.Min(axisLow, q.y);
                        if (rr > 0.9f * R && q.y < -len - 0.1f * R) spurs++;
                    }
                    if (Mathf.Abs(far - R) > 0.03f * R) fail($"{name}: largura {far * 200:0.0} cm em vez de {wide * 100:0} cm");
                    float point = -axisLow - len, want = tip == Tip.Madeira ? 0.5f * R : 0.6f * R;
                    if (Mathf.Abs(point - want) > 0.12f * R) fail($"{name}: o bico sai {point * 1000:0.0} mm em vez de {want * 1000:0.0} mm");
                    if (Mathf.Abs(low - axisLow) > 0.001f) fail($"{name}: o ponto mais baixo não é o bico do meio");
                    if (tip == Tip.Madeira && spurs < 2) fail($"{name}: sem esporas na borda");
                    if (tip == Tip.Metal && spurs > 0) fail($"{name}: a ponta de metal tem esporas");
                }

            // Copos: mais dentes num copo maior, e todos do mesmo tamanho.
            for (int i = 0; i < DrillBench.Cups.Length; i++)
            {
                float r = DrillBench.Cups[i] / 2, step = Mathf.PI * 2 * r / RealBits.Teeth(r);
                var (name, t, _) = d.shown[k++];
                float far = 0;
                foreach (var q in Points(t)) if (q.y < -RealBits.ArborH) far = Mathf.Max(far, new Vector2(q.x, q.z).magnitude);
                if (Mathf.Abs(far - r) > 0.002f) fail($"{name}: largura {far * 200:0.0} cm em vez de {r * 200:0} cm");
                if (Mathf.Abs(step - 0.0055f) > 0.0003f) fail($"{name}: dentes de {step * 1000:0.00} mm");
                Debug.Log($"[Tapete] {name}: {RealBits.Teeth(r)} dentes de {step * 1000:0.00} mm, {RealBits.Slots(r)} ranhuras");
            }

            // Peças para o jogo: a ponta com tamanho fixo e a haste à parte, de 2 a 90 cm do jogo.
            var temp = new GameObject("Ensaio das peças").transform;
            foreach (float game in new[] { 0.02f, 0.05f, 0.1f, 0.2f, 0.4f, 0.9f })
            {
                float r = Mathf.Max(0.003f, game * 0.5f * PartItem.Scale);
                bool cup = game > RealBits.MaxTwist + 1e-4f;
                var head = new RealSaw.Link("Ponta", temp);
                if (cup) RealBits.CupHead(head, r); else RealBits.Head(head, r, Tip.Madeira);
                int tris = head.Show();
                var stem = new RealSaw.Link("Haste", temp);
                if (cup) RealBits.Arbor(stem); else RealBits.Shank(stem, r);
                tris += stem.Show();
                float low = 0, high = -9, top = 0;
                foreach (var q in Points(head.t)) (low, high) = (Mathf.Min(low, q.y), Mathf.Max(high, q.y));
                foreach (var q in Points(stem.t)) top = Mathf.Max(top, q.y);
                float want = cup ? RealBits.CupHeadReach + RealBits.Pilot + 0.6f * 0.00325f : RealBits.HeadLength(r) + 0.5f * r;
                string name = $"{(cup ? "Copo" : "Espiral")} de {game * 100:0} cm no jogo";
                if (Mathf.Abs(-low - want) > 0.0015f) fail($"{name}: a ponta fica a {-low * 100:0.0} cm do pé em vez de {want * 100:0.0}");
                if (high > 0.001f) fail($"{name}: a ponta passa {high * 1000:0.0} mm para cima do pé");
                if (Mathf.Abs(top - 1) > 0.001f) fail($"{name}: a haste não vai de 0 a 1");
                foreach (var f in temp.GetComponentsInChildren<MeshFilter>())
                {
                    var v = f.sharedMesh.vertices;
                    foreach (var p in v) if (float.IsNaN(p.x + p.y + p.z)) { fail($"{name}: pontos estragados"); break; }
                }
                if (tris > 16000) fail($"{name}: {tris} triângulos");
                Debug.Log($"[Tapete] {name}: raio {r * 100:0.0} cm, ponta de {-low * 100:0.0} cm, {tris} triângulos");
                UnityEngine.Object.DestroyImmediate(head.t.gameObject);
                UnityEngine.Object.DestroyImmediate(stem.t.gameObject);
            }
            UnityEngine.Object.Destroy(temp.gameObject);

            // Nada metido noutra coisa do pavilhão.
            var still = new List<Transform> { b.Entry.t, b.Rack.t, b.Booth.t, b.Mixer.t, b.Tanks.t, b.Saw.t, b.Control.t, b.Exits[0].t, b.Exits[1].t, b.Exits[2].t };
            still.AddRange(b.Store.racks);
            still.AddRange(b.Store.loads);
            still.AddRange(b.Service.arm.solid);
            still.AddRange(b.Decor.solid);
            foreach (var o in d.solid)
            {
                var box = Around(o);
                if (box.min.y < RealBeltBench.Stage.y - 0.005f) fail($"{o.name} passa para baixo do chão");
                foreach (var x in still) if (x && x.gameObject.activeInHierarchy && box.Intersects(Around(x))) fail($"{o.name} está metido em {x.name}");
            }
            if (Around(d.solid[0]).Intersects(Around(d.solid[1]))) fail("a mesa e o engenho tocam-se");

            // Engenho: todas as larguras, e a ponta entra 3 cm no bloco.
            b.Drill();
            yield return new WaitForSecondsRealtime(0.4f);
            for (int i = 0; i < 60 && !b.Reflected; i++) yield return null;
            if (!d.On) fail("as brocas não abriram");
            foreach (float w in DrillBench.Choices)
                foreach (Tip tip in w > RealBits.MaxTwist ? new[] { Tip.Metal } : new[] { Tip.Madeira, Tip.Metal })
                {
                    d.Choose(w, tip);
                    d.Hold(0);
                    if (d.TipY < d.BlockY + 0.005f) fail($"{w * 100:0} cm: em cima, a ponta já está no bloco");
                    d.Hold(0.5f);
                    float deep = d.BlockY - d.TipY;
                    if (Mathf.Abs(deep - 0.03f) > 0.002f) fail($"{w * 100:0} cm: entra {deep * 100:0.0} cm no bloco em vez de 3");
                    if (d.ToolTriangles > 16000) fail($"{w * 100:0} cm no engenho: {d.ToolTriangles} triângulos");
                }

            foreach (bool fresh in new[] { false, true })
            {
                b.Light.Use(fresh);
                b.Drill();
                yield return new WaitForSecondsRealtime(0.3f);
                foreach (DrillBench.View v in Enum.GetValues(typeof(DrillBench.View))) { d.Choose(0.06f, Tip.Madeira); d.Hold(0.2f); d.Look(v, true); yield return Shot($"{(fresh ? "nova" : "atual")}-{v}"); }
            }

            // De perto: as pontas no engenho, em cima do bloco.
            foreach (var (w, tip, tag) in new[] { (0.02f, Tip.Madeira, "madeira-2"), (0.06f, Tip.Madeira, "madeira-6"), (0.06f, Tip.Metal, "metal-6"), (0.1f, Tip.Madeira, "madeira-10"), (0.12f, Tip.Metal, "copo-12"), (0.2f, Tip.Metal, "copo-20") })
            {
                d.Choose(w, tip);
                d.Hold(0);
                d.Look(DrillBench.View.Ponta, true);
                yield return Shot($"ponta-{tag}");
                float r = w / 2, reach = w > RealBits.MaxTwist ? RealBits.CupReach : RealBits.Length(w);
                var at = new Vector3(d.Tool.position.x, d.Tool.position.y - reach + (w > RealBits.MaxTwist ? 0.06f : r * 3), d.Tool.position.z);
                d.Peek(at, Mathf.Max(0.18f, r * 8), 25, 12);
                yield return Shot($"lado-{tag}");
            }
            d.Choose(0.06f, Tip.Madeira);
            d.Look(DrillBench.View.Furar, true);
            d.Hold(0.5f);
            yield return Shot("dentro");

            // Painel: os botões cabem no ecrã.
            d.Look(DrillBench.View.Todas, true);
            yield return null;
            yield return null;
            int seen = 0;
            foreach (var x in ui.Query<Button>().ToList())
            {
                var r = x.worldBound;
                bool shown = r.width > 0;
                for (VisualElement e = x; e != null && shown; e = e.parent) shown = e.resolvedStyle.display != DisplayStyle.None;
                if (!shown) continue;
                seen++;
                if (r.yMax > ui.worldBound.yMax + 0.5f || r.yMin < 0) fail($"o botão {x.text} fica fora do ecrã");
            }
            if (seen != 21) fail($"veem-se {seen} botões em vez de 21");
            yield return Shot("menu", true);
            b.Look(RealBeltBench.View.Geral);
            if (d.On) fail("as brocas ficaram abertas noutra vista");

            FrameLimit.Set(false);
            for (int which = 0; which < 2; which++)
            {
                if (which == 0) b.Look(RealBeltBench.View.Geral); else { b.Drill(); d.Look(DrillBench.View.Todas, true); }
                var spent = new[] { new List<float>(), new List<float>() };
                for (int turn = 0; turn < 8; turn++)
                {
                    d.t.gameObject.SetActive(turn % 2 == 1);
                    for (int i = 0; i < 90; i++) { yield return null; if (i > 14) spent[turn % 2].Add(Time.unscaledDeltaTime * 1000); }
                }
                foreach (var l in spent) l.Sort();
                float x0 = spent[0][spent[0].Count / 2], y0 = spent[1][spent[1].Count / 2];
                Debug.Log($"[Tapete] Brocas, {(which == 0 ? "Geral" : "Todas")} a {Screen.width}x{Screen.height}: sem {x0:0.0} ms ({1000 / x0:0} FPS), com {y0:0.0} ms ({1000 / y0:0} FPS)");
            }
            d.t.gameObject.SetActive(true);
            b.Look(RealBeltBench.View.Geral);
        }
    }
}
