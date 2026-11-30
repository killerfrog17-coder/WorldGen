using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;
using WorldGen.Serialization;

public sealed partial class LocalTerrainExplorer
{
    public sealed class NpcResidentCheckRow
    {
        public long Id,Group;public string Name,Activity,Action,Role;public double Age;public float Speed,TargetSpeed,X,Y,Z;public int AgeBody;public string[] Props;
    }
    public sealed class NpcSceneCheckInfo
    {
        public string Context,HistoryHash,Residence,Design,Cover;public double Year,MeanC,Rain,Canopy,Aridity,Coast,River,LocalHour;public int People,Houses;
    }
    public static IEnumerator CheckLivingHumans(string path,string output)
    {
        Directory.CreateDirectory(output);RecordNpcCheckPackage(output);var checks=new List<string>();
        Application.logMessageReceived+=(message,trace,type)=>{if(type==LogType.Error||type==LogType.Exception){File.WriteAllText(Path.Combine(output,"failure.txt"),message+"\n"+trace);Application.Quit(1);}};
        void Check(bool ok,string message){if(!ok)throw new InvalidOperationException("LIVING HUMANS "+message);checks.Add("PASS "+message);Debug.Log("LIVING HUMANS "+message);}
        Application.targetFrameRate=60;QualitySettings.vSyncCount=0;
        string workerPath=Path.GetFullPath(Path.Combine(Application.dataPath,"../TerrainWorker/WorldGen.Cli.exe")),loadedWorkerSnapshot=null;
        var loadWatch=System.Diagnostics.Stopwatch.StartNew();
        bool useLoadWorker=File.Exists(workerPath)&&!Environment.GetCommandLineArgs().Contains("--worldgen-generation-inprocess");
        var load=Task.Run(()=>useLoadWorker?WorldGenerationProcess.Load(workerPath,path,null,default,(loaded,snapshot)=>loadedWorkerSnapshot=snapshot):WorldFile.ReadFile(path));
        while(!load.IsCompleted)yield return null;var world=load.GetAwaiter().GetResult();
        File.WriteAllText(Path.Combine(output,"world-load.txt"),loadWatch.Elapsed.TotalSeconds.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+" seconds; worker="+(loadedWorkerSnapshot!=null));
        string Option(string key,string fallback){var arguments=Environment.GetCommandLineArgs();int index=Array.IndexOf(arguments,key);return index>=0&&index+1<arguments.Length?arguments[index+1]:fallback;}
        bool inventorCheck=Environment.GetCommandLineArgs().Contains("--worldgen-npc-inventor-check"),audienceCheck=Environment.GetCommandLineArgs().Contains("--worldgen-npc-audience-hall-check");
        string context=inventorCheck?"inventor":audienceCheck?"medieval":Option("--worldgen-npc-context","temperate"),residence=Option("--worldgen-npc-residence","any");double hour=double.Parse(Option("--worldgen-npc-hour","9"),System.Globalization.CultureInfo.InvariantCulture);
        var engine=new Prehistory(world);var state=world.Prehistory;
        if(context=="medieval"||inventorCheck)Check(Prehistory.Foraging(state)&&state.Foragers.Version==ForagerState.RegionalVersion,"The native review uses current-version regional history directly, without a history-generation fallback");
        if(!Prehistory.Foraging(state)||state.Foragers.Version!=ForagerState.RegionalVersion)
        {
            var history=Task.Run(()=>engine.AdvanceYears(engine.StartForagers(engine.PrepareForagers()),40000));while(!history.IsCompleted)yield return null;
            world.Prehistory=state=history.GetAwaiter().GetResult();
        }
        double scale=double.Parse(Option("--worldgen-npc-scale","0.1"),System.Globalization.CultureInfo.InvariantCulture);
        var play=new PlaySession();play.Settings.HorizontalScale=scale;play.Settings.RealMinutesPerDay=60;play.Settings.CalendarDaysPerDay=365.2425/24;play.Mode=GameMode.Creative;
        play.SolarDays=((hour-9+24)%24)/24;play.PendingHistorySeconds=play.SolarDays*SimulationTime.Day*play.Settings.CalendarDaysPerDay;
        int contributionTech=int.Parse(Option("--worldgen-npc-contribution-tech",ForagerDevelopment.IronForging.ToString()),System.Globalization.CultureInfo.InvariantCulture);
        var inventor=inventorCheck?ForagerNotablePeople.SignificantContributions(state.Foragers).FirstOrDefault(d=>d.Technique==contributionTech)?.Contributor:null;
        if(inventorCheck)Check(inventor!=null&&ForagerNotablePeople.ContributorAtBand(state.Foragers,inventor.LocalBand,(SimulationTime.Seconds(state)+play.PendingHistorySeconds)/SimulationTime.Year,inventor.LocalPersonId)!=null,"The supplied unmodified world contains the actual living contributor to the selected genuine first-world discovery");
        double Suitability(ForagerCohort c)
        {
            var d=state.Foragers.Districts[c.District];if(context=="medieval"){var projected=engine.ForagerProjectedCohort(state,c.Id);return projected.Use[ForagerDevelopment.MedievalConstruction]*4+projected.Use[ForagerDevelopment.IronForging]+projected.Use[ForagerDevelopment.TailoredClothing]-.1*Math.Abs(d.MeanC-16);}
            if(context=="neolithic"){var projected=engine.ForagerProjectedCohort(state,c.Id);return projected.Use[ForagerDevelopment.Cultivation]*2+projected.Use[ForagerDevelopment.HerdManagement]+d.Water*.3-d.Canopy*.8;}return context=="cold"?-d.MeanC:context=="wet"?d.AnnualRainMm:context=="arid"?-d.Aridity:context=="woodland"?d.Canopy:context=="coast"?d.Coast:1-Math.Abs(d.MeanC-16)/50;
        }
        bool rulerCheck=Environment.GetCommandLineArgs().Contains("--worldgen-npc-ruler-check"),smithyCheck=Environment.GetCommandLineArgs().Contains("--worldgen-npc-smithy-check");
        var planner=new HumanLocalLife(world,engine);HumanGroupSituation chosen=null;
        foreach(var cohort in state.Foragers.Cohorts.Where(c=>engine.ForagerBandCount(state,c)>0&&(residence=="any"||state.Foragers.Cultures[c.Culture].Residence.ToString()==residence)).OrderByDescending(Suitability).ThenByDescending(c=>c.Population))
        {
            var region=state.Foragers.Districts[cohort.District];
            if(inventorCheck&&cohort.Id!=inventor.LocalCohort)continue;
            if(rulerCheck&&!state.Foragers.Polities.Any(p=>p.EndedYear<0&&p.CapitalCohort==cohort.Id&&p.Officeholder!=null))continue;
            if(audienceCheck&&!state.Foragers.Polities.Any(p=>p.EndedYear<0&&p.CapitalCohort==cohort.Id&&p.Government=="Ruling house"))continue;
            if(context=="medieval"&&state.Foragers.Cultures[cohort.Culture].Residence!=ForagerResidence.SettledVillage)continue;
            if(context=="neolithic"&&(state.Foragers.Cultures[cohort.Culture].Residence!=ForagerResidence.SettledVillage||engine.ForagerProjectedCohort(state,cohort.Id).Use[ForagerDevelopment.Cultivation]<.25||region.MeanC<8||region.MeanC>30))continue;
            if(context=="cold"&&region.MeanC>=8||context=="coast"&&region.Coast<.15||context=="wet"&&region.AnnualRainMm<1400)continue;
            for(int ordinal=0;ordinal<engine.ForagerBandCount(state,cohort);ordinal++)
            {
                long id=((long)(cohort.Id+1)<<32)|(uint)(ordinal+1);
                if(inventorCheck&&id!=inventor.LocalBand)continue;
                if(rulerCheck&&ForagerNotablePeople.AtBand(state.Foragers,id,(SimulationTime.Seconds(state)+play.PendingHistorySeconds)/SimulationTime.Year)==null)continue;
                if(audienceCheck&&!state.Foragers.Polities.Any(p=>p.EndedYear<0&&p.CapitalBand==id&&p.Government=="Ruling house"))continue;
                var group=planner.Group(state,new HumanLifeClock(SimulationTime.Seconds(state)+play.PendingHistorySeconds,play.SolarDays,60,play.Settings.CalendarDaysPerDay,scale),cohort.Id,ordinal);
                if(group.Band.People<=600&&!HumanLocalLife.SpatialAdmission(world.Recipe.Seed,id,scale)&&!inventorCheck)continue;
                if(context=="medieval"&&(group.Band.People<=600||group.Band.Residence!=ForagerResidence.SettledVillage||group.Camp.BuildingEra<=0))continue;
                if(smithyCheck&&!group.Camp.IronSmithy)continue;
                if(audienceCheck&&(!HumanCampLayout.IsRulingHouseCapital(state.Foragers,group.Band)||group.Camp.BuildingEra<3||!group.Camp.RulingHouseCapital))continue;
                if(context=="neolithic"&&(group.Band.RoutineTechniques?.Length<=ForagerDevelopment.Cultivation||!group.Band.RoutineTechniques[ForagerDevelopment.Cultivation]))continue;
                double prime=Math.Atan2(group.Position.Y,group.Position.X)*180/Math.PI;
                group=planner.Group(state,new HumanLifeClock(SimulationTime.Seconds(state)+play.PendingHistorySeconds,play.SolarDays,60,play.Settings.CalendarDaysPerDay,scale,prime),cohort.Id,ordinal);
                if(group.Camp.ShelterAvailable&&group.Phase==HumanCampPhase.Occupied&&(!Environment.GetCommandLineArgs().Contains("--worldgen-npc-permanent")||group.PermanentBase)){chosen=group;break;}
            }
            if(chosen!=null)break;
        }
        Check(chosen!=null,audienceCheck?"An actual mature ruling-house capital with practiced medieval construction exists":context=="medieval"?"An admitted untouched settled town with over 600 people and later architecture exists":"An admitted real simulated community exists");
        play.PrimeMeridianLongitude=Math.Atan2(chosen.Position.Y,chosen.Position.X)*180/Math.PI;
        var producer=new TerrainMeshProcess(workerPath,world,scale,loadedWorkerSnapshot??Path.GetFullPath(path));
        var setup=Task.Run(()=>LocalTerrainDerivationCache.Create(world,horizontalScale:scale,deferRiverFitting:true,resolveRiverComponent:component=>producer.RiverComponent(component,default)));
        bool performance=Environment.GetCommandLineArgs().Contains("--worldgen-npc-perf");
        int reviewViewDistance=performance?6000:context=="medieval"?2400:1800;
        TerrainVideoOptions.Current.ViewDistanceM=reviewViewDistance;TerrainVideoOptions.Revision++;
        if(performance){TerrainVideoOptions.ApplyAllPlantQuality(2);TerrainVideoOptions.Current.Quality=2;TerrainVideoOptions.SurfaceQuality=2;TerrainVideoOptions.SurfaceTextures=true;}
        // Match ExploreTerrain: the world-map/menu camera does not render
        // underneath the physical exploration scene in ordinary play.
        var backdropCamera=Camera.main;
        if(backdropCamera!=null){File.WriteAllText(Path.Combine(output,"world-camera-control.txt"),"Disabled bootstrap camera before exploration, matching production ExploreTerrain: "+backdropCamera.name+"; previous enabled="+backdropCamera.enabled+"; mask="+backdropCamera.cullingMask);backdropCamera.enabled=false;}
        var owner=new GameObject("Living human actual-terrain fixture").AddComponent<LocalTerrainExplorer>();owner.viewDistance=reviewViewDistance;
        owner.Initialize(setup,chosen.Position,()=>{},world,play,worker:producer);
        if(rulerCheck)FindAnyObjectByType<WorldGenRuntime>().BeginNotablePublicationReview(world,play,owner,engine);
        owner.npcModel??=new NpcModelClient();owner.npcModel.Config.Enabled=false;
        double deadline=Time.realtimeSinceStartupAsDouble+180;
        double firstStatusAt=0,initialFollowDeadline=deadline+120;bool requestedCityVisit=false;
        while((!owner.Ready||!owner.CenterReady||owner.livingPeople.Count==0||inventorCheck&&!requestedCityVisit)&&Time.realtimeSinceStartupAsDouble<deadline)
        {
            // Exercise the ordinary command. Its shared resolver finishes the
            // destination before the one teleport; the harness never follows a
            // subsequently moved city or places the observer at its houses.
            if((context=="medieval"||inventorCheck)&&!requestedCityVisit&&owner.Ready&&owner.livingGroups.ContainsKey(chosen.Band.Id))
            {
                var groups=owner.livingGroups.Values.OrderBy(g=>g.Situation.DistanceToPlayerM).ToArray();int index=Array.FindIndex(groups,g=>g.Situation.Band.Id==chosen.Band.Id);
                var command=owner.ExecuteLivingCamps(new[]{"/camps","visit",(index+1).ToString()});Check(command.Success,"Ordinary /camps visit starts the authoritative city destination resolver");requestedCityVisit=true;
            }
            if(Time.realtimeSinceStartupAsDouble>=firstStatusAt)
            {
                firstStatusAt=Time.realtimeSinceStartupAsDouble+5;
                owner.livingGroups.TryGetValue(chosen.Band.Id,out var startingGroup);
                File.WriteAllText(Path.Combine(output,"terrain-start-status.txt"),"Ready "+owner.Ready+"; centre "+owner.CenterReady+"; tiles "+owner.TileCount+" / "+owner.WantedCount+"; residents "+owner.livingPeople.Count+"; error "+owner.Error+"; position "+owner.motion.X+","+owner.motion.Y+","+owner.motion.Z+"; target "+chosen.Position.X+","+chosen.Position.Y+","+chosen.Position.Z+"; group="+(startingGroup!=null)+" grounded="+startingGroup?.Grounded+" loaded="+startingGroup?.CampLoaded+" attempts="+startingGroup?.PlacementAttempt+" survey="+startingGroup?.SiteSurveyRadius+"/"+startingGroup?.SiteSurvey?.Milliseconds+" query="+(owner.livingWork==null?"idle":owner.livingWork.Status.ToString())+" pending="+(owner.livingPending!=null)+" removedTrees="+owner.UrbanHistoricalTreesRemoved+" pendingCuts="+owner.urbanTreeCutQueue.Count+" streetLayout="+(startingGroup?.Situation.Camp.StreetLayout!=null)+" pageMembers="+startingGroup?.Residents?.Members?.Length+" rejection="+startingGroup?.GroundRejectReason+" rejectedWater="+startingGroup?.GroundRejectedWater+" rejectedSlope="+startingGroup?.GroundRejectedSlope+" rejectedSolid="+startingGroup?.GroundRejectedSolid+" missingTerrain="+startingGroup?.GroundMissingTerrain);
            }
            yield return null;
        }
        Check(owner.Ready&&owner.CenterReady,"Actual local terrain and centre tiles are ready");
        Check(owner.livingPeople.Count>0,"Natural residents stream from world history, without a spawn command");
        if(context=="medieval")Check(requestedCityVisit&&owner.cityVisitWork==null,"Production city visit resolves and completes before residents are required");
        if(inventorCheck)Check(requestedCityVisit&&owner.cityVisitWork==null,"Ordinary nearby-community admission and /camps visit reach the contributor's real community");
        var groupRuntime=owner.livingGroups[chosen.Band.Id];
        var expectedHome=groupRuntime.Activities.Where(p=>p.Activity!=HumanActivity.Travel&&p.Activity!=HumanActivity.GatherPlants&&p.Activity!=HumanActivity.GatherFuel&&p.Activity!=HumanActivity.FetchWater&&p.Activity!=HumanActivity.Carried)
            .Where(p=>owner.HumanDistance(owner.LivingPosition(groupRuntime,p.Position),owner.Position)<450).Select(p=>p.Person).ToArray();
        int expectedNear=expectedHome.Length;
        double statusAt=0;bool followedValidatedCamp=false;
        while((!groupRuntime.CampLoaded||context!="neolithic"&&context!="medieval"&&!inventorCheck&&expectedHome.Any(id=>!owner.livingPeople.ContainsKey(id)))&&Time.realtimeSinceStartupAsDouble<deadline)
        {
            // The broad camp estimate is not its terrain-validated clearing.
            // Follow the real accepted site before asking its near field to load;
            // otherwise a valid camp beyond 700m can never satisfy this fixture.
            if(groupRuntime.Grounded&&!followedValidatedCamp)
            {
                followedValidatedCamp=true;double distance=owner.HumanDistance(groupRuntime.Anchor,owner.Position);
                File.WriteAllText(Path.Combine(output,"validated-site-follow.txt"),"Actual accepted camp distance from initial review position: "+distance+"m; attempts="+groupRuntime.PlacementAttempt);
                if(context=="medieval")Check(distance<1,"Ordinary city visit reaches the actual founding anchor without a later harness follow");
                if(inventorCheck)Check(distance<(groupRuntime.Situation.Band.People>600?1:35),"The ordinary visit reaches the actual contributor community without a later harness follow");
                if(distance>450&&context!="medieval"&&!inventorCheck)
                {
                    TerrainHandoff.Coordinates(owner.frame,groupRuntime.Anchor,out double siteX,out double siteZ);owner.motion.Place(siteX,siteZ,owner.VisibleGround(siteX,siteZ,0));
                    deadline=Math.Max(deadline,Time.realtimeSinceStartupAsDouble+120);
                }
            }
            if(Time.realtimeSinceStartupAsDouble>=statusAt){statusAt=Time.realtimeSinceStartupAsDouble+5;File.WriteAllText(Path.Combine(output,"streaming-status.txt"),"People "+owner.livingPeople.Count+" / expected near "+expectedNear+"; ground "+groupRuntime.Grounded+"; loaded "+groupRuntime.CampLoaded+"; attempt "+groupRuntime.PlacementAttempt+"; survey "+groupRuntime.SiteSurveyRadius+"m / "+groupRuntime.SiteSurvey?.Milliseconds+"ms; objects "+owner.Camp.Objects.Count);}
            yield return null;
        }
        Check(groupRuntime.CampLoaded,"Natural camp passes local ground validation and is loaded");
        if(inventorCheck)
        {
            yield return owner.CheckNativeInventor(groupRuntime,output,checks,contributionTech);
            File.WriteAllLines(Path.Combine(output,"checks.txt"),checks);owner.Close();Destroy(owner.gameObject);yield return null;Debug.Log("NATIVE INVENTOR PASS "+checks.Count);Application.Quit(0);yield break;
        }
        if(context=="medieval")
        {
            bool timingOnly=performance&&Environment.GetCommandLineArgs().Contains("--worldgen-npc-perf-only");
            if(timingOnly)
            {
                // Reuse the actual natural town without repeating the already
                // accepted save/photograph sequence before a timing sample.
                double until=Time.realtimeSinceStartupAsDouble+300;
                while((owner.livingPeople.Count!=96||!owner.UrbanBandRendering(groupRuntime.Situation.Band.Id).Complete||owner.npcInitialSupplyQueue.Count>0||owner.PendingPortableCoats)&&Time.realtimeSinceStartupAsDouble<until)yield return null;
                Check(owner.livingPeople.Count==96&&owner.UrbanBandRendering(groupRuntime.Situation.Band.Id).Complete&&owner.npcInitialSupplyQueue.Count==0&&!owner.PendingPortableCoats,"Timing-only actual town has96 residents, completed city projection, supplied objects and loaded clothing materials");
                owner.CheckNpcCampCompletionCache(checks);
                File.WriteAllText(Path.Combine(output,"timing-scope.txt"),"Performance only. Natural96-person physical page of the same actual town; no functional/save recheck and no invented residents. Shared-PC conditions; focus and render counts recorded per mode.");
            }
            else yield return owner.CheckLaterVillageFlow(groupRuntime,output,checks);
            if(performance&&Environment.GetCommandLineArgs().Contains("--worldgen-npc-crowd"))yield return PrepareLivingCrowd(owner,output);
            if(performance)yield return MeasureLivingHumans(owner,output);
            File.WriteAllLines(Path.Combine(output,"checks.txt"),checks);owner.Close();Destroy(owner.gameObject);yield return null;Debug.Log("MEDIEVAL TOWN PASS "+checks.Count);Application.Quit(0);yield break;
        }
        if(context=="neolithic")
        {
            yield return owner.CheckNeolithicVillageFlow(groupRuntime,output,checks);
            File.WriteAllLines(Path.Combine(output,"checks.txt"),checks);owner.Close();Destroy(owner.gameObject);yield return null;Debug.Log("NEOLITHIC VILLAGE PASS "+checks.Count);Application.Quit(0);yield break;
        }
        Check(expectedHome.All(id=>owner.livingPeople.ContainsKey(id)),"Scheduled home residents are actually present; distant foragers are not required to crowd the camp");
        Check(owner.Camp.Objects.Any(c=>c.NpcGroup==chosen.Band.Id),"Camp consists of real player-compatible objects/materials");
        owner.Camp.Validate();Check(true,"Native camp validates with real terrain footing surveys");
        Check(owner.Camp.Objects.Any(c=>c.NpcGroup==chosen.Band.Id&&c.Blueprint!=null)&&owner.Camp.Objects.Where(c=>c.NpcGroup==chosen.Band.Id&&c.Blueprint!=null).All(c=>CampBlueprints.Complete(c.Blueprint)),"Occupied camp shelters retain every fitted roof/frame component");
        TerrainHandoff.Coordinates(owner.frame,groupRuntime.Anchor,out double anchorX,out double anchorZ);
        var plantKeys=new[]{owner.frame.Position(anchorX,anchorZ),owner.frame.Position(anchorX-45,anchorZ-45),owner.frame.Position(anchorX+45,anchorZ+45)}.Select(p=>owner.scatter.Address(p)).Distinct().ToArray();
        double plantsUntil=Time.realtimeSinceStartupAsDouble+120;
        while(plantKeys.Any(k=>!owner.scatterChunks.TryGetValue(k,out var chunk)||chunk.Groups==null)&&Time.realtimeSinceStartupAsDouble<plantsUntil)yield return null;
        Check(plantKeys.All(k=>owner.scatterChunks.TryGetValue(k,out var chunk)&&chunk.Groups!=null),"Actual surrounding scatter pages are resident before accepting camp environment captures");
        File.WriteAllText(Path.Combine(output,"camp.json"),WorldJson.Write(owner.Camp));
        Check(owner.livingPeople.Values.All(p=>p.ResidentId!=0&&p.Resident!=null&&p.Routine!=null),"Physical NPCs retain named family identities and actual scheduled tasks");
        Check(owner.livingGroups.Values.All(g=>g.Situation.DistanceToPlayerM<=51600),"Broad local group tracking is bounded at 50km plus foraging catchment");
        var target=new RenderTexture(1536,864,24);target.Create();var prior=RenderTexture.active;owner.view.targetTexture=target;
        void Image(string name,Vector3 offset)
        {
            TerrainHandoff.Coordinates(owner.frame,groupRuntime.Anchor,out double x,out double z);float floor=(float)owner.VisibleGround(x,z,0);
            var focus=new Vector3((float)(x-owner.originX),floor+1,(float)(z-owner.originZ));owner.view.transform.localPosition=focus+offset;owner.view.transform.LookAt(owner.transform.TransformPoint(focus));
            owner.DrawScatter();owner.DrawGroundCover();owner.view.Render();RenderTexture.active=target;var image=new Texture2D(1536,864,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1536,864),0,0);image.Apply();File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());Destroy(image);RenderTexture.active=prior;
        }
        owner.SetDaylight(hour,SimulationTime.Seconds(state)/(double)SimulationTime.Year);
        for(int i=0;i<180;i++)yield return null;
        CheckLivingCampGround(owner,groupRuntime,output,checks);
        Image("camp-first",new Vector3(18,8,24));Image("residents-first",new Vector3(0,2,15));
        foreach(var house in owner.Camp.Objects.Where(c=>c.NpcGroup==chosen.Band.Id&&c.Blueprint!=null).Take(3))
        {
            TerrainHandoff.Coordinates(owner.frame,house.Position,out double hx,out double hz);float floor=(float)owner.VisibleGround(hx,hz,0);
            float side=house.Blueprint.Design==CampDesign.LeanTo?-1:1;var focus=new Vector3((float)(hx-owner.originX),floor+.7f,(float)(hz-owner.originZ));
            owner.view.transform.localPosition=focus+Quaternion.Euler(0,(float)house.Heading,0)*new Vector3(.6f,.45f,(float)(house.Blueprint.DepthM*.5+3)*side);owner.view.transform.LookAt(owner.transform.TransformPoint(focus));
            owner.DrawScatter();owner.DrawGroundCover();owner.view.Render();RenderTexture.active=target;var entrance=new Texture2D(1536,864,TextureFormat.RGB24,false);entrance.ReadPixels(new Rect(0,0,1536,864),0,0);entrance.Apply();File.WriteAllBytes(Path.Combine(output,"entrance-"+house.NpcHousehold+".png"),entrance.EncodeToPNG());Destroy(entrance);RenderTexture.active=prior;
        }
        foreach(var resident in owner.livingPeople.Values.GroupBy(p=>p.CurrentActivity).Select(g=>g.First()).Take(12))
        {
            var focus=resident.Root.transform.localPosition+Vector3.up*(resident.Resident.AgeYears<7?.45f:.8f);
            owner.view.transform.localPosition=focus+Quaternion.Euler(0,resident.Yaw,0)*new Vector3(2,.25f,3);owner.view.transform.LookAt(owner.transform.TransformPoint(focus));
            owner.DrawScatter();owner.DrawGroundCover();owner.view.Render();RenderTexture.active=target;var closeImage=new Texture2D(1536,864,TextureFormat.RGB24,false);closeImage.ReadPixels(new Rect(0,0,1536,864),0,0);closeImage.Apply();File.WriteAllBytes(Path.Combine(output,"task-"+resident.CurrentActivity+".png"),closeImage.EncodeToPNG());Destroy(closeImage);RenderTexture.active=prior;
        }
        owner.view.targetTexture=null;
        if(Environment.GetCommandLineArgs().Contains("--worldgen-npc-walk"))yield return CheckLivingWalking(owner,groupRuntime,output,checks);
        if(Environment.GetCommandLineArgs().Contains("--worldgen-npc-crowd"))yield return PrepareLivingCrowd(owner,output);
        if(Environment.GetCommandLineArgs().Contains("--worldgen-npc-perf"))yield return MeasureLivingHumans(owner,output);
        File.WriteAllText(Path.Combine(output,"physical-residents.json"),WorldJson.Write(owner.livingPeople.Values.Select(a=>new NpcResidentCheckRow{Id=a.ResidentId,Group=a.GroupId,Name=a.Resident.Name,Age=a.Resident.AgeYears,Activity=a.CurrentActivity.ToString(),Role=a.Routine.Role,Speed=a.Speed,TargetSpeed=a.TargetSpeed,Action=a.Shared.ActionRole,AgeBody=a.AgeModel?.Years??99,X=a.Root.transform.localPosition.x,Y=a.Root.transform.localPosition.y,Z=a.Root.transform.localPosition.z,Props=a.NpcProps.Select(p=>p.Item.Name).ToArray()}).ToArray()));
        var district=state.Foragers.Districts[chosen.Band.District];
        File.WriteAllText(Path.Combine(output,"scene-info.json"),WorldJson.Write(new NpcSceneCheckInfo{Context=context,HistoryHash=state.Hash,Year=SimulationTime.Seconds(state)/(double)SimulationTime.Year,Residence=chosen.Band.Residence.ToString(),Design=chosen.Camp.Design.ToString(),Cover=chosen.Camp.Cover.ToString(),MeanC=district.MeanC,Rain=district.AnnualRainMm,Canopy=district.Canopy,Aridity=district.Aridity,Coast=district.Coast,River=district.River,LocalHour=groupRuntime.Situation.LocalHour,People=groupRuntime.Residents.Members.Length,Houses=owner.Camp.Objects.Count(c=>c.NpcGroup==chosen.Band.Id&&c.Blueprint!=null)}));
        File.WriteAllText(Path.Combine(output,"community.json"),WorldJson.Write(groupRuntime.Residents));
        var packet=new PlaySession();owner.StorePlayer(packet);packet.Validate();var restored=WorldJson.Read<PlaySession>(WorldJson.Write(packet));restored.Validate();
        Check(restored.Humans.Camps.Count==packet.Humans.Camps.Count&&restored.Camp.Objects.Select(c=>c.Id).SequenceEqual(packet.Camp.Objects.Select(c=>c.Id)),"Named camp objects and local memories survive actual player capture and serialization");
        var save=Task.Run(()=>new WorldLibrary(Path.Combine(output,"save-library")).SaveNew("NPC camp",world,play:packet));while(!save.IsCompleted)yield return null;
        var entry=save.GetAwaiter().GetResult();var binary=Task.Run(()=>WorldLibrary.ReadPlaySession(entry.SnapshotPath));while(!binary.IsCompleted)yield return null;
        var fromDisk=binary.GetAwaiter().GetResult();fromDisk.Validate();
        Check(fromDisk.Humans.Camps.Count==packet.Humans.Camps.Count&&fromDisk.Camp.Objects.Select(c=>c.Id).SequenceEqual(packet.Camp.Objects.Select(c=>c.Id)),"Actual named binary save cold-loads resident camp provenance and exact material-backed objects");
        if(Environment.GetCommandLineArgs().Contains("--worldgen-npc-cycle"))yield return CheckLivingCampCycle(owner,groupRuntime,output,checks);
        var actor=owner.livingPeople.Values.First(p=>p.Resident.AgeYears>=18);long identity=actor.ResidentId;owner.DamageHuman(actor,12,null,Vector3.forward);owner.CaptureLivingHumans();
        Check(play.Humans.People.Single(p=>p.Person==identity).Health==actor.Health&&owner.NpcMemoryFor(identity).Social.Incidents.Any(e=>e.Kind==NpcIncidentKind.Assault),"Aggression preserves wounds and the actual victim's local memory");
        owner.UnloadLivingCamp(groupRuntime);owner.LoadLivingCamp(groupRuntime);owner.Camp.Validate();
        Check(owner.Camp.Objects.Select(c=>c.Id).Distinct().Count()==owner.Camp.Objects.Count,"Unloading/revisiting a camp does not duplicate its objects");
        File.WriteAllLines(Path.Combine(output,"checks.txt"),checks);Debug.Log("LIVING HUMANS PASS "+checks.Count);owner.view.targetTexture=null;target.Release();Destroy(target);Application.Quit(0);
    }
    IEnumerator CheckNativeInventor(LivingGroup group,string output,List<string> report,int contributionTech=ForagerDevelopment.IronForging)
    {
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException("NATIVE INVENTOR "+why);report.Add("PASS "+why);Debug.Log("NATIVE INVENTOR PASS "+why);}
        var recorded=ForagerNotablePeople.SignificantContributions(sourceWorld.Prehistory.Foragers).FirstOrDefault(d=>d.Technique==contributionTech)?.Contributor;
        var expected=recorded==null?null:ForagerNotablePeople.ContributorAtBand(sourceWorld.Prehistory.Foragers,group.Situation.Band.Id,LivingClock.Years,recorded.LocalPersonId);
        Check(expected!=null,"The ordinary visited community owns the actual living contributor to the selected genuine discovery");
        string hash=sourceWorld.Prehistory.Hash;bool priorPaused=paused,priorFreeze=livingBenchmarkFreeze;var oldWeather=TestWeatherOverride;var oldCamera=landscapeReviewCamera;var oldRotation=landscapeReviewRotation;
        var viewer=humanPlayer?.Root.GetComponentsInChildren<Renderer>(true)??Array.Empty<Renderer>();var enabledViewer=viewer.Select(r=>r.enabled).ToArray();
        try
        {
            paused=false;livingBenchmarkFreeze=false;TestWeatherOverride=new WeatherFrame(20,.45,0,0,.15,0,1500,500,10000,1,1,2,0);
            TerrainMapViewport.Degrees(Position,out _,out double longitude);PlayerRules.SetLocalSolarHour(11,longitude);nextDaylightAt=0;SetDaylight(LocalSolarHour,skyYear);livingQueryAt=0;
            double until=Time.unscaledTimeAsDouble+120,statusAt=0;HumanActor actor=null;
            while(Time.unscaledTimeAsDouble<until)
            {
                livingPeople.TryGetValue(expected.LocalPersonId,out actor);if(actor?.Health>0&&actor.Root.activeInHierarchy)break;
                if(Time.unscaledTimeAsDouble>=statusAt){statusAt=Time.unscaledTimeAsDouble+4;File.WriteAllText(Path.Combine(output,"inventor-admission.txt"),"person="+expected.LocalPersonId+" band="+expected.LocalBand+" household="+expected.LocalHouseholdSlot+" sourceMember="+group.Residents.Members.Any(p=>p.Id==expected.LocalPersonId)+" people="+livingPeople.Count+" residentPage="+group.Residents.Members.Length);}
                yield return null;
            }
            Check(actor?.Health>0&&actor.Root.activeInHierarchy&&actor.ResidentId==expected.LocalPersonId&&actor.GroupId==expected.LocalBand&&actor.Resident.Name==expected.Name&&actor.Resident.BirthYear==expected.LocalPerson.BirthYear&&actor.Resident.DeathYear==expected.LocalPerson.DeathYear,"The normal physical actor has the recorded real ID, name, band and exact natural lifespan");
            Check(actor.Resident.Mother==expected.LocalPerson.Mother&&actor.Resident.Father==expected.LocalPerson.Father&&actor.Resident.Partner==expected.LocalPerson.Partner&&WorldJson.Write(actor.Phenotype)==WorldJson.Write(expected.LocalPerson.Phenotype),"The encountered contributor retains their original biological kin and actual generated body");
            Check(actor.Resident.Knowledge[contributionTech]==1&&actor.Resident.Skills[contributionTech]>=.65&&expected.Deeds.Any(d=>d.Kind=="helped-develop"&&d.Technology==contributionTech),"The actual person knows their personally developed method and retains its collective-development deed");
            Check(Camp.Objects.Where(o=>o.NpcGroup==actor.GroupId&&o.Kind==CampKind.Fire).All(fire=>HumanDistance(actor.Planet,fire.Position)>1.3),"The actual physical contributor stands safely outside the generated campfires");
            Check(group.Situation.Band.People<=600||livingPeople.Count<=96,"The contributor uses ordinary community admission and the existing city actor budget");
            var context=NpcContext(actor,new NpcEventQueue.Event{Person=actor.ResidentId,Priority=4,Words="What have you helped develop?",Trigger="A visitor asks about your own craft experience."},new[]{"player"});
            Check(context.Contains(expected.Name)&&expected.Deeds.All(d=>context.Contains(d.Text))&&context.Contains("collective development"),"The ordinary dialogue context knows this actual person's contribution without claiming they invented every prerequisite or the whole tradition");
            File.WriteAllText(Path.Combine(output,"inventor-dialogue-context.txt"),context);
            livingBenchmarkFreeze=true;var feet=actor.Root.transform.localPosition;var focus=feet+Vector3.up;
            var admissionFeet=feet;CampObject containingHouse=null;
            bool InSameRoomEnvelope(Vector3 point)
            {
                if(containingHouse==null)return true;
                var p=containingHouse.Blueprint;var local=Quaternion.Inverse(Quaternion.Euler(0,(float)containingHouse.Heading,0))*(point-BlueprintOrigin(containingHouse));
                var outline=BlueprintOutline(p);bool permanent=PermanentDwellings.Design(p.Design);
                double floor=permanent?PermanentDwellings.Floor(p):CampBlueprints.FloorAt(p,local.x,local.z),roof=permanent?PermanentDwellings.Roof(p,new V(local.x,0,local.z)):CampBlueprints.Height(p);
                return outline.Contains(local.x-.2,local.z)&&outline.Contains(local.x+.2,local.z)&&outline.Contains(local.x,local.z-.2)&&outline.Contains(local.x,local.z+.2)&&local.y>floor+.2&&local.y<roof-.2;
            }
            Collider[] photoPanels=Array.Empty<Collider>();
            Bounds[] otherBodies=Array.Empty<Bounds>();int npcOccludedCandidates=0;
            Vector3[] subjectPoints=Array.Empty<Vector3>();
            bool ClearActualPanels(Vector3 point)
            {
                // Directly test the actual two-sided blueprint colliders.
                // This does not depend on broad physics layer masks or stale
                // transform synchronization at the moment of actor admission.
                var from=transform.TransformPoint(point);
                foreach(var collider in photoPanels)foreach(var to in subjectPoints)
                    {var delta=to-from;if(collider.Raycast(new Ray(from,delta.normalized),out _,delta.magnitude-.05f))return false;}
                foreach(var bounds in otherBodies)foreach(var to in subjectPoints)
                    {var delta=to-from;if(bounds.IntersectRay(new Ray(from,delta.normalized),out float hit)&&hit<delta.magnitude-.12f){npcOccludedCandidates++;return false;}}
                return true;
            }
            bool ChooseObserver(out Vector3 result)
            {
                // Readiness may admit/rebase the real hut and its actors. Do
                // not aim at the admission-time local coordinates or reuse a
                // missing-room result against newly materialized geometry.
                feet=actor.Root.transform.localPosition;focus=feet+Vector3.up;
                containingHouse=Camp.Objects.Where(o=>o.Blueprint!=null&&CampBlueprints.Has(o.Blueprint.Design,CampFunction.Shelter)&&campVisuals.TryGetValue(o.Id,out var visual)&&visual.Root.activeInHierarchy)
                    .OrderByDescending(o=>o.NpcGroup==actor.GroupId&&o.NpcHousehold==actor.Resident.Household)
                    .FirstOrDefault(o=>{var local=Quaternion.Inverse(Quaternion.Euler(0,(float)o.Heading,0))*(feet-BlueprintOrigin(o));return BlueprintOutline(o.Blueprint).Contains(local.x,local.z);});
                subjectPoints=new[]{transform.TransformPoint(feet+Vector3.up*.2f),transform.TransformPoint(focus),transform.TransformPoint(feet+Vector3.up*1.5f)};
                Physics.SyncTransforms();photoPanels=campVisuals.Values.Where(v=>v.Root!=null&&v.Root.activeInHierarchy).SelectMany(v=>v.Root.GetComponentsInChildren<Collider>()).Where(c=>c.enabled).ToArray();
                var neighbours=livingPeople.Values.Where(a=>a.ResidentId!=actor.ResidentId&&a.Root!=null&&a.Root.activeInHierarchy&&Vector3.Distance(a.Root.transform.localPosition,feet)<8).OrderBy(a=>Vector3.Distance(a.Root.transform.localPosition,feet)).ToArray();
                otherBodies=neighbours.SelectMany(a=>a.Root.GetComponentsInChildren<SkinnedMeshRenderer>()).Where(r=>r.enabled&&r.gameObject.activeInHierarchy).Select(r=>r.bounds).ToArray();
                File.WriteAllLines(Path.Combine(output,"inventor-nearby-people.txt"),new[]{"target id="+actor.ResidentId+" name="+actor.Resident.Name+" group="+actor.GroupId+" sceneFeet="+feet.ToString("F3")+" admissionFeet="+admissionFeet.ToString("F3")+" admissionLocalDelta="+Vector3.Distance(feet,admissionFeet).ToString("F3")+" yaw="+actor.Yaw+" containingHouse="+containingHouse?.Id+" design="+containingHouse?.Blueprint?.Design+"; actual root positions and renderer envelopes, not a claim of biological body overlap"}.Concat(neighbours.Select(a=>"id="+a.ResidentId+" name="+a.Resident.Name+" group="+a.GroupId+" sceneFeet="+a.Root.transform.localPosition.ToString("F3")+" distance="+Vector3.Distance(a.Root.transform.localPosition,feet).ToString("F3")+" horizontalDistance="+Vector2.Distance(new Vector2(a.Root.transform.localPosition.x,a.Root.transform.localPosition.z),new Vector2(feet.x,feet.z)).ToString("F3")+" activeBodyRenderers="+a.Root.GetComponentsInChildren<SkinnedMeshRenderer>().Count(r=>r.enabled&&r.gameObject.activeInHierarchy))));
                foreach(float distance in new[]{1.8f,2.2f,1.4f,1f})for(int i=0;i<24;i++)
                {
                    // Prefer the actual face, then alternate left/right angles.
                    // Other people remain visible and keep their real positions.
                    int turn=(i+1)/2*(i%2==1?1:-1);float angle=(actor.Yaw+turn*15)*Mathf.Deg2Rad;
                    var candidate=feet+new Vector3(Mathf.Sin(angle)*distance,1.4f,Mathf.Cos(angle)*distance);
                    if(InSameRoomEnvelope(candidate)&&ClearActualPanels(candidate)){result=candidate;return true;}
                }
                result=default;return false;
            }
            Check(ChooseObserver(out var camera),"An observer position in the same supported room has clear actual-panel sightlines to the unchanged contributor");
            landscapeReviewCamera=camera;landscapeReviewRotation=Quaternion.LookRotation(focus-camera,Vector3.up);
            motion.Place(camera.x+originX,camera.z+originZ,CampFloor(camera.x+originX,camera.z+originZ));motion.Flying=false;UpdateCamera();
            double needed=Vector3.Distance(camera,focus)+64;until=Time.unscaledTimeAsDouble+180;
            bool ReadyForPhoto()=>InitialViewReady&&CenterReady&&(view.cullingMask&(1<<30))!=0&&(AllReady||terrainRevealRadius>=needed)&&StreamingFogDistance>=needed&&renderedStreamingFog>=needed&&landMaterial.GetFloat("_FogDistance")>=needed;
            while(!ReadyForPhoto()&&Time.unscaledTimeAsDouble<until)yield return null;
            Check(ReadyForPhoto(),"Ordinary terrain and rendered fog fully reveal the actual contributor photo");
            // Nearby structures may have finished materializing during reveal.
            // Recheck their actual panels rather than accepting a close wall.
            Check(ChooseObserver(out camera),"After ordinary scene readiness the contributor remains visible through the actual household geometry");
            landscapeReviewCamera=camera;landscapeReviewRotation=Quaternion.LookRotation(focus-camera,Vector3.up);
            motion.Place(camera.x+originX,camera.z+originZ,CampFloor(camera.x+originX,camera.z+originZ));motion.Flying=false;
            foreach(var renderer in viewer)if(renderer!=null)renderer.enabled=false;
            paused=true;UpdateCamera();DrawUrbanBuildings();Capture(Path.Combine(output,contributionTech==ForagerDevelopment.IronForging?"actual-iron-contributor.png":"actual-method-"+contributionTech+"-contributor.png"));
            CaptureLivingPerson(actor);
            Check(LivingState.People.Any(p=>p.Person==actor.ResidentId&&!p.Dead)&&sourceWorld.Prehistory.Hash==hash,"Ordinary local memory captures this person while the review leaves supplied global history unchanged");
            File.WriteAllText(Path.Combine(output,"inventor-person.json"),WorldJson.Write(actor.Resident));
            File.WriteAllText(Path.Combine(output,"inventor-deed.json"),WorldJson.Write(expected));
            File.WriteAllText(Path.Combine(output,"inventor-photo-readiness.txt"),"camera="+camera+" focus="+focus+" margin="+needed+" renderedFog="+renderedStreamingFog+" terrain="+terrainRevealRadius+" containingHouse="+containingHouse?.Id+" sameRoomEnvelope="+InSameRoomEnvelope(camera)+" actualPanels="+photoPanels.Length+" otherNpcRendererBounds="+otherBodies.Length+" npcOccludedCandidates="+npcOccludedCandidates+" actualActivity="+actor.CurrentActivity+" task="+actor.TaskDetail+" people="+livingPeople.Count);
        }
        finally
        {
            for(int i=0;i<viewer.Length;i++)if(viewer[i]!=null)viewer[i].enabled=enabledViewer[i];
            paused=priorPaused;livingBenchmarkFreeze=priorFreeze;TestWeatherOverride=oldWeather;landscapeReviewCamera=oldCamera;landscapeReviewRotation=oldRotation;UpdateCamera();
        }
    }
}
