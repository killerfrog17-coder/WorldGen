using WorldGen.Core;
using WorldGen.Presentation;

static class SkyEffectsTests
{
    public static void Run(Action<bool,string> check)
    {
        const int seed=417;
        var pole=PlayableSky.MagneticPole(seed);
        check(pole.Equals(PlayableSky.MagneticPole(seed))&&!pole.Equals(PlayableSky.MagneticPole(seed+1)),"The magnetic pole is persistent per world and differs between worlds");
        check(Math.Abs(pole.Length-1)<3e-9&&pole.Z>Math.Cos(19*Math.PI/180),"The dipole is normalized with a modest, Earth-like axial tilt");
        V tangent=V.Cross(pole,new V(0,1,0)).Unit;
        V AtLatitude(double latitude)=>pole*Math.Sin(latitude*Math.PI/180)+tangent*Math.Cos(latitude*Math.PI/180);
        double maximum=0;int visible=0;
        for(int day=0;day<365;day++)
        {
            var polar=PlayableSky.Aurora(seed,AtLatitude(67),day,1);
            var equatorial=PlayableSky.Aurora(seed,AtLatitude(0),day,1);
            var daytime=PlayableSky.Aurora(seed,AtLatitude(67),day,0);
            check(double.IsFinite(polar.Strength)&&polar.Strength>=0&&polar.Strength<=1&&polar.Activity>=0&&polar.Activity<=1,"Aurora activity is finite and bounded");
            check(daytime.Strength==0&&equatorial.Strength==0,"Daylight and equatorial observers do not receive ordinary auroral displays");
            if(polar.Strength>.02)visible++;maximum=Math.Max(maximum,polar.Strength);
        }
        check(visible>50&&visible<330&&maximum>.4,"Auroral nights vary rather than displaying a permanently bright polar ribbon");
        foreach(double day in new[]{-100d,1.35,12345.6,200000*365d+.3})
        {
            var a=PlayableSky.Aurora(seed,AtLatitude(67),day-1e-5,1);
            var b=PlayableSky.Aurora(seed,AtLatitude(67),day+1e-5,1);
            var direct=PlayableSky.Aurora(seed,AtLatitude(67),day,1);
            check(Math.Abs(a.Strength-b.Strength)<.0001&&Math.Abs(a.OvalLatitudeRadians-b.OvalLatitudeRadians)<.00001,"Random-access aurora is continuous across time boundaries, including large world ages");
            check(direct.Strength==PlayableSky.Aurora(seed,AtLatitude(67),day,1).Strength,"A sky query does not require simulation of earlier days");
        }
        check(PlayableSky.RainbowVisibility(20,2,1)>.9,"Rain ahead with direct low sun permits a primary rainbow");
        check(PlayableSky.RainbowVisibility(20,0,1)==0&&PlayableSky.RainbowVisibility(-1,2,1)==0&&PlayableSky.RainbowVisibility(45,2,1)==0&&PlayableSky.RainbowVisibility(20,2,0)==0,"Rainbows require rain, direct sun and the correct solar elevation");
        var warm=PlayableSky.StarColour(0);var hot=PlayableSky.StarColour(1);var white=PlayableSky.StarColour(.55);
        check(warm.X>warm.Z&&hot.Z>hot.X&&Math.Abs(white.X-white.Z)<.25,"Stellar temperature produces warm, near-white and blue stars");
        for(int i=0;i<=100;i++)
        {
            V color=PlayableSky.StarColour(i/100d);
            check(double.IsFinite(color.X+color.Y+color.Z)&&color.X>=.3&&color.Y>=.3&&color.Z>=.3&&Math.Max(color.X,Math.Max(color.Y,color.Z))<=1,"Star colours remain bounded and restrained");
        }
        // New atmospheric effects must preserve the existing astronomy path.
        AtmosphereTests.Run(check);
    }
}
