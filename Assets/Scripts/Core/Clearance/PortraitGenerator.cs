using System;

namespace Lighthouse.Core
{
    /// <summary>The look of one captain, derived from a seed (same seed = same face, every time).</summary>
    public sealed class PortraitSpec
    {
        public int Skin;          // index into skin palette
        public int Hair;          // index into hair palette
        public int HairStyle;     // 0 bald, 1 short, 2 swept, 3 long
        public int Beard;         // 0 none, 1 stubble, 2 mustache, 3 full beard
        public int Headwear;      // 0 none, 1 captain's cap, 2 knit beanie
        public int Coat;
        public int Background;
        public int BeanieColor;
        public bool Glasses;
        public bool Pipe;
        public int Age;

        public static PortraitSpec FromSeed(int seed, int age)
        {
            var r = new Random(seed);
            var s = new PortraitSpec
            {
                Age = age,
                Skin = r.Next(PortraitGenerator.SkinTones.Length),
                HairStyle = r.Next(4),
                Beard = r.Next(4),
                Headwear = r.NextDouble() < 0.6 ? 1 : (r.NextDouble() < 0.5 ? 2 : 0),
                Coat = r.Next(PortraitGenerator.Coats.Length),
                Background = r.Next(PortraitGenerator.Backgrounds.Length),
                BeanieColor = r.Next(PortraitGenerator.Beanies.Length),
                Glasses = r.NextDouble() < 0.22,
                Pipe = r.NextDouble() < 0.12,
            };
            // Older captains go grey (palette entries 4 and 5).
            double greyChance = Math.Clamp((age - 42) / 25.0, 0.0, 0.9);
            s.Hair = r.NextDouble() < greyChance ? 4 + r.Next(2) : r.Next(4);
            if (r.NextDouble() < 0.12) s.Hair = 6; // auburn
            return s;
        }
    }

    /// <summary>
    /// Draws a stylised captain portrait into an RGBA32 byte array, with no image assets.
    /// Every shape is a signed distance function (SDF): for each pixel we compute how far it is from the shape's
    /// edge, and coverage = clamp(0.5 − distance, 0, 1) gives free anti-aliasing (docs, formula 4).
    /// Coordinates are normalized: u = 0..1 left→right, v = 0..1 top→bottom.
    /// </summary>
    public static class PortraitGenerator
    {
        internal static readonly uint[] SkinTones = { 0xF1C9A5, 0xE0AC88, 0xC68A62, 0xA56B45, 0x7D4B2E, 0x5A3520 };
        internal static readonly uint[] HairColors = { 0x1E1A18, 0x4A3424, 0x8B5A2B, 0xC9A15B, 0x9C9C9C, 0xE2E2E2, 0x7A2E1A };
        internal static readonly uint[] Coats = { 0x1F2C44, 0x1F2C44, 0x2B2F36, 0x3B4E3A, 0x22384F };
        internal static readonly uint[] Backgrounds = { 0xA9C7D9, 0xC9D8B6, 0xE2C9A6, 0xB8B2D8, 0xD9B8B8, 0x9FCFC6 };
        internal static readonly uint[] Beanies = { 0xA23B2E, 0x2E4A7A, 0xD39B2A, 0x3F6B4A };

