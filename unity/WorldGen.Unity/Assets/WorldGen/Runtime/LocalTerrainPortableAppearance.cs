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
        portableItemMaterial=new Material(Resources.Load<Shader>("WorldGenPortableItem")){name="Portable craft materials",enableInstancing=true};portableItemMaterial.SetTexture("_ItemSurfaces",Resources.Load<Texture2D>("PortableMaterialAtlasV1"));portableItemMaterial.SetTexture("_CampThatch",Resources.Load<Texture2D>("CampThatchV1"));RegisterScatterMaterial(portableItemMaterial);return portableItemMaterial;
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
    }
    void UpdatePortableAppearances()
    {
        if(Time.unscaledTimeAsDouble<portableAppearanceAt)return;portableAppearanceAt=Time.unscaledTimeAsDouble+.5;
        foreach(var dead in portableRoots.Keys.Where(k=>k==null).ToArray()){portableRoots.Remove(dead);portableAppearanceStamps.Remove(dead);}
        int pins=portableCoatPins.Count;foreach(var pair in portableRoots)if(pair.Key!=null)RefreshPortableRoot(pair.Key,pair.Value);
        if(pins!=portableCoatPins.Count&&inventoryOpen)RenderInventoryPreview();
    }
    void DisposePortableAppearance()
    {
        DisposeGarments();
        foreach(var slug in portableCoatPins)if(animalModels.TryGetValue(slug,out var model))model.Users=Math.Max(0,model.Users-1);
        portableCoatPins.Clear();portableCoatWanted.Clear();portableRoots.Clear();portableAppearanceStamps.Clear();DisposePortableIcons();portableItemMaterial=null;
    }
    void PosePortableWear(GameObject root,Possession p,Transform body,Dictionary<string,Transform> bones)
    {
        if(PaleolithicClothing.Garment(p)){PoseGarment(root,p,body);return;}
        root.transform.rotation=body.rotation;
        if(p.Place==PossessionPlace.Neck)
        {
            var neck=bones.TryGetValue("neck_01",out var anchor)?anchor.position:bones["spine_02"].position+Vector3.up*.18f;
            root.transform.position=neck-Vector3.up*.27f+body.forward*.03f;
        }
        else if(p.Place==PossessionPlace.SlungBack)
        {root.transform.position=bones["spine_02"].position-body.forward*.23f-Vector3.up*(float)p.HeightM*.48f;root.transform.rotation=body.rotation*Quaternion.Euler(0,0,28);}
        else if(p.Place==PossessionPlace.Back)
            root.transform.position=bones["spine_02"].position-body.forward*(.15f+(float)p.DepthM*.5f)-Vector3.up*((float)p.HeightM*.5f+.08f);
        else if(p.Place==PossessionPlace.Shoulder)
            root.transform.position=bones["spine_02"].position+body.right*.24f+body.forward*.04f-Vector3.up*.46f;
        else if(p.Place==PossessionPlace.Waist)
        {
            bool belt=PortableTechnology.Belt(p);root.transform.position=bones["spine_02"].position-Vector3.up*.3f+(belt?Vector3.zero:body.right*.21f+body.forward*.09f);
            if(belt)root.transform.localScale=new Vector3(.43f,.05f,.28f);
        }
        else
        {
            root.transform.position=bones["spine_02"].position-Vector3.up*.34f+body.forward*.13f+body.right*((p.X-1.5f)*.065f);
            root.transform.position-=Vector3.up*(float)p.HeightM*.65f;
        }
        RefreshPortableRoot(root,p);
    }
}
