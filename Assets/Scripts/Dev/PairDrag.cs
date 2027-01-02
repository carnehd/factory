using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>
        /// Arrastar a peça de cima na Oficina (-parte arrastarpeca, com um montagens.json na pasta, cópia de um maquinas.json): passa pelas margens, pelos furos e pelos cantos
        /// cortados, e em cada imagem vê se a peça continua debaixo do rato e quanto tempo passou.
        /// </summary>
        IEnumerator PairDrags()
        {
            var g = Game.I;
            var w = g.workshop;
            g.hud.ShowHelp(false);
            w.watch = true;
            // A de mais faces primeiro: é a que mais custa.
            var all = new BlueprintLibrary(System.IO.Path.Combine(folder, "montagens.json")).items.Where(b => b.IsAssembler && b.pair.Count == 2).ToList();
            Check(all.Count > 0, $"há montagens para arrastar ({all.Count})");
            QualitySettings.vSyncCount = 0;
            foreach (var bp in all)
            {
                g.OpenWorkshop(bp);
                yield return Wait(1.2f);
                string Cm(Vector3 v) => $"{v.x * 100:0} × {v.y * 100:0} × {v.z * 100:0}";
                string name = $"{all.IndexOf(bp) + 1}: {Cm(w.PairNow.a.size)} ({w.PairNow.a.polys.Count} faces) com {Cm(w.PairNow.b.size)} ({w.PairNow.b.polys.Count})";
                // "solto": o mesmo movimento sem pegar na peça, para saber quanto engasga o computador sozinho.
                foreach (string key in new[] { null, "eixoX", "eixoZ", "eixoY" })
                {
                    bool free = key == "solto";
                    if (!(w.PullAt(free ? null : key) is Vector2 from)) continue;
                    var step = w.Draft.steps[0];
                    (float a, float b) = (step.shiftA, step.shiftB);
                    yield return MoveTo(from);
                    if (!free) yield return Press(true);
                    Vector2 grab = w.PairOnScreen - at, way = key == null || free ? default : w.PullWay(key);
                    // Uma volta por cima da peça 1 e para lá das margens; nas setas, para um lado e para o outro.
                    float wide = 190, far = 0, leap = 0, worst = 0, total = 0;
                    int frames = 0, slow = 0;
                    Vector2 last = w.PairOnScreen, lastAt = at, older = at;
                    var times = new List<float>();
                    var own = new List<float>();
                    float start = Time.realtimeSinceStartup, lasts = key == null || free ? 4 : 1.6f;
                    string where = "";
                    bool shot = false;
                    while (Time.realtimeSinceStartup - start < lasts)
                    {
                        float k = (Time.realtimeSinceStartup - start) / lasts, t = k * 2 * Mathf.PI;
                        Send(from + (key == null || free ? new Vector2(Mathf.Sin(t * 3) * wide, Mathf.Sin(t * 2) * wide * 0.6f) : way * (Mathf.Sin(t) * 150)));
                        yield return null;
                        times.Add(Time.unscaledDeltaTime * 1000);
                        own.Add(w.Spent);
                        frames++;
                        // O rato do ensaio mexe depois de a imagem estar feita: a peça vê-se onde ele estava na anterior.
                        if (frames < 4) { (last, older, lastAt) = (w.PairOnScreen, lastAt, at); continue; }
                        Vector2 now = w.PairOnScreen;
                        float off = key == null && Mathf.Abs(step.shiftA) < 0.59f && Mathf.Abs(step.shiftB) < 0.59f && (step.face == JointFace.Topo || step.shiftB > 0.01f) ? (now - lastAt - grab).magnitude : 0, jump = (now - last).magnitude - (lastAt - older).magnitude;
                        far = Mathf.Max(far, off);
                        // Subir para passar por cima de uma peça não é um salto: conta só o que passa de 1200 píxeis por segundo.
                        jump -= Mathf.Max(times[^1], times[^2]) * 1.2f;
                        if (jump > leap) (leap, where) = (jump, $"{step.shiftA * 100:0} · {step.shiftB * 100:0}");
                        (last, older, lastAt) = (now, lastAt, at);
                        if (!shot && k > 0.3f) { shot = true; if (key == null) Shot("arrasta" + (all.IndexOf(bp) + 1)); }
                    }
                    times.RemoveRange(0, 3);
                    times.Sort();
                    own.RemoveRange(0, 3);
                    own.Sort();
                    string mine = $"{own.Average():0.0} ms, 99 % {own[own.Count * 99 / 100]:0.0}, pior {own[^1]:0.0}";
                    worst = times[^1]; total = times.Average(); slow = times.Count(x => x > 25);
                    yield return Press(false);
                    yield return Wait(0.5f);
                    if (free)
                    {
                        log.Add($"      {name}, sem pegar: Oficina {mine}; imagem média {total:0.0} ms, 99 % {times[times.Count * 99 / 100]:0.0}, pior {worst:0.0}, {slow} acima de 25 ms em {times.Count}");
                        continue;
                    }
                    string said = $"{name}, {key ?? "livre"}: afasta-se {far:0} px, salta {leap:0} px em {where}; Oficina {mine}; imagem média {total:0.0} ms, 99 % {times[times.Count * 99 / 100]:0.0}, pior {worst:0.0}, {slow} acima de 25 ms em {times.Count}";
                    log.Add("      " + said);
                    Check(w.PairSettled, $"{name}, {key ?? "livre"}: ao largar, desce para o sítio certo");
                    // O tempo entre imagens depende do que mais estiver aberto no computador; o que a Oficina gasta, não.
                    Check(own[own.Count * 99 / 100] < 8, $"sem soluços: {name}, {key ?? "livre"}, Oficina {mine}");
                    Check(leap < 12, "sem saltos: " + said);
                    if (key == null) Check(far < 30, "a peça fica debaixo do rato: " + said);
                    w.PutPair(a, b);
                    yield return Wait(0.3f);
                }
                g.CloseWorkshop(null);
                yield return Wait(0.3f);
            }
        }
    }
}
