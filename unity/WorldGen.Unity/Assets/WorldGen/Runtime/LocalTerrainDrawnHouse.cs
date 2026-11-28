using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using WorldGen.Core;

public sealed partial class LocalTerrainExplorer
{
    bool HandleDrawnHouse(Keyboard keys)
    {
        bool click=Mouse.current?.leftButton.wasPressedThisFrame==true,undo=Mouse.current?.rightButton.wasPressedThisFrame==true||keys.backspaceKey.wasPressedThisFrame;
        if(click||undo)campPointerConsumedFrame=Time.frameCount;
        if(keys.escapeKey.wasPressedThisFrame){CancelBlueprintPlacement();return true;}
        if(undo){if(drawnHousePoints.Count>0)drawnHousePoints.RemoveAt(drawnHousePoints.Count-1);else CancelBlueprintPlacement();if(blueprintPlacement==null)return true;}
        bool ground=BlueprintGround(out var hover);if(ground){hover.x=Mathf.Round(hover.x*10)/10;hover.z=Mathf.Round(hover.z*10)/10;blueprintCursorGround=hover;}
        bool close=ground&&drawnHousePoints.Count>=3&&Vector2.Distance(new Vector2(hover.x,hover.z),new Vector2(drawnHousePoints[0].x,drawnHousePoints[0].z))<.45f;
        if(keys.enterKey.wasPressedThisFrame||click&&close){FinishDrawnHouse();return true;}
        if(click&&ground)
        {
            if(drawnHousePoints.Count>=32){InventoryFeedback("Use at most32 wall corners.");return true;}
            if(drawnHousePoints.Count==0||Vector3.Distance(drawnHousePoints[drawnHousePoints.Count-1],hover)>.45f)drawnHousePoints.Add(hover);
        }
        var outline=new List<Vector3>(drawnHousePoints);if(ground&&!close&&(outline.Count==0||Vector3.Distance(outline[outline.Count-1],hover)>.15f))outline.Add(hover);
        if(drawnHouseOutline==null)
        {
            var obj=new GameObject("Drawn house wall outline");obj.transform.SetParent(transform,false);obj.layer=30;drawnHouseOutline=obj.AddComponent<LineRenderer>();drawnHouseOutline.useWorldSpace=false;drawnHouseOutline.startWidth=drawnHouseOutline.endWidth=.035f;
            if(blueprintPlacementMaterial==null)blueprintPlacementMaterial=new Material(Resources.Load<Shader>("WorldGenCampPlacement"));drawnHouseOutline.sharedMaterial=blueprintPlacementMaterial;drawnHouseOutline.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        drawnHouseOutline.positionCount=outline.Count;drawnHouseOutline.loop=outline.Count>=3;drawnHouseOutline.SetPositions(outline.Select(v=>v+Vector3.up*.07f).ToArray());
        blueprintValid=TryDrawnHousePlan(outline,out var plan,out var center,out blueprintReason);
        if(blueprintValid)
        {
            blueprintPlacement=plan;blueprintPoint=center;blueprintYaw=0;
            string key=string.Join(";",outline.Select(p=>p.x.ToString("0.0")+","+p.z.ToString("0.0")))+"/"+plan.Cover;
            if(blueprintGhost==null||key!=blueprintGhostKey){DestroyBlueprintGhost();blueprintGhostKey=key;blueprintGhost=new GameObject("Drawn house preview");blueprintGhost.transform.SetParent(transform,false);AddBlueprintMesh(blueprintGhost,LocalScatterMeshes.BuildBlueprint(plan,false,true),blueprintPlacementMaterial,"Polygon house preview");}
            blueprintGhost.SetActive(true);blueprintGhost.transform.localPosition=center;blueprintGhost.transform.localRotation=Quaternion.identity;
        }
        else if(blueprintGhost!=null)blueprintGhost.SetActive(false);
        blueprintPlacementMaterial.SetColor("_BaseColor",blueprintValid?new Color(.45f,.85f,.72f,.3f):new Color(1,.35f,.2f,.4f));return true;
    }
    bool TryDrawnHousePlan(IReadOnlyList<Vector3> corners,out CampBlueprint plan,out Vector3 center,out string reason)
    {
        plan=null;center=default;reason="Mark the outside walls. First edge is the doorway wall.";if(corners.Count<3)return false;
        float left=corners.Min(p=>p.x),right=corners.Max(p=>p.x),back=corners.Min(p=>p.z),front=corners.Max(p=>p.z);float w=right-left,d=front-back;
        if(w<2||d<2||w>16||d>16){reason="Draw a footprint between2 and16 metres across.";return false;}
        center=new Vector3((left+right)*.5f,0,(back+front)*.5f);center.y=(float)CampFloor(center.x+originX,center.z+originZ);
        BuildingFootprint footprint;
        var planCenter=center;try{footprint=BuildingFootprint.Polygon(corners.Select(p=>new V(p.x-planCenter.x,0,p.z-planCenter.z)).ToArray());}catch(ArgumentException){reason="Walls cannot cross or double back.";return false;}
        if((footprint.Vertices[1]-footprint.Vertices[0]).Length<1){reason="Make the first wall at least one metre long for the doorway.";return false;}
        if(footprint.Area<6||footprint.Area>140){reason="Choose a usable floor area between6 and140 square metres.";return false;}
        plan=CampBlueprints.Create(CampDesign.FreeformHouse,w,d,blueprintPlacement?.Cover??CampCover.Brush);plan.WidthM=w;plan.DepthM=d;plan.Footprint=footprint;plan.DoorEdge=0;
        if(blueprintPlacement!=null){plan.Wall=blueprintPlacement.Wall;plan.FlatRoof=blueprintPlacement.FlatRoof;plan.RoofEntry=blueprintPlacement.RoofEntry;}
        return BlueprintSite(plan,center,0,out reason);
    }
    void FinishDrawnHouse()
    {
        if(!TryDrawnHousePlan(drawnHousePoints,out var plan,out var point,out var reason)){InventoryFeedback(reason);return;}
        var obj=new CampObject{Kind=CampKind.Blueprint,Blueprint=plan,Position=frame.Position(point.x+originX,point.z+originZ),Heading=0,LastSimulatedSeconds=Camp.SimulatedSeconds};
        Camp.Objects.Add(obj);CancelBlueprintPlacement();campUpdateAt=0;UpdateCamp();InventoryFeedback("House floorplan placed.");
    }
    BuildingFootprint BlueprintOutline(CampBlueprint p)=>p.Footprint??(CampBlueprints.Round(p.Design)?BuildingFootprint.Oval(p.WidthM,p.DepthM):BuildingFootprint.Rectangle(p.WidthM,p.DepthM));
    bool BlueprintPlanOverlap(CampBlueprint p,Vector3 center,float yaw,CampObject other)
    {
        var origin=BlueprintOrigin(other);var a=BlueprintOutline(p).Transformed(center.x,center.z,-yaw*Math.PI/180);var b=BlueprintOutline(other.Blueprint).Transformed(origin.x,origin.z,-other.Heading*Math.PI/180);return a.Overlaps(b);
    }
}
