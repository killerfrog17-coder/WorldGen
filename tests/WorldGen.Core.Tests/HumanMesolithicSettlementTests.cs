using WorldGen.Core;

static class HumanMesolithicSettlementTests
{
    public static void Run()
    {
        int checks=0;void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
        var techniques=Enumerable.Repeat(true,ForagerTechnology.Count).ToArray();
        var district=new ForagerDistrict{Wood=.8,Canopy=.65,Aridity=.9,AnnualRainMm=1100,River=.3};
        var habitat=new HabitatCell{ColdTenthsC=-100,WarmTenthsC=240,FloodFractionPermille=0};
        var styles=new HashSet<CampDesign>();
        for(int seed=1;seed<=100;seed++)
        {
            var culture=new ForagerCulture{Id=seed,Seed=seed,Residence=ForagerResidence.CollectorCamps};
            var home=HumanCampArchitecture.Select(culture,district,habitat,techniques,3,true);styles.Add(home.Design);
            Check(HumanCampLayout.DurableHome(home.Design)&&!home.CarryPoles,"Known durable timber craft supports local long-stay homes in a wooded district");
            Check(!HumanCampLayout.DurableHome(HumanCampArchitecture.Select(culture,district,habitat,techniques,3,false).Design),"A mobile stop does not acquire a permanent house merely from regional knowledge");
            var wet=new HabitatCell{ColdTenthsC=-100,WarmTenthsC=240,FloodFractionPermille=350};
            Check(HumanCampArchitecture.Select(culture,district,wet,techniques,3,true).Design!=CampDesign.SunkenHouse,"Flood-prone ground does not receive a sunken dwelling");
        }
        Check(styles.Contains(CampDesign.TimberRoundhouse)&&styles.Contains(CampDesign.TimberOvalHouse)&&styles.Contains(CampDesign.SunkenHouse)&&styles.Contains(CampDesign.FreeformHouse),"Shared traditions admit round, oval, sunken and irregular durable homes");
        var unknown=(bool[])techniques.Clone();unknown[ForagerDevelopment.DurableDwellings]=false;
        Check(!HumanCampLayout.DurableHome(HumanCampArchitecture.Select(new ForagerCulture(),district,habitat,unknown,3,true).Design),"Local projection does not bypass missing durable-building craft");
        Check(!HumanCampLayout.DurableHome(HumanCampArchitecture.Select(new ForagerCulture(),new ForagerDistrict{Wood=.05,Canopy=.01,Aridity=.1},habitat,techniques,3,true).Design),"A treeless base retains a locally supportable shelter tradition");
        var warmStone=new ForagerDistrict{Wood=.25,Canopy=.14,Stone=.9,Fiber=.5,Water=.6,Aridity=.7,AnnualRainMm=600,GrowingDays=240,River=.3};
        var warmDry=new HabitatCell{ColdTenthsC=100,WarmTenthsC=300,Biome=Biome.MediterraneanWoodland};var stoneStyles=new HashSet<CampDesign>();int stoneCultures=0;
        for(int seed=1;seed<=60;seed++)
        {
            var culture=new ForagerCulture{Id=seed,Seed=seed,Residence=ForagerResidence.CollectorCamps};var home=HumanCampArchitecture.Select(culture,warmStone,warmDry,techniques,1,true);
            if(home.StoneFootings){stoneCultures++;stoneStyles.Add(home.Design);Check(HumanCampLayout.DurableHome(home.Design)&&!home.CarryPoles,"Warm stone-rich long-stay traditions retain some timber and add local low stone supports");}
            Check(!HumanCampArchitecture.Select(culture,warmStone,warmDry,techniques,1,false).StoneFootings,"Short visits do not acquire stone houses from knowledge alone");
        }
        Check(stoneCultures>0&&stoneCultures<60&&stoneStyles.Contains(CampDesign.SunkenHouse)&&stoneStyles.Contains(CampDesign.TimberRoundhouse)&&stoneStyles.Contains(CampDesign.TimberOvalHouse),"Shared regional traditions permit warm sunken, round and oval stone-footed homes without making them universal");
        var noTimber=warmStone.Copy();noTimber.Wood=0;Check(!HumanCampArchitecture.Select(new ForagerCulture(),noTimber,warmDry,techniques,1,true).StoneFootings,"Stone does not replace all necessary roof timber");
        var desert=warmDry;desert.Biome=Biome.Desert;Check(!HumanCampArchitecture.Select(new ForagerCulture(),warmStone,desert,techniques,1,true).StoneFootings,"The regional variation does not populate barren desert with stone homes");
        var floodedWarm=warmDry;floodedWarm.FloodFractionPermille=250;Check(!HumanCampArchitecture.Select(new ForagerCulture(),warmStone,floodedWarm,techniques,1,true).StoneFootings,"Wet flood ground does not receive the warm dry stone-footing tradition");
        var people=new ForagerBandSample{Id=456,Residence=ForagerResidence.AquaticResidence,Techniques=techniques,Members=Enumerable.Range(0,72).Select(i=>new ForagerPersonSample{Id=i+1,Household=i/6+1,AgeYears=i%6<2?8:25}).ToArray()};people.People=people.Members.Length;
        var site=new HumanCampSite{Id=987,Design=CampDesign.TimberOvalHouse,Cover=CampCover.Reed,ShelterWidth=4.5,ShelterDepth=6,ShelterAvailable=true,LongStay=true,PermanentBase=true,StoneFootings=true};
        var homes=people.Members.GroupBy(p=>p.Household).OrderBy(h=>h.Key).ToArray();
        var offsets=homes.Select(h=>HumanCampLayout.HouseholdOffset(people,h.Key,site,53)).ToArray();
        var plans=homes.Select(h=>HumanCampLayout.HouseholdPlan(site,h.ToArray(),53)).ToArray();
        for(int i=0;i<homes.Length;i++)
        {
            Check(plans[i].WidthM>=3.5&&plans[i].DepthM>=3.5&&CampBlueprints.SleepingPlaces(plans[i])>=5,"Actual household homes have usable full-size sleeping space");
            Check(plans[i].StoneFootings,"Household sizing preserves the site's stone-footing tradition");
            for(int j=0;j<i;j++)
            {
                double a=Math.Sqrt(plans[i].WidthM*plans[i].WidthM+plans[i].DepthM*plans[i].DepthM)*.5,b=Math.Sqrt(plans[j].WidthM*plans[j].WidthM+plans[j].DepthM*plans[j].DepthM)*.5;
                Check((offsets[i]-offsets[j]).Length>a+b+1.5,"Village household footprints retain walking clearance");
            }
            Check(offsets[i].Length+Math.Sqrt(plans[i].WidthM*plans[i].WidthM+plans[i].DepthM*plans[i].DepthM)*.5<HumanCampLayout.Radius(people,site,53),"Local material/grounding footprint includes every actual home");
        }
        var group=new HumanGroupSituation{Band=people,Camp=site,PermanentBase=true,Phase=HumanCampPhase.Occupied,LocalHour=18};
        var anchor=new V(1,0,0);var objects=HumanCampLayout.Create(group,people,anchor,6371000,53);
        Check(objects.Count(o=>o.Blueprint!=null&&o.NpcHousehold!=0)==homes.Length,"A settlement contains the real sampled households without creating extra residents");
        Check(objects.Where(o=>o.Blueprint!=null&&o.NpcHousehold!=0).All(o=>o.Blueprint.StoneFootings&&o.Blueprint.Parts.Any(p=>p.Key.StartsWith("house-stone-footing-")&&p.Materials.All(m=>StoneCrafting.Rock(m)))),"Generated household plans carry the regional material variation and genuine stone contributions");
        Check(objects.Count(o=>o.Kind==CampKind.Fire)==4&&objects.Count(o=>o.Blueprint?.Design==CampDesign.RaisedCache)==4&&objects.Count(o=>o.Blueprint?.Design==CampDesign.DryingRack)==4,"Household courts share hearths, caches and processing areas");
        var again=HumanCampLayout.Create(group,people,anchor,6371000,53);
        Check(objects.Select(o=>o.Id).SequenceEqual(again.Select(o=>o.Id))&&objects.SelectMany(o=>o.OwnedMaterials()).Select(m=>m.Id).SequenceEqual(again.SelectMany(o=>o.OwnedMaterials()).Select(m=>m.Id)),"Settlements and real contributions regenerate with stable site/household identities");
        new CampState{Objects=objects.ToList()}.Validate();
        foreach(var house in objects.Where(o=>o.Blueprint!=null))foreach(var part in house.Blueprint.Parts)
        {
            var component=CampBlueprints.Components(house.Blueprint).Single(c=>c.Key==part.Key);
            Check(part.Materials.All(m=>CampBlueprints.Suitable(house.Blueprint,component,m)),"Local durable-house materials satisfy the same player construction contract");
            if(component.Kind==CampPartKind.Earthwork)Check(part.Materials.Count==0,"Excavation records work without inventing an inventory contribution");
        }
        var unstocked=HumanCampLayout.Create(group,people,anchor,6371000,53,supplyMaterials:false);
        Check(unstocked.SelectMany(o=>o.OwnedMaterials()).Any()==false,"Live-runtime plans do not manufacture replacement construction, food or work materials");
        var mobileSite=new HumanCampSite{Id=987,Design=CampDesign.LeanTo,Cover=CampCover.Brush,ShelterWidth=2.5,ShelterDepth=2.5,ShelterAvailable=true};
        people.Residence=ForagerResidence.ResidentialMobility;
        Check(HumanCampLayout.HouseholdOffset(people,homes[0].Key,mobileSite,53).Equals(HumanCampLayout.HouseholdOffset(people,homes[0].Key,mobileSite.Id,53)),"Existing mobile layout remains intact outside village bases");
        Console.WriteLine("Mesolithic settlement checks PASS: "+checks);
    }
}
