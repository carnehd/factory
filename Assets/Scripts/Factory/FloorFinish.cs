using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Factory
{
    /// <summary>Um tipo de chão: o material, o tamanho da textura e as zonas pintadas.</summary>
    public sealed class FloorFinish
    {
        public readonly string name, text, use;
        readonly string mat;
        /// <summary>Células que a textura cobre. Se turns, cada bloco leva-a virada de outra maneira.</summary>
        readonly int block;
        readonly bool turns;
        /// <summary>0 = sem pintura, 1 = faixas amarelas, 2 = zonas verdes e corredor cinza.</summary>
        readonly int painted;

        FloorFinish(string name, string mat, int block, bool turns, int painted, string text, string use)
        {
            (this.name, this.mat, this.block, this.turns, this.painted, this.text, this.use) = (name, mat, block, turns, painted, text, use);
        }

        public static readonly FloorFinish[] All =
        {
            new FloorFinish("Betão gasto", "FloorWorn", 8, true, 0, "Juntas cortadas e esbeiçadas, fissuras, óleo e marcas de pneus. Quase não brilha.", "O chão com que a fábrica começa."),
            new FloorFinish("Betão polido", "FloorPolished", 8, true, 0, "Liso, com a pedra do betão à vista. Reflete as máquinas e a luz do teto.", "Primeira melhoria: claro e limpo."),
            new FloorFinish("Resina cinza", "FloorResin", 4, true, 1, "Sem juntas e muito brilhante, com faixas amarelas a marcar o corredor e as máquinas.", "Montagem e trabalho de precisão."),
            new FloorFinish("Resina verde", "FloorResin", 4, true, 2, "Verde nas zonas de trabalho e cinza no corredor, com faixas brancas e amarelas.", "Separa pela cor as zonas da fábrica."),
            new FloorFinish("Blocos de madeira", "FloorWood", 4, false, 0, "Blocos ao alto, oleados, com os anéis da madeira à vista. As peças que caem não se estragam.", "Zona de madeira ou de peças pesadas."),
            new FloorFinish("Chapa de aço", "FloorSteel", 4, false, 0, "Chapas aparafusadas com relevo antiderrapante, gastas e brilhantes no topo.", "Níveis de cima, rampas e cais.")
        };

        static readonly Color Grey = new Color(0.60f, 0.62f, 0.635f), Green = new Color(0.36f, 0.49f, 0.39f), Yellow = new Color(0.95f, 0.71f, 0.10f), White = new Color(0.93f, 0.93f, 0.90f);

        public Material Material => Resources.Load<Material>("Mats/" + mat);
        public bool Mirrors => Material.GetFloat("_Mirror") > 0;

        static readonly Dictionary<string, Material> paints = new Dictionary<string, Material>();

        /// <summary>O mesmo material para as faixas. Não entra nas passagens de profundidade, porque tem falhas.</summary>
        Material Paint
        {
            get
            {
                if (paints.TryGetValue(mat, out var p) && p) return p;
                p = new Material(Material);
                p.SetShaderPassEnabled("DepthOnly", false);
                p.SetShaderPassEnabled("DepthNormals", false);
                return paints[mat] = p;
            }
        }

        /// <summary>O corredor fica a meio e atravessa a área toda.</summary>
        public static (float south, float north) Aisle(Rect area)
        {
            float half = Mathf.Min(1.5f, area.height * 0.2f);
            return (area.center.y - half - area.height * 0.06f, area.center.y + half - area.height * 0.06f);
        }

        /// <summary>Faz este chão numa área, com a face de cima em y = 0.</summary>
        public GameObject Lay(Rect area, Transform parent)
        {
            var go = new GameObject("Chão: " + name);
            go.transform.SetParent(parent, false);
            var m = new Builder(block, turns);
            var (s, n) = Aisle(area);
            if (painted == 2)
            {
                m.Fill(Rect.MinMaxRect(area.xMin, area.yMin, area.xMax, s), Green);
                m.Fill(Rect.MinMaxRect(area.xMin, s, area.xMax, n), Grey);
                m.Fill(Rect.MinMaxRect(area.xMin, n, area.xMax, area.yMax), Green);
            }
            else m.Fill(area, painted == 1 ? Grey : Color.white);
            m.Show("Base", go.transform, Material);
            if (painted == 0) return go;

            var l = new Builder(block, turns) { paint = true, y = 0.006f };
            const float w = 0.1f;
            foreach (var (z, up) in new[] { (s, -1f), (n, 1f) })
            {
                l.Fill(Band(area.xMin, area.xMax, z, w), Yellow);
                if (painted == 2) l.Fill(Band(area.xMin, area.xMax, z + up * 0.16f, w), White);
            }
            if (painted == 1)
            {
                // Um lugar marcado para cada máquina, ao fundo.
                float far = area.yMax - 0.5f, near = n + 0.55f;
                int bays = Mathf.Max(1, Mathf.FloorToInt(area.width / 6));
                float wide = area.width / bays;
                for (int i = 0; i < bays; i++)
                {
                    float x0 = area.xMin + wide * i + 0.5f, x1 = area.xMin + wide * (i + 1) - 0.5f;
                    l.Fill(Band(x0, x1, near, w * 0.8f), Yellow);
                    l.Fill(Band(x0, x1, far, w * 0.8f), Yellow);
                    foreach (float x in new[] { x0, x1 }) l.Fill(Rect.MinMaxRect(x - w * 0.4f, near + w * 0.4f, x + w * 0.4f, far - w * 0.4f), Yellow);
                }
            }
            l.Show("Faixas", go.transform, Paint);
            return go;
        }

        static Rect Band(float x0, float x1, float z, float w) => Rect.MinMaxRect(x0, z - w / 2, x1, z + w / 2);

        /// <summary>Junta retângulos numa malha, cortados pelos blocos da textura.</summary>
        sealed class Builder
        {
            readonly int block;
            readonly bool turns;
            public bool paint;
            public float y;
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Color> tint = new List<Color>();
            readonly List<int> tr = new List<int>();

            public Builder(int block, bool turns) { this.block = block; this.turns = turns; }

            public void Fill(Rect r, Color color)
            {
                Color c = color.linear;
                c.a = paint ? 0 : 1;
                for (int i = Mathf.FloorToInt(r.xMin / block); i * block < r.xMax - 1e-4f; i++)
                    for (int j = Mathf.FloorToInt(r.yMin / block); j * block < r.yMax - 1e-4f; j++)
                    {
                        int b = v.Count, turn = turns ? (int)(((uint)(i * 73856093) ^ (uint)(j * 19349663)) % 97 % 8) : 0;
                        for (int k = 0; k < 4; k++)
                        {
                            float x = Mathf.Clamp((k < 2 ? i : i + 1) * block, r.xMin, r.xMax), z = Mathf.Clamp((k is 1 or 2 ? j + 1 : j) * block, r.yMin, r.yMax);
                            v.Add(new Vector3(x, y, z));
                            n.Add(Vector3.up);
                            tint.Add(c);
                            uv.Add(Turned(new Vector2(x / block - i, z / block - j), turn));
                        }
                        tr.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
                    }
            }

            static Vector2 Turned(Vector2 p, int turn)
            {
                if ((turn & 1) != 0) p.x = 1 - p.x;
                if ((turn & 2) != 0) p.y = 1 - p.y;
                return (turn & 4) != 0 ? new Vector2(p.y, p.x) : p;
            }

            public void Show(string name, Transform parent, Material mat)
            {
                var m = new Mesh { name = name };
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetUVs(0, uv);
                m.SetColors(tint);
                m.SetTriangles(tr, 0);
                Kit.Show(name, parent, m, mat).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }
    }

    /// <summary>
    /// Câmara espelhada por baixo do chão, para os chãos polidos refletirem a fábrica. Só vê o que está acima do chão,
    /// porque ele não tem face de baixo: por isso não pode haver nada tapado por ele.
    /// </summary>
    public sealed class FloorMirror
    {
        static readonly int map = Shader.PropertyToID("_FloorMirrorMap"), size = Shader.PropertyToID("_FloorMirrorSize");
        readonly Camera main, cam;
        readonly float height;
        RenderTexture rt;

        public bool On { get; private set; }

        /// <param name="only">Camadas que só aparecem no reflexo, como as luzes do teto.</param>
        public FloorMirror(Camera main, float height, int only)
        {
            this.main = main;
            this.height = height;
            cam = new GameObject("Câmara espelhada").AddComponent<Camera>();
            cam.depth = main.depth - 10;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.clear;
            cam.cullingMask = main.cullingMask | only;
            cam.allowMSAA = false;
            var data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.requiresColorOption = CameraOverrideOption.Off;
            // Obrigavam a desenhar as sombras outra vez, e num reflexo desfocado mal se notam.
            data.renderShadows = false;
            Set(false);
        }

        public void Set(bool on)
        {
            On = on;
            cam.enabled = on;
            if (on) Follow();
            else Shader.SetGlobalVector(size, Vector4.zero);
        }

        /// <summary>Põe-se do outro lado do chão. Chama-se depois de a câmara principal se mexer.</summary>
        public void Follow()
        {
            if (!On) return;
            int w = Mathf.Max(64, Screen.width / 2), h = Mathf.Max(64, Screen.height / 2);
            if (!rt || rt.width != w || rt.height != h)
            {
                cam.targetTexture = null;
                if (rt) rt.Release();
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf) { name = "Reflexo do chão", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
                rt.Create();
                cam.targetTexture = rt;
            }
            Shader.SetGlobalTexture(map, rt);
            Shader.SetGlobalVector(size, new Vector4(1f / w, 1f / h, 1, 0));
            Vector3 p = main.transform.position, f = main.transform.forward, u = main.transform.up;
            p.y = 2 * height - p.y;
            f.y = -f.y;
            // O de cima fica virado para baixo, para a imagem não sair trocada de lado.
            u = -new Vector3(u.x, -u.y, u.z);
            cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(f, u));
            cam.fieldOfView = main.fieldOfView;
            cam.aspect = main.aspect;
            cam.nearClipPlane = main.nearClipPlane;
            cam.farClipPlane = main.farClipPlane;
        }
    }
}
