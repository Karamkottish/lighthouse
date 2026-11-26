using System;
using System.Numerics;

namespace Lighthouse.Core
{
    /// <summary>A finished ship model: the main mesh, an optional spinning radar, and size data for physics.</summary>
    public sealed class ShipModelData
    {
        public MeshData Body = new MeshData();
        public MeshData Radar;                 // separate so it can spin
        public Vector3 RadarPivot;
        public float Length;
        public float Beam;
        public float Draft;
        public float Height;                   // keel to top of the superstructure
        public Vector3 WakePoint;              // stern, at the waterline
    }

    /// <summary>
    /// Realistic, procedurally built vessels (no imported models). Each type follows real-world layouts:
    /// container ships with the bridge aft and stacked containers in bays; tankers with deck pipelines,
    /// a catwalk and a manifold; ferries with stacked passenger decks and lifeboats; trawlers with a forward
    /// wheelhouse and stern gantry; sailing yachts with a fin keel, mast, boom and sails. Navigation lights follow
    /// the rules at sea: red to port, green to starboard, white on the mast. A seed varies colours and loads.
    /// </summary>
    public static class ShipBlueprints
    {
        static readonly ShipPaint[] Containers =
            { ShipPaint.Container0, ShipPaint.Container1, ShipPaint.Container2, ShipPaint.Container3, ShipPaint.Container4, ShipPaint.Container5 };

        public static ShipModelData Build(ShipType type, int seed)
        {
            var rng = new Random(seed);
            return type switch
            {
                ShipType.ContainerShip => ContainerShip(rng),
                ShipType.OilTanker => Tanker(rng),
                ShipType.FishingTrawler => Trawler(rng),
                ShipType.PassengerFerry => Ferry(rng),
                _ => Yacht(rng),
            };
        }

        // ------------------------------------------------------------------ container ship

        static ShipModelData ContainerShip(Random rng)
        {
            ShipPaint[] hulls = { ShipPaint.HullNavy, ShipPaint.HullRed, ShipPaint.HullGreen, ShipPaint.HullBlack };
            var h = new HullSpec
            {
                Length = 5.2f, Beam = 0.86f, Draft = 0.2f, Freeboard = 0.24f, BowStart = 0.66f, BowPower = 2.2f,
                Transom = 0.82f, BilgeSharpness = 5f, Sheer = 0.05f, BowRake = 0.22f, Flare = 0.14f,
                Topside = hulls[rng.Next(hulls.Length)], Deck = ShipPaint.DeckGreen,
            };
            var d = Begin(h);
            MeshData m = d.Body;
            m.Ellipsoid(new Vector3(0f, -0.11f, h.Length * 0.5f - 0.02f), new Vector3(0.1f, 0.075f, 0.24f), ShipPaint.Antifouling); // bulbous bow

            float deck = HullGenerator.DeckHeight(h, 0.1f);
            float zHouse = -h.Length * 0.5f + 0.62f;
            Accommodation(m, h, zHouse, deck, width: 0.7f, height: 0.62f, depth: 0.44f, decks: 4,
                          funnel: rng.Next(2) == 0 ? ShipPaint.FunnelRed : ShipPaint.FunnelBlue, d);

            // Container bays: 40-ft boxes in rows across the deck, stacked 1–4 high (higher midships).
            const float boxLen = 0.32f, boxW = 0.15f, boxH = 0.082f, gap = 0.012f;
            float zStart = zHouse + 0.3f, zEnd = h.Length * 0.5f - 0.75f;
            for (float z = zStart; z + boxLen < zEnd; z += boxLen + 0.05f)
            {
                float s = (z + boxLen * 0.5f + h.Length * 0.5f) / h.Length;
                float deckZ = HullGenerator.DeckHeight(h, s);
                float halfW = HullGenerator.HalfWidthAt(h, s, deckZ) * 0.92f;
                int cols = Math.Max(1, (int)((halfW * 2f) / (boxW + gap)));
                float midFactor = 1f - Math.Abs(s - 0.45f) * 1.6f;
                m.Box(new Vector3(0f, deckZ + 0.012f, z + boxLen * 0.5f), new Vector3(cols * (boxW + gap), 0.024f, boxLen + 0.02f), ShipPaint.DeckGrey); // hatch cover
                for (int c = 0; c < cols; c++)
                {
                    float x = (c - (cols - 1) * 0.5f) * (boxW + gap);
                    int tiers = 1 + rng.Next(Math.Max(1, (int)(1 + 3 * midFactor)));
                    for (int t = 0; t < tiers; t++)
                        m.Box(new Vector3(x, deckZ + 0.024f + boxH * 0.5f + t * (boxH + 0.004f), z + boxLen * 0.5f),
                              new Vector3(boxW, boxH, boxLen), Containers[rng.Next(Containers.Length)]);
                }
            }

            ForeMast(m, h, 0.3f);
            return Finish(d, h, 0.62f + deck + 0.35f);
        }

