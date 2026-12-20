using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Tinta num troço da linha realista (a misturadora, ou o tubo e a cabine). Os modelos são feitos com a tinta laranja;
    /// aqui essa tinta passa a ser uma cópia só deste troço, que pode mudar para qualquer cor.
    /// </summary>
    internal sealed class RealInk
    {
        const string Wet = "RealInkOrange", Dry = "RealSpeck";
        readonly Material wet, dry;
        Color from, to;
        float way = 1;

        /// <summary>Cor que se vê agora no troço.</summary>
        public Color Now => Color.Lerp(from, to, way);
        public bool Changing => way < 1;

        public RealInk(params Transform[] parts)
        {
            (wet, dry) = (Mats.Copy(Wet), Mats.Copy(Dry));
            foreach (var t in parts)
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.sharedMaterial == Mats.Sample(Wet)) r.sharedMaterial = wet;
                    else if (r.sharedMaterial == Mats.Sample(Dry)) r.sharedMaterial = dry;
        }

        /// <summary>Passa para outra cor: de repente, ou aos poucos com Tick.</summary>
        public void Set(Color c, bool slowly = false)
        {
            (from, to, way) = (Now, c, slowly ? 0 : 1);
            Show();
        }

        public void Tick(float dt)
        {
            if (way >= 1) return;
            way = Mathf.Min(1, way + dt / 2);
            Show();
        }

        void Show()
        {
            wet.SetColor(tint, Now);
            // Seca fica um pouco mais escura.
            dry.SetColor(tint, Now * 0.88f);
        }

        static readonly int tint = Shader.PropertyToID("_BaseColor");
        static readonly Dictionary<int, Material> ready = new Dictionary<int, Material>();

        /// <summary>Tinta lisa de uma cor (ver Paints), igual em todas as peças pintadas com ela.</summary>
        public static Material Ready(int id)
        {
            if (!ready.TryGetValue(id, out var m) || !m)
            {
                ready[id] = m = Mats.Copy(Wet);
                m.SetColor(tint, Paints.Of(id));
            }
            return m;
        }

        /// <summary>Faz uma textura a partir de outra que só diz quanto há de cada coisa em cada sítio.</summary>
        public static Texture2D Compose(Texture2D into, string material, System.Func<Color, Color> look)
        {
            var mask = (Texture2D)Mats.Sample(material).GetTexture("_BaseMap");
            const int mip = 1;
            int w = mask.width >> mip, h = mask.height >> mip;
            var c = mask.GetPixels(mip);
            for (int i = 0; i < c.Length; i++) c[i] = look(c[i]);
            if (!into) into = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = material, wrapMode = mask.wrapMode, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            into.SetPixels(c);
            into.Apply(true);
            return into;
        }
    }
}
