using System;
using System.Collections.Generic;

namespace WorldGen.Core
{
    /// <summary>A simple, closed outline in local metres on the X/Z plane. No repeated closing vertex or holes.
    /// Validate after loading or editing Vertices. Queries use the actual outline, including concave recesses.</summary>
    [Serializable]
    public sealed class BuildingFootprint
    {
        const double Epsilon = 1e-8;
        public V[] Vertices = Array.Empty<V>();

        public static BuildingFootprint Polygon(params V[] vertices)
        {
            var result = new BuildingFootprint { Vertices = vertices == null ? null : (V[])vertices.Clone() };
            result.Validate();
            return result;
        }

        public BuildingFootprint Copy() => new BuildingFootprint { Vertices = (V[])Vertices.Clone() };
        public double Area => Math.Abs(SignedArea());
        public (double minX, double minZ, double maxX, double maxZ) Bounds
        {
            get
            {
                double minX = double.PositiveInfinity, minZ = minX, maxX = double.NegativeInfinity, maxZ = maxX;
                foreach (var v in Vertices) { minX = Math.Min(minX, v.X); minZ = Math.Min(minZ, v.Z); maxX = Math.Max(maxX, v.X); maxZ = Math.Max(maxZ, v.Z); }
                return (minX, minZ, maxX, maxZ);
            }
        }

        public static BuildingFootprint Rectangle(double width, double depth)
        {
            Dimensions(width, depth);
            return Polygon(new V(-width / 2, 0, -depth / 2), new V(width / 2, 0, -depth / 2), new V(width / 2, 0, depth / 2), new V(-width / 2, 0, depth / 2));
        }

        public static BuildingFootprint Circle(double diameter, int segments = 24) => Oval(diameter, diameter, segments);
        public static BuildingFootprint Oval(double width, double depth, int segments = 24)
        {
            Dimensions(width, depth);
            if (segments < 8 || segments > 128) throw new ArgumentException("An oval needs 8 to 128 segments.");
            var vertices = new V[segments];
            for (int i = 0; i < segments; i++) { double a = i * Math.PI * 2 / segments; vertices[i] = new V(Math.Cos(a) * width / 2, 0, Math.Sin(a) * depth / 2); }
            return Polygon(vertices);
        }

        public static BuildingFootprint RoundedRectangle(double width, double depth, double radius, int segmentsPerCorner = 4)
        {
            Dimensions(width, depth);
            if (!Finite(radius) || radius < 0 || radius > Math.Min(width, depth) / 2) throw new ArgumentException("Corner radius must fit the footprint.");
            if (segmentsPerCorner < 1 || segmentsPerCorner > 31) throw new ArgumentException("A corner needs 1 to 31 segments.");
            if (radius == 0) return Rectangle(width, depth);
            var vertices = new List<V>();
            for (int corner = 0; corner < 4; corner++)
            {
                double cx = (corner == 0 || corner == 3 ? 1 : -1) * (width / 2 - radius);
                double cz = (corner < 2 ? 1 : -1) * (depth / 2 - radius);
                for (int j = 0; j <= segmentsPerCorner; j++)
                {
                    double a = (corner + j / (double)segmentsPerCorner) * Math.PI / 2;
                    var v = new V(cx + Math.Cos(a) * radius, 0, cz + Math.Sin(a) * radius);
                    if (vertices.Count == 0 || DistanceSquared(vertices[vertices.Count - 1], v) > Epsilon * Epsilon) vertices.Add(v);
                }
            }
            if (DistanceSquared(vertices[0], vertices[vertices.Count - 1]) <= Epsilon * Epsilon) vertices.RemoveAt(vertices.Count - 1);
            return Polygon(vertices.ToArray());
        }

