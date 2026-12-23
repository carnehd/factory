// Água sem partículas: tudo o que mexe é feito aqui, a partir do tempo, sem trabalho no processador em cada imagem.
// A malha diz o que é cada bocado na cor do vértice:
//   r = o que é: 0 jato, 0.25 salpico em leque, 0.5 névoa, 0.75 água parada ou a escorrer;
//   g = um atraso próprio, para os bocados iguais não mexerem ao mesmo tempo;
//   b = no salpico, o comprimento dele em metros; na água parada, quanto é leitosa (a da broca);
//   a = quanto se vê.
// No uv, y é a distância em metros à origem (o bico, o meio do salpico) e x anda à volta ou ao largo.
// Liga e desliga aos poucos com _OnAt e _OffAt (segundos do relógio), que só mudam quando a água liga ou desliga.
// Ao longe desaparece: a partir de _Far metros vai-se apagando.
Shader "Factory/Water"
{
    Properties
    {
        _BaseColor("Tom da água", Color) = (0.72, 0.84, 0.9, 1)
        _Foam("Tom da espuma", Color) = (0.95, 0.97, 0.98, 1)
        _Milk("Tom da água da broca", Color) = (0.86, 0.88, 0.87, 1)
        _OnAt("Ligou em", Float) = -100
        _OffAt("Desligou em", Float) = -200
        _Far("Longe", Float) = 30
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        half4 _Foam;
        half4 _Milk;
        float _OnAt;
        float _OffAt;
        float _Far;
    CBUFFER_END
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #define FACTORY_FORWARD
            #include "FactoryPasses.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : TEXCOORD3;
                half4 fogAndLight : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                float a = Hash(i), b = Hash(i + float2(1, 0)), c = Hash(i + float2(0, 1)), d = Hash(i + 1);
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // Gotas: em cada quadrado da grelha uma gota redonda, ou nenhuma.
            float Drops(float2 g, float many)
            {
                float2 cell = floor(g), f = frac(g) - 0.5;
                float r = Hash(cell);
                float2 o = (float2(Hash(cell + 7.1), Hash(cell + 3.7)) - 0.5) * 0.5;
                float size = lerp(0.16, 0.32, Hash(cell + 1.3));
                return step(1 - many, r) * smoothstep(size, size * 0.4, length(f - o));
            }

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.color = v.color;
                // Cada máquina noutro momento, pelo sítio onde está: as iguais não mexem ao mesmo tempo.
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                o.color.g += frac(sin(dot(origin.xz, float2(12.9898, 78.233))) * 43758.5453);
                o.fogAndLight = FogAndLight(o.positionWS, o.positionCS, o.normalWS);
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float now = _Time.y;
                // Liga em 0,25 s e desliga em 0,4 s; o que cai ainda leva um pouco a acabar, conforme a distância.
                float delay = i.uv.y * 0.6;
                half on = saturate((now - _OnAt - delay * 0.3) / 0.25);
                if (_OffAt > _OnAt) on = 1 - saturate((now - _OffAt - delay) / 0.4);
                float t = now + i.color.g * 17.0;
                float d = i.uv.y;
                float kind = i.color.r;
                float3 n = normalize(i.normalWS);
                if (!front) n = -n;
                half3 albedo = _BaseColor.rgb;
                half alpha, smooth = 0.96;

                if (kind < 0.12)
                {
                    // Jato: riscos finos a correr muito depressa para baixo; abre e fica mais branco longe do bico.
                    float a = Noise(float2(i.uv.x * 7, d * 90 - t * 160));
                    float b = Noise(float2(i.uv.x * 13 + 3, d * 300 - t * 420));
                    float streak = a * 0.6 + b * 0.4;
                    float far = saturate(d / 0.25);
                    alpha = (0.5 + 0.5 * streak) * lerp(1.0, 0.55, far);
                    albedo = lerp(_BaseColor.rgb, _Foam.rgb, saturate(far * 0.8 + streak * 0.35));
                    // Borda mais clara, como num tubo de água.
                    float edge = 1 - abs(dot(n, GetWorldSpaceNormalizeViewDir(i.positionWS)));
                    alpha = saturate(alpha + edge * 0.35);
                }
                else if (kind < 0.37)
                {
                    // Salpico em leque: gotas a sair do meio para fora e riscos de água, mais ralos no fim.
                    float len = max(i.color.b, 0.01);
                    float g1 = Drops(float2(i.uv.x * 38, d / len * 9 - t * 6.5), 0.5);
                    float g2 = Drops(float2(i.uv.x * 61 + 0.5, d / len * 15 - t * 9.0), 0.35);
                    float sheet = Noise(float2(i.uv.x * 24, d / len * 6 - t * 5)) * saturate(1 - d / len * 1.6);
                    alpha = saturate((max(g1, g2 * 0.8) + sheet * 0.6) * 1.25) * saturate(1 - d / len);
                    albedo = lerp(_BaseColor.rgb, _Foam.rgb, 0.6);
                }
                else if (kind < 0.62)
                {
                    // Névoa: manchas suaves que sobem devagar.
                    float2 q = i.uv * float2(3, 2.2) + float2(t * 0.07, -t * 0.25);
                    float m = Noise(q) * 0.6 + Noise(q * 2.3 + 5) * 0.4;
                    float soft = saturate(1 - abs(i.uv.x - 0.5) * 2) * saturate(1 - i.uv.y);
                    alpha = saturate(m * 1.4 - 0.3) * soft * 0.5;
                    albedo = _Foam.rgb;
                    smooth = 0.3;
                }
                else
                {
                    // Água parada (no tanque, no vidro) ou a escorrer numa parede: ondas que correm e brilho.
                    float2 q = i.positionWS.xz * 28;
                    float h1 = Noise(q + float2(t * 1.6, t * 0.9));
                    float h2 = Noise(q * 2.2 - float2(t * 1.2, -t * 1.4));
                    float up = saturate(abs(n.y));
                    float3 bump = float3(h1 - 0.5, 0, h2 - 0.5) * 0.45 * up;
                    n = normalize(n + bump);
                    alpha = 0.16 + 0.14 * h1 + 0.08 * h2;
                    // Na parede, fios de água a escorrer.
                    float run = Noise(float2((i.positionWS.x + i.positionWS.z) * 70, i.positionWS.y * 5 + t * 0.9));
                    alpha = lerp(saturate(smoothstep(0.55, 0.8, run) * 0.6 + 0.05), alpha, up);
                    float milk = i.color.b;
                    albedo = lerp(_BaseColor.rgb * 0.7, _Milk.rgb, milk);
                    alpha = lerp(alpha, 0.55 + 0.2 * h1, milk);
                    smooth = lerp(0.97, 0.8, milk);
                }

                alpha *= i.color.a * on;
                float far2 = length(i.positionWS - GetCameraPositionWS());
                alpha *= saturate((_Far - far2) / (_Far * 0.25));
                clip(alpha - 0.004);

                Surface s;
                s.albedo = albedo;
                s.metallic = 0;
                s.smoothness = smooth;
                s.occlusion = 1;
                half4 lit = Shade(s, n, i.positionWS, i.positionCS, i.fogAndLight);
                return half4(lit.rgb, saturate(alpha));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
