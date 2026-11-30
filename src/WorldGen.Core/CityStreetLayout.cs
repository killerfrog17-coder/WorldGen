using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using DelaunatorSharp;

namespace WorldGen.Core
{
    public class CityStreetAdmissionException : InvalidOperationException
    {public CityStreetAdmissionException(string message):base(message){}}
    public sealed class CityStreetCapacityException : CityStreetAdmissionException
    {public CityStreetCapacityException(string message):base(message){}}
    public readonly struct CityStreetGround
    {
        public readonly double ElevationM,WaterDepthM;public readonly bool Available;
        public CityStreetGround(double elevationM,double waterDepthM=-1000,bool available=true){ElevationM=elevationM;WaterDepthM=waterDepthM;Available=available;}
    }
    public sealed class CityStreetParcel
    {
        public long SourceId;public int Slot,Road;public V Offset,Court;public double Heading,WidthM,DepthM,Distance;
        internal V[] Corners;
        internal double Along;
    }
    public enum CityStreetKind { Road,PedestrianPath }
    public sealed class CityStreetRoad
    {
        public int SourceId,FirstSlot=int.MaxValue,AccessParent=-1;public V A,B;public double WidthM,LengthM;public CityStreetKind Kind;
    }
    // Prepared only for an encountered city. Roads and potential street-frontage
    // addresses are deterministic geometry, never global simulated households.
    public sealed class CityStreetLayout
    {
        public const double HalfExtentM=1800;
        public const double RegionHalfExtentM=9600;
        public const double RoadGrade=.25,PedestrianGrade=.55;
        public readonly CityStreetParcel[] Parcels;
        public readonly CityStreetRoad[] Roads;
        public readonly V CentreOffset;
        public readonly int[] ComponentCapacities;
        public readonly int TerrainProbeCount;
        readonly double[] prefixRadius;
        Func<double,double,CityStreetGround> localGround;
        Func<CityStreetParcel,BuildingFootprint> localFootprint;
        readonly Dictionary<int,bool> supportedSlots=new Dictionary<int,bool>(),supportedRoads=new Dictionary<int,bool>();
        readonly object localSupportLock=new object();
        public bool LocalTerrainAdmission=>localGround!=null;
        readonly Dictionary<int,int[]> courts;
        readonly Dictionary<(int,int),List<int>> parcelIndex=new Dictionary<(int,int),List<int>>(),roadIndex=new Dictionary<(int,int),List<int>>();
        const double BucketM=64;
        sealed class Node{public int Id,Index;public V P;public double Distance=double.PositiveInfinity;public Edge Parent;public readonly List<Edge> Edges=new List<Edge>();}
        sealed class Edge{public int Id;public Node A,B;public double Length,Cost,Width;public int Road;public CityStreetKind Kind;public bool Backbone,Local;}
        sealed class Controls
        {
            readonly Dictionary<(double,double),CityStreetGround> exact=new Dictionary<(double,double),CityStreetGround>();
            readonly Func<double,double,CityStreetGround> sample;readonly double cos,sin;readonly CancellationToken token;
            public int ProbeCount=>exact.Count;
            public Controls(Func<double,double,CityStreetGround> sample,double angle,CancellationToken token)
            {this.sample=sample;this.token=token;cos=Math.Cos(angle);sin=Math.Sin(angle);}
            public CityStreetGround Probe(V p)
            {
                var key=(p.X,p.Z);if(exact.TryGetValue(key,out var value))return value;token.ThrowIfCancellationRequested();
                if(exact.Count>=262144)throw new CityStreetCapacityException("City terrain preparation exceeded its 262144 canonical local-probe budget without establishing sufficient safe frontage.");
                value=sample(p.X*cos+p.Z*sin,p.Z*cos-p.X*sin);exact.Add(key,value);return value;
            }
            public bool Fits(V p,double maximum)
            {
                var middle=Probe(p);if(!middle.Available||middle.WaterDepthM>=-.2)return false;
                double x=(Probe(p+new V(10,0,0)).ElevationM-Probe(p-new V(10,0,0)).ElevationM)/20,z=(Probe(p+new V(0,0,10)).ElevationM-Probe(p-new V(0,0,10)).ElevationM)/20;
                return Math.Sqrt(x*x+z*z)<=maximum;
            }
            public bool Footing(V point,V along,V normal,double width,double depth)
            {
                var middle=Probe(point);if(!middle.Available||middle.WaterDepthM>=-.2)return false;
                for(int x=0;x<3;x++)for(int z=0;z<3;z++)
                {
                    var sampleAt=Probe(point+along*((x-1)*width*.5)+normal*((z-1)*depth*.5));
                    if(!sampleAt.Available||sampleAt.WaterDepthM>=-.2||Math.Abs(sampleAt.ElevationM-middle.ElevationM)>1.8)return false;
                }
                return true;
            }
        }

