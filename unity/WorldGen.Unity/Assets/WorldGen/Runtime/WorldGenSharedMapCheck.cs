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
    IEnumerator CheckSharedWorldMap()
    {
        string output=Argument("--worldgen-output","");Directory.CreateDirectory(output);AudioListener.volume=0;
        QualitySettings.vSyncCount=0;Application.targetFrameRate=60;
        Screen.SetResolution(1440,900,FullScreenMode.Windowed);
        var checks=new List<string>();var receipts=new List<string>();var errors=new List<string>();
        Application.LogCallback record=(m,t,k)=>{if(k==LogType.Error||k==LogType.Exception)errors.Add(m);};Application.logMessageReceived+=record;
        void Check(bool ok,string text){checks.Add((ok?"PASS ":"FAIL ")+text);File.WriteAllLines(Path.Combine(output,"checks.txt"),checks);if(!ok){Debug.LogError(text);Application.Quit(1);throw new InvalidOperationException(text);}}
        IEnumerator Shot(string name){yield return new WaitForEndOfFrame();var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());Destroy(image);}
        IEnumerator Detail()
        {
            double started=Time.realtimeSinceStartupAsDouble,end=started+45;yield return null;
            while(Time.realtimeSinceStartupAsDouble<end)
            {
                if(geographicWanted.Length>0&&geographicWanted.Where(k=>k.Level==geographicWanted[0].Level).All(geographicSlots.ContainsKey))break;
                yield return null;
            }
            Check(geographicVisible>0&&geographicTiles.Failed==0&&geographicWanted.Where(k=>k.Level==geographicWanted[0].Level).All(geographicSlots.ContainsKey),"All visible fine geographic tiles finish publishing to the real map renderer");
            receipts.Add(SharedMapDiagnostics+"; fine coverage complete in "+(Time.realtimeSinceStartupAsDouble-started).ToString("F3")+"s");
        }
        double deadline=Time.realtimeSinceStartupAsDouble+240;
        while((Busy||!worldReady||humans==null||humanPaletteJob!=null||humanPaletteReady!=null)&&error.Length==0&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
        Check(worldReady&&!Busy&&humans!=null,"Saved world and retained simulation geometry are ready");
        screen="Simulation";humanPlaying=false;simulationPaused=false;atlasOpen=false;saveDialog=false;peoplesOpen=chronicleOpen=detailsOpen=false;
        SetProjection(Projection.Map);gridSpacing=0;layer=preferredLayer=Layer.Satellite;satelliteOpacity=1;humanOverlayOpacity=0;showRivers=true;mapZoom=.8f;ApplyCachedDisplay();
        yield return Shot("01-simulation-map");
        play.Mode=GameMode.Spectator;play.Settings.HorizontalScale=.1;
        selectedCell=Enumerable.Range(0,world.Surface.Cells.Length).Where(i=>world.ElevationM[i]>10&&world.ElevationM[i]<900&&Math.Abs(world.Surface.Cells[i].Position.Z)<.85&&world.Surface.Cells[i].Neighbors.Any(j=>world.ElevationM[j]<0)).First();
        var coastPoint=world.Surface.Cells[selectedCell].Position;selectedCell=45257<world.Surface.Cells.Length&&world.ElevationM[45257]>0?45257:selectedCell;
        var point=world.Surface.Cells[selectedCell].Position;ExploreTerrain(point);
        terrainExplorer.EnsureNpcAiRuntime().Config.Enabled=false; // This fixture only; never persist AI preferences or send cloud requests.
        deadline=Time.realtimeSinceStartupAsDouble+240;
        while(terrainExplorer!=null&&(!terrainExplorer.Ready||!terrainExplorer.InitialViewReady)&&terrainExplorer.Error==""&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
        Check(terrainExplorer!=null&&terrainExplorer.Ready&&terrainExplorer.InitialViewReady&&terrainExplorer.Error=="","Actual explorer opens in spectator mode without adopting an NPC");
        receipts.Add("Entry prewarm: "+(geographicWarmWanted.Length>0?geographicWarmWanted.Count(k=>geographicTiles.Ready().Any(t=>t.Key.Equals(k))).ToString():"0")+" / "+geographicWarmWanted.Length+" starting tiles; "+SharedMapDiagnostics);
        double at=Time.realtimeSinceStartupAsDouble;terrainExplorer.OpenSharedWorldMap();yield return new WaitForEndOfFrame();
        double firstMs=(Time.realtimeSinceStartupAsDouble-at)*1000;
        Check(SharedWorldMapActive&&cameraView.enabled&&globe.activeSelf,"Gameplay M-map uses the retained world camera and scene immediately");
        var openingImage=ScreenCapture.CaptureScreenshotAsTexture();var openingColors=new HashSet<Color32>();
        for(int y=1;y<=8;y++)for(int x=1;x<=12;x++)openingColors.Add(openingImage.GetPixel(openingImage.width*x/13,openingImage.height*y/10));Destroy(openingImage);
        Check(openingColors.Count>20,"First map frame contains rendered geography rather than a loading panel or empty camera");
        Check(firstMs<500,"Map opening renders a resident base within 500 ms (functional/shared-PC ceiling)");
        receipts.Add("Open-to-rendered-base: "+firstMs.ToString("F2")+" ms; capped60/shared workload, not isolated FPS.");
        Check(SocietyPosition(terrainExplorer.Position,out var playerPixel)&&cameraView.pixelRect.Contains(new Vector2(playerPixel.x,Screen.height-playerPixel.y)),"Player location projects inside the actual shared gameplay map");
        yield return Shot("02-gameplay-map-first-frame");
        yield return Detail();yield return Shot("03-gameplay-satellite");
        mapZoom=.012f;centerLongitude=(float)(Math.Atan2(coastPoint.Y,coastPoint.X)*180/Math.PI);mapPan.y=(float)(Math.Asin(coastPoint.Z)*2/Math.PI);yield return Detail();yield return Shot("04-coast-detail");
        layer=preferredLayer=Layer.Terrain;Refresh();yield return null;yield return Shot("04b-terrain-detail");
        layer=preferredLayer=Layer.TemperatureSummer;Refresh();deadline=Time.realtimeSinceStartupAsDouble+15;while(paletteLoading.Contains(layer)&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
        Check(surfaceMaterial.GetFloat("_MapDetailStyle")==0&&surfaceMaterial.GetFloat("_MapDetailWater")==0,"Scalar layers retain ocean values with a fine geographic coastline instead of terrain shading");yield return Shot("04c-temperature-coast");
        int resident=geographicSlots.Count;var before=geographicWanted;mapZoom*=.98f;centerLongitude+=.01f;yield return null;
        Check(before.Intersect(geographicWanted).Count()>=before.Length*.7&&geographicSlots.Count>=resident,"Small pan and zoom preserve cached geographic detail instead of rebuilding the view");
        int uploads=geographicUploads;double clock=PlayCalendar.Seconds(play,SimulationTime.Seconds(world.Prehistory));
        terrainExplorer.CloseSharedWorldMap();yield return null;
        Check(!SharedWorldMapActive&&!cameraView.enabled&&!globe.activeSelf,"Closing the map restores the explorer camera and hides the map scene");
        terrainExplorer.OpenSharedWorldMap();yield return new WaitForEndOfFrame();
        Check(geographicSlots.Count>=resident&&geographicUploads<=uploads+4,"Reopening retains GPU geography without re-uploading the complete view");
        Check(Math.Abs(PlayCalendar.Seconds(play,SimulationTime.Seconds(world.Prehistory))-clock)<60,"Opening/reopening does not advance broad history or fast-forward time");
        layer=preferredLayer=Layer.Climate;Refresh();humanOverlayOpacity=0;ApplyCachedDisplay();Check(surfaceMaterial.GetFloat("_MapDetailStyle")==0,"Changing to climate immediately removes terrain shading and uses its cell palette");yield return Shot("05-climate-cells");
        historyOverlay=HistoryOverlay.Technology;humanOverlayOpacity=.8f;UpdateHumanPalette();ApplyCachedDisplay();
        deadline=Time.realtimeSinceStartupAsDouble+30;while((humanPaletteJob!=null||humanPaletteReady!=null||humanPalettePending)&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
        Check(surfaceMaterial.GetFloat("_Simulation")>.5&&surfaceMaterial.GetFloat("_OverlayOpacity")>.5,"The gameplay map binds the same history overlay as the simulation map");
        var societyPoint=cachedSettlementMarkers[1].First().Site.Position;centerLongitude=(float)(Math.Atan2(societyPoint.Y,societyPoint.X)*180/Math.PI);mapPan.y=(float)(Math.Asin(societyPoint.Z)*2/Math.PI);mapZoom=.16f;settlementMarkerMode=SettlementMarkerMode.CapitalsOnly;yield return null;yield return Shot("06-gameplay-technology");
        Check(cachedSettlementMarkers.Length==5&&cachedSettlementMarkers[2].Length>0,"Gameplay retains real generated settlement markers from regional history");
        if(Environment.GetCommandLineArgs().Contains("--worldgen-shared-map-reload-check"))
        {
            var previousWorld=world;var previousTiles=geographicTiles;terrainExplorer.Close();
            deadline=Time.realtimeSinceStartupAsDouble+10;while(terrainUnloading!=null&&!terrainUnloading.isDone&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            BeginWork(false,Argument("--worldgen-shared-map-check",""));deadline=Time.realtimeSinceStartupAsDouble+240;
            while((Busy||!worldReady||ReferenceEquals(world,previousWorld))&&error.Length==0&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            Check(!Busy&&worldReady&&!ReferenceEquals(world,previousWorld),"The normal saved-world load publishes a new world after leaving gameplay");
            Check(!ReferenceEquals(geographicTiles,previousTiles)&&ReferenceEquals(localTerrainWorld,world),"World reload replaces old geographic data and binds the matching terrain sampler");
            Check(surfaceMaterial.GetFloat("_MapDetailCount")==0||ReferenceEquals(geographicWorld,world),"Newly published map geometry cannot show the previous world's geographic tiles");
        }
        Check(errors.Count==0,"No runtime or shader errors during map entry, layer changes, pan/zoom and reopen");
        TerrainMapViewport.Degrees(point,out double latitude,out double longitude);receipts.Add("Fixture cell "+selectedCell+" at "+latitude+","+longitude+"; world year "+world.Prehistory.Years);
        File.WriteAllLines(Path.Combine(output,"receipt.txt"),receipts);Application.logMessageReceived-=record;Application.Quit(0);
    }
}
