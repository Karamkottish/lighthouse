using System;
using System.Collections.Generic;
using System.Numerics;

namespace Lighthouse.Core
{
    /// <summary>Shape parameters for a lofted hull. Units are game units; waterline at y = 0.</summary>
    public sealed class HullSpec
    {
        public float Length = 5f;
        public float Beam = 0.8f;
        public float Draft = 0.2f;          // keel depth below the waterline
        public float Freeboard = 0.25f;     // deck height above the waterline (midships)
        public float BowStart = 0.62f;      // fraction of length where the bow starts narrowing
        public float BowPower = 2f;         // 2 = elliptical waterline, lower = finer, sharper bow
        public float SternRun = 0.12f;      // fraction of length over which the stern narrows to the transom
        public float Transom = 0.8f;        // transom width as a fraction of the beam
        public float BilgeSharpness = 4f;   // superellipse exponent: 2 = round (yacht), 5 = boxy (cargo)
        public float Sheer = 0.06f;         // extra deck height at the bow
        public float BowRake = 0.25f;       // how far the stem leans forward at deck level
        public float Flare = 0.12f;         // bow sections widen towards the deck
        public float BootLow = 0.03f;       // boot-top stripe: from −BootLow …
        public float BootHigh = 0.05f;      // … to +BootHigh around the waterline
        public int Stations = 36;
        public ShipPaint Topside = ShipPaint.HullNavy;
        public ShipPaint Boot = ShipPaint.BootTop;
        public ShipPaint Bottom = ShipPaint.Antifouling;
        public ShipPaint Deck = ShipPaint.DeckGrey;
    }

    /// <summary>
    /// Builds a ship hull by lofting cross-sections from stern to bow (docs/04, formulas 1 and 2):
    /// a waterline "half-breadth" curve w(s) along the length, a superellipse section shape across it,
    /// a sheer line, a raked and flared bow, a flat transom stern, a deck, and paint bands
    /// (antifouling below the waterline, a boot-top stripe at it, the topside colour above).
    /// </summary>
    public static class HullGenerator
    {
        /// <summary>Formula 1a: waterline width factor (0…1) at s ∈ [0, 1] from stern to bow.</summary>
        public static float WidthFactor(HullSpec h, float s)
        {
            if (s < h.SternRun) return h.Transom + (1f - h.Transom) * SmoothStep(0f, h.SternRun, s);
            if (s <= h.BowStart) return 1f;
            float u = (s - h.BowStart) / (1f - h.BowStart);
            return (float)Math.Sqrt(Math.Max(0.0, 1.0 - Math.Pow(u, h.BowPower)));
        }

        /// <summary>Formula 1b: section shape, half-width fraction at normalized height t (0 = keel, 1 = bilge top).</summary>
        public static float SectionShape(float t, float n)
        {
            t = Math.Clamp(t, 0f, 1f);
            return (float)Math.Pow(1.0 - Math.Pow(1.0 - t, n), 1.0 / n);
        }

        public static float DeckHeight(HullSpec h, float s)
        {
            float bow = Math.Max(0f, s - 0.6f) / 0.4f;
            float aft = Math.Max(0f, 0.2f - s) / 0.2f;
            return h.Freeboard + h.Sheer * bow * bow + 0.3f * h.Sheer * aft * aft;
        }

        /// <summary>Formula 2: cosine spacing puts more stations at the bow and stern, where the shape changes fastest.</summary>
        public static float Station(int i, int count) => 0.5f - 0.5f * (float)Math.Cos(Math.PI * i / (count - 1));

        /// <summary>Half-width at station s and height y (including bow flare). Used by blueprints to fit deck cargo.</summary>
        public static float HalfWidthAt(HullSpec h, float s, float y)
        {
            float w = WidthFactor(h, s) * h.Beam * 0.5f;
            float t = (y + h.Draft) / Math.Max(h.Draft, 1e-3f);
            float deck = DeckHeight(h, s);
            float hf = Math.Clamp(y / Math.Max(deck, 1e-3f), 0f, 1f);
            return w * SectionShape(t, h.BilgeSharpness) * (1f + h.Flare * hf * hf * SmoothStep(0.6f, 1f, s));
        }

