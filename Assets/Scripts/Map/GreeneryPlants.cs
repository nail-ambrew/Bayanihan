using System;
using UnityEngine;

/// <summary>Where a plant of the greenery is used.</summary>
public enum GreenUse
{
    /// <summary>The low growth under everything else on dry ground.</summary>
    Carpet,
    /// <summary>Covers open ground: a patch a few metres across.</summary>
    Patch,
    /// <summary>Fills the small gaps the patches leave.</summary>
    Tuft,
    /// <summary>A shrub or garden plant standing on its own.</summary>
    Shrub,
    /// <summary>Along the foot of a wall: 2.4 m of it, the wall behind (-z).</summary>
    WallFoot,
    /// <summary>Hangs over the top of a wall: 2.4 m of it, the origin on the wall's top.</summary>
    WallTop
}

/// <summary>
/// The plants of a flooded barangay's open ground, as recipes for <see cref="GreeneryMesh"/>: lawn, flowering weeds, cogon,
/// talahib, reeds, garden shrubs, creepers. GreeneryBuilder makes the meshes and plants them.
/// </summary>
public static class GreeneryPlants
{
    public sealed class Kind
    {
        public string name;
        public GreenUse use;
        /// <summary>Metres across and high.</summary>
        public float width, height;
        /// <summary>The ground it grows on, metres above the flood: from the wettest to the driest.</summary>
        public float lowest = -0.05f, highest = 99f;
        public float weight = 1f;
        /// <summary>Metres away at which it is no longer drawn.</summary>
        public float reach = 170f;
        public Action<GreeneryMesh, Pick> grow;
    }

    /// <summary>The same random numbers for every version of one plant.</summary>
    public sealed class Pick
    {
        readonly System.Random random;
        public Pick(int seed) { random = new System.Random(seed); }
        public float R() => (float)random.NextDouble();
        public float In(float a, float b) => a + (b - a) * R();
        public float Turn() => R() * Mathf.PI * 2f;
        public bool Often(float chance) => R() < chance;
        /// <summary>A spot in a disc, thinning out towards its rim.</summary>
        public Vector3 Spot(float radius) => GreeneryMesh.Way(Turn()) * (radius * Mathf.Pow(R(), 0.6f));
        public GreenTone Of(params GreenTone[] tones) => tones[random.Next(tones.Length)];
    }

    public static Mesh Make(int kind, int detail)
    {
        var mesh = new GreeneryMesh(detail);
        All[kind].grow(mesh, new Pick(4127 + kind * 101));
        return mesh.ToMesh(All[kind].name + " " + detail);
    }

    const float Wet = -1.6f, Deep = -2.45f;     // what stands in the flood still shows, most of it when the water has risen too

