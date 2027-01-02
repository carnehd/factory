using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>O ecrã dos tapetes (-parte visor): o que conta e mostra, onde pode ficar, o que se paga, e guardar, rodar e abrir.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator GaugeRules()
        {
            Clean();
            G.ResizeWarehouse(30, 30);
            SetMoney(500000);
            var wood = new RawKind(RawForm.Cubo, Substance.Madeira);
            (Feeder, Belt) Put(int rate, int rot, ConveyorKind kind = ConveyorKind.Borracha)
            {
                Clean();
                var f = G.PlaceFeeder(wood, rate, C(15, 15), rot);
                Vector2Int d = Dir.Cell(rot);
                G.build.Kind = kind;
                G.PlaceBelts(Way(f.cell + d, f.cell + d * 7).ToList(), true);
                G.build.Kind = default;
                G.PlaceBin(f.cell + d * 8, rot);
                G.RefreshBelts();
                return (f, (Belt)G.grid[f.cell + d * 4]);
            }

            // ---------- Conta certo, nos quatro sentidos, e nos tapetes em que as peças encostam ----------
            foreach (var (rate, rot, kind) in new[] { (6, 0, ConveyorKind.Borracha), (12, 1, ConveyorKind.Rolos), (20, 2, ConveyorKind.Laminas), (30, 3, ConveyorKind.Atual) })
            {
                var (f, b) = Put(rate, rot, kind);
                int before = G.Money;
                Check(G.PlaceGauge(b, rot + 1 & 3) && before - G.Money == Balance.GaugePrice && b.Gauge != null, $"posto num tapete {kind}, por {before - G.Money} €");
                yield return Run(rate < 12 ? 50 : 30);
                b.Gauge.Show(true);
                Check(b.Gauge.Passed > 2 && Mathf.Abs(b.Gauge.PerMinute - rate) <= Mathf.Max(0.6f, rate * 0.05f) && b.Gauge.Speed == b.Speed && b.Speed > 0, $"a {rate} por minuto mostra {b.Gauge.PerMinute:0.0}, com {b.Gauge.Passed} peças, a {b.Gauge.Speed:0.0} células/s");
                Check(Mathf.Abs(b.Gauge.Panel.Reading(1) - b.Gauge.PerMinute) < 1.5f, $"e é o que está desenhado: {b.Gauge.Panel.Reading(1):0.0}");
            }

            // ---------- Parado, desligado e outra vez a andar ----------
            {
                var (f, b) = Put(30, 1);
                G.PlaceGauge(b, 0);
                yield return Run(20);
                float full = b.Gauge.PerMinute;
                G.SwitchThings(new Entity[] { f }, false);
                yield return Run(5);
                float slower = b.Gauge.PerMinute;
                yield return Run(12);
                Check(full > 28 && slower < full && slower > 0 && b.Gauge.PerMinute == 0 && b.Gauge.Speed > 0, $"sem peças desce de {full:0.0} para {slower:0.0} e chega a {b.Gauge.PerMinute:0.0}, com o tapete a andar");
                G.SwitchThings(new Entity[] { f }, true);
                yield return Run(12);
                Check(Mathf.Abs(b.Gauge.PerMinute - 30) < 2, $"a paragem não entra na conta: volta a {b.Gauge.PerMinute:0.0}");
                G.RemoveEntity(G.grid[C(23, 15)]);
                yield return Run(25);
                Check(b.Halted && b.Gauge.Speed == 0 && b.Gauge.PerMinute == 0, $"com a saída tapada o tapete para: {b.Gauge.Speed} células/s, {b.Gauge.PerMinute} por minuto");
                b.off = true;
                b.Gauge.Show(true);
                Check(b.Gauge.Speed == 0 && b.Gauge.Panel.State == RealLight.Parada, "desligado, zero e barra amarela");
                b.off = false;
                b.broken = Balance.RepairTime;
                b.Gauge.Show(true);
                Check(b.Gauge.Speed == 0 && b.Gauge.Panel.State == RealLight.Avaria && b.Gauge.Panel.Reading(0) == 0, "avariado, zero e barra vermelha");
                b.broken = 0;
            }

            // ---------- Onde pode ficar ----------
            {
                Clean();
                G.PlaceBelts(new[] { C(5, 5), C(6, 5), C(7, 5), C(8, 5), C(9, 5), C(9, 6), C(9, 7), C(9, 8) }.ToList(), true);
                G.RefreshBelts();
                Belt At(int x, int z) => (Belt)G.grid[C(x, z)];
                string corner = Gauge.Refuse(G.grid, At(9, 5), 2), wrong = Gauge.Refuse(G.grid, At(6, 5), 1);
                Check(corner != null && wrong != null && Gauge.Refuse(G.grid, At(6, 5), 0) == null && Gauge.Refuse(G.grid, At(6, 5), 2) == null, $"num canto não: {corner}. Na ponta também não: {wrong}");
                Check(G.PlaceGauge(At(6, 5), 0), "a direito fica");
                string near = Gauge.Refuse(G.grid, At(7, 5), 0);
                Check(near != null && Gauge.Refuse(G.grid, At(7, 5), 2) == null && Gauge.Refuse(G.grid, At(8, 5), 0) == null, $"dois seguidos do mesmo lado não: {near}");
                Check(Gauge.SlideOf(G.grid, At(8, 5), 0) < 0 && Gauge.SlideOf(G.grid, At(8, 5), 2) == 0 && Gauge.SlideOf(G.grid, At(6, 5), 0) == 0, "antes de um canto, chega-se para trás só do lado para onde o tapete vira");
                Check(Gauge.Best(G.grid, At(6, 5), Vector3.forward) == 0 && Gauge.Best(G.grid, At(6, 5), Vector3.back) == 2, "fica do lado mais longe da câmara");
                G.PlaceBin(C(6, 4), 0);
                Check(Gauge.Best(G.grid, At(6, 5), Vector3.back) == 0, "a não ser que lá esteja uma máquina");

                // O tapete muda à volta dele.
                int before = G.Money;
                G.PlaceBelts(new[] { C(6, 5), C(6, 6), C(6, 7) }.ToList(), true);
                G.RefreshBelts();
                Check(At(6, 5).gauge == 0 && At(6, 5).Gauge == null && G.Money - before == Balance.GaugePrice, $"se ali passar a haver um cruzamento, sai e devolve {G.Money - before} €");
                G.PlaceGauge(At(9, 7), 1);
                before = G.Money;
                G.RemoveEntity(At(9, 7));
                Check(G.Money - before == Balance.GaugePrice, $"apagar um tapete oferecido devolve só o ecrã: {G.Money - before} €");

                // Tapete largo.
                Clean();
                G.PlaceBelts(Way(C(5, 10), C(12, 10)).ToList(), true);
                G.RefreshBelts();
                G.PlaceGauge(At(8, 10), 2);
                G.WidenBelts(Way(C(5, 10), C(12, 10)).Select(c => (Belt)G.grid[c]).ToList(), 2, 1);
                Check(At(8, 10).gauge == 1 && G.grid[C(8, 9)] is Belt, $"alargado por cima dele, passa para o outro lado: {At(8, 10).gauge}");
                G.RemoveGauge(At(8, 10));
                Check(At(8, 10).Gauge == null && !At(8, 10).go.GetComponentsInChildren<Transform>().Any(t => t.name == "Ecrã do tapete" && t.gameObject.activeInHierarchy && t == At(8, 10).Gauge?.Root), "tirado");
                SetMoney(10);
                Check(!G.PlaceGauge(At(8, 10), 0) && At(8, 10).gauge == 0 && G.Money == 10, "sem dinheiro não se põe");
                SetMoney(500000);
            }

            // ---------- Guardar, abrir, mover e copiar ----------
            {
                var (f, b) = Put(20, 0);
                G.PlaceGauge(b, 1);
                yield return Run(15);
                var at = b.cell;
                G.Save();
                yield return Crash();
                b = (Belt)G.grid[at];
                Check(b.gauge == 2 && b.Gauge != null && b.Gauge.PerMinute == 0, "guarda-se com a fábrica");
                yield return Run(20);
                Check(Mathf.Abs(b.Gauge.PerMinute - 20) < 1.5f, $"e volta a contar: {b.Gauge.PerMinute:0.0}");
                int money = G.Money;
                var line = G.StoreLine(0, new RectInt(14, 14, 3, 11));
                Check(line != null && line.belts.Count(x => x.gauge != 0) == 1 && line.Value >= Balance.GaugePrice, $"vai com a linha guardada, que vale {line?.Value} €");
                bool put = G.PutLine(line, 0, C(5, 5), 1);
                var moved = G.grid.entities.OfType<Belt>().Where(x => x.gauge != 0).ToList();
                Check(put && moved.Count == 1 && moved[0].gauge == 3 && moved[0].Gauge != null && G.Money == money, $"rodada um quarto de volta, o ecrã roda com ela: {moved.FirstOrDefault()?.gauge}");
            }
            Clean();
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        IEnumerator GaugeClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(500000);
            g.ResizeWarehouse(26, 24);
            // As três linhas da imagem que ele mandou: rolos, borracha e a simples.
            var rows = new[] { (z: 7, k: ConveyorKind.Atual, m: Substance.Madeira, r: 12), (z: 9, k: ConveyorKind.Borracha, m: Substance.Ferro, r: 20), (z: 11, k: ConveyorKind.Rolos, m: Substance.Alumínio, r: 30) };
            foreach (var (z, k, m, r) in rows)
            {
                g.PlaceFeeder(new RawKind(RawForm.Cubo, m), r, C(5, z), 1);
                g.build.Kind = k;
                g.PlaceBelts(Enumerable.Range(6, 12).Select(x => C(x, z)).ToList(), true);
                g.PlaceBin(C(18, z), 1);
            }
            g.build.Kind = default;
            g.RefreshBelts();
            g.SetSpeed(4);
            g.rig.LookAt(new Vector3(12, 0.4f, 9), 9, 20, 46);
            yield return Wait(1);
            Belt Cell(int x, int z) => (Belt)g.grid[C(x, z)];

            // Pela página dos tapetes.
            yield return Tap(UnityEngine.InputSystem.Key.Digit2);
            yield return Wait(0.5f);
            yield return ClickUi("belt-tab-5");
            yield return Wait(0.6f);
            Shot("pagina");
            yield return Wait(0.2f);
            Check(g.build.Mode == BuildMode.Gauge && Seen(Root.Q("belt-gauge")), "o separador Acessórios tem o ecrã, e fica logo na mão");
            yield return ClickUi("belt-put");
            yield return MoveTo(ScreenOf(C(12, 9), BeltPath.Top));
            yield return Wait(0.5f);
            Shot("na_mao");
            yield return Wait(0.2f);
            int had = g.Money;
            yield return Click(ScreenOf(C(12, 9), BeltPath.Top));
            yield return Wait(0.3f);
            Check(Cell(12, 9).gauge == 1 && had - g.Money >= Balance.GaugePrice - 60, $"um clique põe-no do lado de lá: {Cell(12, 9).gauge}, {had - g.Money} €");
            yield return MoveTo(ScreenOf(C(9, 7), BeltPath.Top));
            yield return Tap(UnityEngine.InputSystem.Key.R);
            yield return Wait(0.2f);
            yield return Click(ScreenOf(C(9, 7), BeltPath.Top));
            yield return Wait(0.3f);
            Check(Cell(9, 7).gauge == 3, $"com R fica do lado de cá: {Cell(9, 7).gauge}");
            yield return MoveTo(ScreenOf(C(9, 7), BeltPath.Top));
            yield return Wait(0.4f);
            Shot("tirar");
            yield return Wait(0.2f);
            yield return Click(ScreenOf(C(9, 7), BeltPath.Top));
            yield return Wait(0.3f);
            Check(Cell(9, 7).gauge == 0, "outro clique tira-o");
            yield return Tap(UnityEngine.InputSystem.Key.Escape);
            yield return Wait(0.3f);

            // Clicando numa célula de um tapete que já lá está.
            Check(g.build.Mode == BuildMode.Select, "Esc larga o ecrã");
            yield return Click(ScreenOf(C(8, 11), BeltPath.Top));
            yield return Wait(0.5f);
            Check(Seen(Root.Q("belt-screen")), "o painel do tapete tem o botão do ecrã");
            Shot("painel");
            yield return Wait(0.2f);
            yield return ClickUi("belt-screen");
            yield return Wait(0.4f);
            Check(Cell(8, 11).gauge == 1 && g.grid.entities.OfType<Belt>().Count(b => b.gauge != 0) == 2, "põe-no na célula em que se clicou");
            yield return ClickUi("belt-screen");
            yield return Wait(0.3f);
            Check(Cell(8, 11).gauge == 0, "e o mesmo botão tira-o");
            yield return ClickUi("belt-screen");
            yield return Wait(0.3f);
            yield return Tap(UnityEngine.InputSystem.Key.Escape);
            Check(!g.hud.MenuOpen, "Esc larga o tapete");
            g.PlaceGauge(Cell(15, 7), 0);
            yield return MoveTo(new Vector2(Screen.width * 0.02f, Screen.height * 0.5f));
            yield return Wait(6);
            foreach (var (x, z, r) in new[] { (12, 9, 20), (8, 11, 30), (15, 7, 12) }.Where(t => Cell(t.Item1, t.Item2).Gauge != null))
                Check(Mathf.Abs(Cell(x, z).Gauge.Panel.Reading(1) - r) < 2, $"a linha de {r} por minuto mostra {Cell(x, z).Gauge.Panel.Reading(1):0.0} e {Cell(x, z).Gauge.Panel.Reading(0):0.0} células/s");
            Shot("tres");
            yield return Wait(0.2f);
            g.rig.LookAt(FactoryGrid.World(C(12, 9)) + Vector3.up * 0.9f, 3.4f, 12, 24);
            yield return Wait(1);
            Shot("perto");
            yield return Wait(0.2f);
            g.rig.LookAt(FactoryGrid.World(C(12, 9)) + Vector3.up * 0.9f, 4.2f, 205, 32);
            yield return Wait(1);
            Shot("tras");
            yield return Wait(0.2f);

            // Muitos ao mesmo tempo, todos à vista: quanto custam por imagem.
            foreach (int z in new[] { 3, 5, 13, 15, 17, 19 })
            {
                g.PlaceFeeder(new RawKind(RawForm.Cubo, Substance.Madeira), 30, C(5, z), 1);
                g.PlaceBelts(Enumerable.Range(6, 12).Select(x => C(x, z)).ToList(), true);
                g.PlaceBin(C(18, z), 1);
            }
            g.RefreshBelts();
            foreach (var b in g.grid.entities.OfType<Belt>().ToArray()) g.RemoveGauge(b);
            g.rig.LookAt(new Vector3(12, 0, 11), 22, 20, 55);
            yield return Wait(3);
            float took = 0;
            IEnumerator Measure() { float from = Time.realtimeSinceStartup; int n = 0; while (Time.realtimeSinceStartup - from < 2.5f) { n++; yield return null; } took = 2500f / n; }
            yield return Measure();
            float bare = took;
            foreach (int z in new[] { 3, 5, 7, 9, 11, 13, 15, 17, 19 }) for (int x = 7; x <= 17; x += 2) g.PlaceGauge(Cell(x, z), 0);
            int many = g.grid.entities.OfType<Belt>().Count(b => b.Gauge != null);
            yield return Wait(3);
            yield return Measure();
            Shot("muitos");
            yield return Wait(0.2f);
            Check(many == 54 && took - bare < 2.5f, $"{many} ecrãs à vista: de {bare:0.0} para {took:0.0} ms por imagem");
            g.SetSpeed(1);
        }
    }
}
