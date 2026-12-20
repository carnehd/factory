using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O som de uma máquina: diz-se o que ela está a fazer e o MachineSounds trata do resto. Só são contas; as colunas
    /// são emprestadas às máquinas que se ouvem melhor.
    /// </summary>
    public sealed class MachineSound
    {
        public readonly Transform at;
        public ToolType tool;
        public SoundStuff stuff;
        /// <summary>Há uma peça na máquina, ou a entrar.</summary>
        public bool busy;
        /// <summary>Força com que a ferramenta está a trabalhar a peça, de 0 a 1 (ver Load).</summary>
        public float load;

        /// <summary>Segundos sem peças até o motor se desligar. Com peças seguidas fica sempre ligado, como numa fábrica.</summary>
        const float Patience = 0.9f;

        /// <summary>Motor ligado, e a velocidade dele, de 0 a 1.</summary>
        public bool On { get; private set; }
        public float Turning { get; private set; }
        /// <summary>Há quanto tempo ligou ou desligou.</summary>
        internal float since = 99;
        float waiting;
        /// <summary>Duas máquinas iguais nunca soam exatamente à mesma nota.</summary>
        internal readonly float tune;
        internal MachineSounds.Voice voice;
        internal float score;

        internal MachineSound(Transform at, ToolType tool, SoundStuff stuff)
        {
            (this.at, this.tool, this.stuff) = (at, tool, stuff);
            tune = Random.Range(0.97f, 1.03f);
        }

        internal void Tick(float dt)
        {
            since += dt;
            waiting = busy ? 0 : waiting + dt;
            bool on = busy || On && waiting < Patience;
            if (on != On) { On = on; since = 0; }
            // Arranca depressa, para chegar à velocidade antes de tocar na peça, e pára devagar.
            float slow = tool == ToolType.Lamina ? On ? 0.16f : 0.4f : On ? 0.1f : 0.22f;
            Turning = Mathf.Lerp(Turning, On ? 1 : 0, 1 - Mathf.Exp(-dt / slow));
            if (!On && Turning < 0.01f) Turning = 0;
        }

        /// <summary>Quanto a ferramenta está a cortar no instante u (0 a 1) do passo. Segue o movimento de ToolVisual.</summary>
        public static float Load(ToolType tool, float u)
        {
            float Pace(float a, float b) { float x = Mathf.InverseLerp(a, b, u); return x <= 0 || x >= 1 ? 0 : 4 * x * (1 - x); }
            if (tool == ToolType.Lamina)
            {
                // A lâmina anda de 0,16 a 0,8 e está dentro da peça em quase todo esse caminho.
                float edge = Mathf.Clamp01(Mathf.InverseLerp(0.255f, 0.275f, u)) * (1 - Mathf.Clamp01(Mathf.InverseLerp(0.685f, 0.705f, u)));
                return edge * (0.6f + 0.4f * Pace(0.16f, 0.8f));
            }
            if (tool == ToolType.Broca)
            {
                // Desce a cortar até meio do passo, e sai só a roçar.
                float down = Mathf.Clamp01(Mathf.InverseLerp(0.185f, 0.205f, u)) * (1 - Mathf.Clamp01(Mathf.InverseLerp(0.49f, 0.53f, u)));
                return down * (0.65f + 0.35f * Pace(0.16f, 0.5f)) + 0.16f * Pace(0.55f, 0.78f);
            }
            return 0;
        }
    }

    /// <summary>
    /// Todos os sons das máquinas: carrega-os, põe-nos no sítio certo, baixa-os com a distância e com a multidão, e trata do
    /// volume geral. Com muitas máquinas só tocam as que se ouvem melhor.
    /// </summary>
    public sealed class MachineSounds
    {
        /// <summary>Máquinas a ouvir-se ao mesmo tempo. Cada uma usa 3 das 32 vozes do Unity.</summary>
        public const int MaxVoices = 10;
        /// <summary>Até esta distância da câmara o som está no máximo; a partir da outra não se ouve.</summary>
        public const float Near = 5, Far = 95;
        /// <summary>Barulho total a partir do qual baixam todas, para dez máquinas não serem dez vezes mais barulho.</summary>
        const float Crowd = 1.35f;

        // ---------- Volume ----------

        const string VolumeKey = "som.volume", MuteKey = "som.silencio";
        static float volume = -1;
        static bool muted;

        static void Read()
        {
            if (volume >= 0) return;
            volume = PlayerPrefs.GetFloat(VolumeKey, 0.85f);
            muted = PlayerPrefs.GetInt(MuteKey, 0) == 1;
        }

        /// <summary>Volume geral, de 0 a 1. Fica guardado.</summary>
        public static float Volume
        {
            get { Read(); return volume; }
            set { Read(); volume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(VolumeKey, volume); Apply(); }
        }

        public static bool Muted
        {
            get { Read(); return muted; }
            set { Read(); muted = value; PlayerPrefs.SetInt(MuteKey, value ? 1 : 0); Apply(); }
        }

        /// <summary>Os ensaios tocam quase sem se ouvir, e não mexem no volume guardado.</summary>
        public static float Trial = 1;

        // Ao quadrado, para o meio da barra soar a metade.
        public static void Apply() => AudioListener.volume = (Muted ? 0 : Volume * Volume) * Trial;

        // ---------- Sons ----------

        sealed class Set { public AudioClip motor, start, stop; public readonly Dictionary<SoundStuff, AudioClip> cut = new Dictionary<SoundStuff, AudioClip>(); }
        static readonly Dictionary<ToolType, Set> sets = new Dictionary<ToolType, Set>();

        public static bool Has(ToolType tool, SoundStuff m) => sets.TryGetValue(tool, out var s) && s.motor && s.start && s.stop && s.cut.TryGetValue(m, out var c) && c;

        /// <summary>Carrega os sons de uma máquina num material. Só custa da primeira vez.</summary>
        public static void Prepare(ToolType tool, SoundStuff m)
        {
            if (System.Array.IndexOf(MachineVoices.Ready, tool) < 0) return;
            if (!sets.TryGetValue(tool, out var s))
                sets[tool] = s = new Set { motor = MachineVoices.Motor(tool), start = MachineVoices.Start(tool), stop = MachineVoices.Stop(tool) };
            if (!s.cut.ContainsKey(m)) s.cut[m] = MachineVoices.Cut(tool, m);
        }

        // ---------- Vozes ----------

        /// <summary>Três colunas que andam juntas: motor, trabalho e um som solto de arranque ou paragem.</summary>
        internal sealed class Voice
        {
            public readonly Transform t;
            readonly AudioSource motor, cut, shot;
            readonly AudioLowPassFilter[] air = new AudioLowPassFilter[3];
            public MachineSound owner;
            /// <summary>A sair: baixa até ao silêncio e só depois muda de máquina.</summary>
            public bool leaving;
            float fade, work;
            bool wasOn;

            public Voice(Transform parent, AnimationCurve falloff)
            {
                t = new GameObject("Voz").transform;
                t.SetParent(parent, false);
                motor = Speaker("Motor", falloff, 0, true);
                cut = Speaker("Trabalho", falloff, 1, true);
                shot = Speaker("Arranque e paragem", falloff, 2, false);
            }

            AudioSource Speaker(string name, AnimationCurve falloff, int i, bool loop)
            {
                // Cada coluna no seu objeto, para o filtro do ar ser só dela.
                var go = new GameObject(name);
                go.transform.SetParent(t, false);
                var a = go.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.loop = loop;
                a.spatialBlend = 1;
                a.spread = 35;
                a.dopplerLevel = 0;
                a.maxDistance = Far;
                a.rolloffMode = AudioRolloffMode.Custom;
                a.SetCustomCurve(AudioSourceCurveType.CustomRolloff, falloff);
                a.volume = 0;
                air[i] = go.AddComponent<AudioLowPassFilter>();
                return a;
            }

            public void Give(MachineSound s)
            {
                (owner, s.voice, leaving, fade, work) = (s, this, false, 0, 0);
                // Uma máquina que já estava a trabalhar entra a meio, sem tocar o arranque outra vez.
                wasOn = s.On && s.since > 0.15f;
                t.position = s.at.position + Vector3.up * 0.6f;
            }

            public void Free()
            {
                motor.Stop();
                cut.Stop();
                shot.Stop();
                if (owner != null) owner.voice = null;
                owner = null;
            }

            static void Keep(AudioSource a, AudioClip clip)
            {
                if (a.clip != clip) { a.Stop(); a.clip = clip; }
                if (a.isPlaying || !clip) return;
                // Cada vez começa noutro sítio, para não se reconhecer a repetição.
                a.timeSamples = Random.Range(0, clip.samples);
                a.Play();
            }

            public void Tick(float real, float master, float far, bool still)
            {
                var s = owner;
                if (!sets.TryGetValue(s.tool, out var set)) return;
                t.position = s.at.position + Vector3.up * 0.6f;
                fade = Mathf.MoveTowards(fade, leaving || still ? 0 : 1, real / 0.07f);
                float cutoff = Mathf.Lerp(19000, 3200, Mathf.Sqrt(Mathf.InverseLerp(Near, Far, far)));
                foreach (var f in air) f.cutoffFrequency = cutoff;

                float speed = MachineVoices.Speed(s.tool, s.stuff), turn = s.Turning;
                if (turn > 0.02f && set.motor)
                {
                    Keep(motor, set.motor);
                    // Com a ferramenta a cortar o motor baixa um pouco de rotação.
                    motor.pitch = Mathf.Max(0.05f, turn * speed * s.tune * (1 - 0.045f * work));
                    // A gravação do corte já traz o motor: enquanto corta, este quase se cala. Ao parar dá lugar à gravação da paragem.
                    motor.volume = Mathf.Pow(turn, s.On ? 1.6f : 4) * (1 - 0.75f * work) * fade * master;
                }
                else if (motor.isPlaying) motor.Stop();

                work = Mathf.Lerp(work, s.load, 1 - Mathf.Exp(-real / 0.016f));
                set.cut.TryGetValue(s.stuff, out var clip);
                if (work > 0.004f && clip)
                {
                    Keep(cut, clip);
                    cut.pitch = s.tune * (1.02f - 0.04f * work);
                    cut.volume = Mathf.Pow(work, 0.8f) * fade * master;
                }
                else if (cut.isPlaying) cut.Stop();

                if (s.On != wasOn)
                {
                    wasOn = s.On;
                    shot.clip = s.On ? set.start : set.stop;
                    shot.pitch = s.tune;
                    if (shot.clip) shot.Play();
                }
                shot.volume = fade * master;
            }

            /// <summary>Já não há nada para ouvir.</summary>
            public bool Silent => leaving ? fade <= 0 : owner.Turning <= 0 && !shot.isPlaying;
        }

        readonly List<MachineSound> all = new List<MachineSound>();
        readonly Voice[] voices = new Voice[MaxVoices];
        readonly Transform listener;
        readonly GameObject root;
        float hush = 1;

        /// <summary>Máquinas que se estão a ouvir agora, e quanto a multidão as baixa (1 = nada).</summary>
        public int Playing { get; private set; }
        public float Hush => hush;
        public SoundLimiter Limiter { get; }
        public int Count => all.Count;

        public MachineSounds(Transform listener)
        {
            this.listener = listener;
            root = new GameObject("Sons das máquinas");
            var falloff = new AnimationCurve();
            for (int i = 0; i <= 40; i++)
            {
                // Mais pontos perto da câmara, onde a curva é mais apertada.
                float x = Mathf.Pow(i / 40f, 2);
                falloff.AddKey(new Keyframe(x, Reach(x * Far)));
            }
            for (int i = 0; i < falloff.length; i++) falloff.SmoothTangents(i, 0);
            for (int i = 0; i < MaxVoices; i++) voices[i] = new Voice(root.transform, falloff);
            Limiter = listener.gameObject.AddComponent<SoundLimiter>();
            // Pavilhão grande, com um eco curto e baixo.
            var hall = new GameObject("Eco do pavilhão").AddComponent<AudioReverbZone>();
            hall.transform.SetParent(listener, false);
            (hall.minDistance, hall.maxDistance) = (900, 1000);
            hall.reverbPreset = AudioReverbPreset.User;
            (hall.room, hall.roomHF, hall.roomLF) = (-1300, -900, 0);
            (hall.decayTime, hall.decayHFRatio) = (1.25f, 0.55f);
            (hall.reflections, hall.reflectionsDelay) = (-900, 0.018f);
            (hall.reverb, hall.reverbDelay) = (-500, 0.03f);
            (hall.diffusion, hall.density) = (100, 100);
            Apply();
        }

        /// <summary>Quanto se ouve a esta distância, de 0 a 1: cai para metade de cada vez que a distância dobra.</summary>
        public static float Reach(float distance) => Mathf.Min(1, Near / Mathf.Max(0.01f, distance)) * Mathf.Clamp01((Far - distance) / (Far * 0.3f));

        public MachineSound Add(Transform at, ToolType tool, SoundStuff stuff)
        {
            var s = new MachineSound(at, tool, stuff);
            all.Add(s);
            Prepare(tool, stuff);
            return s;
        }

        public void Remove(MachineSound s)
        {
            s.voice?.Free();
            all.Remove(s);
        }

        /// <param name="dt">Tempo da fábrica: 0 com ela parada, e mais do que o real com ela acelerada.</param>
        public void Tick(float dt)
        {
            float real = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            Vector3 ear = listener.position;
            foreach (var s in all)
            {
                s.Tick(dt);
                // Conta o que se ouve: a distância, e se está a cortar ou só a rodar.
                s.score = Reach(Vector3.Distance(ear, s.at.position)) * (s.load > 0 ? 1 : s.Turning > 0 || s.since < 0.1f ? 0.45f : 0);
                // Quem já toca só perde o lugar para uma que se ouça bem melhor, para não andarem a saltar.
                if (s.voice != null) s.score *= 1.6f;
            }

            foreach (var v in voices) if (v.owner != null && v.Silent) v.Free();
            foreach (var v in voices)
            {
                if (v.owner != null) continue;
                var best = Loudest();
                if (best == null) break;
                v.Give(best);
            }
            Voice least = null;
            foreach (var v in voices) if (v.owner != null && (v.leaving || least == null || v.owner.score < least.owner.score)) { least = v; if (v.leaving) break; }
            var next = Loudest();
            if (next != null && least != null && !least.leaving && next.score > least.owner.score) least.leaving = true;

            float sum = 0;
            Playing = 0;
            foreach (var v in voices)
            {
                if (v.owner == null) continue;
                Playing++;
                float g = v.owner.score / 1.6f;
                sum += g * g;
            }
            hush = Mathf.Lerp(hush, Mathf.Min(1, Crowd / Mathf.Max(0.01f, Mathf.Sqrt(sum))), 1 - Mathf.Exp(-real / 0.25f));
            foreach (var v in voices) if (v.owner != null) v.Tick(real, hush, Vector3.Distance(ear, v.t.position), dt <= 0);
        }

        /// <summary>A máquina sem voz que se devia ouvir melhor, ou null.</summary>
        MachineSound Loudest()
        {
            MachineSound best = null;
            foreach (var s in all) if (s.voice == null && s.score > 0.004f && (best == null || s.score > best.score)) best = s;
            return best;
        }
    }
}
