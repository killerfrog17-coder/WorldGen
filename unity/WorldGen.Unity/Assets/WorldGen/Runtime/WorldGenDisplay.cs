using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class WorldGenRuntime
{
    World displayedWorld;
    Projection VisibleProjection => committedOptions?.Projection ?? projection;
    Dictionary<Layer,Color32[]> pendingPalettes;
    readonly Dictionary<Layer,long> historyLandscapeEpochs=new Dictionary<Layer,long>();
    long LandscapeEpoch(PrehistoryState state)=>state?.Foragers==null?-1:state.Foragers.Seconds/(25*SimulationTime.Year);
    readonly Dictionary<Layer,Texture2D> palettes=new Dictionary<Layer,Texture2D>();
    static Dictionary<Layer,Color32[]> BuildPalettes(World w,Layer selected,bool linear,CancellationToken token,bool main=true)
    {
        var result=new Dictionary<Layer,Color32[]>();
        var layers=main?new List<Layer>(DisplayCache.MainLayers):new List<Layer>();if(!layers.Contains(selected))layers.Add(selected);
        // Historical backgrounds are bound separately below (per-cell GPU for
        // climate/satellite). Do not first reconstruct hundreds of thousands of
        // dated habitat objects for palettes that that binding replaces.
        var baseWorld=Prehistory.Foraging(w.Prehistory)?GenerationPreview.Capture("biogeography",w):w;
        if(!ReferenceEquals(baseWorld,w))baseWorld.Prehistory=null;
        foreach(var candidate in layers)
        {
            bool natural=(int)candidate>=1000;var actual=natural?(Layer)((int)candidate-1000):candidate;
            if(!GenerationPreview.Available(w,actual))continue;
            var values=natural?NaturalSurface.Colors(baseWorld,actual,token):GlobeView.CellValues(baseWorld,candidate,token:token).Colors;
            var colors=new Color32[((w.Surface.Cells.Length+2047)/2048)*2048];
            byte C(float v)=>(byte)Mathf.Clamp(Mathf.RoundToInt((linear?Mathf.GammaToLinearSpace(v):v)*255),0,255);
            for(int i=0;i<values.Length/3;i++){if((i&2047)==0)token.ThrowIfCancellationRequested();colors[i]=new Color32(C(values[i*3]),C(values[i*3+1]),C(values[i*3+2]),255);}
            if(candidate==Layer.Simulation){var codes=PrehistoryView.Codes(w);for(int i=0;i<codes.Length;i++)colors[i].a=codes[i];}
            result[candidate]=colors;
        }
        return result;
    }
    void InstallPalettes()
    {
        foreach(var texture in palettes.Values)Destroy(texture);palettes.Clear();historyLandscapeEpochs.Clear();
        foreach(var item in pendingPalettes)
        {
            if(item.Key==Layer.Simulation)humanColors=(Color32[])item.Value.Clone();
            var texture=new Texture2D(2048,item.Value.Length/2048,TextureFormat.RGBA32,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            texture.SetPixels32(item.Value);texture.Apply(false,item.Key!=Layer.Simulation);palettes[item.Key]=texture;
        }
        pendingPalettes=null;
    }
    bool ApplyCachedDisplay()
    {
        if(geographicWorld!=null&&(!ReferenceEquals(geographicWorld,world)||geographicScale!=play.Settings.HorizontalScale))DisposeSharedMapTiles();
        if(presentationCamera!=null)presentationCamera.renderPostProcessing=screen=="Simulation"||SharedWorldMapActive?false:originalPostProcessing;
        if(globe==null || (displayedWorld!=world && job==null) || committedOptions==null || (committedOptions.Projection!=projection && job==null))return false;
        if(!palettes.TryGetValue(layer,out var texture))
        {
            // Diagnostic colors are computed once, without remeshing the surface.
            if(job!=null)return true;
            StartCoroutine(LoadDiagnosticPalette(layer));return true;
        }
        if(Prehistory.Foraging(world.Prehistory)&&ForagerLandscape.Affected(layer)&&(!historyLandscapeEpochs.TryGetValue(layer,out long epoch)||epoch!=LandscapeEpoch(world.Prehistory)))humanPalettePending=true;
        surfaceMaterial.SetTexture("_Palette",texture);surfaceMaterial.SetFloat("_UsePalette",layer==Layer.Heightmap?0:1);
        foreach(var material in new[]{surfaceMaterial,naturalMaterial,smallFeatureMaterial})
        {
            material.SetFloat("_Regional",Prehistory.Foraging(world.Prehistory)&&regionalMapWorld==world?1:0);
            material.SetFloat("_Simulation",screen=="Simulation"||SharedWorldMapActive||layer==Layer.Simulation?1:0);material.SetFloat("_SatelliteOpacity",satelliteOpacity);material.SetFloat("_OverlayOpacity",humanOverlayOpacity);material.SetFloat("_Linear",QualitySettings.activeColorSpace==ColorSpace.Linear?1:0);
            if(palettes.TryGetValue(Layer.Simulation,out var mask))material.SetTexture("_HumanMask",mask);
        }
        surfaceMaterial.SetFloat("_MapMode",VisibleProjection==Projection.Map?1:0);lineMaterial.SetFloat("_MapMode",VisibleProjection==Projection.Map?1:0);
        riverMaterial.SetFloat("_MapMode",VisibleProjection==Projection.Map?1:0);riverMaterial.SetFloat("_Linear",QualitySettings.activeColorSpace==ColorSpace.Linear?1:0);riverMaterial.SetFloat("_WorldRadiusM",(float)(world.Recipe.RadiusKm*1000));
        surfaceMaterial.SetFloat("_Unlit",VisibleProjection==Projection.Map || layer==Layer.Climate || layer==Layer.Heightmap || EcologyView.IsLayer(layer)?1:0);
        bool naturalMap=VisibleProjection==Projection.Map&&(layer==Layer.Satellite||layer==Layer.Terrain||layer==Layer.Relief||layer==Layer.FinalElevation||layer==Layer.Bathymetry);
        surfaceMaterial.SetFloat("_Natural",naturalMap?1:0);surfaceMaterial.SetFloat("_BlendCells",naturalMap?1:0);surfaceMaterial.SetFloat("_PaletteHeight",texture.height);
        smallFeatureMaterial.SetFloat("_MapMode",VisibleProjection==Projection.Map?1:0);naturalMaterial.SetFloat("_MapMode",VisibleProjection==Projection.Map?1:0);naturalMaterial.SetFloat("_Unlit",VisibleProjection==Projection.Map?1:0);
        foreach(Transform child in globe.transform)
        {
            string kind=child.name;child.gameObject.SetActive(kind=="surface" || kind=="rivers"&&showRivers || kind=="wire"&&wireframe ||
                kind=="plates"&&layer==Layer.Microplates || kind=="ecology"&&layer==Layer.Ecoregions || kind=="grid"+gridSpacing || kind=="history"&&(screen=="Simulation"||SharedWorldMapActive) || kind=="geography-rivers"&&showRivers&&VisibleProjection==Projection.Map);
            foreach(Transform copy in child)copy.gameObject.SetActive(copy.name=="copy0" || VisibleProjection==Projection.Map);
        }
        ApplyHistoryBorders();RequestHistoryBorders();UpdateSharedMapStyle();geographicPollAt=0;
        committedOptions.Layer=layer;committedOptions.Wireframe=wireframe;committedOptions.ShowRivers=showRivers;committedOptions.GridSpacing=gridSpacing;
        return true;
    }
    readonly HashSet<Layer> paletteLoading=new HashSet<Layer>();
    System.Collections.IEnumerator LoadDiagnosticPalette(Layer candidate)
    {
        if(!paletteLoading.Add(candidate))yield break;
        var captured=displayedWorld;bool linear=QualitySettings.activeColorSpace==ColorSpace.Linear;
        var task=System.Threading.Tasks.Task.Run(()=>BuildPalettes(captured,candidate,linear,CancellationToken.None,false));
        while(!task.IsCompleted)yield return null;
        paletteLoading.Remove(candidate);
        if(task.IsFaulted){error=task.Exception.GetBaseException().Message;yield break;}
        if(world!=captured || displayedWorld!=captured)yield break;
        var colors=task.Result[candidate];var texture=new Texture2D(2048,colors.Length/2048,TextureFormat.RGBA32,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        texture.SetPixels32(colors);texture.Apply(false,true);if(palettes.TryGetValue(candidate,out var old))Destroy(old);palettes[candidate]=texture;
        if(Prehistory.Foraging(captured.Prehistory))historyLandscapeEpochs[candidate]=LandscapeEpoch(captured.Prehistory);
        if(layer==candidate)ApplyCachedDisplay();
    }
}