    public static readonly Kind[] All =
    {
        // ---- short: dry ground only, the flood hides them
        new Kind { name = "Carabao grass", use = GreenUse.Carpet, width = 3.4f, height = 0.2f, weight = 1.5f, reach = 90f, grow = (m, p) => Turf(m, p, GreenTone.Turf, 0.08f, 0.17f, false) },
        new Kind { name = "Dry lawn", use = GreenUse.Carpet, width = 3.4f, height = 0.3f, weight = 0.8f, reach = 90f, grow = (m, p) => Turf(m, p, GreenTone.TurfDry, 0.08f, 0.24f, false) },
        new Kind { name = "Weedy lawn", use = GreenUse.Carpet, width = 3.4f, height = 0.25f, weight = 1.2f, reach = 90f, grow = (m, p) => Turf(m, p, GreenTone.Turf, 0.08f, 0.22f, true) },
        new Kind { name = "Paragis", use = GreenUse.Patch, width = 3.2f, height = 0.4f, weight = 1.2f, reach = 100f, grow = Paragis },
        new Kind { name = "Makahiya", use = GreenUse.Patch, width = 2.8f, height = 0.3f, weight = 0.8f, reach = 90f, grow = Makahiya },
        new Kind { name = "Wedelia", use = GreenUse.Patch, width = 3f, height = 0.32f, weight = 0.9f, reach = 100f, grow = Wedelia },
        new Kind { name = "Daisy weeds", use = GreenUse.Patch, width = 3f, height = 0.5f, weight = 1.1f, reach = 100f, grow = (m, p) => Weeds(m, p, 1.5f, 20, 0.2f, 0.45f, true) },
        // ---- medium
        new Kind { name = "Cogon in bloom", use = GreenUse.Patch, width = 3.4f, height = 1.3f, lowest = -0.5f, weight = 1.3f, grow = (m, p) => Cogon(m, p, GreenTone.Cogon, true) },
        new Kind { name = "Cogon, old", use = GreenUse.Patch, width = 3.4f, height = 1.1f, lowest = -0.4f, weight = 1f, grow = (m, p) => Cogon(m, p, GreenTone.Straw, false) },
        new Kind { name = "Guinea grass", use = GreenUse.Patch, width = 3.4f, height = 1.6f, lowest = -0.8f, weight = 1.3f, grow = Guinea },
        new Kind { name = "Sedges", use = GreenUse.Patch, width = 2.8f, height = 0.95f, lowest = -0.35f, highest = 0.7f, weight = 1.2f, grow = Sedge },
        new Kind { name = "Pigweed", use = GreenUse.Patch, width = 2.8f, height = 1.1f, lowest = -0.3f, weight = 1f, grow = (m, p) => Weeds(m, p, 1.3f, 12, 0.6f, 1.05f, false) },
        new Kind { name = "Ferns", use = GreenUse.Patch, width = 2.4f, height = 0.75f, lowest = -0.1f, weight = 0.7f, grow = Ferns },
        new Kind { name = "Gabi", use = GreenUse.Patch, width = 2.2f, height = 1.25f, lowest = -0.5f, highest = 1f, weight = 0.8f, grow = Gabi },
        // ---- long: they stand out of the flood
        new Kind { name = "Talahib in bloom", use = GreenUse.Patch, width = 3.4f, height = 3.2f, lowest = Deep, weight = 1.3f, grow = (m, p) => Talahib(m, p, GreenTone.Talahib, 8) },
        new Kind { name = "Talahib", use = GreenUse.Patch, width = 3.4f, height = 2.5f, lowest = Wet, weight = 1.2f, grow = (m, p) => Talahib(m, p, GreenTone.Talahib, 0) },
        new Kind { name = "Talahib, dry", use = GreenUse.Patch, width = 3.2f, height = 2.2f, lowest = -1.2f, weight = 0.7f, grow = (m, p) => Talahib(m, p, GreenTone.TalahibDry, 3) },
        new Kind { name = "Tambo reeds", use = GreenUse.Patch, width = 3f, height = 3f, lowest = Deep, highest = 0.4f, weight = 1.2f, grow = Tambo },
        new Kind { name = "Cattails", use = GreenUse.Patch, width = 3f, height = 2.3f, lowest = -1.4f, highest = 0.1f, weight = 1.2f, grow = Cattails },
        new Kind { name = "Napier grass", use = GreenUse.Patch, width = 3.2f, height = 2.7f, lowest = -1.5f, weight = 1f, grow = Napier },
        // ---- small, for the gaps
        new Kind { name = "Grass tuft", use = GreenUse.Tuft, width = 1f, height = 0.4f, weight = 1.4f, reach = 70f, grow = (m, p) => Tuft(m, p, GreenTone.Turf, 0.18f, 0.42f) },
        new Kind { name = "Straw tuft", use = GreenUse.Tuft, width = 1f, height = 0.55f, weight = 0.7f, reach = 70f, grow = (m, p) => Tuft(m, p, GreenTone.Straw, 0.25f, 0.55f) },
        new Kind { name = "Weed", use = GreenUse.Tuft, width = 1f, height = 0.4f, weight = 1.1f, reach = 70f, grow = (m, p) => Weeds(m, p, 0.4f, 5, 0.15f, 0.38f, true) },
        new Kind { name = "Fern", use = GreenUse.Tuft, width = 1.1f, height = 0.5f, weight = 0.6f, reach = 70f, grow = (m, p) => FernPlant(m, p, Vector3.zero, 8, 0.6f) },
        new Kind { name = "Long tuft", use = GreenUse.Tuft, width = 1.4f, height = 2.2f, lowest = -1.4f, highest = 0f, weight = 1.2f, grow = (m, p) => LongTuft(m, p, GreenTone.Guinea) },
        new Kind { name = "Reed tuft", use = GreenUse.Tuft, width = 1.2f, height = 2.3f, lowest = -1.5f, highest = 0f, weight = 1f, grow = (m, p) => { for (int i = 0; i < 6; i++) Cane(m, p, p.Spot(0.45f), p.In(1.7f, 2.3f), i % 3 == 0); } },
        // ---- on their own
        new Kind { name = "Gumamela", use = GreenUse.Shrub, width = 1.7f, height = 1.9f, lowest = -1f, weight = 1f, grow = Gumamela },
        new Kind { name = "Santan", use = GreenUse.Shrub, width = 1.4f, height = 1.15f, lowest = -0.4f, weight = 1f, grow = Santan },
        new Kind { name = "San Francisco", use = GreenUse.Shrub, width = 1.3f, height = 1.6f, lowest = -0.8f, weight = 0.9f, grow = Croton },
        new Kind { name = "Bougainvillea", use = GreenUse.Shrub, width = 2.4f, height = 2f, lowest = -1.1f, weight = 0.7f, grow = Bougainvillea },
        new Kind { name = "Papaya", use = GreenUse.Shrub, width = 2.2f, height = 3.3f, lowest = Wet, weight = 1f, grow = Papaya },
        new Kind { name = "Kamoteng kahoy", use = GreenUse.Shrub, width = 1.6f, height = 2f, lowest = -1.1f, weight = 0.9f, grow = Cassava },
        new Kind { name = "Pandan", use = GreenUse.Shrub, width = 1.7f, height = 1.3f, lowest = -0.5f, weight = 0.8f, grow = Pandan },
        new Kind { name = "Tanglad", use = GreenUse.Shrub, width = 1.6f, height = 1f, lowest = -0.3f, weight = 1f, grow = Tanglad },
        // ---- on walls
        new Kind { name = "Wall grass", use = GreenUse.WallFoot, width = 2.4f, height = 0.5f, weight = 1.2f, reach = 70f, grow = WallGrass },
        new Kind { name = "Wall weeds", use = GreenUse.WallFoot, width = 2.4f, height = 0.7f, weight = 1f, reach = 70f, grow = WallWeeds },
        new Kind { name = "Cadena de amor", use = GreenUse.WallTop, width = 2.4f, height = 0.4f, lowest = -99f, weight = 1.2f, reach = 120f, grow = (m, p) => Creeper(m, p, GreenTone.Pink, 0.1f) },
        new Kind { name = "Bougainvillea on a wall", use = GreenUse.WallTop, width = 2.4f, height = 0.6f, lowest = -99f, weight = 0.7f, reach = 120f, grow = (m, p) => Creeper(m, p, GreenTone.Magenta, 0.14f) },
        new Kind { name = "Wild vine", use = GreenUse.WallTop, width = 2.4f, height = 0.3f, lowest = -99f, weight = 1.2f, reach = 120f, grow = (m, p) => Creeper(m, p, GreenTone.Stem, 0f) },
    };

