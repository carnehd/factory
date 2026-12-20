using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>
    /// Passos de tempo iguais (-parte passos) e aumentar o espaço (-parte espaco). Com -ficheiro abre também uma cópia
    /// dessa fábrica guardada, para ver se nada se perde.
    /// </summary>
    public sealed partial class GameCheck
    {
        internal static void SetMoney(int n) => typeof(Game).GetProperty(nameof(Game.Money)).SetValue(G, n);

        // ---------- Passos ----------

        /// <summary>Onde está tudo, ao milímetro.</summary>
        static string Places()
        {
            var t = new StringBuilder();
            void Add(string what, Vector3 p) => t.Append(what).Append(' ').Append(p.x.ToString("0.000")).Append(' ').Append(p.y.ToString("0.000")).Append(' ').Append(p.z.ToString("0.000")).Append('\n');
            for (int i = 0; i < G.world.childCount; i++) if (G.world.GetChild(i).name == "Peça") Add("peça", G.world.GetChild(i).position);
            Add("recebe", G.warehouse.receiver.Position);
            Add("leva", G.warehouse.feeder.Position);
            foreach (var m in G.grid.entities.OfType<Machine>()) t.Append("máquina ").Append(m.Made).Append('\n');
            return t.Append(G.Money).Append(' ').Append(G.Delivered).Append(' ').Append(G.Wrong).Append('\n').Append(Sheet()).ToString();
        }

        /// <summary>A mesma fábrica sempre do princípio, com imagens de durações diferentes.</summary>
        IEnumerator Steps()
        {
            const long end = 14000;
            string first = null;
            foreach (var (name, speed, next) in new (string, int, Func<System.Random, float>)[]
            {
                ("50 imagens por segundo", 1, r => 0.02f),
                ("144 imagens por segundo", 1, r => 1 / 144f),
                ("imagens irregulares", 1, r => 0.002f + (float)r.NextDouble() * 0.05f),
                ("velocidade 4, imagens irregulares", 4, r => 0.002f + (float)r.NextDouble() * 0.05f),
            })
            {
                if (first != null)
                {
                    var old = G;
                    G.NewFactory();
                    yield return Opened(old);
                }
                G.simSpeed = 0;
                G.BuildExample();
                G.ResizeWarehouse(30, 20);
                G.SetLevels(2);
                G.build.Kind = ConveyorKind.Rolos;
                G.PlaceBelts(Way(C(12, 7), C(12, 3), C(18, 3)));
                var lift = G.PlaceLift(LiftKind.Espiral, false, C(19, 3), 1);
                G.warehouse.Order(RawForm.Cubo, 24);
                long from = G.Steps;
                var rnd = new System.Random(7);
                for (int i = 0; G.Steps - from < end; i++)
                {
                    long left = end - (G.Steps - from);
                    G.simSpeed = speed;
                    // As últimas imagens são curtas, para acabar toda a gente no mesmo passo.
                    G.Simulate(left > 25 ? next(rnd) : Game.SimStep * 0.3f);
                    G.simSpeed = 0;
                    if (i % 500 == 499) yield return null;
                }
                Check0(G.Steps - from == end, "o ensaio não acabou no passo certo");
                string now = Places();
                if (first == null) { first = now; Check(lift != null && G.Delivered + G.Wrong > 5, $"a fábrica do ensaio anda ({G.Delivered + G.Wrong} peças entregues)"); }
                else Check(first == now, $"{name}: ao fim de {end / 100} s está tudo no mesmo sítio. {Difference(first, now)}");
            }

            // Quanto custa um passo numa fábrica cheia.
            G.ResizeWarehouse(60, 40);
            G.SetLevels(3);
            SetMoney(9000000);
            for (int l = 0; l < 3; l++)
                for (int z = 10; z < 40; z += 3)
                {
                    G.PlaceBelts(Way(C(1, z, l), C(52, z, l)), true);
                    G.PlaceMachine(G.library.items[z % G.library.items.Count], C(54, z, l), 1);
                }
            float cost = 999;
            for (int i = 0; i < 20; i++)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                G.simSpeed = 4;
                G.Simulate(0.05f);
                G.simSpeed = 0;
                cost = Mathf.Min(cost, (float)watch.Elapsed.TotalMilliseconds / 20);
            }
            Debug.Log($"[Jogo] um passo com {G.grid.entities.Count} coisas: {cost:0.000} ms");
            // Onde vai o tempo.
            float Time(Action a) { float best = 999; for (int i = 0; i < 30; i++) { var w = System.Diagnostics.Stopwatch.StartNew(); a(); best = Mathf.Min(best, (float)w.Elapsed.TotalMilliseconds); } return best; }
            Debug.Log($"[Jogo] armazém {Time(() => G.warehouse.Tick(Game.SimStep)):0.000}, tapetes {Time(() => G.belts.Tick(Game.SimStep)):0.000}, " +
                string.Join(", ", G.grid.entities.GroupBy(e => e.GetType().Name).Select(g => { var all = g.ToArray(); return $"{g.Key} ×{all.Length} {Time(() => { foreach (var e in all) e.Tick(Game.SimStep); }):0.000}"; })));
            Check(cost < 0.5f, "um passo é leve mesmo numa fábrica cheia");
        }

        // ---------- Espaço ----------

        void Covers(string when)
        {
            for (int l = 0; l < FactoryGrid.Levels; l++)
                if (Mathf.Abs(Covered(l) - Whole(l)) > 0.1f) Check(false, $"{when}: no nível {l + 1} o chão tapa {Covered(l):0.00} em vez de {Whole(l):0.00}");
        }

        static string Stuff() { string s = Sheet(); return s.Substring(s.LastIndexOf("\nmaterial:", StringComparison.Ordinal)); }
        static RectInt R(int x, int z, int w, int h) => new RectInt(x, z, w, h);

        IEnumerator Space()
        {
            Check(FactoryGrid.Width == 16 && FactoryGrid.Height == 10 && FactoryGrid.Count(0) == 160 && FactoryGrid.Levels == 1, "uma fábrica nova tem 16 por 10 células e um nível");
            Check(Balance.NextCell(0, 160) == 75 && Balance.Space(0, 160, 160) == 18000 && Balance.Space(0, 320, 320) == 72000, "passar de 160 para 320 células custa 18 000 €, e de 320 para 640 custa 72 000 €");
            Check(Balance.Space(1, 0, 10) == 1100 && Balance.Space(2, 50, 10) == 1650 && Balance.Space(3, 0, 10) == 2200 && Balance.Space(4, 0, 10) == 2750, "os andares têm preço fixo por célula");
            Covers("no princípio");
            G.BuildExample();
            yield return Run(90, () => G.Delivered >= 2);
            Check(G.Delivered >= 2, "a linha de exemplo cabe e funciona na fábrica pequena");

            // Onde se pode comprar.
            Check(Land.Buy(0, R(16, 0, 1, 2)).no != null && Land.Buy(0, R(16, 0, 1, 3)).no == null, "tem de encostar em pelo menos 3 células");
            Check(Land.Buy(0, R(20, 0, 5, 5)).no != null && Land.Buy(0, R(16, 10, 5, 5)).no != null, "e não pode ficar solto nem só pegado pelo canto");
            Check(Land.Buy(0, R(10, 0, 10, 10)).cells.Count == 40, "o que já é da fábrica não se paga outra vez");
            Check(Land.Buy(0, R(-5, 2, 8, 4)).no != null && Land.Buy(0, R(-5, -5, 8, 5)).no != null && Land.Buy(0, R(2, 2, 3, 3)).no != null, "não vai para cima das estantes nem do pátio");
            SetMoney(100);
            Check(!G.BuySpace(0, R(16, 0, 8, 5)) && G.Money == 100 && FactoryGrid.Count(0) == 160, "sem dinheiro não aumenta");

            // Um L, com a linha a andar e material que chegue.
            G.warehouse.Endless = true;
            SetMoney(50000);
            int things = G.grid.entities.Count, price = Land.Buy(0, R(16, 0, 8, 5)).price;
            var exit = Delivery.In;
            Check(price == Balance.Space(0, 160, 40) && G.BuySpace(0, R(16, 0, 8, 5)) && G.Money == 50000 - price, $"aumentar 8 × 5 custa {price} €");
            yield return null;
            Check(FactoryGrid.Inside(C(23, 4)) && !FactoryGrid.Inside(C(23, 5)) && FactoryGrid.Count(0) == 200, "a fábrica fica em L");
            Check(Delivery.In == exit && G.grid.entities.Count == things, "nada do que estava montado sai do sítio");
            Covers("em L");
            int got = Got;
            yield return Run(60);
            Check(Got > got, "e a linha continua a entregar");
            Check(G.PlaceMachine(G.library.items[0], C(21, 2), 1) != null && G.PlaceMachine(G.library.items[0], C(21, 7), 1) == null, "constrói-se na parte nova, e fora dela não");
            G.RemoveEntity(G.grid[C(21, 2)]);

            // Mudar a entrega de sítio.
            SetMoney(50000);
            Check(G.BuySpace(0, R(16, 5, 8, 5)), "o resto do L também se compra");
            Check(G.CanMove(G.grid[Delivery.In], C(22, 7), 1) && !G.CanMove(G.grid[Delivery.In], C(9, 7), 1), "a entrega só cabe onde há espaço livre");
            Check(G.Move(G.grid[Delivery.In], C(22, 7), 1) is Delivery && Delivery.In == C(22, 7) && G.grid[C(14, 7)] == null, "a entrega muda de sítio");
            G.PlaceBelts(Way(C(13, 7), Delivery.In), true);
            got = Got;
            yield return Run(60);
            Check(Got > got, "e recebe no sítio novo");
            for (int x = 19; x < 22; x++) G.RemoveEntity(G.grid[C(x, 7)]);
            Check(G.Move(G.grid[Delivery.In], C(20, 3), 2) is Delivery && G.grid[C(21, 2)] is Delivery, "a entrega também roda");
            G.PlaceBelts(Way(C(18, 7), C(20, 7), Delivery.In), true);
            got = Got;
            yield return Run(70);
            Check(Got > got, "e recebe virada para a frente");

            // Para a frente: o pátio dos camiões sai do caminho, com tudo o que lá está.
            G.warehouse.Endless = false;
            G.warehouse.Order(RawForm.Cubo, 24);
            yield return Run(200, () => G.warehouse.receiver.Position.z < FactoryGrid.StoreSouth - 1);
            Check(G.warehouse.receiver.Position.z < FactoryGrid.StoreSouth - 1, "a empilhadora anda lá fora");
            string stuff = Stuff();
            float yard = Yard.X;
            SetMoney(90000);
            Check(G.BuySpace(0, R(0, -10, 16, 10)) && Yard.X < yard - 5 && Stuff() == stuff, $"aumentar para a frente muda o pátio de sítio sem perder nada ({yard} para {Yard.X}). {Difference(stuff, Stuff())}");
            Covers("para a frente");
            yield return null;
            int trips = G.warehouse.receiver.Trips;
            yield return Run(400, () => G.warehouse.receiver.Trips >= trips + 2);
            Check(G.warehouse.receiver.Trips >= trips + 2, $"e as empilhadoras continuam a arrumar as cargas ({G.warehouse.receiver.Trips - trips})");
            trips = G.warehouse.feeder.Trips;
            G.warehouse.Order(RawForm.Cubo, 12);
            yield return Run(400, () => G.warehouse.feeder.Trips >= trips + 2);
            Check(G.warehouse.feeder.Trips >= trips + 2, "e a levar material à linha");

            G.warehouse.Endless = true;

            // Andares.
            SetMoney(90000);
            Check(Land.Buy(1, R(0, 5, 2, 5)).no != null && Land.Buy(2, R(0, 5, 6, 5)).no != null && Land.Buy(1, R(30, 0, 6, 6)).no != null, "um andar precisa de fábrica por baixo e de 3 × 3 células");
            Check(G.PlaceLift(LiftKind.Garfos, false, C(2, 1), 1) == null, "sem segundo nível não há elevador");
            Check(Land.Buy(1, R(0, 0, 6, 14)).cells.Count == 60 && G.BuySpace(1, R(0, 0, 6, 14)) && G.Money == 90000 - 6600 && FactoryGrid.Levels == 2, "o segundo nível cobre só o que tem fábrica por baixo e custa 110 € por célula");
            Covers("com um andar");
            var lift = G.PlaceLift(LiftKind.Garfos, false, C(2, 1), 1);
            Check(lift != null && lift.Levels == 2 && G.grid[C(2, 1, 1)] == lift && G.PlaceLift(LiftKind.Garfos, false, C(10, 1), 1) == null, "o elevador só cabe onde há andar por cima");
            Check(G.BuySpace(2, R(0, 6, 6, 4)) && lift.Levels == 2 && FactoryGrid.Levels == 3, "um terceiro nível que não passa pelo elevador não o muda");
            Covers("com o terceiro nível ao lado do elevador");
            Check(G.BuySpace(2, R(0, 0, 6, 6)) && lift.Levels == 3 && G.grid[C(2, 1, 2)] == lift, "quando o andar lhe passa por cima, o elevador sobe até lá");
            lift.SetRoute(0, 2);
            Covers("com o elevador nos três níveis");
            yield return Run(5);
            Check(!G.GiveSpace(1, R(3, 0, 3, 3)), "não se tira um andar que tem outro por cima");
            Check(G.GiveSpace(2, R(0, 0, 6, 5)) && lift.Levels == 2 && lift.Route(0) != 2, "tirar o andar de cima encurta o elevador");
            Covers("com o elevador encurtado");
            Check(!G.GiveSpace(1, R(0, 0, 6, 3)), "e não se tira o piso a que ele vai");

            // Diminuir.
            int money = G.Money, cells = FactoryGrid.Count(0);
            Check(!G.GiveSpace(0, R(18, 6, 6, 3)) && !G.GiveSpace(0, R(0, 0, 5, 5)), "não se tira espaço com coisas em cima");
            Check(!G.GiveSpace(0, R(0, -3, 16, 2)), "nem se parte a fábrica em duas");
            Check(G.GiveSpace(0, R(21, 8, 5, 5)) && G.Money == money && FactoryGrid.Count(0) == cells - 6, "o que está vazio tira-se, sem devolver dinheiro");
            Check(G.GiveSpace(0, R(0, -10, 16, 10)) && Mathf.Approximately(Yard.X, yard), "e o pátio volta ao sítio quando tem lugar");
            Covers("depois de diminuir");
            got = Got;
            yield return Run(150);
            Check(Got > got, "a linha continua a entregar depois disto tudo");

            // Guardar e abrir esta forma.
            G.ShowLevel(1);
            string shape = string.Join(" ", FactoryGrid.AllLand.OrderBy(c => c.y).ThenBy(c => c.x)), before = Sheet();
            G.Save(true);
            yield return Crash();
            Check(shape == string.Join(" ", FactoryGrid.AllLand.OrderBy(c => c.y).ThenBy(c => c.x)), "a forma da fábrica fica guardada");
            Check(before == Sheet() && Delivery.In == C(20, 3) && Delivery.Way == 2, "com a entrega e o elevador como estavam. " + Difference(before, Sheet()));
            got = Got;
            G.warehouse.Endless = true;
            yield return Run(120);
            Check(Got > got, "e a linha anda depois de abrir");

            // Formas ao acaso.
            foreach (var e in G.grid.entities.ToArray()) G.RemoveEntity(e);
            var r = new System.Random(4);
            int bought = 0, given = 0;
            for (int i = 0; i < 420; i++)
            {
                SetMoney(5000000);
                int level = r.Next(Mathf.Min(FactoryGrid.Levels + 1, Lift.MaxLevels));
                var a = R(r.Next(0, 30), r.Next(-14, 24), r.Next(1, 12), r.Next(1, 12));
                if (r.Next(3) > 0)
                {
                    var o = Land.Buy(level, a);
                    if (o.no == null && G.BuySpace(level, a)) bought++;
                }
                else if (level < FactoryGrid.Levels && Land.GiveBack(G.grid, level, a).no == null && G.GiveSpace(level, a)) given++;
                yield return null;
                Covers("ao acaso, " + i);
                if (i % 20 == 19) yield return Run(1);
            }
            Check(bought > 30 && given > 8, $"{bought} compras e {given} devoluções ao acaso, e o chão tapa sempre tudo, em {FactoryGrid.Levels} níveis");
            Debug.Log($"[Jogo] fábrica ao acaso: {string.Join(", ", Enumerable.Range(0, FactoryGrid.Levels).Select(FactoryGrid.Count))} células");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            G.ResizeWarehouse(100, 100);
            Debug.Log($"[Jogo] refazer uma fábrica de 100 × 100: {watch.Elapsed.TotalMilliseconds:0} ms");

            // Uma fábrica guardada antes de haver formas.
            File.Delete(Path.Combine(Dir0, "fabrica.anterior.json"));
            File.WriteAllText(MainFile, "{\"version\":1,\"width\":30,\"height\":20,\"levels\":2,\"money\":777,\"belts\":[{\"cell\":{\"x\":5,\"y\":7},\"outs\":2}]}");
            yield return Crash();
            Check(FactoryGrid.Width == 30 && FactoryGrid.Height == 20 && FactoryGrid.Count(1) == 600 && FactoryGrid.StoreNorth == 22 && Delivery.In == C(28, 7) && G.Money == 777 && G.grid[C(5, 7)] is Belt,
                "uma fábrica guardada na versão antiga fica com o tamanho que tinha");
            Check(Aside("versao1") == 1, "e fica uma cópia dela");

            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-ficheiro");
            if (at < 0) yield break;
            var d = JsonUtility.FromJson<FactoryData>(File.ReadAllText(args[at + 1]));
            File.WriteAllText(MainFile, File.ReadAllText(args[at + 1]));
            yield return Crash();
            var n = FactoryData.From(G);
            Check(n.belts.Count == d.belts.Count && n.machines.Count == d.machines.Count && n.lifts.Count == d.lifts.Count && n.shelves.Count == d.shelves.Count && n.money == d.money && Aside("incompleta") == 0 && (d.version > 1 || FactoryGrid.Count(0) == d.width * d.height),
                $"a fábrica do ficheiro abre inteira: {FactoryGrid.Width} × {FactoryGrid.Height}, {n.belts.Count} tapetes, {n.machines.Count} máquinas, {n.lifts.Count} elevadores, {n.shelves.Count} estantes");
            got = Got;
            G.warehouse.Endless = true;
            yield return Run(120);
            Debug.Log($"[Jogo] entrega {Got - got} peças em 2 minutos");
        }
    }
}
