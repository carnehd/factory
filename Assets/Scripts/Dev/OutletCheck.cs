using System.Collections;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    public sealed partial class GameCheck
    {
        /// <summary>Cada peça sai mesmo pela saída da cor dela (-parte saidas), nos quatro sentidos.</summary>
        IEnumerator OutletRules()
        {
            Clean();
            SetMoney(5000000);
            G.ResizeWarehouse(34, 34);
            var cube = Raw(RawForm.Cubo, Substance.Madeira);
            string bad = "";
            foreach (var way in new[] { Offcut.Lixo, Offcut.Saida1, Offcut.Saida2 })
                for (int rot = 0; rot < 4; rot++)
                {
                    var step = new ToolStep { type = ToolType.Lamina, tilt = 90, yaw = 270, pos = new Vector3(0.24f, 0.5f, 0.24f), offcut = way };
                    var bp = ReachTrial.Make("Duas", 0, step);
                    var cut = Processor.Apply(cube, step);
                    var m = G.PlaceMachine(bp, C(17, 17), rot);
                    var bins = new[] { G.PlaceBin(m.OutCell(0), 0), G.PlaceBin(m.OutCell(1), 0) };
                    Give(m, m.center, rot, new PartItem(cube, G.world));
                    var seen = new System.Collections.Generic.HashSet<PartShape>[] { new System.Collections.Generic.HashSet<PartShape>(), new System.Collections.Generic.HashSet<PartShape>() };
                    yield return Run(20, () => m.Core.Processed == 1 && m.Core.Empty, () => { for (int s = 0; s < 2; s++) if (m.LastOut(m.OutCell(s)) is PartShape p) seen[s].Add(p); });
                    bool Out(int s, PartShape p) => seen[s].Any(q => Mathf.Abs(q.volume - p.volume) < 1e-3f);
                    int main = (int)Outlet.Main(bp) - 1;
                    bool ok = Out(main, cut.main) && !Out(1 - main, cut.main) && (way == Offcut.Lixo ? !Out(0, cut.offcut) && !Out(1, cut.offcut) : Out((int)way - 1, cut.offcut) && !Out(2 - (int)way, cut.offcut));
                    if (!ok) bad += $"{way} {rot}: {string.Join(" ", seen[0].Select(q => q.volume.ToString("0.00")))} | {string.Join(" ", seen[1].Select(q => q.volume.ToString("0.00")))}; ";
                    G.RemoveThings(new Entity[] { bins[0], bins[1], m });
                }
            Check(bad == "", "a peça sai pela saída 1, e a sobra pela da cor dela, nos quatro sentidos. " + bad);
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>As cores das saídas na Oficina e ao pousar (-parte saidas).</summary>
        IEnumerator OutletClicks()
        {
            var g = Game.I;
            g.simSpeed = 0;
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            var bp = ReachTrial.Make("Duas saídas", 2, new ToolStep { type = ToolType.Lamina, tilt = 90, yaw = 270, pos = new Vector3(0.24f, 0.5f, 0.24f), offcut = Offcut.Saida2 });
            g.OpenWorkshop(bp);
            yield return Wait(0.6f);
            yield return ClickUi("ws-frame-0");
            yield return Wait(0.5f);
            Color Of(string field) => ((PartItem)typeof(Workshop).GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(g.workshop)).t.GetComponentInChildren<MeshRenderer>().sharedMaterial.color;
            bool Like(Color a, int pal) { Color.RGBToHSV(a, out float h, out _, out _); Color.RGBToHSV(Pal.Get(pal), out float k, out _, out _); return Mathf.Abs(Mathf.DeltaAngle(h * 360, k * 360)) < 25; }
            Check(Like(Of("main"), Outlet.One) && Like(Of("offcut"), Outlet.Two), "saída 2: a peça é verde e a sobra laranja, como as setas");
            Shot("saidas_2");
            yield return Wait(0.3f);
            yield return ClickUi("ws-out-1");
            yield return Wait(0.4f);
            Check(Like(Of("main"), Outlet.One) && Like(Of("offcut"), Outlet.One), "as duas pela saída 1: as duas verdes");
            float Light(string field) { Color.RGBToHSV(Of(field), out _, out _, out float v); return v; }
            Check(Light("offcut") < Light("main") * 0.6f, $"e a sobra num verde mais escuro ({Light("main"):0.00} e {Light("offcut"):0.00})");
            yield return ClickUi("ws-swap");
            yield return Wait(0.4f);
            Check(Light("offcut") < Light("main") * 0.6f, "trocadas, a clara continua a ser a peça");
            Shot("saidas_1_trocada");
            yield return Wait(0.3f);
            yield return ClickUi("ws-swap");
            yield return Wait(0.3f);
            Shot("saidas_1");
            yield return Wait(0.3f);
            g.CloseWorkshop(null);
            yield return Wait(0.2f);
            // No jato, a peça que se fez é a que o corte tira.
            g.OpenWorkshop(null);
            yield return Wait(0.5f);
            yield return ClickUi("ws-material-Vidro");
            yield return Wait(0.3f);
            yield return ClickUi("kind-jet");
            yield return Wait(0.7f);
            yield return ClickUi("ws-sheet-" + Offcut.Saida1);
            yield return ClickUi("ws-piece-" + Offcut.Saida1);
            yield return Wait(0.4f);
            Check(Light("main") < Light("offcut") * 0.6f, $"no jato, com as duas na A, o resto da chapa fica mais escuro ({Light("offcut"):0.00} e {Light("main"):0.00})");
            Shot("saidas_jato");
            yield return Wait(0.3f);
            g.CloseWorkshop(null);
            yield return Wait(0.2f);
            // Trocada, a sobra é a de baixo: fica pousada na mesa e a outra por cima, sem se tocarem.
            Bounds Box(string field) => ((PartItem)typeof(Workshop).GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(g.workshop)).t.GetComponent<MeshRenderer>().bounds;
            foreach (float tilt in new[] { 0f, 45f })
            {
                g.OpenWorkshop(ReachTrial.Make("Trocar", 2, new ToolStep { type = ToolType.Lamina, tilt = tilt, pos = Vector3.one * 0.5f, offcut = Offcut.Saida2 }));
                yield return Wait(0.6f);
                yield return ClickUi("ws-frame-0");
                yield return Wait(0.4f);
                for (int turn = 0; turn < 2; turn++)
                {
                    float table = Box("main").min.y < Box("offcut").min.y ? Box("main").min.y : Box("offcut").min.y;
                    Check(Mathf.Abs(table - g.workshop.StageTop) < 0.005f, $"a {tilt}°, {(turn == 0 ? "como vem" : "trocada")}: a de baixo está pousada na mesa ({(table - g.workshop.StageTop) * 100:0.0} cm)");
                    if (tilt == 0) Check(Mathf.Max(Box("main").min.y, Box("offcut").min.y) - Mathf.Min(Box("main").max.y, Box("offcut").max.y) > 0.1f, "e a de cima fica afastada");
                    if (turn == 0) { yield return ClickUi("ws-swap"); yield return Wait(0.4f); }
                }
                Shot("trocar_" + tilt);
                yield return Wait(0.3f);
                g.CloseWorkshop(null);
                yield return Wait(0.2f);
            }
            yield return Wait(0.3f);
            bp.steps[0].offcut = Offcut.Saida2;
            g.build.SetMode(BuildMode.Machine, bp);
            var at = new Vector2Int(FactoryGrid.Bounds(0).xMin + 6, FactoryGrid.Bounds(0).yMin + 6);
            g.rig.LookAt(FactoryGrid.World(at), 7, 150, 42);
            yield return Wait(0.4f);
            yield return MoveTo(g.rig.cam.WorldToScreenPoint(FactoryGrid.World(at)));
            yield return Wait(0.4f);
            Shot("saidas_pousar");
            yield return Wait(0.3f);
        }
    }
}
