using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>O forno novo (-parte forno): nada se atravessa durante o passo, os tempos são os de sempre, e trabalha nos quatro sentidos.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator OvenRules()
        {
            Clean();
            SetMoney(500000);
            G.ResizeWarehouse(18, 30);
            const float S = PartItem.Scale;
            var sand = PartShape.Raw(RawKind.Sand);
            var room = new GameObject("Ensaio do forno").transform;

            // Muitas formas: a caixa, as metades, o prato e a peça nunca se atravessam.
            var shapes = OvenTrial.Shapes.Concat(new[]
            {
                ("mais pequena", new ToolStep { type = ToolType.Molde, profile = TurnProfile.Cilindro, size = Vector3.one * 0.05f }), ("maior", new ToolStep { type = ToolType.Molde, profile = TurnProfile.Bloco, size = Vector3.one }),
                ("esfera grande", new ToolStep { type = ToolType.Molde, profile = TurnProfile.Esfera, size = Vector3.one }), ("cone", new ToolStep { type = ToolType.Molde, profile = TurnProfile.Cone, tip = 0.1f, size = new Vector3(0.9f, 1, 0.9f) }),
                ("chapa", new ToolStep { type = ToolType.Molde, profile = TurnProfile.Bloco, size = new Vector3(1, 0.1f, 1) })
            }).ToArray();
            string bad = "";
            float slow = 0, first = 0, belowTop = 0;
            float most = 0;
            foreach (bool pass in new[] { false, true })
            foreach (var (called, form) in shapes)
            {
                var s = form.Clone();
                s.through = pass;
                string name = called + (pass ? " a passar" : "");
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var tv = new ToolVisual(s, room);
                float ms = (float)clock.Elapsed.TotalMilliseconds;
                if (first == 0) first = ms; else if (!pass) slow = Mathf.Max(slow, ms);
                var o = tv.oven;
                var f = o.Form;
                var glass = Processor.Apply(sand, s).main;
                float edge = 0;
                for (int i = 0; i <= 400; i++)
                {
                    float u = i / 400f;
                    tv.Pose(sand, u, null);
                    bool made = u >= 0.5f;
                    var part = made ? glass : sand;
                    Vector3 at = o.Place(part, u, made), half = part.size * (S / 2);
                    // No de passar o tapete anda para a frente, e a peça afasta-se do molde de lado.
                    if (pass) at = new Vector3(at.z, at.y, -at.x);
                    if (pass && !made) continue;
                    for (int k = 0; k < 2; k++)
                    {
                        float low = BeltPath.Top + 0.0095f + o.Car(k).localPosition.y, open = Mathf.Abs(o.Block(k).localPosition.z);
                        belowTop = Mathf.Max(belowTop, low + f.top);
                        // A caixa só pode estar debaixo de uma metade se ela estiver mais alta.
                        if (!made && at.x > -half.x - f.hx && at.y + half.y > low + 0.001f) bad += $"{name}: a caixa bate no molde a {u:0.00}; ";
                        if (made)
                        {
                            float top = Mathf.Min(at.y + half.y, low + f.top), side = k * 2 - 1;
                            for (float y = low + 0.002f; y < top - 0.002f; y += 0.01f)
                            {
                                // A cavidade desta metade, à altura y, contra o raio da peça a essa altura.
                                float py = y - (at.y - half.y), cy = Mathf.Min(y - low, f.h);
                                if (py < 0 || py > f.h) continue;
                                float d = (at.z - side * open) * side;
                                float over = f.box ? d : OverBy(f.Radius(py) - MoldForm.Slack, f.Cavity(cy), d);
                                if (over > 0.004f) { bad += $"{name}: a peça atravessa o molde {over:0.000} a {u:0.000}; "; y = 9; }
                            }
                        }
                    }
                    if (o.Dish.localPosition.x > -0.87f && !made && at.x < -0.02f && at.y - half.y < BeltPath.Top + 0.0085f && u > 0.1f) bad += $"{name}: o prato bate na caixa a {u:0.00}; ";
                    if (bad.Length > 600) break;
                    edge = Mathf.Max(edge, Mathf.Abs(at.z) + half.z);
                }
                if (pass) most = Mathf.Max(most, edge);
                if (pass && edge > 0.465f) bad += $"{name}: a peça chega a {edge:0.000} do meio e bate na proteção; ";
                Vector3 end = o.Place(glass, 1, true);
                if (Mathf.Abs(end.z) > 1e-4f || Mathf.Abs(end.y - ToolVisual.Center(glass).y) > 1e-4f) bad += $"{name}: não acaba no meio do tapete ({end}); ";
                if (!o.Car(0).localPosition.y.Equals(o.Car(1).localPosition.y) || o.Car(0).localPosition.y < glass.size.y * S) bad += $"{name}: o molde não sobe o bastante; ";
                Kit.DestroyTree(tv.root);
            }
            Check(bad == "", $"{shapes.Length} formas nos dois fornos: a caixa, o prato, as metades e a peça nunca se atravessam (no de passar, a peça chega a {most:0.000} m do meio). " + bad);
            Debug.Log($"[Jogo] certo: o primeiro forno demora {first:0} ms a montar e um molde novo {slow:0} ms; o molde sobe até {belowTop:0.00} m");

            var bp = OvenTrial.Make("alto", OvenTrial.Shapes[0].step, 2);
            var body = MachineModel.Body(bp, room);
            float high = body.GetComponentsInChildren<MeshFilter>().Max(f => f.sharedMesh.bounds.max.y);
            Check(high < Lift.LevelHeight, $"cabe debaixo do nível de cima: {high:0.00} m em {Lift.LevelHeight:0.00}");
            // Parado, nada sai das duas células do forno.
            var still = new ToolVisual(OvenTrial.Shapes[0].step, room);
            string away = "";
            foreach (var r in still.root.GetComponentsInChildren<MeshRenderer>())
                if (r.enabled && r.gameObject.activeInHierarchy && (r.bounds.min.x < -1.52f || r.bounds.max.x > 0.52f || Mathf.Abs(r.bounds.center.z) + r.bounds.extents.z > 0.52f || r.bounds.min.y < 0)) away += r.transform.parent.name + " " + r.bounds + "; ";
            Check(away == "", "parado, nada sai das duas células. " + away);
            Kit.DestroyTree(still.root);
            var w = Oven.Weight();
            Debug.Log($"[Jogo] certo: partes do forno: {w.near} triângulos de perto e {w.far} ao longe");
            Object.Destroy(room.gameObject);

            // Os moldes que ninguém usa apagam-se, e o tempo é o de sempre.
            string wrong = "";
            for (int n = 0; n < 4; n++)
            {
                var b = OvenTrial.Make(OvenTrial.Shapes[n].name, OvenTrial.Shapes[n].step, n);
                var m = G.PlaceMachine(b, C(9, 15), n);
                G.PlaceBin(m.OutCell(0), 0);
                PartShape last = null;
                float t = 0;
                for (int again = 1; again <= 2; again++)
                {
                    Give(m, m.center, n, new PartItem(sand, G.world));
                    t = 0;
                    yield return Run(10, () => m.Core.Processed == again, () => { t += Step; if (m.LastOut(m.OutCell(0)) is PartShape s) last = s; });
                    if (m.Core.Processed != again) wrong += $"{b.name}: não acabou; ";
                    yield return Run(1.5f, null, () => { if (m.LastOut(m.OutCell(0)) is PartShape s) last = s; });
                }
                if (last == null || last.substance != Substance.Vidro || Mathf.Abs(last.volume - Processor.Apply(sand, b.steps[0]).main.volume) > 1e-4f) wrong += $"{b.name}: saiu {last?.substance}; ";
                if (Mathf.Abs(t - (2.4f + 0.3125f)) > 0.05f) wrong += $"{b.name}: demorou {t:0.00} s; ";
                G.RemoveThings(new[] { G.grid[m.OutCell(0)], (Entity)m });
            }
            Check(wrong == "", "nos quatro sentidos, cada caixa de areia dá uma peça em 2,7 s, como antes. " + wrong);

            // Uma peça que não é areia passa sem ser tocada.
            var odd = G.PlaceMachine(OvenTrial.Make("Copo", OvenTrial.Shapes[0].step, 0), C(9, 15), 1);
            G.PlaceBin(odd.OutCell(0), 0);
            var cube = Raw(RawForm.Cubo, Substance.Madeira);
            Give(odd, odd.center, 1, new PartItem(cube, G.world));
            PartShape went = null;
            yield return Run(8, () => odd.Core.Processed == 1, null);
            yield return Run(1, null, () => { if (odd.LastOut(odd.OutCell(0)) is PartShape s) went = s; });
            Check(odd.Core.Processed == 1 && went != null && went.substance == Substance.Madeira && went.volume == cube.volume, "um cubo de madeira passa pelo forno sem ser tocado");
            G.RemoveThings(new[] { G.grid[odd.OutCell(0)], (Entity)odd });

            G.warehouse.Endless = true;
            var trial = OvenTrial.Build(G);
            float all = 0;
            yield return Run(300, () => trial.All(m => m.Core.Processed > 2), () => all += Step);
            Check(trial.All(m => m.Core.Processed > 2), $"a fábrica de ensaio trabalha nas quatro linhas em {all:0} s: " + string.Join(" ", trial.Select(m => m.Core.Processed)));
        }

        /// <summary>Quanto um círculo de raio r, afastado d para dentro desta metade, passa da cavidade de raio c. Só conta o lado da metade.</summary>
        static float OverBy(float r, float c, float d)
        {
            float most = -9;
            for (int i = 0; i <= 24; i++)
            {
                float a = Mathf.PI * i / 24, x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r + d;
                foreach (float q in new[] { z, d - Mathf.Sin(a) * r }) if (q > 0) most = Mathf.Max(most, Mathf.Sqrt(x * x + q * q) - c);
            }
            return most;
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>O forno na Oficina e na fábrica (-parte forno).</summary>
        IEnumerator OvenLook()
        {
            var g = Game.I;
            var w = g.workshop;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            g.ResizeWarehouse(18, 30);
            g.warehouse.Endless = true;
            var all = OvenTrial.Build(g);
            g.simSpeed = 0;
            g.OpenWorkshop(all[1].bp, all[1]);
            yield return Wait(0.8f);
            Check(w.Draft.IsFurnace, "o forno abre na Oficina");
            Shot("forno_oficina");
            yield return Wait(0.2f);
            w.Draft.steps[0].size = new Vector3(0.8f, 0.5f, 0.8f);
            w.Changed(true);
            yield return Wait(0.6f);
            Shot("forno_oficina_outro");
            yield return Wait(0.2f);
            yield return ClickUi("ws-test");
            for (int i = 0; i < 6; i++) { yield return Wait(0.55f); Shot("forno_teste_" + i); }
            g.CloseWorkshop(null);
            yield return Wait(0.4f);
            g.simSpeed = 1;
            g.rig.LookAt(new Vector3(6.1f, 0.9f, 11.4f), 3.6f, 14, 28);
            yield return Until(() => all[1].Core.Processed > 0, 90);
            for (int i = 0; i < 9; i++) { yield return Wait(0.36f); Shot($"forno_garrafa_{i}"); }
            g.rig.LookAt(new Vector3(6.1f, 1.1f, 15.4f), 4, 16, 28);
            for (int i = 0; i < 3; i++) { yield return Wait(0.4f); Shot($"forno_bloco_{i}"); }
            g.rig.LookAt(new Vector3(6.1f, 1, 19.4f), 3.6f, 14, 28);
            yield return Until(() => all[3].Core.Processed > 0, 90);
            for (int i = 0; i < 9; i++) { yield return Wait(0.36f); Shot($"forno_ampulheta_{i}"); }
            g.rig.LookAt(new Vector3(7, 0.8f, 12), 13, 30, 38);
            yield return Wait(0.5f);
            Shot("forno_todos");
            yield return Wait(0.3f);
            Check(all.All(m => m.Core.Processed > 0), "os quatro fornos trabalham: " + string.Join(" ", all.Select(m => m.Core.Processed)));
        }
    }
}
