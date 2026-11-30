using System;
using System.Collections.Generic;
using System.Threading;
using WorldGen.Core;

namespace WorldGen.Presentation
{
    /// <summary>Map-resolution channel geometry; packed u0,v0,u1,v1,full width in metres.
    /// Longitude is unwrapped about the tile, so dateline tiles keep continuous lines.</summary>
    public static class GeographicMapRivers
    {
        const int MaximumSegments = 1024;

        public static float[] Build(World world, LocalTerrain terrain, GeographicMapKey key,
            double sampleSpacingM, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (world == null || terrain?.Hydrology == null) return Array.Empty<float>();
            double west = key.West, east = west + key.Width;
            double north = key.North, south = north + key.Height;
            double centerU = (west + east) * .5, centerV = (north + south) * .5;
            V center = Position(centerU, centerV);
            double chord = Math.Max((Position(west, north) - center).Length,
                (Position(west, south) - center).Length);
            // MapChannels uses the source globe radius, not compressed playable metres.
            var channels = terrain.Hydrology.MapChannels(center, chord * terrain.RadiusM);
            Array.Sort(channels, (a, b) =>
            {
                int order = b.WidthM.CompareTo(a.WidthM);
                return order != 0 ? order : a.From.CompareTo(b.From);
            });
            double spacing = Math.Max(1, sampleSpacingM);
            // The height grid is four display pixels per sample. Below about
            // a seventh of a display pixel a channel cannot contribute a useful
            // shoreline; do not descend metre-scale stream spines worldwide.
            double minimumWidth = Math.Max(.75, spacing * .035);
            var segments = new List<float>(MaximumSegments * 5);
            foreach (var channel in channels)
            {
                token.ThrowIfCancellationRequested();
                double width = 2 * RiverscapeKernel.HalfWidth(channel.WidthM * channel.WidthM / (4.8 * 4.8), terrain.HorizontalScale);
                if (width < minimumWidth) continue;
                Project(channel.A,out double au,out double av);Project(channel.B,out double bu,out double bv);
                au+=Math.Round(centerU-au);bu+=Math.Round(au-bu);
                // The broad spatial index returns a circumscribing circle.
                // Reject reaches outside the tile before preparing their exact
                // plan. A half-reach margin conservatively retains its bends.
                double latitudeMargin=channel.LengthM/(terrain.RadiusM*Math.PI)*.5;
                double longitudeMargin=latitudeMargin/(2*Math.Max(.05,Math.Cos((.5-(av+bv)*.5)*Math.PI)));
                if(Math.Max(av,bv)+latitudeMargin<north||Math.Min(av,bv)-latitudeMargin>south||Math.Max(au,bu)+longitudeMargin<west||Math.Min(au,bu)-longitudeMargin>east)continue;
                int steps = (int)Math.Max(4, Math.Min(96, Math.Ceiling(channel.LengthM / (spacing * 2))));
                V[]? plan=null;double[]? widths=null;
                if(terrain.Amplification!=null)
                    try{plan=terrain.Amplification.MapRiverPlan(channel.From,out widths);steps=plan.Length-1;}
                    // The legacy broad drainage index includes small reaches
                    // that the playable river system does not admit at this
                    // world scale. Never replace an absent physical reach with
                    // a different broad curve merely to draw a blue line.
                    catch(ArgumentOutOfRangeException){continue;}
                V Point(int i)=>plan!=null?plan[i]:channel.Position(i/(double)steps);
                // Keep the canonical plan but do not emit a sub-metre curve's
                // every station on a continental map. At this footprint those
                // points project to the same pixel and used to exhaust the
                // segment budget on a handful of short downstream reaches.
                int stride=Math.Max(1,(int)Math.Floor(spacing*.35/Math.Max(1,channel.LengthM/steps)));
                V initial;
                initial=Point(0);
                Project(initial, out double previousU, out double previousV);
                previousU += Math.Round(centerU - previousU);
                int previousIndex=0;
                while(previousIndex<steps)
                {
                    int startIndex=previousIndex,i=Math.Min(steps,previousIndex+stride);previousIndex=i;
                    token.ThrowIfCancellationRequested();
                    Project(Point(i), out double u, out double v);
                    u += Math.Round(previousU - u);
                    double a = previousU, b = previousV, c = u, d = v;
                    previousU = u; previousV = v;
                    // Clip before packing; off-tile reaches consume none of the segment budget.
                    if (!Clip(ref a, ref b, ref c, ref d, west, north, east, south)) continue;
                    double taperedWidth = widths!=null?widths[startIndex]+widths[i]:width * (channel.Headwater
                        ? OrogenMorphology.Smooth(0, .3, (i - .5) / steps) : 1);
                    if (taperedWidth < minimumWidth) continue;
                    segments.Add((float)a); segments.Add((float)b);
                    segments.Add((float)c); segments.Add((float)d); segments.Add((float)taperedWidth);
                    if (segments.Count >= MaximumSegments * 5) return segments.ToArray();
                }
            }
            return segments.ToArray();
        }

        static V Position(double u, double v) => TerrainMapViewport.FromDegrees(90 - v * 180, u * 360 - 180);

        static void Project(V point, out double u, out double v)
        {
            TerrainMapViewport.Degrees(point, out double latitude, out double longitude);
            u = (longitude + 180) / 360; v = (90 - latitude) / 180;
        }

        static bool Clip(ref double ax, ref double ay, ref double bx, ref double by,
            double west, double north, double east, double south)
        {
            double dx = bx - ax, dy = by - ay, start = 0, end = 1;
            bool Edge(double p, double q)
            {
                if (Math.Abs(p) < 1e-20) return q >= 0;
                double t = q / p;
                if (p < 0) { if (t > end) return false; start = Math.Max(start, t); }
                else { if (t < start) return false; end = Math.Min(end, t); }
                return true;
            }
            if (!Edge(-dx, ax - west) || !Edge(dx, east - ax) ||
                !Edge(-dy, ay - north) || !Edge(dy, south - ay)) return false;
            bx = ax + end * dx; by = ay + end * dy;
            ax += start * dx; ay += start * dy;
            return end > start;
        }
    }
}
