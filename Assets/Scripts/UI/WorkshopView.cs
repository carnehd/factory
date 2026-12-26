using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>À volta da máquina: um tapete de cada lado, as medidas da peça que lá está, feitos por cima da vista.</summary>
    public sealed partial class Workshop
    {
        static readonly Color Chosen = new Color(0.2f, 0.8f, 0.4f, 0.85f), Spare = new Color(1, 0.5f, 0.12f, 0.85f), Waste = new Color(0.6f, 0.63f, 0.68f, 0.3f);

        // ---------- Tapetes de entrada e de saída, uma célula cada ----------

        /// <summary>Uma peça em cima de um dos tapetes, a caminho da máquina ou já feita.</summary>
        sealed class Ride { public PartItem item; public Vector3 from, way; public float at; public RealBelt belt; }

        const float Pace = 1.6f;
        GameObject lanes;
        string lanesKey;
        readonly List<RealBelt> entries = new List<RealBelt>(), exits = new List<RealBelt>();
        readonly Ride[] coming = new Ride[2];
        readonly List<Ride> going = new List<Ride>();
        /// <summary>As que já saíram do tapete e ainda se veem a cair.</summary>
        readonly List<Transform> falling = new List<Transform>();
        /// <summary>Não há peça nenhuma à vista: nem a chegar, nem na máquina, nem a sair.</summary>
        internal bool Bare => coming[0] == null && coming[1] == null && test.Empty && going.Count == 0 && falling.Count == 0;
        /// <summary>Quantas vezes já entrou uma peça nova.</summary>
        internal int Fed { get; private set; }
        /// <summary>Quantas peças se veem no teste.</summary>
        internal int Loose => (coming[0] != null ? 1 : 0) + (coming[1] != null ? 1 : 0) + (test == null || test.Empty ? 0 : 1) + going.Count + falling.Count;

        void ShowLanes()
        {
            string key = $"{Draft.Kind}|{Draft.UsesSecondOutlet}";
            if (key == lanesKey) return;
            lanesKey = key;
            ClearRides();
            foreach (var b in entries) b.Destroy();
            foreach (var b in exits) b.Destroy();
            entries.Clear();
            exits.Clear();
            if (lanes) Kit.DestroyTree(lanes);
            lanes = new GameObject("Tapetes");
            lanes.transform.SetParent(stage, false);
            var k = new Kit();
            void Lane(List<RealBelt> to, Vector3 at, int dir, int color)
            {
                to.Add(new RealBelt(new[] { (at, dir, dir) }, lanes.transform, false, false, false));
                k.Arrow(at + Dir.World(dir) * (to == entries ? -1 : 1), dir * 90, 0.6f, color);
            }
            bool wide = Draft.IsGlass;
            Lane(entries, Vector3.back * (wide ? 2 : 1), 0, Pal.Green);
            // A peça 2 de uma montagem chega ao lado da 1. Também pode vir de fora, e aí fica só a seta.
            if (Draft.IsAssembler) { Lane(entries, new Vector3(-1, 0, -1), 0, Pal.Green); k.Arrow(new Vector3(-2, 0, 0), 90, 0.6f, Pal.Green); }
            Lane(exits, wide ? new Vector3(1, 0, 2) : Vector3.forward * (Draft.IsBooth ? 2 : 1), 0, Pal.Orange);
            if (wide) Lane(exits, Vector3.forward * 2, 0, Pal.Orange);
            else if (Draft.UsesSecondOutlet) Lane(exits, Vector3.right, 1, Pal.Orange);
            k.Build("Setas", lanes.transform);
        }

        void ClearRides()
        {
            for (int i = 0; i < 2; i++) { coming[i]?.item.Destroy(); coming[i] = null; }
            foreach (var r in going) r.item.Destroy();
            going.Clear();
            falling.Clear();
        }

        /// <summary>No teste há uma peça de cada vez: chega pelo tapete, faz-se, e só depois de sair e desaparecer é que vem outra. Numa montagem vêm as duas dela.</summary>
        void TickLanes(float dt)
        {
            falling.RemoveAll(t => !t);
            bool more = Bare;
            if (more) Fed++;
            for (int i = 0; i < entries.Count && i < 2; i++)
            {
                var r = coming[i];
                if (r == null && !more) continue;
                if (r == null)
                {
                    var shape = !Draft.IsAssembler ? TestPiece() : i == 0 ? first : second;
                    r = coming[i] = new Ride { item = new PartItem(shape, stage), belt = entries[i], way = Vector3.forward };
                    r.from = ToolVisual.Center(shape) + new Vector3(-i, 0, Draft.IsGlass ? -2.5f : -1.5f);
                }
                Carry(r, dt);
                if (r.at < 1 || !(i == 0 ? test.HasRoom : test.HasRoomSecond)) continue;
                coming[i] = null;
                if (i == 0) test.Receive(r.item); else test.ReceiveSecond(r.item, 0);
            }
            for (int i = going.Count - 1; i >= 0; i--)
            {
                Carry(going[i], dt);
                if (going[i].at < 1) continue;
                falling.Add(going[i].item.t);
                Fx.Scrap(going[i].item, going[i].way);
                going.RemoveAt(i);
            }
        }

        static void Carry(Ride r, float dt)
        {
            float go = Mathf.Clamp(1 - r.at, 0, dt * Pace);
            r.at += go;
            r.belt.Move(go);
            r.item.t.localPosition = r.from + r.way * r.at;
        }

        void Leave(int slot, PartItem item)
        {
            item.t.SetParent(stage, true);
            going.Add(new Ride { item = item, belt = exits[Mathf.Min(slot, exits.Count - 1)], from = item.t.localPosition, way = slot == 0 || Draft.IsGlass ? Vector3.forward : Vector3.right });
        }

        // ---------- Medidas em cima da peça ----------

        DimSet dims;

        void BuildDims()
        {
            dims = new DimSet(6);
            dims.box.name = "ws-dims";
            ui.Add(dims.box);
        }

        /// <summary>Largura, altura e fundo da peça, do lado de cá dela. Da outra metade, só o que for diferente.</summary>
        void PlaceDims()
        {
            bool on = !Testing && !Draft.IsBooth && main != null && main.t.gameObject.activeSelf && dims.box.panel != null;
            dims.box.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) return;
            Vector2 On(Vector3 w) => RuntimePanelUtils.CameraTransformWorldToPanel(dims.box.panel, w, game.rig.cam);
            dims.Begin();
            bool lit = Selected >= 0 && Selected < chain.Count && chain[Selected].result.offcut != null;
            dims.Add(main.t, main.Shape.size, !lit ? Color.white : Draft.Nests ? new Color(1, 0.7f, 0.35f) : new Color(0.45f, 1, 0.6f), null, On, 0.13f, false);
            // Do que vai para o lixo as medidas não interessam, e no forno a outra peça é a areia.
            if (offcut != null && offcut.t.gameObject.activeSelf && (Draft.IsAssembler || lit && Draft.steps[Selected].offcut != Offcut.Lixo))
                dims.Add(offcut.t, offcut.Shape.size, Draft.Nests ? new Color(0.45f, 1, 0.6f) : new Color(1, 0.7f, 0.35f), main.Shape, On, 0.13f, false);
            dims.End();
        }
    }
}
