using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Três tubos lado a lado na mesma célula (-parte tres).</summary>
    public sealed partial class GameCheck
    {
        static string Lanes(Vector2Int c, int d) => string.Join(" ", (G.tubes.All(c) ?? new List<Tube>()).Where(t => t.Has(d)).OrderBy(t => t.Lane(d)).Select(t => t.ink));

        /// <summary>O que está ligado a quê, para ver que mexer num tubo não muda os outros.</summary>
        static string Nets(IEnumerable<Pump> pumps) => string.Join(" | ", pumps.Select(p => string.Join(" ", G.tubes.At(p.cell) is Tube t ? G.tubes.Net(t).Select(n => n.cell.ToString()).OrderBy(x => x) : new string[0])));

        void Clean()
        {
            G.CutTubes(G.grid.tubes.Values.SelectMany(t => t).ToList());
            foreach (var e in G.grid.entities.Where(e => e.Removable).ToList()) G.RemoveEntity(e);
            SetMoney(1000000);
        }

        IEnumerator SideBySide()
        {
            Clean();
            var tubes = G.tubes;
            const TubeKind soft = TubeKind.Plástico, hard = TubeKind.Aço;

            // Um ficheiro de antes, sem lugares, abre igual.
            G.PlacePump(0, C(2, 2), 0);
            G.PlaceTube(Way(C(2, 2), C(8, 2), C(8, 6)), soft);
            Check(G.tubes.Save().All(t => t.at == 0) && JsonUtility.FromJson<FactoryData.TubeData>("{\"cell\":{\"x\":1,\"y\":2},\"kind\":1,\"links\":5}").at == 0, "um tubo sozinho anda ao meio, como os que já estavam guardados");
            Clean();

            // Três bombas, três cores, uma cabine: seguem a par, viram juntos e cada um entra na sua entrada.
            var m = G.PlaceMachine(MachineBlueprint.Booth(0), C(14, 8), 2);
            var pumps = new[] { G.PlacePump(0, C(2, 3), 0), G.PlacePump(1, C(2, 4), 0), G.PlacePump(2, C(2, 5), 0) };
            // Virada para -Z: a frente é (14, 7) e (15, 7).
            Check(m.cells.Contains(C(14, 7)) && m.cells.Contains(C(15, 7)), "a cabine está virada para onde se quer");
            int money = G.Money;
            var ways = new[]
            {
                Way(C(2, 3), C(3, 3), C(3, 4), C(14, 4), C(14, 7)),
                Way(C(2, 4), C(14, 4), C(14, 7)),
                Way(C(2, 5), C(3, 5), C(3, 4), C(14, 4), C(14, 7))
            };
            string[] no = new string[3];
            for (int i = 0; i < 3; i++) { no[i] = tubes.Refuse(ways[i], hard); G.PlaceTube(ways[i], hard); }
            yield return Run(6);
            Check(no.All(n => n == null), "três tubos cabem na mesma célula: " + string.Join(" / ", no.Where(n => n != null)));
            Check(money - G.Money == ways.Sum(w => w.Length) * 8, $"cada um paga as suas células ({money - G.Money} €)");
            Check(m.Piped == 3 && Colours(m) == "0 1 2", "cada um entra na sua entrada, com a sua cor: " + Colours(m));
            Check(tubes.All(C(8, 4)).Count == 3 && Lanes(C(8, 4), 1) == "0 1 2" && Lanes(C(10, 4), 3) == "0 1 2", "vão a par, sem trocar de ordem: " + Lanes(C(8, 4), 1));
            Check(Lanes(C(14, 6), 0) == "2 1 0", "e viram juntos: " + Lanes(C(14, 6), 0));
            Check(tubes.Touching().Count == 0, "nenhum toca noutro: " + string.Join(" ", tubes.Touching()));
            Check(tubes.Refuse(Way(C(6, 6), C(6, 4), C(10, 4)), hard) is string full && full.Contains("três"), "um quarto já não cabe: " + tubes.Refuse(Way(C(6, 6), C(6, 4), C(10, 4)), hard));
            Check(tubes.Refuse(Way(C(5, 1), C(5, 8)), hard) != null, "e nenhum outro atravessa os três");

            // Guardar e abrir.
            string sheet = Sheet();
            G.Save();
            yield return Crash();
            tubes = G.tubes;
            m = Cabin;
            Check(Sheet() == sheet && m.Piped == 3 && tubes.Touching().Count == 0, "volta a abrir igual: " + Difference(sheet, Sheet()));
            pumps = G.grid.entities.OfType<Pump>().OrderBy(p => p.cell.y).ToArray();

            // Apagar, mudar de cor e mudar de sítio só mexe naquele.
            var middle = tubes.Run(tubes.At(C(2, 4)));
            Check(middle.Count == ways[1].Length, "um clique leva só o do meio");
            money = G.Money;
            int cost = G.FlushCost(pumps[1], 5);
            Check(cost == Mathf.CeilToInt(middle.Count * 0.5f) && G.InkPump(pumps[1], 5), $"mudar a cor de uma bomba só perde a tinta do tubo dela ({cost} €)");
            yield return Run(6);
            Check(Colours(m) == "0 2 5", "e os outros ficam na mesma: " + Colours(m));
            money = G.Money;
            Check(G.CutTubes(middle) == middle.Count * 4 && m.Piped == 2 && tubes.All(C(8, 4)).Count == 2, "apagar o do meio deixa os outros dois");
            Check(G.PlaceTube(ways[1], soft), "o de plástico volta a caber entre os dois de aço");
            yield return Run(6);
            Check(Lanes(C(8, 4), 1) == "0 5 2" && m.Piped == 3 && tubes.Touching().Count == 0, "e a cabine volta a ter as três cores");
            // Sair do grupo: cada um só para o seu lado.
            Check(tubes.Refuse(Way(C(8, 4), C(8, 7)), hard, null, tubes.All(C(8, 4)).Find(t => t.ink == 0)) is string side && side.Contains("lado"), "o de baixo não sai para cima: " + tubes.Refuse(Way(C(8, 4), C(8, 7)), hard, null, tubes.All(C(8, 4)).Find(t => t.ink == 0)));
            Check(tubes.Refuse(Way(C(8, 4), C(8, 7)), hard, null, tubes.All(C(8, 4)).Find(t => t.ink == 5)) != null, "o do meio também não, com o de cima no caminho");
            Check(tubes.Refuse(Way(C(8, 4), C(8, 7)), hard, null, tubes.All(C(8, 4)).Find(t => t.ink == 2)) == null && tubes.Refuse(Way(C(8, 4), C(8, 1)), hard, null, tubes.All(C(8, 4)).Find(t => t.ink == 0)) == null, "o de cima sai para cima e o de baixo para baixo");
            G.PlaceTube(Way(C(8, 4), C(8, 7)), hard, null, tubes.All(C(8, 4)).Find(t => t.ink == 2));
            Check(tubes.At(C(8, 7)).ink >= 0 || tubes.Net(tubes.At(C(8, 7))).Exists(t => t.ink == 2), "um ramal junta-se ao tubo certo");
            Check(tubes.Touching().Count == 0, "sem tocar nos outros");
            // Mudar um deles.
            var top = tubes.Run(tubes.At(C(2, 5)));
            money = G.Money;
            Check(G.PlaceTube(Way(C(2, 5), C(2, 7), C(8, 7)), hard, top) && tubes.All(C(5, 4)).Count == 2 && tubes.All(C(9, 4)).Count == 3, "mudar um troço leva só esse");
            // Bombas e cabines por baixo.
            Check(tubes.RefusePump(C(10, 4), 5) is string many && many.Contains("vários"), "uma bomba não fica por baixo de três tubos: " + tubes.RefusePump(C(10, 4), 5));
            Check(tubes.Refuse(Way(C(1, 4), C(6, 4)), hard) != null, "e por cima de uma bomba só passa o tubo dela: " + tubes.Refuse(Way(C(1, 4), C(6, 4)), hard));
            Check(!G.CanMove(m, C(10, 5), 2) && G.CanMove(m, C(20, 11), 2), "a cabine não fica por baixo de tubos que não são dela");
            G.Move(m, C(20, 11), 2);
            Check(G.Move(Cabin, C(14, 8), 2) != null, "e volta para o sítio dela");
            m = Cabin;
            yield return Run(1);
            Check(m.Piped == 3 && tubes.Touching().Count == 0, $"com os três tubos ligados ({m.Piped})");
            Check(tubes.Refuse(Way(C(16, 3), C(16, 7)).Concat(new[] { C(15, 7), C(14, 7), C(13, 7) }).ToArray(), hard) != null, "por cima da cabine só passam os que entram nela");

            // Cores iguais lado a lado não se juntam.
            Clean();
            var twins = new[] { G.PlacePump(3, C(2, 3), 0), G.PlacePump(3, C(2, 4), 0) };
            G.PlaceTube(Way(C(2, 4), C(12, 4), C(12, 7)), hard);
            G.PlaceTube(Way(C(2, 3), C(3, 3), C(3, 4), C(10, 4), C(10, 1)), hard);
            Check(tubes.All(C(6, 4)).Count == 2 && tubes.Net(tubes.At(C(2, 3))).Count == 13, $"dois da mesma cor lado a lado não se juntam sozinhos ({tubes.Net(tubes.At(C(2, 3))).Count})");

            // As quatro direções da cabine, com os três a chegar juntos por cada lado.
            foreach (int rot in new[] { 0, 1, 2, 3 })
            {
                int fine = 0, tried = 0;
                for (int d = 0; d < 4; d++)
                for (int n = 0; n < 4; n++)
                {
                    Clean();
                    var b = G.PlaceMachine(MachineBlueprint.Booth(0), C(14, 8), rot);
                    var door = b.cells[n] + Dir.Cell(d);
                    if (b.cells.Contains(door)) continue;
                    tried++;
                    var far = door + Dir.Cell(d) * 3;
                    int inks = 0;
                    foreach (int s in new[] { -1, 0, 1 })
                    {
                        var at = far + Dir.Cell(d + 1) * s;
                        G.PlacePump(inks++, at, 0);
                    }
                    var ok = false;
                    string last = "";
                    // O jogo tenta as entradas até achar as que não obrigam a cruzar.
                    foreach (var order in new[] { "012" })
                    {
                        int put = 0;
                        for (int s = -1; s <= 1; s++)
                        {
                            var pump = far + Dir.Cell(d + 1) * s;
                            var head = new List<Vector2Int> { pump, pump - Dir.Cell(d) };
                            if (s != 0) head.Add(far - Dir.Cell(d));
                            head.Add(far - Dir.Cell(d) * 2);
                            head.Add(door);
                            var rest = tubes.Route(head, b.cells[n]);
                            if (rest != null && tubes.Refuse(head.Concat(rest).ToArray(), hard) == null && G.PlaceTube(head.Concat(rest).ToArray(), hard)) put++; else break;
                        }
                        last += $" {order}: {put}, {b.Piped}, tocam-se {string.Join(" ", tubes.Touching())};";
                        if (put == 3 && tubes.Touching().Count == 0 && b.Piped == 3) { ok = true; break; }
                        G.CutTubes(G.grid.tubes.Values.SelectMany(t => t).ToList());
                    }
                    if (ok) fine++;
                    else Debug.Log($"[Jogo] cabine para {rot}: não chegam três juntos à entrada {n} pelo lado {d}:{last}");
                }
                Check(fine == tried && tried == 8, $"virada para {rot}, os três chegam juntos à cabine por qualquer lado ({fine} de {tried})");
            }

            // Muitos tubos ao calhas: nunca se tocam, e mexer num não muda os outros.
            var rnd = new System.Random(int.TryParse(System.Environment.GetEnvironmentVariable("FSEED"), out int seed) ? seed : 4);
            int laid = 0, crowded = 0, touching = 0, broken = 0, longest = 0;
            float slow = 0, judge = 0, lay = 0;
            string why = "", where = "";
            for (int game = 0; game < 40; game++)
            {
                Clean();
                var some = new List<Pump>();
                foreach (int rot in new[] { rnd.Next(4) }) G.PlaceMachine(MachineBlueprint.Booth(0), C(12, 7), rot);
                for (int i = 0; i < 9; i++) if (G.PlacePump(rnd.Next(6), C(rnd.Next(4, 20), rnd.Next(2, 13)), 0) is Pump p) some.Add(p);
                for (int i = 0; i < 26; i++)
                {
                    var from = some[rnd.Next(some.Count)].cell;
                    var path = new List<Vector2Int> { from };
                    int legs = rnd.Next(1, 4);
                    for (int l = 0; l < legs; l++)
                    {
                        var to = l == legs - 1 && rnd.Next(3) == 0 && Cabin is Machine b ? b.cells[rnd.Next(4)] : C(rnd.Next(4, 20), rnd.Next(2, 13));
                        var clock = System.Diagnostics.Stopwatch.StartNew();
                        var way = tubes.Route(path, to);
                        slow = Mathf.Max(slow, (float)clock.Elapsed.TotalMilliseconds);
                        if (way != null && (l == legs - 1 || tubes.Passes(to))) path.AddRange(way);
                        if (tubes.Inlet(path[path.Count - 1]) != null) break;
                    }
                    if (path.Count < 2) continue;
                    var mine = tubes.At(from) is Tube start ? tubes.Net(start).ConvertAll(t => t.cell) : new List<Vector2Int>();
                    var others = some.Where(p => !path.Contains(p.cell) && !(mine.Contains(p.cell) && tubes.Net(tubes.At(from)).Contains(tubes.At(p.cell)))).ToList();
                    string before = Nets(others);
                    var time = System.Diagnostics.Stopwatch.StartNew();
                    string refuse = tubes.Refuse(path, hard);
                    judge = Mathf.Max(judge, (float)time.Elapsed.TotalMilliseconds);
                    if (refuse != null) { if (!refuse.Contains("força") && !refuse.Contains("cores")) { if (broken++ == 0) why = $"jogo {game}, tubo {i}: {refuse} {string.Join(" ", path)}"; } continue; }
                    bool alone = tubes.Beside(path, hard) != null || tubes.At(path[path.Count - 1]) == null;
                    time.Restart();
                    G.PlaceTube(path, hard);
                    lay = Mathf.Max(lay, (float)time.Elapsed.TotalMilliseconds);
                    laid++;
                    longest = Mathf.Max(longest, path.Count);
                    if (alone && Nets(others) != before) { broken++; why = $"jogo {game}, tubo {i}: mudou outro, {string.Join(" ", path)}, ao lado {tubes.Beside(path, hard)}"; }
                    if (tubes.Touching() is { Count: > 0 } bad) { if (touching++ == 0) where = $"por {string.Join(" ", path)}, sem cabine {Cabin == null || !Cabin.cells.Contains(bad[0])}; jogo {game}, tubo {i}: tocam-se em {bad[0]}: {string.Join(" / ", tubes.All(bad[0]).Select(t => $"{t.links}:{t.Lane(0)},{t.Lane(1)},{t.Lane(2)},{t.Lane(3)}"))}{(tubes.Inlet(bad[0]) is Machine z ? " cabine " + z.rot : "")}"; }
                    if (G.grid.tubes.Any(t => t.Value.Count > tubes.Most(t.Key))) { if (broken++ == 0) why = $"jogo {game}, tubo {i}: tubos a mais numa célula"; }
                    if (rnd.Next(5) == 0)
                    {
                        var all = G.grid.tubes.Values.SelectMany(t => t).ToList();
                        G.CutTubes(tubes.Run(all[rnd.Next(all.Count)]));
                    }
                }
                crowded += G.grid.tubes.Values.Count(t => t.Count == 3);
                var saved = JsonUtility.ToJson(FactoryData.From(G).tubes.Count > 0 ? FactoryData.From(G).tubes[0] : null);
                var list = G.tubes.Save();
                G.CutTubes(G.grid.tubes.Values.SelectMany(t => t).ToList());
                int lost = G.tubes.Load(list);
                if (lost > 0 || string.Join(" ", G.tubes.Save().Select(JsonUtility.ToJson)) != string.Join(" ", list.Select(JsonUtility.ToJson))) { broken++; why = $"jogo {game}: não abriu igual, {lost} perdidos"; }
                if (game % 8 == 0) yield return null;
            }
            Check(laid > 500 && crowded > 100, $"{laid} tubos ao calhas em 40 fábricas, {crowded} células com três, até {longest} células cada");
            Check(broken == 0, $"mexer num tubo nunca muda os outros, e tudo abre igual ({broken}) {why}");
            Check(touching == 0, $"nenhum toca noutro ({touching}) {where}");
            Check(slow < 60 && judge < 20, $"escolher o caminho demora no máximo {slow:0.0} ms, ver se pode {judge:0.0} ms e pô-lo {lay:0.0} ms");
            Clean();
        }
    }
}