    // ------------------------------------------------------------------ short

    static void Turf(GreeneryMesh m, Pick p, GreenTone tone, float low, float high, bool weedy)
    {
        // Broad low leaves between the grass: clover, plantain, a few flowers.
        for (int k = 0; k < (weedy ? 70 : 0); k++)
            m.Leaf(p.Spot(1.7f) + Vector3.up * p.In(0.02f, 0.08f), GreeneryMesh.Way(p.Turn()) + Vector3.up * p.In(0.1f, 0.5f), p.In(0.1f, 0.19f), p.In(0.07f, 0.12f), p.Of(GreenTone.LeafLight, GreenTone.LeafMid, GreenTone.Turf), p.In(0.8f, 1f));
        for (int k = 0; k < (weedy ? 10 : 0); k++) m.Flower(p.Spot(1.6f) + Vector3.up * p.In(0.14f, 0.24f), Vector3.up + p.Spot(0.4f), 0.06f, p.Often(0.6f) ? GreenTone.White : GreenTone.Yellow, GreenTone.Yellow, 5);
        for (int k = 0; k < (weedy ? 84 : 116); k++)
        {
            var at = p.Spot(1.75f);
            float tall = p.In(low, high);
            for (int b = 0; b < 5; b++)
                m.Blade(at + p.Spot(0.12f), p.Turn(), tall * p.In(0.9f, 1.6f), p.In(0.045f, 0.075f), p.In(8f, 48f), p.In(10f, 55f), b < 2 ? 2 : 1, p.Often(0.12f) ? GreenTone.TurfDry : tone);
        }
    }

    static void Paragis(GreeneryMesh m, Pick p)
    {
        for (int k = 0; k < 15; k++)
        {
            var at = p.Spot(1.5f);
            for (int b = 0; b < 12; b++) m.Blade(at, b * 0.524f + p.In(-0.2f, 0.2f), p.In(0.28f, 0.52f), p.In(0.036f, 0.052f), p.In(35f, 68f), p.In(15f, 40f), 2, GreenTone.LeafMid);
            for (int s = 0; s < 3; s++)
            {
                float yaw = p.Turn();
                var top = at + Vector3.up * p.In(0.26f, 0.42f) + GreeneryMesh.Way(yaw) * p.In(0.05f, 0.16f);
                m.Stem(at, top, 0.005f, 0.004f, GreenTone.LeafLight);
                for (int f = 0; f < 4; f++) m.Blade(top, yaw + f * 1.6f, p.In(0.09f, 0.14f), 0.018f, 50f, 15f, 1, GreenTone.Straw);
            }
        }
    }

    static void Makahiya(GreeneryMesh m, Pick p)
    {
        for (int k = 0; k < 15; k++)
        {
            Vector3 at = p.Spot(0.9f), way = GreeneryMesh.Way(p.Turn());
            float run = p.In(0.5f, 0.9f), rise = p.In(0.08f, 0.24f);
            var end = at + way * run + Vector3.up * rise;
            m.Stem(at, end, 0.004f, 0.003f, GreenTone.CrotonRed);
            for (int i = 1; i <= 6; i++)
            {
                var node = Vector3.Lerp(at, end, i / 6f);
                for (int s = -1; s <= 1; s += 2)
                    m.Leaf(node, way * 0.4f + Vector3.Cross(Vector3.up, way) * s + Vector3.up * 0.25f, p.In(0.14f, 0.21f), 0.075f, GreenTone.Fern, p.In(0.75f, 1f), 0.1f);
            }
            if (p.Often(0.7f)) m.Bead(end + Vector3.up * 0.03f, 0.07f, 0.07f, GreenTone.Pink);
        }
    }

    static void Wedelia(GreeneryMesh m, Pick p)
    {
        for (int k = 0; k < 150; k++)
            m.Leaf(p.Spot(1.45f) + Vector3.up * p.In(0.03f, 0.2f), GreeneryMesh.Way(p.Turn()) + Vector3.up * p.In(0.1f, 0.7f), p.In(0.17f, 0.27f), p.In(0.1f, 0.15f), p.Often(0.3f) ? GreenTone.LeafLight : GreenTone.LeafMid, p.In(0.65f, 1f));
        for (int k = 0; k < 18; k++)
            m.Flower(p.Spot(1.4f) + Vector3.up * p.In(0.2f, 0.3f), Vector3.up + p.Spot(0.5f), p.In(0.07f, 0.1f), GreenTone.Yellow, GreenTone.Orange, 6);
    }

