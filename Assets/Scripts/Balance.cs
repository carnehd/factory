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
        /// <summary>O que a saída paga por uma peça de um pedido já cumprido, em percentagem do preço do pedido.</summary>
        public const int PastPrice = 70;
        /// <summary>Por célula da fábrica, em todos os níveis: renda e iluminação.</summary>
        public const double CellRent = 0.5, CellLight = 0.2;
        /// <summary>Uma cabine de pintura, com o braço e a caixa.</summary>
        public const int BoothPrice = 300;
        /// <summary>As duas máquinas de vidro, já com os dois braços e a ponta.</summary>
        public const int JetPrice = 900, CorePrice = 700, PlasticPrice = 350;
        /// <summary>Sacos de grão que cabem no depósito do forno de plástico. Com estes ou menos, a empilhadora traz mais.</summary>
        public const int GrainBags = 12, GrainLow = 6;
        /// <summary>Com esta parte do rolo ou menos, a empilhadora traz outro à enroladora.</summary>
        public const float WireLow = 0.1f;
        /// <summary>Luz de uma máquina sempre a trabalhar, de um forno sempre a trabalhar, e de qualquer uma parada.</summary>
        public const double MachineLight = 30, OvenLight = 80, MachineIdle = 3, GlassLight = 60, PlasticLight = 60;
        /// <summary>Luz de um tapete e de um elevador, com peças e sem peças.</summary>
        public const double BeltLight = 1, BeltIdle = 0.2, LiftLight = 20, LiftIdle = 3;

        // ---------- Tubos de tinta ----------

        /// <summary>Preço de uma célula e até quantas células chega a força da bomba, pela ordem de TubeKind: plástico e aço.</summary>
        public static readonly int[] TubePrice = { 3, 8 }, TubeReach = { 20, 60 };
        public const int PumpPrice = 250, MixerPrice = 400, TankPrice = 200;
        /// <summary>O lixo, onde as peças desaparecem.</summary>
        public const int BinPrice = 120;
        /// <summary>A mesa que roda as peças deitadas, sem braço.</summary>
        public const int TurnerPrice = 90;
        /// <summary>A extensão do braço de uma máquina.</summary>
        public const int ExtendPrice = 150;
        /// <summary>O óleo de corte: o depósito, que vem cheio, os litros que leva, o que custa cada um e o que gasta cada corte em metal.</summary>
        public const int OilPrice = 80, OilTank = 10, OilLitre = 2;
        public const float OilPerCut = 0.02f, OilCare = 0.5f;
        /// <summary>A câmara no punho do braço.</summary>
        public const int EyePrice = 150;
        /// <summary>O grampo da mesa, e quantas vezes mais depressa se corta e se fura com a peça presa.</summary>
        public const int ClampPrice = 120;
        public const float ClampSpeed = 1.25f;
        /// <summary>
        /// Melhorar uma máquina de braço: velocidade, energia e manutenção, com três níveis cada uma. O que cada nível custa, e por quanto
        /// multiplica a velocidade, a luz e o desgaste.
        /// </summary>
        public static readonly int[][] ImprovePrice = { new[] { 0, 200, 400 }, new[] { 0, 150, 300 }, new[] { 0, 150, 300 } };
        public static readonly float[] ImproveSpeed = { 1, 1.5f, 2 }, ImproveLight = { 1, 0.75f, 0.5f }, ImproveCare = { 1, 0.75f, 0.5f };
        /// <summary>O que custaram os níveis que uma máquina tem.</summary>
        public static int Improved(int[] levels)
        {
            int sum = 0;
            for (int i = 0; levels != null && i < levels.Length && i < ImprovePrice.Length; i++) for (int l = 1; l <= levels[i] && l < 3; l++) sum += ImprovePrice[i][l];
            return sum;
        }
        /// <summary>O cursor da velocidade de um braço: onde começa e acaba, a velocidade normal, e até onde o desgaste é o dobro. Daí para cima é quatro vezes maior.</summary>
        public const int DriveLeast = 30, DriveUsual = 80, DriveHard = 95, DriveMost = 100;
        public static int DriveWear(int drive) => drive > DriveHard ? 4 : drive > DriveUsual ? 2 : 1;

        /// <summary>Cruzar tapetes, pela ordem de CrossKind: a ponte, com vez, o prato e o mini elevador. E a luz por dia de cada um, a trabalhar e parado.</summary>
        public static readonly int[] CrossPrice = { 300, 120, 200, 260 };
        /// <summary>O que o mini elevador custa a mais por cada altura a seguir à primeira.</summary>
        public const int HopDeck = 80;
        public static readonly double[] CrossLight = { 20, 10, 15, 25 };
        public const double CrossIdle = 1;
        /// <summary>A inspeção, que mostra as peças e as pode parar. Provisório.</summary>
        public const int InspectorPrice = 200;
        /// <summary>O controlo. O primeiro é grátis.</summary>
        public const int CheckerPrice = 300;
        /// <summary>O separador. Provisório.</summary>
        public const int SorterPrice = 400;
        /// <summary>O ecrã de um tapete.</summary>
        public const int GaugePrice = 80;
        /// <summary>Laser, contador, câmara, leitor de pedidos, semáforo e botão.</summary>
        public static readonly int[] SensePrice = { 60, 90, 250, 350, 100, 40 };
        /// <summary>O tapete oval: a parte fixa e cada célula de comprimento. E uma área de carga dele. Provisório.</summary>
        public const int OvalPrice = 400, OvalCell = 40, OvalTable = 150;
        /// <summary>O que se recebe ao apagar um tubo, em percentagem do preço. Mudá-lo de sítio não custa nada.</summary>
        public const int TubeBack = 50;
        /// <summary>Uma válvula no tubo.</summary>
        public const int ValvePrice = 30;
        /// <summary>Tinta que se perde em cada célula de tubo ao mudar de cor, em euros.</summary>
        public const float TubeFlush = 0.5f;
        /// <summary>O que leva um depósito, em litros, o preço de cada litro, e quantos lhe chegam por segundo de um tubo.</summary>
        public const int TankLitres = 100, InkPrice = 1;
        public const float TankFlow = 2;
        /// <summary>Litros que leva o tambor de uma bomba. Uma bomba nova já vem cheia.</summary>
        public const float DrumLitres = 200;
        /// <summary>Litros de tinta por cada metro quadrado de peça.</summary>
        public const float InkPerArea = 0.15f;
        /// <summary>Luz de uma bomba ligada a uma cabine, e de uma que não está ligada a nenhuma.</summary>
        public const double PumpLight = 10, PumpIdle = 1;
        /// <summary>Luz por dia da misturadora e do depósito, a dar tinta e parados.</summary>
        public const double MixerLight = 20, MixerIdle = 2, TankLight = 5, TankIdle = 1;
        public const double BinLight = 10, BinIdle = 1;
        public const double TurnerLight = 10, TurnerIdle = 1;
        public const double InspectorLight = 10, InspectorIdle = 1;
        public const double CheckerLight = 20, CheckerIdle = 2;
        public const double SorterLight = 15, SorterIdle = 2;
        public const double OvalLight = 30, OvalIdle = 3, OvalUpkeep = 10;

        /// <summary>As máquinas de vidro que se compram prontas: preço, luz por dia a trabalhar e parada, e manutenção.</summary>
        /// <summary>O pulmão paga-se pelo tamanho, em metros cúbicos, e a luz é a do empurrador, dos rolos e do ecrã.</summary>
        public static int RackPrice(float volume) => Mathf.RoundToInt((300 + 60 * volume) / 10) * 10;
        public const double RackLight = 30, RackIdle = 3, RackUpkeep = 12;
        /// <summary>O contentor de sucata, a estante de sobras, e a embalagem (duas vezes: a primeira é a pequena de antigamente).</summary>
        public static readonly int[] GearPrice = { 60, 80, 450, 450 };
        /// <summary>A luz da embalagem por dia; a grande gasta o dobro. O contentor e a estante não gastam.</summary>
        public const double PackLight = 30, PackIdle = 2;
        /// <summary>O que a sucata paga por uma peça inteira. Um pedaço paga a parte dele.</summary>
        public static int SkipPay(Substance s) => s switch { Substance.Ferro => 2, Substance.Alumínio => 3, Substance.Cobre => 4, _ => 1 };
        public const int CoolerPrice = 250, CrusherPrice = 300, DryerPrice = 250;
        /// <summary>Segundos que a tinta leva a secar ao ar, e quantas vezes mais depressa seca no túnel.</summary>
        public const float DrySeconds = 10, DryerRate = 5;
        public const double CoolerLight = 40, CrusherLight = 50, PlantIdle = 3, PlantUpkeep = 15;
        /// <summary>Quantas vezes mais depressa o vidro arrefece no túnel.</summary>
        public const float CoolerRate = 5;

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

        /// <summary>Preço de uma célula, pela ordem de ConveyorKind. Uma célula de largura custa o mesmo.</summary>
        static readonly int[] beltPrice = { 5, 5, 8, 4, 14, 14, 8 };
        public static int BeltPrice(ConveyorKind kind) => beltPrice[(int)kind];
        /// <summary>O que uma célula fora do chão custa a mais, pelas pernas e travessas: conta-se por cada altura. Provisório.</summary>
        public const int StandPrice = 10;
        public static int BeltHeight(int deck, int climb) => StandPrice * (deck + (climb != 0 ? 1 : 0));

        /// <summary>Peso a partir do qual uma peça gasta mais o tapete, no nível 1, em quilos, pela mesma ordem. Um cubo de ferro pesa 63.</summary>
        static readonly int[] beltWeight = { 40, 70, 90, 20, 250, 30, 70 };
        /// <param name="resist">Nível da resistência, de 0 a 2: cada um leva mais 25%.</param>
        public static float BeltMaxWeight(ConveyorKind kind, int resist) => beltWeight[(int)kind] * (1 + 0.25f * resist);
        /// <summary>Quanto se gasta com cada nível de resistência.</summary>
        public static float BeltResist(int resist) => 1 - 0.25f * resist;

        /// <summary>O que se pagou por célula até este nível de resistência: 3 € do primeiro para o segundo e 6 € para o terceiro.</summary>
        public const int ResistLevels = 3;
        public static int BeltResistPrice(int resist) => resist == 0 ? 0 : resist == 1 ? 3 : 9;

        /// <summary>Quilos de um cubo inteiro de cada material.</summary>
        public static float Weight(Substance m) => m switch { Substance.Ferro => 63, Substance.Alumínio => 22, Substance.Vidro => 20, Substance.Areia => 25, Substance.Cobre => 72, Substance.Plástico => 8, _ => 5 };
        /// <summary>Uma peça com menos do que isto de lado é pequena, ou muito pequena. Em células.</summary>
        public const float SmallPart = 0.295f, TinyPart = 0.12f;

        /// <summary>Graus a que as peças saem do forno, a partir de quantos estão quentes e muito quentes, e segundos que levam a arrefecer para um terço.</summary>
        public const float OvenHeat = 500, Hot = 150, VeryHot = 300, Cooling = 12;
        /// <summary>Segundos que o vidro acabado de fazer leva a arrefecer ao ar, até se poder trabalhar.</summary>
        public static float AirSeconds => Cooling * Mathf.Log((OvenHeat - 20) / (Hot - 20));

        // ---------- Velocidade e desgaste dos tapetes ----------

        /// <summary>O mínimo do cursor, a que velocidade se põe um tapete novo, e onde acabam a zona verde e a amarela. Em percentagem do máximo.</summary>
        public const int MinPace = 30, NewPace = 80, GreenPace = 80, YellowPace = 95;
        /// <summary>Quanto mais se gasta em cada zona do cursor.</summary>
        public static int PaceWear(int pace) => pace > YellowPace ? 4 : pace > GreenPace ? 2 : 1;
        /// <summary>Dias de jogo, sempre com peças em cima, até um tapete ficar todo gasto sem erros nenhuns.</summary>
        public const float BeltLife = 40;
        /// <summary>Quanto mais se gasta com peças que não são para aquele tapete, e com a linha entupida. E o que o chão de madeira poupa com peças pesadas.</summary>
        public const float RoughWear = 4, JamWear = 2, WoodSaves = 0.3f;
        /// <summary>A partir de que desgaste se passa a cada estado, e que parte da velocidade fica.</summary>
        static readonly float[] wearFrom = { 0, 0.35f, 0.65f, 0.9f }, wearSpeed = { 1, 0.9f, 0.75f, 0.5f };
        public static readonly string[] WearNames = { "Novo", "Usado", "Gasto", "Muito gasto" };
        public static int WearState(float wear) { int s = 3; while (wear < wearFrom[s]) s--; return s; }
        public static float WearSpeed(int state) => wearSpeed[state];
        /// <summary>Dias entre duas avarias, dias até avariar com um erro por corrigir (gasto e muito gasto), e segundos até ficar reparado sozinho.</summary>
        public const float BreakEvery = 3, BreakWorn = 4, BreakVeryWorn = 2, RepairTime = 300;
        /// <summary>Manutenção automática, para a fábrica toda. O plano pede também 30 pontos, que ainda não existem no jogo.</summary>
        public const int CarePrice = 4000;

        // ---------- Elevadores de peças, pela ordem de LiftKind ----------

        public const int LiftLevels = 3;
        static readonly int[] liftPrice = { 400, 700, 1400, 900 };
        static readonly int[][] liftRate = { new[] { 10, 15, 20 }, new[] { 15, 22, 30 }, new[] { 60, 90, 120 }, new[] { 50, 75, 100 } };
        static readonly int[][] liftStep = { new[] { 0, 300, 600 }, new[] { 0, 500, 1000 }, new[] { 0, 1000, 2000 }, new[] { 0, 700, 1400 } };
        /// <summary>Quanto custa a mais cada nível da fábrica para lá do segundo, em parte do preço.</summary>
        public const float LiftFloor = 0.4f;
        /// <param name="floors">Níveis da fábrica que ele atravessa: dois ou mais.</param>
        public static int LiftPrice(LiftKind k, int floors) => Mathf.RoundToInt(liftPrice[(int)k] * (1 + LiftFloor * Mathf.Max(0, floors - 2)));
        /// <summary>O máximo de peças por minuto, a subir um nível, com o cursor no fim do verde.</summary>
        /// <param name="level">De 0 a 2.</param>
        public static int LiftRate(LiftKind k, int level) => liftRate[(int)k][level];
        /// <summary>O que custa melhorar um elevador de um nível para outro.</summary>
        public static int LiftUpgrade(LiftKind k, int from, int to) { int sum = 0; for (int i = from + 1; i <= to; i++) sum += liftStep[(int)k][i]; return sum; }

        /// <summary>Água: o que se paga sempre, e o que gasta um forno sempre a trabalhar.</summary>
        public const double BaseWater = 20, OvenWater = 30, GlassWater = 20, PlasticWater = 10;
        /// <summary>Manutenção de cada coisa, mesmo parada.</summary>
        /// <summary>
        /// Peças do braço: rolamento do ombro, motor e correia do punho. O preço de uma nova, com a manutenção automática e à mão, e os dias
        /// de jogo que duram sempre a trabalhar. Trocadas quando ficam gastas, custam por dia o mesmo que MachineUpkeep.
        /// </summary>
        public static readonly int[] ArmPrice = { 15, 30, 10 }, HandPrice = { 8, 15, 5 };
        public static readonly float[] ArmLife = { 3.5f, 7, 2.3f };
        public static readonly string[] ArmParts = { "Rolamento do ombro", "Motor do ombro", "Correia do punho" };
        /// <summary>O que as peças de um braço custam por dia, sempre a trabalhar, trocadas quando ficam gastas.</summary>
        public static double ArmDay { get { double sum = 0; for (int i = 0; i < 3; i++) sum += ArmPrice[i] / (ArmLife[i] * wearFrom[2]); return sum; } }
        /// <summary>Nas máquinas com braço de manutenção não se paga por dia: pagam-se as peças gastas.</summary>
        public const double MachineUpkeep = 20, BeltUpkeep = 0.4, LiftUpkeep = 12, ForkliftUpkeep = 12;

        // ---------- Matérias-primas, em euros ----------

        /// <summary>Preço de um cubo de cada material. O plástico é um saco de grão, e dá um cubo inteiro. O vidro só vem em chapa, a 10 €: mais cara do que a areia para a fazer no forno.</summary>
        const int Sand = 3, Wood = 4, Plastic = 6, Iron = 8, Aluminium = 10, Copper = 14, Glass = 104;
        static int Cube(Substance m) => m switch { Substance.Areia => Sand, Substance.Ferro => Iron, Substance.Alumínio => Aluminium, Substance.Vidro => Glass, Substance.Cobre => Copper, Substance.Plástico => Plastic, _ => Wood };
        /// <summary>Um rolo de fio de cobre.</summary>
        internal const int Reel = 28;
        /// <summary>O tamanho de cada forma, em relação ao cubo.</summary>
        public static float Size(RawForm f) => f switch
        {
            RawForm.Cilindro => 0.785f, RawForm.Barra => 0.3f, RawForm.Varão => 0.151f, RawForm.Rolo => 0.339f, RawForm.Tábua => 0.072f, RawForm.Chapa => 0.096f, _ => 1
        };
        /// <summary>Preço de uma peça, sem desconto. Nenhuma custa menos de 1 €.</summary>
        public static int RawPrice(RawKind k) => k == RawKind.Wire ? Reel : Mathf.Max(1, Mathf.RoundToInt(Cube(k.substance) * Size(k.form)));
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
            new FloorRule(8, 1, 1, 1, null, "30% menos desgaste dos tapetes com peças pesadas"),                    // Blocos de madeira
            new FloorRule(14, 1, 1, 1, "Aguenta também a prensa pesada", "Aguenta fornos nos níveis de cima") // Chão reforçado
        };
    }
}
