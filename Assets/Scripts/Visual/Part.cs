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
        /// <summary>A meia distância os autocolantes e os vidros ainda se veem.</summary>
        static readonly HashSet<string> bolts = new HashSet<string> { "RealBolt", "RealDust" };

        readonly Mesh near, far, shade;
        readonly string[] nearMats, farMats;
        /// <summary>Entre as duas, só para quando há muitas máquinas (Crowd). Faz-se na primeira vez que se mostra.</summary>
        Mesh middle;
        string[] middleMats;
        readonly Action<Link> make;
        public int Halfway => Count(middle);
        public readonly int Triangles, Light;
        readonly string name;

        internal static Part Get(string name, Action<Link> make)
        {
            if (!all.TryGetValue(name, out var p) || !p.near) all[name] = p = new Part(name, make);
            return p;
        }

        internal static bool Has(string name) => all.TryGetValue(name, out var p) && p.near;

        /// <summary>Triângulos de todas as peças já moldadas, de perto e ao longe: para os ensaios.</summary>
        /// <summary>Peça tirada de um modelo já montado: as partes com estes nomes, vistas a partir de um ponto dele.</summary>
        /// <param name="model">O modelo com o pormenor todo (falso) ou o leve (verdadeiro).</param>
        internal static Part From(string name, Vector3 origin, Func<bool, Transform> model, params string[] parts)
        {
            if (!all.TryGetValue(name, out var p) || !p.near)
                all[name] = p = new Part(name, Gather(name, origin, model(false), parts, false, out var a), a, Gather(name, origin, model(true), parts, true, out var b), b);
            return p;
        }
        /// <summary>A mesma coisa, só para quem a pede: quando já não faz falta, chama-se Free.</summary>
        internal static Part Once(string name, Transform near, Transform far) =>
            new Part(name, Join(name, Matrix4x4.identity, new[] { near }, near, false, out var a), a, Join(name, Matrix4x4.identity, new[] { far }, far, true, out var b), b);
        internal void Free()
        {
            foreach (var m in new[] { near, middle, far, shade }) if (m) { Kit.Unshare(m); UnityEngine.Object.Destroy(m); }
        }

        static Mesh Gather(string name, Vector3 origin, Transform model, string[] parts, bool rough, out string[] mats) =>
            Join(name, Matrix4x4.Translate(-origin), Array.ConvertAll(parts, n => model.Find(n) ?? throw new Exception("Falta a parte " + n)), model, rough, out mats);

        /// <summary>Junta as malhas destas partes, uma por material.</summary>
        static Mesh Join(string name, Matrix4x4 shift, Transform[] parts, Transform model, bool rough, out string[] mats)
        {
            var by = new SortedDictionary<string, List<CombineInstance>>(StringComparer.Ordinal);
            long points = 0;
            foreach (var t in parts)
                for (int i = 0; i < t.childCount || i < 0; i++)
                    Add(t.GetChild(i));
            // Uma parte pode ser ela própria uma malha.
            foreach (var t in parts) Add(t);
            void Add(Transform c)
            {
                var f = c.GetComponent<MeshFilter>();
                if (!f || !f.sharedMesh || f.sharedMesh.vertexCount == 0) return;
                string mat = c.GetComponent<MeshRenderer>().sharedMaterial.name.Replace(" (Instance)", "");
                if (rough && tiny.Contains(mat)) return;
                if (!by.TryGetValue(mat, out var l)) by[mat] = l = new List<CombineInstance>();
                l.Add(new CombineInstance { mesh = f.sharedMesh, transform = shift * model.worldToLocalMatrix * c.localToWorldMatrix });
                points += f.sharedMesh.vertexCount;
            }
            mats = new string[by.Count];
            by.Keys.CopyTo(mats, 0);
            if (by.Count == 0) return null;
            var format = points > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            var one = new List<CombineInstance>();
            foreach (var l in by.Values)
            {
                var m = new Mesh { indexFormat = format };
                m.CombineMeshes(l.ToArray(), true, true);
                one.Add(new CombineInstance { mesh = m });
            }
            var mesh = new Mesh { name = name, indexFormat = format };
            mesh.CombineMeshes(one.ToArray(), false, false);
            foreach (var b in one) UnityEngine.Object.Destroy(b.mesh);
            Kit.Share(mesh);
            return mesh;
        }

        public static IEnumerable<(string name, int near, int far)> Made()
        {
            foreach (var p in all) yield return (p.Key, p.Value.Triangles, p.Value.Light);
        }
        internal static int MiddleOf(string name) => all[name].Halfway;

        Part(string name, Action<Link> make) : this(name, Cast(name, make, false, out var a), a, Cast(name, make, true, out var b), b) { this.make = make; }

        /// <summary>Vidros grandes: não fazem sombra.</summary>
        static readonly HashSet<string> clear = new HashSet<string> { "RealGuard" };

        Part(string name, Mesh near, string[] nearMats, Mesh far, string[] farMats)
        {
            (this.near, this.nearMats, this.far, this.farMats) = (near, nearMats, far, farMats);
            this.name = name;
            Triangles = Count(near);
            if (!far) return;
            Light = Count(far);
            shade = new Mesh { name = name + ", sombra" };
            shade.indexFormat = far.indexFormat;
            // Os mesmos pontos, sem os repetir por cada material.
            shade.vertices = far.vertices;
            shade.normals = far.normals;
            if (Array.Exists(farMats, clear.Contains))
            {
                var dark = new List<int>();
                for (int i = 0; i < farMats.Length; i++) if (!clear.Contains(farMats[i])) dark.AddRange(far.GetTriangles(i));
                shade.SetTriangles(dark, 0);
            }
            else shade.triangles = far.triangles;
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
                if (p.Value.Triangles == 0 || rough && (Mold.Halfway ? bolts : tiny).Contains(p.Key)) continue;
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
        internal static Material Paint(int color)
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
            readonly List<Renderer> near = new List<Renderer>(), middle = new List<Renderer>(), far = new List<Renderer>();
            /// <summary>Diz se a câmara está a ver o pormenor.</summary>
            public Renderer First => near[0];
            /// <summary>A câmara está a ver a primeira parte, de perto ou ao longe.</summary>
            public bool Seen => near[0].isVisible || far.Count > 0 && far[0].isVisible || middle.Count > 0 && middle[middle.Count - 1].isVisible;
            readonly List<Crowd.Form> forms = new List<Crowd.Form>();
            public void Near(Renderer r) => near.Add(r);
            public void Far(Renderer r) { far.Add(r); middle.Add(r); }
            /// <summary>Uma peça com três versões e uma sombra só, que serve para as duas primeiras.</summary>
            internal void Steps(MeshRenderer shade, MeshRenderer half, MeshRenderer light, params Crowd.Form[] both)
            {
                middle.Add(shade);
                middle.Add(half);
                far.Add(light);
                forms.AddRange(both);
            }
            /// <summary>Troca os materiais de tudo o que não estiver debaixo destes, nas duas maneiras de desenhar. É antes de Close.</summary>
            internal void Dress(Func<Material, Material> to, HashSet<Transform> but)
            {
                foreach (var l in new[] { near, middle, far }) foreach (var r in l) if (!but.Contains(r.transform.parent)) r.sharedMaterials = Array.ConvertAll(r.sharedMaterials, m => to(m));
                foreach (var f in forms) if (!but.Contains(f.r.transform.parent)) (f.mats, f.plain) = (Array.ConvertAll(f.mats, m => to(m)), Array.ConvertAll(f.plain, m => to(m)));
            }
            public void Close(GameObject on)
            {
                var g = on.GetComponent<LODGroup>();
                if (!g) g = on.AddComponent<LODGroup>();
                if (Crowd.Ready) Crowd.Register(g, near.ToArray(), far.ToArray(), new List<(float, Renderer[])> { (Crowd.Near, near.ToArray()), (Crowd.Middle, middle.ToArray()), (0, far.ToArray()) }, forms.ToArray());
                else RealBelt.Swap(g, near.ToArray(), far.ToArray());
            }
        }

        /// <param name="both">Falso nas partes tão pequenas que ao longe não se veem.</param>
        public Transform Show(Transform parent, Group g, int color = 0, bool both = true)
        {
            var t = new GameObject(near.name).transform;
            t.SetParent(parent, false);
            t.gameObject.layer = parent.gameObject.layer;
            var r = Kit.Show("Perto", t, near, Dress(nearMats, color)).GetComponent<MeshRenderer>();
            g.Near(r);
            if (!far || !both) return t;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var s = Kit.Show("Sombra", t, shade, r.sharedMaterials[0]).GetComponent<MeshRenderer>();
            s.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            g.Near(s);
            var l = Kit.Show("Longe", t, far, Dress(farMats, color)).GetComponent<MeshRenderer>();
            if (!Crowd.Ready) { g.Far(l); return t; }
            if (!middle)
            {
                if (make == null) (middle, middleMats) = (Slim.Of(far, 0.009f), farMats);
                else
                {
                    Mold.Halfway = true;
                    try { middle = Cast(name, make, true, out middleMats); } finally { Mold.Halfway = false; }
                    middle = Slim.Of(middle, 0.009f);
                }
            }
            var half = Kit.Show("Meio", t, middle, Dress(middleMats, color)).GetComponent<MeshRenderer>();
            half.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.Steps(s, half, l, new Crowd.Form(s, Slim.Shade(shade, 0.03f), new[] { Crowd.Dark }), new Crowd.Form(l, Slim.Inked(far, 0.034f, Crowd.Inks(l.sharedMaterials)), new[] { Crowd.Paint }));
            return t;
        }
    }
}
