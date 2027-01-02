using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Os reflexos do chão e dos metais (-parte reflexos), na fábrica do fabrica.json que estiver na pasta: de cima, a pé e de perto.
    /// Em cada chão mede quanto a luz varia de sítio para sítio: num chão liso, o que varia são as manchas do reflexo.
    /// Com um ensaios.txt na pasta experimenta várias afinações de seguida, uma por linha: o nome e depois os valores a mudar, por exemplo
    /// "macio metal=-0.2 clarao=0.1 resina=0.75". Os que não vierem ficam como no jogo.
    /// </summary>
    public sealed partial class AutoTest
    {
        static readonly (string name, int from, int to)[] Strips = { ("betão polido", 0, 0), ("resina cinza", 3, 4), ("resina verde", 7, 8), ("madeira", 11, 12), ("chapa", 15, 15) };

        IEnumerator GlossLook()
        {
            var g = Game.I;
            g.SetSpeed(0);
            Root.style.display = DisplayStyle.None;
            var tries = new List<string> { "" };
            string list = System.IO.Path.Combine(folder, "ensaios.txt");
            if (System.IO.File.Exists(list)) tries = System.IO.File.ReadAllLines(list).Where(l => l.Trim() != "").ToList();
            var (metal, paint, metals, ground) = (RoomLight.Metal, RoomLight.Paint, RoomLight.Metals, RoomLight.Ground);
            void Rubber(System.Func<string, (float gloss, float uneven, float tone), (float, float, float)> make)
            {
                foreach (var m in FindObjectsByType<Renderer>(FindObjectsInactive.Include).SelectMany(r => r.sharedMaterials).Where(m => m && Mats.Dull.ContainsKey(m.name.Split(' ')[0])).Distinct())
                    Mats.Flat(m, make(m.name.Split(' ')[0], Mats.Dull[m.name.Split(' ')[0]]));
            }
            void Try(string line)
            {
                (RoomLight.Metal, RoomLight.Paint, RoomLight.Metals, RoomLight.Ground) = (metal, paint, metals, ground);
                Rubber((n, d) => d);
                foreach (var f in RoomLight.Grounds) Resources.Load<Material>("Mats/" + f.Key).SetFloat("_Smoothness", f.Value.gloss);
                foreach (string part in line.Split(' ').Skip(1).Where(p => p.Contains("=")))
                {
                    string key = part.Split('=')[0];
                    float v = float.Parse(part.Split('=')[1], System.Globalization.CultureInfo.InvariantCulture);
                    switch (key)
                    {
                        // Só a borracha das telas: a de origem (antes=1), ou o brilho e o tom.
                        case "antes": Rubber((n, d) => n == "RealBelt" ? (0.4f, 0.35f, 1) : n == "RealBeltRubber" ? (0.36f, 0.3f, 1) : (0.3f, 0.4f, 1)); break;
                        case "borracha": Rubber((n, d) => (v, d.uneven, d.tone)); break;
                        case "preto": Rubber((n, d) => (d.gloss, d.uneven, d.tone * v)); break;
                        case "metal": RoomLight.Metal = v; break;
                        case "tinta": RoomLight.Paint = v; break;
                        case "clarao": RoomLight.Metals.x = v; break;
                        case "espalha": RoomLight.Metals.y = v; break;
                        case "limite": RoomLight.Metals.z = v; break;
                        case "sala": RoomLight.Ground.x = v; break;
                        case "cone": RoomLight.Ground.y = v; break;
                        case "perto": RoomLight.Ground.z = v; break;
                        case "pressa": RoomLight.Ground.w = v; break;
                        case "polido": Resources.Load<Material>("Mats/FloorPolished").SetFloat("_Smoothness", v); break;
                        case "resina": Resources.Load<Material>("Mats/FloorResin").SetFloat("_Smoothness", v); break;
                        case "chapa": Resources.Load<Material>("Mats/FloorSteel").SetFloat("_Smoothness", v); break;
                        default: Check(false, "não conheço " + key); break;
                    }
                }
                g.room.Again();
            }
            // Cada vista com todas as afinações, para a câmara andar pouco.
            IEnumerator Look(string view)
            {
                foreach (string line in tries)
                {
                    string name = line.Split(' ')[0];
                    if (line != "") { Try(line); yield return Wait(0.35f); }
                    Shot(name == "" ? view : view + "_" + name);
                    yield return Measure(name == "" ? view : view + " " + name);
                    yield return Wait(0.1f);
                }
            }
            var tops = new Dictionary<string, List<Vector3>>();
            bool strips = g.grid.entities.OfType<Belt>().Count() == 0;
            yield return Wait(0.6f);
            if (strips)
            {
                foreach (var (name, at, far, yaw, pitch) in new[]
                         {
                             ("cima", new Vector3(3, 0, 5), 19f, 318f, 36f), ("alto", new Vector3(4, 0, 5), 24, 0, 62), ("estantes", new Vector3(-3, 1, 6), 8, 318, 24)
                         })
                {
                    g.rig.LookAt(at, far, yaw, pitch);
                    yield return Wait(1.3f);
                    yield return Look(name);
                }
                g.StartWalking();
                yield return Wait(0.5f);
                foreach (var (name, at, yaw, pitch) in new[]
                         {
                             ("pe", new Vector3(9.5f, 0, 1), 292f, 12f), ("pe_ao_longo", new Vector3(5.5f, 0, -2.5f), 0, 10), ("pe_chapa", new Vector3(12, 0, 0), 25, 18)
                         })
                {
                    g.Stroll.Put(at, yaw, pitch);
                    yield return Wait(0.7f);
                    yield return Look(name);
                }
                g.StopWalking();
            }
            else
            {
                var belts = g.grid.entities.OfType<Belt>().Select(b => FactoryGrid.World(b.cell)).ToList();
                var mid = new Vector3(belts.Average(p => p.x), 0, belts.Average(p => p.z));
                var arms = g.grid.entities.OfType<Machine>().Select(m => m.go.transform.position).OrderBy(p => (p - mid).sqrMagnitude).ToList();
                var near = belts.OrderBy(p => (p - mid).sqrMagnitude).First();
                var views = new List<(string, Vector3, float, float, float)> { ("tapetes", near, 14, 318, 40), ("tapete_perto", near + Vector3.up * 0.4f, 4, 320, 28), ("tapete_pique", near + Vector3.up * 0.4f, 6, 30, 66) };
                if (arms.Count > 0) { views.Add(("maquina", arms[0] + Vector3.up * 0.6f, 5, 318, 26)); views.Add(("maquina_cima", arms[0] + Vector3.up * 0.6f, 7, 60, 58)); }
                // As duas telas de borracha, no meio de um troço direito: é aí que se veem.
                foreach (var (kind, name) in new[] { (ConveyorKind.Atual, "tela_lisa"), (ConveyorKind.Borracha, "tela_espinhas") })
                {
                    var same = g.grid.entities.OfType<Belt>().Where(b => b.kind == kind).ToList();
                    if (same.Count == 0) continue;
                    var best = same.OrderByDescending(b => same.Count(o => (o.cell - b.cell).sqrMagnitude <= 4)).ThenBy(b => (FactoryGrid.World(b.cell) - mid).sqrMagnitude).First();
                    views.Insert(0, (name, FactoryGrid.World(best.cell) + Vector3.up * 0.4f, 4, 330, 26));
                    // As células à volta: numa ou noutra há uma peça ou uma mesa por cima, e o meio de todas não dá por elas.
                    tops[name] = same.Where(o => (o.cell - best.cell).sqrMagnitude <= 9).Select(o => FactoryGrid.World(o.cell)).ToList();
                }
                foreach (var (name, at, far, yaw, pitch) in views)
                {
                    g.rig.LookAt(at, far, yaw, pitch);
                    yield return Wait(1.3f);
                    yield return Look(name);
                }
            }
            Try("");
            Root.style.display = DisplayStyle.Flex;

            IEnumerator Measure(string view)
            {
                yield return new WaitForEndOfFrame();
                var t = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                t.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0);
                var px = t.GetPixels32();
                int w = t.width, h = t.height;
                Destroy(t);
                float Light(Color32 c) => (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255;
                int white = px.Count(c => Mathf.Min(c.r, Mathf.Min(c.g, c.b)) > 235);
                log.Add($"      {view}: {white * 100f / px.Length:0.00}% da imagem quase branca");
                if (tops.TryGetValue(view.Split(' ')[0], out var top))
                {
                    var seen = new List<float>();
                    foreach (var one in top)
                    for (int i = -8; i <= 8; i++)
                        for (int k = -8; k <= 8; k++)
                        {
                            var p = g.rig.cam.WorldToScreenPoint(one + new Vector3(i * 0.035f, BeltPath.Top, k * 0.035f));
                            if (p.x >= 0 && p.y >= 0 && p.x < w && p.y < h) seen.Add(Light(px[(int)p.y * w + (int)p.x]));
                        }
                    seen.Sort();
                    if (seen.Count > 0) log.Add($"         tela: meio {seen[seen.Count / 2]:0.00}, mais clara {seen[(int)(0.97f * (seen.Count - 1))]:0.00}, mais escura {seen[(int)(0.03f * (seen.Count - 1))]:0.00}");
                }
                if (!strips) yield break;
                foreach (var (name, from, to) in Strips)
                {
                    var seen = new List<float>();
                    for (int x = from; x <= to; x++)
                        for (int i = 0; i < 90; i++)
                            for (int k = -2; k <= 2; k++)
                            {
                                var p = g.rig.cam.WorldToScreenPoint(new Vector3(x + k * 0.2f, 0, -2.5f + i * 0.09f));
                                if (p.z < 0.3f || p.x < 0 || p.y < 0 || p.x >= w || p.y >= h) continue;
                                var c = px[(int)p.y * w + (int)p.x];
                                // As linhas pintadas não são reflexo.
                                if (name != "madeira" && c.r - c.b > 60) continue;
                                seen.Add(Light(c));
                            }
                    if (seen.Count < 60) continue;
                    seen.Sort();
                    float At(float share) => seen[(int)(share * (seen.Count - 1))];
                    log.Add($"         {name}: meio {At(0.5f):0.00}, mais claro {At(0.97f):0.00}, manchas {(At(0.97f) - At(0.1f)) / At(0.5f) * 100:0}%");
                }
            }
        }
    }
}
