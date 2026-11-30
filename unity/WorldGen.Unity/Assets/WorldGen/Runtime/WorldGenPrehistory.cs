using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class WorldGenRuntime
{
    static readonly bool localTerrainCheck=Environment.GetCommandLineArgs().Contains("--worldgen-local-terrain-check");
    HistoryOverlay historyOverlay=HistoryOverlay.Civilizations;
    SettlementMarkerMode settlementMarkerMode=SettlementMarkerMode.CapitalsOnly;
    SettlementMarker[][] cachedSettlementMarkers=Array.Empty<SettlementMarker[]>();Texture2D settlementDot;
    sealed class HumanPreparation {public Prehistory Engine;public PrehistoryState State;}
    Prehistory humans;World humanWorld;Task<HumanPreparation> humanPreparation;
    SimulationSession humanSession;
    RegionalHistoryProcess humanHistoryProcess;Task humanHistoryReady;
    sealed class HumanPlaybackWork { public Task<PrehistoryState> Task;public SimulationSession Session;public volatile PrehistoryState Latest;public volatile bool Continue=true;public double Rate;public World SourceWorld;public long[] AppliedOfficeholderDeaths; }
    readonly Dictionary<long,HumanPersonMemory> officeholderDeathReports=new Dictionary<long,HumanPersonMemory>();World officeholderDeathWorld;
    void QueueOfficeholderDeath(World source,HumanPersonMemory memory)
    {
        if(!ReferenceEquals(source,world)||memory.OfficeholderDeath==null||memory.OfficeholderDeathApplied)return;
        if(!ReferenceEquals(officeholderDeathWorld,source)){officeholderDeathReports.Clear();officeholderDeathWorld=source;}
        officeholderDeathReports[memory.Person]=memory;
    }
    void AcknowledgeOfficeholderDeaths(HumanPlaybackWork work)
    {
        if(work==null||!ReferenceEquals(work.SourceWorld,world)||work.AppliedOfficeholderDeaths==null)return;
        foreach(long person in work.AppliedOfficeholderDeaths)if(officeholderDeathReports.TryGetValue(person,out var memory)){memory.OfficeholderDeathApplied=true;officeholderDeathReports.Remove(person);}
    }
    HumanPlaybackWork humanPlaybackWork;System.Threading.CancellationTokenSource humanCancellation;
    Task<PrehistoryState> humanStep;bool humanPlaying;int humanVariant,lastHumanSelection=-2;
    float satelliteOpacity=1f,humanOverlayOpacity=.6f;Color32[] humanColors;
    Task<HumanPaletteResult> humanPaletteJob;bool humanPalettePending;int humanPaletteUpload;
    HumanPaletteResult humanPaletteReady;
    Color32[] humanSpareColors,humanUploadBlock,humanUploadTail;byte[] humanCodesScratch;
    sealed class HumanPaletteResult { public World World;public PrehistoryState State;public HistoryOverlay Overlay;public int Selection;public string Sort;public Color32[] Colors;public Dictionary<Layer,Color32[]> Landscape;public long LandscapeEpoch;public HistoryLegendEntry[] Legend,MapLabels;public SettlementMarker[][] Markers;public ChronicleEvent[] Headlines; }
    readonly SimulationPlayback humanPlayback=new SimulationPlayback();double humanClockSample,calendarWorkStarted;
    bool simulationPaused,resumeHumanPlayback;string simulationTab="";
    bool technologyCeilingOpen;
    HistoricalTechnologyCeiling preferredTechnologyCeiling=HistoricalTechnologyCeiling.Modern;
    float SimulationSidebar=>0;
    void ToggleSimulationPause(){playPauseTab="";if(!simulationPaused){resumeHumanPlayback=humanPlaying;humanPlaying=false;simulationPaused=true;}else{simulationPaused=false;humanPlaying=resumeHumanPlayback;}}
    void PollHumans()
    {
        if(terrainExplorer==null||SharedWorldMapActive)PollHumanPalette();
        if(!worldReady||world==null||world.Ecology==null)return;
        if(humanWorld!=world)
        {
            humanPlaying=false;humans=null;humanWorld=world;humanStep=null;lastHumanSelection=-2;atlasOpen=false;atlasSearchFocused=false;musicSimulationStarted=false;humanPlayback.AutoEra(2);
            humanCancellation?.Cancel();humanCancellation?.Dispose();humanCancellation=new System.Threading.CancellationTokenSource();
            humanHistoryProcess?.Dispose();humanHistoryProcess=null;humanHistoryReady=null;
            humanSession=null;humanPlaybackWork=null;
            if(!ReferenceEquals(officeholderDeathWorld,world)){officeholderDeathReports.Clear();officeholderDeathWorld=world;}
            cachedHistoryLegend=Array.Empty<HistoryLegendEntry>();cachedMapLabels=Array.Empty<HistoryLegendEntry>();cachedSettlementMarkers=Array.Empty<SettlementMarker[]>();cachedHeadlines=Array.Empty<ChronicleEvent>();legendState=null;legendEngine=null;
            var captured=world;var preparationToken=humanCancellation.Token;
            humanPreparation=Task.Run(()=>{var engine=new Prehistory(captured,preparationToken);var state=captured.Prehistory??engine.PrepareForagers(token:preparationToken);if(captured.Prehistory!=null)engine.Validate(state);preparationToken.ThrowIfCancellationRequested();return new HumanPreparation{Engine=engine,State=state};},preparationToken);
        }
        if(humanPreparation!=null&&humanPreparation.IsCompleted)
        {
            var task=humanPreparation;humanPreparation=null;
            try{var prepared=task.GetAwaiter().GetResult();humans=prepared.Engine;bool fresh=world.Prehistory==null;world.Prehistory=prepared.State;if(fresh){historyOverlay=HistoryOverlay.Civilizations;if(!Prehistory.Paleolithic(world.Prehistory)&&preferredTechnologyCeiling!=HistoricalTechnologyCeiling.Modern)world.Prehistory=humans.SetTechnologyCeiling(world.Prehistory,preferredTechnologyCeiling);}else if(world.Prehistory.History?.Modern!=null)preferredTechnologyCeiling=world.Prehistory.History.Modern.TechnologyCeiling;PrepareRegionalHistory();UpdateHumanPalette();}
            catch(Exception ex){error=ex.Message;humans=null;}
        }
        if(humanPlaybackWork!=null)
        {
            var work=humanPlaybackWork;work.Continue=screen=="Simulation"&&humanPlaying&&!simulationPaused&&!atlasOpen&&selectedEvent==null&&!saveDialog&&humanPlayback.Rate==work.Rate;
            var latest=work.Latest;if(latest!=null&&!ReferenceEquals(latest,world.Prehistory))CommitHumanPublication(latest);
        }
        if(humanStep!=null&&humanStep.IsCompleted)
        {
            var task=humanStep;var playbackWork=humanPlaybackWork;humanStep=null;humanPlaybackWork=null;
            try{CommitHumanPublication(task.GetAwaiter().GetResult());if(playbackWork?.Task==task){humanSession=playbackWork.Session;AcknowledgeOfficeholderDeaths(playbackWork);}calendarWorkIsPlay=false;}catch(Exception ex){error=ex.Message;humanPlaying=false;terrainExplorer?.Pause();}
        }
        if(humans==null)return;
        if(humanHistoryReady?.IsFaulted==true){error="History worker: "+humanHistoryReady.Exception.GetBaseException().Message;humanPlaying=false;humanHistoryReady=null;}
        if((terrainExplorer==null||SharedWorldMapActive)&&displayedWorld==world)RequestHistoryBorders();
        if((terrainExplorer==null||SharedWorldMapActive)&&(screen=="Simulation"||layer==Layer.Simulation)&&lastHumanSelection!=selectedCell)UpdateHumanPalette();
        double clockNow=Time.realtimeSinceStartupAsDouble,elapsed=humanClockSample==0?0:clockNow-humanClockSample;humanClockSample=clockNow;
        humanPlayback.World(world.Prehistory,CurrentMusicEra());
        bool run=screen=="Simulation"&&!atlasOpen&&selectedEvent==null&&!simulationPaused&&humanPlaying&&!Busy&&!saveDialog&&exportJob==null;
        if(humanHistoryProcess!=null&&humanPlayback.Rate>=200*SimulationTime.Year&&humanHistoryReady?.IsCompleted!=true)run=false;
        humanPlayback.Accumulate(elapsed,run);
        bool playingLocal=screen=="Simulation"&&!localTerrainCheck&&terrainExplorer!=null&&terrainExplorer.Ready&&!terrainExplorer.Paused&&!terrainExplorer.MapVisible&&!saveDialog;
        if(WorldGenPerformance.Enabled)playingLocal=false; // Fixed benchmark sun/weather/calendar; never advance a saved history.
        if(playingLocal)play.Accumulate(terrainExplorer.CampAdvanceSeconds(Math.Max(0,elapsed)));
        if(terrainExplorer!=null&&terrainExplorer.Ready)terrainExplorer.SetDaylight(terrainExplorer.LocalSolarHour,PlayCalendar.Seconds(play,SimulationTime.Seconds(world.Prehistory))/(double)SimulationTime.Year);
        long pending=playingLocal?(long)Math.Floor(play.PendingHistorySeconds):humanPlayback.Pending;
        bool localDue=playingLocal&&SimulationClockView.PlayPublicationDue(world.Prehistory,pending,clockNow-playPublicationAt);
        bool hasOfficeholderDeaths=ReferenceEquals(officeholderDeathWorld,world)&&officeholderDeathReports.Count>0;
        if((run||localDue||hasOfficeholderDeaths)&&humanStep==null&&(pending>0||hasOfficeholderDeaths))
        {
            var engine=humans;var state=engine.UpgradeScheduling(world.Prehistory);if(!state.Started){state=engine.Start(state);world.Prehistory=state;UpdateHumanPalette();}
            calendarWorkStarted=SimulationTime.Seconds(state);calendarWorkIsPlay=playingLocal||hasOfficeholderDeaths;if(playingLocal)playPublicationAt=clockNow;
            var slice=hasOfficeholderDeaths?new SimulationClockView.PlaybackSlice(0,1024,256):playingLocal?new SimulationClockView.PlaybackSlice(Math.Min(pending,SimulationTime.Day),1024,256):SimulationClockView.Publication((long)calendarWorkStarted,pending,humanPlayback.Rate);long seconds=slice.Seconds;int maximumEvents=slice.MaximumEvents;
            // Session validation/copies are background work too. Fine clocks
            // also use the private input: public validation is not a cheap tick.
            var reports=hasOfficeholderDeaths?officeholderDeathReports.Values.Select(m=>(Person:m.Person,Polity:m.OfficeholderPolity,Serial:m.OfficeholderPolitySerial,Due:m.OfficeholderDeathSeconds,Birth:m.OfficeholderDeath.Copy())).OrderBy(r=>r.Due).ToArray():null;
            var reusable=humanSession;var work=new HumanPlaybackWork{Rate=humanPlayback.Rate,SourceWorld=world};humanPlaybackWork=work;var token=humanCancellation.Token;
            var remote=!playingLocal&&!hasOfficeholderDeaths&&humanHistoryReady?.Status==TaskStatus.RanToCompletion?humanHistoryProcess:null;
            humanStep=work.Task=Task.Run(()=>{
                token.ThrowIfCancellationRequested();if(remote!=null)return remote.Advance(state,seconds,token,value=>work.Latest=value,()=>work.Continue);var session=reusable;
                if(session==null||!ReferenceEquals(session.LastSnapshot,state))session=new SimulationSession(engine,state);
                if(reports!=null)
                {
                    // Finish an owned publication before applying local facts.
                    // Pending reports stay saved until their result is adopted.
                    long due=reports.Max(r=>r.Due);
                    if(session.Seconds<due)state=session.AdvanceSeconds(Math.Min(due-session.Seconds,SimulationTime.Day),1024,token,256);
                    var applied=new List<long>();
                    foreach(var report in reports)if(report.Due<=session.Seconds)
                    {state=engine.RecordRegionalOfficeholderDeath(state,report.Polity,report.Serial,report.Birth,report.Due);applied.Add(report.Person);}
                    if(!ReferenceEquals(session.LastSnapshot,state))session=new SimulationSession(engine,state);
                    token.ThrowIfCancellationRequested();work.Session=session;work.AppliedOfficeholderDeaths=applied.ToArray();return state;
                }
                // Task-local ownership prevents an abandoned old-world worker
                // from installing/advancing the new world's session.
                work.Session=session;return session.AdvanceSeconds(seconds,maximumEvents,token,slice.MaximumGlobalWork);
            });
        }
    }
    void CommitHumanPublication(PrehistoryState next)
    {
        var prior=world.Prehistory;world.Prehistory=next;long committed=SimulationTime.Seconds(next),consumed=Math.Max(0,committed-(long)calendarWorkStarted);calendarWorkStarted=committed;
        if(calendarWorkIsPlay)play.Consume(consumed);else humanPlayback.Consume(consumed);if(!SameHumanDomain(prior,next)&&!Prehistory.Foraging(next))UpdateHumanPalette();
    }
    void PrepareRegionalHistory()
    {
        if(!Prehistory.Foraging(world.Prehistory)||Application.platform!=RuntimePlatform.WindowsPlayer)return;
        string executable=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"../TerrainWorker/WorldGen.Cli.exe"));if(!System.IO.File.Exists(executable))return;
        humanHistoryProcess=new RegionalHistoryProcess(executable,world,ReferenceEquals(terrainSnapshotWorld,world)?terrainSnapshotPath:null);
        var worker=humanHistoryProcess;var state=world.Prehistory;var token=humanCancellation.Token;humanHistoryReady=Task.Run(()=>worker.Prepare(state,token),token);
    }
    void OnApplicationQuit(){humanCancellation?.Cancel();humanHistoryProcess?.Dispose();}
    void UpdateHumanPalette()
    {
        RequestHistoryBorders();
        humanPalettePending=true;lastHumanSelection=selectedCell;
    }
    void PollHumanPalette()
    {
        if(PollRegionalMap())return;
        if(humanPaletteJob!=null&&humanPaletteJob.IsCompleted)
        {
            try{humanPaletteReady=humanPaletteJob.GetAwaiter().GetResult();humanPaletteUpload=0;}catch(Exception ex){error=ex.Message;}
            humanPaletteJob=null;
        }
        if(humanPaletteReady!=null)
        {
            var ready=humanPaletteReady;
            if(ready.World!=world||displayedWorld!=world||ready.Overlay!=historyOverlay||ready.Selection!=selectedCell||!palettes.TryGetValue(Layer.Simulation,out var texture)){humanSpareColors=ready.Colors;humanPaletteReady=null;}
            else
            {
                // CPU color calculations are background work. Bound native
                // texture copies per frame; the old GPU texture remains usable
                // until all rows are ready for one atomic Apply.
                int rows=Math.Min(64,texture.height-humanPaletteUpload);
                if(rows==64&&humanUploadBlock==null)humanUploadBlock=new Color32[64*2048];
                if(rows!=64&&(humanUploadTail==null||humanUploadTail.Length!=rows*2048))humanUploadTail=new Color32[rows*2048];
                var block=rows==64?humanUploadBlock:humanUploadTail;Array.Copy(ready.Colors,humanPaletteUpload*2048,block,0,block.Length);
                texture.SetPixels32(0,humanPaletteUpload,2048,rows,block);humanPaletteUpload+=rows;
                if(humanPaletteUpload==texture.height){texture.Apply(false,false);
                    if(ready.Landscape!=null)foreach(var item in ready.Landscape)
                    {
                        var replacement=new Texture2D(2048,item.Value.Length/2048,TextureFormat.RGBA32,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};replacement.SetPixels32(item.Value);replacement.Apply(false,true);
                        if(palettes.TryGetValue(item.Key,out var previous))Destroy(previous);palettes[item.Key]=replacement;historyLandscapeEpochs[item.Key]=ready.LandscapeEpoch;
                    }
                    if(ready.Landscape?.Count>0)ApplyCachedDisplay();humanSpareColors=humanColors;humanColors=ready.Colors;legendState=ready.State;legendEngine=humans;legendOverlay=ready.Overlay;legendSort=ready.Sort;cachedHistoryLegend=ready.Legend;cachedMapLabels=ready.MapLabels;cachedSettlementMarkers=ready.Markers;cachedHeadlines=ready.Headlines;humanPaletteReady=null;}
            }
        }
        if(!humanPalettePending||humanPaletteJob!=null||humanPaletteReady!=null||humans==null||humanColors==null||displayedWorld!=world)return;
        humanPalettePending=false;var captured=world;var state=world.Prehistory;var engine=humans;int selection=selectedCell;var overlay=historyOverlay;string sort=societySort;var baseline=humanColors;
        var colors=humanSpareColors!=null&&humanSpareColors.Length==baseline.Length?humanSpareColors:new Color32[baseline.Length];humanSpareColors=null;
        if(humanCodesScratch==null||humanCodesScratch.Length!=captured.Surface.Cells.Length)humanCodesScratch=new byte[captured.Surface.Cells.Length];var scratch=humanCodesScratch;
        long landscapeEpoch=LandscapeEpoch(state);bool linearLandscape=QualitySettings.activeColorSpace==ColorSpace.Linear;
        var landscapes=Prehistory.Foraging(state)?palettes.Keys.Where(candidate=>ForagerLandscape.Affected(candidate)&&(candidate==layer||candidate==Layer.Climate||candidate==Layer.Satellite||candidate==Layer.Ecoregions)&&(!historyLandscapeEpochs.TryGetValue(candidate,out long epoch)||epoch!=landscapeEpoch)).ToArray():Array.Empty<Layer>();
        humanPaletteJob=Task.Run(()=>{
            Array.Copy(baseline,colors,baseline.Length);var codes=PrehistoryView.Codes(captured,engine,state,selection,overlay,scratch);
            var display=HistoricalMapSnapshot.For(state);
            var tint=new System.Collections.Generic.Dictionary<long,Color32>();
            for(int i=0;i<codes.Length;i++)
            {
                colors[i].a=codes[i];int owner=display.ColorId(i,overlay);if(owner<0)continue;
                long tintKey=owner;
                if(!tint.TryGetValue(tintKey,out var rgb)){var v=SocietyView.OverlayColor(state,owner,overlay);rgb=new Color32((byte)Math.Round(v.X*255),(byte)Math.Round(v.Y*255),(byte)Math.Round(v.Z*255),0);tint.Add(tintKey,rgb);}
                colors[i].r=rgb.r;colors[i].g=rgb.g;colors[i].b=rgb.b;
            }
            var landscapeColors=new Dictionary<Layer,Color32[]>();
            foreach(var candidate in landscapes)
            {
                var values=GlobeView.CellValues(captured,candidate,history:state).Colors;var pixels=new Color32[baseline.Length];
                byte Channel(float value)=>(byte)Mathf.Clamp(Mathf.RoundToInt((linearLandscape?Mathf.GammaToLinearSpace(value):value)*255),0,255);
                for(int i=0;i<values.Length/3;i++)pixels[i]=new Color32(Channel(values[i*3]),Channel(values[i*3+1]),Channel(values[i*3+2]),255);
                landscapeColors[candidate]=pixels;
            }
            return new HumanPaletteResult{Landscape=landscapeColors,LandscapeEpoch=landscapeEpoch,World=captured,State=state,Selection=selection,Overlay=overlay,Sort=sort,Colors=colors,Headlines=SocietyView.Headlines(state,engine),Legend=SocietyView.Legend(state,overlay,sort,engine),MapLabels=SocietyView.MapLabels(captured,state,overlay,engine),Markers=SettlementMarkers.Build(state)};
        });
    }
    void StepHumans(int steps)
    {
        if(humans==null||humanStep!=null||world.Prehistory==null)return;
        if(!world.Prehistory.Started){if(screen!="Simulation")return;world.Prehistory=humans.Start(world.Prehistory);UpdateHumanPalette();}
        var engine=humans;var state=world.Prehistory;calendarWorkStarted=SimulationTime.Seconds(state);humanStep=Task.Run(()=>engine.Advance(state,steps));
    }
    void StepHumanEvent()
    {if(humans==null||humanStep!=null||world.Prehistory==null)return;if(!world.Prehistory.Started)world.Prehistory=humans.Start(world.Prehistory);humanPlaying=false;humanPlayback.Reset();var engine=humans;var state=engine.UpgradeScheduling(world.Prehistory);var reusable=humanSession;var work=new HumanPlaybackWork();humanPlaybackWork=work;calendarWorkStarted=SimulationTime.Seconds(state);humanStep=work.Task=Task.Run(()=>{var session=reusable;if(session==null||!ReferenceEquals(session.LastSnapshot,state))session=new SimulationSession(engine,state);work.Session=session;return session.AdvanceSeconds(session.NextEventDue-session.Seconds,1,humanCancellation.Token);});}
    void StartHumanWorld()
    {
        if(humans==null)return;
        try{WorldMeridian.Apply(play,world);if(!world.Prehistory.Started&&world.Prehistory.History?.Sky==null)world.Prehistory=humans.ConfigureCelestialHistory(world.Prehistory,play.Settings.Sky??CelestialSettings.Preset("No moons"));world.Prehistory=humans.Start(world.Prehistory);screen="Simulation";simulationTab="";simulationPaused=false;expandedInspection=false;layer=preferredLayer=Layer.Climate;satelliteOpacity=0;humanOverlayOpacity=1;historyOverlay=Prehistory.Paleolithic(world.Prehistory)?HistoryOverlay.Civilizations:HistoryOverlay.States;humanPlaying=false;SetProjection(Projection.Map);mapPan=Vector3.zero;mapZoom=1;centerLongitude=(float)play.PrimeMeridianLongitude;UpdateHumanPalette();Refresh();}catch(Exception ex){error=ex.Message;}
    }
    void FocusHumanOrigin()
    {
        if(humans==null)return;var patch=humans.Patches[world.Prehistory.Origin];var p=world.Surface.Cells[patch.Cells[patch.Cells.Length/2]].Position;
        float lon=(float)(Math.Atan2(p.Y,p.X)*180/Math.PI),lat=(float)(Math.Asin(p.Z)*180/Math.PI);
        if(projection==Projection.Globe){yaw=90-lon;pitch=-lat;}else centerLongitude=lon;
    }
    void DrawHumanSetup()
    {
        GUILayout.Label("Sapients",new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold});GUILayout.Label("Homo sapiens");
        if(humans==null){GUILayout.Label(worldReady?"Preparing human habitat…":"Generate the world to place humans");return;}
        GUILayout.Label(PrehistoryView.Status(humans,world.Prehistory));
        DrawTechnologyCeiling();
        GUI.enabled=!Busy&&humanStep==null&&!world.Prehistory.Started;
        GUILayout.BeginHorizontal();
        if(GUILayout.Button("Choose another")){PrepareHumanOrigin(humans.ChooseOrigin(++humanVariant));layer=preferredLayer=Layer.Simulation;FocusHumanOrigin();UpdateHumanPalette();Refresh();}
        bool valid=selectedCell>=0&&humans.CellPatch[selectedCell]>=0&&humans.Patches[humans.CellPatch[selectedCell]].Capacity>=25;
        GUI.enabled=GUI.enabled&&valid;
        if(GUILayout.Button("Move here")){PrepareHumanOrigin(humans.CellPatch[selectedCell]);layer=preferredLayer=Layer.Simulation;UpdateHumanPalette();Refresh();}
        GUILayout.EndHorizontal();GUI.enabled=true;
        if(GUILayout.Button("Show starting region")){layer=preferredLayer=Layer.Simulation;FocusHumanOrigin();UpdateHumanPalette();Refresh();}
    }
    void PrepareHumanOrigin(int origin)
    {
        var ceiling=world.Prehistory.History?.Modern?.TechnologyCeiling;
        world.Prehistory=humans.Prepare(origin);
        if(ceiling.HasValue)world.Prehistory=humans.SetTechnologyCeiling(world.Prehistory,ceiling.Value);
    }
    void DrawTechnologyCeiling()
    {
        if(world?.Prehistory?.History?.Modern==null)return;
        bool prior=GUI.enabled;GUI.enabled=prior&&humanStep==null;
        if(GUILayout.Button("Technology limit: "+world.Prehistory.History.Modern.TechnologyCeiling+" ▾"))technologyCeilingOpen=!technologyCeilingOpen;
        if(technologyCeilingOpen)foreach(HistoricalTechnologyCeiling ceiling in Enum.GetValues(typeof(HistoricalTechnologyCeiling)))if(GUILayout.Button(ceiling.ToString()))
        {preferredTechnologyCeiling=ceiling;var engine=humans;var state=world.Prehistory;calendarWorkStarted=SimulationTime.Seconds(state);humanStep=Task.Run(()=>engine.SetTechnologyCeiling(state,ceiling));technologyCeilingOpen=false;}
        GUI.enabled=prior;
    }
    void DrawHumanPlayback()
    {
        if(humans==null){GUILayout.Label("Preparing human habitat…");return;}
        var state=world.Prehistory;
        GUILayout.BeginHorizontal();GUILayout.Label(SimulationClockView.Date(state,humanPlayback.Rate));
        GUILayout.Label(SimulationClockView.Rate(humanPlayback.Rate));GUILayout.FlexibleSpace();
        if(GUILayout.Button(humanPlaying?"Pause":"Play")){if(!state.Started)StartHumanWorld();humanPlaying=!humanPlaying;}
        if(GUILayout.Button("Previous speed"))ChangeHumanSpeed(-1);
        if(GUILayout.Button("Next speed"))ChangeHumanSpeed(1);
        GUI.enabled=true;GUILayout.EndHorizontal();
    }
    System.Collections.IEnumerator CheckPrehistory()
    {
        string folder=Argument("--worldgen-prehistory-check","");System.IO.Directory.CreateDirectory(folder);
        System.Collections.IEnumerator PaletteReady(){double until=Time.realtimeSinceStartupAsDouble+60;while((humanPalettePending||humanPaletteJob!=null||humanPaletteReady!=null)&&Time.realtimeSinceStartupAsDouble<until)yield return null;if(humanPalettePending||humanPaletteJob!=null||humanPaletteReady!=null)throw new InvalidOperationException("Paleolithic map palette did not finish uploading");yield return null;}
        double deadline=Time.realtimeSinceStartupAsDouble+300;
        while((!worldReady||Busy||humans==null)&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
        if(humans==null||Busy){Debug.LogError("PREHISTORY CHECK initialization failed "+error);Application.Quit(1);yield break;}
        if(!Prehistory.Paleolithic(world.Prehistory)){Debug.LogError("PREHISTORY CHECK expected new Paleolithic default");Application.Quit(1);yield break;}
        SetProjection(Projection.Globe);FocusHumanOrigin();yield return null;
        var originPatch=humans.Patches[world.Prehistory.Origin];int originCell=originPatch.Cells[originPatch.Cells.Length/2];var point=world.Surface.Cells[originCell].Position;
        Pick(cameraView.WorldToScreenPoint(globe.transform.TransformPoint(new Vector3((float)point.X,(float)point.Z,(float)-point.Y))));
        if(selectedCell!=originCell){Debug.LogError("PREHISTORY CHECK globe picking mismatch "+selectedCell+" / "+originCell);Application.Quit(1);yield break;}
        layer=preferredLayer=Layer.Simulation;SetProjection(Projection.Map);gridSpacing=0;Refresh();UpdateHumanPalette();
        while(Busy)yield return null;
        yield return PaletteReady();yield return new WaitForEndOfFrame();CaptureHumanMap(System.IO.Path.Combine(folder,"starting-region.png"));yield return null;
        StartHumanWorld();historyOverlay=HistoryOverlay.Cultures;satelliteOpacity=0;ApplyCachedDisplay();StepHumans(50000/Prehistory.YearsPerStep(world.Prehistory));
        while(humanStep!=null)yield return null;
        yield return PaletteReady();yield return new WaitForEndOfFrame();CaptureHumanMap(System.IO.Path.Combine(folder,"year-50000.png"));yield return null;
        StepHumans(150000/Prehistory.YearsPerStep(world.Prehistory));while(humanStep!=null)yield return null;
        satelliteOpacity=.35f;ApplyCachedDisplay();selectedCell=humans.Patches[world.Prehistory.Origin].Cell;UpdateHumanPalette();
        yield return PaletteReady();yield return new WaitForEndOfFrame();CaptureHumanMap(System.IO.Path.Combine(folder,"year-200000.png"));yield return null;
        var checkpoint=world.Prehistory;
        humans.Validate(checkpoint);
        var rows=new System.Collections.Generic.List<string>();
        if(Debug.isDebugBuild){Debug.LogError("PREHISTORY CHECK ordinary player must not be a development build");Application.Quit(1);yield break;}
        foreach(var mode in new[]{HistoryOverlay.States,HistoryOverlay.Territories,HistoryOverlay.Cultures,HistoryOverlay.Technology,HistoryOverlay.Languages,HistoryOverlay.HumanSpecies})
        {
            historyOverlay=mode;selectedCell=humans.Patches[checkpoint.Origin].Cell;UpdateHumanPalette();
            yield return PaletteReady();yield return new WaitForEndOfFrame();
            var entries=SocietyView.Legend(checkpoint,mode);var codes=PrehistoryView.Codes(world,humans,checkpoint,overlay:mode);int painted=codes.Count(x=>x==235||x==50);
            bool political=mode==HistoryOverlay.States||mode==HistoryOverlay.Territories;
            if(political?(entries.Length!=0||painted!=0):(entries.Length==0||painted==0)){Debug.LogError("PREHISTORY CHECK incorrect overlay "+mode);Application.Quit(1);yield break;}
            if(mode==HistoryOverlay.Languages&&entries.Length<4){Debug.LogError("PREHISTORY CHECK long-run speech collapsed into one variety");Application.Quit(1);yield break;}
            CaptureHumanMap(System.IO.Path.Combine(folder,mode+"-map.png"));
            rows.Add(mode+": "+entries.Length+" legend entries; "+painted+" occupied cells");
        }
        historyOverlay=HistoryOverlay.Technology;detailsOpen=peoplesOpen=true;chronicleOpen=mapSettings=false;UpdateHumanPalette();yield return PaletteReady();
        var actualCard=CurrentSelectionCard();var actualSubject=HistoryAtlas.Selection(checkpoint,selectedCell,historyOverlay);
        var actualDocument=HistoryAtlas.Read(checkpoint,"technology",actualSubject.Id,world,humans);
        if(actualCard.Bars.Length!=24||!actualDocument.Sections.Any(x=>x.Bars&&x.Links.Length==24)){Debug.LogError("PREHISTORY CHECK visible technology card/atlas disconnected");Application.Quit(1);yield break;}
        yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder,"technology-hud.png"));for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
        OpenAtlas("technology",actualSubject.Id);for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder,"technology-atlas.png"));for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();atlasOpen=false;
        System.IO.File.WriteAllLines(System.IO.Path.Combine(folder,"overlay-checks.txt"),rows.Concat(new[]{"Development build: "+Debug.isDebugBuild,"Calendar: "+SimulationClockView.Date(checkpoint,humanPlayback.Rate),"Visible technology card:24 bars; atlas:24 adoption records; no state/territory aliases"}));
        var sampleCell=humans.Patches[checkpoint.Origin].Cell;var sampleA=humans.PaleolithicBandAt(checkpoint,sampleCell,4);var sampleB=humans.PaleolithicBandAt(checkpoint,sampleCell,4);
        if(checkpoint.History!=null||checkpoint.Society.Settlements.Length!=0||sampleA==null||StateHash.Compute(sampleA)!=StateHash.Compute(sampleB)||!CurrentHumanInspection().Contains("LOCAL KNOWLEDGE")){Debug.LogError("PREHISTORY CHECK Paleolithic state/inspection/band coherence failed");Application.Quit(1);yield break;}
        System.IO.File.WriteAllText(System.IO.Path.Combine(folder,"paleolithic-checks.txt"),"PASS new Paleolithic default; globe picking; real50k/200k playback; in-world Year calendar; distinct overlays and real technology panel; no development watermark; no later-age societies; deterministic local band; live knowledge inspection; actual map captures; binary checkpoint.\n");
        var saved=Task.Run(()=>WorldGen.Serialization.WorldFile.Write(world));while(!saved.IsCompleted)yield return null;
        if(saved.IsFaulted){Debug.LogError(saved.Exception);Application.Quit(1);yield break;}
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder,"prehistory.world"),saved.Result);
        System.IO.File.WriteAllText(System.IO.Path.Combine(folder,"state.json"),WorldGen.Serialization.WorldJson.Write(checkpoint));
        if(!Application.isBatchMode)
        {
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder,"simulation-hud.png"));
            for(int frame=0;frame<10;frame++)yield return new WaitForEndOfFrame();
        }
        Debug.Log("PREHISTORY CHECK PASS "+PrehistoryView.Status(humans,checkpoint));Application.Quit(checkpoint.Years==200000?0:1);
    }
    void CaptureHumanMap(string path,bool currentCamera=false)
    {
        var target=new RenderTexture(1600,1000,24);var priorRect=cameraView.rect;var priorPosition=cameraView.transform.position;float priorSize=cameraView.orthographicSize;
        bool priorOrthographic=cameraView.orthographic;var priorRotation=globe.transform.rotation;var priorTarget=cameraView.targetTexture;
        cameraView.targetTexture=target;cameraView.rect=new Rect(0,0,1,1);
        if(!currentCamera){cameraView.orthographic=true;cameraView.orthographicSize=1.3f;cameraView.transform.position=new Vector3(0,0,-3.2f);globe.transform.rotation=Quaternion.identity;}
        cameraView.Render();var active=RenderTexture.active;RenderTexture.active=target;var texture=new Texture2D(1600,1000,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1600,1000),0,0);texture.Apply();
        System.IO.File.WriteAllBytes(path,texture.EncodeToPNG());RenderTexture.active=active;cameraView.targetTexture=priorTarget;cameraView.rect=priorRect;cameraView.transform.position=priorPosition;cameraView.orthographicSize=priorSize;cameraView.orthographic=priorOrthographic;globe.transform.rotation=priorRotation;
        Destroy(texture);target.Release();Destroy(target);
    }
    async void CheckHistoricalResume()
    {
        try
        {
            string source=Argument("--worldgen-history-resume","");
            int years=int.Parse(Argument("--worldgen-history-years","37"));
            string secondsArgument=Argument("--worldgen-history-seconds","");
            bool benchmark=Environment.GetCommandLineArgs().Contains("--worldgen-history-benchmark");
            string roundtrip=Argument("--worldgen-history-save","");
            string workProfile=Argument("--worldgen-work-profile","");
            string hashProfile=Argument("--worldgen-hash-profile","");
            string loadProfile=Argument("--worldgen-load-profile","");
            string hash=await Task.Run(()=>{var loadWatch=System.Diagnostics.Stopwatch.StartNew();var loadRows=new System.Collections.Generic.List<string>{"stage,elapsedMilliseconds"};var w=WorldGen.Serialization.WorldFile.ReadFile(source,status:stage=>loadRows.Add(FormattableString.Invariant($"{stage},{loadWatch.Elapsed.TotalMilliseconds:F3}")));loadRows.Add(FormattableString.Invariant($"Complete,{loadWatch.Elapsed.TotalMilliseconds:F3}"));if(loadProfile.Length>0)System.IO.File.WriteAllLines(loadProfile,loadRows);
                if(hashProfile.Length>0){var rows=new System.Collections.Generic.List<string>{"stage,milliseconds"};foreach(var metric in SimulationHashProfile.Capture(w.Prehistory).OrderByDescending(m=>m.Milliseconds))rows.Add(FormattableString.Invariant($"{metric.Stage},{metric.Milliseconds:F3}"));System.IO.File.WriteAllLines(hashProfile,rows);}
                var engine=new Prehistory(w){MaximumWorkers=int.Parse(Argument("--worldgen-workers","4"))};var metrics=new System.Collections.Generic.List<SimulationWorkMetric>();if(workProfile.Length>0)engine.WorkObserver=metrics.Add;
                PrehistoryState s;
                if(Environment.GetCommandLineArgs().Contains("--worldgen-session-profile"))
                {
                    var session=new SimulationSession(engine,w.Prehistory);long target=session.Seconds+years*SimulationTime.Year;
                    while(session.Seconds<target){var slice=SimulationClockView.Publication(session.Seconds,target-session.Seconds,1000*SimulationTime.Year);session.AdvanceSeconds(slice.Seconds,slice.MaximumEvents,maximumGlobalWork:slice.MaximumGlobalWork);}
                    s=session.Snapshot();
                }
                else s=secondsArgument.Length>0?engine.AdvanceSeconds(w.Prehistory,long.Parse(secondsArgument)):engine.AdvanceYears(w.Prehistory,years);engine.Validate(s);
                if(workProfile.Length>0){var rows=new System.Collections.Generic.List<string>{"stage,count,totalMilliseconds,maxMilliseconds,meanMilliseconds"};foreach(var g in metrics.GroupBy(m=>m.Stage).OrderByDescending(g=>g.Sum(m=>m.Milliseconds)))rows.Add(FormattableString.Invariant($"{g.Key},{g.Count()},{g.Sum(m=>m.Milliseconds):F3},{g.Max(m=>m.Milliseconds):F3},{g.Average(m=>m.Milliseconds):F3}"));System.IO.File.WriteAllLines(workProfile,rows);}
                if(roundtrip.Length>0)
                {
                    w.Prehistory=s;var bytes=WorldGen.Serialization.WorldFile.Write(w);var restored=WorldGen.Serialization.WorldFile.Read(bytes);
                    string resumed=new Prehistory(restored).AdvanceYears(restored.Prehistory,37).Hash;
                    if(restored.Prehistory.Hash!=s.Hash||resumed!=engine.AdvanceYears(s,37).Hash)throw new InvalidOperationException("Native historical save/reload changed the checkpoint or its continuation.");
                    System.IO.File.WriteAllBytes(roundtrip,bytes);System.IO.File.WriteAllText(roundtrip+".resume-hash",resumed);
                    Debug.Log("HISTORY SAVE ROUNDTRIP PASS "+resumed);
                }
                if(benchmark){var current=w.Prehistory;var samples=new double[20];var watch=new System.Diagnostics.Stopwatch();for(int i=0;i<samples.Length;i++){watch.Restart();current=engine.AdvanceYears(current,1);samples[i]=watch.Elapsed.TotalMilliseconds;}Array.Sort(samples);Debug.Log($"HISTORY BENCHMARK {w.Surface.Cells.Length} cells: median {samples[10]:F1}ms, p95 {samples[18]:F1}ms per annual tick");}
                return s.Hash;});
            System.IO.File.WriteAllText(Argument("--worldgen-output",source+".replay-hash"),hash);
            Debug.Log("HISTORY RESUME PASS "+hash);Application.Quit(0);
        }
        catch(Exception ex){Debug.LogException(ex);Application.Quit(1);}
    }
    System.Collections.IEnumerator CheckHistoricalView()
    {
        string folder=Argument("--worldgen-output","");System.IO.Directory.CreateDirectory(folder);
        double deadline=Time.realtimeSinceStartupAsDouble+300;
        while((Busy||humans==null||!worldReady)&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
        if(Busy||humans==null){Debug.LogError("HISTORY VIEW failed: "+error);Application.Quit(1);yield break;}
        string unchangedCheckpoint=world.Prehistory.ComputeHash();
        if(double.TryParse(Argument("--worldgen-time-rate",""),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double captureRate))humanPlayback.SetRate(captureRate);
        screen="Simulation";humanPlaying=false;SetProjection(Projection.Map);mapPan=Vector3.zero;centerLongitude=0;
        while(Busy||borderLoading)yield return null;
        for(int frame=0;frame<5;frame++)yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder,"default-map-hud.png"));
        for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
        layer=preferredLayer=Layer.Climate;satelliteOpacity=.45f;humanOverlayOpacity=1;gridSpacing=30;Refresh();
        peoplesOpen=true;chronicleOpen=true;detailsOpen=true;mapSettings=false;
        foreach(var mode in new[]{HistoryOverlay.States,HistoryOverlay.Territories,HistoryOverlay.Provinces,HistoryOverlay.Religions,HistoryOverlay.Cultures,HistoryOverlay.Technology})
        {
            historyOverlay=mode;var entries=SocietyView.Legend(world.Prehistory,mode);selectedCell=entries.Length>0?entries[0].Cell:-1;UpdateHumanPalette();ApplyCachedDisplay();
            for(int frame=0;frame<12;frame++)yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder,mode.ToString()+"-hud.png"));
            CaptureHumanMap(System.IO.Path.Combine(folder,mode.ToString()+"-map.png"));
            for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
            if(mode==HistoryOverlay.States)foreach(string sort in new[]{"Population","Land area"})
            {
                societySort=sort;for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder,sort.Replace(" ","-")+"-ranking.png"));
                for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
            }
            societySort="Default";
        }
        OpenAtlas();
        for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder,"atlas-world.png"));
        for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
        atlasSection="Political centers";
        for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder,"atlas-population.png"));
        var atlasState=HistoryAtlas.Directory(world.Prehistory,"state").FirstOrDefault();
        if(atlasState!=null)
        {
            OpenAtlas("state",atlasState.Id);
            for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder,"atlas-state.png"));
            for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
            atlasSection="Diplomatic neighborhood";
            for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder,"atlas-diplomacy.png"));
            foreach(var section in new[]{"Political interests","Public priorities","Local resource potential","Climate and livelihoods","Diplomatic institutions","Nuclear capabilities"})
            {
                if(!atlasDocument.Sections.Any(x=>x.Title==section))continue;
                atlasSection=section;for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder,"atlas-"+section.ToLowerInvariant().Replace(' ','-')+".png"));
                for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
            }
        }
        foreach(var entry in new[]{("city","atlas-city"),("people","atlas-people"),("religion","atlas-religion"),("ruler","atlas-ruler"),("organization","atlas-organization")})
        {
            var record=HistoryAtlas.Directory(world.Prehistory,entry.Item1).FirstOrDefault();if(record==null)continue;
            OpenAtlas(record.Kind,record.Id);for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder,entry.Item2+".png"));
            for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
            string modelSection=entry.Item1=="city"?"Population and movement":entry.Item1=="people"?"Overseas communities":"";
            if(modelSection.Length>0&&atlasDocument.Sections.Any(s=>s.Title==modelSection))
            {
                atlasSection=modelSection;for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder,entry.Item2+"-model.png"));for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
            }
            if(entry.Item1=="people"&&atlasDocument.Sections.Any(s=>s.Title=="People and appearance"))
            {
                atlasSection="People and appearance";for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder,"atlas-appearance.png"));for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
            }
            if(entry.Item1=="organization")
            {
                atlasSection="Common finances";for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder,"atlas-organization-finances.png"));for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
            }
            if(atlasDocument.Sections.Any(s=>s.Title=="Recorded history"))
            {
                atlasSection="Recorded history";for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder,entry.Item2+"-history.png"));
            }
        }
        for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();atlasOpen=false;
        peoplesOpen=false;chronicleOpen=false;detailsOpen=false;selectedCell=-1;historyOverlay=HistoryOverlay.States;UpdateHumanPalette();
        for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder,"folded-hud.png"));
        for(int frame=0;frame<8;frame++)yield return new WaitForEndOfFrame();
        if(world.Prehistory.ComputeHash()!=unchangedCheckpoint){Debug.LogError("Atlas browsing changed the simulation checkpoint.");Application.Quit(1);yield break;}
        Debug.Log("HISTORY VIEW PASS "+world.Prehistory.Hash);Application.Quit(0);
    }
}
