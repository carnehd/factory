using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Factory
{
    /// <summary>
    /// Muitas máquinas ao mesmo tempo: as iguais desenham-se de uma vez, ao longe têm versões mais simples, o que não se vê não
    /// se mexe, e as sombras encurtam-se quando o computador não chega aos 60. Por agora só liga no mapa da linha (-linha).
    /// </summary>
    public static class Crowd
    {
        /// <summary>As máquinas são feitas com as versões do meio e o bloco. Decide-se antes de montar a fábrica.</summary>
        public static bool Ready;
        public static bool Batch { get; private set; }
        public static bool Levels { get; private set; }
        public static bool Still { get; private set; }
        public static bool Auto { get; private set; }

        /// <summary>Até onde se vê cada versão, em metros. A troca começa um pouco antes e faz-se aos poucos.</summary>
        internal const float Near = RealBelt.Detail, Middle = 45, Block = 100;
        const float FadeFrom = 0.88f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Off()
        {
            // O asset vem ligado só para a versão compilada levar o que é preciso.
            (Ready, Batch, Levels, Still, Auto) = (false, false, false, false, false);
            Together(false);
        }

        static UniversalRenderPipelineAsset Pipe => GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

        static void Together(bool on)
        {
            var mode = on ? GPUResidentDrawerMode.InstancedDrawing : GPUResidentDrawerMode.Disabled;
            if (Pipe is UniversalRenderPipelineAsset p && p.gpuResidentDrawerMode != mode) p.gpuResidentDrawerMode = mode;
        }

        /// <summary>Uma malha que muda a cada imagem desenha-se à parte: no meio das outras, obrigava a refazer a lista delas todas.</summary>
        internal static void Alone(Renderer r)
        {
            if (!Ready) return;
            // Quem tem valores só seus fica de fora do desenho de uma vez: basta um que não se use.
            own ??= new MaterialPropertyBlock();
            own.SetFloat("_Alone", 1);
            r.SetPropertyBlock(own);
        }
        static MaterialPropertyBlock own;

        public static void Set(bool batch, bool levels, bool still, bool auto)
        {
            bool far = levels != Levels;
            (Batch, Levels, Still, Auto) = (batch, levels, still, auto);
            Together(batch);
            if (far)
            {
                Sweep();
                foreach (var s in all) s.Apply();
            }
            if (!auto) { share = want = 1; Shade(); }
        }

        static int sweepAt = 4000;
        /// <summary>Esquece o que já foi apagado, para um jogo comprido não ir enchendo a memória.</summary>
        static void Sweep()
        {
            all.RemoveAll(s => !s.g);
            foreach (var g in new List<LODGroup>(known.Keys)) if (!g) known.Remove(g);
            sweepAt = all.Count * 2 + 4000;
        }

        // ---------- Versões de longe ----------

        /// <summary>O que muda numa coisa que se desenha das duas maneiras: a de sempre e a leve.</summary>
        internal sealed class Form
        {
            public MeshRenderer r;
            public Mesh mesh, light;
            public Material[] mats, plain;
            public ShadowCastingMode shadow, less;

            public Form(MeshRenderer r, Mesh light = null, Material[] plain = null, ShadowCastingMode? less = null)
            {
                this.r = r;
                (mesh, mats, shadow) = (r.GetComponent<MeshFilter>().sharedMesh, r.sharedMaterials, r.shadowCastingMode);
                (this.light, this.plain, this.less) = (light ? light : mesh, plain ?? mats, less ?? shadow);
            }
            public void Apply()
            {
                r.GetComponent<MeshFilter>().sharedMesh = Levels ? light : mesh;
                r.sharedMaterials = Levels ? plain : mats;
                r.shadowCastingMode = Levels ? less : shadow;
            }
        }

        sealed class Swap
        {
            public LODGroup g;
            /// <summary>Como sempre se desenhou: de perto e ao longe.</summary>
            public Renderer[] near, far;
            /// <summary>Com as versões de longe: até onde se vê cada uma, em metros (0 = até ao fim), e o que ela mostra.</summary>
            public List<(float until, Renderer[] what)> steps;
            public Form[] forms;
            /// <summary>Faz parte de uma máquina, que mais longe passa a ser um bloco só.</summary>
            public bool ends;

            public void Apply()
            {
                foreach (var f in forms) if (f.r) f.Apply();
                var use = Levels ? steps : near == null ? null : new List<(float, Renderer[])> { (Near, near), (0, far) };
                var on = new HashSet<Renderer>();
                if (use != null) foreach (var (_, what) in use) foreach (var r in what) on.Add(r);
                foreach (var r in near ?? Array.Empty<Renderer>()) if (r) r.enabled = on.Contains(r);
                foreach (var r in far ?? Array.Empty<Renderer>()) if (r) r.enabled = on.Contains(r);
                foreach (var (_, what) in steps) foreach (var r in what) if (r) r.enabled = on.Contains(r);
                if (use == null) return;
                if (Levels && ends) { use = new List<(float, Renderer[])>(use); use[use.Count - 1] = (Block, use[use.Count - 1].Item2); }
                Lods(use);
            }

            void Lods(List<(float until, Renderer[] what)> l)
            {
                g.fadeMode = Levels ? LODFadeMode.CrossFade : LODFadeMode.None;
                g.animateCrossFading = false;
                var some = new LOD[l.Count];
                for (int i = 0; i < l.Count; i++) some[i] = new LOD(0.9f * (l.Count - i) / l.Count, l[i].what);
                g.SetLODs(some);
                g.RecalculateBounds();
                float Size(float d) => g.size * QualitySettings.lodBias / (2 * d * Mathf.Tan(17 * Mathf.Deg2Rad));
                float before = 1;
                for (int i = 0; i < l.Count; i++)
                {
                    float h = l[i].until <= 0 ? 0 : Mathf.Min(Size(l[i].until), before * 0.98f);
                    float wide = h <= 0 ? 0 : Mathf.Clamp01((Mathf.Min(Size(l[i].until * FadeFrom), before) - h) / (before - h));
                    some[i] = new LOD(h, l[i].what) { fadeTransitionWidth = wide };
                    before = h;
                }
                g.SetLODs(some);
            }
        }
        static readonly List<Swap> all = new List<Swap>();
        static readonly Dictionary<LODGroup, Swap> known = new Dictionary<LODGroup, Swap>();

        /// <summary>Uma coisa que só tem duas versões.</summary>
        internal static void Register(LODGroup g, Renderer[] near, Renderer[] far) => Register(g, near, far, new List<(float, Renderer[])> { (Near, near), (0, far) });

        internal static void Register(LODGroup g, Renderer[] near, Renderer[] far, List<(float, Renderer[])> steps, params Form[] forms)
        {
            if (!known.TryGetValue(g, out var s))
            {
                if (all.Count >= sweepAt) Sweep();
                all.Add(known[g] = s = new Swap { g = g });
            }
            (s.near, s.far, s.steps, s.forms) = (near, far, steps, forms);
            s.Apply();
        }

        /// <summary>O material das sombras: não se vê, e com um só desenham-se todas de uma vez.</summary>
        internal static Material Dark => Mats.Sample("RealSteel");
        /// <summary>O material de tudo o que tem uma cor por parte.</summary>
        internal static Material Paint { get { Palette(); return paint; } }
        /// <summary>Onde estão na paleta as cores destes materiais.</summary>
        internal static Vector2[] Inks(Material[] mats) => Array.ConvertAll(mats, m => new Vector2((Ink(m) + 0.5f) / Colours, 0.5f));

        /// <summary>
        /// Um tapete curto, como os que ligam as máquinas: de perto com tudo, a meio sem o pormenor, e ao longe um bloco. Nas três
        /// distâncias a sombra é uma só peça.
        /// </summary>
        internal static void Belt(Transform t, List<Renderer> near, List<Renderer> far)
        {
            var some = new HashSet<Renderer>(near);
            some.UnionWith(far);
            var always = new List<MeshRenderer>();
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>()) if (!some.Contains(r)) always.Add(r);
            var forms = new List<Form>();
            void Less(Renderer r) { if (r.shadowCastingMode == ShadowCastingMode.On) forms.Add(new Form((MeshRenderer)r, less: ShadowCastingMode.Off)); }
            foreach (var r in always) Less(r);
            foreach (var r in far) Less(r);

            var bits = new List<(Mesh mesh, int part, Matrix4x4 at, Material mat)>();
            var key = new System.Text.StringBuilder();
            void Bit(Renderer r)
            {
                var m = r.GetComponent<MeshFilter>().sharedMesh;
                var at = t.worldToLocalMatrix * r.transform.localToWorldMatrix;
                key.Append(m.GetEntityId().ToString()).Append(r.sharedMaterial.name).Append(at.GetColumn(3).ToString("0.00")).Append('|');
                for (int i = 0; i < m.subMeshCount; i++) bits.Add((m, i, at, r.sharedMaterials[i]));
            }
            foreach (var r in far) Bit(r);
            foreach (var r in always) if (r.name != "Elo") Bit(r);
            if (bits.Count == 0) return;
            if (!blocks.TryGetValue(key.ToString(), out var whole) || !whole) blocks[key.ToString()] = whole = Join(bits, 0);
            var shade = Kit.Show("Sombra leve", t, Slim.Shade(whole, 0.03f), Dark).GetComponent<MeshRenderer>();
            shade.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            var block = Kit.Show("Bloco", t, Slim.Of(whole, 0.02f), Paint).GetComponent<MeshRenderer>();

            var close = new List<Renderer> { shade };
            foreach (var r in near) if (r.shadowCastingMode != ShadowCastingMode.ShadowsOnly) close.Add(r);
            close.AddRange(always);
            var half = new List<Renderer> { shade };
            half.AddRange(far);
            foreach (var r in always)
            {
                var m = r.GetComponent<MeshFilter>().sharedMesh;
                var light = m.GetIndexCount(0) > 900 ? Slim.Of(m, 0.01f) : m;
                if (light == m) { half.Add(r); continue; }
                var copy = Kit.Show(r.name + ", leve", r.transform, light, r.sharedMaterials).GetComponent<MeshRenderer>();
                copy.shadowCastingMode = ShadowCastingMode.Off;
                half.Add(copy);
            }
            near.AddRange(always);
            far.AddRange(always);
            Register(t.gameObject.AddComponent<LODGroup>(), near.ToArray(), far.ToArray(), new List<(float, Renderer[])> { (Near, close.ToArray()), (Middle, half.ToArray()), (0, new Renderer[] { block }) }, forms.ToArray());
        }

        /// <summary>
        /// Uma coisa montada que não muda de malhas: as iguais passam a ser a mesma, as pesadas têm uma versão leve ao longe, e a
        /// sombra é sempre leve. As que são refeitas a cada imagem (cabos) ficam de fora.
        /// </summary>
        internal static void Thin(Transform root)
        {
            if (!Ready || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var f = r.GetComponent<MeshFilter>();
                if (!f || !f.sharedMesh || r.GetComponentInParent<LODGroup>(true) || r.name is "Cabo" or "Tubo de ar" or "Mangueira" || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                Slim.Share(f, Kit.Shared);
                var m = f.sharedMesh;
                if (m.isReadable && m.GetIndexCount(0) < 750 || m.subMeshCount > 1) continue;
                bool wide = m.bounds.size.magnitude > 12, bolts = r.name is "Bolt" or "Parafusos", dark = r.shadowCastingMode == ShadowCastingMode.On && !bolts;
                var near = new List<Renderer> { r };
                var far = new List<Renderer>();
                if (dark)
                {
                    var s = Kit.Show("Sombra leve", r.transform, Slim.Shade(m, 0.03f), Dark).GetComponent<MeshRenderer>();
                    s.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    near.Add(s);
                    far.Add(s);
                }
                var steps = new List<(float, Renderer[])>();
                if (wide) steps.Add((0, near.ToArray()));
                else
                {
                    var light = Slim.Of(m, bolts ? 0.012f : 0.02f);
                    var l = light == m ? r : Kit.Show(r.name + ", leve", r.transform, light, r.sharedMaterials).GetComponent<MeshRenderer>();
                    if (l != r) l.shadowCastingMode = ShadowCastingMode.Off;
                    far.Add(l);
                    steps.Add((Near, near.ToArray()));
                    steps.Add((bolts ? Middle : 0, far.ToArray()));
                }
                Register(r.gameObject.AddComponent<LODGroup>(), new Renderer[] { r }, new Renderer[] { r }, steps, new Form(r, less: ShadowCastingMode.Off));
            }
        }

        /// <summary>Troca as malhas iguais às de outro tapete pelas dele.</summary>
        internal static void Alike(Transform t) { foreach (var f in t.GetComponentsInChildren<MeshFilter>()) Slim.Share(f, Kit.Shared); }

        // ---------- A máquina toda num bloco ----------

        static readonly Dictionary<string, Mesh> blocks = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, int> inks = new Dictionary<string, int>();
        const int Colours = 128;
        static Texture2D palette;
        static Material paint;

        /// <summary>Faz da máquina, com o braço em descanso, um só objeto de uma só cor por material. Chama-se com ela acabada de montar.</summary>
        internal static void Pack(Transform root)
        {
            if (!Ready || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var key = new System.Text.StringBuilder();
            var bits = new List<(Mesh mesh, int part, Matrix4x4 at, Material mat)>();
            foreach (var g in root.GetComponentsInChildren<LODGroup>(true))
            {
                if (!known.TryGetValue(g, out var s) || s.far == null) continue;
                s.ends = true;
                s.Apply();
                foreach (var r in s.far)
                {
                    if (!r.gameObject.activeInHierarchy) continue;
                    var m = r.GetComponent<MeshFilter>().sharedMesh;
                    var mats = r.sharedMaterials;
                    if (Array.Find(s.forms, x => x.r == r) is Form f) (m, mats) = (f.mesh, f.mats);
                    var at = root.worldToLocalMatrix * r.transform.localToWorldMatrix;
                    key.Append(m.GetEntityId().ToString()).Append(mats[0].name).Append(at.GetColumn(3).ToString("0.00")).Append('|');
                    for (int i = 0; i < m.subMeshCount; i++) bits.Add((m, i, at, mats[Mathf.Min(i, mats.Length - 1)]));
                }
            }
            if (bits.Count == 0) return;
            if (!blocks.TryGetValue(key.ToString(), out var mesh) || !mesh) blocks[key.ToString()] = mesh = Join(bits, 0.045f);
            var go = Kit.Show("Bloco", root, mesh, Paint);
            // Um grupo próprio, porque o corpo e o braço já têm os deles.
            var lod = go.AddComponent<LODGroup>();
            Register(lod, null, null, new List<(float, Renderer[])> { (Block, Array.Empty<Renderer>()), (0, new Renderer[] { go.GetComponent<MeshRenderer>() }) });
        }

        /// <param name="cell">Junta os pontos a menos desta distância, ou nenhum se for zero.</param>
        static Mesh Join(List<(Mesh mesh, int part, Matrix4x4 at, Material mat)> bits, float cell)
        {
            var one = new List<CombineInstance>();
            foreach (var (mesh, part, at, mat) in bits)
            {
                var alone = new Mesh { indexFormat = IndexFormat.UInt32 };
                alone.CombineMeshes(new[] { new CombineInstance { mesh = mesh, subMeshIndex = part, transform = at } }, true, true);
                var uv = new Vector2[alone.vertexCount];
                Array.Fill(uv, new Vector2((Ink(mat) + 0.5f) / Colours, 0.5f));
                alone.uv = uv;
                one.Add(new CombineInstance { mesh = alone });
            }
            var all = new Mesh { name = "Bloco", indexFormat = IndexFormat.UInt32 };
            all.CombineMeshes(one.ToArray(), true, false);
            foreach (var o in one) UnityEngine.Object.Destroy(o.mesh);
            if (cell > 0)
            {
                var light = Slim.Make(all, cell, false, null);
                if (light != all) UnityEngine.Object.Destroy(all);
                all = light;
            }
            Kit.Share(all);
            return all;
        }

        static void Palette()
        {
            if (palette) return;
            inks.Clear();
            palette = new Texture2D(Colours, 1, TextureFormat.RGBA32, false) { name = "Cores dos blocos", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            paint = new Material(Mats.Sample("RealYellow")) { name = "Bloco" };
            paint.SetTexture("_BaseMap", palette);
            paint.SetTexture("_Detail", null);
            paint.SetColor("_BaseColor", Color.white);
            foreach (var n in new[] { "_Relief", "_Dirt", "_Wear", "_Foot", "_Metallic", "_Uneven", "_Cutout" }) paint.SetFloat(n, 0);
            paint.SetFloat("_Smoothness", 0.35f);
        }

        /// <summary>A cor de um material visto de tão longe que a textura já não se distingue.</summary>
        static int Ink(Material m)
        {
            if (inks.TryGetValue(m.name, out int i) && palette) return i;
            Palette();
            i = inks[m.name] = Mathf.Min(inks.Count, Colours - 1);
            Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").linear : Color.white;
            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") is Texture t && t)
            {
                var rt = RenderTexture.GetTemporary(1, 1, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                // A mais pequena das imagens da textura já é a média dela.
                Graphics.Blit(t, rt);
                var was = RenderTexture.active;
                RenderTexture.active = rt;
                var read = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                read.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                RenderTexture.active = was;
                c *= read.GetPixel(0, 0).linear;
                UnityEngine.Object.Destroy(read);
                RenderTexture.ReleaseTemporary(rt);
            }
            // Um metal mostra a sala: de longe é a cor dele um pouco mais escura.
            float metal = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0;
            c *= Mathf.Lerp(1, 0.6f, metal);
            c.a = 1;
            palette.SetPixel(i, 0, c.gamma);
            palette.Apply(false);
            return i;
        }

        // ---------- O que se vê ----------

        static readonly Plane[] planes = new Plane[6];
        static readonly List<(Vector4[] sides, Vector3 eye)> eyes = new List<(Vector4[], Vector3)>();
        static Camera[] cameras = new Camera[8];
        static int looked = -1;
        /// <summary>Só nos ensaios sem ecrã, que medem onde as coisas estão: é como se a câmara visse tudo de perto.</summary>
        internal static bool Everything;

        /// <summary>A que distância está a câmara que vê esta bola, ou infinito se nenhuma a vê. Uma bola maior conta também a sombra.</summary>
        internal static float Sight(Vector3 at, float r)
        {
            if (Everything) return 0;
            if (looked != Time.frameCount)
            {
                looked = Time.frameCount;
                if (Camera.allCamerasCount > cameras.Length) cameras = new Camera[Camera.allCamerasCount];
                int n = Camera.GetAllCameras(cameras);
                eyes.Clear();
                for (int i = 0; i < n; i++)
                {
                    // O espelho do chão vê o mesmo que a câmara.
                    if (cameras[i].name == FloorMirror.Name) continue;
                    GeometryUtility.CalculateFrustumPlanes(cameras[i], planes);
                    eyes.Add((Array.ConvertAll(planes, p => new Vector4(p.normal.x, p.normal.y, p.normal.z, p.distance)), cameras[i].transform.position));
                }
            }
            float best = float.PositiveInfinity;
            foreach (var (sides, eye) in eyes)
            {
                float far = (eye - at).sqrMagnitude;
                if (far >= best) continue;
                bool inside = true;
                foreach (var s in sides) if (s.x * at.x + s.y * at.y + s.z * at.z + s.w < -r) { inside = false; break; }
                if (inside) best = far;
            }
            return Mathf.Sqrt(best);
        }

        // ---------- Sombras conforme o computador ----------

        static float full, share = 1, want = 1, late, calm, patience = 5;
        /// <summary>Para se ver como fica no computador mais fraco.</summary>
        public static bool Weak;
        /// <summary>A parte da distância normal a que as sombras chegam agora.</summary>
        public static float Share => share;

        /// <summary>A distância das sombras para esta fábrica, com tudo a correr bem.</summary>
        internal static void Shadows(float distance) { full = distance; Shade(); }

        static void Shade()
        {
            if (full <= 0 || !(Pipe is UniversalRenderPipelineAsset p)) return;
            // O que está no meio do ecrã tem sempre sombra.
            float least = Game.I && Game.I.rig != null ? Game.I.rig.Factory.dist * 1.15f + 6 : 0;
            float reach = Ready && Levels ? Reach() : full;
            p.shadowDistance = Mathf.Min(full, reach, Mathf.Max(full * share, least));
        }

        /// <summary>
        /// A que distância está o chão mais longe que a câmara vê. Numa fábrica grande as sombras iam até ao fundo dela, mesmo com a
        /// câmara em cima de uma máquina: gastava-se a sombra de tudo, e a que se via ficava grosseira.
        /// </summary>
        static float Reach()
        {
            var cam = Game.I && Game.I.rig != null ? Game.I.rig.cam : null;
            if (!cam) return full;
            float far = 0, high = Mathf.Max(1, cam.transform.position.y);
            foreach (float x in new[] { 0f, 1f })
            {
                var d = cam.ViewportPointToRay(new Vector3(x, 1, 0)).direction;
                if (d.y > -0.03f) return full;
                far = Mathf.Max(far, high / -d.y);
            }
            return far * 1.05f + 6;
        }

        /// <summary>Uma vez por imagem.</summary>
        public static void Tick()
        {
            if (Ready && Levels && !Auto) Shade();
            if (!Auto) return;
            float ms = Mathf.Min(Time.unscaledDeltaTime, 0.1f) * 1000;
            // Com o limite do ecrã a 60, uma boa imagem demora 16,7.
            if (ms > 17.6f) { late += ms; calm = Mathf.Max(0, calm - ms * 3); } else { calm += ms; late = Mathf.Max(0, late - ms * 2); }
            if (late > 700) { if (calm <= 0 && want < 1) patience = Mathf.Min(patience * 1.5f, 60); want = Mathf.Max(0.3f, want - 0.2f); late = calm = 0; }
            else if (calm > patience * 1000) { want = Mathf.Min(1, want + 0.2f); calm = 0; }
            // Aos poucos, para a borda da sombra não saltar.
            share = Mathf.MoveTowards(share, Weak ? 0.3f : want, Time.unscaledDeltaTime * 0.12f);
            Shade();
        }
    }
}
