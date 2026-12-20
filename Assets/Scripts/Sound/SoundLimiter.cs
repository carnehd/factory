using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Último guarda antes das colunas: se a soma de todos os sons passar do máximo, baixa-a logo e volta a subir devagar.
    /// Vai no mesmo objeto do AudioListener. Corre na tarefa do som, por isso só faz contas.
    /// </summary>
    public sealed class SoundLimiter : MonoBehaviour
    {
        public const float Top = 0.95f;
        const int Attack = 32;
        float gain = 1;
        volatile float worst;
        volatile int caught;

        /// <summary>O pico mais alto que chegou aqui, antes de ser baixado, e quantos blocos passaram do máximo.</summary>
        public float Worst => worst;
        public int Caught => caught;

        void OnAudioFilterRead(float[] data, int channels)
        {
            float p = 0;
            bool broken = false;
            foreach (float v in data)
            {
                float a = v < 0 ? -v : v;
                if (a > p) p = a;
                if (!(a < 1000)) broken = true;
            }
            if (broken)
            {
                // Um filtro que se descontrolou: mais vale um instante calado.
                System.Array.Clear(data, 0, data.Length);
                caught++;
                return;
            }
            if (p > worst) worst = p;
            if (p > Top) caught++;
            float want = p > Top ? Top / p : 1, from = gain;
            // Desce já; sobe cerca de um quarto de segundo depois de passar.
            gain = want < gain ? want : Mathf.Min(want, gain + (1 - gain) * 0.08f + 0.0005f);
            if (from >= 1 && gain >= 1) return;
            int frames = data.Length / channels;
            for (int i = 0; i < frames; i++)
            {
                float g = gain < from ? (i < Attack ? from + (gain - from) * i / Attack : gain) : from + (gain - from) * i / frames;
                for (int c = 0; c < channels; c++)
                {
                    float v = data[i * channels + c] * g;
                    data[i * channels + c] = v > 1 ? 1 : v < -1 ? -1 : v;
                }
            }
        }
    }
}
