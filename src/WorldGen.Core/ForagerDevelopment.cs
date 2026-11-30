using System;
namespace WorldGen.Core
{
    public enum ForagerDevelopmentStage { MiddlePaleolithic,LatePaleolithic,Epipaleolithic,Mesolithic,Neolithic,CopperAge,BronzeAge,IronAge,Medieval }

    // A query over regional practices. Camps, plots and households remain local
    // projections; these labels never impose a date or advance a farming ledger.
    public static class ForagerDevelopment
    {
        public const int Microliths=43,FishWeirs=44,Dugouts=45,DurableDwellings=46,WildPlantTending=47;
        public const int Cultivation=48,SeedSelection=49,HerdManagement=50,BreedingStock=51,Daub=52,Mudbrick=53,NativeCopper=54,CharcoalHearths=55,CopperSmelting=56,CopperCasting=57;
        public const int Spinning=58,Weaving=59,WoolProcessing=60,AnimalTraction=61,ArdPloughs=62,Wheels=63,TinSourcing=64,BronzeAlloying=65,BronzeCasting=66;
        public const int Bellows=67,IronOrePreparation=68,BloomerySmelting=69,IronForging=70,IronAgriculture=71,SawnBoards=72,Joinery=73,LimeMortar=74,Masonry=75,WrittenAccounts=76,MarketExchange=77,SailingNavigation=78;
        public const int WaterMills=79,WindMills=80,CarburizedSteel=81,QuenchedSteel=82,MailArmour=83,PlateArmour=84,TailoredClothing=85,MedievalConstruction=86,CropRotation=87,ScholarlyLearning=88;
        static double Use(ForagerCohort c,int k)=>c.Use.Length>k?D.Clamp(c.Use[k]):0;
        public static ForagerDevelopmentStage Classify(ForagerCohort c)
        {
            bool production=Use(c,Cultivation)>=.3||Use(c,HerdManagement)>=.3&&Use(c,BreedingStock)>=.2;
            if(production&&Math.Max(Use(c,23),Use(c,32))>=.25)
            {
                // A working smith can use traded blooms/bars. Material life
                // is not forced back into the Neolithic because ore reduction
                // happens in a neighbouring mineral district.
                bool iron=Use(c,IronForging)>=.2;
                // Broad working packages describe local material life. Literacy,
                // armoured elites and one particular mill are not universal gates.
                if(iron&&Use(c,MedievalConstruction)>=.2&&Use(c,TailoredClothing)>=.2&&
                    Math.Max(Use(c,CarburizedSteel),Math.Max(Use(c,WaterMills),Use(c,WindMills)))>=.15)return ForagerDevelopmentStage.Medieval;
                if(iron)return ForagerDevelopmentStage.IronAge;
                if(Use(c,BronzeAlloying)>=.12&&Use(c,BronzeCasting)>=.2)return ForagerDevelopmentStage.BronzeAge;
                return Use(c,NativeCopper)>=.2&&Math.Max(Use(c,CopperSmelting),Use(c,CopperCasting))>=.12?ForagerDevelopmentStage.CopperAge:ForagerDevelopmentStage.Neolithic;
            }
            // Complementary ordinary practices distinguish a lifeway. Merely
            // knowing pottery or one advanced craft does not classify a region.
            double hunting=Math.Max(Use(c,Microliths),Math.Max(Use(c,17),Use(c,25)));
            double aquatic=Math.Max(Use(c,FishWeirs),Math.Max(Use(c,24),Math.Max(Use(c,37),Use(c,Dugouts))));
            double plants=Math.Max(Use(c,WildPlantTending),Math.Min(Use(c,26),Use(c,27)));
            double storage=Math.Max(Use(c,23),Use(c,32));
            int breadth=(hunting>=.25?1:0)+(aquatic>=.25?1:0)+(plants>=.25?1:0);
            bool plantIntensification=Use(c,WildPlantTending)>=.25&&Math.Min(Use(c,26),Use(c,27))>=.35;
            bool aquaticIntensification=(Use(c,FishWeirs)>=.25||Use(c,Dugouts)>=.35)&&Math.Min(aquatic,Use(c,DurableDwellings))>=.25;
            if(breadth>=2&&storage>=.3&&Math.Max(hunting,Math.Max(aquatic,plants))>=.5&&(plantIntensification||aquaticIntensification))return ForagerDevelopmentStage.Mesolithic;
            if(breadth>=2||Use(c,Microliths)>=.25)return ForagerDevelopmentStage.Epipaleolithic;
            return Math.Max(Use(c,17),Math.Max(Use(c,21),Use(c,22)))>=.3?ForagerDevelopmentStage.LatePaleolithic:ForagerDevelopmentStage.MiddlePaleolithic;
        }
        public static string Name(ForagerDevelopmentStage stage)
            =>stage==ForagerDevelopmentStage.Medieval?"Medieval craft and farming communities":stage==ForagerDevelopmentStage.IronAge?"Iron Age food-producing communities":stage==ForagerDevelopmentStage.BronzeAge?"Bronze Age food-producing communities":stage==ForagerDevelopmentStage.CopperAge?"Copper Age food-producing communities":stage==ForagerDevelopmentStage.Neolithic?"Neolithic food-producing communities":stage==ForagerDevelopmentStage.Mesolithic?"Mesolithic forager lifeways":stage==ForagerDevelopmentStage.Epipaleolithic?"Epipaleolithic traditions":stage==ForagerDevelopmentStage.LatePaleolithic?"Late Paleolithic traditions":"Middle Paleolithic traditions";
        public static ForagerDevelopmentStage Frontier(ForagerState f)
        {
            var frontier=ForagerDevelopmentStage.MiddlePaleolithic;
            if(f==null)return frontier;
            foreach(var c in f.Cohorts)if(c.Population>=1){var local=Classify(ForagerAdoption.Project(f,c));if(local>frontier)frontier=local;if(frontier==ForagerDevelopmentStage.Medieval)break;}
            return frontier;
        }
        public static double PlantOpportunity(ForagerDistrict d,ForagerEnvironment e)
        {
            double growing=D.Clamp((d.GrowingDays+(e.MeanC-d.MeanC)*5-45)/150d);
            return D.Clamp(e.Food[0])*growing*D.Clamp((e.SummerC-3)/15d)*D.Clamp(e.Water/.4)*(1-e.IceCover);
        }
        public static double WildPlantSupport(ForagerDistrict d,ForagerEnvironment e,ForagerCohort c)
            =>Use(c,WildPlantTending)*PlantOpportunity(d,e);
        public static double ResidencePotential(ForagerDistrict d,ForagerEnvironment e,ForagerCohort c,bool includeManaged=true,ForagerCulture culture=null)
        {
            double stored=Math.Max(Use(c,23),Use(c,32));
            double aquatic=D.Clamp(e.Food[3]+e.Food[4])*D.Clamp(d.River+d.Coast)*(.3+.7*Math.Max(Use(c,24),Math.Max(Use(c,FishWeirs),Use(c,37))));
            double plants=PlantOpportunity(d,e)*Math.Min(Use(c,26),Use(c,27))*(.55+.45*Math.Max(Use(c,28),Use(c,WildPlantTending)));
            double lean=Math.Max(aquatic*(1-Math.Max(d.Seasonality[3],d.Seasonality[4])*(1-.6*stored)),plants*(1-d.Seasonality[0]*(1-.75*stored)));
            double water=D.Clamp(e.Water/.45),security=D.Clamp((c.FoodSecurity-.3)/.6);
            if(includeManaged)
            {
                var managed=ForagerProduction.Evaluate(d,e,c,culture);
                lean=Math.Max(lean,D.Clamp(managed.Cultivation*(.45+.55*stored)+managed.Herding*Use(c,BreedingStock)*.45)*1.6);
            }
            // Storage already cushions seasonal shortages above and is an
            // explicit admission gate below; applying it again suppresses even
            // rich, reliable aquatic bases.
            return D.Clamp(lean*water*security*(1-e.IceCover));
        }
        public static bool CanMaintainPermanentBase(ForagerDistrict d,ForagerEnvironment e,ForagerCohort c)
            =>c.FoodSecurity>.65&&Math.Max(Use(c,23),Use(c,32))>.3&&ResidencePotential(d,e,c)>=.5;
        public static bool FarmingResidence(ForagerEnvironment e,ForagerCohort c,ForagerLivelihood life)
        {
            // A practice share is a fraction of communities, not the fraction
            // of each household's calories. Use the existing food ledger to
            // distinguish farmers from mobile herders and occasional sowing.
            // Climatic opportunity already limits that ledger's actual yield.
            double share=c.ProgressiveShare;if(share<=0)return false;
            double crops=life.CultivationShare/share,herds=life.HerdingShare/share;
            bool farmDiet=crops>=.35||crops>=.2&&crops+herds>=.6;
            return farmDiet&&Use(c,Cultivation)>=.2&&Math.Max(Use(c,23),Use(c,32))>.3&&
                c.FoodSecurity>.7&&life.WinterSecurity>.5&&e.Water>.25&&e.IceCover<.3;
        }
    }
}
