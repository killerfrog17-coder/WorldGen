using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WorldGen.Core;

public sealed partial class LocalTerrainExplorer
{
    sealed class GarmentVisual
    {
        public SkinnedMeshRenderer Skin,Source;
        public MeshRenderer[] Folded;
        public SkinnedMeshRenderer[] HoodHair=Array.Empty<SkinnedMeshRenderer>();
        public bool[] HairEnabled=Array.Empty<bool>();
    }
    readonly Dictionary<GameObject,GarmentVisual> garmentVisuals=new Dictionary<GameObject,GarmentVisual>();
    readonly Dictionary<(Mesh,PossessionKind),Mesh> garmentMeshes=new Dictionary<(Mesh,PossessionKind),Mesh>();
    static SkinnedMeshRenderer GarmentBody(Transform body)
    {
        return body.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r=>r.sharedMesh!=null&&(r.name.EndsWith(".body",StringComparison.OrdinalIgnoreCase)||r.name.EndsWith("_body",StringComparison.OrdinalIgnoreCase)))
            ??body.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r=>r.sharedMesh!=null&&!r.sharedMesh.name.StartsWith("Fitted garment ")&&!r.sharedMesh.name.StartsWith("Paleolithic garment ")).OrderByDescending(r=>r.sharedMesh.vertexCount).FirstOrDefault();
    }
    // These are sewn volumes with their own topology. The native body supplies
    // measurements and skin weights, never clothing triangles or cutout masks.
    sealed class GarmentPattern
    {
        public readonly Vector3[] Body;
        public readonly BoneWeight[] Weights;
        public readonly string[] Dominant;
        public readonly Vector3 Right,Up,Forward;
        public readonly float Height,Floor;
        readonly Mesh native;
        public float SurfaceTag=4;
        readonly Dictionary<string,int> bones=new Dictionary<string,int>();
        readonly List<Vector3> positions=new List<Vector3>();
        readonly List<BoneWeight> weights=new List<BoneWeight>();
        readonly List<Vector2> uv=new List<Vector2>(),tags=new List<Vector2>();
        readonly List<Color> colors=new List<Color>();
        readonly List<int> triangles=new List<int>();
        public GarmentPattern(Mesh mesh,SkinnedMeshRenderer source,Transform body)
        {
            native=mesh;Right=source.transform.InverseTransformDirection(body.right).normalized;Up=source.transform.InverseTransformDirection(body.up).normalized;Forward=source.transform.InverseTransformDirection(body.forward).normalized;
            Body=mesh.vertices.Select(ToPattern).ToArray();Weights=mesh.boneWeights;
            if(Weights.Length!=Body.Length)throw new InvalidOperationException("Garment body lacks native skin weights: "+source.name);
            for(int i=0;i<source.bones.Length;i++)if(source.bones[i]!=null)bones[source.bones[i].name]=i;
            Dominant=new string[Body.Length];
            for(int i=0;i<Body.Length;i++)
            {
                var w=Weights[i];int b=w.boneIndex0;float largest=w.weight0;
                if(w.weight1>largest){largest=w.weight1;b=w.boneIndex1;}
                if(w.weight2>largest){largest=w.weight2;b=w.boneIndex2;}
                if(w.weight3>largest)b=w.boneIndex3;
                Dominant[i]=b<source.bones.Length&&source.bones[b]!=null?source.bones[b].name:"";
            }
            Floor=Body.Min(p=>p.y);Height=Body.Max(p=>p.y)-Floor;
        }
        Vector3 ToPattern(Vector3 p)=>new Vector3(Vector3.Dot(p,Right),Vector3.Dot(p,Up),Vector3.Dot(p,Forward));
        Vector3 ToNative(Vector3 p)=>Right*p.x+Up*p.y+Forward*p.z;
        public Vector3 Bone(string name)
        {
            if(!bones.TryGetValue(name,out int i))throw new InvalidOperationException("Garment fitting requires native bone "+name);
            return ToPattern(native.bindposes[i].inverse.MultiplyPoint3x4(Vector3.zero));
        }
        public int[] Region(Func<string,bool> include)=>Enumerable.Range(0,Body.Length).Where(i=>include(Dominant[i])).ToArray();
        public static bool Torso(string name)=>name=="pelvis"||name.StartsWith("spine")||name.StartsWith("clavicle");
        public Vector3 Section(float y,int[] region,float band=.025f)
        {
            float x=0,front=0,back=0;bool found=false;
            foreach(int i in region)if(Mathf.Abs(Body[i].y-y)<Height*band)
            {x=Mathf.Max(x,Mathf.Abs(Body[i].x));front=Mathf.Max(front,Body[i].z);back=Mathf.Min(back,Body[i].z);found=true;}
            if(!found)
            {
                int best=region[0];foreach(int i in region)if(Mathf.Abs(Body[i].y-y)<Mathf.Abs(Body[best].y-y))best=i;
                return Section(Body[best].y,region,band*1.5f);
            }
            return new Vector3(x,front,-back);
        }
        BoneWeight Weight(Vector3 p,int[] region)
        {
            float distance=float.MaxValue;int nearest=region[0];
            foreach(int i in region){float d=(Body[i]-p).sqrMagnitude;if(d<distance){distance=d;nearest=i;}}
            return Weights[nearest];
        }
        public int Add(Vector3 p,Vector2 tex,int[] region,Color color,float surface=-1,Vector3? weightPoint=null)
        {
            int index=positions.Count;positions.Add(ToNative(p));weights.Add(Weight(weightPoint??p,region));uv.Add(tex);tags.Add(new Vector2(surface<0?SurfaceTag:surface,0));colors.Add(color);return index;
        }
        public void Join(int[] a,int[] b)
        {
            for(int i=0;i<a.Length-1;i++){triangles.Add(a[i]);triangles.Add(b[i]);triangles.Add(a[i+1]);triangles.Add(a[i+1]);triangles.Add(b[i]);triangles.Add(b[i+1]);}
        }
        public void Surface(int rows,int columns,Func<int,float,Vector3> point,int[] region,Color color,Func<Vector3,Vector3> weightPoint=null,float surface=-1)
        {
            int[] previous=null;
            for(int row=0;row<rows;row++)
            {
                var ring=new int[columns+1];
                for(int i=0;i<=columns;i++){float u=i/(float)columns;var p=point(row,u);ring[i]=Add(p,new Vector2(u,row/(float)(rows-1)),region,color,surface,weightPoint==null?(Vector3?)null:weightPoint(p));}
                if(previous!=null)Join(previous,ring);previous=ring;
            }
        }
        public void Tube(Vector3[] centers,float[] radiiX,float[] radiiZ,Vector3 across,int[] region,Color color,float surface=-1)
        {
            Surface(centers.Length,20,(row,u)=>
            {
                var axis=(centers[Mathf.Min(row+1,centers.Length-1)]-centers[Mathf.Max(0,row-1)]).normalized;
                var x=(across-axis*Vector3.Dot(axis,across)).normalized;var z=Vector3.Cross(x,axis).normalized;float a=u*Mathf.PI*2;
                return centers[row]+x*(Mathf.Cos(a)*radiiX[row])+z*(Mathf.Sin(a)*radiiZ[row]);
            },region,color,surface:surface);
        }
        public Mesh Finish(PossessionKind kind)
        {
            var mesh=new Mesh{name="Fitted garment "+kind};mesh.SetVertices(positions);mesh.SetUVs(0,uv);mesh.SetUVs(1,tags);mesh.SetColors(colors);mesh.boneWeights=weights.ToArray();mesh.bindposes=native.bindposes;mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
    }
    Mesh GarmentMesh(SkinnedMeshRenderer source,PossessionKind kind,Transform body)
    {
        var native=HumanNativeMesh(source.sharedMesh);var key=(native,kind);if(garmentMeshes.TryGetValue(key,out var cached))return cached;
        var garmentKind=kind;var p=new GarmentPattern(native,source,body);
        p.SurfaceTag=kind==PossessionKind.WovenTunic||kind==PossessionKind.WovenTrousers?11:kind==PossessionKind.WoolCloak?12:kind==PossessionKind.LeatherBoots?14:kind==PossessionKind.MailShirt?16:4;
        if(kind==PossessionKind.WovenTunic||kind==PossessionKind.MailShirt)kind=PossessionKind.HideTunic;
        else if(kind==PossessionKind.WovenTrousers)kind=PossessionKind.HideLeggings;
        else if(kind==PossessionKind.LeatherBoots)kind=PossessionKind.HideFootwear;
        float h=p.Height,ease=h*(kind==PossessionKind.FurCoat?.018f:.012f);var leather=new Color(.62f,.49f,.35f,0);var fur=new Color(.8f,.7f,.56f,1);
        var cloth=garmentKind==PossessionKind.WovenTunic?new Color(.76f,.72f,.61f,0):garmentKind==PossessionKind.MailShirt?new Color(.62f,.64f,.66f,0):kind==PossessionKind.FurCoat?fur:leather;
        var pelvis=p.Bone("pelvis");var neck=p.Bone("neck_01");var torso=p.Region(GarmentPattern.Torso);
        if(kind==PossessionKind.WoolCloak)
        {
            // An open-front shoulder mantle: long flared panels hang free of
            // the arms and legs instead of duplicating a sleeved body shell.
            var shoulder=p.Bone("upperarm_l");var hip=p.Section(pelvis.y,torso,.04f);var chest=p.Section(neck.y-h*.08f,torso,.04f);
            float hem=p.Floor+h*.25f;var ys=new[]{neck.y+h*.014f,neck.y+h*.009f,shoulder.y-h*.012f,neck.y-h*.09f,pelvis.y+h*.03f,hem+h*.016f,hem,hem+h*.004f};
            var wool=new Color(.42f,.39f,.33f,0);
            p.Surface(ys.Length,40,(row,u)=>
            {
                float opening=row<2?.25f:Mathf.Lerp(.3f,.72f,(row-2)/5f);float a=Mathf.Lerp(opening,Mathf.PI*2-opening,u);
                float width=row<2?h*.07f:row==2?Mathf.Abs(shoulder.x)+h*.032f:Mathf.Lerp(chest.x+h*.045f,hip.x+h*.115f,(row-3)/4f);
                float depth=row<2?h*.055f:row==2?chest.y+h*.025f:Mathf.Lerp(Mathf.Max(chest.y,chest.z)+h*.035f,hip.y+h*.1f,(row-3)/4f);
                float fold=row<2?0:h*.009f*Mathf.Cos(a*9)*(row<4?.3f:1);float yy=ys[row];if(row==2)yy=Mathf.Lerp(neck.y-h*.005f,yy,Mathf.Abs(Mathf.Sin(a)));
                return new Vector3(Mathf.Sin(a)*(width+fold),yy,Mathf.Cos(a)*(depth+fold));
            },torso,wool,v=>new Vector3(v.x,Mathf.Max(pelvis.y,v.y),v.z));
        }
        else if(kind==PossessionKind.HideTunic||kind==PossessionKind.HideWrap||kind==PossessionKind.FurCoat)
        {
            bool wrap=kind==PossessionKind.HideWrap,coat=kind==PossessionKind.FurCoat;
            float hem=pelvis.y-h*(coat?.16f:wrap?.075f:.11f),waist=pelvis.y+h*.055f,chest=neck.y-h*.075f,shoulder=p.Bone("upperarm_l").y;
            var hip=p.Section(pelvis.y,torso,.045f);var middle=p.Section(waist,torso);var upper=p.Section(chest,torso,.04f);
            var y=new[]{hem+h*.004f,hem,hem+h*.014f,pelvis.y,waist,chest,shoulder,neck.y+h*.012f,neck.y+h*.012f};
            p.Surface(y.Length,32,(row,u)=>
            {
                float a=coat?Mathf.Lerp(.075f,Mathf.PI*2-.075f,u):u*Mathf.PI*2,side=Mathf.Sin(a),front=Mathf.Cos(a);Vector3 s=row<4?hip:row==4?middle:upper;
                float width=s.x+ease,depth=(front>=0?s.y:s.z)+ease;
                if(row<3){width+=h*.022f;depth+=h*.018f;}
                if(row==0){width-=h*.003f;depth-=h*.003f;}
                float yy=y[row];
                if(row==6){width=Mathf.Max(width,Mathf.Abs(p.Bone("upperarm_l").x)+h*.016f);yy=Mathf.Lerp(neck.y-h*.01f,shoulder,Mathf.Abs(side));depth*=.88f;}
                if(row>=7){width=h*.065f;depth=h*(front>=0?.052f:.047f);yy-=front>0?h*.026f*front:0;if(row==8){width+=h*.003f;depth+=h*.003f;yy-=h*.004f;}}
                float fold=(row<6?h*.003f:0)*Mathf.Cos(a*8)*(row==4?.3f:1);
                return new Vector3(side*(width+fold),yy,front*(depth+fold));
            },torso,cloth,v=>new Vector3(v.x,Mathf.Max(pelvis.y,v.y),v.z));
            if(!wrap)foreach(string side in new[]{"l","r"})
            {
                var arm=p.Region(n=>n=="clavicle_"+side||n=="upperarm_"+side||n=="lowerarm_"+side);
                Vector3 start=p.Bone("upperarm_"+side),elbow=p.Bone("lowerarm_"+side),wrist=p.Bone("hand_"+side);float upperRadius=0,lowerRadius=0;
                foreach(int i in arm)
                {
                    Vector3 axis=(elbow-start).normalized;float t=Vector3.Dot(p.Body[i]-start,axis);float r=(p.Body[i]-start-axis*t).magnitude;
                    if(t>0&&t<Vector3.Distance(start,elbow)*.65f)upperRadius=Mathf.Max(upperRadius,r);
                    axis=(wrist-elbow).normalized;t=Vector3.Dot(p.Body[i]-elbow,axis);r=(p.Body[i]-elbow-axis*t).magnitude;
                    if(t>Vector3.Distance(elbow,wrist)*.3f&&t<Vector3.Distance(elbow,wrist)*.8f)lowerRadius=Mathf.Max(lowerRadius,r);
                }
                upperRadius=Mathf.Clamp(upperRadius,h*.043f,h*.085f)+ease*.65f;lowerRadius=Mathf.Clamp(lowerRadius,h*.028f,h*.05f)+ease*.55f;
                var end=Vector3.Lerp(elbow,wrist,coat?.94f:garmentKind==PossessionKind.WovenTunic?.85f:garmentKind==PossessionKind.MailShirt?.08f:.4f);var centers=new[]{Vector3.Lerp(start,neck,.12f),start,Vector3.Lerp(start,elbow,.45f),elbow,Vector3.Lerp(elbow,end,.7f),end,end-(end-elbow).normalized*h*.004f};
                var radii=new[]{upperRadius,upperRadius,upperRadius*.95f,Mathf.Lerp(upperRadius,lowerRadius,.7f),lowerRadius,lowerRadius,lowerRadius-h*.002f};
                p.Tube(centers,radii,radii,Vector3.forward,arm,cloth);
            }
        }
        else if(kind==PossessionKind.HideLeggings)
        {
            var hip=p.Section(pelvis.y,torso,.045f);float waist=pelvis.y+h*.065f,crotch=pelvis.y-h*.065f;
            // Each leg's top follows half the waist and a shared U-shaped
            // crotch seam. The waist remains one opening, not two hip tubes.
            foreach(string side in new[]{"l","r"})
            {
                var leg=p.Region(n=>n=="pelvis"||n=="thigh_"+side||n=="calf_"+side);var thigh=p.Bone("thigh_"+side);var knee=p.Bone("calf_"+side);var ankle=p.Bone("foot_"+side);float sign=Mathf.Sign(thigh.x),thighRadius=h*.065f,calfRadius=h*.043f;
                foreach(int i in leg)
                {
                    var v=p.Body[i];if(Mathf.Abs(v.y-(thigh.y+knee.y)*.5f)<h*.025f)thighRadius=Mathf.Max(thighRadius,Mathf.Abs(v.x-Mathf.Lerp(thigh.x,knee.x,.5f)));
                    if(Mathf.Abs(v.y-(knee.y+ankle.y)*.5f)<h*.025f)calfRadius=Mathf.Max(calfRadius,Mathf.Abs(v.x-Mathf.Lerp(knee.x,ankle.x,.5f)));
                }
                p.Surface(9,24,(row,u)=>
                {
                    float a=u*Mathf.PI*2;Vector3 c;float rx,rz;
                    if(row==0)
                    {
                        float outside=Mathf.Sin(a);float z=Mathf.Cos(a)*(Mathf.Cos(a)>=0?hip.y+ease:hip.z+ease);
                        return new Vector3(sign*Mathf.Max(0,outside)*(hip.x+ease),outside>=0?waist:waist+(waist-crotch)*outside,z);
                    }
                    float t=.23f+(row-1)/7f*.77f;c=t<.5f?Vector3.Lerp(thigh,knee,t*2):Vector3.Lerp(knee,ankle,(t-.5f)*2);rx=rz=Mathf.Lerp(thighRadius,calfRadius,t)+ease*.65f;
                    if(row==8){c.y+=h*.025f;rx-=h*.004f;rz-=h*.004f;}
                    return c+new Vector3(sign*Mathf.Sin(a)*rx,0,Mathf.Cos(a)*rz);
                },leg,leather);
            }
        }
        else if(kind==PossessionKind.HideHood)
        {
            var head=p.Bone("head");var region=p.Region(n=>n=="head"||n.StartsWith("neck")||n.StartsWith("spine")||n.StartsWith("clavicle"));var skull=p.Region(n=>n=="head");
            float top=skull.Max(i=>p.Body[i].y)+h*.012f;float bottom=head.y-h*.03f;var section=p.Section(head.y+h*.04f,skull,.045f);float rx=section.x+h*.019f,rz=(section.y+section.z)*.5f+h*.016f,hoodCenter=(section.y-section.z)*.5f;
            var ys=new[]{neck.y-h*.065f,neck.y-h*.018f,bottom,head.y+h*.025f,top-h*.055f,top-h*.022f,top};
            var openings=new[]{0f,.12f,.95f,1.02f,.86f,.48f,0f};
            p.Surface(ys.Length,36,(row,u)=>
            {
                float a=Mathf.Lerp(openings[row],Mathf.PI*2-openings[row],u);float x=rx,z=rz;
                if(row<2){x=h*(row==0?.19f:.11f);z=h*(row==0?.115f:.09f);}
                if(row==5){x*=.78f;z*=.82f;}if(row==6){x=0;z=0;}
                return new Vector3(Mathf.Sin(a)*x,ys[row],hoodCenter+Mathf.Cos(a)*z-h*.008f);
            },region,leather);
            // A turned face edge gives the aperture a sewn rim rather than the
            // ragged outline of a removed face-shaped patch of body polygons.
            foreach(bool left in new[]{false,true})
                p.Surface(5,1,(row,u)=>
                {
                    int r=row+1;float a=left?openings[r]:Mathf.PI*2-openings[r],scale=r==5?.8f:1;
                    return new Vector3(Mathf.Sin(a)*(rx*scale-h*.003f*u),ys[r],hoodCenter+Mathf.Cos(a)*(rz*scale-h*.003f*u)-h*.008f);
                },region,leather);
        }
        else if(kind==PossessionKind.HideFootwear)
        {
            foreach(string side in new[]{"l","r"})
            {
                var foot=p.Region(n=>(n.StartsWith("foot")||n.StartsWith("ball")||n.StartsWith("toe"))&&n.EndsWith("_"+side));var region=p.Region(n=>(n.StartsWith("foot")||n.StartsWith("ball")||n.StartsWith("toe")||n.StartsWith("calf"))&&n.EndsWith("_"+side));
                var ankle=p.Bone("foot_"+side);float minx=foot.Min(i=>p.Body[i].x)-h*.006f,maxx=foot.Max(i=>p.Body[i].x)+h*.006f,minz=foot.Min(i=>p.Body[i].z)-h*.008f,maxz=foot.Max(i=>p.Body[i].z)+h*.009f,sole=foot.Min(i=>p.Body[i].y)-h*.003f;
                p.Surface(8,24,(row,u)=>
                {
                    float a=u*Mathf.PI*2;Vector3 c;float x,z,y;
                    if(row<4)
                    {
                        c=new Vector3((minx+maxx)*.5f,0,(minz+maxz)*.5f);x=(maxx-minx)*.5f;z=(maxz-minz)*.5f;y=sole+h*(row<2?0:row==2?.009f:.037f);
                        if(row==0){x=0;z=0;}else if(row==1){x*=.95f;z*=.97f;}
                    }
                    else{c=ankle;x=h*.04f;z=h*.045f;y=Mathf.Lerp(ankle.y,ankle.y+h*.105f,(row-4)/3f);if(row==7){x-=h*.002f;z-=h*.002f;}}
                    return new Vector3(c.x+Mathf.Sin(a)*x,y,c.z+Mathf.Cos(a)*z);
                },region,leather);
            }
        }
        else throw new InvalidOperationException("No fitted garment pattern for "+kind);
        var mesh=p.Finish(garmentKind);garmentMeshes.Add(key,mesh);return mesh;
    }
    void PoseGarment(GameObject root,Possession item,Transform body)
    {
        if(!garmentVisuals.TryGetValue(root,out var visual))
        {
            var source=GarmentBody(body);if(source==null)return;
            var child=new GameObject("Fitted sewn garment");child.layer=root.layer;child.transform.SetParent(root.transform,false);
            var renderer=child.AddComponent<SkinnedMeshRenderer>();renderer.sharedMesh=GarmentMesh(source,item.Kind,body);renderer.bones=source.bones;renderer.rootBone=source.rootBone;renderer.sharedMaterial=PortableMaterial();renderer.localBounds=source.localBounds;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;renderer.receiveShadows=true;
            visual=new GarmentVisual{Skin=renderer,Source=source,Folded=root.GetComponentsInChildren<MeshRenderer>()};garmentVisuals.Add(root,visual);
            if(item.Kind==PossessionKind.HideHood){visual.HoodHair=body.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r=>GarmentHair(r.name)).ToArray();visual.HairEnabled=visual.HoodHair.Select(r=>r.enabled).ToArray();}
        }
        foreach(var folded in visual.Folded)folded.enabled=false;foreach(var hair in visual.HoodHair)if(hair!=null)hair.enabled=false;
        visual.Skin.enabled=true;root.transform.SetPositionAndRotation(visual.Source.transform.position,visual.Source.transform.rotation);
        var size=visual.Source.transform.lossyScale;var parent=root.transform.parent==null?Vector3.one:root.transform.parent.lossyScale;
        root.transform.localScale=new Vector3(size.x/parent.x,size.y/parent.y,size.z/parent.z);RefreshPortableRoot(root,item);
    }
    void PoseRigidHelmetHair(GameObject root,Transform body)
    {
        if(!garmentVisuals.TryGetValue(root,out var visual))
        {
            var hair=body.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r=>GarmentHair(r.name)&&!GarmentBeard(r.name)).ToArray();
            visual=new GarmentVisual{Folded=Array.Empty<MeshRenderer>(),HoodHair=hair,HairEnabled=hair.Select(r=>r.enabled).ToArray()};garmentVisuals.Add(root,visual);
        }
        foreach(var hair in visual.HoodHair)if(hair!=null)hair.enabled=false;
    }
    static bool GarmentBeard(string name)=>name.IndexOf("beard",StringComparison.OrdinalIgnoreCase)>=0||name.IndexOf("moustache",StringComparison.OrdinalIgnoreCase)>=0;
    void RestoreFoldedGarment(GameObject root)
    {
        RestoreCarryVisual(root);if(!garmentVisuals.TryGetValue(root,out var visual))return;if(visual.Skin!=null)visual.Skin.enabled=false;foreach(var folded in visual.Folded)folded.enabled=true;
        for(int i=0;i<visual.HoodHair.Length;i++)if(visual.HoodHair[i]!=null)visual.HoodHair[i].enabled=visual.HairEnabled[i];
    }
    static bool GarmentHair(string name){name=name.ToLowerInvariant();return name.Contains("hair")||name.Contains("ponytail")||name.Contains("short0");}
    void DisposeGarments(){foreach(var carry in carryVisuals.Values)if(carry.Skin!=null)Destroy(carry.Skin.gameObject);carryVisuals.Clear();carryProfiles.Clear();carryBodies.Clear();garmentVisuals.Clear();foreach(var mesh in garmentMeshes.Values)if(mesh!=null)Destroy(mesh);garmentMeshes.Clear();}
}
