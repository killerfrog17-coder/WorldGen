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
    public IEnumerator CheckCaveFlow(string output,List<string> report)
    {
        void Check(bool ok,string message){if(!ok)throw new InvalidOperationException("CAVE "+message);report.Add("PASS "+message);Debug.Log("CAVE PASS "+message);}
        Application.targetFrameRate=60;Directory.CreateDirectory(output);
        npcModel??=new NpcModelClient();npcModel.Config.Enabled=false;
        TerrainMapViewport.Degrees(Position,out double fixtureLat,out double fixtureLon);Debug.Log("CAVE FIXTURE seed="+sourceWorld.Recipe.Seed+" scale="+HorizontalScale+" modelScale="+terrain.HorizontalScale+" radius="+frame.RadiusM+" lat="+fixtureLat+" lon="+fixtureLon);
        double until=Time.unscaledTimeAsDouble+120;
        while((!InitialViewReady||!caveResidents.Values.Any(c=>c.Published))&&Time.unscaledTimeAsDouble<until)yield return null;
        Check(InitialViewReady,"Initial terrain and the requested underground restore are ready");
        File.WriteAllText(Path.Combine(output,"cave-fixture.txt"),"seed="+sourceWorld.Recipe.Seed+" scale="+HorizontalScale+" modelScale="+terrain.HorizontalScale+" radius="+frame.RadiusM+" lat="+fixtureLat+" lon="+fixtureLon+"\n"+CaveDebug+" survey="+caveSurvey?.Status+"\nids="+string.Join(",",caveDescriptors.Keys));
        var resident=caveResidents.Values.FirstOrDefault(c=>c.Published&&c.Source.Id==13834853544933457664UL)??caveResidents.Values.FirstOrDefault(c=>c.Published);
        Check(resident!=null,"A naturally admitted limestone cave has an actual published shell");var cave=resident.Source;
        Check(resident.Root.activeSelf&&resident.Root.GetComponentsInChildren<MeshCollider>().Length==cave.Sections.Length&&Shader.GetGlobalInt("_WorldGenCaveCutCount")>0,"Rock, physical shell and the three-dimensional terrain mouth publish together");
        Check(resident.Root.GetComponentsInChildren<MeshRenderer>().All(r=>(view.cullingMask&(1<<r.gameObject.layer))!=0),"Every physical passage also belongs to the gameplay camera's visible layers");
        var previousKeyboard=Keyboard.current;var previousMouse=Mouse.current;bool mouseWasEnabled=previousMouse?.enabled==true;
        var keyboard=InputSystem.AddDevice<Keyboard>();var mouse=InputSystem.AddDevice<Mouse>();TestKeyboard(keyboard);keyboard.MakeCurrent();mouse.MakeCurrent();
        if(mouseWasEnabled)InputSystem.DisableDevice(previousMouse);
        var background=InputSystem.settings.backgroundBehavior;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        bool resuming=Environment.GetCommandLineArgs().Contains("--worldgen-cave-resume");
        bool previousPaused=paused;SetInventoryOpen(false);humanCamera.Restore(0,false);WeatherControl.Set("clear");if(!resuming)PlayerRules.SetLocalSolarHour(11,Math.Atan2(Position.Y,Position.X)*180/Math.PI);SetDaylight(LocalSolarHour,skyYear);debugOpen=false;
        IEnumerator Shot(string name)
        {bool held=paused;paused=false;UpdateCamera();for(int i=0;i<18;i++)yield return null;yield return new WaitForEndOfFrame();var shot=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(output,name+".png"),shot.EncodeToPNG());Destroy(shot);paused=held;}
        Vector3 Point(V p,double elevation){TerrainHandoff.Coordinates(frame,p,out double x,out double z);return new Vector3((float)(x-originX),(float)frame.SurfaceY(p,elevation),(float)(z-originZ));}
        IEnumerator Walk(V destination,string label)
        {
            TerrainHandoff.Coordinates(frame,destination,out double x,out double z);double deadline=Time.unscaledTimeAsDouble+35;paused=false;landscapeReviewCamera=null;pitch=0;
            while(Math.Sqrt((motion.X-x)*(motion.X-x)+(motion.Z-z)*(motion.Z-z))>.28&&Time.unscaledTimeAsDouble<deadline)
            {heading=(float)(Math.Atan2(x-motion.X,z-motion.Z)*180/Math.PI);InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));yield return null;}
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;yield return null;
            Check(Math.Sqrt((motion.X-x)*(motion.X-x)+(motion.Z-z)*(motion.Z-z))<.55,"Ordinary W movement traverses "+label);
        }
        try
        {
            if(resuming)
            {
                Check(activeCaveId==cave.Id&&Math.Abs(motion.Y-frame.SurfaceY(Position,playState.CaveEyeElevationM))<.12,"A fresh scene restores the saved underground eye height without raising the player to the roof");
                Check(PortableFire.Burning(Inventory.Find("cave-review-torch"))&&Camp.Objects.Any(c=>c.CaveSystemId==cave.Id&&c.Kind==CampKind.Fire&&c.Burning),"A fresh scene preserves the actual torch, hearth and saved clock without an artificial time jump");
                yield return Shot("cave-resumed");
            }
            else
            {
                paused=true;var mouth=Point(cave.Entrance,cave.EntranceFloorM);var forward=(Point(cave.Sections[0].End,cave.EntranceFloorM)-mouth).normalized;
                landscapeReviewCamera=mouth-forward*10+Vector3.up*2.4f;landscapeReviewRotation=Quaternion.LookRotation(mouth+Vector3.up*1.3f-landscapeReviewCamera.Value,Vector3.up);yield return Shot("cave-mouth");
                PlayerRules.Mode=GameMode.Survival;ApplyPlayerMode();Vitals.Restore();motion.Flying=false;
                TerrainHandoff.Coordinates(frame,cave.Entrance,out double startX,out double startZ);motion.Place(startX,startZ,frame.SurfaceY(cave.Entrance,cave.EntranceFloorM));landscapeReviewCamera=null;UpdateCaves();
                Check(!motion.NoClip&&activeCaveId==cave.Id,"The survival player enters the natural mouth using physical collision");
                foreach(var section in cave.Sections)
                {
                    foreach(double t in section.Room?new[]{.2,.5}:new[]{.2,.45,.7,.95})yield return Walk(section.Center(t),"passage "+section.Id+" at "+t);
                }
                Check(activeCaveId==cave.Id&&HeightAboveGround< -3,"The player remains underground beneath the actual surface");
                Check(TryCaveFloor(motion.X,motion.Z,motion.Y-TerrainMotion.EyeHeightM,out var floor,out _,out _)&&Math.Abs(motion.Y-TerrainMotion.EyeHeightM-floor)<.12,"Physical movement agrees with the shared cave floor");
                paused=true;yield return Shot("cave-unlit");
                foreach(var held in Inventory.Items.Where(p=>p.Place==PossessionPlace.LeftHand||p.Place==PossessionPlace.RightHand).ToArray())MovePossession(held.Id,PossessionPlace.Ground);
                var torch=PortableTechnology.Create(PossessionKind.Torch,Position);torch.Id="cave-review-torch";PortableFire.Initialise(torch);SetCraftWorkArea(torch);Inventory.Items.Add(torch);ClaimPlayerItem(torch);
                Check(MovePossession(torch.Id,PossessionPlace.LeftHand),"A finite controlled torch fixture can be held in the cave");
                Check(PortableFire.Light(torch,true,PlayerRules.SolarDays),"The ordinary portable-fire state lights the held torch");
                paused=false;yield return Shot("cave-torch");Check(PortableFire.Burning(torch),"The actual torch remains alight underground");
                var heldProps=new MaterialPropertyBlock();var heldRock=inventoryVisuals[torch.Id].GetComponentsInChildren<Renderer>().First(r=>r.sharedMaterial.HasProperty(CaveSkyId));heldRock.GetPropertyBlock(heldProps);
                Check(heldProps.GetFloat(CaveSkyId)<.001f,"Held equipment loses outdoor daylight deep inside the cave");
                Check(MovePossession(torch.Id,PossessionPlace.Ground),"The actual torch can be dropped onto the cave floor");
                for(int i=0;i<45;i++)yield return null;
                Check(torch.CaveSystemId==cave.Id&&torch.GroundOffsetM<.4&&MovePossession(torch.Id,PossessionPlace.LeftHand),"A physical dropped torch stays underground and can be picked up again");
                float passageHeading=heading;CampObject bed=null,hearth=null;
                foreach(var kind in new[]{CampKind.Bedding,CampKind.Fire})
                {
                    var bundle=PortableTechnology.Create(PossessionKind.DryGrass,Position);bundle.Id="cave-review-"+kind;SetCraftWorkArea(bundle);Inventory.Items.Add(bundle);ClaimPlayerItem(bundle);
                    heading=passageHeading+(kind==CampKind.Bedding?90:-90);pitch=57;UpdateCamera();yield return null;
                    BeginCampPlacement(bundle,kind);UpdateCampPlacement();Check(campPlaceValid,"Ordinary "+kind+" placement accepts the chamber floor: "+campPlaceReason);ConfirmCampPlacement();
                    var placed=Camp.Objects.LastOrDefault(c=>c.Materials.Any(p=>p.Id==bundle.Id));
                    Check(placed!=null&&placed.CaveSystemId==cave.Id&&Inventory.Find(bundle.Id)==null,"Placed "+kind+" consumes its material and retains its underground floor");
                    if(kind==CampKind.Bedding)bed=placed;else hearth=placed;
                }
                var kindling=PortableTechnology.Create(PossessionKind.KindlingBundle,Position);SetCraftWorkArea(kindling);Inventory.Items.Add(kindling);ClaimPlayerItem(kindling);AddCampMaterial(hearth,kindling);
                Check(PortableFire.Ignite(hearth,torch)&&hearth.Burning,"Finite kindling and carried flame light an actual cave hearth");
                pitch=35;UpdateCamera();campUpdateAt=0;UpdateCamp();yield return Shot("cave-camp");
                var saved=PlayerRules.Copy();StorePlayer(saved);var loaded=WorldJson.Read<PlaySession>(WorldJson.Write(saved));loaded.Validate();
                Check(loaded.CaveSystemId==cave.Id&&Math.Abs(loaded.CaveEyeElevationM-saved.CaveEyeElevationM)<1e-9&&loaded.Inventory.Find(torch.Id)!=null,"Current session round-trip preserves cave identity, absolute eye height and actual held torch");
                Check(loaded.Camp.Objects.Any(c=>c.Id==bed.Id&&c.CaveSystemId==cave.Id)&&loaded.Camp.Objects.Any(c=>c.Id==hearth.Id&&c.CaveSystemId==cave.Id&&c.Burning),"Current session round-trip preserves underground bedding and the material-backed hearth");
                File.WriteAllText(Path.Combine(output,"cave-session.json"),WorldJson.Write(loaded));
                paused=true;Teleport(loaded.PlayerPosition);RestoreCavePlayer(loaded);until=Time.unscaledTimeAsDouble+120;
                while((caveRestorePending||!InitialViewReady)&&Time.unscaledTimeAsDouble<until)yield return null;
                Check(!caveRestorePending&&activeCaveId==cave.Id&&Math.Abs(motion.Y-frame.SurfaceY(Position,loaded.CaveEyeElevationM))<.12,"Rebuilding the local frame and cave restores the same underground position");
            }
            foreach(var section in cave.Sections.Reverse())
            {yield return Walk(section.Center(.65),"outward passage "+section.Id);yield return Walk(section.Center(.05),"outward joint "+section.Id);}
            var start=cave.Sections[0];var direction=V.Tangent(start.Start,start.End);var outside=(start.Start-direction*(1.5/frame.RadiusM)).Unit;yield return Walk(outside,"the natural exit to the outdoor terrain");
            UpdateCaves();Check(activeCaveId==0,"Walking out returns to surface support without teleporting");
            if(resuming)
            {
                paused=true;var mouth=Point(cave.Entrance,cave.EntranceFloorM);var forward=(Point(cave.Sections[0].End,cave.EntranceFloorM)-mouth).normalized;
                landscapeReviewCamera=mouth-forward*10+Vector3.up*2.4f;landscapeReviewRotation=Quaternion.LookRotation(mouth+Vector3.up*1.3f-landscapeReviewCamera.Value,Vector3.up);yield return Shot("cave-mouth");landscapeReviewCamera=null;
            }
            yield return Walk(cave.Sections[0].Center(.18),"back through the mouth from the outdoor terrain");UpdateCaves();Check(activeCaveId==cave.Id,"The natural entrance can also be entered from outside with ordinary collision");
            File.WriteAllLines(Path.Combine(output,"cave-checks.txt"),report);
        }
        finally
        {
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());TestKeyboard(null);InputSystem.RemoveDevice(keyboard);InputSystem.RemoveDevice(mouse);
            if(mouseWasEnabled)InputSystem.EnableDevice(previousMouse);if(previousMouse!=null)previousMouse.MakeCurrent();if(previousKeyboard!=null)previousKeyboard.MakeCurrent();InputSystem.settings.backgroundBehavior=background;
            paused=previousPaused;landscapeReviewCamera=null;UpdateCamera();
        }
    }
}
