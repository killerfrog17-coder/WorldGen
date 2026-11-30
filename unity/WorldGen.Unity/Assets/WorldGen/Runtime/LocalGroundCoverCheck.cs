using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    struct GroundCoverRootProof {public Vector4 Position,Color,Shape,Normal,Grasses,Herbs;}
    public static IEnumerator CheckGroundCover(string output)
    {
        Directory.CreateDirectory(output);
        TerrainVideoOptions.GrassClumps=Array.IndexOf(Environment.GetCommandLineArgs(),"--worldgen-cover-clumps")>=0;
        Application.logMessageReceived+=(message,trace,kind)=>{if(kind==LogType.Error||kind==LogType.Exception){File.WriteAllText(Path.Combine(output,"failure.txt"),message+"\n"+trace);Application.Quit(1);}};
        var host=new GameObject("Ground cover fixture");var e=host.AddComponent<LocalTerrainExplorer>();e.enabled=false;e.closed=true;
        e.InitializeGroundCover();if(e.groundCoverMaterial==null)throw new Exception("Ground cover GPU path unavailable");
        // Exercise the real placement kernel against both immutable diagonals,
        // including the one-corner rim that originally cut teeth in plateaus.
        using(var grid=new GraphicsBuffer(GraphicsBuffer.Target.Structured,64,4))
        using(var diagonals=new GraphicsBuffer(GraphicsBuffer.Target.Structured,1,4))
        using(var roots=new GraphicsBuffer(GraphicsBuffer.Target.Append,64,96))
        using(var count=new GraphicsBuffer(GraphicsBuffer.Target.Raw,1,4))
        {
            var placement=e.groundCoverPlacement;
            for(int corner=0;corner<4;corner++)
            {
                var heights=new double[]{4,4,4,4};heights[corner]=1;
                bool across=TerrainQuads.Choose(heights[0],heights[1],heights[2],heights[3]);
                var data=new float[64];for(int i=0;i<4;i++){int at=i*16;data[at+3]=data[at+4]=.8f;data[at+13]=data[at+14]=1;data[at+15]=(float)heights[i];}
                grid.SetData(data);diagonals.SetData(new[]{across?1:0});roots.SetCounterValue(0);
                placement.SetBuffer(0,"_Grid",grid);placement.SetBuffer(0,"_Diagonals",diagonals);placement.SetInt("_HasDiagonals",1);placement.SetBuffer(0,"_Roots",roots);
                placement.SetInts("_Candidate",0,0,8,8);placement.SetVector("_Tile",new Vector4(0,0,8,1));placement.SetFloat("_Spacing",1);placement.SetInt("_Seed",731);placement.Dispatch(0,1,1,1);
                GraphicsBuffer.CopyCount(roots,count,0);var total=new uint[1];count.GetData(total);if(total[0]!=64)throw new Exception("Adaptive quad grass fixture lost eligible roots");
                var generated=new GroundCoverRootProof[64];roots.GetData(generated);
                foreach(var root in generated)
                {
                    double u=root.Position.x/8,v=root.Position.z/8;
                    double y=TerrainQuads.Height(across,heights[0],heights[1],heights[2],heights[3],u,v)-.016;
                    TerrainQuads.Slopes(across,heights[0],heights[1],heights[2],heights[3],u,v,8,out double sx,out double sz);
                    var normal=new Vector3((float)-sx,1,(float)-sz).normalized;
                    if(Math.Abs(root.Position.y-y)>.00002||Vector3.Distance(normal,new Vector3(root.Normal.x,root.Normal.y,root.Normal.z))>.00002)throw new Exception("GPU grass disagrees with its drawn terrain triangle");
                }
            }
        }
        using var covers=new ResidentCoverBuffers(new float[33*33*16],null,null);
        var tile=new Tile{Segments=32,Cover=covers.Ground};
        for(int z=0;z<33;z++)for(int x=0;x<33;x++)
        {
            int at=(z*33+x)*16;tile.Cover[at]=.31f;tile.Cover[at+1]=.44f;tile.Cover[at+2]=.16f;tile.Cover[at+3]=.92f;
            int form=x<13?0:x<20?1:x<26?5:6;tile.Cover[at+4+form]=.92f;tile.Cover[at+13]=x<13?1:x<20?2.3f:1;tile.Cover[at+14]=1;tile.Cover[at+15]=x*.0125f;
        }
        var key=new TerrainTileKey(0,0,0,.1);var gpu=e.PrepareGroundCover(key,tile,0,0);tile.Grass=gpu;
        // Exercise the production page-discovery path with ONLY coarse ground
        // resident. Previously this produced distant pages but zero near pages,
        // so walking towards the visible grass erased it around the player.
        for(int level=0;level<=3;level++)
        {
            var resident=new TerrainTileKey(0,0,level,.1);
            e.tiles.Add(resident,tile);e.coverRequests.Clear();
            e.CollectGroundCoverRequests(300,30);
            bool near=false,far=false;
            foreach(var request in e.coverRequests){near|=!request.Page.Far;far|=request.Page.Far;}
            if(!near||!far)throw new Exception("Missing grass band on resident terrain level "+level);
            e.tiles.Clear();
        }
        yield return new WaitForSecondsRealtime(2.2f);
        var counts=new uint[1];gpu.Count.GetData(counts);
        if(counts[0]<1000)throw new Exception("No compact GPU roots");
        var cameraRoot=new GameObject("Cover check camera",typeof(Camera),typeof(UnityEngine.Rendering.Universal.UniversalAdditionalCameraData));
        var camera=cameraRoot.GetComponent<Camera>();camera.cullingMask=1<<30;camera.nearClipPlane=.08f;camera.farClipPlane=400;
        camera.transform.position=new Vector3(18,1.75f,5);camera.transform.LookAt(new Vector3(23,.7f,30));camera.backgroundColor=new Color(.5f,.65f,.8f);
        camera.clearFlags=CameraClearFlags.SolidColor;
        var sunRoot=new GameObject("Cover sunlight",typeof(Light));var sun=sunRoot.GetComponent<Light>();sun.type=LightType.Directional;sun.intensity=1;sun.transform.rotation=Quaternion.Euler(45,-30,0);RenderSettings.sun=sun;
        var ground=GameObject.CreatePrimitive(PrimitiveType.Plane);ground.layer=30;ground.transform.position=new Vector3(50,50*.4f/102.4f,50);ground.transform.localScale=Vector3.one*30;ground.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan(.4f/102.4f)*Mathf.Rad2Deg);
        var groundMaterial=new Material(Resources.Load<Shader>("WorldGenLocalTerrain"));groundMaterial.SetFloat("_Water",1);groundMaterial.SetFloat("_Daylight",1);ground.GetComponent<MeshRenderer>().sharedMaterial=groundMaterial;
        foreach(var material in new[]{e.groundCoverMaterial,e.groundCanopyMaterial,e.groundClumpMaterial})if(material!=null)
        {material.SetFloat("_VegetationSceneEnabled",0);material.SetFloat("_FogDistance",10000);material.SetFloat("_Daylight",1);material.SetColor("_AmbientTint",new Color(.22f,.24f,.20f));}
        var target=new RenderTexture(1280,800,24);camera.targetTexture=target;
        Color32[] Capture(bool cover,string name)
        {
            if(cover)
            {
                e.CullGroundCover(gpu,new Vector4(0,0,0,gpu.Born),camera);
                foreach(int lod in new[]{0,1,2,5})
                {
                    if(TerrainVideoOptions.GrassClumps&&lod==5)continue;
                    var material=TerrainVideoOptions.GrassClumps?e.groundClumpMaterial:lod==2?e.groundCanopyMaterial:e.groundCoverMaterial;
                    if(material==null)continue;gpu.Properties.SetInt("_CoverLod",lod);gpu.Properties.SetBuffer("_VisibleRoots",gpu.Visible[lod]);
                    var rp=new RenderParams(material){camera=camera,layer=30,worldBounds=new Bounds(new Vector3(51,1,51),new Vector3(106,10,106)),matProps=gpu.Properties,shadowCastingMode=ShadowCastingMode.Off};
                    if(gpu.Indexed)Graphics.RenderPrimitivesIndexedIndirect(in rp,MeshTopology.Triangles,e.groundClumpIndices,gpu.Args,1,lod);
                    else Graphics.RenderPrimitivesIndirect(in rp,MeshTopology.Triangles,gpu.Args,1,lod);
                }
            }
            camera.Render();var old=RenderTexture.active;RenderTexture.active=target;var image=new Texture2D(1280,800,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,800),0,0);image.Apply();
            File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());var pixels=image.GetPixels32();Destroy(image);RenderTexture.active=old;return pixels;
        }
        var covered=Capture(true,"near");yield return null;var bare=Capture(false,"bare");int changed=0;
        for(int i=0;i<bare.Length;i++)if(Math.Abs(bare[i].r-covered[i].r)+Math.Abs(bare[i].g-covered[i].g)+Math.Abs(bare[i].b-covered[i].b)>12)changed++;
        if(changed<2000)throw new Exception("GPU grass not visible: "+changed);
        camera.transform.position=new Vector3(54,12,4);camera.transform.LookAt(new Vector3(54,0,48));yield return null;Capture(true,"overview");
        camera.transform.position=new Vector3(48,1.75f,20);camera.transform.LookAt(new Vector3(49,1.70f,60));yield return null;Capture(true,"tallgrass");
        File.WriteAllText(Path.Combine(output,"ground-cover-check.txt"),"PASS adaptive quad GPU/CPU height+normal parity (four rim orientations); native GPU generation/indirect rendering: "+counts[0]+" compact roots; "+changed+" changed pixels; "+(gpu.Bytes/1048576d).ToString("F2")+"MiB fixture buffers. Not actual-world performance/art acceptance.");
        ReleaseGroundCover(tile);covers.Dispose();Application.Quit(0);
    }
}
