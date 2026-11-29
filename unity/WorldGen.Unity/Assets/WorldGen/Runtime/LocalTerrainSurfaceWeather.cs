using System;
using System.Threading.Tasks;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    const double SnowElevationStep=750;
    sealed class LocalSurfaceWeather
    {
        public WeatherSurfaceEstimate Surface;
        public SeasonalVegetation Season;
        public readonly float[] Depth=new float[8];
        public V Position;public double Days,BaseElevation;public float MaximumDepth;
    }
    Task<LocalSurfaceWeather> surfaceWeatherTask;
    LocalSurfaceWeather localSurfaceWeather;
    double nextSurfaceWeatherAt;
    double nextDustSoilAt;float dustSoil;
    public SeasonalVegetation SeasonalState {get;private set;}=new SeasonalVegetation(1,0,0,0,0,1,0);
    WeatherSurfaceEstimate? testSurfaceWeatherOverride;
    public WeatherSurfaceEstimate? TestSurfaceWeatherOverride
    {
        get=>testSurfaceWeatherOverride;
        set{testSurfaceWeatherOverride=value;groundMemoFrame=null;huntingTracksDirty=true;}
    }
    public SeasonalVegetation? TestSeasonalOverride {get;set;}
    WeatherSurfaceEstimate RetainedWeatherSurface=>TestSurfaceWeatherOverride??localSurfaceWeather?.Surface??default;

    void UpdateSurfaceWeather()
    {
        if(worldWeather==null||weatherProvider==null||frame==null)return;
        if(surfaceWeatherTask!=null&&surfaceWeatherTask.IsCompleted)
        {
            if(surfaceWeatherTask.IsCompletedSuccessfully)
            {
                var value=surfaceWeatherTask.Result;
                if((value.Position-Position).Length*frame.RadiusM<2500)
                {localSurfaceWeather=value;groundMemoFrame=null;huntingTracksDirty=true;}
            }
            else if(surfaceWeatherTask.Exception!=null)Debug.LogException(surfaceWeatherTask.Exception.GetBaseException());
            surfaceWeatherTask=null;
        }
        double now=Time.realtimeSinceStartupAsDouble;
        if(surfaceWeatherTask==null&&now>=nextSurfaceWeatherAt&&
           (localSurfaceWeather==null||Math.Abs(weatherDays-localSurfaceWeather.Days)>.02||(Position-localSurfaceWeather.Position).Length*frame.RadiusM>500))
        {
            nextSurfaceWeatherAt=now+1;
            var weather=worldWeather;var point=Position;double days=weatherDays,ground=profileElevation;
            // Eight elevation bands amortized off the render thread. No daily
            // updates, terrain survey or planet-wide surface-state cache.
            surfaceWeatherTask=Task.Run(()=>{
                var node=weather.AtPosition(point,ground);
                var value=new LocalSurfaceWeather{Position=point,Days=days,BaseElevation=ground-2*SnowElevationStep,
                    Surface=node.SurfaceAt(days),Season=node.SeasonalAt(days)};
                for(int i=0;i<8;i++){value.Depth[i]=(float)(i==2?value.Surface.SnowDepthM:weather.AtPosition(point,value.BaseElevation+i*SnowElevationStep).SurfaceAt(days).SnowDepthM);value.MaximumDepth=Math.Max(value.MaximumDepth,value.Depth[i]);}
                return value;
            });
        }
        SeasonalState=TestSeasonalOverride??localSurfaceWeather?.Season??SeasonalState;
        var surface=RetainedWeatherSurface;bool enabled=WeatherVideoOptions.Current.SurfaceWeather;
        Shader.SetGlobalVector("_WorldGenSeason",new Vector4((float)SeasonalState.LeafAmount,(float)SeasonalState.Autumn,(float)SeasonalState.LeafFall,(float)SeasonalState.GrassDormancy));
        Shader.SetGlobalFloat("_WorldGenSeasonDryness",(float)SeasonalState.Dryness);
        Shader.SetGlobalVector("_WorldGenSurfaceWeather",enabled?new Vector4((float)surface.SurfaceWetness,(float)surface.SnowCover,(float)surface.FrozenFraction,(float)surface.PuddlePotential):Vector4.zero);
        float Depth(int i)=>TestSurfaceWeatherOverride.HasValue?(float)surface.SnowDepthM:localSurfaceWeather?.Depth[i]??0;
        Shader.SetGlobalVector("_WorldGenSnowProfileA",new Vector4(Depth(0),Depth(1),Depth(2),Depth(3)));
        Shader.SetGlobalVector("_WorldGenSnowProfileB",new Vector4(Depth(4),Depth(5),Depth(6),Depth(7)));
        Shader.SetGlobalVector("_WorldGenSnowDatum",new Vector4((float)(localSurfaceWeather?.BaseElevation??0),(float)SnowElevationStep,enabled?1:0,TestSurfaceWeatherOverride.HasValue?(float)surface.SnowDepthM:localSurfaceWeather?.MaximumDepth??0));
        Shader.SetGlobalVector("_WorldGenWeatherDatum",new Vector4((float)frame.AltitudeM,(float)(.5/frame.RadiusM),(float)originX,(float)originZ));
        if(now>=nextDustSoilAt)
        {
            nextDustSoilAt=now+1;var soil=walkingPatch.Sample(Position);
            dustSoil=soil.Underwater?0:(float)((soil.Ground.Sand+soil.Ground.Silt)*Math.Max(0,1-soil.Cover.Coverage));
        }
        float dry=1-(float)surface.SurfaceWetness;
        weatherScreen.Dust=WeatherControl.Mode=="sandstorm"?1:dustSoil*dry*dry*Mathf.SmoothStep(0,1,Mathf.InverseLerp(9,22,(float)CurrentWindMps.Length));
    }
    double SurfaceSnowDepth(double elevation)
    {
        if(!WeatherVideoOptions.Current.SurfaceWeather)return 0;
        if(TestSurfaceWeatherOverride.HasValue)return TestSurfaceWeatherOverride.Value.SnowDepthM;
        if(localSurfaceWeather==null)return 0;
        double t=Math.Max(0,Math.Min(7,(elevation-localSurfaceWeather.BaseElevation)/SnowElevationStep));int a=Math.Min(6,(int)t);
        return localSurfaceWeather.Depth[a]+(localSurfaceWeather.Depth[a+1]-localSurfaceWeather.Depth[a])*(t-a);
    }
    double SnowSupportOffset(double x,double z,double bare)
    {
        double elevation=bare+frame.AltitudeM+(x*x+z*z)*.5/frame.RadiusM;
        double depth=SurfaceSnowDepth(elevation);if(depth<.001||walkingPatch==null)return 0;
        var at=frame.Position(x,z);var geometry=walkingPatch.Geometry(at);if(geometry.Underwater)return 0;
        var normal=(at-walkingPatch.SurfaceGradient(at,geometry.WaterSurfaceM,geometry.PreWaterElevationM)).Unit;
        double up=V.Dot(normal,frame.Origin),t=Math.Max(0,Math.Min(1,(up-.36)/.48));
        return depth*t*t*(3-2*t)*SnowShelterExposure(x,z,bare);
    }
    void ResetSurfaceWeather(){localSurfaceWeather=null;nextSurfaceWeatherAt=0;groundMemoFrame=null;}
    void DisposeSurfaceWeather()
    {
        DisposeSnowShelters();
        Shader.SetGlobalVector("_WorldGenSurfaceWeather",Vector4.zero);Shader.SetGlobalVector("_WorldGenSnowDatum",Vector4.zero);
        Shader.SetGlobalVector("_WorldGenSeason",new Vector4(1,0,0,0));Shader.SetGlobalFloat("_WorldGenSeasonDryness",0);
    }
    public void PerformanceSeasonWeather(string kind)
    {
        bool snow=kind=="snow";var options=WeatherVideoOptions.Current;
        options.SurfaceWeather=true;options.Particles=1;options.Clouds=1;options.SkyEffects=1;TerrainDiagnostics.NoWeather=false;
        TestSurfaceWeatherOverride=snow?new WeatherSurfaceEstimate(300,0,.6,0,250,.25,1,0,0):new WeatherSurfaceEstimate(0,70,.95,20,100,.98,0,0,.8);
        TestSeasonalOverride=snow?new SeasonalVegetation(.04,0,0,1,1,0,0):new SeasonalVegetation(1,0,0,0,0,1,0);
        TestWeatherOverride=new WeatherFrame(snow?-8:18,.8,snow?0:20,0,snow?0:1,0,profileElevation+1400,2200,8500,4,1,8,0);
        TestAnimateWeather=true;PerformancePose();
        nextDaylightAt=0;SetDaylight(LocalSolarHour,skyYear);UpdateSurfaceWeather();
    }
    public string PerformanceSeasonWeatherProof(int drawsBefore)
    {
        double above=view.transform.position.y-SurfaceGround(view.transform.position.x+originX,view.transform.position.z+originZ);
        double motorAbove=motion.Y-SurfaceGround(motion.X,motion.Z);
        bool snow=RetainedWeatherSurface.SnowDepthM>1;
        string receipt="motorAboveSurface="+motorAbove+" cameraAboveSurface="+above+" snowDepth="+RetainedWeatherSurface.SnowDepthM+" shaderSnow="+Shader.GetGlobalVector("_WorldGenSnowDatum").w+" rain="+CurrentWeather.RainMmPerHour+" cloud="+CurrentWeather.CloudCover+" particles="+WeatherParticleCount+" renderedWeatherFrames="+(weatherScreen.DrawCount-drawsBefore);
        // The motor uses the standard eye datum. The rendered human's actual
        // eye calibration adds its own offset, just as it does in normal play.
        if(Math.Abs(motorAbove-TerrainMotion.EyeHeightM)>.03||above<1||above>2.5||weatherScreen.DrawCount<=drawsBefore||
            (snow?Shader.GetGlobalVector("_WorldGenSnowDatum").w<1:CurrentWeather.RainMmPerHour<19||CurrentWeather.CloudCover<.99||WeatherParticleCount==0))
            throw new InvalidOperationException("Weather benchmark camera, rendered weather or actual surface fixture is invalid: "+receipt);
        return "PASS "+receipt;
    }
}
