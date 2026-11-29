using System;
using System.Collections.Generic;
using UnityEngine;
using WorldGen.Core;

public sealed partial class LocalTerrainExplorer
{
    // One encountered-query catalog, using the ordinary camp obstacle buckets.
    // The exact per-tree footprint/crown test below still owns every cut ID.
    sealed class UrbanTreeSurvey
    {
        readonly ScatterInstance[] trees;readonly double[] x,z;readonly NpcCampSiteIndex index;
        readonly V origin,east,north;readonly double radius,maximumMargin;
        public UrbanTreeSurvey(ScatterInstance[] solids,V origin,double radius)
        {
            this.origin=origin;this.radius=radius;east=V.Cross(new V(0,0,1),origin).Unit;if(east.Length<.1)east=new V(0,1,0);north=V.Cross(origin,east).Unit;
            var selected=new List<ScatterInstance>();foreach(var tree in solids)if(tree.Kind==ScatterKind.GeneratedTree)selected.Add(tree);trees=selected.ToArray();x=new double[trees.Length];z=new double[trees.Length];
            for(int i=0;i<trees.Length;i++){var delta=trees[i].Position-origin;x[i]=V.Dot(delta,east)*radius;z[i]=V.Dot(delta,north)*radius;maximumMargin=Math.Max(maximumMargin,trees[i].WidthM*.5+3);}
            index=new NpcCampSiteIndex(x,z);
        }
        public IEnumerable<ScatterInstance> Around(V position,double heading,BuildingFootprint footprint)
        {
            if(trees.Length==0||footprint==null)yield break;
            var localEast=V.Cross(new V(0,0,1),position).Unit;if(localEast.Length<.1)localEast=new V(0,1,0);var localNorth=V.Cross(position,localEast).Unit;var delta=position-origin;
            double cx=V.Dot(delta,east)*radius,cz=V.Dot(delta,north)*radius,angle=heading*Math.PI/180,cos=Math.Cos(angle),sin=Math.Sin(angle),minX=double.PositiveInfinity,minZ=minX,maxX=double.NegativeInfinity,maxZ=maxX,footRadius=0;
            foreach(var point in footprint.Vertices)
            {
                var offset=localEast*(point.X*cos+point.Z*sin)+localNorth*(point.Z*cos-point.X*sin);double px=cx+V.Dot(offset,east),pz=cz+V.Dot(offset,north);
                minX=Math.Min(minX,px);maxX=Math.Max(maxX,px);minZ=Math.Min(minZ,pz);maxZ=Math.Max(maxZ,pz);footRadius=Math.Max(footRadius,Math.Sqrt(point.X*point.X+point.Z*point.Z));
            }
            // The exact test uses the footprint's tangent plane. Allow its
            // radial sag when bounding the same roots in this survey's plane.
            double reach=footRadius+maximumMargin,sag=reach*reach/(radius+Math.Sqrt(Math.Max(0,radius*radius-reach*reach))),margin=maximumMargin+sag+.01;
            minX-=margin;maxX+=margin;minZ-=margin;maxZ+=margin;
            var nearby=index.Around((minX+maxX)*.5,(minZ+maxZ)*.5,Math.Max(maxX-minX,maxZ-minZ)*.5);
            while(nearby.MoveNext()){int i=nearby.Current;if(x[i]>=minX&&x[i]<=maxX&&z[i]>=minZ&&z[i]<=maxZ)yield return trees[i];}
        }
    }
    // Historical land use retires the exact canonical roots through ordinary
    // saved felling. This is not a forest-opacity mask or a second tree ledger.
    static ulong[] UrbanClearingTrees(IEnumerable<ScatterInstance> solids,V position,double heading,double playedRadius,BuildingFootprint footprint)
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
        ids.Sort();return ids.ToArray();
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
