using System;
using System.Collections.Generic;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

/// <summary>One continuous inward rock shell, in metres relative to its entrance
/// floor. Cross sections use the same profile as character floor/ceiling queries.</summary>
public static class LocalCaveMeshes
{
    const int MaximumSectionRings=512;
    // Extra samples resolve the rolled floor margins without rounding away the
    // usable flat centre. No independent mesh noise can change walkable heights.
    static readonly double[] Lateral={-1,-.96,-.92,-.87,-.82,-.77,-.72,-.54,-.36,-.18,0,.18,.36,.54,.72,.77,.82,.87,.92,.96,1};
    public static Vector3 Origin(LocalCaveSystem cave,LocalTerrainFrame frame,double originX,double originZ)
    {
        TerrainHandoff.Coordinates(frame,cave.Entrance,out double x,out double z);
        return new Vector3((float)(x-originX),(float)frame.SurfaceY(cave.Entrance,cave.EntranceFloorM),(float)(z-originZ));
    }
    public static Mesh Build(LocalCaveSystem cave,LocalTerrainFrame frame)=>Build(cave,frame,-1);
    public static Mesh BuildSection(LocalCaveSystem cave,int sectionId,LocalTerrainFrame frame)
    {
        if(cave?.Sections!=null)for(int i=0;i<cave.Sections.Length;i++)if(cave.Sections[i].Id==sectionId)return Build(cave,frame,i);
        throw new ArgumentException("Unknown cave section.");
    }
    static Mesh Build(LocalCaveSystem cave,LocalTerrainFrame frame,int onlySection)
    {
        if(cave==null||frame==null||cave.Sections==null||cave.Sections.Length==0)throw new ArgumentException("A cave and its terrain frame are required.");
        var anchor=Origin(cave,frame,0,0);int across=Lateral.Length,perimeter=across*2;
        var vertices=new List<Vector3>();var normals=new List<Vector3>();var colors=new List<Color>();var uv=new List<Vector2>();var triangles=new List<int>();var centers=new List<Vector3>();
        double path=0;int rings=0;double phase=(cave.Id%65521)*.001;
        Vector3 Point(V point,double elevation)
        {
            TerrainHandoff.Coordinates(frame,point,out double x,out double z);
            return new Vector3((float)(x-anchor.x),(float)(frame.SurfaceY(point,elevation)-anchor.y),(float)(z-anchor.z));
        }
        Vector3 Surface(LocalCaveSection section,double t,int index)
        {
            bool ceiling=index>=across;int k=ceiling?perimeter-1-index:index;
            double lateral=Lateral[k]*section.WidthAt(t)*.5;section.Profile(t,lateral,out double floor,out double roof);
            return Point((section.Center(t)+section.Right(t)*(lateral/frame.RadiusM)).Unit,ceiling?roof:floor);
        }
        Vector3 Normal(int sectionIndex,double t,int index,Vector3 position,Vector3 inside)
        {
            var section=cave.Sections[sectionIndex];
            double epsilon=Math.Min(.02,.08/Math.Max(.1,(section.End-section.Start).Length*frame.RadiusM));
            Vector3 before,after;
            if(t==0&&sectionIndex>0)
            {var previous=cave.Sections[sectionIndex-1];double step=Math.Min(.02,.08/Math.Max(.1,(previous.End-previous.Start).Length*frame.RadiusM));before=Surface(previous,1-step,index);}
            else before=Surface(section,Math.Max(0,t-epsilon),index);
            if(t==1&&sectionIndex+1<cave.Sections.Length)
            {var next=cave.Sections[sectionIndex+1];double step=Math.Min(.02,.08/Math.Max(.1,(next.End-next.Start).Length*frame.RadiusM));after=Surface(next,step,index);}
            else after=Surface(section,Math.Min(1,t+epsilon),index);
            var around=Surface(section,t,(index+1)%perimeter)-Surface(section,t,(index+perimeter-1)%perimeter);
            var normal=Vector3.Cross(after-before,around).normalized;return Vector3.Dot(normal,inside-position)>=0?normal:-normal;
        }
        void Triangle(int a,int b,int c,Vector3 inward)
        {
            var normal=Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]);
            if(normal.sqrMagnitude<1e-12f)return;
            triangles.Add(a);triangles.Add(Vector3.Dot(normal,inward)>=0?b:c);triangles.Add(Vector3.Dot(normal,inward)>=0?c:b);
        }
        for(int sectionIndex=0;sectionIndex<cave.Sections.Length;sectionIndex++)
        {
            var section=cave.Sections[sectionIndex];
            double length=(section.End-section.Start).Length*frame.RadiusM;int steps=Math.Max(2,(int)Math.Ceiling(length/.65));
            if(onlySection>=0&&sectionIndex!=onlySection){path+=length;continue;}
            if(steps+1>MaximumSectionRings)throw new ArgumentException("Cave section exceeds its bounded local ring count.");
            for(int j=rings==0?0:1;j<=steps;j++)
            {
                double t=j/(double)steps,distance=path+length*t;var center=section.Center(t);var right=section.Right(t);
                section.Profile(t,0,out double centreFloor,out double centreRoof);centers.Add(Point(center,(centreFloor+centreRoof)*.5));
                for(int side=0;side<2;side++)for(int k=0;k<across;k++)
                {
                    double lateral=Lateral[side==0?k:across-1-k]*section.WidthAt(t)*.5;
                    if(!section.Profile(t,lateral,out double floor,out double ceiling))throw new ArgumentException("Cave boundary is outside its support profile.");
                    var at=(center+right*(lateral/frame.RadiusM)).Unit;var position=Point(at,side==0?floor:ceiling);vertices.Add(position);
                    normals.Add(Normal(sectionIndex,t,side*across+k,position,centers[rings]));
                    float variation=(float)(.94+.075*Math.Sin(distance*.23+position.x*.31+phase)+.04*Math.Sin(position.y*.8+position.z*.37));
                    float damp=(float)((side==0?.55:.22)+.15*Math.Sin(distance*.12+phase+lateral*.17));
                    colors.Add(new Color(variation,damp,side==0?.86f:.93f,1));uv.Add(new Vector2((float)distance,k/(float)(across-1)));
                }
                if(rings>0)
                {
                    int previous=(rings-1)*perimeter,current=rings*perimeter;var inside=(centers[rings-1]+centers[rings])*.5f;
                    for(int k=0;k<perimeter;k++)
                    {
                        int next=(k+1)%perimeter,a=previous+k,b=current+k,c=previous+next,d=current+next;
                        Triangle(a,b,c,inside-(vertices[a]+vertices[b]+vertices[c])/3);Triangle(c,b,d,inside-(vertices[c]+vertices[b]+vertices[d])/3);
                    }
                }
                rings++;
            }
            path+=length;
        }
        // The entrance ring stays open. The bounded descriptor's final section
        // is terminal; its inward wall closes the cave without an underground void.
        if(onlySection<0||onlySection==cave.Sections.Length-1)
        {
            int end=(rings-1)*perimeter,capRing=vertices.Count;var back=(centers[Math.Max(0,rings-2)]-centers[rings-1]).normalized;
            for(int k=0;k<perimeter;k++){vertices.Add(vertices[end+k]);normals.Add(back);colors.Add(colors[end+k]);uv.Add(uv[end+k]);}
            int cap=vertices.Count;vertices.Add(centers[rings-1]);normals.Add(back);colors.Add(new Color(.96f,.3f,.8f,1));uv.Add(new Vector2((float)path,.5f));
            for(int k=0;k<perimeter;k++)Triangle(cap,capRing+k,capRing+(k+1)%perimeter,back);
        }
        var mesh=new Mesh{name="Local cave rock "+cave.Id.ToString("x16")+(onlySection<0?"":" section "+cave.Sections[onlySection].Id)};
        if(vertices.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();return mesh;
    }
}
