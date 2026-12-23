using System.Linq;
using System.Collections;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>As máquinas de vidro no jogo (-parte vidrojogo): chapa comprada, formas, 3 × 3 células, saídas, recusas, ritmo e guardar.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator GlassRules()
        {
            var kind = new RawKind(RawForm.Chapa, Substance.Vidro);
            var sheet = PartShape.Raw(kind);
            Check(Balance.RawPrice(kind) == 10 && Balance.RawPrice(RawKind.Sand) < 10 && sheet.substance == Substance.Vidro && sheet.size.y < 0.1f, $"a chapa de vidro custa {Balance.RawPrice(kind)} €, mais do que a areia ({Balance.RawPrice(RawKind.Sand)} €)");

            // As formas.
            string bad = "";
            foreach (var p in new[] { MillPath.Reta, MillPath.Retangulo, MillPath.Circulo })
            {
                var s = GlassTrial.Jet(p, 0.6f, 0.6f);
                var r = Processor.Apply(sheet, s);
                float all = r.missed || r.offcut == null ? 0 : r.main.volume + r.offcut.volume;
                if (r.missed || r.offcut == null || all > sheet.volume || all < sheet.volume * 0.94f) bad += $"{p} {all / sheet.volume:0.000}; ";
            }
            Check(bad == "", "o jato separa a chapa em duas partes e só se perde o risco " + bad);
            // Quatro discos da mesma chapa: iguais, e a chapa fica com os quatro buracos.
            var left = sheet;
            foreach (float x in new[] { 0.27f, 0.73f }) foreach (float z in new[] { 0.25f, 0.75f })
            {
                var r = Processor.Apply(left, GlassTrial.Jet(MillPath.Circulo, 0.4f, 0.4f, x, z));
                if (r.missed || Mathf.Abs(r.offcut.size.x - 0.39f) > 0.006f || Mathf.Abs(r.offcut.size.z - 0.39f) > 0.006f) bad += $"disco em {x}, {z}: {r.offcut?.size}; ";
                left = r.main;
            }
            Check(bad == "" && (left.size - sheet.size).magnitude < 1e-3f && Processor.Apply(left, GlassTrial.Jet(MillPath.Circulo, 0.3f, 0.3f, 0.27f, 0.25f)).missed, "tiram-se quatro discos iguais da mesma chapa, e onde já não há vidro o jato avisa " + bad);
            foreach (int cm in GlassCell.Bores)
            {
                var r = Processor.Apply(sheet, GlassTrial.Hole(0.5f, 0.5f, cm));
                if (r.missed || r.offcut == null || r.offcut.size.x > cm / 100f || r.main.volume + r.offcut.volume > sheet.volume || Mathf.Abs(r.main.size.x - sheet.size.x) > 1e-4f) bad += cm + " cm; ";
            }
            Check(bad == "", "cada broca faz um furo e o miolo sai inteiro " + bad);
            var wood = PartShape.Raw(new RawKind(RawForm.Tábua, Substance.Madeira));
            var block = PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Vidro));
            Check(GlassCell.Refuses(sheet) == null && GlassCell.Refuses(wood) == "só trabalha vidro" && GlassCell.Refuses(block) is string tall && tall.Contains("altura"), "aceita a chapa, recusa madeira e um bloco alto: " + GlassCell.Refuses(block));

            var core = Processor.Apply(sheet, GlassTrial.Hole(0.5f, 0.5f, GlassCell.Bores[0])).offcut;
            Check(BeltRules.Takes(GlassCell.Out, core), "o miolo mais pequeno não cai no tapete de saída");

            // O passo lê-se do ficheiro como estava.
            var hole = GlassTrial.Hole(0.3f, 0.4f, 8);
            Check(JsonUtility.FromJson<ToolStep>(JsonUtility.ToJson(hole)).Key() == hole.Key() && JsonUtility.FromJson<MachineBlueprint>(JsonUtility.ToJson(GlassTrial.Make("a", MachineKind.Jato, MachineBlueprint.Bought, 0))).Kind == MachineKind.Jato, "o passo e a máquina voltam iguais do ficheiro");
            yield return null;

            // A linha de ensaio.
            Clean();
            SetMoney(200000);
            G.ResizeWarehouse(24, 14);
            G.warehouse.Endless = true;
            var (jet, drill, oven, disc) = GlassTrial.Build(G);
            Check(jet != null && drill != null && oven != null && disc != null, "a linha de ensaio monta-se toda");
            if (jet == null || drill == null || disc == null) yield break;
            Check(jet.cells.Count() == 9 && jet.OutCell(0) == C(9, 7) && jet.OutCell(1) == C(9, 8) && jet.cells.All(c => G.grid[c] == jet), $"ocupa 9 células, com a saída A em {jet.OutCell(0)} e a B em {jet.OutCell(1)}");
            Check(!G.CanPlace(C(8, 9), 0, jet.bp) && !G.CanPlace(C(9, 8), 1, jet.bp), "não se põe por cima de outra coisa");
            RobotArm.Longest = 1;
            G.belts.Slips = 0;
            float arm = 1;
            int at = 0;
            yield return Run(260, () => jet.Core.Processed >= 6 && drill.Core.Processed >= 5 && disc.Core.Processed >= 5, () => arm = Mathf.Max(arm, RobotArm.Longest));
            Check(jet.Core.Processed >= 6 && drill.Core.Processed >= 5 && disc.Core.Processed >= 5, $"fazem {jet.Core.Processed} cortes, {drill.Core.Processed} chapas furadas e {disc.Core.Processed} discos");
            Check(arm < 1.001f, $"os braços chegam a tudo sem esticar ({arm:0.0000})");
            Check(jet.Core.Skipped == null && drill.Core.Skipped == null && disc.Core.Skipped == null, $"nenhum passo falha: {jet.Core.Skipped} {drill.Core.Skipped} {disc.Core.Skipped}");
            var a = jet.LastOut(jet.OutCell(0));
            var b = jet.LastOut(jet.OutCell(1));
            Check(a != null && b != null && Mathf.Abs(a.size.x - 0.8f) < 0.02f && b.size.x > 0.95f, $"a peça sai por A ({a?.size * 100}) e o resto por B ({b?.size * 100})");
            Check(drill.LastOut(drill.OutCell(1))?.size.x <= 0.1f, $"os miolos saem por B ({drill.LastOut(drill.OutCell(1))?.size * 100})");

            Check(disc.LastOut(disc.OutCell(0)) is PartShape round && round.size.x < 0.45f && disc.LastOut(disc.OutCell(1))?.size.x > 0.95f, $"os discos saem por A ({disc.LastOut(disc.OutCell(0))?.size * 100}) e a chapa com os buracos por B");
            Check(PairPart.Outs(disc.bp).SequenceEqual(new[] { 1, 2, 3, 4, 0 }) && PairPart.Final(disc.bp, G.orders, G.library, 0, PairPart.Main(disc.bp)).size.x < 0.45f, "outra máquina pode continuar o trabalho de qualquer das peças");

            // Ritmo: o que se diz no cartão contra o que se mede.
            foreach (var (name, m, input) in new[] { ("jato", jet, sheet), ("broca", drill, a), ("disco", disc, PairPart.Input(disc.bp, G.orders, G.library)) })
            {
                Check(input != null && GlassCell.Refuses(input) == null, name + ": a peça que entra serve");
                float say = m.bp.CycleTime(Substance.Vidro, input);
                yield return Run(60, () => m.Core.Processed > at + 1000);
                int from = m.Core.Processed;
                float t = 0, first = -1, last = 0;
                int seen = from;
                yield return Run(say * 12, null, () => { t += Step; if (m.Core.Processed != seen) { seen = m.Core.Processed; if (first < 0) (first, from) = (t, seen); last = t; } });
                float real = seen > from ? (last - first) / (seen - from) : 0;
                Debug.Log($"[Jogo] certo: {name}: diz {say:0.00} s e demora {real:0.00} s por peça ({seen - from} peças)");
                if (m != drill) Check(Mathf.Abs(real - say) < say * 0.06f, $"{name}: o ritmo do cartão é o verdadeiro ({say:0.00} contra {real:0.00})");
            }

            // O que não serve fica à entrada, com o porquê.
            var plank = new PartItem(wood, G.world);
            var glass = new PartItem(sheet, G.world);
            Check(!jet.Takes(plank, C(6, 8)) && jet.Takes(glass, C(6, 8)), "a máquina na fábrica recusa a madeira e aceita o vidro");
            plank.Destroy();
            glass.Destroy();

            // Saída tapada: pára, e volta a andar.
            var stop = G.grid[jet.OutCell(1)];
            var cell = jet.OutCell(1);
            G.RemoveEntity(stop);
            G.RefreshBelts();
            yield return Run(40);
            int had = jet.Core.Processed;
            Check(jet.Core.Blocked, "sem tapete em B, a máquina avisa que está tapada");
            yield return Run(40);
            Check(jet.Core.Processed == had, $"e pára ({jet.Core.Processed - had} a mais)");
            InspectorTrial.Line(G, cell, C(10, 8));
            G.RefreshBelts();
            yield return Run(60, () => jet.Core.Processed > had + 2);
            Check(jet.Core.Processed > had + 2 && !jet.Core.Blocked, "com o tapete de volta, continua");

            // Fechar e abrir.
            string Plain(string s) => System.Text.RegularExpressions.Regex.Replace(s, "(\"light\": [0-9]+\\.[0-9]{0,6})[0-9]*", "$1");
            string text = Plain(Sheet());
            G.Save(true);
            yield return Crash();
            string again = Plain(Sheet());
            var back = G.grid.entities.OfType<Machine>().Where(m => m.bp.IsGlass).ToList();
            Check(again == text && back.Count == 3 && back.All(m => m.cells.Count() == 9), "a fábrica volta igual, com as três máquinas de vidro: " + Difference(text, again));
            int done = back[0].Core.Processed;
            yield return Run(60, () => back.All(m => m.Core.Processed > 1));
            Check(back.All(m => m.Core.Processed > 1), "e continuam a trabalhar");
        }
    }
}
