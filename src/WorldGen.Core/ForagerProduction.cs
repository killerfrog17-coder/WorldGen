using System;
namespace WorldGen.Core
{
    public readonly struct ForagerManagedProduction
    {
        public readonly double Cultivation,Herding,CropReturn,HerdReturn,LaborFraction;
        public ForagerManagedProduction(double cultivation,double herding,double crops,double herds,double labor)
        {Cultivation=cultivation;Herding=herding;CropReturn=crops;HerdReturn=herds;LaborFraction=labor;}
    }
    /// <summary>Regional food-production opportunities and practiced returns.
    /// No fields, animals, plots or households are advanced by this query.</summary>
    public static class ForagerProduction
    {
        public static double Use(ForagerCohort c,int k)=>k<c.Use.Length?D.Clamp(c.Use[k]):0;
        // Same wild-origin province rule and crop climate functions as the
        // existing historical agriculture subsystem, without starting its ledger.
        public static double NativeCropFit(HabitatCell habitat,GroundProfile soil,int crop,int province,int seed,double river)
        {
            double climate=HistoricalCrops.Suitability(habitat,crop,river);
            double occurrence=Rng.Value(seed,"crop-wild-province",unchecked(province*31+crop));
            return climate>.28&&occurrence<.35+.55*climate?climate*soil.FarmFit(crop):0;
        }
        public static void CopperPotential(GroundProfile soil,V point,int seed,out double nativeCopper,out double ore)
        {
            // Sparse derived mineral provinces, not every basalt or limestone.
            // Local acquisition must still survey an actual finite occurrence.
            double mineral=.5+.5*SphereNoise.Sample(point,seed^0x2c985,31);
            double occurrence=D.Clamp((mineral-.69)/.2);
            double host=soil.RockWeight((int)RockFamily.Basalt)+.65*soil.RockWeight((int)RockFamily.Limestone)+.5*soil.RockWeight((int)RockFamily.Sandstone)+.35*soil.RockWeight((int)RockFamily.Metamorphic);
            ore=D.Clamp(occurrence*host*(.35+.65*soil.Weathering));
            nativeCopper=D.Clamp(occurrence*soil.RockWeight((int)RockFamily.Basalt)*.65);
        }
        public static double CropOpportunity(ForagerDistrict d,ForagerEnvironment e)
        {
            double fit=0;foreach(double value in d.CropSuitability)fit=Math.Max(fit,value);
            double warmth=D.Clamp((e.SummerC-7)/13),growing=D.Clamp((d.GrowingDays+(e.MeanC-d.MeanC)*5-65)/125d);
            // A district need not be entirely arable for some households to
            // cultivate its suitable land; retain the raw fit for food limits.
            return D.Clamp(fit*2.5*warmth*growing*D.Clamp(e.Water/.4)*(1-e.IceCover)*(1-.75*e.Drought));
        }
        public static double HerdOpportunity(ForagerDistrict d,ForagerEnvironment e)
            =>D.Clamp(d.HerdOpportunity*2*D.Clamp((e.Productivity-25)/350d)*D.Clamp(e.Water/.4)*(1-e.IceCover)*(1-.6*e.Drought));
        public static ForagerManagedProduction Evaluate(ForagerDistrict d,ForagerEnvironment e,ForagerCohort c)
        {
            double cultivation=Use(c,ForagerDevelopment.Cultivation)*CropOpportunity(d,e);
            double herding=Use(c,ForagerDevelopment.HerdManagement)*HerdOpportunity(d,e);
            double selected=.45+.55*Use(c,ForagerDevelopment.SeedSelection),breeding=.12+.88*Use(c,ForagerDevelopment.BreedingStock);
            double storage=Math.Max(Use(c,23),Use(c,32));
            // Net food after seed reserve/processing and animal maintenance.
            // Comparative person-support/km2 priors, not measured crop yields.
            double cropReturn=.8*cultivation*selected*(.55+.45*storage);
            double herdReturn=.24*herding*breeding*(.55+.45*storage);
            return new ForagerManagedProduction(cultivation,herding,cropReturn,herdReturn,D.Clamp(.45*cultivation+.2*herding,0,.65));
        }
        public static double Materials(ForagerDistrict d,ForagerEnvironment e,int k)
        {
            switch(k)
            {
                case ForagerDevelopment.Cultivation:case ForagerDevelopment.SeedSelection:return CropOpportunity(d,e);
                case ForagerDevelopment.HerdManagement:case ForagerDevelopment.BreedingStock:return HerdOpportunity(d,e);
                case ForagerDevelopment.Daub:return D.Clamp(d.Clay*D.Clamp(e.Water/.3)*(.25+.75*d.Fiber));
                case ForagerDevelopment.Mudbrick:return D.Clamp(d.Clay*D.Clamp(e.Water/.3)*(.5+.5*D.Clamp((1.8-e.Aridity)/1.4)));
                case ForagerDevelopment.NativeCopper:return D.Clamp(d.NativeCopper*4);
                case ForagerDevelopment.CharcoalHearths:return D.Clamp(d.Wood*(.4+.6*d.Clay));
                case ForagerDevelopment.CopperSmelting:return D.Clamp(d.CopperOre*4)*D.Clamp(d.Wood*2)*D.Clamp(d.Clay*3);
                case ForagerDevelopment.CopperCasting:return D.Clamp(Math.Max(d.NativeCopper,d.CopperOre)*4)*D.Clamp(d.Wood*2)*D.Clamp(d.Clay*3);
                default:return 0;
            }
        }
        public static double Demand(ForagerDistrict d,ForagerEnvironment e,ForagerCohort c,int k)
        {
            double pressure=D.Clamp(c.ResourcePressure),stored=Math.Max(Use(c,23),Use(c,32));
            switch(k)
            {
                case ForagerDevelopment.Cultivation:return D.Clamp(.35+.35*pressure+.3*stored);
                case ForagerDevelopment.SeedSelection:return D.Clamp(.25+.75*Use(c,ForagerDevelopment.Cultivation));
                case ForagerDevelopment.HerdManagement:return D.Clamp(.3+.35*pressure+.25*Use(c,25));
                case ForagerDevelopment.BreedingStock:return D.Clamp(.2+.8*Use(c,ForagerDevelopment.HerdManagement));
                case ForagerDevelopment.Daub:case ForagerDevelopment.Mudbrick:return D.Clamp(.2+.4*stored+.4*Math.Max(Use(c,ForagerDevelopment.Cultivation),Use(c,ForagerDevelopment.BreedingStock)));
                case ForagerDevelopment.NativeCopper:return D.Clamp(.3+.35*Use(c,11)+.25*c.Connectivity);
                case ForagerDevelopment.CharcoalHearths:return D.Clamp(.25+.4*Use(c,39)+.35*Use(c,ForagerDevelopment.NativeCopper));
                case ForagerDevelopment.CopperSmelting:return D.Clamp(.2+.8*Use(c,ForagerDevelopment.NativeCopper));
                case ForagerDevelopment.CopperCasting:return D.Clamp(.2+.4*Use(c,ForagerDevelopment.NativeCopper)+.4*Use(c,ForagerDevelopment.CopperSmelting));
                default:return 0;
            }
        }
        public static bool Allowed(ForagerState f,int technique)
            =>technique<ForagerDevelopment.Cultivation||f.DevelopmentCap>=(technique<ForagerDevelopment.NativeCopper?ForagerDevelopmentStage.Neolithic:ForagerDevelopmentStage.CopperAge);
    }
}
