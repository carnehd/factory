using System.IO;
using UnityEditor;
using UnityEngine;

namespace Factory.EditorTools
{
    /// <summary>
    /// Materiais realistas que ainda eram desenhados por código, agora com fotografias de materiais verdadeiros (pasta Fotos/,
    /// de ambientCG.com, licença CC0). Não mexe nos materiais do jogo: faz uma cópia de cada um em Resources/MatsPhoto, com o
    /// pormenor tirado da fotografia, e é o mapa de testes que a põe por cima do original enquanto está aberto (PhotoSkins).
    /// Como em ProjectSetup.RealPhotos, da fotografia vem o relevo e o brilho irregular; a cor continua a ser a do material.
    /// </summary>
    public static class RealPhotoSkins
    {
        const string Folder = "Assets/Resources/MatsPhoto";

        public static void Make()
        {
            if (!File.Exists("Fotos/Rubber004_NormalGL.jpg")) { Debug.LogWarning("[Factory] Faltam as fotografias novas em Fotos: os materiais ficam como estão."); return; }
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Resources", "MatsPhoto");

            var rubber = Bumps("PhotoRubberDetail", "Rubber004", 0.17f);
            var zinc = Bumps("PhotoZincDetail", "Metal032", 0.16f);
            var cast = Bumps("PhotoCastDetail", "Metal046A", 0.17f);
            var powder = Bumps("PhotoPowderDetail", "Metal027", 0.16f);
            var plastic = Bumps("PhotoPlasticDetail", "Plastic012A", 0.15f);
            var paint = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/PhotoPaintDetail.png");

            // Borracha dos pés, dos batentes e das mangueiras.
            Skin("RealRubber", rubber, 2.5f, 0.5f, 0.12f, 0.3f);
            Skin("RealHose", rubber, 4, 0.35f, 0.08f, 0.25f);
            // Chapa zincada das guardas e dos pés dos tapetes.
            Skin("RealGalva", zinc, 1.2f, 0.5f, 0.06f, 0.4f);
            // Ferro fundido pintado: motores, redutores e chumaceiras.
            Skin("RealCast", cast, 3, 0.9f, 0.2f, 0.35f);
            Skin("RealBearing", cast, 3, 0.8f, 0.15f, 0.3f);
            // Preto das estruturas, pintado a pó.
            Skin("RealBlack", powder, 2.5f, 0.4f, 0.15f, 0.3f);
            Skin("RealBed", powder, 2.5f, 0.5f, 0.3f, 0.35f);
            // Plásticos.
            Skin("RealAir", plastic, 4, 0.35f, 0.06f, 0.2f);
            Skin("RealCup", plastic, 4, 0.35f, 0.06f, 0.2f);
            // Tinta das estantes e dos bidões, com a fotografia que as outras tintas já usam.
            if (paint) foreach (string name in new[] { "RealRackBlue", "RealRackOrange", "RealDrum" }) Skin(name, paint, 0.7f, 0.2f, 0.08f, 0.16f);

            // Tela dos tapetes: fica o desenho dela (emenda, pó, riscos) e junta-se o grão da borracha a sério.
            Belt("RealBelt", "PhotoBeltDetail", 0.55f, 0.5f);
            Belt("RealBeltRubber", "PhotoBeltRubberDetail", 0.55f, 0.5f);
            AssetDatabase.SaveAssets();
        }

        static Color[] Read(string file, out int width, out int height)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            t.LoadImage(File.ReadAllBytes(file));
            (width, height) = (t.width, t.height);
            var all = t.GetPixels();
            Object.DestroyImmediate(t);
            return all;
        }

        static Texture2D Write(string name, int w, int h, Color[] all, int most = 0)
        {
            string path = $"Assets/Art/Textures/{name}.png";
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            t.SetPixels(all);
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = false;
            imp.filterMode = FilterMode.Trilinear;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 8;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            if (most > 0) imp.maxTextureSize = most;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Quanto a fotografia tem de mais e menos baço, à volta de zero e com a mesma força em todas.</summary>
        static float[] Gloss(Color[] rough, float contrast)
        {
            float mean = 0, vary = 0;
            foreach (var c in rough) mean += c.r / rough.Length;
            foreach (var c in rough) vary += (c.r - mean) * (c.r - mean) / rough.Length;
            float k = contrast / Mathf.Max(Mathf.Sqrt(vary), 0.004f);
            var all = new float[rough.Length];
            for (int i = 0; i < all.Length; i++) all[i] = (rough[i].r - mean) * k;
            return all;
        }

        /// <summary>Pormenor para o shader Surface: relevo em RG e brilho irregular em B.</summary>
        static Texture2D Bumps(string name, string from, float contrast)
        {
            var n = Read($"Fotos/{from}_NormalGL.jpg", out int w, out int h);
            var gloss = Gloss(Read($"Fotos/{from}_Roughness.jpg", out _, out _), contrast);
            var all = new Color[w * h];
            for (int i = 0; i < all.Length; i++) all[i] = new Color(n[i].r, n[i].g, Mathf.Clamp01(0.5f + gloss[i]), 0);
            return Write(name, w, h, all);
        }

        static Material Copy(string name)
        {
            var from = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Resources/Mats/{name}.mat");
            if (!from) { Debug.LogWarning("[Factory] Fotografias: não há o material " + name); return null; }
            string path = $"{Folder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(from), path);
            else
            {
                // Começa sempre igual ao original, para acompanhar o que nele mudar.
                m.shader = from.shader;
                m.CopyPropertiesFromMaterial(from);
            }
            m.enableInstancing = from.enableInstancing;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Skin(string name, Texture2D detail, float scale, float relief, float dirt, float uneven)
        {
            var m = Copy(name);
            if (!m) return;
            m.SetTexture("_Detail", detail);
            m.SetFloat("_Scale", scale);
            m.SetFloat("_Relief", relief);
            m.SetFloat("_Dirt", dirt);
            m.SetFloat("_Uneven", uneven);
        }

        /// <summary>
        /// A tela tem o pormenor alinhado com o desenho dela, 0,74 m de largo por 4 m de comprido: a borracha repete-se duas
        /// vezes ao largo e onze ao comprido, para o grão ficar quadrado.
        /// </summary>
        static void Belt(string name, string made, float relief, float gloss)
        {
            string own = $"Assets/Art/Textures/{name}Detail.png";
            var m = Copy(name);
            if (!m || !File.Exists(own)) return;
            var skin = Read(own, out int w, out int h);
            var n = Read("Fotos/Rubber004_NormalGL.jpg", out int pw, out int ph);
            var shine = Gloss(Read("Fotos/Rubber004_Roughness.jpg", out _, out _), 0.17f);
            const int across = 2, along = 11;
            var all = new Color[w * h];
            System.Threading.Tasks.Parallel.For(0, h, y =>
            {
                int py = (int)((long)y * along * ph / h % ph);
                for (int x = 0; x < w; x++)
                {
                    int at = py * pw + (int)((long)x * across * pw / w % pw);
                    var c = skin[y * w + x];
                    all[y * w + x] = new Color(Mathf.Clamp01(c.r + (n[at].r - 0.5f) * relief), Mathf.Clamp01(c.g + (n[at].g - 0.5f) * relief), Mathf.Clamp01(c.b + shine[at] * gloss), c.a);
                }
            });
            m.SetTexture("_Detail", Write(made, w, h, all, Mathf.Max(w, h)));
        }
    }
}
