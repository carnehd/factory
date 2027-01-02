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
        [Toggle(_PHOTO)] _Photo("Cor de uma fotografia", Float) = 0
        [NoScaleOffset] _Side("Fotografia ao longo do veio", 2D) = "white" {}
        [NoScaleOffset] _End("Fotografia do topo", 2D) = "white" {}
        _SideScale("Repetições por unidade", Float) = 1
        _EndScale("Topos por unidade", Float) = 0.5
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
        float _SideScale;
        float _EndScale;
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
            #pragma shader_feature_local_fragment _ _PHOTO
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

            #if defined(_PHOTO)
            TEXTURE2D(_Side); SAMPLER(sampler_Side);
            TEXTURE2D(_End); SAMPLER(sampler_End);

            /// A mesma madeira, com a cor tirada de fotografias em vez de calculada: uma ao longo do veio, outra nos topos.
            WoodSample PhotoWood(float3 p, half end)
            {
                WoodSample o = (WoodSample)0;
                // Para que lado do tronco está virada a face. Nas peças redondas passa de um lado para o outro aos poucos.
                float3 face = abs(normalize(cross(ddx(p), ddy(p)) + 1e-12));
                half turn = smoothstep(0.35, 0.65, face.x / max(face.x + face.y, 1e-4));
                half3 x = SAMPLE_TEXTURE2D(_Side, sampler_Side, float2(p.y + 0.37, p.z) * _SideScale).rgb;
                half3 y = SAMPLE_TEXTURE2D(_Side, sampler_Side, float2(p.x, p.z + 0.43) * _SideScale).rgb;
                half3 side = lerp(y, x, turn);

                // Topo: a cor serrada da fotografia, com anéis finos à volta da medula e fendas de secagem.
                float2 q = p.xy + (float2(Noise(p.z * 0.6, 1), Noise(p.z * 0.6, 2)) - 0.5) * 0.1;
                float far = length(q), r = far + (Noise(float3(q * 2.2, 5)) - 0.5) * 0.07;
                float t = r * 34 + Noise(r * 5, 4) * 3, w = fwidth(t), f = frac(t);
                half late = smoothstep(0.2, 0.9, f) * (1 - smoothstep(1 - clamp(w, 0.08, 0.5), 1, f));
                late = lerp(0.33, late * (0.5 + 0.5 * Hash(float3(floor(t), 2, 2))), saturate(1.5 - 1.5 * w));
                float2 ray = q / max(far, 1e-3);
                float wide = fwidth(far), at = abs(Noise(float3(ray * 3.2, 3)) - 0.5) * far * 0.16;
                half crack = (1 - smoothstep(0.3, 1, at / max(0.003, wide))) * smoothstep(0.45, 0.75, Noise(float3(ray * 3, r * 2.2) + 9)) * smoothstep(0.02, 0.1, far) * saturate(1.3 - wide * 50);
                half3 top = SAMPLE_TEXTURE2D(_End, sampler_End, p.xy * _EndScale).rgb * (1.08 - 0.34 * late) * (1 - 0.55 * crack);

                o.color = lerp(side, top, smoothstep(0.4, 0.8, end));
                o.late = late * end;
                o.fibre = 0.5;
                o.pore = crack * end;
                o.blotch = 0.5;
                o.height = Luminance(o.color);
                return o;
            }
            #endif

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                #if defined(_PHOTO)
                WoodSample w = PhotoWood(i.trunk, i.color.r);
                #else
                WoodSample w = SampleWood(i.trunk, i.color.r, _Rough, _Early.rgb, _Late.rgb);
                #endif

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
                // Os declives saem em blocos de dois píxeis. Com a luz a pique da fábrica os lados ficavam com dentes escuros: ao longe o relevo apaga-se.
                float seen = lerp(1, saturate(1.3 - max(length(dx), length(dy)) / 0.0018), saturate(_SunMatte));
                n = SafeNormalize((abs(det) + 1e-12) * n - sign(det) * seen * (ddx(h) * r1 + ddy(h) * r2));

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
