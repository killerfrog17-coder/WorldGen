using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    WildPlantSite WildSite(V position)
    {
        var sample=walkingPatch.Sample(position);
        // Saved occupied-village fields have already removed their actual trees.
        // Regional potential forest cover must not shade that cleared footprint.
        if(ClearedNpcCropGround(position))sample.Forest.Coverage=0;
        TerrainMapViewport.Degrees(position,out double latitude,out _);
        double mean=CurrentWeather.TemperatureC,moisture=.65;
        if(sourceWorld.Ecology?.Habitat!=null&&sample.Cell>=0&&sample.Cell<sourceWorld.Ecology.Habitat.Length)
        {var habitat=ForagerHabitat.For(sourceWorld)?.Cell(sample.Cell)?.Habitat??sourceWorld.Ecology.Habitat[sample.Cell];mean=habitat.MeanTenthsC*.1;moisture=habitat.AridityMilli*.001;}
        TerrainHandoff.Coordinates(frame,position,out double x,out double z);
        double dx=CampFloor(x+.5,z)-CampFloor(x-.5,z),dz=CampFloor(x,z+.5)-CampFloor(x,z-.5);
        return new WildPlantSite(sample,latitude,mean,CurrentWeather.TemperatureC,moisture,Math.Sqrt(dx*dx+dz*dz));
    }
    Possession WildPatchTool()=>CraftAccessible().FirstOrDefault(p=>p.Kind==PossessionKind.DiggingStick&&ItemUseRules.Condition(p)>0);
    string WildPatchSpace(V at)
    {
        foreach(var c in Camp.Objects)
        {
            double radius=c.Kind==CampKind.WildPlantPatch?WildPlantPatches.RadiusM*2+.2:IsBlueprint(c)?Math.Max(c.Blueprint.WidthM,c.Blueprint.DepthM)*.65+WildPlantPatches.RadiusM:1.7;
            if((c.Position-at).Length*frame.RadiusM<radius)return "Leave room around the existing camp objects and planted stands.";
        }
        return "";
    }
    string PlayerWildPlantReason(Possession propagule)
    {
        if(PlayerInCave())return "Wild plants need daylight; choose ground outside the cave.";
        if(!WildPlantPatches.Viable(propagule))return "Plant fresh whole gathered roots or seeded berries; cooked, dried and processed foods cannot establish a stand.";
        if(HeightAboveGround>3||!CampGround(out var point,out _,true))return "Stand nearby and look at reachable ground.";
        if(WildPatchTool()==null)return "Bring a usable digging stick to loosen small planting pockets.";
        var at=frame.Position(point.x+originX,point.z+originZ);string why=WildPlantPatches.PlantReason(propagule,WildSite(at));
        return why.Length>0?why:WildPatchSpace(at);
    }
    void BeginWildPlantPatch(Possession propagule)
    {
        string why=PlayerWildPlantReason(propagule);if(why.Length>0){InventoryFeedback(why);return;}
        CampGround(out var point,out _,true);var at=frame.Position(point.x+originX,point.z+originZ);var tool=WildPatchTool();
        if(Inventory.Find(tool.Id)==null&&!MovePossession(tool.Id,PossessionPlace.Ground))return;
        if(Inventory.Find(propagule.Id)==null&&!MovePossession(propagule.Id,PossessionPlace.Ground))return;
        if(Inventory.Crafts.Any(j=>PortableCrafting.Affects(j,propagule.Id))){InventoryFeedback("Finish or cancel work using these propagules first.");return;}
        BeginWorldToolWork(tool,"Digging small planting pockets for wild plants",240,()=>
        {
            if(!AccessiblePossession(propagule)||WildPatchSpace(at).Length>0){InventoryFeedback("The planting material or site is no longer available.");return;}
            WitnessPropertyUse(propagule);var planted=WildPlantPatches.Plant(Camp,propagule,at,WildSite(at),LivingClock.CalendarDay,out var reason);
            if(planted==null){InventoryFeedback(reason);return;}
            if(propagule.MassKg<=0)Inventory.Items.Remove(propagule);RefreshChangedPossession(propagule);campUpdateAt=0;
            InventoryFeedback("A small wild stand is planted. Growth takes seasons; leave it to establish, then tend and harvest it.");
        });inventoryContext=null;SetInventoryOpen(false);
    }
    string WildPatchPrompt(CampObject c)
    {
        WildPlantPatches.Advance(c,LivingClock.CalendarDay);
        return c.WildPlants.Founder.FoodSpecies+" wild patch - "+(c.WildPlants.LivingCover<=0?"died back":WildPlantPatches.Growth(c)<1?"establishing "+Math.Round(WildPlantPatches.Growth(c)*100)+"%":WildPlantPatches.HarvestReason(c,LivingClock.CalendarDay,CurrentWeather.TemperatureC).Length==0?"ready to gather":"regrowing / seasonal")+"  [E]";
    }
    void WorkWildPatch(CampObject c,string label,double seconds,Action finish,Possession tool=null)
    {
        tool=tool??WildPatchTool();if(tool==null){InventoryFeedback("Bring a usable digging stick.");return;}
        if(Inventory.Find(tool.Id)==null&&!MovePossession(tool.Id,PossessionPlace.Ground))return;
        BeginWorldToolWork(tool,label,seconds,()=>{if(!Camp.Objects.Contains(c)||(c.Position-Position).Length*frame.RadiusM>4)return;WitnessPropertyUse(null,c);finish();InvalidateCampVisual(c);campUpdateAt=0;});campMenu=null;CaptureMouse();
    }
    void DrawWildPatchActions(CampObject c)
    {
        var p=c.WildPlants;WildPlantPatches.Advance(c,LivingClock.CalendarDay);
        GUILayout.Label(p.Founder.FoodSpecies+" - tended wild plants");
        GUILayout.Label("Established "+Math.Round(WildPlantPatches.Growth(c)*100)+"%  |  living stand "+Math.Round(p.LivingCover*100)+"%");
        GUILayout.Label("Small irregular planting pockets; wild roots or seed-bearing berries. No domesticated crop or plowed field.");
        string why=WildPlantPatches.HarvestReason(c,LivingClock.CalendarDay,CurrentWeather.TemperatureC);
        GUILayout.Label(why.Length==0?Math.Round(WildPlantPatches.AvailableKg(c)*1000)+" g can be gathered":why);
        bool old=GUI.enabled;GUI.enabled=old&&why.Length==0&&WildPatchTool()!=null;
        if(GUILayout.Button("Gather a portion; leave the rest to regrow",GUILayout.Height(36)))WorkWildPatch(c,"Digging and gathering from the wild patch",120,()=>{var food=WildPlantPatches.Harvest(c,LivingClock.CalendarDay,CurrentWeather.TemperatureC);if(food!=null)ReceiveToolMaterial(food);else InventoryFeedback("Leave the stand until it is ready.");});
        GUI.enabled=old&&p.LivingCover>0&&LivingClock.CalendarDay-p.LastTendedCalendarDay>=7&&WildPatchTool()!=null;
        if(GUILayout.Button("Loosen small pockets and remove competing growth",GUILayout.Height(36)))WorkWildPatch(c,"Tending the small wild stand",180,()=>{if(WildPlantPatches.Tend(c,LivingClock.CalendarDay))InventoryFeedback("Wild stand tended. Repeated harvesting still needs regrowth time.");});
        GUI.enabled=old;var water=CraftAccessible().FirstOrDefault(v=>PaleolithicWater.Vessel(v)&&v.WaterLitres>=.5&&v.WaterSalinityPpt<=2);
        GUI.enabled=old&&water!=null&&p.LivingCover>0&&LivingClock.CalendarDay-p.LastWateredCalendarDay>=3;
        if(GUILayout.Button("Water with 0.5 L from a carried vessel",GUILayout.Height(36)))WorkWildPatch(c,"Watering the wild planting pockets",45,()=>{if(WildPlantPatches.Water(c,water,LivingClock.CalendarDay)){RefreshChangedPossession(water);InventoryFeedback("Half a litre poured into the planting pockets.");}},water);
        GUI.enabled=old;
        if(GUILayout.Button("Clear this planted stand",GUILayout.Height(32))){WitnessPropertyUse(null,c);Camp.Objects.Remove(c);InvalidateCampVisual(c);campMenu=null;CaptureMouse();}
    }
    static int WildPatchVisualState(CampObject c)=>c.WildPlants==null?0:(int)Math.Floor(WildPlantPatches.Growth(c)*12)+((int)Math.Floor(c.WildPlants.LivingCover*12)<<8);
    bool PlanNpcWildPlants(HumanActor actor,NpcMaterialTask task,LivingGroup group)
    {
        bool digging=actor.Belongings.Items.Any(p=>actor.Belongings.Carried(p)&&p.Kind==PossessionKind.DiggingStick&&ItemUseRules.Condition(p)>0);
        if(!digging)return false;
        var stands=Camp.Objects.Where(c=>c.Kind==CampKind.WildPlantPatch&&c.NpcGroup==actor.GroupId&&c.NpcSite==group.Situation.Camp.Id&&(c.NpcHousehold==0||c.NpcHousehold==actor.Resident.Household)).ToArray();
        CampObject tend=null;double closest=47;
        foreach(var c in stands)
        {
            double distance=HumanDistance(actor.Planet,c.Position);if(distance>closest||NpcMaterialClaimed(actor,0,c.Id))continue;
            WildPlantPatches.Advance(c,LivingClock.CalendarDay);if(c.WildPlants.LivingCover<=0){if(group.BandHas(47)){Camp.Objects.Remove(c);InvalidateCampVisual(c);}continue;}
            if(WildPlantPatches.HarvestReason(c,LivingClock.CalendarDay,CurrentWeather.TemperatureC).Length==0)
            {task.WildPatch=c;task.TendWildPatch=false;task.Point=c.Position;task.Needed=120;task.ClaimUntil=Time.unscaledTimeAsDouble+3;return true;}
            if(group.BandHas(47)&&LivingClock.CalendarDay-c.WildPlants.LastTendedCalendarDay>=7){tend=c;closest=distance;}
        }
        if(tend!=null){task.WildPatch=tend;task.TendWildPatch=true;task.Point=tend.Position;task.Needed=180;task.ClaimUntil=Time.unscaledTimeAsDouble+3;return true;}
        if(!group.BandHas(47)||!group.Situation.Camp.LongStay&&!group.Situation.Camp.PermanentBase||stands.Any(c=>c.WildPlants.LivingCover>0))return false;
        var source=actor.Belongings.Items.FirstOrDefault(p=>actor.Belongings.Carried(p)&&WildPlantPatches.Viable(p)&&!actor.Belongings.Crafts.Any(j=>PortableCrafting.Affects(j,p.Id)));
        if(source==null)return false;
        double radius=HumanCampLayout.Radius(group.Residents,group.Situation.Camp,sourceWorld.Recipe.Seed)+3;
        if(HumanDistance(actor.Planet,group.Anchor)>radius+8)return false;
        TerrainHandoff.Coordinates(frame,group.Anchor,out double x,out double z);double angle=(HumanHash(actor.Resident.Household)%628)*.01;
        for(int i=0;i<8;i++)
        {
            double a=angle+i*Math.PI/4;var at=frame.Position(x+Math.Cos(a)*radius,z+Math.Sin(a)*radius);
            if(WildPatchSpace(at).Length>0||WildPlantPatches.PlantReason(source,WildSite(at)).Length>0)continue;
            task.PlantPropagule=source;task.Point=at;task.Needed=240;task.ClaimUntil=Time.unscaledTimeAsDouble+3;return true;
        }
        return false;
    }
    bool CompleteNpcWildPlantWork(HumanActor actor,NpcMaterialTask task)
    {
        var group=livingGroups[actor.GroupId];
        if(task.PlantPropagule!=null)
        {
            var source=task.PlantPropagule;
            if(!actor.Belongings.Items.Contains(source)||!actor.Belongings.Carried(source)||WildPatchSpace(task.Point).Length>0)return false;
            var c=WildPlantPatches.Plant(Camp,source,task.Point,WildSite(task.Point),LivingClock.CalendarDay,out _);if(c==null)return false;
            c.NpcGroup=actor.GroupId;c.NpcSite=group.Situation.Camp.Id;c.NpcHousehold=actor.Resident.Household;
            if(source.MassKg<=0)actor.Belongings.Items.Remove(source);PublishNpcGroundGoods(actor);
            NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Made,c.Id,"a small wild-plant stand from gathered propagules",PlayerRules.SolarDays);campUpdateAt=0;return false;
        }
        var patch=task.WildPatch;if(patch==null||!Camp.Objects.Contains(patch))return false;
        if(task.TendWildPatch)
        {
            bool tended=WildPlantPatches.Tend(patch,LivingClock.CalendarDay);
            var water=actor.Belongings.Items.FirstOrDefault(p=>actor.Belongings.Carried(p)&&PaleolithicWater.Vessel(p)&&p.WaterLitres>=.5&&p.WaterSalinityPpt<=2);
            if(water!=null&&patch.WildPlants.Moisture<.7)WildPlantPatches.Water(patch,water,LivingClock.CalendarDay);
            if(tended)NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Made,patch.Id,"tended the household's wild plants",PlayerRules.SolarDays);
            InvalidateCampVisual(patch);return false;
        }
        var food=WildPlantPatches.Harvest(patch,LivingClock.CalendarDay,CurrentWeather.TemperatureC);if(food==null)return false;
        InvalidateCampVisual(patch);return NpcCarryProduced(actor,food);
    }
    void CreateWildPatchVisual(CampObject c,GameObject root)
    {
        var p=c.WildPlants;if(p==null||p.LivingCover<=0)return;
        bool roots=p.Founder.Kind==PossessionKind.EdibleRoot;int count=Math.Max(1,(int)Math.Ceiling((roots?18:7)*p.LivingCover));
        float growth=Mathf.Max(.08f,(float)WildPlantPatches.Growth(c));var model=Art(roots?ScatterKind.Herb:ScatterKind.MidPlant,p.Founder.PlantMorphologyCode,0);
        int seed=17;foreach(char letter in c.Id)seed=unchecked(seed*31+letter);
        var rng=new Rng(seed,"wild-patch-stems");TerrainHandoff.Coordinates(frame,c.Position,out double cx,out double cz);double floor=CampFloor(cx,cz);
        var stems=new List<Matrix4x4>();
        for(int i=0;i<count;i++)
        {
            double angle=rng.Unit()*Math.PI*2,radius=Math.Sqrt(rng.Unit())*WildPlantPatches.RadiusM*(.82+.12*Math.Sin(angle*3+.7));
            float x=(float)(Math.Cos(angle)*radius),z=(float)(Math.Sin(angle)*radius),scale=(float)(.8+.4*rng.Unit());
            float width=(roots?.3f:.7f)*growth*scale,height=(roots?.3f:.85f)*growth*scale;
            stems.Add(Matrix4x4.TRS(new Vector3(x,(float)(CampFloor(cx+x,cz+z)-floor)+.012f,z),Quaternion.Euler(0,(float)(rng.Unit()*360),0),new Vector3(width,height,width))*model.Scale);
        }
        foreach(var part in model.Parts)
        {
            var combine=stems.Select(matrix=>new CombineInstance{mesh=part.Mesh,subMeshIndex=part.Submesh,transform=matrix*part.Local}).ToArray();
            var mesh=new Mesh{name="Camp Wild plant stand"};mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;mesh.CombineMeshes(combine,true,true);
            var plant=new GameObject("Wild plant cluster",typeof(MeshFilter),typeof(MeshRenderer));plant.layer=30;plant.transform.SetParent(root.transform,false);
            plant.GetComponent<MeshFilter>().sharedMesh=mesh;plant.GetComponent<MeshRenderer>().sharedMaterial=part.Material;
        }
    }
}
