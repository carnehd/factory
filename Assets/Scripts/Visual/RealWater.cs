using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Factory
{
    /// <summary>
    /// Malhas de água para o shader Factory/Water, sem partículas: o jato, salpicos em leque, névoa, água parada e o charco
    /// leitoso da broca. Cada malha leva na cor do vértice o que é e um atraso próprio, e no uv a distância à origem; o
    /// movimento é todo feito na placa gráfica. Todas usam o mesmo material.
    /// </summary>
    public static class RealWater
    {
        static Material mat;
        public static Material Mat => mat ? mat : mat = Mats.Sample("RealWater");
        const float Jet = 0, Fan = 0.25f, Mist = 0.5f, Still = 0.75f;

        static Mesh Done(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color> c, List<int> t)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetColors(c);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        static void Grid(List<int> t, int start, int rows, int cols)
        {
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < cols; j++)
                {
                    int a = start + i * (cols + 1) + j, b = a + cols + 1;
                    t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
        }

        /// <summary>Jato de len metros, a descer de 0 por -Y, do raio r0 ao r1.</summary>
        public static Mesh Stream(float len, float r0, float r1, float phase, float strength = 1, int sides = 8, int rings = 24)
        {
            var (v, n, uv, c, t) = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<Color>(), new List<int>());
            for (int i = 0; i <= rings; i++)
            {
                float s = i / (float)rings, d = s * len, r = Mathf.Lerp(r0, r1, s * s);
                for (int j = 0; j <= sides; j++)
                {
                    float a = j / (float)sides * Mathf.PI * 2;
                    var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    v.Add(o * r + Vector3.down * d);
                    n.Add(o);
                    uv.Add(new Vector2(j / (float)sides, d));
                    c.Add(new Color(Jet, phase, 0, strength));
                }
            }
            Grid(t, 0, rings, sides);
            return Done("Jato", v, n, uv, c, t);
        }

        /// <summary>
        /// Salpico em leque à volta de Y: sai do raio r0 e vai até r0 + len, subindo rise e voltando a descer (como uma
        /// coroa), ou, com down, a abrir para baixo como um cone.
        /// </summary>
        public static Mesh Splash(float len, float rise, float r0, float phase, bool down = false, int around = 28, int steps = 6)
        {
            var (v, n, uv, c, t) = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<Color>(), new List<int>());
            for (int i = 0; i <= steps; i++)
            {
                float s = i / (float)steps, d = s * len;
                float r = down ? r0 + d * 0.45f : r0 + d, y = down ? -d : rise * Mathf.Sin(s * Mathf.PI * 0.85f);
                for (int j = 0; j <= around; j++)
                {
                    float a = j / (float)around * Mathf.PI * 2;
                    var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    v.Add(o * r + Vector3.up * y);
                    n.Add(down ? o : Vector3.Lerp(Vector3.up, o, 0.5f).normalized);
                    uv.Add(new Vector2(j / (float)around, d));
                    c.Add(new Color(Fan, phase, len, 1));
                }
            }
            Grid(t, 0, steps, around);
            return Done("Salpico", v, n, uv, c, t);
        }

        /// <summary>Névoa: três planos de pé cruzados, de w de largo e h de alto, a partir de y = 0 (para baixo com down).</summary>
        public static Mesh Haze(float w, float h, float phase, bool down = false)
        {
            var (v, n, uv, c, t) = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<Color>(), new List<int>());
            for (int k = 0; k < 3; k++)
            {
                float a = k * Mathf.PI / 3;
                var x = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                int start = v.Count;
                for (int i = 0; i <= 1; i++)
                    for (int j = 0; j <= 1; j++)
                    {
                        v.Add(x * (j - 0.5f) * w + Vector3.up * (down ? -i : i) * h);
                        n.Add(Vector3.Cross(x, Vector3.up));
                        uv.Add(new Vector2(j, i));
                        c.Add(new Color(Mist, phase + k * 0.21f, 0, 1));
                    }
                Grid(t, start, 1, 1);
            }
            return Done("Névoa", v, n, uv, c, t);
        }

        /// <summary>Água parada, deitada, de w por d, virada para cima. milk 1 é a água esbranquiçada da broca.</summary>
        public static Mesh Pool(float w, float d, float milk, float phase, float strength = 1)
        {
            var (v, n, uv, c, t) = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<Color>(), new List<int>());
            for (int i = 0; i <= 1; i++)
                for (int j = 0; j <= 1; j++)
                {
                    v.Add(new Vector3((j - 0.5f) * w, 0, (i - 0.5f) * d));
                    n.Add(Vector3.up);
                    uv.Add(new Vector2(j, 0));
                    c.Add(new Color(Still, phase, milk, strength));
                }
            Grid(t, 0, 1, 1);
            return Done("Água", v, n, uv, c, t);
        }

        /// <summary>Charco redondo de raio r, com a borda a desvanecer.</summary>
        public static Mesh Puddle(float r, float milk, float phase, int sides = 32)
        {
            var (v, n, uv, c, t) = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<Color>(), new List<int>());
            v.Add(Vector3.zero); n.Add(Vector3.up); uv.Add(Vector2.zero); c.Add(new Color(Still, phase, milk, 1));
            for (int ring = 1; ring <= 2; ring++)
                for (int j = 0; j < sides; j++)
                {
                    float a = j / (float)sides * Mathf.PI * 2, rr = r * (ring == 1 ? 0.75f : 1) * (1 + 0.08f * Mathf.Sin(a * 3 + phase * 9));
                    v.Add(new Vector3(Mathf.Cos(a) * rr, 0, Mathf.Sin(a) * rr));
                    n.Add(Vector3.up);
                    uv.Add(Vector2.zero);
                    c.Add(new Color(Still, phase, milk, ring == 1 ? 1 : 0));
                }
            for (int j = 0; j < sides; j++)
            {
                int a = 1 + j, b = 1 + (j + 1) % sides, a2 = a + sides, b2 = b + sides;
                t.AddRange(new[] { 0, b, a, a, b, b2, a, b2, a2 });
            }
            return Done("Charco", v, n, uv, c, t);
        }

        /// <summary>Parede molhada, de pé, de w de largo e h de alto, virada para normal: fios de água a escorrer.</summary>
        public static Mesh Wet(float w, float h, Vector3 normal, float phase)
        {
            var (v, n, uv, c, t) = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<Color>(), new List<int>());
            var x = Vector3.Cross(Vector3.up, normal).normalized;
            for (int i = 0; i <= 1; i++)
                for (int j = 0; j <= 1; j++)
                {
                    v.Add(x * (j - 0.5f) * w + Vector3.up * i * h);
                    n.Add(normal);
                    uv.Add(Vector2.zero);
                    c.Add(new Color(Still, phase, 0, 1));
                }
            Grid(t, 0, 1, 1);
            return Done("Parede molhada", v, n, uv, c, t);
        }
    }

    /// <summary>
    /// Um conjunto de bocados de água que ligam e desligam juntos. Ligar e desligar só muda dois números do bloco de cada
    /// bocado; o resto é na placa gráfica. Ao longe o LODGroup deixa de os desenhar.
    /// </summary>
    public sealed class WaterSet
    {
        public readonly Transform t;
        readonly List<Renderer> parts = new List<Renderer>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        float onAt = -100, offAt = -200;
        public bool On { get; private set; }

        public WaterSet(string name, Transform parent)
        {
            t = new GameObject(name).transform;
            t.SetParent(parent, false);
        }

        public Transform Add(Mesh m, Vector3 at, Quaternion q)
        {
            var go = new GameObject(m.name);
            go.transform.SetParent(t, false);
            go.transform.SetLocalPositionAndRotation(at, q);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = RealWater.Mat;
            (r.shadowCastingMode, r.receiveShadows, r.lightProbeUsage, r.reflectionProbeUsage) = (ShadowCastingMode.Off, false, LightProbeUsage.Off, ReflectionProbeUsage.BlendProbes);
            parts.Add(r);
            return go.transform;
        }

        /// <summary>Acaba de montar: deixa de se desenhar quando ocupa menos do que cull da altura do ecrã.</summary>
        public void Finish(float cull = 0.015f, bool on = false)
        {
            var g = t.gameObject.AddComponent<LODGroup>();
            g.SetLODs(new[] { new LOD(cull, parts.ToArray()) });
            g.RecalculateBounds();
            On = !on;
            Set(on, true);
        }

        public void Set(bool on, bool now = false)
        {
            if (on == On) return;
            On = on;
            float time = Time.timeSinceLevelLoad;
            if (on) onAt = now ? time - 10 : time;
            else offAt = now ? time - 10 : time;
            if (on && offAt > onAt) offAt = onAt - 1;
            block.SetFloat("_OnAt", onAt);
            block.SetFloat("_OffAt", offAt);
            foreach (var r in parts) r.SetPropertyBlock(block);
            if (on) t.gameObject.SetActive(true);
        }

        /// <summary>Depois de apagar de todo, deixa de existir para a placa gráfica.</summary>
        public void Settle()
        {
            if (!On && t.gameObject.activeSelf && Time.timeSinceLevelLoad - offAt > 1.2f) t.gameObject.SetActive(false);
        }
    }
}
