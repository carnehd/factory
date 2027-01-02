using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// A área de carga de um tapete oval: uma entrada só com os rolos, que aceita qualquer material. O que recebe é escolhido por quem a serve, de
    /// cada vez que fica vazia. As peças seguem a direito, cada coluna por si, quando há lugar no oval.
    /// </summary>
    public sealed partial class Dock
    {
        /// <summary>É uma área de carga, e não uma entrada de linha.</summary>
        public readonly bool open;
        /// <summary>Até onde as peças vão à espera de lugar.</summary>
        const float Brink = 0.93f;
        int first;

        /// <summary>O tapete oval a que está encostada, ou null.</summary>
        public Oval Around => open && Game.I.grid[OutCell] is Oval o && o.Fits(OutCell, rot) ? o : null;

        /// <summary>Uma empilhadora pergunta se deve vir, e fica dito com quê. Só vem a uma área vazia para onde não vá já outra.</summary>
        internal bool Ask(Vector3 from, Forklift who)
        {
            if (Around is not Oval o || o.off) return false;
            if (who?.Serving == this) return true;
            if (Count > 0 || Game.I.warehouse.trucks.Exists(f => f.Serving == this)) return false;
            if (o.Wants(this, from, who) is not RawKind k) return false;
            Wanted = k;
            return true;
        }

        void TickOpen(float dt)
        {
            if (Stopped || off || Count == 0) { Draw(); return; }
            float step = Roll * dt;
            var o = Around;
            var columns = new List<(List<Held> parts, float x)>();
            if (middle.Count > 0) columns.Add((middle, 0));
            for (int s = 0; s < 2; s++) foreach (var l in lanes[s]) columns.Add((l.parts, (s == 0 ? -1 : 1) * l.x));
            // Primeiro a carga acaba de entrar na mesa.
            bool settled = true;
            foreach (var (parts, _) in columns) foreach (var h in parts) if (h.z < h.rest) { h.z = Mathf.Min(h.rest, h.z + step); settled = false; changed = true; }
            if (settled && o != null)
                for (int i = 0; i < columns.Count; i++)
                {
                    // Começa cada vez numa coluna diferente.
                    var (parts, x) = columns[(i + first) % columns.Count];
                    foreach (var h in parts)
                    {
                        float to = Brink - h.along / 2 - (h.row - parts[0].row) * (h.along + 0.03f);
                        if (h.z < to) { h.z = Mathf.Min(to, h.z + step); changed = true; }
                    }
                    var a = parts[0];
                    if (a.z < Brink - a.along / 2 - 1e-4f || !o.Board(a.p, a.kind, cell, rot, x, 1.5f - a.z, a.layer * a.high)) continue;
                    parts.RemoveAt(0);
                    Sent++;
                    changed = true;
                    first = (i + first + 1) % columns.Count;
                    break;
                }
            foreach (var s in lanes) s.RemoveAll(l => l.parts.Count == 0);
            Draw();
        }

        void DrawOpen()
        {
            for (int s = 0; s < 2; s++) foreach (var l in lanes[s]) foreach (var h in l.parts) Set(h, (s == 0 ? -1 : 1) * l.x);
            foreach (var h in middle) Set(h, 0);
        }
    }
}
