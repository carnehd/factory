using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Value = Factory.SorterRules.Value;

namespace Factory
{
    /// <summary>
    /// Regras do separador feitas no chão: arrasta-se uma peça que vem a chegar até uma das saídas, e escolhe-se num menu pequeno o que vai para lá.
    /// O que já vai para lá aparece escolhido, e outro clique tira-o. As regras são as mesmas da página.
    /// </summary>
    public sealed partial class Hud
    {
        /// <summary>O que se está a arrastar: uma peça do tapete, ou uma coisa que já estava numa saída.</summary>
        sealed class SortPull
        {
            public Sorter k;
            public PartItem item;
            public PartShape shape;
            /// <summary>Onde está a peça, e por onde ela passa até à mesa.</summary>
            public Vector3 at;
            public readonly List<Vector3> path = new List<Vector3>();
            /// <summary>Já se arrastou o bastante para não ser um clique.</summary>
            public bool live;
            /// <summary>A saída para onde aponta, ou -1.</summary>
            public int way = -1;
            public Vector2 mouse;
        }

        SortPull pull, drop;
        VisualElement sortLayer, sortDrop, sortDropMark;
        /// <summary>De que lado da saída está o menu, ou -1 se ainda não se escolheu.</summary>
        int sortDropSide;
        readonly List<Sorter> sorters = new List<Sorter>();
        int sortersAt = -1;
        bool sortDrawn;
        void BuildSortDrag()
        {
            sortLayer = Ui.Box("layer");
            sortLayer.name = "sort-layer";
            sortLayer.generateVisualContent += DrawSort;
            factoryUi.Add(sortLayer);
        }

        // ---------- Pegar numa peça ----------

        /// <summary>Está a arrastar-se uma peça para uma saída.</summary>
        internal bool Sorts => pull != null && pull.live;
        /// <summary>Com uma seta no ecrã, o que está por baixo do rato não se acende.</summary>
        internal bool Sorting => pull != null && pull.live || drop != null;

        List<Sorter> Sorters()
        {
            if (sortersAt == game.grid.Version) return sorters;
            sortersAt = game.grid.Version;
            sorters.Clear();
            foreach (var e in game.grid.entities) if (e is Sorter k) sorters.Add(k);
            return sorters;
        }

        static Vector3 OnBelt(Vector2Int c, float up = 0.6f) => FactoryGrid.World(c) + Vector3.up * up;

        /// <summary>A peça mais perto do rato que vem a chegar a um separador. Não é preciso acertar-lhe em cheio.</summary>
        SortPull FindSort(Vector2 at, Sorter on)
        {
            var cam = game.rig.cam;
            SortPull best = null;
            float near = 1;
            foreach (var k in Sorters())
            {
                if (k.removed || FactoryGrid.Level(k.cell) != game.ViewLevel || Reach(k, at) is float far && far > 9) continue;
                void Try(PartItem i, Func<IEnumerable<Vector3>> path)
                {
                    if (i == null || !i.t) return;
                    Vector3 p = i.t.position, s = cam.WorldToScreenPoint(p);
                    if (s.z < 0.1f) return;
                    float d = ((Vector2)s - at).magnitude / Mathf.Max(1, ((Vector2)cam.WorldToScreenPoint(p + cam.transform.right * 0.55f) - (Vector2)s).magnitude);
                    if (d >= near) return;
                    near = d;
                    best = new SortPull { k = k, item = i, shape = i.Shape, at = p };
                    best.path.AddRange(path());
                }
                foreach (var i in k.Pieces) Try(i, () => new[] { OnBelt(k.cell) });
                var feeds = k.Feeds();
                for (int n = 0; n < feeds.Count; n++)
                {
                    int me = n;
                    foreach (var r in feeds[n].belt.on)
                        Try(r.item, () =>
                        {
                            var way = new List<Vector3>();
                            for (int j = feeds[me].from; j >= 0; j = feeds[j].from) way.Add(OnBelt(feeds[j].belt.cell));
                            way.Add(OnBelt(k.cell));
                            return way;
                        });
                }
            }
            // Sem nenhuma peça por perto, arrasta-se da própria máquina, e escolhe-se depois uma das que já passaram.
            if (best == null && on != null && !on.removed) best = new SortPull { k = on, at = OnBelt(on.cell) };
            return best;
        }

