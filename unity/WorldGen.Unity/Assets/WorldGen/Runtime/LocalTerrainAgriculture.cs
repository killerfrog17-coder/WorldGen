using System;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    static BuildingFootprint SmallCropOutline()=>BuildingFootprint.RoundedRectangle(3,4,.4,2);
    float cropPlotWidth=3,cropPlotDepth=4;
    BuildingFootprint PlayerCropOutline()=>BuildingFootprint.RoundedRectangle(cropPlotWidth,cropPlotDepth,Math.Min(1.5,Math.Min(cropPlotWidth,cropPlotDepth)*.12),2);
    void DrawCropDimensions(Possession seed)
    {
        GUILayout.Label("Plot width "+cropPlotWidth.ToString("0")+" m");cropPlotWidth=Mathf.Round(GUILayout.HorizontalSlider(cropPlotWidth,2,60));
        GUILayout.Label("Plot depth "+cropPlotDepth.ToString("0")+" m");cropPlotDepth=Mathf.Round(GUILayout.HorizontalSlider(cropPlotDepth,2,60));
        GUILayout.Label("Seed needed: "+NeolithicAgriculture.SeedMass(seed,PlayerCropOutline()).ToString("0.##")+" kg");
    }
    string CropSiteReason(Possession seed,V at,BuildingFootprint outline,CampObject ignore=null)
    {
        string why=NeolithicAgriculture.PlantReason(seed,WildSite(at),LivingClock.CalendarDay,outline);if(why.Length>0)return why;
        TerrainHandoff.Coordinates(frame,at,out double x,out double z);
        foreach(var corner in outline.Vertices)
        {
            var position=frame.Position(x+corner.X,z+corner.Z);
            why=NeolithicAgriculture.PlantReason(seed,WildSite(position),LivingClock.CalendarDay,outline);
            if(why.Length>0)return "Part of the plot is unsuitable: "+why;
        }
        double radius=Math.Sqrt(outline.Area)*.6;
        foreach(var c in Camp.Objects)
        {
            if(c==ignore)continue;
            double other=c.Kind==CampKind.CropPatch?Math.Sqrt(c.Crops.Outline.Area)*.6:c.Kind==CampKind.WildPlantPatch?WildPlantPatches.RadiusM:IsBlueprint(c)?Math.Sqrt(c.Blueprint.WidthM*c.Blueprint.WidthM+c.Blueprint.DepthM*c.Blueprint.DepthM)*.5:.8;
            if((c.Position-at).Length*frame.RadiusM<radius+other+.5)return "Leave room for existing houses, paths and planted ground.";
        }
        return "";
    }
    string PlayerCropReason(Possession seed)
    {
        if(PlayerInCave())return "Crops need daylight and growing soil outside.";
        if(!NeolithicAgriculture.Viable(seed))return "Keep enough whole, viable grain for seed; processed meal cannot germinate.";
        if(!AccessiblePossession(seed))return "Bring the seed within reach before preparing the plot.";
        if(WildPatchTool()==null)return "Bring a usable digging stick to prepare planting pockets.";
        if(HeightAboveGround>3||!CampGround(out var point,out _,true))return "Look at reachable planting ground.";
        return CropSiteReason(seed,frame.Position(point.x+originX,point.z+originZ),PlayerCropOutline());
    }
    void BeginCropPatch(Possession seed)
    {
        string why=PlayerCropReason(seed);if(why.Length>0){InventoryFeedback(why);return;}
        CampGround(out var point,out _,true);var at=frame.Position(point.x+originX,point.z+originZ);var outline=PlayerCropOutline();var tool=WildPatchTool();
        if(Inventory.Find(tool.Id)==null&&!MovePossession(tool.Id,PossessionPlace.Ground))return;
        if(Inventory.Find(seed.Id)==null&&!MovePossession(seed.Id,PossessionPlace.Ground))return;
        if(Inventory.Crafts.Any(j=>PortableCrafting.Affects(j,seed.Id))){InventoryFeedback("Finish the work using these seeds first.");return;}
        BeginWorldToolWork(tool,"Preparing and sowing grain in planting pockets",outline.Area*75,()=>
        {
            string reason=CropSiteReason(seed,at,outline);
            if(!AccessiblePossession(seed)||reason.Length>0){InventoryFeedback(reason.Length>0?reason:"The seed is no longer available.");return;}
            WitnessPropertyUse(seed);var crop=NeolithicAgriculture.Plant(Camp,seed,at,WildSite(at),LivingClock.CalendarDay,out reason,outline);
            if(crop==null){InventoryFeedback(reason);return;}
            crop.ClearedWidthM=outline.Bounds.maxX-outline.Bounds.minX;crop.ClearedDepthM=outline.Bounds.maxZ-outline.Bounds.minZ;
            if(seed.MassKg<=0)Inventory.Items.Remove(seed);RefreshChangedPossession(seed);campUpdateAt=0;
            InventoryFeedback("Grain sown. Keep seed for another season; harvest the ripe heads, thresh and grind before cooking.");
        });inventoryContext=null;SetInventoryOpen(false);
    }
    string CropPrompt(CampObject c)
    {
        NeolithicAgriculture.Advance(c,LivingClock.CalendarDay);
        string phase=NeolithicAgriculture.Growth(c)<1?"growing "+Math.Round(NeolithicAgriculture.Growth(c)*100)+"%":NeolithicAgriculture.AvailableHeadsKg(c)>.01?"ripe":"harvested / spent";
        return c.Crops.Founder.FoodSpecies+" crop - "+phase+"  [E]";
    }
    void DrawCropActions(CampObject c)
    {
        NeolithicAgriculture.Advance(c,LivingClock.CalendarDay);var p=c.Crops;
        GUILayout.Label(p.Founder.FoodSpecies+" - cultivated grain");
        GUILayout.Label(p.Outline.Area.ToString("0.#")+" m²  |  "+Math.Round(NeolithicAgriculture.Growth(c)*100)+"% grown");
        string why=NeolithicAgriculture.HarvestReason(c,LivingClock.CalendarDay,CurrentWeather.TemperatureC);
        GUILayout.Label(why.Length>0?why:NeolithicAgriculture.AvailableHeadsKg(c).ToString("0.##")+" kg of heads ready; straw is recovered with the harvest.");
        bool old=GUI.enabled;GUI.enabled=old&&why.Length==0&&WildPatchTool()!=null;
        if(GUILayout.Button("Harvest a bundle of ripe grain and straw",GUILayout.Height(36)))WorkWildPatch(c,"Cutting and gathering ripe cereal heads",90,()=>
        {
            var harvest=NeolithicAgriculture.Harvest(c,LivingClock.CalendarDay,CurrentWeather.TemperatureC);
            foreach(var item in harvest)ReceiveToolMaterial(item);
            if(harvest.Count==0)InventoryFeedback("The remaining crop is not ready to harvest.");
        });
        GUI.enabled=old&&NeolithicAgriculture.Growth(c)<1&&LivingClock.CalendarDay-p.LastTendedCalendarDay>=7&&WildPatchTool()!=null;
        if(GUILayout.Button("Weed and loosen the planting pockets",GUILayout.Height(36)))WorkWildPatch(c,"Weeding the cultivated stand",120,()=>NeolithicAgriculture.Tend(c,LivingClock.CalendarDay));
        GUI.enabled=old;double litres=NeolithicAgriculture.WaterLitres(c);var vessel=CraftAccessible().FirstOrDefault(v=>PaleolithicWater.Vessel(v)&&v.WaterLitres>=litres&&v.WaterSalinityPpt<=2);
        GUI.enabled=old&&vessel!=null&&NeolithicAgriculture.Growth(c)<1&&LivingClock.CalendarDay-p.LastWateredCalendarDay>=3;
        if(GUILayout.Button("Water with "+litres.ToString("0.#")+" L from a vessel",GUILayout.Height(36)))WorkWildPatch(c,"Watering the grain planting pockets",60,()=>{if(NeolithicAgriculture.Water(c,vessel,LivingClock.CalendarDay))RefreshChangedPossession(vessel);},vessel);
        GUI.enabled=old;
        if(GUILayout.Button("Clear the spent stand for replanting",GUILayout.Height(32))){WitnessPropertyUse(null,c);Camp.Objects.Remove(c);InvalidateCampVisual(c);campMenu=null;CaptureMouse();}
    }
    static int CropVisualState(CampObject c)=>c.Crops==null?0:(int)Math.Floor(NeolithicAgriculture.Growth(c)*10)+((int)Math.Min(1000,Math.Floor(NeolithicAgriculture.AvailableHeadsKg(c)*10))<<8);
    void CreateCropVisual(CampObject c,GameObject root)
    {
        var crop=c.Crops;if(crop==null)return;
        if(crop.Outline.Area>32){CreateInstancedCropVisual(c,root);return;}
        TerrainHandoff.Coordinates(frame,c.Position,out double x,out double z);double floor=CampFloor(x,z);
        double harvested=crop.TotalHarvestedHeadsKg,standing=NeolithicAgriculture.AvailableHeadsKg(c);
        float remaining=NeolithicAgriculture.Growth(c)<1?1:(float)(standing/Math.Max(.0001,standing+harvested));
        int seed=17;foreach(char ch in c.Id)seed=unchecked(seed*31+ch);
        var mesh=LocalScatterMeshes.BuildCropStand(crop.Outline,(float)NeolithicAgriculture.Growth(c),remaining,crop.Founder.CropFamily,seed,(px,pz)=>CampFloor(x+px,z+pz)-floor);
        var stems=new GameObject("Cultivated cereal stand",typeof(MeshFilter),typeof(MeshRenderer));stems.layer=30;stems.transform.SetParent(root.transform,false);
        stems.GetComponent<MeshFilter>().sharedMesh=mesh;stems.GetComponent<MeshRenderer>().sharedMaterial=PortableMaterial();
    }
}
