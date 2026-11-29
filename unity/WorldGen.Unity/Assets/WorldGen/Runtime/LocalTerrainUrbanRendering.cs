using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    sealed class UrbanSource
    {public ForagerBandSample People;public HumanCampSite Site;public V Anchor;public double Distance;}
    sealed class UrbanCandidate
    {public UrbanSource Source;public int Slot;public V Offset;public double Distance;}
    sealed class UrbanLot
    {
        public long Band;public int Slot,Model;public V Position;public string Id;
        public double Elevation,FloorDelta,Width,Depth,Heading;public Matrix4x4 Local;public bool Admitted;
    }
    sealed class UrbanPacket
    {
        public PrehistoryState State;public UrbanCandidate[] Candidates;public int Next;
        public readonly List<UrbanLot> Lots=new List<UrbanLot>();public readonly List<(long,int)> Tried=new List<(long,int)>();
        public readonly Dictionary<int,CampBlueprint> Models=new Dictionary<int,CampBlueprint>();
    }
    readonly Dictionary<(long,int),UrbanLot> urbanLots=new Dictionary<(long,int),UrbanLot>();
    readonly Dictionary<int,Mesh> urbanModels=new Dictionary<int,Mesh>();
    readonly HashSet<string> urbanDetailed=new HashSet<string>(),urbanRemoved=new HashSet<string>();
    readonly Dictionary<int,List<Matrix4x4>> urbanDraws=new Dictionary<int,List<Matrix4x4>>();
    readonly Dictionary<long,int> urbanSubmittedBands=new Dictionary<long,int>();readonly Plane[] urbanPlanes=new Plane[6];
    readonly Matrix4x4[] urbanMatrices=new Matrix4x4[256];
    Task<UrbanPacket> urbanWork;UrbanCandidate[] urbanCandidates;int urbanNext,urbanSignature,urbanDrawFrame=-1,urbanGroundRevision=-1;
    UrbanLot[] urbanOrdered=Array.Empty<UrbanLot>();int urbanProjectCursor;bool urbanProjecting;
    V urbanObserver;double urbanQueryAt,urbanProjectionAt,urbanOverrideAt;int urbanActualCount=-1,urbanVisualCount=-1;LocalTerrainFrame urbanFrame;PrehistoryState urbanState;
    int urbanVisibleLots;
    public string UrbanRenderingDebug=>urbanLots.Count+" prepared city houses / "+urbanVisibleLots+" drawn / "+urbanModels.Count+" shared shells";
    public (int Prepared,int Admitted,int Submitted,bool Complete) UrbanBandRendering(long band)
        =>(urbanOrdered.Count(l=>l.Band==band),urbanOrdered.Count(l=>l.Band==band&&l.Admitted),urbanSubmittedBands.TryGetValue(band,out int count)?count:0,urbanWork==null&&(urbanCandidates==null||urbanNext>=urbanCandidates.Length)&&!urbanProjecting);
    static V UrbanPoint(V anchor,V offset,double radius)
    {
        V east=V.Cross(new V(0,0,1),anchor).Unit;if(east.Length<.1)east=new V(0,1,0);V north=V.Cross(anchor,east).Unit;
        double length=offset.Length;return length<1e-8?anchor:(anchor*Math.Cos(length/radius)+(east*offset.X+north*offset.Z)*(Math.Sin(length/radius)/length)).Unit;
    }
    static V UrbanOffset(V anchor,V point,double radius)
    {
        V east=V.Cross(new V(0,0,1),anchor).Unit;if(east.Length<.1)east=new V(0,1,0);V north=V.Cross(anchor,east).Unit,delta=point-anchor;
        return new V((delta.X*east.X+delta.Y*east.Y+delta.Z*east.Z)*radius,0,(delta.X*north.X+delta.Y*north.Y+delta.Z*north.Z)*radius);
    }
    void UpdateUrbanBuildings()
    {
        if(closed||terrain==null||frame==null||view==null||livingGroups.Count==0&&urbanLots.Count==0)return;
        if(urbanWork?.IsCompleted==true)
        {
            var finished=urbanWork;urbanWork=null;
            if(finished.IsFaulted)UnityEngine.Debug.LogWarning("City building projection: "+finished.Exception.GetBaseException().Message);
            else if(!finished.IsCanceled&&PrehistoryState.SameDomain(finished.Result.State,sourceWorld.Prehistory))InstallUrbanPacket(finished.Result);
        }
        double now=Time.unscaledTimeAsDouble;
        if(urbanWork==null&&now>=urbanQueryAt)
        {
            urbanQueryAt=now+.5;int signature=17;
            var sources=livingGroups.Values.Where(g=>g.Grounded&&g.Situation.PermanentBase&&g.Situation.Band.People>600&&g.Situation.Camp.BuildingEra>0&&g.Situation.DistanceToPlayerM<viewDistance+g.Situation.Camp.SettlementRadiusM)
                .OrderBy(g=>g.Situation.DistanceToPlayerM).Take(8).Select(g=>new UrbanSource{People=g.Situation.Band,Site=g.Situation.Camp,Anchor=g.Anchor,Distance=g.Situation.DistanceToPlayerM}).ToArray();
            foreach(var s in sources)signature=unchecked(signature*31+s.People.Id.GetHashCode()*7+s.Site.Id.GetHashCode()+s.People.HouseholdSlotCount+s.Anchor.GetHashCode());
            bool changed=signature!=urbanSignature||!PrehistoryState.SameDomain(urbanState,sourceWorld.Prehistory)||HumanDistance(urbanObserver,Position)>96;
            if(changed)
            {
                urbanSignature=signature;urbanObserver=Position;urbanState=sourceWorld.Prehistory;urbanCandidates=null;urbanNext=0;
                var state=urbanState;var observer=urbanObserver;var model=terrain;double radius=frame.RadiusM,scale=HorizontalScale,range=viewDistance;var token=cancellation.Token;
                urbanWork=Task.Run(()=>BuildUrbanPacket(state,sources,observer,model,radius,scale,range,token),token);
            }
            else if(urbanCandidates!=null&&urbanNext<urbanCandidates.Length)
            {
                var candidates=urbanCandidates;int start=urbanNext;var state=urbanState;var model=terrain;double radius=frame.RadiusM,scale=HorizontalScale;var token=cancellation.Token;
                urbanWork=Task.Run(()=>BuildUrbanLots(state,candidates,start,model,radius,scale,token),token);urbanQueryAt=now;
            }
        }
        ProjectUrbanBuildings(now);DrawUrbanBuildings();
    }
    static UrbanPacket BuildUrbanPacket(PrehistoryState state,UrbanSource[] sources,V observer,LocalTerrain model,double radius,double scale,double range,CancellationToken token)
    {
        var candidates=new List<UrbanCandidate>();int seed=model.SourceSeed;
        foreach(var source in sources)
        {
            token.ThrowIfCancellationRequested();var offset=UrbanOffset(source.Anchor,observer,radius);double angle=HumanCampLayout.HouseholdHeading(source.Site,seed)*Math.PI/180,cos=Math.Cos(angle),sin=Math.Sin(angle);
            double x=offset.X*cos-offset.Z*sin,z=offset.Z*cos+offset.X*sin,half=source.Site.SettlementRadiusM/Math.Sqrt(2);
            x=Math.Max(-half,Math.Min(half,x));z=Math.Max(-half,Math.Min(half,z));var centre=new V(x*cos+z*sin,0,z*cos-x*sin);
            // A local circle at the nearest city edge also works when viewing a
            // whole small city from a hill; giant cities never enumerate all lots.
            foreach(int slot in HumanCampLayout.HouseholdSlotsNear(source.People,source.Site,seed,centre,Math.Min(range,750)))
            {
                var at=HumanCampLayout.HouseholdSlotOffset(source.People,slot,source.Site,seed);double distance=(at-offset).Length;
                if(distance<=range)candidates.Add(new UrbanCandidate{Source=source,Slot=slot,Offset=at,Distance=distance});
            }
        }
        var selected=candidates.OrderBy(c=>c.Distance).ThenBy(c=>c.Source.People.Id).ThenBy(c=>c.Slot).Take(4096).ToArray();
        return BuildUrbanLots(state,selected,0,model,radius,scale,token);
    }
    static UrbanPacket BuildUrbanLots(PrehistoryState state,UrbanCandidate[] candidates,int start,LocalTerrain model,double radius,double scale,CancellationToken token)
    {
        var packet=new UrbanPacket{State=state,Candidates=candidates,Next=Math.Min(candidates.Length,start+128)};int seed=model.SourceSeed;
        var patches=new Dictionary<UrbanSource,LocalTerrain.LocalTerrainPatch>();var bounds=new Dictionary<UrbanSource,(double minX,double minZ,double maxX,double maxZ)>();var work=Stopwatch.StartNew();
        for(int i=start;i<packet.Next;i++)
        {
            var c=candidates[i];if(!bounds.TryGetValue(c.Source,out var b))b=(c.Offset.X,c.Offset.Z,c.Offset.X,c.Offset.Z);
            bounds[c.Source]=(Math.Min(b.minX,c.Offset.X),Math.Min(b.minZ,c.Offset.Z),Math.Max(b.maxX,c.Offset.X),Math.Max(b.maxZ,c.Offset.Z));
        }
        foreach(var entry in bounds)
        {
            var b=entry.Value;var centre=new V((b.minX+b.maxX)*.5,0,(b.minZ+b.maxZ)*.5);
            patches[entry.Key]=model.Patch(UrbanPoint(entry.Key.Anchor,centre,radius),(Math.Max(b.maxX-b.minX,b.maxZ-b.minZ)*.5+32)/scale);
        }
        for(int i=start;i<packet.Next;i++)
        {
            token.ThrowIfCancellationRequested();var c=candidates[i];var source=c.Source;packet.Tried.Add((source.People.Id,c.Slot));
            var patch=patches[source];
            var plan=HumanCampLayout.HouseholdSlotPlan(source.People,c.Slot,source.Site,seed);V position=UrbanPoint(source.Anchor,c.Offset,radius);var middle=patch.Geometry(position);
            if(middle.Underwater)continue;
            double heading=HumanCampLayout.HouseholdHeading(source.Site,seed),a=heading*Math.PI/180,cos=Math.Cos(a),sin=Math.Sin(a),floor=0;bool valid=true;
            for(int x=-1;x<=1&&valid;x++)for(int z=-1;z<=1;z++)
            {
                double east=x*plan.WidthM*.5,north=z*plan.DepthM*.5;
                var sample=patch.Geometry(UrbanPoint(source.Anchor,c.Offset+new V(east*cos+north*sin,0,north*cos-east*sin),radius));double delta=sample.ElevationM-middle.ElevationM;
                if(sample.Underwater||!double.IsNaN(sample.WaterSurfaceM)&&sample.WaterMaskM>=0&&sample.WaterSurfaceM>sample.ElevationM-.15||Math.Abs(delta)>1.8){valid=false;break;}
                floor=Math.Max(floor,Math.Min(1.9,Math.Max(-1.9,delta)));
            }
            if(!valid)continue;
            int key=plan.BuildingEra|((int)plan.Wall<<3)|(plan.FlatRoof?64:0)|(plan.Footprint.Vertices.Length>4?128:0)|((int)plan.Cover<<8)|(plan.StoneFootings?1024:0);
            if(!packet.Models.ContainsKey(key))packet.Models.Add(key,plan);
            packet.Lots.Add(new UrbanLot{Band=source.People.Id,Slot=c.Slot,Model=key,Position=position,Elevation=middle.ElevationM,FloorDelta=floor,Width=plan.WidthM,Depth=plan.DepthM,Heading=heading,
                Id="npc-"+source.People.Id.ToString("x")+"-"+source.Site.Id.ToString("x")+"-house-slot-"+c.Slot});
            if(work.ElapsedMilliseconds>=4){Thread.Sleep(2);work.Restart();}
        }
        return packet;
    }
    void InstallUrbanPacket(UrbanPacket packet)
    {
        if(!ReferenceEquals(urbanCandidates,packet.Candidates))
        {
            urbanCandidates=packet.Candidates;var wanted=packet.Candidates.Select(c=>(c.Source.People.Id,c.Slot)).ToHashSet();
            foreach(var key in urbanLots.Keys.Where(k=>!wanted.Contains(k)).ToArray())urbanLots.Remove(key);
        }
        foreach(var key in packet.Tried)urbanLots.Remove(key);
        foreach(var lot in packet.Lots)urbanLots[(lot.Band,lot.Slot)]=lot;
        foreach(var entry in packet.Models)if(!urbanModels.ContainsKey(entry.Key))urbanModels[entry.Key]=LocalScatterMeshes.BuildUrbanHouse(entry.Value);
        urbanNext=packet.Next;urbanOrdered=urbanLots.Values.OrderBy(l=>(l.Position-Position).Length).ToArray();urbanProjectCursor=0;urbanProjecting=true;urbanQueryAt=Time.unscaledTimeAsDouble;
    }
    void ProjectUrbanBuildings(double now)
    {
        if(!ReferenceEquals(urbanFrame,frame))
        {urbanFrame=frame;foreach(var lot in urbanOrdered)lot.Admitted=false;urbanProjectCursor=0;urbanProjecting=true;}
        if(!urbanProjecting&&(now>=urbanProjectionAt||urbanGroundRevision!=residentRevision))
        {urbanProjectCursor=0;urbanProjecting=true;urbanGroundRevision=residentRevision;}
        if(!urbanProjecting)return;long started=Stopwatch.GetTimestamp();
        for(int n=0;n<512&&urbanProjectCursor<urbanOrdered.Length;n++)
        {
            var lot=urbanOrdered[urbanProjectCursor++];TerrainHandoff.Coordinates(frame,lot.Position,out double x,out double z);var ground=VisibleGroundOwnerCached(x,z,out _);
            if(ground?.Root==null||!ground.Root.activeInHierarchy){lot.Admitted=false;continue;}
            double visible=VisibleGround(x,z,double.NaN),canonical=frame.SurfaceY(lot.Position,lot.Elevation);
            lot.Admitted=!double.IsNaN(visible)&&Math.Abs(visible-canonical)<1;
            if(lot.Admitted)lot.Local=Matrix4x4.TRS(new Vector3((float)x,(float)(visible+lot.FloorDelta+.06),(float)z),Quaternion.Euler(0,(float)lot.Heading,0),new Vector3((float)lot.Width,1,(float)lot.Depth));
            if(ElapsedHumanMs(started)>=1)break;
        }
        if(urbanProjectCursor>=urbanOrdered.Length){urbanProjecting=false;urbanProjectionAt=now+.35;}
    }
    void DrawUrbanBuildings()
    {
        if(urbanDrawFrame==Time.frameCount)return;urbanDrawFrame=Time.frameCount;urbanVisibleLots=0;
        if(urbanOrdered.Length==0){urbanSubmittedBands.Clear();return;}
        if(Time.unscaledTimeAsDouble>=urbanOverrideAt||urbanActualCount!=Camp.Objects.Count||urbanVisualCount!=campVisuals.Count)RefreshUrbanOverrides();
        urbanSubmittedBands.Clear();GeometryUtility.CalculateFrustumPlanes(view,urbanPlanes);
        foreach(var draws in urbanDraws.Values)draws.Clear();var root=transform.localToWorldMatrix*Matrix4x4.Translate(new Vector3((float)-originX,0,(float)-originZ));
        foreach(var lot in urbanOrdered)
        {
            if(!lot.Admitted||urbanDetailed.Contains(lot.Id)||urbanRemoved.Contains(lot.Id)||!urbanModels.TryGetValue(lot.Model,out var mesh))continue;
            var matrix=root*lot.Local;var b=mesh.bounds;var e=b.extents;
            var extent=new Vector3(Math.Abs(matrix.m00)*e.x+Math.Abs(matrix.m01)*e.y+Math.Abs(matrix.m02)*e.z,Math.Abs(matrix.m10)*e.x+Math.Abs(matrix.m11)*e.y+Math.Abs(matrix.m12)*e.z,Math.Abs(matrix.m20)*e.x+Math.Abs(matrix.m21)*e.y+Math.Abs(matrix.m22)*e.z);
            if(!GeometryUtility.TestPlanesAABB(urbanPlanes,new Bounds(matrix.MultiplyPoint3x4(b.center),extent*2)))continue;
            if(!urbanDraws.TryGetValue(lot.Model,out var draws))urbanDraws[lot.Model]=draws=new List<Matrix4x4>();draws.Add(matrix);urbanVisibleLots++;
            urbanSubmittedBands.TryGetValue(lot.Band,out int old);urbanSubmittedBands[lot.Band]=old+1;
        }
        var material=PortableMaterial();
        foreach(var entry in urbanDraws)
        {
            var list=entry.Value;if(!urbanModels.TryGetValue(entry.Key,out var mesh))continue;
            for(int first=0;first<list.Count;first+=urbanMatrices.Length)
            {
                int count=Math.Min(urbanMatrices.Length,list.Count-first);list.CopyTo(first,urbanMatrices,0,count);
                Graphics.DrawMeshInstanced(mesh,0,material,urbanMatrices,count,null,ShadowCastingMode.Off,true,30,view,LightProbeUsage.Off);
            }
        }
    }
    void RefreshUrbanOverrides()
    {
        urbanOverrideAt=Time.unscaledTimeAsDouble+.2;urbanActualCount=Camp.Objects.Count;urbanVisualCount=campVisuals.Count;
        urbanDetailed.Clear();urbanRemoved.Clear();var actual=Camp.Objects.Select(o=>o.Id).ToHashSet();
        foreach(var entry in campVisuals)if(entry.Key.Contains("-house-slot-")&&entry.Value.Root!=null&&entry.Value.Root.activeInHierarchy)urbanDetailed.Add(entry.Key);
        foreach(var memory in LivingState.Camps)
        {
            var stored=memory.Objects.Select(o=>o.Id).ToHashSet();
            foreach(string id in memory.ProjectedObjectIds)if(id.Contains("-house-slot-")&&!stored.Contains(id)&&!actual.Contains(id))urbanRemoved.Add(id);
        }
        foreach(var group in livingGroups.Values)foreach(string id in group.UrbanObjectIds)if(id.Contains("-house-slot-")&&!actual.Contains(id))urbanRemoved.Add(id);
    }
    void DisposeUrbanBuildings()
    {foreach(var mesh in urbanModels.Values)if(mesh!=null)Destroy(mesh);urbanModels.Clear();urbanLots.Clear();urbanDraws.Clear();urbanOrdered=Array.Empty<UrbanLot>();urbanCandidates=null;}
}