        /// <summary>A quantas células da mesa está o rato.</summary>
        float Reach(Sorter k, Vector2 at) => Under(k, at) is Vector3 p ? (p - FactoryGrid.World(k.cell)).magnitude : 99;

        /// <summary>O sítio debaixo do rato, à altura dos tapetes desta máquina.</summary>
        Vector3? Under(Sorter k, Vector2 at)
        {
            var ray = game.rig.cam.ScreenPointToRay(at);
            float d = (FactoryGrid.World(k.cell).y + BeltPath.Top - ray.origin.y) / ray.direction.y;
            if (float.IsNaN(d) || d <= 0) return null;
            var p = ray.GetPoint(d);
            p.y = FactoryGrid.World(k.cell).y;
            return p;
        }

        internal bool GrabSort(Vector2 at, Sorter on)
        {
            CloseSortDrop();
            pull = FindSort(at, on);
            return pull != null;
        }

        /// <summary>Segue o rato. Falso se já não se está a arrastar nada.</summary>
        internal bool PullSort(Vector2 at)
        {
            if (pull == null) return false;
            if (pull.k.removed) { StopSort(); return false; }
            if (!pull.live) { pull.live = true; ShowCard(null); }
            Aim(at);
            return true;
        }

        internal void LetSort(Vector2 at)
        {
            if (!Sorts) return;
            Aim(at);
            var p = pull;
            pull = null;
            if (p.way < 0) return;
            drop = p;
            FillSortDrop();
        }

        /// <summary>Larga o que se está a arrastar, ou fecha o menu pequeno. Falso se não havia nada.</summary>
        internal bool StopSort()
        {
            bool any = pull != null && pull.live || drop != null;
            pull = null;
            CloseSortDrop();
            return any;
        }

        /// <summary>O que se diz com o rato por cima de uma peça que vem a chegar, ou da máquina.</summary>
        internal string SortHint(Vector2 at, Entity over) =>
            over is not (Sorter or Belt) || FindSort(at, over as Sorter) is not SortPull p ? ""
            : p.item != null ? "Arrasta a peça para uma saída do separador" : "Arrasta para uma saída e escolhe o que vai para lá";

        void Aim(Vector2 at)
        {
            var p = pull;
            p.mouse = at;
            if (p.item != null && p.item.t) p.at = p.item.t.position;
            p.way = WayAt(p.k, at);
        }

        /// <summary>A saída para onde o rato aponta: o lado da mesa em que está.</summary>
        int WayAt(Sorter k, Vector2 at)
        {
            if (Under(k, at) is not Vector3 q) return -1;
            q -= FactoryGrid.World(k.cell);
            float ahead = Vector3.Dot(q, Dir.World(k.rot)), side = Vector3.Dot(q, Dir.World(k.rot + 1 & 3));
            if (Mathf.Max(Mathf.Abs(ahead), Mathf.Abs(side)) is < 0.5f or > 9) return -1;
            return ahead >= Mathf.Abs(side) ? Sorter.Front : Mathf.Abs(side) <= -ahead ? -1 : side > 0 ? Sorter.Right : Sorter.Left;
        }

        Vector2 Panelled(Vector2 at) => RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(at.x, Screen.height - at.y));

        // ---------- A cada imagem ----------

        void TickSortDrag()
        {
            if (root.panel == null) return;
            bool free = opened == Window.None && !PageOpen && !MenuOpen && !Game.AtMenu && !game.workshop.IsOpen && !game.showroom.IsOpen && !game.Walking && game.build.Mode == BuildMode.Select;
            var mouse = Mouse.current;
            if (!free || drop != null && drop.k.removed || pull != null && pull.k.removed) StopSort();
            // Um clique fora fecha o menu.
            if (sortDrop != null && mouse != null && mouse.leftButton.wasPressedThisFrame && !sortDrop.worldBound.Contains(Panelled(mouse.position.ReadValue()))) CloseSortDrop();
            PlaceSortDrop();
            bool draw = pull != null && pull.live || drop != null;
            if (draw || sortDrawn) sortLayer.MarkDirtyRepaint();
            sortDrawn = draw;
        }