        CityStreetLayout(CityStreetParcel[] parcels,CityStreetRoad[] roads,V centreOffset=default,int[] componentCapacities=null,int terrainProbeCount=0)
        {
            Parcels=parcels;Roads=roads;CentreOffset=centreOffset;ComponentCapacities=componentCapacities??new[]{parcels.Length};TerrainProbeCount=terrainProbeCount;courts=parcels.GroupBy(p=>(int)(p.SourceId/6)).ToDictionary(g=>g.Key,g=>g.Select(p=>p.Slot).ToArray());prefixRadius=new double[parcels.Length];double radius=45;
            for(int i=0;i<parcels.Length;i++){radius=Math.Max(radius,parcels[i].Offset.Length+20);prefixRadius[i]=radius;Put(parcelIndex,parcels[i].Offset.X,parcels[i].Offset.Z,26,i);}
            for(int i=0;i<roads.Length;i++)PutBox(roadIndex,Math.Min(roads[i].A.X,roads[i].B.X)-8,Math.Min(roads[i].A.Z,roads[i].B.Z)-8,Math.Max(roads[i].A.X,roads[i].B.X)+8,Math.Max(roads[i].A.Z,roads[i].B.Z)+8,i);
        }
        static void Put(Dictionary<(int,int),List<int>> index,double x,double z,double radius,int id)=>PutBox(index,x-radius,z-radius,x+radius,z+radius,id);
        static void PutBox(Dictionary<(int,int),List<int>> index,double minX,double minZ,double maxX,double maxZ,int id)
        {for(int x=(int)Math.Floor(minX/BucketM);x<=(int)Math.Floor(maxX/BucketM);x++)for(int z=(int)Math.Floor(minZ/BucketM);z<=(int)Math.Floor(maxZ/BucketM);z++){if(!index.TryGetValue((x,z),out var list))index[(x,z)]=list=new List<int>();list.Add(id);}}
        static IEnumerable<int> Query(Dictionary<(int,int),List<int>> index,V p,double radius)
        {
            var found=new HashSet<int>();
            for(int x=(int)Math.Floor((p.X-radius)/BucketM);x<=(int)Math.Floor((p.X+radius)/BucketM);x++)for(int z=(int)Math.Floor((p.Z-radius)/BucketM);z<=(int)Math.Floor((p.Z+radius)/BucketM);z++)
                if(index.TryGetValue((x,z),out var list))foreach(int id in list)if(found.Add(id))yield return id;
        }
        public CityStreetParcel Parcel(int slot)
        {if(slot<0||slot>=Parcels.Length)throw new ArgumentOutOfRangeException(nameof(slot),"City street frontage capacity is "+Parcels.Length+" slots.");return Parcels[slot];}
        public double Radius(int count)=>count<=0?45:prefixRadius[Math.Min(count,Parcels.Length)-1];
        public int CourtForSlot(int slot)=>(int)(Parcel(slot).SourceId/6);
        public int[] CourtSlots(int court)=>courts[court];
        public V CourtPosition(int court)=>Parcels[courts[court].OrderBy(i=>Parcels[i].SourceId).First()].Court;
        public IEnumerable<int> SlotsNear(V observer,double radius,int count,bool validateGround=true)
        {foreach(int id in Query(parcelIndex,observer,radius).Where(id=>id<count&&(Parcels[id].Offset-observer).Length<=radius).OrderBy(id=>(Parcels[id].Offset-observer).Length).ThenBy(id=>id))if(!validateGround||SupportsSlot(id))yield return id;}
        public IEnumerable<CityStreetRoad> RoadsNear(V observer,double radius,int count)
        {foreach(int id in Query(roadIndex,observer,radius))if(Roads[id].FirstSlot<count&&SegmentDistance(observer,Roads[id].A,Roads[id].B)<=radius)yield return Roads[id];}
        // The street graph is an address skeleton, not a global household
        // census. Validate only the actually requested frontages against the
        // canonical ground. Invalid lots remain empty; they do not relocate
        // the city, renumber neighbouring addresses or spawn homeless actors.
        public bool SupportsSlot(int slot)
        {
            if(localGround==null)return true;
            lock(localSupportLock)if(supportedSlots.TryGetValue(slot,out bool found))return found;
            var p=Parcel(slot);bool fits=Roads[p.Road].AccessParent!=-2&&AccessRoads(slot).All(SupportsRoad);var footprint=localFootprint?.Invoke(p)??BuildingFootprint.Rectangle(p.WidthM,p.DepthM);
            double angle=p.Heading*Math.PI/180,cos=Math.Cos(angle),sin=Math.Sin(angle);var middle=localGround(p.Offset.X,p.Offset.Z);
            fits&=middle.Available&&middle.WaterDepthM<-.2;
            double minX=footprint.Vertices.Min(v=>v.X),maxX=footprint.Vertices.Max(v=>v.X),minZ=footprint.Vertices.Min(v=>v.Z),maxZ=footprint.Vertices.Max(v=>v.Z);
            for(int x=0;x<3&&fits;x++)for(int z=0;z<3;z++)
            {
                double px=minX+(maxX-minX)*x*.5,pz=minZ+(maxZ-minZ)*z*.5;var at=localGround(p.Offset.X+px*cos+pz*sin,p.Offset.Z+pz*cos-px*sin);
                if(!at.Available||at.WaterDepthM>=-.2||Math.Abs(at.ElevationM-middle.ElevationM)>1.8){fits=false;break;}
            }
            lock(localSupportLock)supportedSlots[slot]=fits;return fits;
        }
        public bool SupportsRoad(int road)
        {
            if(localGround==null)return true;
            lock(localSupportLock)if(supportedRoads.TryGetValue(road,out bool found))return found;
            var r=Roads[road];var delta=r.B-r.A;var right=new V(delta.Z,0,-delta.X)*(r.WidthM*.5/r.LengthM);bool valid=true;double previous=0,previousLeft=0,previousRight=0;int steps=Math.Max(8,(int)Math.Ceiling(r.LengthM/8));double step=r.LengthM/steps;
            for(int i=0;i<=steps;i++)
            {
                var p=r.A+delta*(i/(double)steps);var at=localGround(p.X,p.Z);var left=localGround(p.X-right.X,p.Z-right.Z);var edge=localGround(p.X+right.X,p.Z+right.Z);
                // Match the actual eight-metre rendered road pieces. A house
                // must not front a .55-grade hypothetical path while its
                // ordinary road is rejected by the renderer at .3 grade.
                if(!at.Available||!left.Available||!edge.Available||at.WaterDepthM>=-.2||left.WaterDepthM>=-.2||edge.WaterDepthM>=-.2||Math.Abs(edge.ElevationM-left.ElevationM)>r.WidthM*(r.Kind==CityStreetKind.PedestrianPath?PedestrianGrade:RoadGrade)||i>0&&(Math.Abs(at.ElevationM-previous)>step*(r.Kind==CityStreetKind.PedestrianPath?PedestrianGrade:RoadGrade)||Math.Abs(left.ElevationM-previousLeft)>step*(r.Kind==CityStreetKind.PedestrianPath?PedestrianGrade:RoadGrade)||Math.Abs(edge.ElevationM-previousRight)>step*(r.Kind==CityStreetKind.PedestrianPath?PedestrianGrade:RoadGrade))){valid=false;break;}
                previous=at.ElevationM;previousLeft=left.ElevationM;previousRight=edge.ElevationM;
            }
            lock(localSupportLock)supportedRoads[road]=valid;return valid;
        }
        // Retain only the streets serving real occupied frontages and their
        // route to the public centre. Unoccupied expansion plots need no road.
        public IEnumerable<int> AccessRoads(int slot)
        {
            int road=Parcel(slot).Road;
            for(int guard=0;road>=0&&guard<Roads.Length;guard++)
            {yield return road;road=Roads[road].AccessParent;}
        }
        static void SetAccess(CityStreetRoad[] roads,CityStreetParcel[] parcels,Func<int,bool> allowed=null)
        {
            var ids=new Dictionary<(double,double),int>();var nodes=new List<V>();var adjacent=new List<List<int>>();
            int Node(V p){var key=(p.X,p.Z);if(ids.TryGetValue(key,out int id))return id;id=nodes.Count;ids.Add(key,id);nodes.Add(p);adjacent.Add(new List<int>());return id;}
            var a=new int[roads.Length];var b=new int[roads.Length];
            for(int i=0;i<roads.Length;i++){a[i]=Node(roads[i].A);b[i]=Node(roads[i].B);roads[i].AccessParent=-2;roads[i].FirstSlot=int.MaxValue;if(allowed==null||allowed(i)){adjacent[a[i]].Add(i);adjacent[b[i]].Add(i);}}
            if(nodes.Count==0)return;int root=Enumerable.Range(0,nodes.Count).Where(i=>adjacent[i].Count>0).OrderBy(i=>nodes[i].Length).ThenBy(i=>i).First();
            var depth=Enumerable.Repeat(int.MaxValue,nodes.Count).ToArray();var parent=Enumerable.Repeat(-1,nodes.Count).ToArray();var queue=new Queue<int>();depth[root]=0;queue.Enqueue(root);
            while(queue.Count>0){int n=queue.Dequeue();foreach(int r in adjacent[n].OrderBy(i=>roads[i].SourceId)){int other=a[r]==n?b[r]:a[r];if(depth[other]!=int.MaxValue)continue;depth[other]=depth[n]+1;parent[other]=r;queue.Enqueue(other);}}
            for(int i=0;i<roads.Length;i++)if((allowed==null||allowed(i))&&(depth[a[i]]!=int.MaxValue||depth[b[i]]!=int.MaxValue))
            {int from=parent[a[i]]==i?b[i]:parent[b[i]]==i?a[i]:depth[a[i]]<=depth[b[i]]?a[i]:b[i];roads[i].AccessParent=parent[from];}
            foreach(var p in parcels)for(int r=p.Road,guard=0;r>=0&&guard<roads.Length;guard++){roads[r].FirstSlot=Math.Min(roads[r].FirstSlot,p.Slot);r=roads[r].AccessParent;}
        }
        public CityStreetLayout WithLocalTerrain(Func<double,double,CityStreetGround> ground,Func<CityStreetParcel,BuildingFootprint> footprint=null)
            =>new CityStreetLayout(Parcels,Roads,CentreOffset,ComponentCapacities,TerrainProbeCount){localGround=ground,localFootprint=footprint};
        public CityStreetLayout WithCentreOffset(V offset)
            =>new CityStreetLayout(Parcels,Roads,offset,ComponentCapacities,TerrainProbeCount);
        public static (V Position,CityStreetLayout Layout) PrepareOnPlanet(LocalTerrain terrain,long site,V origin,double horizontalScale,CancellationToken token=default,V? savedAnchor=null,V? savedOffset=null)
        {
            double radius=terrain.RadiusM*horizontalScale;var footprint=BuildingFootprint.Rectangle(8,10);
            V Point(V anchor,V offset)
            {
                var east=V.Cross(new V(0,0,1),anchor).Unit;if(east.Length<.1)east=new V(0,1,0);var north=V.Cross(anchor,east).Unit;
                double length=offset.Length;return length<1e-8?anchor:(anchor*Math.Cos(length/radius)+(east*offset.X+north*offset.Z)*(Math.Sin(length/radius)/length)).Unit;
            }
            CityStreetGround Ground(LocalTerrain.LocalTerrainPatch patch,V point)
            {
                token.ThrowIfCancellationRequested();var g=patch.Geometry(point);double depth=double.IsNaN(g.WaterSurfaceM)||g.WaterMaskM<0?-1000:g.WaterSurfaceM-g.ElevationM;
                return new CityStreetGround(g.ElevationM,depth);
            }
            var region=terrain.Patch(origin,6500/horizontalScale);
            var layout=PrepareFoundingNeighbourhood(terrain.SourceSeed,site,(x,z)=>Ground(region,Point(origin,new V(x,0,z))),token,p=>footprint);
            var expected=Point(origin,layout.CentreOffset);
            if(savedAnchor.HasValue&&(HumanLocalLife.Angle(savedAnchor.Value,expected)*radius>.01||savedOffset.HasValue&&(savedOffset.Value-layout.CentreOffset).Length>1e-7))throw new CityStreetAdmissionException("Saved city founding coordinates do not match this terrain/planning version.");
            V selected=savedAnchor??expected;if(savedOffset.HasValue)layout=layout.WithCentreOffset(savedOffset.Value);
            layout=layout.WithGeographicFrame(origin,selected,radius);var local=terrain.Patch(selected,3000/horizontalScale);
            return(selected,layout.WithLocalTerrain((x,z)=>Ground(local,Point(selected,new V(x,0,z))),p=>footprint));
        }
        // Select an initial supported neighbourhood once, independently of the
        // current population and observer. A whole city's eventual terrain
        // capacity must never gate its first visible street.
        public static CityStreetLayout PrepareFoundingNeighbourhood(int seed,long site,Func<double,double,CityStreetGround> ground,CancellationToken token=default,Func<CityStreetParcel,BuildingFootprint> occupiedFootprint=null)
        {
            int probes=0;CityStreetGround Probe(double x,double z){token.ThrowIfCancellationRequested();probes++;return ground(x,z);}
            string initialFailure;
            try{return PrepareNeighbourhood(seed,site,Probe,token,occupiedFootprint);}
            catch(CityStreetAdmissionException failure){initialFailure=failure.Message;}
            var reasons=new List<string>();
            // Only a failed first foundation needs the existing regional
            // shortlist. Keep every candidate's complete local graph inside
            // the already requested6.5km region; do not survey city capacity.
            foreach(var candidate in RankedRegionalCandidates(Probe,3,1200,4400,founding:true).Where(c=>c.Offset.Length>0).Take(3))
            {
                try
                {
                    var layout=PrepareNeighbourhood(seed,site,(x,z)=>Probe(x+candidate.Offset.X,z+candidate.Offset.Z),token,occupiedFootprint);
                    return new CityStreetLayout(layout.Parcels,layout.Roads,layout.CentreOffset+candidate.Offset,layout.ComponentCapacities,probes){localGround=layout.localGround,localFootprint=layout.localFootprint};
                }
                catch(CityStreetAdmissionException failure){reasons.Add(candidate.Id+":"+failure.Message);}
            }
            throw new CityStreetAdmissionException("No supported initial city neighbourhood in the bounded founding region; initial="+initialFailure+"; alternatives="+string.Join("; ",reasons)+"; terrainProbes="+probes+".");
        }
        public static CityStreetLayout PrepareNeighbourhood(int seed,long site,Func<double,double,CityStreetGround> ground,CancellationToken token=default,Func<CityStreetParcel,BuildingFootprint> occupiedFootprint=null)
        {
            int probes=0;var exact=new Dictionary<(double,double),CityStreetGround>();
            CityStreetGround Probe(double x,double z){token.ThrowIfCancellationRequested();if(exact.TryGetValue((x,z),out var found))return found;probes++;return exact[(x,z)]=ground(x,z);}
            Func<double,double,CityStreetGround> squareGround=Probe;bool Square(V p)=>FoundingSquare(squareGround,p);
            // Flat neighbourhoods keep the cheap ordinary address plan. On
            // hills, do not hunt for a lucky translation of flat roads: guide
            // the existing terrain-adaptive graph with deterministic controls.
            if(Square(new V()))
            {
                var flat=Prepare(seed,site,(x,z)=>new CityStreetGround(100),token,48,occupiedFootprint).WithLocalTerrain(Probe,occupiedFootprint);
                if(flat.SupportsSlot(0)&&flat.Parcels.Take(48).Where(p=>flat.SupportsSlot(p.Slot)).Take(12).Count()>=12)return new CityStreetLayout(flat.Parcels,flat.Roads,new V(),flat.ComponentCapacities,probes){localGround=Probe,localFootprint=occupiedFootprint};
            }
            var controls=new Dictionary<(int,int,int),CityStreetGround>();
            CityStreetGround Grid(int step,double x,double z)
            {
                int ix=(int)Math.Floor(x/step),iz=(int)Math.Floor(z/step);double tx=x/step-ix,tz=z/step-iz;double height=0;bool available=true,wet=false;
                for(int dx=0;dx<2;dx++)for(int dz=0;dz<2;dz++)
                {
                    var key=(step,ix+dx,iz+dz);if(!controls.TryGetValue(key,out var q))controls[key]=q=Probe((ix+dx)*step,(iz+dz)*step);
                    double w=(dx==0?1-tx:tx)*(dz==0?1-tz:tz);height+=q.ElevationM*w;if(w>1e-12){available&=q.Available;wet|=q.WaterDepthM>=-.2;}
                }
                return new CityStreetGround(height,wet?1:-1000,available);
            }
            CityStreetGround Guide(double x,double z)
            {
                double fine=D.Clamp((400-Math.Max(Math.Abs(x),Math.Abs(z)))/120);var coarse=Grid(96,x,z);if(fine<=0)return coarse;var near=Grid(16,x,z);if(fine>=1)return near;
                fine=fine*fine*(3-2*fine);return new CityStreetGround(coarse.ElevationM+(near.ElevationM-coarse.ElevationM)*fine,coarse.WaterDepthM>=-.2||near.WaterDepthM>=-.2?1:-1000,coarse.Available&&near.Available);
            }
            // The guide chooses street topology; its apparent square is not
            // published. Find an actual connected local street component and
            // a canonical square serving twelve supported houses below.
            var guided=Prepare(seed,site,Guide,token,12,occupiedFootprint,preferNearOrigin:true,canonicalPublicCentre:true);var offset=guided.CentreOffset;
            CityStreetGround Local(double x,double z)=>Probe(x+offset.X,z+offset.Z);
            var admitted=guided.WithLocalTerrain(Local,occupiedFootprint);
            var nodeAt=new Dictionary<(double,double),int>();var positions=new List<V>();var parents=new List<int>();var roadNodes=new Dictionary<int,(int A,int B)>();
            int Node(V point){var key=(point.X,point.Z);if(nodeAt.TryGetValue(key,out int n))return n;n=positions.Count;nodeAt[key]=n;positions.Add(point);parents.Add(n);return n;}
            int Find(int n){while(parents[n]!=n){parents[n]=parents[parents[n]];n=parents[n];}return n;}
            for(int i=0;i<guided.Roads.Length;i++)
            {
                var road=guided.Roads[i];if(SegmentDistance(new V(),road.A,road.B)>900||!admitted.SupportsRoad(i))continue;
                int a=Node(road.A),b=Node(road.B);roadNodes[i]=(a,b);int rootA=Find(a),rootB=Find(b);if(rootA!=rootB)parents[rootB]=rootA;
            }
            V? centre=null;int[] centralSlots=null;int best=0,canonicalSquares=0;
            foreach(int n in Enumerable.Range(0,positions.Count).Where(i=>positions[i].Length<800).OrderBy(i=>(positions[i]+offset).Length).ThenBy(i=>i))
            {
                var at=positions[n];if(!Square(at+offset))continue;canonicalSquares++;int component=Find(n);
                var nearby=admitted.SlotsNear(at,220,int.MaxValue,false).Where(i=>(guided.Parcel(i).Offset-at).Length>=24&&roadNodes.TryGetValue(guided.Parcel(i).Road,out var road)&&Find(road.A)==component&&admitted.SupportsSlot(i)).Take(12).ToArray();
                best=Math.Max(best,nearby.Length);if(nearby.Length<12)continue;centre=at;centralSlots=nearby;break;
            }
            if(!centre.HasValue)throw new CityStreetAdmissionException("Terrain-guided founding neighbourhood lacks twelve canonical connected frontages within220m; best="+best+" canonicalSquares="+canonicalSquares+" testedRoads="+roadNodes.Count+" terrainProbes="+probes+".");
            var shift=centre.Value;var first=centralSlots.Select(i=>guided.Parcel(i).SourceId).ToHashSet();
            // Source addresses survive the canonical founding selection. A
            // civic household and its first neighbours occupy supported lots;
            // potential outlying lots are still checked only when requested.
            var parcels=guided.Parcels.Where(p=>(p.Offset-shift).Length>=24).OrderBy(p=>first.Contains(p.SourceId)?0:1).ThenBy(p=>(p.Offset-shift).Length).ThenBy(p=>p.SourceId)
                .Select((p,i)=>new CityStreetParcel{SourceId=p.SourceId,Slot=i,Road=p.Road,Offset=p.Offset-shift,Court=p.Court-shift,Heading=p.Heading,WidthM=p.WidthM,DepthM=p.DepthM,Distance=(p.Offset-shift).Length,Along=p.Along,Corners=p.Corners.Select(q=>q-shift).ToArray()}).ToArray();
            var roads=guided.Roads.Select(r=>new CityStreetRoad{SourceId=r.SourceId,FirstSlot=r.FirstSlot,A=r.A-shift,B=r.B-shift,WidthM=r.WidthM,LengthM=r.LengthM,Kind=r.Kind}).ToArray();
            SetAccess(roads,parcels,i=>SegmentDistance(new V(),guided.Roads[i].A,guided.Roads[i].B)>900||roadNodes.ContainsKey(i));
            CityStreetGround Final(double x,double z)=>Probe(x+offset.X+shift.X,z+offset.Z+shift.Z);
            return new CityStreetLayout(parcels,roads,offset+shift,guided.ComponentCapacities,probes){localGround=Final,localFootprint=occupiedFootprint};
        }
        public CityStreetLayout WithGeographicFrame(V planningOrigin,V publicOrigin,double playedRadius)
        {
            V East(V at){var e=V.Cross(new V(0,0,1),at).Unit;return e.Length<.1?new V(0,1,0):e;}
            var oldEast=East(planningOrigin);var oldNorth=V.Cross(planningOrigin,oldEast).Unit;var east=East(publicOrigin);var north=V.Cross(publicOrigin,east).Unit;
            double Dot(V a,V b)=>a.X*b.X+a.Y*b.Y+a.Z*b.Z;
            V Map(V relative)
            {
                var p=relative+CentreOffset;double distance=p.Length;var world=distance<1e-8?planningOrigin:(planningOrigin*Math.Cos(distance/playedRadius)+(oldEast*p.X+oldNorth*p.Z)*(Math.Sin(distance/playedRadius)/distance)).Unit;
                double x=Dot(world,east),z=Dot(world,north),r=Math.Sqrt(x*x+z*z);if(r<1e-14)return new V();double scale=Math.Atan2(r,Dot(world,publicOrigin))*playedRadius/r;return new V(x*scale,0,z*scale);
            }
            var parcels=Parcels.Select(p=>
            {
                var at=Map(p.Offset);double angle=p.Heading*Math.PI/180;var front=Map(p.Offset+new V(Math.Sin(angle),0,Math.Cos(angle)));var direction=front-at;
                return new CityStreetParcel{SourceId=p.SourceId,Slot=p.Slot,Road=p.Road,Offset=at,Court=Map(p.Court),Heading=Math.Atan2(direction.X,direction.Z)*180/Math.PI,WidthM=p.WidthM,DepthM=p.DepthM,Distance=p.Distance,Along=p.Along,Corners=p.Corners.Select(Map).ToArray()};
            }).ToArray();
            var roads=Roads.Select(r=>new CityStreetRoad{SourceId=r.SourceId,FirstSlot=r.FirstSlot,AccessParent=r.AccessParent,A=Map(r.A),B=Map(r.B),LengthM=r.LengthM,WidthM=r.WidthM,Kind=r.Kind}).ToArray();
            return new CityStreetLayout(parcels,roads,CentreOffset,ComponentCapacities,TerrainProbeCount);
        }
        public static double SegmentDistance(V p,V a,V b)
        {var d=b-a;double t=D.Clamp(((p.X-a.X)*d.X+(p.Z-a.Z)*d.Z)/(d.X*d.X+d.Z*d.Z));return(p-a-d*t).Length;}
        static bool Overlap(V[] a,V[] b)
        {
            foreach(var poly in new[]{a,b})for(int i=0;i<4;i++)
            {
                var edge=poly[(i+1)%4]-poly[i];double x=edge.Z,z=-edge.X,amin=double.PositiveInfinity,amax=double.NegativeInfinity,bmin=amin,bmax=amax;
                foreach(var p in a){double q=p.X*x+p.Z*z;amin=Math.Min(amin,q);amax=Math.Max(amax,q);}foreach(var p in b){double q=p.X*x+p.Z*z;bmin=Math.Min(bmin,q);bmax=Math.Max(bmax,q);}if(amax<bmin||bmax<amin)return false;
            }
            return true;
        }
        // Survey only an encountered city's source region. A fixed ranked set
        // keeps work bounded; a saved public centre reconstructs its original
        // candidate even if the regional population has since changed.
        // Unvisited siting can change with population. Visited streets cannot
        // move: growth beyond that candidate's real capacity needs a future
        // expansion feature, rather than silently dropping households.
        public static CityStreetLayout PrepareRegional(int seed,long site,Func<double,double,CityStreetGround> ground,CancellationToken token=default,int requiredSlots=48,Func<CityStreetParcel,BuildingFootprint> occupiedFootprint=null,Func<V,bool> publicCentreAvailable=null,Func<V,bool> savedCentreMatches=null)
        {
            int probes=0;CityStreetGround Probe(double x,double z){token.ThrowIfCancellationRequested();probes++;return ground(x,z);}
            int best=0,tried=0;var reasons=new List<string>();
            foreach(var candidate in RankedRegionalCandidates(Probe,4,2400).Take(3))
            {
                tried++;CityStreetLayout layout;
                try{layout=Prepare(seed,site,(x,z)=>Probe(x+candidate.Offset.X,z+candidate.Offset.Z),token,48,occupiedFootprint,publicCentreAvailable==null?null:(Func<V,bool>)(p=>publicCentreAvailable(p+candidate.Offset)));}
                catch(CityStreetCapacityException failure){reasons.Add(candidate.Id+":"+failure.Message);continue;}
                var centre=layout.CentreOffset+candidate.Offset;best=Math.Max(best,layout.Parcels.Length);reasons.Add("candidate="+candidate.Id+" surveyFootings="+candidate.Score+" slots="+layout.Parcels.Length);
                if(savedCentreMatches!=null&&!savedCentreMatches(centre))continue;
                if(layout.Parcels.Length<Math.Max(48,requiredSlots))
                {if(savedCentreMatches!=null)throw new CityStreetCapacityException("Saved city planning area supports "+layout.Parcels.Length+" households; current population needs "+requiredSlots+". Existing streets cannot move to another valley.");continue;}
                return new CityStreetLayout(layout.Parcels,layout.Roads,centre,layout.ComponentCapacities,probes);
            }
            throw new CityStreetCapacityException("Regional city survey found no "+(savedCentreMatches!=null?"matching saved public centre with ":"")+requiredSlots+"-household planning area in its source region; tried="+tried+" best="+best+" terrainProbes="+probes+". "+string.Join("; ",reasons));
        }
        static bool FoundingSquare(Func<double,double,CityStreetGround> ground,V p)
        {
            var middle=ground(p.X,p.Z);if(!middle.Available||middle.WaterDepthM>=-.2)return false;
            for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++){var at=ground(p.X+x*11,p.Z+z*11);if(!at.Available||at.WaterDepthM>=-.2||Math.Abs(at.ElevationM-middle.ElevationM)>2.7)return false;}
            // An assembly square alone is insufficient: retain the same
            // canonical civic-building footing envelope as local admission.
            for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++){var at=ground(p.X+x*5,p.Z+z*8);if(!at.Available||at.WaterDepthM>=-.2||Math.Abs(at.ElevationM-middle.ElevationM)>1.8)return false;}return true;
        }
        static (int Id,V Offset,int Score)[] RankedRegionalCandidates(Func<double,double,CityStreetGround> Probe,int rings,double step,double maximumRadius=double.PositiveInfinity,bool founding=false)
        {
            var candidates=new List<(int Id,V Offset,int Score)>();
            for(int z=-rings;z<=rings;z++)for(int x=-rings;x<=rings;x++)
            {
                var offset=new V(x*step,0,z*step);if(offset.Length>maximumRadius||!Probe(offset.X,offset.Z).Available)continue;int score=0;
                for(int iz=-2;iz<=2;iz++)for(int ix=-2;ix<=2;ix++)
                {
                    double px=offset.X+ix*500,pz=offset.Z+iz*500;var middle=Probe(px,pz);if(!middle.Available||middle.WaterDepthM>=-.2)continue;
                    var left=Probe(px-5,pz);var right=Probe(px+5,pz);var down=Probe(px,pz-5);var up=Probe(px,pz+5);
                    if(!left.Available||!right.Available||!down.Available||!up.Available)continue;
                    double gx=(right.ElevationM-left.ElevationM)/10,gz=(up.ElevationM-down.ElevationM)/10;if(Math.Sqrt(gx*gx+gz*gz)<.18)score++;
                }
                candidates.Add(((z+rings)*(rings*2+1)+x+rings,offset,score));
            }
            // A broad slope score only shortlists terrain. Rank the shortlist
            // with actual small-house footings, so steep-looking but supported
            // terrain is not confused with an unusable cliff or boundary.
            var refined=new List<(int Id,V Offset,int Score)>();
            foreach(var candidate in candidates.OrderByDescending(c=>c.Score).ThenBy(c=>c.Offset.Length).ThenBy(c=>c.Id).Take(8))
            {
                int score=0;V? square=null;double squareDistance=double.PositiveInfinity;
                for(int z=-4;z<=4;z++)for(int x=-4;x<=4;x++)
                {
                    double px=candidate.Offset.X+x*200,pz=candidate.Offset.Z+z*200;var middle=Probe(px,pz);if(!middle.Available||middle.WaterDepthM>=-.2)continue;bool fits=true;
                    for(int ix=-1;ix<=1&&fits;ix++)for(int iz=-1;iz<=1;iz++)
                    {var at=Probe(px+ix*4,pz+iz*5);if(!at.Available||at.WaterDepthM>=-.2||Math.Abs(at.ElevationM-middle.ElevationM)>1.8){fits=false;break;}}
                    if(fits)
                    {
                        score++;
                        if(founding)
                        {
                            var point=new V(px,0,pz);double distance=(point-candidate.Offset).Length;
                            if(point.Length<=maximumRadius&&distance<squareDistance&&FoundingSquare(Probe,point)){square=point;squareDistance=distance;}
                        }
                    }
                }
                if(!founding||square.HasValue)refined.Add((candidate.Id,square??candidate.Offset,score));
            }
            var ranked=refined.OrderByDescending(c=>c.Score).ThenBy(c=>c.Offset.Length).ThenBy(c=>c.Id);
            return founding?ranked.GroupBy(c=>(c.Offset.X,c.Offset.Z)).Select(g=>g.First()).ToArray():ranked.ToArray();
        }
        public static CityStreetLayout Prepare(int seed,long site,Func<double,double,CityStreetGround> ground,CancellationToken token=default,int requiredSlots=48,Func<CityStreetParcel,BuildingFootprint> occupiedFootprint=null,Func<V,bool> publicCentreAvailable=null,bool preferNearOrigin=false,bool canonicalPublicCentre=false)
        {
            int key=unchecked((int)site^(int)(site>>32));double angle=Rng.Value(seed,"city-streets",key)*Math.PI*2,cos=Math.Cos(angle),sin=Math.Sin(angle);var controls=new Controls(ground,angle,token);
            V Rotate(V p)=>new V(p.X*cos+p.Z*sin,0,p.Z*cos-p.X*sin);
            double Draw(string stream,int id)=>Rng.Value(seed,stream,unchecked(key^id*7919));
            var nodes=new List<Node>();
            for(int z=0;z<25;z++)for(int x=0;x<25;x++)
            {
                int id=z*25+x;var p=new V((x-12)*80+(Draw("city-node-x",id)-.5)*30,0,(z-12)*80+(Draw("city-node-z",id)-.5)*30);if(x==12&&z==12)p=new V();
                if(id!=312&&Math.Abs(p.X)<250&&Math.Abs(p.Z)<250)continue;
                if(!controls.Fits(p,PedestrianGrade))continue;nodes.Add(new Node{Id=id,Index=nodes.Count,P=p});
            }
            for(int z=0;z<13;z++)for(int x=0;x<13;x++)
            {
                if(x==6&&z==6)continue;int id=625+z*13+x;var p=new V((x-6)*36+(Draw("city-node-x",id)-.5)*7,0,(z-6)*36+(Draw("city-node-z",id)-.5)*7);
                if(!controls.Fits(p,PedestrianGrade))continue;nodes.Add(new Node{Id=id,Index=nodes.Count,P=p});
            }
            if(nodes.Count<3)throw new CityStreetCapacityException("City planning area has fewer than three dry/slope-admitted street nodes ("+nodes.Count+").");
            var delaunay=new Delaunator(nodes.Select(n=>(IPoint)new Point(n.P.X,n.P.Z)).ToArray());var candidates=new Dictionary<int,Edge>();
            for(int i=0;i<delaunay.Triangles.Length;i++)
            {
                int ia=delaunay.Triangles[i],ib=delaunay.Triangles[i%3==2?i-2:i+1];var a=nodes[ia];var b=nodes[ib];int id=Math.Min(a.Id,b.Id)*1024+Math.Max(a.Id,b.Id);if(candidates.ContainsKey(id))continue;
                double length=(a.P-b.P).Length;if(length>280||length<12)continue;bool clear=true,local=true;
                foreach(var n in nodes)if(n!=a&&n!=b&&Math.Max((n.P-a.P).Length,(n.P-b.P).Length)<length-.001){local=false;break;}
                double slope=0;var direction=(b.P-a.P)/length;var across=new V(-direction.Z,0,direction.X);var elevations=new double[9];var crossGrades=new double[9];
                for(int probe=0;probe<=8;probe++)
                {
                    var p=a.P+(b.P-a.P)*(probe/8d);var middle=controls.Probe(p);var left=controls.Probe(p-across*2.8);var right=controls.Probe(p+across*2.8);
                    if(!middle.Available||!left.Available||!right.Available||middle.WaterDepthM>=-.2||left.WaterDepthM>=-.2||right.WaterDepthM>=-.2){clear=false;break;}
                    elevations[probe]=middle.ElevationM;crossGrades[probe]=Math.Abs(right.ElevationM-left.ElevationM)/5.6;
                }
                if(!clear)continue;
                for(int probe=0;probe<=8;probe++)
                {
                    double grade=0;if(probe>0)grade=Math.Max(grade,Math.Abs(elevations[probe]-elevations[probe-1])/(length/8));if(probe<8)grade=Math.Max(grade,Math.Abs(elevations[probe+1]-elevations[probe])/(length/8));
                    grade=Math.Sqrt(grade*grade+crossGrades[probe]*crossGrades[probe]);if(grade>PedestrianGrade){clear=false;break;}slope=Math.Max(slope,grade);
                }
                if(!clear)continue;var kind=slope>RoadGrade?CityStreetKind.PedestrianPath:CityStreetKind.Road;
                var edge=new Edge{Id=id,A=a,B=b,Length=length,Cost=length*(1+slope*7)*(kind==CityStreetKind.PedestrianPath?1.5:1),Kind=kind,Local=local};candidates.Add(id,edge);a.Edges.Add(edge);b.Edges.Add(edge);
            }
            var parents=Enumerable.Range(0,nodes.Count).ToArray();
            int Find(int at){while(parents[at]!=at){parents[at]=parents[parents[at]];at=parents[at];}return at;}
            // A minimum-cost street backbone is independent of the eventual
            // public centre, so relocation never changes road widths or plots.
            foreach(var e in candidates.Values.OrderBy(e=>e.Cost).ThenBy(e=>e.Id))
            {int a=Find(e.A.Index),b=Find(e.B.Index);e.Backbone=a!=b;e.Width=e.Kind==CityStreetKind.PedestrianPath?1.6:e.Backbone?4.4:3.0;if(a!=b)parents[b]=a;}
            // Spatial shortcuts may be removed only after retaining the actual
            // terrain-safe spanning forest. A shorter hypothetical link that
            // crosses a cliff cannot stand in for a real safe connection.
            var edges=candidates.Values.Where(e=>e.Backbone||e.Local).OrderBy(e=>e.Id).ToArray();foreach(var n in nodes)n.Edges.Clear();foreach(var e in edges){e.A.Edges.Add(e);e.B.Edges.Add(e);}var roadBuckets=new Dictionary<(int,int),List<int>>();
            for(int i=0;i<edges.Length;i++)
            {
                var e=edges[i];e.Road=i;
                PutBox(roadBuckets,Math.Min(e.A.P.X,e.B.P.X)-35,Math.Min(e.A.P.Z,e.B.P.Z)-35,Math.Max(e.A.P.X,e.B.P.X)+35,Math.Max(e.A.P.Z,e.B.P.Z)+35,i);
            }
            var proposals=new List<CityStreetParcel>();
            foreach(var e in edges)
            {
                var along=(e.B.P-e.A.P)/e.Length;var normal=new V(-along.Z,0,along.X);int slots=Math.Max(0,(int)Math.Floor((e.Length-12)/9.3));
                for(int frontage=0;frontage<slots;frontage++)foreach(int side in new[]{-1,1})
                {
                    long id=(long)e.Id*1024+frontage*2+(side==1?1:0);int draw=unchecked((int)id^(int)(id>>32));double w=7.4+Draw("city-parcel-width",draw)*1.6,d=(e.A.P.Length<300&&e.B.P.Length<300?10:14)+Draw("city-parcel-depth",draw)*4;
                    // A long plot can hold a rear garden without pushing its house into
                    // the middle of that garden. The dwelling fronts its actual lane.
                    double t=(6+(frontage+.5)*(e.Length-12)/Math.Max(1,slots))/e.Length;var streetFront=e.A.P+(e.B.P-e.A.P)*t;
                    var lotCentre=streetFront+normal*(side*(e.Width*.5+d*.5+.6));var point=streetFront+normal*(side*(e.Width*.5+5.8));
                    var corners=new[]{lotCentre-along*w*.5-normal*d*.5,lotCentre+along*w*.5-normal*d*.5,lotCentre+along*w*.5+normal*d*.5,lotCentre-along*w*.5+normal*d*.5};
                    var parcel=new CityStreetParcel{SourceId=id,Road=e.Road,Offset=point,WidthM=w,DepthM=d,Heading=Math.Atan2(-side*normal.X,-side*normal.Z)*180/Math.PI+angle*180/Math.PI,Along=t};
                    bool clear=true;
                    foreach(int road in Query(roadBuckets,point,32))
                    {var other=edges[road];if(other==e)continue;if(corners.Concat(new[]{point}).Any(p=>SegmentDistance(p,other.A.P,other.B.P)<other.Width*.5+2)){clear=false;break;}}
                    if(!clear)continue;var court=e.A.P+(e.B.P-e.A.P)*t;
                    parcel.Court=court;parcel.Corners=corners;proposals.Add(parcel);
                }
            }
            var accepted=new List<CityStreetParcel>();var plotBuckets=new Dictionary<(int,int),List<int>>();
            foreach(var p in proposals.OrderBy(p=>Draw("city-parcel-priority",unchecked((int)p.SourceId))))
            {
                token.ThrowIfCancellationRequested();if(Query(plotBuckets,p.Offset,26).Any(i=>Overlap(p.Corners,accepted[i].Corners)))continue;
                var occupied=occupiedFootprint?.Invoke(p);double footingWidth=occupied==null?p.WidthM:occupied.Vertices.Max(v=>v.X)-occupied.Vertices.Min(v=>v.X),footingDepth=occupied==null?p.DepthM:occupied.Vertices.Max(v=>v.Z)-occupied.Vertices.Min(v=>v.Z);
                double heading=p.Heading*Math.PI/180-angle;var normal=new V(Math.Sin(heading),0,Math.Cos(heading));var along=new V(Math.Cos(heading),0,-Math.Sin(heading));
                if(!controls.Footing(p.Offset,along,normal,footingWidth,footingDepth))continue;int index=accepted.Count;accepted.Add(p);Put(plotBuckets,p.Offset.X,p.Offset.Z,26,index);
            }
            var components=accepted.GroupBy(p=>Find(edges[p.Road].A.Index)).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Min(p=>p.SourceId)).ToArray();
            var capacities=components.Select(g=>g.Count()).ToArray();Node publicCentre=null;CityStreetParcel[] chosen=Array.Empty<CityStreetParcel>();int chosenComponent=-1;double chosenCentrality=double.PositiveInfinity;int guideSquareCount=0,actualSquareCount=0;
            foreach(var component in components)
            {
                if(!preferNearOrigin&&component.Count()<chosen.Length)break;var members=nodes.Where(n=>Find(n.Index)==component.Key).ToArray();var centre=preferNearOrigin?new V():new V(members.Average(n=>n.P.X),0,members.Average(n=>n.P.Z));
                // Failed water-edge squares do not consume the supported-
                // square shortlist. The already bounded graph is the scan
                // limit; ordinary flat centres still stop after sixteen.
                int supportedCandidates=0;
                foreach(var n in members.OrderBy(n=>(n.P-centre).Length).ThenBy(n=>n.Id))
                {
                    var middle=controls.Probe(n.P);if(!middle.Available||middle.WaterDepthM>=-.2)continue;bool valid=true;
                    for(int x=-1;!canonicalPublicCentre&&x<=1&&valid;x++)for(int z=-1;z<=1;z++)
                    {
                        // The public-square survey is aligned to the native
                        // world chart; transform its actual22m footing samples.
                        var q=n.P+new V(x*11*cos-z*11*sin,0,z*11*cos+x*11*sin);var groundAt=controls.Probe(q);
                        if(!groundAt.Available||groundAt.WaterDepthM>=-.2||Math.Abs(groundAt.ElevationM-middle.ElevationM)>2.7){valid=false;break;}
                    }
                    if(!valid)continue;guideSquareCount++;if(publicCentreAvailable!=null&&!publicCentreAvailable(Rotate(n.P)))continue;actualSquareCount++;
                    var available=component.Where(p=>(p.Offset-n.P).Length>=24).ToArray();double centrality=(n.P-centre).Length;
                    if(preferNearOrigin?available.Length>=Math.Max(12,requiredSlots)&&(centrality<chosenCentrality||centrality==chosenCentrality&&(publicCentre==null||n.Id<publicCentre.Id)):available.Length>chosen.Length||available.Length==chosen.Length&&(centrality<chosenCentrality||centrality==chosenCentrality&&(publicCentre==null||n.Id<publicCentre.Id)))
                    {chosen=available;publicCentre=n;chosenComponent=component.Key;chosenCentrality=centrality;}
                    if(++supportedCandidates>=(preferNearOrigin?64:16))break;
                }
            }
            if(publicCentre==null||chosen.Length<Math.Max(12,requiredSlots))
                throw new CityStreetCapacityException("City planning area cannot support "+Math.Max(12,requiredSlots)+" households in a terrain-connected component with a safe public square; best="+chosen.Length+" safe component frontages=["+string.Join(",",capacities)+"] admittedNodes="+nodes.Count+" roads="+edges.Count(e=>e.Kind==CityStreetKind.Road)+" paths="+edges.Count(e=>e.Kind==CityStreetKind.PedestrianPath)+" terrainProbes="+controls.ProbeCount+" guideSquares="+guideSquareCount+" canonicalSquares="+actualSquareCount+".");
            publicCentre.Distance=0;var visited=new bool[nodes.Count];
            for(int step=0;step<nodes.Count;step++)
            {
                token.ThrowIfCancellationRequested();Node next=null;foreach(var n in nodes)if(!visited[n.Index]&&!double.IsInfinity(n.Distance)&&(next==null||n.Distance<next.Distance))next=n;if(next==null)break;visited[next.Index]=true;
                foreach(var edge in next.Edges){var other=edge.A==next?edge.B:edge.A;double distance=next.Distance+edge.Cost;if(distance<other.Distance){other.Distance=distance;other.Parent=edge;}}
            }
            var selectedEdges=edges.Where(e=>Find(e.A.Index)==chosenComponent).ToArray();var roadMap=selectedEdges.Select((e,i)=>(Old:e.Road,New:i)).ToDictionary(p=>p.Old,p=>p.New);var roads=new CityStreetRoad[selectedEdges.Length];
            for(int i=0;i<selectedEdges.Length;i++)
            {var e=selectedEdges[i];roads[i]=new CityStreetRoad{SourceId=e.Id,A=Rotate(e.A.P-publicCentre.P),B=Rotate(e.B.P-publicCentre.P),WidthM=e.Width,LengthM=e.Length,Kind=e.Kind};e.Road=i;}
            foreach(var p in chosen){var e=edges[p.Road];p.Distance=Math.Min(e.A.Distance+e.Cost*p.Along,e.B.Distance+e.Cost*(1-p.Along));p.Road=roadMap[p.Road];}
            var parcels=chosen.OrderBy(p=>p.Distance).ThenBy(p=>p.SourceId).ToArray();var active=Enumerable.Repeat(int.MaxValue,nodes.Count).ToArray();
            for(int i=0;i<parcels.Length;i++)
            {var p=parcels[i];p.Slot=i;roads[p.Road].FirstSlot=Math.Min(roads[p.Road].FirstSlot,i);var e=selectedEdges[p.Road];active[e.A.Index]=Math.Min(active[e.A.Index],i);active[e.B.Index]=Math.Min(active[e.B.Index],i);p.Offset=Rotate(p.Offset-publicCentre.P);p.Court=Rotate(p.Court-publicCentre.P);p.Corners=p.Corners.Select(q=>Rotate(q-publicCentre.P)).ToArray();}
            foreach(var n in nodes.OrderByDescending(n=>n.Distance))if(n.Parent!=null&&active[n.Index]<int.MaxValue)
            {var e=n.Parent;roads[e.Road].FirstSlot=Math.Min(roads[e.Road].FirstSlot,active[n.Index]);var parent=e.A==n?e.B:e.A;active[parent.Index]=Math.Min(active[parent.Index],active[n.Index]);}
            SetAccess(roads,parcels);
            return new CityStreetLayout(parcels,roads,Rotate(publicCentre.P),capacities,controls.ProbeCount);
        }
    }
}
