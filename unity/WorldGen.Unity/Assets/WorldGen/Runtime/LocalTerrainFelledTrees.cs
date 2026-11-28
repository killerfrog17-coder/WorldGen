using System.Collections.Generic;
using UnityEngine;
using WorldGen.Core;

public sealed partial class LocalTerrainExplorer
{
    // A derived sparse index of existing saved natural removals. This lets a
    // streamed planting block apply the saved cuts without scanning every item.
    readonly Dictionary<(int,int,int),ForestPlantingMask> felledForestBlocks=new Dictionary<(int,int,int),ForestPlantingMask>();
    static bool FelledTreeAddress(ulong id,out int face,out int x,out int y)
    {
        face=(int)(id>>61);int slot=(int)(id&65535);
        x=(int)((id>>40)&1048575)*LocalScatter.TreeCandidateSide+slot%LocalScatter.TreeCandidateSide;
        y=(int)((id>>20)&1048575)*LocalScatter.TreeCandidateSide+slot/LocalScatter.TreeCandidateSide;
        return face<6&&(id&(1UL<<60))==0&&((id>>16)&15)==0&&slot<LocalScatter.TreeCandidateSide*LocalScatter.TreeCandidateSide;
    }
    void RestoreFelledTrees()
    {felledForestBlocks.Clear();foreach(ulong id in Inventory.CollectedNatural)RememberFelledTree(id);}
    void RememberFelledTree(ulong id,bool updateResident=true)
    {
        if(!FelledTreeAddress(id,out int face,out int x,out int y))return;
        if(updateResident&&scatterSolids.TryGetValue(id,out var solid))
        {
            foreach(var collider in solid.Root.GetComponentsInChildren<Collider>())scatterSolidSources.Remove(collider);
            solid.Root.SetActive(false);Destroy(solid.Root);scatterSolids.Remove(id);
        }
        int left=x/LocalScatter.ForestPlantingSide*LocalScatter.ForestPlantingSide,bottom=y/LocalScatter.ForestPlantingSide*LocalScatter.ForestPlantingSide;
        var address=(face,left,bottom);felledForestBlocks.TryGetValue(address,out var mask);mask.Add((y-bottom)*LocalScatter.ForestPlantingSide+x-left);felledForestBlocks[address]=mask;
        if(!updateResident||!forestFields.TryGetValue(new ForestPageKey(face,x/LocalScatter.ForestPageSide,y/LocalScatter.ForestPageSide,0),out var field))return;
        foreach(var pair in field.Roots)foreach(int slot in pair.Value)
        {
            var root=pair.Key.Data[slot];if(root.CellX!=left||root.CellY!=bottom)continue;
            var grid=pair.Key.GroundData[slot];int before=ForestVisibleBudget(root,grid);FilterFelledForestMask(face,left,bottom,ref grid);
            pair.Key.GroundData[slot]=grid;pair.Key.VisibleBudget+=ForestVisibleBudget(root,grid)-before;DirtyForestRoot(pair.Key,slot);
        }
        forestRevision++;nextForestVisibility=0;
    }
    static ulong ForestMaskBits(Vector4 packed)=>(ulong)packed.x|((ulong)packed.y<<16)|((ulong)packed.z<<32)|((ulong)packed.w<<48);
    void FilterFelledForestMask(int face,int x,int y,ref ForestGroundGrid grid)
    {
        if(!felledForestBlocks.TryGetValue((face,x,y),out var cuts))return;
        grid.E=ForestMaskVector(ForestMaskBits(grid.E)&~cuts.A);grid.F=ForestMaskVector(ForestMaskBits(grid.F)&~cuts.B);
        grid.G=ForestMaskVector(ForestMaskBits(grid.G)&~cuts.C);grid.H=ForestMaskVector(ForestMaskBits(grid.H)&~cuts.D);
    }
}