        public static byte[] Render(PortraitSpec spec, int size)
        {
            var c = new Canvas(size);
            uint skin = SkinTones[spec.Skin];
            uint skinShade = Mul(skin, 0.86f);
            uint hair = HairColors[spec.Hair];
            uint coat = Coats[spec.Coat];
            const uint gold = 0xE1B84A;

            // Background with a soft light behind the head.
            c.Fill(Backgrounds[spec.Background]);
            c.Ellipse(0.5f, 0.45f, 0.55f, 0.5f, 0xFFFFFF, 0.18f);

            // Shoulders, shirt, buttons, epaulettes.
            c.Ellipse(0.5f, 1.1f, 0.48f, 0.36f, coat);
            c.Ellipse(0.5f, 0.99f, 0.12f, 0.2f, 0xF2F2F0);
            c.Ellipse(0.5f, 0.93f, 0.018f, 0.018f, gold);
            c.Ellipse(0.5f, 1.0f, 0.018f, 0.018f, gold);
            if (spec.Headwear == 1)
            {
                c.RoundRect(0.2f, 0.87f, 0.07f, 0.02f, 0.015f, gold);
                c.RoundRect(0.8f, 0.87f, 0.07f, 0.02f, 0.015f, gold);
            }

            c.RoundRect(0.5f, 0.78f, 0.085f, 0.09f, 0.03f, skinShade);                 // neck
            if (spec.HairStyle == 3) c.Ellipse(0.5f, 0.55f, 0.28f, 0.33f, hair);         // long hair behind the head

            c.Ellipse(0.275f, 0.55f, 0.04f, 0.06f, skinShade);                          // ears
            c.Ellipse(0.725f, 0.55f, 0.04f, 0.06f, skinShade);
            c.Ellipse(0.5f, 0.52f, 0.22f, 0.27f, skin);                                 // face

            // Hair on top (hidden by a cap, except at the temples).
            if (spec.HairStyle != 0)
            {
                if (spec.Headwear == 0)
                {
                    c.Ellipse(0.5f, 0.36f, 0.235f, 0.14f, hair, 1f, clipBelow: 0.41f);
                    if (spec.HairStyle == 2) c.Ellipse(0.42f, 0.33f, 0.18f, 0.1f, hair);
                }
                c.Ellipse(0.29f, 0.45f, 0.04f, 0.08f, hair);
                c.Ellipse(0.71f, 0.45f, 0.04f, 0.08f, hair);
            }

            // Beard styles.
            switch (spec.Beard)
            {
                case 1: c.Ellipse(0.5f, 0.66f, 0.2f, 0.16f, hair, 0.35f, clipAbove: 0.58f); break;          // stubble
                case 2: c.RoundRect(0.5f, 0.645f, 0.075f, 0.018f, 0.016f, hair); break;                     // mustache
                case 3:
                    c.Ellipse(0.5f, 0.66f, 0.21f, 0.18f, hair, 1f, clipAbove: 0.57f);                       // full beard
                    c.RoundRect(0.5f, 0.645f, 0.08f, 0.02f, 0.018f, hair);
                    break;
            }

            // Eyes with a highlight, brows (thicker when older), nose, mouth.
            float browThickness = 0.011f + Math.Clamp((spec.Age - 40) / 25f, 0f, 1f) * 0.006f;
            foreach (float ex in new[] { 0.41f, 0.59f })
            {
                c.Ellipse(ex, 0.52f, 0.023f, 0.027f, 0x1E1E24);
                c.Ellipse(ex + 0.007f, 0.512f, 0.007f, 0.007f, 0xFFFFFF, 0.9f);
                c.RoundRect(ex, 0.465f, 0.05f, browThickness, 0.01f, Mul(hair, 0.8f));
            }
            c.Ellipse(0.5f, 0.59f, 0.03f, 0.045f, skinShade, 0.7f);
            c.RoundRect(0.5f, 0.68f, 0.055f, 0.012f, 0.012f, 0x8A4B45);

            // Age lines.
            if (spec.Age > 50)
            {
                c.Segment(0.43f, 0.42f, 0.57f, 0.42f, 0.006f, skinShade, 0.6f);
                c.Segment(0.335f, 0.535f, 0.355f, 0.555f, 0.005f, skinShade, 0.7f);
                c.Segment(0.665f, 0.535f, 0.645f, 0.555f, 0.005f, skinShade, 0.7f);
            }

            if (spec.Glasses)
            {
                c.Ring(0.41f, 0.52f, 0.05f, 0.008f, 0x2A2A2E);
                c.Ring(0.59f, 0.52f, 0.05f, 0.008f, 0x2A2A2E);
                c.Segment(0.46f, 0.515f, 0.54f, 0.515f, 0.007f, 0x2A2A2E);
            }

            if (spec.Pipe)
            {
                c.Segment(0.54f, 0.69f, 0.66f, 0.72f, 0.012f, 0x5B3A22);
                c.RoundRect(0.675f, 0.69f, 0.022f, 0.035f, 0.01f, 0x4A2E1A);
            }

            // Headwear last (it covers the forehead).
            if (spec.Headwear == 1)
            {
                c.Ellipse(0.5f, 0.3f, 0.26f, 0.12f, 0xF4F4F2, 1f, clipBelow: 0.335f);   // white crown
                c.RoundRect(0.5f, 0.335f, 0.245f, 0.035f, 0.02f, 0x1A1D22);             // black band
                c.Ellipse(0.5f, 0.365f, 0.21f, 0.045f, 0x111317, 1f, clipAbove: 0.355f); // visor
                c.Ellipse(0.5f, 0.325f, 0.035f, 0.028f, gold);                          // badge
            }
            else if (spec.Headwear == 2)
            {
                uint knit = Beanies[spec.BeanieColor];
                c.Ellipse(0.5f, 0.33f, 0.245f, 0.16f, knit, 1f, clipBelow: 0.37f);
                c.RoundRect(0.5f, 0.37f, 0.245f, 0.032f, 0.02f, Mul(knit, 0.82f));
            }

            return c.ToRgba32BottomUp();
        }

