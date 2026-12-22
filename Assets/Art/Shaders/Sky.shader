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
                col = lerp(col, unity_FogColor.rgb, 1.0 - smoothstep(-0.02, 0.10, dir.y));
                return half4(col * _Exposure, 1);
            }
            ENDHLSL
        }
    }
}
