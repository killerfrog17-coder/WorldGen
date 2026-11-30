using WorldGen.Core;
static class ForagerMechanismTests
{
    public static void Run()
    {
        int checks=0;void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
        double Claim(double population,double diet)=>ForagerEcology.ResourceClaim(population,diet);
        Check(Math.Abs(Claim(100,.6)-Claim(40,.6)-Claim(60,.6))<1e-12,"Splitting one identical population into extra records cannot create extra resource claims");
        double originalShare=Claim(100,.6)/(Claim(100,.6)+Claim(100,.6)),splitShare=(Claim(40,.6)+Claim(60,.6))/(Claim(40,.6)+Claim(60,.6)+Claim(100,.6));
        Check(originalShare==splitShare,"Resource allocation is invariant to arbitrary record partitions");
        Check(Claim(100,.1)<Claim(100,.8)&&Claim(0,.8)==0,"Real dietary participation affects claims; absent people make none");
        Check(ForagerEcology.ResourceClaim(40,.6,true)+ForagerEcology.ResourceClaim(60,.6,true)>ForagerEcology.ResourceClaim(100,.6,true),"The diagnosed legacy subdivision subsidy remains reproducible for old checkpoints, not silently changed");
        Check(ForagerTechnology.Count==89&&ForagerTechnology.ValidGraph(),"Expanded toolkit graph is acyclic, with stable original item IDs");
        Check(!ForagerTechnology.All[17].Prerequisites.Contains(16),"A bow is not incorrectly gated on a pressure-flaked stone arrowhead");
        var dugout=new double[ForagerTechnology.Count];dugout[3]=dugout[5]=dugout[38]=1;
        Check(ForagerTechnology.Prerequisites(dugout,30)==1,"A dugout-making pathway is not incorrectly forced through a raft or hide-container tradition");
        var d=new ForagerDistrict{Id=0,AreaKm2=10000,Center=new V(1,0,0),Productivity=700,WinterC=12,SummerC=28,MeanC=21,Aridity=1,GrowingDays=300,Water=.8,Coast=.2,River=.3,Canopy=.6,Stone=.8,Fiber=.8,Wood=.8,Resin=.5,Food=new[]{.8,.5,.5,.3,.2},Seasonality=new[]{.2,.1,.2,.2,.1}};
        var culture=new ForagerCulture{FoodPreference=Enumerable.Repeat(.6,5).ToArray(),TechniquePreference=Enumerable.Repeat(.6,ForagerTechnology.Count).ToArray(),ExchangeOpenness=.7};
        var lineage=new HomininLineage();var c=new ForagerCohort{Adults=90,Children=50,Elders=10,Knowledge=Enumerable.Repeat(.9,ForagerTechnology.Count).ToArray(),Skill=Enumerable.Repeat(.9,ForagerTechnology.Count).ToArray(),Use=new double[ForagerTechnology.Count],Teaching=new double[ForagerTechnology.Count],Innovation=new double[ForagerTechnology.Count]};
        var experiment=c.Copy();experiment.Adults=40;experiment.Children=0;experiment.Elders=0;Array.Fill(experiment.Knowledge,.9);Array.Fill(experiment.Skill,.9);experiment.Knowledge[17]=experiment.Skill[17]=experiment.Use[17]=0;
        experiment.FirstKnownYear=Enumerable.Repeat(-1,ForagerTechnology.Count).ToArray();
        var experimentEnvironment=ForagerEcology.At(42,d,0);
        var learned=ForagerTechnology.Advance(42,experiment,d,experimentEnvironment,culture,5,5,null,1e9);
        Check(learned?.Contains(17)==true&&experiment.Skill[17]>0,"An observed invention introduces actual trained makers rather than only knowledge with no possible teacher");
        var lateExperiment=c.Copy();lateExperiment.Knowledge[ForagerDevelopment.ScholarlyLearning]=lateExperiment.Skill[ForagerDevelopment.ScholarlyLearning]=0;
        // Force a realised invention to test ID transport, independently from
        // the deliberately very low natural hazard of a scholarly institution.
        var lateLearned=ForagerTechnology.Advance(42,lateExperiment,d,experimentEnvironment,culture,5,5,null,1e15);
        Check(lateLearned?.Contains(ForagerDevelopment.ScholarlyLearning)==true&&!lateLearned.Contains(ForagerDevelopment.ScholarlyLearning-64),"An invention above ID63 retains its exact ID without aliasing an earlier technique");
        experiment.FirstKnownYear[17]=5;
        for(int year=10;year<=1500;year+=5)ForagerTechnology.Advance(42,experiment,d,experimentEnvironment,culture,5,year,null,0);
        Check(experiment.Skill[17]>.35,"A useful new practice can become self-sustaining after temporary experimentation support ends");
        var fluent=c.Copy();var unfamiliar=c.Copy();fluent.Adults=unfamiliar.Adults=40;fluent.Knowledge[17]=unfamiliar.Knowledge[17]=0;fluent.Skill[17]=unfamiliar.Skill[17]=0;fluent.Use[17]=unfamiliar.Use[17]=0;
        for(int year=5;year<=100;year+=5)
        {
            ForagerTechnology.Advance(42,fluent,d,experimentEnvironment,culture,5,year,Enumerable.Repeat(.9,ForagerTechnology.Count).ToArray(),0,explanatoryAccess:1);
            ForagerTechnology.Advance(42,unfamiliar,d,experimentEnvironment,culture,5,year,Enumerable.Repeat(.9,ForagerTechnology.Count).ToArray(),0,explanatoryAccess:0);
        }
        Check(fluent.Knowledge[17]>unfamiliar.Knowledge[17]*2&&unfamiliar.Knowledge[17]>0,"Shared language/bilingual explanation speeds complex teaching while observation still allows slower learning");
        var expert=new double[ForagerTechnology.Count];expert[17]=.9;
        var nobody=new double[ForagerTechnology.Count];
        var rareContext=ForagerTechnology.TeacherContext(new[]{(expert,.025),(nobody,.8),(nobody,.7)});
        Check(rareContext[17]>.89&&Math.Abs(rareContext[ForagerTechnology.Count+17]-.025)<1e-8,"A rare expert retains expertise while unrelated unskilled contacts add no teaching access for that method");
        var rareLearner=c.Copy();var frequentLearner=c.Copy();rareLearner.Adults=frequentLearner.Adults=40;rareLearner.Knowledge[17]=rareLearner.Skill[17]=rareLearner.Use[17]=frequentLearner.Knowledge[17]=frequentLearner.Skill[17]=frequentLearner.Use[17]=0;
        var frequentContext=ForagerTechnology.TeacherContext(new[]{(expert,.8)});double rareAt100=0,frequentAt100=0;
        for(int year=5;year<=20000;year+=5)
        {
            ForagerTechnology.Advance(42,rareLearner,d,experimentEnvironment,culture,5,year,rareContext,0,1);
            ForagerTechnology.Advance(42,frequentLearner,d,experimentEnvironment,culture,5,year,frequentContext,0,1);
            if(year==100){rareAt100=rareLearner.Knowledge[17];frequentAt100=frequentLearner.Knowledge[17];}
        }
        Check(frequentAt100>rareAt100*3,"Technique-specific access makes rare instruction slower than frequent instruction");
        Check(rareLearner.Knowledge[17]>.6&&rareLearner.Skill[17]>.35,"Repeated rare expert visits can eventually establish a useful practice without an artificial averaged-expertise ceiling");
        // The old tests above used ninety-percent maker prevalence and missed
        // the real specialist case: twenty competent makers among a thousand.
        var specialists=new double[ForagerTechnology.Count];specialists[21]=.02;
        var known=Enumerable.Repeat(.9,ForagerTechnology.Count).ToArray();
        var oldSpecialists=ForagerTechnology.TeacherContext(new[]{(specialists,.8)});
        var actualSpecialists=ForagerTechnology.SpecialistTeacherContext(new[]{(specialists,known,1000d,.8),(nobody,known,1000d,.7)});
        Check(oldSpecialists[21]==0&&actualSpecialists[21]>.96&&Math.Abs(actualSpecialists[ForagerTechnology.Count+21]-.8)<1e-8,"Rare proficient makers can teach; twenty experts are not zero-percent teachers, and unskilled contacts do not dilute them");
        var absentMakers=ForagerTechnology.SpecialistTeacherContext(new[]{(nobody,known,1000d,1d)});
        Check(absentMakers.All(x=>x==0),"Hearing of a method without any proficient maker creates no expert teacher");
        Check(ForagerTechnology.MakerAccess(1000,.02)==1&&ForagerTechnology.MakerAccess(10,.02)<.1,"Actual numbers of makers distinguish a viable expert pool from a tiny endangered practice");
        var minority=c.Copy();minority.Adults=1000;minority.Skill[21]=.02;minority.Knowledge[21]=.8;
        minority.FirstKnownYear=Enumerable.Repeat(1,ForagerTechnology.Count).ToArray();
        var oldMinority=minority.Copy();
        for(int year=50000;year<=52000;year+=5)
        {
            ForagerTechnology.Advance(42,minority,d,experimentEnvironment,culture,5,year,null,0,specialistTeaching:true);
            ForagerTechnology.Advance(42,oldMinority,d,experimentEnvironment,culture,5,year,null,0);
        }
        Check(minority.Skill[21]>oldMinority.Skill[21]+.2&&minority.Skill[21]>.65,$"A living pool of rare needle makers sustains proficient transmission even when the original discovery is ancient; corrected={minority.Skill[21]:R}, legacy={oldMinority.Skill[21]:R}");
        var articulate=c.Copy();var demonstrative=c.Copy();
        articulate.Knowledge[17]=articulate.Skill[17]=articulate.Use[17]=demonstrative.Knowledge[17]=demonstrative.Skill[17]=demonstrative.Use[17]=0;
        for(int year=5;year<=100;year+=5)
        {
            ForagerTechnology.Advance(42,articulate,d,experimentEnvironment,culture,5,year,frequentContext,0,explanationPractice:1,specialistTeaching:true);
            ForagerTechnology.Advance(42,demonstrative,d,experimentEnvironment,culture,5,year,frequentContext,0,explanationPractice:0,specialistTeaching:true);
        }
        Check(articulate.Knowledge[17]>demonstrative.Knowledge[17]*2&&demonstrative.Knowledge[17]>0,"A shared language needs practised technical explanation for rapid complex teaching; demonstration still transmits some knowledge");
        var resources=new ForagerResources();var warm=ForagerEcology.At(42,d,0);var basic=ForagerEcology.Livelihood(d,warm,lineage,c,culture,resources);
        Check(basic.Capacity>50&&basic.Capacity<3000,"Warm productive district has a bounded forager carrying opportunity, not agricultural density");
        var cold=d.Copy();cold.Center=new V(.6,0,.8);cold.WinterC=-28;cold.SummerC=14;cold.MeanC=-7;cold.GrowingDays=100;
        var coldEnvironment=ForagerEcology.At(42,cold,179000);var unprepared=c.Copy();Array.Clear(unprepared.Skill);var unprotected=ForagerEcology.Livelihood(cold,coldEnvironment,lineage,unprepared,culture,resources);
        var equipped=c.Copy();Array.Fill(equipped.Use,1);var protectedLife=ForagerEcology.Livelihood(cold,coldEnvironment,lineage,equipped,culture,resources);
        Check(protectedLife.Capacity>unprotected.Capacity*20&&protectedLife.WinterSecurity>unprotected.WinterSecurity,"Clothing/fire/shelter materially change winter habitability; body form alone cannot substitute");
        var seasonalEquipment=ForagerEcology.Livelihood(cold,coldEnvironment,lineage,c,culture,resources);
        Check(seasonalEquipment.WinterSecurity>unprotected.WinterSecurity&&seasonalEquipment.Capacity>unprotected.Capacity*20,"Skilled people prepare known winter gear; low annual use does not force them to enter winter naked");
        var frozen=cold.Copy();frozen.SummerC=-4;frozen.WinterC=-45;frozen.MeanC=-22;
        var ice=ForagerEcology.At(42,frozen,179000);Check(ice.IceCover>.5&&ForagerEcology.Livelihood(frozen,ice,lineage,equipped,culture,resources).Capacity<protectedLife.Capacity,"Perennial ice suppresses settlement even with a complete cold toolkit");
        var arid=d.Copy();arid.Water=.01;arid.Aridity=.1;
        Check(ForagerEcology.Livelihood(arid,ForagerEcology.At(42,arid,0),lineage,c,culture,resources).Capacity<basic.Capacity*.5,"Water access independently limits foraging populations");
        var rich=d.Copy();rich.Pathogens=1;var sick=ForagerEcology.Livelihood(rich,ForagerEcology.At(42,rich,0),lineage,c,culture,resources);
        Check(sick.Health<basic.Health&&sick.Capacity<basic.Capacity,"Pathogen burden is not silently replaced by higher productivity");
        var hunted=new ForagerResources();ForagerEcology.RecoverResources(hunted,100,1000,200,new[]{0d,0d,1d,0d,0d});
        Check(hunted.Stock[2]<.4&&hunted.Stock[0]>.99,"Repeated game pressure affects game rather than indiscriminately deleting all resources");
        double low=hunted.Stock[2];ForagerEcology.RecoverResources(hunted,100,10,200,new[]{0d,0d,1d,0d,0d});Check(hunted.Stock[2]>low,"Depleted resources recover when pressure is removed");
        var warmLearner=c.Copy();var coldLearner=c.Copy();var teachers=Enumerable.Repeat(.9,ForagerTechnology.Count).ToArray();
        var productiveCold=cold.Copy();productiveCold.WinterC=-14;productiveCold.SummerC=22;productiveCold.MeanC=4;var viableCold=ForagerEcology.At(42,productiveCold,75000);
        var lore=c.Copy();lore.Adults=80;lore.Knowledge[17]=.95;lore.Skill[17]=lore.Use[17]=0;lore.FirstKnownYear=Enumerable.Repeat(1,ForagerTechnology.Count).ToArray();
        for(int year=50000;year<=50500;year+=5)ForagerTechnology.Advance(42,lore,d,warm,culture,5,year,null,0,specialistTeaching:true,demandLedTraining:true);
        Check(lore.Skill[17]==0&&lore.Knowledge[17]>.5,"Knowing a bow exists cannot manufacture proficient bow makers without instruction or an actual innovation");
        var useful=experiment.Copy();useful.Knowledge[17]=useful.Skill[17]=useful.Use[17]=0;
        ForagerTechnology.Advance(42,useful,d,warm,culture,5,5,null,1e9,specialistTeaching:true,demandLedTraining:true);
        for(int year=10;year<=1500;year+=5)ForagerTechnology.Advance(42,useful,d,warm,culture,5,year,null,0,specialistTeaching:true,demandLedTraining:true);
        Check(useful.Skill[17]>.25,"A genuinely useful innovation can sustain actual makers without the removed automatic learning-from-rumour rule");
        var warmPractice=c.Copy();var coldPractice=c.Copy();
        var availableTeachers=ForagerTechnology.SpecialistTeacherContext(new[]{(Enumerable.Repeat(.9,ForagerTechnology.Count).ToArray(),Enumerable.Repeat(.9,ForagerTechnology.Count).ToArray(),1000d,1d)});
        for(int year=5;year<=5000;year+=5)
        {
            ForagerTechnology.Advance(42,warmPractice,d,warm,culture,5,year,availableTeachers,0,specialistTeaching:true,demandLedTraining:true);
            ForagerTechnology.Advance(42,coldPractice,productiveCold,viableCold,culture,5,year,availableTeachers,0,specialistTeaching:true,demandLedTraining:true);
        }
        Check(coldPractice.Skill[13]>warmPractice.Skill[13]*3&&warmPractice.Skill[13]<.2,"Even with equal teachers, warm communities do not train nearly every adult in unneeded fitted clothing");
        Check(coldPractice.Use[13]>warmPractice.Use[13]*3,"Shared production retains climate-dependent end-product use instead of making every toolkit uniform");
        var unneeded=c.Copy();unneeded.Adults=30;unneeded.Skill[14]=.05;unneeded.Use[14]=0;unneeded.FirstKnownYear=Enumerable.Repeat(1,ForagerTechnology.Count).ToArray();
        for(int year=50000;year<=55000;year+=5)ForagerTechnology.Advance(42,unneeded,d,warm,culture,5,year,null,0,specialistTeaching:true,demandLedTraining:true);
        Check(unneeded.Skill[14]==0&&unneeded.Knowledge[14]>.2,"An unused specialised craft can lose its final makers without erasing all memory that it existed");
        var garmentMakers=c.Copy();Array.Clear(garmentMakers.Use);garmentMakers.Skill[13]=.2;
        Check(ForagerTechnology.WinterPractice(productiveCold,viableCold,garmentMakers,13,true)>ForagerTechnology.WinterPractice(productiveCold,viableCold,garmentMakers,13)*3,"Winter preparation uses shared production rather than requiring every wearer to be a trained garment maker");
        for(int year=50;year<=10000;year+=50)
        {
            ForagerTechnology.Advance(42,warmLearner,d,warm,culture,50,year,teachers,150);
            ForagerTechnology.Advance(42,coldLearner,productiveCold,viableCold,culture,50,year,teachers,150);
        }
        Check(coldLearner.Use[13]>warmLearner.Use[13]*5&&coldLearner.Use[14]>warmLearner.Use[14]*5,"Equal population/contact/time does not force identical clothing use in different climates");
        Check(warmLearner.Knowledge[13]>warmLearner.Use[13],"Knowing clothing exists is distinct from routinely making/using it");
        Check(warmLearner.Skill[0]>.8&&warmLearner.Skill[3]>.7&&coldLearner.Skill[14]>.7,"Daily practised methods retain expert transmission instead of eroding through multiplied prerequisite/material caps");
        var lost=c.Copy();Array.Fill(lost.Use,.1);double prior=lost.Skill[24];var dryInland=arid.Copy();dryInland.Coast=dryInland.River=0;dryInland.Food[3]=dryInland.Food[4]=0;
        for(int year=50;year<=10000;year+=50)ForagerTechnology.Advance(79,lost,dryInland,ForagerEcology.At(79,dryInland,year),culture,50,year,new double[ForagerTechnology.Count],0);
        Check(lost.Skill[24]<prior*.5,"Unneeded specialised skills can be lost in isolation");
        var visitor=c.Copy();visitor.Knowledge[4]=visitor.Skill[4]=visitor.Use[4]=0;var regular=visitor.Copy();
        double slowEarly=0,fastEarly=0;
        for(int year=50;year<=20000;year+=50){ForagerTechnology.Advance(42,visitor,d,warm,culture,50,year,teachers,10,.025);ForagerTechnology.Advance(42,regular,d,warm,culture,50,year,teachers,150,1);if(year==500){slowEarly=visitor.Knowledge[4];fastEarly=regular.Knowledge[4];}}
        Check(visitor.Knowledge[4]>.6&&fastEarly>slowEarly+.1,"Rare skilled visitors teach slowly rather than having their expertise permanently diluted into an unlearnable ceiling");
        var copy=c.Copy();copy.Skill[0]=0;Check(c.Skill[0]==.9,"Cohort copy isolates skill arrays");
        var before=ForagerEcology.At(42,cold,180000);var after=ForagerEcology.At(42,cold,180000+1/365.0);
        Check(Math.Abs(before.WinterC-after.WinterC)<.01&&Math.Abs(before.Moisture-after.Moisture)<.01,"Climate/resources do not jump on a gameplay day boundary");
        var corridor=d.Copy();corridor.Center=new V(Math.Cos(23*Math.PI/180),0,Math.Sin(23*Math.PI/180));corridor.PetMm=2000;corridor.AnnualRainMm=40;corridor.Aridity=.02;corridor.Water=.01;corridor.Productivity=20;corridor.Canopy=0;corridor.OceanMoistureAccess=.8;corridor.Food=new[]{.003,.01,.01,0d,0d};
        var wetWindow=ForagerEcology.At(42,corridor,75000);var dryWindow=ForagerEcology.At(42,corridor,64000);
        Check(wetWindow.RainMm>dryWindow.RainMm+150&&wetWindow.Aridity>dryWindow.Aridity*3,"Orbital wet windows add real rain to a modern hyperarid corridor rather than multiplying almost-zero rain");
        Check(wetWindow.Productivity>dryWindow.Productivity*3&&wetWindow.Food[0]>dryWindow.Food[0]*4&&wetWindow.Water>dryWindow.Water,"Wet corridors change vegetation/food/water together");
        var blocked=corridor.Copy();blocked.OceanMoistureAccess=0;Check(ForagerEcology.At(42,blocked,75000).RainMm<wetWindow.RainMm*.3,"Warm-sea access and mountain isolation constrain the wet envelope");
        var nextDay=ForagerEcology.At(42,corridor,75000+1/365d);Check(Math.Abs(wetWindow.RainMm-nextDay.RainMm)<.01&&Math.Abs(wetWindow.Productivity-nextDay.Productivity)<.01,"Wet-period ecology changes smoothly at gameplay day scales");
        var coastal=d.Copy();coastal.Coast=1;var coastEnvironment=ForagerEcology.At(42,coastal,0);
        var shortWater=new ForagerPassage{Sea=true,DistanceM=240000,WaterDistanceM=12000};var deepWater=new ForagerPassage{Sea=true,DistanceM=400000,WaterDistanceM=250000};
        var navigator=c.Copy();Array.Clear(navigator.Use);navigator.Skill[ForagerDevelopment.SailingNavigation]=0;var noBoat=navigator.Copy();Array.Clear(noBoat.Skill);
        Check(ForagerPassages.Open(42,shortWater,coastal,coastEnvironment,coastEnvironment,navigator)&&!ForagerPassages.Open(42,shortWater,coastal,coastEnvironment,coastEnvironment,noBoat),"Known boat-building competence prepares a short crossing even when boats were not used every day; untrained people cannot do so");
        Check(!ForagerPassages.Open(42,deepWater,coastal,coastEnvironment,coastEnvironment,navigator),"Paleolithic boats do not unlock arbitrary deep-ocean continent hopping");
        var raftMakers=noBoat.Copy();raftMakers.Adults=80;raftMakers.Skill[20]=.025;
        Check(ForagerPassages.Open(42,shortWater,coastal,coastEnvironment,coastEnvironment,raftMakers,true)&&!ForagerPassages.Open(42,shortWater,coastal,coastEnvironment,coastEnvironment,raftMakers),"Two trained raft makers can supply a crossing without turning most travellers into expert builders");
        var demographic=c.Copy();ForagerDemography.SetPopulation(demographic,200);ForagerDemography.Rates(demographic,basic,warm,culture,500);
        var projection=ForagerDemography.Project(demographic,5,0);Check(Math.Abs(projection.Population-(200+projection.Births-projection.Deaths))<.0000001,"Births, deaths and ageing conserve population without a hidden capacity clamp");
        var sterile=demographic.Copy();sterile.BirthRate=0;var noBirths=ForagerDemography.Project(sterile,100,0);
        Check(noBirths.Births==0&&noBirths.Population<sterile.Population,"A community with zero actual fertility cannot grow or invent births to satisfy a separate growth target.");
        var fertile=demographic.Copy();fertile.Capacity=1e20;fertile.ChildMortality=fertile.AdultMortality=fertile.ElderMortality=0;fertile.ShockSeverity=0;
        var vital=ForagerDemography.Project(fertile,20,0);double birthFraction=(fertile.Ages[2]+fertile.Ages[3]*.18)/fertile.Population*fertile.BirthRate;
        Check(Math.Abs(vital.Population-fertile.Population*Math.Exp(birthFraction*20))<1e-7&&Math.Abs(vital.Deaths)<1e-7,"With negligible crowding and no mortality, actual age-weighted fertility alone determines population and the exact birth ledger.");
        var lowerFertility=fertile.Copy();lowerFertility.BirthRate*=.5;
        Check(ForagerDemography.Project(lowerFertility,20,0).Population<vital.Population,"Changing computed fertility changes actual growth rather than only its reported births.");
        var capped=demographic.Copy();ForagerDemography.SetPopulation(capped,100);capped.Capacity=120;var crowdedProjection=ForagerDemography.Project(capped,10000,0);
        Check(crowdedProjection.Population<=120.000001&&crowdedProjection.Population>100,"Positive natural increase still respects finite food capacity without a hidden birth target.");
        var destination=c.Copy();ForagerDemography.SetPopulation(destination,0);double total=demographic.Population+destination.Population;ForagerDemography.MovePopulation(demographic,destination,25);
        Check(Math.Abs(demographic.Population+destination.Population-total)<.0000001&&Math.Abs(destination.Population-25)<.0000001,"Migration transfers age stocks instead of spawning or deleting people");
        var doomed=demographic.Copy();ForagerDemography.Rates(doomed,basic,warm,culture,0);Check(ForagerDemography.Project(doomed,5,0).Population<doomed.Population*.01,"An uninhabitable district cannot sustain a permanent residual population");
        var oneYear=ForagerDemography.Project(doomed,1,0);var twoYears=ForagerDemography.Project(doomed,2,0);
        Check(oneYear.Population>twoYears.Population&&twoYears.Population>0&&Math.Abs(doomed.Population+twoYears.Births-twoYears.Deaths-twoYears.Population)<1e-8,"Habitat collapse is continuous, conserves the death ledger, and does not hard-delete the region at a review date");
        var recovered=doomed.Copy();ForagerDemography.Rates(recovered,basic,warm,culture,500);
        Check(ForagerDemography.Project(recovered,5,0).Population>ForagerDemography.Project(doomed,5,0).Population*10,"Reopened habitat removes the mortality penalty instead of permanently condemning a regional population");
        double oldSkill=doomed.Skill[0];for(int year=0;year<100;year+=5)ForagerDemography.Materialize(doomed,5,year);
        Check(doomed.Population==0&&doomed.Teaching.Length==0&&doomed.Innovation.Length==0&&doomed.TeachingFrom.Length==0&&doomed.Skill[0]==oldSkill,"Retired communities retain historical skills and ancestry without live teaching/invention caches");
        Console.WriteLine($"PASS {checks} forager mechanism checks; warm capacity={basic.Capacity:F1}; cold unprotected={unprotected.Capacity:F4}; protected={protectedLife.Capacity:F1}; legacy fitted use={warmLearner.Use[13]:F3}/{coldLearner.Use[13]:F3}; demand-led fitted makers warm={warmPractice.Skill[13]:F3}, cold={coldPractice.Skill[13]:F3}; shared fitted use warm={warmPractice.Use[13]:F3}, cold={coldPractice.Use[13]:F3}");
    }
}
