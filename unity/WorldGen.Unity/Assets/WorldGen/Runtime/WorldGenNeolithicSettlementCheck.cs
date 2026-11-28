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
    public IEnumerator CheckNeolithicSettlementFlow(string output,List<string> report)
    {
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException("NEOLITHIC SETTLEMENT "+why);report.Add("PASS "+why);Debug.Log("NEOLITHIC SETTLEMENT PASS "+why);}
        void Note(string text){report.Add("FIXTURE "+text);Debug.Log("NEOLITHIC SETTLEMENT FIXTURE "+text);}
        Directory.CreateDirectory(output);Application.targetFrameRate=60;npcModel??=new NpcModelClient();npcModel.Config.Enabled=false;
        double until=Time.unscaledTimeAsDouble+120;while(!InitialViewReady&&Time.unscaledTimeAsDouble<until)yield return null;
        Check(InitialViewReady&&CenterReady,"Initial local terrain is ready");
        var previousKeyboard=Keyboard.current;var previousMouse=Mouse.current;var previousTestKeyboard=testKeyboard;bool mouseEnabled=previousMouse?.enabled==true;
        var keyboard=InputSystem.AddDevice<Keyboard>();var mouse=InputSystem.AddDevice<Mouse>();TestKeyboard(keyboard);keyboard.MakeCurrent();mouse.MakeCurrent();if(mouseEnabled)InputSystem.DisableDevice(previousMouse);
        var background=InputSystem.settings.backgroundBehavior;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        bool previousPaused=paused;var previousMode=Mode;var previousWeather=TestWeatherOverride;var previousCamera=landscapeReviewCamera;var previousRotation=landscapeReviewRotation;
        double previousMultiplier=PlayerRules.Settings.ItemCraftingTimeMultiplier,previousCompression=PlayerRules.Settings.CalendarDaysPerDay;
        var founders=new List<ulong>();
        void Aim(Vector3 target)
        {landscapeReviewCamera=null;for(int i=0;i<3;i++){UpdateHumans();UpdateCamera();var direction=(target-view.transform.localPosition).normalized;heading=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;pitch=-Mathf.Asin(direction.y)*Mathf.Rad2Deg;UpdateCamera();}Physics.SyncTransforms();inventoryNearbyAt=0;}
        IEnumerator E(bool shift=false)
        {InputSystem.QueueStateEvent(keyboard,shift?new KeyboardState(Key.E,Key.LeftShift):new KeyboardState(Key.E));yield return null;InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;}
        void HoldFounders()
        {foreach(ulong id in founders)if(animals.TryGetValue(id,out var a)&&!a.Dead){a.Speed=a.TargetSpeed=0;a.NextDecision=a.BehaviourAt=a.Life+1000;a.Fade=1;}}
        IEnumerator Shot(string name,Vector3 camera,Vector3 target)
        {
            bool held=paused;paused=false;landscapeReviewCamera=camera;landscapeReviewRotation=Quaternion.LookRotation(target-camera,Vector3.up);UpdateCamera();
            for(int i=0;i<18;i++){HoldFounders();yield return null;}yield return new WaitForEndOfFrame();var image=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());Destroy(image);paused=held;Debug.Log("NEOLITHIC SETTLEMENT IMAGE "+name);
        }
        Vector3 Local(V p)=>new Vector3((float)p.X,(float)p.Y,(float)p.Z);
        void Stand(Vector3 feet){motion.Place(feet.x+originX,feet.z+originZ,feet.y);motion.Flying=false;UpdateCamera();PreparePlayerSolids();}
        void EmptyHands()
        {
            foreach(var item in Inventory.Items.Where(p=>p.Place==PossessionPlace.RightHand||p.Place==PossessionPlace.LeftHand).ToArray())
            {MovePossession(item.Id,PossessionPlace.Ground);SetCraftWorkArea(item,4);}
        }
        CampObject Build(CampBlueprint plan,CampObject other=null)
        {
            bool found=false;Vector3 point=default;string last="";
            for(int i=0;i<160&&!found;i++)
            {
                double a=i*2.399963229728653,r=12+Math.Sqrt(i)*18,x=motion.X+Math.Sin(a)*r,z=motion.Z+Math.Cos(a)*r;
                if(other!=null&&HumanDistance(other.Position,frame.Position(x,z))<12)continue;
                point=new Vector3((float)(x-originX),(float)CampFloor(x,z),(float)(z-originZ));found=BlueprintSite(plan,point,0,out last);
            }
            Check(found,"An actual dry unobstructed site admits "+plan.Design+": "+last);
            var placed=new CampObject{Kind=CampKind.Blueprint,Position=frame.Position(point.x+originX,point.z+originZ),Blueprint=plan,LastSimulatedSeconds=Camp.SimulatedSeconds};Camp.Objects.Add(placed);
            int budget=CampBlueprints.Components(plan).Count*4+8;while(!CampBlueprints.Complete(plan)&&budget-->0)BuildBlueprintPart(placed);
            if(!CampBlueprints.Complete(plan))File.WriteAllText(Path.Combine(output,"settlement-build-status.txt"),"design="+plan.Design+" stage="+CampBlueprints.Stage(plan)+" notice="+inventoryNotice+"\n"+string.Join("\n",CampBlueprints.Components(plan).Where(p=>!CampBlueprints.Done(plan,p)).Select(p=>p.Key+" "+p.Name+" "+CampBlueprints.Requirement(p))));
            Check(CampBlueprints.Complete(plan),"Ordinary creative BuildBlueprintPart actions complete "+plan.Design);campUpdateAt=0;UpdateCamp();Physics.SyncTransforms();
            Check(campVisuals.TryGetValue(placed.Id,out var visual)&&visual.Root.GetComponent<MeshCollider>()!=null&&visual.Root.GetComponentsInChildren<MeshRenderer>().All(r=>(view.cullingMask&(1<<r.gameObject.layer))!=0),"Actual visible geometry and physical collider publish for "+plan.Design);return placed;
        }
        IEnumerator Climb(CampObject house,bool inside)
        {
            var route=NeolithicConstruction.LadderRoute(house.Blueprint,inside).Select(p=>BlueprintOrigin(house)+Quaternion.Euler(0,(float)house.Heading,0)*Local(p)).ToArray();
            Check(route.Length>=3,"The "+(inside?"interior hatch":"exterior")+" ladder has a usable actual route");
            Vector3 horizontal=route[1]-route[0];horizontal.y=0;if(horizontal.sqrMagnitude<.01f){horizontal=route[route.Length-1]-route[1];horizontal.y=0;}horizontal.Normalize();
            Stand(route[0]-horizontal*.45f);Aim(route[0]+Vector3.up*.85f);paused=false;
            Check(NeolithicLadderTarget(float.MaxValue,out var selected,out var aimed,out bool down)&&selected==house&&!down&&Vector3.Distance(aimed[0],route[0])<.05f,"Player aim exposes the actual "+(inside?"interior":"exterior")+" ladder ascent");
            yield return E();Check(NeolithicLadderBusy,"Actual E input starts the ladder movement");
            double deadline=Time.unscaledTimeAsDouble+18;while(NeolithicLadderBusy&&Time.unscaledTimeAsDouble<deadline)yield return null;
            Check(!NeolithicLadderBusy&&Vector3.Distance(PlayerFeet(),route[route.Length-1])<.3f,"Normal ladder updates carry the player onto the real roof");
            yield return Shot(inside?"03-hatch-roof-arrival":"02-exterior-roof-arrival",BlueprintOrigin(house)+new Vector3(5.4f,5.7f,5.8f),BlueprintOrigin(house)+Vector3.up*1.8f);
            Check(Math.Abs(PlayerFeet().y-route[route.Length-1].y)<.22,"The real roof continues supporting the player after ladder completion");
            landscapeReviewCamera=null;Aim(route[route.Length-1]+Vector3.up*.85f);
            Check(NeolithicLadderTarget(float.MaxValue,out selected,out aimed,out down)&&selected==house&&down&&Vector3.Distance(aimed[0],route[0])<.05f,"The same reachable ladder offers actual descent");
            yield return E();Check(NeolithicLadderBusy,"Actual E input starts the ladder descent");
            deadline=Time.unscaledTimeAsDouble+18;while(NeolithicLadderBusy&&Time.unscaledTimeAsDouble<deadline)yield return null;
            Check(!NeolithicLadderBusy&&Vector3.Distance(PlayerFeet(),route[0])<.3f,"Normal ladder updates return the player to the actual floor");paused=true;
        }
        try
        {
            InitializeInventory();SetInventoryOpen(false);debugOpen=false;humanCamera.Restore(0,false);landscapeReviewCamera=null;paused=true;
            WeatherControl.Set("clear");TestWeatherOverride=new WeatherFrame(22,.5,0,0,.1,0,1500,500,8000,1,1,2,0);nextWeatherAt=0;PlayerRules.SetLocalSolarHour(11,Math.Atan2(Position.Y,Position.X)*180/Math.PI);SetDaylight(LocalSolarHour,skyYear);
            PlayerRules.Settings.CalendarDaysPerDay=1;PlayerRules.Settings.ItemCraftingTimeMultiplier=.1;PlayerRules.Mode=GameMode.Creative;ApplyPlayerMode();
            Note("One mudbrick house and pen use ordinary creative construction actions with supplied materials. Two real command-admitted goats receive controlled initial positions inside the completed pen; sex/age/adult mass metadata is an explicit finite adult-pair fixture. Straw, a filled waterskin and knife are finite supplied test stock. Steady22C dry weather/day11 and ordinary calendar compression1 are controlled fixtures. No accelerated birth or unaided capture claim; capped60 functional review only.");
            var plan=CampBlueprints.Create(CampDesign.FreeformHouse,5,5,CampCover.Reed,layoutSeed:1371);plan.Footprint=BuildingFootprint.Rectangle(5,5);plan.Wall=CampWall.MudBrick;plan.FlatRoof=plan.RoofEntry=true;
            var house=Build(plan);var houseOrigin=BlueprintOrigin(house);
            Check(CampBlueprints.Components(plan).Where(p=>p.Kind==CampPartKind.Wall).SelectMany(p=>CampBlueprints.State(plan,p).Materials).Any(p=>p.Kind==PossessionKind.DriedMudBrick&&p.Dried),"The actual built walls contain dry mudbrick material");
            Check(NeolithicConstruction.TryHatch(plan,out var hatch),"The built flat roof has an admitted hatch");var hb=hatch.Bounds;
            Vector3 opening=houseOrigin+new Vector3((float)((hb.minX+hb.maxX)*.5),2.2f,(float)((hb.minZ+hb.maxZ)*.5));
            Vector3 roof=opening+Vector3.right*.9f;var collider=campVisuals[house.Id].Root.GetComponent<MeshCollider>();
            Check(!collider.Raycast(new Ray(transform.TransformPoint(opening+Vector3.up*.35f),-transform.up),out _,.7f)&&collider.Raycast(new Ray(transform.TransformPoint(roof+Vector3.up*.35f),-transform.up),out _,.7f),"Actual house collision leaves the hatch open while adjacent roof remains solid");
            yield return Shot("01-mudbrick-house",houseOrigin+new Vector3(8,3.6f,8),houseOrigin+Vector3.up*1.1f);
            PlayerRules.Mode=GameMode.Survival;ApplyPlayerMode();Vitals.Restore();motion.Flying=false;
            yield return Climb(house,false);yield return Climb(house,true);
            yield return Shot("04-mudbrick-interior",houseOrigin+new Vector3(1.1f,1.45f,1.25f),houseOrigin+new Vector3(-1.2f,.9f,-1.4f));
            PlayerRules.Mode=GameMode.Creative;ApplyPlayerMode();var pen=Build(CampBlueprints.Create(CampDesign.LivestockPen,6,5,CampCover.Reed,layoutSeed:1372),house);var penOrigin=BlueprintOrigin(pen);
            bool GateRay()
            {Physics.SyncTransforms();var c=campVisuals[pen.Id].Root.GetComponent<MeshCollider>();return c.Raycast(new Ray(transform.TransformPoint(penOrigin+new Vector3(0,.7f,3.5f)),transform.TransformDirection(Vector3.back)),out _,2);}
            Check(GateRay(),"The completed closed gate has actual solid geometry");pen.Blueprint.GateOpen=true;pen.Blueprint.Revision++;InvalidateCampVisual(pen);campUpdateAt=0;UpdateCamp();
            Check(!GateRay(),"Opening the gate removes the actual gate obstruction");yield return Shot("05-pen-gate-open",penOrigin+new Vector3(7,3.3f,8),penOrigin+Vector3.up*.6f);
            pen.Blueprint.GateOpen=false;pen.Blueprint.Revision++;InvalidateCampVisual(pen);campUpdateAt=0;UpdateCamp();Check(GateRay(),"Closing the same saved gate restores its physical barrier");
            PlayerRules.Mode=GameMode.Survival;ApplyPlayerMode();Vitals.Restore();Stand(penOrigin+new Vector3(0,0,.8f));EmptyHands();
            var old=new HashSet<ulong>(animals.Keys);paused=false;Check(ExecuteAnimalSpawnCommand("/spawn wild-goat 2").Success,"Two original goats enter through ordinary command admission");
            until=Time.unscaledTimeAsDouble+90;while(animals.Values.Count(a=>a.Manual&&!a.Dead&&a.Spawn.Profile.slug=="wild-goat"&&!old.Contains(a.Spawn.Id))<2&&Time.unscaledTimeAsDouble<until)yield return null;
            var goats=animals.Values.Where(a=>a.Manual&&!a.Dead&&a.Spawn.Profile.slug=="wild-goat"&&!old.Contains(a.Spawn.Id)).OrderBy(a=>a.Spawn.Id).Take(2).ToArray();Check(goats.Length==2,"Two actual approved goat skins and poses are resident");paused=true;
            for(int i=0;i<goats.Length;i++)
            {
                var goat=goats[i];founders.Add(goat.Spawn.Id);var at=penOrigin+new Vector3(i==0?-.8f:.8f,0,-.3f);
                goat.X=at.x+originX;goat.Z=at.z+originZ;goat.Planet=frame.Position(goat.X,goat.Z);goat.GroundY=CampFloor(goat.X,goat.Z);goat.TrackAnchor=default;HoldFounders();goat.CollisionFrame=-1;UpdateAnimal(goat,0);
                Stand(penOrigin+new Vector3(i==0?-.8f:.8f,0,1.2f));Aim(transform.InverseTransformPoint(goat.Renderer.bounds.center));paused=false;yield return E();paused=true;
                Check(ManagedLivestockId(goat.Spawn.Id),"Actual empty-hand E captures the physically enclosed original goat");
            }
            var herd=Livestock.Herds.Single(h=>h.PenId==pen.Id);Check(herd.Head==2&&founders.All(id=>herd.Stock.Any(s=>s.FirstId==id)),"The real pen holds exactly the two acquired source identities");
            for(int i=0;i<2;i++){var lot=herd.Stock.Single(s=>s.FirstId==founders[i]);lot.Sex=i==0?LivestockSex.Female:LivestockSex.Male;lot.BornCalendarDay=herd.LastCalendarDay-730;lot.BodyMassKg=lot.MatureMassKg=ManagedLivestock.Profile(herd.Species).AdultMassKg;lot.Snapshot.MaximumHealth=lot.Snapshot.Health=ItemUseRules.HealthForMass(lot.BodyMassKg);ApplyManagedBody(animals[founders[i]],lot.BodyMassKg,lot.Snapshot);}
            InvalidateManagedLivestock();var selectedGoat=animals[founders[0]];HoldFounders();Stand(penOrigin+new Vector3(-.8f,0,1.2f));
            var straw=PortableTechnology.Create(PossessionKind.Straw,Position);Foraging.Resize(straw,.5);Inventory.Items.Add(straw);SetCraftWorkArea(straw);Check(MovePossession(straw.Id,PossessionPlace.RightHand),"Finite straw can be held for the normal feeding action");Aim(transform.InverseTransformPoint(selectedGoat.Renderer.bounds.center));
            paused=false;yield return E();paused=true;Check(straw.MassKg<1e-8&&herd.FeedDryKg>0,"Actual E feeding debits the held straw and credits only its finite dry fodder");
            var vessel=PortableTechnology.Create(PossessionKind.Waterskin,Position);Inventory.Items.Add(vessel);SetCraftWorkArea(vessel);PaleolithicWater.Fill(vessel,new WaterQuality(LocalWaterKind.River,0,0,0),1.5);Check(MovePossession(vessel.Id,PossessionPlace.RightHand),"An actually filled vessel can be held beside the stock");
            HoldFounders();Aim(transform.InverseTransformPoint(selectedGoat.Renderer.bounds.center));paused=false;yield return E();paused=true;Check(vessel.WaterLitres<1e-8&&herd.WaterLitres>0,"Actual E watering removes the vessel's real contents");
            paused=false;until=Time.unscaledTimeAsDouble+8;
            while((herd.FeedDeficitDays>1e-8||herd.WaterDeficitDays>1e-8)&&Time.unscaledTimeAsDouble<until){HoldFounders();yield return null;}paused=true;
            Check(herd.FeedDryKg>0&&herd.WaterLitres>0&&herd.FeedDeficitDays<=1e-8&&herd.WaterDeficitDays<=1e-8,"Actual supplied care clears the brief initial deficits before breeding");
            EmptyHands();HoldFounders();Aim(transform.InverseTransformPoint(selectedGoat.Renderer.bounds.center));
            File.WriteAllText(Path.Combine(output,"breeding-before.json"),WorldJson.Write(herd));
            paused=false;yield return E(true);paused=true;
            Check(herd.Stock.Count(s=>s.Pregnant)==1&&herd.Head==2,"Actual Shift+E begins one eligible pregnancy without an immediate new animal: "+inventoryNotice);
            yield return Shot("06-fed-managed-goats",penOrigin+new Vector3(2.8f,5.8f,4.2f),penOrigin+Vector3.up*.45f);
            var packet=PlayerRules.Copy();StorePlayer(packet);var loaded=WorldJson.Read<PlaySession>(WorldJson.Write(packet));loaded.Validate();var savedHerd=loaded.Livestock.Herds.Single(h=>h.Id==herd.Id);
            Check(savedHerd.PenId==pen.Id&&savedHerd.Head==2&&savedHerd.Stock.Count(s=>s.Pregnant)==1&&founders.All(id=>savedHerd.Stock.Any(s=>s.FirstId==id)),"Full player copy, capture and JSON retain the actual pen, care, pregnancy and founder identities");
            foreach(ulong id in founders)RemoveAnimal(id);Check(herd.Head==2&&herd.Stock.All(s=>!s.Materialized),"Local retirement returns the same two animals to saved stock once");
            managedLivestockAt=0;UpdateManagedLivestock();paused=false;until=Time.unscaledTimeAsDouble+20;while(!founders.All(id=>animals.ContainsKey(id))&&Time.unscaledTimeAsDouble<until)yield return null;paused=true;
            Check(founders.All(id=>animals.ContainsKey(id)&&ManagedLivestockId(id))&&herd.Head==2&&!Wildlife.Individuals.Any(a=>founders.Contains(a.Id)&&!a.Dead),"Local scene re-admission restores the same IDs without duplicate managed or wild stock");
            Note("Retirement/re-admission is process-local; this is not a cold executable restart claim.");
            selectedGoat=animals[founders[0]];HoldFounders();var body=selectedGoat.Root.transform.localPosition;Stand(new Vector3(body.x,body.y,body.z+1.4f));
            var knife=HumanEquipment.Item(PossessionKind.HaftedKnife,913,"settlement-review-knife",Position);Inventory.Items.Add(knife);SetCraftWorkArea(knife);Check(MovePossession(knife.Id,PossessionPlace.RightHand),"The finite cutting tool is held normally");Aim(transform.InverseTransformPoint(selectedGoat.Renderer.bounds.center));
            paused=false;yield return E();Check(worldToolWork!=null,"Actual E begins timed slaughter work with the held tool");until=Time.unscaledTimeAsDouble+20;
            while(worldToolWork!=null&&Time.unscaledTimeAsDouble<until){HoldFounders();yield return null;}Check(selectedGoat.Dead&&selectedGoat.Ragdoll!=null&&herd.Head==1&&!ManagedLivestockId(selectedGoat.Spawn.Id),"Timed work kills the actual selected goat through the normal health/ragdoll path and debits stock");
            until=Time.unscaledTimeAsDouble+3.2;while(Time.unscaledTimeAsDouble<until)yield return null;paused=true;landscapeReviewCamera=null;
            // The ragdoll's expanded renderer bounds need not centre on skin.
            // Approach its actual settled posed surface, then let the normal E
            // dispatch perform the interaction. Never move the corpse itself.
            selectedGoat.CollisionFrame=-1;var corpseSurface=AnimalSurface(selectedGoat);var corpseVertices=PosedAnimal(selectedGoat);
            Vector3 bodyCentre=Vector3.zero;int bodyPoints=0;
            for(int i=0;i<corpseVertices.Length;i++)if(corpseSurface.Visible(i,selectedGoat.Parts)){bodyCentre+=corpseVertices[i];bodyPoints++;}
            Check(bodyPoints>0,"The settled actual corpse has visible posed skin vertices");bodyCentre/=bodyPoints;
            var corpseFocus=transform.InverseTransformPoint(bodyCentre);var approachLog=new List<string>{"source="+selectedGoat.Spawn.Id+" skin centroid="+corpseFocus+" renderer centre="+transform.InverseTransformPoint(selectedGoat.Renderer.bounds.center)+" root="+selectedGoat.Root.transform.localPosition};
            bool carcassAimed=false;
            for(int side=0;side<8&&!carcassAimed;side++)
            {
                float a=side*Mathf.PI/4;var feet=corpseFocus+new Vector3(Mathf.Sin(a)*1.25f,0,Mathf.Cos(a)*1.25f);
                double x=feet.x+originX,z=feet.z+originZ;var at=frame.Position(x,z);feet.y=(float)CampFloor(x,z);
                if(walkingPatch.Sample(at).Underwater||!ManagedPenContains(herd,at)||Math.Abs(feet.y-CampFloor(corpseFocus.x+originX,corpseFocus.z+originZ))>.45)continue;
                if(Physics.CheckCapsule(transform.TransformPoint(feet+Vector3.up*.3f),transform.TransformPoint(feet+Vector3.up*1.4f),.22f,1<<ScatterSolidLayer,QueryTriggerInteraction.Ignore))continue;
                Stand(feet);
                for(int sample=0;sample<17&&!carcassAimed;sample++)
                {
                    Vector3 point=bodyCentre;
                    if(sample>0)
                    {
                        int tri=((sample-1)*corpseSurface.Triangles.Length/16)/3*3;
                        int ia=corpseSurface.Triangles[tri],ib=corpseSurface.Triangles[tri+1],ic=corpseSurface.Triangles[tri+2];
                        if(!corpseSurface.Visible(ia,selectedGoat.Parts))continue;point=(corpseVertices[ia]+corpseVertices[ib]+corpseVertices[ic])/3;
                    }
                    Aim(transform.InverseTransformPoint(point));var hit=AimedCorpse(out float corpseDistance);var campHit=AimedCamp(out float campDistance);var liveHit=AimedManagedLivestock(3.5f,out float liveDistance);var loose=AimedPossession();
                    float looseDistance=loose!=null&&loose.Bounds.IntersectRay(new Ray(view.transform.localPosition,view.transform.forward),out float ld)?ld:float.MaxValue;
                    var nature=AimedNature(out float natureDistance);
                    approachLog.Add("side="+side+" sample="+sample+" feet="+feet+" eye="+view.transform.localPosition+" target="+transform.InverseTransformPoint(point)+" corpseHit="+(hit?.Spawn.Id.ToString()??"none")+" corpseDistance="+corpseDistance+" reach="+CorpseReach(selectedGoat)+" camp="+(campHit?.Id??"none")+" campDistance="+campDistance+" live="+(liveHit?.Spawn.Id.ToString()??"none")+" liveDistance="+liveDistance+" loose="+(loose?.Item.Id??"none")+" natureDistance="+natureDistance);
                    carcassAimed=hit==selectedGoat&&campHit==null&&liveHit==null&&corpseDistance<looseDistance&&(nature==null||corpseDistance<natureDistance);
                }
            }
            File.WriteAllLines(Path.Combine(output,"carcass-approach.txt"),approachLog);
            Check(carcassAimed,"The actual settled carcass is reachable and skin-ray targeted without a nearer loose item, live goat or camp interaction");
            paused=false;yield return E();paused=true;
            File.AppendAllText(Path.Combine(output,"carcass-approach.txt"),"\nE corpseMenu="+(corpseMenu?.Spawn.Id.ToString()??"none")+" campMenu="+(campMenu?.Id??"none")+" inventory="+inventoryOpen+" notice="+inventoryNotice);
            Check(corpseMenu==selectedGoat&&Inventory.Items.Any(p=>p.Place==PossessionPlace.Corpse&&p.CorpseOwner==selectedGoat.Spawn.Id),"Actual carcass interaction exposes normal same-ID meat/hide/bone contents");
            int contents=Inventory.Items.Count(p=>p.CorpseOwner==selectedGoat.Spawn.Id);EnsureAnimalLoot(selectedGoat);Check(Inventory.Items.Count(p=>p.CorpseOwner==selectedGoat.Spawn.Id)==contents&&Inventory.Items.Where(p=>p.CorpseOwner==selectedGoat.Spawn.Id).Sum(p=>p.MassKg)<selectedGoat.MassKg,"The ordinary corpse ledger prevents duplicated loot and limits output to real animal mass");
            SetInventoryOpen(false);corpseMenu=null;yield return Shot("07-slaughtered-goat",corpseFocus+new Vector3(.8f,2.7f,1.1f),corpseFocus);
            packet=PlayerRules.Copy();StorePlayer(packet);loaded=WorldJson.Read<PlaySession>(WorldJson.Write(packet));loaded.Validate();
            Check(loaded.Livestock.Herds.Single(h=>h.Id==herd.Id).Head==1&&loaded.Wildlife.Individuals.Single(a=>a.Id==selectedGoat.Spawn.Id).Dead&&loaded.Livestock.AcquiredFounders.Contains(selectedGoat.Spawn.Id),"Full current-version save keeps one survivor and the original slaughtered founder's corpse without regeneration");
            File.WriteAllText(Path.Combine(output,"settlement-session.json"),WorldJson.Write(packet));
            paused=true;
            var diskSave=System.Threading.Tasks.Task.Run(()=>new WorldLibrary(Path.GetFullPath(Path.Combine(output,"..","player-save-library"))).SaveNew("Neolithic house and stock",sourceWorld,play:packet));
            while(!diskSave.IsCompleted)yield return null;var entry=diskSave.GetAwaiter().GetResult();
            var diskRead=System.Threading.Tasks.Task.Run(()=>WorldLibrary.ReadPlaySession(entry.SnapshotPath));while(!diskRead.IsCompleted)yield return null;
            var diskLoaded=diskRead.GetAwaiter().GetResult();diskLoaded.Validate();
            Check(diskLoaded.Livestock.Herds.Single(h=>h.Id==herd.Id).Head==1&&diskLoaded.Camp.Objects.Single(c=>c.Id==house.Id).Blueprint.RoofEntry&&diskLoaded.Wildlife.Individuals.Single(a=>a.Id==selectedGoat.Spawn.Id).Dead,"The normal binary save-library path cold-reads the exact current materials, structures and local stock");

        }
        finally
        {
            CancelWorldToolWork();neolithicLadderPath=null;neolithicLadder=null;corpseMenu=null;campMenu=null;SetInventoryOpen(false);foreach(ulong id in founders)if(animals.TryGetValue(id,out var a))a.BehaviourAt=0;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());TestKeyboard(previousTestKeyboard);InputSystem.RemoveDevice(keyboard);InputSystem.RemoveDevice(mouse);if(mouseEnabled)InputSystem.EnableDevice(previousMouse);if(previousMouse!=null)previousMouse.MakeCurrent();if(previousKeyboard!=null)previousKeyboard.MakeCurrent();InputSystem.settings.backgroundBehavior=background;
            TestWeatherOverride=previousWeather;nextWeatherAt=0;PlayerRules.Settings.ItemCraftingTimeMultiplier=previousMultiplier;PlayerRules.Settings.CalendarDaysPerDay=previousCompression;PlayerRules.Mode=previousMode;ApplyPlayerMode();paused=previousPaused;landscapeReviewCamera=previousCamera;landscapeReviewRotation=previousRotation;UpdateCamera();
        }
    }
}
