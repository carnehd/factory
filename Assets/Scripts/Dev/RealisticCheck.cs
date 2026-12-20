using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Factory
{
    /// <summary>
    /// Ensaio dos modelos realistas no jogo: Factory.exe -realistas PASTA. Enche estantes com cargas inteiras e a meio,
    /// troca as paredes, mede o tempo de cada imagem e fotografa a fábrica.
    /// </summary>
    public sealed class RealisticCheck : MonoBehaviour
    {
        static string folder;
        Vector3 eye, target;
        bool aim;
        int wrong;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-realistas");
            if (i < 0 || i + 1 >= args.Length) return;
            folder = args[i + 1];
            Directory.CreateDirectory(folder);
            Game.saveFolder = folder;
            Game.start = new Vector2Int(24, 16);
            Application.runInBackground = true;
            DontDestroyOnLoad(new GameObject("Ensaio dos modelos realistas").AddComponent<RealisticCheck>().gameObject);
        }

        void Check(bool ok, string what) { if (!ok) wrong++; Debug.Log($"[Realistas] {(ok ? "certo" : "ERRADO")}: {what}"); }

        void LateUpdate()
        {
            if (aim) Camera.main.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
        }

        IEnumerator Look(string name, Vector3 from, Vector3 to)
        {
            (aim, eye, target) = (true, from, to);
            for (int i = 0; i < 6; i++) yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            for (int i = 0; i < 4; i++) yield return null;
        }

        IEnumerator Speed(string what)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            for (int i = 0; i < 30; i++) yield return null;
            var clock = Stopwatch.StartNew();
            const int n = 200;
            for (int i = 0; i < n; i++) yield return null;
            Debug.Log($"[Realistas] {what}: {clock.Elapsed.TotalMilliseconds / n:0.00} ms por imagem");
        }

        IEnumerator Start()
        {
            while (Game.I == null || Game.I.hud == null) yield return null;
            yield return null;
            var g = Game.I;
            var trucks = new[] { g.warehouse.receiver, g.warehouse.feeder };
            g.hud.ShowHelp(false);
            g.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement.style.visibility = UnityEngine.UIElements.Visibility.Hidden;

            // Cargas inteiras e a meio: têm de ter as peças certas e caber na estante.
            var kinds = new[] { RawKind.Sand }.Concat(from m in new[] { Substance.Madeira, Substance.Ferro, Substance.Alumínio } from f in Warehouse.Forms select new RawKind(f, m)).ToList();
            var clock = Stopwatch.StartNew();
            foreach (var k in kinds)
                for (int n = 1; n <= Warehouse.LoadSize; n++)
                {
                    var l = new RawLoad(k, n, null);
                    if (l.Placed != n || l.Length > 1.5f || l.Width > 1.45f || l.Height > 1.5f) Check(false, $"{n} de {RawLoad.Name(k)}: {l.Placed} peças, {l.Length:0.00} x {l.Width:0.00} x {l.Height:0.00}");
                    l.Destroy();
                }
            Check(wrong == 0, $"as cargas de {kinds.Count} materiais, de 1 a {Warehouse.LoadSize} peças, têm as peças certas e cabem na estante");
            Debug.Log($"[Realistas] moldes das cargas: {clock.ElapsedMilliseconds} ms");

            // Estantes com cargas inteiras e a meio.
            int at = 0;
            foreach (var x in new[] { -12, -8, -4 }) foreach (var z in new[] { FactoryGrid.StoreNorth - 1, FactoryGrid.StoreNorth - 6 })
            {
                var k = kinds[at++ * 3 % kinds.Count];
                var cell = new Vector2Int(x, z);
                if (g.warehouse.Refuse(cell, 2) != null) { Debug.Log($"[Realistas] sem lugar em {cell}: {g.warehouse.Refuse(cell, 2)}"); continue; }
                g.PlaceShelf(k, cell, 2)?.Fill(new[] { 6, 5, at < 3 ? 0 : 3, at < 3 ? 0 : at });
            }
            g.warehouse.Order(kinds[3], 6);
            g.warehouse.Wanted = kinds[3];
            yield return new WaitForSeconds(1);
            var b = FactoryGrid.IndoorBounds;
            Vector3 mid = new Vector3(b.center.x, 0, b.center.y);
            yield return Look("1-geral", mid + new Vector3(2, 24, -24), mid);
            yield return Speed("vista geral");
            // De onde vem o tempo: esconde-se uma coisa de cada vez.
            foreach (string part in new[] { "Edifício", "Estante", "Empilhadora", "Entrada" })
            {
                var hidden = g.world.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.transform.GetComponentsInParent<Transform>().Any(p => p.name.StartsWith(part))).ToList();
                long triangles = hidden.Where(r => r.GetComponent<MeshFilter>()).Sum(r => { var m = r.GetComponent<MeshFilter>().sharedMesh; long n = 0; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3; return n; });
                foreach (var r in hidden) r.enabled = false;
                yield return Speed($"sem {part} ({hidden.Count} peças, {triangles} triângulos)");
                foreach (var r in hidden) r.enabled = true;
            }
            g.SetWalls(6);
            yield return Speed("com a parede simples");
            g.SetWalls(0);
            g.Reflections = false;
            yield return Speed("sem reflexos no chão");
            g.Reflections = true;
            var sun = RenderSettings.sun;
            sun.shadows = LightShadows.None;
            yield return Speed("sem sombras");
            sun.shadows = LightShadows.Soft;
            yield return Look("2-armazem", new Vector3(-7, 7, 0), new Vector3(-8, 0.8f, 9));
            yield return Speed("armazém");
            foreach (var f in new[] { 0, 1 })
            {
                Vector3 p = trucks[f].Position;
                yield return Look("3-empilhadora" + f, p + new Vector3(2.6f, 2.2f, -2.6f), p + Vector3.up * 0.8f);
            }
            // Cada empilhadora com carga: no caminho, a pousar e depois de pousar.
            foreach (var t in new[] { trucks[1], trucks[0] })
            {
                g.simSpeed = 4;
                float until = Time.time + 30;
                while (t.Load == null && Time.time < until) yield return null;
                Check(t.Load != null, "a empilhadora pega numa carga");
                for (int i = 0; i < 5; i++)
                {
                    g.simSpeed = 0;
                    Vector3 p = t.Position;
                    yield return Look($"4-{(t == trucks[0] ? "recebe" : "abastece")}{i}", p + new Vector3(-2.6f, 2.2f, 3), p + Vector3.up * 0.8f);
                    yield return Look($"4-{(t == trucks[0] ? "recebe" : "abastece")}{i}b", p + new Vector3(2.6f, 1.6f, -3), p + Vector3.up * 0.8f);
                    g.simSpeed = 1;
                    yield return new WaitForSeconds(1.4f);
                }
            }
            g.simSpeed = 1;
            for (int i = 0; i < Hangar.Kinds.Length; i++)
            {
                g.SetWalls(i);
                yield return new WaitForSeconds(0.4f);
                Check(Hangar.Kind == i, "parede " + Hangar.Kinds[i]);
                yield return Look("5-parede-" + i, mid + new Vector3(4, 9, -13), mid + new Vector3(-2, 1, 4));
            }
            g.SetWalls(0);
            typeof(Game).GetProperty("Money").SetValue(g, 100000);
            Check(g.BuySpace(0, new RectInt(FactoryGrid.Bounds(0).xMax, 0, 3, 5)), "a fábrica cresce com as paredes novas");
            yield return new WaitForSeconds(0.5f);
            yield return Look("6-crescida", mid + new Vector3(8, 20, -22), mid + new Vector3(4, 0, 0));
            yield return Look("7-entrada", new Vector3(3.2f, 3.2f, g.dock.Edge.z - 3.4f), g.dock.Edge + new Vector3(0.6f, 0.6f, 0));
            Debug.Log($"[Realistas] {(wrong == 0 ? "passou" : "FALHOU")}");
            Application.Quit(wrong == 0 ? 0 : 1);
        }
    }
}
