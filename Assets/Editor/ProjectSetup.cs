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
            var wood = Texture("Wood", 256, 256, false, (x, y) => Wood(x, y, new Color(0.60f, 0.39f, 0.20f), new Color(0.76f, 0.53f, 0.30f)));
            var cut = Texture("WoodCut", 256, 256, false, (x, y) => Wood(x, y, new Color(0.70f, 0.52f, 0.32f), new Color(0.82f, 0.65f, 0.43f)));
            var belt = Texture("Belt", 128, 128, false, Belt);
            var floor = Texture("Floor", 512, 512, false, Floor);

            Lit("Matte", palette, 0.22f, 0);
            Lit("Metal", palette, 0.62f, 0.75f);
            var glow = Lit("Glow", palette, 0.3f, 0);
            glow.EnableKeyword("_EMISSION");
            glow.SetTexture("_EmissionMap", palette);
            glow.SetColor("_EmissionColor", Color.white * 2.1f);
            glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            Lit("Wood", wood, 0.28f, 0);
            Lit("WoodCut", cut, 0.2f, 0);
            Lit("Paint", null, 0.45f, 0);
            Lit("Belt", belt, 0.25f, 0);
            Lit("Floor", floor, 0.3f, 0);
            Lit("Iron", Texture("Iron", 256, 256, false, (x, y) => Iron(x, y, new Color(0.30f, 0.31f, 0.33f), 0.10f)), 0.45f, 0.85f);
            Lit("IronCut", Texture("IronCut", 256, 256, false, (x, y) => Iron(x, y, new Color(0.62f, 0.64f, 0.67f), 0.14f)), 0.68f, 0.9f);
            Lit("Sand", Texture("Sand", 256, 256, false, Sand), 0.08f, 0);
            var glass = Lit("Glass", null, 0.96f, 0);
            Transparent(glass, CullMode.Back);
            glass.SetColor("_BaseColor", new Color(0.62f, 0.86f, 0.88f, 0.34f));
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

        static Material Lit(string name, Texture2D tex, float smooth, float metallic)
        {
            string path = $"Assets/Resources/Mats/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metallic);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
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

        static Color Iron(int x, int y, Color c, float depth)
        {
            float n = (Mathf.PerlinNoise(x * 0.03f, y * 0.9f) - 0.5f) * depth + (Mathf.PerlinNoise(x * 0.02f + 40, y * 0.02f) - 0.5f) * depth;
            return new Color(c.r + n, c.g + n, c.b + n);
        }

        static Color Sand(int x, int y)
        {
            float n = (Mathf.PerlinNoise(x * 0.8f, y * 0.8f) - 0.5f) * 0.16f + (Mathf.PerlinNoise(x * 0.05f, y * 0.05f) - 0.5f) * 0.12f;
            return new Color(0.86f + n, 0.74f + n, 0.50f + n);
        }

        static Texture2D Texture(string name, int w, int h, bool point, System.Func<int, int, Color> f)
        {
            string path = $"Assets/Art/Textures/{name}.png";
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) t.SetPixel(x, y, f(x, y));
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.filterMode = point ? FilterMode.Point : FilterMode.Trilinear;
            imp.mipmapEnabled = !point;
            imp.anisoLevel = point ? 0 : 8;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.textureCompression = point ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Color Wood(int x, int y, Color dark, Color light)
        {
            float u = x / 256f, v = y / 256f;
            float warp = Mathf.PerlinNoise(u * 2.2f, v * 2.2f + 9) * 1.6f;
            float ring = Mathf.Sin((v * 9 + warp) * Mathf.PI * 2) * 0.5f + 0.5f;
            float fine = Mathf.PerlinNoise(u * 7, v * 110);
            return Color.Lerp(dark, light, Mathf.Clamp01(ring * 0.5f + fine * 0.55f));
        }

        static Color Belt(int x, int y)
        {
            float u = x / 128f, v = y / 128f;
            float c = Mathf.Repeat((v - (0.5f - Mathf.Abs(u - 0.5f)) * 0.7f) * 2, 1);
            bool chevron = c < 0.17f && u > 0.14f && u < 0.86f;
            float n = Mathf.PerlinNoise(x * 0.35f, y * 0.35f) * 0.03f;
            var b = chevron ? new Color(0.42f, 0.44f, 0.47f) : new Color(0.15f, 0.16f, 0.18f);
            return b + new Color(n, n, n);
        }

        static Color Floor(int x, int y)
        {
            float n = Mathf.PerlinNoise(x * 0.012f, y * 0.012f) * 0.05f + Mathf.PerlinNoise(x * 0.11f, y * 0.11f) * 0.035f;
            float v = 0.50f + n;
            int gx = x % 256, gy = y % 256;
            bool slab = x < 3 || y < 3 || x > 509 || y > 509;
            bool cell = gx < 2 || gy < 2 || gx > 254 || gy > 254;
            if (slab) v -= 0.17f; else if (cell) v -= 0.07f;
            return new Color(v, v * 0.985f, v * 0.95f);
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
