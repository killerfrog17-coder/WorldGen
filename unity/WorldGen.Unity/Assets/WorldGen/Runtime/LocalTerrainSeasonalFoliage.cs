using System;
using UnityEngine;
using UnityEngine.Rendering;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    const int SeasonalLeafLimit=96,SeasonalEmitterLimit=8;
    ParticleSystem seasonalLeaves;Material seasonalLeafMaterial;
    readonly Vector3[] seasonalLeafRoots=new Vector3[SeasonalEmitterLimit];
    readonly Vector2[] seasonalLeafSizes=new Vector2[SeasonalEmitterLimit];
    readonly float[] seasonalLeafWeights=new float[SeasonalEmitterLimit];
    int seasonalLeafSources,seasonalLeafSequence,seasonalLeafShape;double nextSeasonalLeafSources;
    float seasonalLeafCredit;double seasonalLeafOriginX,seasonalLeafOriginZ;
    public int SeasonalLeafParticleCount=>seasonalLeaves==null?0:seasonalLeaves.particleCount;
    public int SeasonalLeafEmitterCount=>seasonalLeafSources;
    public int SeasonalLeafNearbyCandidates {get;private set;}
    public int SeasonalLeafKnownCandidates {get;private set;}
    public int SeasonalLeafColdCandidates {get;private set;}
    public int SeasonalLeafDeciduousCandidates {get;private set;}
    public int SeasonalLeafForestEmitters {get;private set;}

    // A render prototype can serve several regions. These inherited capability
    // flags must never change when the observer crosses a climate boundary.
    // Local climate supplies the cold/dry phase; true evergreen forms opt out.
    static float TreeSeasonalHabit(int code)
    {
        if((TreeGrowthForm)((code>>28)&7)!=TreeGrowthForm.BroadCrown)return 0;
        var strategy=(TreeCrownStrategy)((code>>22)&3);
        if(strategy==TreeCrownStrategy.Mangrove)return 0;
        return strategy==TreeCrownStrategy.General?1:2;
    }
    static void SetTreeSeasonalTraits(Material material,int code)
    {
        material.SetFloat("_TreeLeafHabit",TreeSeasonalHabit(code));
        material.SetFloat("_TreeSeasonSeed",((code>>8)&16383)/16384f);
    }
    void UpdateSeasonalFoliage()
    {
        if(view==null||terrain==null||walkingPatch==null)return;
        bool enabled=WeatherVideoOptions.Current.Particles>0&&!TerrainDiagnostics.HidePlants&&!TerrainDiagnostics.HideTrees;
        if(seasonalLeaves!=null)
        {
            var main=seasonalLeaves.main;main.simulationSpeed=paused&&!TestAnimateWeather?0:1;
            if(originX!=seasonalLeafOriginX||originZ!=seasonalLeafOriginZ)
            {seasonalLeaves.Clear();nextSeasonalLeafSources=0;seasonalLeafOriginX=originX;seasonalLeafOriginZ=originZ;}
            if(!enabled)seasonalLeaves.Clear();
            var wind=WindToChart(CurrentWindMps);var force=seasonalLeaves.forceOverLifetime;
            force.x=wind.x*.06f;force.z=wind.z*.06f;
        }
        if(Time.realtimeSinceStartupAsDouble>=nextSeasonalLeafSources)
        {
            nextSeasonalLeafSources=Time.realtimeSinceStartupAsDouble+.75;
            UpdateSeasonalCanopyRetention();
            if(enabled)FindSeasonalLeafSources();
        }
        if(!enabled||paused&&!TestAnimateWeather||seasonalLeafSources==0)return;
        if(seasonalLeaves==null)CreateSeasonalLeaves();
        if(seasonalLeaves==null)return;
        float weight=0;for(int i=0;i<seasonalLeafSources;i++)weight+=seasonalLeafWeights[i];
        seasonalLeafCredit=Math.Min(3,seasonalLeafCredit+Time.unscaledDeltaTime*Math.Min(8,weight*1.4f));
        if(seasonalLeafCredit<1||seasonalLeaves.particleCount>=SeasonalLeafLimit)return;
        var drift=WindToChart(CurrentWindMps);
        while(seasonalLeafCredit>=1&&seasonalLeaves.particleCount<SeasonalLeafLimit)
        {
            seasonalLeafCredit--;uint hash=Rng.Mix((uint)++seasonalLeafSequence);
            int source=(int)(hash%(uint)seasonalLeafSources);float a=((hash>>8)&255)/255f,b=((hash>>16)&255)/255f;
            var root=seasonalLeafRoots[source];var size=seasonalLeafSizes[source];
            float crown= size.y*(.58f+.30f*b),fall=.85f+.50f*a;
            var emit=new ParticleSystem.EmitParams{
                position=root+new Vector3((a-.5f)*size.x*.55f,crown,(b-.5f)*size.x*.55f),
                velocity=new Vector3(drift.x*.35f,-fall,drift.z*.35f),
                startLifetime=Mathf.Clamp(crown/fall,1,28),startSize=.06f+.07f*a,
                startColor=Color.Lerp(new Color(.58f,.24f,.04f),new Color(.76f,.53f,.11f),b),rotation=a*360};
            seasonalLeaves.Emit(emit,1);
        }
    }
    void UpdateSeasonalCanopyRetention()
    {
        var sample=walkingPatch.Sample(Position);var flora=terrain.FloraRegion(sample.Cell);
        HabitatCell? habitat=sourceWorld.Ecology!=null&&sample.Cell>=0&&sample.Cell<sourceWorld.Ecology.Habitat.Length?sourceWorld.Ecology.Habitat[sample.Cell]:(HabitatCell?)null;
        double total=0,retained=0;
        foreach(var species in flora.Trees)
        {
            double weight=TreeFlora.Suitability(species,habitat,sample.Ground,sample.Biome)*species.WidthM*species.WidthM;
            double leaves=species.LeafHabit==TreeLeafHabit.ColdDeciduous?SeasonalState.LeafAmount:
                species.LeafHabit==TreeLeafHabit.DroughtDeciduous?1-.88*SeasonalState.Dryness:1;
            total+=weight;retained+=weight*leaves;
        }
        Shader.SetGlobalVector("_WorldGenCanopySeason",new Vector4(total>0?(float)(retained/total):1,1,0,0));
    }
    void FindSeasonalLeafSources()
    {
        seasonalLeafSources=0;SeasonalLeafNearbyCandidates=SeasonalLeafKnownCandidates=SeasonalLeafColdCandidates=SeasonalLeafDeciduousCandidates=SeasonalLeafForestEmitters=0;
        int examined=0;var eye=view.transform.position;
        if(SeasonalState.LeafFall<.002&&SeasonalState.Dryness<.15)return;
        // The canonical renderer owns planting blocks, not thousands of scene
        // objects. Read its already-admitted masks and shared deterministic
        // child decoding; never sample a new planting population for particles.
        var chartEye=eye+new Vector3((float)originX,0,(float)originZ);
        double blockRadius=scatter==null?0:scatter.TreeLatticeStep*LocalScatter.ForestPlantingSide*1.5;
        if(scatter!=null&&TerrainVideoOptions.GeneratedTrees&&TerrainVideoOptions.TreeDensity>0)
        foreach(var field in forestFields.Values)
        {
            if(!field.RenderReady||field.Source.Key.Level!=0||field.Bounds.SqrDistance(chartEye)>36*36)continue;
            int face=field.Source.Key.Face;
            foreach(var source in field.Source.Roots)
            {
                var prototype=source.Tree;
                TerrainHandoff.Coordinates(frame,prototype.Position,out double bx,out double bz);
                double dx=bx-chartEye.x,dz=bz-chartEye.z;if(dx*dx+dz*dz>(32+blockRadius)*(32+blockRadius))continue;
                felledForestBlocks.TryGetValue((face,source.CellX,source.CellY),out var cuts);
                for(int child=0;child<LocalScatter.ForestStandTreeCount;child++)
                {
                    if(!source.AllowedMask.Contains(child)||cuts.Contains(child))continue;
                    if(++examined>2048)goto ScatterFallback;
                    int gx=source.CellX+child%LocalScatter.ForestPlantingSide,gy=source.CellY+child/LocalScatter.ForestPlantingSide;
                    if(gx>=scatter.TreeLatticeCount||gy>=scatter.TreeLatticeCount)continue;
                    uint hash=LocalScatter.PlantingHash(face,gx,gy,terrain.SourceSeed);
                    LocalScatter.PlantingOffset(hash,out float ox,out float oy);
                    float u=(child%LocalScatter.ForestPlantingSide+ox)/LocalScatter.ForestPlantingSide,v=(child/LocalScatter.ForestPlantingSide+oy)/LocalScatter.ForestPlantingSide;
                    float probability=(source.P00+(source.P10-source.P00)*u)*(1-v)+(source.P01+(source.P11-source.P01)*u)*v;
                    if(LocalScatter.PlantingUnit(hash^0x27d4eb2du)>=probability*TerrainVideoOptions.TreeDensity)continue;
                    var at=scatter.ForestPosition(face,gx+ox,gy+oy);
                    TerrainHandoff.Coordinates(frame,at,out double x,out double z);
                    var root=new Vector3((float)(x-originX),0,(float)(z-originZ));
                    if((new Vector2(root.x-eye.x,root.z-eye.z)).sqrMagnitude>32*32)continue;
                    double ground=VisibleGround(x,z,double.NaN);if(double.IsNaN(ground))continue;root.y=(float)ground;
                    LocalScatter.PlantingDimensions(hash,prototype.Variant,out float height,out float width,out _,out _);
                    var plant=prototype;plant.Position=at;plant.HeightM*=height;plant.WidthM*=width;
                    AddSeasonalLeafSource(plant,root,true);
                    if(seasonalLeafSources==SeasonalEmitterLimit)return;
                }
            }
        }
        ScatterFallback:
        examined=0;
        foreach(var chunk in scatterChunks.Values)
        {
            if(chunk.Roots==null||chunk.Groups==null||chunk.AllBounds.SqrDistance(eye)>36*36)continue;
            foreach(var group in chunk.Groups)
            {
                if(!group.Trees||group.RootBounds.SqrDistance(eye)>32*32)continue;
                foreach(int index in group.Indices)
                {
                    if(++examined>2048)return;
                    var plant=chunk.Source.Instances[index];if(plant.Kind!=ScatterKind.GeneratedTree)continue;
                    var root=chunk.Roots[index];if((root-eye).sqrMagnitude>32*32)continue;
                    AddSeasonalLeafSource(plant,root,false);
                    if(seasonalLeafSources==SeasonalEmitterLimit)return;
                }
            }
        }
    }
    void AddSeasonalLeafSource(ScatterInstance plant,Vector3 root,bool forest)
    {
        if((root-view.transform.position).sqrMagnitude>32*32)return;
        for(int i=0;i<seasonalLeafSources;i++)if((seasonalLeafRoots[i]-root).sqrMagnitude<.04f)return;
        SeasonalLeafNearbyCandidates++;
        TreeLeafHabit habit=TreeLeafHabit.Evergreen;int code=TreeFlora.RenderCode(plant.Variant);
        var flora=terrain.FloraRegion(walkingPatch.CommunityCell(plant.Position));
        foreach(var species in flora.Trees)if(TreeFlora.RenderCode(species.MorphologyCode)==code){habit=species.LeafHabit;SeasonalLeafKnownCandidates++;break;}
        if(habit==TreeLeafHabit.ColdDeciduous)SeasonalLeafColdCandidates++;
        if(habit!=TreeLeafHabit.Evergreen)SeasonalLeafDeciduousCandidates++;
        float fall=habit==TreeLeafHabit.ColdDeciduous?(float)SeasonalState.LeafFall:habit==TreeLeafHabit.DroughtDeciduous?(float)SeasonalState.Dryness*.35f:0;
        if(fall<.01f)return;
        int at=seasonalLeafSources++;seasonalLeafRoots[at]=root;
        seasonalLeafSizes[at]=new Vector2((float)plant.WidthM,(float)plant.HeightM);seasonalLeafWeights[at]=fall;
        if(forest)SeasonalLeafForestEmitters++;
        if(at==0){seasonalLeafShape=(int)new TreeMorphology(plant.Variant).LeafShape;if(seasonalLeafMaterial!=null)seasonalLeafMaterial.SetFloat("_TreeLeafShape",seasonalLeafShape);}
    }
    void CreateSeasonalLeaves()
    {
        if(rebuiltLeaves==null&&treeLeaves==null)return;
        var shader=Resources.Load<Shader>("WorldGenFallingLeaf");if(shader==null||!shader.isSupported)return;
        seasonalLeafMaterial=new Material(shader){name="Bounded local autumn leaves"};
        seasonalLeafMaterial.SetFloat("_TreeLeafShape",seasonalLeafShape);
        seasonalLeafMaterial.SetTexture("_TreeLeaves",rebuiltLeaves!=null?rebuiltLeaves:treeLeaves);seasonalLeafMaterial.SetFloat("_VegetationSceneEnabled",1);
        var root=new GameObject("Local autumn leaves",typeof(ParticleSystem));root.layer=30;root.transform.SetParent(transform,false);
        seasonalLeaves=root.GetComponent<ParticleSystem>();seasonalLeaves.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        seasonalLeaves.useAutoRandomSeed=false;seasonalLeaves.randomSeed=721u;
        var main=seasonalLeaves.main;main.playOnAwake=false;main.loop=true;main.maxParticles=SeasonalLeafLimit;
        main.startSpeed=0;main.simulationSpace=ParticleSystemSimulationSpace.World;
        var shape=seasonalLeaves.shape;shape.enabled=false;var emission=seasonalLeaves.emission;emission.enabled=false;
        var force=seasonalLeaves.forceOverLifetime;force.enabled=true;force.space=ParticleSystemSimulationSpace.World;
        var rotation=seasonalLeaves.rotationOverLifetime;rotation.enabled=true;rotation.z=new ParticleSystem.MinMaxCurve(-2.5f,2.5f);
        var renderer=root.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=seasonalLeafMaterial;
        renderer.renderMode=ParticleSystemRenderMode.Billboard;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        seasonalLeafOriginX=originX;seasonalLeafOriginZ=originZ;seasonalLeaves.Play();
    }
    void DisposeSeasonalFoliage()
    {
        if(seasonalLeaves!=null)Destroy(seasonalLeaves.gameObject);if(seasonalLeafMaterial!=null)Destroy(seasonalLeafMaterial);
        seasonalLeaves=null;seasonalLeafMaterial=null;seasonalLeafSources=0;
        Shader.SetGlobalVector("_WorldGenCanopySeason",Vector4.zero);
    }
}
