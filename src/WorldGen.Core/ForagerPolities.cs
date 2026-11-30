using System;
using System.Collections.Generic;
using System.Linq;
namespace WorldGen.Core
{
    [Serializable] public sealed class ForagerPolity
    {
        public int Id,Culture,CapitalDistrict,CapitalCohort,FoundedYear,EndedYear=-1,LastReviewYear,RulerSince,NextSuccessionYear,Dynasty=1,Successions,Conquests;
        public long Serial,CapitalBand,PredecessorSerial;
        public string Name="",CapitalName="",Ruler="",Government="Council";
        public HistoricalNotablePerson Officeholder;
        public double Administration,Cohesion,Legitimacy,Treasury,Exhaustion;
        public int[] Districts=Array.Empty<int>();
        public ForagerPolity Copy(){var p=(ForagerPolity)MemberwiseClone();p.Districts=(int[])Districts.Clone();p.Officeholder=Officeholder?.Copy();return p;}
    }
    [Serializable] public sealed class ForagerPolityRelation
    {
        public int A,B,WarSince=-1,TruceUntil,LastConflictYear,LastContactYear;
        public double Trust;public bool Trade;
        public long Key=>((long)A<<32)|(uint)B;
        public ForagerPolityRelation Copy()=>(ForagerPolityRelation)MemberwiseClone();
    }
    public readonly struct ForagerPoliticalSite
    {
        public readonly long Band;public readonly int Cohort,Population;public readonly string Name;
        public ForagerPoliticalSite(long band,int cohort,int population,string name){Band=band;Cohort=cohort;Population=population;Name=name;}
    }
    // Regional administration over the existing population. These records do
    // not contain a second city, household, person or demographic ledger.
    public static class ForagerPolities
    {
        public const int MaximumDistricts=64;
        public static void Initialize(ForagerState f)
        {
            f.RegionPolity=Enumerable.Repeat(-1,f.Districts.Length).ToArray();f.RegionControl=new double[f.Districts.Length];f.RegionPolityCost=new double[f.Districts.Length];f.PoliticalDue=new long[f.Districts.Length];
            f.Polities=Array.Empty<ForagerPolity>();f.PolityRelations=Array.Empty<ForagerPolityRelation>();f.NextPolitySerial=1;f.StatesEnded=f.RulerSuccessions=0;
        }
        public static ForagerCohort Resident(ForagerState f,int district)
        {int id=district>=0&&district<f.RegionResidents.Length?f.RegionResidents[district]:-1;return id>=0&&id<f.Cohorts.Length?f.Cohorts[id]:null;}
        public static int Owner(ForagerState f,int district)
        {int id=district>=0&&district<f.RegionPolity.Length?f.RegionPolity[district]:-1;return id>=0&&id<f.Polities.Length&&f.Polities[id].EndedYear<0?id:-1;}
        public static double Administration(ForagerCohort c)
            =>c==null?0:D.Clamp(.4*ForagerProduction.Use(c,ForagerDevelopment.WrittenAccounts)+.25*ForagerProduction.Use(c,ForagerDevelopment.MarketExchange)+.2*ForagerProduction.Use(c,32)+.15*ForagerProduction.Use(c,ForagerDevelopment.Joinery));
        public static bool Eligible(ForagerState f,int district,ForagerPoliticalSite site)
        {
            var c=Resident(f,district);if(c==null||site.Band==0||site.Population<400||ForagerSpeciesTechnology.Population(f,c)<3000)return false;
            var projected=ForagerAdoption.Project(f,c);return f.Cultures[c.Culture].Residence==ForagerResidence.SettledVillage&&ForagerDevelopment.Classify(projected)>=ForagerDevelopmentStage.Neolithic&&Administration(projected)>=.25;
        }
        public static bool CanFound(ForagerState f,int district,ForagerPoliticalSite site)
        {
            if(!Eligible(f,district,site))return false;var c=ForagerAdoption.Project(f,Resident(f,district));
            return site.Population>=750&&ForagerSpeciesTechnology.Population(f,c)>=6000&&c.FoodSecurity>.8&&Administration(c)>=.35&&
                Math.Max(ForagerProduction.Use(c,23),ForagerProduction.Use(c,32))>=.35&&c.Connectivity>=.12;
        }
        public static double Population(ForagerState f,ForagerPolity p)=>p.EndedYear>=0?0:p.Districts.Sum(d=>Resident(f,d) is ForagerCohort c?ForagerSpeciesTechnology.Population(f,c):0);
        public static double ReachKm(ForagerState f,ForagerPolity p)
        {var c=ForagerAdoption.Project(f,Resident(f,p.CapitalDistrict));return 180+950*p.Administration+250*ForagerProduction.Use(c,ForagerDevelopment.Wheels)+300*ForagerProduction.Use(c,ForagerDevelopment.SailingNavigation);}
        public static int Capacity(ForagerPolity p)=>Math.Min(MaximumDistricts,Math.Max(2,(int)(3+45*p.Administration*p.Administration)));
        public static string Scale(ForagerState f,ForagerPolity p)=>p.Districts.Length>=4&&(p.Conquests>0||p.Districts.Select(d=>Resident(f,d)?.Culture??-1).Distinct().Count()>=2)?"Regional empire":p.Districts.Length>1?"Territorial state":"City-state";
        static double Draw(int seed,string stream,ForagerPolity p,int year,int extra=0)=>Rng.Value(seed,stream,unchecked((int)p.Serial^(int)(p.Serial>>32)^year*7919+extra*104729));
        static string RulerName(ForagerState f,ForagerPolity p,int seed)
        {
            var c=Resident(f,p.CapitalDistrict);if(c==null||c.Language<0||c.Language>=f.Languages.Length)return "Council of "+p.Name;
            return LanguageGenerator.Capitalize(LanguageGenerator.WordWithRootSeed(f.Languages[c.Language].Sounds,"person",unchecked(seed^(int)p.Serial^p.Successions*104729)).Text);
        }
        static string CountryName(ForagerState f,ForagerCohort c,long serial,int seed)
        {
            var language=c.Language>=0&&c.Language<f.Languages.Length?f.Languages[c.Language].Sounds:LanguageGenerator.Create(seed,c.Culture,c.FoundedYear);
            return LanguageGenerator.Capitalize(LanguageGenerator.Name(language,LanguageNameKind.State,unchecked((int)serial^(int)(serial>>32)*7919)).Text);
        }
        // Successions have their own sampled reign lengths. An accession is not
        // a country ending; several ordinary reigns can fall between reviews.
        public static void AdvanceRulers(ForagerState f,ForagerPolity p,int seed,int year,Action<ForagerEventKind,string> emit=null,Action<ForagerPolity,int> onAccession=null)
        {
            while(p.NextSuccessionYear<=year)
            {
                int accession=p.NextSuccessionYear;p.Successions++;f.RulerSuccessions++;p.RulerSince=accession;
                bool dynasty=p.Government!="Council"&&Draw(seed,"regional-dynasty-change",p,accession)<.08+.3*(1-p.Legitimacy);
                if(dynasty){p.Dynasty++;p.Legitimacy=D.Clamp(p.Legitimacy-.06);emit?.Invoke(ForagerEventKind.DynastyChange,p.Name+" receives a new ruling house; its state institutions continue.");}
                p.Ruler=p.Government=="Council"?"Council of "+p.Name:onAccession==null?RulerName(f,p,seed):"";
                p.NextSuccessionYear=accession+18+(int)(37*Draw(seed,"regional-reign-length",p,accession,p.Successions));
                onAccession?.Invoke(p,p.RulerSince);
                if(p.Ruler.Length==0)p.Ruler=RulerName(f,p,seed);
                if(!dynasty)emit?.Invoke(ForagerEventKind.RulerSuccession,p.Name+" appoints a new "+(p.Government=="Council"?"council":"ruler")+" while the state continues.");
            }
        }
        static int RelationIndex(ForagerState f,int a,int b)
        {
            long key=((long)Math.Min(a,b)<<32)|(uint)Math.Max(a,b);int low=0,high=f.PolityRelations.Length-1;
            while(low<=high){int mid=(low+high)/2;long found=f.PolityRelations[mid].Key;if(found==key)return mid;if(found<key)low=mid+1;else high=mid-1;}return ~low;
        }
        static ForagerPolityRelation WriteRelation(ForagerState f,int a,int b,int year)
        {
            int index=RelationIndex(f,a,b);if(index>=0){var existing=f.PolityRelations[index]=f.PolityRelations[index].Copy();existing.LastContactYear=year;return existing;}
            // Retain current frontier diplomacy, not every country pair ever
            // encountered over hundreds of thousands of simulated years.
            if(f.PolityRelations.Length>=Math.Max(32,f.Districts.Length*4))
            {var oldest=f.PolityRelations.OrderBy(r=>r.WarSince>=0?1:0).ThenBy(r=>r.LastContactYear).ThenBy(r=>r.Key).First();f.PolityRelations=f.PolityRelations.Where(r=>!ReferenceEquals(r,oldest)).ToArray();index=RelationIndex(f,a,b);}
            index=~index;var relation=new ForagerPolityRelation{A=Math.Min(a,b),B=Math.Max(a,b),LastContactYear=year};var values=new ForagerPolityRelation[f.PolityRelations.Length+1];Array.Copy(f.PolityRelations,0,values,0,index);values[index]=relation;Array.Copy(f.PolityRelations,index,values,index+1,f.PolityRelations.Length-index);f.PolityRelations=values;return relation;
        }
        public static void Review(ForagerState f,int seed,int district,int year,int elapsed,Func<int,ForagerPoliticalSite> siteAt,Func<ForagerPassage,double> travelCost,Action<int> changed,Action<int> schedule,Action<int,ForagerEventKind,string> emit,Action<int,double> conflict=null,Action<ForagerPolity,int> onAccession=null,Action<ForagerPolity,int,long> onDeposition=null)
        {
            var written=new HashSet<int>();ForagerPolity Write(int id){if(written.Add(id)){f.Polities[id]=f.Polities[id].Copy();changed?.Invoke(id);}return f.Polities[id];}
            void Event(int region,ForagerEventKind kind,string text)=>emit?.Invoke(region,kind,text);
            void Release(ForagerPolity polity,int region)
            {f.RegionPolity[region]=-1;f.RegionControl[region]=f.RegionPolityCost[region]=0;f.PoliticalDue[region]=0;polity.Districts=polity.Districts.Where(d=>d!=region).ToArray();schedule?.Invoke(region);}
            void End(ForagerPolity polity,string why)
            {
                if(polity.EndedYear>=0)return;Event(polity.CapitalDistrict,ForagerEventKind.StateCollapse,polity.Name+" loses its state administration. "+why);polity.EndedYear=year;f.StatesEnded++;
                foreach(int region in polity.Districts){f.RegionPolity[region]=-1;f.RegionControl[region]=f.RegionPolityCost[region]=0;f.PoliticalDue[region]=0;schedule?.Invoke(region);}
                f.PolityRelations=f.PolityRelations.Where(r=>r.A!=polity.Id&&r.B!=polity.Id).ToArray();
            }
            ForagerPolity Create(int region,ForagerPoliticalSite site,long predecessor=0)
            {
                int limit=Math.Max(8,f.Districts.Length*2),id=f.Polities.Length;
                if(id>=limit)id=f.Polities.Where(p=>p.EndedYear>=0).OrderBy(p=>p.EndedYear).ThenBy(p=>p.Serial).Select(p=>p.Id).DefaultIfEmpty(-1).First();
                if(id<0)return null;var c=ForagerAdoption.Project(f,Resident(f,region));long serial=f.NextPolitySerial++;
                var p=new ForagerPolity{Id=id,Serial=serial,PredecessorSerial=predecessor,Culture=c.Culture,CapitalDistrict=region,CapitalCohort=site.Cohort,CapitalBand=site.Band,CapitalName=site.Name,FoundedYear=year,LastReviewYear=year,RulerSince=year,NextSuccessionYear=year+18+(int)(37*Rng.Value(seed,"regional-first-reign",unchecked((int)serial))),Administration=Administration(c),Cohesion=.68,Legitimacy=.6,Treasury=ForagerSpeciesTechnology.Population(f,c)*.015,Districts=new[]{region},Name=CountryName(f,c,serial,seed)};
                p.Government=Rng.Value(seed,"regional-government",unchecked((int)serial^region))<f.Cultures[c.Culture].FoodSharing*.55?"Council":"Ruling house";p.Ruler=p.Government=="Council"?"Council of "+p.Name:onAccession==null?RulerName(f,p,seed):"";
                if(id==f.Polities.Length)f.Polities=f.Polities.Concat(new[]{p}).ToArray();else f.Polities[id]=p;written.Add(id);changed?.Invoke(id);
                onAccession?.Invoke(p,year);
                if(p.Ruler.Length==0)p.Ruler=RulerName(f,p,seed);
                f.RegionPolity[region]=id;f.RegionControl[region]=.8;f.RegionPolityCost[region]=0;f.PoliticalDue[region]=0;
                Event(region,predecessor>0?ForagerEventKind.StateSecession:ForagerEventKind.StateFounded,p.Name+" establishes sustained government at "+site.Name+". Surrounding rural households remain part of the same regional population.");schedule?.Invoke(region);return p;
            }
            void Reconnect(ForagerPolity p)
            {
                var distances=p.Districts.ToDictionary(d=>d,d=>double.PositiveInfinity);if(!distances.ContainsKey(p.CapitalDistrict))return;distances[p.CapitalDistrict]=0;var done=new HashSet<int>();
                for(int step=0;step<p.Districts.Length;step++)
                {
                    int at=distances.Where(x=>!done.Contains(x.Key)&&double.IsFinite(x.Value)).OrderBy(x=>x.Value).ThenBy(x=>x.Key).Select(x=>x.Key).DefaultIfEmpty(-1).First();if(at<0)break;done.Add(at);
                    foreach(var pass in f.Districts[at].Passages)if(distances.ContainsKey(pass.To)){double value=distances[at]+travelCost(pass);if(value<distances[pass.To])distances[pass.To]=value;}
                }
                foreach(int region in p.Districts.ToArray())if(!double.IsFinite(distances[region])){Release(p,region);Event(region,ForagerEventKind.StateSecession,"Administration from "+p.Name+" can no longer reach this district; local communities resume independent government.");}else f.RegionPolityCost[region]=distances[region];
            }
            bool Relocate(ForagerPolity p,bool supported=false)
            {
                var candidates=p.Districts.Select(d=>(district:d,site:siteAt(d))).Where(x=>x.site.Population>=(supported?150:400)&&(!supported||f.RegionControl[x.district]>=.4)).OrderByDescending(x=>x.site.Population).ThenBy(x=>x.district).ToArray();
                if(candidates.Length==0){End(p,"No occupied administrative centre can sustain its government.");return false;}
                p.CapitalDistrict=candidates[0].district;p.CapitalBand=candidates[0].site.Band;p.CapitalCohort=candidates[0].site.Cohort;p.CapitalName=candidates[0].site.Name;f.PoliticalDue[p.CapitalDistrict]=0;Reconnect(p);schedule?.Invoke(p.CapitalDistrict);Event(p.CapitalDistrict,ForagerEventKind.CapitalMoved,p.Name+" moves its government to "+candidates[0].site.Name+".");return true;
            }
            int owner=Owner(f,district);
            if(owner<0)
            {
                var site=siteAt(district);if(!CanFound(f,district,site))return;var c=ForagerAdoption.Project(f,Resident(f,district));
                double chance=(1-Math.Exp(-elapsed/250d))*Administration(c)*D.Clamp(c.FoodSecurity)*(.4+.6*c.Connectivity);
                if(Rng.Value(seed,"regional-state-formation",unchecked(district*104729+year))<chance)Create(district,site);return;
            }
            var polity=Write(owner);if(polity.CapitalDistrict!=district)return;
            int priorSuccessions=polity.Successions;
            AdvanceRulers(f,polity,seed,year,(kind,text)=>Event(district,kind,text),onAccession);polity.LastReviewYear=year;
            var capital=siteAt(district);if(capital.Band!=polity.CapitalBand&&capital.Population>=400){polity.CapitalBand=capital.Band;polity.CapitalCohort=capital.Cohort;polity.CapitalName=capital.Name;}
            if(capital.Population<150){if(!Relocate(polity))return;}
            Reconnect(polity);if(polity.Districts.Length==0){End(polity,"Its last administered district has been lost.");return;}
            var capitalPeople=ForagerAdoption.Project(f,Resident(f,polity.CapitalDistrict));double population=Population(f,polity),reach=ReachKm(f,polity);
            double food=polity.Districts.Select(d=>Resident(f,d)?.FoodSecurity??0).DefaultIfEmpty(0).Average();double meanCost=polity.Districts.Select(d=>f.RegionPolityCost[d]).DefaultIfEmpty(0).Average();
            polity.Administration=PaleolithicRules.Approach(polity.Administration,Administration(capitalPeople),1/220d,elapsed);
            double overload=Math.Max(0,polity.Districts.Length/(double)Capacity(polity)-.75)+meanCost/Math.Max(1,reach);
            polity.Exhaustion*=Math.Exp(-elapsed/120d);double production=Math.Max(ForagerProduction.Use(capitalPeople,ForagerDevelopment.Cultivation),ForagerProduction.Use(capitalPeople,ForagerDevelopment.HerdManagement));
            double collection=population>0?polity.Districts.Sum(d=>Resident(f,d) is ForagerCohort c?ForagerSpeciesTechnology.Population(f,c)*D.Clamp(f.RegionControl[d]):0)/population:0;
            double income=population*.006*D.Clamp(food-.45)*production*collection,expense=population*.001*(.6+overload+polity.Exhaustion);
            polity.Treasury=Math.Max(-population*.2,polity.Treasury+(income-expense)*elapsed);
            double debt=polity.Treasury<0?D.Clamp(-polity.Treasury/Math.Max(1,population*.08)):0;
            polity.Legitimacy=D.Clamp(PaleolithicRules.Approach(polity.Legitimacy,.35+.45*D.Clamp(food)-.2*debt-.15*polity.Exhaustion,1/180d,elapsed));
            double cohesion=.35+.35*polity.Legitimacy+.2*D.Clamp(food)-.25*overload-.25*debt-.2*polity.Exhaustion;
            polity.Cohesion=D.Clamp(PaleolithicRules.Approach(polity.Cohesion,D.Clamp(cohesion),1/180d,elapsed));
            foreach(int region in polity.Districts)f.RegionControl[region]=D.Clamp(PaleolithicRules.Approach(f.RegionControl[region],polity.Cohesion*(.6+.4*polity.Administration)/(1+f.RegionPolityCost[region]/Math.Max(1,reach)),1/160d,elapsed));
            double stress=D.Clamp((.5-food)*2)+debt*.6+Math.Max(0,overload-.6);
            // Succession is normally institutional continuity, but not every
            // governing coalition can survive every contested transfer forever.
            // The previous model had no internal challenge in prosperous states,
            // leaving many governments unchanged for 20,000-80,000 years.
            // These are conditional political conflicts, not country expiry
            // dates; even a successful regime change leaves existing people,
            // settlements and regional technologies in place.
            int accessions=polity.Successions-priorSuccessions;
            double competition=f.Cultures[capitalPeople.Culture].PrestigeCompetition;
            double dispute=1-Math.Exp(-accessions*(.06+.18*competition+.16*(1-polity.Legitimacy)+.15*polity.Exhaustion)*(polity.Government=="Council"?.65:1));
            if(accessions>0&&Draw(seed,"regional-contested-succession",polity,year)<dispute)
            {
                double opposition=.2+.5*competition+.45*Draw(seed,"regional-rival-coalition",polity,year)+.2*debt+.12*overload;
                double institutions=.35+.25*polity.Administration+.3*polity.Cohesion;
                polity.Treasury-=population*.02;polity.Legitimacy=D.Clamp(polity.Legitimacy-.2);polity.Cohesion=D.Clamp(polity.Cohesion-.18);polity.Exhaustion=D.Clamp(polity.Exhaustion+.15);
                if(opposition>institutions)
                {
                    // Losing a governing coalition is not the disappearance of
                    // every district's administration. Keep its actual support
                    // and control; the ordinary collapse/secession checks below
                    // decide whether the weakened institutions fragment.
                    long deposed=polity.Officeholder?.LocalPersonId??-1;
                    polity.Successions++;f.RulerSuccessions++;polity.RulerSince=year;
                    if(polity.Government!="Council")polity.Dynasty++;
                    polity.Ruler=polity.Government=="Council"?"Council of "+polity.Name:"";
                    polity.NextSuccessionYear=year+18+(int)(37*Draw(seed,"regional-reign-length",polity,year,polity.Successions));
                    if(onDeposition!=null)onDeposition(polity,year,deposed);else onAccession?.Invoke(polity,year);
                    if(polity.Ruler.Length==0)polity.Ruler=onDeposition!=null&&polity.Officeholder==null?"Vacant":RulerName(f,polity,seed);
                    Event(district,polity.Government=="Council"?ForagerEventKind.RulerSuccession:ForagerEventKind.DynastyChange,
                        "An opposition coalition replaces the officeholders of "+polity.Name+" while its district administration continues.");
                }
                else Event(district,ForagerEventKind.Conflict,polity.Name+" survives a contested transfer of office; rival households and officeholders have weakened its treasury and governing coalition.");
                conflict?.Invoke(district,.0015);
            }
            if(polity.Cohesion<.25&&stress>.25&&Draw(seed,"regional-state-collapse",polity,year)<(1-Math.Exp(-elapsed/180d))*D.Clamp(stress))
            {End(polity,"Food, fiscal and administrative support have failed together.");return;}
            int remote=polity.Districts.OrderBy(d=>f.RegionControl[d]).ThenByDescending(d=>f.RegionPolityCost[d]).DefaultIfEmpty(-1).First();
            if(remote>=0&&f.RegionControl[remote]<.4&&Draw(seed,"regional-secession",polity,year)<(1-Math.Exp(-elapsed/240d))*D.Clamp(.15+stress+(1-polity.Cohesion)*.4))
            {
                bool capitalWithdraws=remote==polity.CapitalDistrict;
                Release(polity,remote);var site=siteAt(remote);Event(remote,ForagerEventKind.StateSecession,"The local government withdraws from "+polity.Name+" as regional control weakens.");
                if(capitalWithdraws)
                {
                    // A prosperous town can cease supporting this government.
                    // Retain strongly administered remote communities through a
                    // supported replacement centre instead of erasing them all.
                    if(polity.Districts.Length==0){End(polity,"Its last community no longer sustains centralized administration; the town and its people continue.");return;}
                    if(!Relocate(polity,true))return;
                }
                if(CanFound(f,remote,site)&&Draw(seed,"regional-secession-state",polity,year,remote)<.65)Create(remote,site,polity.Serial);Reconnect(polity);
                return; // Membership changed; do not campaign with the old population/capital totals.
            }
            if(polity.Cohesion<.4||food<.72||polity.Exhaustion>.7||polity.Districts.Length>=Capacity(polity))return;
            var frontier=polity.Districts.SelectMany(from=>f.Districts[from].Passages.Select(pass=>(from,pass))).Where(x=>Owner(f,x.pass.To)!=owner)
                .Select(x=>(x.from,x.pass,cost:f.RegionPolityCost[x.from]+travelCost(x.pass))).Where(x=>double.IsFinite(x.cost)&&x.cost<=reach)
                .GroupBy(x=>x.pass.To).Select(g=>g.OrderBy(x=>x.cost).First()).OrderBy(x=>Rng.Value(seed,"regional-political-frontier",unchecked((int)polity.Serial^year*7919^x.pass.To))).Take(12).ToArray();
            foreach(var frontierRegion in frontier)
            {
                int target=frontierRegion.pass.To;var receiver=Resident(f,target);if(receiver==null||ForagerSpeciesTechnology.Population(f,receiver)<200||receiver.FoodSecurity<.55)continue;int other=Owner(f,target);
                double chance=(1-Math.Exp(-elapsed/180d))*polity.Cohesion*D.Clamp(1-frontierRegion.cost/reach*.7);
                if(other<0)
                {
                    if(Draw(seed,"regional-peaceful-incorporation",polity,year,target)>=chance*(.25+.5*f.Cultures[receiver.Culture].GuestAccess))continue;
                    polity.Districts=polity.Districts.Concat(new[]{target}).OrderBy(d=>d).ToArray();f.RegionPolity[target]=owner;f.RegionControl[target]=.45;f.RegionPolityCost[target]=frontierRegion.cost;f.PoliticalDue[target]=0;
                    Event(target,ForagerEventKind.StateExpansion,"Local communities accept the regional administration of "+polity.Name+" through a negotiated compact.");break;
                }
                var relation=WriteRelation(f,owner,other,year);if(relation.TruceUntil>year)continue;
                double ambition=f.Cultures[capitalPeople.Culture].PrestigeCompetition;
                if(relation.WarSince<0)
                {
                    relation.Trust=D.Clamp((relation.Trust+1)*.5+.1*(f.Cultures[receiver.Culture].ExchangeOpenness-.5))*2-1;relation.Trade=relation.Trust>.1;
                    if(Draw(seed,"regional-state-war",polity,year,target)>=chance*(.2+.6*ambition)*(1-relation.Trust)*.5)continue;
                    relation.WarSince=year;relation.Trade=false;Event(target,ForagerEventKind.Conflict,polity.Name+" and "+f.Polities[other].Name+" contest control of a connected frontier district.");
                }
                var defender=Write(other);double attack=population*polity.Cohesion*(.5+.5*polity.Administration)/(1+frontierRegion.cost/400);
                double defense=Population(f,defender)*defender.Cohesion*(.5+.5*defender.Administration);
                bool won=Draw(seed,"regional-state-campaign",polity,year,target)<attack/Math.Max(1,attack+defense*1.2);relation.LastConflictYear=year;polity.Exhaustion=D.Clamp(polity.Exhaustion+.18);defender.Exhaustion=D.Clamp(defender.Exhaustion+.16);conflict?.Invoke(target,.008);
                if(won)
                {
                    defender.Districts=defender.Districts.Where(d=>d!=target).ToArray();polity.Districts=polity.Districts.Concat(new[]{target}).OrderBy(d=>d).ToArray();polity.Conquests++;
                    f.RegionPolity[target]=owner;f.RegionControl[target]=.3;f.RegionPolityCost[target]=frontierRegion.cost;f.PoliticalDue[target]=0;
                    Event(target,ForagerEventKind.StateExpansion,polity.Name+" takes over the district's administration after a regional campaign; its existing people and towns are not recreated.");
                    if(defender.Districts.Length==0)End(defender,"Its remaining district was conquered.");else if(defender.CapitalDistrict==target)Relocate(defender);else Reconnect(defender);
                }
                if(defender.EndedYear<0&&(relation.WarSince+80<=year||polity.Exhaustion>.4||defender.Exhaustion>.4))
                {relation.WarSince=-1;relation.TruceUntil=year+30+(int)(90*Draw(seed,"regional-state-truce",polity,year,target));relation.Trust=-.1;}
                break;
            }
        }
    }
    public sealed partial class Prehistory
    {
        internal ForagerPoliticalSite ForagerPoliticalSiteAt(PrehistoryState state,int district)
        {
            var f=state.Foragers;var raw=ForagerPolities.Resident(f,district);if(raw==null||f.Cultures[raw.Culture].Residence!=ForagerResidence.SettledVillage)return default;
            var c=ForagerAdoption.Project(f,raw);if(ForagerDevelopment.Classify(c)<ForagerDevelopmentStage.Neolithic)return default;int count=ForagerSapiensBandCount(state,c);if(count<=0)return default;
            double target=SettledCommunityTarget(World.Recipe.Seed,f.Districts[district],c,f.Cultures[c.Culture]);
            int population=SettledCommunityPeople(World.Recipe.Seed,c.Id,ForagerSpeciesTechnology.Population(f,raw),count,0,target);
            return new ForagerPoliticalSite(ForagerBandId(c.Id,0),c.Id,population,ForagerHomeName(f,c,0));
        }
    }
}
