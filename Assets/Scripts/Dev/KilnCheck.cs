using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using K = Factory.RealKiln;

namespace Factory.Dev
{
    /// <summary>
    /// O forno de passar (-parte passar): a areia entra por trás e a peça sai pela frente. Nada toca em nada, encostam-se de metro a metro, a areia
    /// entra com uma peça a meio, e os fornos de antes ficam como estavam.
    /// </summary>
    static class KilnTrial
    {
        internal static MachineBlueprint Make(int i)
        {
            var b = OvenTrial.Make(OvenTrial.Shapes[i].name + " a passar", OvenTrial.Shapes[i].step, i);
            b.steps[0].through = true;
            return b;
        }

        /// <summary>Quatro fornos encostados, cada um com o seu tapete de areia atrás e um tapete à frente até ao lixo.</summary>
        internal static List<(Machine m, Belt first)> Row(Game g, Vector2Int at)
        {
            var all = new List<(Machine, Belt)>();
            for (int i = 0; i < 4; i++)
            {
                var c = at + Vector2Int.right * i;
                InspectorTrial.Line(g, c + Vector2Int.down * 4, c + Vector2Int.down * 2);
                var b = Make(i);
                g.library.Save(b);
                var m = g.PlaceMachine(b, c, 0);
                InspectorTrial.Line(g, c + Vector2Int.up, c + Vector2Int.up * 3);
                g.PlaceBin(c + Vector2Int.up * 4, 0);
                all.Add((m, g.grid[c + Vector2Int.down * 4] as Belt));
            }
            g.RefreshBelts();
            return all;
        }

        /// <summary>Mais uma caixa de areia, se houver lugar no princípio do tapete.</summary>
        internal static void Feed(Game g, Belt b)
        {
            if (b == null || !b.CanEnter(b.cell, 0)) return;
            var p = new PartItem(PartShape.Raw(RawKind.Sand), g.world);
            b.Reserve(p, b.cell);
            b.Enter(p, b.cell, 0, 0);
        }

        /// <summary>O que está a tocar em quê neste instante, ou "".</summary>
        internal static string Touch(Machine m)
        {
            var root = m.Core.root.transform;
            var o = m.Core.Oven;
            string bad = "";
            Vector3 At(PartItem p) => root.InverseTransformPoint(p.t.position);
            float Deep(PartItem p) => p.Shape.size.z * 0.5f * PartItem.Scale;
            var (nearing, sand, glass, hatch, gate, _) = m.Core.KilnState;
            foreach (var p in new[] { nearing, sand })
                if (p != null && p.t && At(p).z + Deep(p) > K.FlapX - 0.004f && At(p).z - Deep(p) < K.FlapX && hatch < 0.98f) bad += $"a caixa bate nas abas ({hatch:0.00}); ";
            foreach (var p in glass)
            {
                if (p == null || !p.t) continue;
                float z = At(p).z, top = At(p).y + p.HalfHeight;
                float door = BeltPath.Top + 0.018f + K.DoorUp * Mathf.SmoothStep(0, 1, gate);
                if (z + Deep(p) > 0.445f && z - Deep(p) < 0.465f && door < top - 0.001f) bad += $"a peça bate na porta (a {z:0.00}, porta {door:0.00}, peça {top:0.00}); ";
                // Só anda para a frente com as duas metades por cima dela.
                for (int i = 0; i < 2 && z > 0.004f && z - Deep(p) < o.Form.hx; i++)
                    if (K.Floor + o.Car(i).localPosition.y < top - 0.001f) bad += $"a peça bate no molde (a {z:0.00}); ";
            }
            return bad;
        }
    }

