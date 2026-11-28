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
    sealed class CaveResident
    {
        public LocalCaveSystem Source;
        public GameObject Root;
        public readonly List<Mesh> Meshes=new List<Mesh>();
        public int Installed;
        public bool Published;
        public double SupportRadiusM;
    }
    const int CaveResidentLimit=8;
    readonly Dictionary<ulong,CaveResident> caveResidents=new Dictionary<ulong,CaveResident>();
    readonly Dictionary<ulong,LocalCaveSystem> caveDescriptors=new Dictionary<ulong,LocalCaveSystem>();
    readonly Vector4[] caveCutStart=new Vector4[CaveResidentLimit],caveCutEnd=new Vector4[CaveResidentLimit],caveCutRight=new Vector4[CaveResidentLimit];
    LocalCaveSystems caveModel;
    Task<LocalCaveSystem[]> caveSurvey;
    CancellationTokenSource caveCancellation;
    V caveSurveyCentre,cavePlanningPosition,caveRestoreEntrance;
    bool caveSurveyed,caveRestorePending,cavePlanned;
    ulong caveRestoreId,activeCaveId;
    double caveRestoreEye,caveOriginX=double.NaN,caveOriginZ;
    LocalTerrainFrame caveFrame;
    Material caveMaterial;
    int caveCutCount=-1;
    public ulong ActiveCaveId=>activeCaveId;
    public string CaveDebug=>"Caves "+caveResidents.Values.Count(c=>c.Published)+" resident / "+caveDescriptors.Count+" nearby"+(activeCaveId!=0?" · underground":"");

    Material CaveMaterial()
    {
        if(caveMaterial!=null)return caveMaterial;
        caveMaterial=new Material(Resources.Load<Shader>("WorldGenCave")){name="Local cave rock"};
        caveMaterial.SetTexture("_CliffAlbedo",landMaterial.GetTexture("_CliffAlbedo"));
        caveMaterial.SetTexture("_CliffNormals",landMaterial.GetTexture("_CliffNormals"));
        caveMaterial.SetFloat("_RockLayer",1);caveMaterial.SetFloat("_TextureMetres",8);
        return caveMaterial;
    }
    void UpdateCaves()
    {
        if(terrain==null||frame==null||walkingPatch==null||sourceWorld==null||closed)return;
        bool replan=!cavePlanned||(Position-cavePlanningPosition).Length*frame.RadiusM>150;
        caveModel??=new LocalCaveSystems(sourceWorld,terrain);
        if(caveFrame!=frame)
        {
            if(caveFrame!=null&&activeCaveId!=0&&caveDescriptors.TryGetValue(activeCaveId,out var previous))
            {caveRestoreId=activeCaveId;caveRestoreEntrance=previous.Entrance;caveRestoreEye=(motion.Y+frame.RadiusM+frame.AltitudeM)/V.Dot(Position,frame.Origin)-frame.RadiusM;caveRestorePending=true;}
            foreach(var c in caveResidents.Values)DestroyCave(c);
            caveResidents.Clear();caveFrame=frame;caveCutCount=-1;replan=true;
        }
        if(caveSurvey!=null&&caveSurvey.IsCompleted)
        {
            if(caveSurvey.IsCompletedSuccessfully)
                foreach(var c in caveSurvey.Result)caveDescriptors[c.Id]=c;
            else if(caveSurvey.IsFaulted)Debug.LogWarning("Local cave survey: "+caveSurvey.Exception.GetBaseException().Message);
            caveSurvey=null;caveCancellation?.Dispose();caveCancellation=null;
            if(caveRestorePending&&!caveDescriptors.ContainsKey(caveRestoreId)){error="The saved underground space is not present in this world.";debugOpen=true;}
            replan=true;
        }
        if(caveSurvey==null&&(!caveSurveyed||(Position-caveSurveyCentre).Length*frame.RadiusM>600))
        {
            caveSurveyed=true;caveSurveyCentre=Position;caveCancellation=CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);
            var point=caveRestorePending?caveRestoreEntrance:caveSurveyCentre;var token=caveCancellation.Token;var model=caveModel;
            caveSurvey=Task.Run(()=>model.Survey(point,1800,token),token);
        }
        if(replan)
        {
        cavePlanned=true;cavePlanningPosition=Position;
        foreach(var id in caveDescriptors.Where(p=>(p.Value.Entrance-Position).Length*frame.RadiusM>2700&&p.Key!=activeCaveId&&p.Key!=caveRestoreId).Select(p=>p.Key).ToArray())caveDescriptors.Remove(id);
        foreach(var id in caveResidents.Where(p=>(p.Value.Source.Entrance-Position).Length*frame.RadiusM>1200&&p.Key!=activeCaveId&&p.Key!=caveRestoreId).Select(p=>p.Key).ToArray())
        {DestroyCave(caveResidents[id]);caveResidents.Remove(id);caveCutCount=-1;}
        foreach(var descriptor in caveDescriptors.Values.OrderBy(c=>(c.Entrance-Position).Length))
        {
            if((descriptor.Entrance-Position).Length*frame.RadiusM>900&&descriptor.Id!=caveRestoreId)continue;
            if(caveResidents.Count>=CaveResidentLimit||caveResidents.ContainsKey(descriptor.Id))continue;
            var root=new GameObject("Cave "+descriptor.Id);root.transform.SetParent(transform,false);root.SetActive(false);
            root.transform.localPosition=LocalCaveMeshes.Origin(descriptor,frame,originX,originZ);
            double radius=descriptor.Sections.Max(s=>Math.Max((s.Start-descriptor.Entrance).Length,(s.End-descriptor.Entrance).Length)*frame.RadiusM+s.WidthAt(.5));
            caveResidents.Add(descriptor.Id,new CaveResident{Source=descriptor,Root=root,SupportRadiusM=radius+4});
        }
        }
        // At most one bounded section mesh/collider is installed in a frame.
        // The mouth cut and floor support appear only with the complete shell.
        foreach(var resident in caveResidents.Values)
        {
            if(resident.Published)continue;
            var section=resident.Source.Sections[resident.Installed];
            var mesh=LocalCaveMeshes.BuildSection(resident.Source,section.Id,frame);resident.Meshes.Add(mesh);
            var node=new GameObject("Rock passage "+section.Id,typeof(MeshFilter),typeof(MeshRenderer));node.layer=30;node.transform.SetParent(resident.Root.transform,false);
            node.GetComponent<MeshFilter>().sharedMesh=mesh;node.GetComponent<MeshRenderer>().sharedMaterial=CaveMaterial();
            var solid=new GameObject("Passage collision",typeof(MeshCollider));solid.layer=ScatterSolidLayer;solid.transform.SetParent(node.transform,false);solid.GetComponent<MeshCollider>().sharedMesh=mesh;
            if(++resident.Installed==resident.Source.Sections.Length){resident.Published=true;resident.Root.SetActive(true);caveCutCount=-1;caveObjectLightAt=0;caveObjectsWereInside=true;}
            break;
        }
        if(caveOriginX!=originX||caveOriginZ!=originZ)
        {
            caveOriginX=originX;caveOriginZ=originZ;
            foreach(var c in caveResidents.Values)c.Root.transform.localPosition=LocalCaveMeshes.Origin(c.Source,frame,originX,originZ);
            caveCutCount=-1;
        }
        BindCaveCuts();
        if(caveRestorePending&&caveResidents.TryGetValue(caveRestoreId,out var saved)&&saved.Published)
        {
            motion.Y=frame.SurfaceY(Position,caveRestoreEye);activeCaveId=caveRestoreId;caveRestoreId=0;caveRestorePending=false;UpdateCamera();
        }
        if(!caveRestorePending)
            activeCaveId=TryCaveFloor(motion.X,motion.Z,motion.Y-TerrainMotion.EyeHeightM,out _,out _,out var current)?current.Id:0;
        UpdateCaveObjectLighting();
    }
    bool TryCaveFloor(double x,double z,double feet,out double floor,out double ceiling,out LocalCaveSystem cave)
    {
        floor=ceiling=0;cave=null;if(frame==null||caveResidents.Count==0)return false;
        V point=frame.Position(x,z);double best=double.PositiveInfinity;
        foreach(var resident in caveResidents.Values)
        {
            if(!resident.Published||(resident.Source.Entrance-point).Length*frame.RadiusM>resident.SupportRadiusM)continue;
            foreach(var section in resident.Source.Sections)
            {
                if(!section.TryFloor(point,frame.RadiusM,out double f,out double roof))continue;
                double y=frame.SurfaceY(point,f),top=frame.SurfaceY(point,roof);
                if(feet<y-1.1||feet>top-.18||Math.Abs(feet-y)>=best)continue;
                best=Math.Abs(feet-y);floor=y;ceiling=top;cave=resident.Source;
            }
        }
        return cave!=null;
    }
    double PlayerSpaceGround(double x,double z)
        =>TryCaveFloor(x,z,motion.Y-TerrainMotion.EyeHeightM,out var floor,out _,out _)?floor:SurfaceGround(x,z);
    void RestoreCavePlayer(PlaySession session)
    {
        if(session?.CaveSystemId==0||session==null)return;
        caveRestoreId=session.CaveSystemId;caveRestoreEye=session.CaveEyeElevationM;caveRestoreEntrance=session.CaveEntrancePosition;caveRestorePending=true;
        motion.Y=frame.SurfaceY(Position,caveRestoreEye);
    }
    void StoreCavePlayer(PlaySession session)
    {
        if(!caveRestorePending&&TryCaveFloor(motion.X,motion.Z,motion.Y-TerrainMotion.EyeHeightM,out _,out _,out var here))activeCaveId=here.Id;
        session.CaveSystemId=caveRestorePending?caveRestoreId:activeCaveId;
        session.CaveEntrancePosition=caveRestorePending?caveRestoreEntrance:caveDescriptors.TryGetValue(activeCaveId,out var cave)?cave.Entrance:default;
        session.CaveEyeElevationM=caveRestorePending?caveRestoreEye:activeCaveId==0?0:(motion.Y+frame.RadiusM+frame.AltitudeM)/V.Dot(Position,frame.Origin)-frame.RadiusM;
    }
    void BindCaveCuts()
    {
        int count=0;foreach(var resident in caveResidents.Values)if(resident.Published)count++;
        if(caveCutCount==count)return;caveCutCount=count;int index=0;var worldBounds=new Bounds();
        foreach(var resident in caveResidents.Values)
        {
            if(!resident.Published||index==CaveResidentLimit)continue;
            var s=resident.Source.Sections[0];TerrainHandoff.Coordinates(frame,s.Start,out double ax,out double az);TerrainHandoff.Coordinates(frame,s.End,out double bx,out double bz);
            caveCutStart[index]=new Vector4((float)(ax-originX),(float)frame.SurfaceY(s.Start,s.StartFloorM),(float)(az-originZ),(float)s.WidthM);
            caveCutEnd[index]=new Vector4((float)(bx-originX),(float)frame.SurfaceY(s.End,s.EndFloorM),(float)(bz-originZ),(float)s.HeightM);
            caveCutRight[index]=new Vector4((float)V.Dot(s.StartRight,frame.East),(float)V.Dot(s.StartRight,frame.North),(float)s.AsymmetryM,(float)s.ProfilePhase);index++;
            var start=transform.TransformPoint(new Vector3((float)(ax-originX),(float)frame.SurfaceY(s.Start,s.StartFloorM),(float)(az-originZ)));
            var end=transform.TransformPoint(new Vector3((float)(bx-originX),(float)frame.SurfaceY(s.End,s.EndFloorM),(float)(bz-originZ)));
            var bounds=new Bounds(start,Vector3.zero);bounds.Encapsulate(end);bounds.Expand((float)Math.Max(s.HeightM*2,s.WidthM*2)+4);
            if(index==1)worldBounds=bounds;else worldBounds.Encapsulate(bounds);
        }
        Shader.SetGlobalInt("_WorldGenCaveCutCount",index);Shader.SetGlobalVectorArray("_WorldGenCaveCutStart",caveCutStart);Shader.SetGlobalVectorArray("_WorldGenCaveCutEnd",caveCutEnd);Shader.SetGlobalVectorArray("_WorldGenCaveCutRight",caveCutRight);Shader.SetGlobalMatrix("_WorldGenCaveWorldToLocal",transform.worldToLocalMatrix);
        Shader.SetGlobalVector("_WorldGenCaveCutWorldMin",worldBounds.min);Shader.SetGlobalVector("_WorldGenCaveCutWorldMax",worldBounds.max);
    }
    void DestroyCave(CaveResident cave)
    {if(cave.Root!=null){cave.Root.SetActive(false);Destroy(cave.Root);}foreach(var mesh in cave.Meshes)if(mesh!=null)Destroy(mesh);cave.Meshes.Clear();}
    void ResetCavesForTeleport()
    {
        foreach(var cave in caveResidents.Values)DestroyCave(cave);caveResidents.Clear();caveDescriptors.Clear();
        caveCancellation?.Cancel();caveSurvey=null;caveCancellation?.Dispose();caveCancellation=null;
        caveSurveyed=cavePlanned=false;activeCaveId=caveRestoreId=0;caveRestorePending=false;caveFrame=null;caveCutCount=-1;Shader.SetGlobalInt("_WorldGenCaveCutCount",0);
    }
    void DisposeCaves()
    {ResetCavesForTeleport();if(caveMaterial!=null)Destroy(caveMaterial);caveMaterial=null;}
}
