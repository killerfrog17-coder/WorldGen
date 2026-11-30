using WorldGen.Core;
using WorldGen.Presentation;
using WorldGen.Serialization;
using System.Diagnostics;
using System.Text.Json;

static class GeographicMapTileTests
{
    public static void Lookup()
    {
        var pages=new GeographicMapLookup();
        var tiles=new Dictionary<GeographicMapKey,int>{{new(0,0,0),0},{new(0,1,0),1},{new(3,8,3),2}};
        int At(double lon,double lat)
        {
            double u=(lon+180)/360,v=(90-lat)/180;
            int x=(int)Math.Floor(((u-pages.X/(double)pages.Columns)%1+1)%1*pages.Columns),y=(int)Math.Floor(v*pages.Rows-pages.Y);
            return x<0||x>=pages.Width||y<0||y>=pages.Height?-1:pages.Pixels[(y*GeographicMapLookup.Side+x)*4]-1;
        }
        pages.Build(tiles,-180,180,-90,90,2);
        if(At(-80,20)!=0||At(100,-30)!=1||At(10,10)!=2)throw new Exception("Page lookup must retain full parent coverage and resident fine geography");
        pages.Build(tiles,-180,180,-90,90,1);
        if(At(10,10)!=2)throw new Exception("One zoom step out must retain completed finer geography");
        pages.Build(tiles,170,190,-30,30,3);
        if(At(179,0)!=1||At(-179,0)!=0)throw new Exception("Dateline page lookup must wrap continuous coverage");
        if(pages.Width>GeographicMapLookup.Side||pages.Height>GeographicMapLookup.Side)throw new Exception("Page lookup exceeds bounded viewport texture");
        Console.WriteLine("PASS full parent coverage, retained zoom detail, dateline wrap and bounded direct map lookup");
    }
    public static void Run(string input,string output,int requestedLevel=6)
    {
        Directory.CreateDirectory(output);var checks=new List<string>();void Check(bool ok,string text){if(!ok)throw new Exception(text);checks.Add("PASS "+text);}
        var a=GeographicMapTiles.Plan(-45,45,-20,20,1024);var pan=GeographicMapTiles.Plan(-44,46,-20,20,1024);var zoom=GeographicMapTiles.Plan(-44.5,44.5,-20,20,1024);
        Check(a.Intersect(pan).Count()>=a.Length*.75,"A small pan reuses fixed geographic addresses");
        Check(a.Intersect(zoom).Count()>=a.Length*.75,"A small zoom reuses the same discrete detail level");
        var seam=GeographicMapTiles.Plan(170,190,-10,10,1024);Check(seam.All(k=>k.X>=0&&k.X<2*k.Rows&&k.Y>=0&&k.Y<k.Rows),"Dateline requests wrap valid tile addresses");
        Check(new[]{a,pan,zoom,seam}.All(plan=>plan.Contains(new GeographicMapKey(0,0,0))&&plan.Contains(new GeographicMapKey(0,1,0))),"Every viewport retains both root addresses for immediate continuous pan and zoom-out coverage");
        Check(new[]{1024,1440,1920,3840}.All(width=>{var plan=GeographicMapTiles.Plan(-30,30,-17,17,width);return plan.Count(k=>k.Level==plan[0].Level)<=32;}),"Visible fine coverage fits the publication budget from 1K through 4K views");
        var w=WorldFile.ReadPlanetaryFile(input);w.Prehistory=null;var terrain=LocalTerrainDerivationCache.Create(w,horizontalScale:.1);
        int coast=Enumerable.Range(0,w.Surface.Cells.Length).First(i=>w.ElevationM[i]>10&&w.ElevationM[i]<900&&Math.Abs(w.Surface.Cells[i].Position.Z)<.85&&w.Surface.Cells[i].Neighbors.Any(j=>w.ElevationM[j]<0));
        var p=w.Surface.Cells[coast].Position;TerrainMapViewport.Degrees(p,out double lat,out double lon);int level=requestedLevel,rows=1<<level;
        var key=new GeographicMapKey(level,(int)((lon+180)/360*(2*rows)),Math.Min(rows-1,(int)((90-lat)/180*rows)));
        var wanted=new[]{key,new GeographicMapKey(level,(key.X+1)%(2*rows),key.Y)};string directory=Path.Combine(output,"cache");
        GeographicMapTile[] Finish(GeographicMapTiles cache)
        {
            var clock=Stopwatch.StartNew();cache.Request(wanted);
            while(clock.Elapsed.TotalSeconds<120){var result=cache.Ready();if(result.Length==wanted.Length)return result.OrderBy(t=>t.Key.X).ToArray();if(cache.Failed>0)throw new Exception(cache.LastError);Thread.Sleep(10);}
            throw new Exception("Geographic tile request timed out");
        }
        using var first=new GeographicMapTiles(w,terrain,directory);var cold=Finish(first);
        Check(cold.All(t=>t.Fields.All(float.IsFinite)&&t.Colors.Length==GeographicMapTile.Side*GeographicMapTile.Side*4),"Canonical geographic tiles produce finite height/water and colour grids");
        Check(cold.All(t=>t.Water.Length==GeographicMapTile.WaterSide*GeographicMapTile.WaterSide&&t.Water.All(float.IsFinite)),"Adaptive shoreline detail has its own finite 256-interval field rather than enlarging the relief/material grid");
        Check(cold.All(t=>t.Fields.Where((_,i)=>i%4==3).All(v=>v==1)),"Regional tiles use actual local height/water sampling rather than macro source previews");
        using(var stream=new MemoryStream())
        {
            using(var writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true))TerrainMapWire.WriteGeographicTile(writer,cold[0]);stream.Position=0;
            using var reader=new BinaryReader(stream);var transported=TerrainMapWire.ReadGeographicTile(reader,cold[0].Key);
            Check(transported.Fields.SequenceEqual(cold[0].Fields)&&transported.Colors.SequenceEqual(cold[0].Colors)&&transported.Water.SequenceEqual(cold[0].Water)&&transported.Rivers.SequenceEqual(cold[0].Rivers),"Terrain worker transport retains exact cached map fields, adaptive shores, colours and river geometry");
        }
        int n=GeographicMapTile.Intervals,side=GeographicMapTile.Side;
        Check(Enumerable.Range(1,n+1).All(y=>Math.Abs(cold[0].Fields[(y*side+n+1)*4]-cold[1].Fields[(y*side+1)*4])<1e-6),"Neighbouring tiles agree at their shared geographic edge");
        Check(Enumerable.Range(1,GeographicMapTile.WaterIntervals+1).All(y=>Math.Abs(cold[0].Water[y*GeographicMapTile.WaterSide+GeographicMapTile.WaterIntervals+1]-cold[1].Water[y*GeographicMapTile.WaterSide+1])<1e-6),"Fine shoreline samples agree across neighbouring tile edges including adaptively refined crossings");
        using var second=new GeographicMapTiles(w,terrain,directory);var warm=Finish(second);
        Check(second.Built==0&&second.DiskHits==wanted.Length,"A new map session reuses persistent tiles without terrain evaluation");
        Check(cold.Zip(warm,(x,y)=>x.Fields.SequenceEqual(y.Fields)&&x.Colors.SequenceEqual(y.Colors)&&x.Water.SequenceEqual(y.Water)&&x.Rivers.SequenceEqual(y.Rivers)).All(x=>x),"Disk cache reproduces identical geography, adaptive shores, colour and canonical river data");
        var unresolved=new TaskCompletionSource<LocalTerrain>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var withoutSampler=new GeographicMapTiles(w,unresolved.Task,.1,directory);
        var withMisses=new[]{new GeographicMapKey(18,0,0),new GeographicMapKey(18,1,0)}.Concat(wanted).ToArray();
        var cachedClock=Stopwatch.StartNew();GeographicMapTile[] cachedOnly;
        do
        {
            withoutSampler.Request(withMisses);cachedOnly=withoutSampler.Ready();
            if(cachedOnly.Length==wanted.Length)break;
            if(withoutSampler.Failed>0)throw new Exception(withoutSampler.LastError);
            Thread.Sleep(10);
        }while(cachedClock.Elapsed.TotalSeconds<5);
        Check(!unresolved.Task.IsCompleted&&cachedOnly.Length==wanted.Length&&withoutSampler.Built==0&&withoutSampler.DiskHits==wanted.Length,"Cached tiles publish within five seconds while the terrain sampler remains unresolved, skipping leading disk misses");
        Check(cold.All(x=>cachedOnly.Any(y=>x.Key.Equals(y.Key)&&x.SpacingM==y.SpacingM&&x.Fields.SequenceEqual(y.Fields)&&x.Colors.SequenceEqual(y.Colors)&&x.Water.SequenceEqual(y.Water)&&x.Rivers.SequenceEqual(y.Rivers))),"Unresolved-sampler cache reads retain the exact geographic, adaptive shoreline, colour and river payload");
        var channel=terrain.Hydrology.Channels.OrderByDescending(c=>c.WidthM).First();TerrainMapViewport.Degrees(terrain.Amplification.RiverPoint(channel.From,.5),out double rlat,out double rlon);
        foreach(var point in new[]{p,terrain.Amplification.RiverPoint(channel.From,.5)})
        {
            var small=terrain.Patch(point,128/.1).Sample(point);var large=terrain.Patch(point,2048/.1).Sample(point);
            Check(small.ElevationM==large.ElevationM&&small.WaterSurfaceM.Equals(large.WaterSurfaceM)&&small.WaterKind==large.WaterKind,"Starting neighbourhood and full walking patch return identical coastal/river ground and water");
        }
        var riverKey=new GeographicMapKey(level,(int)((rlon+180)/360*(2*rows)),Math.Min(rows-1,(int)((90-rlat)/180*rows)));
        var rivers=GeographicMapRivers.Build(w,terrain,riverKey,cold[0].SpacingM,CancellationToken.None);
        Check(rivers.Length>0&&rivers.Length<=5120&&rivers.Length%5==0&&rivers.All(float.IsFinite),"Indexed canonical river sampling produces bounded, finite visible geometry");
        Check(Enumerable.Range(0,rivers.Length/5).All(i=>rivers[i*5]>=riverKey.West-1e-6&&rivers[i*5]<=riverKey.West+riverKey.Width+1e-6&&rivers[i*5+1]>=riverKey.North-1e-6&&rivers[i*5+1]<=riverKey.North+riverKey.Height+1e-6&&rivers[i*5+4]>0),"Canonical river geometry clips to its geographic tile and retains positive physical widths");
        Check(new DirectoryInfo(directory).EnumerateFiles("*.maptile",SearchOption.AllDirectories).Sum(f=>f.Length)<GeographicMapTiles.DiskBudgetBytes,"Persistent cache remains within its bounded disk budget");
        File.WriteAllLines(Path.Combine(output,"checks.txt"),checks);
        File.WriteAllText(Path.Combine(output,"timings.json"),JsonSerializer.Serialize(new{samples=side*side,coldSeconds=cold.Select(t=>t.Seconds).ToArray(),stages=cold.Select(t=>new{key=t.Key.ToString(),t.HeightSeconds,t.WaterSeconds,t.MaterialSeconds,t.RiverSeconds}),diskHits=second.DiskHits,bytes=new DirectoryInfo(directory).EnumerateFiles("*.maptile",SearchOption.AllDirectories).Sum(f=>f.Length)},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Geographic map tile PASS: {checks.Count}; cold {string.Join(", ",cold.Select(t=>t.Seconds.ToString("0.000")))}s/tile; {second.DiskHits} persistent hits");
    }
}
