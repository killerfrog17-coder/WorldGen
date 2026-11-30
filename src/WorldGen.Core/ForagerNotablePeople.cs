using System;
using System.Linq;

namespace WorldGen.Core
{
    // A current public office is sparse regional information. Its person is a
    // real deterministic household member, not a second demographic ledger.
    // Prior ordinary rulers are not appended to a planet-wide person archive.
    public static class ForagerNotablePeople
    {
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
        public static void Validate(ForagerPolity polity)
        {
            var p=polity.Officeholder;if(p==null)return;var person=p.LocalPerson;
            if(person==null||p.LocalPersonId<=0||person.Id!=p.LocalPersonId||p.LocalBand!=polity.CapitalBand||p.LocalHouseholdSlot!=0||person.HouseholdSlot!=0||p.Name!=person.Name||person.AgeYears<18||person.BirthYear>=person.DeathYear||!double.IsFinite(person.DeathYear)||p.LocalFamily==null||!p.LocalFamily.Any(r=>r.Id==person.Id))
                throw new ArgumentException("Invalid actual regional officeholder identity.");
            person.Phenotype?.Validate();
        }
    }

    public sealed partial class Prehistory
    {
        public void RegisterRegionalOfficeholder(PrehistoryState state,ForagerPolity polity,int accessionYear)
        {
            int ordinal=unchecked((int)(uint)polity.CapitalBand)-1;
            var f=state.Foragers;var raw=ForagerResident(f,polity.CapitalCohort);
            if(raw==null){polity.Officeholder=null;return;}var c=ForagerAdoption.Project(f,raw);
            int key=unchecked(c.Id*104729+ordinal*7919);
            // Sample the same source household, but materialize only the one
            // selected adult. No camp geography, food query, complete band or
            // other family members' skill/body profiles are needed per reign.
            var band=new ForagerBandSample{Id=polity.CapitalBand,Cohort=c.Id,District=c.District,Culture=c.Culture,PeopleIdentity=c.Identity,Lineage=c.Lineage,HouseholdSlotCount=1,Techniques=new bool[ForagerTechnology.Count]};
            double draw=Rng.Value(World.Recipe.Seed,"regional-band-species",key),sum=0;
            for(int k=0;k<f.Lineages.Length;k++){sum+=f.SpeciesShare(c,k);if(draw<sum){band.Lineage=k;break;}}
            band.Language=ForagerAffiliations.Pick(c.Speech,Rng.Value(World.Recipe.Seed,"band-minority-language",key));
            band.Belief=ForagerAffiliations.Pick(c.Traditions,Rng.Value(World.Recipe.Seed,"band-minority-belief",key));
            FillForagerBandTechniques(c,band,key);
            band.Members=ForagerHouseholds(f,c,band,accessionYear,key,new[]{0},unchecked((int)polity.Serial^polity.Successions*7919),polity.Officeholder?.LocalPersonId??0);
            if(band==null){polity.Officeholder=null;return;}
            if(band.Members.Length==0){polity.Officeholder=null;return;}
            var person=band.Members[0].Copy();
            person.Role=(polity.Government=="Council"?"Council convenor of ":"Ruler of ")+polity.Name;
            var office=new HistoricalNotablePerson{Id=-1,Name=person.Name,RecordedYear=accessionYear,BirthYear=(int)Math.Floor(person.BirthYear),ExpectedDeathYear=(int)Math.Floor(person.DeathYear),
                BirthSeconds=(long)(person.BirthYear*SimulationTime.Year),DeathSeconds=(long)(person.DeathYear*SimulationTime.Year),OriginCell=state.Foragers.Districts[c.District].Cell,Cell=state.Foragers.Districts[polity.CapitalDistrict].Cell,
                Culture=c.Culture,State=polity.Id,Faith=band.Belief,Ethnicity=band.PeopleIdentity,Language=band.Language,Sex=person.Female?0:1,
                Roles=polity.Government=="Council"?HistoricalPersonRoles.Administrator:HistoricalPersonRoles.Ruler,Interests=HistoricalPersonRoles.Administrator,
                LocalBand=band.Id,LocalPersonId=person.Id,LocalCohort=band.Cohort,LocalHouseholdSlot=0,LocalPerson=person,
                LocalFamily=band.FamilyRecords.Select(p=>p.Copy()).ToArray()};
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
    }
}
