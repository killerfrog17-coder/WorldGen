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
    public IEnumerator CheckLaterWorkingFlow(string output,List<string> report)
    {
        void Check(bool ok,string text){if(!ok)throw new InvalidOperationException("LATER WORKING "+text);report.Add("PASS "+text);Debug.Log("LATER WORKING PASS "+text);}
        Directory.CreateDirectory(output);double deadline=Time.unscaledTimeAsDouble+120;
        while(!InitialViewReady&&Time.unscaledTimeAsDouble<deadline)yield return null;
        Check(InitialViewReady&&CenterReady,"Ordinary rendered terrain and interaction admission are ready");
        bool oldPaused=paused;var oldMode=Mode;double oldMultiplier=PlayerRules.Settings.ItemCraftingTimeMultiplier,oldDay=PlayerRules.Settings.RealMinutesPerDay;var oldWeather=TestWeatherOverride;
        InitializeInventory();SetInventoryOpen(false);humanCamera.Restore(0,false);landscapeReviewCamera=null;paused=true;PlayerRules.Mode=GameMode.Survival;ApplyPlayerMode();Vitals.Restore();motion.Flying=false;
        PlayerRules.Settings.ItemCraftingTimeMultiplier=.1;PlayerRules.Settings.RealMinutesPerDay=1;
        TestWeatherOverride=new WeatherFrame(22,.45,0,0,.1,0,1500,500,8000,1,1,2,0);nextWeatherAt=0;
        PlayerRules.SetLocalSolarHour(11,Math.Atan2(Position.Y,Position.X)*180/Math.PI);SetDaylight(LocalSolarHour,skyYear);
        CampObject fire=null;
        Possession Stock(PossessionKind kind,double mass)
        {
            var item=kind==PossessionKind.Branch?WoodCrafting.Branch(new ScatterInstance{Id=89443,Kind=ScatterKind.Branch,Position=Position,WidthM=2,HeightM=.06}):PortableTechnology.Item(kind)!=null?PortableTechnology.Create(kind,Position):HumanEquipment.Item(kind,89443,"later-review",Position);
            item.Id="later-review-"+Guid.NewGuid().ToString("N");item.NaturalId=0;double fraction=mass/item.MassKg;Foraging.Resize(item,mass);if(item.Copper!=null)item.Copper.CopperKg*=fraction;item.LaterMetal?.Scale(fraction);
            Inventory.Items.Add(item);SetCraftWorkArea(item,Inventory.Items.Count%8);RefreshInventoryNearby(true);return item;
        }
        IEnumerator Work(string label)
        {
            Vitals.Restore();paused=false;double until=Time.unscaledTimeAsDouble+25;
            while(worldToolWork!=null&&Time.unscaledTimeAsDouble<until)yield return null;
            paused=true;Check(worldToolWork==null,"Ordinary timed work finishes: "+label+" ("+inventoryNotice+")");
        }
        IEnumerator Recipe(string id,Possession item,PossessionKind expected)
        {
            RemoveDroppedBody(item.Id);SetCraftWorkArea(item);RefreshInventoryNearby(true);Vitals.Restore();paused=false;
            Check(StartPortableCraft(id,item.Id),"Contextual recipe starts "+id+": "+inventoryNotice);double until=Time.unscaledTimeAsDouble+25;
            while(Inventory.Crafts.Any(j=>j.WorkpieceId==item.Id)&&Time.unscaledTimeAsDouble<until)yield return null;
            paused=true;Check(item.Kind==expected&&!Inventory.Crafts.Any(j=>j.WorkpieceId==item.Id),"Actual recipe produces "+expected+": "+inventoryNotice);
        }
        void Skip(double seconds)
        {
            report.Add("FIXTURE explicit "+seconds+" physical-second cooling interval");PlayerRules.SolarDays+=seconds/86400;Camp.SimulatedSeconds+=seconds;
            campUpdateAt=clayUpdateAt=0;paused=false;UpdateCamp();UpdateClayDrying();paused=true;
        }
        IEnumerator Image(string name)
        {
            campUpdateAt=0;UpdateCamp();yield return null;var at=campVisuals[fire.Id].Root.transform.localPosition;
            // A close detached photograph avoids putting the viewer's own
            // first-person model between the camera and the actual workshop.
            landscapeReviewCamera=at+new Vector3(-1.5f,1.9f,0);landscapeReviewRotation=Quaternion.LookRotation(at+Vector3.up*.2f-landscapeReviewCamera.Value,Vector3.up);UpdateCamera();
            double needed=64+Vector3.Distance(landscapeReviewCamera.Value,at),until=Time.unscaledTimeAsDouble+90;
            bool Revealed()=>CenterReady&&(AllReady||terrainRevealRadius>=needed)&&StreamingFogDistance>=needed&&renderedStreamingFog>=needed&&landMaterial.GetFloat("_FogDistance")>=needed;
            while(!Revealed()&&Time.unscaledTimeAsDouble<until)yield return null;
            Check(Revealed(),"Ordinary resident terrain and loading-fog reveal cover the workshop photograph: "+name);
            var own=humanPlayer?.Root.GetComponentsInChildren<Renderer>(true)??Array.Empty<Renderer>();var enabled=own.Select(r=>r.enabled).ToArray();
            try{foreach(var r in own)if(r!=null)r.enabled=false;Capture(Path.Combine(output,name+".png"));}
            finally{for(int i=0;i<own.Length;i++)if(own[i]!=null)own[i].enabled=enabled[i];landscapeReviewCamera=null;UpdateCamera();}
        }
        try
        {
            TerrainHandoff.Coordinates(frame,Position,out double px,out double pz);bool dry=false;
            // The ordinary entry patch is deliberately tiny. This review's
            // wider site search must request its own bounded worker patch,
            // rather than sampling outside that indexed entry footprint.
            var surveyWork=System.Threading.Tasks.Task.Run(()=>terrain.Patch(frame.Position(px,pz),1200/HorizontalScale));
            while(!surveyWork.IsCompleted)yield return null;var survey=surveyWork.GetAwaiter().GetResult();
            int wet=0,steep=0,unready=0;double bestSlope=double.PositiveInfinity;
            double SurveyFloor(double x,double z){var point=frame.Position(x,z);return frame.SurfaceY(point,survey.Geometry(point).ElevationM);}
            for(int i=0;i<320&&!dry;i++)
            {
                double a=i*2.399963229728653,r=4+Math.Sqrt(i)*40,x=px+Math.Sin(a)*r,z=pz+Math.Cos(a)*r,floor=SurveyFloor(x,z);
                if(survey.Geometry(frame.Position(x,z)).Underwater||survey.Geometry(frame.Position(x+1.8,z)).Underwater){wet++;continue;}
                double slope=Math.Max(Math.Abs(SurveyFloor(x+1.8,z)-floor)/1.8,Math.Abs(SurveyFloor(x,z+1)-SurveyFloor(x,z-1))/2);bestSlope=Math.Min(bestSlope,slope);
                if(slope>.15){steep++;continue;}
                // Survey canonical terrain first. Distant resident meshes may
                // be deliberately coarse; do not mistake their interpolated
                // bank for the final local workshop surface.
                paused=false;motion.Place(x,z,floor);UpdateCamera();double readyUntil=Time.unscaledTimeAsDouble+45;
                while((!CenterReady||!double.IsFinite(VisibleGround(x+1.8,z,double.NaN,out int level))||level>0)&&Time.unscaledTimeAsDouble<readyUntil)yield return null;
                paused=true;floor=CampFloor(x,z);var water=SampleMotionWater(x,z);
                if(!CenterReady||Math.Abs(CampFloor(x+1.8,z)-floor)>.35||Math.Abs(CampFloor(x,z+1)-CampFloor(x,z-1))>.3||double.IsFinite(water.Surface)&&water.Surface>floor-.05){unready++;continue;}
                motion.Place(x,z,floor);PreparePlayerSolids();UpdateCamera();dry=true;
            }
            File.WriteAllText(Path.Combine(output,"workshop-site.txt"),"dry="+dry+" wet="+wet+" steep="+steep+" rejectedRendered="+unready+" bestCanonicalSlope="+bestSlope+" actual="+motion.X+","+motion.Z);
            Check(dry,"A dry bank supports the actual player workshop");
            report.Add("FIXTURE finite prepared crucible/nozzle/axe mold, live wood hearth, tool blanks and charcoal are supplied; earlier copper review owns their bootstrap. No bronze, reduced iron, forging heat or process progress is granted. One-minute solar day and0.1 craft multiplier accelerate real timed controls; no FPS measurement.");
            foreach(var item in Inventory.Items.Where(p=>p.Place==PossessionPlace.RightHand||p.Place==PossessionPlace.LeftHand).ToArray())MovePossession(item.Id,PossessionPlace.Ground);
            var dig=Stock(PossessionKind.DiggingStick,.5);var hammer=Stock(PossessionKind.SmallRock,.7);hammer.Variant=ToolStone.Encode(ToolStoneMaterial.FineBasalt,0);
            Stock(PossessionKind.StoneBlade,.08);var bellows=Stock(PossessionKind.LeatherBellows,1.5);var tongs=Stock(PossessionKind.TrimmedPole,.6);tongs.WoodSoundness=tongs.WoodStraightness=.9;Stock(PossessionKind.Cordage,.04);
            yield return Recipe("later-wooden-tongs",tongs,PossessionKind.WoodenTongs);
            var copper=Stock(PossessionKind.CopperMetal,.6);var tin=Stock(PossessionKind.TinOre,.2);double inputCu=copper.Copper.CopperKg,inputTin=tin.LaterMetal.TinKg;
            yield return Recipe("later-crush-tin",tin,PossessionKind.CrushedTinOre);
            Stock(PossessionKind.RawClay,3);var stone=Stock(PossessionKind.LargeRock,3);stone.Variant=ToolStone.Encode(ToolStoneMaterial.Sandstone,0);
            TerrainHandoff.Coordinates(frame,Position,out px,out pz);fire=new CampObject{Kind=CampKind.Fire,Position=frame.Position(px+1.8,pz),LastSimulatedSeconds=Camp.SimulatedSeconds,Burning=true,AshKg=.05};Camp.Objects.Add(fire);
            AddCampMaterial(fire,Stock(PossessionKind.Branch,15));RefreshInventoryNearby(true);
            Check(fire.FuelKg>14.9&&CopperLiveIgnition(fire),"The supplied live hearth actually owns its fifteen kilograms of real wood fuel");
            Check(CopperLineReason(fire).Length==0,"Actual clay, stone and tool admit lining: "+CopperLineReason(fire));BeginCopperLining(fire);yield return Work("lining");
            CoverCopperCharge(fire);yield return Work("banking the reducing cover");
            foreach(var kind in new[]{PossessionKind.FiredCrucible,PossessionKind.FiredTuyere,PossessionKind.StoneCastingMold}){var gear=Stock(kind,PortableTechnology.Item(kind).Mass);gear.Dried=true;InstallCopperGear(fire,gear);Check(CopperGear(fire,kind)==gear,"The supplied prepared "+kind+" is actually installed dry");}
            while(CopperAvailable().Any(p=>p.Kind==PossessionKind.CopperMetal))LoadCopperStock(fire,PossessionKind.CopperMetal);
            TransferLaterCopper(fire);TransferLaterCopper(fire);
            while(CopperAvailable().Any(p=>p.Kind==PossessionKind.CrushedTinOre))LoadCopperStock(fire,PossessionKind.CrushedTinOre);
            Stock(PossessionKind.Charcoal,3);while(CopperAvailable().Any(p=>p.Kind==PossessionKind.Charcoal))LoadCopperStock(fire,PossessionKind.Charcoal);
            Check(Math.Abs(fire.Copper.Later.CopperInputKg-inputCu)<1e-8&&Math.Abs(fire.Copper.Later.TinInputKg-inputTin)<1e-8&&Inventory.Find(copper.Id)==null&&Inventory.Find(tin.Id)==null,"Actual copper and contained tin transfer once from inventory into the finite charge");
            Check(fire.Copper.CharcoalKg>0&&CopperLiveIgnition(fire),"Finite charcoal and live hearth remain available for ignition: fuel="+fire.FuelKg+" burning="+fire.Burning+" charcoal="+fire.Copper.CharcoalKg);
            IgniteCopperCharge(fire);Check(fire.Copper.Burning,"Normal live-ember ignition lights the charcoal charge: "+inventoryNotice);
            for(int i=0;i<2;i++){BeginCopperBlowing(fire);Check(worldToolWork?.Tool==bellows,"Existing player controls use the actual bellows: "+inventoryNotice);yield return Work("tin reduction and alloy heating");}
            Check(fire.Copper.Later.TinKg>0&&fire.Copper.TemperatureC>=1084&&fire.Copper.CharcoalBurnedKg>0,"Finite charcoal and sustained air reduce tin and melt the actual copper-tin charge");
            var before=new HashSet<string>(Inventory.Items.Select(p=>p.Id));CastLaterMetal(fire,PossessionKind.BronzeAxeHead);var bronzeHead=Inventory.Items.SingleOrDefault(p=>!before.Contains(p.Id)&&p.Kind==PossessionKind.BronzeAxeHead);
            Check(bronzeHead!=null&&Math.Abs(bronzeHead.MassKg-bronzeHead.LaterMetal.CopperKg-bronzeHead.LaterMetal.TinKg)<1e-8,"Ordinary casting controls create a real bronze axe head from both finite elements");yield return Image("bronze-workshop-hot");
            LaterCrafting.Cool(bronzeHead,PlayerRules.SolarDays,22);Skip(40000);double cuRemaining=fire.Copper.Later.CopperKg+fire.Copper.Later.TinKg;
            before=new HashSet<string>(Inventory.Items.Select(p=>p.Id));TakeLaterMetal(fire,PossessionKind.BronzeMetal);var remnant=Inventory.Items.SingleOrDefault(p=>!before.Contains(p.Id)&&p.Kind==PossessionKind.BronzeMetal);
            Check(remnant!=null&&Math.Abs(remnant.MassKg-cuRemaining)<1e-8&&remnant.MassKg<.25,"Ordinary cooled recovery retains the small residual alloy");
            Check(LaterMetallurgy.EmptyResidue(fire.Copper)&&CopperWorking.EmptyResidue(fire.Copper)&&fire.Copper.ThermalMassKg<1e-8,"The recovered and cooled workshop can be emptied for a different actual charge");
            Stock(PossessionKind.WoodHandle,.3);Stock(PossessionKind.Cordage,.03);Stock(PossessionKind.Cordage,.03);yield return Recipe("later-haft-bronze",bronzeHead,PossessionKind.BronzeAxe);
            Check((PortableTechnology.Capabilities(bronzeHead)&CraftCapability.Chop)!=0&&ItemUseRules.Profile(bronzeHead).Weapon,"The actual cast head and handle make a usable bronze axe");
            var ironOre=Stock(PossessionKind.IronOre,6);double inputIron=ironOre.LaterMetal.IronKg;
            while(CopperAvailable().Any(p=>p.Kind==PossessionKind.IronOre))LoadCopperStock(fire,PossessionKind.IronOre);
            Stock(PossessionKind.Charcoal,4.5);while(CopperAvailable().Any(p=>p.Kind==PossessionKind.Charcoal))LoadCopperStock(fire,PossessionKind.Charcoal);IgniteCopperCharge(fire);
            for(int i=0;i<2;i++){BeginCopperBlowing(fire);yield return Work("solid bloomery reduction");}
            Check(fire.Copper.Later.IronKg>=1.35&&fire.Copper.TemperatureC>=1100&&fire.Copper.TemperatureC<1538&&Math.Abs(fire.Copper.Later.IronInputKg-inputIron)<1e-8,"The same workshop reduces real ore to sufficient solid iron below its melting point");
            before=new HashSet<string>(Inventory.Items.Select(p=>p.Id));Check(LaterForgeReason(fire,PossessionKind.IronBar).Length==0,"Actual hammer and wooden tongs admit hot consolidation: "+LaterForgeReason(fire,PossessionKind.IronBar));
            BeginCopperBlowing(fire,null,PossessionKind.IronBar);yield return Work("hot consolidation of the iron bar");var bar=Inventory.Items.SingleOrDefault(p=>!before.Contains(p.Id)&&p.Kind==PossessionKind.IronBar);
            Check(bar!=null&&bar.LaterMetal.TemperatureC>=700&&bar.LaterMetal.IronKg==bar.MassKg,"Timed hot smithing recovers actual consolidated iron stock");
            Stock(PossessionKind.Charcoal,3);while(CopperAvailable().Any(p=>p.Kind==PossessionKind.Charcoal)&&fire.Copper.CharcoalKg<4.99)LoadCopperStock(fire,PossessionKind.Charcoal);IgniteCopperCharge(fire);
            before=new HashSet<string>(Inventory.Items.Select(p=>p.Id));BeginCopperBlowing(fire,null,PossessionKind.IronAxeHead);yield return Work("hot forging of the iron axe head");var ironHead=Inventory.Items.SingleOrDefault(p=>!before.Contains(p.Id)&&p.Kind==PossessionKind.IronAxeHead);
            Check(ironHead!=null&&ironHead.LaterMetal.IronKg==ironHead.MassKg,"Actual hot work makes one finite forged iron axe head");yield return Image("iron-workshop-hot");
            LaterCrafting.Cool(ironHead,PlayerRules.SolarDays,22);Skip(40000);Stock(PossessionKind.WoodHandle,.3);Stock(PossessionKind.Cordage,.03);Stock(PossessionKind.Cordage,.03);yield return Recipe("later-haft-iron",ironHead,PossessionKind.IronAxe);
            Check((PortableTechnology.Capabilities(ironHead)&CraftCapability.Chop)!=0&&ItemUseRules.Profile(ironHead).Weapon,"The hot-forged head and actual handle make a usable iron axe");
            var saved=PlayerRules.Copy();StorePlayer(saved);var loaded=WorldJson.Read<PlaySession>(WorldJson.Write(saved));loaded.Validate();
            Check(loaded.Inventory.Find(bronzeHead.Id)?.LaterMetal?.TinKg==bronzeHead.LaterMetal.TinKg&&loaded.Inventory.Find(ironHead.Id)?.LaterMetal?.IronKg==ironHead.LaterMetal.IronKg&&loaded.Camp.Objects.Single(c=>c.Id==fire.Id).Copper.Later.IronRecoveredKg==fire.Copper.Later.IronRecoveredKg,"Current session save/load preserves actual tools and the depleted workshop element balances");
            // Compare two decoded current-format sessions. This preserves the
            // full wire contract without treating text-only numeric spelling
            // (for example signed zero in Unity rotations) as lost game data.
            string expectedCamp=WorldJson.Write(loaded.Camp),expectedStock=WorldJson.Write(loaded.Inventory);
            var saveWork=System.Threading.Tasks.Task.Run(()=>new WorldLibrary(Path.GetFullPath(Path.Combine(output,"save-library"))).SaveNew("Finite bronze and iron workshop",sourceWorld,play:saved));while(!saveWork.IsCompleted)yield return null;var entry=saveWork.GetAwaiter().GetResult();
            var coldWork=System.Threading.Tasks.Task.Run(()=>WorldLibrary.ReadPlaySession(entry.SnapshotPath));while(!coldWork.IsCompleted)yield return null;var cold=coldWork.GetAwaiter().GetResult();cold.Validate();
            File.WriteAllText(Path.Combine(output,"expected-camp.json"),expectedCamp);File.WriteAllText(Path.Combine(output,"expected-stock.json"),expectedStock);
            File.WriteAllText(Path.Combine(output,"cold-camp.json"),WorldJson.Write(cold.Camp));File.WriteAllText(Path.Combine(output,"cold-stock.json"),WorldJson.Write(cold.Inventory));
            Check(WorldJson.Write(cold.Camp)==expectedCamp&&WorldJson.Write(cold.Inventory)==expectedStock,"Normal world-library save cold-read retains the full decoded camp/inventory, finite alloy tools, remaining charge, fuel and element balances");
            File.WriteAllText(Path.Combine(output,"later-working-session.json"),WorldJson.Write(saved));File.WriteAllText(Path.Combine(output,"later-working-ledger.json"),WorldJson.Write(fire.Copper));
        }
        finally{CancelWorldToolWork();if(fire!=null)StopCopperCare(fire);campMenu=null;SetInventoryOpen(false);PlayerRules.Settings.ItemCraftingTimeMultiplier=oldMultiplier;PlayerRules.Settings.RealMinutesPerDay=oldDay;PlayerRules.Mode=oldMode;TestWeatherOverride=oldWeather;ApplyPlayerMode();paused=oldPaused;landscapeReviewCamera=null;UpdateCamera();}
    }
}
