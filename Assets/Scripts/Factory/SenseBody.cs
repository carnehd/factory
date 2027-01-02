using System;
using UnityEngine;

namespace Factory
{
    /// <summary>O desenho de uma peça de automatização (RealSense) e as partes que mexem ou acendem nela.</summary>
    sealed class SenseBody
    {
        internal readonly Transform Root;
        readonly SenseKind kind;
        readonly Part.Group g = new Part.Group();
        readonly Transform beam, spot, led, ring, light, line, sheet, pilot, knob, beacon;
        readonly Transform[] lamps, glows, caps;
        readonly Transform[,] digits;
        readonly float back;
        int lamp = -2, shown = -1, state = -1;
        float hit = -9, turn = -1, press, spin;
        bool? lit;

        internal SenseBody(SenseKind kind, Transform parent)
        {
            this.kind = kind;
            Root = new GameObject("Automatização").transform;
            Root.SetParent(parent, false);
            Root.gameObject.layer = parent.gameObject.layer;
            switch (kind)
            {
                case SenseKind.Laser: Make("laser", k => RealSense.Laser(k.On)); break;
                case SenseKind.Contador: Make("contador", k => RealSense.Counter(k.On)); break;
                case SenseKind.Câmara: Make("câmara", k => RealSense.Camera(k.On)); break;
                case SenseKind.Leitor: Make("leitor", k => RealSense.Reader(k.On)); break;
                case SenseKind.Semáforo: Make("semáforo", k => RealSense.Stack(k.On)); break;
                default: Make("botão", k => RealSense.Button(k.On)); break;
            }
            if (kind is SenseKind.Laser or SenseKind.Contador)
            {
                back = kind == SenseKind.Laser ? RealSense.LaserBack : RealSense.CountBack;
                beam = Make("raio", k => RealSense.Beam(k.On));
                spot = Make("ponto do raio", k => RealSense.Spot(k.On));
                led = Make(kind == SenseKind.Laser ? "luz do laser" : "luz do contador", k => RealSense.SensorLit(k.On, back));
                led.gameObject.SetActive(false);
                Shine(-1);
            }
            if (kind == SenseKind.Contador)
            {
                digits = new Transform[3, 10];
                Number(0);
            }
            if (kind is SenseKind.Câmara or SenseKind.Leitor)
            {
                lamps = new Transform[3];
                for (int i = 0; i < 3; i++)
                {
                    int w = i;
                    lamps[i] = Make("luz " + i, k => RealLine.Glow(k.On, w));
                    lamps[i].localPosition = kind == SenseKind.Câmara ? RealSense.CamLamp : RealSense.ReadLamp;
                }
                Lamp(1);
            }
            if (kind == SenseKind.Câmara) ring = Make("aro da câmara", k => RealSense.CameraRing(k.On));
            if (kind == SenseKind.Leitor)
            {
                light = Make("janela do leitor", k => RealSense.ReaderLight(k.On));
                line = Make("risca do leitor", k => RealSense.ReaderLine(k.On));
                sheet = Make("folha do pedido", k => RealSense.Order(k.On));
                line.localRotation = sheet.localRotation = RealSense.Slope;
                sheet.localPosition = RealSense.Tray + RealSense.Slope * new Vector3(0.095f, 0.0022f, 0);
                light.gameObject.SetActive(false);
                line.gameObject.SetActive(false);
            }
            if (kind == SenseKind.Semáforo)
            {
                glows = new Transform[3];
                for (int i = 0; i < 3; i++) { int w = i; glows[i] = Make("semáforo aceso " + i, k => RealSense.StackGlow(k.On, w)); }
                beacon = Make("farol", k => RealSense.Beacon(k.On));
                beacon.localPosition = RealSense.BeaconAt;
                State(2);
            }
            if (kind == SenseKind.Botão)
            {
                caps = new Transform[2];
                for (int i = 0; i < 2; i++)
                {
                    bool on = i == 1;
                    caps[i] = Make(on ? "botão aceso" : "botão apagado", k => RealSense.ButtonCap(k.On, on));
                    caps[i].localRotation = RealSense.DeskLean;
                    caps[i].localPosition = RealSense.DeskPoint(RealSense.Push);
                }
                pilot = Make("luz do botão", k => RealSense.ButtonPilot(k.On));
                knob = Make("seletor", k => RealSense.ButtonKnob(k.On));
                (pilot.localPosition, pilot.localRotation, knob.localPosition) = (RealSense.DeskPoint(RealSense.Pilot), RealSense.DeskLean, RealSense.DeskPoint(RealSense.Knob));
                Turn(0);
            }
            g.Close(Root.gameObject);
        }

