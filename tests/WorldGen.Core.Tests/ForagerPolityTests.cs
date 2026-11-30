using WorldGen.Core;
using WorldGen.Presentation;
using WorldGen.Serialization;

static class ForagerPolityTests
{
    public static void Run()
    {
        int checks=0;void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
        ForagerState Fixture()
        {
            var f=new ForagerState{Districts=Enumerable.Range(0,5).Select(i=>new ForagerDistrict{Id=i,Cell=i,Cells=new[]{i},AreaKm2=1000}).ToArray(),PopulationAt=new long[5],RegionResidents=Enumerable.Range(0,5).ToArray(),CellDistrict=Enumerable.Range(0,5).ToArray(),
                Cultures=Enumerable.Range(0,5).Select(i=>new ForagerCulture{Id=i,Name="Community "+i,Residence=ForagerResidence.SettledVillage,GuestAccess=1,FoodSharing=.7,ExchangeOpenness=.8,PrestigeCompetition=.5}).ToArray()};
            f.Cohorts=Enumerable.Range(0,5).Select(i=>{var c=new ForagerCohort{Id=i,District=i,Culture=i,FoodSecurity=1,Connectivity=.8,Knowledge=Enumerable.Repeat(.9,ForagerTechnology.Count).ToArray(),Skill=Enumerable.Repeat(.3,ForagerTechnology.Count).ToArray(),Use=Enumerable.Repeat(.9,ForagerTechnology.Count).ToArray(),Speech=ForagerAffiliations.Single(0),Traditions=ForagerAffiliations.Single(0)};ForagerDemography.SetPopulation(c,20000);return c;}).ToArray();
            for(int i=0;i<4;i++){f.Districts[i].Passages=new[]{new ForagerPassage{To=i+1,FromCell=i,ToCell=i+1,DistanceM=i==3?10000000:100000}}.Concat(i==0?Array.Empty<ForagerPassage>():new[]{new ForagerPassage{To=i-1,FromCell=i,ToCell=i-1,DistanceM=100000}}).ToArray();}
            f.Districts[4].Passages=new[]{new ForagerPassage{To=3,FromCell=4,ToCell=3,DistanceM=10000000}};ForagerPolities.Initialize(f);return f;
        }
        ForagerPoliticalSite Site(int d)=>new ForagerPoliticalSite(((long)(d+1)<<32)|1u,d,2000,"Town "+d);
        void Review(ForagerState f,int region,int year,int elapsed=100)
        {ForagerPolities.Review(f,73421,region,year,elapsed,Site,p=>p.DistanceM/1000d,_=>{},_=>{},(_,_,_)=>{});}
        var f=Fixture();Check(ForagerPolities.CanFound(f,0,Site(0)),"Supported actual advanced settlement and ordinary food stores admit state formation");
        var oral=f.Copy();oral.Cohorts[0].Use[ForagerDevelopment.WrittenAccounts]=0;
        Check(ForagerPolities.CanFound(oral,0,Site(0)),"Strong exchange, stores and coordination can support government without imposing universal script use");
        var nonmetal=oral.Copy();foreach(int k in new[]{ForagerDevelopment.NativeCopper,ForagerDevelopment.CopperSmelting,ForagerDevelopment.CopperCasting,ForagerDevelopment.TinSourcing,ForagerDevelopment.BronzeAlloying,ForagerDevelopment.BronzeCasting,ForagerDevelopment.BloomerySmelting,ForagerDevelopment.IronForging})nonmetal.Cohorts[0].Use[k]=0;
        Check(ForagerDevelopment.Classify(nonmetal.Cohorts[0])==ForagerDevelopmentStage.Neolithic&&ForagerPolities.CanFound(nonmetal,0,Site(0)),"Food, substantial settled centres and actual coordination can support nonmetallurgical states without a universal Bronze or writing gate");
        var rumor=f.Copy();Array.Clear(rumor.Cohorts[0].Use,0,ForagerTechnology.Count);
        Check(!ForagerPolities.CanFound(rumor,0,Site(0)),"Knowing technologies without practicing a productive lifeway cannot create a state");
        var famine=f.Copy();famine.Cohorts[0].FoodSecurity=.4;
        Check(!ForagerPolities.CanFound(famine,0,Site(0))&&!ForagerPolities.CanFound(f,0,new ForagerPoliticalSite(Site(0).Band,0,100,"Small camp")),"Neither food insecurity nor an invented city inferred from a small camp admits government");
        string populationHash=StateHash.Compute(f.Cohorts);int year=100;
        for(;year<=5000&&f.Polities.Length==0;year+=100)Review(f,0,year);
        Check(f.Polities.Length==1&&ForagerPolities.Owner(f,0)==0&&f.Polities[0].CapitalBand==Site(0).Band,"A stochastic formation produces a stable procedural capital and reciprocal regional ownership");
        Check(StateHash.Compute(f.Cohorts)==populationHash&&f.Cohorts.Sum(c=>c.Population)==100000,"Political formation never creates another population ledger or changes existing people");
        var country=f.Polities[0];var reign=country.Copy();var reignState=f.ClockCopy();ForagerPolities.AdvanceRulers(reignState,reign,73421,reign.NextSuccessionYear+250);
        Check(reign.Successions>=4&&reign.Serial==country.Serial&&reign.EndedYear<0&&reign.Districts.SequenceEqual(country.Districts),"Several independent reigns can succeed while the same country and territory continue");
        Check(country.Successions==0&&f.RulerSuccessions==0,"A projected or copied succession does not mutate the published original");
        var a=f.EventCopy();var b=f.EventCopy();for(int step=0;step<20;step++){int at=year+step*100;Review(a,0,at);Review(b,0,at);}
        Check(StateHash.Compute(a)==StateHash.Compute(b),"Identical sparse political opportunities replay deterministically");
        Check(f.Polities[0].Districts.Length==1&&f.RegionPolity.Skip(1).All(x=>x<0),"Event copies leave the earlier ownership and country record unchanged");
        Check(a.RegionPolity[4]<0&&a.Polities.Where(p=>p.EndedYear<0).All(p=>p.Districts.Length<=ForagerPolities.MaximumDistricts),"A remote route outside administrative reach remains unruled and membership stays bounded");
        Check(StateHash.Compute(a.Cohorts)==populationHash,"Peaceful administration and ruler changes preserve regional demography");
        var saved=WorldJson.Read<ForagerState>(WorldJson.Write(a));
        Check(saved.RegionPolity.SequenceEqual(a.RegionPolity)&&saved.Polities[0].CapitalBand==a.Polities[0].CapitalBand&&saved.Copy().Polities[0]!=saved.Polities[0],"Current save/load and deep copies retain political balances, membership and capital identities");
        var snapshot=new PrehistoryState{Version="prehistory-8",Foragers=a,Paleolithic=new PaleolithicState(),Society=new SocietyState{Cultures=a.Cultures.Select(c=>new CultureIdentity{Id=c.Id,Name=c.Name}).ToArray()}};
        var maps=ForagerMaps.For(snapshot);Check(maps.Polity(0)==a.RegionPolity[0]&&maps.Legend(HistoryOverlay.States,"Default").Length==a.Polities.Count(p=>p.EndedYear<0),"State map and legend expose actual active governments");
        Check(HistoricalMapSnapshot.For(snapshot).Polity(0)==a.RegionPolity[0]&&ForagerView.Card(snapshot,0,HistoryOverlay.States,null).Title==a.Polities[a.RegionPolity[0]].Name,"Snapshot borders and selection share the same current country");
        var before=snapshot.Copy();before.Foragers.Seconds=0;var after=before.Copy();after.Foragers.RegionControl[0]=.52;after.Foragers.Polities[0].Treasury+=1;after.Foragers.Seconds=SimulationTime.Year;
        var delta=RegionalPublication.Between(before,after);using var memory=new MemoryStream();using(var writer=new BinaryWriter(memory,System.Text.Encoding.UTF8,true))RegionalWire.WritePacket(writer,delta);memory.Position=0;
        using var reader=new BinaryReader(memory,System.Text.Encoding.UTF8,true);var received=RegionalWire.ReadPacket<RegionalPublication>(reader);var applied=received.Apply(before);
        Check(applied.Foragers.RegionControl[0]==.52&&applied.Foragers.Polities[0].Treasury==after.Foragers.Polities[0].Treasury&&before.Foragers.RegionControl[0]!=.52,"Worker publication carries political changes without mutating the input snapshot");
        var bounded=Fixture();var retired=country.Copy();retired.EndedYear=year;int limit=Math.Max(8,bounded.Districts.Length*2);
        bounded.Polities=Enumerable.Range(0,limit).Select(i=>{var p=retired.Copy();p.Id=i;p.Serial=i+1;p.EndedYear=year+i;return p;}).ToArray();bounded.NextPolitySerial=limit+1;
        for(int step=0;step<50&&ForagerPolities.Owner(bounded,0)<0;step++)Review(bounded,0,year+100+step*100);
        Check(bounded.Polities.Length==limit&&ForagerPolities.Owner(bounded,0)>=0&&bounded.Polities.Any(p=>p.Serial==limit+1),"A new country reuses a bounded retired slot while retaining a distinct historical serial");
        var longRun=Fixture();var retiredSerials=new HashSet<long>();var durations=new List<int>();string peopleBefore=StateHash.Compute(longRun.Cohorts);
        for(int at=100;at<=20000;at+=100)
        {
            for(int region=0;region<5;region++)Review(longRun,region,at);
            foreach(var p in longRun.Polities)if(p.EndedYear>=0&&retiredSerials.Add(p.Serial))durations.Add(p.EndedYear-p.FoundedYear);
        }
        durations.Sort();
        Check(durations.Count>=10&&durations.Distinct().Count()>=4&&durations[durations.Count/2]>100&&durations[durations.Count/2]<3000,"Ordinary succession disputes produce varied institutional lifetimes instead of eternal prosperous governments or universal one-generation collapse");
        Check(longRun.RulerSuccessions>longRun.StatesEnded*3&&durations.Max()>500,"Most ordinary reign changes preserve institutions and some governments survive for many generations");
        Check(StateHash.Compute(longRun.Cohorts)==peopleBefore&&longRun.NextPolitySerial>longRun.Polities.Length&&longRun.Polities.Length<=Math.Max(8,longRun.Districts.Length*2),"Political turnover preserves existing people and reuses bounded country records rather than retaining every historical government");
        Console.WriteLine("PASS "+checks+" regional political foundation checks; ended duration median="+durations[durations.Count/2]+" max="+durations.Max());
    }
}
