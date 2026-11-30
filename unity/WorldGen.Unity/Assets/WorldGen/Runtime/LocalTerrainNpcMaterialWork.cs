using System;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    sealed class NpcMaterialTask
    {
        public string Purpose="";public ScatterInstance Plant;public ForageProduct Product;public Possession Loose;
        public CampObject WildPatch;public Possession PlantPropagule;public bool TendWildPatch;
        public CampObject CropPatch;public Possession CropSeed;public BuildingFootprint CropOutline;public bool TendCrop,Sowing;
        public CampObject FishingWeir;public bool BindingCraft;
        public V Point;public bool Natural,Grass,Delivering;public double Work,SearchAt,Needed=30,ClaimUntil;
        public CampBlueprint Construction;public string ConstructionKey="";public CampObject WorkFire;public V WorkPoint;public double WorkPointUntil;public int Deliveries;public string[] LastDelivered=Array.Empty<string>();
    }
    readonly NpcMaterialAdmission npcMaterialAdmission=new NpcMaterialAdmission();int npcMaterialSearches,npcMaterialHarvests,npcMaterialFeeds,npcMaterialMeals,npcMaterialFlakes;
    double NpcWorkSeconds(float dt)=>dt*86400/(PlayerRules.Settings.RealMinutesPerDay*60);
    ForageProduct[] NpcPlantProducts(ScatterInstance p)
    {
        var flora=terrain.FloraRegion(walkingPatch.CommunityCell(p.Position));
        if(p.Kind==ScatterKind.GeneratedTree){foreach(var s in flora.Trees)if(s.MorphologyCode==(p.Variant&~7))return Foraging.Products(s);}
        else if(p.Kind==ScatterKind.MidPlant){foreach(var s in flora.MidPlants)if((s.MorphologyCode&~3)==(p.Variant&~3))return Foraging.Products(s,p.WidthM);}
        else if(IsSpecialist(p.Kind)){foreach(var s in flora.Specialists)if(s.MorphologyCode==p.Variant)return Foraging.Products(s);}
        return Array.Empty<ForageProduct>();
    }
    bool NpcProductReady(HumanActor actor,ScatterInstance plant,ForageProduct product)
    {
        TerrainMapViewport.Degrees(plant.Position,out double latitude,out _);
        if(product.Toxicity>.08||!product.Available(skyYear,latitude,CurrentWeather.TemperatureC))return false;
        if(product.Kind==PossessionKind.EdibleRoot&&!actor.Belongings.Items.Any(p=>actor.Belongings.Carried(p)&&p.Kind==PossessionKind.DiggingStick&&ItemUseRules.Condition(p)>0))return false;
        var record=Inventory.ToolResources.FirstOrDefault(r=>r.Id=="forage-"+plant.Id.ToString("x16")+"-"+product.Kind);
        return record==null||record.HarvestYear!=ForageYear||record.Harvests==0;
    }
    V NpcPlantWorkPoint(HumanActor actor,ScatterInstance plant)
    {
        if(plant.Kind!=ScatterKind.GeneratedTree)return plant.Position;
        // Tree products are reached from beside the actual trunk. A target at
        // its centre can sit inside a trunk wider than the pickup radius.
        double clearance=plant.WidthM*new TreeMorphology(plant.Variant).TrunkRadius+.75;
        double range=HumanDistance(plant.Position,actor.Planet);
        if(range>.01)return HumanLocalLife.Interpolate(plant.Position,actor.Planet,Math.Min(1,clearance/range));
        TerrainHandoff.Coordinates(frame,plant.Position,out double x,out double z);return frame.Position(x+clearance,z);
    }
    bool NpcMaterialClaimed(HumanActor actor,ulong natural,string loose=null)
    {
        double now=Time.unscaledTimeAsDouble;
        foreach(var other in livingPeople.Values)
        {
            var task=other.MaterialTask;if(other==actor||other.Health<=0||task==null||task.ClaimUntil<now)continue;
            if(loose!=null?task.Loose?.Id==loose||task.WildPatch?.Id==loose||task.CropPatch?.Id==loose||task.FishingWeir?.Id==loose:task.Natural&&task.Plant.Id==natural)return true;
        }
        return false;
    }
    bool NpcFindMaterial(HumanActor actor,NpcMaterialTask task,string purpose)
    {
        if(actor.SimulationAge<task.SearchAt||!npcMaterialAdmission.Try(actor.ResidentId,Time.frameCount,Time.unscaledTimeAsDouble))return false;
        npcMaterialSearches++;task.SearchAt=actor.SimulationAge+3+HumanHash(actor.ResidentId)%20*.1;
        task.Purpose=purpose;task.Natural=false;task.Grass=false;task.Loose=null;task.Product=null;task.WildPatch=null;task.PlantPropagule=null;task.FishingWeir=null;task.BindingCraft=false;task.Work=0;
        task.CropPatch=null;task.CropSeed=null;task.CropOutline=null;task.Sowing=false;
        var construction=purpose=="shelter"?task.Construction:null;var component=construction==null?null:CampBlueprints.Components(construction).FirstOrDefault(c=>c.Key==task.ConstructionKey);
        if(component?.Kind==CampPartKind.Binding&&StartNpcBindingCraft(actor,task))return true;
        // Gathering follows the same cutting prerequisite as actual supply.
        // Without a cutter, do not repeatedly collect overlong poles that the
        // worker cannot use and then abandon them while searching again.
        bool canCut=component!=null&&actor.Belongings.Items.Any(p=>actor.Belongings.Carried(p)&&(WoodCrafting.Cutter(p)||(PortableTechnology.Capabilities(p)&CraftCapability.Chop)!=0)&&ItemUseRules.Condition(p)>0);
        bool Match(Possession p)=>component!=null?(CampBlueprints.Suitable(construction,component,p)&&(component.Kg>0||p.HeightM<=component.LengthM+.1||canCut)||component.Kind==CampPartKind.Binding&&(p.Kind==PossessionKind.RawFibre||p.Kind==PossessionKind.PreparedFibre)):p.CampMaterial==0&&(purpose=="bedding"?p.Kind==PossessionKind.DryGrass||p.Kind==PossessionKind.LeafLitter||p.Kind==PossessionKind.ReedBundle:purpose=="food"?NpcFoodStock(p):purpose=="tinder"?CampRules.Tinder(p):purpose=="kit"?p.Kind==PossessionKind.HandDrillSet:purpose=="cutter"?WoodCrafting.Cutter(p):NpcMaterialUse.Fuel(p)&&!CampRules.Tinder(p));
        var community=livingGroups[actor.GroupId];bool wild=actor.CurrentActivity==HumanActivity.GatherFuel||actor.CurrentActivity==HumanActivity.GatherPlants;
        if(community.MaterialStockRadius<=0||community.MaterialStockSite!=community.Situation.Camp.Id)
        {community.MaterialStockSite=community.Situation.Camp.Id;community.MaterialStockRadius=HumanCampLayout.Radius(community.Residents,community.Situation.Camp,sourceWorld.Recipe.Seed)+5;}
        double campRadius=community.MaterialStockRadius;
        if(purpose=="food"&&(PlanNpcCrops(actor,task,community)||PlanNpcWildPlants(actor,task,community)))return true;
        var loose=Inventory.Items.Where(p=>Match(p)&&NpcCanUseWorldItem(actor,p)&&!NpcMaterialClaimed(actor,0,p.Id)&&(!wild||HumanDistance(NpcWorldItemPosition(p),community.Anchor)>campRadius)).OrderBy(p=>HumanDistance(actor.Planet,NpcWorldItemPosition(p))).FirstOrDefault();
        if(loose!=null){task.Loose=loose;task.Point=NpcWorldItemPosition(loose);task.Needed=5;task.ClaimUntil=Time.unscaledTimeAsDouble+3;return true;}
        if(purpose=="kit"||purpose=="cutter")return false;
        var here=new Vector3((float)(actor.Motor.X-originX),(float)(actor.Motor.Y-TerrainMotion.EyeHeightM),(float)(actor.Motor.Z-originZ));
        if(purpose=="tinder"||purpose=="bedding")
        {
            var ground=walkingPatch.Sample(actor.Planet);var used=ToolResource("grass-"+GroundWorkKey(actor.Planet));
            if(CampGrassAvailable(here,ground,true)&&(used.HarvestYear!=ForageYear||used.Harvests<3)){task.Grass=true;task.Point=actor.Planet;task.Needed=40;return true;}
            for(int k=0;k<8;k++)
            {
                double angle=HumanHash(actor.ResidentId)%628*.01+(k%4)*Math.PI/2,range=k<4?8:16,x=actor.Motor.X+Math.Cos(angle)*range,z=actor.Motor.Z+Math.Sin(angle)*range;var point=frame.Position(x,z);var sample=walkingPatch.Sample(point);var record=ToolResource("grass-"+GroundWorkKey(point));
                if((record.HarvestYear!=ForageYear||record.Harvests<3)&&CampGrassAvailable(new Vector3((float)(x-originX),(float)CampFloor(x,z),(float)(z-originZ)),sample,true)){task.Grass=true;task.Point=point;task.Needed=40;return true;}
            }
        }
        double best=47*47;int considered=0;
        foreach(var chunk in scatterChunks.Values)
        {
            if(chunk.Roots==null||chunk.AllBounds.SqrDistance(here)>best)continue;
            foreach(var group in chunk.Groups)
            {
                if(group.Bounds.SqrDistance(here)>best)continue;
                foreach(int i in group.Indices)
                {
                    var plant=chunk.Source.Instances[i];double distance=(chunk.Roots[i]-here).sqrMagnitude;if(distance>=best||CollectedRock(plant)||CampClearedPlant(plant))continue;
                    if(component?.Kind==CampPartKind.Stonework&&(plant.Kind==ScatterKind.Stone||plant.Kind==ScatterKind.Boulder)&&!NpcMaterialClaimed(actor,plant.Id))
                    {
                        var stone=RockPossession(plant);
                        if(stone.MassKg<=24&&Match(stone)){task.Plant=plant;task.Product=null;task.Point=plant.Position;task.Natural=true;task.Needed=8;best=distance;}
                        continue;
                    }
                    if(purpose=="fuel"||component!=null&&component.Kg==0)
                    {
                        if(component!=null&&(PermanentDwellings.Design(construction.Design)||construction.Design==CampDesign.LivestockPen)&&plant.Kind==ScatterKind.GeneratedTree&&canCut&&!NpcMaterialClaimed(actor,plant.Id))
                        {
                            var pole=PermanentDwellings.SaplingPole(plant,component);
                            if(pole!=null&&pole.MassKg<=24&&Match(pole)){task.Plant=plant;task.Product=null;task.Point=NpcPlantWorkPoint(actor,plant);task.Natural=true;task.Needed=actor.Belongings.Items.Any(p=>actor.Belongings.Carried(p)&&(PortableTechnology.Capabilities(p)&CraftCapability.Chop)!=0)?900:5400;best=distance;}
                            continue;
                        }
                        if(plant.Kind!=ScatterKind.Branch||NpcMaterialClaimed(actor,plant.Id))continue;var branch=RockPossession(plant);if(component!=null?!Match(branch):branch.MassKg>4||branch.MassKg<.025)continue;
                        task.Plant=plant;task.Product=null;task.Point=plant.Position;task.Natural=true;task.Needed=8;best=distance;continue;
                    }
                    if(plant.Kind!=ScatterKind.GeneratedTree&&plant.Kind!=ScatterKind.MidPlant&&!IsSpecialist(plant.Kind))continue;
                    if(++considered>128)break;
                    bool ProductKind(ForageProduct p)=>component!=null?component.Kind==CampPartKind.Binding?p.Kind==PossessionKind.RawFibre:component.Kind==CampPartKind.Floor?(p.Kind==PossessionKind.DryGrass||p.Kind==PossessionKind.ReedBundle):component.Kind==CampPartKind.Reedwork?p.Kind==PossessionKind.ReedBundle:(component.Kind==CampPartKind.Cover||component.Kind==CampPartKind.Wall)&&(construction.Cover==CampCover.Bark?p.Kind==PossessionKind.BarkSheet:construction.Cover==CampCover.Reed?p.Kind==PossessionKind.ReedBundle:construction.Cover==CampCover.Brush&&(p.Kind==PossessionKind.DryGrass||p.Kind==PossessionKind.LeafLitter||p.Kind==PossessionKind.ReedBundle)):purpose=="bedding"?(p.Kind==PossessionKind.DryGrass||p.Kind==PossessionKind.LeafLitter||p.Kind==PossessionKind.ReedBundle):purpose=="food"?p.KcalPerKg>0:NpcMaterialUse.Tinder(p.Kind);
                    var product=NpcPlantProducts(plant).FirstOrDefault(p=>ProductKind(p)&&NpcProductReady(actor,plant,p));
                    if(product==null)continue;
                    task.Plant=plant;task.Product=product;task.Point=NpcPlantWorkPoint(actor,plant);task.Natural=true;task.Needed=product.Kind==PossessionKind.EdibleRoot?120:35;best=distance;
                }
            }
        }
        if(task.Natural){task.ClaimUntil=Time.unscaledTimeAsDouble+3;return true;}
        if(purpose=="tinder"||purpose=="bedding"||component?.Kind==CampPartKind.Floor||(component?.Kind==CampPartKind.Cover||component?.Kind==CampPartKind.Wall)&&construction.Cover==CampCover.Brush)
        {
            var sample=walkingPatch.Sample(actor.Planet);var record=ToolResource("grass-"+GroundWorkKey(actor.Planet));
            if(CampGrassAvailable(here,sample,true)&&(record.HarvestYear!=ForageYear||record.Harvests<3)){task.Grass=true;task.Point=actor.Planet;task.Needed=40;return true;}
            if(component!=null||purpose=="bedding")for(int k=0;k<6;k++)
            {
                double angle=(HumanHash(actor.ResidentId)%628)*.01+k*Math.PI/3,x=actor.Motor.X+Math.Cos(angle)*18,z=actor.Motor.Z+Math.Sin(angle)*18;var point=frame.Position(x,z);var ground=walkingPatch.Sample(point);var used=ToolResource("grass-"+GroundWorkKey(point));
                var local=new Vector3((float)(x-originX),(float)(CampFloor(x,z)),(float)(z-originZ));
                if((used.HarvestYear!=ForageYear||used.Harvests<3)&&CampGrassAvailable(local,ground,true)){task.Grass=true;task.Point=point;task.Needed=40;return true;}
            }
        }
        return false;
    }
    bool NpcHasMaterialTarget(NpcMaterialTask task)=>task.Loose!=null||task.Natural||task.Grass||task.WildPatch!=null||task.PlantPropagule!=null||task.CropPatch!=null||task.CropSeed!=null||task.BindingCraft;
    bool NpcCarryProduced(HumanActor actor,Possession item,NpcDeedKind deed=NpcDeedKind.Gathered)
    {
        var stock=actor.Belongings;stock.Items.Add(item);
        if(!NpcBelongings.Pack(stock,item)&&!stock.Hold(item.Id,out _))
        {stock.Items.Remove(item);NpcBelongings.Equip(stock,Array.Empty<Possession>(),actor.Planet);PublishNpcGroundGoods(actor);stock.Items.Add(item);stock.Hold(item.Id,out _);}
        item.Position=actor.Planet;item.OwnerPerson=0;item.OwnerGroup=actor.GroupId;item.OwnerHousehold=0;item.OwnerName=livingGroups[actor.GroupId].Residents.Name;
        if(Foraging.Food(item)&&EffectiveNpcCulture(livingGroups[actor.GroupId]).FoodSharing<=.65)item.OwnerHousehold=actor.Resident.Household;
        if(item.NaturalId!=0)
        {if(!stock.CollectedNatural.Contains(item.NaturalId))stock.CollectedNatural.Add(item.NaturalId);if(inventoryCollected.Add(item.NaturalId)){if(!Inventory.CollectedNatural.Contains(item.NaturalId))Inventory.CollectedNatural.Add(item.NaturalId);QueueNaturalScatterRemoval(item.NaturalId);}}
        NpcMemoryFor(actor.ResidentId).Did(deed,item.Id,item.Name,PlayerRules.SolarDays);PublishNpcGroundGoods(actor);return true;
    }
    void NpcGatherMaterial(HumanActor actor,NpcMaterialTask task,float dt,ref V target)
    {
        if(task.BindingCraft){AdvanceNpcBindingCraft(actor,task,dt,ref target);return;}
        // An interrupted worker releases its claim after three real seconds.
        // A live worker refreshes it while walking/working, and abandons a
        // single item immediately if another actor has already collected it.
        if(task.Loose!=null&&!Inventory.Items.Contains(task.Loose)||task.Natural&&task.Product==null&&(CollectedRock(task.Plant)||NpcMaterialClaimed(actor,task.Plant.Id)))
        {task.Loose=null;task.Natural=task.Grass=false;task.Product=null;task.CropPatch=null;task.CropSeed=null;task.CropOutline=null;task.Sowing=false;task.Work=0;task.SearchAt=task.ClaimUntil=0;target=actor.Planet;return;}
        task.ClaimUntil=Time.unscaledTimeAsDouble+3;
        target=task.Point;actor.TaskDetail=task.Sowing?(task.Loose!=null?"going to collect a small seed parcel":task.CropSeed!=null?"carrying seed to the household field":"preparing and sowing the household field"):task.CropSeed!=null?"carrying grain seed to the household plot":task.CropPatch!=null?task.TendCrop?"going to weed the household grain":"going to cut ripe cereal heads":task.PlantPropagule!=null?"carrying gathered propagules to planting pockets":task.WildPatch!=null?task.TendWildPatch?"going to tend the household's wild stand":"going to gather the household's wild plants":"going to gather "+(task.Purpose=="food"?"a known local food":task.Purpose=="tinder"?"fine fire material":task.Purpose=="kit"?"the fire-making kit":"fallen wood");actor.TaskWaiting=true;
        if(HumanDistance(actor.Planet,task.Point)>(task.Sowing&&task.Loose==null?.55:1.7))return;
        actor.TaskDetail=task.Sowing?(task.Loose!=null?"going to collect a small seed parcel":task.CropSeed!=null?"carrying seed to the household field":"preparing and sowing the household field"):task.CropSeed!=null?"sowing real grain seed in planting pockets":task.CropPatch!=null?task.TendCrop?"weeding the grain stand":"harvesting actual grain heads and straw":task.PlantPropagule!=null?"planting actual gathered roots or berry seeds":task.WildPatch!=null?task.TendWildPatch?"tending small wild planting pockets":"gathering the tended wild stand":"gathering "+(task.Loose?.Name??task.Product?.Species??(task.Grass?"dry grass":"fallen wood"));actor.TaskWaiting=false;if(task.Natural&&task.Product==null&&task.Plant.Kind==ScatterKind.GeneratedTree)actor.TaskDetail="cutting and trimming a small tree for structural timber";if(task.Sowing)AdvanceNpcSowingWork(actor,task,dt);else task.Work+=NpcWorkSeconds(dt);if(task.Work<task.Needed)return;
        bool gathered=false;
        if(task.CropSeed!=null||task.CropPatch!=null)gathered=CompleteNpcCropWork(actor,task);
        else if(task.PlantPropagule!=null||task.WildPatch!=null)gathered=CompleteNpcWildPlantWork(actor,task);
        else if(task.Loose!=null&&Inventory.Items.Contains(task.Loose))
        {
            gathered=AcquireNpcItem(actor,task.Loose);
            if(!gathered&&NpcCanUseWorldItem(actor,task.Loose)){NpcBelongings.Equip(actor.Belongings,Array.Empty<Possession>(),actor.Planet);PublishNpcGroundGoods(actor);gathered=AcquireNpcItem(actor,task.Loose);}
        }
        else if(task.Natural)
        {
            if(task.Product==null)
            {
                if(!CollectedRock(task.Plant)&&task.Plant.Kind==ScatterKind.GeneratedTree&&task.Construction!=null)
                {
                    var part=CampBlueprints.Components(task.Construction).FirstOrDefault(p=>p.Key==task.ConstructionKey);var pole=part==null?null:PermanentDwellings.SaplingPole(task.Plant,part);
                    var tool=actor.Belongings.Items.FirstOrDefault(p=>actor.Belongings.Carried(p)&&(WoodCrafting.Cutter(p)||(PortableTechnology.Capabilities(p)&CraftCapability.Chop)!=0)&&ItemUseRules.Condition(p)>0);
                    if(pole!=null&&tool!=null){tool.UseDamage=Math.Min(1,tool.UseDamage+.012);gathered=NpcCarryProduced(actor,pole);if(gathered){RememberFelledTree(task.Plant.Id);canopySourceRevision++;nextCanopyBuild=0;solidRefreshAt=0;}}
                }
                else if(!CollectedRock(task.Plant))gathered=NpcCarryProduced(actor,RockPossession(task.Plant));
            }
            else if(!CollectedRock(task.Plant)&&NpcProductReady(actor,task.Plant,task.Product))
            {
                gathered=NpcCarryProduced(actor,Foraging.Gather(task.Product,actor.Planet));
                if(gathered){var record=ToolResource("forage-"+task.Plant.Id.ToString("x16")+"-"+task.Product.Kind);record.HarvestYear=ForageYear;record.Harvests=1;if(task.Plant.Kind==ScatterKind.Fungus&&inventoryCollected.Add(task.Plant.Id)){Inventory.CollectedNatural.Add(task.Plant.Id);QueueNaturalScatterRemoval(task.Plant.Id);}}
            }
        }
        else if(task.Grass)
        {
            var record=ToolResource("grass-"+GroundWorkKey(task.Point));if(record.HarvestYear!=ForageYear){record.HarvestYear=ForageYear;record.Harvests=0;}
            if(record.Harvests<3&&CampGrassAvailable(actor.Root.transform.localPosition,walkingPatch.Sample(task.Point),true))
            {gathered=NpcCarryProduced(actor,PortableTechnology.Create(PossessionKind.DryGrass,actor.Planet));if(gathered)record.Harvests++;}
        }
        if(gathered){if(task.Loose!=null)NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Gathered,task.Loose.Id,task.Loose.Name,PlayerRules.SolarDays);npcMaterialHarvests++;if(task.Purpose=="fuel"||task.Purpose=="food"&&actor.Belongings.Items.Where(p=>actor.Belongings.Carried(p)&&NpcFoodStock(p)).Sum(p=>p.MassKg)>=.4)task.Delivering=true;}
        task.Loose=null;task.Natural=task.Grass=false;task.Product=null;task.WildPatch=null;task.PlantPropagule=null;task.Work=0;task.ClaimUntil=0;task.SearchAt=actor.SimulationAge+(gathered?1:3);inventoryNearbyAt=0;
        task.CropPatch=null;task.CropSeed=null;task.CropOutline=null;task.Sowing=false;
    }
    bool PrepareNpcMaterialTask(HumanActor actor,LivingGroup group,HumanActivitySample routine,float dt,ref V target)
    {
        if(dt<=0||actor.Resident.AgeYears<7)return false;
        actor.MaterialTask??=new NpcMaterialTask();
        if(routine.Role=="Smithing")return false;
        if(TryNpcLivestockCare(actor,group,routine,dt,ref target)||TryNpcGrainWork(actor,group,routine,dt,ref target))return true;
        if(routine.Activity!=HumanActivity.GatherFuel&&routine.Activity!=HumanActivity.GatherPlants&&!(routine.Activity==HumanActivity.TendFire&&group.TenderDuty?.Person==actor.ResidentId))return false;
        return AdvanceNpcMaterialTask(actor,group,routine,dt,ref target);
    }
    bool AdvanceNpcMaterialTask(HumanActor actor,LivingGroup group,HumanActivitySample routine,float dt,ref V target)
    {
        var task=actor.MaterialTask;string purpose=routine.Activity==HumanActivity.GatherFuel?"fuel":routine.Activity==HumanActivity.GatherPlants?"food":"";
        if(routine.Activity==HumanActivity.TendFire&&group.TenderDuty?.Person==actor.ResidentId)
        {
            var fire=group.TendedFire;if(fire==null)return false;
            bool needsTinder=!fire.Burning&&fire.Materials.Where(CampRules.Tinder).Sum(p=>p.MassKg)<.025;
            bool needsFine=!fire.Burning&&fire.EmberSeconds<=0&&fire.Materials.Where(CampRules.Kindling).Sum(p=>p.MassKg)<.1;
            purpose=needsTinder?"tinder":needsFine?"kindling":fire.FuelKg<1.4?"fuel":!fire.Burning&&!NpcMaterialUse.HasIgnitionKit(actor.Belongings)?"kit":"";
            if(purpose=="kindling"&&NpcSplitKindling(actor,dt)){target=actor.Planet;return true;}
            if(purpose=="kindling"&&actor.Belongings.Items.Any(p=>actor.Belongings.Carried(p)&&p.Kind==PossessionKind.Branch&&p.WidthM>.025&&p.WidthM<=.06)&&!actor.Belongings.Items.Any(p=>actor.Belongings.Carried(p)&&WoodCrafting.Cutter(p)))purpose="cutter";
            bool Match(Possession p)=>p.CampMaterial==0&&(purpose=="cutter"?WoodCrafting.Cutter(p):purpose=="tinder"?CampRules.Tinder(p):purpose=="kindling"?CampRules.Kindling(p)&&NpcMaterialUse.Fuel(p):purpose=="fuel"?NpcMaterialUse.Fuel(p)&&!CampRules.Tinder(p):false);
            var material=actor.Belongings.Items.FirstOrDefault(p=>actor.Belongings.Carried(p)&&Match(p));
            if(material!=null)
            {
                target=NpcFireWorkPoint(actor,fire);actor.TaskDetail="carrying "+material.Name+" to the hearth";actor.TaskWaiting=false;
                if(HumanDistance(actor.Planet,fire.Position)<2.2)
                {task.Work+=NpcWorkSeconds(dt);if(task.Work>15&&NpcMaterialUse.Feed(actor.Belongings,fire,material)){npcMaterialFeeds++;NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.FedFire,fire.Id,material.Name,PlayerRules.SolarDays);task.Work=0;InvalidateCampVisual(fire);}}
                return true;
            }
            if(purpose.Length==0)
            {
                target=NpcFireWorkPoint(actor,fire);actor.TaskWaiting=false;actor.TaskDetail=fire.Burning?"checking the hearth":"working the fire drill";
                if(HumanDistance(actor.Planet,target)<.55)
                {
                    if(!fire.Burning&&NpcMaterialUse.HasIgnitionKit(actor.Belongings)&&group.BandHas(9)&&CampRules.IgniteReason(fire,true).Length==0)
                    {task.Work+=NpcWorkSeconds(dt);if(task.Work>=150){CampRules.Ignite(fire,true);if(fire.Burning)NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.LitFire,fire.Id,"the hearth",PlayerRules.SolarDays);InvalidateCampVisual(fire);}}
                    if(fire.Burning&&fire.FuelKg>=1.3){group.TenderDuty=null;group.NextTend=Time.unscaledTimeAsDouble+10;task.Work=0;}
                }
                return true;
            }
            if(purpose=="kindling")purpose="fuel";
        }
        if(purpose.Length==0)return false;
        if(routine.Activity==HumanActivity.GatherFuel||routine.Activity==HumanActivity.GatherPlants)
        {
            if(actor.Belongings.Items.Any(p=>actor.Belongings.Carried(p)&&NpcMaterialUse.Fuel(p)&&!CampRules.Tinder(p))&&routine.Activity==HumanActivity.GatherFuel)task.Delivering=true;
            if(actor.Belongings.Items.Where(p=>actor.Belongings.Carried(p)&&NpcFoodStock(p)).Sum(p=>p.MassKg)>=.4&&routine.Activity==HumanActivity.GatherPlants)task.Delivering=true;
            if(task.Delivering)
            {
                target=LivingHouse(actor)?.Position??group.Anchor;actor.TaskWaiting=false;actor.TaskDetail="bringing gathered materials back to the household";
                if(HumanDistance(actor.Planet,target)<2)
                {
                    var delivered=actor.Belongings.Items.Where(p=>actor.Belongings.Carried(p)&&(purpose=="food"?NpcFoodStock(p):NpcMaterialUse.Fuel(p))).ToArray();
                    foreach(var item in delivered)
                    {item.Place=PossessionPlace.Ground;item.ContainerId="";item.Position=actor.Planet;item.GroundRotation=new V(90,0,0);item.GroundOffsetM=.04;NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Delivered,item.Id,item.Name,PlayerRules.SolarDays);}
                    if(delivered.Length>0){task.Deliveries++;task.LastDelivered=delivered.Select(p=>p.Id).ToArray();}PublishNpcGroundGoods(actor);task.Delivering=false;task.SearchAt=actor.SimulationAge+2;
                }
                return true;
            }
        }
        if(routine.Activity==HumanActivity.GatherPlants&&TryNpcWeirCatch(actor,group,dt,ref target))return true;
        if(task.Purpose!=purpose){task.Purpose=purpose;task.Loose=null;task.Natural=task.Grass=false;task.WildPatch=null;task.PlantPropagule=null;task.CropPatch=null;task.CropSeed=null;task.CropOutline=null;task.Sowing=false;task.FishingWeir=null;task.BindingCraft=false;task.SearchAt=0;task.Work=0;}
        if(!NpcHasMaterialTarget(task)&&!NpcFindMaterial(actor,task,purpose)){actor.TaskWaiting=true;actor.TaskDetail="looking for reachable "+purpose+"; none gathered yet";return true;}
        if(NpcHasMaterialTarget(task))NpcGatherMaterial(actor,task,dt,ref target);return true;
    }
    bool NpcSplitKindling(HumanActor actor,float dt)
    {
        var stock=actor.Belongings;var branch=stock.Items.FirstOrDefault(p=>stock.Carried(p)&&p.CampMaterial==0&&p.Kind==PossessionKind.Branch&&p.WidthM<=.06&&p.WidthM>.025);if(branch==null)return false;
        var job=stock.Crafts.FirstOrDefault(j=>j.RecipeId=="split-kindling");
        if(job==null||!job.Running){if(!PortableCrafting.Plan(stock,stock.Items.Where(stock.Carried),PortableCrafting.Recipe("split-kindling"),branch.Id,out var plan,out _))return false;job=PortableCrafting.Start(stock,plan);}
        actor.TaskDetail="splitting actual wood into thin kindling";actor.TaskWaiting=false;
        var result=StoneCrafting.Advance(stock,job,dt,PlayerRules.Settings);
        if(result!=null&&result.Place==PossessionPlace.Ground){stock.Items.Remove(result);NpcCarryProduced(actor,result,NpcDeedKind.Made);}return true;
    }
    V NpcFireWorkPoint(HumanActor actor,CampObject fire)
    {
        var task=actor.MaterialTask; if(task.WorkFire==fire&&actor.SimulationAge<task.WorkPointUntil)return task.WorkPoint;
        TerrainHandoff.Coordinates(frame,fire.Position,out double x,out double z);double ground=CampFloor(x,z);
        bool Clear(V point)
        {
            TerrainHandoff.Coordinates(frame,point,out double px,out double pz);
            foreach(var shelter in Camp.Objects)
            {
                if(shelter.Blueprint==null||HumanDistance(shelter.Position,point)>12)continue;
                TerrainHandoff.Coordinates(frame,shelter.Position,out double sx,out double sz);double a=shelter.Heading*Math.PI/180,dx=px-sx,dz=pz-sz,lx=dx*Math.Cos(a)-dz*Math.Sin(a),lz=dx*Math.Sin(a)+dz*Math.Cos(a);
                if(Math.Abs(lx)<shelter.Blueprint.WidthM*.5+.35&&Math.Abs(lz)<shelter.Blueprint.DepthM*.5+.35)return false;
            }
            double floor=CampFloor(px,pz);if(double.IsNaN(floor)||Math.Abs(floor-ground)>.6||walkingPatch.Sample(point).Underwater)return false;
            return !Physics.CheckSphere(transform.TransformPoint(new Vector3((float)(px-originX),(float)floor+.65f,(float)(pz-originZ))),.28f,1<<ScatterSolidLayer,QueryTriggerInteraction.Ignore);
        }
        task.WorkPointUntil=actor.SimulationAge+6;
        if(task.WorkFire==fire&&Clear(task.WorkPoint))return task.WorkPoint;
        task.WorkFire=fire;TerrainHandoff.Coordinates(frame,actor.Planet,out double ax,out double az);double angle=Math.Atan2(ax-x,az-z);
        for(int radius=0;radius<2;radius++)for(int k=0;k<8;k++)
        {double a=angle+(k==0?0:(k%2==1?1:-1)*((k+1)/2)*Math.PI/4),r=radius==0?1.3:1.75;var point=frame.Position(x+Math.Sin(a)*r,z+Math.Cos(a)*r);if(Clear(point))return task.WorkPoint=point;}
        return task.WorkPoint=frame.Position(x+Math.Sin(angle)*1.3,z+Math.Cos(angle)*1.3);
    }
    void AdvanceNpcMaterialUse(HumanActor actor,LivingGroup group,HumanActivitySample routine,float dt,V target)
    {
        if(dt<=0||actor.TaskWaiting||HumanDistance(actor.Planet,target)>1.8||actor.Threat!=null)return;
        var record=NpcPersonRecord(actor);
        if(routine.Activity!=HumanActivity.PrepareFood&&routine.Activity!=HumanActivity.FetchWater&&routine.Activity!=HumanActivity.Craft)return;
        WorkNpcMaterialUse(actor,group,routine,dt,target,record);
    }
    void WorkNpcMaterialUse(HumanActor actor,LivingGroup group,HumanActivitySample routine,float dt,V target,HumanPersonMemory record)
    {
        var stock=actor.Belongings;
        if(routine.Activity==HumanActivity.PrepareFood&&PlayerRules.SolarDays<record.NextMealSolarDay){actor.TaskWaiting=true;actor.TaskDetail="resting after the last meal";return;}
        if(routine.Activity==HumanActivity.PrepareFood&&PlayerRules.SolarDays>=record.NextMealSolarDay)
        {
            var food=stock.Items.FirstOrDefault(p=>stock.Carried(p)&&Foraging.Food(p)&&!NpcSeedReserve(p));if(food==null)return;
            actor.NpcWorkDone+=NpcWorkSeconds(dt);if(actor.NpcWorkDone<90)return;actor.NpcWorkDone=0;
            record.Nutrition??=new PlayerSurvival();double mass=NpcMaterialUse.Eat(stock,record.Nutrition,food);
            if(mass>0){npcMaterialMeals++;NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Ate,food.Id,food.Name,PlayerRules.SolarDays);record.NextMealSolarDay=PlayerRules.SolarDays+(2+HumanHash(actor.ResidentId)%30*.1)/24;actor.TaskDetail="ate an actual portion of "+food.Name;}
        }
        if(routine.Activity==HumanActivity.FetchWater&&group.Resources?.HasWater==true&&HumanDistance(actor.Planet,group.Resources.Water)<2.5)
        {
            actor.NpcWorkDone+=NpcWorkSeconds(dt);
            if(actor.NpcWorkDone>=30)
            {
                var waterPoint=group.Resources.Water;var sample=walkingPatch.Sample(waterPoint);var quality=PlayerWaterQuality(sample,waterPoint);
                if(quality.Kind==LocalWaterKind.None||!quality.Fresh){actor.TaskDetail="looking for fresh water";actor.NpcWorkDone=0;return;}
                record.Nutrition??=new PlayerSurvival();double draw=Rng.Value(sourceWorld.Recipe.Seed,"npc-water-exposure",unchecked((int)actor.ResidentId+record.Nutrition.WaterExposureSequence));
                WaterDrinking.Drink(record.Nutrition,quality,.35,draw,GameMode.Survival);
                PaleolithicWater.FillCarried(stock,quality);var vessel=stock.Items.FirstOrDefault(p=>PaleolithicWater.Vessel(p)&&stock.Carried(p));
                NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Drank,"water","fresh water at the local source",PlayerRules.SolarDays);actor.NpcWorkDone=-600;
                actor.TaskDetail=vessel?.WaterLitres>0?"drank and filled "+vessel.Name.ToLowerInvariant():"drinking at the actual water source";
            }
        }
        if(routine.Activity!=HumanActivity.Craft)return;
        if(routine.Role=="Smithing"){WorkNpcSmithy(actor,group,dt,target);return;}
        if(NpcBelongings.Spinner(actor.Resident,group.Residents))
        {
            var fibre=stock.Items.FirstOrDefault(p=>p.Kind==PossessionKind.PreparedFibre&&stock.Carried(p));if(fibre==null)return;
            var spinning=stock.Crafts.FirstOrDefault(j=>j.RecipeId=="later-spin-plant"&&j.WorkpieceId==fibre.Id);
            if(spinning==null&&PortableCrafting.Plan(stock,stock.Items.Where(stock.Carried),PortableCrafting.Recipe("later-spin-plant"),fibre.Id,out var plan,out _))spinning=PortableCrafting.Start(stock,plan);
            if(spinning==null){actor.TaskWaiting=true;actor.TaskDetail="needs usable prepared fibre and a spindle";return;}
            var yarn=PortableCrafting.Advance(stock,spinning,dt,PlayerRules.Settings);
            if(yarn!=null){NpcOwnership.Assign(yarn,actor.Resident,actor.GroupId);yarn.Position=actor.Planet;NpcBelongings.Pack(stock,yarn);PublishNpcGroundGoods(actor);NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Made,yarn.Id,yarn.Name,PlayerRules.SolarDays);actor.TaskDetail="finished spinning the actual fibre into plant yarn";}
            return;
        }
        if(stock.Items.Count(p=>p.Kind==PossessionKind.StoneFlake)>=3){actor.TaskDetail="finished the needed cutting flakes";return;}
        var stones=NpcBelongings.ForTask(stock,"WorkKnapping");if(stones.Length!=2)return;
        var job=stock.Crafts.FirstOrDefault(j=>j.Action==ItemCraftAction.Flake)??StoneCrafting.Start(stock,stones[0].Id,stones[1].Id,out _);if(job==null)return;
        var flake=StoneCrafting.Advance(stock,job,dt,PlayerRules.Settings);
        if(flake!=null){NpcOwnership.Assign(flake,actor.Resident,actor.GroupId);flake.Position=actor.Planet;NpcBelongings.Pack(stock,flake);PublishNpcGroundGoods(actor);npcMaterialFlakes++;NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Made,flake.Id,flake.Name,PlayerRules.SolarDays);actor.TaskDetail="struck a real cutting flake from the core";}
    }
}
