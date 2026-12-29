using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>
    /// As peças que vão a meio voltam ao sítio: -ensaio-jogo -parte voltar -linhas forno,vidro [-gravacao cópia de um fabrica.json].
    /// Grava, fecha e abre em três momentos de cada linha de experiência, e compara peça a peça.
    /// </summary>
    public sealed partial class GameCheck
    {
        static readonly Dictionary<string, Action> flowLines = new Dictionary<string, Action>
        {
            ["exemplo"] = () => G.BuildExample(), ["dobrar"] = () => BendTrial.Begin(G), ["desgaste"] = () => CareTrial.Begin(G), ["controlo"] = () => CheckerTrial.Begin(G),
            ["garras"] = () => ClawTrial.Begin(G), ["frio"] = () => ColdTrial.Begin(G), ["cruzar"] = () => CrossTrial.Begin(G), ["vidro"] = () => GlassTrial.Begin(G),
            ["inspecao"] = () => InspectorTrial.Begin(G), ["elevadores"] = () => LiftTrial.Begin(G), ["forno"] = () => OvenTrial.Begin(G), ["filas"] = () => QueueTrial.Begin(G),
            ["alcance"] = () => ReachTrial.Begin(G), ["lixa"] = () => SandTrial.Begin(G), ["polir"] = () => ShineTrial.Begin(G), ["tinta"] = () => VatTrial.Begin(G), ["mesa"] = TurnLine, ["mini"] = HopLines
        };

        static void TurnLine()
        {
            G.PlaceBelts(Way(C(4, 6), C(9, 6)));
            G.PlaceTurner(1, C(10, 6), 1);
            G.PlaceBelts(Way(C(11, 6), C(16, 6)));
            G.PlaceBin(C(17, 6), 1);
            for (int x = 4; x < 10; x += 1) Load(slope, C(x, 6), 1);
        }

        static Dictionary<int, List<(string shape, Vector3 at, Moving f)>> Moves()
        {
            var all = new Dictionary<int, List<(string, Vector3, Moving)>>();
            foreach (var e in G.grid.entities)
            {
                var to = new List<Moving>();
                e.Pack(to);
                if (to.Exists(f => f.item != null)) all[e.id] = to.FindAll(f => f.item != null).ConvertAll(f => (ShapeText.Of(f.shape ?? f.item.Shape), f.item.t.position, f));
            }
            return all;
        }

        /// <summary>O que já se fez: serve para ver se a fábrica continua a trabalhar ao mesmo ritmo.</summary>
        static int Work() => G.Delivered + G.Wrong + G.grid.entities.Sum(e => e is Machine m ? m.Made : e is Turner t ? t.Made : e is Crossover x ? x.Made : e is GlassPlant p ? p.Made : e is Bin b ? b.Gone : 0);

        /// <summary>Uma peça que entra numa máquina deixa de se ver aqui, e volta uma célula à frente: não é um salto.</summary>
        void Outside() { foreach (var t in last.Keys.Where(t => !t || t.parent != G.world).ToList()) last.Remove(t); }

        /// <summary>As mesas das entradas sempre cheias. Ao abrir, as empilhadoras partem do sítio delas, e isso atrasava uma carga.</summary>
        void Full() { Outside(); foreach (var d in G.warehouse.docks) if (G.Steps % 50 == 0) d.Unload(d.Wanted, Warehouse.LoadSize); }

        IEnumerator Again(string name)
        {
            G.warehouse.Endless = true;
            yield return Run(20);
            // Uma máquina com uma peça a ser trabalhada, um elevador a meio: em cada vez é outro momento.
            for (int go = 0; go < 3; go++)
            {
                var a = Moves();
                int kinds = a.SelectMany(p => p.Value.Select(v => G.grid.entities.Find(e => e.id == p.Key).GetType().Name + v.f.spot)).Distinct().Count();
                G.Save(true);
                // Na última vez, vê-se primeiro o que ela faria se o jogo não se fechasse.
                int stayed = 0;
                string saved = File.ReadAllText(Path.Combine(Game.saveFolder, "fabrica.json"));
                if (go == 2)
                {
                    int now = Work();
                    yield return Run(40, null, Full);
                    stayed = Work() - now;
                    File.WriteAllText(Path.Combine(Game.saveFolder, "fabrica.json"), saved);
                }
                yield return Crash();
                // O material sem fim dos ensaios não vai no ficheiro.
                G.warehouse.Endless = true;
                last.Clear();
                var b = Moves();
                int had = a.Sum(p => p.Value.Count), has = b.Sum(p => p.Value.Count);
                var wrong = new List<string>();
                float far = 0;
                foreach (var p in a)
                {
                    var e = G.grid.entities.Find(o => o.id == p.Key);
                    if (!b.TryGetValue(p.Key, out var q) || q.Count != p.Value.Count) { wrong.Add($"{e?.GetType().Name} tinha {p.Value.Count} e tem {q?.Count ?? 0}"); continue; }
                    // Na de vidro, a que acabou o último corte já volta à espera das ventosas: muda de lugar na lista.
                    if (e is Machine) { q.Sort((x, y) => string.CompareOrdinal(x.shape, y.shape)); p.Value.Sort((x, y) => string.CompareOrdinal(x.shape, y.shape)); }
                    for (int i = 0; i < q.Count; i++)
                    {
                        if (q[i].shape != p.Value[i].shape || !(e is Machine) && q[i].f.spot != p.Value[i].f.spot) wrong.Add($"{e.GetType().Name}: a peça {i} é outra");
                        // Uma que estava a ser trabalhada, a rodar ou a pedir para entrar volta ao princípio disso.
                        bool restarts = e is Machine or Turner or Checker || e is LiftStation && p.Value[i].f.spot == 0;
                        float d = (q[i].at - p.Value[i].at).magnitude;
                        if (!restarts && d > 0.02f) wrong.Add($"{e.GetType().Name} {p.Value[i].f.spot}: desviou-se {d:0.00}");
                        far = Mathf.Max(far, d);
                    }
                }
                Check(had == has && wrong.Count == 0, $"{name}, {go + 1}.ª vez: {has} de {had} peças no sítio, em {kinds} sítios diferentes, a que mais recua {far:0.00} m. {string.Join("; ", wrong.Distinct().Take(6))}");
                int astray = G.grid.entities.OfType<LiftStation>().SelectMany(l => l.lift.Items).Count(p => p.t.gameObject.layer != FactoryGrid.Layer(Storey.Of(p.t.position.y)));
                Check(astray == 0, $"{name}: as que vão nos elevadores veem-se só no andar delas ({astray} fora)");
                int from = Work();
                jumps = 0;
                yield return Run(go == 2 ? 40 : 7.7f + go * 3.1f, null, go == 2 ? Full : Outside);
                Check(jumps == 0, $"{name}: nenhuma dá saltos depois de abrir ({jumps}, {jump})");
                if (go == 2) Check(Work() - from >= stayed * 0.85f - 2, $"{name}: continua a trabalhar como se não se tivesse fechado ({Work() - from} peças feitas em vez de {stayed})");
                var mine = new HashSet<Transform>(G.grid.entities.SelectMany(e => e.Pieces).Concat(Moves().SelectMany(p => p.Value.Select(v => v.f.item))).Select(i => i.t));
                var lone = Enumerable.Range(0, G.world.childCount).Select(i => G.world.GetChild(i)).Where(t => t.name == "Peça" && !mine.Contains(t)).ToList();
                Check(lone.Count <= G.grid.entities.Count(e => e is Bin or Delivery) * 2, $"{name}: não ficam peças perdidas no ar ({lone.Count})");
            }
        }

        IEnumerator FlowBack()
        {
            var args = Environment.GetCommandLineArgs();
            int photos = Array.IndexOf(args, "-fotos"), at0 = Array.IndexOf(args, "-linhas");
            if (photos >= 0)
            {
                // Com janela: a mesma vista antes de fechar e depois de abrir.
                IEnumerator Snap(string file, string line)
                {
                    G.hud.ShowHelp(false);
                    if (line == "elevadores") G.rig.LookAt(new Vector3(13, 2, 15), 22, -25, 38); else G.rig.LookAt(new Vector3(8, 0.8f, 6.8f), 9, -20, 42);
                    for (int i = 0; i < 40; i++) yield return null;
                    ScreenCapture.CaptureScreenshot(Path.Combine(args[photos + 1], file + ".png"));
                    for (int i = 0; i < 5; i++) yield return null;
                }
                foreach (string line in at0 < 0 ? new[] { "controlo", "forno", "vidro", "elevadores" } : args[at0 + 1].Split(','))
                {
                    Clean();
                    SetMoney(50000000);
                    flowLines[line]();
                    yield return Run(62.3f);
                    yield return Snap(line + "-antes", line);
                    G.Save(true);
                    yield return Crash();
                    yield return Snap(line + "-depois", line);
                }
                yield break;
            }
            int at = Array.IndexOf(args, "-linhas");
            foreach (string name in at < 0 ? flowLines.Keys.ToArray() : args[at + 1].Split(','))
            {
                if (!flowLines.TryGetValue(name, out var build)) continue;
                Clean();
                SetMoney(50000000);
                build();
                yield return Run(name == "mesa" ? 0.4f : 45);
                if (name != "mesa") { yield return Again(name); continue; }
                // A mesa vê-se em todos os momentos da volta.
                for (int k = 0; k < 12; k++)
                {
                    int had = Moves().Sum(p => p.Value.Count);
                    G.Save(true);
                    yield return Crash();
                    last.Clear();
                    Check(Moves().Sum(p => p.Value.Count) == had, $"mesa giratória, momento {k + 1}: {had} peças");
                    yield return Run(0.23f, null, Outside);
                }
                yield return Run(20, null, Outside);
                Check(G.grid.entities.OfType<Turner>().Single().Made == 6 && jumps == 0, $"e todas acabam rodadas uma vez ({G.grid.entities.OfType<Turner>().Single().Made} de 6, {jumps} saltos {jump}). " + string.Join(" ", Moves().SelectMany(p => p.Value.Select(v => $"{G.grid.entities.Find(e => e.id == p.Key).GetType().Name}{v.at.x:0.00}"))));
            }

            int save = Array.IndexOf(args, "-gravacao");
            if (save < 0) yield break;
            G.Save(true);
            File.Copy(args[save + 1], Path.Combine(Game.saveFolder, "fabrica.json"), true);
            yield return Crash();
            G.warehouse.Endless = true;
            if (Array.IndexOf(args, "-cheia") >= 0)
            {
                // Uma peça em cada tapete, sem deixar andar: só para medir.
                foreach (var b in G.grid.entities.OfType<Belt>().Where(b => b.on.Count == 0 && b.SingleOut >= 0).ToList()) { var i = new PartItem(slope, G.world); b.Reserve(i, b.cell); b.Enter(i, b.cell, b.SingleOut, 0); }
                yield return Run(0.5f);
                int had = Moves().Sum(p => p.Value.Count);
                var time = System.Diagnostics.Stopwatch.StartNew();
                G.Save();
                double one = time.Elapsed.TotalMilliseconds;
                G.Save(true);
                time.Restart();
                yield return Crash();
                int has = Moves().Sum(p => p.Value.Count);
                Check(had == has && has > 500, $"fábrica cheia: {has} de {had} peças, {one:0.0} ms na imagem em que grava, abre em {time.Elapsed.TotalMilliseconds:0} ms");
            }
            else
            {
                yield return Run(60);
                yield return Again("a fábrica dele");
            }
            G.Save(true);
            string file = File.ReadAllText(Path.Combine(Game.saveFolder, "fabrica.json"));
            var d = JsonUtility.FromJson<FactoryData>(file);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 10; i++) FlowSheet.From(G);
            Debug.Log($"[Jogo] {d.flow.all.Count} peças, {d.flow.shapes.Count} formas: {JsonUtility.ToJson(d.flow).Length / 1024} KB em {file.Length / 1024}, {watch.Elapsed.TotalMilliseconds / 10:0.0} ms");
        }
    }
}
