using System;
using System.Collections.Generic;

namespace WorldGen.Core
{
    public sealed partial class Prehistory
    {
        // A permutation of potential polygon addresses, not a list of villages.
        // A growing population admits a longer prefix without moving any home.
        // The inverse lets a local query find its admitted ordinals directly.
        readonly struct SettledAddressOrder
        {
            readonly long count,a,b,inverse;
            public SettledAddressOrder(int seed,int cohort,int count)
            {
                this.count=Math.Max(1,count);
                long candidate=1+Rng.Mix(unchecked((uint)seed^(uint)cohort*104729u))%this.count;
                long Gcd(long x,long y){while(y!=0){long r=x%y;x=y;y=r;}return x;}
                while(Gcd(candidate,this.count)!=1)candidate=candidate%this.count+1;
                a=candidate;b=Rng.Mix(unchecked((uint)seed^(uint)cohort*7919u^0x5267ac31u))%this.count;
                long r0=this.count,r1=a,t0=0,t1=1;
                while(r1!=0){long q=r0/r1,r=r0-q*r1,t=t0-q*t1;r0=r1;r1=r;t0=t1;t1=t;}
                inverse=(t0%this.count+this.count)%this.count;
            }
            public int Address(int ordinal)=>(int)((a*ordinal+b)%count);
            public int Ordinal(int address)=>(int)((inverse*((address-b+count)%count))%count);
        }
        (V position,int cell) SettledHomeAt(ForagerState f,ForagerCohort c,int ordinal)
        {
            var geometry=ForagerGeometry.GetValue(f.Districts,_=>new ForagerGeometryIndex(World,f));
            var d=f.Districts[c.District];var order=new SettledAddressOrder(World.Recipe.Seed,c.Id,geometry.VillageHomeSlots[d.Id]);
            int address=order.Address(ordinal);var prefix=geometry.HomePrefix[d.Id];var cells=geometry.HomeCells[d.Id];int lo=0,hi=cells.Length;
            while(lo+1<hi){int middle=(lo+hi)/2;if(prefix[middle]<=address)lo=middle;else hi=middle;}
            int cell=cells[lo];return(SettledAddressPoint(geometry,c.Id,cell,address-prefix[lo]),cell);
        }
        V SettledAddressPoint(ForagerGeometryIndex geometry,int cohort,int cell,int slot)
        {
            var home=SettledHomeGround(World,cell);var outline=SettledHomeIsland(World,cell)?.Outline;
            int fans=outline?.Length??geometry.FanOffsets[cell+1]-geometry.FanOffsets[cell];double area=0;
            for(int i=0;i<fans;i++){var triangle=SettledFan(geometry,cell,outline,i);area+=SettledFanArea(home.center,triangle.a,triangle.b);}
            int key=unchecked(cohort*104729+cell*193);double Frac(double value)=>value-Math.Floor(value);
            // A seeded low-discrepancy sequence covers the entire polygon, not
            // circles around cell centres. It has neither rejection history nor
            // per-cell population counts that must be rebuilt as time passes.
            double choice=Frac((slot+.5)*.7548776662466927+Rng.Value(World.Recipe.Seed,"settled-address-u",key))*area;
            double v=Frac((slot+.5)*.5698402909980532+Rng.Value(World.Recipe.Seed,"settled-address-v",key));
            (V a,V b) selected=default;double selectedArea=0;
            for(int i=0;i<fans;i++)
            {selected=SettledFan(geometry,cell,outline,i);selectedArea=SettledFanArea(home.center,selected.a,selected.b);if(choice<=selectedArea||i==fans-1)break;choice-=selectedArea;}
            double u=Math.Sqrt(D.Clamp(choice/Math.Max(1e-30,selectedArea)));
            return(home.center*(1-u)+selected.a*(u*(1-v))+selected.b*(u*v)).Unit;
        }
        IEnumerable<(V position,int cell,int ordinal)> SettledHomesNear(ForagerState f,ForagerCohort c,int count,V point,double radiusKm)
        {
            var geometry=ForagerGeometry.GetValue(f.Districts,_=>new ForagerGeometryIndex(World,f));var d=f.Districts[c.District];
            var order=new SettledAddressOrder(World.Recipe.Seed,c.Id,geometry.VillageHomeSlots[d.Id]);
            foreach(int cell in d.Cells)
            {
                var home=SettledHomeGround(World,cell);
                if(World.Recipe.RadiusKm*ForagerSpatialAngle(point,home.center)>radiusKm+geometry.HomeBoundsKm[cell])continue;
                for(int slot=0;slot<geometry.HomeCapacity[cell];slot++)
                {
                    int ordinal=order.Ordinal(geometry.HomeStart[cell]+slot);if(ordinal>=count)continue;
                    var position=SettledAddressPoint(geometry,c.Id,cell,slot);
                    if(World.Recipe.RadiusKm*ForagerSpatialAngle(position,point)<=radiusKm)yield return(position,cell,ordinal);
                }
            }
        }
    }
}
