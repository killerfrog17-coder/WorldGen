using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    const float SnowShelterSpacing=.35f;
    const int SnowShelterTileVertexLimit=16000,SnowShelterTotalVertexLimit=64000,SnowShelterTriangleLimit=65536;
    sealed class SnowGroundMesh
    {
        public Tile Tile;public MeshFilter Filter;public Mesh Base,Refined;
        public ulong Stamp,EdgeStamp;public long Bytes;public int Added;
    }
    sealed class SnowGroundResult
    {
        public TerrainVertex[] Vertices;public int[] Indices;public int Added;public bool Limited;public double Milliseconds;
    }
    readonly Dictionary<Tile,SnowGroundMesh> snowGroundMeshes=new Dictionary<Tile,SnowGroundMesh>();
    readonly List<Tile> snowGroundRemove=new List<Tile>();
    Task<SnowGroundResult> snowGroundTask;SnowGroundMesh snowGroundPending;
    ulong snowGroundPendingStamp,snowGroundPendingEdges;object snowGroundPendingFrame;
    bool snowGroundDirty=true;double nextSnowGroundCheck;
    public bool SnowShelterGeometryReady=>snowGroundTask==null&&!snowGroundDirty&&!SnowShelterGeometryLimited;
    public bool SnowShelterGeometryLimited {get;private set;}
    public int SnowShelterGeometryAddedVertices {get;private set;}
    public double SnowShelterGeometryLastBuildMs {get;private set;}

    void UpdateSnowShelterGeometry()
    {
        bool needed=snowShelterCount>0&&WeatherVideoOptions.Current.SurfaceWeather&&RetainedWeatherSurface.SnowDepthM>.001;
        if(snowGroundTask!=null&&snowGroundTask.IsCompleted)
        {
            var task=snowGroundTask;var pending=snowGroundPending;snowGroundTask=null;snowGroundPending=null;
            if(task.IsFaulted){UnityEngine.Debug.LogException(task.Exception.GetBaseException());SnowShelterGeometryLimited=true;}
            else if(needed&&task.IsCompletedSuccessfully&&ReferenceEquals(frame,snowGroundPendingFrame)&&snowShelterStamp==snowGroundPendingStamp&&
                pending.Tile.Root!=null&&pending.Tile.ResidentEdges?.Mesh==pending.Base&&SnowGroundEdgeStamp(pending.Tile)==snowGroundPendingEdges)
            {
                var result=task.Result;SnowShelterGeometryLastBuildMs=result.Milliseconds;
                if(result.Limited||SnowShelterGeometryAddedVertices+result.Added>SnowShelterTotalVertexLimit)SnowShelterGeometryLimited=true;
                else if(result.Added>0)InstallSnowGroundMesh(pending,result);
                pending.Stamp=snowGroundPendingStamp;pending.EdgeStamp=snowGroundPendingEdges;
                if(pending.Tile.Root!=null)snowGroundMeshes[pending.Tile]=pending;
            }
            snowGroundDirty=true;
        }
        if(!needed)
        {
            snowGroundRemove.Clear();foreach(var pair in snowGroundMeshes)snowGroundRemove.Add(pair.Key);
            foreach(var tile in snowGroundRemove)RestoreSnowShelterGeometry(tile);
            snowGroundDirty=false;return;
        }
        if(snowGroundTask!=null||SnowShelterGeometryLimited)return;
        if(Time.realtimeSinceStartupAsDouble<nextSnowGroundCheck&&!snowGroundDirty)return;
        nextSnowGroundCheck=Time.realtimeSinceStartupAsDouble+.5;snowGroundDirty=false;
        snowGroundRemove.Clear();
        bool invalid=false;
        foreach(var pair in snowGroundMeshes)
            if(pair.Key.Root==null||!pair.Key.Root.activeInHierarchy||pair.Value.Stamp!=snowShelterStamp||pair.Key.ResidentEdges?.Mesh!=pair.Value.Base||SnowGroundEdgeStamp(pair.Key)!=pair.Value.EdgeStamp)
            {invalid=true;break;}
        if(invalid)RestoreAllSnowShelterGeometry();
        foreach(var pair in tiles)
        {
            var tile=pair.Value;if(tile.CoverageOnly||tile.Root==null||!tile.Root.activeInHierarchy||tile.ResidentEdges?.Mesh==null)continue;
            var baseMesh=tile.ResidentEdges.Mesh;var filter=tile.Root.transform.Find("Land and seabed")?.GetComponent<MeshFilter>();if(filter==null)continue;
            var offset=filter.transform.position;var bounds=baseMesh.bounds;
            var regions=new List<Vector4>();
            for(int i=0;i<snowShelterCount;i++)
            {
                var r=snowShelterBounds[i];r=new Vector4(r.x-offset.x-.25f,r.y-offset.z-.25f,r.z-offset.x+.25f,r.w-offset.z+.25f);
                if(r.z<bounds.min.x||r.x>bounds.max.x||r.w<bounds.min.z||r.y>bounds.max.z)continue;regions.Add(r);
            }
            if(regions.Count==0){RestoreSnowShelterGeometry(tile);continue;}
            // Original indexed boundary vertices skip morphing; new points
            // cannot inherit that exemption by interpolating their IDs. Wait
            // for the existing terrain transition to finish, then refine its
            // final plane with all morph flags explicitly disabled.
            if(!FadeComplete(tile)){snowGroundDirty=true;continue;}
            ulong edgeStamp=SnowGroundEdgeStamp(tile);
            if(snowGroundMeshes.TryGetValue(tile,out var installed)&&installed.Stamp==snowShelterStamp&&installed.EdgeStamp==edgeStamp)continue;
            RestoreSnowShelterGeometry(tile);
            TerrainVertex[] vertices;int[] indices;
            using(var read=Mesh.AcquireReadOnlyMeshData(baseMesh))
            {
                var data=read[0];var sub=data.GetSubMesh(0);vertices=new TerrainVertex[sub.vertexCount];
                var source=data.GetVertexData<TerrainVertex>();for(int i=0;i<vertices.Length;i++)
                {
                    var vertex=source[i];int edge=(int)vertex.EdgeIndex-1;
                    // IDs are never interpolated. Resolve the current canonical
                    // edge profile before creating an unindexed interior point.
                    if(edge>=0&&edge<tile.ResidentEdges.Heights.Length)vertex.Position.y=tile.ResidentEdges.Heights[edge];
                    vertex.Uv=new Vector2(vertex.Position.y,0);vertices[i]=vertex;
                }
                indices=new int[sub.indexCount];
                if(data.indexFormat==IndexFormat.UInt16){var sourceIndices=data.GetIndexData<ushort>();for(int i=0;i<indices.Length;i++)indices[i]=sourceIndices[sub.indexStart+i]+sub.baseVertex;}
                else{var sourceIndices=data.GetIndexData<int>();for(int i=0;i<indices.Length;i++)indices[i]=sourceIndices[sub.indexStart+i]+sub.baseVertex;}
            }
            snowGroundPending=new SnowGroundMesh{Tile=tile,Filter=filter,Base=baseMesh};
            snowGroundPendingStamp=snowShelterStamp;snowGroundPendingEdges=edgeStamp;snowGroundPendingFrame=frame;
            var footprints=regions.ToArray();float size=(float)pair.Key.SizeM;
            snowGroundTask=Task.Run(()=>RefineSnowGround(vertices,indices,footprints,size));snowGroundDirty=true;break;
        }
        if(snowGroundTask==null&&!snowGroundDirty&&!SnowShelterGeometryLimited)
        {
            // All affected residents are ready. Publish only mesh references as
            // one group, never a coarse/refined snow boundary between frames.
            foreach(var record in snowGroundMeshes.Values)
                if(record.Refined!=null&&record.Filter!=null)record.Filter.sharedMesh=record.Refined;
        }
    }
    void SnowGeometryTerrainChanged(TerrainTileKey key)
    {
        snowGroundDirty=true;if(snowShelterCount==0)return;
        double x=key.X*key.SizeM-originX,z=key.Z*key.SizeM-originZ;
        if(x>snowShelterWindow.z||x+key.SizeM<snowShelterWindow.x||z>snowShelterWindow.w||z+key.SizeM<snowShelterWindow.y)return;
        RestoreAllSnowShelterGeometry();snowGroundPendingFrame=null;
    }
    void RestoreAllSnowShelterGeometry()
    {
        snowGroundRemove.Clear();foreach(var pair in snowGroundMeshes)snowGroundRemove.Add(pair.Key);
        foreach(var tile in snowGroundRemove)RestoreSnowShelterGeometry(tile);
    }
    static ulong SnowGroundEdgeStamp(Tile tile)
    {ulong hash=1469598103934665603;foreach(float height in tile.ResidentEdges.Heights)hash=unchecked((hash^(uint)BitConverter.SingleToInt32Bits(height))*1099511628211);return hash;}
    static SnowGroundResult RefineSnowGround(TerrainVertex[] source,int[] sourceIndices,Vector4[] regions,float tileSize)
    {
        var timer=Stopwatch.StartNew();
        if(sourceIndices.Length/3>SnowShelterTriangleLimit)return new SnowGroundResult{Limited=true,Milliseconds=timer.Elapsed.TotalMilliseconds};
        var vertices=new List<TerrainVertex>(source);var indices=new List<int>(sourceIndices);
        ulong Edge(int a,int b)=>((ulong)(uint)Math.Min(a,b)<<32)|(uint)Math.Max(a,b);
        bool Intersects(Vector3 a,Vector3 b,Vector3 c)
        {
            float minX=Math.Min(a.x,Math.Min(b.x,c.x)),maxX=Math.Max(a.x,Math.Max(b.x,c.x)),minZ=Math.Min(a.z,Math.Min(b.z,c.z)),maxZ=Math.Max(a.z,Math.Max(b.z,c.z));
            foreach(var r in regions)if(maxX>=r.x&&minX<=r.z&&maxZ>=r.y&&minZ<=r.w)return true;return false;
        }
        bool Perimeter(Vector3 a,Vector3 b)=>Math.Abs(a.x)<1e-5&&Math.Abs(b.x)<1e-5||Math.Abs(a.z)<1e-5&&Math.Abs(b.z)<1e-5||Math.Abs(a.x-tileSize)<1e-5&&Math.Abs(b.x-tileSize)<1e-5||Math.Abs(a.z-tileSize)<1e-5&&Math.Abs(b.z-tileSize)<1e-5;
        bool Long(int a,int b){var d=vertices[a].Position-vertices[b].Position;return d.x*d.x+d.z*d.z>SnowShelterSpacing*SnowShelterSpacing;}
        bool finished=false;
        for(int pass=0;pass<12;pass++)
        {
            var split=new Dictionary<ulong,int>();var centres=new HashSet<int>();
            void Mark(int a,int b)
            {
                if(!Long(a,b))return;var p=vertices[a].Position;var q=vertices[b].Position;
                // Do not create an unmatched knot on a distant tile perimeter.
                if(Perimeter(p,q)&&!Intersects(p,q,p))return;
                split[Edge(a,b)]=-1;
            }
            for(int at=0;at<indices.Count;at+=3)
            {
                int a=indices[at],b=indices[at+1],c=indices[at+2];
                if(!Intersects(vertices[a].Position,vertices[b].Position,vertices[c].Position)||!Long(a,b)&&!Long(b,c)&&!Long(c,a))continue;
                Mark(a,b);Mark(b,c);Mark(c,a);
                if(!split.ContainsKey(Edge(a,b))&&!split.ContainsKey(Edge(b,c))&&!split.ContainsKey(Edge(c,a)))centres.Add(at);
            }
            if(split.Count==0&&centres.Count==0){finished=true;break;}
            if(vertices.Count-source.Length+split.Count+centres.Count>SnowShelterTileVertexLimit)return new SnowGroundResult{Limited=true,Milliseconds=timer.Elapsed.TotalMilliseconds};
            var next=new List<int>(indices.Count+split.Count*6+centres.Count*6);
            int Mid(int a,int b){var key=Edge(a,b);if(!split.TryGetValue(key,out int midpoint))return -1;if(midpoint>=0)return midpoint;midpoint=vertices.Count;vertices.Add(InterpolateResidentVertex(vertices[a],vertices[b],.5f));split[key]=midpoint;return midpoint;}
            void Tri(int a,int b,int c){next.Add(a);next.Add(b);next.Add(c);}
            for(int at=0;at<indices.Count;at+=3)
            {
                int a=indices[at],b=indices[at+1],c=indices[at+2],ab=Mid(a,b),bc=Mid(b,c),ca=Mid(c,a),mask=(ab>=0?1:0)|(bc>=0?2:0)|(ca>=0?4:0);
                if(mask==0){if(centres.Contains(at)){int m=vertices.Count;vertices.Add(InterpolateResidentVertex(InterpolateResidentVertex(vertices[a],vertices[b],.5f),vertices[c],1f/3));Tri(a,b,m);Tri(b,c,m);Tri(c,a,m);}else Tri(a,b,c);}
                else if(mask==1){Tri(a,ab,c);Tri(ab,b,c);}else if(mask==2){Tri(b,bc,a);Tri(bc,c,a);}else if(mask==4){Tri(c,ca,b);Tri(ca,a,b);}
                else if(mask==3){Tri(ab,b,bc);Tri(a,ab,c);Tri(ab,bc,c);}else if(mask==6){Tri(bc,c,ca);Tri(b,bc,a);Tri(bc,ca,a);}else if(mask==5){Tri(ca,a,ab);Tri(c,ca,b);Tri(ca,ab,b);}
                else{Tri(a,ab,ca);Tri(ab,b,bc);Tri(ca,bc,c);Tri(ab,bc,ca);}
            }
            if(next.Count/3>SnowShelterTriangleLimit)return new SnowGroundResult{Limited=true,Milliseconds=timer.Elapsed.TotalMilliseconds};
            indices=next;
        }
        return new SnowGroundResult{Vertices=vertices.ToArray(),Indices=indices.ToArray(),Added=vertices.Count-source.Length,Limited=!finished,Milliseconds=timer.Elapsed.TotalMilliseconds};
    }
    void InstallSnowGroundMesh(SnowGroundMesh record,SnowGroundResult data)
    {
        const MeshUpdateFlags flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
        var mesh=new Mesh{name="Locally refined shelter snow terrain"};mesh.MarkDynamic();
        using(var native=new NativeArray<TerrainVertex>(data.Vertices,Allocator.Temp))
        {mesh.SetVertexBufferParams(native.Length,TerrainUpload.Layout);mesh.SetVertexBufferData(native,0,0,native.Length,0,flags);}
        mesh.SetIndexBufferParams(data.Indices.Length,IndexFormat.UInt32);mesh.SetIndexBufferData(data.Indices,0,0,data.Indices.Length,flags);
        mesh.subMeshCount=1;mesh.bounds=record.Base.bounds;mesh.SetSubMesh(0,new SubMeshDescriptor(0,data.Indices.Length){vertexCount=data.Vertices.Length,bounds=mesh.bounds},flags);
        record.Refined=mesh;record.Added=data.Added;record.Bytes=(long)data.Vertices.Length*Marshal.SizeOf<TerrainVertex>()+(long)data.Indices.Length*4;
        // Retain the unchanged pooled source mesh until the whole affected
        // resident group is ready to publish together.
        record.Tile.BufferBytes+=record.Bytes;SnowShelterGeometryAddedVertices+=data.Added;
    }
    void RestoreSnowShelterGeometry(Tile tile)
    {
        if(!snowGroundMeshes.TryGetValue(tile,out var record))return;snowGroundMeshes.Remove(tile);
        if(record.Refined!=null)
        {
            if(record.Filter!=null&&record.Filter.sharedMesh==record.Refined)record.Filter.sharedMesh=tile.ResidentEdges?.Mesh!=null?tile.ResidentEdges.Mesh:record.Base;
            Destroy(record.Refined);tile.BufferBytes-=record.Bytes;SnowShelterGeometryAddedVertices-=record.Added;
        }
    }
    public string SnowShelterGeometryReceipt(double x,double z)
    {
        var text=new System.Text.StringBuilder();var culture=System.Globalization.CultureInfo.InvariantCulture;
        string F(double value)=>value.ToString("F3",culture);
        text.Append("snowMesh point=").Append(F(x-originX)).Append(',').Append(F(z-originZ))
            .Append(" ready=").Append(SnowShelterGeometryReady).Append(" countCPU/GPU=").Append(snowShelterCount).Append('/').Append(Shader.GetGlobalInteger("_WorldGenSnowShelterCount"))
            .Append(" globalWindow=").Append(Shader.GetGlobalVector("_WorldGenSnowShelterWindow"));
        var gpuFrames=Shader.GetGlobalVectorArray("_WorldGenSnowShelterFrames");var gpuMeta=Shader.GetGlobalVectorArray("_WorldGenSnowShelterMeta");
        if(snowShelterCount>0)text.Append(" frameCPU/GPU=").Append(snowShelterFrames[0]).Append('/').Append(gpuFrames.Length>0?gpuFrames[0].ToString():"absent")
            .Append(" metaCPU/GPU=").Append(snowShelterMeta[0]).Append('/').Append(gpuMeta.Length>0?gpuMeta[0].ToString():"absent");
        foreach(var pair in tiles)
        {
            var key=pair.Key;var tile=pair.Value;
            if(tile.Root==null||!tile.Root.activeInHierarchy||x<key.X*key.SizeM||x>(key.X+1)*key.SizeM||z<key.Z*key.SizeM||z>(key.Z+1)*key.SizeM)continue;
            var filter=tile.Root.transform.Find("Land and seabed")?.GetComponent<MeshFilter>();if(filter==null||filter.sharedMesh==null)continue;
            var mesh=filter.sharedMesh;snowGroundMeshes.TryGetValue(tile,out var owned);
            text.Append(" | tile=").Append(key.X).Append(',').Append(key.Z).Append("L").Append(key.Level).Append(" grid=").Append(tile.Segments)
                .Append(" mesh=").Append(mesh.GetEntityId().ToString()).Append(" base=").Append(tile.ResidentEdges?.Mesh?.GetEntityId().ToString()??"none")
                .Append(" owned=").Append(owned?.Refined?.GetEntityId().ToString()??"none").Append(" actualOwned=").Append(owned?.Refined==mesh);
            using(var read=Mesh.AcquireReadOnlyMeshData(mesh))
            {
                var data=read[0];var sub=data.GetSubMesh(0);var vertices=data.GetVertexData<TerrainVertex>();
                var compact=data.indexFormat==IndexFormat.UInt16;var small=compact?data.GetIndexData<ushort>():default;var large=compact?default:data.GetIndexData<int>();
                int Index(int at)=>(compact?small[sub.indexStart+at]:large[sub.indexStart+at])+sub.baseVertex;
                var q=filter.transform.InverseTransformPoint(new Vector3((float)(x-originX),0,(float)(z-originZ)));
                for(int at=0;at<sub.indexCount;at+=3)
                {
                    var a=vertices[Index(at)];var b=vertices[Index(at+1)];var c=vertices[Index(at+2)];
                    float dx=b.Position.x-a.Position.x,dz=b.Position.z-a.Position.z,ex=c.Position.x-a.Position.x,ez=c.Position.z-a.Position.z,det=dx*ez-dz*ex;
                    if(Math.Abs(det)<1e-12)continue;
                    float u=((q.x-a.Position.x)*ez-(q.z-a.Position.z)*ex)/det,v=(dx*(q.z-a.Position.z)-dz*(q.x-a.Position.x))/det;
                    if(u<-.0001||v<-.0001||u+v>1.0001)continue;
                    float Predicted(TerrainVertex vertex)
                    {
                        int edge=(int)vertex.EdgeIndex-1;
                        if(edge>=0&&tile.ResidentEdges!=null&&edge<tile.ResidentEdges.Heights.Length)vertex.Position.y=tile.ResidentEdges.Heights[edge];
                        var world=filter.transform.TransformPoint(vertex.Position);var normal=filter.transform.TransformDirection(vertex.Normal).normalized;
                        float slope=Mathf.Clamp01((normal.y-.36f)/.48f);slope=slope*slope*(3-2*slope);
                        double exposure=SnowShelterExposure(world.x+originX,world.z+originZ,world.y);
                        text.Append(" v[").Append(F(world.x)).Append(',').Append(F(world.y)).Append(',').Append(F(world.z)).Append(" e=").Append(exposure).Append(" id=").Append(vertex.EdgeIndex).Append(']');
                        return world.y+(float)(SurfaceSnowDepth(world.y+frame.AltitudeM+((world.x+originX)*(world.x+originX)+(world.z+originZ)*(world.z+originZ))*.5/frame.RadiusM)*slope*exposure);
                    }
                    float pa=Predicted(a),pb=Predicted(b),pc=Predicted(c);
                    text.Append(" predicted=").Append(F(pa*(1-u-v)+pb*u+pc*v)).Append(" triangle=").Append(at/3).Append(" vertices=").Append(sub.vertexCount);break;
                }
            }
        }
        return text.ToString();
    }
    void DisposeSnowShelterGeometry()
    {
        RestoreAllSnowShelterGeometry();snowGroundDirty=false;snowGroundPendingFrame=null;SnowShelterGeometryLimited=false;
    }
}
