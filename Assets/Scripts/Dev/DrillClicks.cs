using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Espiral ou serra de copo na Oficina: a escolha, as larguras e as máquinas de antes (-parte furar).</summary>
    public sealed partial class AutoTest
    {
        /// <summary>As brocas a furar, momento a momento (-parte furarver).</summary>
        IEnumerator DrillLooks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.ToArray()) g.RemoveEntity(e);
            var place = new GameObject("Ensaio das brocas").transform;
            place.position = new Vector3(9, 0, 7);
            ToolStep D(float wide, float tilt = 0, float yaw = 0, float deep = 1, float length = 0) => new ToolStep { type = ToolType.Broca, diameter = wide, tilt = tilt, yaw = yaw, amount = deep, length = length };
            foreach (var (name, m, step) in new[]
            {
                ("espiral2_curta", Substance.Madeira, D(0.02f, deep: 0.3f, length: 0.3f)), ("espiral8", Substance.Madeira, D(0.08f)), ("espiral10_ferro", Substance.Ferro, D(0.1f, deep: 0.5f, length: 1.1f)),
                ("copo40", Substance.Madeira, D(0.4f)), ("copo25_curto", Substance.Madeira, D(0.25f, length: 0.2f)), ("copo90", Substance.Ferro, D(0.9f)),
                ("lado_espiral6", Substance.Madeira, D(0.06f, 90)), ("lado_copo30", Substance.Madeira, D(0.3f, 90, 0, 0.4f)), ("frente_copo20", Substance.Madeira, D(0.2f, 90, 90)), ("inclinada", Substance.Madeira, D(0.08f, 30))
            })
            {
                foreach (Transform t in place) Kit.DestroyTree(t.gameObject);
                var bp = new MachineBlueprint { color = name.Length % 3, steps = { step } };
                MachineModel.Body(bp, place);
                var arm = RobotArm.For(bp, place);
                var tool = new ToolVisual(step, place);
                var shape = PartShape.Raw(new RawKind(RawForm.Cubo, m));
                var piece = new PartItem(shape, place);
                piece.t.localPosition = ToolVisual.Center(shape);
                var live = Mill.Live.Take(shape, step, true);
                RobotArm.Longest = 1;
                float Left(PartShape p) => p == null ? 0 : new PartShape(p.bodies, out _).volume;
                float last = shape.volume;
                bool less = true;
                PartShape now = null;
                foreach (float u in new[] { 0.18f, 0.32f, 0.59f, 0.72f })
                {
                    tool.Pose(shape, u, arm);
                    for (int i = 0; i < 40; i++) { now = live.At(tool.Milled(u)); yield return null; }
                    if (now != null) piece.Show(now);
                    if (u > 0.3f) { less &= now != null && Left(now) < last; last = Left(now); }
                    g.rig.LookAt(place.position + new Vector3(-0.3f, 0.95f, 0), 3f, u < 0.5f ? 35 : 125, 24);
                    yield return Wait(0.3f);
                    Shot(name + "_" + u);
                    yield return null;
                    yield return null;
                    // O último momento já não tira nada.
                    if (u == 0.59f) last += 1e-6f;
                }
                float end = Processor.Apply(shape, step).main.volume;
                Check(less && Mathf.Abs(last - end) < 0.001f, $"{name}: o furo abre-se aos poucos e acaba na medida ({last:0.0000} e {end:0.0000})");
                Check(RobotArm.Longest < 1.02f, $"{name}: o braço chega sem esticar ({RobotArm.Longest:0.000})");
                live.Leave();
            }
            foreach (var (n, near, far) in Part.Made()) if (n.Contains("roca") || n.Contains("copo") || n.Contains("Haste")) log.Add($"{n}: {near} triângulos, {far} ao longe");
        }

        IEnumerator DrillClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            g.simSpeed = 0;
            g.orders.Bring("Bloco furado");
            yield return NewDesign();
            yield return Wait(0.5f);
            yield return Unfold("tool-Broca");
            yield return ClickUi("tool-Broca");
            yield return Wait(0.4f);
            ToolStep S() => w.Draft.steps[w.Selected];
            bool On(bool cup) => Root.Q("ws-drill-cup").ClassListContains("on") == cup && Root.Q("ws-drill-spiral").ClassListContains("on") != cup;
            string Said() => Root.Query<Label>().ToList().Where(Seen).Select(l => l.text).FirstOrDefault(t => t != null && (t.Contains("Já troquei") || t.Contains("a largura passou")));
            IEnumerator Write(string v, string what = "Largura")
            {
                g.hud.ClearToast();
                yield return ClickUi("ws-number-" + what);
                yield return Wait(0.2f);
                var f = Root.Q("ws-number-" + what).Q<TextField>();
                if (f != null) { f.value = v; f.Blur(); }
                yield return Wait(0.3f);
            }
            Check(S().diameter == 0.4f && S().Cup && On(true) && Serves, "uma broca nova é a serra de copo de 40 cm, e serve o Bloco furado");
            Shot("furar_copo40");
            yield return Wait(0.3f);
            var name = Root.Q("ws-drill-cup").Q<Label>();
            Check(name.worldBound.xMin >= Root.Q("ws-drill-cup").worldBound.xMin && name.worldBound.xMax <= Root.Q("ws-drill-cup").worldBound.xMax + 0.5f, "o nome cabe no botão");

            yield return ClickUi("ws-drill-spiral");
            yield return Wait(0.3f);
            Check(Mathf.Approximately(S().diameter, 0.1f) && !S().Cup && On(false) && Said() != null, "escolher a Espiral passa a largura para 10 cm e diz: " + Said());
            Shot("furar_espiral10");
            yield return Wait(0.3f);
            g.hud.ClearToast();
            yield return ClickUi("ws-drill-cup");
            yield return Wait(0.2f);
            Check(Mathf.Approximately(S().diameter, 0.1f) && S().Cup && On(true) && Said() == null, "com 10 cm servem as duas: troca sem mexer na largura");
            yield return ClickUi("ws-undo");
            yield return Wait(0.2f);
            Check(!S().Cup && On(false), "e voltar atrás desfaz a troca");

            yield return Write("25");
            Check(Mathf.Approximately(S().diameter, 0.25f) && S().Cup && On(true) && Said() != null, "escrever 25 cm troca para a serra de copo e diz: " + Said());
            Shot("furar_copo25");
            yield return Wait(0.3f);
            yield return Write("4");
            Check(Mathf.Approximately(S().diameter, 0.04f) && !S().Cup && On(false) && Said() != null, "escrever 4 cm troca para a espiral e diz: " + Said());
            yield return Write("10");
            Check(!S().Cup && On(false) && Said() == null, "de 4 para 10 cm fica a espiral");
            yield return Write("1");
            Check(Mathf.Approximately(S().diameter, 0.02f), "o mínimo são 2 cm");
            Shot("furar_espiral2");
            yield return Wait(0.3f);
            yield return Write("80");
            Check(Mathf.Approximately(S().diameter, 0.4f), "o máximo são 40 cm");
            yield return Drag(ScreenOf(Root.Q("ws-number-Largura")), new Vector2(-400, 0));
            Check(Mathf.Approximately(S().diameter, 0.02f) && On(false), "arrastar vai de uma ponta à outra, e os botões acompanham");

            // O comprimento: sem se mexer é o do furo; curto, o furo acaba onde a broca acaba.
            string Long() => Root.Q("ws-number-Comprimento").Query<Label>().ToList().Last(l => l.text.Contains("cm")).text;
            bool Short() => Root.Query<Label>().ToList().Any(l => Seen(l) && l.text != null && l.text.Contains("é curta"));
            yield return Write("40");
            Check(S().length == 0 && Long() == "100 cm" && !Short() && Serves, "sem se escolher, a serra tem o comprimento do furo: " + Long());
            yield return Write("30", "Comprimento");
            Check(Mathf.Approximately(S().length, 0.3f) && Long() == "30 cm" && Short() && !Serves, "com 30 cm não atravessa a peça, e a Oficina avisa");
            Shot("furar_curta");
            yield return Wait(0.3f);
            var cut = Processor.Apply(PartShape.Raw(RawForm.Cubo), S()).main;
            Check(Mathf.Abs(cut.volume - (PartShape.Raw(RawForm.Cubo).volume - Mathf.PI * 0.04f * 0.3f)) < 0.004f, "o furo fica com 30 cm de fundo");
            yield return Write("120", "Comprimento");
            Check(Long() == "120 cm" && !Short() && Serves, "com 120 cm volta a atravessar");
            Shot("furar_comprida");
            yield return Wait(0.3f);
            yield return Write("5", "Comprimento");
            Check(Long() == "10 cm", "o mínimo são 10 cm");
            yield return ClickUi("ws-undo");
            yield return Wait(0.2f);
            Check(Long() == "120 cm", "voltar atrás desfaz o comprimento");
            var keep = JsonUtility.FromJson<ToolStep>(JsonUtility.ToJson(S()));
            Check(Mathf.Approximately(keep.length, 1.2f), "e o comprimento fica no ficheiro");
            yield return ClickUi("ws-test");
            yield return Wait(0.2f);
            yield return ClickUi("ws-rate-25");
            for (int i = 0; i < 6; i++) { yield return Wait(0.55f); Shot("furar_teste"); }
            yield return ClickUi("ws-test");
            yield return Wait(0.3f);

            // Um furo de 2 cm tira mesmo material, até num bocado pouco fundo.
            var cube = PartShape.Raw(RawForm.Cubo);
            float Lost(float d, float deep) => cube.volume - Processor.Apply(cube, new ToolStep { type = ToolType.Broca, diameter = d, amount = deep }).main.volume;
            bool holes = true;
            foreach (float d in new[] { 0.02f, 0.03f, 0.1f, 0.4f }) foreach (float deep in new[] { 0.05f, 0.25f, 1f })
                holes &= Mathf.Abs(Lost(d, deep) / (Mathf.PI * d * d / 4 * deep * cube.size.y) - 1) < 0.1f;
            Check(holes, "os furos de 2 a 40 cm têm a largura e o fundo que se pediu");

            // Máquinas de antes: o ficheiro não diz a ferramenta, sai da largura.
            ToolStep Old(string d) => JsonUtility.FromJson<ToolStep>("{\"type\":1,\"diameter\":" + d + "}");
            Check(!Old("0.05").Cup && !Old("0.1").Cup && Old("0.11").Cup && Old("0.4").Cup && Old("0.9").Cup, "as máquinas de antes ficam com a ferramenta da largura que têm");
            var both = JsonUtility.FromJson<ToolStep>(JsonUtility.ToJson(new ToolStep { type = ToolType.Broca, diameter = 0.1f, cup = true }));
            Check(both.Cup && both.Clone().Cup, "a escolha nos 10 cm fica no ficheiro");
            var old = new MachineBlueprint { id = "ensaio-furo-antigo", name = "Furo de 60", steps = { Old("0.6") } };
            Measures.Fix(old, g.orders, g.library);
            string before = JsonUtility.ToJson(old);
            g.CloseWorkshop(null);
            yield return Wait(0.2f);
            g.OpenWorkshop(old);
            yield return Wait(0.3f);
            w.Select(0);
            yield return Wait(0.4f);
            Check(JsonUtility.ToJson(w.Draft) == before && On(true) && Root.Q("ws-number-Largura").Query<Label>().ToList().Any(l => l.text == "60 cm"), "um furo antigo de 60 cm abre e fica como estava");
            Shot("furar_antigo60");
            yield return Wait(0.3f);
            g.CloseWorkshop(null);
            yield return Wait(0.2f);

            // A trabalhar na fábrica: a antiga de 60 e uma espiral de 3.
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 50000);
            var a = g.PlaceMachine(old, C(9, 9), 1);
            var b = g.PlaceMachine(new MachineBlueprint { id = "ensaio-furo-fino", name = "Furo de 3", steps = { new ToolStep { type = ToolType.Broca, diameter = 0.03f } } }, C(9, 5), 1);
            var bins = new[] { g.PlaceBin(a.OutCell(0), 1), g.PlaceBin(b.OutCell(0), 1) };
            var items = new[] { a, b }.Select(m =>
            {
                var i = new PartItem(cube, g.world);
                m.Reserve(i, m.center);
                m.Enter(i, m.center, 1, 0);
                return i;
            }).ToArray();
            g.simSpeed = 1;
            yield return Until(() => a.Made == 1 && b.Made == 1, 20);
            Check(a.Made == 1 && b.Made == 1, "na fábrica, a de 60 cm e a de 3 cm trabalham");
            g.simSpeed = 0;
        }
    }
}
