using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
namespace WorldGen.Core
{
    public sealed partial class Prehistory
    {
        // Query caches belong to an immutable published ledger. A new gameplay
        // snapshot gets its own index; no index is serialized or hashed. Avoid
        // scanning every retired population on each local NPC/atlas query.
        sealed class ForagerResidentIndex
        {
            public readonly ForagerCohort[][] Districts;
            public readonly double[] CampBoundsKm;
            public readonly Dictionary<int,ForagerExchange[]> Contacts;
            public ForagerResidentIndex(World world,ForagerState f)
            {
                CampBoundsKm=ForagerGeometry.GetValue(f.Districts,_=>new ForagerGeometryIndex(world,f)).CampBoundsKm;
                var lists=new List<ForagerCohort>[f.Districts.Length];
                foreach(var c in f.Cohorts)if(c.Population>=1)
                {var list=lists[c.District]??(lists[c.District]=new List<ForagerCohort>());list.Add(c);}
                Districts=lists.Select(list=>list?.ToArray()??Array.Empty<ForagerCohort>()).ToArray();
                var contacts=new Dictionary<int,List<ForagerExchange>>();
                void Add(int id,ForagerExchange exchange)
                {if(!contacts.TryGetValue(id,out var list))contacts[id]=list=new List<ForagerExchange>();list.Add(exchange);}
                foreach(var exchange in f.Exchanges){Add(exchange.A,exchange);Add(exchange.B,exchange);}
                Contacts=contacts.ToDictionary(p=>p.Key,p=>p.Value.ToArray());
            }
        }
        sealed class ForagerGeometryIndex
        {
            public readonly double[] CampBoundsKm;
            public readonly int[] VillageHomeSlots,FanOffsets,FanEdges;
            public ForagerGeometryIndex(World world,ForagerState f)
            {
                var surface=world.Surface;FanOffsets=new int[surface.Cells.Length+1];
                foreach(var edge in surface.Edges){FanOffsets[edge.A+1]++;FanOffsets[edge.B+1]++;}
                for(int i=1;i<FanOffsets.Length;i++)FanOffsets[i]+=FanOffsets[i-1];
                FanEdges=new int[FanOffsets[FanOffsets.Length-1]];var cursor=(int[])FanOffsets.Clone();
                for(int i=0;i<surface.Edges.Length;i++){var edge=surface.Edges[i];FanEdges[cursor[edge.A]++]=i;FanEdges[cursor[edge.B]++]=i;}
                CampBoundsKm=new double[f.Districts.Length];VillageHomeSlots=new int[f.Districts.Length];
                foreach(var d in f.Districts)foreach(int cell in d.Cells)
                {
                    var ground=world.Surface.Cells[cell];var home=SettledHomeGround(world,cell);double homeRadius=home.radius;
                    VillageHomeSlots[d.Id]+=SettledHomeCapacity(homeRadius);
                    CampBoundsKm[d.Id]=Math.Max(CampBoundsKm[d.Id],world.Recipe.RadiusKm*ForagerSpatialAngle(d.Center,home.center)+homeRadius+8.05);
                    // Mobile camps still use their existing whole-cell home range.
                    double mobileRadius=Math.Min(ground.DistanceM.Length>0?ground.DistanceM.Min()/1000d*.35:5,Math.Max(1,Math.Sqrt(ground.AreaM2/1e6/Math.PI)*.7));
                    CampBoundsKm[d.Id]=Math.Max(CampBoundsKm[d.Id],world.Recipe.RadiusKm*ForagerSpatialAngle(d.Center,ground.Position)+mobileRadius+8.05);
                    for(int i=FanOffsets[cell];i<FanOffsets[cell+1];i++)
                    {
                        var edge=surface.Edges[FanEdges[i]];
                        double reach=Math.Max(ForagerSpatialAngle(d.Center,surface.Corners[edge.TriangleA]),ForagerSpatialAngle(d.Center,surface.Corners[edge.TriangleB]));
                        CampBoundsKm[d.Id]=Math.Max(CampBoundsKm[d.Id],world.Recipe.RadiusKm*reach+8.05);
                    }
                }
            }
        }
        static readonly ConditionalWeakTable<ForagerDistrict[],ForagerGeometryIndex> ForagerGeometry=new ConditionalWeakTable<ForagerDistrict[],ForagerGeometryIndex>();
        static readonly ConditionalWeakTable<ForagerState,ForagerResidentIndex> ForagerResidents=new ConditionalWeakTable<ForagerState,ForagerResidentIndex>();
        static ForagerCohort ForagerResident(ForagerState f,int id)
        {
            if(id>=0&&id<f.Cohorts.Length&&f.Cohorts[id].Id==id)return f.Cohorts[id];
            return f.Cohorts.FirstOrDefault(c=>c.Id==id);
        }
        public ForagerCohort ForagerProjectedCohort(PrehistoryState state,int cohortId)
            =>Foraging(state)?ForagerAdoption.Project(state.Foragers,ForagerResident(state.Foragers,cohortId)):null;
        public static double SettledCommunityTarget(int seed,ForagerDistrict d,ForagerCohort c,ForagerCulture culture)
        {
            double crops=0;foreach(double fit in d.CropSuitability)crops=Math.Max(crops,fit);
            double managed=Math.Max(ForagerProduction.Use(c,ForagerDevelopment.Cultivation)*D.Clamp(crops*2.5),
                ForagerProduction.Use(c,ForagerDevelopment.HerdManagement)*ForagerProduction.Use(c,ForagerDevelopment.BreedingStock)*D.Clamp(d.HerdOpportunity*2));
            double support=.5*D.Clamp(d.Productivity/900d)+.25*D.Clamp(c.FoodSecurity)+.25*managed;
            double tradition=Rng.Value(seed,"settled-community-size",c.Id);
            var stage=ForagerDevelopment.Classify(c);
            // Residence was admitted from actual farm calories and reliable
            // stored food. Do not demand high wild-forager biomass or multiply
            // farming opportunity into another .45 threshold here: productive
            // irrigated/dryland farming centres need neither.
            if(culture.Residence==ForagerResidence.SettledVillage&&stage>=ForagerDevelopmentStage.BronzeAge&&managed>.1&&c.FoodSecurity>.7&&c.Connectivity>.15)
                return (stage==ForagerDevelopmentStage.Medieval?12000:stage==ForagerDevelopmentStage.IronAge?6000:2500)*(.75+.5*tradition)*(.65+.35*support);
            double typical=D.Clamp((35+165*managed*support+25*c.Connectivity*culture.ChildcareCooperation)*(.8+.4*tradition),35,250);
            if(managed>.55&&support>.65&&c.Connectivity>.3&&Rng.Value(seed,"settled-major-community",c.Id)>.965)typical=300+50*tradition;
            return typical;
        }
        public static int SettledCommunityCount(double population,double target)
        {
            int people=(int)Math.Min(int.MaxValue,Math.Max(0,Math.Floor(population)));
            if(people<12)return 0;
            if(target>600)
            {
                int major=people>=2000?Math.Max(1,(int)Math.Round(people*.2/target)):0;
                return major+Math.Max(1,(int)Math.Round((people-(major>0?(int)Math.Floor(people*.2):0))/150d));
            }
            int maximum=target>250?600:250;
            return Math.Max((people+maximum-1)/maximum,Math.Min(Math.Max(1,people/35),Math.Max(1,(int)Math.Round(people/target))));
        }
        static int SettledMajorCount(double population,int count,double target)
            =>target>600&&population>=2000&&count>1?Math.Min(Math.Max(1,count/4),Math.Max(1,(int)Math.Round(population*.2/target))):0;
        public static int SettledCommunityPeople(int seed,int cohort,double population,int count,int ordinal,double target=0)
        {
            if(count<=0||ordinal<0||ordinal>=count)return 0;
            int people=(int)Math.Min(int.MaxValue,Math.Max(0,Math.Floor(population)));
            int major=SettledMajorCount(population,count,target);
            if(major>0)
            {
                // A finite urban share is concentrated into major centres;
                // the remaining population still lives in rural communities.
                double share=.12+.08*Rng.Value(seed,"settled-urban-share",cohort);
                int urban=(int)Math.Floor(people*share),localCount=ordinal<major?major:count-major,at=ordinal<major?ordinal:ordinal-major,total=ordinal<major?urban:people-urban;
                long UrbanBoundary(int i)=>i==localCount?total:(long)total*i/localCount;
                return (int)(UrbanBoundary(at+1)-UrbanBoundary(at));
            }
            double mean=people/(double)count;
            double maximum=mean>250?600:250;
            double amplitude=Math.Max(0,Math.Min(mean*.35,Math.Min((mean-35)*.49,(maximum-mean)*.49)));
            int Boundary(int i)=>i==0?0:i==count?people:(int)Math.Floor(mean*i+amplitude*(Rng.Value(seed,"settled-household-boundary",unchecked(cohort*104729+i*7919))*2-1));
            // Jitter cumulative boundaries, not independent population draws:
            // adjacent communities partition one finite regional population.
            return Math.Max(0,Boundary(ordinal+1)-Boundary(ordinal));
        }
        static int SettledHomeCapacity(double radiusKm)=>Math.Max(1,(int)Math.Floor(radiusKm*radiusKm/9)+1);
        static SmallIsland SettledHomeIsland(World world,int cell)
        {
            var islands=world.Hydrology.OceanConnected[cell]?SubcellGeography.Find(world,cell):null;
            return islands==null?null:world.Subcells.Islands.Skip(islands.FirstIsland).Take(islands.IslandCount).OrderByDescending(x=>x.AreaM2).ThenBy(x=>x.Id).First();
        }
        static (V center,double radius) SettledHomeGround(World world,int cell)
        {
            var ground=world.Surface.Cells[cell];double clearance=ground.DistanceM.Length>0?ground.DistanceM.Min()/1000d*.35:5;
            double radius=Math.Min(clearance,Math.Max(1,Math.Sqrt(ground.AreaM2/1e6/Math.PI)*.7));V center=ground.Position;
            // An island district occupies real saved islands, not its ocean cell centre.
            var island=SettledHomeIsland(world,cell);
            if(island!=null)
            {
                center=island.Center;
                radius=Math.Min(radius,island.Outline.Min(p=>ForagerSpatialAngle(center,p))*world.Recipe.RadiusKm*.6);
            }
            return(center,radius);
        }
        static double SettledFanArea(V center,V a,V b)
        {
            double ax=a.X-center.X,ay=a.Y-center.Y,az=a.Z-center.Z,bx=b.X-center.X,by=b.Y-center.Y,bz=b.Z-center.Z;
            double x=ay*bz-az*by,y=az*bx-ax*bz,z=ax*by-ay*bx;
            return Math.Sqrt(x*x+y*y+z*z);
        }
        (V a,V b) SettledFan(ForagerGeometryIndex geometry,int cell,V[] outline,int index)
        {
            if(outline!=null)return(outline[index],outline[(index+1)%outline.Length]);
            var edge=World.Surface.Edges[geometry.FanEdges[geometry.FanOffsets[cell]+index]];
            return(World.Surface.Corners[edge.TriangleA],World.Surface.Corners[edge.TriangleB]);
        }
        public static V SettledHomeOffset(int seed,int cohort,int cell,int slot)
        {
            double angle=slot*2.399963229728653+Rng.Value(seed,"settled-home-orientation",unchecked(cohort*104729+cell))*Math.PI*2;
            double distance=3*Math.Sqrt(slot);
            return new V(distance*Math.Cos(angle),0,distance*Math.Sin(angle));
        }
        // These are demographic candidates, not authoritative spawned NPCs.
        // A host retains people/camp edits once instantiated. Identifiers use
        // ancestry and birth cohorts, never request order, date or frame RNG.
        // Population-only admission never constructs local people or houses.
        public int ForagerCommunityPeople(PrehistoryState s,ForagerCohort c,int ordinal,int count=0)
        {
            if(count<=0)count=ForagerBandCount(s,c);if(count<=0||ordinal<0||ordinal>=count)return 0;
            double population=ForagerDemography.Present(s.Foragers,c);var culture=s.Foragers.Cultures[c.Culture];
            return culture.Residence==ForagerResidence.SettledVillage?SettledCommunityPeople(World.Recipe.Seed,c.Id,population,count,ordinal,SettledCommunityTarget(World.Recipe.Seed,s.Foragers.Districts[c.District],ForagerAdoption.Project(s.Foragers,c),culture)):
                Math.Max(12,(int)Math.Round(population/count));
        }
        public int ForagerBandCount(PrehistoryState s,ForagerCohort c)
        {
            double population=ForagerDemography.Present(s.Foragers,c);
            var d=s.Foragers.Districts[c.District];var culture=s.Foragers.Cultures[c.Culture];
            if(culture.Residence==ForagerResidence.SettledVillage)
            {
                var geometry=ForagerGeometry.GetValue(s.Foragers.Districts,_=>new ForagerGeometryIndex(World,s.Foragers));
                return Math.Min(geometry.VillageHomeSlots[d.Id],SettledCommunityCount(population,SettledCommunityTarget(World.Recipe.Seed,d,ForagerAdoption.Project(s.Foragers,c),culture)));
            }
            // Residential communities include children, not only the adults
            // counted in many ethnographic band-size tables. Productive,
            // dependable resource bases support larger co-resident camps.
            double typical=26+18*D.Clamp(d.Productivity/450d)+10*culture.GuestAccess;
            if(culture.Residence==ForagerResidence.AquaticResidence)typical+=14*D.Clamp(d.Coast+d.River);
            if(culture.Residence!=ForagerResidence.ResidentialMobility)
            {
                var projected=ForagerAdoption.Project(s.Foragers,c);
                var environment=ForagerEcology.At(World.Recipe.Seed,d,s.Foragers.Seconds/(double)SimulationTime.Year,World.ElevationM[d.Cell]);
                if(d.Id<s.Foragers.Biota.Length)environment=ForagerBiota.Apply(environment,s.Foragers.Biota[d.Id]);
                double support=D.Clamp((ForagerDevelopment.ResidencePotential(d,environment,projected)-.35)/.65);
                double localTradition=Rng.Value(World.Recipe.Seed,"resident-base-aggregation",c.Id);
                // A continuous, uncommon tail of larger co-resident bases.
                // Regional population and procedural ordinal identities remain
                // the same ledger; this only changes its household sampling.
                typical+=100*support*Math.Pow(localTradition,6);
            }
            typical*=.8+.4*Rng.Value(World.Recipe.Seed,"resident-band-size",c.Id);
            return population<12?0:Math.Max(1,(int)Math.Round(population/typical));
        }
        static long ForagerBandId(int cohort,int ordinal)=>((long)(cohort+1)<<32)|(uint)(ordinal+1);
        public sealed class SettlementSite
        {
            public long Band;public int Cohort,Ordinal,Cell,Population;public V Position;public string Name="";
        }
        string ForagerHomeName(ForagerState f,ForagerCohort c,int ordinal)
        {
            int key=unchecked(c.Id*104729+ordinal*7919);
            return f.Cultures[c.Culture].Name+" · "+LanguageGenerator.Capitalize(LanguageGenerator.WordWithRootSeed(f.Languages[c.Language].Sounds,"home",key).Text);
        }
        IEnumerable<(V position,int cell,int ordinal)> SettledHomes(ForagerState f,ForagerCohort c,int count)
        {
            var d=f.Districts[c.District];var cells=World.Surface.Cells;int seed=World.Recipe.Seed;
            var geometry=ForagerGeometry.GetValue(f.Districts,_=>new ForagerGeometryIndex(World,f));
            var candidates=new (int cell,V center,V[] outline,int capacity,double weight,double area)[d.Cells.Length];
            var queue=new SortedSet<(double time,int index,int slot)>();
            var used=new int[d.Cells.Length];var buckets=new Dictionary<(int x,int y,int z),List<V>>();
            double radiusKm=World.Recipe.RadiusKm,minChord=2*Math.Sin(3/(2*radiusKm)),minimumSquared=minChord*minChord;
            (int x,int y,int z) Bucket(V p)=>((int)Math.Floor(p.X*radiusKm/3),(int)Math.Floor(p.Y*radiusKm/3),(int)Math.Floor(p.Z*radiusKm/3));
            double Delay(int cell,int slot,double weight)=>-Math.Log(Math.Max(1e-12,Rng.Value(seed,"settled-home-arrival",unchecked(c.Id*104729+cell*193+slot*7919))))/weight;
            for(int i=0;i<d.Cells.Length;i++)
            {
                int at=d.Cells[i];var ground=cells[at];var home=SettledHomeGround(World,at);var h=World.Ecology.Habitat[at];
                int capacity=SettledHomeCapacity(home.radius);var outline=SettledHomeIsland(World,at)?.Outline;
                int fans=outline?.Length??geometry.FanOffsets[at+1]-geometry.FanOffsets[at];double fanArea=0;
                for(int fan=0;fan<fans;fan++){var triangle=SettledFan(geometry,at,outline,fan);fanArea+=SettledFanArea(home.center,triangle.a,triangle.b);}
                if(fanArea<=0)throw new InvalidOperationException("Permanent home cell has no usable polygon: "+at);
                double water=D.Clamp(h.AridityMilli/1000d+HistoricalRiverAccess(at)*8+(ground.Neighbors.Any(n=>World.Hydrology.OceanConnected[n])?.2:0));
                double suitable=(.15+.85*D.Clamp(h.ProductivityGCM2Year/800d))*(.25+.75*water)*(.3+.7*D.Clamp((h.GrowingDays+30)/270d))/(1+h.ReliefM/900d);
                if(h.Biome==Biome.Ice)suitable*=.03;
                double area=World.Hydrology.OceanConnected[at]?(SubcellGeography.Find(World,at)?.LargestIslandAreaM2??ground.AreaM2):ground.AreaM2*(1-World.Hydrology.LakeCoverageFraction[at]);
                double weight=Math.Max(1e-6,area/1e6*suitable);
                candidates[i]=(at,home.center,outline,capacity,weight,fanArea);queue.Add((Delay(at,0,weight),i,0));
            }
            // A seeded weighted arrival sequence visits suitable land by area,
            // independent of numeric cell order, date, or the requested count.
            // Sample the whole rendered cell polygon, including its boundary
            // neighbourhood. A cohort-local bucket also separates homes across
            // cell borders; there are no permanent empty discs between cells.
            for(int ordinal=0;ordinal<count;ordinal++)
            {
                bool placed=false;
                // Conservative capacities leave ample room. Exhaustion is an
                // explicit failure, never a tighter-spacing or lost-people fallback.
                for(int attempt=0;attempt<256&&queue.Count>0;attempt++)
                {
                    var next=queue.Min;queue.Remove(next);var at=candidates[next.index];
                    var rng=new Rng(seed,"settled-home-polygon",unchecked(c.Id*104729+at.cell*193+next.slot*7919));
                    double choice=rng.Unit()*at.area;int fans=at.outline?.Length??geometry.FanOffsets[at.cell+1]-geometry.FanOffsets[at.cell];
                    (V a,V b) triangle=default;
                    for(int fan=0;fan<fans;fan++){triangle=SettledFan(geometry,at.cell,at.outline,fan);choice-=SettledFanArea(at.center,triangle.a,triangle.b);if(choice<=0)break;}
                    double u=Math.Sqrt(rng.Unit()),v=rng.Unit();V point=(at.center*(1-u)+triangle.a*(u*(1-v))+triangle.b*(u*v)).Unit;
                    var bucket=Bucket(point);bool clear=true;
                    for(int x=-1;x<=1&&clear;x++)for(int y=-1;y<=1&&clear;y++)for(int z=-1;z<=1&&clear;z++)
                        if(buckets.TryGetValue((bucket.x+x,bucket.y+y,bucket.z+z),out var neighbours))foreach(var other in neighbours)
                        {double dx=point.X-other.X,dy=point.Y-other.Y,dz=point.Z-other.Z;if(dx*dx+dy*dy+dz*dz<minimumSquared){clear=false;break;}}
                    if(clear)
                    {
                        if(!buckets.TryGetValue(bucket,out var homes))buckets[bucket]=homes=new List<V>();homes.Add(point);used[next.index]++;placed=true;
                    }
                    if(used[next.index]<at.capacity)queue.Add((next.time+Delay(at.cell,next.slot+1,at.weight),next.index,next.slot+1));
                    if(placed){yield return(point,at.cell,ordinal);break;}
                }
                if(!placed)throw new InvalidOperationException("Unable to place separated permanent homes for cohort "+c.Id+" at ordinal "+ordinal+" after 256 candidates.");
            }
        }
        // Observer projection of permanent homes, not saved per-band history.
        // One ordered pass over home slots; no people, households or itineraries.
        public IEnumerable<SettlementSite> ForagerSettlementSites(PrehistoryState s)
        {
            if(!Foraging(s))yield break;var f=s.Foragers;
            foreach(var source in f.Cohorts)
            {
                if(source.Population<1||f.Cultures[source.Culture].Residence!=ForagerResidence.SettledVillage)continue;
                var c=ForagerAdoption.Project(f,source);int count=ForagerBandCount(s,c);double population=ForagerDemography.Present(f,c);
                foreach(var home in SettledHomes(f,c,count))
                    yield return new SettlementSite{Band=ForagerBandId(c.Id,home.ordinal),Cohort=c.Id,Ordinal=home.ordinal,Cell=home.cell,Position=home.position,
                        Population=SettledCommunityPeople(World.Recipe.Seed,c.Id,population,count,home.ordinal,SettledCommunityTarget(World.Recipe.Seed,f.Districts[c.District],c,f.Cultures[c.Culture])),Name=ForagerHomeName(f,c,home.ordinal)};
            }
        }
        // Quantized V.Dot plus acos has a ~200m numerical floor at Earth
        // radius, even for the same point. Use raw atan2 for local admission;
        // historical migration/contact arithmetic deliberately stays unchanged.
        static double ForagerSpatialAngle(V a,V b)
        {
            double x=a.Y*b.Z-a.Z*b.Y,y=a.Z*b.X-a.X*b.Z,z=a.X*b.Y-a.Y*b.X;
            return Math.Atan2(Math.Sqrt(x*x+y*y+z*z),a.X*b.X+a.Y*b.Y+a.Z*b.Z);
        }
        static long PersonId(long band,int household,int birthYear,int role)
        {
            uint a=Rng.Mix((uint)band^unchecked((uint)birthYear*104729u)^(uint)household*193u^(uint)role*7919u);
            uint b=Rng.Mix((uint)(band>>32)^a^0x6b7143u);return ((long)(b&0x7fffffffu)<<32)|a;
        }
        V ForagerOffset(V center,double km,double bearing)
        {
            V east=V.Cross(new V(0,0,1),center).Unit;if(east.Length<.1)east=new V(0,1,0);
            V north=V.Cross(center,east).Unit;double angle=km/World.Recipe.RadiusKm;
            return (center*Math.Cos(angle)+(east*Math.Cos(bearing)+north*Math.Sin(bearing))*Math.Sin(angle)).Unit;
        }
        (V position,int cell) ForagerBandHome(ForagerState f,ForagerCohort c,int ordinal)
        {
            var d=f.Districts[c.District];var cells=World.Surface.Cells;int key=unchecked(c.Id*104729+ordinal*7919);
            if(f.Cultures[c.Culture].Residence==ForagerResidence.SettledVillage)
            {
                var home=SettledHomes(f,c,ordinal+1).Last();return(home.position,home.cell);
            }
            // A fixed spiral of potential homes expands from the entry place.
            // New ordinal bands reach farther; changing population/frontier
            // never reindexes an existing band's home onto another source cell.
            double spacing=6+20/(1+d.Productivity/150d),bearing=ordinal*2.399963229728653+Rng.Value(World.Recipe.Seed,"community-home-bearing",c.Id)*Math.PI*2;
            V proposed=ForagerOffset(cells[c.HomeCell].Position,spacing*Math.Sqrt(ordinal),bearing);
            int cell=d.Cells[0];double bestDot=V.Dot(proposed,cells[cell].Position);
            for(int index=1;index<d.Cells.Length;index++){int candidate=d.Cells[index];double dot=V.Dot(proposed,cells[candidate].Position);if(dot>bestDot){bestDot=dot;cell=candidate;}}
            double clearance=cells[cell].DistanceM.Length>0?cells[cell].DistanceM.Min()/1000.0*.35:5;
            double radius=Math.Min(clearance,Math.Max(1,Math.Sqrt(cells[cell].AreaM2/1e6/Math.PI)*.7));
            double distance=Math.Sqrt(Rng.Value(World.Recipe.Seed,"band-home-radius",key))*radius;
            double angle=Rng.Value(World.Recipe.Seed,"band-home-bearing",key)*Math.PI*2;
            return(ForagerOffset(cells[cell].Position,distance,angle),cell);
        }
        public ForagerBandSample ForagerBand(PrehistoryState s,int cohortId,int ordinal=0,IEnumerable<int> householdSlots=null)
        {
            if(!Foraging(s)||ordinal<0)return null;var f=s.Foragers;var c=ForagerResident(f,cohortId);
            if(c==null)return null;c=ForagerAdoption.Project(f,c);int count=ForagerBandCount(s,c);if(ordinal>=count)return null;
            var band=ForagerBandLayout(s,c,ordinal,count);band.PeopleIdentity=c.Identity;var d=f.Districts[c.District];double years=f.Seconds/(double)SimulationTime.Year;
            int key=unchecked(c.Id*104729+ordinal*7919);
            double speciesDraw=Rng.Value(World.Recipe.Seed,"regional-band-species",key),speciesCumulative=0;
            for(int k=0;k<f.Lineages.Length;k++){speciesCumulative+=f.SpeciesShare(c,k);if(speciesDraw<speciesCumulative){band.Lineage=k;break;}}
            band.Language=ForagerAffiliations.Pick(c.Speech,Rng.Value(World.Recipe.Seed,"band-minority-language",key));
            band.Belief=ForagerAffiliations.Pick(c.Traditions,Rng.Value(World.Recipe.Seed,"band-minority-belief",key));
            // Individual makers, rather than an average weak proficiency
            // assigned to everybody. Band availability follows actual residents.
            double tribalRank=Rng.Value(World.Recipe.Seed,"band-knowledge-rank",key);
            for(int k=0;k<band.Techniques.Length;k++)band.Techniques[k]=tribalRank<c.Knowledge[k];
            bool[] visited=new bool[band.Techniques.Length];bool Can(int k){if(visited[k])return band.Techniques[k];visited[k]=true;var t=ForagerTechnology.All[k];return band.Techniques[k]=band.Techniques[k]&&t.Prerequisites.All(Can)&&(t.AlternativePaths.Length==0||t.AlternativePaths.Any(path=>path.All(Can)));}
            for(int k=0;k<band.Techniques.Length;k++)Can(k);
            band.Members=ForagerHouseholds(f,c,band,years,key,householdSlots);
            var adults=band.Members.Where(p=>p.AgeYears>=18&&p.AgeYears<60).ToArray();
            if(band.People<=600&&adults.Length>0)for(int k=0;k<band.Techniques.Length;k++)if(band.Techniques[k]&&!band.Members.Any(p=>p.Skills[k]>=.35)){var teacher=adults[(int)(Rng.Value(World.Recipe.Seed,"band-specialist-"+k,key)*adults.Length)];teacher.Skills[k]=.7;teacher.Knowledge[k]=.9;}
            int homeCell=ForagerBandHome(f,c,ordinal).cell;
            var environment=ForagerEcology.At(World.Recipe.Seed,d,years,World.ElevationM[homeCell]);
            var production=ForagerEcology.Livelihood(d,environment,f.Lineages[c.Lineage],c,f.Cultures[c.Culture],f.Resources[d.Id],true);
            band.CultivationShare=production.CultivationShare;band.HerdingShare=production.HerdingShare;
            band.CropOpportunity=ForagerProduction.CropOpportunity(d,environment);band.HerdOpportunity=ForagerProduction.HerdOpportunity(d,environment);
            band.ClayOpportunity=d.Clay;band.NativeCopperOpportunity=d.NativeCopper;band.CopperOreOpportunity=d.CopperOre;
            band.RoutineTechniques=new bool[ForagerTechnology.Count];band.WinterTechniques=new bool[ForagerTechnology.Count];
            for(int k=0;k<band.Techniques.Length;k++)
            {
                // Knowing a maker does not imply routinely using every tool.
                // Group availability is distinct from individual skill prevalence.
                double rank=tribalRank;
                bool products=band.Techniques[k];
                band.RoutineTechniques[k]=products&&rank<c.Use[k];
                bool winter=k==5||k==8||k==13||k==14||k==31||k==34||k==35||k==36;
                band.WinterTechniques[k]=winter?products&&rank<ForagerTechnology.WinterPractice(d,environment,c,k,f.Version==ForagerState.RegionalVersion):band.RoutineTechniques[k];
            }
            var residents=ForagerResidents.GetValue(f,value=>new ForagerResidentIndex(World,value));
            var contacts=residents.Contacts.TryGetValue(c.Id,out var nearby)?nearby:Array.Empty<ForagerExchange>();
            band.ContactBands=contacts.Where(e=>e.Strength>.005).OrderByDescending(e=>e.Strength).Take(8).Select(e=>e.A==c.Id?e.B:e.A).Select(other=>ForagerResident(f,other)).Where(other=>ForagerBandCount(s,other)>0).Select(other=>ForagerBandId(other.Id,(int)(Rng.Value(World.Recipe.Seed,"band-marriage-contact",key^other.Id)*ForagerBandCount(s,other)))).ToArray();
            return band;
        }
        // Spatial queries need current itineraries, not thousands of fully
        // generated households. This layout is shared with full band sampling.
        ForagerBandSample ForagerBandLayout(PrehistoryState s,ForagerCohort c,int ordinal,int count,(V position,int cell)? preparedHome=null)
        {
            var f=s.Foragers;var d=f.Districts[c.District];var culture=f.Cultures[c.Culture];double years=f.Seconds/(double)SimulationTime.Year;
            int key=unchecked(c.Id*104729+ordinal*7919);long id=ForagerBandId(c.Id,ordinal);var home=preparedHome??ForagerBandHome(f,c,ordinal);
            double population=ForagerDemography.Present(f,c);
            int people=culture.Residence==ForagerResidence.SettledVillage?SettledCommunityPeople(World.Recipe.Seed,c.Id,population,count,ordinal,SettledCommunityTarget(World.Recipe.Seed,d,c,culture)):Math.Max(12,(int)Math.Round(population/count));
            double range=Math.Sqrt(Math.Max(20,d.AreaKm2*c.Occupation/count)/Math.PI);
            double moveRank=Rng.Value(World.Recipe.Seed,"community-mobility",key);
            double moves=culture.Residence==ForagerResidence.AquaticResidence?2:culture.Residence==ForagerResidence.CollectorCamps?3+3*d.Seasonality[0]:culture.Residence==ForagerResidence.SeasonalBaseCamps?3+4*d.Seasonality[0]:
                (6+7*d.Seasonality[0]+6*(1-D.Clamp(c.FoodSecurity)))*(.55+1.15*moveRank);
            if(culture.Residence==ForagerResidence.ResidentialMobility&&d.MeanC>18&&d.Canopy>.55&&moveRank>.7)moves+=20*(moveRank-.7)/.3;
            moves=Math.Max(2,Math.Min(40,Math.Round(moves)));
            if(culture.Residence==ForagerResidence.SettledVillage)moves=0;
            var band=new ForagerBandSample{Id=id,Cohort=c.Id,District=d.Id,Lineage=c.Lineage,Culture=c.Culture,Language=c.Language,Belief=c.Belief,PeopleIdentity=c.Identity,Home=home.position,People=people,
                Name=ForagerHomeName(f,c,ordinal),
                HouseholdSlotCount=Math.Max(2,(int)Math.Ceiling(people/5d)),HomeRangeKm=range,MoveFrequencyPerYear=moves,
                Aggregation=D.Clamp(.2+.35*(d.Coast+d.River)+.25*c.Connectivity),FoodSecurity=c.FoodSecurity,Hospitality=culture.GuestAccess,Residence=culture.Residence,Techniques=new bool[ForagerTechnology.Count]};
            band.SeasonalCamps=ForagerSeasonalCamps(s,c,band,home.cell,key);
            int camps=band.SeasonalCamps.Length;double season=((years-59/365d+Rng.Value(World.Recipe.Seed,"camp-calendar-phase",c.Id)*.08)%1+1)%1*camps;int current=(int)season,next=(current+1)%camps;
            // Most time is spent at camp; movement takes actual travel days.
            // Crossing a season boundary interpolates the final days of travel.
            double travel=Math.Min(.8,DistanceKm(band.SeasonalCamps[current].Position,band.SeasonalCamps[next].Position)/18/(365d/camps));
            double fraction=season-current,t=travel>0?D.Clamp((fraction-(1-travel))/travel):0;
            band.Position=(band.SeasonalCamps[current].Position*(1-t)+band.SeasonalCamps[next].Position*t).Unit;
            return band;
        }
        ForagerCampSample[] ForagerSeasonalCamps(PrehistoryState state,ForagerCohort c,ForagerBandSample band,int homeCell,int key)
        {
            if(band.Residence==ForagerResidence.SettledVillage)return new[]{new ForagerCampSample{Id=PersonId(band.Id,0,0,47),Position=band.Home,Cell=homeCell,Purpose="Food-producing village with seasonal work trips",DurationDays=365,WaterAccess=state.Foragers.Districts[c.District].Water,FoodOpportunity=state.Foragers.Districts[c.District].Food[0]}};
            var f=state.Foragers;var dated=ForagerHabitat.For(World,state);
            var d=f.Districts[c.District];int count=Math.Max(2,Math.Min(40,(int)Math.Round(band.MoveFrequencyPerYear)));var result=new ForagerCampSample[count];
            for(int stop=0;stop<count;stop++)
            {
                int season=((int)Math.Floor((stop+.5)*4d/count)+(d.Center.Z<0?2:0))%4;
                int best=homeCell;double bestScore=double.NegativeInfinity;
                foreach(int cell in d.Cells)
                {
                    var local=dated?.Cell(cell);var h=local?.Habitat??World.Ecology.Habitat[cell];double distance=DistanceKm(band.Home,World.Surface.Cells[cell].Position);
                    if(local!=null&&local.IceCover>.6)continue;
                    if(distance>Math.Max(10,band.HomeRangeKm*1.4))continue;
                    double water=local?.WaterAccess??D.Clamp(h.AridityMilli/1000.0)+HistoricalRiverAccess(cell)*3;
                    double shelter=(local?.ForestCover??AnimalEcotypes.Canopy(h)/1000.0)-h.ReliefM/3000.0;
                    double score=.6*water+(season==3?.5*shelter:.25*h.ProductivityGCM2Year/800.0)-distance/Math.Max(10,band.HomeRangeKm)+.25*Rng.Value(World.Recipe.Seed,"camp-selection-"+stop,key^cell);
                    if(score>bestScore){bestScore=score;best=cell;}
                }
                var selectedHabitat=dated?.Cell(best);bool suitable=selectedHabitat==null||selectedHabitat.IceCover<=.6;
                var ground=World.Surface.Cells[best];double limit=ground.DistanceM.Length==0?2:ground.DistanceM.Min()/1000.0*.3;
                double radius=Math.Min(Math.Min(8,band.HomeRangeKm*.35),limit);
                V center=best==homeCell?band.Home:ground.Position;
                V position=ForagerOffset(center,radius*(.2+.8*Rng.Value(World.Recipe.Seed,"camp-radius-"+stop,key)),Rng.Value(World.Recipe.Seed,"camp-bearing-"+stop,key)*Math.PI*2);
                var environment=ForagerEcology.At(World.Recipe.Seed,d,f.Seconds/(double)SimulationTime.Year,World.ElevationM[best]);
                result[stop]=new ForagerCampSample{Id=PersonId(band.Id,stop,0,47),Position=position,Cell=best,Season=season,
                    Purpose=season==3?"Sheltered lean-season camp":season==1&&d.River+d.Coast>.6?"Seasonal fishing and gathering camp":season==2?"Harvest and social gathering camp":"Hunting and gathering camp",
                    DurationDays=365.0/Math.Max(2,band.MoveFrequencyPerYear),ClimateSuitable=suitable,WaterAccess=suitable?(selectedHabitat?.WaterAccess??environment.Water):0,Exposure=suitable?D.Clamp(d.Relief/1800.0+.4*(1-(selectedHabitat?.ForestCover??environment.Canopy))):1,FoodOpportunity=suitable?ForagerBiota.Apply(environment,f.Biota[d.Id]).Food.Sum()/5:0};
            }
            return result;
        }
        ForagerPersonSample[] ForagerHouseholds(ForagerState f,ForagerCohort c,ForagerBandSample band,double years,int key,IEnumerable<int> householdSlots)
        {
            var languageAccess=new Dictionary<int,double>();
            void LanguageAccess(int language,double value)
            {
                if(language==band.Language||value<=0)return;
                languageAccess.TryGetValue(language,out double before);languageAccess[language]=D.Clamp(before+value);
            }
            // Other resident households can supply a second home language;
            // external access follows actual saved contacts, not random colours
            // or every language anywhere in the district.
            foreach(var speech in c.Speech)LanguageAccess(speech.Id,.5*speech.Share);
            var residents=ForagerResidents.GetValue(f,value=>new ForagerResidentIndex(World,value));
            if(residents.Contacts.TryGetValue(c.Id,out var contacts))foreach(var contact in contacts)
            {
                var other=ForagerResident(f,contact.A==c.Id?contact.B:contact.A);if(other==null||other.Population<1)continue;
                foreach(var speech in other.Speech)LanguageAccess(speech.Id,contact.Bilingualism*(1-.75*contact.Hostility)*speech.Share);
            }
            var languageOpportunities=languageAccess.OrderBy(p=>p.Key).ToArray();
            var records=new Dictionary<long,ForagerPersonRecord>();var recordSlots=new Dictionary<long,int>();int activeFamily=0,now=(int)Math.Floor(years);int familyCount=band.HouseholdSlotCount;
            bool paged=band.People>600;
            if(paged&&householdSlots==null)householdSlots=Enumerable.Range(0,Math.Min(48,familyCount));
            ForagerPersonRecord Record(long id,int birth,bool female,long household,bool adultFounder=false,long mother=-1,long father=-1)
            {
                if(records.TryGetValue(id,out var existing))return existing;
                double born=birth+Rng.Value(World.Recipe.Seed,"individual-birthday",unchecked((int)id));
                var record=new ForagerPersonRecord{Id=id,Household=household,Female=female,Mother=mother,Father=father,BirthYear=born,DeathYear=born+ForagerLifeHistory.Lifetime(World.Recipe.Seed,id,adultFounder)};
                records[id]=record;recordSlots[id]=activeFamily;return record;
            }
            foreach(int family in householdSlots==null?Enumerable.Range(0,familyCount):householdSlots.Where(i=>i>=0&&i<familyCount).Distinct().OrderBy(i=>i))
            {
                activeFamily=family;
                int phase=(int)(Rng.Value(World.Recipe.Seed,"household-generation-phase",key^family*7919)*28);
                for(int generation=(now-phase-100)/28-1;generation<=(now-phase)/28;generation++)
                {
                    int motherBirth=generation*28+phase;long household=PersonId(band.Id,family,motherBirth,19);
                    int fatherBirth=motherBirth-2-(int)(Rng.Value(World.Recipe.Seed,"partner-age",key^family^motherBirth)*5);
                    long mother=PersonId(band.Id,family,motherBirth,0),father=PersonId(band.Id,family,fatherBirth,1);
                    var a=Record(mother,motherBirth,true,household,true);var b=Record(father,fatherBirth,false,household,true);
                    double union=a.BirthYear+18;
                    if(b.DeathYear<=union)continue;
                    if(years>=union){a.Partner=father;b.Partner=mother;}
                    int children=2+(int)(Rng.Value(World.Recipe.Seed,"household-births",key^family^motherBirth)*4);
                    for(int child=0;child<children;child++)
                    {
                        int birth=motherBirth+19+child*3;long id=PersonId(band.Id,family,birth,child+4);
                        double born=birth+Rng.Value(World.Recipe.Seed,"individual-birthday",unchecked((int)id));
                        if(born>=a.DeathYear||born-.75>=b.DeathYear)continue;
                        Record(id,birth,Rng.Value(World.Recipe.Seed,"child-sex",(int)id)>.5,household,false,mother,father);
                    }
                }
            }
            var alive=records.Values.Where(p=>p.BirthYear<=years&&p.DeathYear>years).ToArray();
            var eligible=alive.GroupBy(p=>p.Household).Where(g=>g.Any(p=>years-p.BirthYear>=18)).OrderBy(g=>Rng.Value(World.Recipe.Seed,"household-resident-rank",unchecked((int)g.Key^(int)(g.Key>>32))));
            var households=(paged?eligible.GroupBy(g=>recordSlots[g.First().Id]).Select(g=>g.First()):eligible.Take(familyCount)).ToArray();
            var selected=households.SelectMany(g=>g).ToList();
            // Children whose parents have died can live with another household;
            // never leave a generated camp consisting solely of orphan children.
            if(households.Length>0)
            {
                var orphaned=alive.GroupBy(p=>p.Household).Where(g=>!g.Any(p=>years-p.BirthYear>=18));
                foreach(var group in orphaned)
                {
                    var available=paged?households.Where(h=>recordSlots[h.First().Id]==recordSlots[group.First().Id]).ToArray():households;
                    if(available.Length==0)continue;
                    long guardian=available[(int)(Rng.Value(World.Recipe.Seed,"foster-household",(int)group.Key)*available.Length)].Key;
                    foreach(var child in group){child.Household=guardian;selected.Add(child);}
                }
            }
            var related=selected.SelectMany(p=>new[]{p.Id,p.Mother,p.Father,p.Partner}).Where(id=>id>=0).ToHashSet();
            band.FamilyRecords=records.Values.Where(p=>related.Contains(p.Id)).OrderBy(p=>p.Id).ToArray();
            return selected.OrderBy(p=>p.Household).ThenBy(p=>p.BirthYear).Select(Person).ToArray();
            ForagerPersonSample Person(ForagerPersonRecord record)
            {
                long id=record.Id;double age=years-record.BirthYear;
                var person=new ForagerPersonSample{Id=id,Household=record.Household,HouseholdSlot=recordSlots[id],Mother=record.Mother,Father=record.Father,Partner=age>=18?record.Partner:-1,Female=record.Female,AgeYears=age,BirthYear=record.BirthYear,DeathYear=record.DeathYear,
                    Name=LanguageGenerator.Capitalize(LanguageGenerator.WordWithRootSeed(f.Languages[band.Language].Sounds,"person",unchecked((int)id)).Text),
                    Role=age<5?"Young child":age<13?"Child and learner":age<19?"Apprentice forager":age>58?"Experienced elder":"Adult forager",Appearance=new double[8],Knowledge=new double[ForagerTechnology.Count],Skills=new double[ForagerTechnology.Count]};
                var languages=new List<ForagerLanguageKnowledge>{new ForagerLanguageKnowledge{Language=band.Language,Native=true,Fluency=D.Clamp((age-.7)/5)}};
                foreach(var opportunity in languageOpportunities)
                {
                    double maturity=D.Clamp((age-4)/12),rank=Rng.Value(World.Recipe.Seed,"household-contact-language-"+opportunity.Key,unchecked((int)record.Household^(int)(record.Household>>32)));
                    if(rank>=opportunity.Value*maturity)continue;
                    double fluency=maturity*(.65+.35*Rng.Value(World.Recipe.Seed,"individual-language-fluency-"+opportunity.Key,(int)id));
                    languages.Add(new ForagerLanguageKnowledge{Language=opportunity.Key,Fluency=fluency});
                }
                person.Languages=languages.ToArray();
                for(int k=0;k<8;k++)person.Appearance[k]=D.Clamp(c.Appearance[k]+(Rng.Value(World.Recipe.Seed,"household-appearance-"+k,(int)record.Household)-.5)*.12+(Rng.Value(World.Recipe.Seed,"individual-appearance-"+k,(int)id)-.5)*.08);
                person.Phenotype=HumanPhenotypes.Sample(World.Recipe.Seed,c,f.Lineages[band.Lineage],f.Peoples[c.Identity],record,records);
                person.Appearance=person.Phenotype.Traits.Take(8).ToArray();
                person.Grooming=HumanPhenotypes.Grooming(World.Recipe.Seed,f.Cultures[band.Culture],record,age,person.Appearance[3]);
                double apprenticeship=D.Clamp((age-5)/18);
                void Skilled(int technique,double proficiency)
                {
                    if(!band.Techniques[technique]||person.Skills[technique]>=proficiency)return;
                    person.Skills[technique]=proficiency;person.Knowledge[technique]=Math.Max(person.Knowledge[technique],proficiency);
                    var method=ForagerTechnology.All[technique];foreach(int prerequisite in method.Prerequisites)Skilled(prerequisite,proficiency);
                    if(method.AlternativePaths.Length>0)
                    {
                        var path=method.AlternativePaths.OrderByDescending(option=>option.Min(k=>c.Skill[k])).First();
                        foreach(int prerequisite in path)Skilled(prerequisite,proficiency);
                    }
                }
                for(int k=0;k<person.Skills.Length;k++)
                {
                    if(band.Techniques[k]&&Rng.Value(World.Recipe.Seed,"individual-familiarity-"+k,(int)id)<.8)person.Knowledge[k]=Math.Max(person.Knowledge[k],D.Clamp((age-2)/12)*(.65+.35*Rng.Value(World.Recipe.Seed,"individual-familiarity-depth-"+k,(int)id)));
                    if(Rng.Value(World.Recipe.Seed,"individual-trained-"+k,(int)id)<c.Skill[k]/Math.Max(.000001,c.Knowledge[k]))Skilled(k,apprenticeship*(.65+.35*Rng.Value(World.Recipe.Seed,"individual-skill-"+k,(int)id)));
                }
                return person;
            }
        }

