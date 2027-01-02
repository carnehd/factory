using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// A inspeção nova na zona de testes, ao lado da que o jogo tem agora: duas linhas iguais, com dois tapetes antes e dois
    /// depois, e as mesmas peças a passar. No ecrã da nova aparece a última peça que passou por baixo da câmara, a rodar,
    /// com o visto e quantas já passaram. A imagem vem de uma câmara pequena num estúdio escondido debaixo do chão.
    /// </summary>
    public sealed class VisionBench
    {
        public enum View { Geral, Nova, Ecrã, Antiga, Comparar }
        public static readonly Vector3 Spot = new Vector3(14.5f, 0, -26f);
        /// <summary>O meio de cada linha: a nova à direita, a de agora à esquerda.</summary>
        public const float NewX = 0.75f, OldX = -0.75f, Speed = 0.45f, Gap = 1.25f;
        const float T = BeltPath.Top;

        public readonly Transform t, machine, old, studio;
        public readonly List<Transform> solid = new List<Transform>();
        public readonly RenderTexture image;
        readonly Camera shot;
        readonly CameraRig rig;
        readonly Action changed;
        readonly Light lamp;
        readonly List<RealBelt> belts = new List<RealBelt>();
        /// <summary>Peças das duas linhas: o que são e por onde vão (0 é a câmara).</summary>
        readonly List<(Transform t, int kind, bool fresh)> parts = new List<(Transform, int, bool)>();
        readonly float[] at;
        readonly Transform[] shown;
        readonly TextMesh count;
        Transform holder;
        float spin;
        VisualElement panel;
        readonly List<Button> views = new List<Button>();

        struct Eye { public Vector3 pivot; public float dist, yaw, pitch; }
        Eye want, now;
        float near, far;
        bool turning;

        public bool On { get; private set; }
        public View Now { get; private set; }
        public int Triangles { get; private set; }
        /// <summary>Quantas peças já passaram na nova, e a última.</summary>
        public int Passed { get; private set; }
        public int Last { get; private set; } = -1;

        // ---------- As peças que passam ----------

        static readonly string[] Kinds = { "Disco de madeira", "Cilindro de alumínio", "Caixa pintada", "Cubo de madeira" };
        static void Piece(Link k, int kind)
        {
            switch (kind)
            {
                case 0: RealPrep.Lathe(k, "RealPine", Vector3.zero, Vector3.up, 32, (0, 0), (0, 0.105f), (0.004f, 0.11f), (0.076f, 0.11f), (0.08f, 0.105f), (0.08f, 0)); break;
                case 1: RealPrep.Lathe(k, "RealAlu", Vector3.zero, Vector3.up, 32, (0, 0), (0, 0.068f), (0.003f, 0.07f), (0.197f, 0.07f), (0.2f, 0.066f), (0.2f, 0)); break;
                case 2: RealPrep.Box(k, "RealRed", Vector3.up * 0.06f, 0.22f, 0.12f, 0.16f, 0.008f); break;
                default: RealPrep.Box(k, "RealPine", Vector3.up * 0.09f, 0.18f, 0.18f, 0.18f, 0.006f); break;
            }
        }

        Transform Make(string name, Action<Link> build, Transform parent)
        {
            var k = new Link(name, parent);
            build(k);
            Triangles += k.Show();
            return k.t;
        }

        public VisionBench(Transform stage, CameraRig rig, Action changed)
        {
            (this.rig, this.changed) = (rig, changed);
            t = new GameObject("Inspeção nova").transform;
            t.SetParent(stage, false);
            t.localPosition = Spot;

            // O ecrã: a imagem do estúdio, a brilhar por si.
            image = new RenderTexture(512, 324, 16) { antiAliasing = 4, name = "Ecrã da inspeção" };
            var screen = Mats.Copy("Glow");
            screen.SetTexture("_BaseMap", image);
            screen.SetColor("_BaseColor", Color.black);
            screen.SetTexture("_EmissionMap", image);
            screen.SetColor("_EmissionColor", Color.white * 1.15f);
            screen.SetFloat("_Smoothness", 0.75f);
            screen.EnableKeyword("_EMISSION");

            machine = new GameObject("Inspeção nova, máquina").transform;
            machine.SetParent(t, false);
            machine.localPosition = new Vector3(NewX, 0, 0);
            Triangles += RealVision.Make(machine, screen);
            old = new GameObject("Inspeção de agora").transform;
            old.SetParent(t, false);
            old.localPosition = new Vector3(OldX, 0, 0);
            RealInspector.Make(old).stop.SetActive(false);
            solid.Add(machine);
            solid.Add(old);

            // Dois tapetes antes e dois depois de cada uma, abertos do lado da máquina.
            foreach (float x in new[] { NewX, OldX })
            {
                var line = new GameObject("Linha").transform;
                line.SetParent(t, false);
                line.localPosition = new Vector3(x, 0, 0);
                belts.Add(new RealBelt(new[] { new Vector2Int(0, -2), new Vector2Int(0, -1) }, line, false, true));
                belts.Add(new RealBelt(new[] { new Vector2Int(0, 1), new Vector2Int(0, 2) }, line, true, false));
            }
            foreach (var b in belts) Triangles += b.Triangles;

            // As mesmas peças nas duas linhas, umas atrás das outras.
            at = new float[8];
            for (int i = 0; i < 8; i++)
            {
                int kind = i % 4;
                var p = Make(Kinds[kind], k => Piece(k, kind), t);
                parts.Add((p, kind, false));
                at[i] = -2.4f + (i % 4) * Gap + (i < 4 ? 0 : 0.35f);
            }

            // Estúdio escondido debaixo do chão: a peça a rodar à esquerda, o visto, "OK" e o contador à direita.
            studio = new GameObject("Estúdio do ecrã").transform;
            studio.SetParent(t, false);
            studio.localPosition = new Vector3(0, -40, 0);
            shown = new Transform[4];
            var stand = new GameObject("Peça no ecrã").transform;
            stand.SetParent(studio, false);
            stand.localPosition = new Vector3(-0.19f, -0.06f, 0);
            holder = stand;
            for (int i = 0; i < 4; i++)
            {
                int kind = i;
                shown[i] = Make("Ecrã, " + Kinds[i], k => Piece(k, kind), stand);
                shown[i].gameObject.SetActive(false);
            }
            Make("Visto", k =>
            {
                var c = new Vector3(0.2f, 0.07f, 0);
                RealPrep.Tilted(k, "RealPaintGreen", c + new Vector3(-0.03f, -0.005f, 0), Quaternion.Euler(0, 0, -45), 0.05f, 0.018f, 0.01f, 0.004f);
                RealPrep.Tilted(k, "RealPaintGreen", c + new Vector3(0.022f, 0.022f, 0), Quaternion.Euler(0, 0, 50), 0.1f, 0.018f, 0.01f, 0.004f);
                RealPrep.Lathe(k, "RealPaintGreen", c + new Vector3(0, 0, 0.004f), -Vector3.forward, 40, (0, 0.075f), (0, 0.083f), (0.004f, 0.083f), (0.004f, 0.075f));
                // Separador e fundo do lado das letras.
                RealPrep.Box(k, "RealBitDark", new Vector3(0.04f, 0, 0.05f), 0.004f, 0.34f, 0.004f, 0.001f);
            }, studio);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            TextMesh Text(string s, Vector3 p, float size, Color c)
            {
                var go = new GameObject("Letras");
                go.transform.SetParent(studio, false);
                go.transform.localPosition = p;
                var m = go.AddComponent<TextMesh>();
                (m.font, m.text, m.fontSize, m.characterSize, m.anchor, m.alignment, m.color) = (font, s, 96, size, TextAnchor.MiddleCenter, TextAlignment.Center, c);
                go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                return m;
            }
            Text("OK", new Vector3(0.2f, -0.05f, 0), 0.0075f, new Color(0.3f, 0.9f, 0.4f));
            count = Text("", new Vector3(0.2f, -0.125f, 0), 0.0032f, new Color(0.85f, 0.88f, 0.9f));
            Text("Última peça", new Vector3(-0.19f, 0.145f, 0), 0.0024f, new Color(0.6f, 0.66f, 0.72f));
            var bulb = new GameObject("Luz do estúdio").AddComponent<Light>();
            bulb.transform.SetParent(studio, false);
            bulb.transform.localPosition = new Vector3(-0.35f, 0.5f, -0.7f);
            (bulb.type, bulb.range, bulb.intensity, bulb.shadows) = (LightType.Point, 3, 2.5f, LightShadows.None);
            var fill = new GameObject("Luz de lado").AddComponent<Light>();
            fill.transform.SetParent(studio, false);
            fill.transform.localPosition = new Vector3(0.4f, 0.1f, -0.5f);
            (fill.type, fill.range, fill.intensity, fill.shadows, fill.color) = (LightType.Point, 2, 0.8f, LightShadows.None, new Color(0.7f, 0.8f, 1));
            shot = new GameObject("Câmara do ecrã").AddComponent<Camera>();
            shot.transform.SetParent(studio, false);
            shot.transform.localPosition = new Vector3(0, 0, -1.25f);
            (shot.fieldOfView, shot.nearClipPlane, shot.farClipPlane) = (19, 0.3f, 2.2f);
            (shot.clearFlags, shot.backgroundColor) = (CameraClearFlags.SolidColor, new Color(0.055f, 0.07f, 0.09f));
            shot.gameObject.AddComponent<UniversalAdditionalCameraData>();
            shot.targetTexture = image;
            Display(Last);

            lamp = new GameObject("Luz da inspeção").AddComponent<Light>();
            lamp.transform.SetParent(rig.cam.transform, false);
            (lamp.type, lamp.spotAngle, lamp.innerSpotAngle, lamp.shadows) = (LightType.Spot, 62, 20, LightShadows.None);
            lamp.color = new Color(1, 0.97f, 0.92f);
            lamp.enabled = false;
            // A luz da câmara, branca, para baixo, por cima da nova.
            var ring = new GameObject("Anel de luz").AddComponent<Light>();
            ring.transform.SetParent(machine, false);
            ring.transform.localPosition = RealVision.Eye;
            ring.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            (ring.type, ring.spotAngle, ring.innerSpotAngle, ring.range, ring.intensity, ring.shadows) = (LightType.Spot, 50, 30, 1.6f, 3, LightShadows.None);
            Place();
        }

        /// <summary>Mostra no ecrã esta peça, ou só o fundo se ainda não passou nenhuma.</summary>
        void Display(int kind)
        {
            for (int i = 0; i < shown.Length; i++) shown[i].gameObject.SetActive(i == kind);
            count.text = kind < 0 ? "À espera" : $"Passaram {Passed}";
        }

        void Place()
        {
            for (int i = 0; i < parts.Count; i++)
            {
                float x = i < 4 ? NewX : OldX;
                parts[i].t.localPosition = new Vector3(x, T, at[i]);
                parts[i].t.gameObject.SetActive(Mathf.Abs(at[i]) < 2.45f);
            }
        }

        public void Show(bool on) => t.gameObject.SetActive(on);

        // ---------- Entrar, sair e ver ----------

        public void Enter()
        {
            if (!On) (near, far) = (rig.cam.nearClipPlane, rig.cam.farClipPlane);
            rig.cam.nearClipPlane = 0.03f;
            On = lamp.enabled = true;
            Look(View.Geral, true);
            changed();
        }

        public void Leave()
        {
            if (!On) return;
            On = lamp.enabled = false;
            (rig.cam.nearClipPlane, rig.cam.farClipPlane) = (near, far);
            changed();
        }

        Eye Wanted(View v)
        {
            Eye E(float x, float y, float z, float dist, float yaw, float pitch) => new Eye { pivot = t.TransformPoint(new Vector3(x, y, z)), dist = dist, yaw = yaw, pitch = pitch };
            return v switch
            {
                View.Geral => E(0, 0.8f, 0, 6, 240, 24),
                View.Nova => E(NewX, 1.0f, 0, 3.0f, 242, 14),
                View.Ecrã => E(NewX, RealVision.ScreenY, 0, 1.1f, 270, 10),
                View.Antiga => E(OldX, 0.9f, 0, 3.0f, 118, 14),
                _ => E(0, 1.0f, 0, 4.6f, 0, 10),
            };
        }

        public void Look(View v, bool cut = false)
        {
            Now = v;
            want = Wanted(v);
            if (cut) now = want;
            for (int i = 0; i < views.Count; i++) views[i].EnableInClassList("on", i == (int)v);
            Aim();
        }

        public void Peek(Vector3 pivot, float dist, float yaw, float pitch)
        {
            want = now = new Eye { pivot = pivot, dist = dist, yaw = yaw, pitch = pitch };
            Aim();
        }

        void Aim()
        {
            lamp.intensity = 0.5f * now.dist * now.dist;
            lamp.range = now.dist * 2.5f + 6;
            lamp.transform.localPosition = new Vector3(-0.35f, 0.3f, 0) * now.dist;
            lamp.transform.localRotation = Quaternion.LookRotation(new Vector3(0.35f, -0.3f, 1));
            rig.ShowFrom(now.pivot, now.dist, now.yaw, now.pitch);
        }

        // ---------- A cada instante ----------

        /// <summary>As peças andam sempre que a zona de testes se vê; a câmara só mexe com o painel aberto.</summary>
        public void Tick(float dt, bool blocked, bool deaf)
        {
            if (t.gameObject.activeInHierarchy) Run(dt);
            shot.enabled = t.gameObject.activeInHierarchy;
            if (!On) return;
            var mouse = deaf ? null : Mouse.current;
            if (mouse != null)
            {
                if ((mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame) && !blocked) turning = true;
                if (!mouse.leftButton.isPressed && !mouse.rightButton.isPressed) turning = false;
                else if (turning)
                {
                    Vector2 d = mouse.delta.ReadValue();
                    want.yaw += d.x * 0.25f;
                    want.pitch = Mathf.Clamp(want.pitch - d.y * 0.2f, -12, 85);
                }
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 20) wheel /= 120;
                if (!blocked && wheel != 0) want.dist = Mathf.Clamp(want.dist * Mathf.Pow(0.87f, Mathf.Clamp(wheel, -4, 4)), 0.4f, 30);
            }
            float a = 1 - Mathf.Exp(-9 * Time.unscaledDeltaTime);
            now.pivot = Vector3.Lerp(now.pivot, want.pivot, a);
            now.dist = Mathf.Lerp(now.dist, want.dist, a);
            now.yaw = Mathf.LerpAngle(now.yaw, want.yaw, a);
            now.pitch = Mathf.Lerp(now.pitch, want.pitch, a);
            Aim();
        }

        /// <summary>Anda as peças e os tapetes; a que passa por baixo da câmara da nova vai para o ecrã.</summary>
        public void Run(float dt)
        {
            float step = Speed * dt;
            foreach (var b in belts) b.Move(step);
            for (int i = 0; i < parts.Count; i++)
            {
                float before = at[i];
                at[i] += step;
                if (at[i] > 2.5f) at[i] -= 4 * Gap;
                if (i < 4 && before < 0 && at[i] >= 0) Passed++;
                if (i < 4 && before < 0 && at[i] >= 0) { Last = parts[i].kind; Display(Last); }
            }
            Place();
            spin += dt * 40;
            holder.localRotation = Quaternion.Euler(22, 0, 0) * Quaternion.Euler(0, spin, 0);
        }

        /// <summary>Para os ensaios: põe já esta peça no ecrã.</summary>
        public void Pass(int kind)
        {
            Passed++;
            Last = kind;
            Display(kind);
        }

        // ---------- Interface ----------

        public void BuildUi(VisualElement ui, Action leave)
        {
            panel = Ui.Box("panel", "paint-panel");
            panel.Add(Ui.Text("Inspeção nova", "title"));
            panel.Add(Ui.Text("Ocupa uma célula, como a de agora, que está à esquerda. É mais robusta e tem em cima um ecrã, dos dois lados, com a última peça que passou por baixo da câmara.", "muted", "wrap"));
            panel.Add(Ui.Text("Ver", "section"));
            var row = Ui.Box("row", "segment", "tight");
            panel.Add(row);
            string[] names = { "Geral", "Nova", "Ecrã", "Antiga", "Comparar" };
            for (int i = 0; i < names.Length; i++)
            {
                var v = (View)i;
                var b = Ui.Button(names[i], () => Look(v), "small");
                views.Add(b);
                row.Add(b);
            }
            var help = Ui.Text("Arrastar roda a vista. A roda aproxima.", "muted", "wrap");
            help.style.marginTop = 8;
            panel.Add(help);
            var row2 = Ui.Box("row", "segment");
            row2.style.marginTop = 8;
            row2.Add(Ui.Button("Voltar ao mapa", leave, "small"));
            panel.Add(row2);
            ui.Add(panel);
            for (int i = 0; i < views.Count; i++) views[i].EnableInClassList("on", i == (int)Now);
        }

        public void Visible(bool on) => panel.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
