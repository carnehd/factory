using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Materiais com fotografias de materiais verdadeiros, só enquanto o mapa de testes está aberto. As cópias com a
    /// fotografia estão em Resources/MatsPhoto (ver RealPhotoSkins, no editor); aqui passa-se o pormenor delas para o
    /// material de sempre, e tira-se outra vez, para comparar. No jogo ninguém chama isto: os materiais ficam como são.
    /// </summary>
    public static class PhotoSkins
    {
        static readonly string[] Names =
        {
            "RealRubber", "RealHose", "RealGalva", "RealCast", "RealBearing", "RealBlack", "RealBed", "RealAir", "RealCup",
            "RealRackBlue", "RealRackOrange", "RealDrum", "RealBelt", "RealBeltRubber"
        };

        /// <summary>Só o que a fotografia muda. O resto do material (cor, rolos a rodar, tela a andar) não se toca.</summary>
        readonly struct Skin
        {
            readonly Texture detail;
            readonly float scale, relief, dirt, uneven;

            public Skin(Material m)
            {
                detail = m.GetTexture("_Detail");
                (scale, relief, dirt, uneven) = (m.GetFloat("_Scale"), m.GetFloat("_Relief"), m.GetFloat("_Dirt"), m.GetFloat("_Uneven"));
            }

            public void Put(Material m)
            {
                m.SetTexture("_Detail", detail);
                m.SetFloat("_Scale", scale);
                m.SetFloat("_Relief", relief);
                m.SetFloat("_Dirt", dirt);
                m.SetFloat("_Uneven", uneven);
            }
        }

        static Dictionary<string, (Material live, Skin plain, Skin photo)> all;

        public static bool On { get; private set; }

        /// <summary>Quantos materiais têm fotografia.</summary>
        public static int Count => all?.Count ?? 0;

        /// <summary>Liga ou desliga as fotografias. Com root, também nas cópias que os tapetes dele fizeram do material.</summary>
        public static void Use(bool on, Transform root = null)
        {
            // No editor, mexer num material partilhado ficava gravado no projeto.
            if (Application.isEditor) return;
            if (all == null)
            {
                all = new Dictionary<string, (Material, Skin, Skin)>();
                foreach (string name in Names)
                {
                    var (live, photo) = (Resources.Load<Material>("Mats/" + name), Resources.Load<Material>("MatsPhoto/" + name));
                    if (live && photo && live.HasProperty("_Detail")) all[live.name] = (live, new Skin(live), new Skin(photo));
                }
            }
            foreach (var (live, plain, photo) in all.Values) (on ? photo : plain).Put(live);
            if (root)
            {
                var done = new HashSet<Material>();
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials)
                        if (m && all.TryGetValue(m.name, out var skin) && m != skin.live && done.Add(m)) (on ? skin.photo : skin.plain).Put(m);
            }
            On = on;
        }
    }
}