        // ------------------------------------------------------------------ oil tanker

        static ShipModelData Tanker(Random rng)
        {
            var h = new HullSpec
            {
                Length = 5.6f, Beam = 0.95f, Draft = 0.24f, Freeboard = 0.18f, BowStart = 0.7f, BowPower = 2.4f,
                Transom = 0.86f, BilgeSharpness = 5f, Sheer = 0.05f, BowRake = 0.2f, Flare = 0.1f,
                Topside = rng.Next(2) == 0 ? ShipPaint.HullRed : ShipPaint.HullBlack, Deck = ShipPaint.DeckGreen,
            };
            var d = Begin(h);
            MeshData m = d.Body;
            m.Ellipsoid(new Vector3(0f, -0.14f, h.Length * 0.5f - 0.02f), new Vector3(0.12f, 0.09f, 0.28f), ShipPaint.Antifouling);

            float deck = HullGenerator.DeckHeight(h, 0.5f);
            float zHouse = -h.Length * 0.5f + 0.6f;
            Accommodation(m, h, zHouse, HullGenerator.DeckHeight(h, 0.1f), width: 0.82f, height: 0.56f, depth: 0.48f, decks: 4,
                          funnel: ShipPaint.FunnelBlack, d, funnelBand: ShipPaint.FunnelRed);

            // Deck pipelines, catwalk on posts, tank hatches and the midships manifold with hose cranes.
            float z0 = zHouse + 0.4f, z1 = h.Length * 0.5f - 0.6f;
            foreach (float x in new[] { -0.13f, -0.06f, 0.06f, 0.13f })
                m.Cylinder(new Vector3(x, deck + 0.035f, z0), new Vector3(x, deck + 0.035f, z1), 0.012f, 6, ShipPaint.Metal, caps: false);
            m.Box(new Vector3(0f, deck + 0.13f, (z0 + z1) * 0.5f), new Vector3(0.07f, 0.012f, z1 - z0), ShipPaint.Metal);
            for (float z = z0; z < z1; z += 0.5f)
                m.Box(new Vector3(0f, deck + 0.065f, z), new Vector3(0.015f, 0.13f, 0.015f), ShipPaint.Metal);
            for (float z = z0 + 0.25f; z < z1 - 0.1f; z += 0.55f)
            {
                m.Cylinder(new Vector3(-0.3f, deck, z), new Vector3(-0.3f, deck + 0.03f, z), 0.035f, 8, ShipPaint.FunnelYellow);
                m.Cylinder(new Vector3(0.3f, deck, z), new Vector3(0.3f, deck + 0.03f, z), 0.035f, 8, ShipPaint.FunnelYellow);
            }
            float zm = 0.15f;
            m.Box(new Vector3(0f, deck + 0.05f, zm), new Vector3(0.7f, 0.06f, 0.1f), ShipPaint.Metal);
            foreach (float side in new[] { -1f, 1f })
            {
                m.Cylinder(new Vector3(side * 0.32f, deck, zm + 0.12f), new Vector3(side * 0.32f, deck + 0.3f, zm + 0.12f), 0.018f, 6, ShipPaint.FunnelYellow);
                m.Cylinder(new Vector3(side * 0.32f, deck + 0.28f, zm + 0.12f), new Vector3(side * 0.08f, deck + 0.36f, zm + 0.12f), 0.01f, 5, ShipPaint.FunnelYellow);
            }
            ForeMast(m, h, 0.28f);
            return Finish(d, h, 0.56f + deck + 0.35f);
        }

        // ------------------------------------------------------------------ passenger ferry

