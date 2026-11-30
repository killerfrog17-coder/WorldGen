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
    {
        public ForagerBandSample People;public HumanCampSite Site;public V Anchor;public double Distance;public CampBlueprint ObservedHall;
        // Owned only by this bounded query; prepared once before its first
        // packet, then shared unchanged by all 128-piece continuations.
        public V SurveyCentre;public LocalTerrain.LocalTerrainPatch Patch;public UrbanTreeSurvey Trees;
    }
    sealed class UrbanCandidate
    {public UrbanSource Source;public int Slot;public V Offset;public double Distance;public CampBlueprint Plan;}
    sealed class UrbanRoadCandidate
    {public UrbanSource Source;public int Id,SourceRoad=-1,HouseSlot=-1;public int[] ServingSlots;public V A,B;public double Width,Distance;public CityStreetKind Kind;}
    sealed class UrbanRoadPiece
    {public long Band;public int Id,SourceRoad,HouseSlot;public bool Occupied;public V[] Points;public double[] Elevations;public Vector3[] DrawPoints;public bool Admitted;}
    sealed class UrbanLot
    {
        public long Band;public int Slot,Model;public CityStreetLayout Layout;public V Position;public string Id;
        public double Elevation,FloorDelta,Width,Depth,Heading;public BuildingFootprint Footprint;public Matrix4x4 Local;public bool Admitted;
    }
    sealed class UrbanPacket
    {
        public PrehistoryState State;public UrbanCandidate[] Candidates;public UrbanRoadCandidate[] RoadCandidates;public int Next;
        public readonly List<UrbanLot> Lots=new List<UrbanLot>();public readonly List<(long,int)> Tried=new List<(long,int)>();
        public readonly Dictionary<int,CampBlueprint> Models=new Dictionary<int,CampBlueprint>();
        public readonly HashSet<ulong> Clearings=new HashSet<ulong>();
        public ulong[] ClearingIds=Array.Empty<ulong>();public readonly List<UrbanRoadPiece> Roads=new List<UrbanRoadPiece>();public readonly List<(long,int)> TriedRoads=new List<(long,int)>();
    }
    readonly Dictionary<(long,int),UrbanLot> urbanLots=new Dictionary<(long,int),UrbanLot>();
    readonly Dictionary<(long,int),UrbanRoadPiece> urbanRoads=new Dictionary<(long,int),UrbanRoadPiece>();
    readonly Dictionary<int,Mesh> urbanModels=new Dictionary<int,Mesh>();
    readonly HashSet<string> urbanDetailed=new HashSet<string>(),urbanRemoved=new HashSet<string>();
    readonly Dictionary<int,List<Matrix4x4>> urbanDraws=new Dictionary<int,List<Matrix4x4>>();
    readonly Dictionary<long,int> urbanSubmittedBands=new Dictionary<long,int>();readonly Plane[] urbanPlanes=new Plane[6];
    readonly Matrix4x4[] urbanMatrices=new Matrix4x4[256];
    sealed class StreetCache{public V Origin,Anchor;public CityStreetLayout Layout;public long Used;}
    sealed class UrbanCityRecommendationException : CityStreetAdmissionException
    {
        public readonly V Anchor;public readonly CityStreetLayout Layout;
        public UrbanCityRecommendationException(V anchor,CityStreetLayout layout):base("Prepared terrain-connected component recommends a public centre with "+layout.Parcels.Length+" potential frontage addresses."){Anchor=anchor;Layout=layout;}
    }
    readonly Dictionary<long,StreetCache> cityStreetLayouts=new Dictionary<long,StreetCache>();
    readonly Dictionary<long,Lazy<(V Anchor,CityStreetLayout Layout)>> preparingCityStreets=new Dictionary<long,Lazy<(V,CityStreetLayout)>>();
    Task<(V Anchor,CityStreetLayout Layout)> cityVisitWork;long cityVisitBand,cityVisitSite;V cityVisitMetadata;string cityVisitName;
    Task<UrbanPacket> urbanWork;UrbanPacket urbanPending;UrbanCandidate[] urbanCandidates;UrbanRoadCandidate[] urbanRoadCandidates;int urbanNext,urbanSignature,urbanDrawFrame=-1,urbanGroundRevision=-1;
    UrbanLot[] urbanOrdered=Array.Empty<UrbanLot>();int urbanProjectCursor;bool urbanProjecting;
    UrbanRoadPiece[] urbanRoadOrdered=Array.Empty<UrbanRoadPiece>();int urbanRoadCursor;bool urbanRoadMeshDirty;Mesh urbanRoadMesh;
    readonly List<Vector3> urbanRoadVertices=new List<Vector3>();readonly List<Vector2> urbanRoadUvs=new List<Vector2>(),urbanRoadTags=new List<Vector2>();readonly List<Color> urbanRoadColors=new List<Color>();readonly List<int> urbanRoadTriangles=new List<int>();
    V urbanObserver;double urbanQueryAt,urbanProjectionAt,urbanOverrideAt;int urbanActualCount=-1,urbanVisualCount=-1;LocalTerrainFrame urbanFrame;PrehistoryState urbanState;
    int urbanVisibleLots;
    public string UrbanRenderingDebug=>urbanLots.Count+" prepared city houses / "+urbanVisibleLots+" drawn / "+urbanModels.Count+" shared shells";
    public (int Prepared,int Admitted,int Submitted,bool Complete) UrbanBandRendering(long band)
        =>(urbanOrdered.Count(l=>l.Band==band),urbanOrdered.Count(l=>l.Band==band&&l.Admitted),urbanSubmittedBands.TryGetValue(band,out int count)?count:0,urbanWork==null&&urbanPending==null&&urbanNext>=Math.Max(urbanCandidates?.Length??0,urbanRoadCandidates?.Length??0)&&!urbanProjecting);
    public (int Prepared,int Admitted) UrbanBandStreetRendering(long band)
        =>(urbanRoadOrdered.Count(r=>r.Band==band),urbanRoadOrdered.Count(r=>r.Band==band&&r.Admitted));
    static V UrbanPoint(V anchor,V offset,double radius)
    {
        V east=V.Cross(new V(0,0,1),anchor).Unit;if(east.Length<.1)east=new V(0,1,0);V north=V.Cross(anchor,east).Unit;
        double length=offset.Length;return length<1e-8?anchor:(anchor*Math.Cos(length/radius)+(east*offset.X+north*offset.Z)*(Math.Sin(length/radius)/length)).Unit;
    }
    static V UrbanOffset(V anchor,V point,double radius)
    {
        V east=V.Cross(new V(0,0,1),anchor).Unit;if(east.Length<.1)east=new V(0,1,0);V north=V.Cross(anchor,east).Unit,delta=point-anchor;
        double Dot(V a,V b)=>a.X*b.X+a.Y*b.Y+a.Z*b.Z;double x=Dot(point,east),z=Dot(point,north),length=Math.Sqrt(x*x+z*z);if(length<1e-14)return new V();double scale=Math.Atan2(length,Dot(point,anchor))*radius/length;return new V(x*scale,0,z*scale);
    }
    public (V Anchor,CityStreetLayout Layout) ResolveCityStreets(long site,V metadata,V? savedAnchor=null,V? savedOffset=null)
    {
        Lazy<(V Anchor,CityStreetLayout Layout)> work;
        lock(cityStreetLayouts)
        {
            if(cityStreetLayouts.TryGetValue(site,out var cached)){cached.Used=Stopwatch.GetTimestamp();return(cached.Anchor,cached.Layout);}
            if(!preparingCityStreets.TryGetValue(site,out work))
            {
                var model=terrain;double scale=HorizontalScale;var token=cancellation.Token;
                preparingCityStreets[site]=work=new Lazy<(V,CityStreetLayout)>(()=>{var result=CityStreetLayout.PrepareOnPlanet(model,site,metadata,scale,token,savedAnchor,savedOffset);return(result.Position,result.Layout);});
            }
        }
        var prepared=work.Value;
        lock(cityStreetLayouts)
        {
            cityStreetLayouts[site]=new StreetCache{Origin=metadata,Anchor=prepared.Anchor,Layout=prepared.Layout,Used=Stopwatch.GetTimestamp()};preparingCityStreets.Remove(site);
            while(cityStreetLayouts.Count>8)cityStreetLayouts.Remove(cityStreetLayouts.OrderBy(p=>p.Value.Used).First().Key);
        }
        return prepared;
    }
    CityStreetLayout PrepareNativeCityStreets(ForagerBandSample people,HumanCampSite site,V anchor)
    {
        var timer=Stopwatch.StartNew();var prepared=ResolveCityStreets(site.Id,site.Position,site.LocalAnchor.Length>.5?(V?)site.LocalAnchor:null,site.HasCityFoundingOffset?(V?)site.CityFoundingOffset:null);
        if(timer.Elapsed.TotalMilliseconds>10)UnityEngine.Debug.Log("City initial neighbourhood prepared: "+people.Name+" potentialAddresses="+prepared.Layout.Parcels.Length+" elapsedMs="+timer.Elapsed.TotalMilliseconds.ToString("0.0")+". Remaining lots validate locally on demand.");
        if(HumanLocalLife.Angle(prepared.Anchor,anchor)*terrain.RadiusM*HorizontalScale>=.01)throw new UrbanCityRecommendationException(prepared.Anchor,prepared.Layout);
        return prepared.Layout;
    }
    public void ReportCityVisitFailure(string message)=>PostExplorerChat(message,true);
    public void InstallPreparedCity(long band,long site,V metadata,V anchor,CityStreetLayout layout)
    {
        lock(cityStreetLayouts)cityStreetLayouts[site]=new StreetCache{Origin=metadata,Anchor=anchor,Layout=layout,Used=Stopwatch.GetTimestamp()};
        var saved=LivingState.Camps.FirstOrDefault(c=>c.Site==site);
        if(saved==null){saved=new HumanCampMemory{Group=band,Site=site};LivingState.Camps.Add(saved);}
        saved.Position=anchor;saved.LastSolarDay=PlayerRules.SolarDays;saved.HasCityFoundingOffset=true;saved.CityFoundingOffset=layout.CentreOffset;
        if(livingGroups.TryGetValue(band,out var group)&&group.Situation.Camp.Id==site)
        {
            if(group.CampLoaded&&HumanDistance(group.Anchor,anchor)>.01)throw new InvalidOperationException("A visited city's founding anchor changed.");
            group.Situation.Camp.LocalAnchor=anchor;group.Situation.Camp.StreetLayout=layout;group.Situation.Camp.HasCityFoundingOffset=true;group.Situation.Camp.CityFoundingOffset=layout.CentreOffset;
            group.Situation.Camp.SettlementRadiusM=layout.Radius(group.Situation.Band.HouseholdSlotCount);group.Anchor=anchor;group.Grounded=true;group.CityRecommendedAnchor=null;group.CityRecommendedLayout=null;
        }
        livingQueryAt=0;
    }
    void BeginCityVisit(LivingGroup group)
    {
        if(cityVisitWork!=null)return;var camp=group.Situation.Camp;var people=group.Situation.Band;
        cityVisitBand=people.Id;cityVisitSite=camp.Id;cityVisitMetadata=camp.Position;cityVisitName=people.Name;
        var saved=LivingState.Camps.FirstOrDefault(c=>c.Site==camp.Id)?.Copy();var token=cancellation.Token;
        lock(cityStreetLayouts)if(cityStreetLayouts.TryGetValue(camp.Id,out var ready)){cityVisitWork=Task.FromResult((ready.Anchor,ready.Layout));return;}
        cityVisitWork=Task.Run(()=>ResolveCityStreets(camp.Id,camp.Position,saved?.Position,saved?.HasCityFoundingOffset==true?(V?)saved.CityFoundingOffset:null),token);
    }
    void PollCityVisit()
    {
        if(cityVisitWork==null||!cityVisitWork.IsCompleted)return;var work=cityVisitWork;cityVisitWork=null;if(closed||work.IsCanceled)return;
        if(work.IsFaulted){UnityEngine.Debug.LogWarning("City visit failed: "+work.Exception.GetBaseException());PostExplorerChat("City visit failed: "+work.Exception.GetBaseException().Message,true);return;}
        InstallPreparedCity(cityVisitBand,cityVisitSite,cityVisitMetadata,work.Result.Anchor,work.Result.Layout);
        Teleport(work.Result.Anchor);motion.VerticalSpeed=0;UpdateCamera();livingQueryAt=0;PostExplorerChat("Visiting "+cityVisitName+".");
    }
    static ulong[] PrepareUrbanPageClearings(LocalScatter natural,CampObject[] objects,V anchor,double radius,LocalTerrain model,double scale,CancellationToken token)
    {
        var structures=objects.Where(o=>o.Blueprint!=null).ToArray();if(natural==null||structures.Length==0)return Array.Empty<ulong>();
        var offsets=structures.Select(o=>UrbanOffset(anchor,o.Position,radius)).ToArray();double minX=offsets.Min(p=>p.X),maxX=offsets.Max(p=>p.X),minZ=offsets.Min(p=>p.Z),maxZ=offsets.Max(p=>p.Z);var centre=new V((minX+maxX)*.5,0,(minZ+maxZ)*.5);
        double reach=offsets.Max(p=>(p-centre).Length)+structures.Max(o=>Math.Sqrt(o.Blueprint.WidthM*o.Blueprint.WidthM+o.Blueprint.DepthM*o.Blueprint.DepthM)*.5)+24;
        var pageCentre=UrbanPoint(anchor,centre,radius);var solids=natural.SettlementSolids(pageCentre,reach,token);var patch=model.Patch(pageCentre,(reach+20)/scale);var ids=new HashSet<ulong>();
        foreach(var obj in structures)
        {
            token.ThrowIfCancellationRequested();var middle=patch.Geometry(obj.Position);bool valid=!middle.Underwater;var offset=UrbanOffset(anchor,obj.Position,radius);double yaw=obj.Heading*Math.PI/180,cos=Math.Cos(yaw),sin=Math.Sin(yaw);
            for(int x=-1;x<=1&&valid;x++)for(int z=-1;z<=1;z++)
            {
                double east=x*obj.Blueprint.WidthM*.5,north=z*obj.Blueprint.DepthM*.5;
                var sample=patch.Geometry(UrbanPoint(anchor,offset+new V(east*cos+north*sin,0,north*cos-east*sin),radius));
                if(sample.Underwater||!double.IsNaN(sample.WaterSurfaceM)&&sample.WaterMaskM>=0&&sample.WaterSurfaceM>sample.ElevationM-.15||Math.Abs(sample.ElevationM-middle.ElevationM)>1.8){valid=false;break;}
            }
            if(!valid)continue;
            var outline=obj.Blueprint.Footprint??BuildingFootprint.Rectangle(obj.Blueprint.WidthM,obj.Blueprint.DepthM);
            foreach(ulong id in UrbanClearingTrees(solids,obj.Position,obj.Heading,radius,outline))ids.Add(id);
        }
        return ids.ToArray();
    }
    void UpdateUrbanBuildings()
    {
        if(closed||terrain==null||frame==null||view==null||scatter==null||livingGroups.Count==0&&urbanLots.Count==0)return;
        if(urbanWork?.IsCompleted==true)
        {
            var finished=urbanWork;urbanWork=null;
            if(finished.IsFaulted)UnityEngine.Debug.LogWarning("City building projection: "+finished.Exception.GetBaseException().Message);
            else if(!finished.IsCanceled&&PrehistoryState.SameDomain(finished.Result.State,sourceWorld.Prehistory))urbanPending=finished.Result;
        }
        if(urbanPending!=null&&CommitUrbanClearings(urbanPending.ClearingIds)){var packet=urbanPending;urbanPending=null;if(PrehistoryState.SameDomain(packet.State,sourceWorld.Prehistory))InstallUrbanPacket(packet);}
        double now=Time.unscaledTimeAsDouble;
        if(urbanWork==null&&urbanPending==null&&now>=urbanQueryAt)
        {
            urbanQueryAt=now+.5;int signature=17;
            var sources=livingGroups.Values.Where(g=>g.Grounded&&g.Situation.Camp.StreetLayout!=null&&g.Situation.PermanentBase&&g.Situation.Band.People>600&&g.Situation.Camp.BuildingEra>0&&LivingCampDistance(g)<viewDistance+g.Situation.Camp.SettlementRadiusM)
                .OrderBy(LivingCampDistance).Take(8).Select(g=>new UrbanSource{People=g.Situation.Band,Site=g.Situation.Camp,Anchor=g.Anchor,Distance=LivingCampDistance(g)}).ToArray();
            foreach(var s in sources)
            {
                // Capture on the owning thread: a physical hall wins even
                // before camp memory has been updated, then its saved plan.
                var actual=Camp.Objects.FirstOrDefault(o=>o.NpcGroup==s.People.Id&&o.NpcSite==s.Site.Id&&o.Blueprint?.CivicHall==true);
                var saved=actual==null?LivingState.Camps.FirstOrDefault(c=>c.Group==s.People.Id&&c.Site==s.Site.Id)?.Objects.FirstOrDefault(o=>o.Blueprint?.CivicHall==true):null;
                s.ObservedHall=(actual?.Blueprint??saved?.Blueprint)?.Copy();
                signature=unchecked(signature*31+s.People.Id.GetHashCode()*7+s.Site.Id.GetHashCode()+s.People.HouseholdSlotCount+s.Anchor.GetHashCode()+(s.ObservedHall==null?0:s.ObservedHall.RulingHouseHall?12288:8192));
            }
            bool changed=signature!=urbanSignature||!PrehistoryState.SameDomain(urbanState,sourceWorld.Prehistory)||HumanDistance(urbanObserver,Position)>96;
            if(changed)
            {
                urbanSignature=signature;urbanObserver=Position;urbanState=sourceWorld.Prehistory;urbanCandidates=null;urbanRoadCandidates=null;urbanNext=0;
                var state=urbanState;var observer=urbanObserver;var model=terrain;var natural=scatter;double radius=frame.RadiusM,scale=HorizontalScale,range=viewDistance;var token=cancellation.Token;
                urbanWork=Task.Run(()=>BuildUrbanPacket(state,sources,observer,model,natural,radius,scale,range,token),token);
            }
            else if(urbanCandidates!=null&&urbanNext<Math.Max(urbanCandidates.Length,urbanRoadCandidates.Length))
            {
                var candidates=urbanCandidates;var roads=urbanRoadCandidates;int start=urbanNext;var state=urbanState;var model=terrain;double radius=frame.RadiusM;var token=cancellation.Token;
                urbanWork=Task.Run(()=>BuildUrbanLots(state,candidates,roads,start,model,radius,token),token);urbanQueryAt=now;
            }
        }
        ProjectUrbanBuildings(now);DrawUrbanBuildings();
    }
    static UrbanPacket BuildUrbanPacket(PrehistoryState state,UrbanSource[] sources,V observer,LocalTerrain model,LocalScatter natural,double radius,double scale,double range,CancellationToken token)
    {
        var candidates=new List<UrbanCandidate>();var roads=new List<UrbanRoadCandidate>();int seed=model.SourceSeed;
        foreach(var source in sources)
        {
            token.ThrowIfCancellationRequested();var offset=UrbanOffset(source.Anchor,observer,radius);double angle=HumanCampLayout.HouseholdHeading(source.Site,seed)*Math.PI/180,cos=Math.Cos(angle),sin=Math.Sin(angle);
            double x=offset.X*cos-offset.Z*sin,z=offset.Z*cos+offset.X*sin,half=source.Site.SettlementRadiusM/Math.Sqrt(2);
            x=Math.Max(-half,Math.Min(half,x));z=Math.Max(-half,Math.Min(half,z));var centre=new V(x*cos+z*sin,0,z*cos-x*sin);
            source.SurveyCentre=centre;
            var serving=new Dictionary<int,List<int>>();
            if(source.Site.BuildingEra>0&&offset.Length<=range)
            {
                candidates.Add(new UrbanCandidate{Source=source,Slot=-1,Offset=new V(),Distance=offset.Length,Plan=HumanCampLayout.CivicHallPlan(source.Site,seed,source.ObservedHall)});
                // The side court remains open to the real officeholder's
                // normal work trip and to the rest of the community.
                roads.Add(new UrbanRoadCandidate{Source=source,Id=int.MinValue,A=new V(8,0,-5),B=new V(8,0,5),Width=5,Distance=(new V(8,0,0)-offset).Length,Kind=CityStreetKind.PedestrianPath});
            }
            // A local circle at the nearest city edge also works when viewing a
            // whole small city from a hill; giant cities never enumerate all lots.
            foreach(int slot in HumanCampLayout.HouseholdSlotsNear(source.People,source.Site,seed,centre,Math.Min(range,750),false))
            {
                var at=HumanCampLayout.HouseholdSlotOffset(source.People,slot,source.Site,seed);double distance=(at-offset).Length;
                if(distance>range)continue;
                foreach(int r in source.Site.StreetLayout.AccessRoads(slot)){if(!serving.TryGetValue(r,out var homes))serving[r]=homes=new List<int>();homes.Add(slot);}
                // The street frontage is reached through the actual doorway,
                // rather than leaving untouched understory between house and
                // lane. These use the same bounded ground-following road work,
                // historical tree cuts and wear mask as the main streets.
                var plan=HumanCampLayout.HouseholdSlotPlan(source.People,slot,source.Site,seed);candidates.Add(new UrbanCandidate{Source=source,Slot=slot,Offset=at,Distance=distance,Plan=plan});var entrance=PermanentDwellings.Entrance(plan);double heading=HumanCampLayout.HouseholdSlotHeading(source.People,slot,source.Site,seed)*Math.PI/180;
                var door=at+new V(entrance.X*Math.Cos(heading)+entrance.Z*Math.Sin(heading),0,entrance.Z*Math.Cos(heading)-entrance.X*Math.Sin(heading));var parcel=source.Site.StreetLayout.Parcel(slot);var street=source.Site.StreetLayout.Roads[parcel.Road];var along=street.B-street.A;
                double t=D.Clamp(V.Dot(parcel.Court-street.A,along)/(along.Length*along.Length));var court=street.A+along*t;double approach=(court-door).Length;int approachPieces=Math.Max(1,(int)Math.Ceiling(approach/8));
                for(int i=0;i<approachPieces;i++)
                {
                    var a=door+(court-door)*(i/(double)approachPieces);var b=door+(court-door)*((i+1d)/approachPieces);
                    roads.Add(new UrbanRoadCandidate{Source=source,Id=-1-slot*16-i,HouseSlot=slot,A=a,B=b,Width=1.6,Distance=((a+b)*.5-offset).Length,Kind=CityStreetKind.PedestrianPath});
                }
            }
            foreach(var road in source.Site.StreetLayout.RoadsNear(centre,Math.Min(range,750),source.People.HouseholdSlotCount))
            {
                int sourceRoad=Array.IndexOf(source.Site.StreetLayout.Roads,road);if(!serving.TryGetValue(sourceRoad,out var homes))continue;
                int pieces=(int)Math.Ceiling(road.LengthM/8);
                for(int i=0;i<pieces;i++)
                {
                    var a=road.A+(road.B-road.A)*(i/(double)pieces);var b=road.A+(road.B-road.A)*((i+1d)/pieces);var midpoint=(a+b)*.5;double distance=(midpoint-offset).Length;
                    if(midpoint.Length<14||distance>range)continue;
                    roads.Add(new UrbanRoadCandidate{Source=source,Id=road.SourceId*64+i,SourceRoad=sourceRoad,ServingSlots=homes.ToArray(),A=a,B=b,Width=road.WidthM,Distance=distance,Kind=road.Kind});
                }
            }
        }
        var selected=candidates.OrderBy(c=>c.Distance).ThenBy(c=>c.Source.People.Id).ThenBy(c=>c.Slot).Take(4096).ToArray();
        var roadSelection=roads.OrderBy(c=>c.Distance).ThenBy(c=>c.Source.People.Id).ThenBy(c=>c.Id).Take(4096).ToArray();
        var reaches=new Dictionary<UrbanSource,double>();
        void Include(UrbanSource source,V point,double margin)
        {double reach=(point-source.SurveyCentre).Length+margin;if(!reaches.TryGetValue(source,out double previous)||reach>previous)reaches[source]=reach;}
        foreach(var house in selected)Include(house.Source,house.Offset,Math.Sqrt(house.Plan.WidthM*house.Plan.WidthM+house.Plan.DepthM*house.Plan.DepthM)*.5+32);
        foreach(var road in roadSelection){Include(road.Source,road.A,road.Width*.5+32);Include(road.Source,road.B,road.Width*.5+32);}
        foreach(var entry in reaches)
        {
            token.ThrowIfCancellationRequested();var source=entry.Key;double reach=Math.Max(1,entry.Value);
            // The 750m query circle plus admitted edge endpoints and clearance
            // margin fits the existing 1200m settlement survey contract. Never
            // clamp away an outlying selected house or road's tree candidates.
            if(reach>1200)throw new InvalidOperationException("Selected city geometry exceeds the bounded natural survey: "+reach.ToString("0.0")+"m.");
            var centre=UrbanPoint(source.Anchor,source.SurveyCentre,radius);source.Patch=model.Patch(centre,reach/scale);source.Trees=new UrbanTreeSurvey(natural.SettlementSolids(centre,reach,token),centre,radius);
        }
        return BuildUrbanLots(state,selected,roadSelection,0,model,radius,token);
    }
    static UrbanPacket BuildUrbanLots(PrehistoryState state,UrbanCandidate[] candidates,UrbanRoadCandidate[] roads,int start,LocalTerrain model,double radius,CancellationToken token)
    {
        var packet=new UrbanPacket{State=state,Candidates=candidates,RoadCandidates=roads,Next=Math.Min(Math.Max(candidates.Length,roads.Length),start+128)};int seed=model.SourceSeed;
        var work=Stopwatch.StartNew();
        for(int i=start;i<Math.Min(packet.Next,candidates.Length);i++)
        {
            token.ThrowIfCancellationRequested();var c=candidates[i];var source=c.Source;packet.Tried.Add((source.People.Id,c.Slot));
            if(c.Slot>=0&&!source.Site.StreetLayout.SupportsSlot(c.Slot))continue;
            var patch=source.Patch;
            var plan=c.Plan;V position=UrbanPoint(source.Anchor,c.Offset,radius);var middle=patch.Geometry(position);
            if(middle.Underwater)continue;
            double heading=c.Slot<0?0:HumanCampLayout.HouseholdSlotHeading(source.People,c.Slot,source.Site,seed),a=heading*Math.PI/180,cos=Math.Cos(a),sin=Math.Sin(a),floor=0;bool valid=true;
            for(int x=-1;x<=1&&valid;x++)for(int z=-1;z<=1;z++)
            {
                double east=x*plan.WidthM*.5,north=z*plan.DepthM*.5;
                var sample=patch.Geometry(UrbanPoint(source.Anchor,c.Offset+new V(east*cos+north*sin,0,north*cos-east*sin),radius));double delta=sample.ElevationM-middle.ElevationM;
                if(sample.Underwater||!double.IsNaN(sample.WaterSurfaceM)&&sample.WaterMaskM>=0&&sample.WaterSurfaceM>sample.ElevationM-.15||Math.Abs(delta)>1.8){valid=false;break;}
                floor=Math.Max(floor,Math.Min(1.9,Math.Max(-1.9,delta)));
            }
            if(!valid)continue;
            int key=plan.BuildingEra|((int)plan.Wall<<3)|(plan.FlatRoof?64:0)|(plan.Footprint.Vertices.Length>4?128:0)|((int)plan.Cover<<8)|(plan.StoneFootings?1024:0)|(plan.CivicHall?2048:0)|(plan.RulingHouseHall?4096:0);
            if(!packet.Models.ContainsKey(key))packet.Models.Add(key,plan);
            packet.Lots.Add(new UrbanLot{Band=source.People.Id,Slot=c.Slot,Model=key,Layout=source.Site.StreetLayout,Position=position,Elevation=middle.ElevationM,FloorDelta=floor,Width=plan.WidthM,Depth=plan.DepthM,Heading=heading,Footprint=plan.Footprint,
                Id="npc-"+source.People.Id.ToString("x")+"-"+source.Site.Id.ToString("x")+(c.Slot<0?"-public-hall":"-house-slot-"+c.Slot)});
            foreach(ulong id in UrbanClearingTrees(source.Trees.Around(position,heading,plan.Footprint),position,heading,radius,plan.Footprint))packet.Clearings.Add(id);
            if(work.ElapsedMilliseconds>=4){Thread.Sleep(2);work.Restart();}
        }
        for(int i=start;i<Math.Min(packet.Next,roads.Length);i++)
        {
            token.ThrowIfCancellationRequested();var road=roads[i];packet.TriedRoads.Add((road.Source.People.Id,road.Id));
            if(road.HouseSlot>=0&&!road.Source.Site.StreetLayout.SupportsSlot(road.HouseSlot)||road.ServingSlots!=null&&!road.ServingSlots.Any(road.Source.Site.StreetLayout.SupportsSlot))continue;
            var delta=road.B-road.A;double length=delta.Length;var right=new V(delta.Z/length,0,-delta.X/length)*(road.Width*.5);
            var offsets=new[]{road.A-right,road.B-right,road.B+right,road.A+right};var positions=new V[4];var heights=new double[4];bool valid=true;var patch=road.Source.Patch;
            for(int j=0;j<4;j++)
            {
                positions[j]=UrbanPoint(road.Source.Anchor,offsets[j],radius);var sample=patch.Geometry(positions[j]);heights[j]=sample.ElevationM;
                if(sample.Underwater||!double.IsNaN(sample.WaterSurfaceM)&&sample.WaterMaskM>=0&&sample.WaterSurfaceM>sample.ElevationM-.15){valid=false;break;}
            }
            double alongGrade=road.Kind==CityStreetKind.PedestrianPath?CityStreetLayout.PedestrianGrade:.3,crossGrade=road.Kind==CityStreetKind.PedestrianPath?CityStreetLayout.PedestrianGrade:.25;
            if(!valid||heights.Max()-heights.Min()>length*alongGrade+road.Width*crossGrade)continue;
            packet.Roads.Add(new UrbanRoadPiece{Band=road.Source.People.Id,Id=road.Id,SourceRoad=road.SourceRoad,HouseSlot=road.HouseSlot,Points=positions,Elevations=heights,DrawPoints=new Vector3[4]});
            var clearingAt=UrbanPoint(road.Source.Anchor,(road.A+road.B)*.5,radius);double clearingHeading=Math.Atan2(delta.X,delta.Z)*180/Math.PI;var clearingFootprint=BuildingFootprint.Rectangle(road.Width,length);
            foreach(ulong id in UrbanClearingTrees(road.Source.Trees.Around(clearingAt,clearingHeading,clearingFootprint),clearingAt,clearingHeading,radius,clearingFootprint))packet.Clearings.Add(id);
            if(work.ElapsedMilliseconds>=4){Thread.Sleep(2);work.Restart();}
        }
        packet.ClearingIds=packet.Clearings.ToArray();
        return packet;
    }
    void InstallUrbanPacket(UrbanPacket packet)
    {
        if(!ReferenceEquals(urbanCandidates,packet.Candidates))
        {
            urbanCandidates=packet.Candidates;var wanted=packet.Candidates.Select(c=>(c.Source.People.Id,c.Slot)).ToHashSet();
            foreach(var key in urbanLots.Keys.Where(k=>!wanted.Contains(k)).ToArray())urbanLots.Remove(key);
            urbanRoadCandidates=packet.RoadCandidates;var wantedRoads=packet.RoadCandidates.Select(c=>(c.Source.People.Id,c.Id)).ToHashSet();
            foreach(var key in urbanRoads.Keys.Where(k=>!wantedRoads.Contains(k)).ToArray())urbanRoads.Remove(key);
        }
        foreach(var key in packet.Tried)urbanLots.Remove(key);
        foreach(var lot in packet.Lots)urbanLots[(lot.Band,lot.Slot)]=lot;
        foreach(var key in packet.TriedRoads)urbanRoads.Remove(key);
        foreach(var road in packet.Roads)urbanRoads[(road.Band,road.Id)]=road;
        foreach(var entry in packet.Models)if(!urbanModels.ContainsKey(entry.Key))urbanModels[entry.Key]=LocalScatterMeshes.BuildUrbanHouse(entry.Value);
        urbanNext=packet.Next;urbanOrdered=urbanLots.Values.OrderBy(l=>(l.Position-Position).Length).ToArray();urbanRoadOrdered=urbanRoads.Values.ToArray();urbanProjectCursor=urbanRoadCursor=0;urbanProjecting=true;urbanRoadMeshDirty=true;urbanQueryAt=Time.unscaledTimeAsDouble;
    }
    void ProjectUrbanBuildings(double now)
    {
        if(!ReferenceEquals(urbanFrame,frame))
        {urbanFrame=frame;foreach(var lot in urbanOrdered)lot.Admitted=false;foreach(var road in urbanRoadOrdered)road.Admitted=false;urbanProjectCursor=urbanRoadCursor=0;urbanProjecting=true;urbanRoadMeshDirty=true;}
        if(!urbanProjecting&&(now>=urbanProjectionAt||urbanGroundRevision!=residentRevision))
        {urbanProjectCursor=urbanRoadCursor=0;urbanProjecting=true;urbanGroundRevision=residentRevision;}
        if(!urbanProjecting)return;long started=Stopwatch.GetTimestamp();bool wearChanged=false;
        for(int n=0;n<512&&urbanProjectCursor<urbanOrdered.Length;n++)
        {
            var lot=urbanOrdered[urbanProjectCursor++];bool wasAdmitted=lot.Admitted;TerrainHandoff.Coordinates(frame,lot.Position,out double x,out double z);var ground=VisibleGroundOwnerCached(x,z,out _);
            if(ground?.Root==null||!ground.Root.activeInHierarchy){lot.Admitted=false;wearChanged|=wasAdmitted;continue;}
            double visible=VisibleGround(x,z,double.NaN),canonical=frame.SurfaceY(lot.Position,lot.Elevation);
            lot.Admitted=!double.IsNaN(visible)&&Math.Abs(visible-canonical)<1;
            wearChanged|=wasAdmitted!=lot.Admitted;urbanRoadMeshDirty|=wasAdmitted!=lot.Admitted;
            if(lot.Admitted)lot.Local=Matrix4x4.TRS(new Vector3((float)x,(float)(visible+lot.FloorDelta+.06),(float)z),Quaternion.Euler(0,(float)lot.Heading,0),new Vector3((float)lot.Width,1,(float)lot.Depth));
            if(ElapsedHumanMs(started)>=1)break;
        }
        for(int n=0;n<128&&urbanRoadCursor<urbanRoadOrdered.Length&&ElapsedHumanMs(started)<1.5;n++)
        {
            var road=urbanRoadOrdered[urbanRoadCursor++];bool admitted=true;
            for(int i=0;i<4;i++)
            {
                TerrainHandoff.Coordinates(frame,road.Points[i],out double x,out double z);var owner=VisibleGroundOwnerCached(x,z,out _);double h=VisibleGround(x,z,double.NaN),canonical=frame.SurfaceY(road.Points[i],road.Elevations[i]);
                if(owner?.Root==null||!owner.Root.activeInHierarchy||double.IsNaN(h)||Math.Abs(h-canonical)>1){admitted=false;break;}
                road.DrawPoints[i]=new Vector3((float)x,(float)(h+.035),(float)z);
            }
            wearChanged|=road.Admitted!=admitted;road.Admitted=admitted;urbanRoadMeshDirty=true;
        }
        if(wearChanged)campMaskCheckAt=0;
        if(urbanRoadMeshDirty&&urbanRoadCursor>=urbanRoadOrdered.Length)RebuildUrbanRoadMesh();
        if(urbanProjectCursor>=urbanOrdered.Length&&urbanRoadCursor>=urbanRoadOrdered.Length){urbanProjecting=false;urbanProjectionAt=now+.35;}
    }
    void RebuildUrbanRoadMesh()
    {
        urbanRoadVertices.Clear();urbanRoadUvs.Clear();urbanRoadTags.Clear();urbanRoadColors.Clear();urbanRoadTriangles.Clear();
        var occupiedHomes=new HashSet<(long,int)>();var occupiedRoads=new HashSet<(long,int)>();
        foreach(var lot in urbanOrdered)if(lot.Slot>=0&&lot.Admitted&&!urbanRemoved.Contains(lot.Id))
        {occupiedHomes.Add((lot.Band,lot.Slot));foreach(int r in lot.Layout.AccessRoads(lot.Slot))occupiedRoads.Add((lot.Band,r));}
        foreach(var road in urbanRoadOrdered)road.Occupied=road.HouseSlot>=0?occupiedHomes.Contains((road.Band,road.HouseSlot)):road.SourceRoad<0||occupiedRoads.Contains((road.Band,road.SourceRoad));
        foreach(var road in urbanRoadOrdered)if(road.Admitted&&road.Occupied)
        {
            int at=urbanRoadVertices.Count;float width=Vector3.Distance(road.DrawPoints[0],road.DrawPoints[3]),length=Vector3.Distance(road.DrawPoints[0],road.DrawPoints[1]);
            for(int i=0;i<4;i++){urbanRoadVertices.Add(road.DrawPoints[i]);urbanRoadUvs.Add(i==0?Vector2.zero:i==1?new Vector2(0,length):i==2?new Vector2(width,length):new Vector2(width,0));urbanRoadTags.Add(new Vector2(24,0));urbanRoadColors.Add(new Color(.9f,.9f,.9f,width));}
            urbanRoadTriangles.Add(at);urbanRoadTriangles.Add(at+1);urbanRoadTriangles.Add(at+2);urbanRoadTriangles.Add(at);urbanRoadTriangles.Add(at+2);urbanRoadTriangles.Add(at+3);
        }
        if(urbanRoadMesh==null){urbanRoadMesh=new Mesh{name="City shared ground-following streets"};urbanRoadMesh.MarkDynamic();}
        urbanRoadMesh.Clear();urbanRoadMesh.SetVertices(urbanRoadVertices);urbanRoadMesh.SetUVs(0,urbanRoadUvs);urbanRoadMesh.SetUVs(1,urbanRoadTags);urbanRoadMesh.SetColors(urbanRoadColors);urbanRoadMesh.SetTriangles(urbanRoadTriangles,0);urbanRoadMesh.RecalculateNormals();urbanRoadMesh.RecalculateBounds();urbanRoadMeshDirty=false;
    }
    int UrbanStreetWearCount=>urbanRoadOrdered.Count(r=>r.Admitted&&r.Occupied)+urbanOrdered.Count(l=>l.Admitted&&!urbanRemoved.Contains(l.Id));
    int UrbanStreetWearSignature(int signature)
    {
        foreach(var road in urbanRoadOrdered)if(road.Admitted&&road.Occupied)signature=unchecked(signature*31+road.Id+road.Band.GetHashCode());
        foreach(var lot in urbanOrdered)if(lot.Admitted&&!urbanRemoved.Contains(lot.Id))signature=unchecked(signature*31+lot.Id.GetHashCode()+(int)Math.Round(lot.Width*100+lot.Depth*100+lot.Heading*10));return signature;
    }
    void PaintUrbanStreetWear(Action<double,double,double,double,double,double,BuildingFootprint> paint)
    {
        // Distant shells represent built homes too. Their exact admitted plan
        // must suppress the same grass/ferns/shrubs as a near CampObject.
        foreach(var lot in urbanOrdered)if(lot.Admitted&&!urbanRemoved.Contains(lot.Id))
            paint(lot.Local.m03,lot.Local.m23,lot.Width+.8,lot.Depth+.8,lot.Heading,1,lot.Footprint);
        foreach(var road in urbanRoadOrdered)if(road.Admitted&&road.Occupied)
        {
            var a=road.DrawPoints[0];var b=road.DrawPoints[1];var c=road.DrawPoints[2];var d=road.DrawPoints[3];
            double x=(a.x+b.x+c.x+d.x)*.25,z=(a.z+b.z+c.z+d.z)*.25,width=Vector3.Distance(a,d),length=Vector3.Distance(a,b),heading=Math.Atan2(b.x-a.x,b.z-a.z)*180/Math.PI;
            paint(x,z,width+.6,length+.6,heading,1,null);
        }
    }
    void DrawUrbanBuildings()
    {
        if(urbanDrawFrame==Time.frameCount)return;urbanDrawFrame=Time.frameCount;urbanVisibleLots=0;
        if(urbanOrdered.Length==0&&urbanRoadOrdered.Length==0){urbanSubmittedBands.Clear();return;}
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
        if(urbanRoadMesh!=null&&urbanRoadMesh.vertexCount>0)Graphics.DrawMesh(urbanRoadMesh,root,material,30,view,0,null,ShadowCastingMode.Off,true,null,LightProbeUsage.Off);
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
        foreach(var entry in campVisuals)if((entry.Key.Contains("-house-slot-")||entry.Key.EndsWith("-public-hall",StringComparison.Ordinal))&&entry.Value.Root!=null&&entry.Value.Root.activeInHierarchy)urbanDetailed.Add(entry.Key);
        foreach(var memory in LivingState.Camps)
        {
            var stored=memory.Objects.Select(o=>o.Id).ToHashSet();
            foreach(string id in memory.ProjectedObjectIds)if(id.Contains("-house-slot-")&&!stored.Contains(id)&&!actual.Contains(id))urbanRemoved.Add(id);
        }
        foreach(var group in livingGroups.Values)foreach(string id in group.UrbanObjectIds)if(id.Contains("-house-slot-")&&!actual.Contains(id))urbanRemoved.Add(id);
    }
    void DisposeUrbanBuildings()
    {foreach(var mesh in urbanModels.Values)if(mesh!=null)Destroy(mesh);if(urbanRoadMesh!=null)Destroy(urbanRoadMesh);urbanRoadMesh=null;urbanModels.Clear();urbanLots.Clear();urbanRoads.Clear();urbanDraws.Clear();urbanOrdered=Array.Empty<UrbanLot>();urbanRoadOrdered=Array.Empty<UrbanRoadPiece>();urbanCandidates=null;urbanRoadCandidates=null;lock(cityStreetLayouts){cityStreetLayouts.Clear();preparingCityStreets.Clear();}cityVisitWork=null;}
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
            int at=b.V.Count;
            Vector2 U(V p,Vector2 fallback)=>surface==9?LaterRoofUv(plan,(float)p.X,(float)p.Z):fallback;
            b.Add(P(a),color,U(a,Vector2.zero));b.Add(P(c),color,U(c,new Vector2((float)(c-a).Length,0)));b.Add(P(d),color,U(d,new Vector2((float)(c-a).Length,(float)(e-a).Length)));b.Add(P(e),color,U(e,new Vector2(0,(float)(e-a).Length)));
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
