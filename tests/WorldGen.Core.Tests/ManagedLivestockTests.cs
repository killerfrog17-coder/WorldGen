using WorldGen.Core;
using WorldGen.Serialization;

static class ManagedLivestockTests
{
    public static void Run(Action<bool,string> check)
    {
        var home=new V(1,0,0);
        WildlifeIndividual Founder(ulong id,string species,double mass)=>new WildlifeIndividual{Id=id,Species=species,Position=home,Health=ItemUseRules.HealthForMass(mass),MaximumHealth=ItemUseRules.HealthForMass(mass),Parts=new[]{0,0,0,0}};
        ManagedLivestockState Pair(string species="wild-goat")
        {
            var state=new ManagedLivestockState();var h=ManagedLivestock.CreateHerd(state,71,species,home,500,7);h.Contained=true;
            double mass=ManagedLivestock.Profile(species).AdultMassKg;
            check(ManagedLivestock.CaptureFounder(state,h,Founder(101,species,mass),LivestockSex.Female,1000,mass,true,out _),"Actual female founder enters managed stock.");
            check(ManagedLivestock.CaptureFounder(state,h,Founder(102,species,mass),LivestockSex.Male,1000,mass,true,out _),"Actual male founder enters managed stock.");
            return state;
        }
        void Near(double a,double b,string why)=>check(Math.Abs(a-b)<1e-6,why);
        var state=new ManagedLivestockState();var herd=ManagedLivestock.CreateHerd(state,70,"wild-goat",home,500,7);
        check(ManagedLivestock.Profile("wild-goat")!=null&&ManagedLivestock.Profile("wild-cattle")!=null&&ManagedLivestock.Profile("wild-boar")!=null&&ManagedLivestock.Profile("modern-wool-sheep")==null,"Only the three approved existing animal identifiers have livestock profiles.");
        var original=Founder(91,"wild-goat",45);
        check(!ManagedLivestock.CaptureFounder(state,herd,original,LivestockSex.Female,500,45,false,out _)&&herd.Head==0,"A feeding/capture request cannot manufacture physical containment.");
        herd.Contained=true;
        check(ManagedLivestock.CaptureFounder(state,herd,original,LivestockSex.Female,500,45,true,out _)&&herd.Stock[0].FirstId==original.Id,"Capture preserves the original animal identity.");
        original.Parts[0]=12;check(herd.Stock[0].Snapshot.Parts[0]==0,"Managed founder snapshots own independent source appearance records.");
        check(!ManagedLivestock.BeginBreeding(herd,out _,out _),"A solitary female cannot breed.");
        var grass=new Possession{Kind=PossessionKind.DryGrass,MassKg=4};
        check(ManagedLivestock.SupplyFeed(herd,grass,2,out double consumed,out _),"A real carried portion supplies fodder.");
        Near(consumed,2,"Only the requested actual fodder portion is consumed.");Near(grass.MassKg,2,"Fodder is debited from inventory mass.");Near(herd.FeedDryKg,1.7,"Stored dry feed is bounded by input dry matter.");
        var vessel=new Possession{Kind=PossessionKind.Waterskin,MassKg=.22};PaleolithicWater.Fill(vessel,new WaterQuality(LocalWaterKind.River,0,0,0),2);
        check(ManagedLivestock.SupplyWater(herd,vessel,1.5,out double litres,out _),"Real vessel water supplies the herd.");Near(litres,1.5,"Water transfer reports actual litres.");Near(vessel.WaterLitres,.5,"Herd water is removed from vessel contents.");Near(vessel.MassKg,.72,"Water transfer also removes carried water mass.");
        var saline=new Possession{Kind=PossessionKind.Waterskin,MassKg=.22};PaleolithicWater.Fill(saline,new WaterQuality(LocalWaterKind.Ocean,35,0,0),2);
        check(!ManagedLivestock.SupplyWater(herd,saline,1,out _,out _)&&saline.WaterLitres==2,"Saline water is rejected without creating usable stock.");
        state=Pair();herd=state.Herds[0];
        check(!ManagedLivestock.BeginBreeding(herd,out _,out _),"A pair without actual care reserves cannot begin reproduction.");
        // Finite stored-resource fixtures represent previously delivered fodder
        // and water; the inventory-transfer tests above establish their debit.
        herd.FeedDryKg=5000;herd.WaterLitres=20000;
        herd.Stock[1].BornCalendarDay=499;
        check(!ManagedLivestock.BeginBreeding(herd,out _,out _),"An immature male cannot sire a pregnancy.");herd.Stock[1].BornCalendarDay=-500;
        check(ManagedLivestock.BeginBreeding(herd,out int females,out _)&&females==1,"Eligible contained mature founders begin one finite gestation.");
        check(!ManagedLivestock.BeginBreeding(herd,out _,out _),"Repeated breeding input cannot duplicate an existing pregnancy.");
        var whole=state.Copy();var split=state.Copy();
        var early=ManagedLivestock.Advance(whole,whole.Herds[0],649);
        check(early.Born==0&&whole.Herds[0].Head==2,"Feeding does not replace elapsed gestation.");
        var born=ManagedLivestock.Advance(whole,whole.Herds[0],650);
        ManagedLivestock.Advance(split,split.Herds[0],525);ManagedLivestock.Advance(split,split.Herds[0],600);ManagedLivestock.Advance(split,split.Herds[0],650);
        check(born.Born==1&&whole.BirthSequence==1&&whole.Herds[0].Head==3,"Supported gestation produces one finite goat kid with a new saved identity.");
        Near(whole.Herds[0].FeedDryKg,split.Herds[0].FeedDryKg,"Intermediate catch-up queries do not change feed conservation.");Near(whole.Herds[0].WaterLitres,split.Herds[0].WaterLitres,"Intermediate catch-up queries do not change water conservation.");
        var kid=whole.Herds[0].Stock.Single(s=>ManagedLivestock.BornIdentity(s.FirstId));var splitKid=split.Herds[0].Stock.Single(s=>ManagedLivestock.BornIdentity(s.FirstId));
        check(kid.FirstId==splitKid.FirstId&&kid.BornCalendarDay==splitKid.BornCalendarDay&&kid.BodyMassKg==2.5,"Birth identity, age and actual newborn mass do not depend on query partitioning.");
        check(whole.Herds[0].FeedDryKg<5000-2*45*.025*150,"Gestation consumes additional real feed to build newborn body mass.");
        var replay=ManagedLivestock.Advance(whole,whole.Herds[0],650);check(replay.Born==0&&whole.BirthSequence==1,"Repeated same-date catch-up cannot repeat a birth.");
        ManagedLivestock.Advance(whole,whole.Herds[0],800);check(whole.BirthSequence==1&&whole.Herds[0].Head==3,"No free second pregnancy or automatic generations appear during elapsed time.");
        var delayed=Pair();delayed.Herds[0].FeedDryKg=5000;delayed.Herds[0].WaterLitres=20000;ManagedLivestock.BeginBreeding(delayed.Herds[0],out _,out _);
        var continuous=delayed.Copy();ManagedLivestock.Advance(delayed,delayed.Herds[0],800);foreach(double day in new[]{510d,550,600,649,650,700,800})ManagedLivestock.Advance(continuous,continuous.Herds[0],day);
        Near(delayed.Herds[0].FeedDryKg,continuous.Herds[0].FeedDryKg,"Birth and juvenile growth consume the same feed across one-step versus split advancement.");Near(delayed.Herds[0].WaterLitres,continuous.Herds[0].WaterLitres,"Birth and juvenile growth consume the same water across one-step versus split advancement.");
        var hungry=Pair();hungry.Herds[0].FeedDryKg=5;hungry.Herds[0].WaterLitres=10;ManagedLivestock.BeginBreeding(hungry.Herds[0],out _,out _);var hungrySplit=hungry.Copy();
        var loss=ManagedLivestock.Advance(hungry,hungry.Herds[0],100000);
        for(int i=1;i<=20;i++)ManagedLivestock.Advance(hungrySplit,hungrySplit.Herds[0],500+i);ManagedLivestock.Advance(hungrySplit,hungrySplit.Herds[0],100000);
        check(loss.Lost==2&&loss.Born==0&&loss.MaterializedDeaths.Count==2&&hungry.Herds[0].Head==0&&hungry.BirthSequence==0,"Long absence exhausts finite care, returns actual near-animal deaths and produces no unfunded offspring.");
        Near(hungry.Herds[0].FeedDryKg,hungrySplit.Herds[0].FeedDryKg,"Resource-exhaustion and death events are independent of intermediate queries.");Near(hungry.Herds[0].WaterLitres,hungrySplit.Herds[0].WaterLitres,"Water-exhaustion events are independent of intermediate queries.");
        check(ManagedLivestock.Advance(hungry,hungry.Herds[0],100000).Lost==0,"Dead stock cannot die or yield another carcass on repeat catch-up.");
        var aged=Pair();var agedHerd=aged.Herds[0];agedHerd.FeedDryKg=1e8;agedHerd.WaterLitres=1e8;
        double ageBoundary=agedHerd.Stock[0].BornCalendarDay+ManagedLivestock.Profile(agedHerd.Species).MaximumAgeDays;
        var ageSplit=aged.Copy();ManagedLivestock.Advance(ageSplit,ageSplit.Herds[0],ageBoundary-1);
        var oldAge=ManagedLivestock.Advance(aged,agedHerd,ageBoundary+100);
        ManagedLivestock.Advance(ageSplit,ageSplit.Herds[0],ageBoundary+100);
        check(oldAge.Lost==2&&oldAge.MaterializedDeaths.Count==2&&agedHerd.Head==0,"Funded stock still ages and returns each actual visible animal's corpse once.");
        Near(agedHerd.FeedDryKg,ageSplit.Herds[0].FeedDryKg,"Age retirement is independent of catch-up query partitioning.");
        check(ManagedLivestock.Advance(aged,agedHerd,ageBoundary+200).Lost==0,"Aging cannot retire the same animal twice.");
        var pigs=Pair("wild-boar");var pigHerd=pigs.Herds[0];pigHerd.FeedDryKg=10000;pigHerd.WaterLitres=30000;
        var grassForPigs=new Possession{Kind=PossessionKind.DryGrass,MassKg=1};check(!ManagedLivestock.SupplyFeed(pigHerd,grassForPigs,1,out _,out _)&&grassForPigs.MassKg==1,"Boar cannot subsist on relabelled dry grass.");
        ManagedLivestock.BeginBreeding(pigHerd,out _,out _);ManagedLivestock.Advance(pigs,pigHerd,615);
        check(pigHerd.Head==6&&pigs.BirthSequence==4&&pigHerd.Stock.Count==4,"A finite litter remains two counted sex/age cohorts instead of expanded actors.");
        var cohort=pigHerd.Stock.First(s=>s.Count>1);ulong child=cohort.FirstId;int before=pigHerd.Head;
        check(ManagedLivestock.Materialize(pigHerd,child,out var animal,out _)&&animal.Id==child&&pigHerd.Head==before,"Materialization debits a stock range and creates exactly the same physical identity.");
        check(!ManagedLivestock.Materialize(pigHerd,child,out _,out _),"An active individual cannot materialize a second time.");
        animal.Position=new V(0,1,0);animal.Health*=.8;
        check(ManagedLivestock.UpdateMaterialized(pigHerd,animal,out _)&&pigHerd.Head==before,"Capturing the actual live pose and wounds does not duplicate stock.");
        check(ManagedLivestock.ReturnToStock(pigHerd,animal,out _)&&pigHerd.Head==before&&!ManagedLivestock.ReturnToStock(pigHerd,animal,out _),"Returning a visible animal credits stock once without duplicating its count.");
        check(ManagedLivestock.Materialize(pigHerd,child,out animal,out _),"The same returned identity can materialize again.");
        check(ManagedLivestock.Slaughter(pigHerd,child,out var corpse,out double carcassKg,out _)&&corpse.Id==child&&corpse.Dead&&corpse.Position.Y==1&&pigHerd.Head==before-1,"Slaughter removes one actual animal and returns its original corpse identity, last physical position and finite body mass.");
        check(!ManagedLivestock.Slaughter(pigHerd,child,out _,out _,out _)&&!ManagedLivestock.Materialize(pigHerd,child,out _,out _),"A slaughtered identity cannot be slaughtered or materialized again.");
        var loot=Foraging.AnimalLoot(corpse.Id,corpse.Species,"ground",carcassKg,corpse.Position,corpse.Coat,17,false,true,false);
        check(loot.All(p=>p.CorpseOwner==child)&&loot.Sum(p=>p.MassKg)<carcassKg,"The existing corpse-material chain preserves identity and yields less material than actual animal mass.");
        check(!ManagedLivestock.CaptureFounder(pigs,pigHerd,Founder(101,"wild-boar",80),LivestockSex.Female,1000,80,true,out _),"A stale acquired-founder record cannot regenerate managed stock.");
        ulong founder=pigHerd.Stock.First(s=>s.Materialized).FirstId;var dead=pigHerd.Stock.First(s=>s.FirstId==founder).Snapshot.Copy();dead.Health=0;
        check(ManagedLivestock.RecordLoss(pigHerd,dead,out _)&&!ManagedLivestock.RecordLoss(pigHerd,dead,out _),"Actual combat/death loss removes a managed identity once.");
        pigs.Validate();var loaded=WorldJson.Read<ManagedLivestockState>(WorldJson.Write(pigs));loaded.Validate();
        check(loaded.BirthSequence==pigs.BirthSequence&&loaded.Herds[0].Head==pigHerd.Head&&loaded.Herds[0].Stock.Select(s=>s.FirstId).SequenceEqual(pigHerd.Stock.Select(s=>s.FirstId)),"Current-version JSON preserves counted identity ranges and debited deaths.");
        var copy=loaded.Copy();copy.Herds[0].Stock[0].BodyMassKg=.2;copy.AcquiredFounders.Clear();check(loaded.Herds[0].Stock[0].BodyMassKg>.2&&loaded.AcquiredFounders.Count>0,"Copied herd stock and acquired identities are independent saved state.");
        var duplicate=loaded.Copy();duplicate.Herds[0].Stock.Add(duplicate.Herds[0].Stock[0].Copy());bool rejected=false;try{duplicate.Validate();}catch(ArgumentException){rejected=true;}check(rejected,"Overlapping saved livestock identity ranges are rejected.");
        var cattle=Pair("wild-cattle");var cattleHerd=cattle.Herds[0];cattleHerd.FeedDryKg=20000;cattleHerd.WaterLitres=100000;ManagedLivestock.BeginBreeding(cattleHerd,out _,out _);
        check(ManagedLivestock.Advance(cattle,cattleHerd,700).Born==0&&cattleHerd.Head==2,"Cattle cannot complete their longer gestation on the goat schedule.");
        check(ManagedLivestock.Advance(cattle,cattleHerd,780).Born==1&&cattleHerd.Stock.Single(s=>ManagedLivestock.BornIdentity(s.FirstId)).BodyMassKg==25,"Finite cared-for bovine gestation produces one mass-backed calf.");
        rejected=false;try{ManagedLivestock.Advance(cattle,cattleHerd,779);}catch(ArgumentException){rejected=true;}check(rejected,"Rewinding calendar time cannot replay reproductive or resource events.");
    }
}
