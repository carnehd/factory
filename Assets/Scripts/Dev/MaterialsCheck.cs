using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>
    /// Ensaio da zona de matérias-primas sem ninguém a ver: Factory.exe -materiais -ensaio-materiais [pasta].
    /// Confirma que cada forma nova é uma peça a sério, encomenda todos os materiais em todas as formas com o tempo
    /// a andar depressa, escreve no registo o que correu mal e fecha. Com uma pasta, só guarda lá imagens para rever o
    /// aspeto: assim os dois ensaios podem correr ao mesmo tempo.
    /// </summary>
    public sealed class MaterialsCheck : MonoBehaviour
    {
        static string folder;
        int wrong;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-ensaio-materiais");
            if (i < 0) return;
            if (i + 1 < args.Length && !args[i + 1].StartsWith("-")) folder = args[i + 1];
            Application.runInBackground = true;
            DontDestroyOnLoad(new GameObject("Ensaio das matérias-primas").AddComponent<MaterialsCheck>().gameObject);
        }

        void Fail(string what)
        {
            wrong++;
            Debug.LogError("[Materiais] " + what);
        }

        /// <summary>Uma forma em bruto tem de ter volume, textura em todas as faces e deixar-se cortar ao meio.</summary>
        void Piece(RawKind kind)
        {
            var s = PartShape.Raw(kind);
            if (s.volume <= 0.001f) Fail($"{kind} não tem volume");
            foreach (var m in Mats.ForShape(s)) if (!m) Fail($"{kind} tem uma face sem material");
            if (kind.substance == Substance.Areia) return;
            var cut = Processor.Apply(s, new ToolStep { type = ToolType.Lamina, pos = Vector3.one * 0.5f, offcut = Offcut.Lixo });
            if (cut.missed || cut.main == null) { Fail($"{kind} não se deixa cortar"); return; }
            float half = cut.main.volume / s.volume;
            if (half < 0.45f || half > 0.55f) Fail($"{kind}: o corte ao meio deixou {half:P0}");
            foreach (var m in Mats.ForShape(cut.main)) if (!m) Fail($"{kind} cortado tem uma face sem material");
            cut.main.ReleaseMesh();
        }

        IEnumerator Start()
        {
            yield return null;
            yield return null;
            var b = Game.I.materialsBench;
            if (b == null) { Fail("a zona não abriu"); Application.Quit(1); yield break; }

            int kinds = 0, loads = 0, pieces = 0;
            foreach (var m in MaterialsBench.Materials)
                foreach (var f in m == Substance.Areia ? new[] { RawForm.Cubo } : MaterialsBench.Forms)
                {
                    Piece(new RawKind(f, m));
                    kinds++;
                }
            foreach (var name in b.Samples.Missing) Fail("falta o material da amostra " + name);

            if (folder != null)
            {
                // Uma amostra de cada embalagem no chão, para rever o aspeto.
                Directory.CreateDirectory(folder);
                foreach (var (kind, n) in new[] { (new RawKind(RawForm.Rolo, Substance.Madeira), 16), (new RawKind(RawForm.Chapa, Substance.Alumínio), 24), (new RawKind(RawForm.Barra, Substance.Ferro), 12),
                    (RawKind.Sand, 8), (new RawKind(RawForm.Tábua, Substance.Madeira), 24), (new RawKind(RawForm.Cubo, Substance.Alumínio), 12), (new RawKind(RawForm.Varão, Substance.Ferro), 24) })
                    b.Order(kind, n);
                // A última ainda vai no ar.
                for (int i = 0; i < 100000 && b.Arrived < 6; i++) b.Tick(0.02f);
                for (int i = 0; i < 560; i++) b.Tick(0.02f);
                yield return Shot("encomendas");
                for (int i = 0; i < 6; i++)
                {
                    Game.I.rig.ShowFrom(b.LoadAt(i).t.position + new Vector3(0, 0.5f, 0), 4.2f, -38, 24);
                    yield return Shot("carga-" + i);
                }
                b.LookAtSamples();
                yield return new WaitForSeconds(1.2f);
                yield return Shot("amostras");
                for (int i = 0; i < MaterialSamples.All.Length; i++)
                {
                    b.Look(i);
                    yield return new WaitForSeconds(0.7f);
                    yield return Shot($"amostra-{i:00}");
                }
                Debug.Log($"[Materiais] Imagens: {(wrong == 0 ? "feitas" : "FALHARAM")}, {wrong} erros");
                Application.Quit(wrong == 0 ? 0 : 1);
                yield break;
            }

            // Todos os materiais, formas e quantidades, uma encomenda de cada vez.
            foreach (var m in MaterialsBench.Materials)
                foreach (var f in m == Substance.Areia ? new[] { RawForm.Cubo } : MaterialsBench.Forms)
                    foreach (int n in MaterialsBench.Amounts)
                    {
                        var kind = new RawKind(f, m);
                        if (!b.Order(kind, n)) { Fail($"não aceitou {RawLoad.Title(kind, n)}"); continue; }
                        for (int i = 0; i < 20000 && b.Busy; i++) b.Tick(0.05f);
                        var load = b.LoadAt(0);
                        if (load == null) { Fail($"{RawLoad.Title(kind, n)} não chegou"); continue; }
                        if (load.kind != kind || load.Placed != n) Fail($"{RawLoad.Title(kind, n)} chegou com {load.Placed} peças de {load.kind}");
                        if (load.Length > 2.9f || load.Width > 1.6f || load.Height > 2.1f) Fail($"{RawLoad.Title(kind, n)} não cabe: {load.Length:0.00} × {load.Width:0.00} × {load.Height:0.00}");
                        loads++;
                        pieces += load.Placed;
                        b.Clear();
                        yield return null;
                    }

            // Com os oito lugares cheios não pode aceitar mais nada.
            for (int i = 0; i < MaterialsBench.Bays; i++) if (!b.Order(RawKind.Sand, 4)) Fail("recusou uma encomenda com lugares livres");
            if (b.Order(RawKind.Sand, 4)) Fail("aceitou uma encomenda sem lugar");
            for (int i = 0; i < 100000 && b.Busy; i++) b.Tick(0.05f);
            for (int i = 0; i < MaterialsBench.Bays; i++) if (b.LoadAt(i) == null) Fail($"o lugar {i + 1} ficou vazio");

            Debug.Log($"[Materiais] Ensaio: {(wrong == 0 ? "passou" : "FALHOU")}, {kinds} matérias, {MaterialSamples.All.Length} amostras, {loads} encomendas, {pieces} peças, {wrong} erros");
            Application.Quit(wrong == 0 ? 0 : 1);
        }

        static IEnumerator Shot(string name)
        {
            yield return null;
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            yield return new WaitForSeconds(0.3f);
        }
    }
}
