using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>What one thing on the placeholder map is.</summary>
public enum PlacementKind
{
    /// <summary>A house prefab on a footprint, turned to face the street.</summary>
    House,
    /// <summary>A landmark prefab (the hall, a school block, a shop house) fitted to a footprint.</summary>
    Model,
    /// <summary>The real outline of a building, raised to a height and painted one colour.</summary>
    Block,
    Shed,
    /// <summary>A roof on posts, no walls.</summary>
    Canopy,
    /// <summary>The grounds of a school or a market: a flat tinted slab under its buildings.</summary>
    Grounds,
    /// <summary>A flat slab with an open roof: a basketball court.</summary>
    Court,
    /// <summary>A name written above a building.</summary>
    Sign,
    /// <summary>An orange pole and a notice: here is somewhere to evacuate to.</summary>
    Banner
}

/// <summary>One thing to put on the map, worked out but not yet made. Positions are real metres east and north of the hall.</summary>
public class MockPlacement
{
    public PlacementKind kind;
    /// <summary>The OpenStreetMap id of the building or landmark it comes from.</summary>
    public string sourceId = "";
    public LandmarkCategory category = LandmarkCategory.Other;
    /// <summary>The name of the placeholder model used, if any.</summary>
    public string modelName = "";
    /// <summary>The prefab to place. Null if the library has none: the builder then draws a block of the model's size.</summary>
    public GameObject prefab;
    /// <summary>The model's size in metres, before scaling.</summary>
    public Vector3 modelSize;
    public Vector2 position;
    /// <summary>Degrees about +Y that turn the model's front (+Z) to face the street.</summary>
    public float yaw;
    public Vector3 scale = Vector3.one;
    /// <summary>Counter-clockwise outline for blocks, grounds, canopies and courts.</summary>
    public List<Vector2> outline;
    public float height;
    public Color colour = Color.white;
    public string label = "";
}

/// <summary>Everything the generator will put on the map, and what it made of each building.</summary>
public class MockPlan
{
    public readonly List<MockPlacement> placements = new List<MockPlacement>();
    /// <summary>What the planner decided and why, one line each: how each landmark was drawn, what had no place.</summary>
    public readonly List<string> notes = new List<string>();
    /// <summary>For every building in the region, what became of it: "two-storey", "block", "replaced by ...".</summary>
    public readonly Dictionary<string, string> fates = new Dictionary<string, string>();
    /// <summary>For every ordinary building and every landmark drawn on a lot, by layout id: how wide the lot is along its street and how deep, in metres.</summary>
    public readonly Dictionary<string, Vector2> lots = new Dictionary<string, Vector2>();

    public int Count(PlacementKind kind)
    {
        int n = 0;
        foreach (var p in placements) if (p.kind == kind) n++;
        return n;
    }
}

/// <summary>
/// Works out what stands where on the placeholder map. Every building in the region gets exactly one fate: a house
/// that fits its footprint and faces the street, a row of houses, a plain block, a shed, a canopy, or - when a landmark
/// claims it - part of that landmark. It reads only data, so the same layout and library always give the same plan.
/// </summary>
public static class BarangayMockPlanner
{
    public static MockPlan Plan(BarangayLayout layout, Rect region, PlaceholderLibrary library)
    {
        return new Run(layout, region, library).Execute();
    }

    /// <summary>The colour of a plain block for a kind of building.</summary>
    public static Color BlockColour(BuildingKind kind)
    {
        switch (kind)
        {
            case BuildingKind.Industrial: return new Color(0.62f, 0.63f, 0.66f);
            case BuildingKind.Warehouse:  return new Color(0.55f, 0.59f, 0.62f);
            case BuildingKind.Commercial: return new Color(0.86f, 0.80f, 0.68f);
            case BuildingKind.Retail:     return new Color(0.90f, 0.74f, 0.52f);
            case BuildingKind.Civic:      return new Color(0.70f, 0.76f, 0.86f);
            case BuildingKind.School:     return new Color(0.60f, 0.80f, 0.86f);
            case BuildingKind.Hospital:   return new Color(0.95f, 0.80f, 0.82f);
            case BuildingKind.Religious:  return new Color(0.90f, 0.88f, 0.80f);
            default:                      return new Color(0.76f, 0.73f, 0.68f);
        }
    }

    /// <summary>How tall a plain block is: its storeys if known, otherwise by kind, with a little variety.</summary>
    public static float BlockHeight(MapBuilding b)
    {
        if (b.levels > 0) return b.levels * 3.2f + 0.4f;
        float h;
        switch (b.kind)
        {
            case BuildingKind.Industrial:
            case BuildingKind.Warehouse:   h = 9f; break;
            case BuildingKind.Commercial:  h = 8f; break;
            case BuildingKind.Retail:      h = 6f; break;
            case BuildingKind.Civic:       h = 8f; break;
            case BuildingKind.School:      h = 8f; break;
            case BuildingKind.Hospital:    h = 12f; break;
            case BuildingKind.Religious:   h = 10f; break;
            case BuildingKind.Residential: h = 9f; break;
            default:                       h = 7f; break;
        }
        return h + (MapGeometry.Unit(b.osmId) - 0.5f);
    }

    // ------------------------------------------------------------------ the pieces the planner works with

    /// <summary>A building in the region, with what the planner needs to know about it.</summary>
    sealed class Site
    {
        public MapBuilding b;
        public Vector2 centre;
        public float area;
        public MapGeometry.OrientedRect rect;
        public bool claimed;
        /// <summary>Set when a landmark has taken this building as its own (a shop house or a block).</summary>
        public bool drawnAsLandmark;
        public float drawnHeight;
        public int signs;
    }

