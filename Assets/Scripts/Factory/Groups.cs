using System;
using System.Collections.Generic;
using System.Linq;

namespace Factory
{
    /// <summary>Um grupo com nome. Cada célula de tapete sabe de que grupo é; as outras coisas ficam aqui, pelo número delas, que não muda ao mudarem de sítio.</summary>
    [Serializable]
    public sealed class BeltGroup
    {
        public int id;
        public string name;
        public List<int> ids = new List<int>();
    }

    /// <summary>Grupos de tapetes, máquinas e outras coisas. Um clique numa escolhe todas. Um grupo sem nada desaparece.</summary>
    public sealed class Groups
    {
        public const int NameLength = 24;
        readonly Game game;
        public readonly List<BeltGroup> all = new List<BeltGroup>();

        public Groups(Game game) => this.game = game;

        public BeltGroup Of(Belt b) => b.group == 0 ? null : all.Find(g => g.id == b.group);
        public BeltGroup Of(Entity e) => e is Belt b ? Of(b) : all.Find(g => g.ids.Contains(e.id));
        /// <summary>Tudo o que é do grupo.</summary>
        public List<Entity> Things(BeltGroup g) => game.grid.entities.FindAll(e => e is Belt b ? b.group == g.id : g.ids.Contains(e.id));
        /// <summary>Só os tapetes do grupo.</summary>
        public List<Belt> Members(BeltGroup g) => game.grid.entities.OfType<Belt>().Where(b => b.group == g.id).ToList();

        public string NewName(bool belts = true)
        {
            string word = belts ? "Tapetes " : "Grupo ";
            for (int i = 1; ; i++) if (!all.Exists(g => g.name == word + i)) return word + i;
        }
        /// <summary>Este nome, ou com um número à frente se já houver um grupo com ele.</summary>
        string Free(string name, BeltGroup but = null)
        {
            string free = name;
            for (int i = 2; all.Exists(o => o != but && o.name == free); i++) free = $"{name} {i}";
            return free;
        }

        /// <summary>Um nome igual ao de um grupo que já existe junta os tapetes a esse grupo.</summary>
        internal BeltGroup Make(string name, IEnumerable<Entity> things, bool fresh = false)
        {
            var set = things.ToList();
            name = Clean(name) ?? NewName(set.TrueForAll(e => e is Belt));
            if (fresh) name = Free(name);
            var g = all.Find(o => o.name == name);
            if (g == null) all.Add(g = new BeltGroup { id = all.Count == 0 ? 1 : all.Max(o => o.id) + 1, name = name });
            foreach (var e in set)
            {
                if (e is Belt b) { b.group = g.id; continue; }
                foreach (var o in all) o.ids.Remove(e.id);
                g.ids.Add(e.id);
            }
            Tidy();
            return g;
        }

        internal void Rename(BeltGroup g, string name)
        {
            name = Clean(name);
            if (name == null || name == g.name) return;
            g.name = Free(name, g);
        }

        internal void Break(BeltGroup g)
        {
            foreach (var b in Members(g)) b.group = 0;
            g.ids.Clear();
            Tidy();
        }

        static string Clean(string name)
        {
            name = name?.Trim();
            return string.IsNullOrEmpty(name) ? null : name.Length > NameLength ? name.Substring(0, NameLength) : name;
        }

        /// <summary>Esquece os grupos que já não têm nada, nem na fábrica nem numa linha guardada.</summary>
        internal void Tidy()
        {
            if (all.Count == 0) return;
            var used = new HashSet<int>(game.grid.entities.OfType<Belt>().Select(b => b.group));
            foreach (var l in game.lines.all) foreach (var b in l.belts) used.Add(b.group);
            if (all.Exists(g => g.ids.Count > 0))
            {
                var live = new HashSet<int>(game.grid.entities.Select(e => e.id));
                foreach (var l in game.lines.all) live.UnionWith(l.Ids);
                foreach (var g in all) g.ids.RemoveAll(i => !live.Contains(i));
            }
            all.RemoveAll(g => g.ids.Count == 0 && !used.Contains(g.id));
        }

        /// <summary>Chama-se no fim de abrir a fábrica, já com os tapetes e as linhas guardadas no sítio.</summary>
        internal void Load(List<BeltGroup> saved)
        {
            all.Clear();
            foreach (var g in saved ?? new List<BeltGroup>())
                if (g != null && g.id > 0 && !all.Exists(o => o.id == g.id)) all.Add(new BeltGroup { id = g.id, name = Clean(g.name) ?? NewName(), ids = g.ids ?? new List<int>() });
            foreach (var b in game.grid.entities.OfType<Belt>()) if (Of(b) == null) b.group = 0;
            foreach (var l in game.lines.all) foreach (var b in l.belts) if (!all.Exists(g => g.id == b.group)) b.group = 0;
            Tidy();
        }
    }
}
