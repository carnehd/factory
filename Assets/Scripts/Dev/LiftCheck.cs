using System;
using System.Collections;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>
    /// Ensaio dos elevadores sem ninguém a ver: Factory.exe -elevador -ensaio-elevador.
    /// Faz andar o tempo depressa com todos os tipos, vários números de níveis e os dois sentidos, escreve no
    /// registo quantas peças chegaram a cada nível, o ritmo e os erros, e fecha.
    /// Com -so Garfos (ou outro tipo) ensaia só esse, para se poderem correr vários ao mesmo tempo.
    /// </summary>
    public sealed class LiftCheck : MonoBehaviour
    {
        const float Step = 0.02f, Minutes = 2;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ensaio-elevador") < 0) return;
            Application.runInBackground = true;
            DontDestroyOnLoad(new GameObject("Ensaio do elevador").AddComponent<LiftCheck>().gameObject);
        }

        int total, bad;

        IEnumerator Start()
        {
            yield return null;
            yield return null;
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-so");
            foreach (LiftKind kind in Enum.GetValues(typeof(LiftKind)))
            {
                if (at >= 0 && args[at + 1] != kind.ToString()) continue;
                foreach (bool down in Lift.OneWay(kind) ? new[] { false, true } : new[] { false })
                    foreach (int n in new[] { 2, 3, 4, 5 })
                        yield return Run(kind, down, n, false);
                if (!Lift.OneWay(kind)) yield return Run(kind, false, 5, true);
            }
            Debug.Log($"[Elevador] Ensaio: {(bad == 0 && total > 0 ? "passou" : "FALHOU")}, {total} peças, {bad} problemas");
            Application.Quit();
        }

        IEnumerator Run(LiftKind kind, bool down, int levels, bool changed)
        {
            var b = Game.I.liftBench;
            b.SetKind(kind, down);
            b.SetLevels(levels);
            // O edifício novo só se faz no quadro a seguir.
            for (int i = 0; i < 4; i++) yield return null;
            if (changed)
            {
                // Tudo desce para o nível 1, menos o que entra nele, e o nível 2 fica fechado.
                for (int l = 1; l < levels; l++) b.SetRoute(l, 0);
                b.SetRoute(0, levels - 1);
                b.SetRoute(1, 1);
            }
            int wrong = b.Wrong, steps = Mathf.RoundToInt(Minutes * 60 / Step);
            for (int i = 0; i < steps; i++)
            {
                b.Tick(Step);
                if (i % 5 == 0) b.Overlaps();
                if (i % 1500 == 0) yield return null;
            }
            int errors = b.Wrong - wrong, missing = b.Missing();
            Debug.Log($"[Elevador] {kind}{(Lift.OneWay(kind) ? down ? " a descer" : " a subir" : "")}, {levels} níveis{(changed ? ", outros destinos" : "")}: " +
                $"{b.Delivered} entregues em {Minutes} min ({string.Join(", ", b.Arrived)} por nível), ritmo {b.Rate:0}/min, parado {b.Stopped:0.0} s, {errors} erros, {missing} destinos sem peças");
            total += b.Delivered;
            bad += errors + missing;
            if (b.Overlaps(0.2f) == 0) { bad++; Debug.LogError("[Elevador] O detetor de choques não apanha nada."); }
            if (levels == 5 && !changed) yield return Jam(kind, down);
        }

        /// <summary>Entope a saída do nível 3 durante 40 s, sem choques, e vê se depois tudo volta a andar.</summary>
        IEnumerator Jam(LiftKind kind, bool down)
        {
            var b = Game.I.liftBench;
            int wrong = b.Wrong, before = b.Arrived[2];
            float stopped = b.Stopped;
            b.Jammed = 2;
            for (int i = 0; i < 2000; i++) { b.Tick(Step); if (i % 5 == 0) b.Overlaps(); }
            yield return null;
            int during = b.Arrived[2] - before;
            stopped = b.Stopped - stopped;
            b.Jammed = -1;
            int resumed = b.Arrived[2], others = b.Delivered;
            for (int i = 0; i < 3000; i++) { b.Tick(Step); if (i % 5 == 0) b.Overlaps(); }
            resumed = b.Arrived[2] - resumed;
            others = b.Delivered - others;
            bool ok = b.Wrong == wrong && during <= 1 && resumed > 0 && others > resumed;
            if (!ok) bad++;
            Debug.Log($"[Elevador] {kind}{(down ? " a descer" : "")}, saída 3 entupida 40 s: {during} saíram por lá, parado {stopped:0} s; depois saíram {resumed} em 60 s e {others - resumed} nos outros, {b.Wrong - wrong} erros: {(ok ? "bem" : "MAL")}");
        }
    }
}
