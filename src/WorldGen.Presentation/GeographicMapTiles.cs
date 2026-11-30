using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WorldGen.Core;

namespace WorldGen.Presentation
{
    public readonly struct GeographicMapKey : IEquatable<GeographicMapKey>
    {
        public readonly int Level,X,Y;
        public GeographicMapKey(int level,int x,int y){Level=level;X=x;Y=y;}
        public int Rows=>1<<Level;
        public double West=>X/(2d*Rows);
        public double North=>Y/(double)Rows;
        public double Width=>1/(2d*Rows);
        public double Height=>1d/Rows;
        public GeographicMapKey Parent=>Level==0?this:new GeographicMapKey(Level-1,X/2,Y/2);
        public bool Equals(GeographicMapKey k)=>Level==k.Level&&X==k.X&&Y==k.Y;
        public override bool Equals(object o)=>o is GeographicMapKey k&&Equals(k);
        public override int GetHashCode()=>unchecked(Level*73856093^X*19349663^Y*83492791);
        public override string ToString()=>Level+"-"+X+"-"+Y;
    }
    public sealed class GeographicMapTile
    {
        public const int Intervals=64,Side=Intervals+3;
        // Relief and broad materials do not need the same resolution as a
        // shoreline. Refine only wet/dry crossings to one display-pixel scale.
        public const int WaterIntervals=Intervals*4,WaterSide=WaterIntervals+3;
        public GeographicMapKey Key;public float[] Fields=Array.Empty<float>();public byte[] Colors=Array.Empty<byte>();
        public float[] Water=Array.Empty<float>();
        public float[] Rivers=Array.Empty<float>();
        public double Seconds,SpacingM;public bool FromDisk;
        public double HeightSeconds,WaterSeconds,MaterialSeconds,RiverSeconds;
    }
    // Geographic samples survive camera moves, zooms, map layers and entry into
    // gameplay. Only missing fixed world addresses are evaluated. Two bounded
    // jobs; no work queue continuing across the planet after the map is closed.
    public sealed class GeographicMapTiles : IDisposable
    {
        const int Version=8,Magic=0x57474d54,MemoryLimit=160;
        public const long DiskBudgetBytes=32L*1024*1024;
        readonly World world;readonly Task<LocalTerrain> terrainTask;readonly string directory,root;
        readonly Func<GeographicMapKey,CancellationToken,GeographicMapTile>? tileBuilder;
        readonly CancellationTokenSource lifetime=new CancellationTokenSource();readonly object gate=new object();
        readonly Dictionary<GeographicMapKey,GeographicMapTile> ready=new Dictionary<GeographicMapKey,GeographicMapTile>();
        readonly LinkedList<GeographicMapKey> lru=new LinkedList<GeographicMapKey>();readonly HashSet<GeographicMapKey> pending=new HashSet<GeographicMapKey>();
        readonly LocalTerrain.MapHeightCursor[] cursors;readonly bool[] busy;
        public int Built {get;private set;}public int DiskHits {get;private set;}public int Failed {get;private set;}
        public string LastError {get;private set;}="";
        public string BuildPath=>tileBuilder==null?"in-process":"terrain-worker";
        public GeographicMapTiles(World world,LocalTerrain terrain,string? cacheRoot=null)
            :this(world,Task.FromResult(terrain),terrain.HorizontalScale,cacheRoot){}
        public GeographicMapTiles(World world,Task<LocalTerrain> terrainTask,double horizontalScale,string? cacheRoot=null,Func<GeographicMapKey,CancellationToken,GeographicMapTile>? tileBuilder=null)
        {
            this.tileBuilder=tileBuilder;
            this.world=world;this.terrainTask=terrainTask??throw new ArgumentNullException(nameof(terrainTask));
            root=cacheRoot??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WorldGen","MapCache");
            string identity=Path.GetFileNameWithoutExtension(LocalTerrainDerivationCache.FileFor(world,horizontalScale,root));
            directory=Path.Combine(root,"v"+Version+"-"+identity);
            int lanes=Math.Max(1,Math.Min(2,Environment.ProcessorCount-2));cursors=new LocalTerrain.MapHeightCursor[lanes];busy=new bool[lanes];
        }
        public static GeographicMapKey[] Plan(double west,double east,double south,double north,int pixels)
        {
            double span=Math.Max(1e-9,Math.Min(360,east-west));
            int level=Math.Max(0,Math.Min(18,(int)Math.Floor(Math.Log(180*pixels/(span*256),2))));
            // Bound requested fine coverage, including border tiles, to the GPU
            // publication budget. Resolution depends on view span, not pan position.
            double latSpan=Math.Max(0,Math.Min(90,north)-Math.Max(-90,south));
            while(level>0&&(Math.Ceiling(span/(180/(double)(1<<level)))+1)*(Math.Ceiling(latSpan/(180/(double)(1<<level)))+1)>32)level--;
            var result=new List<GeographicMapKey>();var used=new HashSet<GeographicMapKey>();
            // Always retain parents; a camera move cannot erase completed detail.
            for(int z=level;z>=0;z--)
            {
                int rows=1<<z,columns=2*rows;
                int x0=(int)Math.Floor((west+180)/360*columns),x1=(int)Math.Floor((east+180)/360*columns);
                int y0=Math.Max(0,(int)Math.Floor((90-Math.Min(90,north))/180*rows)),y1=Math.Min(rows-1,(int)Math.Floor((90-Math.Max(-90,south))/180*rows));
                var batch=new List<GeographicMapKey>();
                for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){var k=new GeographicMapKey(z,(x%columns+columns)%columns,y);if(used.Add(k))batch.Add(k);}
                double cx=(west+east)*.5,cy=(south+north)*.5;
                result.AddRange(batch.OrderBy(k=>Math.Pow(TerrainMapViewport.Wrap(k.West*360-180+k.Width*180-cx),2)+Math.Pow(90-(k.North+k.Height*.5)*180-cy,2)));
            }
            // Two persistent hemisphere roots cover the newly exposed edge of
            // a zoom-out immediately, including a pan across the longitude seam.
            for(int x=0;x<2;x++){var root=new GeographicMapKey(0,x,0);if(used.Add(root))result.Add(root);}
            return result.ToArray();
        }
        public GeographicMapTile[] Ready()
        {lock(gate)return ready.Values.ToArray();}
        public void Request(IReadOnlyList<GeographicMapKey> keys)
        {
            lock(gate)
            {
                bool canBuild=terrainTask.Status==TaskStatus.RanToCompletion;
                for(int lane=0;lane<busy.Length;lane++)
                {
                    if(busy[lane]||lifetime.IsCancellationRequested)continue;
                    GeographicMapKey selected=default;bool found=false;
                    // Retain the two root tiles as continuous zoom-out coverage,
                    // then follow Plan's fine-first viewport order. Intermediate
                    // ancestor chains must not delay requested local detail.
                    foreach(var key in keys.OrderBy(k=>k.Level==0?0:1))
                    {
                        if(ready.ContainsKey(key)){lru.Remove(key);lru.AddLast(key);continue;}
                        if(pending.Contains(key))continue;
                        // A missing tile must not occupy a lane waiting for the
                        // sampler while completed disk tiles remain behind it.
                        if(!canBuild&&!File.Exists(FileFor(key)))continue;
                        selected=key;found=true;break;
                    }
                    if(!found)break;int worker=lane;busy[lane]=true;pending.Add(selected);
                    _=Task.Run(()=>Produce(selected,worker));
                }
            }
        }
        void Produce(GeographicMapKey key,int lane)
        {
            try
            {
                lifetime.Token.ThrowIfCancellationRequested();var tile=Read(key);
                if(tile==null)
                {
                    // The file may have been evicted or invalid. Retry later;
                    // never block either lane on unfinished terrain preparation.
                    if(terrainTask.Status!=TaskStatus.RanToCompletion)return;
                    var terrain=terrainTask.GetAwaiter().GetResult();
                    if(tileBuilder!=null)tile=tileBuilder(key,lifetime.Token);
                    else{var cursor=cursors[lane]??(cursors[lane]=terrain.CreateMapHeightCursor());tile=BuildTile(world,key,terrain,cursor,lifetime.Token);}
                }
                lifetime.Token.ThrowIfCancellationRequested();
                if(!tile.FromDisk)Write(tile);
                lock(gate)
                {
                    if(tile.FromDisk)DiskHits++;else Built++;
                    while(ready.Count>=MemoryLimit&&lru.Count>0){ready.Remove(lru.First.Value);lru.RemoveFirst();}
                    ready[key]=tile;lru.AddLast(key);
                }
            }
            catch(OperationCanceledException){}
            catch(Exception ex){lock(gate){Failed++;LastError=ex.Message;}}
            finally{lock(gate){pending.Remove(key);busy[lane]=false;}}
        }
        public static GeographicMapTile BuildTile(World world,GeographicMapKey key,LocalTerrain terrain,LocalTerrain.MapHeightCursor cursor,CancellationToken token)
        {
            var watch=System.Diagnostics.Stopwatch.StartNew();int side=GeographicMapTile.Side,n=GeographicMapTile.Intervals;
            double radius=terrain.RadiusM*terrain.HorizontalScale,spacing=key.Height*Math.PI*radius/n;
            var tile=new GeographicMapTile{Key=key,Fields=new float[side*side*4],Colors=new byte[side*side*4],SpacingM=spacing};
            // All zoom levels share the same continuous material field. The
            // height cursor stops at the map footprint; no metre-scale demand
            // is introduced by rendering the whole planet.
            var materialScratch=new List<int>();
            double footprint=Math.Max(32,spacing*.45);
            for(int y=0;y<side;y++)for(int x=0;x<side;x++)
            {
                token.ThrowIfCancellationRequested();double u=key.West+(x-1d)/n*key.Width,v=key.North+(y-1d)/n*key.Height;
                double latitude=Math.Max(-89.999999,Math.Min(89.999999,90-v*180));var p=TerrainMapViewport.FromDegrees(latitude,u*360-180);
                var s=cursor.Sample(p,footprint,fineChannels:false);
                int at=(y*side+x)*4;double depth=WaterDepth(s);
                tile.Fields[at]=(float)(s.ElevationM/16384);tile.Fields[at+1]=(float)(depth/16384);tile.Fields[at+2]=s.WaterKind==LocalWaterKind.Ocean?1:0;tile.Fields[at+3]=1;
            }
            tile.HeightSeconds=watch.Elapsed.TotalSeconds;
            tile.Water=BuildWater(tile,(x,y)=>
            {
                double u=key.West+(x-1d)/GeographicMapTile.WaterIntervals*key.Width,v=key.North+(y-1d)/GeographicMapTile.WaterIntervals*key.Height;
                var p=TerrainMapViewport.FromDegrees(Math.Max(-89.999999,Math.Min(89.999999,90-v*180)),u*360-180);
                return (float)(WaterDepth(cursor.Sample(p,Math.Max(32,spacing*.45/4),fineChannels:false))/16384);
            },token);
            tile.WaterSeconds=watch.Elapsed.TotalSeconds-tile.HeightSeconds;
            // Broad material colours need a fraction of the height resolution.
            // Aligned halo samples keep adjoining tiles on the same colour grid.
            const int step=4,colorSide=GeographicMapTile.Intervals/step+3;
            var colors=new byte[colorSide*colorSide*4];
            for(int y=0;y<colorSide;y++)for(int x=0;x<colorSide;x++)
            {
                token.ThrowIfCancellationRequested();double u=key.West+(x-1d)*step/n*key.Width,v=key.North+(y-1d)*step/n*key.Height;
                var p=TerrainMapViewport.FromDegrees(Math.Max(-89.999999,Math.Min(89.999999,90-v*180)),u*360-180);
                // Material identity must not change with the geometry LOD.
                // A fixed broad footprint retains landscape provinces without
                // resolving metre-scale riverbanks or individual ground detail.
                var s=cursor.Sample(p,2048,fineChannels:false);terrain.FillMapMaterials(p,ref s,materialScratch);
                double cover=D.Clamp(s.Cover.Coverage/.45),forest=D.Clamp(s.Forest.Coverage*TreeFlora.Stand(s.Forest,p,terrain.SourceSeed,radius)*.8);
                var color=s.Ground.SoilColor*(1-cover)+s.Cover.Color*(cover*.9);color=color*(1-forest)+s.Forest.Color*forest;
                int at=(y*colorSide+x)*4;colors[at]=(byte)(255*D.Clamp(color.X));colors[at+1]=(byte)(255*D.Clamp(color.Y));colors[at+2]=(byte)(255*D.Clamp(color.Z));colors[at+3]=255;
            }
            for(int y=0;y<side;y++)for(int x=0;x<side;x++)
            {
                double px=(x-1d)/step+1,py=(y-1d)/step+1;int ix=(int)px,iy=(int)py;double tx=px-ix,ty=py-iy;
                int a=(iy*colorSide+ix)*4,b=a+4,c=a+colorSide*4,d=c+4,at=(y*side+x)*4;
                for(int channel=0;channel<4;channel++)tile.Colors[at+channel]=(byte)Math.Round((colors[a+channel]*(1-tx)+colors[b+channel]*tx)*(1-ty)+(colors[c+channel]*(1-tx)+colors[d+channel]*tx)*ty);
            }
            tile.MaterialSeconds=watch.Elapsed.TotalSeconds-tile.HeightSeconds-tile.WaterSeconds;
            tile.Rivers=GeographicMapRivers.Build(world,terrain,key,spacing,token);
            tile.RiverSeconds=watch.Elapsed.TotalSeconds-tile.HeightSeconds-tile.WaterSeconds-tile.MaterialSeconds;
            tile.Seconds=watch.Elapsed.TotalSeconds;return tile;
        }
        public static byte[] LandPalette(LocalTerrain terrain,int cells,CancellationToken token)
        {
            var result=new byte[((cells+2047)/2048)*2048*4];
            for(int i=0;i<cells;i++)
            {
                if((i&4095)==0)token.ThrowIfCancellationRequested();var p=terrain.Profile(i);
                double cover=D.Clamp(p.Cover.Coverage/.45),forest=D.Clamp(p.Forest.Coverage*.8);
                var color=p.Ground.SoilColor*(1-cover)+p.Cover.Color*(cover*.9);color=color*(1-forest)+p.Forest.Color*forest;
                int at=i*4;result[at]=(byte)(255*D.Clamp(color.X));result[at+1]=(byte)(255*D.Clamp(color.Y));result[at+2]=(byte)(255*D.Clamp(color.Z));result[at+3]=255;
            }
            return result;
        }
        static double WaterDepth(LocalTerrainSample s)=>s.WaterKind==LocalWaterKind.None||s.WaterKind==LocalWaterKind.River
            ?-Math.Max(1,Math.Abs(s.ElevationM)):Math.Min(s.WaterMaskM,s.WaterSurfaceM-s.ElevationM);
        // The inexpensive interior is interpolated. Only cells crossed by a
        // real shoreline invoke the canonical terrain evaluator at finer roots.
        // All addresses (including the halo) are shared by neighbouring tiles.
        internal static float[] BuildWater(GeographicMapTile tile,Func<int,int,float> sample,CancellationToken token)
        {
            int side=GeographicMapTile.Side,waterSide=GeographicMapTile.WaterSide;
            var water=new float[waterSide*waterSide];var exact=new bool[water.Length];
            for(int y=0;y<waterSide;y++)for(int x=0;x<waterSide;x++)
            {
                double px=(x-1d)/4+1,py=(y-1d)/4+1;int ix=(int)px,iy=(int)py;float tx=(float)(px-ix),ty=(float)(py-iy);
                int a=(iy*side+ix)*4+1,b=a+4,c=a+side*4,d=c+4;
                water[y*waterSide+x]=(tile.Fields[a]*(1-tx)+tile.Fields[b]*tx)*(1-ty)+(tile.Fields[c]*(1-tx)+tile.Fields[d]*tx)*ty;
                exact[y*waterSide+x]=(x-1)%4==0&&(y-1)%4==0;
            }
            for(int y=0;y<side-1;y++)for(int x=0;x<side-1;x++)
            {
                int a=(y*side+x)*4+1,b=a+4,c=a+side*4,d=c+4;
                float min=Math.Min(Math.Min(tile.Fields[a],tile.Fields[b]),Math.Min(tile.Fields[c],tile.Fields[d]));
                float max=Math.Max(Math.Max(tile.Fields[a],tile.Fields[b]),Math.Max(tile.Fields[c],tile.Fields[d]));
                if(min>0||max<0)continue;
                token.ThrowIfCancellationRequested();
                for(int iy=Math.Max(0,(y-1)*4+1);iy<=Math.Min(waterSide-1,y*4+1);iy++)
                    for(int ix=Math.Max(0,(x-1)*4+1);ix<=Math.Min(waterSide-1,x*4+1);ix++)
                    {int at=iy*waterSide+ix;if(exact[at])continue;water[at]=sample(ix,iy);exact[at]=true;}
            }
            return water;
        }
        string FileFor(GeographicMapKey key)=>Path.Combine(directory,key+".maptile");
        GeographicMapTile? Read(GeographicMapKey key)
        {
            try
            {
                using var file=File.OpenRead(FileFor(key));using var zip=new GZipStream(file,CompressionMode.Decompress);using var r=new BinaryReader(zip);
                if(r.ReadInt32()!=Magic||r.ReadInt32()!=Version||r.ReadInt32()!=key.Level||r.ReadInt32()!=key.X||r.ReadInt32()!=key.Y)return null;
                int length=GeographicMapTile.Side*GeographicMapTile.Side*4;var t=new GeographicMapTile{Key=key,SpacingM=r.ReadDouble(),Fields=new float[length],Colors=new byte[length],FromDisk=true};
                for(int i=0;i<length;i++)t.Fields[i]=r.ReadSingle();t.Colors=r.ReadBytes(length);if(t.Colors.Length!=length)return null;
                t.Water=new float[GeographicMapTile.WaterSide*GeographicMapTile.WaterSide];for(int i=0;i<t.Water.Length;i++)t.Water[i]=r.ReadSingle();
                int riverLength=r.ReadInt32();if(riverLength<0||riverLength>5120||riverLength%5!=0)return null;t.Rivers=new float[riverLength];for(int i=0;i<riverLength;i++)t.Rivers[i]=r.ReadSingle();return t;
            }
            catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
        }
        void Write(GeographicMapTile tile)
        {
            string temporary="";
            try
            {
                Directory.CreateDirectory(directory);string target=FileFor(tile.Key);if(File.Exists(target))return;
                temporary=target+"."+Guid.NewGuid().ToString("N")+".tmp";
                using(var file=File.Create(temporary))using(var zip=new GZipStream(file,CompressionLevel.Fastest))using(var w=new BinaryWriter(zip))
                {w.Write(Magic);w.Write(Version);w.Write(tile.Key.Level);w.Write(tile.Key.X);w.Write(tile.Key.Y);w.Write(tile.SpacingM);foreach(float f in tile.Fields)w.Write(f);w.Write(tile.Colors);foreach(float f in tile.Water)w.Write(f);w.Write(tile.Rivers.Length);foreach(float f in tile.Rivers)w.Write(f);}
                File.Move(temporary,target);temporary="";
                var files=new DirectoryInfo(root).EnumerateFiles("*.maptile",SearchOption.AllDirectories).OrderBy(f=>f.LastWriteTimeUtc).ToArray();long bytes=files.Sum(f=>f.Length);
                foreach(var old in files){if(bytes<=DiskBudgetBytes)break;long size=old.Length;try{old.Delete();bytes-=size;}catch(IOException){}}
            }
            catch(IOException){}catch(UnauthorizedAccessException){}
            finally{if(temporary.Length>0)try{File.Delete(temporary);}catch(IOException){}}
        }
        public void Dispose(){lifetime.Cancel();}
    }
}
