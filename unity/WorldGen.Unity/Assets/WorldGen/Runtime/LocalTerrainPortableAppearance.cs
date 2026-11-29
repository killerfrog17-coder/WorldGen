using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WorldGen.Core;

public sealed partial class LocalTerrainExplorer
{
    [Serializable] sealed class PortableCoatRegion {public string slug;public float[] rect;public int coats;}
    [Serializable] sealed class PortableCoatRegionList {public PortableCoatRegion[] regions;}
    readonly Dictionary<GameObject,Possession> portableRoots=new Dictionary<GameObject,Possession>();
    readonly HashSet<string> portableCoatWanted=new HashSet<string>(),portableCoatPins=new HashSet<string>();
    Dictionary<string,PortableCoatRegion> portableCoatRegions;Material portableItemMaterial;double portableAppearanceAt;
    MaterialPropertyBlock portableItemPropsCache;
    // Unity development players enforce the native allocation rule on component
    // constructors. Create the block on first real use, on the main thread.
    MaterialPropertyBlock portableItemProps=>portableItemPropsCache??(portableItemPropsCache=new MaterialPropertyBlock());
    bool PendingPortableCoats=>portableCoatWanted.Any(s=>!animalModels.ContainsKey(s)&&!animalLoadFailures.Contains(s));
    bool PortableFur(Possession p)
    {var form=PortableTechnology.Item(p.Kind)?.Form;return p.Kind!=PossessionKind.Waterskin&&!string.IsNullOrEmpty(p.AppearanceSpecies)&&(form==PortableForm.Hide||form==PortableForm.Pouch||form==PortableForm.Pack||form==PortableForm.Satchel||form==PortableForm.Quiver||form==PortableForm.Garment);}
    Material PortableMaterial()
    {
        if(portableItemMaterial!=null)return portableItemMaterial;
        portableItemMaterial=new Material(Resources.Load<Shader>("WorldGenPortableItem")){name="Portable craft materials",enableInstancing=true};portableItemMaterial.SetTexture("_ItemSurfaces",Resources.Load<Texture2D>("PortableMaterialAtlasV1"));portableItemMaterial.SetTexture("_CampThatch",Resources.Load<Texture2D>("CampThatchV1"));portableItemMaterial.SetTexture("_BuildingAlbedo",Resources.Load<Texture2D>("BuildingAlbedoAtlasV1"));portableItemMaterial.SetTexture("_ClothingAlbedo",Resources.Load<Texture2D>("ClothingAlbedoAtlasV1"));portableItemMaterial.SetTexture("_ClothingNormal",Resources.Load<Texture2D>("ClothingNormalAtlasV1"));
        if(landMaterial!=null)portableItemMaterial.SetTexture("_UrbanSoil",landMaterial.GetTexture("_GroundAlbedo"));
        RegisterScatterMaterial(portableItemMaterial);return portableItemMaterial;
    }
    void CreatePortableParts(GameObject root,Possession p,int layer)
    {
        AddCraftMesh(root,LocalScatterMeshes.BuildPortable(p,false),PortableMaterial(),p,layer);portableRoots[root]=p;
        if(p.Kind==PossessionKind.Bow)CreateBowString(root,layer);
        if(PortableFur(p))portableCoatWanted.Add(p.AppearanceSpecies);RefreshPortableRoot(root,p);
    }
    sealed class PortableAppearanceStamp
    {
        public int Layer,Children,Coat;public PossessionKind Kind;public bool Marked,Wearer;
        public double X,Y,Z;public string Species;public Texture Coats;
    }
    readonly Dictionary<GameObject,PortableAppearanceStamp> portableAppearanceStamps=new Dictionary<GameObject,PortableAppearanceStamp>();
    void RefreshPortableRoot(GameObject root,Possession p)
    {
        if(root==null)return;
        if(portableCoatRegions==null)
        {var text=Resources.Load<TextAsset>("PortableCoatRegions");portableCoatRegions=text==null?new Dictionary<string,PortableCoatRegion>():JsonUtility.FromJson<PortableCoatRegionList>(text.text).regions.ToDictionary(r=>r.slug);}
        bool worn=PortableTechnology.Worn(p.Place)||p.Place==PossessionPlace.Container&&PortableTechnology.Belt(Inventory.Find(p.ContainerId))&&Inventory.Carried(p);
        bool wearer=root.layer!=29&&worn&&Inventory.Items.Contains(p);Texture coats=null;
        if(PortableFur(p)&&animalModels.TryGetValue(p.AppearanceSpecies,out var available))coats=available.Asset.Coats;
        int children=root.transform.childCount;
        if(portableAppearanceStamps.TryGetValue(root,out var stamp)&&stamp.Layer==root.layer&&stamp.Children==children&&stamp.Kind==p.Kind&&stamp.Coat==p.AppearanceCoat&&stamp.Marked==p.PigmentMarked&&stamp.Wearer==wearer&&stamp.X==p.PigmentColour.X&&stamp.Y==p.PigmentColour.Y&&stamp.Z==p.PigmentColour.Z&&stamp.Species==p.AppearanceSpecies&&stamp.Coats==coats)return;
        if(stamp==null)portableAppearanceStamps[root]=stamp=new PortableAppearanceStamp();
        stamp.Layer=root.layer;stamp.Children=children;stamp.Kind=p.Kind;stamp.Coat=p.AppearanceCoat;stamp.Marked=p.PigmentMarked;stamp.Wearer=wearer;stamp.X=p.PigmentColour.X;stamp.Y=p.PigmentColour.Y;stamp.Z=p.PigmentColour.Z;stamp.Species=p.AppearanceSpecies;stamp.Coats=coats;
        portableItemProps.Clear();portableItemProps.SetFloat("_Preview",root.layer==29?1:0);
        portableItemProps.SetColor("_MarkColour",new Color((float)p.PigmentColour.X,(float)p.PigmentColour.Y,(float)p.PigmentColour.Z));portableItemProps.SetFloat("_MarkCoverage",p.PigmentMarked?1:0);
        portableItemProps.SetFloat("_Wearer",wearer?1:0);
        if(PortableFur(p)&&animalModels.TryGetValue(p.AppearanceSpecies,out var model))
        {
            if(portableCoatPins.Add(p.AppearanceSpecies))model.Users++;
            portableItemProps.SetTexture("_SourceCoats",model.Asset.Coats);portableItemProps.SetFloat("_HasFur",1);portableItemProps.SetFloat("_Coat",Mathf.Clamp(p.AppearanceCoat,0,model.Asset.Coats.depth-1));
            var r=portableCoatRegions.TryGetValue(p.AppearanceSpecies,out var region)?region.rect:new[]{.2f,.2f,.4f,.4f};portableItemProps.SetVector("_FurRect",new Vector4(r[0],r[1],r[2],r[3]));
        }
        foreach(var renderer in root.GetComponentsInChildren<Renderer>())renderer.SetPropertyBlock(portableItemProps);
        if(carryVisuals.TryGetValue(root,out var carry)&&carry.Skin!=null)carry.Skin.SetPropertyBlock(portableItemProps);
    }
    void UpdatePortableAppearances()
    {
        if(Time.unscaledTimeAsDouble<portableAppearanceAt)return;portableAppearanceAt=Time.unscaledTimeAsDouble+.5;
        foreach(var dead in portableRoots.Keys.Where(k=>k==null).ToArray()){portableRoots.Remove(dead);portableAppearanceStamps.Remove(dead);if(carryVisuals.TryGetValue(dead,out var carry)&&carry.Skin!=null)Destroy(carry.Skin.gameObject);carryVisuals.Remove(dead);}
        foreach(var dead in carryBodies.Keys.Where(k=>k==null).ToArray())carryBodies.Remove(dead);
        foreach(var dead in carryProfiles.Keys.Where(k=>k==null).ToArray())carryProfiles.Remove(dead);
        foreach(var dead in garmentMeshes.Keys.Where(k=>k.Item1==null).ToArray()){Destroy(garmentMeshes[dead]);garmentMeshes.Remove(dead);}
        int pins=portableCoatPins.Count;foreach(var pair in portableRoots)if(pair.Key!=null)RefreshPortableRoot(pair.Key,pair.Value);
        if(pins!=portableCoatPins.Count&&inventoryOpen)RenderInventoryPreview();
    }
    void DisposePortableAppearance()
    {
        DisposeGarments();
        foreach(var slug in portableCoatPins)if(animalModels.TryGetValue(slug,out var model))model.Users=Math.Max(0,model.Users-1);
        portableCoatPins.Clear();portableCoatWanted.Clear();portableRoots.Clear();portableAppearanceStamps.Clear();DisposePortableIcons();portableItemMaterial=null;
    }
    sealed class PortableBodyFit
    {
        public Vector3 Right,Up,Forward;
        public Quaternion HeadBind,SpineBind;
        public float Height,HalfWidth,Front,Back;
    }
    sealed class CarryVisual
    {
        public SkinnedMeshRenderer Skin,Source;
        public MeshRenderer Bag;
        public MeshRenderer[] Original;
    }
    readonly Dictionary<Transform,SkinnedMeshRenderer> carryBodies=new Dictionary<Transform,SkinnedMeshRenderer>();
    readonly Dictionary<Mesh,PortableBodyFit> carryProfiles=new Dictionary<Mesh,PortableBodyFit>();
    readonly Dictionary<GameObject,CarryVisual> carryVisuals=new Dictionary<GameObject,CarryVisual>();
    PortableBodyFit CarryProfile(SkinnedMeshRenderer source,Transform body)
    {
        var native=HumanNativeMesh(source.sharedMesh);if(carryProfiles.TryGetValue(native,out var fit))return fit;
        var p=new GarmentPattern(native,source,body);var torso=p.Region(GarmentPattern.Torso);var chest=p.Section(p.Bone("spine_02").y,torso,.045f);var hip=p.Section(p.Bone("pelvis").y,torso,.045f);
        int head=Array.FindIndex(source.bones,b=>b!=null&&b.name=="head"),spine=Array.FindIndex(source.bones,b=>b!=null&&b.name=="spine_02");
        fit=new PortableBodyFit{Right=p.Right,Up=p.Up,Forward=p.Forward,HeadBind=native.bindposes[head].inverse.rotation,SpineBind=native.bindposes[spine].inverse.rotation,Height=p.Height,HalfWidth=Mathf.Max(chest.x,hip.x),Front=Mathf.Max(chest.y,hip.y),Back=Mathf.Max(chest.z,hip.z)};carryProfiles.Add(native,fit);return fit;
    }
    void FitCarryStraps(GameObject root,Possession item,Transform body,SkinnedMeshRenderer source)
    {
        var form=PortableTechnology.Item(item.Kind)?.Form;if(form!=PortableForm.Pack&&form!=PortableForm.Satchel)return;
        if(!carryVisuals.TryGetValue(root,out var visual))
        {
            var original=root.GetComponentsInChildren<MeshRenderer>();
            AddCraftMesh(root,LocalScatterMeshes.BuildPortable(item,false,false),PortableMaterial(),item,root.layer);var bag=root.transform.GetChild(root.transform.childCount-1).GetComponent<MeshRenderer>();
            var p=new GarmentPattern(HumanNativeMesh(source.sharedMesh),source,body);float h=p.Height;var region=p.Region(GarmentPattern.Torso);var pelvis=p.Bone("pelvis");var neck=p.Bone("neck_01");var shoulder=p.Bone("upperarm_l");var section=p.Section(neck.y-h*.09f,region,.045f);
            var layer=GarmentMesh(source,PossessionKind.FurCoat,body);var above=p.UpperSurface(layer);var outsideFront=p.DepthSurface(layer,true);var outsideBack=p.DepthSurface(layer,false);
            float sideWidth=p.Section(pelvis.y+h*.1f,region,.04f).x+h*.02f;var spineWeight=p.Joint("spine_02");
            var color=new Color(.52f,.36f,.23f,0);
            // Shoulder loops are fitted in the same bind space as the body and
            // deform with its native torso bones, independently of the rigid bag.
            foreach(float side in form==PortableForm.Pack?new[]{-1f,1f}:new[]{1f})
            {
                float x=side*h*.085f,back=-section.z-h*.024f,front=section.y+h*.024f;
                Vector3[] path=form==PortableForm.Pack?new[]{
                    new Vector3(x,pelvis.y+h*.09f,back),new Vector3(x,neck.y-h*.065f,back),new Vector3(x,shoulder.y+h*.013f,-h*.025f),
                    new Vector3(x,shoulder.y+h*.007f,h*.025f),new Vector3(x,neck.y-h*.07f,front),new Vector3(x,pelvis.y+h*.11f,front*.8f),new Vector3(side*sideWidth,pelvis.y+h*.09f,0),new Vector3(x,pelvis.y+h*.09f,back)
                }:new[]{
                    new Vector3(h*.16f,pelvis.y-h*.02f,front),new Vector3(h*.07f,neck.y-h*.13f,front),new Vector3(-h*.1f,shoulder.y+h*.01f,h*.03f),
                    new Vector3(-h*.1f,shoulder.y+h*.01f,-h*.03f),new Vector3(h*.03f,neck.y-h*.13f,back),new Vector3(h*.16f,pelvis.y-h*.02f,-h*.03f),new Vector3(h*.16f,pelvis.y-h*.02f,front)
                };
                p.Surface((path.Length-1)*4+1,1,(row,u)=>
                {
                    float t=row/4f;int segment=Mathf.Min(path.Length-2,(int)t);t-=segment;
                    var a=path[Mathf.Max(0,segment-1)];var b=path[segment];var c=path[segment+1];var d=path[Mathf.Min(path.Length-1,segment+2)];
                    var center=.5f*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t);
                    var point=center+Vector3.right*((u-.5f)*h*.018f);
                    if(segment>=1&&segment<=3)point.y=Mathf.Max(point.y,above(point.x,point.z)+h*.005f);
                    point.z=point.z>=0?Mathf.Max(point.z,outsideFront(point.x,point.y)+h*.005f):Mathf.Min(point.z,outsideBack(point.x,point.y)-h*.005f);
                    return point;
                },region,color,skin:(row,u)=>spineWeight);
            }
            var mesh=p.Finish(item.Kind);mesh.name="Fitted carrying straps";inventoryCraftMeshes[root].Add(mesh);
            var child=new GameObject("Fitted shoulder straps");child.layer=root.layer;child.transform.SetParent(source.transform.parent,false);var skin=child.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=mesh;skin.bones=source.bones;skin.rootBone=source.rootBone;skin.localBounds=source.localBounds;skin.sharedMaterial=PortableMaterial();skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
            visual=new CarryVisual{Skin=skin,Source=source,Bag=bag,Original=original};carryVisuals.Add(root,visual);
        }
        foreach(var renderer in visual.Original)renderer.enabled=false;visual.Bag.enabled=true;visual.Skin.enabled=root.activeInHierarchy;
        // A sibling of the native skin avoids inheriting the bag's nonuniform
        // dimensions, which would shear straps when the wearer leans or turns.
        var tform=visual.Skin.transform;tform.localPosition=source.transform.localPosition;tform.localRotation=source.transform.localRotation;tform.localScale=source.transform.localScale;
    }
    void RestoreCarryVisual(GameObject root)
    {
        if(!carryVisuals.TryGetValue(root,out var visual))return;
        visual.Skin.enabled=false;visual.Bag.enabled=false;foreach(var renderer in visual.Original)renderer.enabled=true;
    }
    void PosePortableWear(GameObject root,Possession p,Transform body,Dictionary<string,Transform> bones)
    {
        if(PaleolithicClothing.Garment(p)){PoseGarment(root,p,body);return;}
        if(!carryBodies.TryGetValue(body,out var source)||source==null){source=GarmentBody(body);carryBodies[body]=source;}var fit=source==null?null:CarryProfile(source,body);
        var up=(bones["spine_02"].position-bones["pelvis"].position).normalized;var right=Vector3.Cross(up,body.forward).normalized;var forward=Vector3.Cross(right,up).normalized;
        float h=fit==null?1.7f:source.transform.TransformVector(fit.Up*fit.Height).magnitude;
        float width=fit==null?.22f:source.transform.TransformVector(fit.Right*fit.HalfWidth).magnitude;
        float front=fit==null?.12f:source.transform.TransformVector(fit.Forward*fit.Front).magnitude;
        float back=fit==null?.12f:source.transform.TransformVector(fit.Forward*fit.Back).magnitude;
        float height=(float)p.HeightM,depth=(float)p.DepthM;var waist=bones["pelvis"].position+up*h*.045f;
        root.transform.rotation=Quaternion.LookRotation(forward,up);
        if(p.Place==PossessionPlace.Head)
        {
            if(p.Kind==PossessionKind.MetalHelmet)PoseRigidHelmetHair(root,body);
            var turn=source==null?Quaternion.identity:bones["head"].rotation*Quaternion.Inverse(source.transform.rotation*fit.HeadBind);
            root.transform.rotation=turn*Quaternion.LookRotation(body.forward,body.up);root.transform.position=bones["head"].position+turn*body.up*(h*.045f);
        }
        else if(p.Place==PossessionPlace.Neck)
        {var neck=bones.TryGetValue("neck_01",out var anchor)?anchor.position:bones["spine_02"].position+up*h*.1f;root.transform.position=neck-up*h*.16f+forward*(front*.55f);}
        else if(p.Place==PossessionPlace.SlungBack)
        {root.transform.position=bones["spine_02"].position-forward*(back+depth*.45f+h*.012f)-up*height*.48f;root.transform.rotation=Quaternion.LookRotation(-forward,up)*Quaternion.Euler(0,0,28);}
        else if(p.Place==PossessionPlace.Back)
        {
            var turn=source==null?Quaternion.identity:bones["spine_02"].rotation*Quaternion.Inverse(source.transform.rotation*fit.SpineBind);var backForward=turn*body.forward;var backUp=turn*body.up;
            root.transform.position=bones["spine_02"].position-backForward*(back+depth*.44f+h*.012f)-backUp*height*.5f;root.transform.rotation=Quaternion.LookRotation(-backForward,backUp);
        }
        else if(p.Place==PossessionPlace.Shoulder)
        {root.transform.position=waist+right*(width*.88f+depth*.3f)+forward*(front*.3f)-up*height*.65f;root.transform.rotation=Quaternion.LookRotation((forward+right*.65f).normalized,up);}
        else if(p.Place==PossessionPlace.Waist)
        {
            bool belt=PortableTechnology.Belt(p);root.transform.position=belt?waist:waist+right*width*.72f+forward*(front+depth*.4f+h*.008f)-up*height*.85f;
            if(belt)root.transform.localScale=new Vector3((width+h*.012f)*2,h*.025f,(front+back+h*.02f));
            else root.transform.rotation=Quaternion.LookRotation((forward+right*.4f).normalized,up);
        }
        else
        {root.transform.position=waist+forward*(front+depth*.45f+h*.008f)+right*((p.X-1.5f)*h*.045f)-up*height*.85f;}
        if(source!=null&&(p.Place==PossessionPlace.Back||p.Place==PossessionPlace.Shoulder))FitCarryStraps(root,p,body,source);
        RefreshPortableRoot(root,p);
    }
}
