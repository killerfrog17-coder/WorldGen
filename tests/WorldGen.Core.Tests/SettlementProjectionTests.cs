using System.Diagnostics;
using System.Text.Json;
using WorldGen.Core;
using WorldGen.Presentation;
using WorldGen.Serialization;

static class SettlementProjectionTests
{
    public static void Run(string input,string output)
    {
        Directory.CreateDirectory(output);var w=WorldFile.ReadFile(input);var s=w.Prehistory;var engine=new Prehistory(w);var f=s.Foragers;string hash=s.ComputeHash();
        var checks=new List<string>();void Check(bool ok,string text){if(!ok)throw new Exception(text);checks.Add("PASS "+text);}
        var watch=Stopwatch.StartNew();var sets=SettlementMarkers.Build(s,engine);watch.Stop();var all=sets[2];
        Check(all.Length>0,"Unmodified regional history projects actual permanent village markers");
        Check(all.All(m=>!m.Capital&&m.Site!=null&&m.Population>0),"Villages do not acquire invented states or capitals");
        Check(all.Select(m=>m.Site!.Band).Distinct().Count()==all.Length,"Procedural settlement identities are unique");
        var byId=f.Cohorts.ToDictionary(c=>c.Id);
        double DistanceKm(V a,V b)
        {
            double x=a.Y*b.Z-a.Z*b.Y,y=a.Z*b.X-a.X*b.Z,z=a.X*b.Y-a.Y*b.X;
            return w.Recipe.RadiusKm*Math.Atan2(Math.Sqrt(x*x+y*y+z*z),a.X*b.X+a.Y*b.Y+a.Z*b.Z);
        }
        var locator=new CellLocator(w.Surface.Cells);
        Check(all.All(m=>locator.Nearest(m.Site!.Position)==m.Cell&&f.CellDistrict[m.Cell]==byId[m.Site.Cohort].District),"Actual village homes remain inside their recorded geographic cell and district");
        var spread=all.Where(m=>!w.Hydrology.OceanConnected[m.Cell]&&w.Surface.Cells[m.Cell].DistanceM.Length>0&&w.Surface.Cells[m.Cell].DistanceM.Min()>30000).ToArray();
        Check(spread.Length==0||spread.Count(m=>DistanceKm(m.Site!.Position,w.Surface.Cells[m.Cell].Position)>w.Surface.Cells[m.Cell].DistanceM.Min()/1000d*.35*.25)>spread.Length*.65,"Sparse villages occupy their cell area rather than a universal central cluster");
        Check(all.GroupBy(m=>m.Cell).All(group=>
        {
            var homes=group.Select(m=>m.Site!.Position).ToArray();
            return homes.Select((p,i)=>homes.Take(i).All(q=>DistanceKm(p,q)>=2.99)).All(x=>x);
        }),"Distinct villages in one cell retain at least three world kilometres of separation");
        foreach(var group in all.GroupBy(m=>m.Site!.Cohort))
        {
            var c=byId[group.Key];int count=engine.ForagerBandCount(s,c);
            Check(group.Count()==count,"All homes in a settled regional population appear in the marker data");
            Check(group.All(m=>f.Cultures[c.Culture].Residence==ForagerResidence.SettledVillage),"Mobile bands are excluded from permanent settlement markers");
            Check(group.Sum(m=>m.Population)==(long)Math.Floor(ForagerDemography.Present(f,c)),"Village placement preserves the complete finite regional population partition");
        }
        var byBand=all.ToDictionary(m=>m.Site!.Band);
        var prefix=engine.ForagerSettlementSites(s).Take(32).ToArray();
        Check(prefix.All(p=>byBand.TryGetValue(p.Band,out var full)&&(full.Site!.Position-p.Position).Length<1e-12),"A short settlement query retains the exact prefix of the complete geographic sequence");
        Check(sets[1].Length==all.Select(m=>byId[m.Site!.Cohort].District).Distinct().Count(),"Overview shows a real largest village in each settled district");
        foreach(var mark in all.GroupBy(m=>m.Site!.Cohort).Take(3).SelectMany(g=>new[]{g.First(),g.Last()}).Distinct())
        {
            var site=mark.Site!;var local=engine.ForagerBand(s,site.Cohort,site.Ordinal);
            Check(local.Id==site.Band&&local.Name==mark.Name&&local.People==mark.Population&&(local.Home-site.Position).Length<1e-12,"Map marker and actual local village share identity, name, population and home position");
            var card=SettlementMarkers.RegionalCard(s,mark);
            Check(card.Title==mark.Name&&card.Facts.Any(x=>x.Label=="Village population"&&x.Value==mark.Population.ToString("N0")),"Settlement selection card exposes the matching village population");
        }
        var stable=all.GroupBy(m=>m.Site!.Cohort).OrderByDescending(g=>g.Count()).First().OrderBy(m=>m.Site!.Ordinal).Take(2).Reverse().ToArray();
        long seconds=f.Seconds;
        try
        {
            f.Seconds+=SimulationTime.Year;
            foreach(var mark in stable)
            {
                var local=engine.ForagerBand(s,mark.Site!.Cohort,mark.Site.Ordinal);
                Check(local!=null&&local.Id==mark.Site.Band&&(local.Home-mark.Site.Position).Length<1e-12,"Existing home positions survive date changes and reverse ordinal query order");
            }
        }
        finally{f.Seconds=seconds;}
        var frontier=ForagerDevelopment.Frontier(f);
        Check(frontier>=ForagerDevelopmentStage.Neolithic&&WorldEraView.Of(s)==3,"Neolithic/Copper regional history advances the broad era without a legacy state ledger");
        Check(WorldEraView.Label(s)==(frontier==ForagerDevelopmentStage.CopperAge?"Copper Age":"Neolithic"),"World heading displays actual regional development");
        var developed=f.Cohorts.Select(c=>ForagerAdoption.Project(f,c)).First(c=>ForagerDevelopment.Classify(c)>=ForagerDevelopmentStage.Neolithic);
        Check((ForagerMaps.Toolkit(developed)&256)!=0,"Technology map distinguishes established food production");
        int presence=ForagerMaps.For(s).Id(f.Districts[developed.District].Cell,HistoryOverlay.Civilizations);
        Check(presence>=2&&ForagerMaps.For(s).Name(presence,HistoryOverlay.Civilizations).Contains("communities"),"Civilizations map identifies developed communities rather than only human presence");
        Check(ForagerView.Residence(ForagerResidence.SettledVillage).Contains("Permanent village"),"Permanent village residents are not described as mobile camps");
        Check(s.Society.Settlements.Length==0&&s.ComputeHash()==hash,"Map queries create no authoritative per-village simulation ledger or other world mutations");
        File.WriteAllLines(Path.Combine(output,"core-checks.txt"),checks);
        File.WriteAllText(Path.Combine(output,"projection.json"),JsonSerializer.Serialize(new{year=s.Years,frontier=frontier.ToString(),settlements=all.Length,overview=sets[1].Length,projectionMilliseconds=watch.Elapsed.TotalMilliseconds,
            samples=all.Take(12).Select(m=>new{m.Name,m.Population,m.Cell,m.Site.Band,m.Site.Cohort,m.Site.Ordinal,position=new[]{m.Site.Position.X,m.Site.Position.Y,m.Site.Position.Z}})},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Settlement projection PASS: {checks.Count} checks; {all.Length} villages, {sets[1].Length} overview markers, {watch.Elapsed.TotalMilliseconds:0.0}ms cold projection. Functional/data cost only, not FPS.");
    }
}
