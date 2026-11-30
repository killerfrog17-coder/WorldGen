using System.Diagnostics;
using WorldGen.Core;
using WorldGen.Serialization;
using WorldGen.Presentation;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;

static class ForestBudgetTests
{
    public static void AtPoint(string path,double range,V point,string output,string baseline=null)
    {
        var watch=Stopwatch.StartNew();var world=WorldFile.Read(File.ReadAllBytes(path));point=point.Unit;
        var terrain=LocalTerrainDerivationCache.Create(world,horizontalScale:.1);var scatter=new LocalScatter(terrain,.1);
        var plan=scatter.PlanForest(point,range,606,4096,120);long records=0,descriptors=0,trees=0,potential=0;int exactChecks=0;
        using var sha=SHA256.Create();using var crypto=new CryptoStream(Stream.Null,sha,CryptoStreamMode.Write);using var writer=new BinaryWriter(crypto);
        for(int pageIndex=0;pageIndex<plan.Length;pageIndex++)
        {
            var page=scatter.BuildForest(plan[pageIndex]);descriptors+=page.Roots.Length;
            var exactPatch=pageIndex==0||pageIndex==plan.Length/2||pageIndex==plan.Length-1?terrain.Patch(scatter.Position(new ScatterKey(page.Key.Face,page.Key.X,page.Key.Y)),840/.1):null;
            foreach(var root in page.Roots)
            {
                records+=LocalScatter.ForestCanopyAnchorCount(root)*(LocalScatter.ForestCanopyUsesStand(root)?LocalScatter.MaximumForestRepresentationsPerAnchor:1);
                for(int word=0;word<4;word++)
                {
                    ulong bits=word==0?root.AllowedMask.A:word==1?root.AllowedMask.B:word==2?root.AllowedMask.C:root.AllowedMask.D;potential+=BitOperations.PopCount(bits);
                    while(bits!=0)
                    {
                        int child=word*64+BitOperations.TrailingZeroCount(bits);bits&=bits-1;
                        int cx=child%LocalScatter.ForestPlantingSide,cy=child/LocalScatter.ForestPlantingSide,gx=root.CellX+cx,gy=root.CellY+cy;
                        uint h=LocalScatter.PlantingHash(page.Key.Face,gx,gy,world.Recipe.Seed);LocalScatter.PlantingOffset(h,out float ox,out float oy);
                        // Independent literal of the original final placement gate.
                        float u=(cx+ox)/LocalScatter.ForestPlantingSide,v=(cy+oy)/LocalScatter.ForestPlantingSide;
                        float probability=(root.P00+(root.P10-root.P00)*u)*(1-v)+(root.P01+(root.P11-root.P01)*u)*v;
                        if(LocalScatter.PlantingUnit(h^0x27d4eb2du)>=probability)continue;
                        int pagesPerChunk=LocalScatter.TreeCandidateSide/LocalScatter.ForestPageSide;
                        var key=new ScatterKey(page.Key.Face,page.Key.X/pagesPerChunk,page.Key.Y/pagesPerChunk);
                        int x=gx-key.X*LocalScatter.TreeCandidateSide,y=gy-key.Y*LocalScatter.TreeCandidateSide;
                        var tree=root.Tree;tree.Id=key.Id(0,y*LocalScatter.TreeCandidateSide+x);tree.Position=tree.Normal=scatter.ForestPosition(page.Key.Face,gx+ox,gy+oy);
                        LocalScatter.PlantingDimensions(h,tree.Variant,out float height,out float width,out float yaw,out float tint);
                        tree.HeightM*=height;tree.WidthM*=width;tree.YawDegrees=yaw*180/Math.PI;tree.Color=new V(tint,tint,tint);
                        writer.Write(tree.Id);writer.Write((int)tree.Kind);writer.Write(tree.Variant);writer.Write((int)tree.LeafHabit);
                        writer.Write(tree.Position.X);writer.Write(tree.Position.Y);writer.Write(tree.Position.Z);writer.Write(tree.Normal.X);writer.Write(tree.Normal.Y);writer.Write(tree.Normal.Z);writer.Write(tree.GroundM);writer.Write(tree.HeightM);writer.Write(tree.WidthM);writer.Write(tree.YawDegrees);writer.Write(tree.Color.X);writer.Write(tree.Color.Y);writer.Write(tree.Color.Z);
                        trees++;
                        if((pageIndex==0||pageIndex==plan.Length/2||pageIndex==plan.Length-1)&&exactChecks<10000)
                        {
                            if(!scatter.TryTreeCandidate(key,x,y,exactPatch,out var actual)||!actual.Equals(tree))throw new Exception("Expanded forest candidate differs from actual CPU identity/anatomy.");
                            exactChecks++;
                        }
                    }
                }
            }
            if(pageIndex%100==0)Console.WriteLine($"{pageIndex}/{plan.Length} pages: {records} records, {trees} final trees, {watch.Elapsed.TotalSeconds:F1}s");
        }
        writer.Flush();crypto.FlushFinalBlock();string digest=Convert.ToHexString(sha.Hash!);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        File.WriteAllText(output,JsonSerializer.Serialize(new{Source=path,Point=new{point.X,point.Y,point.Z},RangeM=range,Pages=plan.Length,Records=records,Descriptors=descriptors,PotentialChildren=potential,FinalTrees=trees,CandidateSha256=digest,ExactCpuChecks=exactChecks,Budget=LocalScatter.MaximumForestRoots,Seconds=watch.Elapsed.TotalSeconds},new JsonSerializerOptions{IncludeFields=true,WriteIndented=true}));
        if(baseline!=null)
        {
            using var previous=JsonDocument.Parse(File.ReadAllText(baseline));
            if(previous.RootElement.GetProperty("CandidateSha256").GetString()!=digest||previous.RootElement.GetProperty("FinalTrees").GetInt64()!=trees)throw new Exception("Optimization changed final candidate IDs/anatomy/positions.");
        }
        if(trees==0||exactChecks==0)throw new Exception("Exact forest audit is empty.");
        if(records>LocalScatter.MaximumForestRoots)throw new Exception("Forest resident-record capacity bound exceeds runtime pool after full coverage: "+records);
        Console.WriteLine($"PASS full{range/1000:F1}km census: {records} records, {trees} unchanged final trees; SHA256 {digest}");
    }
    public static void Run(string path,double range=60000)
    {
        var world=WorldFile.Read(File.ReadAllBytes(path));string before=StateHash.Compute(world);var terrain=new LocalTerrain(world,horizontalScale:.1);var scatter=new LocalScatter(terrain,.1);
        foreach(bool hills in new[]{false,true})
        {
            int cell=Enumerable.Range(0,world.Surface.Cells.Length).Where(i=>world.ElevationM[i]>30&&world.ElevationM[i]<3200&&world.Ecology.Habitat[i].Biome==Biome.TropicalRainforest).OrderBy(i=>hills?-world.Ecology.Habitat[i].ReliefM:world.Ecology.Habitat[i].ReliefM).First();
            var watch=Stopwatch.StartNew();var plan=scatter.PlanForest(world.Surface.Cells[cell].Position,range,606,4096,120);int capacityBound=0,sourceRoots=0,probes=0,empty=0;var ids=new HashSet<ulong>();
            Console.WriteLine($"cell{cell}: plan {plan.Length} pages; levels "+string.Join(",",plan.GroupBy(k=>k.Level).Select(g=>$"L{g.Key}:{g.Count()}")));
            for(int i=0;i<plan.Length;i++)
            {
                var page=scatter.BuildForest(plan[i]);sourceRoots+=page.Roots.Length;
                // A regional descriptor expands into anchors that may each
                // retain a hidden fallback beside the stand. This is a bound
                // on resident records, not the number of visible trees.
                foreach(var root in page.Roots)capacityBound+=LocalScatter.ForestCanopyAnchorCount(root)*(LocalScatter.ForestCanopyUsesStand(root)?LocalScatter.MaximumForestRepresentationsPerAnchor:1);
                probes+=page.Probes;if(page.Roots.Length==0)empty++;
                foreach(var p in page.Roots)if(!ids.Add(p.Tree.Id))throw new Exception("Duplicate representative across disjoint pages");
                if(capacityBound>LocalScatter.MaximumForestRoots)throw new Exception("Forest resident-record capacity bound exceeds the runtime pool before coverage completed");
                if(i%100==0)Console.WriteLine($"{i}/{plan.Length}: at most {capacityBound} resident root records / {sourceRoots} descriptors, {watch.Elapsed.TotalSeconds:F2}s");
            }
            Console.WriteLine($"PASS cell{cell}: at most {capacityBound} resident root records / {sourceRoots} descriptors, {empty} empty pages, {probes} probes; {watch.Elapsed.TotalSeconds:F2}s; full {range/1000}km hierarchy fits capacity bound, no duplicate IDs");
        }
        if(StateHash.Compute(world)!=before)throw new Exception("Forest budget audit mutated source world");Console.WriteLine("PASS source unchanged "+before);
    }
}
