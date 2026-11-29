using System;
using WorldGen.Core;

namespace WorldGen.Presentation
{
    public readonly struct SkyBody
    {
        public readonly V Direction,Color,LightDirection;public readonly double AngularRadiusDegrees,Illuminance,IlluminatedFraction,PhaseCycle,DistanceKm;
        public readonly int Surface,MoonIndex;public readonly string Name;
        public SkyBody(V direction,V color,double radius,double light,V lightDirection=default,int surface=0,string name="Sun",double fraction=1,double cycle=0,double distance=149597870.7,int moonIndex=-1)
        {Direction=direction;Color=color;AngularRadiusDegrees=radius;Illuminance=light;LightDirection=lightDirection;Surface=surface;Name=name;IlluminatedFraction=fraction;PhaseCycle=cycle;DistanceKm=distance;MoonIndex=moonIndex;}
    }
    public sealed class PlayableSkyFrame
    {
        public SkyBody[] Bodies=Array.Empty<SkyBody>();
        public V Zenith,Horizon,Ambient,StarRight,StarUp,StarForward,NightAirGlow;
        public double SunAltitudeDegrees,Daylight,StarVisibility,Twilight,NightIlluminanceLux,StellarGlow,GalacticGlow,ObserverAltitudeM;
    }
    public readonly struct AuroraSkyFrame
    {
        public readonly V MagneticPole;
        public readonly double Strength,Activity,OvalLatitudeRadians,OvalWidthRadians,Phase;
        public AuroraSkyFrame(V pole,double strength,double activity,double latitude,double width,double phase)
        {MagneticPole=pole;Strength=strength;Activity=activity;OvalLatitudeRadians=latitude;OvalWidthRadians=width;Phase=phase;}
    }
    public static class PlayableSky
    {
        // Presentation only: a persistent tilted dipole, not a new world-history
        // simulation. Geography uses the real observer; shader altitudes retain
        // the source planet's radius so compressed worlds do not shrink the sky.
        public static V MagneticPole(int seed)
        {
            var rng=new Rng(seed,"sky-magnetic-pole");double tilt=(8+10*rng.Unit())*Math.PI/180,angle=2*Math.PI*rng.Unit();
            return new V(Math.Sin(tilt)*Math.Cos(angle),Math.Sin(tilt)*Math.Sin(angle),Math.Cos(tilt)).Unit;
        }
        static double ActivityNoise(int seed,double time)
        {
            long index=(long)Math.Floor(time);double t=time-index;t=t*t*(3-2*t);
            double At(long n)=>Rng.Mix(unchecked((uint)seed)^Rng.Mix(unchecked((uint)n))^Rng.Mix(unchecked((uint)(n>>32)))^0x30bf41a7u)/4294967295d;
            return At(index)*(1-t)+At(index+1)*t;
        }
        public static AuroraSkyFrame Aurora(int seed,V observer,double days,double nightVisibility)
        {
            V pole=MagneticPole(seed);double pulse=ActivityNoise(seed,days/1.35),slow=ActivityNoise(seed^0x57ac31,days/9);
            // More active near the equinoxes; strong low-latitude displays are
            // uncommon. Continuous random-access fields need no event queue.
            double equinox=.5+.5*Math.Cos(4*Math.PI*(CelestialMechanics.Fraction(days/365)-.218));
            double activity=D.Clamp((.12+.30*slow+.58*Smooth(.68,.97,pulse))*(.8+.2*equinox));
            double center=(69-11*activity)*Math.PI/180,width=(1.3+2.6*activity)*Math.PI/180;
            double latitude=Math.Asin(D.Clamp(Math.Abs(V.Dot(observer.Unit,pole)),0,1));
            double strength=D.Clamp(nightVisibility)*Smooth(center-24*Math.PI/180,center-9*Math.PI/180,latitude)*Smooth(.25,.55,pulse)*(.15+.85*activity);
            return new AuroraSkyFrame(pole,strength,activity,center,width,CelestialMechanics.Fraction(days/16)*2*Math.PI);
        }
        public static double RainbowVisibility(double sunAltitudeDegrees,double rainMmPerHour,double sunAccess)
        {
            // The primary bow is centred opposite the sun, not in an arbitrary
            // sky direction. Above 42 degrees its entire circle is below ground.
            return Smooth(-.5,2,sunAltitudeDegrees)*(1-Smooth(39,43,sunAltitudeDegrees))*Smooth(.03,.9,rainMmPerHour)*D.Clamp(sunAccess);
        }
        public static V StarColour(double sample)
        {
            // A restrained temperature palette: most visible stars look nearly
            // white; a minority are distinctly warm or blue. Three Planck-band
            // samples are white-balanced to 6500K (an artistic RGB approximation,
            // not a claim of spectral colourimetry).
            double t=D.Clamp(sample),temperature=t<.16?2700+1500*t/.16:t<.9?4200+4400*(t-.16)/.74:8600+11400*(t-.9)/.1;
            double Band(double nm){double x=1.438776877e7/nm;return (Math.Exp(x/6500)-1)/(Math.Exp(x/temperature)-1);}
            double r=Band(610),g=Band(540),b=Band(460),peak=Math.Max(r,Math.Max(g,b));
            return new V(.32+.68*r/peak,.32+.68*g/peak,.32+.68*b/peak);
        }
        public static V SunDirection(double latitude,double hour,double year)
        {
            V sun=CelestialMechanics.SunEquatorial(year*365);return Local(sun,latitude,SiderealAngle(sun,hour)).Unit;
        }
        // Allocation-free pose query for per-frame presentation. Same orbit,
        // sidereal rotation and observer parallax as the full 10Hz sky sample.
        public static V MoonDirection(double latitude,double hour,double year,MoonSettings moon,double observerAltitudeM=0)
        {
            V sun=CelestialMechanics.SunEquatorial(year*365);double angle=SiderealAngle(sun,hour),lat=latitude*Math.PI/180;
            V observer=new V(Math.Cos(lat)*Math.Cos(angle),Math.Cos(lat)*Math.Sin(angle),Math.Sin(lat))*(6371+Math.Max(0,observerAltitudeM)/1000);
            V delta=CelestialMechanics.ToEquatorial(CelestialMechanics.MoonEcliptic(moon,year*365))-observer;
            return Local(delta.Unit,latitude,angle).Unit;
        }
        static double SiderealAngle(V sun,double hour)=>Math.Atan2(sun.Y,sun.X)+(hour-12)*Math.PI/12;
        static V Local(V p,double latitude,double angle)
        {double lat=latitude*Math.PI/180,c=Math.Cos(angle),s=Math.Sin(angle);return new V(-s*p.X+c*p.Y,Math.Cos(lat)*(c*p.X+s*p.Y)+Math.Sin(lat)*p.Z,-Math.Sin(lat)*(c*p.X+s*p.Y)+Math.Cos(lat)*p.Z);}
        static double Smooth(double a,double b,double value){double t=Math.Max(0,Math.Min(1,(value-a)/(b-a)));return t*t*(3-2*t);}
        static V Mix(V a,V b,double t)=>a*(1-t)+b*t;
        public static PlayableSkyFrame Sample(double latitude,double hour,double year,CelestialSettings? settings=null,double? calendarDays=null,double observerAltitudeM=0,double moonDiskScale=1,double sunDiskScale=1,double horizonDipDegrees=0)
        {
            V sunEq=CelestialMechanics.SunEquatorial(year*365);double angle=SiderealAngle(sunEq,hour),lat=latitude*Math.PI/180;V sun=Local(sunEq,latitude,angle).Unit;
            double altitude=Math.Asin(sun.Y)*180/Math.PI;
            double effectiveAltitude=altitude+Math.Max(0,horizonDipDegrees);
            double daylight=Smooth(-10,12,effectiveAltitude),twilight=(1-Smooth(3,18,Math.Abs(effectiveAltitude)))*Smooth(-18,-3,effectiveAltitude);
            V right=Local(new V(1,0,0),latitude,angle),pole=Local(new V(0,0,1),latitude,angle),forward=Local(new V(0,1,0),latitude,angle);
            V sunColor=Mix(new V(1,.35,.12),new V(1,.96,.87),Smooth(0,25,altitude));
            int moons=settings?.Moons.Length??0;var bodies=new SkyBody[moons+1];bodies[0]=new SkyBody(sun,sunColor,Math.Min(10,.2666*sunDiskScale),1.45*Smooth(-1,12,effectiveAltitude));
            V observer=new V(Math.Cos(lat)*Math.Cos(angle),Math.Cos(lat)*Math.Sin(angle),Math.Sin(lat))*(6371+Math.Max(0,observerAltitudeM)/1000),moonGlow=default;
            double lux=0;
            for(int i=0;i<moons;i++)
            {
                var m=settings!.Moons[i];double days=calendarDays??year*365;V position=CelestialMechanics.ToEquatorial(CelestialMechanics.MoonEcliptic(m,days)),delta=position-observer;
                double distance=delta.Length;V direction=Local(delta.Unit,latitude,angle).Unit,light=Local((sunEq*149597870.7-position).Unit,latitude,angle).Unit;
                double cosine=Math.Max(-1,Math.Min(1,V.Dot(direction*(-1),light))),alpha=Math.Acos(cosine),phase=(1+cosine)*.5;
                double lambert=(Math.Sin(alpha)+(Math.PI-alpha)*cosine)/Math.PI;
                // Display magnification never changes the orbit, phase or light.
                double irradiance=.25*Math.Pow(m.RadiusKm/1737.4,2)*Math.Pow(384400/distance,2)*(m.Albedo/.12)*lambert*Smooth(0,.12,direction.Y+Math.Sin(horizonDipDegrees*Math.PI/180));
                lux+=irradiance*(.2126*m.Tint.X+.7152*m.Tint.Y+.0722*m.Tint.Z);
                double renderLight=Math.Min(1.45,irradiance*.08)*(1-.98*daylight);moonGlow+=m.Tint*renderLight;
                bodies[i+1]=new SkyBody(direction,m.Tint,Math.Min(60,Math.Asin(m.RadiusKm/distance)*180/Math.PI*moonDiskScale),renderLight,light,1+(int)m.Surface,m.Name,phase,CelestialMechanics.PhaseCycle(m,days),distance,i);
            }
            Array.Sort(bodies,1,moons,System.Collections.Generic.Comparer<SkyBody>.Create((a,b)=>b.DistanceKm.CompareTo(a.DistanceKm)));
            double stellar=settings?.Stars==StellarEnvironment.DenseGalacticField?.012:settings?.Stars==StellarEnvironment.StarCluster?.022:.001;
            double night=1-daylight,starVisibility=(1-Smooth(-16,-3,effectiveAltitude))/(1+lux*.9);
            return new PlayableSkyFrame{
                Bodies=bodies,SunAltitudeDegrees=altitude,Daylight=daylight,Twilight=twilight,NightIlluminanceLux=lux+stellar,StellarGlow=stellar,GalacticGlow=settings?.Stars==StellarEnvironment.DenseGalacticField?7:settings?.Stars==StellarEnvironment.StarCluster?2:1,ObserverAltitudeM=observerAltitudeM,NightAirGlow=(new V(moonGlow.X*.35,moonGlow.Y*.55,moonGlow.Z)*.025+new V(.3,.38,.55)*stellar*.02)*night,
                StarVisibility=starVisibility,
                Zenith=Mix(new V(.003,.006,.019),new V(.10,.30,.63),daylight),
                Horizon=Mix(Mix(new V(.012,.018,.038),new V(.66,.78,.87),daylight),new V(.69,.37,.24),twilight*.48),
                Ambient=Mix(new V(.008,.011,.022)+new V(.7,.8,1)*stellar*night,new V(.10,.13,.18),daylight)+moonGlow*.35,StarRight=right,StarUp=pole,StarForward=forward};
        }
        public static string Season(double year)
        {
            double phase=CelestialMechanics.Fraction(year-.218)*4;int quarter=(int)phase;double progress=(phase-quarter)*100;
            string[] seasons={"Northern spring","Northern summer","Northern autumn","Northern winter"},from={"vernal equinox","summer solstice","autumnal equinox","winter solstice"};
            return seasons[quarter]+" · "+progress.ToString("F1",System.Globalization.CultureInfo.InvariantCulture)+"% from "+from[quarter]+" to "+from[(quarter+1)%4];
        }
        public static string PhaseName(double cycle)=>cycle<.025||cycle>.975?"new":cycle<.225?"waxing crescent":cycle<.275?"first quarter":cycle<.475?"waxing gibbous":cycle<.525?"full":cycle<.725?"waning gibbous":cycle<.775?"last quarter":"waning crescent";
    }
}
