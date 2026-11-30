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
            var f=new ForagerState{Lineages=new[]{new HomininLineage{PlayerSpecies=true}},SpeciesShares=Enumerable.Repeat(1d,5).ToArray(),Districts=Enumerable.Range(0,5).Select(i=>new ForagerDistrict{Id=i,Cell=i,Cells=new[]{i},AreaKm2=1000}).ToArray(),PopulationAt=new long[5],RegionResidents=Enumerable.Range(0,5).ToArray(),CellDistrict=Enumerable.Range(0,5).ToArray(),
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
        ForagerState ContestedFixture()
        {
            var test=f.Copy();var p=test.Polities[0];p.Districts=new[]{0,1,2};p.NextSuccessionYear=1000;p.Successions=0;
            p.Cohesion=p.Legitimacy=p.Administration=.95;p.Treasury=1000000;p.Government="Ruling house";
            foreach(int at in p.Districts){test.RegionPolity[at]=0;test.RegionControl[at]=.9;test.RegionPolityCost[at]=at*100;test.Cultures[at].PrestigeCompetition=1;}
            return test;
        }
        ForagerState healthyResult=null;int contestedSeed=-1;long excludedPerson=0;int replacements=0;
        for(int seed=0;seed<128;seed++)
        {
            var test=ContestedFixture();long person=1000;
            void Appoint(ForagerPolity p,int at)
            {
                person++;p.Officeholder=new HistoricalNotablePerson{LocalPersonId=person,LocalPerson=new ForagerPersonSample{Id=person,BirthYear=980,DeathYear=1040}};
                p.Ruler="Officeholder "+person;p.NextSuccessionYear=Math.Min(p.NextSuccessionYear,1040);
            }
            ForagerPolities.Review(test,seed,0,1000,100,Site,p=>p.DistanceM/1000d,_=>{},_=>{},(_,_,_)=>{},onAccession:Appoint,
                onDeposition:(p,at,old)=>{excludedPerson=old;replacements++;Appoint(p,at);});
            if(test.StatesEnded>0||test.Polities[0].Successions>1){healthyResult=test;contestedSeed=seed;break;}
        }
        Check(healthyResult!=null&&healthyResult.StatesEnded==0&&healthyResult.Polities[0].EndedYear<0&&replacements==1,
            "Losing a contested office in a supported polity replaces its governing coalition rather than automatically erasing state administration");
        Check(healthyResult.Polities[0].Serial==f.Polities[0].Serial&&new[]{0,1,2}.All(d=>ForagerPolities.Owner(healthyResult,d)==0)&&StateHash.Compute(healthyResult.Cohorts)==populationHash,
            "Opposition victory preserves country identity, actual district administration and the finite existing people");
        var winner=healthyResult.Polities[0];
        Check(excludedPerson>0&&winner.Officeholder.LocalPersonId!=excludedPerson&&winner.NextSuccessionYear>1000&&winner.NextSuccessionYear<=winner.Officeholder.LocalPerson.DeathYear,
            "Deposition supplies the actual losing person's ID to the ordinary accession adapter and retains a finite successor lifespan");
        bool failedSupport=false,weakControlSeceded=false;
        for(int seed=0;seed<128&&(!failedSupport||!weakControlSeceded);seed++)
        {
            var weak=ContestedFixture();var p=weak.Polities[0];p.NextSuccessionYear=1000000;p.Cohesion=p.Legitimacy=.02;p.Treasury=-12000;
            foreach(int at in p.Districts){weak.Cohorts[at].FoodSecurity=.1;weak.RegionControl[at]=.02;}
            ForagerPolities.Review(weak,seed,0,1000,100,Site,x=>x.DistanceM/1000d,_=>{},_=>{},(_,_,_)=>{});
            failedSupport|=weak.StatesEnded>0&&p.Districts.All(d=>ForagerPolities.Owner(weak,d)<0);
            var loose=ContestedFixture();p=loose.Polities[0];p.NextSuccessionYear=1000000;p.Cohesion=p.Legitimacy=.05;
            foreach(int at in p.Districts){loose.Cohorts[at].FoodSecurity=.75;loose.RegionControl[at]=.02;}
            loose.RegionControl[0]=.9;
            ForagerPolities.Review(loose,seed,0,1000,100,Site,x=>x.DistanceM/1000d,_=>{},_=>{},(_,_,_)=>{});
            weakControlSeceded|=loose.StatesEnded==0&&loose.Polities[0].Districts.Length<3&&loose.Polities[0].EndedYear<0;
        }
        Check(failedSupport,"Genuine food/fiscal/control failure can still collapse a state without an accession or any minimum-lifetime rule");
        Check(weakControlSeceded,"Weak regional control can still cause genuine territorial secession while the supported capital state continues");
        bool unsupportedCapitalEnded=false,supportedRemotePreserved=false;
        for(int seed=0;seed<128&&(!unsupportedCapitalEnded||!supportedRemotePreserved);seed++)
        {
            var lone=ContestedFixture();var p=lone.Polities[0];p.Districts=new[]{0};lone.RegionPolity[1]=lone.RegionPolity[2]=-1;lone.RegionControl[1]=lone.RegionControl[2]=lone.RegionPolityCost[1]=lone.RegionPolityCost[2]=0;
            p.NextSuccessionYear=1000000;p.Cohesion=p.Legitimacy=.05;lone.RegionControl[0]=.02;
            string people=StateHash.Compute(lone.Cohorts);
            ForagerPolities.Review(lone,seed,0,1000,100,Site,x=>x.DistanceM/1000d,_=>{},_=>{},(_,_,_)=>{});
            unsupportedCapitalEnded|=lone.StatesEnded==1&&ForagerPolities.Owner(lone,0)<0&&StateHash.Compute(lone.Cohorts)==people;
            var transfer=ContestedFixture();p=transfer.Polities[0];p.NextSuccessionYear=1000000;p.Cohesion=p.Legitimacy=.05;
            transfer.RegionControl[0]=.02;transfer.RegionControl[1]=transfer.RegionControl[2]=.9;
            long serialBefore=p.Serial;
            ForagerPolities.Review(transfer,seed,0,1000,100,Site,x=>x.DistanceM/1000d,_=>{},_=>{},(_,_,_)=>{});
            p=transfer.Polities[0];supportedRemotePreserved|=transfer.StatesEnded==0&&p.CapitalDistrict!=0&&p.Serial==serialBefore&&ForagerPolities.Owner(transfer,1)==0&&ForagerPolities.Owner(transfer,2)==0;
        }
        Check(unsupportedCapitalEnded,"An unsupported last capital can cease centralized rule despite plentiful food and treasury, while its existing population remains intact");
        Check(supportedRemotePreserved,"A withdrawing capital does not erase strongly administered remote communities; the same government relocates to a supported centre");
        var fullTax=ContestedFixture();var weakTax=fullTax.Copy();fullTax.Polities[0].NextSuccessionYear=weakTax.Polities[0].NextSuccessionYear=1000000;
        foreach(int at in fullTax.Polities[0].Districts){fullTax.RegionControl[at]=.9;weakTax.RegionControl[at]=.1;}
        ForagerPolities.Review(fullTax,0,0,1000,1,Site,x=>x.DistanceM/1000d,_=>{},_=>{},(_,_,_)=>{});
        ForagerPolities.Review(weakTax,0,0,1000,1,Site,x=>x.DistanceM/1000d,_=>{},_=>{},(_,_,_)=>{});
        Check(fullTax.Polities[0].Treasury>weakTax.Polities[0].Treasury,"Tax receipts depend on actual population-weighted control, not food production in communities that no longer comply");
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
        Check(longRun.RulerSuccessions>0&&longRun.RulerSuccessions>longRun.StatesEnded,"Ordinary accessions remain distinct from genuine state endings during ongoing politics");
        Check(StateHash.Compute(longRun.Cohorts)==peopleBefore&&longRun.NextPolitySerial>longRun.Polities.Length&&longRun.Polities.Length<=Math.Max(8,longRun.Districts.Length*2),"Political turnover preserves existing people and reuses bounded country records rather than retaining every historical government");
        Console.WriteLine("PASS "+checks+" regional political foundation checks; contested seed="+contestedSeed+" retired="+durations.Count);
    }
}
