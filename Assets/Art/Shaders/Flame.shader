// Bayanihan/Flame: a body of fire on one upright card that turns to the viewer. The tongues are drawn from noise that climbs, so
// it is one quad, has a bright core and ragged edges, and leans with the wind the other shaders use. No texture and no depth
// buffer: the phone has neither to spare.
Shader "Bayanihan/Flame"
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
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+6" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half _Heat;
            float _Speed, _Seed;
            float4 _Out;
            CBUFFER_END
            float4 _BayanihanWind;

            struct In { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct Out { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float2 size : TEXCOORD1; half fog : TEXCOORD2; };

            Out Vert(In i)
            {
                Out o;
                float3 at = TransformObjectToWorld(float3(0, 0, 0));
                float w = length(TransformObjectToWorldDir(float3(1, 0, 0), false)), h = length(TransformObjectToWorldDir(float3(0, 1, 0), false));
                float3 to = _WorldSpaceCameraPos - at;
                float3 right = normalize(float3(-to.z, 0, to.x) + float3(1e-4, 0, 0));
                // A little towards the viewer, or the wall it comes out of cuts through it when seen from the side.
                // Embers stay where they lie: neither this nor the wind moves them much.
                float grown = saturate((_Heat - 0.45) * 4);
                // Not for a viewer indoors: there it would come through the wall and into the room.
                float away = length(to.xz);
                at.xz += to.xz / max(away, 0.01) * min(w * 0.3, away * 0.3) * lerp(0.35, 1, grown) * step(0, dot(to.xz, _Out.xz));
                float y = i.uv.y;
                float3 ws = at + right * i.p.x * w + float3(0, y * h, 0) + (_Out.xyz + _BayanihanWind.xyz * _BayanihanWind.w * 1.3 * h * _Heat * grown) * y * y;
                o.p = TransformWorldToHClip(ws);
                o.uv = i.uv;
                o.size = float2(w, h);
                o.fog = ComputeFogFactor(o.p.z);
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
                float t = _Time.y * _Speed;
                float2 q = float2((i.uv.x - 0.5) * i.size.x, i.uv.y * i.size.y);
                float x = i.uv.x * 2 - 1, y = i.uv.y;
                // A slow, wide noise bends the tongues, more the higher they are, so that they curl and do not only climb.
                float bend = Noise(q * float2(0.9, 0.8) + float2(_Seed, -t * 1.5)) - 0.5;
                q.x += bend * (0.2 + 0.9 * y);
                float n = Noise(q * float2(2.4, 0.95) + float2(_Seed, -t * 2.4)) * 0.64 + Noise(q * float2(5.6, 2.2) + float2(_Seed * 1.7, -t * 4.0)) * 0.36;
                float side = x + bend * 0.6 * y, side2 = side * side;
                // Fuel low down, tongues above, nothing at the card's edges.
                float body = _Heat * 0.42 + 0.86 - y * 1.4 - side2 * (0.35 + 0.5 * side2 + 0.8 * y) + (n - 0.5) * (0.75 + 2.1 * y);
                body -= (1 - saturate(y * 5)) * (0.25 + 0.5 * side2);
                body *= saturate((1 - abs(x)) * 4) * saturate((1 - y) * 4);
                // It starts at a different height all along, or its foot is a level line.
                // Embers sit on their sill: a low glow with no gap under it.
                float grown = saturate((_Heat - 0.45) * 4);
                float foot = (0.07 * smoothstep(0.66, 0.34, n) + 0.04 * x * x) * grown;
                half alpha = smoothstep(0.10, 0.28, body) * saturate((y - foot) * 8 + 0.12 * (1 - grown)), core = smoothstep(0.50, 1.12, body) * lerp(0.35, 1, grown);
                half3 c = lerp(half3(0.42, 0.045, 0.02), half3(1.0, 0.30, 0.04), smoothstep(0.10, 0.50, body));
                c = lerp(c, half3(1.45, 1.0, 0.42), core);
                c *= 1.25h;
                alpha *= 0.94h * saturate(_Heat * 6);
                c = MixFog(c, i.fog);
                return half4(c * alpha, alpha * lerp(0.9h, 0.6h, core));       // the core lets light through and adds to it
            }
            ENDHLSL
        }
    }
}
