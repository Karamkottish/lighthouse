using System;
using System.Collections.Generic;
using System.Numerics;

namespace Lighthouse.Core
{
    /// <summary>Paint "slots": each becomes one material (and one sub-mesh) in Unity.</summary>
    public enum ShipPaint
    {
        HullNavy, HullRed, HullGreen, HullBlack, HullWhite, HullBlue,
        Antifouling, BootTop, BootTopBlue,
        Superstructure, Glass,
        DeckGreen, DeckGrey, DeckTeak,
        FunnelBlack, FunnelRed, FunnelBlue, FunnelYellow,
        Lifeboat, Metal, Sail,
        Container0, Container1, Container2, Container3, Container4, Container5,
        NavRed, NavGreen, NavWhite,
        CoastGuardRed, CraneRed, Concrete, RoofGrey,
        Rock,   // Level 2. Always add new paints at the END: material sets are indexed by this order.
    }

    /// <summary>
    /// Engine-free mesh builder (System.Numerics, no UnityEngine): vertices plus one triangle list per paint.
    /// Every face is given an "outward" hint and the winding is flipped automatically when needed, so faces
    /// always point the right way (Unity draws the side where the vertices appear clockwise; see docs/04, formula 5).
    /// Coordinates: +X starboard, +Y up, +Z bow (forward). The waterline is y = 0.
    /// </summary>
    public sealed class MeshData
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly Dictionary<ShipPaint, List<int>> Triangles = new Dictionary<ShipPaint, List<int>>();

        public int TriangleCount
        {
            get
            {
                int n = 0;
                foreach (List<int> list in Triangles.Values) n += list.Count / 3;
                return n;
            }
        }

        public int AddVertex(Vector3 v)
        {
            Vertices.Add(v);
            return Vertices.Count - 1;
        }

        List<int> ListFor(ShipPaint paint)
        {
            if (!Triangles.TryGetValue(paint, out List<int> list))
            {
                list = new List<int>();
                Triangles[paint] = list;
            }
            return list;
        }

