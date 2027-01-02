using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Os jogos guardados: cada um na sua pasta, dentro de "jogos", com o seu SaveFile. As máquinas desenhadas são uma lista só, de todos.
    /// O jogo de quando só havia um é copiado para aqui, e o ficheiro dele fica onde estava, sem se lhe mexer.
    /// </summary>
    public static class SavedGames
    {
        public sealed class Entry
        {
            public string folder, name;
            public int number, day, money;
            public DateTime when;
            /// <summary>Porque não se abre, ou null.</summary>
            public string no;
        }

        /// <summary>Só o que a lista mostra.</summary>
        [Serializable] sealed class Head { public int version, money; public Books accounts; }
        [Serializable] sealed class Books { public Today today; }
        [Serializable] sealed class Today { public int day; }

        const string From = "de-antes.txt";
        static string Home(string root) => Path.Combine(root, "jogos");

        static IEnumerable<(int n, string path)> Folders(string root)
        {
            if (!Directory.Exists(Home(root))) yield break;
            foreach (string d in Directory.GetDirectories(Home(root)))
                if (int.TryParse(Path.GetFileName(d), out int n) && n > 0) yield return (n, d);
        }

        static int Next(string root) => Folders(root).Select(f => f.n).DefaultIfEmpty(0).Max() + 1;

        /// <summary>Traz para a lista o jogo de quando só havia um. Devolve o que correu mal, ou null.</summary>
        public static string Adopt(string root)
        {
            try
            {
                var old = new[] { "fabrica.json", "fabrica.anterior.json" }.Where(f => File.Exists(Path.Combine(root, f))).ToArray();
                if (old.Length == 0 || Folders(root).Any(f => File.Exists(Path.Combine(f.path, From)))) return null;
                // Copia-se tudo ao lado e só no fim ganha o nome: a meio nunca há um jogo incompleto na lista.
                string side = Path.Combine(Home(root), "a-copiar-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(side);
                foreach (string f in old) File.Copy(Path.Combine(root, f), Path.Combine(side, f));
                File.WriteAllText(Path.Combine(side, From), "Cópia do jogo que estava na pasta de cima, de quando só havia um.");
                Directory.Move(side, Path.Combine(Home(root), Next(root).ToString()));
                return null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Não consegui trazer o jogo de antes: " + e.Message);
                return "Não consegui trazer o jogo que tinhas. Ele continua guardado: fecha o jogo e volta a abrir.";
            }
        }

        /// <summary>Os jogos, do mais recente para o mais antigo. Só lê.</summary>
        public static List<Entry> All(string root)
        {
            var all = new List<Entry>();
            foreach (var (n, path) in Folders(root)) if (Peek(n, path) is Entry e) all.Add(e);
            return all.OrderByDescending(e => e.when).ThenByDescending(e => e.number).ToList();
        }

        /// <summary>O que o Continuar abre: o último que se pode abrir.</summary>
        public static Entry Latest(string root) => All(root).Find(e => e.no == null);

        static Entry Peek(int n, string folder)
        {
            var e = new Entry { folder = folder, number = n, name = "Fábrica " + n };
            var files = new[] { "fabrica.json", "fabrica.anterior.json" }.Select(f => Path.Combine(folder, f)).Where(File.Exists).ToArray();
            // Um jogo estragado fica de lado com outro nome, e a pasta vazia não conta.
            if (files.Length == 0) return null;
            e.when = files.Max(File.GetLastWriteTime);
            e.no = "Estragado, não abre";
            foreach (string f in files)
            {
                Head h = null;
                try { h = JsonUtility.FromJson<Head>(File.ReadAllText(f)); }
                catch (Exception x) { Debug.LogWarning("Jogo que não se lê: " + f + ": " + x.Message); }
                if (h == null || h.version <= 0) continue;
                e.when = File.GetLastWriteTime(f);
                (e.day, e.money) = (Mathf.Max(1, h.accounts?.today?.day ?? 1), h.money);
                e.no = h.version > FactoryData.Current ? "De uma versão mais nova do jogo" : Busy(folder) ? "Aberto noutra janela" : null;
                break;
            }
            return e;
        }

        static bool Busy(string folder)
        {
            string file = Path.Combine(folder, "fabrica.aberta");
            if (!File.Exists(file)) return false;
            try { using var f = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None); return false; }
            catch (IOException) { return true; }
            catch (UnauthorizedAccessException) { return true; }
        }

        /// <summary>
        /// Copia todos os jogos para outra pasta, por cima dos que lá estiverem com o mesmo número. Um que lá se tenha jogado depois do original
        /// fica como está: ao abrir outra vez o jogo com correções perdia-se o que nele se fez. Devolve a pasta do que se jogou por último.
        /// </summary>
        public static string CopyAll(string root, string to)
        {
            DateTime Played(string folder) => new[] { "fabrica.json", "fabrica.anterior.json" }.Select(f => Path.Combine(folder, f)).Where(File.Exists).Select(File.GetLastWriteTimeUtc).DefaultIfEmpty(DateTime.MinValue).Max();
            foreach (var (n, path) in Folders(root))
            {
                string at = Path.Combine(Home(to), n.ToString());
                if (Played(at) > Played(path)) continue;
                Directory.CreateDirectory(at);
                foreach (string f in new[] { "fabrica.json", "fabrica.anterior.json", From })
                    if (File.Exists(Path.Combine(path, f))) File.Copy(Path.Combine(path, f), Path.Combine(at, f), true);
            }
            return Latest(to)?.folder;
        }

        /// <summary>Uma pasta nova para um jogo novo.</summary>
        public static string Create(string root)
        {
            string to = Path.Combine(Home(root), Next(root).ToString());
            Directory.CreateDirectory(to);
            return to;
        }
    }
}
