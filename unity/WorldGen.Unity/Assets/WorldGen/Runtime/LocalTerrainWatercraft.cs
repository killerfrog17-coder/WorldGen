using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using WorldGen.Core;
using WorldGen.Presentation;
public sealed partial class LocalTerrainExplorer
{
    CampObject activeWatercraft;bool watercraftRestored;
    sealed class WatercraftHydrostatics {public int Revision;public double Mass,Plane,Height;public bool Complete;}
    readonly System.Collections.Generic.Dictionary<CampBlueprint,WatercraftHydrostatics> watercraftHydro=new System.Collections.Generic.Dictionary<CampBlueprint,WatercraftHydrostatics>();
    WatercraftHydrostatics WatercraftShape(CampObject c)
    {var p=c.Blueprint;if(!watercraftHydro.TryGetValue(p,out var shape)||shape.Revision!=p.Revision){shape=new WatercraftHydrostatics{Revision=p.Revision,Mass=c.MassKg,Plane=PrimitiveWatercraft.Waterplane(c),Height=PrimitiveWatercraft.Height(c),Complete=CampBlueprints.Complete(p)&&p.Parts.All(part=>part.Weathering<.65)};watercraftHydro[p]=shape;}return shape;}
    double WatercraftDraft(CampObject c,double load){var shape=WatercraftShape(c);return Math.Max(.035,(shape.Mass+Math.Max(0,load))/(1000*shape.Plane));}
    readonly Collider[] watercraftContacts=new Collider[32];
    static readonly (double,double)[] watercraftCorners={(-.45,-.45),(-.45,.45),(.45,-.45),(.45,.45)};
    bool WatercraftUsable(CampObject c)
    {if(!PrimitiveWatercraft.Boat(c))return false;var shape=WatercraftShape(c);return shape.Complete&&WatercraftLoad<=Math.Max(0,1000*shape.Plane*(shape.Height-.12)-shape.Mass);}
    CombatObstacle HeavyLimbTarget()=>TraceCombatObstacle(new Ray(view.transform.position,view.transform.forward),3+(float)humanCamera.Distance);
    string HeavyLimbReason()
    {var tree=HeavyLimbTarget();if(tree==null||!tree.Tree||!InventoryReach(transform.InverseTransformPoint(tree.Point))||tree.Source.HeightM<8)return "Look at a reachable trunk of a tree at least eight metres tall.";return ToolResource("tree-"+tree.Source.Id.ToString("x16")).Branches>=3?"The reachable limbs have already been gathered.":"";}
    void CutHeavyLimb(Possession axe)
    {
        if(axe==null||(PortableTechnology.Capabilities(axe)&CraftCapability.Chop)==0||axe.UseDamage>=1)return;
        string why=HeavyLimbReason();if(why.Length>0){InventoryFeedback(why);return;}var tree=HeavyLimbTarget().Source;var record=ToolResource("tree-"+tree.Id.ToString("x16"));
        BeginWorldToolWork(axe,"Cutting a thick reachable limb",axe.Kind==PossessionKind.StoneAxe||axe.Kind==PossessionKind.StoneAdze?1800:7200,()=>{if(record.Branches>=3||(tree.Position-Position).Length*frame.RadiusM>4){InventoryFeedback("The reachable limb is no longer available.");return;}record.Branches++;var branch=WoodCrafting.Branch(new ScatterInstance{Kind=ScatterKind.Branch,Position=tree.Position,WidthM=Math.Min(2.2,Math.Max(1.6,tree.HeightM*.1)),HeightM=Math.Min(.14,.12+tree.HeightM*.001),Variant=0});branch.Id="heavy-limb-"+Guid.NewGuid().ToString("N");branch.NaturalId=0;branch.Position=Position;ReceiveToolMaterial(branch);});inventoryContext=null;
    }
    string DugoutLogReason(Possession tool)
    {
        if(tool==null||(tool.Kind!=PossessionKind.StoneAxe&&tool.Kind!=PossessionKind.StoneAdze)||tool.UseDamage>=.8||tool.EdgeSharpness<.2)return "Use a sound, sharp stone axe or adze.";
        var target=HeavyLimbTarget();
        if(target==null||!target.Tree||target.Source.Kind!=ScatterKind.GeneratedTree||!InventoryReach(transform.InverseTransformPoint(target.Point)))return "Look at the reachable lower trunk of a mature generated tree.";
        var tree=target.Source;var morphology=new TreeMorphology(tree.Variant);
        if(morphology.Form!=TreeGrowthForm.BroadCrown&&morphology.Form!=TreeGrowthForm.NeedleCrown)return "Choose a solid timber tree rather than a cane, fern or succulent.";
        double diameter=tree.WidthM*morphology.TrunkRadius*2,length=Math.Min(5.5,tree.HeightM*morphology.CrownBase*.85);
        if(diameter<.65||length<3)return "A canoe log needs at least 65 cm of trunk diameter and three metres of clear timber.";
        if(inventoryCollected.Contains(tree.Id))return "This timber has already been harvested.";
        return "";
    }
    void CutDugoutLog(Possession tool)
    {
        string reason=DugoutLogReason(tool);if(reason.Length>0){InventoryFeedback(reason);return;}
        var tree=HeavyLimbTarget().Source;var morphology=new TreeMorphology(tree.Variant);
        double diameter=tree.WidthM*morphology.TrunkRadius*2,length=Math.Min(5.5,tree.HeightM*morphology.CrownBase*.85);
        double work=14400*(diameter/.65)*(length/3)*(.7+.6*morphology.HardnessIndex);
        BeginWorldToolWork(tool,"Felling and hewing a canoe log",work,()=>
        {
            if(inventoryCollected.Contains(tree.Id)||tool.UseDamage>=.8||HumanLocalLife.Angle(tree.Position,Position)*frame.RadiusM>tree.WidthM*morphology.TrunkRadius+4)
            {InventoryFeedback("The timber is no longer available within reach.");return;}
            var log=WoodCrafting.Branch(new ScatterInstance{Kind=ScatterKind.Branch,Position=Position,WidthM=length,HeightM=diameter,Variant=0});
            log.Id="canoe-log-"+tree.Id.ToString("x16");log.NaturalId=tree.Id;log.WoodSoundness=.95;log.WoodStraightness=.9;
            log.MassKg=Math.PI*diameter*diameter*.25*length*morphology.WoodDensityKgM3;log.Tint=morphology.Heartwood;
            log.AppearanceSeed=tree.Variant;log.AppearanceSpecies="";string timberSpecies="Generated timber";
            var flora=terrain.FloraRegion(walkingPatch.CommunityCell(tree.Position));
            foreach(var species in flora.Trees)if(species.MorphologyCode==(tree.Variant&~7)){timberSpecies=species.Name;break;}
            log.MaterialOrigins=new System.Collections.Generic.List<MaterialOrigin>{new MaterialOrigin{Species=timberSpecies,Seed=tree.Variant}};
            log.CellsWide=Math.Max(1,(int)Math.Ceiling(diameter/.1));log.CellsHigh=Math.Max(1,(int)Math.Ceiling(length/.1));
            // Leave the actual heavy timber at the worksite. Never stow or hold
            // it automatically; construction can draw from nearby ground stock.
            log.Place=PossessionPlace.Ground;log.ContainerId="";SetCraftWorkArea(log);log.GroundOffsetM+=diameter*.5;log.GroundMoving=false;
            Inventory.Items.Add(log);inventoryCollected.Add(tree.Id);Inventory.CollectedNatural.Add(tree.Id);
            RememberFelledTree(tree.Id);QueueNaturalScatterRemoval(tree.Id);canopySourceRevision++;nextCanopyBuild=0;solidRefreshAt=0;natureRefreshAt=0;inventoryNearbyAt=0;
            var record=ToolResource("tree-"+tree.Id.ToString("x16"));record.Branches=3;record.Bark=2;record.Harvests=1;
            ApplyItemImpactWear(tool,48,false);InventoryFeedback("The "+length.ToString("0.0")+" m timber lies here ("+log.MassKg.ToString("0")+" kg). Use it as nearby construction stock.");
        });inventoryContext=null;
    }
    double WatercraftLoad=>70*Math.Pow((humanPlayer?.Definition.EyeHeight??1.65f)/1.65,3)+Inventory.CarriedMassKg;
    double WatercraftFloor(CampObject c,double x,double z)
    {var water=SampleMotionWater(x,z);double ground=CampFloor(x,z);return double.IsFinite(water.Surface)&&water.Surface>ground?Math.Max(ground,water.Surface-WatercraftDraft(c,activeWatercraft==c?WatercraftLoad:0)):ground;}
    double BlueprintPlacementFloor(double x,double z)
    {double ground=CampFloor(x,z);if(blueprintPlacement==null||!PrimitiveWatercraft.Design(blueprintPlacement.Design))return ground;var water=SampleMotionWater(x,z);return double.IsFinite(water.Surface)?Math.Max(ground,water.Surface):ground;}
    bool WatercraftSite(CampBlueprint p,Vector3 center,float yaw,out string reason)
    {
        reason="";p.FloorHeights=new double[9];var rotation=Quaternion.Euler(0,yaw,0);double datum=double.NaN,low=double.PositiveInfinity,high=double.NegativeInfinity;bool allDry=true,allWet=true;
        foreach(float x in new[]{-.5f,0,.5f})foreach(float z in new[]{-.5f,0,.5f})
        {var at=center+rotation*new Vector3(x*(float)p.WidthM,0,z*(float)p.DepthM);var water=SampleMotionWater(at.x+originX,at.z+originZ);double depth=water.Surface-CampFloor(at.x+originX,at.z+originZ);
         double ground=CampFloor(at.x+originX,at.z+originZ);low=Math.Min(low,ground);high=Math.Max(high,ground);allDry&=!double.IsFinite(water.Surface)||depth<=.02;
         allWet&=double.IsFinite(water.Surface)&&depth>=.08&&depth<=1.5;
         if(double.IsFinite(water.Surface)&&depth>.02){if(double.IsNaN(datum))datum=water.Surface;else if(Math.Abs(water.Surface-datum)>.2)allWet=false;}}
        if(!allWet&&!(p.Design==CampDesign.DugoutCanoe&&allDry&&high-low<=.25)){reason=p.Design==CampDesign.DugoutCanoe?"Carve the canoe on a dry, gentle bank, or in calm water 8 cm to 1.5 m deep.":"Lay out the watercraft in shallow water, 8 cm to 1.5 m deep.";return false;}
        var blockers=Physics.OverlapBox(transform.TransformPoint(center+Vector3.up*.3f),new Vector3((float)p.WidthM*.5f,.25f,(float)p.DepthM*.5f),transform.rotation*rotation,1<<ScatterSolidLayer,QueryTriggerInteraction.Ignore);
        if(blockers.Length>0){reason="Leave room around rocks, trees and other craft.";return false;}return true;
    }
    void BoardWatercraft(CampObject c)
    {
        if(activeWatercraft!=null||!WatercraftUsable(c)){InventoryFeedback("Finish the hull and seals, and keep the load within its buoyancy.");return;}
        TerrainHandoff.Coordinates(frame,c.Position,out double x,out double z);var water=SampleMotionWater(x,z);
        if(!double.IsFinite(water.Surface)||water.Surface-CampFloor(x,z)<WatercraftDraft(c,WatercraftLoad)+.02){InventoryFeedback("The hull is grounded; it needs slightly deeper water.");return;}
        activeWatercraft=c;PlayerRules.WatercraftId=c.Id;CancelItemCharge();CancelWorldToolWork();CancelBlueprintWork();campMenu=null;CaptureMouse();
        PlaceOnWatercraft(c,x,z);InventoryFeedback("Aboard. W/S paddle, A/D turn, E leave. Hold a paddle to propel the craft.");
    }
    void PlaceOnWatercraft(CampObject c,double x,double z)
    {double floor=WatercraftFloor(c,x,z)+(c.Blueprint.Design==CampDesign.ReedRaft?.4:.08);motion.Place(x,z,floor);survivalSprinting=false;}
    bool WatercraftClear(CampObject c,double x,double z)
    {
        double a=c.Heading*Math.PI/180,s=Math.Sin(a),co=Math.Cos(a),draft=WatercraftDraft(c,WatercraftLoad);
        foreach(var corner in watercraftCorners)
        {double dx=corner.Item1*c.Blueprint.WidthM,dz=corner.Item2*c.Blueprint.DepthM,px=x+co*dx+s*dz,pz=z-s*dx+co*dz;var water=SampleMotionWater(px,pz);if(!double.IsFinite(water.Surface)||water.Surface-CampFloor(px,pz)<draft+.02)return false;}
        var center=transform.TransformPoint(new Vector3((float)(x-originX),(float)(SampleMotionWater(x,z).Surface+.18),(float)(z-originZ)));
        int contacts=Physics.OverlapBoxNonAlloc(center,new Vector3((float)c.Blueprint.WidthM*.45f,.2f,(float)c.Blueprint.DepthM*.45f),watercraftContacts,transform.rotation*Quaternion.Euler(0,(float)c.Heading,0),1<<ScatterSolidLayer,QueryTriggerInteraction.Ignore);
        if(contacts==watercraftContacts.Length)return false;for(int i=0;i<contacts;i++)if(!campVisuals.TryGetValue(c.Id,out var own)||!watercraftContacts[i].transform.IsChildOf(own.Root.transform))return false;
        return true;
    }
    void UpdateWatercraft()
    {
        if(!Ready)return;if(!watercraftRestored){watercraftRestored=true;if(!string.IsNullOrEmpty(PlayerRules.WatercraftId))activeWatercraft=Camp.Objects.FirstOrDefault(c=>c.Id==PlayerRules.WatercraftId&&PrimitiveWatercraft.Boat(c));}
        var c=activeWatercraft;if(c==null)return;
        if(DeathVisible||Spectating){DetachWatercraft();return;}
        if(!Camp.Objects.Contains(c)||!WatercraftUsable(c)){LeaveWatercraft();return;}
        TerrainHandoff.Coordinates(frame,c.Position,out double x,out double z);double dt=Math.Max(0,Math.Min(.1,Time.unscaledDeltaTime));
        if(!paused&&!mapOpen&&!ecologyOpen&&!chatOpen)
        {
            bool controls=!inventoryOpen&&(Application.isFocused||testKeyboard!=null);var k=ActiveKeyboard;
            if(controls&&!inventoryReviewMode){var delta=Mouse.current?.delta.ReadValue()??Vector2.zero;heading+=delta.x*.1f;pitch=Mathf.Clamp(pitch-delta.y*.1f,-85,85);}
            double forward=controls&&k!=null?(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0):0,turn=controls&&k!=null?(k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0):0;
            var paddle=Inventory.Items.FirstOrDefault(p=>p.Kind==PossessionKind.Paddle&&(p.Place==PossessionPlace.RightHand||p.Place==PossessionPlace.LeftHand)&&p.UseDamage<1);
            bool effort=paddle!=null&&Math.Abs(forward)>.01;if(effort&&SurvivalActive&&!SpendCombatStamina(dt*.25))effort=false;
            var water=SampleMotionWater(x,z);double oldHeading=c.Heading;var step=PrimitiveWatercraft.Step(c,dt,forward,turn,water.FlowX,water.FlowZ,effort);
            if(WatercraftClear(c,x+step.X,z+step.Z)){x+=step.X;z+=step.Z;c.Position=frame.Position(x,z);}else{c.Heading=oldHeading;c.BoatVelocityEast=c.BoatVelocityNorth=0;}
        }
        PlaceOnWatercraft(c,x,z);
        if(campVisuals.TryGetValue(c.Id,out var visual)){visual.Root.transform.localPosition=BlueprintOrigin(c);visual.Root.transform.localRotation=Quaternion.Euler(0,(float)c.Heading,0);}
    }
    void DetachWatercraft()
    {if(activeWatercraft!=null)activeWatercraft.BoatVelocityEast=activeWatercraft.BoatVelocityNorth=0;activeWatercraft=null;PlayerRules.WatercraftId="";}
    void LeaveWatercraft()
    {
        var c=activeWatercraft;if(c==null)return;DetachWatercraft();TerrainHandoff.Coordinates(frame,c.Position,out double x,out double z);
        double bx=x,bz=z,best=double.PositiveInfinity;
        for(int i=0;i<12;i++){double a=i*Math.PI/6,px=x+Math.Sin(a)*(c.Blueprint.WidthM*.5+.85),pz=z+Math.Cos(a)*(c.Blueprint.DepthM*.5+.85);var water=SampleMotionWater(px,pz);double ground=CampFloor(px,pz),depth=double.IsFinite(water.Surface)?Math.Max(0,water.Surface-ground):0;if(depth<best){best=depth;bx=px;bz=pz;}}
        var wet=SampleMotionWater(bx,bz);double floor=CampFloor(bx,bz);if(double.IsFinite(wet.Surface)&&wet.Surface>floor+1)floor=wet.Surface-1.1;
        motion.Place(bx,bz,floor);InventoryFeedback("You leave the craft.");
    }
}
