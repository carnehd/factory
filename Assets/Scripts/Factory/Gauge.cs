using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O ecrã de um tapete: a velocidade a que ele anda e as peças que passam por minuto, contadas à entrada da célula onde está.
    /// Prende-se à berma e só fica num tapete plano que segue a direito.
    /// </summary>
    public sealed class Gauge
    {
        /// <summary>Só contam as últimas peças, e só as que passaram há menos de dois minutos do jogo.</summary>
        const int Keep = 20, Window = 12000, Quiet = 1000;

        readonly Belt belt;
        readonly Transform root;
        readonly GaugePanel panel;
        readonly List<long> passes = new List<long>();
        int side = -1;
        float slide;

        /// <summary>Peças que passaram desde que o ecrã lá está.</summary>
        public int Passed { get; private set; }
        internal Transform Root => root;
        internal GaugePanel Panel => panel;

        internal Gauge(Belt belt)
        {
            this.belt = belt;
            root = new GameObject("Ecrã do tapete").transform;
            root.SetParent(belt.go.transform, false);
            panel = RealGauge.Make(root);
            FactoryGrid.Paint(root.gameObject, FactoryGrid.Level(belt.cell));
        }

        internal void Pass()
        {
            long now = Game.I.Steps;
            // Depois de uma paragem comprida, a conta começa de novo: o tempo parado não entra na média.
            if (passes.Count > 1 && Stopped(now)) passes.Clear();
            if (passes.Count == Keep) passes.RemoveAt(0);
            passes.Add(now);
            Passed++;
        }

        float Mean => (passes[passes.Count - 1] - passes[0]) / (float)(passes.Count - 1);
        bool Stopped(long now) => now - passes[passes.Count - 1] > Mathf.Max(Quiet, Mean * 4);

        /// <summary>Peças por minuto do jogo. Desce sozinho quando deixam de passar, e chega a zero.</summary>
        public float PerMinute
        {
            get
            {
                long now = Game.I.Steps;
                while (passes.Count > 0 && now - passes[0] > Window) passes.RemoveAt(0);
                if (passes.Count < 2 || Stopped(now)) return 0;
                float late = Mathf.Max(0, now - passes[passes.Count - 1] - Mean);
                return 60 / Game.SimStep * (passes.Count - 1) / Mathf.Max(1, passes[passes.Count - 1] - passes[0] + late);
            }
        }

        /// <summary>Células por segundo, agora mesmo: zero com o tapete parado ou desligado.</summary>
        public float Speed => belt.off || belt.Halted ? 0 : belt.Speed;

        /// <summary>Uma vez por imagem.</summary>
        internal void Show(bool now = false)
        {
            panel.Set(belt.broken > 0 ? RealLight.Avaria : belt.off || belt.Halted ? RealLight.Parada : RealLight.Trabalha, Speed, PerMinute);
            panel.Tick(Time.deltaTime, now);
        }

        internal void Put(int side, float slide)
        {
            if (side == this.side && slide == this.slide) return;
            (this.side, this.slide) = (side, slide);
            Place(root, Vector3.zero, side, belt.SingleOut < 0 ? side + 1 : belt.SingleOut, slide);
        }

        /// <summary>Põe o modelo na berma deste lado. O ecrã pode chegar-se para trás ou para a frente, e os postes ficam na célula.</summary>
        internal static void Place(Transform root, Vector3 at, int side, int way, float slide)
        {
            (root.localPosition, root.localRotation) = (at, Dir.Yaw(side));
            // Virado para o lado, a frente do tapete fica à esquerda ou à direita.
            float s = (way - side & 3) == 1 ? 1 : -1;
            root.GetChild(0).localPosition = Vector3.right * (s * slide);
        }

        // ---------- Onde pode ficar ----------

        /// <summary>Quanto o ecrã se afasta de uma máquina, ou de um canto, na célula a seguir.</summary>
        const float Slide = 0.36f;

        /// <summary>A direção em que o tapete anda, ou -1 se aqui não segue a direito.</summary>
        internal static int Way(Belt b) => b.climb == 0 && b.Way(out int from, out int to) && from == to ? to : -1;

        /// <summary>Porque é que o ecrã não pode ficar deste lado do tapete, ou null.</summary>
        public static string Refuse(FactoryGrid grid, Belt b, int side)
        {
            if (b.Sense != null) return "Nesta célula já há " + (b.Sense.kind == SenseKind.Câmara ? "uma câmara" : b.Sense.kind == SenseKind.Contador ? "um contador" : "um laser");
            if (b.climb != 0) return "Numa subida o ecrã não se segura. Escolhe uma célula plana";
            int way = Way(b);
            if (way < 0) return "Aqui o tapete vira ou cruza-se. Escolhe uma célula a direito";
            if ((side - way & 1) == 0) return "O ecrã fica na berma do tapete";
            if (SameRow(b, grid[b.cell + Dir.Cell(side)])) return "O ecrã fica na berma. Escolhe uma célula da ponta do tapete largo";
            if (FactoryGrid.Deck(b.cell) < FactoryGrid.Decks && grid[FactoryGrid.Up(b.cell, 1)] != null || FactoryGrid.Deck(b.cell) == 0 && grid.Over(b.cell) != null) return "Por cima passa outro tapete, e o ecrã não cabe";
            foreach (int s in new[] { -1, 1 })
                if (grid[b.cell + Dir.Cell(way) * s] is Belt n && n.gauge == side + 1) return "Já há um ecrã na célula ao lado";
            return null;
        }

        static bool SameRow(Belt b, Entity other) => b.row != null && other is Belt n && n.row == b.row;

        /// <summary>O lado onde fica melhor: o mais longe da câmara, para não tapar o tapete, a não ser que lá esteja uma máquina.</summary>
        public static int Best(FactoryGrid grid, Belt b, Vector3 looking)
        {
            int way = Mathf.Max(0, Way(b)), one = way + 1 & 3, two = way + 3 & 3;
            float Score(int d) => Vector3.Dot(Dir.World(d), looking.normalized) - (grid[b.cell + Dir.Cell(d)] is Entity e && !(e is Belt) ? 3 : 0) - (Refuse(grid, b, d) != null ? 10 : 0);
            return Score(one) >= Score(two) ? one : two;
        }

        /// <summary>Quanto o ecrã se desvia: foge do lado onde há uma máquina, ou onde o tapete vira por baixo dele.</summary>
        internal static float SlideOf(FactoryGrid grid, Belt b, int side)
        {
            int way = Mathf.Max(0, Way(b));
            bool Full(int s)
            {
                var e = grid[b.cell + Dir.Cell(way) * s];
                return e != null && !(e is Belt n && !n.HasOut(side) && (n.Ins >> Dir.Opposite(side) & 1) == 0);
            }
            bool ahead = Full(1), behind = Full(-1);
            return ahead == behind ? 0 : ahead ? -Slide : Slide;
        }
    }

    /// <summary>Os números do ecrã. Os dois lados mostram a mesma malha.</summary>
    public sealed class GaugePanel : RealPanel
    {
        internal const float W = 880, H = 336;
        const float High = 144;
        RealLight state;

        public GaugePanel(Transform on) : base(on, 3) { }

        /// <summary>O estado do tapete, as células por segundo e as peças por minuto.</summary>
        public void Set(RealLight state, float speed, float rate)
        {
            this.state = state;
            goal[2] = shown[2] = (int)state;
            // Parar é parar: o número não fica a descer devagar.
            if (speed == 0) shown[0] = 0;
            (goal[0], goal[1]) = (speed, rate);
        }

        /// <summary>Mostra logo estes números, sem lá chegar devagar.</summary>
        internal void Fix(float speed, float rate)
        {
            Set(RealLight.Trabalha, speed, rate);
            (shown[0], shown[1]) = (speed, rate);
            Tick(0, true);
        }

        /// <summary>O que a barra de baixo está a dizer.</summary>
        internal RealLight State => state;

        protected override float Fine(int i) => i < 2 ? 10 : 1;

        protected override void Draw()
        {
            Page(Vector3.zero, RealGauge.Wide, W, H);
            Box(Ink.Black, 0, 0, W, H);
            Box(Ink.Grey, W / 2 - 2, 44, 4, H - 76, 1);
            Value(shown[0], W * 0.25f);
            Value(shown[1], W * 0.75f);
            Box(state == RealLight.Trabalha ? Ink.Green : state == RealLight.Parada ? Ink.Amber : Ink.Red, 0, 0, W, 16, 1);
        }

        /// <summary>Até dez leva uma casa decimal, com vírgula.</summary>
        void Value(float v, float mid)
        {
            const float y = 100, step = High * Step, gap = 26;
            int tenths = Mathf.RoundToInt(v * 10);
            if (tenths >= 100 || tenths == 0)
            {
                string all = Number(v);
                Text(all, mid + all.Length * step / 2 + 6, y, High, true, 1, 1);
                return;
            }
            float left = mid - (step * 2 + gap) / 2 + 6;
            Text(Number(tenths / 10), left + step, y, High, true, 1, 1);
            Text(Number(tenths % 10), left + step * 2 + gap, y, High, true, 1, 1);
            Stroke(Ink.White, new Vector2(left + step + 8, y + 10), new Vector2(left + step - 2, y - 15), 17, 2);
        }
    }
}
