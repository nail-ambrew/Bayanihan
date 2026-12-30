// Bayanihan/Sky: a gradient, a sun and drifting clouds, coloured by the weather's LightLook. The flood reflects the same
// function, so the two always match.
Shader "Bayanihan/Sky"
{
    Properties
    {
        _NoiseMap ("Noise (r = clouds)", 2D) = "gray" {}
        _Exposure ("Exposure", Range(0, 8)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "BayanihanWeather.hlsl"

            TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseMap_ST;
                half _Exposure;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                half3 col = BayanihanSky(dir, _MainLightPosition.xyz, TEXTURE2D_ARGS(_NoiseMap, sampler_NoiseMap));
                // Meets the fog at the horizon, so the far edge of the map never shows as a line.
                // Shafts of light fanning out from the sun, where the cloud lets them through.
                float3 sun = _MainLightPosition.xyz, right = normalize(cross(float3(0, 1, 0), sun) + 1e-4), over = cross(sun, right);
                float turn = atan2(dot(dir, over), dot(dir, right)), near = saturate(dot(dir, sun));
                half shaft = SAMPLE_TEXTURE2D_LOD(_NoiseMap, sampler_NoiseMap, float2(turn * 0.15915, _Time.y * 0.003), 0).r;      // once round, so it meets itself
                col += _BayanihanSunGlow.rgb * _BayanihanSunGlow.a * smoothstep(0.42, 0.8, shaft) * near * near * near * smoothstep(1.0, 0.93, near) * 0.6;
                col = lerp(col, BayanihanFogColor(dir), 1.0 - smoothstep(-0.02, 0.10, dir.y));
                return half4(col * _Exposure, 1);
            }
            ENDHLSL
        }
    }
}
