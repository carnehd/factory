using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Limite de imagens por segundo. Sem ele saem quando calha: a média é alta, mas veem-se engasgos, e a placa
    /// gráfica trabalha sempre no máximo. Esperar pelo ecrã (vSync) não os tirou; um intervalo fixo tirou quase todos.
    /// </summary>
    public static class FrameLimit
    {
        public const int Fps = 120;

        /// <summary>Nunca acima do que o ecrã mostra.</summary>
        public static void Set(bool on)
        {
            float hz = (float)Screen.currentResolution.refreshRateRatio.value;
            QualitySettings.vSyncCount = on && Setup.Sync ? 1 : 0;
            Application.targetFrameRate = !on ? -1 : hz < 30 ? Fps : Mathf.Min(Fps, Mathf.RoundToInt(hz));
        }

        /// <summary>Para quem joga. Os ensaios e os testes correm à velocidade que conseguirem.</summary>
        public static void ForPlayer(string[] args)
        {
            if (Application.isBatchMode || Application.isEditor) return;
            if (System.Array.Exists(args, a => a.StartsWith("-ensaio") || a == "-autotest" || a == "-fotos-tapetes")) return;
            Set(true);
        }
    }
}