    static void Weeds(GreeneryMesh m, Pick p, float radius, int stems, float low, float high, bool flowers)
    {
        for (int k = 0; k < stems; k++)
        {
            var at = p.Spot(radius);
            float tall = p.In(low, high);
            var top = at + Vector3.up * tall + p.Spot(tall * 0.25f);
            var tone = p.Of(GreenTone.LeafMid, GreenTone.LeafLight, GreenTone.LeafMid, GreenTone.LeafDark);
            m.Stem(at, top, flowers ? 0.005f : 0.01f, 0.004f, flowers ? GreenTone.Stem : GreenTone.CrotonRed);
            int leaves = flowers ? 7 : 11;
            float turn = p.Turn();
            for (int i = 0; i < leaves; i++)
            {
                float t = (i + 0.6f) / leaves, size = Mathf.Lerp(0.34f, 0.16f, t) * (flowers ? 0.7f : 1f);
                m.Leaf(Vector3.Lerp(at, top, t), GreeneryMesh.Way(turn + i * 2.4f) + Vector3.up * p.In(0.15f, 0.6f), size, size * 0.42f, tone, p.In(0.7f, 1f));
            }
            if (!flowers) m.Plume(top - Vector3.up * 0.03f, Vector3.up + p.Spot(0.2f), p.In(0.12f, 0.22f), 0.05f, GreenTone.LeafLight);
            else if (p.Often(0.65f)) m.Flower(top + Vector3.up * 0.02f, Vector3.up + p.Spot(0.4f), p.In(0.07f, 0.11f), p.Often(0.65f) ? GreenTone.White : GreenTone.Yellow, GreenTone.Yellow, 7);
        }
        // Low leaves and a little grass between them.
        for (int k = 0; k < stems * 7; k++) m.Blade(p.Spot(radius), p.Turn(), p.In(0.12f, 0.34f), 0.045f, p.In(10f, 45f), 25f, 1, GreenTone.Turf);
    }

    // ------------------------------------------------------------------ medium

    static void Cogon(GreeneryMesh m, Pick p, GreenTone tone, bool bloom)
    {
        for (int k = 0; k < 12; k++)
        {
            var at = p.Spot(1.5f);
            float tall = p.In(0.75f, 1.15f);
            for (int b = 0; b < 15; b++)
                m.Blade(at + p.Spot(0.2f), p.Turn(), tall * p.In(0.65f, 1.1f), p.In(0.038f, 0.056f), p.In(3f, 20f), p.In(5f, 35f), 2,
                        p.Often(0.2f) ? GreenTone.Straw : tone);
            if (!bloom) continue;
            for (int s = 0; s < 2; s++)
            {
                if (!p.Often(0.7f)) continue;
                Vector3 lean = Vector3.up + p.Spot(0.22f), foot = at + p.Spot(0.1f), neck = foot + lean * (tall * p.In(0.85f, 1.05f));
                m.Stem(foot, neck, 0.007f, 0.005f, GreenTone.Straw);
                m.Plume(neck, lean + p.Spot(0.3f), p.In(0.16f, 0.24f), 0.055f, GreenTone.PlumeCream, p.Turn());
            }
        }
    }

    static void Guinea(GreeneryMesh m, Pick p)
    {
        for (int k = 0; k < 5; k++)
        {
            var at = p.Spot(1.1f);
            for (int b = 0; b < 21; b++)
                m.Blade(at + p.Spot(0.16f), p.Turn(), p.In(0.9f, 1.75f), p.In(0.045f, 0.068f), p.In(5f, 26f), p.In(45f, 110f), 3, p.Often(0.12f) ? GreenTone.Straw : GreenTone.Guinea);
            for (int s = 0; s < 2; s++)
            {
                Vector3 lean = Vector3.up + p.Spot(0.3f), top = at + lean * p.In(1.25f, 1.55f);
                m.Stem(at, top, 0.008f, 0.004f, GreenTone.Stem);
                for (int f = 0; f < 7; f++) m.Blade(Vector3.Lerp(at, top, 0.72f + f * 0.045f), f * 2.4f, p.In(0.16f, 0.26f), 0.014f, 40f, 45f, 1, GreenTone.PlumeBrown);
            }
        }
    }

    static void Sedge(GreeneryMesh m, Pick p)
    {
        for (int k = 0; k < 17; k++)
        {
            var at = p.Spot(1.2f);
            var top = at + Vector3.up * p.In(0.5f, 0.9f) + p.Spot(0.14f);
            m.Stem(at, top, 0.01f, 0.008f, GreenTone.Reed);
            float turn = p.Turn();
            for (int b = 0; b < 7; b++) m.Blade(top, turn + b * 0.9f, p.In(0.24f, 0.42f), 0.032f, p.In(55f, 75f), 40f, 2, GreenTone.Reed);
            m.Plume(top, Vector3.up, 0.09f, 0.1f, GreenTone.PlumeBrown, turn);
            for (int b = 0; b < 3; b++) m.Blade(at + p.Spot(0.1f), p.Turn(), p.In(0.35f, 0.65f), 0.04f, 15f, 45f, 2, GreenTone.Reed);
        }
    }

