using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -controlo: uma fábrica à parte com duas máquinas numa linha só: uma faz a peça do pedido e a outra faz uma diferente. O
    /// controlo separa-as: as primeiras cinco certas ficam no tapete do armazém, as outras vendem-se na saída dos camiões, e as erradas acabam no triturador.
    /// </summary>
    static class CheckerTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-controlo") >= 0 || Page;
        /// <summary>-pagina é a mesma fábrica, noutra pasta, por causa de quem já tem a de antes a meio.</summary>
        public static bool Page => Array.IndexOf(Environment.GetCommandLineArgs(), "-pagina") >= 0;

        public static void Begin(Game g)
        {
            g.warehouse.Endless = true;
            g.hud.ShowHelp(false);
            if (!g.grid.entities.Exists(e => e is Belt || e is Machine)) Build(g);
            g.rig.LookAt(new Vector3(13, 0.6f, 9), 9, -28, 34);
        }

        internal static Checker Build(Game g)
        {
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            g.ResizeWarehouse(26, 24);
            var wood = new RawKind(RawForm.Cubo, Substance.Madeira);
            for (int i = 0; i < 2; i++) if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(wood, at, rot, g.world); g.warehouse.Store(wood, Warehouse.LoadSize * 2); }
            g.SetRaw(wood);
            while (g.warehouse.trucks.Count < 4) g.warehouse.AddTruck(g.warehouse.trucks.Count % 2);
            ToolStep Cut(float y) => new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, y, 0.5f) };
            var good = ReachTrial.Make("Meio bloco", 0, Cut(0.5f));
            var bad = ReachTrial.Make("Baixa demais", 2, Cut(0.3f));
            g.library.Save(good);
            g.library.Save(bad);
            g.PlaceDock(wood, C(1, 13), 1);
            InspectorTrial.Line(g, C(2, 7), C(4, 7));
            g.PlaceMachine(good, C(5, 7), 1);
            InspectorTrial.Line(g, C(2, 13), C(4, 13));
            g.PlaceMachine(bad, C(5, 13), 1);
            InspectorTrial.Line(g, C(6, 13), C(9, 13), C(9, 8));
            InspectorTrial.Line(g, C(6, 7), C(11, 7));
            var k = g.PlaceChecker(C(13, 7), 1);
            foreach (var m in g.orders.Models()) if (k.Judges(m, good)) { k.Accept(m.name, true); k.Keep(m.name, 5); break; }
            // Se a saída dos camiões não estiver mesmo em frente, vira-se para lá.
            var exit = Delivery.In - Dir.Cell(Delivery.Way);
            InspectorTrial.Line(g, C(14, 7), new Vector2Int(exit.x, 7), exit, Delivery.In);
            InspectorTrial.Line(g, C(13, 9), C(13, 18), C(22, 18));
            InspectorTrial.Line(g, C(13, 5), C(13, 4));
            g.PlaceBin(C(13, 3), 0);
            g.RefreshBelts();
            return k;
        }

        static bool Judges(this Checker k, OrderBook.Model m, MachineBlueprint b)
        {
            var s = PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira));
            foreach (var t in b.steps) s = Processor.Apply(s, t).main;
            return m.Ok(s);
        }
    }
}