        Transform Make(string n, Action<RealSaw.Link> make) => Part.Get("Automatização, " + n, make).Show(Root, g);
        /// <summary>Uma parte que só aparece mais tarde tem a sua própria troca entre perto e longe.</summary>
        Transform Late(string n, Action<RealSaw.Link> make)
        {
            var own = new Part.Group();
            var t = Part.Get("Automatização, " + n, make).Show(Root, own);
            own.Close(t.gameObject);
            return t;
        }

        /// <summary>Só o aspeto, para as fotografias e para o que se tem na mão.</summary>
        internal static void Look(SenseKind kind, Transform root) => new SenseBody(kind, root);

        static void Set(Transform t, bool on) { if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }

        void Shine(float at)
        {
            if (at == hit) return;
            hit = at;
            float from = RealSense.RayFrom(back), to = at > 0 ? at : RealSense.RayTo;
            beam.localPosition = new Vector3(from, RealSense.Ray, 0);
            beam.localScale = new Vector3(from - to, 1, 1);
            spot.localPosition = new Vector3(to + 0.0003f, RealSense.Ray, 0);
        }

        void Number(int n)
        {
            if (n == shown) return;
            shown = n;
            for (int i = 0, by = 100; i < 3; i++, by /= 10)
            {
                int d = n / by % 10;
                for (int k = 0; k < 10; k++) if (digits[i, k] != null) Set(digits[i, k], k == d);
                // Cada algarismo só se faz da primeira vez que aparece.
                if (digits[i, d] != null) continue;
                var t = digits[i, d] = Late("algarismo " + d, k => RealSense.Digit(k.On, d));
                (t.localPosition, t.localRotation) = (RealSense.DigitAt(i), RealSense.Lean);
            }
        }

        void Lamp(int which)
        {
            if (which == lamp) return;
            lamp = which;
            for (int i = 0; i < 3; i++) Set(lamps[i], i == which);
        }

        void State(int which)
        {
            if (which == state) return;
            state = which;
            for (int i = 0; i < 3; i++) Set(glows[i], i == which);
            Set(beacon, which == 0);
        }

        void Turn(float to)
        {
            if (to == turn) return;
            turn = to;
            Set(pilot, to > 0.5f);
            Set(caps[1], to > 0.5f);
            Set(caps[0], to <= 0.5f);
            knob.localRotation = RealSense.DeskLean * Quaternion.Euler(Mathf.Lerp(-35, 35, to), 0, 0);
        }

        internal void Pressed() => press = 1;

        /// <summary>Uma vez por imagem.</summary>
        internal void Show(Sense s, float dt)
        {
            bool dead = s.box != null ? s.box.shut : s.belt.shut;
            if (beam != null)
            {
                Set(beam, !dead);
                Set(spot, !dead);
                Set(led, !dead && s.Cut);
                Shine(s.hit);
            }
            if (digits != null) Number(s.Count);
            if (ring != null) { Set(ring, !dead); Lamp(dead ? -1 : s.On ? 0 : 1); }
            if (light != null)
            {
                bool reads = !dead && s.Busy;
                Set(light, reads);
                Set(line, reads);
                if (reads)
                {
                    spin += dt;
                    line.localPosition = RealSense.Tray + RealSense.Slope * new Vector3(Mathf.Lerp(RealSense.TrayIn + 0.02f, RealSense.TrayOut - 0.01f, Mathf.PingPong(spin, 1)), 0, 0);
                }
                Lamp(dead ? -1 : s.On ? 0 : 1);
            }
            if (glows != null)
            {
                State(dead ? -1 : s.Light);
                if (state == 0) beacon.localRotation = Quaternion.Euler(0, (spin += dt) * 420, 0);
            }
            if (caps == null) return;
            if (press > 0)
            {
                press = Mathf.Max(0, press - Time.unscaledDeltaTime * 4);
                foreach (var c in caps) c.localPosition = RealSense.DeskPoint(RealSense.Push + Vector3.left * (Mathf.Sin(press * Mathf.PI) * 0.006f));
            }
            Turn(Mathf.MoveTowards(turn, s.On ? 1 : 0, lit == null ? 1 : Time.unscaledDeltaTime * 5));
            lit = s.On;
        }

        /// <summary>Para os ensaios.</summary>
        internal int Digits => shown;
        internal float Hit => hit;
        internal int LampNow => lamps != null ? lamp : state;
    }
}
