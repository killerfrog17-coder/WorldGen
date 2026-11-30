using System;
using System.Linq;

namespace WorldGen.Core
{
    // One controlled resident, not a new global population agent. Keep the
    // original identity and family links when local procedural people unload.
    [Serializable] public sealed class PlayerIdentity
    {
        public long Group;
        public int Cohort,District,Culture,Language,Belief,Lineage;
        public string BandName="",CultureName="",LanguageName="",BeliefName="",LineageName="";
        public ForagerPersonSample Person;
        public ForagerPersonRecord[] Family=Array.Empty<ForagerPersonRecord>();
        public bool[] Techniques=Array.Empty<bool>();
        public PlayerIdentity Copy()
        {
            var copy=(PlayerIdentity)MemberwiseClone();copy.Person=CopyPerson(Person);
            copy.Family=Family.Select(p=>new ForagerPersonRecord{Id=p.Id,Household=p.Household,Mother=p.Mother,Father=p.Father,Partner=p.Partner,Female=p.Female,BirthYear=p.BirthYear,DeathYear=p.DeathYear}).ToArray();
            copy.Techniques=(bool[])Techniques.Clone();return copy;
        }
        public static ForagerPersonSample CopyPerson(ForagerPersonSample p)=>p==null?null:new ForagerPersonSample{
            Id=p.Id,Household=p.Household,Mother=p.Mother,Father=p.Father,Partner=p.Partner,Name=LanguageGenerator.Capitalize(p.Name),Role=p.Role,Female=p.Female,
            AgeYears=p.AgeYears,BirthYear=p.BirthYear,DeathYear=p.DeathYear,Appearance=(double[])p.Appearance.Clone(),Knowledge=(double[])p.Knowledge.Clone(),Skills=(double[])p.Skills.Clone(),
            Phenotype=p.Phenotype?.Copy(),Grooming=p.Grooming?.Copy(),
            Languages=p.Languages.Select(l=>new ForagerLanguageKnowledge{Language=l.Language,Fluency=l.Fluency,Native=l.Native}).ToArray()};
        public void Validate()
        {
            if(Group<=0||Person==null||Person.Id<=0||string.IsNullOrWhiteSpace(Person.Name)||Family==null||Techniques==null||
                Person.Appearance==null||Person.Knowledge==null||Person.Skills==null||Person.Languages==null||!double.IsFinite(Person.AgeYears)||Person.AgeYears<18)
                throw new ArgumentException("Invalid controlled resident identity.");
            Person.Name=LanguageGenerator.Capitalize(Person.Name);
            Person.Phenotype?.Validate();
        }
    }
    public sealed class ResidentEntry
    {public PlayerIdentity Identity;public HumanGroupSituation Group;public HumanActivitySample Activity;public V Position;}
    public static class PlayerWorldEntry
    {
        public static int Variant(ForagerPersonSample person)
        {
            // A rig/build choice, not a pigmentation or ethnicity lookup.
            double build=person.Phenotype?.Trait(HumanFormTrait.Build)??.5;
            int frame=build<.36?0:build>.66?2:1;
            return frame*2+(person.Female?0:1);
        }
        public static ResidentEntry RandomResident(World world,PlaySession play,int seed,Prehistory history=null)
        {
            var state=world.Prehistory;if(!Prehistory.Foraging(state))throw new InvalidOperationException("There are no simulated human communities at this time.");
            history=history??new Prehistory(world);var f=state.Foragers;var rng=new Random(seed);
            var cohorts=f.Cohorts.Select(c=>(cohort:c,count:history.ForagerSapiensBandCount(state,c))).Where(p=>p.count>0).ToArray();
            double total=cohorts.Sum(p=>(double)p.count);
            var clock=new HumanLifeClock(Math.Max(0,SimulationTime.Seconds(state)+play.PendingHistorySeconds+play.CalendarOffsetSeconds),play.SolarDays,play.Settings.RealMinutesPerDay,play.Settings.CalendarDaysPerDay,play.Settings.HorizontalScale,play.PrimeMeridianLongitude);
            var planner=new HumanLocalLife(world,history);
            for(int attempt=0;attempt<8192&&total>0;attempt++)
            {
                double rank=rng.NextDouble()*total;var chosen=cohorts[cohorts.Length-1];
                foreach(var entry in cohorts){rank-=entry.count;if(rank<0){chosen=entry;break;}}
                int ordinal=rng.Next(chosen.count);long id=((long)(chosen.cohort.Id+1)<<32)|(uint)(ordinal+1);
                if(!HumanLocalLife.SpatialAdmission(world.Recipe.Seed,id,play.Settings.HorizontalScale)&&history.ForagerCommunityPeople(state,chosen.cohort,ordinal,chosen.count)<=600)continue;
                var group=planner.Group(state,clock,chosen.cohort.Id,ordinal);if(group==null||group.Band.People>600)continue;
                var residents=planner.Residents(group);
                var adults=residents.Members.Where(p=>p.AgeYears>=18&&!play.Humans.People.Any(m=>m.Person==p.Id&&(m.Dead||m.Health<=0))).ToArray();
                if(adults.Length==0)continue;
                var person=adults[rng.Next(adults.Length)];var remembered=play.Humans.People.FirstOrDefault(p=>p.Person==person.Id);
                if(remembered?.Phenotype!=null){person.Phenotype=remembered.Phenotype.Copy();person.Grooming=remembered.Grooming?.Copy()??person.Grooming;}
                var activity=planner.Activity(group,residents,person,clock,18,0);
                var identity=new PlayerIdentity{Group=id,Cohort=residents.Cohort,District=residents.District,Culture=residents.Culture,Language=residents.Language,Belief=residents.Belief,Lineage=residents.Lineage,
                    BandName=residents.Name,CultureName=f.Cultures[residents.Culture].Name,LanguageName=f.Languages[residents.Language].Name,BeliefName=f.Beliefs[residents.Belief].Name,LineageName=f.Lineages[residents.Lineage].Name,
                    Person=person,Family=residents.FamilyRecords,Techniques=residents.Techniques}.Copy();
                return new ResidentEntry{Identity=identity,Group=group,Activity=activity,Position=activity.Position};
            }
            throw new InvalidOperationException("No living adult in a band or village was found at this time and world scale. Direct city-resident entry is not available in this prototype; enter on random land in Creative.");
        }
    }
}
