using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using WorldGen.Core;
using WorldGen.Presentation;
using WorldGen.Serialization;

public sealed partial class LocalTerrainExplorer
{
    public IEnumerator CheckMesolithicWaterFlow(string output,List<string> report)
    {
        void Check(bool ok,string message){if(!ok)throw new InvalidOperationException("MESOLITHIC WATER "+message);report.Add("PASS "+message);Debug.Log("MESOLITHIC WATER PASS "+message);}
        IEnumerator Shot(string name)
        {bool held=paused;int bodyMask=humanReviewBodyMask;humanReviewBodyMask=0;paused=false;UpdateCamera();for(int i=0;i<12;i++)yield return null;yield return new WaitForEndOfFrame();var shot=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(output,name+".png"),shot.EncodeToPNG());Destroy(shot);humanReviewBodyMask=bodyMask;paused=held;}
        void Aim(Vector3 target)
        {for(int i=0;i<5;i++){UpdateHumans();UpdateCamera();var direction=(target-view.transform.localPosition).normalized;heading=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;pitch=-Mathf.Asin(direction.y)*Mathf.Rad2Deg;UpdateCamera();}}
        double originalCraftMultiplier=PlayerRules.Settings.ItemCraftingTimeMultiplier;
        InitializeInventory();Directory.CreateDirectory(output);Application.targetFrameRate=60;
        PlayerRules.Mode=GameMode.Creative;ApplyPlayerMode();humanCamera.Restore(0,false);PlayerRules.Settings.ItemCraftingTimeMultiplier=.002;WeatherControl.Set("clear");
        // Canonical CPU survey of the corrected world: real .792 m timber by
        // the wooded freshwater bank, source river45360. The historical .179N
        // fixture is open ocean in this world's geometry and is not reused.
        V bank=TerrainMapViewport.FromDegrees(-32.8396525921287,-7.859858733899748);Teleport(bank);paused=false;
        bool TimberReady()=>scatterChunks.Values.Any(c=>c.Roots!=null&&c.Source.Instances.Any(p=>p.Kind==ScatterKind.GeneratedTree&&p.WidthM*new TreeMorphology(p.Variant).TrunkRadius*2>=.65&&p.HeightM*new TreeMorphology(p.Variant).CrownBase*.85>=3&&HumanLocalLife.Angle(p.Position,bank)*frame.RadiusM<30));
        double until=Time.unscaledTimeAsDouble+90;while((!CenterReady||!TimberReady())&&Time.unscaledTimeAsDouble<until)yield return null;paused=true;
        Check(CenterReady,"Corrected-world freshwater fixture and nearby interactive vegetation load");
        var axe=PortableTechnology.Create(PossessionKind.StoneAxe,Position);Inventory.Items.Add(axe);SetCraftWorkArea(axe);
        var blade=PortableTechnology.Create(PossessionKind.StoneBlade,Position);Inventory.Items.Add(blade);SetCraftWorkArea(blade);
        var trees=scatterChunks.Values.Where(c=>c.Roots!=null).SelectMany(c=>c.Source.Instances).Where(t=>t.Kind==ScatterKind.GeneratedTree&&!CollectedRock(t)&&HumanLocalLife.Angle(t.Position,bank)*frame.RadiusM<300)
            .Where(t=>{var m=new TreeMorphology(t.Variant);return (m.Form==TreeGrowthForm.BroadCrown||m.Form==TreeGrowthForm.NeedleCrown)&&t.WidthM*m.TrunkRadius*2>=.65&&t.HeightM*m.CrownBase*.85>=3;}).OrderBy(t=>t.Id==1178676919019865UL?0:1).ThenBy(t=>HumanLocalLife.Angle(t.Position,bank)).Take(100).ToArray();
        bool found=false;ScatterInstance timber=default;double canoeHeading=0;
        var smallest=CampBlueprints.Create(CampDesign.DugoutCanoe,.65,3);
        foreach(var tree in trees)
        {
            TerrainHandoff.Coordinates(frame,tree.Position,out double tx,out double tz);
            for(int side=0;side<8&&!found;side++)
            {
                double a=((side+4)%8)*Math.PI/4,bx=tx+Math.Sin(a)*2.4,bz=tz+Math.Cos(a)*2.4;var sourceWater=SampleMotionWater(bx,bz);
                if(double.IsFinite(sourceWater.Surface)&&sourceWater.Surface>CampFloor(bx,bz)+.02)continue;
                // Preview only the natural bank: no inventory item or boat is
                // moved here to manufacture a usable timber-to-water route.
                double px=bx-Math.Sin(a)*.8,pz=bz-Math.Cos(a)*.8;
                // Hull orientation and the direction it slides are independent:
                // on a narrow bank the boat often needs to move partly sideways.
                for(int direction=0;direction<8&&!found;direction++)for(int toward=0;toward<16&&!found;toward++)for(int ring=1;ring<=4&&!found;ring++)
                {
                    double yaw=((direction+3)%8)*45,r=yaw*Math.PI/180,launchAngle=((toward+9)%16)*Math.PI/8,wx=px+Math.Sin(launchAngle)*ring*1.5,wz=pz+Math.Cos(launchAngle)*ring*1.5;var water=SampleMotionWater(wx,wz);
                    if(!double.IsFinite(water.Surface)||water.Surface-CampFloor(wx,wz)<.3||water.Surface-CampFloor(wx,wz)>1.2)continue;
                    if(!WatercraftSite(smallest,new Vector3((float)(wx-originX),(float)water.Surface,(float)(wz-originZ)),(float)yaw,out _))continue;
                    bool dry=true;double low=double.PositiveInfinity,high=double.NegativeInfinity;
                    foreach(double x in new[]{-.5,0,.5})foreach(double z in new[]{-.5,0,.5})
                    {double candidateX=px+Math.Cos(r)*x*.65+Math.Sin(r)*z*3,candidateZ=pz-Math.Sin(r)*x*.65+Math.Cos(r)*z*3,g=CampFloor(candidateX,candidateZ);var w=SampleMotionWater(candidateX,candidateZ);dry&=!double.IsFinite(w.Surface)||w.Surface-g<=.02;low=Math.Min(low,g);high=Math.Max(high,g);}
                    if(!dry||high-low>.25)continue;
                    motion.Place(bx,bz,CampFloor(bx,bz));PreparePlayerSolids();Aim(new Vector3((float)(tx-originX),(float)CampFloor(tx,tz)+1,(float)(tz-originZ)));
                    var preview=new CampObject{Kind=CampKind.Blueprint,Position=frame.Position(px,pz),Heading=yaw,Blueprint=smallest};
                    if(!DugoutPathSite(preview,wx,wz,true,out _))continue;
                    bool corridor=true;int steps=(int)Math.Ceiling(ring*1.5/.3);
                    for(int step=1;step<=steps;step++)
                    {
                        double t=step/(double)steps,x=px+(wx-px)*t,z=pz+(wz-pz)*t,delta=CampFloor(x,z)-CampFloor(px,pz);
                        if(delta>.15||!DugoutPathSite(preview,x,z,false,out _)){corridor=false;break;}
                    }
                    if(!corridor)continue;
                    if(DugoutLogReason(axe).Length!=0)continue;timber=tree;canoeHeading=yaw;found=true;
                }
            }
            if(found)break;
        }
        Check(found,"An actual mature timber tree has a gentle carving bank and shallow launch within six metres; suitable local timber candidates="+trees.Length);
        SetCraftWorkArea(axe);SetCraftWorkArea(blade);PlayerRules.Mode=GameMode.Survival;ApplyPlayerMode();Vitals.Restore();motion.Flying=false;
        CutHeavyLimb(axe);Check(worldToolWork!=null,"Actual axe work starts on a thick limb before felling the same source tree");
        paused=false;until=Time.unscaledTimeAsDouble+25;while(worldToolWork!=null&&Time.unscaledTimeAsDouble<until)yield return null;paused=true;
        var paddleWood=Inventory.Items.LastOrDefault(p=>p.Id.StartsWith("heavy-limb-",StringComparison.Ordinal));Check(paddleWood!=null,"Timed source-tree work produces a real broad paddle blank");
        SetCraftWorkArea(paddleWood);SetCraftWorkArea(axe);SetCraftWorkArea(blade);RefreshInventoryNearby(true);
        Check(StartPortableCraft("hew-paddle",paddleWood.Id),"The real limb, axe and blade enter ordinary paddle crafting");
        paused=false;until=Time.unscaledTimeAsDouble+30;while(Inventory.Crafts.Count>0&&Time.unscaledTimeAsDouble<until)yield return null;paused=true;
        Check(paddleWood.Kind==PossessionKind.Paddle,"Timed crafting yields the same physical blank as a usable paddle");
        TerrainHandoff.Coordinates(frame,timber.Position,out double treeX,out double treeZ);Aim(new Vector3((float)(treeX-originX),(float)CampFloor(treeX,treeZ)+1,(float)(treeZ-originZ)));
        SetCraftWorkArea(axe);CutDugoutLog(axe);Check(worldToolWork!=null,"Actual mature-tree felling and hewing begins with the ordinary axe action");
        paused=false;until=Time.unscaledTimeAsDouble+35;while(worldToolWork!=null&&Time.unscaledTimeAsDouble<until)yield return null;paused=true;
        var log=Inventory.Items.SingleOrDefault(p=>p.Id=="canoe-log-"+timber.Id.ToString("x16"));
        Check(log!=null&&log.Place==PossessionPlace.Ground&&log.MassKg>100&&log.WidthM>=.65&&log.HeightM>=3,"Actual work leaves substantial timber on the ground rather than in the player's pocket");
        Check(CollectedRock(timber)&&Inventory.CollectedNatural.Contains(timber.Id)&&!scatterSolids.ContainsKey(timber.Id),"The exact source tree is depleted and its collision is removed immediately");
        Check(log.NaturalId==timber.Id&&log.MaterialOrigins?.Count==1,"The ground log retains its source-tree identity and wood provenance");
        TerrainHandoff.Coordinates(frame,log.Position,out double lx,out double lz);var plan=CampBlueprints.Create(CampDesign.DugoutCanoe,.65,3);
        Check(WatercraftSite(plan,new Vector3((float)(lx-originX),(float)CampFloor(lx,lz),(float)(lz-originZ)),(float)canoeHeading,out var siteReason),"The acquired timber worksite admits a dry-bank canoe plan: "+siteReason);
        var canoe=new CampObject{Kind=CampKind.Blueprint,Position=log.Position,Heading=canoeHeading,Blueprint=plan,LastSimulatedSeconds=Camp.SimulatedSeconds};Camp.Objects.Add(canoe);
        until=Time.unscaledTimeAsDouble+45;paused=false;
        while(!CampBlueprints.Complete(plan)&&Time.unscaledTimeAsDouble<until){if(blueprintJob==null){RefreshInventoryNearby(true);BuildBlueprintPart(canoe);}yield return null;}paused=true;
        Check(CampBlueprints.Complete(plan)&&plan.Parts.Single().Materials.Single().Id==log.Id,"Survival construction hollows the actually harvested source log without replacing it");
        Check(canoe.MassKg<log.MassKg&&PrimitiveWatercraft.Seaworthy(canoe,WatercraftLoad),"Carving removes real wood waste and the finished hull supports rider load");
        campUpdateAt=0;UpdateCamp();Check(campVisuals.ContainsKey(canoe.Id),"The actual carved open hull has a native visual");
        foreach(var held in Inventory.Items.Where(p=>p.Place==PossessionPlace.LeftHand||p.Place==PossessionPlace.RightHand).ToArray())MovePossession(held.Id,PossessionPlace.Ground);
        Check(MovePossession(paddleWood.Id,PossessionPlace.RightHand),"The actual hewn paddle is held for launching and propulsion");
        string launchReason=DugoutLaunchReason(canoe);
        if(launchReason.Length>0)
        {
            TerrainHandoff.Coordinates(frame,canoe.Position,out double surveyX,out double surveyZ);TerrainMapViewport.Degrees(canoe.Position,out double surveyLat,out double surveyLon);var survey=new List<string>{"tree="+timber.Id+" verifiedCpuTreePresent="+trees.Any(t=>t.Id==1178676919019865UL)+" mass="+canoe.MassKg+" load="+WatercraftLoad+" yaw="+canoe.Heading+" at="+surveyLat+","+surveyLon+" ground="+CampFloor(surveyX,surveyZ),"ring,direction,rejection"};
            for(int ring=1;ring<=4;ring++)for(int direction=0;direction<16;direction++)
            {
                double angle=direction*Math.PI/8,dx=Math.Sin(angle)*ring*1.5,dz=Math.Cos(angle)*ring*1.5;string rejected="";
                if(DugoutPathSite(canoe,surveyX+dx,surveyZ+dz,true,out rejected))
                for(int step=1;step<=(int)Math.Ceiling(ring*1.5/.3);step++)
                {double t=step/(double)(int)Math.Ceiling(ring*1.5/.3),x=surveyX+dx*t,z=surveyZ+dz*t,delta=CampFloor(x,z)-CampFloor(surveyX,surveyZ);if(delta>.15){rejected="uphill bank height delta "+delta;break;}if(!DugoutPathSite(canoe,x,z,false,out rejected))break;}
                survey.Add(ring+","+direction+","+rejected);
                if(rejected.Contains("rocks"))survey.Add("contacts: "+string.Join(";",watercraftContacts.Where(c=>c!=null).Select(c=>c.name+" "+c.bounds).Distinct()));
            }
            File.WriteAllLines(Path.Combine(output,"actual-launch-survey.txt"),survey);landscapeReviewCamera=BlueprintOrigin(canoe)+new Vector3(4,3,4);landscapeReviewRotation=Quaternion.LookRotation(BlueprintOrigin(canoe)-landscapeReviewCamera.Value,Vector3.up);yield return Shot("blocked-canoe-bank");landscapeReviewCamera=null;
        }
        Check(launchReason.Length==0,"This actual carving bank has a fully verified launch corridor: "+launchReason);
        var ashore=canoe.Position;PlayerRules.Settings.ItemCraftingTimeMultiplier=.02;BeginDugoutLaunch(canoe);Check(worldToolWork!=null,"The held paddle starts ordinary timed lever-and-slide work");
        bool intermediate=false;paused=false;until=Time.unscaledTimeAsDouble+30;
        while(worldToolWork!=null&&Time.unscaledTimeAsDouble<until){intermediate|=HumanLocalLife.Angle(ashore,canoe.Position)*frame.RadiusM>.03&&worldToolWork.Done<worldToolWork.Required*.95;yield return null;}paused=true;
        Check(intermediate&&HumanLocalLife.Angle(ashore,canoe.Position)*frame.RadiusM>.5,"The same hull slides gradually along the bank rather than teleporting to water");
        TerrainHandoff.Coordinates(frame,canoe.Position,out double cx,out double cz);Check(DugoutPathSite(canoe,cx,cz,true,out _),"The launched full footprint supports the loaded hull in actual calm water");
        motion.Place(cx,cz,CampFloor(cx,cz));BoardWatercraft(canoe);Check(activeWatercraft==canoe,"Ordinary boarding uses the harvested, carved and launched canoe");
        var oldKeyboard=Keyboard.current;var keyboard=InputSystem.AddDevice<Keyboard>();var background=InputSystem.settings.backgroundBehavior;TestKeyboard(keyboard);InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        try
        {
            int clearHeading=-1;for(int h=0;h<24;h++){canoe.Heading=h*15;bool clear=true;for(int k=1;k<=5;k++){double a=canoe.Heading*Math.PI/180;clear&=WatercraftClear(canoe,cx+Math.Sin(a)*k*.4,cz+Math.Cos(a)*k*.4);}if(clear){clearHeading=h*15;break;}}
            Check(clearHeading>=0,"The launch connects to a short real navigable corridor");canoe.Heading=clearHeading;InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));paused=false;until=Time.unscaledTimeAsDouble+2;while(Time.unscaledTimeAsDouble<until)yield return null;InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;paused=true;
            Check(HumanLocalLife.Angle(frame.Position(cx,cz),canoe.Position)*frame.RadiusM>.5&&activeWatercraft==canoe,"Actual W input and the real held paddle propel this source hull");
        }
        finally{TestKeyboard(null);InputSystem.settings.backgroundBehavior=background;InputSystem.RemoveDevice(keyboard);oldKeyboard?.MakeCurrent();}
        var canoeOrigin=BlueprintOrigin(canoe);landscapeReviewCamera=canoeOrigin+new Vector3(3,2.4f,4);landscapeReviewRotation=Quaternion.LookRotation(canoeOrigin+Vector3.up*.2f-landscapeReviewCamera.Value,Vector3.up);
        yield return Shot("mesolithic-canoe-afloat");landscapeReviewCamera=null;LeaveWatercraft();PlayerRules.Settings.ItemCraftingTimeMultiplier=.002;
        var weirPlan=CampBlueprints.Create(CampDesign.FishWeir,2,1.5);bool shallow=false;double wxSite=0,wzSite=0;string weirReason="";
        for(int ring=0;ring<75&&!shallow;ring++)for(int i=0;i<16&&!shallow;i++)
        {double a=i*Math.PI/8,x=cx+Math.Sin(a)*ring*2,z=cz+Math.Cos(a)*ring*2;var water=SampleMotionWater(x,z);if(!double.IsFinite(water.Surface)||!MesolithicWaterworks.WeirWater(walkingPatch.Sample(frame.Position(x,z)).WaterKind,water.Surface-CampFloor(x,z)))continue;if(!WaterworksSite(weirPlan,new Vector3((float)(x-originX),(float)CampFloor(x,z),(float)(z-originZ)),0,out weirReason))continue;wxSite=x;wzSite=z;shallow=true;}
        Check(shallow,"The actual corrected fixture has a shallow freshwater footprint for a small weir: "+weirReason);
        motion.Place(wxSite-1,wzSite,CampFloor(wxSite-1,wzSite));var weir=new CampObject{Kind=CampKind.Blueprint,Position=frame.Position(wxSite,wzSite),Blueprint=weirPlan,LastSimulatedSeconds=Camp.SimulatedSeconds};Camp.Objects.Add(weir);
        // Finite raw construction supplies are controlled QA inputs. This does
        // not create catches or skip the ordinary survival supply/work path.
        foreach(var part in CampBlueprints.Components(weirPlan)){var raw=BlueprintCreativeMaterial(weirPlan,part);raw.Id="water-check-raw-"+Guid.NewGuid().ToString("N");Inventory.Items.Add(raw);SetCraftWorkArea(raw);}
        int foodsBefore=Inventory.Items.Count(Foraging.Food);paused=false;until=Time.unscaledTimeAsDouble+90;
        while(!CampBlueprints.Complete(weirPlan)&&Time.unscaledTimeAsDouble<until){if(blueprintJob==null){RefreshInventoryNearby(true);BuildBlueprintPart(weir);}yield return null;}paused=true;
        Check(CampBlueprints.Complete(weirPlan)&&weir.MassKg>5,"The real stakes, reeds and binding are consumed by ordinary timed survival construction");
        Check(Inventory.Items.Count(Foraging.Food)==foodsBefore,"An empty completed weir does not create free food");
        weirFish.TryGetValue(weir.Id,out var existingCatch);
        var profile=existingCatch?.Spawn.Profile??animalProfiles.FirstOrDefault(p=>p.medium=="water"&&p.freshwater&&p.slug.IndexOf("fish",StringComparison.OrdinalIgnoreCase)>=0)??animalProfiles.First(p=>p.slug=="coastal-forage-fish-guild");portableCoatWanted.Add(profile.slug);
        paused=false;until=Time.unscaledTimeAsDouble+40;while(!animalModels.ContainsKey(profile.slug)&&Time.unscaledTimeAsDouble<until)yield return null;paused=true;Check(animalModels.ContainsKey(profile.slug),"An actual fish model loads for the controlled wildlife encounter");
        var pocket=MesolithicWaterworks.CatchOffset(weirPlan);double fx=wxSite+pocket.X,fz=wzSite+pocket.Z;var wet=walkingPatch.Sample(frame.Position(fx,fz));
        var fish=existingCatch;
        if(fish==null||fish.Dead)
        {var controlled=new FaunaPrototypeSpawn{Id=++animalManualSequence,Profile=profile,Position=frame.Position(fx,fz),GroundM=wet.ElevationM,WaterM=wet.WaterSurfaceM,HeightM=-.1,Taxon=-1,Hash=7721};AddAnimal(controlled,animalModels[profile.slug],true);fish=animals[controlled.Id];fish.Fade=1;fish.Speed=fish.TargetSpeed=0;fish.NextDecision=fish.Life+1000;UpdateAnimal(fish,0);}
        var spawn=fish.Spawn;
        waterworksAt=0;paused=false;UpdateWaterworks();paused=true;
        Check(weirFish.TryGetValue(weir.Id,out var heldFish)&&heldFish==fish&&fish.FishingTethered&&!fish.Dead,"The completed real weir intercepts this existing actor inside its woven pocket");
        int population=animals.Count;LandWeirFish(weir);
        Check(fish.Dead&&fish.Ragdoll!=null&&!fish.FishingTethered&&animals.Count==population&&Wildlife.Individuals.Any(p=>p.Id==spawn.Id&&p.Health==0),"Retrieval lands and records the same whole fish without spawning replacement food or an extra animal");
        campUpdateAt=0;UpdateCamp();var weirOrigin=BlueprintOrigin(weir);landscapeReviewCamera=weirOrigin+new Vector3(3,2.5f,3);landscapeReviewRotation=Quaternion.LookRotation(weirOrigin+Vector3.up*.3f-landscapeReviewCamera.Value,Vector3.up);yield return Shot("mesolithic-fish-weir");landscapeReviewCamera=null;CaptureWildlife();var saved=new PlaySession();StorePlayer(saved);var restored=WorldJson.Read<PlaySession>(WorldJson.Write(saved));restored.Validate();
        Check(restored.Inventory.CollectedNatural.Contains(timber.Id)&&restored.Camp.Objects.Any(c=>c.Id==canoe.Id&&c.Blueprint.Parts.Single().Materials.Single().Id==log.Id)&&restored.Camp.Objects.Any(c=>c.Id==weir.Id)&&restored.Wildlife.Individuals.Any(p=>p.Id==spawn.Id&&p.Health==0),"Full session capture/reload retains timber depletion, original hull, constructed weir and exact caught fish");
        File.WriteAllLines(Path.Combine(output,"mesolithic-water-checks.txt"),report);PlayerRules.Settings.ItemCraftingTimeMultiplier=originalCraftMultiplier;paused=false;
    }
}
