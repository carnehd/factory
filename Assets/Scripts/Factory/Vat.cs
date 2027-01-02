using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>Vai em número para o ficheiro: os novos entram no fim.</summary>
    public enum VatKind { Misturadora, Depósito }

    /// <summary>
    /// A misturadora e o depósito de tinta. A misturadora ocupa 2 células: numa acabam até três tubos com as cores de base, e da outra
    /// sai a cor misturada, como de uma bomba. O depósito ocupa 1 célula: enche-se com a cor que se escolher, ou com a que lhe chega por
    /// um tubo, e dá-a aos outros tubos dele até se acabar. Fechado, guarda a cor que tem, e a misturadora pode ir fazer outra.
    /// </summary>
    public sealed class Vat : Entity
    {
        public static readonly string[] Names = { "Misturadora", "Depósito de tinta" };
        public readonly VatKind kind;
        public readonly Vector2Int cell;
        public readonly int rot;
        readonly int paid;
        readonly VatBody body;

        /// <summary>A cor que tem, ou -1.</summary>
        public int Ink { get; private set; } = -1;
        /// <summary>Só o depósito: a tinta que lá está.</summary>
        public float Litres { get; private set; }
        /// <summary>A cor que dá agora aos tubos, ou -1. Um depósito vazio não dá nenhuma.</summary>
        public int Gives => Mixes || Litres > 0 ? Ink : -1;
        /// <summary>O que dava da última vez que se viram os tubos.</summary>
        internal int gave = -1;
        /// <summary>Só a misturadora: a cor que se escolheu fazer, ou -1.</summary>
        public int Recipe { get; internal set; } = -1;
        /// <summary>Só o depósito: não deixa entrar mais tinta.</summary>
        public bool Closed { get; internal set; }
        /// <summary>A quantas cabines, misturadoras e depósitos dá tinta.</summary>
        public int Feeds { get; internal set; }
        /// <summary>Só a misturadora: que cores de base lhe chegam, um bit por cada, e se chega alguma que não é de base.</summary>
        public int Has { get; private set; }
        public bool Odd { get; private set; }
        /// <summary>Só o depósito: o tubo por onde enche, ou null.</summary>
        internal Tube from;

        public bool Mixes => kind == VatKind.Misturadora;
        /// <summary>De onde sai a tinta. No depósito é a mesma célula.</summary>
        public Vector2Int Out => Mixes ? cell + Dir.Cell(rot + 1) : cell;
        /// <summary>Quantos tubos podem acabar aqui.</summary>
        public int Holds => Mixes ? 3 : 2;
        public override int Refund => paid;
        public static int Price(VatKind k) => k == VatKind.Misturadora ? Balance.MixerPrice : Balance.TankPrice;
        public static Vector2Int[] Footprint(VatKind k, Vector2Int c, int rot) => k == VatKind.Misturadora ? new[] { c, c + Dir.Cell(rot + 1) } : new[] { c };

        public Vat(VatKind kind, Vector2Int cell, int rot, Transform parent, int? cost = null)
        {
            (this.kind, this.cell, this.rot, paid) = (kind, cell, rot & 3, cost ?? Price(kind));
            cells.AddRange(Footprint(kind, cell, this.rot));
            go = new GameObject(Names[(int)kind]);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(cell);
            go.transform.localRotation = Dir.Yaw(rot);
            body = new VatBody(kind, go.transform);
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
            body.Show(-1, null);
            body.Level(0, 0);
            if (Mixes) body.Meters(new[] { -1, -1, -1, -1, -1 });
        }

        /// <summary>Só o aspeto, para as fotografias e para a que se tem na mão.</summary>
        public static void Look(VatKind kind, Transform root)
        {
            var b = new VatBody(kind, root);
            b.Show(kind == VatKind.Misturadora ? Paints.Known[0].id : Paints.Known[2].id, null);
            b.Level(0.8f, 0);
        }

        /// <summary>O que lhe falta para fazer a cor pedida, ou null.</summary>
        public string Lacks
        {
            get
            {
                if (!Mixes || Recipe < 0) return null;
                var p = Paints.Parts(Recipe);
                var no = Enumerable.Range(0, Paints.Bases).Where(i => p[i] > 0 && (Has >> i & 1) == 0).Select(i => Paints.BaseNames[i].ToLower()).ToList();
                return no.Count == 0 ? null : string.Join(" e ", no);
            }
        }

        /// <summary>Só a misturadora: chegaram-lhe estas cores de base.</summary>
        internal void Take(int has, bool odd)
        {
            (Has, Odd) = (has, odd);
            Fill(Recipe >= 0 && Lacks == null ? Recipe : -1);
        }

        internal void Fill(int ink)
        {
            if (Ink == ink && filled) return;
            (Ink, filled) = (ink, true);
            body.Show(ink, Mixes && Recipe >= 0 ? Paints.Parts(Recipe) : null);
        }
        bool filled;

        /// <summary>Quantos litros faltam para ficar cheio desta cor. A tinta de outra cor deita-se fora.</summary>
        public float Room(int ink) => Balance.TankLitres - (ink == Ink ? Litres : 0);

        /// <summary>Só o depósito: fica com estes litros desta cor.</summary>
        /// <param name="now">O nível fica já no sítio, em vez de subir à vista.</param>
        internal void Put(int ink, float litres, bool now = false)
        {
            Fill(ink);
            Litres = Mathf.Clamp(litres, 0, Balance.TankLitres);
            if (now || Game.I == null || Game.I.simSpeed <= 0) body.Level(Share, 0);
        }
        float Share => Litres / Balance.TankLitres;

        /// <summary>Chega-lhe tinta por um tubo. Devolve o que tinha de outra cor, que se perde.</summary>
        internal float Receive(int ink)
        {
            float lost = ink != Ink ? Litres : 0;
            if (ink != Ink) { Fill(ink); Litres = 0; }
            Litres = Mathf.Max(Litres, 0.001f);
            return lost;
        }

        internal void Add(float litres) => Litres = Mathf.Min(Litres + litres, Balance.TankLitres);

        /// <summary>Tira-lhe tinta. Devolve a que havia.</summary>
        internal float Draw(float litres)
        {
            float got = Mathf.Min(litres, Litres);
            Litres -= got;
            return got;
        }

        internal void Redraw() { filled = false; Fill(Ink); }

        public override void Tick(float dt) { if (!Mixes) body.Level(Share, dt); else if (Ink >= 0) body.Tick(dt); }
        public override void OnRemoved() => body.Dispose();

        public override bool CanEnter(Vector2Int c, int dir) => false;
        public override bool IsInput(Vector2Int c, int dir) => false;
        public override void Reserve(PartItem item, Vector2Int c) { }
        public override void Unreserve(PartItem item) { }
        public override void Enter(PartItem item, Vector2Int c, int dir, float overshoot) => item.Destroy();

        // ---------- Onde os tubos descem ----------

        /// <summary>Bocas por onde os tubos entram, no espaço dela: ao comprido, da esquerda para a direita, e a que fundura e altura.</summary>
        static readonly float[] tankX = { -0.15f, 0.15f };
        const float TankZ = -0.25f, TankY = 1.93f;

        /// <summary>
        /// O caminho de cada tubo que acaba aqui, sem se cruzarem: os da esquerda ficam com as bocas da esquerda, os da direita com as da
        /// direita, e os outros com as do meio.
        /// </summary>
        internal void Ports(List<Tubes.Shape> all)
        {
            var xs = Mixes ? RealMixer.InX : tankX;
            float z = Mixes ? RealMixer.InZ : TankZ, y = Mixes ? RealMixer.InY : TankY;
            var ends = new List<(int i, int side, Vector3 e)>();
            for (int i = 0; i < all.Count; i++)
                for (int d = 0; d < 4; d++)
                    if ((all[i].links >> d & 1) != 0) { ends.Add((i, d - rot & 3, Quaternion.Inverse(Dir.Yaw(rot)) * RealTube.Edge(all[i].at, d))); break; }
            // 3 é a esquerda, 1 a direita, 0 atrás e 2 à frente.
            ends = ends.Where(p => p.side == 3).OrderBy(p => Mathf.Abs(p.e.z - z)).Concat(ends.Where(p => p.side is 0 or 2).OrderBy(p => p.e.x)).Concat(ends.Where(p => p.side == 1).OrderByDescending(p => Mathf.Abs(p.e.z - z))).ToList();
            var pick = Pick(ends.ConvertAll(p => p.side is 0 or 2 ? p.e.x : p.side == 3 ? -9 : 9), xs);
            int bent = 0;
            for (int k = 0; k < ends.Count && k < pick.Length; k++)
            {
                var (i, side, e) = ends[k];
                float x = xs[pick[k]], high = e.y;
                var way = new List<Vector3> { e };
                if (side is 1 or 3) way.Add(new Vector3(x, high, e.z));
                else if (Mathf.Abs(x - e.x) > 0.02f)
                {
                    // Cada um vira num sítio diferente, para não se tocarem.
                    float turn = (side == 0 ? 1 : -1) * (0.4f - 0.1f * bent++);
                    way.Add(new Vector3(e.x, high, turn));
                    way.Add(new Vector3(x, high, turn));
                }
                if (Mathf.Abs(way[way.Count - 1].z - z) > 0.02f) way.Add(new Vector3(x, high, z));
                else way[way.Count - 1] = new Vector3(x, high, z);
                way.Add(new Vector3(x, y, z));
                var s = all[i];
                s.way = way.ConvertAll(p => Dir.Yaw(rot) * p).ToArray();
                all[i] = s;
            }
        }

        /// <summary>Pinta os medidores das bocas com a cor de cada tubo, e apaga os das que não têm nenhum.</summary>
        internal void Mark(List<(Vector3 end, int ink)> tubes)
        {
            var now = new int[RealMixer.InX.Length];
            for (int i = 0; i < now.Length; i++)
            {
                now[i] = -1;
                foreach (var (end, ink) in tubes) if (Mathf.Abs((Quaternion.Inverse(Dir.Yaw(rot)) * end).x - RealMixer.InX[i]) < 0.02f) now[i] = ink;
            }
            body.Meters(now);
        }

        /// <summary>Bocas por ordem, as que ficam mais perto do sítio de onde cada tubo vem.</summary>
        internal static int[] Pick(List<float> want, float[] xs)
        {
            int n = Mathf.Min(want.Count, xs.Length);
            int[] best = Enumerable.Range(0, n).ToArray(), now = new int[n];
            float least = float.MaxValue;
            void Try(int k, int from, float cost)
            {
                if (cost >= least) return;
                if (k == n) { least = cost; best = (int[])now.Clone(); return; }
                for (int i = from; i <= xs.Length - (n - k); i++) { now[k] = i; Try(k + 1, i + 1, cost + Mathf.Abs(xs[i] - want[k])); }
            }
            Try(0, 0, 0);
            return best;
        }
    }

    /// <summary>Os modelos aprovados da misturadora e do tanque, com a tinta da cor certa.</summary>
    sealed class VatBody
    {
        const string Wet = "RealInkOrange", Dry = "RealSpeck";
        /// <summary>Quanto o tanque é mais alto do que o primeiro desenho. No mapa de testes é 0,74: aqui tem de caber debaixo dos tubos.</summary>
        const float More = 0.3f;
        static RealMixer near, far;
        static Transform store;
        static readonly Dictionary<int, Material> stirred = new Dictionary<int, Material>();

        readonly Transform root, paint, shaft;
        /// <summary>Só o depósito: a tinta que se vê pelo vidro, com 1 de altura, e até onde chega.</summary>
        readonly MeshRenderer pool;
        static Mesh round;
        float level = -1;
        readonly List<(MeshRenderer r, int i, bool dry)> inks = new List<(MeshRenderer, int, bool)>();
        readonly List<(MeshRenderer r, int i, int port)> meters = new List<(MeshRenderer, int, int)>();
        static readonly string[] portInks = { "RealInkRed", "RealInkYellow", "RealInkBlue", "RealInkWhite", "RealInkBlack" };
        readonly List<MeshRenderer> wet = new List<MeshRenderer>();
        readonly Renderer eye;
        readonly MeshRenderer glass;
        readonly Texture2D screen;
        readonly Material shown;
        readonly GameObject lamp;

        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;

        static void Prepare()
        {
            if (store) return;
            store = new GameObject("Partes da misturadora").transform;
            store.gameObject.SetActive(false);
            near = new RealMixer(store);
            Mold.Rough = true;
            try { far = new RealMixer(store); } finally { Mold.Rough = false; }
        }

        public VatBody(VatKind kind, Transform parent)
        {
            root = new GameObject("Modelo").transform;
            root.SetParent(parent, false);
            var g = new Part.Group();
            Transform body;
            if (kind == VatKind.Depósito)
            {
                body = Part.Get("Depósito de tinta", Tank).Show(root, g);
                eye = g.First;
                if (!round) Kit.Share(round = Pool());
                pool = Kit.Show("Tinta", root, round, Mats.Sample(Wet)).GetComponent<MeshRenderer>();
                pool.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pool.receiveShadows = false;
                pool.enabled = false;
                g.Near(pool);
                g.Far(pool);
            }
            else
            {
                Prepare();
                Transform Take(string n) => Part.From("Misturadora, " + n, default, f => (f ? far : near).t, n).Show(root, g);
                body = Take("Depósito");
                eye = g.First;
                Part.Get("Misturadora, saída", Riser).Show(body, g);
                paint = Take("Tinta");
                shaft = Take("Pás");
                foreach (var r in paint.GetComponentsInChildren<MeshRenderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; wet.Add(r); }
                screen = new Texture2D(320, 200, TextureFormat.RGBA32, true) { name = "Ecrã da misturadora", wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
                shown = RealControl.Glowing(Color.white * 1.1f, screen);
                glass = Kit.Show("Ecrã", root, near.t.Find("Ecrã").GetComponent<MeshFilter>().sharedMesh, shown).GetComponent<MeshRenderer>();
                Kit.Share(glass.GetComponent<MeshFilter>().sharedMesh);
                glass.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                g.Near(glass);
                lamp = MachineModel.StateLamp(root, 0);
                lamp.transform.localPosition = RealMixer.LampAt;
            }
            g.Close(root.gameObject);
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length && r != pool; i++) if (mats[i] == Mats.Sample(Wet) || mats[i] == Mats.Sample(Dry)) inks.Add((r, i, mats[i] == Mats.Sample(Dry)));
                for (int i = 0; i < mats.Length && kind == VatKind.Misturadora; i++) for (int p = 0; p < portInks.Length; p++) if (mats[i] == Mats.Sample(portInks[p])) meters.Add((r, i, p));
            }
        }

        /// <summary>Só o que é da misturadora: da boca da bomba dela até ao tubo do teto, no meio da segunda célula.</summary>
        static void Riser(Link k)
        {
            var o = RealMixer.Out;
            k.On(RealPlumbing.Steel, default, X, Y, Z).Pipe(RealPlumbing.R, 0.05f, o, new Vector3(1, o.y, 0), new Vector3(1, 1.9f, 0));
            foreach (float y in new[] { 0.55f, 1.55f }) RealPlumbing.Flange(k, new Vector3(1, y, 0), Y);
            RealPlumbing.BallValve(k, new Vector3(1, 1.02f, 0), Y, -Z, X, RealPlumbing.R);
            RealPlumbing.Band(k, Wet, new Vector3(1, 1.28f, 0), Y, RealPlumbing.R, 0.12f);
            // Um pé que segura o tubo ao chão.
            k.On(RealPlumbing.Galva, new Vector3(1.06f, 0, 0.06f), X, Z, Y).Plate(Mold.Rect(0.12f, 0.12f, 0.006f), 0, 0.008f, 0.0015f, 1).Plate(Mold.Rect(0.034f, 0.034f, 0.004f), 0.008f, 0.8f, 0.001f, 1);
            RealPlumbing.Clamp(k, new Vector3(1, 0.76f, 0), Y, new Vector3(1.06f, 0.76f, 0.06f));
        }

        static void Tank(Link k)
        {
            float was = RealTanks.More;
            (RealTanks.More, RealTanks.Window) = (More, true);
            try { RealTanks.Tank(k, Wet, 0, 0); } finally { (RealTanks.More, RealTanks.Window) = (was, false); }
            // Da bomba ao coletor por cima da tampa, que deixa entrar por uma boca e sair pela outra.
            const float top = 1.8f, z = -0.25f;
            float axle = 0.005f + RealPlumbing.Axle;
            var up = RealTanks.Riser;
            k.On(RealPlumbing.Steel, default, X, Y, Z).Pipe(RealPlumbing.R, 0.05f, new Vector3(0.08f + RealPlumbing.Mouth, axle, up.z), new Vector3(up.x, axle, up.z), new Vector3(up.x, top, up.z), new Vector3(up.x, top, z), new Vector3(-0.2f, top, z));
            foreach (float x in new[] { -0.15f, 0.15f })
            {
                k.On(RealPlumbing.Steel, new Vector3(x, 0, z), X, Z, Y).Turn(24, (top, RealPlumbing.R), (1.93f, RealPlumbing.R));
                RealPlumbing.Actuated(k, new Vector3(x, 1.87f, z), Y, -Z);
                RealPlumbing.Along(k, RealPlumbing.Metal, new Vector3(x, top, z), X).Turn(24, (-0.045f, 0.022f), (-0.045f, 0.03f), (0.045f, 0.03f), (0.045f, 0.022f));
                k.On(RealPlumbing.Galva, new Vector3(x * 0.4f, 1.62f, z), X, Z, Y).Plate(Mold.Rect(0.03f, 0.03f, 0.004f), 0, top - 1.62f - 0.02f, 0.001f, 1);
            }
            RealPlumbing.Band(k, Wet, new Vector3(up.x, 1.15f, up.z), Y, RealPlumbing.R, 0.12f);
        }

        static Mesh Pool()
        {
            var m = new Mold();
            m.Axes(default, X, Z, Y).Turn(56, (0, RealTanks.Rad - 0.014f), (1, RealTanks.Rad - 0.014f), (1, 0));
            return m.Mesh("Tinta do depósito");
        }

        /// <summary>A tinta sobe ou desce até esta parte do depósito. Sem tempo, fica já lá.</summary>
        public void Level(float share, float dt)
        {
            if (!pool) return;
            float now = dt <= 0 || level < 0 ? share : Mathf.MoveTowards(level, share, 0.5f * dt);
            if (now == level) return;
            level = now;
            pool.enabled = level > 0.0005f;
            float low = RealTanks.Low - 0.06f, high = Mathf.Lerp(RealTanks.Low, RealTanks.Full, level);
            pool.transform.localPosition = Y * low;
            pool.transform.localScale = new Vector3(1, high - low, 1);
        }

        public void Meters(int[] now)
        {
            foreach (var (r, i, port) in meters)
            {
                var mats = r.sharedMaterials;
                mats[i] = now[port] < 0 ? Mats.Sample(RealPlumbing.Metal) : RealInk.Ready(now[port]);
                r.sharedMaterials = mats;
            }
        }

        /// <summary>A cor que tem, e as partes que o ecrã mostra. Sem cor, não se vê tinta nenhuma.</summary>
        public void Show(int ink, int[] parts)
        {
            foreach (var (r, i, dry) in inks)
            {
                var mats = r.sharedMaterials;
                mats[i] = ink < 0 ? Mats.Sample(RealPlumbing.Metal) : RealInk.Ready(ink);
                r.sharedMaterials = mats;
            }
            if (pool && ink >= 0) pool.sharedMaterial = RealInk.Ready(ink);
            if (screen == null) return;
            foreach (var r in wet) r.enabled = ink >= 0;
            if (ink >= 0) foreach (var r in wet) r.sharedMaterial = Stirred(ink);
            parts ??= ink >= 0 ? Paints.Parts(ink) : new int[Paints.Bases];
            RealMixer.Picture(screen, parts, ink >= 0);
            lamp.SetActive(ink >= 0);
        }

        /// <summary>A tinta a rodar, com os fios das cores que entraram. As misturadoras com a mesma cor partilham-na.</summary>
        static Material Stirred(int ink)
        {
            if (stirred.TryGetValue(ink, out var m) && m) return m;
            stirred[ink] = m = Mats.Copy("RealSwirl");
            m.SetTexture("_BaseMap", RealMixer.Stir(null, Paints.Parts(ink)));
            return m;
        }

        public void Tick(float dt)
        {
            if (!eye.isVisible) return;
            shaft.localRotation *= Quaternion.Euler(0, -150 * dt, 0);
            paint.localRotation *= Quaternion.Euler(0, -38 * dt, 0);
        }

        public void Dispose()
        {
            if (screen) Object.Destroy(screen);
            if (shown) Object.Destroy(shown);
        }
    }
}