    static void FernPlant(GreeneryMesh m, Pick p, Vector3 at, int fronds, float size)
    {
        float turn = p.Turn();
        for (int f = 0; f < fronds; f++)
        {
            float yaw = turn + f * Mathf.PI * 2f / fronds + p.In(-0.25f, 0.25f), length = size * p.In(0.8f, 1.25f);
            Vector3 way = GreeneryMesh.Way(yaw), side = Vector3.Cross(Vector3.up, way), last = at;
            const int Pairs = 7;
            m.Blade(at, yaw, length, 0.02f, 8f, 80f, 3, GreenTone.Stem);
            for (int i = 1; i <= Pairs; i++)
            {
                float t = (float)i / Pairs, a = (8f + 88f * t * t) * Mathf.Deg2Rad;
                var here = last + (Vector3.up * Mathf.Cos(a) + way * Mathf.Sin(a)) * (length / Pairs);
                float reach = length * 0.36f * Mathf.Sin(Mathf.Lerp(0.5f, 2.85f, t));
                for (int s = -1; s <= 1; s += 2)
                    m.Blade(here, yaw + s * 1.25f, reach, length * 0.15f, 62f, 25f, 1, GreenTone.Fern, 0f, 0.6f + 0.4f * t);
                last = here;
            }
        }
    }

    static void Ferns(GreeneryMesh m, Pick p) { for (int k = 0; k < 5; k++) FernPlant(m, p, p.Spot(0.85f), 7, p.In(0.6f, 0.95f)); }

    static void Gabi(GreeneryMesh m, Pick p)
    {
        for (int k = 0; k < 3; k++)
        {
            var at = p.Spot(0.75f);
            float turn = p.Turn();
            for (int l = 0; l < 6; l++)
            {
                Vector3 way = GreeneryMesh.Way(turn + l * 1.05f + p.In(-0.2f, 0.2f)), top = at + Vector3.up * p.In(0.45f, 1.15f) + way * p.In(0.15f, 0.42f);
                m.Stem(at, top, 0.022f, 0.012f, GreenTone.Taro);
                m.Broad(top, way, p.In(0.3f, 0.48f), p.In(20f, 55f), p.Often(0.25f) ? GreenTone.LeafLight : GreenTone.Taro, GreeneryMesh.Heart);
            }
        }
    }

    // ------------------------------------------------------------------ long

    static void Talahib(GreeneryMesh m, Pick p, GreenTone tone, int plumes)
    {
        bool dry = tone == GreenTone.TalahibDry;
        for (int k = 0; k < 5; k++)
        {
            var at = p.Spot(1.15f);
            for (int b = 0; b < 20; b++)
            {
                bool dead = p.Often(0.14f);
                m.Blade(at + p.Spot(0.22f), p.Turn(), p.In(1.5f, 2.7f) * (dry ? 0.8f : 1f), p.In(0.055f, 0.085f), p.In(3f, dry ? 38f : 20f), p.In(20f, dead ? 120f : 75f), 3,
                        dead ? GreenTone.TalahibDry : tone, b % 2 == 0 ? 0.5f : 0f);
            }
        }
        for (int k = 0; k < plumes; k++)
        {
            Vector3 at = p.Spot(1.1f), lean = Vector3.up + p.Spot(0.2f), neck = at + lean * p.In(1.95f, 2.6f) * (dry ? 0.75f : 1f);
            m.Stem(at, neck, 0.014f, 0.008f, GreenTone.Straw);
            m.Plume(neck, lean + p.Spot(0.35f), p.In(0.42f, 0.62f), 0.15f, GreenTone.PlumeCream, p.Turn());
        }
    }

    static void Cane(GreeneryMesh m, Pick p, Vector3 at, float tall, bool head)
    {
        Vector3 top = at + Vector3.up * tall + p.Spot(tall * 0.16f), dir = (top - at).normalized;
        float turn = p.Turn();
        m.Stem(at, top, 0.016f, 0.008f, GreenTone.Stem);
        for (int l = 0; l < 7; l++)
            m.Blade(Vector3.Lerp(at, top, 0.28f + l * 0.105f), turn + (l % 2) * Mathf.PI + p.In(-0.5f, 0.5f), p.In(0.55f, 0.9f), p.In(0.06f, 0.085f), p.In(25f, 42f), p.In(45f, 85f), 2,
                    l < 2 && p.Often(0.5f) ? GreenTone.Dead : GreenTone.Reed);
        if (head) m.Plume(top, dir + GreeneryMesh.Way(turn) * 0.45f, p.In(0.32f, 0.46f), 0.13f, GreenTone.PlumeBrown, turn);
    }

    static void Tambo(GreeneryMesh m, Pick p) { for (int k = 0; k < 19; k++) Cane(m, p, p.Spot(1.35f), p.In(2f, 2.9f), k % 2 == 0); }

    static void Cattails(GreeneryMesh m, Pick p)
    {
        for (int k = 0; k < 10; k++)
        {
            var at = p.Spot(1.25f);
            for (int b = 0; b < 9; b++)
                m.Blade(at + p.Spot(0.12f), p.Turn(), p.In(1.5f, 2.3f), p.In(0.042f, 0.06f), p.In(2f, 13f), p.In(3f, b == 0 ? 70f : 24f), 3, p.Often(0.1f) ? GreenTone.Straw : GreenTone.Cattail);
            for (int s = 0; s < 2; s++)
            {
                if (!p.Often(0.75f)) continue;
                Vector3 up = Vector3.up + p.Spot(0.08f), foot = at + p.Spot(0.1f), head = foot + up * p.In(1.6f, 1.95f);
                m.Stem(foot, head, 0.01f, 0.008f, GreenTone.Stem);
                m.Stem(head, head + up * 0.19f, 0.03f, 0.028f, GreenTone.Spike, 6);
                m.Stem(head + up * 0.19f, head + up * 0.3f, 0.007f, 0.002f, GreenTone.Straw);
            }
        }
    }

