using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;
using WorldGen.Serialization;

public sealed partial class WorldGenRuntime
{
    // Modifier for the existing --worldgen-local-terrain-check <original.world> entry.
    // Visual fixtures only: no preferences, source climate or world history are changed.
    IEnumerator CheckSeasonsReview(string output,string hash)
    {
        AudioListener.volume=0;
        var report=new List<string>{"Visual review fixtures; process-only surface/season/weather overrides. Not natural climate evidence or an FPS benchmark."};
        File.WriteAllText(Path.Combine(output,"history-hash.txt"),world.Prehistory.Hash);
        var errors=new List<string>();
        Application.LogCallback listener=(message,trace,kind)=>{
            if(kind!=LogType.Error&&kind!=LogType.Exception)return;
            errors.Add(message);File.WriteAllText(Path.Combine(output,"failure.txt"),message+"\n"+trace);Application.Quit(1);
        };
        Application.logMessageReceived+=listener;
        var graphics=TerrainVideoOptions.Current;graphics.ViewDistanceM=1800;graphics.Quality=2;graphics.Effort=1;graphics.FullDetailTiles=1.5;TerrainVideoOptions.Revision++;
        var weather=WeatherVideoOptions.Current;int oldClouds=weather.Clouds,oldParticles=weather.Particles,oldSkyEffects=weather.SkyEffects;bool oldSurface=weather.SurfaceWeather;float oldAdaptation=weather.Adaptation;
        double oldCalendar=play.CalendarOffsetSeconds,oldSolar=play.SolarDays;
        weather.Clouds=1;weather.Particles=1;weather.SkyEffects=1;weather.SurfaceWeather=true;weather.Adaptation=0;
        QualitySettings.vSyncCount=0;Application.targetFrameRate=60;play.Settings.HorizontalScale=.1;
        var pole=PlayableSky.MagneticPole(world.Recipe.Seed);
        int cell=Enumerable.Range(0,world.ElevationM.Length)
            .Where(i=>world.ElevationM[i]>30&&world.ElevationM[i]<1100&&world.Ecology.Habitat[i].Biome==Biome.TemperateForest)
            .OrderBy(i=>Math.Abs(Math.Asin(Math.Abs(world.Surface.Cells[i].Position.Z))*180/Math.PI-45)+world.Ecology.Habitat[i].ReliefM*.008)
            .Where(i=>GroundFlora.For(world).Region(world.Ecology.Region[i]).Trees.Any(t=>t.LeafHabit==TreeLeafHabit.ColdDeciduous))
            .DefaultIfEmpty(-1).First();
        var nominated=Argument("--worldgen-seasons-site","").Split(',');
        if(nominated.Length==3||nominated.Length==1&&nominated[0].Length>0)cell=int.Parse(nominated[0],CultureInfo.InvariantCulture);
        if(cell<0||cell>=world.Surface.Cells.Length)throw new InvalidOperationException("Seasons review needs a natural temperate wooded site in this fixture.");
        var site=world.Surface.Cells[cell].Position;
        if(nominated.Length==3)
        {
            var local=new LocalTerrainFrame(site,world.Recipe.RadiusKm*1000,0,.1);
            site=local.Position(double.Parse(nominated[1],CultureInfo.InvariantCulture),double.Parse(nominated[2],CultureInfo.InvariantCulture));
        }
        bool completed=false;
        try
        {
            ExploreTerrain(site);
            double deadline=Time.realtimeSinceStartupAsDouble+120;
            while((terrainExplorer==null||!terrainExplorer.Ready||!terrainExplorer.CenterReady)&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            var e=terrainExplorer;
            if(e==null||!e.Ready||!e.CenterReady)throw new InvalidOperationException("Seasons terrain unavailable.");
            e.SetSeasonReviewMode(GameMode.Spectator);
            e.EnsureNpcAiRuntime().Config.Enabled=false;e.Pause();
            if(nominated.Length!=3)e.TestNearbyFlatGround();
            site=e.Position;TerrainMapViewport.Degrees(site,out double latitude,out double longitude);
            var east=V.Cross(new V(0,0,1),site).Unit;var north=V.Cross(site,east).Unit;var viewingPole=V.Dot(site,pole)<0?pole*-1:pole;
            float yaw=(float)(Math.Atan2(V.Dot(viewingPole,east),V.Dot(viewingPole,north))*180/Math.PI);
            const float tilt=7;const double cameraHeight=3.2,subjectDistance=384;
            e.TestView(cameraHeight,yaw,tilt);e.TestFieldOfView(72);
            // A ready entry disk alone does not prove that the reviewed woods are visible.
            deadline=Time.realtimeSinceStartupAsDouble+120;
            while((!e.NearReady||!e.ScatterReady||!e.InitialViewReady||e.StreamingFogDistance<subjectDistance+64)&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            if(!e.NearReady||!e.ScatterReady||!e.InitialViewReady||e.StreamingFogDistance<subjectDistance+64||e.Error!="")
                throw new InvalidOperationException("Seasons subject still loading/behind normal fog: "+e.EntryReadinessState+" "+e.Error);
            e.Pause(); // Initial-coverage admission restores its previous pause state.
            report.Add("Site cell="+cell+" latitude="+latitude.ToString("R",CultureInfo.InvariantCulture)+" longitude="+longitude.ToString("R",CultureInfo.InvariantCulture)+"; camera3.2m, subject384m; "+e.Diagnostics);
            double southern=latitude<0?182.5:0,nightDay=0,nightStrength=-1;
            for(int d=0;d<365;d+=2)
            {
                double visibility=PlayableSky.Sample(latitude,0,d/365d,play.Settings.Sky).StarVisibility;
                double strength=PlayableSky.Aurora(world.Recipe.Seed,site,d,visibility).Strength;
                if(strength>nightStrength){nightStrength=strength;nightDay=d;}
            }
            var dry=new WeatherSurfaceEstimate(0,0,0,0);
            var summer=new SeasonalVegetation(1,0,0,0,0,1,0);
            var cases=new[]{
                (Name:"01-summer",Day:196+southern,Hour:12d,Season:summer,Surface:dry,Cloud:0d,Rain:0d,Snow:0d,Storm:0d,Temperature:23d),
                (Name:"02-autumn",Day:287+southern,Hour:12d,Season:new SeasonalVegetation(.70,.92,.75,.55,.25,.3,0),Surface:dry,Cloud:.12,Rain:0d,Snow:0d,Storm:0d,Temperature:9d),
                (Name:"03-winter-snow",Day:15+southern,Hour:12d,Season:new SeasonalVegetation(.04,0,0,1,1,0,0),Surface:new WeatherSurfaceEstimate(300,4,.65,0,250,.35,1,.35,0,0),Cloud:.55,Rain:0d,Snow:.35,Storm:0d,Temperature:-8d),
                (Name:"04-wet-ground",Day:196+southern,Hour:12d,Season:summer,Surface:new WeatherSurfaceEstimate(0,70,.95,20,100,.98,0,0,.9,0),Cloud:.45,Rain:0d,Snow:0d,Storm:0d,Temperature:18d),
                (Name:"05-storm-cloud",Day:196+southern,Hour:12d,Season:summer,Surface:new WeatherSurfaceEstimate(0,80,.98,30,100,1,0,0,.95,0),Cloud:1d,Rain:5d,Snow:0d,Storm:.6,Temperature:16d),
                (Name:"05b-broken-cloud",Day:196+southern,Hour:14d,Season:summer,Surface:dry,Cloud:.55,Rain:0d,Snow:0d,Storm:0d,Temperature:23d),
                (Name:"06-night-sky",Day:nightDay,Hour:0d,Season:summer,Surface:dry,Cloud:0d,Rain:0d,Snow:0d,Storm:0d,Temperature:6d)
            };
            bool roofOnly=Environment.GetCommandLineArgs().Contains("--worldgen-seasons-roof-only");
            bool roofClouds=Environment.GetCommandLineArgs().Contains("--worldgen-seasons-roof-clouds");
            bool cloudOnly=Environment.GetCommandLineArgs().Contains("--worldgen-seasons-cloud-only");
            bool foliageClouds=Environment.GetCommandLineArgs().Contains("--worldgen-seasons-foliage-clouds");
            foreach(var shot in cases)
            {
                if(roofOnly&&shot.Name!="03-winter-snow")continue;
                if(roofClouds&&shot.Name!="03-winter-snow"&&shot.Name!="05b-broken-cloud")continue;
                if(cloudOnly&&shot.Name!="05b-broken-cloud")continue;
                if(foliageClouds&&shot.Name!="02-autumn"&&shot.Name!="05b-broken-cloud")continue;
                e.TestSeasonalOverride=shot.Season;e.TestSurfaceWeatherOverride=shot.Surface;
                play.CalendarOffsetSeconds=shot.Day*SimulationTime.Day-SimulationTime.Seconds(world.Prehistory)-play.PendingHistorySeconds;
                play.SetLocalSolarHour(shot.Hour,longitude);
                double cloudBase=Math.Max(1200,world.ElevationM[cell]+1100);
                e.TestWeatherOverride=new WeatherFrame(shot.Temperature,.8,shot.Rain,shot.Snow,shot.Cloud,0,cloudBase,shot.Storm>0?2500:1100,8500,4,1,8,shot.Storm);
                e.TestAnimateWeather=true;e.SetDaylight(shot.Hour,shot.Day/365);
                // Same geographic viewpoint. Sky shots tilt upward to reveal the
                // cloud/aurora rather than treating a tree canopy as sky evidence.
                float shotTilt=shot.Name.StartsWith("05")?-15:shot.Name.StartsWith("06")?-12:tilt;
                e.TestView(shot.Name.StartsWith("05")||shot.Name.StartsWith("06")?60:cameraHeight,yaw,shotTilt);
                e.ResetSeasonReviewParticles();
                yield return new WaitForSecondsRealtime(2);
                if((foliageClouds||nominated.Length!=3)&&shot.Name=="02-autumn")
                {
                    deadline=Time.realtimeSinceStartupAsDouble+6;
                    while(e.SeasonalLeafParticleCount==0&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
                    string leaves="Autumn actual sources: nearby="+e.SeasonalLeafNearbyCandidates+" catalogued="+e.SeasonalLeafKnownCandidates+" cold="+e.SeasonalLeafColdCandidates+" deciduous="+e.SeasonalLeafDeciduousCandidates+" emitters="+e.SeasonalLeafEmitterCount+" particles="+e.SeasonalLeafParticleCount;
                    File.WriteAllText(Path.Combine(output,"leaf-sources.txt"),leaves);
                    if(e.SeasonalLeafColdCandidates==0||e.SeasonalLeafEmitterCount==0||e.SeasonalLeafParticleCount==0)throw new InvalidOperationException(leaves+"; review requires a natural deciduous source, not forced evergreen shedding.");
                    report.Add("PASS "+leaves);
                }
                if(e.StreamingFogDistance<subjectDistance+64)throw new InvalidOperationException("Seasons subject became hidden by loading fog before "+shot.Name);
                e.Capture(Path.Combine(output,shot.Name+".png"));
                if(cloudOnly)
                {
                    e.WeatherScreen.DebugDepth=3;e.Capture(Path.Combine(output,"cloud-low-flat-light.png"));
                    e.WeatherScreen.DebugDepth=2;e.Capture(Path.Combine(output,"cloud-low-opacity.png"));
                    e.WeatherScreen.DebugDepth=0;weather.Clouds=3;
                    e.Capture(Path.Combine(output,"cloud-high-light.png"));
                    e.WeatherScreen.DebugDepth=3;e.Capture(Path.Combine(output,"cloud-high-flat-light.png"));
                    e.WeatherScreen.DebugDepth=0;weather.Clouds=1;
                }
                report.Add(shot.Name+" calendarDay="+shot.Day+" localHour="+shot.Hour+" pitch="+shotTilt+"; fixture leaf="+shot.Season.LeafAmount+" autumn="+shot.Season.Autumn+" fall="+shot.Season.LeafFall+
                    "; snow="+shot.Surface.SnowDepthM+"m SWE="+shot.Surface.SnowWaterMm+"mm density="+shot.Surface.SnowDensityKgM3+"kg/m3 wet="+shot.Surface.SurfaceWetness+" puddlePotential="+shot.Surface.PuddlePotential+
                    "; actual leaves="+e.SeasonalLeafParticleCount+" particles="+e.WeatherParticleCount+" fog="+e.StreamingFogDistance+"; "+e.PerformanceForestState);
                if(shot.Name=="03-winter-snow")
                {if(!roofOnly&&!roofClouds)yield return e.CheckSeasonSnowTrail(output,report);yield return e.CheckSeasonShelterSnow(output,report);}
            }
            report.Add("Night uses naturally selected source-seed aurora activity at this same location; predicted strength="+nightStrength.ToString("F3",CultureInfo.InvariantCulture)+". A weak value is not proof of visible aurora.");
            if(!roofOnly&&!roofClouds&&!cloudOnly&&!foliageClouds)yield return CheckExtraSeasonSkies(e,output,report);
            if(StateHash.Compute(world)!=hash)throw new InvalidOperationException("Seasons review changed authoritative world/history.");
            if(errors.Count>0)throw new InvalidOperationException(string.Join(" | ",errors));
            report.Add("PASS unchanged source "+hash+"; actual-camera seasonal, shelter and sky captures. Visual inspection still required.");
            File.WriteAllLines(Path.Combine(output,"seasons-review.txt"),report);
            e.TestWeatherOverride=null;e.TestSurfaceWeatherOverride=null;e.TestSeasonalOverride=null;e.Close();
            completed=true;
        }
        finally
        {
            Application.logMessageReceived-=listener;
            weather.Clouds=oldClouds;weather.Particles=oldParticles;weather.SkyEffects=oldSkyEffects;weather.SurfaceWeather=oldSurface;weather.Adaptation=oldAdaptation;
            play.CalendarOffsetSeconds=oldCalendar;play.SolarDays=oldSolar;
            if(!completed)Application.Quit(1);
        }
        Application.Quit(0);
    }
}

public sealed partial class LocalTerrainExplorer
{
    public IEnumerator CheckSeasonSnowTrail(string output,List<string> report)
    {
        double oldX=motion.X,oldZ=motion.Z;float oldHeading=heading,oldPitch=pitch;bool oldPaused=paused;var oldMode=Mode;
        var previousIds=new HashSet<ulong>(Wildlife.Tracks.Select(t=>t.Id));
        try
        {
            PlayerRules.Mode=GameMode.Creative;ApplyPlayerMode();paused=false;mapOpen=chatOpen=false;
            motion.Place(oldX,oldZ,SurfaceGround(oldX,oldZ));PreparePlayerSolids();
            // Pick a genuinely walkable clear line through this existing wooded site;
            // use the ordinary motor and collision solver, never fabricate footprints.
            bool found=false;double walkHeading=oldHeading;
            for(int direction=0;direction<8&&!found;direction++)
            {
                double yaw=(oldHeading+direction*45)*Math.PI/180;bool clear=true;
                for(double d=.5;d<=8;d+=.5)
                {
                    double x=oldX+Math.Sin(yaw)*d,z=oldZ+Math.Cos(yaw)*d,h=SurfaceGround(x,z);
                    if(Math.Abs(h-SurfaceGround(oldX,oldZ))>d*.5||Physics.CheckCapsule(transform.TransformPoint(new Vector3((float)(x-originX),(float)h+.35f,(float)(z-originZ))),
                        transform.TransformPoint(new Vector3((float)(x-originX),(float)h+1.45f,(float)(z-originZ))),.30f,1<<ScatterSolidLayer,QueryTriggerInteraction.Ignore))
                    {clear=false;break;}
                }
                if(clear){walkHeading=oldHeading+direction*45;found=true;}
            }
            if(!found)throw new InvalidOperationException("Snow trail fixture has no clear8m motor route.");
            ResetFootsteps();huntingSurfaceAt=0;double travelled=0;
            for(int step=0;step<720&&travelled<8;step++)
            {
                double x=motion.X,z=motion.Z;
                PreparePlayerSolids();motion.Move(1d/60,1,0,0,walkHeading,0,false,false,PlayerSolidGround,walk:true);
                travelled+=Math.Sqrt((motion.X-x)*(motion.X-x)+(motion.Z-z)*(motion.Z-z));UpdateFootsteps();
                if(step%16==0){UpdateCamera();yield return null;}
            }
            var signs=Wildlife.Tracks.Where(t=>!previousIds.Contains(t.Id)&&t.FootShape==TrackFootShape.HumanFoot).ToArray();
            if(travelled<7.9||signs.Length<4||signs.Any(t=>t.Substrate!=TrackSubstrate.Snow))
                throw new InvalidOperationException("Actual snow walk failed: metres="+travelled+", human footprints="+signs.Length);
            var copy=Wildlife.Copy();var loaded=WorldJson.Read<WildlifeState>(WorldJson.Write(copy));loaded.Validate();
            foreach(var sign in signs)
            {
                var restored=loaded.Tracks.Single(t=>t.Id==sign.Id);
                if(restored.FootShape!=TrackFootShape.HumanFoot||restored.Substrate!=TrackSubstrate.Snow||(restored.Position-sign.Position).Length>1e-14||copy.Tracks.Single(t=>t.Id==sign.Id)==sign)
                    throw new InvalidOperationException("Human snow footprint changed across standard copy/save serialization.");
            }
            File.WriteAllText(Path.Combine(output,"snow-tracks.json"),WorldJson.Write(new WildlifeState{Tracks=signs.Select(s=>s.Copy()).ToList()}));
            paused=true;SetSeasonReviewMode(GameMode.Spectator);TestView(3,(float)(walkHeading+180),48);huntingTracksDirty=true;huntingMeshAt=0;
            double deadline=Time.realtimeSinceStartupAsDouble+2;
            do{UpdateHuntingEvidence();yield return null;}while(huntingBuildCursor>=0&&Time.realtimeSinceStartupAsDouble<deadline);
            Capture(Path.Combine(output,"03b-winter-own-footprints.png"));
            report.Add("PASS actual motor walked"+travelled.ToString("F2",CultureInfo.InvariantCulture)+"m on snow; "+signs.Length+" HumanFoot signs preserved by Wildlife.Copy and standard JSON roundtrip. Own trail captured without hunting-vision reveal.");
        }
        finally
        {
            PlayerRules.Mode=oldMode;ApplyPlayerMode();motion.Place(oldX,oldZ,SurfaceGround(oldX,oldZ));heading=oldHeading;pitch=oldPitch;paused=oldPaused;ResetFootsteps();UpdateCamera();
        }
    }
    public void ResetSeasonReviewParticles()
    {
        nextDaylightAt=0;SetDaylight(LocalSolarHour,skyYear);
        rainParticles?.Clear();snowParticles?.Clear();seasonalLeaves?.Clear();
    }
    public void SetSeasonReviewMode(GameMode mode){PlayerRules.Mode=mode;ApplyPlayerMode();UpdateCamera();}
}
