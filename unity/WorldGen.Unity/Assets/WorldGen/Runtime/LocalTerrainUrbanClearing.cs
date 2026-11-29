using System;
using System.Collections.Generic;
using UnityEngine;
using WorldGen.Core;

public sealed partial class LocalTerrainExplorer
{
    // Historical land use retires the exact canonical roots through ordinary
    // saved felling. This is not a forest-opacity mask or a second tree ledger.
    static ulong[] UrbanClearingTrees(ScatterInstance[] solids,V position,double heading,double playedRadius,BuildingFootprint footprint)
    {
        if(solids==null||footprint==null)return Array.Empty<ulong>();
        var east=V.Cross(new V(0,0,1),position).Unit;if(east.Length<.1)east=new V(0,1,0);var north=V.Cross(position,east).Unit;
        double angle=heading*Math.PI/180,cos=Math.Cos(angle),sin=Math.Sin(angle);var ids=new List<ulong>();
        foreach(var tree in solids)
        {
            if(tree.Kind!=ScatterKind.GeneratedTree)continue;
            var delta=tree.Position-position;double x=V.Dot(delta,east)*playedRadius,z=V.Dot(delta,north)*playedRadius;
            var p=new V(x*cos-z*sin,0,z*cos+x*sin);double margin=tree.WidthM*.5+3;
            if(footprint.Contains(p.X,p.Z)||(footprint.ClosestBoundaryPoint(p)-p).Length<=margin)ids.Add(tree.Id);
        }
        return ids.ToArray();
    }
    readonly Queue<ulong> urbanTreeCutQueue=new Queue<ulong>();
    readonly HashSet<ulong> urbanTreeCutsQueued=new HashSet<ulong>();
    int urbanTreeCutFrame=-1;
    int urbanTreeCutsApplied;
    public int UrbanHistoricalTreesRemoved=>urbanTreeCutsApplied;
    bool CommitUrbanClearings(ulong[] ids)
    {
        if(ids==null||ids.Length==0)return true;
        bool complete=true;
        foreach(ulong id in ids)
        {
            if(inventoryCollected.Contains(id))continue;
            complete=false;if(urbanTreeCutsQueued.Add(id))urbanTreeCutQueue.Enqueue(id);
        }
        if(complete)return true;
        UpdateUrbanClearings();
        foreach(ulong id in ids)if(!inventoryCollected.Contains(id))return false;
        return true;
    }
    void UpdateUrbanClearings()
    {
        if(urbanTreeCutFrame==Time.frameCount||urbanTreeCutQueue.Count==0)return;
        urbanTreeCutFrame=Time.frameCount;long started=System.Diagnostics.Stopwatch.GetTimestamp();bool changed=false;
        for(int n=0;n<32&&urbanTreeCutQueue.Count>0;n++)
        {
            ulong id=urbanTreeCutQueue.Dequeue();urbanTreeCutsQueued.Remove(id);
            if(inventoryCollected.Add(id))
            {
                Inventory.CollectedNatural.Add(id);RememberFelledTree(id);
                bool dirtyBefore=scatterDirty;QueueNaturalScatterRemoval(id);
                // The normal incremental-removal path already filters every
                // admitted copy. Do not force a full forest rebatch per cut.
                if(!WorldGenPerformance.Original)scatterDirty=dirtyBefore;
                urbanTreeCutsApplied++;changed=true;
            }
            if(ElapsedHumanMs(started)>=.35)break;
        }
        if(changed){canopySourceRevision++;nextCanopyBuild=0;solidRefreshAt=0;}
    }
    void DisposeUrbanClearings(){urbanTreeCutQueue.Clear();urbanTreeCutsQueued.Clear();}
}
