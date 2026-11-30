using System.Text.Json;
using WorldGen.Core;
using WorldGen.Serialization;

static class SettlementHierarchyTests
{
    public static void Run(string input,string output)
    {
        Directory.CreateDirectory(output);var checks=new List<string>();
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks.Add("PASS "+message);}
        foreach(double population in new[]{12d,34,100,3200.75,20000.5,100000.25,1000000.5})
        foreach(double target in new[]{35d,120,250,350,600,6000,12000})
        {
            int count=Prehistory.SettledCommunityCount(population,target);
            var sizes=Enumerable.Range(0,count).Select(i=>Prehistory.SettledCommunityPeople(42,7,population,count,i,target)).ToArray();
            if(sizes.Sum(p=>(long)p)!=(long)Math.Floor(population)||sizes.Any(p=>p<0))throw new Exception("Nonconserving rank allocation at "+population+" / "+target);
        }
        Check(true,"Small, village and urban rank distributions partition the exact finite population without negative communities.");
        int ruralCount=Prehistory.SettledCommunityCount(3200.75,120);
        var rural=Enumerable.Range(0,ruralCount).Select(i=>Prehistory.SettledCommunityPeople(42,7,3200.75,ruralCount,i,120)).ToArray();
        Check(rural.Min()>=35&&rural.Max()<=250&&rural.Distinct().Count()>3,"Small settled-forager villages retain varied ordinary sizes rather than urban concentration.");
        var district=new ForagerDistrict{Productivity=900,CropSuitability=Enumerable.Repeat(.8,6).ToArray(),HerdOpportunity=.8};
        var culture=new ForagerCulture{Residence=ForagerResidence.SettledVillage,ChildcareCooperation=.8};
        var iron=new ForagerCohort{Id=7,FoodSecurity=.95,Connectivity=.8,Use=Enumerable.Repeat(1d,ForagerTechnology.Count).ToArray()};
        iron.Use[ForagerDevelopment.MedievalConstruction]=.2-1e-8;var medieval=iron.Copy();medieval.Use[ForagerDevelopment.MedievalConstruction]=.2+1e-8;
        Check(ForagerDevelopment.Classify(iron)==ForagerDevelopmentStage.IronAge&&ForagerDevelopment.Classify(medieval)==ForagerDevelopmentStage.Medieval,"The regression crosses the actual former Iron-to-Medieval classification threshold with a tiny practice change.");
        double targetA=Prehistory.SettledCommunityTarget(42,district,iron,culture),targetB=Prehistory.SettledCommunityTarget(42,district,medieval,culture);
        const double populationNow=100000;int countA=Prehistory.SettledCommunityCount(populationNow,targetA),countB=Prehistory.SettledCommunityCount(populationNow,targetB);
        var before=Enumerable.Range(0,countA).Select(i=>Prehistory.SettledCommunityPeople(42,7,populationNow,countA,i,targetA)).ToArray();
        var after=Enumerable.Range(0,countB).Select(i=>Prehistory.SettledCommunityPeople(42,7,populationNow,countB,i,targetB)).ToArray();
        Check(before.Any(p=>p>=5000)&&countA==countB&&before.SequenceEqual(after),"The same five-thousand-plus-person town and every other addressed settlement survive an era-label transition unchanged.");
        var cooperationErrors=new List<double>();
        foreach(double available in new[]{.002,.01,.04})
        {
            double exact=before.Sum(people=>{double lambda=people*.65*available;return people*(1-Math.Exp(-lambda)*(1+lambda));})/populationNow;
            double approximate=Prehistory.SettledCooperationShare(42,7,populationNow,countA,targetA,available,.65);
            cooperationErrors.Add(Math.Abs(exact-approximate));
        }
        Check(cooperationErrors.Max()<.03,"Fixed-rank cooperation quadrature agrees within three percentage points with the complete population-weighted distribution across sparse and common specialists.");
        Check(Prehistory.SettledCooperationShare(42,7,0,0,targetA,.01,.65)==0&&Prehistory.SettledCooperationShare(42,7,populationNow,countA,targetA,0,.65)==0&&Prehistory.SettledCooperationShare(42,7,populationNow,countA,targetA,.01,0)==0&&new[]{1d,100,1000000}.All(p=>{double q=Prehistory.SettledCooperationShare(42,7,p,Prehistory.SettledCommunityCount(p,120),120,.01,.65);return double.IsFinite(q)&&q>=0&&q<=1;}),"Empty specialist/adult/population pools contribute zero and cooperation shares stay finite within zero and one.");
        var near=iron.Copy();near.Use[ForagerDevelopment.IronAgriculture]-=1e-6;
        double targetNear=Prehistory.SettledCommunityTarget(42,district,near,culture);
        Check(Enumerable.Range(0,countA).All(i=>Math.Abs(Prehistory.SettledCommunityPeople(42,7,populationNow,countA,i,targetNear)-before[i])<=2),"A tiny productive-practice change moves at most individual people, with no city-to-village cutoff.");
        var unsupported=iron.Copy();unsupported.FoodSecurity=.3;
        Check(Prehistory.SettledCommunityTarget(42,district,unsupported,culture)<400,"Advanced craft techniques alone cannot concentrate unsupported food-insecure regions into cities.");

