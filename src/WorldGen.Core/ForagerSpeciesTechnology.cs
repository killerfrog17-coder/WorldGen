using System;
namespace WorldGen.Core
{
    // Species accounting is biological membership, not genetic ancestry or the
    // current majority label. Other Homo retain their ancestral material life.
    public static class ForagerSpeciesTechnology
    {
        public static bool Sapiens(ForagerState f,int lineage)=>lineage>=0&&lineage<f.Lineages.Length&&f.Lineages[lineage].PlayerSpecies;
        public static double Share(ForagerState f,ForagerCohort c)
        {double sum=0;for(int k=0;k<f.Lineages.Length;k++)if(Sapiens(f,k))sum+=f.SpeciesShare(c,k);return D.Clamp(sum);}
        public static double Population(ForagerState f,ForagerCohort c)=>ForagerDemography.Present(f,c)*Share(f,c);
        public static bool AncestralMethod(int k)=>k<=8||k==11||k==27||k==28||k==33||k==34||k==35||k==42;
        internal static double[] Original(double[] values)
        {var result=new double[ForagerTechnology.Count];for(int k=0;k<result.Length&&k<values.Length;k++)if(AncestralMethod(k))result[k]=values[k];return result;}
        public static ForagerCohort Ancestral(ForagerState f,ForagerCohort c)
        {
            var p=c.District>=0&&c.District<f.Adoption.Length?f.Adoption[c.District]:null;
            var view=c.TechnologyView(p?.OriginalKnowledge??Original(c.Knowledge),p?.OriginalSkill??Original(c.Skill),p?.OriginalUse??Original(c.Use),null);
            view.ProgressiveShare=0;view.AncestralToolkit=null;return view;
        }
        internal static ForagerCohort PopulationView(ForagerCohort c,double fraction)
        {
            var view=c.TechnologyView(c.Knowledge,c.Skill,c.Use,c.TribalAccess);
            view.Children=c.Children*fraction;view.Adults=c.Adults*fraction;view.Elders=c.Elders*fraction;
            view.ProgressiveShare=1;view.AncestralToolkit=null;return view;
        }
        internal static ForagerCohort Attach(ForagerState f,ForagerCohort source,ForagerCohort view)
        {
            double share=Share(f,source);if(share>=1){view.ProgressiveShare=1;return view;}
            var basic=Ancestral(f,source);if(share<=0)return basic;
            view.ProgressiveShare=share;view.AncestralToolkit=basic;return view;
        }
    }
}
