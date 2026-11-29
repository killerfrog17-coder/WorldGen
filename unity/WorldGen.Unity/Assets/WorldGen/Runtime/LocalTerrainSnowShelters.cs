using System;
using System.Collections.Generic;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    const int SnowShelterLimit=16,SnowShelterVertices=128;
    readonly CampObject[] snowShelterCandidates=new CampObject[SnowShelterLimit];
    readonly double[] snowShelterDistances=new double[SnowShelterLimit];
    readonly Vector4[] snowShelterBounds=new Vector4[SnowShelterLimit],snowShelterFrames=new Vector4[SnowShelterLimit],
        snowShelterRoofA=new Vector4[SnowShelterLimit],snowShelterRoofB=new Vector4[SnowShelterLimit],
        snowShelterMeta=new Vector4[SnowShelterLimit],snowShelterHatch=new Vector4[SnowShelterLimit];
    // Two local X/Z vertices per vector: 16 KiB, including 128-point drawn outlines.
    readonly Vector4[] snowShelterPoints=new Vector4[SnowShelterLimit*SnowShelterVertices/2];
    Vector4 snowShelterWindow;int snowShelterCount;ulong snowShelterStamp;
    object snowShelterFrame;double nextSnowShelterAt,snowShelterOriginX,snowShelterOriginZ;
    public int SnowShelterCount=>snowShelterCount;

    void UpdateSnowShelters()
    {
        if(frame==null||walkingPatch==null)return;
        UpdateSnowShelterGeometry();
        bool relocated=!ReferenceEquals(frame,snowShelterFrame)||originX!=snowShelterOriginX||originZ!=snowShelterOriginZ;
        if(!relocated&&Time.realtimeSinceStartupAsDouble<nextSnowShelterAt)return;
        nextSnowShelterAt=Time.realtimeSinceStartupAsDouble+1;
        snowShelterFrame=frame;snowShelterOriginX=originX;snowShelterOriginZ=originZ;
        int count=0;Array.Clear(snowShelterCandidates,0,SnowShelterLimit);
        foreach(var camp in Camp.Objects)
        {
            var plan=camp.Blueprint;
            if(camp.Kind!=CampKind.Blueprint||plan==null||camp.CaveSystemId!=0||!CampBlueprints.Has(plan.Design,CampFunction.Shelter))continue;
            double distance=(camp.Position-Position).Length*frame.RadiusM;
            if(distance>128||V.Dot(camp.Position,frame.Origin)<=0||!CampBlueprints.Complete(plan))continue;
            if(!blueprintProtectionCache.TryGetValue(camp.Id,out var cover)||cover.Plan!=plan||cover.Revision!=plan.Revision)
            {cover=(plan,plan.Revision,CampBlueprints.CoverFraction(plan));blueprintProtectionCache[camp.Id]=cover;}
            if(cover.Cover<.5)continue;
            int at=count;while(at>0&&distance<snowShelterDistances[at-1])at--;
            if(at==SnowShelterLimit)continue;
            for(int i=Math.Min(count,SnowShelterLimit-1);i>at;i--){snowShelterCandidates[i]=snowShelterCandidates[i-1];snowShelterDistances[i]=snowShelterDistances[i-1];}
            snowShelterCandidates[at]=camp;snowShelterDistances[at]=distance;count=Math.Min(SnowShelterLimit,count+1);
        }
        ulong stamp=1469598103934665603;
        void Add(long bits){stamp=unchecked((stamp^(ulong)bits)*1099511628211);}
        Add(count);Add(BitConverter.DoubleToInt64Bits(originX));Add(BitConverter.DoubleToInt64Bits(originZ));
        for(int i=0;i<count;i++)
        {
            var camp=snowShelterCandidates[i];var plan=camp.Blueprint;
            Add(camp.Id.GetHashCode());Add(plan.Revision);Add((int)plan.Design);Add(plan.FlatRoof?1:0);Add(plan.RoofEntry?1:0);
            Add(BitConverter.DoubleToInt64Bits(camp.Position.X));Add(BitConverter.DoubleToInt64Bits(camp.Position.Y));Add(BitConverter.DoubleToInt64Bits(camp.Position.Z));
            Add(BitConverter.DoubleToInt64Bits(camp.Heading));Add(BitConverter.DoubleToInt64Bits(plan.WidthM));Add(BitConverter.DoubleToInt64Bits(plan.DepthM));
            foreach(double h in plan.FloorHeights??Array.Empty<double>())Add(BitConverter.DoubleToInt64Bits(h));
            if(plan.Footprint!=null)foreach(var v in plan.Footprint.Vertices){Add(BitConverter.DoubleToInt64Bits(v.X));Add(BitConverter.DoubleToInt64Bits(v.Z));}
            if(campVisuals.TryGetValue(camp.Id,out var visual)&&visual.Root!=null)Add(BitConverter.DoubleToInt64Bits(visual.Root.transform.localPosition.y));
        }
        if(!relocated&&stamp==snowShelterStamp)return;
        snowShelterStamp=stamp;snowShelterCount=0;snowGroundDirty=true;SnowShelterGeometryLimited=false;
        snowShelterWindow=new Vector4(float.PositiveInfinity,float.PositiveInfinity,float.NegativeInfinity,float.NegativeInfinity);
        for(int i=0;i<count;i++)if(PrepareSnowShelter(snowShelterCandidates[i],snowShelterCount))snowShelterCount++;
        groundMemoFrame=null;
        Shader.SetGlobalInteger("_WorldGenSnowShelterCount",snowShelterCount);
        if(snowShelterCount==0)return;
        Shader.SetGlobalVector("_WorldGenSnowShelterWindow",snowShelterWindow);
        Shader.SetGlobalVectorArray("_WorldGenSnowShelterBounds",snowShelterBounds);Shader.SetGlobalVectorArray("_WorldGenSnowShelterFrames",snowShelterFrames);
        Shader.SetGlobalVectorArray("_WorldGenSnowShelterRoofA",snowShelterRoofA);Shader.SetGlobalVectorArray("_WorldGenSnowShelterRoofB",snowShelterRoofB);
        Shader.SetGlobalVectorArray("_WorldGenSnowShelterMeta",snowShelterMeta);Shader.SetGlobalVectorArray("_WorldGenSnowShelterHatch",snowShelterHatch);
        Shader.SetGlobalVectorArray("_WorldGenSnowShelterPoints",snowShelterPoints);
        groundMemoFrame=null;
    }
    bool PrepareSnowShelter(CampObject camp,int slot)
    {
        var plan=camp.Blueprint;bool permanent=PermanentDwellings.Design(plan.Design);
        var components=CampBlueprints.Components(plan);var roofPoints=new List<Vector2>();
        foreach(var part in components)if(part.Kind==CampPartKind.Cover||part.Kind==CampPartKind.RoofEarth)
            foreach(var p in part.Points)roofPoints.Add(new Vector2((float)p.X,(float)p.Z));
        if(roofPoints.Count<3)return false;
        Vector2[] outline;
        if(permanent&&plan.Footprint!=null){outline=new Vector2[plan.Footprint.Vertices.Length];for(int i=0;i<outline.Length;i++)outline[i]=new Vector2((float)plan.Footprint.Vertices[i].X,(float)plan.Footprint.Vertices[i].Z);}
        else outline=SnowRoofHull(roofPoints);
        if(outline.Length<3||outline.Length>SnowShelterVertices)return false;
        TerrainHandoff.Coordinates(frame,camp.Position,out double cx,out double cz);
        double floor=VisibleGround(cx,cz,double.NaN);
        if(campVisuals.TryGetValue(camp.Id,out var visual)&&visual.Root!=null)floor=visual.Root.transform.localPosition.y;
        if(double.IsNaN(floor))floor=frame.SurfaceY(camp.Position,walkingPatch.Elevation(camp.Position));
        float angle=(float)(camp.Heading*Math.PI/180),co=Mathf.Cos(angle),si=Mathf.Sin(angle);
        snowShelterFrames[slot]=new Vector4((float)(cx-originX),(float)(cz-originZ),co,si);
        var bounds=new Vector4(float.PositiveInfinity,float.PositiveInfinity,float.NegativeInfinity,float.NegativeInfinity);
        int first=slot*(SnowShelterVertices/2);
        for(int i=0;i<outline.Length;i++)
        {
            var v=outline[i];int at=first+i/2;var packed=snowShelterPoints[at];
            if((i&1)==0){packed.x=v.x;packed.y=v.y;}else{packed.z=v.x;packed.w=v.y;}snowShelterPoints[at]=packed;
            float x=(float)(cx-originX)+co*v.x+si*v.y,z=(float)(cz-originZ)-si*v.x+co*v.y;
            bounds.x=Mathf.Min(bounds.x,x);bounds.y=Mathf.Min(bounds.y,z);bounds.z=Mathf.Max(bounds.z,x);bounds.w=Mathf.Max(bounds.w,z);
        }
        snowShelterBounds[slot]=bounds;
        snowShelterWindow=new Vector4(Mathf.Min(snowShelterWindow.x,bounds.x),Mathf.Min(snowShelterWindow.y,bounds.y),Mathf.Max(snowShelterWindow.z,bounds.z),Mathf.Max(snowShelterWindow.w,bounds.w));
        float baseY=(float)floor,peak=baseY+(float)CampBlueprints.Height(plan),eaves=baseY,type=0;
        var extra=new Vector4(baseY,Math.Max(0,(float)(plan.DepthM-plan.WidthM)*.5f),0,0);
        if(permanent)
        {
            eaves=baseY+(float)PermanentDwellings.Floor(plan)+1.85f;
            peak=baseY+(float)PermanentDwellings.Floor(plan)+(plan.FlatRoof?2.12f:3.1f);
            type=plan.FlatRoof?0:plan.Design==CampDesign.FreeformHouse?1:7;
        }
        else if(plan.Design==CampDesign.RidgeTent)type=1;
        else if(plan.Design==CampDesign.BrushHut||plan.Design==CampDesign.BoneLodge||plan.Design==CampDesign.StoneShelter)type=2;
        else if(plan.Design==CampDesign.ConicalTent)type=3;
        else if(plan.Design==CampDesign.LongHut)type=4;
        else if(plan.Design==CampDesign.OpenCanopy){type=5;eaves=peak-.25f;}
        else if(plan.Design==CampDesign.LeanTo)
        {
            type=6;
            foreach(var part in components)
            {
                if(part.Kind!=CampPartKind.Cover||part.Points.Length<3)continue;
                var a=part.Points[0];var normal=V.Cross(part.Points[1]-a,part.Points[2]-a);if(Math.Abs(normal.Y)<1e-8)continue;
                extra.z=(float)(-normal.X/normal.Y);extra.w=(float)(-normal.Z/normal.Y);
                peak=baseY+(float)(a.Y+normal.X*a.X/normal.Y+normal.Z*a.Z/normal.Y);break;
            }
        }
        snowShelterRoofA[slot]=new Vector4(peak,eaves,(float)plan.WidthM*.5f,(float)plan.DepthM*.5f);snowShelterRoofB[slot]=extra;
        int hatchMode=0;snowShelterHatch[slot]=Vector4.zero;
        if(permanent&&plan.RoofEntry&&NeolithicConstruction.TryHatch(plan,out var hatch))
        {var h=hatch.Bounds;snowShelterHatch[slot]=new Vector4((float)h.minX,(float)h.minZ,(float)h.maxX,(float)h.maxZ);hatchMode=1;}
        else if(plan.Design==CampDesign.ConicalTent){snowShelterHatch[slot]=new Vector4(0,0,(float)plan.WidthM*.02f,0);hatchMode=2;}
        // Existing curved tent panels are faceted. Keep the analytic exclusion
        // below their surface, so roof snow is never removed by its own mask.
        snowShelterMeta[slot]=new Vector4(outline.Length,type,hatchMode,permanent?.04f:.14f);
        return true;
    }
    static Vector2[] SnowRoofHull(List<Vector2> points)
    {
        points.Sort((a,b)=>{int order=a.x.CompareTo(b.x);return order==0?a.y.CompareTo(b.y):order;});
        var hull=new List<Vector2>();
        float Cross(Vector2 a,Vector2 b,Vector2 c)=>(b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x);
        foreach(var p in points){while(hull.Count>=2&&Cross(hull[hull.Count-2],hull[hull.Count-1],p)<=0)hull.RemoveAt(hull.Count-1);hull.Add(p);}
        int lower=hull.Count;
        for(int i=points.Count-2;i>=0;i--){var p=points[i];while(hull.Count>lower&&Cross(hull[hull.Count-2],hull[hull.Count-1],p)<=0)hull.RemoveAt(hull.Count-1);hull.Add(p);}
        if(hull.Count>1)hull.RemoveAt(hull.Count-1);return hull.ToArray();
    }
    Vector2 SnowShelterVertex(int shelter,int index)
    {var v=snowShelterPoints[shelter*(SnowShelterVertices/2)+index/2];return(index&1)==0?new Vector2(v.x,v.y):new Vector2(v.z,v.w);}
    double SnowShelterExposure(double x,double z,double bareY)
    {
        float px=(float)(x-originX),pz=(float)(z-originZ),py=(float)bareY;
        if(snowShelterCount==0||px<snowShelterWindow.x||pz<snowShelterWindow.y||px>snowShelterWindow.z||pz>snowShelterWindow.w)return 1;
        for(int shelter=0;shelter<snowShelterCount;shelter++)
        {
            var bounds=snowShelterBounds[shelter];if(px<bounds.x||pz<bounds.y||px>bounds.z||pz>bounds.w)continue;
            var f=snowShelterFrames[shelter];float dx=px-f.x,dz=pz-f.y;var q=new Vector2(f.z*dx-f.w*dz,f.w*dx+f.z*dz);
            var meta=snowShelterMeta[shelter];var hatch=snowShelterHatch[shelter];
            if(meta.z==1&&q.x>=hatch.x&&q.y>=hatch.y&&q.x<=hatch.z&&q.y<=hatch.w||meta.z==2&&(q-new Vector2(hatch.x,hatch.y)).sqrMagnitude<=hatch.z*hatch.z)continue;
            bool inside=false;float boundary=float.PositiveInfinity;int count=(int)meta.x;
            for(int i=0,j=count-1;i<count;j=i++)
            {
                var a=SnowShelterVertex(shelter,j);var b=SnowShelterVertex(shelter,i);
                if((a.y>q.y)!=(b.y>q.y)&&q.x<(b.x-a.x)*(q.y-a.y)/(b.y-a.y)+a.x)inside=!inside;
                if(meta.y==7){var edge=b-a;float cross=q.x*edge.y-q.y*edge.x;if(Math.Abs(cross)>1e-8){float t=(a.x*edge.y-a.y*edge.x)/cross,u=(a.x*q.y-a.y*q.x)/cross;if(t>0&&u>=-1e-6&&u<=1+1e-6)boundary=Math.Min(boundary,t);}}
            }
            if(!inside)continue;var roof=snowShelterRoofA[shelter];var extra=snowShelterRoofB[shelter];float top=roof.x;
            if(meta.y==1)top=roof.y+(roof.x-roof.y)*Math.Max(0,1-Math.Abs(q.x)/roof.z);
            else if(meta.y==2||meta.y==3||meta.y==4){float ez=meta.y==4?Math.Max(0,Math.Abs(q.y)-extra.y):q.y;float radius=q.x*q.x/(roof.z*roof.z)+ez*ez/(roof.w*roof.w);if(meta.y==4)radius=q.x*q.x/(roof.z*roof.z)+ez*ez/(roof.z*roof.z);top=extra.x+(roof.x-extra.x)*(meta.y==3?Math.Max(0,1-Mathf.Sqrt(radius)):Mathf.Sqrt(Math.Max(0,1-radius)));}
            else if(meta.y==5)top=roof.y+(roof.x-roof.y)*Math.Max(0,1-Math.Abs(q.y)/roof.w);
            else if(meta.y==6)top=roof.x+extra.z*q.x+extra.w*q.y;
            else if(meta.y==7)top=roof.y+(roof.x-roof.y)*(q.sqrMagnitude<1e-12f?1:Math.Max(0,1-1/boundary));
            if(py<top-meta.w)return 0;
        }
        return 1;
    }
    void DisposeSnowShelters()
    {DisposeSnowShelterGeometry();snowShelterCount=0;snowShelterStamp=0;snowShelterFrame=null;nextSnowShelterAt=0;groundMemoFrame=null;Shader.SetGlobalInteger("_WorldGenSnowShelterCount",0);}
}
