using System;
using System.Collections.Generic;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    const int ExcavationLimit=32,ExcavationRows=ExcavationLimit*2,ExcavationColumns=129;
    struct Excavation
    {
        public CampObject Source;public double X,Z,Y,Cos,Sin,Floor,MinX,MinZ,MaxX,MaxZ;public V[] Ramp;
    }
    readonly List<Excavation> excavations=new List<Excavation>(ExcavationLimit);
    NpcCampSiteIndex excavationIndex;double excavationMaximumRadius;
    readonly Vector4[] excavationBounds=new Vector4[ExcavationRows];
    readonly Color[] excavationPixels=new Color[ExcavationColumns*ExcavationRows];
    Texture2D excavationOutlines;LocalTerrainFrame excavationFrame;int excavationSignature=int.MinValue;
    double excavationOriginX,excavationOriginZ;static LocalTerrainExplorer excavationOwner;

    void UpdateExcavations()
    {
        int signature=17;
        foreach(var obj in Camp.Objects)
        {
            var plan=obj.Blueprint;
            if(plan==null||!PermanentDwellings.Design(plan.Design)||plan.Footprint==null||!PermanentDwellings.GroundPrepared(plan)||
                !campVisuals.TryGetValue(obj.Id,out var visual)||!visual.Root.activeSelf||V.Dot(obj.Position,frame.Origin)<=0)continue;
            unchecked{signature=signature*31+obj.Id.GetHashCode();signature=signature*31+plan.Revision;signature=signature*31+obj.Heading.GetHashCode();signature=signature*31+obj.Position.X.GetHashCode();signature=signature*31+obj.Position.Y.GetHashCode();signature=signature*31+obj.Position.Z.GetHashCode();}
        }
        unchecked{signature=signature*31+scatterGroundRevision;}
        if(excavationFrame==frame&&excavationSignature==signature&&excavationOriginX==originX&&excavationOriginZ==originZ)return;
        excavationFrame=frame;excavationSignature=signature;excavationOriginX=originX;excavationOriginZ=originZ;
        excavations.Clear();excavationMaximumRadius=0;Array.Clear(excavationPixels,0,excavationPixels.Length);int row=0;
        foreach(var obj in Camp.Objects)
        {
            var plan=obj.Blueprint;
            if(plan==null||!PermanentDwellings.Design(plan.Design)||plan.Footprint==null||!PermanentDwellings.GroundPrepared(plan)||
                !campVisuals.TryGetValue(obj.Id,out var visual)||!visual.Root.activeSelf||V.Dot(obj.Position,frame.Origin)<=0)continue;
            TerrainHandoff.Coordinates(frame,obj.Position,out double x,out double z);double angle=obj.Heading*Math.PI/180;
            var shape=new Excavation{Source=obj,X=x,Z=z,Y=CampFloor(x,z),Floor=PermanentDwellings.Floor(plan),Cos=Math.Cos(angle),Sin=Math.Sin(angle),Ramp=PermanentDwellings.EntranceRamp(plan),
                MinX=double.PositiveInfinity,MinZ=double.PositiveInfinity,MaxX=double.NegativeInfinity,MaxZ=double.NegativeInfinity};
            // CPU support covers every admitted active house. The separate
            // shader terrain-cut budget remains exactly32 excavated houses.
            bool cut=PermanentDwellings.Excavation(plan)>0&&row+2<=ExcavationRows;
            UploadOutline(plan.Footprint.Vertices,cut?row++:-1,ref shape);UploadOutline(shape.Ramp,cut?row++:-1,ref shape);excavations.Add(shape);
            excavationMaximumRadius=Math.Max(excavationMaximumRadius,Math.Max(Math.Max(shape.X-shape.MinX,shape.MaxX-shape.X),Math.Max(shape.Z-shape.MinZ,shape.MaxZ-shape.Z)));
        }
        var supportX=new double[excavations.Count];var supportZ=new double[excavations.Count];
        for(int i=0;i<excavations.Count;i++){supportX[i]=excavations[i].X;supportZ[i]=excavations[i].Z;}
        excavationIndex=excavations.Count==0?null:new NpcCampSiteIndex(supportX,supportZ);
        excavationOwner=this;Shader.SetGlobalInt("_WorldGenExcavationCount",row);
        if(row==0)return;
        if(excavationOutlines==null)excavationOutlines=new Texture2D(ExcavationColumns,ExcavationRows,TextureFormat.RGBAFloat,false,true){name="Local excavated polygon outlines",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        excavationOutlines.SetPixels(excavationPixels);excavationOutlines.Apply(false,false);
        Shader.SetGlobalTexture("_WorldGenExcavationOutlines",excavationOutlines);Shader.SetGlobalVectorArray("_WorldGenExcavationBounds",excavationBounds);
        Vector4 region=excavationBounds[0];for(int i=1;i<row;i++){var bounds=excavationBounds[i];region.x=Math.Min(region.x,bounds.x);region.y=Math.Min(region.y,bounds.y);region.z=Math.Max(region.z,bounds.z);region.w=Math.Max(region.w,bounds.w);}
        Shader.SetGlobalVector("_WorldGenExcavationRegion",region);
        Shader.SetGlobalMatrix("_WorldGenExcavationWorldToLocal",transform.worldToLocalMatrix);
    }
    void UploadOutline(V[] vertices,int row,ref Excavation shape)
    {
        double minX=double.PositiveInfinity,minZ=minX,maxX=double.NegativeInfinity,maxZ=maxX;
        if(row>=0)excavationPixels[row*ExcavationColumns]=new Color(vertices.Length,0,0,0);
        for(int i=0;i<vertices.Length;i++)
        {
            double x=shape.X+vertices[i].X*shape.Cos+vertices[i].Z*shape.Sin,z=shape.Z+vertices[i].Z*shape.Cos-vertices[i].X*shape.Sin;
            minX=Math.Min(minX,x);maxX=Math.Max(maxX,x);minZ=Math.Min(minZ,z);maxZ=Math.Max(maxZ,z);
            if(row>=0)excavationPixels[row*ExcavationColumns+i+1]=new Color((float)(x-originX),(float)(z-originZ),0,0);
        }
        if(row>=0)excavationBounds[row]=new Vector4((float)(minX-originX),(float)(minZ-originZ),(float)(maxX-originX),(float)(maxZ-originZ));
        shape.MinX=Math.Min(shape.MinX,minX);shape.MinZ=Math.Min(shape.MinZ,minZ);shape.MaxX=Math.Max(shape.MaxX,maxX);shape.MaxZ=Math.Max(shape.MaxZ,maxZ);
    }
    double ExcavatedGround(double x,double z,double original)
    {
        if(excavationFrame!=frame||excavationIndex==null)return original;
        var nearby=excavationIndex.Around(x,z,excavationMaximumRadius);int selected=int.MaxValue;double support=original;
        while(nearby.MoveNext())
        {
            int i=nearby.Current;if(i>=selected)continue;
            var shape=excavations[i];if(x<shape.MinX||x>shape.MaxX||z<shape.MinZ||z>shape.MaxZ)continue;
            double dx=x-shape.X,dz=z-shape.Z,lx=dx*shape.Cos-dz*shape.Sin,lz=dx*shape.Sin+dz*shape.Cos;
            var ramp=shape.Ramp;
            // Preserve ordinary camp ordering if admitted boundaries overlap;
            // bucket traversal order must not choose another support surface.
            if(RampTriangleHeight(ramp[0],ramp[1],ramp[2],lx,lz,out double y)||RampTriangleHeight(ramp[0],ramp[2],ramp[3],lx,lz,out y)){selected=i;support=shape.Y+y;}
            else if(shape.Source.Blueprint.Footprint.Contains(lx,lz)){selected=i;support=shape.Y+shape.Floor;}
        }
        return support;
    }
    static bool RampTriangleHeight(V a,V b,V c,double x,double z,out double y)
    {
        double determinant=(b.Z-c.Z)*(a.X-c.X)+(c.X-b.X)*(a.Z-c.Z);y=0;if(Math.Abs(determinant)<1e-9)return false;
        double u=((b.Z-c.Z)*(x-c.X)+(c.X-b.X)*(z-c.Z))/determinant,v=((c.Z-a.Z)*(x-c.X)+(a.X-c.X)*(z-c.Z))/determinant,w=1-u-v;
        if(u< -1e-8||v< -1e-8||w< -1e-8)return false;y=u*a.Y+v*b.Y+w*c.Y;return true;
    }
    void DisposeExcavations()
    {
        if(ReferenceEquals(excavationOwner,this)){Shader.SetGlobalInt("_WorldGenExcavationCount",0);excavationOwner=null;}
        if(excavationOutlines!=null)Destroy(excavationOutlines);excavationOutlines=null;excavations.Clear();excavationIndex=null;excavationMaximumRadius=0;excavationFrame=null;
    }
}
