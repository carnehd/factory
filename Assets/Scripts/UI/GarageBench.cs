using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Garagem de casa na zona de testes, para ver como seria começar a fazer peças à mão: portão aberto, painel de
    /// ferramentas, duas bancadas e as oito coisas de Conceitos/manual em tamanho real. Só se vê e anda-se lá dentro a pé;
    /// as ferramentas ainda não trabalham.
    /// </summary>
    public sealed class GarageBench
    {
        public enum View { Geral, Bancada, Torno, Lado, Pintura, Carrinho }
        static readonly string[] Names = { "Geral", "Bancada", "Torno", "Plaina e cola", "Pintura", "Carrinho" };
        public static readonly Vector3 Spot = new Vector3(-5.2f, 0, -26.5f);
        public const float Yaw = 180;
        static readonly Vector3 Y = Vector3.up;

        public readonly Transform t;
        public readonly List<Transform> solid = new List<Transform>();
        /// <summary>Cada coisa, pelo nome, para os ensaios.</summary>
        public readonly Dictionary<string, Transform> things = new Dictionary<string, Transform>();
        readonly CameraRig rig;
        readonly Action changed;
        readonly Light lamp, bulb;
        VisualElement panel;
        readonly List<Button> views = new List<Button>();

        struct Eye { public Vector3 pivot; public float dist, yaw, pitch; }
        Eye want, now;
        float near;
        bool turning;

        public bool On { get; private set; }
        public View Now { get; private set; }
        public int Triangles { get; private set; }

        /// <summary>Onde estão as coisas, no espaço da garagem: sítio, rodar em Y, e para onde se olha.</summary>
        static readonly (Vector3 at, float yaw)[] Places =
        {
            (new Vector3(0, 0, 0), 0),
            (new Vector3(-0.6f, 0, RealGarage.HalfD - 0.37f), 0),
            (new Vector3(1.9f, 0, 1.22f), 90),
            (new Vector3(RealGarage.HalfW - 0.37f, 0, 0.25f), 90),
            (new Vector3(-RealGarage.HalfW + 0.33f, 0, -0.1f), 180),
            (new Vector3(-2.55f, 0, -1.05f), 160),
        };

        Transform Make(string name, Action<Link> build, Vector3 at, float yaw, Transform parent = null, bool hard = true)
        {
            var k = new Link(name, parent ? parent : t);
            build(k);
            Triangles += k.Show();
            k.t.localPosition = at;
            k.t.localRotation = Quaternion.Euler(0, yaw, 0);
            things[name] = k.t;
            if (hard) solid.Add(k.t);
            return k.t;
        }

        public GarageBench(Transform stage, CameraRig rig, Action changed)
        {
            (this.rig, this.changed) = (rig, changed);
            t = new GameObject("Garagem").transform;
            t.SetParent(stage, false);
            t.localPosition = Spot;
            t.localRotation = Quaternion.Euler(0, Yaw, 0);

            Make("Garagem", RealGarage.Room, Vector3.zero, 0);
            const float top = RealGarage.Bench;
            // Bancada do fundo: serrote, berbequim e prensa.
            var back = Make("Bancada", k => RealGarage.Workbench(k, 3.0f, true), Places[1].at, 0);
            Make("Serrote", RealGarage.Saw, new Vector3(-1.05f, top, -0.22f), 0, back, false);
            Make("Berbequim", RealGarage.Drill, new Vector3(0.05f, top, 0.05f), 0, back, false);
            Make("Prensa", RealGarage.Press, new Vector3(0.95f, top, 0.06f), 0, back, false);
            // Torno de pedal no chão, ao comprido do fundo.
            Make("Torno de pedal", RealGarage.Treadle, Places[2].at, Places[2].yaw);
            // Bancada do lado: plaina, formão, maço e torno de bancada; grampos, martelo, pregos e cola.
            var side = Make("Bancada do lado", k => RealGarage.Workbench(k, 2.2f, false), Places[3].at, Places[3].yaw);
            Make("Plaina", RealGarage.Plane, new Vector3(-0.62f, top, -0.14f), 0, side, false);
            Make("Torno de bancada", RealGarage.Vise, new Vector3(-0.35f, top, -0.27f), 0, side, false);
            Make("Cola e grampos", RealGarage.Glue, new Vector3(0.55f, top, 0.02f), 0, side, false);
            // Mesa da pintura encostada à parede da esquerda e o carrinho junto ao portão.
            Make("Pintura", RealGarage.Paint, Places[4].at, Places[4].yaw);
            Make("Carrinho", RealGarage.Truck, Places[5].at, Places[5].yaw);
            // Decoração: estante, armário de gavetas, banco, tábuas, miudezas e o jardim à frente do portão.
            const float W = RealGarage.HalfW, D = RealGarage.HalfD;
            Make("Estante", RealGarage.Shelves, new Vector3(W - 0.22f, 0, -D + 0.42f), 0);
            Make("Armário de gavetas", RealGarage.Drawers, new Vector3(-W + 0.26f, 0, -D + 0.3f), 0);
            Make("Banco", RealGarage.Stool, new Vector3(-1.2f, 0, 0.55f), 0);
            Make("Tábuas", RealGarage.Boards, new Vector3(1.95f, 0, -D), 0);
            Make("Miudezas", RealGarage.Bits, Vector3.zero, 0, null, false);
            Make("Jardim", RealGarage.Garden, Vector3.zero, 0);
            // Teto: só a pé se vê, como o do pavilhão.
            var roof = Make("Teto da garagem", RealGarage.Ceiling, Vector3.zero, 0, null, false);
            foreach (var r in roof.GetComponentsInChildren<Transform>(true)) r.gameObject.layer = FloorMirror.Ceiling;

            lamp = new GameObject("Luz da garagem").AddComponent<Light>();
            lamp.transform.SetParent(rig.cam.transform, false);
            (lamp.type, lamp.spotAngle, lamp.innerSpotAngle, lamp.range, lamp.shadows) = (LightType.Spot, 62, 20, 18, LightShadows.None);
            lamp.color = new Color(1, 0.97f, 0.92f);
            lamp.enabled = false;
            // Lâmpada de casa por cima da bancada, quente, com sombras, para o interior não ficar escuro.
            bulb = new GameObject("Lâmpada da garagem").AddComponent<Light>();
            bulb.transform.SetParent(t, false);
            bulb.transform.localPosition = new Vector3(-0.3f, 2.15f, 0.9f);
            (bulb.type, bulb.range, bulb.intensity, bulb.shadows) = (LightType.Point, 6, 2.2f, LightShadows.Soft);
            bulb.color = new Color(1, 0.86f, 0.68f);
            Outside();
        }

        /// <summary>Luz quente, de fora, que entra pela janela, e luz do dia pelo portão.</summary>
        void Outside()
        {
            var sun = new GameObject("Sol pela janela").AddComponent<Light>();
            sun.transform.SetParent(t, false);
            var w = new Vector3(-RealGarage.HalfW, (RealGarage.WinY0 + RealGarage.WinY1) / 2, (RealGarage.WinZ0 + RealGarage.WinZ1) / 2);
            sun.transform.localPosition = w + new Vector3(-2.2f, 1.6f, 0.6f);
            sun.transform.localRotation = Quaternion.LookRotation(w + new Vector3(1.6f, -1.1f, -0.5f) - sun.transform.localPosition);
            (sun.type, sun.spotAngle, sun.innerSpotAngle, sun.range, sun.intensity, sun.shadows) = (LightType.Spot, 34, 18, 9, 9, LightShadows.Hard);
            sun.color = new Color(1, 0.8f, 0.55f);
            var day = new GameObject("Dia pelo portão").AddComponent<Light>();
            day.transform.SetParent(t, false);
            day.transform.localPosition = new Vector3(0.4f, 3.2f, -RealGarage.HalfD - 3.2f);
            day.transform.localRotation = Quaternion.LookRotation(new Vector3(0, 0.4f, 0.6f) - day.transform.localPosition);
            (day.type, day.spotAngle, day.innerSpotAngle, day.range, day.intensity, day.shadows) = (LightType.Spot, 55, 35, 12, 7, LightShadows.Hard);
            day.color = new Color(0.9f, 0.95f, 1);
        }

        /// <summary>Um sítio livre lá dentro, junto ao portão, para começar a andar a pé.</summary>
        public Vector3 Inside => t.localPosition + t.localRotation * new Vector3(0.6f, 0, -0.9f);

        // ---------- Entrar, sair e ver ----------

        public void Enter()
        {
            if (!On)
            {
                near = rig.cam.nearClipPlane;
                rig.cam.nearClipPlane = 0.02f;
            }
            On = lamp.enabled = true;
            Look(View.Geral, true);
            changed();
        }

        public void Leave()
        {
            if (!On) return;
            On = lamp.enabled = false;
            rig.cam.nearClipPlane = near;
            changed();
        }

        Eye Wanted(View v)
        {
            float top = RealGarage.Bench;
            return v switch
            {
                View.Geral => new Eye { pivot = t.TransformPoint(new Vector3(0, 1.0f, 0.2f)), dist = 6.5f, yaw = Yaw + 8, pitch = 10 },
                View.Bancada => new Eye { pivot = t.TransformPoint(Places[1].at + new Vector3(0, top + 0.15f, 0)), dist = 2.4f, yaw = Yaw + 8, pitch = 30 },
                View.Torno => new Eye { pivot = t.TransformPoint(Places[2].at + Y * 0.7f), dist = 2.6f, yaw = Yaw - 15, pitch = 20 },
                View.Lado => new Eye { pivot = t.TransformPoint(Places[3].at + new Vector3(0, top + 0.1f, 0)), dist = 2.2f, yaw = Yaw + 80, pitch = 35 },
                View.Pintura => new Eye { pivot = t.TransformPoint(Places[4].at + new Vector3(0, 0.95f, 0)), dist = 1.8f, yaw = Yaw + 260, pitch = 28 },
                _ => new Eye { pivot = t.TransformPoint(Places[5].at + Y * 0.6f), dist = 2.4f, yaw = Yaw + 225, pitch = 18 },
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
            lamp.transform.localPosition = new Vector3(-0.35f, 0.3f, 0) * now.dist;
            lamp.transform.localRotation = Quaternion.LookRotation(new Vector3(0.35f, -0.3f, 1));
            rig.ShowFrom(now.pivot, now.dist, now.yaw, now.pitch);
        }

        // ---------- A cada instante ----------

        public void Tick(float dt, bool blocked, bool deaf)
        {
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
                if (!blocked && wheel != 0) want.dist = Mathf.Clamp(want.dist * Mathf.Pow(0.87f, Mathf.Clamp(wheel, -4, 4)), 0.3f, 20);
            }
            float a = 1 - Mathf.Exp(-9 * Time.unscaledDeltaTime);
            now.pivot = Vector3.Lerp(now.pivot, want.pivot, a);
            now.dist = Mathf.Lerp(now.dist, want.dist, a);
            now.yaw = Mathf.LerpAngle(now.yaw, want.yaw, a);
            now.pitch = Mathf.Lerp(now.pitch, want.pitch, a);
            Aim();
        }

        // ---------- Interface ----------

        public void BuildUi(VisualElement ui, Action leave, Action walk)
        {
            panel = Ui.Box("panel", "paint-panel");
            panel.Add(Ui.Text("Garagem", "title"));
            panel.Add(Ui.Text($"Garagem de casa com {RealGarage.HalfW * 2:0} × {RealGarage.HalfD * 2:0.#} m por dentro, para fazer as peças à mão. As ferramentas ainda não trabalham.", "muted", "wrap"));
            panel.Add(Ui.Text("Ver", "section"));
            for (int r = 0; r < 2; r++)
            {
                var row = Ui.Box("row", "segment", "tight");
                if (r > 0) row.style.marginTop = 4;
                panel.Add(row);
                for (int i = r * 3; i < r * 3 + 3; i++)
                {
                    var v = (View)i;
                    var b = Ui.Button(Names[i], () => Look(v), "small");
                    views.Add(b);
                    row.Add(b);
                }
            }
            var list = Ui.Text("Na bancada do fundo: serrote e caixa de corte, berbequim de manivela e prensa de alavanca. No chão: torno de pedal e carrinho de mão. Na bancada do lado: plaina, formão, maço e torno de bancada; martelo, pregos, cola e grampos. Na mesa da pintura: pincel, lata de tinta e spray.", "muted", "wrap");
            list.style.marginTop = 6;
            panel.Add(list);
            var help = Ui.Text("Arrastar roda a vista. A roda aproxima.", "muted", "wrap");
            help.style.marginTop = 8;
            panel.Add(help);
            var row2 = Ui.Box("row", "segment");
            row2.style.marginTop = 8;
            row2.Add(Ui.Button("Entrar a pé", walk, "small", "primary"));
            row2.Add(Ui.Button("Voltar ao mapa", leave, "small"));
            panel.Add(row2);
            ui.Add(panel);
        }

        public void Visible(bool on) => panel.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