        // ---------- Mudar as regras ----------

        void SetRest(Sorter k, int way)
        {
            k.rules.rest = way;
            SortSet(k, way);
        }

        void SetSort(Sorter k, int way, SortField f, Value v, PartShape piece)
        {
            if (!k.rules.Send(way, f, v, piece)) { Toast($"Este separador já tem {SorterRules.Most} regras. Tira uma, ou junta-as em Regras.", true); return; }
            SortSet(k, way);
        }

        void SortSet(Sorter k, int way)
        {
            k.Changed();
            CloseSortDrop();
            if (!k.Fitted(way)) Toast($"Falta um tapete na saída {Sorter.Sides[way]}.", true);
        }

        /// <summary>O lado de um quadrado de uma célula no ecrã, neste sítio.</summary>
        float CellOnScreen(Vector3 p) => InFront(p) ? (OnScreen(p + game.rig.cam.transform.right) - OnScreen(p)).magnitude : 0;

        /// <summary>Para onde aponta esta saída no ecrã, em graus, a contar de cima.</summary>
        float Turned(Sorter k, int way)
        {
            var d = OnScreen(OnBelt(k.OutCell(way))) - OnScreen(OnBelt(k.cell));
            return Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg;
        }

        /// <summary>Um material: uma palete dele, para não parecer uma peça só.</summary>
        VisualElement Heap(Substance of) => thumbs.Load(Feeder.Fit(new RawKind(RawForm.Cubo, of)));

        static string Many(string form) => form switch
        {
            "Cubo" => "Cubos", "Placa" => "Placas", "Barra" => "Barras", "Cilindro" => "Cilindros", "Disco" => "Discos", "Varão" => "Varões", "Rampa" => "Rampas", _ => "Outras formas"
        };

        // ---------- O menu pequeno ----------

        void CloseSortDrop()
        {
            sortDrop?.RemoveFromHierarchy();
            (sortDrop, sortDropMark, drop) = (null, null, null);
        }

        /// <summary>«Cubo de ferro, 100 cm»: o nome, e as medidas quando ele não as diz.</summary>
        string Told(PartShape s)
        {
            string name = game.orders.NameFor(s) ?? NameOf(s);
            if (name.Contains("×")) return name;
            string N(float v) => Mathf.RoundToInt(v * 100).ToString();
            string x = N(s.size.x), y = N(s.size.y), z = N(s.size.z);
            return name + ", " + (x == y && y == z ? x : $"{x} × {z} × {y}") + " cm";
        }

