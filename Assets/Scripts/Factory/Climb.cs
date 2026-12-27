using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Uma célula de uma subida ou descida de tapete. Cada nível de altura leva sempre 3 células a direito, como a ponte. A célula
    /// guarda-se na altura de baixo e ocupa também a de cima, porque o tapete passa de uma para a outra.
    /// </summary>
    public readonly struct Climb
    {
        /// <summary>Células por nível, o que se sobe em cada um, e quanto a subida é mais comprida do que vista de cima.</summary>
        public const int Long = 3;
        public const float Rise = FactoryGrid.DeckHeight, Steep = Rise / Long;
        public static readonly float Stretch = Mathf.Sqrt(1 + Steep * Steep), Angle = Mathf.Atan(Steep) * Mathf.Rad2Deg;

        public readonly int dir, index, count;
        public readonly bool down;

        public static int Pack(int dir, int index, int count, bool down) => 1 | (down ? 2 : 0) | (dir & 3) << 2 | index << 4 | count << 8;
        public Climb(int code) => (down, dir, index, count) = ((code & 2) != 0, code >> 2 & 3, code >> 4 & 15, code >> 8 & 15);
        public static int Turn(int code, int turn) => code == 0 ? 0 : code & ~12 | ((code >> 2) + turn & 3) << 2;
        public static bool Sound(int code) => code == 0 || (code & 1) != 0 && new Climb(code) is var c && c.count > 0 && c.count % Long == 0 && c.index < c.count && c.count <= Long * FactoryGrid.Decks;

        /// <summary>A ordem a contar de baixo, e quantos níveis esta célula está acima do princípio.</summary>
        int Order => down ? count - 1 - index : index;
        public int Deck => Order / Long;
        /// <summary>A que chega à altura de cima.</summary>
        public bool Top => Order % Long == Long - 1;
        public bool First => index == 0;
        public bool Last => index == count - 1;
        public float Slope => down ? -Steep : Steep;
        /// <summary>Quanto o tapete está acima da altura da célula, a esta parte dela.</summary>
        public float At(float t) => (Order % Long + (down ? 1 - t : t)) * Steep;
        /// <summary>A célula número j da mesma subida, a partir desta.</summary>
        public Vector2Int Mate(Vector2Int cell, int j)
        {
            int order = down ? count - 1 - j : j;
            return FactoryGrid.Up(cell + Dir.Cell(dir) * (j - index), order / Long - Deck);
        }
    }
}