    static void Napier(GreeneryMesh m, Pick p)
    {
        for (int k = 0; k < 6; k++)
        {
            var at = p.Spot(1.05f);
            for (int c = 0; c < 5; c++)
            {
                Vector3 foot = at + p.Spot(0.2f), top = foot + Vector3.up * p.In(1.2f, 1.9f) + p.Spot(0.35f);
                m.Stem(foot, top, 0.018f, 0.012f, GreenTone.LeafLight);
                float turn = p.Turn();
                for (int l = 0; l < 5; l++)
                    m.Blade(Vector3.Lerp(foot, top, 0.3f + l * 0.17f), turn + l * 2.6f, p.In(0.75f, 1.15f), p.In(0.055f, 0.08f), p.In(12f, 32f), p.In(60f, 110f), 3, p.Often(0.12f) ? GreenTone.Straw : GreenTone.Guinea);
            }
        }
    }

    // ------------------------------------------------------------------ small

    static void Tuft(GreeneryMesh m, Pick p, GreenTone tone, float low, float high)
    {
        for (int k = 0; k < 4; k++)
        {
            var at = p.Spot(0.36f);
            for (int b = 0; b < 10; b++) m.Blade(at + p.Spot(0.08f), p.Turn(), p.In(low, high) * 1.1f, p.In(0.034f, 0.052f), p.In(6f, 38f), p.In(20f, 70f), 2, p.Often(0.15f) ? GreenTone.TurfDry : tone);
        }
    }

    static void LongTuft(GreeneryMesh m, Pick p, GreenTone tone)
    {
        for (int b = 0; b < 26; b++) m.Blade(p.Spot(0.28f), p.Turn(), p.In(1.4f, 2.4f), p.In(0.045f, 0.065f), p.In(3f, 18f), p.In(20f, 80f), 3, p.Often(0.2f) ? GreenTone.TalahibDry : tone, b % 2 == 0 ? 0.5f : 0f);
    }

    // ------------------------------------------------------------------ shrubs

    /// <summary>Leaves all over a rounded crown, the way they grow: outward and up.</summary>
    static void Crown(GreeneryMesh m, Pick p, Vector3 middle, float width, float height, int leaves, float length, float breadth, params GreenTone[] tones)
    {
        m.Core(middle, width * 0.86f, height * 0.86f, GreenTone.LeafDark);
        for (int k = 0; k < leaves; k++)
        {
            // In sprigs of three from one point, as twigs end.
            float up = 1f - 1.8f * (k / 3 + 0.5f) / (leaves / 3f);
            Vector3 way = GreeneryMesh.Way(k / 3 * 2.4f + p.In(-0.3f, 0.3f)) * Mathf.Sqrt(Mathf.Max(0f, 1f - up * up)) + Vector3.up * up;
            float deep = p.In(0.8f, 0.98f);
            m.Leaf(middle + new Vector3(way.x * width * 0.5f, way.y * height * 0.5f, way.z * width * 0.5f) * deep, way + GreeneryMesh.Way(k * 2.1f) * 0.9f + Vector3.up * 0.3f,
                   length * p.In(0.8f, 1.25f), breadth, p.Of(tones), Mathf.Lerp(0.5f, 1f, (up + 1f) * 0.5f) * p.In(0.85f, 1f));
        }
    }

    static Vector3 OnCrown(Pick p, Vector3 middle, float width, float height, out Vector3 way)
    {
        float up = p.In(-0.15f, 0.95f);
        way = GreeneryMesh.Way(p.Turn()) * Mathf.Sqrt(1f - up * up) + Vector3.up * up;
        return middle + new Vector3(way.x * width * 0.5f, way.y * height * 0.5f, way.z * width * 0.5f);
    }

    static void Stems(GreeneryMesh m, Pick p, int count, float spread, float height, GreenTone tone = GreenTone.Trunk)
    {
        for (int k = 0; k < count; k++) { var at = p.Spot(0.12f); m.Stem(at, at + Vector3.up * height + p.Spot(spread), 0.022f, 0.014f, tone, 3, true); }
    }

    static void Gumamela(GreeneryMesh m, Pick p)
    {
        var middle = new Vector3(0f, 1.12f, 0f);
        Stems(m, p, 5, 0.4f, 1f);
        Crown(m, p, middle, 1.5f, 1.4f, 132, 0.27f, 0.17f, GreenTone.LeafMid, GreenTone.LeafDark, GreenTone.LeafMid);
        for (int k = 0; k < 10; k++) { var at = OnCrown(p, middle, 1.55f, 1.45f, out var way); m.Flower(at, way + Vector3.up * 0.3f, p.In(0.18f, 0.24f), GreenTone.Red, GreenTone.Yellow); }
    }

    static void Santan(GreeneryMesh m, Pick p)
    {
        var middle = new Vector3(0f, 0.58f, 0f);
        Crown(m, p, middle, 1.3f, 1f, 132, 0.21f, 0.12f, GreenTone.LeafDark, GreenTone.LeafMid);
        for (int k = 0; k < 13; k++)
        {
            var at = OnCrown(p, middle, 1.3f, 1.05f, out var way);
            m.Bead(at, p.In(0.12f, 0.17f), 0.08f, GreenTone.Orange);
            for (int f = 0; f < 3; f++) m.Flower(at + Vector3.up * 0.045f + p.Spot(0.05f), way + p.Spot(0.6f), 0.06f, GreenTone.Orange, GreenTone.Yellow, 4);
        }
    }

