using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>
    /// Tira fotografias a cada variante de tapete e fecha o jogo: Factory.exe -fotos-tapetes pasta.
    /// Serve para rever o aspeto dos tapetes sem jogar.
    /// </summary>
    public sealed class ShowroomShots : MonoBehaviour
    {
        static string folder;
        int shots;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-fotos-tapetes");
            if (i < 0 || i + 1 >= args.Length) return;
            folder = args[i + 1];
            Directory.CreateDirectory(folder);
            // Longe das máquinas guardadas do jogador.
            Game.saveFolder = folder;
            Game.start = Game.testStart;
            Application.runInBackground = true;
            DontDestroyOnLoad(new GameObject("Fotografias dos tapetes").AddComponent<ShowroomShots>().gameObject);
        }

        IEnumerator Shot(string name)
        {
            // Dois quadros para a câmara e as sombras assentarem.
            yield return null;
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{++shots:00}_{name}.png"));
            yield return null;
            yield return null;
        }

        IEnumerator Start()
        {
            yield return new WaitForSeconds(0.5f);
            var g = Game.I;
            if (!g.showroom.IsOpen) g.OpenShowroom();
            yield return new WaitForSeconds(0.8f);
            yield return Shot("todos");
            for (int i = 0; i < Conveyor.Names.Length; i++)
            {
                g.showroom.Focus(i);
                Vector3 middle = (g.showroom.CellAt(i, 2) + g.showroom.CellAt(i, 7)) * 0.5f;
                g.rig.ShowFrom(middle + new Vector3(-0.8f, 0.35f, 0), 9, -24, 36);
                yield return Shot($"{i}_circuito");
                // A direito, de perto e de lado.
                g.rig.ShowFrom(g.showroom.CellAt(i, 2) + Vector3.up * 0.35f, 3.4f, -38, 26);
                yield return Shot($"{i}_direito");
                // Curva, mais de cima.
                g.rig.ShowFrom(g.showroom.CellAt(i, 4) + Vector3.up * 0.35f, 3.6f, 35, 44);
                yield return Shot($"{i}_curva");
                // Rente ao chão, para ver por baixo.
                g.rig.ShowFrom(g.showroom.CellAt(i, 1) + Vector3.up * 0.3f, 2.8f, -65, 8);
                yield return Shot($"{i}_baixo");
            }
            File.WriteAllText(Path.Combine(folder, "feito.txt"), shots + " imagens");
            Application.Quit(0);
        }
    }
}