    /// <summary>Which way a building faces and how big its front is.</summary>
    sealed class Facing
    {
        public Vector2 front;
        public float frontage;
        public float depth;
        public bool onStreet;
        public RoadClass road;
    }

    /// <summary>The road segments near the region, for finding which street a building faces.</summary>
    sealed class Streets
    {
        readonly List<Vector2> a = new List<Vector2>(), b = new List<Vector2>();
        readonly List<float> penalty = new List<float>();
        readonly List<RoadClass> cls = new List<RoadClass>();

        public Streets(BarangayLayout layout, Rect near)
        {
            foreach (var road in layout.roads)
            {
                // A lane or a footpath is a poor front door: it counts as further away than it is.
                float extra = road.roadClass <= RoadClass.Track ? (road.roadClass == RoadClass.Footway ? 6f : 3f) :
                              road.roadClass == RoadClass.Service ? 3f : 0f;
                for (int i = 0; i + 1 < road.points.Count; i++)
                {
                    Vector2 p = road.points[i], q = road.points[i + 1];
                    if (Mathf.Max(p.x, q.x) < near.xMin || Mathf.Min(p.x, q.x) > near.xMax ||
                        Mathf.Max(p.y, q.y) < near.yMin || Mathf.Min(p.y, q.y) > near.yMax) continue;
                    a.Add(p); b.Add(q); penalty.Add(extra); cls.Add(road.roadClass);
                }
            }
        }

