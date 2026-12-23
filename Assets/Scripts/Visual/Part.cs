using System;
using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Peça de um modelo realista que se repete em muitas máquinas. Molda-se uma só vez e todas usam as mesmas malhas: a de
    /// perto, com o pormenor todo, uma leve para ao longe, e a sombra.
    /// </summary>
    public sealed class Part
    {
        static readonly Dictionary<string, Part> all = new Dictionary<string, Part>();
        /// <summary>Parafusos, autocolantes e vidros pequenos: ao longe têm menos de dois pontos no ecrã.</summary>
        static readonly HashSet<string> tiny = new HashSet<string> { "RealBolt", "RealLabel", "RealLens", "RealDust" };

        readonly Mesh near, far, shade;
        readonly string[] nearMats, farMats;
        public readonly int Triangles, Light;

        internal static Part Get(string name, Action<Link> make)
        {
            if (!all.TryGetValue(name, out var p) || !p.near) all[name] = p = new Part(name, make);
            return p;
        }

        /// <summary>Triângulos de todas as peças já moldadas, de perto e ao longe: para os ensaios.</summary>
        public static IEnumerable<(string name, int near, int far)> Made()
        {
            foreach (var p in all) yield return (p.Key, p.Value.Triangles, p.Value.Light);
        }

        Part(string name, Action<Link> make)
        {
            near = Cast(name, make, false, out nearMats);
            far = Cast(name, make, true, out farMats);
            Triangles = Count(near);
            if (!far) return;
            Light = Count(far);
            shade = new Mesh { name = name + ", sombra" };
            shade.indexFormat = far.indexFormat;
            // Os mesmos pontos, sem os repetir por cada material.
            shade.vertices = far.vertices;
            shade.normals = far.normals;
            shade.triangles = far.triangles;
            Kit.Share(shade);
        }

        static int Count(Mesh m)
        {
            int n = 0;
            for (int i = 0; m && i < m.subMeshCount; i++) n += (int)m.GetIndexCount(i) / 3;
            return n;
        }

        static Mesh Cast(string name, Action<Link> make, bool rough, out string[] mats)
        {
            var link = new Link();
            Mold.Rough = rough;
            try { make(link); } finally { Mold.Rough = false; }
            var names = new List<string>();
            var bits = new List<CombineInstance>();
            long points = 0;
            foreach (var p in link.Molds)
            {
                if (p.Value.Triangles == 0 || rough && tiny.Contains(p.Key)) continue;
                var m = p.Value.Mesh(name);
                points += m.vertexCount;
                names.Add(p.Key);
                bits.Add(new CombineInstance { mesh = m });
            }
            mats = names.ToArray();
            if (bits.Count == 0) return null;
            var mesh = new Mesh { name = name };
            if (points > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.CombineMeshes(bits.ToArray(), false, false);
            foreach (var b in bits) UnityEngine.Object.Destroy(b.mesh);
            Kit.Share(mesh);
            return mesh;
        }

        // ---------- Cor da máquina ----------

        static readonly Material[] paints = new Material[Pal.MachineColors.Length];
        /// <summary>A tinta do braço. A primeira cor é o amarelo do modelo; as outras são a mesma tinta com outra cor.</summary>
        static Material Paint(int color)
        {
            int c = Mathf.Clamp(color, 0, paints.Length - 1);
            if (c == 0) return Mats.Sample("RealYellow");
            if (paints[c]) return paints[c];
            paints[c] = new Material(Mats.Sample("RealYellow")) { name = "RealYellow " + c };
            paints[c].SetColor("_BaseColor", Pal.Get(Pal.MachineColors[c]));
            return paints[c];
        }
        static Material[] Dress(string[] names, int color) => Array.ConvertAll(names, n => n == "RealYellow" ? Paint(color) : Mats.Sample(n));

        // ---------- Mostrar ----------

        /// <summary>O que se troca junto entre perto e longe.</summary>
        public sealed class Group
        {
            readonly List<Renderer> near = new List<Renderer>(), far = new List<Renderer>();
            /// <summary>Diz se a câmara está a ver o pormenor.</summary>
            public Renderer First => near[0];
            public void Near(Renderer r) => near.Add(r);
            public void Far(Renderer r) => far.Add(r);
            public void Close(GameObject on)
            {
                var g = on.GetComponent<LODGroup>();
                RealBelt.Swap(g ? g : on.AddComponent<LODGroup>(), near.ToArray(), far.ToArray());
            }
        }

        public Transform Show(Transform parent, Group g, int color = 0)
        {
            var t = new GameObject(near.name).transform;
            t.SetParent(parent, false);
            t.gameObject.layer = parent.gameObject.layer;
            var r = Kit.Show("Perto", t, near, Dress(nearMats, color)).GetComponent<MeshRenderer>();
            g.Near(r);
            if (!far) return t;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var s = Kit.Show("Sombra", t, shade, r.sharedMaterials[0]).GetComponent<MeshRenderer>();
            s.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            g.Near(s);
            g.Far(Kit.Show("Longe", t, far, Dress(farMats, color)).GetComponent<MeshRenderer>());
            return t;
        }
    }
}
