// What Bayanihan/Surface and Bayanihan/Foliage add to URP's Lit: rain on the surface, a mud line above the flood, the sky
// in wet places and (plants) the wind. Uses Lit's own properties and vertex stage, so the shadow and depth passes are Lit's.
#ifndef BAYANIHAN_SURFACE_INCLUDED
#define BAYANIHAN_SURFACE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
#include "BayanihanWeather.hlsl"

Varyings BayanihanVertex(Attributes input)
{
#if defined(BAYANIHAN_PLANT)
    UNITY_SETUP_INSTANCE_ID(input);
    // Bends with height above the flood; every plant leans at its own moment.
    float3 ws = TransformObjectToWorld(input.positionOS.xyz);
    float reach = saturate((ws.y - _BayanihanFloodY) * 0.22);
    float t = _Time.y * (1.4 + _BayanihanWind.w);
    float wave = sin(t + ws.x * 0.35 + ws.z * 0.27) + 0.5 * sin(t * 2.7 + ws.x * 1.9 + ws.y * 1.3);
    ws.xz += _BayanihanWind.xz * (wave + 0.8) * reach * reach * 0.11 * _BayanihanWind.w;
    input.positionOS.xyz = TransformWorldToObject(ws);
#endif
    return LitPassVertex(input);
}

#if defined(_BAYANIHAN_FACADE)
// Shops drawn on the plain blocks that stand in for buildings with no model yet: storeys, windows with grilles, roll-up
// doors at street level. uv is metres along the wall and up it (MapGeometry.Extrude).
void Facade(float2 uv, half3 normal, inout SurfaceData s)
{
    if (abs(normal.y) > 0.5h) { s.albedo *= 0.62h; return; }        // the roof slab
    const float bay = 3.6, storey = 3.3;
    float2 cell = floor(uv / float2(bay, storey)), q = uv - cell * float2(bay, storey);
    float pick = frac(sin(dot(cell, float2(12.99, 78.23))) * 43758.5);
    float soft = max(fwidth(uv.x), fwidth(uv.y)) * 0.7 + 0.004;
    bool shop = cell.y < 0.5 && pick > 0.35;
    float2 middle = shop ? float2(bay * 0.5, 1.25) : float2(bay * 0.5, 1.85), half_ = shop ? float2(1.35, 1.25) : float2(0.85, 0.62);
    float2 out_ = abs(q - middle) - half_;
    float edge = max(out_.x, out_.y);
    half opening = 1.0h - smoothstep(-soft, soft, edge), frame = (1.0h - smoothstep(-soft, soft, edge - 0.09)) - opening;
    half ribs = smoothstep(0.35h, 0.65h, abs(frac(q.y * 9.0) - 0.5h) * 2.0h) * saturate(0.06 / soft);
    float2 bars = abs(frac(q / float2(0.42, 0.62)) - 0.5) * float2(0.42, 0.62);
    half grille = 1.0h - smoothstep(0.018 - soft, 0.018 + soft, min(bars.x, bars.y));
    half3 shutter = lerp(half3(0.30, 0.31, 0.31), half3(0.20, 0.25, 0.29), step(0.7, pick)) * (0.82h + 0.18h * ribs);
    half3 glass = lerp(half3(0.035, 0.045, 0.05), half3(0.16, 0.16, 0.15), grille);
    s.albedo = lerp(s.albedo, s.albedo * 1.22h, frame);
    s.albedo = lerp(s.albedo, shop ? shutter : glass, opening);
    s.smoothness = lerp(s.smoothness, shop ? 0.4h : lerp(0.85h, 0.3h, grille), opening);
    half ledge = 1.0h - smoothstep(0.11 - soft, 0.11 + soft, abs(q.y - (q.y > storey * 0.5 ? storey : 0.0)));
    s.albedo *= lerp(1.0h, 1.16h, ledge * (1.0h - opening));
    s.albedo *= 0.94h + 0.06h * frac(pick * 7.0);
}
#endif

void BayanihanFragment(Varyings input, out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    SurfaceData s;
    InitializeStandardLitSurfaceData(input.uv, s);
#ifdef LOD_FADE_CROSSFADE
    LODFadeCrossFade(input.positionCS);
#endif
    InputData d;
    InitializeInputData(input, s.normalTS, d);

#if defined(_BAYANIHAN_FACADE)
    Facade(input.uv, d.normalWS, s);
#endif

    // Scenery is never louder than the people in it: at most 60% saturation (Docs/ART_BIBLE.md); 0.62 in linear colour is under that.
    half most = max(s.albedo.r, max(s.albedo.g, s.albedo.b)), least = min(s.albedo.r, min(s.albedo.g, s.albedo.b));
    half loud = (most - least) / max(most, 0.001h);
    s.albedo = lerp(dot(s.albedo, half3(0.3, 0.59, 0.11)).xxx, s.albedo, saturate(0.62h / max(loud, 0.001h)));

    float3 p = d.positionWS;
    half up = saturate(d.normalWS.y);

    // The mud line: a ragged brown band the flood has left, darkest where the wall is still soaked.
    float high = p.y - _BayanihanFloodY;
    float ragged = sin(p.x * 1.7 + p.z * 1.1) * 0.10 + sin(p.x * 4.3 - p.z * 3.7) * 0.05;
    half mud = (1.0h - smoothstep(0.25, 1.15 + ragged * 1.5, high)) * _BayanihanWet;
    half soaked = (1.0h - smoothstep(0.0, 0.22 + ragged * 0.5, high)) * _BayanihanWet;
#if defined(BAYANIHAN_PLANT)
    mud *= 0.4h; soaked *= 0.4h;
#endif
    s.albedo = lerp(s.albedo, s.albedo * half3(0.62, 0.52, 0.38) + half3(0.016, 0.011, 0.005), mud * 0.9h);

    // Rain: what soaks it up goes darker, what does not goes shiny. Tops more than sides.
    half porous = 1.0h - s.smoothness;
    half wet = max(_BayanihanWet * lerp(0.75h, 1.0h, up), soaked);
    s.albedo *= 1.0h - wet * porous * 0.5h;
#if defined(BAYANIHAN_PLANT)
    s.smoothness = lerp(s.smoothness, 0.3h, wet);
#else
    s.smoothness = lerp(s.smoothness, max(s.smoothness, lerp(0.42h, 0.78h, max(up, soaked))), wet);
#endif

    InitializeBakedGIData(input, d);
#if defined(BAYANIHAN_PLANT)
    d.bakedGI *= 1.15h;                             // leaves let light through
#endif
    half4 color = UniversalFragmentPBR(d, s);

    // The sky in the wet film. Lit's own reflection is off (the scenes have no baked one), so this is the only one.
    half ndv = saturate(dot(d.normalWS, d.viewDirectionWS));
    half grazing = pow(1.0h - ndv, 4.0h);
    half film = s.smoothness * s.smoothness * (lerp(0.05h, 0.2h, up * up * wet) + 0.55h * grazing) * _BayanihanSkyTop.a;     // standing water on tops
    half3 sky = BayanihanSkyGradient(reflect(-d.viewDirectionWS, d.normalWS));
    color.rgb += sky * film * s.occlusion * lerp(half3(1, 1, 1), s.albedo * 2.0h, s.metallic);

    color.rgb = MixFog(color.rgb, d.fogCoord);
    color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent(_Surface));
    outColor = color;
#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}
#endif
