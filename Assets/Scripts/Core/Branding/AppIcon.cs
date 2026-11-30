using System;

namespace Lighthouse.Core
{
    /// <summary>
    /// The game's icon (M10, docs/10), painted in code like everything else: a night-blue rounded square, a warm beam
    /// fanning out to the right, and the striped lighthouse on its rock with a glowing lamp. Used for the Windows .exe,
    /// the browser tab (favicon) and the web template's thumbnail.
    ///
    /// Technique: signed distance functions (SDFs), the same idea as the captain portraits in Level 1. For each pixel
    /// we ask "how far am I from this shape's edge?" (negative = inside) and turn that distance into a soft 1-pixel edge:
    /// coverage = clamp(0.5 − d / pixel, 0, 1). Shapes are layered back to front with "over" blending.
    /// </summary>
    public static class AppIcon
    {
        /// <summary>RGBA, 4 floats per pixel, row 0 = BOTTOM (Unity's Texture2D order).</summary>
        public static float[] Paint(int size)
        {
            var px = new float[size * size * 4];
            float pixel = 1f / size;   // one pixel in the icon's 0..1 coordinates
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // u, v in 0..1, v going UP; sample the pixel centre.
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                    float r = 0f, g = 0f, b = 0f, a = 0f;

                    // 1. Background: rounded square, vertical gradient sky.fog (#0B1526) → deep night (#1C2F52) at the top.
                    float bg = Cover(RoundedBox(u - 0.5f, v - 0.5f, 0.5f, 0.5f, 0.2f), pixel);
                    Over(ref r, ref g, ref b, ref a, Mix(0.043f, 0.110f, v), Mix(0.082f, 0.184f, v), Mix(0.149f, 0.322f, v), bg);

                    // 2. Beam: a soft wedge from the lamp to the right, fading with distance (lamp at 0.40, 0.70).
                    float lx = u - 0.40f, ly = v - 0.70f;
                    float dist = (float)Math.Sqrt(lx * lx + ly * ly);
                    float angle = (float)Math.Atan2(ly, lx);                         // 0 = pointing right
                    float wedge = SmoothStep(0.30f, 0.12f, Math.Abs(angle + 0.12f)) * (lx > 0f ? 1f : 0f);
                    float beam = wedge * SmoothStep(0.62f, 0.05f, dist) * 0.75f * bg;
                    Over(ref r, ref g, ref b, ref a, 1f, 0.89f, 0.64f, beam);       // beam.light #FFE3A3

                    // 3. Sea (a deep teal band with a faint lit horizon line), then the rock: a wide flattened ellipse.
                    float sea = Cover(v - 0.20f, pixel) * bg;
                    Over(ref r, ref g, ref b, ref a, 0.039f, 0.118f, 0.172f, sea);                 // sea.deep #0A1E2C
                    float horizon = (float)Math.Exp(-Math.Abs(v - 0.20f) / 0.006f) * 0.35f * bg;
                    Over(ref r, ref g, ref b, ref a, 0.81f, 0.91f, 0.94f, horizon);                // sea.foam #CFE8F0
                    float rock = Cover(Ellipse(u - 0.40f, v - 0.19f, 0.24f, 0.07f), pixel) * bg;
                    Over(ref r, ref g, ref b, ref a, 0.18f, 0.204f, 0.251f, rock);                 // harbor.stone #2E3440

                    // 4. Tower: a tapered trapezoid (wider at the base), white with two red stripes.
                    float ty = (v - 0.22f) / 0.40f;                                  // 0 at the base, 1 at the top
                    float halfWidth = Mix(0.085f, 0.055f, Math.Clamp(ty, 0f, 1f));
                    float tower = Cover(Math.Max(Math.Abs(u - 0.40f) - halfWidth, Math.Abs(v - 0.42f) - 0.20f), pixel) * bg;
                    bool stripe = (ty > 0.22f && ty < 0.36f) || (ty > 0.60f && ty < 0.74f);
                    if (stripe) Over(ref r, ref g, ref b, ref a, 0.70f, 0.15f, 0.18f, tower);   // tower.red #B3262E
                    else Over(ref r, ref g, ref b, ref a, 0.91f, 0.89f, 0.85f, tower);          // tower.white #E9E4D8

                    // 5. Gallery and lamp room, then the roof.
                    float gallery = Cover(RoundedBox(u - 0.40f, v - 0.635f, 0.085f, 0.012f, 0.005f), pixel) * bg;
                    Over(ref r, ref g, ref b, ref a, 0.37f, 0.10f, 0.12f, gallery);              // tower.roof #5E1A1F
                    float lampD = RoundedBox(u - 0.40f, v - 0.70f, 0.045f, 0.05f, 0.01f);
                    float glow = (float)Math.Exp(-Math.Max(0f, lampD) / 0.035f) * 0.55f * bg;     // a halo around the lamp
                    Over(ref r, ref g, ref b, ref a, 1f, 0.78f, 0.38f, glow);                      // lamp.glow #FFC861
                    Over(ref r, ref g, ref b, ref a, 1f, 0.85f, 0.55f, Cover(lampD, pixel) * bg);
                    float roofY = (v - 0.75f) / 0.07f;                                  // a little triangle
                    float roof = Cover(Math.Max(Math.Abs(u - 0.40f) - 0.06f * (1f - roofY), Math.Abs(v - 0.785f) - 0.035f), pixel) * bg;
                    Over(ref r, ref g, ref b, ref a, 0.37f, 0.10f, 0.12f, roof);

                    int i = (y * size + x) * 4;
                    px[i] = r; px[i + 1] = g; px[i + 2] = b; px[i + 3] = a;
                }
            }
            return px;
        }

        // ---- signed distances (negative inside) ----
        static float RoundedBox(float x, float y, float halfW, float halfH, float radius)
        {
            float qx = Math.Abs(x) - halfW + radius, qy = Math.Abs(y) - halfH + radius;
            float outside = (float)Math.Sqrt(Math.Max(qx, 0f) * Math.Max(qx, 0f) + Math.Max(qy, 0f) * Math.Max(qy, 0f));
            return outside + Math.Min(Math.Max(qx, qy), 0f) - radius;
        }

        static float Ellipse(float x, float y, float rx, float ry)
        {
            // Approximate distance: scale space so the ellipse is a unit circle, then scale back by the smaller radius.
            float k = (float)Math.Sqrt(x * x / (rx * rx) + y * y / (ry * ry));
            return (k - 1f) * Math.Min(rx, ry);
        }

        /// <summary>Formula 6: distance → coverage with a 1-pixel soft edge (anti-aliasing).</summary>
        static float Cover(float d, float pixel) => Math.Clamp(0.5f - d / pixel, 0f, 1f);

        /// <summary>"Over" compositing: paint colour c with opacity alpha on top of what's there.</summary>
        static void Over(ref float r, ref float g, ref float b, ref float a, float cr, float cg, float cb, float alpha)
        {
            alpha = Math.Clamp(alpha, 0f, 1f);
            r = r * (1f - alpha) + cr * alpha;
            g = g * (1f - alpha) + cg * alpha;
            b = b * (1f - alpha) + cb * alpha;
            a = a + (1f - a) * alpha;
        }

        static float Mix(float from, float to, float t) => from + (to - from) * t;

        static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
            return t * t * (3f - 2f * t);
        }
    }
}
