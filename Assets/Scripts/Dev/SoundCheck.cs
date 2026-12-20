using System;
using System.Collections;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;

namespace Factory.Dev
{
    /// <summary>
    /// Ensaio dos sons sem ninguém a ouvir: Factory.exe -sons -ensaio-sons. Toca quase em silêncio e mede o que sai:
    /// cada material a trabalhar, o limite de vozes, a distância e o silêncio. Com "-parte Lamina", "-parte Broca" ou
    /// "-parte muitas" corre só essa parte; as três podem correr ao mesmo tempo.
    /// </summary>
    public sealed class SoundCheck : MonoBehaviour
    {
        const float Quiet = 0.02f;
        int wrong;
        readonly float[] left = new float[1024], right = new float[1024];
        string part = "";
        double energy;
        int frames;
        float peak;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ensaio-sons") < 0) return;
            Application.runInBackground = true;
            // Sem "-fps" corre como para quem joga; com "-fps -1" vai sem limite.
            int fps = Array.IndexOf(Environment.GetCommandLineArgs(), "-fps");
            Application.targetFrameRate = fps >= 0 ? int.Parse(Environment.GetCommandLineArgs()[fps + 1]) : FrameLimit.Fps;
            MachineSounds.Trial = Quiet;
            DontDestroyOnLoad(new GameObject("Ensaio dos sons").AddComponent<SoundCheck>().gameObject);
        }

        void Fail(string what)
        {
            wrong++;
            Debug.LogError("[Som] " + what);
        }

        void Zero() => (energy, frames, peak) = (0, 0, 0);

        /// <summary>Mede o que sai agora para as colunas, descontando o volume baixo do ensaio.</summary>
        void Listen()
        {
            AudioListener.GetOutputData(left, 0);
            AudioListener.GetOutputData(right, 1);
            double sum = 0;
            for (int i = 0; i < left.Length; i++)
            {
                sum += left[i] * (double)left[i] + right[i] * (double)right[i];
                peak = Mathf.Max(peak, Mathf.Abs(left[i]), Mathf.Abs(right[i]));
            }
            energy += sum / (2 * left.Length);
            frames++;
        }

        float Level => (float)(10 * Math.Log10(energy / Math.Max(1, frames) + 1e-14));

        IEnumerator Start()
        {
            var clock = Stopwatch.StartNew();
            yield return null;
            var b = Game.I.soundBench;
            if (b == null) { Fail("a zona dos sons não abriu"); Application.Quit(1); yield break; }
            Debug.Log($"[Som] sons prontos em {clock.ElapsedMilliseconds} ms; saída a {AudioSettings.outputSampleRate} Hz; volume {AudioListener.volume:F4}");
            // O que chega ao limitador já vem com o volume geral aplicado? Vê-se com o que sai.
            float scale = AudioListener.volume;
            foreach (var t in MachineVoices.Ready) foreach (SoundStuff m in Enum.GetValues(typeof(SoundStuff))) if (!MachineSounds.Has(t, m)) Fail($"falta o som de {t} em {m}");

            var ui = Game.I.GetComponent<UIDocument>().rootVisualElement;
            var box = ui.Q(className: "mat-panel");
            Debug.Log($"[Som] painel até {box.worldBound.yMax:F0} de {ui.worldBound.height:F0}");
            if (!(box.worldBound.yMax <= ui.worldBound.height)) Fail("o painel não cabe no ecrã");

            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-parte");
            if (at >= 0 && at + 1 < args.Length) part = args[at + 1];

            foreach (var t in MachineVoices.Ready)
            {
                if (part != "" && part != t.ToString()) continue;
                b.Choose(t);
                foreach (SoundStuff m in Enum.GetValues(typeof(SoundStuff)))
                {
                    b.Choose(m);
                    double work = 0, idle = 0;
                    int works = 0, idles = 0;
                    float top = 0, until = Time.time + 8, fastest = 0;
                    // Um ciclo completo: entra, trabalha, e fica ligada um pouco.
                    while (Time.time < until && !(b.Done > 0 && !b.Alone.On))
                    {
                        Zero();
                        Listen();
                        top = Mathf.Max(top, peak);
                        fastest = Mathf.Max(fastest, b.Alone.Turning);
                        if (b.Alone.load > 0.6f) { work += energy; works++; }
                        else if (b.Alone.On && b.Alone.load == 0 && b.Done > 0) { idle += energy; idles++; }
                        yield return null;
                    }
                    float w = (float)(10 * Math.Log10(work / Math.Max(1, works) + 1e-14)), i = (float)(10 * Math.Log10(idle / Math.Max(1, idles) + 1e-14));
                    Debug.Log($"[Som] {t} {m}: a trabalhar {w:F1} dB, só ligada {i:F1} dB, pico {top:F4}, motor até {fastest:F2}");
                    if (w < -75) Fail($"{t} em {m} não se ouve");
                    if (w < i + 3) Fail($"{t} em {m}: o trabalho mal se distingue do motor");
                    if (top >= 1) Fail($"{t} em {m} satura");
                }
            }

            // Depois de parar tem de ficar calada.
            if (part is not "muitas" and not "trocas" and not "puro")
            {
                // Espera que a gravação da paragem acabe, e mede logo, antes de entrar a peça seguinte.
                float from = Time.time;
                while (b.Sounds.Playing > 0 && Time.time < from + 4) yield return null;
                Debug.Log($"[Som] calou-se {Time.time - from:F1} s depois de desligar");
                Zero();
                Listen();
                Debug.Log($"[Som] depois de parar: {Level:F1} dB, {b.Sounds.Playing} a tocar");
                if (b.Sounds.Playing > 0) Fail("a máquina parada continua com voz");
            }

            if (part == "" || part == "muitas") yield return Many(b);
            if (part == "" || part == "trocas") yield return Swaps(b, args);
            if (part == "" || part == "puro") yield return Pure(b);

            // O limitador vê todos os blocos, por isso aqui não escapa nenhum estoiro.
            var guard = b.Sounds.Limiter;
            Debug.Log($"[Som] limitador: pico de {guard.Worst:F4} em todo o ensaio, {guard.Caught} blocos acima do máximo");
            if (guard.Worst <= 0) Fail("o limitador não recebe som");
            if (guard.Worst > SoundLimiter.Top * Mathf.Max(0.0001f, scale)) Fail("a soma passou do máximo e teve de ser baixada");

            Debug.Log(wrong == 0 ? "[Som] ENSAIO BOM " + part : $"[Som] ENSAIO COM {wrong} FALHAS " + part);
            Application.Quit(wrong == 0 ? 0 : 1);
        }

