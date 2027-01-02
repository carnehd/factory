using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Factory
{
    /// <summary>
    /// A sombra macia à volta da base das peças, no tapete em que assentam. Com luz de um teto cheio de lâmpadas não há uma sombra para um lado:
    /// há menos luz junto à peça, igual a toda a volta e mais larga nas peças altas. O escuro dos cantos do URP só vê o que está no ecrã, e
    /// deixava manchas diferentes de cada ângulo. Aqui sai da forma da base. É uma malha só, com as peças que estão perto da câmara.
    /// </summary>
    public sealed class PieceShade
    {
        /// <summary>A base de uma forma: o contorno, e para onde a sombra abre em cada canto. Nas medidas da peça.</summary>
        internal sealed class Foot
        {
            public (Vector2 at, Vector2 way)[] ring;
            public float low, high;
        }

        const float Far = 16, Fade = 11, Lift = 0.003f, Edge = 0.372f, Raised = 0.1f;
        /// <summary>A parte escura que fica mesmo junto à peça.</summary>
        internal static float Strength = 0.7f;
        static readonly List<PartItem> all = new List<PartItem>();
        internal static void Add(PartItem p) => all.Add(p);

        readonly GameObject go;
        readonly Mesh mesh;
        Vector3[] at = new Vector3[2048], up = new Vector3[2048];
        Vector2[] uv = new Vector2[2048];
        int[] tris = new int[6144];
        /// <summary>Quantos pontos e quantos cantos de triângulos estão em uso nesta imagem.</summary>
        int points, corners;
        static Material skin;
        static float inked = -1;
        /// <summary>Sem placa gráfica, como nos ensaios sem janela, não há nada para desenhar.</summary>
        static readonly bool blind = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;
        internal bool On = true;
        /// <summary>Quantas peças têm sombra agora.</summary>
        internal int Count { get; private set; }

        public PieceShade(Transform world)
        {
            mesh = new Mesh { name = "Sombra das peças" };
            mesh.MarkDynamic();
            go = Kit.Show("Sombra das peças", world, mesh, Skin());
            var r = go.GetComponent<MeshRenderer>();
            (r.shadowCastingMode, r.receiveShadows) = (ShadowCastingMode.Off, false);
        }

        static Material Skin()
        {
            if (!skin)
            {
                skin = Mats.Copy("Ghost");
                skin.name = "Sombra das peças";
                skin.SetFloat("_Smoothness", 0);
                // Antes dos vidros: a sombra fica por baixo deles.
                skin.renderQueue = (int)RenderQueue.Transparent - 50;
            }
            if (inked == Strength) return skin;
            inked = Strength;
            const int n = 128;
            var t = new Texture2D(n, 1, TextureFormat.RGBA32, false, true) { name = "Sombra das peças", wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < n; i++)
            {
                float x = i / (n - 1f), open = 1 - x;
                // Quanto teto tapa uma parede a esta distância, e a acabar em nada na ponta.
                t.SetPixel(i, 0, new Color(1, 1, 1, Strength * (1 - x * 3 / Mathf.Sqrt(x * x * 9 + 2)) * open * open * (3 - 2 * open)));
            }
            t.Apply(false, true);
            skin.SetTexture("_BaseMap", t);
            skin.SetColor("_BaseColor", Color.black);
            return skin;
        }

        public void Tick()
        {
            var g = Game.I;
            Count = 0;
            points = corners = 0;
            var cam = g.rig.cam;
            bool show = On && !blind && !(g.workshop != null && g.workshop.IsOpen) && !(g.showroom != null && g.showroom.IsOpen);
            Vector3 eye = cam.transform.position, ahead = cam.transform.forward;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var p = all[i];
                if (!p.t) { all[i] = all[all.Count - 1]; all.RemoveAt(all.Count - 1); continue; }
                if (!show) continue;
                var pos = p.t.position;
                var gap = pos - eye;
                float far = gap.magnitude;
                if (far > Far || Vector3.Dot(gap, ahead) < -0.6f) continue;
                Draw(g, p, pos, 1 - Mathf.InverseLerp(Fade, Far, far), cam.cullingMask);
            }
            if (go.activeSelf != corners > 0) go.SetActive(corners > 0);
            if (corners == 0) return;
            Skin();
            mesh.Clear();
            mesh.indexFormat = points > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(at, 0, points);
            mesh.SetNormals(up, 0, points);
            mesh.SetUVs(0, uv, 0, points);
            mesh.SetTriangles(tris, 0, corners, 0);
        }

        void Draw(Game g, PartItem p, Vector3 pos, float strong, int mask)
        {
            if (!p.t.gameObject.activeInHierarchy || (mask & 1 << p.t.gameObject.layer) == 0) return;
            var foot = p.Shape.foot ??= Of(p.Shape);
            // Em que tapete assenta, e se está mesmo assente: um braço a levantá-la leva-lhe a sombra aos poucos.
            float under = pos.y - p.HalfHeight - BeltPath.Top;
            int level = Mathf.FloorToInt((under + 0.2f) / Factory.Lift.LevelHeight);
            if (level < 0) return;
            float rest = under - level * Factory.Lift.LevelHeight;
            var cell = FactoryGrid.On(level, new Vector2Int(Mathf.RoundToInt(pos.x), Mathf.RoundToInt(pos.z)));
            int deck = Mathf.Max(0, Mathf.RoundToInt(rest / FactoryGrid.DeckHeight));
            var on = g.grid[FactoryGrid.Up(cell, deck)];
            bool slope = false;
            if (g.grid.Raised > 0 && rest > 0.01f)
                for (int d = Mathf.FloorToInt(rest / FactoryGrid.DeckHeight); d >= 0 && !slope; d--)
                    if (g.grid[FactoryGrid.Up(cell, d)] is Belt { climb: not 0 } b) (slope, on) = (true, b);
            if (!slope)
            {
                float air = rest - deck * FactoryGrid.DeckHeight;
                if (air < -0.02f || air > Raised || deck > 0 && on == null && g.grid.Over(cell) == null) return;
                strong *= 1 - Mathf.Clamp01(air / Raised);
            }
            if (p.Shape.substance == Substance.Vidro) strong *= 0.45f;
            if (strong < 0.02f) return;

            var belt = on as Belt;
            bool straight = belt != null && (belt.climb != 0 || belt.From == belt.To);
            float wide = Mathf.Clamp(foot.high * PartItem.Scale * 0.55f, 0.05f, straight ? 0.3f : 0.1f);
            int along = belt == null ? 0 : belt.climb != 0 ? belt.ramp.dir : belt.To;
            // A sombra acaba na calha do tapete, menos para o lado em que ele continua.
            Vector3 mid = FactoryGrid.World(cell), side = straight ? Dir.World(along + 1) : Vector3.zero;
            float right = Edge, left = Edge;
            if (straight && belt.Wide > 1)
            {
                var c = FactoryGrid.Up(cell, deck);
                if (g.grid[c + Dir.Cell(along + 1)] is Belt { Wide: > 1 }) right++;
                if (g.grid[c + Dir.Cell(along + 3)] is Belt { Wide: > 1 }) left++;
            }
            var m = p.t.localToWorldMatrix;
            Vector3 x = m.GetColumn(0), y = m.GetColumn(1), z = m.GetColumn(2), n = y / PartItem.Scale;
            Vector3 from0 = pos + y * foot.low + n * Lift, ax = x * (wide / PartItem.Scale), az = z * (wide / PartItem.Scale);
            if (!slope) from0.y -= rest - deck * FactoryGrid.DeckHeight;
            int first = points, count = foot.ring.Length;
            if (points + count * 2 > at.Length)
            {
                System.Array.Resize(ref at, at.Length * 2);
                System.Array.Resize(ref up, at.Length);
                System.Array.Resize(ref uv, at.Length);
                System.Array.Resize(ref tris, at.Length * 3);
            }
            foreach (var (a, way) in foot.ring)
            {
                Vector3 inner = from0 + x * a.x + z * a.y, reach = ax * way.x + az * way.y;
                float t = 1;
                if (straight)
                {
                    float from = Vector3.Dot(inner - mid, side), step = Vector3.Dot(reach, side);
                    if (from + step > right) t = Mathf.Clamp01((right - from) / step);
                    else if (from + step < -left) t = Mathf.Clamp01((-left - from) / step);
                }
                (at[points], at[points + 1]) = (inner, inner + reach * t);
                up[points] = up[points + 1] = n;
                (uv[points], uv[points + 1]) = (new Vector2(1 - strong, 0.5f), new Vector2(1 - strong + strong * t, 0.5f));
                points += 2;
            }
            for (int i = 0; i < count; i++)
            {
                int a = first + i * 2, b = first + (i + 1) % count * 2;
                tris[corners++] = a; tris[corners++] = b; tris[corners++] = a + 1;
                tris[corners++] = b; tris[corners++] = b + 1; tris[corners++] = a + 1;
            }
            Count++;
        }

        /// <summary>O contorno da parte de baixo da peça, por fora, e as pontas da sombra: redondas nos cantos.</summary>
        static Foot Of(PartShape s)
        {
            var f = new Foot();
            var ring = new List<(Vector2 at, Vector2 way)>();
            var box = s.Mesh.bounds;
            (f.low, f.high) = (box.min.y, box.size.y);
            var l = new List<Vector2>();
            foreach (var v in s.Mesh.vertices) if (v.y < f.low + 0.12f) l.Add(new Vector2(v.x, v.z));
            l.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var h = new List<Vector2>();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = h.Count;
                foreach (var v in l)
                {
                    while (h.Count >= start + 2 && Cross(h[h.Count - 1] - h[h.Count - 2], v - h[h.Count - 1]) <= 1e-5f) h.RemoveAt(h.Count - 1);
                    if (h.Count == start || (h[h.Count - 1] - v).sqrMagnitude > 1e-4f) h.Add(v);
                }
                h.RemoveAt(h.Count - 1);
                l.Reverse();
            }
            for (int i = 0; i < h.Count && h.Count > 2; i++)
            {
                Vector2 a = Out(h[i] - h[(i + h.Count - 1) % h.Count]), b = Out(h[(i + 1) % h.Count] - h[i]);
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Angle(a, b) / 24));
                // Um bocadinho para dentro, para não ficar uma linha clara entre a peça e a sombra.
                var at = h[i] - (a + b).normalized * 0.02f;
                if (Vector2.Angle(a, b) < 20) ring.Add((at, (a + b).normalized));
                else for (int k = 0; k <= n; k++) ring.Add((at, ((Vector2)Vector3.Slerp(a, b, k / (float)n)).normalized));
            }
            f.ring = ring.ToArray();
            return f;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        /// <summary>Para fora de um lado do contorno, que dá a volta ao contrário dos ponteiros.</summary>
        static Vector2 Out(Vector2 d) => new Vector2(d.y, -d.x).normalized;
    }
}
