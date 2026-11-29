using System;
using System.Collections.Generic;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    bool huntingVision,huntingTracksDirty=true;
    double huntingMeshAt,huntingSurfaceAt,huntingExpiryAt;
    WeatherSurfaceEstimate huntingSurface;
    readonly Dictionary<string,TrackFootShape> huntingFeet=new Dictionary<string,TrackFootShape>();
    readonly Dictionary<string,double> huntingFootSizes=new Dictionary<string,double>();
    struct PendingHuntingPassage{public WildlifeGroup Group;public V From,To;public double Start,End,WeatherStart,WeatherEnd;}
    readonly Dictionary<ulong,PendingHuntingPassage> huntingPendingPassages=new Dictionary<ulong,PendingHuntingPassage>();
    readonly List<ulong> huntingPendingKeys=new List<ulong>();
    readonly List<TrackSign> huntingVisibleTracks=new List<TrackSign>(1024);
    readonly List<Vector3> huntingVertices=new List<Vector3>(8192);
    readonly List<Vector2> huntingUvs=new List<Vector2>(8192),huntingDetails=new List<Vector2>(8192);
    readonly List<Color> huntingColours=new List<Color>(8192);
    readonly List<int> huntingTriangles=new List<int>(12288);
    readonly List<Renderer> huntingItemRenderers=new List<Renderer>();
    readonly MaterialPropertyBlock huntingItemProperties=new MaterialPropertyBlock();
    readonly HashSet<ulong> huntingRenderedGroups=new HashSet<ulong>();int huntingGroupFrame=-1;
    GameObject huntingTraceRoot;Mesh huntingTraceMesh;Material huntingTraceMaterial;
    LocalTerrainFrame huntingMeshFrame;V huntingMeshObserver;
    double huntingOriginX,huntingOriginZ;int huntingGroundRevision,huntingBuildCursor=-1;
    string huntingInspection="";double huntingInspectAt;
    const int HuntingVisibleCapacity=1024;
    void RecordPlayerSurfaceTrack(double dx,double dz)
    {
        if(!WeatherVideoOptions.Current.SurfaceWeather||Wildlife==null||activeCaveId!=0||walkingPatch==null||dx*dx+dz*dz<.00001)return;
        // Record the actual alternating foot position, not a body-centre mark
        // later scattered randomly by its hashed saved identity.
        double distance=Math.Sqrt(dx*dx+dz*dz),side=(cadenceContacts&1)==0?.09:-.09;
        double fx=motion.X+dz/distance*side,fz=motion.Z-dx/distance*side;
        var at=frame.Position(fx,fz);var substrate=HuntingSubstrate(at,fx,fz,out double strength);
        if(substrate!=TrackSubstrate.Snow&&substrate!=TrackSubstrate.Mud)return;
        ulong source=unchecked((ulong)(PlayerRules.Identity?.Person.Id??long.MaxValue));if(source==0)source=ulong.MaxValue;
        var direction=(frame.East*dx+frame.North*dz);direction=(direction-at*V.Dot(direction,at)).Unit;
        var sign=new TrackSign{Id=HuntingEvidence.NextTrackId(Wildlife,source),SourceId=source,Species="human",Position=at,Direction=direction,
            SizeM=.26,Strength=strength,FootShape=TrackFootShape.HumanFoot,Substrate=substrate,CreatedDays=PlayerRules.SolarDays,WeatherDays=weatherDays};
        HuntingEvidence.AddTrack(Wildlife,sign);huntingTracksDirty=true;
    }
    struct ClueWeather{public double At,From,WindMpsDays;public WeatherWater Water;}
    readonly Dictionary<ulong,ClueWeather> huntingWeather=new Dictionary<ulong,ClueWeather>();

    void ToggleHuntingVision()
    {huntingVision=!huntingVision;Shader.SetGlobalFloat("_WorldGenHuntingVision",huntingVision?1:0);huntingInspectAt=0;}
    void ApplyHuntingItemClue(GameObject root,Possession item)
    {
        var form=PortableTechnology.Item(item.Kind)?.Form;
        bool clue=item.Place==PossessionPlace.Ground&&(item.AttachedAnimal!=0||item.AttachedHuman!=0||item.Kind==PossessionKind.WoodenSpear||form==PortableForm.Spear||form==PortableForm.Arrow);
        root.GetComponentsInChildren<Renderer>(true,huntingItemRenderers);
        foreach(var renderer in huntingItemRenderers)
        {if(renderer.sharedMaterial==null||!renderer.sharedMaterial.HasProperty("_HuntingClue"))continue;renderer.GetPropertyBlock(huntingItemProperties);huntingItemProperties.SetFloat("_HuntingClue",clue?1:0);renderer.SetPropertyBlock(huntingItemProperties);}
        huntingItemRenderers.Clear();
    }
    TrackFootShape HuntingFoot(string species)
    {if(!huntingFeet.TryGetValue(species,out var foot)){foot=HuntingEvidence.ClassifyFoot(species);huntingFeet.Add(species,foot);}return foot;}
    double HuntingFootSize(string species)
    {
        if(huntingFootSizes.TryGetValue(species,out double size))return size;
        size=.12;foreach(var profile in animalProfiles)if(profile.slug==species){size=Math.Max(.04,Math.Min(HuntingFoot(species)==TrackFootShape.RoundPad?.4:.24,profile.lengthM*.07));break;}
        huntingFootSizes[species]=size;return size;
    }
    TrackSubstrate HuntingSubstrate(V at,double x,double z,out double strength)
    {
        if(Time.unscaledTimeAsDouble>=huntingSurfaceAt){huntingSurface=WeatherSurface;huntingSurfaceAt=Time.unscaledTimeAsDouble+.5;}
        var sample=walkingPatch.Sample(at);
        // The animal motor already rejects abrupt/steep steps. Material comes
        // from the existing patch; do not re-survey four slopes per footfall.
        var ground=LocalGeology.Surface(sample.Ground,at,sourceWorld.Recipe.Seed,sample.ElevationM,1,sample.OceanInfluence,0,frame.RadiusM);
        double snow=SurfaceSnowDepth(sample.ElevationM)>.005&&!sample.Underwater&&
            SnowShelterExposure(x,z,frame.SurfaceY(at,sample.ElevationM))>.5?huntingSurface.SnowWaterMm:0;
        var substrate=HuntingEvidence.SubstrateAt(ground,snow,huntingSurface.SoilWetness);
        strength=HuntingEvidence.InitialStrength(substrate,huntingSurface.SoilWetness,swimming:sample.Underwater);
        return substrate;
    }
    void RecordAnimalTracks(Animal animal,V previous,V next)
    {
        var profile=animal.Spawn.Profile;
        if(animal.Dead||profile.medium!="ground"||profile.tiny||profile.lengthM<.3)return;
        var foot=HuntingFoot(profile.slug);if(foot==TrackFootShape.None)return;
        double moved=(next-previous).Length*frame.RadiusM;if(moved<.001)return;
        double stride=Math.Max(.35,Math.Min(1.2,profile.lengthM*.3))*(animal.Speed>profile.walkMps*1.4?1.6:1);
        if(animal.TrackAnchor.Length<.9)animal.TrackAnchor=previous;
        double gap=(next-animal.TrackAnchor).Length*frame.RadiusM;
        if(moved>8||gap>Math.Max(8,stride*8)){animal.TrackAnchor=next;return;}
        if(gap<stride)return;
        int marks=Math.Min(4,(int)(gap/stride));V start=animal.TrackAnchor;
        for(int i=1;i<=marks;i++)
        {
            V at=(start+(next-start)*(i*stride/gap)).Unit;
            TerrainHandoff.Coordinates(frame,at,out double x,out double z);
            var substrate=HuntingSubstrate(at,x,z,out double strength);if(strength<=.015)continue;
            var sign=new TrackSign{Id=HuntingEvidence.NextTrackId(Wildlife,animal.Spawn.Id),SourceId=animal.Spawn.Id,GroupId=animal.Spawn.GroupId,Species=profile.slug,
                Position=at,Direction=HuntingEvidence.TravelDirection(at,previous,next,frame.RadiusM),SizeM=Math.Max(.04,Math.Min(foot==TrackFootShape.RoundPad?.4:.24,profile.lengthM*.07)),
                FootShape=foot,Substrate=substrate,Strength=strength,CreatedDays=PlayerRules.SolarDays,WeatherDays=weatherDays};
            HuntingEvidence.AddTrack(Wildlife,sign);huntingTracksDirty=true;
        }
        animal.TrackAnchor=(start+(next-start)*(marks*stride/gap)).Unit;
    }
    void RecordGroupPassage(WildlifeGroup group,V from,V next,double previousSolar,double currentSolar)
    {
        if(HuntingFoot(group.Species)==TrackFootShape.None)return;
        // A rendered group is represented by its actual members' accepted steps.
        // Keep coarse passage evidence only while that group has no live actor.
        if(huntingGroupFrame!=Time.frameCount)
        {huntingGroupFrame=Time.frameCount;huntingRenderedGroups.Clear();foreach(var animal in animals.Values)if(!animal.Dead&&!animal.Retired)huntingRenderedGroups.Add(animal.Spawn.GroupId);}
        if(huntingRenderedGroups.Contains(group.Id)){FlushHuntingPassage(group);return;}
        double weatherStart=weatherDays-Math.Max(0,currentSolar-previousSolar)*PlayerRules.Settings.CalendarDaysPerDay;
        if(huntingPendingPassages.TryGetValue(group.Id,out var pending))
        {
            bool connected=(pending.To-from).Length*frame.RadiusM<.02;
            bool straight=V.Dot(HuntingEvidence.TravelDirection(from,pending.From,pending.To,frame.RadiusM),HuntingEvidence.TravelDirection(from,from,next,frame.RadiusM))>.99995;
            if(!connected||!straight){FlushHuntingPassage(group);pending=default;}
        }
        if(pending.Group==null)pending=new PendingHuntingPassage{Group=group,From=from,Start=previousSolar,WeatherStart=weatherStart};
        pending.To=next;pending.End=currentSolar;pending.WeatherEnd=weatherDays;huntingPendingPassages[group.Id]=pending;
        // Preserve meaningful stretches, not only the last sixteen seconds.
        // Every committed chord consists solely of accepted collinear moves.
        if((pending.To-pending.From).Length*frame.RadiusM>=48)FlushHuntingPassage(group);
    }
    void FlushHuntingPassage(WildlifeGroup group)
    {
        if(!huntingPendingPassages.TryGetValue(group.Id,out var pending))return;huntingPendingPassages.Remove(group.Id);
        double start=pending.Start;if(group.Passages.Count>0)start=Math.Max(start,group.Passages[group.Passages.Count-1].EndDays);
        if(HuntingEvidence.RecordPassage(group,pending.From,pending.To,start,pending.End,pending.WeatherStart,pending.WeatherEnd,frame.RadiusM))huntingTracksDirty=true;
    }
    void FlushHuntingPassages()
    {
        huntingPendingKeys.Clear();foreach(var key in huntingPendingPassages.Keys)huntingPendingKeys.Add(key);
        foreach(var key in huntingPendingKeys)if(huntingPendingPassages.TryGetValue(key,out var pending))FlushHuntingPassage(pending.Group);
        huntingPendingKeys.Clear();
    }
    WeatherWater HuntingWeather(ulong key,V at,double createdWeather,out double windMpsDays)
    {
        windMpsDays=0;
        double age=weatherDays-createdWeather;if(age<=0||worldWeather==null)return default;
        if(age>366)return new WeatherWater(1000,1000);
        if(huntingWeather.TryGetValue(key,out var cached)&&cached.From==createdWeather&&Math.Abs(cached.At-weatherDays)<1d/96){windMpsDays=cached.WindMpsDays;return cached.Water;}
        var sample=worldWeather.AtPosition(at);var rain=sample.Between(createdWeather,weatherDays);
        double Wind(double days){var f=sample.At(days,12,includeFog:false);return Math.Sqrt(f.WindEastMps*f.WindEastMps+f.WindNorthMps*f.WindNorthMps);}
        windMpsDays=age*(Wind(createdWeather)+2*Wind((createdWeather+weatherDays)*.5)+Wind(weatherDays))*.25;
        if(huntingWeather.Count>8192)huntingWeather.Clear();
        huntingWeather[key]=new ClueWeather{At=weatherDays,From=createdWeather,Water=rain,WindMpsDays=windMpsDays};return rain;
    }
    double TrackVisibility(TrackSign sign)
    {
        if(PlayerRules.SolarDays-sign.CreatedDays>=HuntingEvidence.MaximumTrackAgeDays)return 0;
        var water=HuntingWeather(sign.Id,sign.Position,sign.WeatherDays,out double wind);
        return HuntingEvidence.Visibility(sign,PlayerRules.SolarDays,water.RainMm,water.SnowWaterMm,wind);
    }
    void CollectHuntingTracks()
    {
        huntingVisibleTracks.Clear();double radius=frame.RadiusM;
        foreach(var sign in Wildlife.Tracks)
            if((sign.Position-Position).Length*radius<65&&PlayerRules.SolarDays-sign.CreatedDays<HuntingEvidence.MaximumTrackAgeDays)
            huntingVisibleTracks.Add(sign);
        foreach(var group in Wildlife.Groups)
        {
            if((group.Position-Position).Length*radius<90&&huntingPendingPassages.TryGetValue(group.Id,out var pending)&&(pending.To-pending.From).Length*radius>=8)FlushHuntingPassage(group);
            if(group.Passages==null||group.Passages.Count==0||HuntingFoot(group.Species)==TrackFootShape.None)continue;
            foreach(var passage in group.Passages)
            {
                if(PlayerRules.SolarDays-passage.EndDays>HuntingEvidence.MaximumTrackAgeDays)continue;
                V delta=passage.End-passage.Start;double length=delta.Length*radius;
                double t=Math.Max(0,Math.Min(1,V.Dot(Position-passage.Start,delta)/V.Dot(delta,delta)));
                if(((passage.Start+delta*t).Unit-Position).Length*radius>67)continue;
                const double spacing=2;
                int first=Math.Max(0,(int)Math.Floor((t*length-65)/spacing)),last=(int)Math.Min(length/spacing,Math.Ceiling((t*length+65)/spacing));
                for(int ordinal=first;ordinal<=last;ordinal++)
                {
                    // Actual substrate queries happen inside the bounded mesh
                    // work below, not in one unbounded collection frame.
                    if(HuntingEvidence.TrySamplePassage(group,passage,ordinal,spacing,radius,TrackSubstrate.Soil,1,HuntingFootSize(group.Species),out var sign,HuntingFoot(group.Species)))huntingVisibleTracks.Add(sign);
                }
            }
        }
        V eye=Position;huntingVisibleTracks.Sort((a,b)=>(a.Position-eye).Length.CompareTo((b.Position-eye).Length));
        if(huntingVisibleTracks.Count>HuntingVisibleCapacity)huntingVisibleTracks.RemoveRange(HuntingVisibleCapacity,huntingVisibleTracks.Count-HuntingVisibleCapacity);
    }
    void AddHuntingPrint(TrackSign sign,float alpha,float lateral,bool rightFoot)
    {
        TerrainHandoff.Coordinates(frame,sign.Position,out double x,out double z);
        var forward=new Vector3((float)V.Dot(sign.Direction,frame.East),0,(float)V.Dot(sign.Direction,frame.North)).normalized;
        var right=Vector3.Cross(Vector3.up,forward);float length=(float)sign.SizeM*.5f*(sign.FootShape==TrackFootShape.HoppingFoot?1.65f:sign.FootShape==TrackFootShape.RoundPad?1.4f:1);
        var center=new Vector3((float)(x-originX),0,(float)(z-originZ))+right*lateral;
        if(rightFoot&&sign.FootShape!=TrackFootShape.HoppingFoot)center+=forward*(float)sign.SizeM*.65f;
        double floor=sign.CaveSystemId==0?VisibleGround(center.x+originX,center.z+originZ,Ground(center.x+originX,center.z+originZ)):SavedCaveFloor(sign.CaveSystemId,sign.CaveFloorElevationM,center.x+originX,center.z+originZ);
        if(sign.CaveSystemId==0)floor+=SnowSupportOffset(center.x+originX,center.z+originZ,floor);
        center.y=(float)floor+.016f;int start=huntingVertices.Count;
        float width=length*(sign.FootShape==TrackFootShape.HumanFoot?.42f:sign.FootShape==TrackFootShape.HoppingFoot?.35f:sign.FootShape==TrackFootShape.RoundPad?1:.66f);
        Color color=sign.Substrate==TrackSubstrate.Snow?new Color(.24f,.31f,.35f,alpha):sign.Substrate==TrackSubstrate.Sand?new Color(.23f,.18f,.10f,alpha):new Color(.12f,.095f,.06f,alpha);
        for(int k=0;k<4;k++)
        {
            var point=center+right*((k%2==0?-1:1)*width)+forward*((k<2?-1:1)*length);
            // Fit all four corners to steep banks rather than floating one edge.
            double y=sign.CaveSystemId==0?VisibleGround(point.x+originX,point.z+originZ,floor):SavedCaveFloor(sign.CaveSystemId,sign.CaveFloorElevationM,point.x+originX,point.z+originZ);
            if(sign.CaveSystemId==0)y+=SnowSupportOffset(point.x+originX,point.z+originZ,y);
            point.y=(float)y+.016f;huntingVertices.Add(point);huntingUvs.Add(new Vector2(rightFoot?1-k%2:k%2,k/2));
            huntingDetails.Add(new Vector2((int)sign.FootShape,CaveSky(sign.CaveSystemId,sign.Position)));huntingColours.Add(color);
        }
        huntingTriangles.Add(start);huntingTriangles.Add(start+2);huntingTriangles.Add(start+1);huntingTriangles.Add(start+1);huntingTriangles.Add(start+2);huntingTriangles.Add(start+3);
    }
    void UpdateHuntingEvidence()
    {
        if(!Ready)return;
        double now=Time.unscaledTimeAsDouble;
        if(now>=huntingInspectAt){huntingInspectAt=now+.15;UpdateHuntingInspection();}
        if(huntingBuildCursor<0)
        {
            bool moved=huntingMeshFrame!=frame||huntingOriginX!=originX||huntingOriginZ!=originZ||(Position-huntingMeshObserver).Length*frame.RadiusM>6;
            if(now<huntingMeshAt||!moved&&!huntingTracksDirty&&huntingGroundRevision==scatterGroundRevision&&now<huntingExpiryAt)return;
            huntingMeshAt=now+.5;huntingExpiryAt=now+10;huntingTracksDirty=false;CollectHuntingTracks();
            huntingVertices.Clear();huntingUvs.Clear();huntingDetails.Clear();huntingColours.Clear();huntingTriangles.Clear();huntingBuildCursor=0;
            if(huntingTraceRoot!=null)
            {if(huntingMeshFrame!=frame)huntingTraceRoot.SetActive(false);else huntingTraceRoot.transform.localPosition=new Vector3((float)(huntingOriginX-originX),0,(float)(huntingOriginZ-originZ));}
            huntingMeshFrame=frame;huntingOriginX=originX;huntingOriginZ=originZ;
        }
        if(huntingMeshFrame!=frame||huntingOriginX!=originX||huntingOriginZ!=originZ){huntingBuildCursor=-1;huntingTracksDirty=true;return;}
        long started=System.Diagnostics.Stopwatch.GetTimestamp();
        while(huntingBuildCursor<huntingVisibleTracks.Count)
        {
            var sign=huntingVisibleTracks[huntingBuildCursor++];
            if(sign.SourceId==0){TerrainHandoff.Coordinates(frame,sign.Position,out double x,out double z);sign.Substrate=HuntingSubstrate(sign.Position,x,z,out double strength);sign.Strength=strength;}
            float alpha=(float)TrackVisibility(sign);
            if(alpha>.015f)
            {
                if(sign.FootShape==TrackFootShape.HumanFoot)AddHuntingPrint(sign,alpha,0,false);
                else{float spread=(float)sign.SizeM*.9f;AddHuntingPrint(sign,alpha,-spread,false);AddHuntingPrint(sign,alpha,spread,true);}
            }
            if((System.Diagnostics.Stopwatch.GetTimestamp()-started)*1000d/System.Diagnostics.Stopwatch.Frequency>.65)break;
        }
        if(huntingBuildCursor==huntingVisibleTracks.Count)
        {
            if(huntingTraceRoot==null&&huntingVertices.Count==0)
            {huntingBuildCursor=-1;huntingMeshObserver=Position;huntingGroundRevision=scatterGroundRevision;return;}
            if(huntingTraceRoot==null)
            {
                huntingTraceRoot=new GameObject("Local animal tracks",typeof(MeshFilter),typeof(MeshRenderer));huntingTraceRoot.layer=30;huntingTraceRoot.transform.SetParent(transform,false);
                huntingTraceMesh=new Mesh{name="Nearby physical tracks"};huntingTraceMesh.MarkDynamic();huntingTraceRoot.GetComponent<MeshFilter>().sharedMesh=huntingTraceMesh;
                huntingTraceMaterial=new Material(Resources.Load<Shader>("WorldGenHuntingTrace"));var renderer=huntingTraceRoot.GetComponent<MeshRenderer>();renderer.sharedMaterial=huntingTraceMaterial;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            huntingTraceMesh.Clear();huntingTraceMesh.SetVertices(huntingVertices);huntingTraceMesh.SetUVs(0,huntingUvs);huntingTraceMesh.SetUVs(1,huntingDetails);huntingTraceMesh.SetColors(huntingColours);huntingTraceMesh.SetTriangles(huntingTriangles,0);huntingTraceMesh.RecalculateBounds();
            huntingTraceRoot.transform.localPosition=Vector3.zero;huntingTraceRoot.SetActive(true);
            huntingBuildCursor=-1;huntingMeshObserver=Position;huntingGroundRevision=scatterGroundRevision;
        }
    }
    void UpdateHuntingInspection()
    {
        huntingInspection="";if(!huntingVision||paused||inventoryOpen||chatOpen||mapOpen||huntingBuildCursor>=0)return;
        Vector3 eye=view.transform.localPosition,direction=view.transform.forward;float best=4;
        foreach(var sign in huntingVisibleTracks)
        {
            if((sign.Position-Position).Length*frame.RadiusM>5)continue;
            TerrainHandoff.Coordinates(frame,sign.Position,out double x,out double z);float floor=(float)(sign.CaveSystemId==0?VisibleGround(x,z,Ground(x,z)):SavedCaveFloor(sign.CaveSystemId,sign.CaveFloorElevationM,x,z));
            var point=new Vector3((float)(x-originX),floor+.02f,(float)(z-originZ));var delta=point-eye;float along=Vector3.Dot(delta,direction);
            if(along<0||along>best||(delta-direction*along).sqrMagnitude>.12f*.12f)continue;
            if(!InventorySight(point)||TrackVisibility(sign)<.015)continue;
            if(TraceCombatObstacle(new Ray(view.transform.position,view.transform.forward),Math.Max(0,along-.08f),checkGround:false)!=null)continue;
            best=along;double age=PlayerRules.SolarDays-sign.CreatedDays;string fresh=age<.04?"Fresh":age<.5?"Recent":"Fading";
            huntingInspection=fresh+" "+sign.Species.Replace('-',' ').Replace('_',' ')+" tracks";
        }
        foreach(var sign in Wildlife.BloodSigns)
        {
            if((sign.Position-Position).Length*frame.RadiusM>5)continue;
            TerrainHandoff.Coordinates(frame,sign.Position,out double x,out double z);double floor=sign.CaveSystemId==0?VisibleGround(x,z,Ground(x,z)):SavedCaveFloor(sign.CaveSystemId,sign.CaveFloorElevationM,x,z);
            var point=new Vector3((float)(x-originX),(float)floor+.02f,(float)(z-originZ));var delta=point-eye;float along=Vector3.Dot(delta,direction);
            if(along<0||along>best||(delta-direction*along).sqrMagnitude>Math.Max(.12,sign.SizeM)*Math.Max(.12,sign.SizeM)||!InventorySight(point))continue;
            if(TraceCombatObstacle(new Ray(view.transform.position,view.transform.forward),Math.Max(0,along-.08f),checkGround:false)!=null)continue;
            best=along;huntingInspection=(PlayerRules.SolarDays-sign.CreatedDays<.04?"Fresh":"Older")+" blood";
        }
    }
    void DrawHuntingVision()
    {
        if(!huntingVision||paused||mapOpen||chatOpen||inventoryOpen)return;
        GUI.color=new Color(.94f,.73f,.32f,.9f);GUI.Label(new Rect(18,Screen.height-83,230,22),"Hunting vision  [H]");
        if(huntingInspection.Length>0)GUI.Label(new Rect(Screen.width*.5f-180,Screen.height*.5f+35,360,25),huntingInspection);GUI.color=Color.white;
    }
    void DisposeHuntingEvidence()
    {
        Shader.SetGlobalFloat("_WorldGenHuntingVision",0);
        if(huntingTraceRoot!=null)Destroy(huntingTraceRoot);if(huntingTraceMesh!=null)Destroy(huntingTraceMesh);if(huntingTraceMaterial!=null)Destroy(huntingTraceMaterial);
        huntingWeather.Clear();huntingVisibleTracks.Clear();huntingFeet.Clear();huntingFootSizes.Clear();huntingPendingPassages.Clear();huntingPendingKeys.Clear();huntingBuildCursor=-1;huntingTraceRoot=null;huntingTraceMesh=null;huntingTraceMaterial=null;
    }
}
