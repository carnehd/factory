using UnityEngine;

namespace Factory
{
    /// <summary>Materiais com som próprio. O cobre e o plástico ainda não existem no jogo, mas já estão no plano.</summary>
    public enum SoundStuff { Madeira, Ferro, Alumínio, Cobre, Plástico }

    /// <summary>
    /// As gravações das máquinas, em Resources/Sons. Cada máquina tem um motor, que se repete, um arranque e uma paragem;
    /// e, por cada material, o som de o trabalhar. De onde vêm está em ORIGEM-DOS-SONS.md.
    /// </summary>
    public static class MachineVoices
    {
        /// <summary>Máquinas que já têm som. As outras só depois de estas serem aprovadas.</summary>
        public static readonly ToolType[] Ready = { ToolType.Lamina, ToolType.Broca };

        /// <summary>Nomes dos ficheiros, sem acentos.</summary>
        static readonly string[] Stuffs = { "Madeira", "Ferro", "Aluminio", "Cobre", "Plastico" };

        /// <summary>
        /// Velocidade do motor neste material, em relação à gravada. Muda pouco: uma gravação muito puxada deixa de soar a verdadeira.
        /// </summary>
        public static float Speed(ToolType tool, SoundStuff m) => tool == ToolType.Lamina
            ? m switch { SoundStuff.Madeira => 1, SoundStuff.Ferro => 0.82f, SoundStuff.Alumínio => 1.06f, SoundStuff.Cobre => 0.92f, _ => 0.88f }
            : m switch { SoundStuff.Madeira => 1, SoundStuff.Ferro => 0.8f, SoundStuff.Alumínio => 1.15f, SoundStuff.Cobre => 0.92f, _ => 0.88f };

        static AudioClip Load(string name)
        {
            var clip = Resources.Load<AudioClip>("Sons/" + name);
            if (!clip) Debug.LogError("[Som] falta a gravação " + name);
            return clip;
        }

        public static AudioClip Motor(ToolType tool) => Load(tool + "-motor");
        public static AudioClip Start(ToolType tool) => Load(tool + "-arranque");
        public static AudioClip Stop(ToolType tool) => Load(tool + "-paragem");
        public static AudioClip Cut(ToolType tool, SoundStuff m) => Load(tool + "-" + Stuffs[(int)m]);
    }
}
