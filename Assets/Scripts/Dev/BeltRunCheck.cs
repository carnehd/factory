using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Tapetes realistas no jogo: -ensaio-jogo -parte tapetereal.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator RealBelts()
        {
            G.simSpeed = 0;
            Clear();
            var runs = G.belts.Runs;
            var world = G.world;
            List<Transform> Named(string name) { var l = new List<Transform>(); foreach (Transform t in world) if (t.name == name) l.Add(t); return l; }
            int Belts() => Named("Tapete realista").Count;
            int Crosses() => Named("Cruzamento de rolos").Count;
            IEnumerator Look() { G.belts.Show(0); yield return null; }
            yield return Look();
            Check(runs.Count == 0 && Belts() == 0, "sem tapetes não há modelos");

            // Uma linha com curvas é um só tapete, e cada mudança só refaz o que mudou.
            G.PlaceBelts(Way(C(2, 10), C(8, 10), C(8, 5), C(12, 5)), true);
            G.PlaceBelts(Way(C(2, 2), C(12, 2)), true);
            yield return Look();
            Check(runs.Count == 2 && Belts() == 2 && Crosses() == 0, $"duas linhas são dois tapetes ({runs.Count})");
            float longest = 0;
            void Covers()
            {
                foreach (var e in G.grid.entities.OfType<Belt>().Where(b => b.InRun))
                {
                    // Há sempre tela por cima do meio da célula.
                    var p = FactoryGrid.World(e.cell) + Vector3.up * BeltPath.Top;
                    int over = Named("Tapete realista").Count(t => t.GetComponentsInChildren<MeshRenderer>().Any(r => r.name == "Tela" && r.bounds.SqrDistance(new Vector3(p.x, r.bounds.center.y, p.z)) < 0.006f && Mathf.Abs(r.bounds.max.y - p.y) < 0.01f));
                    if (over == 0) { Check(false, $"a célula {e.cell} ficou sem tela. "); return; }
                }
                foreach (Transform t in world) if (t.name == "Tapete realista") foreach (var f in t.GetComponentsInChildren<MeshFilter>())
                {
                    var b = f.sharedMesh.bounds;
                    if (float.IsNaN(b.size.x) || b.size.magnitude > 200 || (f.name != "Rolo" && f.name != "Elo" && b.min.y < -0.02f)) { Check(false, $"malha estranha em {t.position}: {f.name} {b}"); return; }
                }
                Check(true, "todas as células têm tela, e as malhas estão certas");
            }
            Covers();
            G.PlaceBelts(new[] { C(2, 3), C(3, 3) }, true);
            yield return Look();
            Check(runs.Remade == 1 && runs.Count == 3, $"pôr um tapete à parte não refaz os outros ({runs.Remade})");
            G.RemoveEntity(G.grid[C(5, 10)]);
            yield return Look();
            Check(runs.Remade == 2 && runs.Count == 4, $"apagar a meio faz duas pontas novas ({runs.Remade})");

            // Uma célula só, um canto só, uma roda e um S.
            Clear();
            G.PlaceBelts(new[] { C(2, 2) }, true);
            G.PlaceBelts(Way(C(5, 2), C(6, 2), C(6, 3)), true);
            G.RemoveEntity(G.grid[C(5, 2)]);
            G.RemoveEntity(G.grid[C(6, 3)]);
            G.PlaceBelts(Way(C(9, 2), C(12, 2), C(12, 5), C(9, 5), C(9, 2)), true);
            G.PlaceBelts(Way(C(2, 8), C(3, 8), C(3, 9), C(4, 9), C(4, 10), C(5, 10)), true);
            yield return Look();
            Covers();

            // Divisor, junção e fim de linha.
            Clear();
            G.PlaceBelts(Way(C(2, 8), C(12, 8)), true);
            G.PlaceBelts(Way(C(6, 8), C(6, 4), C(9, 4), C(9, 8)), true);
            yield return Look();
            Check(Crosses() == 2 && Belts() == 4, $"dividir e juntar põe dois cruzamentos ({Crosses()}) entre quatro tapetes ({Belts()})");
            Check(Named("Tapete realista").Count(t => t.Find("Red")) == 1, "só a ponta sem saída tem batente");
            // Um canto encostado a um cruzamento, e dois cruzamentos seguidos.
            G.PlaceBelts(Way(C(7, 8), C(7, 9), C(8, 9)), true);
            yield return Look();
            Covers();

            // Luz desligada: só pára o que está desligado.
            Clear();
            G.PlaceBelts(Way(C(2, 8), C(12, 8)), true);
            yield return Look();
            Check(runs.Count == 1, "ligado é um só tapete");
            G.power.Switch(0, new RectInt(2, 8, 4, 1), false);
            yield return Look();
            Check(runs.Count == 2, $"desligar metade separa-o em dois ({runs.Count})");
            Vector2[] Offsets() => Named("Tapete realista").Select(t => t.Find("Tela").GetComponent<MeshRenderer>().sharedMaterial.GetTextureOffset("_BaseMap")).ToArray();
            var was = Offsets();
            G.belts.Show(0.1f);
            var now = Offsets();
            Check(was.Where((o, i) => o != now[i]).Count() == 1, "e só um deles anda");
            G.power.Switch(0, new RectInt(2, 8, 4, 1), true);
            yield return Look();
            Check(runs.Count == 1, "ligar volta a juntá-lo");

            // Outros tipos cortam o tapete.
            G.build.Kind = ConveyorKind.Rolos;
            G.PlaceBelts(new[] { C(7, 8) }, true);
            G.build.Kind = default;
            yield return Look();
            Check(runs.Count == 3 && Belts() == 3, "um tapete de outro tipo a meio faz três");

            // A tela de borracha tem o modelo dela, com as mesmas regras.
            const ConveyorKind Rubber = ConveyorKind.Borracha;
            Clear();
            G.build.Kind = Rubber;
            G.PlaceBelts(Way(C(2, 8), C(12, 8)), true);
            G.PlaceBelts(Way(C(6, 8), C(6, 4), C(9, 4), C(9, 8)), true);
            G.PlaceBelts(Way(C(2, 11), C(6, 11)), true);
            G.PlaceBelts(Way(C(6, 11), C(7, 11)), true);
            G.build.Kind = default;
            G.PlaceBelts(Way(C(7, 11), C(12, 11)), true);
            G.ChangeBelts(new List<Belt> { (Belt)G.grid[C(7, 11)] }, ConveyorKind.Atual, null);
            yield return Look();
            string Skin(Transform t) => t.Find("Tela").GetComponent<MeshRenderer>().sharedMaterial.name;
            int Yellow() => Named("Tapete realista").Count(t => Skin(t).StartsWith("RealBeltRubber"));
            Check(Crosses() == 2 && Belts() == 6 && Yellow() == 5, $"borracha: dois cruzamentos, quatro tapetes, e uma linha mista em dois ({Crosses()}, {Belts()}, {Yellow()})");
            Check(Named("Tapete realista").Count(t => t.Find("Red")) == 2, "borracha: só as pontas sem saída têm batente");
            Check(Named("Cruzamento de rolos").All(t => t.GetComponentsInChildren<MeshRenderer>().Any(r => r.sharedMaterial.name == "RealChip")), "borracha: os cruzamentos são amarelos");
            Covers();
            foreach (Transform t in world) if (t.name == "Tapete realista" && Skin(t).StartsWith("RealBeltRubber"))
            {
                var all0 = t.GetComponentsInChildren<MeshRenderer>();
                foreach (var r in all0) if (r.bounds.min.y < -0.005f) Check(false, $"borracha: {r.name} abaixo do chão, {r.bounds}");
                foreach (var r in all0)
                {
                    // Uma linha a direito não passa para as células do lado.
                    var b = r.bounds;
                    if (b.size.x > 3 && b.size.z < 1.5f && b.size.z > 1.002f) Check(false, $"borracha: {r.name} com {b.size.z} de largura");
                }
            }
            // Mudar o tipo de uma linha já feita troca o modelo, e volta ao que era.
            var lot = G.grid.entities.OfType<Belt>().Where(b => b.cell.y == 11).ToList();
            G.ChangeBelts(lot, Rubber, null);
            yield return Look();
            Check(Belts() == 5 && Yellow() == 5, "borracha: mudar o tipo da linha toda faz um só tapete");
            G.ChangeBelts(lot, null, null, 2);
            yield return Look();
            Check(Belts() == 5 && lot.All(b => Mathf.Approximately(b.Speed, Balance.BeltSpeed(Rubber, 2))), "borracha: muda de nível");
            G.power.Switch(0, new RectInt(2, 11, 4, 1), false);
            yield return Look();
            Check(Belts() == 6, "borracha: desligar metade separa-o");
            G.power.Switch(0, new RectInt(2, 11, 4, 1), true);
            G.ChangeBelts(lot, ConveyorKind.Atual, null, 0);
            yield return Look();
            Check(Belts() == 5 && Yellow() == 4, "borracha: volta a simples");
            // Uma célula só, um canto só, uma roda e um S.
            Clear();
            G.build.Kind = Rubber;
            G.PlaceBelts(new[] { C(2, 2) }, true);
            G.PlaceBelts(Way(C(5, 2), C(6, 2), C(6, 3)), true);
            G.RemoveEntity(G.grid[C(5, 2)]);
            G.RemoveEntity(G.grid[C(6, 3)]);
            G.PlaceBelts(Way(C(9, 2), C(12, 2), C(12, 5), C(9, 5), C(9, 2)), true);
            G.PlaceBelts(Way(C(2, 8), C(3, 8), C(3, 9), C(4, 9), C(4, 10), C(5, 10)), true);
            yield return Look();
            Covers();
            G.build.Kind = default;

            // Os de rolos, roldanas, lâminas, malha e elos, com as mesmas regras.
            foreach (var kind in new[] { ConveyorKind.Rolos, ConveyorKind.Roldanas, ConveyorKind.Laminas, ConveyorKind.Malha, ConveyorKind.Modular })
            {
                string name = Conveyor.Names[(int)kind];
                Clear();
                G.build.Kind = kind;
                G.PlaceBelts(Way(C(2, 8), C(12, 8)), true);
                G.PlaceBelts(Way(C(6, 8), C(6, 4), C(9, 4), C(9, 8)), true);
                G.PlaceBelts(Way(C(2, 11), C(7, 11)), true);
                G.PlaceBelts(new[] { C(2, 2) }, true);
                G.PlaceBelts(Way(C(5, 2), C(6, 2), C(6, 3)), true);
                G.RemoveEntity(G.grid[C(5, 2)]);
                G.RemoveEntity(G.grid[C(6, 3)]);
                G.PlaceBelts(Way(C(13, 2), C(16, 2), C(16, 5), C(13, 5), C(13, 2)), true);
                G.PlaceBelts(Way(C(10, 11), C(11, 11), C(11, 12), C(12, 12), C(12, 13), C(13, 13)), true);
                G.build.Kind = default;
                yield return Look();
                Check(Crosses() == 2 && Belts() == 9, $"{name}: dois cruzamentos e nove tapetes ({Crosses()}, {Belts()})");
                Covers();
                var skins = Named("Tapete realista").Select(t => t.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "Tela").sharedMaterial).ToArray();
                Check(skins.Distinct().Count() == 9 && skins.All(m => m.name == skins[0].name), $"{name}: cada tapete tem a sua tela ({skins[0].name})");
                foreach (Transform t in world) if (t.name == "Tapete realista") foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var b = r.bounds;
                    if (b.min.y < -0.005f || b.max.y > 0.65f) Check(false, $"{name}: {r.name} de {b.min.y} a {b.max.y} de altura");
                    if (Mathf.Abs(b.center.z - 8) < 0.1f && b.size.z > 1.002f) Check(false, $"{name}: {r.name} com {b.size.z} de largura");
                }
                // Anda: o que se mexe continua dentro do tapete, e parado não mexe.
                var line = Named("Tapete realista").First(t => t.GetComponentsInChildren<MeshRenderer>().Any(r => Mathf.Abs(r.bounds.center.z - 11) < 0.05f && r.bounds.size.x > 5.5f));
                var spots = line.GetComponentsInChildren<MeshRenderer>();
                string Pose() => string.Join(" ", spots.Select(r => r.transform.position.ToString("F4") + r.transform.rotation.ToString("F4"))) + spots.First(r => r.name == "Tela").sharedMaterial.GetVector("_Turn0").ToString("F4") + spots.First(r => r.name == "Tela").sharedMaterial.GetTextureOffset("_BaseMap").ToString("F4");
                var seen = new HashSet<string>();
                bool inside = true;
                for (int i = 0; i < 40; i++)
                {
                    G.belts.Show(0.03f);
                    seen.Add(Pose());
                    // A caixa de um rolo a rodar cresce sem ele crescer.
                    foreach (var r in spots) if (r.name != "Rolo") inside &= r.bounds.min.x > 1.47f && r.bounds.max.x < 7.53f && r.bounds.min.y > -0.005f;
                }
                // As rodinhas não têm motor: sem peças em cima ficam paradas.
                Check(inside && (kind == ConveyorKind.Roldanas ? seen.Count == 1 : seen.Count > 35), $"{name}: anda sem sair do sítio ({seen.Count} posições)");
                G.power.Switch(0, new RectInt(2, 11, 6, 1), false);
                yield return Look();
                line = Named("Tapete realista").First(t => t.GetComponentsInChildren<MeshRenderer>().Any(r => Mathf.Abs(r.bounds.center.z - 11) < 0.05f && r.bounds.size.x > 5.5f));
                spots = line.GetComponentsInChildren<MeshRenderer>();
                string was1 = Pose();
                G.belts.Show(0.1f);
                Check(Pose() == was1, $"{name}: desligado fica parado");
                G.power.Switch(0, new RectInt(2, 11, 6, 1), true);
                // Mudar a linha para simples e voltar.
                var some = G.grid.entities.OfType<Belt>().Where(b => b.cell.y == 11 && b.cell.x < 8).ToList();
                G.ChangeBelts(some, ConveyorKind.Atual, null);
                yield return Look();
                Check(Belts() == 9, $"{name}: mudar para simples troca o modelo");
                G.ChangeBelts(some, kind, null, 2);
                yield return Look();
                Check(Belts() == 9 && some.All(b => Mathf.Approximately(b.Speed, Balance.BeltSpeed(kind, 2))), $"{name}: volta, e muda de nível");
            }

            // Construir e apagar ao acaso, com todos os tipos: o que fica é igual a fazer tudo de novo.
            Clear();
            var rng = new System.Random(5);
            for (int i = 0; i < 120; i++)
            {
                Vector2Int a = C(rng.Next(2, 16), rng.Next(2, 12)), b = C(rng.Next(2, 16), rng.Next(2, 12));
                if (rng.Next(4) == 0) { if (G.grid[a] is Belt gone) G.RemoveEntity(gone); }
                else { G.build.Kind = (ConveyorKind)rng.Next(Conveyor.Names.Length); G.PlaceBelts(Way(a, new Vector2Int(b.x, a.y), b), true); }
                float t = Time.realtimeSinceStartup;
                G.belts.Show(0);
                longest = Mathf.Max(longest, Time.realtimeSinceStartup - t);
                if (i % 10 == 9) yield return null;
            }
            G.build.Kind = default;
            yield return null;
            Covers();
            int cells = G.grid.entities.OfType<Belt>().Count(b => b.InRun), cross = G.grid.entities.OfType<Belt>().Count(b => b.Crossing);
            Check(Crosses() == cross && Belts() == runs.Count - cross, $"não sobram nem faltam modelos: {cells} células em {Belts()} tapetes, {cross} cruzamentos");
            Debug.Log($"[Jogo] mudança mais demorada ao acaso: {longest * 1000:0.0} ms");
            Clear();
            yield return Look();
            Check(runs.Count == 0 && Belts() == 0 && Crosses() == 0, "apagar tudo apaga os modelos");

            // Uma fábrica com muitos tapetes, de cada tipo.
            G.ResizeWarehouse(60, 60);
            G.SetLevels(2);
            foreach (var kind in new[] { Rubber, ConveyorKind.Rolos, ConveyorKind.Roldanas, ConveyorKind.Laminas, ConveyorKind.Malha, ConveyorKind.Modular, ConveyorKind.Atual }) {
            Clear();
            G.build.Kind = kind;
            Debug.Log("[Jogo] -- " + Conveyor.Names[(int)kind]);
            for (int z = 2; z < 58; z += 2) G.PlaceBelts(Way(C(2, z), C(58, z)), true);
            for (int x = 10; x < 58; x += 12) G.PlaceBelts(Way(C(x, 2), C(x, 8)), true);
            G.PlaceBelts(Way(C(2, 2, 1), C(20, 2, 1)), true);
            float start = Time.realtimeSinceStartup;
            G.belts.Show(0);
            float all = Time.realtimeSinceStartup - start;
            int n = G.grid.entities.Count(e => e is Belt);
            Debug.Log($"[Jogo] {n} células de tapete: {all * 1000:0} ms a fazer, {runs.Triangles / 1000} mil triângulos, {runs.Triangles / n} por célula");
            foreach (var part in Named("Tapete realista").Concat(Named("Cruzamento de rolos")).SelectMany(t => t.GetComponentsInChildren<MeshFilter>()).GroupBy(f => (f.transform.parent.name == "Pormenor" ? "perto " : "") + f.name))
                Debug.Log($"[Jogo] {part.Key}: {part.Count()} malhas, {part.Sum(f => f.sharedMesh.triangles.Length / 3) / 1000} mil triângulos, {part.Sum(f => f.sharedMesh.vertexCount) / 1000} mil pontos");
            yield return null;
            start = Time.realtimeSinceStartup;
            for (int i = 0; i < 100; i++) G.belts.Show(0.02f);
            Debug.Log($"[Jogo] andar: {(Time.realtimeSinceStartup - start) * 10:0.00} ms por imagem");
            Check(Named("Tapete realista").Where(t => t.position.y + t.GetComponentInChildren<MeshRenderer>().bounds.center.y > 1).All(t => t.gameObject.layer == FactoryGrid.Layer(1)) , "os do nível de cima ficam na camada dele");
            G.RemoveEntity(G.grid[C(30, 20)]);
            start = Time.realtimeSinceStartup;
            G.belts.Show(0);
            Debug.Log($"[Jogo] apagar uma célula numa linha de 57: {(Time.realtimeSinceStartup - start) * 1000:0.0} ms");
            }
            G.build.Kind = default;
        }
    }
}
