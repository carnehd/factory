using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Efeitos curtos: aparas e sobras a cair.</summary>
    public static class Fx
    {
        sealed class Bit { public Transform t; public Vector3 v, spin; public float life, total, scale; }
        static readonly List<Bit> bits = new List<Bit>();
        static Mesh chip, spark;

        public static void Clear() => bits.Clear();

        /// <summary>Faíscas da solda.</summary>
        public static void Sparks(Vector3 at)
        {
            if (bits.Count > 250) return;
            if (!spark) spark = new Kit().Box(Vector3.zero, new Vector3(1, 1, 2.5f), Pal.GlowWarm).ToMesh("Faísca", out _);
            for (int i = 0; i < 3; i++)
            {
                var go = Kit.Show("Faísca", null, spark, Mats.Glow);
                go.transform.position = at;
                go.transform.rotation = Random.rotation;
                Add(go.transform, new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(0.3f, 1.8f), Random.Range(-1.5f, 1.5f)), Random.Range(0.012f, 0.024f), 0.4f);
            }
        }

        /// <summary>Aparas pequenas, a sair à volta de um furo com este raio.</summary>
        public static void Shavings(Vector3 at, Vector3 outward, float r, Material mat)
        {
            if (bits.Count > 250) return;
            if (!chip) chip = new Kit().Box(Vector3.zero, Vector3.one, Pal.WoodLight).ToMesh("Apara", out _);
            for (int i = 0; i < 3; i++)
            {
                var side = Vector3.ProjectOnPlane(Random.onUnitSphere, outward).normalized;
                var go = Kit.Show("Apara", null, chip, mat);
                go.transform.position = at + side * r;
                go.transform.rotation = Random.rotation;
                Add(go.transform, side * Random.Range(0.25f, 0.7f) + outward * Random.Range(0.3f, 0.8f) + Vector3.up * 0.5f, Random.Range(0.01f, 0.022f), 0.55f);
            }
        }

        public static void Chips(Vector3 at, Material mat)
        {
            if (bits.Count > 250) return;
            if (!chip) chip = new Kit().Box(Vector3.zero, Vector3.one, Pal.WoodLight).ToMesh("Apara", out _);
            for (int i = 0; i < 9; i++)
            {
                var go = Kit.Show("Apara", null, chip, mat);
                go.transform.position = at + Random.insideUnitSphere * 0.15f;
                go.transform.rotation = Random.rotation;
                Add(go.transform, new Vector3(Random.Range(-1.3f, 1.3f), Random.Range(1f, 2.6f), Random.Range(-1.3f, 1.3f)), Random.Range(0.03f, 0.065f), 0.7f);
            }
        }

        public static void Scrap(PartItem item, Vector3 push)
        {
            item.t.SetParent(null, true);
            Add(item.t, push.normalized * 1.1f + Vector3.up * 0.6f, PartItem.Scale, 0.6f);
        }

        static void Add(Transform t, Vector3 v, float scale, float life)
        {
            t.localScale = Vector3.one * scale;
            bits.Add(new Bit { t = t, v = v, spin = Random.insideUnitSphere * 300, life = life, total = life, scale = scale });
        }

        public static void Tick(float dt)
        {
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                b.life -= dt;
                if (b.life <= 0 || !b.t)
                {
                    if (b.t) Object.Destroy(b.t.gameObject);
                    bits.RemoveAt(i);
                    continue;
                }
                b.v += Vector3.down * (7 * dt);
                b.t.position += b.v * dt;
                b.t.Rotate(b.spin * dt, Space.World);
                b.t.localScale = Vector3.one * (b.scale * Mathf.Min(1, b.life / b.total * 1.8f));
            }
        }
    }
}
