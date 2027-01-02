using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using Kind = Factory.RealService.Kind;
using State = Factory.RealService.State;
using Target = Factory.RealService.Target;

namespace Factory
{
    /// <summary>
    /// Ensaio da manutenção do braço (-so-manutencao): malhas boas, só as três peças se mexem, nada sai com porcas, largar a
    /// meio, abrir e montar tudo, a correia, o painel, e o que custa a desenhar.
    /// </summary>
    static class ServiceCheck
    {
        static Bounds Around(Transform t)
        {
            var b = new Bounds();
            bool any = false;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) { if (any) b.Encapsulate(r.bounds); else b = r.bounds; any = true; }
            return b;
        }

        /// <summary>A caixa certa, ponto a ponto: a de cima cresce quando a peça está inclinada.</summary>
        static Bounds Tight(Transform t)
        {
            var b = new Bounds();
            bool any = false;
            foreach (var f in t.GetComponentsInChildren<MeshFilter>())
                foreach (var v in f.sharedMesh.vertices) { var p = f.transform.TransformPoint(v); if (any) b.Encapsulate(p); else b = new Bounds(p, Vector3.zero); any = true; }
            return b;
        }

        public static IEnumerator Run(RealBeltBench b, string folder, Action<string> fail)
        {
            var s = b.Service;
            var a = s.arm;
            var cam = Game.I.rig.cam;
            var ui = Game.I.GetComponent<UIDocument>().rootVisualElement;
            b.Show(true);

            IEnumerator Shot(string name, bool menu = false)
            {
                if (folder == null) yield break;
                if (!menu) ui.style.display = DisplayStyle.None;
                yield return null;
                yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"man-{name}.png"));
                yield return new WaitForSeconds(0.2f);
                ui.style.display = DisplayStyle.Flex;
            }
            // Carrega até acontecer, ou desiste ao fim de uns segundos.
            IEnumerator Until(Target g, Func<bool> done, string what)
            {
                float t = 0;
                s.forced = g;
                while (!done() && t < 6) { yield return null; t += Time.deltaTime; }
                s.forced = default;
                yield return null;
                if (t >= 6) fail($"{what}: não aconteceu");
            }

            // Malhas.
            int parts = 0;
            foreach (var f in a.t.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = f.GetComponent<MeshRenderer>();
                string name = $"{f.transform.parent.name}/{f.name}";
                if (!r.sharedMaterial || r.sharedMaterial.shader.name.Contains("Error")) fail($"{name} sem material");
                var (v, n) = (f.sharedMesh.vertices, f.sharedMesh.normals);
                int bad = 0;
                for (int j = 0; j < v.Length; j++) if (float.IsNaN(v[j].x + v[j].y + v[j].z) || Mathf.Abs(n[j].magnitude - 1) > 0.01f) bad++;
                if (bad > 0) fail($"{name} tem {bad} pontos estragados");
                parts++;
            }
            Debug.Log($"[Tapete] Manutenção: {a.Triangles} triângulos, {parts} partes");
            foreach (var o in a.solid)
            {
                var box = Around(o);
                if (box.min.y < RealBeltBench.Stage.y - 0.005f) fail($"{o.name} passa para baixo do chão");
                var still = new List<Transform> { b.Entry.t, b.Rack.t, b.Booth.t, b.Mixer.t, b.Tanks.t, b.Saw.t, b.Control.t, b.Exits[0].t, b.Exits[1].t, b.Exits[2].t };
                still.AddRange(b.Store.racks);
                still.AddRange(b.Store.loads);
                foreach (var x in still) if (box.Intersects(Around(x))) fail($"{o.name} está metido em {x.name}");
            }
            if (Around(a.solid[0]).Intersects(Around(a.solid[1]))) Debug.Log("[Tapete] Manutenção: as caixas do braço e da bancada tocam-se");

            foreach (bool fresh in new[] { false, true })
            {
                b.Light.Use(fresh);
                b.Serve();
                yield return new WaitForSecondsRealtime(0.4f);
                for (int i = 0; i < 60 && !b.Reflected; i++) yield return null;
                foreach (ServiceBench.View v in Enum.GetValues(typeof(ServiceBench.View))) { s.Look(v, true); yield return Shot($"{(fresh ? "nova" : "atual")}-{v}"); }
            }
            if (!s.On) fail("a manutenção não abriu");

            // Com o rato: cada porca acerta-se nela própria, e o resto do braço não faz nada.
            var views = new[] { ServiceBench.View.Ombro, ServiceBench.View.Motor, ServiceBench.View.Punho };
            Target At(Vector3 world) => a.Pick(cam.ScreenPointToRay(cam.WorldToScreenPoint(world)));
            int hidden = 0;
            for (int z = 0; z < RealService.Zones; z++)
            {
                s.Look(views[z], true);
                yield return null;
                for (int i = 0; i < RealService.Studs; i++)
                {
                    // O motor tapa uma ou duas das porcas dele: essas veem-se do outro lado.
                    if (z == RealService.Motor && !a.Seen(4 + i, cam.transform.position)) { hidden++; continue; }
                    var g = At(a.Stud(z * 4 + i).at);
                    if (g.kind != Kind.Nut || g.i != z * 4 + i) fail($"{RealService.Names[z]}: a porca {i + 1} não se apanha com o rato ({g.kind} {g.i})");
                }
                var mid = At(a.Centre(z));
                if (mid.kind != Kind.Part || mid.i != z) fail($"{RealService.Names[z]}: não se apanha com o rato ({mid.kind} {mid.i})");
                if (a.Blocked(mid) == null) fail($"{RealService.Names[z]}: deixa tirar com as porcas postas");
            }
            if (hidden > 2) fail($"o motor tapa {hidden} porcas");
            s.Look(ServiceBench.View.Braço, true);
            yield return null;
            var upper = a.t.Find("Robô/Torre/Braço");
            var fore = a.t.Find("Robô/Torre/Antebraço");
            foreach (var p in new[] { upper.TransformPoint(-0.053f, 0.355f, 0), upper.TransformPoint(-0.053f, 0.5f, 0), fore.TransformPoint(-0.13f, 0, 0), fore.TransformPoint(-0.06f, 0.4f, 0), a.t.TransformPoint(-0.2f, 0.3f, 0) })
                if (At(p).kind != Kind.None) fail("há outra parte do braço que se abre");

            // Uma peça com porcas não sai, por mais que se carregue.
            s.forced = new Target(Kind.Part, 0);
            yield return new WaitForSeconds(0.8f);
            if (a.Pulled(0) > 0 || a.Where(0) != State.On) fail("a tampa do ombro saiu com as porcas postas");
            yield return Shot("presa");
            s.forced = default;

            // Largar a meio deixa a porca a meio, e a peça volta ao sítio.
            s.Look(ServiceBench.View.Ombro, true);
            var one = new Target(Kind.Nut, 1);
            yield return Until(one, () => a.Loose(1) > 0.4f, "desapertar a porca 2");
            float half = a.Loose(1);
            yield return Shot("meio");
            yield return new WaitForSeconds(0.3f);
            if (a.NutAt(1) != State.On || Mathf.Abs(a.Loose(1) - half) > 0.1f) fail("a porca largada a meio mexeu-se");
            yield return Until(one, () => a.NutAt(1) != State.On, "acabar de tirar a porca 2");
            yield return new WaitForSeconds(0.3f);
            yield return Shot("voar");
            for (int i = 0; i < 4; i++) if (i != 1) { int n = i; yield return Until(new Target(Kind.Nut, i), () => a.NutAt(n) == State.Away, $"tirar a porca {i + 1}"); if (i == 0) yield return Shot("duas"); }
            if (a.Blocked(new Target(Kind.Part, 0)) != null) fail("a tampa do ombro continua presa sem porcas");
            yield return Until(new Target(Kind.Part, 0), () => a.Pulled(0) > 0.5f, "puxar a tampa");
            yield return Shot("puxar");
            yield return new WaitForSeconds(0.9f);
            if (a.Pulled(0) > 0 || a.Where(0) != State.On) fail("a tampa largada a meio não voltou ao sítio");
            yield return Until(new Target(Kind.Part, 0), () => a.Where(0) == State.Away, "tirar a tampa do ombro");
            yield return new WaitForSeconds(1.6f);
            yield return Shot("rolamento");
            if (a.Blocked(new Target(Kind.Nut, 0)) == null) fail("deixa pôr uma porca sem a tampa");
            var hole = At(a.Centre(0));
            if (hole.kind != Kind.Part || hole.i != 0) fail("o buraco do ombro não serve para pôr a tampa");

            // Motor.
            s.Look(ServiceBench.View.Motor, true);
            yield return Until(new Target(Kind.Nut, 4), () => a.Loose(4) > 0.35f, "desapertar o motor");
            s.forced = new Target(Kind.Nut, 4);
            yield return Shot("motor-porca");
            for (int k = 0; k < 4; k++)
            {
                // Tira-se sempre uma que se veja: ao fim de duas a vista tem de ter dado a volta.
                int n = -1;
                for (int i = 4; i < 8; i++) if (n < 0 && a.NutAt(i) == State.On && (a.Loose(i) > 0 || a.Seen(i, cam.transform.position))) n = i;
                if (n < 0) { fail($"não se vê nenhuma das {4 - k} porcas que faltam no motor"); for (int i = 4; i < 8; i++) if (a.NutAt(i) == State.On) n = i; }
                yield return Until(new Target(Kind.Nut, n), () => a.NutAt(n) == State.Away, $"tirar a porca {n - 3} do motor");
                yield return new WaitForSeconds(0.8f);
                if (k == 1) yield return Shot("motor-volta");
            }
            yield return Until(new Target(Kind.Part, 1), () => a.Where(1) == State.Flying, "tirar o motor");
            yield return new WaitForSeconds(0.25f);
            yield return Shot("motor-voar");
            yield return new WaitForSeconds(1.5f);
            yield return Shot("acoplamento");

            // Punho e correia.
            s.Look(ServiceBench.View.Punho, true);
            if (a.Blocked(new Target(Kind.Belt, 1)) == null) fail("deixa trocar a correia com a tampa posta");
            yield return Until(new Target(Kind.Nut, 8), () => a.Loose(8) > 0.5f, "desapertar o punho");
            s.forced = new Target(Kind.Nut, 8);
            yield return Shot("punho-porca");
            for (int i = 8; i < 12; i++) { int n = i; yield return Until(new Target(Kind.Nut, i), () => a.NutAt(n) == State.Away, $"tirar a porca {i - 7} do punho"); }
            yield return Until(new Target(Kind.Part, 2), () => a.Where(2) == State.Away, "tirar a tampa do punho");
            yield return new WaitForSeconds(1.6f);
            if (!a.Bare) fail("nem tudo foi para a bancada");
            yield return Shot("correia-gasta");
            var band = At(a.Belts(1).position);
            if (band.kind != Kind.Belt) fail($"a correia não se apanha com o rato ({band.kind})");
            s.Look(ServiceBench.View.Bancada, true);
            yield return Shot("bancada-cheia");
            yield return Shot("bancada-menu", true);
            s.Look(ServiceBench.View.Braço, true);
            yield return Shot("tudo-aberto");

            // Na bancada nada fica metido em nada, nem no tampo.
            var laid = new List<Transform> { a.Pieces(0), a.Pieces(1), a.Pieces(2), a.Belts(0), a.Tool };
            float top = RealBeltBench.Stage.y + RealService.MatTop;
            for (int i = 0; i < 12; i++) laid.Add(a.Nuts(i));
            var boxes = laid.ConvertAll(Tight);
            for (int i = 0; i < laid.Count; i++)
            {
                var x = boxes[i];
                if (x.min.y < top - 0.003f) fail($"{laid[i].name} entra {(top - x.min.y) * 1000:0} mm pelo tampo");
                if (i < 5 && x.min.y > top + 0.006f) fail($"{laid[i].name} fica no ar, {(x.min.y - top) * 1000:0} mm");
                x.Expand(-0.003f);
                for (int j = 0; j < i; j++) if (x.Intersects(boxes[j])) fail($"{laid[i].name} ({i}) está metido em {laid[j].name} ({j})");
            }

            s.Look(ServiceBench.View.Punho, true);
            a.Press(new Target(Kind.Belt, 1));
            yield return new WaitForSeconds(0.5f);
            yield return Shot("correia-troca");
            yield return new WaitForSeconds(1.6f);
            if (a.BeltOn != 0) fail("a correia nova não ficou no braço");
            yield return Shot("correia-nova");

            // Montar uma porca à mão, e depois tudo sozinho, para trás e para a frente.
            yield return Until(new Target(Kind.Part, 2), () => a.Where(2) == State.On && a.Pulled(2) <= 0, "pôr a tampa do punho");
            yield return Until(new Target(Kind.Nut, 9), () => a.NutAt(9) == State.On && a.Loose(9) <= 0, "apertar uma porca do punho");
            if (a.Done != 1) fail($"contou {a.Done} porcas apertadas em vez de 1");
            foreach (bool open in new[] { false, true, false })
            {
                float t = 0;
                a.Run(open);
                do { yield return null; t += Time.deltaTime; } while (a.Auto && t < 60);
                if (open ? !a.Bare : !a.Closed) fail(open ? "não abriu tudo sozinho" : "não montou tudo sozinho");
                Debug.Log($"[Tapete] Manutenção: {(open ? "abrir" : "montar")} tudo levou {t:0.0} s");
            }
            for (int z = 0; z < RealService.Zones; z++) if (a.Holding(z) != 4) fail($"{RealService.Names[z]}: ficou com {a.Holding(z)} porcas");

            // O mesmo com um rato a fingir: segurar numa porca tira-a, largar a meio não, e fora das peças roda a vista.
            var mouse = InputSystem.AddDevice<Mouse>();
            s.fake = mouse;
            s.Look(ServiceBench.View.Ombro, true);
            yield return null;
            void Move(Vector2 p, Vector2 by, bool down) => InputSystem.QueueStateEvent(mouse, new MouseState { position = p, delta = by }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, down));
            Vector2 spot = cam.WorldToScreenPoint(a.Stud(1).at);
            Move(spot, default, false);
            for (int i = 0; i < 3; i++) yield return null;
            if (s.Over.kind != Kind.Nut || s.Over.i != 1) fail($"o rato não vê a porca ({s.Over.kind} {s.Over.i})");
            yield return Shot("rato", true);
            Move(spot, default, true);
            yield return new WaitForSeconds(0.7f);
            Move(spot, default, false);
            yield return new WaitForSeconds(0.2f);
            if (a.NutAt(1) != State.On || a.Loose(1) <= 0.05f) fail($"largar o rato a meio: a porca ficou {a.NutAt(1)}, {a.Loose(1):0.00}");
            spot = cam.WorldToScreenPoint(a.Stud(1).at);
            Move(spot, default, true);
            yield return new WaitForSeconds(2.2f);
            Move(spot, default, false);
            yield return null;
            if (a.NutAt(1) != State.Away) fail("segurar o rato não tirou a porca");
            var before = cam.transform.rotation;
            Move(new Vector2(200, 200), default, true);
            yield return null;
            yield return null;
            for (int i = 0; i < 10; i++) { Move(new Vector2(200 + i * 10, 200), new Vector2(10, 0), true); yield return null; }
            Move(new Vector2(300, 200), default, false);
            yield return new WaitForSeconds(0.4f);
            if (Quaternion.Angle(before, cam.transform.rotation) < 5) fail("arrastar fora das peças não roda a vista");
            s.fake = null;
            InputSystem.RemoveDevice(mouse);
            a.Run(false);
            for (float t = 0; a.Auto && t < 20; t += Time.deltaTime) yield return null;
            if (!a.Closed) fail("depois do rato não ficou tudo montado");

            // Painel.
            s.Look(ServiceBench.View.Braço, true);
            for (int i = 0; i < 4; i++) yield return null;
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
            if (seen != 8) fail($"veem-se {seen} botões em vez de 8");
            yield return Shot("menu", true);
            s.Show(new Target(Kind.Nut, 0));
            b.Look(RealBeltBench.View.Geral);
            if (s.On) fail("a manutenção ficou aberta noutra vista");
            for (int i = 0; i < 4; i++) yield return null;
            yield return Shot("geral", true);

            FrameLimit.Set(false);
            for (int which = 0; which < 3; which++)
            {
                if (which == 0) b.Look(RealBeltBench.View.Geral); else { b.Serve(); s.Look(which == 1 ? ServiceBench.View.Braço : ServiceBench.View.Ombro, true); }
                var spent = new[] { new List<float>(), new List<float>() };
                for (int turn = 0; turn < 8; turn++)
                {
                    a.t.gameObject.SetActive(turn % 2 == 1);
                    for (int i = 0; i < 90; i++) { yield return null; if (i > 14) spent[turn % 2].Add(Time.unscaledDeltaTime * 1000); }
                }
                foreach (var l in spent) l.Sort();
                float x = spent[0][spent[0].Count / 2], y = spent[1][spent[1].Count / 2];
                Debug.Log($"[Tapete] Manutenção, {new[] { "Geral", "Braço", "Ombro" }[which]} a {Screen.width}x{Screen.height}: sem {x:0.0} ms ({1000 / x:0} FPS), com {y:0.0} ms ({1000 / y:0} FPS)");
            }
            b.Look(RealBeltBench.View.Geral);
        }
    }
}
