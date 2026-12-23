using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Uma peça em texto, para a gravar, e de volta igual até à última casa. Os mesmos números repetem-se muito numa peça,
    /// por isso cada um escreve-se uma vez e as faces dizem só qual é.
    /// </summary>
    public static class ShapeText
    {
        const byte Version = 1;
        static readonly ConditionalWeakTable<PartShape, string> known = new ConditionalWeakTable<PartShape, string>();

        /// <summary>Duas peças iguais dão o mesmo texto.</summary>
        public static string Of(PartShape s) => known.GetValue(s, Write);

        static string Write(PartShape s)
        {
            var numbers = new List<double>();
            var index = new Dictionary<double, int>();
            var body = new MemoryStream();
            using (var w = new BinaryWriter(body))
            {
                void Number(double v)
                {
                    if (!index.TryGetValue(v, out int i)) { index[v] = i = numbers.Count; numbers.Add(v); }
                    Int(w, i);
                }
                void Point(V3d v) { Number(v.x); Number(v.y); Number(v.z); }
                Int(w, s.bodies.Count);
                foreach (var b in s.bodies)
                {
                    Int(w, (int)b.substance);
                    for (int i = 0; i < 16; i++) Number(b.trunk[i]);
                    Int(w, b.polys.Count);
                    foreach (var p in b.polys)
                    {
                        Int(w, p.tag << 1 | (p.smooth ? 1 : 0));
                        Point(p.plane.n);
                        Number(p.plane.d);
                        Int(w, p.v.Length);
                        foreach (var v in p.v) Point(v);
                    }
                }
            }
            var all = new MemoryStream();
            all.WriteByte(Version);
            using (var w = new BinaryWriter(new DeflateStream(all, System.IO.Compression.CompressionLevel.Optimal, true)))
            {
                Int(w, numbers.Count);
                foreach (double v in numbers) w.Write(v);
                w.Write(body.ToArray());
            }
            return Convert.ToBase64String(all.ToArray());
        }

        /// <summary>Um texto estragado dá um erro, que quem abre a fábrica apanha.</summary>
        public static PartShape Read(string text)
        {
            var all = new MemoryStream(Convert.FromBase64String(text));
            if (all.ReadByte() != Version) throw new ArgumentException("peça de outra versão");
            using (var r = new BinaryReader(new DeflateStream(all, CompressionMode.Decompress)))
            {
                var numbers = new double[Count(r)];
                for (int i = 0; i < numbers.Length; i++) numbers[i] = r.ReadDouble();
                double Number() => numbers[Int(r)];
                V3d Point() => new V3d(Number(), Number(), Number());
                var bodies = new List<SolidPart>();
                for (int n = Count(r); n > 0; n--)
                {
                    var of = (Substance)Int(r);
                    if (!Enum.IsDefined(typeof(Substance), of)) throw new ArgumentException("material desconhecido");
                    var trunk = new Matrix4x4();
                    for (int i = 0; i < 16; i++) trunk[i] = (float)Number();
                    var polys = new List<Poly>();
                    for (int m = Count(r); m > 0; m--)
                    {
                        int tag = Int(r);
                        var normal = Point();
                        double d = Number();
                        var v = new V3d[Count(r)];
                        for (int i = 0; i < v.Length; i++) v[i] = Point();
                        polys.Add(new Poly(v, PlaneD.Exact(normal, d), tag >> 1, (tag & 1) != 0));
                    }
                    bodies.Add(new SolidPart(polys, of, trunk));
                }
                var s = new PartShape(bodies, out _);
                known.Add(s, text);
                return s;
            }
        }

        static int Count(BinaryReader r) => Int(r) is int n && n >= 0 && n < 1000000 ? n : throw new ArgumentException("peça estragada");

        /// <summary>Um número pequeno ocupa um byte.</summary>
        internal static void Int(BinaryWriter w, int n)
        {
            uint v = (uint)n;
            for (; v >= 128; v >>= 7) w.Write((byte)(v | 128));
            w.Write((byte)v);
        }

        internal static int Int(BinaryReader r)
        {
            uint v = 0;
            for (int shift = 0; ; shift += 7)
            {
                byte b = r.ReadByte();
                v |= (uint)(b & 127) << shift;
                if (b < 128) return (int)v;
                if (shift > 28) throw new ArgumentException("número estragado");
            }
        }
    }
}
