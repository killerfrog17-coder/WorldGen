using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    sealed class NpcLivestockPlan
    {public LivingGroup Group;public ManagedHerd Existing;public string Species,PenId;public long Site;public bool Historic;public int Probe;}
    sealed class NpcLivestockWork
    {public ManagedHerd Herd;public long Person;public Possession Cargo;public bool Water;public double Work,Until,RetryAt;}
    readonly Queue<NpcLivestockPlan> npcLivestockPlans=new Queue<NpcLivestockPlan>();
    readonly HashSet<string> npcLivestockQueued=new HashSet<string>();
    readonly Dictionary<long,ManagedHerd> npcLocalHerds=new Dictionary<long,ManagedHerd>();
    readonly Dictionary<ulong,NpcLivestockWork> npcLivestockKeepers=new Dictionary<ulong,NpcLivestockWork>();
    static string NpcLivestockPenId(LivingGroup group)=>"npc-"+group.Situation.Band.Id.ToString("x")+"-"+group.Situation.Camp.Id.ToString("x")+"-livestock-pen";
    static bool NpcStockTechnique(LivingGroup group,int technique)=>group?.Residents?.RoutineTechniques?.Length>technique&&group.Residents.RoutineTechniques[technique];
    static bool NpcStockResidence(LivingGroup group)=>group?.Residents!=null&&!group.TraceOnly&&(group.Situation.PermanentBase||group.Situation.Camp.LongStay)&&(group.Situation.Phase==HumanCampPhase.Occupied||group.Situation.Phase==HumanCampPhase.SettingUp);
    bool NpcFreshStockWater(V bank,out WaterQuality quality)
    {
        TerrainHandoff.Coordinates(frame,bank,out double x,out double z);
        for(int i=0;i<9;i++)
        {
            double a=(i-1)*Math.PI/4;V at=i==0?bank:frame.Position(x+Math.Sin(a)*1.4,z+Math.Cos(a)*1.4);
            quality=PlayerWaterQuality(walkingPatch.Sample(at),at);
            if((quality.Kind==LocalWaterKind.River||quality.Kind==LocalWaterKind.Lake)&&quality.Fresh&&quality.Contamination<=.2)return true;
        }
        quality=default;return false;
    }
    int NpcStockAdults(LivingGroup group)
    {
        var dead=new HashSet<long>(LivingState.People.Where(p=>p.Group==group.Situation.Band.Id&&p.Dead).Select(p=>p.Person));
        return group.Residents.Members.Count(p=>p.AgeYears>=14&&p.AgeYears<66&&!dead.Contains(p.Id)&&(!livingPeople.TryGetValue(p.Id,out var actor)||actor.Health>25));
    }
    void SetNpcStockBudget(ManagedHerd herd,LivingGroup group)
    {
        herd.NpcCareBudgetValid=false;if(group.Resources?.HasWater!=true||!NpcFreshStockWater(group.Resources.Water,out _))return;
        var sample=walkingPatch.Sample(herd.Home);var habitat=ForagerHabitat.For(sourceWorld)?.Cell(sample.Cell)?.Habitat??sourceWorld.Ecology.Habitat[sample.Cell];
        int adults=NpcStockAdults(group);if(adults<3)return;
        double canopy=TreeFlora.CanopyShade(sample.Forest,herd.Home,terrain.SourceSeed,frame.RadiusM);
        double edible=herd.Species=="wild-boar"?D.Clamp(.15+canopy*.6+sample.Cover.Herbs.Length*.25):D.Clamp(sample.Cover.Grasses.Length+(herd.Species=="wild-goat"?canopy*.3:0));
        if(sample.Underwater||edible<.12)return;
        var profile=ManagedLivestock.Profile(herd.Species);
        double area=Math.Min(160000,Math.Max(12000,adults*3000)*Math.Sqrt(profile.AdultMassKg/45));
        double growing=D.Clamp(habitat.GrowingDays/365d);
        double dryMatter=Math.Max(0,habitat.ProductivityGCM2Year)*.002*edible*area*(herd.Species=="wild-boar"?.055:.12);
        double winter=NpcStockTechnique(group,32)?.5+.5*growing:Math.Max(.08,growing*.75);
        double distance=HumanDistance(herd.Home,group.Resources.Water);
        herd.NpcCareAdults=adults;herd.NpcPastureAreaM2=area;
        herd.NpcPastureDryKgPerYear=Math.Min(dryMatter,adults*300d);
        // A finite ten minutes per adult/day, actual surveyed round trip and a
        // two-litre vessel. This is an unobserved care allowance, not an item.
        herd.NpcCareWaterLitresPerYear=adults*600d*2/Math.Max(45,2*distance+30)*365;
        herd.NpcWinterSupportFraction=winter;herd.NpcWaterSource=group.Resources.Water;herd.NpcCareBudgetValid=true;
    }
    double NpcStockMassCeiling(ManagedHerd herd,out int heads,out int pregnant)
    {
        var p=ManagedLivestock.Profile(herd.Species);pregnant=herd.Stock.Where(s=>s.Pregnant).Sum(s=>s.Count);
        heads=herd.Head+pregnant*p.Litter;
        return herd.Stock.Sum(s=>s.Count*s.MatureMassKg)+pregnant*p.Litter*p.AdultMassKg;
    }
    bool NpcStockSupported(ManagedHerd herd)
    {
        if(!herd.NpcCareBudgetValid)return false;var p=ManagedLivestock.Profile(herd.Species);
        double mass=NpcStockMassCeiling(herd,out int heads,out int pregnant);
        // Include all potential juvenile growth and the reserved litter, even
        // before birth. Adequate support therefore stays adequate as they age.
        double feed=p.FeedPerKg*mass+p.GrowthFeedKg*(heads*p.GrowthKgPerDay+pregnant*p.BirthMassKg*p.Litter/p.GestationDays);
        return feed<=herd.NpcPastureDryKgPerYear*herd.NpcWinterSupportFraction/365&&p.WaterPerKg*mass<=herd.NpcCareWaterLitresPerYear/365;
    }
    void ConfigureNpcLivestock(LivingGroup group,bool unvisited,bool newStock)
    {
        if(!NpcStockResidence(group)||!NpcStockTechnique(group,ForagerDevelopment.HerdManagement))return;
        string penId=NpcLivestockPenId(group);
        var known=Livestock.Herds.FirstOrDefault(h=>h.Settlement==group.Situation.Band.Id&&h.PenId==penId&&h.OwnerPerson==0);
        if(known!=null){npcLocalHerds[group.Situation.Band.Id]=known;if(!known.NpcCareBudgetValid)SetNpcStockBudget(known,group);}
        if(Camp.Objects.Any(c=>c.Id==penId)||npcLivestockQueued.Contains(penId))return;
        var marker=Inventory.ToolResources.FirstOrDefault(r=>r.Id==penId+"-opportunity");
        bool historic=unvisited&&newStock&&group.Situation.Phase==HumanCampPhase.Occupied&&(marker?.Harvests??0)==0&&known==null;
        // A new observed intention may be constructed, but never receives a
        // second historical herd. Existing missing pens are ordinary rebuilds.
        if(known==null&&!historic&&(marker?.Harvests??0)>0)return;
        string species=known?.Species??ManagedRegionalSpecies(group);if(species==null)return;
        npcLivestockQueued.Add(penId);npcLivestockPlans.Enqueue(new NpcLivestockPlan{Group=group,Existing=known,Species=species,Historic=historic,PenId=penId,Site=group.Situation.Camp.Id});
    }
    static ulong NpcStockIdentity(int seed,long band,long site,int ordinal,ulong prefix)
    {
        uint a=Rng.Mix((uint)seed^(uint)band^(uint)site^(uint)(ordinal+1)*7919u),b=Rng.Mix((uint)(band>>32)^(uint)(site>>32)^a^0x4c18c17u);
        return prefix|(((ulong)b<<32|a)&ManagedLivestock.SequenceMask);
    }
    void SeedNpcStock(ManagedHerd herd,LivingGroup group,int count)
    {
        var profile=ManagedLivestock.Profile(herd.Species);TerrainHandoff.Coordinates(frame,herd.Home,out double x,out double z);
        for(int i=0;i<count;i++)
        {
            ulong id=NpcStockIdentity(sourceWorld.Recipe.Seed,group.Situation.Band.Id,group.Situation.Camp.Id,i,0xc200000000000000UL);
            if(Livestock.AcquiredFounders.Contains(id))continue;
            double a=i*2.399963229728653;
            V at=ManagedPenTarget(herd,frame.Position(x+Math.Sin(a)*1.2,z+Math.Cos(a)*1.2));
            double health=ItemUseRules.HealthForMass(profile.AdultMassKg);
            var animal=new WildlifeIndividual{Id=id,Species=herd.Species,Position=at,Health=health,MaximumHealth=health,LastSeenDays=PlayerRules.SolarDays};
            if(ManagedLivestock.CaptureFounder(Livestock,herd,animal,i==count-1?LivestockSex.Male:LivestockSex.Female,profile.MaturityDays*1.5,profile.AdultMassKg,true,out _))
                ManagedLivestock.ReturnToStock(herd,animal,out _);
        }
        // Finite initial keeper equipment alongside the retrospectively supplied
        // pen, exactly once. Visible NPCs must collect and transfer it normally.
        var fodder=PortableTechnology.Create(herd.Species=="wild-boar"?PossessionKind.EdibleRoot:PossessionKind.DryGrass,herd.Home);
        Foraging.Resize(fodder,herd.Species=="wild-boar"?8:4);
        var vessel=PortableTechnology.Create(PossessionKind.Waterskin,herd.Home);
        foreach(var p in new[]{fodder,vessel})
        {
            p.Id=herd.PenId+"-"+(p==fodder?"fodder":"vessel");p.OwnerGroup=group.Situation.Band.Id;p.OwnerName=group.Residents.Name;p.Place=PossessionPlace.Ground;
            var at=PenWorld(FindManagedPen(herd),new V(p==fodder?-.8:.8,0,FindManagedPen(herd).Blueprint.DepthM*.5+.8));p.Position=at;p.GroundOffsetM=.04;Inventory.Items.Add(p);
        }
    }
    void UpdateNpcLivestock()
    {
        foreach(var key in npcLivestockKeepers.Where(p=>!livingPeople.ContainsKey(p.Value.Person)||(p.Value.Cargo==null&&p.Value.Until<Time.unscaledTimeAsDouble&&p.Value.RetryAt<Time.unscaledTimeAsDouble)).Select(p=>p.Key).ToArray())npcLivestockKeepers.Remove(key);
        if(npcLivestockPlans.Count==0||!Ready||paused||mapOpen||ecologyOpen||CommandChatStopped)return;
        var job=npcLivestockPlans.Dequeue();var group=job.Group;string penId=job.PenId;
        if(!group.CampLoaded||group.Situation.Camp.Id!=job.Site||!NpcStockResidence(group)){npcLivestockQueued.Remove(penId);return;}
        if(!group.Grounded){npcLivestockPlans.Enqueue(job);return;}
        if(group.Resources==null){npcLivestockPlans.Enqueue(job);return;}
        if(!group.Resources.HasWater){npcLivestockQueued.Remove(penId);return;}
        int probe=job.Probe++;double angle=(HumanHash(group.Situation.Camp.Id)%628)*.01+probe*2.399963229728653;
        double radius=HumanCampLayout.Radius(group.Residents,group.Situation.Camp,sourceWorld.Recipe.Seed)+8+(probe/8)*3;
        TerrainHandoff.Coordinates(frame,group.Anchor,out double cx,out double cz);V position=frame.Position(cx+Math.Sin(angle)*radius,cz+Math.Cos(angle)*radius);
        var plan=CampBlueprints.Create(CampDesign.LivestockPen,job.Species=="wild-cattle"?9:7,job.Species=="wild-cattle"?7:6,CampCover.Reed,layoutSeed:unchecked((int)group.Situation.Camp.Id));
        TerrainHandoff.Coordinates(frame,position,out double x,out double z);var local=new Vector3((float)(x-originX),(float)CampFloor(x,z),(float)(z-originZ));
        if(!BlueprintSite(plan,local,0,out _)){if(job.Probe<48)npcLivestockPlans.Enqueue(job);else npcLivestockQueued.Remove(penId);return;}
        var trial=new ManagedHerd{Id=1,Species=job.Species,Home=position,PenId=penId,Settlement=group.Situation.Band.Id,LastCalendarDay=LivingClock.CalendarDay};
        SetNpcStockBudget(trial,group);var profile=ManagedLivestock.Profile(job.Species);
        int count=2;
        for(int i=0;i<2;i++)trial.Stock.Add(new ManagedLivestockLot{FirstId=(ulong)i+1,Sex=i==0?LivestockSex.Female:LivestockSex.Male,BodyMassKg=profile.AdultMassKg,MatureMassKg=profile.AdultMassKg,BornCalendarDay=trial.LastCalendarDay-profile.MaturityDays*1.5});
        if(job.Historic&&!NpcStockSupported(trial)){if(job.Probe<48)npcLivestockPlans.Enqueue(job);else npcLivestockQueued.Remove(penId);return;}
        if(job.Historic&&group.Residents.Members.Length>=24)
        {
            trial.Stock.Add(new ManagedLivestockLot{FirstId=3,Count=2,Sex=LivestockSex.Female,BodyMassKg=profile.AdultMassKg,MatureMassKg=profile.AdultMassKg,BornCalendarDay=trial.LastCalendarDay-profile.MaturityDays*1.5});
            bool supports=NpcStockSupported(trial);
            if(supports&&NpcStockTechnique(group,ForagerDevelopment.BreedingStock)){var breeding=trial.Copy();breeding.Contained=true;breeding.FeedDryKg=breeding.WaterLitres=1;ManagedLivestock.BeginBreeding(breeding,out _,out _);supports=NpcStockSupported(breeding);}
            if(supports)count=4;
        }
        var pen=new CampObject{Id=penId,Kind=CampKind.Blueprint,NpcGroup=group.Situation.Band.Id,NpcSite=group.Situation.Camp.Id,Position=position,Blueprint=plan,LastSimulatedSeconds=Camp.SimulatedSeconds,WeatheredThroughCalendarDay=LivingClock.CalendarDay};
        if(job.Historic)HumanCampLayout.FitShelter(pen,plan.FloorHeights);
        Camp.Objects.Add(pen);npcLivestockQueued.Remove(penId);ToolResource(penId+"-opportunity").Harvests=1;
        if(job.Historic&&Livestock.Herds.Count<ManagedLivestock.MaximumHerds)
        {
            ulong id=NpcStockIdentity(sourceWorld.Recipe.Seed,group.Situation.Band.Id,group.Situation.Camp.Id,71,0xb600000000000000UL);
            var herd=ManagedLivestock.CreateHerd(Livestock,id,job.Species,position,LivingClock.CalendarDay,settlement:group.Situation.Band.Id);
            herd.PenId=penId;herd.Contained=true;SetNpcStockBudget(herd,group);SeedNpcStock(herd,group,count);npcLocalHerds[group.Situation.Band.Id]=herd;
        }
        else if(job.Existing!=null){job.Existing.Home=position;job.Existing.PenId=penId;SetNpcStockBudget(job.Existing,group);}
        group.NeedsCampWork|=!CampBlueprints.Complete(plan);InvalidateManagedLivestock();campUpdateAt=0;inventoryNearbyAt=0;StoreLivingCamp(group);
    }
    bool AdvanceNpcLivestockCare(ManagedHerd herd,double calendarDay)
    {
        if(herd.OwnerPerson!=0||herd.Settlement<=0||!herd.NpcCareBudgetValid||HumanDistance(herd.Home,Position)<=650)return false;
        if(herd.Stock.Any(s=>s.Materialized&&animals.ContainsKey(s.FirstId)))return false;
        if(livingGroups.TryGetValue(herd.Settlement,out var group))
        {
            if(herd.PenId!=NpcLivestockPenId(group)||!NpcStockResidence(group)||!NpcStockTechnique(group,ForagerDevelopment.HerdManagement))return false;
            if(group.Residents.Members.Any(p=>livingPeople.ContainsKey(p.Id)))return false;
            if(NpcStockAdults(group)<herd.NpcCareAdults)return false;
        }
        var memory=LivingState.Camps.FirstOrDefault(c=>c.Group==herd.Settlement&&c.Objects.Any(o=>o.Id==herd.PenId));
        var pen=memory?.Objects.FirstOrDefault(c=>c.Id==herd.PenId);
        if(memory==null||memory.AbandonedCalendarDay>=0||pen?.Blueprint==null||!CampBlueprints.Complete(pen.Blueprint)||pen.Blueprint.GateOpen||!NpcStockSupported(herd))return false;
        if(calendarDay<=herd.LastCalendarDay)return true;
        foreach(var lot in herd.Stock.ToArray())if(lot.Materialized)ManagedLivestock.ReturnToStock(herd,lot.Snapshot,out _);
        // A single bounded biological projection computes exact need, including
        // growth, existing pregnancies and age deaths. No per-day/year replay.
        var copy=herd.Copy();copy.FeedDryKg=copy.WaterLitres=1e9;
        var forecast=new ManagedLivestockState{BirthSequence=Livestock.BirthSequence,Herds=new List<ManagedHerd>{copy}};
        var need=ManagedLivestock.Advance(forecast,copy,calendarDay);
        double days=calendarDay-herd.LastCalendarDay;
        double feed=Math.Min(Math.Max(0,need.FeedDryKg-herd.FeedDryKg),herd.NpcPastureDryKgPerYear*herd.NpcWinterSupportFraction*days/365);
        double water=Math.Min(Math.Max(0,need.WaterLitres-herd.WaterLitres),herd.NpcCareWaterLitresPerYear*days/365);
        herd.FeedDryKg+=feed;herd.WaterLitres+=water;herd.NpcCareFeedKgTotal+=feed;herd.NpcCareWaterLitresTotal+=water;herd.Contained=true;
        var result=ManagedLivestock.Advance(Livestock,herd,calendarDay);
        if(result.Born>0||result.Lost>0)InvalidateManagedLivestock();return true;
    }
    static bool NpcHerdFodder(ManagedHerd herd,Possession item)
    {
        if(item==null||item.Burnt||item.FoodToxicity>.05||item.MassKg<=0)return false;
        if(herd.Species!="wild-boar"&&(item.Kind==PossessionKind.Straw||item.Kind==PossessionKind.DryGrass||item.Kind==PossessionKind.ReedBundle))return true;
        return item.Kind==PossessionKind.EdibleRoot||item.Kind==PossessionKind.Fruit||item.Kind==PossessionKind.Berries||item.Kind==PossessionKind.Nuts||item.Kind==PossessionKind.PlantMeal||item.Kind==PossessionKind.CleanGrain&&!item.PropaguleViable;
    }
    bool PlanNpcStockFodder(HumanActor actor,ManagedHerd herd)
    {
        var task=actor.MaterialTask??(actor.MaterialTask=new NpcMaterialTask());
        if(NpcHasMaterialTarget(task))return task.Purpose=="npc-livestock";
        double prior=task.SearchAt;NpcFindMaterial(actor,task,herd.Species=="wild-boar"?"food":"bedding");
        if(task.SearchAt==prior)return false;
        bool suitable=task.Grass||task.Loose!=null&&NpcHerdFodder(herd,task.Loose)||task.Product!=null&&(task.Product.Kind==PossessionKind.ReedBundle||herd.Species=="wild-boar"&&task.Product.KcalPerKg>0);
        if(!suitable)
        {
            task.Loose=null;task.Natural=task.Grass=false;task.Product=null;task.WildPatch=null;task.PlantPropagule=null;task.CropPatch=null;task.CropSeed=null;
            if(herd.Species=="wild-boar")return false;
            for(int i=0;i<6;i++)
            {
                double a=HumanHash(actor.ResidentId)%628*.01+i*Math.PI/3,x=actor.Motor.X+Math.Sin(a)*8,z=actor.Motor.Z+Math.Cos(a)*8;V at=frame.Position(x,z);
                var used=ToolResource("grass-"+GroundWorkKey(at));
                if((used.HarvestYear==ForageYear&&used.Harvests>=3)||!CampGrassAvailable(new Vector3((float)(x-originX),(float)CampFloor(x,z),(float)(z-originZ)),walkingPatch.Sample(at),true))continue;
                task.Grass=true;task.Point=at;task.Needed=40;break;
            }
        }
        if(!NpcHasMaterialTarget(task))return false;task.Purpose="npc-livestock";task.Work=0;task.ClaimUntil=Time.unscaledTimeAsDouble+3;return true;
    }
    bool TryNpcLivestockCare(HumanActor actor,LivingGroup group,HumanActivitySample routine,float dt,ref V target)
    {
        if(dt<=0||routine==null||actor.Resident.AgeYears<14||actor.Health<35||actor.Threat!=null||!NpcStockTechnique(group,ForagerDevelopment.HerdManagement)||!npcLocalHerds.TryGetValue(actor.GroupId,out var herd)||herd.Head==0||herd.PenId!=NpcLivestockPenId(group))return false;
        if(routine.Activity!=HumanActivity.GatherPlants&&routine.Activity!=HumanActivity.FetchWater&&routine.Activity!=HumanActivity.Craft)return false;
        var pen=FindManagedPen(herd);if(pen==null)return false;
        double mass=herd.Stock.Sum(s=>s.BodyMassKg*s.Count);var profile=ManagedLivestock.Profile(herd.Species);
        double feedTarget=mass*profile.FeedPerKg*2,waterTarget=mass*profile.WaterPerKg;
        bool thirsty=herd.WaterLitres<waterTarget, hungry=herd.FeedDryKg<feedTarget;
        double now=Time.unscaledTimeAsDouble;
        if(npcLivestockKeepers.TryGetValue(herd.Id,out var work)&&(work.RetryAt>now||work.Until>now&&work.Person!=actor.ResidentId))return false;
        if(work==null||work.Person!=actor.ResidentId)work=new NpcLivestockWork{Herd=herd,Person=actor.ResidentId};
        if(actor.Belongings==null)InitializeNpcBelongings(actor,group);var stock=actor.Belongings;
        if(!hungry&&!thirsty)
        {
            if(routine.Activity!=HumanActivity.Craft||!NpcStockTechnique(group,ForagerDevelopment.BreedingStock)||!ManagedHerdContained(herd))return false;
            var trial=herd.Copy();trial.Contained=true;
            if(!ManagedLivestock.BeginBreeding(trial,out _,out _)||!NpcStockSupported(trial)){work.RetryAt=now+15;npcLivestockKeepers[herd.Id]=work;return false;}
            herd.Contained=true;if(ManagedLivestock.BeginBreeding(herd,out int females,out _)){InvalidateManagedLivestock();NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Made,herd.PenId,"kept "+females+" mature breeding females with the male",PlayerRules.SolarDays);}
            work.RetryAt=now+15;npcLivestockKeepers[herd.Id]=work;return false;
        }
        if(actor.MaterialTask!=null&&NpcHasMaterialTarget(actor.MaterialTask))
        {
            if(actor.MaterialTask.Purpose!="npc-livestock")return false;
            work.Until=now+3;npcLivestockKeepers[herd.Id]=work;NpcGatherMaterial(actor,actor.MaterialTask,dt,ref target);return true;
        }
        if(work.Cargo==null)work.Water=thirsty&&(routine.Activity==HumanActivity.FetchWater||!hungry||herd.WaterLitres<waterTarget*.25);
        if(work.Cargo!=null&&!stock.Items.Contains(work.Cargo)&&!Inventory.Items.Contains(work.Cargo)){work.Cargo=null;work.Work=0;}
        if(work.Cargo==null)
        {
            work.Cargo=stock.Items.FirstOrDefault(p=>stock.Carried(p)&&(work.Water?PaleolithicWater.Vessel(p):NpcHerdFodder(herd,p)));
            if(work.Cargo==null)work.Cargo=Inventory.Items.Where(p=>(work.Water?PaleolithicWater.Vessel(p):NpcHerdFodder(herd,p))&&p.OwnerGroup==actor.GroupId&&NpcCanUseWorldItem(actor,p)&&!NpcMaterialClaimed(actor,0,p.Id)).OrderBy(p=>HumanDistance(actor.Planet,NpcWorldItemPosition(p))).ThenBy(p=>p.Id).FirstOrDefault();
        }
        if(work.Cargo==null)
        {
            if(!work.Water&&PlanNpcStockFodder(actor,herd)){work.Until=now+3;npcLivestockKeepers[herd.Id]=work;NpcGatherMaterial(actor,actor.MaterialTask,dt,ref target);return true;}
            work.RetryAt=now+3;npcLivestockKeepers[herd.Id]=work;return false;
        }
        work.Until=now+3;npcLivestockKeepers[herd.Id]=work;actor.TaskWaiting=false;
        if(Inventory.Items.Contains(work.Cargo))
        {
            actor.MaterialTask??=new NpcMaterialTask();actor.MaterialTask.Purpose="npc-livestock";actor.MaterialTask.Loose=work.Cargo;actor.MaterialTask.Point=NpcWorldItemPosition(work.Cargo);actor.MaterialTask.Needed=5;actor.MaterialTask.ClaimUntil=now+3;target=actor.MaterialTask.Point;actor.TaskDetail="collecting actual livestock "+(work.Water?"water vessel":"fodder");
            if(HumanDistance(actor.Planet,target)<1.7&&AcquireNpcItem(actor,work.Cargo)){actor.MaterialTask.Loose=null;work.Work=0;}return true;
        }
        if(work.Water&&work.Cargo.WaterLitres<.05)
        {
            if(group.Resources?.HasWater!=true)return false;target=group.Resources.Water;actor.TaskDetail="taking the empty livestock vessel to fresh water";
            if(HumanDistance(actor.Planet,target)>1.8)return true;
            work.Work+=NpcWorkSeconds(dt);if(work.Work>=30&&NpcFreshStockWater(target,out var quality))
            {PaleolithicWater.Fill(work.Cargo,quality,PaleolithicWater.Space(work.Cargo));work.Work=0;NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Gathered,work.Cargo.Id,"filled the livestock vessel at the actual water source",PlayerRules.SolarDays);}return true;
        }
        target=PenWorld(pen,new V(0,0,pen.Blueprint.DepthM*.5+.7));actor.TaskDetail=work.Water?"carrying actual water to the pen":"carrying actual fodder to the pen";
        if(HumanDistance(actor.Planet,target)>1.8)return true;
        work.Work+=NpcWorkSeconds(dt);if(work.Work<30)return true;work.Work=0;
        bool supplied=work.Water?ManagedLivestock.SupplyWater(herd,work.Cargo,Math.Max(0,waterTarget-herd.WaterLitres),out _,out _):ManagedLivestock.SupplyFeed(herd,work.Cargo,work.Cargo.MassKg,out _,out _);
        if(supplied){NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Delivered,herd.PenId,work.Water?"actual carried water for the livestock":work.Cargo.Name+" for the livestock",PlayerRules.SolarDays);if(work.Cargo.MassKg<=1e-8)stock.Items.Remove(work.Cargo);}
        work.Cargo=null;work.Until=0;work.RetryAt=now+1;PublishNpcGroundGoods(actor);inventoryNearbyAt=0;return true;
    }
}

