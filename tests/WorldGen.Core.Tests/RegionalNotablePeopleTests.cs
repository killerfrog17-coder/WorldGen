using System.Diagnostics;
using WorldGen.Core;
using WorldGen.Serialization;

static class RegionalNotablePeopleTests
{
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
        Check(office.LocalPerson.Household==original.Household&&office.LocalPerson.Mother==original.Mother&&office.LocalPerson.Father==original.Father&&StateHash.Compute(office.LocalPerson.Phenotype)==StateHash.Compute(original.Phenotype),"Household, kin and native body lineage match the original person");
        Check(polity.Ruler==original.Name&&polity.NextSuccessionYear==Math.Min(year+50,(int)Math.Ceiling(original.DeathYear)),"Regional ruler name and succession respect the real person's lifespan");
        ForagerNotablePeople.Validate(polity);
        var local=engine.ForagerBand(state,polity.CapitalCohort,ordinal,new[]{0},year+.25).Members.Single(p=>p.Id==office.LocalPersonId);
        Check(local.Name==original.Name&&local.AgeYears==year+.25-original.BirthYear&&local.Role.Contains(polity.Name)&&StateHash.Compute(local.Phenotype)==StateHash.Compute(original.Phenotype),"Ordinary local household query retains the same named, aging, clothed-body identity and public role");
        Check(ForagerNotablePeople.AtBand(f,polity.CapitalBand,original.DeathYear)==null&&ForagerNotablePeople.PersonAt(office,original.DeathYear)==null,"A deceased officeholder cannot be generated as a living public figure");
        var detached=polity.Copy();detached.Officeholder.LocalPerson.Appearance[0]+=.01;detached.Officeholder.LocalFamily[0].BirthYear-=1;
        Check(detached.Officeholder.LocalPerson.Appearance[0]!=office.LocalPerson.Appearance[0]&&detached.Officeholder.LocalFamily[0].BirthYear!=office.LocalFamily[0].BirthYear,"Polity copies detach the real person, body arrays and family records");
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
        var watch=Stopwatch.StartNew();
        for(int i=0;i<100;i++){polity.Successions++;polity.NextSuccessionYear=year+50;engine.RegisterRegionalOfficeholder(state,polity,year);}
        watch.Stop();double per=watch.Elapsed.TotalMilliseconds/100;
        File.WriteAllLines(Path.Combine(output,"checks.txt"),receipts);
        File.WriteAllText(Path.Combine(output,"timing.txt"),"100 actual officeholder accessions: "+watch.Elapsed.TotalMilliseconds.ToString("F2")+"ms; "+per.ToString("F3")+"ms/accession. Current source, shared CPU workload, not whole-history throughput.\n");
        polity.Government=government;
        Console.WriteLine("Regional notable identities PASS "+receipts.Count+"; "+per.ToString("F3")+"ms/accession");
    }
}