        static ShipModelData Ferry(Random rng)
        {
            var h = new HullSpec
            {
                Length = 4.4f, Beam = 0.85f, Draft = 0.17f, Freeboard = 0.3f, BowStart = 0.6f, BowPower = 1.9f,
                Transom = 0.88f, BilgeSharpness = 4f, Sheer = 0.04f, BowRake = 0.3f, Flare = 0.16f,
                Topside = ShipPaint.HullWhite, Boot = ShipPaint.BootTopBlue, Deck = ShipPaint.DeckGrey,
            };
            var d = Begin(h);
            MeshData m = d.Body;
            float deck = HullGenerator.DeckHeight(h, 0.45f);
            ShipPaint accent = rng.Next(2) == 0 ? ShipPaint.FunnelBlue : ShipPaint.FunnelRed;

            // Hull accent stripe just below the deck edge.
            m.Box(new Vector3(0f, deck - 0.06f, -0.1f), new Vector3(h.Beam + 0.012f, 0.035f, h.Length * 0.66f), accent);

            // Three passenger decks, each with a continuous band of windows, stepping back towards the top.
            m.BoxWithWindows(new Vector3(0f, deck + 0.12f, -0.2f), new Vector3(0.8f, 0.24f, 3.0f), ShipPaint.Superstructure, new[] { 0.13f }, 0.075f);
            m.BoxWithWindows(new Vector3(0f, deck + 0.34f, -0.35f), new Vector3(0.76f, 0.2f, 2.5f), ShipPaint.Superstructure, new[] { 0.11f }, 0.065f);
            m.BoxWithWindows(new Vector3(0f, deck + 0.52f, -0.25f), new Vector3(0.66f, 0.16f, 1.5f), ShipPaint.Superstructure, new[] { 0.09f }, 0.055f);
            // Bridge with wings, forward.
            m.BoxWithWindows(new Vector3(0f, deck + 0.66f, 0.42f), new Vector3(0.9f, 0.12f, 0.34f), ShipPaint.Superstructure, new[] { 0.07f }, 0.05f);
            // Twin funnels aft.
            foreach (float x in new[] { -0.17f, 0.17f })
            {
                m.Box(new Vector3(x, deck + 0.72f, -0.95f), new Vector3(0.11f, 0.24f, 0.22f), accent);
                m.Box(new Vector3(x, deck + 0.86f, -0.95f), new Vector3(0.115f, 0.04f, 0.225f), ShipPaint.FunnelBlack);
            }
            // Lifeboats along both sides.
            foreach (float side in new[] { -1f, 1f })
                foreach (float z in new[] { -1.05f, -0.4f, 0.25f })
                    m.Ellipsoid(new Vector3(side * 0.43f, deck + 0.35f, z), new Vector3(0.045f, 0.042f, 0.15f), ShipPaint.Lifeboat, 5, 8);

            NavLights(m, 0.46f, deck + 0.7f, 0.42f);
            Mast(m, new Vector3(0f, deck + 0.72f, 0.38f), 0.32f, d);
            return Finish(d, h, deck + 1.1f);
        }

        // ------------------------------------------------------------------ fishing trawler

