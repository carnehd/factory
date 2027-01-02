using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Abre um jogo guardado numa pasta à parte e mede as imagens por segundo: Factory.exe -ensaio-cheio pasta [-esperar segundos].</summary>
    public sealed class FullCheck : MonoBehaviour
    {
        /// <summary>Chamado por FrameCheck, que as versões já feitas conhecem: assim basta trocar o ficheiro do jogo.</summary>
        internal static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-ensaio-mil");
            if (at >= 0)
            {
                Game.saveFolder = System.IO.Path.Combine(Application.temporaryCachePath, "ensaio-mil-" + System.Diagnostics.Process.GetCurrentProcess().Id);
                System.IO.Directory.CreateDirectory(Game.saveFolder);
                ThousandTrial.Copy(Game.saveFolder);
                Game.saveInTests = Game.trialMoneyInTests = true;
                Application.runInBackground = true;
                DontDestroyOnLoad(new GameObject("Ensaio das mil").AddComponent<FullCheck>().gameObject);
                return;
            }
            LiftLooks.Init();
            MeshCheck.Init();
            at = Array.IndexOf(args, "-ensaio-cheio");
            if (at < 0) return;
            Game.saveFolder = args[at + 1];
            Game.saveInTests = Game.menuInTests = Game.trialMoneyInTests = Game.endlessInTests = true;
            Application.runInBackground = true;
            DontDestroyOnLoad(new GameObject("Ensaio da fábrica cheia").AddComponent<FullCheck>().gameObject);
        }

        IEnumerator Measure(string what)
        {
            for (int i = 0; i < 5; i++) yield return null;
            var all = new List<float>();
            float end = Time.realtimeSinceStartup + 6;
            while (Time.realtimeSinceStartup < end) { yield return null; all.Add(Time.unscaledDeltaTime * 1000); }
            all.Sort();
            float mid = all.Average();
            Debug.Log($"[Cheia] {what}: {1000 / mid:0} FPS ({mid:0.0} ms), as piores {all[Mathf.Min(all.Count - 1, (int)(all.Count * 0.95f))]:0.0} ms");
        }

        /// <summary>Para onde vai o tempo de cada imagem: tira uma coisa de cada vez e volta a medir.</summary>
        IEnumerator Where(Game g, List<Machine> machines)
        {
            var all = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            Debug.Log($"[Onde] {FindObjectsByType<Transform>(FindObjectsInactive.Include).Length} objetos, {all.Length} desenháveis, {FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude).Length} com versão de longe");
            foreach (var e in g.grid.entities) if (e.go) byGo[e.go.transform] = e is Machine ? "máquinas" : e.GetType().Name;
            string Of(Transform t) { for (; t; t = t.parent) if (byGo.TryGetValue(t, out var s)) return s; return "resto"; }
            var groups = all.GroupBy(r => Of(r.transform)).ToDictionary(x => x.Key, x => x.ToList());
            foreach (var x in groups.OrderByDescending(x => x.Value.Count)) Debug.Log($"[Onde] {x.Key}: {x.Value.Count} desenháveis");
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-contar") >= 0)
            {
                long Tris(Renderer r) { var m = r.GetComponent<MeshFilter>()?.sharedMesh; long n = 0; for (int i = 0; m && i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3; return n; }
                foreach (var x in groups)
                    foreach (var y in x.Value.GroupBy(r => (r.name, r.transform.parent ? r.transform.parent.name.Split(' ')[0] : "", r.shadowCastingMode)).Select(y => (y.Key, n: y.Count(), t: y.Sum(Tris), meshes: y.Select(r => r.GetComponent<MeshFilter>()?.sharedMesh).Distinct().Count(), mats: y.SelectMany(r => r.sharedMaterials).Distinct().Count())).OrderByDescending(y => y.t).Take(24))
                        Debug.Log($"[Onde] {x.Key} | {y.Key.Item2} / {y.Key.name}, {y.Key.shadowCastingMode}: {y.n} × {y.t / y.n} triângulos = {y.t / 1000} mil, {y.meshes} malhas, {y.mats} materiais");
                yield break;
            }
            int two = Array.IndexOf(Environment.GetCommandLineArgs(), "-pares");
            if (two >= 0) { yield return Pairs(g, Environment.GetCommandLineArgs()[two + 1]); yield break; }
            Vector3 P(int x, int z) => FactoryGrid.World(new Vector2Int(x, z));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 10; i++) g.Simulate(0.05f);
            Debug.Log($"[Onde] contas do jogo: {sw.Elapsed.TotalMilliseconds / (50 * g.simSpeed):0.00} ms por passo de 10 ms");
            sw.Restart(); for (int i = 0; i < 5; i++) g.hud.Tick(); Debug.Log($"[Onde] menus: {sw.Elapsed.TotalMilliseconds / 5:0.00} ms por imagem");
            var cam = g.rig.cam; int speed = g.simSpeed;
            var pipe = (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            if (Crowd.Ready)
            {
                g.rig.LookAt(P(60, 45), 40, 20, 45);
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-passos") >= 0) { yield return Steps(g); yield break; }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-quem") >= 0)
                {
                    recorders ??= Array.ConvertAll(counts, c => Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, c));
                    foreach (var (view, look) in new (string, Action)[] { ("perto", () => g.rig.LookAt(P(40, 40), 12, 20, 35)), ("meio", () => g.rig.LookAt(P(60, 45), 40, 20, 45)) })
                    {
                        look();
                        for (int i = 0; i < 90; i++) yield return null;
                        g.simSpeed = 0;
                        for (int i = 0; i < 8; i++) yield return null;
                        long whole = recorders[3].LastValue, calls = recorders[1].LastValue;
                        Debug.Log($"[Onde] {view}: {whole / 1000} mil triângulos, {calls} pedidos");
                        var lines = new List<(long, string)>();
                        var now = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).Where(r => r.enabled).ToList();
                        string Top(Renderer r) { var t = r.transform; while (t.parent && t.parent.parent && !byGo.ContainsKey(t)) t = t.parent; return t.name.Split(' ')[0]; }
                        foreach (var x in now.GroupBy(r => Of(r.transform) + " | " + Top(r) + " / " + r.name))
                        {
                            var some = x.ToList();
                            foreach (var r in some) r.enabled = false;
                            for (int i = 0; i < 4; i++) yield return null;
                            lines.Add((whole - recorders[3].LastValue, $"{x.Key} ({some.Count}): {(whole - recorders[3].LastValue) / 1000} mil triângulos, {calls - recorders[1].LastValue} pedidos"));
                            foreach (var r in some) r.enabled = true;
                        }
                        foreach (var (_, l) in lines.OrderByDescending(l => l.Item1).Take(26)) Debug.Log("[Onde] " + view + ": " + l);
                        g.simSpeed = 1;
                    }
                    yield break;
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-tirar") >= 0)
                {
                    yield return Without(g, pipe, groups);
                    yield break;
                }
                foreach (var (what, a, b, c) in new[] { ("nada", false, false, false), ("de uma vez", true, false, false), ("longe", false, true, false), ("parar", false, false, true), ("longe e parar", false, true, true), ("tudo", true, true, true) })
                {
                    Crowd.Set(a, b, c, false);
                    yield return Span(what);
                    g.simSpeed = 0; yield return Span(what + ", jogo parado");
                    int mask = cam.cullingMask; cam.cullingMask = 0; yield return Span(what + ", parado e sem desenhar"); cam.cullingMask = mask;
                    g.simSpeed = speed;
                }
                yield break;
            }
            foreach (var (name, look) in new (string, Action)[] { ("meia distância", () => g.rig.LookAt(P(60, 45), 40, 20, 45)), ("quase toda", () => g.rig.LookAt(P(145, 46), 160, 0, 60)) })
            {
                look();
                yield return Span(name + ", tudo");
                Debug.Log($"[Onde] à vista: {all.Count(r => r && r.isVisible)}");
                g.simSpeed = 0; yield return Span(name + ", jogo parado");
                int mask = cam.cullingMask; cam.cullingMask = 0; yield return Span(name + ", parado e sem desenhar nada"); cam.cullingMask = mask;
                float far = pipe.shadowDistance; pipe.shadowDistance = 0; yield return Span(name + ", parado e sem sombras"); pipe.shadowDistance = far;
                foreach (var k in new[] { "máquinas", "resto" })
                {
                    if (!groups.TryGetValue(k, out var some)) continue;
                    var on = some.Where(r => r && r.enabled).ToList();
                    foreach (var r in on) r.enabled = false;
                    yield return Span(name + ", parado e sem " + k);
                    foreach (var r in on) if (r) r.enabled = true;
                }
                g.simSpeed = speed;
            }
        }
        static readonly Dictionary<string, double> took = new Dictionary<string, double>();
        static double stamp;
        /// <summary>Mede cada passo de uma imagem no processador, sem precisar do profiler.</summary>
        static void Stamps()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var loop = UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop();
            for (int i = 0; i < loop.subSystemList.Length; i++)
            {
                var phase = loop.subSystemList[i];
                var l = new List<UnityEngine.LowLevel.PlayerLoopSystem>();
                foreach (var s in phase.subSystemList ?? Array.Empty<UnityEngine.LowLevel.PlayerLoopSystem>())
                {
                    string name = phase.type.Name + "." + s.type.Name;
                    l.Add(new UnityEngine.LowLevel.PlayerLoopSystem { type = typeof(FullCheck), updateDelegate = () => stamp = clock.Elapsed.TotalMilliseconds });
                    l.Add(s);
                    l.Add(new UnityEngine.LowLevel.PlayerLoopSystem { type = typeof(FullCheck), updateDelegate = () => took[name] = (took.TryGetValue(name, out double t) ? t : 0) + clock.Elapsed.TotalMilliseconds - stamp });
                }
                phase.subSystemList = l.ToArray();
                loop.subSystemList[i] = phase;
            }
            UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(loop);
        }

        IEnumerator Steps(Game g)
        {
            foreach (var (name, point) in new[] { ("perto", 12f), ("toda", 110f) })
            {
                g.rig.LookAt(FactoryGrid.World(new Vector2Int(60, 46)), point, 0, 45);
                yield return new WaitForSecondsRealtime(1.5f);
                var sum = new Dictionary<string, double>();
                var c = new System.Diagnostics.Stopwatch();
                void Do(string what, Action a) { c.Restart(); a(); sum[what] = (sum.TryGetValue(what, out double t) ? t : 0) + c.Elapsed.TotalMilliseconds; }
                const int N = 60;
                g.simSpeed = 0;
                for (int k = 0; k < N; k++)
                {
                    Do("armazém", () => g.warehouse.Tick(Game.SimStep));
                    foreach (var x in g.grid.entities.GroupBy(e => e.GetType().Name)) { var l = x.ToList(); Do(x.Key, () => { foreach (var e in l) e.Tick(Game.SimStep); }); }
                    Do("peças nos tapetes", () => g.belts.Tick(Game.SimStep));
                    Do("tubos", () => g.tubes.Tick(Game.SimStep));
                    Do("mostrar tapetes", () => g.belts.Runs.Show(Game.SimStep));
                    Do("mostrar células", () => g.belts.Show(0.0001f));
                    Do("mostrar armazém", () => g.warehouse.Show(Game.SimStep));
                    Do("brilho", () => PartItem.Glow());
                    Do("tapetes, desgaste (1 em 50)", () => { if (k % 50 == 0) g.care.Step(); });
                    yield return null;
                }
                g.simSpeed = 1;
                Debug.Log($"[Onde] por passo, {name}: " + string.Join(", ", sum.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value / N:0.00}")));
            }
            Stamps();
            foreach (var (view, look) in new (string, Action)[] { ("perto", () => g.rig.LookAt(FactoryGrid.World(new Vector2Int(40, 40)), 12, 20, 35)), ("meio", () => g.rig.LookAt(FactoryGrid.World(new Vector2Int(60, 45)), 40, 20, 45)), ("toda", () => g.rig.LookAt(FactoryGrid.World(new Vector2Int(60, 46)), 110, 0, 60)) })
            {
                look();
                yield return new WaitForSecondsRealtime(2);
                foreach (bool stop in new[] { false, true })
                {
                    int speed = g.simSpeed;
                    if (stop) g.simSpeed = 0;
                    for (int i = 0; i < 5; i++) yield return null;
                    took.Clear();
                    int from = Time.frameCount; float t = Time.realtimeSinceStartup;
                    yield return new WaitForSecondsRealtime(3);
                    int n = Time.frameCount - from;
                    Debug.Log($"[Onde] {view}{(stop ? ", parado" : "")}: {(Time.realtimeSinceStartup - t) * 1000 / n:0.0} ms = " + string.Join(", ", took.OrderByDescending(x => x.Value).Take(9).Select(x => $"{x.Key} {x.Value / n:0.00}")));
                    if (stop) g.simSpeed = speed;
                }
            }
        }

        /// <summary>Com o desenho novo e o jogo parado, tira uma coisa de cada vez.</summary>
        IEnumerator Without(Game g, UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset pipe, Dictionary<string, List<Renderer>> groups)
        {
            foreach (var (view, look) in new (string, Action)[] { ("perto", () => g.rig.LookAt(FactoryGrid.World(new Vector2Int(40, 40)), 12, 20, 35)), ("meio", () => g.rig.LookAt(FactoryGrid.World(new Vector2Int(60, 45)), 40, 20, 45)), ("toda", () => g.rig.LookAt(FactoryGrid.World(new Vector2Int(60, 46)), 110, 0, 60)) })
            {
                look();
                yield return Span(view + ", tudo a andar");
                int speed = g.simSpeed;
                g.simSpeed = 0;
                yield return Span(view + ", parado");
                Crowd.Set(true, false, true, false); yield return Span(view + ", sem versões de longe"); Crowd.Set(true, true, true, false);
                var mirror = GameObject.Find("Câmara espelhada")?.GetComponent<Camera>();
                if (mirror && mirror.enabled) { mirror.enabled = false; yield return Span(view + ", sem espelho"); mirror.enabled = true; } else Debug.Log("[Onde] o espelho está desligado");
                float far = pipe.shadowDistance; pipe.shadowDistance = 0; yield return Span(view + ", sem sombras"); pipe.shadowDistance = far;
                pipe.renderScale = 0.3f; yield return Span(view + ", poucos pontos"); pipe.renderScale = 1;
                int msaa = pipe.msaaSampleCount; pipe.msaaSampleCount = 1; yield return Span(view + ", sem MSAA"); pipe.msaaSampleCount = msaa;
                foreach (var k in new[] { "máquinas", "resto" })
                {
                    if (!groups.TryGetValue(k, out var some)) continue;
                    var on = some.Where(r => r && r.enabled).ToList();
                    foreach (var r in on) r.enabled = false;
                    yield return Span(view + ", sem " + k);
                    foreach (var r in on) if (r) r.enabled = true;
                }
                g.simSpeed = speed;
            }
        }
        static readonly string[] counts = { "SetPass Calls Count", "Draw Calls Count", "Batches Count", "Triangles Count" };
        Unity.Profiling.ProfilerRecorder[] recorders;
        readonly Dictionary<Transform, string> byGo = new Dictionary<Transform, string>();

        IEnumerator Span(string what)
        {
            for (int i = 0; i < 6; i++) yield return null;
            var t = new FrameTiming[1];
            var (n, main, render, gpu) = (0, 0.0, 0.0, 0.0);
            float from = Time.realtimeSinceStartup;
            int frames = 0;
            recorders ??= Array.ConvertAll(counts, c => Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, c));
            while (Time.realtimeSinceStartup - from < 1.2f)
            {
                yield return null;
                frames++;
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, t) == 0) continue;
                (n, main, render, gpu) = (n + 1, main + t[0].cpuMainThreadFrameTime, render + t[0].cpuRenderThreadFrameTime, gpu + t[0].gpuFrameTime);
            }
            n = Mathf.Max(1, n);
            Debug.Log($"[Onde] {what}: {(Time.realtimeSinceStartup - from) * 1000 / frames:0.0} ms, processador {main / n:0.0}, desenho {render / n:0.0}, placa {gpu / n:0.0} | " + string.Join(" ", recorders.Select((r, i) => counts[i].Split(' ')[0] + "=" + r.LastValue)));
        }

        /// <summary>-pares pasta: cada tipo de coisa da fábrica, a trabalhar, com o desenho novo e logo a seguir com o de antes.</summary>
        IEnumerator Pairs(Game g, string to)
        {
            Color32[] seen = null;
            IEnumerator Shot(string name)
            {
                for (int i = 0; i < 14; i++) yield return null;
                yield return new WaitForEndOfFrame();
                var t = ScreenCapture.CaptureScreenshotAsTexture();
                seen = t.GetPixels32();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(to, name + ".png"), t.EncodeToPNG());
                Destroy(t);
            }
            foreach (var d in new UnityEngine.InputSystem.InputDevice[] { UnityEngine.InputSystem.Mouse.current, UnityEngine.InputSystem.Keyboard.current }) if (d != null) UnityEngine.InputSystem.InputSystem.DisableDevice(d);
            g.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement.style.display = UnityEngine.UIElements.DisplayStyle.None;
            string Name(Entity e) => e is Machine m ? m.bp.Kind.ToString() : e.GetType().Name;
            foreach (var one in g.grid.entities.Where(e => !(e is Belt || e is Dock || e is Shelf || e is Delivery || e is Bin)).GroupBy(Name).Select(x => x.OrderByDescending(e => e is Machine m && !m.Core.Empty).First()).ToList())
                foreach (float far in new[] { 6f, 22f })
                {
                    var c = one.cells[0];
                    if (FactoryGrid.Level(c) != g.ViewLevel) g.ShowLevel(FactoryGrid.Level(c));
                    Crowd.Set(true, true, true, false);
                    g.rig.LookAt(FactoryGrid.World(c), far, 35, 30);
                    g.simSpeed = 1;
                    yield return new WaitForSecondsRealtime(1.3f);
                    g.simSpeed = 0;
                    yield return Shot($"{Name(one)}-{far}-novo"); var a = seen;
                    Crowd.Set(false, false, false, false);
                    yield return Shot($"{Name(one)}-{far}-antes");
                    Debug.Log($"[Par] {Name(one)} a {far} m: {CrowdCheck.Apart(a, seen)}");
                }
            Application.Quit(0);
        }

        /// <summary>O mapa das mil máquinas como se abre: medidas, imagens, e as páginas que também desenham máquinas.</summary>
        IEnumerator Thousand(string to)
        {
            while (!Game.I || Game.I.hud == null) yield return null;
            foreach (var d in new UnityEngine.InputSystem.InputDevice[] { UnityEngine.InputSystem.Mouse.current, UnityEngine.InputSystem.Keyboard.current }) if (d != null) UnityEngine.InputSystem.InputSystem.DisableDevice(d);
            FrameLimit.Set(false);
            var g = Game.I;
            yield return null;
            var machines = g.grid.entities.OfType<Machine>().ToList();
            Debug.Log($"[Mil] aberto em {Time.realtimeSinceStartup:0.0} s, {machines.Count} máquinas, {machines.Count(m => !m.Core.Empty)} com peça");
            IEnumerator Shot(string name)
            {
                for (int i = 0; i < 6; i++) yield return null;
                yield return new WaitForEndOfFrame();
                var t = ScreenCapture.CaptureScreenshotAsTexture();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(to, name + ".png"), t.EncodeToPNG());
                Destroy(t);
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-passos") >= 0) { yield return Steps(g); Application.Quit(0); yield break; }
            Vector3 P(int x, int z) => FactoryGrid.World(new Vector2Int(x, z));
            foreach (var (name, look) in new (string, Action)[] { ("como abre", () => { }), ("perto", () => g.rig.LookAt(P(40, 40), 12, 20, 35)), ("toda", () => g.rig.LookAt(P(60, 46), 110, 0, 60)), ("rente", () => g.rig.LookAt(P(12, 20), 25, 60, 15)) })
            {
                look();
                yield return new WaitForSecondsRealtime(1.8f);
                float from = Time.realtimeSinceStartup, worst = 0; int n = 0;
                while (Time.realtimeSinceStartup - from < 4) { yield return null; n++; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
                Debug.Log($"[Mil] {name}: pior imagem {worst * 1000:0} ms, {n / (Time.realtimeSinceStartup - from):0} FPS ({(Time.realtimeSinceStartup - from) * 1000 / n:0.0} ms), sombras {Crowd.Share * 100:0}%");
                yield return new WaitForEndOfFrame();
                var gaps = machines.Select(m => m.Core.Arm?.HoseGap() ?? -1).Where(x => x >= 0).ToList();
                if (gaps.Count > 0) Debug.Log($"[Mil] {name}: mangueiras de {gaps.Count} braços, a pior falha {gaps.Max() * 100:0.0} cm, {(gaps.Max() < 0.01f ? "certo" : "ERRO")}");
                yield return Shot("mil-" + name);
            }
            Debug.Log($"[Mil] {machines.Sum(m => m.Made)} trabalhos feitos, {machines.Count(m => m.Core.Skipped != null)} a queixar-se");
            var some = machines.First(m => m.bp.steps.Count > 0 && !m.bp.IsAssembler && !m.bp.IsBooth);
            g.OpenWorkshop(some.bp, some);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("mil-oficina");
            Application.Quit(0);
        }

        IEnumerator Start()
        {
            int mil = Array.IndexOf(Environment.GetCommandLineArgs(), "-ensaio-mil");
            if (mil >= 0) { yield return Thousand(Environment.GetCommandLineArgs()[mil + 1]); yield break; }
            while (!Game.I || !Game.AtMenu) yield return null;
            Debug.Log($"[Cheia] aberta {Time.realtimeSinceStartup:0.0} s depois de arrancar, {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName}");
            FrameLimit.Set(false);
            var g = Game.I;
            g.Continue();
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-esperar");
            if (Crowd.Ready) Crowd.Set(true, true, true, false);
            float wait = at < 0 ? 20 : float.Parse(args[at + 1]), from = Time.realtimeSinceStartup;
            long steps = g.Steps;
            var machines = g.grid.entities.OfType<Machine>().ToList();
            for (float next = 0; Time.realtimeSinceStartup - from < wait;)
            {
                yield return null;
                if (Time.realtimeSinceStartup - from < next) continue;
                next += Mathf.Max(5, wait / 8);
                Debug.Log($"[Cheia] {Time.realtimeSinceStartup - from:0} s, {(g.Steps - steps) / 50f:0} s de jogo: {machines.Sum(m => m.Made)} trabalhos feitos, {machines.Count(m => m.Core.Skipped != null)} a queixar-se, {g.grid.entities.OfType<Belt>().Sum(b => b.on.Count)} peças nos tapetes, {g.grid.entities.OfType<Bin>().Sum(b => b.Gone)} chegaram ao fim, {g.warehouse.docks.Sum(d => d.Sent)} entraram, {g.warehouse.docks.Count(d => !g.warehouse.Reaches(d))} entradas sem caminho");
            }
            foreach (var why in machines.Where(m => m.Core.Skipped != null).GroupBy(m => m.bp.name + ": " + m.Core.Skipped).Take(12)) Debug.Log("[Cheia] " + why.Count() + " × " + why.Key);
            Debug.Log($"[Cheia] {machines.Count} máquinas ({machines.Count(m => m.Clamps)} com grampo, {machines.Count(m => m.Oils)} com óleo, {machines.Count(m => m.Sees)} com câmara, {g.grid.entities.OfType<Gear>().Count()} do fim da linha), {g.grid.entities.OfType<Belt>().Count()} tapetes");
            if (Array.IndexOf(args, "-onde") >= 0) { yield return Where(g, machines); Application.Quit(0); yield break; }
            if (!Application.isBatchMode)
            {
                yield return Measure("como abre");
                Vector3 P(int x, int z) => FactoryGrid.World(new Vector2Int(x, z));
                g.rig.LookAt(P(40, 40), 12, 20, 35); yield return Measure("perto de uma linha");
                g.rig.LookAt(P(60, 45), 40, 20, 45); yield return Measure("a meia distância");
                g.rig.LookAt(P(145, 46), 160, 0, 60); yield return Measure("a fábrica quase toda");
                g.rig.LookAt(P(12, 20), 25, 60, 15); yield return Measure("rente às linhas");
            }
            Application.Quit(0);
        }
    }
}
