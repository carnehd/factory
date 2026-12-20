using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>
    /// Os chãos dentro do jogo, com uma fábrica cheia: Factory.exe -ensaio-chao-jogo [pasta]. Mede o que custam os
    /// reflexos e, com uma pasta, guarda lá imagens para rever o aspeto.
    /// </summary>
    public sealed class FloorsGameCheck : MonoBehaviour
    {
        static string folder;
        static Game G => Game.I;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-ensaio-chao-jogo");
            if (i < 0) return;
            if (i + 1 < args.Length && !args[i + 1].StartsWith("-")) Directory.CreateDirectory(folder = args[i + 1]);
            Game.saveFolder = Path.Combine(Application.temporaryCachePath, "ensaio-chao-jogo");
            Game.start = Game.testStart;
            Directory.CreateDirectory(Game.saveFolder);
            Application.runInBackground = true;
            DontDestroyOnLoad(new GameObject("Ensaio dos chãos no jogo").AddComponent<FloorsGameCheck>().gameObject);
        }

        static Vector2Int C(int x, int z, int level = 0) => FactoryGrid.On(level, new Vector2Int(x, z));

        static void Belts(Vector2Int a, int to)
        {
            var l = new System.Collections.Generic.List<Vector2Int>();
            for (int x = a.x; x <= to; x++) l.Add(new Vector2Int(x, a.y));
            G.PlaceBelts(l, true);
        }

        /// <summary>Uma linha com uma máquina de seis em seis células.</summary>
        static int Row(int z, int level, int from, int to)
        {
            int n = 0;
            for (int x = from; x + 6 <= to; x += 6)
            {
                Belts(C(x, z, level), x + 4);
                var bp = new MachineBlueprint { color = (x / 6 + z) % 5, steps = { new ToolStep { type = (ToolType)((x / 6) % 3) } } };
                if (G.PlaceMachine(bp, C(x + 5, z, level), 1) != null) n++;
            }
            return n;
        }

        static void Earn(int money) { while (G.Money < money) G.Deliver(G.orders.Current.target); }

        static void Cover(int level, int finish)
        {
            Earn(60000);
            G.LayFloor(level, FloorPlan.Area(level), finish);
        }

        IEnumerator Shot(string name, Vector3 point, float dist, Vector2 orbit)
        {
            if (folder == null) yield break;
            G.rig.LookAt(point, dist);
            G.rig.Orbit(orbit);
            yield return new WaitForSecondsRealtime(0.8f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            yield return new WaitForSecondsRealtime(0.4f);
            G.rig.Orbit(-orbit);
        }

        IEnumerator Measure(string what)
        {
            FrameLimit.Set(false);
            var spent = new float[2];
            for (int turn = 0; turn < 8; turn++)
            {
                int k = turn % 2;
                G.Reflections = k == 1;
                for (int i = 0; i < 12; i++) yield return null;
                float from = Time.realtimeSinceStartup;
                for (int i = 0; i < 60; i++) yield return null;
                spent[k] += (Time.realtimeSinceStartup - from) / 60 * 1000 / 4;
            }
            G.Reflections = true;
            Debug.Log($"[Chão no jogo] {what}: {spent[0]:0.0} ms por imagem, {spent[1]:0.0} com reflexos ({spent[1] - spent[0]:+0.0;-0.0})");
        }

        IEnumerator Start()
        {
            yield return null;
            yield return null;
            Earn(60000);
            G.BuildExample();
            G.hud.ShowHelp(false);
            yield return new WaitForSecondsRealtime(3);
            var floor = new Vector3(8, 0, 6);
            yield return Shot("0-betao-gasto", floor, 26, new Vector2(0, 120));
            for (int f = 1; f < FloorFinish.All.Length; f++)
            {
                Cover(0, f);
                yield return Shot($"{f}-geral", floor, 50, Vector2.zero);
                yield return Shot($"{f}-perto", floor, 16, new Vector2(0, 130));
            }
            // Zonas com formas difíceis.
            Cover(0, 0);
            G.LayFloor(0, new RectInt(2, 1, 12, 3), 3);
            G.LayFloor(0, new RectInt(2, 1, 3, 9), 3);
            G.LayFloor(0, new RectInt(16, 2, 6, 4), 2);
            G.LayFloor(0, new RectInt(-10, -3, 8, 12), 1);
            G.LayFloor(0, new RectInt(16, 8, 6, 4), 4);
            G.build.SetMode(BuildMode.Floor);
            yield return Shot("zonas", new Vector3(6, 0, 4), 34, new Vector2(0, -40));
            G.build.SetMode(BuildMode.Select);
            yield return Measure("linha de exemplo");

            // Fábrica cheia, em três níveis.
            G.ResizeWarehouse(48, 32);
            G.SetLevels(3);
            int machines = 0;
            for (int l = 0; l < 3; l++)
                for (int z = 1; z < 31; z += 3)
                    if (l > 0 || z < 4 || z > 9) { Earn(60000); machines += Row(z, l, 0, 44); }
            G.PlaceLift(LiftKind.Garfos, false, C(46, 14), 0);
            for (int l = 0; l < 3; l++) Cover(l, l == 2 ? 5 : l == 1 ? 1 : 2);
            yield return new WaitForSecondsRealtime(1);
            Debug.Log($"[Chão no jogo] fábrica cheia: {machines} máquinas, {G.grid.entities.Count} coisas, {Screen.width}x{Screen.height}");
            for (int l = 0; l < 3; l++)
            {
                G.ShowLevel(l);
                G.rig.FitFactory();
                yield return Shot($"cheia-nivel{l + 1}", new Vector3(20, l * Lift.LevelHeight, 12), 34, new Vector2(0, 100));
                G.rig.FitFactory();
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Measure($"fábrica cheia, nível {l + 1}, vista inteira");
            }
            G.rig.LookAt(new Vector3(20, 2 * Lift.LevelHeight, 12), 18);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Measure("fábrica cheia, nível 3, de perto");
            Application.Quit(0);
        }
    }
}
