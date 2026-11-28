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
    public IEnumerator CheckHuntingEvidenceFlow(string output,List<string> report)
    {
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException("HUNTING EVIDENCE "+why);report.Add("PASS "+why);Debug.Log("HUNTING EVIDENCE PASS "+why);}
        Directory.CreateDirectory(output);Application.targetFrameRate=60;
        npcModel??=new NpcModelClient();npcModel.Config.Enabled=false;
        double until=Time.unscaledTimeAsDouble+120;
        while(!InitialViewReady&&Time.unscaledTimeAsDouble<until)yield return null;
        Check(InitialViewReady&&Ready&&CenterReady,"The actual initial terrain gate has cleared");
        TerrainMapViewport.Degrees(Position,out double latitude,out double longitude);
        File.WriteAllText(Path.Combine(output,"hunting-fixture.txt"),"seed="+sourceWorld.Recipe.Seed+" scale="+HorizontalScale+" modelScale="+terrain.HorizontalScale+" lat="+latitude+" lon="+longitude+"\nControlled command deer, deferred decisions and finite injected wound; ordinary accepted movement and bleeding emission. Functional capped60 run, not an FPS measurement.\n");
        var previousKeyboard=Keyboard.current;var previousMouse=Mouse.current;var previousTestKeyboard=testKeyboard;
        bool mouseWasEnabled=previousMouse?.enabled==true,previousPaused=paused,previousVision=huntingVision;
        var previousMode=Mode;var previousCamera=landscapeReviewCamera;var previousRotation=landscapeReviewRotation;
        var background=InputSystem.settings.backgroundBehavior;
        var keyboard=InputSystem.AddDevice<Keyboard>();var mouse=InputSystem.AddDevice<Mouse>();
        TestKeyboard(keyboard);keyboard.MakeCurrent();mouse.MakeCurrent();if(mouseWasEnabled)InputSystem.DisableDevice(previousMouse);
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        Animal deer=null;GameObject wall=null;Mesh wallMesh=null;Material wallMaterial=null;
        void Vision(bool enabled){if(huntingVision!=enabled)ToggleHuntingVision();}
        void Hold()
        {if(deer==null||deer.Dead)return;deer.Speed=deer.TargetSpeed=0;deer.NextDecision=deer.BehaviourAt=deer.Life+1000;deer.Fade=1;}
        IEnumerator Shot(string name)
        {
            bool held=paused;paused=false;UpdateCamera();
            for(int i=0;i<18;i++){Hold();yield return null;}
            yield return new WaitForEndOfFrame();var image=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());Destroy(image);paused=held;
            Debug.Log("HUNTING EVIDENCE IMAGE "+name);
        }
        Color32[] Pixels(string name,RectInt crop)
        {
            var oldTarget=view.targetTexture;var oldActive=RenderTexture.active;
            var target=new RenderTexture(Screen.width,Screen.height,24);target.Create();
            var image=new Texture2D(crop.width,crop.height,TextureFormat.RGB24,false);
            try
            {
                view.targetTexture=target;view.Render();RenderTexture.active=target;
                image.ReadPixels(new Rect(crop.x,crop.y,crop.width,crop.height),0,0);image.Apply();
                File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());return image.GetPixels32();
            }
            finally{view.targetTexture=oldTarget;RenderTexture.active=oldActive;target.Release();Destroy(target);Destroy(image);}
        }
        int Difference(Color32[] a,Color32[] b)
        {int changed=0;for(int i=0;i<a.Length;i++)if(Math.Abs(a[i].r-b[i].r)+Math.Abs(a[i].g-b[i].g)+Math.Abs(a[i].b-b[i].b)>12)changed++;return changed;}
        RectInt AnimalCrop()
        {
            var bounds=deer.Renderer.bounds;Vector2 low=new Vector2(1,1),high=Vector2.zero;
            for(int i=0;i<8;i++)
            {
                var p=view.WorldToViewportPoint(bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                Check(p.z>0,"The actual deer bounds are in front of the native camera");low=Vector2.Min(low,p);high=Vector2.Max(high,p);
            }
            int x0=Mathf.Clamp(Mathf.FloorToInt(low.x*Screen.width)-3,0,Screen.width-1),y0=Mathf.Clamp(Mathf.FloorToInt(low.y*Screen.height)-3,0,Screen.height-1);
            int x1=Mathf.Clamp(Mathf.CeilToInt(high.x*Screen.width)+3,x0+1,Screen.width),y1=Mathf.Clamp(Mathf.CeilToInt(high.y*Screen.height)+3,y0+1,Screen.height);
            return new RectInt(x0,y0,x1-x0,y1-y0);
        }
        try
        {
            SetInventoryOpen(false);debugOpen=false;PlayerRules.Mode=GameMode.Creative;ApplyPlayerMode();humanCamera.Restore(0,false);
            WeatherControl.Set("clear");PlayerRules.SetLocalSolarHour(11,longitude);SetDaylight(LocalSolarHour,skyYear);
            // Survey a bounded real local corridor; no supplied water planes,
            // substrate overrides, invented marks or relocated natural props.
            double sx=0,sz=0,dx=0,dz=1;bool found=false;int probes=0,rejectWet=0,rejectSlope=0,rejectSubstrate=0,rejectSolid=0;string firstSample="";
            string CorridorReason(double x,double z,double ux,double uz)
            {
                double previous=SurfaceGround(x,z);
                for(int step=0;step<=18;step++)
                {
                    double px=x+ux*step,pz=z+uz*step;var at=frame.Position(px,pz);var sample=walkingPatch.Sample(at);double floor=SurfaceGround(px,pz);
                    var substrate=HuntingSubstrate(at,px,pz,out double strength);
                    if(firstSample.Length==0)
                    {
                        double gx=SurfaceGround(px+.2,pz)-SurfaceGround(px-.2,pz),gz=SurfaceGround(px,pz+.2)-SurfaceGround(px,pz-.2);
                        var ground=LocalGeology.Surface(sample.Ground,at,sourceWorld.Recipe.Seed,sample.ElevationM,1/Math.Sqrt(1+(gx*gx+gz*gz)/.16),sample.OceanInfluence,0,frame.RadiusM);
                        firstSample="firstSample material="+ground.Material+" depthM="+sample.Ground.DepthM+" substrate="+substrate+" strength="+strength;
                    }
                    if(sample.Underwater||double.IsFinite(sample.WaterSurfaceM)&&sample.WaterSurfaceM>sample.ElevationM-.04)return "wet";
                    if(Math.Abs(floor-previous)>.3)return "slope";
                    if(strength<.18)return "substrate";
                    previous=floor;
                }
                var start=transform.TransformPoint(new Vector3((float)(x-originX),(float)SurfaceGround(x,z)+.7f,(float)(z-originZ)));
                var forward=transform.TransformDirection(new Vector3((float)ux,0,(float)uz));
                return TraceCombatObstacle(new Ray(start,forward),18,null,false)!=null?"solid":"";
            }
            for(int candidate=0;candidate<49&&!found;candidate++)
            {
                double a=candidate*2.399963229728653,r=Math.Sqrt(candidate)*25;
                double x=motion.X+Math.Cos(a)*r,z=motion.Z+Math.Sin(a)*r;
                for(int direction=0;direction<4&&!found;direction++)
                {
                    probes++;double angle=direction*Math.PI/4,ux=Math.Sin(angle),uz=Math.Cos(angle);string reason=CorridorReason(x,z,ux,uz);
                    if(reason=="wet")rejectWet++;else if(reason=="slope")rejectSlope++;else if(reason=="substrate")rejectSubstrate++;else if(reason=="solid")rejectSolid++;
                    if(reason.Length>0)continue;
                    sx=x;sz=z;dx=ux;dz=uz;found=true;
                }
                if(candidate%8==7)yield return null;
            }
            File.AppendAllText(Path.Combine(output,"hunting-fixture.txt"),"corridorProbes="+probes+" found="+found+" x="+sx+" z="+sz+" heading="+Math.Atan2(dx,dz)*180/Math.PI+"\nreject wet="+rejectWet+" slope="+rejectSlope+" substrate="+rejectSubstrate+" solid="+rejectSolid+" (first rejection per probe)\n"+firstSample+"\n");
            Check(found,"A real dry gentle non-rock18m local corridor admits the controlled terrestrial fixture");
            // Keep this real surveyed site inside the normal nearby-evidence
            // budget even when admission found it farther from initial entry.
            paused=false;motion.Place(sx,sz,SurfaceGround(sx,sz));UpdateCamera();
            double settleBy=Time.unscaledTimeAsDouble+20,settleAfter=Time.unscaledTimeAsDouble+1.5;
            double settledStart=SurfaceGround(sx,sz),settledEnd=SurfaceGround(sx+dx*18,sz+dz*18);int stableFrames=0;
            while(Time.unscaledTimeAsDouble<settleBy&&(Time.unscaledTimeAsDouble<settleAfter||stableFrames<18))
            {
                yield return null;double startFloor=SurfaceGround(sx,sz),endFloor=SurfaceGround(sx+dx*18,sz+dz*18);
                stableFrames=CenterReady&&Math.Abs(startFloor-settledStart)<.01&&Math.Abs(endFloor-settledEnd)<.01?stableFrames+1:0;
                settledStart=startFloor;settledEnd=endFloor;
            }
            Check(CenterReady&&stableFrames>=18,"The surveyed player's local ground settles through bounded normal frames");
            string settledReason=CorridorReason(sx,sz,dx,dz);
            File.AppendAllText(Path.Combine(output,"hunting-fixture.txt"),"settledCorridor="+(settledReason.Length==0?"admitted":settledReason)+" stableFrames="+stableFrames+"\n");
            Check(settledReason.Length==0,"The18m dry gentle non-rock corridor remains valid after near-ground settling");
            motion.Place(sx,sz,SurfaceGround(sx,sz));UpdateCamera();var oldIds=new HashSet<ulong>(animals.Keys);
            Check(ExecuteAnimalSpawnCommand("/spawn deer").Success,"The original deer is requested through ordinary manual admission");
            until=Time.unscaledTimeAsDouble+90;
            while(!animals.Values.Any(a=>a.Manual&&!a.Dead&&a.Spawn.Profile.slug=="deer"&&!oldIds.Contains(a.Spawn.Id))&&Time.unscaledTimeAsDouble<until)yield return null;
            deer=animals.Values.FirstOrDefault(a=>a.Manual&&!a.Dead&&a.Spawn.Profile.slug=="deer"&&!oldIds.Contains(a.Spawn.Id));
            Check(deer!=null,"The actual original-skinned deer has loaded");paused=true;
            ulong id=deer.Spawn.Id;
            // Initial placement establishes this controlled fixture; all later
            // trail positions must come from UpdateAnimal's accepted steps.
            deer.X=sx;deer.Z=sz;deer.Planet=frame.Position(sx,sz);deer.GroundY=SurfaceGround(sx,sz);deer.TrackAnchor=default;
            deer.Heading=deer.TargetHeading=(float)(Math.Atan2(dx,dz)*180/Math.PI);Hold();AnimalRole(deer,"walk");UpdateAnimal(deer,0);
            IEnumerator Move(double metres)
            {
                V start=deer.Planet;double deadline=Time.unscaledTimeAsDouble+metres*3+5;paused=false;
                while(HumanDistance(start,deer.Planet)<metres&&Time.unscaledTimeAsDouble<deadline&&!deer.Dead)
                {
                    deer.NextDecision=deer.BehaviourAt=deer.Life+1000;deer.TargetHeading=(float)(Math.Atan2(dx,dz)*180/Math.PI);
                    deer.TargetSpeed=(float)Math.Min(1.15,deer.Spawn.Profile.walkMps);yield return null;
                }
                Hold();paused=true;Check(HumanDistance(start,deer.Planet)>=metres,"Ordinary UpdateAnimal accepts "+metres+"m of controlled ground movement");
            }
            yield return Move(5);
            var tracks=Wildlife.Tracks.Where(s=>s.SourceId==id).ToArray();
            Check(tracks.Length>=4&&tracks.All(s=>s.Species=="deer"&&s.FootShape==TrackFootShape.SplitHoof&&s.CaveSystemId==0),"Accepted deer steps emit source-matching split-hoof tracks");
            Check(tracks.All(s=>HumanDistance(s.Position,frame.Position(sx,sz))<=6),"Detailed tracks remain along the actual traversed corridor");
            var close=tracks[tracks.Length-2];TerrainHandoff.Coordinates(frame,close.Position,out double tx,out double tz);
            Vector3 print=new Vector3((float)(tx-originX),(float)SurfaceGround(tx,tz),(float)(tz-originZ)),forwardLocal=new Vector3((float)dx,0,(float)dz),side=Vector3.Cross(Vector3.up,forwardLocal);
            landscapeReviewCamera=print-forwardLocal*1.5f+side*.7f+Vector3.up*1.45f;landscapeReviewRotation=Quaternion.LookRotation(print+forwardLocal*.3f+Vector3.up*.1f-landscapeReviewCamera.Value,Vector3.up);
            Vision(false);yield return Shot("01-tracks-ordinary");Vision(true);yield return Shot("02-tracks-hunting-vision");
            Check(huntingVisibleTracks.Any(s=>s.SourceId==id)&&huntingTraceMesh!=null&&huntingTraceMesh.vertexCount>=8,"The normal bounded nearby-track mesh includes the actual source's marks");
            var center=transform.InverseTransformPoint(deer.Renderer.bounds.center);
            landscapeReviewCamera=center+side*5-forwardLocal*4+Vector3.up*.9f;landscapeReviewRotation=Quaternion.LookRotation(center-landscapeReviewCamera.Value,Vector3.up);
            Vision(false);yield return Shot("03-deer-ordinary");Vision(true);yield return Shot("04-deer-hunting-vision");
            // Paired camera renders share one frame/time/pose, so wind and
            // locomotion cannot masquerade as a vision-mode pixel difference.
            Hold();UpdateAnimal(deer,0);animalBoneBuffer.SetData(animalBoneData);UpdateCamera();var crop=AnimalCrop();
            Check(crop.width>20&&crop.height>20&&(view.cullingMask&(1<<deer.Root.layer))!=0,"The original deer occupies a useful visible native image area");
            Vision(false);var ordinary=Pixels("05-animal-crop-ordinary",crop);Vision(true);var enhanced=Pixels("06-animal-crop-vision",crop);
            int exposed=Difference(ordinary,enhanced);Check(exposed>20,"Hunting vision changes actual unobstructed animal pixels");
            wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.name="Hunting evidence opaque occluder fixture";wall.layer=30;DestroyImmediate(wall.GetComponent<BoxCollider>());wall.transform.SetParent(transform,false);
            wall.transform.localPosition=(landscapeReviewCamera.Value+center)*.5f;wall.transform.localRotation=landscapeReviewRotation;wall.transform.localScale=new Vector3(6,5,.3f);
            wallMesh=Instantiate(wall.GetComponent<MeshFilter>().sharedMesh);wallMesh.colors=Enumerable.Repeat(new Color(.32f,.3f,.27f),wallMesh.vertexCount).ToArray();wall.GetComponent<MeshFilter>().sharedMesh=wallMesh;
            wallMaterial=new Material(PortableMaterial());wall.GetComponent<MeshRenderer>().sharedMaterial=wallMaterial;
            var colliderObject=new GameObject("Separate solid collision");colliderObject.layer=27;colliderObject.transform.SetParent(wall.transform,false);colliderObject.AddComponent<BoxCollider>();Physics.SyncTransforms();
            Check((view.cullingMask&(1<<30))!=0&&(view.cullingMask&(1<<27))==0,"Opaque fixture rendering uses layer30 and its separate solid child uses layer27");
            var toward=transform.TransformPoint(center)-view.transform.position;var obstacle=TraceCombatObstacle(new Ray(view.transform.position,toward.normalized),toward.magnitude,null,false);
            Check(obstacle!=null,"The native solid ray is blocked before reaching the animal");
            Vision(false);ordinary=Pixels("07-occluded-crop-ordinary",crop);Vision(true);enhanced=Pixels("08-occluded-crop-vision",crop);
            int occluded=Difference(ordinary,enhanced);File.WriteAllText(Path.Combine(output,"hunting-pixels.txt"),"crop="+crop+" exposedChanged="+exposed+" occludedChanged="+occluded+" pixels="+ordinary.Length);
            Check(occluded<=2,"An actual opaque solid prevents animal enhancement pixels from appearing through it");
            DestroyImmediate(wall);wall=null;Physics.SyncTransforms();
            // Finite controlled wound, not a claim that this fixture landed a
            // player weapon hit. The ordinary bleeding update emits every drop.
            DamageAnimal(deer,deer.MaximumHealth*.08,deer.Renderer.bounds.center,transform.TransformDirection(side),0,false);
            deer.Bleeding=new BleedingState{LastUpdatedDays=PlayerRules.SolarDays};BleedingRules.Wound(deer.Bleeding,.12,.8,1,.16,true);Hold();AnimalRole(deer,"walk");
            report.Add("FIXTURE A finite controlled wound is injected into the same living deer; blood emission and movement use ordinary runtime updates.");
            yield return Move(8);
            var blood=Wildlife.BloodSigns.Where(s=>s.SourceId==id).ToArray();
            Check(!deer.Dead&&blood.Length>=3&&blood.All(s=>s.Species=="deer"&&s.Direction.Length>.9),"The same wounded moving deer emits a source-matching directional blood trail");
            Check(blood.Any(s=>HumanDistance(s.Position,blood[0].Position)>1),"Ordinary blood drops follow accepted movement rather than one stationary pool");
            var spot=blood[blood.Length-2];TerrainHandoff.Coordinates(frame,spot.Position,out tx,out tz);print=new Vector3((float)(tx-originX),(float)SurfaceGround(tx,tz),(float)(tz-originZ));
            landscapeReviewCamera=print-forwardLocal*1.4f+side*.7f+Vector3.up*1.35f;landscapeReviewRotation=Quaternion.LookRotation(print+forwardLocal*.3f-landscapeReviewCamera.Value,Vector3.up);
            Vision(false);yield return Shot("09a-wounded-deer-blood-ordinary");Vision(true);yield return Shot("09-wounded-deer-blood-trail");
            var saved=PlayerRules.Copy();StorePlayer(saved);var loaded=WorldJson.Read<PlaySession>(WorldJson.Write(saved));loaded.Validate();
            var record=loaded.Wildlife.Individuals.Single(a=>a.Id==id);
            Check(!record.Dead&&record.Species=="deer"&&record.Bleeding?.Rate>0&&loaded.Wildlife.Tracks.Where(s=>s.SourceId==id).Select(s=>s.Id).SequenceEqual(Wildlife.Tracks.Where(s=>s.SourceId==id).Select(s=>s.Id))&&loaded.Wildlife.BloodSigns.Count(s=>s.SourceId==id)==Wildlife.BloodSigns.Count(s=>s.SourceId==id),"Full player copy, StorePlayer and JSON retain source tracks, blood and the same wounded actor");
            File.WriteAllText(Path.Combine(output,"hunting-session.json"),WorldJson.Write(saved));
            // A finite unrendered group fixture uses the real group admission
            // and tick path on this already surveyed corridor. Only its intent
            // is controlled; no passage endpoints or marks are supplied.
            const ulong coarseId=0xface00000000a117UL;
            Check(!wildlifeGroups.ContainsKey(coarseId)&&!animals.Values.Any(a=>!a.Dead&&!a.Retired&&a.Spawn.GroupId==coarseId),"The finite coarse fixture has no rendered members");
            var coarse=new WildlifeGroup{Id=coarseId,Species="deer",Members=4,Taxon=-1,Home=frame.Position(sx,sz),Position=frame.Position(sx,sz),Goal=frame.Position(sx+dx*18,sz+dz*18),
                Heading=Math.Atan2(dx,dz)*180/Math.PI,Intent=WildlifeIntent.Forage,LastSolarDays=PlayerRules.SolarDays,NextDecisionDays=PlayerRules.SolarDays+60/(PlayerRules.Settings.RealMinutesPerDay*60)};
            EnsureWildlifeGroupIndex();Wildlife.Groups.Add(coarse);wildlifeGroups.Add(coarse.Id,coarse);IndexWildlifeGroup(coarse);
            report.Add("FIXTURE One finite four-member deer group is registered on the admitted dry corridor; normal group ticks accept movement without rendered members.");
            V coarseStart=coarse.Position;until=Time.unscaledTimeAsDouble+8;paused=false;
            while(HumanDistance(coarseStart,coarse.Position)<4&&Time.unscaledTimeAsDouble<until)
            {Hold();TickWildlifeGroup(coarse,PlayerRules.SolarDays);yield return null;}
            paused=true;Check(HumanDistance(coarseStart,coarse.Position)>=4,"Actual group ticks accept at least4m of the real corridor");
            FlushHuntingPassage(coarse);
            Check(coarse.Passages.Count>0,"Flushing commits the actual accepted pending group route");
            var segment=coarse.Passages[0];
            Check(HumanDistance(segment.Start,coarseStart)<.05&&HumanDistance(segment.End,coarse.Position)<.1,"The committed coarse passage matches actual accepted start and current position");
            TrackSign Sample(WildlifeGroup source)
            {
                Check(HuntingEvidence.TrySamplePassage(source,source.Passages[0],0,2,frame.RadiusM,TrackSubstrate.Soil,1,HuntingFootSize(source.Species),out var sign),"The accepted saved passage has a stable bounded sample");
                TerrainHandoff.Coordinates(frame,sign.Position,out double sampleX,out double sampleZ);sign.Substrate=HuntingSubstrate(sign.Position,sampleX,sampleZ,out double strength);sign.Strength=strength;sign.Validate();return sign;
            }
            var sampled=Sample(coarse);Check(sampled.SourceId==0&&sampled.GroupId==coarseId,"Derived coarse evidence identifies its actual source group without inventing an individual");
            coarse.Goal=frame.Position(sx-dz*18,sz+dx*18);var afterGoal=Sample(coarse);
            Check(afterGoal.Id==sampled.Id&&HumanDistance(afterGoal.Position,sampled.Position)<1e-5,"Changing the current goal cannot rewrite an already accepted passage sample");
            coarse.Goal=frame.Position(sx+dx*18,sz+dz*18);
            saved=PlayerRules.Copy();StorePlayer(saved);loaded=WorldJson.Read<PlaySession>(WorldJson.Write(saved));loaded.Validate();var restoredGroup=loaded.Wildlife.Groups.Single(g=>g.Id==coarseId);var restoredSample=Sample(restoredGroup);
            Check(restoredGroup.Members==4&&restoredGroup.PassageSequence==coarse.PassageSequence&&restoredSample.Id==sampled.Id&&restoredSample.SourceId==0&&restoredSample.GroupId==coarseId&&HumanDistance(restoredSample.Position,sampled.Position)<1e-5,"Full capture and JSON retain the actual coarse passage and stable source-group sample");
            File.WriteAllText(Path.Combine(output,"hunting-coarse-session.json"),WorldJson.Write(saved));
            ulong previousGroup=deer.Spawn.GroupId;var liveSpawn=deer.Spawn;var liveModel=deer.Model;
            try
            {
                deer.Spawn.GroupId=coarseId;RemoveAnimal(id);Check(AddAnimal(liveSpawn,liveModel,true),"The existing original deer is actually admitted as a detailed member of the fixture group");deer=animals[id];Hold();AnimalRole(deer,"walk");
                int priorPassages=coarse.Passages.Count;ulong priorSequence=coarse.PassageSequence;double activeFrom=PlayerRules.SolarDays;V activeStart=deer.Planet,groupBefore=coarse.Position;
                paused=false;yield return null;until=Time.unscaledTimeAsDouble+6;
                while(HumanDistance(activeStart,deer.Planet)<1.5&&Time.unscaledTimeAsDouble<until&&!deer.Dead)
                {
                    deer.NextDecision=deer.BehaviourAt=deer.Life+1000;deer.TargetHeading=(float)(Math.Atan2(dx,dz)*180/Math.PI);deer.TargetSpeed=(float)Math.Min(1.15,deer.Spawn.Profile.walkMps);
                    TickWildlifeGroup(coarse,PlayerRules.SolarDays);yield return null;
                }
                Hold();paused=true;FlushHuntingPassage(coarse);
                Check(HumanDistance(activeStart,deer.Planet)>=1.5&&HumanDistance(groupBefore,coarse.Position)>.1,"The admitted detailed member and real group both move during the bounded active interval");
                Check(coarse.Passages.Count==priorPassages&&coarse.PassageSequence==priorSequence&&Wildlife.Tracks.Any(s=>s.SourceId==id&&s.GroupId==coarseId&&s.CreatedDays>=activeFrom),"Detailed accepted footsteps suppress duplicate coarse passages during the same active interval");
            }
            finally{deer.Spawn.GroupId=previousGroup;coarse.Intent=WildlifeIntent.Rest;coarse.Goal=coarse.Position;}
            DamageAnimal(deer,deer.Health+1,deer.Renderer.bounds.center,Vector3.zero);UpdateAnimal(deer,0);
            Check(deer.Dead&&deer.Ragdoll!=null,"The same tracked and bleeding animal becomes an actual persistent corpse");
            paused=false;until=Time.unscaledTimeAsDouble+3.2;while(Time.unscaledTimeAsDouble<until)yield return null;paused=true;
            center=transform.InverseTransformPoint(deer.Renderer.bounds.center);landscapeReviewCamera=center+side*3-forwardLocal*3+Vector3.up*1.8f;landscapeReviewRotation=Quaternion.LookRotation(center-landscapeReviewCamera.Value,Vector3.up);
            Vision(false);yield return Shot("10a-same-deer-corpse-ordinary");Vision(true);yield return Shot("10-same-deer-corpse");
            saved=PlayerRules.Copy();StorePlayer(saved);loaded=WorldJson.Read<PlaySession>(WorldJson.Write(saved));loaded.Validate();record=loaded.Wildlife.Individuals.Single(a=>a.Id==id);
            Check(record.Dead&&record.CorpsePose?.Length==deer.Model.Asset.BoneCount*16&&loaded.Wildlife.BloodSigns.Any(s=>s.SourceId==record.Id)&&loaded.Wildlife.Tracks.Any(s=>s.SourceId==record.Id),"Full current-version save retains corpse pose and its original trail identity");
            var spawn=deer.Spawn;var model=deer.Model;RemoveAnimal(id);Check(AddAnimal(spawn,model,true),"The same saved corpse can stream back through ordinary animal admission");deer=animals[id];
            Check(deer.Dead&&deer.Ragdoll!=null&&deer.Spawn.Id==id,"Streaming restores the original source corpse rather than a replacement animal");
            File.WriteAllText(Path.Combine(output,"hunting-corpse-session.json"),WorldJson.Write(saved));
        }
        finally
        {
            if(wall!=null)DestroyImmediate(wall);if(wallMesh!=null)Destroy(wallMesh);if(wallMaterial!=null)Destroy(wallMaterial);Hold();
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());TestKeyboard(previousTestKeyboard);InputSystem.RemoveDevice(keyboard);InputSystem.RemoveDevice(mouse);
            if(mouseWasEnabled)InputSystem.EnableDevice(previousMouse);if(previousMouse!=null)previousMouse.MakeCurrent();if(previousKeyboard!=null)previousKeyboard.MakeCurrent();InputSystem.settings.backgroundBehavior=background;
            Vision(previousVision);PlayerRules.Mode=previousMode;ApplyPlayerMode();paused=previousPaused;landscapeReviewCamera=previousCamera;landscapeReviewRotation=previousRotation;UpdateCamera();
        }
    }
}