    public sealed partial class GameCheck
    {
        IEnumerator KilnRules()
        {
            Clean();
            SetMoney(5000000);
            G.ResizeWarehouse(18, 30);
            var sand = PartShape.Raw(RawKind.Sand);

            // Encostados, com areia sempre a chegar.
            var row = KilnTrial.Row(G, C(6, 8));
            Check(row.All(r => r.m != null && r.first != null), "quatro fornos encostados, de metro a metro");
            string bad = "", wide = "", wrong = "";
            var went = new PartShape[4];
            var count = new int[4];
            var since = new float[4];
            float clock = 0;
            int both = 0;
            void Watch()
            {
                clock += Step;
                for (int i = 0; i < 4; i++)
                {
                    var (m, first) = row[i];
                    KilnTrial.Feed(G, first);
                    if (bad.Length < 400 && KilnTrial.Touch(m) is { Length: > 0 } hit) bad += $"{m.bp.name}: {hit}";
                    if (m.Core.KilnState.sand != null && m.Core.KilnState.glass[0] != null) both++;
                    if (m.LastOut(m.OutCell(0)) is PartShape s) went[i] = s;
                    if (m.Core.Processed > count[i]) { count[i] = m.Core.Processed; if (count[i] == 2) since[i] = clock; }
                }
            }
            yield return Run(14, null, Watch);
            foreach (var (m, _) in row)
                foreach (var r in m.Core.root.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy || m.Core.Inside.Any(p => r.transform.IsChildOf(p.t))) continue;
                    var b = r.bounds;
                    var c = m.go.transform.position;
                    if (b.min.x < c.x - 0.502f || b.max.x > c.x + 0.502f || b.min.z < c.z - 1.52f || b.max.z > c.z + 0.52f) if (wide.Length < 300) wide += $"{r.transform.parent.name}/{r.name} {b.min - c} {b.max - c}; ";
                }
            yield return Run(14, null, Watch);
            Check(bad == "", "a trabalhar, a caixa, as abas, o molde, a peça e a porta nunca se tocam. " + bad);
            Check(wide == "", "a trabalhar, nada sai das duas células de cada forno. " + wide);
            Check(both > 0, "a areia entra enquanto ainda se faz a peça de antes");
            var pace = new float[4];
            for (int i = 0; i < 4; i++)
            {
                pace[i] = (clock - since[i]) / Mathf.Max(1, count[i] - 2);
                float want = Processor.Apply(sand, row[i].m.bp.steps[0]).main.volume;
                if (went[i] == null || went[i].substance != Substance.Vidro || Mathf.Abs(went[i].volume - want) > 1e-4f) wrong += $"{row[i].m.bp.name}: saiu {went[i]?.substance}; ";
            }
            Check(wrong == "" && count.All(n => n >= 6), "cada um faz a sua peça: " + string.Join(" ", count) + " em 28 s. " + wrong);
            Debug.Log($"[Jogo] certo: uma peça a cada {string.Join(" ", pace.Select(p => p.ToString("0.00")))} s (o outro forno demora 2,7 s)");

            // Sem saída, a peça espera debaixo da porta aberta, e o molde não desce em cima dela.
            var one = row[1].m;
            G.RemoveThings(new[] { G.grid[one.OutCell(0)] });
            yield return Run(12, null, Watch);
            int stuck = one.Core.Processed;
            Check(one.Core.Blocked && one.Core.KilnState.gate >= 1 && one.Core.KilnState.stock != null && !one.Core.HasRoom, "sem tapete à saída fica parado, com a porta aberta e a areia seguinte à espera");
            InspectorTrial.Line(G, one.OutCell(0), one.OutCell(0) + Vector2Int.up);
            G.RefreshBelts();
            yield return Run(8, null, Watch);
            Check(one.Core.Processed > stuck && bad == "", "com o tapete de volta, continua. " + bad);

