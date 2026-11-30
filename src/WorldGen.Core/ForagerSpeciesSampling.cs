using System;
namespace WorldGen.Core
{
    public sealed partial class Prehistory
    {
        // Sapiens occupy the leading query range. Other species retain separate
        // stable band identities and mobile homes, even in a farming district.
        static int SapiensLineage(ForagerState f)=>Array.FindIndex(f.Lineages,l=>l.PlayerSpecies);
        static int SpeciesPeople(ForagerState f,ForagerCohort c,int lineage)
        {
            double population=Math.Min(int.MaxValue,Math.Max(0,ForagerDemography.Present(f,c))),before=0,total=0;
            for(int k=0;k<f.Lineages.Length;k++)total+=f.SpeciesShare(c,k);if(total<=0)return 0;
            int sapiens=SapiensLineage(f);if(lineage!=sapiens&&sapiens>=0)before=f.SpeciesShare(c,sapiens);
            if(lineage!=sapiens)for(int k=0;k<lineage;k++)if(k!=sapiens)before+=f.SpeciesShare(c,k);
            return Math.Max(0,(int)Math.Floor(population*Math.Min(1,(before+f.SpeciesShare(c,lineage))/total))-(int)Math.Floor(population*Math.Min(1,before/total)));
        }
        public static ForagerCulture ForagerBandCulture(ForagerState f,ForagerBandSample band)
        {
            var culture=f.Cultures[band.Culture];if(ForagerSpeciesTechnology.Sapiens(f,band.Lineage)||culture.Residence==ForagerResidence.ResidentialMobility)return culture;
            culture=culture.Copy();culture.Residence=ForagerResidence.ResidentialMobility;return culture;
        }
        ForagerCulture SpeciesCulture(ForagerState f,ForagerCohort c,int lineage)
            =>ForagerBandCulture(f,new ForagerBandSample{Culture=c.Culture,Lineage=lineage});
        int SpeciesBandCount(ForagerState f,ForagerCohort c,int lineage)
        {
            int population=SpeciesPeople(f,c,lineage);if(population<=0)return 0;
            var d=f.Districts[c.District];var culture=SpeciesCulture(f,c,lineage);
            var projected=ForagerSpeciesTechnology.Sapiens(f,lineage)?ForagerAdoption.Project(f,c):ForagerSpeciesTechnology.Ancestral(f,c);
            if(culture.Residence==ForagerResidence.SettledVillage)
            {
                var geometry=ForagerGeometry.GetValue(f.Districts,_=>new ForagerGeometryIndex(World,f));
                return Math.Min(geometry.VillageHomeSlots[d.Id],Math.Max(1,SettledCommunityCount(population,SettledCommunityTarget(World.Recipe.Seed,d,projected,culture))));
            }
            ForagerEnvironment environment=default;
            if(culture.Residence!=ForagerResidence.ResidentialMobility)
            {environment=ForagerEcology.At(World.Recipe.Seed,d,f.Seconds/(double)SimulationTime.Year,World.ElevationM[d.Cell]);if(d.Id<f.Biota.Length)environment=ForagerBiota.Apply(environment,f.Biota[d.Id]);}
            return Math.Max(1,(int)Math.Round(population/ResidentialCommunityTarget(World.Recipe.Seed,d,projected,culture,environment)));
        }
        public int ForagerSapiensBandCount(PrehistoryState s,ForagerCohort c)
        {int lineage=SapiensLineage(s.Foragers);return lineage<0?0:SpeciesBandCount(s.Foragers,c,lineage);}
        (int lineage,int ordinal,int population,int count) SpeciesBand(ForagerState f,ForagerCohort c,int ordinal)
        {
            int sapiens=SapiensLineage(f),count=sapiens<0?0:SpeciesBandCount(f,c,sapiens);
            if(ordinal<count)return(sapiens,ordinal,SpeciesPeople(f,c,sapiens),count);ordinal-=count;
            for(int k=0;k<f.Lineages.Length;k++)if(k!=sapiens)
            {count=SpeciesBandCount(f,c,k);if(ordinal<count)return(k,ordinal,SpeciesPeople(f,c,k),count);ordinal-=count;}
            throw new ArgumentOutOfRangeException(nameof(ordinal));
        }
        static int SpeciesBandKey(ForagerState f,int lineage,int ordinal)
            =>ForagerSpeciesTechnology.Sapiens(f,lineage)?ordinal:unchecked((lineage+1)*0x10000000+ordinal);
        public long ForagerBandIdentity(PrehistoryState state,ForagerCohort c,int ordinal)
        {var part=SpeciesBand(state.Foragers,c,ordinal);return ForagerBandId(c.Id,SpeciesBandKey(state.Foragers,part.lineage,part.ordinal));}
        public int ForagerBandOrdinal(PrehistoryState state,long identity)
        {
            var f=state.Foragers;int cohort=(int)(identity>>32)-1;var c=ForagerResident(f,cohort);if(c==null)return -1;
            uint address=(uint)identity-1;int species=(int)(address>>28)-1,local=(int)(address&0x0fffffff);
            if(species<0)return local;int result=ForagerSapiensBandCount(state,c);
            for(int k=0;k<species;k++)if(!ForagerSpeciesTechnology.Sapiens(f,k))result+=SpeciesBandCount(f,c,k);
            return result+local;
        }
        ForagerCohort SpeciesBandTechnology(ForagerState f,ForagerCohort c,int lineage)
        {
            var view=ForagerSpeciesTechnology.Sapiens(f,lineage)?ForagerAdoption.Project(f,c):ForagerSpeciesTechnology.Ancestral(f,c);
            view=ForagerSpeciesTechnology.PopulationView(view,SpeciesPeople(f,c,lineage)/Math.Max(1,c.Population));
            view.Lineage=lineage;view.ProgressiveShare=ForagerSpeciesTechnology.Sapiens(f,lineage)?1:0;return view;
        }
    }
}
