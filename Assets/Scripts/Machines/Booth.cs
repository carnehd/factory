using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// A cabine de pintura do jogo: a caixa de vidro aprovada (RealBooth) à volta do braço das outras máquinas, com a pistola
    /// na ponta. Ocupa 2 por 2 células: a peça entra em z = -0,5, para no meio para ser pintada e sai em z = 1,5.
    /// </summary>
    public sealed class Booth
    {
        const float S = PartItem.Scale, T = BeltPath.Top;
        /// <summary>Quanto a caixa está à frente da célula por onde a peça entra.</summary>
        internal const float Off = 0.45f;
        /// <summary>Até onde sobe a conduta de extração: pouco abaixo do piso de cima.</summary>
        internal const float FlueTop = 2.42f;
        /// <summary>Onde a peça para, e onde deixa a máquina.</summary>
        public const float Spot = RealBooth.Spot + Off, Exit = 1.5f;
        /// <summary>Altura de onde pendem as tiras, comprimento delas, e meio do transportador no espaço da caixa.</summary>
        const float Hinge = 1.22f, Long = 0.45f, Middle = 0.5f - Off;
        /// <summary>A maior peça que cabe, no mundo.</summary>
        const float Tall = 0.75f, Broad = 0.66f, Deep = 1.24f;
        /// <summary>Da ponta da pistola à peça.</summary>
        const float Away = 0.2f;
        const float From = 0.16f, To = 0.78f;
        /// <summary>Segundos entre duas peças, a trabalhar sem parar.</summary>
        public const float Cycle = 3.9f;

        /// <summary>Porque é que esta peça não cabe na cabine, ou null. As medidas são as da Oficina.</summary>
        public static string Refuses(PartShape s)
        {
            string Say(string what, float most) => $"é {what} de mais, só cabem até {most / S:0.00} m";
            return s.size.y * S > Tall + 0.001f ? Say("alta", Tall) : s.size.x * S > Broad + 0.001f ? Say("larga", Broad) : s.size.z * S > Deep + 0.001f ? Say("comprida", Deep) : null;
        }

        // ---------- Caixa ----------

        /// <summary>Tudo o que está parado. O braço, a pistola e as cortinas são montados à parte.</summary>
        internal static GameObject Body(MachineBlueprint bp, Transform parent)
        {
            var root = new GameObject("Cabine de pintura");
            root.transform.SetParent(parent, false);
            root.layer = parent.gameObject.layer;
            var box = new GameObject("Caixa").transform;
            box.SetParent(root.transform, false);
            box.gameObject.layer = root.layer;
            box.localPosition = Vector3.forward * Off;
            var g = new Part.Group();
            Part.Get("Cabine de pintura", k =>
            {
                RealSaw.Pedestal(k);
                RealBooth.Base(k);
                RealBooth.Frame(k, Hinge);
                RealBooth.Filter(k);
                RealBooth.Conveyor(k, Middle);
                BoothRoof.Feed(k);
            }).Show(box, g, bp.color);
            // O vidro não faz sombra. O telhado também não, para se continuar a ver bem lá para dentro: é como se as lâmpadas dele chegassem.
            foreach (var light in new[] { Part.Get("Vidros da cabine", k => RealBooth.Glass(k, Hinge)), Part.Get("Telhado da cabine", k => BoothRoof.Roof(k, FlueTop)) })
                light.Show(box, g, bp.color).Find("Sombra").GetComponent<MeshRenderer>().enabled = false;
            var (at, turn) = Panel;
            var panel = Part.Get("Quadro da cabine", k => { RealSaw.Cabinet(k, default); RealBooth.Post(k); }).Show(root.transform, g, bp.color);
            (panel.localPosition, panel.localRotation) = (at, turn);
            g.Close(root);
            Tint(root, Colour(bp));
            return root;
        }

        /// <summary>O quadro elétrico, num pilar dele, virado para a porta.</summary>
        internal static (Vector3 at, Quaternion turn) Panel => (new Vector3(-0.62f, 1.06f, -0.825f + Off), Quaternion.Euler(0, 90, 0));

        static int Colour(MachineBlueprint bp) => bp.steps[0].color;

        // ---------- Tinta entranhada na caixa ----------

        /// <summary>O que cada material é: 0 tinta molhada, 1 salpicos secos, 2 filtro.</summary>
        static readonly Dictionary<Material, int> stains = new Dictionary<Material, int>();
        static readonly Dictionary<(int what, int colour), Material> stained = new Dictionary<(int, int), Material>();
        static readonly string[] stainNames = { "RealInkOrange", "RealSpeck", "RealFilter" };

        static Material Stain(int what, int colour)
        {
            if (stained.TryGetValue((what, colour), out var m) && m) return m;
            var c = Paints.Of(colour);
            if (what == 0) m = RealInk.Ready(colour);
            else
            {
                m = Mats.Copy(stainNames[what]);
                if (what == 1) m.SetColor("_BaseColor", c * 0.88f);
                else m.SetTexture("_BaseMap", RealBooth.Stained(null, c));
            }
            stains[m] = what;
            return stained[(what, colour)] = m;
        }

        /// <summary>Os pingos, os salpicos e o filtro ficam com a cor com que a cabine pinta.</summary>
        static void Tint(GameObject root, int colour)
        {
            if (stains.Count == 0) for (int i = 0; i < stainNames.Length; i++) stains[Mats.Sample(stainNames[i])] = i;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var all = r.sharedMaterials;
                bool any = false;
                for (int i = 0; i < all.Length; i++)
                    if (all[i] && stains.TryGetValue(all[i], out int what)) (all[i], any) = (Stain(what, colour), true);
                if (any) r.sharedMaterials = all;
            }
        }

        // ---------- O que mexe ----------

        sealed class Strip { public Transform t; public float x, z, a, v; }

        readonly GameObject root;
        readonly Transform box, gun, chain;
        readonly Transform[] wheels = new Transform[2], caps = new Transform[BoothRoof.Inlets];
        readonly RobotArm arm;
        readonly List<Strip> strips = new List<Strip>();
        RealBooth.Mist mist;
        static Mesh strip, tubes;
        static Material glow;
        int colour, faces;

        /// <summary>Instante da pintura, de 0 a 1, ou -1 com o braço parado.</summary>
        float u = -1;
        float height = 0.3f, wide = 0.3f, over = 0.3f, rolled, gunZ;
        bool posed, swinging;
        MeshRenderer coat;
        PartItem wet;

        /// <summary>O braço ainda está a pintar ou a recolher.</summary>
        public bool Busy => u >= 0;
        /// <summary>A tinta que esta peça leva, em litros, pela área que fica pintada.</summary>
        public static float Litres(PartShape done, ToolStep s)
        {
            double area = 0;
            foreach (var b in done.bodies) foreach (var p in b.polys) if (p.tag == FaceTag.FirstPaint + s.color && Sanding.Picks(p, s.faces)) area += p.Area();
            return Mathf.Max(0.01f, (float)area * Balance.InkPerArea);
        }
        /// <summary>A peça que está debaixo da pistola já tem a tinta toda.</summary>
        public bool Done { get; private set; }
        /// <summary>Está a deitar tinta.</summary>
        public bool Spraying => u > From && u < To;

        public Booth(MachineBlueprint bp, Transform machine, RobotArm arm)
        {
            this.arm = arm;
            root = machine.gameObject;
            box = machine.Find("Caixa");
            (colour, faces) = (Colour(bp), bp.steps[0].faces);
            var moving = new GameObject("Partes que mexem").transform;
            moving.SetParent(box, false);
            moving.gameObject.layer = root.layer;
            var g = new Part.Group();
            gun = Part.Get("Pistola", RealBooth.Spray).Show(moving, g);
            chain = Part.Get("Corrente da cabine", k => RealBooth.Links(k.On("RealBolt", default, Vector3.right, Vector3.up, Vector3.forward))).Show(moving, g);
            for (int i = 0; i < 2; i++)
            {
                wheels[i] = Part.Get("Roda da cabine", k => RealBooth.Ring(k.On("RealBolt", default, Vector3.right, Vector3.up, Vector3.forward))).Show(moving, g);
                wheels[i].localPosition = new Vector3(0, RealBooth.Deck - RealBooth.Wheel, Middle + (i == 0 ? -1 : 1) * RealBooth.Reach);
            }
            if (!strip) Kit.Share(strip = RealBooth.Slat(Long));
            foreach (float z in new[] { RealBooth.Z0, RealBooth.Z1 })
                for (int i = 0; i < 13; i++)
                {
                    float x = Mathf.Lerp(RealBooth.Mouth + 0.062f, RealBooth.X1 - 0.062f, i / 12f);
                    var r = Kit.Show("Tira", moving, strip, Mats.Sample("RealStrip")).GetComponent<MeshRenderer>();
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.transform.localPosition = new Vector3(x, Hinge, z + (i % 2 - 0.5f) * 0.007f);
                    g.Near(r);
                    g.Far(r);
                    strips.Add(new Strip { t = r.transform, x = x, z = z });
                }
            if (!tubes)
            {
                Kit.Share(tubes = RealBooth.Tubes());
                glow = RealControl.Glowing(new Color(0.95f, 0.98f, 1) * 3, null);
            }
            var light = Kit.Show("Luzes", moving, tubes, glow).GetComponent<MeshRenderer>();
            light.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.Near(light);
            g.Far(light);
            for (int i = 0; i < caps.Length; i++)
            {
                caps[i] = Part.Get("Tampa da entrada de tinta", BoothRoof.Cap).Show(moving, g);
                caps[i].localPosition = BoothRoof.At(i);
            }
            g.Close(moving.gameObject);
            Roll(0);
            Pose(0);
        }

        /// <summary>Passa a pintar com outra cor. A peça que está a ser pintada acaba com a que tinha.</summary>
        public void Recolour(MachineBlueprint bp)
        {
            (colour, faces) = (Colour(bp), bp.steps[0].faces);
            Tint(root, colour);
        }

        /// <summary>As entradas sem tubo ficam tapadas.</summary>
        public void Caps(IReadOnlyList<int> inks)
        {
            for (int i = 0; i < caps.Length; i++) caps[i].gameObject.SetActive(inks[i] == Machine.NoTube);
        }

        /// <summary>Começa a pintar a peça que parou debaixo da pistola.</summary>
        public void Begin(PartItem item)
        {
            (u, wet, Done) = (0, item, false);
            var size = item.Shape.size * S;
            (height, wide, over) = (size.y, size.x / 2, size.z / 2 + 0.035f);
            var c = Paints.Of(colour);
            if (!arm.Seen) return;
            coat = RealBooth.Coat(item.t, c);
            if (faces > 0) Only(coat.GetComponent<MeshFilter>().sharedMesh, faces == 1);
            mist ??= new RealBooth.Mist(box);
            mist.ink = c;
            mist.top = T + height + 0.005f;
        }

        /// <summary>Só deixa a tinta do topo, ou só a dos lados.</summary>
        static void Only(Mesh m, bool top)
        {
            var (v, t) = (m.vertices, m.GetTriangles(0));
            var kept = new List<int>();
            for (int i = 0; i < t.Length; i += 3)
            {
                float up = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).normalized.y;
                if (top ? up > 0.7f : Mathf.Abs(up) <= 0.7f) { kept.Add(t[i]); kept.Add(t[i + 1]); kept.Add(t[i + 2]); }
            }
            m.SetTriangles(kept, 0);
        }

        /// <summary>Tira a camada de tinta que foi crescendo: a peça passa a ter a cor dela.</summary>
        public void Finish()
        {
            wet = null;
            if (!coat) return;
            Object.Destroy(coat.sharedMaterial);
            Object.Destroy(coat.GetComponent<MeshFilter>().sharedMesh);
            Object.Destroy(coat.gameObject);
            coat = null;
        }

        /// <param name="moved">Quanto o transportador andou.</param>
        public void Tick(float dt, float moved)
        {
            if (u >= 0)
            {
                u += dt / RealBooth.Seconds;
                if (u >= RealBooth.Free) Done = true;
                Pose(Mathf.Min(u, 1));
                if (u >= 1) u = -1;
            }
            else if (!posed) Pose(0);
            if (coat && wet != null && Spraying) RealBooth.Edge(coat, (gunZ - (wet.t.localPosition.z - Off)) / S);
            if (coat && u >= To) RealBooth.Edge(coat, -99);
            bool seen = arm.Seen;
            mist?.Tick(dt, Spraying && seen && coat, new Vector3(gun.localPosition.x, gun.localPosition.y - RealBooth.Nose, gunZ), Vector3.down);
            if (moved > 0) Roll(moved);
            Swing(dt, seen);
        }

        void Roll(float moved)
        {
            rolled = Mathf.Repeat(rolled + moved, RealBooth.Pitch);
            chain.localPosition = Vector3.forward * (Middle + rolled);
            foreach (var w in wheels) w.localRotation = Quaternion.Euler(rolled / RealBooth.Wheel * Mathf.Rad2Deg, 0, 0);
        }

        /// <summary>O braço num instante da pintura: começa na ponta da frente e acaba na de trás, a varrer de lado a lado.</summary>
        void Pose(float k)
        {
            posed = true;
            float low = T + height + Away + RealBooth.Nose;
            Vector3 rest = new Vector3(-0.16f, 1.6f, RealBooth.Spot + 0.05f), a = new Vector3(0, low, RealBooth.Spot + over), b = new Vector3(0, low, RealBooth.Spot - over), p;
            if (k < From) p = Vector3.Lerp(rest, a, Mathf.SmoothStep(0, 1, k / From));
            else if (k < To)
            {
                float way = (k - From) / (To - From);
                p = Vector3.Lerp(a, b, way);
                p.x = Mathf.Max(0.035f, wide * 0.55f) * Mathf.Sin(way * Mathf.PI * 8);
            }
            else p = Vector3.Lerp(b, rest, Mathf.SmoothStep(0, 1, (k - To) / (1 - To)));
            gunZ = p.z;
            gun.localPosition = p;
            arm.Reach(p - Vector3.up * RobotArm.Flange, Vector3.up, p + new Vector3(0.075f, -0.124f, 0), Vector3.up);
        }

        // ---------- Cortinas ----------

        readonly List<(float back, float front, float wide, float tall)> passing = new List<(float, float, float, float)>();
        PartItem gone;

        /// <summary>Uma peça que está na cabine, para as tiras se desviarem.</summary>
        public void Pass(PartItem item)
        {
            var size = item.Shape.size * S;
            float mid = box.InverseTransformPoint(item.t.position).z;
            passing.Add((mid - size.z / 2, mid + size.z / 2, size.x / 2, size.y));
        }

        /// <summary>Uma peça que já saiu: as tiras ainda lhe caem em cima até ela acabar de passar.</summary>
        public void Leave(PartItem item) => gone = item;

        void Swing(float dt, bool seen)
        {
            if (gone != null)
            {
                if (!gone.t || box.InverseTransformPoint(gone.t.position).z - gone.Shape.size.z * S / 2 > RealBooth.Z1 + Long) gone = null;
                else Pass(gone);
            }
            if (!seen || passing.Count == 0 && !swinging) { passing.Clear(); return; }
            swinging = false;
            foreach (var s in strips)
            {
                float push = 0;
                foreach (var (back, front, side, tall) in passing)
                {
                    float drop = Hinge - T - tall;
                    if (Mathf.Abs(s.x) > side + 0.036f || front < s.z || drop >= Long) continue;
                    float most = Mathf.Acos(Mathf.Max(0, drop) / Long);
                    // A tira encosta à frente da peça, escorrega por cima dela e cai quando ela acaba.
                    if (back < s.z + Long * Mathf.Sin(most)) push = Mathf.Max(push, Mathf.Min(most, Mathf.Atan((front - s.z) / Mathf.Max(0.01f, drop))));
                }
                s.v += (-s.a * 70 - s.v * 3.2f) * dt;
                s.a += s.v * dt;
                if (s.a < push) { s.a = push; s.v = 0; }
                if (Mathf.Abs(s.a) + Mathf.Abs(s.v) * 0.1f > 0.002f) swinging = true;
                else s.a = s.v = 0;
                s.t.localRotation = Quaternion.Euler(-s.a * Mathf.Rad2Deg, 0, 0);
            }
            passing.Clear();
        }
    }
}
