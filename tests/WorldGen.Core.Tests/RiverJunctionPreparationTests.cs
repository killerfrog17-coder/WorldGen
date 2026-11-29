using System.Reflection;
using System.Text.Json;
using WorldGen.Core;
using WorldGen.Presentation;
using WorldGen.Serialization;

static class RiverJunctionPreparationTests
{
    public static void Hybrid(string input,string output)
    {
        var world=RegionalWire.ReadWorldSnapshot(input);string hash=StateHash.Compute(world);var checks=new List<string>();
        void Check(bool ok,string why){if(!ok)throw new Exception(why);checks.Add("PASS "+why);}
        var eager=new LocalTerrain(world,horizontalScale:.1);var reference=eager.Amplification;
        var active=(bool[])typeof(HyperAmplification).GetField("riverActive",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(reference)!;
        var sources=Enumerable.Range(0,active.Length).Where(i=>active[i]).OrderBy(i=>Rng.Mix((uint)i^0x74b21u))
            .GroupBy(reference.RiverComponentForNode).Select(g=>g.First()).Take(6).ToArray();
        Check(sources.Length>=4&&reference.RiverControlsComplete,"Eager construction completes the river graph with representative distinct catchments");
        var expected=sources.ToDictionary(i=>i,i=>reference.RiverReach(i));
        var deferred=new LocalTerrain(world,horizontalScale:.1,deferRiverFitting:true);var local=deferred.Amplification;
        Check(!local.RiverControlsComplete&&local.RiverComponentCount==reference.RiverComponentCount,"Deferred construction returns before global bank fitting with deterministic components");
        bool rejected=false;try{local.ExportRiverDatums();}catch(InvalidOperationException){rejected=true;}
        Check(rejected,"Incomplete river controls cannot be exported as a finished persistent cache");
        var demanded=new Dictionary<int,RiverscapeSpan[]>();
        foreach(int source in sources.Reverse())demanded[source]=local.RiverReach(source);
        var fields=typeof(RiverscapeSpan).GetFields(BindingFlags.Public|BindingFlags.Instance);
        string Digest(RiverscapeSpan[] spans)
        {
            using var bytes=new MemoryStream();using var writer=new BinaryWriter(bytes);
            foreach(var span in spans)foreach(var field in fields)
            {
                var value=field.GetValue(span);
                if(value is V v){writer.Write(v.X);writer.Write(v.Y);writer.Write(v.Z);}
                else if(value is double d)writer.Write(d);
                else if(value is int i)writer.Write(i);
                else if(value is bool b)writer.Write(b);
                else if(value is RiverFlowPrimitive primitive)writer.Write((byte)primitive);
                else throw new Exception("Unhashed river field: "+field.Name);
            }
            writer.Flush();return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes.ToArray()));
        }
        void SameSpans(RiverscapeSpan[] a,RiverscapeSpan[] b,string why)
        {Check(a.Length==b.Length&&a.Select((span,i)=>fields.All(f=>Equal(f.GetValue(span)!,f.GetValue(b[i])!))).All(x=>x),why);}
        foreach(int source in sources)
        {
            var spans=demanded[source];SameSpans(expected[source],spans,"Reversed component demand preserves every public span field for "+source);
            Check(spans.Length>0&&spans.All(s=>double.IsFinite(s.LevelA)&&double.IsFinite(s.LevelB)&&s.LevelA>=s.LevelB-1e-9),"Admitted river stages remain finite and downstream for "+source);
            int next=spans[^1].To;if(next<0)continue;var following=local.RiverReach(next);
            if(following.Length>0)Check(Equal(spans[^1].LevelB,following[0].LevelA),"Adjacent independently prepared reaches share exact endpoint stages for "+source);
        }
        var probeTerrain=new LocalTerrain(world,horizontalScale:.1,deferRiverFitting:true,resolveRiverComponent:component=>reference.CompleteRiverComponent(component));
        var geometryFields=typeof(LocalTerrainSample).GetFields(BindingFlags.Public|BindingFlags.Instance);int bankProbes=0;
        foreach(int source in sources)
        {
            var spans=expected[source];bool same=true;
            foreach(int station in new[]{0,spans.Length/2,spans.Length-1}.Distinct())
            {
                var span=spans[station];V center=(span.A+span.B).Unit,side=V.Cross(center,(span.B-span.A).Unit).Unit;
                double width=Math.Max(4,Math.Max(span.WidthA,span.WidthB));
                foreach(double offset in new[]{-25d,-8,-5.01,-4.99,-1.2,0,1.2,4.99,5.01,8,25})
                {
                    V at=(center+side*(width*offset/(probeTerrain.RadiusM*.1))).Unit;
                    var patch=probeTerrain.Patch(at,10);var before=patch.Geometry(at);patch.RiverSpans();var after=patch.Geometry(at);
                    same&=geometryFields.All(f=>Equal(f.GetValue(before)!,f.GetValue(after)!));bankProbes++;
                }
            }
            Check(same,"Cold point queries and fully prepared paired spans agree across wet banks, support edges and dry ground for "+source);
        }
        int steps=0;double largestStepMs=0;var limit=System.Diagnostics.Stopwatch.StartNew();
        while(!local.RiverControlsComplete)
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();local.StepRiverFitting(2);largestStepMs=Math.Max(largestStepMs,timer.Elapsed.TotalMilliseconds);steps++;
            if(limit.Elapsed.TotalMinutes>3)throw new Exception("Bounded river continuation did not finish");
        }
        bool SameDatums(double[] a,double[] b)=>a.Length==b.Length&&a.Zip(b).All(p=>Equal(p.First,p.Second));
        var datums=reference.ExportRiverDatums();Check(SameDatums(datums,local.ExportRiverDatums()),"Bounded background completion reproduces every eager datum bit");
        foreach(int source in sources)SameSpans(demanded[source],local.RiverReach(source),"Admitted spans remain unchanged after distant background completion for "+source);
        int resolutions=0;var follower=new LocalTerrain(world,horizontalScale:.1,deferRiverFitting:true,resolveRiverComponent:component=>{resolutions++;return reference.CompleteRiverComponent(component);}).Amplification;
        foreach(int source in sources.Reverse())SameSpans(expected[source],follower.RiverReach(source),"Worker-resolved component preserves every public span field for "+source);
        Check(resolutions==sources.Length,"Follower resolves each distinct demanded component once");
        for(int component=reference.RiverComponentCount-1;component>=0;component--)follower.ApplyRiverComponent(component,reference.CompleteRiverComponent(component));
        Check(follower.RiverControlsComplete&&SameDatums(datums,follower.ExportRiverDatums()),"Reverse component payload application reproduces every eager datum bit");
        Check(StateHash.Compute(world)==hash,"Eager, deferred, background and follower preparation leave world and history unchanged");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        File.WriteAllText(output,JsonSerializer.Serialize(new{Version=LocalTerrain.Version,Components=reference.RiverComponentCount,Sources=sources,ReachDigests=expected.ToDictionary(p=>p.Key,p=>Digest(p.Value)),BankProbes=bankProbes,Checks=checks,BackgroundSteps=steps,LargestStepMs=largestStepMs,Scope="Exact eager/deferred/resolver datum and public span comparison; step budget yields between node fits, not a hard per-fit duration or native FPS claim"},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("PASS "+checks.Count+" hybrid river controls across "+sources.Length+" representative catchments");
    }
    static bool Equal(object a,object b)
    {
        if(a is double x&&b is double y)return BitConverter.DoubleToInt64Bits(x)==BitConverter.DoubleToInt64Bits(y);
        if(a is V u&&b is V v)return Equal(u.X,v.X)&&Equal(u.Y,v.Y)&&Equal(u.Z,v.Z);
        return a.Equals(b);
    }
    public static void Run(string input,string output)
    {
        var world=WorldFile.ReadFile(input);var hash=StateHash.Compute(world);
        string cache=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output))!,"node-order-cache-"+Path.GetFileNameWithoutExtension(output));
        var first=LocalTerrainDerivationCache.Create(world,horizontalScale:.1,directory:cache);var basis=first.Amplification.ExportRiverDatums();
        var active=(bool[])typeof(HyperAmplification).GetField("riverActive",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(first.Amplification)!;
        var available=Enumerable.Range(0,active.Length).Where(i=>active[i]).ToHashSet();
        var sources=new[]{126812,127655,129629,74799,46966,134628,91811,104048}.Where(available.Contains)
            .Concat(available.OrderBy(i=>Rng.Mix((uint)i^0x74b21u)).Take(16)).Distinct().ToArray();
        var expected=new Dictionary<int,RiverscapeSpan[]>();var preparation=new List<object>();int checks=0,reduced=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
        foreach(int source in sources)
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();var spans=first.Amplification.RiverReach(source);expected.Add(source,spans);
            preparation.Add(new{source,Milliseconds=timer.Elapsed.TotalMilliseconds,Spans=spans.Length});
            Check(spans.Length>0,"An actual admitted source has its complete prepared reach");
            foreach(var s in spans)Check(s.LevelA>=s.LevelB-1e-9&&double.IsFinite(s.LevelA)&&double.IsFinite(s.LevelB),"Prepared local stage stays finite and downstream");
            if(spans[0].LevelA<basis[source]-.00001||spans[^1].To>=0&&spans[^1].LevelB<basis[spans[^1].To]-.00001)reduced++;
            if(spans[^1].To>=0)
            {
                var next=first.Amplification.RiverReach(spans[^1].To);
                if(next.Length>0)Check(Equal(spans[^1].LevelB,next[0].LevelA),"Independently prepared neighbouring reaches share the exact actual stage");
            }
        }
        var after=first.Amplification.ExportRiverDatums();Check(basis.Zip(after).All(p=>Equal(p.First,p.Second)),"Local fitting never changes globally cached graph datums");
        var second=LocalTerrainDerivationCache.Create(world,horizontalScale:.1,directory:cache);
        var actual=new Dictionary<int,RiverscapeSpan[]>();foreach(int source in sources.Reverse())actual.Add(source,second.Amplification.RiverReach(source));
        var fields=typeof(RiverscapeSpan).GetFields(BindingFlags.Public|BindingFlags.Instance);
        foreach(int source in sources)
        {
            var a=expected[source];var b=actual[source];Check(a.Length==b.Length,"Preparation order preserves station count");
            for(int i=0;i<a.Length;i++)foreach(var field in fields)Check(Equal(field.GetValue(a[i])!,field.GetValue(b[i])!),$"Preparation order changed source{source}/station{i}/{field.Name}");
        }
        Check(reduced>0,"Actual local fitting exercises a real correction below the broad graph level");
        Check(StateHash.Compute(world)==hash,"Local derived geography never mutates world or history");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);File.WriteAllText(output,JsonSerializer.Serialize(new{Version=LocalTerrain.Version,Checks=checks,Sources=sources.Length,Reduced=reduced,Preparation=preparation,Scope="Exact public station data from forward/reverse preparation, with shared immutable broad datums; no native FPS claim"},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"PASS {checks} local river-stage/order controls across {sources.Length} sources; {reduced} real local head corrections");
    }
}
