using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class WorldGenRuntime
{
    IEnumerator CheckSharedWorldMap()
    {
        string output=Argument("--worldgen-output","");Directory.CreateDirectory(output);AudioListener.volume=0;
        QualitySettings.vSyncCount=0;Application.targetFrameRate=60;Application.runInBackground=true;
        if(!Environment.GetCommandLineArgs().Contains("--worldgen-review-hidden"))Screen.SetResolution(1440,900,FullScreenMode.Windowed);
        var checks=new List<string>();var receipts=new List<string>();var errors=new List<string>();
        bool hiddenReview=Environment.GetCommandLineArgs().Contains("--worldgen-review-hidden");
        bool offscreenCamera=hiddenReview&&Application.isBatchMode;
        Application.LogCallback record=(m,t,k)=>{if(k==LogType.Error||k==LogType.Exception)errors.Add(m);};Application.logMessageReceived+=record;
        RenderTexture reviewTarget=null,priorReviewTarget=null;var renderRequest=new RenderPipeline.StandardRequest();int ordinaryMapRenders=0,lastMapRenderFrame=-1,explicitMapRenders=0,lastExplicitFrame=-1;bool firstCameraState=false;
        Action<ScriptableRenderContext,Camera> rendered=(context,camera)=>{if(camera==cameraView){ordinaryMapRenders++;lastMapRenderFrame=Time.frameCount;}};
        RenderPipelineManager.endCameraRendering+=rendered;
        try
        {
        void Check(bool ok,string text){checks.Add((ok?"PASS ":"FAIL ")+text);File.WriteAllLines(Path.Combine(output,"checks.txt"),checks);if(!ok){File.WriteAllLines(Path.Combine(output,"receipt.txt"),receipts.Concat(new[]{SharedMapDiagnostics}));Debug.LogError(text);Application.Quit(1);throw new InvalidOperationException(text);}}
        void EnsureMapRendered(string reason)
        {
            // Called only after WaitForEndOfFrame: all production updates,
            // late camera poses and any automatic render have already run.
            if(!firstCameraState)
            {
                firstCameraState=true;string state="reason="+reason+" currentFrame="+Time.frameCount+" renderedFrameCount="+Time.renderedFrameCount+" srpRenderFrame="+lastMapRenderFrame+" srpRenderCount="+ordinaryMapRenders+" explicitFrame="+lastExplicitFrame+" explicitCalls="+explicitMapRenders+" enabled="+cameraView.enabled+" active="+cameraView.isActiveAndEnabled+" hierarchy="+cameraView.gameObject.activeInHierarchy+" target="+cameraView.targetTexture?.name+" targetCreated="+(cameraView.targetTexture?.IsCreated()??false)+" culling="+cameraView.cullingMask;
                File.WriteAllText(Path.Combine(output,"first-camera-state.txt"),state);receipts.Add("First offscreen map camera state: "+state);
            }
            if(lastMapRenderFrame==Time.frameCount||lastExplicitFrame==Time.frameCount)return;
            if(!offscreenCamera)Check(false,"INVALID UI MEASUREMENT: the normal nonbatch player requires its ordinary automatic map-camera render");
            if(!cameraView.isActiveAndEnabled||cameraView.targetTexture!=reviewTarget)Check(false,"INVALID HIDDEN RENDER MEASUREMENT: the explicit driver requires the enabled production map camera and its persistent target");
            int before=ordinaryMapRenders;RenderPipeline.SubmitRenderRequest(cameraView,renderRequest);explicitMapRenders++;lastExplicitFrame=Time.frameCount;
            // URP StandardRequest follows normal Render and CameraRenderingScope.
            // A submitted call alone is not evidence that rendering completed.
            if(ordinaryMapRenders-before!=1||lastMapRenderFrame!=Time.frameCount)Check(false,"INVALID HIDDEN RENDER MEASUREMENT: the supported render request must complete exactly one actual map-camera render");
        }
        Texture2D MapFrame()
        {
            EnsureMapRendered("map camera readback");
            var previous=RenderTexture.active;
            var image=new Texture2D(1440,900,TextureFormat.RGB24,false);
            try{RenderTexture.active=reviewTarget;image.ReadPixels(new Rect(0,0,1440,900),0,0);image.Apply();return image;}
            finally{RenderTexture.active=previous;}
        }
        IEnumerator Shot(string name)
        {
            if(hiddenReview&&terrainExplorer!=null&&!SharedWorldMapActive){terrainExplorer.Capture(Path.Combine(output,name+".png"));yield break;}
            yield return new WaitForEndOfFrame();
            if(hiddenReview){EnsureMapRendered(name);Check(lastMapRenderFrame==Time.frameCount,"Hidden map capture follows the same map camera's real completion event in the current frame");}
            var image=offscreenCamera?MapFrame():ScreenCapture.CaptureScreenshotAsTexture();var pixels=image.GetPixels32();
            Check(pixels.Any(p=>!p.Equals(pixels[0])),"Captured frame contains actual rendered geography");
            File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());Destroy(image);
        }
        IEnumerator Detail()
        {
            double started=Time.realtimeSinceStartupAsDouble,end=started+(Environment.GetCommandLineArgs().Contains("--worldgen-cached-map-check")?5:45);yield return null;
            while(Time.realtimeSinceStartupAsDouble<end)
            {
                if(geographicWanted.Length>0&&geographicWanted.Where(k=>k.Level==geographicWanted[0].Level).All(geographicSlots.ContainsKey))break;
                yield return null;
            }
            receipts.Add("Resident tile stages: "+string.Join(", ",geographicTiles.Ready().OrderBy(t=>t.Key.Level).Select(t=>t.Key+": "+t.Seconds.ToString("F3")+"s height="+t.HeightSeconds.ToString("F3")+" water="+t.WaterSeconds.ToString("F3")+" material="+t.MaterialSeconds.ToString("F3")+" rivers="+t.RiverSeconds.ToString("F3")+(t.FromDisk?" cached":""))));
            bool complete=geographicVisible>0&&geographicTiles.Failed==0&&geographicWanted.Where(k=>k.Level==geographicWanted[0].Level).All(geographicSlots.ContainsKey);
            if(!complete)yield return Shot("incomplete-detail");
            Check(complete,"All visible fine geographic tiles finish publishing to the real map renderer");
            receipts.Add(SharedMapDiagnostics+"; fine coverage complete in "+(Time.realtimeSinceStartupAsDouble-started).ToString("F3")+"s");
            receipts.Add("Resident tile build times (level:seconds): "+string.Join(", ",geographicTiles.Ready().OrderBy(t=>t.Key.Level).Select(t=>t.Key.Level+":"+t.Seconds.ToString("F3")+(t.FromDisk?" cached":""))));
        }
        double deadline=Time.realtimeSinceStartupAsDouble+240;
        while((Busy||!worldReady||humans==null||humanStep!=null||humanPaletteJob!=null||humanPaletteReady!=null)&&error.Length==0&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
        Check(worldReady&&!Busy&&humans!=null,"Saved world and retained simulation geometry are ready");
        if(offscreenCamera)
        {
            priorReviewTarget=cameraView.targetTexture;reviewTarget=new RenderTexture(1440,900,24){name="Hidden ordinary shared-map review"};reviewTarget.Create();cameraView.targetTexture=reviewTarget;renderRequest.destination=reviewTarget;
            receipts.Add("Hidden review binds one persistent1440x900 target to the production map camera. After end-of-frame, it explicitly drives that same camera only if no render was observed in the current frame. Camera enable/culling and UI event flow remain production-owned. PNGs contain camera geography only and exclude IMGUI pixels.");
        }
        else if(hiddenReview)receipts.Add("Normal nonbatch isolated-desktop review leaves the production camera target untouched. End-of-frame backbuffer screenshots include actual ordinary IMGUI; automatic camera completion and genuine Repaint remain required.");
        screen="Simulation";humanPlaying=false;simulationPaused=false;atlasOpen=false;saveDialog=false;peoplesOpen=chronicleOpen=detailsOpen=false;
        if(Environment.GetCommandLineArgs().Contains("--worldgen-history-map-review"))
        {
            Check(Prehistory.Foraging(world.Prehistory),"History map review uses the actual loaded regional history without injecting population, knowledge or governments");
            SetProjection(Projection.Map);gridSpacing=0;layer=preferredLayer=Layer.Simulation;mapZoom=1;mapPan=Vector3.zero;centerLongitude=0;satelliteOpacity=0;humanOverlayOpacity=1;
            var layers=new[]{HistoryOverlay.Civilizations,HistoryOverlay.States,HistoryOverlay.Technology,HistoryOverlay.Languages,HistoryOverlay.Religions,HistoryOverlay.Ethnicities,HistoryOverlay.HumanSpecies};
            foreach(var overlay in layers)
            {
                historyOverlay=overlay;humanPalettePending=true;UpdateHumanPalette();ApplyCachedDisplay();
                yield return null;yield return null;
                Check(legendOverlay==overlay&&surfaceMaterial.GetFloat("_OverlayOpacity")>.9,"Actual renderer binds the "+overlay+" regional layer");
                receipts.Add(overlay+": "+cachedHistoryLegend.Length+" legend entries; world year "+world.Prehistory.Years);
                yield return Shot("history-"+overlay.ToString().ToLowerInvariant());
            }
            Check(errors.Count==0,"History layer review has no runtime or shader errors");File.WriteAllLines(Path.Combine(output,"receipt.txt"),receipts);Application.logMessageReceived-=record;Application.Quit(0);yield break;
        }
        bool entryCheck=Environment.GetCommandLineArgs().Contains("--worldgen-entry-time-check");
        SetProjection(Projection.Map);gridSpacing=0;layer=preferredLayer=entryCheck?Layer.Climate:Layer.Satellite;satelliteOpacity=1;humanOverlayOpacity=0;showRivers=true;mapZoom=.8f;ApplyCachedDisplay();
        // Batch mode does not automatically render the map the player already
        // sees before choosing Enter World. Render that ordinary view first;
        // otherwise its first-ever URP setup is incorrectly charged to entry.
        yield return Shot("01-simulation-map");
        if(entryCheck)Check(terrainExplorer==null,"Entry begins from the rendered simulation map without a preloaded playable scene");
        play.Mode=GameMode.Spectator;if(!entryCheck)play.Settings.HorizontalScale=.1;
        if(Environment.GetCommandLineArgs().Contains("--worldgen-cached-map-check"))
        {
            if(Environment.GetCommandLineArgs().Contains("--worldgen-map-navigation"))
            {
                int cell=Enumerable.Range(0,world.Surface.Cells.Length).First(i=>world.ElevationM[i]>10&&world.ElevationM[i]<900&&Math.Abs(world.Surface.Cells[i].Position.Z)<.85&&world.Surface.Cells[i].Neighbors.Any(j=>world.ElevationM[j]<0));
                var p=world.Surface.Cells[cell].Position;centerLongitude=(float)(Math.Atan2(p.Y,p.X)*180/Math.PI);mapPan.y=(float)(Math.Asin(p.Z)*2/Math.PI);mapZoom=.12f;
            }
            double cachedMapStarted=Time.realtimeSinceStartupAsDouble;
            yield return Detail();
            yield return Shot("cached-map-complete");double renderedSeconds=Time.realtimeSinceStartupAsDouble-cachedMapStarted;
            receipts.Add("All cached detail actually rendered/captured in "+renderedSeconds.ToString("F3")+"s");
            Check(renderedSeconds<5&&geographicTiles.DiskHits>0&&geographicTiles.Built==0,"Cached geographic detail reaches the actual map renderer within five seconds without regenerating terrain");
            File.WriteAllLines(Path.Combine(output,"receipt.txt"),receipts);Application.logMessageReceived-=record;Application.Quit(0);yield break;
        }
        if(Environment.GetCommandLineArgs().Contains("--worldgen-entry-generated"))Check(ReferenceEquals(terrainSnapshotWorld,world)&&File.Exists(terrainSnapshotPath),"Fresh generation retains the same completed planet for terrain/history workers instead of regenerating its recipe");
        selectedCell=Enumerable.Range(0,world.Surface.Cells.Length).Where(i=>world.ElevationM[i]>10&&world.ElevationM[i]<900&&Math.Abs(world.Surface.Cells[i].Position.Z)<.85&&world.Surface.Cells[i].Neighbors.Any(j=>world.ElevationM[j]<0)).First();
        var coastPoint=world.Surface.Cells[selectedCell].Position;selectedCell=45257<world.Surface.Cells.Length&&world.ElevationM[45257]>0?45257:selectedCell;
        var point=world.Surface.Cells[selectedCell].Position;
        var entryLoadingPriority=Application.backgroundLoadingPriority;
        double entryStarted=Time.realtimeSinceStartupAsDouble,nextEntryLog=entryStarted;bool aiDisabled=false;
        if(entryCheck){ChooseWorldEntry();StartWorldEntry(false);}else ExploreTerrain(point);
        deadline=Time.realtimeSinceStartupAsDouble+60;
        while((terrainExplorer==null||!terrainExplorer.Ready||!terrainExplorer.InitialViewReady)&&Time.realtimeSinceStartupAsDouble<deadline)
        {
            if(terrainExplorer!=null&&!aiDisabled){terrainExplorer.EnsureNpcAiRuntime().Config.Enabled=false;aiDisabled=true;}
            if(entryCheck&&Time.realtimeSinceStartupAsDouble>=nextEntryLog){nextEntryLog=Time.realtimeSinceStartupAsDouble+.2;File.AppendAllText(Path.Combine(output,"entry-work.txt"),(Time.realtimeSinceStartupAsDouble-entryStarted).ToString("F3")+"s: entering="+enteringTerrain+" sampler="+localTerrainTask?.Status+" worker="+terrainMeshProcess?.Diagnostics+"; "+terrainExplorer?.EntryReadinessState+"\n");}
            if(terrainExplorer!=null&&terrainExplorer.Error!="")break;yield return null;
        }
        if(entryCheck)
        {
            if(hiddenReview&&terrainExplorer!=null&&terrainExplorer.InitialViewReady)terrainExplorer.Capture(null);else yield return new WaitForEndOfFrame();
            double entrySeconds=Time.realtimeSinceStartupAsDouble-entryStarted;
            string context=terrainExplorer?.InitialViewReady==true?"\npoint="+terrainExplorer.Position.X+","+terrainExplorer.Position.Y+","+terrainExplorer.Position.Z+"; temperature="+terrainExplorer.CurrentWeather.TemperatureC+"; snow="+terrainExplorer.WeatherSurface.SnowDepthM+"; first capture "+terrainExplorer.LastCaptureTiming:"";
            if(terrainExplorer?.InitialViewReady==true&&localTerrainTask?.IsCompletedSuccessfully==true)context+="; source canopy coverage="+localTerrainTask.Result.Profile(localTerrainTask.Result.NearestCell(terrainExplorer.Position)).Forest.Coverage;
            File.WriteAllText(Path.Combine(output,"entry-time.txt"),entrySeconds.ToString("F3")+" seconds from the actual Random land entry choice to the first playable rendered frame\n"+terrainExplorer?.EntryReadinessState+"\nentry error="+worldEntryError+"; cells="+world.Surface.Cells.Length+context);
            if(terrainExplorer!=null&&terrainExplorer.InitialViewReady)yield return Shot("00-first-playable");
            if(Environment.GetCommandLineArgs().Contains("--worldgen-entry-generated"))File.Copy(terrainSnapshotPath,Path.Combine(output,"generated"+Path.GetExtension(terrainSnapshotPath)),true);
            Check(entrySeconds<1,"Enter World reaches an actually rendered playable scene in under one second");
            Check(Application.backgroundLoadingPriority==entryLoadingPriority,"Gameplay restores the prior asynchronous loading budget");
        }
        Check(terrainExplorer!=null&&terrainExplorer.Ready&&terrainExplorer.InitialViewReady&&terrainExplorer.Error=="","Actual explorer opens without adopting an NPC");
        if(entryCheck){Check(errors.Count==0,"Entry has no runtime or shader errors");Application.logMessageReceived-=record;Application.Quit(0);yield break;}
        double at=Time.realtimeSinceStartupAsDouble;terrainExplorer.OpenSharedWorldMap();yield return new WaitForEndOfFrame();
        if(hiddenReview)EnsureMapRendered("shared map opening");
        double firstMs=(Time.realtimeSinceStartupAsDouble-at)*1000;
        Check(SharedWorldMapActive&&cameraView.enabled&&globe.activeSelf,"Gameplay M-map uses the retained world camera and scene immediately");
        var openingImage=offscreenCamera?MapFrame():ScreenCapture.CaptureScreenshotAsTexture();var openingColors=new HashSet<Color32>();
        for(int y=1;y<=8;y++)for(int x=1;x<=12;x++)openingColors.Add(openingImage.GetPixel(openingImage.width*x/13,openingImage.height*y/10));Destroy(openingImage);
        Check(openingColors.Count>20,"First map frame contains rendered geography rather than a loading panel or empty camera");
        Check(firstMs<500,"Map opening renders a resident base within 500 ms (functional/shared-PC ceiling)");
        receipts.Add("Open-to-rendered-base: "+firstMs.ToString("F2")+" ms; capped60/shared workload, not isolated FPS.");
        Check(SocietyPosition(terrainExplorer.Position,out var playerPixel)&&cameraView.pixelRect.Contains(new Vector2(playerPixel.x,Screen.height-playerPixel.y)),"Player location projects inside the actual shared gameplay map");
        yield return Shot("02-gameplay-map-first-frame");
        if(Environment.GetCommandLineArgs().Contains("--worldgen-map-navigation"))
        {
            var navigationPoint=coastPoint;bool cityNavigation=Environment.GetCommandLineArgs().Contains("--worldgen-map-navigation-city");
            if(cityNavigation)
            {
                settlementMarkerMode=SettlementMarkerMode.All;
                deadline=Time.realtimeSinceStartupAsDouble+10;
                while((cachedSettlementMarkers.Length!=5||!cachedSettlementMarkers[1].Any(m=>m.Population>600))&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
                var city=cachedSettlementMarkers.Length==5?cachedSettlementMarkers[1].Where(m=>m.Population>600).OrderByDescending(m=>m.Population).FirstOrDefault():null;
                Check(city?.Site!=null,"Close map navigation uses an actual populated town from the loaded history");navigationPoint=SharedSettlementPosition(city.Site);
            }
            centerLongitude=(float)(Math.Atan2(navigationPoint.Y,navigationPoint.X)*180/Math.PI);mapPan.y=(float)(Math.Asin(navigationPoint.Z)*2/Math.PI);mapZoom=.12f;
            if(float.TryParse(Argument("--worldgen-map-navigation-zoom",""),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out float navigationZoom))mapZoom=Mathf.Clamp(navigationZoom,.0001f,1);
            yield return Detail();yield return Shot("03-coast-satellite");
            bool cityMarkersDrawn=humanOverlayOpacity==0&&drawnSettlementMarkers>0,cityNamesDrawn=mapZoom>=.16f||drawnSettlementLabels>0;
            if(cityNavigation)
            {
                receipts.Add("Settlement UI: mode="+settlementMarkerMode+" society="+(world.Prehistory.Society!=null)+" opacity="+humanOverlayOpacity+" source="+(cachedSettlementMarkers.Length==5?cachedSettlementMarkers[(int)settlementMarkerMode].Length:0)+" drawn="+drawnSettlementMarkers+" names="+drawnSettlementLabels+" guiFrame="+settlementGuiFrame+" repaintFrame="+settlementRepaintFrame+" currentFrame="+Time.frameCount);
            }
            var beforeZoom=geographicSlots.Keys.ToArray();mapZoom*=Mathf.Exp(.22f);yield return null;
            Check(beforeZoom.All(geographicSlots.ContainsKey),"One zoom step out retains resident geographic tiles");
            yield return Shot("04-one-step-out");
            int missing=0;for(int y=0;y<geographicLookup.Height;y++)for(int x=0;x<geographicLookup.Width;x++)if(geographicLookup.Pixels[(y*GeographicMapLookup.Side+x)*4]==0)missing++;
            Check(missing==0,"The zoomed viewport retains complete geographic parent coverage");
            var barrier=new Texture2D(1,1,TextureFormat.RGB24,false);var times=new List<double>();
            int priorCap=Application.targetFrameRate;Application.targetFrameRate=-1;
            var frameIntervals=new List<double>();var panFrames=new List<string>{"frame,mapRenders,srpCompletions,explicitRenderCalls,guiFrame,repaintFrame,markers,labels,barrierMs,wholeFrameMs"};
            int panExplicitStart=explicitMapRenders;
            double previousFrame=Time.realtimeSinceStartupAsDouble;bool singleRender=true,actualGuiRepaint=false;
            try
            {
                for(int frame=0;frame<90;frame++)
                {
                    int priorRenders=ordinaryMapRenders,priorSrp=ordinaryMapRenders,priorExplicit=explicitMapRenders;centerLongitude+=.025f;
                    // Standalone batch Players support this yield. Resume only
                    // after the normal camera and actual IMGUI event pass.
                    yield return new WaitForEndOfFrame();
                    if(hiddenReview)EnsureMapRendered("pan");
                    int renderedCount=ordinaryMapRenders-priorRenders;singleRender&=renderedCount==1&&lastMapRenderFrame==Time.frameCount;
                    actualGuiRepaint|=settlementRepaintFrame==Time.frameCount;
                    var watch=System.Diagnostics.Stopwatch.StartNew();var active=RenderTexture.active;
                    try{RenderTexture.active=offscreenCamera?reviewTarget:cameraView.targetTexture;barrier.ReadPixels(new Rect(0,0,1,1),0,0,false);}
                    finally{RenderTexture.active=active;}
                    double barrierMs=watch.Elapsed.TotalMilliseconds;times.Add(barrierMs);
                    double frameEnd=Time.realtimeSinceStartupAsDouble,wholeMs=(frameEnd-previousFrame)*1000;
                    if(frame>2)frameIntervals.Add(wholeMs);previousFrame=frameEnd;
                    panFrames.Add(Time.frameCount+","+renderedCount+","+(ordinaryMapRenders-priorSrp)+","+(explicitMapRenders-priorExplicit)+","+settlementGuiFrame+","+settlementRepaintFrame+","+drawnSettlementMarkers+","+drawnSettlementLabels+","+barrierMs.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+","+wholeMs.ToString("F3",System.Globalization.CultureInfo.InvariantCulture));
                }
            }
            finally{Application.targetFrameRate=priorCap;Destroy(barrier);}
            File.WriteAllLines(Path.Combine(output,"pan-frames.csv"),panFrames);times.Sort();frameIntervals.Sort();
            receipts.Add("Map GPU readback barrier during pan: median="+times[times.Count/2].ToString("F2")+"ms p95="+times[(int)(times.Count*.95)].ToString("F2")+"ms max="+times.Last().ToString("F2")+"ms. The barrier follows exactly one automatic or guarded explicit drive of the same camera; "+(offscreenCamera?"offscreen camera target excludes IMGUI pixels.":"ordinary backbuffer captures include actual IMGUI pixels."));
            receipts.Add("Whole pan-frame intervals including normal updates, camera/UI event processing, guarded offscreen explicit-driver cost and one readback barrier: median="+frameIntervals[frameIntervals.Count/2].ToString("F2")+"ms p95="+frameIntervals[(int)(frameIntervals.Count*.95)].ToString("F2")+"ms max="+frameIntervals.Last().ToString("F2")+"ms; source markers="+(cachedSettlementMarkers.Length==5?cachedSettlementMarkers[(int)settlementMarkerMode].Length:0)+"; actually drawn markers="+drawnSettlementMarkers+"; names="+drawnSettlementLabels+"; single render="+singleRender+"; guarded explicit calls="+(explicitMapRenders-panExplicitStart)+"; actual GUI Repaint="+actualGuiRepaint+"; guiFrame="+settlementGuiFrame+"; repaintFrame="+settlementRepaintFrame+"; currentFrame="+Time.frameCount+". Hidden shared-PC instrumented check, not foreground gameplay FPS.");
            // Geography evidence is still useful when the hidden Player has
            // omitted IMGUI Repaint. Capture it before rejecting UI validity.
            yield return Shot("05-after-pan");layer=preferredLayer=Layer.Terrain;Refresh();yield return null;yield return Shot("06-terrain-relief");
            if(!singleRender||cityNavigation&&!actualGuiRepaint)File.WriteAllText(Path.Combine(output,"measurement-validity.txt"),"INVALID HIDDEN UI MEASUREMENT: ordinary map render exactly once each frame="+singleRender+"; actual settlement IMGUI Repaint observed="+actualGuiRepaint+". This result cannot establish a gameplay marker failure or valid UI performance result.");
            Check(singleRender,"The pan measurement contains exactly one automatic or guarded explicit map-camera render per frame without duplicate renders");
            if(cityNavigation)
            {
                Check(actualGuiRepaint,"Hidden UI measurement is valid only when ordinary settlement IMGUI Repaint actually occurs");
                Check(cityMarkersDrawn,"The real map UI draws settlement markers with society colours switched off");
                Check(cityNamesDrawn,"Close city navigation draws actual decluttered settlement names");
            }
            Check(errors.Count==0,"Navigation has no runtime or shader errors");File.WriteAllLines(Path.Combine(output,"receipt.txt"),receipts);Application.logMessageReceived-=record;Application.Quit(0);yield break;
        }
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
        finally
        {
            RenderPipelineManager.endCameraRendering-=rendered;Application.logMessageReceived-=record;
            if(reviewTarget!=null){if(cameraView!=null)cameraView.targetTexture=priorReviewTarget;if(RenderTexture.active==reviewTarget)RenderTexture.active=null;reviewTarget.Release();Destroy(reviewTarget);}
        }
    }
}
