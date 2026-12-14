Shader "AMPLIFY/SCR Motion Score"
{
    Properties
    {
        _Atlas ("Motion atlas", 2D) = "black" {}
        _RestTile ("Rest tile", Vector) = (1, 1, 0, 0)
        _QuietTile ("Quiet motion tile", Vector) = (1, 1, 0, 0)
        _PulseTile ("Pulse motion tile", Vector) = (1, 1, 0, 0)
        _PulseMix ("Pulse mix", Float) = 0
        _PulseStrength ("Pulse strength", Float) = 0
        _Reduction ("SCR reduction", Float) = 0
        _RimScale ("SCR rim scale", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Blend One One
        ColorMask RGB
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Atlas);
            SAMPLER(sampler_Atlas);
            CBUFFER_START(UnityPerMaterial)
                float4 _RestTile, _QuietTile, _PulseTile;
                float _PulseMix, _PulseStrength, _Reduction, _RimScale;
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
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half3 SampleTile(float2 uv, float4 tile)
            {
                return SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, uv * tile.xy + tile.zw).rgb;
            }

            half3 ExtractRim(half3 color, float radius)
            {
                // The atlas rim is lavender (red exceeds green). The interior strands are blue-green.
                half lavender = smoothstep(0.0, 0.035, color.r - color.g);
                half nearRim = smoothstep(0.66, 0.70, radius) * (1 - smoothstep(0.92, 0.95, radius));
                return color * lavender * nearRim;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 rest = SampleTile(input.uv, _RestTile);
                half3 quiet = SampleTile(input.uv, _QuietTile) - rest;
                half3 pulse = SampleTile(input.uv, _PulseTile) - rest;

                // The two membrane centres in the 672 x 368 atlas tile.
                float2 center = float2(input.uv.x < 0.5 ? 172.0 / 672.0 : 500.0 / 672.0, 168.0 / 368.0);
                float2 offset = input.uv - center;
                float radius = length(offset * float2(672.0, 368.0 / 0.88) / 160.0);
                half interior = 1 - smoothstep(0.60, 0.68, radius);

                half3 motion = lerp(quiet * lerp(0.26, 0.07, _Reduction), pulse * _PulseStrength, _PulseMix);
                half3 restRim = ExtractRim(rest, radius);
                // Sample the same rim relative to each membrane centre. Labels and interior stay in place.
                float2 rimUv = center + offset / _RimScale;
                half3 movingRim = ExtractRim(SampleTile(rimUv, _RestTile), radius / _RimScale);
                half3 body = (rest - restRim) * (1 - interior * _Reduction * 0.70);
                return half4(saturate(body + motion + restRim * 0.10 + movingRim * 0.90), 1);
            }
            ENDHLSL
        }
    }
}
