using System;
using UnityEngine;
using WorldGen.Core;

static partial class LocalScatterMeshes
{
    // Prepared cereal clumps share stem roots across both geometric details.
    // Instances carry area/terrain placement; these models contain no stocks.
    public static Mesh BuildCropClump(float growth,int family,int detail,float span=1.2f,int sideCount=7,Func<float,float,bool> include=null)
    {
        using var b=new Builder();var rng=new Rng(719+family*101,"cultivated-clump");
        float ripe=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.7f,1,growth));var straw=new Color(.64f,.48f,.22f,0);var leaf=Color.Lerp(new Color(.25f,.39f,.105f,0),straw,ripe);
        bool stubble=detail==2;int stems=sideCount*sideCount;
        void Quad(Vector3 a,Vector3 c,Vector3 d,Vector3 e,Color color)
        {int at=b.V.Count;b.Add(a,color,Vector2.zero);b.Add(c,color,Vector2.right);b.Add(d,color,Vector2.one);b.Add(e,color,Vector2.up);b.Triangle(at,at+1,at+2);b.Triangle(at,at+2,at+3);}
        for(int i=0;i<stems;i++)
        {
            float x=((i%sideCount+.15f+.7f*(float)rng.Unit())/sideCount-.5f)*span,z=((i/sideCount+.15f+.7f*(float)rng.Unit())/sideCount-.5f)*span;
            float angle=(float)(rng.Unit()*Math.PI*2),height=(float)(.72+.45*rng.Unit())*Mathf.Max(.04f,growth);
            if(include!=null&&!include(x,z))continue;
            var bottom=new Vector3(x,.012f,z);var bend=new Vector3(Mathf.Cos(angle+1.3f),0,Mathf.Sin(angle+1.3f))*height*.1f;
            if(stubble)height=.08f;
            var top=bottom+Vector3.up*height+bend*(stubble?.09f:1);var across=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            if(detail==1)
            {
                // Three triangles per far stalk: a narrow upright silhouette
                // including its head, plus one real-sized leaf. No opaque deck.
                var farTip=top+Vector3.up*(growth>=.58f?height*.14f:0);float width=growth>=.58f?.012f:.004f;
                Quad(bottom-across*.0025f,bottom+across*.0025f,farTip+across*width,farTip-across*width,leaf);
                if(growth>=.06f)
                {
                    var start=Vector3.Lerp(bottom,top,.45f);var end=start+across*height*.23f+Vector3.up*height*.08f;var side=Vector3.Cross(across,Vector3.up)*height*.035f;
                    int a=b.Add(start,leaf,Vector2.zero),c=b.Add(end,leaf,Vector2.one),d=b.Add(start+side+Vector3.up*height*.13f,leaf,Vector2.up);b.Triangle(a,c,d);
                }
                continue;
            }
            if(detail==0)b.Tube(bottom,top,.0035f,.0018f,3,leaf);
            else Quad(bottom-across*.004f,bottom+across*.004f,top+across*.002f,top-across*.002f,stubble?straw:leaf);
            if(stubble||growth<.06f)continue;
            for(int j=0;j<2;j++)
            {
                float a=angle+j*2.5f;var direction=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));var start=Vector3.Lerp(bottom,top,.3f+j*.25f);var end=start+direction*height*.23f+Vector3.up*height*.08f;var side=Vector3.Cross(direction,Vector3.up)*height*.021f;
                Quad(start,Vector3.Lerp(start,end,.48f)+side,end,Vector3.Lerp(start,end,.48f)-side,leaf);
            }
            if(growth<.58f)continue;
            float head=height*.14f;var tip=top+Vector3.up*head+(family==3?bend*.9f:Vector3.zero);var grain=Color.Lerp(leaf,straw,.65f);
            if(detail==0)
            {
                if(family==2)b.Crown(Vector3.Lerp(top,tip,.5f),new Vector3(head*.18f,head*.65f,head*.18f),4,3,grain,i+family*29,.07f);
                else b.Tube(top,tip,head*.12f,head*.035f,4,grain);
            }
            else {var side=across*head*(family==2?.18f:.11f);Quad(top-side,top+side,tip+side*.3f,tip-side*.3f,grain);}
        }
        var mesh=b.Finish(false);mesh.name="Camp prepared cereal clump "+family+"/"+detail;
        var tags=new System.Collections.Generic.List<Vector2>(mesh.vertexCount);for(int i=0;i<mesh.vertexCount;i++)tags.Add(new Vector2(8,0));mesh.SetUVs(1,tags);return mesh;
    }
    // A whole stand is one mesh. No per-stem objects, colliders or updates.
    public static Mesh BuildCropStand(BuildingFootprint outline,float growth,float remaining,int family,int seed,Func<double,double,double> ground)
    {
        using(var b=new Builder())
        {
            var bounds=outline.Bounds;var rng=new Rng(seed,"cultivated-stems");
            float ripe=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.7f,1,growth));
            var green=new Color(.25f,.39f,.105f,0);var straw=new Color(.64f,.48f,.22f,0);
            var leaf=Color.Lerp(green,straw,ripe);
            int count=Math.Min(750,Math.Max(1,(int)Math.Ceiling(outline.Area*50)));
            for(int i=0;i<count;i++)
            {
                double x=bounds.minX+rng.Unit()*(bounds.maxX-bounds.minX),z=bounds.minZ+rng.Unit()*(bounds.maxZ-bounds.minZ);
                double height=.72+.45*rng.Unit(),angle=rng.Unit()*Math.PI*2;bool kept=rng.Unit()<remaining;
                if(!outline.Contains(x,z))continue;
                float h=(float)height*Mathf.Max(.04f,growth)*(kept?1:.09f);
                var bottom=new Vector3((float)x,(float)ground(x,z)+.012f,(float)z);
                var bend=new Vector3((float)Math.Cos(angle)*h*.1f,0,(float)Math.Sin(angle)*h*.1f);
                var top=bottom+Vector3.up*h+bend;
                b.Tube(bottom,top,.0035f,.0018f,3,leaf);
                if(!kept||growth<.06f)continue;
                for(int j=0;j<3;j++)
                {
                    float a=(float)angle+j*2.5f;var across=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    var start=Vector3.Lerp(bottom,top,.2f+j*.19f);var end=start+across*h*.19f+Vector3.up*h*.10f;
                    var side=Vector3.Cross(across,Vector3.up)*h*.018f;
                    int p=b.Add(start,leaf,Vector2.zero),q=b.Add(Vector3.Lerp(start,end,.48f)+side,leaf,Vector2.up),r=b.Add(end,leaf,Vector2.one),s=b.Add(Vector3.Lerp(start,end,.48f)-side,leaf,Vector2.right);
                    b.Triangle(p,q,r);b.Triangle(p,r,s);b.Triangle(r,q,p);b.Triangle(s,r,p);
                }
                if(growth<.58f)continue;
                float head=h*.13f;
                var tip=top+Vector3.up*head+(family==3?bend*.9f:Vector3.zero);
                if(family==2)b.Crown(Vector3.Lerp(top,tip,.5f),new Vector3(head*.18f,head*.65f,head*.18f),4,3,Color.Lerp(leaf,straw,.5f),seed+i,.07f);
                else
                {
                    b.Tube(top,tip,head*.13f,head*.035f,4,Color.Lerp(leaf,straw,.65f));
                    for(int j=0;j<4;j++)
                    {
                        var at=Vector3.Lerp(top,tip,.15f+j*.2f);float a=(float)angle+j*2.4f;var side=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                        b.Tube(at,at+side*head*.18f+Vector3.up*head*.25f,head*.025f,.0006f,3,straw);
                    }
                }
            }
            var mesh=b.Finish(false);mesh.name="Camp Cultivated grain stand";var tags=new System.Collections.Generic.List<Vector2>(mesh.vertexCount);for(int i=0;i<mesh.vertexCount;i++)tags.Add(new Vector2(8,0));mesh.SetUVs(1,tags);return mesh;
        }
    }
}
