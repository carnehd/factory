using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Key = Factory.ForkliftConsole.Key;

namespace Factory.Dev
{
    /// <summary>
    /// Ensaio das seis empilhadoras da zona de testes: modelos, trabalho sozinhas, condução à mão, botões e ecrã. Corre com o
    /// do tapete (RealBeltCheck), ou só ele com -so-empilhadoras.
    /// </summary>
    static class DriveCheck
    {
        public static IEnumerator Run(RealBeltBench b, string folder, Action<string> fail)
        {
            b.Show(true);
            var d = b.Drive;
            var yard = d.yard;
            IEnumerator Shot(string name)
            {
                for (int i = 0; i < 4; i++) yield return null;
                if (folder == null) yield break;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
                yield return new WaitForSeconds(0.2f);
            }

            // ---------- Modelos ----------
            foreach (var r in yard.t.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name is "Luz" or "Ecrã") continue;
                var m = r.sharedMaterial;
                bool wood = r.name.StartsWith("Madeira");
                if (!m || !m.shader.isSupported || m.shader.name != (wood ? "Factory/Wood" : "Factory/Surface") || !wood && !m.GetTexture("_Detail")) fail($"material errado em {r.name} de {r.transform.parent.name}");
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                var (v, n) = (mesh.vertices, mesh.normals);
                for (int i = 0; i < v.Length; i++)
                {
                    if (!(v[i].sqrMagnitude < 1e4f) || Mathf.Abs(n[i].magnitude - 1) > 0.01f) { fail($"{r.name} de {r.transform.parent.name}: ponto ou normal inválidos"); break; }
                    float y = r.transform.TransformPoint(v[i]).y - RealBeltBench.Stage.y;
                    if (y < -0.0015f) { fail($"{r.name} de {r.transform.parent.name}: {-y * 100:0.0} cm abaixo do chão"); break; }
                }
            }
            string sum = "";
            foreach (var k in yard.trucks)
            {
                Vector3 lo = Vector3.one * 99, hi = -lo;
                foreach (var r in k.model.t.GetComponentsInChildren<MeshRenderer>(true))
                    foreach (var v in r.GetComponent<MeshFilter>().sharedMesh.vertices) { var p = k.model.t.InverseTransformPoint(r.transform.TransformPoint(v)); lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
                var s = k.model.spec;
                float half = k.model.kind == ForkliftKind.Corredor ? 0.76f : s.half;
                if (-lo.x > half + 0.06f || hi.x > half + 0.06f || lo.z < s.rear - 0.05f) fail($"{s.name}: maior do que o que conta para as pancadas: {lo} a {hi}");
                sum += $" {s.name} {k.model.Triangles} triângulos em {k.model.t.GetComponentsInChildren<MeshRenderer>(true).Length} malhas, {hi.x - lo.x:0.00} x {hi.z - lo.z:0.00} x {hi.y:0.00} m;";
            }
            Debug.Log("[Tapete] Empilhadoras:" + sum);
            for (int i = 0; i < 6; i++) { d.Look(i); yield return Shot($"emp-{i}-fora"); }

            // ---------- Sozinhas ----------
            float time = 0;
            var first = new float[6];
            var shown = new bool[6];
            for (int i = 0; time < 420 && yard.trucks.Exists(t => t.Trips < 4); i++)
            {
                b.Tick(0.04f);
                time += 0.04f;
                for (int k = 0; k < 6; k++)
                {
                    var t = yard.trucks[k];
                    if (first[k] == 0 && t.Trips > 0) first[k] = time;
                    if (folder != null && !shown[k] && t.Carried != null && t.Lift > Mathf.Min(1, t.model.spec.carry)) { shown[k] = true; d.Look(k); yield return Shot($"emp-{k}-auto"); }
                }
                if (i % 60 == 0) yield return null;
            }
            sum = "";
            foreach (var t in yard.trucks)
            {
                if (t.Trips < 4) fail($"{t.model.spec.name} só fez {t.Trips} viagens em {time:0} s; está em {t.at}, virada a {t.yaw:0}, garfos a {t.Lift:0.00}: {t.Doing}");
                if (t.Bumps > 0) fail($"{t.model.spec.name} bateu {t.Bumps} vezes sozinha, agora em {t.at}");
                sum += $" {t.model.spec.name} {t.Trips} ({first[yard.trucks.IndexOf(t)]:0} s a primeira);";
            }
            foreach (var l in yard.loads) if (l.by == null && Mathf.Abs(l.at.y - yard.Support(l.at)) > 0.005f) fail($"{l.name} ficou no ar, a {l.at.y:0.00}");
            Debug.Log($"[Tapete] Sozinhas em {time:0} s:{sum}");

            // ---------- À mão ----------
            foreach (var t in yard.trucks) t.SetAuto(false);
            for (int i = 0; i < 6; i++)
            {
                var t = yard.trucks[i];
                string name = t.model.spec.name;
                for (int k = 0; k < 400 && t.Carried != null; k++) { t.hands = new ForkliftDriver.Controls { lift = -1, extra = t.Carried.drum && t.Carried.at.y < 0.02f ? -1 : 0 }; b.Tick(0.04f); }
                t.hands = default;
                var load = yard.loads[yard.loads.Count - 6 + i];
                if (load.by != null) { fail($"{name}: não largou a carga"); continue; }
                for (int k = 0; k < 200 && t.model.kind == ForkliftKind.Corredor && Mathf.Abs(t.Extra) > 0.01f; k++) { t.hands = new ForkliftDriver.Controls { extra = -Mathf.Clamp(t.Extra * 20, -1, 1) }; b.Tick(0.04f); }
                t.hands = default;
                (load.at, load.yaw) = (new Vector3(yard.LaneX(i), 0, -27.9f), 180);
                load.Put();
                (t.at, t.yaw) = (load.at + new Vector3(0.07f, 0, t.model.Hold(0, t.Extra).at.z + 1.5f), 182);
                d.Enter(i);
                if (!d.Seated || t.Auto) fail($"{name}: não passou a manual");
                IEnumerator Do(ForkliftDriver.Controls c, int ticks, Func<bool> until)
                {
                    d.forced = c;
                    for (int k = 0; k < ticks && !until(); k++) { b.Tick(0.04f); if (k % 60 == 0) yield return null; }
                    d.forced = default(ForkliftDriver.Controls);
                }
                b.Tick(0.04f);
                d.Glance(0, 0);
                yield return Shot($"emp-{i}-dentro");
                d.Glance(0, 0, 0.6f);
                b.Tick(0.001f);

                // Todos os botões do posto se veem e o rato acerta neles.
                var con = t.model.Console;
                string lost = "";
                foreach (Key key in Enum.GetValues(typeof(Key)))
                {
                    if (key == Key.Nenhum) continue;
                    d.Glance(0, 0);
                    b.Tick(0.001f);
                    var cam = Game.I.rig.cam;
                    Vector3 p = con.Where(key), s = cam.WorldToViewportPoint(p);
                    if (s.z < 0 || s.x < 0 || s.x > 1 || s.y < 0 || s.y > 1) lost += $" {key} ({s.x:0.00}, {s.y:0.00})";
                    var got = con.Pick(new Ray(cam.transform.position, p - cam.transform.position));
                    if (got != key) fail($"{name}: o rato em {key} carrega em {got}");
                }
                if (lost != "") fail($"{name}: sem olhar à volta não se vê{lost}");
                var look = Quaternion.LookRotation(Quaternion.Inverse(t.model.t.rotation) * (con.t.position - Game.I.rig.cam.transform.position)).eulerAngles;
                d.Glance(Mathf.DeltaAngle(0, look.y), Mathf.DeltaAngle(0, look.x) - DriveBench.Down, 0.5f);
                b.Tick(0.001f);
                yield return Shot($"emp-{i}-ecra");
                d.Glance(0, 0);
                d.Click(Key.Modo);
                if (!t.Auto) fail($"{name}: o botão do modo não liga o automático");
                d.Click(Key.Manual);
                if (t.Auto) fail($"{name}: o ecrã não passa a manual");
                d.Click(Key.Luzes);
                if (!t.Lights) fail($"{name}: as luzes não ligam");
                d.Click(Key.Rápida);
                if (t.Gear != 2) fail($"{name}: a rapidez não muda");
                d.Click(Key.Emergência);
                Vector3 was = t.at;
                yield return Do(new ForkliftDriver.Controls { go = 1 }, 25, () => false);
                if ((t.at - was).magnitude > 0.001f) fail($"{name}: anda com a emergência carregada");
                d.Click(Key.Emergência);
                d.Click(Key.Lenta);

                // Mete os garfos, levanta, recua, pousa noutro sítio e sai.
                bool drum = load.drum;
                yield return Do(new ForkliftDriver.Controls { lift = -1 }, 900, () => t.Lift <= t.model.spec.low + 0.001f);
                int hits = t.Bumps;
                was = t.at;
                yield return Do(new ForkliftDriver.Controls { go = 1 }, 400, () => Mathf.Abs(t.model.Hold(0, t.Extra).at.z - (t.at - load.at).z) < (drum ? 0.04f : 0.14f));
                if (!drum && Mathf.Abs(Mathf.DeltaAngle(t.yaw, 180)) > 1.5f) fail($"{name}: a ajuda não endireitou: {t.yaw:0.0}");
                yield return Do(default, 30, () => false);
                yield return Do(new ForkliftDriver.Controls { lift = drum ? 0 : 1, extra = drum ? 1 : 0 }, 200, () => t.Carried != null);
                if (t.Carried != load) { fail($"{name}: à mão não apanhou a carga; está em {t.at}, garfos a {t.Lift:0.00}, pancadas {t.Bumps - hits}"); d.Leave(); continue; }
                yield return Do(new ForkliftDriver.Controls { lift = 1 }, 60, () => load.at.y > 0.1f);
                yield return Shot($"emp-{i}-carga");
                yield return Do(new ForkliftDriver.Controls { go = -1 }, 120, () => t.at.z > was.z + 0.5f);
                yield return Do(default, 30, () => false);
                if ((load.at - t.at).magnitude > 3) fail($"{name}: a carga ficou para trás");
                yield return Do(new ForkliftDriver.Controls { lift = -1 }, 200, () => load.at.y < 0.002f);
                yield return Do(new ForkliftDriver.Controls { lift = drum ? 0 : -1, extra = drum ? -1 : 0 }, 60, () => t.Carried == null);
                if (t.Carried != null || load.at.y > 0.002f) fail($"{name}: não pousou a carga");
                if (drum) yield return Do(new ForkliftDriver.Controls { extra = -1 }, 60, () => t.Extra <= 0);
                was = load.at;
                yield return Do(new ForkliftDriver.Controls { go = -1 }, 120, () => t.at.z > load.at.z + t.model.spec.load + 1.6f);
                if ((load.at - was).magnitude > 0.001f) fail($"{name}: levou a carga atrás dela");

                // Virar: com D para a frente roda para a direita. E nunca atravessa a parede.
                float yaw = t.yaw;
                yield return Do(new ForkliftDriver.Controls { go = 1, turn = 1 }, 30, () => false);
                if (Mathf.DeltaAngle(yaw, t.yaw) < 5) fail($"{name}: não vira para a direita: {Mathf.DeltaAngle(yaw, t.yaw):0.0}");
                (t.at, t.yaw) = (new Vector3(i < 3 ? yard.LaneX(0) : yard.LaneX(5), 0, -14.5f), i < 3 ? 250 : 110);
                d.Click(Key.Rápida);
                hits = t.Bumps;
                yield return Do(new ForkliftDriver.Controls { go = 1 }, 150, () => t.Bumps > hits);
                if (t.Bumps == hits) fail($"{name}: passou pela parede, está em {t.at}");
                float before = t.Speed;
                yield return Do(new ForkliftDriver.Controls { go = -1 }, 40, () => false);
                if (t.Speed > -0.1f) fail($"{name}: ficou presa à parede");
                d.Click(Key.Fora);
                b.Tick(0.04f);
                if (i == 0) yield return Shot("emp-fora-conduzir");
                d.Click(Key.Sair);
                if (d.Seated || Mathf.Abs(Game.I.rig.cam.fieldOfView - 34) > 0.01f || t.Lights) fail($"{name}: sair não deixa tudo como estava");
                d.forced = null;
                (t.at, t.yaw) = (new Vector3(yard.LaneX(i), 0, -23.2f), 180);
                t.Press(Key.Média);
            }
            // Uma emergência a meio, e todas voltam ao trabalho sozinhas, com as cargas onde ficaram.
            yard.trucks[0].Press(Key.Emergência);
            d.AllAuto();
            var done = new int[6];
            for (int i = 0; i < 6; i++) done[i] = yard.trucks[i].Trips;
            time = 0;
            for (int i = 0; time < 300 && yard.trucks.Exists(t => t.Trips < done[yard.trucks.IndexOf(t)] + 2); i++) { b.Tick(0.04f); time += 0.04f; if (i % 60 == 0) yield return null; }
            for (int i = 0; i < 6; i++)
            {
                var t = yard.trucks[i];
                if (t.Trips < done[i] + 2) fail($"{t.model.spec.name} não voltou ao trabalho: {t.Doing}, em {t.at}, virada a {t.yaw:0}, garfos a {t.Lift:0.00}, carga em {yard.loads[yard.loads.Count - 6 + i].at}");
            }
            Debug.Log($"[Tapete] De volta ao automático em {time:0} s");

            // ---------- Peso ----------
            FrameLimit.Set(false);
            foreach (var (name, go) in new (string, Action)[] { ("de fora", () => d.Look(0)), ("do posto", () => d.Enter(0)), ("Geral", () => b.Look(RealBeltBench.View.Geral)) })
            {
                go();
                var spent = new[] { new List<float>(), new List<float>() };
                for (int turn = 0; turn < 8; turn++)
                {
                    yard.t.gameObject.SetActive(turn % 2 == 0);
                    for (int i = 0; i < 8; i++) yield return null;
                    for (int i = 0; i < 50; i++) { yield return null; spent[turn % 2].Add(Time.unscaledDeltaTime * 1000); }
                }
                yard.t.gameObject.SetActive(true);
                foreach (var l in spent) l.Sort();
                Debug.Log($"[Tapete] Empilhadoras, vista {name}: {spent[0][20]:0.00} ms por imagem, {spent[1][20]:0.00} sem elas; contas {b.Thinking:0.00} ms");
            }
            if (d.Seated) d.Leave();
            d.AllAuto();
        }
    }
}
