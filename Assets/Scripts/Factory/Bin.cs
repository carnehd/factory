using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>O lixo: as peças que entram são trituradas e desaparecem. Recebe dos quatro lados e nunca enche.</summary>
    public sealed class Bin : Entity
    {
        sealed class Piece { public PartItem item; public int dir; public float t, tall; public bool chipped; }

        /// <summary>Células por segundo com que a peça acaba de entrar, segundos que leva a cair nos dentes e a ser triturada.</summary>
        const float Slide = 1.6f, Fall = 0.17f, Crush = 0.75f, Turn = 260;

        public readonly Vector2Int cell;
        public readonly int rot;
        readonly int paid;
        readonly Transform[] shafts;
        readonly List<Piece> inside = new List<Piece>();
        float angle, speed;
        /// <summary>Peças que já deitou fora.</summary>
        public int Gone { get; private set; }
        public bool Busy => inside.Count > 0;
        public override int Refund => paid;
        public override bool Leaving => Busy;

        public Bin(Vector2Int cell, int rot, Transform parent, int? cost = null, int gone = 0)
        {
            (this.cell, this.rot, paid, Gone) = (cell, rot & 3, cost ?? Balance.BinPrice, gone);
            cells.Add(cell);
            go = new GameObject("Lixo");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(cell);
            go.transform.localRotation = Dir.Yaw(rot);
            shafts = RealBin.Make(go.transform);
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
        }

        public override bool IsInput(Vector2Int c, int dir) => c == cell;
        public override bool CanEnter(Vector2Int c, int dir) => IsInput(c, dir);
        public override void Reserve(PartItem item, Vector2Int c) { }
        public override void Unreserve(PartItem item) { }

        public override void Enter(PartItem item, Vector2Int c, int dir, float overshoot)
        {
            Gone++;
            Checker.End(item, Checker.Wrong, 0, null);
            inside.Add(new Piece { item = item, dir = dir, t = overshoot / Slide, tall = item.HalfHeight * 2 });
            Place(inside[inside.Count - 1]);
        }

        public override void OnRemoved()
        {
            foreach (var p in inside) p.item.Destroy();
            inside.Clear();
        }

        public override void Tick(float dt)
        {
            // Com várias peças lá dentro, tritura mais depressa: os tapetes nunca ficam à espera.
            float hurry = 1 + Mathf.Max(0, inside.Count - 1) * 0.8f;
            for (int i = inside.Count - 1; i >= 0; i--)
            {
                var p = inside[i];
                p.t += dt * hurry;
                if (Place(p)) continue;
                p.item.Destroy();
                inside.RemoveAt(i);
            }
            speed = Mathf.MoveTowards(speed, Busy ? Turn : 0, dt * (Busy ? 1200 : 300));
            if (speed <= 0) return;
            angle = Mathf.Repeat(angle + speed * dt, 360);
            // Os dois rodam para dentro.
            shafts[0].localRotation = Quaternion.Euler(0, 0, -angle);
            shafts[1].localRotation = Quaternion.Euler(0, 0, angle);
        }

        /// <summary>Põe a peça onde deve estar. Falso quando já não sobra nada dela.</summary>
        bool Place(Piece p)
        {
            const float toMiddle = 0.5f / Slide, bite = RealBin.Bite;
            float drop = Mathf.Clamp01((p.t - toMiddle * 0.65f) / Fall), eaten = Mathf.Clamp01((p.t - toMiddle * 0.65f - Fall) / Crush);
            if (eaten >= 1) return false;
            float left = Mathf.Max(0.02f, 1 - eaten), low = Mathf.Lerp(BeltPath.Top, bite, drop * drop);
            var at = Dir.World(p.dir) * (Mathf.Min(1, p.t / toMiddle) - 1) * 0.5f;
            if (eaten > 0)
            {
                // Treme enquanto os dentes a puxam.
                at += new Vector3(Mathf.Sin(p.t * 71), 0, Mathf.Sin(p.t * 53)) * 0.008f;
                if (!p.chipped && eaten > 0.15f)
                {
                    p.chipped = true;
                    Fx.Chips(FactoryGrid.World(cell) + Vector3.up * (bite + 0.08f), p.item.t.GetComponent<MeshRenderer>().sharedMaterial);
                }
            }
            p.item.t.localScale = new Vector3(PartItem.Scale, PartItem.Scale * left, PartItem.Scale);
            p.item.t.position = FactoryGrid.World(cell) + at + Vector3.up * (low + p.tall * left / 2);
            return true;
        }
    }
}