        public void Validate()
        {
            if (Vertices == null || Vertices.Length < 3 || Vertices.Length > 128) throw new ArgumentException("A footprint needs 3 to 128 vertices.");
            int n = Vertices.Length;
            for (int i = 0; i < n; i++)
            {
                var a = Vertices[i]; var b = Vertices[(i + 1) % n]; var c = Vertices[(i + 2) % n];
                if (!Finite(a.X) || !Finite(a.Y) || !Finite(a.Z) || Math.Abs(a.Y) > Epsilon) throw new ArgumentException("Footprint vertices must be finite local X/Z coordinates with Y=0.");
                if (DistanceSquared(a, b) <= Epsilon * Epsilon) throw new ArgumentException("Footprint edges must have length.");
                if (Math.Abs(Cross(a, b, c)) <= Epsilon && (b.X - a.X) * (c.X - b.X) + (b.Z - a.Z) * (c.Z - b.Z) < 0) throw new ArgumentException("Footprint edges must not double back.");
                for (int j = i + 1; j < n; j++)
                {
                    if (j == i + 1 || (i == 0 && j == n - 1)) continue;
                    if (SegmentsMeet(a, b, Vertices[j], Vertices[(j + 1) % n])) throw new ArgumentException("Footprint must be a simple outline without crossings or self contact.");
                }
            }
            if (!Finite(Area) || Area <= Epsilon) throw new ArgumentException("Footprint must enclose an area.");
        }

        public bool Contains(double x, double z, bool includeBoundary = true)
        {
            var p = new V(x, 0, z); bool inside = false;
            for (int i = 0, j = Vertices.Length - 1; i < Vertices.Length; j = i++)
            {
                var a = Vertices[j]; var b = Vertices[i];
                if (OnSegment(a, b, p)) return includeBoundary;
                if ((a.Z > z) != (b.Z > z) && x < (b.X - a.X) * (z - a.Z) / (b.Z - a.Z) + a.X) inside = !inside;
            }
            return inside;
        }

        public V ClosestBoundaryPoint(V point)
        {
            var closest = Vertices[0]; double best = double.PositiveInfinity;
            for (int i = 0; i < Vertices.Length; i++)
            {
                var a = Vertices[i]; var b = Vertices[(i + 1) % Vertices.Length];
                double dx = b.X - a.X, dz = b.Z - a.Z;
                double t = Math.Max(0, Math.Min(1, ((point.X - a.X) * dx + (point.Z - a.Z) * dz) / (dx * dx + dz * dz)));
                var candidate = new V(a.X + dx * t, 0, a.Z + dz * t); double distance = DistanceSquared(point, candidate);
                if (distance < best) { best = distance; closest = candidate; }
            }
            return closest;
        }

        /// <summary>Boundary contact counts as overlap. Both outlines must already be in the same coordinate frame.</summary>
        public bool Overlaps(BuildingFootprint other)
        {
            var a = Bounds; var b = other.Bounds;
            if (a.maxX < b.minX - Epsilon || b.maxX < a.minX - Epsilon || a.maxZ < b.minZ - Epsilon || b.maxZ < a.minZ - Epsilon) return false;
            for (int i = 0; i < Vertices.Length; i++)
                for (int j = 0; j < other.Vertices.Length; j++)
                    if (SegmentsMeet(Vertices[i], Vertices[(i + 1) % Vertices.Length], other.Vertices[j], other.Vertices[(j + 1) % other.Vertices.Length])) return true;
            return Contains(other.Vertices[0].X, other.Vertices[0].Z) || other.Contains(Vertices[0].X, Vertices[0].Z);
        }

        public BuildingFootprint Transformed(double offsetX, double offsetZ, double radians)
        {
            if (!Finite(offsetX) || !Finite(offsetZ) || !Finite(radians)) throw new ArgumentException("Footprint transform must be finite.");
            double c = Math.Cos(radians), s = Math.Sin(radians); var vertices = new V[Vertices.Length];
            for (int i = 0; i < vertices.Length; i++) { var v = Vertices[i]; vertices[i] = new V(v.X * c - v.Z * s + offsetX, 0, v.X * s + v.Z * c + offsetZ); }
            return Polygon(vertices);
        }

