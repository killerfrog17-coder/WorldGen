using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class WorldGenRuntime
{
    const int MapGpuSlots=96,MapVisibleSlots=64;
    GeographicMapTiles geographicTiles;World geographicWorld;double geographicScale;
    Material geographicRiverMaterial;GameObject geographicRiverRoot;
    readonly Dictionary<GeographicMapKey,GameObject> geographicRiverObjects=new Dictionary<GeographicMapKey,GameObject>();
    Texture2DArray geographicFields,geographicColors;Texture2D geographicFieldUpload,geographicColorUpload,geographicElevationLut;
    readonly Dictionary<GeographicMapKey,int> geographicSlots=new Dictionary<GeographicMapKey,int>();
    readonly Dictionary<GeographicMapKey,double> geographicUsed=new Dictionary<GeographicMapKey,double>();
    GeographicMapKey[] geographicWanted=Array.Empty<GeographicMapKey>();
    readonly Vector4[] geographicRects=new Vector4[MapVisibleSlots],geographicInfo=new Vector4[MapVisibleSlots];
    double geographicPollAt;float geographicLastLongitude=float.NaN,geographicLastPan=float.NaN,geographicLastZoom;int geographicLastWidth;
    int geographicVisible,geographicUploads;string geographicStatus="Resident world map";
    public string SharedMapDiagnostics=>geographicStatus+"; visible="+geographicVisible+"; uploads="+geographicUploads+"; built="+(geographicTiles?.Built??0)+"; disk="+(geographicTiles?.DiskHits??0);
    GeographicMapKey[] geographicWarmWanted=Array.Empty<GeographicMapKey>();
    void EnsureGeographicMapService()
    {
        if(geographicWorld==world&&geographicScale==localTerrainTask.Result.HorizontalScale)return;
            DisposeSharedMapTiles();geographicWorld=world;geographicScale=localTerrainTask.Result.HorizontalScale;geographicTiles=new GeographicMapTiles(world,localTerrainTask.Result,string.IsNullOrWhiteSpace(Argument("--worldgen-map-cache",""))?null:Argument("--worldgen-map-cache",""));
            int side=GeographicMapTile.Side;
            geographicFields=new Texture2DArray(side,side,MapGpuSlots,TextureFormat.RGBAHalf,false,true){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            geographicColors=new Texture2DArray(side,side,MapGpuSlots,TextureFormat.RGBA32,false,true){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            geographicFields.Apply(false,true);geographicColors.Apply(false,true);
            geographicFieldUpload=new Texture2D(side,side,TextureFormat.RGBAHalf,false,true);
            geographicColorUpload=new Texture2D(side,side,TextureFormat.RGBA32,false,true);
            geographicElevationLut=new Texture2D(256,1,TextureFormat.RGBA32,false,true){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var elevationColors=new Color[256];for(int i=0;i<256;i++){var v=GlobeView.Elevation(Math.Max(0,(int)(i/255d*22000-11000)));var c=new Color((float)v.X,(float)v.Y,(float)v.Z);elevationColors[i]=QualitySettings.activeColorSpace==ColorSpace.Linear?c.linear:c;}
            geographicElevationLut.SetPixels(elevationColors);geographicElevationLut.Apply(false,true);
            geographicRiverMaterial=new Material(Resources.Load<Shader>("WorldGenMapRiver"));
            geographicRiverRoot=new GameObject("geography-rivers"){layer=SharedMapLayer};geographicRiverRoot.transform.SetParent(globe.transform,false);
    }
    void WarmStartingWorldMap()
    {
        if(terrainExplorer==null||!terrainExplorer.Ready||terrainExplorer.InitialViewReady||localTerrainTask==null||!localTerrainTask.IsCompletedSuccessfully||globe==null)return;
        EnsureGeographicMapService();
        if(geographicWarmWanted.Length==0)
        {
            TerrainMapViewport.Degrees(terrainExplorer.Position,out double lat,out double lon);
            double aspect=Screen.width/(double)Math.Max(1,Screen.height-52-DockHeight),size=Math.Max(1,2/aspect)*.15;
            lat=Math.Max(-90+size*90,Math.Min(90-size*90,lat));
            var keys=GeographicMapTiles.Plan(lon-size*aspect*90,lon+size*aspect*90,lat-size*90,lat+size*90,Screen.width);
            geographicWarmWanted=keys.Where(k=>k.Level==keys[0].Level).ToArray();
        }
        geographicTiles.Request(geographicWarmWanted);
    }
    void UpdateSharedMapTiles()
    {
        if(world==null||!worldReady||VisibleProjection!=Projection.Map||(!SharedWorldMapActive&&screen!="Simulation"))return;
        if(localTerrainTask==null||!ReferenceEquals(localTerrainWorld,world)||localTerrainScale!=play.Settings.HorizontalScale)
        {
            if(layer==Layer.Satellite||layer==Layer.Terrain||mapZoom<.1f||SharedWorldMapActive)PrepareLocalTerrain();
            return;
        }
        if(!localTerrainTask.IsCompletedSuccessfully)return;
        EnsureGeographicMapService();
        double now=Time.realtimeSinceStartupAsDouble;
        bool moved=geographicLastLongitude!=centerLongitude||geographicLastPan!=mapPan.y||geographicLastZoom!=mapZoom||geographicLastWidth!=cameraView.pixelWidth;
        if(!moved&&now<geographicPollAt)return;geographicPollAt=now+.05;
        double north=(cameraView.transform.position.y+cameraView.orthographicSize)*90,south=(cameraView.transform.position.y-cameraView.orthographicSize)*90;
        double half=cameraView.orthographicSize*cameraView.aspect*90;
        if(moved)
        {
            geographicLastLongitude=centerLongitude;geographicLastPan=mapPan.y;geographicLastZoom=mapZoom;geographicLastWidth=cameraView.pixelWidth;
            geographicWanted=GeographicMapTiles.Plan(centerLongitude-half,centerLongitude+half,south,north,cameraView.pixelWidth);
        }
        var ready=geographicTiles.Ready();var available=ready.ToDictionary(t=>t.Key);
        // Prioritize the current visible tiles; retain finer cached children as
        // long as they are not excessively oversampled at this zoom level.
        int target=geographicWanted.Length==0?0:geographicWanted[0].Level;
        bool Visible(GeographicMapKey k)
        {
            double lat=90-(k.North+k.Height*.5)*180,lon=(k.West+k.Width*.5)*360-180;
            return k.Level<=target+1&&lat+k.Height*90>=south&&lat-k.Height*90<=north&&Math.Abs(TerrainMapViewport.Wrap(lon-centerLongitude))<=half+k.Width*180;
        }
        var display=ready.Where(t=>Visible(t.Key)).OrderByDescending(t=>t.Key.Level).ThenBy(t=>Math.Abs(TerrainMapViewport.Wrap((t.Key.West+t.Key.Width*.5)*360-180-centerLongitude))).Take(MapVisibleSlots).ToArray();
        foreach(var tile in display)geographicUsed[tile.Key]=now;
        int uploads=0;
        foreach(var tile in display)
        {
            if(geographicSlots.ContainsKey(tile.Key))continue;if(uploads>=4)break;
            int slot=geographicSlots.Count;
            if(slot>=MapGpuSlots){var old=geographicSlots.Keys.OrderBy(k=>geographicUsed.TryGetValue(k,out var at)?at:0).First();slot=geographicSlots[old];geographicSlots.Remove(old);geographicUsed.Remove(old);RemoveGeographicRivers(old);}
            var pixels=new Color[tile.Fields.Length/4];for(int i=0;i<pixels.Length;i++)pixels[i]=new Color(tile.Fields[i*4],tile.Fields[i*4+1],tile.Fields[i*4+2],tile.Fields[i*4+3]);
            geographicFieldUpload.SetPixels(pixels);geographicFieldUpload.Apply(false,false);geographicColorUpload.LoadRawTextureData(tile.Colors);geographicColorUpload.Apply(false,false);
            Graphics.CopyTexture(geographicFieldUpload,0,0,geographicFields,slot,0);Graphics.CopyTexture(geographicColorUpload,0,0,geographicColors,slot,0);
            geographicSlots[tile.Key]=slot;BuildGeographicRivers(tile,slot);geographicUploads++;uploads++;
        }
        int count=0;
        foreach(var tile in display)
        {
            if(!geographicSlots.TryGetValue(tile.Key,out int slot))continue;
            var k=tile.Key;geographicRects[count]=new Vector4((float)k.West,(float)k.North,(float)k.Width,(float)k.Height);
            geographicInfo[count]=new Vector4(slot,(float)tile.SpacingM,0,0);count++;
        }
        geographicVisible=count;UpdateSharedMapStyle();
        if(!geographicWanted.All(available.ContainsKey))geographicTiles.Request(geographicWanted);
        geographicStatus=geographicTiles.Failed>0?"Map detail: "+geographicTiles.LastError:count>0?"Geographic detail cached":"Resident world map · preparing geographic detail";
        if(geographicRiverRoot!=null)geographicRiverRoot.SetActive(showRivers);
        var displayed=new HashSet<GeographicMapKey>(display.Select(t=>t.Key));
        foreach(var pair in geographicRiverObjects)pair.Value.SetActive(displayed.Contains(pair.Key));
        geographicRiverMaterial.SetFloat("_MapUnitsPerPixel",cameraView.orthographicSize*2/Math.Max(1,cameraView.pixelHeight));
        geographicRiverMaterial.SetFloat("_MapMode",1);geographicRiverMaterial.SetFloat("_Linear",QualitySettings.activeColorSpace==ColorSpace.Linear?1:0);
        foreach(var material in new[]{surfaceMaterial,naturalMaterial,smallFeatureMaterial,riverMaterial,borderMaterial,geographicRiverMaterial})
        {
            if(material==null)continue;material.SetTexture("_MapFields",geographicFields);material.SetTexture("_MapColors",geographicColors);
            material.SetTexture("_MapElevationLut",geographicElevationLut);
            material.SetVectorArray("_MapRects",geographicRects);material.SetVectorArray("_MapInfo",geographicInfo);
            material.SetFloat("_MapPixelWorld",cameraView.orthographicSize*2/Math.Max(1,cameraView.pixelHeight));material.SetFloat("_MapDetailCount",count);material.SetFloat("_MapLongitude",centerLongitude);
        }
    }
    void UpdateSharedMapStyle()
    {
        float style=layer==Layer.Satellite?1:layer==Layer.Terrain||layer==Layer.FinalElevation?2:layer==Layer.Heightmap?3:layer==Layer.Relief?4:layer==Layer.Bathymetry?5:layer==Layer.TreeDensity?6:0;
        // Numeric ocean/weather layers retain their real scalar values. The
        // geographic water outline is still available through the river layer.
        bool water=style>0||layer==Layer.Climate||layer==Layer.Ecoregions||layer==Layer.Biomes||layer==Layer.Soils||humanOverlayOpacity>0;
        foreach(var material in new[]{surfaceMaterial,naturalMaterial,smallFeatureMaterial,riverMaterial,borderMaterial,geographicRiverMaterial})
        {if(material!=null){material.SetFloat("_MapDetailStyle",style);material.SetFloat("_MapDetailWater",water?1:0);}}
    }
    void RemoveGeographicRivers(GeographicMapKey key)
    {
        if(!geographicRiverObjects.TryGetValue(key,out var root))return;
        if(root!=null){var filter=root.GetComponentInChildren<MeshFilter>(true);if(filter!=null)Destroy(filter.sharedMesh);Destroy(root);}geographicRiverObjects.Remove(key);
    }
    void BuildGeographicRivers(GeographicMapTile tile,int slot)
    {
        if(tile.Rivers.Length==0)return;
        var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var indices=new List<int>();
        double radius=geographicScale*world.Recipe.RadiusKm*1000;
        for(int s=0;s<tile.Rivers.Length;s+=5)
        {
            var a=new Vector3(tile.Rivers[s]*4-2,1-tile.Rivers[s+1]*2,-.003f);
            var b=new Vector3(tile.Rivers[s+2]*4-2,1-tile.Rivers[s+3]*2,-.003f);
            float cos=Mathf.Max(.1f,Mathf.Cos((a.y+b.y)*.25f*Mathf.PI));var delta=b-a;
            var physical=new Vector2(delta.x*cos,delta.y).normalized;var normal=new Vector2(-physical.y/cos,physical.x);
            float half=(float)(tile.Rivers[s+4]/(Math.PI*radius));int n=vertices.Count;
            for(int v=0;v<4;v++){float sign=v%2==0?-1:1;vertices.Add(v<2?a:b);normals.Add(new Vector3(normal.x*sign,normal.y*sign,half));uv.Add(new Vector2(sign,0));}
            indices.AddRange(new[]{n,n+1,n+2,n+2,n+1,n+3});
        }
        var mesh=new Mesh{name="Canonical map river "+tile.Key};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.bounds=new Bounds(Vector3.zero,new Vector3(5,3,1));mesh.UploadMeshData(true);
        var root=new GameObject(tile.Key.ToString()){layer=SharedMapLayer};root.transform.SetParent(geographicRiverRoot.transform,false);
        var properties=new MaterialPropertyBlock();properties.SetFloat("_TileSlot",slot);
        for(int copy=-1;copy<=1;copy++)
        {
            var go=new GameObject("copy"+copy,typeof(MeshFilter),typeof(MeshRenderer)){layer=SharedMapLayer};go.transform.SetParent(root.transform,false);go.transform.localPosition=new Vector3(copy*4,0,0);
            go.GetComponent<MeshFilter>().sharedMesh=mesh;var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=geographicRiverMaterial;renderer.SetPropertyBlock(properties);
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
        }
        geographicRiverObjects[tile.Key]=root;
    }
    void DisposeSharedMapTiles()
    {
        geographicVisible=0;
        foreach(var material in new[]{surfaceMaterial,naturalMaterial,smallFeatureMaterial,riverMaterial,borderMaterial})if(material!=null)material.SetFloat("_MapDetailCount",0);
        foreach(var key in geographicRiverObjects.Keys.ToArray())RemoveGeographicRivers(key);if(geographicRiverRoot!=null)Destroy(geographicRiverRoot);if(geographicRiverMaterial!=null)Destroy(geographicRiverMaterial);
        geographicTiles?.Dispose();geographicTiles=null;geographicWorld=null;geographicSlots.Clear();geographicUsed.Clear();geographicWanted=Array.Empty<GeographicMapKey>();geographicWarmWanted=Array.Empty<GeographicMapKey>();geographicLastLongitude=float.NaN;
        foreach(var t in new Texture[]{geographicFields,geographicColors,geographicFieldUpload,geographicColorUpload,geographicElevationLut})if(t!=null)Destroy(t);
        geographicFields=geographicColors=null;geographicFieldUpload=geographicColorUpload=null;
    }
}
