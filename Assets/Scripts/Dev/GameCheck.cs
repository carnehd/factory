using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>
    /// Ensaio do jogo completo sem ninguém a ver: Factory.exe -batchmode -nographics -ensaio-jogo.
    /// Faz andar o tempo depressa com tapetes, cantos, encomendas, estantes, empilhadoras, níveis e elevadores,
    /// escreve no registo o que falhou e fecha. Com -parte nome faz só uma parte, para correrem várias ao mesmo tempo.
    /// </summary>
    public sealed partial class GameCheck : MonoBehaviour
    {
        const float Step = 0.02f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ensaio-jogo") < 0) return;
            Application.runInBackground = true;
            // Não mexe nas máquinas guardadas do jogador.
            var args = Environment.GetCommandLineArgs();
            int nv = Array.IndexOf(args, "-nivel");
            if (nv >= 0) beltLevel = int.Parse(args[nv + 1]);
            int at = Array.IndexOf(args, "-parte");
            part = at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
            Game.saveFolder = System.IO.Path.Combine(Application.temporaryCachePath, "ensaio" + part);
            Game.start = Game.testStart;
            System.IO.Directory.CreateDirectory(Game.saveFolder);
            Game.startSpeed = 0;
            Crowd.Everything = Array.IndexOf(args, "-escondido") < 0;
            PrepareSaving();
            DontDestroyOnLoad(new GameObject("Ensaio do jogo").AddComponent<GameCheck>().gameObject);
        }

        /// <summary>guardar, reabrir, espaco, passos (só quando pedidas), chao, estantes, tapetes1, tapetes2, acaso1 a acaso3 ou o nome de um elevador. Null faz tudo.</summary>
        static string part;
        /// <summary>Com -nivel 2, os tapetes de todas as variantes são do último nível.</summary>
        static int beltLevel;
        static bool Does(string name) => part == null || part == name;

        int checks, bad;
        static Game G => Game.I;
        static Vector2Int C(int x, int z, int level = 0) => FactoryGrid.On(level, new Vector2Int(x, z));
        static int Got => G.Delivered + G.Wrong;

        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;
        void OnLog(string m, string stack, LogType t) { if (t == LogType.Exception || t == LogType.Error || t == LogType.Assert) bad++; }

        void Check(bool ok, string what)
        {
            checks++;
            if (ok) Debug.Log("[Jogo] certo: " + what); else Debug.LogError("[Jogo] FALHA: " + what);
        }

        static Vector2Int[] Way(params Vector2Int[] corners)
        {
            var l = new List<Vector2Int> { corners[0] };
            for (int i = 1; i < corners.Length; i++)
                while (l[l.Count - 1] != corners[i])
                {
                    var a = l[l.Count - 1];
                    var d = corners[i] - a;
                    l.Add(a + (d.x != 0 ? new Vector2Int(Math.Sign(d.x), 0) : new Vector2Int(0, Math.Sign(d.y))));
                }
            return l.ToArray();
        }

        static void Clear()
        {
            foreach (var e in G.grid.entities.ToArray()) G.RemoveEntity(e);
            G.build.Kind = default;
            G.build.BeltLevel = 0;
            G.build.Corner = default;
        }

        // ---------- Andar o tempo e ver se alguma coisa salta ----------

        readonly Dictionary<Transform, Vector3> last = new Dictionary<Transform, Vector3>();
        int jumps;
        string jump;

        void Watch()
        {
            var world = G.world;
            for (int i = 0; i < world.childCount; i++)
            {
                var t = world.GetChild(i);
                if (t.name != "Peça") continue;
                if (last.TryGetValue(t, out var p) && (t.position - p).magnitude > 0.3f && jumps++ == 0) jump = $"de {p} para {t.position}";
                last[t] = t.position;
            }
        }

        /// <summary>Anda o tempo até a condição ser verdade ou passarem estes segundos de jogo.</summary>
        IEnumerator Run(float seconds, Func<bool> done = null, Action each = null)
        {
            int steps = Mathf.RoundToInt(seconds / Step);
            for (int i = 0; i < steps && (done == null || !done()); i++)
            {
                G.simSpeed = 1;
                G.Simulate(Step);
                G.simSpeed = 0;
                Watch();
                each?.Invoke();
                if (i % 1000 == 999) { last.Clear(); yield return null; }
            }
        }

        IEnumerator Start()
        {
            yield return null;
            yield return null;
            G.simSpeed = 0;
            if (part == "guardar") yield return Saving();
            else if (part == "jogos") yield return Games();
            else if (part == "reabrir") Reopen();
            else if (part == "espaco") yield return Space();
            else if (part == "passos") yield return Steps();
            else if (part == "contas") yield return Bills();
            else if (part == "divida") yield return Debt();
            else if (part == "linhas") yield return Stored();
            else if (part == "zonas") yield return Named();
            else if (part == "entradas") yield return Entries();
            else if (part == "empilhadoras") yield return Forklifts();
            else if (part == "trajetos") yield return Tracks();
            else if (part == "frota") yield return Fleet();
            else if (part == "conduzir") yield return Hands();
            else if (part == "armazem") yield return StoreSpace();
            else if (part == "semfim") yield return EndlessShelves();
            else if (part == "voltar") yield return FlowBack();
            else if (part == "minielevador") yield return HopRules();
            else if (part == "substituir") yield return SwapRules();
            else if (part == "material") yield return PaidMaterial();
            else if (part == "patio") yield return YardRules();
            else if (part == "repor") yield return Restocking();
            else if (part == "grupos") yield return Grouped();
            else if (part == "pedidos") yield return Orders();
            else if (part == "pintar") yield return Painting();
            else if (part == "tubos") yield return Tubing();
            else if (part == "tres") yield return SideBySide();
            else if (part == "materiais") yield return PairMaterials();
            else if (part == "lixo") yield return BinRules();
            else if (part == "mesa") yield return TurnerRules();
            else if (part == "lixa") yield return SandRules();
            else if (part == "vidrojogo") yield return GlassRules();
            else if (part == "vidrofrio") yield return ColdRules();
            else if (part == "polir") yield return ShineRules();
            else if (part == "garras") yield return ClawRules();
            else if (part == "pulmao") yield return RackRules();
            else if (part == "saidas") yield return OutletRules();
            else if (part == "forno") yield return OvenRules();
            else if (part == "passar") yield return KilnRules();
            else if (part == "andar") yield return StrollRules();
            else if (part == "tinta") yield return VatRules();
            else if (part == "cruzar") yield return CrossRules();
            else if (part == "alturas") yield return DeckRules();
            else if (part == "rodar") yield return TurnRules();
            else if (part == "guia") yield return PatternRules();
            else if (part == "alcance") yield return ReachRules();
            else if (part == "controlo") yield return CheckerRules();
            else if (part == "separador") yield return SorterRulesCheck();
            else if (part == "oval") yield return OvalRules();
            else if (part == "aolado") yield return AsideRules();
            else if (part == "fonte") yield return FeederRules();
            else if (part == "puxarpeca") yield return SortDragRules();
            else if (part == "visor") yield return GaugeRules();
            else if (part == "automatizacao") yield return SenseRules();
            else if (part == "fim") yield return GearRules();
            else if (part == "embalar") yield return PackRules();
            else if (part == "caixote") yield return CrateRules();
            else if (part == "secar") yield return DryRules();
            else if (part == "fixar") yield return FixRules();
            else if (part == "acessorios") yield return ExtraRules();
            else if (part == "grampo") yield return ClampRules();
            else if (part == "plastico") yield return PlasticRules();
            else if (part == "enrolar") yield return WindRules();
            else if (part == "valvula") yield return ValveRules();
            else if (part == "deposito") yield return TankRules();
            else if (part == "tubosantes") yield return TubesOfBefore();
            else if (part == "cantos") yield return CornerRules();
            else if (part == "rodas") yield return SwivelRules();
            else if (part == "colar") yield return ClipRules();
            else if (part == "controlocontas") yield return CheckerMoney();
            else if (part == "desgaste") yield return CareRules();
            else if (part == "dobrar") yield return BendRules();
            else if (part == "copia") yield return CopyRules();
            else if (part == "vidroareia") yield return CulletRules();
            else if (part == "desenhar") yield return SketchRules();
            else if (part == "medidas") yield return MeasureRules();
            else if (part == "inspecao") yield return InspectorRules();
            else if (part == "remover") yield return RemovedDesign();
            else if (part == "torre") yield return TowerRecipe();
            else if (part == "semelhanca") yield return LikenessRules();
            else if (part == "lampiao") yield return LanternRecipe();
            else if (part == "regras") yield return BeltLaws();
            else if (part == "desgaste") yield return BeltWear();
            else if (part == "larguras") yield return Wide();
            else if (part == "curvas") yield return WideCurves();
            else if (part == "tudolargo") yield return WideChance();
            else if (part == "sala") yield return ClosedStore();
            else if (part == "tapetereal") yield return RealBelts();
            else if (part == "tapeteparado") yield return BeltStops();
            else if (part == "fila") yield return BeltQueues();
            else if (part == "elevadores") yield return LiftRules();
            else if (part != null && part.StartsWith("ritmo")) yield return LiftPace(part.Substring(5));
            else yield return Rest();
            Debug.Log($"[Jogo] Ensaio: {(bad == 0 && checks > 0 ? "passou" : "FALHOU")}, {checks} verificações, {bad} problemas");
            Application.Quit();
        }

        IEnumerator Rest()
        {
            // A parte ao acaso também começa pela linha de exemplo, para ter dinheiro para máquinas.
            if (Does("chao")) yield return Ground();
            if (Does("estantes") || (part != null && part.StartsWith("acaso"))) yield return Example();
            if (Does("estantes")) yield return Storage();
            yield return Belts();
            yield return Lifts();
            for (int i = 1; i <= 3; i++) if (Does("acaso" + i)) yield return Everything(i);
        }

        // ---------- Ensaios ----------

        static void Earn(int money) { while (G.Money < money) G.Deliver(G.orders.Current.target); }

        /// <summary>A área de chão à vista em cada nível, para apanhar buracos e sobreposições.</summary>
        static float Covered(int level)
        {
            float area = 0;
            var t = G.world.Find("Chão do nível " + (level + 1));
            if (!t) return 0;
            foreach (var f in t.GetComponentsInChildren<MeshFilter>())
            {
                if (f.name != "Base") continue;
                var (v, tr) = (f.sharedMesh.vertices, f.sharedMesh.triangles);
                for (int i = 0; i < tr.Length; i += 3) area += Vector3.Cross(v[tr[i + 1]] - v[tr[i]], v[tr[i + 2]] - v[tr[i]]).y / 2;
            }
            return area;
        }

        /// <summary>A área que o chão deste nível devia tapar, seja qual for a forma da fábrica.</summary>
        static float Whole(int level)
        {
            if (level == 0) { int n = 0; foreach (var c in FactoryGrid.IndoorBounds.allPositionsWithin) if (FactoryGrid.Indoor(c)) n++; return n; }
            float a = FactoryGrid.Count(level);
            foreach (var e in Outline.Of(c => FactoryGrid.Inside(FactoryGrid.On(level, c)), FactoryGrid.Bounds(level)))
            {
                a += e.Count * Floors.Out;
                // Cada canto conta uma vez: para fora soma um quadradinho, para dentro está contado duas vezes.
                if (e.along) a += ((e.openA ? 1 : -1) + (e.openB ? 1 : -1)) * Floors.Out * Floors.Out;
            }
            foreach (var h in Floors.Holes(G.grid, level)) a -= h.width * h.height;
            return a;
        }

        /// <summary>Aplicar chão, pagar, e ver as empilhadoras andarem mais depressa.</summary>
        IEnumerator Ground()
        {
            Check(G.floors.Laid.Count == 0 && Mathf.Abs(Covered(0) - Whole(0)) < 0.1f, $"a fábrica começa toda em betão gasto ({Covered(0):0.0} de {Whole(0):0.0})");
            var zone = new RectInt(3, 2, 5, 4);
            int money = G.Money, price = Balance.Floors[1].price;
            Check(G.floors.Price(0, zone, 1) == 20 * price && G.Money == money, "o preço sabe-se antes de pagar");
            Check(G.LayFloor(0, zone, 1) && G.Money == money - 20 * price, "aplicar chão desconta o preço");
            yield return null;
            Check(G.floors[C(3, 2)] == 1 && G.floors[C(7, 5)] == 1 && G.floors[C(8, 5)] == 0 && G.floors[C(3, 6)] == 0, "muda só as células do retângulo");
            money = G.Money;
            Check(!G.LayFloor(0, zone, 1) && G.Money == money, "o mesmo chão não se paga duas vezes");
            Check(G.floors.Price(0, new RectInt(3, 2, 6, 4), 1) == 4 * price, "só se pagam as células que mudam");
            Check(!G.LayFloor(0, FloorPlan.Area(0), 3) && G.Money == money && G.floors[C(3, 2)] == 1, "sem dinheiro não muda nada");

            // Zonas ao acaso, umas por cima das outras, em dois níveis com um elevador.
            G.ResizeWarehouse(30, 20);
            G.SetLevels(3);
            G.PlaceLift(LiftKind.Garfos, false, C(8, 12), 1);
            var r = new System.Random(5);
            for (int i = 0; i < 60; i++)
            {
                int l = r.Next(3);
                var a = FloorPlan.Area(l);
                var at = new Vector2Int(r.Next(a.xMin, a.xMax), r.Next(a.yMin, a.yMax));
                Earn(3000);
                G.LayFloor(l, new RectInt(at, new Vector2Int(r.Next(1, Mathf.Min(13, a.xMax - at.x + 1)), r.Next(1, Mathf.Min(13, a.yMax - at.y + 1)))), r.Next(6));
                yield return null;
                if (Mathf.Abs(Covered(l) - Whole(l)) > 0.1f) Check(false, $"nível {l + 1}: o chão tapa {Covered(l):0.0} em vez de {Whole(l):0.0}");
            }
            Check(true, "zonas ao acaso tapam sempre o chão todo, sem buracos nem sobreposições");
            G.LayFloor(2, new RectInt(1, 1, 2, 2), G.floors[C(1, 1, 2)] == 5 ? 4 : 5);
            Clear();
            G.LayFloor(0, new RectInt(28, 18, 2, 2), G.floors[C(28, 18)] == 5 ? 4 : 5);
            G.SetLevels(1);
            G.ResizeWarehouse(24, 14);
            yield return null;
            Check(Mathf.Abs(Covered(0) - Whole(0)) < 0.1f && Covered(1) == 0, "encolher a fábrica refaz o chão à medida");
            G.SetLevels(3);
            G.ResizeWarehouse(30, 20);
            Check(G.floors[C(1, 1, 2)] == 0 && G.floors[C(28, 18)] == 0, "o espaço novo vem com betão gasto");
            G.SetLevels(1);
            G.ResizeWarehouse(24, 14);

            // A mesma encomenda em cada chão: mede a velocidade máxima e o tempo até à estante.
            var w = G.warehouse;
            var kind = w.Wanted;
            w.Add(kind, new Vector2Int(-12, 10), 2, G.world);
            float[] top = new float[3], time = new float[3];
            int[] kinds = { 0, 1, 3 };
            for (int k = 0; k < 3; k++)
            {
                Earn(20000);
                G.LayFloor(0, FloorPlan.Area(0), 0);
                if (k > 0) G.LayFloor(0, FloorPlan.Area(0), kinds[k]);
                yield return Run(30);
                w.Order(kind, Warehouse.LoadSize);
                int trips = w.Stowed;
                yield return Run(200, () => w.trucks.Exists(f => f.InYard && f.Load != null));
                var one = w.receiver.InYard ? w.receiver : w.feeder;
                var was = one.Position;
                yield return Run(200, () => w.Stowed > trips, () =>
                {
                    top[k] = Mathf.Max(top[k], (one.Position - was).magnitude / Step);
                    was = one.Position;
                    time[k] += Step;
                });
            }
            Check(Mathf.Abs(top[1] / top[0] - Balance.Floors[1].drive) < 0.03f && Mathf.Abs(top[2] / top[0] - Balance.Floors[3].drive) < 0.03f,
                $"a empilhadora anda mais depressa no chão melhor (betão gasto {top[0]:0.00}, polido {top[1]:0.00}, resina verde {top[2]:0.00} células por segundo)");
            Check(time[1] < time[0] * 0.95f && time[2] < time[1] * 0.97f, $"e arruma a carga em menos tempo ({time[0]:0.0}, {time[1]:0.0} e {time[2]:0.0} s)");
            Clear();
            G.LayFloor(0, FloorPlan.Area(0), 0);
        }

        /// <summary>A linha de exemplo, com a estante, o camião e as duas empilhadoras a sério.</summary>
        IEnumerator Example()
        {
            G.BuildExample();
            Check(G.warehouse.shelves.Count == 1 && G.warehouse.Stored(RawForm.Cubo) == Warehouse.LoadSize, "a linha de exemplo põe uma estante com uma carga");
            float time = 0;
            yield return Run(60, () => G.Delivered >= 1, () => time += Step);
            Check(G.Delivered >= 1, $"a primeira peça chega ao fim {time:0} s depois");
            // 6 cubos da estante e 12 do camião: cada um dá duas metades.
            yield return Run(240, () => Got >= 36);
            Check(Got == 36, $"as 18 peças da estante e do camião dão 36 metades ({Got})");
            Check(G.warehouse.Outside(RawForm.Cubo) == 0 && G.warehouse.Stored(RawForm.Cubo) == 0, "não fica nada esquecido pelo caminho");
            Clear();
        }

        float nearest;
        int close, ticks;

        void Drivers()
        {
            foreach (var f in new[] { G.warehouse.receiver, G.warehouse.feeder })
            {
                var p = f.Position;
                var e = G.grid[new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z))];
                if (e is Shelf) { nearest = -1; return; }
            }
            float d = (G.warehouse.receiver.Position - G.warehouse.feeder.Position).magnitude;
            nearest = Mathf.Min(nearest, d);
            ticks++;
            if (d < 1.3f) close++;
        }

        /// <summary>Encomendas de todos os materiais, cada uma para a estante dela, e da estante para a linha.</summary>
        IEnumerator Storage()
        {
            var w = G.warehouse;
            var kinds = new List<RawKind> { RawKind.Sand };
            foreach (var m in new[] { Substance.Madeira, Substance.Ferro, Substance.Alumínio })
                foreach (var f in Warehouse.Forms) kinds.Add(new RawKind(f, m));
            foreach (var k in kinds)
            {
                var l = new RawLoad(k, Warehouse.LoadSize, null);
                if (l.Length > 1.5f || l.Height > 1.5f || l.Width > 1.45f || l.Placed != Warehouse.LoadSize) Check(false, $"a carga de {RawLoad.Name(k)} não cabe na estante: {l.Length:0.00} x {l.Height:0.00} x {l.Width:0.00}, {l.Placed} peças");
                l.Destroy();
            }
            nearest = 99;
            for (int from = 0; from < kinds.Count; from += 4)
            {
                var now = kinds.GetRange(from, Mathf.Min(4, kinds.Count - from));
                // Encomenda antes de haver estantes: fica tudo lá fora à espera.
                w.Wanted = kinds[(from + 8) % kinds.Count];
                foreach (var k in now) w.Order(k, 12);
                yield return Run(60, () => w.Homeless != null);
                if (w.Homeless == null) Check(false, "o jogo devia avisar que falta uma estante");
                foreach (var k in now)
                {
                    bool spot = w.FindSpot(out var at, out int rot);
                    if (!spot) { Check(false, "não há sítio para quatro estantes"); continue; }
                    w.Add(k, at, rot, G.world);
                }
                yield return Run(400, () => now.TrueForAll(k => w.Stored(k) == 12), Drivers);
                Check(now.TrueForAll(k => w.Stored(k) == 12 && w.Outside(k) == 0), "cada encomenda vai para a estante certa: " + string.Join(", ", now.ConvertAll(k => $"{w.Stored(k)} {RawLoad.Name(k)}")));
                // Mudar de material a meio: nada se perde.
                foreach (var k in now)
                {
                    G.SetRaw(k);
                    yield return Run(7, null, Drivers);
                }
                G.SetRaw(now[0]);
                yield return Run(40, null, Drivers);
                int total = 0;
                foreach (var k in now) total += w.Stored(k) + (w.receiver.Load != null && w.receiver.Load.kind == k ? w.receiver.Load.count : 0) + (w.feeder.Load != null && w.feeder.Load.kind == k ? w.feeder.Load.count : 0);
                Check(total + G.dock.Count == now.Count * 12, $"mudar de material não perde peças ({total} guardadas, {G.dock.Count} na entrada)");
                Clear();
                // O que ainda ia nos garfos pode chegar à mesa já depois.
                yield return Run(30);
                G.dock.ClearStock();
            }
            Check(w.receiver.Lost == 0 && w.feeder.Lost == 0, $"as empilhadoras têm sempre caminho ({w.receiver.Lost}, {w.feeder.Lost})");
            Check(nearest >= 0, "as empilhadoras nunca passam por dentro de uma estante");
            Check(close < ticks / 500, $"as empilhadoras não se atravessam ({close * Step:0.0} s em {ticks * Step:0} s)");
            Debug.Log($"[Jogo] distância mínima entre as empilhadoras: {nearest:0.0}; arrumaram {w.receiver.Stowed} e {w.feeder.Stowed}, abasteceram {w.receiver.Fed} e {w.feeder.Fed}");
        }

        /// <summary>Todas as variantes de tapete com todas as maneiras de virar, para os dois lados.</summary>
        IEnumerator Belts()
        {
            G.orders.Skip();
            foreach (var shape in new RawKind[] { RawForm.Cubo, RawForm.Varão, RawForm.Barra, RawForm.Chapa })
            {
                // A peça que ia a sair volta para a mesa, e sai com o resto do material.
                yield return Run(1);
                G.Supply(shape);
                foreach (CornerKind corner in Enum.GetValues(typeof(CornerKind)))
                    foreach (ConveyorKind kind in Enum.GetValues(typeof(ConveyorKind)))
                    {
                        // Com as outras formas chega uma variante: o canto é que muda.
                        // Os varões são estreitos de mais para os rolos: vão na malha.
                        if (shape != RawForm.Cubo && kind != (shape == RawForm.Varão ? ConveyorKind.Malha : ConveyorKind.Rolos)) continue;
                        if (!Does(shape == RawForm.Cubo && (int)kind < 5 ? "tapetes1" : "tapetes2")) continue;
                        G.build.Kind = kind;
                        G.build.Corner = corner;
                        G.build.BeltLevel = beltLevel;
                        var line = Way(Dock.Out, C(5, 7), C(5, 11), C(9, 11), C(9, 3), C(14, 3), C(14, 7), Delivery.In);
                        G.PlaceBelts(line, true);
                        jumps = 0;
                        last.Clear();
                        // Um tapete mais lento do que o simples leva mais tempo a encher, e depois entrega na mesma proporção.
                        float pace = Mathf.Min(1, Balance.BeltSpeed(kind, beltLevel) / CornerDevice.Speed);
                        yield return Run(60 / pace - 60);
                        int before = Got;
                        float time = 0;
                        yield return Run(60);
                        yield return Run(60, null, () => time += Step);
                        int n = Got - before;
                        // O canto mais lento leva uma peça de cada vez em pouco mais de 2 s.
                        if (n < 25 * pace || jumps > 0) Check(false, $"tapete {kind}, canto {corner}, {RawLoad.Name(shape)}: {n} peças em 2 min, {jumps} saltos {jump}");
                        else { checks++; Debug.Log($"[Jogo] tapete {kind}, canto {corner}, {RawLoad.Name(shape)}: {n} peças em 2 min"); }
                        foreach (var c in line) if (G.grid[c] is Belt b) G.RemoveEntity(b);
                        Check0(G.belts.Count == 0, "ficaram peças soltas sem tapete");
                        yield return null;
                    }
            }
        }

        void Check0(bool ok, string what) { if (!ok) Check(false, what); }

        /// <summary>Sobe e volta a descer, com cada tipo de elevador e vários números de níveis.</summary>
        IEnumerator Lifts()
        {
            foreach (LiftKind kind in Enum.GetValues(typeof(LiftKind)))
                foreach (int levels in new[] { 2, 3, 5 })
                {
                    if (!Does(kind.ToString())) continue;
                    Clear();
                    G.ResizeWarehouse(40, 30);
                    SetMoney(1000000);
                    Check0(G.SetLevels(levels), "não deixou mudar o número de níveis");
                    G.Supply(levels == 3 ? RawForm.Varão : RawForm.Cubo);
                    // Sobe de um em um até ao topo, volta a entrar em cada nível, e desce noutro elevador.
                    var up = G.PlaceLift(kind, false, C(8, 7), 1);
                    var down = G.PlaceLift(kind, true, C(8, 17), 1);
                    if (up == null || down == null) { Check(false, $"não coube o elevador {kind}"); continue; }
                    up.level = down.level = Balance.LiftLevels - 1;
                    int top = levels - 1;
                    int ux = up.OutCell(0).x, dx = down.OutCell(0).x;
                    G.PlaceBelts(Way(Dock.Out, C(7, 7)), true);
                    for (int l = 0; l < top; l++)
                    {
                        up.SetRoute(l, l + 1);
                        down.SetRoute(l + 1, l);
                    }
                    // Nos níveis do meio a saída dá a volta por trás e entra outra vez.
                    for (int l = 1; l < top; l++)
                    {
                        G.PlaceBelts(Way(up.OutCell(l), C(ux + 1, 7, l), C(ux + 1, 2, l), C(5, 2, l), C(5, 7, l), C(7, 7, l)), true);
                        G.PlaceBelts(Way(down.OutCell(l), C(dx + 1, 17, l), C(dx + 1, 24, l), C(5, 24, l), C(5, 17, l), C(7, 17, l)), true);
                    }
                    G.PlaceBelts(Way(up.OutCell(top), C(ux + 1, 7, top), C(ux + 1, 12, top), C(4, 12, top), C(4, 17, top), C(7, 17, top)), true);
                    G.PlaceBelts(Way(down.OutCell(0), C(dx + 2, 17), C(dx + 2, 7), Delivery.In), true);
                    jumps = 0;
                    last.Clear();
                    int before = Got;
                    yield return Run(150 + levels * 60);
                    int n = Got - before;
                    Check(n >= 5 && jumps == 0, $"elevador {kind}, {levels} níveis: {n} peças sobem e descem, {jumps} saltos {jump}");
                    Check0(up.Blocked < 0 && down.Blocked < 0, "há uma saída entupida");
                    // Um nível a mais e a menos com tudo a andar.
                    if (levels < 5)
                    {
                        Check0(G.SetLevels(levels + 1), "não deixou pôr outro nível");
                        yield return Run(20);
                        Check0(G.SetLevels(levels), "não deixou tirar o nível vazio");
                        before = Got;
                        jumps = 0;
                        last.Clear();
                        yield return Run(200);
                        Check0(Got > before, $"a linha pára depois de mudar o número de níveis ({kind})");
                    }
                    Check0(!G.SetLevels(1), "deixou tirar níveis com coisas lá");
                }
            Clear();
            Check(G.SetLevels(1), "sem nada nos pisos de cima, a fábrica volta a ter um nível");
        }

        /// <summary>Construir e apagar ao acaso, com tudo a andar.</summary>
        IEnumerator Everything(int seed)
        {
            var r = new System.Random(10 + seed);
            G.ResizeWarehouse(24, 14);
            G.warehouse.Endless = false;
            for (int i = 0; i < 1000; i++)
            {
                int level = r.Next(FactoryGrid.Levels);
                Vector2Int a = C(r.Next(2, 22), r.Next(14), level), b = C(r.Next(2, 22), r.Next(14), level);
                switch (r.Next(12))
                {
                    case 0: case 1: case 2:
                        G.build.Kind = (ConveyorKind)r.Next(7);
                        G.build.BeltLevel = r.Next(Balance.BeltLevels);
                        G.build.Corner = (CornerKind)r.Next(5);
                        G.PlaceBelts(Way(a, b), true);
                        break;
                    case 3: if (G.library.items.Count > 0) G.PlaceMachine(G.library.items[r.Next(G.library.items.Count)], a, r.Next(4)); break;
                    case 4: G.PlaceLift((LiftKind)r.Next(4), r.Next(2) == 0, C(a.x, FactoryGrid.Z(a)), r.Next(4)); break;
                    case 5: case 6: case 7: if (G.grid[a] != null) G.RemoveEntity(G.grid[a]); break;
                    case 8: if (i % 2 == 0) G.SetLevels(r.Next(1, 6)); else G.LayFloor(level, new RectInt(a.x, FactoryGrid.Z(a), 2, 1), r.Next(6)); break;
                    case 9: G.SetRaw(new RawKind((RawForm)r.Next(7), (Substance)r.Next(2))); break;
                    case 10:
                        if (G.warehouse.shelves.Count > 3 && r.Next(2) == 0) G.RemoveEntity(G.warehouse.shelves[r.Next(G.warehouse.shelves.Count)]);
                        else G.PlaceShelf(G.warehouse.Wanted, new Vector2Int(r.Next(-14, -1), r.Next(-3, 16)), r.Next(4));
                        break;
                    default:
                        if (G.warehouse.yard.Coming < 4) G.warehouse.Order(G.warehouse.Wanted, 6);
                        if (r.Next(3) == 0) foreach (var e in G.grid.entities) if (e is LiftStation s) s.SetRoute(r.Next(FactoryGrid.Levels), r.Next(-1, FactoryGrid.Levels));
                        break;
                }
                yield return Run(0.4f);
                last.Clear();
                if (i % 50 == 0) yield return null;
                if (i % 600 == 599) Clear();
            }
            Clear();
            yield return null;
            Check(G.belts.Count == 0, "depois de construir e apagar ao acaso não ficam peças soltas");
            int loose = 0;
            for (int i = 0; i < G.world.childCount; i++) if (G.world.GetChild(i).name == "Peça") loose++;
            Check(loose == 0, $"nem peças paradas no ar ({loose})");
            Check(G.SetLevels(1), "e a fábrica volta a um nível");
            Check(G.warehouse.receiver.Lost < 100 && G.warehouse.feeder.Lost < 100, $"as empilhadoras não ficam presas ({G.warehouse.receiver.Lost}, {G.warehouse.feeder.Lost})");
        }
    }
}
