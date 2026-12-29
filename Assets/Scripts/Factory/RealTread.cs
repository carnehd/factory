using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// A tela de lâminas de aço das mesas das máquinas: fechada, para as peças pequenas não caírem. As lâminas são uma só malha, que avança até
    /// ao sítio da lâmina seguinte e volta atrás. O princípio e o fim ficam escondidos debaixo de uma chapa de passagem em cada ponta.
    /// Só mexe vista de perto: ao longe as lâminas fazem parte do corpo da máquina e não custam nada.
    /// </summary>
    public sealed class RealTread
    {
        const float T = BeltPath.Top, Top = T - 0.003f;
        /// <summary>Até onde se veem as lâminas, a contar do meio da mesa, e onde acaba a mesa.</summary>
        const float Seen = 0.39f, Reach = 0.475f;
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };

        readonly Transform t;
        readonly Renderer look;
        readonly Vector3 home;
        internal readonly float pitch;
        float phase;

        static int Count(float seen) => Mathf.RoundToInt(seen * 2 / 0.078f);

        RealTread(Transform t, float seen)
        {
            (this.t, home, pitch) = (t, t.localPosition, seen * 2 / Count(seen));
            look = t.GetComponentInChildren<Renderer>();
        }

        /// <summary>As lâminas que andam. O que está parado põe-se no corpo, com Fixed.</summary>
        /// <param name="half">Meia largura da tela, com as correntes.</param>
        internal static RealTread Show(Transform root, Part.Group g, float half, float x = 0, float seen = Seen)
        {
            var t = Part.Get($"Lâminas {half * 1000:0} {seen * 1000:0}", k => Slats(k, half, 0, seen)).Show(root, g, 0, false);
            t.localPosition = X * x;
            return new RealTread(t, seen);
        }

        /// <summary>As telas que este corpo já tem, pela ordem em que se puseram.</summary>
        /// <param name="from">Salta as primeiras partes: as do modelo de antes, que só desaparecem no fim da imagem.</param>
        internal static RealTread[] Of(Transform root, int from = 0)
        {
            var all = new System.Collections.Generic.List<RealTread>();
            for (int i = from; i < root.childCount; i++) if (root.GetChild(i) is var c && c.name.StartsWith("Lâminas ")) all.Add(new RealTread(c, float.Parse(c.name.Substring(c.name.LastIndexOf(' ') + 1)) / 1000));
            return all.ToArray();
        }

        /// <summary>A tela anda esta distância, para a frente.</summary>
        internal void Advance(float distance)
        {
            if (distance == 0) return;
            phase = Mathf.Repeat(phase + distance, pitch);
            if (look.isVisible) t.localPosition = home + Z * phase;
        }

        /// <summary>O que não mexe: a chapa de cada ponta, a bandeja por baixo, o veio e o motor.</summary>
        internal static void Fixed(Link k, float half, float x = 0, bool motor = true)
        {
            foreach (int e in Sides)
            {
                float mid = e * (Seen + Reach) / 2;
                k.On("RealSteel", new Vector3(x, T - 0.001f, mid), X, Z, Y).Plate(Mold.Rect(half * 2, Reach - Seen, 0.003f), -0.005f, 0, 0.001f, 1);
                foreach (int s in Sides) k.On("RealBolt", new Vector3(x + s * (half - 0.03f), T - 0.0025f, mid), X, Z, Y).Turn(12, (0, 0.007f), (0.0018f, 0.006f), (0.0018f, 0));
                // O veio que puxa a tela, por baixo da chapa.
                k.On("RealSteel", new Vector3(x, T - 0.055f, e * 0.43f), Y, Z, X).Turn(18, (-half, 0), (-half, 0.034f), (half, 0.034f), (half, 0));
            }
            k.On("RealFrame", new Vector3(x, T - 0.112f, 0), X, Z, Y).Plate(Mold.Rect(half * 2, 0.92f, 0.004f), -0.003f, 0.003f, 0.001f, 1);
            if (motor)
            {
                Vector3 m = new Vector3(x + half * 0.25f, T - 0.165f, 0.3f);
                k.On("RealFrame", m, Y, Z, X).Turn(24, (-0.11f, 0), (-0.11f, 0.036f), (-0.105f, 0.042f), (0.05f, 0.042f), (0.055f, 0.036f), (0.055f, 0));
                k.On("RealGalva", m + X * 0.09f, Z, Y, X).Plate(Mold.Rect(0.09f, 0.1f, 0.01f), -0.035f, 0.035f, 0.003f, 1);
            }
            Still(k, half, x);
        }

        /// <summary>Ao longe as lâminas ficam paradas, no corpo.</summary>
        internal static void Still(Link k, float half, float x = 0, float seen = Seen) { if (Mold.Rough) Slats(k, half, x, seen); }

        static void Slats(Link k, float half, float x, float seen)
        {
            int n = Count(seen);
            float pitch = seen * 2 / n;
            var one = RealBelt.Slab(half, pitch, Mold.Rough);
            var m = k.On("RealSlat", default, X, Y, Z);
            for (int i = 0; i <= n; i++) m.Stamp(one, new Vector3(x, Top, -seen + (i - 0.5f) * pitch), X, Y, Z);
        }
    }
}
