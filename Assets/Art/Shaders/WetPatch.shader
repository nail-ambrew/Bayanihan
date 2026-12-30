// Bayanihan/WetPatch: where the fire hose has been. Dark, ragged patches on the ground with the sky in them, and dark streaks
// that run down walls. All patches are one mesh (WetGround): uv = -1..1 across the patch, z and w = its half width and its height
// in metres; colour r = 1 on a wall, g = its own seed, a = how wet it is. No texture and no depth buffer.
Shader "Bayanihan/WetPatch"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+4" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "BayanihanWeather.hlsl"

            struct In { float4 p : POSITION; float3 n : NORMAL; float4 uv : TEXCOORD0; half4 c : COLOR; };
            struct Out { float4 p : SV_POSITION; float4 uv : TEXCOORD0; float3 ws : TEXCOORD1; half3 n : TEXCOORD2; half4 c : TEXCOORD3; half fog : TEXCOORD4; };

            Out Vert(In i)
            {
                Out o;
                o.ws = TransformObjectToWorld(i.p.xyz);
                o.p = TransformWorldToHClip(o.ws);
                o.uv = i.uv;
                o.n = TransformObjectToWorldNormal(i.n);
                o.c = i.c;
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
                float seed = i.c.g * 97, wet = i.c.a;
                float2 metres = i.uv.xy * float2(i.uv.z, i.uv.w * 0.5) + seed;
                half3 view = normalize(_WorldSpaceCameraPos - i.ws), n = normalize(i.n);
                half3 sky = BayanihanSkyGradient(reflect(-view, n));
                half edge = pow(1 - saturate(dot(n, view)), 5.0h), shape, shine;
                if (i.c.r > 0.5)
                {
                    // Each streak runs its own way down; the splash at the top joins them.
                    float down = (1 - i.uv.y) * 0.5, streak = Noise(float2(metres.x * 9, seed)) * 0.7 + Noise(float2(metres.x * 23, seed + 5)) * 0.3;
                    metres.y = seed - down * i.uv.w;          // from the top, or the pattern slides while it runs further down
                    float reach = 0.25 + 0.85 * streak;
                    float side = abs(i.uv.x) + (Noise(metres * 3.1) - 0.5) * 0.5;
                    shape = saturate((reach - down) * 5) * saturate((1 - side) * 3) * saturate((1 - abs(i.uv.x)) * 6);
                    shape *= saturate(down * i.uv.w * 4 - side * side * 1.1 + (streak - 0.5) * 0.8);
                    float run = Noise(float2(metres.x * 17, metres.y * 2.2 + _Time.y * 2.0));
                    shine = (0.05h + 0.30h * edge + 0.35h * run * run * run) * smoothstep(0.55, 0.9, wet);
                }
                else
                {
                    float r = length(i.uv.xy) + (Noise(metres * 1.7) * 0.65 + Noise(metres * 5.3) * 0.35 - 0.5) * 0.8;
                    shape = 1 - smoothstep(0.55, 0.92, r);
                    shape *= saturate((1 - max(abs(i.uv.x), abs(i.uv.y))) * 8);
                    half pool = (1 - smoothstep(0.30, 0.52, r)) * smoothstep(0.35, 0.8, wet);       // water stands in the middle of it
                    shine = (0.06h + 0.85h * edge) * pool + 0.12h * edge;
                }
                half dark = shape * saturate(wet * 1.4) * 0.82h;
                shine *= shape * saturate(wet * 4);
                half alpha = saturate(dark + shine);
                half3 c = lerp(half3(0.022, 0.021, 0.022), sky, shine / max(dark + shine, 0.001h));
                c = MixFog(c, i.fog);
                return half4(c * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
