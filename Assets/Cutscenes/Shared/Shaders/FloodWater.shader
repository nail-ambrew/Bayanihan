// Bayanihan/FloodWater: the muddy flood for gameplay and the cutscenes (URP).
//  - Colour goes from a murky shallow brown to a deep brown with the water's depth over what is under it.
//  - It mirrors the sky (the same function the sky is drawn with), and on High the houses too, found by stepping along the
//    reflected ray through the depth texture (_BAYANIHAN_MIRROR, set by WaterSurface).
//  - Foam gathers where the water meets walls, curbs and anything standing in it. That and the depth colour need URP's
//    depth texture; phones have none (_BayanihanDepth = 0) and get one even murk.
//  - Ripples from a noise map, plus rain rings near the camera that follow the storm (global _BayanihanRain, 0..1).
//  - The waves themselves are the WaterSurface mesh (moved on the CPU, the same heights the boat floats on).
//  - It is not drawn inside the boat (BayanihanHull.hlsl), whatever the waves do.
// The flood's height is the WaterSurface's, which the shared FloodLevel moves.
Shader "Bayanihan/FloodWater"
{
    Properties
    {
        _BaseColor ("Shallow colour (alpha = see-through)", Color) = (0.48, 0.42, 0.30, 0.55)
        _DeepColor ("Deep colour", Color) = (0.27, 0.22, 0.14, 0.92)
        _DepthFade ("Depth to full murk (m)", Float) = 1.4
        _FoamColor ("Foam colour", Color) = (0.86, 0.80, 0.68, 1)
        _FoamWidth ("Edge foam width (m)", Float) = 0.35
        _FoamNoise ("Foam break-up scale", Float) = 1.6
        _NoiseMap ("Noise (gb = ripple slope, a = foam)", 2D) = "gray" {}
        _Reflection ("Reflection strength", Range(0, 1)) = 0.85
        _RippleScale ("Ripple scale", Float) = 0.9
        _RippleStrength ("Ripple strength", Range(0, 1)) = 0.35
        _RainRings ("Rain ring strength", Range(0, 1)) = 0.8
        _Smoothness ("Smoothness", Range(0, 1)) = 0.78
        // Kept for older checks and material code that read the Lit shader's names: 1 = transparent.
        [HideInInspector] _Surface ("Surface", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        LOD 200

        Pass
        {
            Name "FloodWater"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _BAYANIHAN_MIRROR

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Assets/Art/Shaders/BayanihanWeather.hlsl"
            #include "Assets/Art/Shaders/BayanihanHull.hlsl"

            TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float _DepthFade;
                float _FoamWidth;
                float _FoamNoise;
                float _RippleScale;
                half _RippleStrength;
                half _Reflection;
                float4 _NoiseMap_ST;
                half _RainRings;
                half _Smoothness;
                float _Surface;
            CBUFFER_END
            half _BayanihanDepth;   // global: 1 when the camera has a depth texture


            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                float fog : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.screenPos = ComputeScreenPos(p.positionCS);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }

            // Expanding rings where drops land: one per cell, each on its own clock. Returns the slope (xz) of the rings.
            float2 rainRings(float2 xz, float t)
            {
                float2 slope = 0;
                const float cellSize = 0.8;
                float2 cell = floor(xz / cellSize);
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 c = cell + float2(x, y);
                    float r = hash21(c);
                    float life = frac(t * (0.9 + r * 0.6) + r * 7.0);
                    float2 centre = (c + 0.25 + 0.5 * float2(hash21(c + 3.1), hash21(c + 7.7))) * cellSize;
                    float2 d = xz - centre;
                    float dist = length(d);
                    float radius = life * 0.45;
                    float band = (dist - radius) * 28.0;
                    float ring = sin(band) * exp(-band * band * 0.08) * (1.0 - life);
                    slope += (dist > 1e-4 ? d / dist : 0) * ring;
                }
                return slope;
            }

#if defined(_BAYANIHAN_MIRROR)
            // Where a point is on screen and how far it is behind what is drawn there. False = off screen.
            bool probe(float3 p, out float2 uv, out float behind)
            {
                float4 clip = TransformWorldToHClip(p);
                uv = clip.xy / max(clip.w, 1e-4) * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                uv.y = 1.0 - uv.y;
                #endif
                behind = clip.w - LinearEyeDepth(SampleSceneDepth(saturate(uv)), _ZBufferParams);
                return clip.w > 0.0 && all(uv >= 0.0) && all(uv <= 1.0);
            }

            // Steps along the reflected ray until it goes behind something on screen, then takes its colour. a = how sure.
            half4 mirror(float3 from, float3 dir)
            {
                float len = 0.35, travelled = 0.3, clear = 0.0;
                [loop] for (int s = 0; s < 20; s++)
                {
                    float2 uv; float behind;
                    if (!probe(from + dir * travelled, uv, behind)) break;
                    if (behind > 0.0 && behind < len * 1.6 + 0.4)
                    {
                        // Halfway back and forth between the last clear step and this one, so the edge is not a staircase.
                        float far = travelled;
                        [unroll] for (int k = 0; k < 4; k++)
                        {
                            float mid = (clear + far) * 0.5;
                            probe(from + dir * mid, uv, behind);
                            if (behind > 0.0) far = mid; else clear = mid;
                        }
                        // A ray that only slipped behind something nearer is not a hit: it goes on.
                        probe(from + dir * far, uv, behind);
                        half touch = 1.0 - smoothstep(0.12, 0.3, behind);
                        if (touch > 0.0)
                        {
                            float2 rim = smoothstep(0.0, 0.12, uv) * smoothstep(0.0, 0.12, 1.0 - uv);
                            return half4(SampleSceneColor(uv), rim.x * rim.y * (1.0 - s / 22.0) * touch);
                        }
                    }
                    clear = travelled;
                    travelled += len;
                    len *= 1.25;
                }
                return 0;
            }
#endif

            half4 frag(Varyings i) : SV_Target
            {
                BayanihanKeepOutOfBoat(i.positionWS);
                float t = _Time.y;
                float3 toCam = GetWorldSpaceViewDir(i.positionWS);
                float dist = length(toCam);
                float3 v = toCam / max(dist, 1e-4);
                float2 xz = i.positionWS.xz;

                // The mesh's facets are softened, then ripples and rain rings bend what is left. All of it calms down far
                // away, where it would only shimmer.
                half calm = saturate(1.0 - dist / 160.0);
                half2 a = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, xz * _RippleScale * 0.11 + float2(t * 0.021, t * 0.013)).gb - 0.5h;
                half2 b = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, xz.yx * _RippleScale * 0.29 - float2(t * 0.037, t * 0.026)).gb - 0.5h;
                float2 ripple = (a * 1.1h + b * 0.8h) * _RippleStrength * (0.25 + 0.75 * calm);
                half rain = saturate(_BayanihanRain);
                half near = saturate(1.0 - dist / 22.0);
                [branch] if (rain * near > 0.01) ripple += rainRings(xz, t) * _RainRings * rain * near * 0.7;
                float3 n = normalize(lerp(float3(0, 1, 0), normalize(i.normalWS), 0.55) + float3(ripple.x, 0, ripple.y));

                // how deep the water is over whatever is under this pixel
                float2 uv = i.screenPos.xy / i.screenPos.w;
                float under = 1.2;
                if (_BayanihanDepth > 0.5)
                    under = max(0, LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams) - LinearEyeDepth(i.positionCS.z, _ZBufferParams));
                half murk = saturate(under / max(0.01, _DepthFade));
                half4 col = lerp(_BaseColor, _DeepColor, murk);

                // the mud's own colour, lit
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half shade = lerp(0.65h, 1.0h, sun.shadowAttenuation);
                half3 pale = lerp(sun.color, dot(sun.color, half3(0.3, 0.59, 0.11)).xxx, 0.55h * _BayanihanSkyTop.a);    // an orange sun turns brown water red
                half3 light = pale * (saturate(dot(n, sun.direction)) * 0.5h + 0.2h) * shade + SampleSH(n);
                half3 body = col.rgb * light;

                // foam: a broken line where it meets something
                half froth = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, xz * _FoamNoise * 0.13 + _BayanihanWind.xz * t * 0.02 + ripple * 0.15).a;
                half edge = 1.0h - saturate(under / max(0.01, _FoamWidth));
                // In patches: a shallow street is all "edge", and foam everywhere turns it into cobbles.
                half patch = smoothstep(0.5h, 0.72h, SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, xz * 0.045 + _BayanihanWind.xz * t * 0.004).r);
                half foam = saturate(edge * 1.5h - froth * 0.9h - 0.35h * (1.0h - patch)) * lerp(0.35h, 1.0h, patch) * _BayanihanDepth;

                // what it mirrors: the sky, darker low down where a town would stand; on High, the houses themselves
                float3 r = reflect(-v, n);
                r.y = abs(r.y);
                half3 mirrored;
                if (_BayanihanSkyTop.a > 0.5h)
                {
                    mirrored = BayanihanSky(normalize(r), sun.direction, TEXTURE2D_ARGS(_NoiseMap, sampler_NoiseMap));
                    mirrored *= lerp(_BayanihanDepth > 0.5h ? 0.55h : 0.95h, 1.0h, smoothstep(0.02h, 0.22h, r.y));
                    mirrored *= half3(1.0h, 0.90h, 0.76h);     // silt browns the grey sky
                }
                else mirrored = SampleSH(r);
            #if defined(_BAYANIHAN_MIRROR)
                float3 flatRay = reflect(-v, normalize(lerp(float3(0, 1, 0), n, 0.45)));
                flatRay.y = abs(flatRay.y);
                half4 seen = mirror(i.positionWS, normalize(flatRay));
                mirrored = lerp(mirrored, seen.rgb, seen.a);
            #endif
                half ndv = saturate(dot(n, v));
                half fresnel = lerp(0.10h, 0.92h, pow(1.0h - ndv, 3.0h)) * _Reflection;
                // Phones have no foam, no shore and no mirrored houses: more sky over darker silt, or the flood looks like soil.
                if (_BayanihanDepth < 0.5h) { fresnel = lerp(0.2h, 1.0h, pow(1.0h - ndv, 2.0h)) * _Reflection; body *= 0.75h; mirrored *= half3(1.0h, 0.92h, 0.80h); }

                // The sun on the water: hard sparks, and the soft path of light they lie in.
                half facing = saturate(dot(n, normalize(sun.direction + v)));
                half glint = pow(facing, 320.0) * 1.5h + pow(facing, 36.0) * 0.16h * _BayanihanSunGlow.a;
                half3 lit = lerp(body, mirrored, fresnel) + sun.color * glint * _Smoothness * sun.shadowAttenuation;
                lit = lerp(lit, _FoamColor.rgb * light, foam * _FoamColor.a);

                half alpha = saturate(max(col.a, foam * 0.9h) + fresnel * 0.6h);
                alpha *= _BayanihanDepth > 0.5h ? saturate(under * 14.0) : 1.0h;      // no hard line at the bank
                return half4(MixFogColor(lit, BayanihanFogColor(-v), i.fog), alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
