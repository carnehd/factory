using UnityEngine;

namespace Factory
{
    /// <summary>Preços e efeitos por afinar, todos no mesmo sítio. Mudar um número aqui chega: os menus leem daqui.</summary>
    public static class Balance
    {
        /// <summary>Com quantas células se começa, e quanto custa a seguinte nessa altura.</summary>
        const int FirstCells = 160, FirstPrice = 75;
        /// <summary>Preço fixo por célula em cada andar de cima.</summary>
        static readonly int[] upper = { 110, 165, 220, 275 };

        /// <summary>Preço da próxima célula. No rés do chão sobe com o tamanho da fábrica.</summary>
        public static int NextCell(int level, int cells) => level > 0 ? upper[Mathf.Min(level, upper.Length) - 1] : Mathf.RoundToInt(FirstPrice * cells / (float)FirstCells);

        /// <summary>Preço de acrescentar células a um nível que já tem outras.</summary>
        public static int Space(int level, int cells, int more)
        {
            if (level > 0) return NextCell(level, cells) * more;
            double then = cells + more;
            return (int)System.Math.Round(FirstPrice * (then * then - (double)cells * cells) / (2 * FirstCells));
        }

        // ---------- Contas, em euros por dia de jogo ----------

        /// <summary>Encomenda simples, sempre disponível: o que paga cada peça e quantas leva.</summary>
        public const int SimplePrice = 5, SimpleQuantity = 20;
        /// <summary>Por célula da fábrica, em todos os níveis: renda e iluminação.</summary>
        public const double CellRent = 0.5, CellLight = 0.2;
        /// <summary>Luz de uma máquina sempre a trabalhar, de um forno sempre a trabalhar, e de qualquer uma parada.</summary>
        public const double MachineLight = 30, OvenLight = 80, MachineIdle = 3;
        /// <summary>Luz de um tapete e de um elevador, com peças e sem peças.</summary>
        public const double BeltLight = 1, BeltIdle = 0.2, LiftLight = 20, LiftIdle = 3;
        // ---------- Tapetes ----------

        public const int BeltLevels = 3;
        /// <summary>Células por segundo em cada nível, pela ordem de ConveyorKind. O simples anda como o de borracha.</summary>
        static readonly float[][] beltSpeed =
        {
            new[] { 1.6f, 2.4f, 3.2f }, new[] { 1.6f, 2.4f, 3.2f }, new[] { 2.0f, 3.0f, 4.0f }, new[] { 1.0f, 1.5f, 2.0f },
            new[] { 0.8f, 1.2f, 1.6f }, new[] { 1.2f, 1.8f, 2.4f }, new[] { 1.6f, 2.4f, 3.2f }
        };
        /// <param name="level">De 0 a 2.</param>
        public static float BeltSpeed(ConveyorKind kind, int level) => beltSpeed[(int)kind][level];

        /// <summary>Água: o que se paga sempre, e o que gasta um forno sempre a trabalhar.</summary>
        public const double BaseWater = 20, OvenWater = 30;
        /// <summary>Manutenção de cada coisa, mesmo parada.</summary>
        public const double MachineUpkeep = 20, BeltUpkeep = 0.4, LiftUpkeep = 12, ForkliftUpkeep = 12;

        // ---------- Matérias-primas, em euros ----------

