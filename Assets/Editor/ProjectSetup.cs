using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Factory.EditorTools
{
    /// <summary>Cria texturas, materiais, interface e cena. Pode correr-se outra vez sem estragar nada.</summary>
    public static class ProjectSetup
    {
        const string ScenePath = "Assets/Scenes/Factory.unity";

        [MenuItem("Factory/Refazer cena e materiais")]
        public static void Run()
        {
            foreach (var d in new[] { "Assets/Art/Textures", "Assets/Resources/Mats", "Assets/Scenes", "Assets/UI" }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();

            var palette = Texture("Palette", Pal.Grid, Pal.Grid, true, (x, y) => { int i = y * Pal.Grid + x; return i < Pal.Hex.Length ? Pal.Get(i) : Color.magenta; });
            var belt = Texture("Belt", 256, 256, false, Belt);
            var floor = Texture("Floor", FloorSize, FloorSize, false, Floor);
            var floorBumps = Detail("FloorNormal", FloorSize, 4, (u, v) => (FloorHeight(u, v), 0, 0), true);
            var grit = Texture("Grit", 256, 256, false, (x, y) => Color.white * (0.5f + (Cloud(x / 256f, y / 256f, 64, 1, 21) - 0.5f) * 0.14f + (Cloud(x / 256f, y / 256f, 256, 1, 22) - 0.5f) * 0.2f), linear: true);

            // Pormenor de cada superfície: relevo, manchas e riscos (ver Factory/Surface).
            var marks = Scratches(512, 150, 1, 1);
            var paint = Detail("PaintDetail", 512, 5, (u, v) =>
                (Cloud(u, v, 90, 2, 11) * 0.9f + Cloud(u, v, 7, 2, 12) * 2 - At(marks, u, v) * 0.8f, Cloud(u, v, 5, 5, 13), At(marks, u, v)));
            var lines = Scratches(512, 260, 2, 0.06f);
            var steel = Detail("SteelDetail", 512, 5, (u, v) =>
                (Cloud(u, v, 3, 3, 14, 64) * 2.2f - At(lines, u, v) * 0.7f, Cloud(u, v, 3, 3, 14, 64) * 0.45f + Cloud(u, v, 4, 5, 15) * 0.55f, At(lines, u, v)));
            var runs = Scratches(512, 40, 3, 1);
            var wall = Detail("WallDetail", 512, 5, (u, v) =>
                (Cloud(u, v, 110, 2, 16) * 0.7f + Cloud(u, v, 5, 3, 17) * 3, Cloud(u, v, 36, 3, 18, 0.056f) * 0.5f + Cloud(u, v, 4, 5, 19) * 0.5f, At(runs, u, v)));
            var rubber = Detail("BeltDetail", 256, 4, (u, v) =>
                (BeltHeight(u, v), Cloud(u, v, 12, 4, 33), 0));

            // Ferro em bruto: casca lisa que saltou em placas. Cortado: sulcos da ferramenta, todos para o mesmo lado.
            var nicks = Scratches(512, 70, 4, 1);
            var scale = Detail("IronDetail", 512, 5, (u, v) =>
            {
                float gone = Ramp(0.5f, 0.72f, Cloud(u, v, 11, 6, 61)), pit = Mathf.Max(0, Cloud(u, v, 110, 2, 62) - 0.68f) * 8;
                float rolled = Cloud(u, v, 2, 5, 74, 12);
                return (-gone * 1.2f + Cloud(u, v, 90, 2, 63) * 1.3f + rolled * 2 - pit, gone * 0.3f + rolled * 0.4f + Cloud(u, v, 5, 6, 64) * 0.6f - pit * 0.06f, At(nicks, u, v));
            });
            var shine = Scratches(512, 130, 5, 0.03f);
            var tooling = Detail("IronCutDetail", 512, 5, (u, v) =>
            {
                float groove = Cloud(u, v, 2, 1, 65, 110), pass = Cloud(u, v, 1, 3, 66, 10);
                return (groove * 3.5f + Cloud(u, v, 200, 1, 67) * 0.4f, groove * 0.4f + pass * 0.25f + Cloud(u, v, 5, 4, 75) * 0.35f, At(shine, u, v));
            });
            var grains = Detail("SandDetail", 512, 3, (u, v) =>
            {
                var (dome, tone) = Grain(u, v, 72, 68);
                return (dome * 4 + Cloud(u, v, 5, 3, 69) * 34, tone * 0.75f + Cloud(u, v, 4, 2, 70) * 0.25f, tone > 0.94f ? dome : 0);
            });
            // Vidro: superfície ligeiramente ondulada, bolhas de ar e riscos quase invisíveis.
            var hair = Scratches(512, 40, 6, 1);
            var waves = Detail("GlassDetail", 512, 5, (u, v) =>
            {
                var (dome, tone) = Grain(u, v, 14, 71);
                float bubble = tone > 0.86f ? Ramp(0.72f, 0.86f, dome) : 0;
                return (Cloud(u, v, 5, 3, 72) * 16 + bubble * 1.5f, bubble, At(hair, u, v));
            });

            Coat("Matte", palette, paint, 0.85f, 0.34f, 0).Set(relief: 1.2f, dirt: 0.25f, wear: 0.6f, uneven: 0.6f);
            Coat("Metal", palette, steel, 1.1f, 0.6f, 0.75f).Set(relief: 1.3f, dirt: 0.25f, wear: 0.35f, uneven: 1);
            Coat("Wall", palette, wall, 0.5f, 0.26f, 0).Set(relief: 1.1f, dirt: 0.38f, wear: 0.15f, uneven: 0.6f, foot: 0.5f);
            var glow = Lit("Glow", palette, 0.3f, 0);
            glow.EnableKeyword("_EMISSION");
            glow.SetTexture("_EmissionMap", palette);
            glow.SetColor("_EmissionColor", Color.white * 2.1f);
            glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            // Pinho em bruto, pinho acabado de cortar e tinta por cima de madeira.
            Wood("Wood", new Color(0.80f, 0.59f, 0.36f), new Color(0.50f, 0.28f, 0.13f), 0.24f, 0.0045f, 1, 0);
            Wood("WoodCut", new Color(0.92f, 0.75f, 0.52f), new Color(0.68f, 0.43f, 0.22f), 0.2f, 0.003f, 0, 0);
            Wood("Paint", new Color(0.80f, 0.59f, 0.36f), new Color(0.50f, 0.28f, 0.13f), 0.5f, 0.002f, 0, 1);
            Coat("Belt", belt, rubber, 1, 0.3f, 0).Set(relief: 0.9f, dirt: 0.08f, wear: 0, uneven: 0.4f, ownUv: 1);
            // Cimento: o brilho vem no alfa da textura e um grão fino esconde a repetição ao perto.
            var concrete = Lit("Floor", floor, 1, 0);
            concrete.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            concrete.SetFloat("_SmoothnessTextureChannel", 1);
            concrete.EnableKeyword("_NORMALMAP");
            concrete.SetTexture("_BumpMap", floorBumps);
            concrete.EnableKeyword("_DETAIL_MULX2");
            concrete.SetTexture("_DetailAlbedoMap", grit);
            concrete.SetTextureScale("_DetailAlbedoMap", Vector2.one * 8.7f);
            // Ferro com casca de laminagem, ferro acabado de maquinar, areia e tinta lisa por cima de metal ou vidro.
            Piece("Iron", scale, 1.15f, new Color(0.47f, 0.475f, 0.49f), new Color(0.31f, 0.32f, 0.345f), 0.6f, 0.78f)
                .Look(relief: 1.1f, broad: 0.5f, uneven: 0.5f, new Color(0.30f, 0.18f, 0.10f), stain: 0.5f, new Color(0.66f, 0.67f, 0.69f), marks: 0.8f);
            Piece("IronCut", tooling, 1.3f, new Color(0.55f, 0.56f, 0.575f), new Color(0.42f, 0.43f, 0.45f), 0.42f, 0.65f)
                .Look(relief: 0.9f, broad: 0.1f, uneven: 0.35f, new Color(0.40f, 0.36f, 0.31f), stain: 0.15f, new Color(0.78f, 0.79f, 0.8f), marks: 0.5f);
            Piece("Sand", grains, 1.5f, new Color(0.86f, 0.73f, 0.51f), new Color(0.66f, 0.50f, 0.31f), 0.15f, 0)
                .Look(relief: 1.3f, broad: 0.8f, uneven: 0.3f, new Color(0.58f, 0.45f, 0.30f), stain: 0.2f, new Color(0.27f, 0.22f, 0.18f), marks: 0.8f, glows: true);
            Piece("PaintMetal", paint, 0.85f, Color.white, new Color(0.86f, 0.86f, 0.86f), 0.55f, 0)
                .Look(relief: 0.8f, broad: 0.4f, uneven: 0.4f, new Color(0.45f, 0.4f, 0.34f), stain: 0.1f, new Color(0.7f, 0.71f, 0.72f), marks: 0.35f);
            var glass = Make("Glass", Own("Glass"));
            glass.SetTexture("_Detail", waves);
            glass.SetColor("_BaseColor", new Color(0.62f, 0.86f, 0.88f, 0.34f));
            glass.renderQueue = (int)RenderQueue.Transparent;
            var ghost = Lit("Ghost", null, 0, 0);
            Transparent(ghost, CullMode.Off);
            ghost.SetColor("_BaseColor", new Color(1, 1, 1, 0.4f));

            // Interface
            const string tss = "Assets/UI/Factory.tss";
            File.WriteAllText(tss, "@import url(\"unity-theme://default\");\n@import url(\"/Assets/Resources/Factory.uss\");\n");
            AssetDatabase.ImportAsset(tss);
            var panel = LoadOrCreate<PanelSettings>("Assets/UI/Panel.asset");
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(tss);
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1600, 900);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            EditorUtility.SetDirty(panel);

            // Sombras nítidas à distância a que se joga.
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            rp.shadowDistance = 60;
            rp.msaaSampleCount = 4;
            EditorUtility.SetDirty(rp);

            Scene(panel);
            AssetDatabase.SaveAssets();
            Debug.Log("[Factory] Projeto preparado.");
        }

        static void Scene(PanelSettings panel)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.gameObject.AddComponent<AudioListener>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.115f, 0.15f, 0.2f);
            var data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;

            var sun = new GameObject("Sol").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1, 0.95f, 0.86f);
            sun.intensity = 1.7f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.8f;
            sun.transform.rotation = Quaternion.Euler(52, 38, 0);
            RenderSettings.sun = sun;
            RenderSettings.skybox = null;

            var volume = new GameObject("Pós-processamento").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");

            var game = new GameObject("Jogo");
            game.AddComponent<UIDocument>().panelSettings = panel;
            game.AddComponent<Game>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        static Material Make(string name, Shader shader)
        {
            string path = $"Assets/Resources/Mats/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(shader), path);
            else if (m.shader != shader)
            {
                // Ao mudar de shader começa limpo, para não guardar restos do anterior.
                var clean = new Material(shader) { name = name };
                EditorUtility.CopySerialized(clean, m);
                Object.DestroyImmediate(clean);
            }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Shader Own(string file) => AssetDatabase.LoadAssetAtPath<Shader>($"Assets/Art/Shaders/{file}.shader");

        static Material Lit(string name, Texture2D tex, float smooth, float metallic)
        {
            var m = Make(name, Shader.Find("Universal Render Pipeline/Lit"));
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metallic);
            return m;
        }

        /// <summary>Material do shader Factory/Surface: uma cor mais uma textura de pormenor.</summary>
        static Material Coat(string name, Texture2D color, Texture2D detail, float scale, float smooth, float metallic)
        {
            var m = Make(name, Own("Surface"));
            m.SetTexture("_BaseMap", color);
            m.SetTexture("_Detail", detail);
            m.SetFloat("_Scale", scale);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metallic);
            return m;
        }

        static void Set(this Material m, float relief, float dirt, float wear, float uneven, float foot = 0, float ownUv = 0)
        {
            m.SetFloat("_Relief", relief);
            m.SetFloat("_Dirt", dirt);
            m.SetFloat("_Wear", wear);
            m.SetFloat("_Uneven", uneven);
            m.SetFloat("_Foot", foot);
            m.SetFloat("_OwnUv", ownUv);
        }

        /// <summary>Material do shader Factory/Wood. O veio é calculado, não usa texturas.</summary>
        static void Wood(string name, Color early, Color late, float smooth, float bump, float rough, float paint)
        {
            var m = Make(name, Own("Wood"));
            m.SetColor("_Early", early);
            m.SetColor("_Late", late);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Bump", bump);
            m.SetFloat("_Rough", rough);
            m.SetFloat("_Paint", paint);
        }

        /// <summary>Material do shader Factory/Piece: duas cores misturadas pelas manchas da textura de pormenor.</summary>
        static Material Piece(string name, Texture2D detail, float scale, Color light, Color dark, float smooth, float metallic)
        {
            var m = Make(name, Own("Piece"));
            m.SetTexture("_Detail", detail);
            m.SetColor("_BaseColor", Color.white);
            m.SetColor("_Light", light);
            m.SetColor("_Dark", dark);
            m.SetFloat("_Scale", scale);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metallic);
            return m;
        }

        static void Look(this Material m, float relief, float broad, float uneven, Color stainColor, float stain, Color markColor, float marks, bool glows = false)
        {
            m.SetFloat("_Relief", relief);
            m.SetFloat("_Broad", broad);
            m.SetFloat("_Uneven", uneven);
            m.SetColor("_StainColor", stainColor);
            m.SetFloat("_Stain", stain);
            m.SetColor("_MarkColor", markColor);
            m.SetFloat("_Marks", marks);
            m.SetFloat("_Glows", glows ? 1 : 0);
        }

        static void Transparent(Material m, CullMode cull)
        {
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0);
            m.SetFloat("_Cull", (float)cull);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.SetShaderPassEnabled("DepthOnly", false);
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        static Texture2D Texture(string name, int w, int h, bool point, System.Func<int, int, Color> f,
            TextureImporterType type = TextureImporterType.Default, bool linear = false)
        {
            string path = $"Assets/Art/Textures/{name}.png";
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) t.SetPixel(x, y, f(x, y));
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = type;
            imp.sRGBTexture = !linear && type == TextureImporterType.Default;
            imp.filterMode = point ? FilterMode.Point : FilterMode.Trilinear;
            imp.mipmapEnabled = !point;
            imp.anisoLevel = point ? 0 : 8;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.textureCompression = point ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// Textura de pormenor: relevo em RG, manchas em B e riscos em A. O desenho recebe a posição de 0 a 1
        /// e devolve altura (em píxeis), manchas e riscos. Fecha sempre nas bordas.
        /// </summary>
        static Texture2D Detail(string name, int size, float flat, System.Func<float, float, (float height, float spots, float marks)> draw, bool normalMap = false)
        {
            var all = new (float height, float spots, float marks)[size * size];
            float low = 1, high = 0;
            for (int i = 0; i < all.Length; i++)
            {
                all[i] = draw((i % size + 0.5f) / size, (i / size + 0.5f) / size);
                low = Mathf.Min(low, all[i].spots);
                high = Mathf.Max(high, all[i].spots);
            }
            float H(int x, int y) => all[(y + size) % size * size + (x + size) % size].height;
            return Texture(name, size, size, false, (x, y) =>
            {
                var n = new Vector3(H(x - 1, y) - H(x + 1, y), H(x, y - 1) - H(x, y + 1), flat).normalized * 0.5f;
                if (normalMap) return new Color(n.x + 0.5f, n.y + 0.5f, n.z + 0.5f);
                var a = all[y * size + x];
                // As manchas usam a escala toda, para o shader poder contar com isso.
                return new Color(n.x + 0.5f, n.y + 0.5f, Mathf.InverseLerp(low, high, a.spots), a.marks);
            }, normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default, true);
        }

        /// <summary>Riscos finos. spread = 0 vão todos ao comprido, 1 vão para qualquer lado.</summary>
        static float[] Scratches(int size, int count, int seed, float spread)
        {
            var r = new System.Random(seed);
            var a = new float[size * size];
            float R() => (float)r.NextDouble();
            for (int k = 0; k < count; k++)
            {
                float x = R() * size, y = R() * size, dir = (R() - 0.5f) * Mathf.PI * spread, bend = (R() - 0.5f) * 0.004f;
                float length = size * (0.03f + 0.3f * R() * R()), strength = 0.25f + 0.75f * R() * R();
                for (float s = 0; s < length; s += 0.5f)
                {
                    x += Mathf.Cos(dir) * 0.5f;
                    y += Mathf.Sin(dir) * 0.5f;
                    dir += bend;
                    int i = (Mathf.FloorToInt(y) % size + size) % size * size + (Mathf.FloorToInt(x) % size + size) % size;
                    a[i] = Mathf.Max(a[i], strength * Mathf.Sin(Mathf.PI * s / length));
                }
            }
            return a;
        }

        static float At(float[] a, float u, float v)
        {
            int size = Mathf.RoundToInt(Mathf.Sqrt(a.Length));
            return a[Mathf.FloorToInt(v * size) * size + Mathf.FloorToInt(u * size)];
        }

        /// <summary>Onde estamos no desenho em V do tapete: abaixo de 0.17 é a barra em relevo.</summary>
        static float Chevron(float u, float v) =>
            u > 0.14f && u < 0.86f ? Mathf.Repeat((v - (0.5f - Mathf.Abs(u - 0.5f)) * 0.7f) * 2, 1) : 0.5f;

        static float BeltHeight(float u, float v)
        {
            float c = Chevron(u, v), bar = Mathf.Clamp01(Mathf.Min(c, 0.17f - c) / 0.02f);
            int x = (int)(u * 256), y = (int)(v * 256);
            return bar * 3 + (x / 4 % 2 == y / 4 % 2 ? 0.5f : 0) + Cloud(u, v, 128, 1, 35) * 0.8f;
        }

        static Color Belt(int x, int y)
        {
            float u = (x + 0.5f) / 256f, v = (y + 0.5f) / 256f;
            float c = Chevron(u, v);
            // Tela grossa, com o uso a correr ao comprido.
            float weave = (x / 4 % 2 == y / 4 % 2 ? 0.012f : -0.012f) + (Cloud(u, v, 256, 1, 31) - 0.5f) * 0.03f;
            float scuff = Ramp(0.45f, 0.8f, Cloud(u, v, 40, 2, 32, 0.075f)) * (1 - Mathf.Pow(Mathf.Abs(u - 0.5f) * 2, 4));
            var b = new Color(0.145f, 0.15f, 0.165f) + Color.white * (weave + scuff * 0.07f);
            if (c < 0.17f) b = Color.Lerp(new Color(0.43f, 0.45f, 0.48f), new Color(0.32f, 0.33f, 0.36f), Ramp(0.35f, 0.75f, Cloud(u, v, 24, 3, 33))) + Color.white * weave;
            else if (c > 0.97f || c < 0.2f) b *= 0.65f;
            // Pó de madeira entranhado no meio.
            float dust = Ramp(0.42f, 0.75f, Cloud(u, v, 10, 4, 34)) * Mathf.Exp(-Mathf.Pow((u - 0.5f) * 3.6f, 2));
            b = Color.Lerp(b, new Color(0.5f, 0.4f, 0.28f), dust * 0.35f);
            if (u < 0.03f || u > 0.97f) b *= 0.75f;
            return b;
        }

        /// <summary>A textura do chão cobre 8 x 8 células, com uma junta de 2 em 2.</summary>
        const int FloorSize = 1024, CellPixels = FloorSize / 8;

        /// <summary>Distância em píxeis à linha mais próxima de uma grelha.</summary>
        static float ToLine(int x, int y, int step)
        {
            float a = Mathf.Abs(Mathf.Repeat(x + 0.5f + step / 2, step) - step / 2), b = Mathf.Abs(Mathf.Repeat(y + 0.5f + step / 2, step) - step / 2);
            return Mathf.Min(a, b);
        }

        /// <summary>De 0 a 1 entre a e b, com entrada e saída suaves.</summary>
        static float Ramp(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

        static float[] cracks;
        static float Crack(float u, float v) => At(cracks ??= Cracks(FloorSize, 5), u, v);

        /// <summary>Fendas no cimento: caminhos tremidos, com um ou outro ramo.</summary>
        static float[] Cracks(int size, int count)
        {
            var r = new System.Random(12);
            var a = new float[size * size];
            float R() => (float)r.NextDouble() - 0.5f;
            void Walk(float x, float y, float dir, float length, float strength)
            {
                float turn = 0;
                for (float s = 0; s < length; s += 0.4f)
                {
                    turn = turn * 0.93f + R() * 0.16f;
                    float d = dir + turn * 1.6f;
                    x += Mathf.Cos(d) * 0.4f;
                    y += Mathf.Sin(d) * 0.4f;
                    int i = (Mathf.FloorToInt(y) % size + size) % size * size + (Mathf.FloorToInt(x) % size + size) % size;
                    a[i] = Mathf.Max(a[i], strength * (1 - s / length * 0.7f));
                    if (R() > 0.4965f && length > 60) Walk(x, y, dir + (R() > 0 ? 0.8f : -0.8f), (length - s) * 0.45f, strength * 0.7f);
                }
            }
            for (int k = 0; k < count; k++) Walk((R() + 0.5f) * size, (R() + 0.5f) * size, R() * 6.28f, size * (0.12f + 0.22f * (R() + 0.5f)), 1);
            return a;
        }

        static Color Floor(int x, int y)
        {
            float u = (x + 0.5f) / FloorSize, v = (y + 0.5f) / FloorSize;
            int slab = x / (CellPixels * 2) * 4 + y / (CellPixels * 2);
            float big = Cloud(u, v, 4, 5, 41) - 0.5f, mid = Cloud(u, v, 22, 4, 42) - 0.5f, fine = Cloud(u, v, 512, 1, 43) - 0.5f;
            float k = 0.535f + big * 0.11f + mid * 0.08f + fine * 0.04f + (Lattice(slab, 3, 99, 99, 44) - 0.5f) * 0.035f;
            var c = new Color(k, k * 0.985f, k * 0.95f);
            // Manchas velhas de óleo, mais escuras e polidas.
            float stain = Ramp(0.52f, 0.82f, Cloud(u, v, 5, 5, 47));
            c = Color.Lerp(c, c * new Color(0.84f, 0.815f, 0.77f), stain);
            c *= 1 - 0.4f * Crack(u, v);
            // Juntas com as arestas esbeiçadas; as linhas das células são só um risco.
            float joint = ToLine(x, y, CellPixels * 2), chip = Cloud(u, v, 128, 2, 48);
            if (joint < 1.6f) c *= 0.66f;
            else if (joint < 2 + 5 * Mathf.Max(0, chip - 0.52f) * 4) c *= 0.86f;
            else if (ToLine(x, y, CellPixels) < 1.1f) c *= 0.87f;
            c.a = joint < 1.6f ? 0.1f : Mathf.Clamp(0.3f + big * 0.35f + mid * 0.3f + stain * 0.16f, 0.12f, 0.6f);
            return c;
        }

        static float FloorHeight(float u, float v)
        {
            float joint = ToLine((int)(u * FloorSize), (int)(v * FloorSize), CellPixels * 2);
            float pit = Mathf.Max(0, Cloud(u, v, 170, 1, 49) - 0.82f) * 5;
            return Cloud(u, v, 60, 3, 50) * 0.9f - pit - 1.6f * (1 - Mathf.Clamp01((joint - 0.6f) / 2)) - 0.8f * Crack(u, v);
        }

        /// <summary>
        /// Ruído às nuvens de 0 a 1 que fecha nas bordas. period = manchas por lado na primeira camada;
        /// stretch = quantas vezes mais manchas há em V do que em U.
        /// </summary>
        static float Cloud(float u, float v, int period, int layers, int seed, float stretch = 1)
        {
            float sum = 0, weight = 0, w = 1;
            int periodV = Mathf.Max(1, Mathf.RoundToInt(period * stretch));
            for (int l = 0; l < layers; l++, w *= 0.5f, period *= 2, periodV *= 2)
            {
                float x = u * period, y = v * periodV;
                int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
                float a = Mathf.SmoothStep(0, 1, x - i), b = Mathf.SmoothStep(0, 1, y - j);
                sum += w * Mathf.Lerp(
                    Mathf.Lerp(Lattice(i, j, period, periodV, seed + l), Lattice(i + 1, j, period, periodV, seed + l), a),
                    Mathf.Lerp(Lattice(i, j + 1, period, periodV, seed + l), Lattice(i + 1, j + 1, period, periodV, seed + l), a), b);
                weight += w;
            }
            return sum / weight;
        }

        /// <summary>Grãos encostados uns aos outros: altura de 0 a 1 (1 no meio do grão) e um tom por grão.</summary>
        static (float dome, float tone) Grain(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period, near = 9, tone = 0;
            int ci = Mathf.FloorToInt(x), cj = Mathf.FloorToInt(y);
            for (int j = cj - 1; j <= cj + 1; j++)
                for (int i = ci - 1; i <= ci + 1; i++)
                {
                    float dx = i + Lattice(i, j, period, period, seed) - x, dy = j + Lattice(i, j, period, period, seed + 500) - y, d = dx * dx + dy * dy;
                    if (d < near) { near = d; tone = Lattice(i, j, period, period, seed + 900); }
                }
            return (Mathf.Sqrt(Mathf.Max(0, 1 - near * 1.3f)), tone);
        }

        static float Lattice(int i, int j, int period, int periodV, int seed)
        {
            unchecked
            {
                uint h = (uint)((i % period + period) % period) * 374761393u + (uint)((j % periodV + periodV) % periodV) * 668265263u + (uint)seed * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFF) / 65535f;
            }
        }

        [MenuItem("Factory/Criar executável Windows")]
        public static void BuildWindows()
        {
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                // FACTORY_BUILD muda a pasta, para criar uma versão com o jogo aberto.
                locationPathName = (System.Environment.GetEnvironmentVariable("FACTORY_BUILD") ?? "Build") + "/Factory.exe",
                target = BuildTarget.StandaloneWindows64
            });
            Debug.Log("[Factory] Build: " + report.summary.result + " " + report.summary.totalErrors);
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        public static void SetupAndBuild()
        {
            Run();
            BuildWindows();
        }
    }
}
