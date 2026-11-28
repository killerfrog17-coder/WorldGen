using System;
using System.Collections.Generic;
using System.Linq;

namespace WorldGen.Core
{
    public enum LivestockSex { Female,Male }
    [Serializable] public sealed class ManagedLivestockLot
    {
        // Counted ranges are saved stock, not proposed wild animals. A visible
        // animal occupies exactly one range element, never a second stock copy.
        public ulong FirstId,SireId;public int Count=1,IdStep=1;public LivestockSex Sex;
        public double BornCalendarDay,BodyMassKg,MatureMassKg,PregnancyDays;
        public bool Pregnant,Materialized;public WildlifeIndividual Snapshot;
        public ManagedLivestockLot Copy(){var c=(ManagedLivestockLot)MemberwiseClone();c.Snapshot=Snapshot?.Copy();return c;}
        public bool Contains(ulong id)=>id>=FirstId&&(id-FirstId)%(ulong)IdStep==0&&(id-FirstId)/(ulong)IdStep<(ulong)Count;
    }
    [Serializable] public sealed class ManagedHerd
    {
        public ulong Id;public long OwnerPerson,Settlement;public string Species="",PenId="";public V Home;
        public double LastCalendarDay,FeedDryKg,WaterLitres,FeedDeficitDays,WaterDeficitDays;
        // Surveyed local pasture/labour/water budget for unobserved NPC care.
        // Nearby care still transfers actual possessions and vessel contents.
        public bool NpcCareBudgetValid;public V NpcWaterSource;public int NpcCareAdults;
        public double NpcPastureAreaM2,NpcPastureDryKgPerYear,NpcCareWaterLitresPerYear,
            NpcWinterSupportFraction,NpcCareFeedKgTotal,NpcCareWaterLitresTotal;
        // The runtime must verify a real enclosure/restraint before setting this.
        // Feeding or ownership alone never supplies containment or domestication.
        public bool Contained;public List<ManagedLivestockLot> Stock=new List<ManagedLivestockLot>();
        public int Head=>Stock.Sum(s=>s.Count);
        public ManagedHerd Copy(){var h=(ManagedHerd)MemberwiseClone();h.Stock=Stock.Select(s=>s.Copy()).ToList();return h;}
        public void Validate()=>ManagedLivestock.ValidateHerd(this);
    }
    [Serializable] public sealed class ManagedLivestockState
    {
        public ulong BirthSequence;public List<ManagedHerd> Herds=new List<ManagedHerd>();
        // Acquired wild founders are local saved deviations. Retaining their IDs
        // prevents a stale wild record from reintroducing slaughtered stock.
        public List<ulong> AcquiredFounders=new List<ulong>();
        public ManagedLivestockState Copy()=>new ManagedLivestockState{BirthSequence=BirthSequence,Herds=Herds.Select(h=>h.Copy()).ToList(),AcquiredFounders=new List<ulong>(AcquiredFounders)};
        public void Validate()
        {
            if(BirthSequence>ManagedLivestock.SequenceMask||Herds==null||Herds.Count>ManagedLivestock.MaximumHerds||AcquiredFounders==null||AcquiredFounders.Any(i=>i==0)||AcquiredFounders.Distinct().Count()!=AcquiredFounders.Count)throw new ArgumentException("Invalid managed livestock state.");
            var herds=new HashSet<ulong>();var animals=new HashSet<ulong>();
            foreach(var h in Herds)
            {
                if(h==null||!herds.Add(h.Id))throw new ArgumentException("Duplicate managed herd.");h.Validate();
                foreach(var lot in h.Stock)for(int n=0;n<lot.Count;n++)
                {
                    ulong id=lot.FirstId+(ulong)n*(ulong)lot.IdStep;
                    if(!animals.Add(id)||ManagedLivestock.BornIdentity(id)&&(id&ManagedLivestock.SequenceMask)>BirthSequence||!ManagedLivestock.BornIdentity(id)&&!AcquiredFounders.Contains(id))throw new ArgumentException("Invalid managed stock identity.");
                }
            }
        }
    }
    public sealed class ManagedLivestockProfile
    {
        public readonly string Species;public readonly double AdultMassKg,BirthMassKg,MaturityDays,GestationDays,GrowthKgPerDay,FeedPerKg,WaterPerKg,GrowthFeedKg,MaximumAgeDays;
        public readonly int Litter;
        internal ManagedLivestockProfile(string species,double adult,double birth,double maturity,double gestation,int litter,double growth,double feed,double water,double conversion,double maximumYears)
        {Species=species;AdultMassKg=adult;BirthMassKg=birth;MaturityDays=maturity;GestationDays=gestation;Litter=litter;GrowthKgPerDay=growth;FeedPerKg=feed;WaterPerKg=water;GrowthFeedKg=conversion;MaximumAgeDays=maximumYears*365;}
    }
    public sealed class ManagedLivestockLoss
    {public WildlifeIndividual Animal;public double CarcassMassKg;}
    public sealed class ManagedLivestockAdvance
    {
        public int Born,Lost;public double FeedDryKg,WaterLitres;
        public readonly List<ManagedLivestockLoss> MaterializedDeaths=new List<ManagedLivestockLoss>();
    }
    /// <summary>Local managed stock only. Broad history owns no herd members.
    /// Maintenance/growth/gestation numbers are coarse gameplay priors, not a
    /// veterinary model. No selection genetics, milk/wool or automatic mating.
    /// Calendar days here are separate from WildlifeIndividual's solar clocks.</summary>
    public static class ManagedLivestock
    {
        public const int MaximumHerds=64,MaximumHead=64,MaximumMaterialized=24;
        public const ulong IdentityPrefix=0xc100000000000000UL,SequenceMask=0x00ffffffffffffffUL;
        const double Epsilon=1e-8,FeedDeathDays=14,WaterDeathDays=3;
        static readonly ManagedLivestockProfile Goat=new ManagedLivestockProfile("wild-goat",45,2.5,365,150,1,.14,.025,.08,6,15);
        static readonly ManagedLivestockProfile Cattle=new ManagedLivestockProfile("wild-cattle",400,25,730,280,1,.6,.025,.075,8,20);
        static readonly ManagedLivestockProfile Boar=new ManagedLivestockProfile("wild-boar",80,1.2,300,115,4,.25,.03,.08,5,12);
        public static ManagedLivestockProfile Profile(string species)=>species==Goat.Species?Goat:species==Cattle.Species?Cattle:species==Boar.Species?Boar:null;
        public static bool BornIdentity(ulong id)=>(id&~SequenceMask)==IdentityPrefix;
        static bool Range(double n,double lo,double hi)=>double.IsFinite(n)&&n>=lo&&n<=hi;
        static double PregnancyMass(ManagedLivestockLot lot,ManagedLivestockProfile p)=>lot.Pregnant?p.BirthMassKg*p.Litter*lot.PregnancyDays/p.GestationDays:0;
        static int ExpectedBirths(ManagedHerd h)=>h.Stock.Where(s=>s.Pregnant).Sum(s=>s.Count)*Profile(h.Species).Litter;
        public static void ValidateHerd(ManagedHerd h)
        {
            var p=h==null?null:Profile(h.Species);
            if(h==null||h.PenId==null||h.PenId.Length>200||h.Id==0||h.OwnerPerson<0||h.Settlement<0||p==null||!HuntingEvidence.Unit(h.Home)||!Range(h.LastCalendarDay,0,1e12)||!Range(h.FeedDryKg,0,1e9)||!Range(h.WaterLitres,0,1e9)||!Range(h.FeedDeficitDays,0,FeedDeathDays)||!Range(h.WaterDeficitDays,0,WaterDeathDays)||h.Stock==null||h.Stock.Count>MaximumHead)throw new ArgumentException("Invalid managed herd.");
            if(h.NpcCareAdults<0||h.NpcCareAdults>10000||new[]{h.NpcPastureAreaM2,h.NpcPastureDryKgPerYear,h.NpcCareWaterLitresPerYear,h.NpcCareFeedKgTotal,h.NpcCareWaterLitresTotal}.Any(n=>!Range(n,0,1e15))||!Range(h.NpcWinterSupportFraction,0,1)||h.NpcCareBudgetValid&&!HuntingEvidence.Unit(h.NpcWaterSource))throw new ArgumentException("Invalid surveyed NPC livestock care budget.");
            var ids=new HashSet<ulong>();int head=0,visible=0;
            foreach(var s in h.Stock)
            {
                if(s==null||s.FirstId==0||s.Count<1||s.Count>MaximumHead||s.IdStep<1||s.IdStep>2||s.FirstId>ulong.MaxValue-(ulong)(s.Count-1)*(ulong)s.IdStep||!Enum.IsDefined(typeof(LivestockSex),s.Sex)||!Range(s.BornCalendarDay,-1e12,h.LastCalendarDay)||!Range(s.MatureMassKg,.1,10000)||!Range(s.BodyMassKg,.001,s.MatureMassKg+Epsilon)||!Range(s.PregnancyDays,0,p.GestationDays)||s.Pregnant&&(s.Sex!=LivestockSex.Female||s.SireId==0)||!s.Pregnant&&(s.PregnancyDays!=0||s.SireId!=0)||s.Materialized&&(s.Count!=1||s.Snapshot==null)||s.Snapshot!=null&&(s.Count!=1||s.Snapshot.Id!=s.FirstId||s.Snapshot.Species!=h.Species||s.Snapshot.Dead))throw new ArgumentException("Invalid managed livestock lot.");
                s.Snapshot?.Validate();head+=s.Count;if(s.Materialized)visible++;
                for(int i=0;i<s.Count;i++)if(!ids.Add(s.FirstId+(ulong)i*(ulong)s.IdStep))throw new ArgumentException("Duplicate managed animal identity.");
            }
            if(head+ExpectedBirths(h)>MaximumHead||visible>MaximumMaterialized)throw new ArgumentException("Managed herd exceeds its finite stock capacity.");
        }
        public static ManagedHerd CreateHerd(ManagedLivestockState state,ulong id,string species,V home,double calendarDay,long ownerPerson=0,long settlement=0)
        {
            if(state==null||state.Herds.Count>=MaximumHerds||state.Herds.Any(h=>h.Id==id))throw new ArgumentException("Managed herd identity/capacity unavailable.");
            var herd=new ManagedHerd{Id=id,Species=species,Home=home,LastCalendarDay=calendarDay,OwnerPerson=ownerPerson,Settlement=settlement};herd.Validate();state.Herds.Add(herd);return herd;
        }
        public static bool CaptureFounder(ManagedLivestockState state,ManagedHerd herd,WildlifeIndividual source,LivestockSex sex,double ageDays,double liveMassKg,bool physicallyContained,out string reason)
        {
            reason="";var p=herd==null?null:Profile(herd.Species);
            if(state==null||p==null||!state.Herds.Contains(herd)||source==null||source.Dead||source.Species!=herd.Species||BornIdentity(source.Id)||!Enum.IsDefined(typeof(LivestockSex),sex)||!Range(ageDays,0,1e6)||!Range(liveMassKg,.1,10000)){reason="A living suitable founder with known age, sex and mass is required.";return false;}
            if(!physicallyContained||!herd.Contained){reason="Secure the actual animal inside a suitable enclosure or restraint first.";return false;}
            if(state.AcquiredFounders.Contains(source.Id)){reason="This founder has already entered managed stock.";return false;}
            if(herd.Head+ExpectedBirths(herd)>=MaximumHead||herd.Stock.Count(s=>s.Materialized)>=MaximumMaterialized){reason="There is no room for another managed animal.";return false;}
            source.Validate();var snapshot=source.Copy();snapshot.GroupId=0;
            herd.Stock.Add(new ManagedLivestockLot{FirstId=source.Id,Sex=sex,BornCalendarDay=herd.LastCalendarDay-ageDays,BodyMassKg=liveMassKg,MatureMassKg=Math.Max(liveMassKg,p.AdultMassKg),Materialized=true,Snapshot=snapshot});state.AcquiredFounders.Add(source.Id);return true;
        }
        static double FeedFraction(string species,Possession food)
        {
            if(food==null||food.MassKg<=0||food.Burnt||food.FoodToxicity>.05)return 0;
            if(species!="wild-boar")
            {if(food.Kind==PossessionKind.DryGrass)return .85;if(food.Kind==PossessionKind.Straw)return .7;if(food.Kind==PossessionKind.ReedBundle)return .55;}
            if(food.Kind==PossessionKind.CleanGrain)return .88;if(food.Kind==PossessionKind.GrainHeads)return .52;
            if(food.Kind==PossessionKind.EdibleRoot)return .2;if(food.Kind==PossessionKind.Fruit||food.Kind==PossessionKind.Berries)return .18;
            if(food.Kind==PossessionKind.Nuts)return .85;if(food.Kind==PossessionKind.PlantMeal)return .9;return 0;
        }
        public static bool SupplyFeed(ManagedHerd herd,Possession food,double requestedKg,out double consumedKg,out string reason)
        {
            consumedKg=0;reason="";double fraction=herd==null?0:FeedFraction(herd.Species,food);
            if(fraction<=0||!Range(requestedKg,Epsilon,1e9)){reason="Offer suitable unspoiled plant fodder; boar need roots, fruit, nuts or meal.";return false;}
            consumedKg=Math.Min(Math.Min(requestedKg,food.MassKg),(1e9-herd.FeedDryKg)/fraction);
            if(consumedKg<=0){reason="The fodder store is full.";return false;}
            food.MassKg-=consumedKg;herd.FeedDryKg+=consumedKg*fraction;return true;
        }
        public static bool SupplyWater(ManagedHerd herd,Possession vessel,double requestedLitres,out double consumedLitres,out string reason)
        {
            consumedLitres=0;reason="";
            if(herd==null||vessel==null||!PaleolithicWater.Vessel(vessel)||vessel.WaterLitres<=0||vessel.WaterSalinityPpt>1||vessel.WaterContamination>.2||!Range(requestedLitres,Epsilon,1e9)){reason="Bring fresh usable water in a real vessel.";return false;}
            consumedLitres=PaleolithicWater.Drain(vessel,Math.Min(requestedLitres,1e9-herd.WaterLitres));herd.WaterLitres+=consumedLitres;if(consumedLitres<=0)reason="The water store is full.";return consumedLitres>0;
        }
        static bool Mature(ManagedLivestockLot lot,ManagedHerd herd,ManagedLivestockProfile p)=>herd.LastCalendarDay-lot.BornCalendarDay<p.MaximumAgeDays&&herd.LastCalendarDay-lot.BornCalendarDay>=p.MaturityDays&&lot.BodyMassKg>=lot.MatureMassKg*.75&&(lot.Snapshot==null||lot.Snapshot.Health>=lot.Snapshot.MaximumHealth*.75);
        public static bool BeginBreeding(ManagedHerd herd,out int females,out string reason)
        {
            females=0;reason="";var p=herd==null?null:Profile(herd.Species);
            if(p==null||!herd.Contained||herd.FeedDryKg<=Epsilon||herd.WaterLitres<=Epsilon||herd.FeedDeficitDays>Epsilon||herd.WaterDeficitDays>Epsilon){reason="Breeding needs a contained, fed and watered herd without outstanding care deficits.";return false;}
            var male=herd.Stock.FirstOrDefault(s=>s.Sex==LivestockSex.Male&&Mature(s,herd,p));
            if(male==null){reason="An eligible mature male of the same species is required.";return false;}
            int room=(MaximumHead-herd.Head-ExpectedBirths(herd))/p.Litter;
            foreach(var female in herd.Stock.ToArray())
            {
                if(room<=0)break;if(female.Sex!=LivestockSex.Female||female.Pregnant||!Mature(female,herd,p))continue;
                int count=Math.Min(room,female.Count);var pregnant=female;
                if(count<female.Count){pregnant=female.Copy();pregnant.Count=count;female.Count-=count;female.FirstId+=(ulong)count*(ulong)female.IdStep;herd.Stock.Add(pregnant);}
                pregnant.Pregnant=true;pregnant.SireId=male.FirstId;pregnant.PregnancyDays=0;females+=count;room-=count;
            }
            if(females==0){reason="No eligible nonpregnant mature female or birth space is available.";return false;}return true;
        }
        static ManagedLivestockLot SplitOne(ManagedHerd herd,ManagedLivestockLot lot,ulong id)
        {
            if(lot.Count==1)return lot;
            int ordinal=(int)((id-lot.FirstId)/(ulong)lot.IdStep),after=lot.Count-ordinal-1;var single=lot.Copy();single.FirstId=id;single.Count=1;single.Snapshot=null;
            if(after>0){var tail=lot.Copy();tail.FirstId=id+(ulong)lot.IdStep;tail.Count=after;herd.Stock.Add(tail);}
            if(ordinal==0)herd.Stock.Remove(lot);else lot.Count=ordinal;herd.Stock.Add(single);return single;
        }
        static WildlifeIndividual Snapshot(ManagedHerd herd,ManagedLivestockLot lot)
        {
            if(lot.Snapshot!=null)return lot.Snapshot.Copy();double health=ItemUseRules.HealthForMass(lot.BodyMassKg);
            return new WildlifeIndividual{Id=lot.FirstId,Species=herd.Species,Position=herd.Home,Health=health,MaximumHealth=health,Manual=true};
        }
        public static bool Materialize(ManagedHerd herd,ulong id,out WildlifeIndividual animal,out string reason)
        {
            animal=null;reason="";var lot=herd?.Stock.FirstOrDefault(s=>s.Contains(id));
            if(lot==null||lot.Materialized){reason="That identity is not available in offscreen stock.";return false;}
            if(herd.Stock.Count(s=>s.Materialized)>=MaximumMaterialized){reason="There are enough animals in the nearby scene.";return false;}
            lot=SplitOne(herd,lot,id);lot.Snapshot=Snapshot(herd,lot);lot.Materialized=true;animal=lot.Snapshot.Copy();return true;
        }
        // Capture the live runtime pose/wound record before time catch-up,
        // slaughter or unloading. This does not add another stock animal.
        public static bool UpdateMaterialized(ManagedHerd herd,WildlifeIndividual animal,out string reason)
        {
            reason="";var lot=herd?.Stock.FirstOrDefault(s=>s.Materialized&&s.FirstId==animal?.Id);
            if(lot==null||animal.Dead||animal.Species!=herd.Species){reason="Only this herd's living materialized animal can update its saved record.";return false;}
            animal.Validate();lot.Snapshot=animal.Copy();lot.Snapshot.GroupId=0;return true;
        }
        public static bool ReturnToStock(ManagedHerd herd,WildlifeIndividual animal,out string reason)
        {
            if(!UpdateMaterialized(herd,animal,out reason))return false;
            herd.Stock.First(s=>s.FirstId==animal.Id).Materialized=false;return true;
        }
        static void EmptyCare(ManagedHerd herd){if(herd.Stock.Count==0)herd.FeedDeficitDays=herd.WaterDeficitDays=0;}
        public static bool Slaughter(ManagedHerd herd,ulong id,out WildlifeIndividual corpse,out double carcassMassKg,out string reason)
        {
            corpse=null;carcassMassKg=0;reason="";var lot=herd?.Stock.FirstOrDefault(s=>s.FirstId==id&&s.Materialized);
            if(lot==null){reason="Bring the actual selected animal into the nearby scene first.";return false;}
            corpse=Snapshot(herd,lot);corpse.Health=0;carcassMassKg=lot.BodyMassKg+PregnancyMass(lot,Profile(herd.Species));herd.Stock.Remove(lot);EmptyCare(herd);return true;
        }
        public static bool RecordLoss(ManagedHerd herd,WildlifeIndividual dead,out double carcassMassKg)
        {
            carcassMassKg=0;var lot=herd?.Stock.FirstOrDefault(s=>s.FirstId==dead?.Id&&s.Materialized);
            if(lot==null||!dead.Dead||dead.Species!=herd.Species)return false;
            dead.Validate();carcassMassKg=lot.BodyMassKg+PregnancyMass(lot,Profile(herd.Species));herd.Stock.Remove(lot);EmptyCare(herd);return true;
        }
        static double Exhaustion(double stock,double a,double b)=>b>1e-15?2*stock/(a+Math.Sqrt(a*a+4*b*stock)):a>0?stock/a:double.PositiveInfinity;
        static void Births(ManagedLivestockState state,ManagedHerd herd,ManagedLivestockProfile p,double day,ManagedLivestockAdvance result)
        {
            foreach(var mother in herd.Stock.Where(s=>s.Pregnant&&s.PregnancyDays>=p.GestationDays-Epsilon).ToArray())
            {
                int count=mother.Count*p.Litter;if(state.BirthSequence>SequenceMask-(ulong)count)throw new InvalidOperationException("Managed livestock identities exhausted.");
                ulong first=state.BirthSequence+1;state.BirthSequence+=(ulong)count;
                for(int sex=0;sex<2;sex++)
                {
                    ulong at=first;if((at&1)!=(ulong)sex)at++;if(at>=first+(ulong)count)continue;
                    int n=1+(int)((first+(ulong)count-1-at)/2);
                    herd.Stock.Add(new ManagedLivestockLot{FirstId=IdentityPrefix|at,Count=n,IdStep=2,Sex=(LivestockSex)sex,BornCalendarDay=day,BodyMassKg=p.BirthMassKg,MatureMassKg=p.AdultMassKg});
                }
                mother.Pregnant=false;mother.PregnancyDays=0;mother.SireId=0;result.Born+=count;
            }
        }
        public static ManagedLivestockAdvance Advance(ManagedLivestockState state,ManagedHerd herd,double calendarDay)
        {
            if(state==null||herd==null||!state.Herds.Contains(herd)||!Range(calendarDay,herd.LastCalendarDay,1e12))throw new ArgumentException("Managed livestock requires a monotone calendar clock.");
            var result=new ManagedLivestockAdvance();var p=Profile(herd.Species);if(p==null)throw new ArgumentException("Unsupported managed species.");double day=herd.LastCalendarDay;int events=0;
            while(day<calendarDay&&herd.Stock.Count>0)
            {
                foreach(var old in herd.Stock.Where(s=>day-s.BornCalendarDay>=p.MaximumAgeDays-Epsilon).ToArray())
                {
                    if(old.Materialized){var corpse=Snapshot(herd,old);corpse.Health=0;result.MaterializedDeaths.Add(new ManagedLivestockLoss{Animal=corpse,CarcassMassKg=old.BodyMassKg+PregnancyMass(old,p)});}
                    result.Lost+=old.Count;herd.Stock.Remove(old);
                }
                if(herd.Stock.Count==0){EmptyCare(herd);break;}
                if(++events>512)throw new InvalidOperationException("Managed livestock event bound exceeded.");
                bool fed=herd.FeedDryKg>Epsilon,watered=herd.WaterLitres>Epsilon,growing=fed&&watered&&herd.FeedDeficitDays<=Epsilon&&herd.WaterDeficitDays<=Epsilon;
                double mass=0,growth=0,pregnancy=0,dt=calendarDay-day;
                foreach(var s in herd.Stock)
                {
                    if(s.MatureMassKg-s.BodyMassKg<Epsilon)s.BodyMassKg=s.MatureMassKg;
                    dt=Math.Min(dt,Math.Max(0,s.BornCalendarDay+p.MaximumAgeDays-day));
                    mass+=s.Count*(s.BodyMassKg+PregnancyMass(s,p));
                    if(!growing)continue;
                    if(s.BodyMassKg<s.MatureMassKg){growth+=s.Count*p.GrowthKgPerDay;dt=Math.Min(dt,(s.MatureMassKg-s.BodyMassKg)/p.GrowthKgPerDay);}
                    if(s.Pregnant){pregnancy+=s.Count*p.BirthMassKg*p.Litter/p.GestationDays;dt=Math.Min(dt,p.GestationDays-s.PregnancyDays);}
                }
                double feedA=p.FeedPerKg*mass+p.GrowthFeedKg*(growth+pregnancy),feedB=.5*p.FeedPerKg*(growth+pregnancy),waterA=p.WaterPerKg*mass,waterB=.5*p.WaterPerKg*(growth+pregnancy);
                double feedTime=fed?Exhaustion(herd.FeedDryKg,feedA,feedB):double.PositiveInfinity,waterTime=watered?Exhaustion(herd.WaterLitres,waterA,waterB):double.PositiveInfinity;
                dt=Math.Min(dt,Math.Min(feedTime,waterTime));
                if(fed&&herd.FeedDeficitDays>Epsilon)dt=Math.Min(dt,herd.FeedDeficitDays);else if(!fed)dt=Math.Min(dt,FeedDeathDays-herd.FeedDeficitDays);
                if(watered&&herd.WaterDeficitDays>Epsilon)dt=Math.Min(dt,herd.WaterDeficitDays);else if(!watered)dt=Math.Min(dt,WaterDeathDays-herd.WaterDeficitDays);
                if(dt<1e-10&&(feedTime<1e-10||waterTime<1e-10)){if(feedTime<1e-10)herd.FeedDryKg=0;if(waterTime<1e-10)herd.WaterLitres=0;continue;}
                if(dt<0||!double.IsFinite(dt))throw new InvalidOperationException("Invalid managed livestock event interval.");
                double feed=fed?Math.Min(herd.FeedDryKg,feedA*dt+feedB*dt*dt):0,water=watered?Math.Min(herd.WaterLitres,waterA*dt+waterB*dt*dt):0;
                herd.FeedDryKg-=feed;herd.WaterLitres-=water;result.FeedDryKg+=feed;result.WaterLitres+=water;
                herd.FeedDeficitDays=Math.Max(0,Math.Min(FeedDeathDays,herd.FeedDeficitDays+(fed?-dt:dt)));
                herd.WaterDeficitDays=Math.Max(0,Math.Min(WaterDeathDays,herd.WaterDeficitDays+(watered?-dt:dt)));
                if(growing)foreach(var s in herd.Stock)
                {
                    double before=s.BodyMassKg;s.BodyMassKg=Math.Min(s.MatureMassKg,s.BodyMassKg+p.GrowthKgPerDay*dt);if(s.Pregnant)s.PregnancyDays=Math.Min(p.GestationDays,s.PregnancyDays+dt);
                    if(s.Snapshot!=null&&s.BodyMassKg>before){double fraction=s.Snapshot.Health/s.Snapshot.MaximumHealth;s.Snapshot.MaximumHealth=ItemUseRules.HealthForMass(s.BodyMassKg);s.Snapshot.Health=s.Snapshot.MaximumHealth*fraction;}
                }
                day+=dt;
                if(herd.FeedDeficitDays>=FeedDeathDays-Epsilon||herd.WaterDeficitDays>=WaterDeathDays-Epsilon)
                {
                    foreach(var s in herd.Stock)if(s.Materialized){var corpse=Snapshot(herd,s);corpse.Health=0;result.MaterializedDeaths.Add(new ManagedLivestockLoss{Animal=corpse,CarcassMassKg=s.BodyMassKg+PregnancyMass(s,p)});}
                    result.Lost+=herd.Head;herd.Stock.Clear();herd.FeedDeficitDays=herd.WaterDeficitDays=0;break;
                }
                // Retire age-expired mothers before birth at the same boundary.
                foreach(var old in herd.Stock.Where(s=>day-s.BornCalendarDay>=p.MaximumAgeDays-Epsilon).ToArray())
                {
                    if(old.Materialized){var corpse=Snapshot(herd,old);corpse.Health=0;result.MaterializedDeaths.Add(new ManagedLivestockLoss{Animal=corpse,CarcassMassKg=old.BodyMassKg+PregnancyMass(old,p)});}
                    result.Lost+=old.Count;herd.Stock.Remove(old);
                }
                EmptyCare(herd);Births(state,herd,p,day,result);
            }
            herd.LastCalendarDay=calendarDay;return result;
        }
    }
}