        void FillSortDrop()
        {
            var d = drop;
            CloseSortDrop();
            (drop, sortDropSide) = (d, -1);
            var box = sortDrop = new VisualElement { name = "sortdrop", pickingMode = PickingMode.Position };
            Place(box, width: 430);
            (box.style.backgroundColor, box.style.color, box.style.visibility) = (SortBack, Words, Visibility.Hidden);
            (box.style.paddingLeft, box.style.paddingRight, box.style.paddingTop, box.style.paddingBottom) = (17, 17, 14, 8);
            Border(box, 3, Gold);
            Round(box, 12);
            root.Insert(root.IndexOf(factoryUi) + 1, box);

            var top = Line();
            top.style.marginBottom = 12;
            top.Add(sortDropMark = WayMark(d.way));
            var title = Bold("O que vai para aqui?", 32);
            (title.style.flexGrow, title.style.marginLeft) = (1, 12);
            top.Add(title);
            var shut = Tap("sortdrop-close", CloseSortDrop, Color.clear, SlabOver, 8);
            (shut.style.width, shut.style.height) = (40, 40);
            shut.Add(Mark("x", 22));
            top.Add(shut);
            box.Add(top);

            // O que já vai para aqui tira-se com outro clique.
            void Pick(string name, VisualElement pic, string text, string small, SortField f, Value v)
            {
                bool on = d.k.rules.Goes(d.way).Any(g => g.value != null && g.field == f && g.value.key == v.key);
                Row(name, pic, text, on ? "Já vem para aqui. Clica para tirar" : small, on, () =>
                {
                    if (!on) { SetSort(d.k, d.way, f, v, d.shape); return; }
                    d.k.rules.Drop(f, v.key, f == SortField.Peça ? d.shape : null);
                    SortSet(d.k, d.k.rules.rest);
                });
            }
            void Row(string name, VisualElement pic, string text, string small, bool on, Action click)
            {
                var r = Tap(name, click, on ? SortLit : SortRow, SortLit, 9);
                (r.style.height, r.style.marginBottom, r.style.justifyContent, r.style.paddingLeft, r.style.paddingRight) = (74, 8, Justify.FlexStart, 8, 12);
                Border(r, 2, on ? Gold : Color.clear);
                r.RegisterCallback<PointerEnterEvent>(_ => Border(r, 2, Gold));
                r.RegisterCallback<PointerLeaveEvent>(_ => Border(r, 2, on ? Gold : Color.clear));
                if (on) r.AddToClassList("on");
                var tile = Ui.Box();
                (tile.style.width, tile.style.height, tile.style.alignItems, tile.style.justifyContent, tile.style.marginRight, tile.style.backgroundColor) = (72, 56, Align.Center, Justify.Center, 14, Inset);
                Round(tile, 7);
                tile.Add(pic);
                r.Add(tile);
                var say = Ui.Box();
                say.style.flexGrow = 1;
                say.style.flexShrink = 1;
                say.Add(Cut(Bold(text, 28)));
                say.Add(Cut(Say(small, 18, Faint)));
                r.Add(say);
                if (on) r.Add(Mark("check", 24));
                box.Add(r);
            }

            if (d.shape == null) Pieces(box, d);
            else
            {
                var s = d.shape;
                string text = ShapeText.Of(s);
                // Uma peça de uma máquina do jogador guarda-se por ela: se a máquina mudar, a regra acompanha.
                var known = SortPieces.All(d.k).Find(p => p.text == text) ?? SortPieces.All(d.k).Find(p => BufferRack.Same(p.shape, s));
                var one = known?.Value ?? new Value { key = "s:" + text, name = game.orders.NameFor(s) ?? NameOf(s), shape = text };
                Pick("sortdrop-piece", Sized(PieceImage(s), 80, 64), "Só esta peça", Told(s), SortField.Peça, one);
                foreach (var of in s.bodies.Select(b => b.substance).Distinct().Take(2))
                    Pick("sortdrop-material-" + of, Sized(Heap(of), 80, 64), "Tudo de " + of.ToString().ToLower(), "Qualquer forma", SortField.Material, new Value { key = ((int)of).ToString() });
                string form = SortRead.Of(s).form;
                var like = new Value { key = form };
                Pick("sortdrop-form", Mini(SortField.Forma, like, 80, 64), (form is "Placa" or "Barra" or "Rampa" or SortRead.Other ? "Todas as " : "Todos os ") + Many(form).ToLower(), "Qualquer material", SortField.Forma, like);
            }
            Row("sortdrop-rest", new Icon("more", 34), "Tudo o resto", d.k.rules.rest == d.way ? "Já vem para aqui" : "O que não tem lado escolhido", d.k.rules.rest == d.way, () => SetRest(d.k, d.way));
        }

        /// <summary>Quem arrastou da máquina escolhe primeiro a peça, entre as que já passaram.</summary>
        void Pieces(VisualElement box, SortPull d)
        {
            var all = d.k.seen.Select(p => p.shape).Reverse().ToList();
            bool passed = all.Count > 0;
            if (!passed) all = SortPieces.All(d.k).ConvertAll(p => p.shape);
            var t = Say(all.Count == 0 ? "Ainda não passou aqui nenhuma peça." : passed ? "Escolhe uma peça que já passou:" : "Escolhe uma peça tua:", 20, Faint);
            t.style.marginBottom = 8;
            box.Add(t);
            var grid = Ui.Box();
            (grid.style.flexDirection, grid.style.flexWrap, grid.style.marginBottom) = (FlexDirection.Row, Wrap.Wrap, 2);
            for (int i = 0; i < all.Count && i < 12; i++)
            {
                var s = all[i];
                var b = Tap("sortdrop-pick-" + i, () => { d.shape = s; FillSortDrop(); }, SortRow, SortLit, 8);
                (b.style.width, b.style.height, b.style.marginBottom, b.style.marginRight, b.tooltip) = (90, 74, 8, i % 4 == 3 ? 0 : 8, Told(s));
                b.Add(Sized(PieceImage(s), 98, 80));
                grid.Add(b);
            }
            box.Add(grid);
        }

