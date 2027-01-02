using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>As Definições que são do computador e não da fábrica. Ficam guardadas, menos nos ensaios e no jogo com correções.</summary>
    public static class Setup
    {
        static readonly Dictionary<string, int> all = new Dictionary<string, int>();

        static int Get(string key, int usual)
        {
            if (!all.TryGetValue(key, out int v)) all[key] = v = Game.saveFolder == null && !Application.isEditor ? PlayerPrefs.GetInt(key, usual) : usual;
            return v;
        }

        static void Set(string key, int value)
        {
            all[key] = value;
            if (Game.saveFolder != null || Application.isEditor) return;
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
        }

        public const int SlowCamera = 40, UsualCamera = 100, FastCamera = 250;
        /// <summary>A velocidade da câmara com as teclas: 100 é a de sempre.</summary>
        public static int Camera { get => Get("camara", UsualCamera); set => Set("camara", Mathf.Clamp(value, SlowCamera, FastCamera)); }
        public static float CameraPace => Camera / 100f;

        /// <summary>De quantos em quantos segundos o jogo se grava.</summary>
        public static readonly int[] Saves = { 30, 60, 300 };
        public static int SaveEvery { get => Get("gravar", Saves[0]); set { Set("gravar", value); Game.SaveEvery = value; } }

        /// <summary>Esperar pelo ecrã. Desligado, o jogo usa o limite de imagens dele (ver FrameLimit).</summary>
        public static bool Sync { get => Get("sincronizar", 0) != 0; set { Set("sincronizar", value ? 1 : 0); QualitySettings.vSyncCount = value ? 1 : 0; } }

        /// <summary>Ao abrir o jogo. Os ensaios escolhem os valores deles.</summary>
        internal static void Apply()
        {
            if (Game.saveFolder == null && !Application.isEditor) Game.SaveEvery = SaveEvery;
        }
    }
}
