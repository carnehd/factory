using System;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O que o forno de plástico sabe fazer: o tamanho que cabe no molde conforme quantas peças ele faz de cada vez, as formas que
    /// saem dele, a parede e o tempo que leva. Na Oficina a peça está de pé; no molde deita-se, com a boca para o lado que abre.
    /// </summary>
    public static class Plastic
    {
        const float S = PartItem.Scale;
        /// <summary>A parede mais fina e a mais grossa, em centímetros.</summary>
        public const int WallLeast = 2, WallMost = 20;
        public static readonly int[] Counts = { 1, 2, 4 };
        /// <summary>Segundos de cada parte da volta: fechar, injetar, abrir, empurrar e cair.</summary>
        public const float Shut = 1.2f, Inject = 1.2f, Open = 1.2f, Push = 0.7f, Fall = 0.9f;
        const float Away = 0.6f;

        public static ToolStep Step() => new ToolStep { type = ToolType.Molde, profile = TurnProfile.Bloco, size = new Vector3(0.5f, 0.3f, 0.4f), hollow = true, wall = 0.04f, count = 1 };

        public static int Count(ToolStep s) => s.count >= 4 ? 4 : s.count >= 2 ? 2 : 1;
        public static float Wall(ToolStep s) => s.wall > 0 ? s.wall : Processor.GlassWall;
        public static bool Hollow(ToolStep s) => s.hollow && Processor.CanBeHollow(s);

        /// <summary>O maior tamanho de uma peça, em centímetros inteiros: largura, altura e fundo.</summary>
        public static Vector3Int Room(int count)
        {
            var c = RealInject.Cavities(count)[0];
            int Cm(float m) => Mathf.FloorToInt(m / S * 100 + 0.01f);
            return new Vector3Int(Cm(c.high), Cm(c.deep), Cm(c.wide));
        }
        /// <summary>O maior diâmetro de uma peça redonda.</summary>
        public static int Round(int count) { var r = Room(count); return Mathf.Min(r.x, r.z); }

        /// <summary>O raio mais largo desta forma redonda, em unidades.</summary>
        static float Widest(ToolStep s)
        {
            float w = 0;
            for (int i = 0; i <= 32; i++) w = Mathf.Max(w, Processor.MoldRadius(s, i / 32f));
            return w;
        }
        static bool Ball(ToolStep s) => s.profile == TurnProfile.Esfera;
        static bool Block(ToolStep s) => s.profile == TurnProfile.Bloco;
        /// <summary>A caixa em que a peça cabe, em unidades.</summary>
        public static Vector3 Size(ToolStep s) => Block(s) ? s.size : Ball(s) ? Vector3.one * s.size.x : new Vector3(Widest(s) * 2, s.size.y, Widest(s) * 2);

        /// <summary>A parede mais fina que uma peça deste tamanho aguenta sem entortar, em centímetros: 1 por cada 15.</summary>
        public static int Thinnest(ToolStep s)
        {
            var z = Size(s);
            return Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(z.x, Mathf.Max(z.y, z.z)) * 100 / 15 - 0.01f), WallLeast, WallMost);
        }

        /// <summary>Porque é que este molde não faz a peça, ou null.</summary>
        public static string Why(ToolStep s)
        {
            int n = Count(s);
            var room = Room(n);
            var z = Size(s) * 100;
            string each = n == 1 ? "uma peça de cada vez" : n + " peças de cada vez";
            if (z.y > room.y + 0.05f) return $"com {each}, o molde só leva {room.y} cm de altura";
            if (Block(s) && (z.x > room.x + 0.05f || z.z > room.z + 0.05f)) return $"com {each}, o molde só leva {room.x} cm de largura e {room.z} cm de fundo";
            if (!Block(s) && z.x > Round(n) + 0.05f) return $"com {each}, o molde só leva {Round(n)} cm de diâmetro";
            if (s.hollow && !Ball(s) && !Processor.CanBeHollow(s)) return "para ficar oca, a peça precisa de uma boca larga em cima";
            bool hollow = Hollow(s);
            if (!Block(s) && !Ball(s))
            {
                // O macho sai pela boca, e a peça sai do molde a direito: nada pode alargar para trás de onde já apertou.
                bool falling = false;
                float last = Processor.MoldRadius(s, 0);
                for (int i = 1; i <= 32; i++)
                {
                    float r = Processor.MoldRadius(s, i / 32f);
                    if (hollow && r < last - 0.002f) return "a peça fica presa no molde: o fundo é mais largo do que a boca";
                    if (r > last + 0.002f && falling) return "a peça fica presa no molde: alarga, aperta e volta a alargar";
                    falling |= r < last - 0.002f;
                    last = r;
                }
            }
            return hollow && Wall(s) * 100 < Thinnest(s) - 0.05f ? $"a parede é fina de mais para este tamanho, e entortava: precisa de {Thinnest(s)} cm" : null;
        }

        /// <summary>A arrefecer: conta a parede, ou metade do lado mais pequeno de uma peça cheia. O dobro da parede é o dobro do tempo.</summary>
        public static float Cool(ToolStep s)
        {
            var z = Size(s);
            float thick = Hollow(s) ? Wall(s) : Mathf.Min(z.x, Mathf.Min(z.y, z.z)) / 2;
            return Mathf.Clamp(thick * 100 * 0.5f, 0.8f, 12);
        }

        /// <summary>Segundos por peça: uma volta do molde, a dividir pelas que ele faz.</summary>
        public static float Cycle(ToolStep s) => (Shut + Inject + Cool(s) + Open + Push + Fall + Away) / Count(s);

        /// <summary>A peça que este molde faz. Null se não a faz.</summary>
        public static PartShape Made(ToolStep s) => Processor.ApplyCached(PartShape.Raw(RawKind.Grain), s) is { missed: false } r ? r.main : null;

        /// <summary>O plástico de uma peça, ao preço do saco.</summary>
        public static float Price(PartShape p) => p.volume * Balance.RawPrice(RawKind.Grain);

        /// <summary>A cavidade desta peça, deitada no molde.</summary>
        internal static RealInject.Hole Hole(ToolStep s)
        {
            var z = Size(s) * S;
            return new RealInject.Hole
            {
                high = z.x, deep = z.y, wide = z.z, wall = Hollow(s) ? Wall(s) * S : 0, round = !Block(s),
                radius = u => Ball(s) ? z.x / 2 * Mathf.Sqrt(Mathf.Max(0, 1 - (1 - 2 * u) * (1 - 2 * u))) : Processor.MoldRadius(s, 1 - u) * S
            };
        }

        // ---------- A cor com que sai do molde ----------

        public const float Heat = 220;
        static readonly Color hot = new Color(0.3f, 0.5f, 0.86f), cold = new Color(0.05f, 0.22f, 0.62f);
        public static void Warm(PartItem p)
        {
            float k = Mathf.InverseLerp(Balance.Hot, Heat, p.Heat);
            p.Tint(k <= 0 ? (Color?)null : Color.Lerp(cold, hot, k));
        }
    }
}
