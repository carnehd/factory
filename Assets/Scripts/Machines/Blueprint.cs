using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Factory
{
    // Guardado como número nos desenhos do jogador: ferramentas novas entram sempre no fim.
    public enum ToolType { Lamina, Broca, Prensa, Rotador, Tinta, Torno, Molde, Junta }
    /// <summary>Um braço robô com ferramentas, um forno ou uma montagem, que junta duas peças.</summary>
    public enum MachineKind { Braço, Forno, Montagem }
    public enum Fixing { Cola, Pregos, Solda, Encaixe }
    /// <summary>Lado da peça 1 onde a peça 2 encosta. Aos lados estão o braço e a parede da máquina.</summary>
    public enum JointFace { Topo, Frente, Trás }
    public enum TurnProfile { Cone, Esfera, Cilindro, Desenho, Bloco }
    public enum Offcut { Lixo, Saida1, Saida2 }

    /// <summary>Um passo da máquina: uma ferramenta, com posição e ângulo livres.</summary>
    [Serializable]
    public sealed class ToolStep
    {
        public ToolType type;
        /// <summary>Posição em percentagem da peça (0 a 1 em cada eixo).</summary>
        public Vector3 pos = Vector3.one * 0.5f;
        /// <summary>0 = horizontal / de cima; 90 = vertical / de lado.</summary>
        public float tilt;
        public float yaw;
        public float diameter = 0.4f;
        /// <summary>Profundidade do furo, altura final da prensa ou grossura do torno, de 0 a 1.</summary>
        public float amount = 1;
        public int axis = 1;
        public float angle = 90;
        public int color;
        /// <summary>0 = todas as faces, 1 = topo, 2 = lados.</summary>
        public int faces;
        public Offcut offcut;
        public TurnProfile profile;
        /// <summary>Largura do topo do cone em relação à base: 0 acaba em bico.</summary>
        public float tip;
        /// <summary>Perfil desenhado: raios de 0 a 1, da base para o topo, a distâncias iguais.</summary>
        public float[] radii;
        /// <summary>Liga os pontos do perfil com linhas retas em vez de uma curva.</summary>
        public bool straight;
        /// <summary>Molde do forno: largura, altura e fundo do vidro, de 0 a 1.</summary>
        public Vector3 size = Vector3.one * 0.8f;
        /// <summary>Vidro só com paredes, aberto em cima se o topo for largo.</summary>
        public bool hollow;

        // Montagem: o movimento que leva a peça 2 até à peça 1, sejam quais forem. As medidas são em unidades (1 = 100 cm).
        public JointFace face;
        public Fixing fixing;
        /// <summary>Desvio da peça 2 ao longo da face. Por cima é para o lado e para o fundo; nos outros lados é para o lado e em altura.</summary>
        public float shiftA, shiftB;
        /// <summary>Quanto a peça 2 pode entrar pela peça 1 dentro. Com 0 avança até parar.</summary>
        public float depth;
        /// <summary>Rotação da peça 2 à volta da vertical, em graus.</summary>
        public float turn;

        public const int ProfilePoints = 9;
        /// <summary>Abaixo disto o meio da peça partia-se. Só as pontas podem acabar em bico.</summary>
        public const float MinRadius = 0.1f;
        static readonly float[] vase = { 0.6f, 0.85f, 1, 0.9f, 0.65f, 0.45f, 0.4f, 0.5f, 0.65f };

        public float[] Radii
        {
            get
            {
                if (radii == null || radii.Length != ProfilePoints) radii = (float[])vase.Clone();
                return radii;
            }
        }

        /// <summary>Raio do perfil desenhado a uma altura de 0 a 1. A curva nunca passa para lá dos pontos.</summary>
        public float RadiusAt(float u)
        {
            float R(int i) => Mathf.Clamp(Radii[i], i == 0 || i == ProfilePoints - 1 ? 0 : MinRadius, 1);
            float Slope(int i)
            {
                // Uma ponta que chega a zero fecha redonda, como uma bola. Com linhas retas faz bico.
                if (i == 0) return (R(1) - R(0)) * (R(0) < 0.01f ? 3 : 1);
                if (i == ProfilePoints - 1) return (R(i) - R(i - 1)) * (R(i) < 0.01f ? 3 : 1);
                float p = R(i) - R(i - 1), q = R(i + 1) - R(i);
                return p * q <= 0 ? 0 : 2 * p * q / (p + q);
            }
            float x = Mathf.Clamp01(u) * (ProfilePoints - 1);
            int k = Mathf.Min((int)x, ProfilePoints - 2);
            float t = x - k, a = R(k), b = R(k + 1);
            if (straight) return Mathf.Lerp(a, b, t);
            float t2 = t * t, t3 = t2 * t;
            return (2 * t3 - 3 * t2 + 1) * a + (t3 - 2 * t2 + t) * Slope(k) + (3 * t2 - 2 * t3) * b + (t3 - t2) * Slope(k + 1);
        }

        public ToolStep Clone()
        {
            var c = (ToolStep)MemberwiseClone();
            c.radii = (float[])radii?.Clone();
            return c;
        }

        /// <summary>Direção da ferramenta: normal do corte, ou de onde vem a broca.</summary>
        public Vector3 Direction => Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(0, 0, -tilt) * Vector3.up;

        public string Key() => FormattableString.Invariant(
            $"{(int)type}|{pos.x:F3},{pos.y:F3},{pos.z:F3}|{tilt:F1}|{yaw:F1}|{diameter:F3}|{amount:F3}|{axis}|{angle:F1}|{color}|{faces}|{(int)profile}|{tip:F3}")
            + (type == ToolType.Junta ? FormattableString.Invariant($"|{(int)face}|{(int)fixing}|{shiftA:F3},{shiftB:F3},{depth:F3}|{turn:F1}") : "")
            + (type == ToolType.Molde ? FormattableString.Invariant($"|{size.x:F3},{size.y:F3},{size.z:F3}|{hollow}") : "")
            + ((type is ToolType.Torno or ToolType.Molde) && profile == TurnProfile.Desenho ? (straight ? "|r" : "|c") + string.Join(",", Array.ConvertAll(Radii, r => Mathf.RoundToInt(r * 1000))) : "");
    }

    [Serializable]
    public sealed class MachineBlueprint
    {
        public string id = Guid.NewGuid().ToString("N");
        public string name = "Máquina nova";
        public int color;
        public List<ToolStep> steps = new List<ToolStep>();

        public const int MaxSteps = 14;

        public MachineBlueprint Clone(bool newId)
        {
            var c = new MachineBlueprint { name = name, color = color, steps = steps.ConvertAll(s => s.Clone()) };
            if (!newId) c.id = id;
            return c;
        }

        /// <summary>O forno e a montagem têm um só passo, que é o que fazem.</summary>
        public MachineKind Kind => steps.Count == 0 ? MachineKind.Braço : steps[0].type switch
        {
            ToolType.Molde => MachineKind.Forno, ToolType.Junta => MachineKind.Montagem, _ => MachineKind.Braço
        };
        public bool IsFurnace => Kind == MachineKind.Forno;
        public bool IsAssembler => Kind == MachineKind.Montagem;
        public bool UsesSecondOutlet => steps.Exists(s => s.type == ToolType.Lamina && s.offcut == Offcut.Saida2);

        public int Cost
        {
            get
            {
                int c = 100;
                foreach (var s in steps) c += Tools.Cost(s.type);
                return c;
            }
        }

        /// <summary>Segundos por peça, com entrada e saída.</summary>
        public float CycleTime(Substance m)
        {
            float t = 0.7f;
            foreach (var s in steps) t += Tools.Duration(s, m) + (s.type == ToolType.Lamina && s.offcut != Offcut.Lixo ? 0.3f : 0);
            return t;
        }
    }

    public static class Tools
    {
        /// <summary>Ordem em que aparecem na Oficina.</summary>
        public static readonly ToolType[] All = { ToolType.Lamina, ToolType.Broca, ToolType.Torno, ToolType.Prensa, ToolType.Rotador, ToolType.Tinta };

        public static string Name(ToolType t) => t switch
        {
            ToolType.Torno => "Torno",
            ToolType.Lamina => "Lâmina",
            ToolType.Broca => "Broca",
            ToolType.Prensa => "Prensa",
            ToolType.Rotador => "Rotador",
            ToolType.Molde => "Forno",
            ToolType.Junta => "Montagem",
            _ => "Tinta"
        };

        public static string Summary(ToolType t) => t switch
        {
            ToolType.Torno => "Formas redondas",
            ToolType.Lamina => "Corta em qualquer ângulo",
            ToolType.Broca => "Fura em qualquer sítio",
            ToolType.Prensa => "Esmaga a peça",
            ToolType.Rotador => "Roda a peça",
            _ => "Pinta as faces"
        };

        public static int Cost(ToolType t) => t switch
        {
            ToolType.Lamina => 60, ToolType.Broca => 50, ToolType.Prensa => 80, ToolType.Torno => 90, ToolType.Rotador => 30, ToolType.Molde => 200, ToolType.Junta => 180, _ => 40
        };

        public static float Duration(ToolStep s, Substance m) => s.type == ToolType.Junta ? Assembly.Duration(s.fixing) : Duration(s.type, m);

        /// <summary>O ferro é duro: cortar, furar e tornear demora quase o dobro.</summary>
        public static float Duration(ToolType t, Substance m) => t switch
        {
            ToolType.Lamina => 0.8f, ToolType.Broca => 0.9f, ToolType.Prensa => 0.8f, ToolType.Torno => 1.4f, ToolType.Rotador => 0.5f, ToolType.Molde => 2.4f, _ => 0.6f
        } * (m == Substance.Ferro && (t is ToolType.Lamina or ToolType.Broca or ToolType.Torno) ? 1.8f : 1);
    }

    /// <summary>Máquinas desenhadas pelo jogador. Ficam guardadas entre sessões.</summary>
    public sealed class BlueprintLibrary
    {
        [Serializable] sealed class Data { public int version; public List<MachineBlueprint> items = new List<MachineBlueprint>(); }

        public readonly List<MachineBlueprint> items = new List<MachineBlueprint>();
        public event Action Changed;
        readonly string path;

        public BlueprintLibrary(string path)
        {
            this.path = path;
            if (path != null && File.Exists(path))
            {
                try
                {
                    var d = JsonUtility.FromJson<Data>(File.ReadAllText(path));
                    items.AddRange(d.items);
                    // Quem já jogava antes do vidro recebe também o forno de exemplo.
                    if (d.version < 2 && items.Count > 0) items.Add(GlassPlate());
                    if (d.version < 3 && items.Count > 0) items.Add(GlueOnTop());
                }
                catch (Exception e)
                {
                    // Guarda o ficheiro estragado em vez de o apagar por cima.
                    Debug.LogWarning("Não consegui ler as máquinas guardadas: " + e.Message);
                    File.Copy(path, path + ".estragado", true);
                }
            }
            if (items.Count == 0) items.AddRange(Models());
        }

        public MachineBlueprint Find(string id) => items.Find(b => b.id == id);

        public void Save(MachineBlueprint b)
        {
            int i = items.FindIndex(x => x.id == b.id);
            if (i >= 0) items[i] = b; else items.Add(b);
            Write();
        }

        public void Remove(MachineBlueprint b)
        {
            items.RemoveAll(x => x.id == b.id);
            Write();
        }

        void Write()
        {
            if (path != null) File.WriteAllText(path, JsonUtility.ToJson(new Data { version = 3, items = items }, true));
            Changed?.Invoke();
        }

        /// <summary>Os modelos têm sempre a mesma identidade, para uma fábrica guardada os voltar a encontrar.</summary>
        static IEnumerable<MachineBlueprint> Models()
        {
            yield return new MachineBlueprint
            {
                id = "modelo-corte", name = "Corte ao meio", color = 0,
                steps = { new ToolStep { type = ToolType.Lamina, offcut = Offcut.Saida1 } }
            };
            yield return new MachineBlueprint
            {
                id = "modelo-furo", name = "Furo central", color = 1,
                steps = { new ToolStep { type = ToolType.Broca } }
            };
            yield return GlassPlate();
            yield return GlueOnTop();
        }

        static MachineBlueprint GlueOnTop() => new MachineBlueprint
        {
            id = "modelo-cola", name = "Colar por cima", color = 5,
            steps = { new ToolStep { type = ToolType.Junta } }
        };

        static MachineBlueprint GlassPlate() => new MachineBlueprint
        {
            id = "modelo-forno", name = "Forno de placas", color = 4,
            steps = { new ToolStep { type = ToolType.Molde, profile = TurnProfile.Bloco, size = new Vector3(1, 0.1f, 1) } }
        };
    }
}
