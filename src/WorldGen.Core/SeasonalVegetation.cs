using System;

namespace WorldGen.Core
{
    /// <summary>Continuous local phenology controls. LeafAmount/Autumn/LeafFall apply to
    /// cold-deciduous taxa; evergreens retain their foliage. Dryness is a separate drought cue.</summary>
    public readonly struct SeasonalVegetation
    {
        public readonly double LeafAmount,Autumn,LeafFall,Litter,GrassDormancy,Growing,Dryness;
        public SeasonalVegetation(double leaves,double autumn,double fall,double litter,double grassDormancy,double growing,double dryness)
        {LeafAmount=D.Clamp(leaves);Autumn=D.Clamp(autumn);LeafFall=D.Clamp(fall);Litter=D.Clamp(litter);GrassDormancy=D.Clamp(grassDormancy);Growing=D.Clamp(growing);Dryness=D.Clamp(dryness);}
        static double Smooth(double low,double high,double value){double t=D.Clamp((value-low)/(high-low));return t*t*(3-2*t);}
        internal static SeasonalVegetation At(WeatherClimate climate,double latitudeSin,double days)
        {
            if(double.IsNaN(days)||double.IsInfinity(days)||Math.Abs(days)>365e7)throw new ArgumentOutOfRangeException(nameof(days));
            double minimum=climate.TemperatureC[0],maximum=minimum;
            for(int i=1;i<4;i++){minimum=Math.Min(minimum,climate.TemperatureC[i]);maximum=Math.Max(maximum,climate.TemperatureC[i]);}
            double t=climate.At(climate.TemperatureC,days),rain=climate.At(climate.MonthlyPrecipitationMm,days);
            double seasonality=Smooth(3,15,maximum-minimum)*(1-Smooth(7,17,minimum));
            double cooling=Smooth(-.025,.025,climate.At(climate.TemperatureC,days-7)-climate.At(climate.TemperatureC,days+7));
            // Photoperiod changes across hemispheres; the climate supplies regional
            // thermal timing rather than assigning the same autumn to the whole world.
            double declination=Math.Sin((days/365-.218)*2*Math.PI)*23.44*Math.PI/180;
            double latitude=Math.Asin(D.Clamp(latitudeSin,-.999999,.999999));
            double dayHours=24*Math.Acos(D.Clamp(-Math.Tan(latitude)*Math.Tan(declination),-1,1))/Math.PI;
            double shortening=Smooth(-.025,.025,-latitudeSin*Math.Cos((days/365-.218)*2*Math.PI));
            double photoperiod=Smooth(9.5,12,dayHours);
            double green=Smooth(1,11,t)*photoperiod;
            double autumn=seasonality*shortening*(1-Smooth(12,14,dayHours))*Smooth(-2,7,t)*(1-Smooth(16,25,t));
            double fall=seasonality*cooling*(1-Smooth(10,13,dayHours))*Smooth(-5,3,t)*(1-Smooth(8,15,t));
            double dryness=Smooth(8,26,t)*(1-Smooth(12,70,rain));
            double dormant=Math.Max(1-Smooth(0,9,t),dryness);
            return new SeasonalVegetation(1-seasonality*(1-green),autumn,fall,seasonality*(1-green),dormant,Smooth(0,12,t)*(1-dryness*.8),dryness);
        }
    }
}