            // O tapete da frente cheio: a peça fica encostada à porta.
            var end = row[2].m;
            G.RemoveThings(new[] { G.grid[end.OutCell(0) + Vector2Int.up * 3], G.grid[end.OutCell(0) + Vector2Int.up * 2], G.grid[end.OutCell(0) + Vector2Int.up] });
            yield return Run(16, null, Watch);
            int full = end.Core.Processed;
            yield return Run(4, null, Watch);
            Check(end.Core.Processed == full && end.Core.Blocked && bad == "", "com o tapete cheio espera, e nada se toca. " + bad);

            // Só areia.
            var wood = new PartItem(Raw(RawForm.Cubo, Substance.Madeira), G.world);
            var into = row[0].m.center + Vector2Int.down;
            Check(!row[0].m.Takes(wood, into) && row[0].m.IsInput(into, 0) && !row[0].m.IsInput(row[0].m.center, 0) && !row[0].m.IsInput(into, 1), "só entra areia, e só por trás");
            wood.Destroy();

            // Guardar e abrir.
            var texts = row.ConvertAll(r => (r.m.center, r.m.bp.id));
            G.Save(true);
            yield return Crash();
            var again = texts.ConvertAll(x => G.grid[x.center] as Machine);
            Check(again.All(m => m != null && m.bp.IsThrough && G.grid[m.center + Vector2Int.down] == m), "guardar e abrir: os quatro voltam iguais");

            // Os dois fornos ocupam lugares diferentes: mudar o desenho não mexe no que está no chão.
            var old = again[0];
            var side = old.bp.Clone(false);
            side.steps[0].through = false;
            var kept = G.Keep(side, null, false);
            Check(old.bp.IsThrough && kept.id != old.bp.id && !kept.IsThrough, "trocar para o outro forno faz uma máquina nova, e a do chão fica");

