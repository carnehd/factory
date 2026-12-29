using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Factory.Dev;

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>Com tudo parado, imagens seguidas têm de sair iguais (-parte piscar). Compara-as ponto a ponto, no meio do ecrã.</summary>
        IEnumerator FlickerClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 900000);
            g.ResizeWarehouse(27, 27);
            yield return Wait(0.3f);
            var cut = new MachineBlueprint { name = "Corte", steps = { new ToolStep { type = ToolType.Lamina, pos = Vector3.one * 0.25f } } };
            foreach (var (x, z) in new[] { (6, 5), (6, 10), (15, 5), (15, 10) })
            {
                g.PlaceBelts(Enumerable.Range(x - 3, 3).Select(i => new Vector2Int(i, z)).ToList(), true);
                if (z == 5) g.PlaceMachine(cut, new Vector2Int(x, z), 1); else g.PlaceInspector(new Vector2Int(x, z), 1);
                g.PlaceBelts(Enumerable.Range(x + 1, 3).Select(i => new Vector2Int(i, z)).ToList(), true);
            }
            g.RefreshBelts();
            var drawn = new List<string>();
            void Note(ScriptableRenderContext _, Camera c) => drawn.Add(c.name);
            RenderPipelineManager.beginCameraRendering += Note;
            int w = Screen.width, h = Screen.height;
            var area = new Rect(w * 0.2f, h * 0.18f, w * 0.55f, h * 0.65f);
            var now = new Texture2D((int)area.width, (int)area.height, TextureFormat.RGB24, false);
            IEnumerator Watch(string name, float turn)
            {
                byte[] last = null;
                var bad = new List<string>();
                int worst = 0;
                float low = 999, high = 0;
                for (int f = 0; f < 90; f++)
                {
                    drawn.Clear();
                    if (turn != 0) g.rig.LookAt(FactoryGrid.World(new Vector2Int(10, 7)), 13, 25 + turn * f, 42);
                    yield return new WaitForEndOfFrame();
                    now.ReadPixels(area, 0, 0);
                    var raw = now.GetRawTextureData();
                    long sum = 0;
                    int far = 0;
                    for (int i = 1; i < raw.Length; i += 3) { sum += raw[i]; if (last != null && Mathf.Abs(raw[i] - last[i]) > 6) far++; }
                    float mean = sum / (raw.Length / 3f);
                    if (f > 3) { low = Mathf.Min(low, mean); high = Mathf.Max(high, mean); }
                    if (f > 3 && far > 200) bad.Add($"{f}:{far}[{string.Join("+", drawn.Distinct())}]");
                    if (f > 3 && far > worst)
                    {
                        worst = far;
                        File.WriteAllBytes(Path.Combine(folder, name + "_b.png"), now.EncodeToPNG());
                        var t = new Texture2D(now.width, now.height, TextureFormat.RGB24, false);
                        t.LoadRawTextureData(last);
                        File.WriteAllBytes(Path.Combine(folder, name + "_a.png"), t.EncodeToPNG());
                        Object.Destroy(t);
                    }
                    last = raw;
                }
                log.Add($"      {name}: claridade {low:0.00} a {high:0.00}, {bad.Count} imagens diferentes da anterior, a pior em {worst} pontos. {string.Join(" ", bad.Take(12))}");
                if (turn == 0 && g.simSpeed == 0) Check(bad.Count == 0, $"{name}: nada pisca");
            }
            foreach (float d in new[] { 13f, 34f })
            {
                g.rig.LookAt(FactoryGrid.World(new Vector2Int(10, 7)), d, 25, 42);
                g.SetSpeed(0);
                yield return Wait(1.5f);
                yield return Watch("parado" + d, 0);
            }
            g.SetSpeed(1);
            yield return Watch("com_o_jogo_a_andar", 0);
            g.SetSpeed(0);
            yield return Watch("roda", 0.05f);
            RenderPipelineManager.beginCameraRendering -= Note;
            g.SetSpeed(1);
        }
    }
}
