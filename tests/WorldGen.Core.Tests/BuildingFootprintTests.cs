using WorldGen.Core;
using WorldGen.Serialization;

static class BuildingFootprintTests
{
    public static void Run()
    {
        int checks = 0;
        void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks++; }
        void Near(double actual, double expected, string message) => Check(Math.Abs(actual - expected) < 1e-6, message);
        V P(double x, double z) => new V(x, 0, z);
        var l = BuildingFootprint.Polygon(P(0, 0), P(6, 0), P(6, 2), P(2, 2), P(2, 6), P(0, 6));
        Near(l.Area, 20, "L floor area excludes its empty notch");
        Check(l.Contains(1, 5) && l.Contains(5, 1) && !l.Contains(4, 4), "Containment follows both arms and the empty notch");
        Check(l.Contains(2, 4) && !l.Contains(2, 4, false) && l.Contains(0, 0) && !l.Contains(0, 0, false), "Boundary containment is explicit, including concave walls and vertices");
        var near = l.ClosestBoundaryPoint(P(3, 4));
        Near(near.X, 2, "Nearest boundary in the notch is its real wall"); Near(near.Z, 4, "Nearest boundary projects onto the wall");
        Near(l.ClosestBoundaryPoint(P(-2, -3)).X, 0, "Closest boundary clamps to a corner");
        Near(l.ClosestBoundaryPoint(P(-2, -3)).Z, 0, "Closest corner is on the true outline");
        var notchHouse = BuildingFootprint.Rectangle(2, 2).Transformed(4, 4, 0);
        Check(!l.Overlaps(notchHouse) && !notchHouse.Overlaps(l), "A second building fits inside the L AABB's empty notch");
        Check(l.Overlaps(notchHouse.Transformed(-2, 0, 0)), "A building crossing an actual L wall overlaps");
        Check(l.Overlaps(BuildingFootprint.Rectangle(.5, .5).Transformed(1, 1, 0)), "A wholly enclosed building overlaps");
        Check(l.Overlaps(BuildingFootprint.Rectangle(2, 2).Transformed(3, 4, 0)), "Boundary contact counts as overlap");
        var turnedL = l.Transformed(20, -7, Math.PI / 3); var turnedNotch = notchHouse.Transformed(20, -7, Math.PI / 3);
        Check(!turnedL.Overlaps(turnedNotch), "Common rotation and translation preserve the empty notch");
        Near(turnedL.Area, l.Area, "Transform preserves real area");

        void CheckFloor(BuildingFootprint footprint)
        {
            var indices = footprint.Triangulate(); double area = 0;
            Check(indices.Length >= 3 && indices.Length % 3 == 0, "A polygon creates a triangle floor");
            for (int i = 0; i < indices.Length; i += 3)
            {
                var a = footprint.Vertices[indices[i]]; var b = footprint.Vertices[indices[i + 1]]; var c = footprint.Vertices[indices[i + 2]];
                double up = V.Cross(b - a, c - a).Y;
                Check(up > 0, "Every floor triangle faces up and has positive area"); area += up / 2;
                Check(footprint.Contains((a.X + b.X + c.X) / 3, (a.Z + b.Z + c.Z) / 3), "Floor triangle centroid is inside the real outline");
            }
            Near(area, footprint.Area, "Triangle area equals real polygon area");
        }
        CheckFloor(l); CheckFloor(turnedL);
        CheckFloor(BuildingFootprint.Polygon(l.Vertices.Reverse().ToArray()));
        CheckFloor(BuildingFootprint.Polygon(P(0, 0), P(2, 0), P(4, 0), P(4, 4), P(0, 4)));
        var oval = BuildingFootprint.Oval(8, 4); CheckFloor(oval);
        Check(oval.Contains(0, 0) && !oval.Contains(3.8, 1.8), "Oval corners are unoccupied");
        Check(Math.Abs(oval.Area - Math.PI * 8) / (Math.PI * 8) < .02, "Oval polygon approximates the ellipse area");
        var round = BuildingFootprint.RoundedRectangle(8, 4, 1); CheckFloor(round);
        Check(round.Area < 32 && round.Area > 30 && !round.Contains(3.95, 1.95), "Rounded corners remove real area");
        CheckFloor(BuildingFootprint.RoundedRectangle(4, 4, 2));
        Near(BuildingFootprint.RoundedRectangle(8, 4, 0).Area, 32, "Zero corner radius is rectangular");
        var saved = WorldJson.Read<BuildingFootprint>(WorldJson.Write(l)); saved.Validate();
        Near(saved.Area, l.Area, "Polygon footprint survives current-version save/load");
        Check(!saved.Overlaps(notchHouse), "Saved footprint retains the empty notch");
        var copy = l.Copy(); copy.Vertices[0] = P(-1, -1); Check(l.Vertices[0].X == 0, "Footprint copies own their vertices");
        bool rejected = false;
        try { BuildingFootprint.Polygon(P(0, 0), P(4, 4), P(0, 4), P(4, 0)); } catch (ArgumentException) { rejected = true; }
        Check(rejected, "Crossing outlines are rejected");
        Console.WriteLine("PASS " + checks + " polygon building footprint, concave placement, boundary, floor mesh and save checks");
    }
}
