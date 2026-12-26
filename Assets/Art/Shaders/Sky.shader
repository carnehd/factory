// Céu azul à volta da fábrica: mais claro no horizonte, com nuvens leves. Tudo por contas, sem imagens.
// Por baixo do horizonte continua azul, porque quase sempre se olha a fábrica de cima e não há chão lá fora.
Shader "Factory/Sky"
{
    Properties
    {
        _Top("Alto", Color) = (0.16, 0.42, 0.78, 1)
        _Horizon("Horizonte", Color) = (0.7, 0.85, 0.96, 1)
        _Low("Por baixo", Color) = (0.36, 0.62, 0.88, 1)
        _Cloud("Nuvens", Color) = (0.97, 0.98, 1, 1)
        _Cover("Quantas nuvens", Range(0, 1)) = 0.45
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Top;
                half4 _Horizon;
                half4 _Low;
                half4 _Cloud;
                half _Cover;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.dir = positionOS.xyz;
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half3 c = d.y >= 0 ? lerp(_Horizon.rgb, _Top.rgb, pow(saturate(d.y), 0.55)) : lerp(_Horizon.rgb, _Low.rgb, smoothstep(0, 0.45, -d.y));
                if (d.y > 0.02)
                {
                    // Uma camada de nuvens lá em cima, a andar muito devagar.
                    float2 p = d.xz / (d.y + 0.12) * 1.5 + _Time.y * 0.004;
                    float n = Noise(p) * 0.5 + Noise(p * 2.1 + 7.3) * 0.27 + Noise(p * 4.3 + 1.7) * 0.15 + Noise(p * 8.9 + 4.1) * 0.08;
                    half cloud = smoothstep(1 - _Cover, 1.32 - _Cover, n + 0.12) * smoothstep(0.02, 0.2, d.y);
                    c = lerp(c, _Cloud.rgb, cloud * 0.85);
                }
                // Um grão que não se vê, para o azul não ficar às riscas.
                c += (Hash(i.positionCS.xy) - 0.5) / 255;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
