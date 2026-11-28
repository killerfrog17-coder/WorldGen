using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;
using WorldGen.Serialization;

public sealed partial class LocalTerrainExplorer
{
    public IEnumerator CheckNeolithicCropsFlow(string output,List<string> report)
    {
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException("NEOLITHIC CROPS "+why);report.Add("PASS "+why);Debug.Log("NEOLITHIC CROPS PASS "+why);}
        void Note(string text){report.Add("FIXTURE "+text);Debug.Log("NEOLITHIC CROPS FIXTURE "+text);}
        Directory.CreateDirectory(output);Application.targetFrameRate=60;npcModel??=new NpcModelClient();npcModel.Config.Enabled=false;
        double deadline=Time.unscaledTimeAsDouble+120;while(!InitialViewReady&&Time.unscaledTimeAsDouble<deadline)yield return null;
        Check(InitialViewReady&&CenterReady,"The real terrain and local interaction gate are ready");
        bool previousPaused=paused;var mode=Mode;double multiplier=PlayerRules.Settings.ItemCraftingTimeMultiplier;var previousWeather=TestWeatherOverride;
        InitializeInventory();SetInventoryOpen(false);humanCamera.Restore(0,false);landscapeReviewCamera=null;paused=true;
        PlayerRules.Mode=GameMode.Survival;ApplyPlayerMode();Vitals.Restore();motion.Flying=false;PlayerRules.Settings.ItemCraftingTimeMultiplier=.1;
        WeatherControl.Set("clear");TestWeatherOverride=new WeatherFrame(22,.5,0,0,.1,0,1500,500,8000,1,1,2,0);PlayerRules.SetLocalSolarHour(11,Math.Atan2(Position.Y,Position.X)*180/Math.PI);nextWeatherAt=0;SetDaylight(LocalSolarHour,skyYear);
        var seed=NeolithicAgriculture.CreateSeed(1,Position,.5,species:"Review cool-season grain",cropId:"review-finite-cereal");seed.Id="review-crop-seed";Inventory.Items.Add(seed);
        var digger=HumanEquipment.Item(PossessionKind.DiggingStick,981,"grain-review",Position);Inventory.Items.Add(digger);SetCraftWorkArea(digger);MovePossession(digger.Id,PossessionPlace.RightHand);SetCraftWorkArea(seed);
        Note("Finite 0.5 kg seed, digging stick, quern, hammer, hand drill, filled vessel and steady22C dry weather are controlled fixtures. Actual terrain admission, timed planting, harvest, processing and cooking are exercised. Calendar advances to sowing and maturity are explicit test time skips; this does not verify natural weather over a season. Capped60 functional review, not FPS evidence.");
        IEnumerator Shot(string name)
        {bool held=paused;paused=false;UpdateCamera();for(int i=0;i<16;i++)yield return null;yield return new WaitForEndOfFrame();var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());Destroy(image);paused=held;}
        void Aim(Vector3 target)
        {for(int i=0;i<3;i++){UpdateHumans();UpdateCamera();var d=(target-view.transform.localPosition).normalized;heading=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;pitch=-Mathf.Asin(d.y)*Mathf.Rad2Deg;UpdateCamera();}campGroundAt=0;Physics.SyncTransforms();}
        void Calendar(double day)=>PlayerRules.CalendarOffsetSeconds=day*SimulationTime.Day-SimulationTime.Seconds(sourceWorld.Prehistory)-PlayerRules.PendingHistorySeconds;
        IEnumerator FinishRecipe(string recipe,Possession item)
        {
            SetCraftWorkArea(item);RefreshInventoryNearby(true);paused=false;Check(StartPortableCraft(recipe,item.Id),"Ordinary item action starts "+recipe);
            double until=Time.unscaledTimeAsDouble+25;while(Inventory.Crafts.Any(j=>j.WorkpieceId==item.Id)&&Time.unscaledTimeAsDouble<until)yield return null;
            paused=true;Check(!Inventory.Crafts.Any(j=>j.WorkpieceId==item.Id),"Timed item work completes "+recipe);
        }
        try
        {
            TerrainHandoff.Coordinates(frame,Position,out double ox,out double oz);double now=LivingClock.CalendarDay;
            V chosen=default;double sowDay=now;string last="";var rejects=new Dictionary<string,int>();
            for(int i=0;i<240&&chosen.Length<.9;i++)
            {
                double angle=i*2.399963229728653,range=3+Math.Sqrt(i)*4;var at=frame.Position(ox+Math.Sin(angle)*range,oz+Math.Cos(angle)*range);var site=WildSite(at);
                seed.CropFamily=site.MeanTemperatureC>=20?(site.Moisture>.75?3:2):1;
                for(int day=0;day<365;day+=7)
                {
                    last=NeolithicAgriculture.PlantReason(seed,site,now+day,SmallCropOutline());if(last.Length>0)continue;
                    Calendar(now+day);last=CropSiteReason(seed,at,SmallCropOutline());if(last.Length>0)continue;
                    chosen=at;sowDay=LivingClock.CalendarDay;break;
                }
                if(last.Length>0){rejects.TryGetValue(last,out int count);rejects[last]=count+1;}
            }
            File.WriteAllText(Path.Combine(output,"crop-site-rejections.json"),WorldJson.Write(rejects));
            Check(chosen.Length>.9,"A natural unsalted, gently sloped and open soil plot is admitted: "+last);
            Calendar(sowDay);TerrainHandoff.Coordinates(frame,chosen,out double x,out double z);motion.Place(x,z-1.4,CampFloor(x,z-1.4));PreparePlayerSolids();Aim(new Vector3((float)(x-originX),(float)CampFloor(x,z),(float)(z-originZ)));
            SetCraftWorkArea(seed);RefreshInventoryNearby(true);
            Check(PlayerCropReason(seed).Length==0,"The ordinary inventory sowing action admits the aimed site: "+PlayerCropReason(seed));
            double mass=seed.MassKg;var prior=new HashSet<string>(Camp.Objects.Select(c=>c.Id));BeginCropPatch(seed);Check(worldToolWork!=null,"Sowing starts actual digging-stick work");
            paused=false;deadline=Time.unscaledTimeAsDouble+25;while(worldToolWork!=null&&Time.unscaledTimeAsDouble<deadline)yield return null;paused=true;
            var crop=Camp.Objects.SingleOrDefault(c=>!prior.Contains(c.Id)&&c.Kind==CampKind.CropPatch);Check(crop!=null&&worldToolWork==null,"Timed sowing creates one real cultivated stand: "+inventoryNotice+" work="+(worldToolWork==null?"finished/interrupted":worldToolWork.Done+"/"+worldToolWork.Required));
            Check(Math.Abs(mass-seed.MassKg-NeolithicAgriculture.SeedMass(crop.Crops.Founder,crop.Crops.Outline))<1e-7,"Sowing consumes exactly the saved founding seed mass");
            Calendar(crop.Crops.MaturityCalendarDay+.1);campUpdateAt=0;UpdateCamp();
            Check(NeolithicAgriculture.Growth(crop)>.99&&NeolithicAgriculture.AvailableHeadsKg(crop)>.2,"The same annual crop matures analytically after the explicit calendar skip");
            var local=campVisuals[crop.Id].Root.transform.localPosition;landscapeReviewCamera=local+new Vector3(4.8f,2.4f,5.8f);landscapeReviewRotation=Quaternion.LookRotation(local+Vector3.up*.5f-landscapeReviewCamera.Value,Vector3.up);yield return Shot("grain-ripe-stand");landscapeReviewCamera=null;
            motion.Place(x,z-1.4,CampFloor(x,z-1.4));double available=NeolithicAgriculture.AvailableHeadsKg(crop);
            WorkWildPatch(crop,"Harvesting the ripe grain review",90,()=>{foreach(var item in NeolithicAgriculture.Harvest(crop,LivingClock.CalendarDay,CurrentWeather.TemperatureC))ReceiveToolMaterial(item);});
            paused=false;deadline=Time.unscaledTimeAsDouble+25;while(worldToolWork!=null&&Time.unscaledTimeAsDouble<deadline)yield return null;paused=true;
            var heads=Inventory.Items.SingleOrDefault(p=>p.Kind==PossessionKind.GrainHeads&&p.CropId==seed.CropId);
            Check(heads!=null&&Inventory.Items.Any(p=>p.Kind==PossessionKind.Straw)&&NeolithicAgriculture.AvailableHeadsKg(crop)<available,"Real timed harvest depletes this plot and yields separate heads and straw");
            var quern=PortableTechnology.Create(PossessionKind.Grindstone,Position);Inventory.Items.Add(quern);SetCraftWorkArea(quern,1);
            var hammer=HumanEquipment.Item(PossessionKind.SmallRock,912,"grain-hammer",Position);Inventory.Items.Add(hammer);SetCraftWorkArea(hammer,2);
            var water=PortableTechnology.Create(PossessionKind.Waterskin,Position);Inventory.Items.Add(water);SetCraftWorkArea(water,3);PaleolithicWater.Fill(water,new WaterQuality(LocalWaterKind.River,.01,0,0),.5);
            yield return FinishRecipe(NeolithicCrafting.CleanRecipe,heads);Check(heads.Kind==PossessionKind.CleanGrain&&heads.PropaguleViable&&heads.CropId==seed.CropId,"Threshing produces actual sowable grain with the same crop provenance");
            yield return FinishRecipe(NeolithicCrafting.GrindRecipe,heads);Check(heads.Kind==PossessionKind.PlantMeal&&!heads.PropaguleViable&&heads.FoodKcalPerKg>3000,"The real quern and hammer produce nutritious meal, which cannot be replanted");
            double beforeWater=water.WaterLitres;yield return FinishRecipe("plant-cake",heads);Check(heads.Kind==PossessionKind.PlantCake&&Math.Abs(water.WaterLitres-beforeWater+.08)<1e-7,"Cake mixing consumes exactly 80 ml from the existing vessel");
            SetCraftWorkArea(heads);var fire=new CampObject{Kind=CampKind.Fire,Position=frame.Position(x-1.1,z-1.5),LastSimulatedSeconds=Camp.SimulatedSeconds};Camp.Objects.Add(fire);
            foreach(var kind in new[]{PossessionKind.TinderBundle,PossessionKind.KindlingBundle}){var fuel=PortableTechnology.Create(kind,fire.Position);Inventory.Items.Add(fuel);AddCampMaterial(fire,fuel);}
            var branch=WoodCrafting.Branch(new ScatterInstance{Id=712,Kind=ScatterKind.Branch,Position=fire.Position,WidthM=2,HeightM=.06});branch.NaturalId=0;Inventory.Items.Add(branch);AddCampMaterial(fire,branch);
            var drill=PortableTechnology.Create(PossessionKind.HandDrillSet,Position);Inventory.Items.Add(drill);SetCraftWorkArea(drill);LightCamp(fire);
            paused=false;deadline=Time.unscaledTimeAsDouble+25;while(worldToolWork!=null&&Time.unscaledTimeAsDouble<deadline)yield return null;paused=true;
            Check(fire.Burning,"An actual fueled hearth is ignited through timed hand-drill work: "+inventoryNotice);
            RefreshCampChoices(fire,true);campChoiceIndex=campChoices.FindIndex(c=>c.Item==heads&&c.Action==0);Check(campChoiceIndex>=0,"The grain cake is offered by ordinary fire cooking controls");RememberCampChoice();QuickFireAction(fire);
            for(int i=0;i<100&&!heads.Cooked;i++)CampRules.Advance(fire,60,0,.4,0,.2);
            Check(heads.Cooked&&!heads.Burnt&&fire.CookingItems.Contains(heads),"The finite physical grain cake cooks in the fueled hearth");
            RefreshCampChoices(fire,true);campChoiceIndex=campChoices.FindIndex(c=>c.Item==heads&&c.Action==1);Check(campChoiceIndex>=0,"The cooked cake can be retrieved");RememberCampChoice();QuickFireAction(fire);
            Check(Inventory.Find(heads.Id)==heads&&!fire.CookingItems.Contains(heads),"Retrieval returns the same cooked item once");
            SetInventoryOpen(true);inventoryContext=new NearbyPossession{Item=heads};inventoryMenuAt=new Vector2(Screen.width*.62f,Screen.height*.2f);yield return Shot("grain-cooked-food");inventoryContext=null;SetInventoryOpen(false);
            // Same finite crop kernel, larger scene geometry. The food action
            // chain above already used ordinary player controls; this explicit
            // second finite seed fixture isolates prepared GPU field rendering.
            var fieldSeed=NeolithicAgriculture.CreateSeed(seed.CropFamily,Position,4,species:seed.FoodSpecies,cropId:seed.CropId);
            var fieldOutline=BuildingFootprint.RoundedRectangle(12,16,1,2);CampObject field=null;double fieldNow=LivingClock.CalendarDay;
            for(int i=0;i<96&&field==null;i++)
            {
                double a=i*2.399963229728653,r=30+Math.Sqrt(i)*5;var at=frame.Position(x+Math.Sin(a)*r,z+Math.Cos(a)*r);var site=WildSite(at);
                for(int day=0;day<365;day+=7)
                {
                    Calendar(fieldNow+day);if(CropSiteReason(fieldSeed,at,fieldOutline).Length>0)continue;
                    field=NeolithicAgriculture.Plant(Camp,fieldSeed,at,site,LivingClock.CalendarDay,out _,fieldOutline);break;
                }
            }
            Check(field!=null,"An admitted 192 m2 field consumes a second explicit finite seed fixture");
            field.ClearedWidthM=12;field.ClearedDepthM=16;Calendar(field.Crops.MaturityCalendarDay+.1);campUpdateAt=0;UpdateCamp();
            Check(campVisuals[field.Id].Root.GetComponentInChildren<LocalTerrainCropRendering>()!=null,"Larger fields publish the retained instanced cereal renderer, not individual plant objects");
            var fieldPoint=campVisuals[field.Id].Root.transform.localPosition;landscapeReviewCamera=fieldPoint+new Vector3(11,4,13);landscapeReviewRotation=Quaternion.LookRotation(fieldPoint+Vector3.up*.7f-landscapeReviewCamera.Value,Vector3.up);
            yield return Shot("grain-household-field");landscapeReviewCamera=null;
            var saved=PlayerRules.Copy();StorePlayer(saved);var loaded=WorldJson.Read<PlaySession>(WorldJson.Write(saved));loaded.Validate();
            Check(loaded.Camp.Objects.Single(c=>c.Id==crop.Id).Crops.TotalHarvestedHeadsKg==crop.Crops.TotalHarvestedHeadsKg&&loaded.Inventory.Find(heads.Id)?.Cooked==true,"Full current-version session round-trip retains the actual crop depletion, provenance and cooked food");
            File.WriteAllText(Path.Combine(output,"grain-session.json"),WorldJson.Write(saved));
        }
        finally{CancelWorldToolWork();inventoryContext=null;campMenu=null;SetInventoryOpen(false);PlayerRules.Settings.ItemCraftingTimeMultiplier=multiplier;PlayerRules.Mode=mode;TestWeatherOverride=previousWeather;ApplyPlayerMode();landscapeReviewCamera=null;paused=previousPaused;UpdateCamera();}
    }
}
