// Chãos da fábrica. A cor e o brilho vêm de uma textura, o relevo de outra, e uma terceira, comum a todos e
// com outro tamanho, dá o uso: R = pneus, G = óleo, B = nuvens largas, A = riscos. Os polidos refletem a fábrica,
// vista por uma câmara espelhada (FloorMirror). A cor da malha pinta zonas; com alfa 0 é tinta, que se gasta.
Shader "Factory/Floor"
{
    Properties
    {
        [MainTexture] _BaseMap("Cor e brilho", 2D) = "white" {}
        [NoScaleOffset] _Detail("Relevo e falhas", 2D) = "grey" {}
        [NoScaleOffset] _Use("Uso", 2D) = "black" {}
        _UseSize("Tamanho do uso", Float) = 12.8
        _Relief("Relevo", Range(0, 2)) = 1
        _Metallic("Metal", Range(0, 1)) = 0
        _Smoothness("Brilho", Range(0, 1)) = 0.5
        _Vary("Tons largos", Range(0, 1)) = 0.2
        _Tyres("Pneus", Range(0, 1)) = 0.5
        _Stains("Óleo", Range(0, 1)) = 0.5
        _StainColor("Cor do óleo", Color) = (0.4, 0.38, 0.36, 1)
        _Scuffs("Riscos", Range(0, 1)) = 0.3
        _ScuffColor("Cor dos riscos", Color) = (0.7, 0.7, 0.7, 1)
        _Mirror("Reflexo", Range(0, 6)) = 0
        // Com alfa acima de zero, a cor da textura aproxima-se desta: chão mais claro e mais liso. A zero fica como era.
        _Plain("Cor lisa", Color) = (0.7, 0.71, 0.72, 0)
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _StainColor;
        half4 _ScuffColor;
        float _UseSize;
        half _Relief;
        half _Metallic;
        half _Smoothness;
        half _Vary;
        half _Tyres;
        half _Stains;
        half _Scuffs;
        half _Mirror;
        half4 _Plain;
    CBUFFER_END
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #define FACTORY_FORWARD
            // O brilho do chão tem as barras dele.
            #define FACTORY_OWN_GLOSS
            #include "FactoryPasses.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
            TEXTURE2D(_Use); SAMPLER(sampler_Use);
            // A fábrica vista ao espelho. Nome próprio e fora do material: é igual para todos os chãos.
            TEXTURE2D(_FloorMirrorMap); SAMPLER(sampler_FloorMirrorMap);
            float4 _FloorMirrorSize;
            // Ligado só no mapa de testes, por LineMap, até ser aprovado para o jogo.
            half _FloorFair;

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
                float4 uv : TEXCOORD2;
                half4 color : TEXCOORD3;
                half4 fogAndLight : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv.xy = TRANSFORM_TEX(v.uv, _BaseMap);
                o.uv.zw = v.positionOS.xz / _UseSize;
                o.color = v.color;
                o.fogAndLight = FogAndLight(o.positionWS, o.positionCS, o.normalWS);
                return o;
            }

            /// O reflexo, mais desfocado quanto mais baço for o chão.
            half4 Mirrored(float2 screen, half2 slope, half rough)
            {
                // A câmara espelhada vê tudo de pernas para o ar.
                float2 uv = float2(screen.x, 1 - screen.y) + slope * float2(0.05, 0.12);
                // Num chão a sério o reflexo estica-se na vertical.
                float lod = 1 + rough * 13 / (1 + rough * 3);
                float2 spread = _FloorMirrorSize.xy * exp2(lod) * float2(0.7, 1.9);
                static const float2 taps[8] =
                {
                    float2(-0.33, -0.94), float2(0.71, -0.62), float2(-0.95, -0.19), float2(0.18, -0.21),
                    float2(0.97, 0.24), float2(-0.42, 0.37), float2(0.36, 0.86), float2(-0.74, 0.83)
                };
                half4 c = 0;
                for (int i = 0; i < 8; i++) c += SAMPLE_TEXTURE2D_LOD(_FloorMirrorMap, sampler_FloorMirrorMap, uv + taps[i] * spread, lod);
                return c * 0.125;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy);
                half4 detail = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, i.uv.xy);
                half4 use = SAMPLE_TEXTURE2D(_Use, sampler_Use, i.uv.zw);
                // Outra vez o uso, maior e de lado, para nada se repetir à vista.
                half4 wide = SAMPLE_TEXTURE2D(_Use, sampler_Use, i.uv.wz * float2(-0.37, 0.37) + 0.41);

                // Tinta das faixas: falha onde os pneus passam e aos salpicos.
                half paint = 1 - i.color.a;
                clip(0.8 - paint * (smoothstep(0.55, 1, detail.b * 0.7 + use.b * 0.45) * 0.7 + use.r * 0.35 + use.a * 0.2));

                half tyre = use.r * _Tyres, oil = use.g * _Stains * smoothstep(0.3, 0.62, wide.b), scuff = use.a * _Scuffs;
                Surface s;
                s.albedo = lerp(base.rgb, _Plain.rgb, _Plain.a) * i.color.rgb * (1 + (wide.b + use.b - 1) * _Vary);
                s.albedo *= lerp(half3(1, 1, 1), _StainColor.rgb, oil);
                s.albedo *= 1 - tyre * 0.6;
                s.albedo = lerp(s.albedo, _ScuffColor.rgb * lerp(half3(1, 1, 1), i.color.rgb, 0.6), scuff);
                s.metallic = _Metallic * (1 - oil * 0.4);
                half gloss = base.a * _Smoothness;
                s.smoothness = saturate(gloss + oil * (0.55 - gloss) * 0.6 - tyre * 0.35 * gloss - scuff * 0.3 * gloss + (use.b - 0.5) * 0.12 * _Vary);
                s.occlusion = 1;

                // Eixos da textura tirados dos píxeis vizinhos, para funcionar com os blocos virados.
                float3 n = SafeNormalize(i.normalWS);
                float3 px = ddx(i.positionWS), py = ddy(i.positionWS);
                float2 ux = ddx(i.uv.xy), uy = ddy(i.uv.xy);
                float3 a = cross(py, n), b = cross(n, px);
                float3 t = a * ux.x + b * uy.x, bt = a * ux.y + b * uy.y;
                float size = rsqrt(max(max(dot(t, t), dot(bt, bt)), 1e-24)) * sign(dot(px, a));
                half2 slope = (detail.rg * 2 - 1) * _Relief;
                float3 lean = (t * slope.x + bt * slope.y) * size;
                n = normalize(n + lean);
                half4 c = Shade(s, n, i.positionWS, i.positionCS, i.fogAndLight);

                // O espelho só serve o chão à altura dele.
                if (_Mirror * _FloorMirrorSize.z > 0 && abs(i.positionWS.y - _FloorMirrorSize.w) < 0.05)
                {
                    float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                    half rough = 1 - s.smoothness;
                    half3 f0 = lerp(half3(0.04, 0.04, 0.04), s.albedo, s.metallic);
                    half3 fresnel = f0 + (max(half3(s.smoothness, s.smoothness, s.smoothness), f0) - f0) * Pow4(1 - saturate(dot(n, view)));
                    // Inclinação vista do ecrã: para os lados e para longe.
                    float3 right = SafeNormalize(cross(float3(0, 1, 0), view));
                    float2 bend = float2(dot(lean, right), dot(lean, cross(right, float3(0, 1, 0))));
                    half4 seen = Mirrored(GetNormalizedScreenSpaceUV(i.positionCS), bend, rough);
                    // Onde a câmara espelhada viu alguma coisa, troca o reflexo genérico pelo verdadeiro.
                    half3 plain = GlossyEnvironmentReflection(reflect(-view, n), rough, 1);
                    half3 share = min(fresnel * _Mirror * (1 - rough * rough), 0.5) * _FloorMirrorSize.z;
                    half3 taken = plain * fresnel;
                    // Tira-se só o reflexo genérico que lá foi posto. Na sombra e nos cantos ele já vinha reduzido, e
                    // tirar o valor inteiro dava menos que zero: o chão ficava preto, com manchas, por baixo das coisas.
                    if (_FloorFair > 0)
                    {
                        BRDFData brdf;
                        half alpha = 1;
                        InitializeBRDFData(s.albedo, s.metallic, half3(0, 0, 0), saturate(s.smoothness), alpha, brdf);
                        float3 r = reflect(-view, n);
                        bool room = _RoomProbe.w > 0 && all(i.positionWS > _RoomMin.xyz - 1) && all(i.positionWS < _RoomMax.xyz + 1);
                        half3 put = GlossyEnvironmentReflection(room ? half3(normalize(RoomReflection(r, i.positionWS))) : half3(r), brdf.perceptualRoughness, 1);
                        half shade = CreateAmbientOcclusionFactor(GetNormalizedScreenSpaceUV(i.positionCS), s.occlusion).indirectAmbientOcclusion;
                        taken = put * EnvironmentBRDFSpecular(brdf, Pow4(1 - saturate(dot(n, view)))) * shade;
                    }
                    c.rgb = max(0, c.rgb - taken * seen.a) * (1 - share * seen.a) + seen.rgb * share;
                }
                return c;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #define FACTORY_DEPTH
            #include "FactoryPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #define FACTORY_DEPTH_NORMALS
            #include "FactoryPasses.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
