using System.Diagnostics;
using WorldGen.Core;
using WorldGen.Serialization;

static class RegionalNotablePeopleTests
{
    public static void Deposition(string input,string output)
    {
        Directory.CreateDirectory(output);var checks=new List<string>();void Check(bool ok,string text){if(!ok)throw new Exception(text);checks.Add("PASS "+text);}
        var world=WorldFile.ReadFile(input);var state=world.Prehistory;var f=state.Foragers;var engine=new Prehistory(world);double years=f.Seconds/(double)SimulationTime.Year;
        var chosen=f.Polities.Where(p=>p.EndedYear<0&&p.Officeholder!=null).Select(p=>(Polity:p,Residents:engine.ForagerBand(state,p.CapitalCohort,unchecked((int)(uint)p.CapitalBand)-1,new[]{0},years)))
            .First(x=>x.Residents.Members.Count(p=>p.AgeYears>=18&&p.DeathYear>years)>=2);
        var old=chosen.Polity.Officeholder.Copy();string oldIdentity=WorldJson.Write(old.LocalPerson),deaths=WorldJson.Write(f.NotableDeaths);
        var replacement=chosen.Polity.Copy();replacement.Successions++;replacement.RulerSince=(int)years;replacement.NextSuccessionYear=(int)years+40;
        engine.RegisterRegionalOfficeholder(state,replacement,(int)years,years,old.LocalPersonId);
        Check(replacement.Officeholder!=null&&replacement.Officeholder.LocalPersonId!=old.LocalPersonId&&chosen.Residents.Members.Any(p=>p.Id==replacement.Officeholder.LocalPersonId&&p.AgeYears>=18&&p.DeathYear>years),"Deposition appoints another actual living adult from the same ordinary household rather than rebinding the deposed person.");
        Check(WorldJson.Write(chosen.Polity.Officeholder.LocalPerson)==oldIdentity&&WorldJson.Write(f.NotableDeaths)==deaths,"Office loss changes neither the previous person's real life dates nor the sparse death records.");
        f.Polities[replacement.Id]=replacement;
        var after=engine.ForagerBand(state,replacement.CapitalCohort,unchecked((int)(uint)replacement.CapitalBand)-1,new[]{0},years);
        Check(after.Members.Any(p=>p.Id==old.LocalPersonId&&p.DeathYear==old.LocalPerson.DeathYear)&&after.Members.Any(p=>p.Id==replacement.Officeholder.LocalPersonId),"Normal household reconstruction retains the living former officeholder alongside the actual successor.");
        var saved=WorldJson.Read<ForagerPolity>(WorldJson.Write(replacement));
        Check(saved.Officeholder.LocalPersonId==replacement.Officeholder.LocalPersonId&&saved.Officeholder.LocalPerson.DeathYear==replacement.Officeholder.LocalPerson.DeathYear,"Current saved political identity preserves the actual successor and their unchanged lifespan.");
        File.WriteAllLines(Path.Combine(output,"checks.txt"),checks);Console.WriteLine("Actual regional office deposition PASS "+checks.Count);
    }
    public static void Run(string input,string output)
    {
        Directory.CreateDirectory(output);var receipts=new List<string>();
        void Check(bool ok,string text){if(!ok)throw new Exception(text);receipts.Add("PASS "+text);}
        var world=WorldFile.ReadFile(input);var state=world.Prehistory;var engine=new Prehistory(world);var f=state.Foragers;
        // A controlled office around a real generated household tests identity
        // independently from the natural political-formation audit.
        ForagerPolity polity;
        if(f.Polities.Any(p=>p.EndedYear<0))polity=f.Polities.Where(p=>p.EndedYear<0).OrderByDescending(p=>p.Districts.Length).First();
        else
        {
            var c=f.Cohorts.First(c=>c.Population>=18);
            polity=new ForagerPolity{Id=0,Serial=1,CapitalDistrict=c.District,CapitalCohort=c.Id,CapitalBand=((long)(c.Id+1)<<32)|1u,Culture=c.Culture,Name="Controlled test realm",CapitalName="Controlled seat",Districts=new[]{c.District}};
            f.Polities=new[]{polity};f.RegionPolity[c.District]=0;f.NextPolitySerial=2;
        }
        int year=(int)(f.Seconds/SimulationTime.Year),ordinal=unchecked((int)(uint)polity.CapitalBand)-1;
        var before=engine.ForagerBand(state,polity.CapitalCohort,ordinal,new[]{0},year);
        var actual=before.Members.Where(p=>p.AgeYears>=18&&p.DeathYear>year).ToDictionary(p=>p.Id,p=>p.Copy());
        string government=polity.Government;polity.Government="Ruling house";polity.RulerSince=year;polity.NextSuccessionYear=year+50;
        engine.RegisterRegionalOfficeholder(state,polity,year);var office=polity.Officeholder;
        Check(office!=null&&actual.ContainsKey(office.LocalPersonId),"Officeholder is an actual deterministically sampled adult, not an additional invented resident");
        var original=actual[office.LocalPersonId];
        Check(office.Name==original.Name&&office.LocalPerson.Name==original.Name&&office.LocalPerson.Female==original.Female&&office.LocalPerson.BirthYear==original.BirthYear&&office.LocalPerson.DeathYear==original.DeathYear,"Name, sex and exact life dates match the original resident");
        Check(office.LocalPerson.Household==original.Household&&office.LocalPerson.Mother==original.Mother&&office.LocalPerson.Father==original.Father&&office.LocalPerson.Phenotype==null&&office.LocalPerson.Skills.Length==0&&office.LocalAppearance.SequenceEqual(f.Cohorts[polity.CapitalCohort].Appearance),"Global office stores exact household identity and ancestral means without generating a body or skills");
        Check(polity.Ruler==original.Name&&polity.NextSuccessionYear==Math.Min(year+50,(int)Math.Ceiling(original.DeathYear)),"Regional ruler name and succession respect the real person's lifespan");
        ForagerNotablePeople.Validate(polity);
        string unobserved=StateHash.Compute(office);int unobservedSuccession=polity.NextSuccessionYear;
        var local=engine.ForagerBand(state,polity.CapitalCohort,ordinal,new[]{0},year+.25).Members.Single(p=>p.Id==office.LocalPersonId);
        Check(local.Name==original.Name&&local.AgeYears==year+.25-original.BirthYear&&local.Role.Contains(polity.Name)&&StateHash.Compute(local.Phenotype)==StateHash.Compute(original.Phenotype),"Ordinary local household query retains the same named, aging, clothed-body identity and public role");
        Check(StateHash.Compute(office)==unobserved&&polity.NextSuccessionYear==unobservedSuccession&&office.LocalPerson.Phenotype==null,"Encountering the real person changes no published identity, lifespan, next succession or global body payload");
        Check(ForagerNotablePeople.AtBand(f,polity.CapitalBand,original.DeathYear)==null&&ForagerNotablePeople.PersonAt(office,original.DeathYear)==null,"A deceased officeholder cannot be generated as a living public figure");
        var detached=polity.Copy();detached.Officeholder.LocalAppearance[0]+=.01;detached.Officeholder.LocalFamily[0].BirthYear-=1;
        Check(detached.Officeholder.LocalAppearance[0]!=office.LocalAppearance[0]&&detached.Officeholder.LocalFamily[0].BirthYear!=office.LocalFamily[0].BirthYear,"Polity copies detach the real person, ancestral means and birth records");
        var decoded=WorldJson.Read<ForagerPolity>(WorldJson.Write(polity));
        Check(StateHash.Compute(decoded)==StateHash.Compute(polity),"Current JSON retains exact officeholder identity, family and body");
        using(var data=new MemoryStream())
        {
            using(var writer=new BinaryWriter(data,System.Text.Encoding.UTF8,true))RegionalWire.Write(writer,polity);
            data.Position=0;using var reader=new BinaryReader(data);var transported=RegionalWire.Read<ForagerPolity>(reader);
            Check(StateHash.Compute(transported)==StateHash.Compute(polity),"History worker transport retains the same real officeholder");
        }
        string snapshot=Path.Combine(output,"officeholder.world");File.WriteAllBytes(snapshot,WorldFile.Write(world));var restored=WorldFile.ReadFile(snapshot);
        Check(StateHash.Compute(restored.Prehistory.Foragers.Polities[polity.Id].Officeholder)==StateHash.Compute(office),"Normal current-version world save and cold read retain the bound public person");
        var council=polity.Copy();council.Government="Council";council.Ruler="Council of "+council.Name;council.NextSuccessionYear=year+25;
        engine.RegisterRegionalOfficeholder(state,council,year);
        Check(council.Ruler=="Council of "+council.Name&&council.Officeholder.Name!=council.Ruler&&council.Officeholder.LocalPerson.Role.StartsWith("Council convenor"),"A council has a real named convenor without turning its collective title into a human name");
        var childLives=new List<double>();var adultLives=new List<double>();bool inverse=true;
        for(long id=1;id<=128;id++)foreach(bool adult in new[]{false,true})
        {
            double life=ForagerLifeHistory.Lifetime(73422,id,adult);double probability=Rng.Value(73422,"individual-lifetime",unchecked((int)id^(int)(id>>32)))*(adult?ForagerLifeHistory.Survival(18):1);
            inverse&=life>=(adult?18:0)&&life<=100&&Math.Abs(ForagerLifeHistory.Survival(life)-probability)<1e-7;
            (adult?adultLives:childLives).Add(life);
        }
        Check(inverse&&childLives.Count(v=>v<5)>15&&childLives.Count(v=>v<5)<80&&adultLives.Average()>35&&adultLives.Average()<75,"Shared analytical life table retains infant mortality, adult conditioning and consistent inverse probabilities");
        var watch=Stopwatch.StartNew();
        for(int i=0;i<100;i++){polity.Successions++;polity.NextSuccessionYear=year+50;engine.RegisterRegionalOfficeholder(state,polity,year);}
        watch.Stop();double per=watch.Elapsed.TotalMilliseconds/100;
        File.WriteAllLines(Path.Combine(output,"checks.txt"),receipts);
        File.WriteAllText(Path.Combine(output,"timing.txt"),"100 actual officeholder accessions: "+watch.Elapsed.TotalMilliseconds.ToString("F2")+"ms; "+per.ToString("F3")+"ms/accession. Current source, shared CPU workload, not whole-history throughput.\n");
        polity.Government=government;
        Console.WriteLine("Regional notable identities PASS "+receipts.Count+"; "+per.ToString("F3")+"ms/accession");
    }
}
