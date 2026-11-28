using System;
using System.Collections.Generic;
using System.Linq;

namespace WorldGen.Core
{
    [Serializable] public sealed class CropPatch
    {
        public Possession Founder;public BuildingFootprint Outline;
        public double PlantedCalendarDay,LastCalendarDay,MaturityCalendarDay,LastTendedCalendarDay,LastWateredCalendarDay=-1;
        public double GrowingDays,RequiredGrowingDays,GrowthRate,YieldBonus;
        public double StandingHeadsKg,StandingStrawKg,TotalHarvestedHeadsKg,TotalHarvestedStrawKg;
        public double SiteQuality,Moisture,Latitude,MeanTemperatureC;
        public CropPatch Copy(){var p=(CropPatch)MemberwiseClone();p.Founder=Founder?.Copy();p.Outline=Outline?.Copy();return p;}
    }
    /// <summary>Finite local annual crops. These are derived regional edible
    /// seed plants, not a universal wheat species or a flooded rice simulation.</summary>
    public static class NeolithicAgriculture
    {
        public const double MaximumAreaM2=10000;
        public static string FamilyName(int family)=>family==1?"cool-season grain":family==2?"warm-season small grain":family==3?"moist-margin grain":"unknown grain";
        public static BuildingFootprint DefaultOutline()=>BuildingFootprint.RoundedRectangle(3,4,.65);
        public static ForageProduct Source(GroundSpecialist plant)
        {
            if(plant==null||plant.Form!=SpecialistForm.Spike||plant.HeightM<.35||plant.HeightM>2||plant.Shade>.45||plant.MaxSalinity>.2||
                plant.MaxWarmC<14||plant.MinWarmC>30||Rng.Value(plant.MorphologyCode&~15,"edible-grain-lineage",0)>=.42)return null;
            int family=plant.Moisture>=.72?3:(plant.MinWarmC+plant.MaxWarmC)*.5>=24?2:1;
            string species=plant.Name+" ("+FamilyName(family)+")";
            return new ForageProduct{Key=plant.MorphologyCode+"/grain-heads",CropId="wild-grain-"+(plant.MorphologyCode&~15),CropFamily=family,
                Species=species,Kind=PossessionKind.GrainHeads,MassKg=.10+plant.HeightM*.07,KcalPerKg=2108,WaterPerKg=.14,Toxicity=0,DelayHours=0,
                SeasonCentre=family==1?.64:family==2?.7:.62,SeasonWidth=.16,Tint=new V(.67,.53,.26)};
        }
        public static void MarkSeed(Possession item,ForageProduct source)
        {
            if(item==null||source==null||source.Kind!=PossessionKind.GrainHeads||string.IsNullOrEmpty(source.CropId)||source.CropFamily<1||source.CropFamily>3)return;
            item.CropId=source.CropId;item.CropFamily=source.CropFamily;item.PropaguleViable=true;
            int split=(source.Key??"").IndexOf('/');if(split>0&&int.TryParse(source.Key.Substring(0,split),out int code))item.PlantMorphologyCode=code;
            item.PlantSeasonCentre=source.SeasonCentre;item.PlantSeasonWidth=source.SeasonWidth;
        }
        // Only callers establishing a finite, previously unvisited household
        // may use this helper. It is not a replenishment rule for existing plots.
        public static Possession CreateSeed(int family,V position,double kg,string species="",string cropId="")
        {
            if(family<1||family>3||!double.IsFinite(kg)||kg<=0)throw new ArgumentException("A crop family and finite seed mass are required.");
            var seed=PortableTechnology.Create(PossessionKind.CleanGrain,position);seed.CropFamily=family;
            seed.FoodSpecies=string.IsNullOrWhiteSpace(species)?"Regional "+FamilyName(family):species;
            seed.CropId=string.IsNullOrEmpty(cropId)?"regional-grain-"+family+"-"+Rng.StreamHash(seed.FoodSpecies):cropId;
            seed.PlantMorphologyCode=unchecked((int)Rng.StreamHash(seed.CropId));seed.PropaguleViable=true;seed.PlantSeasonCentre=family==2?.7:.64;seed.PlantSeasonWidth=.16;
            seed.FoodKcalPerKg=3400;seed.FoodWaterPerKg=.11;seed.FoodSourceKind=PossessionKind.CleanGrain;Foraging.Resize(seed,kg);return seed;
        }
        public static bool Viable(Possession seed)=>seed!=null&&seed.Kind==PossessionKind.CleanGrain&&seed.PropaguleViable&&!seed.Cooked&&!seed.Burnt&&!seed.Smoked&&
            seed.CropFamily>=1&&seed.CropFamily<=3&&!string.IsNullOrWhiteSpace(seed.CropId)&&!string.IsNullOrWhiteSpace(seed.FoodSpecies)&&seed.FoodToxicity<=.05&&seed.FoodKcalPerKg>0&&double.IsFinite(seed.MassKg)&&seed.MassKg>0;
        public static double SeedMass(Possession seed,BuildingFootprint outline)=>(outline??DefaultOutline()).Area*(seed?.CropFamily==2?.009:seed?.CropFamily==3?.016:.018);
        static double Required(int family)=>family==2?70:family==3?105:90;
        static double Rate(WildPlantSite site,int family)
        {
            double thermal=D.Clamp((site.MeanTemperatureC-(family==2?6:family==3?4:-2))/16,.5,1);
            return(.65+.35*site.Quality)*(.6+.4*D.Clamp(site.Moisture))*thermal;
        }
        static void Season(double latitude,int family,out double shift,out double start,out double length)
        {shift=latitude<0?182.5:0;start=Math.Abs(latitude)<23?0:family==2?100:family==3?85:50;length=Math.Abs(latitude)<23?365:family==2?185:family==3?205:235;}
        static double ActiveThrough(double day,double latitude,int family)
        {Season(latitude,family,out double shift,out double start,out double length);double phase=day+shift,year=Math.Floor(phase/365);return year*length+D.Clamp(phase-year*365-start,0,length);}
        static double Maturity(double day,WildPlantSite site,int family)
        {
            Season(site.Latitude,family,out double shift,out double start,out double length);
            double target=ActiveThrough(day,site.Latitude,family)+Required(family)/Rate(site,family),year=Math.Floor(target/length),remaining=target-year*length;
            return(remaining<1e-8?(year-1)*365+start+length:year*365+start+remaining)-shift;
        }
        public static string PlantReason(Possession seed,WildPlantSite site,double calendarDay,BuildingFootprint outline=null)
        {
            if(!Viable(seed))return "Use whole, uncooked clean grain from an actual edible seed plant; thresh grain heads first.";
            if(!double.IsFinite(calendarDay)||calendarDay<0)return "The planting calendar is unavailable.";
            outline=outline??DefaultOutline();try{outline.Validate();}catch(ArgumentException){return "Mark a simple cultivated outline.";}
            if(outline.Area<1||outline.Area>MaximumAreaM2)return "A local cultivated plot must cover 1–10,000 square metres.";
            if(seed.MassKg+1e-9<SeedMass(seed,outline))return "Keep enough actual grain to sow this whole patch.";
            if(site.Terrain.Underwater||double.IsFinite(site.Terrain.WaterSurfaceM)&&site.Terrain.WaterSurfaceM>site.Terrain.ElevationM+.02||site.Terrain.Ground.Salinity>.12)return "Choose unsalted soil above standing water; these crops are not flooded paddy rice.";
            if(!double.IsFinite(site.Quality)||site.Quality<.2||site.Terrain.Ground.RootSupport<.2||site.Terrain.Ground.DepthM<.2||site.Terrain.Ground.WaterCapacityMm<35||site.Terrain.Ground.Gravel>.55||site.Terrain.Forest.Coverage>.45)return "Crops need deeper rooting soil and open light, not bare rock or dense shade.";
            if(!double.IsFinite(site.Slope)||site.Slope<0||site.Slope>.3)return "Choose a gentler cultivated patch.";
            if(!double.IsFinite(site.Latitude)||Math.Abs(site.Latitude)>90||!double.IsFinite(site.MeanTemperatureC)||!double.IsFinite(site.TemperatureC)||!double.IsFinite(site.Moisture)||
                site.TemperatureC<(seed.CropFamily==2?14:seed.CropFamily==3?12:6)||site.TemperatureC>38||site.MeanTemperatureC<(seed.CropFamily==2?13:seed.CropFamily==3?10:5)||site.MeanTemperatureC>34)return "Wait for unfrozen weather suitable for this regional grain.";
            if(site.Moisture<(seed.CropFamily==3?.65:seed.CropFamily==2?.25:.35)||site.Moisture>1)return "This regional grain needs a more suitable supply of soil moisture.";
            Season(site.Latitude,seed.CropFamily,out double shift,out double start,out double length);double within=(calendarDay+shift)%365;
            if(within<start||within>=start+length||Maturity(calendarDay,site,seed.CropFamily)>calendarDay+(start+length-within)+1e-7)return "Wait for the next sowing season; there is not enough growing time left this season.";
            return "";
        }
        public static CampObject Plant(CampState camp,Possession seed,V position,WildPlantSite site,double calendarDay,out string reason,BuildingFootprint outline=null)
        {
            if(camp==null||!double.IsFinite(position.Length)||Math.Abs(position.Length-1)>1e-5)throw new ArgumentException("A camp and unit-world position are required.");
            reason=PlantReason(seed,site,calendarDay,outline);if(reason.Length>0)return null;outline=(outline??DefaultOutline()).Copy();double kg=SeedMass(seed,outline);
            var founder=seed.Copy();founder.Id="sown-"+Guid.NewGuid().ToString("N");founder.NaturalId=0;founder.Position=position;founder.Place=PossessionPlace.Ground;founder.ContainerId="";Foraging.Resize(founder,kg);
            if(seed.MassKg-kg<1e-8)seed.MassKg=0;else Foraging.Resize(seed,seed.MassKg-kg);
            var crop=new CropPatch{Founder=founder,Outline=outline,PlantedCalendarDay=calendarDay,LastCalendarDay=calendarDay,LastTendedCalendarDay=calendarDay,
                MaturityCalendarDay=Maturity(calendarDay,site,founder.CropFamily),RequiredGrowingDays=Required(founder.CropFamily),GrowthRate=Rate(site,founder.CropFamily),
                SiteQuality=site.Quality,Moisture=site.Moisture,Latitude=site.Latitude,MeanTemperatureC=site.MeanTemperatureC};
            var obj=new CampObject{Kind=CampKind.CropPatch,Position=position,SoilDepthM=site.Terrain.Ground.DepthM,LastSimulatedSeconds=camp.SimulatedSeconds,Crops=crop};camp.Objects.Add(obj);return obj;
        }
        public static double Growth(CampObject obj)=>obj?.Crops is CropPatch crop?D.Clamp(crop.GrowingDays/crop.RequiredGrowingDays):0;
        public static double AvailableHeadsKg(CampObject obj)=>obj?.Crops?.StandingHeadsKg??0;
        static double PotentialHeads(CropPatch crop)=>crop.Outline.Area*(crop.Founder.CropFamily==2?.26:.32)*(.6+.4*crop.SiteQuality)*(.6+.4*crop.Moisture)*(1+crop.YieldBonus);
        static double LossDose(CropPatch crop,double day)=>Math.Max(0,day-crop.MaturityCalendarDay-24)/26;
        public static void Advance(CampObject obj,double calendarDay)
        {
            var crop=obj?.Crops;if(obj?.Kind!=CampKind.CropPatch||crop==null)return;
            if(!double.IsFinite(calendarDay)||calendarDay<0)throw new ArgumentOutOfRangeException(nameof(calendarDay));if(calendarDay<=crop.LastCalendarDay)return;
            double from=crop.LastCalendarDay;
            crop.GrowingDays=Math.Min(crop.RequiredGrowingDays,Math.Max(0,ActiveThrough(calendarDay,crop.Latitude,crop.Founder.CropFamily)-ActiveThrough(crop.PlantedCalendarDay,crop.Latitude,crop.Founder.CropFamily))*crop.GrowthRate);
            if(from<crop.MaturityCalendarDay&&calendarDay>=crop.MaturityCalendarDay){crop.StandingHeadsKg=PotentialHeads(crop);crop.StandingStrawKg=crop.StandingHeadsKg*(crop.Founder.CropFamily==2?1.2:1.5);}
            double survival=Math.Exp(-(LossDose(crop,calendarDay)-LossDose(crop,from)));crop.StandingHeadsKg*=survival;crop.StandingStrawKg*=survival;
            if(calendarDay>=crop.MaturityCalendarDay+180)crop.StandingHeadsKg=crop.StandingStrawKg=0;crop.LastCalendarDay=calendarDay;
        }
        public static string HarvestReason(CampObject obj,double calendarDay,double temperatureC)
        {
            if(obj?.Kind!=CampKind.CropPatch||obj.Crops==null)return "Choose an actual cultivated grain patch.";Advance(obj,calendarDay);var crop=obj.Crops;
            if(calendarDay<crop.MaturityCalendarDay)return "The annual crop needs a growing season before harvest.";
            if(!double.IsFinite(temperatureC)||temperatureC< -2)return "Wait for unfrozen harvest conditions.";
            return crop.StandingHeadsKg<.005?"This annual crop is harvested or lost. Sow fresh reserved seed for another crop.":"";
        }
        public static List<Possession> Harvest(CampObject obj,double calendarDay,double temperatureC,double requestedHeadKg=.5)
        {
            var result=new List<Possession>();if(!double.IsFinite(requestedHeadKg)||requestedHeadKg<=0||HarvestReason(obj,calendarDay,temperatureC).Length>0)return result;
            var crop=obj.Crops;double heads=Math.Min(requestedHeadKg,crop.StandingHeadsKg),straw=crop.StandingStrawKg*heads/crop.StandingHeadsKg;
            crop.StandingHeadsKg-=heads;crop.StandingStrawKg-=straw;crop.TotalHarvestedHeadsKg+=heads;crop.TotalHarvestedStrawKg+=straw;
            Possession Product(PossessionKind kind,double kg)
            {var p=PortableTechnology.Create(kind,obj.Position);NeolithicCrafting.Finish(p,new NeolithicCrafting.CropSource(crop.Founder),"");p.PropaguleViable=kind==PossessionKind.GrainHeads;p.FoodKcalPerKg=kind==PossessionKind.GrainHeads?2108:0;p.FoodWaterPerKg=kind==PossessionKind.GrainHeads?.14:.12;Foraging.Resize(p,kg);return p;}
            result.Add(Product(PossessionKind.GrainHeads,heads));if(straw>1e-8)result.Add(Product(PossessionKind.Straw,straw));return result;
        }
        public static bool Tend(CampObject obj,double calendarDay)
        {Advance(obj,calendarDay);var crop=obj?.Crops;if(crop==null||calendarDay>=crop.MaturityCalendarDay||calendarDay-crop.LastTendedCalendarDay<7)return false;crop.LastTendedCalendarDay=calendarDay;crop.YieldBonus=Math.Min(.25,crop.YieldBonus+.04);return true;}
        public static double WaterLitres(CampObject obj)=>Math.Max(.5,(obj?.Crops?.Outline.Area??0)*.1);
        public static bool Water(CampObject obj,Possession vessel,double calendarDay)
        {
            Advance(obj,calendarDay);var crop=obj?.Crops;double litres=WaterLitres(obj);
            if(crop==null||calendarDay>=crop.MaturityCalendarDay||crop.LastWateredCalendarDay>=0&&calendarDay-crop.LastWateredCalendarDay<3||!PaleolithicWater.Vessel(vessel)||vessel.WaterLitres+1e-9<litres||vessel.WaterSalinityPpt>2)return false;
            PaleolithicWater.Drain(vessel,litres);crop.LastWateredCalendarDay=calendarDay;crop.YieldBonus=Math.Min(.25,crop.YieldBonus+.025);return true;
        }
        public static void ValidateItem(Possession item)
        {
            if(item.CropFamily<0||item.CropFamily>3||item.CropId!=null&&item.CropId.Length>96||item.CropFamily==0&&!string.IsNullOrEmpty(item.CropId)||item.CropFamily>0&&(string.IsNullOrWhiteSpace(item.CropId)||string.IsNullOrWhiteSpace(item.FoodSpecies)))throw new ArgumentException("Invalid crop provenance.");
        }
        public static void Validate(CampObject obj)
        {
            var crop=obj.Crops;if(obj.Kind!=CampKind.CropPatch){if(crop!=null)throw new ArgumentException("Crop state belongs to a cultivated patch.");return;}
            if(crop==null||crop.Founder==null||!Viable(crop.Founder)||crop.Outline==null||obj.Materials.Count>0||obj.Blueprint!=null||obj.WildPlants!=null)throw new ArgumentException("Invalid crop patch.");
            crop.Outline.Validate();Foraging.ValidateFood(crop.Founder);
            if(crop.Outline.Area<1||crop.Outline.Area>MaximumAreaM2||new[]{crop.PlantedCalendarDay,crop.LastCalendarDay,crop.MaturityCalendarDay,crop.LastTendedCalendarDay,crop.GrowingDays,crop.RequiredGrowingDays,crop.GrowthRate,crop.YieldBonus,crop.StandingHeadsKg,crop.StandingStrawKg,crop.TotalHarvestedHeadsKg,crop.TotalHarvestedStrawKg}.Any(v=>!double.IsFinite(v)||v<0)||
                crop.LastCalendarDay<crop.PlantedCalendarDay||crop.MaturityCalendarDay<crop.PlantedCalendarDay+14||crop.MaturityCalendarDay>crop.PlantedCalendarDay+366||crop.LastTendedCalendarDay>crop.LastCalendarDay||!double.IsFinite(crop.LastWateredCalendarDay)||crop.LastWateredCalendarDay< -1||crop.LastWateredCalendarDay>crop.LastCalendarDay||
                crop.RequiredGrowingDays<30||crop.RequiredGrowingDays>180||crop.GrowthRate<=0||crop.GrowthRate>1||crop.GrowingDays>crop.RequiredGrowingDays+1e-6||crop.YieldBonus>.25||!double.IsFinite(crop.SiteQuality)||crop.SiteQuality<.2||crop.SiteQuality>1||!double.IsFinite(crop.Moisture)||crop.Moisture<0||crop.Moisture>1||!double.IsFinite(crop.Latitude)||Math.Abs(crop.Latitude)>90||!double.IsFinite(crop.MeanTemperatureC)||Math.Abs(crop.MeanTemperatureC)>60||
                crop.StandingHeadsKg+crop.TotalHarvestedHeadsKg>PotentialHeads(crop)+1e-6||crop.StandingStrawKg+crop.TotalHarvestedStrawKg>PotentialHeads(crop)*1.5+1e-6||Math.Abs(crop.Founder.MassKg-SeedMass(crop.Founder,crop.Outline))>1e-6)throw new ArgumentException("Invalid annual crop clock or stock.");
        }
    }
}
