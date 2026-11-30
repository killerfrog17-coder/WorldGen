using System.Diagnostics;
using System.Text.Json;
using WorldGen.Core;
using WorldGen.Presentation;
using WorldGen.Serialization;

static class SettledAddressTests
{
    public static void Run(string input,string output)
    {
        Directory.CreateDirectory(output);var world=WorldFile.ReadPlanetaryFile(input);var engine=new Prehistory(world);
        var state=engine.StartForagers(engine.PrepareForagers());world.Prehistory=state;var f=state.Foragers;
        var cohort=f.Cohorts.OrderByDescending(c=>f.Districts[c.District].AreaKm2).First();
        f.Cultures[cohort.Culture].Residence=ForagerResidence.SettledVillage;
        ForagerDemography.SetPopulation(cohort,1000000);cohort.FoodSecurity=1;cohort.Connectivity=.8;
        var checks=new List<string>();void Check(bool value,string text){if(!value)throw new Exception(text);checks.Add(text);}
        double Km(V a,V b)=>world.Recipe.RadiusKm*Math.Atan2(V.Cross(a,b).Length,V.Dot(a,b));
        string hash=state.ComputeHash();int count=engine.ForagerBandCount(state,cohort);
        Check(count>100,"Controlled regional population supplies many potential communities, not a trivial single-home case");
        var clock=Stopwatch.StartNew();var last=engine.ForagerBand(state,cohort.Id,count-1);double lastMs=clock.Elapsed.TotalMilliseconds;
        clock.Restart();var first=engine.ForagerBand(state,cohort.Id,0);double firstMs=clock.Elapsed.TotalMilliseconds;
        Check(last!=null&&first!=null&&last.Id!=first.Id,"Direct first/last addresses produce distinct actual band identities");
        var full=engine.ForagerSettlementSites(state).Where(s=>s.Cohort==cohort.Id).ToArray();
        Check(full.Length==count&&full.Select(s=>s.Band).Distinct().Count()==count,"Explicit complete projection has each admitted ordinal exactly once");
        Check(full.Sum(s=>(long)s.Population)==(long)Math.Floor(ForagerDemography.Present(f,cohort)),"Direct addresses retain the exact analytical finite population partition");
        Check(Km(full[count-1].Position,last.Home)<.00001&&Km(full[0].Position,first.Home)<.00001,"Direct random-order and complete queries reconstruct the same homes");
        Check(full.Select(s=>(s.Position.X,s.Position.Y,s.Position.Z)).Distinct().Count()==full.Length,"Potential addresses never collapse to identical village positions");
        clock.Restart();var local=engine.ForagerSettlementSitesNear(state,last.Home,25).Where(s=>s.Cohort==cohort.Id).ToArray();double nearMs=clock.Elapsed.TotalMilliseconds;
        var expected=full.Where(s=>Km(s.Position,last.Home)<=25).Select(s=>s.Band).OrderBy(id=>id).ToArray();
        Check(local.Select(s=>s.Band).OrderBy(id=>id).SequenceEqual(expected),"Spatial inverse query returns exactly the local subset, including a late ordinal");
        var overview=SettlementMarkers.Build(state,engine);var nearby=SettlementMarkers.Build(state,engine,last.Home,25);
        Check(overview[2].Count(m=>m.Site.Cohort==cohort.Id)<count/10,"World overview avoids materializing the rural village census");
        Check(local.All(s=>nearby[2].Any(m=>m.Site.Band==s.Band)),"Close map projection includes the same local village addresses");
        Check(nearby[2].Select(m=>m.Site.Band).Distinct().Count()==nearby[2].Length,"Overview/local marker merge does not duplicate major settlements");
        Check(state.ComputeHash()==hash&&state.Society.Settlements.Length==0,"Spatial queries add no authoritative village/person ledger or history mutations");
        var reordered=state.Copy();reordered.Foragers.Districts=f.Districts.Select(d=>d.Copy()).ToArray();
        foreach(var district in reordered.Foragers.Districts)Array.Reverse(district.Cells);
        var sameHome=engine.ForagerBand(reordered,cohort.Id,count-1);
        Check(sameHome.Id==last.Id&&Km(sameHome.Home,last.Home)<.00001,"Equivalent district cell order after loading cannot reseed or move a settlement address; km="+Km(sameHome.Home,last.Home)+" original="+last.Home.X+","+last.Home.Y+","+last.Home.Z+" reordered="+sameHome.Home.X+","+sameHome.Home.Y+","+sameHome.Home.Z);
        ForagerDemography.SetPopulation(cohort,1200000);
        var later=engine.ForagerBand(state,cohort.Id,count-1);
        Check(later.Id==last.Id&&Km(later.Home,last.Home)<.00001,"Population growth admits new addresses without moving or renaming existing ones");
        File.WriteAllLines(Path.Combine(output,"checks.txt"),checks);
        File.WriteAllText(Path.Combine(output,"receipt.json"),JsonSerializer.Serialize(new{fixture="Controlled one-million-person region on actual generated geography; not a natural demographic claim",cells=world.Surface.Cells.Length,homes=count,local=local.Length,overview=overview[2].Length,lastOrdinalMilliseconds=lastMs,firstOrdinalMilliseconds=firstMs,localQueryMilliseconds=nearMs},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Direct settlement addressing passes: {count} explicit homes, {local.Length} local, local query {nearMs:F2}ms. No FPS claim.");
    }
}
