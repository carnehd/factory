using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O que a empilhadora traz a uma máquina: o grão do forno de plástico, despejado por cima, ou o rolo de fio da enroladora, que ela troca. Pede mais quando tem metade ou menos,
    /// e recebe cargas inteiras. O que lá está é da máquina, e fica com ela quando muda de sítio.
    /// </summary>
    public sealed class Supply
    {
        public readonly RawKind kind;
        public readonly Entity owner;
        /// <summary>A célula do depósito e para onde a máquina está virada: a empilhadora chega por trás.</summary>
        readonly Vector2Int cell;
        readonly int rot;
        public readonly float most;
        /// <summary>Com isto ou menos, pede mais. Na enroladora sobe se uma só peça gastar mais do que o resto do rolo.</summary>
        public float low;
        bool Wire => kind == RawKind.Wire;
        public float Stock { get; private set; }
        public Forklift fetcher;
        readonly System.Action changed;

        public Supply(RawKind kind, Entity owner, Vector2Int cell, int rot, float most, float low, System.Action changed) =>
            (this.kind, this.owner, this.cell, this.rot, this.most, this.low, this.changed) = (kind, owner, cell, rot & 3, most, low, changed);

        public Vector2Int Stand => cell - Dir.Cell(rot) * 3;
        public bool Near(System.Predicate<Vector2Int> free) => free(Stand) && free(cell - Dir.Cell(rot) * 2);
        public Vector3 StandWorld => FactoryGrid.World(Stand);
        public float Facing => rot * 90;
        /// <summary>Até onde vai a frente da carga: fica por cima da boca do depósito.</summary>
        public Vector3 Edge => FactoryGrid.World(cell) + Dir.World(rot) * (Wire ? -0.43f : 0.25f);
        /// <summary>A que altura vão os garfos, acima da boca.</summary>
        public float Over => Wire ? 0.18f : 1.08f;
        /// <summary>Leva só um de cada vez, e não a carga toda da estante.</summary>
        public bool Single => Wire;
        public bool Gone => owner.removed;
        public bool Hungry(float at) => !Gone && !owner.shut && Stock <= at;
        public bool Takes(int n) => !Gone && (Wire ? Stock <= low : Stock + n <= most + 0.001f);

        internal void Set(float n) { Stock = Mathf.Clamp(n, 0, most); changed?.Invoke(); }
        /// <summary>Despeja a carga. Devolve os sacos que não couberam.</summary>
        internal int Pour(int n)
        {
            int fits = Wire ? Mathf.Min(n, 1) : Mathf.Min(n, Mathf.FloorToInt(most - Stock + 0.001f));
            Set(Stock + fits);
            return n - fits;
        }

        /// <summary>Porque é que não chega mais material, ou null se vem a caminho ou não falta.</summary>
        public string Trouble
        {
            get
            {
                var w = Game.I.warehouse;
                if (fetcher != null || Stock > low) return null;
                string what = Wire ? "fio de cobre" : "grão de plástico";
                return !w.HasShelf(kind) ? "Falta uma estante de " + what
                    : !w.Reaches(this) ? Wire ? "A empilhadora não chega ao rolo" : "A empilhadora não chega ao depósito"
                    : w.Stored(kind) <= 0 ? "Acabou o " + what + " no armazém" : null;
            }
        }
    }
}
