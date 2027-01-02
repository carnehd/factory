using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Decoração na zona de testes: os oito primeiros objetos, num canto livre ao fundo, e um painel para ver cada um.
    /// </summary>
    public sealed class DecorBench
    {
        public const int Count = 8;

        /// <summary>De onde se vê cada um: o sítio para onde se olha, a distância, o rumo e a inclinação.</summary>
        static readonly (string name, string text, Vector3 at, float far, float yaw, float pitch)[] all =
        {
            ("Extintor", "Com suporte, sinal por cima e a marca no chão.", new Vector3(13.3f, 0.98f, 7.8f), 4.1f, 14, 8),
            ("Quadro elétrico", "Os tubos sobem pela parede até à calha dos cabos.", new Vector3(11.95f, 1.15f, 7.6f), 5.2f, 3, 8),
            ("Calhas e condutas", "Estão no teto, por isso só se veem de baixo: aqui, ou a andar a pé.", new Vector3(13.3f, 1.75f, 4.6f), 1.2f, 176, -23),
            ("Proteções", "Capa do pilar, barreira baixa e cantos às riscas nos pilares da parede.", new Vector3(10.1f, 0.85f, 5.5f), 6.2f, -48, 12),
            ("Ferramentas", "Cada uma tem a forma dela pintada na placa. Falta uma chave.", new Vector3(7.85f, 1.5f, 7.9f), 3.5f, 9, 5),
            ("Paletes vazias", "Três modelos de palete, repetidos e um pouco tortos.", new Vector3(16.35f, 0.62f, 7.1f), 5.6f, 16, 15),
            ("Sinais", "Só desenhos, sem letras, para servirem em qualquer língua.", new Vector3(10.75f, 1.8f, 7.9f), 3.1f, -16, 5),
            ("Marcas no chão", "Pneus e óleo. O óleo fresco reflete, o velho já secou.", new Vector3(13.7f, 0, 3.6f), 6.4f, 6, 33)
        };

        public static string Name(int i) => all[i].name;

        readonly Action<int> look;
        readonly Action shown;
        readonly Camera cam;
        readonly List<Button> buttons = new List<Button>();
        VisualElement panel;
        Label text;
        Button open, hide;
        bool up, above;

        public readonly Transform t;
        /// <summary>Cada objeto, pela ordem dos botões, e quantos triângulos tem.</summary>
        public readonly Transform[] items = new Transform[Count];
        public readonly int[] triangles = new int[Count];
        /// <summary>Aquilo em que se bate, a pé ou de empilhadora.</summary>
        public readonly List<Transform> solid = new List<Transform>();
        public bool Open { get; private set; }
        public int Now { get; private set; } = -1;
        public bool Shown { get; private set; } = true;

        /// <param name="wall">Sítio da parede do fundo, em z.</param>
        /// <param name="look">Pede para olhar para um objeto.</param>
        /// <param name="shown">O painel abriu ou fechou.</param>
        public DecorBench(Transform stage, float wall, Camera cam, Action<int> look, Action shown)
        {
            (this.cam, this.look, this.shown) = (cam, look, shown);
            t = new GameObject("Decoração").transform;
            t.SetParent(stage, false);
            for (int i = 0; i < Count; i++)
            {
                items[i] = new GameObject(all[i].name).transform;
                items[i].SetParent(t, false);
            }
            // Encostado à parede, virado para dentro.
            Transform Hang(Transform o, float x)
            {
                o.localPosition = new Vector3(x, 0, wall);
                o.localRotation = Quaternion.Euler(0, 180, 0);
                return o;
            }
            void Add(int i, int more) => triangles[i] += more;

            // Vigas do teto: estão a meio dos pilares e correm ao longo de z.
            const float beam0 = 10.05f, beam1 = 14.85f, under = 6.02f, cabinet = 12.3f;
            Hang(RealDecor.Extinguisher(items[0]), 13.62f);
            Add(0, RealDecor.Triangles);
            solid.Add(Hang(RealDecor.Cabinet(items[1]), cabinet));
            Add(1, RealDecor.Triangles);
            Hang(RealDecor.Ceiling(items[2], 18, under, cabinet - beam1, cabinet - beam0), cabinet);
            Add(2, RealDecor.Triangles);
            var pillar = RealDecor.Pillar(items[3], under);
            pillar.localPosition = new Vector3(beam0, 0, 5.25f);
            Add(3, RealDecor.Triangles);
            var barrier = RealDecor.Barrier(items[3], 1.5f);
            barrier.localPosition = new Vector3(10.1f, 0, 4.02f);
            Add(3, RealDecor.Triangles);
            solid.AddRange(new[] { pillar, barrier });
            foreach (float x in new[] { 10f, 14.75f }) { solid.Add(Hang(RealDecor.Corner(items[3]), x)); Add(3, RealDecor.Triangles); }
            Hang(RealDecor.Tools(items[4]), 8.1f);
            Add(4, RealDecor.Triangles);
            Pallets(items[5], wall);
            Hang(RealDecor.Signs(items[6]), 10.95f);
            Add(6, RealDecor.Triangles);
            Marks(items[7]);
            foreach (int i in new[] { 5, 7 }) foreach (var f in items[i].GetComponentsInChildren<MeshFilter>()) Add(i, (int)f.sharedMesh.GetIndexCount(0) / 3);
        }

        void Pallets(Transform parent, float wall)
        {
            var high = RealDecor.Stack(parent, 10, 3);
            high.localPosition = new Vector3(17.5f, 0, wall - 0.78f);
            var low = RealDecor.Stack(parent, 3, 20);
            low.localPosition = new Vector3(16.34f, 0, wall - 0.82f);
            low.localRotation = Quaternion.Euler(0, 90, 0);
            // Uma ao alto, encostada à parede.
            var lean = RealDecor.Pallet(parent, 1);
            const float tilt = 9;
            lean.localRotation = Quaternion.Euler(-tilt, 0, 0) * Quaternion.Euler(0, 180, 0) * Quaternion.Euler(90, 0, 0) * Quaternion.Euler(0, 90, 0);
            float foot = 0.6f * Mathf.Cos(tilt * Mathf.Deg2Rad) + RealDecor.PalletHigh * Mathf.Sin(tilt * Mathf.Deg2Rad);
            lean.localPosition = new Vector3(15.4f, foot, wall - 0.2f - 0.6f * Mathf.Sin(tilt * Mathf.Deg2Rad));
            solid.AddRange(new[] { high, low, lean });
            var k = new RealSaw.Link("Riscas", parent);
            RealDecor.Frame(k, 16.6f, wall - 0.78f, 3.2f, 1.42f);
            k.Show();
            foreach (var r in k.t.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void Marks(Transform parent)
        {
            // Uma empilhadora sobe o corredor e vira para as paletes.
            var rubber = new RealDecor.Marks();
            List<Vector2> Turn(Vector2 centre, float r, float from, float to, float straight)
            {
                var l = new List<Vector2>();
                for (int i = 0; i <= 8; i++) l.Add(centre + new Vector2(-r, -straight * (1 - i / 8f)));
                for (int i = 1; i <= 36; i++) { float a = Mathf.Lerp(from, to, i / 36f) * Mathf.Deg2Rad; l.Add(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r); }
                return l;
            }
            var mid = new Vector2(16.5f, 2.15f);
            rubber.Tyre(Turn(mid, 3.45f, 180, 92, 2.6f), 0.17f, 0.85f).Tyre(Turn(mid, 2.45f, 180, 98, 2.2f), 0.17f, 0.95f);
            rubber.Tyre(Turn(mid + new Vector2(-0.35f, 0.1f), 3.05f, 180, 118, 1.2f), 0.15f, 0.4f);
            foreach (float x in new[] { 0, 0.98f }) rubber.Tyre(new[] { new Vector2(11.7f + x, 1.3f), new Vector2(11.71f + x, 1.9f), new Vector2(11.73f + x, 2.5f), new Vector2(11.76f + x, 3) }, 0.17f, 1, 0.3f);
            rubber.Show("Pneus", parent, "RealTyre");
            var oil = new RealDecor.Marks().Oil(new Vector2(12.55f, 4.35f), 0.95f, 0.6f, false, 0.9f).Oil(new Vector2(14.55f, 1.75f), 0.6f, 2.2f, false, 0.6f).Oil(new Vector2(13.45f, 5), 0.8f, 1.1f, true);
            for (int i = 0; i < 6; i++) oil.Oil(new Vector2(13.45f - 0.46f - i * 0.16f, 5 - 0.06f * i * i * 0.28f - 0.02f), 0.075f - i * 0.007f, i * 1.7f, true);
            oil.Show("Óleo", parent, "RealOil");
        }

        // ---------- Ver ----------

        /// <summary>Aponta a câmara a um dos objetos.</summary>
        public void Look(CameraRig rig, int i)
        {
            Now = i;
            var v = all[i];
            rig.ShowFrom(RealBeltBench.Stage + v.at, v.far, v.yaw, v.pitch);
            up = i == 2;
            Roof();
            text.text = v.text;
            for (int b = 0; b < Count; b++) buttons[b].EnableInClassList("on", b == i);
        }

        /// <summary>Deixa de olhar para o teto, que visto de cima taparia tudo.</summary>
        public void Forget()
        {
            (up, Now) = (false, -1);
            Roof();
            foreach (var b in buttons) b.EnableInClassList("on", false);
        }

        void Roof()
        {
            bool want = up && cam.transform.position.y - RealBeltBench.Stage.y < 5;
            if (want == above) return;
            above = want;
            if (want) cam.cullingMask |= 1 << FloorMirror.Ceiling;
            else cam.cullingMask &= ~(1 << FloorMirror.Ceiling);
        }

        public void Tick() { if (up) Roof(); }

        // ---------- Interface ----------

        /// <summary>O botão do painel da esquerda.</summary>
        public VisualElement Switch()
        {
            var row = Ui.Box("row", "segment", "tight");
            row.Add(open = Ui.Button("Ver objetos", () => { Show(!Open); if (Open) look(Now < 0 ? 0 : Now); }, "small"));
            row.Add(hide = Ui.Button("Esconder", () => Hide(Shown), "small"));
            return row;
        }

        public void Hide(bool on)
        {
            Shown = !on;
            t.gameObject.SetActive(Shown);
            hide.text = Shown ? "Esconder" : "Mostrar";
        }

        public void Show(bool on)
        {
            if (on && !Shown) Hide(false);
            if (!on) Forget();
            Open = on;
            open.EnableInClassList("on", on);
            shown();
        }

        public void BuildUi(VisualElement ui)
        {
            panel = Ui.Box("panel", "paint-panel");
            panel.Add(Ui.Text("Decoração", "title"));
            VisualElement row = null;
            for (int i = 0; i < Count; i++)
            {
                int n = i;
                if (i % 2 == 0) panel.Add(row = Ui.Box("row", "segment", "tight"));
                var b = Ui.Button(all[i].name, () => look(n), "small");
                buttons.Add(b);
                row.Add(b);
            }
            panel.Add(text = Ui.Text("", "muted", "wrap"));
            text.style.minHeight = 44;
            text.style.marginTop = 8;
            panel.Add(Ui.Button("Fechar", () => Show(false), "small"));
            ui.Add(panel);
        }

        public void Visible(bool on) => panel.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
