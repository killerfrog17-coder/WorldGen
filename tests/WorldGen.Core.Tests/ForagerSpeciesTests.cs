using WorldGen.Core;
using WorldGen.Serialization;

static class ForagerSpeciesTests
{
    public static void Run(string input,string output)
    {
        Directory.CreateDirectory(output);var checks=new List<string>();void Check(bool ok,string why){if(!ok)throw new Exception(why);checks.Add("PASS "+why);}
        var world=WorldFile.ReadPlanetaryFile(input);var history=new Prehistory(world);var state=history.StartForagers(history.PrepareForagers());world.Prehistory=state;var f=state.Foragers;
        int sapiens=Array.FindIndex(f.Lineages,l=>l.PlayerSpecies),archaic=Array.FindIndex(f.Lineages,l=>!l.PlayerSpecies);
        Check(sapiens>=0&&archaic>=0,"The case uses actual distinct generated human species.");
        var c=f.Cohorts.Where(c=>ForagerSpeciesTechnology.Share(f,c)>0).OrderByDescending(c=>c.Population).First();
        var original=f.Adoption[c.District];ForagerDemography.SetPopulation(c,20000);f.PopulationAt[c.District]=f.Seconds;c.FoodSecurity=.95;c.Connectivity=.8;c.Lineage=archaic;
        f.InitialPopulation=f.Cohorts.Sum(p=>p.Population+p.Deaths-p.Births);f.Cultures[c.Culture].Residence=ForagerResidence.SettledVillage;
        Array.Clear(f.SpeciesShares,c.District*f.Lineages.Length,f.Lineages.Length);f.SpeciesShares[c.District*f.Lineages.Length+sapiens]=.2;f.SpeciesShares[c.District*f.Lineages.Length+archaic]=.8;
        c.Knowledge=Enumerable.Repeat(1d,ForagerTechnology.Count).ToArray();c.Skill=(double[])c.Knowledge.Clone();c.Use=(double[])c.Knowledge.Clone();
        f.Adoption[c.District]=new ForagerAdoptionPlan{Knowledge=c.Knowledge.Select(AdoptionCurve.Fixed).ToArray(),Access=c.Knowledge.Select(AdoptionCurve.Fixed).ToArray(),Use=c.Knowledge.Select(AdoptionCurve.Fixed).ToArray(),OriginalKnowledge=original.OriginalKnowledge,OriginalSkill=original.OriginalSkill,OriginalUse=original.OriginalUse};
        Check(ForagerSpeciesTechnology.Share(f,c)==.2&&ForagerSpeciesTechnology.Population(f,c)==4000&&c.Admixture[sapiens]>.99,"Biological membership, majority label and genetic ancestry remain separate; actual sapiens minority is counted.");
        int total=history.ForagerBandCount(state,c),advanced=history.ForagerSapiensBandCount(state,c);
        int sapPeople=Enumerable.Range(0,advanced).Sum(i=>history.ForagerCommunityPeople(state,c,i));int otherPeople=Enumerable.Range(advanced,total-advanced).Sum(i=>history.ForagerCommunityPeople(state,c,i));
        Check(advanced>0&&total>advanced&&sapPeople==4000&&otherPeople==16000,"Finite local community ranges conserve each species' actual population instead of filling archaic cities with a shared regional headcount.");
        var village=history.ForagerBand(state,c.Id,0,new[]{0});var band=history.ForagerBand(state,c.Id,advanced,new[]{0});
        Check(village.Lineage==sapiens&&village.Residence==ForagerResidence.SettledVillage&&village.Techniques[ForagerDevelopment.IronForging]&&band.Lineage==archaic&&band.Residence==ForagerResidence.ResidentialMobility&&!band.Techniques[ForagerDevelopment.IronForging]&&!band.RoutineTechniques[ForagerDevelopment.Cultivation],"Only actual sapiens communities receive advanced homes and methods; co-occupying archaic bands keep their original mobile toolkit.");
        Check(Enumerable.Range(0,ForagerTechnology.Count).All(k=>ForagerSpeciesTechnology.AncestralMethod(k)||band.Members.All(p=>p.Skills[k]==0&&p.Knowledge[k]==0)),"Archaic individuals do not obtain advanced personal knowledge or equipment through the shared regional culture.");
        Check(history.ForagerBandOrdinal(state,band.Id)==advanced&&history.ForagerBandIdentity(state,c,advanced)==band.Id,"Stable biological band identity decodes through the ordinary local resident query.");
        var otherId=band.Id;var otherHome=band.Home;f.SpeciesShares[c.District*f.Lineages.Length+sapiens]=.3;f.SpeciesShares[c.District*f.Lineages.Length+archaic]=.7;
        var shifted=history.ForagerBand(state,c.Id,history.ForagerSapiensBandCount(state,c),new[]{0});
        Check(shifted.Id==otherId&&shifted.Home.Equals(otherHome),"Changing the sapiens range does not renumber or move an existing archaic band's home.");
        f.SpeciesShares[c.District*f.Lineages.Length+sapiens]=.2;f.SpeciesShares[c.District*f.Lineages.Length+archaic]=.8;
        var footprint=history.ForagerBandFootprintsNear(state,band.Position,.01).Single(p=>p.Id==band.Id);
        Check(footprint.Lineage==band.Lineage&&footprint.People==band.People&&footprint.Residence==band.Residence&&footprint.Techniques.SequenceEqual(band.Techniques)&&footprint.RoutineTechniques.SequenceEqual(band.RoutineTechniques)&&footprint.Members.Length==0,"Lightweight streaming footprints agree with full actual species, population and practice without constructing people.");
        var planner=new HumanLocalLife(world,history);var clock=new HumanLifeClock(f.Seconds,0,60,1,.1);var group=planner.Group(state,clock,c.Id,advanced);
        Check(group!=null&&planner.Residents(group).Lineage==archaic&&group.Band.Residence==ForagerResidence.ResidentialMobility,"Ordinary local-life reconstruction uses the same biological band address and mobile residence.");
        var d=f.Districts[c.District];var e=ForagerEcology.At(world.Recipe.Seed,d,0,world.ElevationM[d.Cell]);var projected=ForagerAdoption.Project(f,c);
        var mixed=ForagerEcology.Livelihood(d,e,f.Lineages[archaic],projected,f.Cultures[c.Culture],f.Resources[d.Id],true);
        var basic=ForagerEcology.Livelihood(d,e,f.Lineages[archaic],ForagerSpeciesTechnology.Ancestral(f,c),f.Cultures[c.Culture],f.Resources[d.Id],true);
        Check(double.IsFinite(mixed.Capacity)&&mixed.Capacity>0&&basic.Capacity>0&&mixed.CultivationShare+mixed.HerdingShare<=.2+.000001&&basic.CultivationShare==0&&basic.HerdingShare==0,"Mixed food support respects actual farming population and preserves the independent original wild-food livelihood.");
        var environment=ForagerEcology.At(world.Recipe.Seed,d,0,world.ElevationM[d.Cell]);
        f.SpeciesShares[c.District*f.Lineages.Length+sapiens]=0;f.SpeciesShares[c.District*f.Lineages.Length+archaic]=1;
        var before=f.Adoption[c.District];var rejected=ForagerAdoption.Review(world.Recipe.Seed,f,c,d,environment,f.Cultures[c.Culture],1000000000,Enumerable.Repeat(1d,ForagerTechnology.Count).ToArray(),out var inventions);
        Check(ReferenceEquals(before,rejected)&&inventions==null&&ForagerAdoption.Project(f,c).Use[ForagerDevelopment.IronForging]==0&&history.ForagerSapiensBandCount(state,c)==0&&!ForagerPolities.Eligible(f,c.District,new ForagerPoliticalSite(village.Id,c.Id,5000,"False city")),"Neither huge elapsed time, advanced teaching nor a false large marker creates archaic technology or a state.");
        f.SpeciesShares[c.District*f.Lineages.Length+sapiens]=.2;f.SpeciesShares[c.District*f.Lineages.Length+archaic]=.8;
        // A minority still learns: the primary lineage/ancestry is never the gate.
        var learns=c.Copy();learns.Knowledge[ForagerDevelopment.IronForging]=learns.Skill[ForagerDevelopment.IronForging]=learns.Use[ForagerDevelopment.IronForging]=0;
        var held=f.Adoption[c.District];f.Adoption[c.District]=ForagerAdoption.Seed(learns);
        var taught=ForagerAdoption.Review(world.Recipe.Seed,f,learns,d,environment,f.Cultures[c.Culture],1000,Enumerable.Repeat(1d,ForagerTechnology.Count).ToArray(),out _);
        Check(taught.Knowledge[ForagerDevelopment.IronForging].To>0,"Actual sapiens learners remain eligible even when the cohort's majority label is another species.");
        var donor=f.Cohorts.First(other=>other.Id!=c.Id);var donorPlan=f.Adoption[donor.District];var donorShares=Enumerable.Range(0,f.Lineages.Length).Select(k=>f.SpeciesShare(donor,k)).ToArray();
        for(int k=0;k<f.Lineages.Length;k++)f.SpeciesShares[donor.District*f.Lineages.Length+k]=k==sapiens?1:0;f.Adoption[donor.District]=held;
        var merged=ForagerAdoption.Merge(f,c,donor,20000,2000);
        Check(Math.Abs(merged.Knowledge[ForagerDevelopment.IronForging].From-1d/3)<1e-12&&ReferenceEquals(merged.OriginalKnowledge,f.Adoption[c.District].OriginalKnowledge),"Migration merges the4000 existing sapiens learners with2000 actual incoming sapiens, preserving the immutable original toolkit before biological shares update.");
        for(int k=0;k<f.Lineages.Length;k++)f.SpeciesShares[donor.District*f.Lineages.Length+k]=donorShares[k];f.Adoption[donor.District]=donorPlan;f.Adoption[c.District]=held;
        state.Seal();history.ValidateForagers(state);string file=Path.Combine(output,"mixed-species.world");File.WriteAllBytes(file,WorldFile.Write(world));var cold=WorldFile.ReadFile(file);
        Check(cold.Prehistory.ComputeHash()==state.ComputeHash()&&cold.Prehistory.Foragers.Adoption[c.District].OriginalKnowledge.SequenceEqual(original.OriginalKnowledge)&&new Prehistory(cold).ForagerBand(cold.Prehistory,c.Id,advanced,new[]{0}).Id==band.Id,"Current normal cold save preserves the exact history, ancestral toolkit and stable local species identity.");
        string runtime=Path.Combine(output,"mixed-species.runtime");RegionalWire.WriteWorldSnapshot(runtime,world);
        var wire=RegionalWire.ReadWorldSnapshot(runtime);Check(wire.Prehistory.ComputeHash()==state.ComputeHash(),"The existing worker world transport preserves the same current mixed-species history.");
        File.WriteAllLines(Path.Combine(output,"checks.txt"),checks);Console.WriteLine("Species technology PASS "+checks.Count);
    }
}
