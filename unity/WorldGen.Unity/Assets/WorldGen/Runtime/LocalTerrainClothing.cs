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
    const float FittedShadowDistance=24;
    static bool TightGarmentShadow(PossessionKind kind)=>kind==PossessionKind.HideTunic||kind==PossessionKind.WovenTunic||kind==PossessionKind.MailShirt||kind==PossessionKind.HideLeggings||kind==PossessionKind.WovenTrousers||kind==PossessionKind.HideFootwear||kind==PossessionKind.LeatherBoots;
    UnityEngine.Rendering.ShadowCastingMode FittedShadowMode(Transform body,int layer)
    {
        bool far=layer==30&&body!=humanPlayer?.Root.transform&&(body.position-view.transform.position).sqrMagnitude>FittedShadowDistance*FittedShadowDistance;
        return far?UnityEngine.Rendering.ShadowCastingMode.Off:UnityEngine.Rendering.ShadowCastingMode.On;
    }
    void UpdateNpcGarmentShadows(HumanActor actor)
    {
        var mode=FittedShadowMode(actor.Root.transform,30);
        foreach(var prop in actor.NpcProps)
        {
            if(garmentVisuals.TryGetValue(prop.Root,out var garment)&&garment.Skin!=null&&TightGarmentShadow(prop.Item.Kind)&&garment.Skin.shadowCastingMode!=mode)garment.Skin.shadowCastingMode=mode;
            if(carryVisuals.TryGetValue(prop.Root,out var carry)&&carry.Skin!=null&&carry.Skin.shadowCastingMode!=mode)carry.Skin.shadowCastingMode=mode;
        }
    }
    // Invoked by the existing native performance runner on its actual actors.
    // Change only the camera position and caster policy, never poses or meshes.
    string VerifyNpcGarmentShadowDetail(int expectedResidents=96)
    {
        if(livingPeople.Count!=expectedResidents)throw new InvalidOperationException("Garment shadow proof requires "+expectedResidents+" actual live residents, got "+livingPeople.Count);
        var camera=view.transform.position;var actors=livingPeople.Values.ToArray();
        foreach(var actor in actors)UpdateNpcGarmentShadows(actor);
        var renderers=actors.SelectMany(a=>a.Root.GetComponentsInChildren<Renderer>(true)).ToArray();
        Mesh MeshOf(Renderer r)=>r is SkinnedMeshRenderer skin?skin.sharedMesh:r.GetComponent<MeshFilter>()?.sharedMesh;
        var baseline=renderers.Select(r=>(Renderer:r,Enabled:r.enabled,Active:r.gameObject.activeInHierarchy,Receive:r.receiveShadows,Shadow:r.shadowCastingMode,Mesh:MeshOf(r))).ToArray();
        int enabled=renderers.Count(r=>r.enabled&&r.gameObject.activeInHierarchy),targets=0;long vertices=renderers.Where(r=>r.enabled&&r.gameObject.activeInHierarchy).Sum(r=>(long)(MeshOf(r)?.vertexCount??0));
        try
        {
            foreach(var actor in actors)
            {
                var ownedStates=baseline.Where(s=>s.Renderer.transform.IsChildOf(actor.Root.transform)).ToArray();
                var reduced=new HashSet<Renderer>();
                foreach(var prop in actor.NpcProps)
                {
                    if(garmentVisuals.TryGetValue(prop.Root,out var garment)&&garment.Skin!=null&&TightGarmentShadow(prop.Item.Kind))reduced.Add(garment.Skin);
                    if(carryVisuals.TryGetValue(prop.Root,out var carry)&&carry.Skin!=null)reduced.Add(carry.Skin);
                }
                targets+=reduced.Count;
                foreach(float distance in new[]{2f,32f,2f})
                {
                    view.transform.position=actor.Root.transform.position+Vector3.up*distance;UpdateNpcGarmentShadows(actor);
                    var expected=distance>FittedShadowDistance?UnityEngine.Rendering.ShadowCastingMode.Off:UnityEngine.Rendering.ShadowCastingMode.On;
                    if(reduced.Any(r=>r.shadowCastingMode!=expected))throw new InvalidOperationException("Actual fitted garment/strap failed near/far shadow policy: "+actor.ResidentId);
                    var body=GarmentBody(actor.Root.transform);
                    if(body==null||body.shadowCastingMode!=UnityEngine.Rendering.ShadowCastingMode.On)throw new InvalidOperationException("The actual complete native body stopped casting: "+actor.ResidentId);
                    foreach(var state in ownedStates)
                    {
                        if(state.Renderer.enabled!=state.Enabled||state.Renderer.gameObject.activeInHierarchy!=state.Active||state.Renderer.receiveShadows!=state.Receive||MeshOf(state.Renderer)!=state.Mesh)throw new InvalidOperationException("Garment shadow LOD changed forward geometry, visibility or reception");
                        if(!reduced.Contains(state.Renderer)&&state.Renderer.shadowCastingMode!=state.Shadow)throw new InvalidOperationException("Garment shadow LOD changed a body, cloak, coat, hood or rigid silhouette caster");
                    }
                }
            }
            if(targets==0)throw new InvalidOperationException("The actual resident fixture has no fitted garment/strap casters to verify");
        }
        finally{view.transform.position=camera;foreach(var actor in actors)UpdateNpcGarmentShadows(actor);}
        if(baseline.Any(s=>s.Renderer.shadowCastingMode!=s.Shadow))throw new InvalidOperationException("Garment caster states did not restore at the requested camera distance");
        if(enabled!=renderers.Count(r=>r.enabled&&r.gameObject.activeInHierarchy)||vertices!=renderers.Where(r=>r.enabled&&r.gameObject.activeInHierarchy).Sum(r=>(long)(MeshOf(r)?.vertexCount??0)))throw new InvalidOperationException("Garment shadow LOD changed the actual enabled mesh/vertex counts");
        return "PASS "+actors.Length+" actual residents; "+targets+" tight garment/strap casters switch at 24 m and restore; complete body and outer/bag silhouettes retained; unchanged enabled renderers="+enabled+", vertices="+vertices+", meshes and shadow reception; camera restored.";
    }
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
        public void Surface(int rows,int columns,Func<int,float,Vector3> point,int[] region,Color color,Func<Vector3,Vector3> weightPoint=null,float surface=-1,Func<int,float,BoneWeight?> skin=null,Func<Vector3,Vector2> texture=null)
        {
            int[] previous=null;Vector3[] previousPoints=null;var lengths=new float[columns+1];float tag=surface<0?SurfaceTag:surface;
            bool textile=tag>=11&&tag<=16;
            for(int row=0;row<rows;row++)
            {
                var ring=new int[columns+1];var points=new Vector3[columns+1];float across=0;
                for(int i=0;i<=columns;i++)
                {
                    float u=i/(float)columns;var p=points[i]=point(row,u);
                    if(i>0)across+=Vector3.Distance(points[i-1],p);if(previousPoints!=null)lengths[i]+=Vector3.Distance(previousPoints[i],p);
                    // One physical texture density across collars, panels,
                    // sleeves and trousers; close rows do not magnify the weave.
                    var tex=texture!=null?texture(p):textile?new Vector2(across*4,lengths[i]*4):new Vector2(u,row/(float)(rows-1));
                    ring[i]=Add(p,tex,region,color,surface,weightPoint==null?(Vector3?)null:weightPoint(p));
                    var fitted=skin?.Invoke(row,u);if(fitted.HasValue)weights[ring[i]]=fitted.Value;
                }
                if(previous!=null)Join(previous,ring);previous=ring;previousPoints=points;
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
        public BoneWeight Joint(string name)=>new BoneWeight{boneIndex0=bones[name],weight0=1};
        public BoneWeight Joints(string a,string b,float blend)=>new BoneWeight{boneIndex0=bones[a],boneIndex1=bones[b],weight0=1-blend,weight1=blend};
        public Vector3[][] CrossSections(int[] region,float[] levels,float margin,int sides=32)
        {
            var rings=new Vector3[levels.Length][];
            for(int row=0;row<levels.Length;row++)
            {
                float y=levels[row],band=Mathf.Max(Mathf.Abs(y-levels[Mathf.Max(0,row-1)]),Mathf.Abs(y-levels[Mathf.Min(levels.Length-1,row+1)]))*1.1f;
                var slice=region.Where(i=>Mathf.Abs(Body[i].y-y)<=band).ToArray();
                if(slice.Length==0){float closest=region.OrderBy(i=>Mathf.Abs(Body[i].y-y)).Select(i=>Body[i].y).First();slice=region.Where(i=>Mathf.Abs(Body[i].y-closest)<=band).ToArray();}
                var support=new float[sides];
                for(int edge=0;edge<sides;edge++)
                {float a=edge*Mathf.PI*2/sides,nx=Mathf.Cos(a),nz=Mathf.Sin(a),value=float.NegativeInfinity;foreach(int i in slice)value=Mathf.Max(value,Body[i].x*nx+Body[i].z*nz);support[edge]=value+margin;}
                rings[row]=new Vector3[sides];
                for(int edge=0;edge<sides;edge++)
                {
                    int next=(edge+1)%sides;float a=edge*Mathf.PI*2/sides,b=next*Mathf.PI*2/sides,nx=Mathf.Cos(a),nz=Mathf.Sin(a),mx=Mathf.Cos(b),mz=Mathf.Sin(b),det=nx*mz-nz*mx;
                    rings[row][edge]=new Vector3((support[edge]*mz-nz*support[next])/det,y,(nx*support[next]-support[edge]*mx)/det);
                }
            }
            return rings;
        }
        public Func<float,float,float> UpperSurface(Mesh garment)=>ProjectedSurface(garment,1,true);
        public Func<float,float,float> DepthSurface(Mesh garment,bool front)=>ProjectedSurface(garment,2,front);
        Func<float,float,float> ProjectedSurface(Mesh garment,int axis,bool maximum)
        {
            var layer=garment.vertices.Select(ToPattern).ToArray();var faces=garment.triangles;int second=axis==1?2:1;
            return (x,z)=>
            {
                float value=maximum?float.NegativeInfinity:float.PositiveInfinity;
                for(int i=0;i<faces.Length;i+=3)
                {
                    var a=layer[faces[i]];var b=layer[faces[i+1]];var c=layer[faces[i+2]];float det=(b[second]-c[second])*(a.x-c.x)+(c.x-b.x)*(a[second]-c[second]);if(Mathf.Abs(det)<1e-10f)continue;
                    float u=((b[second]-c[second])*(x-c.x)+(c.x-b.x)*(z-c[second]))/det,v=((c[second]-a[second])*(x-c.x)+(a.x-c.x)*(z-c[second]))/det,w=1-u-v;
                    if(u>=-.00001f&&v>=-.00001f&&w>=-.00001f){float at=a[axis]*u+b[axis]*v+c[axis]*w;value=maximum?Mathf.Max(value,at):Mathf.Min(value,at);}
                }
                return value;
            };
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
            // A rear mantle stays behind the shoulders and leaves the entire
            // tunic chest and moving sleeves clear. Free side/back folds carry
            // its silhouette; there is no projected front yoke to intersect.
            var shoulder=p.Bone("upperarm_l");var hip=p.Section(pelvis.y,torso,.04f);var chest=p.Section(neck.y-h*.08f,torso,.04f);
            float hem=p.Floor+h*.25f,back=Mathf.Max(chest.z,hip.z)+h*.01f,shoulderWidth=Mathf.Abs(shoulder.x)+h*.015f;
            var ys=new[]{neck.y+h*.015f,neck.y-h*.04f,neck.y-h*.12f,pelvis.y+h*.04f,Mathf.Lerp(pelvis.y,hem,.55f),hem+h*.016f,hem,hem+h*.004f};
            var widths=new[]{h*.07f,shoulderWidth,Mathf.Max(shoulderWidth,chest.x+h*.04f),hip.x+h*.08f,hip.x+h*.115f,hip.x+h*.12f,hip.x+h*.12f,hip.x+h*.117f};
            var rear=new[]{Mathf.Max(h*.035f,h*.055f-neck.z),back,back+h*.004f,back,back+h*.008f,back+h*.01f,back+h*.01f,back+h*.01f};
            var depths=new[]{h*.012f,h*.01f,h*.015f,h*.02f,h*.035f,h*.045f,h*.045f,h*.043f};
            var weights=new[]{p.Joints("spine_02","neck_01",.2f),p.Joint("spine_02"),p.Joint("spine_02"),p.Joint("spine_01"),p.Joints("spine_01","pelvis",.7f),p.Joint("pelvis"),p.Joint("pelvis"),p.Joint("pelvis")};
            p.Surface(ys.Length,40,(row,u)=>
            {
                float a=Mathf.Lerp(-Mathf.PI*.5f,Mathf.PI*.5f,u),fold=row<2?0:h*.004f*Mathf.Sin(a*7)*(row<4?.35f:1);
                return new Vector3(Mathf.Sin(a)*widths[row],ys[row],-rear[row]-Mathf.Cos(a)*(depths[row]+fold));
            },torso,new Color(.42f,.39f,.33f,0),skin:(row,u)=>weights[row]);
        }
        else if(kind==PossessionKind.HideTunic||kind==PossessionKind.HideWrap||kind==PossessionKind.FurCoat)
            SewSleevedGarment(p,garmentKind,cloth,kind==PossessionKind.HideWrap);
        else if(kind==PossessionKind.HideLeggings)
        {
            var hip=p.Section(pelvis.y,torso,.045f);float waist=pelvis.y+h*.065f,crotch=pelvis.y-h*.065f;
            foreach(string side in new[]{"l","r"})
            {
                float sign=Mathf.Sign(p.Bone("thigh_"+side).x);var leg=p.Region(n=>n=="pelvis"||n=="thigh_"+side||n=="calf_"+side).Where(i=>p.Body[i].x*sign>0).ToArray();
                float ankle=p.Bone("foot_"+side).y+h*.025f,knee=p.Bone("calf_"+side).y;
                var levels=Enumerable.Range(0,33).Select(i=>Mathf.Lerp(crotch,ankle,i/32f)).Concat(new[]{knee-h*.02f,knee-h*.008f,knee,knee+h*.008f,knee+h*.02f}).Where(y=>y<=crotch&&y>=ankle).Distinct().OrderByDescending(y=>y).ToArray();
                var rings=p.CrossSections(leg,levels,h*.006f);const int sides=32;
                // Trousers overlap the real boot shaft. Add a small cuff
                // allowance only in that overlap, fading above the boot top;
                // the fitted boots remain intact underneath the outer cloth.
                float bootTop=p.Bone("foot_"+side).y+h*.105f;
                for(int row=0;row<rings.Length;row++)
                {
                    float extra=h*.006f*Mathf.SmoothStep(0,1,(bootTop+h*.035f-levels[row])/(h*.035f));if(extra<=0)continue;
                    var center=rings[row].Aggregate(Vector3.zero,(sum,v)=>sum+v)/sides;
                    for(int i=0;i<sides;i++){var direction=rings[row][i]-center;direction.y=0;rings[row][i]+=direction.normalized*extra;}
                }
                p.Surface(levels.Length+1,sides,(row,u)=>
                {
                    float a=u*Mathf.PI*2;
                    if(row==0){float outside=Mathf.Sin(a);return new Vector3(sign*Mathf.Max(0,outside)*(hip.x+ease),outside>=0?waist:waist+(waist-crotch)*outside,Mathf.Cos(a)*(Mathf.Cos(a)>=0?hip.y+ease:hip.z+ease));}
                    int index=((sides/4-(int)sign*Mathf.RoundToInt(u*sides))%sides+sides)%sides;return rings[row-1][index];
                },leg,leather,skin:(row,u)=>row==0?(BoneWeight?)p.Joint("pelvis"):null);
            }
        }
        else if(kind==PossessionKind.HideHood)
        {
            var head=p.Bone("head");var region=p.Region(n=>n=="head"||n.StartsWith("neck")||GarmentPattern.Torso(n)||n.StartsWith("upperarm")||n.StartsWith("lowerarm"));var skull=p.Region(n=>n=="head");
            float top=skull.Max(i=>p.Body[i].y)+h*.012f,bottom=head.y-h*.03f;var section=p.Section(head.y+h*.04f,skull,.045f);
            float rx=section.x+h*.019f,rz=(section.y+section.z)*.5f+h*.016f,centerZ=(section.y-section.z)*.5f,neckX=h*.068f,neckZ=h*.06f;
            // Fit the shoulder drape over the same canonical sewn coat volume.
            // This is a cloth pattern, not a broad horizontal collar plate.
            var layerTop=p.UpperSurface(GarmentMesh(source,PossessionKind.FurCoat,body));
            Vector3 NeckSeam(float a)
            {float x=Mathf.Sin(a)*neckX,z=centerZ+Mathf.Cos(a)*neckZ;return new Vector3(x,Mathf.Max(neck.y+h*.008f,layerTop(x,z)+h*.012f),z);}
            var chest=p.Section(neck.y-h*.12f,torso,.04f);float shoulderX=Mathf.Min(Mathf.Abs(p.Bone("upperarm_l").x),Mathf.Abs(p.Bone("upperarm_r").x)),outerX=Mathf.Clamp(shoulderX-h*.045f,h*.075f,h*.11f);
            var neckWeight=p.Joints("spine_02","neck_01",.45f);
            p.Surface(9,36,(row,u)=>
            {
                float t=row/8f,a=Mathf.Lerp(.12f,Mathf.PI*2-.12f,u);if(row==8)return NeckSeam(a);
                float x=Mathf.Sin(a)*Mathf.Lerp(outerX,neckX,t),z=centerZ+Mathf.Cos(a)*Mathf.Lerp((Mathf.Cos(a)>0?chest.y:chest.z)+h*.008f,neckZ,t);
                float y=Mathf.Lerp(neck.y-h*.11f,NeckSeam(a).y,t);y=Mathf.Max(y,layerTop(x,z)+h*.012f);
                return new Vector3(x,y,z);
            },region,leather,skin:(row,u)=>p.Joints("spine_02","neck_01",.45f*row/8f));
            var ys=new[]{0f,bottom,head.y+h*.025f,top-h*.055f,top-h*.022f,top};var openings=new[]{.12f,.95f,1.02f,.86f,.48f,0f};
            p.Surface(ys.Length,36,(row,u)=>
            {
                float a=Mathf.Lerp(openings[row],Mathf.PI*2-openings[row],u);if(row==0)return NeckSeam(a);
                float x=rx,z=rz;if(row==4){x*=.78f;z*=.82f;}if(row==5){x=0;z=0;}
                return new Vector3(Mathf.Sin(a)*x,ys[row],centerZ+Mathf.Cos(a)*z-h*.008f);
            },region,leather,skin:(row,u)=>row==0?(BoneWeight?)neckWeight:null);
            foreach(bool left in new[]{false,true})p.Surface(5,1,(row,u)=>
            {
                float a=left?openings[row]:Mathf.PI*2-openings[row];if(row==0){var seam=NeckSeam(a);return seam-Vector3.forward*h*.003f*u;}
                float scale=row==4?.8f:1;return new Vector3(Mathf.Sin(a)*(rx*scale-h*.003f*u),ys[row],centerZ+Mathf.Cos(a)*(rz*scale-h*.003f*u)-h*.008f);
            },region,leather,skin:(row,u)=>row==0?(BoneWeight?)neckWeight:null);
        }
        else if(kind==PossessionKind.HideFootwear)
        {
            foreach(string side in new[]{"l","r"})
            {
                var region=p.Region(n=>(n.StartsWith("foot")||n.StartsWith("ball")||n.StartsWith("toe")||n.StartsWith("calf"))&&n.EndsWith("_"+side));var ankle=p.Bone("foot_"+side);
                float margin=h*.0025f,sole=region.Min(i=>p.Body[i].y)-margin,top=ankle.y+h*.105f;const int levels=32,sides=32;
                var rings=p.CrossSections(region,Enumerable.Range(0,levels+1).Select(row=>Mathf.Lerp(sole,top,row/(float)levels)).ToArray(),margin,sides);
                var bottom=rings[0].Aggregate(Vector3.zero,(sum,v)=>sum+v)/sides;
                p.Surface(levels+3,sides,(row,u)=>
                {
                    if(row==0)return bottom;var point=rings[Mathf.Min(levels,row-1)][Mathf.RoundToInt(u*sides)%sides];
                    if(row==levels+2){point=Vector3.Lerp(point,new Vector3(ankle.x,point.y,ankle.z),.035f);point.y-=margin;}
                    return point;
                },region,leather);
            }
        }
        else throw new InvalidOperationException("No fitted garment pattern for "+kind);
        var mesh=p.Finish(garmentKind);garmentMeshes.Add(key,mesh);return mesh;
    }
    static void SewSleevedGarment(GarmentPattern p,PossessionKind kind,Color color,bool sleeveless)
    {
        float h=p.Height,ease=h*(kind==PossessionKind.FurCoat?.018f:.012f);var pelvis=p.Bone("pelvis");var neck=p.Bone("neck_01");
        var region=p.Region(n=>GarmentPattern.Torso(n)||n.StartsWith("upperarm")||n.StartsWith("lowerarm")||n.StartsWith("thigh"));var body=p.Region(GarmentPattern.Torso);
        var left=p.Bone("upperarm_l");var right=p.Bone("upperarm_r");float rootX=Mathf.Max(Mathf.Abs(left.x),Mathf.Abs(right.x)),rootY=(left.y+right.y)*.5f,rootZ=(left.z+right.z)*.5f,upperRadius=h*.035f;
        foreach(string side in new[]{"l","r"})
        {
            var start=p.Bone("upperarm_"+side);var elbow=p.Bone("lowerarm_"+side);var axis=(elbow-start).normalized;float length=(elbow-start).magnitude;
            foreach(int i in p.Region(n=>n=="upperarm_"+side))
            {float t=Vector3.Dot(p.Body[i]-start,axis);if(t>length*.12f&&t<length*.6f)upperRadius=Mathf.Max(upperRadius,(p.Body[i]-start-axis*t).magnitude);}
        }
        upperRadius=Mathf.Clamp(upperRadius,h*.035f,h*.065f)+ease*.65f;
        var shoulderPoints=region.Where(i=>Mathf.Abs(Mathf.Abs(p.Body[i].x)-rootX)<h*.025f&&Mathf.Abs(p.Body[i].y-rootY)<h*.11f).ToArray();
        float bottom=shoulderPoints.Min(i=>p.Body[i].y),top=shoulderPoints.Max(i=>p.Body[i].y),margin=h*.003f;
        rootY=(bottom+top)*.5f;float rootRY=(top-bottom)*.5f+margin,rootRZ=shoulderPoints.Max(i=>Mathf.Abs(p.Body[i].z-rootZ))+margin,ellipse=1;
        foreach(int i in shoulderPoints){var v=p.Body[i];ellipse=Mathf.Max(ellipse,Mathf.Sqrt((v.y-rootY)*(v.y-rootY)/(rootRY*rootRY)+(v.z-rootZ)*(v.z-rootZ)/(rootRZ*rootRZ)));}
        rootRY*=ellipse;rootRZ*=ellipse;float underarm=rootY-rootRY,shoulderTop=rootY+rootRY,neckX=h*.065f;
        Vector3 Armhole(float sign,float angle)=>new Vector3(sign*rootX,rootY-rootRY*Mathf.Cos(angle),rootZ+rootRZ*Mathf.Sin(angle));
        var hip=p.Section(pelvis.y,body,.045f);var waist=p.Section(pelvis.y+h*.055f,body);var chest=p.Section(underarm,body,.04f);
        float hem=pelvis.y-h*(kind==PossessionKind.FurCoat?.16f:sleeveless?.075f:.11f);var ys=new[]{hem+h*.004f,hem,hem+h*.014f,pelvis.y,pelvis.y+h*.055f,underarm};
        Vector2 TorsoUv(Vector3 v){float depth=Mathf.Max(h*.04f,(chest.y+chest.z)*.5f+ease),arc=Mathf.Atan2(v.x/rootX,(v.z-rootZ)/depth)*Mathf.Sqrt((rootX*rootX+depth*depth)*.5f);return new Vector2(arc*4,(v.y-hem)*4);}
        // The lower body seam is one ring. Upper front/back panels continue
        // it and terminate in matching full armhole loops, never open caps.
        p.Surface(ys.Length,32,(row,u)=>
        {
            float a=u*Mathf.PI*2,x=Mathf.Sin(a),z=Mathf.Cos(a);var section=row<4?hip:row==4?waist:chest;
            float w=row==5?rootX:section.x+ease,depth=(z>=0?section.y-rootZ:section.z+rootZ)+ease;
            if(row<3){w+=h*.022f;depth+=h*.018f;}if(row==0){w-=h*.003f;depth-=h*.003f;}
            return new Vector3(x*w,ys[row],rootZ+z*depth);
        },region,color,texture:p.SurfaceTag>=11?(Func<Vector3,Vector2>)TorsoUv:null);
        foreach(float front in new[]{1f,-1f})
        {
            p.Surface(11,16,(row,u)=>
            {
                float t=row/10f,a=Mathf.Lerp(-Mathf.PI*.5f,Mathf.PI*.5f,u),x=rootX*Mathf.Sin(a),q=(1-Mathf.Cos(t*Mathf.PI))*.5f;
                if(u==0||u==1)return Armhole(u==0?-1:1,front*t*Mathf.PI);
                float outside=Mathf.Clamp01((Mathf.Abs(x)-neckX)/Mathf.Max(h*.01f,rootX-neckX)),neckCurve=Mathf.Sqrt(Mathf.Max(0,1-x*x/(neckX*neckX)));
                float topY=Mathf.Lerp(neck.y+h*.01f,shoulderTop,outside)-(front>0?h*.026f*neckCurve:0),topZ=rootZ+front*(front>0?h*.052f:h*.047f)*neckCurve;
                if(Mathf.Abs(x)>neckX)foreach(int i in region)if(Mathf.Abs(p.Body[i].x-x)<h*.012f&&p.Body[i].y>underarm&&p.Body[i].y<neck.y+h*.04f)topY=Mathf.Max(topY,p.Body[i].y+margin);
                float depth=(front>0?chest.y-rootZ:chest.z+rootZ)+ease,baseZ=rootZ+front*depth*Mathf.Cos(a),bulge=front*rootRZ*Mathf.Sin(t*Mathf.PI)*Mathf.SmoothStep(0,1,Mathf.Abs(x)/neckX);
                var point=new Vector3(x,Mathf.Lerp(underarm,topY,q),Mathf.Lerp(baseZ,topZ,q)+bulge);
                // Fit the independent panel grid over the native clavicle and
                // shoulder cross-section; its sewn rim remains exactly shared.
                if(row>0&&row<10)foreach(int i in region)
                    if(Mathf.Abs(p.Body[i].x-x)<h*.012f&&Mathf.Abs(p.Body[i].y-point.y)<h*.012f)
                        point.z=front>0?Mathf.Max(point.z,p.Body[i].z+margin):Mathf.Min(point.z,p.Body[i].z-margin);
                return point;
            },region,color,texture:p.SurfaceTag>=11?(Func<Vector3,Vector2>)TorsoUv:null);
        }
        if(sleeveless)return;
        foreach(string side in new[]{"l","r"})
        {
            var start=p.Bone("upperarm_"+side);var elbow=p.Bone("lowerarm_"+side);var wrist=p.Bone("hand_"+side);float sign=Mathf.Sign(start.x),lowerRadius=h*.026f;
            var forearm=(wrist-elbow).normalized;float length=(wrist-elbow).magnitude;
            foreach(int i in p.Region(n=>n=="lowerarm_"+side))
            {float t=Vector3.Dot(p.Body[i]-elbow,forearm);if(t>length*.35f&&t<length*.85f)lowerRadius=Mathf.Max(lowerRadius,(p.Body[i]-elbow-forearm*t).magnitude);}
            lowerRadius=Mathf.Clamp(lowerRadius,h*.026f,h*.045f)+ease*.55f;
            var end=Vector3.Lerp(elbow,wrist,kind==PossessionKind.FurCoat?.94f:kind==PossessionKind.WovenTunic?.85f:kind==PossessionKind.MailShirt?.08f:.4f);
            var centers=new[]{new Vector3(sign*rootX,rootY,rootZ),start+(elbow-start).normalized*h*.018f,Vector3.Lerp(start,elbow,.45f),elbow,Vector3.Lerp(elbow,end,.7f),end,end-(end-elbow).normalized*h*.004f};
            var radii=new[]{upperRadius,Mathf.Max(upperRadius,Mathf.Min(rootRY,rootRZ)*.9f),upperRadius*.96f,Mathf.Lerp(upperRadius,lowerRadius,.7f),lowerRadius,lowerRadius,lowerRadius-h*.002f};
            p.Surface(centers.Length,20,(row,u)=>
            {
                if(row==0)return Armhole(sign,u*Mathf.PI*2);
                var axis=(centers[Mathf.Min(row+1,centers.Length-1)]-centers[row-1]).normalized;var across=(Vector3.forward-axis*Vector3.Dot(axis,Vector3.forward)).normalized;var vertical=Vector3.Cross(across,axis).normalized;float a=u*Mathf.PI*2;
                // Keep the ring's winding around both native left/right arms.
                return centers[row]+across*(Mathf.Sin(a)*radii[row])-vertical*(Mathf.Cos(a)*radii[row]*sign);
            },region,color);
        }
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
            if(item.Kind==PossessionKind.HideHood){visual.HoodHair=body.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r=>GarmentHair(r.name)&&!GarmentBeard(r.name)).ToArray();visual.HairEnabled=visual.HoodHair.Select(r=>r.enabled).ToArray();}
        }
        foreach(var folded in visual.Folded)folded.enabled=false;foreach(var hair in visual.HoodHair)if(hair!=null)hair.enabled=false;
        visual.Skin.enabled=true;visual.Skin.shadowCastingMode=TightGarmentShadow(item.Kind)?FittedShadowMode(body,root.layer):UnityEngine.Rendering.ShadowCastingMode.On;root.transform.SetPositionAndRotation(visual.Source.transform.position,visual.Source.transform.rotation);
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
    static bool GarmentHair(string name){name=name.ToLowerInvariant();if(name.Contains("eyebrow")||name.Contains("eyelash"))return false;return name.Contains("hair")||name.Contains("ponytail")||name.Contains("short0")||name.Contains("braid")||name.Contains("long01")||name.Contains("afro");}
    void DisposeGarments(){foreach(var carry in carryVisuals.Values)if(carry.Skin!=null)Destroy(carry.Skin.gameObject);carryVisuals.Clear();carryProfiles.Clear();carryBodies.Clear();garmentVisuals.Clear();foreach(var mesh in garmentMeshes.Values)if(mesh!=null)Destroy(mesh);garmentMeshes.Clear();}
}
