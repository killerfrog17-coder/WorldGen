using System;
namespace WorldGen.Core
{
    public static class ForagerPassages
    {
        public static bool Open(int seed,ForagerPassage pass,ForagerDistrict from,ForagerEnvironment a,ForagerEnvironment b,ForagerCohort people,bool sharedProducts=false)
        {
            if(a.IceCover>.86||b.IceCover>.86)return false;
            double Prepared(int k)=>people!=null&&people.Skill.Length>k?(people.TribalAccess!=null?ForagerAdoption.Access(people,k):sharedProducts?ForagerTechnology.MakerAccess(people.Adults,people.Skill[k]):people.Skill[k])*D.Clamp(ForagerTechnology.Materials(from,a,k)*3):0;
            if(pass.MountainBarrier>.85&&Math.Min(a.SummerC,b.SummerC)<4&&Prepared(14)<.5)return false;
            if(!pass.Sea)return true;
            var climate=PaleolithicRules.Climate(seed,a.Years,from.Center.Z);
            if(pass.Shelf&&pass.SeaFallM>0&&pass.SeaFallM<=climate.SeaFallM)return true;
            int distance=pass.WaterDistanceM>0?pass.WaterDistanceM:pass.DistanceM;
            double boat=Prepared(30),navigation=Prepared(ForagerDevelopment.SailingNavigation);
            return distance<=20000&&Prepared(20)>.5||boat>.65&&(distance<=120000||navigation>.4&&distance<=120000+1800000*D.Clamp((navigation-.3)/.7));
        }
        public static bool WaterCrossing(ForagerPassage pass,double years)
            =>pass.Sea&&(!pass.Shelf||pass.SeaFallM<=0||pass.SeaFallM>PaleolithicRules.Climate(0,years,0).SeaFallM);
        public static double SeaVoyageChance(ForagerPassage pass,ForagerCohort people)
        {
            double distance=pass.WaterDistanceM>0?pass.WaterDistanceM:pass.DistanceM;
            double early=.03*Math.Exp(-distance/140000d),navigation=ForagerProduction.Use(people,ForagerDevelopment.SailingNavigation);
            // Routine seafaring changes repeated settlement opportunities, not
            // only the maximum range of a hypothetical one-off boat journey.
            return Math.Max(early,D.Clamp(2*navigation)*Math.Exp(-distance/(300000+1500000*navigation)));
        }
        public static double TravelCostKm(ForagerPassage pass)=>pass.DistanceM/1000.0*(1+2.5*pass.MountainBarrier+1.4*pass.WaterCost+(pass.Sea&&!pass.Shelf?3:0));
        public static double TravelCostKm(ForagerPassage pass,ForagerEnvironment from,ForagerEnvironment to)=>pass.DistanceM/1000.0*(1+2.5*pass.MountainBarrier+1.4*D.Clamp(1-(from.Water+to.Water)*.5)+(WaterCrossing(pass,from.Years)?3:0));
        public static double FrontierKmPerYear(ForagerCohort c,ForagerCulture culture,ForagerDistrict destination,ForagerEnvironment environment,bool sharedProducts=false)
        {
            double Gear(int k)=>c.TribalAccess!=null?ForagerAdoption.Access(c,k):sharedProducts?ForagerTechnology.ProductCoverage(c.Skill[k]):c.Skill[k];
            double winter=D.Clamp((environment.WinterC+15+8*Gear(8)+12*Gear(13)+16*Gear(14))/35);
            return (.2+.7*culture.ExchangeOpenness+.3*D.Clamp(c.Connectivity))*(.35+.65*winter)*(.55+.45*environment.Water)/(1+destination.Relief/2200);
        }
    }
}