        static ShipModelData Trawler(Random rng)
        {
            ShipPaint[] hulls = { ShipPaint.HullBlue, ShipPaint.HullRed, ShipPaint.HullGreen, ShipPaint.HullNavy };
            var h = new HullSpec
            {
                Length = 2.4f, Beam = 0.65f, Draft = 0.18f, Freeboard = 0.22f, BowStart = 0.5f, BowPower = 1.7f,
                Transom = 0.75f, BilgeSharpness = 3.2f, Sheer = 0.12f, BowRake = 0.14f, Flare = 0.18f,
                Topside = hulls[rng.Next(hulls.Length)], Deck = ShipPaint.DeckGrey, Stations = 30,
            };
            var d = Begin(h);
            MeshData m = d.Body;
            float deck = HullGenerator.DeckHeight(h, 0.55f);

            // Wheelhouse forward of midships, with windows all round and a roof overhang.
            Vector3 wh = new Vector3(0f, deck + 0.13f, 0.32f);
            m.BoxWithWindows(wh, new Vector3(0.42f, 0.26f, 0.4f), ShipPaint.Superstructure, new[] { 0.17f }, 0.07f);
            m.Box(wh + new Vector3(0f, 0.145f, 0.01f), new Vector3(0.46f, 0.025f, 0.45f), ShipPaint.Superstructure);
            Mast(m, wh + new Vector3(0f, 0.16f, -0.05f), 0.42f, d);
            NavLights(m, 0.22f, deck + 0.22f, 0.5f);

            // Stern gantry (A-frame), net drum, outrigger booms, fish boxes.
            float zs = -h.Length * 0.5f + 0.12f;
            foreach (float side in new[] { -1f, 1f })
                m.Cylinder(new Vector3(side * 0.25f, deck, zs + 0.05f), new Vector3(side * 0.2f, deck + 0.55f, zs - 0.05f), 0.016f, 6, ShipPaint.FunnelYellow);
            m.Cylinder(new Vector3(-0.2f, deck + 0.55f, zs - 0.05f), new Vector3(0.2f, deck + 0.55f, zs - 0.05f), 0.016f, 6, ShipPaint.FunnelYellow);
            m.Cylinder(new Vector3(-0.2f, deck + 0.09f, zs + 0.45f), new Vector3(0.2f, deck + 0.09f, zs + 0.45f), 0.085f, 12, ShipPaint.HullGreen);
            foreach (float side in new[] { -1f, 1f })
                m.Cylinder(new Vector3(side * 0.18f, deck + 0.3f, 0.05f), new Vector3(side * 0.72f, deck + 0.62f, 0.05f), 0.01f, 5, ShipPaint.Metal);
            for (int i = 0; i < 4; i++)
                m.Box(new Vector3(-0.12f + (i % 2) * 0.24f, deck + 0.03f + (i / 2) * 0.05f, -0.2f), new Vector3(0.12f, 0.05f, 0.09f), ShipPaint.FunnelBlue);
            return Finish(d, h, deck + 0.75f);
        }

        // ------------------------------------------------------------------ sailing yacht

        static ShipModelData Yacht(Random rng)
        {
            var h = new HullSpec
            {
                Length = 2.8f, Beam = 0.62f, Draft = 0.1f, Freeboard = 0.14f, BowStart = 0.42f, BowPower = 1.6f,
                SternRun = 0.08f, Transom = 0.62f, BilgeSharpness = 2.2f, Sheer = 0.03f, BowRake = 0.22f, Flare = 0.08f,
                Topside = rng.Next(3) == 0 ? ShipPaint.HullNavy : ShipPaint.HullWhite, Boot = ShipPaint.BootTopBlue,
                Deck = ShipPaint.DeckTeak, Stations = 32, BootLow = 0.015f, BootHigh = 0.03f,
            };
            var d = Begin(h);
            MeshData m = d.Body;
            float deck = HullGenerator.DeckHeight(h, 0.5f);

            m.Box(new Vector3(0f, -0.26f, -0.05f), new Vector3(0.04f, 0.32f, 0.36f), ShipPaint.HullBlack);    // fin keel
            m.Ellipsoid(new Vector3(0f, -0.42f, -0.08f), new Vector3(0.05f, 0.035f, 0.2f), ShipPaint.HullBlack, 4, 8); // keel bulb
            m.Box(new Vector3(0f, -0.13f, -1.15f), new Vector3(0.025f, 0.2f, 0.12f), ShipPaint.HullBlack);    // rudder
            m.BoxWithWindows(new Vector3(0f, deck + 0.05f, 0.05f), new Vector3(0.34f, 0.1f, 0.9f), ShipPaint.Superstructure, new[] { 0.055f }, 0.03f);
            m.Box(new Vector3(0f, deck - 0.01f, -0.78f), new Vector3(0.36f, 0.03f, 0.5f), ShipPaint.DeckTeak);  // cockpit sole

            // Mast, boom and sails (a mainsail and a jib), visible from both sides.
            Vector3 mastFoot = new Vector3(0f, deck, 0.36f);
            m.Cylinder(mastFoot, mastFoot + new Vector3(0f, 1.9f, 0f), 0.013f, 6, ShipPaint.Metal);
            m.Cylinder(mastFoot + new Vector3(0f, 0.26f, -0.02f), new Vector3(0f, deck + 0.28f, -0.75f), 0.01f, 5, ShipPaint.Metal);
            m.DoubleSidedTri(mastFoot + new Vector3(0f, 0.3f, -0.03f), mastFoot + new Vector3(0f, 1.85f, -0.02f), new Vector3(0f, deck + 0.3f, -0.72f), ShipPaint.Sail);
            Vector3 bowTip = new Vector3(0f, HullGenerator.DeckHeight(h, 1f), h.Length * 0.5f + h.BowRake * 0.9f);
            m.DoubleSidedTri(bowTip + new Vector3(0f, 0.04f, -0.04f), mastFoot + new Vector3(0f, 1.6f, 0.01f), mastFoot + new Vector3(0f, 0.12f, 0.1f), ShipPaint.Sail);
            NavLights(m, 0.29f, deck + 0.04f, 1.05f);
            m.Ellipsoid(mastFoot + new Vector3(0f, 1.92f, 0f), new Vector3(0.018f, 0.018f, 0.018f), ShipPaint.NavWhite, 3, 6);
            return Finish(d, h, deck + 2f);
        }

