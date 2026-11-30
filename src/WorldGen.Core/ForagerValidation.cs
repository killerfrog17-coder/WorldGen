using System;
using System.Collections.Generic;
using System.Linq;
namespace WorldGen.Core
{
    public sealed partial class Prehistory
    {
        void ValidateForagerLedger(PrehistoryState s)
        {
            var f=s.Foragers;int year=s.Years;
            void Require(bool ok,string detail){if(!ok)throw new ArgumentException("Invalid foraging ledger: "+detail);}
            bool Finite(double x)=>double.IsFinite(x)&&x>=0;
            bool Unit(double x)=>Finite(x)&&x<=1.000001;
            bool Values(double[] values,int count,double maximum=1)=>values!=null&&values.Length==count&&values.All(x=>Finite(x)&&x<=maximum+.000001);
            bool Years(int[] values)=>values!=null&&values.Length==ForagerTechnology.Count&&values.All(x=>x>=-1&&x<=year);
            Require(Enum.IsDefined(typeof(ForagerDevelopmentStage),f.DevelopmentCap),"development cap");
            Require(f.BoundarySeconds>=0&&f.PopulationAt.Length==f.Districts.Length&&f.ProcessAt.Length==f.Districts.Length*RegionalProcessCount,"regional process clocks");
            Require(f.PendingEvents!=null&&RegionalQueueNode.Entries(f.PendingEvents).All(e=>e.Due>f.Seconds&&e.Process>=0&&e.Process<RegionalProcessCount&&e.Entity>=0&&e.Entity<f.Districts.Length)&&f.PendingEvents.Event.Due==f.NextReviewSeconds,"independent pending regional events");
            Require(f.Biota?.Length==f.Districts.Length,"saved ecological districts");
            Require(f.NextCulture==f.Cultures.Length&&f.NextLanguage==f.Languages.Length&&f.NextBelief==f.Beliefs.Length&&f.NextFamily==f.LanguageFamilies.Length&&f.NextPeople==f.Peoples.Length,"dense identity registries");
            Require(f.NextCohort>=0&&f.Cohorts.All(c=>c.Id>=0&&c.Id<f.NextCohort),"cohort identity counter");
            Require(f.SpeciesShares.Length==f.Districts.Length*f.Lineages.Length,"regional species distribution");
            var ids=f.Cohorts.Select(c=>c.Id).ToHashSet();
            foreach(var d in f.Districts)
            {
                Require(d.Id>=0&&d.Id<f.Districts.Length&&ReferenceEquals(d,f.Districts[d.Id])&&d.Patch>=0&&d.Patch<Patches.Length,"district identity");
                Require(double.IsFinite(d.AreaKm2)&&d.AreaKm2>0&&double.IsFinite(d.Center.Length)&&Math.Abs(d.Center.Length-1)<.000001,"land area and location");
                Require(d.Cells.Length>0&&d.Cells.Contains(d.Cell)&&d.Cells.Distinct().Count()==d.Cells.Length&&d.Cells.All(cell=>cell>=0&&cell<f.CellDistrict.Length&&f.CellDistrict[cell]==d.Id),"district membership");
                Require(d.Passages.All(p=>p.To>=0&&p.To<f.Districts.Length&&p.To!=d.Id&&p.DistanceM>0&&d.Cells.Contains(p.FromCell)&&f.Districts[p.To].Cells.Contains(p.ToCell)&&Finite(p.MountainBarrier)&&Finite(p.WaterCost)),"geographic passages");
                Require(Values(d.Food,5,10)&&Values(d.Seasonality,5),"base ecological opportunities");
                Require(Values(d.CropSuitability,6)&&Values(d.CropBufferedFraction,6)&&new[]{d.HerdOpportunity,d.Clay,d.NativeCopper,d.CopperOre,d.TinOre,d.IronOre}.All(Unit)&&d.HerdTaxa!=null&&d.HerdTaxa.SequenceEqual(d.HerdTaxa.OrderBy(x=>x).Distinct())&&d.HerdTaxa.All(t=>t>=0&&t<World.Ecology.Taxa.Length),"food production and mineral opportunities");
                var resource=f.Resources[d.Id];Require(resource.District==d.Id&&Values(resource.Stock,5)&&Finite(resource.HarvestPressure)&&Finite(resource.HumanDensity)&&resource.LastReviewYear<=year,"resource ledger");
                var bio=f.Biota[d.Id];Require(bio.District==d.Id&&bio.ReviewedYear>=0&&bio.ReviewedYear<=year&&bio.Taxa.Length==bio.Abundance.Length&&Values(bio.Abundance,bio.Taxa.Length)&&Values(bio.FoodAvailability,5,1.6)&&Values(bio.BaselineFood,5,double.MaxValue)&&Unit(bio.ForestCover),"biota abundance/niche ledger");
                Require(bio.Taxa.All(t=>t>=0&&t<World.Ecology.Taxa.Length)&&bio.Taxa.SequenceEqual(bio.Taxa.OrderBy(x=>x).Distinct()),"sorted local taxa");
            }
            for(int cell=0;cell<f.CellDistrict.Length;cell++)Require(f.CellDistrict[cell]==-1||f.CellDistrict[cell]>=0&&f.CellDistrict[cell]<f.Districts.Length&&f.Districts[f.CellDistrict[cell]].Cells.Contains(cell),"cell-to-district lookup");
            foreach(var c in f.Cohorts)
            {
                Require(Math.Abs(Enumerable.Range(0,f.Lineages.Length).Sum(k=>f.SpeciesShare(c,k))-1)<.000001,"regional species shares sum to one");
                Require(c.Parent<0||c.Parent<c.Id&&ids.Contains(c.Parent),"demographic ancestry");
                Require(c.FoundedYear<=year&&c.LastContactYear<=year&&c.LastMigrationYear<=year,"resident dates");
                Require(f.Districts[c.District].Cells.Contains(c.HomeCell)&&f.Districts[c.District].Cells.Contains(c.FrontierCell),"resident home and entry cells");
                Require(Values(c.Knowledge,ForagerTechnology.Count)&&Values(c.Skill,ForagerTechnology.Count)&&Values(c.Use,ForagerTechnology.Count)&&(c.Population==0&&c.Teaching.Length==0||Values(c.Teaching,ForagerTechnology.Count,10))&&(c.Population==0&&c.Innovation.Length==0||Values(c.Innovation,ForagerTechnology.Count)),"technique values");
                Require(Years(c.FirstKnownYear)&&Years(c.FirstSkilledYear)&&Years(c.LastLossYear),"persistent learning history");
                Require((c.Population==0&&c.TeachingFrom.Length==0||Values(c.TeachingFrom,ForagerTechnology.Count)||Values(c.TeachingFrom,ForagerTechnology.Count*2))&&Finite(c.ContactTeaching)&&Finite(c.TeachingAdults),"saved incoming teaching context");
                for(int k=0;k<ForagerTechnology.Count;k++)Require(c.Skill[k]<=c.Knowledge[k]+.000001&&(f.Version==ForagerState.RegionalVersion||c.Use[k]<=c.Skill[k]+.000001),"makers <= familiarity; legacy use <= makers; shared products may serve non-makers");
                Require(Finite(c.Children)&&Finite(c.Adults)&&Finite(c.Elders)&&Math.Abs(c.Children-c.Ages[0]-c.Ages[1])<.000001&&Math.Abs(c.Adults-c.Ages[2]-c.Ages[3])<.000001&&Math.Abs(c.Elders-c.Ages[4])<.000001,"age-stock aggregates");
                Require(Finite(c.Births)&&Finite(c.Deaths)&&Finite(c.Immigration)&&Finite(c.Emigration)&&Finite(c.Capacity)&&Finite(c.MatingContacts)&&Finite(c.BirthRate)&&Finite(c.AdultMortality)&&Finite(c.ChildMortality)&&Finite(c.ElderMortality),"vital rates and totals");
                Require(Unit(c.Occupation)&&Unit(c.WinterSecurity)&&Unit(c.Health)&&Unit(c.Isolation)&&Unit(c.Connectivity)&&Unit(c.ConflictPressure)&&Finite(c.FoodSecurity)&&c.FoodSecurity<=1.500001,"livelihood constraints");
                Require((Values(c.Appearance,8)||Values(c.Appearance,HumanPhenotypes.Count))&&Values(c.Admixture,f.Lineages.Length)&&Math.Abs(c.Admixture.Sum()-1)<.000001,"appearance and mixed ancestry");
                bool Affiliations(ForagerAffiliation[] profile,int count)=>profile!=null&&profile.Length>0&&profile.All(x=>x.Id>=0&&x.Id<count&&Unit(x.Share)&&x.Share>0)&&profile.Select(x=>x.Id).SequenceEqual(profile.Select(x=>x.Id).OrderBy(x=>x).Distinct())&&Math.Abs(profile.Sum(x=>x.Share)-1)<.000001;
                Require(Affiliations(c.Speech,f.Languages.Length)&&Affiliations(c.Traditions,f.Beliefs.Length),"complete resident affiliations");
                Require(c.Language==c.Speech.OrderByDescending(x=>x.Share).ThenBy(x=>x.Id).First().Id&&c.Belief==c.Traditions.OrderByDescending(x=>x.Share).ThenBy(x=>x.Id).First().Id,"derived majority affiliations");
                Require(c.MinorityLanguage>=-1&&c.MinorityLanguage<f.Languages.Length&&c.MinorityBelief>=-1&&c.MinorityBelief<f.Beliefs.Length&&Unit(c.MinorityLanguageShare)&&Unit(c.MinorityBeliefShare)&&Unit(c.BilingualShare),"resident minorities");
                Require(c.ShockStart>=0&&c.ShockEnd>=c.ShockStart&&Finite(c.ShockSeverity),"shock timing");
            }
            Require(Finite(f.InitialPopulation)&&f.InitialPopulation>0&&Math.Abs(f.Cohorts.Sum(c=>c.Population+c.Deaths-c.Births)-f.InitialPopulation)<.05,"global birth/death conservation");
            Require(Math.Abs(f.Cohorts.Sum(c=>c.Immigration-c.Emigration))<.0001,"global migrant conservation");
            foreach(var l in f.Lineages)
            {
                Require(l.Id>=0&&l.Id<f.Lineages.Length&&ReferenceEquals(l,f.Lineages[l.Id])&&l.Parent<l.Id&&l.OriginDistrict>=0&&l.OriginDistrict<f.Districts.Length,"lineage identity/parent");
                Require(Unit(l.CulturalLearning)&&Unit(l.SymbolicPotential),"explicit lineage capacities");
                Require(Finite(l.AdultMassKg)&&l.AdultMassKg>=25&&l.AdultMassKg<120&&Finite(l.StatureM)&&l.StatureM>1&&l.StatureM<2.3&&Unit(l.Compactness)&&Unit(l.LimbRatio)&&Unit(l.FaceProjection)&&Unit(l.BrowRidge)&&Unit(l.JawBreadth)&&Unit(l.NoseForm),"human phenotype");
                Require(l.AncestralRoute.Length>0&&l.AncestralRoute[0]==l.AncestorOrigin&&l.AncestralRoute.Last()==l.OriginDistrict&&l.AncestralRoute.Zip(l.AncestralRoute.Skip(1),(a,b)=>f.Districts[a].Passages.Any(p=>p.To==b)).All(x=>x),"connected ancestral human dispersal");
                Require(l.Parent<0||l.SeparationYears<f.Lineages[l.Parent].SeparationYears,"descendant separation must follow its ancestral separation");
            }
            Require(f.Lineages.Count(l=>l.PlayerSpecies)==1&&f.Lineages.Select(l=>l.ScientificName).Distinct().Count()==f.Lineages.Length,"distinct lineages and designated player species");
            foreach(var c in f.Cultures)Require(c.Id>=0&&c.Id<f.Cultures.Length&&ReferenceEquals(c,f.Cultures[c.Id])&&c.Parent<c.Id&&c.OriginDistrict>=0&&c.OriginDistrict<f.Districts.Length&&c.FoundedYear<=year&&Values(c.FoodPreference,5)&&Values(c.TechniquePreference,ForagerTechnology.Count)&&new[]{c.FoodSharing,c.GuestAccess,c.KinObligation,c.ExchangeOpenness,c.PrestigeCompetition,c.ConflictAvoidance,c.MarriageMobility,c.ChildcareCooperation}.All(Unit),"cultural practice registry");
            foreach(var p in f.Peoples)Require(p.Id>=0&&p.Id<f.Peoples.Length&&ReferenceEquals(p,f.Peoples[p.Id])&&p.Parent<p.Id&&p.OriginDistrict>=0&&p.OriginDistrict<f.Districts.Length&&p.FoundedYear<=year&&p.Affinities.All(x=>x>=0&&x<f.Peoples.Length),"heritage registry");
            foreach(var l in f.Languages)Require(ReferenceEquals(l,f.Languages[l.Id])&&l.Parent<l.Id&&l.FoundedYear<=year&&l.LastChangeYear<=year&&l.RootYears.Length==ForagerLanguages.Concepts.Length&&l.RootYears.All(x=>x<=year)&&Values(l.Rates,l.Roots.Length,.01)&&Values(l.Grammar,10)&&Unit(l.NarrativePractice)&&Unit(l.TechnicalRegister)&&Unit(l.RitualRegister),"speech history and registers");
            foreach(var family in f.LanguageFamilies)Require(family.Id>=0&&family.Id<f.LanguageFamilies.Length&&ReferenceEquals(family,f.LanguageFamilies[family.Id])&&family.Parent<family.Id&&family.FounderLanguage>=0&&family.FounderLanguage<f.Languages.Length&&family.FoundedYear<=year&&family.ReferenceRoots.Length==ForagerLanguages.Concepts.Length,"recognisable family genealogy");
            foreach(var b in f.Beliefs)Require(b.Id>=0&&b.Id<f.Beliefs.Length&&ReferenceEquals(b,f.Beliefs[b.Id])&&b.Parent<b.Id&&b.Family>=0&&b.Family<f.Beliefs.Length&&b.FoundedYear<=year&&b.SacredCells.All(x=>x>=0&&x<World.Surface.Cells.Length)&&b.FoodTaboos.All(x=>x>=0&&x<5)&&new[]{b.Animacy,b.AncestorPresence,b.Afterlife,b.RitualSpecialists,b.HealingRites,b.CollectiveRites,b.ReciprocityWithGame,b.CreatorNarrative}.All(Unit),"local belief traditions");
            Require(f.Exchanges.Select(e=>(e.A,e.B)).Distinct().Count()==f.Exchanges.Length&&f.Exchanges.All(e=>e.A<e.B&&ids.Contains(e.A)&&ids.Contains(e.B)&&e.SinceYear<=year&&e.LastMeetingYear<=year&&new[]{e.Strength,e.Kinship,e.Hospitality,e.Trade,e.Bilingualism,e.Hostility}.All(Unit)),"exchange network");
            Require(f.Discoveries.Select(x=>x.Id).SequenceEqual(Enumerable.Range(0,f.Discoveries.Length))&&f.Discoveries.All(x=>x.Technique>=0&&x.Technique<ForagerTechnology.Count&&ids.Contains(x.Cohort)&&x.District>=0&&x.District<f.Districts.Length&&x.Year>=0&&x.Year<=year),"persistent local innovation provenance");
            Require(f.Discoveries.Count(d=>d.Contributor!=null)<=3,"bounded significant first-world discovery contributors");
            Require(f.Discoveries.Where(d=>d.Contributor!=null).Select(d=>d.Contributor.LocalPersonId).Distinct().Count()==f.Discoveries.Count(d=>d.Contributor!=null),"distinct actual significant contributors");
            foreach(var discovery in f.Discoveries)if(discovery.Contributor!=null)
            {Require(!f.Discoveries.Take(discovery.Id).Any(d=>d.Technique==discovery.Technique),"contributor belongs to the first actual world discovery");ForagerNotablePeople.ValidateContributor(discovery);Require(ForagerSpeciesTechnology.Sapiens(f,discovery.Contributor.LocalLineage),"actual sapiens contributor");}
            Require(f.Events.All(e=>e.Seconds>=0&&e.Seconds<=f.Seconds&&(e.Cohort<0||ids.Contains(e.Cohort))&&e.District>=-1&&e.District<f.Districts.Length),"recent event chronology");
            Require(f.RegionPolity.Length==f.Districts.Length&&f.RegionControl.Length==f.Districts.Length&&f.RegionPolityCost.Length==f.Districts.Length&&f.PoliticalDue.Length==f.Districts.Length,"regional administrative lookup sizes");
            var politicalEvents=RegionalQueueNode.Entries(f.PendingEvents).Where(e=>e.Process==7).Select(e=>(e.Entity,e.Due)).ToHashSet();
            Require(f.NextPolitySerial>=1&&f.StatesEnded>=0&&f.RulerSuccessions>=0&&f.Polities.Length<=Math.Max(8,f.Districts.Length*2),"bounded polity history and counters");
            Require(f.Polities.Select(p=>p.Serial).Distinct().Count()==f.Polities.Length,"retained polity serials");
            foreach(var polity in f.Polities)
            {
                Require(polity.Id>=0&&polity.Id<f.Polities.Length&&ReferenceEquals(polity,f.Polities[polity.Id])&&polity.Serial>0&&polity.Serial<f.NextPolitySerial&&polity.PredecessorSerial>=0&&polity.PredecessorSerial<polity.Serial,"polity identity and predecessor serial");
                Require(polity.Culture>=0&&polity.Culture<f.Cultures.Length&&polity.CapitalDistrict>=0&&polity.CapitalDistrict<f.Districts.Length&&ids.Contains(polity.CapitalCohort)&&f.Cohorts[polity.CapitalCohort].District==polity.CapitalDistrict&&polity.CapitalBand==(((long)(polity.CapitalCohort+1)<<32)|1u),"stable procedural capital provenance");
                Require(polity.FoundedYear>=0&&polity.FoundedYear<=year&&(polity.EndedYear<0||polity.EndedYear>=polity.FoundedYear&&polity.EndedYear<=year)&&polity.LastReviewYear>=polity.FoundedYear&&polity.LastReviewYear<=year&&polity.RulerSince>=polity.FoundedYear&&polity.RulerSince<=year&&polity.NextSuccessionYear>polity.RulerSince&&polity.Dynasty>=1&&polity.Successions>=0,"political and succession chronology");
                Require(new[]{polity.Administration,polity.Cohesion,polity.Legitimacy,polity.Exhaustion}.All(Unit)&&double.IsFinite(polity.Treasury)&&polity.Name!=null&&polity.Name.Length>0&&polity.Ruler!=null&&polity.Government!=null,"finite polity support and labels");
                ForagerNotablePeople.Validate(polity);
                Require(polity.Districts.Length<=ForagerPolities.MaximumDistricts&&polity.Districts.SequenceEqual(polity.Districts.OrderBy(d=>d).Distinct())&&polity.Districts.All(d=>d>=0&&d<f.Districts.Length),"bounded sorted regional membership");
                if(polity.EndedYear<0)Require(polity.Districts.Length>0&&polity.Districts.Contains(polity.CapitalDistrict)&&polity.Districts.All(d=>f.RegionPolity[d]==polity.Id),"live polity ownership and capital");
            }
            for(int region=0;region<f.Districts.Length;region++)
            {
                int owner=f.RegionPolity[region];Require(owner>=-1&&owner<f.Polities.Length&&Unit(f.RegionControl[region])&&Finite(f.RegionPolityCost[region])&&(owner<0?f.RegionControl[region]==0&&f.RegionPolityCost[region]==0:f.Polities[owner].EndedYear<0&&f.Polities[owner].Districts.Contains(region)),"reciprocal region administration lookup");
                Require(f.PoliticalDue[region]==0||f.PoliticalDue[region]>f.Seconds&&politicalEvents.Contains((region,f.PoliticalDue[region])),"admitted political review has a matching queued event");
            }
            Require(f.PolityRelations.Length<=Math.Max(32,f.Districts.Length*4)&&f.PolityRelations.Select(r=>r.Key).SequenceEqual(f.PolityRelations.Select(r=>r.Key).OrderBy(x=>x).Distinct()),"bounded sparse sorted state relations");
            foreach(var relation in f.PolityRelations)Require(relation.A>=0&&relation.A<relation.B&&relation.B<f.Polities.Length&&f.Polities[relation.A].EndedYear<0&&f.Polities[relation.B].EndedYear<0&&double.IsFinite(relation.Trust)&&relation.Trust>=-1&&relation.Trust<=1&&relation.WarSince<=year&&relation.LastConflictYear<=year&&relation.LastContactYear<=year&&relation.TruceUntil>=0,"current state diplomacy");
        }
    }
}