        /// <summary>Guarda tudo o que sai para as colunas.</summary>
        sealed class Recorder : MonoBehaviour
        {
            public readonly float[] got = new float[48000 * 12];
            public volatile int count;
            public volatile bool on;
            void OnAudioFilterRead(float[] data, int channels)
            {
                if (!on) return;
                for (int i = 0; i < data.Length && count < got.Length; i += channels) got[count++] = data[i];
            }
        }

        /// <summary>
        /// Troca os sons por uma nota pura e mede o que sai que não seja essa nota. Se a forma de tocar meter estalidos ou
        /// estática, aparece aqui, sem se confundir com o ruído que os próprios sons têm.
        /// </summary>
        IEnumerator Pure(SoundBench b)
        {
            b.Pace(1);
            b.Choose(ToolType.Lamina);
            var done = new System.Collections.Generic.HashSet<AudioClip>();
            float end = Time.time + 4;
            while (Time.time < end)
            {
                foreach (var a in FindObjectsByType<AudioSource>())
                {
                    if (!a.clip || !done.Add(a.clip)) continue;
                    var s = new float[a.clip.samples];
                    int turns = Mathf.RoundToInt(500f * s.Length / a.clip.frequency);
                    // Arranque e paragem ficam calados: são soltos, e não notas seguidas.
                    if (a.loop) for (int i = 0; i < s.Length; i++) s[i] = 0.3f * Mathf.Sin(2 * Mathf.PI * turns * ((float)i / s.Length));
                    a.clip.SetData(s, 0);
                }
                yield return null;
            }
            var r = Camera.main.gameObject.AddComponent<Recorder>();
            r.on = true;
            while (r.count < r.got.Length) yield return null;
            r.on = false;
            // Tudo acima de 2 kHz tem de ser quase nada: a nota anda à volta dos 500 Hz.
            var w = r.got;
            double all = 0, rest = 0, top = 0;
            foreach (float v in w) all += v * (double)v;
            // Seis filtros simples seguidos, que tiram a nota e deixam os estalidos.
            double k = Math.Exp(-2 * Math.PI * 2000 / AudioSettings.outputSampleRate);
            for (int pass = 0; pass < 6; pass++)
            {
                double low = 0;
                for (int i = 0; i < w.Length; i++) { low = (1 - k) * w[i] + k * low; w[i] = (float)(w[i] - low); }
            }
            int clicks = 0, last = -9999;
            double rms = Math.Sqrt(all / w.Length);
            for (int i = 2000; i < w.Length; i++)
            {
                double v = Math.Abs(w[i]);
                rest += v * v;
                top = Math.Max(top, v);
                if (v > rms * 0.05 && i - last > 500) { clicks++; last = i; }
            }
            double dirt = 10 * Math.Log10(rest / all + 1e-14);
            Debug.Log($"[Som] nota pura: sujidade {dirt:F1} dB abaixo da nota, {clicks} estalidos em {r.count / 48000f:F0} s, o maior com {top / rms * 100:F1}% da nota");
            if (dirt > -45 || clicks > 0) Fail("a forma de tocar suja o som");
        }