        // ------------------------------------------------------------------ extras for upgrades

        /// <summary>Coast guard cutter for the Coast Guard upgrade (moored in the harbor).</summary>
        public static ShipModelData CoastGuardCutter()
        {
            var h = new HullSpec
            {
                Length = 3.2f, Beam = 0.7f, Draft = 0.16f, Freeboard = 0.26f, BowStart = 0.5f, BowPower = 1.7f,
                Transom = 0.8f, BilgeSharpness = 3f, Sheer = 0.08f, BowRake = 0.3f, Flare = 0.2f,
                Topside = ShipPaint.HullWhite, Boot = ShipPaint.BootTop, Deck = ShipPaint.DeckGrey,
            };
            var d = Begin(h);
            MeshData m = d.Body;
            float deck = HullGenerator.DeckHeight(h, 0.5f);
            // The diagonal "racing stripe" seen on many coast guards, as two slanted bands near the bow.
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (HullGenerator.HalfWidthAt(h, 0.72f, deck * 0.6f) + 0.004f);
                m.Box(new Vector3(x, deck * 0.55f, 0.55f), new Vector3(0.006f, 0.16f, 0.09f), ShipPaint.CoastGuardRed, 0f);
                m.Box(new Vector3(x, deck * 0.55f, 0.43f), new Vector3(0.006f, 0.16f, 0.04f), ShipPaint.FunnelBlue, 0f);
            }
            m.BoxWithWindows(new Vector3(0f, deck + 0.14f, 0.05f), new Vector3(0.5f, 0.28f, 0.9f), ShipPaint.Superstructure, new[] { 0.2f }, 0.07f);
            m.Box(new Vector3(0f, deck + 0.32f, 0.2f), new Vector3(0.56f, 0.06f, 0.36f), ShipPaint.Superstructure);
            m.Cylinder(new Vector3(0f, deck, 1.1f), new Vector3(0f, deck + 0.08f, 1.1f), 0.05f, 8, ShipPaint.Metal);   // bow gun mount
            m.Cylinder(new Vector3(0f, deck + 0.08f, 1.1f), new Vector3(0f, deck + 0.1f, 1.35f), 0.012f, 5, ShipPaint.Metal);
            Mast(m, new Vector3(0f, deck + 0.35f, 0.15f), 0.45f, d);
            NavLights(m, 0.29f, deck + 0.33f, 0.2f);
            return Finish(d, h, deck + 0.9f);
        }

