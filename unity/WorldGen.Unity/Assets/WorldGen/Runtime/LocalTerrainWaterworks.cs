using System;
using System.Collections.Generic;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    readonly Dictionary<string,Animal> weirFish=new Dictionary<string,Animal>();
    readonly List<string> releasedWeirs=new List<string>();
    double waterworksAt;
    bool WaterworksSite(CampBlueprint plan,Vector3 centre,float yaw,out string reason)
    {
        reason="";if(plan.Design!=CampDesign.FishWeir)return true;
        var rotation=Quaternion.Euler(0,yaw,0);double datum=CampFloor(centre.x+originX,centre.z+originZ);plan.FloorHeights=new double[9];int slot=0;
        foreach(float x in new[]{-.5f,0,.5f})foreach(float z in new[]{-.5f,0,.5f})
        {
            var point=centre+rotation*new Vector3(x*(float)plan.WidthM,0,z*(float)plan.DepthM);double px=point.x+originX,pz=point.z+originZ;
            var sample=walkingPatch.Sample(frame.Position(px,pz));var water=SampleMotionWater(px,pz);double ground=CampFloor(px,pz),depth=water.Surface-ground;
            if(!MesolithicWaterworks.WeirWater(sample.WaterKind,depth)){reason="Set the weir at a river or lake margin in water 12–75 cm deep.";return false;}
            plan.FloorHeights[slot++]=ground-datum;
        }
        var centreWorld=transform.TransformPoint(centre+Vector3.up*.45f);
        if(Physics.OverlapBoxNonAlloc(centreWorld,new Vector3((float)plan.WidthM*.5f,.45f,(float)plan.DepthM*.5f),watercraftContacts,transform.rotation*rotation,1<<ScatterSolidLayer,QueryTriggerInteraction.Ignore)>0)
        {reason="Leave room for the weir around rocks, trees and structures.";return false;}
        return true;
    }
    bool ActiveWeir(CampObject camp)
        =>camp?.Blueprint?.Design==CampDesign.FishWeir&&CampBlueprints.Complete(camp.Blueprint)&&HumanLocalLife.Angle(camp.Position,Position)*frame.RadiusM<180;
    void UpdateWaterworks()
    {
        UpdateDugoutLaunch();
        if(!Ready||paused||mapOpen||ecologyOpen||chatOpen||Time.unscaledTimeAsDouble<waterworksAt)return;
        waterworksAt=Time.unscaledTimeAsDouble+.75;releasedWeirs.Clear();
        foreach(var held in weirFish)
        {
            var fish=held.Value;CampObject trap=null;foreach(var camp in Camp.Objects)if(camp.Id==held.Key){trap=camp;break;}
            if(fish.Root==null||fish.Dead||!animals.TryGetValue(fish.Spawn.Id,out var current)||current!=fish||!ActiveWeir(trap))
            {fish.FishingTethered=false;releasedWeirs.Add(held.Key);}
        }
        foreach(string key in releasedWeirs)weirFish.Remove(key);
        foreach(var trap in Camp.Objects)
        {
            if(!ActiveWeir(trap)||weirFish.ContainsKey(trap.Id))continue;
            TerrainHandoff.Coordinates(frame,trap.Position,out double tx,out double tz);double angle=trap.Heading*Math.PI/180,s=Math.Sin(angle),c=Math.Cos(angle);
            var pocket=MesolithicWaterworks.CatchOffset(trap.Blueprint);double ax=tx+c*pocket.X+s*pocket.Z,az=tz-s*pocket.X+c*pocket.Z;
            var trapWater=SampleMotionWater(ax,az);var habitat=walkingPatch.Sample(frame.Position(ax,az));
            if(!MesolithicWaterworks.WeirWater(habitat.WaterKind,trapWater.Surface-CampFloor(ax,az)))continue;
            foreach(var fish in animals.Values)
            {
                if(fish.Dead||fish.FishingTethered||fish.Root==null||fish.Spawn.Profile.medium!="water")continue;
                var taxon=AnimalTaxon(fish);
                if(taxon!=null?(taxon.Provides&Food.Fish)==0:fish.Spawn.Profile.slug.IndexOf("fish",StringComparison.OrdinalIgnoreCase)<0)continue;
                double dx=fish.X-tx,dz=fish.Z-tz,lx=c*dx-s*dz,lz=s*dx+c*dz;
                if(Math.Abs(lx)>trap.Blueprint.WidthM*.15||lz<trap.Blueprint.DepthM*.1||lz>trap.Blueprint.DepthM*.43)continue;
                var water=SampleMotionWater(fish.X,fish.Z);
                if(!MesolithicWaterworks.CanIntercept(trap.Blueprint,lx,lz,fish.MassKg,water.Surface-CampFloor(fish.X,fish.Z)))continue;
                fish.FishingTethered=true;fish.FishingAnchor=frame.Position(ax,az);fish.FishingReach=Math.Max(.18,Math.Min(trap.Blueprint.WidthM*.12,trap.Blueprint.DepthM*.13));
                weirFish.Add(trap.Id,fish);break;
            }
        }
    }
    string WeirCatchStatus(CampObject trap)
        =>trap!=null&&weirFish.TryGetValue(trap.Id,out var fish)&&fish.Root!=null&&!fish.Dead?"A fish is held in the woven pocket.":"No fish is held. The weir catches fish that enter its pocket.";
    void LandWeirFish(CampObject trap)
    {
        if(trap==null||!weirFish.TryGetValue(trap.Id,out var fish)||fish.Root==null||fish.Dead){InventoryFeedback("The weir has no live catch.");return;}
        if(HumanLocalLife.Angle(trap.Position,Position)*frame.RadiusM>4){InventoryFeedback("Move within four metres of the weir to retrieve its catch.");return;}
        // Retrieve this exact animal through the existing whole-corpse flow.
        // Search and processing determine its real harvestable yield afterward.
        TakeWeirFish(trap,frame.Position(motion.X-Math.Sin(heading*Math.PI/180)*.65,motion.Z-Math.Cos(heading*Math.PI/180)*.65),out _);inventoryNearbyAt=0;
        InventoryFeedback("Fish retrieved. Search the catch to collect it.");
    }
    bool TakeWeirFish(CampObject trap,V landing,out Animal fish)
    {
        fish=null;if(trap==null||!weirFish.TryGetValue(trap.Id,out var held)||held.Root==null||held.Dead)return false;
        fish=held;fish.FishingTethered=false;weirFish.Remove(trap.Id);
        TerrainHandoff.Coordinates(frame,landing,out fish.X,out fish.Z);fish.Planet=landing;fish.GroundY=Ground(fish.X,fish.Z);fish.CorpseHeightOffset=.15;
        fish.Root.transform.localPosition=new Vector3((float)(fish.X-originX),(float)fish.GroundY+.15f,(float)(fish.Z-originZ));
        fish.Health=0;BeginAnimalCorpse(fish,Vector3.zero);RememberAnimal(fish,true);return true;
    }
}
