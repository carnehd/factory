using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O que atravessa vários andares só se vê até ao teto do andar à vista. Quem faz o corte é Surface.shader, nos materiais que saem daqui:
    /// são cópias iguais às de sempre, por isso o resto da fábrica não muda.
    /// </summary>
    public static class Storey
    {
        /// <summary>Espessura da laje: o teto de um andar fica isto abaixo do piso de cima.</summary>
        const float Slab = 0.14f;
        static readonly int Top = Shader.PropertyToID("_StoreyTop"), Cull = Shader.PropertyToID("_Cull");
        static readonly Dictionary<Material, Material> made = new Dictionary<Material, Material>();
        static bool cut;

        /// <summary>Corta pelo teto deste andar. No último, e com -1, vê-se tudo.</summary>
        public static void Show(int level)
        {
            bool now = level >= 0 && level < FactoryGrid.Levels - 1;
            Shader.SetGlobalFloat(Top, now ? (level + 1) * Lift.LevelHeight - Slab : 0);
            if (now == cut) return;
            cut = now;
            foreach (var m in made.Values) if (m) Sides(m);
        }

        /// <summary>O andar a que pertence uma coisa com o meio a esta altura.</summary>
        internal static int Of(float y) => Mathf.Clamp(Mathf.FloorToInt((y + Slab) / Lift.LevelHeight), 0, Lift.MaxLevels - 1);

        /// <summary>Com o corte à vista desenham-se também as faces de dentro, para um pilar cortado parecer cheio e não oco.</summary>
        static void Sides(Material m) => m.SetFloat(Cull, cut ? 0 : 2);

        /// <summary>O mesmo material, mas cortado pelo teto.</summary>
        internal static Material Of(Material m)
        {
            if (made.TryGetValue(m, out var c) && c) return c;
            if (m.shader.name == "Factory/Surface") c = new Material(m);
            else
            {
                // As lentes e os pontos de luz do corpo não brilham: só têm a cor.
                c = new Material(Mats.Sample("RealBlack"));
                bool lit = m.IsKeywordEnabled("_EMISSION") && m.HasProperty("_EmissionColor");
                Color k = lit ? m.GetColor("_EmissionColor") : m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.grey;
                if (k.maxColorComponent > 1) k /= k.maxColorComponent;
                k.a = 1;
                c.SetColor("_BaseColor", k);
            }
            c.name = m.name;
            c.SetFloat("_Storey", 1);
            made[m] = c;
            Sides(c);
            return c;
        }
    }
}
