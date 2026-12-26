using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>A máquina de verdade dentro da página do controlo: a câmara da fábrica desenha para lá, e volta ao sítio quando se fecha.</summary>
    public sealed partial class Hud
    {
        VisualElement viewBox, viewEntry, viewBig;
        readonly VisualElement[] viewExits = new VisualElement[3];
        RenderTexture viewImage;
        /// <summary>Enquanto a câmara da fábrica desenha para a página, esta limpa o ecrã. Não desenha nada.</summary>
        Camera viewBlank;
        GameObject viewArrows;
        string viewArrowsKey;
        float viewFov;
        static readonly Color[] DestColours = { new Color(0.14f, 0.72f, 0.62f, 0.95f), new Color(0.29f, 0.61f, 0.94f, 0.95f), new Color(0.93f, 0.42f, 0.32f, 0.95f) };
        static readonly string[] ExitNames = { "Em frente", "Esquerda", "Direita" };

        VisualElement BuildView(Checker k)
        {
            viewBox = Ui.Box("ck-col", "ck-view");
            viewBox.name = "checker-view";
            var image = Ui.Box("ck-image");
            viewBox.Add(image);
            var head = Ui.Box("ck-head");
            head.Add(Ui.Text("Para onde vai cada tapete", "ck-name"));
            viewBox.Add(head);
            for (int i = 0; i < 3; i++)
            {
                int exit = i;
                viewBox.Add(viewExits[i] = LiveBox(pageLive, () => k.Dest(exit) + EndOf(k, exit).text, () => ExitCard(k, exit)));
                viewExits[i].style.position = Position.Absolute;
            }
            viewEntry = Ui.Text("Entrada", "ck-entry");
            viewBox.Add(viewEntry);
            viewBox.Add(viewBig = new VisualElement());
            viewBig.pickingMode = PickingMode.Ignore;
            (viewBig.style.position, viewBig.style.left, viewBig.style.right, viewBig.style.bottom) = (Position.Absolute, 0, 0, 0);

            var cam = game.rig.cam;
            viewFov = cam.fieldOfView;
            viewBlank = new GameObject("Fundo da página").AddComponent<Camera>();
            viewBlank.cullingMask = 0;
            viewBlank.depth = -50;
            viewBlank.clearFlags = CameraClearFlags.SolidColor;
            viewBlank.backgroundColor = new Color(0.18f, 0.22f, 0.27f);
            viewBlank.gameObject.AddComponent<UniversalAdditionalCameraData>();
            return viewBox;
        }

        void LeaveView()
        {
            var cam = game.rig.cam;
            cam.targetTexture = null;
            cam.ResetAspect();
            cam.fieldOfView = viewFov;
            if (viewImage) { viewImage.Release(); Object.Destroy(viewImage); }
            if (viewBlank) Object.Destroy(viewBlank.gameObject);
            if (viewArrows) Kit.DestroyTree(viewArrows);
            (viewImage, viewArrowsKey) = (null, null);
        }

        /// <summary>De cima e de trás: a entrada fica em baixo, e as saídas à esquerda, em frente e à direita.</summary>
        void TickView(Checker k)
        {
            if (k.removed || viewBox.panel == null) return;
            var area = viewBox.contentRect;
            if (float.IsNaN(area.width) || area.width < 20 || area.height < 20) return;
            float dots = viewBox.panel.scaledPixelsPerPoint;
            int w = Mathf.Clamp(Mathf.RoundToInt(area.width * dots), 16, 4096), h = Mathf.Clamp(Mathf.RoundToInt(area.height * dots), 16, 4096);
            var cam = game.rig.cam;
            if (!viewImage || viewImage.width != w || viewImage.height != h)
            {
                cam.targetTexture = null;
                if (viewImage) { viewImage.Release(); Object.Destroy(viewImage); }
                viewImage = new RenderTexture(w, h, 24) { antiAliasing = 4, name = "Página do controlo" };
                cam.targetTexture = viewImage;
                viewBox[0].style.backgroundImage = Background.FromRenderTexture(viewImage);
            }
            const float fov = 34, side = 4.7f, ahead = 5.2f, pitch = 52;
            float half = Mathf.Tan(fov / 2 * Mathf.Deg2Rad), dist = Mathf.Max(side / (half * w / h), ahead * Mathf.Sin(pitch * Mathf.Deg2Rad) / half);
            var q = Quaternion.Euler(pitch, k.rot * 90, 0);
            var at = FactoryGrid.World(k.cell) + Vector3.up * 0.4f - Dir.World(k.rot) * 0.3f;
            cam.fieldOfView = fov;
            cam.transform.SetPositionAndRotation(at - q * Vector3.forward * dist, q);

            Arrows(k);
            // Os cartões dos lados ficam por baixo dos tapetes deles.
            Vector2 On(Vector3 p) { var v = cam.WorldToViewportPoint(p); return new Vector2(v.x * area.width, (1 - v.y) * area.height); }
            float low = On(FactoryGrid.World(k.OutCell(Checker.Left)) + Vector3.up * 0.4f).y + 40;
            float y = Mathf.Min(low, area.height - 200);
            void Put(int exit, float left) { var s = viewExits[exit].style; if (Mathf.Abs(s.left.value.value - left) > 0.5f || Mathf.Abs(s.top.value.value - (exit == Checker.Front ? 54 : y)) > 0.5f) (s.left, s.top) = (left, exit == Checker.Front ? 54 : y); }
            Put(Checker.Left, 12);
            Put(Checker.Right, area.width - 216 - 12);
            Put(Checker.Front, area.width / 2 - 108);
            viewEntry.style.left = area.width / 2;
            viewEntry.style.display = histOpen != null ? DisplayStyle.None : DisplayStyle.Flex;
        }

        /// <summary>Duas setas pintadas em cada tapete de saída, da cor do destino.</summary>
        void Arrows(Checker k)
        {
            string key = $"{k.Dest(0)}{k.Dest(1)}{k.Dest(2)}{game.BeltsVersion}{game.grid.Version}";
            if (key == viewArrowsKey) return;
            viewArrowsKey = key;
            if (viewArrows) Kit.DestroyTree(viewArrows);
            viewArrows = new GameObject("Setas dos destinos");
            for (int exit = 0; exit < 3; exit++)
            {
                int way = k.Way(exit);
                Vector2Int c = k.OutCell(exit);
                for (int i = 0; i < 3; i++)
                {
                    // Nos lados, a primeira é no tapete da própria máquina.
                    var cell = c + Dir.Cell(way) * (exit == Checker.Front ? i : i - 1);
                    if ((exit == Checker.Front || i > 0) && !(game.grid[cell] is Belt b && b.SingleOut == way)) break;
                    var a = new Kit().Arrow(Vector3.zero, way * 90, 0.42f, Pal.Green).Build("Seta", viewArrows.transform);
                    a.transform.localPosition = FactoryGrid.World(cell) + Vector3.up * (BeltPath.Top + 0.012f);
                    foreach (var r in a.GetComponentsInChildren<MeshRenderer>()) { r.sharedMaterial = Mats.Ghost(DestColours[k.Dest(exit)]); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
                }
            }
        }

        VisualElement ExitCard(Checker k, int exit)
        {
            int now = k.Dest(exit);
            var card = Ui.Box("ck-exit", "to-" + now);
            card.name = "checker-exit-" + exit;
            var way = Ui.Box("ck-way");
            var arrow = new Icon("up", 16);
            arrow.style.rotate = new Rotate(exit == Checker.Front ? 0 : exit == Checker.Left ? -90 : 90);
            way.Add(arrow);
            way.Add(Ui.Text(ExitNames[exit]));
            card.Add(way);
            var three = Ui.Box("ck-three");
            for (int i = 0; i < 3; i++)
            {
                int to = i;
                var b = Ui.Button("", Do(() => k.Send(exit, to)), "ck-to", "is-" + to);
                b.name = $"checker-dest-{exit}-{to}";
                b.EnableInClassList("on", now == to);
                b.EnableInClassList("last", to == 2);
                b.Add(new Icon(DestIcons[to], 20));
                b.Add(Ui.Text(DestNames[to]));
                three.Add(b);
            }
            card.Add(three);
            var (bad, text) = EndOf(k, exit);
            if (text != "")
            {
                var end = Ui.Box("ck-end");
                end.name = "checker-end-" + exit;
                end.EnableInClassList("bad", bad);
                if (bad) end.Add(new Icon("warn", 14));
                end.Add(Ui.Text(text));
                card.Add(end);
            }
            return card;
        }

        /// <summary>
        /// Onde acaba a linha desta saída, e se isso não serve para o destino dela. Para o armazém ainda não há estantes para peças
        /// feitas: só se diz onde acaba, sem dizer que está mal.
        /// </summary>
        static (bool bad, string text) EndOf(Checker k, int exit)
        {
            var end = k.End(exit);
            string say = end switch { LineEnd.Camiões => "Acaba na saída dos camiões", LineEnd.Triturador => "Acaba no triturador", LineEnd.Nada => "Não acaba em lado nenhum", _ => "" };
            int to = k.Dest(exit);
            bool bad = say != "" && (to == Checker.Sell ? end != LineEnd.Camiões : to == Checker.Wrong && end != LineEnd.Triturador);
            return (bad, !bad ? say : say + (to == Checker.Sell ? ". Liga-o à saída dos camiões." : ". Liga-o a um triturador."));
        }

        /// <summary>A peça que se abriu no histórico, em baixo na vista da máquina.</summary>
        void ShowBig()
        {
            viewBig.Clear();
            var e = histOpen;
            if (e == null) return;
            var box = Ui.Box("ck-big");
            box.name = "checker-big";
            box.Add(Pic(e.kind.shape, e.kind.text));
            var words = Ui.Box("ck-words");
            words.Add(Ui.Text(e.kind.name ?? "Peça desconhecida", "ck-what"));
            words.Add(Ui.Text((e.why ?? (e.to == Checker.Sell ? $"Vendida por {Ui.Euro(e.money)}" : e.to == Checker.Stock ? "Guardada no armazém" : "Foi para o lixo")) + (e.to == Checker.Wrong && e.money > 0 ? $". Rendeu {Ui.Euro(e.money)}." : "."), "ck-said"));
            var (day, time) = InspectionLog.When(e.at);
            words.Add(Ui.Text($"Dia {day}, às {time}", "ck-how"));
            box.Add(words);
            var x = Ui.Button("", () => OpenPast(null), "ck-x");
            x.name = "checker-big-close";
            x.tooltip = "Fechar (Esc)";
            x.Add(new Icon("x", 13));
            box.Add(x);
            viewBig.Add(box);
        }
    }
}
