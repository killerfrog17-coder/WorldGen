using System;
using System.Linq;

namespace WorldGen.Core
{
    [Serializable] public sealed class WildPlantPatch
    {
        // A descriptor of the consumed founding roots/seed-bearing berries,
        // never a second inventory item or a refundable construction material.
        public Possession Founder;
        public double PlantedCalendarDay,LastCalendarDay,LastTendedCalendarDay,LastWateredCalendarDay=-1;
        public double GrowingDays,HarvestBaselineGrowingDays,LivingCover=1,TotalHarvestedKg;
        public double SiteQuality,Moisture,Latitude,MeanTemperatureC;
        public WildPlantPatch Copy(){var p=(WildPlantPatch)MemberwiseClone();p.Founder=Founder?.Copy();return p;}
    }
    public readonly struct WildPlantSite
    {
        public readonly LocalTerrainSample Terrain;
        public readonly double Latitude,MeanTemperatureC,TemperatureC,Moisture,Slope;
        public WildPlantSite(LocalTerrainSample terrain,double latitude,double meanTemperatureC,double temperatureC,double moisture,double slope=0)
        {Terrain=terrain;Latitude=latitude;MeanTemperatureC=meanTemperatureC;TemperatureC=temperatureC;Moisture=moisture;Slope=slope;}
        public double Quality=>D.Clamp(Terrain.Ground.RootSupport*(1-Terrain.Ground.Gravel*.7)*(1-Terrain.Forest.Coverage*.65));
    }
    /// <summary>Small local stands of wild plants, not domesticated crop fields.
    /// Seasonal growth and neglect catch up analytically on demand, without
    /// replaying missed days or adding plants to broad historical simulation.</summary>
    public static class WildPlantPatches
    {
        public const double RadiusM=1.25,PlantRootKg=.08,PlantBerryKg=.04;
        public static void MarkPropagule(Possession p,ForageProduct source)
        {
            if(p==null||source==null||source.Kind!=PossessionKind.EdibleRoot&&source.Kind!=PossessionKind.Berries)return;
            string key=source.Key??"";int split=key.IndexOf('/');
            if(split<=0||!int.TryParse(key.Substring(0,split),out int code))return;
            p.PropaguleViable=true;p.PlantMorphologyCode=code;p.PlantSeasonCentre=source.SeasonCentre;p.PlantSeasonWidth=source.SeasonWidth;
        }
        public static double PlantingMass(Possession p)=>p?.Kind==PossessionKind.EdibleRoot?PlantRootKg:PlantBerryKg;
        public static bool Viable(Possession p)=>p!=null&&p.PropaguleViable&&(p.Kind==PossessionKind.EdibleRoot||p.Kind==PossessionKind.Berries)&&!p.Cooked&&!p.Burnt&&!p.Dried&&!p.Smoked&&p.MassKg+1e-9>=PlantingMass(p)&&!string.IsNullOrEmpty(p.FoodSpecies)&&p.FoodKcalPerKg>0&&p.FoodToxicity<=.08&&double.IsFinite(p.PlantSeasonCentre)&&p.PlantSeasonCentre>=0&&p.PlantSeasonCentre<1&&double.IsFinite(p.PlantSeasonWidth)&&p.PlantSeasonWidth>0&&p.PlantSeasonWidth<=.5;
        public static string PlantReason(Possession p,WildPlantSite site)
        {
            if(!Viable(p))return "Use fresh whole gathered roots or seed-bearing berries; keep enough for planting.";
            if(site.Terrain.Underwater||site.Terrain.Ground.Salinity>.15)return "These wild plants need unsalted ground above water.";
            if(site.Terrain.Ground.DepthM<.15||site.Terrain.Ground.WaterCapacityMm<30||site.Quality<.12||site.Slope>.45)return "Choose a gentler patch of deeper, moisture-retaining soil with some light.";
            if(!double.IsFinite(site.Quality)||!double.IsFinite(site.Latitude)||Math.Abs(site.Latitude)>90||!double.IsFinite(site.MeanTemperatureC)||!double.IsFinite(site.TemperatureC)||!double.IsFinite(site.Moisture)||!double.IsFinite(site.Slope)||site.MeanTemperatureC< -8||site.MeanTemperatureC>33||site.TemperatureC<3||site.TemperatureC>36)return "Wait for mild weather and unfrozen ground.";
            if(site.Moisture<.25)return "This site is too dry to establish a small un-irrigated wild patch.";
            return "";
        }
        public static CampObject Plant(CampState camp,Possession propagule,V position,WildPlantSite site,double calendarDay,out string reason)
        {
            if(camp==null||!double.IsFinite(calendarDay)||calendarDay<0||!double.IsFinite(position.Length)||Math.Abs(position.Length-1)>1e-5)throw new ArgumentException("A local camp, ground position and calendar day are required.");
            reason=PlantReason(propagule,site);if(reason.Length>0)return null;
            double mass=PlantingMass(propagule);var founder=propagule.Copy();founder.Id="planted-"+Guid.NewGuid().ToString("N");founder.NaturalId=0;founder.Position=position;founder.Place=PossessionPlace.Ground;founder.ContainerId="";Foraging.Resize(founder,mass);
            if(propagule.MassKg-mass<.00001)propagule.MassKg=0;else Foraging.Resize(propagule,propagule.MassKg-mass);
            var patch=new WildPlantPatch{Founder=founder,PlantedCalendarDay=calendarDay,LastCalendarDay=calendarDay,LastTendedCalendarDay=calendarDay,
                SiteQuality=site.Quality,Moisture=D.Clamp(site.Moisture),Latitude=site.Latitude,MeanTemperatureC=site.MeanTemperatureC};
            patch.HarvestBaselineGrowingDays=MaturityDays(patch);
            var c=new CampObject{Kind=CampKind.WildPlantPatch,Position=position,SoilDepthM=site.Terrain.Ground.DepthM,LastSimulatedSeconds=camp.SimulatedSeconds,WildPlants=patch};camp.Objects.Add(c);return c;
        }
        static double MaturityDays(WildPlantPatch p)=>p.Founder.Kind==PossessionKind.EdibleRoot?65:220;
        static double Capacity(WildPlantPatch p)=>(p.Founder.Kind==PossessionKind.EdibleRoot?.9:.65)*(.5+.5*p.SiteQuality);
        static double RegrowthDays(WildPlantPatch p)=>p.Founder.Kind==PossessionKind.EdibleRoot?65:90;
        public static double Growth(CampObject c)=>c?.WildPlants is WildPlantPatch p?D.Clamp(p.GrowingDays/MaturityDays(p)):0;
        // Integral of a recurring growing season; O(1) for a day or a century.
        static double ActiveThrough(double day,double latitude)
        {
            double phase=day+(latitude<0?182.5:0),year=Math.Floor(phase/365),within=phase-year*365;
            if(Math.Abs(latitude)<23)return phase;
            return year*240+Math.Max(0,Math.Min(240,within-65));
        }
        static double ActiveDays(double from,double to,double latitude)=>Math.Max(0,ActiveThrough(to,latitude)-ActiveThrough(from,latitude));
        static double NeglectDose(WildPlantPatch p,double day)=>Math.Max(0,day-p.LastTendedCalendarDay-120)/1100;
        public static void Advance(CampObject c,double calendarDay)
        {
            if(c?.Kind!=CampKind.WildPlantPatch||c.WildPlants==null)return;
            if(!double.IsFinite(calendarDay)||calendarDay<0)throw new ArgumentOutOfRangeException(nameof(calendarDay));
            var p=c.WildPlants;if(calendarDay<=p.LastCalendarDay)return;
            double from=p.LastCalendarDay,days=ActiveDays(from,calendarDay,p.Latitude);
            double thermal=D.Clamp((p.MeanTemperatureC+8)/18),water=.35+.65*p.Moisture;
            double watered=p.LastWateredCalendarDay<0?0:ActiveDays(Math.Max(from,p.LastWateredCalendarDay),Math.Min(calendarDay,p.LastWateredCalendarDay+14),p.Latitude);
            p.GrowingDays+=days*(.5+.5*p.SiteQuality)*thermal*water+watered*.2;
            p.LivingCover*=Math.Exp(-(NeglectDose(p,calendarDay)-NeglectDose(p,from)));if(p.LivingCover<.03)p.LivingCover=0;
            p.LastCalendarDay=calendarDay;
        }
        public static string HarvestReason(CampObject c,double calendarDay,double temperatureC)
        {
            if(c?.Kind!=CampKind.WildPlantPatch||c.WildPlants==null)return "Choose a tended wild-plant patch.";
            Advance(c,calendarDay);var p=c.WildPlants;
            if(p.LivingCover<=0)return "The neglected stand has died back; establish a new patch.";
            if(Growth(c)<1)return "The wild plants are still establishing.";
            var season=new ForageProduct{Kind=p.Founder.Kind,SeasonCentre=p.Founder.PlantSeasonCentre,SeasonWidth=p.Founder.PlantSeasonWidth};
            if(!season.Available(calendarDay/365,p.Latitude,temperatureC))return "Not in season, or the ground is frozen.";
            return AvailableKg(c)<.02?"Leave the depleted patch to regrow.":"";
        }
        public static double AvailableKg(CampObject c)
        {
            var p=c?.WildPlants;if(p==null||p.LivingCover<=0)return 0;
            return Math.Min(Capacity(p),Math.Max(0,p.GrowingDays-p.HarvestBaselineGrowingDays)*Capacity(p)/RegrowthDays(p))*p.LivingCover;
        }
        public static Possession Harvest(CampObject c,double calendarDay,double temperatureC,double requestedKg=.2)
        {
            if(!double.IsFinite(requestedKg)||requestedKg<=0||HarvestReason(c,calendarDay,temperatureC).Length>0)return null;
            var p=c.WildPlants;double available=AvailableKg(c),kg=Math.Min(available,requestedKg),remaining=available-kg;
            p.HarvestBaselineGrowingDays=p.GrowingDays-remaining/(Capacity(p)/RegrowthDays(p)*p.LivingCover);
            p.LivingCover=Math.Max(0,p.LivingCover-kg/Capacity(p)*(p.Founder.Kind==PossessionKind.EdibleRoot?.12:.015));p.TotalHarvestedKg+=kg;
            var food=p.Founder.Copy();food.Id="item-"+Guid.NewGuid().ToString("N");food.Position=c.Position;food.ContainerId="";food.CampOwner=null;food.OwnerPerson=food.OwnerGroup=food.OwnerHousehold=0;food.OwnerName=null;food.Place=PossessionPlace.Ground;Foraging.Resize(food,kg);return food;
        }
        public static bool Tend(CampObject c,double calendarDay)
        {
            Advance(c,calendarDay);var p=c?.WildPlants;if(p==null||p.LivingCover<=0||calendarDay-p.LastTendedCalendarDay<7)return false;
            p.LastTendedCalendarDay=calendarDay;p.LivingCover=Math.Min(1,p.LivingCover+.06);return true;
        }
        public static bool Water(CampObject c,Possession vessel,double calendarDay)
        {
            Advance(c,calendarDay);var p=c?.WildPlants;
            if(p==null||p.LivingCover<=0||!PaleolithicWater.Vessel(vessel)||vessel.WaterLitres<.5||vessel.WaterSalinityPpt>2||calendarDay-p.LastWateredCalendarDay<3)return false;
            PaleolithicWater.Drain(vessel,.5);p.LastWateredCalendarDay=calendarDay;return true;
        }
        public static void Validate(CampObject c)
        {
            var p=c.WildPlants;if(c.Kind!=CampKind.WildPlantPatch){if(p!=null)throw new ArgumentException("Wild patch state belongs to a planted patch.");return;}
            if(p==null||p.Founder==null||!Viable(p.Founder)||c.Materials.Count>0||c.Blueprint!=null||new[]{p.PlantedCalendarDay,p.LastCalendarDay,p.LastTendedCalendarDay,p.GrowingDays,p.HarvestBaselineGrowingDays,p.TotalHarvestedKg}.Any(v=>!double.IsFinite(v)||v<0)||!double.IsFinite(p.LastWateredCalendarDay)||p.LastWateredCalendarDay< -1||p.LastCalendarDay<p.PlantedCalendarDay||p.LastTendedCalendarDay>p.LastCalendarDay||p.LastWateredCalendarDay>p.LastCalendarDay||!double.IsFinite(p.LivingCover)||p.LivingCover<0||p.LivingCover>1||!double.IsFinite(p.SiteQuality)||p.SiteQuality<=0||p.SiteQuality>1||!double.IsFinite(p.Moisture)||p.Moisture<0||p.Moisture>1||!double.IsFinite(p.Latitude)||Math.Abs(p.Latitude)>90||!double.IsFinite(p.MeanTemperatureC)||p.MeanTemperatureC< -8||p.MeanTemperatureC>33)throw new ArgumentException("Invalid tended wild-plant patch.");
            Foraging.ValidateFood(p.Founder);
        }
    }
}
