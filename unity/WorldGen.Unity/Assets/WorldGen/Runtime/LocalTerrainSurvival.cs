using System;
using System.Globalization;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    PlaySession transientPlayer;
    double survivalEnvironmentAt;
    SurvivalEnvironment survivalEnvironment;
    bool survivalSprinting;
    double survivalMovementSpeed;
    UnityEngine.Canvas survivalHudCanvas;
    SurvivalHudView survivalHud;
    Vector2 hudScreenSize;Rect hudSafeArea;
    PlaySession PlayerRules=>playState??(transientPlayer??(transientPlayer=new PlaySession()));
    public GameMode Mode=>PlayerRules.Mode;
    public PlayerSurvival Vitals=>PlayerRules.Survival??(PlayerRules.Survival=new PlayerSurvival());
    public bool UnlimitedResources=>GameModeRules.UnlimitedResources(Mode);
    bool SurvivalActive=>GameModeRules.HasSurvivalNeeds(Mode);
    bool Spectating=>Mode==GameMode.Spectator;
    public double FeltTemperatureC=>SurvivalRules.FeelsLike(survivalEnvironment,Vitals.Wetness,survivalMovementSpeed);
    void ApplyPlayerMode()
    {
        if(Mode==GameMode.Creative&&humanPlayer!=null)ClearHumanBlood(humanPlayer);
        motion.NoClip=GameModeRules.NoClip(Mode);
        if(Spectating)motion.Flying=true;
        else if(SurvivalActive)motion.Flying=false;
        if(Ready&&!Spectating&&!caveRestorePending)
        {
            double floor=PlayerSpaceGround(motion.X,motion.Z)+TerrainMotion.EyeHeightM;
            if(motion.Y<floor)motion.Y=floor;
            motion.Grounded=!motion.Flying&&motion.Y<=floor+.01;
        }
        if(humanPlayer!=null)humanPlayer.Root.SetActive(GameModeRules.HasBody(Mode));
        survivalEnvironmentAt=0;motion.VerticalSpeed=0;
    }
    PlayCommandResult ExecuteGameMode(string[] words)
    {
        const string usage="Usage: /gamemode survival | creative | spectator";
        if(words.Length==1)
        {
            var s=Vitals;string Number(double n)=>n.ToString("F1",CultureInfo.InvariantCulture);
            return new PlayCommandResult(true,"Game mode: "+Mode.ToString().ToLowerInvariant()+".",
                "Health "+Number(s.Health)+"; stamina "+Number(s.Stamina)+"; energy "+Number(s.Energy)+"; hunger "+Number(s.Hunger)+"; thirst "+Number(s.Thirst)+"; feels "+Number(FeltTemperatureC)+" C; body "+Number(s.CoreTemperatureC)+" C"+(s.Dead?"; dead: "+s.DeathCause:s.Unconscious?"; unconscious":""),usage);
        }
        if(words.Length!=2||!SurvivalRules.TryMode(words[1],out var mode))return new PlayCommandResult(false,usage);
        PlayerRules.Mode=mode;
        if(mode==GameMode.Creative)Vitals.Restore();
        if(!DeathVisible&&deathPresented)ClearPlayerDeath();
        ApplyPlayerMode();if(Ready)UpdateCamera();
        return new PlayCommandResult(true,"Game mode: "+mode.ToString().ToLowerInvariant()+".");
    }
    double PlayerEffortSpeedScale(bool sprinting,bool walking)
    {
        if(!SurvivalActive)return 1;
        double requested=sprinting?TerrainMotion.RunSpeedMps:walking?TerrainMotion.WalkSpeedMps:TerrainMotion.JogSpeedMps;
        return Vitals.MovementScale*Math.Min(1,TerrainMotion.RunSpeedMps*Vitals.SprintPower/requested);
    }
    void UpdatePlayerSurvival(double dx,double dz)
    {
        if(respawnWaiting){if(!CenterReady)return;respawnWaiting=false;}
        if(!SurvivalActive||paused||mapOpen||ecologyOpen||CommandChatStopped||!Ready)return;
        double dt=Math.Max(0,Math.Min(.25,Time.unscaledDeltaTime));
        if(weatherProvider==null||dt<=0)return;
        if(Time.unscaledTimeAsDouble>=survivalEnvironmentAt)
        {
            survivalEnvironmentAt=Time.unscaledTimeAsDouble+.5;
            // Ground refreshes the indexed walking patch after relocation or
            // fast movement. Sampling the previous patch first can throw before
            // the ordinary refresh has a chance to run.
            double feetAboveGround=motion.Y-TerrainMotion.EyeHeightM-Ground(motion.X,motion.Z);
            var at=Position;var sample=walkingPatch.Sample(at);
            // Ecology, not shadow/vegetation quality settings, determines shelter.
            double canopy=TreeFlora.CanopyShade(sample.Forest,at,terrain.SourceSeed,terrain.RadiusM*HorizontalScale);
            double water=sample.WaterSurfaceM;
            if(sample.Underwater&&double.IsNaN(water)&&sourceWorld.Hydrology.OceanConnected[sample.Cell])water=0;
            double daylight=SkyFrame?.Daylight??0;
            survivalEnvironment=new SurvivalEnvironment{
                AirTemperatureC=CurrentWeather.TemperatureC,Humidity=CurrentWeather.Humidity,
                WindMps=Math.Sqrt(CurrentWeather.WindEastMps*CurrentWeather.WindEastMps+CurrentWeather.WindNorthMps*CurrentWeather.WindNorthMps)*(1-canopy*.65),
                RainMmPerHour=CurrentWeather.RainMmPerHour*(1-canopy*.75),
                Sunlight=daylight*(1-CurrentWeather.CloudCover*.85)*(1-canopy*.8),
                Immersed=!PlayerInCave()&&!double.IsNaN(water)&&water-(sample.ElevationM+feetAboveGround)>.6};
            var campShelter=PlayerCampProtection();survivalEnvironment.WindMps*=1-campShelter.Wind;survivalEnvironment.RainMmPerHour*=1-campShelter.Rain;survivalEnvironment.Sunlight*=1-campShelter.Shade;
        }
        survivalEnvironment.LocalHour=LocalSolarHour;survivalEnvironment.RadiantHeatC=CampWarmth();survivalEnvironment.Sleeping=campSleeping;survivalEnvironment.SleepComfort=CampRules.BedComfort(sleepingBed);
        survivalEnvironment.EffortLoad=Inventory.LoadEffort;
        survivalEnvironment.Swimming=motion.Swimming;survivalEnvironment.SwimEffort=motion.SwimEffort;
        double clothes=PaleolithicClothing.Insulation(Inventory),bed=campSleeping?CampRules.BedInsulation(sleepingBed):0;
        survivalEnvironment.Insulation=1-(1-clothes)*(1-bed);
        survivalEnvironment.ClothingInsulation=clothes;
        double speed=Vitals.Incapacitated||campSleeping||campResting?0:Math.Min(TerrainMotion.RunSpeedMps,Math.Sqrt(dx*dx+dz*dz)/dt);survivalMovementSpeed=speed;
        SurvivalRules.Advance(Vitals,campResting||campSleeping?LocalSceneDelta:dt,PlayerRules.Settings.RealMinutesPerDay,survivalEnvironment,speed,survivalSprinting);
        foreach(var fire in Camp.Objects)
        {
            double distance=(Position-fire.Position).Length*frame.RadiusM;if(distance>.55||fire.Kind!=CampKind.Fire||!PlayerCampSpace(fire))continue;
            TerrainHandoff.Coordinates(frame,fire.Position,out double fx,out double fz);double feetHeight=motion.Y-TerrainMotion.EyeHeightM-CampObjectFloor(fire,fx,fz);
            double burn=CampRules.ContactDamagePerSecond(fire,distance,feetHeight)+(feetHeight<1.1&&feetHeight>-.25?CopperContactDamagePerSecond(fire,distance):0);if(burn>0)PlayerDamageRules.Apply(Vitals,Mode,burn*dt,PlayerDeathCause.Fire);
        }
        if(Vitals.FoodExposures!=null)foreach(var exposure in Vitals.FoodExposures)
            if(!exposure.SymptomsNotified&&exposure.DelaySeconds<=0&&exposure.RemainingSeconds<10800){exposure.SymptomsNotified=true;InventoryFeedback("Your stomach is cramping and you feel nauseated.");}
        // Carrying load is already included in the shared exertion demand.
    }
    void UpdateSurvivalHud()
    {
        bool show=SurvivalActive&&!inventoryOpen&&!DeathVisible&&Ready&&weatherProvider!=null&&survivalEnvironmentAt>0&&!closed&&!paused&&!mapOpen&&!ecologyOpen&&!campSleeping&&!(debugOpen&&debugFull);
        if(!show){if(survivalHudCanvas!=null)survivalHudCanvas.enabled=false;return;}
        if(survivalHudCanvas==null)
        {
            var root=new GameObject("Survival HUD",typeof(RectTransform),typeof(Canvas),typeof(UnityEngine.UI.CanvasScaler));root.transform.SetParent(transform,false);root.layer=5;
            survivalHudCanvas=root.GetComponent<Canvas>();survivalHudCanvas.renderMode=RenderMode.ScreenSpaceOverlay;survivalHudCanvas.sortingOrder=5;
            var scaler=root.GetComponent<UnityEngine.UI.CanvasScaler>();scaler.uiScaleMode=UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=1;
            var group=new GameObject("Approved survival display",typeof(RectTransform),typeof(CanvasRenderer),typeof(SurvivalHudView));group.transform.SetParent(root.transform,false);group.layer=5;
            survivalHud=group.GetComponent<SurvivalHudView>();var rect=survivalHud.rectTransform;rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(1,0);rect.sizeDelta=new Vector2(256,256);
            survivalHudCanvas.enabled=false;
        }
        var size=new Vector2(Screen.width,Screen.height);var safe=Screen.safeArea;
        if(size!=hudScreenSize||safe!=hudSafeArea)
        {hudScreenSize=size;hudSafeArea=safe;float scale=Mathf.Max(.01f,Screen.height/1080f);survivalHud.rectTransform.anchoredPosition=new Vector2(-16-(Screen.width-safe.xMax)/scale,16+safe.yMin/scale);}
        var hud=SurvivalHudValues.From(Vitals,FeltTemperatureC);hud.Wind=WindHudValues.From(CurrentWeather.WindEastMps,CurrentWeather.WindNorthMps,heading);
        survivalHud.SetValues(hud,!survivalHudCanvas.enabled);survivalHudCanvas.enabled=true;
    }
}
