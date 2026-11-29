using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    static bool NpcSeedReserve(Possession p)=>p?.Id?.StartsWith("npc-sowing-",StringComparison.Ordinal)==true||p?.Id?.StartsWith("npc-grain-stock-",StringComparison.Ordinal)==true&&p.Id.EndsWith("-seed",StringComparison.Ordinal);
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
    sealed class InitialNpcCrop { public LivingGroup Group;public CampObject House;public string Seed;public BuildingFootprint Outline;public int Probe;public bool ClearedHistory;public string Reason=""; }
    readonly Queue<InitialNpcCrop> initialNpcCrops=new Queue<InitialNpcCrop>();
    readonly HashSet<string> npcInitialSeedPending=new HashSet<string>();
    static bool NpcCultivates(LivingGroup group)=>group.Residents?.RoutineTechniques?.Length>ForagerDevelopment.Cultivation&&group.Residents.RoutineTechniques[ForagerDevelopment.Cultivation];
    static bool NpcNeedsFarmAccess(LivingGroup group)=>!group.TraceOnly&&group.Situation.Band.People<=600&&group.Situation.PermanentBase&&NpcCultivates(group)&&group.Residents.Members.Length>0;
    BuildingFootprint NpcCropOutline(LivingGroup group,long household)
    {
        double people=group.Residents.Members.Where(p=>p.Household==household).Sum(p=>p.AgeYears<3?.15:p.AgeYears<13?.6:1);
        double area=D.Clamp(people*1500*Math.Max(.08,group.Residents.CultivationShare),180,2400),width=Math.Round(Math.Sqrt(area)*.94);
        return BuildingFootprint.RoundedRectangle(width,Math.Round(area/width),1.5,2);
    }
    WildPlantSite NpcSowingSite(WildPlantSite actual,Possession seed,bool clearedHistory=false)
    {
        var terrain=actual.Terrain;if(clearedHistory)terrain.Forest.Coverage=0;
        return new WildPlantSite(terrain,actual.Latitude,actual.MeanTemperatureC,Math.Max(seed.CropFamily==2?18:seed.CropFamily==3?16:10,actual.MeanTemperatureC),actual.Moisture,actual.Slope);
    }
    bool ClearedNpcCropGround(V position)
    {
        TerrainHandoff.Coordinates(frame,position,out double x,out double z);
        foreach(var field in Camp.Objects)
        {
            if(field.Kind!=CampKind.CropPatch||field.Crops==null||field.NpcGroup==0||field.ClearedWidthM<=0||field.ClearedDepthM<=0||!field.Id.StartsWith("npc-crop-",StringComparison.Ordinal))continue;
            TerrainHandoff.Coordinates(frame,field.Position,out double cx,out double cz);double a=field.Heading*Math.PI/180,dx=x-cx,dz=z-cz;
            var local=new V(dx*Math.Cos(a)-dz*Math.Sin(a),0,dx*Math.Sin(a)+dz*Math.Cos(a));
            // Planetary direction quantisation moves reconstructed corners by
            // millimetres; the cleared field includes its closed boundary.
            if(field.Crops.Outline.Contains(local.X,local.Z)||(field.Crops.Outline.ClosestBoundaryPoint(local)-local).Length<=.02)return true;
        }
        return false;
    }
    bool NpcFieldSurveyContains(LivingGroup group,V at,BuildingFootprint outline,double margin=32)
    {
        if(group.SiteSurvey==null)return false;
        TerrainHandoff.Coordinates(frame,at,out double x,out double z);
        foreach(var corner in outline.Vertices)if(HumanDistance(group.Situation.Camp.Position,frame.Position(x+corner.X,z+corner.Z))+margin>group.SiteSurvey.Radius)return false;
        return true;
    }
    List<ScatterInstance> NpcHistoricalFieldTrees(LivingGroup group,V at,BuildingFootprint outline)
    {
        var trees=new List<ScatterInstance>();TerrainHandoff.Coordinates(frame,at,out double cx,out double cz);
        foreach(var tree in group.SiteSurvey.Solids)
        {
            if(!SolidTree(tree.Kind))continue;TerrainHandoff.Coordinates(frame,tree.Position,out double x,out double z);var local=new V(x-cx,0,z-cz);
            double crown=tree.WidthM*.5+1;
            if(outline.Contains(local.X,local.Z)||(outline.ClosestBoundaryPoint(local)-local).Length<=crown)trees.Add(tree);
        }
        return trees;
    }
    bool CommitNpcHistoricalField(LivingGroup group,CampObject field)
    {
        if(!NpcFieldSurveyContains(group,field.Position,field.Crops.Outline))return false;
        var trees=NpcHistoricalFieldTrees(group,field.Position,field.Crops.Outline);
        // Current shared-forest candidates have persistent removal addresses.
        // Never pretend a legacy rendering-only tree has been physically cut.
        if(trees.Any(t=>t.Kind!=ScatterKind.GeneratedTree))return false;
        int fresh=0;
        foreach(var tree in trees)
        {
            if(inventoryCollected.Add(tree.Id)){if(!Inventory.CollectedNatural.Contains(tree.Id))Inventory.CollectedNatural.Add(tree.Id);fresh++;}
            RememberFelledTree(tree.Id);QueueNaturalScatterRemoval(tree.Id);
        }
        if(trees.Count>0){canopySourceRevision++;nextCanopyBuild=0;solidRefreshAt=0;}
        if(Environment.GetCommandLineArgs().Contains("--worldgen-npc-check"))Debug.Log("NPC HISTORICAL FIELD CLEARED "+field.Id+" canonicalTrees="+trees.Count+" newCuts="+fresh+" savedRemoved="+trees.Count(t=>inventoryCollected.Contains(t.Id))+" area="+field.Crops.Outline.Area.ToString("0.0"));
        return true;
    }
    bool NpcHistoricalFieldTreeCounts(CampObject field,out int sourceCount,out int removedCount)
    {
        sourceCount=removedCount=0;if(!livingGroups.TryGetValue(field.NpcGroup,out var group)||!NpcFieldSurveyContains(group,field.Position,field.Crops.Outline))return false;
        var trees=NpcHistoricalFieldTrees(group,field.Position,field.Crops.Outline);sourceCount=trees.Count;removedCount=trees.Count(t=>inventoryCollected.Contains(t.Id));return true;
    }
    static string NpcFarmMetrics(WildPlantSite site)
    {
        var soil=site.Terrain.Ground;
        return "quality="+site.Quality.ToString("0.000")+" root="+soil.RootSupport.ToString("0.000")+" depth="+soil.DepthM.ToString("0.000")+" water="+soil.WaterCapacityMm.ToString("0.0")+" gravel="+soil.Gravel.ToString("0.000")+" canopy="+site.Terrain.Forest.Coverage.ToString("0.000")+" slope="+site.Slope.ToString("0.000")+" salt="+soil.Salinity.ToString("0.000");
    }
    bool InitialNpcCropAt(Possession seed,V at,BuildingFootprint outline,long household,bool clearedHistory,out CampObject selected,out string reason)
    {
        selected=null;reason="";TerrainHandoff.Coordinates(frame,at,out double x,out double z);
        if(double.IsNaN(VisibleGround(x,z,double.NaN))){reason="Field ground is outside currently supported terrain";return false;}
        var actual=WildSite(at);var site=NpcSowingSite(actual,seed,clearedHistory);int desiredAge=70+(int)(HumanHash(household)%60);
        for(int i=0;i<27;i++)
        {
            int back=(desiredAge-i*14+378)%378;double day=Math.Floor(LivingClock.CalendarDay)-back;if(day<0)continue;
            reason=NeolithicAgriculture.PlantReason(seed,site,day,outline);
            if(reason.Length>0)
            {
                // Only the seasonal rejection can change with another day.
                // Repeating a poor-soil/shade test27 times adds no information.
                if(reason.StartsWith("Wait for the next sowing season",StringComparison.Ordinal))continue;
                reason+=" ["+NpcFarmMetrics(actual)+"]";return false;
            }
            foreach(var corner in outline.Vertices)
            {
                double px=x+corner.X,pz=z+corner.Z;
                if(double.IsNaN(VisibleGround(px,pz,double.NaN))){reason="Field corner is outside currently supported terrain";return false;}
                var edge=WildSite(frame.Position(px,pz));reason=NeolithicAgriculture.PlantReason(seed,NpcSowingSite(edge,seed,clearedHistory),day,outline);
                if(reason.Length>0){reason+=" [corner "+NpcFarmMetrics(edge)+"]";return false;}
            }
            var temporary=new CampState{SimulatedSeconds=Camp.SimulatedSeconds};selected=NeolithicAgriculture.Plant(temporary,seed.Copy(),at,site,day,out reason,outline);return selected!=null;
        }
        return false;
    }
    bool BeginNpcFarmAccess(LivingGroup group,V anchor)
    {
        var site=WildSite(anchor);int family=site.MeanTemperatureC>20?(site.Moisture>.8?3:2):1;
        group.FarmOutline??=group.Residents.Members.GroupBy(p=>p.Household).Select(h=>NpcCropOutline(group,h.Key)).OrderByDescending(o=>o.Area).First();
        // This unowned descriptor is only a suitability query. Actual founding
        // seed is still created once, recorded and consumed by the stock path.
        var seed=NeolithicAgriculture.CreateSeed(family,anchor,group.FarmOutline.Area*.04);
        bool history=group.Situation.Phase==HumanCampPhase.Occupied;
        string reason=NeolithicAgriculture.PlantReason(seed,NpcSowingSite(site,seed,history),Math.Floor(LivingClock.CalendarDay),group.FarmOutline);
        if(reason.Length>0&&!reason.StartsWith("Wait for the next sowing season",StringComparison.Ordinal))
        {
            if((group.PlacementAttempt&63)==1&&Environment.GetCommandLineArgs().Contains("--worldgen-npc-check"))Debug.Log("NPC FARM ANCHOR REJECTED "+group.Situation.Band.Id+" / "+reason+" ["+NpcFarmMetrics(site)+"]");
            return false;
        }
        group.FarmSeed=seed;group.FarmProbe=0;group.FarmCandidate=anchor;
        if(history)
        {
            var b=group.FarmOutline.Bounds;double width=b.maxX-b.minX,depth=b.maxZ-b.minZ;
            double required=HumanDistance(group.Situation.Camp.Position,anchor)+HumanCampLayout.Radius(group.Residents,group.Situation.Camp,sourceWorld.Recipe.Seed)+Math.Max(width,depth)*2+Math.Sqrt(width*width+depth*depth)*.5+32;
            if(required>1200){group.FarmCandidate=null;group.FarmSeed=null;return false;}
            if(required>group.SiteSurvey.Radius){group.SiteSurveyRadius=Math.Min(1200,Math.Max(group.SiteSurveyRadius*2,Math.Ceiling(required/100)*100));group.SiteSurvey=null;}
        }
        return true;
    }
    V NpcFieldProbe(LivingGroup group,V anchor,BuildingFootprint outline,long household,int index)
    {
        double width=outline.Bounds.maxX-outline.Bounds.minX,depth=outline.Bounds.maxZ-outline.Bounds.minZ;
        double radius=HumanCampLayout.Radius(group.Residents,group.Situation.Camp,sourceWorld.Recipe.Seed);
        double angle=(HumanHash(household)%628)*.01+index*2.399963229728653,range=Math.Min(350,radius+Math.Max(width,depth)*(.8+.6*(index/8)));
        TerrainHandoff.Coordinates(frame,anchor,out double x,out double z);return frame.Position(x+Math.Sin(angle)*range,z+Math.Cos(angle)*range);
    }
    bool NpcInitialFieldSpace(V at,BuildingFootprint outline)
    {
        double radius=Math.Sqrt(outline.Area)*.6;
        foreach(var c in Camp.Objects)
        {double other=c.Kind==CampKind.CropPatch?Math.Sqrt(c.Crops.Outline.Area)*.6:IsBlueprint(c)?Math.Sqrt(c.Blueprint.WidthM*c.Blueprint.WidthM+c.Blueprint.DepthM*c.Blueprint.DepthM)*.5:1;if(HumanDistance(c.Position,at)<radius+other+1)return false;}
        return true;
    }
    bool TryNpcFarmAccess(LivingGroup group,V anchor,out V field)
    {
        field=default;int probe=group.FarmProbe++;long household=group.Residents.Members.Min(p=>p.Household);
        var candidate=NpcFieldProbe(group,anchor,group.FarmOutline,household,probe);
        bool history=group.Situation.Phase==HumanCampPhase.Occupied;
        if(history&&!NpcFieldSurveyContains(group,candidate,group.FarmOutline))return false;
        if(!InitialNpcCropAt(group.FarmSeed,candidate,group.FarmOutline,household,history,out _,out _))return false;
        // Admission uses actual house/workplace offsets from the same site
        // survey that admitted the village. Fields remain outside those homes.
        TerrainHandoff.Coordinates(frame,anchor,out double ax,out double az);TerrainHandoff.Coordinates(frame,candidate,out double x,out double z);double radius=Math.Sqrt(group.FarmOutline.Area)*.6;
        foreach(var shape in group.SiteSurvey.Shapes)
        {double dx=x-ax-shape.X,dz=z-az-shape.Z;if(Math.Sqrt(dx*dx+dz*dz)<radius+Math.Sqrt(shape.Width*shape.Width+shape.Depth*shape.Depth)*.5+1)return false;}
        if(!NpcInitialFieldSpace(candidate,group.FarmOutline))return false;
        if(history&&NpcHistoricalFieldTrees(group,candidate,group.FarmOutline).Any(t=>t.Kind!=ScatterKind.GeneratedTree))return false;
        field=candidate;return true;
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
            npcInitialSeedPending.Add(seed.Id);initialNpcCrops.Enqueue(new InitialNpcCrop{Group=group,House=house,Seed=seed.Id,Outline=outline,ClearedHistory=group.Situation.Phase==HumanCampPhase.Occupied});
        }
        inventoryNearbyAt=0;
    }
    void UpdateNpcAgriculture()
    {
        if(initialNpcCrops.Count==0)return;
        var pending=initialNpcCrops.Dequeue();var group=pending.Group;var house=pending.House;var seed=Inventory.Find(pending.Seed);
        if(seed==null||!Camp.Objects.Contains(house)||!group.CampLoaded||group.Situation.Camp.Id!=house.NpcSite){npcInitialSeedPending.Remove(pending.Seed);return;}
        int index=pending.Probe++;
        double width=pending.Outline.Bounds.maxX-pending.Outline.Bounds.minX,depth=pending.Outline.Bounds.maxZ-pending.Outline.Bounds.minZ;
        bool reserved=index==0&&group.FarmField.Length>.5;
        var at=reserved?group.FarmField:NpcFieldProbe(group,group.Anchor,pending.Outline,house.NpcHousehold,index-(group.FarmField.Length>.5?1:0));
        // Initial conditions describe a crop sown before the first visit. Its
        // historic sowing temperature is a seasonal prior; later work always
        // uses the actual weather, seed stock and saved depletion.
        double now=LivingClock.CalendarDay;CampObject selected=null;
        bool suitable=(!pending.ClearedHistory||NpcFieldSurveyContains(group,at,pending.Outline))&&InitialNpcCropAt(seed,at,pending.Outline,house.NpcHousehold,pending.ClearedHistory,out selected,out pending.Reason);
        if(suitable&&!NpcInitialFieldSpace(at,pending.Outline)){pending.Reason="Overlaps existing camp or planted ground";suitable=false;}
        if(suitable)
        {
            selected.Id=(pending.ClearedHistory?"npc-crop-":"npc-sown-")+house.Id;selected.Crops.Founder.Id=selected.Id+"-sown-seed";selected.NpcGroup=house.NpcGroup;selected.NpcSite=house.NpcSite;selected.NpcHousehold=house.NpcHousehold;
            if(pending.ClearedHistory&&!CommitNpcHistoricalField(group,selected)){pending.Reason="Historical field clearance lacks a complete canonical tree survey";suitable=false;}
        }
        if(!suitable){if(pending.Probe<24)initialNpcCrops.Enqueue(pending);else{npcInitialSeedPending.Remove(pending.Seed);if(Environment.GetCommandLineArgs().Contains("--worldgen-npc-check"))Debug.Log("NPC CROP SITE REJECTED "+house.Id+" / "+pending.Reason);}return;}
        double consumed=selected.Crops.Founder.MassKg;npcInitialSeedPending.Remove(pending.Seed);if(seed.MassKg+1e-8<consumed)return;
        if(seed.MassKg-consumed<1e-8)Inventory.Items.Remove(seed);else Foraging.Resize(seed,seed.MassKg-consumed);
        selected.ClearedWidthM=width;selected.ClearedDepthM=depth;NeolithicAgriculture.Advance(selected,now);Camp.Objects.Add(selected);StoreLivingCamp(group);campUpdateAt=0;inventoryNearbyAt=0;
    }
    static string NpcSowingParcelPrefix(CampObject field)=>"npc-sowing-"+field.Id+"-";
    static string NpcSowingWorkKey(CampObject field)=>"npc-sow-"+field.Id;
    bool NpcFieldParcel(Possession p,CampObject field)=>p.Id.StartsWith(NpcSowingParcelPrefix(field),StringComparison.Ordinal)&&p.OwnerGroup==field.NpcGroup&&p.OwnerHousehold==field.NpcHousehold&&p.CropId==field.Crops.Founder.CropId&&NeolithicAgriculture.Viable(p);
    Possession[] NpcFieldSeedPool(CampObject field)=>Inventory.Items.Where(p=>NpcFieldParcel(p,field)&&p.Place==PossessionPlace.Ground&&p.ContainerId.Length==0&&HumanDistance(p.Position,field.Position)<2.2&&!Inventory.Crafts.Any(j=>PortableCrafting.Affects(j,p.Id))).ToArray();
    bool PlanNpcReplant(HumanActor actor,NpcMaterialTask task,CampObject field)
    {
        if(HumanDistance(actor.Planet,field.Position)>450||NpcMaterialClaimed(actor,0,field.Id))return false;
        var outline=field.Crops.Outline;double required=NeolithicAgriculture.SeedMass(field.Crops.Founder,outline);
        // The saved founder supplies only the lineage for this site/season
        // query. Actual planting below consumes only delivered world seed.
        if(CropSiteReason(field.Crops.Founder,field.Position,outline,field).Length>0)return false;
        var carried=actor.Belongings.Items.FirstOrDefault(p=>actor.Belongings.Carried(p)&&NpcFieldParcel(p,field));
        double delivered=NpcFieldSeedPool(field).Sum(p=>p.MassKg);
        Possession source=null;
        if(carried==null&&delivered+1e-8<required)
        {
            source=Inventory.Items.Where(p=>p.Place==PossessionPlace.Ground&&p.ContainerId.Length==0&&p.OwnerGroup==actor.GroupId&&p.OwnerHousehold==actor.Resident.Household&&NeolithicAgriculture.Viable(p)&&p.CropId==field.Crops.Founder.CropId&&NpcSeedReserve(p)&&!npcInitialSeedPending.Contains(p.Id)&&!NpcMaterialClaimed(actor,0,p.Id)&&!Inventory.Crafts.Any(j=>PortableCrafting.Affects(j,p.Id))&&
                (NpcFieldParcel(p,field)?HumanDistance(p.Position,field.Position)>=2.2:!p.Id.StartsWith("npc-sowing-",StringComparison.Ordinal)))
                .OrderBy(p=>HumanDistance(actor.Planet,p.Position)).FirstOrDefault();
            if(source==null)return false;
        }
        task.Sowing=true;task.CropPatch=field;task.CropOutline=outline;task.CropSeed=carried;task.Loose=source;task.TendCrop=false;
        task.Point=source?.Position??field.Position;task.Needed=source!=null||carried!=null?2:outline.Area*75;
        task.Work=source!=null||carried!=null?0:ToolResource(NpcSowingWorkKey(field)).Work;task.ClaimUntil=Time.unscaledTimeAsDouble+3;return true;
    }
    bool AcquireNpcSowingParcel(HumanActor actor,CampObject field,Possession reserve)
    {
        if(!NpcCanUseWorldItem(actor,reserve)||HumanDistance(NpcWorldItemPosition(reserve),actor.Planet)>1.7)return false;
        if(NpcFieldParcel(reserve,field))return AcquireNpcItem(actor,reserve);
        double needed=NeolithicAgriculture.SeedMass(field.Crops.Founder,field.Crops.Outline)-NpcFieldSeedPool(field).Sum(p=>p.MassKg);
        double mass=Math.Min(2,Math.Min(reserve.MassKg,needed));if(mass<=1e-8)return false;
        var parcel=reserve.Copy();parcel.Id=NpcSowingParcelPrefix(field)+Guid.NewGuid().ToString("N");parcel.NaturalId=0;Foraging.Resize(parcel,mass);Inventory.Items.Add(parcel);
        if(!AcquireNpcItem(actor,parcel)){Inventory.Items.Remove(parcel);return false;}
        // Debit only after the ordinary ownership/reach/Pack/Hold path succeeds.
        if(reserve.MassKg-mass<1e-8){reserve.MassKg=0;Inventory.Items.Remove(reserve);}else Foraging.Resize(reserve,reserve.MassKg-mass);
        RefreshChangedPossession(reserve);return true;
    }
    void AdvanceNpcSowingWork(HumanActor actor,NpcMaterialTask task,float dt)
    {
        if(HumanDistance(actor.Planet,task.Point)>(task.Loose==null?.6:1.7)||dt<=0)return;
        if(task.Loose!=null||task.CropSeed!=null){task.Work+=NpcWorkSeconds(dt);return;}
        var work=ToolResource(NpcSowingWorkKey(task.CropPatch));work.Work=Math.Min(task.Needed,work.Work+NpcWorkSeconds(dt));task.Work=work.Work;
    }
    bool CompleteNpcSowingStep(HumanActor actor,NpcMaterialTask task,LivingGroup group)
    {
        var field=task.CropPatch;if(field==null||!Camp.Objects.Contains(field)||HumanDistance(actor.Planet,task.Point)>(task.Loose==null?.6:1.7))return false;
        if(task.Loose!=null)return AcquireNpcSowingParcel(actor,field,task.Loose);
        if(task.CropSeed!=null)
        {
            var parcel=task.CropSeed;if(!actor.Belongings.Items.Contains(parcel)||!actor.Belongings.Carried(parcel)||!NpcFieldParcel(parcel,field))return false;
            parcel.Place=PossessionPlace.Ground;parcel.ContainerId="";parcel.Position=actor.Planet;parcel.GroundOffsetM=.04;PublishNpcGroundGoods(actor);
            NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Delivered,parcel.Id,"carried seed to the household field",PlayerRules.SolarDays);return false;
        }
        var work=ToolResource(NpcSowingWorkKey(field));if(work.Work+1e-8<field.Crops.Outline.Area*75)return false;
        var pool=NpcFieldSeedPool(field).Where(p=>HumanDistance(p.Position,actor.Planet)<=2.5).ToArray();double mass=pool.Sum(p=>p.MassKg),required=NeolithicAgriculture.SeedMass(field.Crops.Founder,field.Crops.Outline);
        if(pool.Length==0||mass+1e-8<required)return false;
        var combined=pool[0].Copy();Foraging.Resize(combined,mass);
        if(CropSiteReason(combined,field.Position,field.Crops.Outline,field).Length>0)return false;
        // Pool only compatible parcels actually delivered beside this worker.
        var seed=pool[0];foreach(var extra in pool.Skip(1)){Inventory.Items.Remove(extra);RefreshChangedPossession(extra);}Foraging.Resize(seed,mass);
        var planted=NeolithicAgriculture.Plant(Camp,seed,field.Position,WildSite(field.Position),LivingClock.CalendarDay,out _,field.Crops.Outline);if(planted==null)return false;
        planted.Id=field.Id;planted.Crops.Founder.Id=field.Id+"-sown-seed";planted.NpcGroup=field.NpcGroup;planted.NpcSite=field.NpcSite;planted.NpcHousehold=field.NpcHousehold;planted.ClearedWidthM=field.ClearedWidthM;planted.ClearedDepthM=field.ClearedDepthM;
        Camp.Objects.Remove(field);InvalidateCampVisual(field);if(seed.MassKg<=0)Inventory.Items.Remove(seed);RefreshChangedPossession(seed);work.Work=0;
        NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Made,planted.Id,"sowed the household's delivered grain",PlayerRules.SolarDays);StoreLivingCamp(group);return false;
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
        if(plots.Length>0)return PlanNpcReplant(actor,task,plots[0]);
        var outline=NpcCropOutline(group,actor.Resident.Household);
        bool Enough(Possession p)=>NeolithicAgriculture.Viable(p)&&p.MassKg+1e-8>=NeolithicAgriculture.SeedMass(p,outline);
        var seeds=actor.Belongings.Items.FirstOrDefault(p=>actor.Belongings.Carried(p)&&Enough(p)&&!actor.Belongings.Crafts.Any(j=>PortableCrafting.Affects(j,p.Id)));
        if(seeds==null)
        {
            var reserve=Inventory.Items.FirstOrDefault(p=>NpcSeedReserve(p)&&p.OwnerGroup==actor.GroupId&&p.OwnerHousehold==actor.Resident.Household&&Enough(p)&&NpcCanUseWorldItem(actor,p)&&!NpcMaterialClaimed(actor,0,p.Id));
            if(reserve!=null){task.Loose=reserve;task.Point=NpcWorldItemPosition(reserve);task.Needed=2;task.ClaimUntil=Time.unscaledTimeAsDouble+3;return true;}
        }
        if(seeds==null)return false;
        var home=LivingHouse(actor)?.Position??group.Anchor;TerrainHandoff.Coordinates(frame,home,out double x,out double z);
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
        if(task.Sowing)return CompleteNpcSowingStep(actor,task,group);
        if(task.CropSeed!=null)
        {
            var seed=task.CropSeed;var outline=task.CropOutline??SmallCropOutline();if(!actor.Belongings.Items.Contains(seed)||CropSiteReason(seed,task.Point,outline,task.CropPatch).Length>0)return false;
            var c=NeolithicAgriculture.Plant(Camp,seed,task.Point,WildSite(task.Point),LivingClock.CalendarDay,out _,outline);if(c==null)return false;
            if(task.CropPatch!=null&&task.CropPatch.Id.StartsWith("npc-crop-",StringComparison.Ordinal)){c.Id=task.CropPatch.Id;c.Crops.Founder.Id=c.Id+"-sown-seed";}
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
