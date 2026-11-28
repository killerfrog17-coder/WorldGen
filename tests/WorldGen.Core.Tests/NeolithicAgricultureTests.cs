using WorldGen.Core;
using WorldGen.Serialization;

static class NeolithicAgricultureTests
{
    public static void Run()
    {
        int checks=0;void Check(bool ok,string why){if(!ok)throw new Exception(why);checks++;}
        void Near(double a,double b,string why)=>Check(Math.Abs(a-b)<1e-8,why);
        var at=new V(1,0,0);ForageProduct product=null;GroundSpecialist plant=null;bool excluded=false;
        for(int i=0;i<200&&(product==null||!excluded);i++)
        {
            var candidate=new GroundSpecialist{Form=SpecialistForm.Spike,MorphologyCode=((int)SpecialistForm.Spike<<24)|(i<<4),Name="Local goldhead",HeightM=.9,Shade=.1,Moisture=.5,MinWarmC=8,MaxWarmC=24,MaxSalinity=.1};
            var source=NeolithicAgriculture.Source(candidate);if(source==null)excluded=true;else if(product==null){product=source;plant=candidate;}
        }
        Check(product!=null&&excluded,"Only some plausible spike lineages produce edible cereal seed");
        Check(Foraging.Products(plant).Any(p=>p.Kind==PossessionKind.GrainHeads),"Real regional specialist products include viable grain heads");
        var damp= new GroundSpecialist{Form=plant.Form,MorphologyCode=plant.MorphologyCode,Name="Local marshhead",HeightM=.9,Shade=.1,Moisture=.8,MinWarmC=12,MaxWarmC=28,MaxSalinity=.1};
        Check(NeolithicAgriculture.Source(damp).CropFamily==3,"Moist-margin grain is distinct from a universal wheat crop");
        damp.Moisture=.4;damp.MinWarmC=20;damp.MaxWarmC=34;Check(NeolithicAgriculture.Source(damp).CropFamily==2,"Warm-season small grain has its own environment type");
        var heads=Foraging.Gather(product,at);Check(heads.PropaguleViable&&heads.CropId==product.CropId&&!Foraging.Food(heads),"Gathered seed heads retain lineage and are not edible clean grain");
        Possession Craft(PlayerInventory inventory,Possession input,string recipe)
        {
            if(!inventory.Items.Contains(input))inventory.Items.Add(input);
            Check(PortableCrafting.Plan(inventory,inventory.Items,PortableCrafting.Recipe(recipe),input.Id,out var plan,out string reason),"Real portable recipe plans: "+recipe+" / "+reason);
            var job=PortableCrafting.Start(inventory,plan);var result=PortableCrafting.Advance(inventory,job,10000,new PlaySettings());Check(result!=null,"Real work completes "+recipe);return result;
        }
        var inventory=new PlayerInventory();double headMass=heads.MassKg;var grain=Craft(inventory,heads,NeolithicCrafting.CleanRecipe);
        Near(grain.MassKg,headMass*.62,"Threshing and winnowing lose husk/chaff mass");
        Check(NeolithicAgriculture.Viable(grain)&&Foraging.Food(grain)&&grain.Name.Contains(product.Species),"Clean grain is real food and viable reserved seed from its actual source");
        var ground=new LocalTerrainSample{WaterSurfaceM=double.NaN,Ground=new GroundProfile{DepthM=.7,WaterCapacityMm=120,Fertility=.8,Drainage=.7,Gravel=.05,PH=6.5},Forest=new ForestCoverProfile{Coverage=.1}};
        var site=new WildPlantSite(ground,45,15,19,.8,.05);
        var outline=BuildingFootprint.Polygon(new V(0,0,0),new V(2,0,0),new V(2,0,1),new V(1,0,1),new V(1,0,2),new V(0,0,2));
        var state=new CampState();double before=grain.MassKg;var crop=NeolithicAgriculture.Plant(state,grain,at,site,100,out string plantReason,outline);
        Check(crop!=null,"Actual reserved grain plants an irregular cultivated patch: "+plantReason);Near(before-grain.MassKg,outline.Area*.018,"Sowing consumes actual seed mass proportional to real polygon area");
        Check(!crop.Crops.Outline.Contains(1.5,1.5),"Crop footprint preserves its empty L notch");
        Check(NeolithicAgriculture.Harvest(crop,100,19).Count==0&&NeolithicAgriculture.Growth(crop)==0,"No grain can be harvested on planting day");
        var direct=crop.Copy();var daily=crop.Copy();double ripe=crop.Crops.MaturityCalendarDay;
        NeolithicAgriculture.Advance(direct,ripe+55);for(double day=101;day<ripe+55;day++)NeolithicAgriculture.Advance(daily,day);NeolithicAgriculture.Advance(daily,ripe+55);
        Near(direct.Crops.GrowingDays,daily.Crops.GrowingDays,"Seasonal growth agrees for one jump versus daily queries");Near(direct.Crops.StandingHeadsKg,daily.Crops.StandingHeadsKg,"Overripe grain loss is partition invariant");Near(direct.Crops.StandingStrawKg,daily.Crops.StandingStrawKg,"Overripe straw loss is partition invariant");
        NeolithicAgriculture.Advance(crop,ripe+1);double available=crop.Crops.StandingHeadsKg;var harvested=NeolithicAgriculture.Harvest(crop,ripe+1,19,1000);
        Check(harvested.Count==2&&harvested.Any(p=>p.Kind==PossessionKind.Straw),"Annual harvest returns finite grain heads and separate straw");
        var straw=harvested.Single(p=>p.Kind==PossessionKind.Straw);Check(CampRules.Tinder(straw)&&CampRules.Fuel(straw)&&CampRules.Bedding(straw),"Actual crop straw reuses tinder, fuel and bedding systems");
        Near(harvested.Single(p=>p.Kind==PossessionKind.GrainHeads).MassKg,available,"Harvest is bounded by actual standing head stock");
        Check(NeolithicAgriculture.Harvest(crop,ripe+1,19).Count==0&&crop.Crops.StandingHeadsKg==0,"Repeated harvesting cannot duplicate a crop");
        NeolithicAgriculture.Advance(crop,ripe+366);Check(NeolithicAgriculture.Harvest(crop,ripe+366,19).Count==0,"An exhausted annual crop does not regrow without fresh seed");
        NeolithicAgriculture.Advance(direct,10000000);Check(direct.Crops.StandingHeadsKg==0&&direct.Crops.StandingStrawKg==0,"Long neglected ripe crops are lost without elapsed-day replay");
        Possession Seed()=>NeolithicAgriculture.CreateSeed(1,at,1,"Local goldhead",product.CropId);
        foreach(string bad in new[]{"salt","bare","shade","frozen","steep","dry","late"})
        {
            var g=ground;if(bad=="salt")g.Ground.Salinity=.7;if(bad=="bare")g.Ground.DepthM=.01;if(bad=="shade")g.Forest.Coverage=.9;
            var badSite=new WildPlantSite(g,45,15,bad=="frozen"?-4:19,bad=="dry"?.05:.8,bad=="steep"?.7:.05);
            var seed=Seed();double mass=seed.MassKg;var rejected=NeolithicAgriculture.Plant(new CampState(),seed,at,badSite,bad=="late"?280:100,out _);
            Check(rejected==null&&seed.MassKg==mass,"Unsuitable "+bad+" planting does not consume seed or summon a crop");
        }
        var cooked=Seed();cooked.Cooked=true;Check(!NeolithicAgriculture.Viable(cooked),"Cooking consumes the seed's viability");
        var careState=new CampState();var tended=NeolithicAgriculture.Plant(careState,Seed(),at,site,100,out _);var untouched=tended.Copy();
        Check(NeolithicAgriculture.Tend(tended,107)&&!NeolithicAgriculture.Tend(tended,107),"Tending is finite and cannot repeat in the same instant");
        var vessel=PortableTechnology.Create(PossessionKind.Waterskin,at);PaleolithicWater.Fill(vessel,new WaterQuality(LocalWaterKind.River,0,0,0),2);double water=vessel.WaterLitres;
        Check(NeolithicAgriculture.Water(tended,vessel,108),"A real fresh-water vessel waters the small crop");Near(water-vessel.WaterLitres,NeolithicAgriculture.WaterLitres(tended),"Watering debits the finite vessel supply");
        NeolithicAgriculture.Advance(tended,tended.Crops.MaturityCalendarDay+1);NeolithicAgriculture.Advance(untouched,untouched.Crops.MaturityCalendarDay+1);Check(tended.Crops.StandingHeadsKg>untouched.Crops.StandingHeadsKg,"Bounded care improves a finite annual yield");
        var harvestHeads=harvested.Single(p=>p.Kind==PossessionKind.GrainHeads);var cleaned=Craft(inventory,harvestHeads,NeolithicCrafting.CleanRecipe);string cropId=cleaned.CropId;
        var reserve=cleaned.Copy();reserve.Id="reserved-seed";Foraging.Resize(reserve,.08);Foraging.Resize(cleaned,cleaned.MassKg-.08);inventory.Items.Add(reserve);
        inventory.Items.Add(PortableTechnology.Create(PossessionKind.Grindstone,at));inventory.Items.Add(new Possession{Id="hammer",Kind=PossessionKind.SmallRock,MassKg=1,WidthM=.12,HeightM=.12,DepthM=.12,Position=at,Variant=ToolStone.Encode(ToolStoneMaterial.Chert,0)});
        var meal=Craft(inventory,cleaned,NeolithicCrafting.GrindRecipe);Check(!NeolithicAgriculture.Viable(meal)&&meal.CropId==cropId&&meal.FoodSourceKind==PossessionKind.CleanGrain&&meal.Name.Contains("grain meal"),"Grinding retains honest crop identity but destroys seed viability");
        var pot=PortableTechnology.Create(PossessionKind.Waterskin,at);PaleolithicWater.Fill(pot,new WaterQuality(LocalWaterKind.River,0,0,0),1);inventory.Items.Add(pot);var cake=Craft(inventory,meal,"plant-cake");
        Check(cake.CropId==cropId&&cake.FoodSpecies==product.Species&&cake.FoodSourceKind==PossessionKind.CleanGrain&&!NeolithicAgriculture.Viable(cake),"Existing cake chain preserves the actual grain provenance");
        var fire=new CampObject{Kind=CampKind.Fire,Position=at,Burning=true,Materials=new(){new Possession{Id="cooking-wood",Kind=PossessionKind.Branch,MassKg=10,HeightM=2,WidthM=.06,DepthM=.06,Position=at}},CookingItems=new(){cake}};
        CampRules.Advance(fire,600,0,.3,0,1);Check(cake.Cooked&&!cake.Burnt&&cake.CropId==cropId&&cake.FoodSourceKind==PossessionKind.CleanGrain,"Existing material-fuelled cooking produces an actual grain cake with honest provenance");
        Check(NeolithicAgriculture.Viable(reserve)&&reserve.MassKg==.08,"Reserving seed removes real food mass while leaving finite planting stock");
        state.Validate();var restored=WorldJson.Read<CampState>(WorldJson.Write(state));restored.Validate();Check(restored.Objects.Single().Crops.TotalHarvestedHeadsKg==crop.Crops.TotalHarvestedHeadsKg,"Crop stock and depletion survive current-version save/load");
        var copy=state.Copy();copy.Objects[0].Crops.Founder.CropId="changed";Check(crop.Crops.Founder.CropId==cropId,"Camp copying isolates crop founder provenance");
        var invalid=state.Copy();invalid.Objects[0].Crops.StandingHeadsKg=9999;bool caught=false;try{invalid.Validate();}catch(ArgumentException){caught=true;}Check(caught,"Saved crop stock cannot exceed finite biological capacity");
        Console.WriteLine("PASS "+checks+" annual cereal seed, site, seasonal growth, finite harvest, processing and save checks");
    }
}
