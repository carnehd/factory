using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Escolher e apagar com o retângulo, e tapetes que se ligam ao que se põe à frente (-parte selecionar).</summary>
    public sealed partial class AutoTest
    {
        /// <summary>Um rato que larga e volta a carregar a meio de um arrasto (-parte soltar).</summary>
        IEnumerator ShakyMouse()
        {
            var g = Game.I;
            g.simSpeed = 0;
            g.hud.ShowHelp(false);
            g.rig.LookAt(FactoryGrid.World(C(10, 4)), 26);
            yield return Wait(1);
            foreach (var e in g.grid.entities.ToArray()) if (e is Belt || e is Machine) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(90000);
            int Count() => g.grid.entities.OfType<Belt>().Count();
            void Wipe() { foreach (var b in g.grid.entities.OfType<Belt>().ToList()) g.RemoveEntity(b); }
            // Larga durante este tempo, a andar, e volta a carregar.
            IEnumerator Bounce(float seconds, Vector2 to)
            {
                down = false;
                float t = Time.realtimeSinceStartup;
                do { Send(Vector2.Lerp(at, to, 0.3f)); yield return null; } while (Time.realtimeSinceStartup - t < seconds);
                down = true;
                Send(at);
                yield return null;
            }
            IEnumerator Lay(System.Func<IEnumerator> middle)
            {
                g.build.SetMode(BuildMode.Belt);
                yield return MoveTo(ScreenOf(C(6, 2)));
                yield return Press(true);
                yield return MoveTo(ScreenOf(C(10, 2)), 12);
                yield return middle();
                yield return MoveTo(ScreenOf(C(13, 6)), 12);
                yield return Press(false);
            }
            bool Whole() => Count() == 12 && g.grid[C(13, 2)] is Belt && g.grid[C(13, 6)] is Belt && g.grid[C(6, 2)] is Belt a && a.outs == 1 << Dir.From(Vector2Int.right);

            // Sem a correção, o ensaio tem de apanhar o defeito.
            yield return Lay(() => Bounce(0.03f, ScreenOf(C(11, 4))));
            yield return Wait(0.2f);
            Check(Count() > 0 && !Whole(), $"sem a correção, uma largada falsa parte o tapete ({Count()} células)");
            Wipe();
            SteadyMouse.withFake = true;
            int before = SteadyMouse.Ignored;
            yield return Lay(() => Bounce(0.03f, ScreenOf(C(11, 4))));
            Check(Count() == 0, "logo depois de largar ainda espera um instante");
            yield return Wait(0.25f);
            Check(Whole() && SteadyMouse.Ignored == before + 1, $"com ela, o tapete sai inteiro ({Count()} de 12 células)");
            Wipe();
            yield return Lay(() => Bounce(0.08f, ScreenOf(C(11, 4))));
            yield return Wait(0.25f);
            Check(Whole(), $"e também com uma largada mais comprida ({Count()} de 12 células)");
            Wipe();
            IEnumerator Fast() { down = false; Send(at); down = true; Send(at); yield return null; }
            yield return Lay(Fast);
            yield return Wait(0.25f);
            Check(Whole(), $"largar e carregar dentro da mesma imagem também não parte ({Count()} de 12 células)");
            Wipe();

            // Largar a sério acaba onde se largou, mesmo que o rato continue a andar.
            g.build.SetMode(BuildMode.Belt);
            yield return MoveTo(ScreenOf(C(6, 2)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(10, 2)), 12);
            down = false;
            Send(at);
            yield return null;
            for (int i = 0; i < 30; i++) { Send(Vector2.Lerp(at, ScreenOf(C(14, 5)), 0.2f)); yield return new WaitForSecondsRealtime(0.01f); }
            Check(Count() == 5 && g.grid[C(10, 2)] is Belt, $"largar a sério acaba onde se largou ({Count()} de 5 células)");
            yield return Wait(0.1f);
            Check((mouse.position.ReadValue() - at).magnitude < 1.5f && !mouse.leftButton.isPressed, "e o ponteiro volta logo ao sítio");
            Wipe();

            // Um clique sem arrastar não espera, e dois seguidos são dois.
            g.build.SetMode(BuildMode.Belt);
            yield return Click(ScreenOf(C(8, 4)));
            Check(Count() == 1, "um clique responde logo");
            yield return Click(ScreenOf(C(9, 5)));
            Check(Count() == 2, "e dois cliques seguidos são dois");
            Wipe();

            // Um clique que treme é um só: a estrela de uma máquina não se liga e desliga logo a seguir.
            g.build.SetMode(BuildMode.Select);
            yield return ClickUi("bar-machines");
            yield return Wait(0.3f);
            yield return ClickUi("add-machine");
            yield return Wait(0.6f);
            foreach (bool on in new[] { !g.favourites.Has(g.library.items[0].id), g.favourites.Has(g.library.items[0].id) })
            {
                yield return MoveTo(ScreenOf(Root.Q("page-star-machine-0")));
                int had = SteadyMouse.Ignored;
                foreach (bool press in new[] { true, false, true, false }) { down = press; Send(at); }
                yield return Wait(0.5f);
                Check(g.favourites.Has(g.library.items[0].id) == on && SteadyMouse.Ignored == had + 1, "um clique que treme na estrela conta uma vez: " + (on ? "liga" : "desliga"));
            }
            yield return ClickUi("window-close");
            yield return Wait(0.3f);

            // Comprar espaço: uma só área, do princípio ao fim.
            g.rig.LookAt(FactoryGrid.World(C(22, 8)), 34);
            yield return ClickUi("bar-space");
            yield return Wait(0.4f);
            var all = FactoryGrid.Bounds(0);
            g.build.SetMode(BuildMode.Space);
            yield return Wait(0.2f);
            yield return MoveTo(ScreenOf(C(all.xMax, 4)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(all.xMax + 1, 6)), 8);
            yield return Bounce(0.05f, ScreenOf(C(all.xMax + 1, 7)));
            yield return MoveTo(ScreenOf(C(all.xMax + 2, 9)), 8);
            yield return Press(false);
            yield return Wait(0.25f);
            Check(g.build.Zone is RectInt z && z.width == 3 && z.height == 6, $"a área a comprar não se parte a meio ({g.build.Zone})");
            Shot("espaco");
            yield return Wait(0.2f);
            g.build.SetMode(BuildMode.Select);
            SteadyMouse.withFake = false;
        }

        /// <summary>O céu e as janelas com os sete tipos de parede (-parte ceu).</summary>
        IEnumerator SkyLooks()
        {
            var g = Game.I;
            g.hud.ShowHelp(false);
            g.simSpeed = 1;
            float Blue(Color c) => c.b - c.r;
            Color At(Texture2D t, Vector3 p) { var s = g.rig.cam.WorldToScreenPoint(p); return t.GetPixel((int)s.x, (int)s.y); }
            float back = FactoryGrid.IndoorBounds.yMax - 0.5f;
            for (int kind = 0; kind < Hangar.Kinds.Length; kind++)
            {
                g.SetWalls(kind);
                g.rig.LookAt(new Vector3(6, 2.5f, back - 1), 13, -18, 12);
                yield return Wait(0.9f);
                yield return new WaitForEndOfFrame();
                var t = ScreenCapture.CaptureScreenshotAsTexture();
                // Um ponto de cada vão, a fugir dos caixilhos, e a parede por baixo.
                float y = kind == 2 ? 3.75f : kind == 5 ? 4.3f : kind == 6 ? 3.45f : 4.1f;
                var b = FactoryGrid.IndoorBounds;
                int seen = 0, tried = 0;
                for (float x = 2; x < 11; x += 0.37f) { tried++; if (Blue(At(t, new Vector3(x, y, back + 0.05f))) > 0.06f) seen++; }
                float wall = 0;
                for (float x = 2; x < 11; x += 0.37f) wall = Mathf.Max(wall, Blue(At(t, new Vector3(x, 2, back))));
                Check(seen > tried * (kind == 6 ? 0.3f : 0.5f), $"{Hangar.Kinds[kind]}: vê-se o céu azul pelas janelas ({seen} de {tried})");
                Destroy(t);
                Shot("parede_" + kind);
                yield return Wait(0.3f);
            }
            g.SetWalls(2);
            g.rig.FitFactory();
            g.rig.LookAt(new Vector3(8, 0, 3), 46, -10, 47);
            yield return Wait(1);
            Check(g.rig.cam.clearFlags == CameraClearFlags.Skybox, "há céu à volta da fábrica");
            Shot("de_cima");
            yield return Wait(0.3f);
            Dev.GameCheck.SetMoney(200000);
            g.LayFloor(0, FloorPlan.Area(0), 1);
            g.rig.LookAt(new Vector3(6, 0, 6), 18, -20, 24);
            yield return Wait(1);
            Shot("chao_polido");
            yield return Wait(0.3f);
            g.StartWalking();
            yield return Wait(1);
            Shot("a_pe");
            yield return Wait(0.3f);
            g.StopWalking();
            yield return Wait(0.3f);
            g.OpenWorkshop(g.library.items[0]);
            yield return Wait(1);
            Check(g.rig.cam.clearFlags == CameraClearFlags.SolidColor, "a Oficina fica com o fundo de sempre");
            Shot("oficina");
            yield return Wait(0.3f);
        }

        /// <summary>Arrastar tapetes dá sempre uma reta ou um L, ande o rato por onde andar (-parte reta).</summary>
        IEnumerator StraightClicks()
        {
            var g = Game.I;
            g.simSpeed = 0;
            g.hud.ShowHelp(false);
            g.rig.LookAt(FactoryGrid.World(C(10, 4)), 26);
            yield return Wait(1);
            foreach (var e in g.grid.entities.ToArray()) if (e is Belt || e is Machine) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(50000);
            IEnumerator Try(string what, Vector2Int[] mouse, params Vector2Int[] corners)
            {
                g.build.SetMode(BuildMode.Belt);
                yield return DragCells(mouse);
                yield return Wait(0.1f);
                var want = new System.Collections.Generic.List<Vector2Int> { corners[0] };
                for (int i = 1; i < corners.Length; i++)
                    while (want[want.Count - 1] != corners[i])
                    {
                        var d = corners[i] - want[want.Count - 1];
                        want.Add(want[want.Count - 1] + new Vector2Int(System.Math.Sign(d.x), System.Math.Sign(d.y)));
                    }
                var got = g.grid.entities.OfType<Belt>().ToList();
                bool follows = Enumerable.Range(0, want.Count - 1).All(i => g.grid[want[i]] is Belt b && b.outs == 1 << Dir.From(want[i + 1] - want[i]));
                Check(got.Count == want.Count && want.All(c => g.grid[c] is Belt) && follows, $"{what} ({got.Count} de {want.Count} células)");
                Shot("reta");
                yield return Wait(0.1f);
                g.build.SetMode(BuildMode.Select);
                foreach (var b in got) g.RemoveEntity(b);
            }
            yield return Try("a direito, com o rato a desviar-se pelo meio, fica uma reta", new[] { C(6, 4), C(8, 4), C(9, 6), C(12, 2), C(14, 4) }, C(6, 4), C(14, 4));
            yield return Try("na outra direção também", new[] { C(8, 1), C(8, 3), C(10, 5), C(8, 7) }, C(8, 1), C(8, 7));
            yield return Try("mudar de linha e de coluna dá um L", new[] { C(6, 2), C(12, 2), C(12, 6) }, C(6, 2), C(12, 2), C(12, 6));
            yield return Try("em escada continua a ser um só L", new[] { C(6, 2), C(8, 2), C(8, 4), C(10, 4), C(10, 6), C(13, 6) }, C(6, 2), C(13, 2), C(13, 6));
            yield return Try("se arrancar para cima, o L começa para cima", new[] { C(6, 2), C(6, 5), C(12, 5) }, C(6, 2), C(6, 5), C(12, 5));
            yield return Try("para trás também", new[] { C(13, 6), C(9, 6), C(7, 3) }, C(13, 6), C(7, 6), C(7, 3));
            yield return Try("voltar à coluna do início deixa virar o L", new[] { C(6, 2), C(10, 2), C(10, 5), C(6, 5), C(11, 5) }, C(6, 2), C(6, 5), C(11, 5));
            yield return Try("dar a volta em U acaba numa reta", new[] { C(6, 2), C(6, 6), C(12, 6), C(12, 2) }, C(6, 2), C(12, 2));
        }

        IEnumerator SelectClicks()
        {
            var g = Game.I;
            void Clean()
            {
                foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
                typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 50000);
                (g.build.BeltWide, g.build.BeltLevel) = (1, 0);
            }
            Belt At(int x, int z) => g.grid[C(x, z)] as Belt;
            Clean();
            g.simSpeed = 0;
            g.rig.LookAt(new Vector3(10, 0.8f, 3.5f), 19, 0, 58);
            yield return Wait(1);

            // Três tapetes paralelos, e um à frente deles, na perpendicular.
            g.build.SetMode(BuildMode.Belt);
            foreach (int x in new[] { 8, 10, 12 }) yield return DragCells(C(x, 2), C(x, 5));
            Check(new[] { 8, 10, 12 }.All(x => At(x, 5).outs == 0), "três tapetes paralelos, sem nada à frente");
            // E um que passa ao lado, outro que se afasta.
            yield return DragCells(C(14, 5), C(14, 2));
            int money = g.Money;
            yield return MoveTo(ScreenOf(C(6, 6)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(16, 6)), 12);
            yield return Wait(0.2f);
            Shot("sel_ligar");
            yield return Wait(0.2f);
            yield return Press(false);
            yield return null;
            Check(new[] { 8, 10, 12 }.All(x => At(x, 5).outs == 1 && At(x, 6).Ins == 3), "o tapete posto à frente fica ligado aos três: " + string.Join(" ", new[] { 8, 10, 12 }.Select(x => At(x, 5).outs)));
            Check(At(14, 5).outs == 4 && At(14, 2).outs == 0 && At(14, 6).outs == 2, "e não liga o que anda para o outro lado");
            Check(money - g.Money == 11 * Balance.BeltPrice(g.build.Kind), $"só se paga o tapete novo ({money - g.Money} €)");
            yield return Wait(0.3f);
            Shot("sel_ligados");
            yield return Wait(0.2f);
            // As peças passam mesmo.
            g.RemoveThings(new Entity[] { At(10, 6) });
            Check(At(10, 5).outs == 0 && At(8, 5).outs == 1, "sem ele, voltam a acabar ali");
            Clean();
            // Para todos os lados, com um a direito e largos.
            int fine = 0;
            for (int d = 0; d < 4; d++)
            for (int wide = 1; wide <= 3; wide++)
            {
                Clean();
                Vector2Int f = Dir.Cell(d), s = Dir.Cell(d + 1), mid = C(11, 7);
                g.build.BeltWide = wide;
                foreach (int k in wide == 1 ? new[] { -1, 0, 1 } : new[] { 0 }) g.PlaceBelts(Enumerable.Range(0, 4).Select(i => mid + s * k - f * (4 - i)).ToList());
                var ends = g.grid.entities.OfType<Belt>().Where(b => g.grid[b.cell + f] == null).ToList();
                g.build.BeltWide = 1;
                g.PlaceBelts(Enumerable.Range(-4, 9).Select(i => mid + s * i).ToList());
                if (ends.Count == 3 - (wide == 2 ? 1 : 0) && ends.All(b => b.HasOut(d)) && ends.All(b => ((g.grid[b.cell + f] as Belt).Ins >> d & 1) != 0)) fine++;
                else Debug.Log($"[Jogo] direção {d}, largura {wide}: {ends.Count} pontas, saídas {string.Join(" ", ends.Select(b => b.outs))}");
            }
            Check(fine == 12, $"ligam para os quatro lados, simples e largos ({fine} de 12)");

            // Escolher com o retângulo.
            Clean();
            g.build.SetMode(BuildMode.Belt);
            foreach (int x in new[] { 8, 10, 12 }) yield return DragCells(C(x, 3), C(x, 7));
            g.build.SetMode(BuildMode.Select);
            GameObject Marks() => g.build.BoxMark;
            foreach (var (from, to) in new[] { (C(7, 4), C(11, 6)), (C(11, 6), C(7, 4)), (C(7, 6), C(11, 4)) })
            {
                yield return MoveTo(ScreenOf(from));
                yield return Press(true);
                // A mão dá voltas pelo caminho: conta só onde se começou e onde se está.
                yield return MoveTo(ScreenOf(C(13, 9)), 10);
                yield return MoveTo(ScreenOf(to), 10);
                yield return null;
                int cells = Marks().activeSelf ? Marks().GetComponent<MeshFilter>().sharedMesh.vertexCount / 4 : 0;
                Check(cells == 15 - 6, $"as células do retângulo ficam marcadas no chão ({cells} livres de 15)");
                if (from == C(7, 4)) { yield return Wait(0.2f); Shot("sel_escolher"); yield return Wait(0.2f); }
                yield return Press(false);
                yield return null;
                Check(g.build.Selected.Count == 6 && !Marks().activeSelf, $"fica escolhido o que lá está dentro ({g.build.Selected.Count})");
                g.build.Drop();
            }

            // Apagar: nada desaparece antes de se largar.
            g.build.SetMode(BuildMode.Delete);
            int all = g.grid.entities.Count;
            yield return MoveTo(ScreenOf(C(7, 4)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(11, 6)), 14);
            yield return Wait(0.2f);
            Shot("sel_apagar");
            yield return Wait(0.2f);
            Check(g.grid.entities.Count == all && Marks().activeSelf, "a arrastar para apagar, ainda não desaparece nada");
            g.build.SetMode(BuildMode.Select);
            yield return Press(false);
            yield return null;
            Check(g.grid.entities.Count == all && !Marks().activeSelf, "desistir a meio não apaga nada");
            g.build.SetMode(BuildMode.Delete);
            money = g.Money;
            yield return DragCells(C(7, 4), C(11, 6));
            Check(g.grid.entities.Count == all - 6 && g.Money > money && At(8, 5) == null && At(12, 5) != null, $"ao largar apaga os seis de uma vez ({all - g.grid.entities.Count})");
            yield return MoveTo(ScreenOf(C(12, 5), BeltPath.Top));
            yield return Press(true);
            yield return Wait(0.2f);
            Check(At(12, 5) != null, "um clique também só apaga ao largar");
            yield return Press(false);
            yield return null;
            Check(At(12, 5) == null && At(12, 4) != null, "e apaga só essa");
            // Um tubo a passar por cima: um clique é dele, arrastar é do chão.
            g.PlacePump(1, C(5, 9), 0);
            g.PlaceTube(new[] { C(5, 9), C(6, 9), C(7, 9), C(8, 9), C(9, 9) }, TubeKind.Aço);
            yield return Press(false);
            yield return MoveTo(ScreenOf(C(7, 9), RealTube.High));
            yield return Press(true);
            yield return Wait(0.1f);
            Check(g.tubes.At(C(7, 9)) != null, "um tubo também só se apaga ao largar");
            yield return Press(false);
            yield return null;
            Check(g.tubes.At(C(7, 9)) == null, "e aí sai o troço");
            g.build.SetMode(BuildMode.Select);
            Clean();
        }
    }
}
