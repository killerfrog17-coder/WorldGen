using System;
namespace WorldGen.Core
{
    public readonly struct ForagerEnvironment
    {
        public readonly double Years,WinterC,SummerC,MeanC,IceCover,Moisture,Productivity,Canopy,Water,Pathogens,Drought,Disturbance,Aridity,RainMm,MeanWater;
        public readonly int WorldSeed;
        public readonly double[] Food,LeanSeason;
        public ForagerEnvironment(double years,double winter,double summer,double mean,double ice,double moisture,double productivity,double canopy,double water,double pathogens,double drought,double disturbance,double[] food,double[] lean,double aridity=1,double rainMm=0,double meanWater=double.NaN,int worldSeed=0)
        {Years=years;WinterC=winter;SummerC=summer;MeanC=mean;IceCover=ice;Moisture=moisture;Productivity=productivity;Canopy=canopy;Water=water;Pathogens=pathogens;Drought=drought;Disturbance=disturbance;Food=food;LeanSeason=lean;Aridity=aridity;RainMm=rainMm;MeanWater=double.IsNaN(meanWater)?water:meanWater;WorldSeed=worldSeed;}
    }
    public readonly struct ForagerLivelihood
    {
        public readonly double Capacity,WinterSecurity,FoodSecurity,Health,AnnualReturn;
        public readonly double[] Diet;
        public readonly double CultivationShare,HerdingShare;
        public ForagerLivelihood(double capacity,double winter,double security,double health,double annual,double[] diet,double cultivationShare=0,double herdingShare=0)
        {Capacity=capacity;WinterSecurity=winter;FoodSecurity=security;Health=health;AnnualReturn=annual;Diet=diet;CultivationShare=cultivationShare;HerdingShare=herdingShare;}
    }
    public static class ForagerEcology
    {
        static readonly uint RegionalRain=Rng.StreamHash("forager-regional-rain"),LocalRain=Rng.StreamHash("forager-multidecade-rain"),RefugialDrought=Rng.StreamHash("forager-refugial-drought"),ResourceMosaic=Rng.StreamHash("forager-resource-mosaic");
        public static double ResourceClaim(double population,double dietShare,bool legacyConcave=false)
        {
            double claim=Math.Max(0,population)*Math.Max(0,dietShare);
            // Resource access cannot improve merely by splitting an identical
            // population into more records. Old checkpoints retain their rules.
            return legacyConcave?Math.Pow(claim,.75):claim;
        }
        public static double Smooth(int seed,string channel,int location,double years,double period)
            =>SmoothStream(seed,Rng.StreamHash(channel),location,years,period);
        static double SmoothStream(int seed,uint stream,int location,double years,double period)
        {
            int epoch=(int)Math.Floor(years/period);double t=years/period-epoch;t=t*t*(3-2*t);
            double a=Rng.ValueFromStreamHash(seed,stream,unchecked(location*7919+epoch)),b=Rng.ValueFromStreamHash(seed,stream,unchecked(location*7919+epoch+1));return a+(b-a)*t;
        }
        static double HydrologicalWater(ForagerDistrict d,double moisture,double rain,double greening,double drought)
        {
            double water=D.Clamp(d.Water*moisture+.2*d.River*(1-.5*drought));
            return water+Math.Max(0,D.Clamp((rain-180)/700)*.65-water)*greening;
        }
        public static ForagerEnvironment At(int seed,ForagerDistrict d,double years,int elevationM=0,bool climateMean=false)
        {
            var glacial=PaleolithicRules.Climate(seed,years,d.Center.Z,elevationM,d.Province);
            double province=climateMean?.56:SmoothStream(seed,RegionalRain,d.Province,years,1450),local=climateMean?.5:SmoothStream(seed,LocalRain,d.Id,years,160);
            double severe=climateMean?1:SmoothStream(seed,RefugialDrought,d.Province,years,420);
            double drought=D.Clamp((.18-severe)/.18)*D.Clamp((1.2-d.Aridity)/1.2);
            double moisture=D.Clamp(glacial.PrecipitationMultiplier*(.72+.5*province)*(.82+.36*local)*(1-.75*drought),.12,1.6);
            double pulse=MonsoonRain(d,years,glacial.Ice)*(1-.6*drought),greening=D.Clamp((pulse-10)/50);
            double rain=d.PetMm>0?Math.Max(0,d.AnnualRainMm*moisture+pulse):0;
            double aridity=d.PetMm>0?rain/(d.PetMm*D.Clamp(1+.025*glacial.TemperatureDeltaC,.65,1.3)):d.Aridity*moisture;
            double winter=d.WinterC+glacial.TemperatureDeltaC,summer=d.SummerC+glacial.TemperatureDeltaC,mean=d.MeanC+glacial.TemperatureDeltaC;
            double latitude=Math.Abs(d.Center.Z),snow=D.Clamp((6-summer)/8)*D.Clamp((latitude-.43)/.3);
            double mountain=D.Clamp((elevationM-(3300-1700*glacial.Ice))/1500)*D.Clamp((10-summer)/15);
            double ice=D.Clamp(Math.Max(snow,mountain)*(.4+.6*glacial.Ice));
            double growth=D.Clamp((summer+2)/20)*D.Clamp((mean+16)/24);
            double npp=d.Productivity*growth*Math.Pow(moisture,.7)*(1-.9*ice);
            npp+=Math.Max(0,900*(1-Math.Exp(-rain/900))*growth*(1-.9*ice)-npp)*greening;
            double trees=D.Clamp((winter+30)/25)*D.Clamp((summer-5)/14)*D.Clamp((aridity-.25)/.9);
            double forestPotential=Math.Max(d.Canopy,.7*D.Clamp((npp-250)/700)*D.Clamp((aridity-.3)/.9));
            double canopy=forestPotential*trees,water=HydrologicalWater(d,moisture,rain,greening,drought);
            // A review covers centuries: average the fast local moisture
            // oscillation, retaining the slower province/drought/monsoon regime.
            double slowMoisture=D.Clamp(glacial.PrecipitationMultiplier*(.72+.5*province)*(1-.75*drought),.12,1.6);
            double slowRain=d.PetMm>0?Math.Max(0,d.AnnualRainMm*slowMoisture+pulse):0;
            double meanWater=HydrologicalWater(d,slowMoisture,slowRain,greening,drought);
            double pathogens=d.Pathogens*D.Clamp((mean-6)/18)*D.Clamp(moisture/.8);
            double disturbance=climateMean?1:.7+.6*SmoothStream(seed,ResourceMosaic,d.Id,years,650);
            var food=new double[5];var lean=new double[5];
            double change=d.Productivity>1?D.Clamp(npp/d.Productivity,0,1.7):0,open=D.Clamp(d.Canopy-canopy);
            for(int k=0;k<5;k++)
            {
                double climate=k<3?change:k==3?D.Clamp(.4+.6*moisture,0,1.3)*(1-.85*ice):1-.8*ice;
                double habitat=k==2?1+.7*open:k==0?.6+.4*D.Clamp((summer+5)/25):1;
                food[k]=Math.Max(0,d.Food[k]*climate*habitat*disturbance);
                lean[k]=D.Clamp(1-d.Seasonality[k]*(.45+.55*D.Clamp((15-winter)/35)),.04,1);
            }
            if(greening>0)
            {
                double green=D.Clamp(npp/850d),baseGreen=D.Clamp(d.Productivity/850d),days=D.Clamp((d.GrowingDays+glacial.TemperatureDeltaC*5)/240d);
                food[0]+=Math.Max(0,(.06+.9*green)*D.Clamp(aridity/.7)*(.4+.6*days)*disturbance-food[0])*greening;
                food[1]+=Math.Max(0,d.Food[1]*(.06+.5*green)/(.06+.5*baseGreen)*disturbance-food[1])*greening;
                food[2]+=Math.Max(0,d.Food[2]*(.08+.6*green)/(.08+.6*baseGreen)*(1+.7*open)*disturbance-food[2])*greening;
                lean[0]*=1-.3*D.Clamp(pulse/Math.Max(1,rain))*greening;
            }
            return new ForagerEnvironment(years,winter,summer,mean,ice,moisture,npp,canopy,water,pathogens,drought,disturbance,food,lean,aridity,rain,meanWater,seed);
        }
        public static double MonsoonRain(ForagerDistrict d,double years,double ice)
        {
            if(d.OceanMoistureAccess<=0)return 0;
            double latitude=Math.Abs(Math.Asin(d.Center.Z)*180/Math.PI),age=200000-years;
            double insolation=.5+.5*Math.Cos((age-8000)/23000*Math.PI*2+(d.Center.Z<0?Math.PI:0));
            double summer=D.Clamp((insolation-.35)/.65),belt=10+13*insolation;
            double monsoon=900*summer*Math.Exp(-Math.Pow((latitude-belt)/9,2))*(1-.65*ice);
            double winterStorms=220*insolation*Math.Exp(-Math.Pow((latitude-31)/6,2))*(1-.5*ice);
            return (monsoon+winterStorms)*d.OceanMoistureAccess;
        }
        public static double Sigmoid(double x)=>x>35?1:x< -35?0:1/(1+Math.Exp(-x));
        static void WildFoodReturns(ForagerDistrict d,ForagerEnvironment e,ForagerCohort c,Span<double> returns)
        {
            double Use(int k)=>k<c.Use.Length?D.Clamp(c.Use[k]):0;
            double plants=D.Clamp(Use(27)+.08*Use(33)+.1*Use(39)),tending=ForagerDevelopment.WildPlantSupport(d,e,c);
            double microliths=Use(ForagerDevelopment.Microliths),weirs=Use(ForagerDevelopment.FishWeirs)*D.Clamp(d.River),dugouts=Use(ForagerDevelopment.Dugouts)*D.Clamp(d.River+d.Coast);
            returns[0]=.038*(.35+.2*Use(0)+.35*plants+.25*Use(26)+.1*Use(28)+.06*Use(38))*(1+.18*tending);
            returns[1]=.014*(.2+.45*Use(25)+.3*Use(17)+.1*Use(4)+.15*Use(40))+.014*.12*microliths;
            returns[2]=.034*(.2+.3*Use(4)+.25*Use(22)+.12*Use(17)+.1*Use(3)+.06*Use(33))+.034*.06*microliths;
            returns[3]=.075*(.08+.3*Use(19)+.5*Use(24)+.2*Use(18)+.18*Use(37))+.075*(.22*weirs+.08*dugouts);
            returns[4]=.13*(.18+.22*Use(19)+.3*Use(24)+.45*Use(30)+.1*Use(37))+.13*.06*dugouts;
        }
        public static double ForagingWorkReturn(ForagerDistrict d,ForagerEnvironment e,ForagerCohort c,out double leanReliability)
        {
            Span<double> returns=stackalloc double[5];WildFoodReturns(d,e,c,returns);double annual=0,lean=0;
            double stored=D.Clamp(.28*ForagerProduction.Use(c,23)+.27*ForagerProduction.Use(c,32)+.08*ForagerProduction.Use(c,28));
            for(int k=0;k<5;k++){double food=e.Food[k]*returns[k];annual+=food;lean+=food*D.Clamp(e.LeanSeason[k]+stored);}
            leanReliability=annual>0?lean/annual:0;return annual;
        }
        public static (double crops,double herds) ManagedPopulationShares(ForagerDistrict d,ForagerEnvironment e,ForagerCohort c,ForagerCulture culture,double cropCommunities,double herdCommunities)
        {
            cropCommunities=D.Clamp(cropCommunities);herdCommunities=D.Clamp(herdCommunities);
            if(cropCommunities==0&&herdCommunities==0)return(0,0);
            if(culture==null||c.Population<=0)return(cropCommunities,(1-cropCommunities)*herdCommunities);
            if(cropCommunities==1)return(1,0);
            // Use the existing sampled community sizes, rather than treating
            // one farming village as the same number of people as one band.
            double farming=0;
            if(cropCommunities>0)
            {
                double target=Prehistory.SettledCommunityTarget(e.WorldSeed,d,c,culture);int count=Prehistory.SettledCommunityCount(c.Population,target);
                farming=count>0?c.Population/count:c.Population;
            }
            double wild=Math.Min(c.Population,Prehistory.ResidentialCommunityTarget(e.WorldSeed,d,c,culture,e,false));
            double pastoral=herdCommunities>0?Math.Min(c.Population,Prehistory.ResidentialCommunityTarget(e.WorldSeed,d,c,culture,e)):0;
            double crops=cropCommunities*farming,herds=(1-cropCommunities)*herdCommunities*pastoral,foragers=(1-cropCommunities)*(1-herdCommunities)*wild,total=crops+herds+foragers;
            return total>0?(crops/total,herds/total):(0,0);
        }
        // Returns are person-support equivalents per km², not raw plant biomass.
        // Numerical coefficients are comparative game priors; the mechanisms
        // (winter bottleneck, pathogens, storage, toolkit fit) have separate tests.
        public static ForagerLivelihood Livelihood(ForagerDistrict d,ForagerEnvironment e,HomininLineage lineage,ForagerCohort c,ForagerCulture culture,ForagerResources resources,bool sharedProducts=false)
        {
            double share=c.ProgressiveShare;
            if(share>=1||c.AncestralToolkit==null)return LivelihoodBase(d,e,lineage,c,culture,resources,sharedProducts);
            var advanced=ForagerSpeciesTechnology.PopulationView(c,share);
            var archaic=ForagerSpeciesTechnology.PopulationView(c.AncestralToolkit,1-share);
            var sap=LivelihoodBase(d,e,lineage,advanced,culture,resources,sharedProducts);
            var basic=LivelihoodBase(d,e,lineage,archaic,culture,resources,sharedProducts);
            double Harmonic(double a,double b)=>a<=0||b<=0?0:1/(share/a+(1-share)/b);
            double capacity=Harmonic(sap.Capacity,basic.Capacity),annual=Harmonic(sap.AnnualReturn,basic.AnnualReturn),winter=share*sap.WinterSecurity+(1-share)*basic.WinterSecurity;
            double security=c.Population>0?D.Clamp(capacity/c.Population,0,1.5):1;
            double health=D.Clamp((.85-.3*e.Pathogens)*(.25+.75*D.Clamp(security))*(.5+.5*winter));
            var diet=new double[5];for(int k=0;k<diet.Length;k++)diet[k]=share*sap.Diet[k]+(1-share)*basic.Diet[k];
            return new ForagerLivelihood(capacity,winter,security,health,annual,diet,share*sap.CultivationShare,share*sap.HerdingShare);
        }
        static ForagerLivelihood LivelihoodBase(ForagerDistrict d,ForagerEnvironment e,HomininLineage lineage,ForagerCohort c,ForagerCulture culture,ForagerResources resources,bool sharedProducts)
        {
            double Use(int k)=>k<c.Use.Length?D.Clamp(c.Use[k]):0;
            double preserve=Use(23),baskets=Use(28),containers=D.Clamp(Use(29)+.35*Use(39)),storage=Use(32);
            double weirs=Use(ForagerDevelopment.FishWeirs)*D.Clamp(d.River),tending=ForagerDevelopment.WildPlantSupport(d,e,c);
            Span<double> returns=stackalloc double[5];WildFoodReturns(d,e,c,returns);
            var managed=ForagerProduction.Evaluate(d,e,c,culture);
            var diet=new double[5];double annual=0,lean=0;
            for(int k=0;k<5;k++)
            {
                double stock=resources?.Stock[k]??1,preference=culture?.FoodPreference.Length>k?culture.FoodPreference[k]:.5;
                diet[k]=e.Food[k]*returns[k]*stock*(.65+.7*preference);annual+=diet[k];
                double stored=D.Clamp(.28*preserve+.27*storage+.08*baskets);
                double localReliability=k==0?.07*tending:k==3?.06*weirs:0;
                lean+=diet[k]*D.Clamp(e.LeanSeason[k]+stored+localReliability,0,1);
            }
            // Adoption is a share of communities, not a share of regional land.
            // Convert it using actual community sizes before adding the land
            // needed by each population's livelihood, then invert to capacity.
            // Dense cultivated land cannot feed unrelated foraging bands.
            double wildReturn=annual,wildLean=annual>0?lean/annual:0;
            double cultivation=Use(ForagerDevelopment.Cultivation),herding=Use(ForagerDevelopment.HerdManagement);
            double cropDensity=cultivation>0?managed.CropReturn/cultivation:0,herdDensity=herding>0?managed.HerdReturn/herding:0;
            var populationShares=ManagedPopulationShares(d,e,c,culture,cropDensity>0?cultivation:0,herdDensity>0?herding:0);
            double cropGroup=populationShares.crops,herdGroup=populationShares.herds,wildGroup=Math.Max(0,1-cropGroup-herdGroup);
            double farmDensity=cropDensity+herding*herdDensity;
            double land=(wildGroup>0?wildGroup/Math.Max(1e-12,wildReturn):0)+(cropGroup>0?cropGroup/farmDensity:0)+(herdGroup>0?herdGroup/herdDensity:0);
            annual=cropGroup+herdGroup>0?(land>0?1/land:0):wildReturn;
            double cropCalories=cropGroup*.85*(farmDensity>0?cropDensity/farmDensity:0);
            double herdCalories=.85*(herdGroup+cropGroup*(farmDensity>0?herding*herdDensity/farmDensity:0));
            double wildCalories=1-cropCalories-herdCalories;
            for(int k=0;k<5;k++)diet[k]=wildReturn>0?diet[k]/wildReturn*wildCalories:0;
            diet[0]+=cropCalories;diet[2]+=herdCalories;
            lean=annual*(wildCalories*wildLean+cropCalories*(.25+.7*Math.Max(preserve,storage))+herdCalories*(.55+.35*preserve));
            // Annual routine use is not the fraction of protection people wear
            // in winter. A trained community can prepare its known winter gear
            // before entering a colder district. Material access still matters;
            // no knowledge/skill means no hypothetical future protection.
            double WinterPractice(int k)=>ForagerTechnology.WinterPractice(d,e,c,k,sharedProducts);
            double winterCover=Math.Max(WinterPractice(35),WinterPractice(36));
            double protection=7*WinterPractice(5)+12*WinterPractice(8)+13*WinterPractice(13)+16*WinterPractice(14)+9*WinterPractice(31)+3*WinterPractice(34)*(.2+.8*winterCover)+2*(lineage.Compactness-.5);
            protection+=3*Use(ForagerDevelopment.DurableDwellings)*D.Clamp(d.Wood)*winterCover;
            double winter=Sigmoid((e.WinterC+protection+4)/3.5);
            double summer=1-D.Clamp((e.SummerC-34)/13)*(1-D.Clamp(e.Water+.3*containers+.15*e.Canopy));
            double water=D.Clamp((e.Water+.15*containers)/.33);
            double terrain=.55+.45*Math.Exp(-d.Relief/1400.0),disease=1-.55*e.Pathogens;
            double seasonal=D.Clamp(lean/Math.Max(.00001,annual),.03,1);
            double effective=annual*(.25+.75*seasonal)*winter*summer*water*terrain*disease*(1-e.IceCover);
            // Body size changes an individual's energy needs, strength and
            // foraging ability together. Applying only its metabolic penalty
            // here made the lightest lineage inevitably replace every other
            // human over deep time. Regional efficiency follows the actual
            // toolkit, diet, climate and resource access instead.
            double capacity=d.AreaKm2*effective;
            double population=c.Population,security=population>0?D.Clamp(capacity/Math.Max(1,population),0,1.5):1;
            double health=D.Clamp((.85-.3*e.Pathogens)*(.25+.75*D.Clamp(security))*(.5+.5*winter));
            return new ForagerLivelihood(capacity,winter,security,health,annual,diet,cropCalories,herdCalories);
        }
        public static void RecoverResources(ForagerResources r,double years,double population,double capacity,double[] diet)
        {
            double pressure=population/Math.Max(1,capacity);double[] recovery={.9,.5,.055,.28,.12};
            for(int k=0;k<5;k++)
            {
                double demand=Math.Max(0,pressure-.45)*diet[k];double target=D.Clamp(1-demand*(k==2?.8:.45),.12,1);
                r.Stock[k]=D.Q(PaleolithicRules.Approach(r.Stock[k],target,recovery[k],years),1000000000);
            }
            r.HarvestPressure=D.Q(pressure,1000000);
        }
    }
}
