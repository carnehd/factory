using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TextCore.Text;

namespace Factory
{
    /// <summary>
    /// Letras e símbolos para pintar no chão e nas placas. Cada textura guarda no alfa a distância à borda, com a borda a
    /// meio, por isso o recorte fica direito de perto e de longe.
    /// </summary>
    public static class Stencil
    {
        public sealed class Art
        {
            public Texture2D texture;
            /// <summary>Largura a dividir pela altura.</summary>
            public float aspect;
        }

        static readonly Dictionary<string, Art> made = new Dictionary<string, Art>();
        static FontAsset font;

        static Art Find(string key) => made.TryGetValue(key, out var a) && a.texture ? a : null;

        static Art Keep(string key, float[] field, int w, int h)
        {
            var px = new Color32[field.Length];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(field[i]) * 255));
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            t.SetPixels32(px);
            t.Apply(true, true);
            return made[key] = new Art { texture = t, aspect = w / (float)h };
        }

        /// <summary>Texto com a letra do jogo. Aceita mais do que uma linha.</summary>
        public static Art Text(string text)
        {
            if (Find("t:" + text) is Art old) return old;
            const int tall = 84, baseline = 22, rim = 8;
            string[] lines = text.Split('\n');
            if (!font)
            {
                try { font = FontAsset.CreateFontAsset("Segoe UI", "Bold", 64); }
                catch (System.Exception e) { Debug.LogWarning("Sem a letra do sistema: " + e.Message); }
            }
            // Sem a letra, a placa fica lisa.
            if (!font) return Keep("t:" + text, new float[16], 4, 4);
            font.TryAddCharacters(text.Replace("\n", ""), out _);
            // A alternativa nova dá as medidas mas não diz onde está a letra na textura.
#pragma warning disable 618
            UnityEngine.TextCore.Glyph Letter(char c) => font.TryGetGlyphIndex(c, out uint i) && font.glyphLookupTable.TryGetValue(i, out var g) ? g : null;
#pragma warning restore 618
            float Wide(string s)
            {
                float x = 0;
                foreach (char c in s) x += Letter(c)?.metrics.horizontalAdvance ?? 0;
                return x;
            }
            float widest = 1;
            foreach (string l in lines) widest = Mathf.Max(widest, Wide(l));
            int w = Mathf.CeilToInt(widest) + rim * 2, h = tall * lines.Length;
            var field = new float[w * h];
            var pages = new Dictionary<int, Color32[]>();
            for (int l = 0; l < lines.Length; l++)
            {
                float pen = (w - Wide(lines[l])) / 2;
                int floor = h - tall * (l + 1) + baseline;
                foreach (char c in lines[l])
                {
                    var letter = Letter(c);
                    if (letter == null) continue;
                    var m = letter.metrics;
                    var r = letter.glyphRect;
                    if (r.width > 0 && r.height > 0)
                    {
                        int page = letter.atlasIndex, pad = font.atlasPadding;
                        var atlas = font.atlasTextures[page];
                        if (!pages.TryGetValue(page, out var px)) pages[page] = px = atlas.GetPixels32();
                        int x0 = Mathf.RoundToInt(pen + m.horizontalBearingX) - pad, y0 = Mathf.RoundToInt(floor + m.horizontalBearingY - m.height) - pad;
                        for (int y = 0; y < r.height + pad * 2; y++)
                            for (int x = 0; x < r.width + pad * 2; x++)
                            {
                                int tx = x0 + x, ty = y0 + y, ax = r.x - pad + x, ay = r.y - pad + y;
                                if (tx < 0 || ty < 0 || tx >= w || ty >= h || ax < 0 || ay < 0 || ax >= atlas.width || ay >= atlas.height) continue;
                                field[ty * w + tx] = Mathf.Max(field[ty * w + tx], px[ay * atlas.width + ax].a / 255f);
                            }
                    }
                    pen += m.horizontalAdvance;
                }
            }
            return Keep("t:" + text, field, w, h);
        }

        /// <summary>Um dos ícones dos menus.</summary>
        public static Art Symbol(string icon)
        {
            if (Find("s:" + icon) is Art old) return old;
            const int size = 128;
            const float view = 27, soft = 1.6f;
            var field = new float[size * size];
            var parts = Icon.Shapes(icon);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2((x + 0.5f) / size * view - (view - 24) / 2, 24 - ((y + 0.5f) / size * view - (view - 24) / 2));
                    float at = -99;
                    foreach (var (mode, width, lines) in parts)
                    {
                        bool fill = mode == 'f' || mode == 'h';
                        float near = float.MaxValue;
                        int winding = 0;
                        foreach (var (points, closed) in lines)
                            for (int i = 0; i < points.Count; i++)
                            {
                                if (i + 1 == points.Count && !closed && !fill) break;
                                Vector2 a = points[i], b = points[(i + 1) % points.Count], ab = b - a;
                                near = Mathf.Min(near, (p - a - ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude))).sqrMagnitude);
                                if (a.y > p.y == b.y > p.y) continue;
                                if (p.x < a.x + (p.y - a.y) / (b.y - a.y) * ab.x) winding += b.y > a.y ? 1 : -1;
                            }
                        float d = Mathf.Sqrt(near);
                        float inside = fill ? winding != 0 ? d : -d : width / 2 - d;
                        at = mode == 'f' || mode == 's' ? Mathf.Max(at, inside) : Mathf.Min(at, -inside);
                    }
                    field[y * size + x] = 0.5f + at / (2 * soft);
                }
            return Keep("s:" + icon, field, size, size);
        }

        static readonly Dictionary<(Texture2D, Color, bool), Material> mats = new Dictionary<(Texture2D, Color, bool), Material>();

        /// <summary>Um letreiro deitado, com a face para cima e o topo para +z. A altura é a da textura toda.</summary>
        /// <param name="painted">Pintado no chão, em vez de numa placa.</param>
        public static GameObject Show(Art art, Transform parent, Vector3 centre, Quaternion turn, float height, Color color, bool painted)
        {
            var key = (art.texture, color, painted);
            if (!mats.TryGetValue(key, out var mat) || !mat)
            {
                mats[key] = mat = new Material(Mats.Matte);
                mat.SetTexture("_BaseMap", art.texture);
                mat.SetColor("_BaseColor", color);
                mat.SetFloat("_Cutout", 0.5f);
                if (painted)
                {
                    // Tem falhas, por isso não entra nas passagens de profundidade, como as faixas.
                    mat.SetShaderPassEnabled("DepthOnly", false);
                    mat.SetShaderPassEnabled("DepthNormals", false);
                }
            }
            float x = height * art.aspect / 2, z = height / 2;
            var mesh = new Mesh { name = "Letreiro" };
            var at = new[] { new Vector3(-x, 0, -z), new Vector3(-x, 0, z), new Vector3(x, 0, z), new Vector3(x, 0, -z) };
            mesh.vertices = at;
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            mesh.SetUVs(1, System.Array.ConvertAll(at, p => new Vector3(p.x, p.z, 0)));
            mesh.colors = new Color[4];
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            var go = Kit.Show("Letreiro", parent, mesh, mat);
            go.transform.localPosition = centre;
            go.transform.localRotation = turn;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}
