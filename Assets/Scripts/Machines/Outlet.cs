using UnityEngine;

namespace Factory
{
    /// <summary>
    /// As cores das saídas de uma máquina: a seta, a peça que sai por ela na Oficina e a medida dessa peça levam todas a mesma. A 1 é verde e a 2
    /// é laranja. A entrada é clara, para não parecer de nenhuma.
    /// </summary>
    public static class Outlet
    {
        public const int In = Pal.Cream, One = Pal.Green, Two = Pal.Orange;
        static readonly Color[] piece = { new Color(0.6f, 0.63f, 0.68f, 0.3f), new Color(0.2f, 0.8f, 0.4f, 0.85f), new Color(1, 0.5f, 0.12f, 0.85f) };
        static readonly Color[] text = { new Color(0.8f, 0.83f, 0.88f), new Color(0.45f, 1, 0.6f), new Color(1, 0.7f, 0.35f) };

        /// <summary>Por onde sai a peça que fica na mesa. Só nas de vidro se escolhe: nas outras segue em frente.</summary>
        public static Offcut Main(MachineBlueprint bp) => bp.IsGlass ? bp.sheet : Offcut.Saida1;
        /// <summary>Na Oficina. O que vai para o lixo é cinzento e quase não se vê.</summary>
        /// <param name="other">A outra peça sai por aqui também: esta fica num tom mais escuro, para se distinguirem.</param>
        public static Color Piece(Offcut way, bool other = false) => other ? Dark(piece[(int)way], 0.47f) : piece[(int)way];
        public static Color Text(Offcut way, bool other = false) => other ? Dark(text[(int)way], 0.72f) : text[(int)way];
        static Color Dark(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
        public static int Arrow(int slot) => slot == 0 ? One : Two;
    }
}
