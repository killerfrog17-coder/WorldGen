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
    IEnumerator CheckNeolithicVillageFlow(LivingGroup group,string output,List<string> report)
    {
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException("NEOLITHIC VILLAGE "+why);report.Add("PASS "+why);Debug.Log("NEOLITHIC VILLAGE PASS "+why);}
        void Note(string text){report.Add("FIXTURE "+text);Debug.Log("NEOLITHIC VILLAGE FIXTURE "+text);}
        Directory.CreateDirectory(output);Application.targetFrameRate=60;npcModel??=new NpcModelClient();npcModel.Config.Enabled=false;
        Check(group?.CampLoaded==true&&group.Grounded&&group.Situation.PermanentBase&&NpcCultivates(group),"The supplied world-driven settled cultivation village is loaded");
        long band=group.Situation.Band.Id,site=group.Situation.Camp.Id;
        bool priorPaused=paused,priorFreeze=livingBenchmarkFreeze;var priorWeather=TestWeatherOverride;var priorCamera=landscapeReviewCamera;var priorRotation=landscapeReviewRotation;
        double priorQuery=livingQueryAt;HumanActor worker=null;HumanActivitySample priorRoutine=null;NpcMaterialTask priorTask=null;
        CampObject[] Objects()=>Camp.Objects.Where(c=>c.NpcGroup==band&&c.NpcSite==site).ToArray();
        Vector3 At(V point,float height=0){TerrainHandoff.Coordinates(frame,point,out double x,out double z);return new Vector3((float)(x-originX),(float)CampFloor(x,z)+height,(float)(z-originZ));}
        IEnumerator Shot(string name,Vector3 camera,Vector3 focus)
        {
            Check(InitialViewReady&&(view.cullingMask&(1<<30))!=0,"The ordinary initial terrain reveal has enabled the exploration camera before "+name);
            bool held=paused,freeze=livingBenchmarkFreeze;paused=false;livingBenchmarkFreeze=true;landscapeReviewCamera=camera;landscapeReviewRotation=Quaternion.LookRotation(focus-camera,Vector3.up);UpdateCamera();
            // Unlike the normal ExploreTerrain entry this standalone harness
            // returns from WorldGenRuntime.Start before camera registration.
            // Isolate its actual game view from every bootstrap screen camera,
            // not only whichever camera currently owns the MainCamera tag.
            var cameras=FindObjectsByType<Camera>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            File.WriteAllLines(Path.Combine(output,name+"-all-cameras.txt"),cameras.Select(c=>"id="+c.GetEntityId()+" name="+c.name+" actualView="+(c==view)+" enabled="+c.enabled+" active="+c.gameObject.activeInHierarchy+" tag="+c.tag+" depth="+c.depth+" display="+c.targetDisplay+" rect="+c.rect+" target="+(c.targetTexture==null?"screen":c.targetTexture.name)+" mask="+c.cullingMask+" world="+c.transform.position+" forward="+c.transform.forward));
            var otherScreenCameras=cameras.Where(c=>c!=view&&c.enabled&&c.targetTexture==null).ToArray();
            bool viewEnabled=view.enabled;var viewTarget=view.targetTexture;int viewDisplay=view.targetDisplay;var viewRect=view.rect;
            foreach(var other in otherScreenCameras)other.enabled=false;view.enabled=true;view.targetTexture=null;view.targetDisplay=0;view.rect=new Rect(0,0,1,1);
            try
            {
            // Streaming reveal follows the physical observer, not the detached
            // diagnostic camera. Follow this shot in XZ and allow the unchanged
            // terrain/vegetation fog transition to expose its whole subject.
            double observerX=camera.x+originX,observerZ=camera.z+originZ;
            motion.Place(observerX,observerZ,CampFloor(observerX,observerZ));motion.Flying=false;UpdateCamera();
            double revealNeeded=Vector3.Distance(camera,focus)+64,revealUntil=Time.unscaledTimeAsDouble+180,revealReport=0;
            while((!CenterReady||!AllReady&&terrainRevealRadius<revealNeeded||StreamingFogDistance<revealNeeded||renderedStreamingFog<revealNeeded||landMaterial.GetFloat("_FogDistance")<revealNeeded)&&Time.unscaledTimeAsDouble<revealUntil)
            {
                if(Time.unscaledTimeAsDouble>=revealReport){revealReport=Time.unscaledTimeAsDouble+3;File.WriteAllText(Path.Combine(output,name+"-reveal.txt"),"required="+revealNeeded+" centre="+CenterReady+" terrain="+terrainRevealRadius+" forest="+forestRevealRadius+" streamedFog="+StreamingFogDistance+" renderedFog="+renderedStreamingFog+" materialFog="+landMaterial.GetFloat("_FogDistance")+" observer="+motion.X+","+motion.Z+" camera="+camera);}
                yield return null;
            }
            Check(CenterReady&&(AllReady||terrainRevealRadius>=revealNeeded)&&StreamingFogDistance>=revealNeeded&&renderedStreamingFog>=revealNeeded&&landMaterial.GetFloat("_FogDistance")>=revealNeeded,"The real observer's ordinary terrain and fog reveal cover the subject and surrounding 64m before "+name);
            for(int i=0;i<12;i++)yield return null;
            if(name=="01-natural-village")
            {
                var planes=GeometryUtility.CalculateFrustumPlanes(view);
                Check(Objects().Any(c=>c.Blueprint!=null&&PermanentDwellings.Design(c.Blueprint.Design)&&campVisuals.TryGetValue(c.Id,out var visual)&&visual.Root.GetComponentsInChildren<MeshRenderer>().Any(r=>r.enabled&&r.gameObject.activeInHierarchy&&(view.cullingMask&(1<<r.gameObject.layer))!=0&&GeometryUtility.TestPlanesAABB(planes,r.bounds))),"A rendered generated household home lies inside the actual review camera frustum");
                File.WriteAllLines(Path.Combine(output,name+"-render-scene.txt"),new[]{"owner world="+transform.position+" rotation="+transform.rotation+" scale="+transform.lossyScale+" terrainRootActive="+(terrainRoot?.activeInHierarchy??false)+" fog="+landMaterial.GetFloat("_FogDistance")}.Concat(Objects().Where(c=>campVisuals.ContainsKey(c.Id)).SelectMany(c=>campVisuals[c.Id].Root.GetComponentsInChildren<MeshRenderer>().Select(r=>"object="+c.Id+" renderer="+r.name+" layer="+r.gameObject.layer+" enabled="+r.enabled+" active="+r.gameObject.activeInHierarchy+" bounds="+r.bounds+" materials="+string.Join(",",r.sharedMaterials.Select(m=>m==null?"null":m.name+":"+m.shader.name+":supported="+m.shader.isSupported+":queue="+m.renderQueue))))));
            }
            yield return NpcLifeImage(output,name);File.WriteAllText(Path.Combine(output,name+"-camera.txt"),"camera="+view.transform.localPosition+" target="+focus+" anchor="+group.Anchor+" motion="+motion.X+","+motion.Y+","+motion.Z+" tiles="+TileCount+" camp visuals="+campVisuals.Count+" initialViewReady="+InitialViewReady+" cullingMask="+view.cullingMask+" subjectReveal="+revealNeeded+" materialFog="+landMaterial.GetFloat("_FogDistance"));paused=held;livingBenchmarkFreeze=freeze;Debug.Log("NEOLITHIC VILLAGE IMAGE "+name);
            }
            finally{foreach(var other in otherScreenCameras)if(other!=null)other.enabled=true;view.enabled=viewEnabled;view.targetTexture=viewTarget;view.targetDisplay=viewDisplay;view.rect=viewRect;paused=held;livingBenchmarkFreeze=freeze;}
        }
        try
        {
            paused=false;TestWeatherOverride=new WeatherFrame(22,.45,0,0,.15,0,1500,500,10000,1,1,2,0);
            TerrainMapViewport.Degrees(Position,out _,out double longitude);PlayerRules.SetLocalSolarHour(11,longitude);nextDaylightAt=0;SetDaylight(LocalSolarHour,skyYear);
            Note("World-generated community and original material-backed household stock; controlled dry 22C/day11 weather and one named adult work schedule. No farms, herds, tools or food are added by this check. Captures capped60; no FPS claim.");
            TerrainHandoff.Coordinates(frame,group.Anchor,out double campX,out double campZ);motion.Place(campX,campZ,CampFloor(campX,campZ));UpdateCamera();
            for(int i=0;i<4;i++)yield return null;
            double groundUntil=Time.unscaledTimeAsDouble+180,revealStatus=0;
            while((!CenterReady||!InitialViewReady)&&Time.unscaledTimeAsDouble<groundUntil)
            {
                if(Time.unscaledTimeAsDouble>=revealStatus){revealStatus=Time.unscaledTimeAsDouble+5;File.WriteAllText(Path.Combine(output,"village-reveal-status.txt"),"centre="+CenterReady+" initialViewReady="+InitialViewReady+" cullingMask="+view.cullingMask+" tiles="+TileCount+" wanted="+WantedCount+" camp visuals="+campVisuals.Count+" error="+Error);}
                yield return null;
            }
            Check(CenterReady&&InitialViewReady,"The observer and complete ordinary terrain reveal follow the validated village before visual review");
            var firstHome=Objects().Where(c=>c.Blueprint!=null&&PermanentDwellings.Design(c.Blueprint.Design)).OrderBy(c=>c.Id).FirstOrDefault();
            Check(firstHome!=null,"The natural village has an actual household home to frame");
            // The camp anchor is a planning centre; a large village may have no
            // house at that exact point. Frame a real generated household.
            var focus=At(firstHome.Position,1);
            yield return Shot("01-natural-village",focus+new Vector3(26,13,31),focus);
            paused=false;
            double until=Time.unscaledTimeAsDouble+30,nextStatus=0;
            while((initialNpcCrops.Any(p=>p.Group==group)||npcLivestockPlans.Any(p=>p.Group==group))&&Time.unscaledTimeAsDouble<until)
            {
                if(Time.unscaledTimeAsDouble>=nextStatus){nextStatus=Time.unscaledTimeAsDouble+3;File.WriteAllText(Path.Combine(output,"village-survey-status.txt"),"crop candidates="+initialNpcCrops.Count(p=>p.Group==group)+"; pen candidates="+npcLivestockPlans.Count(p=>p.Group==group)+"; objects="+Objects().Length+"; water="+group.Resources?.HasWater+"\n"+string.Join("\n",initialNpcCrops.Where(p=>p.Group==group).Select(p=>p.House.Id+" probe="+p.Probe+" reason="+p.Reason)));}
                yield return null;
            }
            var houses=Objects().Where(c=>c.Blueprint!=null&&PermanentDwellings.Design(c.Blueprint.Design)).ToArray();
            var plots=Objects().Where(c=>c.Kind==CampKind.CropPatch).ToArray();
            var stock=Inventory.Items.Where(p=>p.OwnerGroup==band&&p.Place==PossessionPlace.Ground).ToArray();
            var herds=Livestock.Herds.Where(h=>h.OwnerPerson==0&&h.Settlement==band).ToArray();
            string native=ManagedRegionalSpecies(group);
            File.WriteAllText(Path.Combine(output,"village-content.txt"),"band="+band+" site="+site+" residence="+group.Situation.Band.Residence+" people="+group.Residents.Members.Length+" cultivationShare="+group.Residents.CultivationShare+"\n"+
                "houses="+houses.Length+" plots="+plots.Length+" nativeLivestock="+(native??"none matching native taxa/domesticability/approved profile")+" herdKnowledge="+NpcStockTechnique(group,ForagerDevelopment.HerdManagement)+"\n"+
                string.Join("\n",houses.Select(h=>"house "+h.Id+" household="+h.NpcHousehold+" design="+h.Blueprint.Design+" complete="+CampBlueprints.Complete(h.Blueprint)))+"\n"+
                string.Join("\n",plots.Select(p=>"field "+p.Id+" household="+p.NpcHousehold+" area="+p.Crops.Outline.Area+" growth="+NeolithicAgriculture.Growth(p)+" seedKg="+p.Crops.Founder.MassKg))+"\n"+
                string.Join("\n",stock.Where(p=>NpcSeedReserve(p)||p.Kind==PossessionKind.GrainHeads||p.Kind==PossessionKind.Grindstone).Select(p=>"stock "+p.Id+" household="+p.OwnerHousehold+" kind="+p.Kind+" kg="+p.MassKg))+"\n"+
                string.Join("\n",herds.Select(h=>"herd "+h.Id+" species="+h.Species+" head="+h.Head+" pen="+h.PenId+" feed="+h.FeedDryKg+" water="+h.WaterLitres)));
            Check(houses.Length>0&&houses.All(h=>h.NpcHousehold!=0&&CampBlueprints.Complete(h.Blueprint)),"Permanent household homes have stable identities and complete actual construction parts");
            Check(plots.Length>0,"Existing bounded natural site surveys produce at least one actual household field");
            Check(plots.All(p=>houses.Any(h=>h.NpcHousehold==p.NpcHousehold)&&p.Crops.Founder.MassKg>0),"The actual fields retain household ownership and consumed finite sowing stock");
            int surveyedTrees=0;
            foreach(var field in plots.Where(p=>p.Id.StartsWith("npc-crop-",StringComparison.Ordinal)))
            {
                Check(NpcHistoricalFieldTreeCounts(field,out int trees,out int removed)&&trees==removed,"The historical field's actual canonical trees are saved as removed: "+field.Id+" ("+removed+"/"+trees+")");
                surveyedTrees+=trees;
            }
            Note("Historical occupied-field clearance accounted for "+surveyedTrees+" canonical source trees through the ordinary saved felling/removal path.");
            Check(stock.Any(NpcSeedReserve)&&stock.Any(p=>p.Kind==PossessionKind.Grindstone),"The village retains actual reserved sowing seed and household querns");
            foreach(var herd in herds)
                Check(herd.Head<=4&&herd.Head>0&&FindManagedPen(herd)!=null&&CampBlueprints.Complete(FindManagedPen(herd).Blueprint),"Initial finite native livestock occupy their real complete material-backed pen: "+herd.Species);
            if(herds.Length==0)Note("Optional herd absent: "+(!NpcStockTechnique(group,ForagerDevelopment.HerdManagement)?"herd management is not routinely practised":native==null?"no matching approved native species":npcLivestockPlans.Any(p=>p.Group==group)?"bounded pen survey still pending":"natural pen, pasture, labor or fresh-water support did not admit initial stock"));
            var framedField=plots.OrderByDescending(f=>NeolithicAgriculture.AvailableHeadsKg(f)>0?2:NeolithicAgriculture.Growth(f)<1?1:0).ThenByDescending(f=>NeolithicAgriculture.AvailableHeadsKg(f)).First();
            File.WriteAllText(Path.Combine(output,"framed-field.txt"),"id="+framedField.Id+" growth="+NeolithicAgriculture.Growth(framedField)+" availableHeadsKg="+NeolithicAgriculture.AvailableHeadsKg(framedField)+" harvestedHeadsKg="+framedField.Crops.TotalHarvestedHeadsKg+" calendarDay="+LivingClock.CalendarDay+" planted="+framedField.Crops.PlantedCalendarDay+" maturity="+framedField.Crops.MaturityCalendarDay+" area="+framedField.Crops.Outline.Area);
            yield return Shot("02-household-fields",At(framedField.Position,1)+new Vector3(14,9,18),At(framedField.Position,.3f));
            var spentField=plots.FirstOrDefault(f=>NeolithicAgriculture.Growth(f)>=1&&NeolithicAgriculture.AvailableHeadsKg(f)<=.01);
            if(spentField!=null)yield return Shot("03-spent-field",At(spentField.Position,1)+new Vector3(14,9,18),At(spentField.Position,.3f));
            if(herds.Length>0)yield return Shot("03-native-livestock-pen",At(herds[0].Home,1)+new Vector3(8,4,10),At(herds[0].Home,.5f));
            if(Environment.GetCommandLineArgs().Contains("--worldgen-npc-village-visual-only"))
            {Note("Visual-only review of the changed crop representation; grain processing, parcel delivery and save contracts are evidenced separately by the full functional village check.");yield break;}
            paused=true;livingQueryAt=Time.unscaledTimeAsDouble+300;while(livingWork!=null)yield return null;
            var pair=livingPeople.Values.Where(a=>a.GroupId==band&&a.Resident.AgeYears>=18&&a.Health>=50)
                .Select(a=>new{Actor=a,Heads=Inventory.Items.FirstOrDefault(p=>p.Kind==PossessionKind.GrainHeads&&!NpcSeedReserve(p)&&p.OwnerGroup==band&&p.OwnerHousehold==a.Resident.Household&&NpcCanUseWorldItem(a,p)&&p.MassKg>.05)})
                .Where(p=>p.Heads!=null&&plots.Any(f=>f.NpcHousehold==p.Actor.Resident.Household)&&!p.Actor.Belongings.Items.Any(i=>i.Id.StartsWith("npc-sowing-",StringComparison.Ordinal))).OrderBy(p=>HumanDistance(p.Actor.Planet,p.Heads.Position)).FirstOrDefault();
            Check(pair!=null,"A real named adult and that household's existing cereal heads are available for ordinary work");
            worker=pair.Actor;priorRoutine=worker.Routine;priorTask=worker.MaterialTask;
            string inputId=pair.Heads.Id;double inputKg=pair.Heads.MassKg;long deedBefore=NpcMemoryFor(worker.ResidentId).DeedSequence;
            group.TenderDuty=null;worker.Threat=null;worker.Daily=null;
            worker.Routine=new HumanActivitySample{Person=worker.ResidentId,Group=band,Activity=HumanActivity.GatherPlants,Role="VillageGrainFixture",Position=group.Situation.Camp.Position,Destination=group.Situation.Camp.Position};
            worker.MaterialTask=new NpcMaterialTask{Purpose="food",Loose=pair.Heads,Point=NpcWorldItemPosition(pair.Heads),Needed=5,ClaimUntil=Time.unscaledTimeAsDouble+3};
            Note("Named schedule fixture: "+worker.Resident.Name+" ("+worker.ResidentId+") collects and processes existing household heads "+inputId+"; ordinary movement, possession transfer and craft executor.");
            bool completed=false;double nextWorkStatus=0;until=Time.unscaledTimeAsDouble+150;
            while(!completed&&Time.unscaledTimeAsDouble<until)
            {
                worker.Threat=null;UpdateLivingHuman(worker,false,Math.Min(.1f,Time.unscaledDeltaTime));
                completed=NpcMemoryFor(worker.ResidentId).Deeds.Any(d=>d.Sequence>deedBefore&&d.Kind==NpcDeedKind.Made);
                if(Time.unscaledTimeAsDouble>=nextWorkStatus){nextWorkStatus=Time.unscaledTimeAsDouble+5;File.WriteAllText(Path.Combine(output,"village-worker-status.txt"),"person="+worker.Resident.Name+" id="+worker.ResidentId+" task="+worker.TaskDetail+" inputWorld="+Inventory.Find(inputId)?.MassKg+" inputCarried="+worker.Belongings.Find(inputId)?.MassKg+" crafts="+string.Join(",",worker.Belongings.Crafts.Select(j=>j.RecipeId)));}
                yield return null;
            }
            Check(completed,"The named adult completes an ordinary material-backed grain craft through its actual executor");
            var remaining=Inventory.Find(inputId)??worker.Belongings.Find(inputId);
            Check(remaining==null||remaining.MassKg<inputKg-1e-8,"Grain processing debits the original finite input instead of cloning food");
            yield return Shot("04-named-grain-worker",worker.Root.transform.localPosition+new Vector3(3,2,4),worker.Root.transform.localPosition+Vector3.up*.8f);
            var seedField=plots.First(f=>f.NpcHousehold==worker.Resident.Household);
            double sowDate=LivingClock.CalendarDay;bool sowSeason=false;var sowReasons=new HashSet<string>();
            for(int day=0;day<=365;day++)
            {
                PlayerRules.CalendarOffsetSeconds=(sowDate+day)*SimulationTime.Day-SimulationTime.Seconds(sourceWorld.Prehistory)-PlayerRules.PendingHistorySeconds;
                string why=CropSiteReason(seedField.Crops.Founder,seedField.Position,seedField.Crops.Outline,seedField);if(why.Length==0){sowSeason=true;break;}sowReasons.Add(why);
            }
            File.WriteAllLines(Path.Combine(output,"next-sowing-reasons.txt"),sowReasons);
            Check(sowSeason,"The existing field has a real admissible next sowing season: "+string.Join("; ",sowReasons));
            Note("Explicit next-season calendar skip; one scheduled seed delivery to this existing field, not a completed full-size annual replant or natural harvest-season claim.");
            double ReserveKg()=>Inventory.Items.Where(p=>p.OwnerGroup==band&&p.OwnerHousehold==worker.Resident.Household&&NpcSeedReserve(p)&&!p.Id.StartsWith("npc-sowing-",StringComparison.Ordinal)&&p.CropId==seedField.Crops.Founder.CropId).Sum(p=>p.MassKg);
            double reserveBefore=ReserveKg(),deliveredBefore=NpcFieldSeedPool(seedField).Sum(p=>p.MassKg),travel=0;bool sawParcel=false;
            var seedTask=new NpcMaterialTask{Purpose="food"};
            Check(PlanNpcReplant(worker,seedTask,seedField)&&seedTask.Loose!=null,"The actual household reserve admits a bounded parcel collection job");
            worker.MaterialTask=seedTask;until=Time.unscaledTimeAsDouble+210;nextWorkStatus=0;
            while(NpcFieldSeedPool(seedField).Sum(p=>p.MassKg)<=deliveredBefore+1e-8&&Time.unscaledTimeAsDouble<until)
            {
                worker.Threat=null;worker.Daily=null;
                if(!NpcHasMaterialTarget(seedTask))Check(PlanNpcReplant(worker,seedTask,seedField),"The carried seed is replanned for physical delivery");
                var before=worker.Planet;UpdateLivingHuman(worker,false,Math.Min(.1f,Time.unscaledDeltaTime));travel+=HumanDistance(before,worker.Planet);
                foreach(var parcel in worker.Belongings.Items.Where(p=>worker.Belongings.Carried(p)&&NpcFieldParcel(p,seedField)))
                {if(parcel.MassKg>2+1e-8)throw new InvalidOperationException("Oversized NPC seed parcel");sawParcel=true;}
                if(Time.unscaledTimeAsDouble>=nextWorkStatus){nextWorkStatus=Time.unscaledTimeAsDouble+5;File.WriteAllText(Path.Combine(output,"village-seed-status.txt"),"person="+worker.Resident.Name+" task="+worker.TaskDetail+" travel="+travel+" reserve="+ReserveKg()+" delivered="+NpcFieldSeedPool(seedField).Sum(p=>p.MassKg)+" targetDistance="+HumanDistance(worker.Planet,seedTask.Point));}
                yield return null;
            }
            double delivered=NpcFieldSeedPool(seedField).Sum(p=>p.MassKg)-deliveredBefore;
            Check(sawParcel&&travel>3&&delivered>0&&delivered<=2+1e-8&&Math.Abs(reserveBefore-ReserveKg()-delivered)<1e-7,"A real small seed parcel travels from the household reserve to the field with exact source debit");
            var prep=new NpcMaterialTask{Purpose="food",Sowing=true,CropPatch=seedField,Point=seedField.Position,Needed=seedField.Crops.Outline.Area*75};var workTarget=seedField.Position;
            double workBefore=ToolResource(NpcSowingWorkKey(seedField)).Work;NpcGatherMaterial(worker,prep,.25f,ref workTarget);
            double retainedWork=ToolResource(NpcSowingWorkKey(seedField)).Work;worker.MaterialTask=new NpcMaterialTask{Purpose="social"};
            Check(retainedWork>workBefore&&ToolResource(NpcSowingWorkKey(seedField)).Work==retainedWork,"Actual on-field preparation survives replacement of the interrupted NPC task");
            yield return Shot("05-seed-delivery",worker.Root.transform.localPosition+new Vector3(4,3,5),worker.Root.transform.localPosition+Vector3.up*.6f);
            CaptureLivingHumans();StoreLivingCamp(group);
            var packet=PlayerRules.Copy();StorePlayer(packet);packet.Validate();var restored=WorldJson.Read<PlaySession>(WorldJson.Write(packet));restored.Validate();
            var expected=packet.Camp.Objects.Where(c=>c.NpcGroup==band&&c.NpcSite==site).Select(c=>c.Id).OrderBy(x=>x).ToArray();
            Check(expected.SequenceEqual(restored.Camp.Objects.Where(c=>c.NpcGroup==band&&c.NpcSite==site).Select(c=>c.Id).OrderBy(x=>x)),"Full current session Copy/Store/JSON retains exact village object and field identities");
            Check(restored.Livestock.Herds.Where(h=>h.Settlement==band).Select(h=>h.Id).SequenceEqual(packet.Livestock.Herds.Where(h=>h.Settlement==band).Select(h=>h.Id))&&restored.Livestock.Herds.Where(h=>h.Settlement==band).Sum(h=>h.Head)==herds.Sum(h=>h.Head),"Optional saved livestock retain exact herd identities and finite stock counts");
            Check(restored.Inventory.ToolResources.Single(r=>r.Id==NpcSowingWorkKey(seedField)).Work==retainedWork,"Current-session save retains the interrupted field labor");
            var diskSave=System.Threading.Tasks.Task.Run(()=>new WorldLibrary(Path.GetFullPath(Path.Combine(output,"..","player-save-library"))).SaveNew("Cultivation village",sourceWorld,play:packet));
            while(!diskSave.IsCompleted)yield return null;var savedEntry=diskSave.GetAwaiter().GetResult();
            var diskRead=System.Threading.Tasks.Task.Run(()=>WorldLibrary.ReadPlaySession(savedEntry.SnapshotPath));while(!diskRead.IsCompleted)yield return null;
            var diskSession=diskRead.GetAwaiter().GetResult();diskSession.Validate();
            Check(expected.SequenceEqual(diskSession.Camp.Objects.Where(c=>c.NpcGroup==band&&c.NpcSite==site).Select(c=>c.Id).OrderBy(x=>x))&&diskSession.Inventory.ToolResources.Single(r=>r.Id==NpcSowingWorkKey(seedField)).Work==retainedWork&&packet.Inventory.CollectedNatural.SequenceEqual(diskSession.Inventory.CollectedNatural),"Normal binary save-library cold-read preserves actual village fields, interrupted labor and exact saved tree removals");
            File.WriteAllText(Path.Combine(output,"village-session.json"),WorldJson.Write(packet));
            File.WriteAllText(Path.Combine(output,"village-community.json"),WorldJson.Write(group.Residents));
            File.WriteAllText(Path.Combine(output,"village-worker-memory.json"),WorldJson.Write(NpcMemoryFor(worker.ResidentId)));
        }
        finally
        {
            if(worker!=null){worker.Routine=priorRoutine;worker.MaterialTask=priorTask;}
            paused=priorPaused;livingBenchmarkFreeze=priorFreeze;TestWeatherOverride=priorWeather;landscapeReviewCamera=priorCamera;landscapeReviewRotation=priorRotation;livingQueryAt=priorQuery;UpdateCamera();
        }
    }
}

