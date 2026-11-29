using System;
using UnityEngine;
using WorldGen.Core;

static partial class LocalScatterMeshes
{
    public static Mesh BuildCopperHearth(bool covered)
    {
        using var b=new Builder();const int sides=32;int rings=covered?6:3;
        for(int y=0;y<=rings;y++)for(int i=0;i<=sides;i++)
        {
            float a=i*Mathf.PI*2/sides,t=y/(float)rings;
            // A thin actual clay lining, plus the separately supplied banked
            // cover. Leave a real top opening and space for the air nozzle.
            float radius=covered?Mathf.Lerp(.24f,.045f,t):t<.5f?.29f:.255f;
            float height=covered?.055f+Mathf.Sin(t*Mathf.PI*.5f)*.19f:Mathf.Sin(t*Mathf.PI)*.065f;
            float rough=1+.018f*Mathf.Sin(a*7)+.01f*Mathf.Sin(a*13);
            b.Add(new Vector3(Mathf.Cos(a)*radius*rough,height,Mathf.Sin(a)*radius*rough),new Color(.43f,.255f,.125f,0),new Vector2(i/(float)sides,t));
        }
        for(int y=0;y<rings;y++)for(int i=0;i<sides;i++){int a=y*(sides+1)+i;b.Triangle(a,a+sides+1,a+1);b.Triangle(a+1,a+sides+1,a+sides+2);}
        var mesh=b.Finish(false);mesh.name="Camp owned clay hearth lining";var tags=new System.Collections.Generic.List<Vector2>(mesh.vertexCount);for(int i=0;i<mesh.vertexCount;i++)tags.Add(new Vector2(8,0));mesh.SetUVs(1,tags);return mesh;
    }
    // A continuous mineralized seam, with secondary patches, is sampled only
    // while preparing the existing rock model. All LODs use the same function;
    // no glow, shader, per-rock material or scene object is introduced.
    static float CopperSeam(int variant,Vector3 point)
    {
        float phase=CopperOccurrences.HostVariant(variant)*.173f;
        float seam=Mathf.Abs(Mathf.Sin(point.x*10.1f+point.y*6.7f+point.z*8.3f+phase+.42f*Mathf.Sin(point.y*14+point.z*7)));
        float patches=.5f+.5f*Mathf.Sin(point.x*19.7f-point.y*12.3f+point.z*15.1f+phase*2);
        return Mathf.SmoothStep(0,1,Mathf.Clamp01((.59f-seam)/.33f))*(.65f+.35f*patches);
    }
    public static Color CopperRockSurface(int variant,Vector3 point,Color original)
    {
        var kind=CopperOccurrences.Kind(variant);if(kind==CopperOccurrenceKind.None)return original;
        float seam=CopperSeam(variant,point);
        if(kind==CopperOccurrenceKind.TinOre)return Color.Lerp(original,new Color(.16f,.12f,.08f,original.a),seam*.8f);
        if(kind==CopperOccurrenceKind.IronOre)return Color.Lerp(original,new Color(.54f,.17f,.055f,original.a),seam*.8f);
        var mineral=kind==CopperOccurrenceKind.NativeCopper&&seam>.7f?new Color(2.1f,.95f,.4f,original.a):new Color(.12f,1.55f,.64f,original.a);
        return Color.Lerp(original,mineral,seam*.88f);
    }
    public static Color CopperPortableSurface(Possession item,Vector3 point,Color original)
    {
        if(item.Kind==PossessionKind.CopperMetal)
        {
            float patina=CopperSeam(item.Variant,point)*.16f;return Color.Lerp(new Color(.76f,.36f,.18f,original.a),new Color(.1f,.39f,.24f,original.a),patina);
        }
        if(item.Kind!=PossessionKind.CopperOre&&item.Kind!=PossessionKind.CrushedCopperOre)return original;
        return Color.Lerp(original,new Color(.055f,.46f,.22f,original.a),CopperSeam(item.Variant,point)*.9f);
    }
    public static void TintCopperMesh(Mesh mesh,Possession item)
    {
        if(item.Kind!=PossessionKind.CopperOre&&item.Kind!=PossessionKind.CrushedCopperOre&&item.Kind!=PossessionKind.CopperMetal)return;
        var vertices=mesh.vertices;var colors=mesh.colors;
        for(int i=0;i<colors.Length;i++)colors[i]=CopperPortableSurface(item,vertices[i],colors[i]);mesh.colors=colors;
    }
}
public sealed partial class LocalTerrainExplorer
{
    static Possession CopperRockPossession(ScatterInstance source)=>CopperOccurrences.Create(source);
}
