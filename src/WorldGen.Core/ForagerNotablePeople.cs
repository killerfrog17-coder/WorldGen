using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace WorldGen.Core
{
    // A current public office is sparse regional information. Its person is a
    // real deterministic household member, not a second demographic ledger.
    // Prior ordinary rulers are not appended to a planet-wide person archive.
    public static class ForagerNotablePeople
    {
        sealed class ContributorView
        {
            public readonly ForagerDiscovery[] Discoveries;
            public ContributorView(ForagerDiscovery[] rows){Discoveries=rows.Where(d=>ContributionMilestone(d.Technique)).GroupBy(d=>d.Technique).Select(g=>g.First()).ToArray();}
        }
        // Published discovery arrays are immutable. One sparse view per actual
        // array avoids walking the regional rediscovery journal for each NPC.
        static readonly ConditionalWeakTable<ForagerDiscovery[],ContributorView> Contributors=new ConditionalWeakTable<ForagerDiscovery[],ContributorView>();
        public static bool ContributionMilestone(int method)=>method==ForagerDevelopment.IronForging||method==ForagerDevelopment.WrittenAccounts||method==ForagerDevelopment.WaterMills;
        static ForagerDiscovery[] ContributionRows(ForagerState f)=>Contributors.GetValue(f.Discoveries,rows=>new ContributorView(rows)).Discoveries;
        public static IEnumerable<ForagerDiscovery> SignificantContributions(ForagerState f)=>ContributionRows(f);
        public static double DeathYear(ForagerState f,long person,double natural)
        {
            var rows=f.NotableDeaths;if(rows==null)return natural;int low=0,high=rows.Length-1;
            while(low<=high){int mid=(low+high)/2;if(rows[mid].Id==person)return Math.Min(natural,rows[mid].DeathYear);if(rows[mid].Id<person)low=mid+1;else high=mid-1;}return natural;
        }
        public static HistoricalNotablePerson AtBand(ForagerState f,long band,double years)
        {
            int cohort=(int)(band>>32)-1;
            if(f==null||cohort<0||cohort>=f.Cohorts.Length)return null;
            int owner=ForagerPolities.Owner(f,f.Cohorts[cohort].District);
            if(owner<0)return null;var office=f.Polities[owner].Officeholder;
            return office?.LocalPerson!=null&&office.LocalBand==band&&office.LocalPerson.BirthYear<=years&&office.LocalPerson.DeathYear>years?office:null;
        }
        public static ForagerPersonSample PersonAt(HistoricalNotablePerson office,double years)
        {
            if(office?.LocalPerson==null||years<office.LocalPerson.BirthYear||years>=office.LocalPerson.DeathYear)return null;
            var person=office.LocalPerson.Copy();person.AgeYears=years-person.BirthYear;person.HouseholdSlot=office.LocalHouseholdSlot;return person;
        }
        public static HistoricalNotablePerson IronContributor(ForagerState f)
            =>SignificantContributions(f).FirstOrDefault(d=>d.Technique==ForagerDevelopment.IronForging)?.Contributor;
        public static HistoricalNotablePerson ContributorForPerson(ForagerState f,long person)
            =>SignificantContributions(f).FirstOrDefault(d=>d.Contributor?.LocalPersonId==person)?.Contributor;
        public static IEnumerable<HistoricalNotablePerson> ContributorsAtBand(ForagerState f,long band,double years)
        {
            foreach(var d in SignificantContributions(f)){var p=d.Contributor;if(p?.LocalPerson!=null&&p.LocalBand==band&&years>=d.Seconds/(double)SimulationTime.Year&&p.LocalPerson.BirthYear<=years&&DeathYear(f,p.LocalPersonId,p.LocalPerson.DeathYear)>years)yield return p;}
        }
        public static HistoricalNotablePerson ContributorAtBand(ForagerState f,long band,double years,long person=0)
        {
            foreach(var d in ContributionRows(f)){var p=d.Contributor;if(p?.LocalPerson!=null&&(person==0||p.LocalPersonId==person)&&p.LocalBand==band&&years>=d.Seconds/(double)SimulationTime.Year&&p.LocalPerson.BirthYear<=years&&DeathYear(f,p.LocalPersonId,p.LocalPerson.DeathYear)>years)return p;}
            return null;
        }
        public static long[] LivingContributorBands(ForagerState f,double years)=>SignificantContributions(f).Where(d=>d.Contributor!=null&&ContributorAtBand(f,d.Contributor.LocalBand,years,d.Contributor.LocalPersonId)!=null).Select(d=>d.Contributor.LocalBand).Distinct().ToArray();
        public static void Validate(ForagerPolity polity)
        {
            var p=polity.Officeholder;if(p==null)return;var person=p.LocalPerson;
            if(person==null||p.LocalPersonId<=0||person.Id!=p.LocalPersonId||p.LocalBand!=polity.CapitalBand||p.LocalHouseholdSlot!=0||person.HouseholdSlot!=0||p.Name!=person.Name||person.AgeYears<18||person.BirthYear>=person.DeathYear||!double.IsFinite(person.DeathYear)||p.LocalFamily==null||!p.LocalFamily.Any(r=>r.Id==person.Id)||p.LocalAppearance.Length<8||p.LocalLineage<0)
                throw new ArgumentException("Invalid actual regional officeholder identity.");
            person.Phenotype?.Validate();
        }
        public static void ValidateContributor(ForagerDiscovery discovery)
        {
            var p=discovery.Contributor;if(p==null)return;var person=p.LocalPerson;double year=discovery.Seconds/(double)SimulationTime.Year;
            var method=ForagerTechnology.All[discovery.Technique];
            if(!ContributionMilestone(discovery.Technique)||person==null||person.Id!=p.LocalPersonId||person.Name!=p.Name||person.Phenotype==null||person.Phenotype.Lineage!=p.LocalLineage||p.LocalBand<=0||p.LocalHouseholdSlot<1||person.HouseholdSlot!=p.LocalHouseholdSlot||person.BirthYear+18>year||person.DeathYear<=year||p.LocalFamily==null||!p.LocalFamily.Any(r=>r.Id==person.Id)||p.LocalAppearance.Length<8||p.LocalLineage<0||person.Skills.Length!=ForagerTechnology.Count||person.Knowledge[discovery.Technique]!=1||person.Skills[discovery.Technique]<.65||!method.Prerequisites.All(k=>person.Skills[k]>=.35)||method.AlternativePaths.Length>0&&!method.AlternativePaths.Any(path=>path.All(k=>person.Skills[k]>=.35))||!p.Deeds.Any(d=>d.Technology==discovery.Technique&&d.Kind=="helped-develop"))
                throw new ArgumentException("Invalid actual regional discovery contributor identity or practiced foundation.");
            person.Phenotype.Validate();
        }
    }

    public sealed partial class Prehistory
    {
        public void CreditRegionalIronContributor(PrehistoryState state,ForagerDiscovery discovery)=>CreditRegionalContributor(state,discovery);
        public void CreditRegionalContributor(PrehistoryState state,ForagerDiscovery discovery)
        {
            if(discovery==null||!ForagerNotablePeople.ContributionMilestone(discovery.Technique)||discovery.Contributor!=null)return;
            var f=state.Foragers;if(f.Discoveries.Any(d=>d.Technique==discovery.Technique&&d.Id<discovery.Id))return;
            var c=ForagerResident(f,discovery.Cohort);if(c==null)return;var projected=ForagerAdoption.Project(f,c);
            double years=discovery.Seconds/(double)SimulationTime.Year;var method=ForagerTechnology.All[discovery.Technique];
            bool Qualified(ForagerPersonSample p)=>p.AgeYears>=18&&p.DeathYear>years&&p.Phenotype!=null&&ForagerSpeciesTechnology.Sapiens(f,p.Phenotype.Lineage)&&method.Prerequisites.All(k=>p.Skills[k]>=.35)&&
                (method.AlternativePaths.Length==0||method.AlternativePaths.Any(path=>path.All(k=>p.Skills[k]>=.35)));
            ForagerPersonSample chosen=null;ForagerBandSample source=null;double best=-1;
            int count=ForagerBandCount(state,c),sapiensCount=ForagerSapiensBandCount(state,c),sampled=0;
            // Metadata rejects unrelated/untrained communities cheaply. Only
            // eight actual family pages are inspected, once at this genuine
            // first-world milestone; no population-wide craftsperson census.
            for(int ordinal=0;ordinal<Math.Min(sapiensCount,64)&&sampled<8;ordinal++)
            {
                var metadata=ForagerBandLayout(state,projected,ordinal,count);int key=unchecked(c.Id*104729+ordinal*7919);FillForagerBandTechniques(projected,metadata,key);
                if(!ForagerSpeciesTechnology.Sapiens(f,metadata.Lineage)||!method.Prerequisites.All(k=>metadata.Techniques[k])||method.AlternativePaths.Length>0&&!method.AlternativePaths.Any(path=>path.All(k=>metadata.Techniques[k])))continue;
                var band=metadata;var personalSource=SpeciesBandTechnology(f,projected,band.Lineage);
                band.Language=ForagerAffiliations.Pick(personalSource.Speech,Rng.Value(World.Recipe.Seed,"band-minority-language",key));
                band.Belief=ForagerAffiliations.Pick(personalSource.Traditions,Rng.Value(World.Recipe.Seed,"band-minority-belief",key));
                // Qualification reads the actual personal practice sampler,
                // before the page-level fallback that ensures a band teacher.
                band.Members=ForagerHouseholds(f,personalSource,band,years,key,Enumerable.Range(1,Math.Min(8,Math.Max(0,band.HouseholdSlotCount-1))));sampled++;
                foreach(var candidate in band.Members.Where(Qualified))
                {
                    // Never force another named person into an already pinned
                    // source household or overwrite a prior contributor's life.
                    if(ForagerNotablePeople.SignificantContributions(f).Any(d=>d.Contributor?.LocalPersonId==candidate.Id)||ForagerNotablePeople.ContributorsAtBand(f,band.Id,years).Any(p=>p.LocalHouseholdSlot==candidate.HouseholdSlot))continue;
                    double rank=method.Prerequisites.Select(k=>candidate.Skills[k]).Min()+.001*Rng.Value(World.Recipe.Seed,"contribution-"+discovery.Technique,unchecked((int)candidate.Id^(int)(candidate.Id>>32)));
                    if(rank>best){chosen=candidate;source=band;best=rank;}
                }
            }
            if(chosen==null)return;
            var person=chosen.Copy();person.Knowledge[discovery.Technique]=1;person.Skills[discovery.Technique]=Math.Max(.65,person.Skills[discovery.Technique]);
            person.Role="Contributor who helped develop "+method.Name;
            var role=discovery.Technique==ForagerDevelopment.WrittenAccounts?HistoricalPersonRoles.Administrator:HistoricalPersonRoles.Inventor;
            discovery.Contributor=new HistoricalNotablePerson{Id=-1,Name=person.Name,State=-1,Roles=role,Interests=role,
                RecordedYear=discovery.Year,LastDeedYear=discovery.Year,BirthYear=(int)Math.Floor(person.BirthYear),ExpectedDeathYear=(int)Math.Floor(person.DeathYear),BirthSeconds=(long)(person.BirthYear*SimulationTime.Year),DeathSeconds=(long)(person.DeathYear*SimulationTime.Year),
                OriginCell=ForagerBandHome(f,c,(int)(uint)source.Id-1).cell,Cell=ForagerBandHome(f,c,(int)(uint)source.Id-1).cell,Culture=c.Culture,Faith=source.Belief,Ethnicity=c.Identity,Language=source.Language,Sex=person.Female?0:1,
                LocalBand=source.Id,LocalPersonId=person.Id,LocalHouseholdSlot=person.HouseholdSlot,LocalCohort=c.Id,LocalLineage=source.Lineage,LocalAppearance=(double[])c.Appearance.Clone(),LocalPerson=person,
                LocalFamily=source.FamilyRecords.Where(p=>p.Household==person.Household).Select(p=>p.Copy()).ToArray(),
                Deeds=new[]{new HistoricalPersonDeed{Year=discovery.Year,Technology=discovery.Technique,Kind="helped-develop",Text="Helped develop "+method.Name+" with local craftspeople."}}};
        }
        readonly struct OfficeFamily
        {
            public readonly int Birth;public readonly long Household;public readonly double Rank;
            public OfficeFamily(int birth,long household,double rank){Birth=birth;Household=household;Rank=rank;}
        }
        static ForagerPersonRecord RegionalOfficeholderRecord(ForagerState f,int seed,long band,int key,double year,int salt,ForagerPersonSample previous,long excludedPerson=0)
        {
            int phase=(int)(Rng.Value(seed,"household-generation-phase",key)*28),count=0,calendarYear=(int)Math.Floor(year);
            Span<OfficeFamily> families=stackalloc OfficeFamily[6];
            for(int generation=(calendarYear-phase-100)/28-1;generation<=(calendarYear-phase)/28;generation++)
            {
                int birth=generation*28+phase;long household=PersonId(band,0,birth,19);
                families[count++]=new OfficeFamily(birth,household,Rng.Value(seed,"household-resident-rank",unchecked((int)household^(int)(household>>32))));
            }
            bool pinned=previous!=null&&previous.BirthYear<=year&&ForagerNotablePeople.DeathYear(f,previous.Id,previous.DeathYear)>year,firstFamily=false;
            // The ordinary local sampler preserves the current officeholder's
            // household. A moved office may retain an identity from its former
            // city; that remains a real resident, not a newly rolled person.
            if(pinned)
            {
                int at=-1;for(int i=0;i<count;i++)if(families[i].Household==previous.Household){at=i;break;}
                if(at<0)
                {
                    if(previous.Id!=excludedPerson)return new ForagerPersonRecord{Id=previous.Id,Household=previous.Household,Mother=previous.Mother,Father=previous.Father,Partner=previous.Partner,Female=previous.Female,BirthYear=previous.BirthYear,DeathYear=previous.DeathYear};
                    pinned=false;
                }
                else
                {
                    var family=families[at];families[at]=families[0];families[0]=family;
                    if(previous.Id!=excludedPerson)count=1;
                    else {pinned=false;firstFamily=true;}
                }
            }
            for(int next=0;next<count;next++)
            {
                if(!pinned&&(!firstFamily||next>0))
                {
                    int best=next;for(int i=next+1;i<count;i++)if(families[i].Rank<families[best].Rank||families[i].Rank==families[best].Rank&&families[i].Birth<families[best].Birth)best=i;
                    var swap=families[next];families[next]=families[best];families[best]=swap;
                }
                var home=families[next];int motherBirth=home.Birth,fatherBirth=motherBirth-2-(int)(Rng.Value(seed,"partner-age",key^motherBirth)*5);
                long mother=PersonId(band,0,motherBirth,0),father=PersonId(band,0,fatherBirth,1);
                double motherBorn=motherBirth+Rng.Value(seed,"individual-birthday",unchecked((int)mother)),fatherBorn=fatherBirth+Rng.Value(seed,"individual-birthday",unchecked((int)father));
                double motherDied=ForagerNotablePeople.DeathYear(f,mother,motherBorn+ForagerLifeHistory.Lifetime(seed,mother,true)),fatherDied=ForagerNotablePeople.DeathYear(f,father,fatherBorn+ForagerLifeHistory.Lifetime(seed,father,true)),union=motherBorn+18;
                ForagerPersonRecord selected=null;double rank=0;bool selectedPrevious=false;
                void Consider(long id,double born,double died,bool female,long parent1=-1,long parent2=-1,long partner=-1)
                {
                    if(id==excludedPerson||year-born<18||died<=year)return;bool old=previous?.Id==id;
                    double value=Rng.Value(seed,"regional-officeholder",unchecked((int)id^(int)(id>>32)^salt));
                    if(selected!=null&&(old&&!selectedPrevious||old==selectedPrevious&&(value>rank||value==rank&&id>=selected.Id)))return;
                    selected=new ForagerPersonRecord{Id=id,Household=home.Household,Mother=parent1,Father=parent2,Partner=partner,Female=female,BirthYear=born,DeathYear=died};rank=value;selectedPrevious=old;
                }
                bool joined=fatherDied>union&&year>=union;
                Consider(mother,motherBorn,motherDied,true,partner:joined?father:-1);Consider(father,fatherBorn,fatherDied,false,partner:joined?mother:-1);
                if(fatherDied>union)
                {
                    int children=2+(int)(Rng.Value(seed,"household-births",key^motherBirth)*4);
                    for(int child=0;child<children;child++)
                    {
                        int birth=motherBirth+19+child*3;if(year-birth<18)continue;long id=PersonId(band,0,birth,child+4);
                        double born=birth+Rng.Value(seed,"individual-birthday",unchecked((int)id));
                        if(born>=motherDied||born-.75>=fatherDied||year-born<18)continue;
                        Consider(id,born,ForagerNotablePeople.DeathYear(f,id,born+ForagerLifeHistory.Lifetime(seed,id)),Rng.Value(seed,"child-sex",unchecked((int)id))>.5,mother,father);
                    }
                }
                if(selected!=null)return selected;
            }
            return null;
        }
        public void RegisterRegionalOfficeholder(PrehistoryState state,ForagerPolity polity,int accessionYear,double? actualYears=null,long excludedPerson=0)
        {
            int ordinal=unchecked((int)(uint)polity.CapitalBand)-1;
            var f=state.Foragers;var raw=ForagerResident(f,polity.CapitalCohort);
            if(raw==null){polity.Officeholder=null;return;}var c=raw;
            if(ordinal<0||ordinal>=ForagerSapiensBandCount(state,c)){polity.Officeholder=null;if(polity.Government!="Council")polity.Ruler="Vacant";return;}
            int key=unchecked(c.Id*104729+ordinal*7919);
            // The regional event only needs an exact birth record and name.
            // Ordinary person queries later materialize body and skills, using
            // the same ID and captured ancestral mean. Observation changes no
            // lifespan, accession date or political outcome.
            var band=new ForagerBandSample{Id=polity.CapitalBand,Cohort=c.Id,District=c.District,Culture=c.Culture,PeopleIdentity=c.Identity,Lineage=c.Lineage,HouseholdSlotCount=1};
            // The capital is in the actual allocated sapiens community prefix,
            // not a random species drawn from the surrounding mixed region.
            band.Lineage=Array.FindIndex(f.Lineages,lineage=>lineage.PlayerSpecies);
            band.Language=ForagerAffiliations.Pick(c.Speech,Rng.Value(World.Recipe.Seed,"band-minority-language",key));
            band.Belief=ForagerAffiliations.Pick(c.Traditions,Rng.Value(World.Recipe.Seed,"band-minority-belief",key));
            double years=actualYears??accessionYear;
            var birth=RegionalOfficeholderRecord(f,World.Recipe.Seed,band.Id,key,years,unchecked((int)polity.Serial^polity.Successions*7919),polity.Officeholder?.LocalPerson,excludedPerson);
            if(birth==null){polity.Officeholder=null;return;}
            var person=new ForagerPersonSample{Id=birth.Id,Household=birth.Household,HouseholdSlot=0,Mother=birth.Mother,Father=birth.Father,Partner=birth.Partner,Female=birth.Female,BirthYear=birth.BirthYear,DeathYear=birth.DeathYear,AgeYears=years-birth.BirthYear,
                Name=polity.Officeholder?.LocalPersonId==birth.Id?polity.Officeholder.Name:LanguageGenerator.Capitalize(LanguageGenerator.WordWithRootSeed(f.Languages[band.Language].Sounds,"person",unchecked((int)birth.Id)).Text)};
            person.Role=(polity.Government=="Council"?"Council convenor of ":"Ruler of ")+polity.Name;
            var office=new HistoricalNotablePerson{Id=-1,Name=person.Name,RecordedYear=accessionYear,BirthYear=(int)Math.Floor(person.BirthYear),ExpectedDeathYear=(int)Math.Floor(person.DeathYear),
                BirthSeconds=(long)(person.BirthYear*SimulationTime.Year),DeathSeconds=(long)(person.DeathYear*SimulationTime.Year),OriginCell=state.Foragers.Districts[c.District].Cell,Cell=state.Foragers.Districts[polity.CapitalDistrict].Cell,
                Culture=c.Culture,State=polity.Id,Faith=band.Belief,Ethnicity=band.PeopleIdentity,Language=band.Language,Sex=person.Female?0:1,
                Roles=polity.Government=="Council"?HistoricalPersonRoles.Administrator:HistoricalPersonRoles.Ruler,Interests=HistoricalPersonRoles.Administrator,
                LocalBand=band.Id,LocalPersonId=person.Id,LocalCohort=band.Cohort,LocalHouseholdSlot=0,LocalPerson=person,LocalLineage=band.Lineage,LocalAppearance=(double[])c.Appearance.Clone(),
                LocalFamily=new[]{birth}};
            if(polity.Officeholder?.LocalPersonId==person.Id)
            {
                // A renewed office is the same human. Moving the capital or
                // changing the surrounding population must not reroll their
                // inherited body when their household is encountered again.
                var prior=polity.Officeholder;office.LocalCohort=prior.LocalCohort;office.LocalLineage=prior.LocalLineage;office.LocalAppearance=(double[])prior.LocalAppearance.Clone();office.Ethnicity=prior.Ethnicity;office.OriginCell=prior.OriginCell;
            }
            polity.Officeholder=office;
            if(polity.Government!="Council")polity.Ruler=person.Name;
            // A reign cannot outlast the same person's actual life. Keep the
            // fractional lifespan on the person; the political queue is yearly.
            polity.NextSuccessionYear=Math.Max(accessionYear+1,Math.Min(polity.NextSuccessionYear,(int)Math.Ceiling(person.DeathYear)));
        }
        public void SyncRegionalOfficeholderResidence(PrehistoryState state,ForagerPolity polity)
        {
            var office=polity.Officeholder;if(office==null||office.LocalBand==polity.CapitalBand)return;
            office=office.Copy();office.LocalBand=polity.CapitalBand;office.Cell=state.Foragers.Districts[polity.CapitalDistrict].Cell;polity.Officeholder=office;
        }
        public PrehistoryState RecordRegionalOfficeholderDeath(PrehistoryState source,int polityId,long serial,ForagerPersonRecord person,long deathSeconds)
        {
            if(!Foraging(source)||person==null||person.Id<=0||deathSeconds<0||deathSeconds>source.Foragers.Seconds)throw new ArgumentException("A notable death must be applied to an owned history at or after its actual time.");
            double died=deathSeconds/(double)SimulationTime.Year;if(died<person.BirthYear)throw new ArgumentException("Notable death precedes birth.");
            var old=source.Foragers.NotableDeaths??Array.Empty<ForagerPersonRecord>();int at=0;while(at<old.Length&&old[at].Id<person.Id)at++;
            if(at<old.Length&&old[at].Id==person.Id&&old[at].DeathYear<=died)return source;
            var next=source.CopyClockOnly();next.DomainToken=new object();var f=next.Foragers=source.Foragers.EventCopy();
            var death=person.Copy();death.DeathYear=Math.Min(death.DeathYear,died);bool replace=at<old.Length&&old[at].Id==person.Id;
            var rows=new ForagerPersonRecord[old.Length+(replace?0:1)];Array.Copy(old,0,rows,0,at);rows[at]=death;Array.Copy(old,at+(replace?1:0),rows,at+1,old.Length-at-(replace?1:0));f.NotableDeaths=rows;
            var contributor=ForagerNotablePeople.ContributorForPerson(f,person.Id);
            if(contributor!=null)
                f.Events=f.Events.Concat(new[]{new ForagerEvent{Seconds=deathSeconds,Kind=ForagerEventKind.NotableDeath,Cohort=contributor.LocalCohort,District=f.Cohorts[contributor.LocalCohort].District,Text=contributor.Name+", who helped develop "+string.Join(" and ",contributor.Deeds.Select(d=>ForagerTechnology.All[d.Technology].Name))+", dies."}}).TakeLast(256).ToArray();
            if(polityId>=0&&polityId<f.Polities.Length&&f.Polities[polityId].Serial==serial&&f.Polities[polityId].EndedYear<0&&f.Polities[polityId].Officeholder?.LocalPersonId==person.Id)
            {
                var p=f.Polities[polityId]=f.Polities[polityId].Copy();string name=p.Officeholder.Name;var lost=p.Officeholder.Copy();lost.LocalPerson.DeathYear=death.DeathYear;lost.DeathSeconds=deathSeconds;lost.DeathYear=(int)Math.Floor(died);p.Officeholder=lost;
                int year=(int)(f.Seconds/SimulationTime.Year);p.NextSuccessionYear=year;
                void Event(ForagerEventKind kind,string text){f.Events=f.Events.Concat(new[]{new ForagerEvent{Seconds=deathSeconds,Kind=kind,Cohort=p.CapitalCohort,District=p.CapitalDistrict,Text=text}}).TakeLast(256).ToArray();}
                Event(ForagerEventKind.RulerSuccession,name+" dies; the governing office must be filled by a living person.");
                ForagerPolities.AdvanceRulers(f,p,World.Recipe.Seed,year,Event,(polity,atYear)=>RegisterRegionalOfficeholder(next,polity,atYear,f.Seconds/(double)SimulationTime.Year));
                if(p.Officeholder==null&&p.Government!="Council")p.Ruler="Vacant";
                long due=Math.Max(f.Seconds+1,(long)p.NextSuccessionYear*SimulationTime.Year);int district=p.CapitalDistrict;
                if(f.PoliticalDue[district]==0||f.PoliticalDue[district]>due){f.PoliticalDue[district]=due;f.PendingEvents=RegionalQueueNode.Push(f.PendingEvents,new SimulationEvent{Process=7,Entity=district,Ticket=f.Seconds/SimulationTime.Day,Due=due});}
                f.NextReviewSeconds=f.PendingEvents.Event.Due;
            }
            next.InvalidateHash();next.Seal();return next;
        }
    }
}