        static uint Mul(uint rgb, float k)
        {
            uint r = (uint)Math.Min(255f, ((rgb >> 16) & 0xFF) * k);
            uint g = (uint)Math.Min(255f, ((rgb >> 8) & 0xFF) * k);
            uint b = (uint)Math.Min(255f, (rgb & 0xFF) * k);
            return (r << 16) | (g << 8) | b;
        }

        /// <summary>A tiny software rasterizer: float RGB buffer, SDF shapes, "over" blending.</summary>
        sealed class Canvas
        {
            readonly int size;
            readonly float[] r, g, b;

            public Canvas(int size)
            {
                this.size = size;
                r = new float[size * size];
                g = new float[size * size];
                b = new float[size * size];
            }

            public void Fill(uint rgb)
            {
                Split(rgb, out float cr, out float cg, out float cb);
                for (int i = 0; i < r.Length; i++) { r[i] = cr; g[i] = cg; b[i] = cb; }
            }

            public void Ellipse(float cx, float cy, float rx, float ry, uint rgb, float alpha = 1f,
                                float clipBelow = float.MaxValue, float clipAbove = float.MinValue)
            {
                float minR = Math.Min(rx, ry) * size; // converts the normalized distance to pixels
                Shape(cx - rx, cy - ry, cx + rx, cy + ry, rgb, alpha, clipBelow, clipAbove, (u, v) =>
                {
                    float px = (u - cx) / rx, py = (v - cy) / ry;
                    return ((float)Math.Sqrt(px * px + py * py) - 1f) * minR;
                });
            }

            public void RoundRect(float cx, float cy, float hw, float hh, float radius, uint rgb, float alpha = 1f)
            {
                Shape(cx - hw, cy - hh, cx + hw, cy + hh, rgb, alpha, float.MaxValue, float.MinValue, (u, v) =>
                {
                    float qx = Math.Abs(u - cx) - (hw - radius), qy = Math.Abs(v - cy) - (hh - radius);
                    float outside = (float)Math.Sqrt(Math.Max(qx, 0f) * Math.Max(qx, 0f) + Math.Max(qy, 0f) * Math.Max(qy, 0f));
                    float inside = Math.Min(Math.Max(qx, qy), 0f);
                    return (outside + inside - radius) * size;
                });
            }

