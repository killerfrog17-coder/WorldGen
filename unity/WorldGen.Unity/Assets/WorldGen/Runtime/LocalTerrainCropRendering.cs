using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using WorldGen.Core;
using WorldGen.Presentation;

// One component per field, never per stem. Prepared models are shared, and
// every published field receives its complete, bounded instance set at once.
public sealed class LocalTerrainCropRendering : MonoBehaviour
{
    static readonly Mesh[,,] models=new Mesh[3,11,3];static int users;
    LocalTerrainExplorer owner;Camera camera;Material material;BuildingFootprint outline;
    int seed,family,stage,allocated;float remaining;string fieldId;
    double[] support;int nx,nz;double minX,minZ,stepX,stepZ;
    Matrix4x4[] local=Array.Empty<Matrix4x4>(),world=Array.Empty<Matrix4x4>();bool[] standing=Array.Empty<bool>();
    Matrix4x4[] near=Array.Empty<Matrix4x4>(),far=Array.Empty<Matrix4x4>(),cut=Array.Empty<Matrix4x4>();Matrix4x4 lastTransform;bool matrixSet,prepared;
    public string FieldId=>fieldId;
    public void Prepare(LocalTerrainExplorer explorer,Camera view,Material shared,CampObject crop,int siteSeed,Func<double,double,double> ground)
    {
        owner=explorer;camera=view;material=shared;fieldId=crop.Id;outline=crop.Crops.Outline.Copy();seed=siteSeed;
        family=Mathf.Clamp(crop.Crops.Founder.CropFamily-1,0,2);float growth=(float)NeolithicAgriculture.Growth(crop);stage=Mathf.Clamp(Mathf.RoundToInt(growth*10),0,10);
        double heads=NeolithicAgriculture.AvailableHeadsKg(crop),harvested=crop.Crops.TotalHarvestedHeadsKg;
        remaining=growth<1?1:(float)(heads/Math.Max(.0001,heads+harvested));
        var bounds=outline.Bounds;minX=bounds.minX;minZ=bounds.minZ;
        nx=Mathf.Clamp((int)Math.Ceiling((bounds.maxX-minX)/8)+1,2,17);nz=Mathf.Clamp((int)Math.Ceiling((bounds.maxZ-minZ)/8)+1,2,17);
        stepX=(bounds.maxX-minX)/(nx-1);stepZ=(bounds.maxZ-minZ)/(nz-1);support=new double[nx*nz];
        for(int z=0;z<nz;z++)for(int x=0;x<nx;x++)support[z*nx+x]=ground(minX+x*stepX,minZ+z*stepZ);
        users++;prepared=true;owner.RegisterCropField(this);
    }
    double Ground(double x,double z)
    {
        double u=D.Clamp((x-minX)/stepX,0,nx-1),v=D.Clamp((z-minZ)/stepZ,0,nz-1);int a=Math.Min(nx-2,(int)u),b=Math.Min(nz-2,(int)v);u-=a;v-=b;
        return(support[b*nx+a]*(1-u)+support[b*nx+a+1]*u)*(1-v)+(support[(b+1)*nx+a]*(1-u)+support[(b+1)*nx+a+1]*u)*v;
    }
    static Mesh Model(int family,int stage,int detail)
    {return models[family,stage,detail]??(models[family,stage,detail]=LocalScatterMeshes.BuildCropClump(stage*.1f,family+1,detail));}
    public void Allocate(int count)
    {
        if(count==allocated)return;allocated=count;matrixSet=false;
        local=new Matrix4x4[count];world=new Matrix4x4[count];standing=new bool[count];int batch=Math.Min(1023,count);
        near=new Matrix4x4[batch];far=new Matrix4x4[batch];cut=new Matrix4x4[batch];if(count==0)return;
        // Area-weighted low-discrepancy samples need exactly count candidates,
        // even for long concave outlines; no rejected AABB lattice is scanned.
        var vertices=outline.Vertices;var indices=outline.Triangulate();var cumulative=new double[indices.Length/3];double total=0;
        for(int t=0;t<cumulative.Length;t++){var a=vertices[indices[t*3]];var b=vertices[indices[t*3+1]];var c=vertices[indices[t*3+2]];total+=Math.Abs(V.Cross(b-a,c-a).Y)*.5;cumulative[t]=total;}
        double shift=Rng.Value(seed,"field-clump-phase",0),spacing=Math.Sqrt(outline.Area/count);
        var modelBounds=Model(family,stage,0).bounds;float rx=Mathf.Max(Mathf.Abs(modelBounds.min.x),Mathf.Abs(modelBounds.max.x)),rz=Mathf.Max(Mathf.Abs(modelBounds.min.z),Mathf.Abs(modelBounds.max.z));
        double footprintRadius=Math.Sqrt(rx*rx+rz*rz)+.01;
        double Fract(double x)=>x-Math.Floor(x);
        for(int i=0;i<count;i++)
        {
            double area=Fract((i+.5)*.7548776662466927+shift)*total;int triangle=Array.BinarySearch(cumulative,area);if(triangle<0)triangle=~triangle;triangle=Math.Min(cumulative.Length-1,triangle);
            double u=Math.Sqrt(Fract((i+.5)*.5698402909980532+shift*.71)),v=Fract((i+.5)*.4384471871911697+shift*.37);
            var at=vertices[indices[triangle*3]]*(1-u)+vertices[indices[triangle*3+1]]*(u*(1-v))+vertices[indices[triangle*3+2]]*(u*v);
            double edge=(outline.ClosestBoundaryPoint(at)-at).Length;float scale=(float)Math.Max(.00001,Math.Min(1.25,Math.Min(spacing*.95,edge/footprintRadius)));
            float angle=(float)(Rng.Value(seed,"field-clump-angle",i)*Math.PI*2);float cos=Mathf.Cos(angle)*scale,sin=Mathf.Sin(angle)*scale;
            double gx=(Ground(at.X+.25,at.Z)-Ground(at.X-.25,at.Z))/.5,gz=(Ground(at.X,at.Z+.25)-Ground(at.X,at.Z-.25))/.5;
            // Shear the ground plane while retaining vertical stalks. This
            // fits a clump to the prepared support grid without per-stem probes.
            var matrix=Matrix4x4.identity;
            matrix.SetColumn(0,new Vector4(cos,(float)(gx*cos-gz*sin),-sin,0));matrix.SetColumn(1,new Vector4(0,1,0,0));
            matrix.SetColumn(2,new Vector4(sin,(float)(gx*sin+gz*cos),cos,0));matrix.SetColumn(3,new Vector4((float)at.X,(float)Ground(at.X,at.Z),(float)at.Z,1));
            local[i]=matrix;standing[i]=Rng.Value(seed,"field-clump-harvest",i)<remaining;
        }
        // Both details exist before publication. Distance changes only model
        // complexity, never the roots, stem count or field density.
        Model(family,stage,0);Model(family,stage,1);Model(family,10,2);
    }
    public void Draw(ref int nearBudget)
    {
        if(allocated==0||camera==null||material==null||!isActiveAndEnabled)return;
        var transformMatrix=transform.localToWorldMatrix;
        if(!matrixSet||lastTransform!=transformMatrix){for(int i=0;i<allocated;i++)world[i]=transformMatrix*local[i];lastTransform=transformMatrix;matrixSet=true;}
        int n=0,f=0,s=0;var eye=camera.transform.position;
        for(int i=0;i<allocated;i++)
        {
            if(!standing[i]){cut[s++]=world[i];if(s==cut.Length){Submit(cut,s,2);s=0;}}
            else if(nearBudget>0&&((Vector3)world[i].GetColumn(3)-eye).sqrMagnitude<22*22)
            {near[n++]=world[i];nearBudget--;if(n==near.Length){Submit(near,n,0);n=0;}}
            else {far[f++]=world[i];if(f==far.Length){Submit(far,f,1);f=0;}}
        }
        if(n>0)Submit(near,n,0);if(f>0)Submit(far,f,1);if(s>0)Submit(cut,s,2);
    }
    void Submit(Matrix4x4[] matrices,int count,int detail)
    {Graphics.DrawMeshInstanced(Model(family,detail==2?10:stage,detail),0,material,matrices,count,null,detail==0?ShadowCastingMode.On:ShadowCastingMode.Off,true,30,camera,LightProbeUsage.Off);}
    void LateUpdate(){if(owner!=null)owner.DrawCropFields();}
    void OnEnable(){if(prepared&&owner!=null)owner.RegisterCropField(this);}
    void OnDisable(){if(owner!=null)owner.UnregisterCropField(this);}
    void OnDestroy()
    {
        if(!prepared)return;if(owner!=null)owner.UnregisterCropField(this);owner=null;prepared=false;
        if(--users!=0)return;for(int f=0;f<3;f++)for(int g=0;g<11;g++)for(int d=0;d<3;d++)if(models[f,g,d]!=null){Destroy(models[f,g,d]);models[f,g,d]=null;}
    }
}

