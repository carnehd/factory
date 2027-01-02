using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Tubos de tinta e bomba (-parte tubos).</summary>
    public sealed partial class GameCheck
    {
        static Pump ThePump => G.grid.entities.OfType<Pump>().FirstOrDefault();
        static string InkOf(params Vector2Int[] cells) => string.Join(" ", cells.Select(c => G.tubes.At(c)?.ink ?? -9));

        static IEnumerable<Tube> On(params Vector2Int[] cells) => cells.SelectMany(c => G.tubes.All(c) ?? new List<Tube>()).ToList();

        /// <summary>As cores que chegam a uma cabine, por ordem.</summary>
        static string Colours(Machine m) => string.Join(" ", m.Inks.Where(i => i != Machine.NoTube).OrderBy(i => i));

        IEnumerator Tubing()
        {
            foreach (var e in G.grid.entities.Where(e => e.Removable).ToList()) G.RemoveEntity(e);
            SetMoney(20000);
            var tubes = G.tubes;
            const TubeKind soft = TubeKind.Plástico, hard = TubeKind.Aço;

            // A cabine virada para +X, com a entrada da tinta em (11, 7).
            var m = G.PlaceMachine(MachineBlueprint.Booth(0), C(10, 7), 1);
            var holes = Enumerable.Range(0, BoothRoof.Inlets).Select(i => m.go.transform.TransformPoint(BoothRoof.At(i) + Vector3.forward * Booth.Off)).ToList();
            Check(m != null && holes.Count == 12 && holes.TrueForAll(p => m.cells.Contains(C(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z)))), "a cabine tem doze entradas de tinta, todas por cima dela");
            Check(Enumerable.Range(0, 4).All(s => { var e = holes.GetRange(s * 3, 3); float x = e.Max(p => p.x) - e.Min(p => p.x), z = e.Max(p => p.z) - e.Min(p => p.z); return Mathf.Abs(Mathf.Max(x, z) - 1) < 0.01f && Mathf.Min(x, z) < 0.01f; }), "três em linha em cada um dos quatro lados");
            Check(Enumerable.Range(0, 66).All(_ => true) && (from a in holes from b in holes where a != b select (a - b).magnitude).Min() > 0.2f, "e afastadas umas das outras");

            // Preço, ligações e regras.
            int money = G.Money;
            var pump = G.PlacePump(2, C(4, 4), 0);
            Check(pump != null && money - G.Money == Balance.PumpPrice && !G.grid.Free(C(4, 4)), $"a bomba custa {Balance.PumpPrice} € e ocupa uma célula");
            money = G.Money;
            var way = Way(C(4, 4), C(11, 4), C(11, 6)).ToList();
            way.Add(C(11, 7));
            // (11, 6) fica ao lado da cabine: a caixa dela vai de z 7 a 8.
            Check(tubes.Refuse(way, soft) == null, "o tubo pode ir da bomba à cabine: " + tubes.Refuse(way, soft));
            Check(G.PlaceTube(way, soft) && money - G.Money == way.Count * 3, $"plástico: {way.Count} células a 3 € ({money - G.Money} €)");
            Check(m.bp.steps[0].color == 0 && m.Thirst == "À espera da tinta" && !m.CanEnter(C(10, 7), 1), "antes de a tinta chegar, a cabine não aceita peças");
            yield return Run(3);
            Check(m.Thirst == null && m.CanEnter(C(10, 7), 1) && m.bp.steps[0].color == 2 && pump.Feeds == 1, "a tinta chega pelo tubo e a cabine pinta com a cor da bomba");
            Check(tubes.Net(tubes.At(C(4, 4))).Count == way.Count, "está tudo ligado");

            string crossing = tubes.Refuse(Way(C(8, 2), C(8, 6)), hard);
            Check(crossing != null && crossing.Contains("cruzam"), "não se cruzam: " + crossing);
            Check(tubes.Refuse(Way(C(8, 2), C(8, 4)), hard) == null, "mas um ramal pode juntar-se");
            Check(tubes.Refuse(new[] { C(12, 7), C(11, 7) }, hard) == null, "outro tubo entra na mesma célula por outro lado: " + tubes.Refuse(new[] { C(12, 7), C(11, 7) }, hard));
            Check(tubes.Refuse(new[] { C(10, 9), C(10, 8) }, hard) == null, "e na célula da conduta também: " + tubes.Refuse(new[] { C(10, 9), C(10, 8) }, hard));
            Check(tubes.Refuse(new[] { C(0, 0), C(-1, 0) }, hard) != null, "nem para fora da fábrica");

            // Distância.
            var far = Way(C(4, 4), C(4, 13), C(16, 13));
            Check(far.Length > 20 && tubes.Refuse(far, soft) != null && tubes.Refuse(far, hard) == null, $"{far.Length} células: plástico não, aço sim. " + tubes.Refuse(far, soft));
            var most = far.Take(20).ToArray();
            Check(tubes.Refuse(most, soft) == null && tubes.Refuse(far.Take(21).ToArray(), soft) != null, "o limite do plástico é mesmo 20");
            money = G.Money;
            Check(!G.PlaceTube(far, soft) && G.Money == money && tubes.At(C(4, 8)) == null, "recusado, não gasta nem põe nada");
            var snake = Way(C(20, 0), C(20, 13), C(21, 13), C(21, 0), C(22, 0), C(22, 13), C(23, 13), C(23, 0));
            Check(snake.Length == 56 && tubes.Refuse(snake, hard) == null, "o aço chega a 56 células");

            // Duas cores.
            var other = G.PlacePump(1, C(8, 10), 0);
            string two = tubes.Beside(Way(C(8, 10), C(8, 4)), hard);
            Check(two != null && two.Contains("cores"), "não junta duas cores, e fica ao lado: " + two);
            Check(G.InkPump(other, 2) && tubes.Beside(Way(C(8, 10), C(8, 4)), hard) == null, "com a mesma cor, já junta");
            G.RemoveEntity(other);
            Check(tubes.RefusePump(C(6, 4), 1) != null && tubes.RefusePump(C(6, 4), 2) == null, "por baixo de um tubo só fica uma bomba da mesma cor");

            // Mudar a cor da bomba: limpa o tubo, e paga-se a tinta que lá estava.
            money = G.Money;
            int flush = G.FlushCost(pump, 3);
            Check(flush == Mathf.CeilToInt(way.Count * 0.5f), $"mudar de cor perde {flush} € em {way.Count} células");
            int spent = G.accounts.Today.material;
            Check(G.InkPump(pump, 3) && money - G.Money == flush && G.accounts.Today.material - spent == flush, "paga-se uma vez, e entra nas contas como material");
            yield return Run(0.5f);
            string mid = InkOf(way.ToArray());
            Check(mid.StartsWith("3") && mid.EndsWith("2") && m.bp.steps[0].color == 2, "a cor nova vai a andar pelo tubo: " + mid);
            yield return Run(3);
            Check(m.bp.steps[0].color == 3 && G.FlushCost(pump, 3) == 0, "e a cabine muda quando ela chega");

            // Uma peça a sério.
            G.PlaceBelts(Way(C(12, 7), C(15, 7)), true);
            var piece = new PartItem(PartShape.Raw(RawForm.Cubo), G.world);
            m.Reserve(piece, C(10, 7));
            m.Enter(piece, C(10, 7), 1, 0);
            yield return Run(6, () => m.Made > 0 && m.Core.Empty);
            Check(m.LastOut(C(12, 7)) is PartShape done && Coated(done, 3) > 0.999f, "a peça sai pintada com a cor do tubo");

            // Guardar e abrir.
            string sheet = Sheet();
            G.Save();
            yield return Crash();
            tubes = G.tubes;
            (m, pump) = (Cabin, ThePump);
            Check(Sheet() == sheet, "volta a abrir igual: " + Difference(sheet, Sheet()));
            Check(m.Thirst == null && m.bp.steps[0].color == 3 && pump.Ink == 3 && pump.Paid == Balance.PumpPrice, "com a cor do tubo e o preço da bomba");

            // Um ramal que se tira.
            money = G.Money;
            Check(G.PlaceTube(Way(C(8, 2), C(8, 4)), hard) && money - G.Money == 16, "um ramal de aço só paga as células novas");
            Check(tubes.At(C(8, 4)).Ways == 3 && tubes.At(C(8, 4)).kind == soft, "e junta-se em T");
            Check(tubes.Run(tubes.At(C(6, 4))).Count == 4 && tubes.Run(tubes.At(C(8, 4))).Count == 0, "um troço vai até ao ramal");
            money = G.Money;
            Check(G.CutTubes(On(C(8, 2), C(8, 3))) == 8 && G.Money == money + 8 && tubes.At(C(8, 4)).Ways == 2, "apagar devolve metade");
            G.CutTubes(On(C(7, 4)));
            Check(m.Thirst == "À espera da tinta" && pump.Feeds == 0 && tubes.At(C(8, 4)).ink < 0, "com o tubo cortado, a cabine deixa de pintar");
            Check(G.PlaceTube(new[] { C(6, 4), C(7, 4), C(8, 4) }, soft), "e liga-se outra vez");
            yield return Run(3);
            Check(m.Thirst == null, "com a tinta de volta");

            // Mudar de sítio: de graça, e só se pagam as células a mais.
            var run = tubes.Run(tubes.At(C(7, 4)));
            Check(run.Count == way.Count, "sem ramais, o troço é o tubo todo");
            money = G.Money;
            var same = Way(C(4, 4), C(4, 6), C(9, 6)).Concat(new[] { C(9, 5), C(10, 5), C(11, 5), C(11, 6), C(11, 7) }).ToList();
            int more = same.Count - run.Count;
            Check(G.PlaceTube(same, soft, run) && money - G.Money == more * 3 && tubes.At(C(7, 4)) == null, $"muda de sítio e só paga {more} células a mais");
            yield return Run(3);
            Check(m.Thirst == null && m.bp.steps[0].color == 3, "e continua a dar tinta");
            money = G.Money;
            run = tubes.Run(tubes.At(C(7, 6)));
            Check(G.PlaceTube(way, soft, run) && G.Money == money + more * 3 / 2, "o que sobra devolve metade");

            // Mudar a bomba e a cabine.
            money = G.Money;
            Check(G.Move(pump, C(2, 2), 1) is Pump moved && G.Money == money && moved.Ink == 3 && m.Thirst != null, "a bomba muda-se de graça, e o tubo fica no sítio");
            pump = ThePump;
            Check(G.Move(pump, C(4, 4), 0) != null, "e volta");
            yield return Run(3);
            Check(m.Thirst == null, "e liga-se sozinha ao tubo");
            Check(!G.CanMove(m, C(7, 4), 1) && G.CanMove(m, C(10, 9), 1), "a cabine não fica por baixo de um tubo que não é dela");
            G.Move(m, C(10, 9), 1);
            m = Cabin;
            Check(m.Thirst == "Falta o tubo de tinta", "longe do tubo, deixa de pintar");
            G.Move(m, C(10, 7), 1);
            m = Cabin;
            yield return Run(1);
            Check(m.Thirst == null, "de volta por baixo da ponta, liga-se");

            // Três tubos na mesma cabine, cada um com a sua cor.
            var right = G.PlacePump(1, C(11, 10), 0);
            Check(G.PlaceTube(Way(C(11, 10), C(11, 8)), soft) && m.Piped == 2 && m.Inks[m.Chosen] == 3 && m.bp.steps[0].color == 3, "um segundo tubo liga-se a outra entrada, e a cabine fica na cor em que estava");
            G.PlacePump(4, C(8, 7), 0);
            Check(!G.PlaceTube(Way(C(8, 7), C(9, 7)).Concat(new[] { C(10, 7), C(11, 7) }).ToArray(), soft), "não passa por uma entrada para chegar a outra");
            Check(G.PlaceTube(Way(C(8, 7), C(10, 7)), soft), "o terceiro entra por trás");
            yield return Run(2);
            Check(m.Piped == 3 && Colours(m) == "1 3 4", "ficam as três cores à escolha: " + Colours(m));
            m.Choose(m.Inks.ToList().IndexOf(1));
            Check(m.bp.steps[0].color == 1 && m.Thirst == null, "escolhida outra, muda logo");
            var next = new PartItem(PartShape.Raw(RawForm.Cubo), G.world);
            int before = m.Made;
            m.Reserve(next, C(10, 7));
            m.Enter(next, C(10, 7), 1, 0);
            yield return Run(8, () => m.Made > before && m.Core.Empty);
            Check(m.LastOut(C(12, 7)) is PartShape blue && Coated(blue, 1) > 0.999f, "e as peças saem com ela");
            G.InkPump(right, 5);
            yield return Run(2);
            Check(m.bp.steps[0].color == 5, "a bomba do tubo escolhido muda de cor, e a cabine também");
            sheet = Sheet();
            G.Save();
            yield return Crash();
            tubes = G.tubes;
            (m, pump) = (Cabin, G.grid[C(4, 4)] as Pump);
            Check(Sheet() == sheet && m.Piped == 3 && m.Inks[m.Chosen] == 5 && m.bp.steps[0].color == 5, "guarda-se a escolha");
            Check(G.CutTubes(On(C(11, 9), C(11, 8))) == 3 && m.Chosen < 0 && m.Thirst == "Escolhe a cor" && !m.CanEnter(C(10, 7), 1), "sem o escolhido, para e pede outra cor");
            m.Choose(m.Inks.ToList().IndexOf(4));
            Check(m.bp.steps[0].color == 4 && m.Thirst == null, "e volta a pintar");
            G.CutTubes(On(C(9, 7), C(10, 7)));
            Check(m.Piped == 1 && m.Inks[m.Chosen] == 3 && m.bp.steps[0].color == 3, "só com um, não há nada a escolher");
            G.CutTubes(On(C(11, 10), C(8, 7)));
            foreach (var c in new[] { C(11, 10), C(8, 7) }) G.RemoveEntity(G.grid[c]);

            // As outras direções da cabine, com o tubo a acabar mesmo na entrada do modelo.
            for (int rot = 0; rot < 4; rot++)
            {
                var b = G.PlaceMachine(MachineBlueprint.Booth(0), C(18, 9), rot);
                int fits = 0;
                // Um, dois e três tubos por cada lado de fora, na mesma célula e repartidos pelas duas. Cada um acaba na sua entrada.
                for (int d = 0; d < 4; d++)
                {
                    var side = b.cells.Where(c => !b.cells.Contains(c + Dir.Cell(d))).ToArray();
                    foreach (var plan in new[] { "0", "1", "00", "01", "11", "000", "001", "011", "111" })
                    {
                        for (int n = 0; n < plan.Length; n++) G.PlaceTube(Way(side[plan[n] - '0'] + Dir.Cell(d) * (n + 1), side[plan[n] - '0']), soft);
                        var ends = side.SelectMany(c => (tubes.All(c) ?? new List<Tube>()).Select(t => FactoryGrid.World(c) + tubes.Lines(t)[0].p.Last() - (tubes.Lines(t)[0].p.Last().sqrMagnitude > 20 ? FactoryGrid.World(c) : Vector3.zero))).ToList();
                        var holesNow = Enumerable.Range(0, BoothRoof.Inlets).Select(i => b.go.transform.TransformPoint(BoothRoof.At(i) + Vector3.forward * Booth.Off)).ToList();
                        var used = ends.Select(e => holesNow.FindIndex(h => (h - e).magnitude < 0.03f)).ToList();
                        bool good = b.Piped == plan.Length && ends.Count == plan.Length && !used.Contains(-1) && used.Distinct().Count() == used.Count && used.TrueForAll(i => i / 3 == used[0] / 3) && tubes.Touching().Count == 0;
                        if (good) fits++; else Debug.Log($"[Jogo] virada para {rot}, lado {d}, {plan}: {b.Piped} ligados, entradas {string.Join(" ", used)}, pontas {string.Join(" ", ends)}, tocam-se {string.Join(" ", tubes.Touching())}");
                        if (plan.Length == 3 && tubes.Refuse(Way(side[0] + Dir.Cell(d) * 5, side[0]), soft) == null) Check(false, "um quarto do mesmo lado não devia caber");
                        G.CutTubes(G.grid.tubes.Where(t => Enumerable.Range(0, 4).Any(n => side.Contains(t.Key - Dir.Cell(d) * n))).SelectMany(t => t.Value).ToList());
                    }
                }
                Check(fits == 36, $"virada para {rot}, de cada lado entram um, dois ou três tubos, e nenhum se toca ({fits} de 36)");
                // Os doze ao mesmo tempo, com seis no mesmo canto.
                for (int d = 0; d < 4; d++)
                {
                    var side = b.cells.Where(c => !b.cells.Contains(c + Dir.Cell(d))).ToArray();
                    for (int n = 0; n < 3; n++) { int i = side[0] == b.cells[0] || side[1] == b.cells[0] ? System.Array.IndexOf(side, b.cells[0]) : n == 2 ? 0 : n; G.PlaceTube(Way(side[i] + Dir.Cell(d) * (n + 1), side[i]), soft); }
                }
                Check(b.Piped == 12 && tubes.Touching().Count == 0, $"virada para {rot}, cabem os doze ao mesmo tempo ({b.Piped}; tocam-se {string.Join(" ", tubes.Touching())})");
                G.CutTubes(G.grid.tubes.Where(t => b.cells.Exists(c => (c - t.Key).sqrMagnitude <= 9)).SelectMany(t => t.Value).ToList());
                G.RemoveEntity(b);
            }

            // O tubo passa por cima de tudo o que há no chão.
            float tall = 0;
            string who = "";
            foreach (var e in G.grid.entities)
            {
                if (e is Machine || e is Pump || e is Shelf || e.go == null) continue;
                foreach (var r in e.go.GetComponentsInChildren<MeshRenderer>())
                    if (r.enabled && r.bounds.max.y > tall) (tall, who) = (r.bounds.max.y, e.GetType().Name + " " + r.name);
            }
            Check(tall < RealTube.High - 0.04f, $"passa por cima da entrada e da entrega ({tall:0.00} m, {who})");
            foreach (var step in new[] { new ToolStep { type = ToolType.Lamina }, new ToolStep { type = ToolType.Broca }, new ToolStep { type = ToolType.Broca, length = 1.5f }, new ToolStep { type = ToolType.Broca, cup = true, diameter = 0.4f, length = 1.5f }, new ToolStep { type = ToolType.Torno }, new ToolStep { type = ToolType.Prensa }, new ToolStep { type = ToolType.Fresa } })
            {
                var type = step.type;
                var bp = new MachineBlueprint { name = type.ToString(), steps = { step } };
                var b = G.PlaceMachine(bp, C(18, 10), 1);
                if (b == null) { Check(false, $"{type}: não coube"); continue; }
                G.PlaceBelts(Way(C(19, 10), C(22, 10)), true);
                var item = new PartItem(PartShape.Raw(type == ToolType.Molde ? RawKind.Sand : new RawKind(RawForm.Cubo, Substance.Madeira)), G.world);
                b.Reserve(item, C(18, 10));
                b.Enter(item, C(18, 10), 1, 0);
                float up = 0;
                yield return Run(6, () => b.Made > 0, () => { foreach (var r in b.go.GetComponentsInChildren<MeshRenderer>()) if (r.enabled && r.name != "Sombra") up = Mathf.Max(up, r.bounds.max.y); });
                Check(up < RealTube.High - 0.031f, $"{type}: chega a {up:0.00} m, e o tubo está a {RealTube.High:0.00} m");
                G.RemoveEntity(b);
            }

            // Elevadores e outro nível.
            G.SetLevels(2);
            Check(!G.CanPlaceLift(LiftKind.Mesa, C(7, 4), 1), "um elevador não fica onde passa um tubo");
            var lift = G.PlaceLift(LiftKind.Mesa, false, C(15, 4), 0);
            Check(lift != null && tubes.Refuse(Way(C(13, 4), C(17, 4)), soft) != null, "e um tubo não passa por um elevador: " + tubes.Refuse(Way(C(13, 4), C(17, 4)), soft));
            var round = tubes.Route(new[] { C(13, 4) }, C(17, 4));
            Check(round != null && round.Count > 4 && round.All(c => !(G.grid[c] is LiftStation)), $"desenhado com o rato, dá a volta ({round?.Count} células)");
            var high = G.PlacePump(0, C(3, 3, 1), 2);
            Check(high != null && G.PlaceTube(Way(C(3, 3, 1), C(8, 3, 1)), hard), "no segundo nível também há tubos");
            Check(tubes.At(C(5, 3, 1)).go.layer == FactoryGrid.Layer(1) && tubes.At(C(5, 3)) == null, "no teto dele");
            Check(!G.GiveSpace(1, new RectInt(8, 3, 1, 1)), "não se tira espaço com tubos no teto");
            Check(!G.SetLevels(1), "nem um nível");

            // Peso do modelo.
            foreach (var (name, near, away) in Part.Made()) if (name.StartsWith("Bomba de tinta")) Debug.Log($"[Jogo] {name}: {near} triângulos perto, {away} longe");
            var made = Part.Made().Where(p => p.name.StartsWith("Tubo ")).ToList();
            Debug.Log($"[Jogo] tubo: até {made.Max(p => p.near)} triângulos perto e {made.Max(p => p.far)} longe por célula, {made.Count} modelos");

            // Pagar.
            money = G.Money;
            var pumps = G.grid.entities.OfType<Pump>().ToList();
            int worth = pumps.Sum(p => p.Refund);
            foreach (var p in pumps) G.RemoveEntity(p);
            Check(pumps.Count == 2 && G.Money == money + worth && Cabin.Thirst != null, "apagar a bomba devolve o preço, sem a tinta gasta, e deixa a cabine sem tinta");
            SetMoney(5);
            Check(!G.PlaceTube(Way(C(2, 10), C(4, 10)), soft) && G.Money == 5 && tubes.At(C(2, 10)) == null, "sem dinheiro para o tubo todo, não põe nada");
            Check(G.PlacePump(0, C(2, 12), 0) == null && G.Money == 5, "nem a bomba");
        }
    }
}