    static void Croton(GreeneryMesh m, Pick p)
    {
        for (int k = 0; k < 6; k++)
        {
            var at = p.Spot(0.2f);
            var top = at + Vector3.up * p.In(0.85f, 1.3f) + p.Spot(0.3f);
            m.Stem(at, top, 0.02f, 0.012f, GreenTone.Trunk);
            for (int l = 0; l < 17; l++)
            {
                float t = 0.2f + 0.8f * l / 16f;
                m.Leaf(Vector3.Lerp(at, top, t), GreeneryMesh.Way(l * 2.4f + k) + Vector3.up * Mathf.Lerp(0.1f, 1.3f, t), p.In(0.32f, 0.44f), 0.12f,
                       p.Of(GreenTone.CrotonRed, GreenTone.CrotonGold, GreenTone.CrotonRed, GreenTone.LeafDark), p.In(0.75f, 1f), 0.3f);
            }
        }
    }

    static void Bougainvillea(GreeneryMesh m, Pick p)
    {
        Crown(m, p, new Vector3(0f, 0.8f, 0f), 1.4f, 1.35f, 84, 0.22f, 0.15f, GreenTone.LeafMid, GreenTone.LeafDark, GreenTone.Magenta);
        for (int k = 0; k < 11; k++)
        {
            float yaw = k * 0.57f + p.In(-0.2f, 0.2f), length = p.In(1.7f, 2.4f), lean = p.In(2f, 22f), bend = p.In(60f, 105f);
            var at = Vector3.zero;
            for (int i = 1; i <= 9; i++)
            {
                float a = (lean + bend * i / 9f) * Mathf.Deg2Rad;
                var next = at + (Vector3.up * Mathf.Cos(a) + GreeneryMesh.Way(yaw) * Mathf.Sin(a)) * (length / 9f);
                if (i % 3 == 0) m.Stem(at - (next - at) * 2f, next, 0.012f, 0.009f, GreenTone.Trunk);
                at = next;
                if (i < 3) continue;
                m.Leaf(at, GreeneryMesh.Way(p.Turn()) + Vector3.up * 0.4f, 0.2f, 0.13f, GreenTone.LeafMid);
                for (int f = 0; f < 2; f++) m.Leaf(at + p.Spot(0.1f) + Vector3.up * 0.04f, GreeneryMesh.Way(p.Turn()) + Vector3.up * p.In(0.4f, 1.4f), 0.18f, 0.15f, i > 4 ? GreenTone.Magenta : GreenTone.LeafLight, p.In(0.75f, 1f), 0.1f);
            }
        }
    }

    static void Papaya(GreeneryMesh m, Pick p)
    {
        Vector3 top = new Vector3(0.08f, 2.45f, 0.05f);
        m.Stem(Vector3.zero, top, 0.1f, 0.065f, GreenTone.Trunk, 6, true);
        for (int k = 0; k < 12; k++)
        {
            float t = k / 11f;
            Vector3 way = GreeneryMesh.Way(k * 2.4f), end = top + way * Mathf.Lerp(0.85f, 0.3f, t) + Vector3.up * Mathf.Lerp(-0.05f, 0.7f, t);
            m.Stem(top - Vector3.up * 0.1f, end, 0.014f, 0.01f, GreenTone.LeafLight);
            m.Broad(end, way, p.In(0.42f, 0.56f), Mathf.Lerp(40f, 5f, t), k < 2 ? GreenTone.CrotonGold : k % 3 == 0 ? GreenTone.LeafLight : GreenTone.LeafMid, GreeneryMesh.Hand);
        }
        for (int k = 0; k < 6; k++) m.Bead(top + GreeneryMesh.Way(k * 1.05f) * 0.13f - Vector3.up * (0.2f + (k % 2) * 0.2f), 0.15f, 0.24f, k == 0 ? GreenTone.CrotonGold : GreenTone.Fruit);
    }

    static void Cassava(GreeneryMesh m, Pick p)
    {
        for (int k = 0; k < 4; k++)
        {
            var at = p.Spot(0.3f);
            var top = at + Vector3.up * p.In(1.2f, 1.75f) + p.Spot(0.3f);
            m.Stem(at, top, 0.02f, 0.012f, GreenTone.Trunk, 4, true);
            for (int l = 0; l < 9; l++)
            {
                float t = 0.45f + 0.55f * l / 8f;
                Vector3 way = GreeneryMesh.Way(l * 2.4f + k), from = Vector3.Lerp(at, top, t), end = from + way * p.In(0.18f, 0.32f) + Vector3.up * 0.1f;
                m.Blade(from, l * 2.4f + k, 0.3f, 0.012f, 65f, 10f, 1, GreenTone.CrotonRed);
                m.Broad(end, way, p.In(0.18f, 0.26f), p.In(10f, 45f), l > 5 ? GreenTone.LeafLight : GreenTone.LeafMid, GreeneryMesh.Hand);
            }
        }
    }

    static void Pandan(GreeneryMesh m, Pick p)
    {
        for (int k = 0; k < 34; k++)
        {
            float t = k / 33f;
            m.Blade(Vector3.up * (t * 0.22f), k * 2.4f, p.In(0.85f, 1.25f) * Mathf.Lerp(1f, 0.75f, t), 0.06f, Mathf.Lerp(48f, 8f, t), Mathf.Lerp(65f, 25f, t), 3, k % 4 == 0 ? GreenTone.LeafLight : GreenTone.LeafMid, 0.8f);
        }
    }