public sealed partial class LocalTerrainExplorer
{
    const int CropClumpBudget=2000;
    readonly Dictionary<string,LocalTerrainCropRendering> cropFields=new Dictionary<string,LocalTerrainCropRendering>();
    bool cropFieldBudgetDirty;int cropFieldDrawFrame=-1;
    public void RegisterCropField(LocalTerrainCropRendering field){cropFields[field.FieldId]=field;cropFieldBudgetDirty=true;}
    public void UnregisterCropField(LocalTerrainCropRendering field)
    {if(cropFields.TryGetValue(field.FieldId,out var current)&&current==field){cropFields.Remove(field.FieldId);cropFieldBudgetDirty=true;}}
    void CreateInstancedCropVisual(CampObject crop,GameObject root)
    {
        var template=Resources.Load<Material>("CropFieldMaterial");var material=PortableMaterial();
        if(template==null||!SystemInfo.supportsInstancing||!material.shader.isSupported)throw new InvalidOperationException("The retained instanced cereal material is unavailable.");
        material.enableInstancing=true;TerrainHandoff.Coordinates(frame,crop.Position,out double x,out double z);double floor=CampFloor(x,z);
        int seed=17;foreach(char ch in crop.Id)seed=unchecked(seed*31+ch);
        var child=new GameObject("Cultivated cereal field clumps");child.layer=30;child.transform.SetParent(root.transform,false);
        child.AddComponent<LocalTerrainCropRendering>().Prepare(this,view,material,crop,seed,(px,pz)=>CampFloor(x+px,z+pz)-floor);
    }
    public void DrawCropFields()
    {
        if(cropFieldDrawFrame==Time.frameCount||!Ready||view==null)return;cropFieldDrawFrame=Time.frameCount;
        if(cropFieldBudgetDirty)
        {
            cropFieldBudgetDirty=false;
            // Reserve the final share of every already-known nearby field,
            // including visuals not yet published by the camp upload budget.
            // Existing fields therefore do not fill in as their neighbours load.
            var known=Camp.Objects.Where(c=>c.Kind==CampKind.CropPatch&&c.Crops!=null&&c.Crops.Outline.Area>32&&(c.Position-Position).Length*frame.RadiusM<250).OrderBy(c=>c.Id,StringComparer.Ordinal).ToArray();
            double area=known.Sum(c=>c.Crops.Outline.Area),through=0;int used=0;var quotas=new Dictionary<string,int>();
            foreach(var c in known){through+=c.Crops.Outline.Area;int next=area>0?(int)Math.Floor(CropClumpBudget*through/area+1e-8):0;next=Math.Min(CropClumpBudget,next);quotas[c.Id]=next-used;used=next;}
            foreach(var field in cropFields.Values)field.Allocate(quotas.TryGetValue(field.FieldId,out int count)?count:0);
        }
        int nearBudget=192;foreach(var field in cropFields.Values)field.Draw(ref nearBudget);
    }
}
