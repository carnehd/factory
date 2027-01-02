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
            Wood("WoodSanded", new Color(0.98f, 0.87f, 0.69f), new Color(0.87f, 0.68f, 0.45f), 0.46f, 0.0004f, 0, 0);
            Wood("Paint", new Color(0.80f, 0.59f, 0.36f), new Color(0.50f, 0.28f, 0.13f), 0.5f, 0.002f, 0, 1);
            Coat("Belt", belt, rubber, 1, 0.3f, 0).Set(relief: 0.9f, dirt: 0.08f, wear: 0, uneven: 0.4f, ownUv: 1);
            // Variantes de tapete: lâminas de aço, elos de plástico e rede de arame, recortada pelo alfa.
            var slat = Texture("BeltSlat", 256, 256, false, Slat);
            var slatRelief = Detail("BeltSlatDetail", 256, 4, (u, v) => (SlatHeight(u, v), Cloud(u, v, 10, 4, 81), 0));
            Coat("BeltSlat", slat, slatRelief, 1, 0.55f, 0.85f).Set(relief: 1, dirt: 0.12f, wear: 0, uneven: 0.7f, ownUv: 1);
            var links = Texture("BeltModular", 256, 256, false, Modular);
            var linksRelief = Detail("BeltModularDetail", 256, 4, (u, v) => (ModularHeight(u, v), Cloud(u, v, 10, 4, 83), 0));
            Coat("BeltModular", links, linksRelief, 1, 0.42f, 0).Set(relief: 1, dirt: 0.06f, wear: 0, uneven: 0.3f, ownUv: 1);
            var wire = Texture("BeltMesh", 512, 512, false, Wire);
            var wireRelief = Detail("BeltMeshDetail", 512, 4, (u, v) => (WireHeight(u, v), Cloud(u, v, 10, 4, 85), 0));
            var net = Coat("BeltMesh", wire, wireRelief, 1, 0.6f, 0.9f);
            net.Set(relief: 1.2f, dirt: 0.05f, wear: 0, uneven: 0.5f, ownUv: 1);
            net.SetFloat("_Cutout", 0.28f);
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
            RawMaterials();
            FloorFinishes();
            RealBelts();
            RubberBelts();
            MoreBelts();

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

        // ---------- Variantes de tapete ----------

        /// <summary>Corrente de cada lado das lâminas: 0 fora dela, 1 no elo, 2 no pino, -1 entre elos.</summary>
        static int Chain(int x, int y)
        {
            int side = Mathf.Min(x, 255 - x);
            if (side >= 15) return 0;
            float lx = side - 7, ly = y % 32 - 15.5f;
            return lx * lx + ly * ly < 10 ? 2 : Mathf.Abs(ly) > 13.5f ? -1 : 1;
        }

        static bool Rivet(int x, int at, float size)
        {
            foreach (int cx in new[] { 30, 225 })
            {
                float dx = x - cx, dy = at - 34;
                if (dx * dx + dy * dy < size) return true;
            }
            return false;
        }

        /// <summary>Lâminas de aço escovado, quatro por célula, com a aresta da frente dobrada.</summary>
        static Color Slat(int x, int y)
        {
            float u = (x + 0.5f) / 256f, v = (y + 0.5f) / 256f, tone;
            int chain = Chain(x, y), at = y % 64;
            if (chain != 0) tone = chain == 2 ? 0.6f : chain < 0 ? 0.07f : y / 32 % 2 == 0 ? 0.2f : 0.27f;
            else
            {
                tone = 0.55f + (Cloud(u, v, 3, 3, 80, 40) - 0.5f) * 0.18f + (Lattice(y / 64, 0, 4, 1, 86) - 0.5f) * 0.07f;
                // O meio fica polido pelas peças.
                tone += Ramp(0.45f, 0.85f, Cloud(u, v, 6, 3, 87)) * 0.06f * (1 - Mathf.Pow(Mathf.Abs(u - 0.5f) * 2, 3));
                if (at < 3) tone = 0.05f;
                else if (at < 7) tone += 0.15f;
                else if (at > 58) tone -= 0.11f;
                if (Rivet(x, at, 22)) tone = Rivet(x, at, 9) ? 0.74f : 0.28f;
            }
            return new Color(tone * 0.97f, tone, tone * 1.04f, 1);
        }

        static float SlatHeight(float u, float v)
        {
            int x = (int)(u * 256), y = (int)(v * 256), at = y % 64, chain = Chain(x, y);
            if (chain != 0) return chain == 2 ? 3 : chain < 0 ? -2 : 1;
            float h = at < 3 ? -4 : at < 7 ? 2.5f : 1.5f - at / 64f;
            return h + (Rivet(x, at, 16) ? 2 : 0) + Cloud(u, v, 3, 3, 80, 40) * 0.6f;
        }

        /// <summary>Onde estamos num elo de plástico: fila, sítio na fila e sítio ao largo do elo.</summary>
        static (int row, int at, int across) Link(int x, int y) => (y / 32, y % 32, (x + y / 32 % 2 * 16) % 32);

        /// <summary>Elos de plástico azul, oito filas por célula, presos por dobradiças de dentes.</summary>
        static Color Modular(int x, int y)
        {
            float u = (x + 0.5f) / 256f, v = (y + 0.5f) / 256f;
            var (row, at, across) = Link(x, y);
            float tone = 1 + (Cloud(u, v, 64, 2, 90) - 0.5f) * 0.14f + (Lattice(row, (x + row % 2 * 16) / 32, 8, 8, 91) - 0.5f) * 0.1f;
            bool tooth = x / 8 % 2 == 0;
            if (at < 6) tone = !tooth && at >= 2 && at < 4 ? 0.3f : tone * (tooth ? 1.14f : 0.7f);
            else if (at > 29) tone *= 0.78f;
            else if (across < 2 || across > 29) tone *= 0.55f;
            else if (across > 9 && across < 22 && at > 15 && at < 21) tone = 0.2f;
            else if (across > 7 && across < 24 && at > 13 && at < 23) tone *= 1.16f;
            if (x < 5 || x > 250) tone *= 0.7f;
            return new Color(0.10f * tone, 0.33f * tone, 0.64f * tone, 1);
        }

        static float ModularHeight(float u, float v)
        {
            int x = (int)(u * 256), y = (int)(v * 256);
            var (_, at, across) = Link(x, y);
            float h = Cloud(u, v, 128, 1, 92) * 0.5f;
            if (at < 6) return h + (x / 8 % 2 == 0 ? 2 : -2);
            if (across < 2 || across > 29) return h - 2;
            if (across > 9 && across < 22 && at > 15 && at < 21) return h - 3;
            return h + (across > 7 && across < 24 && at > 13 && at < 23 ? 1 : 0);
        }

        const float WireHalf = 2.6f;

        /// <summary>
        /// Distância em píxeis ao arame mais próximo. Há um varão atravessado de 32 em 32 e, entre eles,
        /// arames em diagonal que mudam de lado em cada fila.
        /// </summary>
        static float WireNear(int x, int y)
        {
            const int step = 32;
            float at = y % step + 0.5f, lean = y / step % 2 == 0 ? 1 : -1;
            float cross = Mathf.Abs(Mathf.Repeat(x + 0.5f + lean * at, step) - step * 0.5f) * 0.7071f;
            return Mathf.Min(Mathf.Abs(at - 2.5f), cross);
        }

        /// <summary>Rede de arame: o alfa diz onde há arame, e o shader não desenha o resto.</summary>
        static Color Wire(int x, int y)
        {
            float u = (x + 0.5f) / 512f, v = (y + 0.5f) / 512f, near = WireNear(x, y), tone = 0.3f;
            bool edge = Mathf.Min(x, 511 - x) < 14, solid = edge || near < WireHalf;
            // Cada arame é redondo: mais claro a meio.
            if (solid) tone = 0.76f - Mathf.Pow(Mathf.Min(near, WireHalf) / WireHalf, 2) * 0.32f + (Cloud(u, v, 48, 2, 95) - 0.5f) * 0.1f;
            if (edge) tone = (y / 16 % 2 == 0 ? 0.5f : 0.62f) - (y % 16 < 2 ? 0.3f : 0);
            return new Color(tone * 0.98f, tone, tone * 1.03f, solid ? 1 : 0);
        }

        static float WireHeight(float u, float v)
        {
            int x = (int)(u * 512), y = (int)(v * 512);
            if (Mathf.Min(x, 511 - x) < 14) return y % 16 < 2 ? 0 : 2;
            float near = WireNear(x, y);
            return near < WireHalf ? Mathf.Sqrt(WireHalf * WireHalf - near * near) : 0;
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

        // ---------- Matérias-primas novas e amostras ----------

        /// <summary>
        /// Células encostadas (pedras, placas de casca, grãos de couro): distância à fronteira, de 0 a cerca de 1,
        /// altura arredondada com 1 no meio e um tom por célula. Fecha nas bordas.
        /// </summary>
        static (float edge, float dome, float tone) Cells(float u, float v, int period, int seed, float stretch = 1)
        {
            int periodV = Mathf.Max(1, Mathf.RoundToInt(period * stretch));
            float x = u * period, y = v * periodV, first = 9, second = 9, tone = 0;
            int ci = Mathf.FloorToInt(x), cj = Mathf.FloorToInt(y);
            for (int j = cj - 1; j <= cj + 1; j++)
                for (int i = ci - 1; i <= ci + 1; i++)
                {
                    float dx = i + Lattice(i, j, period, periodV, seed) - x, dy = j + Lattice(i, j, period, periodV, seed + 500) - y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < first) { second = first; first = d; tone = Lattice(i, j, period, periodV, seed + 900); }
                    else if (d < second) second = d;
                }
            return (second - first, Mathf.Sqrt(Mathf.Max(0, 1 - first * first * 1.3f)), tone);
        }

        /// <summary>
        /// Alumínio e casca dos troncos, que já são faces de peças, e os materiais que por agora só existem como
        /// amostra na zona de testes (Factory.exe -materiais). Todos usam o shader Factory/Piece.
        /// </summary>
        static void RawMaterials()
        {
            // Alumínio como sai da laminagem: riscas finas ao comprido e manchas baças de óxido.
            var drawn = Scratches(512, 200, 7, 0.05f);
            var mill = Detail("AluminiumDetail", 512, 5, (u, v) =>
            {
                float lines = Cloud(u, v, 2, 2, 101, 80), blotch = Cloud(u, v, 6, 4, 102);
                float pit = Mathf.Max(0, Cloud(u, v, 150, 1, 103) - 0.8f) * 5;
                return (lines * 1.5f + Cloud(u, v, 170, 1, 104) * 0.4f - At(drawn, u, v) * 0.6f - pit, lines * 0.4f + blotch * 0.6f, At(drawn, u, v));
            });
            Piece("Aluminium", mill, 1.2f, new Color(0.91f, 0.92f, 0.94f), new Color(0.74f, 0.76f, 0.79f), 0.68f, 0.96f)
                .Look(relief: 0.6f, broad: 0.15f, uneven: 0.4f, new Color(0.86f, 0.87f, 0.88f), stain: 0.25f, new Color(0.93f, 0.94f, 0.96f), marks: 0.5f);
            // Acabado de maquinar: quase espelho, com os sulcos finos da ferramenta.
            var bright = Scratches(512, 110, 8, 0.03f);
            var turned = Detail("AluminiumCutDetail", 512, 5, (u, v) =>
            {
                float groove = Cloud(u, v, 2, 1, 105, 140), pass = Cloud(u, v, 1, 3, 106, 8);
                return (groove * 2.6f + Cloud(u, v, 220, 1, 107) * 0.3f, groove * 0.45f + pass * 0.3f + Cloud(u, v, 5, 3, 108) * 0.25f, At(bright, u, v));
            });
            Piece("AluminiumCut", turned, 1.3f, new Color(0.90f, 0.91f, 0.93f), new Color(0.74f, 0.76f, 0.80f), 0.74f, 0.95f)
                .Look(relief: 0.7f, broad: 0.08f, uneven: 0.3f, new Color(0.62f, 0.63f, 0.65f), stain: 0.06f, new Color(0.97f, 0.97f, 0.98f), marks: 0.45f);

            // Casca de pinheiro: placas compridas ao longo do tronco (v), separadas por fendas tortas, com escamas e fibras.
            var bark = Detail("BarkDetail", 512, 3, (u, v) =>
            {
                float bend = (Cloud(u, v, 9, 3, 110) - 0.5f) * 0.11f, slide = (Cloud(u, v, 7, 3, 109) - 0.5f) * 0.16f;
                var (edge, dome, tone) = Cells(u + bend, v + slide, 11, 111, 0.5f);
                // Duas fendas por cima uma da outra: as fundas entre placas e as miúdas dentro delas.
                float plate = Ramp(0, 0.42f, edge), crack = Ramp(0, 0.2f, Cells(u + slide, v + bend, 26, 113, 0.4f).edge);
                float fibre = Cloud(v, u, 5, 3, 114, 14), flake = Cloud(u, v, 34, 3, 115);
                return (plate * (6 + 5 * tone) + dome * 2 + crack * 1.6f * plate + fibre * 3 + flake * 2,
                    plate * (0.24f + 0.26f * tone + 0.16f * crack + 0.24f * fibre + 0.22f * flake), Ramp(0.7f, 0.85f, Cloud(u, v, 6, 3, 112)) * plate * flake);
            });
            Piece("Bark", bark, 0.7f, new Color(0.47f, 0.39f, 0.32f), new Color(0.13f, 0.095f, 0.075f), 0.06f, 0)
                .Look(relief: 1.5f, broad: 0.35f, uneven: 0.06f, new Color(0.36f, 0.25f, 0.18f), stain: 0.4f, new Color(0.56f, 0.58f, 0.50f), marks: 0.4f, glows: true);

            // Cobre: chapa rosada com os nódulos da eletrólise e manchas escuras de oxidação.
            var rub = Scratches(512, 120, 9, 1);
            var cathode = Detail("CopperDetail", 512, 5, (u, v) =>
            {
                var (_, dome, tone) = Cells(u, v, 30, 113);
                float tarnish = Cloud(u, v, 5, 5, 114);
                return (dome * 1.2f + Cloud(u, v, 120, 2, 115) * 0.8f - At(rub, u, v) * 0.7f, tarnish * 0.7f + tone * 0.15f + Cloud(u, v, 40, 2, 116) * 0.15f, At(rub, u, v));
            });
            Piece("Copper", cathode, 1.2f, new Color(0.93f, 0.58f, 0.42f), new Color(0.68f, 0.36f, 0.24f), 0.6f, 0.95f)
                .Look(relief: 0.8f, broad: 0.3f, uneven: 0.45f, new Color(0.33f, 0.19f, 0.15f), stain: 0.45f, new Color(1f, 0.74f, 0.58f), marks: 0.5f);

            // Latão: varão estirado, com riscas direitas e um ou outro risco fundo.
            var pulled = Scratches(512, 240, 10, 0.04f);
            var bar = Detail("BrassDetail", 512, 5, (u, v) =>
            {
                float lines = Cloud(u, v, 2, 2, 117, 120);
                return (lines * 1.8f + Cloud(u, v, 200, 1, 118) * 0.3f - At(pulled, u, v) * 0.8f, lines * 0.35f + Cloud(u, v, 5, 4, 119) * 0.65f, At(pulled, u, v));
            });
            Piece("Brass", bar, 1.3f, new Color(1.00f, 0.80f, 0.43f), new Color(0.88f, 0.64f, 0.30f), 0.76f, 0.95f)
                .Look(relief: 0.5f, broad: 0.1f, uneven: 0.25f, new Color(0.62f, 0.42f, 0.18f), stain: 0.12f, new Color(1f, 0.92f, 0.62f), marks: 0.5f);

            // Brita: pedras partidas de vários cinzentos, com pó nas juntas.
            var stones = Detail("GravelDetail", 512, 2.5f, (u, v) =>
            {
                var (edge, dome, tone) = Cells(u, v, 16, 120);
                float stone = Ramp(0, 0.22f, edge), face = Cloud(u, v, 70, 2, 121);
                return (stone * (6 + 8 * tone) + dome * 5 + face * 2, stone * (0.25f + 0.6f * tone + 0.15f * face), 0);
            });
            Piece("Gravel", stones, 1.4f, new Color(0.76f, 0.74f, 0.70f), new Color(0.20f, 0.20f, 0.22f), 0.16f, 0)
                .Look(relief: 1.7f, broad: 0.2f, uneven: 0.25f, new Color(0.60f, 0.55f, 0.46f), stain: 0.2f, Color.gray, marks: 0);

            // Cimento em pó: cinzento fino, em montes moles, com alguns torrões.
            var powder = Detail("CementDetail", 512, 4, (u, v) =>
            {
                var (_, dome, tone) = Cells(u, v, 22, 122);
                float lump = tone > 0.8f ? dome * dome : 0, heap = Cloud(u, v, 5, 3, 123);
                return (heap * 26 + lump * 3 + Cloud(u, v, 180, 1, 124) * 0.7f, heap * 0.5f + Cloud(u, v, 60, 3, 125) * 0.4f + lump * 0.1f, 0);
            });
            Piece("Cement", powder, 1.3f, new Color(0.72f, 0.72f, 0.70f), new Color(0.50f, 0.50f, 0.49f), 0.05f, 0)
                .Look(relief: 1.2f, broad: 0.5f, uneven: 0.08f, new Color(0.40f, 0.40f, 0.41f), stain: 0.2f, Color.gray, marks: 0);

            // Barro húmido: bloco cortado a fio, com os arrastos do corte e zonas mais molhadas.
            var cut = Detail("ClayDetail", 512, 4, (u, v) =>
            {
                float drag = Cloud(u, v, 3, 2, 126, 50), lump = Cloud(u, v, 9, 3, 127);
                float tear = Mathf.Max(0, Cloud(u, v, 60, 2, 128) - 0.7f) * 9;
                return (drag * 2.4f + lump * 5 - tear, lump * 0.55f + drag * 0.25f + Cloud(u, v, 4, 3, 129) * 0.2f, 0);
            });
            Piece("Clay", cut, 1.2f, new Color(0.76f, 0.49f, 0.35f), new Color(0.54f, 0.31f, 0.21f), 0.4f, 0)
                .Look(relief: 1, broad: 0.5f, uneven: 0.5f, new Color(0.40f, 0.22f, 0.15f), stain: 0.4f, Color.gray, marks: 0);

            // Plástico em grânulos: lentilhas brilhantes, todas da mesma cor.
            var pellets = Detail("PlasticDetail", 512, 2.5f, (u, v) =>
            {
                var (edge, dome, tone) = Cells(u, v, 26, 130);
                float pellet = Ramp(0, 0.16f, edge);
                return (pellet * 4 + dome * 9 + tone * 3, pellet * (0.45f + 0.55f * tone), dome > 0.93f && tone > 0.3f ? 1 : 0);
            });
            Piece("Plastic", pellets, 1.5f, new Color(0.36f, 0.66f, 0.96f), new Color(0.05f, 0.18f, 0.48f), 0.78f, 0)
                .Look(relief: 1.5f, broad: 0, uneven: 0.2f, new Color(0.2f, 0.4f, 0.8f), stain: 0, new Color(0.85f, 0.93f, 1f), marks: 0.5f, glows: true);

            // Borracha: folha preta com o desenho do tecido em que curou e pó de talco.
            var sheet = Detail("RubberDetail", 512, 4, (u, v) =>
            {
                float cloth = Mathf.Sin(u * Mathf.PI * 2 * 72) * Mathf.Sin(v * Mathf.PI * 2 * 72);
                return (cloth * 0.9f + Cloud(u, v, 30, 2, 132) * 1.5f, Cloud(u, v, 6, 4, 131) * 0.75f + Cloud(u, v, 90, 2, 133) * 0.25f, 0);
            });
            Piece("Rubber", sheet, 1.4f, new Color(0.15f, 0.15f, 0.16f), new Color(0.05f, 0.05f, 0.06f), 0.32f, 0)
                .Look(relief: 0.9f, broad: 0.2f, uneven: 0.3f, new Color(0.40f, 0.40f, 0.38f), stain: 0.35f, Color.gray, marks: 0);

            // Ganga: o fio azul passa por cima três vezes em cada quatro; o branco faz as riscas em diagonal.
            const int threads = 48;
            var twill = Detail("FabricDetail", 512, 2.5f, (u, v) =>
            {
                float x = u * threads, y = v * threads;
                int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
                bool white = (i + j) % 4 == 0;
                // Cada fio é redondo: mais alto a meio.
                float round = Mathf.Sin(Mathf.PI * (white ? y - j : x - i));
                float thread = Lattice(white ? 0 : i, white ? j : 0, threads, threads, 134);
                return (round * (white ? 1.6f : 2.4f), 0.35f + thread * 0.35f + Cloud(u, v, 5, 3, 135) * 0.3f, white ? round : 0);
            });
            Piece("Fabric", twill, 1.4f, new Color(0.30f, 0.43f, 0.68f), new Color(0.10f, 0.17f, 0.35f), 0.04f, 0)
                .Look(relief: 1.3f, broad: 0, uneven: 0.05f, new Color(0.2f, 0.3f, 0.5f), stain: 0, new Color(0.84f, 0.86f, 0.90f), marks: 0.8f, glows: true);

            // Couro: grão miúdo, rugas largas e riscos mais claros do uso.
            var scuffs = Scratches(512, 50, 11, 1);
            var hide = Detail("LeatherDetail", 512, 3, (u, v) =>
            {
                var (edge, dome, tone) = Cells(u, v, 44, 136);
                float pebble = Ramp(0, 0.3f, edge), fold = Cloud(u, v, 4, 3, 137);
                return (pebble * 2.2f + dome * 1.2f + fold * 16, fold * 0.55f + tone * 0.2f + Cloud(u, v, 20, 3, 138) * 0.25f, At(scuffs, u, v));
            });
            Piece("Leather", hide, 1.5f, new Color(0.50f, 0.32f, 0.20f), new Color(0.36f, 0.215f, 0.13f), 0.56f, 0)
                .Look(relief: 1.1f, broad: 0.4f, uneven: 0.25f, new Color(0.29f, 0.17f, 0.10f), stain: 0.2f, new Color(0.66f, 0.48f, 0.34f), marks: 0.25f, glows: true);

            // Papel kraft: fibras compridas para todos os lados e manchas de pasta mais densa.
            var fibres = Scratches(512, 700, 12, 1);
            var kraft = Detail("PaperDetail", 512, 5, (u, v) =>
                (Cloud(u, v, 110, 2, 139) * 0.9f + At(fibres, u, v) * 0.8f, Cloud(u, v, 36, 3, 140) * 0.55f + Cloud(u, v, 4, 3, 141) * 0.45f, At(fibres, u, v)));
            Piece("Paper", kraft, 1.6f, new Color(0.82f, 0.67f, 0.47f), new Color(0.66f, 0.50f, 0.32f), 0.14f, 0)
                .Look(relief: 0.7f, broad: 0.1f, uneven: 0.1f, new Color(0.55f, 0.40f, 0.25f), stain: 0.15f, new Color(0.90f, 0.79f, 0.62f), marks: 0.35f, glows: true);

            // Mármore: branco nublado, com veios cinzentos que serpenteiam e se ramificam.
            var veins = Detail("MarbleDetail", 512, 6, (u, v) =>
            {
                float bend = Cloud(u, v, 3, 3, 142) * 0.35f, bend2 = Cloud(u, v, 4, 3, 143) * 0.3f;
                float thick = 1 - Mathf.Abs(Cloud(u + bend, v + bend2, 2, 3, 144) * 2 - 1), thin = 1 - Mathf.Abs(Cloud(u + bend2, v + bend, 5, 3, 145) * 2 - 1);
                float vein = Mathf.Max(Ramp(0.9f, 0.99f, thick) * (0.4f + 0.6f * Cloud(u, v, 3, 2, 146)), Ramp(0.95f, 0.995f, thin) * 0.5f);
                return (Cloud(u, v, 60, 2, 147) * 0.4f - vein * 0.5f, Cloud(u, v, 4, 4, 148) * (1 - 0.45f * Ramp(0.6f, 0.95f, thick)), vein);
            });
            Piece("Marble", veins, 0.9f, new Color(0.95f, 0.94f, 0.92f), new Color(0.78f, 0.79f, 0.82f), 0.82f, 0)
                .Look(relief: 0.25f, broad: 0, uneven: 0.12f, new Color(0.84f, 0.76f, 0.62f), stain: 0.2f, new Color(0.36f, 0.38f, 0.43f), marks: 0.9f, glows: true);

            // Granito: grãos de quartzo, feldspato rosado e mica preta, que brilha.
            var speckle = Detail("GraniteDetail", 512, 6, (u, v) =>
            {
                var (edge, _, tone) = Cells(u, v, 38, 149);
                float fine = Cells(u, v, 90, 150).tone;
                bool mica = tone > 0.84f || fine > 0.93f;
                return (Ramp(0, 0.2f, edge) * 0.8f + Cloud(u, v, 100, 1, 151) * 0.4f, mica ? 0.3f : tone * 0.8f + fine * 0.2f, mica ? 1 : 0);
            });
            Piece("Granite", speckle, 1.3f, new Color(0.84f, 0.76f, 0.72f), new Color(0.46f, 0.45f, 0.48f), 0.62f, 0)
                .Look(relief: 0.3f, broad: 0, uneven: 0.25f, new Color(0.62f, 0.52f, 0.46f), stain: 0.15f, new Color(0.06f, 0.06f, 0.07f), marks: 0.95f);

            // Carvão: pedaços pretos de faces lisas, que apanham a luz.
            var lumps = Detail("CoalDetail", 512, 2.5f, (u, v) =>
            {
                var (edge, dome, tone) = Cells(u, v, 10, 152);
                float lump = Ramp(0, 0.2f, edge), facet = Cloud(u, v, 26, 1, 153);
                return (lump * (8 + 10 * tone) + dome * 6 + facet * 7, lump * (0.3f + 0.5f * tone + 0.2f * facet), Ramp(0.62f, 0.8f, facet) * lump);
            });
            Piece("Coal", lumps, 1.3f, new Color(0.17f, 0.17f, 0.19f), new Color(0.015f, 0.015f, 0.02f), 0.62f, 0)
                .Look(relief: 1.7f, broad: 0.2f, uneven: 0.5f, new Color(0.1f, 0.1f, 0.1f), stain: 0, new Color(0.42f, 0.43f, 0.47f), marks: 0.5f);
        }

        /// <summary>Só as matérias-primas novas e o executável: não refaz a cena nem as outras texturas.</summary>
        public static void RawMaterialsAndBuild()
        {
            foreach (var d in new[] { "Assets/Art/Textures", "Assets/Resources/Mats" }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();
            RawMaterials();
            AssetDatabase.SaveAssets();
            BuildWindows();
        }
        // ---------- Chãos ----------

        /// <summary>
        /// Textura de um chão e a do seu relevo. O desenho recebe a posição de 0 a 1 e devolve cor (com o brilho no
        /// alfa), altura em píxeis e falhas. Usa todos os núcleos, por isso só pode chamar contas.
        /// </summary>
        static (Texture2D color, Texture2D detail) Ground(string name, int size, float flat, System.Func<float, float, (Color color, float height, float flaws)> draw)
        {
            var all = new (Color color, float height, float flaws)[size * size];
            System.Threading.Tasks.Parallel.For(0, size, y =>
            {
                for (int x = 0; x < size; x++) all[y * size + x] = draw((x + 0.5f) / size, (y + 0.5f) / size);
            });
            float H(int x, int y) => all[(y + size) % size * size + (x + size) % size].height;
            return (Texture(name, size, size, false, (x, y) => all[y * size + x].color),
                Texture(name + "Detail", size, size, false, (x, y) =>
                {
                    var n = new Vector3(H(x - 1, y) - H(x + 1, y), H(x, y - 1) - H(x, y + 1), flat).normalized * 0.5f;
                    return new Color(n.x + 0.5f, n.y + 0.5f, Mathf.Clamp01(all[y * size + x].flaws), 1);
                }, linear: true));
        }

        static Material Ground(string name, (Texture2D color, Texture2D detail) look, Texture2D use, float relief, float smooth, float metallic, float mirror)
        {
            var m = Make(name, Own("Floor"));
            m.SetTexture("_BaseMap", look.color);
            m.SetTexture("_Detail", look.detail);
            m.SetTexture("_Use", use);
            m.SetFloat("_Relief", relief);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Mirror", mirror);
            return m;
        }

        static void Used(this Material m, float vary, float tyres, float stains, Color stainColor, float scuffs, Color scuffColor)
        {
            m.SetFloat("_Vary", vary);
            m.SetFloat("_Tyres", tyres);
            m.SetFloat("_Stains", stains);
            m.SetColor("_StainColor", stainColor);
            m.SetFloat("_Scuffs", scuffs);
            m.SetColor("_ScuffColor", scuffColor);
        }

        /// <summary>Marcas de pneus: pares de rastos que curvam, com o desenho do piso e mais fortes na curva.</summary>
        static float[] Tyres(int size, float unit, int count)
        {
            var r = new System.Random(31);
            var a = new float[size * size];
            float R() => (float)r.NextDouble();
            for (int k = 0; k < count; k++)
            {
                float x = R() * size, y = R() * size, dir = R() * Mathf.PI * 2, bend = (R() - 0.5f) * 1.3f / unit, length = unit * (2.5f + 4 * R()), strength = 0.35f + 0.5f * R();
                float half = unit * 0.075f, gauge = unit * 0.8f;
                for (float s = 0; s < length; s += 0.6f)
                {
                    dir += bend * 0.6f * Mathf.Sin(Mathf.PI * s / length);
                    float cx = Mathf.Cos(dir), cy = Mathf.Sin(dir);
                    x += cx * 0.6f;
                    y += cy * 0.6f;
                    float fade = Mathf.Sin(Mathf.PI * s / length);
                    foreach (float side in new[] { -0.5f, 0.5f })
                        for (float l = -half; l <= half; l += 0.6f)
                        {
                            float at = side * gauge + l, across = Mathf.Abs(l) / half;
                            // Piso em espinha, quase apagado de tão arrastado.
                            float tread = Mathf.Repeat((s + across * half) / (unit * 0.045f), 1) < 0.62f ? 1 : 0.55f;
                            int px = Mathf.FloorToInt(x - cy * at), py = Mathf.FloorToInt(y + cx * at), i = (py % size + size) % size * size + (px % size + size) % size;
                            a[i] = Mathf.Max(a[i], strength * fade * tread * (1 - across * across * across * 0.8f));
                        }
                }
            }
            return a;
        }

        /// <summary>Os seis chãos da zona de testes (Factory.exe -chao). Todos usam o shader Factory/Floor.</summary>
        static void FloorFinishes()
        {
            // Uso, comum a todos: pneus, óleo, nuvens largas e riscos. Cobre 12,8 células.
            const int big = 2048;
            var tyres = Tyres(big, big / 12.8f, 9);
            var drags = Scratches(big, 260, 32, 1);
            var useMap = new Color[big * big];
            System.Threading.Tasks.Parallel.For(0, big, y =>
            {
                for (int x = 0; x < big; x++)
                {
                    float u = (x + 0.5f) / big, v = (y + 0.5f) / big, rub = Cloud(u, v, 60, 3, 201);
                    // Poças de bordo nítido, com salpicos à volta.
                    float pool = Cloud(u, v, 9, 6, 202), drops = Cells(u, v, 70, 203).tone > 0.93f ? Ramp(0.82f, 0.95f, Cells(u, v, 70, 203).dome) : 0;
                    float oil = Mathf.Max(Ramp(0.6f, 0.65f, pool) * (0.55f + 0.45f * Cloud(u, v, 30, 4, 204)), drops * Ramp(0.48f, 0.6f, pool) * 0.8f);
                    useMap[y * big + x] = new Color(At(tyres, u, v) * Ramp(0.25f, 0.62f, rub), oil, Ramp(0.2f, 0.8f, Cloud(u, v, 5, 6, 205)), At(drags, u, v) * (0.4f + 0.6f * rub));
                }
            });
            var use = Texture("FloorUse", big, big, false, (x, y) => useMap[y * big + x], linear: true);

            // Betão gasto: 8 células, com juntas de 4 em 4. Superfície comida aqui e ali, com a areia e a brita à vista.
            var breaks = Cracks(big, 6);
            var worn = Ground("FloorWorn", big, 5, (u, v) =>
            {
                int x = (int)(u * big), y = (int)(v * big);
                float wide = Cloud(u, v, 4, 6, 211) - 0.5f, mid = Cloud(u, v, 26, 5, 212) - 0.5f, grit = Cloud(u, v, 700, 1, 213) - 0.5f;
                var (_, dome, tone) = Cells(u, v, 520, 214);
                float eaten = Ramp(0.5f, 0.68f, Cloud(u, v, 7, 6, 215)), pit = tone > 0.988f ? Ramp(0.5f, 0.9f, dome) * 0.8f : 0;
                float crack = 0;
                for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) crack = Mathf.Max(crack, breaks[(y + j + big) % big * big + (x + i + big) % big] * (i == 0 && j == 0 ? 1 : 0.7f));
                float k = 0.47f + wide * 0.22f + mid * 0.15f + grit * 0.07f + (Lattice(x / 1024 * 2 + y / 1024, 3, 99, 99, 216) - 0.5f) * 0.05f;
                // Leitada clara que ainda não saiu.
                k = Mathf.Lerp(k, k * 0.9f + (tone - 0.5f) * 0.13f * Ramp(0.45f, 0.85f, dome) + grit * 0.08f, eaten);
                k *= 1 - pit * 0.35f;
                float joint = ToLine(x, y, 1024), chip = Cloud(u, v, 90, 4, 217), jagged = 2.2f + Mathf.Max(0, chip - 0.56f) * 60;
                float broken = 1 - Ramp(jagged, jagged + 2.5f, joint), dirt = Mathf.Exp(-joint / 26) * 0.16f;
                k *= (1 - dirt) * (1 - 0.6f * crack);
                if (broken > 0) k = Mathf.Lerp(k, joint < 2.2f ? 0.13f : 0.30f + (chip - 0.5f) * 0.2f, broken);
                var c = new Color(k * 1.005f, k, k * 0.965f, Mathf.Clamp01(0.62f + wide * 0.5f - eaten * 0.25f - broken * 0.5f - pit * 0.3f));
                return (c, Cloud(u, v, 110, 4, 218) * 3 + eaten * (Ramp(0.2f, 0.9f, dome) - 1) * 0.9f - pit * 2.5f - broken * (joint < 2.2f ? 7 : 4) - crack * 4, chip);
            });
            Ground("FloorWorn", worn, use, 1.1f, 0.5f, 0, 0)
                .Used(0.45f, 0.75f, 1, new Color(0.50f, 0.49f, 0.47f), 0.18f, new Color(0.68f, 0.67f, 0.65f));

            // Betão polido: a lixagem corta a brita ao meio e deixa-a à vista, em claros e escuros.
            var polished = Ground("FloorPolished", big, 60, (u, v) =>
            {
                int x = (int)(u * big), y = (int)(v * big);
                float wide = Cloud(u, v, 3, 6, 221) - 0.5f, mid = Cloud(u, v, 30, 5, 222) - 0.5f, fine = Cloud(u, v, 600, 1, 223) - 0.5f;
                var stone = Cells(u + mid * 0.004f, v, 230, 224);
                var sand = Cells(u, v, 520, 225);
                float k = 0.50f + wide * 0.16f + mid * 0.10f + fine * 0.05f;
                var c = new Color(k * 1.01f, k, k * 0.965f);
                // Mais pedra à vista onde a máquina lixou mais fundo.
                float depth = Ramp(0.35f, 0.75f, Cloud(u, v, 6, 4, 226));
                if (stone.tone > 0.93f - depth * 0.14f)
                {
                    float in_ = Ramp(0.80f, 0.87f, stone.dome), pick = Lattice((int)(stone.tone * 9999), 1, 9999, 9, 227);
                    var rock = pick > 0.6f ? new Color(0.72f, 0.69f, 0.63f) : pick > 0.3f ? new Color(0.34f, 0.335f, 0.33f) : new Color(0.56f, 0.49f, 0.41f);
                    c = Color.Lerp(c, rock, in_ * 0.42f);
                }
                else if (sand.tone > 0.8f) c *= 1 + (sand.tone > 0.9f ? 0.12f : -0.12f) * Ramp(0.75f, 0.9f, sand.dome);
                float joint = ToLine(x, y, 1024);
                c = Color.Lerp(new Color(0.19f, 0.19f, 0.185f), c, Ramp(1.2f, 2.6f, joint));
                c.a = (0.96f + wide * 0.1f + mid * 0.08f) * Mathf.Lerp(0.5f, 1, Ramp(1.2f, 2.6f, joint));
                return (c, Cloud(u, v, 9, 3, 228) * 14 + fine * 0.5f - (joint < 2 ? 6 : 0), Cloud(u, v, 30, 4, 229));
            });
            Ground("FloorPolished", polished, use, 1, 0.84f, 0, 3)
                .Used(0.28f, 0.16f, 0.12f, new Color(0.7f, 0.69f, 0.67f), 0.06f, new Color(0.66f, 0.65f, 0.63f));

            // Resina: quase branca, porque a cor vem da zona pintada. Casca de laranja fina e ondas largas do rolo. 4 células.
            var resin = Ground("FloorResin", 1024, 34, (u, v) =>
            {
                float cloud = Cloud(u, v, 4, 5, 231) - 0.5f, peel = Cloud(u, v, 120, 2, 232), speck = Cells(u, v, 90, 233).tone > 0.985f ? 0.06f : 0;
                float k = 0.95f + cloud * 0.10f + (Cloud(u, v, 256, 1, 234) - 0.5f) * 0.02f - speck;
                return (new Color(k, k, k, 0.97f + cloud * 0.08f), peel * 1.5f + Cloud(u, v, 14, 2, 235) * 7, Cloud(u, v, 40, 5, 236));
            });
            Ground("FloorResin", resin, use, 1, 0.89f, 0, 3.2f)
                .Used(0.12f, 0.42f, 0.1f, new Color(0.72f, 0.71f, 0.68f), 0.2f, new Color(0.80f, 0.81f, 0.81f));

            // Blocos de madeira ao alto: cada um é um corte de outro tronco, com os anéis, rachas e o óleo escuro nas juntas.
            const int across = 16, rows = 32;
            var blocks = Ground("FloorWood", big, 5, (u, v) =>
            {
                float y = v * rows, x = u * across + (Mathf.FloorToInt(y) % 2 == 0 ? 0 : 0.5f);
                int i = Mathf.FloorToInt(x) % across, j = Mathf.FloorToInt(y);
                float L(int s) => Lattice(i, j, across, rows, s);
                // Em células: o bloco tem 0,25 por 0,125.
                float lx = (Mathf.Repeat(x, 1) - 0.5f) * 0.25f, ly = (Mathf.Repeat(y, 1) - 0.5f) * 0.125f;
                float rim = Mathf.Min(0.125f - Mathf.Abs(lx), 0.0625f - Mathf.Abs(ly)) + (Cloud(u, v, 220, 3, 241) - 0.5f) * 0.005f;
                float away = 0.02f + 0.17f * L(242), turn = L(243) * Mathf.PI * 2;
                float dx = lx - Mathf.Cos(turn) * away, dy = ly - Mathf.Sin(turn) * away, r = Mathf.Sqrt(dx * dx + dy * dy), angle = Mathf.Atan2(dy, dx);
                float warp = (Cloud(u, v, 60, 3, 244) - 0.5f) * 0.012f, ring = Mathf.Repeat((r + warp) / Mathf.Lerp(0.0075f, 0.013f, L(245)), 1);
                float late = ring < 0.85f ? ring * ring * ring * 1.5f : (1 - ring) / 0.15f * 0.92f;
                // Rachas do miolo para fora.
                float split = 0;
                for (int s = 0; s < 2; s++)
                {
                    float off = Mathf.Abs(Mathf.DeltaAngle(angle * Mathf.Rad2Deg, (turn * Mathf.Rad2Deg + 180) + (L(246 + s) - 0.5f) * 70)) * Mathf.Deg2Rad * r;
                    if (L(248 + s) > 0.55f) split = Mathf.Max(split, 1 - Ramp(0.0006f, 0.0022f, off + Mathf.Abs(warp) * 0.15f));
                }
                float tone = L(250), fibre = Cloud(u, v, 500, 1, 251) - 0.5f;
                var c = Color.Lerp(new Color(0.62f, 0.43f, 0.26f), new Color(0.46f, 0.30f, 0.175f), tone);
                c = Color.Lerp(c, new Color(0.27f, 0.155f, 0.085f), Mathf.Clamp01(late) * 0.72f);
                c *= 1 + fibre * 0.18f + (Cloud(u, v, 12, 4, 252) - 0.5f) * 0.3f;
                float gap = 1 - Ramp(0.0022f, 0.0052f, rim), edge = 1 - Ramp(0.004f, 0.02f, rim);
                c *= (1 - edge * 0.28f) * (1 - split * 0.75f);
                c = Color.Lerp(c, new Color(0.07f, 0.05f, 0.04f), gap);
                c.a = Mathf.Clamp01(0.85f - late * 0.15f - gap * 0.6f - split * 0.4f + (tone - 0.5f) * 0.2f);
                return (c, Ramp(0, 0.011f, rim) * 8 + late * 1.1f - split * 4 + fibre * 0.6f + L(253) * 1.5f, Cloud(u, v, 40, 4, 254));
            });
            Ground("FloorWood", blocks, use, 1, 0.6f, 0, 0.8f)
                .Used(0.4f, 0.4f, 0.55f, new Color(0.45f, 0.42f, 0.40f), 0.12f, new Color(0.62f, 0.49f, 0.35f));

            // Chapa de aço: lágrimas cruzadas de 1/8 de célula, chapas de 4 x 2 aparafusadas e o topo polido pelo uso.
            const int lugs = 32;
            var plate = Ground("FloorSteel", big, 4, (u, v) =>
            {
                // Em células, com a segunda fila de chapas desencontrada.
                float px = u * 4, py = v * 4, sheetX = Mathf.Repeat(px + (py >= 2 ? 2 : 0), 4), sheetY = Mathf.Repeat(py, 2);
                float seam = Mathf.Min(Mathf.Min(sheetX, 4 - sheetX), Mathf.Min(sheetY, 2 - sheetY));
                int i = Mathf.FloorToInt(u * lugs), j = Mathf.FloorToInt(v * lugs);
                float lx = (Mathf.Repeat(u * lugs, 1) - 0.5f) * 0.125f, ly = (Mathf.Repeat(v * lugs, 1) - 0.5f) * 0.125f;
                bool lean = (i + j) % 2 == 0;
                float a = (lean ? lx + ly : lx - ly) * 0.7071f, b = (lean ? lx - ly : lx + ly) * 0.7071f;
                // Lente: dois arcos de círculo que se cruzam nas pontas.
                float lens = 1 - Mathf.Sqrt(a * a / (0.050f * 0.050f) + Mathf.Abs(b) / 0.0135f), lug = seam > 0.045f ? Ramp(0, 0.34f, lens) : 0;
                // Parafusos de cabeça embutida, junto às bordas.
                float bx = Mathf.Abs(Mathf.Repeat(sheetX, 1) - 0.5f), by = Mathf.Min(sheetY, 2 - sheetY) - 0.11f, bolt = Mathf.Sqrt(bx * bx + by * by);
                float head = 1 - Ramp(0.028f, 0.031f, bolt), ring = head * Ramp(0.021f, 0.026f, bolt), hex = head * (1 - Ramp(0.009f, 0.011f, bolt));
                if (bolt < 0.034f) lug = 0;
                float rolled = Cloud(u, v, 4, 4, 261, 24), grime = Cloud(u, v, 10, 6, 262), fine = Cloud(u, v, 420, 2, 263) - 0.5f;
                float near = 1 - Ramp(0, 0.03f, Mathf.Abs(lens) * 0.06f);
                float k = 0.52f + (rolled - 0.5f) * 0.14f + fine * 0.07f - Ramp(0.42f, 0.72f, grime) * 0.13f - near * (1 - lug) * 0.10f;
                k = Mathf.Lerp(k, 0.80f + fine * 0.06f, lug);
                if (head > 0) k = Mathf.Lerp(k, ring > 0.5f ? 0.14f : hex > 0.5f ? 0.10f : 0.66f, head);
                float gap = 1 - Ramp(0.004f, 0.007f, seam);
                k = Mathf.Lerp(k, 0.07f, gap);
                var c = new Color(k * 0.985f, k, k * 1.02f);
                // Ferrugem leve nas juntas e nos parafusos.
                float rust = Ramp(0.5f, 0.75f, Cloud(u, v, 40, 4, 264)) * Mathf.Max(1 - Ramp(0.01f, 0.06f, seam), head * 0.6f) * 0.7f;
                c = Color.Lerp(c, new Color(0.36f, 0.21f, 0.12f), rust);
                c.a = Mathf.Clamp01(Mathf.Lerp(0.72f - Ramp(0.42f, 0.72f, grime) * 0.28f, 1, lug) - rust * 0.5f - gap * 0.6f);
                return (c, lug * 8 + rolled * 1.5f + fine * 0.6f - gap * 8 - ring * 5 - hex * 4, grime);
            });
            Ground("FloorSteel", plate, use, 1, 0.74f, 0.85f, 0.7f)
                .Used(0.3f, 0.35f, 0.5f, new Color(0.46f, 0.44f, 0.41f), 0.3f, new Color(0.78f, 0.79f, 0.80f));
        }

        /// <summary>Só os chãos da zona de testes e o executável.</summary>
        public static void FloorsAndBuild()
        {
            foreach (var d in new[] { "Assets/Art/Textures", "Assets/Resources/Mats" }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();
            FloorFinishes();
            AssetDatabase.SaveAssets();
            BuildWindows();
        }

        // ---------- Tapete realista ----------

        /// <summary>
        /// Texturas e materiais do tapete realista (Factory.exe -tapete-real). A tela tem a textura dela, com 4 células de
        /// comprido; o resto são metais e borracha do shader Factory/Surface.
        /// </summary>
        static void RealBelts()
        {
            const int w = 1024, h = 4096;
            // Para as manchas não ficarem esticadas: 4 células de comprido para 0,74 de largo.
            const float tall = 5.4f;
            var drags = Scratches(2048, 420, 51, 0.1f);
            var nicks = Scratches(2048, 260, 52, 1);
            var all = new (Color color, float height, float dust)[w * h];
            System.Threading.Tasks.Parallel.For(0, h, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                    float wide = Cloud(u, v, 3, 5, 301, tall) - 0.5f, streak = Cloud(u, v, 22, 3, 302, 0.2f) - 0.5f, grain = Cloud(u, v, 380, 2, 303, tall) - 0.5f;
                    float spots = Ramp(0.38f, 0.62f, Cloud(u, v, 90, 4, 304, tall));
                    // O pó agarra-se às manchas mais gastas e ao sítio onde as peças arrastam.
                    float dust = Ramp(0.46f, 0.72f, Cloud(u, v, 6, 6, 305, tall) + streak * 0.35f) * (0.3f + 0.7f * spots);
                    float rub = Mathf.Max(At(drags, Mathf.Repeat(v * 2, 1), u), At(nicks, Mathf.Repeat(v * 5, 1), u) * 0.8f) * (0.35f + 0.65f * spots);
                    // Emenda da tela, cortada um pouco de viés: um vinco e, mais à frente, a ponta da sobreposição.
                    float seam = (v - 0.37f - (u - 0.5f) * 0.014f) * 4 + (Cloud(u, 0.5f, 40, 2, 306) - 0.5f) * 0.002f;
                    float cut = 1 - Ramp(0.0008f, 0.0026f, Mathf.Abs(seam)), lip = 1 - Ramp(0.0004f, 0.0018f, Mathf.Abs(seam - 0.055f));
                    float rim = Ramp(0.001f, 0.012f, Mathf.Abs(seam)) < 1 && cut < 1 ? 1 - Ramp(0.001f, 0.012f, Mathf.Abs(seam)) : 0;
                    float edge = 1 - Ramp(0, 0.03f, Mathf.Min(u, 1 - u));

                    float k = 0.215f + wide * 0.07f + streak * 0.055f + grain * 0.045f - edge * 0.03f;
                    Color c = new Color(k, k, k * 1.025f);
                    c = Color.Lerp(c, new Color(0.46f, 0.445f, 0.42f), dust * 0.24f + rim * 0.22f * spots);
                    c = Color.Lerp(c, new Color(0.5f, 0.49f, 0.47f), rub * 0.4f);
                    c = Color.Lerp(c, new Color(0.05f, 0.05f, 0.05f), cut * 0.85f + lip * 0.45f);
                    all[y * w + x] = (new Color(c.r, c.g, c.b, 1), grain * 2.4f + wide * 3 - rub * 0.9f - cut * 7 + (seam > 0 && seam < 0.055f ? 1.6f : 0), Mathf.Clamp01(dust + rub * 0.4f));
                }
            });
            float H(int x, int y) => all[(y + h) % h * w + (x + w) % w].height;
            var skin = Texture("RealBelt", w, h, false, (x, y) => all[y * w + x].color);
            var skinDetail = Texture("RealBeltDetail", w, h, false, (x, y) =>
            {
                var n = new Vector3(H(x - 1, y) - H(x + 1, y), H(x, y - 1) - H(x, y + 1), 5).normalized * 0.5f;
                return new Color(n.x + 0.5f, n.y + 0.5f, all[y * w + x].dust, 0);
            }, linear: true);
            foreach (var name in new[] { "RealBelt", "RealBeltDetail" })
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath($"Assets/Art/Textures/{name}.png");
                imp.maxTextureSize = h;
                imp.SaveAndReimport();
            }

            // Zinco: cristais de tons diferentes, como gelo num vidro, e riscos para todos os lados.
            var marks = Scratches(1024, 150, 53, 1);
            var galva = Detail("GalvaDetail", 1024, 6, (u, v) =>
            {
                var (_, _, tone) = Cells(u + (Cloud(u, v, 30, 3, 311) - 0.5f) * 0.03f, v + (Cloud(u, v, 30, 3, 312) - 0.5f) * 0.03f, 30, 313);
                return (Cloud(u, v, 160, 2, 314) * 0.9f + Cloud(u, v, 5, 3, 315) * 2 - At(marks, u, v) * 0.7f, tone * 0.5f + Cloud(u, v, 60, 4, 317) * 0.35f + Cloud(u, v, 5, 5, 316) * 0.6f, At(marks, u, v));
            });
            Texture2D Own(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/Textures/{name}.png");
            void Tint(Material m, float r, float g, float b) => m.SetColor("_BaseColor", new Color(r, g, b));

            Material t;
            Coat("RealBelt", skin, skinDetail, 1, 0.4f, 0).Set(relief: 1, dirt: 0.1f, wear: 0, uneven: 0.35f, ownUv: 1);
            (t = Coat("RealGalva", null, galva, 1.6f, 0.62f, 0.85f)).Set(relief: 0.6f, dirt: 0.14f, wear: 0.3f, uneven: 0.5f);
            Tint(t, 0.8f, 0.82f, 0.83f);
            (t = Coat("RealBolt", null, Own("SteelDetail"), 5, 0.68f, 0.9f)).Set(relief: 0.6f, dirt: 0.15f, wear: 0.2f, uneven: 0.5f);
            Tint(t, 0.78f, 0.785f, 0.78f);
            (t = Coat("RealSteel", null, Own("SteelDetail"), 2.2f, 0.7f, 0.9f)).Set(relief: 0.8f, dirt: 0.12f, wear: 0.2f, uneven: 0.5f);
            Tint(t, 0.72f, 0.715f, 0.7f);
            (t = Coat("RealCast", null, Own("PaintDetail"), 3, 0.45f, 0)).Set(relief: 1.8f, dirt: 0.25f, wear: 0.55f, uneven: 0.5f);
            Tint(t, 0.3f, 0.355f, 0.39f);
            (t = Coat("RealRubber", null, Own("RubberDetail"), 3, 0.3f, 0)).Set(relief: 0.8f, dirt: 0.2f, wear: 0, uneven: 0.4f);
            Tint(t, 0.16f, 0.16f, 0.165f);
            (t = Coat("RealBed", null, Own("SteelDetail"), 1.5f, 0.4f, 0.5f)).Set(relief: 0.8f, dirt: 0.5f, wear: 0.2f, uneven: 0.5f);
            Tint(t, 0.3f, 0.3f, 0.31f);

            // Máquina da mesma zona. A tinta tem casca de laranja, lascas nas arestas, riscos e manchas de óleo.
            var rubs = Scratches(1024, 110, 54, 1);
            var enamel = Detail("EnamelDetail", 1024, 6, (u, v) =>
                (Cloud(u, v, 240, 2, 321) * 0.8f + Cloud(u, v, 6, 3, 322) * 1.4f - At(rubs, u, v) * 0.8f, Cloud(u, v, 7, 6, 323) * 0.7f + Cloud(u, v, 70, 3, 324) * 0.3f, At(rubs, u, v)));
            var sign = Texture("RealLabel", 1024, 512, false, (x, y) => Sticker((x + 0.5f) / 512, (y + 0.5f) / 512));
            foreach (var (name, smooth, c, dirt, wear) in new[]
            {
                ("RealYellow", 0.76f, new Color(0.96f, 0.71f, 0.02f), 0.2f, 0.75f), ("RealFrame", 0.46f, new Color(0.17f, 0.18f, 0.195f), 0.22f, 0.8f),
                ("RealCabinet", 0.5f, new Color(0.66f, 0.665f, 0.65f), 0.2f, 0.6f), ("RealRed", 0.72f, new Color(0.74f, 0.05f, 0.035f), 0.08f, 0.1f),
                ("RealLens", 0.8f, new Color(0.04f, 0.16f, 0.08f), 0.05f, 0), ("RealHose", 0.48f, new Color(0.055f, 0.055f, 0.06f), 0.12f, 0),
                ("RealAir", 0.7f, new Color(0.03f, 0.2f, 0.62f), 0.06f, 0), ("RealDust", 0.1f, new Color(0.82f, 0.64f, 0.42f), 0, 0)
            })
            {
                (t = Coat(name, null, enamel, 1.5f, smooth, 0)).Set(relief: 0.45f, dirt: dirt, wear: wear, uneven: 0.35f);
                Tint(t, c.r, c.g, c.b);
            }
            (t = Coat("RealLabel", sign, enamel, 1.5f, 0.5f, 0)).Set(relief: 0.3f, dirt: 0.25f, wear: 0.5f, uneven: 0.4f);
            t.SetFloat("_Cutout", 0.5f);
            (t = Coat("RealBlade", null, Own("SteelDetail"), 3, 0.74f, 0.92f)).Set(relief: 0.7f, dirt: 0.12f, wear: 0.2f, uneven: 0.5f);
            Tint(t, 0.68f, 0.68f, 0.68f);
            (t = Coat("RealRoll", null, Own("SteelDetail"), 1.1f, 0.72f, 0.92f)).Set(relief: 0.3f, dirt: 0.12f, wear: 0.12f, uneven: 0.22f);
            Tint(t, 0.74f, 0.74f, 0.73f);
            Wood("RealPine", new Color(0.95f, 0.8f, 0.58f), new Color(0.8f, 0.58f, 0.34f), 0.24f, 0.0035f, 0.4f, 0);
            // Controlo final: perfis de alumínio, pretos no pórtico e à cor natural na calha da pá.
            (t = Coat("RealBlack", null, Own("SteelDetail"), 1.6f, 0.56f, 0.55f)).Set(relief: 0.35f, dirt: 0.2f, wear: 0.3f, uneven: 0.4f);
            Tint(t, 0.075f, 0.077f, 0.083f);
            (t = Coat("RealAlu", null, Own("SteelDetail"), 1.6f, 0.6f, 0.88f)).Set(relief: 0.35f, dirt: 0.12f, wear: 0.2f, uneven: 0.35f);
            Tint(t, 0.8f, 0.805f, 0.815f);
            RealPaints(enamel, Own("SteelDetail"), Own("GlassDetail"));
            // Verde-petróleo da estação de entrada e da estante.
            (t = Coat("RealTeal", null, enamel, 1.5f, 0.66f, 0)).Set(relief: 0.45f, dirt: 0.2f, wear: 0.7f, uneven: 0.35f);
            Tint(t, 0.03f, 0.235f, 0.245f);
            RealStore(enamel);
            RealPhotos();
            RealWalls();
            RealForklifts();
            RealFurnaces();
            Decor();
            Bits();
            // Cópias com fotografia dos que ainda eram desenhados; só o mapa de testes as usa.
            RealPhotoSkins.Make();
        }

        /// <summary>
        /// Troca o desenho feito por código por fotografias de materiais verdadeiros, guardadas em Fotos/. Vem no fim, por
        /// cima do que está feito atrás: primeiro os materiais da estação de entrada.
        /// </summary>
        static void RealPhotos()
        {
            if (!File.Exists("Fotos/Wood096_Color.jpg")) { Debug.LogWarning("[Factory] Falta a pasta Fotos: ficam os materiais feitos por código."); return; }
            Color[] Read(string name, out int size)
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                t.LoadImage(File.ReadAllBytes($"Fotos/{name}.jpg"));
                size = t.width;
                var all = t.GetPixels();
                Object.DestroyImmediate(t);
                return all;
            }
            // Pormenor para o shader Surface: relevo em RG e, em B, o que a fotografia tem de mais e menos baço.
            Texture2D Bumps(string name, string from, float contrast)
            {
                var n = Read(from + "_NormalGL", out int size);
                var rough = Read(from + "_Roughness", out _);
                float mean = 0, vary = 0;
                foreach (var c in rough) mean += c.r / rough.Length;
                foreach (var c in rough) vary += (c.r - mean) * (c.r - mean) / rough.Length;
                float k = contrast / Mathf.Max(Mathf.Sqrt(vary), 0.004f);
                return Texture(name, size, size, false, (x, y) => new Color(n[y * size + x].r, n[y * size + x].g, Mathf.Clamp01(0.5f + (rough[y * size + x].r - mean) * k), 0), linear: true);
            }
            Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"Assets/Resources/Mats/{name}.mat");
            void Use(string name, Texture2D detail, float scale, float smooth, float relief, float dirt, float uneven)
            {
                var m = Mat(name);
                m.SetTexture("_Detail", detail);
                m.SetFloat("_Scale", scale);
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Relief", relief);
                m.SetFloat("_Dirt", dirt);
                m.SetFloat("_Uneven", uneven);
                EditorUtility.SetDirty(m);
            }
            void Tint(string name, float r, float g, float b) => Mat(name).SetColor("_BaseColor", new Color(r, g, b));

            // Madeira clara. Os nós quase pretos da fotografia passam a castanhos, e a cor aquece um pouco.
            var wood = Read("Wood096_Color", out int wide);
            var side = Texture("RealPineSide", wide, wide, false, (x, y) =>
            {
                var c = wood[y * wide + x];
                float l = c.grayscale;
                c = Color.Lerp(new Color(0.44f, 0.3f, 0.19f), c, Ramp(0.12f, 0.5f, l));
                // Com o veio mais marcado: visto de longe, o da fotografia quase desaparecia.
                float Grain(float v, float mean, float tone) => Mathf.Clamp01((mean + (v - mean) * 1.55f) * tone);
                return new Color(Grain(c.r, 0.72f, 1.17f), Grain(c.g, 0.62f, 1.07f), Grain(c.b, 0.5f, 0.93f));
            });
            // Do topo só serve o meio, onde não há casca. Repete-se ao contrário, para não se ver a emenda.
            var sawn = Read("TreeEnd001_Color", out int full);
            var end = Texture("RealPineEnd", 512, 512, false, (x, y) =>
            {
                int u = 300 + (x < 256 ? x : 511 - x), v = 330 + (y < 256 ? y : 511 - y);
                var c = sawn[v * full + u];
                return Color.Lerp(new Color(0.8f, 0.64f, 0.46f), c, Ramp(0.35f, 0.62f, c.grayscale) * 0.85f);
            });
            var pine = Mat("RealPine");
            pine.SetFloat("_Photo", 1);
            pine.EnableKeyword("_PHOTO");
            pine.SetTexture("_Side", side);
            pine.SetTexture("_End", end);
            pine.SetFloat("_SideScale", 1);
            pine.SetFloat("_EndScale", 1.2f);
            pine.SetFloat("_Smoothness", 0.22f);
            pine.SetFloat("_Bump", 0.006f);
            EditorUtility.SetDirty(pine);

            var paint = Bumps("PhotoPaintDetail", "Plastic018B", 0.17f);
            var brushed = Bumps("PhotoBrushedDetail", "Metal009", 0.16f);
            var alu = Bumps("PhotoAluDetail", "Metal050C", 0.17f);
            foreach (var (name, smooth) in new[] { ("RealTeal", 0.7f), ("RealYellow", 0.72f), ("RealCabinet", 0.56f), ("RealFrame", 0.5f), ("RealRed", 0.74f) }) Use(name, paint, 0.7f, smooth, 0.5f, 0.08f, 0.3f);
            Tint("RealTeal", 0.02f, 0.225f, 0.235f);
            Tint("RealCabinet", 0.74f, 0.745f, 0.735f);
            // Rolos de aço polido: quase sem relevo, senão os riscos de luz desfazem-se.
            Use("RealRoll", brushed, 1.1f, 0.93f, 0.05f, 0.03f, 0.05f);
            Tint("RealRoll", 0.9f, 0.905f, 0.91f);
            // Tinta envernizada, mais escura e mais lisa.
            Use("RealTeal", paint, 0.7f, 0.87f, 0.16f, 0.06f, 0.14f);
            Use("RealYellow", paint, 0.7f, 0.82f, 0.2f, 0.08f, 0.16f);
            Use("RealCabinet", paint, 0.7f, 0.68f, 0.25f, 0.06f, 0.16f);
            Use("RealSteel", brushed, 1.8f, 0.76f, 0.4f, 0.06f, 0.2f);
            Tint("RealSteel", 0.82f, 0.82f, 0.815f);
            Use("RealBolt", alu, 4, 0.78f, 0.4f, 0.06f, 0.25f);
            Tint("RealBolt", 0.85f, 0.855f, 0.855f);
            Use("RealAlu", alu, 1.4f, 0.7f, 0.4f, 0.05f, 0.25f);
            Tint("RealAlu", 0.87f, 0.875f, 0.885f);
            var galva = Mat("RealGalva");
            galva.SetFloat("_Dirt", 0.06f);
            galva.SetFloat("_Smoothness", 0.66f);
            Tint("RealGalva", 0.87f, 0.885f, 0.895f);
        }

        /// <summary>Tintas, pele dos bancos e rodas de poliuretano das empilhadoras.</summary>
        static void RealForklifts()
        {
            Texture2D Own(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/Textures/{name}.png");
            var paint = Own("PhotoPaintDetail") ? Own("PhotoPaintDetail") : Own("PaintDetail");
            void Make(string name, Texture2D detail, float scale, float smooth, float relief, float dirt, float wear, float uneven, float r, float g, float b)
            {
                var m = Coat(name, null, detail, scale, smooth, 0);
                m.Set(relief: relief, dirt: dirt, wear: wear, uneven: uneven);
                m.SetColor("_BaseColor", new Color(r, g, b));
                EditorUtility.SetDirty(m);
            }
            Make("RealPaintOrange", paint, 0.7f, 0.82f, 0.2f, 0.08f, 0.5f, 0.16f, 0.92f, 0.35f, 0.05f);
            Make("RealPaintBlue", paint, 0.7f, 0.84f, 0.2f, 0.08f, 0.5f, 0.16f, 0.03f, 0.28f, 0.68f);
            Make("RealPaintWhite", paint, 0.7f, 0.76f, 0.2f, 0.08f, 0.4f, 0.16f, 0.78f, 0.785f, 0.78f);
            Make("RealPaintGreen", paint, 0.7f, 0.8f, 0.2f, 0.08f, 0.5f, 0.16f, 0.02f, 0.2f, 0.12f);
            Make("RealVinyl", Own("RubberDetail"), 2, 0.46f, 0.7f, 0.06f, 0, 0.25f, 0.045f, 0.045f, 0.048f);
            Make("RealTan", Own("RubberDetail"), 3, 0.42f, 0.4f, 0.2f, 0, 0.3f, 0.36f, 0.17f, 0.07f);
            // Roupa de quem anda a pé.
            // Sarja: a diagonal fina do fio, sem quadrados, e manchas largas de uso.
            var twill = Detail("TwillDetail", 512, 1.8f, (u, v) =>
            {
                float rib = Mathf.Sin((u * 40 + v * 40) * Mathf.PI * 2), yarn = Mathf.Sin((u * 40 - v * 80) * Mathf.PI * 2);
                return (rib * 2.2f + yarn * 0.7f + Cloud(u, v, 7, 3, 148) * 9, Cloud(u, v, 3, 5, 149) * 0.85f + Cloud(u, v, 26, 3, 150) * 0.15f, 0);
            });
            Make("RealCloth", twill, 11, 0.1f, 0.9f, 0.35f, 0, 0.2f, 0.085f, 0.12f, 0.21f);
            Make("RealJacket", twill, 11, 0.14f, 0.9f, 0.6f, 0, 0.2f, 0.95f, 0.33f, 0.03f);
            // Luva: malha de agulha, com os pontos em V, e borracha enrugada.
            var knit = Detail("KnitDetail", 512, 1.6f, (u, v) =>
            {
                float x = u * 16, m = Mathf.Abs(x - Mathf.Floor(x) - 0.5f) * 2, w = v * 22 + m * 0.85f;
                int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(w);
                float yarn = Mathf.Pow(Mathf.Sin(Mathf.PI * (w - j)), 0.7f) * (1 - 0.75f * Mathf.Pow(Mathf.Abs(m - 0.5f) * 2, 4));
                return (yarn * 6 + Cloud(u, v, 170, 2, 141) * 2.4f, Cloud(u, v, 4, 4, 142) * 0.62f + Lattice(i, j, 16, 22, 143) * 0.2f + yarn * 0.18f, 0);
            });
            var latex = Detail("LatexDetail", 512, 2.2f, (u, v) =>
            {
                float Fold(int period, int seed) => 1 - Mathf.Abs(Cloud(u, v, period, 2, seed) * 2 - 1);
                float fold = Mathf.Pow(Fold(9, 144), 3) * 7 + Mathf.Pow(Fold(22, 145), 2) * 3;
                return (fold + Cloud(u, v, 120, 2, 146) * 1.1f, Cloud(u, v, 5, 4, 147), 0);
            });
            Make("RealKnit", knit, 26, 0.06f, 1.1f, 0.75f, 0, 0.2f, 0.4f, 0.385f, 0.35f);
            Make("RealBoot", latex, 13, 0.34f, 0.5f, 0.6f, 0, 0.35f, 0.17f, 0.09f, 0.045f);
            Make("RealLatex", latex, 22, 0.4f, 0.75f, 0.3f, 0, 0.35f, 0.028f, 0.028f, 0.03f);
            Make("RealReflect", Own("FabricDetail"), 14, 0.55f, 0.5f, 0.06f, 0, 0.2f, 0.72f, 0.74f, 0.75f);
        }

        /// <summary>Barro da cuba do forno de vidro, ferro do molde e grafite do prato.</summary>
        static void RealFurnaces()
        {
            Texture2D Own(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/Textures/{name}.png");
            // Refratário claro: grão, manchas de fuligem que escorrem, e rachas finas.
            static float Split(float u, float v)
            {
                float a = Cloud(u, v, 5, 4, 902), b = Cloud(u, v, 9, 3, 903);
                return (1 - Ramp(0, 0.012f, Mathf.Abs(a - 0.5f))) * Ramp(0.5f, 0.6f, b);
            }
            static float Pit(float u, float v) { var (_, dome, tone) = Cells(u, v, 110, 904); return tone > 0.955f ? Ramp(0.6f, 0.95f, dome) : 0; }
            var clay = Texture("RealClay", 1024, 1024, false, (x, y) =>
            {
                float u = (x + 0.5f) / 1024, v = (y + 0.5f) / 1024;
                float wide = Cloud(u, v, 4, 5, 905), fine = Cloud(u, v, 60, 3, 906), soot = Ramp(0.5f, 0.78f, Cloud(u, v, 7, 4, 907, 0.4f));
                var c = Color.Lerp(new Color(0.76f, 0.7f, 0.62f), new Color(0.6f, 0.52f, 0.43f), Ramp(0.3f, 0.72f, wide)) * (0.9f + fine * 0.2f);
                c = Color.Lerp(c, new Color(0.4f, 0.31f, 0.24f), soot * 0.5f);
                c = Color.Lerp(c, new Color(0.2f, 0.15f, 0.12f), Mathf.Max(Split(u, v) * 0.8f, Pit(u, v) * 0.55f));
                return new Color(c.r, c.g, c.b, 1);
            });
            var rough = Detail("FireClayDetail", 1024, 1.6f, (u, v) => (Cloud(u, v, 90, 3, 906) * 3 + Cloud(u, v, 14, 4, 908) * 5 - Split(u, v) * 3 - Pit(u, v) * 2, Cloud(u, v, 6, 4, 909), 0));
            var m = Coat("RealClay", clay, rough, 1, 0.12f, 0);
            m.Set(relief: 1.1f, dirt: 0.25f, wear: 0, uneven: 0.3f, ownUv: 1);
            m.SetTextureScale("_BaseMap", Vector2.one * 1.2904f);
            // Ferro fundido escurecido pelo calor, e a face maquinada onde as metades se juntam.
            var iron = Detail("MouldDetail", 512, 3, (u, v) => (Cloud(u, v, 60, 3, 911) * 3 + Cloud(u, v, 12, 4, 912) * 4, Cloud(u, v, 4, 5, 913), 0));
            m = Coat("RealMould", null, iron, 2.2f, 0.42f, 0.62f);
            m.Set(relief: 0.9f, dirt: 0.55f, wear: 0.5f, uneven: 0.5f);
            m.SetColor("_BaseColor", new Color(0.2f, 0.188f, 0.18f));
            m.SetColor("_DirtColor", new Color(0.2f, 0.115f, 0.07f));
            m = Coat("RealMouldFace", null, Own("SteelDetail"), 2.6f, 0.56f, 0.8f);
            m.Set(relief: 0.5f, dirt: 0.4f, wear: 0.3f, uneven: 0.5f);
            m.SetColor("_BaseColor", new Color(0.36f, 0.35f, 0.34f));
            m.SetColor("_DirtColor", new Color(0.2f, 0.13f, 0.09f));
            m = Coat("RealGraphite", null, iron, 3, 0.36f, 0.3f);
            m.Set(relief: 0.5f, dirt: 0.15f, wear: 0.3f, uneven: 0.4f);
            m.SetColor("_BaseColor", new Color(0.075f, 0.075f, 0.08f));
            // Acrílico da grade, mais limpo do que os outros vidros, para se ver o molde.
            m = Make("RealGuard", Shader.Find("Factory/Glass"));
            m.SetColor("_BaseColor", new Color(0.85f, 0.93f, 0.94f, 0.035f));
            m.SetColor("_EdgeColor", new Color(0.3f, 0.5f, 0.48f));
            m.SetTexture("_Detail", Own("GlassDetail"));
            m.SetFloat("_Relief", 0.01f);
            m.SetFloat("_Density", 0);
            m.SetFloat("_Shine", 0.6f);
            m.SetFloat("_Smoothness", 0.6f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 5;
        }

        /// <summary>
        /// Paredes da mesma zona. O tijolo e os blocos são assentes por código, para fecharem nas bordas, mas a superfície de
        /// cada um é um bocado diferente de uma fotografia.
        /// </summary>
        static void RealWalls()
        {
            if (!File.Exists("Fotos/betao.jpg") || !File.Exists("Fotos/tijolo.jpg")) { Debug.LogWarning("[Factory] Faltam as fotografias das paredes."); return; }
            const int side = 1024;
            Color[] Read(string name)
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                t.LoadImage(File.ReadAllBytes($"Fotos/{name}.jpg"));
                var all = t.GetPixels();
                Object.DestroyImmediate(t);
                return all;
            }
            Color[] clay = Read("tijolo"), raw = Read("betao");
            static int Wrap(int i) => (i % side + side) % side;
            // O betão repete-se sem emenda: nas bordas passa para a mesma fotografia deslocada meia volta.
            Color Cement(int x, int y)
            {
                x = Wrap(x);
                y = Wrap(y);
                float u = Mathf.Abs(x - side / 2) * 2f / side, v = Mathf.Abs(y - side / 2) * 2f / side;
                float k = Ramp(0.72f, 0.96f, Mathf.Max(u, v) + (Cloud(x / (float)side, y / (float)side, 24, 3, 601) - 0.5f) * 0.2f);
                return Color.Lerp(raw[y * side + x], raw[Wrap(y + side / 2) * side + Wrap(x + side / 2)], k);
            }
            float Clay(int x, int y) => clay[Wrap(y) * side + Wrap(x)].grayscale;

            // Faz a cor e o pormenor (relevo em RG, manchas em B) de uma só vez. A altura é em píxeis.
            (Texture2D color, Texture2D detail) Skin(string name, int size, float flat, System.Func<int, int, (Color color, float height, float spots)> draw)
            {
                var all = new (Color color, float height, float spots)[size * size];
                System.Threading.Tasks.Parallel.For(0, size, y => { for (int x = 0; x < size; x++) all[y * size + x] = draw(x, y); });
                float H(int x, int y) => all[(y + size) % size * size + (x + size) % size].height;
                var a = Texture(name, size, size, false, (x, y) => { var c = all[y * size + x].color; return new Color(c.r, c.g, c.b, 1); });
                var b = Texture(name + "Detail", size, size, false, (x, y) =>
                {
                    var n = new Vector3(H(x - 1, y) - H(x + 1, y), H(x, y - 1) - H(x, y + 1), flat).normalized * 0.5f;
                    return new Color(n.x + 0.5f, n.y + 0.5f, Mathf.Clamp01(all[y * size + x].spots), 0);
                }, linear: true);
                return (a, b);
            }
            Material Wall(string name, (Texture2D color, Texture2D detail) skin, bool colour, float metres, Color tint, float smooth, float relief, float dirt, float foot)
            {
                var m = Coat(name, colour ? skin.color : null, skin.detail, 1, smooth, 0);
                m.Set(relief: relief, dirt: dirt, wear: 0, uneven: 0.35f, foot: foot, ownUv: 1);
                m.SetTextureScale("_BaseMap", Vector2.one / metres);
                m.SetColor("_BaseColor", tint);
                EditorUtility.SetDirty(m);
                return m;
            }

            // Assenta peças às fiadas, com meia peça de desvio. Diz a distância à borda, em metros, e o número da peça.
            (float inside, int i, int j) Laid(float u, float v, int across, int rows, float wide, float tall, float joint, float round, float rough, int seed)
            {
                float y = v * rows;
                int j = Mathf.FloorToInt(y);
                float x = u * across + (j % 2) * 0.5f;
                int i = Mathf.FloorToInt(x);
                float px = Mathf.Abs(x - i - 0.5f) * wide, py = Mathf.Abs(y - j - 0.5f) * tall;
                float qx = px - (wide - joint) / 2 + round, qy = py - (tall - joint) / 2 + round;
                float d = round - new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude - Mathf.Min(Mathf.Max(qx, qy), 0);
                return (d + (Cloud(u, v, 220, 3, seed) - 0.5f) * rough, i % across, j);
            }

            // Tijolo: 16 por 48 fiadas em 3,84 m.
            const int big = 2048;
            var brick = Skin("RealWallBrick", big, 1.3f, (x, y) =>
            {
                float u = (x + 0.5f) / big, v = (y + 0.5f) / big;
                var (inside, i, j) = Laid(u, v, 16, 48, 0.24f, 0.08f, 0.011f, 0.006f, 0.007f, 611);
                float tone = Lattice(i, j, 16, 48, 612), hue = Lattice(i, j, 16, 48, 613);
                int ox = (int)(Lattice(i, j, 16, 48, 614) * 4096), oy = (int)(Lattice(i, j, 16, 48, 615) * 4096);
                int a = Mathf.RoundToInt(x * 1.5f) + ox, b = Mathf.RoundToInt(y * 1.5f) + oy;
                Color c = default;
                for (int k = 0; k < 4; k++) c += clay[Wrap(b + k / 2) * side + Wrap(a + k % 2)] * 0.25f;
                // Um em cada cinco ficou queimado no forno.
                bool burnt = tone > 0.8f;
                float bright = burnt ? 0.5f + hue * 0.15f : Mathf.Lerp(0.74f, 1.22f, tone / 0.8f);
                c = Color.Lerp(c, new Color(c.grayscale, c.grayscale * 0.95f, c.grayscale * 0.93f), burnt ? 0.6f : 0.14f + hue * 0.3f) * bright;
                c = Color.Lerp(c, c * new Color(1.16f, 1.02f, 0.86f), hue);
                var mortar = Cement(x, y) * new Color(0.8f, 0.77f, 0.73f);
                float face = Ramp(-0.0012f, 0.0016f, inside), soot = Cloud(u, v, 5, 4, 616);
                c = Color.Lerp(mortar, c, face) * Mathf.Lerp(1.12f, 0.82f, soot);
                // Sombra na borda, onde a junta é funda.
                c *= 1 - 0.28f * (1 - Ramp(0, 0.004f, Mathf.Abs(inside + 0.0012f)));
                float height = Ramp(-0.002f, 0.004f, inside) * 2.6f + Lattice(i, j, 16, 48, 617) * 0.7f * face + Clay(a, b) * 2.4f * face + raw[Wrap(y) * side + Wrap(x)].grayscale * 1.4f * (1 - face);
                return (c, height, 0.25f + soot * 0.5f);
            });
            Wall("RealWallBrick", brick, true, 3.84f, new Color(1.12f, 1.12f, 1.1f), 0.18f, 0.9f, 0.25f, 0);
            Wall("RealWallBrickDark", brick, false, 3.84f, new Color(0.135f, 0.145f, 0.16f), 0.42f, 0.55f, 0.2f, 0.35f);

            // Betão à vista: 5 m, com a fotografia a repetir-se duas vezes e manchas largas por cima, para não se notar.
            var cement = Skin("RealWallConcrete", big, 2.2f, (x, y) =>
            {
                float u = (x + 0.5f) / big, v = (y + 0.5f) / big;
                var c = Cement(x, y);
                float broad = Cloud(u, v, 4, 5, 621), run = Cloud(u, v, 46, 3, 622, 0.07f), l = c.grayscale;
                float k = Mathf.Lerp(0.8f, 1.16f, broad) * Mathf.Lerp(0.9f, 1.07f, run);
                return (c * k * new Color(1, 0.99f, 0.965f), Mathf.Min(l, 0.62f) * 7, 0.5f + (0.5f - broad) * 0.7f);
            });
            Wall("RealWallConcrete", cement, true, 5, new Color(1.08f, 1.08f, 1.08f), 0.26f, 0.6f, 0.2f, 0.3f);
            Wall("RealWallDark", cement, false, 5, new Color(0.205f, 0.22f, 0.235f), 0.36f, 0.45f, 0.25f, 0.3f);

            // Blocos de 40 por 20 cm já pintados: a tinta tapa a cor mas não as juntas nem os poros. São 3,2 m.
            var block = Skin("RealWallBlock", big, 1.5f, (x, y) =>
            {
                float u = (x + 0.5f) / big, v = (y + 0.5f) / big;
                var (inside, i, j) = Laid(u, v, 8, 16, 0.4f, 0.2f, 0.01f, 0.004f, 0.004f, 631);
                float face = Ramp(-0.002f, 0.004f, inside), tone = Lattice(i, j, 8, 16, 632), pores = Clay(x + i * 331, y + j * 197), broad = Cloud(u, v, 5, 4, 633), roll = Cloud(u, v, 60, 3, 634, 0.2f);
                float k = Mathf.Lerp(0.95f, 1.03f, tone) * Mathf.Lerp(0.93f, 1.05f, broad) * Mathf.Lerp(0.97f, 1.03f, roll) * (0.9f + pores * 0.3f) * Mathf.Lerp(0.8f, 1, face);
                return (new Color(k, k, k) * 0.94f, face * 2.2f + pores * 2.6f + roll * 0.5f + tone * 0.4f, 0.25f + broad * 0.5f);
            });
            Wall("RealWallGreen", block, true, 3.2f, new Color(0.06f, 0.3f, 0.285f), 0.5f, 0.6f, 0.15f, 0.4f);
            Wall("RealWallGrey", block, true, 3.2f, new Color(0.7f, 0.695f, 0.68f), 0.22f, 0.6f, 0.2f, 0);
            Wall("RealWallLine", block, true, 3.2f, new Color(0.93f, 0.66f, 0.06f), 0.45f, 0.5f, 0.15f, 0);

            // Painel isolado: um vinco fino a cada 5 cm.
            var rib = Skin("RealWallRib", 1024, 2, (x, y) =>
            {
                float u = (x + 0.5f) / 1024, v = (y + 0.5f) / 1024;
                float at = Mathf.Abs(Mathf.Repeat(v * 20, 1) - 0.5f) * 0.05f, groove = 1 - Ramp(0.0012f, 0.0034f, at), broad = Cloud(u, v, 3, 5, 641);
                float k = Mathf.Lerp(0.93f, 1.05f, broad) * (1 - groove * 0.5f);
                return (new Color(k, k, k) * 0.94f, -groove * 3.2f + Cloud(u, v, 200, 2, 642) * 0.5f, 0.3f + broad * 0.4f);
            });
            Wall("RealWallRib", rib, true, 1, new Color(0.26f, 0.285f, 0.31f), 0.42f, 0.8f, 0.12f, 0);

            // Chapa lisa pintada, com o mesmo pormenor das máquinas.
            var paint = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/PhotoPaintDetail.png");
            foreach (var (name, c, smooth) in new[] { ("RealWallSlate", new Color(0.28f, 0.355f, 0.415f), 0.52f), ("RealWallNight", new Color(0.105f, 0.112f, 0.122f), 0.44f), ("RealWallSteel", new Color(0.1f, 0.107f, 0.118f), 0.46f) })
            {
                var m = Coat(name, null, paint, 0.5f, smooth, 0);
                m.Set(relief: 0.35f, dirt: 0.12f, wear: 0.15f, uneven: 0.25f);
                m.SetColor("_BaseColor", c);
                EditorUtility.SetDirty(m);
            }

            // Vidros com o céu enevoado por trás, e placas translúcidas.
            var day = Texture("RealWallDay", 512, 512, false, (x, y) => { float k = Mathf.Lerp(0.84f, 1, Cloud((x + 0.5f) / 512, (y + 0.5f) / 512, 3, 4, 651)); return new Color(k, k, k, 1); });
            var milk = Texture("RealWallMilk", 512, 512, false, (x, y) =>
            {
                float u = (x + 0.5f) / 512, at = Mathf.Abs(Mathf.Repeat(u * 4, 1) - 0.5f) * 2;
                float k = 0.82f + 0.1f * Cloud(u, (y + 0.5f) / 512, 4, 3, 652) - 0.2f * Ramp(0.95f, 0.985f, at) - 0.025f * Mathf.Sin(u * 2 * Mathf.PI * 64);
                return new Color(k, k, k, 1);
            });
            foreach (var (name, tex, glow, metres) in new[] { ("RealWallDay", day, new Color(0.9f, 0.96f, 1) * 1.6f, 6f), ("RealWallMilk", milk, new Color(0.88f, 0.94f, 0.98f) * 1.25f, 1.6f) })
            {
                var m = Lit(name, null, 0.7f, 0);
                m.SetColor("_BaseColor", new Color(0.03f, 0.03f, 0.03f));
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", tex);
                m.SetColor("_EmissionColor", glow);
                m.SetTextureScale("_BaseMap", Vector2.one / metres);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                EditorUtility.SetDirty(m);
            }
        }

        /// <summary>Estantes e matérias-primas da mesma zona: cada material bruto tem a sua cor e o seu relevo, e outro nos topos cortados.</summary>
        static void RealStore(Texture2D enamel)
        {
            Texture2D Own(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/Textures/{name}.png");
            Material t;
            void Tint(float r, float g, float b) => t.SetColor("_BaseColor", new Color(r, g, b));
            void Tile(float k) => t.SetTextureScale("_BaseMap", Vector2.one * k);
            (Texture2D, Texture2D) Skin(string name, float flat, System.Func<float, float, (Color color, float height, float spots, float marks)> draw)
            {
                const int size = 1024;
                var all = new (Color color, float height, float spots, float marks)[size * size];
                System.Threading.Tasks.Parallel.For(0, size, y => { for (int x = 0; x < size; x++) all[y * size + x] = draw((x + 0.5f) / size, (y + 0.5f) / size); });
                float H(int x, int y) => all[(y + size) % size * size + (x + size) % size].height;
                return (Texture(name, size, size, false, (x, y) => all[y * size + x].color), Texture(name + "Detail", size, size, false, (x, y) =>
                {
                    var n = new Vector3(H(x - 1, y) - H(x + 1, y), H(x, y - 1) - H(x, y + 1), flat).normalized * 0.5f;
                    var p = all[y * size + x];
                    return new Color(n.x + 0.5f, n.y + 0.5f, Mathf.Clamp01(p.spots), Mathf.Clamp01(p.marks));
                }, linear: true));
            }
            Color C(float r, float g, float b) => new Color(r, g, b, 1);

            foreach (var (name, r, g, b, smooth, metal, dirt, wear) in new[]
            {
                ("RealRackBlue", 0.045f, 0.2f, 0.53f, 0.66f, 0f, 0.2f, 0.75f), ("RealRackOrange", 0.95f, 0.34f, 0.05f, 0.66f, 0f, 0.2f, 0.75f), ("RealDrum", 0.6f, 0.61f, 0.62f, 0.64f, 0.25f, 0.22f, 0.5f)
            })
            {
                (t = Coat(name, null, enamel, 1.5f, smooth, metal)).Set(relief: 0.45f, dirt: dirt, wear: wear, uneven: 0.35f);
                Tint(r, g, b);
            }
            (t = Coat("RealStrap", null, Own("FabricDetail"), 14, 0.22f, 0)).Set(relief: 1.2f, dirt: 0.2f, wear: 0, uneven: 0.4f);
            Tint(0.97f, 0.36f, 0.06f);
            (t = Coat("RealCard", null, Own("PaperDetail"), 1.6f, 0.12f, 0)).Set(relief: 0.8f, dirt: 0.3f, wear: 0, uneven: 0.3f);
            Tint(0.72f, 0.56f, 0.38f);

            // Ferro laminado: casca escura de cinza-azulado, aos bocados, com ferrugem por cima.
            var rubs = Scratches(1024, 200, 61, 1);
            var (skin, bumps) = Skin("RealIron", 5, (u, v) =>
            {
                float bend = (Cloud(u, v, 11, 4, 501) - 0.5f) * 0.12f, broad = Cloud(u, v, 4, 5, 502), fine = Cloud(u, v, 70, 3, 503);
                var (_, _, tone) = Cells(u + bend, v - bend, 17, 504);
                float rust = Ramp(0.53f, 0.7f, Cloud(u, v, 5, 6, 505) + (fine - 0.5f) * 0.28f), mark = At(rubs, u, v);
                Color c = Color.Lerp(C(0.25f, 0.255f, 0.275f), C(0.47f, 0.475f, 0.49f), broad * 0.5f + tone * 0.3f + fine * 0.2f);
                c = Color.Lerp(c, Color.Lerp(C(0.34f, 0.17f, 0.08f), C(0.6f, 0.36f, 0.19f), fine), rust * 0.78f);
                return (Color.Lerp(c, C(0.66f, 0.66f, 0.66f), mark * 0.35f), fine * 1.8f + tone * 1.2f + rust * fine * 3 - mark * 0.8f, 0.25f + rust * 0.65f, mark * 0.4f);
            });
            (t = Coat("RealIron", skin, bumps, 1.5f, 0.56f, 0.62f)).Set(relief: 0.9f, dirt: 0.6f, wear: 0.4f, uneven: 0.4f);
            t.SetColor("_DirtColor", C(0.8f, 0.78f, 0.76f));
            Tile(1.5f);
            (t = Coat("RealIronCut", null, Own("IronCutDetail"), 1.8f, 0.58f, 0.8f)).Set(relief: 0.8f, dirt: 0.75f, wear: 0.4f, uneven: 0.5f);
            t.SetColor("_DirtColor", C(0.62f, 0.42f, 0.27f));
            Tint(0.46f, 0.46f, 0.465f);

            (t = Coat("RealAluRaw", null, Own("AluminiumDetail"), 1.6f, 0.62f, 0.9f)).Set(relief: 0.5f, dirt: 0.12f, wear: 0.15f, uneven: 0.45f);
            Tint(0.86f, 0.865f, 0.875f);
            (t = Coat("RealAluCut", null, Own("AluminiumCutDetail"), 1.8f, 0.6f, 0.88f)).Set(relief: 0.7f, dirt: 0.08f, wear: 0.1f, uneven: 0.35f);
            Tint(0.83f, 0.835f, 0.845f);

            // Cobre: rosado onde foi mexido, castanho onde oxidou, com dedadas escuras.
            (skin, bumps) = Skin("RealCopper", 6, (u, v) =>
            {
                float broad = Cloud(u, v, 4, 5, 511), fine = Cloud(u, v, 60, 3, 512), stain = Ramp(0.55f, 0.74f, Cloud(u, v, 7, 5, 513) + (fine - 0.5f) * 0.2f), mark = At(rubs, v, u);
                Color c = Color.Lerp(C(0.95f, 0.63f, 0.47f), C(0.8f, 0.44f, 0.3f), Ramp(0.3f, 0.7f, broad));
                c = Color.Lerp(c, C(0.5f, 0.28f, 0.21f), stain * 0.6f);
                return (Color.Lerp(c, C(1, 0.76f, 0.62f), mark * 0.5f), fine * 0.9f + broad * 2 - mark * 0.7f, 0.2f + stain * 0.6f, 0);
            });
            (t = Coat("RealCopper", skin, bumps, 1.6f, 0.68f, 0.95f)).Set(relief: 0.6f, dirt: 0.2f, wear: 0, uneven: 0.45f);
            Tile(1.6f);
            (t = Coat("RealCopperCut", null, Own("AluminiumCutDetail"), 1.8f, 0.64f, 0.93f)).Set(relief: 0.7f, dirt: 0.12f, wear: 0, uneven: 0.35f);
            Tint(0.95f, 0.62f, 0.46f);

            // Casca de pinheiro: placas compridas com fendas fundas, avermelhadas por dentro.
            (skin, bumps) = Skin("RealBark", 2.4f, (u, v) =>
            {
                float bend = (Cloud(u, v, 9, 3, 521) - 0.5f) * 0.11f, slide = (Cloud(u, v, 7, 3, 522) - 0.5f) * 0.16f;
                var (edge, dome, tone) = Cells(u + bend, v + slide, 13, 523, 0.5f);
                float plate = Ramp(0, 0.4f, edge), crack = Ramp(0, 0.2f, Cells(u + slide, v + bend, 30, 524, 0.4f).edge), fibre = Cloud(v, u, 5, 4, 525, 16), flake = Cloud(u, v, 40, 4, 526);
                Color c = Color.Lerp(C(0.44f, 0.31f, 0.22f), C(0.6f, 0.52f, 0.44f), tone * 0.5f + flake * 0.5f);
                c = Color.Lerp(C(0.17f, 0.1f, 0.065f), c, plate * (0.45f + 0.55f * crack)) * (0.72f + 0.56f * fibre);
                c = Color.Lerp(c, C(0.5f, 0.54f, 0.42f), Ramp(0.68f, 0.85f, Cloud(u, v, 6, 4, 527)) * plate * flake * 0.7f);
                return (new Color(c.r, c.g, c.b, 1), plate * (7 + 5 * tone) + dome * 2 + crack * 2 * plate + fibre * 3 + flake * 3, 0.4f, 0);
            });
            (t = Coat("RealBark", skin, bumps, 1, 0.1f, 0)).Set(relief: 1.2f, dirt: 0.1f, wear: 0, uneven: 0.1f, ownUv: 1);

            (skin, bumps) = Skin("RealSand", 3, (u, v) =>
            {
                var (edge, dome, tone) = Cells(u, v, 110, 531);
                float wave = Cloud(u, v, 6, 4, 532), damp = Ramp(0.45f, 0.75f, Cloud(u, v, 3, 4, 533));
                Color c = Color.Lerp(C(0.78f, 0.63f, 0.42f), C(0.93f, 0.82f, 0.62f), tone);
                c = Color.Lerp(tone > 0.94f ? C(0.4f, 0.32f, 0.25f) : c, C(0.6f, 0.45f, 0.28f), (1 - Ramp(0, 0.2f, edge)) * 0.4f + damp * 0.25f);
                return (c, dome * 2.2f + wave * 9, 0.4f, 0);
            });
            (t = Coat("RealSand", skin, bumps, 3, 0.1f, 0)).Set(relief: 1, dirt: 0, wear: 0, uneven: 0.1f);
            Tile(3);

            // Saco de plástico transparente: vê-se o grão branco e azul lá dentro, e as rugas do plástico por cima.
            (skin, bumps) = Skin("RealGrain", 4, (u, v) =>
            {
                var (edge, dome, tone) = Cells(u, v, 40, 541);
                var fold = Mathf.Pow(1 - Mathf.Abs(2 * Cloud(u, v, 4, 4, 542, 1.6f) - 1), 9) + 0.7f * Mathf.Pow(1 - Mathf.Abs(2 * Cloud(u, v, 7, 3, 543, 0.5f) - 1), 12);
                Color c = tone > 0.74f ? Color.Lerp(C(0.5f, 0.68f, 0.87f), C(0.72f, 0.83f, 0.94f), dome) : Color.Lerp(C(0.8f, 0.82f, 0.84f), C(0.97f, 0.975f, 0.98f), dome);
                c = Color.Lerp(C(0.52f, 0.57f, 0.62f), c, Ramp(0, 0.22f, edge));
                return (Color.Lerp(c, C(0.93f, 0.95f, 0.97f), 0.16f + 0.5f * Mathf.Clamp01(fold)), dome * 1.2f + fold * 16 + Cloud(u, v, 9, 3, 544) * 7, 0.35f, 0);
            });
            (t = Coat("RealGrain", skin, bumps, 2.2f, 0.84f, 0)).Set(relief: 0.9f, dirt: 0.05f, wear: 0, uneven: 0.15f);
            Tile(2.2f);

            // Topos dos troncos: serrados em bruto, com anéis e fendas.
            Wood("RealLog", new Color(0.9f, 0.71f, 0.47f), new Color(0.56f, 0.33f, 0.16f), 0.16f, 0.004f, 1, 0);
        }

        /// <summary>Tintas da mesma zona: cores dos tanques, tinta a misturar, borrifos, névoa, filtro e vidros da cabine.</summary>
        static void RealPaints(Texture2D enamel, Texture2D steel, Texture2D glassy)
        {
            Material t;
            void Tint(float r, float g, float b) => t.SetColor("_BaseColor", new Color(r, g, b));
            var orange = new Color(0.93f, 0.27f, 0.015f);
            foreach (var (name, c) in new[]
            {
                ("Red", Paints.Of(Paints.BaseId(Paints.Red))), ("Yellow", Paints.Of(Paints.BaseId(Paints.Yellow))), ("Blue", Paints.Of(Paints.BaseId(Paints.Blue))),
                ("White", Paints.Of(Paints.BaseId(Paints.White))), ("Black", new Color(0.03f, 0.03f, 0.034f)), ("Orange", orange)
            })
            {
                (t = Coat("RealInk" + name, null, enamel, 1.5f, 0.86f, 0)).Set(relief: 0.12f, dirt: 0.04f, wear: 0.05f, uneven: 0.12f);
                Tint(c.r, c.g, c.b);
            }
            (t = Coat("RealBrass", null, steel, 5, 0.68f, 0.9f)).Set(relief: 0.5f, dirt: 0.15f, wear: 0, uneven: 0.4f);
            Tint(0.8f, 0.56f, 0.2f);

            // Tinta às voltas. Só diz onde está cada coisa: em R o tom, em G e B os fios das cores. A misturadora é que a pinta.
            const int size = 1024;
            float Mix(float a, float b, float x) => Ramp(a, b, x);
            var swirl = Texture("RealSwirl", size, size / 2, false, (x, y) =>
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / (size / 2), warp = (Cloud(u, v, 4, 3, 402) - 0.5f) * 0.12f;
                float s = Cloud(u, v + warp, 2, 5, 401, 9), s2 = Cloud(u, v + warp, 3, 5, 403, 12);
                return new Color(Cloud(u, v, 3, 4, 404, 6), Mix(0.56f, 0.68f, s), Mix(0.57f, 0.7f, s2));
            });
            Readable("RealSwirl");
            (t = Coat("RealSwirl", swirl, enamel, 1.2f, 0.9f, 0)).Set(relief: 0.06f, dirt: 0, wear: 0, uneven: 0.05f);

            // Borda da pintura: de nada, à esquerda, a tudo pintado, à direita, com gotas cada vez mais juntas.
            float Drops(float u, float v, int period, int seed) { var (_, dome, tone) = Cells(u, v, period, seed); return dome * (0.55f + 0.45f * tone); }
            var spray = Texture("RealSpray", 256, 512, false, (x, y) =>
            {
                if (x < 2) return new Color(1, 1, 1, 0);
                if (x > 253) return Color.white;
                float u = x / 255f, v = (y + 0.5f) / 512, n = Mathf.Max(Drops(u * 0.5f, v, 64, 411), Drops(u * 0.5f, v, 30, 412) * 0.9f) * 0.75f + Cloud(u * 0.5f, v, 90, 2, 413) * 0.25f;
                return new Color(1, 1, 1, Mathf.Clamp01(0.5f + (u * 1.15f - 1 + n * 0.95f) * 4));
            });
            WrapU("RealSpray");
            (t = Coat("RealCoat", spray, enamel, 1.5f, 0.9f, 0)).Set(relief: 0.25f, dirt: 0, wear: 0, uneven: 0.12f);
            t.SetFloat("_Cutout", 0.5f);
            Tint(orange.r, orange.g, orange.b);

            // Salpicos secos: muitos em baixo, quase nenhuns em cima.
            var speck = Texture("RealSpeck", size, size, false, (x, y) =>
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size, much = Mathf.Pow(1 - v, 2.1f) * (0.2f + Cloud(u, v, 4, 4, 421) * 0.85f);
                float n = Mathf.Max(Drops(u, v, 230, 422), Mathf.Max(Drops(u, v, 131, 423) * 0.9f, Drops(u, v, 59, 424) * 0.74f));
                float side = Ramp(0, 0.08f, Mathf.Min(u, 1 - u)) * Ramp(0, 0.04f, 1 - v);
                return new Color(1, 1, 1, Mathf.Clamp01(0.5f + (n - 1 + much * side * 0.75f) * 5));
            });
            (t = Coat("RealSpeck", speck, enamel, 1.5f, 0.55f, 0)).Set(relief: 0.3f, dirt: 0.1f, wear: 0, uneven: 0.3f);
            t.SetFloat("_Cutout", 0.5f);
            Tint(0.8f, 0.24f, 0.03f);

            var cloth = Texture("RealFilter", 512, 512, false, (x, y) =>
            {
                float u = (x + 0.5f) / 512, v = (y + 0.5f) / 512, grain = Cloud(u, v, 120, 2, 431) - 0.5f;
                float stain = Ramp(0.25f, 0.95f, 1.15f - new Vector2((u - 0.45f) * 1.7f, (v - 0.36f) * 1.5f).magnitude * 1.25f + (Cloud(u, v, 7, 5, 432) - 0.5f) * 0.9f);
                // Em R a mancha de tinta, em G o grão do pano. A cabine é que a pinta.
                return new Color(stain, 0.5f + grain, 0);
            });
            Readable("RealFilter");
            (t = Coat("RealFilter", cloth, enamel, 4, 0.12f, 0)).Set(relief: 0.8f, dirt: 0.1f, wear: 0, uneven: 0.2f);

            foreach (var (name, c, shine) in new[] { ("RealPane", new Color(0.8f, 0.9f, 0.91f, 0.16f), 1.1f), ("RealStrip", new Color(0.8f, 0.88f, 0.88f, 0.62f), 1.4f) })
            {
                t = Make(name, Shader.Find("Factory/Glass"));
                t.SetColor("_BaseColor", c);
                t.SetColor("_EdgeColor", new Color(0.2f, 0.42f, 0.4f));
                t.SetTexture("_Detail", glassy);
                t.SetFloat("_Relief", 0.02f);
                t.SetFloat("_Density", 0);
                t.SetFloat("_Shine", shine);
            }

            var puff = Texture("RealMist", 128, 128, false, (x, y) =>
            {
                float u = (x + 0.5f) / 128, v = (y + 0.5f) / 128, r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2;
                return new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - r), 1.6f) * (0.55f + 0.45f * Ramp(0.3f, 0.7f, Cloud(u, v, 14, 4, 441))));
            });
            t = Make("RealMist", Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            t.SetTexture("_BaseMap", puff);
            t.SetColor("_BaseColor", Color.white);
            t.SetFloat("_Surface", 1);
            t.SetFloat("_Blend", 0);
            t.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            t.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            t.SetFloat("_ZWrite", 0);
            t.SetOverrideTag("RenderType", "Transparent");
            t.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            t.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10;
        }

        /// <summary>Deixa o jogo ler os pontos da textura.</summary>
        static void Readable(string name)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath($"Assets/Art/Textures/{name}.png");
            imp.isReadable = true;
            imp.sRGBTexture = false;
            imp.SaveAndReimport();
        }

        /// <summary>A textura repete-se para cima, mas não para os lados.</summary>
        static void WrapU(string name)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath($"Assets/Art/Textures/{name}.png");
            imp.wrapModeU = TextureWrapMode.Clamp;
            imp.wrapModeV = TextureWrapMode.Repeat;
            imp.SaveAndReimport();
        }

        /// <summary>
        /// Autocolantes da máquina: à esquerda o triângulo de perigo, em baixo à direita a chapa com as características.
        /// Recebe a posição com a altura de 0 a 1 e a largura de 0 a 2.
        /// </summary>
        static Color Sticker(float u, float v)
        {
            var none = new Color(0.1f, 0.1f, 0.1f, 0);
            var ink = new Color(0.045f, 0.045f, 0.05f, 1);
            if (u < 1)
            {
                // Distância à borda de um triângulo de cantos redondos.
                var p = new Vector2(u - 0.5f, v - 0.36f);
                float d = -99;
                for (int i = 0; i < 3; i++)
                {
                    float a = (-90 + i * 120) * Mathf.Deg2Rad;
                    d = Mathf.Max(d, p.x * Mathf.Cos(a) + p.y * Mathf.Sin(a));
                }
                if (d > 0.27f || p.magnitude > 0.5f) return none;
                var bolt = new[] { new Vector2(0.06f, 0.29f), new Vector2(-0.085f, 0.03f), new Vector2(-0.005f, 0.03f), new Vector2(-0.04f, -0.17f), new Vector2(0.095f, 0.095f), new Vector2(0.015f, 0.095f) };
                bool inside = false;
                for (int i = 0, j = bolt.Length - 1; i < bolt.Length; j = i++)
                    if (bolt[i].y > p.y != bolt[j].y > p.y && p.x < (bolt[j].x - bolt[i].x) * (p.y - bolt[i].y) / (bolt[j].y - bolt[i].y) + bolt[i].x) inside = !inside;
                return inside || (d > 0.205f && d < 0.252f) ? ink : new Color(0.96f, 0.72f, 0.04f, 1);
            }
            float x = u - 1, y = v * 2;
            if (y > 1) return none;
            var metal = new Color(0.66f, 0.67f, 0.68f, 1);
            if (Mathf.Min(x, 1 - x) < 0.015f || Mathf.Min(y, 1 - y) < 0.03f) return ink;
            foreach (float a in new[] { 0.045f, 0.955f }) foreach (float b in new[] { 0.09f, 0.91f }) if (new Vector2(x - a, (y - b) * 0.5f).magnitude < 0.013f) return ink;
            if (y > 0.72f && y < 0.88f && x > 0.08f && x < 0.92f) return Mathf.Repeat(x * 11, 1) < 0.72f && x > 0.12f && x < 0.56f && y > 0.76f && y < 0.84f ? metal : ink;
            // Linhas de letras miúdas: de perto parecem escritas, mas não dizem nada.
            float row = y / 0.105f;
            int line = (int)row;
            if (line < 1 || line > 5 || x < 0.08f || x > 0.92f) return metal;
            float col = x * 46, along = Mathf.Repeat(row, 1);
            bool gap = x > 0.44f && x < 0.5f || Lattice((int)col, line, 46, 8, 331) < 0.2f;
            return !gap && along > 0.3f && along < 0.72f && Mathf.Repeat(col, 1) < 0.7f && Lattice((int)(col * 3), (int)(row * 6), 138, 48, 332) > 0.35f ? ink : metal;
        }

        // ---------- Tela de borracha ----------

        /// <summary>
        /// Tela de borracha com nervuras em V (ver Conceitos/tapete-2-borracha.jpg) e a tinta amarela lascada das calhas.
        /// A textura tem 4 células de comprido, como a da tela lisa. A ponta do V vai à frente.
        /// </summary>
        static void RubberBelts()
        {
            const int w = 1024, h = 4096, ribs = 34;
            const float tall = 5.4f, wide = 0.74f, slope = 0.62f;
            float lean = 1 / Mathf.Sqrt(1 + slope * slope);
            var nicks = Scratches(2048, 300, 61, 1);
            var all = new (Color color, float height, float dust)[w * h];
            System.Threading.Tasks.Parallel.For(0, h, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                    float out_ = Mathf.Abs(u - 0.5f) * wide, step = 4f / ribs;
                    // Distância à nervura mais perto, para a frente (+) ou para trás (-) dela.
                    float along = Mathf.Repeat(v * 4 + out_ * slope + step / 2, step) - step / 2, d = along * lean;
                    float end = out_ - 0.335f, far = end > 0 ? Mathf.Sqrt(d * d + end * end) : Mathf.Abs(d);
                    float wobble = (Cloud(u, v, 60, 2, 401, tall) - 0.5f) * 0.0016f;
                    float rib = 1 - Ramp(0.0052f, 0.0088f, far + wobble), foot = (1 - Ramp(0.0075f, 0.0165f, far)) * (1 - rib);
                    float lip = Ramp(0.0035f, 0.006f, far) * rib;

                    float big = Cloud(u, v, 3, 5, 402, tall) - 0.5f, grain = Cloud(u, v, 340, 2, 403, tall) - 0.5f;
                    float spots = Ramp(0.4f, 0.64f, Cloud(u, v, 80, 4, 404, tall));
                    float rub = At(nicks, Mathf.Repeat(v * 5, 1), u) * (0.3f + 0.7f * spots);
                    // O pó junta-se ao pé das nervuras, do lado de trás, e onde as peças assentam.
                    float middle = 1 - Ramp(0.12f, 0.34f, out_), behind = d < 0 ? 1 - Ramp(0.008f, 0.045f, -d) : 0;
                    float dust = Ramp(0.5f, 0.78f, Cloud(u, v, 7, 6, 405, tall) + middle * 0.1f + behind * 0.12f) * (0.25f + 0.75f * spots);

                    float k = 0.165f + big * 0.06f + grain * 0.05f + rib * 0.075f + lip * 0.035f;
                    var c = new Color(k, k, k * 1.02f);
                    c = Color.Lerp(c, new Color(0.43f, 0.39f, 0.33f), dust * 0.32f * (1 - rib * 0.5f) + lip * spots * 0.16f);
                    c = Color.Lerp(c, new Color(0.42f, 0.41f, 0.39f), rub * 0.3f);
                    c *= 1 - foot * 0.6f;
                    all[y * w + x] = (new Color(c.r, c.g, c.b, 1), grain * 2.2f + big * 2 - rub * 0.8f + rib * 13, Mathf.Clamp01(dust * 0.8f + foot * 0.2f));
                }
            });
            float H(int x, int y) => all[(y + h) % h * w + (x + w) % w].height;
            var skin = Texture("RealBeltRubber", w, h, false, (x, y) => all[y * w + x].color);
            var detail = Texture("RealBeltRubberDetail", w, h, false, (x, y) =>
            {
                var n = new Vector3(H(x - 1, y) - H(x + 1, y), H(x, y - 1) - H(x, y + 1), 5).normalized * 0.5f;
                return new Color(n.x + 0.5f, n.y + 0.5f, all[y * w + x].dust, 0);
            }, linear: true);
            foreach (var name in new[] { "RealBeltRubber", "RealBeltRubberDetail" })
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath($"Assets/Art/Textures/{name}.png");
                imp.maxTextureSize = h;
                imp.SaveAndReimport();
            }
            Coat("RealBeltRubber", skin, detail, 1, 0.36f, 0).Set(relief: 1.2f, dirt: 0.1f, wear: 0, uneven: 0.3f, ownUv: 1);
            var t = Coat("RealChip", null, AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/EnamelDetail.png"), 1.5f, 0.66f, 0);
            t.Set(relief: 0.4f, dirt: 0.22f, wear: 0.9f, uneven: 0.35f);
            t.SetColor("_BaseColor", new Color(0.93f, 0.62f, 0.02f));
            t.SetColor("_WearColor", new Color(0.3f, 0.31f, 0.33f));
            EditorUtility.SetDirty(t);
            // Verde acinzentado das chumaceiras, de ferro fundido pintado.
            t = Coat("RealBearing", null, AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/PaintDetail.png"), 3, 0.55f, 0);
            t.Set(relief: 1.4f, dirt: 0.2f, wear: 0.5f, uneven: 0.4f);
            t.SetColor("_BaseColor", new Color(0.13f, 0.23f, 0.18f));
            EditorUtility.SetDirty(t);
        }

        /// <summary>Cor e pormenor feitos de uma vez, presos um ao outro: cor, altura, sujidade e riscos em cada ponto.</summary>
        static Material Worked(string name, int w, int h, float smooth, float metallic, System.Func<float, float, (Color color, float height, float dirt)> f, float bump = 5)
        {
            var all = new (Color color, float height, float dirt)[w * h];
            System.Threading.Tasks.Parallel.For(0, h, y => { for (int x = 0; x < w; x++) all[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h); });
            float H(int x, int y) => all[(y + h) % h * w + Mathf.Clamp(x, 0, w - 1)].height;
            var skin = Texture(name, w, h, false, (x, y) => all[y * w + x].color);
            var detail = Texture(name + "Detail", w, h, false, (x, y) =>
            {
                var n = new Vector3(H(x - 1, y) - H(x + 1, y), H(x, y - 1) - H(x, y + 1), bump).normalized * 0.5f;
                return new Color(n.x + 0.5f, n.y + 0.5f, Mathf.Clamp01(all[y * w + x].dirt), 0);
            }, linear: true);
            return Coat(name, skin, detail, 1, smooth, metallic);
        }

        /// <summary>Superfícies dos tapetes de rolos, roldanas, lâminas, malha e elos. As de elos têm oito filas, e faixas lisas do lado para as peças pequenas.</summary>
        static void MoreBelts()
        {
            var fine = Scratches(1024, 420, 71, 0.5f);
            var deep = Scratches(1024, 90, 72, 2);
            Color Mix(Color a, Color b, float k) => Color.Lerp(a, b, Mathf.Clamp01(k));
            Color Grey(float k, float warm = 0) => new Color(k * (1 + warm), k, k * (1 - warm), 1);

            // Tubo zincado: riscos a toda a volta, uma costura ao comprido e as tampas escuras nas pontas.
            Worked("RealTube", 1024, 512, 0.66f, 0.9f, (u, v) =>
            {
                float big = Cloud(u, v, 4, 5, 501, 1) - 0.5f, ring = Cloud(u, 0.5f, 420, 2, 502) - 0.5f, grain = Cloud(u, v, 260, 2, 503) - 0.5f;
                float nick = At(deep, u, v) * 0.8f + At(fine, v, u) * 0.5f;
                float seam = 1 - Ramp(0.002f, 0.008f, Mathf.Abs(v - 0.5f)), stain = Ramp(0.55f, 0.75f, Cloud(u, v, 6, 5, 504));
                float cap = 1 - Ramp(0.028f, 0.032f, Mathf.Min(u, 1 - u)), k = 0.92f + big * 0.2f + ring * 0.06f + grain * 0.05f - nick * 0.16f - seam * 0.2f - stain * 0.1f;
                return (Mix(Grey(k, -0.012f), new Color(0.3f, 0.3f, 0.305f), cap), ring * 1.3f + grain - nick * 1.8f + seam * 1.5f, stain * 0.4f + 0.2f);
            }).Set(relief: 0.55f, dirt: 0.12f, wear: 0, uneven: 0.3f, ownUv: 1);

            // Rodinha: do meio de uma face ao meio da outra, com o rolamento, a face moldada e o piso gasto.
            Worked("RealWheel", 512, 512, 0.46f, 0, (u, v) =>
            {
                float from = Mathf.Min(u, 1 - u), big = Cloud(u, v, 5, 5, 511) - 0.5f, grain = Cloud(u, v, 120, 2, 512) - 0.5f;
                bool tread = from > 0.3f;
                float worn = tread ? Ramp(0.42f, 0.7f, Cloud(u, v, 5, 6, 513) + (1 - Ramp(0, 0.16f, 0.5f - from)) * 0.14f) : Ramp(0.55f, 0.8f, Cloud(u, v, 7, 5, 514));
                float line = 1 - Ramp(0.002f, 0.008f, 0.5f - from), groove = !tread && from > 0.12f ? 1 - Ramp(0.004f, 0.014f, Mathf.Abs(from - 0.2f)) : 0;
                // Quatro marcas de molde em cada face: por elas vê-se a roda a rodar.
                float mark = !tread && from > 0.215f && from < 0.275f && Mathf.Repeat(v * 4, 1) < 0.22f ? 1 : 0;
                var c = new Color(0.93f, 0.33f, 0.035f) * (1 + big * 0.3f + grain * 0.1f - mark * 0.3f - groove * 0.45f);
                c = Mix(c, new Color(0.2f, 0.13f, 0.1f), worn * 0.55f + line * 0.3f);
                // Rolamento: anel de aço, vedante escuro e anel de dentro.
                if (from < 0.12f) c = from > 0.085f ? Grey(0.62f + grain * 0.2f) : from > 0.035f ? Grey(0.085f + grain * 0.04f) : Grey(0.55f);
                float edge = 1 - Ramp(0.002f, 0.01f, Mathf.Min(Mathf.Abs(from - 0.12f), Mathf.Abs(from - 0.085f)));
                c *= 1 - edge * 0.45f;
                return (new Color(c.r, c.g, c.b, 1), grain * 0.8f + big - groove * 3 + mark * 3 - edge * 2, worn * 0.4f);
            }).Set(relief: 0.6f, dirt: 0.1f, wear: 0, uneven: 0.3f, ownUv: 1);

            // Lâminas de aço riscadas. Até 0.88 a chapa, até 0.97 o aço oleoso da corrente, e o resto liso.
            Worked("RealSlat", 1024, 1024, 0.6f, 0.82f, (u, v) =>
            {
                float row = Mathf.Floor(v * 8), f = Mathf.Repeat(v * 8, 1), tone = (At(deep, 0.3f, (row + 0.5f) / 8) + Cloud((row + 0.5f) / 8, 0.5f, 8, 1, 521)) - 0.5f;
                if (u > 0.97f) return (Grey(0.42f), 0, 0.3f);
                float grain = Cloud(u, v, 300, 2, 522) - 0.5f;
                if (u > 0.88f)
                {
                    float oil = Cloud(u, v, 40, 4, 523);
                    return (Mix(Grey(0.34f + grain * 0.14f, 0.02f), new Color(0.11f, 0.085f, 0.06f), Ramp(0.42f, 0.66f, oil)), grain + oil * 3, oil * 0.5f);
                }
                float x = u / 0.88f, big = Cloud(u, v, 3, 5, 524, 2.4f) - 0.5f, brushed = Cloud(u, v, 6, 5, 525, 40) - 0.5f;
                float nick = At(fine, Mathf.Repeat(u * 1.7f + row * 0.37f, 1), v) + At(deep, v, Mathf.Repeat(u * 1.3f + row * 0.21f, 1)) * 0.8f;
                float edge = 1 - Ramp(0.03f, 0.16f, Mathf.Min(Mathf.Min(f, 1 - f), Mathf.Min(x, 1 - x) * 5));
                float spot = Ramp(0.58f, 0.8f, Cloud(u, v, 9, 6, 526)), rust = spot * (0.25f + edge);
                float shine = 1 - Ramp(0.1f, 0.42f, Mathf.Abs(x - 0.5f));
                float k = 0.47f + tone * 0.08f + big * 0.2f + brushed * 0.1f + grain * 0.05f + shine * 0.07f + nick * 0.2f - edge * 0.08f;
                return (Mix(Grey(k, 0.012f), new Color(0.25f, 0.15f, 0.09f), rust * 0.45f), brushed * 1.4f + grain - nick * 1.8f + spot * 0.6f, spot * 0.5f + edge * 0.3f);
            }).Set(relief: 0.6f, dirt: 0.2f, wear: 0, uneven: 0.45f, ownUv: 1);

            // Elos de plástico azul: peças desencontradas de fila para fila, com a dobradiça à vista nas juntas.
            Worked("RealLink", 1024, 1024, 0.46f, 0, (u, v) =>
            {
                var blue = new Color(0.03f, 0.27f, 0.72f);
                if (u > 0.94f) return (new Color(blue.r * 0.92f, blue.g * 0.92f, blue.b * 0.92f, 1), 0, 0.2f);
                float x = u / 0.94f, row = Mathf.Floor(v * 8), f = Mathf.Repeat(v * 8, 1);
                // Medidas em milésimos: a fila tem 740 de largo e 83 de fundo.
                const float wide = 740f / 7;
                float mm = x * 740, b = mm + (row % 2) * wide / 2, piece = Mathf.Floor(b / wide), ix = Mathf.Repeat(b, wide), iy = f * 83.3f;
                float gap = Mathf.Min(ix, wide - ix), across = Mathf.Min(iy, 83.3f - iy);
                // Junta entre filas, com um degrau de cada lado do elo, e as janelas por onde se vê o varão.
                float notch = Mathf.Min(Mathf.Abs(ix - wide * 0.24f), Mathf.Abs(ix - wide * 0.76f));
                float window = notch < 8 && across < 8.5f ? 1 : 0, rim = notch < 10.5f && across < 11 ? 1 - window : 0;
                float joint = 1 - Ramp(0.8f, 1.8f, gap), seam = 1 - Ramp(0.8f, 2.2f, across);
                float big = Cloud(u, v, 5, 5, 531) - 0.5f, grain = Cloud(u, v, 330, 2, 532) - 0.5f, tone = Cloud(Mathf.Repeat((piece * 3 + row * 5 + 0.5f) / 64, 1), 0.5f, 64, 1, 533) - 0.5f;
                float nick = At(fine, Mathf.Repeat(u * 1.9f, 1), v) * 0.7f + At(deep, v, u) * 0.7f, dust = Ramp(0.5f, 0.75f, Cloud(u, v, 8, 5, 534));
                var c = blue * (1 + tone * 0.22f + big * 0.2f + grain * 0.1f);
                c = Mix(c, new Color(0.3f, 0.43f, 0.75f), nick * 0.3f + dust * 0.1f + rim * 0.12f);
                c *= 1 - Mathf.Max(joint, seam) * 0.72f;
                // Dentro da janela vê-se o varão de aço, com sombra dos lados.
                if (window > 0) c = Mathf.Abs(across) < 3.2f ? Grey(0.36f) : new Color(0.004f, 0.018f, 0.07f);
                return (new Color(c.r, c.g, c.b, 1), grain * 0.7f - joint * 4 - seam * 4 - window * 7 - nick + rim, dust * 0.5f);
            }).Set(relief: 0.7f, dirt: 0.1f, wear: 0, uneven: 0.3f, ownUv: 1);

            // Rede: arames ondulados presos nos varões, com as cores do calor. Entre eles a textura é transparente.
            Color Heat(float u, float v, float k)
            {
                float a = Cloud(u, v, 4, 4, 541), b = Cloud(u, v, 5, 4, 542);
                var c = Grey(k, 0.02f);
                c = Mix(c, new Color(0.66f, 0.5f, 0.3f) * (k / 0.6f), Ramp(0.55f, 0.72f, a) * 0.5f);
                c = Mix(c, new Color(0.42f, 0.48f, 0.64f) * (k / 0.6f), Ramp(0.58f, 0.74f, b) * 0.5f);
                return new Color(c.r, c.g, c.b, 1);
            }
            var net = Worked("RealMesh", 2048, 1024, 0.66f, 0.85f, (u, v) =>
            {
                float grain = Cloud(u, v, 300, 2, 543) - 0.5f;
                if (u > 0.9f) return (u > 0.97f ? Grey(0.55f + grain * 0.1f) : Heat(Mathf.Repeat(u * 7, 1), v, 0.62f + grain * 0.16f), grain, 0.25f);
                // 36 arames em 660 milésimos; cada um ondula, e os pares abrem e fecham entre dois varões.
                const int wires = 36;
                float x = u / 0.9f * wires, best = 9;
                for (int i = Mathf.FloorToInt(x) - 1; i <= Mathf.FloorToInt(x) + 1; i++)
                {
                    float sway = Mathf.Sin(v * 8 * Mathf.PI * 2) * 0.3f * ((i & 1) == 0 ? 1 : -1);
                    best = Mathf.Min(best, Mathf.Abs(x - i - 0.5f - sway));
                }
                float r = best / 0.15f;
                var c = Heat(u, v, 0.7f + grain * 0.14f) * (1 - Mathf.Clamp01(r) * 0.4f);
                return (new Color(c.r, c.g, c.b, 1 - Ramp(0.86f, 1.14f, r)), Mathf.Sqrt(Mathf.Max(0, 1 - r * r)) * 9, 0.2f);
            });
            net.Set(relief: 0.9f, dirt: 0.08f, wear: 0, uneven: 0.3f, ownUv: 1);
            net.SetFloat("_Cutout", 0.4f);
            var holes = (TextureImporter)AssetImporter.GetAtPath("Assets/Art/Textures/RealMesh.png");
            holes.alphaIsTransparency = true;
            // Ao longe a rede continua com os mesmos buracos, em vez de se desfazer.
            holes.mipMapsPreserveCoverage = true;
            holes.alphaTestReferenceValue = 0.4f;
            holes.SaveAndReimport();
            EditorUtility.SetDirty(net);

            // Inox escovado das calhas da malha e dos elos.
            var t = Coat("RealInox", null, AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/SteelDetail.png"), 1.3f, 0.66f, 0.88f);
            t.Set(relief: 0.3f, dirt: 0.1f, wear: 0.15f, uneven: 0.3f);
            t.SetColor("_BaseColor", new Color(0.72f, 0.715f, 0.7f));
            EditorUtility.SetDirty(t);
        }

        /// <summary>Decoração: folha dos sinais, placa furada, e as marcas de pneus e de óleo no chão.</summary>
        static void Decor()
        {
            Texture2D Map(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/Textures/{name}.png");
            var paint = Map("PhotoPaintDetail") ? Map("PhotoPaintDetail") : Map("PaintDetail");
            if (File.Exists("Fotos/sinais.png"))
            {
                const string path = "Assets/Art/Textures/RealSigns.png";
                File.Copy("Fotos/sinais.png", path, true);
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.filterMode = FilterMode.Trilinear;
                imp.anisoLevel = 8;
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.SaveAndReimport();
                var s = Coat("RealSigns", Map("RealSigns"), paint, 0.9f, 0.62f, 0);
                s.Set(relief: 0.2f, dirt: 0.14f, wear: 0, uneven: 0.2f);
                s.SetFloat("_Cutout", 0.5f);
                EditorUtility.SetDirty(s);
            }
            // Oito furos de lado em 304 milímetros. Cada um tem a borda de baixo clara, que é onde a chapa apanha a luz.
            var holes = Texture("RealPeg", 1024, 1024, false, (x, y) =>
            {
                float u = (x % 128 + 0.5f) / 128 - 0.5f, v = (y % 128 + 0.5f) / 128 - 0.5f, r = Mathf.Sqrt(u * u + v * v);
                float hole = 1 - Ramp(0.168f, 0.184f, r), lip = Ramp(0.15f, 0.184f, r) * (1 - Ramp(0.19f, 0.215f, r)) * Mathf.Clamp01(-v * 5);
                float k = Mathf.Lerp(0.9f + lip * 0.1f, 0.035f + 0.1f * Mathf.Clamp01(-v * 4) * Ramp(0.1f, 0.17f, r), hole);
                return new Color(k, k, k, 1);
            });
            var m = Coat("RealPeg", holes, paint, 0.7f, 0.6f, 0);
            m.Set(relief: 0.25f, dirt: 0.12f, wear: 0.4f, uneven: 0.2f);
            m.SetTextureScale("_BaseMap", Vector2.one / 0.304f);
            m.SetColor("_BaseColor", new Color(0.25f, 0.33f, 0.4f));
            EditorUtility.SetDirty(m);

            // Rasto de borracha: um metro de comprido em v, a largura do pneu em u.
            var tyre = Texture("RealTyre", 256, 1024, false, (x, y) =>
            {
                float u = (x + 0.5f) / 256, v = (y + 0.5f) / 1024, side = Mathf.Abs(u - 0.5f) * 2;
                // Blocos em espinha, com a ranhura do meio e a borda que carrega mais.
                float lug = Mathf.Repeat(v * 22 + side * 1.5f + (u > 0.5f ? 0.5f : 0), 1);
                float tread = Mathf.Lerp(0.5f, 1, Ramp(0, 0.1f, lug) * (1 - Ramp(0.7f, 0.82f, lug)));
                float edge = 1 - Ramp(0.82f, 0.99f, side + (Cloud(u, v, 24, 3, 971) - 0.5f) * 0.22f);
                float worn = Ramp(0.22f, 0.72f, Cloud(u, v, 5, 5, 972)), grain = Ramp(0.28f, 0.62f, Cloud(u, v, 90, 2, 973));
                float streak = 0.6f + 0.4f * Cloud(u, 0.5f, 40, 2, 974);
                float a = edge * tread * streak * (0.3f + worn * 0.7f) * (0.45f + grain * 0.55f) * (0.8f + 0.2f * Ramp(0.4f, 0.8f, side)) * (side < 0.05f ? 0.5f : 1);
                return new Color(0.085f, 0.082f, 0.08f, a * 0.86f);
            });
            // Óleo: à esquerda o velho, que entrou no betão; à direita o fresco, com as cores na borda.
            var oil = Texture("RealOil", 1024, 512, false, (x, y) =>
            {
                bool fresh = x >= 512;
                float u = (x % 512 + 0.5f) / 512, v = (y + 0.5f) / 512, dx = u - 0.5f, dy = v - 0.5f;
                int seed = fresh ? 981 : 991;
                float r = Mathf.Sqrt(dx * dx + dy * dy) * 2 + (Cloud(u, v, fresh ? 4 : 3, fresh ? 3 : 5, seed) - 0.5f) * (fresh ? 0.95f : 0.7f);
                if (!fresh)
                {
                    float body = 1 - Ramp(0.3f, 0.74f, r), halo = 1 - Ramp(0.55f, 0.86f, r), rim = Ramp(0.4f, 0.52f, r) * (1 - Ramp(0.52f, 0.68f, r));
                    float a = halo * 0.3f + body * 0.6f + rim * 0.2f;
                    a *= 0.62f + 0.5f * Cloud(u, v, 14, 4, 993);
                    a *= 1 - Ramp(0.84f, 0.98f, Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) * 2);
                    return new Color(0.16f, 0.135f, 0.11f, Mathf.Clamp01(a));
                }
                float pool = 1 - Ramp(0.44f, 0.465f, r), film = Ramp(0.36f, 0.45f, r) * (1 - Ramp(0.5f, 0.66f, r));
                var rainbow = Color.HSVToRGB(Mathf.Repeat(r * 5.5f + Cloud(u, v, 6, 2, 985) * 0.4f, 1), 0.5f, 0.5f);
                var c = Color.Lerp(new Color(0.045f, 0.036f, 0.028f), rainbow, film * 0.75f);
                c.a = Mathf.Max(pool * 0.93f, film * 0.5f) * (1 - Ramp(0.88f, 0.99f, Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) * 2));
                return c;
            });
            foreach (var (name, map) in new[] { ("RealTyre", tyre), ("RealOil", oil) })
            {
                m = Make(name, Own("Mark"));
                m.SetTexture("_BaseMap", map);
                m.SetFloat("_Smoothness", name == "RealTyre" ? 0.34f : 0.42f);
                EditorUtility.SetDirty(m);
            }
            foreach (string name in new[] { "RealTyre", "RealOil" })
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath($"Assets/Art/Textures/{name}.png");
                imp.alphaIsTransparency = true;
                if (name == "RealOil") imp.wrapMode = TextureWrapMode.Clamp;
                imp.SaveAndReimport();
            }
        }

        /// <summary>Brocas: aço escurecido, com o brilho da retificação nas pontas, nas guias e nos dentes.</summary>
        static void Bits()
        {
            var detail = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/SteelDetail.png");
            var dark = Coat("RealBitDark", null, detail, 6, 0.8f, 0.9f);
            dark.Set(relief: 0.15f, dirt: 0.04f, wear: 0.15f, uneven: 0.2f);
            dark.SetColor("_BaseColor", new Color(0.3f, 0.3f, 0.32f));
            EditorUtility.SetDirty(dark);
            var ground = Coat("RealBitGround", null, detail, 8, 0.86f, 1);
            ground.Set(relief: 0.12f, dirt: 0.02f, wear: 0.05f, uneven: 0.15f);
            ground.SetColor("_BaseColor", new Color(0.8f, 0.79f, 0.77f));
            EditorUtility.SetDirty(ground);
        }

        /// <summary>Só as brocas e o executável.</summary>
        public static void BitsAndBuild()
        {
            Bits();
            AssetDatabase.SaveAssets();
            BuildWindows();
        }

        /// <summary>Só a decoração e o executável.</summary>
        public static void DecorAndBuild()
        {
            Decor();
            AssetDatabase.SaveAssets();
            BuildWindows();
        }

        /// <summary>Só os tapetes de rolos, roldanas, lâminas, malha e elos, e o executável.</summary>
        public static void MoreBeltsAndBuild()
        {
            MoreBelts();
            AssetDatabase.SaveAssets();
            BuildWindows();
        }

        /// <summary>Só a tela de borracha e o executável.</summary>
        public static void RubberBeltsAndBuild()
        {
            RubberBelts();
            AssetDatabase.SaveAssets();
            BuildWindows();
        }

        /// <summary>Só o tapete realista e o executável.</summary>
        public static void RealBeltsAndBuild()
        {
            foreach (var d in new[] { "Assets/Art/Textures", "Assets/Resources/Mats" }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();
            RealBelts();
            AssetDatabase.SaveAssets();
            BuildWindows();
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
            if (report.summary.result == BuildResult.Succeeded)
            {
                string folder = Path.GetDirectoryName(report.summary.outputPath);
                File.WriteAllText(Path.Combine(folder, "Ver tapetes.bat"), "@echo off\r\nstart \"\" \"%~dp0Factory.exe\" -tapetes\r\n");
                File.WriteAllText(Path.Combine(folder, "Ver elevador.bat"), "@echo off\r\nstart \"\" \"%~dp0Factory.exe\" -elevador\r\n");
                File.WriteAllText(Path.Combine(folder, "Ver materiais.bat"), "@echo off\r\nstart \"\" \"%~dp0Factory.exe\" -materiais\r\n");
                File.WriteAllText(Path.Combine(folder, "Ver chao.bat"), "@echo off\r\nstart \"\" \"%~dp0Factory.exe\" -chao\r\n");
                File.WriteAllText(Path.Combine(folder, "Ver tapete realista.bat"), "@echo off\r\nstart \"\" \"%~dp0Factory.exe\" -tapete-real\r\n");
            }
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
