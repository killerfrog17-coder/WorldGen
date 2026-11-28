using System.Diagnostics;
using System.Text.Json;
using WorldGen.Core;
using WorldGen.Presentation;
using WorldGen.Serialization;

static class MesolithicWaterScout
{
    public static void Run(string input,string output,int maximum=18)
    {
        Directory.CreateDirectory(output);var timer=Stopwatch.StartNew();var world=WorldFile.ReadFile(input);const double scale=.1;
        var terrain=LocalTerrainDerivationCache.Create(world,horizontalScale:scale);var scatter=new LocalScatter(terrain,scale);double radius=terrain.RadiusM*scale;
        var rows=new List<object>();var settings=new JsonSerializerOptions{WriteIndented=true};
        void Save()=>File.WriteAllText(Path.Combine(output,"survey.json"),JsonSerializer.Serialize(new{input,worldHash=world.Stages.Last().Hash,terrainVersion=LocalTerrain.Version,year=world.Prehistory?.Years,scale,elapsedSeconds=timer.Elapsed.TotalSeconds,rows},settings));
        V Offset(V at,double x,double z)
        {var e=V.Cross(Math.Abs(at.Z)<.99?new V(0,0,1):new V(0,1,0),at).Unit;var n=V.Cross(at,e).Unit;return(at+e*(x/radius)+n*(z/radius)).Unit;}
        object Coordinates(V at){TerrainMapViewport.Degrees(at,out double latitude,out double longitude);return new{latitude,longitude};}
        double Diameter(ScatterInstance tree)=>tree.WidthM*new TreeMorphology(tree.Variant).TrunkRadius*2;
        double Possible(int cell)=>terrain.FloraRegion(cell).Trees.Select(s=>s.WidthM*s.Morphology.TrunkRadius*2*1.56*1.12).DefaultIfEmpty(0).Max();
        List<ScatterInstance> Trees(V centre,double range)
        {
            var list=new List<ScatterInstance>();
            foreach(var key in scatter.Around(centre,range).Where(k=>HumanLocalLife.Angle(scatter.Position(k),centre)*radius<range+380))
            {
                var page=scatter.BuildForest(new ForestPageKey(key.Face,key.X,key.Y,0));var patch=terrain.Patch(scatter.Position(key),840/scale);
                foreach(var root in page.Roots)for(int child=0;child<256;child++)
                {
                    if(!root.AllowedMask.Contains(child))continue;int x=root.CellX%128+child%16,y=root.CellY%128+child/16;
                    if(scatter.TryTreeCandidate(key,x,y,patch,out var tree)&&tree.Variant==root.Tree.Variant&&HumanLocalLife.Angle(tree.Position,centre)*radius<=range)list.Add(tree);
                }
            }
            return list;
        }
        bool Fresh(LocalTerrainSample s,double min=.12,double max=1.5)=>s.Underwater&&(s.WaterKind==LocalWaterKind.River||s.WaterKind==LocalWaterKind.Lake)&&s.WaterSurfaceM-s.ElevationM>=min&&s.WaterSurfaceM-s.ElevationM<=max;
        object Inspect(string name,V centre,int source,bool find)
        {
            var patch=terrain.Patch(centre,1100/scale);var local=patch.Sample(centre);var trees=Trees(centre,300);var eligible=trees.Where(t=>{var m=new TreeMorphology(t.Variant);return Diameter(t)>=.65&&t.HeightM*m.CrownBase*.85>=3&&(m.Form==TreeGrowthForm.BroadCrown||m.Form==TreeGrowthForm.NeedleCrown);}).OrderBy(t=>HumanLocalLife.Angle(t.Position,centre)).ToArray();
            var waterKinds=new Dictionary<string,int>();double maxCover=0;
            for(int y=-5;y<=5;y++)for(int x=-5;x<=5;x++){var s=patch.Sample(Offset(centre,x*45,y*45));string key=s.WaterKind.ToString()+(s.Underwater?" wet":" dry");waterKinds[key]=waterKinds.GetValueOrDefault(key)+1;maxCover=Math.Max(maxCover,s.Forest.Coverage);}
            int nearWater=0,drySites=0,wetSites=0,paths=0;object accepted=null;
            foreach(var tree in eligible.Take(160))
            {
                if(!find)break;
                for(int direction=0;direction<16&&accepted==null;direction++)
                {
                    double a=direction*Math.PI/8;V wet=Offset(tree.Position,Math.Sin(a)*8,Math.Cos(a)*8);
                    if(!Fresh(patch.Sample(wet),.25,1.2))continue;nearWater++;
                    for(int side=0;side<8&&accepted==null;side++)
                    {
                        double b=side*Math.PI/4;var player=Offset(tree.Position,Math.Sin(b)*2.4,Math.Cos(b)*2.4);var bank=Offset(player,-Math.Sin(b)*.8,-Math.Cos(b)*.8);
                        if(patch.Sample(player).Underwater)continue;
                        for(int yawStep=0;yawStep<8&&accepted==null;yawStep++)
                        {
                            double yaw=yawStep*Math.PI/4;bool Dry(V point)
                            {
                                double lo=double.PositiveInfinity,hi=double.NegativeInfinity;
                                foreach(double x in new[]{-.5,0,.5})foreach(double z in new[]{-.5,0,.5})
                                {var s=patch.Sample(Offset(point,Math.Cos(yaw)*x*.65+Math.Sin(yaw)*z*3,-Math.Sin(yaw)*x*.65+Math.Cos(yaw)*z*3));if(s.Underwater)return false;lo=Math.Min(lo,s.ElevationM);hi=Math.Max(hi,s.ElevationM);}return hi-lo<=.25;
                            }
                            bool Water(V point)
                            {foreach(double x in new[]{-.5,0,.5})foreach(double z in new[]{-.5,0,.5})if(!Fresh(patch.Sample(Offset(point,Math.Cos(yaw)*x*.65+Math.Sin(yaw)*z*3,-Math.Sin(yaw)*x*.65+Math.Cos(yaw)*z*3)),.25,1.5))return false;return true;}
                            if(!Dry(bank))continue;drySites++;
                            for(int toward=0;toward<16&&accepted==null;toward++)for(int ring=1;ring<=4&&accepted==null;ring++)
                            {
                                double angle=toward*Math.PI/8,dx=Math.Sin(angle)*ring*1.5,dz=Math.Cos(angle)*ring*1.5;var launch=Offset(bank,dx,dz);
                                if(!Fresh(patch.Sample(launch),.25,1.2)||!Water(launch))continue;wetSites++;
                                double start=patch.Sample(bank).ElevationM;bool clear=true;
                                for(int step=1;step<=20&&clear;step++)
                                {
                                    var at=Offset(bank,dx*step/20,dz*step/20);var g=patch.Sample(at);
                                    if(g.ElevationM>start+.15||Math.Abs(g.ElevationM-start)>.65){clear=false;break;}
                                    double lo=double.PositiveInfinity,hi=double.NegativeInfinity;
                                    foreach(double x in new[]{-.5,0,.5})foreach(double z in new[]{-.5,0,.5}){var s=patch.Sample(Offset(at,Math.Cos(yaw)*x*.65+Math.Sin(yaw)*z*3,-Math.Sin(yaw)*x*.65+Math.Cos(yaw)*z*3));lo=Math.Min(lo,s.ElevationM);hi=Math.Max(hi,s.ElevationM);}clear=hi-lo<=.4;
                                }
                                if(!clear)continue;paths++;
                                bool blocked=trees.Any(t=>t.Id!=tree.Id&&HumanLocalLife.Angle(t.Position,bank)*radius<3.5&&HumanLocalLife.Angle(t.Position,launch)*radius<8);
                                if(blocked)continue;
                                accepted=new{tree=Coordinates(tree.Position),tree.Id,diameter=Diameter(tree),height=tree.HeightM,length=Math.Min(5.5,tree.HeightM*new TreeMorphology(tree.Variant).CrownBase*.85),player=Coordinates(player),bank=Coordinates(bank),launch=Coordinates(launch),yaw=yaw*180/Math.PI,centre=Coordinates(centre),source};
                                File.WriteAllText(Path.Combine(output,"candidate.json"),JsonSerializer.Serialize(accepted,settings));
                            }
                        }
                    }
                }
                if(accepted!=null)break;
            }
            var diameters=trees.Select(Diameter).OrderBy(x=>x).ToArray();
            var row=new{name,source,coordinates=Coordinates(centre),cell=local.Cell,biome=local.Biome.ToString(),forest=local.Forest.Coverage,maxCover,waterKinds,trees=trees.Count,maxDbh=diameters.LastOrDefault(),medianDbh=diameters.Length>0?diameters[diameters.Length/2]:0,eligible=eligible.Length,possibleDbh=Possible(local.Cell),nearWater,drySites,wetSites,paths,accepted,elapsed=timer.Elapsed.TotalSeconds};rows.Add(row);Save();Console.WriteLine(JsonSerializer.Serialize(row));return accepted;
        }
        Console.WriteLine("SCOUT world loaded and terrain prepared "+timer.Elapsed.TotalSeconds.ToString("F2")+"s");
        var old=TerrainMapViewport.FromDegrees(.17930170506363216,117.31300341710354);Inspect("historical-unproven",old,-1,false);
        var shortlist=terrain.Hydrology.Channels.Where(c=>!world.Hydrology.OceanConnected[c.From]&&terrain.Profile(c.From).Forest.Coverage>.25&&Possible(c.From)>=.65&&c.WidthM*scale<100)
            .OrderByDescending(c=>terrain.Profile(c.From).Forest.Coverage*Possible(c.From)/(1+terrain.Profile(c.From).CoarseReliefM/1000d)).ThenBy(c=>Rng.Mix((uint)c.From^41771)).Take(maximum*3).ToArray();
        Console.WriteLine("SCOUT river shortlist="+shortlist.Length);int inspected=0;
        foreach(var channel in shortlist)
        {
            if(inspected++>=maximum)break;var spans=terrain.Amplification?.RiverReach(channel.From);if(spans==null||spans.Length==0)continue;
            var span=spans[spans.Length/2];V centre=((span.A+span.B)*.5).Unit;
            if(Inspect("wooded-river-"+channel.From,centre,channel.From,true)!=null)break;
        }
        Save();Console.WriteLine("SCOUT complete "+timer.Elapsed.TotalSeconds.ToString("F2")+"s");
    }
}
