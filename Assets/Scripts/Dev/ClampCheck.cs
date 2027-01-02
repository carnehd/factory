using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>O grampo da mesa (-parte grampo): onde serve, quanto poupa, e se a serra e a broca alguma vez lhe tocam.</summary>
    public sealed partial class GameCheck
    {
        internal static ToolStep Slice(float x, float y, float z, float tilt = 0, float yaw = 0) => new ToolStep { type = ToolType.Lamina, tilt = tilt, yaw = yaw, pos = new Vector3(x, y, z), offcut = Offcut.Lixo };
        internal static ToolStep Bore(float tilt, float yaw, float diameter = 0.14f, float y = 0.5f) => new ToolStep { type = ToolType.Broca, tilt = tilt, yaw = yaw, diameter = diameter, pos = new Vector3(0.5f, y, 0.5f) };

        /// <summary>Pontos espalhados pelos triângulos do que se desenha debaixo daqui, no espaço da máquina.</summary>
        static List<Vector3> Dots(Transform under, Transform space)
        {
            // Um ponto por cada 5 mm chega, e poupa contar mil vezes o mesmo parafuso.
            var dots = new Dictionary<Vector3Int, Vector3>();
            void Add(Vector3 p) { var k = Vector3Int.FloorToInt(p / 0.005f); if (!dots.ContainsKey(k)) dots[k] = p; }
            foreach (var f in under.GetComponentsInChildren<MeshFilter>())
            {
                if (!f.sharedMesh || f.sharedMesh.name.EndsWith("sombra")) continue;
                var v = f.sharedMesh.vertices.Select(p => space.InverseTransformPoint(f.transform.TransformPoint(p))).ToArray();
                var tr = f.sharedMesh.triangles;
                for (int i = 0; i < tr.Length; i += 3)
                {
                    Vector3 a = v[tr[i]], b = v[tr[i + 1]], c = v[tr[i + 2]];
                    int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((a - b).magnitude, (b - c).magnitude, (c - a).magnitude) / 0.012f), 1, 30);
                    for (int p = 0; p <= n; p++) for (int q = 0; q <= n - p; q++) Add(a + (b - a) * p / n + (c - a) * q / n);
                }
            }
            return dots.Values.ToList();
        }

        IEnumerator ClampRules()
        {
            Clean();
            SetMoney(500000);
            G.ResizeWarehouse(18, 30);
            MachineBlueprint Of(string name, params ToolStep[] steps) => Cutter(name, Substance.Madeira, steps);
            string No(MachineBlueprint b) { Clean(); return G.PlaceMachine(b, C(8, 8), 0).ClampNo; }

            // Onde serve.
            var side = Half();
            side.offcut = Offcut.Saida2;
            Check(No(Of("Furo", Bore(0, 0))) == null, "uma máquina que fura de cima leva-o");
            string why = No(Of("Sobras", side));
            Check(why != null && why.Contains("sobras"), "na mesa com saída de sobras diz porquê: " + why);
            Check(No(Of("Torno", new ToolStep { type = ToolType.Torno })) == "", "uma máquina que não corta nem fura nem o mostra");
            why = No(Of("Torno e furo", new ToolStep { type = ToolType.Torno }, Bore(0, 0)));
            Check(!string.IsNullOrEmpty(why) && why.Contains("passo 1"), "com torno diz porquê: " + why);
            var join = new MachineBlueprint { name = "Junta", rawOf = Substance.Madeira };
            join.steps.Add(With(Fixing.Cola));
            Check(No(join) == "", "a de juntar nem o mostra");

            // A serra e a broca verdadeiras, ponto a ponto, contra o grampo verdadeiro.
            int grips = 0, opens = 0, outs = 0;
            string touched = "";
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var maps = new Dictionary<string, Dictionary<Vector3Int, List<Vector3>>>();
            var shapes = new[] { (Raw(RawForm.Cubo, Substance.Madeira), "cubo"), (Simple(RawForm.Cubo, Substance.Madeira, 0.4f, 0.4f, 1), "barrote"), (Simple(RawForm.Cubo, Substance.Madeira, 1, 0.3f, 1), "prancha") };
            var steps = new List<(ToolStep s, string name)>();
            foreach (float k in new[] { 0.25f, 0.5f, 0.75f }) { steps.Add((Slice(0.5f, k, 0.5f), "deitado a " + k)); foreach (float yaw in new[] { 0f, 45f, 90f }) steps.Add((Slice(k, 0.5f, k, 90, yaw), $"de pé {yaw} a {k}")); foreach (float yaw in new[] { 0f, 90f, 180f, 270f }) steps.Add((Slice(0.5f, k, 0.5f, 45, yaw), $"inclinado {yaw} a {k}")); }
            foreach (float yaw in new[] { 0f, 90f, 180f, 270f }) foreach (float y in new[] { 0.25f, 0.5f, 0.8f }) steps.Add((Bore(90, yaw, 0.1f, y), $"furo de lado {yaw} a {y}"));
            steps.Add((Bore(0, 0), "furo de cima"));
            steps.Add((Bore(0, 0, 0.5f), "furo largo de cima"));
            foreach (var (shape, what) in shapes)
                foreach (var (s, name) in steps)
                {
                    if (Processor.ApplyCached(shape, s).missed) continue;
                    var grip = Clamping.Of(shape, s);
                    if (grip == ClampGrip.Fora) { outs++; continue; }
                    if (grip == ClampGrip.Aperta) grips++; else opens++;
                    Clean();
                    var m = G.PlaceMachine(Of("Ensaio", s), C(8, 8), 0);
                    var space = m.Core.Root;
                    var body = new ClampBody(m.bp, space);
                    if (grip == ClampGrip.Aperta) body.Shut(Clamping.Faces(shape), 1);
                    string key = grip == ClampGrip.Aperta ? what : "";
                    if (!maps.TryGetValue(key, out var jaws)) maps[key] = jaws = Map(space.Find("Grampo").Cast<Transform>().Where(t => t.name.StartsWith("Lado")).SelectMany(t => Dots(t, space)).Where(p => p.y > BeltPath.Top - 0.02f && Mathf.Abs(p.x) < 0.5f));
                    var (tool, arm) = m.Core.Trial();
                    tool.clamped = true;
                    // A serra que não é desta peça só se apaga no fim da imagem.
                    using (arm.Now()) tool.Pose(shape, 0.5f, arm);
                    yield return null;
                    float worst = 1;
                    string where = "";
                    List<Vector3> dots = null;
                    for (float u = 0.16f; u <= 0.8f; u += 0.04f)
                    {
                        using (arm.Now()) tool.Pose(shape, u, arm);
                        // A ponta é rija: os pontos contam-se uma vez e andam com ela.
                        dots ??= Dots(tool.TipBody, tool.TipBody);
                        float d = Nearest(dots, space.worldToLocalMatrix * tool.TipBody.localToWorldMatrix, jaws);
                        if (d < worst) (worst, where) = (d, $"u {u:0.00}, na ponta {met * 100}, na mesa {space.InverseTransformPoint(tool.TipBody.TransformPoint(met)) * 100}");
                    }
                    if (grips + opens == 5) Debug.Log($"[Jogo] certo: cinco em {watch.Elapsed.TotalSeconds:0.0} s, {dots.Count} pontos da ponta, {jaws.Values.Sum(l => l.Count)} do grampo");
                    if (worst < 0.003f) touched += $"{what}, {name} ({grip}): {worst * 100:0.0} em {where}; ";
                    yield return null;
                }
            Debug.Log($"[Jogo] certo: contas em {watch.Elapsed.TotalSeconds:0} s");
            Check(touched == "", $"a serra e a broca nunca tocam no grampo ({grips} a apertar, {opens} aberto, {outs} recusados): {touched}");
            Check(grips > 15, "na maior parte dos cortes aperta");

            // Mais depressa, nos quatro sentidos, e a peça sai igual.
            var b2 = Of("Corta e fura", Slice(0.5f, 0.5f, 0.5f), Bore(0, 0));
            string wrong = "";
            for (int rot = 0; rot < 4; rot++)
            {
                float[] took = new float[2];
                var made = new PartShape[2];
                float say = 0, saves = 0;
                for (int with = 0; with < 2; with++)
                {
                    Clean();
                    var m = G.PlaceMachine(b2, C(8, 8), rot);
                    if (with == 1)
                    {
                        int money = G.Money, paid = m.Paid;
                        if (!G.FitClamp(m) || G.FitClamp(m) || money - G.Money != Balance.ClampPrice || m.Paid != paid + Balance.ClampPrice || !m.Clamps) wrong += rot + ": não se montou; ";
                        saves = m.ClampSaves(Substance.Madeira);
                    }
                    else say = m.ClampSaves(Substance.Madeira, true);
                    G.PlaceBin(m.OutCell(0), 0);
                    Give(m, m.center, rot, new PartItem(Raw(RawForm.Cubo, Substance.Madeira), G.world));
                    float t = 0;
                    yield return Run(40, () => m.Made > 0 && m.LastOut(m.OutCell(0)) != null, () => t += Step);
                    (took[with], made[with]) = (t, m.LastOut(m.OutCell(0)));
                    if (made[with] == null) { wrong += rot + ": não saiu nada; "; yield break; }
                }
                if (Mathf.Abs(took[0] - took[1] - saves) > 0.05f || Mathf.Abs(say - saves) > 1e-4f) wrong += $"{rot}: {took[0]:0.00} s sem e {took[1]:0.00} s com, e diz que poupa {saves:0.00}; ";
                if (ShapeText.Of(made[0]) != ShapeText.Of(made[1])) wrong += rot + ": a peça saiu diferente; ";
                if (rot == 0) Debug.Log($"[Jogo] certo: {took[0]:0.00} s sem grampo, {took[1]:0.00} s com ele");
            }
            Check(wrong == "", "25% mais depressa a cortar e a furar, e o corte fica igual: " + wrong);

            // Guardar, mudar de sítio, mudar o desenho, copiar.
            Clean();
            var kept = G.PlaceMachine(b2, C(8, 8), 1);
            G.FitClamp(kept);
            int had = kept.Paid;
            kept = G.Move(kept, C(10, 8), 2) as Machine;
            Check(kept.clamp && kept.Clamps && kept.Paid == had, "mudar de sítio não o perde");
            G.Save();
            Crash();
            kept = G.grid.entities.OfType<Machine>().First();
            Check(kept.clamp && kept.Clamps && kept.Paid == had, "guarda-se com a fábrica");
            var changed = kept.bp.Clone(false);
            changed.steps[0].offcut = Offcut.Saida2;
            kept.Refit(changed);
            Check(kept.clamp && !kept.Clamps && kept.ClampNo.Contains("sobras") && !G.FitClamp(kept), "se o desenho passar a ter saída de sobras, fica guardado");
            changed = changed.Clone(false);
            changed.steps[0].offcut = Offcut.Lixo;
            kept.Refit(changed);
            Check(kept.Clamps, "e volta à mesa quando couber outra vez");
            Check(!JsonUtility.FromJson<FactoryData.MachineData>("{\"rot\":1,\"arm\":1}").clamp, "uma máquina de antes não tem grampo");
        }

        const float Block = 0.03f;
        static Vector3Int Key(Vector3 p) => Vector3Int.FloorToInt(p / Block);
        static Dictionary<Vector3Int, List<Vector3>> Map(IEnumerable<Vector3> dots)
        {
            var map = new Dictionary<Vector3Int, List<Vector3>>();
            foreach (var p in dots) { var k = Key(p); if (!map.TryGetValue(k, out var l)) map[k] = l = new List<Vector3>(); l.Add(p); }
            return map;
        }

        /// <summary>A menor distância entre dois montes de pontos, até 3 cm.</summary>
        static Vector3 met;
        static float Nearest(List<Vector3> a, Matrix4x4 put, Dictionary<Vector3Int, List<Vector3>> map)
        {
            float best = Block * Block;
            foreach (var at in a)
            {
                Vector3 p = put.MultiplyPoint3x4(at);
                if (p.y > BeltPath.Top + 0.16f || Mathf.Abs(p.x) > 0.53f || Mathf.Abs(p.z) > 0.4f) continue;
                var k = Key(p);
                for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
                    if (map.TryGetValue(k + new Vector3Int(x, y, z), out var l)) foreach (var q in l) if ((p - q).sqrMagnitude < best) (best, met) = ((p - q).sqrMagnitude, at);
            }
            return Mathf.Sqrt(best);
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>Comprar o grampo em Melhorar, e vê-lo apertar (-parte grampo).</summary>
        IEnumerator ClampClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(500000);
            g.ResizeWarehouse(18, 30);
            var b = Dev.GameCheck.Cutter("Com grampo", Substance.Madeira, Dev.GameCheck.Slice(0.5f, 0.6f, 0.5f), Dev.GameCheck.Bore(0, 0));
            var side = Dev.GameCheck.Half();
            side.offcut = Offcut.Saida2;
            var b2 = Dev.GameCheck.Cutter("Com sobras", Substance.Madeira, side);
            g.library.Save(b); g.library.Save(b2);
            Vector2Int at = new Vector2Int(8, 8), other = new Vector2Int(12, 8);
            var m = g.PlaceMachine(b, at, 0);
            var n = g.PlaceMachine(b2, other, 0);
            g.simSpeed = 1;
            IEnumerator Improve(Vector2Int cell)
            {
                g.rig.LookAt(new Vector3(cell.x, 0, 7), 9, 200, 50);
                yield return Wait(0.5f);
                yield return Click(ScreenOf(cell, 0));
                yield return Wait(0.5f);
                yield return ClickUi("card-details");
                yield return Wait(0.5f);
                yield return ClickUi("page-improve");
                yield return Wait(0.6f);
            }
            yield return Improve(at);
            Shot("antes");
            yield return Wait(0.2f);
            int money = g.Money;
            yield return ClickUi("fit-clamp");
            yield return Wait(0.5f);
            Check(m.Clamps && money - g.Money == Balance.ClampPrice, $"compra-se por {money - g.Money} €");
            Shot("comprado");
            yield return Wait(0.2f);
            yield return ClickUi("window-close");
            yield return Improve(other);
            Check(Seen(Root.Q("no-clamp")) && !n.Clamps, "na mesa com saída de sobras diz porquê");
            Shot("porque");
            yield return Wait(0.2f);
            yield return ClickUi("window-close");
            g.PlaceBin(m.OutCell(0), 0);
            void In(PartShape s) { var p = new PartItem(s, g.world); m.Reserve(p, at); m.Enter(p, at, 0, 0); }
            g.rig.LookAt(new Vector3(8f, 0.5f, 8f), 2.3f, 150, 34);
            yield return Wait(0.5f);
            Shot("aberto");
            yield return Wait(0.2f);
            In(PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira)));
            for (int i = 0; i < 16; i++) { yield return Wait(0.35f); Shot("trabalha_" + i); }
            yield return Until(() => m.Made > 0, 15);
            g.rig.LookAt(new Vector3(8f, 0.5f, 8f), 2f, 30, 30);
            In(Dev.GameCheck.Simple(RawForm.Cubo, Substance.Madeira, 0.35f, 1, 0.8f));
            for (int i = 0; i < 10; i++) { yield return Wait(0.35f); Shot("estreita_" + i); }
            yield return Until(() => m.Made > 1, 15);
            Check(m.Made > 1, "as duas peças saem");
        }
    }
}
