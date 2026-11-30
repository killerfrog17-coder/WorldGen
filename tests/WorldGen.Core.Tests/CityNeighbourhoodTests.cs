using System.Diagnostics;
using System.Text.Json;
using WorldGen.Core;
using WorldGen.Serialization;
using WorldGen.Presentation;

static class CityNeighbourhoodTests
{
    public static void Run(string input,string output)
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
        var wet=flat.WithLocalTerrain((x,z)=>new CityStreetGround(100,z>10&&z<40?2:-1000),p=>BuildingFootprint.Rectangle(8,10));
        Check(potential.Any(i=>!wet.SupportsSlot(i)),"Actual river footprints exclude frontages or their connecting road rather than diluting wet samples.");

        var world=WorldFile.ReadFile(input);var history=new Prehistory(world);var state=world.Prehistory;string hash=state.ComputeHash();
        var sites=history.ForagerSettlementSites(state).Where(s=>s.Population>600).OrderByDescending(s=>s.Population).ThenBy(s=>s.Band).Take(3).ToArray();
        Check(sites.Length>0,"Untouched regional world contains actual major settlements.");
        var terrain=LocalTerrainDerivationCache.Create(world,horizontalScale:.1,deferRiverFitting:true);var results=new List<object>();
        foreach(var site in sites)
        {
            var clock=new HumanLifeClock(SimulationTime.Seconds(state),0,60,1,.1);var life=new HumanLocalLife(world,history);var group=life.Group(state,clock,site.Cohort,site.Ordinal);
            var timer=Stopwatch.StartNew();var city=CityStreetLayout.PrepareOnPlanet(terrain,group.Camp.Id,group.Camp.Position,.1);double milliseconds=timer.Elapsed.TotalMilliseconds;
            var slots=city.Layout.SlotsNear(new V(),220,group.Band.HouseholdSlotCount).Take(48).ToArray();
            Check(slots.Length>=12,"Actual city "+site.Name+" has at least twelve canonically supported frontages in its first neighbourhood.");
            var memory=new HumanCampMemory{Site=group.Camp.Id,Group=site.Band,Position=city.Position,HasCityFoundingOffset=true,CityFoundingOffset=city.Layout.CentreOffset};
            var restored=WorldJson.Read<HumanCampMemory>(WorldJson.Write(memory));
            var cold=CityStreetLayout.PrepareOnPlanet(terrain,group.Camp.Id,group.Camp.Position,.1,savedAnchor:restored.Position,savedOffset:restored.CityFoundingOffset);
            double largest=slots.Max(i=>(city.Layout.Parcel(i).Offset-cold.Layout.Parcel(i).Offset).Length);Console.WriteLine(site.Name+" correction="+(HumanLocalLife.Angle(group.Camp.Position,city.Position)*terrain.RadiusM*.1)+"m prepare="+milliseconds+"ms coldError="+largest+" probes="+city.Layout.TerrainProbeCount);
            Check(slots.All(i=>(city.Layout.Parcel(i).Offset-cold.Layout.Parcel(i).Offset).Length<1e-7&&city.Layout.Parcel(i).SourceId==cold.Layout.Parcel(i).SourceId),"Saved founding anchor reconstructs the same actual street addresses for "+site.Name+".");
            results.Add(new{site.Band,site.Name,site.Population,Origin=new[]{group.Camp.Position.X,group.Camp.Position.Y,group.Camp.Position.Z},Actual=new[]{city.Position.X,city.Position.Y,city.Position.Z},CorrectionM=HumanLocalLife.Angle(group.Camp.Position,city.Position)*terrain.RadiusM*.1,Milliseconds=milliseconds,SupportedSlots=slots.Length,Potential=city.Layout.Parcels.Length,CanonicalFoundingProbes=city.Layout.TerrainProbeCount});
        }
        Check(state.ComputeHash()==hash,"Local settlement resolution does not rewrite aggregate regional history.");
        File.WriteAllLines(Path.Combine(output,"checks.txt"),checks);File.WriteAllText(Path.Combine(output,"cities.json"),JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true,IncludeFields=true}));
        Console.WriteLine("PASS "+checks.Count+" local-first city checks; "+results.Count+" actual cities.");
    }
}
