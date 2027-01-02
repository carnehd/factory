using UnityEngine;

namespace Factory
{
    /// <summary>A dificuldade de uma fábrica. Os números ficam no ficheiro dela: não mudar a ordem.</summary>
    public enum Hardness { Normal, Fácil, Difícil, Livre }

    /// <summary>O que cada dificuldade muda. O Normal é o jogo como sempre foi, e as fábricas de antes são todas dele.</summary>
    public static class Levels
    {
        /// <summary>A da fábrica aberta. Só há uma de cada vez.</summary>
        public static Hardness Now { get; internal set; }
        /// <summary>A da próxima fábrica a começar.</summary>
        internal static Hardness next;

        /// <summary>Por esta ordem na página.</summary>
        public static readonly Hardness[] All = { Hardness.Fácil, Hardness.Normal, Hardness.Difícil, Hardness.Livre };

        /// <summary>Com o Livre, o dinheiro nunca acaba.</summary>
        public static bool Free => Now == Hardness.Livre;
        public const int Endless = 999999999;

        public static int Money(Hardness l) => l switch { Hardness.Fácil => 3000, Hardness.Difícil => 750, Hardness.Livre => Endless, _ => Game.StartMoney };
        /// <summary>O que pagam os pedidos, em relação ao Normal.</summary>
        public static float Pays(Hardness l) => l switch { Hardness.Fácil => 1.25f, Hardness.Difícil => 0.8f, _ => 1 };
        /// <summary>A luz, a água, a manutenção e a renda.</summary>
        public static float Bills(Hardness l) => l switch { Hardness.Fácil => 0.5f, Hardness.Difícil => 1.5f, Hardness.Livre => 0, _ => 1 };
        /// <summary>O desgaste dos tapetes e dos elevadores.</summary>
        public static float Wear(Hardness l) => l switch { Hardness.Fácil => 0.5f, Hardness.Difícil => 2, Hardness.Livre => 0, _ => 1 };

        public static int Price(int normal) => normal <= 0 || Pays(Now) == 1 ? normal : Mathf.Max(1, Mathf.RoundToInt(normal * Pays(Now)));

        public static string Says(Hardness l) => l switch
        {
            Hardness.Fácil => "Mais dinheiro e contas mais baixas, para aprender com calma.",
            Hardness.Difícil => "Pouco dinheiro e contas altas. Cada máquina tem de render.",
            Hardness.Livre => "Sem contas nem falta de dinheiro, para construir à vontade.",
            _ => "O jogo como foi pensado."
        };
    }
}
