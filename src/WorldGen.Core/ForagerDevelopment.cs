using System;
namespace WorldGen.Core
{
    public enum ForagerDevelopmentStage { MiddlePaleolithic,LatePaleolithic,Epipaleolithic,Mesolithic }

    // A query over regional practices. Camps, plots and households remain local
    // projections; these labels never impose a date or advance a farming ledger.
    public static class ForagerDevelopment
    {
        public const int Microliths=43,FishWeirs=44,Dugouts=45,DurableDwellings=46,WildPlantTending=47;
        static double Use(ForagerCohort c,int k)=>c.Use.Length>k?D.Clamp(c.Use[k]):0;
        public static ForagerDevelopmentStage Classify(ForagerCohort c)
        {
            // Complementary ordinary practices distinguish a lifeway. Merely
            // knowing pottery or one advanced craft does not classify a region.
            double hunting=Math.Max(Use(c,Microliths),Math.Max(Use(c,17),Use(c,25)));
            double aquatic=Math.Max(Use(c,FishWeirs),Math.Max(Use(c,24),Math.Max(Use(c,37),Use(c,Dugouts))));
            double plants=Math.Max(Use(c,WildPlantTending),Math.Min(Use(c,26),Use(c,27)));
            double storage=Math.Max(Use(c,23),Use(c,32));
            int breadth=(hunting>=.25?1:0)+(aquatic>=.25?1:0)+(plants>=.25?1:0);
            if(breadth>=2&&storage>=.3&&Math.Max(hunting,Math.Max(aquatic,plants))>=.5)return ForagerDevelopmentStage.Mesolithic;
            if(breadth>=2||Use(c,Microliths)>=.25)return ForagerDevelopmentStage.Epipaleolithic;
            return Use(c,17)+Use(c,21)+Use(c,22)>1?ForagerDevelopmentStage.LatePaleolithic:ForagerDevelopmentStage.MiddlePaleolithic;
        }
        public static string Name(ForagerDevelopmentStage stage)
            =>stage==ForagerDevelopmentStage.Mesolithic?"Mesolithic forager lifeways":stage==ForagerDevelopmentStage.Epipaleolithic?"Epipaleolithic traditions":stage==ForagerDevelopmentStage.LatePaleolithic?"Late Paleolithic traditions":"Middle Paleolithic traditions";
        public static double PlantOpportunity(ForagerDistrict d,ForagerEnvironment e)
        {
            double growing=D.Clamp((d.GrowingDays+(e.MeanC-d.MeanC)*5-45)/150d);
            return D.Clamp(e.Food[0])*growing*D.Clamp((e.SummerC-3)/15d)*D.Clamp(e.Water/.4)*(1-e.IceCover);
        }
        public static double WildPlantSupport(ForagerDistrict d,ForagerEnvironment e,ForagerCohort c)
            =>Use(c,WildPlantTending)*PlantOpportunity(d,e);
        public static double ResidencePotential(ForagerDistrict d,ForagerEnvironment e,ForagerCohort c)
        {
            double stored=Math.Max(Use(c,23),Use(c,32));
            double aquatic=D.Clamp(e.Food[3]+e.Food[4])*D.Clamp(d.River+d.Coast)*(.3+.7*Math.Max(Use(c,24),Math.Max(Use(c,FishWeirs),Use(c,37))));
            double plants=PlantOpportunity(d,e)*Math.Min(Use(c,26),Use(c,27))*(.55+.45*Math.Max(Use(c,28),Use(c,WildPlantTending)));
            double lean=Math.Max(aquatic*(1-Math.Max(d.Seasonality[3],d.Seasonality[4])*(1-.6*stored)),plants*(1-d.Seasonality[0]*(1-.75*stored)));
            double water=D.Clamp(e.Water/.45),security=D.Clamp((c.FoodSecurity-.3)/.6);
            // Storage already cushions seasonal shortages above and is an
            // explicit admission gate below; applying it again suppresses even
            // rich, reliable aquatic bases.
            return D.Clamp(lean*water*security*(1-e.IceCover));
        }
        public static bool CanMaintainPermanentBase(ForagerDistrict d,ForagerEnvironment e,ForagerCohort c)
            =>c.FoodSecurity>.65&&Math.Max(Use(c,23),Use(c,32))>.3&&ResidencePotential(d,e,c)>=.5;
    }
}
