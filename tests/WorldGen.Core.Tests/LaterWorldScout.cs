using System.Text.Json;
using WorldGen.Core;
using WorldGen.Serialization;

static class LaterWorldScout
{
    public static void Progression(string output,int seed,int detail,int end,string input=null)
    {
        Directory.CreateDirectory(output);var recipe=new Recipe{Seed=seed};WorldPresets.Apply("Continents",recipe);recipe.Detail=detail;
        var watch=System.Diagnostics.Stopwatch.StartNew();var world=input==null?new WorldPipeline().Generate(recipe):Path.GetExtension(input).Equals(".runtime",StringComparison.OrdinalIgnoreCase)?RegionalWire.ReadWorldSnapshot(input):WorldFile.ReadPlanetaryFile(input);double readSeconds=watch.Elapsed.TotalSeconds;
        seed=world.Recipe.Seed;detail=world.Recipe.Detail;double phase=watch.Elapsed.TotalSeconds;var history=new Prehistory(world);
        var metrics=new Dictionary<string,(long items,double milliseconds,double maximumBatch,int batches)>();
        history.WorkObserver=m=>{metrics.TryGetValue(m.Stage,out var prior);metrics[m.Stage]=(prior.items+m.Items,prior.milliseconds+m.Milliseconds,Math.Max(prior.maximumBatch,m.Milliseconds),prior.batches+1);};
        var state=history.StartForagers(history.PrepareForagers());world.Prehistory=state;double prepareSeconds=watch.Elapsed.TotalSeconds-phase;
        phase=watch.Elapsed.TotalSeconds;File.WriteAllBytes(Path.Combine(output,"initial.world"),WorldFile.Write(world));double initialSaveSeconds=watch.Elapsed.TotalSeconds-phase,advanceSeconds=0,validationAndReportSeconds=0;
        var summaries=new List<object>();bool capturedIron=false;double inventorCheckpointSeconds=0;
        foreach(int year in new[]{0,50000,100000,150000,190000,200000,210000,230000,250000,300000,400000,500000,700000}.Where(y=>y<=end).Append(end).Distinct().OrderBy(y=>y))
        {
            phase=watch.Elapsed.TotalSeconds;var priorIron=capturedIron?null:state.Copy();inventorCheckpointSeconds+=watch.Elapsed.TotalSeconds-phase;
            phase=watch.Elapsed.TotalSeconds;if(year>state.Years)history.AdvanceRegionalExclusive(state,year*SimulationTime.Year-state.Foragers.Seconds);advanceSeconds+=watch.Elapsed.TotalSeconds-phase;
            if(!capturedIron&&state.Foragers.Discoveries.FirstOrDefault(d=>d.Technique==ForagerDevelopment.IronForging) is ForagerDiscovery firstIron)
            {
                phase=watch.Elapsed.TotalSeconds;string original=state.ComputeHash();
                RegionalInventorTests.CaptureNaturalCheckpoint(world,priorIron,firstIron,Path.Combine(output,"live-iron-contributor"));
                if(state.ComputeHash()!=original)throw new Exception("Live inventor checkpoint capture mutated the main natural timeline.");
                capturedIron=true;inventorCheckpointSeconds+=watch.Elapsed.TotalSeconds-phase;
            }
            phase=watch.Elapsed.TotalSeconds;try{history.ValidateForagers(state);}catch(Exception error)
            {File.WriteAllText(Path.Combine(output,"validation-failure.json"),WorldJson.Write(new{year,error=error.ToString(),state.Foragers.Polities}));throw;}
            var f=state.Foragers;
            if(f.Polities.Any(p=>p.EndedYear<0&&p.NextSuccessionYear*SimulationTime.Year<f.Seconds))throw new Exception("A known active succession was postponed past the person's term/death while waiting for an administrative review.");
            var rows=f.Cohorts.Where(c=>ForagerDemography.Present(f,c)>=1).Select(raw=>
            {
                var c=ForagerAdoption.Project(f,raw);var d=f.Districts[c.District];var culture=f.Cultures[c.Culture];var e=ForagerBiota.Apply(ForagerEcology.At(seed,d,year,world.ElevationM[d.Cell]),f.Biota[d.Id]);
                var production=ForagerProduction.Evaluate(d,e,c,culture);var life=ForagerEcology.Livelihood(d,e,f.Lineages[c.Lineage],c,culture,f.Resources[d.Id],true);double target=Prehistory.SettledCommunityTarget(seed,d,c,culture),population=ForagerDemography.Present(f,raw),sapiensPopulation=ForagerSpeciesTechnology.Population(f,raw);int count=history.ForagerSapiensBandCount(state,c);
                int capital=culture.Residence==ForagerResidence.SettledVillage?Prehistory.SettledCommunityPeople(seed,c.Id,sapiensPopulation,count,0,target):0;
                var site=new ForagerPoliticalSite(((long)(c.Id+1)<<32)|1u,c.Id,capital,"audit");
                return new{c.Id,c.District,c.Lineage,population,sapiensPopulation,stage=ForagerDevelopment.Classify(c).ToString(),residence=culture.Residence.ToString(),c.FoodSecurity,c.ResourcePressure,c.Connectivity,d.Productivity,d.AreaKm2,d.River,d.Water,d.Aridity,d.SummerC,d.WinterC,d.CropSuitability,d.CropBufferedFraction,production.Cultivation,production.Herding,life.CultivationShare,life.HerdingShare,life.Capacity,permanent=ForagerDevelopment.CanMaintainPermanentBase(d,e,c),target,count,capital,administration=ForagerPolities.Administration(c),eligible=ForagerPolities.Eligible(f,c.District,site),canFound=ForagerPolities.CanFound(f,c.District,site),known=c.Knowledge,use=c.Use};
            }).ToArray();
            var summary=new{year,seed,detail,cap=f.DevelopmentCap.ToString(),elapsed=watch.Elapsed.TotalSeconds,population=rows.Sum(r=>r.population),regions=rows.Length,glacialIce=PaleolithicRules.Climate(seed,year,0).Ice,
                lineages=Enumerable.Range(0,f.Lineages.Length).Select(k=>new{k,f.Lineages[k].Name,f.Lineages[k].ScientificName,f.Lineages[k].PlayerSpecies,
                    speciesPopulation=rows.Sum(r=>r.population*f.SpeciesShare(f.Cohorts[r.Id],k)),speciesRegions=rows.Count(r=>r.population*f.SpeciesShare(f.Cohorts[r.Id],k)>=1),
                    geneticAncestryPopulation=rows.Sum(r=>r.population*f.Cohorts[r.Id].Admixture[k]),geneticAncestryRegions=rows.Count(r=>r.population*f.Cohorts[r.Id].Admixture[k]>=1),
                    primaryRegionPopulation=rows.Where(r=>r.Lineage==k).Sum(r=>r.population),primaryRegions=rows.Count(r=>r.Lineage==k)}).ToArray(),
                stages=rows.GroupBy(r=>r.stage).ToDictionary(g=>g.Key,g=>g.Count()),residences=rows.GroupBy(r=>r.residence).ToDictionary(g=>g.Key,g=>g.Count()),
                settledPeople=rows.Where(r=>r.residence==ForagerResidence.SettledVillage.ToString()).Sum(r=>r.sapiensPopulation),cityRegions=rows.Count(r=>r.capital>600),eligible=rows.Count(r=>r.eligible),canFound=rows.Count(r=>r.canFound),states=f.Polities.Count(p=>p.EndedYear<0),f.StatesEnded,f.RulerSuccessions,
                polities=f.Polities.Where(p=>p.EndedYear<0).Select(p=>new{p.Serial,p.Name,p.FoundedYear,age=year-p.FoundedYear,districts=p.Districts.Length,p.Conquests,p.Dynasty,p.Successions,p.Administration,p.Cohesion}).ToArray(),
                methods=Enumerable.Range(0,ForagerTechnology.Count).Select(k=>new{k,ForagerTechnology.All[k].Name,firstDiscovery=f.Discoveries.Where(d=>d.Technique==k).Select(d=>d.Year).DefaultIfEmpty(-1).Min(),known=rows.Count(r=>r.known[k]>.01),practiced=rows.Count(r=>r.use[k]>.25),max=rows.Select(r=>r.use[k]).DefaultIfEmpty(0).Max()}).ToArray()};
            summaries.Add(summary);File.WriteAllText(Path.Combine(output,"summary.json"),JsonSerializer.Serialize(summaries,new JsonSerializerOptions{WriteIndented=true}));
            File.WriteAllText(Path.Combine(output,"year-"+year+".json"),JsonSerializer.Serialize(rows));
            Console.WriteLine("Year "+year+": "+rows.Length+" occupied, "+summary.population.ToString("0")+" people, "+summary.cityRegions+" city regions, "+summary.states+" states; "+watch.Elapsed.TotalSeconds.ToString("0.0")+"s");
            validationAndReportSeconds+=watch.Elapsed.TotalSeconds-phase;
        }
        phase=watch.Elapsed.TotalSeconds;world.Prehistory=state;File.WriteAllBytes(Path.Combine(output,"final.world"),WorldFile.Write(world));double finalSaveSeconds=watch.Elapsed.TotalSeconds-phase;
        File.WriteAllText(Path.Combine(output,"work-summary.json"),JsonSerializer.Serialize(new{readSeconds,prepareSeconds,initialSaveSeconds,advanceSeconds,validationAndReportSeconds,inventorCheckpointSeconds,finalSaveSeconds,totalSeconds=watch.Elapsed.TotalSeconds,
            note="Shared CPU functional test harness; observer overhead included. Maximum is a checkpoint's process-batch duration, not a worst individual event or frame.",
            stages=metrics.OrderBy(p=>p.Key).Select(p=>new{stage=p.Key,items=p.Value.items,milliseconds=p.Value.milliseconds,maximumBatchMilliseconds=p.Value.maximumBatch,batches=p.Value.batches}).ToArray()},new JsonSerializerOptions{WriteIndented=true}));
    }
    public static void Politics(string input,string output)=>WritePolitics(WorldFile.ReadFile(input),output);
    static void WritePolitics(World world,string output)
    {
        var state=world.Prehistory;var f=state.Foragers;
        var active=f.Polities.Where(p=>p.EndedYear<0).Select(p=>new{p.Serial,p.Name,p.FoundedYear,age=state.Years-p.FoundedYear,p.Successions,p.Dynasty,p.Conquests,
            scale=ForagerPolities.Scale(f,p),districts=p.Districts.Length,areaKm2=p.Districts.Sum(d=>f.Districts[d].AreaKm2),population=ForagerPolities.Population(f,p),p.Administration,p.Cohesion,p.Legitimacy,p.Exhaustion,p.Treasury,
            reachKm=ForagerPolities.ReachKm(f,p),maxRouteCost=p.Districts.Select(d=>f.RegionPolityCost[d]).DefaultIfEmpty(0).Max()}).ToArray();
        var ended=f.Polities.Where(p=>p.EndedYear>=0).Select(p=>new{p.Serial,p.FoundedYear,p.EndedYear,lifetime=p.EndedYear-p.FoundedYear,p.Successions,p.Dynasty,p.Conquests,districts=p.Districts.Length,areaKm2=p.Districts.Sum(d=>f.Districts[d].AreaKm2)}).ToArray();
        string Reason(ForagerEvent e)=>e.Text.Contains("contested transfer")?"contested-office-fracture":e.Text.Contains("Food, fiscal")?"food-fiscal-administrative":e.Text.Contains("No occupied administrative")?"no-capital":e.Text.Contains("conquered")?"conquered":e.Text.Contains("last administered")?"last-district-lost":"other";
        var collapses=f.Events.Where(e=>e.Kind==ForagerEventKind.StateCollapse).ToArray();
        File.WriteAllText(output,JsonSerializer.Serialize(new{scope="Read-only existing saved history; retained ended polities are a recent bounded sample, not all historical governments. Ended subject populations were not recorded. Current states are right-censored.",year=state.Years,f.StatesEnded,f.RulerSuccessions,totalPopulation=f.Cohorts.Sum(c=>ForagerDemography.Present(f,c)),f.Districts.Length,
            retainedPolities=f.Polities.Length,active,ended,journal=new{events=f.Events.Length,firstYear=f.Events.Select(e=>e.Seconds/(double)SimulationTime.Year).DefaultIfEmpty(0).Min(),lastYear=f.Events.Select(e=>e.Seconds/(double)SimulationTime.Year).DefaultIfEmpty(0).Max(),kinds=f.Events.GroupBy(e=>e.Kind).ToDictionary(g=>g.Key.ToString(),g=>g.Count()),collapseReasons=collapses.GroupBy(Reason).ToDictionary(g=>g.Key,g=>g.Count()),samples=collapses.Take(12).Select(e=>new{year=e.Seconds/(double)SimulationTime.Year,e.Text}).ToArray()}},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Political audit active="+active.Length+" retained-ended="+ended.Length+" all-ended="+f.StatesEnded+" successions="+f.RulerSuccessions);
    }
    public static void PoliticalExtension(string input,string output,int years)
    {
        Directory.CreateDirectory(output);var watch=System.Diagnostics.Stopwatch.StartNew();var world=WorldFile.ReadFile(input);var history=new Prehistory(world);var before=world.Prehistory.Foragers;
        double readSeconds=watch.Elapsed.TotalSeconds;WritePolitics(world,Path.Combine(output,"before.json"));long ended=before.StatesEnded,successions=before.RulerSuccessions,serial=before.NextPolitySerial;
        watch.Restart();var next=history.AdvanceYears(world.Prehistory,years);double advanceSeconds=watch.Elapsed.TotalSeconds;history.ValidateForagers(next);world.Prehistory=next;
        WritePolitics(world,Path.Combine(output,"after.json"));File.WriteAllBytes(Path.Combine(output,"final.world"),WorldFile.Write(world));var f=next.Foragers;
        File.WriteAllText(Path.Combine(output,"receipt.json"),JsonSerializer.Serialize(new{scope="One actual saved late-history extension under repaired coalition continuity; not an old/new timing comparison",input,year=next.Years,years,readSeconds,advanceSeconds,ended=f.StatesEnded-ended,formed=f.NextPolitySerial-serial,successions=f.RulerSuccessions-successions,active=f.Polities.Count(p=>p.EndedYear<0),next.Hash},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Late political extension year="+next.Years+" ended="+(f.StatesEnded-ended)+" formed="+(f.NextPolitySerial-serial)+" successions="+(f.RulerSuccessions-successions)+" advance="+advanceSeconds.ToString("F3"));
    }
    public static void Geography(string input,string output)
    {
        var world=WorldFile.ReadFile(input);var state=world.Prehistory;var f=state.Foragers;var history=new Prehistory(world);double year=state.Years;
        var live=f.Cohorts.Where(c=>ForagerDemography.Present(f,c)>=1).ToArray();var occupied=live.Select(c=>c.District).ToHashSet();
        var reference=live.OrderByDescending(c=>ForagerDemography.Present(f,c)).First();var probe=ForagerAdoption.Project(f,reference);var culture=f.Cultures[reference.Culture];
        var environments=f.Districts.Select(d=>ForagerBiota.Apply(ForagerEcology.At(world.Recipe.Seed,d,year,world.ElevationM[d.Cell]),f.Biota[d.Id])).ToArray();
        var potential=f.Districts.Select(d=>ForagerEcology.Livelihood(d,environments[d.Id],f.Lineages[reference.Lineage],probe,culture,f.Resources[d.Id],true)).ToArray();
        var suitable=potential.Select(p=>p.Capacity>=80&&p.WinterSecurity>=.08).ToArray();var seen=new bool[suitable.Length];var components=new List<object>();
        for(int start=0;start<seen.Length;start++)
        {
            if(seen[start]||!suitable[start])continue;var queue=new Queue<int>();var members=new List<int>();queue.Enqueue(start);seen[start]=true;
            while(queue.Count>0)
            {
                int at=queue.Dequeue();members.Add(at);var d=f.Districts[at];
                foreach(var p in d.Passages)
                {
                    if(seen[p.To]||!suitable[p.To]||!ForagerPassages.Open(world.Recipe.Seed,p,d,environments[at],environments[p.To],probe,true))continue;
                    seen[p.To]=true;queue.Enqueue(p.To);
                }
            }
            components.Add(new{regions=members.Count,areaKm2=members.Sum(i=>f.Districts[i].AreaKm2),occupied=members.Count(occupied.Contains),ids=members.Take(20).ToArray()});
        }
        var rejected=new Dictionary<string,int>();var frontier=new List<object>();var closedWater=new List<object>();void Count(string reason){rejected.TryGetValue(reason,out int n);rejected[reason]=n+1;}
        foreach(var source in live)
        {
            var c=ForagerAdoption.Project(f,source);var d=f.Districts[c.District];var e=environments[d.Id];
            foreach(var paths in d.Passages.GroupBy(p=>p.To).Where(g=>!occupied.Contains(g.Key)))
            {
                var pass=paths.FirstOrDefault(p=>ForagerPassages.Open(world.Recipe.Seed,p,d,e,environments[p.To],c,true));
                if(pass==null)
                {
                    Count(paths.Any(p=>p.Sea)?"closed-water-route":"closed-land-route");
                    if(paths.Any(p=>p.Sea)&&closedWater.Count<30)closedWater.Add(new{source=c.District,target=paths.Key,minimumWaterM=paths.Where(p=>p.Sea).Min(p=>p.WaterDistanceM>0?p.WaterDistanceM:p.DistanceM),boatAccess=ForagerAdoption.Access(c,30),dugoutAccess=ForagerAdoption.Access(c,45),navigationAccess=ForagerAdoption.Access(c,78)});
                    continue;
                }
                if(c.Adults<18||c.Population<45){Count("source-too-small");continue;}
                double cost=ForagerPassages.TravelCostKm(pass,e,environments[pass.To]);
                if(c.FrontierKm<Math.Min(d.RadiusKm,cost*.35)){Count("frontier-distance");continue;}
                var target=f.Districts[pass.To];var life=ForagerEcology.Livelihood(target,environments[pass.To],f.Lineages[c.Lineage],c,f.Cultures[c.Culture],f.Resources[pass.To],true);
                string reason=life.Capacity<80?"food-capacity-under80":life.WinterSecurity<.08?"winter-security-under08":"potential-ready-before-keyed-trial";Count(reason);
                if(frontier.Count<20)frontier.Add(new{source=c.District,target=target.Id,reason,cost,c.FrontierKm,target.AreaKm2,life.Capacity,life.WinterSecurity,target.SummerC,target.WinterC});
            }
        }
        var tech=new[]{23,25,26,27,28,32,44,45,46,47,48,49,50,51}.Select(k=>new{k,ForagerTechnology.All[k].Name,known=live.Count(c=>ForagerAdoption.Project(f,c).Knowledge[k]>.01),
            meanUse=live.Sum(c=>ForagerAdoption.Project(f,c).Use[k]*ForagerDemography.Present(f,c))/live.Sum(c=>ForagerDemography.Present(f,c)),
            meanDemand=live.Sum(c=>ForagerTechnology.Demand(f.Districts[c.District],environments[c.District],ForagerAdoption.Project(f,c),k,f.Cultures[c.Culture])*ForagerDemography.Present(f,c))/live.Sum(c=>ForagerDemography.Present(f,c))}).ToArray();
        File.WriteAllText(output,JsonSerializer.Serialize(new{scope="Read-only current-world geography and actual migration admission; components use the largest actual resident's current toolkit, not a claim of all-lineage equivalence",recipe=JsonSerializer.Deserialize<JsonElement>(WorldJson.Write(world.Recipe)),actualCellCount=world.Surface.Cells.Length,year,totalDistricts=f.Districts.Length,totalDistrictArea=f.Districts.Sum(d=>d.AreaKm2),occupied=occupied.Count,occupiedArea=f.Districts.Where(d=>occupied.Contains(d.Id)).Sum(d=>d.AreaKm2),
            reference=reference.Id,referenceLineage=f.Lineages[reference.Lineage].Name,hospitableRegions=suitable.Count(x=>x),hospitableArea=f.Districts.Where(d=>suitable[d.Id]).Sum(d=>d.AreaKm2),components,rejected,frontier,closedWater,tech},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Geography actual cells="+world.Surface.Cells.Length+" districts="+f.Districts.Length+" occupied="+occupied.Count+" hospitable="+suitable.Count(x=>x));
    }
    public static void Run(string input,string output)
    {
        Directory.CreateDirectory(output);var world=WorldFile.ReadFile(input);var state=world.Prehistory;var f=state.Foragers;var history=new Prehistory(world);var life=new HumanLocalLife(world,history);
        var clock=new HumanLifeClock(SimulationTime.Seconds(state),0,60,365.2425/24,.1);var candidates=new List<object>();
        foreach(var c in f.Cohorts.Where(c=>c.Population>=1&&f.Cultures[c.Culture].Residence==ForagerResidence.SettledVillage))
        {
            var projected=ForagerAdoption.Project(f,c);if(ForagerDevelopment.Classify(projected)<ForagerDevelopmentStage.BronzeAge)continue;
            for(int ordinal=0;ordinal<Math.Min(3,history.ForagerBandCount(state,c));ordinal++)
            {
                var group=life.Group(state,clock,c.Id,ordinal);if(group.Band.People<=600)continue;
                double lat=Math.Asin(group.Camp.Position.Z)*180/Math.PI,lon=Math.Atan2(group.Camp.Position.Y,group.Camp.Position.X)*180/Math.PI;
                candidates.Add(new{cohort=c.Id,ordinal,population=group.Band.People,slots=group.Band.HouseholdSlotCount,era=group.Camp.BuildingEra,wall=group.Camp.Wall.ToString(),flat=group.Camp.FlatRoof,regionStage=ForagerDevelopment.Classify(projected).ToString(),lat,lon,admitted=group.Band.People>600||HumanLocalLife.SpatialAdmission(world.Recipe.Seed,group.Band.Id,.1)});
            }
        }
        File.WriteAllText(Path.Combine(output,"town-candidates.json"),JsonSerializer.Serialize(candidates,new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Unmodified regional town candidates: "+candidates.Count);
    }
}
