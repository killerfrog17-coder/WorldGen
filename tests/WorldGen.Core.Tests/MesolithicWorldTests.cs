using System.Diagnostics;
using System.Text.Json;
using WorldGen.Core;
using WorldGen.Serialization;

static class MesolithicWorldTests
{
    public static void Run(string input,string output)
    {
        Directory.CreateDirectory(output);var json=new JsonSerializerOptions{WriteIndented=true};var timer=Stopwatch.StartNew();
        int checks=0;void Check(bool ok,string reason){checks++;if(!ok)throw new Exception(reason);}
        var world=WorldFile.ReadFile(input);world.Prehistory=null;var engine=new Prehistory(world);
        var initial=engine.StartForagers(engine.PrepareForagers());engine.ValidateForagers(initial);
        Check(initial.Foragers.Cohorts.All(c=>Enumerable.Range(43,5).All(k=>c.Knowledge[k]==0&&c.Skill[k]==0&&c.Use[k]==0)),"Later methods must emerge from regional events, not prefilled knowledge");
        var session=new SimulationSession(engine,initial);var timeline=new List<object>();var state=initial;
        void Record()
        {
            var f=state.Foragers;var live=f.Cohorts.Where(c=>ForagerDemography.Present(f,c)>=1).Select(c=>ForagerAdoption.Project(f,c)).ToArray();
            var row=new{year=state.Years,population=live.Sum(c=>ForagerDemography.Present(f,c)),regions=live.Length,events=f.ProcessedEvents,
                naturalDiscoveries=f.Discoveries.Length,newDiscoveries=f.Discoveries.Count(d=>d.Technique>=43),
                stages=live.GroupBy(ForagerDevelopment.Classify).ToDictionary(g=>g.Key.ToString(),g=>g.Count()),
                newTechniqueUse=Enumerable.Range(43,5).Select(k=>new{id=k,ForagerTechnology.All[k].Name,known=live.Count(c=>c.Knowledge[k]>=.5),practised=live.Count(c=>c.Use[k]>=.25),maxUse=live.Select(c=>c.Use[k]).DefaultIfEmpty(0).Max()}).ToArray(),elapsedSeconds=timer.Elapsed.TotalSeconds};
            timeline.Add(row);File.WriteAllText(Path.Combine(output,"progress.json"),JsonSerializer.Serialize(timeline,json));Console.WriteLine(JsonSerializer.Serialize(row));
        }
        Record();world.Prehistory=initial;File.WriteAllBytes(Path.Combine(output,"initial.world"),WorldFile.Write(world));
        for(int year=20000;year<=200000;year+=20000)
        {
            state=session.AdvanceSeconds(year*SimulationTime.Year-session.Seconds,int.MaxValue);engine.ValidateForagers(state);
            Check(state.Years==year&&state.Foragers.Cohorts.Length<=state.Foragers.Districts.Length,"Exact date with region-bounded demographic state");Record();
        }
        world.Prehistory=state;string fixture=Path.GetFullPath(Path.Combine(output,"mesolithic.world"));File.WriteAllBytes(fixture,WorldFile.Write(world));
        var f=state.Foragers;
        var regions=f.Cohorts.Where(c=>ForagerDemography.Present(f,c)>=1).Select(c=>
        {
            var projected=ForagerAdoption.Project(f,c);var d=f.Districts[c.District];
            var e=ForagerBiota.Apply(ForagerEcology.At(world.Recipe.Seed,d,state.Years,world.ElevationM[d.Cell]),f.Biota[d.Id]);
            return new{c.Id,c.District,population=ForagerDemography.Present(f,c),latitude=Math.Asin(d.Center.Z)*180/Math.PI,longitude=Math.Atan2(d.Center.Y,d.Center.X)*180/Math.PI,
                stage=ForagerDevelopment.Classify(projected).ToString(),cultureResidence=f.Cultures[c.Culture].Residence.ToString(),residencePotential=ForagerDevelopment.ResidencePotential(d,e,projected),permanentSupported=ForagerDevelopment.CanMaintainPermanentBase(d,e,projected),
                projected.FoodSecurity,projected.WinterSecurity,e.MeanC,e.WinterC,e.Water,e.Aridity,food=e.Food,seasonality=d.Seasonality,d.GrowingDays,d.Coast,d.River,
                known=projected.Knowledge,use=projected.Use,access=Enumerable.Range(0,ForagerTechnology.Count).Select(k=>ForagerAdoption.Access(projected,k)).ToArray()};
        }).ToArray();
        File.WriteAllText(Path.Combine(output,"regions.json"),JsonSerializer.Serialize(regions,json));
        var techniques=ForagerTechnology.All.Select(t=>new{t.Id,t.Name,firstDiscovery=f.Discoveries.Where(d=>d.Technique==t.Id).Select(d=>(int?)d.Year).Min(),discoveryCount=f.Discoveries.Count(d=>d.Technique==t.Id),known=regions.Count(c=>c.known[t.Id]>=.5),practised=regions.Count(c=>c.use[t.Id]>=.25),maximumUse=regions.Select(c=>c.use[t.Id]).DefaultIfEmpty(0).Max()}).ToArray();
        File.WriteAllText(Path.Combine(output,"techniques.json"),JsonSerializer.Serialize(techniques,json));
        var clock=new HumanLifeClock(SimulationTime.Seconds(state),0,60,1,.1);var planner=new HumanLocalLife(world,engine);
        var terrain=new LocalTerrain(world,horizontalScale:.1);var candidates=new List<object>();
        V Point(double lat,double lon){double a=lat*Math.PI/180,b=lon*Math.PI/180;return new V(Math.Cos(a)*Math.Cos(b),Math.Cos(a)*Math.Sin(b),Math.Sin(a));}
        var targets=new List<(string,double,double)>{("tropical",.179,117.313),("temperate",50d,10d)};
        foreach(var strong in regions.OrderByDescending(c=>c.residencePotential).Take(4))
        {
            var d=f.Districts[strong.District];var admitted=engine.ForagerBandFootprintsNear(state,d.Center,d.RadiusKm*3+100,id=>HumanLocalLife.SpatialAdmission(world.Recipe.Seed,id,.1)).FirstOrDefault();
            if(admitted!=null)targets.Add(("populated-region-"+strong.District,Math.Asin(admitted.Position.Z)*180/Math.PI,Math.Atan2(admitted.Position.Y,admitted.Position.X)*180/Math.PI));
        }
        int permanentSamples=0,longStaySamples=0,durableSamples=0;
        foreach(var target in targets)
        {
            var nearby=planner.Nearby(state,clock,Point(target.Item2,target.Item3),50000).Where(g=>g.Camp!=null).OrderByDescending(g=>g.PermanentBase).ThenByDescending(g=>g.Camp.LongStay).ThenBy(g=>g.DistanceToPlayerM).Take(4);
            foreach(var g in nearby)
            {
                var p=g.Camp.Position;var sample=terrain.Patch(p,200).Sample(p);
                if(g.PermanentBase)permanentSamples++;if(g.Camp.LongStay)longStaySamples++;if(g.Band.Techniques[ForagerDevelopment.DurableDwellings])durableSamples++;
                candidates.Add(new{region=target.Item1,band=g.Band.Id,g.Band.Cohort,g.Band.District,g.Band.Name,g.DistanceToPlayerM,g.PermanentBase,g.Camp.LongStay,
                    latitude=Math.Asin(p.Z)*180/Math.PI,longitude=Math.Atan2(p.Y,p.X)*180/Math.PI,design=g.Camp.Design.ToString(),cover=g.Camp.Cover.ToString(),g.Camp.ShelterAvailable,g.Camp.WaterAccess,
                    sample.Underwater,soilDepthM=sample.Ground.DepthM,groundElevationM=sample.ElevationM,newTech=Enumerable.Range(43,5).Where(k=>g.Band.Techniques[k]).ToArray()});
            }
        }
        File.WriteAllText(Path.Combine(output,"native-candidates.json"),JsonSerializer.Serialize(candidates,json));
        var loaded=WorldFile.ReadFile(fixture);var cold=new Prehistory(loaded);cold.ValidateForagers(loaded.Prehistory);
        Check(loaded.Prehistory.Hash==state.Hash&&loaded.Prehistory.Foragers.Discoveries.Length==f.Discoveries.Length,"Current-version world roundtrip retains regional technology/discovery state");
        Check(engine.AdvanceYears(state,1).Hash==cold.AdvanceYears(loaded.Prehistory,1).Hash,"Cold reload continues the same regional events");
        var summary=new{fixture,sourceGeometry=Path.GetFullPath(input),year=state.Years,hash=state.Hash,checks,elapsedSeconds=timer.Elapsed.TotalSeconds,
            districts=f.Districts.Length,inhabitedRegions=regions.Length,population=regions.Sum(c=>c.population),processedEvents=f.ProcessedEvents,
            stages=regions.GroupBy(c=>c.stage).ToDictionary(g=>g.Key,g=>g.Count()),residenceTypes=regions.GroupBy(c=>c.cultureResidence).ToDictionary(g=>g.Key,g=>g.Count()),
            permanentSupported=regions.Count(c=>c.permanentSupported),maximumResidencePotential=regions.Max(c=>c.residencePotential),strongestResidence=regions.OrderByDescending(c=>c.residencePotential).Take(6).Select(c=>new{c.Id,c.District,c.latitude,c.longitude,c.residencePotential,c.FoodSecurity,c.WinterSecurity,c.food,c.seasonality,c.Water,c.Coast,c.River,c.GrowingDays,
                preservation=c.use[23],storage=c.use[32],grinding=c.use[26],plantProcessing=c.use[27],weirs=c.use[44],durableDwellings=c.use[46]}).ToArray(),
            newTech=techniques.Where(t=>t.Id>=43).ToArray(),nativeCandidates=candidates.Count,permanentSamples,longStaySamples,durableSamples};
        File.WriteAllText(Path.Combine(output,"summary.json"),JsonSerializer.Serialize(summary,json));Console.WriteLine(JsonSerializer.Serialize(summary));
        Check(Enumerable.Range(43,5).All(k=>f.Discoveries.Any(d=>d.Technique==k)),"All appended methods must have real natural innovation records in this bounded run");
        Check(regions.Length>0,"Regional population survives ordinary evolution");
        Console.WriteLine("PASS "+checks+" Mesolithic natural progression, regional bounds and current-version world-save checks; "+fixture);
    }
}
