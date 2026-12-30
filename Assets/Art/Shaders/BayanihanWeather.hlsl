// The weather every Bayanihan shader shares: one sky, one flood level, one wind. The values are global and set each frame
// by TyphoonWeather from its LightLook assets, so a material needs no setup. With no weather in the scene they are all
// zero: surfaces are dry and the water falls back to the scene's own ambient light.
#ifndef BAYANIHAN_WEATHER_INCLUDED
#define BAYANIHAN_WEATHER_INCLUDED

half4 _BayanihanSkyTop;        // a = 1 when a weather is running
half4 _BayanihanSkyHorizon;
half4 _BayanihanCloudLit;      // a = cover, 0..1
half4 _BayanihanCloudDark;
half4 _BayanihanSunGlow;       // the disc, the glow round it and the lit haze; a = how much of the fog it lights, 0..1
float4 _BayanihanBolt;         // lightning: xz = the way to it, y = its shape, w = how bright now
float4 _BayanihanWind;         // xz = direction, w = strength 0..1
half4 _BayanihanFog;           // the fog away from the sun; a = 1 when a weather is running
half _BayanihanWet;            // 0..1
half _BayanihanRain;           // 0..1
float _BayanihanFloodY;        // world height of the water

// The sky without clouds: what wet walls and roofs pick up.
half3 BayanihanSkyGradient(half3 dir)
{
    half up = saturate(dir.y);
    return lerp(_BayanihanSkyHorizon.rgb, _BayanihanSkyTop.rgb, sqrt(up));
}

// Fog lit by the sun: warm looking towards it, darker looking away. Every shader fogs with this, so the sky, the town and
// the water meet in the same colour. Lit and particles only have unity_FogColor, which TyphoonWeather sets to this for the
// way the camera looks (LightLook.FogTowards is the same sum).
half3 BayanihanFogColor(half3 dir)
{
    half facing = dot(dir, _MainLightPosition.xyz);
    half lit = _BayanihanSunGlow.a * pow(saturate(facing), 5.0h);
    half3 fog = lerp(unity_FogColor.rgb, _BayanihanFog.rgb, _BayanihanFog.a) * (1.0h + 0.16h * _BayanihanSunGlow.a * min(facing, 0.0h));
    return lerp(fog, _BayanihanSunGlow.rgb, lit * 0.75h);
}

// A forked line from the cloud to the ground, drawn on the sky.
half BayanihanLightning(float3 dir, TEXTURE2D_PARAM(noiseMap, noiseSampler))
{
    float ahead = dot(dir.xz, _BayanihanBolt.xz);
    if (ahead < 0.2 || dir.y < 0.0) return 0.0h;
    float x = (dir.z * _BayanihanBolt.x - dir.x * _BayanihanBolt.z) / ahead, y = dir.y / ahead;
    float bend = (SAMPLE_TEXTURE2D_LOD(noiseMap, noiseSampler, float2(_BayanihanBolt.y, y * 0.9), 0).r - 0.5) * 0.42;
    bend += (SAMPLE_TEXTURE2D_LOD(noiseMap, noiseSampler, float2(_BayanihanBolt.y + 0.37, y * 4.0), 0).r - 0.5) * 0.09;
    float off = abs(x - bend), fork = abs(x - bend - (0.34 - y) * 0.55 * step(y, 0.34));
    half core = smoothstep(0.0055, 0.0015, off) + 0.5h * smoothstep(0.0035, 0.0010, fork) * step(0.12, y);
    return (core * 7.0h + 0.8h * exp(-off * 9.0)) * (1.0h - smoothstep(0.42, 0.75, y)) * _BayanihanBolt.w;
}

// The sky with clouds, for the sky itself and for the flood that reflects it. noiseMap.r is a tiling cloud pattern.
half3 BayanihanSky(half3 dir, float3 sunDir, TEXTURE2D_PARAM(noiseMap, noiseSampler))
{
    half3 col = BayanihanSkyGradient(dir);
    half up = saturate(dir.y);

    float toSun = saturate(dot(dir, sunDir));
    half open = 1.0h - _BayanihanCloudLit.a;
    // The storm breaks where the sun is: a bright band low under the cloud there, the heavy front on the other side.
    half side = dot(normalize(dir.xz + 1e-4), normalize(sunDir.xz + 1e-4));
    half gap = _BayanihanSunGlow.a * smoothstep(0.1h, 1.0h, side) * exp(-up * 5.5h);
    col = lerp(col, _BayanihanSunGlow.rgb, gap * 0.75h);
    col += _BayanihanSunGlow.rgb * (pow(toSun, 12.0) * 0.25 + smoothstep(0.9990, 0.9996, toSun) * 4.0 * open);

    float2 uv = dir.xz / (up + 0.22) * 0.13;
    float2 drift = _BayanihanWind.xz * _Time.y * 0.0035;
    half big = SAMPLE_TEXTURE2D_LOD(noiseMap, noiseSampler, uv + drift, 0).r;
    half small = SAMPLE_TEXTURE2D_LOD(noiseMap, noiseSampler, uv * 3.1 + drift * 2.3, 0).r;
    half n = big * 0.72h + small * 0.28h;
    half cover = _BayanihanCloudLit.a * (1.0h - gap * 0.55h);
    half cloud = smoothstep(1.02h - cover, 1.32h - cover, n + 0.12h);
    half body = smoothstep(0.35h, 0.75h, big * 0.6h + small * 0.4h) * (1.0h - 0.7h * _BayanihanSunGlow.a * pow(toSun, 8.0));       // thick parts are dark underneath
    half3 cloudCol = lerp(_BayanihanCloudLit.rgb, _BayanihanCloudDark.rgb, body);
    // Lit from the side: brighter where the cloud thins towards the sun, darker behind it.
    half next = SAMPLE_TEXTURE2D_LOD(noiseMap, noiseSampler, uv + drift + sunDir.xz * 0.035, 0).r;
    half relief = clamp((big - next) * 3.0h, -0.5h, 1.0h) * _BayanihanSunGlow.a;
    cloudCol *= (1.0h + relief * 0.45h) * lerp(1.0h, 0.72h + 0.28h * side, _BayanihanSunGlow.a);
    cloudCol += _BayanihanSunGlow.rgb * (pow(toSun, 6.0) * 0.2h + pow(toSun, 90.0) * 0.9h * _BayanihanSunGlow.a + saturate(relief) * saturate(side * 0.5h + 0.5h) * 0.22h);
    col = lerp(col, cloudCol, cloud * smoothstep(0.0h, 0.16h, up));
    [branch] if (_BayanihanBolt.w > 0.01) col += half3(0.80, 0.86, 1.0) * BayanihanLightning(dir, TEXTURE2D_ARGS(noiseMap, noiseSampler));
    return col;
}

#endif