        /// <summary>Triangle from existing vertex indices, flipped if its normal points against "outward".</summary>
        public void Tri(int a, int b, int c, ShipPaint paint, Vector3 outward)
        {
            Vector3 n = Vector3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]);
            if (Vector3.Dot(n, outward) < 0f) (b, c) = (c, b);
            List<int> list = ListFor(paint);
            list.Add(a); list.Add(b); list.Add(c);
        }

        /// <summary>Quad a-b-c-d (in order around its edge) from existing indices.</summary>
        public void Quad(int a, int b, int c, int d, ShipPaint paint, Vector3 outward)
        {
            // Decide the winding once from the larger of the two triangles (robust against a collapsed corner).
            Vector3 n1 = Vector3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]);
            Vector3 n2 = Vector3.Cross(Vertices[c] - Vertices[a], Vertices[d] - Vertices[a]);
            Vector3 n = n1.LengthSquared() > n2.LengthSquared() ? n1 : n2;
            List<int> list = ListFor(paint);
            if (Vector3.Dot(n, outward) >= 0f)
            {
                list.Add(a); list.Add(b); list.Add(c);
                list.Add(a); list.Add(c); list.Add(d);
            }
            else
            {
                list.Add(a); list.Add(c); list.Add(b);
                list.Add(a); list.Add(d); list.Add(c);
            }
        }

        /// <summary>Quad with its own 4 vertices (flat shading: sharp edges with its neighbours).</summary>
        public void FlatQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, ShipPaint paint, Vector3 outward)
            => Quad(AddVertex(a), AddVertex(b), AddVertex(c), AddVertex(d), paint, outward);

        /// <summary>Axis-aligned box (optionally turned around Y), 6 flat faces.</summary>
        public void Box(Vector3 center, Vector3 size, ShipPaint paint, float yawRadians = 0f)
        {
            Vector3 h = size * 0.5f;
            var rot = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yawRadians);
            Vector3 P(float x, float y, float z) => center + Vector3.Transform(new Vector3(x, y, z), rot);
            Vector3 N(float x, float y, float z) => Vector3.Transform(new Vector3(x, y, z), rot);

            Vector3 c000 = P(-h.X, -h.Y, -h.Z), c100 = P(h.X, -h.Y, -h.Z), c010 = P(-h.X, h.Y, -h.Z), c110 = P(h.X, h.Y, -h.Z);
            Vector3 c001 = P(-h.X, -h.Y, h.Z), c101 = P(h.X, -h.Y, h.Z), c011 = P(-h.X, h.Y, h.Z), c111 = P(h.X, h.Y, h.Z);

            FlatQuad(c100, c110, c111, c101, paint, N(1, 0, 0));   // +X
            FlatQuad(c000, c001, c011, c010, paint, N(-1, 0, 0));  // −X
            FlatQuad(c010, c011, c111, c110, paint, N(0, 1, 0));   // +Y
            FlatQuad(c000, c100, c101, c001, paint, N(0, -1, 0));  // −Y
            FlatQuad(c001, c101, c111, c011, paint, N(0, 0, 1));   // +Z
            FlatQuad(c000, c010, c110, c100, paint, N(0, 0, -1));  // −Z
        }

        /// <summary>A box with a continuous band of windows around it (a slightly larger, thin glass box).</summary>
        public void BoxWithWindows(Vector3 center, Vector3 size, ShipPaint wall, float[] windowHeights, float windowSize, ShipPaint glass = ShipPaint.Glass)
        {
            Box(center, size, wall);
            float bottom = center.Y - size.Y * 0.5f;
            foreach (float h in windowHeights)
                Box(new Vector3(center.X, bottom + h, center.Z), new Vector3(size.X + 0.006f, windowSize, size.Z + 0.006f), glass);
        }

        /// <summary>Cylinder between two points (smooth sides, flat caps).</summary>
        public void Cylinder(Vector3 a, Vector3 b, float radius, int segments, ShipPaint paint, bool caps = true, float radiusB = -1f)
        {
            if (radiusB < 0f) radiusB = radius;
            Vector3 axis = b - a;
            float len = axis.Length();
            if (len < 1e-5f) return;
            axis /= len;
            Vector3 helper = Math.Abs(axis.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
            Vector3 u = Vector3.Normalize(Vector3.Cross(axis, helper));
            Vector3 v = Vector3.Cross(axis, u);

            int baseA = Vertices.Count;
            for (int i = 0; i < segments; i++)
            {
                double t = 2.0 * Math.PI * i / segments;
                Vector3 dir = u * (float)Math.Cos(t) + v * (float)Math.Sin(t);
                AddVertex(a + dir * radius);
                AddVertex(b + dir * radiusB);
            }
            for (int i = 0; i < segments; i++)
            {
                int j = (i + 1) % segments;
                int a0 = baseA + i * 2, b0 = a0 + 1, a1 = baseA + j * 2, b1 = a1 + 1;
                Vector3 mid = (Vertices[a0] + Vertices[a1]) * 0.5f - a;
                Vector3 outward = mid - axis * Vector3.Dot(mid, axis);
                Quad(a0, b0, b1, a1, paint, outward);
            }
            if (!caps) return;
            int ca = AddVertex(a), cb = AddVertex(b);
            var capA = new int[segments];
            var capB = new int[segments];
            for (int i = 0; i < segments; i++)
            {
                capA[i] = AddVertex(Vertices[baseA + i * 2]);
                capB[i] = AddVertex(Vertices[baseA + i * 2 + 1]);
            }
            for (int i = 0; i < segments; i++)
            {
                int j = (i + 1) % segments;
                Tri(ca, capA[i], capA[j], paint, -axis);
                Tri(cb, capB[i], capB[j], paint, axis);
            }
        }

        /// <summary>Low-poly ellipsoid (lifeboats, bulbous bow, lights), smooth shaded.</summary>
        public void Ellipsoid(Vector3 center, Vector3 radii, ShipPaint paint, int rings = 6, int segments = 10)
        {
            int start = Vertices.Count;
            for (int r = 0; r <= rings; r++)
            {
                double phi = Math.PI * r / rings;                 // 0 = top, π = bottom
                for (int s = 0; s < segments; s++)
                {
                    double theta = 2.0 * Math.PI * s / segments;
                    var unit = new Vector3((float)(Math.Sin(phi) * Math.Cos(theta)), (float)Math.Cos(phi), (float)(Math.Sin(phi) * Math.Sin(theta)));
                    AddVertex(center + unit * radii);
                }
            }
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < segments; s++)
            {
                int s1 = (s + 1) % segments;
                int a = start + r * segments + s, b = start + r * segments + s1;
                int c = start + (r + 1) * segments + s1, d = start + (r + 1) * segments + s;
                Vector3 outward = (Vertices[a] + Vertices[c]) * 0.5f - center;
                Quad(a, b, c, d, paint, outward);
            }
        }

        /// <summary>A thin flat surface visible from both sides (sails, flags).</summary>
        public void DoubleSidedTri(Vector3 a, Vector3 b, Vector3 c, ShipPaint paint)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            Tri(AddVertex(a), AddVertex(b), AddVertex(c), paint, n);
            Tri(AddVertex(a), AddVertex(b), AddVertex(c), paint, -n);
        }
    }
}
