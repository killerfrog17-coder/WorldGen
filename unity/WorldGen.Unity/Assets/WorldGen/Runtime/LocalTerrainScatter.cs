using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
#if DEVELOPMENT_BUILD
    static readonly Unity.Profiling.ProfilerMarker scatterCorrectionMarker=new Unity.Profiling.ProfilerMarker("WorldGen.ScatterTerrainCorrection"),scatterInstallMarker=new Unity.Profiling.ProfilerMarker("WorldGen.ScatterInstallSlice"),scatterFullProjectionMarker=new Unity.Profiling.ProfilerMarker("WorldGen.ScatterFullProjection"),scatterGroupMarker=new Unity.Profiling.ProfilerMarker("WorldGen.ScatterGroupPreparation");
#endif
    sealed class ScatterWork { public ScatterKey Key;public Task<ScatterPatch> Task;public bool TreesIncluded,ArtRequested; }
    readonly HashSet<int> requestedTreePrototypes=new HashSet<int>();
    void PrepareScatterArt(ScatterWork work)
    {
        if(work.ArtRequested||!work.Task.IsCompletedSuccessfully)return;work.ArtRequested=true;
        if(!TerrainVideoOptions.TreeRebuild)return;
        foreach(var plant in work.Task.Result.Instances)
            if(plant.Kind==ScatterKind.GeneratedTree)
            {
                int code=LocalTreePrototype.PrototypeCode(plant.Variant);
                if(requestedTreePrototypes.Add(code))StartCoroutine(LocalTreePrototype.Prepare(code));
            }
    }
    bool ScatterArtReady(ScatterPatch source)
    {
        if(!TerrainVideoOptions.TreeRebuild)return true;
        foreach(var plant in source.Instances)
            if(plant.Kind==ScatterKind.GeneratedTree&&!LocalTreePrototype.IsPrepared(LocalTreePrototype.PrototypeCode(plant.Variant)))return false;
        return true;
    }
    sealed class ScatterGroup {public Bounds Bounds,RootBounds;public int[] Indices;public ScatterKind Kind;public double MaximumWidth;public bool Trees,ForestOwned;public int ForestEpoch=-1,MaximumGroundLevel;}
    struct ScatterAdmission {public int Index,Lod;public float Low,High;public bool ShadowOnly;}
    struct ScatterCounts {public int Objects,Specialists,Mid,Trees,Frustum,Terrain,Shadow;}
    sealed class ScatterChunk { public readonly List<ScatterAdmission> Admissions=new List<ScatterAdmission>();public ScatterCounts AdmissionCounts;public readonly List<ScatterGroup> RangeGroups=new List<ScatterGroup>();public Vector3 RangeEye;public int RangeStamp,RangeOmitted,RootRevision;public bool RangeValid,TreesIncluded;public BurstChunk Burst;public ScatterPatch Source;public Matrix4x4[] Matrices;public Vector3[] Roots;public int[] GroundLevels;public Bounds[] Bounds;public Bounds AllBounds;public ScatterGroup[] Groups;public LocalTerrainFrame GroupsFrame; public float Born; }
    sealed class ArtPart { public Mesh Mesh;public Material Material;public int Submesh;public Matrix4x4 Local; }
    sealed class ArtModel { public ArtPart[] Parts;public Matrix4x4 Scale; public bool IdentityScale,Fades;public double LastUsed;public bool Generated;public int TreeCode;public bool TreeBake,TreeQueued,TreeBaked,TreeStand,TreeCluster;public Texture2DArray TreeColour,TreeNormal; }
    sealed class DrawBatch
    {
        // Nonuniform scale needs both transform and inverse; stay below the platform's 511-instance limit.
        public readonly Matrix4x4[] Matrices=new Matrix4x4[256];public readonly Vector4[] Colors=new Vector4[256];
        public readonly Vector4[] Fades=new Vector4[256];
        public readonly ulong[] SourceIds=new ulong[256];
        public readonly List<float> WindSlots=new List<float>(256);public bool SharedWind;public float WindFlex;
        public readonly List<Vector4> UsedColors=new List<Vector4>(256),UsedFades=new List<Vector4>(256);
        public readonly MaterialPropertyBlock Properties=new MaterialPropertyBlock();public int Count;public long Key;public bool CompactProperties;public ArtModel Model;public ShadowCastingMode Shadows;public Bounds Bounds;
        public Matrix4x4[][] PartMatrices;
    }
    long scatterAppendAllocations,scatterAppendBuilds;
    bool scatterTreeShadowProxies,scatterCoarseTreeShadows;
    bool ScatterReplacesTreeShadow(in ScatterInstance p)=>p.Kind==ScatterKind.GeneratedTree&&scatterTreeShadowProxies&&
        (scatterCoarseTreeShadows||treeShadowMeshes.ContainsKey(TreeFlora.RenderCode(p.Variant)));
    LocalScatter scatter;LocalTerrainArtSet artSet;Texture2DArray[] generatedGround;
    Texture2DArray treeLeaves;
    readonly Dictionary<long,Material> treeMaterials=new Dictionary<long,Material>();
    readonly Dictionary<int,V> treePigments=new Dictionary<int,V>();
    readonly Dictionary<int,V> reedFarPigments=new Dictionary<int,V>();
    readonly Dictionary<Shader,bool> treeSurfaceShaders=new Dictionary<Shader,bool>();
    bool IsTreeSurfaceShader(Shader shader)
    {
        if(!treeSurfaceShaders.TryGetValue(shader,out bool matches))
        {matches=shader.name=="WorldGen/TreeSurface2";treeSurfaceShaders.Add(shader,matches);}
        return matches;
    }
    V TreePigment(int code){code&=~7;if(!treePigments.TryGetValue(code,out var pigment)){pigment=new TreeMorphology(code).Leaf;treePigments.Add(code,pigment);}return pigment;}
    V ReedFarPigment(int code){code&=~(3|MidFlora.TidalEmergentBit);if(!reedFarPigments.TryGetValue(code,out var pigment)){pigment=new MidMorphology(code).Leaf;reedFarPigments.Add(code,pigment);}return pigment;}
    sealed class GroundChanges : HashSet<TerrainTileKey>
    {
        readonly Dictionary<TerrainTileKey,TerrainHeightChange> partial=new Dictionary<TerrainTileKey,TerrainHeightChange>();
        public new void Clear(){base.Clear();partial.Clear();}
        public new bool Add(TerrainTileKey key){partial.Remove(key);return base.Add(key);}
        public bool Add(TerrainTileKey key,Tile before,Tile after)
        {
            if(before==null||before.Heights==null||after.Heights==null||before.Segments!=after.Segments){Add(key);return true;}
            var changed=TerrainHeightChange.Compare(before.Heights,after.Heights,after.Segments);if(changed==null)return false;
            Add(key,changed);return true;
        }
        public void Add(TerrainTileKey key,TerrainHeightChange changed)
        {
            if(Contains(key))
            {if(partial.TryGetValue(key,out var previous))previous.Union(changed);}
            else{base.Add(key);partial[key]=changed;}
        }
        public bool Affects(TerrainTileKey key,double x,double z,double margin)
        {
            double size=key.SizeM,x0=key.X*size,z0=key.Z*size;
            if(x<x0-margin||x>x0+size+margin||z<z0-margin||z>z0+size+margin)return false;
            if(!partial.TryGetValue(key,out var changed))return true;
            double step=size/changed.Segments;return changed.Affects((x-x0)/step,(z-z0)/step,margin/step);
        }
    }
    readonly GroundChanges scatterGroundChanges=new GroundChanges();
    readonly Dictionary<ScatterKey,ScatterChunk> scatterChunks=new Dictionary<ScatterKey,ScatterChunk>();
    readonly Dictionary<ScatterKey,ForestRevealBounds> scatterRevealBounds=new Dictionary<ScatterKey,ForestRevealBounds>();
    readonly ScatterPriority scatterDistanceOrder=new ScatterPriority();
    readonly List<ScatterWork> scatterJobs=new List<ScatterWork>();readonly HashSet<ScatterKey> scatterWanted=new HashSet<ScatterKey>();readonly List<ScatterKey> scatterPriority=new List<ScatterKey>();
    readonly Dictionary<long,ArtModel> scatterArt=new Dictionary<long,ArtModel>();readonly List<Mesh> ownedScatterMeshes=new List<Mesh>();readonly List<Material> ownedScatterMaterials=new List<Material>();
    readonly List<DrawBatch> drawBatches=new List<DrawBatch>();readonly List<DrawBatch> batchPool=new List<DrawBatch>();
    readonly Dictionary<(long,int),DrawBatch> activeScatterBatches=new Dictionary<(long,int),DrawBatch>();
    ScatterChunk installingScatter;ScatterKey installingScatterKey;LocalTerrainFrame installingScatterFrame;int installingScatterAt;
    double installingScatterOriginX,installingScatterOriginZ;
    readonly Queue<int> installingScatterRechecks=new Queue<int>();bool[] installingScatterDirty;
    readonly HashSet<ScatterKind> prefabScatterKinds=new HashSet<ScatterKind>();
    double scatterX=double.NaN,scatterZ,scatterAltitude,lastBatchTime;bool scatterDirty=true;int scatterGroundRevision,projectedGroundRevision;
    Light precedingSun,localSun;AmbientMode precedingAmbient;Color precedingSky,precedingEquator,precedingGround;bool lightingSaved;double nextDaylightAt;
    public int ScatterObjects { get;private set; }
    public int ScatterDrawCalls { get;private set; }
    public int ScatterChunks=>scatterChunks.Count;
    public int SpecialistObjects {get;private set;}
    public int MidPlantObjects {get;private set;}
    public int GeneratedTreeObjects {get;private set;}
    static bool IsSpecialist(ScatterKind kind)=>kind==ScatterKind.Herb||kind==ScatterKind.Fungus;
    static long ScatterArtKey(ScatterKind kind,int variant,int lod)=>((long)(uint)variant<<8)|((long)(int)kind<<2)|(uint)lod|(kind==ScatterKind.GeneratedTree&&TerrainVideoOptions.TreeRebuild?1L<<48:0);
    public bool ScatterReady=>scatter!=null&&scatterWanted.All(k=>scatterChunks.ContainsKey(k));
    public bool ScatterEnabled=true;
    void InitializeScatter()
    {
        var initialization=WorldGenPerformance.TraceEnabled?System.Diagnostics.Stopwatch.StartNew():null;
        scatter=scatter??new LocalScatter(terrain,HorizontalScale);artSet=Resources.Load<LocalTerrainArtSet>("LocalTerrainArtSet");
        if(artSet!=null&&artSet.Scatter!=null)foreach(var binding in artSet.Scatter)
            if(binding!=null&&(binding.Near!=null||binding.Middle!=null||binding.Far!=null))prefabScatterKinds.Add(binding.Kind);
        if(artSet!=null&&artSet.GroundMaterial!=null){var replacement=new Material(artSet.GroundMaterial);Destroy(landMaterial);landMaterial=replacement;SetFog();}
        bool groundArt=artSet!=null&&artSet.Albedo!=null&&artSet.Normals!=null&&artSet.Masks!=null&&artSet.Albedo.depth>=8&&artSet.Normals.depth>=8&&artSet.Masks.depth>=8;
        if(!groundArt)generatedGround=LocalGroundTextures.Create();
        landMaterial.SetTexture("_GroundAlbedo",groundArt?artSet.Albedo:generatedGround[0]);
        landMaterial.SetTexture("_GroundNormals",groundArt?artSet.Normals:generatedGround[1]);
        landMaterial.SetTexture("_GroundMasks",groundArt?artSet.Masks:generatedGround[2]);
        if(portableItemMaterial!=null)portableItemMaterial.SetTexture("_UrbanSoil",landMaterial.GetTexture("_GroundAlbedo"));
        landMaterial.SetFloat("_TextureMetres",artSet==null?2:Math.Max(.05f,artSet.TextureRepeatMetres));
        landMaterial.SetFloat("_RockLayers",groundArt&&artSet.Albedo.depth<14?0:1);
        bool cliffArt=artSet!=null&&artSet.CliffAlbedo!=null&&artSet.CliffNormals!=null&&artSet.CliffAlbedo.depth==2&&artSet.CliffNormals.depth==2;
        landMaterial.SetFloat("_CliffLayers",cliffArt?1:0);
        if(cliffArt){landMaterial.SetTexture("_CliffAlbedo",artSet.CliffAlbedo);landMaterial.SetTexture("_CliffNormals",artSet.CliffNormals);}
        InitializeGroundFloraMaterials();
        double materialsMs=initialization?.Elapsed.TotalMilliseconds??0;
        precedingSun=RenderSettings.sun;precedingAmbient=RenderSettings.ambientMode;precedingSky=RenderSettings.ambientSkyColor;precedingEquator=RenderSettings.ambientEquatorColor;precedingGround=RenderSettings.ambientGroundColor;lightingSaved=true;
        var lightRoot=new GameObject("Local sunlight",typeof(Light));lightRoot.transform.SetParent(transform,false);lightRoot.transform.rotation=Quaternion.Euler(48,-35,0);
        var sun=localSun=lightRoot.GetComponent<Light>();sun.type=LightType.Directional;sun.color=new Color(1,.95f,.85f);sun.intensity=2.3f;sun.shadows=LightShadows.Soft;sun.shadowBias=.035f;sun.shadowNormalBias=.2f;sun.cullingMask=1<<30;
        RenderSettings.sun=sun;RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.43f,.52f,.64f);RenderSettings.ambientEquatorColor=new Color(.3f,.32f,.28f);RenderSettings.ambientGroundColor=new Color(.16f,.17f,.13f);
        InitializeSky();
        if(initialization!=null)Debug.Log("ENTRY scatter initialization materials="+materialsMs.ToString("F1")+" sky="+(initialization.Elapsed.TotalMilliseconds-materialsMs).ToString("F1")+"ms");
    }
    void ResetScatterFrame()
    {
        if(scatter==null)return;scatterX=double.NaN;
        skyPoseReady=sunPoseWritten=false;nextDaylightAt=0;
        sunObserverReady=false;sunMotionBody=int.MinValue;SunShadowsHeld=false;
        // Texture phase remains planet-addressed across floating origins and chart changes.
        double modulus=1024;V p=frame.Origin*(frame.RadiusM+frame.AltitudeM);
        landMaterial.SetVector("_TextureAnchor",new Vector4((float)(p.X%modulus),(float)(p.Y%modulus),(float)(p.Z%modulus),0));
        landMaterial.SetVector("_PlanetEast",new Vector4((float)frame.East.X,(float)frame.East.Y,(float)frame.East.Z,0));
        landMaterial.SetVector("_PlanetNorth",new Vector4((float)frame.North.X,(float)frame.North.Y,(float)frame.North.Z,0));
        landMaterial.SetVector("_PlanetUp",new Vector4((float)frame.Origin.X,(float)frame.Origin.Y,(float)frame.Origin.Z,0));
        PublishTerrainScene();
        RefreshScatterWanted();foreach(var chunk in scatterChunks.Values)ProjectScatter(chunk);scatterGroundChanges.Clear();scatterDirty=true;
    }
    void RefreshScatterWanted()
    {
        long trace=WorldGenPerformance.TraceBegin();
        try
        {
        scatterX=motion.X;scatterZ=motion.Z;scatterAltitude=HeightAboveGround;scatterWanted.Clear();scatterPriority.Clear();scatterRevealBounds.Clear();fogCheckAt=0;
        if(scatterAltitude<2200)
        {
            foreach(var key in scatter.Around(Position,1800))scatterWanted.Add(key);
            if(scatterAltitude<160)foreach(var key in scatter.Around(Position,100,true))scatterWanted.Add(key);
        }
        scatterPriority.AddRange(scatterWanted);var at=Position;
        foreach(var key in scatterWanted)
        {
            if(key.Detail)continue;var bounds=new ForestRevealBounds{Center=scatter.Position(key)};
            for(int y=0;y<2;y++)for(int x=0;x<2;x++)bounds.Radius=Math.Max(bounds.Radius,(scatter.Position(key,x,y)-bounds.Center).Length*frame.RadiusM);
            bounds.Radius=bounds.Radius*1.01+1;scatterRevealBounds.Add(key,bounds);
        }
        double Distance(ScatterKey k){V p=scatter.Position(k)-at;return p.X*p.X+p.Y*p.Y+p.Z*p.Z;}
        if(WorldGenPerformance.CachedScatterPriority)scatterDistanceOrder.Sort(scatter,at,scatterPriority);
        else scatterPriority.Sort((a,b)=>{int d=Distance(a).CompareTo(Distance(b));return d!=0?d:a.CompareTo(b);});
        if(!InitialViewReady)
        {
            // A containing half-kilometre tree patch can have a farther centre
            // than dozens of tiny stone patches. Finish entry dependencies first.
            double entryReach=InitialGroundUsesNearTrees?InitialEntryRadius+TerrainLod.BaseSizeM*HorizontalScale*Math.Sqrt(2):InitialEntryRadius/.94;
            int next=0;
            for(int i=0;i<scatterPriority.Count;i++)
            {
                var key=scatterPriority[i];if(!scatterRevealBounds.TryGetValue(key,out var bounds))continue;
                if((bounds.Center-at).Length*frame.RadiusM-bounds.Radius>entryReach)continue;
                scatterPriority.RemoveAt(i);scatterPriority.Insert(next++,key);
            }
        }
        foreach(var key in scatterChunks.Keys.Where(k=>!scatterWanted.Contains(k)).ToArray()){scatterChunks[key].Burst?.Dispose();scatterChunks.Remove(key);canopySourceRevision++;}scatterDirty=true;
        }
        finally{WorldGenPerformance.TraceEnd(50,trace);}
    }
    bool ScatterRefreshDue=>scatterDirty||ScatterViewChanged||WorldGenPerformance.Original&&!WorldGenPerformance.SuppressIdleScatter&&Time.realtimeSinceStartupAsDouble-lastBatchTime>1;
    void UpdateScatter()
    {
        if(scatter==null)return;
        TrackScatterTranslation();
        if(TerrainDiagnostics.HoldPlants)
        {if(ScatterRefreshDue)BuildScatterBatches();return;}
        // Ground at every LOD can arrive or change beneath already resident
        // vegetation. Reproject before this frame's draws, without a 250ms lag.
        if(scatterGroundRevision!=projectedGroundRevision)
        {
#if DEVELOPMENT_BUILD
            using var correctionScope=scatterCorrectionMarker.Auto();
#endif
            long correctionStarted=System.Diagnostics.Stopwatch.GetTimestamp();
            InvalidateInstallingScatterGround();
            foreach(var chunk in scatterChunks.Values)
            {
                bool affected=scatterGroundChanges.Count==0||chunk.Bounds==null;
                foreach(var key in scatterGroundChanges)
                {
                    var b=chunk.AllBounds;double x0=key.X*key.SizeM-originX,z0=key.Z*key.SizeM-originZ;
                    if(b.max.x>=x0&&b.min.x<=x0+key.SizeM&&b.max.z>=z0&&b.min.z<=z0+key.SizeM){affected=true;break;}
                }
                if(affected)ProjectScatterGround(chunk);
            }
            ProjectForestGround();RecordGroundCorrection((System.Diagnostics.Stopwatch.GetTimestamp()-correctionStarted)*1000d/System.Diagnostics.Stopwatch.Frequency);scatterGroundChanges.Clear();groundOrigins.Clear();projectedGroundRevision=scatterGroundRevision;scatterDirty=true;
            // Terrain publication and its root correction are one atomic job.
            // Other pending art uploads can wait for a later frame's budget.
            installationsThisFrame=Math.Max(1,installationsThisFrame);
            frameUploadMs+=(System.Diagnostics.Stopwatch.GetTimestamp()-correctionStarted)*1000d/System.Diagnostics.Stopwatch.Frequency;
        }
        if(double.IsNaN(scatterX)||Math.Abs(motion.X-scatterX)>32||Math.Abs(motion.Z-scatterZ)>32||Math.Abs(HeightAboveGround-scatterAltitude)>100)RefreshScatterWanted();
        foreach(var work in scatterJobs)PrepareScatterArt(work);
        if(!InitialViewReady&&scatterJobs.Count>1)scatterJobs.Sort((a,b)=>scatterPriority.IndexOf(b.Key).CompareTo(scatterPriority.IndexOf(a.Key)));
        for(int i=scatterJobs.Count-1;installingScatter==null&&i>=0;i--)
        {
            var work=scatterJobs[i];if(!work.Task.IsCompleted)continue;scatterJobs.RemoveAt(i);
            if(work.Task.IsFaulted){Debug.LogWarning("Terrain scatter request failed: "+work.Task.Exception);error=work.Task.Exception.GetBaseException().Message;debugOpen=true;CaptureMouse();continue;}
            if(!work.Task.IsCanceled&&scatterWanted.Contains(work.Key)){installingScatter=new ScatterChunk{Source=work.Task.Result,TreesIncluded=work.TreesIncluded};installingScatterKey=work.Key;installingScatterFrame=null;}break;
        }
        // Dense local scatter may need hundreds of bounded install slices.
        // It must not consume the only upload allowance every frame while
        // completed forest pages hold the entire loading horizon at zero.
        bool forestFirst=!legacyLoader&&!mapOpen&&(Time.frameCount&1)==0&&forestRevealRadius<terrainRevealRadius&&forestJobs.Any(j=>j.Task.IsCompletedSuccessfully);
        if(forestFirst){UpdateTreeImpostors();UpdateForestFields();}
        InstallScatterSlice();
        // Placement metadata is independent of resident render meshes. Prepare
        // it alongside entry ground, retaining at least two ground/forest lanes.
        bool entryPreparation=!InitialViewReady&&RunningWorkerCount<Math.Max(1,WorkerLimit-2);
        if(!mapOpen&&(installingScatter==null||!InitialViewReady)&&
            (entryPreparation||CenterReady&&!NearTerrainPending()&&RunningWorkerCount<WorkerLimit)&&
            scatterJobs.Count<(InitialViewReady?1:Math.Max(1,WorkerLimit-1)))
        {
            foreach(var key in scatterPriority)
            {if(scatterChunks.TryGetValue(key,out var ready)&&(ready.TreesIncluded||!ScatterNeedsTrees(key))||HasScatterJob(key))continue;RequestScatter(key);break;}
        }
        if(!mapOpen&&!forestFirst){long t=WorldGenPerformance.TraceBegin();UpdateTreeImpostors();WorldGenPerformance.TraceEnd(10,t);t=WorldGenPerformance.TraceBegin();UpdateForestFields();WorldGenPerformance.TraceEnd(12,t);}
        if(ScatterRefreshDue)BuildScatterBatches();
    }
    bool HasScatterJob(ScatterKey key){if(installingScatter!=null&&installingScatterKey.Equals(key))return true;foreach(var job in scatterJobs)if(job.Key.Equals(key))return true;return false;}
    void InvalidateInstallingScatterGround()
    {
        if(installingScatter==null||installingScatterFrame!=frame)return;
        for(int i=0;i<installingScatterAt;i++)
        {
            var root=installingScatter.Roots[i];
            if(!installingScatterDirty[i]&&ChangedGroundAt(root.x+originX,root.z+originZ,.01,installingScatter.GroundLevels[i]))
            {installingScatterDirty[i]=true;installingScatterRechecks.Enqueue(i);}
        }
    }
    void InstallScatterSlice()
    {
        if(installingScatter==null)return;
        if(!scatterWanted.Contains(installingScatterKey)){installingScatter=null;installingScatterRechecks.Clear();return;}
        if(!CanInstall)return;
#if DEVELOPMENT_BUILD
        using var installScope=scatterInstallMarker.Auto();
#endif
        long installStarted=System.Diagnostics.Stopwatch.GetTimestamp();installationsThisFrame++;
        var chunk=installingScatter;int count=chunk.Source.Instances.Length;
        if(installingScatterFrame!=frame||installingScatterOriginX!=originX||installingScatterOriginZ!=originZ)
        {
            installingScatterFrame=frame;installingScatterOriginX=originX;installingScatterOriginZ=originZ;installingScatterAt=0;installingScatterRechecks.Clear();installingScatterDirty=new bool[count];
            chunk.Matrices=new Matrix4x4[count];chunk.Roots=new Vector3[count];chunk.GroundLevels=new int[count];chunk.Bounds=new Bounds[count];chunk.AllBounds=new Bounds();
        }
        long trace=WorldGenPerformance.TraceBegin(),started=System.Diagnostics.Stopwatch.GetTimestamp();int processed=0;
        double sliceMs=InitialViewReady?1.5:Math.Max(.5,StreamingUploadBudgetMs-frameUploadMs);
        // New source patches used to project thousands of roots in one frame.
        // Retain ready forest fallback until this complete chunk is installed.
        while(installingScatterRechecks.Count>0||installingScatterAt<count)
        {
            int i;if(installingScatterRechecks.Count>0){i=installingScatterRechecks.Dequeue();installingScatterDirty[i]=false;}else i=installingScatterAt++;
            ProjectScatterRoot(chunk,i);PrepareScatterRootBounds(chunk,i);
            if(i==0&&processed==0&&installingScatterAt==1)chunk.AllBounds=chunk.Bounds[i];else chunk.AllBounds.Encapsulate(chunk.Bounds[i]);
            processed++;
            if((processed&15)==0&&((InitialViewReady&&processed>=(legacyLoader?384:1536))||System.Diagnostics.Stopwatch.GetTimestamp()-started>System.Diagnostics.Stopwatch.Frequency*sliceMs/1000))break;
        }
        WorldGenPerformance.TraceEnd(11,trace);
        frameUploadMs+=(System.Diagnostics.Stopwatch.GetTimestamp()-installStarted)*1000d/System.Diagnostics.Stopwatch.Frequency;
        if(installingScatterAt<count||installingScatterRechecks.Count>0)return;
        if(!ScatterArtReady(chunk.Source))return;
        PrepareScatterGroups(chunk,frame);chunk.Born=Math.Max(.001f,Time.time);if(scatterChunks.TryGetValue(installingScatterKey,out var replaced)&&!ReferenceEquals(replaced,chunk))replaced.Burst?.Dispose();scatterChunks[installingScatterKey]=chunk;
        canopySourceRevision++;scatterDirty=true;installingScatter=null;installingScatterDirty=null;
    }
    void RequestScatter(ScatterKey key,bool? treesOverride=null)
    {
        // Capture job inputs only for actual requests. An in-loop lambda used
        // to allocate a closure even when the resident-chunk check continued.
        var source=scatter;var producer=meshProcess;var token=cancellation.Token;bool trees=treesOverride??ScatterNeedsTrees(key);
        scatterJobs.Add(new ScatterWork{Key=key,TreesIncluded=trees,Task=Task.Run(()=>producer==null?source.Build(key,token,trees):producer.Scatter(key,token,trees),token)});
    }
    bool ScatterNeedsTrees(ScatterKey key)
    {
        if(key.Detail)return false;if(!ForestNeededForReveal)return true;
        if(!scatterRevealBounds.TryGetValue(key,out var bounds))return true;
        double distance=Math.Max(0,(bounds.Center-Position).Length*frame.RadiusM-bounds.Radius);
        return Math.Sqrt(distance*distance+HeightAboveGround*HeightAboveGround)<=Math.Max(384,ForestHandoffReach+128);
    }
    // Query resident triangles before evaluating the analytic sampler. Passing
    // Ground(...) as a fallback evaluates it eagerly, even for a resident tile.
    double SurfaceGround(double x,double z)
    {
        double resident=VisibleGround(x,z,double.NaN);
        if(!double.IsNaN(resident))return ExcavatedGround(x,z,resident+SnowSupportOffset(x,z,resident));
        surfaceGroundFallbacks++;double bare=Ground(x,z);return ExcavatedGround(x,z,bare+SnowSupportOffset(x,z,bare));
    }
    int surfaceGroundFallbacks;
    readonly Dictionary<Vector2Int,KeyValuePair<TerrainTileKey,Tile>> visibleGroundOwners=new Dictionary<Vector2Int,KeyValuePair<TerrainTileKey,Tile>>();
    Dictionary<TerrainTileKey,Tile> visibleGroundTiles;LocalTerrainFrame visibleGroundFrame;
    int visibleGroundRevision=-1,visibleGroundCount=-1;
    double VisibleGround(double x,double z,double fallback)
        =>VisibleGround(x,z,fallback,out _);
    Tile VisibleGroundOwnerCached(double x,double z,out TerrainTileKey key)
    {
        Tile tile;
        if(WorldGenPerformance.Original||WorldGenPerformance.ForceFreshVisibleGround)tile=VisibleGroundOwner(x,z,out key);
        else
        {
            // Adaptive tiles end at base-tile boundaries. Every point inside
            // one base address therefore has the same finest resident owner.
            // Cache ownership, not the queried/interpolated height. New uploads,
            // removal and chart swaps invalidate before any root is projected.
            if(visibleGroundRevision!=residentRevision||visibleGroundCount!=tiles.Count||!ReferenceEquals(visibleGroundTiles,tiles)||!ReferenceEquals(visibleGroundFrame,frame))
            {
                visibleGroundOwners.Clear();visibleGroundRevision=residentRevision;visibleGroundCount=tiles.Count;visibleGroundTiles=tiles;visibleGroundFrame=frame;
            }
            double unit=TerrainLod.BaseSizeM*HorizontalScale;var address=new Vector2Int((int)Math.Floor(x/unit),(int)Math.Floor(z/unit));
            if(!visibleGroundOwners.TryGetValue(address,out var owner))
            {
                tile=VisibleGroundOwner(x,z,out key);owner=new KeyValuePair<TerrainTileKey,Tile>(key,tile);
                if(visibleGroundOwners.Count>=8192)visibleGroundOwners.Clear();visibleGroundOwners[address]=owner;
            }
            key=owner.Key;tile=owner.Value;
        }
        return tile;
    }
    double VisibleGround(double x,double z,double fallback,out int groundLevel)
    {
        var tile=VisibleGroundOwnerCached(x,z,out var key);
        if(tile==null){groundLevel=17;return fallback;}
        groundLevel=key.Level;double size=key.SizeM;
        if(tile.Contact!=null&&tile.Contact.TryHeight(x-key.X*size,z-key.Z*size,out double drawn))return drawn;
        int n=tile.Segments,side=n+1;
        double gx=(x/size-key.X)*n,gz=(z/size-key.Z)*n;int a=Math.Min(n-1,Math.Max(0,(int)gx)),b=Math.Min(n-1,Math.Max(0,(int)gz));double u=gx-a,v=gz-b;
        double h00=tile.Heights[b*side+a],h10=tile.Heights[b*side+a+1],h01=tile.Heights[(b+1)*side+a],h11=tile.Heights[(b+1)*side+a+1];
        return TerrainQuads.Height(TerrainQuads.Across(tile.QuadDiagonals,n,a,b),h00,h10,h01,h11,u,v);
    }
    Tile VisibleGroundOwner(double x,double z,out TerrainTileKey key)
    {
        for(int level=0;level<=16;level++)
        {
            double size=TerrainLod.BaseSizeM*HorizontalScale*(1<<level);key=new TerrainTileKey((int)Math.Floor(x/size),(int)Math.Floor(z/size),level,HorizontalScale);
            if(tiles.TryGetValue(key,out var tile)&&tile.Heights!=null)return tile;
        }
        key=default;return null;
    }
    bool ChangedGroundAt(double x,double z,double margin=0,int groundLevel=17)
    {
        if(scatterGroundChanges.Count==0)return true;
        foreach(var key in scatterGroundChanges)
        {
            if(key.Level>groundLevel)continue; // An unchanged finer surface still owns this root.
            if(scatterGroundChanges.Affects(key,x,z,margin))return true;
        }
        return false;
    }
    static float ScatterEmbedding(ScatterInstance p)
    {
        if(IsSpecialist(p.Kind))return .003f;
        if(p.Kind==ScatterKind.GeneratedTree||p.Kind==ScatterKind.MidPlant||p.Kind==ScatterKind.Broadleaf||p.Kind==ScatterKind.Conifer||p.Kind==ScatterKind.SavannaTree)return .045f;
        return p.Kind==ScatterKind.Outcrop?(float)p.HeightM*.55f:p.Kind==ScatterKind.Boulder?(float)p.HeightM*.35f:.015f;
    }
    static Vector3 ScatterScale(ScatterInstance p)
        =>new Vector3((float)p.WidthM,(float)p.HeightM,(float)(p.Kind==ScatterKind.Branch?p.HeightM:p.WidthM));
    void ProjectScatterGround(ScatterChunk chunk)
    {
        if(scatterGroundChanges.Count==0||chunk.Groups==null||!ReferenceEquals(chunk.GroupsFrame,frame))
        {if(WorldGenPerformance.TraceEnabled)Debug.Log("Forest full-projection fallback: changes="+scatterGroundChanges.Count+", missingGroups="+(chunk.Groups==null)+", chartChanged="+(!ReferenceEquals(chunk.GroupsFrame,frame))+", roots="+chunk.Source.Instances.Length);ProjectScatter(chunk);return;}
        long trace=WorldGenPerformance.TraceBegin();bool changed=false;
        var chunkMin=chunk.AllBounds.min;var chunkMax=chunk.AllBounds.max;
        foreach(var group in chunk.Groups)
        {
            // A fine terrain replacement must not reproject the entire source
            // patch. Membership, X/Z, rotation and scale have not changed.
            bool affected=false;var roots=group.RootBounds;
            foreach(var key in scatterGroundChanges)
            {
                if(key.Level>group.MaximumGroundLevel)continue;
                double x0=key.X*key.SizeM-originX,z0=key.Z*key.SizeM-originZ;
                if(roots.max.x>=x0-.01&&roots.min.x<=x0+key.SizeM+.01&&roots.max.z>=z0-.01&&roots.min.z<=z0+key.SizeM+.01){affected=true;break;}
            }
            if(!affected)continue;
            var groupMin=group.Bounds.min;var groupMax=group.Bounds.max;
            var rootMin=group.RootBounds.min;var rootMax=group.RootBounds.max;bool groupChanged=false;int maximumGroundLevel=-1;
            foreach(int i in group.Indices)
            {
                var p=chunk.Source.Instances[i];
                if(p.Kind==ScatterKind.Outcrop&&CliffRocks.Is(p.Variant))continue;
                var root=chunk.Roots[i];if(!ChangedGroundAt(root.x+originX,root.z+originZ,.01,chunk.GroundLevels[i])){maximumGroundLevel=Math.Max(maximumGroundLevel,chunk.GroundLevels[i]);continue;}
                double dot=Math.Max(.1,V.Dot(p.Position,frame.Origin));
                double x=V.Dot(p.Position,frame.East)*frame.RadiusM/dot,z=V.Dot(p.Position,frame.North)*frame.RadiusM/dot;
                float y=(float)VisibleGround(x,z,frame.SurfaceY(p.Position,p.GroundM),out int level)-ScatterEmbedding(p);chunk.GroundLevels[i]=level;
                maximumGroundLevel=Math.Max(maximumGroundLevel,level);
                float delta=y-root.y;if(delta==0)continue;
                root.y=y;chunk.Roots[i]=root;var matrix=chunk.Matrices[i];matrix.m13=y;chunk.Matrices[i]=matrix;
                var bounds=chunk.Bounds[i];bounds.center+=Vector3.up*delta;chunk.Bounds[i]=bounds;
                // Retained old heights only make these culling bounds more
                // conservative. Exact leaf/root geometry moves immediately.
                // Only Y moved. Accumulate the conservative vertical envelope
                // in scalars, then write each group's bounds once, rather than
                // repeatedly reconstructing three full bounds for every root.
                float bottom=bounds.center.y-bounds.extents.y,top=bounds.center.y+bounds.extents.y;
                groupMin.y=Math.Min(groupMin.y,bottom);groupMax.y=Math.Max(groupMax.y,top);
                rootMin.y=Math.Min(rootMin.y,root.y);rootMax.y=Math.Max(rootMax.y,root.y);
                chunkMin.y=Math.Min(chunkMin.y,bottom);chunkMax.y=Math.Max(chunkMax.y,top);changed=groupChanged=true;
            }
            group.MaximumGroundLevel=maximumGroundLevel;
            if(groupChanged)
            {
                var bounds=group.Bounds;bounds.SetMinMax(groupMin,groupMax);group.Bounds=bounds;
                bounds=group.RootBounds;bounds.SetMinMax(rootMin,rootMax);group.RootBounds=bounds;
            }
        }
        if(changed){chunk.RootRevision++;chunk.RangeValid=false;var bounds=chunk.AllBounds;bounds.SetMinMax(chunkMin,chunkMax);chunk.AllBounds=bounds;canopySourceRevision++;}
        WorldGenPerformance.TraceEnd(11,trace);
    }
    void ProjectScatter(ScatterChunk chunk)
    {
#if DEVELOPMENT_BUILD
        using var fullProjectionScope=scatterFullProjectionMarker.Auto();
#endif
        long trace=WorldGenPerformance.TraceBegin();
        var source=chunk.Source.Instances;
        if(chunk.Matrices==null||chunk.Matrices.Length!=source.Length){chunk.Matrices=new Matrix4x4[source.Length];chunk.Roots=new Vector3[source.Length];}
        if(chunk.GroundLevels==null||chunk.GroundLevels.Length!=source.Length)chunk.GroundLevels=new int[source.Length];
        for(int i=0;i<source.Length;i++)
        {
            ProjectScatterRoot(chunk,i);
        }
        PrepareScatterBounds(chunk);
        chunk.RootRevision++;
        canopySourceRevision++;
        WorldGenPerformance.TraceEnd(11,trace);
    }
    void ProjectScatterRoot(ScatterChunk chunk,int i)
    {
        var p=chunk.Source.Instances[i];double dot=Math.Max(.1,V.Dot(p.Position,frame.Origin));
        double x=V.Dot(p.Position,frame.East)*frame.RadiusM/dot,z=V.Dot(p.Position,frame.North)*frame.RadiusM/dot;
        double y=VisibleGround(x,z,frame.SurfaceY(p.Position,p.GroundM),out int level);
        ProjectScatterRootAt(chunk,i,frame,originX,originZ,x,z,y,level);
    }
    LocalTerrainArtSet.Binding FindScatterBinding(ScatterKind kind)
        =>artSet==null||artSet.Scatter==null?null:Array.Find(artSet.Scatter,b=>b!=null&&b.Kind==kind);
    ArtModel Art(ScatterKind kind,int variant,int lod)
    {
        if(kind==ScatterKind.GeneratedTree&&TerrainVideoOptions.TreeRebuild)variant=LocalTreePrototype.PrototypeCode(variant);
        long key=ScatterArtKey(kind,variant,lod);if(scatterArt.TryGetValue(key,out var found)){found.LastUsed=Time.realtimeSinceStartupAsDouble;return found;}
        if(kind==ScatterKind.GeneratedTree&&TerrainVideoOptions.TreeRebuild)return CreateRebuiltTree(key,variant,lod);
        var binding=kind==ScatterKind.Outcrop&&CliffRocks.Is(variant)?null:FindScatterBinding(kind);
        GameObject prefab=binding==null?null:lod==0?binding.Near:lod==1?(binding.Middle!=null?binding.Middle:binding.Near):(binding.Far!=null?binding.Far:binding.Middle!=null?binding.Middle:binding.Near);
        var parts=new List<ArtPart>();var bounds=new Bounds();bool first=true;
        if(prefab!=null)
        {
            var group=prefab.GetComponent<LODGroup>();Renderer[] selected=group==null||group.lodCount==0?null:group.GetLODs()[Math.Min(lod,group.lodCount-1)].renderers;
            foreach(var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer=filter.GetComponent<MeshRenderer>();if(renderer==null||filter.sharedMesh==null||selected!=null&&!selected.Contains(renderer))continue;
                Matrix4x4 local=prefab.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                Bounds b=filter.sharedMesh.bounds;for(int corner=0;corner<8;corner++){var p=local.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1)));if(first){bounds=new Bounds(p,Vector3.zero);first=false;}else bounds.Encapsulate(p);}
                for(int sub=0;sub<filter.sharedMesh.subMeshCount&&sub<renderer.sharedMaterials.Length;sub++)
                {var material=new Material(renderer.sharedMaterials[sub]){enableInstancing=true};if(material.HasProperty("_FogDistance"))material.SetFloat("_FogDistance",landMaterial.GetFloat("_FogDistance"));RegisterScatterMaterial(material);parts.Add(new ArtPart{Mesh=filter.sharedMesh,Material=material,Submesh=sub,Local=local});}
            }
        }
        if(parts.Count==0)
        {
            var mesh=LocalScatterMeshes.Build(kind,lod,variant);ownedScatterMeshes.Add(mesh);bounds=mesh.bounds;
            var shader=Resources.Load<Shader>("WorldGenLocalScatter");if(shader==null||!shader.isSupported)throw new InvalidOperationException("Scatter shader missing or unsupported.");
            // A Resources material advertises runtime instancing to the player shader stripper.
            var template=Resources.Load<Material>("LocalScatterMaterial");if(template==null)throw new InvalidOperationException("Scatter instancing material missing.");
            bool rock=kind==ScatterKind.Boulder||kind==ScatterKind.Stone||kind==ScatterKind.Outcrop;
            long materialKey=ScatterArtKey(kind,variant&~7,lod<2?0:2);
            Material sharedMaterial=null;bool shared=kind==ScatterKind.GeneratedTree&&treeMaterials.TryGetValue(materialKey,out sharedMaterial);
            var material=shared?sharedMaterial:new Material(template){enableInstancing=true};
            material.SetFloat("_Wind",kind==ScatterKind.Grass?.045f:rock||kind==ScatterKind.Fungus||kind==ScatterKind.Branch?0:kind==ScatterKind.Herb||kind==ScatterKind.MidPlant?.85f:.018f);material.SetFloat("_HerbWind",kind==ScatterKind.Herb||kind==ScatterKind.MidPlant?1:0);material.SetFloat("_FogDistance",landMaterial.GetFloat("_FogDistance"));
            material.SetFloat("_SimpleFoliage",kind==ScatterKind.Herb||kind==ScatterKind.MidPlant||kind==ScatterKind.Shrub||kind==ScatterKind.Grass?1:0);
            if(kind==ScatterKind.Herb)
            {
                var motion=PlantMotion.Herb(variant);
                material.SetVector("_PlantTraits",new Vector4((float)motion.Flexibility,(float)motion.Response,(float)motion.Damping,Math.Max(.001f,bounds.max.y)));
            }
            if(kind==ScatterKind.MidPlant)
            {
                var morphology=new MidMorphology(variant);material.SetFloat("_Wind",(float)morphology.Flexibility);
                if(lod==2)material.SetFloat("_Wind",0); // Sub-pixel motion is not worth far vertex work.
                material.SetVector("_PlantTraits",new Vector4((float)morphology.Flexibility,.5f,.7f,1));
            }
            if(kind==ScatterKind.GeneratedTree)
            {
                var morphology=new TreeMorphology(variant);material.SetFloat("_TreeSurface",1);
                if(treeLeaves==null)treeLeaves=LocalTreeLeaves.Create();material.SetTexture("_TreeLeaves",treeLeaves);
                SetTreeSeasonalTraits(material,variant);
                material.SetFloat("_TreeLeafShape",(int)morphology.LeafShape);material.SetFloat("_TreeBarkPattern",LocalTreeTextures.BarkLayer(morphology));
                material.SetFloat("_Wind",lod<2?(float)morphology.Flexibility:0);
                material.SetVector("_PlantTraits",new Vector4((float)morphology.Flexibility,.5f,.7f,1));
            }
            if(kind==ScatterKind.Branch){material.SetFloat("_TreeSurface",1);material.SetFloat("_TreeBarkPattern",1);}
            if(rock)
            {
                bool cliff=kind==ScatterKind.Outcrop&&CliffRocks.Is(variant);
                material.SetFloat("_RockLayer",8+(int)(cliff?CliffRocks.Family(variant):ToolStone.Family(variant)));material.SetTexture("_RockAlbedo",landMaterial.GetTexture("_GroundAlbedo"));
                material.SetTexture("_RockNormals",landMaterial.GetTexture("_GroundNormals"));material.SetFloat("_RockLayers",landMaterial.GetFloat("_RockLayers"));
                if(cliff)
                {
                    material.SetFloat("_Cull",2);material.SetFloat("_CliffSurface",1);
                    if(landMaterial.GetFloat("_CliffLayers")>.5f)
                    {
                        int family=(int)CliffRocks.Family(variant);
                        material.SetFloat("_RockLayer",family>=2&&family<=4?1:0);
                        material.SetTexture("_RockAlbedo",artSet.CliffAlbedo);material.SetTexture("_RockNormals",artSet.CliffNormals);
                        material.SetFloat("_CliffSurface",2);
                        material.SetTexture("_BaseMap",Texture2D.whiteTexture);material.SetFloat("_NormalStrength",0);
                    }
                }
            }
            if(!shared){RegisterScatterMaterial(material);if(kind==ScatterKind.GeneratedTree)treeMaterials[materialKey]=material;}
            parts.Add(new ArtPart{Mesh=mesh,Material=material,Submesh=0,Local=Matrix4x4.identity});
        }
        float height=kind==ScatterKind.Branch||kind==ScatterKind.MidPlant||kind==ScatterKind.GeneratedTree?1:binding!=null&&binding.ReferenceHeightM>0?binding.ReferenceHeightM:Math.Max(.001f,bounds.size.y),width=kind==ScatterKind.Branch||kind==ScatterKind.MidPlant||kind==ScatterKind.GeneratedTree?1:binding!=null&&binding.ReferenceWidthM>0?binding.ReferenceWidthM:Math.Max(.001f,Math.Max(bounds.size.x,bounds.size.z));
        var model=new ArtModel{Parts=parts.ToArray(),Scale=Matrix4x4.Scale(new Vector3(1/width,1/height,1/width)),IdentityScale=width==1&&height==1,Fades=parts.All(part=>part.Material.HasProperty("_LodTransition")),Generated=prefab==null,LastUsed=Time.realtimeSinceStartupAsDouble};scatterArt[key]=model;return model;
    }
    readonly List<ScatterChunk> scatterCollectWork=new List<ScatterChunk>();
    readonly ParallelOptions scatterParallelOptions=new ParallelOptions{MaxDegreeOfParallelism=Math.Min(4,Math.Max(1,Environment.ProcessorCount/2))};
    readonly bool[] scatterParallelCasts=new bool[13];
    Action<int> scatterCollectAction;Vector3 scatterCollectEye;bool scatterParallelCollecting;
    public int ParallelScatterBuilds {get;private set;}
    const float ScatterRangeMargin=16;
    void PrepareScatterRange(ScatterChunk chunk,Vector3 eye)
    {
        int stamp=HashCode.Combine(TerrainVideoOptions.TreeIdentityRange,TerrainVideoOptions.TreeMaxDistance,TerrainVideoOptions.MidMaxDistance,TerrainVideoOptions.SpecialistDistance,TerrainVideoOptions.FungusDistance,TerrainVideoOptions.TreeRebuild,TerrainVideoOptions.TreeImpostors);
        if(chunk.RangeValid&&chunk.RangeStamp==stamp&&(chunk.RangeEye-eye).sqrMagnitude<ScatterRangeMargin*ScatterRangeMargin)return;
        chunk.RangeGroups.Clear();chunk.RangeOmitted=0;
        foreach(var group in chunk.Groups)
        {
            // Distance to an AABB is 1-Lipschitz: a root bin farther than its
            // draw radius + movement margin stays out of range throughout it.
            // Keep the ordinary current-eye range, LOD, frustum and hill tests
            // for every retained bin. No visibility result is cached here.
            double range=TerrainVideoOptions.VegetationMaximumDistance(group.Kind,group.MaximumWidth)+.1+ScatterRangeMargin;
            if(group.RootBounds.SqrDistance(eye)>=range*range)chunk.RangeOmitted+=group.Indices.Length;
            else chunk.RangeGroups.Add(group);
        }
        chunk.RangeEye=eye;chunk.RangeStamp=stamp;chunk.RangeValid=true;
    }
    void QueueScatterAdmission(ScatterChunk chunk,int index,int lod,float low,float high,bool shadowOnly)
    {
        if(high-low<.0001f)return;
        chunk.Admissions.Add(new ScatterAdmission{Index=index,Lod=lod,Low=low,High=high,ShadowOnly=shadowOnly});
    }
    void BuildScatterBatches()
    {
        long budgetStarted=WorldGenPerformance.SeparateStreamingAndScatter?System.Diagnostics.Stopwatch.GetTimestamp():0;
        long trace=WorldGenPerformance.TraceBegin();
        lastBatchTime=Time.realtimeSinceStartupAsDouble;scatterDirty=false;
        treeWindRoots.Clear();treeWindDirty=true;
        foreach(var batch in drawBatches){batch.Count=0;batchPool.Add(batch);}drawBatches.Clear();activeScatterBatches.Clear();
        var eye=view.transform.localPosition;scatterEye=eye;scatterRotation=view.transform.localRotation;scatterProjection=view.projectionMatrix;scatterOptions=ScatterOptionsStamp;
        scatterCachedGuardDegrees=CurrentScatterGuardDegrees;scatterCachedAllHeadings=CurrentScatterAllHeadings;scatterAngularSlack=scatterCachedAllHeadings?0:2*Mathf.Sin(scatterCachedGuardDegrees*Mathf.Deg2Rad*.5f);
        GeometryUtility.CalculateFrustumPlanes(view,scatterFrustum);
        PrepareVegetationShadowVisibility();
        long shadowTrace=WorldGenPerformance.TraceBegin();BuildTreeShadowBatches();WorldGenPerformance.TraceEnd(13,shadowTrace);
        // These engine/settings queries are constant throughout one synchronous
        // batch build. Avoid repeating Unity object-liveness checks for every
        // admitted tree, including distant trees that cannot cast at all.
        scatterTreeShadowProxies=UseTreeShadowProxies;scatterCoarseTreeShadows=CoarseTreeShadows;
        ScatterObjects=0;SpecialistObjects=0;MidPlantObjects=0;GeneratedTreeObjects=0;ScatterFrustumRejected=ScatterTerrainRejected=ScatterShadowOnly=0;
        long batchPhaseTrace=WorldGenPerformance.TraceBegin();
        scatterCollectWork.Clear();
        foreach(var pair in scatterChunks){var chunk=pair.Value;if(chunk.Bounds==null)PrepareScatterBounds(chunk);scatterCollectWork.Add(chunk);}
        long classifyTrace=WorldGenPerformance.TraceBegin();
        bool parallel=WorldGenPerformance.ParallelScatter&&!WorldGenPerformance.FineCullTrace&&!WorldGenPerformance.Original&&prefabScatterKinds.Count==0&&Environment.ProcessorCount>=4&&scatterCollectWork.Count>1;
        if(CollectBurstScatter(eye)){}
        else if(parallel)
        {
            // Snapshot engine-owned state before workers run. During this join,
            // the main thread cannot install terrain or modify scene dictionaries.
            PrepareTerrainOccluders();
            if(forestOwnershipRevision!=forestOwnershipEpoch){forestOwnership.Clear();forestOwnershipRevision=forestOwnershipEpoch;}
            for(int kind=0;kind<scatterParallelCasts.Length;kind++)scatterParallelCasts[kind]=ScatterGroupCanCast((ScatterKind)kind);
            scatterCollectEye=eye;scatterCollectAction??=index=>CollectScatterChunk(scatterCollectWork[index],scatterCollectEye);
            scatterParallelCollecting=true;
            try{Parallel.For(0,scatterCollectWork.Count,scatterParallelOptions,scatterCollectAction);ParallelScatterBuilds++;}
            finally{scatterParallelCollecting=false;}
        }
        else foreach(var chunk in scatterCollectWork)CollectScatterChunk(chunk,eye);
        WorldGenPerformance.TraceEnd(29,classifyTrace);long appendTrace=WorldGenPerformance.TraceBegin();long appendAllocated=WorldGenPerformance.TraceEnabled?GC.GetAllocatedBytesForCurrentThread():0;
        foreach(var chunk in scatterCollectWork)
        {
            var counts=chunk.AdmissionCounts;ScatterObjects+=counts.Objects;SpecialistObjects+=counts.Specialists;MidPlantObjects+=counts.Mid;GeneratedTreeObjects+=counts.Trees;
            ScatterFrustumRejected+=counts.Frustum;ScatterTerrainRejected+=counts.Terrain;ScatterShadowOnly+=counts.Shadow;
            foreach(var item in chunk.Admissions){ref readonly var plant=ref chunk.Source.Instances[item.Index];AddScatterInstance(chunk,item.Index,plant,item.Lod,item.Low,item.High,item.ShadowOnly);}
        }
        WorldGenPerformance.TraceEnd(30,appendTrace);
        if(WorldGenPerformance.TraceEnabled){scatterAppendAllocations+=GC.GetAllocatedBytesForCurrentThread()-appendAllocated;scatterAppendBuilds++;}
        WorldGenPerformance.TraceEnd(24,batchPhaseTrace);batchPhaseTrace=WorldGenPerformance.TraceBegin();
        foreach(var batch in drawBatches)
        {
            // Most species/LOD batches are much smaller than the safety capacity.
            // Upload only live property entries, not 256 colours + fades per draw.
            // Clear resets Unity's fixed-on-first-set array lengths when reusing a block.
            if(WorldGenPerformance.Original)
            {if(batch.CompactProperties)batch.Properties.Clear();batch.CompactProperties=false;batch.Properties.SetVectorArray("_Tint",batch.Colors);batch.Properties.SetVectorArray("_LodTransition",batch.Fades);}
            else
            {
                batch.Properties.Clear();batch.CompactProperties=true;
                batch.UsedColors.Clear();batch.UsedFades.Clear();
                for(int i=0;i<batch.Count;i++){batch.UsedColors.Add(batch.Colors[i]);batch.UsedFades.Add(batch.Fades[i]);}
                batch.Properties.SetVectorArray("_Tint",batch.UsedColors);batch.Properties.SetVectorArray("_LodTransition",batch.UsedFades);
            }
            if(batch.SharedWind)batch.Properties.SetFloatArray("_TreeWindSlot",batch.WindSlots);
            if(batch.PartMatrices==null||batch.PartMatrices.Length!=batch.Model.Parts.Length)batch.PartMatrices=new Matrix4x4[batch.Model.Parts.Length][];
            for(int j=0;j<batch.Model.Parts.Length;j++)if(batch.Model.Parts[j].Local!=Matrix4x4.identity)
            {if(batch.PartMatrices[j]==null)batch.PartMatrices[j]=new Matrix4x4[batch.Matrices.Length];for(int i=0;i<batch.Count;i++)batch.PartMatrices[j][i]=batch.Matrices[i]*batch.Model.Parts[j].Local;}
        }
        // Generated regional art is a working set, not a permanent world-wide mesh archive.
        WorldGenPerformance.TraceEnd(25,batchPhaseTrace);
        if(scatterArt.Count>384)
        {
            var used=new HashSet<ArtModel>(drawBatches.Select(b=>b.Model));
            foreach(var item in scatterArt.Where(p=>p.Value.Generated&&!inventoryPinnedArt.Contains(p.Value)&&!p.Value.TreeStand&&!p.Value.TreeQueued&&!used.Contains(p.Value)&&Time.realtimeSinceStartupAsDouble-p.Value.LastUsed>30).OrderBy(p=>p.Value.LastUsed).Take(Math.Min(8,scatterArt.Count-384)).ToArray())
            {
                ReleaseTreeTextures(item.Value);
                foreach(var part in item.Value.Parts)
                {
                    if(ownedScatterMeshes.Remove(part.Mesh))Destroy(part.Mesh);
                    if(scatterArt.Any(other=>other.Key!=item.Key&&other.Value.Parts.Any(p=>p.Material==part.Material)))continue;
                    ownedScatterMaterials.Remove(part.Material);Destroy(part.Material);
                    foreach(var key in treeMaterials.Where(p=>p.Value==part.Material).Select(p=>p.Key).ToArray())treeMaterials.Remove(key);
                }
                scatterArt.Remove(item.Key);
            }
        }
        WorldGenPerformance.TraceEnd(9,trace);
        if(budgetStarted!=0)
        {
            // Later fauna/forest work shares the cost of this rebuild rather
            // than treating a busy frame as an unused streaming budget.
            frameUploadMs+=(System.Diagnostics.Stopwatch.GetTimestamp()-budgetStarted)*1000d/System.Diagnostics.Stopwatch.Frequency;
            installationsThisFrame=Math.Max(1,installationsThisFrame);
        }
    }
    void CollectScatterChunk(ScatterChunk chunk,Vector3 eye)
    {
        chunk.Admissions.Clear();var counts=new ScatterCounts();
            var chunkBounds=chunk.AllBounds;chunkBounds.Expand(10+(chunkBounds.center-eye).magnitude*.04f);
            if(TerrainVideoOptions.ScatterFrustum&&!ScatterInFrustum(chunkBounds,eye)&&!MayCastVisibleShadow(chunkBounds,eye))
            {counts.Frustum+=chunk.Source.Instances.Length;chunk.AdmissionCounts=counts;return;}
            bool grouped=!WorldGenPerformance.Original&&chunk.Groups!=null&&chunk.Groups.Length>1;
            bool rangeCached=grouped&&WorldGenPerformance.ScatterRangeCache;
            if(rangeCached){PrepareScatterRange(chunk,eye);counts.Frustum+=chunk.RangeOmitted;}
            for(int region=0;region<(rangeCached?chunk.RangeGroups.Count:grouped?chunk.Groups.Length:1);region++)
            {
            var group=rangeCached?chunk.RangeGroups[region]:grouped?chunk.Groups[region]:null;
            bool groupInside=!TerrainVideoOptions.ScatterFrustum||scatterCachedAllHeadings,groupOutside=false,groupHidden=false;
            if(grouped)
            {
                // A fern's 100m range must not inherit a boulder's kilometre
                // visibility simply because both share a source patch. Reject
                // whole same-kind bins before touching their individual roots.
                double range=TerrainVideoOptions.VegetationMaximumDistance(group.Kind,group.MaximumWidth)+.1;
                if(group.RootBounds.SqrDistance(eye)>=range*range){counts.Frustum+=group.Indices.Length;continue;}
                if(IsSpecialist(group.Kind)&&!TerrainVideoOptions.SpecialistPlants||group.Kind==ScatterKind.MidPlant&&!TerrainVideoOptions.MidPlants)continue;
            }
            if(grouped&&group.Trees&&!WorldGenPerformance.ForceIndividualTreeAdmission)
            {
                // Range and ready-field ownership depend on roots, not camera
                // heading. Reject an entire tree-only bin only when EVERY root
                // would fail the literal individual admission below. Crown and
                // shadow bounds are deliberately not used for this range test.
                double localLimit=TerrainVideoOptions.TreeIdentityRange+.1,fieldLimit=ForestHandoffReach+.1;
                if(!TerrainVideoOptions.GeneratedTrees||WorldGenPerformance.NoLocalTrees||group.RootBounds.SqrDistance(eye)>=localLimit*localLimit)continue;
                if(TerrainVideoOptions.TreeRebuild&&TerrainVideoOptions.TreeImpostors&&TerrainVideoOptions.FarForest&&group.RootBounds.SqrDistance(eye)>=fieldLimit*fieldLimit&&ForestOwnsGroup(chunk,group))continue;
            }
            if(grouped&&(TerrainVideoOptions.ScatterFrustum||TerrainVideoOptions.VegetationOcclusion))
            {
                var groupBounds=group.Bounds;
                // Include the largest individual visibility margin anywhere in
                // this bin. Reject only if NONE can be visible or cast a shadow.
                groupBounds.Expand(10+((groupBounds.center-eye).magnitude+groupBounds.extents.magnitude)*.04f);
                bool cheapGroups=!WorldGenPerformance.LegacyGroupVisibility;
                bool groupCasts=!cheapGroups||ScatterGroupCanCast(group.Kind);
                groupOutside=TerrainVideoOptions.ScatterFrustum&&!ScatterInFrustum(groupBounds,eye);
                if(groupOutside&&(!groupCasts||!MayCastVisibleShadow(groupBounds,eye)))
                {counts.Frustum+=group.Indices.Length;continue;}
                if(cheapGroups)
                {
                    groupInside|=!groupOutside&&ScatterFullyInsideFrustum(groupBounds);
                    groupHidden=!groupOutside&&!WorldGenPerformance.GpuNearOcclusion&&TerrainOccluded(groupBounds,eye);
                    if(groupHidden&&(!groupCasts||!MayCastVisibleShadow(groupBounds,eye)))
                    {counts.Terrain+=group.Indices.Length;continue;}
                }
                else groupOutside=false;
            }
            for(int member=0;member<(grouped?group.Indices.Length:chunk.Source.Instances.Length);member++)
            {
                int i=grouped?group.Indices[member]:member;
                ref readonly var p=ref chunk.Source.Instances[i];double distance=(chunk.Roots[i]-eye).magnitude;
                if(CollectedRock(p))continue;
                if(CampClearedPlant(p))continue;
                if(IsSpecialist(p.Kind)&&!TerrainVideoOptions.SpecialistPlants)continue;
                if(p.Kind==ScatterKind.MidPlant&&!TerrainVideoOptions.MidPlants)continue;
                if(p.Kind==ScatterKind.GeneratedTree&&(!TerrainVideoOptions.GeneratedTrees||WorldGenPerformance.NoLocalTrees))continue;
                if(p.Kind==ScatterKind.GeneratedTree&&distance>=TerrainVideoOptions.TreeIdentityRange)continue;
                if(!TerrainVideoOptions.KeepVegetation(p.Kind,p.Id))continue;
                var blend=TerrainVideoOptions.VegetationBlend(p.Kind,p.WidthM,distance);
                if(p.Kind==ScatterKind.GeneratedTree&&TerrainVideoOptions.TreeRebuild&&TerrainVideoOptions.TreeImpostors&&TerrainVideoOptions.FarForest)
                    blend=new ScatterBlend(blend.Near,blend.Far,blend.Blend,distance<VegetationQuality.ForestStart(ForestHandoffReach)?1:ForestOwnsTree(p)?1-VegetationQuality.ForestWeight(distance,ForestHandoffReach):1);
                if(blend.Visibility<=0)continue;
                var bounds=chunk.Bounds[i];bounds.Expand(6+(float)distance*.04f);
                bool frustum=groupOutside||!groupInside&&TerrainVideoOptions.ScatterFrustum&&!ScatterInFrustum(bounds,eye);
                bool occluded=!frustum&&!WorldGenPerformance.GpuNearOcclusion&&(groupHidden||TerrainOccluded(bounds,eye)),shadowOnly=frustum||occluded;
                if(frustum)counts.Frustum++;if(occluded)counts.Terrain++;
                if(shadowOnly&&(p.Kind==ScatterKind.Grass||IsSpecialist(p.Kind)||!MayCastVisibleShadow(bounds,eye)))continue;
                if(shadowOnly&&(p.Kind==ScatterKind.MidPlant&&!TerrainVideoOptions.MidPlantShadows||p.Kind==ScatterKind.GeneratedTree&&!TerrainVideoOptions.TreeShadows))continue;
                int minimum=p.Kind==ScatterKind.MidPlant?2-TerrainVideoOptions.MidPlantDetail:p.Kind==ScatterKind.GeneratedTree?2-TerrainVideoOptions.TreeDetail:IsSpecialist(p.Kind)?1-TerrainVideoOptions.SpecialistDetail:0;
                int nearLod=Math.Max(minimum,blend.Near),farLod=Math.Max(minimum,blend.Far);
                if(p.Kind==ScatterKind.GeneratedTree&&TerrainVideoOptions.TreeRebuild&&!TerrainVideoOptions.TreeImpostors){nearLod=Math.Min(1,nearLod);farLod=Math.Min(1,farLod);}
                if(shadowOnly&&p.Kind==ScatterKind.GeneratedTree){nearLod=Math.Max(1,nearLod);farLod=Math.Max(1,farLod);}
                // Built-in generated art always supports distance intervals.
                bool compatible=!prefabScatterKinds.Contains(p.Kind)||
                    Art(p.Kind,p.Variant,nearLod).Fades&&Art(p.Kind,p.Variant,farLod).Fades;
                if(nearLod==farLod)QueueScatterAdmission(chunk,i,nearLod,0,(float)blend.Visibility,shadowOnly);
                else if(!compatible)QueueScatterAdmission(chunk,i,blend.Blend<.5?nearLod:farLod,0,1,shadowOnly);
                else {float split=(float)(blend.Visibility*(1-blend.Blend));QueueScatterAdmission(chunk,i,nearLod,0,split,shadowOnly);QueueScatterAdmission(chunk,i,farLod,split,(float)blend.Visibility,shadowOnly);}
                if(shadowOnly){counts.Shadow++;continue;}counts.Objects++;
                if(IsSpecialist(p.Kind))counts.Specialists++;
                if(p.Kind==ScatterKind.MidPlant)counts.Mid++;
                if(p.Kind==ScatterKind.GeneratedTree)counts.Trees++;
            }
            }
        chunk.AdmissionCounts=counts;
    }
    void AddScatterInstance(ScatterChunk chunk,int index,in ScatterInstance p,int lod,float low,float high,bool shadowOnly,int artVariant=int.MinValue)
    {
        if(!WorldGenPerformance.FineCullTrace){AddScatterInstanceCore(chunk,index,p,lod,low,high,shadowOnly,artVariant);return;}
        long trace=WorldGenPerformance.TraceBegin();AddScatterInstanceCore(chunk,index,p,lod,low,high,shadowOnly,artVariant);WorldGenPerformance.TraceEnd(28,trace);
    }
    void AddScatterInstanceCore(ScatterChunk chunk,int index,in ScatterInstance p,int lod,float low,float high,bool shadowOnly,int artVariant)
    {
        if(high-low<.0001f)return;
        bool casts=TerrainVideoOptions.VegetationShadows&&p.Kind!=ScatterKind.Grass&&!IsSpecialist(p.Kind)&&lod<(p.Kind==ScatterKind.MidPlant?1:2)&&
            (p.Kind!=ScatterKind.MidPlant||TerrainVideoOptions.MidPlantShadows)&&(p.Kind!=ScatterKind.GeneratedTree||TerrainVideoOptions.TreeShadows);
        if(casts&&ScatterReplacesTreeShadow(p))casts=false;
        if(casts&&!MayCastVisibleShadow(chunk.Bounds[index],scatterEye))casts=false;
        if(shadowOnly&&!casts)return;
        int variant=artVariant==int.MinValue?p.Variant:artVariant;
        // Reed stands already vary through instance yaw, dimensions, tint and
        // wind. Reuse one close stem arrangement per species instead of four
        // otherwise identical materials with only a few instances in each.
        bool reed=p.Kind==ScatterKind.MidPlant&&((variant>>27)&7)==(int)MidGrowthForm.ReedStand;
        if(reed&&!WorldGenPerformance.LegacyReedFar)variant&=~3;
        // All distant reeds use the same tiny silhouette. Keep each species'
        // pigment in the instance tint, as with shared distant tree models.
        // This changes neither their identities nor roots/scales/rotations.
        bool sharedReed=reed&&lod==2&&!WorldGenPerformance.LegacyReedFar;
        int reedSpecies=variant;
        if(sharedReed)variant=(int)MidGrowthForm.ReedStand<<27;
        if(p.Kind==ScatterKind.GeneratedTree&&TerrainVideoOptions.TreeRebuild)variant=LocalTreePrototype.PrototypeCode(variant);
        // Shadow eligibility varies with distance even within one model/LOD.
        // The old key inherited the first member's shadow mode for the entire
        // batch, making harmless group reordering change other objects' shadows.
        long key=ScatterArtKey(p.Kind,variant,lod)|(shadowOnly?1L<<60:0)|(casts?1L<<59:0);
        int distanceBand=TerrainVideoOptions.FrontToBackTrees&&p.Kind==ScatterKind.GeneratedTree&&!shadowOnly?(int)((chunk.Roots[index]-scatterEye).magnitude/64):0;
        var batchKey=(key,distanceBand);
        if(!activeScatterBatches.TryGetValue(batchKey,out var batch)||batch.Count==batch.Matrices.Length)
        {
            if(batchPool.Count>0){int last=batchPool.Count-1;batch=batchPool[last];batchPool.RemoveAt(last);}else batch=new DrawBatch();
            batch.Key=key;long artTrace=WorldGenPerformance.TraceBegin();batch.Model=Art(p.Kind,variant,lod);WorldGenPerformance.TraceEnd(51,artTrace);batch.Shadows=shadowOnly?ShadowCastingMode.ShadowsOnly:casts?ShadowCastingMode.On:ShadowCastingMode.Off;
            var firstPart=batch.Model.Parts[0];batch.WindSlots.Clear();
            batch.SharedWind=UseSharedTreeWind&&p.Kind==ScatterKind.GeneratedTree&&batch.Model.Parts.Length==1&&IsTreeSurfaceShader(firstPart.Material.shader)&&firstPart.Material.GetFloat("_Impostor")<.5f;
            batch.WindFlex=batch.SharedWind?firstPart.Material.GetVector("_PlantTraits").x:0;
            activeScatterBatches[batchKey]=batch;drawBatches.Add(batch);
        }
        // Explicit wind-inclusive bounds also protect the engine's group culler.
        if(batch.Count==0)batch.Bounds=chunk.Bounds[index];else batch.Bounds.Encapsulate(chunk.Bounds[index]);
        // Tree/mid models are already unit-normalized. Do not perform thousands
        // of native matrix multiplications by identity whenever the view changes.
        batch.Matrices[batch.Count]=batch.Model.IdentityScale&&!WorldGenPerformance.Original?chunk.Matrices[index]:chunk.Matrices[index]*batch.Model.Scale;
        if(batch.SharedWind)
        {
            var m=batch.Matrices[batch.Count];batch.WindSlots.Add(treeWindRoots.Count);
            treeWindRoots.Add(new TreeWindRoot{PositionFlex=new Vector4(m.m03,m.m13,m.m23,batch.WindFlex),HeightAxis=new Vector4(m.m01,m.m11,m.m21,0)});
        }
        batch.Colors[batch.Count]=new Vector4((float)p.Color.X,(float)p.Color.Y,(float)p.Color.Z,1);
        if(sharedReed)
        {var actual=ReedFarPigment(reedSpecies);var shared=ReedFarPigment(variant);batch.Colors[batch.Count]=new Vector4((float)(p.Color.X*actual.X/shared.X),(float)(p.Color.Y*actual.Y/shared.Y),(float)(p.Color.Z*actual.Z/shared.Z),1);}
        // Pigment ignores the three individual structural-variant bits. The
        // current anatomical LOD models preserve all remaining pigment bits.
        if(p.Kind==ScatterKind.GeneratedTree&&TerrainVideoOptions.TreeRebuild&&(p.Variant&~7)!=(variant&~7))
        {var actual=TreePigment(p.Variant);var shared=TreePigment(variant);batch.Colors[batch.Count]=new Vector4((float)(p.Color.X*actual.X/Math.Max(.01,shared.X)),(float)(p.Color.Y*actual.Y/Math.Max(.01,shared.Y)),(float)(p.Color.Z*actual.Z/Math.Max(.01,shared.Z)),1);}
        if(p.Kind==ScatterKind.GeneratedTree)batch.Colors[batch.Count].w=(int)p.LeafHabit+1;
        batch.SourceIds[batch.Count]=p.Id;batch.Fades[batch.Count]=new Vector4(low,high,0,0);batch.Count++;
    }
    readonly HashSet<ulong> scatterNaturalRemovals=new HashSet<ulong>();
    void QueueNaturalScatterRemoval(ulong id)
    {scatterDirty=true;if(WorldGenPerformance.Original)return;scatterNaturalRemovals.Add(id);}
    void ApplyNaturalScatterRemovals()
    {
        if(scatterNaturalRemovals.Count==0)return;
        foreach(var batch in drawBatches)
        {
            bool changed=false;
            for(int i=batch.Count-1;i>=0;i--)
            {
                if(!scatterNaturalRemovals.Contains(batch.SourceIds[i]))continue;
                int last=--batch.Count;changed=true;
                if(i!=last)
                {
                    batch.SourceIds[i]=batch.SourceIds[last];batch.Matrices[i]=batch.Matrices[last];batch.Colors[i]=batch.Colors[last];batch.Fades[i]=batch.Fades[last];
                    if(batch.PartMatrices!=null)foreach(var part in batch.PartMatrices)if(part!=null&&!ReferenceEquals(part,batch.Matrices))part[i]=part[last];
                    if(batch.SharedWind)batch.WindSlots[i]=batch.WindSlots[last];
                }
                if(batch.SharedWind)batch.WindSlots.RemoveAt(last);
            }
            if(!changed)continue;
            batch.UsedColors.Clear();batch.UsedFades.Clear();for(int i=0;i<batch.Count;i++){batch.UsedColors.Add(batch.Colors[i]);batch.UsedFades.Add(batch.Fades[i]);}
            batch.Properties.Clear();batch.CompactProperties=true;
            if(batch.Count>0){batch.Properties.SetVectorArray("_Tint",batch.UsedColors);batch.Properties.SetVectorArray("_LodTransition",batch.UsedFades);if(batch.SharedWind)batch.Properties.SetFloatArray("_TreeWindSlot",batch.WindSlots);}
        }
        scatterNaturalRemovals.Clear();
    }
    void LateUpdate()
    {
        long wholeLate=WorldGenPerformance.TraceBegin();
        try
        {
        if(closed)return;UpdateDeferredNpcPoses();UpdatePresentedCameraTrace();CaptureMouse();UpdateAttachedProjectiles();UpdateInventoryVisuals();if(SharedHumanMotion)UpdateCamera();UpdateSunPresentation();long trace=WorldGenPerformance.TraceBegin();UpdateCanopyShade();WorldGenPerformance.TraceEnd(15,trace);
        bool completion=WorldGenPerformance.Measuring&&WorldGenPerformance.ProfileRenderCompletion&&weatherCheckTarget!=null&&view!=null;
        long renderStarted=completion?System.Diagnostics.Stopwatch.GetTimestamp():0;
        long started=WorldGenPerformance.Begin();DrawScatter();WorldGenPerformance.End(1,started);started=WorldGenPerformance.Begin();trace=WorldGenPerformance.TraceBegin();DrawGroundCover();WorldGenPerformance.TraceEnd(14,trace);WorldGenPerformance.End(2,started);
        DrawFireflyGlows();
        if(weatherCheckTarget!=null&&view!=null){long cameraTrace=WorldGenPerformance.TraceBegin();view.Render();WorldGenPerformance.TraceEnd(8,cameraTrace);}
        if(completion){WeatherCheckGpuBarrier();WorldGenPerformance.CompletedRenderMs=(System.Diagnostics.Stopwatch.GetTimestamp()-renderStarted)*1000d/System.Diagnostics.Stopwatch.Frequency;}
        }
        finally{WorldGenPerformance.TraceEnd(48,wholeLate);}
    }
    void DrawScatter()
    {
        ApplyNaturalScatterRemovals();
        if(landMaterial!=null&&landMaterial.GetFloat("_ForestFarEnabled")!=(TerrainVideoOptions.FarForest?1:0)){landMaterial.SetFloat("_ForestFarEnabled",TerrainVideoOptions.FarForest?1:0);PublishTerrainScene();}
        ScatterDrawCalls=ForestDrawCalls=TreeShadowDraws=0;if(!Ready||frame==null||terrain==null||!ScatterEnabled||view==null||TerrainDiagnostics.HidePlants)return;
        // Cache publication/teleport invalidation can happen in LateUpdate.
        // Switch crown/trunk submission in the same frame, without a bright flash.
        if(usingCoarseTreeShadows!=CoarseTreeShadows)BuildScatterBatches();
        UpdateEfficientTreeMaterials();PrepareSharedTreeWind();
        DrawTreeShadowProxies();
        // Active local batches must keep their deferred tree bake alive even
        // when the camera is still and no batch rebuild happens for >3 seconds.
        // Distant forest batches already refresh this same residency clock.
        double drawnAt=Time.realtimeSinceStartupAsDouble;
        foreach(var batch in drawBatches)batch.Model.LastUsed=drawnAt;
        foreach(var batch in drawBatches)for(int j=0;j<batch.Model.Parts.Length;j++)
        {
            if(batch.Count==0)continue;
            var kind=(ScatterKind)((batch.Key>>2)&63);
            if(TerrainDiagnostics.HideTrees&&(kind==ScatterKind.GeneratedTree||kind==ScatterKind.Broadleaf||kind==ScatterKind.Conifer||kind==ScatterKind.SavannaTree))continue;
            var part=batch.Model.Parts[j];
            // Prefab child transforms are art only; default placeholders have an identity part transform.
            Matrix4x4[] matrices=batch.Matrices;
            if(part.Local!=Matrix4x4.identity)matrices=batch.PartMatrices[j];
            var parameters=new RenderParams(part.Material){camera=view,layer=30,worldBounds=batch.Bounds,matProps=batch.Properties,shadowCastingMode=batch.Shadows,receiveShadows=true};
            Graphics.RenderMeshInstanced(in parameters,part.Mesh,part.Submesh,matrices,batch.Count);ScatterDrawCalls++;
        }
        long trace=WorldGenPerformance.TraceBegin();DrawForestFields();WorldGenPerformance.TraceEnd(16,trace);
    }
    void DisposeScatter()
    {
        DisposeBurstScatter();
        DisposePlayerSolids();
        DisposePlayerWater();
        DisposeTreeEfficiency();
        DisposeFoliageShadows();
        DisposeTreeImpostors();
        ResetForestFields();
        if(groundCoverMaterial!=null)Destroy(groundCoverMaterial);
        if(groundCanopyMaterial!=null)Destroy(groundCanopyMaterial);
        if(groundClumpMaterial!=null)Destroy(groundClumpMaterial);
        groundClumpIndices?.Dispose();groundClumpIndices=null;
        // Shared generated maps belong to Resources, not this scene.
        grassFieldTexture=null;
        mossFieldTexture=null;lichenFieldTexture=null;
        if(generatedGround!=null)foreach(var texture in generatedGround)Destroy(texture);
        if(treeLeaves!=null)Destroy(treeLeaves);
        foreach(var mesh in ownedScatterMeshes)Destroy(mesh);foreach(var material in ownedScatterMaterials)Destroy(material);
        if(lightingSaved){RenderSettings.sun=precedingSun;RenderSettings.ambientMode=precedingAmbient;RenderSettings.ambientSkyColor=precedingSky;RenderSettings.ambientEquatorColor=precedingEquator;RenderSettings.ambientGroundColor=precedingGround;}
    }
}
