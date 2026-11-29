using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    const int InitialAnimalCapacity=128,AnimalBones=128;
    sealed class AnimalModel
    {public WorldGenFaunaAsset Asset;public AssetBundle Bundle;public Material Material;public int Users;public double LastUse;public FaunaCollisionSurface Collision;public bool OwnCoats;}
    sealed class Animal
    {
        public FaunaPrototypeSpawn Spawn;public AnimalModel Model;public GameObject Root;public MeshRenderer Renderer;public MaterialPropertyBlock Props;
        public int Slot;public double X,Z,HomeX,HomeZ,GroundY,NextDecision,Time,OldTime,BlendAge,Life,NextGround;
        public double SnowOffset;public V SnowOffsetPosition;
        public float Heading,TargetHeading,Speed,TargetSpeed,Fade,NominalSpeed;
        public FaunaRuntimeClip Clip,OldClip;public bool Wanted=true,Manual,Retired;public Vector4 Parts;
        public V Planet,TrackAnchor;public Rng Random;public AmbientFaunaSpecies Firefly;public float FireflyGlow;
        public double BehaviourAt,ObstacleAt,NextPoseAt,AttackAt,AirHeight,AirTargetHeight,PerchHeight,PerchUntil,NextPerch;public bool PerchSelected,Perched,ThreatWasPlayer,FishingTethered;public V PerchPosition,FishingAnchor;public double FishingReach;public long NpcAssailant,NpcHuntTarget;
        public double Health,MaximumHealth,MassKg,ThreatUntil,ThreatX,ThreatZ,CorpseHeightOffset;public bool Dead=>Health<=0;public int Coat;public WorldGenFaunaRagdoll Ragdoll;public WorldGenBloodCanvas Blood;public Vector3[] CollisionVertices;public int CollisionFrame=-1;
        public BleedingState Bleeding;public ExertionState Exertion=new ExertionState();public ExertionProfile EffortProfile;public WildlifeSenses Senses;public WildlifeAwarenessState Awareness=new WildlifeAwarenessState();
        public double LastPerception,ActionUntil,NextScan,AlertVoiceAt;public string BehaviourAction="";public Vector3 LastMove;public bool SeekingCover;
        public WildlifeBehaviourProfile Behaviour;public double CoverAt,VisualCover,DefendWarnUntil,CorneredUntil,HuntMemoryUntil,HuntX,HuntZ;public ulong HuntTargetId;public float AirPitch;
        public double AirWaterM=double.NaN,AirWaterAt;
        public CompanionDog Dog;public double DogWarningAt;
    }
    FaunaPrototypePlanner animalPlanner;
    Task<List<FaunaPrototypeSpawn>> animalPlan;LocalTerrainFrame animalPlanFrame,animalFrame;
    readonly Dictionary<ulong,Animal> animals=new Dictionary<ulong,Animal>();
    readonly Dictionary<string,AnimalModel> animalModels=new Dictionary<string,AnimalModel>();
    readonly HashSet<string> animalLoadFailures=new HashSet<string>();
    readonly List<FaunaPrototypeSpawn> animalWanted=new List<FaunaPrototypeSpawn>();
    readonly List<ulong> animalRemoval=new List<ulong>();
    readonly Stack<int> animalSlots=new Stack<int>();
    Matrix4x4[] animalBoneData=Array.Empty<Matrix4x4>();double animalAllocationRetry;
    GraphicsBuffer animalBoneBuffer;Shader animalShader;Coroutine animalLoading;AssetBundleCreateRequest animalBundleRequest;AssetBundle animalPendingBundle;
    FaunaTextureUpload animalCoatUpload;
    Task<FaunaTextureUpload> animalCoatRead;
    static LocalTerrainExplorer animalSceneOwner;
    V animalPlanAt;double nextAnimalPlan;int animalCandidates;bool animalDisposed;
    readonly bool animalDisabled=Array.Exists(Environment.GetCommandLineArgs(),x=>x=="--worldgen-no-animals");
    public string AnimalFaunaDebug=>animalPlanner==null?"Wildlife off":"Wildlife "+animals.Count+" animals; "+wildlifeGroups.Count+" tracked groups; GPU capacity "+animalBoneData.Length/AnimalBones+", "+animalModels.Count+" loaded models; "+animalPlanner.MappedTaxa+" native taxa mapped"+(animalPlan!=null?"; planning":"")+(animalLoading!=null?"; loading":"")+(animalLoadFailures.Count>0?"; "+animalLoadFailures.Count+" asset failures":"");
    void InitializeAnimalFauna()
    {
        if(sourceWorld==null||sourceWorld.Ecology==null||animalDisabled&&portableCoatWanted.Count==0)return;
        var catalogue=Resources.Load<TextAsset>("WorldGenFaunaCatalogue");animalShader=Resources.Load<Shader>("WorldGenFauna");
        if(catalogue==null||animalShader==null||!animalShader.isSupported){Debug.LogWarning("Visible fauna assets/shader unavailable.");return;}
        var profiles=JsonUtility.FromJson<FaunaPrototypeCatalogue>(catalogue.text);
        if(profiles.version!=1||profiles.animals.Length!=177)throw new InvalidDataException("Visible fauna catalogue mismatch");
        animalProfiles=profiles.animals;
        // Portable hides still need their exact source coats when wildlife
        // actors are disabled. They do not need an animal planner or palette.
        if(animalDisabled)return;
        foreach(var profile in animalProfiles)profile.PrepareLocomotion();
        animalPlanner=new FaunaPrototypePlanner(sourceWorld,terrain,animalProfiles,HorizontalScale);InitializeWildlifeHealth();
        GrowAnimalPalette();animalSceneOwner=this;MergeSavedWildlifeCandidates(animalWanted);
    }
    bool GrowAnimalPalette()
    {
        if(animalSlots.Count>0)return true;
        if(Time.realtimeSinceStartupAsDouble<animalAllocationRetry)return false;
        GraphicsBuffer buffer=null;
        try
        {
            int old=animalBoneData.Length/AnimalBones;long capacity=old==0?InitialAnimalCapacity:(long)old*2;
            long matrices=capacity*AnimalBones,bytes=matrices*64;
            if(matrices>int.MaxValue||bytes>SystemInfo.maxGraphicsBufferSize)throw new InvalidOperationException("Graphics API buffer size exhausted");
            var data=new Matrix4x4[(int)matrices];Array.Copy(animalBoneData,data,animalBoneData.Length);
            for(int i=animalBoneData.Length;i<data.Length;i++)data[i]=Matrix4x4.identity;
            buffer=new GraphicsBuffer(GraphicsBuffer.Target.Structured,data.Length,64);buffer.SetData(data);
            var previous=animalBoneBuffer;animalBoneBuffer=buffer;buffer=null;animalBoneData=data;
            Shader.SetGlobalBuffer("_FaunaBones",animalBoneBuffer);previous?.Dispose();
            for(int i=(int)capacity-1;i>=old;i--)animalSlots.Push(i);return true;
        }
        catch(Exception error) when(error is OutOfMemoryException||error is ArgumentException||error is InvalidOperationException)
        {buffer?.Dispose();animalAllocationRetry=Time.realtimeSinceStartupAsDouble+5;PostExplorerChat("Could not allocate more animal pose storage: "+error.Message+". Pending spawns remain queued; /spawn clear cancels them.",true);return false;}
    }
    FaunaPrototypeSpawn NextVisibleAnimalModel()
    {
        foreach(var spawn in animalWanted)
            if(!animalModels.ContainsKey(spawn.Profile.slug)&&!animalLoadFailures.Contains(spawn.Profile.slug)&&SpawnViewDistance(spawn)<=spawn.Profile.PreloadRadiusM)return spawn;
        return null;
    }
    FaunaPrototypeSpawn NextManualAnimalModel()
    {
        foreach(var spawn in animalManualWanted)
            if(!animalModels.ContainsKey(spawn.Profile.slug)&&!animalLoadFailures.Contains(spawn.Profile.slug))return spawn;
        return null;
    }
    FaunaPrototypeProfile NextPortableCoatModel()
    {
        foreach(var profile in animalProfiles)
            if(portableCoatWanted.Contains(profile.slug)&&!animalModels.ContainsKey(profile.slug)&&!animalLoadFailures.Contains(profile.slug))return profile;
        return null;
    }
    double SpawnViewDistance(FaunaPrototypeSpawn spawn)
    {
        var at=spawn.Position;
        if(WildlifeBehaviourEnabled&&!spawn.Profile.tiny&&wildlifeGroups.TryGetValue(spawn.GroupId,out var group))
        {
            // A completed visual queue can briefly outlive a long teleport.
            // Such groups cannot be seen here and have no coordinates in this
            // tangent chart; retain their world records without projecting them.
            if(V.Dot(group.Position,frame.Origin)<=0)return double.PositiveInfinity;
            at=GroupMemberPosition(spawn,group);
        }
        return (at-Position).Length*frame.RadiusM;
    }
    void UpdateAnimalFauna()
    {
        if(animalDisposed||!Ready)return;
        if(animalDisabled)
        {
            if(animalProfiles.Length==0)
            {
                if(portableCoatWanted.Count==0)return;
                InitializeAnimalFauna();
            }
            if(animalLoading==null&&CenterReady)
            {
                var profile=NextPortableCoatModel();
                if(profile!=null){EvictAnimalModel();animalLoading=StartCoroutine(LoadAnimalModel(profile));}
            }
            return;
        }
        if(animalPlanner==null)return;
        double now=Time.realtimeSinceStartupAsDouble;
        if(!ReferenceEquals(animalFrame,frame))
        {
            var previousFrame=animalFrame;animalFrame=frame;nextAnimalPlan=0;nextWildlifeIndex=0;
            foreach(var pair in animals.ToArray())
            {
                var animal=pair.Value;
                // A long-distance teleport can put old actors outside this
                // chart's hemisphere. Retire them before reprojecting memories.
                if((animal.Planet-Position).Length*frame.RadiusM>Math.Max(1000,animal.Spawn.Profile.VisibleRadiusM*1.25)){RemoveAnimal(pair.Key);continue;}
                if(previousFrame!=null)
                {
                    var cue=previousFrame.Position(animal.Awareness.LastX,animal.Awareness.LastZ);
                    TerrainHandoff.Coordinates(frame,cue,out animal.Awareness.LastX,out animal.Awareness.LastZ);
                    var threat=previousFrame.Position(animal.ThreatX,animal.ThreatZ);
                    TerrainHandoff.Coordinates(frame,threat,out animal.ThreatX,out animal.ThreatZ);
                    if(animal.HuntMemoryUntil>animal.Life)
                    {var prey=previousFrame.Position(animal.HuntX,animal.HuntZ);TerrainHandoff.Coordinates(frame,prey,out animal.HuntX,out animal.HuntZ);}
                }
                TerrainHandoff.Coordinates(frame,animal.Planet,out animal.X,out animal.Z);
                TerrainHandoff.Coordinates(frame,animal.Spawn.Position,out animal.HomeX,out animal.HomeZ);
                animal.GroundY=frame.SurfaceY(animal.Planet,animal.Spawn.GroundM);animal.NextGround=0;
            }
        }
        if(animalPlan!=null&&animalPlan.IsCompleted)
        {
            if(animalPlan.IsFaulted)Debug.LogWarning("Visible fauna placement: "+animalPlan.Exception.GetBaseException().Message);
            else if(!animalPlan.IsCanceled&&ReferenceEquals(animalPlanFrame,frame))
            {
                var playerAt=Position;double radius=frame.RadiusM;
                // Share the model cache across media, rather than loading every
                // ground species before considering nearby birds or insects.
                animalPlan.Result.RemoveAll(s=>ManagedWildlifeSuppressed(s.Id));RegisterWildlifeGroups(animalPlan.Result);MergeSavedWildlifeCandidates(animalPlan.Result);animalWanted.Clear();
                // Regional records retain distant groups. Only visual candidates
                // belong in the per-frame admission/model-loading list.
                animalWanted.AddRange(animalPlan.Result.Where(s=>SpawnViewDistance(s)<=s.Profile.PreloadRadiusM*1.15).OrderBy(s=>SpawnViewDistance(s)/Math.Max(1,s.Profile.VisibleRadiusM)).ThenBy(s=>s.Id));animalCandidates=animalWanted.Count;
                var ids=new HashSet<ulong>(animalWanted.Select(s=>s.Id));foreach(var animal in animals.Values)animal.Wanted=ManagedLivestockId(animal.Spawn.Id)||animal.Dog!=null||animal.Manual||ids.Contains(animal.Spawn.Id)||!animal.Dead&&animal.Bleeding?.Rate>1e-7;
            }
            animalPlan=null;
        }
        bool stopped=paused||mapOpen||ecologyOpen||CommandChatStopped;
        if(!stopped&&CenterReady&&HeightAboveGround<1200&&animalPlan==null&&
           (now>=nextAnimalPlan||(Position-animalPlanAt).Length*frame.RadiusM>50))
        {
            nextAnimalPlan=now+4;animalPlanAt=Position;animalPlanFrame=frame;
            V at=Position;var weather=CurrentWeather;double hour=LocalSolarHour,scale=HorizontalScale,year=skyYear,temperature=weather.TemperatureC;
            double humidity=weather.Humidity, rain=weather.RainMmPerHour,wind=Math.Sqrt(weather.WindEastMps*weather.WindEastMps+weather.WindNorthMps*weather.WindNorthMps);var planner=animalPlanner;var token=cancellation.Token;
            animalPlan=Task.Run(()=>planner.Build(at,scale,hour,token,year,temperature,humidity,rain,wind),token);
        }
        bool localPopulation=HeightAboveGround<1200;
        if(!localPopulation){animalWanted.Clear();animalManualWanted.Clear();animalManualRequests.Clear();foreach(var animal in animals.Values)animal.Wanted=false;}
        if(!stopped&&localPopulation)
        {
            UpdateManagedLivestock();UpdateLocalDogs();UpdateManualAnimalSpawns();
            long admission=System.Diagnostics.Stopwatch.GetTimestamp();
            foreach(var spawn in animalWanted)
            {
                if(animals.ContainsKey(spawn.Id)||!animalModels.TryGetValue(spawn.Profile.slug,out var model))continue;
                if(SpawnViewDistance(spawn)>spawn.Profile.VisibleRadiusM)continue;
                if(!AddAnimal(spawn,model))break;
                if((System.Diagnostics.Stopwatch.GetTimestamp()-admission)*1000d/System.Diagnostics.Stopwatch.Frequency>1.5)break;
            }
            if(animalLoading==null&&CenterReady)
            {
                var next=NextManualAnimalModel()??NextVisibleAnimalModel();
                var profile=NextPortableCoatModel()??next?.Profile;
                if(profile!=null)
                {
                    EvictAnimalModel(); // Recycle unused models, never discard an active species for a count.
                    if(!File.Exists(Path.Combine(Application.streamingAssetsPath,"fauna",profile.bundle)))
                    {animalLoadFailures.Add(profile.slug);Debug.LogWarning("Missing fauna bundle "+profile.slug);}
                    else animalLoading=StartCoroutine(LoadAnimalModel(profile));
                }
            }
        }
        long waitBegan=System.Diagnostics.Stopwatch.GetTimestamp();int localSteps=stopped?1:LocalSceneSteps;
        float dt=stopped?0:campResting||campSleeping?(float)LocalSceneDelta:Math.Min(.1f,Time.unscaledDeltaTime);if(!stopped){UpdateWildlifeGroups();IndexWildlifeNeighbours();}
        animalRemoval.Clear();int paletteLength=0;
        foreach(var pair in animals)
        {
            var animal=pair.Value;
            double distance=(animal.Planet-Position).Length*frame.RadiusM;
            if(distance>animal.Spawn.Profile.VisibleRadiusM*1.25&&(animal.Dead||!(animal.Bleeding?.Rate>1e-7)))animal.Wanted=false;
            animal.Fade=Mathf.MoveTowards(animal.Fade,animal.Wanted?1:0,Math.Max(.001f,dt)*2);
            if(!animal.Wanted&&animal.Fade<=0){animalRemoval.Add(pair.Key);continue;}
            for(int step=0;step<localSteps;step++)UpdateAnimal(animal,dt/localSteps);
            paletteLength=Math.Max(paletteLength,(animal.Slot+1)*AnimalBones);
        }
        foreach(ulong id in animalRemoval)RemoveAnimal(id);
        if(paletteLength>0)animalBoneBuffer.SetData(animalBoneData,0,0,paletteLength);WaitCpu(waitBegan);
    }
    IEnumerator LoadAnimalModel(FaunaPrototypeProfile profile)
    {
        string path=Path.Combine(Application.streamingAssetsPath,"fauna",profile.bundle);
        if(FaunaTextureUpload.TrialDirectory!=null)
        {string trial=Path.Combine(FaunaTextureUpload.TrialDirectory,profile.bundle);if(File.Exists(trial))path=trial;}
        if(!File.Exists(path)){animalLoadFailures.Add(profile.slug);Debug.LogWarning("Missing fauna bundle "+profile.slug);animalLoading=null;yield break;}
        WorldGenPerformance.TraceFauna(profile.slug,"bundle-request");
        animalBundleRequest=AssetBundle.LoadFromFileAsync(path);yield return animalBundleRequest;
        WorldGenPerformance.TraceFauna(profile.slug,"bundle-ready");
        animalPendingBundle=animalBundleRequest.assetBundle;animalBundleRequest=null;
        if(animalDisposed){animalPendingBundle?.Unload(true);animalPendingBundle=null;yield break;}
        if(animalPendingBundle==null){animalLoadFailures.Add(profile.slug);animalLoading=null;yield break;}
        var request=animalPendingBundle.LoadAllAssetsAsync<WorldGenFaunaAsset>();yield return request;
        WorldGenPerformance.TraceFauna(profile.slug,"asset-ready");
        var asset=request.allAssets.OfType<WorldGenFaunaAsset>().FirstOrDefault();
        if(asset==null||asset.Slug!=profile.slug||asset.BoneCount>AnimalBones||asset.Clips==null||asset.Clips.Length==0)
        {animalPendingBundle.Unload(true);animalPendingBundle=null;animalLoadFailures.Add(profile.slug);animalLoading=null;yield break;}
        string hitRoot=Path.Combine(Application.streamingAssetsPath,"fauna-collision"),hitSlug=asset.Slug,hitSource=asset.SourceSha256;int hitBones=asset.BoneCount;
        var hitSkin=animalDisabled?null:Task.Run(()=>new FaunaCollisionSurface(hitSlug,hitSource,hitBones,hitRoot));while(hitSkin!=null&&!hitSkin.IsCompleted)yield return null;
        WorldGenPerformance.TraceFauna(profile.slug,"collision-ready");
        if(animalDisposed||hitSkin?.IsFaulted==true)
        {if(hitSkin?.IsFaulted==true)Debug.LogError("Wildlife hit-skin load: "+hitSkin.Exception.GetBaseException().Message);animalPendingBundle?.Unload(true);animalPendingBundle=null;animalLoadFailures.Add(profile.slug);animalLoading=null;yield break;}
        string extraPath=Path.Combine(Application.streamingAssetsPath,"fauna-motion",profile.slug+".bin.gz");
        if(!animalDisabled&&File.Exists(extraPath))
        {
            var basePoses=asset.Poses;var baseMorphs=asset.Morphs;var baseClips=asset.Clips;var extraToken=cancellation.Token;
            var extra=Task.Run(()=>new FaunaAdditionalMotion(extraPath,hitSlug,hitSource,hitBones,basePoses,baseMorphs,baseClips,extraToken));while(!extra.IsCompleted)yield return null;
            if(animalDisposed){animalPendingBundle?.Unload(true);animalPendingBundle=null;animalLoading=null;yield break;}
            if(extra.IsCompletedSuccessfully)extra.Result.Append(asset);else Debug.LogWarning("Additional motion skipped: "+profile.slug+" / "+extra.Exception?.GetBaseException().Message);
        }
        bool ownCoats=asset.Coats==null;
        WorldGenPerformance.TraceFauna(profile.slug,"motion-ready");
        if(ownCoats)
        {
            string coatPath=Path.Combine(Path.GetDirectoryName(path),profile.slug+".coats");
            var coatRead=animalCoatRead=Task.Run(()=>new FaunaTextureUpload(coatPath));while(!coatRead.IsCompleted)yield return null;
            if(animalDisposed)yield break;
            animalCoatRead=null;
            if(coatRead.IsFaulted)
            {Debug.LogError("Fauna coat stream: "+coatRead.Exception.GetBaseException().Message);animalPendingBundle.Unload(true);animalPendingBundle=null;animalLoadFailures.Add(profile.slug);animalLoading=null;yield break;}
            animalCoatUpload=coatRead.Result;var upload=animalCoatUpload.Upload();
            WorldGenPerformance.TraceFauna(profile.slug,"coat-begin");
            while(true)
            {
                // Coroutine resumes happen after the explorer's update. Respect
                // the same installation budget already used by terrain/trees,
                // instead of adding another independent upload allowance.
                if(!CanInstall){yield return null;continue;}
                int previousPieces=animalCoatUpload.Pieces;bool hadResult=animalCoatUpload.Result!=null;
                long uploadStarted=System.Diagnostics.Stopwatch.GetTimestamp();
                bool more=false;Exception failure=null;try{more=upload.MoveNext();}catch(Exception error){failure=error;}
                if(animalCoatUpload.Pieces!=previousPieces||!hadResult&&animalCoatUpload.Result!=null)
                {installationsThisFrame++;frameUploadMs+=(System.Diagnostics.Stopwatch.GetTimestamp()-uploadStarted)*1000d/System.Diagnostics.Stopwatch.Frequency;}
                if(failure!=null)
                {Debug.LogError("Fauna coat upload: "+failure.Message);animalCoatUpload.Dispose();animalCoatUpload=null;animalPendingBundle.Unload(true);animalPendingBundle=null;animalLoadFailures.Add(profile.slug);animalLoading=null;yield break;}
                if(!more)break;yield return upload.Current;
            }
            asset.Coats=animalCoatUpload.TakeResult();
            WorldGenPerformance.TraceFauna(profile.slug,"coat-ready");
            Debug.Log("FAUNA COAT STREAM READY "+profile.slug+" pieces="+animalCoatUpload.Pieces);
            animalCoatUpload.Dispose();animalCoatUpload=null;
        }
        var material=new Material(animalShader){name="Wildlife "+profile.slug};
        material.SetTexture("_Coats",asset.Coats);material.SetTexture("_Mask",asset.Mask);material.SetTexture("_Normals",asset.Normal);material.SetFloat("_VegetationSceneEnabled",1);
        animalModels.Add(profile.slug,new AnimalModel{Asset=asset,Bundle=animalPendingBundle,Material=material,Collision=hitSkin?.Result,LastUse=Time.realtimeSinceStartupAsDouble,OwnCoats=ownCoats});
        WorldGenPerformance.TraceFauna(profile.slug,"model-published");
        animalPendingBundle=null;animalLoading=null;
    }
    bool EvictAnimalModel()
    {
        var old=animalModels.Where(p=>p.Value.Users==0&&!portableCoatWanted.Contains(p.Key)&&
            !animalManualWanted.Any(s=>s.Profile.slug==p.Key)&&
            !animalWanted.Any(s=>s.Profile.slug==p.Key&&SpawnViewDistance(s)<=s.Profile.PreloadRadiusM))
            .OrderBy(p=>p.Value.LastUse).FirstOrDefault();if(old.Value==null)return false;
        Destroy(old.Value.Material);if(old.Value.OwnCoats)Destroy(old.Value.Asset.Coats);old.Value.Bundle.Unload(true);animalModels.Remove(old.Key);return true;
    }
    bool AddAnimal(FaunaPrototypeSpawn spawn,AnimalModel model,bool manual=false)
    {
        if(!GrowAnimalPalette())return false;
        var root=new GameObject(spawn.Profile.name,typeof(MeshFilter),typeof(MeshRenderer));root.layer=30;root.transform.SetParent(transform,false);
        root.transform.localScale=Vector3.one*(float)spawn.Profile.lengthM;
        root.GetComponent<MeshFilter>().sharedMesh=model.Asset.Mesh;var renderer=root.GetComponent<MeshRenderer>();renderer.sharedMaterial=model.Material;
        renderer.shadowCastingMode=spawn.Profile.lengthM>=.35?ShadowCastingMode.On:ShadowCastingMode.Off;renderer.receiveShadows=true;renderer.lightProbeUsage=LightProbeUsage.Off;
        renderer.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
        var motionBounds=model.Asset.Mesh.bounds;motionBounds.Expand(.6f);renderer.localBounds=motionBounds;
        var rng=new Rng(sourceWorld.Recipe.Seed,"local-fauna-wander-1",unchecked((int)spawn.Hash));
        var animal=new Animal{Spawn=spawn,Model=model,Manual=manual,Root=root,Renderer=renderer,Slot=animalSlots.Pop(),Random=rng,Props=new MaterialPropertyBlock(),
            Heading=(float)(rng.Unit()*360),Time=rng.Unit()*7,GroundY=frame.SurfaceY(spawn.Position,spawn.GroundM)};
        TerrainHandoff.Coordinates(frame,spawn.Position,out animal.X,out animal.Z);animal.HomeX=animal.X;animal.HomeZ=animal.Z;animal.Planet=spawn.Position;
        if(spawn.Profile.derivedFirefly)animal.Firefly=AmbientFauna.For(sourceWorld).Region(sourceWorld.Ecology.Region[terrain.NearestCell(spawn.Position)]).FirstOrDefault(s=>s.Family==AmbientFaunaFamily.Firefly);
        animal.TargetHeading=animal.Heading;animal.Random=rng;animal.AirHeight=animal.AirTargetHeight=spawn.HeightM;animal.NextPerch=4+spawn.Hash%15;animal.ObstacleAt=animal.Life+(spawn.Hash%100)*.004;PlaceTrackedAnimal(animal);InitializeAnimalHealth(animal);
        int coat=wildlifeRecords.TryGetValue(spawn.Id,out var record)?Mathf.Clamp(record.Coat,0,model.Asset.Variations.Length-1):ChooseAnimalCoat(model.Asset,spawn);animal.Coat=coat;var options=model.Asset.Variations[coat].options;
        int option=(int)(spawn.Hash%(uint)options.Length);
        if(spawn.Profile.slug=="deer")
        {bool male=wildlifeGroups.TryGetValue(spawn.GroupId,out var social)&&social.Sex>=0?social.Sex==1:(spawn.Hash&1)!=0;option=male?1+(int)((spawn.Hash>>1)%(uint)Math.Max(1,options.Length-1)):0;}
        var parts=options[option].parts;animal.Parts=record?.Parts?.Length==4?new Vector4(record.Parts[0],record.Parts[1],record.Parts[2],record.Parts[3]):new Vector4(parts[0],parts[1],parts[2],parts[3]);
        animal.Props.SetFloat("_Coat",coat);animal.Props.SetInt("_PaletteOffset",animal.Slot*AnimalBones);animal.Props.SetVector("_Parts",animal.Parts);
        RestoreAnimalBlood(animal);animals.Add(spawn.Id,animal);model.Users++;model.LastUse=Time.realtimeSinceStartupAsDouble;
        AttachLocalDog(animal);AttachManagedLivestock(animal);if(!ManagedLivestockId(animal.Spawn.Id))DecideAnimal(animal);if(WildlifeBehaviourEnabled&&!spawn.Profile.tiny&&!ManagedLivestockId(animal.Spawn.Id)){animal.NextDecision=0;animal.TargetSpeed=0;AnimalRole(animal,"idle");}UpdateAnimal(animal,0);return true;
    }
    static int ChooseAnimalCoat(WorldGenFaunaAsset asset,FaunaPrototypeSpawn spawn)
    {
        var pool=new List<int>();for(int i=0;i<asset.Variations.Length;i++)
        {
            string name=asset.Variations[i].label.ToLowerInvariant();bool pale=name.Contains("white")||name.Contains("snow")||name.Contains("winter");
            if(name.Contains("fawn")||name.Contains("juvenile"))continue;
            bool male=(spawn.Hash&2)!=0;
            if(name.Contains("female")&&male||name.Contains(" male")&&!name.Contains("female")&&!male)continue;
            if(pale&&spawn.ColdC>0)continue;
            if(spawn.Aridity<.5&&(name.Contains("sand")||name.Contains("dry")||name.Contains("dun")))pool.Add(i);
            else if(spawn.ColdC< -8&&pale)pool.Add(i);
            else if(!pale)pool.Add(i);
        }
        if(pool.Count==0)return 0;return pool[(int)(Rng.Mix(unchecked((uint)spawn.CoatSeed))%(uint)pool.Count)];
    }
    void DecideAnimal(Animal animal)
    {
        var profile=animal.Spawn.Profile;var rng=animal.Random;double choice=rng.Unit();string role;
        if(profile.medium=="air")role=choice<.35&&animal.Model.Asset.Clips.Any(c=>c.role=="glide")?"glide":"fly";
        else if(profile.medium=="water")role="swim";
        else role=choice<.25?"idle":choice<.4?"run":choice<.6&&animal.Model.Asset.Clips.Any(c=>c.role=="trot")?"trot":"walk";
        var clip=animal.Model.Asset.Clips.FirstOrDefault(c=>c.role==role)??animal.Model.Asset.Clips.FirstOrDefault(c=>c.role=="walk")??animal.Model.Asset.Clips.First(c=>c.role=="idle");
        float speed=clip.role=="idle"?0:clip.role=="run"?(float)profile.runMps:clip.role=="trot"?(float)((profile.walkMps+profile.runMps)*.5):(float)profile.walkMps;
        animal.TargetSpeed=speed*(float)(.85+.3*rng.Unit());animal.NominalSpeed=Math.Max(.01f,(float)profile.ClipSpeed(clip.role));
        animal.TargetHeading=animal.Heading+(float)((rng.Unit()-.5)*240);
        double dx=animal.HomeX-animal.X,dz=animal.HomeZ-animal.Z;
        if(dx*dx+dz*dz>Math.Pow(Math.Min(profile.VisibleRadiusM*.45,Math.Max(8,profile.lengthM*20)),2))animal.TargetHeading=(float)(Math.Atan2(dx,dz)*180/Math.PI)+(float)((rng.Unit()-.5)*35);
        if(animal.Clip!=clip)
        {
            animal.OldClip=animal.Clip;animal.OldTime=animal.Time;animal.BlendAge=animal.Clip==null?1:0;
            animal.Time=animal.Clip==null?animal.Time:animal.Time/animal.Clip.duration*clip.duration;animal.Clip=clip;
        }
        animal.NextDecision=animal.Life+2+rng.Unit()*6;animal.Random=rng;
    }
    void UpdateAnimal(Animal animal,float dt)
    {
        if(animal.Dead){animal.Renderer.enabled=true;UpdateAnimalCorpse(animal,dt);return;}
        long animalTrace=WorldGenPerformance.TraceBegin();
        var profile=animal.Spawn.Profile;animal.Life+=dt;if(animal.Dog==null&&!ManagedLivestockId(animal.Spawn.Id)&&animal.Life>=animal.NextDecision&&!WildlifeBehaviourEnabled)DecideAnimal(animal);if(dt>0){if(UpdateManagedLivestockIntent(animal,dt)){}else if(animal.Dog!=null)UpdateDogIntent(animal);else UpdateAnimalBehaviour(animal);AvoidAnimalSolids(animal);}
        float turn=profile.tiny?200:profile.medium=="air"?65:profile.medium=="water"?45:85;
        animal.Heading=Mathf.MoveTowardsAngle(animal.Heading,animal.TargetHeading,turn*dt);
        float wanted=animal.TargetSpeed;if(animal.Bleeding!=null)wanted*=(float)BleedingRules.Mobility(animal.Bleeding);
        if(animal.Behaviour.HasNaturalHistory)wanted*=(float)WildlifeNaturalHistory.ThermalMobility(animal.Behaviour.NaturalHistory,CurrentWeather.TemperatureC,profile.medium=="water");
        if(!profile.tiny&&animal.EffortProfile!=null&&dt>0)
        {
            double airBurst=Math.Max(0,Math.Min(1,(wanted-profile.walkMps)/Math.Max(.1,profile.runMps-profile.walkMps)));
            double demand=animal.Perched?0:profile.medium=="air"?animal.Clip.role=="glide"?.08:.48+.47*airBurst:Math.Pow(Math.Min(1,wanted/Math.Max(.1,profile.runMps)),1.3);
            // Water temperature is not yet sampled; hot air above a deep pool
            // must not impose terrestrial heat strain on its submerged animals.
            ExertionRules.Advance(animal.Exertion,animal.EffortProfile,dt,demand,profile.medium=="water"?20:CurrentWeather.TemperatureC);
            wanted=Math.Min(wanted,(float)(profile.runMps*animal.Exertion.PowerScale));
        }
        animal.Speed=Mathf.MoveTowards(animal.Speed,wanted,Math.Max(.15f,(float)profile.runMps)*dt*1.5f);
        double angle=animal.Heading*Math.PI/180,dx=Math.Sin(angle)*animal.Speed*dt,dz=Math.Cos(angle)*animal.Speed*dt;
        double x=animal.X+dx,z=animal.Z+dz;
        ConstrainManagedLivestockStep(animal,ref x,ref z);
        if(animal.FishingTethered)
        {TerrainHandoff.Coordinates(frame,animal.FishingAnchor,out double ax,out double az);double tetherDistance=Math.Sqrt(Math.Pow(x-ax,2)+Math.Pow(z-az,2));if(tetherDistance>animal.FishingReach){x=ax+(x-ax)*animal.FishingReach/tetherDistance;z=az+(z-az)*animal.FishingReach/tetherDistance;animal.TargetHeading+=100;}}
        // Refresh the occupied ground before testing a proposed step. Otherwise
        // a terrain LOD change could be mistaken for an impassable step forever,
        // leaving a stationary animal suspended at the old surface height.
        double currentFloor=VisibleGround(animal.X,animal.Z,animal.GroundY);
        double floor=VisibleGround(x,z,currentFloor),vertical=currentFloor;
        V point=frame.Position(x,z);double water=double.IsNaN(animal.Spawn.WaterM)?double.NaN:frame.SurfaceY(point,animal.Spawn.WaterM);
        if(profile.medium=="air")
        {
            if(Time.unscaledTimeAsDouble>=animal.AirWaterAt)
            {var sample=walkingPatch.Sample(point);animal.AirWaterM=sample.Underwater?sample.WaterSurfaceM:double.NaN;animal.AirWaterAt=Time.unscaledTimeAsDouble+1.25+animal.Spawn.Hash%7*.03;}
            water=double.IsNaN(animal.AirWaterM)?double.NaN:frame.SurfaceY(point,animal.AirWaterM);
        }
        bool blocked=profile.medium=="ground"&&(Math.Abs(floor-currentFloor)>Math.Max(.12,Math.Sqrt(dx*dx+dz*dz)*1.2)||!double.IsNaN(water)&&floor<water-.04)
            ||profile.medium=="water"&&(double.IsNaN(water)||floor>water-Math.Max(.2,profile.lengthM*animal.Model.Asset.Height*.6));
        if(blocked){if(animal.Awareness.Mode==WildlifeAwareness.Fleeing)animal.CorneredUntil=animal.Life+2;animal.TargetHeading+=140;animal.TargetSpeed=0;animal.NextDecision=Math.Min(animal.NextDecision,animal.Life+.7);x=animal.X;z=animal.Z;point=animal.Planet;floor=currentFloor;}
        RecordAnimalTracks(animal,animal.Planet,point);
        animal.X=x;animal.Z=z;animal.Planet=point;animal.GroundY=profile.medium=="air"&&!double.IsNaN(water)?Math.Max(floor,water):floor;
        if(profile.medium=="air")
        {animal.AirHeight=Mathf.MoveTowards((float)animal.AirHeight,(float)animal.AirTargetHeight,dt*Math.Max(1,(float)profile.walkMps));double bob=Math.Min(profile.tiny?.15:.65,Math.Max(0,animal.AirHeight)*(profile.tiny?.3:.12));vertical=animal.GroundY+animal.AirHeight+(animal.PerchSelected?0:Math.Sin(animal.Life*(profile.tiny?1.8:.45)+animal.Spawn.Hash%31)*bob);}
        else if(profile.medium=="water")vertical=Math.Max(floor+.1,water+animal.Spawn.HeightM-profile.lengthM*animal.Model.Asset.Height*.5);
        else
        {
            if(Time.unscaledTimeAsDouble>=animal.NextGround||(point-animal.SnowOffsetPosition).Length*frame.RadiusM>2)
            {
                animal.NextGround=Time.unscaledTimeAsDouble+.5+(animal.Spawn.Hash%13)*.015;
                animal.SnowOffset=SnowSupportOffset(x,z,floor);animal.SnowOffsetPosition=point;
            }
            vertical=floor+animal.SnowOffset;
        }
        var position=new Vector3((float)(x-originX),(float)vertical,(float)(z-originZ));
        float pitch=profile.medium=="air"&&!animal.Perched&&animal.Speed>.2?Mathf.Clamp(-Mathf.Atan2(position.y-animal.Root.transform.localPosition.y,Mathf.Max(.01f,animal.Speed*dt))*Mathf.Rad2Deg,-40,40):0;
        animal.AirPitch=Mathf.MoveTowards(animal.AirPitch,pitch,dt*65);
        animal.Root.transform.localPosition=position;animal.Root.transform.localRotation=Quaternion.Euler(animal.AirPitch,animal.Heading,0);
        if(dt>0&&animal.Dog==null)CheckMovingAnimalContact(animal);
        bool stationary=animal.Clip.role!="walk"&&animal.Clip.role!="trot"&&animal.Clip.role!="run"&&animal.Clip.role!="fly"&&animal.Clip.role!="glide"&&animal.Clip.role!="swim";
        double rate=stationary?1:Math.Max(.025,Math.Min(3.2,animal.Speed/animal.NominalSpeed));
        animal.Time+=dt*rate;animal.OldTime+=dt*rate;animal.BlendAge+=dt;
        float distance=(position-view.transform.localPosition).magnitude;
        WorldGenPerformance.TraceEnd(22,animalTrace);animalTrace=WorldGenPerformance.TraceBegin();
        if(dt<=0||Time.unscaledTimeAsDouble>=animal.NextPoseAt)
        {
        animal.NextPoseAt=Time.unscaledTimeAsDouble+(distance<150?0:distance<350?.05:.1);
        var asset=animal.Model.Asset;float blend=Mathf.SmoothStep(0,1,(float)(animal.BlendAge/.55));
        float morph=AnimalMorph(asset,animal.Clip,animal.Time);
        if(animal.OldClip!=null&&blend<1)morph=Mathf.Lerp(AnimalMorph(asset,animal.OldClip,animal.OldTime),morph,blend);
        animal.Props.SetFloat("_Morph",morph);
        var currentFrame=AnimalPoseFrame(asset,animal.Clip,animal.Time);
        bool transitioning=animal.OldClip!=null&&blend<1;
        var previousFrame=transitioning?AnimalPoseFrame(asset,animal.OldClip,animal.OldTime):default;
        for(int bone=0;bone<asset.BoneCount;bone++)
        {
            var pose=AnimalFramePose(asset,currentFrame,bone);
            if(transitioning)pose=AnimalMatrixLerp(AnimalFramePose(asset,previousFrame,bone),pose,blend);
            animalBoneData[animal.Slot*AnimalBones+bone]=pose;
        }
        }
        animal.Props.SetFloat("_Fade",animal.Fade*Mathf.Clamp01(((float)profile.VisibleRadiusM-distance)/Math.Max(4,(float)profile.VisibleRadiusM*.12f)));
        UpdateFireflyGlow(animal,distance);
        animal.Props.SetFloat("_Glow",0); // Original firefly emission mask is black; use the luminous abdomen sprite.
        animal.Renderer.SetPropertyBlock(animal.Props);animal.Renderer.shadowCastingMode=profile.lengthM>=.35&&distance<180?ShadowCastingMode.On:ShadowCastingMode.Off;
        WorldGenPerformance.TraceEnd(23,animalTrace);
    }
    readonly struct FaunaPoseFrame
    {
        public readonly int First,Next;public readonly float Blend;
        public FaunaPoseFrame(int first,int next,float blend){First=first;Next=next;Blend=blend;}
    }
    static FaunaPoseFrame AnimalPoseFrame(WorldGenFaunaAsset asset,FaunaRuntimeClip clip,double time)
    {
        double frame=(time/clip.duration%1)*clip.frames;int first=(int)frame%clip.frames,next=(first+1)%clip.frames;
        return new FaunaPoseFrame((clip.start+first)*asset.BoneCount,(clip.start+next)*asset.BoneCount,(float)(frame-Math.Floor(frame)));
    }
    static Matrix4x4 AnimalFramePose(WorldGenFaunaAsset asset,FaunaPoseFrame frame,int bone)
        =>AnimalMatrixLerp(asset.Poses[frame.First+bone],asset.Poses[frame.Next+bone],frame.Blend);
    static Matrix4x4 AnimalPose(WorldGenFaunaAsset asset,FaunaRuntimeClip clip,double time,int bone)
        =>AnimalFramePose(asset,AnimalPoseFrame(asset,clip,time),bone);
    static float AnimalMorph(WorldGenFaunaAsset asset,FaunaRuntimeClip clip,double time)
    {
        if(asset.Morphs==null||asset.Morphs.Length==0)return 0;
        double frame=(time/clip.duration%1)*clip.frames;int first=(int)frame%clip.frames,next=(first+1)%clip.frames;
        return Mathf.Lerp(asset.Morphs[clip.start+first],asset.Morphs[clip.start+next],(float)(frame-Math.Floor(frame)));
    }
    static Matrix4x4 AnimalMatrixLerp(in Matrix4x4 a,in Matrix4x4 b,float t)
    {
        // Literal same interpolation, without 48 matrix-indexer switch dispatches
        // per bone. Frame selection is shared across the whole animal palette.
        return new Matrix4x4{
            m00=a.m00+(b.m00-a.m00)*t,m01=a.m01+(b.m01-a.m01)*t,m02=a.m02+(b.m02-a.m02)*t,m03=a.m03+(b.m03-a.m03)*t,
            m10=a.m10+(b.m10-a.m10)*t,m11=a.m11+(b.m11-a.m11)*t,m12=a.m12+(b.m12-a.m12)*t,m13=a.m13+(b.m13-a.m13)*t,
            m20=a.m20+(b.m20-a.m20)*t,m21=a.m21+(b.m21-a.m21)*t,m22=a.m22+(b.m22-a.m22)*t,m23=a.m23+(b.m23-a.m23)*t,
            m30=a.m30+(b.m30-a.m30)*t,m31=a.m31+(b.m31-a.m31)*t,m32=a.m32+(b.m32-a.m32)*t,m33=a.m33+(b.m33-a.m33)*t};
    }
    void RemoveAnimal(ulong id)
    {
        var animal=animals[id];bool managed=RetireManagedLivestock(animal);animal.Retired=true;if(!managed&&(animal.Dead||animal.Health<animal.MaximumHealth||animal.Awareness.Suspicion>.15||animal.HuntMemoryUntil>animal.Life||animal.Exertion.Burst<.95||animal.Exertion.Fatigue>.01||wildlifeRecords?.ContainsKey(id)==true))RememberAnimal(animal,true);CaptureDog(animal);if(animal.Ragdoll!=null)Destroy(animal.Ragdoll);ClearAnimalBlood(animal);Destroy(animal.Root);animal.Model.Users--;animal.Model.LastUse=Time.realtimeSinceStartupAsDouble;animalSlots.Push(animal.Slot);animals.Remove(id);
    }
    void DisposeAnimalFauna()
    {
        DisposeBloodSigns();
        DisposeHuntingEvidence();
        animalDisposed=true;
        DisposeWildlifeRadar();
        DisposeFireflyGlows();
        if(animalBundleRequest!=null)
        {var request=animalBundleRequest;if(request.isDone)UnloadLiveAnimalBundle(request.assetBundle);else request.completed+=_=>UnloadLiveAnimalBundle(request.assetBundle);animalBundleRequest=null;}
        if(animalLoading!=null)StopCoroutine(animalLoading);animalLoading=null;animalCoatUpload?.Dispose();animalCoatUpload=null;UnloadLiveAnimalBundle(animalPendingBundle);animalPendingBundle=null;
        if(animalCoatRead!=null)
        {animalCoatRead.ContinueWith(t=>{if(t.IsCompletedSuccessfully)t.Result.CancelUnstarted();else _=t.Exception;},TaskScheduler.Default);animalCoatRead=null;}
        foreach(var id in animals.Keys.ToArray())RemoveAnimal(id);
        foreach(var model in animalModels.Values){Destroy(model.Material);if(model.OwnCoats)Destroy(model.Asset.Coats);if(model.Bundle!=null)model.Bundle.Unload(true);}animalModels.Clear();
        if(ReferenceEquals(animalSceneOwner,this)){Shader.SetGlobalBuffer("_FaunaBones",(GraphicsBuffer)null);animalSceneOwner=null;}
        animalBoneBuffer?.Dispose();animalBoneBuffer=null;
        birdPerchGeometry.Clear();wildlifeNeighbours.Clear();wildlifeGroups.Clear();wildlifeBehaviours.Clear();wildlifeGroupIndex.Clear();activeWildlifeGroups.Clear();wildlifeGroupWork.Clear();
    }
    static void UnloadLiveAnimalBundle(AssetBundle bundle)
    {
        // On application shutdown Unity may have destroyed the native bundle
        // already. ?. tests only the managed wrapper and still calls Unload.
        if(bundle!=null)bundle.Unload(true);
    }
}
