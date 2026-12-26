// Chapa pintada, aço, paredes e borracha. A cor vem da paleta (ou de uma textura própria, no tapete)
// e o resto de uma textura de pormenor: RG = relevo, B = manchas, A = riscos.
// A malha traz em TEXCOORD1 as coordenadas do pormenor, em unidades do mundo e presas ao modelo,
// e no vermelho da cor as arestas, que é onde a tinta salta primeiro.
Shader "Factory/Surface"
{
    Properties
    {
        [MainTexture] _BaseMap("Cor", 2D) = "white" {}
        [MainColor] _BaseColor("Tom", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _Detail("Pormenor (relevo, manchas, riscos)", 2D) = "grey" {}
        _Scale("Repetições por unidade", Float) = 1
        _OwnUv("Pormenor alinhado com a cor", Range(0, 1)) = 0
        _Relief("Relevo", Range(0, 2)) = 0.5
        _Dirt("Sujidade", Range(0, 1)) = 0.3
        _DirtColor("Cor da sujidade", Color) = (0.35, 0.29, 0.22, 1)
        _Wear("Desgaste", Range(0, 1)) = 0.5
        _WearColor("Cor por baixo", Color) = (0.52, 0.53, 0.54, 1)
        _WearMetallic("Metal por baixo", Range(0, 1)) = 0.7
        _Foot("Sujidade junto ao chão", Range(0, 1)) = 0
        _Metallic("Metal", Range(0, 1)) = 0
        _Smoothness("Brilho", Range(0, 1)) = 0.3
        _Uneven("Brilho irregular", Range(0, 1)) = 0.3
        _Cutout("Recorte pelo alfa da cor", Range(0, 1)) = 0
        // Atravessa vários andares e corta-se pelo teto do que está à vista (ver Storey).
        [HideInInspector] _Storey("Cortado pelo teto", Float) = 0
        [HideInInspector] _Cull("Faces escondidas", Float) = 2
        // Rolos de um tapete: quanto rodou cada um, em voltas. O número do rolo vem na textura (ver RealBelt.Turn).
        [HideInInspector] _Rolls("Rolos", Float) = 0
        [HideInInspector] _Turn0("", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Turn1("", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Turn2("", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Turn3("", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Turn4("", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Turn5("", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Turn6("", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Turn7("", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Turn8("", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Turn9("", Vector) = (0, 0, 0, 0)
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor;
        half4 _DirtColor;
        half4 _WearColor;
        float _Scale;
        half _OwnUv;
        half _Relief;
        half _Dirt;
        half _Wear;
        half _WearMetallic;
        half _Foot;
        half _Metallic;
        half _Smoothness;
        half _Uneven;
        half _Cutout;
        float _Storey;
        float _Rolls;
        float4 _Turn0, _Turn1, _Turn2, _Turn3, _Turn4, _Turn5, _Turn6, _Turn7, _Turn8, _Turn9;
    CBUFFER_END

    // Altura do teto do andar à vista, ou zero para não cortar nada.
    float _StoreyTop;
    #define FACTORY_STOREY
    /// O que falta até ao corte: abaixo de zero não se desenha.
    float UnderCeiling(float y) { return _Storey > 0 && _StoreyTop > 0 ? _StoreyTop - y : 1; }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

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
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #define FACTORY_FORWARD
            #include "FactoryPasses.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Detail); SAMPLER(sampler_Detail);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 place : TEXCOORD1;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                // centroid: nas arestas muito finas a normal era tirada de fora da face e saíam pontos pretos.
                centroid float3 normalWS : TEXCOORD1;
                float4 uv : TEXCOORD2;
                half2 edgeAndHeight : TEXCOORD3;
                half4 fogAndLight : TEXCOORD4;
                float under : SV_ClipDistance0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.under = UnderCeiling(o.positionWS.y);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                float2 uv = v.uv;
                if (_Rolls > 0)
                {
                    float4 turns[10] = { _Turn0, _Turn1, _Turn2, _Turn3, _Turn4, _Turn5, _Turn6, _Turn7, _Turn8, _Turn9 };
                    uint roll = (uint)clamp(floor((uv.x + 0.5) * 0.5), 0, 39);
                    uv.y += turns[roll >> 2][roll & 3];
                }
                o.uv.xy = TRANSFORM_TEX(uv, _BaseMap);
                o.uv.zw = lerp(v.place * _Scale, o.uv.xy, _OwnUv);
                o.edgeAndHeight = half2(v.color.r, v.place.y);
                o.fogAndLight = FogAndLight(o.positionWS, o.positionCS, o.normalWS);
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                // Por dentro de uma peça cortada só se vê escuro, e só junto ao corte.
                if (!front) { clip(0.35 - i.under); return half4(0.035, 0.037, 0.04, 1); }
                #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.positionCS);
                #endif
                half4 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy);
                // Com recorte, o que a textura deixa transparente não se desenha: é a rede de arame.
                clip(color.a - _Cutout);
                half3 base = color.rgb * _BaseColor.rgb;
                half4 near = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, i.uv.zw);
                // A mesma textura muito maior: é o que se vê com a câmara longe.
                half4 far = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, i.uv.zw * lerp(0.23, 1, _OwnUv) + 0.37 * (1 - _OwnUv));

                half spots = near.b * 0.45 + far.b * 0.55;
                half foot = _Foot * saturate(1 - i.edgeAndHeight.y * 1.1) * (0.4 + spots);
                half dirt = saturate(smoothstep(0.45, 1.05, spots) * _Dirt * 1.6 + foot);
                // As arestas perdem a tinta aos bocados; no meio só há riscos.
                half edge = i.edgeAndHeight.x;
                half chips = smoothstep(0.64, 0.7, near.b * 0.75 + far.b * 0.35 + (near.r + near.g - 1) * 0.7);
                half wear = _Wear * saturate(edge * chips + near.a * 0.55);

                Surface s;
                s.albedo = base * (1 - (spots - 0.5) * 0.3 * _Dirt + (near.b - 0.5) * 0.3 * _Uneven - near.a * 0.12);
                s.albedo = lerp(s.albedo, s.albedo * _DirtColor.rgb * 1.6, dirt);
                s.albedo = lerp(s.albedo, _WearColor.rgb, wear);
                s.metallic = lerp(_Metallic, _WearMetallic, wear) * (1 - dirt * 0.6);
                s.smoothness = lerp(_Smoothness, 0.5, wear * 0.6) * (1 - dirt * 0.55) + (0.5 - spots) * _Uneven;
                s.occlusion = 1 - dirt * 0.15;

                // Eixos da textura tirados dos píxeis vizinhos, sem precisar de tangentes na malha.
                float3 n = SafeNormalize(i.normalWS);
                float3 px = ddx(i.positionWS), py = ddy(i.positionWS);
                float2 ux = ddx(i.uv.zw), uy = ddy(i.uv.zw);
                float3 a = cross(py, n), b = cross(n, px);
                float3 t = a * ux.x + b * uy.x, bt = a * ux.y + b * uy.y;
                float size = rsqrt(max(max(dot(t, t), dot(bt, bt)), 1e-24)) * sign(dot(px, a));
                half2 slope = (near.rg * 2 - 1) * _Relief;
                n = normalize(n + (t * slope.x + bt * slope.y) * size);
                return Shade(s, n, i.positionWS, i.positionCS, i.fogAndLight);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #define FACTORY_SHADOW
            #include "FactoryPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #define FACTORY_DEPTH
            #include "FactoryPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #define FACTORY_DEPTH_NORMALS
            #include "FactoryPasses.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
