using System;
using UnityEngine;
using WorldGen.Core;

static partial class LocalScatterMeshes
{
    // Reeds run down each roof pitch. Shared physical coordinates keep the
    // same material continuous across triangulation and near/far shells.
    static Vector2 LaterRoofUv(CampBlueprint plan,float x,float z)
    {
        float pitch=plan.FlatRoof?0:(float)((LaterDwellings.Peak(plan)-LaterDwellings.Eaves(plan))/(plan.WidthM*.5));
        return new Vector2(z,plan.FlatRoof?x:Mathf.Abs(x)*Mathf.Sqrt(1+pitch*pitch));
    }
    static int BuildLaterSurface(Builder b,CampBlueprint plan,CampComponent part,Vector3[] p)
    {
        var wood=new Color(.72f,.65f,.55f,0);var plaster=new Color(.9f,.86f,.74f,0);
        void Quad(Vector3 a,Vector3 c,Vector3 d,Vector3 e,Color color,bool roof=false)
        {
            int n=b.V.Count;float w=Vector3.Distance(a,c),h=Vector3.Distance(a,e);
            b.Add(a,color,roof?LaterRoofUv(plan,a.x,a.z):Vector2.zero);b.Add(c,color,roof?LaterRoofUv(plan,c.x,c.z):new Vector2(w,0));b.Add(d,color,roof?LaterRoofUv(plan,d.x,d.z):new Vector2(w,h));b.Add(e,color,roof?LaterRoofUv(plan,e.x,e.z):new Vector2(0,h));b.Triangle(n,n+1,n+2);b.Triangle(n,n+2,n+3);
        }
        if(part.Kind==CampPartKind.Wall||part.Kind==CampPartKind.Door)
        {
            bool door=part.Kind==CampPartKind.Door,stone=!door&&(part.Key.StartsWith("later-footing-",StringComparison.Ordinal)||plan.Wall==CampWall.Stone);
            var a=p[0];var c=p[1];var d=p[2];var e=p[3];var along=(c-a).normalized;var across=Vector3.Cross(along,Vector3.up).normalized*(float)(door?part.WidthM*.5:stone?.19:NeolithicConstruction.WallWidth(plan.Wall)*.5);
            var tint=door?wood:stone?new Color(.8f,.81f,.77f,0):plan.Wall==CampWall.MudBrick?new Color(.9f,.7f,.49f,0):plaster;
            Quad(a+across,c+across,d+across,e+across,tint);Quad(c-across,a-across,e-across,d-across,tint);
            Quad(a-across,a+across,e+across,e-across,tint);Quad(c+across,c-across,d-across,d+across,tint);Quad(e-across,e+across,d+across,d-across,tint);
            return door?21:stone?19:18;
        }
        if(part.Kind==CampPartKind.Cover||part.Kind==CampPartKind.RoofEarth||part.Kind==CampPartKind.Floor||part.Kind==CampPartKind.Earthwork)
        {
            int surface=part.Kind==CampPartKind.Cover?9:part.Kind==CampPartKind.RoofEarth?18:part.Kind==CampPartKind.Floor?7:8;
            var tint=part.Kind==CampPartKind.Cover?new Color(.7f,.62f,.4f,0):part.Kind==CampPartKind.RoofEarth?new Color(.7f,.58f,.4f,0):new Color(.44f,.35f,.22f,0);
            for(int i=0;i+3<p.Length;i+=4)
            {
                Quad(p[i],p[i+1],p[i+2],p[i+3],tint,part.Kind==CampPartKind.Cover);
            }
            if(part.Kind==CampPartKind.Cover&&!plan.FlatRoof)
            {
                // Only the outside eaves have fascia. Internal triangulation
                // edges must not turn into hanging strips under the ceiling.
                var outline=LaterDwellings.RoofOutline(plan).Vertices;
                for(int i=0;i<outline.Length;i++)
                {
                    var a=outline[i];var c=outline[(i+1)%outline.Length];
                    var x=new Vector3((float)a.X,(float)LaterDwellings.Roof(plan,a),(float)a.Z);var y=new Vector3((float)c.X,(float)LaterDwellings.Roof(plan,c),(float)c.Z);
                    Quad(x,y,y-Vector3.up*.12f,x-Vector3.up*.12f,tint);
                }
            }
            return surface;
        }
        if(part.Kind==CampPartKind.Binding)return 20;
        for(int i=1;i<p.Length;i++)
        {
            var a=p[i-1];var c=p[i];var direction=(c-a).normalized;var x=Vector3.Cross(direction,Mathf.Abs(direction.y)>.9f?Vector3.forward:Vector3.up).normalized*(float)part.WidthM*.5f;var z=Vector3.Cross(x.normalized,direction)*(float)part.WidthM*.5f;
            Quad(a-x-z,c-x-z,c+x-z,a+x-z,wood);Quad(a+x-z,c+x-z,c+x+z,a+x+z,wood);Quad(a+x+z,c+x+z,c-x+z,a-x+z,wood);Quad(a-x+z,c-x+z,c-x-z,a-x-z,wood);Quad(a-x-z,a+x-z,a+x+z,a-x+z,wood);Quad(c-x+z,c+x+z,c+x-z,c-x-z,wood);
        }
        return 20;
    }
}