        /// <summary>Ship-to-shore container crane (portal frame, boom over the water, machinery house, cab).</summary>
        public static MeshData HarborCrane()
        {
            var m = new MeshData();
            float legH = 1.9f, span = 0.9f, depth = 0.7f;
            foreach (float x in new[] { -span * 0.5f, span * 0.5f })
            foreach (float z in new[] { -depth * 0.5f, depth * 0.5f })
                m.Box(new Vector3(x, legH * 0.5f, z), new Vector3(0.09f, legH, 0.09f), ShipPaint.CraneRed);
            foreach (float z in new[] { -depth * 0.5f, depth * 0.5f })
            {
                m.Box(new Vector3(0f, legH * 0.55f, z), new Vector3(span, 0.06f, 0.06f), ShipPaint.CraneRed);
                m.Box(new Vector3(0f, 0.15f, z), new Vector3(span + 0.1f, 0.08f, 0.12f), ShipPaint.Metal);
            }
            m.Box(new Vector3(0f, legH + 0.06f, 0f), new Vector3(span + 0.1f, 0.12f, depth + 0.12f), ShipPaint.CraneRed);
            m.Box(new Vector3(0f, legH + 0.07f, -1.3f), new Vector3(0.18f, 0.1f, 3.3f), ShipPaint.Superstructure);       // boom (towards −Z = over the water)
            m.Box(new Vector3(0f, legH + 0.3f, 0.35f), new Vector3(0.6f, 0.3f, 0.5f), ShipPaint.Superstructure);          // machinery house
            m.Cylinder(new Vector3(0f, legH + 0.12f, 0.2f), new Vector3(0f, legH + 0.75f, 0.2f), 0.025f, 6, ShipPaint.CraneRed);
            m.Cylinder(new Vector3(0f, legH + 0.75f, 0.2f), new Vector3(0f, legH + 0.14f, -2.6f), 0.008f, 4, ShipPaint.Metal); // stay cable
            m.BoxWithWindows(new Vector3(0f, legH - 0.12f, -0.7f), new Vector3(0.18f, 0.14f, 0.16f), ShipPaint.Superstructure, new[] { 0.09f }, 0.05f); // cab
            m.Box(new Vector3(0f, legH - 0.45f, -1.6f), new Vector3(0.22f, 0.04f, 0.3f), ShipPaint.FunnelYellow);       // spreader
            m.Cylinder(new Vector3(0f, legH, -1.6f), new Vector3(0f, legH - 0.43f, -1.6f), 0.005f, 4, ShipPaint.Metal);
            return m;
        }

        /// <summary>Harbor-master's lounge: level 1 = office with a porch, level 2 adds a glazed upper floor and a flag.</summary>
        public static MeshData Lounge(int level)
        {
            var m = new MeshData();
            if (level == 1)
            {
                m.BoxWithWindows(new Vector3(0f, 0.3f, 0f), new Vector3(1.6f, 0.6f, 0.8f), ShipPaint.Superstructure, new[] { 0.3f }, 0.16f);
                m.Box(new Vector3(0f, 0.63f, 0f), new Vector3(1.75f, 0.06f, 0.95f), ShipPaint.RoofGrey);
                m.Box(new Vector3(0f, 0.02f, 0.62f), new Vector3(1.6f, 0.04f, 0.45f), ShipPaint.DeckTeak);            // porch
                foreach (float x in new[] { -0.75f, 0.75f })
                    m.Box(new Vector3(x, 0.32f, 0.8f), new Vector3(0.04f, 0.6f, 0.04f), ShipPaint.DeckTeak);
                m.Box(new Vector3(0f, 0.63f, 0.62f), new Vector3(1.7f, 0.04f, 0.5f), ShipPaint.RoofGrey);
            }
            else
            {
                m.BoxWithWindows(new Vector3(0f, 0.9f, -0.05f), new Vector3(1.3f, 0.5f, 0.65f), ShipPaint.Glass, new float[0], 0f);
                m.Box(new Vector3(0f, 1.18f, -0.05f), new Vector3(1.4f, 0.06f, 0.75f), ShipPaint.RoofGrey);
                m.Cylinder(new Vector3(0.8f, 0.66f, 0.3f), new Vector3(0.8f, 2.0f, 0.3f), 0.015f, 6, ShipPaint.Metal);   // flag pole
                m.DoubleSidedTri(new Vector3(0.8f, 1.98f, 0.3f), new Vector3(0.8f, 1.72f, 0.3f), new Vector3(1.25f, 1.85f, 0.3f), ShipPaint.CoastGuardRed);
            }
            return m;
        }

        // ------------------------------------------------------------------ shared parts

        static ShipModelData Begin(HullSpec h)
        {
            var d = new ShipModelData { Length = h.Length + h.BowRake, Beam = h.Beam * (1f + h.Flare), Draft = h.Draft };
            HullGenerator.Build(d.Body, h);
            return d;
        }

        static ShipModelData Finish(ShipModelData d, HullSpec h, float height)
        {
            d.Height = height + h.Draft;
            d.WakePoint = new Vector3(0f, 0f, -h.Length * 0.5f);
            return d;
        }

