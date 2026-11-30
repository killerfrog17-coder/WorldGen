using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace WorldGen.Core
{
    public static partial class CampBlueprints
    {
        // Geometry is independent of supplied goods/work/weathering. Keep the
        // private query copy weakly owned by its plan; public Components still
        // returns a fresh, caller-owned list. Compare every shape input, including
        // in-place floor edits, rather than trusting a construction revision.
        sealed class QueryGeometry
        {
            public int Version,BuildingEra;public CampDesign Design;public CampCover Cover;public CampStore Store;
            public CampWall Wall;public bool FlatRoof,RoofEntry,GateOpen,CivicHall,RulingHouseHall;
            public double Width,Depth,Height;public double[] Floor,EntranceGround;public List<CampComponent> Parts;public BuildingFootprint Footprint;public int DoorEdge;public bool StoneFootings;
            static bool Same(double[] a,double[] b)
            {if(a==null||b==null)return a==b;if(a.Length!=b.Length)return false;for(int i=0;i<a.Length;i++)if(!a[i].Equals(b[i]))return false;return true;}
            public bool Matches(CampBlueprint p)
            {
                if(Parts==null||Version!=p.Version||BuildingEra!=p.BuildingEra||CivicHall!=p.CivicHall||RulingHouseHall!=p.RulingHouseHall||Design!=p.Design||Cover!=p.Cover||Store!=p.Store||Wall!=p.Wall||FlatRoof!=p.FlatRoof||RoofEntry!=p.RoofEntry||GateOpen!=p.GateOpen||StoneFootings!=p.StoneFootings||!Width.Equals(p.WidthM)||!Depth.Equals(p.DepthM)||!Height.Equals(p.ScreenHeightM))return false;
                if(DoorEdge!=p.DoorEdge||(Footprint==null)!=(p.Footprint==null))return false;
                if(Footprint!=null){if(Footprint.Vertices.Length!=p.Footprint.Vertices.Length)return false;for(int i=0;i<Footprint.Vertices.Length;i++)if(!Footprint.Vertices[i].Equals(p.Footprint.Vertices[i]))return false;}
                return Same(Floor,p.FloorHeights)&&Same(EntranceGround,p.EntranceGroundHeights);
            }
        }
        static readonly ConditionalWeakTable<CampBlueprint,QueryGeometry> queryGeometry=new ConditionalWeakTable<CampBlueprint,QueryGeometry>();
        static readonly ConditionalWeakTable<CampBlueprint,QueryGeometry>.CreateValueCallback createQueryGeometry=_=>new QueryGeometry();
        // Shared definitions follow every shape input, independently of work
        // and supplied materials. Callers must not modify these components.
        public static IReadOnlyList<CampComponent> ComponentDefinitions(CampBlueprint p)=>QueryComponents(p);
        static List<CampComponent> QueryComponents(CampBlueprint p)
        {
            var cached=queryGeometry.GetValue(p,createQueryGeometry);
            lock(cached)
            {
                if(!cached.Matches(p))
                {
                    cached.Parts=Components(p);cached.Version=p.Version;cached.BuildingEra=p.BuildingEra;cached.CivicHall=p.CivicHall;cached.RulingHouseHall=p.RulingHouseHall;cached.Design=p.Design;cached.Cover=p.Cover;cached.Store=p.Store;
                    cached.Wall=p.Wall;cached.FlatRoof=p.FlatRoof;cached.RoofEntry=p.RoofEntry;cached.GateOpen=p.GateOpen;
                    cached.Width=p.WidthM;cached.Depth=p.DepthM;cached.Height=p.ScreenHeightM;cached.Floor=p.FloorHeights==null?null:(double[])p.FloorHeights.Clone();
                    cached.EntranceGround=p.EntranceGroundHeights==null?null:(double[])p.EntranceGroundHeights.Clone();
                    cached.Footprint=p.Footprint?.Copy();cached.DoorEdge=p.DoorEdge;
                    cached.StoneFootings=p.StoneFootings;
                }
                return cached.Parts;
            }
        }
    }
}
