using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>O forno de plástico (-parte plastico): o que o molde faz e recusa, o grão que a empilhadora traz, e as peças a sair.</summary>
    public sealed partial class GameCheck
    {
        internal static MachineBlueprint Melter(string name, System.Action<ToolStep> change = null)
        {
            var s = Plastic.Step();
            change?.Invoke(s);
            var b = new MachineBlueprint { name = name, color = 2, cell = MachineKind.Plastico, rawOf = Substance.Plástico };
            b.steps.Add(s);
            return b;
        }

        IEnumerator PlasticRules()
        {
            Clean();
            SetMoney(500000);
            G.ResizeWarehouse(24, 30);
            ToolStep Of(System.Action<ToolStep> change) { var s = Plastic.Step(); change(s); return s; }
            var cup = Plastic.Made(Plastic.Step());
            Check(cup != null && cup.substance == Substance.Plástico && (cup.size * 100 - new Vector3(50, 30, 40)).magnitude < 0.1f, $"a caixa de origem tem {cup?.size * 100} cm e gasta {cup?.volume:0.000} sacos");
            float solid = 0.5f * 0.3f * 0.4f, hole = 0.42f * 0.26f * 0.32f;
            Check(Mathf.Abs(cup.volume - (solid - hole)) < 1e-4f, $"com a parede de 4 cm gasta {solid - hole:0.0000}");
            var round = Plastic.Made(Of(s => s.soft = true));
            Check(round != null && round.volume < cup.volume && round.volume > cup.volume * 0.85f && (round.size - cup.size).magnitude < 1e-3f, $"com os cantos redondos gasta menos: {round?.volume:0.0000}");
            Check(round.polys.All(p => p.plane.n.Length > 0.5), "os cantos ficam inteiros");
            foreach (var (what, step) in new[]
            {
                ("cheia", Of(s => s.hollow = false)), ("cilindro", Of(s => { s.profile = TurnProfile.Cilindro; s.size = new Vector3(0.5f, 0.45f, 0.5f); s.wall = 0.04f; })),
                ("esfera", Of(s => { s.profile = TurnProfile.Esfera; s.size = Vector3.one * 0.4f; })), ("cone", Of(s => { s.profile = TurnProfile.Cone; s.tip = 0.3f; s.hollow = false; s.size = new Vector3(0.4f, 0.4f, 0.4f); })),
                ("duas", Of(s => { s.count = 2; s.size = new Vector3(0.5f, 0.3f, 0.45f); })), ("quatro", Of(s => { s.count = 4; s.size = new Vector3(0.3f, 0.2f, 0.2f); s.wall = 0.02f; }))
            }) Check(Plastic.Why(step) == null && Plastic.Made(step) != null, $"{what}: faz-se em {Plastic.Cycle(step):0.0} s ({Plastic.Why(step)})");
            foreach (var (what, step) in new[]
            {
                ("alta de mais", Of(s => s.size.y = 0.6f)), ("larga de mais para quatro", Of(s => s.count = 4)), ("parede fina", Of(s => { s.size = new Vector3(0.8f, 0.4f, 0.8f); s.wall = 0.02f; })),
                ("fundo largo", Of(s => { s.profile = TurnProfile.Cone; s.tip = 0.6f; s.size = new Vector3(0.5f, 0.4f, 0.5f); })),
                ("ampulheta", Of(s => { s.profile = TurnProfile.Desenho; s.hollow = false; s.size = new Vector3(0.5f, 0.4f, 0.5f); s.radii = new[] { 1, 0.95f, 0.7f, 0.4f, 0.3f, 0.4f, 0.7f, 0.95f, 1 }; }))
            }) Check(Plastic.Why(step) is string no && Processor.Apply(PartShape.Raw(RawKind.Grain), step).missed, $"{what}: não se faz, {Plastic.Why(step)}");
            Check(Mathf.Abs(Plastic.Cool(Of(s => s.wall = 0.08f)) - 2 * Plastic.Cool(Of(s => s.wall = 0.04f))) < 0.01f, "o dobro da parede demora o dobro a arrefecer");
            var key = Of(s => { s.count = 2; s.wall = 0.05f; s.soft = true; });
            Check(JsonUtility.FromJson<ToolStep>(JsonUtility.ToJson(key)).Key() == key.Key() && key.Clone().Key() == key.Key(), "os números do molde guardam-se com o desenho");
            Check(new ToolStep { type = ToolType.Molde }.Key() == new ToolStep { type = ToolType.Molde, count = 0 }.Key() && !new ToolStep { type = ToolType.Molde }.Key().Contains("|x"), "os fornos de vidro já feitos ficam iguais");

            // Na fábrica, virado para os quatro lados: a empilhadora enche, as peças saem.
            foreach (int count in new[] { 1, 2, 4 })
            {
                int rot = count == 4 ? 3 : count;
                Clean();
                G.warehouse.FindSpot(out var spot, out int way);
                var rack = G.PlaceShelf(RawKind.Grain, spot, way);
                Check(rack != null && G.warehouse.Store(RawKind.Grain, 24) == 0, "a estante de grão leva 24 sacos");
                var bp = Melter("Caixas", s => { s.count = count; if (count == 2) s.size = new Vector3(0.5f, 0.3f, 0.45f); if (count == 4) { s.size = new Vector3(0.3f, 0.2f, 0.2f); s.wall = 0.02f; } });
                Vector2Int at = C(12, 14), ahead = Dir.Cell(rot);
                int money = G.Money;
                var m = G.PlaceMachine(bp, at, rot);
                Check(m != null && money - G.Money == Balance.PlasticPrice && m.cells.Count == 4, $"coloca-se por {money - G.Money} € e ocupa {m?.cells.Count} células");
                if (m == null) continue;
                G.PlaceBelts(Way(at + ahead, at + ahead * 4).ToList(), true);
                var bin = G.PlaceBin(at + ahead * 5, rot);
                G.RefreshBelts();
                Check(m.Starved && m.grain.Stock == 0, "sem grão, espera");
                bool low = false;
                yield return Run(90, () => m.Made >= count * 3, () =>
                {
                    foreach (var p in m.Core.Inside) low |= float.IsNaN(p.t.position.x) || p.t.position.y - p.HalfHeight < BeltPath.Top - 0.1f;
                });
                var (why, _) = (m.grain.Trouble, 0);
                Check(m.Made >= count * 3, $"virado para {rot}, de {count} em {count}: fez {m.Made}, tem {m.grain.Stock:0.00} sacos ({why}; {m.Core.Plastic.Doing}; {string.Join(", ", G.warehouse.trucks.Select(t => t.State))})");
                Check(!low, "nenhuma peça entra no tapete");
                G.RemoveEntity(bin);
                G.RefreshBelts();
                var end = (Belt)G.grid[at + ahead * 4];
                yield return Run(20, () => end.Pieces.Any());
                Check(end.Pieces.FirstOrDefault() is PartItem got && got.Shape.substance == Substance.Plástico && Mathf.Abs(got.t.localScale.x - PartItem.Scale) < 1e-4f && Vector3.Angle(got.t.up, Vector3.up) < 1, "a peça chega de pé ao fim do tapete");
                int kept = m.Core.Inside.Count(), did = m.Made;
                float used = did * Plastic.Made(bp.steps[0]).volume, sacks = G.warehouse.Stored(RawKind.Grain) + m.grain.Stock + G.warehouse.trucks.Sum(t => t.Load?.count ?? 0);
                Check(Mathf.Abs(24 - sacks - used) < 0.05f + Plastic.Made(bp.steps[0]).volume * count, $"só gasta o volume das peças: faltam {24 - sacks:0.000} sacos para {did} peças");
                // Com o tapete cheio, pára sem perder nada, e continua depois.
                yield return Run(60, () => m.Core.Blocked);
                Check(m.Core.Blocked, "com a saída tapada, pára");
                if (count == 2)
                {
                    string sheet = Sheet();
                    float stock = m.grain.Stock;
                    int inside = m.Core.Inside.Count();
                    G.Save();
                    yield return Crash();
                    m = G.grid[at] as Machine;
                    Check(m?.grain != null && Mathf.Abs(m.grain.Stock - stock) < 1e-3f && m.Core.Inside.Count() == inside && Difference(sheet, Sheet()) == "igual", $"guardar e abrir: {m?.grain?.Stock:0.00} sacos, {m?.Core.Inside.Count()} peças, {Difference(sheet, Sheet())}");
                    var moved = G.Move(m, C(12, 17), 1) as Machine;
                    Check(moved?.grain != null && Mathf.Abs(moved.grain.Stock - stock) < 1e-3f && G.warehouse.supplies.Count == 1, $"mudado de sítio, leva o grão ({moved?.grain?.Stock:0.00})");
                    var line = G.lines.Copy(0, new Entity[] { moved });
                    Check(line != null && line.machines[0].grain == 0 && line.Value == Balance.PlasticPrice, $"a cópia vale {line?.Value} € e vem sem grão");
                    m = moved;
                }
                G.RemoveEntity(m);
                Check(G.warehouse.supplies.Count == 0, "apagado, a empilhadora deixa de o servir");
                yield return Run(12);
                Check(G.warehouse.trucks.All(t => t.Load == null), $"a empilhadora fica livre ({string.Join(", ", G.warehouse.trucks.Select(t => t.State))})");
            }
            {
                Clean();
                var m = G.PlaceMachine(Melter("Sozinho"), C(12, 14), 0);
                yield return Run(3);
                Check(m.grain.Trouble == "Falta uma estante de grão de plástico", "sem estante, diz: " + m.grain.Trouble);
                G.warehouse.FindSpot(out var spot, out int way);
                G.PlaceShelf(RawKind.Grain, spot, way);
                Check(m.grain.Trouble == "Acabou o grão de plástico no armazém", "com a estante vazia, diz: " + m.grain.Trouble);
                G.PlaceBelts(Way(C(13, 11), C(13, 10)).ToList(), true);
                G.RefreshBelts();
                Check(m.grain.Trouble == "A empilhadora não chega ao depósito", "com o caminho tapado, diz: " + m.grain.Trouble);
                Check(m.Core.Empty && m.Made == 0, "sem grão não faz nada");
                // Uma peça de plástico trabalha-se como as outras.
                var box = Plastic.Made(Plastic.Step());
                var hole1 = Processor.Apply(box, new ToolStep { type = ToolType.Broca, diameter = 0.1f, pos = new Vector3(0.5f, 0.5f, 0.5f) });
                Check(!hole1.missed && hole1.main.substance == Substance.Plástico, "fura-se");
                var hot = new PartItem(box, G.world) { Heat = Plastic.Heat };
                Check(hot.Hot && hot.ColdIn < 8 && GlassPlant.Refuses(PlantKind.Arrefecer, hot) == null && GlassPlant.Refuses(PlantKind.Reciclar, hot) != null, $"sai quente ({hot.ColdIn:0.0} s ao ar), entra no túnel de arrefecer e não na de reciclar vidro");
                hot.Destroy();
            }
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        IEnumerator PlasticClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(500000);
            g.ResizeWarehouse(20, 30);
            g.warehouse.FindSpot(out var spot, out int way);
            g.PlaceShelf(RawKind.Grain, spot, way);
            g.warehouse.Store(RawKind.Grain, 24);
            g.simSpeed = 1;
            g.OpenWorkshop(null);
            yield return Wait(0.8f);
            yield return ClickUi("ws-material-Plástico");
            yield return Wait(0.4f);
            Shot("material");
            yield return Wait(0.2f);
            yield return ClickUi("ws-add");
            yield return Wait(0.4f);
            Shot("juntar");
            yield return Wait(0.2f);
            yield return ClickUi("kind-plastic");
            yield return Wait(1);
            Check(g.workshop.Draft.IsPlastic, "o forno de plástico abre na Oficina");
            Shot("oficina");
            yield return Wait(0.3f);
            yield return ClickUi("ws-mould-2");
            yield return Wait(0.8f);
            Check(g.workshop.Draft.steps[0].count == 2, "duas peças de cada vez");
            yield return ClickUi("ws-edge-soft");
            yield return Wait(0.8f);
            Check(g.workshop.Draft.steps[0].soft && Plastic.Why(g.workshop.Draft.steps[0]) == null, "cantos redondos");
            Shot("redondos");
            yield return Wait(0.3f);
            g.workshop.StartTest();
            for (int i = 0; i < 9; i++) { yield return Wait(0.8f); Shot("ensaio_" + i); }
            yield return Wait(0.3f);
            var b = g.workshop.Draft.Clone(false);
            g.CloseWorkshop(null);
            b.name = "Caixas de plástico";
            g.library.Save(b);
            yield return Wait(0.5f);
            var at = new Vector2Int(9, 10);
            g.build.SetMode(BuildMode.Machine, b);
            g.rig.LookAt(new Vector3(9, 0, 9.5f), 8, 30, 45);
            yield return Wait(0.5f);
            yield return MoveTo(ScreenOf(at, 0));
            yield return Wait(0.5f);
            Shot("colocar");
            yield return Wait(0.2f);
            yield return Click(ScreenOf(at, 0));
            yield return Wait(0.4f);
            var m = g.grid[at] as Machine;
            Check(m != null, "fica no chão com um clique");
            g.build.SetMode(BuildMode.Select);
            if (m == null) yield break;
            g.PlaceBelts(new[] { 1, 2, 3, 4 }.Select(i => at + Dir.Cell(m.rot) * i).ToList(), true);
            g.RefreshBelts();
            yield return Wait(0.4f);
            yield return Click(ScreenOf(at, 0));
            yield return Wait(0.5f);
            Shot("cartao");
            yield return Wait(0.2f);
            g.simSpeed = 4;
            yield return Until(() => m.grain.fetcher is Forklift f && f.Load != null && (f.Position - m.grain.StandWorld).magnitude < 0.5f, 30);
            g.simSpeed = 1;
            g.rig.LookAt(new Vector3(9.4f, 0.7f, 8.6f), 4.6f, 60, 24);
            for (int i = 0; i < 6; i++) { yield return Wait(0.7f); Shot("encher_" + i); }
            yield return Until(() => m.grain.Stock > 1, 10);
            Check(m.grain.Stock > 1, "a empilhadora encheu o depósito");
            g.rig.LookAt(new Vector3(9, 0.8f, 10.2f), 3.6f, 150, 22);
            for (int i = 0; i < 14; i++) { yield return Wait(0.55f); Shot("trabalha_" + i); }
            Check(m.Made > 0, $"fez {m.Made} peças");
            yield return ClickUi("card-details");
            yield return Wait(0.6f);
            Shot("pagina");
            yield return Wait(0.2f);
        }
    }
}
