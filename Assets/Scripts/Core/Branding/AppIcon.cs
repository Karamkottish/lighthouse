using System;

namespace Lighthouse.Core
{
    /// <summary>Which version of the icon to paint (each store wants a different one).</summary>
    public enum IconStyle
    {
        /// <summary>Rounded square with transparent corners: web page, Windows .exe.</summary>
        Rounded,
        /// <summary>Full square, fully opaque: iOS (Apple REJECTS icons with transparency; iOS rounds them itself), Play Store 512 px.</summary>
        Square,
        /// <summary>Android adaptive icon, back layer: sky + sea only, full bleed (the launcher cuts its own shape).</summary>
        AdaptiveBackground,
        /// <summary>Android adaptive icon, front layer: lighthouse + beam on transparency, shrunk into the 66% safe zone.</summary>
        AdaptiveForeground,
    }

    /// <summary>
    /// The game's icon and store art (M10/M11, docs/10 and docs/11), painted in code like everything else: night sky,
    /// a warm beam, the striped lighthouse on its rock with a glowing lamp.
    ///
    /// Technique: signed distance functions (SDFs), like the captain portraits in Level 1. For each pixel we ask "how far am
    /// I from this shape's edge?" (negative = inside) and turn that into a soft 1-pixel edge: coverage = clamp(0.5 − d/pixel, 0, 1).
    /// Shapes are layered back to front with "over" blending.
    /// </summary>
    public static class AppIcon
    {
        /// <summary>Android adaptive icons: only the middle 66 of 108 dp is guaranteed visible (formula 3, docs/11).</summary>
        public const float AdaptiveSafeZone = 66f / 108f;

