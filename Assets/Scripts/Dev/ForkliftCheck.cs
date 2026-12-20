using System.Collections;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>As empilhadoras com muito que fazer: três entradas, três materiais e camiões sempre a chegar.</summary>
    public sealed partial class GameCheck
    {
        /// <summary>Trajetos desenhados no chão: cada empilhadora anda pelo seu e só faz o que ele alcança.</summary>
        IEnumerator Tracks()
        {
            var w = G.warehouse;
            Forklift yellow = w.feeder, orange = w.receiver;
            foreach (var e in G.grid.entities.Where(e => e.Removable).ToList()) G.RemoveEntity(e);
            SetMoney(100000);
            RawKind cube = RawForm.Cubo;
            var shelf = G.PlaceShelf(cube, new Vector2Int(-12, 2), 1);
            Check(shelf != null, "a estante cabe ao fundo");
            if (shelf == null) yield break;
            Vector2Int stand = Shelf.Stand(shelf.origin, shelf.rot), table = G.dock.Stand;
            const int lane = 11;
            Debug.Log($"[Jogo] estante {stand}, entrada {table}, volta por z = {lane}");
            // A amarela dá uma volta grande entre a estante e a entrada; a laranja vai do portão à estante.
            var mine = Way(table, new Vector2Int(table.x, lane), new Vector2Int(stand.x, lane), stand).ToList();
            var hers = Way(new Vector2Int(-8, -2), new Vector2Int(-8, stand.y - 1), stand + Vector2Int.down).ToList();
            G.PaintTrack(0, mine, false);
            Check(yellow.track.Cells.Count() == mine.Distinct().Count(), "o trajeto fica no chão");
            Check(yellow.Serves(table) && yellow.Serves(shelf) && !yellow.Serves(new Vector2Int(-8, -2)), $"chega à entrada e à estante, e não ao portão. {w.About(yellow)}");
            G.PaintTrack(1, hers, false);
            Check(orange.Serves(shelf) && orange.Serves(new Vector2Int(-8, -2)), $"o outro chega ao portão e à estante. {w.About(orange)}");
            G.PlaceBelts(Way(Dock.Out, Delivery.In), true);
            G.SetRaw(cube);
            shelf.Add(18);
            w.Order(cube, 12);
            int[] fed = { yellow.Fed, orange.Fed }, stowed = { yellow.Stowed, orange.Stowed };
            int got = Got;
            bool sees = orange.Serves(table);
            (nearest, close, ticks) = (99, 0, 0);
            float north = 0, off = 0;
            bool yard = false;
            yield return Run(240, null, () =>
            {
                Drivers();
                if (w.Outside(cube) == 0 && w.Stored(cube) <= 12) w.Order(cube, 12);
                north = Mathf.Max(north, yellow.Position.z);
                yard |= yellow.InYard;
                var c = new Vector2Int(Mathf.RoundToInt(yellow.Position.x), Mathf.RoundToInt(yellow.Position.z));
                if (!yellow.track.Has(c)) off += Step;
            });
            Debug.Log($"[Jogo] com trajetos, em 4 minutos: amarela {yellow.Fed - fed[0]} abastecidas e {yellow.Stowed - stowed[0]} arrumadas, laranja {orange.Fed - fed[1]} e {orange.Stowed - stowed[1]}; {Got - got} peças; amarela {off:0} s fora da linha; mais perto {nearest:0.0}");
            Check(yellow.Fed - fed[0] > 5 && (sees || orange.Fed == fed[1]), "só abastece a entrada quem lá chega");
            Check(orange.Stowed - stowed[1] > 1 && yellow.Stowed == stowed[0] && !yard, "só a laranja vai ao pátio");
            Check(north > lane - 0.5f, $"segue o desenho, mesmo dando mais volta (até z = {north:0.0})");
            Check(off < 60, $"quase sempre em cima da linha ({off:0} s de 240 fora dela)");
            Check(nearest >= 0 && close < ticks / 500, $"não se atravessam ({nearest:0.0})");
            Check(yellow.Lost == 0 && orange.Lost == 0, "têm sempre caminho");

            // Trajetos que não levam a lado nenhum: o jogo diz o que falta, e nada se estraga.
            foreach (int i in new[] { 0, 1 })
            {
                G.ClearTrack(i);
                G.PaintTrack(i, Way(new Vector2Int(-6 - i, 10), new Vector2Int(-6 - i, 12)).ToList(), false);
            }
            shelf.Add(12);
            yield return Run(40);
            string say = w.Unlinked();
            Check(say != null, $"avisa quando nenhum trajeto serve: {say}");
            int before = w.Fed;
            G.ClearTrack(0);
            Check(!yellow.track.Any && w.Unlinked() == null, "apagar um trajeto tira o aviso");
            yield return Run(60);
            Check(w.Fed > before, "e a empilhadora volta a trabalhar, por onde quiser");

            // Uma coisa em cima do trajeto corta-o.
            G.PaintTrack(0, mine, false);
            shelf.Add(12);
            var block = G.PlaceShelf(new RawKind(RawForm.Barra, Substance.Ferro), new Vector2Int(-7, lane), 0);
            before = yellow.Fed;
            yield return Run(60);
            Check(yellow.Lost == 0 && yellow.Fed > before, $"com o trajeto {(block != null ? "tapado" : "inteiro")} continua a andar ({yellow.Fed - before} cargas)");
        }

        IEnumerator Forklifts()
        {
            var w = G.warehouse;
            Forklift[] both = { w.feeder, w.receiver };
            foreach (var e in G.grid.entities.Where(e => e.Removable).ToList()) G.RemoveEntity(e);
            SetMoney(100000);
            RawKind cube = RawForm.Cubo, bar = new RawKind(RawForm.Barra, Substance.Ferro), sheet = new RawKind(RawForm.Chapa, Substance.Alumínio);
            var kinds = new[] { cube, bar, sheet };
            foreach (var k in kinds)
            {
                w.FindSpot(out var at, out int rot);
                w.Add(k, at, rot, G.world);
            }

            // Uma entrada só, para ver o que cada uma faz segundo a segundo: -parte empilhadoras -traco.
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-traco") >= 0)
            {
                G.PlaceBelts(Way(Dock.Out, Delivery.In), true);
                G.SetRaw(cube);
                int n = 0, from = Got;
                yield return Run(100, null, () =>
                {
                    foreach (var s in w.shelves) if (s.Count < 18) s.Add(6);
                    if (n++ % 100 == 0) Debug.Log($"[Jogo] {n / 100,3} mesa {G.dock.Count,2} | " + string.Join(" | ", both.Select(f => $"{f.Trace}")));
                });
                Debug.Log($"[Jogo] {Got - from} peças em 100 s");
                yield break;
            }

            // Apagam a estante a meio da viagem: a carga volta ao pátio e as entradas não ficam sem ninguém.
            w.Order(bar, 24);
            yield return Run(300, () => both.Any(f => f.Load != null && f.Load.kind == bar && !f.InYard));
            bool loaded = both.Any(f => f.Load != null && f.Load.kind == bar);
            G.RemoveEntity(w.shelves.First(s => s.kind == bar));
            int All() => w.Outside(bar) + w.Stored(bar) + both.Sum(f => f.Load != null && f.Load.kind == bar ? f.Load.count : 0);
            int whole = All();
            yield return Run(60);
            Check(loaded && both.All(f => f.Load == null), $"sem estante, a carga volta ao pátio ({both[0].Trace} | {both[1].Trace})");
            Check(w.Homeless == bar, "e o jogo avisa que falta a estante");
            G.SetRaw(cube);
            w.shelves.First(s => s.kind == cube).Add(12);
            yield return Run(40, () => G.dock.Count > 0);
            Check(G.dock.Count > 0, "e a entrada continua a ser abastecida");
            w.FindSpot(out var again, out int turned);
            w.Add(bar, again, turned, G.world);
            yield return Run(150);
            int now = All();
            Debug.Log($"[Jogo] barras: {whole} antes de apagar, {now} no fim, {w.Stored(bar)} arrumadas");
            Check(now == whole && w.Stored(bar) == now, "com uma estante nova, arrumam tudo");

            // Os dois trabalhos à espera: primeiro a mesa vazia, e cada uma vai a sua coisa.
            G.SetRaw(cube);
            w.shelves[0].Add(12);
            w.Order(sheet, 12);
            yield return Run(200, () => w.yard.CanPick(0) || Enumerable.Range(0, Yard.Bays).Any(i => w.yard.LoadAt(i) != null));
            G.dock.ClearStock();
            bool split = false;
            yield return Run(30, () => split |= both.Any(f => f.Serving == G.dock) && both.Any(f => f.InYard));
            Check(split, "com a mesa vazia e um camião à espera, uma abastece e a outra vai ao pátio");

            // As duas a abastecer ao mesmo tempo.
            var second = G.PlaceDock(bar, C(8, 11), 1);
            var third = G.PlaceDock(sheet, C(8, 3), 1);
            Check(second != null && third != null, "cabem três entradas");
            if (second == null || third == null) yield break;
            foreach (var s in w.shelves) s.Add(24);
            bool together = false, same = false;
            yield return Run(60, null, () =>
            {
                together |= both.All(f => f.Serving != null);
                same |= both[0].Serving != null && both[0].Serving == both[1].Serving;
            });
            Check(together && !same, "com duas entradas vazias, cada uma abastece a sua");

            // Oito minutos a toda a força.
            G.PlaceBelts(Way(Dock.Out, Delivery.In), true);
            G.PlaceBelts(Way(second.OutCell, C(14, 11), C(14, 7)), true);
            G.PlaceBelts(Way(third.OutCell, C(16, 3), C(16, 7)), true);
            yield return Run(40);
            (nearest, close, ticks) = (99, 0, 0);
            float[] still = new float[2], worst = new float[2], empty = new float[3];
            string[] where = new string[2];
            var was = new Vector3[2];
            int stowed = w.Stowed, fed = w.Fed, got = Got;
            int[] one = both.Select(f => f.Stowed).ToArray(), two = both.Select(f => f.Fed).ToArray();
            const float time = 480;
            yield return Run(time, null, () =>
            {
                Drivers();
                foreach (var k in kinds) if (w.Outside(k) == 0 && w.Stored(k) <= 12) w.Order(k, 12);
                for (int i = 0; i < 2; i++)
                {
                    var f = both[i];
                    // Parada com uma tarefa, sem ser à frente da mesa, é tempo perdido.
                    bool waits = f.Doing == "À espera" || (f.Load != null && f.Serving != null && (f.Position - f.Serving.StandWorld).sqrMagnitude < 0.1f);
                    still[i] = waits || (f.Position - was[i]).sqrMagnitude > 1e-8f ? 0 : still[i] + Step;
                    if (still[i] > worst[i]) (worst[i], where[i]) = (still[i], $"{f.Doing}, em {f.Position.x:0.0}, {f.Position.z:0.0}");
                    was[i] = f.Position;
                }
                for (int i = 0; i < 3; i++) if (w.docks[i].Count == 0) empty[i] += Step;
            });
            Debug.Log($"[Jogo] em {time / 60:0} minutos: {w.Fed - fed} cargas levadas às entradas ({both[0].Fed - two[0]} e {both[1].Fed - two[1]}), {w.Stowed - stowed} arrumadas ({both[0].Stowed - one[0]} e {both[1].Stowed - one[1]}), {Got - got} peças à saída");
            Debug.Log($"[Jogo] mesas vazias: {string.Join(", ", empty.Select(e => $"{e:0} s"))}; mais perto: {nearest:0.0}; mais tempo paradas: {worst[0]:0.0} s ({where[0]}) e {worst[1]:0.0} s ({where[1]})");
            Check(both.All(f => f.Fed > 0) && both.Select((f, i) => f.Fed - two[i]).Min() > 5, "as duas abastecem");
            Check(nearest >= 0 && close < ticks / 500, $"nunca se atravessam nem passam por dentro de uma estante ({nearest:0.0}; {close * Step:0.0} s)");
            Check(worst.Max() < 12, $"nenhuma fica presa pela outra ({worst.Max():0.0} s)");
            // Três tapetes sem máquinas levam muito mais do que duas empilhadoras carregam; aqui conta é não perderem tempo.
            int did = w.Fed - fed + w.Stowed - stowed;
            Check(did >= 40, $"não perdem tempo: {did} viagens em {time / 60:0} minutos");
            Check(both.All(f => f.Lost == 0), "têm sempre caminho");
        }
    }
}
