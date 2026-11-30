using System.Text.Json;
using WorldGen.Core;
using WorldGen.Presentation;
using WorldGen.Serialization;

static class RegionalInventorTests
{
    public static void Contributions(string input,string output)
    {
        Directory.CreateDirectory(output);var checks=new List<string>();void Check(bool ok,string why){if(!ok)throw new Exception(why);checks.Add("PASS "+why);}
        var world=WorldFile.ReadPlanetaryFile(input);var engine=new Prehistory(world);var state=engine.StartForagers(engine.PrepareForagers());world.Prehistory=state;var f=state.Foragers;
        var c=f.Cohorts.Where(c=>ForagerSpeciesTechnology.Share(f,c)>0).OrderByDescending(c=>ForagerSpeciesTechnology.Share(f,c)).ThenByDescending(c=>c.Population).First();
        ForagerDemography.SetPopulation(c,20000);f.InitialPopulation=f.Cohorts.Sum(p=>p.Population+p.Deaths-p.Births);f.PopulationAt[c.District]=f.Seconds;c.FoodSecurity=.95;c.Connectivity=.8;f.Cultures[c.Culture].Residence=ForagerResidence.SettledVillage;
        c.Knowledge=Enumerable.Range(0,ForagerTechnology.Count).Select(k=>ForagerNotablePeople.ContributionMilestone(k)?0d:1d).ToArray();c.Skill=(double[])c.Knowledge.Clone();c.Use=(double[])c.Knowledge.Clone();f.Adoption[c.District]=ForagerAdoption.Seed(c);
        foreach(int technique in new[]{ForagerDevelopment.IronForging,ForagerDevelopment.WrittenAccounts,ForagerDevelopment.WaterMills})
        {
            var before=state.Copy();var record=new ForagerDiscovery{Id=f.Discoveries.Length,Technique=technique,Cohort=c.Id,District=c.District,Year=state.Years,Seconds=f.Seconds};f.Discoveries=f.Discoveries.Concat(new[]{record}).ToArray();engine.CreditRegionalContributor(state,record);
            var notable=record.Contributor;Check(notable!=null&&ForagerSpeciesTechnology.Sapiens(f,notable.LocalLineage),"A real sapiens adult with practiced prerequisites can contribute to "+ForagerTechnology.All[technique].Name+".");
            int ordinal=(int)(uint)notable.LocalBand-1;double years=f.Seconds/(double)SimulationTime.Year;
            var original=engine.ForagerBand(before,c.Id,ordinal,new[]{notable.LocalHouseholdSlot},years).Members.Single(p=>p.Id==notable.LocalPersonId);
            var actual=engine.ForagerBand(state,c.Id,ordinal,new[]{notable.LocalHouseholdSlot},years).Members.Single(p=>p.Id==notable.LocalPersonId);
            Check(original.Name==actual.Name&&original.BirthYear==actual.BirthYear&&original.DeathYear==actual.DeathYear&&original.Mother==actual.Mother&&original.Father==actual.Father&&WorldJson.Write(original.Phenotype)==WorldJson.Write(actual.Phenotype)&&ForagerTechnology.All[technique].Prerequisites.All(k=>original.Skills[k]>=.35)&&original.Knowledge[technique]==0&&actual.Knowledge[technique]==1&&actual.Skills[technique]>=.65&&c.Use[technique]==0,"Contributor identity, kin, body and actual foundations remain unchanged while only personal method knowledge is credited.");
        }
        var credited=ForagerNotablePeople.SignificantContributions(f).Select(d=>d.Contributor).ToArray();
        Check(credited.Length==3&&credited.Select(p=>p.LocalPersonId).Distinct().Count()==3&&credited.Select(p=>(p.LocalBand,p.LocalHouseholdSlot)).Distinct().Count()==3,"Three genuine records bind separate actual people/household slots without replacing another named family.");
        state.Seal();engine.ValidateForagers(state);string save=Path.Combine(output,"three-contributors.world");File.WriteAllBytes(save,WorldFile.Write(world));var cold=WorldFile.ReadFile(save);
        Check(ForagerNotablePeople.SignificantContributions(cold.Prehistory.Foragers).Select(d=>d.Contributor.LocalPersonId).SequenceEqual(credited.Select(p=>p.LocalPersonId)),"Normal current cold save retains all actual contributor IDs and discovery provenance.");
        var target=credited[1];var birth=target.LocalFamily.Single(p=>p.Id==target.LocalPersonId).Copy();var session=new SimulationSession(engine,state);var owned=session.AdvanceSeconds(6*SimulationTime.Hour,1024);string prior=owned.ComputeHash();long died=owned.Foragers.Seconds;
        var pending=new HumanLocalState();pending.People.Add(new HumanPersonMemory{Person=birth.Id,Group=target.LocalBand,Health=0,Dead=true,OfficeholderDeath=birth.Copy(),OfficeholderDeathSeconds=died,OfficeholderPolity=-1});
        var pendingCold=WorldJson.Read<HumanLocalState>(WorldJson.Write(pending));pendingCold.Validate();
        var next=engine.RecordRegionalOfficeholderDeath(owned,-1,0,pendingCold.People[0].OfficeholderDeath,died);
        Check(owned.ComputeHash()==prior&&next.Foragers.NotableDeaths.Any(p=>p.Id==birth.Id&&p.DeathYear==died/(double)SimulationTime.Year)&&ForagerNotablePeople.ContributorAtBand(next.Foragers,target.LocalBand,died/(double)SimulationTime.Year,birth.Id)==null&&WorldJson.Write(owned.Foragers.Polities)==WorldJson.Write(next.Foragers.Polities)&&next.Foragers.Events.Any(e=>e.Kind==ForagerEventKind.NotableDeath&&e.Text.Contains(target.Name)),"A saved actual contributor death publishes its exact time/event and removes living meetability without mutating the source or fabricating a government succession.");
        int sourceOrdinal=(int)(uint)target.LocalBand-1;
        Check(engine.ForagerBand(next,target.LocalCohort,sourceOrdinal,new[]{target.LocalHouseholdSlot}).Members.All(p=>p.Id!=birth.Id)&&ReferenceEquals(engine.RecordRegionalOfficeholderDeath(next,-1,0,birth,died),next),"Ordinary person reconstruction does not resurrect the contributor and saved death replay is idempotent.");
        world.Prehistory=next;File.WriteAllBytes(save,WorldFile.Write(world));var deadCold=WorldFile.ReadFile(save);
        var publication=RegionalPublication.Between(owned,next);using var bytes=new MemoryStream();using(var writer=new BinaryWriter(bytes,System.Text.Encoding.UTF8,true))RegionalWire.Write(writer,publication);bytes.Position=0;using var reader=new BinaryReader(bytes);var adopted=RegionalWire.Read<RegionalPublication>(reader).Apply(owned);
        Check(deadCold.Prehistory.Foragers.NotableDeaths.Any(p=>p.Id==birth.Id)&&adopted.ComputeHash()==next.ComputeHash(),"Normal cold world save and existing worker-publication transport preserve the actual consequential contributor death.");
        File.WriteAllLines(Path.Combine(output,"checks.txt"),checks);Console.WriteLine("Actual regional contributions/death PASS "+checks.Count);
    }
    public static void Run(string input,string output)
    {
        Directory.CreateDirectory(output);var checks=new List<string>();
        void Check(bool ok,string why){if(!ok)throw new Exception(why);checks.Add("PASS "+why);}
        var world=WorldFile.ReadPlanetaryFile(input);var engine=new Prehistory(world);var state=engine.StartForagers(engine.PrepareForagers());world.Prehistory=state;var f=state.Foragers;
        var c=f.Cohorts.OrderByDescending(p=>f.Districts[p.District].AreaKm2).First();
        ForagerDemography.SetPopulation(c,20000);f.InitialPopulation=f.Cohorts.Sum(p=>p.Population+p.Deaths-p.Births);f.PopulationAt[c.District]=f.Seconds;
        c.FoodSecurity=.95;c.Connectivity=.8;f.Cultures[c.Culture].Residence=ForagerResidence.SettledVillage;
        c.Knowledge=Enumerable.Range(0,ForagerTechnology.Count).Select(k=>k<ForagerDevelopment.IronForging?1d:0).ToArray();c.Skill=(double[])c.Knowledge.Clone();c.Use=(double[])c.Knowledge.Clone();
        f.Adoption[c.District]=new ForagerAdoptionPlan{Knowledge=c.Knowledge.Select(AdoptionCurve.Fixed).ToArray(),Access=c.Knowledge.Select(AdoptionCurve.Fixed).ToArray(),Use=c.Use.Select(AdoptionCurve.Fixed).ToArray()};
        var baseline=state.Copy();var discovery=new ForagerDiscovery{Id=0,Technique=ForagerDevelopment.IronForging,Cohort=c.Id,District=c.District,Year=state.Years,Seconds=f.Seconds};f.Discoveries=new[]{discovery};
        engine.CreditRegionalIronContributor(state,discovery);var contributor=discovery.Contributor;
        Check(contributor!=null,"The controlled prerequisite-practicing population supplies a real qualified adult contributor; no person is fabricated.");
        int ordinal=(int)(uint)contributor.LocalBand-1;double years=f.Seconds/(double)SimulationTime.Year;
        var ordinary=engine.ForagerBand(baseline,c.Id,ordinal,new[]{contributor.LocalHouseholdSlot},years).Members.Single(p=>p.Id==contributor.LocalPersonId);
        var method=ForagerTechnology.All[ForagerDevelopment.IronForging];
        Check(ordinary.AgeYears>=18&&ordinary.DeathYear>years&&method.Prerequisites.All(k=>ordinary.Skills[k]>=.35)&&ordinary.Skills[ForagerDevelopment.IronForging]==0,"The exact person already existed alive with actual practiced prerequisites before receiving credit or the new method.");
        var band=engine.ForagerBand(state,c.Id,ordinal,new[]{contributor.LocalHouseholdSlot},years);var person=band.Members.Single(p=>p.Id==ordinary.Id);
        Check(person.Name==ordinary.Name&&person.Female==ordinary.Female&&person.BirthYear==ordinary.BirthYear&&person.DeathYear==ordinary.DeathYear&&person.Mother==ordinary.Mother&&person.Father==ordinary.Father&&person.Partner==ordinary.Partner&&WorldJson.Write(person.Phenotype)==WorldJson.Write(ordinary.Phenotype),"Crediting retains the ordinary person's exact name, sex, lifespan, biological kin and body.");
        Check(person.Skills[ForagerDevelopment.IronForging]>=.65&&person.Knowledge[ForagerDevelopment.IronForging]==1&&c.Use[ForagerDevelopment.IronForging]==0&&!band.Techniques[ForagerDevelopment.IronForging],"Personal experience grants the new method without instantly teaching the entire band or regional population.");
        Check(contributor.Deeds.Single().Kind=="helped-develop"&&contributor.Deeds.Single().Technology==ForagerDevelopment.IronForging&&NpcPersonContext.Describe("YOU",person,band,true,"known appearance").Contains("helped develop"),"The actual deed and ordinary dialogue identity describe collective development rather than an unrelated genius biography.");
        Check(ForagerNotablePeople.ContributorAtBand(f,band.Id,years-1)==null&&engine.ForagerBand(state,c.Id,ordinal,new[]{contributor.LocalHouseholdSlot},person.DeathYear+1).Members.All(p=>p.Id!=person.Id),"The contributor is not revealed before the actual discovery and is not regenerated alive after their own lifespan.");
        Check(band.People<=600&&!HumanLocalLife.SpatialAdmission(world.Recipe.Seed,band.Id,.01),"The admission regression uses an actual rural source band otherwise removed by small-world density thinning.");
        var life=new HumanLocalLife(world,engine);var aliveClock=new HumanLifeClock(f.Seconds,0,60,1,.01);
        Check(life.Nearby(state,aliveClock,band.Home,1000).Any(g=>g.Band.Id==band.Id),"Ordinary nearby admission retains the living contributor's existing rural community without spawning an actor.");
        var deadClock=new HumanLifeClock((person.DeathYear+1)*SimulationTime.Year,0,60,1,.01);
        Check(!life.Nearby(state,deadClock,band.Home,1000).Any(g=>g.Band.Id==band.Id)&&life.Nearby(state,deadClock,band.Home,1000,observedNotableBand:band.Id).Any(g=>g.Band.Id==band.Id),"Existing local camp-memory provenance retains an already observed community after its contributor dies.");
        var fullBand=engine.ForagerBand(state,c.Id,ordinal);var fullPerson=fullBand.Members.Single(p=>p.Id==person.Id);
        var group=life.Group(state,aliveClock,c.Id,ordinal);group.LocalHour=11;group.DaylightHours=14;
        var routine=life.Activity(group,fullBand,fullPerson,aliveClock,20,0);
        var camp=HumanCampLayout.Create(group,fullBand,group.Camp.Position,world.Recipe.RadiusKm*1000*aliveClock.HorizontalScale,world.Recipe.Seed);
        var ownHome=camp.Single(o=>o.NpcHousehold==person.Household&&o.Blueprint!=null);var fires=camp.Where(o=>o.Kind==CampKind.Fire).ToArray();
        double Metres(V a,V b)=>HumanLocalLife.Angle(a,b)*world.Recipe.RadiusKm*1000*aliveClock.HorizontalScale;
        Check(routine.Activity==HumanActivity.Craft&&routine.Role=="InventorCraft"&&Metres(routine.Destination,ownHome.Position)<2&&fires.Length>0&&fires.All(fire=>Metres(routine.Destination,fire.Position)>2),"The actual primitive-village contributor crafts at their generated household rather than in any generated campfire.");
        var copy=state.Copy();copy.Foragers.Discoveries[0].Contributor.Name="Changed copy";
        Check(discovery.Contributor.Name==ordinary.Name,"Discovery and actual contributor payloads deep-copy without mutating published identity.");
        var unqualified=baseline.Copy();var poor=unqualified.Foragers.Cohorts[c.Id];poor.Knowledge=new double[ForagerTechnology.Count];poor.Skill=new double[ForagerTechnology.Count];poor.Use=new double[ForagerTechnology.Count];unqualified.Foragers.Adoption[c.District]=ForagerAdoption.Seed(poor);
        var collective=discovery.Copy();collective.Contributor=null;unqualified.Foragers.Discoveries=new[]{collective};engine.CreditRegionalIronContributor(unqualified,collective);
        Check(collective.Contributor==null,"Without an actual eligible craftsperson, the discovery remains collective and unattributed.");
        state.Seal();engine.ValidateForagers(state);string path=Path.Combine(output,"controlled-contributor.world");File.WriteAllBytes(path,WorldFile.Write(world));var cold=WorldFile.ReadFile(path);
        var restored=ForagerNotablePeople.IronContributor(cold.Prehistory.Foragers);var restoredBand=new Prehistory(cold).ForagerBand(cold.Prehistory,c.Id,ordinal,new[]{contributor.LocalHouseholdSlot},years);
        Check(restored.LocalPersonId==ordinary.Id&&restored.Deeds.Single().Technology==ForagerDevelopment.IronForging&&restoredBand.Members.Any(p=>p.Id==ordinary.Id&&p.Name==ordinary.Name&&p.Skills[ForagerDevelopment.IronForging]>=.65),"Normal current-version cold save retains the same real contributor, deed and ordinary local household reconstruction.");
        File.WriteAllLines(Path.Combine(output,"checks.txt"),checks);
        File.WriteAllText(Path.Combine(output,"identity.json"),JsonSerializer.Serialize(new{scope="Controlled real-person qualification/identity/save proof, not a natural invention claim",checks=checks.Count,person=person.Id,person.Name,band=band.Id,person.HouseholdSlot},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Regional inventor identity PASS "+checks.Count);
    }
    public static void NaturalCheckpoint(string input,string output,int end=300000,int technique=ForagerDevelopment.IronForging)
    {
        Directory.CreateDirectory(output);var world=WorldFile.ReadPlanetaryFile(input);var engine=new Prehistory(world);var state=engine.StartForagers(engine.PrepareForagers());
        while(state.Years<end)
        {
            var prior=state;state=engine.AdvanceSeconds(state,Math.Min(5000,end-state.Years)*SimulationTime.Year);
            // Technique0 selects the first genuinely attributed nonmetal
            // milestone, allowing one bounded run rather than per-method runs.
            var discovery=state.Foragers.Discoveries.FirstOrDefault(d=>technique==0?ForagerNotablePeople.ContributionMilestone(d.Technique)&&d.Technique!=ForagerDevelopment.IronForging&&d.Contributor!=null:d.Technique==technique);if(discovery==null)continue;
            CaptureNaturalCheckpoint(world,prior,discovery,output);return;
        }
        throw new Exception("No requested genuine contribution checkpoint by the bounded endpoint year "+end+" (technique "+technique+"). No person or discovery was injected.");
    }
    public static string CaptureNaturalCheckpoint(World world,PrehistoryState prior,ForagerDiscovery expected,string output)
    {
        Directory.CreateDirectory(output);
        // Separate engine keeps replay work out of the real timeline's observer
        // metrics. Only the last ordinary interval is replayed to its true event.
        var engine=new Prehistory(world);var state=engine.AdvanceSeconds(prior,expected.Seconds-SimulationTime.Seconds(prior));engine.ValidateForagers(state);
        var actual=state.Foragers.Discoveries.First(d=>d.Technique==expected.Technique);
        if(actual.Seconds!=expected.Seconds||actual.Cohort!=expected.Cohort||actual.Contributor?.LocalPersonId!=expected.Contributor?.LocalPersonId)throw new Exception("Observation/checkpoint replay changed discovery provenance or contributor identity.");
        string path=Path.Combine(output,expected.Technique==ForagerDevelopment.IronForging?"natural-iron-discovery.world":"natural-method-"+expected.Technique+"-discovery.world");var previous=world.Prehistory;
        try{world.Prehistory=state;File.WriteAllBytes(path,WorldFile.Write(world));}finally{world.Prehistory=previous;}
        File.WriteAllText(Path.Combine(output,"discovery.json"),JsonSerializer.Serialize(new{scope="Unforced first-world invention on current natural history, exported at the actual event time",path,actual.Technique,actual.Seconds,actual.Year,actual.Cohort,actual.District,contributor=actual.Contributor?.LocalPersonId,name=actual.Contributor?.Name,band=actual.Contributor?.LocalBand,householdSlot=actual.Contributor?.LocalHouseholdSlot},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine(actual.Contributor==null?"Natural discovery remains collective: no qualifying sampled contributor.":"Natural contributor to "+ForagerTechnology.All[actual.Technique].Name+": "+actual.Contributor.Name);return path;
    }
    public static void RecoverNaturalCheckpoint(string run,string output,int technique=ForagerDevelopment.IronForging)
    {
        var final=WorldFile.ReadFile(Path.Combine(run,"final.world"));
        var initial=WorldFile.ReadFile(Path.Combine(run,"initial.world"));
        if(initial.Stages.Last().Hash!=final.Stages.Last().Hash)throw new Exception("Recovery input does not belong to the same generated world.");
        var expected=final.Prehistory.Foragers.Discoveries.FirstOrDefault(d=>d.Seconds>SimulationTime.Seconds(initial.Prehistory)&&(technique==0?ForagerNotablePeople.ContributionMilestone(d.Technique)&&d.Technique!=ForagerDevelopment.IronForging&&d.Contributor!=null:d.Technique==technique))?.Copy();
        if(expected==null){Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"contribution-absence.json"),JsonSerializer.Serialize(new{status="No attributed requested nonmetal discovery in this recovery interval; no person or event injected",fromYear=initial.Prehistory.Years,toYear=final.Prehistory.Years,technique,milestones=ForagerNotablePeople.SignificantContributions(final.Prehistory.Foragers).Where(d=>d.Technique!=ForagerDevelopment.IronForging).Select(d=>new{d.Technique,d.Year,d.Seconds,attributed=d.Contributor!=null})},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("No qualifying recorded contribution in the requested recovery interval.");return;}
        CaptureNaturalCheckpoint(initial,initial.Prehistory,expected,output);
    }
    public static void DescribeCheckpoint(string input,string output)
    {
        Directory.CreateDirectory(output);var world=WorldFile.ReadFile(input);var state=world.Prehistory;var person=ForagerNotablePeople.IronContributor(state.Foragers)??throw new Exception("This checkpoint has no attributed iron contributor.");
        var engine=new Prehistory(world);int ordinal=(int)(uint)person.LocalBand-1;double years=SimulationTime.Seconds(state)/(double)SimulationTime.Year;
        var band=engine.ForagerBand(state,person.LocalCohort,ordinal,new[]{person.LocalHouseholdSlot});var actual=band.Members.Single(p=>p.Id==person.LocalPersonId);
        var clock=new HumanLifeClock(SimulationTime.Seconds(state),0,60,365.2425/24,.1);var group=new HumanLocalLife(world,engine).Group(state,clock,person.LocalCohort,ordinal);
        var position=group.Position;double latitude=Math.Asin(position.Z)*180/Math.PI,longitude=Math.Atan2(position.Y,position.X)*180/Math.PI;
        File.WriteAllText(Path.Combine(output,"encounter.json"),JsonSerializer.Serialize(new{input,years,person=person.LocalPersonId,person.Name,band=person.LocalBand,ordinal,householdSlot=person.LocalHouseholdSlot,community=band.Name,band.People,residence=band.Residence.ToString(),phase=group.Phase.ToString(),buildingEra=group.Camp.BuildingEra,actual.AgeYears,actual.DeathYear,latitude,longitude,position=new[]{position.X,position.Y,position.Z},normallyAdmittedAtPointOne=band.People>600||HumanLocalLife.SpatialAdmission(world.Recipe.Seed,band.Id,.1),personalIronSkill=actual.Skills[ForagerDevelopment.IronForging],personalIronKnowledge=actual.Knowledge[ForagerDevelopment.IronForging],body=actual.Phenotype},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Living contributor encounter metadata: "+actual.Name+", "+band.People+" people, "+band.Residence);
    }
}