            public void Segment(float x0, float y0, float x1, float y1, float thickness, uint rgb, float alpha = 1f)
            {
                float pad = thickness;
                Shape(Math.Min(x0, x1) - pad, Math.Min(y0, y1) - pad, Math.Max(x0, x1) + pad, Math.Max(y0, y1) + pad,
                      rgb, alpha, float.MaxValue, float.MinValue, (u, v) =>
                {
                    float dx = x1 - x0, dy = y1 - y0;
                    float t = Math.Clamp(((u - x0) * dx + (v - y0) * dy) / (dx * dx + dy * dy), 0f, 1f);
                    float ex = u - (x0 + t * dx), ey = v - (y0 + t * dy);
                    return ((float)Math.Sqrt(ex * ex + ey * ey) - thickness * 0.5f) * size;
                });
            }

            public void Ring(float cx, float cy, float radius, float thickness, uint rgb, float alpha = 1f)
            {
                float outer = radius + thickness;
                Shape(cx - outer, cy - outer, cx + outer, cy + outer, rgb, alpha, float.MaxValue, float.MinValue, (u, v) =>
                {
                    float d = (float)Math.Sqrt((u - cx) * (u - cx) + (v - cy) * (v - cy)) - radius;
                    return (Math.Abs(d) - thickness * 0.5f) * size;
                });
            }

            void Shape(float u0, float v0, float u1, float v1, uint rgb, float alpha, float clipBelow, float clipAbove,
                       Func<float, float, float> distancePx)
            {
                Split(rgb, out float cr, out float cg, out float cb);
                int x0 = Math.Max(0, (int)(u0 * size) - 1), x1 = Math.Min(size - 1, (int)(u1 * size) + 1);
                int y0 = Math.Max(0, (int)(v0 * size) - 1), y1 = Math.Min(size - 1, (int)(v1 * size) + 1);
                for (int y = y0; y <= y1; y++)
                {
                    float v = (y + 0.5f) / size;
                    // Optional straight cut (e.g. the top half of an ellipse for a cap), also anti-aliased.
                    float clip = Math.Clamp((clipBelow - v) * size + 0.5f, 0f, 1f) * Math.Clamp((v - clipAbove) * size + 0.5f, 0f, 1f);
                    if (clip <= 0f) continue;
                    for (int x = x0; x <= x1; x++)
                    {
                        float u = (x + 0.5f) / size;
                        float coverage = Math.Clamp(0.5f - distancePx(u, v), 0f, 1f) * clip * alpha;
                        if (coverage <= 0f) continue;
                        int i = y * size + x;
                        r[i] += (cr - r[i]) * coverage;   // "over" blend: lerp towards the shape colour
                        g[i] += (cg - g[i]) * coverage;
                        b[i] += (cb - b[i]) * coverage;
                    }
                }
            }

            static void Split(uint rgb, out float cr, out float cg, out float cb)
            {
                cr = ((rgb >> 16) & 0xFF) / 255f;
                cg = ((rgb >> 8) & 0xFF) / 255f;
                cb = (rgb & 0xFF) / 255f;
            }

            /// <summary>Unity textures start at the BOTTOM row, so flip vertically while packing.</summary>
            public byte[] ToRgba32BottomUp()
            {
                var bytes = new byte[size * size * 4];
                for (int y = 0; y < size; y++)
                {
                    int dstRow = (size - 1 - y) * size;
                    for (int x = 0; x < size; x++)
                    {
                        int s = y * size + x, d = (dstRow + x) * 4;
                        bytes[d] = (byte)(Math.Clamp(r[s], 0f, 1f) * 255f + 0.5f);
                        bytes[d + 1] = (byte)(Math.Clamp(g[s], 0f, 1f) * 255f + 0.5f);
                        bytes[d + 2] = (byte)(Math.Clamp(b[s], 0f, 1f) * 255f + 0.5f);
                        bytes[d + 3] = 255;
                    }
                }
                return bytes;
            }
        }
    }
}
