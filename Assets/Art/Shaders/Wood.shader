// Madeira feita por cálculo: um tronco com anéis à volta da medula, cortado pela superfície da peça.
// O veio comprido e os topos com anéis aparecem sozinhos, sem costuras, em qualquer forma.
// A malha traz em TEXCOORD1 a posição dentro do tronco (veio ao longo de Z, medula em XY = 0) e na cor:
// R = quanto a face corta o veio, G = tom escuro, B = desgaste.
Shader "Factory/Wood"
{
    Properties
    {
        [MainColor] _BaseColor("Cor (tinta ou tom)", Color) = (1, 1, 1, 1)
        _Early("Madeira clara do anel", Color) = (0.82, 0.62, 0.39, 1)
        _Late("Madeira escura do anel", Color) = (0.53, 0.31, 0.15, 1)
        _Smoothness("Brilho", Range(0, 1)) = 0.25
        _Bump("Relevo", Range(0, 0.02)) = 0.004
        _Rough("Serrado em bruto", Range(0, 1)) = 1
        _Paint("Tinta", Range(0, 1)) = 0
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        half4 _Early;
        half4 _Late;
        half _Smoothness;
        float _Bump;
        half _Rough;
        half _Paint;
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
            #include "FactoryPasses.hlsl"
            #include "WoodGrain.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float3 trunk : TEXCOORD1;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 trunk : TEXCOORD2;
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
                // O jogo pode dar um número a cada peça, para não saírem todas da mesma tábua.
                o.trunk = OtherPlank(v.trunk, unity_RendererUserValue);
                o.color = v.color;
                o.fogAndLight = FogAndLight(o.positionWS, o.positionCS, o.normalWS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                WoodSample w = SampleWood(i.trunk, i.color.r, _Rough, _Early.rgb, _Late.rgb);

                // Madeira velha das paletes e prateleiras: mais escura e acinzentada.
                half3 wood = w.color * lerp(half3(1, 1, 1), half3(0.42, 0.36, 0.31), i.color.g);
                wood = lerp(wood, Luminance(wood) * half3(0.98, 0.94, 0.88), i.color.b * 0.55);
                wood *= PlankTone(unity_RendererUserValue);

                // A tinta tapa a cor, mas o veio nota-se por baixo e os poros ficam mal cobertos.
                half3 paint = _BaseColor.rgb * (1 - 0.16 * w.late - 0.14 * (1 - w.fibre)) * (1.04 - 0.1 * w.blotch);
                paint = lerp(paint, wood * 0.8, w.pore * 0.22);

                // Relevo a partir da altura (Mikkelsen), sem precisar de tangentes.
                float3 n = SafeNormalize(i.normalWS);
                float3 dx = ddx(i.positionWS), dy = ddy(i.positionWS);
                float3 r1 = cross(dy, n), r2 = cross(n, dx);
                float det = dot(dx, r1), h = w.height * _Bump;
                n = SafeNormalize((abs(det) + 1e-12) * n - sign(det) * (ddx(h) * r1 + ddy(h) * r2));

                Surface s;
                s.albedo = lerp(wood * _BaseColor.rgb, paint, _Paint);
                s.metallic = 0;
                s.smoothness = _Smoothness * (0.75 + 0.5 * w.late * (1 - _Paint)) - 0.12 * w.pore - 0.08 * i.color.r * (1 - _Paint);
                s.occlusion = 1 - 0.35 * w.pore * (1 - 0.5 * _Paint);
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
