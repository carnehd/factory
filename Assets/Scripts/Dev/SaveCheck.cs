using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Factory.Dev
{
    /// <summary>
    /// Guardar e abrir a fábrica: -ensaio-jogo -parte guardar monta, guarda, abre e compara, e estraga ficheiros de
    /// propósito. Ao sair deixa uma fábrica guardada, e -parte reabrir abre-a noutro processo e volta a comparar.
    /// </summary>
    public sealed partial class GameCheck
    {
        static string Dir0 => Game.saveFolder;
        static string MainFile => Path.Combine(Dir0, "fabrica.json");
        static string Expected => Path.Combine(Dir0, "esperado.txt");
        static int Aside(string why) => Directory.GetFiles(Dir0, "*." + why + "-*.json").Length;

        static void PrepareSaving()
        {
            if (part == "jogos") { PrepareGames(); return; }
            if (part != "colar" && part != "rodas" && part != "cantos" && part != "deposito" && part != "tubosantes" && part != "visor" && part != "automatizacao" && part != "fim" && part != "embalar" && part != "caixote" && part != "grampo" && part != "secar" && part != "valvula" && part != "fixar" && part != "acessorios" && part != "plastico" && part != "enrolar" && part != "puxarpeca" && part != "oval" && part != "aolado" && part != "fonte" && part != "separador" && part != "semelhanca" && part != "semfim" && part != "voltar" && part != "minielevador" && part != "substituir" && part != "guia" && part != "rodar" && part != "alturas" && part != "guardar" && part != "medidas" && part != "vidrojogo" && part != "vidrofrio" && part != "polir" && part != "garras" && part != "passar" && part != "forno" && part != "andar" && part != "tinta" && part != "cruzar" && part != "alcance" && part != "controlo" && part != "pulmao" && part != "desgaste" && part != "dobrar" && part != "copia" && part != "vidroareia" && part != "lixa" && part != "desenhar" && part != "inspecao" && part != "reabrir" && part != "espaco" && part != "contas" && part != "divida" && part != "linhas" && part != "zonas" && part != "entradas" && part != "armazem" && part != "material" && part != "patio" && part != "repor" && part != "tapetereal" && part != "grupos" && part != "regras" && part != "desgaste" && part != "larguras" && part != "curvas" && part != "tudolargo" && part != "pedidos" && part != "pintar" && part != "tubos" && part != "tres" && part != "materiais" && part != "lixo" && part != "mesa" && part != "remover" && part != "torre" && part != "lampiao") return;
            // As duas partes de guardar usam a mesma pasta, que é só delas.
            Game.saveFolder = Path.Combine(Application.temporaryCachePath, part == "colar" || part == "rodas" || part == "cantos" || part == "deposito" || part == "tubosantes" || part == "visor" || part == "fim" || part == "embalar" || part == "caixote" || part == "grampo" || part == "secar" || part == "valvula" || part == "fixar" || part == "acessorios" || part == "plastico" || part == "enrolar" || part == "automatizacao" || part == "puxarpeca" || part == "oval" || part == "aolado" || part == "fonte" || part == "separador" || part == "semelhanca" || part == "semfim" || part == "guia" || part == "rodar" || part == "alturas" || part == "espaco" || part == "medidas" || part == "vidrojogo" || part == "vidrofrio" || part == "polir" || part == "garras" || part == "pulmao" || part == "passar" || part == "forno" || part == "andar" || part == "tinta" || part == "cruzar" || part == "alcance" || part == "controlo" || part == "desgaste" || part == "dobrar" || part == "copia" || part == "vidroareia" || part == "lixa" || part == "desenhar" || part == "inspecao" || part == "contas" || part == "divida" || part == "linhas" || part == "zonas" || part == "entradas" || part == "armazem" || part == "material" || part == "patio" || part == "repor" || part == "tapetereal" || part == "grupos" || part == "regras" || part == "desgaste" || part == "larguras" || part == "curvas" || part == "tudolargo" || part == "pedidos" || part == "pintar" || part == "tubos" || part == "tres" || part == "materiais" || part == "lixo" || part == "mesa" || part == "remover" || part == "torre" || part == "lampiao" ? "ensaio-" + part : "ensaio-guardar");
            if (part is "voltar" or "minielevador" or "substituir") Game.saveFolder = Path.Combine(Application.temporaryCachePath, "ensaio-voltar-" + System.Diagnostics.Process.GetCurrentProcess().Id);
            if (part == "espaco") Game.start = new Vector2Int(FactoryGrid.FirstWidth, FactoryGrid.FirstHeight);
            Lantern.forced = part is "lampiao" or "desenhar";
            ShapesTower.forced = part == "torre";
            Directory.CreateDirectory(Game.saveFolder);
            Game.saveInTests = true;
            if (part != "reabrir" && part != "copia") foreach (var f in Directory.GetFiles(Game.saveFolder)) File.Delete(f);
        }

        /// <summary>
        /// A fábrica toda em texto. O material conta-se somado, porque o que ia nos garfos volta para a estante.
        /// </summary>
        static string Sheet()
        {
            var d = JsonUtility.FromJson<FactoryData>(JsonUtility.ToJson(FactoryData.From(G)));
            var stock = new SortedDictionary<string, int>();
            void Count(int form, int substance, int n) { string k = $"{(RawForm)form} {(Substance)substance}"; stock[k] = (stock.TryGetValue(k, out int had) ? had : 0) + n; }
            foreach (var l in d.dock.Concat(d.entries.SelectMany(e => e.table)).Concat(d.carried).Concat(d.yard).Concat(d.trucks.SelectMany(t => t.loads))) Count(l.form, l.substance, l.count);
            foreach (var s in d.shelves) { Count(s.form, s.substance, s.loads.Sum()); s.loads = new int[0]; }
            d.dock.Clear();
            foreach (var e in d.entries) e.table.Clear();
            d.carried.Clear();
            d.yard.Clear();
            d.trucks.Clear();
            // As peças a meio têm o ensaio delas (FlowCheck).
            d.flow = null;
            string parts = string.Join(", ", G.orders.projectParts.Select(o => o.part + " " + G.shelf.Count(o.part)));
            return JsonUtility.ToJson(d, true) + "\nmaterial: " + string.Join(", ", stock.Where(s => s.Value > 0).Select(s => s.Key + " " + s.Value)) + "\npeças: " + parts;
        }

        static string Difference(string a, string b)
        {
            string[] x = a.Split('\n'), y = b.Split('\n');
            for (int i = 0; i < Mathf.Max(x.Length, y.Length); i++)
            {
                string p = i < x.Length ? x[i].Trim() : "(nada)", q = i < y.Length ? y[i].Trim() : "(nada)";
                if (p != q) return $"linha {i}: \"{p}\" passou a \"{q}\"";
            }
            return "igual";
        }

        /// <summary>Espera pela fábrica nova, depois de se ter pedido a cena outra vez.</summary>
        static IEnumerator Opened(Game old)
        {
            while (!G || G == old) yield return null;
            G.simSpeed = 0;
            yield return null;
        }

        /// <summary>Fecha sem guardar, como se o jogo tivesse ido abaixo, e abre outra vez.</summary>
        static IEnumerator Crash()
        {
            var old = G;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            yield return Opened(old);
        }

        /// <summary>Uma fábrica com um bocado de tudo, a andar há uns minutos.</summary>
        IEnumerator Variety()
        {
            G.BuildExample();
            Earn(9000);
            G.ResizeWarehouse(34, 24);
            G.SetLevels(3);
            G.PaintTrack(1, Way(C(-8, -2), C(-8, 7), C(-3, 7)).ToList(), false);
            foreach (int type in new[] { 4, 2, 6, 4 }) G.AddForklift(type);
            G.RemoveForklift(G.warehouse.trucks[0]);
            G.PaintTrack(2, Way(C(-10, -2), C(-10, 8)).ToList(), false);
            G.build.Kind = ConveyorKind.Rolos;
            G.PlaceBelts(Way(C(12, 7), C(12, 3), C(18, 3)));
            var r = new System.Random(3);
            for (int i = 0; i < 14; i++)
            {
                G.build.Kind = (ConveyorKind)(i % Enum.GetValues(typeof(ConveyorKind)).Length);
                G.build.Corner = (CornerKind)(i % Enum.GetValues(typeof(CornerKind)).Length);
                int l = i % 3, z = 10 + i / 3 * 2;
                G.PlaceBelts(Way(C(14, z, l), C(18 + i % 4, z, l), C(18 + i % 4, z + 1, l)), i % 2 == 0);
            }
            foreach (var bp in G.library.items) for (int k = 0; k < 3; k++) G.PlaceMachine(bp, C(26 + k * 2, 11 + G.library.items.IndexOf(bp) * 3, k), k + 1);
            // Um desenho que já não está na lista do jogador.
            G.PlaceMachine(new MachineBlueprint
            {
                name = "Só aqui", color = 3,
                steps = { new ToolStep { type = ToolType.Torno, profile = TurnProfile.Desenho, radii = new[] { 1, 0.9f, 0.5f, 0.4f, 0.35f, 0.35f, 0.75f, 0.7f, 0 } }, new ToolStep { type = ToolType.Tinta, color = 2 } }
            }, C(24, 4), 1);
            var lift = G.PlaceLift(LiftKind.Garfos, false, C(3, 12), 1);
            var spiral = G.PlaceLift(LiftKind.Espiral, true, C(3, 19), 1);
            Check(lift != null && spiral != null, "a fábrica do ensaio tem dois elevadores");
            lift?.SetRoute(0, 2);
            lift?.SetRoute(1, -1);
            foreach (RawKind k in new RawKind[] { new RawKind(RawForm.Barra, Substance.Ferro), RawKind.Sand })
                if (G.warehouse.FindSpot(out var at, out int rot)) G.warehouse.Add(k, at, rot, G.world).Add(10);
            G.LayFloor(0, new RectInt(-6, 1, 12, 5), 1);
            G.LayFloor(0, new RectInt(8, 2, 5, 4), 3);
            G.LayFloor(2, new RectInt(1, 1, 7, 3), 5);
            // Pedidos: uns saltados, uns feitos, e um a meio.
            G.orders.Skip();
            for (int i = 0; i < 9; i++) G.Deliver(G.orders.Current.target);
            G.warehouse.Order(RawForm.Cubo, 24);
            G.warehouse.Order(new RawKind(RawForm.Barra, Substance.Ferro), 12);
            yield return Run(95);
            G.warehouse.Order(RawForm.Cubo, 18);
            yield return Run(9);
            G.ShowLevel(1);
        }

        IEnumerator Saving()
        {
            Check(G.Money == Game.StartMoney && G.grid.entities.Count == 2, "sem nada guardado começa uma fábrica nova");
            yield return Variety();
            G.SetWalls(3);
            var d = FactoryData.From(G);
            Check(d.belts.Count > 40 && d.machines.Count > 8 && d.shelves.Count == 3 && d.done.Count > 0 && d.order.delivered > 0 && d.trucks.Count + d.yard.Count > 0 && d.machines.Exists(m => m.made > 0),
                $"a fábrica do ensaio tem de tudo: {d.belts.Count} tapetes, {d.machines.Count} máquinas, {d.shelves.Count} estantes, {d.lifts.Count} elevadores, {d.trucks.Count} camiões, {d.yard.Count} cargas lá fora, {d.carried.Count} nos garfos");
            string before = Sheet();
            G.Save(true);
            yield return Crash();
            string after = Sheet();
            Check(before == after, "abrir dá a mesma fábrica: " + Difference(before, after));
            Check(G.grid.entities.FindAll(e => e is Machine m && m.bp == G.library.items[0]).Count >= 3, "as máquinas continuam ligadas aos desenhos do jogador");
            int got = Got, money = G.Money;
            yield return Run(120);
            Check(Got > got && G.Money > money, $"a linha continua a entregar depois de abrir ({Got - got} peças)");

            // Segunda volta, já com a primeira guardada, e sozinha.
            Game.SaveEvery = 0.5f;
            before = Sheet();
            G.Save(true);
            G.LayFloor(0, new RectInt(20, 3, 2, 2), 1);
            before = Sheet();
            for (float end = Time.realtimeSinceStartup + 2; Time.realtimeSinceStartup < end;) yield return null;
            Game.SaveEvery = 1000;
            G.Save();
            yield return Crash();
            Check(Difference(before, Sheet()) == "igual", "guarda-se sozinha de tempos a tempos: " + Difference(before, Sheet()));

            // Outra janela do jogo.
            string text = File.ReadAllText(MainFile);
            using (var second = new SaveFile(Dir0))
            {
                Check(second.Refusal != null && second.Read() != null, "outra janela abre a fábrica mas avisa que não a guarda");
                second.Write(new FactoryData { version = 1 }, true);
            }
            Check(File.ReadAllText(MainFile) == text, "e não escreve por cima");

            // Não dá para escrever: avisa, e recupera quando puder.
            string block = Path.Combine(Dir0, "fabrica.nova.tmp");
            Directory.CreateDirectory(block);
            G.LayFloor(0, new RectInt(23, 1, 1, 1), 1);
            G.Save(true);
            Check(G.SaveTrouble == "Não consegui guardar" && File.ReadAllText(MainFile) == text, "sem poder escrever, avisa e não estraga a que lá está");
            Directory.Delete(block);
            G.Save(true);
            Check(G.SaveTrouble == null && File.ReadAllText(MainFile) != text, "e volta a guardar quando já pode");

            // Ficheiro cortado a meio: vale o anterior.
            string previous = Path.Combine(Dir0, "fabrica.anterior.json");
            G.LayFloor(0, new RectInt(23, 1, 2, 1), 1);
            G.Save(true);
            int floors = JsonUtility.FromJson<FactoryData>(File.ReadAllText(previous)).floors.Sum(f => f.length);
            File.WriteAllText(MainFile, File.ReadAllText(MainFile).Substring(0, 3000));
            yield return Crash();
            Check(G.floors.Laid.Count == floors && G.grid.entities.Count > 60 && Aside("estragada") == 1, "com o ficheiro estragado abre a cópia anterior e guarda o estragado à parte");
            G.Save(true);
            Check(File.Exists(MainFile) && File.Exists(previous), "e continua a guardar normalmente");

            // Coisas impossíveis lá dentro: fica o resto.
            var odd = JsonUtility.FromJson<FactoryData>(File.ReadAllText(MainFile));
            int belts = odd.belts.Count, machines = odd.machines.Count;
            odd.belts.Add(new FactoryData.BeltData { cell = new Vector2Int(500, 3) });
            odd.belts.Add(odd.belts[0]);
            odd.machines.Add(new FactoryData.MachineData { cell = new Vector2Int(20, 1), design = 99 });
            odd.shelves.Add(new FactoryData.ShelfData { form = 77, loads = new int[4] });
            File.WriteAllText(MainFile, JsonUtility.ToJson(odd));
            yield return Crash();
            d = FactoryData.From(G);
            Check(d.belts.Count == belts && d.machines.Count == machines && d.shelves.Count == 3 && Aside("incompleta") == 1, "o que não faz sentido fica de fora sem estragar o resto, e fica uma cópia");

            // Uma fábrica de antes de se poderem juntar empilhadoras.
            G.Save(true);
            Check(G.warehouse.trucks.Select(f => f.type).SequenceEqual(new[] { 1, 4, 2, 6, 4 }) && G.warehouse.trucks[2].track.Any, "as empilhadoras voltam todas, pela mesma ordem e com os trajetos");
            var before2 = JsonUtility.FromJson<FactoryData>(File.ReadAllText(MainFile));
            before2.trackOrange = before2.fleet[2].track;
            before2.fleet.Clear();
            File.WriteAllText(MainFile, JsonUtility.ToJson(before2));
            yield return Crash();
            Check(G.warehouse.trucks.Select(f => f.type).SequenceEqual(new[] { 0, 1 }) && !G.warehouse.feeder.track.Any && G.warehouse.receiver.track.Any, "uma fábrica antiga abre com as duas do princípio e os trajetos delas");

            // Uma versão mais nova do jogo.
            G.Save(true);
            text = File.ReadAllText(MainFile).Replace($"\"version\":{FactoryData.Current},", "\"version\":99,");
            File.WriteAllText(MainFile, text);
            yield return Crash();
            G.Save(true);
            Check(G.grid.entities.Count == 2 && File.ReadAllText(MainFile) == text, "não mexe numa fábrica guardada por uma versão mais nova");

            // Os dois ficheiros estragados.
            File.WriteAllText(MainFile, "");
            File.WriteAllText(previous, "{\"version\":");
            yield return Crash();
            Check(G.grid.entities.Count == 2 && G.Money == Game.StartMoney && Aside("estragada") == 3, $"com os dois ficheiros estragados começa do zero e guarda-os à parte ({Aside("estragada")})");

            // Começar do zero de propósito.
            yield return Variety();
            G.SetWalls(3);
            int designs = G.library.items.Count;
            var old = G;
            G.NewFactory();
            yield return Opened(old);
            Check(G.grid.entities.Count == 2 && G.Money == Game.StartMoney && G.floors.Laid.Count == 0 && FactoryGrid.Width == FactoryGrid.MinWidth && FactoryGrid.Levels == 1 && G.orders.done.Count == 0 && G.Delivered == 0, "uma fábrica nova começa mesmo do zero");
            Check(G.library.items.Count == designs && File.Exists(Path.Combine(Dir0, "fabrica.antes-de-recomecar.json")), "os desenhos ficam, e a fábrica antiga fica num ficheiro à parte");
            G.BuildExample();
            yield return Run(90);
            Check(G.Delivered > 0, "e a linha de exemplo funciona nela");

            // Muitos pedidos feitos e uma fábrica grande: quanto custa guardar.
            for (int i = 0; i < 420; i++) G.Deliver(G.orders.Current.target);
            G.ResizeWarehouse(60, 40);
            G.SetLevels(3);
            for (int l = 0; l < 3; l++)
                for (int z = 10; z < 40; z += 3)
                {
                    G.PlaceBelts(Way(C(1, z, l), C(52, z, l)), true);
                    G.PlaceMachine(G.library.items[z % G.library.items.Count], C(54, z, l), 1);
                }
            // Conta a vez mais rápida: as outras medem também o que mais está a correr no computador.
            var watch = new System.Diagnostics.Stopwatch();
            float cost = 999;
            for (int i = 0; i < 40; i++)
            {
                watch.Restart();
                JsonUtility.ToJson(FactoryData.From(G));
                cost = Mathf.Min(cost, (float)watch.Elapsed.TotalMilliseconds);
            }
            watch.Restart();
            G.Save();
            float once = (float)watch.Elapsed.TotalMilliseconds;
            yield return null;
            Debug.Log($"[Jogo] guardar {G.grid.entities.Count} coisas: {cost:0.0} ms para juntar tudo, {once:0.0} ms na imagem em que guarda, {JsonUtility.ToJson(FactoryData.From(G)).Length / 1024} KB");
            Check(cost < 12, "guardar não faz o jogo parar");
            int count = G.orders.done.Count + G.orders.Older;
            before = Sheet();
            G.Save(true);
            watch.Restart();
            yield return Crash();
            Debug.Log($"[Jogo] abrir: {watch.Elapsed.TotalMilliseconds:0} ms");
            Check(G.orders.done.Count + G.orders.Older == count && G.orders.done.FindAll(o => o.special > 0).Count == 20, $"dos pedidos feitos guarda a conta toda ({count}) e mostra os últimos");
            yield return Run(40);
            // Ao sair guarda sozinha. O processo seguinte abre e compara.
            File.WriteAllText(Expected, Sheet());
        }

        void Reopen()
        {
            string was = File.Exists(Expected) ? File.ReadAllText(Expected) : "(falta o ensaio de guardar)", now = Sheet();
            Check(G.grid.entities.Count > 1000 && was == now, "ao sair guarda, e outro processo abre a mesma fábrica: " + Difference(was, now));
        }
    }
}
