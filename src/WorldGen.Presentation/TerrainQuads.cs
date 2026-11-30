using System;

namespace WorldGen.Presentation
{
    /// <summary>Topology shared by drawn regular terrain, contact and vegetation.
    /// A set bit joins the upper-left/lower-right corners. Choose once after
    /// edge fitting; resident height changes must keep the drawn diagonal.</summary>
    public static class TerrainQuads
    {
        public static bool Choose(double h00,double h10,double h01,double h11)
            =>Math.Abs(h00-h11)<Math.Abs(h10-h01);
        public static bool Across(int[]? diagonals,int segments,int x,int z)
        {
            int cell=z*segments+x;
            return diagonals!=null&&(uint)(cell>>5)<(uint)diagonals.Length&&((uint)diagonals[cell>>5]&(1u<<(cell&31)))!=0;
        }
        public static double Height(bool across,double h00,double h10,double h01,double h11,double u,double v)
            =>across?(v<=u?h00+(h10-h00)*u+(h11-h10)*v:h00+(h11-h01)*u+(h01-h00)*v)
                :(u+v<=1?h00+(h10-h00)*u+(h01-h00)*v:h11+(h01-h11)*(1-u)+(h10-h11)*(1-v));
        public static void Slopes(bool across,double h00,double h10,double h01,double h11,double u,double v,double step,out double dx,out double dz)
        {
            dx=(across?(v<=u?h10-h00:h11-h01):(u+v<=1?h10-h00:h11-h01))/step;
            dz=(across?(v<=u?h11-h10:h01-h00):(u+v<=1?h01-h00:h11-h10))/step;
        }
    }
}
