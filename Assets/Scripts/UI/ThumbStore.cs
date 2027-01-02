using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Factory
{
    /// <summary>
    /// As miniaturas que são iguais em todas as fábricas, guardadas em disco: montar um modelo grande prende o jogo, ler a imagem não.
    /// Cada versão do jogo tem as suas, porque os modelos podem ter mudado.
    /// </summary>
    static class ThumbStore
    {
        const int Versions = 6;
        /// <summary>Onde os ensaios as guardam, para não mexerem nas de quem joga.</summary>
        internal static string aside;
        static string folder;

        static string Folder
        {
            get
            {
                if (folder != null) return folder;
                string all = aside ?? Path.Combine(Application.temporaryCachePath, "imagens-dos-menus");
                folder = Path.Combine(all, Hash128.Compute(typeof(ThumbStore).Module.ModuleVersionId + Application.buildGUID).ToString());
                try
                {
                    Directory.CreateDirectory(folder);
                    foreach (var old in new DirectoryInfo(all).GetDirectories().OrderByDescending(d => d.LastWriteTimeUtc).Where(d => d.FullName != new DirectoryInfo(folder).FullName).Skip(Versions - 1)) old.Delete(true);
                }
                catch (Exception e) { Debug.Log("[Imagens] " + e.Message); }
                return folder;
            }
        }

        static string Of(string key) => Path.Combine(Folder, Hash128.Compute(key) + ".png");

        internal static bool Load(string key, RenderTexture to)
        {
            try
            {
                string file = Of(key);
                if (!File.Exists(file)) return false;
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                bool ok = t.LoadImage(File.ReadAllBytes(file)) && t.width == to.width && t.height == to.height;
                if (ok) Graphics.Blit(t, to);
                UnityEngine.Object.Destroy(t);
                return ok;
            }
            catch (Exception e) { Debug.Log("[Imagens] " + e.Message); return false; }
        }

        /// <summary>Sem esperar pela placa gráfica nem pelo disco.</summary>
        internal static void Save(string key, RenderTexture from)
        {
            string file = Of(key);
            int w = from.width, h = from.height;
            AsyncGPUReadback.Request(from, 0, TextureFormat.RGBA32, r =>
            {
                if (r.hasError) return;
                var data = r.GetData<byte>().ToArray();
                Task.Run(() =>
                {
                    try
                    {
                        // Com outro nome até estar completa: o jogo pode fechar a meio.
                        string half = file + "." + Guid.NewGuid().ToString("N");
                        File.WriteAllBytes(half, ImageConversion.EncodeArrayToPNG(data, GraphicsFormat.R8G8B8A8_SRGB, (uint)w, (uint)h));
                        if (File.Exists(file)) File.Delete(half); else File.Move(half, file);
                    }
                    catch (Exception) { }
                });
            });
        }
    }
}
