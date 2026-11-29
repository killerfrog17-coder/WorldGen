using System.Diagnostics;
using WorldGen.Core;

static class WeatherSeasonSurfaceTests
{
    public static void Run()
    {
        int checks=0;
        void Check(bool good,string why){checks++;if(!good)throw new Exception(why);}
        var wet=new WeatherClimate(new[]{24d,27,24,22},new[]{180d,250,170,130},new[]{.8,.9,.8,.7});
        var cold=new WeatherClimate(new[]{-12d,-8,-15,-20},new[]{80d,110,90,60},new[]{.6,.7,.6,.5});
        var temperate=new WeatherClimate(new[]{8d,22,10,-7},new[]{65d,70,80,60},new[]{.6,.6,.7,.7});
        var north=new V(Math.Sqrt(.5),0,Math.Sqrt(.5));var south=new V(north.X,0,-north.Z);
        var weather=new ProceduralWeather(817,north,wet,ProceduralWeather.EarthRadiusM*.1);
        var snow=new ProceduralWeather(817,north,cold,ProceduralWeather.EarthRadiusM*.1);
        var seasonal=new ProceduralWeather(817,north,temperate);
        double strongestWet=0,strongestPuddle=0;
        foreach(double day in new[]{-100d,0,.125,31.9999,32,70,150,250,365,73000150d})
        {
            var s=snow.SurfaceAt(day);var w=weather.SurfaceAt(day);
            Check(s.SnowWaterMm>0&&s.SnowDepthM>0&&s.SnowDensityKgM3>=100&&s.SnowDensityKgM3<=370,"Cold climates retain a physically dimensioned seasonal snowpack");
            Check(Math.Abs(s.SnowDepthM*s.SnowDensityKgM3-s.SnowWaterMm)<1e-8,"Snow depth, density and water mass agree");
            Check(s.FrozenFraction==1&&s.MeltMmPerDay==0,"Cold snowpack remains frozen without decorative warm melt");
            Check(w.SnowWaterMm==0&&w.SnowDepthM==0&&w.SnowCover==0,"Warm climates do not acquire unrelated snow");
            foreach(double x in new[]{s.SnowCover,s.SurfaceWetness,s.SoilWetness,s.FrozenFraction,s.IceFraction,s.PuddlePotential,w.SurfaceWetness,w.PuddlePotential})Check(double.IsFinite(x)&&x>=0&&x<=1,"Surface fractions remain bounded at ancient and boundary dates");
            Check(snow.SurfaceAt(day).SnowWaterMm==s.SnowWaterMm,"Surface history is independent of visiting order");
            strongestWet=Math.Max(strongestWet,w.SurfaceWetness);strongestPuddle=Math.Max(strongestPuddle,w.PuddlePotential);
        }
        Check(strongestWet>.05,"Recent natural rain leaves measurable surface wetness");
        double winterMax=0,summerMax=0,activeMelt=0;
        for(int day=0;day<365;day+=5)
        {
            var s=seasonal.SurfaceAt(day);
            if(day<100||day>320)winterMax=Math.Max(winterMax,s.SnowWaterMm);
            if(day>=180&&day<=230)summerMax=Math.Max(summerMax,s.SnowWaterMm);
            activeMelt=Math.Max(activeMelt,s.MeltMmPerDay);
        }
        Check(winterMax>1&&summerMax<winterMax*.1&&activeMelt>0,"Winter snow accumulates and spring warmth melts it before summer");
        var southWeather=new ProceduralWeather(817,south,new WeatherClimate(new[]{10d,-7,8,22},temperate.MonthlyPrecipitationMm,temperate.Humidity));
        Check(seasonal.SeasonalAt(15).LeafAmount<.2&&seasonal.SeasonalAt(196).LeafAmount>.9,"Temperate deciduous foliage is bare in winter and full in summer");
        Check(southWeather.SeasonalAt(15).LeafAmount>.9&&southWeather.SeasonalAt(196).LeafAmount<.2,"Southern vegetation follows southern seasons");
        Check(Enumerable.Range(0,365).All(d=>weather.SeasonalAt(d).Autumn==0&&weather.SeasonalAt(d).LeafAmount==1),"Tropical evergreen climate has no forced temperate autumn");
        double autumnMax=0,fallMax=0,leafStep=0;
        for(int day=1;day<365;day++){var s=seasonal.SeasonalAt(day);autumnMax=Math.Max(autumnMax,s.Autumn);fallMax=Math.Max(fallMax,s.LeafFall);leafStep=Math.Max(leafStep,Math.Abs(s.LeafAmount-seasonal.SeasonalAt(day-1).LeafAmount));}
        Check(autumnMax>.2&&fallMax>.2&&leafStep<.08,"Autumn colour and leaf fall occur gradually across the cooling season");
        var desert=new ProceduralWeather(817,north,new WeatherClimate(new[]{25d,35,28,18},new[]{1d,0,1,2},new[]{.1,.1,.1,.1}));
        Check(desert.SeasonalAt(196).GrassDormancy>.9&&desert.SeasonalAt(196).Dryness>.9,"Hot dry grasslands receive drought dormancy without invented autumn");

        // Compare equal physical separations and the old shrunken-storm behaviour.
        double earthDifference=0,smallDifference=0,unscaledDifference=0;
        V East(double angle)=>new V(Math.Cos(angle),Math.Sin(angle),0);
        for(int seed=0;seed<32;seed++)
        {
            double baseAngle=.37+seed*.071,day=40+seed*7.17;
            double Difference(double radius,double separation)
            {var a=new ProceduralWeather(seed,East(baseAngle),wet,radius);var b=new ProceduralWeather(seed,East(baseAngle+separation),wet,radius);return Math.Abs(a.Between(day,day+8).TotalMm-b.Between(day,day+8).TotalMm);}
            earthDifference+=Difference(ProceduralWeather.EarthRadiusM,.002);
            smallDifference+=Difference(ProceduralWeather.EarthRadiusM*.1,.02);
            unscaledDifference+=Difference(ProceduralWeather.EarthRadiusM,.02);
        }
        Console.WriteLine($"Equal12.7km weather differences Earth={earthDifference:F3}, small={smallDifference:F3}; old small-planet scaling={unscaledDifference:F3}");
        Check(smallDifference>earthDifference*.2&&smallDifference<earthDifference*4&&smallDifference<unscaledDifference*.4,"Physical weather correlation does not shrink tenfold with a scale0.1 planet");
        double integral=0,start=103.13,step=1d/1024;
        for(int i=0;i<1024;i++)integral+=weather.At(start+(i+.5)*step,includeFog:false).PrecipitationMmPerHour*step*24;
        Check(Math.Abs(integral-weather.Between(start,start+1).TotalMm)<.0001,"Scaled physical storms conserve the same rate and interval water");
        var timer=Stopwatch.StartNew();double checksum=0;
        for(int i=0;i<100;i++)checksum+=snow.SurfaceAt(73000000+i*1.37).SnowDepthM;
        timer.Stop();Check(timer.Elapsed.TotalMilliseconds/100<10,"Surface queries have bounded cost independent of the world's age");
        Console.WriteLine($"Surface query mean {timer.Elapsed.TotalMilliseconds/100:F3}ms, checksum {checksum:F3}; winter SWE {winterMax:F1}mm / summer {summerMax:F1}mm; wetness {strongestWet:F2}, puddle potential {strongestPuddle:F2}");
        Console.WriteLine($"PASS {checks} weather scale, seasonal foliage and retained surface checks");
    }
}
