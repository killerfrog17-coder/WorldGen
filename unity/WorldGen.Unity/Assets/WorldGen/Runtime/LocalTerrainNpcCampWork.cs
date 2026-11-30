using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    sealed class NpcCampTask {public string Object="",Part="";public double Work,ChooseAt;public bool Packing,NoWork;}
    int npcCampPacked,npcCampSupplied,npcCampWorked;
    readonly Queue<CampObject> npcInitialSupplyQueue=new Queue<CampObject>();
    sealed class NpcCampDefinition {public CampBlueprint Plan;public double Width,Depth,Height,EntranceLeft,EntranceRight;public bool HasEntrance;public double[] Floor;public CampComponent[] Parts;public int CompleteRevision=-1;public bool Complete;}
    readonly Dictionary<string,NpcCampDefinition> npcCampGeometry=new Dictionary<string,NpcCampDefinition>();
    CampComponent[] NpcCampParts(CampObject shelter)
    {
        var p=shelter.Blueprint;
        if(!npcCampGeometry.TryGetValue(shelter.Id,out var cached)||cached.Plan!=p||cached.Width!=p.WidthM||cached.Depth!=p.DepthM||cached.Height!=p.ScreenHeightM||cached.Floor!=p.FloorHeights||cached.HasEntrance!=(p.EntranceGroundHeights!=null)||p.EntranceGroundHeights!=null&&(cached.EntranceLeft!=p.EntranceGroundHeights[0]||cached.EntranceRight!=p.EntranceGroundHeights[1]))
            npcCampGeometry[shelter.Id]=cached=new NpcCampDefinition{Plan=p,Width=p.WidthM,Depth=p.DepthM,Height=p.ScreenHeightM,Floor=p.FloorHeights,HasEntrance=p.EntranceGroundHeights!=null,EntranceLeft=p.EntranceGroundHeights?[0]??0,EntranceRight=p.EntranceGroundHeights?[1]??0,Parts=CampBlueprints.Components(p).ToArray()};
        return cached.Parts;
    }
    bool NpcCampComplete(CampObject shelter)
    {
        var definitions=NpcCampParts(shelter);var cached=npcCampGeometry[shelter.Id];var plan=shelter.Blueprint;
        // Actual supply, finished work, removal and weather damage advance the
        // blueprint revision. Unchanged complete houses need no repeated walk
        // through every part's material and work contributions.
        if(cached.CompleteRevision!=plan.Revision)
        {
            cached.Complete=true;foreach(var part in definitions)if(!CampBlueprints.Done(plan,part)){cached.Complete=false;break;}
            cached.CompleteRevision=plan.Revision;
        }
        return cached.Complete;
    }
    NpcCampTravel NpcTravel(LivingGroup group)
    {var record=NpcGroupRecord(group.Situation.Band.Id);return record.Travel??(record.Travel=new NpcCampTravel());}
    bool NpcCarryCampPoles(LivingGroup group)
        =>group.Situation.Camp.CarryPoles||sourceWorld.Prehistory.Foragers.Districts[group.Residents.District].Canopy<.15;
    bool NpcTakeCampCover(LivingGroup group)
        =>group.Situation.Camp.Cover==CampCover.Hide||NpcCarryCampPoles(group);
    bool NpcCampNeedsPacking(LivingGroup group)
    {
        long id=group.Situation.Band.Id;
        if(Camp.Objects.Any(c=>c.NpcGroup==id&&c.NpcSite==group.Situation.Camp.Id&&c.Blueprint!=null&&(c.NpcNeedsInitialStock||NpcCampParts(c).Any(p=>NpcCampWork.Portable(c.Blueprint,p,NpcCarryCampPoles(group),NpcTakeCampCover(group))&&CampBlueprints.State(c.Blueprint,p)?.Materials.Count>0))))return true;
        foreach(var load in Inventory.Items)if(load.Kind==PossessionKind.CampBundle&&load.Place==PossessionPlace.Ground&&load.CampMaterial==id&&HumanDistance(load.Position,group.Anchor)<60)
            if(livingPeople.Values.Any(p=>p.GroupId==id&&p.Health>40&&p.Resident.AgeYears>=12&&load.OwnerHousehold==p.Resident.Household&&load.MassKg<=(p.Resident.AgeYears<16?12:24)&&!p.Belongings.Items.Any(i=>i.Kind==PossessionKind.CampBundle&&p.Belongings.Carried(i))))return true;
        // Do not leave a useful personal cutting/fire kit behind merely
        // because the final tent bundle was picked up first. Only wait for
        // present capable owners with actual remaining carrying space.
        foreach(var item in Inventory.Items)
            if(item.Place==PossessionPlace.Ground&&item.CampMaterial==0&&item.OwnerPerson>0&&NpcBelongings.PackingPriority(item)<3&&livingPeople.TryGetValue(item.OwnerPerson,out var owner)&&owner.GroupId==id&&owner.Health>40&&owner.Resident.AgeYears>=12&&NpcCanUseWorldItem(owner,item)&&NpcBelongings.CanTake(owner.Belongings,item))return true;
        return false;
    }
    bool HoldNpcCampDeparture(LivingGroup group,HumanGroupSituation incoming)
    {
        if(!group.CampLoaded||group.Residents==null||group.Situation.PermanentBase)return false;
        bool departing=incoming.Phase==HumanCampPhase.Packing||incoming.Phase==HumanCampPhase.Travelling||incoming.Camp.Id!=group.Situation.Camp.Id;
        var travel=NpcTravel(group);
        if(!departing&&travel.HoldCalendarDay<0)return false;
        travel.RebuildRequired=true;travel.DepartingSite=group.Situation.Camp.Id;
        if(NpcCampNeedsPacking(group))
        {
            if(travel.HoldCalendarDay<0)travel.HoldCalendarDay=Math.Min(LivingClock.CalendarDay-travel.DelayCalendarDays,group.Situation.DepartureDay-.00001);
            travel.DelayCalendarDays=Math.Max(travel.DelayCalendarDays,LivingClock.CalendarDay-travel.HoldCalendarDay);
            group.Situation.Phase=HumanCampPhase.Packing;group.Situation.LocalHour=incoming.LocalHour;return true;
        }
        travel.HoldCalendarDay=-1;return false;
    }
    bool NpcCampPartClaimed(HumanActor actor,CampObject obj,string part)
    {foreach(var person in livingPeople.Values)if(person!=actor&&person.GroupId==actor.GroupId&&person.Health>0&&person.Threat==null&&person.CampTask?.Object==obj.Id&&person.CampTask.Part==part&&person.SimulationAge<person.CampTask.ChooseAt+5)return true;return false;}
    void ChooseNpcCampPart(HumanActor actor,LivingGroup group,bool packing,out CampObject shelter,out CampComponent part)
    {
        shelter=null;part=null;int bestHousehold=int.MaxValue;double bestDistance=0;
        foreach(var house in Camp.Objects)
        {
            if(house.NpcGroup!=actor.GroupId||house.NpcSite!=group.Situation.Camp.Id||house.Blueprint==null)continue;
            if(!packing&&NpcCampComplete(house))continue;
            int household=house.NpcHousehold==actor.Resident.Household?0:1;double distance=HumanDistance(house.Position,actor.Planet);
            if(shelter!=null&&(household>bestHousehold||household==bestHousehold&&distance.CompareTo(bestDistance)>=0))continue;
            var plan=house.Blueprint;var definitions=NpcCampParts(house);int stage=int.MaxValue;
            foreach(var definition in definitions)if(!CampBlueprints.Done(plan,definition))stage=Math.Min(stage,definition.Stage);
            if(stage==int.MaxValue)stage=4;
            CampComponent selected=null;
            foreach(var candidate in definitions)
            {
                bool eligible=packing?NpcCampWork.Portable(plan,candidate,NpcCarryCampPoles(group),NpcTakeCampCover(group))&&CampBlueprints.State(plan,candidate)?.Materials.Count>0:candidate.Stage==stage&&!CampBlueprints.Done(plan,candidate);
                if(!eligible||selected!=null&&(packing?candidate.Stage<=selected.Stage:Comparer<string>.Default.Compare(candidate.Key,selected.Key)>=0)||NpcCampPartClaimed(actor,house,candidate.Key))continue;
                selected=candidate;
            }
            if(selected==null)continue;
            shelter=house;part=selected;bestHousehold=household;bestDistance=distance;
        }
    }
    static bool HasNpcCampCargo(HumanActor actor)
    {foreach(var item in actor.Belongings.Items)if(item.CampMaterial==actor.GroupId&&actor.Belongings.Carried(item))return true;return false;}
    bool DeliverNpcCampCargo(HumanActor actor,LivingGroup group,ref V target)
    {
        target=LivingHouse(actor)?.Position??group.Anchor;actor.TaskWaiting=false;actor.TaskDetail="delivering the family's actual shelter materials before the next outing";actor.CurrentActivity=HumanActivity.BuildCamp;
        if(HumanDistance(actor.Planet,target)<2)
        {
            foreach(var cargo in actor.Belongings.Items.Where(p=>actor.Belongings.Carried(p)&&p.CampMaterial==actor.GroupId).ToArray())
                if(cargo.Kind==PossessionKind.CampBundle)NpcCampWork.Unbundle(actor.Belongings,cargo,actor.Planet);
                else{cargo.Place=PossessionPlace.Ground;cargo.ContainerId="";cargo.Position=actor.Planet;cargo.GroundMoving=cargo.InFlight=false;cargo.GroundOffsetM=.05;cargo.GroundRotation=new V(90,0,0);}
            PublishNpcGroundGoods(actor);actor.CampCargoDeliveredSite=group.Situation.Camp.Id;
        }
        return true;
    }
    bool PrepareNpcCampTask(HumanActor actor,LivingGroup group,ref HumanActivitySample routine,float dt,ref V target)
    {
        if(dt<=0||actor.Resident.AgeYears<12||actor.Belongings==null)return false;
        bool packing=group.Situation.Phase==HumanCampPhase.Packing;
        bool settled=group.CampLoaded&&(group.Situation.Phase==HumanCampPhase.Occupied||group.Situation.Phase==HumanCampPhase.SettingUp);
        if(packing)actor.CampCargoDeliveredSite=0;
        bool arrival=settled&&actor.CampCargoDeliveredSite!=group.Situation.Camp.Id,hasCargo=arrival&&HasNpcCampCargo(actor);
        if(arrival&&!hasCargo)actor.CampCargoDeliveredSite=group.Situation.Camp.Id;
        // Delivery precedes the next outing, even for a scheduled forager.
        // Otherwise a family can carry its still-bound roof out to gather food
        // while the builders at the new site have nothing to assemble.
        if(arrival&&hasCargo)return DeliverNpcCampCargo(actor,group,ref target);
        if(group.Situation.Phase==HumanCampPhase.Travelling&&routine.Activity==HumanActivity.Travel&&HasNpcCampCargo(actor))
        {actor.TaskWaiting=false;actor.TaskDetail="carrying the family's actual shelter materials to the next camp";return true;}
        // Civic and workshop duties are assigned work. Routine repairs must
        // not silently conscript their actors into a different task.
        if(!packing&&NpcScheduledDuty(routine)){actor.CampTask=null;return false;}
        // Reaching the end of a broad setup window does not finish its physical
        // shelters. Awake, available adults at camp keep working on them.
        bool localRepair=group.NeedsCampWork&&actor.Resident.AgeYears>=14&&(routine.Activity==HumanActivity.Rest||routine.Activity==HumanActivity.Socialise||routine.Activity==HumanActivity.Teach)&&HumanDistance(actor.Planet,group.Anchor)<80;
        bool building=group.CampLoaded&&(localRepair||group.CampWorkers.Contains(actor.ResidentId)||routine.Activity==HumanActivity.BuildCamp||routine.Activity==HumanActivity.RepairShelter||routine.Activity==HumanActivity.Craft&&group.NeedsCampWork);
        if(!packing&&!building){actor.CampTask=null;return false;}
        // Captured construction predicates belong to real construction work,
        // rather than allocating for every unrelated NPC on every frame.
        return AdvanceNpcCampTask(actor,group,ref routine,dt,ref target,packing,building);
    }
    bool AdvanceNpcCampTask(HumanActor actor,LivingGroup group,ref HumanActivitySample routine,float dt,ref V target,bool packing,bool building)
    {
        bool beginning=actor.CampTask==null;var task=actor.CampTask??(actor.CampTask=new NpcCampTask());
        if(!packing&&task.NoWork&&actor.SimulationAge<task.ChooseAt)return false;
        task.NoWork=false;
        if(packing&&(beginning||!task.Packing)){NpcBelongings.Equip(actor.Belongings,Array.Empty<Possession>(),actor.Planet);PublishNpcGroundGoods(actor);}
        if(building&&!packing)
        {
            Possession bundle=null;foreach(var item in actor.Belongings.Items)if(actor.Belongings.Carried(item)&&item.Kind==PossessionKind.CampBundle&&item.CampMaterial==actor.GroupId){bundle=item;break;}
            if(bundle!=null){target=LivingHouse(actor)?.Position??group.Anchor;actor.TaskDetail="bringing and opening the actual bound shelter materials";actor.TaskWaiting=false;if(HumanDistance(actor.Planet,target)<2){NpcCampWork.Unbundle(actor.Belongings,bundle,actor.Planet);PublishNpcGroundGoods(actor);}return true;}
            Possession staged=null;foreach(var item in Inventory.Items)if(item.Kind==PossessionKind.CampBundle&&item.CampMaterial==actor.GroupId&&NpcCanUseWorldItem(actor,item)){staged=item;break;}
            if(staged!=null){target=staged.Position;actor.TaskDetail="collecting the real staged shelter load";actor.TaskWaiting=false;if(HumanDistance(actor.Planet,target)<1.7){NpcBelongings.Equip(actor.Belongings,Array.Empty<Possession>(),actor.Planet);PublishNpcGroundGoods(actor);AcquireNpcItem(actor,staged);}return true;}
        }
        CampObject shelter=null;foreach(var house in Camp.Objects)if(house.Id==task.Object&&house.NpcGroup==actor.GroupId&&house.NpcSite==group.Situation.Camp.Id){shelter=house;break;}
        CampComponent part=null;if(shelter?.Blueprint!=null)foreach(var definition in NpcCampParts(shelter))if(definition.Key==task.Part){part=definition;break;}
        if(task.Packing!=packing||part==null&&task.Part.Length>0||packing&&part!=null&&CampBlueprints.State(shelter.Blueprint,part)?.Materials.Count==0||!packing&&part!=null&&CampBlueprints.Done(shelter.Blueprint,part))
        {shelter=null;part=null;task.Object=task.Part="";task.Work=0;}
        if(shelter==null&&actor.SimulationAge>=task.ChooseAt)
        {
            task.ChooseAt=actor.SimulationAge+1;task.Packing=packing;
            ChooseNpcCampPart(actor,group,packing,out shelter,out part);
            if(shelter!=null){task.Object=shelter.Id;task.Part=part.Key;task.Work=0;}
        }
        if(shelter==null||part==null)
        {
            if(packing){if(RecoverNpcCampCargo(actor,dt,ref target))return true;actor.TaskDetail="finished packing this household's shelter; waiting for the others";actor.TaskWaiting=false;target=group.Anchor;return true;}
            if(PrepareNpcCampBedding(actor,group,dt,ref target))return true;
            // Keep the unsuccessful search's existing one-second retry time.
            // Dropping this record made the next frame choose every house again.
            task.NoWork=true;return false;
        }
        return WorkNpcCampPart(actor,group,ref routine,dt,ref target,packing,task,shelter,part);
    }
    bool WorkNpcCampPart(HumanActor actor,LivingGroup group,ref HumanActivitySample routine,float dt,ref V target,bool packing,NpcCampTask task,CampObject shelter,CampComponent part)
    {
        routine=new HumanActivitySample{Person=actor.ResidentId,Group=actor.GroupId,Activity=packing?HumanActivity.PackCamp:HumanActivity.BuildCamp,Position=shelter.Position,Destination=shelter.Position};actor.CurrentActivity=routine.Activity;
        target=NpcCampWorkPoint(actor,shelter,part);actor.TaskWaiting=false;actor.TaskDetail=(packing?"taking down ":"assembling ")+part.Name+" for "+(shelter.NpcHousehold==actor.Resident.Household?"the household shelter":"a bandmate's shelter");
        if(packing)
        {
            if(HumanDistance(actor.Planet,target)>1.8){actor.TaskWaiting=true;return true;}
            task.Work+=NpcWorkSeconds(dt);if(task.Work<Math.Max(15,part.Seconds*.25))return true;
            foreach(var material in NpcCampWork.Remove(shelter,part.Key))
            {
                material.Position=actor.Planet;var stock=actor.Belongings;stock.Items.Add(material);
                bool carried=stock.CarriedMassKg<28&&(NpcBelongings.Pack(stock,material)||stock.Hold(material.Id,out _));
                if(!carried){material.Place=PossessionPlace.Ground;material.ContainerId="";material.GroundOffsetM=.04;material.GroundRotation=new V(90,0,0);}
            }
            NpcCampWork.Bundle(actor.Belongings,actor.GroupId,shelter.NpcHousehold,actor.Planet,actor.Resident.AgeYears<16?12:24);
            NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Dismantled,shelter.Id+":"+part.Key,part.Name,PlayerRules.SolarDays);PublishNpcGroundGoods(actor);npcCampPacked++;InvalidateCampVisual(shelter);task.Object=task.Part="";task.Work=0;task.ChooseAt=actor.SimulationAge+.2;StoreLivingCamp(group);return true;
        }
        var blueprint=shelter.Blueprint;
        if(!CampBlueprints.HasMaterial(blueprint,part))
        {
            bool cut=actor.Belongings.Items.Any(p=>actor.Belongings.Carried(p)&&(WoodCrafting.Cutter(p)||(PortableTechnology.Capabilities(p)&CraftCapability.Chop)!=0)&&ItemUseRules.Condition(p)>0);
            var material=actor.Belongings.Items.FirstOrDefault(p=>actor.Belongings.Carried(p)&&CampBlueprints.Suitable(blueprint,part,p)&&(part.Kg>0||p.HeightM<=part.LengthM+.1||cut));
            if(material!=null)
            {
                if(HumanDistance(actor.Planet,target)>1.8){actor.TaskDetail="carrying "+material.Name+" to the shelter";return true;}
                material.CampMaterial=actor.GroupId;
                if(CampBlueprints.Supply(blueprint,part.Key,actor.Belongings,material.Id,cut,out _,out _)){npcCampSupplied++;NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Delivered,material.Id,material.Name+" for "+part.Name,PlayerRules.SolarDays);PublishNpcGroundGoods(actor);InvalidateCampVisual(shelter);StoreLivingCamp(group);}return true;
            }
            var gather=actor.MaterialTask??(actor.MaterialTask=new NpcMaterialTask());
            if(gather.Construction!=blueprint||gather.ConstructionKey!=part.Key){gather.Construction=blueprint;gather.ConstructionKey=part.Key;gather.Loose=null;gather.Natural=gather.Grass=false;gather.SearchAt=0;}
            if(!NpcHasMaterialTarget(gather))NpcFindMaterial(actor,gather,"shelter");
            actor.TaskWaiting=true;actor.TaskDetail="seeking actual "+CampBlueprints.Requirement(part)+" for the shelter";
            if(NpcHasMaterialTarget(gather)){NpcGatherMaterial(actor,gather,dt,ref target);foreach(var p in actor.Belongings.Items)if(actor.Belongings.Carried(p)&&CampBlueprints.Suitable(blueprint,part,p))p.CampMaterial=actor.GroupId;}return true;
        }
        if(HumanDistance(actor.Planet,target)<=1.8)
        {double work=CampBlueprints.WorkContribution(blueprint,part,NpcWorkSeconds(dt));if(work>0){npcCampWorked++;if(CampBlueprints.Done(blueprint,part)){NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Built,shelter.Id+":"+part.Key,part.Name,PlayerRules.SolarDays);InvalidateCampVisual(shelter);StoreLivingCamp(group);}}}
        return true;
    }
    V NpcCampWorkPoint(HumanActor actor,CampObject shelter,CampComponent part)
    {
        TerrainHandoff.Coordinates(frame,shelter.Position,out double x,out double z);double yaw=shelter.Heading*Math.PI/180;V p=part.Points.Aggregate(new V(),(a,b)=>a+b)/Math.Max(1,part.Points.Length);
        // Reach a real component from its nearest exposed edge, rather than
        // targeting the centre underneath a broad still-collidable roof.
        if(part.Kind==CampPartKind.Cover&&part.Points.Length>1)
        {
            double dx=actor.Motor.X-x,dz=actor.Motor.Z-z;
            double lx=dx*Math.Cos(yaw)-dz*Math.Sin(yaw),lz=dx*Math.Sin(yaw)+dz*Math.Cos(yaw);
            p=part.Points.OrderBy(v=>Math.Pow(v.X-lx,2)+Math.Pow(v.Z-lz,2)).First();
        }
        double length=Math.Sqrt(p.X*p.X+p.Z*p.Z),scale=length>.1?(length+.65)/length:0;double east=p.X*scale,north=p.Z*scale;
        return frame.Position(x+east*Math.Cos(yaw)+north*Math.Sin(yaw),z+north*Math.Cos(yaw)-east*Math.Sin(yaw));
    }
    void StageInitialNpcSupplies(CampObject shelter)
    {
        if(!shelter.NpcNeedsInitialStock)return;
        // Initial conditions for a previously unvisited camp already being
        // erected. Subsequent observed moves never enter this supply path.
        var complete=shelter.Copy();HumanCampLayout.FitShelter(complete,shelter.Blueprint.FloorHeights??new double[9]);
        var installed=shelter.OwnedMaterials().Select(p=>p.Id).ToHashSet();var staged=new PlayerInventory();
        foreach(var item in complete.OwnedMaterials())if(!installed.Contains(item.Id)&&Inventory.Find(item.Id)==null)
        {item.CampMaterial=shelter.NpcGroup;item.Position=shelter.Position;item.GroundRotation=new V(90,0,0);item.GroundOffsetM=.05;staged.Items.Add(item);}
        for(int k=0;k<16;k++)
        {
            var bundle=NpcCampWork.Bundle(staged,shelter.NpcGroup,shelter.NpcHousehold,shelter.Position);if(bundle==null)break;
            bundle.Place=PossessionPlace.Ground;bundle.GroundRotation=new V(90,0,0);bundle.GroundOffsetM=.05;NpcBelongings.TransferTree(staged,Inventory,bundle);
        }
        foreach(var item in staged.Items.ToArray())NpcBelongings.TransferTree(staged,Inventory,item);shelter.NpcNeedsInitialStock=false;inventoryNearbyAt=0;
    }
    bool PrepareNpcCampBedding(HumanActor actor,LivingGroup group,float dt,ref V target)
    {
        CampObject bed=null;foreach(var obj in Camp.Objects)if(obj.NpcGroup==actor.GroupId&&obj.NpcSite==group.Situation.Camp.Id&&obj.Kind==CampKind.Bedding&&obj.NpcHousehold==actor.Resident.Household){bed=obj;break;}
        double wanted=NpcBeddingGoal(group,actor.Resident.Household);
        if(bed==null)return false;double mass=0;foreach(var material in bed.Materials)mass+=material.MassKg;if(mass>=wanted)return false;
        return AdvanceNpcCampBedding(actor,group,bed,dt,ref target);
    }
    bool AdvanceNpcCampBedding(HumanActor actor,LivingGroup group,CampObject bed,float dt,ref V target)
    {
        var stock=actor.Belongings;var material=stock.Items.FirstOrDefault(p=>stock.Carried(p)&&p.CampMaterial==0&&(p.Kind==PossessionKind.DryGrass||p.Kind==PossessionKind.LeafLitter||p.Kind==PossessionKind.ReedBundle||p.Kind==PossessionKind.WovenMat));
        actor.CurrentActivity=HumanActivity.BuildCamp;actor.TaskWaiting=false;
        if(material!=null)
        {
            target=bed.Position;actor.TaskDetail="bringing gathered bedding to the household's sleeping place";
            if(HumanDistance(actor.Planet,target)<1.8){actor.CampTask.Work+=NpcWorkSeconds(dt);if(actor.CampTask.Work>=30){CampRules.Add(bed,material);stock.Items.Remove(material);actor.CampTask.Work=0;InvalidateCampVisual(bed);StoreLivingCamp(group);}}return true;
        }
        var task=actor.MaterialTask??(actor.MaterialTask=new NpcMaterialTask());
        if(task.Purpose!="bedding"){task.Purpose="bedding";task.Construction=null;task.Loose=null;task.Natural=task.Grass=false;task.SearchAt=0;}
        if(!NpcHasMaterialTarget(task))NpcFindMaterial(actor,task,"bedding");
        actor.TaskDetail="gathering actual dry plant material for the household bedding";if(NpcHasMaterialTarget(task))NpcGatherMaterial(actor,task,dt,ref target);else actor.TaskWaiting=true;return true;
    }
    bool RecoverNpcCampCargo(HumanActor actor,float dt,ref V target)
    {
        var stock=actor.Belongings;var bundle=stock.Items.FirstOrDefault(p=>p.Kind==PossessionKind.CampBundle&&stock.Carried(p));
        double limit=actor.Resident.AgeYears<16?12:24;
        var packed=bundle==null?Inventory.Items.FirstOrDefault(p=>p.Kind==PossessionKind.CampBundle&&p.CampMaterial==actor.GroupId&&p.OwnerHousehold==actor.Resident.Household&&p.MassKg<=limit&&NpcCanUseWorldItem(actor,p)):null;
        if(packed!=null)
        {
            target=packed.Position;actor.TaskDetail="retrieving the household's already bound shelter load";actor.TaskWaiting=false;
            if(HumanDistance(target,actor.Planet)<=1.7)
            {
                NpcBelongings.Equip(stock,Array.Empty<Possession>(),actor.Planet);PublishNpcGroundGoods(actor);
                if(AcquireNpcItem(actor,packed))stock.Move(packed.Id,PossessionPlace.Shoulder,"",0,0,false,out _);
            }
            return true;
        }
        var loose=Inventory.Items.Where(p=>p.Place==PossessionPlace.Ground&&NpcCanUseWorldItem(actor,p)&&
            (p.CampMaterial==actor.GroupId&&p.OwnerHousehold==actor.Resident.Household&&p.Kind!=PossessionKind.CampBundle&&(bundle==null||bundle.MassKg+p.MassKg<=limit)||p.OwnerPerson==actor.ResidentId&&p.CampMaterial==0&&NpcBelongings.CanTake(stock,p)))
            .OrderBy(p=>p.OwnerPerson==actor.ResidentId?1:0).ThenBy(NpcBelongings.PackingPriority).ThenBy(p=>HumanDistance(p.Position,actor.Planet)).FirstOrDefault();
        if(loose==null)return false;target=loose.Position;actor.TaskWaiting=false;actor.TaskDetail="collecting the household's real packed belongings before leaving";
        if(HumanDistance(target,actor.Planet)>1.7)return true;
        actor.CampTask.Work+=NpcWorkSeconds(dt);if(actor.CampTask.Work<15)return true;actor.CampTask.Work=0;
        if(loose.CampMaterial==actor.GroupId)
        {
            NpcBelongings.TransferTree(Inventory,stock,loose);NpcCampWork.Bundle(stock,actor.GroupId,actor.Resident.Household,actor.Planet,limit);
            if(stock.Items.Contains(loose)&&!NpcBelongings.Pack(stock,loose))stock.Hold(loose.Id,out _);PublishNpcGroundGoods(actor);
        }
        else if(!AcquireNpcItem(actor,loose))return false;
        return true;
    }
}
