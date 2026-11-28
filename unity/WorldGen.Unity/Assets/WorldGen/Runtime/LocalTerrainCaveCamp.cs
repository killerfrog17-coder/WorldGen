using System;
using System.Collections.Generic;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    readonly List<Renderer> caveLitRenderers=new List<Renderer>();
    readonly MaterialPropertyBlock caveLightProperties=new MaterialPropertyBlock();
    double caveObjectLightAt;bool caveObjectsWereInside;
    static readonly int CaveSkyId=Shader.PropertyToID("_SkyExposure");
    float CaveSky(ulong id,V point)
    {
        if(id==0||!caveDescriptors.TryGetValue(id,out var cave))return 1;
        double distance=0;
        foreach(var section in cave.Sections)
        {
            double length=(section.End-section.Start).Length*frame.RadiusM;
            if(section.Coordinates(point,frame.RadiusM,out double t,out double lateral)&&Math.Abs(lateral)<=section.WidthAt(t)*.5)
            {float sky=Mathf.Clamp01(1-(float)((distance+length*t)/14));return sky*sky;}
            distance+=length;
        }
        return 0;
    }
    void ApplyCaveSky(GameObject root,float sky)
    {
        if(root==null)return;root.GetComponentsInChildren<Renderer>(true,caveLitRenderers);
        foreach(var renderer in caveLitRenderers)
        {
            if(renderer.sharedMaterial==null||!renderer.sharedMaterial.HasProperty(CaveSkyId))continue;
            renderer.GetPropertyBlock(caveLightProperties);caveLightProperties.SetFloat(CaveSkyId,sky);renderer.SetPropertyBlock(caveLightProperties);
        }
        caveLitRenderers.Clear();
    }
    void UpdateCaveObjectLighting()
    {
        if(Time.unscaledTimeAsDouble<caveObjectLightAt)return;caveObjectLightAt=Time.unscaledTimeAsDouble+.25;
        if(activeCaveId==0&&!caveObjectsWereInside)return;caveObjectsWereInside=activeCaveId!=0;
        float playerSky=CaveSky(activeCaveId,Position);if(humanPlayer!=null)ApplyCaveSky(humanPlayer.Root,playerSky);
        foreach(var pair in inventoryVisuals)
        {var p=Inventory.Find(pair.Key);if(p!=null)ApplyCaveSky(pair.Value,Inventory.Carried(p)?playerSky:CaveSky(p.CaveSystemId,p.Position));}
        foreach(var c in Camp.Objects)if(c.CaveSystemId!=0&&campVisuals.TryGetValue(c.Id,out var visual))ApplyCaveSky(visual.Root,CaveSky(c.CaveSystemId,c.Position));
    }
    // These are object/player queries. Outdoor camp, vegetation and NPC ground
    // queries deliberately continue to use their existing surface support.
    bool PlayerInCave()=>TryCaveFloor(motion.X,motion.Z,motion.Y-TerrainMotion.EyeHeightM,out _,out _,out _);
    double CaveAbsoluteFloor(double x,double z,double floor)
        =>(floor+frame.RadiusM+frame.AltitudeM)/V.Dot(frame.Position(x,z),frame.Origin)-frame.RadiusM;
    bool CaveCampProfile(ulong id,double x,double z,double referenceElevation,out double floor,out double ceiling)
    {
        floor=ceiling=0;if(id==0)return false;
        LocalCaveSystem cave=null;
        if(caveDescriptors.TryGetValue(id,out var described))cave=described;
        else if(caveResidents.TryGetValue(id,out var resident))cave=resident.Source;
        if(cave==null)return false;
        var point=frame.Position(x,z);double nearest=double.PositiveInfinity;bool found=false;
        foreach(var section in cave.Sections)
        {
            if(!section.TryFloor(point,frame.RadiusM,out double f,out double roof))continue;
            double distance=Math.Abs(f-referenceElevation);if(distance>=nearest)continue;
            nearest=distance;floor=frame.SurfaceY(point,f);ceiling=frame.SurfaceY(point,roof);found=true;
        }
        return found;
    }
    double SavedCaveFloor(ulong id,double elevation,double x,double z)
        =>CaveCampProfile(id,x,z,elevation,out double floor,out _)?floor:frame.SurfaceY(frame.Position(x,z),elevation);
    double CampObjectFloor(CampObject c,double x,double z)=>c.CaveSystemId==0?CampSurface(x,z):SavedCaveFloor(c.CaveSystemId,c.CaveFloorElevationM,x,z);
    double PossessionFloor(Possession p,double x,double z)=>p.CaveSystemId==0?Ground(x,z):SavedCaveFloor(p.CaveSystemId,p.CaveFloorElevationM,x,z);
    double PlayerCampGround(double x,double z)
    {
        if(!TryCaveFloor(motion.X,motion.Z,motion.Y-TerrainMotion.EyeHeightM,out double floor,out _,out var cave))return CampSurface(x,z);
        return CaveCampProfile(cave.Id,x,z,CaveAbsoluteFloor(motion.X,motion.Z,floor),out floor,out _)?floor:double.NegativeInfinity;
    }
    void StampCampInterior(CampObject c,double x,double z,double floor)
    {
        if(TryCaveFloor(x,z,floor,out double actual,out _,out var cave))
        {c.CaveSystemId=cave.Id;c.CaveFloorElevationM=CaveAbsoluteFloor(x,z,actual);c.Wetness=0;}
    }
    void StampPossessionInterior(Possession p,double x,double z,double localY,bool fromPlayer=false)
    {
        ulong id=p.CaveSystemId;double reference=p.CaveFloorElevationM;
        if(fromPlayer&&TryCaveFloor(motion.X,motion.Z,motion.Y-TerrainMotion.EyeHeightM,out double playerFloor,out _,out var playerCave))
        {id=playerCave.Id;reference=CaveAbsoluteFloor(motion.X,motion.Z,playerFloor);}
        if(CaveCampProfile(id,x,z,reference,out double floor,out double roof)&&localY>=floor-.5&&localY<=roof+.15)
        {p.CaveSystemId=id;p.CaveFloorElevationM=CaveAbsoluteFloor(x,z,floor);return;}
        if(TryCaveFloor(x,z,localY,out floor,out _,out var cave))
        {p.CaveSystemId=cave.Id;p.CaveFloorElevationM=CaveAbsoluteFloor(x,z,floor);return;}
        p.CaveSystemId=0;p.CaveFloorElevationM=0;
    }
    bool CaveItemPhysicsReady(Possession p)=>p.CaveSystemId==0||caveResidents.TryGetValue(p.CaveSystemId,out var resident)&&resident.Published;
    bool PlayerCampSpace(CampObject c)
    {
        bool inside=TryCaveFloor(motion.X,motion.Z,motion.Y-TerrainMotion.EyeHeightM,out _,out _,out var cave);
        return c.CaveSystemId==(inside?cave.Id:0);
    }
    CampProtection PlayerCampProtection()=>PlayerInCave()?new CampProtection(1,1,1):BlueprintProtectionAt(Position);
    CampProtection CampObjectProtection(CampObject c)=>c.CaveSystemId!=0?new CampProtection(1,1,1):BlueprintProtectionAt(c.Position);
    CampProtection PossessionProtection(Possession p,bool playerCarried=false)
        =>playerCarried?PlayerCampProtection():p.CaveSystemId!=0?new CampProtection(1,1,1):BlueprintProtectionAt(p.Position);
    bool CaveInventorySight(Vector3 eye,Vector3 point,out bool interior)
    {
        interior=TryCaveFloor(motion.X,motion.Z,motion.Y-TerrainMotion.EyeHeightM,out double floor,out _,out var cave);if(!interior)return false;
        double reference=CaveAbsoluteFloor(motion.X,motion.Z,floor);
        for(int i=1;i<=8;i++)
        {
            var p=Vector3.Lerp(eye,point,i/8f);
            if(!CaveCampProfile(cave.Id,p.x+originX,p.z+originZ,reference,out floor,out double roof)||p.y<floor-.08||p.y>roof-.03)return false;
        }
        return true;
    }
    string CaveCampPlacementReason(double x,double z,CampKind kind)
    {
        if(!TryCaveFloor(motion.X,motion.Z,motion.Y-TerrainMotion.EyeHeightM,out double floor,out _,out var cave))return "";
        if(kind!=CampKind.Fire&&kind!=CampKind.Bedding)return "Only a hearth or loose bedding can be placed inside a cave.";
        double reference=CaveAbsoluteFloor(motion.X,motion.Z,floor),angle=campPlacementYaw*Math.PI/180;
        for(int i=0;i<9;i++)
        {
            double dx=i==0?0:Math.Sin((i-1)*Math.PI/4)*(kind==CampKind.Bedding?.55:.5),dz=i==0?0:Math.Cos((i-1)*Math.PI/4)*(kind==CampKind.Bedding?1.05:.5);
            double px=x+dx*Math.Cos(angle)+dz*Math.Sin(angle),pz=z-dx*Math.Sin(angle)+dz*Math.Cos(angle);
            if(!CaveCampProfile(cave.Id,px,pz,reference,out floor,out double roof)||roof-floor<(kind==CampKind.Bedding?1.9:1.5))return "Choose a cave floor with enough space and roof clearance.";
        }
        return "";
    }
}
