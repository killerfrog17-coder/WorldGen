using System;
using System.Linq;
using WorldGen.Core;
using WorldGen.Serialization;

static class WildPlantPatchTests
{
    public static void Run()
    {
        int checks=0;void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message);}
        V at=new V(1,0,0);
        var ground=new LocalTerrainSample{WaterSurfaceM=double.NaN,Ground=new GroundProfile{DepthM=.7,WaterCapacityMm=120,Fertility=.8,Drainage=.7,Gravel=.05,PH=6.5},Forest=new ForestCoverProfile{Coverage=.1}};
        var site=new WildPlantSite(ground,45,14,18,.85,.05);
        ForageProduct Product(PossessionKind kind=PossessionKind.EdibleRoot)=>new ForageProduct{Key=kind==PossessionKind.EdibleRoot?"1248/root":"8244/food",Species="Local wild food plant",Kind=kind,MassKg=.24,KcalPerKg=kind==PossessionKind.EdibleRoot?900:600,WaterPerKg=.73,Toxicity=0,DelayHours=1,SeasonCentre=.64,SeasonWidth=kind==PossessionKind.EdibleRoot?.36:.12,Tint=new V(.5,.4,.2)};
        Possession Food(PossessionKind kind=PossessionKind.EdibleRoot)=>Foraging.Gather(Product(kind),at);
        CampObject Plant(CampState camp,PossessionKind kind=PossessionKind.EdibleRoot,double day=100)
        {var food=Food(kind);var patch=WildPlantPatches.Plant(camp,food,at,site,day,out string reason);Check(patch!=null,"Actual gathered propagules plant: "+reason);Check(Math.Abs(food.MassKg-(.24-WildPlantPatches.PlantingMass(food)))<1e-9,"Only the planted material portion is consumed");return patch;}
        var raw=Food();Check(raw.PropaguleViable&&raw.PlantMorphologyCode==1248&&Math.Abs(raw.PlantSeasonWidth-.36)<1e-12,"Gathered root retains species propagation and season metadata");
        foreach(string condition in new[]{"cooked","dried","burnt","smoked","too-small","anonymous","toxic","meal"})
        {
            var p=Food();if(condition=="cooked")p.Cooked=true;if(condition=="dried")p.Dried=true;if(condition=="burnt")p.Burnt=true;if(condition=="smoked")p.Smoked=true;if(condition=="too-small")Foraging.Resize(p,.02);if(condition=="anonymous")p.FoodSpecies="";if(condition=="toxic")p.FoodToxicity=.5;if(condition=="meal")p.Kind=PossessionKind.PlantMeal;
            var camp=new CampState();double mass=p.MassKg;Check(WildPlantPatches.Plant(camp,p,at,site,100,out _)==null&&camp.Objects.Count==0&&p.MassKg==mass,"Nonviable "+condition+" input cannot summon a patch or consume material");
        }
        Check(!WildPlantPatches.Viable(PortableTechnology.Create(PossessionKind.EdibleRoot,at)),"Anonymous generated food is not automatically viable planting stock");
        var flooded=ground;flooded.WaterSurfaceM=1;flooded.WaterMaskM=1;flooded.ElevationM=0;
        Check(WildPlantPatches.PlantReason(raw,new WildPlantSite(flooded,45,14,18,.8)).Length>0,"Submerged ground rejected");
        var saline=ground;saline.Ground.Salinity=.6;
        Check(WildPlantPatches.PlantReason(raw,new WildPlantSite(saline,45,14,18,.8)).Length>0,"Saline ground rejected");
        Check(WildPlantPatches.PlantReason(raw,new WildPlantSite(ground,45,14,-5,.8)).Length>0,"Frozen season rejected");
        Check(WildPlantPatches.PlantReason(raw,new WildPlantSite(ground,45,14,18,.1)).Length>0,"Arid establishment site rejected");
        Check(WildPlantPatches.PlantReason(raw,new WildPlantSite(ground,45,14,18,.8,.7)).Length>0,"Steep planting site rejected");
        var state=new CampState();var direct=Plant(state);var frequent=direct.Copy();
        Check(WildPlantPatches.Harvest(direct,100,18)==null&&WildPlantPatches.Growth(direct)==0,"New planting has no immediate food yield");
        WildPlantPatches.Advance(direct,300);for(int day=101;day<=300;day++)WildPlantPatches.Advance(frequent,day);
        Check(Math.Abs(direct.WildPlants.GrowingDays-frequent.WildPlants.GrowingDays)<1e-8&&Math.Abs(direct.WildPlants.LivingCover-frequent.WildPlants.LivingCover)<1e-8&&Math.Abs(WildPlantPatches.AvailableKg(direct)-WildPlantPatches.AvailableKg(frequent))<1e-8,"Direct date and daily queries agree for seasonal growth, neglect and harvest stock");
        Check(WildPlantPatches.HarvestReason(direct,300,18)=="","Established stand can be gathered in season");
        double ready=WildPlantPatches.AvailableKg(direct);var harvested=WildPlantPatches.Harvest(direct,300,18,10);
        Check(harvested!=null&&Math.Abs(harvested.MassKg-ready)<1e-9&&WildPlantPatches.AvailableKg(direct)==0&&WildPlantPatches.Harvest(direct,300,18)==null,"Harvest is bounded by physical stand stock; repeated immediate harvest yields nothing");
        Check(harvested.FoodSpecies==raw.FoodSpecies&&harvested.FoodKcalPerKg==raw.FoodKcalPerKg&&harvested.PropaguleViable&&harvested.Id!=direct.WildPlants.Founder.Id,"Harvest retains actual species, nutrition and propagules with a new physical identity");
        Check(WildPlantPatches.Harvest(direct,301,18)==null,"Depleted stand requires regrowth time");
        WildPlantPatches.Advance(direct,515);Check(WildPlantPatches.Harvest(direct,515,-6)==null,"Established food cannot be dug from frozen ground");
        Check(WildPlantPatches.Harvest(direct,515,18)!=null,"Surviving stand regrows through a later growing season");
        var berryState=new CampState();var berries=Plant(berryState,PossessionKind.Berries);
        Check(WildPlantPatches.Harvest(berries,300,18)==null,"Berry seedlings do not yield mature bushes in their first short season");
        Check(WildPlantPatches.Harvest(berries,365*2+234,18)!=null,"Wild berry stand produces after establishment in its actual fruiting season");
        Check(WildPlantPatches.Harvest(berries,365*3+10,18)==null,"Berry harvest remains seasonal after maturity");
        var waterState=new CampState();var watered=Plant(waterState);var unwetted=watered.Copy();var divided=watered.Copy();
        Possession Vessel(double litres,double salt=0){var p=PortableTechnology.Create(PossessionKind.Waterskin,at);PaleolithicWater.Fill(p,new WaterQuality(LocalWaterKind.River,salt,0,0),litres);return p;}
        var shallow=Vessel(.4);Check(!WildPlantPatches.Water(watered,shallow,100)&&shallow.WaterLitres==.4,"Watering cannot manufacture missing water");
        var salty=Vessel(1,20);Check(!WildPlantPatches.Water(watered,salty,100)&&salty.WaterLitres==1,"Salt water is unsuitable for these wild plants");
        var vessel=Vessel(1);double totalMass=vessel.MassKg;Check(WildPlantPatches.Water(watered,vessel,100)&&Math.Abs(vessel.WaterLitres-.5)<1e-9&&Math.Abs(totalMass-vessel.MassKg-.5)<1e-9,"Watering consumes half a litre from an actual vessel");
        Check(!WildPlantPatches.Water(watered,vessel,100)&&vessel.WaterLitres==.5,"Immediate repeat watering is bounded");
        WildPlantPatches.Water(divided,Vessel(1),100);WildPlantPatches.Advance(watered,140);WildPlantPatches.Advance(unwetted,140);for(int day=101;day<=140;day++)WildPlantPatches.Advance(divided,day);
        Check(watered.WildPlants.GrowingDays>unwetted.WildPlants.GrowingDays&&Math.Abs(watered.WildPlants.GrowingDays-divided.WildPlants.GrowingDays)<1e-8,"Finite watering benefit catches up identically across query schedules");
        WildPlantPatches.Advance(watered,260);double cover=watered.WildPlants.LivingCover;
        Check(WildPlantPatches.Tend(watered,260)&&watered.WildPlants.LivingCover>cover&&!WildPlantPatches.Tend(watered,260),"Tending helps a neglected living stand without unlimited repeat actions");
        WildPlantPatches.Advance(watered,10000);Check(watered.WildPlants.LivingCover==0&&WildPlantPatches.Harvest(watered,10000,18)==null&&!WildPlantPatches.Tend(watered,10000),"Long neglected stand dies back and cannot generate food or revive without replanting");
        state.Validate();var restored=WorldJson.Read<CampState>(WorldJson.Write(state));restored.Validate();
        Check(restored.Objects.Single().WildPlants.TotalHarvestedKg==direct.WildPlants.TotalHarvestedKg&&restored.Objects.Single().WildPlants.Founder.PlantMorphologyCode==1248,"Patch growth, depletion and founding species survive current-version save/load");
        var copy=state.Copy();copy.Objects[0].WildPlants.Founder.FoodSpecies="Changed";Check(direct.WildPlants.Founder.FoodSpecies!="Changed","Camp copy isolates patch and founder state");
        var broken=state.Copy();broken.Objects[0].WildPlants.SiteQuality=double.NaN;bool rejected=false;try{broken.Validate();}catch(ArgumentException){rejected=true;}Check(rejected,"Corrupt saved patch state rejected");
        Console.WriteLine("PASS "+checks+" wild plant patch material, ecology, seasonal growth, harvest, neglect, cadence and save checks");
    }
}
