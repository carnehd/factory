using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>
    /// Nenhuma peça da fábrica pode ficar sem imagem por causa da Oficina: abre uma fábrica guardada, mexe nas máquinas como quem joga
    /// e conta as peças invisíveis. Factory.exe -ensaio-malhas pasta.
    /// </summary>
    public sealed class MeshCheck : MonoBehaviour
    {
        internal static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-ensaio-malhas");
            if (at < 0) return;
            Game.saveFolder = args[at + 1];
            Game.saveInTests = Game.menuInTests = Game.trialMoneyInTests = true;
            Application.runInBackground = true;
            DontDestroyOnLoad(new GameObject("Ensaio das malhas").AddComponent<MeshCheck>().gameObject);
        }

        int wrong, errors, looks;

        void Count(string when)
        {
            var all = FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude).Where(f => f.name == "Peça").ToList();
            int gone = all.Count(f => !f.sharedMesh);
            looks++;
            if (gone > 0) wrong++;
            Debug.Log($"[Malhas] {(gone > 0 ? "ERRO " : "")}{when}: {all.Count} peças, {gone} invisíveis");
        }

        static string Cm(PartShape s) => s == null ? "nenhuma" : $"{s.size.x * 100:0}x{s.size.y * 100:0}x{s.size.z * 100:0} {s.volume * 1000:0} l";

        /// <summary>A Oficina mostra as peças que passam mesmo na fábrica.</summary>
        IEnumerator Shapes(Game g)
        {
            int was = g.simSpeed;
            g.simSpeed = 0;
            var w = g.workshop;
            var all = g.grid.entities.OfType<Machine>().ToList();
            foreach (var m in all)
            {
                g.OpenWorkshop(m.bp, m);
                yield return null;
                for (int i = 0; i < (m.bp.IsAssembler ? 2 : 1); i++)
                {
                    var real = m.Core.came[i];
                    bool ok = real == null || RealPiece.Alike(real, w.Entering(i));
                    if (!ok) wrong++;
                    Debug.Log($"[Malhas] {(ok ? "" : "ERRO ")}{m.bp.name}, entrada {i + 1}: chega {Cm(real)}, a Oficina mostra {Cm(w.Entering(i))}");
                }
                var offered = w.Offered;
                foreach (var o in all.Where(o => o.bp.id != m.bp.id)) foreach (var kv in o.Core.made)
                    if (!offered.Exists(x => RealPiece.Alike(x.made, kv.Value))) { wrong++; Debug.Log($"[Malhas] ERRO em {m.bp.name} não se pode escolher {Cm(kv.Value)} de {o.bp.name}"); }
                Debug.Log("[Malhas] dá a escolher: " + string.Join("; ", offered.ConvertAll(x => x.name + " " + Cm(x.made))));
                if (m.bp.IsAssembler)
                {
                    w.Pick(1);
                    yield return new WaitForSecondsRealtime(1.2f);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Game.saveFolder, "juntar.png"));
                    yield return new WaitForSecondsRealtime(0.5f);
                }
                g.CloseWorkshop(null);
            }
            g.Save(true);
            g.simSpeed = was;
        }

        /// <summary>O botão de guardar: fica na Oficina, muda as máquinas da fábrica e não repete o desenho.</summary>
        IEnumerator Keeping(Game g)
        {
            var w = g.workshop;
            void Must(bool ok, string what) { if (!ok) wrong++; Debug.Log($"[Malhas] {(ok ? "certo" : "ERRO")}: {what}"); }
            var all = g.grid.entities.OfType<Machine>().Where(m => m.bp.Shapes).ToList();
            Machine a = all.Find(m => m.bp.name == "Máquina nova 2 2") ?? all[0], b = all.Find(m => m != a);
            int had = g.library.items.Count;
            g.OpenWorkshop(a.bp, a);
            yield return null;
            w.Draft.name = "Guardada";
            w.Draft.steps[0].pos.x += 0.1f;
            w.Changed(true);
            string key = w.Draft.steps[0].Key();
            w.PressKeep();
            if (w.IsOpen && a.bp.name != "Guardada") w.PressKeep();
            yield return new WaitForSecondsRealtime(0.4f);
            Must(w.IsOpen && g.build.Mode == BuildMode.Select, "guardar fica na Oficina");
            Must(a.bp.name == "Guardada" && a.bp.steps[0].Key() == key, "a máquina da fábrica mudou");
            Must(g.library.items.Count == had, "não ficou repetida");
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Game.saveFolder, "guardar.png"));
            yield return new WaitForSecondsRealtime(0.4f);
            var leaves = w.Leaving;
            g.CloseWorkshop(null);

            // Ainda não fez nenhuma com o desenho novo, e a forma nova já se pode escolher nas outras.
            g.simSpeed = 0;
            g.OpenWorkshop(b.bp, b);
            Must(w.Offered.Exists(x => x.name.StartsWith("Guardada") && RealPiece.Alike(x.made, leaves)), "a forma nova já está na lista das outras: " + Cm(leaves));
            g.CloseWorkshop(null);

            g.OpenWorkshop(null);
            yield return null;
            w.Draft.name = "Nova de ensaio";
            w.Draft.steps.Add(new ToolStep { type = ToolType.Lamina, tilt = 90, offcut = Offcut.Saida1 });
            w.Changed(true);
            w.PressKeep();
            w.PressKeep();
            yield return null;
            Must(w.IsOpen && g.library.items.Count(x => x.name == "Nova de ensaio") == 1, "uma nova guarda-se uma só vez");
            g.CloseWorkshop(null);
            Must(g.build.Mode == BuildMode.Select, "a nova não fica na mão ao sair");

            // Duas iguais na fábrica: pergunta se muda só esta, e a outra fica como estava.
            var before = b.bp;
            b.Refit(a.bp);
            g.OpenWorkshop(b.bp, b);
            yield return null;
            w.Draft.steps[0].pos.x -= 0.1f;
            w.Changed(true);
            w.PressKeep();
            string asked = b.bp.id;
            w.Save(b);
            yield return null;
            Must(w.IsOpen && b.bp.id != asked && a.bp.id == asked && a.bp.steps[0].Key() == key && w.Draft.id == b.bp.id, "só esta mudou");
            int now = g.library.items.Count;
            w.PressKeep();
            Must(g.library.items.Count == now && w.Draft.id == b.bp.id, "guardar outra vez não faz mais uma");
            g.CloseWorkshop(null);
            b.Refit(before);
            g.build.SetMode(BuildMode.Select);
        }

        IEnumerator Run(float seconds, string when)
        {
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime) yield return null;
            Count(when);
        }

        void OnLog(string m, string stack, LogType t) { if (t == LogType.Exception) errors++; }

        IEnumerator Start()
        {
            Application.logMessageReceived += OnLog;
            while (!Game.I || !Game.AtMenu) yield return null;
            var g = Game.I;
            g.Continue();
            g.simSpeed = 4;
            yield return Run(28, "a trabalhar");
            yield return Shapes(g);
            yield return Keeping(g);
            var w = g.workshop;
            foreach (var m in g.grid.entities.OfType<Machine>().ToList())
            {
                string who = $"{m.bp.name} ({m.bp.steps[0].type})";
                g.OpenWorkshop(m.bp, m);
                yield return Run(0.4f, who + ", aberta");
                if (w.Draft != null && !m.bp.IsBooth)
                {
                    var s = w.Draft.steps[0];
                    w.Select(0);
                    var was = s.pos;
                    s.pos = new Vector3(0.4f, 0.4f, 0.4f);
                    w.Changed(true);
                    yield return Run(0.3f, who + ", passo mudado");
                    s.pos = was;
                    w.Changed(true);
                    yield return Run(0.3f, who + ", passo como estava");
                    if (!m.bp.IsAssembler)
                    {
                        w.Draft.steps.Insert(1, new ToolStep { type = ToolType.Lamina, tilt = 90, offcut = Offcut.Saida1 });
                        w.Changed(true);
                        yield return Run(0.3f, who + ", outro corte");
                        w.Draft.steps.RemoveAt(1);
                        w.Changed(true);
                        yield return Run(0.3f, who + ", sem o outro corte");
                    }
                    w.StartTest();
                    yield return Run(3, who + ", em teste");
                    var same = w.Draft.Clone(false);
                    g.CloseWorkshop(same, null);
                }
                else g.CloseWorkshop(null);
                g.build.SetMode(BuildMode.Select);
                yield return Run(4, who + ", guardada");
            }
            foreach (var m in g.grid.entities.OfType<Machine>().ToList())
            {
                g.hud.ShowCard(m);
                yield return Run(0.3f, m.bp.name + ", cartão");
            }
            yield return Run(8, "no fim");
            Debug.Log($"[Malhas] Ensaio: {(wrong + errors == 0 ? "passou" : "FALHOU")}, {looks} vezes a contar, {wrong} com peças invisíveis, {errors} erros");
            Application.Quit(wrong + errors == 0 ? 0 : 1);
        }
    }
}
