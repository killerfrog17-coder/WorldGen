using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class WorldGenRuntime
{
    IEnumerator CheckSurfaceReview(string output,string hash)
    {
        Application.logMessageReceived+=(message,trace,kind)=>{if(kind==LogType.Error||kind==LogType.Exception){File.WriteAllText(Path.Combine(output,"failure.txt"),message+"\n"+trace);Application.Quit(1);}};
        bool quick=Environment.GetCommandLineArgs().Contains("--worldgen-surface-quick");
        var chosen=Argument("--worldgen-surface-site","").Split(',');bool nominated=chosen.Length==3;
        if(nominated){quick=true;QualitySettings.vSyncCount=0;Application.targetFrameRate=60;}
        var options=TerrainVideoOptions.Current;options.ViewDistanceM=quick?6000:30000;options.Quality=2;options.Effort=1;options.FullDetailTiles=1.5;TerrainVideoOptions.Revision++;
        play.Settings.HorizontalScale=.1;
        int mountain=Enumerable.Range(0,world.ElevationM.Length).Where(i=>world.ElevationM[i]>500&&world.ElevationM[i]<3000).OrderByDescending(i=>world.Ecology.Habitat[i].ReliefM).First();
        int plain=Enumerable.Range(0,world.ElevationM.Length).Where(i=>world.ElevationM[i]>50&&world.ElevationM[i]<800).OrderBy(i=>world.Ecology.Habitat[i].ReliefM).First();
        if(nominated)mountain=int.Parse(chosen[0],System.Globalization.CultureInfo.InvariantCulture);
        V Site(int cell)
        {
            var origin=world.Surface.Cells[cell].Position;if(!nominated)return origin;
            var frame=new LocalTerrainFrame(origin,world.Recipe.RadiusKm*1000,0,.1);
            return frame.Position(double.Parse(chosen[1],System.Globalization.CultureInfo.InvariantCulture),double.Parse(chosen[2],System.Globalization.CultureInfo.InvariantCulture));
        }
        ExploreTerrain(Site(mountain));double deadline=Time.realtimeSinceStartupAsDouble+90;
        while((terrainExplorer==null||!terrainExplorer.Ready)&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
        var e=terrainExplorer;if(e==null||!e.Ready)throw new Exception("Surface explorer unavailable");
        var report=new List<string>();var probes=new List<string>{"originX,originY,originZ,eastM,northM,height"};
        foreach(var site in new[]{("mountain",mountain),("plain",plain)}.Take(quick?1:2))
        {
            e.Teleport(Site(site.Item2));e.TestView(3,nominated?180:20,8);
            e.EnsureNpcAiRuntime().Config.Enabled=false;
            PlayCommands.Execute(play,0,"/weather clear",weather:e.WeatherControl);
            TerrainMapViewport.Degrees(e.Position,out double lat,out double lon);play.SetLocalSolarHour(12,lon);
            e.BeginLoadingProfile();double started=Time.realtimeSinceStartupAsDouble;deadline=started+60;
            yield return null;while(!e.NearReady&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            if(!e.NearReady||e.Error!="")throw new Exception("Surface near readiness: "+e.Error);
            report.Add(site.Item1+" near "+(Time.realtimeSinceStartupAsDouble-started).ToString("F3")+"s; "+e.Diagnostics);
            yield return new WaitForSecondsRealtime(3.2f);
            if(nominated)
            {
                // Let the ordinary loading fog reveal the hills being reviewed;
                // a ready 16m entry disk is not proof of a visible hillside.
                deadline=Time.realtimeSinceStartupAsDouble+45;
                while(e.StreamingFogDistance<500&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
                if(e.StreamingFogDistance<500)throw new Exception("Slope review hills are still behind ordinary loading fog");
                report.Add("Nominated actual slope "+string.Join(",",chosen)+"; ordinary fog reveal "+e.StreamingFogDistance.ToString("F1")+"m");
            }
            e.Capture(Path.Combine(output,site.Item1+"-near.png"));
            report.Add(e.EndLoadingProfile());if(!quick)probes.AddRange(e.Probes());
            e.TestView(80,nominated?180:20,35);yield return null;e.Capture(Path.Combine(output,site.Item1+"-above.png"));
        }
        if(StateHash.Compute(world)!=hash)throw new Exception("Surface changed authoritative world/history");
        report.Add("PASS source "+hash);File.WriteAllLines(Path.Combine(output,"surface-review.txt"),report);File.WriteAllLines(Path.Combine(output,"probes.csv"),probes);
        e.Close();Application.Quit(0);
    }
}