        /// <summary>Ear-clipped indices into Vertices; triangles face up (+Y), for either outline winding.</summary>
        public int[] Triangulate()
        {
            Validate();
            var remaining = new List<int>(); var triangles = new List<int>();
            double winding = SignedArea() > 0 ? 1 : -1;
            for (int i = 0; i < Vertices.Length; i++) remaining.Add(i);
            while (remaining.Count > 3)
            {
                bool clipped = false;
                for (int i = 0; i < remaining.Count; i++)
                {
                    int a = remaining[(i + remaining.Count - 1) % remaining.Count], b = remaining[i], c = remaining[(i + 1) % remaining.Count];
                    double cross = Cross(Vertices[a], Vertices[b], Vertices[c]) * winding;
                    if (Math.Abs(cross) <= Epsilon) { remaining.RemoveAt(i); clipped = true; break; }
                    if (cross < 0) continue;
                    bool occupied = false;
                    foreach (int p in remaining)
                    {
                        if (p == a || p == b || p == c) continue;
                        if (Cross(Vertices[a], Vertices[b], Vertices[p]) * winding >= -Epsilon && Cross(Vertices[b], Vertices[c], Vertices[p]) * winding >= -Epsilon && Cross(Vertices[c], Vertices[a], Vertices[p]) * winding >= -Epsilon) { occupied = true; break; }
                    }
                    if (occupied) continue;
                    AddTriangle(a, b, c); remaining.RemoveAt(i); clipped = true; break;
                }
                if (!clipped) throw new ArgumentException("Footprint could not be triangulated.");
            }
            if (remaining.Count == 3 && Math.Abs(Cross(Vertices[remaining[0]], Vertices[remaining[1]], Vertices[remaining[2]])) > Epsilon) AddTriangle(remaining[0], remaining[1], remaining[2]);
            return triangles.ToArray();

            void AddTriangle(int a, int b, int c) { triangles.Add(a); triangles.Add(winding > 0 ? c : b); triangles.Add(winding > 0 ? b : c); }
        }

        double SignedArea()
        {
            double twice = 0;
            for (int i = 0; i < Vertices.Length; i++) { var a = Vertices[i]; var b = Vertices[(i + 1) % Vertices.Length]; twice += a.X * b.Z - b.X * a.Z; }
            return twice / 2;
        }
        static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
        static void Dimensions(double width, double depth) { if (!Finite(width) || !Finite(depth) || width <= 0 || depth <= 0) throw new ArgumentException("Footprint dimensions must be positive and finite."); }
        static double Cross(V a, V b, V c) => (b.X - a.X) * (c.Z - a.Z) - (b.Z - a.Z) * (c.X - a.X);
        static double DistanceSquared(V a, V b) => (a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z);
        static bool OnSegment(V a, V b, V p) => Math.Abs(Cross(a, b, p)) <= Epsilon && p.X >= Math.Min(a.X, b.X) - Epsilon && p.X <= Math.Max(a.X, b.X) + Epsilon && p.Z >= Math.Min(a.Z, b.Z) - Epsilon && p.Z <= Math.Max(a.Z, b.Z) + Epsilon;
        static bool SegmentsMeet(V a, V b, V c, V d)
        {
            double ac = Cross(a, b, c), ad = Cross(a, b, d), ca = Cross(c, d, a), cb = Cross(c, d, b);
            return ((ac > Epsilon && ad < -Epsilon || ac < -Epsilon && ad > Epsilon) && (ca > Epsilon && cb < -Epsilon || ca < -Epsilon && cb > Epsilon)) || OnSegment(a, b, c) || OnSegment(a, b, d) || OnSegment(c, d, a) || OnSegment(c, d, b);
        }
    }
}
