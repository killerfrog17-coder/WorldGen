using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using WorldGen.Core;
namespace WorldGen.Presentation
{
    // Renderer-only projection of a published checkpoint. Never used by Core
    // simulation actors. Multiple views/borders share one immutable export.
    public sealed class HistoricalMapSnapshot
    {
        sealed class Entry
        {
            public string Hash="";public Lazy<HistoricalMapSnapshot> Value=null!;
            public Entry(PrehistoryState source){Reset(source);}
            public void Reset(PrehistoryState source){Hash=Prehistory.Foraging(source)?"":source.Hash;Value=new Lazy<HistoricalMapSnapshot>(()=>new HistoricalMapSnapshot(source),LazyThreadSafetyMode.ExecutionAndPublication);}
        }
        static readonly ConditionalWeakTable<PrehistoryState,Entry> Entries=new ConditionalWeakTable<PrehistoryState,Entry>();
        readonly PrehistoryState source;readonly int[] cells,resolved,sovereigns,technology,boundaries,claims,languages,ethnicities;readonly long[] remote;
        readonly System.Collections.Generic.Dictionary<int,int> technologySites=new System.Collections.Generic.Dictionary<int,int>();
        public int Count=>Prehistory.Foraging(source)?source.Foragers.CellDistrict.Length:cells.Length/5;
        public static HistoricalMapSnapshot For(PrehistoryState state)
        {
            if(state==null)throw new ArgumentNullException(nameof(state));var entry=Entries.GetValue(state,s=>new Entry(s));Lazy<HistoricalMapSnapshot> value;
            lock(entry){if(!Prehistory.Foraging(state)&&entry.Hash!=state.Hash)entry.Reset(state);value=entry.Value;}return value.Value;
        }
        HistoricalMapSnapshot(PrehistoryState state)
        {
            source=state;
            if(Prehistory.Foraging(state)){cells=resolved=sovereigns=technology=boundaries=claims=languages=ethnicities=Array.Empty<int>();remote=Array.Empty<long>();return;}
            int count=HistoricalCells.Count(state);cells=new int[count*5];
            if(state.History?.Aggregates!=null)state.History.Aggregates.Cells.CopyTo(cells);
            else for(int i=0;i<count;i++){cells[i*5]=HistoricalCells.Culture(state,i);cells[i*5+1]=HistoricalCells.Polity(state,i);cells[i*5+2]=HistoricalCells.Religion(state,i);cells[i*5+3]=HistoricalCells.Market(state,i);cells[i*5+4]=HistoricalCells.Stage(state,i);}
            if(state.History?.RegionalTraditions!=null)for(int i=0;i<count;i++){cells[i*5]=HistoricalCells.Culture(state,i);cells[i*5+2]=HistoricalCells.Religion(state,i);cells[i*5+4]=HistoricalCells.Stage(state,i);}
            resolved=new int[state.History?.Polities.Length??0];
            for(int i=0;i<resolved.Length;i++)resolved[i]=state.History!.Aggregates?.Resolve(i,state.History)??(state.History.Polities[i].EndedYear<0?i:-1);
            remote=new long[resolved.Length];if(state.History?.Aggregates!=null)for(int i=0;i<remote.Length;i++)remote[i]=state.History.Aggregates.Polities[state.History.Aggregates.PopulationCohort(i)].Remote;
            sovereigns=new int[resolved.Length];for(int i=0;i<sovereigns.Length;i++)sovereigns[i]=state.History!.Aggregates?.Empires==null?resolved[i]:HistoricalImperialHierarchy.Sovereign(state,i);
            technology=state.History?.Cultures.Select(c=>c.Technical!=null?WorldEraView.KnowledgeEra(c):HistoricalImperialHierarchy.InstalledPractices(c)).ToArray()??Array.Empty<int>();
            claims=new int[count];for(int i=0;i<count;i++)claims[i]=HistoricalRecognizedClaims.Holder(state,i);
            languages=new int[count];for(int i=0;i<count;i++)languages[i]=Prehistory.PrimarySpokenLanguageAt(state,i);
            ethnicities=new int[count];for(int i=0;i<count;i++)ethnicities[i]=Prehistory.PrimaryEthnicityAt(state,i);
            boundaries=new int[count];for(int i=0;i<count;i++){int p=PoliticalSovereign(i),c=Culture(i);boundaries[i]=p>=0?p:c>=0?-2-c:-1;int key=OverlayId(i,HistoryOverlay.Technology);if(key>=0&&!technologySites.ContainsKey(key))technologySites.Add(key,i);}
        }
        public int TechnologySite(int key)=>technologySites.TryGetValue(key,out int cell)?cell:-1;
        public int Culture(int cell)=>Prehistory.Foraging(source)?ForagerMaps.For(source).Dominant(cell)?.Culture??-1:cell>=0&&cell<Count?cells[cell*5]:-1;
        public int Stage(int cell)=>Prehistory.Foraging(source)?ForagerMaps.For(source).Stage(cell):cell>=0&&cell<Count?cells[cell*5+4]:-1;
        public int Religion(int cell)=>Prehistory.Foraging(source)?ForagerMaps.For(source).Dominant(cell)?.Belief??-1:cell>=0&&cell<Count?cells[cell*5+2]:-1;
        public int Polity(int cell){if(Prehistory.Foraging(source))return ForagerMaps.For(source).Polity(cell);int raw=cell>=0&&cell<Count?cells[cell*5+1]:-1;return raw>=0&&raw<resolved.Length?resolved[raw]:-1;}
        public long RemotePopulation(int cell){if(Prehistory.Foraging(source))return 0;int raw=cell>=0&&cell<Count?cells[cell*5+1]:-1;return raw>=0&&raw<remote.Length?remote[raw]:0;}
        public int Sovereign(int cell){if(Prehistory.Foraging(source))return Polity(cell);int raw=cell>=0&&cell<Count?cells[cell*5+1]:-1;return raw>=0&&raw<sovereigns.Length?sovereigns[raw]:-1;}
        // Recognized external title is deliberately separate from administration,
        // population and local culture. An actual state's territory always wins.
        public int PoliticalSovereign(int cell){if(Prehistory.Foraging(source))return Polity(cell);int p=Sovereign(cell);return p>=0?p:cell>=0&&cell<Count&&claims[cell]>=0?sovereigns[claims[cell]]:-1;}
        // Display provenance only. A title never overrides an actual controller.
        public bool ClaimOnly(int cell)=>Sovereign(cell)<0&&PoliticalSovereign(cell)>=0;
        public int Boundary(int cell)=>Prehistory.Foraging(source)?Polity(cell)>=0?Polity(cell):Culture(cell)>=0?-2-Culture(cell):-1:boundaries[cell];
        public int Boundary(int cell,HistoryOverlay overlay)
        {
            if(Prehistory.Foraging(source))return overlay==HistoryOverlay.States||overlay==HistoryOverlay.Territories?Boundary(cell):OverlayId(cell,overlay);
            if(Prehistory.Paleolithic(source))return OverlayId(cell,overlay);
            if(overlay==HistoryOverlay.Languages)return languages[cell];
            if(overlay==HistoryOverlay.Ethnicities)return ethnicities[cell];
            if(overlay==HistoryOverlay.ReligiousInstitutions)return ReligiousInstitutionIdentity(source,cell);
            if(overlay==HistoryOverlay.Cultures)return Culture(cell);
            if(overlay==HistoryOverlay.Religions)return Religion(cell);
            if(overlay==HistoryOverlay.Technology)return OverlayId(cell,overlay);
            if(overlay==HistoryOverlay.Provinces){int province=HistoricalProvinceIdentity.Of(source,cell);return province>=0?province:Boundary(cell);}
            if(overlay!=HistoryOverlay.Territories)return Boundary(cell);int p=Polity(cell),c=Culture(cell);return p>=0?p:c>=0?-2-c:-1;
        }
        public bool SameBoundaries(HistoricalMapSnapshot? other)
        {if(other==null||other.Count!=Count)return false;if(Prehistory.Foraging(source)||Prehistory.Foraging(other.source))return Prehistory.Foraging(source)&&Prehistory.Foraging(other.source)&&source.Foragers.RegionPolity.SequenceEqual(other.source.Foragers.RegionPolity)&&source.Foragers.RegionResidents.SequenceEqual(other.source.Foragers.RegionResidents);for(int i=0;i<boundaries.Length;i++)if(boundaries[i]!=other.boundaries[i])return false;return true;}
        public int OverlayId(int cell,HistoryOverlay overlay)
        {
            if(Prehistory.Foraging(source))return ForagerMaps.For(source).Id(cell,overlay);
            if(cell<0||cell>=Count||source.Society==null)return -1;int culture=Culture(cell),p=Polity(cell);var h=source.History;
            if(Prehistory.Paleolithic(source))return PaleolithicMaps.For(source).Id(cell,overlay);
            if(overlay==HistoryOverlay.HumanSpecies)return -1;
            if(h==null)return culture>=0&&source.Society.Cultures[culture].Stage==SocietyStage.Civilization?culture:-1;
            if(overlay==HistoryOverlay.Provinces)return HistoricalProvinceIdentity.Of(source,cell);
            if(overlay==HistoryOverlay.Languages)return languages[cell];
            if(overlay==HistoryOverlay.Ethnicities)return ethnicities[cell];
            if(overlay==HistoryOverlay.ReligiousInstitutions)return ReligiousInstitutionIdentity(source,cell);
            if(overlay==HistoryOverlay.Territories)return p;
            if(overlay==HistoryOverlay.Civilizations||overlay==HistoryOverlay.States)p=PoliticalSovereign(cell);
            if(overlay==HistoryOverlay.States)return p;if(overlay==HistoryOverlay.Religions)return Religion(cell);
            if(culture<0&&p>=0)culture=h.Polities[p].CultureId;if(culture<0)return -1;
            if(overlay==HistoryOverlay.Cultures)return culture;if(overlay==HistoryOverlay.Technology)return technology[culture];
            return p>=0?HistoricalRecognizedClaims.Civilization(source,h.Polities[p].CultureId):-1;
        }
        public int ColorId(int cell,HistoryOverlay overlay)
        {return OverlayId(cell,overlay);}
        public static int ReligiousInstitutionIdentity(PrehistoryState state,int cell)
        {
            var a=state.History?.Aggregates;if(a==null||cell<0||cell>=HistoricalCells.Count(state))return -1;
            var local=Prehistory.ReligiousInstitutionAt(state,cell);
            if(local==null)
            {
                int market=HistoricalCells.Market(state,cell);
                if(market>=0&&market<state.Society.Settlements.Length)local=Prehistory.ReligiousInstitutionAt(state,state.Society.Settlements[market].Cell);
            }
            return local!=null&&local.Support>=100&&local.Faith==HistoricalCells.Religion(state,cell)?local.Seat*2:-1;
        }
        public int SelectionId(int cell,HistoryOverlay overlay)
        {
            if(Prehistory.Paleolithic(source))return OverlayId(cell,overlay);
            if(cell<0||cell>=Count||source.History==null)return -1;
            int culture=Culture(cell);
            if(overlay==HistoryOverlay.Technology)
            {int p=Polity(cell);return culture>=0?culture:p>=0?source.History.Polities[p].CultureId:-1;}
            int id=OverlayId(cell,overlay);
            return id>=0?id:SocietyView.PopulationFocus(overlay)&&culture>=0?-2-culture:-1;
        }
    }
}
