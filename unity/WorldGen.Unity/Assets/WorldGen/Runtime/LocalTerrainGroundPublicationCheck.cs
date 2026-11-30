using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    void ReclaimGroundProofTile(TerrainTileKey key,Tile original)
    {
        // Real replacement transfers the old tile into the cache. A proof
        // restoring it manually must take that lease back before making it
        // live, or a later Put can queue its live mesh for destruction.
        if(TerrainProducts.Take(new TerrainProductKey(key,original.Segments,original.Edges,false),out var cached)&&!ReferenceEquals(cached,original))
            TerrainProducts.Put(new TerrainProductKey(key,cached.Segments,cached.Edges),cached,cached.BufferBytes);
    }
    void VerifyGroundProofScene(string context)
    {
        foreach(var pair in tiles)
        {
            var tile=pair.Value;string at=context+" tile="+pair.Key.X+","+pair.Key.Z+"/L"+pair.Key.Level;
            if(tile.Root==null||!tile.Root.activeInHierarchy)throw new InvalidOperationException(at+": live terrain root is missing or inactive");
            var land=tile.Root.transform.Find("Land and seabed");var filter=land==null?null:land.GetComponent<MeshFilter>();var renderer=land==null?null:land.GetComponent<MeshRenderer>();
            if(filter==null||filter.sharedMesh==null||filter.sharedMesh.vertexCount==0||filter.sharedMesh.subMeshCount==0||filter.sharedMesh.GetIndexCount(0)==0||renderer==null||!renderer.enabled||!land.gameObject.activeInHierarchy)
                throw new InvalidOperationException(at+": live land mesh or renderer is missing/inactive");
            foreach(var retiring in retiringFrames)
            {
                foreach(var retired in retiring.Tiles)if(ReferenceEquals(retired,tile))throw new InvalidOperationException(at+": live terrain is also queued for destruction");
                if(retiring.Root!=null&&tile.Root.transform.IsChildOf(retiring.Root.transform))throw new InvalidOperationException(at+": live terrain belongs to a retiring chart");
            }
        }
    }
    sealed class GroundProofState
    {
        sealed class ChunkState
        {
            public ScatterChunk Chunk;public Matrix4x4[] Matrices;public Vector3[] Roots;public Bounds[] Bounds;
            public int[] Levels;public Bounds All;public int Revision;public bool RangeValid;
            public (ScatterGroup group,Bounds bounds,Bounds roots,int level)[] Groups;
        }
        readonly List<ChunkState> chunks=new List<ChunkState>();
        readonly List<(ForestBatch batch,ForestRoot[] roots,int[] levels,bool dirty,bool allDirty,bool[] blocks)> forests=new List<(ForestBatch,ForestRoot[],int[],bool,bool,bool[])>();
        readonly List<(ForestField field,Bounds bounds)> fields=new List<(ForestField,Bounds)>();
        readonly LocalTerrainExplorer explorer;readonly int canopy,forest;readonly double visibility;
        public GroundProofState(LocalTerrainExplorer owner)
        {
            explorer=owner;canopy=owner.canopySourceRevision;forest=owner.forestRevision;visibility=owner.nextForestVisibility;
            foreach(var chunk in owner.scatterChunks.Values)chunks.Add(new ChunkState{Chunk=chunk,Matrices=(Matrix4x4[])chunk.Matrices.Clone(),Roots=(Vector3[])chunk.Roots.Clone(),Bounds=(Bounds[])chunk.Bounds.Clone(),Levels=(int[])chunk.GroundLevels.Clone(),All=chunk.AllBounds,Revision=chunk.RootRevision,RangeValid=chunk.RangeValid,Groups=chunk.Groups.Select(g=>(g,g.Bounds,g.RootBounds,g.MaximumGroundLevel)).ToArray()});
            foreach(var batch in owner.forestBatches.Values)forests.Add((batch,batch.Data.ToArray(),batch.GroundLevels.ToArray(),batch.Dirty,batch.AllDirty,(bool[])batch.DirtyBlocks.Clone()));
            foreach(var field in owner.forestFields.Values)fields.Add((field,field.Bounds));
        }
        static string DescribeRoot(ForestRoot root,int level)
            =>"position="+root.Position.ToString("R")+", width="+root.Width.ToString("R")+", height="+root.Height.ToString("R")+", yaw="+root.Yaw.ToString("R")+", slopes="+root.SlopeX.ToString("R")+"/"+root.SlopeZ.ToString("R")+", padding="+root.Padding.ToString("R")+", field="+root.Field+", face="+root.Face+", cell="+root.CellX+"/"+root.CellY+", tint="+root.Tint.ToString("R")+", groundLevel="+level;
        string BeforeRoot(ForestBatch batch,int index)
        {foreach(var saved in forests)if(ReferenceEquals(saved.batch,batch)&&index<saved.roots.Length)return DescribeRoot(saved.roots[index],saved.levels[index]);return "unavailable";}
        public int Check(string context="",GroundProofState before=null)
        {
            int count=0;
            foreach(var saved in chunks)
            {
                var chunk=saved.Chunk;
                if(!chunk.AllBounds.Equals(saved.All)||chunk.RootRevision!=saved.Revision)throw new InvalidOperationException("Staged terrain changed chunk publication/bounds");
                for(int i=0;i<saved.Roots.Length;i++)
                {
                    if(!chunk.Matrices[i].Equals(saved.Matrices[i])||!chunk.Roots[i].Equals(saved.Roots[i])||!chunk.Bounds[i].Equals(saved.Bounds[i])||chunk.GroundLevels[i]!=saved.Levels[i])throw new InvalidOperationException("Staged terrain differs at a scatter root: "+i);
                    count++;
                }
                foreach(var group in saved.Groups)if(!group.group.Bounds.Equals(group.bounds)||!group.group.RootBounds.Equals(group.roots)||group.group.MaximumGroundLevel!=group.level)throw new InvalidOperationException("Staged terrain differs in group bounds/ground-owner limit");
            }
            foreach(var saved in forests)
            {
                if(saved.batch.Data.Count!=saved.roots.Length)throw new InvalidOperationException("Forest topology changed during ground proof");
                for(int i=0;i<saved.roots.Length;i++)
                {
                    if(!saved.batch.Data[i].Equals(saved.roots[i])||saved.batch.GroundLevels[i]!=saved.levels[i])
                    {
                        string key="unresolved";int id=(int)(saved.roots[i].Field&65535);
                        foreach(var pair in explorer.forestFields)if(pair.Value.Id==id){key=pair.Key.ToString();break;}
                        throw new InvalidOperationException("Staged terrain differs at a forest root: "+i+"; "+context+"; forestPage="+key+"\nBefore: "+(before==null?"unavailable":before.BeforeRoot(saved.batch,i))+"\nExpected: "+DescribeRoot(saved.roots[i],saved.levels[i])+"\nActual: "+DescribeRoot(saved.batch.Data[i],saved.batch.GroundLevels[i]));
                    }
                    count++;
                }
            }
            foreach(var saved in fields)if(!saved.field.Bounds.Equals(saved.bounds))throw new InvalidOperationException("Staged terrain differs in forest bounds");
            return count;
        }
        public void Restore()
        {
            foreach(var saved in chunks)
            {
                var chunk=saved.Chunk;Array.Copy(saved.Matrices,chunk.Matrices,saved.Matrices.Length);Array.Copy(saved.Roots,chunk.Roots,saved.Roots.Length);Array.Copy(saved.Bounds,chunk.Bounds,saved.Bounds.Length);Array.Copy(saved.Levels,chunk.GroundLevels,saved.Levels.Length);
                chunk.AllBounds=saved.All;chunk.RootRevision=saved.Revision;chunk.RangeValid=saved.RangeValid;
                foreach(var group in saved.Groups){group.group.Bounds=group.bounds;group.group.RootBounds=group.roots;group.group.MaximumGroundLevel=group.level;}
            }
            foreach(var saved in forests)
            {
                for(int i=0;i<saved.roots.Length;i++){saved.batch.Data[i]=saved.roots[i];saved.batch.GroundLevels[i]=saved.levels[i];}
                saved.batch.Dirty=saved.dirty;saved.batch.AllDirty=saved.allDirty;saved.batch.DirtyBlocks=(bool[])saved.blocks.Clone();saved.batch.CullValid=false;
            }
            foreach(var saved in fields)saved.field.Bounds=saved.bounds;
            explorer.canopySourceRevision=canopy;explorer.forestRevision=forest;explorer.nextForestVisibility=visibility;
        }
    }
    public IEnumerator PerformanceVerifyGroundPublication(string output)
    {
        while(GroundPublicationPending)yield return null;
        VerifyGroundProofScene("before staged ground proof");
        bool holdTerrain=TerrainDiagnostics.HoldTerrain,holdPlants=TerrainDiagnostics.HoldPlants;
        TerrainDiagnostics.HoldTerrain=TerrainDiagnostics.HoldPlants=true;
        int checks=0,slices=0,edits=0,queries=0,metadataMutations=0;var baseline=new GroundProofState(this);
        var keys=tiles.Keys.Where(k=>k.Level==0).OrderBy(k=>TerrainLod.DistanceSquared(k,motion.X,motion.Z)).Take(2).ToList();
        var coarse=tiles.Keys.Where(k=>k.Level>=1).OrderBy(k=>TerrainLod.DistanceSquared(k,motion.X,motion.Z)).First();keys.Add(coarse);
        try
        {
            foreach(var key in keys)foreach(int mode in new[]{0,1,2})
            {
                bool partial=mode==1,retiring=mode==2;
                var old=tiles[key];var heights=(float[])old.Heights.Clone();
                if(partial)heights[heights.Length/2]+=.35f;else for(int i=0;i<heights.Length;i++)heights[i]+=.25f;
                var next=new Tile{Heights=heights,Segments=old.Segments,QuadDiagonals=old.QuadDiagonals};
                var plan=new GroundPublication{Key=key,Product=retiring?old:next,Retiring=retiring,Frame=frame};if(retiring)plan.Changes.Add(key);else plan.Changes.Add(key,old,next);
                var work=PrepareGroundPublication(plan);int steps=0;
                while(work.MoveNext())
                {
                    if(!ReferenceEquals(tiles[key],old))throw new InvalidOperationException("Terrain published before root preparation completed");
                    if(metadataMutations==0&&plan.Roots.Count>0)
                    {
                        // A real forest-root slice is suspended. Empty census
                        // metadata can invalidate the dictionary enumerator
                        // without changing any physical topology or root.
                        var certificate=new WorldGen.Core.ForestPageKey(5,int.MaxValue,int.MaxValue,0);
                        if(forestFields.ContainsKey(certificate))throw new InvalidOperationException("Empty-certificate regression key is occupied");
                        forestFields.Add(certificate,new ForestField{Source=new WorldGen.Core.ForestPage()});forestFields.Remove(certificate);metadataMutations++;
                    }
                    slices++;steps++;if(steps>1000)throw new InvalidOperationException("Staged root preparation did not terminate");yield return null;
                }
                checks+=baseline.Check("preparation key="+key.X+","+key.Z+"/L"+key.Level+" mode="+mode); // Preparation must not alter any live root.
                var samples=new List<(double x,double z,double y,int level)>();
                foreach(double x in new[]{0d,.13,.5,.999999,1})foreach(double z in new[]{0d,.37,.5,.999999,1})
                {double px=(key.X+x)*key.SizeM,pz=(key.Z+z)*key.SizeM;double y=PublicationGround(plan,px,pz,-12345,out int level);samples.Add((px,pz,y,level));}
                try
                {
                    if(retiring)tiles.Remove(key);else tiles[key]=next;residentRevision++;
                    foreach(var sample in samples)
                    {double actual=VisibleGround(sample.x,sample.z,-12345,out int level);if(level!=sample.level||BitConverter.DoubleToInt64Bits(actual)!=BitConverter.DoubleToInt64Bits(sample.y))throw new InvalidOperationException("Future terrain owner differs from actual publication");queries++;}
                    scatterGroundChanges.Clear();if(retiring)scatterGroundChanges.Add(key);else scatterGroundChanges.Add(key,old,next);
                    foreach(var chunk in scatterChunks.Values)
                    {
                        double x0=key.X*key.SizeM-originX,z0=key.Z*key.SizeM-originZ;var b=chunk.AllBounds;
                        if(b.max.x>=x0&&b.min.x<=x0+key.SizeM&&b.max.z>=z0&&b.min.z<=z0+key.SizeM)ProjectScatterGround(chunk);
                    }
                    ProjectForestGround();var expected=new GroundProofState(this);
                    baseline.Restore();ApplyGroundPublicationEdits(plan);checks+=expected.Check("applied key="+key.X+","+key.Z+"/L"+key.Level+" mode="+mode,baseline);edits+=plan.Scatter.Count+plan.Roots.Count;
                }
                finally{tiles[key]=old;residentRevision++;baseline.Restore();scatterGroundChanges.Clear();}
            }
            if(edits==0)throw new InvalidOperationException("Staged terrain proof did not exercise any root corrections");
            if(metadataMutations==0)throw new InvalidOperationException("Staged terrain proof needs a yielded physical forest-root slice for its empty-metadata mutation regression");
            yield return PerformanceVerifyCachedGroundPublication(output);
            yield return PerformanceVerifyGroundRetirement(output);
            File.WriteAllText(Path.Combine(output,"staged-ground-proof.txt"),"PASS "+checks+" exact scatter/forest component and level comparisons, group/chunk/field bounds, "+queries+" bit-exact future owner/height queries, "+edits+" affected roots, "+slices+" yielded preparation slices, "+metadataMutations+" empty census add/remove during a suspended forest-root slice; live roots unchanged throughout preparation, including removal to coarser/fallback owners.\n");
        }
        finally{baseline.Restore();TerrainDiagnostics.HoldTerrain=holdTerrain;TerrainDiagnostics.HoldPlants=holdPlants;scatterDirty=true;VerifyGroundProofScene("after staged ground proof");}
    }
    IEnumerator PerformanceVerifyGroundRetirement(string output)
    {
        var key=tiles.Keys.Where(k=>k.Level==0&&!previousTerrain.ContainsKey(k)).OrderBy(k=>TerrainLod.DistanceSquared(k,motion.X,motion.Z)).First();
        var old=tiles[key];var baseline=new GroundProofState(this);
        bool wasWanted=wanted.TryGetValue(key,out int detail),oldRetirement=WorldGenPerformance.StagedTerrainRetirement;
        int slices=0;WorldGenPerformance.StagedTerrainRetirement=true;
        try
        {
            tiles.Remove(key);residentRevision++;scatterGroundChanges.Clear();scatterGroundChanges.Add(key);
            foreach(var chunk in scatterChunks.Values)
            {
                double x0=key.X*key.SizeM-originX,z0=key.Z*key.SizeM-originZ;var bounds=chunk.AllBounds;
                if(bounds.max.x>=x0&&bounds.min.x<=x0+key.SizeM&&bounds.max.z>=z0&&bounds.min.z<=z0+key.SizeM)ProjectScatterGround(chunk);
            }
            ProjectForestGround();var expected=new GroundProofState(this);
            tiles[key]=old;residentRevision++;baseline.Restore();scatterGroundChanges.Clear();wanted.Remove(key);
            if(!CanRetireTransition(key)||!StageGroundRetirement(key,old))throw new InvalidOperationException("Retirement bypassed staged root preparation");
            // Returning to the same tile cancels removal without destroying it.
            wanted[key]=old.Segments;AdvanceGroundPublication();
            if(GroundPublicationPending||!ReferenceEquals(tiles[key],old)||!old.Root.activeSelf)throw new InvalidOperationException("Cancelled retirement removed wanted ground");
            baseline.Check();wanted.Remove(key);
            if(!StageGroundRetirement(key,old))throw new InvalidOperationException("Retirement could not restart after cancellation");
            while(GroundPublicationPending)
            {
                if(!ReferenceEquals(tiles[key],old)||!old.Root.activeSelf)throw new InvalidOperationException("Retiring ground disappeared before its root corrections were prepared");
                baseline.Check();AdvanceGroundPublication();slices++;if(slices>1000)throw new InvalidOperationException("Retirement preparation did not terminate");
                if(GroundPublicationPending)yield return null;
            }
            if(tiles.ContainsKey(key)||old.Root.activeSelf)throw new InvalidOperationException("Prepared retirement was not committed");
            int checkedRoots=expected.Check("actual retirement key="+key.X+","+key.Z+"/L"+key.Level,baseline);
            if(!TerrainProducts.Take(new TerrainProductKey(key,old.Segments,old.Edges,false),out var cached)||!ReferenceEquals(cached,old))throw new InvalidOperationException("Retired ground did not remain available in the bounded terrain cache");
            File.WriteAllText(Path.Combine(output,"staged-ground-retirement.txt"),"PASS actual cancellation/restart/preparation/removal/cache, "+slices+" bounded steps, "+checkedRoots+" exact final root/level/bounds comparisons; visible old terrain and roots retained until atomic removal.\n");
        }
        finally
        {
            if(GroundPublicationPending)CancelGroundPublication();
            ReclaimGroundProofTile(key,old);
            tiles[key]=old;residentRevision++;old.Root.SetActive(true);
            if(wasWanted)wanted[key]=detail;else wanted.Remove(key);
            baseline.Restore();scatterGroundChanges.Clear();coverageDirty=true;WorldGenPerformance.StagedTerrainRetirement=oldRetirement;
            VerifyGroundProofScene("after retirement proof cleanup");
        }
    }
    public IEnumerator PerformanceVerifyCachedGroundPublication(string output)
    {
        var key=tiles.Keys.Where(k=>k.Level==0&&!previousTerrain.ContainsKey(k)).OrderBy(k=>TerrainLod.DistanceSquared(k,motion.X,motion.Z)).First();
        var old=tiles[key];var baseline=new GroundProofState(this);float fadeIn=old.FadeIn,fadeOut=old.FadeOut;
        var root=UnityEngine.Object.Instantiate(old.Root,terrainRoot.transform);root.name="Cached ground publication proof";root.SetActive(false);
        foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            filter.sharedMesh=UnityEngine.Object.Instantiate(filter.sharedMesh);
            if(filter.gameObject.name!="Land and seabed")continue;
            var vertices=filter.sharedMesh.vertices;for(int i=0;i<vertices.Length;i++)vertices[i].y+=.25f;
            filter.sharedMesh.vertices=vertices;filter.sharedMesh.RecalculateBounds();
        }
        var heights=(float[])old.Heights.Clone();for(int i=0;i<heights.Length;i++)heights[i]+=.25f;
        var product=new Tile{Root=root,Heights=heights,Segments=old.Segments,QuadDiagonals=old.QuadDiagonals,Edges=old.Edges,BufferBytes=old.BufferBytes};
        bool selected=false;int slices=0;
        try
        {
            // Obtain the literal result before exercising the actual cache API.
            tiles[key]=product;residentRevision++;scatterGroundChanges.Add(key,old,product);
            foreach(var chunk in scatterChunks.Values)
            {
                double x0=key.X*key.SizeM-originX,z0=key.Z*key.SizeM-originZ;var bounds=chunk.AllBounds;
                if(bounds.max.x>=x0&&bounds.min.x<=x0+key.SizeM&&bounds.max.z>=z0&&bounds.min.z<=z0+key.SizeM)ProjectScatterGround(chunk);
            }
            ProjectForestGround();var expected=new GroundProofState(this);
            tiles[key]=old;residentRevision++;baseline.Restore();scatterGroundChanges.Clear();
            TerrainProducts.Put(new TerrainProductKey(key,product.Segments,product.Edges),product,product.BufferBytes);
            installationsThisFrame=0;frameUploadMs=0;
            if(!RestoreTerrain(key,product.Segments,product.Edges)||!GroundPublicationPending)throw new InvalidOperationException("Cached tile bypassed staged root preparation");
            selected=true;
            while(GroundPublicationPending)
            {
                if(!ReferenceEquals(tiles[key],old)||product.Root.activeSelf)throw new InvalidOperationException("Cached terrain became visible before its roots were ready");
                baseline.Check();AdvanceGroundPublication();slices++;if(slices>1000)throw new InvalidOperationException("Cached root publication did not terminate");
                if(GroundPublicationPending)yield return null;
            }
            if(!ReferenceEquals(tiles[key],product)||!product.Root.activeSelf)throw new InvalidOperationException("Prepared cached terrain was not published");
            int checkedRoots=expected.Check("actual cache restore key="+key.X+","+key.Z+"/L"+key.Level,baseline);
            File.WriteAllText(Path.Combine(output,"cached-ground-publication.txt"),"PASS actual cache take/preparation/publication, "+slices+" bounded steps, "+checkedRoots+" exact final root/level/bounds comparisons; old ground and roots retained until commit, cloned land mesh raised with the height grid.\n");
        }
        finally
        {
            bool cancelled=GroundPublicationPending;if(cancelled)CancelGroundPublication();
            ReclaimGroundProofTile(key,old);
            tiles[key]=old;residentRevision++;previousTerrain.Remove(key);old.FadeIn=fadeIn;old.FadeOut=fadeOut;old.Root.SetActive(true);
            baseline.Restore();scatterGroundChanges.Clear();coverageDirty=true;
            if(!cancelled&&selected&&product.Root!=null)DestroyTile(product);
            else if(!selected&&product.Root!=null&&!TerrainProducts.Contains(new TerrainProductKey(key,product.Segments,product.Edges)))DestroyTile(product);
            VerifyGroundProofScene("after cache proof cleanup");
        }
    }
}
