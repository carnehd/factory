using UnityEngine;

namespace Factory
{
    /// <summary>Preços e efeitos por afinar, todos no mesmo sítio. Mudar um número aqui chega: os menus leem daqui.</summary>
    public static class Balance
    {
        public readonly struct FloorRule
        {
            /// <summary>Preço por célula, em euros.</summary>
            public readonly int price;
            /// <summary>Velocidade das empilhadoras neste chão. 1 é a do betão gasto.</summary>
            public readonly float drive;
            /// <summary>Vantagem decidida que ainda não existe no jogo.</summary>
            public readonly string later;
            public FloorRule(int price, float drive, string later) { (this.price, this.drive, this.later) = (price, drive, later); }
            /// <summary>O que o chão já faz, ou null.</summary>
            public string Now => drive > 1 ? $"Empilhadoras {Mathf.RoundToInt((drive - 1) * 100)}% mais rápidas" : null;
        }

        /// <summary>Pela ordem de FloorFinish.All. Aplicar um chão por cima de outro paga o preço inteiro do novo.</summary>
        public static readonly FloorRule[] Floors =
        {
            new FloorRule(0, 1, null),                                                  // Betão gasto
            new FloorRule(4, 1.25f, "Gasta menos luz"),                                 // Betão polido
            new FloorRule(8, 1, "Menos manutenção das máquinas"),                       // Resina cinza
            new FloorRule(14, 1.5f, null),                                              // Resina verde
            new FloorRule(8, 1, "Menos desgaste com peças pesadas"),                    // Blocos de madeira
            new FloorRule(14, 1, "Aguenta mais peso, bom para os níveis de cima")       // Chapa de aço
        };
    }
}
