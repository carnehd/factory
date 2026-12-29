using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// As máquinas a que se deu uma estrela, pela ordem em que a receberam. Ficam num ficheiro só delas, ao lado das máquinas:
    /// a fábrica e os desenhos guardados não mudam, e uma versão antiga do jogo abre-os na mesma.
    /// </summary>
    public sealed class Favourites
    {
        [Serializable] sealed class Data { public int version = 1; public List<string> ids = new List<string>(); }

        readonly string path;
        List<string> ids;

        public Favourites(string path)
        {
            this.path = path;
            if (path == null || !File.Exists(path)) return;
            try { ids = JsonUtility.FromJson<Data>(File.ReadAllText(path)).ids; }
            catch (Exception e)
            {
                Debug.LogWarning("Não consegui ler as favoritas: " + e.Message);
                File.Copy(path, path + ".estragado", true);
            }
        }

        /// <summary>Ainda ninguém escolheu favoritas nesta pasta.</summary>
        public bool Unset => ids == null;

        /// <summary>As primeiras favoritas de quem ainda não escolheu nenhuma.</summary>
        public void Begin(IEnumerable<string> first)
        {
            if (!Unset) return;
            ids = new List<string>(first);
            Write();
        }

        /// <summary>O lugar na ordem, ou -1 se não é favorita.</summary>
        public int At(string id) => ids?.IndexOf(id) ?? -1;
        public bool Has(string id) => At(id) >= 0;

        public void Set(string id, bool on)
        {
            ids ??= new List<string>();
            if (Has(id) == on) return;
            if (on) ids.Add(id); else ids.Remove(id);
            Write();
        }

        void Write()
        {
            if (path == null) return;
            try { File.WriteAllText(path, JsonUtility.ToJson(new Data { ids = ids }, true)); }
            catch (Exception e) { Debug.LogWarning("Não consegui guardar as favoritas: " + e.Message); }
        }
    }
}
