using System;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    Material skyMaterial;Texture2D starAtlas;bool ownsStarAtlas=true;
    public void ConfigureStartingStars(Texture2D atlas,int seed,StellarEnvironment environment)
    {if(atlas==null)return;starAtlas=atlas;starSeed=seed;starEnvironment=environment;ownsStarAtlas=false;}
    Vector4 fogSkyZenith,fogSkyHorizon,fogSkyGlow;
    CelestialSettings skyConfig;int starSeed=-1;StellarEnvironment starEnvironment;
    readonly System.Collections.Generic.List<Light> suspendedSkyLights=new System.Collections.Generic.List<Light>();
    readonly Vector4[] skyDirections=new Vector4[8],skyColors=new Vector4[8],skyParameters=new Vector4[8];
    readonly Vector4[] skyLightDirections=new Vector4[8],secondaryDirections=new Vector4[4],secondaryColors=new Vector4[4];
    double skyYear,skyHour=9;
    bool skyPoseReady,sunPoseWritten;int sunPrimary=-1;
    float sunBaseIntensity;
    readonly SunShadowMotion sunShadowMotion=new SunShadowMotion();
    V sunObserverPosition,sunObserverLook;bool sunObserverReady;double sunObserverActiveUntil;int sunMotionBody=int.MinValue;
    public bool SunShadowsHeld {get;private set;}
    int skyDirectionCount;
    public PlayableSkyFrame SkyFrame {get;private set;}
    void InitializeSky()
    {
        var initialization=WorldGenPerformance.TraceEnabled?System.Diagnostics.Stopwatch.StartNew():null;
        // URP falls back to another directional light when the selected sun
        // reaches zero intensity. Preserve/restore these lights, not the night.
        foreach(var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if(light!=localSun&&light.enabled&&light.type==LightType.Directional){suspendedSkyLights.Add(light);light.enabled=false;}
        var shader=Resources.Load<Shader>("WorldGenSky");if(shader==null||!shader.isSupported)throw new InvalidOperationException("Playable sky shader unavailable.");
        skyConfig=playState?.Settings.Sky??CelestialSettings.Preset("No moons");skyMaterial=new Material(shader);RefreshStarAtlas(true);
        // A newly created material has zero sky uniforms until the clock's first
        // environment update. Keep its first render valid during asynchronous entry.
        var initialPosition=frame==null?startingPoint:Position;
        double initialHour=frame==null?(playState?.SolarHour??skyHour):LocalSolarHour;
        var initial=PlayableSky.Sample(Math.Asin(initialPosition.Z)*180/Math.PI,initialHour,skyYear,skyConfig);
        skyMaterial.SetVector("_Zenith",new Color((float)initial.Zenith.X,(float)initial.Zenith.Y,(float)initial.Zenith.Z));
        skyMaterial.SetVector("_Horizon",new Color((float)initial.Horizon.X,(float)initial.Horizon.Y,(float)initial.Horizon.Z));
        skyMaterial.SetVector("_LocalUp",Vector3.up);skyMaterial.SetFloat("_AirDensity",1);skyMaterial.SetFloat("_Daylight",(float)initial.Daylight);
        double atlasMs=initialization?.Elapsed.TotalMilliseconds??0;
        view.gameObject.AddComponent<Skybox>().material=skyMaterial;view.clearFlags=CameraClearFlags.Skybox;InitializeWeather();
        if(initialization!=null)Debug.Log("ENTRY sky initialization stars="+atlasMs.ToString("F1")+" weather="+(initialization.Elapsed.TotalMilliseconds-atlasMs).ToString("F1")+"ms");
    }
    void RefreshStarAtlas(bool bind=false)
    {
        int seed=StellarField.Seed(sourceWorld?.Recipe.Seed??0,skyConfig.Seed);
        bool ready=starAtlas!=null&&seed==starSeed&&starEnvironment==skyConfig.Stars;
        if(ready&&!bind)return;
        if(!ready){if(starAtlas!=null&&ownsStarAtlas)Destroy(starAtlas);starSeed=seed;starEnvironment=skyConfig.Stars;starAtlas=CreateStarAtlas(BuildStarPixels(seed,skyConfig.Stars));ownsStarAtlas=true;}
        skyMaterial.SetTexture("_Stars",starAtlas);
        var pole=StellarField.Pole(seed);skyMaterial.SetVector("_GalaxyPole",new Vector4((float)pole.X,(float)pole.Y,(float)pole.Z,0));skyMaterial.SetFloat("_FieldSeed",seed%4096);
    }
    public static Color32[] BuildStarPixels(int seed,StellarEnvironment environment)
    {
        const int width=4096,height=2048;var pixels=new Color32[width*height];
        for(int i=0;i<StellarField.Count(environment);i++)
        {
            var rng=new Rng(seed,"stellar-light-1",i);var direction=StellarField.Direction(seed,i,environment);double u=Math.Atan2(direction.X,direction.Z)/(2*Math.PI)+.5,v=Math.Asin(direction.Y)/Math.PI+.5;
            double brightness=.015+.985*Math.Pow(rng.Unit(),8),size=.3+brightness*.35,tint=rng.Unit();
            var spectral=PlayableSky.StarColour(tint);var color=new Color((float)spectral.X,(float)spectral.Y,(float)spectral.Z);
            double x=u*width,y=v*height,stretch=1/Math.Max(.17,Math.Sin(v*Math.PI));
            int rx=(int)Math.Ceiling(size*stretch*2),ry=(int)Math.Ceiling(size*2);
            for(int dy=-ry;dy<=ry;dy++)for(int dx=-rx;dx<=rx;dx++)
            {
                int yy=(int)y+dy;if(yy<0||yy>=height)continue;int xx=((int)x+dx+width)%width;
                double a=(dx+.5-(x-Math.Floor(x)))/stretch,b=dy+.5-(y-Math.Floor(y));
                float light=(float)(brightness*Math.Exp(-(a*a+b*b)/(size*size)));
                int at=yy*width+xx;var old=pixels[at];pixels[at]=new Color32((byte)Math.Min(255,old.r+light*color.r*255),(byte)Math.Min(255,old.g+light*color.g*255),(byte)Math.Min(255,old.b+light*color.b*255),255);
            }
        }
        return pixels;
    }
    public static Texture2D CreateStarAtlas(Color32[] pixels)
    {
        var texture=new Texture2D(4096,2048,TextureFormat.RGBA32,true,true){wrapModeU=TextureWrapMode.Repeat,wrapModeV=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=2};
        texture.SetPixels32(pixels);texture.Apply(true,true);return texture;
    }
    public void SetDaylight(double solarHour,double seasonalYear)
    {
        // Clock inputs advance every frame; only the expensive environment work
        // below is throttled. No sampled-pose interpolation/history remains.
        skyHour=solarHour;skyYear=seasonalYear;
        if(localSun==null||Time.realtimeSinceStartupAsDouble<nextDaylightAt)return;nextDaylightAt=Time.realtimeSinceStartupAsDouble+.1;
        long traceStarted=WorldGenPerformance.TraceBegin();try{SetDaylightBody(solarHour,seasonalYear);}finally{WorldGenPerformance.TraceEnd(7,traceStarted);}
    }
    void SetDaylightBody(double solarHour,double seasonalYear)
    {
        skyYear=seasonalYear;skyConfig=playState?.Settings.Sky??skyConfig;RefreshStarAtlas();
        double actualRadius=frame.RadiusM+frame.AltitudeM+motion.Y,altitude=Math.Sqrt(actualRadius*actualRadius+motion.X*motion.X+motion.Z*motion.Z)-frame.RadiusM;
        var appearance=playState?.Settings;
        UpdateLocalWeather(seasonalYear*365,altitude);
        double dip=Math.Acos(frame.RadiusM/(frame.RadiusM+Math.Max(0,altitude)))*180/Math.PI;
        SkyFrame=PlayableSky.Sample(Math.Asin(Position.Z)*180/Math.PI,solarHour,seasonalYear,skyConfig,seasonalYear*365,altitude,appearance?.MoonVisualExaggeration??3,appearance?.SunVisualExaggeration??3,dip);var sampled=SkyFrame;
        int primary=0;for(int i=1;i<sampled.Bodies.Length;i++)if(sampled.Bodies[i].Illuminance>sampled.Bodies[primary].Illuminance)primary=i;
        var body=sampled.Bodies[primary];
        var at=Position;V east=V.Cross(Math.Abs(at.Z)>.999999?new V(0,1,0):new V(0,0,1),at).Unit,north=V.Cross(at,east).Unit;
        Vector3 Vector(V value){var planet=east*value.X+at*value.Y+north*value.Z;return new Vector3((float)V.Dot(planet,frame.East),(float)V.Dot(planet,frame.Origin),(float)V.Dot(planet,frame.North));}
        Color ColorOf(V value)=>new Color((float)value.X,(float)value.Y,(float)value.Z);
        sunPrimary=primary;
        float cloudLight=weatherScreen==null?1:Mathf.Lerp(1,.3f,(float)CurrentWeather.CloudCover);
        // Redistribute daytime illumination toward diffuse sky fill. Night/moon
        // illumination is unchanged; this is independent of foliage shadow mode.
        float day=(float)sampled.Daylight;
        var ambient=sampled.Ambient*(1+.7*day);
        Shader.SetGlobalFloat("_WorldGenCanopyAmbientDay",day);
        if(!TerrainDiagnostics.FreezeSun||!sunPoseWritten){localSun.color=ColorOf(body.Color);sunBaseIntensity=(float)body.Illuminance*cloudLight*Mathf.Lerp(1,.9f,day);localSun.intensity=sunBaseIntensity;}
        ConfigureWeatherScreen(sampled,Vector(sampled.Bodies[0].Direction),ColorOf(sampled.Bodies[0].Color));
        skyMaterial.SetVector("_Zenith",ColorOf(sampled.Zenith));skyMaterial.SetVector("_Horizon",ColorOf(sampled.Horizon));
        // Already-linear illumination, matching terrain's bakedGI/grass ambient.
        // One scene upload at 10Hz; never rewrite resident tile materials.
        Shader.SetGlobalVector("_WorldGenSkyReflection",new Vector4((float)ambient.X,(float)ambient.Y,(float)ambient.Z,1));
        skyMaterial.SetVector("_LocalUp",Vector(new V(0,1,0)));
        skyMaterial.SetVector("_NightAirGlow",ColorOf(sampled.NightAirGlow));skyMaterial.SetFloat("_AirDensity",(float)Math.Exp(-Math.Max(0,altitude)/8000));skyMaterial.SetFloat("_AerosolHaze",(float)skyConfig.Haze);
        skyMaterial.SetVector("_StarRight",Vector(sampled.StarRight));skyMaterial.SetVector("_StarUp",Vector(sampled.StarUp));skyMaterial.SetVector("_StarForward",Vector(sampled.StarForward));
        skyMaterial.SetFloat("_StarVisibility",(float)sampled.StarVisibility);skyMaterial.SetFloat("_Daylight",(float)sampled.Daylight);skyMaterial.SetFloat("_Twilight",(float)sampled.Twilight);skyMaterial.SetFloat("_GalacticGlow",(float)sampled.GalacticGlow);skyMaterial.SetFloat("_StellarGlow",(float)sampled.StellarGlow);
        var aurora=PlayableSky.Aurora(sourceWorld?.Recipe.Seed??0,at,seasonalYear*365,sampled.StarVisibility);
        V magnetic=aurora.MagneticPole;
        skyMaterial.SetVector("_AuroraPole",new Vector4((float)V.Dot(magnetic,frame.East),(float)V.Dot(magnetic,frame.Origin),(float)V.Dot(magnetic,frame.North),0));
        var observerUp=Vector(new V(0,1,0));
        skyMaterial.SetVector("_AuroraObserver",new Vector4(observerUp.x,observerUp.y,observerUp.z,(float)((sourceWorld?.Recipe.RadiusKm??6371)*1000d)));
        skyMaterial.SetVector("_AuroraState",new Vector4((float)aurora.Strength,(float)aurora.OvalLatitudeRadians,(float)aurora.OvalWidthRadians,(float)aurora.Phase));
        skyMaterial.SetFloat("_SkyEffectsTime",(float)aurora.Phase);skyMaterial.SetFloat("_SkyEffectsQuality",WeatherVideoOptions.Current.SkyEffects);
        // Local rain is only a first approximation to rain ahead of the observer.
        // The weather compositor can replace this with its sampled rain/sun access.
        double sunAccess=1-Math.Pow(D.Clamp(CurrentWeather.CloudCover),4);
        if(weatherScreen!=null)weatherScreen.RainbowPotential=(float)PlayableSky.RainbowVisibility(sampled.SunAltitudeDegrees,1,sunAccess);
        // The weather compositor colours actual rain in front of its clouds.
        // A bow painted into the skybox would disappear behind that same rain.
        Color RenderColour(V value){var c=ColorOf(value);return QualitySettings.activeColorSpace==ColorSpace.Linear?c.linear:c;}
        fogSkyZenith=RenderColour(sampled.Zenith);fogSkyHorizon=RenderColour(sampled.Horizon);fogSkyHorizon.w=1;
        fogSkyGlow=ColorOf(sampled.NightAirGlow);fogSkyGlow.w=(float)Math.Exp(-Math.Max(0,altitude)/8000);
        int count=Math.Min(8,sampled.Bodies.Length),secondary=0;for(int i=0;i<count;i++){var b=sampled.Bodies[i];skyDirections[i]=Vector(b.Direction);skyColors[i]=ColorOf(b.Color)*(b.MoonIndex<0?1:(float)(skyConfig.Moons[b.MoonIndex].Albedo/.12));skyLightDirections[i]=Vector(b.LightDirection);skyParameters[i]=new Vector4((float)(b.AngularRadiusDegrees*Math.PI/180),b.Surface,(b.MoonIndex+1)*79+starSeed%4096,(float)b.IlluminatedFraction);
            if(i!=primary&&secondary<4){secondaryDirections[secondary]=Vector(b.Direction);secondaryColors[secondary++]=ColorOf(b.Color)*(float)b.Illuminance;}}
        skyDirectionCount=count;skyMaterial.SetInt("_BodyCount",count);skyMaterial.SetVectorArray("_BodyColors",skyColors);skyMaterial.SetVectorArray("_BodyParameters",skyParameters);
        skyMaterial.SetVectorArray("_BodyLightDirections",skyLightDirections);
        void MaterialLight(Material material){if(material.HasProperty("_FogColor"))material.SetVector("_FogColor",ColorOf(sampled.Horizon));if(material.HasProperty("_AmbientTint"))material.SetVector("_AmbientTint",ColorOf(ambient));if(material.HasProperty("_Daylight"))material.SetFloat("_Daylight",day);
            material.SetVector("_AirGeometry",new Vector4((float)frame.RadiusM,(float)frame.AltitudeM,(float)originX,(float)originZ));material.SetFloat("_AirObserverM",(float)altitude);material.SetFloat("_AirHaze",(float)skyConfig.Haze);material.SetInt("_SecondaryLightCount",secondary);material.SetVectorArray("_SecondaryDirections",secondaryDirections);material.SetVectorArray("_SecondaryColors",secondaryColors);}
        MaterialLight(landMaterial);MaterialLight(waterMaterial);foreach(var material in legacyVegetationScene)if(material!=null)MaterialLight(material);
        terrainSecondaryCount=secondary;PublishTerrainScene();
        skyPoseReady=true;
        UpdateSunPresentation();
    }
    void UpdateSunPresentation()
    {
        if(!skyPoseReady||localSun==null||skyMaterial==null||SkyFrame==null)return;
        var at=Position;double latitude=Math.Asin(at.Z)*180/Math.PI;
        double now=Time.realtimeSinceStartupAsDouble;var forward=view.transform.forward;
        V look=frame.East*forward.x+frame.Origin*forward.y+frame.North*forward.z;
        if(!sunObserverReady){sunObserverPosition=at;sunObserverLook=look;sunObserverReady=true;}
        if((at-sunObserverPosition).Length*frame.RadiusM>.1||V.Dot(look,sunObserverLook)<.999961923)
        {sunObserverPosition=at;sunObserverLook=look;sunObserverActiveUntil=now+.25;}
        bool observerMoving=now<sunObserverActiveUntil;
        double radius=frame.RadiusM+frame.AltitudeM+motion.Y;
        double altitude=Math.Sqrt(radius*radius+motion.X*motion.X+motion.Z*motion.Z)-frame.RadiusM;
        V east=V.Cross(Math.Abs(at.Z)>.999999?new V(0,1,0):new V(0,0,1),at).Unit,north=V.Cross(at,east).Unit;
        for(int i=0;i<skyDirectionCount;i++)
        {
            int moon=SkyFrame.Bodies[i].MoonIndex;
            V direction=moon<0?PlayableSky.SunDirection(latitude,skyHour,skyYear):PlayableSky.MoonDirection(latitude,skyHour,skyYear,skyConfig.Moons[moon],altitude);
            V planet=east*direction.X+at*direction.Y+north*direction.Z;
            var local=new Vector3((float)V.Dot(planet,frame.East),(float)V.Dot(planet,frame.Origin),(float)V.Dot(planet,frame.North));
            if(i==sunPrimary&&(!TerrainDiagnostics.FreezeSun||!sunPoseWritten))
            {
                bool enabled=TerrainVideoOptions.SteadyDaylightShadows&&moon<0&&direction.Y>0;
                localSun.intensity=sunBaseIntensity*(TerrainVideoOptions.DawnDuskShadowBudget&&moon<0?(float)VegetationShadowBudget.DirectSunlight(direction.Y):1);
                bool hold=direction.Y>Math.Sin(12*Math.PI/180);
                planet=sunShadowMotion.Step(planet,now,observerMoving,hold,!enabled||!sunPoseWritten||sunMotionBody!=moon);
                sunMotionBody=moon;SunShadowsHeld=enabled&&hold&&sunShadowMotion.Holding;
                local=new Vector3((float)V.Dot(planet,frame.East),(float)V.Dot(planet,frame.Origin),(float)V.Dot(planet,frame.North));
                // Preserve roll while the direction holds/catches up, avoiding
                // a shadow-grid flip as the sun passes near the zenith.
                Vector3 lightForward=-local.normalized;
                Vector3 up=Vector3.ProjectOnPlane(localSun.transform.up,lightForward);
                if(up.sqrMagnitude<1e-6f)up=Vector3.ProjectOnPlane(Math.Abs(lightForward.y)>.9f?Vector3.forward:Vector3.up,lightForward);
                localSun.transform.rotation=Quaternion.LookRotation(lightForward,up);
                sunPoseWritten=true;
            }
            skyDirections[i]=local;
            if(moon<0&&weatherScreen!=null)weatherScreen.SunDirection=local.normalized;
        }
        skyMaterial.SetVectorArray("_BodyDirections",skyDirections);
    }
    void DisposeSky(){Shader.SetGlobalVector("_WorldGenSkyReflection",Vector4.zero);foreach(var light in suspendedSkyLights)if(light!=null)light.enabled=true;suspendedSkyLights.Clear();if(skyMaterial!=null)Destroy(skyMaterial);if(starAtlas!=null&&ownsStarAtlas)Destroy(starAtlas);}
}
