// Bayanihan/Shimmer: hot air over a fire, on the same turning card as Bayanihan/Flame. It draws what is behind it again, a few
// centimetres off. It needs the camera's colour texture, which only the PC pipeline has: FireBody does not show it without.
Shader "Bayanihan/Shimmer"
{
    Properties
    {
        _Heat("Heat", Range(0, 1)) = 1
        _Speed("Speed", Float) = 1
        _Seed("Seed", Float) = 0
        _Out("Leans out (world)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+4" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half _Heat;
            float _Speed, _Seed;
            float4 _Out;
            CBUFFER_END
            float4 _BayanihanWind;

            struct In { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct Out { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 size : TEXCOORD1; };

            Out Vert(In i)
            {
                Out o;
                float3 at = TransformObjectToWorld(float3(0, 0, 0));
                float w = length(TransformObjectToWorldDir(float3(1, 0, 0), false)), h = length(TransformObjectToWorldDir(float3(0, 1, 0), false));
                float3 to = _WorldSpaceCameraPos - at;
                float3 right = normalize(float3(-to.z, 0, to.x) + float3(1e-4, 0, 0));
                float y = i.uv.y;
                float3 ws = at + right * i.p.x * w + float3(0, y * h, 0) + (_Out.xyz + _BayanihanWind.xyz * _BayanihanWind.w * 1.6 * h) * y * y;
                o.p = TransformWorldToHClip(ws);
                o.uv = i.uv;
                // Five centimetres in the world, as a share of the picture's height.
                o.size = float3(w, h, 0.025 * abs(UNITY_MATRIX_P._m11) / max(o.p.w, 1));
                return o;
            }

            float Hash(float2 p) { p = frac(p * float2(0.1031, 0.1130)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 Frag(Out i) : SV_Target
            {
                float t = _Time.y * _Speed, x = abs(i.uv.x * 2 - 1), y = i.uv.y;
                float2 q = i.uv * i.size.xy * float2(3.2, 1.8);
                float2 off = float2(Noise(q + float2(_Seed, -t * 2.2)), Noise(q + float2(_Seed + 19.7, -t * 1.7))) - 0.5;
                half mask = saturate((1 - x) * 2.5) * saturate((1 - y) * 1.6) * saturate(y * 5) * _Heat;
                float2 uv = GetNormalizedScreenSpaceUV(i.p) + off * 2 * mask * i.size.z * float2(_ScaledScreenParams.y / _ScaledScreenParams.x, 1);
                return half4(SampleSceneColor(uv), saturate(mask * 2));
            }
            ENDHLSL
        }
    }
}