        public static void Build(MeshData m, HullSpec h)
        {
            int n = h.Stations;
            var star = new List<int[]>();
            var port = new List<int[]>();
            var deckY = new float[n];
            var zs = new float[n];

            for (int i = 0; i < n; i++)
            {
                float s = Station(i, n);
                float z0 = -h.Length * 0.5f + s * h.Length;
                float dy = DeckHeight(h, s);
                deckY[i] = dy;
                zs[i] = z0;
                float[] rows = Rows(h, dy);
                var si = new int[rows.Length];
                var pi = new int[rows.Length];
                for (int j = 0; j < rows.Length; j++)
                {
                    float y = rows[j];
                    float x = HalfWidthAt(h, s, y);
                    float hf = Math.Clamp(y / Math.Max(dy, 1e-3f), 0f, 1f);
                    // Raked stem: the bow leans forward in a straight line from the waterline to the deck.
                    float z = z0 + h.BowRake * Math.Max(0f, y) / Math.Max(dy, 1e-3f) * SmoothStep(0.82f, 1f, s);
                    si[j] = m.AddVertex(new Vector3(x, y, z));
                    pi[j] = m.AddVertex(new Vector3(-x, y, z));
                }
                star.Add(si);
                port.Add(pi);
            }

            // Sides: quads between neighbouring stations and rows, painted by height band.
            for (int i = 0; i < n - 1; i++)
            {
                int rows = star[i].Length;
                for (int j = 0; j < rows - 1; j++)
                {
                    float yMid = (m.Vertices[star[i][j]].Y + m.Vertices[star[i][j + 1]].Y) * 0.5f;
                    ShipPaint paint = yMid < -h.BootLow ? h.Bottom : yMid < h.BootHigh ? h.Boot : h.Topside;
                    float outY = (yMid + h.Draft * 0.5f) / (h.Draft + h.Freeboard);
                    m.Quad(star[i][j], star[i][j + 1], star[i + 1][j + 1], star[i + 1][j], paint, new Vector3(1f, outY, 0f));
                    m.Quad(port[i][j], port[i][j + 1], port[i + 1][j + 1], port[i + 1][j], paint, new Vector3(-1f, outY, 0f));
                }
            }

            // Deck: a separate (flat-shaded) strip from port to starboard at the top row.
            for (int i = 0; i < n - 1; i++)
            {
                int top = star[i].Length - 1;
                Vector3 a = m.Vertices[star[i][top]], b = m.Vertices[port[i][top]];
                Vector3 c = m.Vertices[port[i + 1][top]], d = m.Vertices[star[i + 1][top]];
                m.FlatQuad(a, b, c, d, h.Deck, Vector3.UnitY);
            }

            // Transom: close the stern with flat panels in the same paint bands.
            int last = star[0].Length;
            for (int j = 0; j < last - 1; j++)
            {
                Vector3 a = m.Vertices[star[0][j]], b = m.Vertices[star[0][j + 1]];
                Vector3 c = m.Vertices[port[0][j + 1]], d = m.Vertices[port[0][j]];
                float yMid = (a.Y + b.Y) * 0.5f;
                ShipPaint paint = yMid < -h.BootLow ? h.Bottom : yMid < h.BootHigh ? h.Boot : h.Topside;
                m.FlatQuad(a, b, c, d, paint, -Vector3.UnitZ);
            }
        }

        /// <summary>Row heights for one section. The paint-band edges are rows themselves, so stripes are crisp.</summary>
        static float[] Rows(HullSpec h, float deck)
        {
            float t = h.Draft;
            float top = h.BootHigh;
            return new[]
            {
                -t, -0.8f * t, -0.55f * t, -0.3f * t, -h.BootLow, h.BootHigh,
                top + (deck - top) * 0.35f, top + (deck - top) * 0.7f, deck,
            };
        }

        static float SmoothStep(float a, float b, float x)
        {
            float t = Math.Clamp((x - a) / (b - a), 0f, 1f);
            return t * t * (3f - 2f * t);
        }
    }
}
