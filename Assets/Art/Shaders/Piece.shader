// Ferro em bruto, ferro maquinado, areia e tinta por cima de metal ou vidro, nas peças da fábrica.
// Uma só textura de pormenor dá o relevo, as manchas e os riscos; as cores vêm do material.
Shader "Factory/Piece"
{
    Properties
    {
        [MainColor] _BaseColor("Tom", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _Detail("Pormenor (relevo, manchas, riscos)", 2D) = "grey" {}
        _Scale("Repetições por unidade", Float) = 1
        _Light("Cor clara", Color) = (0.6, 0.6, 0.6, 1)
        _Dark("Cor escura", Color) = (0.3, 0.3, 0.3, 1)
        _Relief("Relevo", Range(0, 2)) = 0.8
        _Broad("Relevo largo", Range(0, 2)) = 0.3
        _Metallic("Metal", Range(0, 1)) = 0
        _Smoothness("Brilho", Range(0, 1)) = 0.4
        _Uneven("Brilho irregular", Range(0, 1)) = 0.4
        _StainColor("Cor das manchas (ferrugem, humidade)", Color) = (0.4, 0.25, 0.15, 1)
        _Stain("Manchas", Range(0, 1)) = 0.3
        _MarkColor("Cor dos riscos ou grãos escuros", Color) = (0.7, 0.7, 0.7, 1)
        _Marks("Riscos", Range(0, 1)) = 0.5
        [Toggle] _Glows("Fica em brasa com um tom laranja", Float) = 0
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        half4 _Light;
        half4 _Dark;
        half4 _StainColor;
        half4 _MarkColor;
        float _Scale;
        half _Relief;
        half _Broad;
        half _Metallic;
        half _Smoothness;
        half _Uneven;
        half _Stain;
        half _Marks;
        half _Glows;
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
            #include "Piece.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float3 place : TEXCOORD1;
                float4 facing : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 place : TEXCOORD2;
                float4 facing : TEXCOORD3;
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
                o.place = OtherBlock(v.place, unity_RendererUserValue);
                o.facing = v.facing;
                o.fogAndLight = FogAndLight(o.positionWS, o.positionCS, o.normalWS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = SafeNormalize(i.normalWS);
                PieceSample d = SamplePiece(i.place, i.facing.xyz, _Scale, _Relief, _Broad);

                half spots = d.near.b * 0.7 + d.far.b * 0.3;
                half stain = smoothstep(0.5, 0.8, d.far.b * 0.6 + d.near.b * 0.4) * _Stain;
                half marks = d.near.a * _Marks;
                half3 color = lerp(_Dark.rgb, _Light.rgb, smoothstep(0.2, 0.8, spots));
                color = lerp(color, _StainColor.rgb, stain);
                color = lerp(color, _MarkColor.rgb, marks);

                Surface s;
                s.albedo = color * _BaseColor.rgb;
                s.metallic = lerp(_Metallic * (1 - stain), max(_Metallic, 0.6 * (1 - _Glows)), marks);
                s.smoothness = _Smoothness * (1 - stain * 0.6) + (spots - 0.5) * _Uneven;
                s.occlusion = 1 - stain * 0.15;
                half4 c = Shade(s, Bumped(n, d.slope, i.positionWS, i.place), i.positionWS, i.positionCS, i.fogAndLight);

                // Uma face plana virada para o sol ficava toda branca: acima de certo brilho comprime.
                c.rgb /= 1 + max(0, Luminance(c.rgb) - 0.42) * 1.7;

                // No forno o jogo puxa o tom para laranja: aí a areia dá luz própria.
                half heat = saturate((_BaseColor.r - _BaseColor.b) * 1.2) * _Glows;
                c.rgb += _BaseColor.rgb * _BaseColor.rgb * heat * (0.5 + spots);
                return c;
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
