using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>
    /// Ensaio da zona do tapete realista sem ninguém a ver: Factory.exe -tapete-real -ensaio-tapete [pasta].
    /// Confirma materiais, texturas e malhas, e compara o peso do tapete novo com o do atual. Com uma pasta guarda lá
    /// uma imagem de cada vista, para rever o aspeto.
    /// </summary>
    public sealed class RealBeltCheck : MonoBehaviour
    {
        static string folder;
        int wrong;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-ensaio-tapete");
            if (i < 0) return;
            if (i + 1 < args.Length && !args[i + 1].StartsWith("-")) folder = args[i + 1];
            Application.runInBackground = true;
            DontDestroyOnLoad(new GameObject("Ensaio do tapete").AddComponent<RealBeltCheck>().gameObject);
        }

        void Fail(string what)
        {
            wrong++;
            Debug.LogError("[Tapete] " + what);
        }

        static float Far(Color a, Color b) => new Vector3(a.r - b.r, a.g - b.g, a.b - b.b).magnitude;

        /// <summary>As receitas, os números das cores, e pintar com elas: nas peças do jogo e na linha.</summary>
        IEnumerator Colours(RealBeltBench b)
        {
            // As cores antigas ficam com o número que têm nas máquinas e nas fábricas guardadas.
            string[] old = { "Vermelho", "Azul", "Amarelo", "Verde", "Branco", "Preto" };
            for (int i = 0; i < old.Length; i++) if (Paints.Name(i) != old[i] || Paints.Of(i) != FaceTag.PaintColors[i] || Paints.Id(Paints.Parts(i)) != i) Fail("a cor antiga " + old[i] + " mudou");
            int n = 0;
            foreach (int id in Paints.All())
            {
                n++;
                int tag = FaceTag.FirstPaint + id;
                if (Paints.Id(Paints.Parts(id)) != id) Fail($"a cor {id} não volta a si própria");
                if (tag is FaceTag.Bark or FaceTag.Sand || tag >= 1000) Fail($"a cor {id} cai em cima de outra etiqueta");
                var c = Paints.Of(id);
                if (!(c.r >= 0 && c.g >= 0 && c.b >= 0 && c.r <= 1 && c.g <= 1 && c.b <= 1)) Fail($"a cor {id} não existe: {c}");
            }
            if (n != Paints.Count || n != 665) Fail($"há {n} cores em vez de 665");
            // Primeiro e último número: se mudarem, o que está guardado abria com outras cores.
            if (Paints.Id(1, 1, 0, 0, 0) != 100 || Paints.Id(0, 0, 4, 4, 3) != 759 || Paints.Id(0, 0, 4, 3, 4) != 757) Fail($"os números das misturas mudaram: {Paints.Id(1, 1, 0, 0, 0)}, {Paints.Id(0, 0, 4, 4, 3)}, {Paints.Id(0, 0, 4, 3, 4)}");

            var plan = new (string, int[])[]
            {
                ("Laranja", new[] { 1, 1, 0, 0, 0 }), ("Verde", new[] { 0, 1, 1, 0, 0 }), ("Roxo", new[] { 1, 0, 1, 0, 0 }), ("Rosa", new[] { 1, 0, 0, 2, 0 }), ("Azul-claro", new[] { 0, 0, 1, 2, 0 }),
                ("Cinzento", new[] { 0, 0, 0, 1, 1 }), ("Castanho", new[] { 2, 2, 0, 0, 1 }), ("Verde-escuro", new[] { 0, 2, 2, 0, 1 }), ("Verde-lima", new[] { 0, 3, 1, 0, 0 }), ("Turquesa", new[] { 0, 1, 3, 0, 0 }),
                ("Creme", new[] { 0, 1, 0, 4, 0 }), ("Bordô", new[] { 3, 0, 0, 0, 1 }), ("Azul-marinho", new[] { 0, 0, 3, 0, 1 }), ("Cinzento-claro", new[] { 0, 0, 0, 3, 1 })
            };
            if (Paints.Known.Count != plan.Length) Fail("faltam receitas na ajuda");
            foreach (var (name, p) in plan)
            {
                int id = Paints.Id(p);
                if (Paints.Name(id) != name) Fail($"{Paints.Text(p)} dá {Paints.Name(id)} em vez de {name}");
                foreach (var (other, q) in plan) if (other != name && Far(Paints.Of(id), Paints.Of(Paints.Id(q))) < 0.1f) Fail($"{name} e {other} quase não se distinguem");
                // As proporções é que contam, não os números.
                if (Mathf.Max(p) <= 2 && Paints.Id(Array.ConvertAll(p, x => x * 2)) != id) Fail("a dobrar, " + name + " dá outra cor");
                foreach (var kind in new[] { Substance.Madeira, Substance.Ferro })
                {
                    // A ferramenta de tinta do jogo, guardada e lida, pinta com esta cor.
                    var step = JsonUtility.FromJson<ToolStep>(JsonUtility.ToJson(new ToolStep { type = ToolType.Tinta, color = id }));
                    var made = Processor.Apply(PartShape.Raw(new RawKind(RawForm.Cubo, kind)), step).main;
                    if (made.TagShare(FaceTag.FirstPaint + id) < 0.999f) Fail($"a peça de {kind} não ficou toda de {name}");
                    var m = Mats.ForShape(made);
                    if (m.Length != 1 || Far(m[0].GetColor("_BaseColor"), Paints.Of(id)) > 0.01f) Fail($"a peça de {kind} mostra outra cor em vez de {name}");
                }
            }
            if (Paints.Name(Paints.Id(1, 2, 2, 0, 0)) != "Tom de verde-escuro") Fail("o verde-azeitona chama-se " + Paints.Name(Paints.Id(1, 2, 2, 0, 0)));
            if (Paints.Id(1, 1, 1, 1, 0) != -1 || Paints.Id(0, 0, 0, 0, 0) != -1) Fail("aceita 4 cores, ou nenhuma");
            if (Paints.Id(0, 0, 0, 3, 0) != 4) Fail("só branco não dá branco");

            // Receitas guardadas num ficheiro à parte, só deste ensaio.
            string file = Path.Combine(Application.temporaryCachePath, "ensaio-tintas.json");
            File.Delete(file);
            var book = new PaintBook(file);
            if (!book.Keep(" Pôr do sol ", Paints.Id(3, 2, 0, 0, 0)) || book.Keep("  ", 1) || book.Keep("Nada", -1)) Fail("guardar receitas: aceita o que não deve");
            book.Keep("Mar", Paints.Id(0, 1, 4, 0, 0));
            book.Keep("pôr do sol", Paints.Id(4, 3, 0, 0, 0));
            book = new PaintBook(file);
            if (book.Recipes.Count != 2 || book.Recipes[0].name != "pôr do sol" || book.Recipes[0].color != Paints.Id(4, 3, 0, 0, 0)) Fail("as receitas não ficaram guardadas como deviam");
            for (int i = 0; i < 40; i++) book.Keep("Cor " + i, i % 6);
            if (book.Recipes.Count != PaintBook.Most) Fail("o limite de receitas não funciona");
            File.WriteAllText(file, "{ estragado");
            if (new PaintBook(file).Recipes.Count != 0 || !File.Exists(file + ".estragado")) Fail("um ficheiro estragado não ficou à parte");
            File.Delete(file);
            File.Delete(file + ".estragado");

            // O painel: escolher partes, os limites, passar da ajuda, e guardar.
            b.Show(true);
            var ui = b.Panel;
            ui.Use(new int[Paints.Bases]);
            for (int i = 0; i < 6; i++) ui.Add(Paints.Yellow, 1);
            ui.Add(Paints.Blue, 1);
            ui.Add(Paints.White, 1);
            ui.Add(Paints.Black, 1);
            if (string.Join("", ui.Parts) != "04110") Fail("o painel deixou passar os limites: " + string.Join("", ui.Parts));
            ui.Pick(Paints.Id(0, 1, 3, 0, 0));
            if (!ui.Keep("Teste") || ui.Book.Recipes.Count != 1) Fail("o painel não guardou a receita");

            // W, A, S e D só mexem a câmara: não saltam para a caixa do nome. Com um clique escreve-se, e o Guardar larga-a.
            var tree = Game.I.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement.panel.visualTree;
            foreach (var way in new[] { UnityEngine.UIElements.NavigationMoveEvent.Direction.Up, UnityEngine.UIElements.NavigationMoveEvent.Direction.Left, UnityEngine.UIElements.NavigationMoveEvent.Direction.Down, UnityEngine.UIElements.NavigationMoveEvent.Direction.Right, UnityEngine.UIElements.NavigationMoveEvent.Direction.Next })
            {
                using (var e = UnityEngine.UIElements.NavigationMoveEvent.GetPooled(way)) { e.target = tree; tree.SendEvent(e); }
                yield return null;
                if (tree.focusController.focusedElement != null) Fail($"a tecla {way} saltou para {tree.focusController.focusedElement}");
            }
            UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.TextField>(tree).Focus();
            yield return null;
            if (!ui.Typing) Fail("não se consegue escrever o nome da receita");
            ui.Leave();
            yield return null;
            if (ui.Typing) Fail("a caixa do nome não larga as teclas");

            // Na linha: as peças seguintes saem com a cor nova, e as que já estavam pintadas ficam como estavam.
            int step2 = 0;
            foreach (var p in new[] { new[] { 1, 0, 1, 0, 0 }, new[] { 0, 1, 3, 0, 0 }, new[] { 1, 2, 2, 0, 0 } })
            {
                ui.Use(p);
                int before = b.Colour, id = Paints.Id(p);
                if (!b.Make(ui.Parts) || b.Make(new[] { 0, 0, 0, 1, 1 })) Fail("a misturadora aceitou duas cores ao mesmo tempo, ou nenhuma");
                bool mixed = false;
                for (int i = 0; i < 4000 && !(b.Colour == id && b.Painting < 0 && Newest(b) == id); i++)
                {
                    b.Tick(0.02f);
                    if (b.Brewing >= 0 && b.Colour != before) Fail("a cabine mudou de cor antes de a mistura estar pronta");
                    foreach (var (seen, color) in b.Painted) if (Far(seen, Paints.Of(color)) > 0.01f) { Fail($"uma peça de {Paints.Name(color)} mostra outra cor"); i = 9999; break; }
                    int kinds = 0;
                    foreach (var (_, color) in b.Painted) if (color == before) kinds |= 1; else if (color == id) kinds |= 2;
                    mixed |= kinds == 3;
                    if (i % 60 == 0) yield return null;
                }
                if (Newest(b) != id) Fail("a linha não pintou de " + Paints.Name(id));
                if (!mixed) Fail("as peças já pintadas mudaram de cor com a nova");
                if (folder == null) continue;
                foreach (var view in new[] { RealBeltBench.View.Misturadora, RealBeltBench.View.Pintura, RealBeltBench.View.Geral })
                {
                    b.Look(view);
                    for (int i = 0; i < 1500 && !(b.Painting > 0.47f && b.Painting < 0.52f); i++) b.Tick(0.01f);
                    if (step2 == 1) ui.Help(false);
                    for (int i = 0; i < 4; i++) yield return null;
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"cor-{step2}-{view}.png"));
                    yield return new WaitForSeconds(0.25f);
                }
                step2++;
            }
            Debug.Log($"[Tapete] Cores: {n} possíveis, {plan.Length} com nome");
        }

        /// <summary>
        /// Com -peso-mapa: quanto demora cada imagem em três vistas, e quanto se ganha sem cada coisa. Diz também as
        /// imagens mais lentas, que são os soluços que se sentem.
        /// </summary>
        IEnumerator WeighMap(RealBeltBench b)
        {
            FrameLimit.Set(false);
            b.Show(true);
            var rp = (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            float scale = rp.renderScale, shadows = rp.shadowDistance;
            int msaa = rp.msaaSampleCount, cascades = rp.shadowCascadeCount;
            var eye = Camera.main.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            var smooth = eye.antialiasing;
            void Extras(bool on) { foreach (var r in rp.rendererDataList) if (r) foreach (var f in r.rendererFeatures) if (f) f.SetActive(on); }
            Action<bool> Part(params Transform[] all) => off => { foreach (var t in all) t.gameObject.SetActive(!off); };
            var tests = new (string name, Action<bool> set)[]
            {
                ("tudo", _ => { }), ("espelho do chão", off => b.Mirror.Set(!off)), ("sombras", off => rp.shadowDistance = off ? 0 : shadows), ("2 níveis de sombra em vez de " + cascades, off => rp.shadowCascadeCount = off ? 2 : cascades),
                ("MSAA", off => rp.msaaSampleCount = off ? 1 : msaa), ("SMAA", off => eye.antialiasing = off ? UnityEngine.Rendering.Universal.AntialiasingMode.None : smooth), ("SSAO", off => Extras(!off)), ("metade da resolução", off => rp.renderScale = off ? scale * 0.5f : scale),
                ("entrada", Part(b.Entry.t)), ("empilhadora e estante", Part(b.Truck.t, b.Rack.t)), ("tapetes", Part(b.Belt.t, b.After.t, b.Last.t, b.Exits[0].t, b.Exits[1].t, b.Exits[2].t)), ("máquina", Part(b.Saw.t)),
                ("cabine", Part(b.Booth.t)), ("misturadora", Part(b.Mixer.t)), ("tanques", Part(b.Tanks.t)), ("controlo", Part(b.Control.t)), ("armazém", Part(b.Store.t))
            };
            Debug.Log($"[Tapete] Peso a {Screen.width}x{Screen.height}; {FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude).Length} malhas à vista");
            foreach (var view in new[] { RealBeltBench.View.Entrada, RealBeltBench.View.Pintura, RealBeltBench.View.Geral, RealBeltBench.View.Estantes, RealBeltBench.View.Ferro })
            {
                b.Look(view);
                var spent = new System.Collections.Generic.List<float>[tests.Length];
                var think = new System.Collections.Generic.List<float>();
                int ticks = Time.frameCount;
                var laps = (float[])b.Laps.Clone();
                for (int turn = 0; turn < 5; turn++)
                    for (int k = 0; k < tests.Length; k++)
                    {
                        tests[k].set(true);
                        for (int i = 0; i < 5; i++) yield return null;
                        var l = spent[k] ??= new System.Collections.Generic.List<float>();
                        for (int i = 0; i < (k == 0 ? 120 : 24); i++) { yield return null; l.Add(Time.unscaledDeltaTime * 1000); if (k == 0) think.Add(b.Thinking); }
                        tests[k].set(false);
                    }
                float Share(System.Collections.Generic.List<float> l, float at) { l.Sort(); return l[Mathf.Min(l.Count - 1, (int)(l.Count * at))]; }
                string line = $"[Tapete] Peso {view}: metade das imagens até {Share(spent[0], 0.5f):0.0} ms, 99% até {Share(spent[0], 0.99f):0.0}, a pior {Share(spent[0], 1):0.0}; a linha calcula em {Share(think, 0.5f):0.00}, pior {Share(think, 1):0.00}. Ganho sem:";
                for (int k = 1; k < tests.Length; k++) line += $" {tests[k].name} {Share(spent[0], 0.5f) - Share(spent[k], 0.5f):0.0};";
                for (int k = 0; k < laps.Length; k++) laps[k] = (b.Laps[k] - laps[k]) / (Time.frameCount - ticks);
                Debug.Log(line + $" Contas por imagem: levar {laps[0]:0.00}, cortar {laps[1]:0.00}, tintas {laps[2]:0.00}, cabine {laps[3]:0.00}, pôr no sítio {laps[4]:0.00}, câmara {laps[5]:0.00}");
            }
        }

        /// <summary>Com -peso: quanto custa cada material da cabine, na vista da pintura.</summary>
        IEnumerator Weigh(RealBeltBench b)
        {
            FrameLimit.Set(false);
            b.Show(true);
            b.Look(RealBeltBench.View.Pintura);
            var groups = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<GameObject>> { ["(tudo)"] = new System.Collections.Generic.List<GameObject>() };
            foreach (var r in b.Booth.t.GetComponentsInChildren<Renderer>(true))
            {
                if (!groups.TryGetValue(r.name, out var l)) groups[r.name] = l = new System.Collections.Generic.List<GameObject>();
                l.Add(r.gameObject);
            }
            groups["(luz)"] = new System.Collections.Generic.List<GameObject> { b.Booth.t.GetComponentInChildren<Light>().gameObject };
            groups["(cabine)"] = new System.Collections.Generic.List<GameObject> { b.Booth.t.gameObject };
            var spent = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<float>>();
            for (int turn = 0; turn < 4; turn++)
                foreach (var g in groups)
                {
                    foreach (var o in g.Value) o.SetActive(false);
                    for (int i = 0; i < 4; i++) yield return null;
                    if (!spent.TryGetValue(g.Key, out var l)) spent[g.Key] = l = new System.Collections.Generic.List<float>();
                    for (int i = 0; i < 25; i++) { yield return null; l.Add(Time.unscaledDeltaTime * 1000); }
                    foreach (var o in g.Value) o.SetActive(true);
                }
            foreach (var g in spent) Debug.Log($"[Tapete] sem {g.Key}: {Quick(g.Value) - Quick(spent["(tudo)"]):+0.0;-0.0} ms de {Quick(spent["(tudo)"]):0.0}");
        }

        /// <summary>Tempo das imagens mais rápidas: é o que menos depende do que mais estiver a correr no computador.</summary>
        static float Quick(System.Collections.Generic.List<float> l)
        {
            l.Sort();
            return l[l.Count / 10];
        }

        /// <summary>
        /// A empilhadora esvazia a estante uma vez e ela volta a encher-se. A mesa nunca tem peças a mais, os barrotes nunca
        /// se tocam, e a empilhadora não entra na mesa, na estante nem nas paredes.
        /// </summary>
        IEnumerator Supply(RealBeltBench b)
        {
            int first = b.Trips;
            var body = b.Truck.t.Find("Corpo").GetComponentsInChildren<MeshFilter>();
            var corners = new System.Collections.Generic.List<Vector3>();
            foreach (var f in body)
            {
                var box = f.sharedMesh.bounds;
                foreach (float x in new[] { box.min.x, box.max.x }) foreach (float z in new[] { box.min.z, box.max.z }) corners.Add(new Vector3(x, 0, z));
            }
            // Os cantos da chapa dos garfos, que são o mais largo.
            foreach (int s in new[] { -1, 1 }) corners.Add(new Vector3(s * 0.858f, 0, RealTruck.Tip));
            bool hit = false;
            int i = 0;
            for (; i < 30000 && b.Trips < first + RealRack.Levels + 2; i++)
            {
                b.Tick(0.02f);
                if (i % 60 == 0) yield return null;
                if (b.OnTable > 6) { Fail($"há {b.OnTable} barrotes na mesa"); break; }
                float ahead = 99;
                var line = new System.Collections.Generic.List<(float front, float back)>(b.Whole);
                line.Sort((x, y) => y.front.CompareTo(x.front));
                foreach (var (front, back) in line)
                {
                    if (front > ahead - 0.05f) { Fail("dois barrotes tocam-se à entrada"); i = 99999; break; }
                    ahead = back;
                }
                foreach (var c in corners)
                {
                    Vector3 p = b.Truck.t.TransformPoint(c), e = b.Entry.t.InverseTransformPoint(p), r = b.Rack.t.InverseTransformPoint(p), w = p - RealBeltBench.Stage;
                    if (!hit && (Mathf.Abs(e.x) < 1.4f && e.z > -1.009f || Mathf.Abs(r.x) < 1.05f && r.z > 0 || w.x < -9 + RealWall.Reach || w.z > 8 - RealWall.Reach)) { hit = true; Fail($"a empilhadora bate em alguma coisa: canto {c}, na entrada {e}, na estante {r}"); }
                }
            }
            if (b.Trips < first + RealRack.Levels + 2) Fail($"a empilhadora só fez {b.Trips - first} viagens");
            if (b.Widest > 4.2f) Fail($"a entrada atrasou a linha: {b.Widest:0.0} entre barrotes");
            Debug.Log($"[Tapete] Entrada: {b.Trips - first} viagens em {i * 0.02f:0} s; maior intervalo entre barrotes {b.Widest:0.00}");
        }

        /// <summary>A câmara chega a todo o lado, e a roda aproxima o que está debaixo do rato.</summary>
        void Roams(RealBeltBench b)
        {
            var rig = Game.I.rig;
            float ground = RealBeltBench.Stage.y + BeltPath.Top;
            b.Look(RealBeltBench.View.Geral);
            var at = new Vector2(Screen.width * 0.3f, Screen.height * 0.4f);
            Vector3 Under()
            {
                // O sítio da mesa por baixo do rato, pela vista para onde a câmara vai.
                rig.ShowFrom(rig.Seen.pivot, rig.Seen.dist, -24, 34);
                var ray = rig.cam.ScreenPointToRay(at);
                return ray.GetPoint((ground - ray.origin.y) / ray.direction.y);
            }
            Vector3 before = Under();
            float far = rig.Seen.dist;
            for (int i = 0; i < 6; i++) rig.Zoom(at, 1, ground);
            if (rig.Seen.dist > far * 0.5f) Fail("a roda não aproxima");
            if ((Under() - before).magnitude > 0.02f) Fail($"ao aproximar, o sítio debaixo do rato foge {(Under() - before).magnitude:0.00}");
            for (int i = 0; i < 60; i++) rig.Zoom(at, 1, ground);
            if (rig.Seen.dist > 1) Fail("não chega perto das peças");
            foreach (var (x, z) in new[] { (1, 1), (-1, 1), (-1, -1), (1, -1) })
            {
                b.Look(RealBeltBench.View.Entrada);
                Vector3 from = rig.Seen.pivot;
                rig.Drag(new Vector2(x * 300, z * 300));
                if ((rig.Seen.pivot - from).magnitude < 1) Fail("arrastar com o rato não mexe a câmara");
            }
        }

        /// <summary>As estantes são todas iguais e cabem nas 3 x 2 células. Cada carga cabe no seu lugar e tem as peças certas.</summary>
        void Stored(RealBeltBench b)
        {
            Bounds Size(Transform t)
            {
                var all = new Bounds();
                bool any = false;
                foreach (var f in t.GetComponentsInChildren<MeshFilter>(true))
                {
                    var m = t.worldToLocalMatrix * f.transform.localToWorldMatrix;
                    foreach (var v in f.sharedMesh.vertices) { var p = m.MultiplyPoint3x4(v); if (any) all.Encapsulate(p); else all = new Bounds(p, Vector3.zero); any = true; }
                }
                return all;
            }
            var s = b.Store;
            if (s.racks.Count != 11 || s.loads.Count != 38) Fail($"há {s.racks.Count} estantes e {s.loads.Count} cargas");
            foreach (var r in s.racks)
            {
                var (x, y) = (r.GetComponentsInChildren<MeshFilter>(true), s.racks[0].GetComponentsInChildren<MeshFilter>(true));
                for (int i = 0; i < x.Length; i++) if (x[i].sharedMesh != y[i].sharedMesh) { Fail("há estantes diferentes"); break; }
            }
            var rack = Size(s.racks[0]);
            if (rack.min.x < -1.5f || rack.max.x > 1.5f || rack.min.z < -1 || rack.max.z > 1 || rack.min.y < -0.0005f) Fail($"a estante sai das células: {rack.min} a {rack.max}");
            foreach (var t in s.loads)
            {
                var l = Size(t);
                if (l.min.y < -0.0005f || l.max.y > 1.8f - 0.16f - 0.12f || Mathf.Max(-l.min.x, l.max.x) > 0.675f || Mathf.Max(-l.min.z, l.max.z) > 0.68f) Fail($"{t.name}: não cabe na estante, de {l.min} a {l.max}");
            }
            string sum = "";
            foreach (var l in RealLoad.All)
            {
                if (l.Pieces != (l.substance == "Tinta" ? 4 : 6)) Fail($"{l.form} de {l.substance}: {l.Pieces} peças");
                sum += $" {l.form} de {l.substance} {l.Triangles};";
            }
            Debug.Log($"[Tapete] Armazém: {s.racks.Count} estantes de {RealShelf.Triangles} triângulos e {s.loads.Count} cargas:{sum}");
        }

        /// <summary>Troca por todas as paredes: material certo, nada a tocar nas estantes nem nas máquinas, e o metal a refletir cada uma.</summary>
        IEnumerator Walls(RealBeltBench b)
        {
            // O que está encostado às paredes: nada pode ficar a menos do que elas saem para a sala.
            var still = new System.Collections.Generic.List<Transform>(b.Store.racks) { b.Rack.t, b.Entry.t };
            still.AddRange(b.Store.loads);
            foreach (var t in still)
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var (lo, hi) = (r.bounds.min - RealBeltBench.Stage, r.bounds.max - RealBeltBench.Stage);
                    if (lo.x < -9 + RealWall.Reach || hi.x > 19.5f - RealWall.Reach || lo.z < RealBeltBench.Room.yMin + RealWall.Reach || hi.z > 8 - RealWall.Reach) { Fail($"{t.name} toca na parede: de {lo} a {hi}"); break; }
                }
            string sum = "";
            b.Show(true);
            for (int w = 1; w <= RealBeltBench.WallNames.Length; w++)
            {
                int which = w % RealBeltBench.WallNames.Length;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                b.Walls(which);
                float call = (float)clock.Elapsed.TotalMilliseconds;
                for (int i = 0; i < 60 && !b.Reflected; i++) yield return null;
                if (!b.Reflected) Fail($"o metal não reflete a parede {RealBeltBench.WallNames[which]}");
                int shown = 0, tris = 0;
                foreach (Transform t in b.Back.parent) if (t.gameObject.activeSelf) shown++;
                if (shown != 1) Fail($"há {shown} paredes ao mesmo tempo");
                foreach (var f in b.Back.GetComponentsInChildren<MeshFilter>())
                {
                    var (mesh, m) = (f.sharedMesh, f.GetComponent<MeshRenderer>().sharedMaterial);
                    tris += (int)(mesh.GetIndexCount(0) / 3);
                    if (which == 0) continue;
                    bool bright = f.name is "WallDay" or "WallMilk";
                    if (!m || !m.shader.isSupported || m.shader.name != (bright ? "Universal Render Pipeline/Lit" : "Factory/Surface") || !m.GetTexture(bright ? "_EmissionMap" : "_Detail")) Fail($"material errado em {f.name}");
                    var (v, n) = (mesh.vertices, mesh.normals);
                    for (int i = 0; i < v.Length; i++)
                    {
                        // Na malha a sala tem 37 por 28,5, com as paredes ao fundo e à esquerda.
                        bool inWall = v[i].x < -RealBeltBench.Room.height / 2 + RealWall.Reach || v[i].z > 14.25f - RealWall.Reach;
                        if (!(v[i].sqrMagnitude < 1e4f) || Mathf.Abs(n[i].magnitude - 1) > 0.01f || v[i].y < -0.001f || !inWall) { Fail($"{f.name} da parede {RealBeltBench.WallNames[which]}: ponto errado {v[i]}"); break; }
                    }
                }
                foreach (var view in new[] { RealBeltBench.View.Paredes, RealBeltBench.View.Entrada, RealBeltBench.View.Geral })
                {
                    b.Look(view);
                    for (int i = 0; i < 4; i++) yield return null;
                    if (folder == null) continue;
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"parede-{which}-{view}.png"));
                    yield return new WaitForSeconds(0.2f);
                }
                FrameLimit.Set(false);
                var spent = new System.Collections.Generic.List<float>();
                for (int i = 0; i < 130; i++) { yield return null; if (i > 9) spent.Add(Time.unscaledDeltaTime * 1000); }
                sum += $" {RealBeltBench.WallNames[which]} {tris} triângulos, {Quick(spent):0.00} ms, troca em {call:0.0} ms;";
            }
            Debug.Log("[Tapete] Paredes na vista Geral:" + sum);
            b.Walls(1);
        }

        static int Newest(RealBeltBench b)
        {
            int last = -1;
            foreach (var (_, color) in b.Painted) last = color;
            return last;
        }

        IEnumerator Start()
        {
            for (int i = 0; i < 20; i++) yield return null;
            var b = Game.I.realBeltBench;
            if (b == null) { Fail("a zona não abriu"); Application.Quit(1); yield break; }
            if (!b.Reflected) Fail("o metal ficou sem o reflexo do pavilhão");
            if (folder != null) Directory.CreateDirectory(folder);

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-so-decoracao") >= 0)
            {
                yield return DecorCheck.Run(b, folder, Fail);
                Debug.Log($"[Tapete] Só decoração: {(wrong == 0 ? "passou" : "FALHOU")}, {wrong} erros");
                Application.Quit();
                yield break;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-so-esticar") >= 0)
            {
                yield return StretchCheck.Run(Fail);
                Debug.Log($"[Tapete] Só esticar: {(wrong == 0 ? "passou" : "FALHOU")}, {wrong} erros");
                Application.Quit();
                yield break;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-so-fora") >= 0)
            {
                yield return OutsideCheck.Run(b, folder, Fail);
                Debug.Log($"[Tapete] Só fora: {(wrong == 0 ? "passou" : "FALHOU")}, {wrong} erros");
                Application.Quit();
                yield break;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-so-rodar") >= 0)
            {
                yield return RotateCheck.Run(b, folder, Fail);
                Debug.Log($"[Tapete] Só rodar: {(wrong == 0 ? "passou" : "FALHOU")}, {wrong} erros");
                Application.Quit();
                yield break;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-so-vidro") >= 0)
            {
                yield return GlassCheck.Run(b, folder, Fail);
                Debug.Log($"[Tapete] Só vidro: {(wrong == 0 ? "passou" : "FALHOU")}, {wrong} erros");
                Application.Quit();
                yield break;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-so-visao") >= 0)
            {
                yield return VisionCheck.Run(b, folder, Fail);
                Debug.Log($"[Tapete] Só inspeção nova: {(wrong == 0 ? "passou" : "FALHOU")}, {wrong} erros");
                Application.Quit();
                yield break;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-so-prep") >= 0)
            {
                yield return PrepCheck.Run(b, folder, Fail);
                Debug.Log($"[Tapete] Só pré-processamento: {(wrong == 0 ? "passou" : "FALHOU")}, {wrong} erros");
                Application.Quit();
                yield break;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-so-garagem") >= 0)
            {
                yield return GarageCheck.Run(b, folder, Fail);
                Debug.Log($"[Tapete] Só garagem: {(wrong == 0 ? "passou" : "FALHOU")}, {wrong} erros");
                Application.Quit();
                yield break;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-so-cruzar") >= 0)
            {
                yield return CrossCheck.Run(b, folder, Fail);
                Debug.Log($"[Tapete] Só cruzar: {(wrong == 0 ? "passou" : "FALHOU")}, {wrong} erros");
                Application.Quit();
                yield break;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-so-alcance") >= 0)
            {
                yield return ReachCheck.Run(b, folder, Fail);
                Debug.Log($"[Tapete] Só alcance: {(wrong == 0 ? "passou" : "FALHOU")}, {wrong} erros");
                Application.Quit();
                yield break;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-so-brocas") >= 0)
            {
                yield return DrillCheck.Run(b, folder, Fail);
                Debug.Log($"[Tapete] Só brocas: {(wrong == 0 ? "passou" : "FALHOU")}, {wrong} erros");
                Application.Quit();
                yield break;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-so-manutencao") >= 0)
            {
                yield return ServiceCheck.Run(b, folder, Fail);
                Debug.Log($"[Tapete] Só manutenção: {(wrong == 0 ? "passou" : "FALHOU")}, {wrong} erros");
                Application.Quit();
                yield break;
            }

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-so-luz") >= 0)
            {
                yield return LightCheck.Run(b, folder, Fail);
                Debug.Log($"[Tapete] Só luz: {(wrong == 0 ? "passou" : "FALHOU")}, {wrong} erros");
                Application.Quit();
                yield break;
            }

            var all = new System.Collections.Generic.List<MeshRenderer>();
            foreach (var t in new[] { b.Store.t, b.Entry.t, b.Truck.t, b.Rack.t, b.Belt.t, b.After.t, b.Last.t, b.Booth.t, b.Mixer.t, b.Tanks.t, b.Saw.t, b.Control.t, b.Exits[0].t, b.Exits[1].t, b.Exits[2].t, b.Bake.Entry.t, b.Bake.Exit.t }) all.AddRange(t.GetComponentsInChildren<MeshRenderer>(true));
            foreach (var r in all)
            {
                if (r.name is "Luz" or "Laser" or "Ecrã" or "Névoa") continue;
                var m = r.sharedMaterial;
                bool clear = r.name is "Pane" or "Strip", wood = r.name.StartsWith("Madeira");
                if (!m || m.shader.name != (clear ? "Factory/Glass" : wood ? "Factory/Wood" : "Factory/Surface") || !m.shader.isSupported || !wood && !m.GetTexture("_Detail")) Fail("material errado em " + r.name);
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                var (v, n) = (mesh.vertices, mesh.normals);
                for (int i = 0; i < v.Length; i++)
                {
                    if (!(v[i].sqrMagnitude < 1e4f) || Mathf.Abs(n[i].magnitude - 1) > 0.01f) { Fail($"{r.name}: ponto ou normal inválidos"); break; }
                    // Só conta o que sai das células: uma peça presa a outra linha ia bater nela.
                    if (r.name != "Rolo" && b.Saw.t.parent.InverseTransformPoint(r.transform.TransformPoint(v[i])).y < -0.001f) { Fail($"{r.name}: passa do chão"); break; }
                    // A entrada ocupa 3 células de largo por 2 de comprido. Só as cabeças dos parafusos saem 1 cm.
                    if (r.transform.IsChildOf(b.Entry.t))
                    {
                        var c = b.Entry.t.InverseTransformPoint(r.transform.TransformPoint(v[i]));
                        if (Mathf.Abs(c.x) > 1.5f || Mathf.Abs(c.z) > 1.008f) { Fail($"{r.name} da entrada: sai das células em {c}"); break; }
                    }
                    // O controlo ocupa 3 células de largo por 2 de comprido. Os esquadros entram um pouco nas calhas vizinhas.
                    if (r.transform.IsChildOf(b.Control.t))
                    {
                        var c = b.Control.t.InverseTransformPoint(r.transform.TransformPoint(v[i]));
                        if (Mathf.Abs(c.x) > 1.5f || c.z < -0.56f || c.z > 1.5f) { Fail($"{r.name} do controlo: sai das células em {c}"); break; }
                    }
                    // A cabine ocupa 2 por 2 células e a misturadora 2 por 1. Só os tubos de cima é que saem.
                    if (r.transform.IsChildOf(b.Booth.t) && r.transform.parent.name is "Caixa" or "Quadro" or "Strip")
                    {
                        var c = b.Booth.t.InverseTransformPoint(r.transform.TransformPoint(v[i]));
                        if (c.x < -1.502f || c.x > (r.transform.parent.name == "Caixa" ? 0.54f : 0.502f) || Mathf.Abs(c.z) > 1.002f) { Fail($"{r.name} da cabine: sai das células em {c}"); break; }
                    }
                    if (r.transform.IsChildOf(b.Mixer.t))
                    {
                        var c = r.transform.TransformPoint(v[i]) - b.Mixer.t.parent.position;
                        if (c.x < 2.498f || c.x > 4.502f || c.z < -4.502f || c.z > -3.498f) { Fail($"{r.name} da misturadora: sai das células em {c}"); break; }
                    }
                    if (r.transform.parent.name.StartsWith("Tanque "))
                    {
                        var c = r.transform.parent.InverseTransformPoint(r.transform.TransformPoint(v[i]));
                        if (Mathf.Abs(c.x) > 0.502f || Mathf.Abs(c.z) > 0.502f) { Fail($"{r.name} do {r.transform.parent.name}: sai da célula em {c}"); break; }
                    }
                    // A máquina tem de caber nas 2 células dela, com a peça em x = 0 e o pé em x = -1.
                    if (r.transform.parent.name != "Estrutura" || !r.transform.IsChildOf(b.Saw.t)) continue;
                    var q = b.Saw.t.InverseTransformPoint(r.transform.TransformPoint(v[i]));
                    if (q.x < -1.5f || q.x > 0.501f || Mathf.Abs(q.z) > 0.5f) { Fail($"{r.name}: sai das células em {q}"); break; }
                }
            }
            Stored(b);
            Debug.Log($"[Tapete] Tapetes: {b.Belt.Triangles + b.After.Triangles} triângulos; máquina: {b.Saw.Triangles} em {b.Saw.t.GetComponentsInChildren<MeshRenderer>(true).Length} malhas");

            Debug.Log($"[Tapete] Controlo: {b.Control.Triangles} triângulos em {b.Control.t.GetComponentsInChildren<MeshRenderer>(true).Length} malhas; saídas: {b.Exits[0].Triangles * 3}");

            foreach (var (name, t, sum) in new[] { ("Entrada", b.Entry.t, b.Entry.Triangles), ("Empilhadora", b.Truck.t, b.Truck.Triangles), ("Estante", b.Rack.t, b.Rack.Triangles), ("Cabine", b.Booth.t, b.Booth.Triangles), ("Misturadora", b.Mixer.t, b.Mixer.Triangles), ("Tanques e tubos", b.Tanks.t, b.Tanks.Triangles) })
                Debug.Log($"[Tapete] {name}: {sum} triângulos em {t.GetComponentsInChildren<MeshRenderer>(true).Length} malhas");

            // Trabalha depressa até haver cortes e peças entregues nas três saídas.
            for (int i = 0; i < 6000 && (b.Cuts < 2 || Mathf.Min(b.Out) < 1); i++) { b.Tick(0.02f); if (i % 40 == 0) yield return null; }
            if (b.Cuts < 2 || Mathf.Min(b.Out) < 1) Fail($"a linha encravou: {b.Cuts} cortes; vender {b.Out[0]}, stock {b.Out[1]}, erradas {b.Out[2]}");
            if (b.Coats < 3) Fail($"só foram pintadas {b.Coats} peças");
            if (b.Booth.Missed > 0.001f) Fail($"o robô de pintar não chega: falta {b.Booth.Missed * 100:0.0} cm");
            if (b.Saw.Missed > 0.001f) Fail($"o braço não chega: falta {b.Saw.Missed * 100:0.0} cm");

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-so-empilhadoras") < 0 && Array.IndexOf(Environment.GetCommandLineArgs(), "-so-andar") < 0 && Array.IndexOf(Environment.GetCommandLineArgs(), "-so-paredes") < 0) yield return FurnaceCheck.Run(b, folder, Fail);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-so-forno") >= 0) { Debug.Log($"[Tapete] Só forno: {(wrong == 0 ? "passou" : "FALHOU")}, {wrong} erros"); Application.Quit(); yield break; }

            bool only = Array.IndexOf(Environment.GetCommandLineArgs(), "-so-empilhadoras") >= 0;
            // O resto do mapa, sem as empilhadoras nem o andar a pé, que têm ensaios à parte: assim correm ao mesmo tempo.
            bool rest = Array.IndexOf(Environment.GetCommandLineArgs(), "-so-resto") >= 0;
            if (only || !rest && Array.IndexOf(Environment.GetCommandLineArgs(), "-so-andar") < 0 && Array.IndexOf(Environment.GetCommandLineArgs(), "-so-paredes") < 0 && Array.IndexOf(Environment.GetCommandLineArgs(), "-peso-mapa") < 0) yield return DriveCheck.Run(b, folder, Fail);
            if (!rest && Array.IndexOf(Environment.GetCommandLineArgs(), "-so-paredes") < 0 && Array.IndexOf(Environment.GetCommandLineArgs(), "-peso-mapa") < 0) yield return WalkCheck.Run(b, folder, Fail);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-so-andar") >= 0) { Debug.Log($"[Tapete] Só andar: {(wrong == 0 ? "passou" : "FALHOU")}, {wrong} erros"); Application.Quit(); yield break; }
            if (only) { Debug.Log($"[Tapete] Só empilhadoras: {(wrong == 0 ? "passou" : "FALHOU")}, {wrong} erros"); Application.Quit(); yield break; }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-peso-mapa") >= 0) { yield return WeighMap(b); Application.Quit(); yield break; }
            yield return Walls(b);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-so-paredes") >= 0) { Debug.Log($"[Tapete] Só paredes: {(wrong == 0 ? "passou" : "FALHOU")}, {wrong} erros"); Application.Quit(); yield break; }
            Roams(b);
            yield return Supply(b);

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-peso") >= 0) { yield return Weigh(b); Application.Quit(); yield break; }

            foreach (bool real in new[] { true, false })
            {
                b.Show(real);
                foreach (RealBeltBench.View view in Enum.GetValues(typeof(RealBeltBench.View)))
                {
                    b.Look(view);
                    // Espera por um momento a meio do corte.
                    bool Good() => view switch
                    {
                        RealBeltBench.View.Entrada => b.OnTable == 4,
                        RealBeltBench.View.Empilhadora => b.Pulling6,
                        RealBeltBench.View.Pintura => b.Painting > 0.47f && b.Painting < 0.52f,
                        RealBeltBench.View.Controlo or RealBeltBench.View.Validação => b.Scanned > 0.4f && b.Scanned < 0.6f,
                        RealBeltBench.View.Cruzamento => b.Pushing > 0.5f && b.Pushing < 0.56f,
                        _ => b.Saw.Front > -0.02f && b.Saw.Front < 0.06f
                    };
                    for (int i = 0; i < 6000 && !Good(); i++) b.Tick(0.01f);
                    for (int i = 0; i < 4; i++) yield return null;
                    if (folder == null) continue;
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{(real ? "novo" : "atual")}-{view}.png"));
                    yield return new WaitForSeconds(0.25f);
                }
            }

            b.Show(true);
            b.Look(RealBeltBench.View.Entrada);
            for (int i = 0; i < 6000 && folder != null && !b.Pushing6; i++) b.Tick(0.01f);
            for (int i = 0; i < 4; i++) yield return null;
            if (folder != null) { ScreenCapture.CaptureScreenshot(Path.Combine(folder, "entrada-carga.png")); yield return new WaitForSeconds(0.25f); }

            // O ecrã com cada resultado.
            for (int v = 0; v < 3 && folder != null; v++)
            {
                b.Look(v == 1 ? RealBeltBench.View.Controlo : RealBeltBench.View.Validação);
                for (int i = 0; i < 4000 && (b.Control.Shown != v || b.Scanned >= 0); i++) b.Tick(0.01f);
                for (int i = 0; i < 12; i++) b.Tick(0.01f);
                for (int i = 0; i < 4; i++) yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"resultado-{v}.png"));
                yield return new WaitForSeconds(0.25f);
            }

            yield return Colours(b);

            FrameLimit.Set(false);
            foreach (var view in new[] { RealBeltBench.View.Entrada, RealBeltBench.View.Pintura, RealBeltBench.View.Controlo, RealBeltBench.View.Geral, RealBeltBench.View.Estantes, RealBeltBench.View.Madeira })
            {
                b.Look(view);
                var spent = new[] { new System.Collections.Generic.List<float>(), new System.Collections.Generic.List<float>() };
                // À vez, para o que mais estiver a correr pesar igual nos dois.
                for (int turn = 0; turn < 8; turn++)
                {
                    b.Show(turn % 2 == 1);
                    for (int i = 0; i < 8; i++) yield return null;
                    for (int i = 0; i < 60; i++) { yield return null; spent[turn % 2].Add(Time.unscaledDeltaTime * 1000); }
                }
                Debug.Log($"[Tapete] Vista {view}: atual {Quick(spent[0]):0.00} ms por imagem, novo {Quick(spent[1]):0.00}");
            }
            Debug.Log($"[Tapete] Ensaio: {(wrong == 0 ? "passou" : "FALHOU")}, {wrong} erros");
            Application.Quit(wrong == 0 ? 0 : 1);
        }
    }
}
