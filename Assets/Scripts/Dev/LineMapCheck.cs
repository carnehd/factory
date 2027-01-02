using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>
    /// Ensaio do mapa da linha sem ninguém a ver: Factory.exe -tapete-real -ensaio-linha [pasta]. Confirma que lá estão os sete
    /// tipos de tapete, uma máquina de cada tipo, os cruzamentos, os elevadores e o armazém; que tudo tem malha e material; que
    /// os tapetes levam peças; que no ecrã só está a caixa da luz e que as barras dela mudam a luz. Com uma pasta guarda lá
    /// imagens, para rever o aspeto.
    /// </summary>
    public sealed class LineMapCheck : MonoBehaviour
    {
        static string folder;
        int wrong;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-ensaio-linha");
            if (i < 0) return;
            if (i + 1 < args.Length && !args[i + 1].StartsWith("-")) folder = args[i + 1];
            Application.runInBackground = true;
            DontDestroyOnLoad(new GameObject("Ensaio da linha").AddComponent<LineMapCheck>().gameObject);
        }

        void Fail(string what)
        {
            wrong++;
            Debug.LogError("[Linha] " + what);
        }

        static readonly string[] Needed =
        {
            "Estação de entrada", "Máquina de cortar", "Máquina de furar", "Torno", "Fresa", "Prensa", "Máquina de dobrar", "Lixadora", "Máquina de polir",
            "Máquina de rodar", "Forno de vidro", "Forno de passar", "Máquina de arrefecer vidro", "Máquina de reciclar vidro", "Jato de água", "Broca de diamante",
            "Cabine de pintura", "Misturadora de tinta", "Depósito de tinta", "Bomba de tinta", "Máquina de montar", "Mesa rotativa", "Inspeção", "Pulmão",
            "Controlo final", "Lixo", "Entrega", "Cruzamento em ponte", "Mini elevador", "Cruzamento com vez", "Cruzamento de prato", "Elevador de mesa",
            "Elevador de garfos", "Elevador em espiral", "Elevador de rampas", "Armazém", "Empilhadora"
        };

        IEnumerator Shot(string name)
        {
            if (folder == null) yield break;
            // Uma volta primeiro, para as paredes da frente saírem da vista.
            yield return null;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"linha-{name}.png"));
            yield return new WaitForSeconds(0.25f);
        }

        IEnumerator Start()
        {
            for (int i = 0; i < 30; i++) yield return null;
            var m = Game.I ? Game.I.lineMap : null;
            if (m == null) { Fail("o mapa não abriu"); Application.Quit(1); yield break; }
            for (int i = 0; i < 200 && !m.Reflected; i++) yield return null;
            if (!m.Reflected) Fail("o metal ficou sem o reflexo do pavilhão");
            if (folder != null) Directory.CreateDirectory(folder);
            var show = m.Show;
            var cam = Camera.main;

            // O que lá está.
            foreach (var w in show.Wrong) Fail("não se montou: " + w);
            foreach (ConveyorKind k in Enum.GetValues(typeof(ConveyorKind))) if (!show.Kinds.Contains(k)) Fail("falta o tapete " + Conveyor.Names[(int)k]);
            foreach (string name in Needed)
            {
                var (_, t) = show.Things.Find(x => x.name == name);
                if (!t) { Fail("falta: " + name); continue; }
                var b = LineShow.Bounds(t);
                if (t.GetComponentsInChildren<MeshRenderer>(false).Length == 0 || b.size.magnitude < 0.3f) Fail($"{name}: não tem nada que se veja");
                else Debug.Log($"[Linha] {name}: {b.size.x:0.0} × {b.size.z:0.0} m, {b.size.y:0.0} m de alto");
            }
            int belts = show.Things.FindAll(x => x.name.StartsWith("Tapete ")).Count;
            Debug.Log($"[Linha] {show.Things.Count} coisas, {belts} tapetes com {show.Metres:0} m e {show.Pieces} peças; chão de {m.Room.width:0} × {m.Room.height:0} m");

            // Malhas e materiais.
            int tris = 0, parts = 0;
            foreach (var r in m.Root.GetComponentsInChildren<MeshRenderer>(false))
            {
                var f = r.GetComponent<MeshFilter>();
                if (!f || !f.sharedMesh) { if (r.enabled) Fail($"{Where(r.transform)}: sem malha"); continue; }
                parts++;
                tris += (int)(f.sharedMesh.GetIndexCount(0) / 3);
                foreach (var mat in r.sharedMaterials) if (!mat || !mat.shader || mat.shader.name.Contains("Error")) { Fail($"{Where(r.transform)}: sem material"); break; }
            }
            Debug.Log($"[Linha] {parts} malhas à vista, {tris / 1000} mil triângulos");

            // O que fica em cima do quê: só para rever, porque os modelos encostam uns aos outros de propósito.
            var things = show.Things.FindAll(x => !x.name.StartsWith("Tapete ") && x.name != "Laje");
            for (int i = 0; i < things.Count; i++)
                for (int j = i + 1; j < things.Count; j++)
                {
                    Bounds a = LineShow.Bounds(things[i].t), b = LineShow.Bounds(things[j].t);
                    a.Expand(-0.2f);
                    b.Expand(-0.2f);
                    if (a.Intersects(b)) Fail($"{things[i].name} está em cima de {things[j].name}");
                }
            // Nada sai do pavilhão nem fura o teto.
            foreach (var (name, t) in show.Things)
            {
                var b = LineShow.Bounds(t);
                Vector3 lo = b.min - LineMap.Stage, hi = b.max - LineMap.Stage;
                if (lo.x < m.Room.xMin + 0.5f || hi.x > m.Room.xMax - 0.5f || lo.z < m.Room.yMin + 0.5f || hi.z > m.Room.yMax - 0.5f) Fail($"{name} sai do pavilhão");
                if (hi.y > 6.4f) Fail($"{name} chega ao teto: {hi.y:0.0} m");
                // Os elevadores têm o poço por baixo do chão, que o tapa.
                if (lo.y < -0.6f) Fail($"{name} entra no chão: {lo.y * 100:0} cm");
            }

            // As peças andam.
            Transform piece = null;
            foreach (var r in m.Root.GetComponentsInChildren<MeshRenderer>(false)) if (r.name == "Peça") { piece = r.transform; break; }
            if (!piece) Fail("não há peças nos tapetes");
            else
            {
                Vector3 was = piece.position;
                for (int i = 0; i < 40; i++) yield return null;
                if ((piece.position - was).magnitude < 0.02f) Fail("as peças não andam");
            }

            // No ecrã: só a caixa da luz, inteira, e com as catorze barras.
            yield return null;
            var boxes = m.Boxes();
            if (boxes.Count != 1) Fail($"há {boxes.Count} caixas no ecrã em vez de uma");
            foreach (var box in boxes)
            {
                var title = box.Q<Label>();
                if (title == null || title.text != "Configurar a luz") Fail($"a caixa que ficou é \"{title?.text}\"");
                var r = box.worldBound;
                var all = box.panel.visualTree.worldBound;
                if (r.xMin < -1 || r.yMin < -1 || r.xMax > all.xMax + 1 || r.yMax > all.yMax + 1) Fail($"a caixa da luz sai do ecrã: {r}");
                int bars = box.Query<Slider>().ToList().Count;
                if (bars != 14) Fail($"a caixa da luz tem {bars} barras em vez de 14");
                int seen = 0;
                box.Query<Button>().ForEach(b => { if (b.resolvedStyle.display != DisplayStyle.None) seen++; });
                Debug.Log($"[Linha] caixa da luz: {r.width:0} × {r.height:0}, {bars} barras, {seen} botões");
            }
            int loose = 0;
            Game.I.GetComponent<UIDocument>().rootVisualElement.Query<Button>().ForEach(b => { if (b.resolvedStyle.display != DisplayStyle.None && b.worldBound.width > 1 && boxes.TrueForAll(x => !x.Contains(b))) loose++; });
            if (loose > 0) Fail($"há {loose} botões fora da caixa da luz");

            // As barras mudam a luz.
            if (!m.Light.New) Fail("a luz nova não está ligada");
            var before = m.Light.Mine.Copy();
            Color sky = RenderSettings.ambientSkyColor;
            var dim = before.Copy();
            dim.ambient = before.ambient > 60 ? 10 : 140;
            m.Light.Set(dim);
            yield return null;
            if (RenderSettings.ambientSkyColor == sky) Fail("mexer na luz geral não mudou nada");
            m.Light.Set(before);
            yield return null;

            // Rapidez, na vista do princípio.
            FrameLimit.Set(false);
            m.Look();
            for (int i = 0; i < 30; i++) yield return null;
            float t0 = Time.realtimeSinceStartup;
            const int frames = 120;
            for (int i = 0; i < frames; i++) yield return null;
            float fps = frames / (Time.realtimeSinceStartup - t0);
            Debug.Log($"[Linha] {fps:0} imagens por segundo na vista do princípio");
            if (fps < 20) Fail($"o mapa está lento: {fps:0} imagens por segundo");

            // Imagens para rever.
            if (folder != null)
            {
                Vector3 mid = new Vector3(m.Room.center.x, 0, m.Room.center.y);
                yield return Shot("principio");
                m.Look(mid, 33, 32, 84);
                yield return Shot("cima");
                m.Look(mid, 33, -148, 40);
                yield return Shot("tras");
                // Cada troço da linha, de perto: as máquinas ficam a 1 m de alto.
                float[] rows = { 0, 3, 7, 10, 14, 17, 21 };
                for (int i = 0; i < rows.Length; i++)
                    foreach (var (side, x) in new[] { ("a", -5f), ("b", -16f) })
                    {
                        m.Look(new Vector3(x, 1, rows[i]), 12, i % 2 == 0 ? 20 : 200, 26);
                        yield return Shot($"fila{i + 1}{side}");
                    }
                // As sombras de perto, por baixo dos tapetes, com o grão de antes e sem ele.
                var spots = new[] { new Vector3(-1.5f, 0.2f, 0.7f), new Vector3(-15.5f, 0.2f, 21.7f), new Vector3(-9.5f, 0.2f, 10.7f) };
                foreach (bool smooth in new[] { false, true })
                {
                    LightBench.Smooth = smooth;
                    m.Light.Set(m.Light.Mine.Copy());
                    for (int i = 0; i < spots.Length; i++)
                    {
                        m.Look(spots[i], 2.4f, 200, 24);
                        yield return Shot($"sombra{i + 1}-{(smooth ? "depois" : "antes")}");
                    }
                }
                // O que cada barra faz ao escuro por baixo dos tapetes, para saber de onde ele vem.
                var tries = new (string name, System.Action<LightBench.Look> change)[]
                {
                    ("sem-cantos", l => l.corner = 0), ("sem-reflexo", l => l.floor = 0), ("sombra-60", l => l.shadow = 60),
                    ("cantos-60-30", l => { l.corner = 60; l.reach = 30; }), ("geral-80", l => l.ambient = 80)
                };
                foreach (var (name, change) in tries)
                {
                    var l = before.Copy();
                    change(l);
                    m.Light.Set(l);
                    m.Look(spots[1], 2.4f, 200, 24);
                    yield return Shot("sombra2-" + name);
                }
                m.Light.Set(before);
                // De onde vem o branco dos metais: da luz de cima, dos focos ou do reflexo da sala.
                var metal = new (string name, float matte, float gloss)[] { ("como-estava", 0, 0), ("clarao-30", 0.7f, 0), ("sem-clarao", 1, 0), ("sem-clarao-metal-75", 1, -25) };
                foreach (var (name, matte, gloss) in metal)
                {
                    var l = before.Copy();
                    l.metal = gloss;
                    LightBench.Matte = matte;
                    m.Light.Set(l);
                    // A fotografia da sala para os metais repete-se um quarto de segundo depois.
                    yield return new WaitForSeconds(0.7f);
                    int n = 0;
                    foreach (var at in new[] { new Vector3(-5, 1, 0), new Vector3(-14, 1, 14) })
                        foreach (float pitch in new[] { 82f, 45f, 12f })
                        {
                            m.Look(at, 6, 20, pitch);
                            yield return Shot($"metal{++n}-{name}");
                        }
                }
                LightBench.Matte = 1;
                // Os materiais com fotografia e sem ela, de perto.
                if (PhotoSkins.Count < 14) Fail($"só {PhotoSkins.Count} materiais têm fotografia, em vez de 14");
                var close = new (Vector3 at, float far, float yaw, float pitch)[]
                {
                    (new Vector3(-5, 1, 0), 2.2f, 20, 38), (new Vector3(-5, 0.6f, 0), 2.6f, 200, 8), (new Vector3(-14, 1, 14), 2.6f, 20, 25),
                    (new Vector3(-9, 0.8f, 7), 2.6f, 200, 15), (LineShow.Bounds(show.Store).center - LineMap.Stage, 5, 12, 12)
                };
                foreach (bool on in new[] { false, true })
                {
                    PhotoSkins.Use(on, m.Root);
                    if (PhotoSkins.On != on) Fail("as fotografias dos materiais não ligam nem desligam");
                    for (int i = 0; i < close.Length; i++)
                    {
                        m.Look(close[i].at, close[i].far, close[i].yaw, close[i].pitch);
                        yield return Shot($"material{i + 1}-{(on ? "foto" : "desenho")}");
                    }
                }
                m.Light.Set(before);
                // Quanto custa tirar o grão.
                foreach (bool smooth in new[] { false, true, false, true })
                {
                    LightBench.Smooth = smooth;
                    m.Light.Set(before.Copy());
                    m.Look();
                    for (int i = 0; i < 20; i++) yield return null;
                    float at = Time.realtimeSinceStartup;
                    for (int i = 0; i < 100; i++) yield return null;
                    Debug.Log($"[Linha] {(smooth ? "sem grão" : "como no jogo")}: {100 / (Time.realtimeSinceStartup - at):0} imagens por segundo");
                }
                // Afinações para comparar, dadas num ficheiro: -luzes <ficheiro>, uma por linha, nome=onze números pela ordem das barras de Look.
                int at2 = Array.IndexOf(Environment.GetCommandLineArgs(), "-luzes");
                if (at2 >= 0)
                {
                    LightBench.Smooth = true;
                    foreach (string line in File.ReadAllLines(Environment.GetCommandLineArgs()[at2 + 1]))
                    {
                        var half = line.Split(new[] { (char)61 });
                        if (half.Length != 2) continue;
                        var v = Array.ConvertAll(half[1].Split(new[] { (char)44 }), x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture));
                        m.Light.Set(new LightBench.Look { ambient = v[0], sun = v[1], lamps = v[2], shadow = v[3], corner = v[4], reach = v[5], floor = v[6], exposure = v[7], contrast = v[8], colour = v[9], warm = v[10], pale = v.Length > 11 ? v[11] : 0, metal = v.Length > 12 ? v[12] : 0, paint = v.Length > 13 ? v[13] : 0 });
                        // Espera pela fotografia nova da sala, que os metais refletem.
                        yield return new WaitForSeconds(0.6f);
                        for (int i = 0; i < 100 && !m.Reflected; i++) yield return null;
                        m.Look(new Vector3(-6, 1, 0), 5.5f, 20, 14);
                        yield return Shot("luz-" + half[0].Trim() + "-braco");
                        m.Look(spots[1], 2.4f, 200, 24);
                        yield return Shot("luz-" + half[0].Trim() + "-sombra");
                        m.Look();
                        yield return Shot("luz-" + half[0].Trim() + "-geral");
                        // De dentro, a olhar um pouco para cima: as lâmpadas do teto.
                        m.Look(new Vector3(-12, 4.5f, 24), 16, 20, -6);
                        yield return Shot("luz-" + half[0].Trim() + "-teto");
                    }
                    m.Light.Set(before);
                }
                var store = LineShow.Bounds(show.Store);
                m.Look(store.center - LineMap.Stage, 16, 12, 24);
                yield return Shot("armazem");
                m.Look();
            }

            Debug.Log($"[Linha] Ensaio: {(wrong == 0 ? "passou" : "FALHOU")}, {wrong} erros");
            Application.Quit(wrong == 0 ? 0 : 1);
        }

        static string Where(Transform t)
        {
            string s = t.name;
            for (int i = 0; i < 3 && t.parent; i++) { t = t.parent; s = t.name + "/" + s; }
            return s;
        }
    }
}
