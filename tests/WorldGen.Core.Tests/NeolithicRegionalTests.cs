using System.Text.Json;
using WorldGen.Core;
using WorldGen.Serialization;

static class NeolithicRegionalTests
{
    public static void Run(Action<bool,string> check)
    {
        check(ForagerTechnology.Count==89&&ForagerTechnology.ValidGraph(),"Food-production, building and metal methods retain a contiguous acyclic graph.");
        RecordkeepingContexts(check);
        check(ForagerDevelopment.Cultivation==48&&ForagerDevelopment.CopperCasting==57&&ForagerDevelopment.Spinning==58,"Later crafts append after the unchanged Neolithic and Copper technique IDs.");
        foreach(int technique in new[]{5,ForagerDevelopment.Cultivation,ForagerDevelopment.IronForging})
        {
            double Rate(double adults)=>ForagerAdoption.InventionRate(technique,adults,.8,.6,.7,.8,.9,4);
            double whole=Rate(100000),split=Enumerable.Range(0,10).Sum(_=>Rate(10000));
            check(Math.Abs(whole-split)<whole*1e-12,"Dividing the same practicing population into ten aggregate regions preserves total invention opportunity for technique "+technique+".");
            double survival=1;for(int part=0;part<10;part++)survival*=Math.Exp(-120*Rate(10000));
            check(Math.Abs((1-Math.Exp(-120*whole))-(1-survival))<1e-12,"Aggregate probability of a discovery is conserved under an administrative split for technique "+technique+".");
            check(Rate(0)==0&&Math.Abs(Rate(500)-whole/200)<whole*1e-12,"Empty regions receive no invention trials and small populations receive no artificial trial floor for technique "+technique+".");
        }
        check(ForagerProduction.CropNetYieldFactor(0,.03,0)==1&&ForagerProduction.CropNetYieldFactor(1,.03,1)==1,"Postglacial reference crops retain their existing net-return baseline after seed reserve.");
        double glacialCereal=ForagerProduction.CropNetYieldFactor(0,1,0),glacialMillet=ForagerProduction.CropNetYieldFactor(1,1,0);
        check(glacialCereal>0&&glacialMillet>glacialCereal&&glacialMillet<1,"Measured crop-type response reduces glacial seed surplus more for C3 cereal than warm-season C4 grain, without a universal ice-age ban.");
        check(ForagerProduction.CropNetYieldFactor(0,1,1)>glacialCereal,"Better seed returns buffer the seed reserve burden under poor atmospheric growing conditions.");
        check(ForagerProduction.CropNetYieldFactor(0,1,0,.3)==0&&glacialCereal*.3>0,"A stressed gross harvest that cannot replace next sowing's seed cannot produce positive food by scaling an already-net yield.");
        var d=new ForagerDistrict{AreaKm2=1000,Productivity=700,GrowingDays=240,MeanC=18,WinterC=8,SummerC=28,Water=.8,River=.5,Canopy=.3,Wood=.8,Fiber=.8,Stone=.8,Aridity=.8,
            Food=new[]{.7,.3,.4,.3,.1},Seasonality=new[]{.6,.3,.4,.3,.2},CropSuitability=new[]{.7,.5,0,0,.3,.4},CropBufferedFraction=new[]{.4,.2,0,0,.5,.3},HerdOpportunity=.6,HerdTaxa=new[]{1,3},Clay=.8,NativeCopper=.6,CopperOre=.7,TinOre=.4,IronOre=.7};
        ForagerEnvironment Environment(double summer=28,double water=.8,double ice=0,double drought=0)=>new ForagerEnvironment(0,8,summer,18,ice,1,700,.3,water,.1,drought,1,(double[])d.Food.Clone(),new[]{.3,.6,.6,.6,.8},meanWater:water*(1-.75*drought));
        var e=Environment();
        ForagerEnvironment HarvestClimate(double year,double meanWater,double instantWater=.8)=>new ForagerEnvironment(year,8,28,18,0,1,700,.3,instantWater,.1,0,1,(double[])d.Food.Clone(),new[]{.3,.6,.6,.6,.8},.8,0,meanWater);
        var rainfed=d.Copy();rainfed.CropSuitability=new double[6];rainfed.CropSuitability[0]=.4;Array.Clear(rainfed.CropBufferedFraction);
        var buffered=rainfed.Copy();buffered.CropBufferedFraction[0]=1;
        double normalHarvest=ForagerProduction.CropHarvestPotential(rainfed,HarvestClimate(200000,.9),0);
        double glacialHarvest=ForagerProduction.CropHarvestPotential(rainfed,HarvestClimate(55000,.63),0);
        check(normalHarvest>glacialHarvest&&glacialHarvest>0,"The same warm rainfed niche has lower dependable support during glacial dry regimes without a universal farming ban.");
        check(ForagerProduction.CropHarvestPotential(buffered,HarvestClimate(55000,.63),0)>glacialHarvest,"Actual buffered crop habitat bridges dry regimes without declaring the entire region a strong river.");
        check(ForagerProduction.CropHarvestPotential(buffered,HarvestClimate(55000,0),1)==0,"Buffered habitat cannot create water when regional mean supply is absent.");
        check(ForagerProduction.CropHarvestPotential(rainfed,HarvestClimate(55000,.63),1)>glacialHarvest,"Selected seed returns reduce the replacement burden under poor growing regimes.");
        var diverse=rainfed.Copy();diverse.CropSuitability[1]=.4;
        check(ForagerProduction.CropHarvestPotential(diverse,HarvestClimate(55000,.63),0)>glacialHarvest,"A native repertoire containing a hardier warm-season crop offers a viable alternative without an arbitrary diversity multiplier.");
        check(ForagerProduction.CropHarvestPotential(rainfed,HarvestClimate(55000,.63,.1),0)==ForagerProduction.CropHarvestPotential(rainfed,HarvestClimate(55000,.63,.95),0),"A single fast wet/dry observation is not treated as centuries of dependable harvest when the review-scale supply is the same.");
        var supplied=HarvestClimate(55000,.63,.1);var overlaid=ForagerBiota.Apply(supplied,new ForagerBiotaDistrict());
        check(overlaid.MeanWater==supplied.MeanWater,"Ecological overlays preserve the review-scale water supply used by crop harvests.");
        ForagerCohort Community()=>new ForagerCohort{Adults=5000,Children=1500,Elders=500,FoodSecurity=.95,Admixture=new[]{1d},Knowledge=new double[ForagerTechnology.Count],Skill=new double[ForagerTechnology.Count],Use=new double[ForagerTechnology.Count],
            FirstKnownYear=Enumerable.Repeat(-1,ForagerTechnology.Count).ToArray(),FirstSkilledYear=Enumerable.Repeat(-1,ForagerTechnology.Count).ToArray(),LastLossYear=Enumerable.Repeat(-1,ForagerTechnology.Count).ToArray()};
        var c=Community();for(int k=0;k<48;k++)c.Knowledge[k]=c.Skill[k]=c.Use[k]=.8;
        var reliable=Environment();reliable.Food[3]=reliable.Food[4]=2;Array.Fill(reliable.LeanSeason,1);
        var seasonal=Environment();Array.Fill(seasonal.Food,.05);Array.Fill(seasonal.LeanSeason,.15);
        var lowPressure=c.Copy();ForagerDemography.SetPopulation(lowPressure,100);lowPressure.ResourcePressure=.3;var highPressure=c.Copy();highPressure.ResourcePressure=.9;
        check(ForagerProduction.CultivationDemand(d,reliable,lowPressure)<.15&&ForagerProduction.CultivationDemand(d,seasonal,highPressure)>.6,"Rich reliable foraging remains attractive while suitable crowded seasonal communities have a reason to invest in cultivation.");
        check(ForagerProduction.CultivationDemand(d,Environment(water:0),highPressure)==0&&ForagerProduction.CultivationDemand(d,Environment(ice:1),highPressure)==0,"Pressure and stores cannot create cultivation demand on waterless or ice-covered land.");
        var dependent=lowPressure.Copy();ForagerDemography.SetPopulation(dependent,50000);dependent.Use[ForagerDevelopment.Cultivation]=.95;
        check(ForagerProduction.CultivationDemand(d,reliable,dependent)>.9,"A larger population dependent on farming cannot treat the same productive wild patches as enough land to feed everyone after abandoning crops.");
        var pastoralAlternative=lowPressure.Copy();ForagerDemography.SetPopulation(pastoralAlternative,1000);double withoutHerds=ForagerProduction.CultivationDemand(d,reliable,pastoralAlternative);
        pastoralAlternative.Use[ForagerDevelopment.HerdManagement]=pastoralAlternative.Use[ForagerDevelopment.BreedingStock]=1;
        check(ForagerProduction.CultivationDemand(d,reliable,pastoralAlternative)<withoutHerds,"Actual supported herds reduce dependence on crops rather than treating all non-foraging people as farmers.");
        var culture=new ForagerCulture{FoodPreference=Enumerable.Repeat(.5,5).ToArray(),TechniquePreference=Enumerable.Repeat(.8,ForagerTechnology.Count).ToArray(),ExchangeOpenness=.8};
        var lineage=new HomininLineage{PlayerSpecies=true,CulturalLearning=1,SymbolicPotential=1};
        var wild=ForagerEcology.Livelihood(d,e,lineage,c,culture,null);
        check(wild.CultivationShare==0&&wild.HerdingShare==0&&ForagerProduction.Evaluate(d,e,c).LaborFraction==0,"Earlier forager food loops receive no invented managed food or labor cost.");
        var experiments=c.Copy();experiments.Use[ForagerDevelopment.Cultivation]=.08;
        var experimentalFood=ForagerEcology.Livelihood(d,e,lineage,experiments,culture,null);
        double experimentalPopulation=ForagerEcology.ManagedPopulationShares(d,e,experiments,culture,.08,0).crops;
        check(experimentalFood.CultivationShare>0&&experimentalFood.CultivationShare<=.85*experimentalPopulation&&experimentalPopulation<.2&&
            experimentalFood.AnnualReturn<=wild.AnnualReturn/(1-experimentalPopulation),
            "Eight percent cultivating communities feed only their actual population share; high farm-land yield cannot supply unrelated foraging bands.");
        check(!ForagerDevelopment.FarmingResidence(e,experiments,experimentalFood),"A small minority experimenting with seed plots does not make the whole region permanently settled.");
        c.Use[ForagerDevelopment.Cultivation]=c.Use[ForagerDevelopment.SeedSelection]=.85;c.Use[ForagerDevelopment.HerdManagement]=c.Use[ForagerDevelopment.BreedingStock]=.75;
        var farming=ForagerEcology.Livelihood(d,e,lineage,c,culture,null);
        var mixedCulture=culture.Copy();mixedCulture.Residence=ForagerResidence.SettledVillage;
        double mixedFarmTarget=Prehistory.SettledCommunityTarget(e.WorldSeed,d,c,mixedCulture);
        double mixedFarmSize=c.Population/Prehistory.SettledCommunityCount(c.Population,mixedFarmTarget);
        double mixedBandSize=Prehistory.ResidentialCommunityTarget(e.WorldSeed,d,c,mixedCulture,e,false);
        var mixedPopulation=ForagerEcology.ManagedPopulationShares(d,e,c,mixedCulture,.5,0);
        check(mixedPopulation.crops>.5&&Math.Abs(mixedPopulation.crops-mixedFarmSize/(mixedFarmSize+mixedBandSize))<1e-12,
            "Half of communities farming represents the actual larger village population, rather than permanently reserving half the people for small foraging bands.");
        check(ForagerEcology.ManagedPopulationShares(d,e,c,mixedCulture,0,0)==(0d,0d)&&ForagerEcology.ManagedPopulationShares(d,e,c,mixedCulture,1,.5)==(1d,0d),
            "Pure foraging and pure farming retain exact population-share endpoints without fabricated mixed groups.");
        check(farming.CultivationShare>0&&farming.HerdingShare>0&&farming.CultivationShare+farming.HerdingShare<1&&Math.Abs(farming.Diet.Sum()-1)<1e-9,"Net managed food shares remain bounded alongside retained wild-food activity.");
        check(farming.Capacity>wild.Capacity&&ForagerProduction.Evaluate(d,e,c).LaborFraction>0,"Suitable practiced production adds capacity while consuming labor rather than multiplying all wild resources.");
        check(farming.Capacity/d.AreaKm2>.5&&farming.Capacity/d.AreaKm2<12,"A suitable established farm region supports agricultural regional densities, not the former forager-scale ceiling or cultivated-hectare density everywhere.");
        var sparse=c.Copy();var crowded=c.Copy();ForagerDemography.SetPopulation(sparse,farming.Capacity*.2);ForagerDemography.SetPopulation(crowded,farming.Capacity*.9);
        ForagerDemography.Rates(sparse,farming,e,culture,farming.Capacity);ForagerDemography.Rates(crowded,farming,e,culture,farming.Capacity);
        check(crowded.ResourcePressure>sparse.ResourcePressure&&sparse.ResourcePressure>0&&crowded.ResourcePressure<1,"Actual regional food-capacity load updates resource pressure instead of leaving intensification demand permanently zero.");
        check(ForagerDevelopment.FarmingResidence(e,c,farming),"Actual cultivated diet and secure stores support settled farming without a second opportunity-score threshold.");
        var pastoral=c.Copy();pastoral.Use[ForagerDevelopment.Cultivation]=0;var pasture=ForagerEcology.Livelihood(d,e,lineage,pastoral,culture,null);
        var captured=pastoral.Copy();captured.Use[ForagerDevelopment.BreedingStock]=0;
        var captureFood=ForagerProduction.Evaluate(d,e,captured,culture);
        check(captureFood.HerdReturn==0&&captureFood.LaborFraction>0,"Capturing and containing wild animals costs keeper work but supplies no imaginary self-replacing herd food without practiced breeding.");
        var breeding=captured.Copy();breeding.Use[ForagerDevelopment.BreedingStock]=1;
        var managedHerd=ForagerProduction.Evaluate(d,e,breeding,culture);
        check(managedHerd.HerdReturn>0&&managedHerd.HerdReturn<1.6*managedHerd.Herding&&managedHerd.LaborFraction>0,
            "A viable reproducing herd supplies net food after keeper work, rather than awarding its full gross grazing return for free.");
        var exposed=breeding.Copy();exposed.Use[32]=exposed.Use[28]=0;
        var leanWinter=new ForagerEnvironment(0,-18,18,-2,0,1,700,.3,.8,.1,0,1,(double[])d.Food.Clone(),new[]{.15,.3,.3,.4,.5});
        var mobileCulture=culture.Copy();mobileCulture.Residence=ForagerResidence.ResidentialMobility;
        var fixedCulture=culture.Copy();fixedCulture.Residence=ForagerResidence.SettledVillage;
        double mobileWinter=ForagerProduction.Evaluate(d,leanWinter,exposed,mobileCulture).HerdReturn;
        double fixedWinter=ForagerProduction.Evaluate(d,leanWinter,exposed,fixedCulture).HerdReturn;
        check(mobileWinter>fixedWinter&&mobileWinter>0,"Mobile herding can reach complementary seasonal pasture without crop farming; it is not forced into sedentary pens.");
        exposed.Use[32]=exposed.Use[28]=1;
        check(ForagerProduction.Evaluate(d,leanWinter,exposed,fixedCulture).HerdReturn>fixedWinter,
            "Actual storage and gathering equipment buffer a lean grazing season; uncovered captive stock does not retain the same annual support.");
        check(ForagerProduction.Evaluate(d,Environment(water:0),breeding,mobileCulture).HerdReturn==0&&ForagerProduction.Evaluate(d,Environment(ice:1),breeding,mobileCulture).HerdReturn==0,
            "Pastoral knowledge cannot create renewable forage or drinking water in waterless or fully ice-covered land.");
        var testKeeper=breeding.Copy();ForagerDemography.SetPopulation(testKeeper,20);testKeeper.ResourcePressure=.1;
        double richHerdDemand=ForagerProduction.Demand(d,reliable,testKeeper,ForagerDevelopment.HerdManagement,mobileCulture);
        double poorHerdDemand=ForagerProduction.Demand(d,seasonal,testKeeper,ForagerDevelopment.HerdManagement,mobileCulture);
        check(richHerdDemand<poorHerdDemand&&richHerdDemand<.2,
            "Herd keeping competes with actual reliable wild food, rather than inheriting high pastoral demand merely from knowing snares.");
        check(!ForagerDevelopment.FarmingResidence(e,pastoral,pasture),"Managed herds alone do not turn mobile pastoralists into sedentary crop villages.");
        check(!ForagerDevelopment.FarmingResidence(Environment(water:0),c,farming)&&!ForagerDevelopment.FarmingResidence(Environment(ice:1),c,farming),"Stored farm knowledge cannot admit permanent residence without water or through ice cover.");
        check(ForagerProduction.CropOpportunity(d,Environment(0))==0&&ForagerProduction.CropOpportunity(d,Environment(water:0))==0&&ForagerProduction.CropOpportunity(d,Environment(ice:1))==0,"Cold, waterless and ice-covered regions do not gain farming from knowledge alone.");
        check(ForagerProduction.CropOpportunity(d,Environment(drought:1))<ForagerProduction.CropOpportunity(d,e),"Drought changes seasonal farming opportunity.");
        var wetlandCrop=d.Copy();wetlandCrop.CropSuitability=new double[6];wetlandCrop.CropSuitability[2]=.8;
        var warmCrop=wetlandCrop.Copy();warmCrop.CropSuitability[2]=0;warmCrop.CropSuitability[1]=.8;
        var hardyCrop=wetlandCrop.Copy();hardyCrop.CropSuitability[2]=0;hardyCrop.CropSuitability[0]=.8;
        check(ForagerProduction.CropOpportunity(wetlandCrop,Environment(15))==0&&ForagerProduction.CropOpportunity(warmCrop,Environment(15))==0&&ForagerProduction.CropOpportunity(hardyCrop,Environment(15))>0,"A cool summer cannot grow warm-season/wetland grain merely because the generic seven-degree threshold was met; suitable hardy grain remains possible.");
        check(ForagerProduction.CropOpportunity(wetlandCrop,e)>0&&ForagerProduction.CropOpportunity(warmCrop,e)>0,"The same native crop families remain viable when their actual warm-season requirements are met.");
        var riverPatch=wetlandCrop.Copy();riverPatch.Aridity=.3;riverPatch.River=.015;riverPatch.CropSuitability[2]=.05;
        var patchClimate=new ForagerEnvironment(0,riverPatch.WinterC,riverPatch.SummerC,riverPatch.MeanC,0,1,700,.3,.8,.1,0,1,(double[])d.Food.Clone(),new[]{.3,.6,.6,.6,.8},.3);
        check(ForagerProduction.CropOpportunity(riverPatch,patchClimate)>0,"A confirmed native wet valley remains cultivable inside a dry coarse region; mean aridity cannot erase its known local moisture patch.");
        var barren=d.Copy();barren.CropSuitability=new double[6];barren.HerdOpportunity=0;barren.NativeCopper=barren.CopperOre=0;
        check(ForagerProduction.Evaluate(barren,e,c).CropReturn==0&&ForagerProduction.Evaluate(barren,e,c).HerdReturn==0&&ForagerProduction.Materials(barren,e,ForagerDevelopment.CopperSmelting)==0,"Unsuitable land/native stocks and absent ore retain genuine regional limits.");
        check(ForagerDevelopment.Classify(c)==ForagerDevelopmentStage.Neolithic,"Practiced food production and storage classify a Neolithic lifeway.");
        c.Use[ForagerDevelopment.NativeCopper]=.5;check(ForagerDevelopment.Classify(c)==ForagerDevelopmentStage.Neolithic,"Native copper objects alone do not claim an extractive/casting copper package.");
        c.Use[ForagerDevelopment.CopperSmelting]=.4;check(ForagerDevelopment.Classify(c)==ForagerDevelopmentStage.CopperAge,"Food production and practiced copper processing identify the bounded Copper Age frontier.");
        var potter=Community();potter.Use[39]=1;check(ForagerDevelopment.Classify(potter)<ForagerDevelopmentStage.Neolithic,"Hunter-gatherer pottery is not relabelled as farming.");
        check(d.Copy().CropSuitability!=d.CropSuitability&&d.Copy().CropBufferedFraction!=d.CropBufferedFraction&&d.Copy().HerdTaxa!=d.HerdTaxa,"District opportunity arrays copy independently.");
        ForagerState State(ForagerDevelopmentStage cap)
        {
            var people=Community();people.ResourcePressure=.9;for(int k=0;k<48;k++)people.Knowledge[k]=people.Skill[k]=people.Use[k]=1;
            var language=ForagerLanguages.Create(42,0,0,0);language.TechnicalRegister=1;
            return new ForagerState{DevelopmentCap=cap,Cohorts=new[]{people},Districts=new[]{d},Lineages=new[]{lineage},SpeciesShares=new[]{1d},PopulationAt=new long[1],Languages=new[]{language},Adoption=new[]{ForagerAdoption.Seed(people)}};
        }
        var longFamiliar=State(ForagerDevelopmentStage.Neolithic);longFamiliar.Seconds=20000*SimulationTime.Year;
        longFamiliar.Cohorts[0].FirstKnownYear[ForagerDevelopment.WildPlantTending]=0;
        var newlyFamiliar=longFamiliar.Copy();newlyFamiliar.Cohorts[0].FirstKnownYear[ForagerDevelopment.WildPlantTending]=20000;
        bool samePracticeSameTrials=Enumerable.Range(0,32).All(seed=>
            ForagerAdoption.Review(seed,longFamiliar,longFamiliar.Cohorts[0],d,e,culture,20000,null,out _).Knowledge[ForagerDevelopment.Cultivation].To==
            ForagerAdoption.Review(seed,newlyFamiliar,newlyFamiliar.Cohorts[0],d,e,culture,20000,null,out _).Knowledge[ForagerDevelopment.Cultivation].To);
        check(samePracticeSameTrials,"The same current practicing population and context receive the same cultivation trials; historical familiarity alone cannot multiply invention opportunities.");
        ForagerCohort ContactAdvance(ForagerState state,ForagerMetalSupply imports=default)
        {
            var people=state.Cohorts[0];
            for(int year=1000;year<=20000;year+=1000){state.Seconds=year*SimulationTime.Year;state.Adoption[0]=ForagerAdoption.Review(42,state,people,d,e,culture,1000,Enumerable.Repeat(1d,ForagerTechnology.Count).ToArray(),out _,imports);}
            return ForagerAdoption.Project(state,people);
        }
        var meso=State(ForagerDevelopmentStage.Mesolithic);var limited=ContactAdvance(meso);
        check(limited.Knowledge.Skip(48).All(x=>x==0),"A Mesolithic cap blocks later inventions and teaching despite available teachers.");
        var unused=State(ForagerDevelopmentStage.Neolithic);unused.Cohorts[0].Use[ForagerDevelopment.WildPlantTending]=0;unused.Adoption[0]=ForagerAdoption.Seed(unused.Cohorts[0]);unused.Seconds=1000*SimulationTime.Year;
        var noExperiments=ForagerAdoption.Review(42,unused,unused.Cohorts[0],d,e,culture,1000000000,null,out _);
        check(noExperiments.Knowledge[ForagerDevelopment.Cultivation].To==0,"Merely knowing seed tending without practicing its prerequisite craft cannot create a local cultivation invention even over a long review.");
        var taught=ForagerAdoption.Review(42,unused,unused.Cohorts[0],d,e,culture,1000,Enumerable.Repeat(1d,ForagerTechnology.Count).ToArray(),out _);
        check(taught.Knowledge[ForagerDevelopment.Cultivation].To>0,"Actual external teaching can introduce a new method even where its prerequisite is not already part of routine work.");
        var neo=State(ForagerDevelopmentStage.Neolithic);var growing=ContactAdvance(neo);
        check(growing.Use[ForagerDevelopment.Cultivation]>.3&&growing.Knowledge.Skip(54).All(x=>x==0),"Neolithic adoption is reachable through prerequisites and contacts without leaking copper beyond its cap.");
        var copper=State(ForagerDevelopmentStage.CopperAge);var skilled=ContactAdvance(copper);
        check(skilled.Use[ForagerDevelopment.CopperCasting]>.15&&skilled.Use[ForagerDevelopment.CopperSmelting]>.15&&skilled.Knowledge.Skip(58).All(x=>x==0),"Supported copper reduction/casting remain reachable without leaking later crafts beyond an explicit Copper cap.");
        double clay=d.Clay;d.Clay=.1;
        var moderate=State(ForagerDevelopmentStage.CopperAge);var ordinaryCopper=ContactAdvance(moderate);
        check(ordinaryCopper.Use[ForagerDevelopment.CopperSmelting]>.5&&ordinaryCopper.Use[ForagerDevelopment.CopperSmelting]<=ForagerAdoption.Access(ordinaryCopper,ForagerDevelopment.CopperSmelting),"Finite local input access bounds practiced communities once, without applying material scarcity twice.");
        d.Clay=0;var absent=State(ForagerDevelopmentStage.CopperAge);var noClay=ContactAdvance(absent);
        check(noClay.Use[ForagerDevelopment.CopperSmelting]==0&&ForagerAdoption.Access(noClay,ForagerDevelopment.CopperSmelting)==0,"Knowledge and demand cannot create reduction practice when refractory clay access is absent.");
        d.Clay=clay;
        double nativeCopper=d.NativeCopper;d.NativeCopper=0;
        var oreOnly=State(ForagerDevelopmentStage.CopperAge);var oreSmelters=ContactAdvance(oreOnly);
        check(ForagerAdoption.Access(oreSmelters,ForagerDevelopment.NativeCopper)==0&&oreSmelters.Use[ForagerDevelopment.CopperSmelting]>.2&&oreSmelters.Use[ForagerDevelopment.CopperCasting]>.2,"A taught ore district can reduce and cast real available copper without also having a separate native-copper deposit.");
        d.NativeCopper=nativeCopper;
        double copperOre=d.CopperOre,tinOre=d.TinOre,ironOre=d.IronOre;var nativeCrops=d.CropSuitability;
        d.NativeCopper=d.CopperOre=d.TinOre=d.IronOre=0;d.CropSuitability=new double[6];
        var imports=State(ForagerDevelopmentStage.Medieval);var importedSmiths=ContactAdvance(imports,new ForagerMetalSupply(.6,.6,.6));
        check(importedSmiths.Use[ForagerDevelopment.CopperCasting]>.2&&importedSmiths.Use[ForagerDevelopment.BronzeAlloying]>.12&&importedSmiths.Use[ForagerDevelopment.IronForging]>.2,"Taught communities can cast, alloy and forge actually supplied metal stock without co-located deposits of every input.");
        check(importedSmiths.Use[ForagerDevelopment.CopperSmelting]==0&&importedSmiths.Use[ForagerDevelopment.BloomerySmelting]==0&&importedSmiths.Use[ForagerDevelopment.Cultivation]==0,"Imported finished metal cannot create local ore reduction or suitable farm land.");
        var rumoured=Community();Array.Fill(rumoured.Knowledge,1);var producerGround=d.Copy();producerGround.NativeCopper=producerGround.CopperOre=producerGround.TinOre=producerGround.IronOre=.5;var exports=ForagerProduction.ExportableMetals(producerGround,rumoured);
        check(exports.Copper==0&&exports.Tin==0&&exports.Iron==0,"Metallurgical rumours without practiced producers cannot provide regional metal supply.");
        rumoured.Use[ForagerDevelopment.CopperSmelting]=rumoured.Use[ForagerDevelopment.TinSourcing]=rumoured.Use[ForagerDevelopment.IronForging]=.5;exports=ForagerProduction.ExportableMetals(producerGround,rumoured);
        check(exports.Copper>0&&exports.Tin>0&&exports.Iron>0,"Actual practiced production at real mineral sources supplies regional exchange opportunities.");
        d.NativeCopper=nativeCopper;d.CopperOre=copperOre;d.TinOre=tinOre;d.IronOre=ironOre;d.CropSuitability=nativeCrops;
        var restored=WorldJson.Read<ForagerState>(WorldJson.Write(copper));
        check(restored.DevelopmentCap==ForagerDevelopmentStage.CopperAge&&restored.Districts[0].CropSuitability[0]==d.CropSuitability[0]&&restored.Districts[0].CropBufferedFraction[0]==d.CropBufferedFraction[0]&&restored.Copy().DevelopmentCap==restored.DevelopmentCap,"Current JSON and copies retain the cap and material opportunities.");
        check(StateHash.Compute(neo)!=StateHash.Compute(copper),"Development caps and later adoption affect authoritative state hashes.");
        var villageCulture=culture.Copy();villageCulture.Residence=ForagerResidence.SettledVillage;villageCulture.ChildcareCooperation=.8;c.Connectivity=.8;
        var ordinary=c.Copy();ordinary.Id=Enumerable.Range(0,256).First(i=>{var p=c.Copy();p.Id=i;return Prehistory.SettledCommunityTarget(42,d,p,villageCulture)<=250;});
        double villageTarget=Prehistory.SettledCommunityTarget(42,d,ordinary,villageCulture);
        int villageCount=Prehistory.SettledCommunityCount(3200.75,villageTarget);
        var sizes=Enumerable.Range(0,villageCount).Select(i=>Prehistory.SettledCommunityPeople(42,ordinary.Id,3200.75,villageCount,i)).ToArray();
        check(sizes.Sum()==3200&&sizes.Min()>=35&&sizes.Max()<=250&&sizes.Distinct().Count()>3,"Settled communities partition finite regional people into varied ordinary villages.");
        check(Enumerable.Range(0,villageCount).All(i=>Prehistory.SettledCommunityPeople(42,ordinary.Id,3200.75,villageCount,i)==sizes[i]),"Community sizes are stable under repeated queries without a date or frame seed.");
        check(Prehistory.SettledCommunityPeople(42,c.Id,20,1,0)==20&&Prehistory.SettledCommunityCount(11,150)==0,"Small founding populations are never inflated to an invented village minimum.");
        var targets=Enumerable.Range(0,256).Select(i=>{var p=c.Copy();p.Id=i;return Prehistory.SettledCommunityTarget(42,d,p,villageCulture);}).ToArray();
        check(targets.Any(x=>x>250)&&targets.Any(x=>x<=250)&&targets.Min()>=35&&targets.Max()<=600,"The same supported early farming package permits continuously varied modest centres and ordinary villages across stable cultural draws.");
        int majorCount=Prehistory.SettledCommunityCount(6000,targets.Max());
        var major=Enumerable.Range(0,majorCount).Select(i=>Prehistory.SettledCommunityPeople(42,77,6000,majorCount,i,targets.Max())).ToArray();
        check(major.Sum()==6000&&major.Max()>300&&major.Max()<=600,"An early farming centre can contain several hundred people while the same finite population retains its rural majority.");
        var poor=c.Copy();poor.Use=new double[ForagerTechnology.Count];poor.Connectivity=0;
        check(Enumerable.Range(0,128).All(i=>{poor.Id=i;return Prehistory.SettledCommunityTarget(42,barren,poor,villageCulture)<=250;}),"Absent managed food and connectivity cannot produce the large-settlement tail.");
        var homes=Enumerable.Range(0,40).Select(i=>Prehistory.SettledHomeOffset(42,7,3,i)).ToArray();
        check(homes.Select((p,i)=>homes.Take(i).All(q=>(p-q).Length>=2.99)).All(x=>x),"Stratified settled home slots retain at least three world kilometres between potential village anchors.");
        check((Prehistory.SettledHomeOffset(42,7,3,9)-homes[9]).Length==0,"Existing village anchor slots do not reroll when the population or date changes.");
    }

