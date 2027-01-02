using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>Uma máquina com o seu próprio trabalho, sem o braço de ferramentas: as de vidro e o forno de plástico.</summary>
    interface IWorkCell
    {
        bool HasRoom { get; }
        bool Empty { get; }
        bool Blocked { get; }
        int Processed { get; }
        string Skipped { get; }
        void Dress();
        void Receive(PartItem item);
        void Tick(float dt);
        void Pack(List<Moving> to);
        void Unpack(Moving f);
        void Rejoin(System.Func<int, PartItem, bool> hold);
        PartItem ReservedAt(int slot);
        void Destroy();
    }

    /// <summary>
    /// O forno de plástico, com o modelo de RealInject: 3 células ao comprido de X, com o tapete na do meio, e o depósito de grão
    /// atrás do lado de injetar. Fecha o molde, injeta, arrefece, abre, empurra as peças e deixa-as cair no tapete, onde se põem
    /// de pé e saem uma a uma para +Z. Gasta o grão das peças quando elas nascem: uma volta a meio não perde nada.
    /// </summary>
    public sealed class PlasticCell : IWorkCell
    {
        const float S = PartItem.Scale, T = BeltPath.Top, Feed = 1.6f, End = 0.5f;

        readonly Transform root;
        readonly IMachineHost host;
        readonly Transform plate;
        readonly Transform[] joints = new Transform[2];
        readonly Renderer near;
        Transform grain;
        Transform still, moving, strip;
        string fitted;
        ToolStep mould;
        PartShape made;
        float[] rows;

        enum Phase { Parado, Fecha, Injeta, Arrefece, Abre, Empurra, Cai, Sai }
        Phase phase;
        float u, travelled, stuck, face = RealInject.Face - RealInject.Stroke, pushed;
        readonly List<PartItem> pieces = new List<PartItem>();
        PartItem reserved;

        public bool HasRoom => false;
        public bool Empty => phase == Phase.Parado && pieces.Count == 0;
        public bool Blocked { get; private set; }
        public int Processed { get; private set; }
        public string Skipped { get; private set; }
        public PartItem ReservedAt(int slot) => slot == 0 ? reserved : null;
        /// <summary>Para os ensaios: a volta, e quanto falta para o molde estar fechado.</summary>
        internal string Doing => phase.ToString();
        internal float Gap => RealInject.Face - face;

        // ---------- O modelo ----------

        /// <summary>Tudo o que está parado, e o depósito sem o grão, que sobe e desce.</summary>
        public static GameObject Body(MachineBlueprint bp, Transform parent)
        {
            var root = new GameObject("Forno de plástico " + bp.name);
            root.transform.SetParent(parent, false);
            root.layer = parent.gameObject.layer;
            var g = new Part.Group();
            Part.Get("Plástico, corpo", k => RealInject.Body(k.On)).Show(root.transform, g, bp.color);
            Part.Get("Plástico, depósito", k => Only(k, false)).Show(root.transform, g, bp.color);
            g.Close(root);
            if (!arrows)
            {
                arrows = new Kit().Arrow(new Vector3(1, 0.012f, -1.6f), 0, 0.3f, Outlet.In).ToMesh("Setas do plástico", out arrowMats);
                Kit.Share(arrows);
            }
            Kit.Show("Setas", root.transform, arrows, arrowMats);
            return root;
        }
        static Mesh arrows;
        static Material[] arrowMats;

        const string Pellets = "RealPellets";
        /// <summary>O depósito, só com o grão ou só sem ele.</summary>
        static void Only(Link k, bool grain)
        {
            var rest = new Link();
            RealInject.Deposit((m, o, x, y, z) => (m == Pellets == grain ? k : rest).On(m, o, x, y, z));
        }

        /// <summary>A luz da coluna.</summary>
        internal static GameObject Lamp(Transform root, int which)
        {
            var t = Part.Get("Plástico, luz " + which, k => RealLine.Glow(k.On, which)).Show(root, new Part.Group(), 0, false);
            t.localPosition = RealInject.Lamp;
            return t.gameObject;
        }

        internal PlasticCell(MachineBlueprint bp, Transform root, IMachineHost host)
        {
            (this.root, this.host) = (root, host);
            var g = new Part.Group();
            plate = Part.Get("Plástico, prato", k => RealInject.Platen(k.On)).Show(root, g, bp.color);
            grain = Part.Get("Plástico, grão", k => Only(k, true)).Show(root, g, 0, false);
            for (int i = 0; i < 2; i++) joints[i] = Part.Get("Plástico, emenda", k => RealLine.Joint(k.On)).Show(root, g);
            var near0 = new GameObject("Partes");
            near0.transform.SetParent(root, false);
            g.Close(near0);
            near = plate.GetComponentInChildren<Renderer>();
            Fit(bp.steps.Count > 0 ? bp.steps[0] : Plastic.Step());
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = root.gameObject.layer;
            Pose();
            Fill(1);
        }

        /// <summary>Monta o molde desta peça. Se ela não sai de molde nenhum, fica o que lá estava.</summary>
        internal void Fit(ToolStep s)
        {
            mould = s;
            Skipped = Plastic.Why(s);
            made = Skipped == null ? Plastic.Made(s) : null;
            string key = s.Key();
            if (made == null && still != null || key == fitted) return;
            fitted = key;
            var use = made != null ? s : Plastic.Step();
            int n = Plastic.Count(use);
            rows = RealInject.Rows(n);
            var h = Plastic.Hole(use);
            foreach (var t in new[] { still, moving, strip }) if (t) Kit.DestroyTree(t.gameObject);
            string id = made != null ? key : "";
            var g = new Part.Group();
            still = Part.Get("Molde parado " + id, k => RealInject.Fixed(k.On, n, h)).Show(root, g);
            moving = Part.Get("Molde que anda " + id, k => RealInject.Moving(k.On, n, h)).Show(plate, g);
            strip = Part.Get("Extrator " + id, k => RealInject.Stripper(k.On, n, h)).Show(plate, g);
            g.Close(still.gameObject);
            foreach (var o in new[] { still, moving, strip }) foreach (var t in o.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = root.gameObject.layer;
            Pose();
        }

        public void Dress() { }
        public void Receive(PartItem item) => item.Destroy();

        /// <summary>O grão que se vê no depósito, de 0 a 1.</summary>
        internal void Fill(float full)
        {
            full = Mathf.Clamp01(full);
            bool any = full > 0.001f;
            if (grain.gameObject.activeSelf != any) grain.gameObject.SetActive(any);
            // Abaixo da cinta a caixa aperta em funil, e o monte fica mais estreito.
            float y = -0.52f * (1 - full), k = Mathf.Lerp(0.3f, 1, Mathf.InverseLerp(0.26f, 0.56f, 0.86f + y));
            var c = RealInject.Bin;
            grain.localPosition = new Vector3(c.x * (1 - k), y, c.z * (1 - k));
            grain.localScale = new Vector3(k, 1, k);
        }

        // ---------- O trabalho ----------

        static float Ease(float k) => Mathf.SmoothStep(0, 1, k);

        void Pose()
        {
            plate.localPosition = Vector3.right * face;
            if (strip) strip.localPosition = Vector3.right * pushed;
            for (int i = 0; i < 2; i++)
            {
                // Um tapete de uma célula só: as duas emendas ficam em lados contrários da volta.
                joints[i].localPosition = RealLine.JointAt(travelled + i * 0.95f, -0.5f, 0.5f, out var q);
                joints[i].localRotation = q;
            }
        }

        float Need => made.volume * rows.Length;

        public void Tick(float dt)
        {
            bool before = phase != Phase.Parado || pieces.Count > 0;
            Step(dt);
            if (before && near.isVisible) Pose();
        }

        void Step(float dt)
        {
            stuck = phase == Phase.Sai && reserved == null && pieces.Count > 0 ? stuck + dt : 0;
            Blocked = stuck > 1.2f;
            switch (phase)
            {
                case Phase.Parado:
                    if (made == null || !host.Grain(Need, false)) return;
                    (phase, u) = (Phase.Fecha, 0);
                    break;
                case Phase.Fecha:
                    u += dt / Plastic.Shut;
                    face = Mathf.Lerp(RealInject.Face - RealInject.Stroke, RealInject.Face, Ease(u));
                    pushed = Mathf.Min(pushed, RealInject.Strip * (1 - Ease(u * 2)));
                    if (u >= 1) Next();
                    break;
                case Phase.Injeta: if ((u += dt / Plastic.Inject) >= 1) Next(); break;
                case Phase.Arrefece:
                    u += dt / Plastic.Cool(mould);
                    if (u < 1) break;
                    // Alguém o esvaziou entretanto: o molde abre sem nada.
                    if (host.Grain(Need, true)) Born();
                    Next();
                    break;
                case Phase.Abre:
                    u += dt / Plastic.Open;
                    face = Mathf.Lerp(RealInject.Face, RealInject.Face - RealInject.Stroke, Ease(u));
                    Hang();
                    if (u >= 1) Next();
                    break;
                case Phase.Empurra:
                    u += dt / Plastic.Push;
                    pushed = RealInject.Strip * Ease(u);
                    Hang();
                    if (u >= 1) Next();
                    break;
                case Phase.Cai:
                    u += dt / Plastic.Fall;
                    Drop();
                    if (u < 1) break;
                    Processed += pieces.Count;
                    Next();
                    break;
                case Phase.Sai:
                    Roll(dt);
                    if (pieces.Count > 0) { u = 0; break; }
                    // A última ainda vai a passar por baixo do molde.
                    if ((u += dt) > 0.3f) (phase, u) = (Phase.Parado, 0);
                    break;
            }
        }

        void Next() { phase++; u = 0; }

        void Born()
        {
            foreach (float _ in rows) pieces.Add(new PartItem(made, root) { Heat = Plastic.Heat });
            Hang();
        }

        static readonly Quaternion aside = Quaternion.Euler(0, 0, 90);
        Vector3 Held(int i) => new Vector3(face + pushed + made.size.y * 0.5f * S, RealInject.Floor + made.size.x * 0.5f * S, rows[i]);

        /// <summary>Agarradas ao macho, com a boca para o lado que abre.</summary>
        void Hang()
        {
            for (int i = 0; i < pieces.Count; i++) { pieces[i].t.localPosition = Held(i); pieces[i].t.localRotation = aside; }
        }

        /// <summary>Caem no tapete e põem-se de pé, com a boca para cima.</summary>
        void Drop()
        {
            float drop = Mathf.Min(1, u / 0.25f), tilt = Ease(Mathf.InverseLerp(0.2f, 1, u)), a = (1 - tilt) * Mathf.PI / 2;
            // A meia altura da caixa em que a peça cabe, enquanto roda: assenta sempre no tapete.
            float half = (Mathf.Abs(Mathf.Sin(a)) * made.size.x + Mathf.Abs(Mathf.Cos(a)) * made.size.y) * 0.5f * S;
            for (int i = 0; i < pieces.Count; i++)
            {
                var from = Held(i);
                float floor = Mathf.Lerp(RealInject.Floor, T, drop * drop);
                pieces[i].t.localPosition = new Vector3(Mathf.Lerp(from.x, 0, tilt), floor + half, from.z);
                pieces[i].t.localRotation = Quaternion.Euler(0, 0, 90 * (1 - tilt));
            }
        }

        /// <summary>O tapete leva-as todas ao mesmo tempo. Para quando a da frente não tem lugar no tapete a seguir.</summary>
        void Roll(float dt)
        {
            if (pieces.Count == 0) return;
            pieces.Sort((a, b) => b.t.localPosition.z.CompareTo(a.t.localPosition.z));
            var first = pieces[0];
            if (reserved == null && host.TryReserveOut(0, first)) reserved = first;
            float step = dt * Feed, z = first.t.localPosition.z + step;
            if (reserved == null && z > Mathf.Max(End - 0.06f, 0)) return;
            foreach (var p in pieces) p.t.localPosition = new Vector3(0, ToolVisual.Center(p.Shape).y, p.t.localPosition.z + step);
            travelled += step;
            if (z < End) return;
            pieces.RemoveAt(0);
            reserved = null;
            first.offset = root.TransformVector(first.t.localPosition - new Vector3(0, ToolVisual.Center(first.Shape).y, End));
            host.PushOut(0, first);
        }

        // ---------- Gravar ----------

        /// <summary>As peças gravam-se já pousadas: ao abrir, o molde recomeça a volta depois de elas saírem.</summary>
        void IWorkCell.Pack(List<Moving> to)
        {
            foreach (var p in pieces) to.Add(new Moving { item = p, b = p == reserved ? 1 : 0, at = new Vector3(0, 0, p.t.localPosition.z) });
        }

        void IWorkCell.Unpack(Moving f)
        {
            var t = f.item.t;
            t.SetParent(root, true);
            t.localScale = Vector3.one * S;
            t.localRotation = Quaternion.identity;
            f.item.offset = Vector3.zero;
            t.localPosition = ToolVisual.Center(f.item.Shape) + Vector3.forward * f.at.z;
            pieces.Add(f.item);
            if (f.b == 1) reserved = f.item;
            (phase, u) = (Phase.Sai, 0);
        }

        void IWorkCell.Rejoin(System.Func<int, PartItem, bool> hold) { if (reserved != null && !hold(0, reserved)) reserved = null; }

        public void Destroy()
        {
            foreach (var p in pieces) p.Destroy();
            pieces.Clear();
        }
    }
}
