using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    readonly bool detailBaseline=Environment.GetCommandLineArgs().Contains("--worldgen-detail-baseline");
    readonly bool legacyLoader=Environment.GetCommandLineArgs().Contains("--worldgen-loader-legacy");
    readonly bool legacyPlanRefresh=Environment.GetCommandLineArgs().Contains("--worldgen-plan-bootstrap-legacy");
    TerrainDetailOptions detailOptions=new TerrainDetailOptions();
    TerrainDetailEstimator detailEstimator;
    Task<Dictionary<TerrainTileKey,int>> detailPlan;
    CancellationTokenSource detailCancellation;
    int detailRevision=-1,detailGeneration,plannedPixels;float plannedFov;
    double detailX,detailZ,nextRequestAt,frameUploadMs,fogSafeRadius,terrainRevealRadius,forestRevealRadius,streamedFog=TerrainStreamingReveal.InitialDistance,fogCheckAt;
    bool detailDirty;double renderedStreamingFog=TerrainStreamingReveal.InitialDistance;
    TerrainQualityFootprint fogFootprint;
    TerrainCoverageFootprint loadingCoverage;
    readonly Dictionary<TerrainTileKey,double[]> backdrops=new Dictionary<TerrainTileKey,double[]>();
    struct BackdropEntry{public TerrainTileKey Key;public double[] Value;public int Order;}
    readonly List<BackdropEntry> backdropOrder=new List<BackdropEntry>();Comparison<BackdropEntry> backdropComparison;
    int backdropRevision,sortedBackdropRevision=-1;double sortedBackdropX=double.NaN,sortedBackdropZ=double.NaN;
    double backdropHorizonLead;int backdropHorizonLevel;
    public double StreamingFogDistance=>streamedFog;
    public bool DetailPlanning=>detailPlan!=null||detailDirty;
    bool ImmediateTerrain(TerrainTileKey key)=>detailBaseline?TerrainLod.Immediate(key,motion.X,motion.Z):TerrainLod.DistanceSquared(key,motion.X,motion.Z)<=Math.Pow(InitialViewReady?detailOptions.FullRadius(HorizontalScale):InitialEntryRadius,2);
    int WorkerLimit=>Math.Max(1,Math.Min(InitialViewReady?detailOptions.Workers:Math.Max(detailOptions.Workers,4),Math.Max(1,SystemInfo.processorCount-2)));
    // The entry screen is hidden until the complete forest/terrain view is
    // ready. Do not stretch that work across gameplay-sized frame slices.
    double StreamingUploadBudgetMs=>InitialViewReady?detailOptions.UploadBudgetMs:12;
    int StreamingInstallationLimit=>InitialViewReady?detailOptions.Installations:8;
    // Forest requests use the SAME worker permits. Completed forest payloads
    // awaiting their bounded install are no longer consuming a CPU permit
    // (including while the user has disabled their drawing).
    int RunningWorkerCount
    {get{
        int count=0;
        foreach(var work in jobs)if(legacyLoader||!work.Task.IsCompleted)count++;
        foreach(var work in scatterJobs)if(legacyLoader||!work.Task.IsCompleted)count++;
        count+=ActiveForestWorkers;
        if(animalPlan!=null&&!animalPlan.IsCompleted)count++;
        return count;
    }}
    int ActiveWorkerCount=>!legacyLoader&&jobs.Count+scatterJobs.Count>=WorkerLimit*2?
        Math.Max(RunningWorkerCount,WorkerLimit):RunningWorkerCount;
    bool reserveScatterFrame;double lastStreamingOpportunity;
    bool flightForestTurn=true;
    void ScheduleFlightBackground()
    {
        // At least one CPU lane remains for the active terrain. Alternate the
        // other lane between forest continuity and the approaching chart,
        // instead of starving either until every fine request has finished.
        bool chartDue=preparedFrame!=null&&ReanchorDistance>=ReanchorLimit*.65;
        if(chartDue&&ActiveWorkerCount<WorkerLimit-1)
            SchedulePreparedWork(reserveCurrentSlot:false,coveredFlight:true,nearOnly:true);
        if(ActiveWorkerCount>=WorkerLimit-1||forestJobs.Any(j=>!j.Task.IsCompleted)||jobs.Any(j=>j.Prepared!=null&&!j.Task.IsCompleted))return;
        long prior=TerrainBuildRequests;
        if(!flightForestTurn&&chartDue)SchedulePreparedWork(reserveCurrentSlot:true,coveredFlight:true);
        if(TerrainBuildRequests>prior){flightForestTurn=true;return;}
        if(ScheduleForestWork(coveredFlight:true)){flightForestTurn=false;return;}
        if(chartDue)SchedulePreparedWork(reserveCurrentSlot:true,coveredFlight:true);
    }
    // A necessary visible-set rebuild cannot be delayed when the camera turns.
    // Prefer a different frame for optional uploads, but guarantee an upload
    // opportunity every 100 ms even during uninterrupted fast movement.
    void ReserveScatterFrame()
    {
        reserveScatterFrame=false;
        if(!InitialViewReady)return;
        if(!WorldGenPerformance.SeparateStreamingAndScatter||scatter==null)return;
        double now=Time.realtimeSinceStartupAsDouble;
        bool rebuilding=ScatterRefreshDue;
        if(rebuilding&&now-lastStreamingOpportunity<.1)reserveScatterFrame=true;
        else lastStreamingOpportunity=now;
    }
    bool CanInstall=>!reserveScatterFrame&&!GroundPublicationPending&&installationsThisFrame<StreamingInstallationLimit&&(installationsThisFrame==0||frameUploadMs<StreamingUploadBudgetMs);
    bool CanRequest=>Time.realtimeSinceStartupAsDouble>=nextRequestAt;
    public string CheckStreamingState=>"error="+error+"; generation="+generation+"; jobs="+jobs.Count+"; done="+jobs.Count(j=>j.Task.IsCompleted)+"; matched="+jobs.Count(WorkMatchesCurrent)+"; detail="+(detailPlan?.Status.ToString()??"none")+"; installs="+StreamingInstallationLimit+"; y="+motion.Y+"; scatterInstall="+installingScatterAt+"/"+(installingScatter?.Source.Instances.Length??0)+" resident="+scatterChunks.Count+"; "+string.Join(" | ",jobs.Take(3).Select(j=>j.Key.X+","+j.Key.Z+","+j.Key.SizeM+"/"+j.Segments+" gen="+j.Generation+" "+j.Task.Status));
    void ResetDetailFrame()
    {
        detailCancellation?.Cancel();detailEstimator=new TerrainDetailEstimator(terrain,frame);
        detailDirty=true;backdrops.Clear();backdropRevision++;renderedStreamingFog=streamedFog=TerrainStreamingReveal.InitialDistance;fogSafeRadius=terrainRevealRadius=forestRevealRadius=0;fogCheckAt=0;fogFootprint=null;loadingCoverage=null;
    }
    Dictionary<TerrainTileKey,int> InitialDetailPlan(double x,double z,double altitude)
    {
        if(detailBaseline)return TerrainLod.Plan(x,z,altitude,viewDistance,HorizontalScale);
        var options=detailOptions.Copy();options.ViewDistanceM=viewDistance;TerrainDiagnostics.Detail(options);
        // Start with the canonical height field's eight-metre spacing. Normal
        // requested render refinement follows once the player can move.
        if(!InitialViewReady)options.FinestSegments=Math.Min(options.FinestSegments,Math.Max(8,Mathf.NextPowerOfTwo((int)Math.Ceiling(TerrainLod.BaseSizeM*HorizontalScale/HyperAmplification.FinestSpacingM))));
        return TerrainAdaptiveLod.Plan(x,z,altitude,HorizontalScale,options,(_,__)=>0,Screen.height,view.fieldOfView);
    }
    bool CanAdoptTerrainDetailPlan()
    {
        if(detailBaseline||detailPlan==null||!detailPlan.IsCompleted||detailPlan.IsFaulted||detailPlan.IsCanceled||detailGeneration!=generation)return false;
        double ageDistance=Math.Max(Math.Abs(detailX-motion.X),Math.Abs(detailZ-motion.Z));
        return ageDistance<=Math.Max(detailOptions.FullRadius(HorizontalScale),Math.Abs(HeightAboveGround));
    }
    void PollTerrainDetail()
    {
        if(detailRevision!=TerrainVideoOptions.Revision)
        {
            detailRevision=TerrainVideoOptions.Revision;detailOptions=TerrainVideoOptions.Current.Copy();
            viewDistance=Math.Min(detailOptions.ViewDistanceM,MaximumViewDistance);SetFog();
            CancelPreparedFrame();RefreshWanted(resetDetail:true);
        }
        if(detailBaseline){detailDirty=false;return;}
        if(plannedPixels!=Screen.height||Math.Abs(plannedFov-view.fieldOfView)>.1)
        {plannedPixels=Screen.height;plannedFov=view.fieldOfView;detailDirty=true;}
        if(detailPlan!=null&&detailPlan.IsCompleted)
        {
            detailLongest=Math.Max(detailLongest,(Time.realtimeSinceStartupAsDouble-detailStarted)*1000);
            if(detailPlan.IsFaulted)
            {
                var fault=detailPlan.Exception.GetBaseException();
                if(!(detailCancellation?.IsCancellationRequested==true&&fault is OperationCanceledException))
                {Debug.LogWarning("Terrain detail plan failed: "+detailPlan.Exception);error=fault.Message;debugOpen=true;}
            }
            else if(!detailPlan.IsCanceled&&detailGeneration==generation)
            {
                if(CanAdoptTerrainDetailPlan())
                {
                    detailAccepted++;
                    AdoptDetailPlan(TerrainStreamingPlan.ProtectNear(detailPlan.Result,motion.X,motion.Z,HorizontalScale,detailOptions.ProtectedRadius(HorizontalScale,HeightAboveGround),detailOptions.FinestSegments));
                }
                else {detailStale++;detailDirty=true;}
            }
            detailPlan=null;detailCancellation?.Dispose();detailCancellation=null;
        }
        if(detailPlan!=null||!detailDirty||!InitialViewReady)return;
        ScheduleTerrainDetailPlan();
    }
    // Captured job inputs belong to scheduling, not every idle polling frame.
    void ScheduleTerrainDetailPlan()
    {
        detailDirty=false;detailGeneration=generation;detailX=motion.X;detailZ=motion.Z;
        detailStarted=Time.realtimeSinceStartupAsDouble;
        double x=motion.X,z=motion.Z,altitude=HeightAboveGround,scale=HorizontalScale;
        var options=detailOptions.Copy();options.ViewDistanceM=viewDistance;TerrainDiagnostics.Detail(options);
        var previous=new Dictionary<TerrainTileKey,int>(wanted);var estimator=detailEstimator;
        int pixels=Screen.height;double fov=view.fieldOfView;
        detailCancellation=CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);var token=detailCancellation.Token;
        // Small profile/error metadata only, not mesh buffers in Unity's managed heap.
        detailPlan=Task.Run(()=>TerrainAdaptiveLod.Plan(x,z,altitude,scale,options,estimator.Error,pixels,fov,previous,token),token);
    }
    void AdoptDetailPlan(Dictionary<TerrainTileKey,int> plan)
    {
        wanted=plan;wantedEdges.Clear();foreach(var p in terrainEdgeWorkspace.Build(wanted))wantedEdges.Add(p.Key,p.Value);
        priority.Clear();priority.AddRange(wanted.Keys);
        foreach(var job in jobs)if(job.Prepared==null&&!job.Prefetch&&!job.Backdrop&&!WorkMatchesCurrent(job))job.Cancellation?.Cancel();
        SortTerrainPriority(streaming:true,breakTies:false);
    }
    void PlanBackdrop()
    {
        backdrops.Clear();backdropRevision++;
        // Cold terrain plus its forest needs several seconds of headroom at
        // aircraft speed; two seconds exposed the next coarse horizon tile.
        // Only coarse coverage grows; detailed terrain and forest ranges do not.
        double speed=Math.Sqrt(streamingVX*streamingVX+streamingVZ*streamingVZ);
        backdropHorizonLead=motion.Flying&&plannedAltitude>80?Math.Min(8192,speed*6):0;
        backdropHorizonLevel=0;
        foreach(var pair in TerrainStreamingPlan.Coverage(motion.X,motion.Z,HorizontalScale,viewDistance,backdropHorizonLead))
        {
            double step=pair.Key.SizeM/pair.Value;backdrops.Add(pair.Key,new[]{step,step,step,step});
            backdropHorizonLevel=Math.Max(backdropHorizonLevel,pair.Key.Level);
        }
    }
    bool BackdropNeeded(TerrainTileKey key,bool absentOnly=false)
    {
        double spacing=backdrops.TryGetValue(key,out var edges)?edges[0]:double.PositiveInfinity;
        foreach(var p in wanted)if(Overlaps(key,p.Key))
        {
            if(tiles.TryGetValue(p.Key,out var exact)&&!exact.CoverageOnly&&exact.Segments==p.Value)continue;
            if(!HasResidentCoverage(p.Key,absentOnly?double.PositiveInfinity:spacing))return true;
        }
        double range=viewDistance+backdropHorizonLead;
        return motion.Flying&&backdropHorizonLead>0&&key.Level==backdropHorizonLevel&&
            TerrainLod.DistanceSquared(key,motion.X,motion.Z)<=range*range&&!HasResidentCoverage(key);
    }
    bool HasResidentCoverage(TerrainTileKey key,double maximumSpacing=double.PositiveInfinity)
    {
        for(int depth=0;depth<24-key.Level;depth++)
        {
            var ancestor=new TerrainTileKey(key.X>>depth,key.Z>>depth,key.Level+depth,key.Scale);
            if(tiles.TryGetValue(ancestor,out var tile)&&ancestor.SizeM/tile.Segments<=maximumSpacing*1.000001)return true;
        }
        return false;
    }
    void ScheduleBackdrop(bool flightPriority=false)
    {
        if(detailBaseline)return;
        // Complete the starting ground's canonical CPU tree chunks before
        // distant fallback meshes compete for their worker/cache capacity.
        // Larger starting tiles that actually need forest pages keep the
        // existing backdrop path those pages may depend on.
        if(!InitialViewReady&&InitialGroundUsesNearTrees)return;
        bool coveredFlight=motion.Flying&&HeightAboveGround>80&&CenterReady;
        if(((!flightPriority||!coveredFlight)&&NearTerrainPending())||!CanRequest)return;
        // Coarse background charts do not satisfy the requested-quality reveal
        // gate. Fill the first visible neighbourhood before spending the same
        // limited lanes on distant fallback charts.
        if(InitialViewReady&&!coveredFlight&&!legacyLoader&&terrainRevealRadius<Math.Min(600,viewDistance*.75))return;
        if(sortedBackdropRevision!=backdropRevision)
        {
            backdropOrder.Clear();int order=0;foreach(var p in backdrops)backdropOrder.Add(new BackdropEntry{Key=p.Key,Value=p.Value,Order=order++});
        }
        if(sortedBackdropRevision!=backdropRevision||sortedBackdropX!=motion.X||sortedBackdropZ!=motion.Z)
        {
            if(backdropComparison==null)backdropComparison=CompareBackdrop;
            backdropOrder.Sort(backdropComparison);sortedBackdropRevision=backdropRevision;sortedBackdropX=motion.X;sortedBackdropZ=motion.Z;
        }
        // Reserve at most half the lanes for cheap outward coverage. A single
        // request after forest scheduling could be starved by long forest/fine
        // jobs; filling every lane would delay the nearby forest in large views.
        double largestBackdrop=0;
        foreach(var p in backdropOrder)largestBackdrop=Math.Max(largestBackdrop,p.Key.SizeM);
        double coarseBoundary=Math.Min(4096,largestBackdrop*.5);
        int coarseRunning=0,fineRunning=0;
        // The limit is concurrent work, not a fresh allowance every frame.
        // Otherwise repeated calls can occupy every lane with far backdrops.
        foreach(var job in jobs)if(job.Prepared==null&&job.Backdrop&&!job.Task.IsCompleted)
        {if(job.Key.SizeM>coarseBoundary)coarseRunning++;else fineRunning++;}
        for(int pass=0;pass<(flightPriority?2:1);pass++)
        {
            // A long canonical-neighbourhood build cannot monopolize the
            // cheap missing-horizon lane. Small pools start a quality fallback
            // only after coarse coverage has had its turn.
            if(flightPriority&&pass==1&&WorkerLimit<3&&coarseRunning>0)continue;
            int allowance=flightPriority?1-(pass==0?coarseRunning:fineRunning):Math.Max(1,WorkerLimit/2)-coarseRunning-fineRunning;
            if(allowance<=0)continue;
            int requested=0;
            foreach(var p in backdropOrder)
            {
                if((flightPriority&&pass==0?RunningWorkerCount:ActiveWorkerCount)>=WorkerLimit)return;
                if(!InitialViewReady&&TerrainLod.DistanceSquared(p.Key,motion.X,motion.Z)>InitialEntryRadius*InitialEntryRadius)continue;
                if(flightPriority&&((p.Key.SizeM>coarseBoundary)!=(pass==0)))continue;
                if(tiles.ContainsKey(p.Key)||HasChartTerrainJob(p.Key)||!BackdropNeeded(p.Key,flightPriority&&pass==0))continue;
                RequestTerrain(p.Key,(int)Math.Round(p.Key.SizeM/p.Value[0]),p.Value,backdrop:true);
                if(flightPriority&&pass==0)coarseRunning++;
                if(++requested>=allowance)break;
            }
        }
    }
    int CompareBackdrop(BackdropEntry a,BackdropEntry b)
    {
        int byDistance=TerrainLod.DistanceSquared(a.Key,motion.X,motion.Z).CompareTo(TerrainLod.DistanceSquared(b.Key,motion.X,motion.Z));
        if(byDistance!=0)return byDistance;
        // Several containing tiles all have zero gap. Entry needs the small
        // surrounding support tile before a fifty-kilometre horizon tile.
        if(!InitialViewReady){int bySize=a.Key.SizeM.CompareTo(b.Key.SizeM);if(bySize!=0)return bySize;}
        return a.Order.CompareTo(b.Order);
    }
    bool HasChartTerrainJob(TerrainTileKey key)
    {foreach(var job in jobs)if(job.Prepared==null&&job.Key.Equals(key))return true;return false;}
    void UpdateStreamingFog()
    {
        long traceStarted=WorldGenPerformance.TraceBegin();try{UpdateStreamingFogBody();}finally{WorldGenPerformance.TraceEnd(5,traceStarted);}
    }
    void UpdateStreamingFogBody()
    {
        if(detailBaseline){renderedStreamingFog=streamedFog=viewDistance*.98;SetFog();return;}
        double now=Time.realtimeSinceStartupAsDouble;
        if(now>=fogCheckAt)
        {
            fogCheckAt=now+.15;double limit=viewDistance*.98;
            if(loadingCoverage==null)loadingCoverage=new TerrainCoverageFootprint(tiles.Keys);
            // Loading fog hides absent complete chunks. A resident coarse
            // terrain+forest representation already fills the view; waiting
            // for requested fine spacing would fog out an otherwise valid
            // landscape as soon as the camera climbs above the local LOD ring.
            double gap=loadingCoverage.NearestGap(priority,motion.X,motion.Z,limit/.94);
            terrainRevealRadius=Math.Min(limit,gap*.94);
            forestRevealRadius=TreeRevealDistance(limit);
            double safe=Math.Min(terrainRevealRadius,forestRevealRadius);
            fogSafeRadius=Math.Max(8,safe);
        }
        // Readiness gates NEW reveal only. Walking into a finer LOD request or
        // replacing a forest page must not pull the whole visible world inward.
        // A late product uses its local transition instead of restarting fog.
        streamedFog=TerrainStreamingReveal.Advance(streamedFog,fogSafeRadius,viewDistance*.98,Time.unscaledDeltaTime,TerrainVideoOptions.LoadingFogSeconds);
        renderedStreamingFog=TerrainStreamingReveal.Smooth(renderedStreamingFog,TerrainVideoOptions.LoadingFog?streamedFog:viewDistance*.98,Time.unscaledDeltaTime,TerrainVideoOptions.LoadingFogSeconds);
        SetFog();
    }
}
