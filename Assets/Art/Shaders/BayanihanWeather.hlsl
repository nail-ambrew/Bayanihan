// The weather every Bayanihan shader shares: one sky, one flood level, one wind. The values are global and set each frame
// by TyphoonWeather from its LightLook assets, so a material needs no setup. With no weather in the scene they are all
// zero: surfaces are dry and the water falls back to the scene's own ambient light.
#ifndef BAYANIHAN_WEATHER_INCLUDED
#define BAYANIHAN_WEATHER_INCLUDED

half4 _BayanihanSkyTop;        // a = 1 when a weather is running
half4 _BayanihanSkyHorizon;
half4 _BayanihanCloudLit;      // a = cover, 0..1
half4 _BayanihanCloudDark;
half4 _BayanihanSunGlow;       // rgb; the disc and the glow round it
float4 _BayanihanWind;         // xz = direction, w = strength 0..1
half _BayanihanWet;            // 0..1
half _BayanihanRain;           // 0..1
float _BayanihanFloodY;        // world height of the water

// The sky without clouds: what wet walls and roofs pick up.
half3 BayanihanSkyGradient(half3 dir)
{
    half up = saturate(dir.y);
    return lerp(_BayanihanSkyHorizon.rgb, _BayanihanSkyTop.rgb, sqrt(up));
}

// The sky with clouds, for the sky itself and for the flood that reflects it. noiseMap.r is a tiling cloud pattern.
half3 BayanihanSky(half3 dir, float3 sunDir, TEXTURE2D_PARAM(noiseMap, noiseSampler))
{
    half3 col = BayanihanSkyGradient(dir);
    half up = saturate(dir.y);

    float toSun = saturate(dot(dir, sunDir));
    half open = 1.0h - _BayanihanCloudLit.a;
    col += _BayanihanSunGlow.rgb * (pow(toSun, 12.0) * 0.25 + smoothstep(0.9990, 0.9996, toSun) * 4.0 * open);

    float2 uv = dir.xz / (up + 0.22) * 0.13;
    float2 drift = _BayanihanWind.xz * _Time.y * 0.0035;
    half big = SAMPLE_TEXTURE2D_LOD(noiseMap, noiseSampler, uv + drift, 0).r;
    half small = SAMPLE_TEXTURE2D_LOD(noiseMap, noiseSampler, uv * 3.1 + drift * 2.3, 0).r;
    half n = big * 0.72h + small * 0.28h;
    half cover = _BayanihanCloudLit.a;
    half cloud = smoothstep(1.02h - cover, 1.32h - cover, n + 0.12h);
    half body = smoothstep(0.35h, 0.75h, big * 0.6h + small * 0.4h);       // thick parts are dark underneath
    half3 cloudCol = lerp(_BayanihanCloudLit.rgb, _BayanihanCloudDark.rgb, body);
    cloudCol += _BayanihanSunGlow.rgb * pow(toSun, 6.0) * 0.12h;
    return lerp(col, cloudCol, cloud * smoothstep(0.0h, 0.16h, up));
}

#endif
