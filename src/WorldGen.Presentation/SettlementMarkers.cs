using System;
using System.Linq;
using WorldGen.Core;
namespace WorldGen.Presentation
{
    public enum SettlementMarkerMode { Off, CapitalsOnly, All, CitiesOnly, LargeCitiesOnly }
    public sealed class SettlementMarker
    {
        public int Id,Cell;public string Name="",Label="";public long Population;public bool Capital,City,Large;
        public bool Prominent;public Prehistory.SettlementSite? Site;
    }
    public static class SettlementMarkers
    {
        public static string Name(SettlementMarkerMode mode)=>mode==SettlementMarkerMode.CapitalsOnly?"Capitals only":mode==SettlementMarkerMode.CitiesOnly?"Cities only":mode==SettlementMarkerMode.LargeCitiesOnly?"Large cities only":mode.ToString();
        public static SettlementMarkerMode Next(SettlementMarkerMode mode)=>(SettlementMarkerMode)(((int)mode+1)%5);
        public static string Name(SettlementMarkerMode mode,bool regional)=>!regional?Name(mode):mode switch
        {SettlementMarkerMode.CapitalsOnly=>"Capitals only",SettlementMarkerMode.All=>"All settlements",SettlementMarkerMode.CitiesOnly=>"Larger settlements",SettlementMarkerMode.LargeCitiesOnly=>"Largest settlements",_=>"Off"};
        // Renderer publication only, not a simulation census. Filtered arrays are
        // reused between frames, so Off/Capitals do not visit every old settlement.
        public static SettlementMarker[][] Build(PrehistoryState s,Prehistory? engine=null,V? near=null,double radiusKm=0)
        {
            var result=Enumerable.Range(0,5).Select(_=>Array.Empty<SettlementMarker>()).ToArray();if(s?.Society==null)return result;
            if(Prehistory.Foraging(s))
            {
                if(engine==null)return result;
                var capitals=s.Foragers.Polities.Where(p=>p.EndedYear<0).Select(p=>p.CapitalBand).ToHashSet();
                var source=engine.ForagerSettlementSites(s,majorOnly:true);
                if(near.HasValue&&radiusKm>0)source=source.Concat(engine.ForagerSettlementSitesNear(s,near.Value,radiusKm)).GroupBy(t=>t.Band).Select(g=>g.First());
                var sites=source.Where(t=>t.Population>0).Select((t,i)=>new SettlementMarker{Id=i,Cell=t.Cell,Name=t.Name,Label=t.Name.Substring(t.Name.IndexOf('·')+1).Trim(),Population=t.Population,Site=t,Capital=capitals.Contains(t.Band),City=t.Population>=300||capitals.Contains(t.Band)}).ToArray();
                var districts=s.Foragers.Cohorts.ToDictionary(c=>c.Id,c=>c.District);
                var main=sites.GroupBy(t=>districts[t.Site!.Cohort]).Select(g=>g.OrderByDescending(t=>t.Population).ThenBy(t=>t.Site!.Band).First()).OrderByDescending(t=>t.Population).ToArray();
                foreach(var mark in main)mark.Prominent=true;
                result[1]=sites.Where(t=>t.Capital).OrderByDescending(t=>t.Population).ToArray();result[2]=sites.OrderByDescending(t=>t.Capital).ThenByDescending(t=>t.Prominent).ThenByDescending(t=>t.Population).ToArray();result[3]=sites.Where(t=>t.City).OrderByDescending(t=>t.Population).ToArray();result[4]=main.Take(20).ToArray();
                foreach(var mark in result[4])mark.Large=true;
                return result;
            }
            var h=s.History;var a=h?.Aggregates;
            var live=s.Society.Settlements.Where(t=>t.Population>=100&&(a?.Living==null||a.Living.Cities[t.Id].AbandonedYear<0)).Select(t=>
            {
                int polity=a!=null?a.Resolve(t.PolityId,h):t.PolityId;
                bool capital=polity>=0&&h!=null&&h.Polities[polity].EndedYear<0&&h.Polities[polity].CapitalId==t.Id;
                bool proto=h?.RegionalTraditions!=null&&HistoricalRegionalTraditions.Proto(s,t.Id);
                return new SettlementMarker{Id=t.Id,Cell=t.Cell,Name=t.Name,Population=t.Population,Capital=capital,City=capital||proto||t.Population>=2000};
            }).OrderByDescending(t=>t.Capital).ThenByDescending(t=>t.Population).ThenBy(t=>t.Id).ToArray();
            var cities=live.Where(t=>t.City).OrderByDescending(t=>t.Population).ThenBy(t=>t.Id).ToArray();
            int limit=Math.Min(20,Math.Max(1,(cities.Length+9)/10));long threshold=cities.Length==0?long.MaxValue:Math.Max(1000,(long)(cities[0].Population*.2));
            var largest=cities.Take(limit).Where(t=>t.Population>=threshold).Select(t=>t.Id).ToHashSet();
            foreach(var mark in live)mark.Large=largest.Contains(mark.Id);
            result[1]=live.Where(t=>t.Capital).ToArray();result[2]=live;result[3]=live.Where(t=>t.City).ToArray();result[4]=live.Where(t=>t.Large).Take(20).ToArray();return result;
        }
        public static SelectionCard RegionalCard(PrehistoryState s,SettlementMarker mark)
        {
            var site=mark.Site!;var f=s.Foragers;var cohort=f.Cohorts.FirstOrDefault(c=>c.Id==site.Cohort);
            var card=new SelectionCard{Title=mark.Name,Subtitle="Permanent village · "+SimulationClockView.Year(s,s.Years)};
            if(cohort==null||cohort.Population<1||f.Cultures[cohort.Culture].Residence!=ForagerResidence.SettledVillage)
            {card.Note="This community is no longer recorded as a permanent settlement.";return card;}
            int owner=ForagerPolities.Owner(f,cohort.District);bool capital=owner>=0&&f.Polities[owner].CapitalBand==site.Band;
            if(capital)card.Subtitle="Capital · "+SimulationClockView.Year(s,s.Years);
            var c=ForagerAdoption.Project(f,cohort);
            card.Facts=new[]{new AtlasFact{Label=mark.Population>600?"Settlement population":"Village population",Value=mark.Population.ToString("N0")},new AtlasFact{Label="Community",Value=f.Cultures[c.Culture].Name},
                new AtlasFact{Label="Local lifeway",Value=ForagerDevelopment.Name(ForagerDevelopment.Classify(c))},new AtlasFact{Label="Language",Value=f.Languages[c.Language].Name},
                new AtlasFact{Label="Tradition",Value=f.Beliefs[c.Belief].Name},new AtlasFact{Label="Residence",Value="Permanent homes; seasonal work trips"}};
            card.Facts=card.Facts.Concat(new[]{new AtlasFact{Label="Government",Value=owner>=0?(capital?"Capital of ":"Administered by ")+f.Polities[owner].Name:"Independent community"}}).ToArray();
            card.Note="This is the same deterministic settlement and finite regional population used by the local scene. "+(owner>=0?"State territory is shown at coarse regional scale.":"Permanent settlement does not by itself imply state administration.");return card;
        }
    }
}