        // One controlled population on actual saved geography; no full-history
        // generation, village ledger, physical people or city meshes are needed.
        var world=WorldFile.ReadFile(input);var state=world.Prehistory.Copy();world.Prehistory=state;var f=state.Foragers;
        var cohort=f.Cohorts.Where(c=>c.Population>=1).OrderByDescending(c=>f.Districts[c.District].AreaKm2).First();
        ForagerDemography.SetPopulation(cohort,populationNow);cohort.FoodSecurity=.95;cohort.Connectivity=.8;
        f.PopulationAt[cohort.District]=f.Seconds;f.Cultures[cohort.Culture].Residence=ForagerResidence.SettledVillage;
        f.Districts=(ForagerDistrict[])f.Districts.Clone();var d=f.Districts[cohort.District]=f.Districts[cohort.District].Copy();d.Productivity=900;d.CropSuitability=Enumerable.Repeat(.8,6).ToArray();d.HerdOpportunity=.8;
        cohort.Use=Enumerable.Repeat(1d,ForagerTechnology.Count).ToArray();cohort.Knowledge=(double[])cohort.Use.Clone();
        f.Adoption[cohort.District]=new ForagerAdoptionPlan{Knowledge=cohort.Use.Select(AdoptionCurve.Fixed).ToArray(),Access=cohort.Use.Select(AdoptionCurve.Fixed).ToArray(),Use=cohort.Use.Select(AdoptionCurve.Fixed).ToArray()};
        var engine=new Prehistory(world);string hash=state.ComputeHash();
        var complete=engine.ForagerSettlementSites(state).Where(s=>s.Cohort==cohort.Id).ToArray();
        var overview=engine.ForagerSettlementSites(state,true).Where(s=>s.Cohort==cohort.Id).ToArray();
        Check(complete.Sum(s=>(long)s.Population)==(long)Math.Floor(ForagerDemography.Present(f,cohort))&&complete.Select(s=>s.Band).Distinct().Count()==complete.Length,"A complete projection on actual saved geography has each exact finite-population address once.");
        Check(complete.Any(s=>s.Population>600)&&complete.Where(s=>s.Population>600).All(s=>overview.Any(m=>m.Band==s.Band))&&overview.Length<complete.Length/10,"The direct major-only prefix includes all actual cities without enumerating the rural census.");
        Check(state.ComputeHash()==hash,"Settlement projections neither mutate history nor introduce a village ledger.");
        ForagerDemography.SetPopulation(cohort,120000);
        var grown=engine.ForagerSettlementSites(state).Where(s=>s.Cohort==cohort.Id).ToArray();
        Check(grown.Length>complete.Length&&complete.Zip(grown,(a,b)=>a.Band==b.Band&&a.Name==b.Name&&a.Position.Equals(b.Position)).All(x=>x),"Population growth adds only a suffix of direct addresses without moving or renaming surviving centres.");
        File.WriteAllLines(Path.Combine(output,"checks.txt"),checks);
        File.WriteAllText(Path.Combine(output,"hierarchy.json"),JsonSerializer.Serialize(new{checks=checks.Count,cooperationAbsoluteErrors=cooperationErrors,oldThresholdIron=targetA,oldThresholdMedieval=targetB,before=before.Take(12),after=after.Take(12),projectedSites=complete.Length,overviewSites=overview.Length,grownSites=grown.Length},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Settlement hierarchy PASS "+checks.Count);
    }
}