        public ForagerBandSample[] ForagerBandsNear(PrehistoryState s,V position,double radiusKm,int maximum=32)
            =>FindForagerBandsNear(s,position,radiusKm,maximum,true,null);
        // Nearby-world streaming needs only group footprints. Households and
        // individual skill/name/kin records are materialized at a nearer tier.
        public ForagerBandSample[] ForagerBandFootprintsNear(PrehistoryState s,V position,double radiusKm,Func<long,bool> admit=null)
            =>FindForagerBandsNear(s,position,radiusKm,int.MaxValue,false,admit);
        ForagerBandSample[] FindForagerBandsNear(PrehistoryState s,V position,double radiusKm,int maximum,bool members,Func<long,bool> admit)
        {
            if(!Foraging(s)||radiusKm<0||maximum<1)return Array.Empty<ForagerBandSample>();var result=new List<(int cohort,int ordinal,double distance,ForagerBandSample layout)>();
            var index=ForagerResidents.GetValue(s.Foragers,f=>new ForagerResidentIndex(World,f));
            foreach(var d in s.Foragers.Districts)
            {
                if(World.Recipe.RadiusKm*ForagerSpatialAngle(position,d.Center)>radiusKm+index.CampBoundsKm[d.Id])continue;
                foreach(var c in index.Districts[d.Id])
                {
                    if(c.Population<12)continue;
                    int count=ForagerBandCount(s,c);
                    using(var homes=s.Foragers.Cultures[c.Culture].Residence==ForagerResidence.SettledVillage?SettledHomes(s.Foragers,c,count).GetEnumerator():null)
                    for(int ordinal=0;ordinal<count;ordinal++)
                    {
                        if(homes!=null)homes.MoveNext();
                        if(admit!=null&&!admit(ForagerBandId(c.Id,ordinal))&&ForagerCommunityPeople(s,c,ordinal,count)<=600)continue;
                        var home=homes!=null?(homes.Current.position,homes.Current.cell):ForagerBandHome(s.Foragers,c,ordinal);
                        double range=Math.Sqrt(Math.Max(20,d.AreaKm2*c.Occupation/count)/Math.PI);
                        if(World.Recipe.RadiusKm*ForagerSpatialAngle(position,home.position)>radiusKm+Math.Max(10,range*1.4)+8.05)continue;
                        var layout=ForagerBandLayout(s,ForagerAdoption.Project(s.Foragers,c),ordinal,count,home);double distance=World.Recipe.RadiusKm*ForagerSpatialAngle(position,layout.Position);
                        if(!members||distance<=radiusKm)result.Add((c.Id,ordinal,distance,layout));
                    }
                }
            }
            return result.OrderBy(x=>x.distance).ThenBy(x=>x.cohort).ThenBy(x=>x.ordinal).Take(maximum).Select(x=>
            {
                if(members)return ForagerBand(s,x.cohort,x.ordinal);
                var f=s.Foragers;var c=ForagerAdoption.Project(f,ForagerResident(f,x.cohort));var band=x.layout;int key=unchecked(c.Id*104729+x.ordinal*7919);
                double rank=Rng.Value(World.Recipe.Seed,"band-knowledge-rank",key),draw=Rng.Value(World.Recipe.Seed,"regional-band-species",key),cumulative=0;
                for(int k=0;k<f.Lineages.Length;k++){cumulative+=f.SpeciesShare(c,k);if(draw<cumulative){band.Lineage=k;break;}}
                band.Language=ForagerAffiliations.Pick(c.Speech,Rng.Value(World.Recipe.Seed,"band-minority-language",key));band.Belief=ForagerAffiliations.Pick(c.Traditions,Rng.Value(World.Recipe.Seed,"band-minority-belief",key));
                for(int k=0;k<band.Techniques.Length;k++)band.Techniques[k]=rank<c.Knowledge[k];
                bool[] visited=new bool[band.Techniques.Length];bool Can(int k){if(visited[k])return band.Techniques[k];visited[k]=true;var t=ForagerTechnology.All[k];return band.Techniques[k]=band.Techniques[k]&&t.Prerequisites.All(Can)&&(t.AlternativePaths.Length==0||t.AlternativePaths.Any(path=>path.All(Can)));}
                for(int k=0;k<band.Techniques.Length;k++)Can(k);
                return band;
            }).ToArray();
        }
    }
}
