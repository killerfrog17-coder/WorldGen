using System;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    CampObject FindManagedPen(ManagedHerd herd)=>herd==null?null:Camp.Objects.FirstOrDefault(c=>c.Id==herd.PenId&&c.Blueprint?.Design==CampDesign.LivestockPen&&CampBlueprints.Complete(c.Blueprint)&&c.CaveSystemId==0);
    V PenLocal(CampObject pen,V at)
    {
        TerrainHandoff.Coordinates(frame,pen.Position,out double cx,out double cz);TerrainHandoff.Coordinates(frame,at,out double x,out double z);
        double yaw=pen.Heading*Math.PI/180,dx=x-cx,dz=z-cz;return new V(dx*Math.Cos(yaw)-dz*Math.Sin(yaw),0,dx*Math.Sin(yaw)+dz*Math.Cos(yaw));
    }
    V PenWorld(CampObject pen,V at)
    {
        TerrainHandoff.Coordinates(frame,pen.Position,out double x,out double z);double yaw=pen.Heading*Math.PI/180;
        return frame.Position(x+at.X*Math.Cos(yaw)+at.Z*Math.Sin(yaw),z-at.X*Math.Sin(yaw)+at.Z*Math.Cos(yaw));
    }
    bool ManagedPenContains(ManagedHerd herd,V at)
    {var pen=FindManagedPen(herd);if(pen==null||pen.Blueprint.GateOpen)return false;var local=PenLocal(pen,at);return LivestockPens.Contains(pen.Blueprint,local.X,local.Z);}
    V ManagedPenTarget(ManagedHerd herd,V at)
    {var pen=FindManagedPen(herd);if(pen==null||pen.Blueprint.GateOpen)return at;var local=PenLocal(pen,at);return PenWorld(pen,LivestockPens.Clamp(pen.Blueprint,local.X,local.Z));}
    void DrawLivestockPenActions(CampObject pen)
    {
        GUILayout.Label(pen.Blueprint.GateOpen?"Gate open - stock can leave":"Gate closed");
        if(GUILayout.Button(pen.Blueprint.GateOpen?"Close the livestock gate":"Open the livestock gate",GUILayout.Height(34)))
        {WitnessPropertyUse(null,pen);pen.Blueprint.GateOpen=!pen.Blueprint.GateOpen;pen.Blueprint.Revision++;InvalidateCampVisual(pen);campMenu=null;CaptureMouse();}
        var state=PlayerRules.Livestock;if(state==null)return;
        foreach(var herd in state.Herds.Where(h=>h.PenId==pen.Id))
        {
            GUILayout.Label(PortableTechnology.SpeciesName(herd.Species)+": "+herd.Head+" animals  |  fodder "+herd.FeedDryKg.ToString("0.#")+" kg  |  water "+herd.WaterLitres.ToString("0.#")+" L");
            var food=CraftAccessible().FirstOrDefault(p=>p.Kind==PossessionKind.DryGrass||p.Kind==PossessionKind.Straw||p.Kind==PossessionKind.CleanGrain||p.Kind==PossessionKind.EdibleRoot||p.Kind==PossessionKind.Nuts);
            if(food!=null&&GUILayout.Button("Put "+food.Name+" into the fodder supply",GUILayout.Height(32)))
            {
                WitnessPropertyUse(food,pen);
                if(ManagedLivestock.SupplyFeed(herd,food,food.MassKg,out _,out var reason)){if(food.MassKg<=.000001)Inventory.Items.Remove(food);RefreshChangedPossession(food);InventoryFeedback("The actual fodder is now available to this stock.");}else InventoryFeedback(reason);
            }
            var vessel=CraftAccessible().FirstOrDefault(p=>PaleolithicWater.Vessel(p)&&p.WaterLitres>0&&p.WaterSalinityPpt<=1);
            if(vessel!=null&&GUILayout.Button("Pour water from "+vessel.Name,GUILayout.Height(32)))
            {WitnessPropertyUse(vessel,pen);if(ManagedLivestock.SupplyWater(herd,vessel,vessel.WaterLitres,out _,out var reason))RefreshChangedPossession(vessel);else InventoryFeedback(reason);}
            if(GUILayout.Button("Keep the adult breeding pair together",GUILayout.Height(32)))
            {WitnessPropertyUse(null,pen);herd.Contained=ManagedHerdContained(herd);InvalidateManagedLivestock();if(ManagedLivestock.BeginBreeding(herd,out int count,out var reason))InventoryFeedback(count+" females can begin a normal gestation with adequate food and water.");else InventoryFeedback(reason);}
        }
    }
}
