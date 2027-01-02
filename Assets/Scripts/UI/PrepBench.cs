using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Anexo de pré-processamento na zona de testes, encostado ao lado direito do pavilhão: as nove máquinas de
    /// Conceitos/preprocessamento em tamanho real, arrumadas pela ordem do trabalho. Da estante de braços a ponte rolante
    /// leva as barras para a mesa de rolos e a serra; depois a guilhotina, o desenrolador, o moinho, a mesa de vidro e a
    /// serração ao fundo. Só se vê; as máquinas ainda não trabalham.
    /// </summary>
    public sealed class PrepBench
    {
        public enum View { Geral, Estante, Ponte, Rolos, Serra, Guilhotina, Desenrolador, Moinho, Vidro, Serracao }
        static readonly string[] Names = { "Geral", "Estante", "Ponte", "Rolos", "Serra", "Guilhotina", "Bobina", "Moinho", "Vidro", "Serração" };
        /// <summary>O meio do anexo, no espaço da zona de testes: logo a seguir à parede da direita do pavilhão.</summary>
        public static readonly Vector3 Spot = new Vector3(19.92f + 0.23f + RealPrep.Skin + RealPrep.HalfW, 0, -10.25f);

        /// <summary>Nome, o que entra e o que sai de cada vista.</summary>
        static readonly (string name, string inn, string outt)[] Info =
        {
            ("Anexo de pré-processamento", "Material grande, como chega à fábrica", "Peças do tamanho das do jogo"),
            ("Estante de braços", "Molhos de 6 m da camioneta", "Um material por nível: varões, tubos, perfis, vigas e cobre"),
            ("Ponte rolante", "Molhos de barras de 6 m, troncos e bobinas", "O mesmo, noutro sítio do anexo, levado pelo ar"),
            ("Mesa de rolos", "Barras e chapas compridas", "As mesmas, à porta da serra"),
            ("Serra de barras", "Barras, varões e tubos de 6 m", "Peças de 1,2 m, no tabuleiro"),
            ("Guilhotina", "Chapa de metal de 3 × 1,5 m", "Chapas pequenas, empilhadas na palete"),
            ("Desenrolador", "Bobina de chapa", "Chapas direitas de 1 m, empilhadas"),
            ("Moinho", "Sobras de plástico: caixas, tubos, garrafas", "Grão de plástico, na caixa e no saco grande"),
            ("Mesa de corte de vidro", "Chapa grande de vidro", "Vidros de 60 × 40 cm, de pé no cavalete"),
            ("Serração", "Tronco comprido, com casca", "Vigas e tábuas; casca e serradura de sobra"),
        };

        public readonly Transform t, roof;
        public readonly List<Transform> solid = new List<Transform>();
        /// <summary>Cada coisa, pelo nome, para os ensaios.</summary>
        public readonly Dictionary<string, Transform> things = new Dictionary<string, Transform>();
        readonly CameraRig rig;
        readonly Action changed;
        readonly Light lamp;
        VisualElement panel;
        Label title, inn, outt;
        readonly List<Button> views = new List<Button>();

        struct Eye { public Vector3 pivot; public float dist, yaw, pitch; }
        Eye want, now;
        float near, far;
        bool turning;

        public bool On { get; private set; }
        public View Now { get; private set; }
        public int Triangles { get; private set; }

        /// <summary>Onde está cada máquina no anexo e para onde se vira; e de onde se olha para ela.</summary>
        static readonly (string name, Vector3 at, float yaw)[] Places =
        {
            ("Estante de braços", new Vector3(4.6f, 0, -12.5f), 90),
            ("Mesa de rolos", new Vector3(-3.5f, 0, -12.5f), -90),
            ("Serra de barras", new Vector3(-3.5f, 0, -12.5f + 3.25f + 0.8f), -90),
            ("Guilhotina", new Vector3(-3.7f, 0, -2.4f), -90),
            ("Desenrolador", new Vector3(4.15f, 0, -0.8f), 90),
            ("Moinho", new Vector3(-3.8f, 0, 3.1f), -90),
            ("Mesa de vidro", new Vector3(-3.8f, 0, 8.0f), -90),
            ("Serração", new Vector3(2.0f, 0, 11.8f), 90),
        };
        public const float CraneAt = -12.5f, Hoist = 0.5f;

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

        public PrepBench(Transform stage, CameraRig rig, Transform shell, Action changed)
        {
            (this.rig, this.changed) = (rig, changed);
            t = new GameObject("Pré-processamento").transform;
            t.SetParent(stage, false);
            t.localPosition = Spot;

            System.Array.Find(FloorFinish.All, f => f.name == "Betão polido").Lay(new Rect(-RealPrep.HalfW - RealPrep.Skin, -RealPrep.HalfD - RealPrep.Skin, (RealPrep.HalfW + RealPrep.Skin) * 2, (RealPrep.HalfD + RealPrep.Skin) * 2), t);
            Make("Anexo", RealPrep.Annex, Vector3.zero, 0, null, false);
            Make("Ponte rolante", k => RealPrep.Crane(k, 5.85f, 17f, CraneAt, Hoist), Vector3.zero, 0, null, false);
            Action<Link>[] build = { RealPrep.Cantilever, RealPrep.RollerTable, RealPrep.BarSaw, RealPrep.Guillotine, RealPrep.CoilLine, RealPrep.Granulator, RealPrep.GlassTable, RealPrep.Sawmill };
            for (int i = 0; i < Places.Length; i++) Make(Places[i].name, build[i], Places[i].at, Places[i].yaw);

            // O telhado só se vê de longe, com o resto do edifício por fora.
            roof = new GameObject("Telhado do anexo").transform;
            roof.SetParent(shell, false);
            roof.localPosition = Spot;
            var r = new Link("Telhado do anexo", roof);
            RealPrep.AnnexRoof(r);
            Triangles += r.Show();

            lamp = new GameObject("Luz do anexo").AddComponent<Light>();
            lamp.transform.SetParent(rig.cam.transform, false);
            (lamp.type, lamp.spotAngle, lamp.innerSpotAngle, lamp.shadows) = (LightType.Spot, 62, 20, LightShadows.None);
            lamp.color = new Color(1, 0.97f, 0.92f);
            lamp.enabled = false;
            // Luz azul de aviso no chão, por baixo da carga da ponte.
            var blue = new GameObject("Aviso da ponte").AddComponent<Light>();
            blue.transform.SetParent(t, false);
            blue.transform.localPosition = new Vector3(Hoist, 5.0f, CraneAt - 0.3f);
            blue.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            (blue.type, blue.spotAngle, blue.innerSpotAngle, blue.range, blue.intensity, blue.shadows) = (LightType.Spot, 7, 3, 7, 12, LightShadows.None);
            blue.color = new Color(0.2f, 0.45f, 1);
        }

        public void Show(bool on)
        {
            t.gameObject.SetActive(on);
            roof.gameObject.SetActive(on);
        }

        // ---------- Entrar, sair e ver ----------

        public void Enter()
        {
            if (!On) (near, far) = (rig.cam.nearClipPlane, rig.cam.farClipPlane);
            rig.cam.nearClipPlane = 0.05f;
            rig.cam.farClipPlane = Mathf.Max(far, 300);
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
                View.Geral => E(0, 1.5f, 0, 34, 300, 48),
                View.Estante => E(4.6f, 1.5f, -12.5f, 7.5f, 70, 5),
                View.Ponte => E(Hoist, 3.2f, CraneAt, 13, 185, 10),
                View.Rolos => E(-3.5f, 0.9f, -12.7f, 6, 290, 45),
                View.Serra => E(-3.5f, 1.1f, -7.4f, 5.2f, 245, 22),
                View.Guilhotina => E(-3.7f, 1.1f, -2.4f, 6.5f, 250, 20),
                View.Desenrolador => E(4.2f, 1.1f, -1.4f, 9, 65, 20),
                View.Moinho => E(-3.6f, 1.2f, 2.4f, 6, 245, 20),
                View.Vidro => E(-3.6f, 1.0f, 8.9f, 7, 240, 28),
                _ => E(2.8f, 1.0f, 11.8f, 9.5f, 115, 22),
            };
        }

        public void Look(View v, bool cut = false)
        {
            Now = v;
            want = Wanted(v);
            if (cut) now = want;
            Texts(v);
            Aim();
        }

        void Texts(View v)
        {
            for (int i = 0; i < views.Count; i++) views[i].EnableInClassList("on", i == (int)v);
            if (title == null) return;
            var (name, a, b) = Info[(int)v];
            title.text = name;
            inn.text = "Entra: " + a;
            outt.text = "Sai: " + b;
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
                if (!blocked && wheel != 0) want.dist = Mathf.Clamp(want.dist * Mathf.Pow(0.87f, Mathf.Clamp(wheel, -4, 4)), 0.5f, 60);
            }
            float a = 1 - Mathf.Exp(-9 * Time.unscaledDeltaTime);
            now.pivot = Vector3.Lerp(now.pivot, want.pivot, a);
            now.dist = Mathf.Lerp(now.dist, want.dist, a);
            now.yaw = Mathf.LerpAngle(now.yaw, want.yaw, a);
            now.pitch = Mathf.Lerp(now.pitch, want.pitch, a);
            Aim();
        }

        // ---------- Interface ----------

        public void BuildUi(VisualElement ui, Action leave)
        {
            panel = Ui.Box("panel", "paint-panel");
            panel.Add(Ui.Text("Pré-processamento", "title"));
            panel.Add(Ui.Text($"Anexo de {RealPrep.HalfW * 2:0} × {RealPrep.HalfD * 2:0} m ao lado do pavilhão. O material chega grande e sai do tamanho das peças. As máquinas ainda não trabalham.", "muted", "wrap"));
            panel.Add(Ui.Text("Ver", "section"));
            int[] rows = { 4, 3, 3 };
            int at = 0;
            for (int r = 0; r < rows.Length; r++)
            {
                var row = Ui.Box("row", "segment", "tight");
                if (r > 0) row.style.marginTop = 4;
                panel.Add(row);
                for (int i = at; i < at + rows[r]; i++)
                {
                    var v = (View)i;
                    var b = Ui.Button(Names[i], () => Look(v), "small");
                    views.Add(b);
                    row.Add(b);
                }
                at += rows[r];
            }
            title = Ui.Text("", "section");
            title.style.marginTop = 8;
            panel.Add(title);
            panel.Add(inn = Ui.Text("", "muted", "wrap"));
            panel.Add(outt = Ui.Text("", "muted", "wrap"));
            var help = Ui.Text("Arrastar roda a vista. A roda aproxima.", "muted", "wrap");
            help.style.marginTop = 8;
            panel.Add(help);
            var row2 = Ui.Box("row", "segment");
            row2.style.marginTop = 8;
            row2.Add(Ui.Button("Voltar ao mapa", leave, "small"));
            panel.Add(row2);
            ui.Add(panel);
            Texts(Now);
        }

        public void Visible(bool on) => panel.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
