using WorldGen.Core;

static class ForagerDevelopmentTests
{
    public static void Run()
    {
        int checks=0;void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
        ForagerCohort Community()=>new ForagerCohort{Adults=700,Children=250,Elders=50,FoodSecurity=.95,Knowledge=new double[ForagerTechnology.Count],Skill=new double[ForagerTechnology.Count],Use=new double[ForagerTechnology.Count]};
        var d=new ForagerDistrict{AreaKm2=10000,GrowingDays=240,MeanC=16,WinterC=6,SummerC=26,Water=.8,River=.8,Coast=.2,Canopy=.6,Wood=.8,Fiber=.8,Stone=.8,Aridity=1,Food=new[]{.8,.3,.2,.8,.4},Seasonality=new[]{.65,.3,.3,.1,.1}};
        ForagerEnvironment Environment(double water=.8,double summer=26,double ice=0)=>new ForagerEnvironment(0,6,summer,16,ice,1,700,.6,water,.1,0,1,(double[])d.Food.Clone(),new[]{.1,.6,.6,.8,.8});
        var e=Environment();var c=Community();
        Check(ForagerTechnology.Count>=48&&ForagerDevelopment.Microliths==43&&ForagerDevelopment.WildPlantTending==47&&ForagerTechnology.ValidGraph(),"Mesolithic refinements retain stable IDs in an acyclic toolkit");
        var path=new double[ForagerTechnology.Count];path[3]=path[7]=1;
        Check(ForagerTechnology.Prerequisites(path,ForagerDevelopment.FishWeirs)==1,"Stake-and-binding fish barriers do not require a net-making tradition");
        path[34]=path[33]=1;
        Check(ForagerTechnology.Prerequisites(path,ForagerDevelopment.DurableDwellings)==1,"Durable timber shelters can use bifacial tools without mandatory ground-edge axes");
        path[0]=path[4]=1;
        Check(ForagerTechnology.Prerequisites(path,ForagerDevelopment.Microliths)==1,"Mechanical hafting can bind composites without compound adhesive");
        path[4]=0;
        Check(ForagerTechnology.Prerequisites(path,ForagerDevelopment.Microliths)==0,"Composite tools still require a workable attachment pathway");
        path[10]=1;
        Check(ForagerTechnology.Prerequisites(path,ForagerDevelopment.Microliths)==1,"Adhesive and binding provide an alternative composite-tool pathway");
        Array.Fill(c.Knowledge,1);Array.Fill(c.Skill,.25);
        Check(ForagerDevelopment.Classify(c)==ForagerDevelopmentStage.MiddlePaleolithic,"Knowledge alone does not confer a later ordinary lifeway");
        c.Use[17]=c.Use[21]=c.Use[22]=.5;
        Check(ForagerDevelopment.Classify(c)==ForagerDevelopmentStage.LatePaleolithic,"Existing late-toolkit identity remains available");
        c.Use[ForagerDevelopment.Microliths]=.5;
        Check(ForagerDevelopment.Classify(c)==ForagerDevelopmentStage.Epipaleolithic,"Composite-tool refinement can describe an Epipaleolithic toolkit");
        c.Use[24]=.65;c.Use[23]=.7;
        Check(ForagerDevelopment.Classify(c)==ForagerDevelopmentStage.Epipaleolithic,"Ordinary snares, plant processing and stores alone do not imply a Mesolithic intensification package");
        c.Use[ForagerDevelopment.FishWeirs]=c.Use[ForagerDevelopment.DurableDwellings]=.65;
        Check(ForagerDevelopment.Classify(c)==ForagerDevelopmentStage.Mesolithic,"Complementary routinely used food crafts and preservation support Mesolithic classification");
        c.Use[24]=c.Use[ForagerDevelopment.Microliths]=0;c.Use[26]=c.Use[27]=.8;
        c.Use[ForagerDevelopment.FishWeirs]=c.Use[ForagerDevelopment.DurableDwellings]=0;c.Use[ForagerDevelopment.WildPlantTending]=.6;
        Check(ForagerDevelopment.Classify(c)==ForagerDevelopmentStage.Mesolithic,"An inland plant-processing and hunting toolkit does not need boats or fishing to qualify");
        c.Use[ForagerDevelopment.WildPlantTending]=0;
        Check(ForagerDevelopment.WildPlantSupport(d,e,c)==0,"Plant processing does not imply invented tending knowledge");
        var untended=c.Copy();c.Use[ForagerDevelopment.WildPlantTending]=.9;
        Check(ForagerDevelopment.WildPlantSupport(d,e,c)>0,"Practised wild-plant tending responds to productive local growing conditions");
        Check(ForagerDevelopment.WildPlantSupport(d,Environment(water:0),c)==0&&ForagerDevelopment.WildPlantSupport(d,Environment(summer:0),c)==0&&ForagerDevelopment.WildPlantSupport(d,Environment(ice:1),c)==0,"Tending cannot create plant opportunity without water, summer growth or ice-free ground");
        var culture=new ForagerCulture{FoodPreference=Enumerable.Repeat(.6,5).ToArray()};var lineage=new HomininLineage();var stock=new ForagerResources();
        var baseline=ForagerEcology.Livelihood(d,e,lineage,untended,culture,stock);var managed=ForagerEcology.Livelihood(d,e,lineage,c,culture,stock);
        Check(managed.AnnualReturn>baseline.AnnualReturn&&managed.AnnualReturn<baseline.AnnualReturn*1.18,"Wild tending modestly improves plant returns without agricultural-scale capacity");
        Check(managed.Capacity/managed.AnnualReturn>baseline.Capacity/baseline.AnnualReturn,"Wild tending also moderates the plant lean season, beyond merely increasing annual calories");
        var depleted=new ForagerResources();depleted.Stock[0]=0;
        Check(ForagerEcology.Livelihood(d,e,lineage,c,culture,depleted).AnnualReturn==ForagerEcology.Livelihood(d,e,lineage,untended,culture,depleted).AnnualReturn,"Managed wild foods retain their existing wild-resource depletion constraint");
        c.Use[24]=.9;c.Use[32]=.9;
        Check(ForagerDevelopment.CanMaintainPermanentBase(d,e,c),"Reliable aquatic foods, security and preservation permit a permanent forager base");
        var insecure=c.Copy();insecure.FoodSecurity=.3;
        Check(!ForagerDevelopment.CanMaintainPermanentBase(d,e,insecure),"A later toolkit cannot override an insecure food supply");
        var desert=d.Copy();desert.River=desert.Coast=desert.Wood=desert.Fiber=0;desert.GrowingDays=20;
        Check(!ForagerDevelopment.CanMaintainPermanentBase(desert,Environment(water:.02),c),"Mesolithic capabilities do not force dry-country communities into permanent settlements");
        Check(ForagerTechnology.Materials(d,e,ForagerDevelopment.FishWeirs)>ForagerTechnology.Materials(desert,e,ForagerDevelopment.FishWeirs)&&ForagerTechnology.Materials(desert,e,ForagerDevelopment.FishWeirs)==0,"Fish-weir practice follows local rivers and building materials");
        Check(ForagerTechnology.Materials(d,e,ForagerDevelopment.Dugouts)>ForagerTechnology.Materials(desert,e,ForagerDevelopment.Dugouts),"Dugout production remains constrained by wood and water access");
        Check(ForagerDevelopment.ResidencePotential(d,Environment(ice:1),c)==0,"Ice suppresses residence despite a complete toolkit");
        var later=Community();later.Use[ForagerDevelopment.Cultivation]=.8;later.Use[32]=.8;
        later.Use[ForagerDevelopment.BronzeCasting]=.8;
        Check(ForagerDevelopment.Classify(later)==ForagerDevelopmentStage.Neolithic,"A cast object without a practiced alloying package does not confer a Bronze lifeway");
        later.Use[ForagerDevelopment.BronzeAlloying]=.5;
        Check(ForagerDevelopment.Classify(later)==ForagerDevelopmentStage.BronzeAge,"Practiced alloying and bronze products support Bronze classification");
        later.Use[ForagerDevelopment.BloomerySmelting]=.5;later.Use[ForagerDevelopment.IronForging]=.6;
        Check(ForagerDevelopment.Classify(later)==ForagerDevelopmentStage.IronAge,"A regional iron production package advances the local material frontier");
        later.Use[ForagerDevelopment.BloomerySmelting]=0;
        Check(ForagerDevelopment.Classify(later)==ForagerDevelopmentStage.IronAge,"Working imported iron stock does not require every agricultural district to run its own ore reduction");
        later.Use[ForagerDevelopment.MedievalConstruction]=.5;later.Use[ForagerDevelopment.TailoredClothing]=.5;later.Use[ForagerDevelopment.CarburizedSteel]=.4;
        Check(ForagerDevelopment.Classify(later)==ForagerDevelopmentStage.Medieval,"Steel, construction and cloth form a medieval working package without mandatory literacy or elite armour");
        later.Use[ForagerDevelopment.BronzeCasting]=later.Use[ForagerDevelopment.BronzeAlloying]=0;
        Check(ForagerDevelopment.Classify(later)==ForagerDevelopmentStage.Medieval,"Ironworking regions are not forced through local bronze production");
        var ironPath=new double[ForagerTechnology.Count];ironPath[ForagerDevelopment.IronOrePreparation]=ironPath[ForagerDevelopment.Bellows]=ironPath[39]=1;
        Check(ForagerTechnology.Prerequisites(ironPath,ForagerDevelopment.BloomerySmelting)==1,"Iron reduction has a direct ore, furnace-air and refractory-clay pathway independent of bronze");
        foreach(var stage in new[]{ForagerDevelopmentStage.CopperAge,ForagerDevelopmentStage.BronzeAge,ForagerDevelopmentStage.IronAge,ForagerDevelopmentStage.Medieval})
        {
            var capped=new ForagerState{DevelopmentCap=stage};
            Check(Enumerable.Range(48,ForagerTechnology.Count-48).All(k=>ForagerProduction.Allowed(capped,k)==(stage>=ForagerProduction.RequiredStage(k))),"Every appended method respects its explicit development cap: "+stage);
        }
        var ore=d.Copy();ore.Clay=.8;ore.NativeCopper=.5;ore.TinOre=.5;ore.IronOre=.7;
        Check(ForagerProduction.Materials(ore,e,ForagerDevelopment.BronzeAlloying)>0&&ForagerProduction.Materials(ore,e,ForagerDevelopment.BloomerySmelting)>0,"Productive metal districts supply actual alloying and iron-reduction inputs");
        ore.TinOre=0;
        Check(ForagerProduction.Materials(ore,e,ForagerDevelopment.BronzeAlloying)==0&&ForagerProduction.Materials(ore,e,ForagerDevelopment.BloomerySmelting)>0,"Absent tin blocks local bronze alloying without blocking independent iron production");
        ore.IronOre=0;
        Check(ForagerProduction.Materials(ore,e,ForagerDevelopment.BloomerySmelting)==0,"Remembering iron reduction cannot manufacture an ore supply");
        var basalt=new GroundProfile{RockMixA=new V(0,1,0),Iron=.6,Weathering=.8,Drainage=.5};
        var granite=basalt;granite.RockMixA=new V(1,0,0);bool foundTin=false,foundIron=false,basaltHasTin=false;
        for(int i=0;i<256;i++)
        {
            double longitude=i*2.399963229728653,z=1-2*(i+.5)/256d,r=Math.Sqrt(1-z*z);var point=new V(r*Math.Cos(longitude),r*Math.Sin(longitude),z);
            ForagerProduction.LaterMetalPotential(basalt,point,42,out double basaltTin,out double ironOre);
            ForagerProduction.LaterMetalPotential(granite,point,42,out double graniteTin,out _);
            basaltHasTin|=basaltTin>0;foundTin|=graniteTin>0;foundIron|=ironOre>0;
        }
        Check(!basaltHasTin&&foundTin&&foundIron,"Tin requires a sparse granitic or metamorphic province while broader iron-bearing hosts remain discoverable");
        var coastal=d.Copy();coastal.Coast=1;var sailor=Community();Array.Fill(sailor.Skill,.9);sailor.Use[ForagerDevelopment.SailingNavigation]=.6;
        var calm=new ForagerEnvironment(200000,6,26,16,0,1,700,.6,.8,.1,0,1,d.Food,new[]{.6,.6,.6,.6,.6});
        var iceAge=new ForagerEnvironment(179000,6,26,16,0,1,700,.6,.8,.1,0,1,d.Food,new[]{.6,.6,.6,.6,.6});
        var crossing=new ForagerPassage{Sea=true,DistanceM=500000,WaterDistanceM=500000};var earlyBoat=sailor.Copy();earlyBoat.Skill[ForagerDevelopment.SailingNavigation]=earlyBoat.Use[ForagerDevelopment.SailingNavigation]=0;
        Check(ForagerPassages.Open(42,crossing,coastal,calm,calm,sailor)&&!ForagerPassages.Open(42,crossing,coastal,calm,calm,earlyBoat),"Practiced later navigation opens bounded longer sea routes without granting them to Paleolithic boats");
        Check(ForagerPassages.SeaVoyageChance(crossing,sailor)>ForagerPassages.SeaVoyageChance(crossing,earlyBoat)*100,"Routine sailing changes actual regional migration opportunity instead of retaining the tiny Paleolithic crossing hazard forever");
        crossing.DistanceM=crossing.WaterDistanceM=3000000;
        Check(!ForagerPassages.Open(42,crossing,coastal,calm,calm,sailor),"Later sailing does not make arbitrary deep-ocean routes universally available");
        var shelf=new ForagerPassage{Sea=true,Shelf=true,SeaFallM=100,DistanceM=80000,WaterDistanceM=80000};var landPeople=Community();
        Check(ForagerPassages.Open(42,shelf,coastal,calm,calm,earlyBoat)&&!ForagerPassages.Open(42,shelf,coastal,calm,calm,landPeople),"A flooded former land bridge can be crossed by actual boats, but not by unequipped pedestrians");
        Check(ForagerPassages.Open(42,shelf,coastal,iceAge,iceAge,landPeople)&&!ForagerPassages.WaterCrossing(shelf,iceAge.Years)&&ForagerPassages.WaterCrossing(shelf,calm.Years),"An actually exposed glacial shelf remains a land route; flooded shelf travel uses water-crossing costs");
        Console.WriteLine("Forager development checks PASS: "+checks);
    }
}
