using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Desgaste dos braços: o rolamento do ombro, o motor e a correia do punho gastam-se cada um ao seu ritmo, só com o braço a trabalhar.
    /// A peça mais gasta diz quanto o braço abranda. Nunca para. Trocam-se as gastas, já e pelo preço inteiro, ou à mão por metade.
    /// </summary>
    public static class ArmCare
    {
        /// <summary>De quantos em quantos passos se fazem as contas: os mesmos do desgaste dos tapetes.</summary>
        internal static void Step(Game g)
        {
            const float days = BeltCare.Every / (float)Accounts.DaySteps;
            foreach (var e in g.grid.entities)
            {
                if (!(e is Machine { HasArm: true } m) || m.off || !Accounts.Working(m)) continue;
                bool had = Balance.WearState(m.Wear) == 3;
                // O chão de resina cinza poupa na manutenção das máquinas: aqui, no desgaste.
                float part = days * (float)Balance.Floors[g.floors[m.cells[0]]].upkeep * m.Strain;
                for (int z = 0; z < m.wear.Length; z++) m.wear[z] = Mathf.Min(1, m.wear[z] + part / Balance.ArmLife[z]);
                if (!had && Balance.WearState(m.Wear) == 3) g.hud.Toast($"O braço de «{m.bp.name}» está muito gasto e trabalha a {Mathf.RoundToInt(Balance.WearSpeed(3) * 100)}% da velocidade.", true);
            }
        }

        /// <summary>As peças a trocar agora: as gastas ou, se nenhuma o está, as que já abrandam o braço.</summary>
        public static List<int> Due(float[] wear)
        {
            var all = new List<int>();
            for (int least = 2; least > 0 && all.Count == 0; least--)
                for (int z = 0; z < wear.Length; z++) if (Balance.WearState(wear[z]) >= least) all.Add(z);
            return all;
        }

        public static int Price(List<int> parts, bool hand)
        {
            int sum = 0;
            foreach (int z in parts) sum += (hand ? Balance.HandPrice : Balance.ArmPrice)[z];
            return sum;
        }

        /// <summary>A manutenção que falta: a parte já gasta de cada peça. Desconta-se ao apagar a máquina.</summary>
        public static int Owed(float[] wear)
        {
            float sum = 0;
            for (int z = 0; wear != null && z < wear.Length; z++) sum += wear[z] * Balance.ArmPrice[z];
            return Mathf.RoundToInt(sum);
        }
    }
}