        /// <summary>Ao lado da saída, sem a tapar, e sempre dentro do ecrã.</summary>
        void PlaceSortDrop()
        {
            if (sortDrop == null) return;
            var area = factoryUi.layout;
            float w = sortDrop.layout.width, h = sortDrop.layout.height;
            if (float.IsNaN(w) || w < 1 || float.IsNaN(area.width)) return;
            Rect Round(IEnumerable<Vector3> all)
            {
                Vector2 a = Vector2.one * float.MaxValue, b = Vector2.one * float.MinValue;
                foreach (var q in all) { var s = OnScreen(q); (a, b) = (Vector2.Min(a, s), Vector2.Max(b, s)); }
                return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
            }
            // Conta só o princípio da saída: o resto do tapete pode ir pelo ecrã fora.
            Rect exit = Round(Exit(drop.k, drop.way, 2));
            float right = Mathf.Max(16, area.width - 16 - w), foot = Mathf.Max(16, area.height - 130 - h);
            Rect At(int side)
            {
                Vector2 p = side switch
                {
                    0 => new Vector2(exit.xMax + 26, exit.center.y - h / 2), 1 => new Vector2(exit.center.x - w / 2, exit.yMax + 20), 2 => new Vector2(exit.center.x - w / 2, exit.yMin - 20 - h),
                    3 => new Vector2(exit.xMin - 26 - w, exit.center.y - h / 2), 4 => new Vector2(right, foot), 5 => new Vector2(right, 16), 6 => new Vector2(16, foot), _ => new Vector2(16, 16)
                };
                return new Rect(Mathf.Clamp(p.x, 16, right), Mathf.Clamp(p.y, 16, foot), w, h);
            }
            if (sortDropSide < 0)
            {
                // O lado que menos tapa a saída, a máquina e a peça. Escolhe-se ao abrir, para o menu não saltar quando se mexe a câmara.
                var keep = new List<Rect> { exit, Round(drop.k.cells.SelectMany(c => new[] { OnBelt(c) + new Vector3(-0.5f, 0, -0.5f), OnBelt(c) + new Vector3(0.5f, 0, 0.5f), OnBelt(c) + new Vector3(-0.5f, 0, 0.5f), OnBelt(c) + new Vector3(0.5f, 0, -0.5f) })), Round(new[] { drop.at - Vector3.one * 0.3f, drop.at + Vector3.one * 0.3f }) };
                float least = float.MaxValue;
                for (int side = 0; side < 8; side++)
                {
                    var r = At(side);
                    float over = keep.Sum(o => Mathf.Max(0, Mathf.Min(o.xMax, r.xMax) - Mathf.Max(o.xMin, r.xMin)) * Mathf.Max(0, Mathf.Min(o.yMax, r.yMax) - Mathf.Max(o.yMin, r.yMin)));
                    if (over < least - 12000) (least, sortDropSide) = (over, side);
                }
            }
            var here = At(sortDropSide);
            (sortDrop.style.left, sortDrop.style.top) = (Mathf.Round(here.x), Mathf.Round(here.y));
            sortDrop.style.visibility = Visibility.Visible;
            sortDropMark[0].style.rotate = new Rotate(Turned(drop.k, drop.way));
        }

        // ---------- A seta ----------

