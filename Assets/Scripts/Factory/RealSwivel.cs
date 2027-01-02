using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Mesa de rodas viradoras, onde os tapetes se dividem ou se juntam. Cada roda tem motor e vira-se por si para o lado para onde a peça
    /// vai: é o que deixa uma peça seguir em frente, para a esquerda ou para a direita sem parar. A chapa entre as rodas segura as peças pequenas.
    /// </summary>
    sealed class RealSwivel
    {
        const float T = BeltPath.Top, R = 0.066f, Axle = T - 0.001f - R, Half = 0.0225f, Pitch = 0.18f;
        /// <summary>Topo da chapa e das coroas onde as rodas se viram. As rodas saem 17 mm acima da chapa.</summary>
        const float Sheet = T - 0.018f, Crown = T - 0.0155f;
        const int Side = 4;
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static Mesh wheel, slot, all;

        /// <summary>Uma peça em cima da mesa: onde está e como anda, por cada célula que o tapete anda.</summary>
        internal struct Load
        {
            public Vector3 at, go;
            public float yaw, spin, halfX, halfZ;
            /// <summary>A saída já escolhida na mesa, a contar de 1, ou zero.</summary>
            public int exit;
        }

        sealed class Wheel
        {
            public Transform seat, tyre;
            public Vector3 at;
            /// <summary>Para onde está virada, quanto já rodou, e o que falta andar até voltar à posição de receber.</summary>
            public float yaw, roll, hold, shown = float.NaN;
        }

        readonly Wheel[] wheels = new Wheel[Side * Side];
        readonly Transform t;
        internal readonly List<Renderer> near = new List<Renderer>();
        internal readonly Renderer far;

        internal int Triangles => ((int)wheel.GetIndexCount(0) + (int)slot.GetIndexCount(0)) / 3 * wheels.Length;

        /// <summary>A chapa, com as coroas: não mexe, junta-se à estrutura do cruzamento.</summary>
        internal static void Table(RealSaw.Link k)
        {
            k.On("RealPanelGrey", Y * Sheet, X, Z, -Y).Plate(Mold.Rect(0.752f, 0.752f, 0.006f), 0, 0.006f, 0.001f, 1);
            foreach (int s in new[] { -1, 1 })
                foreach (int e in new[] { -1, 1 })
                    k.On("RealBolt", new Vector3(s * 0.35f, Sheet, e * 0.18f), X, Z, Y).Bolt(0.013f, s + e * 2);
            for (int i = 0; i < Side * Side; i++)
            {
                var c = Seat(i) + Y * Sheet;
                k.On("RealSteel", c, X, Z, Y).Turn(30, (-0.003f, 0.083f), (Crown - Sheet - 0.0008f, 0.083f), (Crown - Sheet, 0.082f), (Crown - Sheet, 0.075f), (Crown - Sheet - 0.001f, 0.0742f), (Crown - Sheet - 0.001f, 0));
            }
        }

        static Vector3 Seat(int i) => new Vector3((i % Side - (Side - 1) / 2f) * Pitch, 0, (i / Side - (Side - 1) / 2f) * Pitch);

        internal RealSwivel(Transform cell)
        {
            t = cell;
            if (!wheel)
            {
                Kit.Share(wheel = Tyre(new Mold()).Mesh("Roda"));
                Kit.Share(slot = Slot(new Mold()).Mesh("Rasgo"));
                var m = new Mold();
                for (int i = 0; i < Side * Side; i++) Tyre(m, Seat(i) + Y * Axle);
                Kit.Share(all = m.Mesh("Rodas"));
            }
            for (int i = 0; i < wheels.Length; i++)
            {
                var w = wheels[i] = new Wheel { at = Seat(i), roll = i * 37 % 45 };
                var s = Kit.Show("Rasgo", t, slot, Mats.Sample("RealBlack"));
                var y = Kit.Show("Roda", s.transform, wheel, Mats.Sample("RealPaintOrange"));
                (w.seat, w.tyre) = (s.transform, y.transform);
                w.seat.localPosition = w.at;
                w.tyre.localPosition = Y * Axle;
                near.Add(s.GetComponent<Renderer>());
                near.Add(y.GetComponent<Renderer>());
            }
            far = Kit.Show("Rodas", t, all, Mats.Sample("RealPaintOrange")).GetComponent<Renderer>();
            foreach (var r in near) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            far.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var w in wheels) Turn(w);
        }

        /// <summary>Roda de poliuretano com ranhuras, deitada ao longo de X. No sítio, o topo fica à altura da tela.</summary>
        static Mold Tyre(Mold m, Vector3 at = default)
        {
            var o = new List<Vector2>();
            const int ribs = 16;
            for (int i = 0; i < ribs; i++)
                foreach (var (a, r) in new[] { (0.06f, R - 0.004f), (0.16f, R), (0.5f, R), (0.84f, R), (0.94f, R - 0.004f) })
                {
                    float q = (i + a) / ribs * 2 * Mathf.PI;
                    o.Add(new Vector2(Mathf.Cos(q), Mathf.Sin(q)) * r);
                }
            return m.Axes(at, Y, Z, X).Fan(o.ToArray(), default, -Half, Half, 0.003f, 1).Reset();
        }

        /// <summary>O rasgo da coroa por onde a roda sai, e os dois parafusos do garfo.</summary>
        static Mold Slot(Mold m)
        {
            m.Axes(Y * Crown, X, Z, Y).Plate(Mold.Rect(0.062f, 0.126f, 0.008f), -0.004f, 0.0006f, 0.0003f);
            foreach (int s in new[] { -1, 1 }) m.Axes(new Vector3(s * 0.052f, Crown - 0.001f, 0), X, Z, Y).Plate(Mold.Hex(0.013f, 0.3f), 0, 0.003f, 0.0008f);
            return m.Reset();
        }

        static void Turn(Wheel w)
        {
            if (w.shown != w.yaw) w.seat.localRotation = Quaternion.Euler(0, w.shown = w.yaw, 0);
            w.tyre.localRotation = Quaternion.Euler(w.roll, 0, 0);
        }

        /// <summary>Vira e roda cada roda conforme a peça que tem em cima. As outras viram-se para o lado de onde as peças chegam.</summary>
        /// <param name="ins">Lados por onde chegam peças, um bit por direção, no mundo.</param>
        internal void Move(float distance, int ins, List<Load> loads)
        {
            var home = t.position;
            float mine = t.eulerAngles.y;
            var turned = t.rotation;
            // Para onde vai a peça que está na mesa: as rodas desse lado viram-se antes de ela lá chegar.
            int exit = -1;
            foreach (var l in loads) if (l.exit > 0) exit = l.exit - 1;
            foreach (var w in wheels)
            {
                var p = home + turned * w.at;
                float best = 0.05f, roll = distance;
                bool under = false;
                var go = Vector3.zero;
                foreach (var l in loads)
                {
                    var d = p - l.at;
                    float a = l.yaw * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
                    float outside = Mathf.Max(Mathf.Abs(d.x * c - d.z * s) - l.halfX, Mathf.Abs(d.x * s + d.z * c) - l.halfZ);
                    if (outside >= best) continue;
                    best = outside;
                    under = true;
                    go = l.go + new Vector3(d.z, 0, -d.x) * l.spin;
                }
                float want, rate;
                if (under)
                {
                    float fast = new Vector2(go.x, go.z).magnitude;
                    roll = fast * distance;
                    want = fast > 0.05f ? Mathf.Atan2(go.x, go.z) * Mathf.Rad2Deg - mine : w.yaw;
                    rate = 1600;
                    w.hold = 0.4f;
                }
                else if (exit >= 0 && Vector3.Dot(p - home, Dir.World(exit)) > -0.1f) (want, rate, w.hold) = (exit * 90 - mine, 900, 0.4f);
                else if ((w.hold -= distance) > 0) (want, rate) = (w.yaw, 0);
                else
                {
                    int from = -1;
                    float close = float.MaxValue;
                    for (int d = 0; d < 4; d++)
                        if ((ins & 1 << d) != 0 && Vector3.Dot(p - home, Dir.World(d)) is float f && f < close - 0.01f) (from, close) = (d, f);
                    (want, rate) = (from < 0 ? w.yaw : from * 90 - mine, 500);
                }
                // Para trás e para a frente é a mesma posição: só muda o sentido em que roda.
                float turn = Mathf.DeltaAngle(w.yaw, want);
                bool back = Mathf.Abs(turn) > 90;
                if (back) turn -= Mathf.Sign(turn) * 180;
                w.yaw = Mathf.Repeat(w.yaw + Mathf.Clamp(turn, -rate * distance, rate * distance), 360);
                w.roll = Mathf.Repeat(w.roll + (back ? -roll : roll) / R * Mathf.Rad2Deg, 360);
                Turn(w);
            }
        }

        /// <summary>Para os ensaios: a roda mais perto deste ponto, e para onde está virada no mundo.</summary>
        internal float Facing(Vector3 at, out float away)
        {
            Wheel best = null;
            away = float.MaxValue;
            foreach (var w in wheels)
            {
                var d = t.TransformPoint(w.at) - at;
                d.y = 0;
                if (d.magnitude < away) (best, away) = (w, d.magnitude);
            }
            return best.yaw + t.eulerAngles.y;
        }
    }
}
