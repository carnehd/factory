using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Luz da zona de testes: a de agora, a nova, e um painel para afinar a nova. A nova tira luz geral, que vem de todo
    /// o lado e apaga as sombras, e põe-na em candeeiros no teto que fazem sombra debaixo das coisas.
    /// </summary>
    public sealed class LightBench
    {
        /// <summary>Tudo o que se pode afinar. Em percentagem, menos a cor, que vai de fria a quente.</summary>
        [Serializable]
        public sealed class Look
        {
            public float ambient, sun, lamps, shadow, corner, reach, floor, exposure, contrast, colour, warm;
            /// <summary>Quanto o chão se aproxima de um betão claro e liso. A zero é o chão como sempre foi.</summary>
            public float pale;
            /// <summary>Brilho dos metais e da tinta, em pontos acima ou abaixo do que os materiais trazem. A zero ficam como são.</summary>
            public float metal, paint;
            public Look Copy() => (Look)MemberwiseClone();
        }

        /// <summary>A luz que o mapa tinha, com os mesmos números.</summary>
        public static readonly Look Now = new Look { ambient = 100, sun = 100, lamps = 0, shadow = 75, corner = 40, reach = 30, floor = 100, exposure = 50, contrast = 12, colour = 97, warm = 0 };
        /// <summary>A luz nova, com os números que o utilizador escolheu e aprovou nas barras em 2026-12-20.</summary>
        public static readonly Look Fresh = new Look { ambient = 42, sun = 95, lamps = 55, shadow = 95, corner = 130, reach = 70, floor = 22, exposure = 64, contrast = 16, colour = 111, warm = 2 };

        /// <summary>Luz de pavilhão com claraboias, como na fotografia que o utilizador deu como alvo em 2026-12-28: muita luz espalhada, sombras claras e esbatidas.</summary>
        public static readonly Look Photo = new Look { ambient = 65, sun = 45, lamps = 75, shadow = 80, corner = 125, reach = 45, floor = 60, exposure = 55, contrast = 8, colour = 105, warm = -5, pale = 70 };

        static readonly (string name, float min, float max, string unit, Func<Look, float> get, Action<Look, float> set)[] parts =
        {
            ("Luz geral", 0, 150, "%", l => l.ambient, (l, v) => l.ambient = v),
            ("Sol das janelas", 0, 250, "%", l => l.sun, (l, v) => l.sun = v),
            ("Candeeiros do teto", 0, 200, "%", l => l.lamps, (l, v) => l.lamps = v),
            ("Cor da luz: fria ou quente", -50, 50, "", l => l.warm, (l, v) => l.warm = v),
            ("Força das sombras", 0, 100, "%", l => l.shadow, (l, v) => l.shadow = v),
            ("Escuro nos cantos", 0, 300, "%", l => l.corner, (l, v) => l.corner = v),
            ("Tamanho do escuro nos cantos", 5, 150, " cm", l => l.reach, (l, v) => l.reach = v),
            ("Reflexo do chão", 0, 200, "%", l => l.floor, (l, v) => l.floor = v),
            ("Chão claro e liso", 0, 100, "%", l => l.pale, (l, v) => l.pale = v),
            ("Brilho dos metais", 20, 130, "%", l => 100 + l.metal, (l, v) => l.metal = v - 100),
            ("Brilho da tinta", 40, 120, "%", l => 100 + l.paint, (l, v) => l.paint = v - 100),
            ("Claridade", 0, 100, "%", l => l.exposure, (l, v) => l.exposure = v),
            ("Contraste", -20, 60, "", l => l.contrast, (l, v) => l.contrast = v),
            ("Força das cores", 50, 130, "%", l => l.colour, (l, v) => l.colour = v)
        };

        const float High = 6.3f;
        readonly Light[] lamps;
        readonly ColorAdjustments tone;
        readonly Material floor;
        readonly float gloss;
        /// <summary>Relevo, pneus, óleo e tons largos do chão, como vieram.</summary>
        Vector4 worn;
        readonly string file;
        readonly Action again, shown;
        readonly List<Action> sync = new List<Action>();
        readonly List<Button> buttons = new List<Button>();
        VisualElement panel;
        Button open;
        float wait = -1, save = -1;

        /// <summary>Os números da luz nova, como estão agora.</summary>
        public Look Mine { get; private set; } = Fresh.Copy();
        public bool New { get; private set; }
        public bool Open { get; private set; }

        /// <param name="ground">O chão que reflete.</param>
        /// <param name="file">Onde ficam as afinações, ou null para não guardar.</param>
        /// <param name="again">Volta a fotografar a sala, para os metais refletirem a luz nova.</param>
        /// <param name="shown">O painel abriu ou fechou.</param>
        public LightBench(Transform props, Rect room, GameObject ground, string file, Action again, Action shown)
        {
            (this.file, this.again, this.shown) = (file, again, shown);
            var v = new GameObject("Cor da imagem").AddComponent<Volume>();
            v.transform.SetParent(props, false);
            v.isGlobal = true;
            v.priority = 10;
            tone = v.profile.Add<ColorAdjustments>(true);

            // Cópia só deste mapa, para o chão do jogo ficar como está.
            foreach (var r in ground.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.sharedMaterial || !r.sharedMaterial.HasProperty("_Mirror")) continue;
                if (!floor)
                {
                    (floor, gloss) = (new Material(r.sharedMaterial), r.sharedMaterial.GetFloat("_Mirror"));
                    worn = new Vector4(floor.GetFloat("_Relief"), floor.GetFloat("_Tyres"), floor.GetFloat("_Stains"), floor.GetFloat("_Vary"));
                }
                r.sharedMaterial = floor;
            }

            const int nx = 2, nz = 3;
            lamps = new Light[nx * nz];
            for (int i = 0; i < lamps.Length; i++)
            {
                var l = lamps[i] = new GameObject("Candeeiro").AddComponent<Light>();
                l.transform.SetParent(props, false);
                l.transform.localPosition = new Vector3(room.xMin + room.width * (i % nx + 0.5f) / nx, High, room.yMin + room.height * (i / nx + 0.5f) / nz);
                l.transform.localRotation = Quaternion.Euler(90, 0, 0);
                (l.type, l.range, l.spotAngle, l.innerSpotAngle) = (LightType.Spot, 12, 116, 58);
                l.shadows = LightShadows.Soft;
                l.shadowNearPlane = 0.3f;
                l.enabled = false;
                var more = l.GetUniversalAdditionalLightData();
                (more.customShadowLayers, more.shadowRenderingLayers) = (true, Big);
                // Com seis, as sombras de alta qualidade custavam o dobro e não se distinguiam destas.
                more.softShadowQuality = SoftShadowQuality.Low;
            }
            Load();
            Use(false);
        }

        bool overhead;

        /// <summary>
        /// Com a luz a pique, quanto do clarão direto dela se tira aos materiais. Quem olha de cima via cada face de cima a
        /// branco, chão incluído; o reflexo das lâmpadas continua, que vem da fotografia da sala.
        /// </summary>
        public static float Matte = 1;

        /// <summary>
        /// Pavilhão iluminado por lâmpadas compridas no teto: a luz que faz sombra vem de cima, a direito, e os focos só dão
        /// luz à volta. Sem isto as sombras caem na diagonal, do sol das janelas e dos focos largos. Chama-se antes de BuildUi.
        /// </summary>
        public void Overhead()
        {
            overhead = true;
            foreach (var l in lamps) l.shadows = LightShadows.None;
            // Quase a pique: um nadinha de lado, para as faces de pé não ficarem sem luz nenhuma.
            if (RenderSettings.sun) RenderSettings.sun.transform.rotation = Quaternion.Euler(86, 20, 0);
        }

        /// <summary>Marca do que faz sombra com os candeeiros.</summary>
        const uint Big = 1u << 8;

        /// <summary>
        /// Só as peças grandes fazem sombra com os candeeiros: cada um desenha tudo outra vez, e os parafusos e os fios
        /// custavam sem se notarem. O sol continua a apanhar tudo.
        /// </summary>
        public static void Casters(Transform stage, float least)
        {
            foreach (var r in stage.GetComponentsInChildren<MeshRenderer>(true))
            {
                var s = r.bounds.size;
                // Interessa o tamanho visto de cima, que é de onde vem a luz.
                bool big = r.shadowCastingMode != ShadowCastingMode.Off && Mathf.Min(Mathf.Max(s.x, s.z), Mathf.Max(Mathf.Min(s.x, s.z), s.y) * 4) >= least;
                r.renderingLayerMask = big ? r.renderingLayerMask | Big : r.renderingLayerMask & ~Big;
            }
        }

        void Load()
        {
            if (file == null || !File.Exists(file)) return;
            try { Mine = JsonUtility.FromJson<Look>(File.ReadAllText(file)) ?? Fresh.Copy(); }
            catch (Exception e) { Debug.LogWarning("Não consegui ler a luz guardada: " + e.Message); }
            foreach (var p in parts) p.set(Mine, Mathf.Clamp(p.get(Mine), p.min, p.max));
        }

        /// <summary>Troca entre a luz de agora e a nova.</summary>
        public void Use(bool fresh)
        {
            New = fresh;
            for (int i = 0; i < buttons.Count; i++) buttons[i].EnableInClassList("on", i == 1 == fresh);
            Apply();
        }

        /// <summary>Volta aos números com que a luz nova começou.</summary>
        public void Reset() => Set(Fresh);

        public void Set(Look look)
        {
            Mine = look.Copy();
            Changed();
        }

        void Changed()
        {
            foreach (var s in sync) s();
            save = 0.5f;
            Use(true);
        }

        void Apply()
        {
            var l = New ? Mine : Now;
            float a = l.ambient / 100, w = l.warm / 100;
            var tint = new Color(1 + w * 0.3f, 1, 1 - w * 0.6f);
            RenderSettings.ambientSkyColor = new Color(1, 1.02f, 1.05f) * a;
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.59f, 0.6f) * a;
            RenderSettings.ambientGroundColor = new Color(0.26f, 0.25f, 0.24f) * a;
            var sun = RenderSettings.sun;
            if (sun) (sun.color, sun.intensity, sun.shadowStrength) = (new Color(1, 0.975f, 0.94f) * tint, 1.3f * l.sun / 100, l.shadow / 100);
            if (sun) sun.GetUniversalAdditionalLightData().softShadowQuality = New ? SoftShadowQuality.High : SoftShadowQuality.UsePipelineSettings;
            foreach (var lamp in lamps)
            {
                lamp.enabled = l.lamps > 0;
                (lamp.color, lamp.intensity, lamp.shadowStrength) = (new Color(1, 0.96f, 0.9f) * tint, 60 * l.lamps / 100, l.shadow / 100);
            }
            Corners(l.corner / 100, l.reach / 100, Smooth);
            if (floor) floor.SetFloat("_Mirror", gloss * l.floor / 100);
            if (floor && floor.HasProperty("_Plain"))
            {
                // Mais claro é também mais limpo e mais liso: menos relevo, menos pneus e menos óleo.
                float p = l.pale / 100, keep = 1 - 0.7f * p;
                var plain = floor.GetColor("_Plain");
                plain.a = 0.85f * p;
                floor.SetColor("_Plain", plain);
                floor.SetFloat("_Relief", worn.x * keep);
                floor.SetFloat("_Tyres", worn.y * keep);
                floor.SetFloat("_Stains", worn.z * keep);
                // Num chão claro as nuvens largas notam-se mais.
                floor.SetFloat("_Vary", worn.w * keep);
            }
            Shader.SetGlobalFloat("_SunMatte", overhead && New ? Matte : 0);
            Shader.SetGlobalFloat("_GlossMetal", New ? l.metal / 100 : 0);
            Shader.SetGlobalFloat("_GlossPaint", New ? l.paint / 100 : 0);
            tone.postExposure.value = (l.exposure - 50) / 50 + 0.05f;
            tone.contrast.value = l.contrast;
            tone.saturation.value = l.colour - 100;
            wait = 0.25f;
        }

        /// <summary>
        /// O escuro dos cantos (SSAO) é do jogo todo e o URP não deixa mexer nele por fora. Aqui só muda enquanto este
        /// mapa está aberto: nada fica gravado.
        /// </summary>
        /// <summary>
        /// Sem grão no escuro dos cantos. O jogo usa poucas amostras espalhadas por um padrão de ruído, que se nota quando
        /// o escuro é forte e largo; aqui passam a ser mais, num padrão regular que o alisamento apaga.
        /// </summary>
        public static bool Smooth = true;

        internal static void Corners(float strength, float radius, bool smooth)
        {
            if (Application.isEditor || !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp)) return;
            foreach (var r in rp.rendererDataList)
                if (r) foreach (var f in r.rendererFeatures)
                {
                    if (!f || f.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                    var settings = f.GetType().GetField("m_Settings", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(f);
                    var (a, b) = (settings?.GetType().GetField("Intensity", Any), settings?.GetType().GetField("Radius", Any));
                    if (a == null || b == null) { Debug.LogError("Luz: não encontrei o escuro dos cantos"); return; }
                    a.SetValue(settings, strength);
                    // O padrão de ruído alarga o raio uma vez e meia: sem ele faz-se aqui, para a barra dar o mesmo tamanho.
                    b.SetValue(settings, smooth ? radius * 1.5f : radius);
                    Pick(settings, "AOMethod", smooth ? 1 : 0);
                    Pick(settings, "Samples", smooth ? 0 : 1);
                    Pick(settings, "BlurQuality", 0);
                }
        }

        /// <summary>Escolhe uma opção de uma lista do URP, pelo número dela.</summary>
        static void Pick(object settings, string name, int value)
        {
            var f = settings.GetType().GetField(name, Any);
            if (f == null || !f.FieldType.IsEnum) { Debug.LogError("Luz: não encontrei " + name); return; }
            f.SetValue(settings, Enum.ToObject(f.FieldType, value));
        }

        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        /// <summary>A fotografia dos metais só se repete, e o ficheiro só se grava, quando a barra para.</summary>
        public void Tick(float dt)
        {
            if (wait >= 0 && (wait -= dt) < 0) again();
            if (save >= 0 && (save -= dt) < 0 && file != null)
                try { File.WriteAllText(file, JsonUtility.ToJson(Mine, true)); }
                catch (Exception e) { Debug.LogWarning("Não consegui guardar a luz: " + e.Message); }
        }

        // ---------- Interface ----------

        /// <summary>Os três botões do painel da esquerda.</summary>
        public VisualElement Switch()
        {
            var row = Ui.Box("row", "segment", "tight");
            foreach (bool fresh in new[] { false, true })
            {
                var b = Ui.Button(fresh ? "Nova" : "Atual", () => Use(fresh), "small");
                b.EnableInClassList("on", fresh == New);
                buttons.Add(b);
                row.Add(b);
            }
            row.Add(open = Ui.Button("Configurar", () => Show(!Open), "small"));
            return row;
        }

        public void Show(bool on)
        {
            if (on && !New) Use(true);
            Open = on;
            open.EnableInClassList("on", on);
            shown();
        }

        public void BuildUi(VisualElement ui)
        {
            panel = Ui.Box("panel", "paint-panel");
            panel.Add(Ui.Text("Configurar a luz", "title"));
            panel.Add(Ui.Text("Mexe nas barras e vê logo o resultado. Fica guardado para a próxima vez.", "muted", "wrap"));
            foreach (var p in parts)
            {
                string name = !overhead ? p.name : p.name == "Sol das janelas" ? "Lâmpadas do teto: luz com sombra" : p.name == "Candeeiros do teto" ? "Lâmpadas do teto: luz à volta" : p.name;
                Slide(name, p.min, p.max, p.unit, p.get, p.set);
            }
            var row = Ui.Box("row", "segment");
            row.style.marginTop = 12;
            row.Add(Ui.Button("Repor", Reset, "small"));
            row.Add(Ui.Button("Como a fotografia", () => Set(Photo), "small"));
            row.Add(Ui.Button("Fechar", () => Show(false), "small"));
            panel.Add(row);
            ui.Add(panel);
        }

        void Slide(string label, float min, float max, string unit, Func<Look, float> get, Action<Look, float> set)
        {
            var box = Ui.Box("slide");
            var head = Ui.Box("row", "between");
            head.Add(Ui.Text(label));
            var value = Ui.Text("", "value");
            head.Add(value);
            box.Add(head);
            // Sem foco: as teclas de andar no mapa mexiam na barra.
            var slider = new Slider(min, max) { fill = true, focusable = false };
            void Read()
            {
                slider.SetValueWithoutNotify(get(Mine));
                value.text = get(Mine).ToString("0") + unit;
            }
            Read();
            sync.Add(Read);
            slider.RegisterValueChangedCallback(e =>
            {
                set(Mine, Mathf.Clamp(Mathf.Round(e.newValue), min, max));
                Changed();
            });
            box.Add(slider);
            panel.Add(box);
        }

        public void Visible(bool on) => panel.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
