using System;
using System.Collections.Generic;
using UnityEngine;
using WorldGen.Core;

public sealed partial class LocalTerrainExplorer
{
    readonly Dictionary<string,double> laterDoorUse=new Dictionary<string,double>();
    double laterDoorCheckAt;
    static bool LaterDoorInstalled(CampBlueprint plan)
    {
        if(plan==null||plan.BuildingEra<=0)return false;
        foreach(var p in plan.Parts)if(p.Key=="later-door"&&p.WorkSeconds>=3600)
        {double mass=0;foreach(var item in p.Materials)if(item.Kind==PossessionKind.WoodBoard)mass+=item.MassKg;return mass>=24-1e-8;}
        return false;
    }
    bool LaterDoorTarget(float maximum,out CampObject selected)
    {
        selected=null;float nearest=Math.Min(maximum,2.8f);var ray=new Ray(view.transform.localPosition,view.transform.forward);
        foreach(var house in Camp.Objects)
        {
            if(!LaterDoorInstalled(house.Blueprint)||HumanDistance(house.Position,Position)>15)continue;
            var rotation=Quaternion.Euler(0,(float)house.Heading,0);var inverse=Quaternion.Inverse(rotation);var origin=inverse*(ray.origin-BlueprintOrigin(house));var direction=inverse*ray.direction;
            var h=LaterDwellings.DoorHinge(house.Blueprint);var s=LaterDwellings.DoorSpan(house.Blueprint);var hinge=new Vector3((float)h.X,(float)h.Y,(float)h.Z);var span=new Vector3((float)s.X,0,(float)s.Z);var normal=Vector3.Cross(span,Vector3.up).normalized;
            float denominator=Vector3.Dot(direction,normal);if(Math.Abs(denominator)<.00001f)continue;
            float distance=Vector3.Dot(hinge-origin,normal)/denominator;if(distance<0||distance>nearest)continue;
            var at=origin+direction*distance-hinge;float across=Vector3.Dot(at,span)/span.sqrMagnitude;
            if(across<-.04f||across>1.04f||at.y<-.04f||at.y>1.88f)continue;
            if(!BlueprintRay(house,ray,out float first)||first+.12f<distance)continue;
            nearest=distance;selected=house;
        }
        return selected!=null;
    }
    string LaterDoorPrompt(float maximum)
    {
        if(!LaterDoorTarget(maximum,out var house))return null;
        campPromptRestricted=!PlayerMayUseCamp(house);return (house.Blueprint.GateOpen?"Close door":"Open door")+" [E]";
    }
    bool TryLaterDoorInteract(float maximum)
    {
        if(!LaterDoorTarget(maximum,out var house))return false;
        if(!PlayerMayUseCamp(house))WitnessPropertyUse(null,house,false,"another household's doorway");
        house.Blueprint.GateOpen=!house.Blueprint.GateOpen;house.Blueprint.Revision++;laterDoorUse[house.Id]=Time.unscaledTimeAsDouble;InvalidateCampVisual(house);campUpdateAt=0;
        InventoryFeedback(house.Blueprint.GateOpen?"Opened the door.":"Closed the door.");return true;
    }
    void UpdateLaterDoors()
    {
        double now=Time.unscaledTimeAsDouble;if(closed||paused||now<laterDoorCheckAt||Camp==null)return;laterDoorCheckAt=now+.2;
        foreach(var house in Camp.Objects)
        {
            if(!LaterDoorInstalled(house.Blueprint)||house.NpcGroup==0||HumanDistance(house.Position,Position)>250)continue;
            var p=LaterDwellings.DoorHinge(house.Blueprint)+LaterDwellings.DoorSpan(house.Blueprint)*.5;
            var local=BlueprintOrigin(house)+Quaternion.Euler(0,(float)house.Heading,0)*new Vector3((float)p.X,(float)p.Y,(float)p.Z);bool passing=false;
            foreach(var actor in livingPeople.Values)
            {
                if(actor.GroupId!=house.NpcGroup||actor.Health<=0||actor.Speed<.08f)continue;
                var a=actor.Root.transform.localPosition-local;if(a.x*a.x+a.z*a.z<2.6f*2.6f){passing=true;break;}
            }
            if(passing)laterDoorUse[house.Id]=now;
            var player=PlayerFeet()-local;bool occupied=player.x*player.x+player.z*player.z<1.3f*1.3f;
            laterDoorUse.TryGetValue(house.Id,out double last);
            bool open=passing||house.Blueprint.GateOpen&&(occupied||now-last<7);
            if(open==house.Blueprint.GateOpen)continue;
            house.Blueprint.GateOpen=open;house.Blueprint.Revision++;InvalidateCampVisual(house);campUpdateAt=0;
            // Rebuilding collision for every door at once creates an avoidable
            // streaming spike. Other nearby passages follow on the next pulse.
            break;
        }
    }
}
