Shader "DreamWork/Spatial Backchannel Surface"
{
    Properties
    {
        [HideInInspector] _ListeningCue ("Listening Cue", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Cull Off

        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ListeningCue;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 restPosition : TEXCOORD0;
                float3 normalOS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float FoldHeight(float3 p)
            {
                return 0.88 + 0.087 * p.x * p.x + 0.035 * p.z * p.z
                    + 0.11 * sin(0.82 * p.z + 0.54 * p.x);
            }

            float SurfaceResponse(float3 p)
            {
                float cue = _ListeningCue.y;
                if (cue < 0.5)
                    return 0.0;

                float coordinate;
                float coverage;

                if (cue < 1.5) // Continue: a resting breath (z) and one ripple (w) climbing the walls away from the listener.
                {
                    coordinate = length(p - float3(0.18, 0.94, 0.13));
                    coverage = smoothstep(0.9, 1.6, p.y) * (1.0 - smoothstep(3.0, 4.0, p.y))
                        * smoothstep(-2.87, -0.87, p.z);
                    float ripple = 1.0 - smoothstep(0.0, 1.4, abs(_ListeningCue.x - coordinate));
                    return coverage * (0.20 * _ListeningCue.z + 0.46 * _ListeningCue.w * ripple);
                }
                else if (cue < 2.5) // Notice: light opens outward from where the reclined listener looks and stays up.
                {
                    coordinate = length(p - float3(0.18, 3.6, 2.4));
                    coverage = smoothstep(1.0, 1.8, p.y) * smoothstep(-2.87, -0.87, p.z);
                    float offset = (_ListeningCue.x - coordinate) / _ListeningCue.z;
                    float lifted = smoothstep(0.0, 1.0, offset + 0.5);
                    return coverage * _ListeningCue.w * max(0.9 * (1.0 - smoothstep(0.0, 1.0, abs(offset))), 0.5 * lifted);
                }
                else // Acknowledge: warmth creeps down the walls and pools low around the seat (w carries the beats).
                {
                    coordinate = length(p - float3(0.18, 0.5, 0.65));
                    coverage = 1.0 - smoothstep(2.6, 3.8, p.y);
                    float offset = (coordinate - _ListeningCue.x) / 0.9;
                    float pooled = smoothstep(0.0, 1.0, offset + 0.5) * (1.0 - smoothstep(1.2, 3.6, coordinate));
                    float floorLight = coverage * max(0.8 * (1.0 - smoothstep(0.0, 1.0, abs(offset))), pooled);
                    float level = p.y - 0.34 * length(p.xz);
                    float wallLight = smoothstep(0.65, 1.55, p.y) * (1.0 - smoothstep(0.0, 1.32, abs(level - _ListeningCue.z)));
                    return _ListeningCue.w * max(floorLight, 0.48 * wallLight);
                }
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 p = input.positionOS.xyz;
                float foldOffset = p.y - FoldHeight(p);
                float foldFlex = exp(-1.8 * foldOffset * foldOffset);
                float floorWeight = smoothstep(0.03, 0.65, p.y);
                float flex = (0.010 + 0.026 * foldFlex) * lerp(0.25, 1.0, floorWeight);
                float3 position = p - input.normalOS * flex * SurfaceResponse(p);
                output.positionWS = TransformObjectToWorld(position);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.restPosition = p;
                output.normalOS = input.normalOS;
                return output;
            }

        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Normals
            #pragma multi_compile_instancing
            half4 Normals(Varyings input) : SV_Target
            {
                return half4(TransformObjectToWorldNormal(input.normalOS), 0);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            half4 Depth(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half3 DiffuseLight(Light source, half3 normalWS)
            {
                return source.color * (source.distanceAttenuation * source.shadowAttenuation
                    * saturate(dot(normalWS, source.direction)));
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + float3(0.11, 0.37, 0.19));
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x);
                float b = lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x);
                float c = lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x);
                float d = lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x);
                return lerp(lerp(a, b, f.y), lerp(c, d, f.y), f.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 p = input.restPosition;
                float3 n = normalize(input.normalOS);
                float response = SurfaceResponse(p);
                float grain = Noise(p * float3(45.0, 62.0, 55.0));
                float nap = Noise(p * float3(8.0, 15.0, 11.0));
                float mottling = Noise(p * float3(1.9, 2.7, 2.1));

                float3 ceilingLight = (p - float3(-0.65, 4.45, 0.8)) * float3(0.53, 0.75, 0.50);
                float canopy = exp(-dot(ceilingLight, ceilingLight)) * smoothstep(1.05, 4.35, p.y);
                float foldOffset = p.y - FoldHeight(p) - 0.10 * response;
                float wall = smoothstep(0.44, 1.12, p.y);
                float reflected = exp(-5.4 * foldOffset * foldOffset) * wall;
                float rim = exp(-6.2 * abs(p.y - 0.36 - 0.028 * p.x * p.x))
                    * smoothstep(2.8, 4.7, length(float2(p.x, 0.83 * p.z)));

                float2 seat = (p.xz - float2(0.18, 0.65)) / float2(1.70, 1.13);
                float seatRadius = length(seat);
                float seatLight = exp(-5.5 * (seatRadius - 0.98) * (seatRadius - 0.98))
                    * (0.79 + 0.21 * sin(1.9 * seat.x + 1.65 * seat.y + 1.2));
                float seatTop = exp(-1.9 * dot(seat, seat));
                float floor = 1.0 - smoothstep(0.72, 1.02, p.y);
                float slopeShadow = 0.70 + 0.33 * dot(n, normalize(float3(-0.41, 0.52, 0.75)));

                half3 linen = half3(0.579, 0.395, 0.265);
                half3 shadow = half3(0.241, 0.160, 0.105);
                half3 lamplight = half3(1.0, 0.80, 0.62);
                half3 reflectedLight = half3(1.0, 0.70, 0.51);
                half3 color = lerp(shadow, linen, saturate(0.47 + 0.18 * n.y));
                color *= lerp(0.51, 1.0, slopeShadow) * (0.78 + 0.25 * mottling + 0.12 * nap + 0.11 * grain);
                color += lamplight * (0.032 + 0.16 * canopy);
                color += reflectedLight * (0.074 * reflected + 0.040 * rim);
                color += reflectedLight * (0.094 * seatLight + 0.050 * seatTop) * floor * (0.87 + 0.13 * nap);
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                half3 normalWS = TransformObjectToWorldNormal(n);
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);
                half3 direct = DiffuseLight(GetMainLight(TransformWorldToShadowCoord(input.positionWS)), normalWS);
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    direct += DiffuseLight(GetAdditionalLight(lightIndex, input.positionWS, half4(1,1,1,1)), normalWS);
                LIGHT_LOOP_END
                color *= 0.084 * ao.indirectAmbientOcclusion + 0.19 * direct * ao.directAmbientOcclusion;
                float bounce = 0.013 + 0.016 * reflected + 0.012 * canopy + 0.011 * seatTop * floor;
                color += lamplight * bounce * response;
                // Acknowledge also warms the surface itself, so it reads as feeling rather than light.
                color += half3(1.0, 0.52, 0.30) * 0.035 * response * step(2.5, _ListeningCue.y);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
