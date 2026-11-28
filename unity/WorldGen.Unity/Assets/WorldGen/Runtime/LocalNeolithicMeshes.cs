using System;
using UnityEngine;
using WorldGen.Core;

static partial class LocalScatterMeshes
{
    // A whole stand is one mesh. No per-stem objects, colliders or updates.
    public static Mesh BuildCropStand(BuildingFootprint outline,float growth,float remaining,int family,int seed,Func<double,double,double> ground)
    {
        using(var b=new Builder())
        {
            var bounds=outline.Bounds;var rng=new Rng(seed,"cultivated-stems");
            float ripe=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.7f,1,growth));
            var green=new Color(.25f,.39f,.105f,0);var straw=new Color(.64f,.48f,.22f,0);
            var leaf=Color.Lerp(green,straw,ripe);
            int count=Math.Min(750,Math.Max(1,(int)Math.Ceiling(outline.Area*15)));
            for(int i=0;i<count;i++)
            {
                double x=bounds.minX+rng.Unit()*(bounds.maxX-bounds.minX),z=bounds.minZ+rng.Unit()*(bounds.maxZ-bounds.minZ);
                double height=.72+.45*rng.Unit(),angle=rng.Unit()*Math.PI*2;bool kept=rng.Unit()<remaining;
                if(!outline.Contains(x,z))continue;
                float h=(float)height*Mathf.Max(.04f,growth)*(kept?1:.09f);
                var bottom=new Vector3((float)x,(float)ground(x,z)+.012f,(float)z);
                var bend=new Vector3((float)Math.Cos(angle)*h*.1f,0,(float)Math.Sin(angle)*h*.1f);
                var top=bottom+Vector3.up*h+bend;
                b.Tube(bottom,top,.006f,.003f,3,leaf);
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
            var mesh=b.Finish(false);mesh.name="Camp Cultivated grain stand";return mesh;
        }
    }
}
