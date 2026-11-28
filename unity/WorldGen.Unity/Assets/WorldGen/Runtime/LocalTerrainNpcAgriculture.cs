using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    static bool NpcFoodStock(Possession p)=>Foraging.Food(p)||p?.Kind==PossessionKind.GrainHeads;
    void ConfigureNpcAgriculture(LivingGroup group,bool unvisited,bool initialStock)
    {
        if(!unvisited||!initialStock||group.Residents==null||!group.BandHas(ForagerDevelopment.Cultivation)||!group.Situation.PermanentBase)return;
        var site=WildSite(group.Anchor);if(site.MeanTemperatureC<2||site.MeanTemperatureC>34||site.Moisture<.2)return;
        int family=site.MeanTemperatureC>20?(site.Moisture>.8?3:2):1;
        foreach(var house in Camp.Objects.Where(c=>c.NpcGroup==group.Situation.Band.Id&&c.NpcSite==group.Situation.Camp.Id&&c.Blueprint!=null).ToArray())
        {
            string id="npc-grain-stock-"+house.Id;var record=ToolResource(id);if(record.Harvests>0)continue;
            var seed=NeolithicAgriculture.CreateSeed(family,house.Position,.25,cropId:"regional-grain-"+group.Situation.Band.Culture+"-"+family);
            seed.Id=id+"-seed";
            var heads=seed.Copy();heads.Id=id+"-heads";heads.Kind=PossessionKind.GrainHeads;Foraging.Resize(heads,.8);
            var quern=PortableTechnology.Create(PossessionKind.Grindstone,house.Position);quern.Id=id+"-quern";
            foreach(var item in new[]{seed,heads,quern})
            {
                item.OwnerGroup=house.NpcGroup;item.OwnerHousehold=house.NpcHousehold;item.OwnerName=group.Residents.Name;
                item.Place=PossessionPlace.Ground;item.GroundOffsetM=.04;Inventory.Items.Add(item);
            }
            record.Harvests=1;
        }
        inventoryNearbyAt=0;
    }
    bool PlanNpcCrops(HumanActor actor,NpcMaterialTask task,LivingGroup group)
    {
        if(!group.BandHas(ForagerDevelopment.Cultivation)||actor.Resident.AgeYears<12||!actor.Belongings.Items.Any(p=>actor.Belongings.Carried(p)&&p.Kind==PossessionKind.DiggingStick&&ItemUseRules.Condition(p)>0))return false;
        var plots=Camp.Objects.Where(c=>c.Kind==CampKind.CropPatch&&c.NpcGroup==actor.GroupId&&c.NpcSite==group.Situation.Camp.Id&&c.NpcHousehold==actor.Resident.Household).ToArray();
        foreach(var c in plots.OrderBy(p=>HumanDistance(actor.Planet,p.Position)))
        {
            if(HumanDistance(actor.Planet,c.Position)>70||NpcMaterialClaimed(actor,0,c.Id))continue;
            NeolithicAgriculture.Advance(c,LivingClock.CalendarDay);
            bool harvest=NeolithicAgriculture.HarvestReason(c,LivingClock.CalendarDay,CurrentWeather.TemperatureC).Length==0;
            bool tend=NeolithicAgriculture.Growth(c)<1&&LivingClock.CalendarDay-c.Crops.LastTendedCalendarDay>=7;
            if(!harvest&&!tend)continue;
            task.CropPatch=c;task.TendCrop=!harvest;task.Point=c.Position;task.Needed=harvest?90:120;task.ClaimUntil=Time.unscaledTimeAsDouble+3;return true;
        }
        if(!group.Situation.PermanentBase&&!group.Situation.Camp.LongStay||plots.Any(c=>NeolithicAgriculture.Growth(c)<1||NeolithicAgriculture.AvailableHeadsKg(c)>.01))return false;
        var seeds=actor.Belongings.Items.FirstOrDefault(p=>actor.Belongings.Carried(p)&&NeolithicAgriculture.Viable(p)&&!actor.Belongings.Crafts.Any(j=>PortableCrafting.Affects(j,p.Id)));
        if(seeds==null)return false;
        var home=LivingHouse(actor)?.Position??group.Anchor;TerrainHandoff.Coordinates(frame,home,out double x,out double z);
        var outline=SmallCropOutline();
        for(int k=0;k<6;k++)
        {
            double angle=(HumanHash(actor.Resident.Household)%628)*.01+k*2.399963229728653,distance=8+k*1.25;
            var at=frame.Position(x+Math.Sin(angle)*distance,z+Math.Cos(angle)*distance);
            if(CropSiteReason(seeds,at,outline).Length>0)continue;
            task.CropSeed=seeds;task.Point=at;task.Needed=outline.Area*75;task.ClaimUntil=Time.unscaledTimeAsDouble+3;return true;
        }
        return false;
    }
    bool CompleteNpcCropWork(HumanActor actor,NpcMaterialTask task)
    {
        if(!livingGroups.TryGetValue(actor.GroupId,out var group))return false;
        if(task.CropSeed!=null)
        {
            var seed=task.CropSeed;var outline=SmallCropOutline();if(!actor.Belongings.Items.Contains(seed)||CropSiteReason(seed,task.Point,outline).Length>0)return false;
            var c=NeolithicAgriculture.Plant(Camp,seed,task.Point,WildSite(task.Point),LivingClock.CalendarDay,out _,outline);if(c==null)return false;
            c.NpcGroup=actor.GroupId;c.NpcSite=group.Situation.Camp.Id;c.NpcHousehold=actor.Resident.Household;c.ClearedWidthM=3;c.ClearedDepthM=4;
            if(seed.MassKg<=0)actor.Belongings.Items.Remove(seed);
            NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Made,c.Id,"sowed the household's grain",PlayerRules.SolarDays);StoreLivingCamp(group);return false;
        }
        var plot=task.CropPatch;if(plot==null||!Camp.Objects.Contains(plot))return false;
        if(task.TendCrop){NeolithicAgriculture.Tend(plot,LivingClock.CalendarDay);InvalidateCampVisual(plot);return false;}
        bool carried=false;
        foreach(var item in NeolithicAgriculture.Harvest(plot,LivingClock.CalendarDay,CurrentWeather.TemperatureC))
        {
            if(NpcCarryProduced(actor,item))carried=true;
            else{item.Place=PossessionPlace.Ground;item.Position=actor.Planet;item.OwnerGroup=actor.GroupId;item.OwnerHousehold=actor.Resident.Household;Inventory.Items.Add(item);}
        }
        InvalidateCampVisual(plot);return carried;
    }
    bool TryNpcGrainWork(HumanActor actor,LivingGroup group,HumanActivitySample routine,float dt,ref V target)
    {
        if(!group.BandHas(ForagerDevelopment.Cultivation)||actor.Resident.AgeYears<12||actor.Threat!=null||routine.Activity!=HumanActivity.PrepareFood&&routine.Activity!=HumanActivity.Craft&&routine.Activity!=HumanActivity.GatherPlants)return false;
        var stock=actor.Belongings;var home=LivingHouse(actor)?.Position??group.Anchor;
        var job=stock.Crafts.FirstOrDefault(j=>j.RecipeId==NeolithicCrafting.CleanRecipe||j.RecipeId==NeolithicCrafting.GrindRecipe||j.RecipeId=="plant-cake");
        if(job==null)
        {
            var input=stock.Items.FirstOrDefault(p=>stock.Carried(p)&&(p.Kind==PossessionKind.GrainHeads||p.Kind==PossessionKind.CleanGrain&&p.MassKg>.25||p.Kind==PossessionKind.PlantMeal));
            if(input==null)return false;
            // Seed is a physical reserve, not an inexhaustible seasonal grant.
            if(input.Kind==PossessionKind.CleanGrain&&input.PropaguleViable&&input.MassKg>.25)
            {
                var reserve=input.Copy();reserve.Id=input.Id+"-seed-"+Guid.NewGuid().ToString("N");double reserveKg=NeolithicAgriculture.SeedMass(input,SmallCropOutline())*1.02;Foraging.Resize(reserve,reserveKg);Foraging.Resize(input,input.MassKg-reserveKg);
                reserve.Place=PossessionPlace.Ground;reserve.ContainerId="";reserve.Position=home;stock.Items.Add(reserve);PublishNpcGroundGoods(actor);
            }
            string recipe=input.Kind==PossessionKind.GrainHeads?NeolithicCrafting.CleanRecipe:input.Kind==PossessionKind.CleanGrain?NeolithicCrafting.GrindRecipe:"plant-cake";
            target=home;if(HumanDistance(actor.Planet,home)>2){actor.TaskDetail="carrying grain to the household's work area";actor.TaskWaiting=false;return true;}
            var near=Inventory.Items.Where(p=>p.Place==PossessionPlace.Ground&&p.ContainerId.Length==0&&NpcCanUseWorldItem(actor,p)&&HumanDistance(p.Position,actor.Planet)<2.5).ToArray();
            if(!PortableCrafting.Plan(stock,stock.Items.Concat(near),PortableCrafting.Recipe(recipe),input.Id,out var plan,out _))return false;
            foreach(string id in plan.Tools){var tool=Inventory.Find(id);if(tool!=null)NpcBelongings.TransferTree(Inventory,stock,tool);}
            job=PortableCrafting.Start(stock,plan);
        }
        target=home;actor.CurrentActivity=HumanActivity.Craft;actor.TaskWaiting=false;
        actor.TaskDetail=job.RecipeId==NeolithicCrafting.CleanRecipe?"threshing and winnowing actual cereal heads":job.RecipeId==NeolithicCrafting.GrindRecipe?"grinding grain on the household quern":"mixing grain meal into a cake with carried water";
        if(HumanDistance(actor.Planet,home)>2)return true;
        // Shared ground tools are borrowed for this work step, then published
        // at the same location. No extra quern or grain is created.
        foreach(string id in job.ToolIds??new List<string>()){var tool=Inventory.Find(id);if(tool!=null&&NpcCanUseWorldItem(actor,tool)&&HumanDistance(tool.Position,actor.Planet)<2.5)NpcBelongings.TransferTree(Inventory,stock,tool);}
        job.Running=true;var made=StoneCrafting.Advance(stock,job,dt,PlayerRules.Settings);
        if(made!=null){NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Made,made.Id,made.Name,PlayerRules.SolarDays);if(made.Place==PossessionPlace.Ground){stock.Items.Remove(made);NpcCarryProduced(actor,made,NpcDeedKind.Made);}}
        PublishNpcGroundGoods(actor);return true;
    }
}
