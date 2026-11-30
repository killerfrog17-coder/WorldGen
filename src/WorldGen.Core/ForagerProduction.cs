using System;
namespace WorldGen.Core
{
    public readonly struct ForagerMetalSupply
    {
        public readonly double Copper,Tin,Iron;
        public ForagerMetalSupply(double copper,double tin,double iron){Copper=D.Clamp(copper);Tin=D.Clamp(tin);Iron=D.Clamp(iron);}
    }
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
        public static void LaterMetalPotential(GroundProfile soil,V point,int seed,out double tinOre,out double ironOre)
        {
            // Tin is confined to sparse mineral provinces with granitic or
            // metamorphic source rock. Weathered alluvium can retain placers;
            // an arbitrary clay bed or basalt is not a cassiterite deposit.
            double tinProvince=D.Clamp((.5+.5*SphereNoise.Sample(point,seed^0x63a27,37)-.68)/.2);
            double tinHost=D.Clamp((soil.RockWeight((int)RockFamily.Granite)+.65*soil.RockWeight((int)RockFamily.Metamorphic)-.25)/.65);
            double placer=soil.Deposit==ParentDeposit.Alluvium?D.Clamp(soil.Gravel+soil.Sand)*soil.Weathering:0;
            tinOre=D.Clamp(tinProvince*tinHost*(.35+.45*soil.Weathering+.2*placer));
            double ironProvince=D.Clamp((.5+.5*SphereNoise.Sample(point,seed^0x4d183,29)-.4)/.35);
            double ironHost=.85*soil.RockWeight((int)RockFamily.Basalt)+.65*soil.RockWeight((int)RockFamily.Metamorphic)+.45*soil.RockWeight((int)RockFamily.Sandstone)+.4*soil.RockWeight((int)RockFamily.Mudstone);
            double bog=D.Clamp((soil.Organic-.08)/.2)*D.Clamp((.45-soil.Drainage)/.4)*D.Clamp(soil.Iron*3)*ironProvince;
            ironOre=D.Clamp(Math.Max(ironProvince*ironHost*(.3+.7*D.Clamp(soil.Iron*2)),bog));
        }
        public static double CropOpportunity(ForagerDistrict d,ForagerEnvironment e)
        {CropPotential(d,e,0,false,out double opportunity);return opportunity;}
        public static double CropHarvestPotential(ForagerDistrict d,ForagerEnvironment e,double selection)
            =>CropPotential(d,e,selection,true,out _);
        static double CropPotential(ForagerDistrict d,ForagerEnvironment e,double selection,bool harvest,out double opportunity)
        {
            opportunity=0;if(e.MeanWater<=0||e.IceCover>=1)return 0;
            double growing=D.Clamp((d.GrowingDays+(e.MeanC-d.MeanC)*5)/180d)/Math.Max(.05,D.Clamp(d.GrowingDays/180d));
            if(growing<=0)return 0;
            double dry=D.Clamp(d.Seasonality[0]),referenceWater=Math.Max(.1,D.Clamp(d.Water+.2*d.River));
            double water=D.Clamp(e.MeanWater/referenceWater),availableWater=D.Clamp(e.MeanWater/.4),best=0;
            double ice=harvest?PaleolithicRules.Climate(0,e.Years,0).Ice:.03,glacial=D.Clamp((ice-.03)/.97);
            double seeds=3+4*D.Clamp(selection),inverseNet=1/(seeds-1);
            // Existing local moisture amplitude, with explicit glacial and
            // seasonal exposure priors. These represent a dry regime during a
            // long review, not one wet year's yield sustained for centuries.
            double deviation=.36/Math.Sqrt(12)*(.5+.5*dry),referenceDry=D.Clamp(1-deviation);
            double dryRegime=D.Clamp(1-deviation*(1+2*glacial));
            double referenceDryNet=NetSeedReturn(seeds,referenceDry,inverseNet);
            for(int crop=0;crop<d.CropSuitability.Length;crop++)
            {
                if(d.CropSuitability[crop]<=0)continue;
                double native=HistoricalCrops.ClimateFit(crop,d.SummerC,d.WinterC,1.3,dry,true);
                double current=HistoricalCrops.ClimateFit(crop,e.SummerC,e.WinterC,1.3,dry,true);
                // Native area retains confirmed local moisture/soil niches;
                // regional means cannot erase a known wet valley.
                double thermal=native>1e-8?current/native:current>0?1:0;
                double area=D.Clamp(d.CropSuitability[crop]*2.5),performance=D.Clamp(thermal*growing);
                opportunity=Math.Max(opportunity,area*performance*availableWater*(1-e.IceCover));
                if(!harvest)continue;
                double carbon=1/(1+(crop==1?.125:.5)*glacial),gross=seeds*carbon;
                double meanNet=NetSeedReturn(gross,performance*water,inverseNet);
                double dryNet=NetSeedReturn(gross,performance*water*dryRegime,inverseNet);
                double buffered=d.CropBufferedFraction[crop];
                // Buffers cover only their actual native habitat fraction.
                // They bridge fast dry regimes, not lost regional mean water.
                double dependable=.5*(meanNet+buffered*meanNet+(1-buffered)*dryNet);
                double reference=.5*(1+buffered+(1-buffered)*referenceDryNet);
                best=Math.Max(best,area*D.Clamp(dependable/reference)*(1-e.IceCover));
            }
            return harvest?best:opportunity;
        }
        // Weather stress acts on gross harvest BEFORE retaining next sowing's
        // seed. Cereal response is experimentally constrained; the three-to-
        // seven gross seed ratio is an explicit aggregate game prior.
        static double NetSeedReturn(double gross,double weather,double inverseNet)=>D.Clamp((gross*weather-1)*inverseNet);
        public static double CropNetYieldFactor(int crop,double ice,double selection,double weather=1)
        {
            if(crop<0)return 0;
            double glacial=D.Clamp((ice-.03)/.97),response=1/(1+(crop==1?.125:.5)*glacial);
            double seedsPerSown=3+4*D.Clamp(selection);
            return NetSeedReturn(seedsPerSown*response,D.Clamp(weather),1/(seedsPerSown-1));
        }
        public static double HerdOpportunity(ForagerDistrict d,ForagerEnvironment e)
            =>D.Clamp(d.HerdOpportunity*2*D.Clamp((e.Productivity-25)/350d)*D.Clamp(e.Water/.4)*(1-e.IceCover)*(1-.6*e.Drought));
        static double HerdNetSupport(ForagerDistrict d,ForagerEnvironment e,ForagerCohort c,ForagerCulture culture,out double keeperWork)
        {
            // Native wild populations are potential founders, not renewable
            // managed food. Replacing slaughtered animals needs actual breeding.
            double breeding=Use(c,ForagerDevelopment.BreedingStock);
            double lean=D.Clamp(e.LeanSeason[0]),water=D.Clamp(e.MeanWater/.4);
            double mobility=culture?.Residence==ForagerResidence.SettledVillage ? .3 : .8;
            double pasture=lean+(1-lean)*mobility*Use(c,ForagerDevelopment.HerdManagement)*water;
            double fodder=Math.Min(Use(c,32),Math.Min(Use(c,28),Use(c,0)))*D.Clamp(e.Productivity/450d)*water;
            double survival=D.Clamp(pasture+(1-pasture)*fodder)*water;
            // Explicit aggregate keeper-time priors: scarce seasonal forage
            // costs more work; stored fodder cannot replace absent annual water.
            keeperWork=.2+.25*(1-survival);
            return breeding*survival*(1-keeperWork);
        }
        public static ForagerManagedProduction Evaluate(ForagerDistrict d,ForagerEnvironment e,ForagerCohort c,ForagerCulture culture=null)
        {
            double practice=Use(c,ForagerDevelopment.Cultivation),opportunity=0;
            double cropPotential=practice>0?CropPotential(d,e,Use(c,ForagerDevelopment.SeedSelection),true,out opportunity):0;
            double cultivation=practice*opportunity;
            double herding=Use(c,ForagerDevelopment.HerdManagement)*HerdOpportunity(d,e);
            double selected=.45+.55*Use(c,ForagerDevelopment.SeedSelection);
            double keeper=0,herdNet=herding>0?HerdNetSupport(d,e,c,culture,out keeper):0;
            double storage=Math.Max(Use(c,23),Use(c,32));
            // Net food after seed reserve/processing and animal maintenance.
            // Comparative person-support/km2 priors, not measured crop yields.
            double improvements=1+.2*Use(c,ForagerDevelopment.ArdPloughs)*Use(c,ForagerDevelopment.AnimalTraction)+.3*Use(c,ForagerDevelopment.IronAgriculture)+.3*Use(c,ForagerDevelopment.CropRotation)+.2*Math.Max(Use(c,ForagerDevelopment.WaterMills),Use(c,ForagerDevelopment.WindMills));
            // Regional person-support equivalents, including unused land,
            // fallow and processing losses. These are not persons per planted
            // hectare. The former .8/.24 coefficients left mature farming at
            // roughly .1 person/km2, indistinguishable from foraging density.
            // Land fit, practiced share, seed, storage, seasonal reliability,
            // water, disease and terrain still independently limit capacity.
            double cropReturn=12*practice*cropPotential*selected*(.55+.45*storage)*improvements;
            double herdReturn=1.6*herding*herdNet;
            double share=c.ProgressiveShare;
            return new ForagerManagedProduction(share*cultivation,share*herding,share*cropReturn,share*herdReturn,share*D.Clamp(.45*cultivation+keeper*herding,0,.65));
        }
        public static double Materials(ForagerDistrict d,ForagerEnvironment e,int k)
        {
            double wood=D.Clamp(d.Wood*2),clay=D.Clamp(d.Clay*3),fiber=D.Clamp(d.Fiber*2),stone=D.Clamp(d.Stone*1.5);
            double copper=D.Clamp(Math.Max(d.NativeCopper,d.CopperOre)*4),tin=D.Clamp(d.TinOre*5),iron=D.Clamp(d.IronOre*4),water=D.Clamp(e.Water/.3);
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
                case ForagerDevelopment.Spinning:return fiber;
                case ForagerDevelopment.Weaving:return fiber*D.Clamp(.25+wood);
                case ForagerDevelopment.WoolProcessing:return HerdOpportunity(d,e)*water;
                case ForagerDevelopment.AnimalTraction:return HerdOpportunity(d,e)*D.Clamp(.3+.7*fiber);
                case ForagerDevelopment.ArdPloughs:return CropOpportunity(d,e)*wood;
                case ForagerDevelopment.Wheels:return wood*D.Clamp(1-d.Relief/1800);
                case ForagerDevelopment.TinSourcing:return tin*wood*clay;
                case ForagerDevelopment.BronzeAlloying:case ForagerDevelopment.BronzeCasting:return copper*tin*wood*clay;
                case ForagerDevelopment.Bellows:return wood*clay*D.Clamp(Math.Max(d.HerdOpportunity,e.Food[1]+e.Food[2])*2);
                case ForagerDevelopment.IronOrePreparation:return iron*stone;
                case ForagerDevelopment.BloomerySmelting:return iron*wood*clay;
                case ForagerDevelopment.IronForging:case ForagerDevelopment.CarburizedSteel:return iron*wood*stone;
                case ForagerDevelopment.QuenchedSteel:return iron*wood*stone*water;
                case ForagerDevelopment.IronAgriculture:return iron*wood*CropOpportunity(d,e);
                case ForagerDevelopment.SawnBoards:case ForagerDevelopment.Joinery:return wood*D.Clamp(Math.Max(copper*tin,iron)*2);
                case ForagerDevelopment.LimeMortar:return stone*wood*water;
                case ForagerDevelopment.Masonry:return stone*D.Clamp(Math.Max(copper*tin,iron)*2)*water;
                case ForagerDevelopment.WrittenAccounts:return D.Clamp(Math.Max(clay,fiber));
                case ForagerDevelopment.MarketExchange:return D.Clamp(.25+.75*Math.Max(CropOpportunity(d,e),HerdOpportunity(d,e)));
                case ForagerDevelopment.SailingNavigation:return wood*fiber*D.Clamp(d.Coast+d.River);
                case ForagerDevelopment.WaterMills:return wood*stone*D.Clamp(d.River*2)*water;
                case ForagerDevelopment.WindMills:return wood*fiber*stone*D.Clamp(1-e.Canopy*.7);
                case ForagerDevelopment.MailArmour:case ForagerDevelopment.PlateArmour:return iron*wood*stone;
                case ForagerDevelopment.TailoredClothing:return fiber*water;
                case ForagerDevelopment.MedievalConstruction:return wood*iron*D.Clamp(Math.Max(d.Clay,d.Stone)*2)*water;
                case ForagerDevelopment.CropRotation:return CropOpportunity(d,e);
                case ForagerDevelopment.ScholarlyLearning:return D.Clamp(Math.Max(clay,fiber))*water;
                default:return 0;
            }
        }
        public static ForagerMetalSupply ExportableMetals(ForagerDistrict d,ForagerCohort producer)
        {
            // Broad access from actual practiced producers, not rumours about
            // metallurgy. Physical gameplay still obtains finite owned stock.
            return new ForagerMetalSupply(D.Clamp(Math.Max(d.NativeCopper,d.CopperOre)*4)*Math.Max(Use(producer,ForagerDevelopment.NativeCopper),Use(producer,ForagerDevelopment.CopperSmelting)),
                D.Clamp(d.TinOre*5)*Use(producer,ForagerDevelopment.TinSourcing),D.Clamp(d.IronOre*4)*Math.Max(Use(producer,ForagerDevelopment.BloomerySmelting),Use(producer,ForagerDevelopment.IronForging)));
        }
        public static double WithMetalImports(ForagerDistrict d,ForagerEnvironment e,int k,double local,ForagerMetalSupply imports)
        {
            if(k<ForagerDevelopment.NativeCopper||imports.Copper==0&&imports.Tin==0&&imports.Iron==0)return local;
            double copper=Math.Max(D.Clamp(Math.Max(d.NativeCopper,d.CopperOre)*4),imports.Copper),tin=Math.Max(D.Clamp(d.TinOre*5),imports.Tin),iron=Math.Max(D.Clamp(d.IronOre*4),imports.Iron);
            double wood=D.Clamp(d.Wood*2),clay=D.Clamp(d.Clay*3),stone=D.Clamp(d.Stone*1.5),water=D.Clamp(e.Water/.3),supplied=0;
            switch(k)
            {
                case ForagerDevelopment.NativeCopper:supplied=imports.Copper;break;
                case ForagerDevelopment.CopperCasting:supplied=copper*wood*clay;break;
                case ForagerDevelopment.BronzeAlloying:case ForagerDevelopment.BronzeCasting:supplied=copper*tin*wood*clay;break;
                case ForagerDevelopment.IronForging:case ForagerDevelopment.CarburizedSteel:case ForagerDevelopment.MailArmour:case ForagerDevelopment.PlateArmour:supplied=iron*wood*stone;break;
                case ForagerDevelopment.QuenchedSteel:supplied=iron*wood*stone*water;break;
                case ForagerDevelopment.IronAgriculture:supplied=iron*wood*CropOpportunity(d,e);break;
                case ForagerDevelopment.SawnBoards:case ForagerDevelopment.Joinery:supplied=wood*D.Clamp(Math.Max(copper*tin,iron)*2);break;
                case ForagerDevelopment.Masonry:supplied=stone*D.Clamp(Math.Max(copper*tin,iron)*2)*water;break;
                case ForagerDevelopment.MedievalConstruction:supplied=wood*iron*D.Clamp(Math.Max(d.Clay,d.Stone)*2)*water;break;
            }
            // Finished stock cannot create ore-reduction activity, farm land,
            // local water or fuel. Only downstream material uses can benefit.
            return Math.Max(local,D.Clamp(supplied));
        }
        public static double CultivationDemand(ForagerDistrict d,ForagerEnvironment e,ForagerCohort c,ForagerCulture culture=null)
        {
            double potential=CropPotential(d,e,Use(c,ForagerDevelopment.SeedSelection),true,out double fit);if(fit<=0)return 0;
            double wild=ForagerEcology.ForagingWorkReturn(d,e,c,out double lean),stored=Math.Max(Use(c,23),Use(c,32));
            // Work returns are distinct from people supported per unit of land.
            // Early sowing need not beat diverse, reliable wild foods. Seed
            // selection/tools improve work; crowded or seasonal communities
            // may still invest in crops as an additional, storable food source.
            double tools=1+.3*Use(c,ForagerDevelopment.ArdPloughs)*Use(c,ForagerDevelopment.AnimalTraction)+.4*Use(c,ForagerDevelopment.IronAgriculture)+.3*Use(c,ForagerDevelopment.CropRotation);
            double cropWork=.045*potential*(.55+.45*Use(c,ForagerDevelopment.SeedSelection))*(.5+.5*stored)*tools;
            double advantage=D.Clamp((cropWork/Math.Max(.005,wild)-.65)/.8),crowding=D.Clamp((c.ResourcePressure-.55)/.25),seasonal=D.Clamp((.8-lean)/.6);
            // Once population has grown, abundant wild food per hour does not
            // imply enough wild land for everybody. Compare the actual people
            // with the capacity retained if this community stopped cropping;
            // current herds remain a genuine alternative to cultivation.
            double herding=Use(c,ForagerDevelopment.HerdManagement),herd=Evaluate(d,e,c,culture).HerdReturn;
            double herdShare=ForagerEcology.ManagedPopulationShares(d,e,c,culture,0,herd>0?herding:0).herds;
            double alternative=herdShare>0&&herd>0?1/((1-herdShare)/Math.Max(1e-12,wild)+herdShare/(herd/herding)):wild;
            double winter=Math.Max(c.WinterSecurity,ForagerEcology.Sigmoid((e.WinterC+4)/3.5));
            double environment=(.25+.75*lean)*winter*D.Clamp(e.Water/.33)*(.55+.45*Math.Exp(-d.Relief/1400d))*(1-.55*e.Pathogens)*(1-e.IceCover);
            double dependence=D.Clamp(1-d.AreaKm2*alternative*environment/Math.Max(1,c.Population));
            return Math.Max(dependence,D.Clamp(.04+.65*advantage+.35*crowding*fit+.25*seasonal*stored*fit));
        }
        static double HerdingDemand(ForagerDistrict d,ForagerEnvironment e,ForagerCohort c,ForagerCulture culture)
        {
            double fit=HerdOpportunity(d,e);if(fit<=0)return 0;
            double wild=ForagerEcology.ForagingWorkReturn(d,e,c,out double lean),net=HerdNetSupport(d,e,c,culture,out _);
            double work=.045*fit*net,advantage=D.Clamp((work/Math.Max(.005,wild)-.65)/.8);
            double crowding=D.Clamp((c.ResourcePressure-.55)/.25),seasonal=D.Clamp((.8-lean)/.6),stores=Math.Max(Use(c,23),Use(c,32));
            var production=Evaluate(d,e,c,culture);double cultivation=Use(c,ForagerDevelopment.Cultivation);
            double cropShare=ForagerEcology.ManagedPopulationShares(d,e,c,culture,production.CropReturn>0?cultivation:0,0).crops;
            double alternative=cropShare>0?1/((1-cropShare)/Math.Max(1e-12,wild)+cropShare/(production.CropReturn/cultivation)):wild;
            double winter=Math.Max(c.WinterSecurity,ForagerEcology.Sigmoid((e.WinterC+4)/3.5));
            double environment=(.25+.75*lean)*winter*D.Clamp(e.Water/.33)*(.55+.45*Math.Exp(-d.Relief/1400d))*(1-.55*e.Pathogens)*(1-e.IceCover);
            double dependence=D.Clamp(1-d.AreaKm2*alternative*environment/Math.Max(1,c.Population));
            // Small capture experiments remain possible without farming or a
            // breeding tradition. Keeping a pastoral economy must earn its food.
            return Math.Max(dependence,D.Clamp(.04+.65*advantage+.2*crowding*fit+.15*seasonal*stores*fit));
        }
        public static double RecordkeepingNeed(ForagerDistrict d,ForagerEnvironment e,ForagerCohort c,ForagerCulture culture)
        {
            if(culture==null||c.FoodSecurity<=.8)return 0;
            bool permanent=culture.Residence==ForagerResidence.SettledVillage||
                culture.Residence==ForagerResidence.AquaticResidence&&ForagerDevelopment.CanMaintainPermanentBase(d,e,c);
            if(!permanent)return 0;
            // Institutional accounts need recurrent stores and measured
            // transactions at a supported durable base, not merely pigments.
            // A sedentary fishery can satisfy this without cultivated crops.
            return D.Clamp(Use(c,32)*Use(c,ForagerDevelopment.DurableDwellings)*Use(c,ForagerDevelopment.MarketExchange)*
                D.Clamp((c.FoodSecurity-.8)/.2)*(.25+.75*D.Clamp(c.Connectivity)));
        }
        public static double Demand(ForagerDistrict d,ForagerEnvironment e,ForagerCohort c,int k,ForagerCulture culture=null)
        {
            double pressure=D.Clamp(c.ResourcePressure),stored=Math.Max(Use(c,23),Use(c,32));
            double production=Math.Max(Use(c,ForagerDevelopment.Cultivation),Use(c,ForagerDevelopment.HerdManagement)),connected=D.Clamp(c.Connectivity),cold=D.Clamp((15-e.WinterC)/30);
            switch(k)
            {
                case ForagerDevelopment.Cultivation:return CultivationDemand(d,e,c,culture);
                case ForagerDevelopment.SeedSelection:return D.Clamp(.25+.75*Use(c,ForagerDevelopment.Cultivation));
                case ForagerDevelopment.HerdManagement:return HerdingDemand(d,e,c,culture);
                case ForagerDevelopment.BreedingStock:return D.Clamp(.2+.8*Use(c,ForagerDevelopment.HerdManagement));
                case ForagerDevelopment.Daub:case ForagerDevelopment.Mudbrick:return D.Clamp(.2+.4*stored+.4*Math.Max(Use(c,ForagerDevelopment.Cultivation),Use(c,ForagerDevelopment.BreedingStock)));
                case ForagerDevelopment.NativeCopper:return D.Clamp(.3+.35*Use(c,11)+.25*c.Connectivity);
                case ForagerDevelopment.CharcoalHearths:return D.Clamp(.25+.4*Use(c,39)+.35*Use(c,ForagerDevelopment.NativeCopper));
                case ForagerDevelopment.CopperSmelting:return D.Clamp(.2+.8*Use(c,ForagerDevelopment.NativeCopper));
                case ForagerDevelopment.CopperCasting:return D.Clamp(.2+.4*Use(c,ForagerDevelopment.NativeCopper)+.4*Use(c,ForagerDevelopment.CopperSmelting));
                case ForagerDevelopment.Spinning:case ForagerDevelopment.Weaving:return D.Clamp(.3+.3*production+.25*cold+.15*connected);
                case ForagerDevelopment.WoolProcessing:return D.Clamp(.15+.5*cold+.35*Use(c,ForagerDevelopment.Weaving));
                case ForagerDevelopment.AnimalTraction:case ForagerDevelopment.Wheels:return D.Clamp(.15+.5*production+.35*connected);
                case ForagerDevelopment.ArdPloughs:case ForagerDevelopment.IronAgriculture:case ForagerDevelopment.CropRotation:return D.Clamp(.2+.5*Use(c,ForagerDevelopment.Cultivation)+.3*pressure);
                case ForagerDevelopment.TinSourcing:case ForagerDevelopment.BronzeAlloying:return D.Clamp(.2+.45*Use(c,ForagerDevelopment.CopperCasting)+.35*connected);
                case ForagerDevelopment.BronzeCasting:return D.Clamp(.3+.4*production+.3*Use(c,ForagerDevelopment.BronzeAlloying));
                case ForagerDevelopment.Bellows:case ForagerDevelopment.IronOrePreparation:case ForagerDevelopment.BloomerySmelting:return D.Clamp(.2+.4*production+.4*pressure);
                case ForagerDevelopment.IronForging:return D.Clamp(.3+.45*production+.25*connected);
                case ForagerDevelopment.SawnBoards:case ForagerDevelopment.Joinery:case ForagerDevelopment.LimeMortar:case ForagerDevelopment.Masonry:case ForagerDevelopment.MedievalConstruction:return D.Clamp(.2+.5*production+.3*stored);
                case ForagerDevelopment.WrittenAccounts:return RecordkeepingNeed(d,e,c,culture);
                case ForagerDevelopment.MarketExchange:return D.Clamp(.1+.5*connected+.4*stored*production);
                case ForagerDevelopment.SailingNavigation:return D.Clamp(d.Coast+d.River)*D.Clamp(.15+.5*connected+.35*stored);
                case ForagerDevelopment.WaterMills:case ForagerDevelopment.WindMills:return D.Clamp(.1+.65*Use(c,ForagerDevelopment.Cultivation)+.25*pressure);
                case ForagerDevelopment.CarburizedSteel:case ForagerDevelopment.QuenchedSteel:return D.Clamp(.2+.5*Use(c,ForagerDevelopment.IronForging)+.3*production);
                case ForagerDevelopment.MailArmour:case ForagerDevelopment.PlateArmour:return D.Clamp(.05+.7*c.ConflictPressure+.25*connected);
                case ForagerDevelopment.TailoredClothing:return D.Clamp(.3+.4*cold+.3*connected);
                case ForagerDevelopment.ScholarlyLearning:return RecordkeepingNeed(d,e,c,culture)*Use(c,ForagerDevelopment.WrittenAccounts);
                default:return 0;
            }
        }
        public static bool Allowed(ForagerState f,int technique)
            =>technique>=0&&technique<ForagerTechnology.Count&&(technique<ForagerDevelopment.Cultivation||f.DevelopmentCap>=RequiredStage(technique));
        public static ForagerDevelopmentStage RequiredStage(int technique)
            =>technique==ForagerDevelopment.Bellows||technique>=ForagerDevelopment.SawnBoards&&technique<=ForagerDevelopment.SailingNavigation||technique==ForagerDevelopment.TailoredClothing?ForagerDevelopmentStage.BronzeAge:
                technique==ForagerDevelopment.WaterMills||technique==ForagerDevelopment.CarburizedSteel||technique==ForagerDevelopment.QuenchedSteel||technique==ForagerDevelopment.MailArmour||technique==ForagerDevelopment.CropRotation?ForagerDevelopmentStage.IronAge:
                technique<ForagerDevelopment.Cultivation?ForagerDevelopmentStage.MiddlePaleolithic:
                technique<ForagerDevelopment.NativeCopper?ForagerDevelopmentStage.Neolithic:
                technique<ForagerDevelopment.Spinning?ForagerDevelopmentStage.CopperAge:
                technique<=ForagerDevelopment.BronzeCasting?ForagerDevelopmentStage.BronzeAge:
                technique<ForagerDevelopment.WaterMills?ForagerDevelopmentStage.IronAge:ForagerDevelopmentStage.Medieval;
    }
}
