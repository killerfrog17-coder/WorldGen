using System.Diagnostics;
using System.Text.Json;
using WorldGen.Core;
using WorldGen.Serialization;
using WorldGen.Presentation;

static class CityNeighbourhoodTests
{
    public static void FoundingExact(string input,string output,long band,V origin)
    {
        Directory.CreateDirectory(output);var checks=new List<string>();
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks.Add(message);}
        // This receipt compares immutable planetary geometry. It deliberately
        // uses the ordinary planetary reader, not an obsolete history ledger.
        var world=WorldFile.ReadPlanetaryFile(input);long site=HumanLocalLife.SiteId(band,0);
        var terrain=LocalTerrainDerivationCache.Create(world,horizontalScale:.1,deferRiverFitting:true);var timer=Stopwatch.StartNew();
        var founded=CityStreetLayout.PrepareOnPlanet(terrain,site,origin,.1);double firstMs=timer.Elapsed.TotalMilliseconds;
        var slots=founded.Layout.SlotsNear(new V(),220,int.MaxValue).Take(12).ToArray();
        Check(founded.Layout.LocalTerrainAdmission&&founded.Layout.SupportsSlot(0)&&slots.Length==12,"The exact formerly rejected city has twelve canonical supported connected frontages and its actual civic household.");
        Check(founded.Layout.CentreOffset.Length<6500,"The actual founding point stays inside its bounded metadata region.");
        var memory=new HumanCampMemory{Group=band,Site=site,Position=founded.Position,HasCityFoundingOffset=true,CityFoundingOffset=founded.Layout.CentreOffset};
        var saved=WorldJson.Read<HumanCampMemory>(WorldJson.Write(memory));var copied=memory.Copy();
        Check(saved.Position.X==copied.Position.X&&saved.Position.Y==copied.Position.Y&&saved.Position.Z==copied.Position.Z&&(saved.CityFoundingOffset-copied.CityFoundingOffset).Length==0,"Current camp copy and saved state retain the full founding anchor and total metadata offset.");
        var cold=new LocalTerrain(world,horizontalScale:.1,deferRiverFitting:true);timer.Restart();
        var reconstructed=CityStreetLayout.PrepareOnPlanet(cold,site,origin,.1,savedAnchor:saved.Position,savedOffset:saved.CityFoundingOffset);double coldMs=timer.Elapsed.TotalMilliseconds;
        Check((reconstructed.Position-founded.Position).Length==0&&(reconstructed.Layout.CentreOffset-founded.Layout.CentreOffset).Length==0,"A cold terrain/planner reconstruction retains the exact saved public centre.");
        Check(founded.Layout.Parcels.Length==reconstructed.Layout.Parcels.Length&&founded.Layout.Parcels.Zip(reconstructed.Layout.Parcels).All(p=>p.First.SourceId==p.Second.SourceId&&(p.First.Offset-p.Second.Offset).Length==0),"Every deterministic source address and its actual geographic placement survives cold reconstruction.");
        bool unsupported=false;
        try{CityStreetLayout.PrepareFoundingNeighbourhood(world.Recipe.Seed,site,(x,z)=>new CityStreetGround(100,1));}
        catch(CityStreetAdmissionException failure){unsupported=failure.Message.StartsWith("No supported initial city neighbourhood",StringComparison.Ordinal);}
        Check(unsupported,"A wholly submerged region still fails founding explicitly rather than creating a substitute city.");
        File.WriteAllLines(Path.Combine(output,"checks.txt"),checks);
        File.WriteAllText(Path.Combine(output,"founding.json"),JsonSerializer.Serialize(new{Band=band,Site=site,Origin=new[]{origin.X,origin.Y,origin.Z},Actual=new[]{founded.Position.X,founded.Position.Y,founded.Position.Z},Offset=new[]{founded.Layout.CentreOffset.X,founded.Layout.CentreOffset.Y,founded.Layout.CentreOffset.Z},FirstMs=firstMs,ColdMs=coldMs,CanonicalProbes=founded.Layout.TerrainProbeCount,SupportedSlots=slots.Length,Potential=founded.Layout.Parcels.Length},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("PASS "+checks.Count+" exact founding/cold-save/unsupported-region checks; firstMs="+firstMs.ToString("F1")+" coldMs="+coldMs.ToString("F1")+" offsetM="+founded.Layout.CentreOffset.Length.ToString("F1"));
    }
    public static void Diagnose(string input,string output,V origin)
    {
        Directory.CreateDirectory(output);var world=WorldFile.ReadFile(input);var terrain=LocalTerrainDerivationCache.Create(world,horizontalScale:.1,deferRiverFitting:true);var frame=new LocalTerrainFrame(origin,terrain.RadiusM,0,.1);var patch=terrain.Patch(origin,14000/.1);var rows=new List<object>();int cell=terrain.NearestCell(origin);
        foreach(double radius in new[]{0d,90,180,360,720,1440,2880,5760,11520})for(int j=0;j<(radius==0?1:16);j++)
        {
            double angle=j*Math.PI/8,x=Math.Cos(angle)*radius,z=Math.Sin(angle)*radius;var point=frame.Position(x,z);var middle=patch.Geometry(point);double spread=0;bool dry=!middle.Underwater;
            for(int ix=-1;ix<=1;ix++)for(int iz=-1;iz<=1;iz++){var g=patch.Geometry(frame.Position(x+ix*11,z+iz*11));spread=Math.Max(spread,Math.Abs(g.ElevationM-middle.ElevationM));dry&=!g.Underwater&&(double.IsNaN(g.WaterSurfaceM)||g.WaterMaskM<0||g.WaterSurfaceM<g.ElevationM-.2);}
            rows.Add(new{x,z,radius,elevation=middle.ElevationM,water=double.IsNaN(middle.WaterSurfaceM)?(double?)null:middle.WaterSurfaceM,mask=middle.WaterMaskM,kind=middle.WaterKind.ToString(),dry,spread,usable=dry&&spread<=2.7});
        }
        File.WriteAllText(Path.Combine(output,"ground.json"),JsonSerializer.Serialize(new{cell,coarseElevation=world.ElevationM[cell],biome=world.Ecology.Habitat[cell].Biome.ToString(),rows},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("Ground diagnostic written for exact failed native city.");
    }
    public static void Run(string input,string output,string targets=null,V? originOverride=null,long? bandOverride=null,bool requireSmithy=false)
    {
        Directory.CreateDirectory(output);var checks=new List<string>();
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks.Add(message);}
        int probes=0;CityStreetGround Flat(double x,double z){probes++;return new CityStreetGround(100);}
        var flat=CityStreetLayout.PrepareNeighbourhood(42,91,Flat,occupiedFootprint:p=>BuildingFootprint.Rectangle(8,10));
        Check(flat.CentreOffset.Length==0&&flat.TerrainProbeCount<1000,"Supported metadata neighbourhood returns before a regional whole-city survey.");
        int before=probes;var potential=flat.SlotsNear(new V(),220,10000,false).ToArray();Check(probes==before&&potential.Length>12,"Potential address queries do not evaluate canonical terrain for distant houses.");
        var local=flat.SlotsNear(new V(),220,10000).Take(24).ToArray();before=probes;var again=local.Select(flat.SupportsSlot).ToArray();
        Check(local.Length==24&&again.All(v=>v)&&probes==before,"Only requested supported frontages are admitted and unchanged checks reuse local support.");
        var repeat=CityStreetLayout.PrepareNeighbourhood(42,91,(x,z)=>new CityStreetGround(100),occupiedFootprint:p=>BuildingFootprint.Rectangle(8,10));
        Check(local.All(i=>flat.Parcel(i).SourceId==repeat.Parcel(i).SourceId&&(flat.Parcel(i).Offset-repeat.Parcel(i).Offset).Length==0),"Address geometry is independent of query order and population size.");
        var dense=flat.SlotsNear(new V(),150,10000).ToArray();
        Check(dense.Length>=80,"The city core supplies at least eighty supported street frontages within150m rather than a sparse subdivision.");
        Check(dense.All(i=>CityStreetLayout.SegmentDistance(flat.Parcel(i).Offset,flat.Roads[flat.Parcel(i).Road].A,flat.Roads[flat.Parcel(i).Road].B)-flat.Roads[flat.Parcel(i).Road].WidthM*.5<=5.81),"House centres face the lane rather than sitting in the middle of long rear gardens.");
        Check(dense.All(i=>flat.AccessRoads(i).Last()>=0&&flat.Roads[flat.AccessRoads(i).Last()].AccessParent==-1),"Every occupied frontage has a finite access route rooted at the public centre.");
        var civic=HumanCampLayout.CivicHallPlan(new HumanCampSite{Id=91,BuildingEra=3,Wall=CampWall.Daub,Cover=CampCover.Reed},42);
        CampBlueprints.Validate(new CampObject{Kind=CampKind.Blueprint,Blueprint=civic});
        var civicParts=CampBlueprints.Components(civic);
        Check(civicParts.Count(p=>p.Name=="Hall arcade post")>=8&&civicParts.Any(p=>p.Key=="later-door")&&LaterDwellings.Peak(civic)>6.5,"The civic building has an actual tall aisled structure and a real door, not a scaled dwelling shell.");
        var copiedCivic=WorldJson.Read<CampBlueprint>(WorldJson.Write(civic));
        Check(copiedCivic.CivicHall&&CampBlueprints.Components(copiedCivic).Count==civicParts.Count,"The current saved civic plan retains its structural form.");
        var wet=flat.WithLocalTerrain((x,z)=>new CityStreetGround(100,z>10&&z<40?2:-1000),p=>BuildingFootprint.Rectangle(8,10));
        Check(potential.Any(i=>!wet.SupportsSlot(i)),"Actual river footprints exclude frontages or their connecting road rather than diluting wet samples.");

        var world=WorldFile.ReadFile(input);var history=new Prehistory(world);var state=world.Prehistory;string hash=state.ComputeHash();
        var sites=history.ForagerSettlementSites(state,true).Where(s=>s.Population>600&&(!bandOverride.HasValue||s.Band==bandOverride.Value)&&(targets==null||targets.Split('|').Any(t=>s.Name.EndsWith(t,StringComparison.Ordinal)))).Where(s=>!requireSmithy||NpcBelongings.SmithyBand(history.ForagerBand(state,s.Cohort,s.Ordinal,Array.Empty<int>()))).OrderByDescending(s=>s.Population).ThenBy(s=>s.Band).Take(requireSmithy?1:3).ToArray();
        Check(sites.Length>0,"Untouched regional world contains actual major settlements.");
        var terrain=LocalTerrainDerivationCache.Create(world,horizontalScale:.1,deferRiverFitting:true);var results=new List<object>();
        foreach(var site in sites)
        {
            var clock=new HumanLifeClock(SimulationTime.Seconds(state),0,60,1,.1);var life=new HumanLocalLife(world,history);var group=life.Group(state,clock,site.Cohort,site.Ordinal);
            Console.WriteLine("Resolving "+site.Name+" band="+site.Band+" site="+site.Position.X+","+site.Position.Y+","+site.Position.Z+" home="+group.Band.Home.X+","+group.Band.Home.Y+","+group.Band.Home.Z+" camp="+group.Camp.Position.X+","+group.Camp.Position.Y+","+group.Camp.Position.Z);var sourceOrigin=originOverride??group.Camp.Position;var timer=Stopwatch.StartNew();var city=CityStreetLayout.PrepareOnPlanet(terrain,group.Camp.Id,sourceOrigin,.1);double milliseconds=timer.Elapsed.TotalMilliseconds;
            var slots=city.Layout.SlotsNear(new V(),220,group.Band.HouseholdSlotCount).Take(48).ToArray();
            Check(slots.Length>=12,"Actual city "+site.Name+" has at least twelve canonically supported frontages in its first neighbourhood.");
            var memory=new HumanCampMemory{Site=group.Camp.Id,Group=site.Band,Position=city.Position,HasCityFoundingOffset=true,CityFoundingOffset=city.Layout.CentreOffset};
            var restored=WorldJson.Read<HumanCampMemory>(WorldJson.Write(memory));
            var cold=CityStreetLayout.PrepareOnPlanet(terrain,group.Camp.Id,sourceOrigin,.1,savedAnchor:restored.Position,savedOffset:restored.CityFoundingOffset);
            double largest=slots.Max(i=>(city.Layout.Parcel(i).Offset-cold.Layout.Parcel(i).Offset).Length);Console.WriteLine(site.Name+" correction="+(HumanLocalLife.Angle(sourceOrigin,city.Position)*terrain.RadiusM*.1)+"m prepare="+milliseconds+"ms coldError="+largest+" probes="+city.Layout.TerrainProbeCount);
            Check(slots.All(i=>(city.Layout.Parcel(i).Offset-cold.Layout.Parcel(i).Offset).Length<1e-7&&city.Layout.Parcel(i).SourceId==cold.Layout.Parcel(i).SourceId),"Saved founding anchor reconstructs the same actual street addresses for "+site.Name+".");
            if(requireSmithy)
            {
                var nearbyLife=new HumanLocalLife(world,history);var nearby=nearbyLife.Nearby(state,clock,sourceOrigin,100).Single(g=>g.Band.Id==group.Band.Id);
                Check(nearby.Band.Members.Length==0&&nearby.Band.Techniques.SequenceEqual(group.Band.Techniques)&&nearby.Band.RoutineTechniques.SequenceEqual(group.Band.RoutineTechniques)&&nearby.Band.WinterTechniques.SequenceEqual(group.Band.WinterTechniques)&&nearby.Camp.IronSmithy==group.Camp.IronSmithy&&nearby.Camp.IronSmithy,"The lightweight ordinary Nearby community retains exact knowledge/practice/winter gates and smithy eligibility without generating households.");
                group.Camp.StreetLayout=city.Layout;group.Camp.LocalAnchor=city.Position;group.Camp.SettlementRadiusM=city.Layout.Radius(group.Band.HouseholdSlotCount);group.LocalHour=11;group.DaylightHours=12;
                var residents=history.ForagerBand(state,site.Cohort,site.Ordinal,new[]{1});var smith=residents.Members.Single(p=>NpcBelongings.Smith(p,residents));
                var routine=life.Activity(group,residents,smith,clock,20,0);
                Check(group.Camp.IronSmithy&&routine.Role=="Smithing"&&routine.Activity==HumanActivity.Craft,"The ordinary actual city supplies a real adult travelling to its household smithy for daytime work.");
                var objects=HumanCampLayout.Create(group,residents,city.Position,terrain.RadiusM*.1,world.Recipe.Seed);var forge=objects.Single(c=>c.Id.EndsWith("-smithy-hearth"));var canopy=objects.Single(c=>c.Id.EndsWith("-smithy-canopy"));
                var frame=new LocalTerrainFrame(city.Position,terrain.RadiusM,0,.1);var patch=terrain.Patch(canopy.Position,100/.1);TerrainHandoff.Coordinates(frame,canopy.Position,out double cx,out double cz);double heading=canopy.Heading*Math.PI/180,middle=patch.Geometry(canopy.Position).ElevationM,spread=0;
                for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++){double east=x*canopy.Blueprint.WidthM*.5,north=z*canopy.Blueprint.DepthM*.5;var g=patch.Geometry(frame.Position(cx+east*Math.Cos(heading)+north*Math.Sin(heading),cz+north*Math.Cos(heading)-east*Math.Sin(heading)));spread=Math.Max(spread,Math.Abs(g.ElevationM-middle));Check(!g.Underwater&&(double.IsNaN(g.WaterSurfaceM)||g.WaterMaskM<0||g.WaterSurfaceM<g.ElevationM-.15)&&Math.Abs(g.ElevationM-middle)<=1.8,"Actual natural smithy retains dry canonical1.8m footing at"+x+","+z);}
                forge.Copper.Validate();var goods=NpcBelongings.Seed(smith,residents,routine.Position);
                string initialGear=HumanEquipment.Role(smith,routine,routine.Activity,residents.Techniques);var homePoint=frame.Position(city.Layout.Parcel(1).Offset.X,city.Layout.Parcel(1).Offset.Z);
                NpcBelongings.PrepareInitial(goods,initialGear,homePoint);bool kitCarried=NpcMaterialUse.HasIgnitionKit(goods);
                Console.WriteLine("Actual smith initial gear="+initialGear+" carriedKit="+kitCarried+" kit="+string.Join(",",goods.Items.Where(p=>p.Kind==PossessionKind.HandDrillSet).Select(p=>p.Place.ToString()))+" hands="+goods.AtHand(PossessionPlace.RightHand)?.Kind+"/"+goods.AtHand(PossessionPlace.LeftHand)?.Kind);
                var initialTools=goods.Items.Where(p=>p.Kind==PossessionKind.HandDrillSet||p.Kind==PossessionKind.IronHammer||p.Kind==PossessionKind.IronTongs).Select(p=>new{Kind=p.Kind.ToString(),Place=p.Place.ToString()}).ToArray();
                var actualTools=NpcBelongings.ForTask(goods,"ForgeIron").Select(p=>new{p.Id,Kind=p.Kind.ToString(),p.OwnerPerson,p.OwnerHousehold}).ToArray();
                var worldGoods=new PlayerInventory{Items=goods.Items.Where(p=>p.Place==PossessionPlace.Ground).ToList()};goods.Items.RemoveAll(p=>p.Place==PossessionPlace.Ground);
                Check(NpcBelongings.SmithGear(forge)=="LightForge","A cold forge requests the real ignition kit phase rather than requiring forging hands first.");
                var kit=NpcBelongings.ForTask(goods,"LightForge").FirstOrDefault()??NpcBelongings.ForTask(worldGoods,"LightForge").First();string kitId=kit.Id;int itemsBefore=goods.Items.Count+worldGoods.Items.Count;
                NpcBelongings.Equip(goods,Array.Empty<Possession>(),homePoint);if(worldGoods.Find(kit.Id)!=null)NpcBelongings.TransferTree(worldGoods,goods,kit);bool held=goods.Hold(kit.Id,out _);
                Check(held&&goods.Find(kitId)==kit&&worldGoods.Find(kitId)==null&&kit.OwnerPerson==smith.Id&&goods.Items.Count+worldGoods.Items.Count==itemsBefore,"Ignition retrieves and holds the same owned ground kit without creating or refilling an item.");
                Check(CampRules.IgniteReason(forge,true).Length==0,"The household supplied actual tinder and kindling for the ordinary fire-making phase.");CampRules.Ignite(forge,true);
                Check(forge.Burning&&NpcBelongings.SmithGear(forge)=="ForgeIron"&&forge.Copper.Later.IronRecoveredKg==0&&forge.Copper.CharcoalKg==2,"Existing live fire switches to actual hammer/tongs work without demanding the kit again or producing free metal.");
                Check(NpcBelongings.ForTask(new PlayerInventory(),"LightForge").Length==0,"An unavailable ignition kit remains unavailable instead of being fabricated for the task.");
                File.WriteAllText(Path.Combine(output,"natural-smithy.json"),JsonSerializer.Serialize(new{site.Band,site.Name,site.Population,SmithId=smith.Id,SmithName=smith.Name,Household=smith.Household,Role=routine.Role,InitialGear=initialGear,InitialCarriedKit=kitCarried,InitialTools=initialTools,ParcelSource=city.Layout.Parcel(1).SourceId,CanopySpreadM=spread,InitialIronKg=forge.Copper.Later.IronKg,InitialCharcoalKg=forge.Copper.CharcoalKg,ActualTools=actualTools,ForgePosition=new[]{forge.Position.X,forge.Position.Y,forge.Position.Z}},new JsonSerializerOptions{WriteIndented=true}));
            }
            results.Add(new{site.Band,site.Name,site.Population,Origin=new[]{sourceOrigin.X,sourceOrigin.Y,sourceOrigin.Z},Actual=new[]{city.Position.X,city.Position.Y,city.Position.Z},CorrectionM=HumanLocalLife.Angle(sourceOrigin,city.Position)*terrain.RadiusM*.1,Milliseconds=milliseconds,SupportedSlots=slots.Length,Potential=city.Layout.Parcels.Length,CanonicalFoundingProbes=city.Layout.TerrainProbeCount});
        }
        Check(state.ComputeHash()==hash,"Local settlement resolution does not rewrite aggregate regional history.");
        File.WriteAllLines(Path.Combine(output,"checks.txt"),checks);File.WriteAllText(Path.Combine(output,"cities.json"),JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true,IncludeFields=true}));
        Console.WriteLine("PASS "+checks.Count+" local-first city checks; "+results.Count+" actual cities.");
    }
}