    static void Tanglad(GreeneryMesh m, Pick p)
    {
        for (int b = 0; b < 62; b++) m.Blade(p.Spot(0.14f), p.Turn(), p.In(0.8f, 1.3f), p.In(0.02f, 0.03f), p.In(4f, 30f), p.In(50f, 120f), 3, p.Often(0.1f) ? GreenTone.Straw : GreenTone.Lemongrass);
    }

    // ------------------------------------------------------------------ on walls (the wall is behind, at z = 0)

    static Vector3 Foot(Pick p) => new Vector3(p.In(-1.2f, 1.2f), 0f, 0.05f + 0.4f * p.R() * p.R());

    static void WallGrass(GreeneryMesh m, Pick p)
    {
        for (int k = 0; k < 17; k++)
        {
            var at = Foot(p);
            float tall = p.In(0.14f, 0.5f);
            var tone = p.Of(GreenTone.Turf, GreenTone.Turf, GreenTone.Guinea, GreenTone.TurfDry);
            for (int b = 0; b < 8; b++) m.Blade(at + new Vector3(p.In(-0.08f, 0.08f), 0f, 0f), p.In(-1.7f, 1.7f), tall * p.In(0.7f, 1.2f), p.In(0.03f, 0.048f), p.In(3f, 32f), p.In(15f, 70f), 2, tone);
        }
    }

    static void WallWeeds(GreeneryMesh m, Pick p)
    {
        for (int k = 0; k < 9; k++)
        {
            var at = Foot(p);
            var top = at + new Vector3(p.In(-0.1f, 0.1f), p.In(0.2f, 0.62f), p.In(0.02f, 0.12f));
            var tone = p.Of(GreenTone.LeafMid, GreenTone.LeafLight, GreenTone.LeafDark);
            m.Stem(at, top, 0.01f, 0.006f, GreenTone.Stem);
            for (int l = 0; l < 8; l++) m.Leaf(Vector3.Lerp(at, top, (l + 0.8f) / 8f), GreeneryMesh.Way(p.In(-1.6f, 1.6f)) + Vector3.up * 0.4f, p.In(0.14f, 0.25f), 0.11f, tone, p.In(0.65f, 1f));
            if (p.Often(0.3f)) m.Flower(top, Vector3.up + Vector3.forward * 0.5f, 0.06f, GreenTone.White, GreenTone.Yellow, 6);
        }
        // A creeper that has started up the wall.
        for (int k = 0; k < 26; k++) m.Leaf(new Vector3(p.In(0.1f, 1.1f), 0.12f + 0.6f * p.R() * p.R(), 0.03f), new Vector3(p.In(-0.6f, 0.6f), p.In(-0.6f, 0.3f), 0.5f), p.In(0.13f, 0.2f), 0.13f, GreenTone.LeafMid, p.In(0.6f, 1f));
        for (int k = 0; k < 14; k++) m.Blade(Foot(p), p.In(-1.6f, 1.6f), p.In(0.12f, 0.32f), 0.028f, 20f, 40f, 2, GreenTone.Turf);
    }

    static void Creeper(GreeneryMesh m, Pick p, GreenTone flower, float size)
    {
        // Lies along the top and hangs down both faces in uneven strands.
        for (int k = 0; k < 62; k++)
            m.Leaf(new Vector3(p.In(-1.2f, 1.2f), p.In(0f, 0.16f), p.In(-0.2f, 0.2f)), GreeneryMesh.Way(p.Turn()) + Vector3.up * p.In(0f, 0.8f), p.In(0.18f, 0.28f), p.In(0.13f, 0.19f), p.Often(0.3f) ? GreenTone.LeafLight : GreenTone.LeafMid, p.In(0.65f, 1f));
        for (int s = 0; s < 19; s++)
        {
            float x = p.In(-1.15f, 1.15f), face = s % 3 == 0 ? -1f : 1f, drop = p.In(0.25f, 1.05f) * (1f - 0.35f * Mathf.Abs(x));
            int count = Mathf.CeilToInt(drop / 0.13f);
            for (int l = 0; l < count; l++)
            {
                var at = new Vector3(x + p.In(-0.09f, 0.09f), -l * 0.13f, face * p.In(0.14f, 0.2f));
                m.Leaf(at, new Vector3(p.In(-0.7f, 0.7f), -0.35f, face * 0.8f), p.In(0.16f, 0.24f), p.In(0.12f, 0.17f), p.Often(0.25f) ? GreenTone.LeafLight : GreenTone.LeafMid, p.In(0.65f, 1f));
                if (size > 0f && p.Often(0.45f)) m.Leaf(at + new Vector3(p.In(-0.08f, 0.08f), 0.04f, face * 0.05f), new Vector3(p.In(-1f, 1f), 0.3f, face), size * 1.3f, size, flower, p.In(0.8f, 1f), 0.1f);
            }
        }
        if (size <= 0f) return;
        for (int k = 0; k < 24; k++) m.Leaf(new Vector3(p.In(-1.2f, 1.2f), p.In(0.1f, 0.24f), p.In(-0.2f, 0.22f)), GreeneryMesh.Way(p.Turn()) + Vector3.up, size * 1.4f, size, flower, p.In(0.8f, 1f), 0.1f);
    }
}
