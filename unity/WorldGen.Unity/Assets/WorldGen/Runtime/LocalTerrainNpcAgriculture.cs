using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    static bool NpcSeedReserve(Possession p)=>p?.Id?.StartsWith("npc-grain-stock-",StringComparison.Ordinal)==true&&p.Id.EndsWith("-seed",StringComparison.Ordinal);
    static bool NpcFoodStock(Possession p)=>!NpcSeedReserve(p)&&(Foraging.Food(p)||p?.Kind==PossessionKind.GrainHeads);
    string NpcProductionContext(HumanActor actor,LivingGroup group)
    {
        string text="";
        if(NpcCultivates(group))
        {
            text=" Our household cultivates seasonal grain, keeping actual whole seed for sowing and threshing and grinding the harvest for food.";
            var plot=Camp.Objects.FirstOrDefault(c=>c.Kind==CampKind.CropPatch&&c.NpcGroup==actor.GroupId&&c.NpcHousehold==actor.Resident.Household&&c.NpcSite==group.Situation.Camp.Id);
            if(plot!=null){NeolithicAgriculture.Advance(plot,LivingClock.CalendarDay);text+=NeolithicAgriculture.Growth(plot)<1?" Our planted grain is growing; harvest is roughly "+Math.Max(1,Math.Ceiling(plot.Crops.MaturityCalendarDay-LivingClock.CalendarDay)).ToString("0")+" calendar days away.":NeolithicAgriculture.AvailableHeadsKg(plot)>.01?" Our household grain is ripe and needs harvesting.":" Our previous grain stand is spent; another crop needs real reserved seed and the right season.";}
        }
        var herd=Livestock.Herds.FirstOrDefault(h=>h.Settlement==actor.GroupId&&h.Head>0);
        if(herd!=null)text+=" Our settlement keeps "+herd.Head+" "+herd.Species.Replace("wild-","")+"; they require real fodder, fresh water and secure containment.";
        if(group.BandHas(ForagerDevelopment.NativeCopper))text+=" Familiar craft knowledge includes working native copper.";
        if(group.BandHas(ForagerDevelopment.CopperSmelting))text+=" Our craft knowledge includes extracting copper from suitable ore with charcoal and sustained air.";
        return text;
    }
    sealed class InitialNpcCrop { public LivingGroup Group;public CampObject House;public string Seed;public BuildingFootprint Outline;public int Probe;public string Reason=""; }
    readonly Queue<InitialNpcCrop> initialNpcCrops=new Queue<InitialNpcCrop>();
    readonly HashSet<string> npcInitialSeedPending=new HashSet<string>();
    static bool NpcCultivates(LivingGroup group)=>group.Residents?.RoutineTechniques?.Length>ForagerDevelopment.Cultivation&&group.Residents.RoutineTechniques[ForagerDevelopment.Cultivation];
    BuildingFootprint NpcCropOutline(LivingGroup group,long household)
    {
        double people=group.Residents.Members.Where(p=>p.Household==household).Sum(p=>p.AgeYears<3?.15:p.AgeYears<13?.6:1);
        double area=D.Clamp(people*1500*Math.Max(.08,group.Residents.CultivationShare),180,2400),width=Math.Round(Math.Sqrt(area)*.94);
        return BuildingFootprint.RoundedRectangle(width,Math.Round(area/width),1.5,2);
    }
    void ConfigureNpcAgriculture(LivingGroup group,bool unvisited,bool initialStock)
    {
        if(!unvisited||!initialStock||group.Residents==null||!NpcCultivates(group)||!group.Situation.PermanentBase)return;
        var site=WildSite(group.Anchor);if(site.MeanTemperatureC<2||site.MeanTemperatureC>34||site.Moisture<.2)return;
        int family=site.MeanTemperatureC>20?(site.Moisture>.8?3:2):1;
        foreach(var house in Camp.Objects.Where(c=>c.NpcGroup==group.Situation.Band.Id&&c.NpcSite==group.Situation.Camp.Id&&c.Blueprint!=null&&PermanentDwellings.Design(c.Blueprint.Design)).ToArray())
        {
            string id="npc-grain-stock-"+house.Id;var record=ToolResource(id);if(record.Harvests>0)continue;
            var outline=NpcCropOutline(group,house.NpcHousehold);
            var seed=NeolithicAgriculture.CreateSeed(family,house.Position,1,cropId:"regional-grain-"+group.Situation.Band.Culture+"-"+family);
            Foraging.Resize(seed,NeolithicAgriculture.SeedMass(seed,outline)*2.1);
            seed.Id=id+"-seed";
            var heads=seed.Copy();heads.Id=id+"-heads";heads.Kind=PossessionKind.GrainHeads;Foraging.Resize(heads,4+house.Blueprint.Footprint.Area*.25);
            var quern=PortableTechnology.Create(PossessionKind.Grindstone,house.Position);quern.Id=id+"-quern";
            foreach(var item in new[]{seed,heads,quern})
            {
                item.OwnerGroup=house.NpcGroup;item.OwnerHousehold=house.NpcHousehold;item.OwnerName=group.Residents.Name;
                item.Place=PossessionPlace.Ground;item.GroundOffsetM=.04;Inventory.Items.Add(item);
            }
            record.Harvests=1;
            npcInitialSeedPending.Add(seed.Id);initialNpcCrops.Enqueue(new InitialNpcCrop{Group=group,House=house,Seed=seed.Id,Outline=outline});
        }
        inventoryNearbyAt=0;
    }
    void UpdateNpcAgriculture()
    {
        if(initialNpcCrops.Count==0)return;
        var pending=initialNpcCrops.Dequeue();var group=pending.Group;var house=pending.House;var seed=Inventory.Find(pending.Seed);
        if(seed==null||!Camp.Objects.Contains(house)||!group.CampLoaded||group.Situation.Camp.Id!=house.NpcSite){npcInitialSeedPending.Remove(pending.Seed);return;}
        int index=pending.Probe++;double angle=(HumanHash(house.NpcHousehold)%628)*.01+index*2.399963229728653;
        double width=pending.Outline.Bounds.maxX-pending.Outline.Bounds.minX,depth=pending.Outline.Bounds.maxZ-pending.Outline.Bounds.minZ;
        double homeRadius=HumanCampLayout.Radius(group.Residents,group.Situation.Camp,sourceWorld.Recipe.Seed);
        double range=homeRadius+Math.Max(width,depth)*(.8+.6*(index/8));TerrainHandoff.Coordinates(frame,group.Anchor,out double cx,out double cz);
        var at=frame.Position(cx+Math.Sin(angle)*range,cz+Math.Cos(angle)*range);var actual=WildSite(at);
        // Initial conditions describe a crop sown before the first visit. Its
        // historic sowing temperature is a seasonal prior; later work always
        // uses the actual weather, seed stock and saved depletion.
        WildPlantSite SowingSite(WildPlantSite s)=>new WildPlantSite(s.Terrain,s.Latitude,s.MeanTemperatureC,Math.Max(seed.CropFamily==2?18:seed.CropFamily==3?16:10,s.MeanTemperatureC),s.Moisture,s.Slope);
        var site=SowingSite(actual);double now=LivingClock.CalendarDay;CampObject selected=null;
        int desiredAge=70+(int)(HumanHash(house.NpcHousehold)%60);
        for(int i=0;i<27&&selected==null;i++)
        {
            int back=(desiredAge-i*14+378)%378;
            double day=Math.Floor(now)-back;if(day<0)break;
            pending.Reason=NeolithicAgriculture.PlantReason(seed,site,day,pending.Outline);if(pending.Reason.Length>0)continue;
            var temporary=new CampState{SimulatedSeconds=Camp.SimulatedSeconds};
            selected=NeolithicAgriculture.Plant(temporary,seed.Copy(),at,site,day,out _,pending.Outline);
        }
        bool suitable=selected!=null;
        if(suitable)
        {
            foreach(var corner in pending.Outline.Vertices)
            {var p=frame.Position(cx+Math.Sin(angle)*range+corner.X,cz+Math.Cos(angle)*range+corner.Z);pending.Reason=NeolithicAgriculture.PlantReason(seed,SowingSite(WildSite(p)),selected.Crops.PlantedCalendarDay,pending.Outline);if(pending.Reason.Length>0){suitable=false;break;}}
            double radius=Math.Sqrt(pending.Outline.Area)*.6;
            if(suitable)foreach(var c in Camp.Objects)
            {double other=c.Kind==CampKind.CropPatch?Math.Sqrt(c.Crops.Outline.Area)*.6:IsBlueprint(c)?Math.Sqrt(c.Blueprint.WidthM*c.Blueprint.WidthM+c.Blueprint.DepthM*c.Blueprint.DepthM)*.5:1;if(HumanDistance(c.Position,at)<radius+other+1){pending.Reason="Overlaps existing camp or planted ground";suitable=false;break;}}
        }
        if(!suitable){if(pending.Probe<24)initialNpcCrops.Enqueue(pending);else{npcInitialSeedPending.Remove(pending.Seed);if(Environment.GetCommandLineArgs().Contains("--worldgen-npc-check"))Debug.Log("NPC CROP SITE REJECTED "+house.Id+" / "+pending.Reason);}return;}
        double consumed=selected.Crops.Founder.MassKg;npcInitialSeedPending.Remove(pending.Seed);if(seed.MassKg+1e-8<consumed)return;
        if(seed.MassKg-consumed<1e-8)Inventory.Items.Remove(seed);else Foraging.Resize(seed,seed.MassKg-consumed);
        selected.Id="npc-crop-"+house.Id;selected.Crops.Founder.Id=selected.Id+"-sown-seed";selected.NpcGroup=house.NpcGroup;selected.NpcSite=house.NpcSite;selected.NpcHousehold=house.NpcHousehold;
        selected.ClearedWidthM=width;selected.ClearedDepthM=depth;NeolithicAgriculture.Advance(selected,now);Camp.Objects.Add(selected);StoreLivingCamp(group);campUpdateAt=0;inventoryNearbyAt=0;
    }
    bool PlanNpcCrops(HumanActor actor,NpcMaterialTask task,LivingGroup group)
    {
        if(!NpcCultivates(group)||actor.Resident.AgeYears<12||!actor.Belongings.Items.Any(p=>actor.Belongings.Carried(p)&&p.Kind==PossessionKind.DiggingStick&&ItemUseRules.Condition(p)>0))return false;
        var plots=Camp.Objects.Where(c=>c.Kind==CampKind.CropPatch&&c.NpcGroup==actor.GroupId&&c.NpcSite==group.Situation.Camp.Id&&c.NpcHousehold==actor.Resident.Household).ToArray();
        foreach(var c in plots.OrderBy(p=>HumanDistance(actor.Planet,p.Position)))
        {
            if(HumanDistance(actor.Planet,c.Position)>450||NpcMaterialClaimed(actor,0,c.Id))continue;
            NeolithicAgriculture.Advance(c,LivingClock.CalendarDay);
            bool harvest=NeolithicAgriculture.HarvestReason(c,LivingClock.CalendarDay,CurrentWeather.TemperatureC).Length==0;
            bool tend=NeolithicAgriculture.Growth(c)<1&&LivingClock.CalendarDay-c.Crops.LastTendedCalendarDay>=7;
            if(!harvest&&!tend)continue;
            task.CropPatch=c;task.TendCrop=!harvest;task.Point=c.Position;task.Needed=harvest?90:120;task.ClaimUntil=Time.unscaledTimeAsDouble+3;return true;
        }
        if(!group.Situation.PermanentBase&&!group.Situation.Camp.LongStay||plots.Any(c=>NeolithicAgriculture.Growth(c)<1||NeolithicAgriculture.AvailableHeadsKg(c)>.01))return false;
        var outline=plots.FirstOrDefault()?.Crops.Outline??NpcCropOutline(group,actor.Resident.Household);
        bool Enough(Possession p)=>NeolithicAgriculture.Viable(p)&&p.MassKg+1e-8>=NeolithicAgriculture.SeedMass(p,outline);
        var seeds=actor.Belongings.Items.FirstOrDefault(p=>actor.Belongings.Carried(p)&&Enough(p)&&!actor.Belongings.Crafts.Any(j=>PortableCrafting.Affects(j,p.Id)));
        if(seeds==null)
        {
            var reserve=Inventory.Items.FirstOrDefault(p=>NpcSeedReserve(p)&&p.OwnerGroup==actor.GroupId&&p.OwnerHousehold==actor.Resident.Household&&Enough(p)&&NpcCanUseWorldItem(actor,p)&&!NpcMaterialClaimed(actor,0,p.Id));
            if(reserve!=null){task.Loose=reserve;task.Point=NpcWorldItemPosition(reserve);task.Needed=2;task.ClaimUntil=Time.unscaledTimeAsDouble+3;return true;}
        }
        if(seeds==null)return false;
        var home=LivingHouse(actor)?.Position??group.Anchor;TerrainHandoff.Coordinates(frame,home,out double x,out double z);
        var spent=plots.FirstOrDefault();
        if(spent!=null&&CropSiteReason(seeds,spent.Position,outline,spent).Length==0)
        {task.CropPatch=spent;task.CropSeed=seeds;task.CropOutline=outline;task.Point=spent.Position;task.Needed=outline.Area*75;task.ClaimUntil=Time.unscaledTimeAsDouble+3;return true;}
        if(plots.Length>0)return false;
        for(int k=0;k<6;k++)
        {
            double angle=(HumanHash(actor.Resident.Household)%628)*.01+k*2.399963229728653,distance=HumanCampLayout.Radius(group.Residents,group.Situation.Camp,sourceWorld.Recipe.Seed)+Math.Sqrt(outline.Area)*(.8+k*.25);
            var at=frame.Position(x+Math.Sin(angle)*distance,z+Math.Cos(angle)*distance);
            if(CropSiteReason(seeds,at,outline).Length>0)continue;
            task.CropSeed=seeds;task.CropOutline=outline;task.Point=at;task.Needed=outline.Area*75;task.ClaimUntil=Time.unscaledTimeAsDouble+3;return true;
        }
        return false;
    }
    bool CompleteNpcCropWork(HumanActor actor,NpcMaterialTask task)
    {
        if(!livingGroups.TryGetValue(actor.GroupId,out var group))return false;
        if(task.CropSeed!=null)
        {
            var seed=task.CropSeed;var outline=task.CropOutline??SmallCropOutline();if(!actor.Belongings.Items.Contains(seed)||CropSiteReason(seed,task.Point,outline,task.CropPatch).Length>0)return false;
            var c=NeolithicAgriculture.Plant(Camp,seed,task.Point,WildSite(task.Point),LivingClock.CalendarDay,out _,outline);if(c==null)return false;
            c.NpcGroup=actor.GroupId;c.NpcSite=group.Situation.Camp.Id;c.NpcHousehold=actor.Resident.Household;c.ClearedWidthM=outline.Bounds.maxX-outline.Bounds.minX;c.ClearedDepthM=outline.Bounds.maxZ-outline.Bounds.minZ;
            if(task.CropPatch!=null){Camp.Objects.Remove(task.CropPatch);InvalidateCampVisual(task.CropPatch);}
            if(seed.MassKg<=0)actor.Belongings.Items.Remove(seed);
            NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Made,c.Id,"sowed the household's grain",PlayerRules.SolarDays);StoreLivingCamp(group);return false;
        }
        var plot=task.CropPatch;if(plot==null||!Camp.Objects.Contains(plot))return false;
        if(task.TendCrop){NeolithicAgriculture.Tend(plot,LivingClock.CalendarDay);InvalidateCampVisual(plot);return false;}
        bool carried=false;
        foreach(var item in NeolithicAgriculture.Harvest(plot,LivingClock.CalendarDay,CurrentWeather.TemperatureC,2))
        {
            if(item.Kind!=PossessionKind.Straw&&NpcCarryProduced(actor,item))carried=true;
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
            var input=stock.Items.FirstOrDefault(p=>stock.Carried(p)&&!NpcSeedReserve(p)&&(p.Kind==PossessionKind.GrainHeads||p.Kind==PossessionKind.CleanGrain||p.Kind==PossessionKind.PlantMeal));
            if(input==null)return false;
            // Seed is a physical reserve, not an inexhaustible seasonal grant.
            if(input.Kind==PossessionKind.CleanGrain&&input.PropaguleViable)
            {
                var house=LivingHouse(actor);string key="npc-grain-stock-"+(house?.Id??actor.Resident.Household.ToString())+"-seed";
                var reserve=Inventory.Find(key);double required=NeolithicAgriculture.SeedMass(input,NpcCropOutline(group,actor.Resident.Household))*1.05;
                double take=Math.Min(input.MassKg,Math.Max(0,required-(reserve?.MassKg??0)));
                if(take>1e-8)
                {
                    if(reserve==null){reserve=input.Copy();reserve.Id=key;Foraging.Resize(reserve,take);reserve.Place=PossessionPlace.Ground;reserve.ContainerId="";reserve.Position=home;reserve.OwnerPerson=0;reserve.OwnerGroup=actor.GroupId;reserve.OwnerHousehold=actor.Resident.Household;Inventory.Items.Add(reserve);}
                    else Foraging.Resize(reserve,reserve.MassKg+take);
                    if(input.MassKg-take<1e-8){stock.Items.Remove(input);return false;}Foraging.Resize(input,input.MassKg-take);
                }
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
