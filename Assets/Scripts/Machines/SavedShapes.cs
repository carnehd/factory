using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// As formas que o jogador guardou na Oficina, da mais nova para a mais velha. Só estas aparecem na lista de formas. Cada uma é uma cópia da peça
    /// como estava: mudar ou apagar a máquina que a fez não a muda. Ficam num ficheiro só delas, ao lado das máquinas.
    /// </summary>
    public sealed class SavedShapes
    {
        [Serializable] public sealed class Item
        {
            public string name, text;
            [NonSerialized] internal PartShape shape;
            [NonSerialized] internal bool broken;
        }
        [Serializable] sealed class Data { public int version = 1; public List<Item> shapes = new List<Item>(); }

        readonly string path;
        readonly List<Item> all = new List<Item>();

        public SavedShapes(string path)
        {
            this.path = path;
            if (path == null || !File.Exists(path)) return;
            try { all = JsonUtility.FromJson<Data>(File.ReadAllText(path)).shapes; }
            catch (Exception e)
            {
                Debug.LogWarning("Não consegui ler as formas guardadas: " + e.Message);
                File.Copy(path, path + ".estragado", true);
            }
        }

        /// <summary>As que se conseguem ler. Uma estragada não aparece, mas continua no ficheiro.</summary>
        public List<(string name, PartShape shape)> List()
        {
            var good = new List<(string, PartShape)>();
            foreach (var i in all)
            {
                if (i.shape == null && !i.broken)
                    try { i.shape = ShapeText.Read(i.text); }
                    catch (Exception e) { i.broken = true; Debug.LogWarning($"[Formas] «{i.name}» não se lê: {e.Message}"); }
                if (i.shape != null) good.Add((i.name, i.shape));
            }
            return good;
        }

        /// <summary>Este nome, ou com um número à frente se já houver uma forma com ele.</summary>
        public string Free(string name)
        {
            name = (name ?? "").Replace('|', ' ').Trim();
            if (name == "") name = "Forma";
            string free = name;
            for (int n = 2; all.Exists(i => string.Equals(i.name, free, StringComparison.CurrentCultureIgnoreCase)); n++) free = name + " " + n;
            return free;
        }

        /// <summary>Guarda a forma e diz com que nome ficou.</summary>
        public string Add(PartShape s, string name)
        {
            name = Free(name);
            all.Insert(0, new Item { name = name, text = ShapeText.Of(s), shape = s });
            Write();
            return name;
        }

        public void Remove(string name)
        {
            if (all.RemoveAll(i => i.name == name) > 0) Write();
        }

        void Write()
        {
            if (path == null) return;
            try { File.WriteAllText(path, JsonUtility.ToJson(new Data { shapes = all }, true)); }
            catch (Exception e) { Debug.LogWarning("Não consegui guardar as formas: " + e.Message); }
        }
    }
}
