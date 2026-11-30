using WorldGen.Core;
using WorldGen.Serialization;

static class RegionalAncestryTests
{
    public static void Run(string input,string output)
    {
        Directory.CreateDirectory(output);var checks=new List<string>();
        void Check(bool ok,string why){if(!ok)throw new Exception(why);checks.Add("PASS "+why);}
        var a=new ForagerCohort{Id=0,Culture=0,Lineage=0,Admixture=new[]{1d,0},Appearance=Enumerable.Repeat(.2,HumanPhenotypes.Count).ToArray()};
        var b=new ForagerCohort{Id=1,Culture=1,Lineage=1,Admixture=new[]{0d,1},Appearance=Enumerable.Repeat(.8,HumanPhenotypes.Count).ToArray()};
        ForagerDemography.SetPopulation(a,1000);ForagerDemography.SetPopulation(b,10000);
        var f=new ForagerState{Cohorts=new[]{a,b},Lineages=new[]{new HomininLineage{Id=0,GenerationYears=27,SeparationYears=300000},new HomininLineage{Id=1,GenerationYears=28,SeparationYears=400000}},Cultures=new[]{new ForagerCulture{MarriageMobility=.7},new ForagerCulture{MarriageMobility=.6}},SpeciesShares=new[]{1d,0,0,1d}};
        var compatibility=ForagerAncestry.Compatibility(f);var edge=new ForagerExchange{A=0,B=1,Strength=.5,Hostility=.1};
        var beforeA=a.Copy();var beforeB=b.Copy();var species=(double[])f.SpeciesShares.Clone();
        double number=ForagerAncestry.ExchangeContact(f,a,b,compatibility,600,edge);
        Check(number>0&&number<=200&&Math.Abs(a.Admixture[1]*a.Population-(1-b.Admixture[1])*b.Population)<1e-9,"Unequal neighbouring populations exchange equal absolute ancestry amounts with a bounded review flow.");
        Check(Enumerable.Range(0,2).All(k=>Math.Abs(beforeA.Population*beforeA.Admixture[k]+beforeB.Population*beforeB.Admixture[k]-a.Population*a.Admixture[k]-b.Population*b.Admixture[k])<1e-9),"Contact exchange conserves each ancestry component rather than independently rounding or renormalizing populations.");
        Check(Enumerable.Range(0,HumanPhenotypes.Count).All(k=>Math.Abs(beforeA.Population*beforeA.Appearance[k]+beforeB.Population*beforeB.Appearance[k]-a.Population*a.Appearance[k]-b.Population*b.Appearance[k])<1e-9)&&a.Appearance.Last()>.2,"Inherited appearance exchange includes all existing trait channels and conserves their population-weighted means.");
        Check(a.Population==1000&&b.Population==10000&&f.SpeciesShares.SequenceEqual(species)&&a.Lineage==0&&b.Lineage==1&&a.Admixture.All(x=>x>=0&&x<=1)&&Math.Abs(a.Admixture.Sum()-1)<1e-12&&Math.Abs(b.Admixture.Sum()-1)<1e-12,"Interbreeding changes ancestry without moving people, relabeling species or privileging the player lineage.");
        string unchanged=WorldJson.Write(f);edge.Hostility=1;
        Check(ForagerAncestry.ExchangeContact(f,a,b,compatibility,600,edge)==0&&WorldJson.Write(f)==unchanged,"Absent peaceful contact produces no hidden ancestry exchange.");

        var world=WorldFile.ReadFile(input);var engine=new Prehistory(world);var start=world.Prehistory;
        long duration=1001*SimulationTime.Year+12345;string original=start.ComputeHash();
        var full=engine.AdvanceSeconds(start,duration);
        Check(full.Foragers.Cohorts.Any(c=>c.Population>=1&&Enumerable.Range(0,full.Foragers.Lineages.Length).Any(k=>Math.Abs(c.Admixture[k]-full.Foragers.SpeciesShare(c,k))>1e-9)),"The active regional culture/contact events actually exchange genetic ancestry separately from migration-only species membership.");
        var middle=engine.AdvanceSeconds(start,SimulationTime.Year+999);world.Prehistory=middle;
        string saved=Path.Combine(output,"contact-middle.world");File.WriteAllBytes(saved,WorldFile.Write(world));var cold=WorldFile.ReadFile(saved);
        var resumed=new Prehistory(cold).AdvanceSeconds(cold.Prehistory,SimulationTime.Seconds(start)+duration-SimulationTime.Seconds(cold.Prehistory));
        Check(full.Hash==resumed.Hash&&full.ComputeHash()==resumed.ComputeHash(),"Caller splitting and current-version cold save/resume preserve the same ordered contact ancestry history.");
        Check(start.ComputeHash()==original,"Contact writes leave the published input checkpoint immutable.");
        engine.ValidateForagers(full);File.WriteAllLines(Path.Combine(output,"checks.txt"),checks);
        Console.WriteLine("Regional contact ancestry PASS "+checks.Count);
    }
}