            // Os quatro sentidos.
            Clean();
            G.ResizeWarehouse(18, 30);
            string turns = "";
            for (int n = 0; n < 4; n++)
            {
                var m = G.PlaceMachine(KilnTrial.Make(n), C(10, 14), n);
                var from = C(10, 14) - Dir.Cell(n);
                G.PlaceBin(m.OutCell(0), 0);
                PartShape last = null;
                Give(m, from, n, new PartItem(sand, G.world));
                yield return Run(8, () => m.Core.Processed == 1 && last != null, () => { if (m.LastOut(m.OutCell(0)) is PartShape s) last = s; if (turns.Length < 300) turns += KilnTrial.Touch(m); });
                if (m.Core.Processed != 1 || last?.substance != Substance.Vidro || m.OutCell(0) != C(10, 14) + Dir.Cell(n)) turns += $"sentido {n}: {m.Core.Processed} {last?.substance}; ";
                G.RemoveThings(new[] { G.grid[m.OutCell(0)], (Entity)m });
                if (G.grid[from] != null) turns += $"sentido {n}: ficou a célula da areia; ";
            }
            Check(turns == "", "trabalha nos quatro sentidos. " + turns);
            Debug.Log($"[Jogo] certo: {Part.Made().Where(p => p.name.StartsWith("Forno de passar, ")).Sum(p => p.near)} triângulos de perto e {Part.Made().Where(p => p.name.StartsWith("Forno de passar, ")).Sum(p => p.far)} ao longe nas partes dele");
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>O forno de passar com o rato (-parte passar): escolhe-se na Oficina, testa-se, põe-se no chão, e veem-se quatro encostados.</summary>
        IEnumerator KilnClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(5000000);
            g.ResizeWarehouse(18, 30);
            g.orders.Bring("Copo");
            g.OpenWorkshop(null, null, 0);
            yield return Wait(0.8f);
            yield return Unfold("kind-through");
            Check(w.Draft.IsFurnace && !w.Draft.IsThrough && Seen(Root.Q("kind-through")), "a Oficina abre no forno de sempre, com o de passar ao lado");
            w.Draft.steps[0].hollow = true;
            string shape = JsonUtility.ToJson(w.Draft.steps[0]);
            yield return ClickUi("kind-through");
            yield return Wait(0.8f);
            string now = JsonUtility.ToJson(w.Draft.steps[0]).Replace("\"through\":true", "\"through\":false");
            Check(w.Draft.IsThrough && now == shape, "um clique troca de forno e o molde fica igual");
            var last = Root.Query<Button>(className: "ws-tool").ToList().Where(Seen).ToList();
            Check(last.All(b => b.worldBound.xMax <= Root.worldBound.width && b.worldBound.xMin >= 0) && Root.Q("ws-save").worldBound.xMax <= Root.worldBound.width, "a barra da Oficina cabe no ecrã com mais este botão");
            Shot("passar_oficina");
            yield return Wait(0.2f);
            yield return ClickUi("ws-test");
            int fed = w.Fed, top = 0;
            float start = Time.unscaledTime;
            for (int i = 0; w.Fed < fed + 2 && Time.unscaledTime - start < 25; i++)
            {
                top = Mathf.Max(top, w.Loose);
                if (i % 24 == 0 && i < 190) Shot("passar_teste_" + i / 24);
                yield return null;
            }
            Check(w.Fed >= fed + 2 && top == 1, $"no teste há uma peça de cada vez ({top})");
            yield return ClickUi("ws-test");
            yield return Wait(0.3f);
            yield return ClickUi("ws-save");
            yield return Wait(0.5f);
            if (g.workshop.IsOpen) { yield return ClickUi("ws-save"); yield return Wait(0.5f); }
            Check(g.build.Mode == BuildMode.Machine && g.build.Placing.IsThrough, "fica na mão, pronto a pôr");
            var spot = new Vector2Int(9, 9);
            g.rig.LookAt(new Vector3(9, 0.5f, 9), 9, 45, 40);
            yield return Wait(0.3f);
            yield return MoveTo(ScreenOf(spot, 0));
            yield return Wait(0.3f);
            Shot("passar_na_mao");
            yield return Wait(0.2f);
            int way = g.build.Rotation;
            yield return Click(ScreenOf(spot, 0));
            yield return Wait(0.4f);
            Check(g.grid[spot] is Machine { bp: { IsThrough: true } } put && g.grid[spot - Dir.Cell(way)] == put, "posto com o rato, com a areia atrás do molde");
            g.build.SetMode(BuildMode.Select);
            foreach (var e in g.grid.entities.Where(e => e is Machine).ToArray()) g.RemoveEntity(e);
            var row = Dev.KilnTrial.Row(g, new Vector2Int(6, 9));
            float until = Time.time + 9;
            g.rig.LookAt(new Vector3(7.5f, 0.9f, 10), 5.5f, 205, 20);
            int n = 0;
            while (Time.time < until)
            {
                foreach (var r in row) Dev.KilnTrial.Feed(g, r.first);
                if (Time.time > until - 5 && n < 4 && Time.time > until - 5 + n * 0.6f) Shot("passar_frente_" + n++);
                yield return null;
            }
            g.rig.LookAt(new Vector3(7.5f, 0.9f, 7.6f), 5.5f, 25, 24);
            until = Time.time + 3;
            n = 0;
            while (Time.time < until)
            {
                foreach (var r in row) Dev.KilnTrial.Feed(g, r.first);
                if (n < 4 && Time.time > until - 2.6f + n * 0.5f) Shot("passar_tras_" + n++);
                yield return null;
            }
            var texts = Root.Query<Label>(className: "warn-why").ToList().Where(Seen).ToList();
            string cut = string.Join("; ", texts.Where(l => l.MeasureTextSize(l.text, l.contentRect.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y > l.contentRect.height + 1).Select(l => l.text));
            Check(texts.Count > 0 && cut == "", "os avisos mostram o texto todo. " + cut);
            Check(row.All(r => r.m.Core.Processed > 1), "os quatro trabalham: " + string.Join(" ", row.Select(r => r.m.Core.Processed)));
        }
    }
}