        /// <summary>RGBA, 4 floats per pixel, row 0 = BOTTOM (Unity's Texture2D order).</summary>
        public static float[] Paint(int size, IconStyle style = IconStyle.Rounded)
        {
            var px = new float[size * size * 4];
            float pixel = 1f / size;
            // The foreground layer is drawn smaller so it fits the adaptive safe zone (with a little margin).
            float scale = style == IconStyle.AdaptiveForeground ? AdaptiveSafeZone * 0.95f : 1f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                    float r = 0f, g = 0f, b = 0f, a = 0f;

                    float clip = style == IconStyle.Rounded ? Cover(RoundedBox(u - 0.5f, v - 0.5f, 0.5f, 0.5f, 0.2f), pixel) : 1f;
                    if (style != IconStyle.AdaptiveForeground)
                    {
                        Sky(ref r, ref g, ref b, ref a, v, clip);
                        Sea(ref r, ref g, ref b, ref a, v, 0.20f, pixel, clip);
                    }
                    if (style != IconStyle.AdaptiveBackground)
                    {
                        // Content coordinates: scaled about the centre for the adaptive foreground.
                        float cu = 0.5f + (u - 0.5f) / scale, cv = 0.5f + (v - 0.5f) / scale;
                        Lighthouse(ref r, ref g, ref b, ref a, cu, cv, pixel / scale, clip, 0.62f);
                    }

                    int i = (y * size + x) * 4;
                    px[i] = r; px[i + 1] = g; px[i + 2] = b;
                    px[i + 3] = style == IconStyle.Square || style == IconStyle.AdaptiveBackground ? 1f : a;
                }
            }
            return px;
        }

        /// <summary>
        /// Google Play's feature graphic (1024 × 500): the same night scene, wide. The lighthouse stands left of centre,
        /// its beam sweeps across the bay to the right, and a few stars come out. No text (Play adds the app name itself).
        /// </summary>
        public static float[] PaintFeatureGraphic(int width = 1024, int height = 500)
        {
            var px = new float[width * height * 4];
            float aspect = width / (float)height;
            float pixel = 1f / height;
            var stars = new Synth.Noise(7);
            var starList = new float[60 * 3];
            for (int s = 0; s < 60; s++)
            {
                starList[s * 3] = stars.Next01() * aspect;
                starList[s * 3 + 1] = 0.45f + stars.Next01() * 0.55f;
                starList[s * 3 + 2] = 0.3f + stars.Next01() * 0.7f;
            }
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / height, v = (y + 0.5f) / height;   // u in 0..aspect, v in 0..1
                    float r = 0f, g = 0f, b = 0f, a = 0f;
                    Sky(ref r, ref g, ref b, ref a, v, 1f);
                    for (int s = 0; s < 60; s++)
                    {
                        float dx = u - starList[s * 3], dy = v - starList[s * 3 + 1];
                        float d2 = (dx * dx + dy * dy) / (pixel * pixel);
                        Over(ref r, ref g, ref b, ref a, 0.9f, 0.93f, 1f, (float)Math.Exp(-d2 / 1.5f) * starList[s * 3 + 2] * 0.8f);
                    }
                    Sea(ref r, ref g, ref b, ref a, v, 0.24f, pixel, 1f);
                    // The lighthouse at x ≈ 0.28·aspect, drawn at icon scale 0.9 (content coordinates).
                    float cu = 0.40f + (u - 0.28f * aspect) / 0.9f, cv = 0.5f + (v - 0.5f) / 0.9f + 0.03f;
                    Lighthouse(ref r, ref g, ref b, ref a, cu, cv, pixel / 0.9f, 1f, 1.6f);
                    int i = (y * width + x) * 4;
                    px[i] = r; px[i + 1] = g; px[i + 2] = b; px[i + 3] = 1f;
                }
            }
            return px;
        }

        // ------------------------------------------------------------------ the scene

        /// <summary>Vertical gradient sky.fog (#0B1526) → deep night (#1C2F52) at the top.</summary>
        static void Sky(ref float r, ref float g, ref float b, ref float a, float v, float clip) =>
            Over(ref r, ref g, ref b, ref a, Mix(0.043f, 0.110f, v), Mix(0.082f, 0.184f, v), Mix(0.149f, 0.322f, v), clip);

        /// <summary>The sea below `horizonV`, with a faint lit horizon line.</summary>
        static void Sea(ref float r, ref float g, ref float b, ref float a, float v, float horizonV, float pixel, float clip)
        {
            Over(ref r, ref g, ref b, ref a, 0.039f, 0.118f, 0.172f, Cover(v - horizonV, pixel) * clip);                  // sea.deep #0A1E2C
            Over(ref r, ref g, ref b, ref a, 0.81f, 0.91f, 0.94f, (float)Math.Exp(-Math.Abs(v - horizonV) / 0.006f) * 0.35f * clip);  // sea.foam
        }

        /// <summary>Beam, rock, tower, gallery, lamp and roof, in content coordinates (lamp at 0.40, 0.70). beamLength: in content units.</summary>
        static void Lighthouse(ref float r, ref float g, ref float b, ref float a, float u, float v, float pixel, float clip, float beamLength)
        {
            // Beam: a soft wedge to the right, fading with distance.
            float lx = u - 0.40f, ly = v - 0.70f;
            float dist = (float)Math.Sqrt(lx * lx + ly * ly);
            float angle = (float)Math.Atan2(ly, lx);
            float wedge = SmoothStep(0.30f, 0.12f, Math.Abs(angle + 0.12f)) * (lx > 0f ? 1f : 0f);
            Over(ref r, ref g, ref b, ref a, 1f, 0.89f, 0.64f, wedge * SmoothStep(beamLength, 0.05f, dist) * 0.75f * clip);   // beam.light

            // Rock: a wide flattened ellipse.
            Over(ref r, ref g, ref b, ref a, 0.18f, 0.204f, 0.251f, Cover(Ellipse(u - 0.40f, v - 0.19f, 0.24f, 0.07f), pixel) * clip);  // harbor.stone

            // Tower: tapered, white with two red stripes.
            float ty = (v - 0.22f) / 0.40f;
            float halfWidth = Mix(0.085f, 0.055f, Math.Clamp(ty, 0f, 1f));
            float tower = Cover(Math.Max(Math.Abs(u - 0.40f) - halfWidth, Math.Abs(v - 0.42f) - 0.20f), pixel) * clip;
            bool stripe = (ty > 0.22f && ty < 0.36f) || (ty > 0.60f && ty < 0.74f);
            if (stripe) Over(ref r, ref g, ref b, ref a, 0.70f, 0.15f, 0.18f, tower);   // tower.red
            else Over(ref r, ref g, ref b, ref a, 0.91f, 0.89f, 0.85f, tower);          // tower.white

            // Gallery, lamp (with a halo), roof.
            Over(ref r, ref g, ref b, ref a, 0.37f, 0.10f, 0.12f, Cover(RoundedBox(u - 0.40f, v - 0.635f, 0.085f, 0.012f, 0.005f), pixel) * clip);
            float lampD = RoundedBox(u - 0.40f, v - 0.70f, 0.045f, 0.05f, 0.01f);
            Over(ref r, ref g, ref b, ref a, 1f, 0.78f, 0.38f, (float)Math.Exp(-Math.Max(0f, lampD) / 0.035f) * 0.55f * clip);  // lamp.glow
            Over(ref r, ref g, ref b, ref a, 1f, 0.85f, 0.55f, Cover(lampD, pixel) * clip);
            float roofY = (v - 0.75f) / 0.07f;
            Over(ref r, ref g, ref b, ref a, 0.37f, 0.10f, 0.12f,
                 Cover(Math.Max(Math.Abs(u - 0.40f) - 0.06f * (1f - roofY), Math.Abs(v - 0.785f) - 0.035f), pixel) * clip);
        }

        // ------------------------------------------------------------------ helpers

        static float RoundedBox(float x, float y, float halfW, float halfH, float radius)
        {
            float qx = Math.Abs(x) - halfW + radius, qy = Math.Abs(y) - halfH + radius;
            float outside = (float)Math.Sqrt(Math.Max(qx, 0f) * Math.Max(qx, 0f) + Math.Max(qy, 0f) * Math.Max(qy, 0f));
            return outside + Math.Min(Math.Max(qx, qy), 0f) - radius;
        }

        static float Ellipse(float x, float y, float rx, float ry)
        {
            float k = (float)Math.Sqrt(x * x / (rx * rx) + y * y / (ry * ry));
            return (k - 1f) * Math.Min(rx, ry);
        }

        /// <summary>Distance → coverage with a 1-pixel soft edge (anti-aliasing).</summary>
        static float Cover(float d, float pixel) => Math.Clamp(0.5f - d / pixel, 0f, 1f);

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
