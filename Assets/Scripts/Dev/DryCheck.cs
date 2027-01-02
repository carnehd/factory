using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Factory.Dev
{
    /// <summary>A tinta molhada e o túnel de secagem (-parte secar).</summary>
    public sealed partial class GameCheck
    {
        IEnumerator DryRules()
        {
            Clean();
            G.ResizeWarehouse(30, 30);
            SetMoney(500000);
            var wood = new RawKind(RawForm.Cubo, Substance.Madeira);
            var red = Processor.Apply(PartShape.Raw(wood), MachineBlueprint.Booth(0).steps[0]).main;
            PartItem Wet() { var i = new PartItem(red, G.world); i.Wetten(); return i; }
            float Gloss(PartItem i) => i.t.GetComponent<MeshRenderer>().sharedMaterials.Max(m => m.GetFloat("_Smoothness"));
            {
                var plain = new PartItem(PartShape.Raw(wood), G.world);
                plain.Wetten();
                Check(!plain.Wet, "uma peça por pintar nunca fica molhada");
                var dry = new PartItem(red, G.world);
                var p = Wet();
                float wet = Gloss(p), t = 0;
                yield return Run(20, () => !p.Wet, () => t += Step);
                Check(Mathf.Abs(t - Balance.DrySeconds) < 0.1f, $"ao ar seca em {t:0.0} s");
                yield return Run(0.2f);
                Check(wet > 0.9f && Mathf.Abs(Gloss(p) - Gloss(dry)) < 0.001f, $"molhada brilha ({wet:0.00}), seca fica como sempre foi ({Gloss(p):0.00})");
                plain.Destroy(); dry.Destroy(); p.Destroy();
            }
            for (int rot = 0; rot < 4; rot++)
            {
                Clean();
                Vector2Int d = Dir.Cell(rot), at = C(15, 15);
                int before = G.Money;
                var y = G.PlacePlant(PlantKind.Secar, at, rot);
                Check(y != null && before - G.Money == Balance.DryerPrice, $"túnel posto por {before - G.Money} €");
                G.PlaceBelts(Way(at + d * 2, at + d * 4).ToList(), true);
                G.RefreshBelts();
                var p = Wet();
                y.Reserve(p, at);
                y.Enter(p, at, rot, 0);
                float t = 0, dry = -1, off = 0;
                yield return Run(12, () => y.Made == 1, () =>
                {
                    t += Step;
                    if (dry < 0 && !p.Wet) dry = t;
                    var v = p.t.position - FactoryGrid.World(at);
                    off = Mathf.Max(off, Mathf.Abs(Vector3.Dot(v, Dir.World(rot + 1 & 3))));
                });
                Check(y.Made == 1 && Mathf.Abs(dry - 2) < 0.1f && Mathf.Abs(t - 4) < 0.1f && off < 0.01f, $"virado para {rot}: seca em {dry:0.0} s e sai aos {t:0.0} s");
            }
            {
                var y = (GlassPlant)G.grid[C(15, 15)];
                var plain = new PartItem(PartShape.Raw(wood), G.world);
                Check(y.Takes(plain), "uma peça por pintar também passa");
                plain.Destroy();
                var p = Wet();
                y.Reserve(p, y.cell);
                y.Enter(p, y.cell, y.rot, 0);
                yield return Run(1);
                string sheet = Sheet();
                G.Save();
                yield return Crash();
                Check(Difference(sheet, Sheet()) == "igual" && G.grid[C(15, 15)] is GlassPlant { Dries: true } k && k.Pieces.Count() == 1, "guardar e abrir: " + Difference(sheet, Sheet()));
                var line = G.lines.Copy(0, new[] { G.grid[C(15, 15)] });
                Check(line.Value == Balance.DryerPrice, $"a cópia vale {line.Value} €");
            }
            // A máquina a seguir à cabine espera que seque, com e sem túnel.
            for (int with = 0; with < 2; with++)
            {
                Clean();
                G.PlacePump(1, C(5, 9), 0);
                var booth = G.PlaceMachine(MachineBlueprint.Booth(0), C(10, 7), 1);
                G.PlaceTube(Way(C(5, 9), C(8, 9), C(8, 7), C(10, 7)), TubeKind.Plástico);
                if (with == 1) G.PlacePlant(PlantKind.Secar, C(12, 7), 1);
                G.PlaceBelts(Way(C(with == 1 ? 14 : 12, 7), C(15, 7)).ToList(), true);
                var bp = G.library.items.Find(b => b.Kind == MachineKind.Braço && !b.UsesSecondOutlet);
                var m = G.PlaceMachine(bp, C(16, 7), 1);
                G.PlaceBelts(Way(C(17, 7), C(19, 7)).ToList(), true);
                G.PlaceBin(C(20, 7), 1);
                G.RefreshBelts();
                yield return Run(4);
                yield return Run(12, () => booth.CanEnter(C(10, 7), 1));
                var p = new PartItem(PartShape.Raw(wood), G.world);
                booth.Reserve(p, C(10, 7));
                booth.Enter(p, C(10, 7), 1, 0);
                yield return Run(20, () => booth.Made == 1);
                float waited = 0;
                bool early = false, told = false;
                yield return Run(25, () => m.Made > 0 || m.Core.Problem != null, () =>
                {
                    if (m.Drying > 0) { waited += Step; told |= G.hud.WalkState(m).Contains("molhada"); }
                    early |= p.t && p.Wet && Vector3.Dot(p.t.position - FactoryGrid.World(m.center), Vector3.right) > -0.3f;
                });
                Check(m.Made > 0 && !early, $"{(with == 1 ? "com" : "sem")} túnel, a máquina «{bp.name}» só a trabalha seca");
                Check(with == 1 ? waited < 0.1f : waited > 1 && told, $"{(with == 1 ? "com" : "sem")} túnel, esperou {waited:0.0} s à porta");
            }
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>O túnel de secagem com o rato: pô-lo pela lista, com uma cabine antes e outra máquina depois.</summary>
        IEnumerator DryClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(500000);
            g.ResizeWarehouse(26, 24);
            Vector2Int P(int x, int z) => new Vector2Int(x, z);
            g.PlaceFeeder(new RawKind(RawForm.Cubo, Substance.Madeira), 20, P(4, 9), 1);
            g.PlaceBelts(Enumerable.Range(5, 2).Select(x => P(x, 9)).ToList(), true);
            g.PlaceMachine(MachineBlueprint.Booth(0), P(7, 9), 1);
            g.PlacePump(0, P(2, 11), 0);
            var way = new[] { P(2, 11), P(3, 11), P(4, 11), P(5, 11), P(5, 10), P(5, 9), P(6, 9), P(7, 9) }.ToList();
            Check(g.PlaceTube(way, TubeKind.Plástico), "o tubo da bomba à cabine");
            g.PlaceBelts(Enumerable.Range(9, 2).Select(x => P(x, 9)).ToList(), true);
            g.PlaceBelts(Enumerable.Range(13, 3).Select(x => P(x, 9)).ToList(), true);
            g.PlaceBin(P(16, 9), 1);
            g.RefreshBelts();
            g.rig.LookAt(new Vector3(12, 0.4f, 9), 8, 20, 40);
            yield return Wait(1);
            g.hud.Reach("machine-dryer");
            yield return Wait(0.6f);
            Shot("lista");
            yield return Wait(0.2f);
            yield return ClickUi("machine-dryer");
            yield return Wait(0.3f);
            for (int i = 0; i < 4 && g.build.Rotation != 1; i++) { yield return Tap(Key.R); yield return Wait(0.15f); }
            yield return MoveTo(ScreenOf(P(11, 9), 0));
            yield return Wait(0.4f);
            Shot("na_mao");
            yield return Wait(0.2f);
            yield return Click(ScreenOf(P(11, 9), 0));
            yield return Wait(0.3f);
            var y = g.grid[P(11, 9)] as GlassPlant;
            Check(y != null && y.Dries && y.rot == 1, "um clique põe o túnel");
            for (int i = 0; i < 3 && g.build.Mode != BuildMode.Select; i++) { yield return Tap(Key.Escape); yield return Wait(0.3f); }
            if (y == null) yield break;
            g.rig.LookAt(new Vector3(11, 0.4f, 9), 5.5f, -20, 26);
            g.SetSpeed(1);
            var first = (Belt)g.grid[P(10, 9)];
            yield return Until(() => first.occupant != null, 40);
            yield return Wait(0.3f);
            Shot("molhada");
            yield return Until(() => y.Pieces.Any(), 40);
            Check(y.Pieces.Any(), "chega uma peça pintada ao túnel");
            yield return Wait(0.6f);
            Shot("a_entrar");
            yield return Until(() => y.Made > 0, 20);
            Shot("a_sair");
            yield return Click(ScreenOf(P(11, 9), 0));
            yield return Wait(0.8f);
            Shot("escolhido");
            yield return Wait(0.2f);
        }
    }
}
