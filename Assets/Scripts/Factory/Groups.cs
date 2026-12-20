using System;
using System.Collections.Generic;
using System.Linq;

namespace Factory
{
    /// <summary>Um grupo de células de tapete com nome. Cada célula sabe de que grupo é, pelo número.</summary>
    [Serializable]
    public sealed class BeltGroup
    {
        public int id;
        public string name;
    }

    /// <summary>Grupos de tapetes. Servem para mudar de uma vez as definições de todos. Um grupo sem tapetes desaparece.</summary>
    public sealed class Groups
    {
        public const int NameLength = 24;
        readonly Game game;
        public readonly List<BeltGroup> all = new List<BeltGroup>();

        public Groups(Game game) => this.game = game;

        public BeltGroup Of(Belt b) => b.group == 0 ? null : all.Find(g => g.id == b.group);
        public List<Belt> Members(BeltGroup g) => game.grid.entities.OfType<Belt>().Where(b => b.group == g.id).ToList();

        public string NewName()
        {
            for (int i = 1; ; i++) if (!all.Exists(g => g.name == "Tapetes " + i)) return "Tapetes " + i;
        }

        /// <summary>Um nome igual ao de um grupo que já existe junta os tapetes a esse grupo.</summary>
        internal BeltGroup Make(string name, IEnumerable<Belt> belts)
        {
            name = Clean(name) ?? NewName();
            var g = all.Find(o => o.name == name);
            if (g == null) all.Add(g = new BeltGroup { id = all.Count == 0 ? 1 : all.Max(o => o.id) + 1, name = name });
            foreach (var b in belts) b.group = g.id;
            Tidy();
            return g;
        }

        internal void Rename(BeltGroup g, string name)
        {
            name = Clean(name);
            if (name == null || name == g.name) return;
            string free = name;
            for (int i = 2; all.Exists(o => o != g && o.name == free); i++) free = $"{name} {i}";
            g.name = free;
        }

        internal void Break(BeltGroup g)
        {
            foreach (var b in Members(g)) b.group = 0;
            Tidy();
        }

        static string Clean(string name)
        {
            name = name?.Trim();
            return string.IsNullOrEmpty(name) ? null : name.Length > NameLength ? name.Substring(0, NameLength) : name;
        }

        /// <summary>Esquece os grupos que já não têm tapetes, nem na fábrica nem numa linha guardada.</summary>
        internal void Tidy()
        {
            if (all.Count == 0) return;
            var used = new HashSet<int>(game.grid.entities.OfType<Belt>().Select(b => b.group));
            foreach (var l in game.lines.all) foreach (var b in l.belts) used.Add(b.group);
            all.RemoveAll(g => !used.Contains(g.id));
        }

        /// <summary>Chama-se no fim de abrir a fábrica, já com os tapetes e as linhas guardadas no sítio.</summary>
        internal void Load(List<BeltGroup> saved)
        {
            all.Clear();
            foreach (var g in saved ?? new List<BeltGroup>())
                if (g != null && g.id > 0 && !all.Exists(o => o.id == g.id)) all.Add(new BeltGroup { id = g.id, name = Clean(g.name) ?? NewName() });
            foreach (var b in game.grid.entities.OfType<Belt>()) if (Of(b) == null) b.group = 0;
            foreach (var l in game.lines.all) foreach (var b in l.belts) if (!all.Exists(g => g.id == b.group)) b.group = 0;
            Tidy();
        }
    }
}
