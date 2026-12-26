using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Cores feitas por mistura. Uma cor é um só número, como até aqui: de 0 a 5 são as antigas, que ficam com o número
    /// que tinham, e de 100 para cima são misturas. O número diz as partes, por isso guarda-se e lê-se sem mais nada.
    /// </summary>
    public static class Paints
    {
        /// <summary>Cores base: as únicas que se compram. A ordem é a das partes de uma mistura.</summary>
        public const int Red = 0, Yellow = 1, Blue = 2, White = 3, Black = 4, Bases = 5;
        /// <summary>Partes de cada cor numa mistura, e quantas cores leva.</summary>
        public const int MaxParts = 4, MaxColours = 3;
        public static readonly string[] BaseNames = { "Vermelho", "Amarelo", "Azul", "Branco", "Preto" };
        /// <summary>Número de cada cor base e do verde, na lista antiga.</summary>
        static readonly int[] baseIds = { 0, 2, 1, 4, 5 };
        const int OldGreen = 3, First = 100;

        /// <summary>Uma combinação com nome: as partes e a cor que dá.</summary>
        public sealed class Recipe
        {
            public readonly string name;
            public readonly int[] parts;
            public readonly int id;
            internal readonly Color look;

            internal Recipe(string name, int hex, params int[] parts)
            {
                (this.name, this.parts) = (name, parts);
                look = Hex(hex);
                id = Id(parts);
            }
        }

        static readonly List<int[]> mixes = new List<int[]>();
        static readonly Dictionary<int, int> codes = new Dictionary<int, int>();
        static readonly Dictionary<int, Color> colours = new Dictionary<int, Color>();
        /// <summary>As combinações do menu de ajuda.</summary>
        public static readonly IReadOnlyList<Recipe> Known;
        /// <summary>Acertos: a mistura calculada passa por estas cores, e as que ficam perto seguem-nas.</summary>
        static readonly List<(float[] share, Vector3 off)> anchors = new List<(float[], Vector3)>();
        static readonly Vector3[] pigment = new Vector3[Bases];
        /// <summary>Força de cada tinta na mistura. O preto suja muito, por isso conta menos.</summary>
        static readonly float[] strength = { 1, 1, 1, 2.2f, 0.32f };

        static Paints()
        {
            // A ordem desta lista não pode mudar: dá o número com que as misturas ficam guardadas.
            for (int i = 0; i < Bases; i++)
                for (int j = i + 1; j < Bases; j++)
                    for (int a = 1; a <= 4; a++)
                        for (int b = 1; b <= 4; b++) Enlist(i, a, j, b, 0, 0);
            for (int i = 0; i < Bases; i++)
                for (int j = i + 1; j < Bases; j++)
                    for (int k = j + 1; k < Bases; k++)
                        for (int a = 1; a <= 4; a++)
                            for (int b = 1; b <= 4; b++)
                                for (int c = 1; c <= 4; c++) Enlist(i, a, j, b, k, c);

            for (int i = 0; i < Bases; i++)
            {
                Color c = FaceTag.PaintColors[baseIds[i]].linear;
                pigment[i] = new Vector3(c.r, c.g, c.b);
                var alone = new float[Bases];
                alone[i] = 1;
                anchors.Add((alone, Vector3.zero));
            }
            var known = new List<Recipe>
            {
                new Recipe("Laranja", 0xDE7427, 1, 1, 0, 0, 0), new Recipe("Verde", 0x4C9A52, 0, 1, 1, 0, 0),
                new Recipe("Roxo", 0x74408F, 1, 0, 1, 0, 0), new Recipe("Rosa", 0xE58F96, 1, 0, 0, 2, 0),
                new Recipe("Azul-claro", 0x86B4DD, 0, 0, 1, 2, 0), new Recipe("Cinzento", 0x85878A, 0, 0, 0, 1, 1),
                new Recipe("Castanho", 0x76482A, 2, 2, 0, 0, 1), new Recipe("Verde-escuro", 0x2C5A38, 0, 2, 2, 0, 1),
                new Recipe("Verde-lima", 0xA5C038, 0, 3, 1, 0, 0), new Recipe("Turquesa", 0x2A8F95, 0, 1, 3, 0, 0),
                new Recipe("Creme", 0xF1DFAA, 0, 1, 0, 4, 0), new Recipe("Bordô", 0x742229, 3, 0, 0, 0, 1),
                new Recipe("Azul-marinho", 0x213E68, 0, 0, 3, 0, 1), new Recipe("Cinzento-claro", 0xBDBCB9, 0, 0, 0, 3, 1)
            };
            Known = known;
            foreach (var r in known) Anchor(r.parts, r.look);
            // Sem nome: só para a mistura não sair suja entre as outras.
            foreach (var (hex, parts) in new[]
            {
                (0xB48FC8, new[] { 1, 0, 1, 2, 0 }), (0x5E4A3C, new[] { 1, 1, 1, 0, 0 }), (0xF0B587, new[] { 1, 1, 0, 2, 0 }), (0xA2CF9F, new[] { 0, 1, 1, 2, 0 }),
                (0x63602C, new[] { 0, 1, 0, 0, 1 }), (0x7AB03F, new[] { 0, 2, 1, 0, 0 }), (0x3F2A4E, new[] { 1, 0, 1, 0, 1 }), (0x9A6468, new[] { 1, 0, 0, 1, 1 }), (0x5E7590, new[] { 0, 0, 1, 1, 1 })
            }) Anchor(parts, Hex(hex));
        }

        static void Enlist(int i, int a, int j, int b, int k, int c)
        {
            if (Common(Common(a, b), c) > 1) return;
            var p = new int[Bases];
            p[i] = a;
            p[j] = b;
            if (c > 0) p[k] = c;
            codes[Code(p)] = First + mixes.Count;
            mixes.Add(p);
        }

        static void Anchor(int[] parts, Color look)
        {
            var share = Shares(parts);
            Vector3 k = Ink(share);
            anchors.Add((share, new Vector3(look.r, look.g, look.b) - k));
        }

        static Color Hex(int h) => new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f);
        static int Common(int a, int b) => b == 0 ? a : Common(b, a % b);

        static int Code(int[] p)
        {
            int c = 0;
            foreach (int n in p) c = c * (MaxParts + 1) + n;
            return c;
        }

        static float[] Shares(int[] p)
        {
            float sum = 0;
            foreach (int n in p) sum += n;
            return System.Array.ConvertAll(p, n => n / sum);
        }

        // ---------- Partes e números ----------

        /// <summary>As mesmas proporções com os números mais pequenos: 2+2 é o mesmo que 1+1.</summary>
        public static int[] Reduce(int[] parts)
        {
            int d = 0;
            foreach (int n in parts) d = Common(d, n);
            return d < 2 ? (int[])parts.Clone() : System.Array.ConvertAll(parts, n => n / d);
        }

        /// <summary>Número da cor feita com estas partes (vermelho, amarelo, azul, branco, preto), ou -1 se não se pode fazer.</summary>
        public static int Id(params int[] parts)
        {
            if (parts == null || parts.Length != Bases) return -1;
            int used = 0, only = 0;
            for (int i = 0; i < Bases; i++)
            {
                if (parts[i] < 0) return -1;
                if (parts[i] > 0) { used++; only = i; }
            }
            if (used == 0 || used > MaxColours) return -1;
            if (used == 1) return baseIds[only];
            var p = Reduce(parts);
            foreach (int n in p) if (n > MaxParts) return -1;
            // O verde já era uma cor antes de haver misturas: fica com o número dele.
            if (p[Yellow] == 1 && p[Blue] == 1 && used == 2) return OldGreen;
            return codes[Code(p)];
        }

        public static bool Exists(int id) => id >= 0 && id < FaceTag.PaintColors.Length || id >= First && id < First + mixes.Count;
        /// <summary>Quantas cores há ao todo. A lista antiga fica com buracos entre o 5 e o 100.</summary>
        public static int Count => FaceTag.PaintColors.Length + mixes.Count - 1;
        /// <summary>Todas as cores possíveis.</summary>
        public static IEnumerable<int> All()
        {
            for (int i = 0; i < FaceTag.PaintColors.Length; i++) yield return i;
            for (int i = 0; i < mixes.Count; i++) if (Id(mixes[i]) != OldGreen) yield return First + i;
        }

        /// <summary>As cores com que estas peças estão pintadas.</summary>
        internal static IEnumerable<int> On(params PartShape[] parts)
        {
            var all = new SortedSet<int>();
            foreach (var s in parts) foreach (int key in s.SubmeshTags) if (key % 1000 - FaceTag.FirstPaint is int c && Exists(c)) all.Add(c);
            return all;
        }

        /// <summary>Partes de uma cor, pela ordem das cores base.</summary>
        public static int[] Parts(int id)
        {
            if (id >= First && id < First + mixes.Count) return (int[])mixes[id - First].Clone();
            var p = new int[Bases];
            if (id == OldGreen) p[Yellow] = p[Blue] = 1;
            else p[Mathf.Max(0, System.Array.IndexOf(baseIds, id))] = 1;
            return p;
        }

        /// <summary>É uma cor base, que não precisa de misturadora?</summary>
        public static bool IsBase(int id) => System.Array.IndexOf(baseIds, id) >= 0;
        public static int BaseId(int b) => baseIds[b];

        // ---------- Nome e aspeto ----------

        public static Color Of(int id)
        {
            if (id >= 0 && id < FaceTag.PaintColors.Length) return FaceTag.PaintColors[id];
            if (!Exists(id)) return Color.magenta;
            if (!colours.TryGetValue(id, out var c)) colours[id] = c = Blend(Shares(mixes[id - First]));
            return c;
        }

        /// <summary>Cor de uma mistura com estas quantidades, que podem ser quaisquer.</summary>
        public static Color Blend(float[] amounts)
        {
            float sum = 0;
            foreach (float a in amounts) sum += a;
            if (sum <= 0) return Color.clear;
            var share = System.Array.ConvertAll(amounts, a => a / sum);
            Vector3 c = Ink(share), off = Vector3.zero;
            float all = 0.4f;
            foreach (var (at, o) in anchors)
            {
                float d = 0;
                for (int i = 0; i < Bases; i++) d += (at[i] - share[i]) * (at[i] - share[i]);
                if (d < 1e-8f) { off = o; all = 1; break; }
                float w = 1 / (d * d);
                off += o * w;
                all += w;
            }
            c += off / all;
            return new Color(Mathf.Clamp01(c.x), Mathf.Clamp01(c.y), Mathf.Clamp01(c.z));
        }

        /// <summary>
        /// Mistura como a tinta a sério (Kubelka-Munk): soma o que cada uma absorve e espalha, em vez de fazer a média, que
        /// de amarelo com azul dava cinzento.
        /// </summary>
        static Vector3 Ink(float[] share)
        {
            Vector3 c = default;
            for (int k = 0; k < 3; k++)
            {
                float sum = 0, all = 0;
                for (int i = 0; i < Bases; i++)
                {
                    float r = Mathf.Clamp(pigment[i][k], 0.012f, 0.98f), w = share[i] * strength[i];
                    sum += w * (1 - r) * (1 - r) / (2 * r);
                    all += w;
                }
                sum /= all;
                c[k] = Mathf.LinearToGammaSpace(1 + sum - Mathf.Sqrt(sum * sum + 2 * sum));
            }
            return c;
        }

        /// <summary>Nome da cor. Uma mistura sem nome fica com o da mais parecida: "Tom de laranja".</summary>
        public static string Name(int id)
        {
            if (id >= 0 && id < FaceTag.PaintNames.Length) return FaceTag.PaintNames[id];
            foreach (var r in Known) if (r.id == id) return r.name;
            if (!Exists(id)) return "Sem cor";
            Color.RGBToHSV(Of(id), out float h, out float s, out float v);
            string best = null;
            float near = 99;
            void Try(string name, Color c)
            {
                Color.RGBToHSV(c, out float h2, out float s2, out float v2);
                // Uma cor viva não se chama cinzento, nem um cinzento se chama verde.
                if (s > 0.2f && s2 < 0.15f || s < 0.1f && s2 > 0.2f) return;
                // O tom só conta quando as duas cores são vivas.
                float turn = Mathf.Abs(Mathf.DeltaAngle(h * 360, h2 * 360)) / 180 * Mathf.Min(s, s2), d = turn * turn * 9 + (s - s2) * (s - s2) + (v - v2) * (v - v2);
                if (d < near) (near, best) = (d, name);
            }
            foreach (var r in Known) Try(r.name, r.look);
            for (int i = 0; i < FaceTag.PaintNames.Length; i++) Try(FaceTag.PaintNames[i], FaceTag.PaintColors[i]);
            return "Tom de " + best.ToLower();
        }

        /// <summary>"2 vermelho + 1 preto".</summary>
        public static string Text(int[] parts)
        {
            var l = new List<string>();
            for (int i = 0; i < Bases; i++) if (parts[i] > 0) l.Add(parts[i] + " " + BaseNames[i].ToLower());
            return l.Count == 0 ? "Nada" : string.Join(" + ", l);
        }
    }

    /// <summary>Receitas que o jogador guardou com nome. Vão num ficheiro só delas.</summary>
    public sealed class PaintBook
    {
        [System.Serializable]
        public sealed class Entry { public string name; public int color; }
        [System.Serializable]
        sealed class File1 { public int version = 1; public List<Entry> recipes = new List<Entry>(); }

        public const int Most = 24;
        readonly string path;
        File1 data = new File1();
        public IReadOnlyList<Entry> Recipes => data.recipes;

        /// <param name="path">Null para não guardar nada em disco.</param>
        public PaintBook(string path)
        {
            this.path = path;
            if (path == null || !File.Exists(path)) return;
            try
            {
                data = JsonUtility.FromJson<File1>(File.ReadAllText(path)) ?? new File1();
                data.recipes.RemoveAll(e => e == null || !Paints.Exists(e.color));
            }
            catch (System.Exception e)
            {
                // Um ficheiro estragado não se perde: fica ao lado, e começa-se um novo.
                Debug.LogWarning("Receitas de tinta: " + e.Message);
                data = new File1();
                File.Copy(path, path + ".estragado", true);
            }
        }

        /// <summary>As receitas que vieram no ficheiro da fábrica.</summary>
        internal void Restore(List<Entry> saved)
        {
            data.recipes.Clear();
            foreach (var e in saved ?? new List<Entry>()) if (e != null && !string.IsNullOrWhiteSpace(e.name) && Paints.Exists(e.color) && data.recipes.Count < Most) data.recipes.Add(e);
        }

        /// <summary>Guarda uma receita. Com um nome que já há, troca-a. Devolve falso se não couber ou não tiver nome.</summary>
        public bool Keep(string name, int color)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0 || !Paints.Exists(color)) return false;
            var e = data.recipes.Find(r => string.Equals(r.name, name, System.StringComparison.CurrentCultureIgnoreCase));
            if (e == null)
            {
                if (data.recipes.Count >= Most) return false;
                data.recipes.Add(e = new Entry());
            }
            (e.name, e.color) = (name, color);
            Save();
            return true;
        }

        public void Drop(Entry e)
        {
            if (data.recipes.Remove(e)) Save();
        }

        void Save()
        {
            if (path == null) return;
            // Escreve ao lado e só depois troca, para uma falha a meio não deixar o ficheiro cortado.
            File.WriteAllText(path + ".novo", JsonUtility.ToJson(data, true));
            if (File.Exists(path)) File.Replace(path + ".novo", path, null); else File.Move(path + ".novo", path);
        }
    }
}
