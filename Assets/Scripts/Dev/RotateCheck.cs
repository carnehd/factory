using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Ensaio do rodar com setas (-so-rodar): malhas boas; nada do pavilhão em cima da máquina; as seis setas no ecrã, cada
    /// uma no seu sítio e a apontar para onde a peça roda; um clique em cada seta, com cada peça, roda um quarto de volta no
    /// eixo certo, à vista, sem a peça entrar na mesa nem saltar no fim; desfazer e os passos que ficavam na máquina; as
    /// seis setas paradas no sítio, de onde quer que se veja; o painel.
    /// </summary>
    static class RotateCheck
    {
        static Bounds Around(Transform t)
        {
            var b = new Bounds();
            bool any = false;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) { if (any) b.Encapsulate(r.bounds); else b = r.bounds; any = true; }
            return b;
        }

        static string Span(Bounds b) => $"x {b.min.x - RealBeltBench.Stage.x:0.0}..{b.max.x - RealBeltBench.Stage.x:0.0}, z {b.min.z - RealBeltBench.Stage.z:0.0}..{b.max.z - RealBeltBench.Stage.z:0.0}";

        /// <summary>O meio dos pontos da malha, no espaço dado: muda se a peça ficar virada para outro lado.</summary>
        static Vector3 Middle(Mesh m, Func<Vector3, Vector3> to)
        {
            Vector3 sum = default;
            var v = m.vertices;
            foreach (var p in v) sum += to(p);
            return sum / v.Length;
        }

        static Vector3 Axis(int a) => a == 0 ? Vector3.right : a == 1 ? Vector3.up : Vector3.forward;

        public static IEnumerator Run(RealBeltBench b, string folder, Action<string> fail)
        {
            var r = b.Rotate;
            var cam = Game.I.rig.cam;
            var ui = Game.I.GetComponent<UIDocument>().rootVisualElement;
            b.Show(true);

            IEnumerator Shot(string name, bool menu = false)
            {
                if (folder == null) yield break;
                if (!menu) ui.style.display = DisplayStyle.None;
                yield return null;
                yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"rod-{name}.png"));
                yield return new WaitForSeconds(0.2f);
                ui.style.display = DisplayStyle.Flex;
            }

            // Malhas.
            int meshes = 0, tris = 0;
            foreach (var f in r.t.GetComponentsInChildren<MeshFilter>(true))
            {
                var skin = f.GetComponent<MeshRenderer>();
                string name = $"{f.transform.parent.name}/{f.name}";
                if (!f.sharedMesh) { fail($"{name} sem malha"); continue; }
                if (!skin.sharedMaterial || skin.sharedMaterial.shader.name.Contains("Error")) fail($"{name} sem material");
                var (v, n) = (f.sharedMesh.vertices, f.sharedMesh.normals);
                int bad = 0;
                for (int j = 0; j < v.Length; j++) if (float.IsNaN(v[j].x + v[j].y + v[j].z) || (n.Length > 0 && Mathf.Abs(n[j].magnitude - 1) > 0.01f)) bad++;
                if (bad > 0) fail($"{name} tem {bad} pontos estragados");
                meshes++;
                tris += f.sharedMesh.triangles.Length / 3;
            }
            Debug.Log($"[Tapete] Rodar: {tris} triângulos, {meshes} malhas");
            if (r.arrows.Count != 6) fail($"há {r.arrows.Count} setas em vez de 6");

            // Nada do pavilhão em cima da máquina, com folga para o braço e para as setas.
            var all = Around(r.machine);
            all.Expand(0.3f);
            Debug.Log($"[Tapete] Rodar, ocupa: {Span(all)}");
            var taken = new List<Bounds>();
            bool crowded = false;
            foreach (Transform x in r.t.parent)
            {
                if (x == r.t || !x.gameObject.activeInHierarchy) continue;
                foreach (var m in x.GetComponentsInChildren<MeshRenderer>())
                {
                    var rb = m.bounds;
                    if (rb.size.x > 20 || rb.size.z > 20 || rb.max.y < RealBeltBench.Stage.y + 0.02f) continue;
                    taken.Add(rb);
                    if (!all.Intersects(rb)) continue;
                    crowded = true;
                    fail($"{x.name}/{m.transform.parent?.name}/{m.name} está em cima do rodar ({Span(rb)})");
                }
            }
            if (crowded)
            {
                int found = 0;
                for (float z = -28f; z <= 7f && found < 12; z += 0.5f)
                    for (float x = -8f; x <= 18.5f && found < 12; x += 0.5f)
                    {
                        var box = new Bounds(RealBeltBench.Stage + new Vector3(x, 1, z), new Vector3(3.2f, 2, 3.6f));
                        bool free = true;
                        foreach (var bx in taken) if (bx.Intersects(box)) { free = false; break; }
                        if (!free) continue;
                        found++;
                        Debug.Log($"[Tapete] Rodar, livre: ({x:0.0}, {z:0.0})");
                        x += 3;
                    }
            }

            b.Rotating();
            yield return new WaitForSecondsRealtime(0.4f);
            for (int i = 0; i < 60 && !b.Reflected; i++) yield return null;
            if (!r.On) fail("o rodar não abriu");
            yield return Shot("geral", true);

            // As seis setas: no ecrã, fora do painel, cada uma no seu sítio, e a apontar para onde a peça roda.
            void Seen(string view, bool all6)
            {
                int own = 0;
                foreach (var a in r.arrows)
                {
                    Vector3 s = cam.WorldToScreenPoint(a.t.TransformPoint(a.line[a.line.Count / 2]));
                    bool inside = s.z > 0 && s.x > 8 && s.y > 8 && s.x < Screen.width - 8 && s.y < Screen.height - 8;
                    var under = inside ? ui.panel.Pick(RuntimePanelUtils.ScreenToPanel(ui.panel, new Vector2(s.x, Screen.height - s.y))) : null;
                    bool mine = inside && under == null && r.Pick(s) == a;
                    if (mine) own++;
                    else if (all6) fail($"vista {view}: a seta {a.name} não se apanha ({(inside ? under != null ? "debaixo do painel" : "outra seta por cima" : "fora do ecrã")})");
                }
                Debug.Log($"[Tapete] Rodar, vista {view}: {own} setas à mão");
            }
            Seen("do início", true);
            for (int i = 0; i < r.arrows.Count; i++)
                for (int j = i + 1; j < r.arrows.Count; j++)
                    if (Vector2.Distance(r.Screen2(r.arrows[i]), r.Screen2(r.arrows[j])) < 40 * Screen.height / 900f) fail($"as setas {r.arrows[i].name} e {r.arrows[j].name} ficam em cima uma da outra");
            if (r.Pick(cam.WorldToScreenPoint(r.Part.position)) != null) fail("clicar no meio da peça apanha uma seta");
            if (r.Click(new Vector2(6, 6)) || r.Busy) fail("um clique fora das setas rodou a peça");

            // Um clique em cada seta, com cada peça.
            for (int piece = 0; piece < RotateBench.Pieces.Length; piece++)
            {
                r.Choose(piece);
                yield return null;
                var start = r.Shape;
                Vector3 startMiddle = Middle(start.Mesh, p => p);
                if (piece == 0 && (Mathf.Abs(start.size.x - 0.56f) > 0.001f || Mathf.Abs(start.size.y - 0.4f) > 0.001f || Mathf.Abs(start.size.z - 0.49f) > 0.001f)) fail($"o bloco não tem 56 × 49 × 40 cm: {start.size}");
                if (piece == 0 && startMiddle.magnitude < 0.002f) fail("o bloco ficou sem os furos");
                foreach (var a in r.arrows)
                {
                    string what = $"{RotateBench.Pieces[piece]}, seta {a.name}";
                    var before = r.Shape;
                    Vector3 axis = Axis(a.axis) * a.sign, size = before.size;
                    Vector3 want = a.axis == 0 ? new Vector3(size.x, size.z, size.y) : a.axis == 1 ? new Vector3(size.z, size.y, size.x) : new Vector3(size.y, size.x, size.z);
                    // A ponta da seta vai para onde a peça vai.
                    int mid = a.line.Count / 2;
                    Vector3 here = a.t.TransformPoint(a.line[mid]), ahead = a.t.TransformPoint(a.line[mid + 1]), c = r.Part.position;
                    Vector3 carried = c + r.machine.rotation * (Quaternion.AngleAxis(8, axis) * (Quaternion.Inverse(r.machine.rotation) * (here - c)));
                    if (Vector3.Dot((carried - here).normalized, (ahead - here).normalized) < 0.9f) fail($"{what}: a seta aponta para um lado e a peça roda para outro");

                    Vector3 turnedMiddle = Middle(before.Mesh, p => Quaternion.AngleAxis(RotateBench.Quarter, axis) * p);
                    if (!r.Click(r.Screen2(a))) { fail($"{what}: o clique não rodou"); continue; }
                    if (!r.Busy) fail($"{what}: não começou a rodar");
                    float most = 0, low = float.MaxValue, off = 0;
                    int frames = 0;
                    Vector3 last = default;
                    while (r.Busy)
                    {
                        yield return null;
                        if (!r.Busy) break;
                        frames++;
                        r.Part.localRotation.ToAngleAxis(out float angle, out Vector3 around);
                        most = Mathf.Max(most, angle);
                        if (angle > 20 && angle < 70) off = Mathf.Max(off, Vector3.Angle(around, axis));
                        low = Mathf.Min(low, r.Lowest() - r.Table);
                        last = Middle(before.Mesh, r.Part.TransformPoint);
                        foreach (var x in r.arrows) if (x.skin.gameObject.activeInHierarchy) { fail($"{what}: as setas ficam à vista com a garra a trabalhar"); break; }
                    }
                    Vector3 landed = Middle(r.Shape.Mesh, r.Part.TransformPoint);
                    if (frames < 12) fail($"{what}: a volta só teve {frames} imagens");
                    if (most < 80) fail($"{what}: só se viu rodar {most:0}°");
                    if (off > 2) fail($"{what}: rodou à volta de outro eixo ({off:0}° ao lado)");
                    if (low < -0.002f) fail($"{what}: a peça entrou {-low * 100:0.0} cm na mesa");
                    if ((landed - last).magnitude > 0.03f) fail($"{what}: a peça salta {(landed - last).magnitude * 100:0.0} cm no fim da volta");
                    if ((r.Shape.size - want).magnitude > 0.001f) fail($"{what}: ficou com {r.Shape.size} em vez de {want}");
                    if ((Middle(r.Shape.Mesh, p => p) - turnedMiddle).magnitude > 0.002f) fail($"{what}: a peça ficou virada para outro lado");
                    if (Quaternion.Angle(r.Part.localRotation, Quaternion.identity) > 0.01f) fail($"{what}: a peça ficou torta");
                    if (Mathf.Abs(r.Lowest() - r.Table) > 0.001f) fail($"{what}: a peça ficou a {(r.Lowest() - r.Table) * 100:0.0} cm da mesa");
                    Debug.Log($"[Tapete] Rodar, {what}: {frames} imagens, viu-se {most:0}°, ponto mais baixo {low * 100:0.0} cm, salto no fim {(landed - last).magnitude * 100:0.0} cm");
                    yield return null;
                    Seen(what, false);
                }
                // As seis voltas anulam-se duas a duas.
                if (r.Clicks != 6) fail($"{RotateBench.Pieces[piece]}: contou {r.Clicks} cliques em vez de 6");
                if (r.Steps().Count != 0) fail($"{RotateBench.Pieces[piece]}: seis voltas que se anulam deixaram {r.Steps().Count} passos");
                if ((r.Shape.size - start.size).magnitude > 0.001f || (Middle(r.Shape.Mesh, p => p) - startMiddle).magnitude > 0.002f) fail($"{RotateBench.Pieces[piece]}: depois de seis voltas que se anulam não ficou como chegou");
            }

            // Passos e desfazer, com o bloco.
            IEnumerator Wait() { while (r.Busy) yield return null; yield return null; }
            r.Choose(0);
            var first = r.Shape;
            Vector3 firstMiddle = Middle(first.Mesh, p => p);
            Time.timeScale = 3;
            for (int i = 1; i <= 4; i++)
            {
                r.Turn(0, 1, true);
                yield return Wait();
                var l = r.Steps();
                int angle = i == 1 ? 90 : i == 2 ? 180 : -90;
                if (i < 4 ? l.Count != 1 || l[0] != (0, angle) : l.Count != 0) fail($"{i} voltas para a frente não dão o passo certo");
            }
            r.Choose(0);
            r.Turn(0, 1, true);
            yield return Wait();
            r.Turn(1, -1, true);
            yield return Wait();
            r.Turn(2, 1, true);
            yield return Wait();
            var three = r.Steps();
            if (three.Count != 3 || three[0] != (0, 90) || three[1] != (1, -90) || three[2] != (2, 90)) fail("três voltas em eixos diferentes não dão três passos");
            // O mesmo pelas contas do jogo, passo a passo.
            var game = first;
            foreach (var (axis, angle) in three) game = Processor.Apply(game, new ToolStep { type = ToolType.Rotador, axis = axis, angle = angle }).main;
            if ((game.size - r.Shape.size).magnitude > 0.001f || (Middle(game.Mesh, p => p) - Middle(r.Shape.Mesh, p => p)).magnitude > 0.002f) fail("os passos do painel não dão a peça que se vê");
            for (int i = 0; i < 3; i++)
            {
                if (!r.Undo()) fail("desfazer não desfez");
                yield return Wait();
            }
            if (r.Undo()) fail("desfez sem haver nada para desfazer");
            if (r.Clicks != 0 || (r.Shape.size - first.size).magnitude > 0.001f || (Middle(r.Shape.Mesh, p => p) - firstMiddle).magnitude > 0.002f) fail("desfazer as três voltas não devolveu a peça");
            Time.timeScale = 1;

            // A meio de uma volta, para a imagem.
            r.Turn(2, -1, true);
            yield return new WaitForSeconds(RotateBench.Seconds * 0.55f);
            yield return Shot("meio");
            yield return Wait();
            r.Reset();

            // De trás, de lado e de cima: as seis setas ficam paradas, as de girar também.
            var places = r.arrows.ConvertAll(a => a.t.TransformPoint(a.line[a.line.Count / 2]));
            foreach (var (name, yaw, pitch) in new[] { ("de trás", 200f, 20f), ("de lado", 95f, 10f), ("de cima", -30f, 70f) })
            {
                r.Peek(yaw, pitch, 2.5f);
                yield return null;
                yield return null;
                Seen(name, name == "de cima");
                for (int i = 0; i < r.arrows.Count; i++)
                {
                    var a = r.arrows[i];
                    if ((a.t.TransformPoint(a.line[a.line.Count / 2]) - places[i]).magnitude > 0.001f) fail($"vista {name}: a seta {a.name} saiu do sítio");
                }
                if (name == "de trás") yield return Shot("tras");
                if (name == "de cima") yield return Shot("cima");
            }
            r.Look(true);
            yield return null;

            // O painel.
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

            b.Look(RealBeltBench.View.Geral);
            if (r.On) fail("o rodar ficou aberto noutra vista");
            yield return null;
            bool button = false;
            foreach (var x in ui.Query<Button>().ToList())
                if (x.text == "Rodar")
                {
                    var rect = x.worldBound;
                    button |= rect.width > 0 && rect.yMax <= ui.worldBound.yMax + 0.5f && rect.xMax <= ui.worldBound.xMax;
                }
            if (!button) fail("o botão do rodar não se vê no painel do mapa");
            yield return Shot("mapa-menu", true);
        }
    }
}
