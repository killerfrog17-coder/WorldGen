using WorldGen.Core;
using WorldGen.Serialization;

static class RegionalNotableDeathTests
{
    public static void ResealFixture(string input,string output)
    {
        if(Path.GetFullPath(input)==Path.GetFullPath(output))throw new ArgumentException("Write the controlled fixture to a different scratch path.");
        var world=WorldFile.ReadFile(input);var state=world.Prehistory;string original=state.Hash;
        if(state.Foragers.NotableDeaths?.Length>0)throw new ArgumentException("This helper only admits an empty new death-exception field.");
        state.Foragers.NotableDeaths=Array.Empty<ForagerPersonRecord>();state.Seal();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);File.WriteAllBytes(output,WorldFile.Write(world));
        File.WriteAllText(output+".reseal.json",System.Text.Json.JsonSerializer.Serialize(new{input,output,originalHash=original,currentHash=state.Hash,world.Stages.Last().Hash,note="Controlled test-fixture reseal with an empty new early-death exception field. No history advance, regeneration or runtime compatibility behavior."}));
        Console.WriteLine("Current-format natural fixture written: "+output);
    }
    public static void Run(string input,string output)
    {
        Directory.CreateDirectory(output);var checks=new List<string>();
        void Check(bool ok,string text){if(!ok)throw new Exception(text);checks.Add("PASS "+text);}
        var world=WorldFile.ReadFile(input);var source=world.Prehistory;var f=source.Foragers;
        var c=f.Cohorts.First(c=>c.Population>=18);int year=(int)(f.Seconds/SimulationTime.Year);
        var polity=new ForagerPolity{Id=0,Serial=1,Culture=c.Culture,CapitalDistrict=c.District,CapitalCohort=c.Id,CapitalBand=((long)(c.Id+1)<<32)|1u,Name="Controlled death test realm",CapitalName="Controlled seat",Government="Ruling house",FoundedYear=year,LastReviewYear=year,RulerSince=year,NextSuccessionYear=year+40,Districts=new[]{c.District},Cohesion=.7,Legitimacy=.7};
        f.NotableDeaths=Array.Empty<ForagerPersonRecord>();f.Polities=new[]{polity};f.NextPolitySerial=2;f.RegionPolity[c.District]=0;f.RegionControl[c.District]=.5;
        var engine=new Prehistory(world);engine.RegisterRegionalOfficeholder(source,polity,year);source.Seal();
        var person=polity.Officeholder.LocalFamily.Single(p=>p.Id==polity.Officeholder.LocalPersonId).Copy();
        var pending=new HumanLocalState();pending.People.Add(new HumanPersonMemory{Person=person.Id,Group=polity.CapitalBand,Health=0,Dead=true,OfficeholderDeath=person.Copy(),OfficeholderDeathSeconds=f.Seconds+6*SimulationTime.Hour,OfficeholderPolity=polity.Id,OfficeholderPolitySerial=polity.Serial});
        var savedPending=WorldJson.Read<HumanLocalState>(WorldJson.Write(pending));savedPending.Validate();
        Check(savedPending.People[0].Dead&&!savedPending.People[0].OfficeholderDeathApplied&&savedPending.People[0].OfficeholderDeath.Id==person.Id&&savedPending.People[0].OfficeholderDeathSeconds==pending.People[0].OfficeholderDeathSeconds,"A saved unacknowledged death retains the exact person and play-history timestamp for replay");
        var session=new SimulationSession(engine,source);var owned=session.AdvanceSeconds(6*SimulationTime.Hour,1024);string before=owned.ComputeHash();
        long due=pending.People[0].OfficeholderDeathSeconds;
        var next=engine.RecordRegionalOfficeholderDeath(owned,polity.Id,polity.Serial,person,due);var successor=next.Foragers.Polities[polity.Id];
        Check(!ReferenceEquals(next,owned)&&owned.ComputeHash()==before&&owned.Foragers.Polities[polity.Id].Officeholder.LocalPersonId==person.Id,"Applying the death creates a new publication without mutating the previous worker/session input");
        Check(next.Foragers.NotableDeaths.Length==1&&next.Foragers.NotableDeaths[0].Id==person.Id&&next.Foragers.NotableDeaths[0].DeathYear==due/(double)SimulationTime.Year,"Only the consequential notable death is recorded, at its actual timestamp");
        Check(successor.Officeholder!=null&&successor.Officeholder.LocalPersonId!=person.Id&&successor.Officeholder.LocalPerson.BirthYear+18<=due/(double)SimulationTime.Year&&successor.Officeholder.LocalPerson.DeathYear>due/(double)SimulationTime.Year&&successor.Ruler==successor.Officeholder.Name,"The current ruler becomes a different real living adult immediately after the owned publication");
        var residents=engine.ForagerBand(next,c.Id,0,new[]{0},due/(double)SimulationTime.Year);
        Check(residents.Members.All(p=>p.Id!=person.Id)&&residents.Members.Any(p=>p.Id==successor.Officeholder.LocalPersonId),"Normal household generation excludes the dead ruler and includes the actual successor");
        Check(ReferenceEquals(engine.RecordRegionalOfficeholderDeath(next,polity.Id,polity.Serial,person,due),next),"Replaying the same saved death is idempotent and creates no additional succession");
        engine.Validate(next);var resumed=new SimulationSession(engine,next);Check(resumed.Seconds==due,"The changed state remains a valid owned simulation-session input");
        world.Prehistory=next;string path=Path.Combine(output,"notable-death.world");File.WriteAllBytes(path,WorldFile.Write(world));var cold=WorldFile.ReadFile(path).Prehistory;
        Check(cold.Foragers.NotableDeaths[0].Id==person.Id&&cold.Foragers.NotableDeaths[0].DeathYear==next.Foragers.NotableDeaths[0].DeathYear&&cold.Foragers.Polities[polity.Id].Officeholder.LocalPersonId==successor.Officeholder.LocalPersonId,"Current world save/cold-read preserves the exact early death and successor");
        var patch=RegionalPublication.Between(owned,next);using var bytes=new MemoryStream();using(var writer=new BinaryWriter(bytes,System.Text.Encoding.UTF8,true))RegionalWire.Write(writer,patch);bytes.Position=0;using var reader=new BinaryReader(bytes);var applied=RegionalWire.Read<RegionalPublication>(reader).Apply(owned);
        Check(applied.ComputeHash()==next.ComputeHash(),"Worker publication transport retains the death exception and successor without losing the action");
        File.WriteAllLines(Path.Combine(output,"checks.txt"),checks);Console.WriteLine("Regional notable death bridge PASS "+checks.Count);
    }
}
