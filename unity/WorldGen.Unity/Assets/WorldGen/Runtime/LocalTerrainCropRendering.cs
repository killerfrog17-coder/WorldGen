using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using WorldGen.Core;
using WorldGen.Presentation;

// One component per field. Adjacent area patches keep stalk dimensions in
// metres; the shared instance budget never stretches individual crop plants.
public sealed class LocalTerrainCropRendering : MonoBehaviour
{
    static readonly Dictionary<(int,int,int,int,int),Mesh> models=new Dictionary<(int,int,int,int,int),Mesh>();static int users;
    LocalTerrainExplorer owner;Camera camera;Material material;BuildingFootprint outline;
    int seed,family,stage,stemSide;float remaining,patchSide;string fieldId;
    double[] support;int nx,nz;double minX,minZ,stepX,stepZ;
    Matrix4x4[] local=Array.Empty<Matrix4x4>(),world=Array.Empty<Matrix4x4>();bool[] standing=Array.Empty<bool>();
    Matrix4x4[] near=Array.Empty<Matrix4x4>(),far=Array.Empty<Matrix4x4>(),cut=Array.Empty<Matrix4x4>();readonly Matrix4x4[] one=new Matrix4x4[1];
    Matrix4x4 lastTransform;bool matrixSet,prepared;Mesh boundaryStanding,boundaryCut;
    public string FieldId=>fieldId;
    public void Prepare(LocalTerrainExplorer explorer,Camera view,Material shared,CampObject crop,int siteSeed,Func<double,double,double> ground)
    {
        owner=explorer;camera=view;material=shared;fieldId=crop.Id;outline=crop.Crops.Outline.Copy();seed=siteSeed;
        family=Mathf.Clamp(crop.Crops.Founder.CropFamily-1,0,2);float growth=(float)NeolithicAgriculture.Growth(crop);stage=Mathf.Clamp(Mathf.RoundToInt(growth*10),0,10);
        double heads=NeolithicAgriculture.AvailableHeadsKg(crop),harvested=crop.Crops.TotalHarvestedHeadsKg;remaining=growth<1?1:(float)(heads/Math.Max(.0001,heads+harvested));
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
    Mesh Model(int detail)
    {
        var key=(family,detail==2?10:stage,detail,(int)patchSide,stemSide);
        if(!models.TryGetValue(key,out var mesh)){mesh=LocalScatterMeshes.BuildCropClump(key.Item2*.1f,family+1,detail,patchSide,stemSide);models.Add(key,mesh);}return mesh;
    }
    public static void ResetPreparedModels(){foreach(var mesh in models.Values)if(mesh!=null)Destroy(mesh);models.Clear();}
    Matrix4x4 PatchTransform(double x,double z,int quarter)
    {
        float angle=quarter*Mathf.PI*.5f,cos=Mathf.Cos(angle),sin=Mathf.Sin(angle);
        double gx=(Ground(x+.25,z)-Ground(x-.25,z))/.5,gz=(Ground(x,z+.25)-Ground(x,z-.25))/.5;
        var matrix=Matrix4x4.identity;matrix.SetColumn(0,new Vector4(cos,(float)(gx*cos-gz*sin),-sin,0));matrix.SetColumn(1,new Vector4(0,1,0,0));
        matrix.SetColumn(2,new Vector4(sin,(float)(gx*sin+gz*cos),cos,0));matrix.SetColumn(3,new Vector4((float)x,(float)Ground(x,z),(float)z,1));return matrix;
    }
    public void Allocate(float side,int countSide)
    {
        if(side==patchSide&&countSide==stemSide){if(countSide>0){Model(0);Model(1);Model(2);}return;}patchSide=side;stemSide=countSide;matrixSet=false;
        ReleaseBoundary();var poses=new List<Matrix4x4>();var alive=new List<bool>();var edgeStanding=new List<CombineInstance>();var edgeCut=new List<CombineInstance>();
        var bounds=outline.Bounds;int columns=(int)Math.Ceiling((bounds.maxX-minX)/side),rows=(int)Math.Ceiling((bounds.maxZ-minZ)/side);
        for(int z=0;z<rows;z++)for(int x=0;x<columns;x++)
        {
            double cx=minX+(x+.5)*side,cz=minZ+(z+.5)*side;int index=z*columns+x,quarter=(int)(Rng.Value(seed,"field-patch-quarter",index)*4);
            var pose=PatchTransform(cx,cz,quarter);bool kept=Rng.Value(seed,"field-clump-harvest",index)<remaining;
            // A complete square inside the polygon needs no unique geometry.
            // The inscribed-disc test is conservative even for concave notches.
            var centre=new V(cx,0,cz);double edge=(outline.ClosestBoundaryPoint(centre)-centre).Length;
            if(outline.Contains(cx,cz)&&edge>side*Math.Sqrt(.5)+.001){poses.Add(pose);alive.Add(kept);continue;}
            if(countSide==0)continue;
            float cosine=Mathf.Cos(quarter*Mathf.PI*.5f),sine=Mathf.Sin(quarter*Mathf.PI*.5f);
            bool Inside(float px,float pz)=>outline.Contains(cx+cosine*px+sine*pz,cz-sine*px+cosine*pz);
            // Boundary roots are clipped once; no per-stalk ground probes. The
            // same prepared support-plane shear is baked into this edge mesh.
            var mesh=LocalScatterMeshes.BuildCropClump((kept?stage:10)*.1f,family+1,kept?1:2,side,countSide,Inside);
            if(mesh.vertexCount==0){Destroy(mesh);continue;}
            (kept?edgeStanding:edgeCut).Add(new CombineInstance{mesh=mesh,transform=pose});
        }
        Mesh Combine(List<CombineInstance> pieces)
        {
            if(pieces.Count==0)return null;var mesh=new Mesh{name="Camp clipped cereal boundary",indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(pieces.ToArray(),true,true);
            foreach(var part in pieces)Destroy(part.mesh);return mesh;
        }
        boundaryStanding=Combine(edgeStanding);boundaryCut=Combine(edgeCut);local=poses.ToArray();standing=alive.ToArray();world=new Matrix4x4[local.Length];
        int batch=Math.Min(1023,local.Length);near=new Matrix4x4[batch];far=new Matrix4x4[batch];cut=new Matrix4x4[batch];
        if(countSide>0){Model(0);Model(1);Model(2);}
    }
    public void Draw(ref int nearBudget)
    {
        if(stemSide==0||camera==null||material==null||!isActiveAndEnabled)return;var transformMatrix=transform.localToWorldMatrix;
        if(!matrixSet||lastTransform!=transformMatrix){for(int i=0;i<local.Length;i++)world[i]=transformMatrix*local[i];lastTransform=transformMatrix;matrixSet=true;}
        int n=0,f=0,s=0,detailCost=Math.Max(1,(stemSide*stemSide+47)/48);var eye=camera.transform.position;
        for(int i=0;i<local.Length;i++)
        {
            if(!standing[i]){cut[s++]=world[i];if(s==cut.Length){Submit(cut,s,2);s=0;}}
            else if(nearBudget>=detailCost&&((Vector3)world[i].GetColumn(3)-eye).sqrMagnitude<24*24)
            {near[n++]=world[i];nearBudget-=detailCost;if(n==near.Length){Submit(near,n,0);n=0;}}
            else {far[f++]=world[i];if(f==far.Length){Submit(far,f,1);f=0;}}
        }
        if(n>0)Submit(near,n,0);if(f>0)Submit(far,f,1);if(s>0)Submit(cut,s,2);
        one[0]=transformMatrix;if(boundaryStanding!=null)SubmitBoundary(boundaryStanding);if(boundaryCut!=null)SubmitBoundary(boundaryCut);
    }
    void Submit(Matrix4x4[] matrices,int count,int detail)
        =>Graphics.DrawMeshInstanced(Model(detail),0,material,matrices,count,null,detail==0?ShadowCastingMode.On:ShadowCastingMode.Off,true,30,camera,LightProbeUsage.Off);
    void SubmitBoundary(Mesh mesh)=>Graphics.DrawMeshInstanced(mesh,0,material,one,1,null,ShadowCastingMode.Off,true,30,camera,LightProbeUsage.Off);
    void ReleaseBoundary(){if(boundaryStanding!=null)Destroy(boundaryStanding);if(boundaryCut!=null)Destroy(boundaryCut);boundaryStanding=boundaryCut=null;}
    void LateUpdate(){if(owner!=null)owner.DrawCropFields();}
    void OnEnable(){if(prepared&&owner!=null)owner.RegisterCropField(this);}
    void OnDisable(){if(owner!=null)owner.UnregisterCropField(this);}
    void OnDestroy()
    {
        ReleaseBoundary();if(!prepared)return;if(owner!=null)owner.UnregisterCropField(this);owner=null;prepared=false;
        if(--users==0)ResetPreparedModels();
    }
}

public sealed partial class LocalTerrainExplorer
{
    const int CropClumpBudget=2000,CropFarStemBudget=600000;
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
            var known=Camp.Objects.Where(c=>c.Kind==CampKind.CropPatch&&c.Crops!=null&&c.Crops.Outline.Area>32&&(c.Position-Position).Length*frame.RadiusM<250).OrderBy(c=>c.Id,StringComparer.Ordinal).ToArray();
            int Cells(CampObject c,float side){var b=c.Crops.Outline.Bounds;return(int)Math.Ceiling((b.maxX-b.minX)/side)*(int)Math.Ceiling((b.maxZ-b.minZ)/side);}
            float span=1;while(known.Sum(c=>Cells(c,span))>CropClumpBudget)span*=2;
            double area=known.Sum(c=>c.Crops.Outline.Area),through=0;int used=0;var density=new Dictionary<string,int>();
            foreach(var c in known)
            {
                through+=c.Crops.Outline.Area;int next=Math.Min(CropFarStemBudget,(int)Math.Floor(CropFarStemBudget*through/area+1e-8));
                // Exact worst-case candidate count bounds geometry even for a
                // concave/thin polygon. Real clipped roots only reduce it.
                int n=Math.Min(32,Math.Min((int)Math.Floor(span*Math.Sqrt(80)),(int)Math.Floor(Math.Sqrt((next-used)/(double)Math.Max(1,Cells(c,span))))));density[c.Id]=n;used=next;
            }
            // Rebuild only the live prepared bank; travelling through many
            // field sizes/seasons must not retain obsolete model geometry.
            LocalTerrainCropRendering.ResetPreparedModels();
            foreach(var field in cropFields.Values)field.Allocate(span,density.TryGetValue(field.FieldId,out int fieldN)?fieldN:0);
        }
        // Costed in the original48-stem units: <=9,216 detailed stems total.
        int nearBudget=192;foreach(var field in cropFields.Values)field.Draw(ref nearBudget);
    }
}
