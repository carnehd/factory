using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>O que a câmara do braço faz a uma peça errada.</summary>
    public enum EyeMode { Avisa, Para, Deita }

    /// <summary>
    /// Os acessórios que se compram para uma máquina já no chão: o óleo de corte, que poupa o braço nos cortes em metal e se gasta, e a
    /// câmara, que no fim compara a peça com a que a máquina foi desenhada para fazer.
    /// </summary>
    public sealed partial class Machine
    {
        /// <summary>Os litros de óleo, ou menos de zero se não tem depósito.</summary>
        internal float oil = -1;
        public bool Oils => oil >= 0;
        /// <summary>Tem óleo e está a trabalhar metal: o braço gasta-se menos.</summary>
        public bool Oiled => oil > 0 && core.Metal;
        /// <summary>A câmara: -1 não tem, ou o que faz às peças erradas.</summary>
        internal int eye = -1;
        public bool Sees => eye >= 0;
        /// <summary>As peças erradas que a câmara apanhou, e se foi ela que parou a máquina.</summary>
        internal int caught;
        internal bool eyeStopped;

        /// <summary>O depósito só serve numa máquina de braço que corte, fure, freseie ou torneie.</summary>
        public static bool CanOil(MachineBlueprint bp) => bp.Kind == MachineKind.Braço && bp.steps.Exists(ArmKit.Cuts);
        /// <summary>A câmara precisa de saber o que a máquina devia fazer.</summary>
        public bool CanSee => HasArm && !bp.IsBooth && !bp.IsFurnace && !bp.IsPlastic;

        internal void SetExtras(float litres, int mode, int wrong, bool held)
        {
            clamp = held;
            (oil, eye, caught) = (litres < 0 ? -1 : Mathf.Min(litres, Balance.OilTank), Mathf.Clamp(mode, -1, 2), wrong);
            core.Fit(this);
        }
        internal void FitOil() { paid += Balance.OilPrice; SetExtras(Balance.OilTank, eye, caught, clamp); }
        internal void FitEye() { paid += Balance.EyePrice; SetExtras(oil, 0, 0, clamp); }

        /// <summary>Cada corte em metal gasta um bocado.</summary>
        internal void Spill() { if (oil > 0) oil = Mathf.Max(0, oil - Balance.OilPerCut); }

        /// <summary>A peça que a máquina foi desenhada para fazer, ou null se não se sabe.</summary>
        internal PartShape Meant => PairPart.Final(bp, Game.I.orders, Game.I.library);

        /// <summary>A peça está certa? Null se não há com que comparar.</summary>
        internal bool? Judge(PartShape s)
        {
            if (!(Meant is PartShape want)) return null;
            bool good = !Bending.Cracked(s) && Order.SameMaterials(s, want) && s.Similarity(want) >= Order.MinSimilarity;
            if (good) return true;
            caught++;
            if (eye != (int)EyeMode.Para) return false;
            (off, eyeStopped) = (true, true);
            Game.I.hud.Toast($"A câmara de «{bp.name}» parou a máquina: a peça está errada. Liga-a para a deixares passar.", true);
            return false;
        }
    }

    /// <summary>As peças destes acessórios no braço: o depósito no canto, o bico e o jato, e a câmara no punho, com a luz e o aviso.</summary>
    sealed class ArmKit
    {
        /// <summary>O canto livre da célula do braço: no outro está o quadro elétrico. Com o vidro do nível virado para fora.</summary>
        internal static readonly Vector3 TankAt = new Vector3(-1.362f, 0, -0.29f);
        internal static bool Cuts(ToolStep s) => s.type is ToolType.Lamina or ToolType.Broca or ToolType.Torno || s.type == ToolType.Fresa && !s.Marks;

        readonly Machine m;
        readonly Transform root, hand;
        Transform level, jet, glow, good, bad;
        readonly Dictionary<ToolVisual, Transform> nozzles = new Dictionary<ToolVisual, Transform>();
        readonly List<GameObject> mine = new List<GameObject>();
        float shown = -1;
        /// <summary>O jato está a correr: só para os ensaios.</summary>
        internal bool Wet { get; private set; }
        internal bool? Said { get; private set; }

        internal ArmKit(Machine m, Transform root, Transform hand)
        {
            (this.m, this.root, this.hand) = (m, root, hand);
            if (m.Oils)
            {
                var tank = Show("Óleo, depósito", k => RealEnds.OilTank(k.On), root);
                (tank.localPosition, tank.localRotation) = (TankAt, Quaternion.Euler(0, 180, 0));
                (level = Show("Óleo, nível", k => RealEnds.OilLevel(k.On), tank)).localPosition = RealEnds.OilGauge;
                jet = Show("Óleo, jato", k => RealEnds.OilJet(k.On), root);
                Still(jet);
                jet.localScale = Vector3.zero;
                Level();
            }
            if (m.Sees)
            {
                Show("Câmara do braço", k => RealEnds.ArmCamera(k.On), hand);
                (glow = Show("Câmara, luz", k => RealEnds.CamGlow(k.On), hand)).localPosition = RealEnds.CamLight;
                (good = Show("Câmara, certo", k => RealEnds.CamVerdict(k.On, true), hand)).localPosition = RealEnds.CamLed;
                (bad = Show("Câmara, errado", k => RealEnds.CamVerdict(k.On, false), hand)).localPosition = RealEnds.CamLed;
                foreach (var t in new[] { glow, good, bad }) Still(t);
                Look(false);
                Say(null);
            }
        }

        static void Still(Transform t) { foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }

        Transform Show(string name, System.Action<Link> make, Transform on)
        {
            var go = new GameObject(name);
            go.transform.SetParent(on, false);
            var g = new Part.Group();
            Part.Get(name, make).Show(go.transform, g);
            g.Close(go);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = root.gameObject.layer;
            mine.Add(go);
            return go.transform;
        }

        internal void Remove() { foreach (var go in mine) if (go) Kit.DestroyTree(go); mine.Clear(); }

        /// <summary>O que o óleo mostra no vidro do depósito.</summary>
        internal void Level()
        {
            if (!level || Mathf.Abs(shown - m.oil) < 0.02f && m.oil > 0) return;
            shown = m.oil;
            level.localScale = m.oil <= 0 ? Vector3.zero : new Vector3(1, m.oil / Balance.OilTank, 1);
        }

        /// <summary>Da abraçadeira do bico ao princípio da ponta.</summary>
        const float Long = 0.24f;

        /// <summary>O bico vai preso ao motor de cada ponta que corta, e troca-se com ela.</summary>
        Transform Nozzle(ToolVisual tool)
        {
            if (nozzles.TryGetValue(tool, out var t)) return t;
            if (!ArmKit.Cuts(tool.step)) return nozzles[tool] = null;
            t = Show("Óleo, bico", k => RealEnds.OilNozzle(k.On, Long), tool.Body);
            t.localPosition = Vector3.up * (Long + RobotArm.Flange - 0.02f);
            return nozzles[tool] = t;
        }

        /// <summary>Chama-se sempre que o braço muda de sítio num passo.</summary>
        /// <param name="tip">Onde a ponta trabalha, no mundo.</param>
        internal void Pose(ToolVisual tool, Vector3 tip, bool cutting)
        {
            if (!jet) return;
            var nozzle = Nozzle(tool);
            Wet = nozzle && cutting && m.oil > 0;
            if (Wet)
            {
                Vector3 from = nozzle.TransformPoint(RealEnds.OilMouth(Long)), to = tip - from;
                jet.position = from;
                jet.rotation = Quaternion.LookRotation(to);
                jet.localScale = new Vector3(1, 1, to.magnitude);
            }
            else jet.localScale = Vector3.zero;
            Level();
        }

        internal void Look(bool on) { if (glow) glow.localScale = on ? Vector3.one : Vector3.zero; }
        internal void Say(bool? what)
        {
            Said = what;
            if (!good) return;
            good.localScale = what == true ? Vector3.one : Vector3.zero;
            bad.localScale = what == false ? Vector3.one : Vector3.zero;
        }
    }
}