        /// <summary>Os cantos do tapete desta saída, até quatro células.</summary>
        Vector3[] Exit(Sorter k, int way, int most = 4)
        {
            int d = k.Way(way), n = 1;
            for (var c = k.OutCell(way); n < most && game.grid[c] is Belt { climb: 0 } b && b.HasOut(d) && game.grid[c + Dir.Cell(d)] is Belt { climb: 0 }; c += Dir.Cell(d)) n++;
            Vector3 fwd = Dir.World(d), side = Dir.World(d + 1 & 3) * 0.38f, from = FactoryGrid.World(k.cell) + Vector3.up * (BeltPath.Top + 0.02f) + fwd * 0.52f, to = from + fwd * (n - 0.04f);
            return new[] { from - side, from + side, to + side, to - side };
        }

        void DrawSort(MeshGenerationContext c)
        {
            var p = pull != null && pull.live ? pull : drop;
            if (p == null || p.k.removed || !InFront(OnBelt(p.k.cell))) return;
            var g = c.painter2D;
            (g.lineJoin, g.lineCap) = (LineJoin.Round, LineCap.Round);
            var tint = p.way >= 0 ? sortColours[p.way] : Gold;
            if (p.way >= 0)
            {
                var corners = Exit(p.k, p.way);
                if (corners.All(InFront))
                {
                    g.BeginPath();
                    for (int i = 0; i < 4; i++) if (i == 0) g.MoveTo(OnScreen(corners[i])); else g.LineTo(OnScreen(corners[i]));
                    g.ClosePath();
                    (g.fillColor, g.strokeColor, g.lineWidth) = (new Color(tint.r, tint.g, tint.b, 0.42f), tint, 3);
                    g.Fill();
                    g.Stroke();
                }
            }

            var way = new List<Vector2>();
            void To(Vector3 q) { if (InFront(q)) way.Add(OnScreen(q)); }
            To(p.at);
            if (p.way < 0) way.Add(Panelled(p.mouse));
            else
            {
                foreach (var q in p.path) To(q);
                To(OnBelt(p.k.cell, 0.5f) + Dir.World(p.k.Way(p.way)) * 2);
            }
            if (way.Count < 2) return;
            // Dois pontos no mesmo sítio não têm direção.
            for (int i = way.Count - 2; i > 0; i--) if ((way[i] - way[i + 1]).magnitude < 4 || (way[i] - way[i - 1]).magnitude < 4) way.RemoveAt(i);
            float cell = Mathf.Clamp(CellOnScreen(OnBelt(p.k.cell)), 40, 170), wide = cell * 0.13f, head = cell * 0.42f;
            Vector2 tip = way[way.Count - 1], dir = tip - way[way.Count - 2];
            if (dir.magnitude < head + 2) return;
            dir.Normalize();
            var side = new Vector2(-dir.y, dir.x);
            way[way.Count - 1] = tip - dir * head * 0.9f;
            var shade = new Color(0.08f, 0.09f, 0.1f, 0.55f);
            foreach (var (colour, more) in new[] { (shade, 4f), (tint, 0f) })
            {
                g.BeginPath();
                g.MoveTo(way[0]);
                for (int i = 1; i < way.Count - 1; i++)
                {
                    Vector2 back = way[i - 1] - way[i], next = way[i + 1] - way[i];
                    float turn = Mathf.Min(cell * 0.6f, back.magnitude / 2, next.magnitude / 2);
                    g.LineTo(way[i] + back.normalized * turn);
                    g.QuadraticCurveTo(way[i], way[i] + next.normalized * turn);
                }
                g.LineTo(way[way.Count - 1]);
                (g.strokeColor, g.lineWidth) = (colour, wide + more * 2);
                g.Stroke();
                g.BeginPath();
                g.MoveTo(tip);
                g.LineTo(tip - dir * head + side * head * 0.62f);
                g.LineTo(tip - dir * head - side * head * 0.62f);
                g.ClosePath();
                (g.fillColor, g.lineWidth) = (colour, more * 2 + 3);
                g.Fill();
                g.Stroke();
            }
            g.BeginPath();
            g.Arc(way[0], wide * 0.95f, 0, 360);
            (g.fillColor, g.strokeColor, g.lineWidth) = (tint, Color.white, 3);
            g.Fill();
            g.Stroke();
        }
    }
}
