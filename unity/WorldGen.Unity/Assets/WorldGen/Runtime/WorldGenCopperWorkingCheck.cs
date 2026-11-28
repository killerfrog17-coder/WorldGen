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
    public IEnumerator CheckCopperWorkingFlow(string output,List<string> report)
    {
        void Check(bool ok,string text){if(!ok)throw new InvalidOperationException("COPPER WORKING "+text);report.Add("PASS "+text);Debug.Log("COPPER WORKING PASS "+text);}
        void Note(string text){report.Add("FIXTURE "+text);Debug.Log("COPPER WORKING FIXTURE "+text);}
        Directory.CreateDirectory(output);Application.targetFrameRate=60;
        double deadline=Time.unscaledTimeAsDouble+120;while(!InitialViewReady&&Time.unscaledTimeAsDouble<deadline)yield return null;
        Check(InitialViewReady&&CenterReady,"The ordinary local terrain and interaction gate are ready");
        bool oldPaused=paused;var oldMode=Mode;double oldMultiplier=PlayerRules.Settings.ItemCraftingTimeMultiplier;var oldWeather=TestWeatherOverride;
        InitializeInventory();SetInventoryOpen(false);humanCamera.Restore(0,false);landscapeReviewCamera=null;paused=true;
        PlayerRules.Mode=GameMode.Survival;ApplyPlayerMode();Vitals.Restore();motion.Flying=false;PlayerRules.Settings.ItemCraftingTimeMultiplier=.1;
        WeatherControl.Set("clear");TestWeatherOverride=new WeatherFrame(22,.45,0,0,.1,0,1500,500,8000,1,1,2,0);nextWeatherAt=0;
        PlayerRules.SetLocalSolarHour(11,Math.Atan2(Position.Y,Position.X)*180/Math.PI);SetDaylight(LocalSolarHour,skyYear);
        // This natural grassland cell includes a river. Work on an actual
        // dry bank rather than letting Survival swim over submerged fixtures.
        TerrainHandoff.Coordinates(frame,Position,out double startX,out double startZ);bool dryWork=false;
        for(int i=0;i<160&&!dryWork;i++)
        {
            double a=i*2.399963229728653,r=4+Math.Sqrt(i)*12,x=startX+Math.Sin(a)*r,z=startZ+Math.Cos(a)*r;
            double floor=CampFloor(x,z),near=CampFloor(x+1.8,z);var sample=walkingPatch.Sample(frame.Position(x,z));
            if(sample.Underwater||walkingPatch.Sample(frame.Position(x+1.8,z)).Underwater||Math.Abs(near-floor)>.35||Math.Abs(CampFloor(x,z+1)-CampFloor(x,z-1))>.3)continue;
            var water=SampleMotionWater(x,z);if(double.IsFinite(water.Surface)&&water.Surface>floor-.05)continue;
            motion.Place(x,z,floor);motion.Flying=false;PreparePlayerSolids();UpdateCamera();dryWork=true;
        }
        Check(dryWork,"An actual dry bank admits the player's metalworking area");
        foreach(var held in Inventory.Items.Where(p=>p.Place==PossessionPlace.LeftHand||p.Place==PossessionPlace.RightHand).ToArray())MovePossession(held.Id,PossessionPlace.Ground);
        Possession Stock(PossessionKind kind,double kg,int index=0)
        {
            var p=kind==PossessionKind.Branch?WoodCrafting.Branch(new ScatterInstance{Id=81472,Kind=ScatterKind.Branch,Position=Position,WidthM=2,HeightM=.06}):PortableTechnology.Item(kind)!=null?PortableTechnology.Create(kind,Position):HumanEquipment.Item(kind,81472,"copper-review",Position);
            p.Id="copper-review-"+Guid.NewGuid().ToString("N");p.NaturalId=0;double original=p.MassKg;Foraging.Resize(p,kg);if(p.Copper!=null)p.Copper.CopperKg*=kg/original;
            Inventory.Items.Add(p);SetCraftWorkArea(p,index);return p;
        }
        void Aim(Vector3 point)
        {for(int i=0;i<3;i++){UpdateHumans();UpdateCamera();var d=(point-view.transform.localPosition).normalized;heading=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;pitch=-Mathf.Asin(d.y)*Mathf.Rad2Deg;UpdateCamera();}campGroundAt=0;Physics.SyncTransforms();}
        IEnumerator Shot(string name)
        {bool held=paused;paused=false;UpdateCamera();for(int i=0;i<16;i++)yield return null;yield return new WaitForEndOfFrame();var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());Destroy(image);paused=held;}
        IEnumerator WorkDone(string label)
        {Vitals.Restore();paused=false;double until=Time.unscaledTimeAsDouble+25;while(worldToolWork!=null&&Time.unscaledTimeAsDouble<until)yield return null;paused=true;Check(worldToolWork==null,"Timed player work finishes: "+label+" ("+inventoryNotice+")");}
        IEnumerator Recipe(string id,Possession p,PossessionKind expected)
        {
            RemoveDroppedBody(p.Id);SetCraftWorkArea(p);RefreshInventoryNearby(true);Vitals.Restore();paused=false;Check(StartPortableCraft(id,p.Id),"The ordinary recipe starts "+id+": "+inventoryNotice);
            double until=Time.unscaledTimeAsDouble+25;while(Inventory.Crafts.Any(j=>j.WorkpieceId==p.Id)&&Time.unscaledTimeAsDouble<until)yield return null;
            paused=true;Check(!Inventory.Crafts.Any(j=>j.WorkpieceId==p.Id)&&p.Kind==expected,"Actual timed recipe produces "+expected+": "+inventoryNotice);
        }
        void Skip(double seconds,string label)
        {
            Note("Explicit "+seconds.ToString("0")+" physical-second skip: "+label);
            PlayerRules.SolarDays+=seconds/86400;Camp.SimulatedSeconds+=seconds;campUpdateAt=0;paused=false;UpdateCamp();paused=true;
        }
        void FireChoice(CampObject c,Possession p,int action)
        {
            RefreshInventoryNearby(true);RefreshCampChoices(c,true);campChoiceIndex=campChoices.FindIndex(k=>k.Item==p&&k.Action==action);
            Check(campChoiceIndex>=0,"Ordinary fire controls offer "+(action==0?"heating ":"retrieving ")+p.Name);RememberCampChoice();QuickFireAction(c);
        }
        double AllCopper()=>Inventory.Items.Sum(p=>p.Copper?.CopperKg??0)+Camp.Objects.Sum(c=>c.OwnedMaterials().Sum(p=>p.Copper?.CopperKg??0)+(c.Copper==null?0:c.Copper.OreCopperKg+c.Copper.MetalKg+c.Copper.MoldCopperKg+c.Copper.LostCopperKg));
        double initialCopper=AllCopper();CampObject fire=null;
        try
        {
            Note("Finite fixtures: 3 kg 35%-Cu ore, 0.04 kg native copper, real clay/silicate stone/water, dedicated tools, 15 kg hearth fuel and 5 kg charcoal wood. No ready furnace, fired refractory gear, charcoal, casting or ledger values are supplied. Dry weather and long-process clock skips are explicit; cap60 is functional evidence, not FPS.");
            var dig=Stock(PossessionKind.DiggingStick,.5);var drill=Stock(PossessionKind.HandDrillSet,.4);var hammer=Stock(PossessionKind.SmallRock,.7);hammer.Variant=ToolStone.Encode(ToolStoneMaterial.FineBasalt,0);
            var reed=Stock(PossessionKind.ReedBundle,.15);var water=Stock(PossessionKind.Waterskin,.2);PaleolithicWater.Fill(water,new WaterQuality(LocalWaterKind.River,.01,0,0),.7);
            var ore=Stock(PossessionKind.CopperOre,3);var native=Stock(PossessionKind.CopperMetal,.04);initialCopper+=ore.Copper.CopperKg+native.Copper.CopperKg;
            double oreCu=ore.Copper.CopperKg,nativeCu=native.Copper.CopperKg;
            yield return Recipe(CopperCrafting.CrushOreRecipe,ore,PossessionKind.CrushedCopperOre);
            Check(Math.Abs(ore.Copper.CopperKg-oreCu)<1e-10&&Math.Abs(ore.MassKg-3)<1e-10&&ore.Copper.Crushed,"Crushing retains finite copper and gangue without creating metal");
            yield return Recipe(CopperCrafting.AwlRecipe,native,PossessionKind.CopperAwl);
            Check(Math.Abs(native.Copper.CopperKg-nativeCu)<1e-10&&native.Copper.Hardness>.45&&(PortableTechnology.Capabilities(native)&CraftCapability.Pierce)!=0,"Cold hammering produces a usable, work-hardened awl from the actual native copper");
            var temperA=Stock(PossessionKind.SmallRock,.6);temperA.Variant=ToolStone.Encode(ToolStoneMaterial.SilicifiedSandstone,0);
            yield return Recipe(CopperCrafting.TemperRecipe,temperA,PossessionKind.StoneTemper);
            var clayA=Stock(PossessionKind.RawClay,1.1);double waterBefore=water.WaterLitres;
            yield return Recipe(CopperCrafting.CrucibleRecipe,clayA,PossessionKind.UnfiredCrucible);
            Check(Inventory.Find(temperA.Id)==null&&Math.Abs(waterBefore-water.WaterLitres-.15)<1e-8,"The dedicated crucible consumes actual crushed temper and 150 ml water");
            var temperB=Stock(PossessionKind.SmallRock,.6);temperB.Variant=ToolStone.Encode(ToolStoneMaterial.SilicifiedSandstone,0);
            yield return Recipe(CopperCrafting.TemperRecipe,temperB,PossessionKind.StoneTemper);
            var clayB=Stock(PossessionKind.RawClay,.4);yield return Recipe(CopperCrafting.TuyereRecipe,clayB,PossessionKind.UnfiredTuyere);
            var mold=Stock(PossessionKind.LargeRock,3);mold.Variant=ToolStone.Encode(ToolStoneMaterial.Sandstone,0);mold.WidthM=Math.Max(.28,mold.WidthM);
            yield return Recipe(CopperCrafting.MoldRecipe,mold,PossessionKind.StoneCastingMold);
            foreach(var p in new[]{clayA,clayB,mold})CopperCrafting.CatchUpGear(p,PlayerRules.SolarDays,0,.45);
            Skip(172800,"dedicated clay gear and open stone mold dry before firing/pouring");
            foreach(var p in new[]{clayA,clayB,mold})CopperCrafting.CatchUpGear(p,PlayerRules.SolarDays,0,.45);
            Check(clayA.Dried&&clayB.Dried&&CopperCrafting.MoldReady(mold),"Actual process-clock drying readies green gear and the stone mold");
            TerrainHandoff.Coordinates(frame,Position,out double px,out double pz);double fx=px+1.8,fz=pz;
            Check(!walkingPatch.Sample(frame.Position(fx,fz)).Underwater&&Math.Abs(CampFloor(fx,fz)-CampFloor(px,pz))<.6,"The fixture hearth stands beside the player on dry ordinary terrain");
            fire=new CampObject{Kind=CampKind.Fire,Position=frame.Position(fx,fz),LastSimulatedSeconds=Camp.SimulatedSeconds};Camp.Objects.Add(fire);
            foreach(var kind in new[]{PossessionKind.TinderBundle,PossessionKind.KindlingBundle}){var p=Stock(kind,.2);AddCampMaterial(fire,p);}
            var fuel=Stock(PossessionKind.Branch,15);AddCampMaterial(fire,fuel);LightCamp(fire);Check(worldToolWork!=null,"Hand-drill ignition starts actual tool work");yield return WorkDone("igniting finite hearth fuel");
            Check(fire.Burning&&fire.FirePowerKw>=3,"The physically fueled hearth reaches the ordinary hot-pit firing power");
            FireChoice(fire,clayA,0);FireChoice(fire,clayB,0);FireChoice(fire,native,0);double hard=native.Copper.Hardness;
            Skip(9000,"real fueled pit firing and copper annealing");
            Check(CopperCrafting.CrucibleReady(clayA)&&CopperCrafting.NozzleReady(clayB)&&native.Copper.Hardness<hard*.1,"The actual fire matures refractory gear and softens existing metal without smelting ore");
            FireChoice(fire,clayA,1);FireChoice(fire,clayB,1);FireChoice(fire,native,1);
            Stock(PossessionKind.RawClay,3);var liningStone=Stock(PossessionKind.LargeRock,3);liningStone.Variant=ToolStone.Encode(ToolStoneMaterial.Sandstone,0);
            RefreshInventoryNearby(true);Check(CopperLineReason(fire).Length==0,"Finite clay, stone and a usable digging stick admit lining: "+CopperLineReason(fire));
            BeginCopperLining(fire);yield return WorkDone("lining the hearth");Check(fire.Copper?.Lined==true,"The lining action deposits real stone/clay into the workshop");
            var gearIds=new[]{clayA.Id,clayB.Id,mold.Id};InstallCopperGear(fire,clayA);InstallCopperGear(fire,clayB);InstallCopperGear(fire,mold);
            Check(gearIds.All(id=>Inventory.Find(id)==null&&fire.OwnedMaterials().Count(p=>p.Id==id)==1),"Installed refractory gear is owned once by camp and removed from inventory");
            CoverCopperCharge(fire);yield return WorkDone("banking the real clay cover");Check(fire.Copper.Covered&&fire.Copper.CharcoalCovered,"Actual cover stock supports reduction and covered charcoal making");
            var charcoalWood=Stock(PossessionKind.Branch,5);double woodKg=charcoalWood.MassKg;
            Check(CopperCharcoalReason(fire).Length==0,"Actual wood, cover, digging tool and live ignition admit a charcoal batch: "+CopperCharcoalReason(fire));
            BeginCopperCharcoal(fire);yield return WorkDone("banking the wood charcoal batch");
            Check(fire.Copper.CharcoalLit&&Inventory.Find(charcoalWood.Id)==null,"Starting the batch debits the actual five-kilogram wood stock once");
            Skip(40000,"finite six-hot-hour covered wood burn followed by cooling");
            Check(!fire.Copper.CharcoalLit&&fire.Copper.Charcoal.WoodKg<1e-8&&fire.Copper.Charcoal.TemperatureC<80&&Math.Abs(fire.Copper.Charcoal.CharcoalProducedKg-woodKg*.25)<1e-8,"The finite covered batch completes, cools and yields exactly one quarter of its real wood mass");
            var preCharcoal=new HashSet<string>(Inventory.Items.Select(p=>p.Id));TakeCopperCharcoal(fire);var charcoal=Inventory.Items.SingleOrDefault(p=>!preCharcoal.Contains(p.Id)&&p.Kind==PossessionKind.Charcoal);
            Check(charcoal!=null&&Math.Abs(charcoal.MassKg-woodKg*.25)<1e-8,"Collection transfers the actual cooled bulk charcoal to one portable stock");
            while(CopperAvailable().Any(p=>p.Kind==PossessionKind.CrushedCopperOre))LoadCopperStock(fire,PossessionKind.CrushedCopperOre);while(CopperAvailable().Any(p=>p.Kind==PossessionKind.Charcoal))LoadCopperStock(fire,PossessionKind.Charcoal);
            Check(Inventory.Find(ore.Id)==null&&Math.Abs(fire.Copper.ChargedCopperKg-oreCu)<1e-8&&Math.Abs(fire.Copper.CharcoalKg-woodKg*.25)<1e-8,"Loading debits actual crushed ore and finite charcoal while preserving ore grade");
            IgniteCopperCharge(fire);Check(fire.Copper.Burning&&CopperBlowReason(fire,CopperProduct.FlatAxe).Length==0,"Actual live hearth ignition, dry installed gear and a real reed admit blowing and pouring");
            BeginCopperBlowing(fire,CopperProduct.FlatAxe);Check(worldToolWork!=null&&worldToolWork.Tool==reed,"The combined action starts actual reed blowpipe work");yield return WorkDone("blowing the reducing charge and pouring a flat axe head");
            Check(fire.Copper.MoldCopperKg>=.25&&fire.Copper.MoldTemperatureC>=CopperWorking.MeltingC&&fire.Copper.OreCopperKg<oreCu&&fire.Copper.CharcoalBurnedKg>0,"Actual sustained air consumes charcoal, reduces ore and pours molten copper above 1084 C");
            Check(fire.Copper.AirUntilCampSeconds<=Camp.SimulatedSeconds&&copperCareCamp==null,"Completed player work stops air instead of saving an indefinite offscreen blast");
            var hot=PlayerRules.Copy();StorePlayer(hot);var hotLoaded=WorldJson.Read<PlaySession>(WorldJson.Write(hot));hotLoaded.Validate();var hotHearth=hotLoaded.Camp.Objects.Single(c=>c.Id==fire.Id);
            Check(Math.Abs(hotHearth.Copper.MoldCopperKg-fire.Copper.MoldCopperKg)<1e-10&&gearIds.All(id=>hotHearth.OwnedMaterials().Count(p=>p.Id==id)==1&&hotLoaded.Inventory.Find(id)==null),"Current-session save preserves real hot metal, thermal state and exclusive gear ownership");
            File.WriteAllText(Path.Combine(output,"copper-hot-session.json"),WorldJson.Write(hot));
            campUpdateAt=0;UpdateCamp();var visual=campVisuals[fire.Id].Root.transform.localPosition;Aim(visual+Vector3.up*.2f);
            Check(AimedCamp(out _)==fire,"The actual rendered workshop remains an ordinary aimable campfire");
            RefreshCampChoices(fire,true);campChoiceIndex=campChoices.FindIndex(k=>k.Action==5);Check(campChoiceIndex>=0,"Ordinary fire controls expose the manage workshop entry");RememberCampChoice();
            Check(TryCampInteract(float.MaxValue)&&campMenu==fire,"The ordinary aimed E path opens this exact workshop menu");yield return Shot("copper-workshop-menu");campMenu=null;CaptureMouse();
            landscapeReviewCamera=visual+new Vector3(2.5f,1.7f,3);landscapeReviewRotation=Quaternion.LookRotation(visual+Vector3.up*.3f-landscapeReviewCamera.Value,Vector3.up);yield return Shot("copper-workshop-hot");landscapeReviewCamera=null;
            double castKg=fire.Copper.MoldCopperKg;Skip(9000,"the saved charge and actual mold cool without continued air");
            var beforeCast=new HashSet<string>(Inventory.Items.Select(p=>p.Id));TakeCopperCasting(fire);var casting=Inventory.Items.SingleOrDefault(p=>!beforeCast.Contains(p.Id)&&p.Kind==PossessionKind.CopperAxeHead);
            Check(casting!=null&&Math.Abs(casting.MassKg-castKg)<1e-10&&Math.Abs(casting.Copper.CopperKg-castKg)<1e-10,"Cooled mold recovery creates one physical tool with the actual poured copper mass");
            int count=Inventory.Items.Count;TakeCopperCasting(fire);Check(Inventory.Items.Count==count,"The emptied mold cannot yield a duplicate casting");
            while(fire.Copper.MetalKg>=.00001){double previous=fire.Copper.MetalKg;TakeCopperMetal(fire);Check(fire.Copper.MetalKg<previous,"Cold residual metal recovery transfers actual remaining prills");}
            Check(Math.Abs(AllCopper()-initialCopper)<1e-7,"Inventory, remaining ore, actual products and oxidation losses close the original finite copper mass ledger");
            Stock(PossessionKind.WoodHandle,.3);Stock(PossessionKind.Cordage,.03);Stock(PossessionKind.StoneBlade,.08);
            yield return Recipe(CopperCrafting.AxeRecipe,casting,PossessionKind.CopperAxe);
            Check((PortableTechnology.Capabilities(casting)&CraftCapability.Chop)!=0&&ItemUseRules.Profile(casting).Primary==ItemPrimaryUse.Edge&&Math.Abs(casting.Copper.CopperKg-castKg)<1e-10,"The cast head and actual handle/binding make a functional copper axe without changing its copper mass");
            SetInventoryOpen(true);inventoryContext=new NearbyPossession{Item=casting};inventoryMenuAt=new Vector2(Screen.width*.62f,Screen.height*.18f);yield return Shot("copper-finished-axe");inventoryContext=null;SetInventoryOpen(false);
            var saved=PlayerRules.Copy();StorePlayer(saved);var loaded=WorldJson.Read<PlaySession>(WorldJson.Write(saved));loaded.Validate();var restored=loaded.Camp.Objects.Single(c=>c.Id==fire.Id);
            Check(loaded.Inventory.Find(casting.Id)?.Kind==PossessionKind.CopperAxe&&restored.Copper.MoldCopperKg==0&&Math.Abs(restored.Copper.RecoveredCopperKg-fire.Copper.RecoveredCopperKg)<1e-10&&restored.Copper.LastCampSeconds==fire.Copper.LastCampSeconds,"Full current-version save round-trip preserves finished tools, depleted mold, recovered ledger and process clock");
            File.WriteAllText(Path.Combine(output,"copper-session.json"),WorldJson.Write(saved));
            paused=true;
            var diskSave=System.Threading.Tasks.Task.Run(()=>new WorldLibrary(Path.GetFullPath(Path.Combine(output,"..","player-save-library"))).SaveNew("Copper workshop",sourceWorld,play:saved));
            while(!diskSave.IsCompleted)yield return null;var entry=diskSave.GetAwaiter().GetResult();
            var diskRead=System.Threading.Tasks.Task.Run(()=>WorldLibrary.ReadPlaySession(entry.SnapshotPath));while(!diskRead.IsCompleted)yield return null;
            var diskLoaded=diskRead.GetAwaiter().GetResult();diskLoaded.Validate();
            Check(diskLoaded.Inventory.Find(casting.Id)?.Copper?.CopperKg==casting.Copper.CopperKg&&diskLoaded.Camp.Objects.Single(c=>c.Id==fire.Id).Copper.RecoveredCopperKg==fire.Copper.RecoveredCopperKg,"The normal binary save-library path cold-reads the exact current materials, structures and local stock");

            var summary=new Dictionary<string,double>{{"InitialCopperKg",initialCopper},{"NativeCopperKg",nativeCu},{"OreCopperKg",oreCu},{"CastCopperKg",castKg},{"RemainingOreCopperKg",fire.Copper.OreCopperKg},{"LostCopperKg",fire.Copper.LostCopperKg},{"CharcoalWoodKg",woodKg},{"CharcoalProducedKg",fire.Copper.Charcoal.CharcoalProducedKg},{"CharcoalBurnedKg",fire.Copper.CharcoalBurnedKg},{"FinalCopperLedgerKg",AllCopper()}};
            File.WriteAllText(Path.Combine(output,"copper-material-ledger.json"),WorldJson.Write(summary));
        }
        finally{CancelWorldToolWork();if(fire!=null)StopCopperCare(fire);campMenu=null;inventoryContext=null;SetInventoryOpen(false);PlayerRules.Settings.ItemCraftingTimeMultiplier=oldMultiplier;PlayerRules.Mode=oldMode;TestWeatherOverride=oldWeather;ApplyPlayerMode();paused=oldPaused;landscapeReviewCamera=null;UpdateCamera();}
    }
}