        /// <summary>Aft accommodation block (house) with window rows, bridge with wings, funnel, mast and radar.</summary>
        static void Accommodation(MeshData m, HullSpec h, float z, float deck, float width, float height, float depth, int decks,
                                  ShipPaint funnel, ShipModelData d, ShipPaint funnelBand = ShipPaint.FunnelBlack)
        {
            var rows = new float[decks];
            for (int i = 0; i < decks; i++) rows[i] = height * (i + 0.6f) / (decks + 0.4f);
            m.BoxWithWindows(new Vector3(0f, deck + height * 0.5f, z), new Vector3(width, height, depth), ShipPaint.Superstructure, rows, height * 0.07f);
            // Bridge deck: wider than the house (bridge wings), with a wrap-around window band.
            float bridgeY = deck + height + 0.05f;
            m.BoxWithWindows(new Vector3(0f, bridgeY, z + 0.04f), new Vector3(h.Beam * 1.08f, 0.1f, depth * 0.6f), ShipPaint.Superstructure, new[] { 0.055f }, 0.05f);
            // Funnel behind the house, with a coloured top band.
            m.Box(new Vector3(0f, deck + height + 0.12f, z - depth * 0.42f), new Vector3(0.16f, 0.34f, 0.2f), funnel);
            m.Box(new Vector3(0f, deck + height + 0.27f, z - depth * 0.42f), new Vector3(0.165f, 0.05f, 0.205f), funnelBand);
            // Lifeboats on both sides of the house.
            foreach (float side in new[] { -1f, 1f })
                m.Ellipsoid(new Vector3(side * (width * 0.5f + 0.05f), deck + height * 0.55f, z - depth * 0.2f), new Vector3(0.045f, 0.04f, 0.14f), ShipPaint.Lifeboat, 5, 8);
            NavLights(m, h.Beam * 0.54f, bridgeY + 0.03f, z + 0.04f);
            Mast(m, new Vector3(0f, bridgeY + 0.05f, z), 0.3f, d);
        }

        /// <summary>Mast with a white masthead light; the radar antenna sits at its top as a separate spinning mesh.</summary>
        static void Mast(MeshData m, Vector3 foot, float height, ShipModelData d)
        {
            m.Cylinder(foot, foot + new Vector3(0f, height, 0f), 0.012f, 6, ShipPaint.Metal);
            m.Box(foot + new Vector3(0f, height * 0.6f, 0f), new Vector3(0.14f, 0.012f, 0.012f), ShipPaint.Metal);    // yard
            m.Ellipsoid(foot + new Vector3(0f, height + 0.02f, 0.02f), new Vector3(0.016f, 0.016f, 0.016f), ShipPaint.NavWhite, 3, 6);
            d.Radar = new MeshData();
            d.Radar.Box(new Vector3(0f, 0.01f, 0f), new Vector3(0.18f, 0.014f, 0.028f), ShipPaint.Metal);
            d.Radar.Box(new Vector3(0f, -0.01f, 0f), new Vector3(0.02f, 0.03f, 0.02f), ShipPaint.Metal);
            d.RadarPivot = foot + new Vector3(0f, height * 0.75f, 0f);
        }

        /// <summary>Sidelights: RED on the port (left, −X) side, GREEN on starboard (right, +X), as at real sea.</summary>
        static void NavLights(MeshData m, float halfWidth, float y, float z)
        {
            m.Ellipsoid(new Vector3(-halfWidth, y, z), new Vector3(0.018f, 0.018f, 0.018f), ShipPaint.NavRed, 3, 6);
            m.Ellipsoid(new Vector3(halfWidth, y, z), new Vector3(0.018f, 0.018f, 0.018f), ShipPaint.NavGreen, 3, 6);
        }

        static void ForeMast(MeshData m, HullSpec h, float height)
        {
            float z = h.Length * 0.5f - 0.35f;
            float deck = HullGenerator.DeckHeight(h, (z + h.Length * 0.5f) / h.Length);
            m.Cylinder(new Vector3(0f, deck, z), new Vector3(0f, deck + height, z), 0.012f, 6, ShipPaint.Metal);
            m.Ellipsoid(new Vector3(0f, deck + height + 0.02f, z), new Vector3(0.016f, 0.016f, 0.016f), ShipPaint.NavWhite, 3, 6);
        }
    }
}
