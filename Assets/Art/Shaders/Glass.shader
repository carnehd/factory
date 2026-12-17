// Vidro: desenha as faces dos dois lados, para se ver o interior das peças ocas. Uma só passagem, para juntar muitas peças.
Shader "Factory/Glass"
{
    Properties
    {
        [MainColor] _BaseColor("Cor e transparência", Color) = (0.62, 0.86, 0.88, 0.34)
        _EdgeColor("Cor do vidro grosso", Color) = (0.09, 0.36, 0.27, 1)
        [NoScaleOffset] _Detail("Pormenor (ondas, bolhas, riscos)", 2D) = "grey" {}
        _Scale("Repetições por unidade", Float) = 0.9
        _Relief("Ondas", Range(0, 1)) = 0.05
        _Density("Verde por espessura", Range(0, 4)) = 0.9
        _Smoothness("Brilho", Range(0, 1)) = 0.95
        _Shine("Reflexo das janelas", Range(0, 4)) = 1.6
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        half4 _EdgeColor;
        float _Scale;
        half _Relief;
        half _Density;
        half _Smoothness;
        half _Shine;
    CBUFFER_END
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            // O fundo da peça está encostado ao tapete.
            Offset -1, -1
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #define FACTORY_FORWARD
            #include "FactoryPasses.hlsl"
            #include "Piece.hlsl"
            #include "Glass.hlsl"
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
            // Meia sombra: o vidro deixa passar parte da luz.
            #define FACTORY_HALF_SHADOW
            #include "FactoryPasses.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
