using System;
using System.Linq;
using WorldGen.Core;
namespace WorldGen.Presentation
{
    public static partial class ForagerView
    {
        const string RegionalTerritoryNote="Territory follows coarse regional administrative areas. Local authority varies within them; exact river or natural borders are not represented.";
        static SelectionCard PoliticalCard(PrehistoryState state,int cell,HistoryOverlay overlay)
        {
            var f=state.Foragers;var map=ForagerMaps.For(state);int owner=map.Polity(cell);var c=map.Dominant(cell);
            if(owner<0)return new SelectionCard{Title="Independent local communities",Subtitle=c==null?"No resident community":ForagerDevelopment.Name(ForagerDevelopment.Classify(c)),Note="No sustained state administration is recorded here. Permanent towns and food-producing communities can remain independent."};
            var p=f.Polities[owner];int region=f.CellDistrict[cell];return new SelectionCard{Title=overlay==HistoryOverlay.Provinces?map.Name(region,overlay):p.Name,Subtitle=ForagerPolities.Scale(f,p)+" · "+p.Government,
                Facts=new[]{F("State",p.Name),F("Capital",p.CapitalName),F("Founded",Year(p.FoundedYear)),F("Ruler",p.Ruler),F("Current dynasty",p.Government=="Council"?"Council government":p.Dynasty.ToString()),F("Residents in administered regions",ForagerPolities.Population(f,p).ToString("N0")),F("Regional authority",Percent(f.RegionControl[region])),F("Cohesion / legitimacy",Percent(p.Cohesion)+" / "+Percent(p.Legitimacy))},Note=RegionalTerritoryNote};
        }
        static AtlasLink[] PoliticalDirectory(PrehistoryState state,string search,bool past)
        {
            var f=state.Foragers;return f.Polities.Where(p=>(past||p.EndedYear<0)&&p.Name.IndexOf(search??"",StringComparison.OrdinalIgnoreCase)>=0).Select(p=>new AtlasLink{Kind="state",Id=p.Id,Name=p.Name,Cell=f.Districts[p.CapitalDistrict].Cell,Value=(long)Math.Round(ForagerPolities.Population(f,p)),Detail=p.EndedYear<0?ForagerPolities.Scale(f,p)+" · "+p.CapitalName:"Ended "+Year(p.EndedYear),Context="Founded "+Year(p.FoundedYear),Historical=p.EndedYear>=0}).OrderByDescending(x=>x.Value).ThenBy(x=>x.Name).ToArray();
        }
        static AtlasDocument PoliticalDocument(PrehistoryState state,int id)
        {
            var f=state.Foragers;if(id<0||id>=f.Polities.Length)return new AtlasDocument{Kind="state",Id=id,Year=state.Years,Title="State record unavailable"};var p=f.Polities[id];
            var relationships=f.PolityRelations.Where(r=>r.A==id||r.B==id).Select(r=>{var other=f.Polities[r.A==id?r.B:r.A];return new AtlasLink{Kind="state",Id=other.Id,Name=other.Name,Cell=f.Districts[other.CapitalDistrict].Cell,Detail=r.WarSince>=0?"Frontier conflict since "+Year(r.WarSince):r.TruceUntil>state.Years?"Truce until "+Year(r.TruceUntil):r.Trade?"Trade relations":"Regional diplomatic contact"};}).ToArray();
            return new AtlasDocument{Kind="state",Id=id,Year=state.Years,Cell=f.Districts[p.CapitalDistrict].Cell,Title=p.Name,Subtitle=(p.EndedYear>=0?"Former state":"Current "+ForagerPolities.Scale(f,p).ToLowerInvariant())+" · "+p.Government,
                Introduction=p.EndedYear>=0?"This state's administration ended in "+Year(p.EndedYear)+". Its communities and settlements can continue under independent or successor governments.":"The government at "+p.CapitalName+" administers connected regions through food stores, local agreements and specialist institutions. Rural households retain the same population and cultural records.",
                Facts=new[]{F("Founded",Year(p.FoundedYear)),F("Capital",p.CapitalName),F("Ruler / accession",p.Ruler+" / "+Year(p.RulerSince)),F("Recorded successions",p.Successions.ToString()),F("Ruling house",p.Government=="Council"?"Council government":p.Dynasty.ToString()),F("Population",ForagerPolities.Population(f,p).ToString("N0")),F("Administered regions",p.EndedYear<0?p.Districts.Length.ToString():"None"),F("Administration",Percent(p.Administration)),F("Cohesion / legitimacy",Percent(p.Cohesion)+" / "+Percent(p.Legitimacy)),F("Public stores",p.Treasury.ToString("N0")+" provision units"),F("War exhaustion",Percent(p.Exhaustion))},
                Sections=new[]{new AtlasSection{Title="Relations",Links=relationships},new AtlasSection{Title="Regional extent",Text=RegionalTerritoryNote},new AtlasSection{Title="Recent regional history",Timeline=f.Events.Where(e=>p.Districts.Contains(e.District)||e.Text.Contains(p.Name)).TakeLast(24).Select(e=>F(Year((int)(e.Seconds/SimulationTime.Year)),e.Text)).ToArray()}}};
        }
    }
}