        /// <summary>The nearest street (counting lanes as further away) within reach, and the point on it.</summary>
        public bool Nearest(Vector2 p, float reach, out Vector2 closest, out RoadClass roadClass)
        {
            closest = p;
            roadClass = RoadClass.Footway;
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < a.Count; i++)
            {
                Vector2 ab = b[i] - a[i];
                float len2 = ab.sqrMagnitude;
                float t = len2 < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a[i], ab) / len2);
                Vector2 c = a[i] + ab * t;
                float d = (p - c).magnitude;
                if (d > reach) continue;
                float score = d + penalty[i];
                if (score < best - 1e-4f) { best = score; closest = c; roadClass = cls[i]; found = true; }
            }
            return found;
        }
    }

    // ------------------------------------------------------------------ one run of the planner

    sealed class Run
    {
        const float StreetReach = 40f;

        readonly BarangayLayout layout;
        readonly Rect region;
        readonly PlaceholderLibrary lib;
        readonly MockPlan plan = new MockPlan();
        readonly List<Vector2> shopPoints = new List<Vector2>();
        readonly List<Site> sites = new List<Site>();
        Streets streets;
        bool warnedNoHouses;

        public Run(BarangayLayout layout, Rect region, PlaceholderLibrary library)
        {
            this.layout = layout;
            this.region = region;
            lib = library;
        }

        public MockPlan Execute()
        {
            foreach (var b in layout.BuildingsIn(region).OrderBy(b => b.osmId, StringComparer.Ordinal))
            {
                var ring = MapGeometry.CounterClockwise(b.outline);
                sites.Add(new Site
                {
                    b = b,
                    centre = MapGeometry.Centroid(ring),
                    area = MapGeometry.SignedArea(ring),
                    rect = MapGeometry.MinimumRectangle(ring)
                });
            }
            streets = new Streets(layout, Rect.MinMaxRect(region.xMin - 60f, region.yMin - 60f, region.xMax + 60f, region.yMax + 60f));

            foreach (var l in layout.landmarks.Where(l => !l.positionKnown).OrderBy(l => l.id, StringComparer.Ordinal))
                plan.notes.Add(l.Label + ": no position is known, so it is not on the map. Add one in Docs/Maps/mabuhay-overrides.json.");

            // Shop-like landmarks mark the buildings they stand in as commercial, so those get shop houses.
            foreach (var l in layout.landmarks.Where(l => l.positionKnown && region.Contains(l.position) && IsShopCategory(l.category)))
                shopPoints.Add(l.position);

            // Landmarks first, in a fixed order, so they claim their buildings before the houses are chosen.
            foreach (var l in layout.landmarks.Where(l => l.positionKnown && region.Contains(l.position)).OrderBy(l => l.id, StringComparer.Ordinal))
                PlaceLandmark(l);

            foreach (var s in sites)
                if (!s.claimed) PlaceBuilding(s);
            return plan;
        }

        // ---------------------------------------------------------------- ordinary buildings

        void PlaceBuilding(Site s)
        {
            var b = s.b;
            if (b.kind == BuildingKind.Roof)
            {
                plan.placements.Add(new MockPlacement
                {
                    kind = PlacementKind.Canopy, sourceId = b.osmId, outline = MapGeometry.CounterClockwise(b.outline),
                    height = 4f, colour = new Color(0.55f, 0.52f, 0.5f)
                });
                plan.fates[b.osmId] = "canopy";
                return;
            }

            // A building entered in the library by its own id has a model of its own, in place of its block or houses.
            var lot = FaceStreet(s.rect, b.osmId);
            plan.lots[b.osmId] = new Vector2(lot.frontage, lot.depth);
            var own = lib.namedLandmarks.FirstOrDefault(n => n.name == b.osmId && n.model != null && n.model.prefab != null);
            if (own != null)
            {
                LotScale(own.model, new LandmarkStyle { lotFill = own.lotFill, maxLotScale = own.maxLotScale }, lot, out float sx, out float sz);
                AddModel(new MapLandmark { id = b.osmId, category = LandmarkCategory.Other }, own.model, s.rect.centre, lot.front, sx, sz);
                plan.fates[b.osmId] = "own model: " + own.model.name;
                return;
            }

            // Shops and retail get a commercial house when the library has one; without one they stay plain blocks.
            bool shops = IsShop(s);
            bool shopHouses = shops && lib.houses.Any(h => h.use != HouseUse.Residential);
            bool heavy = b.kind == BuildingKind.Industrial || b.kind == BuildingKind.Warehouse || (shops && !shopHouses) ||
                         b.kind == BuildingKind.Civic || b.kind == BuildingKind.School ||
                         b.kind == BuildingKind.Hospital || b.kind == BuildingKind.Religious;
            if (heavy || s.area > lib.blockArea)
            {
                AddBlock(b.osmId, MapGeometry.CounterClockwise(b.outline), BlockHeight(b), BlockColour(b.kind), LandmarkCategory.Other);
                plan.fates[b.osmId] = "block";
            }
            else if (s.area < lib.shedArea)
            {
                AddBlock(b.osmId, MapGeometry.CounterClockwise(b.outline), 2.6f, new Color(0.70f, 0.66f, 0.60f), LandmarkCategory.Other);
                plan.fates[b.osmId] = "shed";
            }
            else if (lib.houses.Count == 0)
            {
                if (!warnedNoHouses)
                {
                    plan.notes.Add("The library has no houses, so every house is a plain block. Run Bayanihan > Make Placeholder Prefabs.");
                    warnedNoHouses = true;
                }
                AddBlock(b.osmId, MapGeometry.CounterClockwise(b.outline), 6f, BlockColour(BuildingKind.House), LandmarkCategory.Other);
                plan.fates[b.osmId] = "block";
            }
            else PlaceHouses(s);
        }

        void PlaceHouses(Site s)
        {
            var id = s.b.osmId;
            var f = FaceStreet(s.rect, id);
            bool majorStreet = f.onStreet && f.road >= RoadClass.Tertiary;

            int units = 1;
            if (f.frontage > lib.rowSplit * lib.rowUnit)
                units = Mathf.Clamp(Mathf.RoundToInt(f.frontage / lib.rowUnit), 2, 6);
            float unitFrontage = f.frontage / units;
            Vector2 widthAxis = new Vector2(f.front.y, -f.front.x);     // the model's +X once it is turned to face the street

            string last = "";
            var use = WantedUse(s);
            for (int i = 0; i < units; i++)
            {
                string key = units == 1 ? id : id + "#" + i;
                int vi = ChooseVariant(key, unitFrontage, f.depth, majorStreet, s.b.levels, s.area / units, use, out float sx, out float sz);
                var v = lib.houses[vi];
                plan.placements.Add(new MockPlacement
                {
                    kind = PlacementKind.House, sourceId = id, modelName = v.name, prefab = v.prefab, modelSize = v.size,
                    position = s.rect.centre + widthAxis * (((i + 0.5f) / units - 0.5f) * f.frontage),
                    yaw = MapGeometry.Heading(f.front),
                    scale = GameScale(new Vector3(sx, Mathf.Clamp(Mathf.Sqrt(sx * sz), 0.9f, 1.25f), sz))
                });
                last = v.name;
            }
            plan.fates[id] = units == 1 ? last : units + " houses in a row";
        }

        /// <summary>
        /// The house that needs the least stretching to fill the plot. A shop is preferred on a main street and avoided
        /// on a side street, a tower is avoided on a small plot, a plot with known storeys prefers that many, and a
        /// little repeatable variety stops a whole street from being one house.
        /// </summary>
        int ChooseVariant(string key, float frontage, float depth, bool majorStreet, int levels, float area, HouseUse use, out float sx, out float sz)
        {
            int best = 0;
            float bestCost = float.MaxValue;
            bool useExists = lib.houses.Any(h => h.use == use);
            for (int i = 0; i < lib.houses.Count; i++)
            {
                var v = lib.houses[i];
                if (v.size.x <= 0.1f || v.size.z <= 0.1f) continue;
                if (useExists && v.use != HouseUse.Any && v.use != use) continue;
                float cost = Mathf.Abs(Mathf.Log(frontage / v.size.x)) + Mathf.Abs(Mathf.Log(depth / v.size.z));
                if (v.type == HouseType.Shop) cost += majorStreet ? -0.2f : 0.4f;
                if (v.type == HouseType.Tower && area < 45f) cost += 0.6f;
                if (levels > 0) cost += 0.3f * Mathf.Abs(v.storeys - levels);
                cost += 0.25f * MapGeometry.Unit(key + "/" + i);
                if (cost < bestCost) { bestCost = cost; best = i; }
            }
            var chosen = lib.houses[best];
            sx = Mathf.Clamp(frontage / Mathf.Max(chosen.size.x, 0.1f), lib.minStretch, lib.maxStretch);
            sz = Mathf.Clamp(depth / Mathf.Max(chosen.size.z, 0.1f), lib.minStretch, lib.maxStretch);
            return best;
        }

        // ---------------------------------------------------------------- landmarks

        static bool IsShopCategory(LandmarkCategory c) =>
            c == LandmarkCategory.Market || c == LandmarkCategory.Grocery || c == LandmarkCategory.Bank ||
            c == LandmarkCategory.Pawnshop || c == LandmarkCategory.Pharmacy;

        /// <summary>A building is a shop if OpenStreetMap says so, or a shop-like landmark stands in it.</summary>
        bool IsShop(Site s) =>
            s.b.kind == BuildingKind.Commercial || s.b.kind == BuildingKind.Retail ||
            shopPoints.Any(p => s.rect.Contains(p, lib.hostReach)) || FacesMainRoad(s);

        /// <summary>A building that faces a main road (tertiary or bigger) is on a shopping street.</summary>
        bool FacesMainRoad(Site s)
        {
            var f = FaceStreet(s.rect, s.b.osmId);
            return f.onStreet && f.road >= RoadClass.Tertiary;
        }

        /// <summary>Shops get commercial houses; everything else gets residential ones.</summary>
        HouseUse WantedUse(Site s) => IsShop(s) ? HouseUse.Commercial : HouseUse.Residential;

        void PlaceLandmark(MapLandmark l)
        {
            var style = lib.StyleFor(l);
            Color colour = style.colour.a > 0f ? style.colour : BarangayLayoutView.LandmarkColour(l.category);
            string label = !string.IsNullOrEmpty(style.sign) ? style.sign : l.Label;
            float signHeight;

            if (l.footprint.Count >= 3 && FillsOwnOutline(style))
            {
                // Its own model, and an outline of its own (a mall, a hospital's grounds): the model fills the outline.
                var lot = MapGeometry.MinimumRectangle(MapGeometry.CounterClockwise(l.footprint));
                var lf = FaceStreet(lot, l.id);
                plan.lots[l.id] = new Vector2(lf.frontage, lf.depth);
                LotScale(style.model, style, lf, out float lx, out float lz);
                AddModel(l, style.model, lot.centre, lf.front, lx, lz, true);
                signHeight = GameHeight(style.model.size.y * Mathf.Clamp(Mathf.Sqrt(lx * lz), 0.7f, 1.25f));
                ClearUnder(l, lot.centre, lf, style.model, lx, lz, signHeight);
                plan.notes.Add(l.Label + ": " + style.model.name + " scaled " + lx.ToString("0.00") + " x " + lz.ToString("0.00") +
                               " to fill its " + Mathf.RoundToInt(lot.sizeU) + " x " + Mathf.RoundToInt(lot.sizeV) + " m lot.");
            }
            else if (l.footprint.Count >= 3 && !style.realSize)
            {
                var fp = MapGeometry.CounterClockwise(l.footprint);
                float fArea = MapGeometry.SignedArea(fp);
                var inside = sites.Where(s => !s.claimed && MapGeometry.Contains(fp, s.centre)).ToList();
                float insideArea = inside.Sum(s => s.area);

                if (inside.Count > 0 && fArea > 1.3f * insideArea)
                {
                    // Grounds: the footprint is the whole site, and the buildings in it are the buildings.
                    plan.placements.Add(new MockPlacement
                    {
                        kind = PlacementKind.Grounds, sourceId = l.id, category = l.category, outline = fp,
                        colour = Color.Lerp(colour, new Color(0.62f, 0.66f, 0.56f), 0.65f)
                    });
                    float top = GameHeight(style.blockHeight);
                    foreach (var s in inside)
                    {
                        s.claimed = true;
                        top = Mathf.Max(top, PlaceInGrounds(s, l, style, colour));
                    }
                    plan.notes.Add(l.Label + ": grounds of " + Mathf.RoundToInt(fArea) + " m2 with " + inside.Count + " building" + (inside.Count == 1 ? "" : "s") + " in them.");
                    signHeight = top;
                }
                else
                {
                    foreach (var s in inside) { s.claimed = true; plan.fates[s.b.osmId] = "replaced by " + l.Label; }
                    signHeight = PlaceOn(l, style, colour, fp, MapGeometry.MinimumRectangle(fp), fArea);
                }
            }
            else
            {
                var host = FindHost(l.position);
                if (host != null && host.drawnAsLandmark)
                {
                    signHeight = host.drawnHeight;      // another landmark already drew this building: add a sign to it
                    plan.notes.Add(l.Label + ": in the same building as another landmark, so it only adds a sign.");
                }
                else if (host != null)
                {
                    host.claimed = true;
                    host.drawnAsLandmark = true;
                    var ring = MapGeometry.CounterClockwise(host.b.outline);
                    // A mall is a mall whichever shop in it is listed first: only a plain house or shed takes its tenant's colour.
                    bool plain = host.b.kind == BuildingKind.House || host.b.kind == BuildingKind.Generic ||
                                 host.b.kind == BuildingKind.Residential || host.b.kind == BuildingKind.Other;
                    signHeight = PlaceOn(l, style, colour, ring, host.rect, host.area, plain ? colour : BlockColour(host.b.kind));
                    host.drawnHeight = signHeight;
                    plan.fates[host.b.osmId] = "landmark: " + l.Label;
                }
                else signHeight = PlaceStandalone(l, style, colour);
                if (host != null) { signHeight += 2.5f * host.signs; host.signs++; }
            }

            if (label.Length > 0)
                plan.placements.Add(new MockPlacement
                {
                    kind = PlacementKind.Sign, sourceId = l.id, category = l.category, position = l.position,
                    height = signHeight + 3f, colour = colour, label = label
                });
            if (l.IsEvacuationSite)
                plan.placements.Add(new MockPlacement
                {
                    kind = PlacementKind.Banner, sourceId = l.id, category = l.category, position = l.position,
                    height = Mathf.Max(signHeight + 8f, 14f), colour = l.verified && l.evacuationRole == EvacuationRole.Designated
                        ? new Color(0.25f, 0.85f, 0.35f) : new Color(1f, 0.55f, 0.1f),
                    label = l.verified && l.evacuationRole == EvacuationRole.Designated ? "Evacuation site" : "Evacuation site (unconfirmed)"
                });
        }

        /// <summary>
        /// A landmark that is one building, with its own outline: the model if it fits, a shop house if it is small, a
        /// court if it is a court, otherwise a coloured block. Returns the height of what was drawn.
        /// </summary>
        float PlaceOn(MapLandmark l, LandmarkStyle style, Color colour, IList<Vector2> outline, MapGeometry.OrientedRect rect, float area, Color? blockColour = null)
        {
            var lot = FaceStreet(rect, l.id);
            plan.lots[l.id] = new Vector2(lot.frontage, lot.depth);
            switch (style.placement)
            {
                case LandmarkPlacement.Court:
                    plan.placements.Add(new MockPlacement
                    {
                        kind = PlacementKind.Court, sourceId = l.id, category = l.category, outline = new List<Vector2>(outline),
                        height = 5.5f, colour = colour
                    });
                    plan.notes.Add(l.Label + ": a slab with an open roof.");
                    return 5.5f;

                case LandmarkPlacement.Prefab:
                    if (style.model != null && TryFitModel(l, style.model, style, rect, out float modelHeight, l.Label)) return modelHeight;
                    break;

                case LandmarkPlacement.Parts:
                    {
                        var f = FaceStreet(rect, l.id);
                        var part = BestPart(style, l.id, f, out float px, out float pz);
                        if (part != null)
                        {
                            AddModel(l, part, rect.centre, f.front, px, pz);
                            plan.notes.Add(l.Label + ": " + part.name + " fitted at " + px.ToString("0.00") + " x " + pz.ToString("0.00") + ".");
                            return part.size.y * Mathf.Clamp(Mathf.Sqrt(px * pz), 0.7f, 1.2f);
                        }
                        break;
                    }

                case LandmarkPlacement.ShopHouse:
                    if (area <= lib.hostMaxArea)
                    {
                        var f = FaceStreet(rect, l.id);
                        var shop = BestShop(l.id, f, out float sx, out float sz);
                        if (shop != null)
                        {
                            AddModel(l, shop, rect.centre, f.front, sx, sz);
                            plan.notes.Add(l.Label + ": a shop house (" + shop.name + ") on a " + Mathf.RoundToInt(area) + " m2 building.");
                            return shop.size.y * Mathf.Clamp(Mathf.Sqrt(sx * sz), 0.9f, 1.25f);
                        }
                    }
                    break;
            }

            AddBlock(l.id, new List<Vector2>(outline), style.blockHeight, blockColour ?? colour, l.category);
            plan.notes.Add(l.Label + ": a block of its " + Mathf.RoundToInt(rect.sizeU) + " x " + Mathf.RoundToInt(rect.sizeV) + " m outline" +
                           (style.placement == LandmarkPlacement.Prefab ? ", too far from the model's size to fit it" : "") + ".");
            return GameHeight(style.blockHeight);
        }

        /// <summary>A landmark with no building to stand in: a shop house (or a block) of its own, facing the nearest street.</summary>
        float PlaceStandalone(MapLandmark l, LandmarkStyle style, Color colour)
        {
            var shops = lib.houses.Where(h => h.type == HouseType.Shop && h.size.x > 0.1f).ToList();
            Vector2 size = shops.Count > 0 ? new Vector2(shops[0].size.x, shops[0].size.z) : new Vector2(6f, 6f);
            var probe = new MapGeometry.OrientedRect { centre = l.position, axisU = Vector2.right, axisV = Vector2.up, sizeU = size.x, sizeV = size.y };
            var f = FaceStreet(probe, l.id);
            Vector2 width = new Vector2(f.front.y, -f.front.x);
            var rect = new MapGeometry.OrientedRect { centre = l.position, axisU = width, axisV = f.front, sizeU = size.x, sizeV = size.y };

            foreach (var s in sites)
                if (!s.claimed && rect.Contains(s.centre, 1f)) { s.claimed = true; plan.fates[s.b.osmId] = "replaced by " + l.Label; }

            if (style.realSize && style.model != null && style.model.prefab != null)
            {
                AddModel(l, style.model, l.position, f.front, 1f, 1f, true);
                plan.notes.Add(l.Label + ": no building at its position, so its own model stands there at real size.");
                return style.model.size.y;
            }

            if (style.placement == LandmarkPlacement.ShopHouse || style.placement == LandmarkPlacement.Prefab)
            {
                if (shops.Count > 0)
                {
                    var shop = shops[(int)(MapGeometry.StableHash(l.id) % (uint)shops.Count)];
                    AddModel(l, shop, l.position, f.front, 1f, 1f);
                    plan.notes.Add(l.Label + ": no building at its position, so a " + shop.name + " stands there facing the street.");
                    return shop.size.y;
                }
            }
            AddBlock(l.id, rect.Corners(), Mathf.Min(style.blockHeight, 8f), colour, l.category);
            plan.notes.Add(l.Label + ": no building at its position, so a " + Mathf.RoundToInt(size.x) + " x " + Mathf.RoundToInt(size.y) + " m block stands there.");
            return GameHeight(Mathf.Min(style.blockHeight, 8f));
        }

        /// <summary>One building inside a landmark's grounds: the best-fitting part if there are any, otherwise a block.</summary>
        float PlaceInGrounds(Site s, MapLandmark l, LandmarkStyle style, Color colour)
        {
            if (style.placement == LandmarkPlacement.Parts)
            {
                var f = FaceStreet(s.rect, s.b.osmId);
                var part = BestPart(style, s.b.osmId, f, out float px, out float pz);
                if (part != null)
                {
                    AddModel(l, part, s.rect.centre, f.front, px, pz);
                    plan.fates[s.b.osmId] = l.Label + ": " + part.name;
                    return part.size.y * Mathf.Clamp(Mathf.Sqrt(px * pz), 0.7f, 1.2f);
                }
            }
            AddBlock(s.b.osmId, MapGeometry.CounterClockwise(s.b.outline), style.blockHeight, Color.Lerp(colour, Color.white, 0.25f), l.category);
            plan.fates[s.b.osmId] = l.Label + ": block";
            return GameHeight(style.blockHeight);
        }

        bool TryFitModel(MapLandmark l, PlaceholderModel model, LandmarkStyle style, MapGeometry.OrientedRect rect, out float height, string what)
        {
            height = 0f;
            if (model.size.x <= 0.1f || model.size.z <= 0.1f) return false;
            var f = FaceStreet(rect, l.id);
            float sx = f.frontage / model.size.x, sz = f.depth / model.size.z;
            if (style.realSize && style.fitToLot) LotScale(model, style, f, out sx, out sz);
            else if (style.realSize) sx = sz = 1f;
            else if (sx < style.minScale || sx > style.maxScale || sz < style.minScale || sz > style.maxScale) return false;
            // A real-size model stands on the layout's own position, not on the centre of whichever building it overlaps;
            // one scaled to its lot is centred on the lot.
            Vector2 at = style.realSize && !style.fitToLot ? l.position : rect.centre;
            AddModel(l, model, at, f.front, sx, sz, true);
            plan.notes.Add(what + ": " + model.name + " model fitted at " + sx.ToString("0.00") + " x " + sz.ToString("0.00") +
                           (style.fitToLot ? " to fill its " + Mathf.RoundToInt(rect.sizeU) + " x " + Mathf.RoundToInt(rect.sizeV) + " m lot." : ". Swap in the real model when it is made."));
            height = GameHeight(model.size.y * Mathf.Clamp(Mathf.Sqrt(sx * sz), 0.7f, 1.2f));
            if (style.realSize && style.fitToLot) ClearUnder(l, at, f, model, sx, sz, height);
            return true;
        }

        /// <summary>
        /// How much a landmark's own model is scaled to fill its lot: up to <see cref="LandmarkStyle.lotFill"/> of it,
        /// never below real size, never past <see cref="LandmarkStyle.maxLotScale"/>, and at most a quarter out of
        /// proportion so the model still looks like itself.
        /// </summary>
        static bool FillsOwnOutline(LandmarkStyle style) =>
            style.realSize && style.fitToLot && style.model != null && style.model.prefab != null &&
            style.model.size.x > 0.1f && style.model.size.z > 0.1f;

        static void LotScale(PlaceholderModel model, LandmarkStyle style, Facing f, out float sx, out float sz)
        {
            float fx = f.frontage * style.lotFill / model.size.x;
            float fz = f.depth * style.lotFill / model.size.z;
            float s = Mathf.Clamp(Mathf.Min(fx, fz), 1f, style.maxLotScale);
            sx = Mathf.Clamp(fx, s, s * 1.25f);
            sz = Mathf.Clamp(fz, s, s * 1.25f);
        }

        /// <summary>
        /// The buildings a scaled-up landmark now covers are part of it: no house is drawn inside the model, and a shop
        /// listed in one of them only adds its sign.
        /// </summary>
        void ClearUnder(MapLandmark l, Vector2 centre, Facing f, PlaceholderModel model, float sx, float sz, float height)
        {
            var under = new MapGeometry.OrientedRect
            {
                centre = centre, axisU = new Vector2(f.front.y, -f.front.x), axisV = f.front,
                sizeU = model.size.x * sx, sizeV = model.size.z * sz
            };
            foreach (var s in sites)
            {
                if (s.claimed || !under.Contains(s.centre)) continue;
                s.claimed = true;
                s.drawnAsLandmark = true;
                s.drawnHeight = height;
                plan.fates[s.b.osmId] = "under " + l.Label;
            }
        }

        PlaceholderModel BestPart(LandmarkStyle style, string key, Facing f, out float sx, out float sz)
        {
            PlaceholderModel best = null;
            float bestCost = float.MaxValue;
            sx = sz = 1f;
            for (int i = 0; i < style.parts.Count; i++)
            {
                var p = style.parts[i];
                if (p.size.x <= 0.1f || p.size.z <= 0.1f) continue;
                float x = f.frontage / p.size.x, z = f.depth / p.size.z;
                if (x < style.minScale || x > style.maxScale || z < style.minScale || z > style.maxScale) continue;
                float cost = Mathf.Abs(Mathf.Log(x)) + Mathf.Abs(Mathf.Log(z)) + 0.25f * MapGeometry.Unit(key + "/" + i);
                if (cost < bestCost) { bestCost = cost; best = p; sx = x; sz = z; }
            }
            return best;
        }

        HouseVariant BestShop(string key, Facing f, out float sx, out float sz)
        {
            HouseVariant best = null;
            float bestCost = float.MaxValue;
            sx = sz = 1f;
            for (int i = 0; i < lib.houses.Count; i++)
            {
                var v = lib.houses[i];
                if (v.type != HouseType.Shop || v.size.x <= 0.1f || v.size.z <= 0.1f) continue;
                float x = f.frontage / v.size.x, z = f.depth / v.size.z;
                if (x < lib.minStretch || x > lib.maxStretch || z < lib.minStretch || z > lib.maxStretch) continue;
                float cost = Mathf.Abs(Mathf.Log(x)) + Mathf.Abs(Mathf.Log(z)) + 0.25f * MapGeometry.Unit(key + "/" + i);
                if (cost < bestCost) { bestCost = cost; best = v; sx = x; sz = z; }
            }
            return best;
        }

        /// <summary>The building a shop node is in, or the nearest one within reach (shops often sit on the pavement).</summary>
        Site FindHost(Vector2 p)
        {
            Site best = null;
            float bestDistance = float.MaxValue;
            foreach (var s in sites)
            {
                if (s.area < lib.shedArea) continue;            // a shed is not somewhere to run a shop
                if (!s.rect.Contains(p, lib.hostReach + 1f)) continue;
                float d = MapGeometry.Contains(s.b.outline, p) ? 0f : DistanceToRing(s.b.outline, p);
                if (d > lib.hostReach) continue;
                // Inside two buildings, the smaller one is the one that is meant.
                if (d < bestDistance - 1e-3f || (Mathf.Abs(d - bestDistance) <= 1e-3f && best != null && s.area < best.area))
                {
                    best = s;
                    bestDistance = d;
                }
            }
            return best;
        }

        static float DistanceToRing(IList<Vector2> ring, Vector2 p)
        {
            var closed = new List<Vector2>(ring) { ring[0] };
            return MapGeometry.DistanceToPolyline(closed, p, out _);
        }

        // ---------------------------------------------------------------- facing the street

        /// <summary>
        /// Which way a building faces: towards the nearest street, as the best of the four sides of its rectangle. The
        /// frontage is the side that faces the street, the depth the other. With no street near, the long side faces
        /// one way or the other, chosen by the building's id so the same plan is made every time.
        /// </summary>
        /// <summary>
        /// Landmarks whose front faces a road named here rather than the nearest one, by their layout id. Each stands square
        /// and parallel to that road (see <see cref="AlignToRoad"/>).
        /// </summary>
        public static readonly Dictionary<string, string> FrontRoads = new Dictionary<string, string>
        {
            { "r10749238", "Purificacion Street" },     // Iglesia Ni Cristo: its entrance on the main road, across a forecourt
            { "n10230935465", "Hebron Street" },        // The Feast Carmona: on Hebron Street, by Mabuhay Elementary School
            { "x-barangay-outpost", "Hebron Street" },  // The barangay outpost: next to The Feast
            { "x-mlhuillier-pawnshop", "J. M. Loyola Street" },     // M Lhuillier: at Hebron's corner, its shopfront on Loyola
        };

        /// <summary>Kept for old callers: no landmark's front is set by angle any more.</summary>
        public static readonly Dictionary<string, float> FrontOverrides = new Dictionary<string, float>();

        Facing FaceStreet(MapGeometry.OrientedRect rect, string id)
        {
            var f = new Facing();
            if (FrontOverrides.TryGetValue(id, out float degrees))
            {
                float rad = degrees * Mathf.Deg2Rad;
                f.front = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad));
                f.onStreet = true;
                bool alongU = Mathf.Abs(Vector2.Dot(f.front, rect.axisU)) > 0.5f;
                f.frontage = alongU ? rect.sizeV : rect.sizeU;
                f.depth = alongU ? rect.sizeU : rect.sizeV;
                return f;
            }
            Vector2 toStreet = Vector2.zero;
            if (streets.Nearest(rect.centre, StreetReach, out Vector2 closest, out RoadClass road))
            {
                toStreet = closest - rect.centre;
                f.onStreet = true;
                f.road = road;
            }
            // The lot is measured from the road the landmark will be turned to, or its width and depth are swapped.
            if (FrontRoads.TryGetValue(id ?? "", out string named) && NearestRoad(rect.centre, named, out closest, out _, out MapRoad front))
            {
                toStreet = closest - rect.centre;
                f.onStreet = true;
                f.road = front.roadClass;
            }
            if (toStreet.sqrMagnitude > 0.25f)
            {
                Vector2 dir = toStreet.normalized;
                Vector2[] sides = { rect.axisU, -rect.axisU, rect.axisV, -rect.axisV };
                float bestDot = float.MinValue;
                foreach (var side in sides)
                {
                    float dot = Vector2.Dot(side, dir);
                    if (dot > bestDot + 1e-4f) { bestDot = dot; f.front = side; }
                }
            }
            else
            {
                f.onStreet = false;
                f.front = MapGeometry.Unit(id) < 0.5f ? rect.axisV : -rect.axisV;
            }
            bool frontIsAlongU = Mathf.Abs(Vector2.Dot(f.front, rect.axisU)) > 0.5f;
            f.frontage = frontIsAlongU ? rect.sizeV : rect.sizeU;
            f.depth = frontIsAlongU ? rect.sizeU : rect.sizeV;
            return f;
        }

        // ---------------------------------------------------------------- adding things

        void AddBlock(string id, List<Vector2> outline, float height, Color colour, LandmarkCategory category)
        {
            plan.placements.Add(new MockPlacement
            {
                kind = height <= 3f ? PlacementKind.Shed : PlacementKind.Block, sourceId = id, category = category,
                outline = outline, height = GameHeight(height), colour = colour     // a shed is told by its real height
            });
        }

        void AddModel(MapLandmark l, PlaceholderModel model, Vector2 position, Vector2 front, float sx, float sz, bool alignToRoad = false)
        {
            if (alignToRoad) AlignToRoad(l, model, ref position, ref front, ref sx, ref sz);
            plan.placements.Add(new MockPlacement
            {
                kind = PlacementKind.Model, sourceId = l.id, category = l.category, modelName = model.name, prefab = model.prefab,
                modelSize = model.size, position = position, yaw = MapGeometry.Heading(front),
                scale = GameScale(new Vector3(sx, Mathf.Clamp(Mathf.Sqrt(sx * sz), 0.7f, 1.25f), sz))
            });
        }

        /// <summary>
        /// Turns a landmark square to its road, its front parallel to it: the road named in <see cref="FrontRoads"/>, or the
        /// nearest street. A landmark with a named road is also moved up to it: one with a lot to the lot's edge on that
        /// side, with a paved forecourt between it and the street; one with only a point (no lot) to just behind the
        /// road's edge, on the point's side of the road. Either way it is slid along the road, if need be, until no other
        /// street runs through it.
        /// </summary>
        void AlignToRoad(MapLandmark l, PlaceholderModel model, ref Vector2 position, ref Vector2 front, ref float sx, ref float sz)
        {
            FrontRoads.TryGetValue(l.id ?? "", out string named);
            if (!NearestRoad(position, named, out Vector2 closest, out Vector2 along, out MapRoad road)) return;
            Vector2 toRoad = closest - position;
            if (toRoad.sqrMagnitude < 1e-4f) return;
            var normal = MapGeometry.Left(along);
            var newFront = Vector2.Dot(normal, toRoad) >= 0f ? normal : -normal;
            // A turn of more than 45 degrees puts the frontage along the other side of the lot.
            if (Mathf.Abs(Vector2.Dot(newFront, front)) < 0.7071f) { float t = sx; sx = sz; sz = t; }
            front = newFront;
            if (string.IsNullOrEmpty(named)) return;

            float halfDepth = model.size.z * sz * lib.buildingWidthScale * 0.5f, halfWidth = model.size.x * sx * lib.buildingWidthScale * 0.5f;
            float roadHalf = lib.roadWidths.For(road.roadClass) * 0.5f;
            Vector2 side = new Vector2(front.y, -front.x);
            if (l.footprint != null && l.footprint.Count >= 3)
            {
                // To the lot's edge on the road's side.
                float exit = 0f;
                for (float t = 0f; t < 200f; t += 0.5f)
                    if (MapGeometry.Contains(l.footprint, position + front * t)) exit = t; else if (t > exit + 1f) break;
                float move = Mathf.Max(0f, exit - halfDepth);
                position += front * move;
                // The forecourt: from the front wall to the street's edge, as wide as the building.
                float gap = Vector2.Dot(closest - position, front) - halfDepth - roadHalf;
                if (gap > 1f)
                {
                    Vector2 a = position + front * halfDepth, b = position + front * (halfDepth + gap);
                    plan.placements.Add(new MockPlacement
                    {
                        kind = PlacementKind.Grounds, sourceId = l.id + "-forecourt", category = l.category,
                        outline = MapGeometry.CounterClockwise(new List<Vector2> { a - side * halfWidth, a + side * halfWidth, b + side * halfWidth, b - side * halfWidth }),
                        colour = new Color(0.62f, 0.61f, 0.58f),
                    });
                    plan.notes.Add(l.Label + ": faces " + named + " across a " + gap.ToString("0.0") + " m forecourt.");
                }
            }
            else
            {
                // Just behind the road's edge, on the side the point is on.
                Vector2 along2 = closest + side * Vector2.Dot(position - closest, side);
                position = along2 - front * (roadHalf + 1.5f + halfDepth);
                plan.notes.Add(l.Label + ": faces " + named + ", " + 1.5f + " m back from its edge.");
            }

            // Slide along the road until no other street runs through the building (a corner site).
            for (int step = 0; step < 30; step++)
            {
                Vector2 push = Vector2.zero;
                foreach (var r in layout.roads)
                {
                    if (r == road || r.points.Count < 2 || r.roadClass == RoadClass.Footway || r.name == named) continue;
                    // The lot's own driveway is no street to stand clear of.
                    if (r.roadClass == RoadClass.Service && l.footprint != null && l.footprint.Count >= 3 && r.points.Any(q => MapGeometry.Contains(l.footprint, q))) continue;
                    float reach = lib.roadWidths.For(r.roadClass) * 0.5f + 0.5f;
                    for (int i = 0; i + 1 < r.points.Count; i++)
                    {
                        Vector2 a = r.points[i], b = r.points[i + 1];
                        for (float t = 0f; t <= 1f; t += 0.1f)
                        {
                            Vector2 q = Vector2.Lerp(a, b, t), d = q - position;
                            float u = Vector2.Dot(d, side), v = Vector2.Dot(d, front);
                            if (Mathf.Abs(u) < halfWidth + reach && Mathf.Abs(v) < halfDepth + reach) push -= side * Mathf.Sign(u == 0f ? 1f : u);
                        }
                    }
                }
                if (push == Vector2.zero) break;
                position += side * Mathf.Sign(Vector2.Dot(push, side)) * 1f;
            }
        }

        /// <summary>The nearest point on a road (one with this name, or any street but a footpath), and its direction.</summary>
        bool NearestRoad(Vector2 p, string named, out Vector2 closest, out Vector2 along, out MapRoad road)
        {
            closest = p; along = Vector2.right; road = null;
            float best = string.IsNullOrEmpty(named) ? 40f : 400f;
            foreach (var r in layout.roads)
            {
                if (r.points.Count < 2) continue;
                if (!string.IsNullOrEmpty(named) ? r.name != named : r.roadClass == RoadClass.Footway) continue;
                for (int i = 0; i + 1 < r.points.Count; i++)
                {
                    Vector2 a = r.points[i], ab = r.points[i + 1] - a;
                    float len2 = ab.sqrMagnitude;
                    if (len2 < 1e-6f) continue;
                    var c = a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                    float d = Vector2.Distance(p, c) - lib.roadWidths.For(r.roadClass) * 0.5f;
                    if (d < best) { best = d; closest = c; along = ab.normalized; road = r; }
                }
            }
            return road != null;
        }

        /// <summary>A model's fitted scale, made roomier for the game's characters (see <see cref="PlaceholderLibrary.buildingHeightScale"/>).</summary>
        Vector3 GameScale(Vector3 fitted) =>
            new Vector3(fitted.x * lib.buildingWidthScale, fitted.y * lib.buildingHeightScale, fitted.z * lib.buildingWidthScale);

        /// <summary>A real height in metres, drawn at the game's building scale.</summary>
        float GameHeight(float real) => real * lib.buildingHeightScale;
    }
}
