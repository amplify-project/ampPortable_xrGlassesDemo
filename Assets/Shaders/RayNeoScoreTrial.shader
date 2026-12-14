Shader "AMPLIFY/RayNeo Score Trial"
{
    Properties
    {
        _Artwork ("Artwork", 2D) = "black" {}
        _HasArtwork ("Has Artwork", Float) = 0
        _Available ("Available", Float) = 0
        _OutlineWidth ("Outline Width", Float) = 0.5
        _Pulse ("SCR Pulse", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Artwork);
            SAMPLER(sampler_Artwork);
            CBUFFER_START(UnityPerMaterial)
                float _HasArtwork, _Available, _OutlineWidth, _Pulse;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings result = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(result);
                result.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                result.uv = input.uv;
                return result;
            }

            half4 frag(Varyings input) : SV_Target
            {
                const half3 background = half3(0.015, 0.02, 0.033);
                float2 p = input.uv - 0.5;
                if (_Available < 0.5)
                {
                    float mark = step(abs(p.x), 0.10) * step(abs(p.y), 0.006);
                    return half4(lerp(background, half3(0.72, 0.57, 0.38), mark), 1);
                }

                half3 color = background;
                if (_HasArtwork > 0.5)
                    color = lerp(background, SAMPLE_TEXTURE2D(_Artwork, sampler_Artwork, input.uv).rgb, 0.40);
                float edge = abs(length(p / float2(_OutlineWidth * 0.5, 155.0 / 768.0)) - 1);
                float outline = 1 - smoothstep(0.018, 0.029, edge);
                color = lerp(color, half3(0.79, 0.91, 1), outline);
                float center = length(p);
                color = lerp(color, background, 1 - smoothstep(0.042, 0.046, center));
                float pulse = _Pulse * (1 - smoothstep(0.022, 0.025, center));
                return half4(lerp(color, half3(0.40, 0.96, 0.86), pulse), 1);
            }
            ENDHLSL
        }
    }
}
