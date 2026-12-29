using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Vários jogos guardados: -ensaio-jogo -parte jogos.</summary>
    public sealed partial class GameCheck
    {
        static string gamesHome;
        static void PrepareGames()
        {
            gamesHome = Game.saveFolder;
            if (Directory.Exists(gamesHome)) Directory.Delete(gamesHome, true);
            Game.saveFolder = Path.Combine(gamesHome, "a");
            Directory.CreateDirectory(Game.saveFolder);
            Game.saveInTests = Game.menuInTests = true;
        }

        static string FileOf(int n, string name = "fabrica.json") => Path.Combine(Game.saveFolder, "jogos", n.ToString(), name);
        static string All(string folder) => string.Join("\n", Directory.GetFiles(folder).Where(f => !f.EndsWith("aberta")).OrderBy(f => f).Select(f => Path.GetFileName(f) + File.GetLastWriteTimeUtc(f).Ticks + File.ReadAllText(f)));

        IEnumerator Go(Action what) { var old = G; what(); yield return Opened(old); }

        /// <summary>O menu a abrir noutra pasta, como se o jogo arrancasse agora. Tem de se estar no menu.</summary>
        IEnumerator Elsewhere(string name, Action<string> fill)
        {
            string to = Path.Combine(gamesHome, name);
            Directory.CreateDirectory(to);
            fill(to);
            Game.saveFolder = to;
            yield return Crash();
        }

        IEnumerator Games()
        {
            // Sem jogos.
            Check(Game.AtMenu && G.LastGame == null && SavedGames.All(G.Root).Count == 0 && G.StartTrouble == null, "sem jogos abre no menu, sem nada para continuar");
            G.Continue();
            G.Save(true);
            Check(Game.AtMenu && !File.Exists(Path.Combine(G.Root, "fabrica.json")) && !Directory.Exists(Path.Combine(G.Root, "jogos")), "e o menu não guarda nada");

            // Jogo novo.
            yield return Go(() => G.NewGame());
            Check(!Game.AtMenu && File.Exists(FileOf(1)) && G.Money == Game.StartMoney && SavedGames.All(G.Root).Single().name == "Fábrica 1", "um jogo novo começa do zero e fica logo na lista");
            yield return Variety();
            G.Save(true);
            string a = Sheet(), fileA = File.ReadAllText(FileOf(1));
            int moneyA = G.Money, designs = G.library.items.Count;

            // Menu com o jogo por trás, parado.
            yield return Go(() => G.ToStart());
            string kept = All(Path.GetDirectoryName(FileOf(1)));
            for (int i = 0; i < 40; i++) { G.simSpeed = 1; yield return null; }
            G.Save(true);
            Check(Game.AtMenu && G.LastGame.number == 1 && G.LastGame.money == moneyA && Difference(a, Sheet()) == "igual", "voltar ao menu guarda, e a fábrica por trás está parada: " + Difference(a, Sheet()));
            Check(kept == All(Path.GetDirectoryName(FileOf(1))), "o menu não mexe no ficheiro do jogo");
            G.simSpeed = 0;
            G.Continue();
            yield return null;
            Check(!Game.AtMenu && Difference(a, Sheet()) == "igual", "continuar abre o último jogo igual");
            G.Money += 777;
            G.Save(true);
            Check(File.ReadAllText(FileOf(1)) != fileA, "e volta a guardar nele");
            a = Sheet();

            // Outro jogo novo, a partir do Menu da roda dentada.
            yield return Go(() => G.NewFactory());
            fileA = All(Path.GetDirectoryName(FileOf(1)));
            Check(G.grid.entities.Count == 2 && File.Exists(FileOf(2)) && G.library.items.Count == designs, "começar uma nova não apaga a outra, e os desenhos servem nas duas");
            G.BuildExample();
            G.Money += 50;
            G.Save(true);
            string b = Sheet();
            Check(All(Path.GetDirectoryName(FileOf(1))) == fileA, "guardar o segundo não toca no primeiro");

            // Carregar o primeiro.
            yield return Go(() => G.ToStart());
            Check(G.LastGame.number == 2 && SavedGames.All(G.Root).Select(e => e.number).SequenceEqual(new[] { 2, 1 }), "a lista vem do mais recente para o mais antigo");
            string fileB = All(Path.GetDirectoryName(FileOf(2)));
            yield return Go(() => G.LoadGame(Path.GetDirectoryName(FileOf(1))));
            Check(Difference(a, Sheet()) == "igual", "carregar abre o primeiro igual: " + Difference(a, Sheet()));
            G.Money += 33;
            G.Save(true);
            Check(All(Path.GetDirectoryName(FileOf(2))) == fileB && All(Path.GetDirectoryName(FileOf(1))) != fileA, "e guarda no certo");
            a = Sheet();

            // Aberto a jogar, há sempre dinheiro para experimentar tudo.
            string one0 = File.ReadAllText(FileOf(1)), two0 = File.ReadAllText(FileOf(1, "fabrica.anterior.json"));
            Game.trialMoneyInTests = Game.endlessInTests = true;
            G.Money = 12;
            G.Save(true);
            yield return Go(() => G.ToStart());
            G.Continue();
            yield return null;
            Check(G.Money == 100000000, $"continuar com 12 € guardados abre com {G.Money} €");
            Check(G.warehouse.shelves.FindAll(s => s.endless).Count == 5, "e com as cinco estantes sem fim");
            G.Money = -5000;
            G.Save(true);
            yield return Go(() => G.LoadGame(Path.GetDirectoryName(FileOf(1))));
            Check(G.Money == 100000000 && !G.InDebt, $"carregar um jogo com dívida abre com {G.Money} €");
            Check(G.warehouse.shelves.FindAll(s => s.endless).Count == 5, "as estantes sem fim continuam a ser cinco");
            G.Money = 100000777;
            G.Save(true);
            yield return Go(() => G.LoadGame(Path.GetDirectoryName(FileOf(1))));
            Check(G.Money == 100000777, "o que se ganhou acima disso não se perde");
            Game.trialMoneyInTests = Game.endlessInTests = false;
            yield return Go(() => G.ToStart());
            File.WriteAllText(FileOf(1), one0);
            File.WriteAllText(FileOf(1, "fabrica.anterior.json"), two0);
            yield return Go(() => G.LoadGame(Path.GetDirectoryName(FileOf(1))));
            Check(Difference(a, Sheet()) == "igual", "a fábrica continua igual: " + Difference(a, Sheet()));

            // Não consegue escrever: não sai do jogo.
            Directory.CreateDirectory(FileOf(1, "fabrica.nova.tmp"));
            G.Money += 5;
            var same = G;
            G.ToStart();
            yield return null; yield return null;
            Check(G == same && !Game.AtMenu, "se não consegue guardar, não sai do jogo");
            Directory.Delete(FileOf(1, "fabrica.nova.tmp"));
            yield return Go(() => G.ToStart());
            a = Sheet();

            // Duas janelas.
            using (new FileStream(FileOf(2, "fabrica.aberta"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                Check(SavedGames.All(G.Root).Find(e => e.number == 2).no == "Aberto noutra janela", "um jogo aberto noutra janela não se escolhe");
                fileB = All(Path.GetDirectoryName(FileOf(2)));
                yield return Go(() => G.LoadGame(Path.GetDirectoryName(FileOf(2))));
                G.Money += 9;
                G.Save(true);
                Check(All(Path.GetDirectoryName(FileOf(2))) == fileB && G.SaveTrouble.Contains("noutra janela"), "e se mesmo assim abrir, não lhe escreve por cima");
                yield return Go(() => G.ToStart());
            }
            File.Delete(FileOf(2, "fabrica.aberta"));

            // O jogo de quando só havia um.
            string one = File.ReadAllText(FileOf(1)), two = File.ReadAllText(FileOf(2)), before = null;
            yield return Elsewhere("b", to =>
            {
                File.WriteAllText(Path.Combine(to, "fabrica.json"), one);
                File.WriteAllText(Path.Combine(to, "fabrica.anterior.json"), two);
                File.SetLastWriteTime(Path.Combine(to, "fabrica.json"), new DateTime(2026, 12, 1, 10, 30, 0));
                Directory.CreateDirectory(Path.Combine(to, "jogos", "a-copiar-123"));
                before = All(to);
            });
            string Root0() => string.Join("\n", All(G.Root).Split('\n').Where(l => !l.StartsWith("maquinas")));
            Check(G.LastGame?.number == 1 && G.LastGame.when == new DateTime(2026, 12, 1, 10, 30, 0) && Difference(a, Sheet()) == "igual", "o jogo de antes aparece na lista, com a data dele, igual: " + Difference(a, Sheet()));
            G.Continue();
            G.Money += 1234;
            G.Save(true);
            Check(File.ReadAllText(FileOf(1)) != one && Root0().StartsWith(before), "joga-se na cópia, e o ficheiro original fica como estava");
            yield return Go(() => G.ToStart());
            yield return Crash();
            Check(SavedGames.All(G.Root).Count == 1, "e não volta a ser copiado");

            // Ficheiros estragados e de uma versão mais nova.
            yield return Elsewhere("c", to =>
            {
                void Put(int n, string main, string previous, int hour)
                {
                    string d = Path.Combine(to, "jogos", n.ToString());
                    Directory.CreateDirectory(d);
                    if (main != null) File.WriteAllText(Path.Combine(d, "fabrica.json"), main);
                    if (previous != null) File.WriteAllText(Path.Combine(d, "fabrica.anterior.json"), previous);
                    foreach (var f in Directory.GetFiles(d)) File.SetLastWriteTime(f, new DateTime(2026, 12, 2, hour, 0, 0));
                }
                Put(1, "{\"version\":", one, 10);
                Put(2, "", "{\"ver", 11);
                Put(3, "{\"version\":99,\"money\":5}", null, 12);
                Directory.CreateDirectory(Path.Combine(to, "jogos", "4"));
            });
            var list = SavedGames.All(G.Root);
            string broken = All(Path.GetDirectoryName(FileOf(2))) + All(Path.GetDirectoryName(FileOf(3)));
            Check(list.Count == 3 && list[0].no != null && list[1].no != null && list[2].no == "Aberto noutra janela" && G.LastGame.number == 1, "os estragados e os de uma versão nova ficam à vista sem abrir, e continuar passa ao seguinte");
            Check(Difference(a, Sheet()) == "igual" && Directory.GetFiles(Path.GetDirectoryName(FileOf(1)), "*.estragada-*").Length == 1, "com o ficheiro estragado abre a cópia anterior e guarda o outro à parte");
            G.Continue();
            G.Save(true);
            yield return Go(() => G.NewFactory());
            Check(File.Exists(FileOf(5)) && broken == All(Path.GetDirectoryName(FileOf(2))) + All(Path.GetDirectoryName(FileOf(3))), "um jogo novo não ocupa o lugar de nenhum destes");
            Check(b != null && Directory.GetFiles(Path.Combine(gamesHome, "b"), "*.json").Length >= 2, "tudo o que havia continua lá");
        }
    }
}
