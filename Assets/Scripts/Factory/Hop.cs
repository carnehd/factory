using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// O mini elevador: três células a direito, com a do meio livre para os tapetes de baixo. A primeira mesa sobe a peça, um tapete curto
    /// passa-a por cima, e a segunda desce-a. Leva até três peças: uma a subir, uma a passar e uma a descer.
    /// </summary>
    public sealed partial class Crossover
    {
        /// <summary>Metros por segundo das mesas, e quanto ganham por segundo.</summary>
        const float Climbing = 1.5f, Gaining = 5;
        const float HopLongest = RealHop.TableHalf * 2 - 0.02f, HopWidest = 0.66f;

        /// <summary>Quantas alturas sobe, de 1 a 3, como os tapetes altos.</summary>
        public readonly int decks = 1;
        float Rise => RealHop.Rise(decks);

        /// <summary>z é o sítio ao longo da linha, a contar do tapete de baixo: para em -1 na mesa que sobe, em 0 na passagem e em 1 na mesa que desce.</summary>
        sealed class Rider { public PartItem item; public float z; }
        /// <summary>A da frente primeiro.</summary>
        readonly List<Rider> riders = new List<Rider>();
        /// <summary>A que altura vai cada mesa, de 0 a 1, e a velocidade dela. A que sobe espera em baixo, e a que desce em cima.</summary>
        readonly float[] high = { 0, 1 }, pace = new float[2];
        /// <summary>Quanto andou cada tela.</summary>
        readonly float[] ran = new float[3];
        /// <summary>O que falta sair da segunda mesa, da peça que já é de quem vem a seguir.</summary>
        float tail;
        bool still;
        readonly HopBody hop;

        bool HopFree => !off && reserved == null && high[0] == 0 && (riders.Count == 0 || riders[riders.Count - 1].z > -0.5f);

        void HopEnter(PartItem i, float overshoot)
        {
            riders.Add(new Rider { item = i, z = Mathf.Min(-1, overshoot - 1.5f) });
            HopPlace(riders[riders.Count - 1]);
        }

        void HopTick(float dt)
        {
            still = true;
            if (off && next == null) { stuck = 0; HopShow(); return; }
            float step = Speed * dt;
            bool waits = false;
            Rider front = null;
            foreach (var r in riders)
            {
                float to = r.z < -1 ? -1 : r.z < 0 ? 0 : r.z < 1 ? 1 : 9;
                bool go = r.z == -1 ? high[0] == 1 && (front == null || front.z > 0)
                    : r.z == 0 ? high[1] == 1 && front == null && tail <= 0
                    : r.z != 1 || next != null;
                if (r.z == 1 && !go && high[1] == 0) waits = !(go = Leave(r.item));
                front = r;
                if (!go) continue;
                r.z = Mathf.Min(to, r.z + step);
                r.item.Halves(out float half, out _);
                for (int b = 0; b < 3; b++)
                {
                    float mid = (b - 1) * 1f, reach = b == 1 ? RealHop.SpanHalf : RealHop.TableHalf;
                    if (r.z + half > mid - reach && r.z - half < mid + reach) Run(b, step);
                }
            }
            stuck = waits ? stuck + dt : 0;
            if (tail > 0) { tail -= step; Run(2, step); }
            if (riders.Count > 0 && riders[0].z > 1 && riders[0] is Rider first)
            {
                first.item.Halves(out float half, out _);
                float edge = 1 + RealHop.TableHalf + half + 0.01f, end = next is Belt ? Mathf.Max(1.5f, edge) : 1.5f;
                if (first.z >= end)
                {
                    riders.RemoveAt(0);
                    Made++;
                    tail = Mathf.Max(0, edge - end);
                    HopPlace(first);
                    Pass(first.item, 0, first.z - 1.5f);
                }
            }
            bool up = false, down = tail > 0;
            foreach (var r in riders)
            {
                r.item.Halves(out float half, out _);
                up |= r.z >= -1 && r.z - half < -1 + RealHop.TableHalf + 0.01f;
                down |= r.z >= 1;
            }
            Climb(0, up ? 1 : 0, dt);
            Climb(1, down ? 0 : 1, dt);
            if (still) { HopShow(); return; }
            foreach (var r in riders) HopPlace(r);
            HopShow();
        }

        void Run(int belt, float step) { ran[belt] = Mathf.Repeat(ran[belt] + step, 1000); still = false; }

        /// <summary>Arranca e trava devagar, e para mesmo no sítio.</summary>
        void Climb(int table, float to, float dt)
        {
            float left = (to - high[table]) * Rise, far = Mathf.Abs(left);
            if (far == 0) return;
            still = false;
            float most = Mathf.Min(Climbing, Mathf.Sqrt(2 * Gaining * far));
            pace[table] = Mathf.Clamp(Mathf.MoveTowards(pace[table], most * Mathf.Sign(left), Gaining * dt), -most, most);
            if (far < 0.002f) (high[table], pace[table]) = (to, 0);
            else high[table] = Mathf.Clamp01(high[table] + pace[table] * dt / Rise);
        }

        void HopPlace(Rider r)
        {
            float up = r.z < -0.5f ? high[0] : r.z > 0.5f ? high[1] : 1;
            r.item.t.SetPositionAndRotation(FactoryGrid.World(cell) + Dir.World(rot) * r.z + Vector3.up * (BeltPath.Top + up * Rise + r.item.HalfHeight), Dir.Yaw(rot) * Quaternion.Euler(0, r.item.twist, 0));
        }

        bool shown;
        void HopShow()
        {
            bool bad = off || Blocked || Refusing != null;
            if (still && shown && hop.Bad == bad) return;
            shown = hop.Pose(high, ran, bad);
        }

        void HopPack(List<Moving> to)
        {
            to.Add(new Moving { spot = 9, x = high[0], y = high[1], at = new Vector3(pace[0], pace[1], tail) });
            foreach (var r in riders) to.Add(new Moving { item = r.item, b = r == riders[0] && next != null ? 1 : 0, x = r.z });
        }

        void HopUnpack(Moving f)
        {
            if (f.spot == 9)
            {
                (high[0], high[1], pace[0], pace[1], tail) = (Mathf.Clamp01(f.x), Mathf.Clamp01(f.y), f.at.x, f.at.y, f.at.z);
                (still, shown) = (false, false);
                HopShow();
                return;
            }
            riders.Add(new Rider { item = f.item, z = f.x });
            held |= f.b == 1;
            HopPlace(riders[riders.Count - 1]);
        }

        /// <summary>Tira as peças daqui, com o estado das mesas, para as pôr noutro igual com outra altura.</summary>
        internal List<Moving> TakeOut()
        {
            var all = new List<Moving>();
            HopPack(all);
            if (riders.Count > 0) next?.Unreserve(riders[0].item);
            riders.Clear();
            next = null;
            return all;
        }
        internal void PutBack(List<Moving> all) { foreach (var f in all) HopUnpack(f); Rejoin(); }

        /// <summary>A altura livre por cima de um tapete que passe aqui por baixo, a esta altura.</summary>
        internal float Under(int deck) => Hops ? (decks - deck - 1) * FactoryGrid.DeckHeight + Clear : Clear;

        internal (float up, float down) Tables => (high[0], high[1]);
    }

    /// <summary>O modelo do mini elevador, com as mesas, as telas, as calhas dos cabos e o sinal à parte.</summary>
    sealed class HopBody
    {
        readonly int decks;
        readonly Part.Group g = new Part.Group();
        readonly Transform[] tables = new Transform[2], seams = new Transform[3];
        readonly RealRun[] chains = new RealRun[2];
        readonly Renderer[] cloths = new Renderer[3];
        readonly MaterialPropertyBlock slide = new MaterialPropertyBlock();
        readonly GameObject green, red;
        static readonly int Slide = Shader.PropertyToID("_BaseMap_ST");
        bool posed;
        public bool Bad { get; private set; }

        public HopBody(int decks, Transform parent)
        {
            this.decks = decks;
            var root = new GameObject("Modelo").transform;
            root.SetParent(parent, false);
            Transform Of(string n, System.Action<Link> make, Transform to = null, bool both = true) => Part.Get("Cruzar, mini elevador, " + n, make).Show(to ? to : root, g, 0, both);
            Of("armação " + decks, k => RealHop.Frame(k, decks));
            for (int i = 0; i < 2; i++)
            {
                int inner = i == 0 ? 1 : -1;
                tables[i] = Of("mesa " + (i + 1), k => RealHop.Table(k, inner));
                chains[i] = new RealRun("Calha dos cabos", root, "RealBlack", RealHop.ChainPitch, RealHop.Links(decks), Vector3.forward,
                    new System.Action<Mold>[] { m => RealLift.CableLink(m, RealHop.ChainPitch, 0.036f, 0.022f) }, new Vector3(0, 0, -inner * RealHop.ChainZ));
                foreach (var r in chains[i].go.GetComponentsInChildren<Renderer>()) g.Near(r);
            }
            for (int i = 0; i < 3; i++)
            {
                var to = i == 1 ? root : tables[i / 2];
                cloths[i] = Kit.Show("Tela", to, RealHop.Cloth(i == 1 ? RealHop.SpanHalf : RealHop.TableHalf), Mats.Sample("RealBelt")).GetComponent<Renderer>();
                if (i == 1) cloths[i].transform.localPosition = Vector3.up * (BeltPath.Top + RealHop.Rise(decks));
                g.Near(cloths[i]);
                g.Far(cloths[i]);
                seams[i] = Of("emenda", RealHop.Seam, cloths[i].transform, false);
            }
            green = Of("luz verde " + decks, k => RealHop.Lamp(k, decks, true)).gameObject;
            red = Of("luz vermelha " + decks, k => RealHop.Lamp(k, decks, false)).gameObject;
            g.Close(root.gameObject);
        }

        /// <summary>Falso se ninguém está a ver, e por isso nada mexeu.</summary>
        public bool Pose(float[] high, float[] ran, bool bad)
        {
            if (posed && !g.Seen) return false;
            posed = true;
            Bad = bad;
            green.SetActive(!bad);
            red.SetActive(bad);
            for (int i = 0; i < 2; i++)
            {
                float y = BeltPath.Top + high[i] * RealHop.Rise(decks);
                tables[i].localPosition = new Vector3(0, y, i * 2 - 1);
                chains[i].Set(y, 0, s => RealHop.ChainAt(decks, y, s));
            }
            for (int i = 0; i < 3; i++)
            {
                slide.SetVector(Slide, new Vector4(1, 1, 0, -Mathf.Repeat(ran[i], 1)));
                cloths[i].SetPropertyBlock(slide);
                // A emenda dá a volta à tela: só se vê enquanto vai por cima.
                float half = (i == 1 ? RealHop.SpanHalf : RealHop.TableHalf) - 0.02f, at = Mathf.Repeat(ran[i] + half, half * 4) - half;
                bool on = Mathf.Abs(at) < half - RealHop.SeamHalf;
                if (seams[i].gameObject.activeSelf != on) seams[i].gameObject.SetActive(on);
                if (on) seams[i].localPosition = new Vector3(0, 0, at);
            }
            return true;
        }
    }
}