    static void RecordkeepingContexts(Action<bool,string> check)
    {
        var d=new ForagerDistrict{AreaKm2=1000,Productivity=700,GrowingDays=240,MeanC=20,WinterC=10,SummerC=28,Water=1,River=1,Coast=.5,Wood=1,Fiber=1,Stone=1,Clay=1,
            Food=new[]{.6,.4,.4,1d,1d},Seasonality=new[]{.2,.2,.2,.2,.2},CropSuitability=new double[6],CropBufferedFraction=new double[6]};
        var e=new ForagerEnvironment(0,10,28,20,0,1,700,.3,1,.1,0,1,(double[])d.Food.Clone(),Enumerable.Repeat(.8,5).ToArray());
        ForagerState State()
        {
            var c=new ForagerCohort{FoodSecurity=1,Connectivity=.8,ResourcePressure=.8,Knowledge=Enumerable.Repeat(1d,ForagerTechnology.Count).ToArray(),Skill=Enumerable.Repeat(1d,ForagerTechnology.Count).ToArray(),Use=Enumerable.Repeat(1d,ForagerTechnology.Count).ToArray(),FirstKnownYear=Enumerable.Repeat(-1,ForagerTechnology.Count).ToArray()};
            ForagerDemography.SetPopulation(c,20000);
            foreach(int k in new[]{ForagerDevelopment.WrittenAccounts,ForagerDevelopment.ScholarlyLearning})c.Knowledge[k]=c.Skill[k]=c.Use[k]=0;
            foreach(int k in new[]{ForagerDevelopment.Cultivation,ForagerDevelopment.HerdManagement,ForagerDevelopment.BreedingStock})c.Use[k]=0;
            return new ForagerState{Cohorts=new[]{c},Districts=new[]{d},PopulationAt=new long[1],SpeciesShares=new[]{1d},Lineages=new[]{new HomininLineage{PlayerSpecies=true,CulturalLearning=1,SymbolicPotential=1}},Languages=new[]{ForagerLanguages.Create(42,0,0,0)},Adoption=new[]{ForagerAdoption.Seed(c)}};
        }
        ForagerCulture Culture(ForagerResidence residence)=>new ForagerCulture{Residence=residence,ExchangeOpenness=.8,FoodPreference=Enumerable.Repeat(.5,5).ToArray(),TechniquePreference=Enumerable.Repeat(1d,ForagerTechnology.Count).ToArray()};
        ForagerAdoptionPlan Review(ForagerState f,ForagerCulture culture,double[] teachers=null)=>ForagerAdoption.Review(42,f,f.Cohorts[0],d,e,culture,1000000000,teachers,out _);
        var mobile=State();var mobileCulture=Culture(ForagerResidence.SeasonalBaseCamps);
        var noInstitution=Review(mobile,mobileCulture);
        check(noInstitution.Knowledge[ForagerDevelopment.WrittenAccounts].To==0&&noInstitution.Knowledge[ForagerDevelopment.ScholarlyLearning].To==0,"Even billion-year exposure cannot invent institutional written accounts/scholarly records in mobile camps despite all physical/knowledge foundations; old demand-floor logic fails this case.");
        mobile.Adoption[0]=Review(mobile,mobileCulture,Enumerable.Repeat(1d,ForagerTechnology.Count).ToArray());mobile.Seconds=100000*SimulationTime.Year;
        var remembered=ForagerAdoption.Project(mobile,mobile.Cohorts[0]);
        check(remembered.Knowledge[ForagerDevelopment.WrittenAccounts]>.9&&remembered.Use[ForagerDevelopment.WrittenAccounts]==0,"Diffused knowledge can persist in mobile communities without fabricating a local written-accounting institution or routine practice.");
        var settled=State();var settledCulture=Culture(ForagerResidence.SettledVillage);
        check(Review(settled,settledCulture).Knowledge[ForagerDevelopment.WrittenAccounts].To>0,"Supported permanent stores and measured exchange give written accounts an actual local purpose.");
        var aquatic=State();var aquaticCulture=Culture(ForagerResidence.AquaticResidence);
        check(ForagerProduction.RecordkeepingNeed(d,e,aquatic.Cohorts[0],aquaticCulture)>0&&Review(aquatic,aquaticCulture).Knowledge[ForagerDevelopment.WrittenAccounts].To>0,"Durable year-round fisheries can support accounts without any cultivation or pastoralism prerequisite.");
        foreach(int missing in new[]{ForagerDevelopment.DurableDwellings,ForagerDevelopment.MarketExchange,32})
        {var lacking=State();lacking.Cohorts[0].Use[missing]=0;check(ForagerProduction.RecordkeepingNeed(d,e,lacking.Cohorts[0],settledCulture)==0,"Unpracticed institutional foundation suppresses actual accounting demand: "+ForagerTechnology.All[missing].Name+".");}
        var hungry=State();hungry.Cohorts[0].FoodSecurity=.7;check(ForagerProduction.RecordkeepingNeed(d,e,hungry.Cohorts[0],settledCulture)==0,"Food-insecure settlements do not receive invented support for record specialists.");
        var scholarship=State();check(ForagerTechnology.Demand(d,e,scholarship.Cohorts[0],ForagerDevelopment.ScholarlyLearning,settledCulture)==0,"Scholarly records require actual written practice rather than contact alone.");
        scholarship.Adoption[0]=Review(scholarship,settledCulture);scholarship.Seconds=100000*SimulationTime.Year;
        check(ForagerAdoption.Project(scholarship,scholarship.Cohorts[0]).Use[ForagerDevelopment.WrittenAccounts]>0&&Review(scholarship,settledCulture).Knowledge[ForagerDevelopment.ScholarlyLearning].To>0,"Established supported written practice can subsequently support scholarly records.");
    }
    // Keeps accepted planet geometry/ecology; deliberately discards old regional
    // archives rather than migrating a48-tech world into a58-tech schema.
    public static void CreateFixture(string input,string output,int years=0)
    {
        if(years<0||years>500000)throw new ArgumentOutOfRangeException(nameof(years));
        Directory.CreateDirectory(output);
        var world=WorldFile.ReadPlanetaryFile(input);world.Prehistory=null;
        var engine=new Prehistory(world);var state=engine.StartForagers(engine.PrepareForagers());engine.ValidateForagers(state);
        world.Prehistory=state;File.WriteAllBytes(Path.Combine(output,"initial58.world"),WorldFile.Write(world));
        if(years>0){var session=new SimulationSession(engine,state);state=session.AdvanceSeconds(years*SimulationTime.Year,int.MaxValue);engine.ValidateForagers(state);world.Prehistory=state;File.WriteAllBytes(Path.Combine(output,"regional58.world"),WorldFile.Write(world));}
        var live=state.Foragers.Cohorts.Where(c=>c.Population>=1).Select(c=>ForagerAdoption.Project(state.Foragers,c)).ToArray();
        var summary=new{input,year=state.Years,techniques=ForagerTechnology.Count,cap=state.Foragers.DevelopmentCap.ToString(),population=live.Sum(c=>c.Population),regions=live.Length,
            stages=live.GroupBy(ForagerDevelopment.Classify).ToDictionary(g=>g.Key.ToString(),g=>g.Count()),
            methods=Enumerable.Range(48,10).Select(k=>new{id=k,ForagerTechnology.All[k].Name,discoveries=state.Foragers.Discoveries.Count(x=>x.Technique==k),practiced=live.Count(c=>c.Use[k]>=.25),maxUse=live.Select(c=>c.Use[k]).DefaultIfEmpty(0).Max()})};
        File.WriteAllText(Path.Combine(output,"regional58-summary.json"),JsonSerializer.Serialize(summary,new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine(JsonSerializer.Serialize(summary));
    }
}
