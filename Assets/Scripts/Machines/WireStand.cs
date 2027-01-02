using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O rolo de fio de cobre da enroladora, com o modelo de RealWinder: fica na célula do lado contrário ao braço. O fio sai do rolo,
    /// sobe à roldana do mastro e vai à ponta do braço.
    /// </summary>
    public sealed class WireStand
    {
        public static readonly Vector3 At = new Vector3(1, 0, 0);
        readonly Transform reel, coil, mast;
        readonly Transform[] wires = new Transform[3], lamps = new Transform[3];
        float radius = RealWinder.Full;
        bool any = true;

        public WireStand(Transform parent)
        {
            var root = new GameObject("Rolo de fio") { layer = parent.gameObject.layer };
            root.transform.SetParent(parent, false);
            var g = new Part.Group();
            Part.Get("Enroladora, cavalete", k => RealWinder.Stand(k.On)).Show(root.transform, g).localPosition = At;
            reel = Part.Get("Enroladora, rolo", k => RealWinder.Reel(k.On)).Show(root.transform, g);
            reel.localPosition = At + Vector3.up * RealWinder.Shaft;
            coil = Part.Get("Enroladora, fio do rolo", k => RealWinder.Coil(k.On)).Show(reel, g);
            mast = Part.Get("Enroladora, roldana do mastro", k => RealWinder.MastPulley(k.On)).Show(root.transform, g);
            mast.localPosition = At + RealWinder.Mast;
            for (int i = 0; i < 3; i++)
            {
                wires[i] = Part.Get("Enroladora, fio", k => RealWinder.Thread(k.On)).Show(root.transform, g);
                foreach (var r in wires[i].GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                int which = i;
                lamps[i] = Part.Get("Enroladora, luz " + which, k => RealLine.Glow(k.On, which)).Show(root.transform, new Part.Group(), 0, false);
                lamps[i].localPosition = At + RealWinder.Lamp;
            }
            g.Close(root);
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = root.layer;
            Fill(1);
            Loose();
            Light(0);
        }

        static void Span(Transform wire, Vector3 a, Vector3 b)
        {
            var d = b - a;
            wire.localPosition = a;
            if (d.sqrMagnitude > 1e-8f) wire.localRotation = Quaternion.LookRotation(d);
            wire.localScale = new Vector3(1, 1, d.magnitude);
        }

        internal void Light(int on) { for (int i = 0; i < 3; i++) lamps[i].gameObject.SetActive(i == on); }

        /// <summary>Quanto fio tem o rolo, de 0 a 1.</summary>
        internal void Fill(float k)
        {
            k = Mathf.Clamp01(k);
            any = k > 0.001f;
            const float e = RealWinder.Empty * RealWinder.Empty, f = RealWinder.Full * RealWinder.Full;
            radius = Mathf.Sqrt(Mathf.Lerp(e, f, k));
            coil.gameObject.SetActive(any);
            coil.localScale = new Vector3(radius / RealWinder.Full, radius / RealWinder.Full, 1);
            wires[0].gameObject.SetActive(any);
            Vector3 shaft = Vector3.up * RealWinder.Shaft;
            Span(wires[0], At + shaft + (RealWinder.Unreel - shaft) * (radius / RealWinder.Full), At + RealWinder.Eye);
            if (!any) Loose();
        }

        /// <summary>O braço está com outra ponta: o fio fica na roldana.</summary>
        internal void Loose() { wires[1].gameObject.SetActive(false); wires[2].gameObject.SetActive(false); }

        /// <summary>O fio da roldana à ponta do braço, e do bico à peça se a está a enrolar.</summary>
        internal void Follow(Vector3 entry, Vector3 exit, Vector3? piece)
        {
            wires[1].gameObject.SetActive(any);
            wires[2].gameObject.SetActive(any && piece != null);
            if (!any) return;
            Span(wires[1], At + RealWinder.Leave, entry);
            if (piece is Vector3 p) Span(wires[2], exit, p);
        }

        /// <summary>Passou este comprimento de fio, em metros do jogo.</summary>
        internal void Pull(float length)
        {
            reel.localRotation *= Quaternion.Euler(0, 0, length / radius * Mathf.Rad2Deg);
            mast.localRotation *= Quaternion.Euler(0, 0, length / RealWinder.MastWheel * Mathf.Rad2Deg);
        }
    }
}
