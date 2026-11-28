using System;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    CampObject launchingDugout,launchSurveyBoat;WorldToolWork dugoutLaunchWork;
    V launchSurveyPosition,dugoutLaunchStart,dugoutLaunchEnd;
    double launchSurveyAt,launchTargetX,launchTargetZ;int launchSurveyRevision=-1;string launchSurveyReason="";
    Possession DugoutLever()=>CraftAccessible().FirstOrDefault(p=>p.UseDamage<.8&&(p.Kind==PossessionKind.Paddle||WoodCrafting.Wood(p)&&p.HeightM>=1.2&&p.WidthM>=.025&&p.WidthM<=.12&&p.MassKg<=15&&p.WoodSoundness>=.6));
    bool DugoutPathSite(CampObject boat,double x,double z,bool afloat,out string reason)
    {
        reason="";double a=boat.Heading*Math.PI/180,s=Math.Sin(a),c=Math.Cos(a),low=double.PositiveInfinity,high=double.NegativeInfinity,waterDatum=double.NaN;
        bool floating=true;double draft=Math.Max(.08,WatercraftDraft(boat,WatercraftLoad)+.02);
        foreach(double dx in new[]{-.5,0,.5})foreach(double dz in new[]{-.5,0,.5})
        {
            double px=x+c*dx*boat.Blueprint.WidthM+s*dz*boat.Blueprint.DepthM,pz=z-s*dx*boat.Blueprint.WidthM+c*dz*boat.Blueprint.DepthM;
            double ground=CampFloor(px,pz);low=Math.Min(low,ground);high=Math.Max(high,ground);var water=SampleMotionWater(px,pz);double depth=water.Surface-ground;
            bool supported=double.IsFinite(water.Surface)&&depth>=draft;floating&=supported;
            if(afloat&&!supported){reason="The whole loaded hull needs enough calm water to float.";return false;}
            if(double.IsFinite(water.Surface)&&depth>.02)
            {
                if(Math.Sqrt(water.FlowX*water.FlowX+water.FlowZ*water.FlowZ)>1.2){reason="Choose a slower stretch of water.";return false;}
                if(double.IsNaN(waterDatum))waterDatum=water.Surface;else if(Math.Abs(waterDatum-water.Surface)>.2){reason="The launch crosses uneven water.";return false;}
            }
        }
        // Once buoyant, the hull follows the water surface rather than the bed.
        if(!afloat&&!floating&&high-low>.4){reason="The canoe needs a gentler bank beneath its whole hull.";return false;}
        double floor=WatercraftFloor(boat,x,z);var centre=transform.TransformPoint(new Vector3((float)(x-originX),(float)floor+.28f,(float)(z-originZ)));
        int count=Physics.OverlapBoxNonAlloc(centre,new Vector3((float)boat.Blueprint.WidthM*.5f,.26f,(float)boat.Blueprint.DepthM*.5f),watercraftContacts,transform.rotation*Quaternion.Euler(0,(float)boat.Heading,0),1<<ScatterSolidLayer,QueryTriggerInteraction.Ignore);
        if(count==watercraftContacts.Length){reason="The launch path is obstructed.";return false;}
        for(int i=0;i<count;i++)if(!campVisuals.TryGetValue(boat.Id,out var own)||!watercraftContacts[i].transform.IsChildOf(own.Root.transform)){reason="Leave a clear path around rocks, trees and structures.";return false;}
        return true;
    }
    string SurveyDugoutLaunch(CampObject boat)
    {
        if(boat?.Blueprint?.Design!=CampDesign.DugoutCanoe||!CampBlueprints.Complete(boat.Blueprint))return "Finish carving the canoe first.";
        if(activeWatercraft==boat)return "Leave the canoe before sliding it to water.";
        if(boat.MassKg>400)return "This hull is too heavy for one person to launch with a lever.";
        if(HumanLocalLife.Angle(boat.Position,Position)*frame.RadiusM>4)return "Stand within four metres of the canoe.";
        if(DugoutLever()==null)return "Bring a sound lever pole or paddle.";
        TerrainHandoff.Coordinates(frame,boat.Position,out double bx,out double bz);
        if(DugoutPathSite(boat,bx,bz,true,out _))return "The canoe is already afloat.";
        if(!DugoutPathSite(boat,bx,bz,false,out var reason))return reason;
        double startGround=CampFloor(bx,bz);
        for(int ring=1;ring<=4;ring++)for(int direction=0;direction<16;direction++)
        {
            double angle=direction*Math.PI/8,tx=bx+Math.Sin(angle)*ring*1.5,tz=bz+Math.Cos(angle)*ring*1.5;
            var water=SampleMotionWater(tx,tz);if(!double.IsFinite(water.Surface)||water.Surface-CampFloor(tx,tz)<WatercraftDraft(boat,WatercraftLoad)+.02)continue;
            if(!DugoutPathSite(boat,tx,tz,true,out _))continue;
            bool clear=true;int steps=(int)Math.Ceiling(ring*1.5/.3);
            for(int i=1;i<=steps;i++)
            {
                double t=i/(double)steps,x=bx+(tx-bx)*t,z=bz+(tz-bz)*t;
                if(CampFloor(x,z)>startGround+.15||!DugoutPathSite(boat,x,z,false,out _)){clear=false;break;}
            }
            if(clear){launchTargetX=tx;launchTargetZ=tz;return "";}
        }
        return "No clear gentle launch reaches suitable water within six metres. Carve on a nearer bank.";
    }
    string DugoutLaunchReason(CampObject boat)
    {
        if(boat==null)return "Choose a completed canoe.";
        if(launchingDugout!=null)return "A canoe launch is already in progress.";
        if(launchSurveyBoat!=boat||launchSurveyRevision!=residentRevision||HumanLocalLife.Angle(boat.Position,launchSurveyPosition)*frame.RadiusM>.05||Time.unscaledTimeAsDouble>=launchSurveyAt)
        {launchSurveyBoat=boat;launchSurveyPosition=boat.Position;launchSurveyRevision=residentRevision;launchSurveyAt=Time.unscaledTimeAsDouble+1.5;launchSurveyReason=SurveyDugoutLaunch(boat);}
        return launchSurveyReason;
    }
    void BeginDugoutLaunch(CampObject boat)
    {
        string reason=SurveyDugoutLaunch(boat);if(reason.Length>0){InventoryFeedback(reason);return;}
        var lever=DugoutLever();var destination=frame.Position(launchTargetX,launchTargetZ);double distance=HumanLocalLife.Angle(boat.Position,destination)*frame.RadiusM;
        BeginWorldToolWork(lever,"Levering the canoe down to water",600*Math.Sqrt(Math.Max(1,boat.MassKg)/120)*distance/3,()=>
        {
            TerrainHandoff.Coordinates(frame,destination,out double x,out double z);
            if(DugoutPathSite(boat,x,z,true,out var failure)){boat.Position=destination;boat.BoatVelocityEast=boat.BoatVelocityNorth=0;InventoryFeedback("The canoe is afloat. Hold the paddle and board it.");}
            else InventoryFeedback(failure);
            launchingDugout=null;dugoutLaunchWork=null;launchSurveyBoat=null;campUpdateAt=0;
        },()=>{launchingDugout=null;dugoutLaunchWork=null;launchSurveyBoat=null;campUpdateAt=0;});
        if(worldToolWork?.Tool!=lever)return;
        launchingDugout=boat;dugoutLaunchWork=worldToolWork;dugoutLaunchStart=boat.Position;dugoutLaunchEnd=destination;campMenu=null;CaptureMouse();
    }
    void UpdateDugoutLaunch()
    {
        var boat=launchingDugout;if(boat==null||dugoutLaunchWork==null||worldToolWork!=dugoutLaunchWork||!Ready||paused||mapOpen||ecologyOpen||chatOpen)return;
        var next=HumanLocalLife.Interpolate(dugoutLaunchStart,dugoutLaunchEnd,Math.Min(1,dugoutLaunchWork.Done/dugoutLaunchWork.Required));
        TerrainHandoff.Coordinates(frame,next,out double x,out double z);
        string reason="The canoe is no longer available.";
        if(!Camp.Objects.Contains(boat)||!DugoutPathSite(boat,x,z,false,out reason)){CancelWorldToolWork();InventoryFeedback(reason);return;}
        boat.Position=next;boat.BoatVelocityEast=boat.BoatVelocityNorth=0;
        if(campVisuals.TryGetValue(boat.Id,out var visual))visual.Root.transform.localPosition=BlueprintOrigin(boat);
    }
}