        /// <summary>
        /// Muda a câmara de sítio a toda a hora, para as vozes andarem de máquina em máquina, e procura estoiros. Com
        /// "-sem-filtro" ou "-sem-eco" desliga essa parte, para se saber de onde vêm.
        /// </summary>
        IEnumerator Swaps(SoundBench b, string[] args)
        {
            b.Pace(1);
            b.Crowded(2);
            yield return null;
            if (Array.IndexOf(args, "-sem-filtro") >= 0) foreach (var f in FindObjectsByType<AudioLowPassFilter>()) f.enabled = false;
            if (Array.IndexOf(args, "-sem-eco") >= 0) foreach (var z in FindObjectsByType<AudioReverbZone>()) z.enabled = false;
            int moves = 0, bursts = 0, frames0 = 0;
            float end = Time.time + 32, next = 0, worst = 0, seen = 0;
            var one = new float[1024];
            while (Time.time < end)
            {
                if (Time.time > next) { b.Place(moves++ % 3); next = Time.time + 0.45f; }
                Zero();
                Listen();
                frames0++;
                float p = peak / AudioListener.volume;
                worst = Mathf.Max(worst, p);
                if (p > 1 && Time.time > seen)
                {
                    bursts++;
                    seen = Time.time + 0.3f;
                    string who = "";
                    foreach (var a in FindObjectsByType<AudioSource>())
                    {
                        if (!a.isPlaying) continue;
                        a.GetOutputData(one, 0);
                        float m = 0;
                        foreach (float v in one) m = Mathf.Max(m, Mathf.Abs(v));
                        if (m > 0.3f) who += $" {a.clip.name}:{m:F2}(vol {a.volume:F2} tom {a.pitch:F2} a {a.time:F2}s, {Vector3.Distance(a.transform.position, Camera.main.transform.position):F0} m, {a.GetComponent<AudioLowPassFilter>().cutoffFrequency:F0} Hz)";
                    }
                    Debug.Log($"[Som] estoiro {p:F2} aos {32 - end + Time.time:F1} s, vista {(moves - 1) % 3} há {0.45f - next + Time.time:F2} s:{who}");
                }
                yield return null;
            }
            Debug.Log($"[Som] {frames0 / 32f:F0} imagens por segundo");
            Debug.Log($"[Som] {moves} trocas de vista, pico {worst:F2} do máximo, {bursts} estoiros");
            if (bursts > 0) Fail("há estoiros ao trocar de máquina");
        }

        /// <summary>Uma, dez e quarenta máquinas, a três distâncias; quanto custam; e o silêncio.</summary>
        IEnumerator Many(SoundBench b)
        {
            float end;
            b.Pace(1);
            float one = 0;
            for (int c = 0; c < SoundBench.Crowds.Length; c++)
            {
                b.Crowded(c);
                for (int p = 0; p < 3; p++)
                {
                    b.Place(p);
                    end = Time.time + (p == 0 ? 3.2f : 1);
                    while (Time.time < end) yield return null;
                    Zero();
                    int most = 0, sources = 0;
                    end = Time.time + 2.2f;
                    while (Time.time < end)
                    {
                        Listen();
                        most = Mathf.Max(most, b.Sounds.Playing);
                        int playing = 0;
                        foreach (var a in FindObjectsByType<AudioSource>()) if (a.isPlaying) playing++;
                        sources = Mathf.Max(sources, playing);
                        yield return null;
                    }
                    if (c == 0 && p == 0) one = Level;
                    Debug.Log($"[Som] {b.Machines} máquinas, distância {p}: {Level:F1} dB, pico {peak:F4}, {most} máquinas e {sources} colunas a tocar, baixadas para {b.Sounds.Hush:F2}");
                    if (most > MachineSounds.MaxVoices) Fail("passou o limite de vozes");
                    if (peak >= 1) Fail("a fábrica satura");
                    if (Level > one + 9) Fail("muitas máquinas fazem barulho a mais");
                    if (p == 2 && c == 0 && Level > one - 10) Fail("ao longe ouve-se quase como ao perto");
                }
            }

            // Custo de fazer as contas a 40 máquinas.
            var work40 = Stopwatch.StartNew();
            for (int i = 0; i < 200; i++) b.Sounds.Tick(0.0001f);
            Debug.Log($"[Som] 40 máquinas custam {work40.Elapsed.TotalMilliseconds / 200:F3} ms por imagem");

            // O botão de silêncio a sério; no fim fica como o jogador o tinha.
            bool was = MachineSounds.Muted;
            MachineSounds.Muted = true;
            // O eco ainda demora um pouco a acabar.
            for (int i = 1; i <= 5; i++)
            {
                end = Time.time + 0.6f;
                while (Time.time < end) yield return null;
                Zero();
                Listen();
                Debug.Log($"[Som] em silêncio há {i * 0.6f:F1} s: {Level:F1} dB");
            }
            MachineSounds.Muted = was;
            if (Level > -120) Fail("o silêncio não cala tudo");
        }
    }
}
