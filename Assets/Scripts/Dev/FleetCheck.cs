using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>As oito empilhadoras ao mesmo tempo, uma conduzida à mão, e a fábrica guardada com elas.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator Fleet()
        {
            var w = G.warehouse;
            foreach (var e in G.grid.entities.Where(e => e.Removable).ToList()) G.RemoveEntity(e);
            SetMoney(100000);
            RawKind cube = RawForm.Cubo, bar = new RawKind(RawForm.Barra, Substance.Ferro), sheet = new RawKind(RawForm.Chapa, Substance.Alumínio);
            var kinds = new[] { cube, bar, sheet };
            foreach (var k in kinds)
            {
                w.FindSpot(out var at, out int rot);
                w.Add(k, at, rot, G.world).Add(12);
            }
            int money = G.Money;
            // Com -duas, só as do princípio, para comparar o que fazem.
            var args = System.Environment.GetCommandLineArgs();
            int at0 = System.Array.IndexOf(args, "-quantas");
            int most = at0 < 0 ? 8 : int.Parse(args[at0 + 1]);
            bool two = most < 8;
            for (int type = Forklift.Small; w.trucks.Count < most && type < Forklift.Types; type++) Check(G.AddForklift(type)?.type == type, $"junta-se a {Forklift.NameOf(type)}");
            Check(G.Money == money, "são todas grátis");
            int many = w.trucks.Count;
            if (!two)
            {
            Check(w.trucks.Count == 8 && G.AddForklift(2) == null, "cabem oito, e a nona é recusada");
            Check(w.trucks.Select(f => f.color).Distinct().Count() == 8, "cada uma tem a sua cor de trajeto");
            var spots = w.trucks.Select(w.PlaceOf).ToList();
            float apart = 99;
            for (int i = 0; i < 8; i++) for (int j = 0; j < i; j++) apart = Mathf.Min(apart, (spots[i] - spots[j]).magnitude);
            Check(apart >= 2, $"esperam em sítios separados ({apart:0.0} m)");
            }

            G.SetRaw(cube);
            var second = G.PlaceDock(bar, C(8, 11), 1);
            var third = G.PlaceDock(sheet, C(8, 3), 1);
            Check(second != null && third != null, "cabem três entradas");
            if (second == null || third == null) yield break;
            G.PlaceBelts(Way(Dock.Out, Delivery.In), true);
            G.PlaceBelts(Way(second.OutCell, C(14, 11), C(14, 7)), true);
            G.PlaceBelts(Way(third.OutCell, C(16, 3), C(16, 7)), true);
            var all = w.trucks.ToArray();
            int crossing = 0, n = 0;
            var pairs = new Dictionary<string, float>();
            float[] still = new float[8], worst = new float[8];
            string[] where = new string[8];
            var was = new Vector3[8];
            int ordered = 36, fed = w.Fed, stowed = w.Stowed;
            int Whole(RawKind k) => w.Outside(k) + w.Stored(k) + all.Sum(f => f.Load != null && f.Load.kind == k ? f.Load.count : 0) + w.docks.Sum(d => d.Stock().TryGetValue(k, out int had) ? had : 0) + w.docks.Where(d => d.Wanted == k).Sum(d => d.Sent);
            int sent = w.docks.Sum(d => d.Sent);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            float time = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-pressa") >= 0 ? 5 : 480;
            yield return Run(time, null, () =>
            {
                n++;
                foreach (var k in kinds) if (w.Outside(k) <= 6 && w.Stored(k) <= 18) { w.Order(k, 12); ordered += 12; }
                for (int i = 0; i < many; i++)
                {
                    var f = all[i];
                    bool waits = f.Doing == "À espera" || f.Mood == "fila" || (f.Load != null && f.Serving != null && (f.Position - f.Serving.StandWorld).sqrMagnitude < 1.1f);
                    still[i] = waits || (f.Position - was[i]).sqrMagnitude > 1e-8f ? 0 : still[i] + Step;
                    if (still[i] > worst[i]) (worst[i], where[i]) = (still[i], f.Trace);
                    was[i] = f.Position;
                    for (int j = 0; j < i; j++) if ((all[j].Position - f.Position).sqrMagnitude < 1.2f)
                    {
                        crossing++;
                        if (crossing % 150 == 1 && crossing < 3000) Debug.Log($"[Jogo] #{n * Step:0.0} s: {f.Trace} | {all[j].Trace}");
                        string k = string.CompareOrdinal(f.Mood, all[j].Mood) < 0 ? f.Mood + "+" + all[j].Mood : all[j].Mood + "+" + f.Mood;
                        pairs[k] = (pairs.TryGetValue(k, out float had) ? had : 0) + Step;
                    }
                }
            });
            Debug.Log($"[Jogo] oito em {time / 60:0} minutos: {w.Fed - fed} levadas às entradas, {w.Stowed - stowed} arrumadas, {clock.Elapsed.TotalMilliseconds / n:0.00} ms por passo; em cima umas das outras {crossing * Step:0.0} s");
            if (crossing > 0) Debug.Log("[Jogo] em cima: " + string.Join(", ", pairs.OrderByDescending(p => p.Value).Take(12).Select(p => $"{p.Key} {p.Value:0.0}")));
            for (int i = 0; i < many; i++) Debug.Log($"[Jogo] {w.NameOf(all[i])}: {all[i].Fed} e {all[i].Stowed}, perdida {all[i].Lost}, parada {worst[i]:0.0} s ({where[i]})");

            var moods = new SortedDictionary<string, float>();
            int whole = kinds.Sum(Whole) - sent;
            Check(whole == ordered, $"não se perde material ({whole} de {ordered})");

            if (System.Array.IndexOf(args, "-mapa") >= 0)
            {
                var busy = w.Roads();
                var lots = w.trucks.Select(w.PlaceOf).ToList();
                for (int z = FactoryGrid.StoreNorth + 1; z >= FactoryGrid.StoreSouth - 2; z--)
                {
                    string row = "";
                    for (int x = FactoryGrid.StoreWest - 1; x <= 6; x++)
                    {
                        var c = C(x, z);
                        int at = lots.FindIndex(p => (p - new Vector3(x, 0, z)).sqrMagnitude < 0.2f);
                        row += at >= 0 ? at.ToString() : !w.Free(c) ? "#" : busy.Contains(c) ? "." : " ";
                    }
                    Debug.Log($"[Jogo] {z,3} |{row}|");
                }
                foreach (var f in w.trucks) Debug.Log("[Jogo] " + f.Trace);
            }
            // O que conseguem levar quando não falta nada nas estantes, e quanto demoram a arrumar um pátio cheio.
            (int fed, int stowed, float clear, int crossed) Best = default;
            IEnumerator Rush()
            {
                foreach (var k in kinds) while (w.Outside(k) > 0) yield return Run(5);
                foreach (var s in w.shelves) if (s.Count > 0) while (s.Full() >= 0) s.Take(s.Full()).Destroy();
                for (int i = 0; i < Yard.Bays; i++) w.yard.Land(i, kinds[i % 3], 6);
                var from = w.trucks.Select(f => f.Position).ToArray();
                float t = 0;
                yield return Run(400, () => w.yard.Landings().Count == 0, () => { t += Step; Moods(); });
                Tell("pátio");
                Best.clear = t;
                moods.Clear();
                w.Endless = true;
                int f0 = w.Fed;
                yield return Run(180, null, () => { Moods(); for (int i = 0; i < many; i++) for (int j = 0; j < i; j++) if ((w.trucks[j].Position - w.trucks[i].Position).sqrMagnitude < 1.2f) Best.crossed++; });
                Best.fed = w.Fed - f0;
                w.Endless = false;
                Tell("entradas");
            }
            void Moods() { foreach (var f in w.trucks) moods[f.Mood] = (moods.TryGetValue(f.Mood, out float had) ? had : 0) + Step; }
            void Tell(string what) => Debug.Log($"[Jogo] {many} {what}: " + string.Join(", ", moods.Select(m => $"{m.Key} {m.Value:0}")));
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-pressa") >= 0)
            {
                yield return Rush();
                Debug.Log($"[Jogo] {many} empilhadoras: pátio cheio arrumado em {Best.clear:0} s; {Best.fed} cargas às entradas em 3 minutos; em cima umas das outras {Best.crossed * Step:0.0} s");
                yield break;
            }
            yield return Rush();
            Debug.Log($"[Jogo] {many} empilhadoras: pátio cheio arrumado em {Best.clear:0} s; {Best.fed} cargas às entradas em 3 minutos; em cima umas das outras {Best.crossed * Step:0.0} s");
            // As duas do princípio arrumam-no em 129 s e levam 21. Num armazém deste tamanho é o espaço que manda: mais não levam mais, mas não podem levar muito menos.
            if (!two) Check(Best.clear < 160 && Best.fed >= 17, "muitas num armazém pequeno quase não se estorvam");
            foreach (var s in w.shelves) while (s.Full() >= 0) s.Take(s.Full()).Destroy();
            foreach (var d in w.docks) d.ClearStock();
            if (two) yield break;
            Check(all.Where(f => f.Feeds).Count(f => f.Fed > 0) >= 4, "quase todas abastecem");
            Check(all.Where(f => !f.Feeds).All(f => f.Fed == 0), "a rasteira e a dos bidões não abastecem entradas");
            Check(all.First(f => f.Short).Stowed > 0, "a rasteira arruma cargas do pátio");
            Check(all.All(f => f.Lost == 0), "têm sempre caminho");
            Check(worst.Max() < 25, $"nenhuma fica presa ({worst.Max():0.0} s)");
            Check(crossing * Step < time * 0.1f, $"quase nunca se atravessam ({crossing * Step:0.0} s)");

            // Tirar uma que leva carga: o material não se perde.
            foreach (var k in kinds) w.Order(k, 12);
            yield return Run(150, () => w.trucks.Any(f => f.Load != null));
            ordered = kinds.Sum(Whole);
            sent = 0;
            var loaded = w.trucks.First(f => f.Load != null);
            G.RemoveForklift(loaded);
            yield return Run(200, () => w.Outside(cube) + w.Outside(bar) + w.Outside(sheet) > 0 || w.trucks.All(f => f.Load == null));
            all = w.trucks.ToArray();
            whole = kinds.Sum(Whole) - sent;
            Check(whole == ordered, $"tirar uma que ia carregada não perde nada ({whole} de {ordered})");
            while (w.trucks.Count > 1) G.RemoveForklift(w.trucks[w.trucks.Count - 1]);
            Check(!G.RemoveForklift(w.trucks[0]) && w.trucks.Count == 1, "fica sempre uma");
            int before = w.Fed;
            yield return Run(90);
            Check(w.Fed > before, "e essa continua a trabalhar");
        }

        IEnumerator Hands()
        {
            var w = G.warehouse;
            RawKind cube = RawForm.Cubo, bar = new RawKind(RawForm.Barra, Substance.Ferro);
            foreach (var e in G.grid.entities.Where(e => e is Shelf || e is Belt).ToList()) G.RemoveEntity(e);
            // Com a entrada parada, as outras não mexem na estante.
            G.HaltEntry(G.dock, true);
            var shelf = G.PlaceShelf(cube, C(-12, 4), 1);
            shelf.Add(24);
            var truck = G.AddForklift(Forklift.Small + (int)ForkliftKind.Contrapeso);
            yield return Run(1);
            G.DriveForklift(truck);
            Check(G.Driving && truck.Manual && truck.Still, "entra-se na empilhadora e fica-se a conduzir");
            if (!G.Driving) yield break;
            var (d, seat) = (truck.Driver, G.Seat);
            if (truck.Load != null) { Check(false, "ia carregada: o ensaio precisa dela vazia"); yield break; }
            IEnumerator Keys(float time, ForkliftDriver.Controls c, System.Func<bool> until = null)
            {
                seat.forced = c;
                for (float left = time; left > 0 && (until == null || !until()); left -= 0.02f) { G.Drive(0.02f, false, true); G.Simulate(0.02f / G.simSpeed); if ((int)(left * 50) % 40 == 0) yield return null; }
                seat.forced = default(ForkliftDriver.Controls);
            }
            void Put(Vector3 to, float yaw, float back, float lift) => d.Begin(new Vector3(to.x, 0, to.z) - Quaternion.Euler(0, yaw, 0) * Vector3.forward * (d.model.spec.load + back), yaw, lift, 0, null);

            // Tira uma carga de cada andar e põe-na outra vez.
            foreach (int slot in new[] { 0, 2 })
            {
                var at = shelf.SlotWorld(slot);
                Put(at, shelf.Facing, 1.5f, at.y + 0.06f);
                yield return Keys(6, new ForkliftDriver.Controls { go = 0.4f }, () => ((d.at - at) is var o && new Vector2(o.x, o.z).magnitude < d.model.spec.load + 0.05f));
                yield return Keys(1, new ForkliftDriver.Controls { brake = true });
                int had = shelf.Count;
                yield return Keys(1.2f, new ForkliftDriver.Controls { lift = 1 });
                Check(truck.Load != null && shelf.Count == had - 6 && d.Carried != null, $"os garfos apanham a carga do lugar {slot} ({shelf.Count} de {had}; a {(d.at - at).magnitude:0.00})");
                if (truck.Load == null) continue;
                yield return Keys(4, new ForkliftDriver.Controls { go = -0.5f }, () => (d.at - at).magnitude > 4);
                Check((d.at - at).magnitude > 3, $"recua com ela ({(d.at - at).magnitude:0.0} m, {d.Bumps} pancadas)");
                yield return Keys(8, new ForkliftDriver.Controls { go = 0.4f }, () => ((d.at - at) is var o && new Vector2(o.x, o.z).magnitude < d.model.spec.load + 0.05f));
                yield return Keys(1, new ForkliftDriver.Controls { brake = true });
                yield return Keys(3, new ForkliftDriver.Controls { lift = -1 }, () => truck.Load == null);
                Check(truck.Load == null && shelf.Count == had, $"e volta a pousá-la ({shelf.Count} de {had})");
            }

            // Da estante para a mesa da entrada.
            G.dock.ClearStock();
            G.SetRaw(cube);
            var first = shelf.SlotWorld(0);
            Put(first, shelf.Facing, 0, first.y + 0.06f);
            yield return Keys(1.5f, new ForkliftDriver.Controls { lift = 1 });
            var load = truck.Load;
            Check(load != null, "apanha outra");
            if (load == null) yield break;
            Vector3 table = G.dock.Edge - Dir.World(G.dock.rot) * (load.Width / 2 + 1.2f);
            var held = G.SeatFloor.Hold(load);
            (held.at, held.yaw) = (new Vector3(table.x, 0.604f, table.z), G.dock.Facing);
            d.Begin(new Vector3(table.x, 0, table.z) - Quaternion.Euler(0, G.dock.Facing, 0) * Vector3.forward * d.model.spec.load, G.dock.Facing, 0.7f, 0, held);
            yield return Keys(6, new ForkliftDriver.Controls { go = 0.3f }, () => Mathf.Abs(Vector3.Dot(G.dock.Edge - d.Carried.at, Dir.World(G.dock.rot))) < load.Width / 2 + 0.08f);
            yield return Keys(0.6f, new ForkliftDriver.Controls { brake = true });
            yield return Keys(3, new ForkliftDriver.Controls { lift = -1 }, () => truck.Load == null);
            if (truck.Load != null) Debug.Log($"[Jogo] não larga: {G.SeatFloor.yard.Refuse(d.Carried)}; base a {d.Carried.at.y:0.00}, {d.Carried.at.x:0.00}, {d.Carried.at.z:0.00}");
            Check(truck.Load == null && G.dock.Count >= 6, $"despeja-a na mesa da entrada ({G.dock.Count} peças)");

            G.HaltEntry(G.dock, false);
            G.PlaceBelts(Way(Dock.Out, Delivery.In), true);

            // Contra uma parede não passa, e ao sair volta ao trabalho.
            Put(shelf.SlotWorld(1), shelf.Facing + 180, -1, 0.3f);
            yield return Keys(12, new ForkliftDriver.Controls { go = 1 });
            Check(G.grid[C(Mathf.RoundToInt(d.at.x), Mathf.RoundToInt(d.at.z))] == null, $"não atravessa o que está no caminho (parou em {d.at.x:0.0}, {d.at.z:0.0}; {d.Bumps} pancadas)");
            G.LeaveForklift();
            Check(!G.Driving && !truck.Still && truck.Driver == null, "sai-se e ela fica por sua conta");
            G.RemoveForklift(w.trucks[0]);
            int fed = truck.Fed;
            yield return Run(120);
            Check(truck.Fed > fed && truck.Lost < 3, $"e volta a trabalhar sozinha ({truck.Fed - fed} cargas)");

            // Conduzir a meio do trabalho, com carga, e devolvê-la.
            shelf.Add(18);
            G.dock.ClearStock();
            yield return Run(90, () => truck.Load != null);
            if (truck.Load == null) Debug.Log($"[Jogo] estante {shelf.Count}, mesa {G.dock.Count}: {truck.Trace}");
            int total = shelf.Count + (truck.Load?.count ?? 0) + G.dock.Count + G.dock.Sent;
            G.DriveForklift(truck);
            (d, seat) = (truck.Driver, G.Seat);
            Check(d.Carried != null, "pega-se nela com a carga que levava");
            yield return Keys(1, new ForkliftDriver.Controls { go = -0.6f });
            G.LeaveForklift();
            yield return Run(60);
            int now = shelf.Count + (truck.Load?.count ?? 0) + G.dock.Count + G.dock.Sent + w.Outside(cube);
            Check(now == total, $"e a carga não se perde ({now} de {total})");
        }
    }
}
