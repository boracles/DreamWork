Shader "DreamWork/Spatial Backchannel Particles"
{
    Properties
    {
        [HideInInspector] _CueShape ("Cue Shape", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _CueShape;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                half proximity : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                output.color = input.color;
                output.proximity = smoothstep(0.45, 1.25, distance(positionWS, GetCameraPositionWS()));
                if (_CueShape < 0.5)
                {
                    // Hold: keep the current view clear, including when the listener turns.
                    float2 ndc = output.positionCS.xy / max(output.positionCS.w, 0.0001);
                    float edge = smoothstep(0.12, 0.96, length(ndc));
                    output.color.a *= lerp(0.32, 0.74, edge);
                }
                return output;
            }

            half ParticleOpacity(float2 p)
            {
                if (_CueShape < 0.5)
                {
                    float r2 = dot(p, p);
                    half haze = saturate(1.0 - r2);
                    return haze * haze;
                }
                if (_CueShape > 2.5)
                {
                    // Acknowledge: a soft bloom with no core or edge.
                    half glow = 1.0 - smoothstep(0.0, 1.0, dot(p, p));
                    return glow * glow;
                }
                if (_CueShape > 1.5)
                {
                    // Notice: a small bright centre in a soft glow. A hard point read as an eye.
                    float glint = dot(p, p);
                    return 0.45 * (1.0 - smoothstep(0.0, 0.30, glint)) + 0.55 * (1.0 - smoothstep(0.02, 1.0, glint));
                }

                float2 oval = p * float2(1.35, 1.07);
                float radiusSquared = dot(oval, oval);
                half core = 1.0 - smoothstep(0.0, 0.27, radiusSquared);
                half halo = 1.0 - smoothstep(0.02, 1.0, radiusSquared);
                return 0.40 * core + 0.60 * halo;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half opacity = ParticleOpacity(input.uv * 2.0 - 1.0);
                return half4(input.color.rgb, input.color.a * input.proximity * opacity);
            }
            ENDHLSL
        }
    }
}