static partial class LocalScatterMeshes
{
    // A shared normalized shell retains the actual concave floor outline and
    // roof triangles. Lot matrices restore the exact slot-plan dimensions.
    public static Mesh BuildUrbanHouse(CampBlueprint plan)
    {
        using var b=new Builder();var tags=new List<Vector2>();double floor=PermanentDwellings.Floor(plan);
        Vector3 P(V p)=>new Vector3((float)(p.X/plan.WidthM),(float)(p.Y-floor),(float)(p.Z/plan.DepthM));
        void Quad(V a,V c,V d,V e,Color color,int surface)
        {
            int at=b.V.Count;b.Add(P(a),color,Vector2.zero);b.Add(P(c),color,new Vector2((float)(c-a).Length,0));b.Add(P(d),color,new Vector2((float)(c-a).Length,(float)(e-a).Length));b.Add(P(e),color,new Vector2(0,(float)(e-a).Length));
            b.Triangle(at,at+1,at+2);b.Triangle(at,at+2,at+3);for(int i=0;i<4;i++)tags.Add(new Vector2(surface,0));
        }
        var tint=plan.Wall==CampWall.Stone?new Color(.8f,.81f,.77f,0):plan.Wall==CampWall.MudBrick?new Color(.9f,.7f,.49f,0):new Color(.9f,.86f,.74f,0);int wall=plan.Wall==CampWall.Stone?19:18;
        void Wall(V a,V c)
        {
            if(a.X*c.X<-.000001){var mid=a+(c-a)*(-a.X/(c.X-a.X));Wall(a,mid);Wall(mid,c);return;}
            Quad(new V(a.X,floor-2.75,a.Z),new V(c.X,floor-2.75,c.Z),new V(c.X,LaterDwellings.Roof(plan,c),c.Z),new V(a.X,LaterDwellings.Roof(plan,a),a.Z),tint,wall);
        }
        var outline=plan.Footprint.Vertices;for(int i=0;i<outline.Length;i++)Wall(outline[i],outline[(i+1)%outline.Length]);
        foreach(var part in LaterDwellings.Components(plan))if(part.Kind==CampPartKind.Cover||part.Kind==CampPartKind.RoofEarth)
            for(int i=0;i+3<part.Points.Length;i+=4)Quad(part.Points[i],part.Points[i+1],part.Points[i+2],part.Points[i+3],part.Kind==CampPartKind.Cover?new Color(.7f,.62f,.4f,0):new Color(.7f,.58f,.4f,0),part.Kind==CampPartKind.Cover?9:18);
        var mesh=b.Finish();mesh.SetUVs(1,tags);mesh.name="City shared dwelling shell";return mesh;
    }
}
