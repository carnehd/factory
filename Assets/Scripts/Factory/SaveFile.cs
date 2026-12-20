using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O ficheiro da fábrica no disco. Escreve sempre num ficheiro ao lado e só depois troca, guardando o anterior:
    /// se faltar a luz a meio, há sempre um inteiro. Nunca apaga um ficheiro que não conseguiu ler: muda-lhe o nome.
    /// </summary>
    public sealed class SaveFile : IDisposable
    {
        readonly string path, previous, temp, retired;
        /// <summary>Aberto enquanto o jogo corre, para outra janela do jogo não escrever por cima.</summary>
        FileStream mine;
        Task<string> writing;
        string last;

        /// <summary>Porque não se guarda, ou null se está tudo bem.</summary>
        public string Refusal { get; private set; }
        /// <summary>O que houve de errado ao abrir, para dizer ao jogador.</summary>
        public string Trouble { get; private set; }
        /// <summary>Erro da última vez que tentou escrever, ou null.</summary>
        public string Failed { get; private set; }
        /// <summary>Quando ficou guardada, no relógio do jogo, ou -1.</summary>
        public float SavedAt { get; private set; } = -1;

        public SaveFile(string folder)
        {
            path = Path.Combine(folder, "fabrica.json");
            previous = Path.Combine(folder, "fabrica.anterior.json");
            temp = Path.Combine(folder, "fabrica.nova.tmp");
            retired = Path.Combine(folder, "fabrica.antes-de-recomecar.json");
            try { mine = new FileStream(Path.Combine(folder, "fabrica.aberta"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
            catch (Exception e)
            {
                Debug.LogWarning("Fábrica guardada ocupada: " + e.Message);
                Refusal = "O jogo já está aberto noutra janela. Esta não guarda a fábrica.";
            }
        }

        // ---------- Ler ----------

        /// <summary>A fábrica guardada, ou null para começar uma nova.</summary>
        public FactoryData Read()
        {
            foreach (string file in new[] { path, previous })
            {
                if (!File.Exists(file)) continue;
                string text;
                try { text = File.ReadAllText(file); }
                catch (Exception e)
                {
                    // Existe mas não se deixa ler. Não se escreve nada por cima.
                    Debug.LogWarning("Não consegui abrir " + file + ": " + e.Message);
                    Refusal ??= "Não consegui abrir a fábrica guardada. Para não a estragar, esta não fica guardada.";
                    return null;
                }
                FactoryData d = null;
                try { d = JsonUtility.FromJson<FactoryData>(text); }
                catch (Exception e) { Debug.LogWarning("Fábrica guardada estragada: " + e.Message); }
                if (d != null && d.version > FactoryData.Current)
                {
                    Refusal ??= "A fábrica foi guardada por uma versão mais nova do jogo. Esta não a abre nem lhe mexe.";
                    return null;
                }
                if (d != null && d.version > 0)
                {
                    // Vai passar a ser guardada no formato novo: fica uma cópia no antigo.
                    if (d.version < FactoryData.Current && Refusal == null) Aside(file, "versao" + d.version, false);
                    if (Trouble != null) Trouble = "O ficheiro da fábrica estava estragado. Abri a cópia anterior.";
                    return d;
                }
                Trouble = "A fábrica guardada estava estragada e não deu para abrir. Ficou de lado, na pasta do jogo.";
                // Se outra janela do jogo o está a usar, não é esta que lhe mexe.
                if (Refusal == null) Aside(file, "estragada", true);
            }
            return null;
        }

        /// <summary>Deixa uma cópia com a data, para nada se perder.</summary>
        void Aside(string file, string why, bool move)
        {
            string to = Path.Combine(Path.GetDirectoryName(file), $"{Path.GetFileNameWithoutExtension(file)}.{why}-{DateTime.Now:yyyyMMdd-HHmmss-fff}.json");
            try { if (move) File.Move(file, to); else File.Copy(file, to); }
            catch (Exception e)
            {
                Debug.LogWarning("Não consegui pôr de lado " + file + ": " + e.Message);
                Refusal ??= "Não consegui pôr de lado a fábrica estragada. Para não a apagar, esta não fica guardada.";
            }
        }

        /// <summary>Houve coisas que não se conseguiram repor: fica uma cópia do ficheiro como estava.</summary>
        public void KeepOriginal()
        {
            if (Refusal == null) Aside(File.Exists(path) ? path : previous, "incompleta", false);
        }

        // ---------- Escrever ----------

        /// <summary>Guarda, sem parar o jogo enquanto escreve. Com wait só volta depois de estar no disco.</summary>
        public void Write(FactoryData d, bool wait = false)
        {
            if (Refusal != null) return;
            Settle(wait);
            if (writing != null) return;
            string text = JsonUtility.ToJson(d);
            if (text == last && Failed == null) { SavedAt = Time.unscaledTime; return; }
            last = text;
            writing = Task.Run(() => Swap(text));
            if (wait) Settle(true);
        }

        /// <summary>Vê se a escrita já acabou.</summary>
        public void Settle(bool wait = false)
        {
            if (writing == null || (!wait && !writing.IsCompleted)) return;
            Failed = writing.Result;
            writing = null;
            if (Failed == null) SavedAt = Time.unscaledTime;
            else Debug.LogWarning("Não consegui guardar a fábrica: " + Failed);
        }

        string Swap(string text)
        {
            try
            {
                using (var f = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var bytes = new UTF8Encoding(false).GetBytes(text);
                    f.Write(bytes, 0, bytes.Length);
                    f.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp, path, previous);
                else File.Move(temp, path);
                return null;
            }
            catch (Exception e) { return e.Message; }
        }

        /// <summary>Fábrica nova: a que havia fica ao lado com outro nome. Devolve false se não conseguiu.</summary>
        public bool Retire()
        {
            if (Refusal != null) return false;
            Settle(true);
            try
            {
                if (File.Exists(path))
                {
                    if (File.Exists(retired)) File.Delete(retired);
                    File.Move(path, retired);
                }
                // É a mesma fábrica, guardada um pouco antes.
                if (File.Exists(previous)) File.Delete(previous);
                return true;
            }
            catch (Exception e) { Debug.LogWarning("Não consegui pôr de lado a fábrica antiga: " + e.Message); return false; }
        }

        public void Dispose()
        {
            Settle(true);
            mine?.Dispose();
            mine = null;
            Refusal ??= "Fechado.";
        }
    }
}
