using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    CampState Camp=>PlayerRules.Camp??(PlayerRules.Camp=new CampState());
    double CampFloor(double x,double z)
    {double visible=VisibleGround(x,z,double.NaN);return double.IsNaN(visible)?Ground(x,z):visible;}
    double CampSurface(double x,double z)=>ExcavatedGround(x,z,CampFloor(x,z));
    CampObject campMenu;bool campGroundMenu,campSleepMenu;
    Possession campPlaceMaterial;CampKind campPlaceKind;LineRenderer campPreview;
    GameObject campGhost;Material campGhostMaterial;
    Vector3 campPlacePoint;bool campPlaceValid;string campPlaceReason="";
    double campUpdateAt;bool campSleeping,campResting;double campSleepHealth;
    int campPointerConsumedFrame=-1;
    double campHammerReady;
    CampObject sleepingBed;
    bool CampUiOpen=>campMenu!=null||campGroundMenu||campSleepMenu||campPlansOpen;
    bool CampBusy=>CampUiOpen||campPlaceMaterial!=null||blueprintPlacement!=null||blueprintJob!=null||campSleeping||campResting;
    public double CampTimeRate=>campResting?LocalSceneDelta/Math.Max(.001,Time.unscaledDeltaTime):campSleeping?32:1;
    double campGroundAt;Vector3 campGroundEye,campGroundDirection,campGroundPoint;LocalTerrainSample campGroundSample;bool campGroundHit;
    bool CampGround(out Vector3 point,out LocalTerrainSample sample,bool refresh=false)
    {
        var ray=new Ray(view.transform.localPosition,view.transform.forward);point=default;sample=default;
        if(!refresh&&Time.unscaledTimeAsDouble<campGroundAt&&(ray.origin-campGroundEye).sqrMagnitude<.0025f&&Vector3.Dot(ray.direction,campGroundDirection)>.9998f){point=campGroundPoint;sample=campGroundSample;return campGroundHit;}
        campGroundAt=Time.unscaledTimeAsDouble+.1;campGroundEye=ray.origin;campGroundDirection=ray.direction;campGroundHit=false;campGroundPoint=default;campGroundSample=default;
        if(ray.direction.y>-.015f)return false;float previous=0;
        for(float t=.2f;t<=4+(float)humanCamera.Distance;t+=.2f)
        {
            var p=ray.GetPoint(t);double x=p.x+originX,z=p.z+originZ;double floor=PlayerCampGround(x,z);
            if(p.y>floor){previous=t;continue;}
            float lo=previous,hi=t;for(int i=0;i<5;i++){float mid=(lo+hi)*.5f;var q=ray.GetPoint(mid);if(q.y>PlayerCampGround(q.x+originX,q.z+originZ))lo=mid;else hi=mid;}
            p=ray.GetPoint(hi);x=p.x+originX;z=p.z+originZ;p.y=(float)PlayerCampGround(x,z);
            if(Vector3.Distance(PlayerFeet(),p)>3)return false;
            if(TraceCombatObstacle(new Ray(view.transform.position,view.transform.forward),Math.Max(0,hi-.06f),checkGround:false)!=null)return false;
            point=campGroundPoint=p;sample=campGroundSample=walkingPatch.Sample(frame.Position(x,z));campGroundHit=true;return true;
        }
        return false;
    }
    bool CampGrassAvailable(Vector3 point,LocalTerrainSample sample,bool npc=false)
    {
        if(!npc&&PlayerInCave()||sample.Underwater||sample.Cover.Grasses.Length<=.08)return false;
        double x=point.x+originX,z=point.z+originZ;if(CampGroundClearing(x,z)>.6)return false;double gx=CampFloor(x+.5,z)-CampFloor(x-.5,z),gz=CampFloor(x,z+.5)-CampFloor(x,z-.5);
        return sample.Cover.Grasses.Length*GroundFlora.GrassSlopeAdmission(1/Math.Sqrt(1+gx*gx+gz*gz))>.08;
    }
    CampObject AimedCamp(out float distance)
    {
        distance=3.5f+(float)humanCamera.Distance;CampObject best=null;if(!Ready)return null;
        var ray=new Ray(view.transform.localPosition,view.transform.forward);
        foreach(var c in Camp.Objects)
        {
            if(!PlayerCampSpace(c)||(c.Position-Position).Length*frame.RadiusM>(IsBlueprint(c)?12:6))continue;
            if(IsBlueprint(c)){if(BlueprintRay(c,ray,out float hit)&&hit<distance){distance=hit;best=c;}continue;}
            if(c.Kind==CampKind.FrameWood)
            {
                if(FrameRaySegment(ray,FrameStart(c),FramePoint(c,1),(float)c.Materials[0].WidthM*.5f+.055f,out float contact,out _)&&contact<distance&&InventoryReach(ray.GetPoint(contact))){distance=contact;best=c;}
                continue;
            }
            TerrainHandoff.Coordinates(frame,c.Position,out double x,out double z);float floor=(float)CampObjectFloor(c,x,z),height=c.Kind==CampKind.Stake?(float)(c.Materials[0].HeightM-c.EmbedM):c.Kind==CampKind.Bedding?(float)c.BeddingDepthM+.1f:.35f;
            var center=new Vector3((float)(x-originX),floor+height*.5f,(float)(z-originZ));var bounds=new Bounds(center,c.Kind==CampKind.Stake?new Vector3(.2f,height+.08f,.2f):c.Kind==CampKind.Bedding?new Vector3(1,Mathf.Max(.1f,height),2):new Vector3(.95f,height,.95f));
            if(c.Kind==CampKind.WildPlantPatch)bounds=new Bounds(new Vector3(center.x,floor+.3f,center.z),new Vector3((float)WildPlantPatches.RadiusM*2,.65f,(float)WildPlantPatches.RadiusM*2));
            if(c.Kind==CampKind.CropPatch){var b=c.Crops.Outline.Bounds;bounds=new Bounds(new Vector3(center.x+(float)(b.minX+b.maxX)*.5f,floor+.5f,center.z+(float)(b.minZ+b.maxZ)*.5f),new Vector3((float)(b.maxX-b.minX),1.25f,(float)(b.maxZ-b.minZ)));}
            if(c.Kind==CampKind.Bedding)
            {
                var rotation=campVisuals.TryGetValue(c.Id,out var visual)?visual.SurfaceRotation:CampSurfaceRotation(c);
                Vector3 right=rotation*Vector3.right*.65f,up=rotation*Vector3.up*(height*.5f+.025f),forward=rotation*Vector3.forward*1.3f;
                bounds=new Bounds(new Vector3((float)(x-originX),floor,(float)(z-originZ))+rotation*(Vector3.up*height*.5f),2*new Vector3(Mathf.Abs(right.x)+Mathf.Abs(up.x)+Mathf.Abs(forward.x),Mathf.Abs(right.y)+Mathf.Abs(up.y)+Mathf.Abs(forward.y),Mathf.Abs(right.z)+Mathf.Abs(up.z)+Mathf.Abs(forward.z)));
            }
            if(bounds.IntersectRay(ray,out float d)&&d<distance&&InventoryReach(ray.GetPoint(d))){distance=d;best=c;}
        }
        return best;
    }
    string CampPrompt(float maximum)
    {
        campPromptRestricted=false;
        if(CampBusy&&blueprintJob==null)return null;var c=AimedCamp(out float d);
        if(c!=null&&d<maximum)campPromptRestricted=(c.Kind==CampKind.Bedding||IsBlueprint(c))&&!PlayerMayUseCamp(c);
        if(IsBlueprint(c)&&d<maximum)return BlueprintPrompt(c);
        if(c?.Kind==CampKind.Deadfall&&d<maximum)return DeadfallPrompt(c);
        if(c?.Kind==CampKind.WildPlantPatch&&d<maximum)return WildPatchPrompt(c);
        if(c?.Kind==CampKind.CropPatch&&d<maximum)return CropPrompt(c);
        if(c?.Copper!=null&&d<maximum)return CopperWorkshopPrompt(c);
        if(c!=null&&d<maximum)return c.Kind==CampKind.Fire?QuickFirePrompt(c):(c.Kind==CampKind.FrameWood?"Frame wood - "+FrameSummary(c):c.Kind==CampKind.Stake?(FrameRules.Fork(c.Materials[0])?"Forked post - ":"Planted stick - ")+c.EmbedM.ToString("0.00")+" m embedded":"Bedding - "+(c.BeddingDepthM*100).ToString("0")+" cm")+"  [E]";
        if(maximum<float.MaxValue||!CampGround(out var point,out var s)||!CampGrassAvailable(point,s))return null;
        if(AimedNature(out _)!=null||AimedCorpse(out _)!=null||AimedWater(maximum)!=null)return null;
        return "Grass and ground materials  [E]";
    }
    bool TryCampInteract(float maximum)
    {
        var c=AimedCamp(out float d);if(c!=null&&d<maximum){if(IsBlueprint(c))return BlueprintInteract(c);if(c.Kind==CampKind.Deadfall)return InteractDeadfall(c);if(c.Kind==CampKind.Fire){if(ActiveKeyboard?.shiftKey.isPressed==true){campMenu=c;CaptureMouse();return true;}return QuickFireAction(c);}if(c.Kind==CampKind.Bedding&&CampRules.Bedding(Inventory.QuickHeld)){AddCampMaterial(c,Inventory.QuickHeld);return true;}campMenu=c;CaptureMouse();return true;}
        if(AimedNature(out _)!=null||AimedCorpse(out _)!=null||AimedWater(maximum)!=null)return false;
        if(maximum<float.MaxValue||!CampGround(out var point,out var sample,true)||!CampGrassAvailable(point,sample))return false;
        campGroundMenu=true;CaptureMouse();return true;
    }
    bool HandleCampKeys(Keyboard k)
    {
        if(activeWatercraft!=null&&!inventoryOpen&&k.eKey.wasPressedThisFrame){LeaveWatercraft();return true;}
        if(HandleBlueprintKeys(k))return true;
        if(blueprintJob!=null&&k.escapeKey.wasPressedThisFrame){CancelBlueprintWork();return true;}
        if(campSleeping||campResting){if(k.escapeKey.wasPressedThisFrame||k.spaceKey.wasPressedThisFrame||campResting&&(k.wKey.wasPressedThisFrame||k.aKey.wasPressedThisFrame||k.sKey.wasPressedThisFrame||k.dKey.wasPressedThisFrame||k.eKey.wasPressedThisFrame))WakeCamp(campResting?"You stop waiting.":"You wake up.");return true;}
        if(CampUiOpen){if(k.escapeKey.wasPressedThisFrame){campMenu=null;campGroundMenu=campSleepMenu=false;CaptureMouse();}return true;}
        if(campPlaceMaterial!=null)
        {
            bool primary=Mouse.current?.leftButton.wasPressedThisFrame==true,secondary=Mouse.current?.rightButton.wasPressedThisFrame==true;
            if(primary||secondary)campPointerConsumedFrame=Time.frameCount;
            if(k.escapeKey.wasPressedThisFrame||secondary){CancelCampPlacement();return true;}
            if(primary){if(campPlaceKind==CampKind.FrameWood)FramePlacementClick();else if(campPlaceValid)ConfirmCampPlacement();else InventoryFeedback(campPlaceReason);}return true;
        }
        if(!inventoryOpen&&k.zKey.wasPressedThisFrame){campSleepMenu=true;CaptureMouse();return true;}return false;
    }
    void BeginCampPlacement(Possession material,CampKind kind)
    {
        if(PlayerInCave()&&kind!=CampKind.Fire&&kind!=CampKind.Bedding){InventoryFeedback("Only a hearth or loose bedding can be placed inside a cave.");return;}
        CancelCampPlacement();frameFirst=null;frameDraft=null;campPlacementYaw=heading;framePlacementRoll=0;
        CancelItemCharge();CancelWorldToolWork();PauseItemCraft(ActiveItemCraft);campMenu=null;campGroundMenu=campSleepMenu=false;
        campPlaceMaterial=material;campPlaceKind=kind;SetInventoryOpen(false);
        var root=new GameObject("Material placement footprint");root.layer=30;root.transform.SetParent(transform,false);campPreview=root.AddComponent<LineRenderer>();campPreview.useWorldSpace=false;campPreview.loop=true;campPreview.positionCount=48;campPreview.widthMultiplier=.022f;
        campPreview.sharedMaterial=new Material(Resources.Load<Shader>("WorldGenCampPlacement"));campPreview.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;UpdateCampPlacement();
        campGhostMaterial=new Material(Resources.Load<Shader>("WorldGenCampPlacement"));
        if(kind==CampKind.Stake||kind==CampKind.FrameWood||kind==CampKind.Deadfall)campGhost=CreatePossessionVisual(material,30);
        else {campGhost=new GameObject("Loose material placement ghost",typeof(MeshFilter),typeof(MeshRenderer));campGhost.GetComponent<MeshFilter>().sharedMesh=kind==CampKind.Bedding?LocalScatterMeshes.BuildCampMat(.025f,false,1):LocalScatterMeshes.BuildCampAsh(.42f);}
        campGhost.layer=30;campGhost.transform.SetParent(transform,false);
        foreach(var renderer in campGhost.GetComponentsInChildren<MeshRenderer>()){renderer.sharedMaterials=Enumerable.Repeat(campGhostMaterial,renderer.sharedMaterials.Length).ToArray();renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;}
        UpdateCampPlacement();
    }
    void UpdateCampPlacement()
    {
        if(campPlaceMaterial==null||campPreview==null)return;
        if(campPlaceKind==CampKind.FrameWood){UpdateFramePlacement();return;}
        campPlaceValid=CampGround(out campPlacePoint,out var sample);campPlaceReason="Aim at reachable ground.";
        campPreview.enabled=campGroundHit;
        if(campPlaceValid)
        {
            double x=campPlacePoint.x+originX,z=campPlacePoint.z+originZ;
            double grade=Math.Max(Math.Abs(PlayerCampGround(x+.4,z)-PlayerCampGround(x-.4,z)),Math.Abs(PlayerCampGround(x,z+.4)-PlayerCampGround(x,z-.4)))/.8;
            if(!PlayerInCave()&&sample.Underwater){campPlaceValid=false;campPlaceReason="Cannot place this in water.";}
            else if(grade>(campPlaceKind==CampKind.Stake?1.1:.35)){campPlaceValid=false;campPlaceReason="Choose flatter ground.";}
            else if(campPlaceKind==CampKind.Stake&&(sample.Ground.DepthM<.035||CurrentWeather.TemperatureC< -4)){campPlaceValid=false;campPlaceReason="This ground is too rocky or frozen to plant the stick.";}
            foreach(var c in Camp.Objects)
            {if(IsBlueprint(c)||!PlayerCampSpace(c))continue;double distance=(c.Position-frame.Position(x,z)).Length*frame.RadiusM;if(distance<(c.Kind==CampKind.Bedding||campPlaceKind==CampKind.Bedding?1.15:.25)){campPlaceValid=false;campPlaceReason="Leave room around the existing placed materials.";break;}}
        }
        if(campPlaceValid){string reason=CaveCampPlacementReason(campPlacePoint.x+originX,campPlacePoint.z+originZ,campPlaceKind);if(reason.Length>0){campPlaceValid=false;campPlaceReason=reason;}}
        var color=campPlaceValid?new Color(.32f,.8f,.5f):new Color(.95f,.3f,.2f);campPreview.sharedMaterial.SetColor("_BaseColor",color);
        if(campGhost!=null){campGhost.SetActive(campGroundHit);campGhost.transform.localPosition=campPlacePoint+Vector3.up*.015f;campGhost.transform.localRotation=Quaternion.Euler(0,campPlacementYaw,0);color.a=.22f;campGhostMaterial.SetColor("_BaseColor",color);}
        for(int i=0;i<48;i++){float a=i*Mathf.PI/24;float rx=campPlaceKind==CampKind.Bedding?.5f:campPlaceKind==CampKind.Stake?.075f:.45f,rz=campPlaceKind==CampKind.Bedding?1:rx;var p=campPlacePoint+new Vector3(Mathf.Sin(a)*rx,0,Mathf.Cos(a)*rz);double previewFloor=PlayerCampGround(p.x+originX,p.z+originZ);p.y=(float)(double.IsFinite(previewFloor)?previewFloor:campPlacePoint.y)+.035f;campPreview.SetPosition(i,p);}
    }
    void CancelCampPlacement()
    {
        campPlaceMaterial=null;frameFirst=null;frameDraft=null;frameHover=null;if(campPreview!=null){Destroy(campPreview.sharedMaterial);Destroy(campPreview.gameObject);campPreview=null;}
        if(campGhost!=null){if(campPlaceKind==CampKind.Stake||campPlaceKind==CampKind.FrameWood||campPlaceKind==CampKind.Deadfall)DestroyInventoryVisual(campGhost);else{var mesh=campGhost.GetComponent<MeshFilter>().sharedMesh;Destroy(mesh);Destroy(campGhost);}campGhost=null;}
        if(campGhostMaterial!=null){Destroy(campGhostMaterial);campGhostMaterial=null;}
    }
    Possession TakeCampMaterial(Possession source)
    {
        RefreshInventoryNearby(true);if(!AccessiblePossession(source))return null;
        if(Inventory.Crafts.Any(j=>PortableCrafting.Affects(j,source.Id))){InventoryFeedback("Finish or cancel the work on this material first.");return null;}
        if(Inventory.Find(source.Id)==null&&!MovePossession(source.Id,PossessionPlace.Ground))return null;
        var p=Inventory.Find(source.Id);if(p==null)return null;RemoveDroppedBody(p.Id);Inventory.Items.Remove(p);inventoryNearbyAt=0;return p;
    }
    void ConfirmCampPlacement()
    {
        if(!campPlaceValid||campPlaceMaterial==null)return;var p=TakeCampMaterial(campPlaceMaterial);if(p==null){CancelCampPlacement();return;}
        double x=campPlacePoint.x+originX,z=campPlacePoint.z+originZ;var s=walkingPatch.Sample(frame.Position(x,z));
        var c=new CampObject{Kind=campPlaceKind,Position=frame.Position(x,z),Heading=campPlacementYaw,SoilDepthM=s.Ground.DepthM,SoilFirmness=.8+s.Ground.Gravel,EmbedM=campPlaceKind==CampKind.Stake?Math.Min(.035,s.Ground.DepthM):0,Wetness=Math.Min(.8,CurrentWeather.RainMmPerHour*.12),LastSimulatedSeconds=Camp.SimulatedSeconds};
        StampCampInterior(c,x,z,campPlacePoint.y);CampRules.Add(c,p);Camp.Objects.Add(c);CancelCampPlacement();frameDirty=true;campUpdateAt=0;UpdateCamp();InventoryFeedback(c.Kind==CampKind.Deadfall?"Trigger placed. Add a broad stone and food bait, then set the deadfall.":c.Kind==CampKind.Stake?"Stick planted. Strike it with a rock to drive it deeper.":c.Kind==CampKind.Fire?"Tinder placed. Add kindling and fuel before lighting.":"Bedding material spread.");
    }
    void AddCampMaterial(CampObject c,Possession p)
    {if(c==null||p==null)return;var owned=TakeCampMaterial(p);if(owned==null)return;CampRules.Add(c,owned);InvalidateCampVisual(c);campUpdateAt=0;}
    bool HammerCamp(Possession rock,Ray ray,float reach)
    {
        if(!StoneCrafting.Rock(rock))return false;var c=AimedCamp(out float distance);if(c==null||c.Kind!=CampKind.Stake)return false;
        var contact=view.transform.position+view.transform.forward*distance;
        Vector3 hand=transform.TransformPoint(PlayerFeet()+Vector3.up*1.05f);var direction=contact-hand;float bodyDistance=direction.magnitude;
        if(bodyDistance>1.65f)return false;Collider own=campVisuals.TryGetValue(c.Id,out var visual)?visual.Root.GetComponent<Collider>():null;
        var obstruction=TraceCombatObstacle(new Ray(hand,direction.normalized),bodyDistance,own);
        if(obstruction!=null&&obstruction.Distance<bodyDistance-.12f)return false;
        double moved=CampRules.Drive(c,rock);frameDirty=true;PlayItemEffect("stone-contact",contact,.5f);ApplyItemImpactWear(rock,3,false);InvalidateCampVisual(c);
        InventoryFeedback(moved>0?"Driven "+(moved*100).ToString("0.0")+" cm; embedded "+c.EmbedM.ToString("0.00")+" m.":"The stick cannot go deeper here.");return true;
    }
    bool StrikeCampStake(Possession rock,bool left)
    {
        if(!StoneCrafting.Rock(rock))return false;var c=AimedCamp(out _);if(c?.Kind!=CampKind.Stake)return false;
        if(Time.unscaledTimeAsDouble<combatGlobalReady||Time.unscaledTimeAsDouble<campHammerReady)return true;
        double delay=Math.Min(.6,.3+.05*Math.Sqrt(rock.MassKg));
        campHammerReady=Time.unscaledTimeAsDouble+delay;
        if(rock.MassKg<.1){CombatCooldown(left,delay);CombatNotice("Use a heavier stone to drive the stick.");return true;}
        if(!SpendCombatStamina(Math.Min(8,2+Math.Sqrt(rock.MassKg))))return true;
        CombatCooldown(left,delay);AnimateViewItem(rock);
        if(!HammerCamp(rock,PlayerAttackRay(),1.65f))CombatNotice("Move closer and aim at the planted wood.");return true;
    }
    void LightCamp(CampObject c)
    {
        RefreshInventoryNearby(true);var drill=CraftAccessible().FirstOrDefault(p=>p.Kind==PossessionKind.HandDrillSet&&p.UseDamage<1);var carriedFire=CraftAccessible().FirstOrDefault(p=>PortableFire.Burning(p)&&(p.Kind!=PossessionKind.EmberCarrier||p.FireFuelKg>=.001));string reason=CampRules.IgniteReason(c,drill!=null||carriedFire!=null||UnlimitedResources);
        if(reason.Length>0){InventoryFeedback(reason);return;}campMenu=null;CaptureMouse();
        if(UnlimitedResources||c.EmberSeconds>0){CampRules.Ignite(c,true);InvalidateCampVisual(c);return;}
        if(carriedFire!=null)
        {
            BeginWorldToolWork(carriedFire,"Carrying live fire into tinder",60,()=>{if(Camp.Objects.Contains(c)&&PortableFire.Ignite(c,carriedFire)){InvalidateCampVisual(c);InventoryFeedback("The tinder catches from the carried fire.");}});return;
        }
        if(Inventory.Find(drill.Id)==null&&!MovePossession(drill.Id,PossessionPlace.Ground))return;
        BeginWorldToolWork(drill,"Working a hand drill into tinder",480,()=>{if(Camp.Objects.Contains(c)&&CampRules.IgniteReason(c,true).Length==0){CampRules.Ignite(c,true);InvalidateCampVisual(c);InventoryFeedback("The tinder catches. Feed the fire with dry wood.");}});
    }
    void RemoveCamp(CampObject c)
    {
        AdvanceCopperWorkshop(c);string copperReason=CopperDismantleReason(c);if(copperReason.Length>0){InventoryFeedback(copperReason);return;}
        if(c.Burning||c.EmberSeconds>0){InventoryFeedback("Extinguish and cool the fire first.");return;}
        WitnessPropertyUse(null,c);c.TrapArmed=false;
        if(c.Kind==CampKind.FrameWood){foreach(var p in c.Materials)DropFrameMaterial(c,p,true);foreach(var j in c.FrameJoints)foreach(var p in j.Bindings)DropFrameBinding(c,j,p);}
        else if(IsBlueprint(c)){CancelBlueprintWork();ReleaseBlueprintMaterials(c);}
        else foreach(var p in c.Materials.Concat(c.CookingItems).Concat(c.Copper?.OwnedMaterials()??Enumerable.Empty<Possession>())){p.Position=c.Position;p.Place=PossessionPlace.Ground;p.ContainerId="";p.CampOwner="";p.InFlight=false;p.GroundVelocity=p.GroundSpin=new V();p.GroundOffsetM=.06;p.CaveSystemId=c.CaveSystemId;p.CaveFloorElevationM=c.CaveFloorElevationM;p.GroundMoving=true;Inventory.Items.Add(p);}
        if(c.Blueprint!=null)watercraftHydro.Remove(c.Blueprint);c.Materials.Clear();Camp.Objects.Remove(c);InvalidateCampVisual(c);frameDirty=true;RefreshFrameStructure();campMenu=null;inventoryNearbyAt=0;CaptureMouse();
    }
    void GatherCampGrass()
    {
        if(!CampGround(out var point,out var s,true)||!CampGrassAvailable(point,s)){InventoryFeedback("No suitable grass within reach.");return;}
        var at=frame.Position(point.x+originX,point.z+originZ);var record=ToolResource("grass-"+GroundWorkKey(at));
        int year=ForageYear;if(record.HarvestYear!=year){record.HarvestYear=year;record.Harvests=0;}
        if(record.Harvests>=3){InventoryFeedback("This small patch has already been gathered.");return;}
        record.Harvests++;var p=PortableTechnology.Create(PossessionKind.DryGrass,at);ReceiveToolMaterial(p);campGroundMenu=false;CaptureMouse();
    }
}
