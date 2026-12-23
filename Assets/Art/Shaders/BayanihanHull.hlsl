// The boat's inside, for the shaders that must keep out of it (flood, foam, splashes, live water) or lie down under it
// (plants). BoatHull sets the two globals each frame; with no boat they are zero and nothing here does anything.
#ifndef BAYANIHAN_HULL_INCLUDED
#define BAYANIHAN_HULL_INCLUDED

float4x4 _BayanihanHull;       // world to the deck's own space: x across, y up, the bow at -z. The model is not scaled.
float _BayanihanHullOn;

// Metres outside the middle of the tubes seen from above, less than 0 inside. The deck's outline (deck_floor in Boat.glb).
float BayanihanHullDistance(float3 h)
{
    float x = abs(h.x);
    float sides = max(x - 1.02, max(0.953 * x - 0.305 * h.z - 1.128, 0.746 * x - 0.667 * h.z - 1.504));
    return max(sides, max(h.z - 1.85, -1.92 - h.z));
}

// Throws away what is above the deck's underside and between the tubes, however the boat leans.
void BayanihanKeepOutOfBoat(float3 positionWS)
{
    if (_BayanihanHullOn < 0.5) return;
    float3 h = mul(_BayanihanHull, float4(positionWS, 1.0)).xyz;
    if (h.y > -0.15 && h.y < 1.5) clip(BayanihanHullDistance(h));
}

// Lays a plant down under the hull: flat below it, leaning away beside it, and up again a little later behind the stern.
void BayanihanBendUnderBoat(inout float3 positionWS, float3 rootWS)
{
    const float keel = -0.42;
    if (_BayanihanHullOn < 0.5) return;
    float3 h = mul(_BayanihanHull, float4(positionWS, 1.0)).xyz;
    float root = mul(_BayanihanHull, float4(rootWS, 1.0)).y;
    if (root > 0.3 || h.y < keel) return;                               // creepers on a wall and what is already below
    float beside = BayanihanHullDistance(h) - 0.38;                     // clear of the tubes
    float press = 1.0 - smoothstep(0.0, 1.0, beside / (1.0 + 1.5 * saturate(h.z - 1.85)));
    float drop = (h.y - keel) * press;
    float2 away = normalize(float2(h.x, h.z * 0.4) + 1e-4);
    float3 by = float3(away.x, 0, away.y) * drop * 0.35 * (1.0 - press);
    by.y = -drop;
    positionWS += mul(transpose((float3x3)_BayanihanHull), by);
}
#endif
