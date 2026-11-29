using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class WorldGenRuntime
{
    // Extra views use actual land/biomes and the source magnetic field. Only
    // local weather/surface fixtures and the process clock are overridden.
    IEnumerator CheckExtraSeasonSkies(LocalTerrainExplorer e,string output,List<string> report)
    {
        string oldMode=e.WeatherControl.Mode;
        var oldWeather=e.TestWeatherOverride;var oldSurface=e.TestSurfaceWeatherOverride;var oldSeason=e.TestSeasonalOverride;
        double oldCalendar=play.CalendarOffsetSeconds,oldSolar=play.SolarDays;bool oldAnimate=e.TestAnimateWeather;
        V pole=PlayableSky.MagneticPole(world.Recipe.Seed);
        bool Forest(int i)=>world.Ecology.Habitat[i].Biome==Biome.BorealForest||world.Ecology.Habitat[i].Biome==Biome.TemperateForest||world.Ecology.Habitat[i].Biome==Biome.TemperateRainforest;
        int polar=Enumerable.Range(0,world.Surface.Cells.Length).Where(i=>world.ElevationM[i]>30&&world.ElevationM[i]<1600&&Forest(i))
            .OrderBy(i=>Math.Abs(Math.Asin(Math.Abs(V.Dot(world.Surface.Cells[i].Position,pole)))*180/Math.PI-66)*30+world.Ecology.Habitat[i].ReliefM*.01).DefaultIfEmpty(-1).First();
        int desert=Enumerable.Range(0,world.Surface.Cells.Length).Where(i=>world.ElevationM[i]>30&&world.ElevationM[i]<1500&&Math.Abs(world.Surface.Cells[i].Position.Z)<.643&&world.Ecology.Habitat[i].Biome==Biome.Desert)
            .OrderBy(i=>world.Ecology.Habitat[i].ReliefM).DefaultIfEmpty(-1).First();
        if(polar<0||desert<0)throw new InvalidOperationException("Extra sky review requires actual wooded polar and desert land sites.");
        try
        {
            var dry=new WeatherSurfaceEstimate(0,0,0,0);
            var leaf=new SeasonalVegetation(1,0,0,0,0,1,0);
            double bestDay=0,bestStrength=-1;
            V polarSite=world.Surface.Cells[polar].Position;
            double polarLatitude=Math.Asin(polarSite.Z)*180/Math.PI;
            for(int day=0;day<365;day++)
            {
                var sky=PlayableSky.Sample(polarLatitude,0,day/365d,play.Settings.Sky);
                double strength=PlayableSky.Aurora(world.Recipe.Seed,polarSite,day,sky.StarVisibility).Strength;
                if(strength>bestStrength){bestStrength=strength;bestDay=day;}
            }
            if(bestStrength<.2)throw new InvalidOperationException("No strong natural aurora at the selected polar source site: "+bestStrength);
            double summerDay=196+(world.Surface.Cells[desert].Position.Z<0?182.5:0);
            var shots=new[]{
                (Name:"07-polar-aurora",Cell:polar,Day:bestDay,Hour:0d,Height:60d,Tilt:-12f,Mode:"clear",Rain:0d,Cloud:0d),
                (Name:"08-desert-blowing-dust",Cell:desert,Day:summerDay,Hour:14d,Height:3.2,Tilt:3f,Mode:"sandstorm",Rain:0d,Cloud:.12),
                (Name:"09-rainbow-geometry-fixture",Cell:desert,Day:summerDay,Hour:17.5,Height:12d,Tilt:-12f,Mode:"auto",Rain:1d,Cloud:.3)
            };
            foreach(var shot in shots)
            {
                e.TestWeatherOverride=null;e.WeatherControl.Set(shot.Mode);
                e.TestSurfaceWeatherOverride=dry;e.TestSeasonalOverride=leaf;
                e.Teleport(world.Surface.Cells[shot.Cell].Position);yield return null;
                TerrainMapViewport.Degrees(e.Position,out double latitude,out double longitude);
                play.CalendarOffsetSeconds=shot.Day*SimulationTime.Day-SimulationTime.Seconds(world.Prehistory)-play.PendingHistorySeconds;
                play.SetLocalSolarHour(shot.Hour,longitude);
                double ground=world.ElevationM[shot.Cell];bool dust=shot.Mode=="sandstorm";
                e.TestWeatherOverride=new WeatherFrame(dust?28:15,dust?.12:.7,shot.Rain,0,shot.Cloud,0,ground+1400,1100,8500,dust?19:4,dust?7:1,dust?30:8,0);
                e.TestAnimateWeather=true;
                V at=e.Position,east=V.Cross(new V(0,0,1),at).Unit,north=V.Cross(at,east).Unit;
                V direction=V.Dot(at,pole)<0?pole*-1:pole;
                var activeAurora=PlayableSky.Aurora(world.Recipe.Seed,at,shot.Day,1);
                double magneticLatitude=Math.Asin(Math.Min(1,Math.Abs(V.Dot(at,pole))));
                // A strong storm expands the oval equatorward of this observer.
                // Looking at the pole in that case points away from the display.
                bool equatorward=magneticLatitude>activeAurora.OvalLatitudeRadians;
                if(shot.Name=="07-polar-aurora"&&equatorward)direction=direction*-1;
                if(shot.Rain>0)
                {
                    V sun=PlayableSky.SunDirection(latitude,shot.Hour,shot.Day/365);
                    direction=east*(-sun.X)+north*(-sun.Z);
                }
                float yaw=(float)(Math.Atan2(V.Dot(direction,east),V.Dot(direction,north))*180/Math.PI);
                e.TestFieldOfView(72);e.TestView(shot.Height,yaw,shot.Tilt);e.SetDaylight(shot.Hour,shot.Day/365);e.ResetSeasonReviewParticles();
                // One readiness contract for every shot: normal terrain/forest
                // admission and fog, never hiding the landscape for sky evidence.
                double deadline=Time.realtimeSinceStartupAsDouble+120;
                while((!e.Ready||!e.CenterReady||!e.NearReady||!e.ScatterReady||!e.InitialViewReady||e.StreamingFogDistance<448)&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
                if(!e.Ready||!e.CenterReady||!e.NearReady||!e.ScatterReady||!e.InitialViewReady||e.StreamingFogDistance<448||e.Error!="")
                    throw new InvalidOperationException("Extra sky subject unavailable: "+shot.Name+" "+e.EntryReadinessState+" "+e.Error);
                e.Pause();e.ResetSeasonReviewParticles();yield return new WaitForSecondsRealtime(2);
                e.Capture(Path.Combine(output,shot.Name+".png"));
                var actual=PlayableSky.Aurora(world.Recipe.Seed,e.Position,shot.Day,e.SkyFrame?.StarVisibility??0);
                report.Add(shot.Name+" cell="+shot.Cell+" biome="+world.Ecology.Habitat[shot.Cell].Biome+" latitude="+latitude.ToString("F3",CultureInfo.InvariantCulture)+
                    " day="+shot.Day+" hour="+shot.Hour+" camera="+shot.Height+"m pitch="+shot.Tilt+" fog="+e.StreamingFogDistance+
                    "; actual aurora="+actual.Strength.ToString("F3",CultureInfo.InvariantCulture)+" dust="+(e.WeatherScreen?.Dust??0)+" sunAltitude="+(e.SkyFrame?.SunAltitudeDegrees??0)+
                    "; magneticLatitude="+(magneticLatitude*180/Math.PI).ToString("F2",CultureInfo.InvariantCulture)+" ovalLatitude="+(actual.OvalLatitudeRadians*180/Math.PI).ToString("F2",CultureInfo.InvariantCulture)+" auroraView="+(equatorward?"equatorward":"poleward")+
                    "; fixture weather="+shot.Mode+" rain="+shot.Rain+" cloud="+shot.Cloud+". Actual-camera capture; visual inspection required.");
            }
            report.Add("Rainbow image is explicitly a geometry/local-weather fixture: rain1mm/h, cloud0.3, low sun, antisolar camera. Not evidence of natural shower frequency.");
        }
        finally
        {
            e.WeatherControl.Set(oldMode);e.TestWeatherOverride=oldWeather;e.TestSurfaceWeatherOverride=oldSurface;e.TestSeasonalOverride=oldSeason;
            play.CalendarOffsetSeconds=oldCalendar;play.SolarDays=oldSolar;e.TestAnimateWeather=oldAnimate;
        }
    }
}