        /// <summary>Preço de um cubo de cada material. O plástico e o cobre ainda não existem no jogo.</summary>
        const int Sand = 3, Wood = 4, Plastic = 6, Iron = 8, Aluminium = 10, Copper = 14;
        static int Cube(Substance m) => m switch { Substance.Areia => Sand, Substance.Ferro => Iron, Substance.Alumínio => Aluminium, _ => Wood };
        /// <summary>O tamanho de cada forma, em relação ao cubo.</summary>
        public static float Size(RawForm f) => f switch
        {
            RawForm.Cilindro => 0.785f, RawForm.Barra => 0.3f, RawForm.Varão => 0.151f, RawForm.Rolo => 0.339f, RawForm.Tábua => 0.072f, RawForm.Chapa => 0.096f, _ => 1
        };
        /// <summary>Preço de uma peça, sem desconto. Nenhuma custa menos de 1 €.</summary>
        public static int RawPrice(RawKind k) => Mathf.Max(1, Mathf.RoundToInt(Cube(k.substance) * Size(k.form)));
        /// <summary>Desconto de uma encomenda com estas peças, em percentagem.</summary>
        public static int RawDiscount(int count) => count >= 48 ? 15 : count >= 24 ? 10 : count >= 12 ? 5 : 0;
        /// <summary>O que custa a encomenda. O desconto nunca põe uma peça abaixo de 1 €.</summary>
        public static int RawTotal(RawKind k, int count) => Mathf.Max(count, (RawPrice(k) * count * (100 - RawDiscount(count)) + 50) / 100);
        /// <summary>Cubos que a encomenda simples tem sempre incluídos, entre os que vêm a caminho e os que ainda não saíram feitos.</summary>
        /// <summary>O que se recebe, em percentagem do que se pagou, ao devolver uma carga parada no pátio.</summary>
        public const int RawReturn = 50;
        public const int SimpleCubes = 24;

        // ---------- Melhorias ----------

        /// <summary>Reposição automática, para a fábrica toda. O plano pede também 15 pontos, que ainda não existem no jogo.</summary>
        public const int RestockPrice = 2000;

        // ---------- Zonas e marcações, em euros ----------

        /// <summary>Uma zona com nome, com a faixa e a placa; cada célula de faixa; uma seta ou um símbolo; uma placa de pé.</summary>
        public const int ZonePrice = 10, StripePrice = 1, StencilPrice = 2, PostPrice = 15;

        public readonly struct FloorRule
        {
            /// <summary>Preço por célula, em euros.</summary>
            public readonly int price;
            /// <summary>Velocidade das empilhadoras neste chão. 1 é a do betão gasto.</summary>
            public readonly float drive;
            /// <summary>Parte da luz e da manutenção das máquinas que se paga em cima deste chão. 1 é tudo.</summary>
            public readonly double light, upkeep;
            /// <summary>Vantagem decidida que ainda não existe no jogo.</summary>
            public readonly string later;
            /// <summary>O que só se pode fazer neste chão.</summary>
            readonly string only;
            public FloorRule(int price, float drive, double light, double upkeep, string later, string only = null) { (this.price, this.drive, this.light, this.upkeep, this.later, this.only) = (price, drive, light, upkeep, later, only); }
            /// <summary>O que o chão já faz, ou null.</summary>
            public string Now
            {
                get
                {
                    var all = new System.Collections.Generic.List<string>();
                    if (drive > 1) all.Add($"Empilhadoras {Mathf.RoundToInt((drive - 1) * 100)}% mais rápidas");
                    if (light < 1) all.Add($"{Mathf.RoundToInt((float)(1 - light) * 100)}% menos luz");
                    if (upkeep < 1) all.Add($"{Mathf.RoundToInt((float)(1 - upkeep) * 100)}% menos manutenção das máquinas");
                    if (only != null) all.Add(only);
                    return all.Count == 0 ? null : string.Join(", ", all);
                }
            }
        }

        /// <summary>Pela ordem de FloorFinish.All. Aplicar um chão por cima de outro paga o preço inteiro do novo.</summary>
        public static readonly FloorRule[] Floors =
        {
            new FloorRule(0, 1, 1, 1, null),                                                  // Betão gasto
            new FloorRule(4, 1.25f, 0.9, 1, null),                                 // Betão polido
            new FloorRule(8, 1, 1, 0.8, null),                       // Resina cinza
            new FloorRule(14, 1.5f, 1, 1, null),                                              // Resina verde
            new FloorRule(8, 1, 1, 1, "Menos desgaste com peças pesadas"),                    // Blocos de madeira
            new FloorRule(14, 1, 1, 1, "Aguenta também a prensa pesada", "Aguenta fornos nos níveis de cima") // Chapa de aço
        };
    }
}
