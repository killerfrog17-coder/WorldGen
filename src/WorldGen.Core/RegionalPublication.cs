using System;
using System.Linq;
namespace WorldGen.Core
{
    [Serializable] public sealed class RegionalChanges<T> where T:class
    {
        public int Length;public int[] Indices;public T[] Values;
        public static RegionalChanges<T> Between(T[] before,T[] after)
        {var ids=Enumerable.Range(0,after.Length).Where(i=>i>=before.Length||!ReferenceEquals(before[i],after[i])).ToArray();return new RegionalChanges<T>{Length=after.Length,Indices=ids,Values=ids.Select(i=>after[i]).ToArray()};}
        public T[] Apply(T[] before)
        {var result=new T[Length];Array.Copy(before,result,Math.Min(before.Length,Length));for(int i=0;i<Indices.Length;i++)result[Indices[i]]=Values[i];return result;}
    }
    [Serializable] public sealed class RegionalBiotaUpdate
    {
        public int District,ReviewedYear;public double ForestCover;public double[] FoodAvailability;
        public static RegionalBiotaUpdate[] Between(ForagerBiotaDistrict[] before,ForagerBiotaDistrict[] after)
            =>Enumerable.Range(0,after.Length).Where(i=>!ReferenceEquals(before[i],after[i])).Select(i=>new RegionalBiotaUpdate{District=i,ReviewedYear=after[i].ReviewedYear,ForestCover=after[i].ForestCover,FoodAvailability=after[i].FoodAvailability}).ToArray();
        public void Apply(ForagerBiotaDistrict[] rows)
        {var old=rows[District];rows[District]=new ForagerBiotaDistrict{District=District,ReviewedYear=ReviewedYear,ForestCover=ForestCover,FoodAvailability=FoodAvailability,Taxa=old.Taxa,Abundance=old.Abundance,BaselineFood=old.BaselineFood};}
    }
    // Transient replication of a committed regional publication. It contains
    // changed regional records, never terrain or procedurally generated camps.
    [Serializable] public sealed class RegionalPublication
    {
        public bool ClockOnly;
        public long From,Seconds,Boundary,NextReview,ProcessedEvents;
        public int NextCohort,NextCulture,NextLanguage,NextBelief,NextFamily,NextPeople;
        public RegionalQueueNode Queue;
        public long[] PopulationAt,ProcessAt;public int[] Residents;public double[] Species;
        public int[] RegionPolity;public double[] RegionControl,RegionPolityCost;public long[] PoliticalDue;
        public long NextPolitySerial,StatesEnded,RulerSuccessions;
        public RegionalChanges<ForagerPolity> Polities;
        public ForagerPolityRelation[] PolityRelations;public ForagerPersonRecord[] NotableDeaths;
        public RegionalChanges<CultureIdentity> SocietyCultures;
        public RegionalChanges<ForagerCohort> People;
        public RegionalChanges<ForagerAdoptionPlan> Adoption;
        public RegionalChanges<ForagerResources> Resources;
        public RegionalBiotaUpdate[] Biota;
        public RegionalChanges<ForagerCulture> Cultures;
        public RegionalChanges<ForagerPeopleIdentity> Identities;
        public RegionalChanges<ForagerLanguage> Languages;
        public RegionalChanges<ForagerLanguageFamily> Families;
        public RegionalChanges<ForagerBelief> Beliefs;
        public ForagerEvent[] Events;public ForagerDiscovery[] Discoveries;
        public static RegionalPublication Header(long from,PrehistoryState state)
        {var b=state.Foragers;return new RegionalPublication{From=from,Seconds=b.Seconds,Boundary=b.BoundarySeconds,NextReview=b.NextReviewSeconds,ProcessedEvents=b.ProcessedEvents,NextCohort=b.NextCohort,NextCulture=b.NextCulture,NextLanguage=b.NextLanguage,NextBelief=b.NextBelief,NextFamily=b.NextFamily,NextPeople=b.NextPeople,RegionPolity=b.RegionPolity,RegionControl=b.RegionControl,RegionPolityCost=b.RegionPolityCost,PoliticalDue=b.PoliticalDue,NextPolitySerial=b.NextPolitySerial,StatesEnded=b.StatesEnded,RulerSuccessions=b.RulerSuccessions,PolityRelations=b.PolityRelations,NotableDeaths=b.NotableDeaths,Queue=b.PendingEvents,PopulationAt=b.PopulationAt,ProcessAt=b.ProcessAt,Residents=b.RegionResidents,Species=b.SpeciesShares,Events=b.Events,Discoveries=b.Discoveries};}
        public static RegionalPublication Between(PrehistoryState before,PrehistoryState after)
        {
            var a=before.Foragers;var b=after.Foragers;
            if(PrehistoryState.SameDomain(before,after))return new RegionalPublication{ClockOnly=true,From=a.Seconds,Seconds=b.Seconds};
            return new RegionalPublication{From=a.Seconds,Seconds=b.Seconds,Boundary=b.BoundarySeconds,NextReview=b.NextReviewSeconds,ProcessedEvents=b.ProcessedEvents,NextCohort=b.NextCohort,NextCulture=b.NextCulture,NextLanguage=b.NextLanguage,NextBelief=b.NextBelief,NextFamily=b.NextFamily,NextPeople=b.NextPeople,
                RegionPolity=b.RegionPolity,RegionControl=b.RegionControl,RegionPolityCost=b.RegionPolityCost,PoliticalDue=b.PoliticalDue,NextPolitySerial=b.NextPolitySerial,StatesEnded=b.StatesEnded,RulerSuccessions=b.RulerSuccessions,PolityRelations=b.PolityRelations,NotableDeaths=b.NotableDeaths,Queue=b.PendingEvents,PopulationAt=b.PopulationAt,ProcessAt=b.ProcessAt,Residents=b.RegionResidents,Species=b.SpeciesShares,
                Polities=RegionalChanges<ForagerPolity>.Between(a.Polities,b.Polities),SocietyCultures=RegionalChanges<CultureIdentity>.Between(before.Society.Cultures,after.Society.Cultures),Adoption=RegionalChanges<ForagerAdoptionPlan>.Between(a.Adoption,b.Adoption),People=RegionalChanges<ForagerCohort>.Between(a.Cohorts,b.Cohorts),Resources=RegionalChanges<ForagerResources>.Between(a.Resources,b.Resources),Biota=RegionalBiotaUpdate.Between(a.Biota,b.Biota),Cultures=RegionalChanges<ForagerCulture>.Between(a.Cultures,b.Cultures),Identities=RegionalChanges<ForagerPeopleIdentity>.Between(a.Peoples,b.Peoples),Languages=RegionalChanges<ForagerLanguage>.Between(a.Languages,b.Languages),Families=RegionalChanges<ForagerLanguageFamily>.Between(a.LanguageFamilies,b.LanguageFamilies),Beliefs=RegionalChanges<ForagerBelief>.Between(a.Beliefs,b.Beliefs),Events=b.Events,Discoveries=b.Discoveries};
        }
        public PrehistoryState Apply(PrehistoryState before)
        {
            if(before.Foragers.Seconds!=From)throw new InvalidOperationException("Regional publication is out of order.");
            if(ClockOnly){var clock=before.CopyClockOnly();clock.Foragers=before.Foragers.ClockCopy();clock.Paleolithic=before.Paleolithic.Copy();clock.Foragers.Seconds=clock.Paleolithic.Seconds=Seconds;clock.Years=(int)(Seconds/SimulationTime.Year);clock.InvalidateHash();return clock;}
            var next=before.CopyClockOnly();next.DomainToken=new object();var f=next.Foragers=before.Foragers.ClockCopy();next.Paleolithic=before.Paleolithic.Copy();
            f.Seconds=Seconds;f.BoundarySeconds=Boundary;f.NextReviewSeconds=NextReview;f.ProcessedEvents=ProcessedEvents;f.PendingEvents=Queue;
            f.NextCohort=NextCohort;f.NextCulture=NextCulture;f.NextLanguage=NextLanguage;f.NextBelief=NextBelief;f.NextFamily=NextFamily;f.NextPeople=NextPeople;
            f.PopulationAt=PopulationAt;f.ProcessAt=ProcessAt;f.RegionResidents=Residents;f.SpeciesShares=Species;
            f.RegionPolity=RegionPolity;f.RegionControl=RegionControl;f.RegionPolityCost=RegionPolityCost;f.PoliticalDue=PoliticalDue;f.NextPolitySerial=NextPolitySerial;f.StatesEnded=StatesEnded;f.RulerSuccessions=RulerSuccessions;f.Polities=Polities.Apply(f.Polities);f.PolityRelations=PolityRelations;f.NotableDeaths=NotableDeaths;
            next.Society=(SocietyState)before.Society.CopyDemographicKnowledge();next.Society.Cultures=SocietyCultures.Apply(before.Society.Cultures);
            f.Cohorts=People.Apply(f.Cohorts);f.Adoption=Adoption.Apply(f.Adoption);f.Resources=Resources.Apply(f.Resources);f.Biota=(ForagerBiotaDistrict[])f.Biota.Clone();foreach(var update in Biota)update.Apply(f.Biota);f.Cultures=Cultures.Apply(f.Cultures);f.Peoples=Identities.Apply(f.Peoples);f.Languages=Languages.Apply(f.Languages);f.LanguageFamilies=Families.Apply(f.LanguageFamilies);f.Beliefs=Beliefs.Apply(f.Beliefs);f.Events=Events;f.Discoveries=Discoveries;
            next.Years=(int)(Seconds/SimulationTime.Year);next.Paleolithic.Seconds=Seconds;next.Paleolithic.BoundarySeconds=Boundary;next.InvalidateHash();return next;
        }
    }
}
